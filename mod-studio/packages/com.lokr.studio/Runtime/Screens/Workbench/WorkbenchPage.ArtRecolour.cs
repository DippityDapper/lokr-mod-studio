using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Art;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench body panel's recolour of its own art (WorkbenchSession.ArtRecolour), in the Recolour card a game body has for its look: closed, a line saying how its colours are drawn; open, its art's colours as swatches (each with how much of the art it covers, the colour it is drawn in now, a typed hex and a click opening the colour picker under it; a painted art's ranges said to move their shading along), the colours not swapped turned (hue, saturation, brightness, each stepped or typed), Art colours again, and Save as a recoloured copy; every change written into its frames at once and drawn on the stage, an undo step each.</summary>
	public sealed partial class WorkbenchPage
	{
		/// <summary>The swatches listed before More colours.</summary>
		public const int SwatchesShown = 10;

		/// <summary>A colour square's size in a swatch row.</summary>
		public const float ArtSwatchSize = 28f;

		/// <summary>The width of a swatch's typed colour, so "#rrggbb" shows whole beside its squares and Put back.</summary>
		public const float SwatchTypedWidth = 104f;

		/// <summary>A colour picker cell's size (twelve to a row fit the recolour controls).</summary>
		public const float PickerCell = 22f;

		private string pickingSwatch;

		private bool moreSwatches;

		private ArtRecolour recolourAtOpen;

		/// <summary>The swatch whose colour picker is open ("#rrggbb"), or null.</summary>
		public string PickingSwatch => pickingSwatch;

		/// <summary>The body panel's recolour card for its own art: its words and Recolour closed; open, Done, Art colours again, its colours, the turn of the rest and Save as a recoloured copy.</summary>
		private void ArtLook(RectTransform content)
		{
			if (!session.CanRecolourArt)
			{
				return;
			}
			ArtRecolour recolour = session.ArtRecolour;
			if (lookOpen && recolourAtOpen == null)
			{
				recolourAtOpen = recolour.Clone();
			}
			VerticalLayoutGroup box = Ui.Card(content, Ui.Pad(12, 12, 8, 10), lookOpen ? 4f : 6f, "input");
			box.gameObject.name = "Recolour art";
			if (!lookOpen)
			{
				TextMeshProUGUI said = Ui.Text(box.transform, ArtLookWords(recolour), WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
				said.name = "Recolour line";
			}
			HorizontalLayoutGroup head = Ui.Row(box.transform, 8f, null, "Recolour head");
			head.childAlignment = TextAnchor.MiddleLeft;
			ThemedButton toggle = UiAnchors.Register("workbench.art_recolour", WorkbenchUi.Small(head.transform, lookOpen ? StudioText.Get("recolour.done") : StudioText.Get("recolour.open"), ToggleArtLook, lookOpen ? ButtonKind.Primary : ButtonKind.Plain, 90f, lookOpen ? LookRow : 38f));
			toggle.name = "Recolour button";
			Ui.Tooltip(toggle.gameObject, StudioText.Get("art_recolour.text"));
			if (!lookOpen)
			{
				Ui.Space(head.transform);
				return;
			}
			ThemedButton own = WorkbenchUi.Small(head.transform, StudioText.Get("art_recolour.own_colours"), () =>
			{
				pickingSwatch = null;
				if (session.SetArtRecolour(null))
				{
					ShowCaption(StudioText.Get("art_recolour.caption.own"));
				}
				SayWriteProblem();
				FillBody();
			}, ButtonKind.Plain, 110f, LookRow);
			own.name = "Art colours again";
			own.interactable = !recolour.Identity;
			Ui.Space(head.transform);
			Ui.Text(box.transform, session.ArtSwatchesGrouped ? StudioText.Get("art_recolour.colours_ranges") : StudioText.Get("art_recolour.colours"), WorkbenchUi.NoteSize - 1f, false, "muted").gameObject.name = "Colours hint";
			List<ArtSwatch> swatches = session.ArtSwatches.ToList();
			int shown = moreSwatches ? swatches.Count : Math.Min(SwatchesShown, swatches.Count);
			for (int i = 0; i < shown; i++)
			{
				SwatchRow(box.transform, swatches[i], i == 0);
			}
			if (swatches.Count > SwatchesShown)
			{
				ThemedButton more = WorkbenchUi.Small(box.transform, moreSwatches ? StudioText.Get("art_recolour.fewer") : StudioText.Plural("art_recolour.more", swatches.Count - SwatchesShown), () =>
				{
					moreSwatches = !moreSwatches;
					FillBody();
				}, ButtonKind.Plain, 120f, 34f);
				more.name = "More colours";
			}
			Ui.Text(box.transform, StudioText.Get("art_recolour.turn"), WorkbenchUi.NoteSize, true, "text").gameObject.name = "Turn heading";
			Ui.Text(box.transform, StudioText.Get("art_recolour.turn_hint"), WorkbenchUi.NoteSize - 1f, false, "muted");
			LookNumber(box.transform, "art hue", StudioText.Get("recolour.hue", ("degrees", Whole(recolour.Hue))), recolour.Hue, EffectsTyped.Hue, step => Turn(r => r.Hue = Math.Max(-ArtRecolour.MostHue, Math.Min(ArtRecolour.MostHue, r.Hue + step * 15))), value => Turn(r => r.Hue = value));
			LookNumber(box.transform, "art saturation", StudioText.Get("recolour.saturation", ("value", Times(recolour.Saturation))), recolour.Saturation, EffectsTyped.Saturation, step => Turn(r => r.Saturation = Math.Round(Math.Max(0, r.Saturation + step * 0.1), 2)), value => Turn(r => r.Saturation = value));
			LookNumber(box.transform, "art brightness", StudioText.Get("recolour.brightness", ("value", Times(recolour.Brightness))), recolour.Brightness, EffectsTyped.Brightness, step => Turn(r => r.Brightness = Math.Round(Math.Max(0, r.Brightness + step * 0.1), 2)), value => Turn(r => r.Brightness = value));
			ThemedButton copy = UiAnchors.Register("workbench.art_recolour.copy", WorkbenchUi.Small(box.transform, StudioText.Get("art_recolour.copy"), SaveRecolouredCopy, ButtonKind.Plain, 120f, 36f));
			copy.name = "Save as a recoloured copy";
			WorkbenchUi.WrapWithin(copy, RecolourRoom - 24f);
			Ui.Tooltip(copy.gameObject, StudioText.Get("art_recolour.copy_about"));
			Ui.Text(box.transform, StudioText.Get("art_recolour.copy_hint"), WorkbenchUi.NoteSize - 2f, false, "muted");
		}

		/// <summary>Opens or closes the recolour controls of its own art (the colours when opened kept, for Save as a recoloured copy to put back).</summary>
		private void ToggleArtLook()
		{
			pickingSwatch = null;
			recolourAtOpen = lookOpen ? null : session.ArtRecolour.Clone();
			ToggleLook();
		}

		/// <summary>One colour of the art: its colour, how much of the art it covers, an arrow, the colour it is drawn in now (a click opens the picker under the row), its hex typed, and Put back when swapped; the picker under it when open.</summary>
		private void SwatchRow(Transform parent, ArtSwatch swatch, bool first)
		{
			string swap = session.SwapOf(swatch);
			string now = session.ShownAs(swatch);
			HorizontalLayoutGroup row = Ui.Row(parent, 6f, null, "Swatch " + swatch.Hex);
			row.childAlignment = TextAnchor.MiddleLeft;
			Image was = ColourSquare(row.transform, swatch.Hex, "Art colour");
			Ui.Tooltip(was.gameObject, swatch.Range ? StudioText.Get("art_recolour.range_about", ("hex", swatch.Hex), ("count", swatch.Colours)) : StudioText.Get("art_recolour.colour_about", ("hex", swatch.Hex)));
			TextMeshProUGUI share = Ui.Text(row.transform, Share(swatch.Share), WorkbenchUi.NoteSize - 2f, false, "muted", TextAlignmentOptions.MidlineLeft);
			share.enableWordWrapping = false;
			Ui.Size(share, 40f).minWidth = 40f;
			share.name = "Share";
			TextMeshProUGUI arrow = Ui.Text(row.transform, StudioText.Get("art_recolour.arrow"), WorkbenchUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
			Ui.Size(arrow, 18f).minWidth = 18f;
			Image shownAs = ColourSquare(row.transform, now, "Colour now");
			Button pick = shownAs.gameObject.AddComponent<Button>();
			pick.targetGraphic = shownAs;
			pick.navigation = new Navigation { mode = Navigation.Mode.None };
			string key = swatch.Hex;
			pick.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				pickingSwatch = pickingSwatch == key ? null : key;
				StudioEvents.Raise("art.recolour_picker", ("colour", key));
				FillBody();
			});
			Ui.Tooltip(shownAs.gameObject, StudioText.Get("art_recolour.pick_about"));
			if (first)
			{
				UiAnchors.Register("workbench.art_recolour.swatch", pick);
			}
			TypedBox typed = TypedBox.Text(row.transform, "swatch " + key, null, swap ?? "", text =>
			{
				if (string.IsNullOrWhiteSpace(text))
				{
					Swap(key, null);
					return null;
				}
				string hex = OwnValues.Colour(text, out string problem);
				if (hex == null)
				{
					return problem;
				}
				Swap(key, "#" + hex);
				return null;
			}, SwatchTypedWidth, LookTypedSize, key);
			Ui.Tooltip(typed.Field.gameObject, StudioText.Get("art_recolour.typed_about"));
			ProblemUnder(typed, parent, row.transform);
			if (swap != null)
			{
				ThemedButton back = WorkbenchUi.Small(row.transform, StudioText.Get("art_recolour.put_back_sign"), () => Swap(key, null), ButtonKind.Plain, 30f, 30f);
				back.label.fontSize = 20f;
				back.name = "Put back";
				Ui.Tooltip(back.gameObject, StudioText.Get("art_recolour.put_back"));
			}
			Ui.Space(row.transform);
			if (pickingSwatch == key)
			{
				ColourPicker(parent, key, now);
			}
		}

		/// <summary>The colour picker under a swatch: the program's colours (twelve hues in five shades, and greys: HeroColourDialog.Picks), the one drawn now marked; a click swaps the swatch's colour for it at once.</summary>
		private void ColourPicker(Transform parent, string swatch, string now)
		{
			GridLayoutGroup grid = Ui.Node("Colour picker", parent).gameObject.AddComponent<GridLayoutGroup>();
			grid.cellSize = new Vector2(PickerCell, PickerCell);
			grid.spacing = new Vector2(4f, 4f);
			grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			grid.constraintCount = HeroColourDialog.Hues.Length;
			List<string> picks = HeroColourDialog.Picks();
			Ui.Size(grid, HeroColourDialog.Hues.Length * (PickerCell + 4f), (picks.Count + HeroColourDialog.Hues.Length - 1) / HeroColourDialog.Hues.Length * (PickerCell + 4f));
			bool firstCell = true;
			foreach (string pick in picks)
			{
				string colour = "#" + pick;
				Image cell = ColourSquare(grid.transform, colour, "Pick " + colour, string.Equals(colour, now, StringComparison.OrdinalIgnoreCase));
				Button button = cell.gameObject.AddComponent<Button>();
				button.targetGraphic = cell;
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					Swap(swatch, colour);
				});
				if (firstCell)
				{
					UiAnchors.Register("workbench.art_recolour.picker", button);
					firstCell = false;
				}
			}
		}

		/// <summary>A colour square: a frame (marked when chosen) with the colour inside.</summary>
		private static Image ColourSquare(Transform parent, string hex, string name, bool marked = false)
		{
			Image face = Ui.Image(parent, marked ? "input_focused" : "input", null, name);
			Ui.Size(face, ArtSwatchSize, ArtSwatchSize).minWidth = ArtSwatchSize;
			Image fill = Ui.Fill(face.transform, "text", 1f, "Colour");
			(byte r, byte g, byte b) = ArtRecolour.Rgb(hex);
			fill.color = new Color32(r, g, b, 255);
			fill.raycastTarget = false;
			Ui.Stretch(fill.rectTransform, 4f, 4f, 4f, 4f);
			return face;
		}

		/// <summary>Swaps a colour of the art (null puts it back), says it, and lays the panel out again.</summary>
		private void Swap(string swatch, string to)
		{
			if (session.SwapColour(swatch, to))
			{
				ShowCaption(to == null ? StudioText.Get("art_recolour.caption.put_back", ("colour", swatch)) : StudioText.Get("art_recolour.caption.swapped", ("colour", swatch), ("to", to)));
			}
			SayWriteProblem();
			FillBody();
		}

		/// <summary>Changes the turn of the colours not swapped, says it, and lays the panel out again.</summary>
		private void Turn(Action<ArtRecolour> change)
		{
			ArtRecolour r = session.ArtRecolour;
			change(r);
			if (session.TurnColours(r.Hue, r.Saturation, r.Brightness))
			{
				ShowCaption(StudioText.Get("art_recolour.caption.turned"));
			}
			SayWriteProblem();
			FillBody();
		}

		/// <summary>Says why a change couldn't be written, when it couldn't.</summary>
		private void SayWriteProblem()
		{
			if (session.WriteProblem != null)
			{
				ShowCaption(session.WriteProblem);
			}
		}

		/// <summary>Save as a recoloured copy: a new character with these colours on a body of its own, this one put back to the colours it had when Recolour was opened; says what was made, or why not.</summary>
		private void SaveRecolouredCopy()
		{
			string why = session.SaveRecolouredCopy(recolourAtOpen, out string copyId);
			if (why != null)
			{
				ShowCaption(StudioText.Sentence(why));
				return;
			}
			string copyName = Lokr.Studio.Characters.CharacterFiles.Load(session.ModRoot, copyId, session.Source)?.Name.InEnglish ?? copyId;
			pickingSwatch = null;
			ShowCaption(StudioText.Get("art_recolour.caption.copy", ("copy", copyName), ("name", session.Draft.Name.InEnglish ?? session.Draft.Id)));
			FillBody();
		}

		/// <summary>How its own art's colours are drawn, in words: as drawn, or how many colours are swapped and how the rest are turned.</summary>
		public static string ArtLookWords(ArtRecolour recolour)
		{
			if (recolour == null || recolour.Identity)
			{
				return StudioText.Get("art_recolour.as_drawn");
			}
			List<string> parts = new List<string>();
			if (recolour.Swaps.Count > 0)
			{
				parts.Add(StudioText.Plural("art_recolour.swapped", recolour.Swaps.Count));
			}
			if (Math.Abs(recolour.Hue) >= 1e-6)
			{
				parts.Add(StudioText.Get("recolour.hue", ("degrees", Whole(recolour.Hue))));
			}
			if (Math.Abs(recolour.Saturation - 1) >= 1e-6)
			{
				parts.Add(StudioText.Get("recolour.saturation", ("value", Times(recolour.Saturation))));
			}
			if (Math.Abs(recolour.Brightness - 1) >= 1e-6)
			{
				parts.Add(StudioText.Get("recolour.brightness", ("value", Times(recolour.Brightness))));
			}
			return StudioText.Get("recolour.now", ("what", StudioText.List(parts)));
		}

		/// <summary>How much of the art a colour covers, as a whole percent (under 1%: "&lt;1%").</summary>
		public static string Share(double share)
		{
			return share < 0.005 ? StudioText.Get("art_recolour.share_tiny") : StudioText.Get("art_recolour.share", ("percent", (int)Math.Round(share * 100)));
		}

		private static string Whole(double value)
		{
			return Math.Round(value).ToString("0", CultureInfo.InvariantCulture);
		}
	}
}
