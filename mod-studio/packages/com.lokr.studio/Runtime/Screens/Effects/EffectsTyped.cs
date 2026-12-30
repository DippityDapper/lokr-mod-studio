using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>What the effects screen's typed values may be (B1): each setting's range as the game copes with it (its readers: ModEffects for fx.json, ParticleFormat for particles, ModVariantLooks for variants, ShaderPresetSpec for shader presets), colours typed as hex, attach points and events named by the modder, and the colour grid beside the swatches. Docs: mod-studio/docs/effects.md.</summary>
	public static class EffectsTyped
	{
		private static readonly Regex HexColour = new Regex("^#?([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$");

		private static readonly Regex PointName = new Regex("^[A-Za-z0-9_][A-Za-z0-9_ .\\-]*$");

		private static readonly Regex EventName = new Regex("^[A-Za-z0-9_][A-Za-z0-9_.\\-]*$");

		/// <summary>The longest name of an attach point or event taken.</summary>
		public const int MostNameLength = 64;

		/// <summary>A sprite effect's or projectile's size, a percentage of a hero's height to three decimals (pixel art drawn several texels a pixel needs the fractions).</summary>
		public static readonly NumberRule SizePercent = NumberRule.Decimal(1, 5000, 3);

		/// <summary>A ray's width, a whole percentage of a hero's height (the game's most is 20 units).</summary>
		public static readonly NumberRule RayWidth = NumberRule.Wholes(1, 2000);

		/// <summary>How fast a ray's picture moves along it, in its lengths a second (backward below 0; the game's most is 100).</summary>
		public static readonly NumberRule RayScroll = NumberRule.Decimal(-100, 100);

		/// <summary>A lightning's width, a whole percentage of a hero's height.</summary>
		public static readonly NumberRule BoltWidth = NumberRule.Wholes(1, 2000);

		/// <summary>How far a lightning zigzags, a whole percentage of its length (0 a straight line, 100 the most).</summary>
		public static readonly NumberRule BoltJitter = NumberRule.Wholes(0, 100);

		/// <summary>Frames a second a look's frames play at, to three decimals (a frame's time in milliseconds gives fractions: 70 ms is 14.286; the game takes any; past 240 no screen shows them).</summary>
		public static readonly NumberRule Fps = NumberRule.Decimal(0.1, 240, 3);

		/// <summary>Frames a second a stage's frames play at, to three decimals (the game's stages take 0.1 to 120).</summary>
		public static readonly NumberRule StageFps = NumberRule.Decimal(0.1, 120, 3);

		/// <summary>How long an effect lasts in seconds, or 0 (its frames' words) for as long as its frames take.</summary>
		public static NumberRule Duration => NumberRule.Decimal(0.05, 60).With(0, StudioText.Get("effects.typed.its_frames"));

		/// <summary>An effect's draw order (fx.json "sortingOrder", a renderer's whole number).</summary>
		public static readonly NumberRule SortingOrder = NumberRule.Wholes(-32768, 32767);

		/// <summary>A camera shake's strength, as a percentage of the game's shake to one decimal (at most five times it).</summary>
		public static readonly NumberRule ShakeStrength = NumberRule.Decimal(1, 500, 1);

		/// <summary>A time a stage waits, plays or a shake lasts, or the fight waits at most, in seconds to three decimals (the game's most is 10).</summary>
		public static readonly NumberRule Seconds = NumberRule.Decimal(0.01, 10, 3);

		/// <summary>Particles made a second.</summary>
		public static readonly NumberRule Rate = NumberRule.Decimal(0.1, 2000, 1);

		/// <summary>Particles a second a layer makes beside its bursts (0: only its bursts).</summary>
		public static readonly NumberRule RateWithBursts = NumberRule.Decimal(0, 2000, 1);

		/// <summary>Particles made at once.</summary>
		public static readonly NumberRule Burst = NumberRule.Wholes(1, 2000);

		/// <summary>How long each particle lives, in seconds (the game's least is 0.001).</summary>
		public static readonly NumberRule Lifetime = NumberRule.Decimal(0.01, 30);

		/// <summary>How fast particles fly (negative: towards the middle).</summary>
		public static readonly NumberRule ParticleSpeed = NumberRule.Decimal(-50, 50);

		/// <summary>How big particles are.</summary>
		public static readonly NumberRule ParticleSize = NumberRule.Decimal(0.01, 20);

		/// <summary>The size of the shape particles come from (the game's least is 0.0001).</summary>
		public static readonly NumberRule Radius = NumberRule.Decimal(0.001, 20, 3);

		/// <summary>A cone's angle in degrees (the game takes 0 to 90).</summary>
		public static readonly NumberRule Angle = NumberRule.Decimal(0, 90, 1);

		/// <summary>How long a particle effect makes particles, in seconds (the game's least is 0.05).</summary>
		public static readonly NumberRule ParticleDuration = NumberRule.Decimal(0.05, 100);

		/// <summary>Gravity on particles (negative lifts them).</summary>
		public static readonly NumberRule Gravity = NumberRule.Decimal(-10, 10);

		/// <summary>A variant's turn of the colour wheel in degrees (the game takes −360 to 360; kept as the same turn from −180 to 179).</summary>
		public static readonly NumberRule Hue = NumberRule.Wholes(-360, 360);

		/// <summary>A variant's colour strength (the game takes 0 to 10).</summary>
		public static readonly NumberRule Saturation = NumberRule.Decimal(0, 10);

		/// <summary>A variant's brightness (the game takes 0 to 10).</summary>
		public static readonly NumberRule Brightness = NumberRule.Decimal(0, 10);

		/// <summary>A whole particle effect's width or height, times its layers' (a negative one mirrors it).</summary>
		public static readonly NumberRule MirroredScale = NumberRule.Decimal(-20, 20);

		/// <summary>A variant's size, both ways or its width or height alone.</summary>
		public static readonly NumberRule VariantScale = NumberRule.Decimal(0.05, 20);

		/// <summary>A variant's speed (the game takes 0.01 to 100).</summary>
		public static readonly NumberRule VariantSpeed = NumberRule.Decimal(0.01, 100);

		/// <summary>The range of each shader preset number, as the game's ShaderPresetSpec checks it (width, intensity, speed, amount, edgeWidth, scale; a warp's pinch, swirl, ripple, wavelength).</summary>
		public static readonly IReadOnlyDictionary<string, (double least, double most)> ShaderRanges = new Dictionary<string, (double, double)>
		{
			["width"] = (0, 32),
			["intensity"] = (0, 8),
			["speed"] = (0, 30),
			["amount"] = (0, 1),
			["edgeWidth"] = (0, 0.5),
			["scale"] = (0.1, 100),
			["pinch"] = (-1, 1),
			["swirl"] = (-1, 1),
			["ripple"] = (0, 1),
			["wavelength"] = (0.02, 10)
		};

		/// <summary>The rule of a shader preset's number (its game range, three decimals), or null for a key the game has no range for.</summary>
		public static NumberRule ShaderNumber(string key)
		{
			return ShaderRanges.TryGetValue(key ?? "", out (double least, double most) range) ? NumberRule.Decimal(range.least, range.most, 3) : null;
		}

		/// <summary>A colour typed as hex ("#FFD23F", "ffd23f", or with its opacity "#FFD23F80") as the files write it ("#FFD23F", upper case), or null with why not in problem.</summary>
		public static string Hex(string typed, out string problem)
		{
			string text = (typed ?? "").Trim();
			Match match = HexColour.Match(text);
			if (!match.Success)
			{
				problem = StudioText.Sentence(text.Length == 0 ? StudioText.Get("effects.typed.colour_empty") : StudioText.Get("effects.typed.colour_wrong", ("typed", text)));
				return null;
			}
			problem = null;
			return "#" + match.Groups[1].Value.ToUpperInvariant();
		}

		/// <summary>Why an attach point can't be named this (a sentence), or null: empty, too long, or letters other than a to z, digits, spaces, _, - and . (the names of a body's points).</summary>
		public static string PointProblem(string name)
		{
			string text = (name ?? "").Trim().TrimStart('#');
			return text.Length == 0 ? StudioText.Sentence(StudioText.Get("effects.typed.point_empty")) : text.Length > MostNameLength || !PointName.IsMatch(text) ? StudioText.Sentence(StudioText.Get("effects.typed.point_wrong", ("typed", text), ("most", MostNameLength))) : null;
		}

		/// <summary>Why an event can't be named this (a sentence), or null: empty, too long, or a space or a letter other than a to z, digits, _, - and . (the names an animation's events have).</summary>
		public static string EventProblem(string name)
		{
			string text = (name ?? "").Trim();
			return text.Length == 0 ? StudioText.Sentence(StudioText.Get("effects.typed.event_empty")) : text.Length > MostNameLength || !EventName.IsMatch(text) ? StudioText.Sentence(StudioText.Get("effects.typed.event_wrong", ("typed", text), ("most", MostNameLength))) : null;
		}

		/// <summary>A range as its typed box shows it: one number, or "0.2 to 0.6" in the language in use.</summary>
		public static string RangeText(ParticleRange range, NumberRule rule)
		{
			return range.Single ? TypedNumber.Show(range.Min, rule) : TypedNumber.Show(range.Min, rule) + " " + StudioText.Get("typed.range_word") + " " + TypedNumber.Show(range.Max, rule);
		}

		/// <summary>The colours of the grid: twelve hues round the wheel, each dark, deep, bright and pale, then greys from black to white, as "#RRGGBB".</summary>
		public static IReadOnlyList<string> GridColours()
		{
			List<string> colours = new List<string>();
			(float saturation, float value)[] tones = { (1f, 0.45f), (1f, 0.75f), (0.85f, 1f), (0.4f, 1f) };
			foreach ((float saturation, float value) in tones)
			{
				for (int hue = 0; hue < 12; hue++)
				{
					colours.Add("#" + ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(hue / 12f, saturation, value)));
				}
			}
			for (int grey = 0; grey < 12; grey++)
			{
				float v = grey / 11f;
				colours.Add("#" + ColorUtility.ToHtmlStringRGB(new Color(v, v, v)));
			}
			return colours;
		}

		/// <summary>Lays the colour grid in a popover's panel (GridColours, the one now marked), picked given the colour clicked ("#RRGGBB"), the popover closed.</summary>
		public static void Grid(Popover popover, RectTransform panel, string now, Action<string> picked)
		{
			GridLayoutGroup grid = Ui.Node("Colour grid", panel).gameObject.AddComponent<GridLayoutGroup>();
			grid.cellSize = new Vector2(30f, 30f);
			grid.spacing = new Vector2(4f, 4f);
			grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			grid.constraintCount = 12;
			Ui.Size(grid, 12 * 34f - 4f, 5 * 34f - 4f);
			foreach (string colour in GridColours())
			{
				string chosen = colour;
				ColorUtility.TryParseHtmlString(colour, out Color shown);
				Image face = Ui.Image(grid.transform, string.Equals((now ?? "").Length >= 7 ? now.Substring(0, 7) : now, colour, StringComparison.OrdinalIgnoreCase) ? "input_focused" : "input", null, "Grid colour");
				Image fill = Ui.Fill(face.transform, "text", 1f, "Colour");
				fill.color = shown;
				fill.raycastTarget = false;
				Ui.Stretch(fill.rectTransform, 4f, 4f, 4f, 4f);
				Button button = face.gameObject.AddComponent<Button>();
				button.targetGraphic = face;
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					popover.Close();
					picked(chosen);
				});
			}
			TextMeshProUGUI note = Ui.Text(panel, StudioText.Get("effects.typed.grid_note"), 16f, false, "muted");
			note.name = "Grid note";
		}
	}
}
