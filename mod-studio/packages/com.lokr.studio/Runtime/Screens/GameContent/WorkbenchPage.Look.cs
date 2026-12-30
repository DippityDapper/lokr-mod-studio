using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench page's part for recolouring a game body, in the body panel under its source (WorkbenchSession.Look): a line saying how it is drawn with Recolour opening the controls, then its colours (hue, saturation, brightness, each stepped or typed, and a tint from swatches or typed as hex) with Game colours again, and a shader preset (none, glow, outline, dissolve, tint or flash, each saying what it does) with its colours and numbers typed; every change drawn on the stage at once.</summary>
	public sealed partial class WorkbenchPage
	{
		private static readonly string[] LookSwatches = { "#FFFFFF", "#FFD23F", "#FF6A3D", "#FF4D4D", "#5CD65C", "#4DA6FF", "#B266FF" };

		private bool lookOpen;

		/// <summary>The body column's width while the recolour controls are open: their colours, Done and Game colours again, each number's steps and typed box on one row, the tint's swatches on one, and the shader presets fit the panel at 1920x1080 without scrolling.</summary>
		public const float RecolourWidth = 400f;

		/// <summary>The width the recolour controls' rows have inside the wider body panel, beside its scroll bar.</summary>
		public const float RecolourRoom = RecolourWidth - 58f;

		/// <summary>Whether the recolour controls are open in the body panel.</summary>
		public bool LookOpen => lookOpen;

		/// <summary>Whether the recolour controls are shown open now: open, for a game body, the body panel not folded (the column is then RecolourWidth wide and the controls come first in it).</summary>
		public bool LookShown => lookOpen && session.CanRecolour && !BodyShownFolded;

		/// <summary>Opens or closes the recolour controls; opened, the body column shows them from its top.</summary>
		public void ToggleLook()
		{
			lookOpen = !lookOpen;
			if (lookOpen)
			{
				StudioEvents.Raise("body.recolour_opened");
			}
			FillBody();
			if (lookOpen && bodyList != null && bodyList.content != null)
			{
				bodyScroll = 0f;
				bodyList.content.anchoredPosition = new Vector2(bodyList.content.anchoredPosition.x, 0f);
			}
		}

		/// <summary>The body panel's recolour part, for a game body only: how it is drawn now and Recolour (or Done), then, open, its colours and shader preset.</summary>
		private void BodyLook(RectTransform content)
		{
			if (!session.CanRecolour)
			{
				return;
			}
			VariantDraft look = session.Look;
			JSONNode shader = session.Shader;
			VerticalLayoutGroup box = Ui.Card(content, Ui.Pad(12, 12, 8, 10), lookOpen ? 4f : 6f, "input");
			box.gameObject.name = "Recolour";
			if (!lookOpen)
			{
				TextMeshProUGUI said = Ui.Text(box.transform, LookWords(look, shader), WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
				said.name = "Recolour line";
			}
			HorizontalLayoutGroup head = Ui.Row(box.transform, 8f, null, "Recolour head");
			head.childAlignment = TextAnchor.MiddleLeft;
			ThemedButton toggle = UiAnchors.Register("workbench.recolour", WorkbenchUi.Small(head.transform, lookOpen ? StudioText.Get("recolour.done") : StudioText.Get("recolour.open"), ToggleLook, lookOpen ? ButtonKind.Primary : ButtonKind.Plain, 90f, lookOpen ? LookRow : 38f));
			toggle.name = "Recolour button";
			Ui.Tooltip(toggle.gameObject, StudioText.Get("recolour.text"));
			if (!lookOpen)
			{
				Ui.Space(head.transform);
				return;
			}
			ThemedButton plain = WorkbenchUi.Small(head.transform, StudioText.Get("recolour.game_colours"), () =>
			{
				session.ClearLook();
				FillBody();
			}, ButtonKind.Plain, 110f, LookRow);
			plain.name = "Game colours";
			plain.interactable = look != null;
			Ui.Space(head.transform);
			LookNumber(box.transform, "hue", StudioText.Get("recolour.hue", ("degrees", look?.Hue ?? 0)), look?.Hue ?? 0, EffectsTyped.Hue, step => ChangeLook(l => l.Hue += step * 15), value => ChangeLook(l => l.Hue = (int)Math.Round(value)));
			LookNumber(box.transform, "saturation", StudioText.Get("recolour.saturation", ("value", Times(look?.Saturation ?? 1))), look?.Saturation ?? 1, EffectsTyped.Saturation, step => ChangeLook(l => l.Saturation = Math.Round(Math.Max(0, l.Saturation + step * 0.1), 2)), value => ChangeLook(l => l.Saturation = value));
			LookNumber(box.transform, "brightness", StudioText.Get("recolour.brightness", ("value", Times(look?.Brightness ?? 1))), look?.Brightness ?? 1, EffectsTyped.Brightness, step => ChangeLook(l => l.Brightness = Math.Round(Math.Max(0, l.Brightness + step * 0.1), 2)), value => ChangeLook(l => l.Brightness = value));
			HorizontalLayoutGroup tint = Ui.Row(box.transform, 8f, null, "Recolour tint");
			tint.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI tintWord = Ui.Text(tint.transform, StudioText.Get("recolour.tint"), WorkbenchUi.NoteSize, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(tintWord, flexibleWidth: 1f).minWidth = 0f;
			tintWord.raycastTarget = true;
			Ui.Tooltip(tintWord.gameObject, StudioText.Get("recolour.tint_about"));
			TypedBox tinted = TypedBox.Text(tint.transform, "tint", null, look?.Tint ?? "", typed =>
			{
				if (string.IsNullOrWhiteSpace(typed))
				{
					ChangeLook(l => l.Tint = null);
					return null;
				}
				string hex = EffectsTyped.Hex(typed, out string problem);
				if (hex == null)
				{
					return problem;
				}
				ChangeLook(l => l.Tint = hex);
				return null;
			}, LookTypedWidth + 24f, LookTypedSize, StudioText.Get("effects.typed.colour_hint"));
			Ui.Tooltip(tinted.Field.gameObject, StudioText.Get("effects.typed.colour"));
			ProblemUnder(tinted, box.transform, tint.transform);
			LookSwatchRow(box.transform, "tint", look?.Tint, picked => ChangeLook(l => l.Tint = picked), true);
			ShaderPart(box.transform, shader);
		}

		/// <summary>Changes the look and lays the body panel out again where it was scrolled to.</summary>
		private void ChangeLook(Action<VariantDraft> change)
		{
			session.ChangeLook(change);
			StudioEvents.Raise("body.recoloured");
			FillBody();
		}

		/// <summary>How the body is drawn now, in words: as the game draws it, or recoloured (its hue, tint, ...) and with which shader preset.</summary>
		public static string LookWords(VariantDraft look, JSONNode shader)
		{
			List<string> parts = new List<string>();
			if (look != null && Lokr.Studio.Characters.BodyLooks.Changes(look))
			{
				if (look.Hue != 0)
				{
					parts.Add(StudioText.Get("recolour.hue", ("degrees", look.Hue)));
				}
				if (Math.Abs(look.Saturation - 1) > 1e-6)
				{
					parts.Add(StudioText.Get("recolour.saturation", ("value", Times(look.Saturation))));
				}
				if (Math.Abs(look.Brightness - 1) > 1e-6)
				{
					parts.Add(StudioText.Get("recolour.brightness", ("value", Times(look.Brightness))));
				}
				if (!string.IsNullOrEmpty(look.Tint))
				{
					parts.Add(StudioText.Get("recolour.tinted", ("colour", look.Tint)));
				}
			}
			string preset = shader?["preset"]?.Value;
			if (!string.IsNullOrEmpty(preset) && preset != ShaderPresetSpec.NoneName)
			{
				parts.Add(EffectsScreen.PresetWords(preset));
			}
			return parts.Count == 0 ? StudioText.Get("recolour.as_game") : StudioText.Get("recolour.now", ("what", StudioText.List(parts)));
		}

		private static string Times(double value)
		{
			return value.ToString("0.##", CultureInfo.InvariantCulture);
		}

		/// <summary>The width of the recolour controls' typed boxes, so a number's words, its − and + and its box share one row of the body panel.</summary>
		public const float LookTypedWidth = 64f;

		/// <summary>The text size of the recolour controls' typed boxes (their height follows it, about a row's).</summary>
		public const float LookTypedSize = WorkbenchUi.NoteSize - 2f;

		/// <summary>The height of the recolour controls' buttons: Done, Game colours again, and each number's − and +.</summary>
		public const float LookRow = 36f;

		/// <summary>One of the look's numbers on one row: its value in words, − and +, and a box to type it (why a typed one wasn't taken under the row).</summary>
		private void LookNumber(Transform parent, string name, string words, double now, NumberRule rule, Action<int> step, Action<double> typed)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 6f, null, "Recolour " + name);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI value = Ui.Text(row.transform, words, WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(value, flexibleWidth: 1f).minWidth = 0f;
			LookStep(row.transform, StudioText.Get("workbench.stats.less"), () => step(-1), "Less " + name);
			LookStep(row.transform, StudioText.Get("workbench.stats.more"), () => step(1), "More " + name);
			TypedBox box = TypedBox.Number(row.transform, name, null, now, rule, v =>
			{
				typed(v);
				return null;
			}, LookTypedWidth, LookTypedSize);
			Ui.Tooltip(box.Field.gameObject, StudioText.Get("typed.own"));
			ProblemUnder(box, parent, row.transform);
		}

		/// <summary>A recolour number's step button, a row high, its sign large enough to see.</summary>
		private static void LookStep(Transform parent, string sign, Action click, string name)
		{
			ThemedButton button = WorkbenchUi.Small(parent, sign, click, ButtonKind.Plain, LookRow, LookRow);
			button.label.fontSize = 24f;
			button.name = name;
		}

		/// <summary>Puts a typed box's problem line under the whole row it is in, rather than under the narrow box.</summary>
		private static void ProblemUnder(TypedBox box, Transform parent, Transform row)
		{
			box.Problem.transform.SetParent(parent, false);
			box.Problem.transform.SetSiblingIndex(row.GetSiblingIndex() + 1);
		}

		/// <summary>A colour swatch's size, so None and the seven swatches share one row of the recolour controls.</summary>
		public const float SwatchSize = 30f;

		/// <summary>A row of colour swatches (the one now marked, with None first when it may have none), picked given "#RRGGBB" or null.</summary>
		private static void LookSwatchRow(Transform parent, string name, string now, Action<string> picked, bool none)
		{
			FlowLayout swatches = SentenceView.Flow(parent, "Swatches " + name);
			swatches.wordGap = 4f;
			swatches.lineGap = 4f;
			if (none)
			{
				ThemedButton off = WorkbenchUi.Small(swatches.transform, StudioText.Get("recolour.no_tint"), () => picked(null), string.IsNullOrEmpty(now) ? ButtonKind.Primary : ButtonKind.Plain, 56f, SwatchSize);
				off.name = "No " + name;
			}
			foreach (string swatch in LookSwatches)
			{
				string chosen = swatch;
				ColorUtility.TryParseHtmlString(swatch, out Color color);
				Image face = Ui.Image(swatches.transform, string.Equals(now, swatch, StringComparison.OrdinalIgnoreCase) ? "input_focused" : "input", null, "Swatch " + swatch);
				Ui.Size(face, SwatchSize, SwatchSize);
				Image fill = Ui.Fill(face.transform, "text", 1f, "Colour");
				fill.color = color;
				fill.raycastTarget = false;
				Ui.Stretch(fill.rectTransform, 5f, 5f, 5f, 5f);
				Button button = face.gameObject.AddComponent<Button>();
				button.targetGraphic = face;
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					picked(chosen);
				});
			}
		}

		/// <summary>The shader presets a unit may have, none first: the game's but those for effects only (ShaderPresetSpec.EffectsOnly: the warp draws what is behind it, not the unit).</summary>
		public static IReadOnlyList<string> UnitPresets => ShaderPresetSpec.Names.Where(n => !ShaderPresetSpec.EffectsOnly.Contains(n)).ToList();

		/// <summary>The shader preset: a chip for each a unit may have (none first; not those for effects only, as the warp), what the one picked does, then its colours (swatches or typed) and its numbers typed in the game's ranges.</summary>
		private void ShaderPart(Transform parent, JSONNode shader)
		{
			string preset = shader?["preset"]?.Value;
			preset = string.IsNullOrEmpty(preset) ? ShaderPresetSpec.NoneName : preset;
			FlowLayout chips = SentenceView.Flow(parent, "Shader presets");
			chips.wordGap = 6f;
			chips.lineGap = 6f;
			TextMeshProUGUI heading = Ui.Text(chips.transform, StudioText.Get("recolour.shader"), WorkbenchUi.NoteSize, true, "text", TextAlignmentOptions.MidlineLeft);
			heading.enableWordWrapping = false;
			Ui.Size(heading, heading.preferredWidth, 34f);
			foreach (string name in UnitPresets)
			{
				string chosen = name;
				ThemedButton chip = WorkbenchUi.Small(chips.transform, EffectsScreen.PresetWords(name), () => PickShader(chosen), name == preset ? ButtonKind.Primary : ButtonKind.Plain, 56f, 34f);
				chip.name = "Shader " + name;
				Ui.Tooltip(chip.gameObject, EffectsScreen.PresetAbout(name));
			}
			if (preset == ShaderPresetSpec.NoneName || shader == null)
			{
				return;
			}
			Ui.Text(parent, EffectsScreen.PresetAbout(preset), WorkbenchUi.NoteSize - 1f, false, "muted");
			ShaderPresetSpec spec;
			try
			{
				spec = ShaderPresetSpec.FromJson(shader);
			}
			catch (FormatException exception)
			{
				Ui.Text(parent, exception.Message, WorkbenchUi.NoteSize, false, "error");
				return;
			}
			foreach (KeyValuePair<string, Color> colour in spec.Colors.OrderBy(c => c.Key == "color" ? 0 : 1).ThenBy(c => c.Key, StringComparer.Ordinal).ToList())
			{
				string key = colour.Key;
				string hex = ShaderPresetSpec.Hex(colour.Value);
				hex = hex.Length == 9 && hex.EndsWith("FF", StringComparison.OrdinalIgnoreCase) ? hex.Substring(0, 7) : hex;
				string label = EffectsScreen.ShaderKeyWords(key);
				if (key == "color")
				{
					label = StudioText.Get("effects.shader.color");
				}
				Ui.Text(parent, label, WorkbenchUi.NoteSize - 1f, false, "text");
				LookSwatchRow(parent, "shader " + key, hex, picked => ShaderValue(key, picked), false);
				TypedBox.Text(parent, "shader " + key, StudioText.Get("effects.typed.colour"), hex, typed =>
				{
					string made = EffectsTyped.Hex(typed, out string problem);
					return made == null ? problem : ShaderValue(key, made);
				}, 120f, WorkbenchUi.NoteSize, StudioText.Get("effects.typed.colour_hint"));
			}
			foreach (KeyValuePair<string, float> number in spec.Numbers.OrderBy(n => n.Key, StringComparer.Ordinal).ToList())
			{
				string key = number.Key;
				NumberRule rule = EffectsTyped.ShaderNumber(key);
				if (rule == null)
				{
					continue;
				}
				TypedBox.Number(parent, "shader " + key, EffectsScreen.ShaderKeyWords(key), number.Value, rule, value => ShaderValue(key, value.ToString("0.###", CultureInfo.InvariantCulture)), 100f, WorkbenchUi.NoteSize);
			}
		}

		/// <summary>Puts a preset on the body (none takes the character's own away), its settings the preset's own.</summary>
		private void PickShader(string preset)
		{
			if (preset == ShaderPresetSpec.NoneName)
			{
				session.SetShader(null);
			}
			else
			{
				JSONObject made = new JSONObject();
				made["preset"] = preset;
				session.SetShader(made);
				StudioEvents.Raise("body.shader");
			}
			FillBody();
		}

		/// <summary>Sets one of the shader preset's settings when the game's ShaderPresetSpec reads it (null), else says why, nothing changed.</summary>
		private string ShaderValue(string key, string value)
		{
			JSONNode shader = session.Shader;
			if (shader == null)
			{
				return null;
			}
			JSONNode next = shader.Clone();
			if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && !value.StartsWith("#", StringComparison.Ordinal))
			{
				next[key] = number;
			}
			else
			{
				next[key] = value;
			}
			try
			{
				ShaderPresetSpec.FromJson(next);
			}
			catch (FormatException exception)
			{
				return StudioText.Sentence(StudioText.Get("effects.typed.shader_refused", ("why", exception.Message)));
			}
			session.SetShader(next);
			FillBody();
			return null;
		}
	}
}
