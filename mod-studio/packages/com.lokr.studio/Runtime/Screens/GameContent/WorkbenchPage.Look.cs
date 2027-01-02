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
	/// <summary>The workbench page's part for recolouring a game body, in the body panel under its source (WorkbenchSession.Look): a line saying how it is drawn with Recolour opening the controls, then its colours (hue, saturation, brightness, each stepped or typed, and a tint from swatches or typed as hex) with Game colours again, and a shader preset (none, glow, outline, dissolve, tint or flash, each saying what it does), the game's building blocks (BlocksPart) or one from the mod's own bundles, with its colours and numbers typed; every change drawn on the stage at once.</summary>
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

		/// <summary>Whether the recolour controls are shown open now: open, for a game body or own art whose colours are listed (ArtLook), the body panel not folded (the column is then RecolourWidth wide and the controls come first in it).</summary>
		public bool LookShown => lookOpen && (session.CanRecolour || session.CanRecolourArt) && !BodyShownFolded;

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

		/// <summary>The body panel's recolour part, for a game body: how it is drawn now and Recolour (or Done), then, open, its colours and shader preset; for own art, its colours swapped in its frames (ArtLook).</summary>
		private void BodyLook(RectTransform content)
		{
			if (!session.CanRecolour)
			{
				ArtLook(content);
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
			string bundle = BundleOf(shader);
			List<LookBlock> blocks = BlockShaders.FromNode(shader);
			if (blocks != null)
			{
				parts.Add(StudioText.Get("recolour.blocks", ("blocks", BlockShaders.Line(blocks))));
			}
			else if (bundle != null)
			{
				parts.Add(StudioText.Get("recolour.bundle_shader", ("name", bundle)));
			}
			else if (!string.IsNullOrEmpty(preset) && preset != ShaderPresetSpec.NoneName)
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

		/// <summary>The name of the shader or material of the mod's bundles a "shader" draws with ("bundle"), or null for a preset or none.</summary>
		public static string BundleOf(JSONNode shader)
		{
			return shader != null && shader.IsObject && shader.HasKey(ShaderPresetSpec.BundleKey) ? shader[ShaderPresetSpec.BundleKey].Value : null;
		}

		private bool bundleAsked;

		/// <summary>The shader preset: a chip for each a unit may have (none first; not those for effects only, as the warp), one for the building-block shader (BlocksPart) and one for a shader of the mod's own bundles (BundleShaderPart), what the one picked does, then its colours (swatches or typed) and its numbers typed in the game's ranges.</summary>
		private void ShaderPart(Transform parent, JSONNode shader)
		{
			string bundle = BundleOf(shader);
			List<LookBlock> blocks = BlockShaders.FromNode(shader);
			string preset = blocks != null ? ShaderPresetSpec.BlocksKey : bundle != null ? ShaderPresetSpec.BundleKey : shader?["preset"]?.Value;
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
			ThemedButton built = WorkbenchUi.Small(chips.transform, EffectsScreen.PresetWords(ShaderPresetSpec.BlocksKey), () => SetBlocks(new List<LookBlock>(), "shader.blocks"), blocks != null ? ButtonKind.Primary : ButtonKind.Plain, 56f, 34f);
			built.name = "Shader " + ShaderPresetSpec.BlocksKey;
			Ui.Tooltip(built.gameObject, EffectsScreen.PresetAbout(ShaderPresetSpec.BlocksKey));
			UiAnchors.Register("workbench.shader.blocks", built);
			ThemedButton own = WorkbenchUi.Small(chips.transform, EffectsScreen.PresetWords(ShaderPresetSpec.BundleKey), () => PickBundleShader(null), bundle != null ? ButtonKind.Primary : ButtonKind.Plain, 56f, 34f);
			own.name = "Shader " + ShaderPresetSpec.BundleKey;
			Ui.Tooltip(own.gameObject, EffectsScreen.PresetAbout(ShaderPresetSpec.BundleKey));
			if (blocks != null)
			{
				Ui.Text(parent, EffectsScreen.PresetAbout(ShaderPresetSpec.BlocksKey), WorkbenchUi.NoteSize - 1f, false, "muted");
				BlocksPart(parent, blocks);
				return;
			}
			if (bundle != null || bundleAsked)
			{
				Ui.Text(parent, EffectsScreen.PresetAbout(ShaderPresetSpec.BundleKey), WorkbenchUi.NoteSize - 1f, false, "muted");
				BundleShaderPart(parent, shader, bundle);
				return;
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

		/// <summary>A shader of the mod's own bundles on the body (BundleShaders): a chip for each shader and material they hold (said when none), notes on the mod's bundles in plain words (none yet, a platform missing), where the one used comes from, then each colour and number its shader takes, set or typed (one equal to the material's own taken out).</summary>
		private void BundleShaderPart(Transform parent, JSONNode shader, string bundle)
		{
			List<BundleShaders.Entry> all = BundleShaders.List(session.Content ?? session.Ready(), session.ModRoot);
			if (all.Count == 0)
			{
				Ui.Text(parent, StudioText.Get("effects.bundle_shader.none_here"), WorkbenchUi.NoteSize - 1f, false, "text");
			}
			else
			{
				FlowLayout chips = SentenceView.Flow(parent, "Bundle shaders");
				chips.wordGap = 6f;
				chips.lineGap = 6f;
				foreach (BundleShaders.Entry entry in all)
				{
					string name = entry.Name;
					ThemedButton chip = WorkbenchUi.Small(chips.transform, name, () => PickBundleShader(name), string.Equals(name, bundle, StringComparison.OrdinalIgnoreCase) ? ButtonKind.Primary : ButtonKind.Plain, 56f, 34f);
					chip.name = "Bundle shader " + name;
					Ui.Tooltip(chip.gameObject, EffectsScreen.BundleShaderDetail(entry));
				}
			}
			foreach (string note in BundleShaders.Notes(session.ModRoot))
			{
				Ui.Text(parent, note, WorkbenchUi.NoteSize - 1f, false, "text");
			}
			if (bundle == null)
			{
				return;
			}
			BundleShaders.Entry used = BundleShaders.Find(session.Content ?? session.Ready(), bundle, out string problem);
			if (used == null)
			{
				Ui.Text(parent, StudioText.Get("effects.bundle_shader.not_found", ("name", bundle), ("why", problem ?? "")), WorkbenchUi.NoteSize, false, "error");
				return;
			}
			Ui.Text(parent, EffectsScreen.BundleShaderDetail(used), WorkbenchUi.NoteSize - 1f, false, "muted");
			if (!used.Draws)
			{
				Ui.Text(parent, StudioText.Get("effects.bundle_shader.cant_draw", ("shader", used.ShaderName)), WorkbenchUi.NoteSize, false, "error");
			}
			foreach (Ironhide.Legends.View.Game.ShaderPresets.Property property in used.Properties)
			{
				string key = property.name;
				used.Defaults.TryGetValue(key, out string ownValue);
				string now = shader.HasKey(key) ? shader[key].Value : ownValue;
				Ui.Text(parent, BundleShaders.Words(property), WorkbenchUi.NoteSize - 1f, false, "text");
				if (property.IsColor)
				{
					string hex = now != null && now.Length == 9 && now.EndsWith("FF", StringComparison.OrdinalIgnoreCase) ? now.Substring(0, 7) : now;
					LookSwatchRow(parent, "shader " + key, hex, picked => BundleValue(key, picked, ownValue), false);
					TypedBox.Text(parent, "shader " + key, StudioText.Get("effects.typed.colour"), hex ?? "", typed =>
					{
						string made = EffectsTyped.Hex(typed, out string why);
						return made == null ? why : BundleValue(key, made, ownValue);
					}, 120f, WorkbenchUi.NoteSize, StudioText.Get("effects.typed.colour_hint"));
				}
				else
				{
					NumberRule rule = float.IsInfinity(property.min) || float.IsInfinity(property.max) ? NumberRule.Decimal(-100000, 100000, 3) : NumberRule.Decimal(property.min, property.max, 3);
					double.TryParse(now, NumberStyles.Float, CultureInfo.InvariantCulture, out double value);
					TypedBox.Number(parent, "shader " + key, StudioText.Get("typed.own"), value, rule, typed => BundleValue(key, typed.ToString("0.###", CultureInfo.InvariantCulture), ownValue), 100f, WorkbenchUi.NoteSize);
				}
			}
		}

		/// <summary>Puts a shader of the mod's bundles on the body by its name (null: the first they hold, or, with none, only the notes saying why shown), its values its own.</summary>
		private void PickBundleShader(string name)
		{
			name = name ?? BundleShaders.List(session.Content ?? session.Ready(), session.ModRoot).FirstOrDefault()?.Name;
			bundleAsked = true;
			if (name != null)
			{
				JSONObject made = new JSONObject();
				made[ShaderPresetSpec.BundleKey] = name;
				session.SetShader(made);
				StudioEvents.Raise("body.shader");
			}
			FillBody();
		}

		/// <summary>Sets one of a bundle shader's values (taken out when it is the material's or shader's own, ownValue), when the game reads it (null), else says why, nothing changed.</summary>
		private string BundleValue(string key, string value, string ownValue)
		{
			JSONNode shader = session.Shader;
			if (shader == null)
			{
				return null;
			}
			JSONNode next = shader.Clone();
			bool colour = value.StartsWith("#", StringComparison.Ordinal);
			bool same = ownValue != null && (colour ? string.Equals(value.Length == 7 ? value + "FF" : value, ownValue, StringComparison.OrdinalIgnoreCase) : double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double a) && double.TryParse(ownValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double b) && Math.Abs(a - b) < 0.0005);
			if (same)
			{
				next.Remove(key);
			}
			else if (!colour && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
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

		/// <summary>The building-block shader on the body (BlockShaders, a unit's blocks: no warp, smooth frames or mask): ready stacks to start from, each block in its order with what it does, Switch off or on, Up, Down and Take out, its settings (colours from swatches or typed, numbers typed in the game's ranges, choices and pictures as chips, a switch), what the game would leave out, and Add a block.</summary>
		private void BlocksPart(Transform parent, List<LookBlock> blocks)
		{
			FlowLayout starts = SentenceView.Flow(parent, "Block presets");
			starts.wordGap = 6f;
			starts.lineGap = 6f;
			Ui.Text(starts.transform, StudioText.Get("blocks.start"), WorkbenchUi.NoteSize - 1f, false, "text");
			foreach (BlockShaders.Preset preset in BlockShaders.Presets.Where(p => p.GoesOn(ShaderBlockTarget.Unit)))
			{
				string id = preset.Id;
				ThemedButton chip = WorkbenchUi.Small(starts.transform, BlockShaders.PresetWords(id), () => SetBlocks(BlockShaders.PresetBlocks(id), "shader.blocks_preset", ("preset", id)), ButtonKind.Plain, 56f, 34f);
				chip.name = "Block preset " + id;
				Ui.Tooltip(chip.gameObject, BlockShaders.PresetAbout(id));
			}
			if (blocks.Count == 0)
			{
				Ui.Text(parent, StudioText.Get("blocks.empty"), WorkbenchUi.NoteSize - 1f, false, "text");
			}
			for (int i = 0; i < blocks.Count; i++)
			{
				int index = i;
				LookBlock block = blocks[i];
				bool known = ShaderBlocks.Knows(block.Name);
				string shown = known ? BlockShaders.Words(block.Name) : block.Name;
				Ui.Text(parent, block.On ? StudioText.Get("blocks.card", ("number", i + 1), ("name", shown)) : StudioText.Get("blocks.card_off", ("number", i + 1), ("name", shown)), WorkbenchUi.NoteSize, true, block.On ? "text" : "muted");
				Ui.Text(parent, known ? BlockShaders.About(block.Name) : StudioText.Get("blocks.unknown", ("name", block.Name)), WorkbenchUi.NoteSize - 2f, false, known ? "muted" : "error");
				FlowLayout tools = SentenceView.Flow(parent, "Block " + (i + 1) + " tools");
				tools.wordGap = 6f;
				WorkbenchUi.Small(tools.transform, block.On ? StudioText.Get("blocks.switch_off") : StudioText.Get("blocks.switch_on"), () => ChangeBlocks(list => list[index].On = !list[index].On, "shader.block_switched", ("block", block.Name), ("on", !block.On)), ButtonKind.Plain, 56f, 34f).name = "Switch block " + (i + 1);
				WorkbenchUi.Small(tools.transform, StudioText.Get("effects.stages.up"), () => ChangeBlocks(list => MoveBlock(list, index, -1), "shader.block_moved", ("block", block.Name)), ButtonKind.Plain, 56f, 34f).interactable = i > 0;
				WorkbenchUi.Small(tools.transform, StudioText.Get("effects.stages.down"), () => ChangeBlocks(list => MoveBlock(list, index, 1), "shader.block_moved", ("block", block.Name)), ButtonKind.Plain, 56f, 34f).interactable = i < blocks.Count - 1;
				WorkbenchUi.Small(tools.transform, StudioText.Get("effects.stages.remove"), () => ChangeBlocks(list => list.RemoveAt(index), "shader.block_removed", ("block", block.Name)), ButtonKind.Plain, 56f, 34f).name = "Take block out " + (i + 1);
				if (!block.On || !known)
				{
					continue;
				}
				foreach (ShaderBlocks.Setting setting in ShaderBlocks.SettingsOf(block.Name))
				{
					BlockSettingRow(parent, "block " + (i + 1) + " " + setting.key, block, setting, value => BlockValue(index, block.Name, setting.key, value));
				}
				if (block.Name == "layer")
				{
					Ui.Text(parent, StudioText.Get("blocks.picture_note.layer"), WorkbenchUi.NoteSize - 2f, false, "muted");
				}
			}
			foreach (string problem in BlockShaders.Problems(blocks, ShaderBlockTarget.Unit))
			{
				Ui.Text(parent, StudioText.Get("blocks.left_out", ("why", problem)), WorkbenchUi.NoteSize - 1f, false, "error");
			}
			foreach (string missing in BlockShaders.MissingPictures(blocks, session.ModRoot))
			{
				Ui.Text(parent, StudioText.Get("blocks.picture.not_found", ("name", missing)), WorkbenchUi.NoteSize - 1f, false, "error");
			}
			FlowLayout adds = SentenceView.Flow(parent, "Add a block");
			adds.wordGap = 6f;
			adds.lineGap = 6f;
			Ui.Text(adds.transform, StudioText.Get("blocks.add"), WorkbenchUi.NoteSize - 1f, true, "text");
			foreach (string name in BlockShaders.For(ShaderBlockTarget.Unit).Where(n => BlockShaders.Fits(blocks, n)))
			{
				string chosen = name;
				ThemedButton chip = WorkbenchUi.Small(adds.transform, BlockShaders.Words(name), () => ChangeBlocks(list => list.Add(new LookBlock { Name = chosen }), "shader.block_added", ("block", chosen)), ButtonKind.Plain, 56f, 34f);
				chip.name = "Add block " + name;
				Ui.Tooltip(chip.gameObject, BlockShaders.About(name));
			}
		}

		/// <summary>One setting of a body's block: its words, then swatches and a typed colour, a typed number in its range, a chip for each of its choices or pictures (and a picture of the modder's own), or a switch.</summary>
		private void BlockSettingRow(Transform parent, string name, LookBlock block, ShaderBlocks.Setting setting, Func<string, string> set)
		{
			string now = block.Get(setting.key);
			string words = BlockShaders.SettingWords(block.Name, setting.key);
			switch (setting.kind)
			{
				case ShaderBlocks.Colour:
				{
					string hex = now != null && now.Length == 9 && now.EndsWith("FF", StringComparison.OrdinalIgnoreCase) ? now.Substring(0, 7) : now;
					Ui.Text(parent, words, WorkbenchUi.NoteSize - 1f, false, "text");
					LookSwatchRow(parent, name, hex, picked => set(picked), false);
					TypedBox.Text(parent, name, StudioText.Get("effects.typed.colour"), hex ?? "", typed =>
					{
						string made = EffectsTyped.Hex(typed, out string problem);
						return made == null ? problem : set(made);
					}, 120f, WorkbenchUi.NoteSize, StudioText.Get("effects.typed.colour_hint"));
					break;
				}
				case ShaderBlocks.Number:
				{
					NumberRule rule = NumberRule.Decimal(setting.min, setting.max, 3);
					double.TryParse(now, NumberStyles.Float, CultureInfo.InvariantCulture, out double value);
					TypedBox.Number(parent, name, words, value, rule, typed => set(typed.ToString("0.###", CultureInfo.InvariantCulture)), 100f, WorkbenchUi.NoteSize);
					break;
				}
				case ShaderBlocks.Switch:
				{
					ShaderBlocks.ReadSwitch(now, out bool on);
					FlowLayout row = SentenceView.Flow(parent, name);
					row.wordGap = 6f;
					Ui.Text(row.transform, words, WorkbenchUi.NoteSize - 1f, false, "text");
					WorkbenchUi.Small(row.transform, on ? StudioText.Get("blocks.switch.yes") : StudioText.Get("blocks.switch.no"), () => set(on ? "false" : "true"), on ? ButtonKind.Primary : ButtonKind.Plain, 56f, 34f);
					break;
				}
				default:
				{
					FlowLayout row = SentenceView.Flow(parent, name);
					row.wordGap = 6f;
					row.lineGap = 6f;
					Ui.Text(row.transform, words, WorkbenchUi.NoteSize - 1f, false, "text");
					IEnumerable<(string value, string shown)> choices = setting.kind == ShaderBlocks.Choice
						? setting.choices.Select(c => (c, BlockShaders.ChoiceWords(setting.key, c)))
						: ShaderBlocks.OurPictures.Concat(BlockShaders.Pictures(session.ModRoot).Where(p => !ShaderBlocks.OurPictures.Contains(p))).Select(p => (p, BlockShaders.PictureWords(p)));
					foreach ((string value, string shown) in choices)
					{
						string chosen = value;
						WorkbenchUi.Small(row.transform, shown, () => set(chosen), string.Equals(value, now, StringComparison.OrdinalIgnoreCase) ? ButtonKind.Primary : ButtonKind.Plain, 56f, 34f).name = name + " " + value;
					}
					if (setting.kind == ShaderBlocks.Image)
					{
						WorkbenchUi.Small(row.transform, StudioText.Get("blocks.picture.own"), () => app.ShowDialog(new BlockPictureDialog(session.ModRoot, picked => set(picked))), ButtonKind.Plain, 56f, 34f).name = name + " own";
					}
					break;
				}
			}
		}

		/// <summary>Sets a body's block's setting when the game takes the value (null), else says why, nothing changed.</summary>
		private string BlockValue(int index, string block, string key, string value)
		{
			string why = BlockShaders.Check(block, key, value);
			if (why != null)
			{
				return StudioText.Sentence(StudioText.Get("effects.typed.shader_refused", ("why", why)));
			}
			ChangeBlocks(list =>
			{
				if (index < list.Count)
				{
					list[index].Values[key] = value.Trim();
				}
			}, "shader.block_changed", ("block", block), ("setting", key));
			return null;
		}

		/// <summary>Changes the body's blocks (written as the game reads them) and lays the panel out again, raising an event for the tutorials.</summary>
		private void ChangeBlocks(Action<List<LookBlock>> change, string raised, params (string name, object value)[] details)
		{
			List<LookBlock> now = BlockShaders.FromNode(session.Shader) ?? new List<LookBlock>();
			change(now);
			SetBlocks(now, raised, details);
		}

		/// <summary>Puts the building-block shader with these blocks on the body.</summary>
		private void SetBlocks(List<LookBlock> blocks, string raised, params (string name, object value)[] details)
		{
			bundleAsked = false;
			session.SetShader(BlockShaders.ToNode(blocks));
			StudioEvents.Raise("body.shader");
			StudioEvents.Raise(raised, details);
			FillBody();
		}

		private static void MoveBlock(List<LookBlock> list, int index, int step)
		{
			int to = index + step;
			if (index < 0 || index >= list.Count || to < 0 || to >= list.Count)
			{
				return;
			}
			LookBlock moved = list[index];
			list.RemoveAt(index);
			list.Insert(to, moved);
		}

		/// <summary>Puts a preset on the body (none takes the character's own away), its settings the preset's own.</summary>
		private void PickShader(string preset)
		{
			bundleAsked = false;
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
