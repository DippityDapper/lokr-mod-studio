using System.Globalization;
using System.IO;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Adventures;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The atlas screen's pictures: a polaroid's own pictures (its picture, while locked, once won), each still or animated (read as characters' art is: AtlasArt), with its frames, a frame rate box and Sharp pixels; and The polaroids' parts, the atlas's own versions of the parts every polaroid has (the marker, the marker pointed at, the padlock, the Continue sign: the game's or a picture of its own, still or animated; the padlock also none) and whether the unlock's sparks play.</summary>
	public sealed partial class AtlasScreen
	{
		/// <summary>The side a part's preview is drawn at on the parts card.</summary>
		public const float PartPreview = 56f;

		private void PolaroidPictureRows(Transform card, AtlasConfig.Polaroid polaroid)
		{
			string id = polaroid.id;
			foreach ((PolaroidPicture which, string label, string none) in new[] { (PolaroidPicture.Art, StudioText.Get("atlas.picture.art"), StudioText.Get("atlas.picture.none_art")), (PolaroidPicture.Locked, StudioText.Get("atlas.picture.locked"), StudioText.Get("atlas.picture.none_locked")), (PolaroidPicture.Won, StudioText.Get("atlas.picture.won"), StudioText.Get("atlas.picture.none_won")) })
			{
				PolaroidPicture picture = which;
				string named = AtlasDraft.PictureOf(polaroid, which);
				VerticalLayoutGroup block = Ui.Column(card, 4f, null, "Picture " + which);
				HorizontalLayoutGroup row = Ui.Row(block.transform, 8f, null, "Picture row");
				row.childAlignment = TextAnchor.MiddleLeft;
				VerticalLayoutGroup about = Ui.Column(row.transform, 0f, null, "About");
				Ui.Size(about, flexibleWidth: 1f).minWidth = 0f;
				Ui.Text(about.transform, label, WordsUi.TextSize, true, "text");
				string shownNone = which == PolaroidPicture.Art && polaroid.Empty ? StudioText.Get("atlas.picture.none_empty") : none;
				TextMeshProUGUI state = Ui.Text(about.transform, named == null ? shownNone : PictureWords(named), WordsUi.NoteSize, false, "muted");
				state.name = "Picture state";
				state.overflowMode = TextOverflowModes.Ellipsis;
				ThemedButton pick = WorkbenchUi.Small(row.transform, StudioText.Get("atlas.picture.pick"), () => PickPicture(id, picture), ButtonKind.Plain, 100f, 40f);
				pick.name = "Pick " + which;
				if (which == PolaroidPicture.Art)
				{
					UiAnchors.Register("atlas.picture", pick);
				}
				if (named != null)
				{
					WorkbenchUi.Small(row.transform, StudioText.Get("atlas.picture.clear"), () =>
					{
						draft.ClearPicture(id, picture);
						FillSide();
					}, ButtonKind.Plain, 80f, 40f).name = "Clear " + which;
					PictureControls(block.transform, named);
				}
			}
		}

		private void PartsSettings()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Parts");
			UiAnchors.Register("atlas.parts", card);
			WordsUi.Heading(card.transform, StudioText.Get("atlas.parts"));
			WordsUi.Note(card.transform, StudioText.Get("atlas.parts.note"));
			foreach (AtlasPart part in AtlasParts.All)
			{
				AtlasPart shownPart = part;
				string named = draft.PartOf(part);
				VerticalLayoutGroup block = Ui.Column(card.transform, 4f, null, "Part " + part);
				HorizontalLayoutGroup row = Ui.Row(block.transform, 8f, null, "Part row");
				row.childAlignment = TextAnchor.MiddleLeft;
				row.childForceExpandWidth = false;
				Image back = Ui.Fill(row.transform, "shade", 1f, "Part preview");
				back.color = StudioStage.Background;
				LayoutElement size = Ui.Size(back, PartPreview, PartPreview);
				size.minWidth = size.minHeight = PartPreview;
				ShownPicture picture = named == null ? null : AtlasPictures.Of(draft, named);
				if (picture != null)
				{
					RawImage preview = new GameObject("Picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
					preview.transform.SetParent(back.transform, false);
					Ui.Stretch(preview.rectTransform);
					preview.texture = picture.First;
					preview.uvRect = picture.Part;
					preview.raycastTarget = false;
					AspectRatioFitter fit = preview.gameObject.AddComponent<AspectRatioFitter>();
					fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
					fit.aspectRatio = picture.Pixels.y > 0f ? picture.Pixels.x / picture.Pixels.y : 1f;
					AtlasPictures.Play(preview, picture);
				}
				VerticalLayoutGroup about = Ui.Column(row.transform, 0f, null, "About");
				Ui.Size(about, flexibleWidth: 1f).minWidth = 0f;
				Ui.Text(about.transform, PartName(part), WordsUi.TextSize, true, "text").name = "Part name";
				string words = named != null ? PictureWords(named) : part == AtlasPart.Padlock && draft.NoPadlock ? StudioText.Get("atlas.parts.padlock_none") : StudioText.Get("atlas.parts.game");
				TextMeshProUGUI state = Ui.Text(about.transform, words, WordsUi.NoteSize, false, "muted");
				state.name = "Part state";
				state.overflowMode = TextOverflowModes.Ellipsis;
				FlowLayout buttons = WordsUi.Chips(block.transform, "Part buttons");
				if (part == AtlasPart.Padlock)
				{
					PadlockChoices(buttons.transform, named);
					if (named != null)
					{
						PictureControls(block.transform, named);
					}
					continue;
				}
				ThemedButton pick = WorkbenchUi.Small(buttons.transform, StudioText.Get("atlas.picture.pick"), () => PickPart(shownPart), ButtonKind.Plain, 110f, 40f);
				pick.name = "Pick part " + part;
				if (named != null)
				{
					WorkbenchUi.Small(buttons.transform, StudioText.Get("atlas.parts.use_game"), () =>
					{
						if (draft.ClearPart(shownPart))
						{
							Say(StudioText.Get("atlas.said.part_game", ("part", PartName(shownPart))));
						}
						FillSide();
					}, ButtonKind.Plain, 110f, 40f).name = "Game's part " + part;
					PictureControls(block.transform, named);
				}
			}
			WorkbenchUi.Check(card.transform, StudioText.Get("atlas.parts.sparks"), draft.Sparks, on =>
			{
				draft.SetSparks(on);
				Say(on ? StudioText.Get("atlas.said.sparks_on") : StudioText.Get("atlas.said.sparks_off"));
				FillSide();
			}, "Sparks");
		}

		/// <summary>The padlock's three choices on the parts card: the game's padlock, a picture of the atlas's own (Picture…, which picks it) or none.</summary>
		private void PadlockChoices(Transform buttons, string named)
		{
			WordsUi.Choice(buttons, StudioText.Get("atlas.parts.use_game"), named == null && !draft.NoPadlock, () =>
			{
				if (draft.ClearPart(AtlasPart.Padlock))
				{
					Say(StudioText.Get("atlas.said.part_game", ("part", PartName(AtlasPart.Padlock))));
				}
				FillSide();
			}).name = "Game's part " + AtlasPart.Padlock;
			ThemedButton pick = WordsUi.Choice(buttons, StudioText.Get("atlas.picture.pick"), named != null, () => PickPart(AtlasPart.Padlock));
			pick.name = "Pick part " + AtlasPart.Padlock;
			UiAnchors.Register("atlas.parts.pick", pick);
			WordsUi.Choice(buttons, StudioText.Get("atlas.parts.padlock_no"), draft.NoPadlock, () => UseNoPadlock()).name = "No padlock";
		}

		/// <summary>Gives the atlas's polaroids no padlock, saying so; whether it changed.</summary>
		public bool UseNoPadlock()
		{
			if (!draft.SetNoPadlock())
			{
				return false;
			}
			Say(StudioText.Get("atlas.said.padlock_none"));
			FillSide();
			return true;
		}

		/// <summary>A part's name in words.</summary>
		public static string PartName(AtlasPart part)
		{
			switch (part)
			{
				case AtlasPart.MarkerHover: return StudioText.Get("atlas.part.marker_hover");
				case AtlasPart.Padlock: return StudioText.Get("atlas.part.padlock");
				case AtlasPart.Continue: return StudioText.Get("atlas.part.continue");
				default: return StudioText.Get("atlas.part.marker");
			}
		}

		/// <summary>What one of the atlas's pictures is now, in words: read this session (still, or its frames and rate), or the mod's (its name, animated or not).</summary>
		public string PictureWords(string name)
		{
			(int frames, float fps, bool sharp)? info = draft.PictureInfo(name);
			bool read = draft.PendingArt(name) != null;
			if (info == null)
			{
				return name;
			}
			if (info.Value.frames <= 1)
			{
				return read ? StudioText.Get("atlas.picture.read") : name;
			}
			string frames = info.Value.frames.ToString(CultureInfo.InvariantCulture);
			string fps = info.Value.fps.ToString("0.##", CultureInfo.InvariantCulture);
			return read ? StudioText.Get("atlas.picture.read_animated", ("frames", frames), ("fps", fps)) : StudioText.Get("atlas.picture.animated", ("name", name), ("frames", frames), ("fps", fps));
		}

		/// <summary>Draws one of the atlas's own parts with a picture from the modder's art (still or animated), or says why it can't be one; whether it was given.</summary>
		public bool UsePart(AtlasPart part, string path)
		{
			AtlasArt art = ReadArt(path);
			if (art == null)
			{
				return false;
			}
			draft.SetPart(part, art);
			Say(StudioText.Get("atlas.said.part", ("part", PartName(part)), ("file", Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar)))));
			StudioEvents.Raise("atlas.part_given", ("atlas", draft.Id), ("part", AtlasDraft.PartKey(part)));
			FillSide();
			return true;
		}

		/// <summary>Plays one of the atlas's animated pictures at a rate (frames a second), saying so; whether it changed.</summary>
		public bool SetFps(string name, float fps)
		{
			if (!draft.SetPictureFps(name, fps))
			{
				return false;
			}
			Say(StudioText.Get("atlas.said.fps", ("fps", fps.ToString("0.##", CultureInfo.InvariantCulture))));
			FillSide();
			return true;
		}

		/// <summary>The modder's art read as an atlas's picture (AtlasArt.Read: animated when it has frames), drawn sharp when it looks like pixel art or the mod draws all its pictures sharp; null when it can't be one, said on the bar.</summary>
		public AtlasArt ReadArt(string path)
		{
			AtlasArt art = AtlasArt.Read(path, out string why);
			if (art != null)
			{
				art.Sharp = art.LooksPixelArt || AtlasPictures.ModSharp(draft.ModRoot);
				return art;
			}
			string file = Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar));
			string words = why == "missing" ? StudioText.Get("atlas.picture.missing", ("file", file)) : why == "not_art" ? StudioText.Get("atlas.picture.not_art", ("file", file)) : why == "empty" ? StudioText.Get("atlas.picture.empty", ("file", file)) : StudioText.Get("atlas.picture.unreadable", ("file", file));
			Say(words, true);
			return null;
		}

		private void PictureControls(Transform parent, string name)
		{
			(int frames, float fps, bool sharp)? info = draft.PictureInfo(name);
			if (info == null)
			{
				return;
			}
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Picture settings");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			if (info.Value.frames > 1)
			{
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("atlas.picture.fps"), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
				words.enableWordWrapping = false;
				TMP_InputField fps = RunSetupUi.Field(row.transform, StudioText.Get("atlas.picture.fps_hint"), info.Value.fps.ToString("0.##", CultureInfo.InvariantCulture), 70f);
				fps.name = "Frame rate";
				fps.onEndEdit.AddListener(text =>
				{
					if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value > 0f)
					{
						SetFps(name, value);
					}
				});
			}
			WorkbenchUi.Check(row.transform, StudioText.Get("atlas.picture.sharp"), info.Value.sharp, on =>
			{
				draft.SetPictureSharp(name, on);
				FillSide();
			}, "Sharp pixels");
		}

		private void PickPicture(string id, PolaroidPicture which)
		{
			FilePicker.Pick(app, FileUse.AtlasPicture(draft.ModRoot, null), path => UsePicture(id, which, path));
		}

		private void PickPart(AtlasPart part)
		{
			FilePicker.Pick(app, FileUse.AtlasPicture(draft.ModRoot, null), path => UsePart(part, path));
		}
	}
}
