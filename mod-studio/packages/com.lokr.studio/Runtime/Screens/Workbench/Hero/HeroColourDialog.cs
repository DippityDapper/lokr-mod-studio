using System;
using System.Collections.Generic;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A colour of the modder's own behind a hero's portrait on the hero bar (PortraitBackgroundColor): its hex typed (#rrggbb, rrggbb or #rgb; why not said under it), or picked from the program's own picker (twelve hues in five shades, and greys), the colour shown large as it is now; Use sets it, Cancel leaves it.</summary>
	public sealed class HeroColourDialog : StudioPage
	{
		/// <summary>The hues the picker's columns show, in degrees.</summary>
		public static readonly int[] Hues = { 0, 30, 45, 60, 90, 120, 160, 190, 210, 240, 270, 310 };

		/// <summary>The shades the picker's rows show: (saturation, value) from light to dark.</summary>
		public static readonly (float saturation, float value)[] Shades = { (0.35f, 0.95f), (0.55f, 0.8f), (0.6f, 0.62f), (0.65f, 0.47f), (0.7f, 0.32f) };

		private readonly Action<string> used;

		private string chosen;

		private Image preview;

		private TextMeshProUGUI shown;

		/// <summary>The dialog opening on a colour (six hex digits, or null for the base's), used given the six hex digits chosen.</summary>
		public HeroColourDialog(string now, Action<string> used)
		{
			chosen = string.IsNullOrEmpty(now) ? CharacterPortraits.DefaultBackground : now;
			this.used = used;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("hero.colour.title");

		/// <summary>The colour chosen now (six hex digits).</summary>
		public string Chosen => chosen;

		/// <summary>The picker's colours in order, row by row (each hue in a shade, then the greys), as six hex digits.</summary>
		public static List<string> Picks()
		{
			List<string> picks = new List<string>();
			foreach ((float saturation, float value) in Shades)
			{
				foreach (int hue in Hues)
				{
					picks.Add(ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(hue / 360f, saturation, value)).ToLowerInvariant());
				}
			}
			for (int i = 0; i < Hues.Length; i++)
			{
				float grey = 0.9f - i * 0.8f / (Hues.Length - 1);
				picks.Add(ColorUtility.ToHtmlStringRGB(new Color(grey, grey, grey)).ToLowerInvariant());
			}
			return picks;
		}

		/// <summary>Takes a typed colour (OwnValues.Colour): null when it is taken (shown, not yet used), else why not.</summary>
		public string Type(string typed)
		{
			string hex = OwnValues.Colour(typed, out string problem);
			if (hex == null)
			{
				return problem;
			}
			Pick(hex);
			return null;
		}

		/// <summary>Lays out the explanation, the colour now with its hex typed, the picker, and Cancel and Use.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("hero.colour.text"), WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup now = Ui.Row(panel, 14f, null, "Colour now");
			preview = Ui.Image(now.transform, StudioTheme.Current.HasSprite("swatch") ? "swatch" : "card", Color.white, "Preview");
			Ui.Size(preview, 72f, 72f).minWidth = 72f;
			VerticalLayoutGroup words = Ui.Column(now.transform, 4f);
			Ui.Size(words, flexibleWidth: 1f);
			shown = Ui.Text(words.transform, "", WorkbenchUi.RowSize, true, "text");
			TypedBox.Text(words.transform, "colour", StudioText.Get("hero.colour.hex"), StudioText.Get("hero.colour.shown", ("hex", chosen)), Type, 150f, WorkbenchUi.NoteSize, "#5a6b8c");
			GridLayoutGroup grid = Ui.Node("Picker", panel).gameObject.AddComponent<GridLayoutGroup>();
			grid.cellSize = new Vector2(34f, 34f);
			grid.spacing = new Vector2(6f, 6f);
			grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			grid.constraintCount = Hues.Length;
			List<string> picks = Picks();
			Ui.Size(grid, Hues.Length * 40f, (picks.Count / Hues.Length) * 40f);
			foreach (string pick in picks)
			{
				string colour = pick;
				Image square = Ui.Image(grid.transform, StudioTheme.Current.HasSprite("swatch") ? "swatch" : "card", Tint(colour), "Pick " + colour);
				Button button = square.gameObject.AddComponent<Button>();
				button.targetGraphic = square;
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					Pick(colour);
				});
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f).name = "Cancel";
			Ui.Button(buttons.transform, StudioText.Get("common.use"), () =>
			{
				app.CloseDialog();
				used?.Invoke(chosen);
			}, ButtonKind.Primary, 170f).name = "Use";
			Show();
		}

		private void Pick(string hex)
		{
			chosen = hex;
			Show();
		}

		private void Show()
		{
			if (preview != null)
			{
				preview.color = Tint(chosen);
			}
			if (shown != null)
			{
				shown.text = StudioText.Get("hero.colour.shown", ("hex", chosen));
			}
		}

		private static Color Tint(string hex)
		{
			ArtTint tint = ArtTint.FromHex(hex) ?? ArtTint.FromHex(CharacterPortraits.DefaultBackground).Value;
			return new Color((float)tint.R, (float)tint.G, (float)tint.B);
		}
	}
}
