using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;
using Lokr.Studio.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The effects screen's settings column: for a sprite effect or projectile its art, its flight or its place, time and sound, size, speed, shader preset, camera shake and whether the fight waits for it, or its stages (EffectsScreen.Stages); for a particle effect its picture, colour, amount, life, speed, size, shape, gravity, blend and place (a file with layers or Unity's modules shown as its own); for a variant its base, hue, saturation, brightness, tint, size, speed and sound. Every change goes to the session at once (written into the mod, played again).</summary>
	public sealed partial class EffectsScreen
	{
		private static readonly string[] Swatches = { "#FFFFFF", "#FFD23F", "#FF6A3D", "#FF4D4D", "#5CD65C", "#4DA6FF", "#B266FF" };

		private static readonly double[] Durations = { 0.25, 0.5, 0.75, 1, 1.5, 2, 3, 4 };

		/// <summary>The settings of the look open, or with none, what to do first; a popover open under one of its chips is put under that chip again (its new one), or closed when it is gone.</summary>
		private void FillSettings()
		{
			RunSetupUi.Clear(settingsBox);
			chips = 0;
			FillSettingsNow();
			if (OpenPopover != null && popoverChip >= chips)
			{
				ClosePopover();
			}
		}

		private void FillSettingsNow()
		{
			if (session == null)
			{
				Ui.Text(settingsBox, StudioText.Get("effects.empty.title"), 22f, true, "text");
				Ui.Text(settingsBox, StudioText.Get("effects.empty.text"), 18f, false, "muted");
				return;
			}
			SideOrUnder head = SideOrUnder.Make(settingsBox, 10f, 6f, "Name and Delete");
			head.childAlignment = TextAnchor.MiddleLeft;
			head.underRight = true;
			TextMeshProUGUI shownName = Ui.Text(head.transform, session.Shown, 24f, true, "text", TextAlignmentOptions.MidlineLeft);
			TextLines.Name(shownName, 2);
			Ui.Size(shownName, flexibleWidth: 1f).minWidth = 0f;
			Ui.Button(head.transform, StudioText.Get("effects.delete.button"), AskDelete, ButtonKind.Danger, 0f);
			head.measured = new[] { shownName.rectTransform };
			Ui.Text(settingsBox, StudioText.Get("effects.settings.name_note", ("kind", KindWords(session.Kind, session.Form))), 16f, false, "muted");
			VariantOffer();
			switch (session.Form)
			{
				case LookForm.Particles:
					ParticleSettings(session.Particles);
					break;
				case LookForm.Variant:
					VariantSettings(session.Variant);
					break;
				default:
					SpriteSettings(session.Draft);
					break;
			}
			FileJson();
		}

		private string fileOpened;

		private string fileOpenedFor;

		/// <summary>The look's own file as JSON at the end of its settings (CodeBox): everything the game reads for it, what Mod Studio has no setting for too (curves, gradients, layers, modules, multipliers), written when typing ends and it reads (EffectsSession.ReplaceFile), Undo my changes going back to the file as it was when the look was opened, Bigger opening it full size.</summary>
		private void FileJson()
		{
			string path = session.FilePath;
			string text;
			try
			{
				text = File.Exists(path) ? File.ReadAllText(path) : null;
			}
			catch (IOException)
			{
				text = null;
			}
			if (text == null)
			{
				return;
			}
			string shown = CodeEdit.Spaced(text).TrimEnd('\n');
			if (fileOpenedFor != session.ModRoot + "|" + session.Name)
			{
				fileOpened = shown;
				fileOpenedFor = session.ModRoot + "|" + session.Name;
			}
			string file = (path.StartsWith(session.ModRoot, StringComparison.Ordinal) ? path.Substring(session.ModRoot.Length) : Path.GetFileName(path)).TrimStart(Path.DirectorySeparatorChar, '/').Replace('\\', '/');
			Heading(StudioText.Get("effects.file.heading"));
			Note(StudioText.Get("effects.file.note", ("file", file)));
			CodeBox.Make(settingsBox, new CodeBoxOptions
			{
				Language = CodeLanguage.Json,
				Text = shown,
				Original = fileOpened,
				Title = StudioText.Get("effects.file.title", ("name", session.Shown), ("file", file)),
				LeastLines = 4,
				MostHeight = 420f,
				Apply = typed => session.ReplaceFile(typed)
			});
		}

		/// <summary>Making a variant of the look open, at the top of its settings: the button making one of it, and what a variant is (a copy in other colours, size or speed that follows this one).</summary>
		private void VariantOffer()
		{
			string name = session.Name;
			LookKind kind = session.Kind;
			SentenceView.WrapChip(settingsBox, StudioText.Get("effects.variant.offer_button", ("name", session.Shown)), "text", () => AskVariant(kind, name));
			Note(StudioText.Get("effects.variant.offer_text", ("name", session.Shown)));
		}

		/// <summary>A sprite effect's or projectile's settings: its art, its flight or its place, time and sound, size, speed and shader preset.</summary>
		private void SpriteSettings(LookDraft draft)
		{
			if (draft.Staged)
			{
				StagedSettings(draft);
				ShaderSetting(draft);
				return;
			}
			if (draft.Kind == LookKind.Projectile)
			{
				ProjectileSettings(draft);
			}
			else
			{
				ArtSetting();
				WhereAndWhen(draft);
				SizeSetting(draft);
				SpeedSetting(draft);
			}
			ShaderSetting(draft);
			ShakeAndWaits(draft);
			if (draft.Kind == LookKind.Effect)
			{
				StagesOffer();
			}
		}

		private void Heading(string text)
		{
			Ui.Text(settingsBox, text, 19f, true, "text");
		}

		private void Note(string text, string color = "muted")
		{
			Ui.Text(settingsBox, text, 16f, false, color);
		}

		private RectTransform ChoiceChip(string text, Action<RectTransform> open)
		{
			ThemedButton chip = SentenceView.WrapChip(settingsBox, text, "slotNumber", null);
			RectTransform anchor = (RectTransform)chip.transform;
			int index = chips++;
			if (index == popoverChip && OpenPopover != null)
			{
				OpenPopover.Anchor = anchor;
			}
			chip.onClick.AddListener(() =>
			{
				ClosePopover();
				open(anchor);
				popoverChip = OpenPopover != null ? index : -1;
			});
			return anchor;
		}

		private void Choices(RectTransform anchor, string title, IEnumerable<(string label, string note, bool current, Action pick)> rows, float most = 420f, int keepLast = 0)
		{
			List<(string, string, bool, Action)> list = rows.ToList();
			string search = list.Count - keepLast >= SearchFrom ? StudioText.Get("effects.picker.search") : null;
			popover = Popover.Show(popLayer, anchor, title, (pop, panel) => Popover.Choices(pop, panel, list, most, search, keepLast));
		}

		/// <summary>How many choices a popover of the screen's offers before it has a search box over them (the mod's particle effects, pictures, ...).</summary>
		public const int SearchFrom = 10;

		/// <summary>Where the art comes from, the animation picked in it (a chip to pick another when it holds several), its frames and size, how it was last read, and Change art.</summary>
		private void ArtSetting()
		{
			Heading(StudioText.Get("effects.settings.art"));
			LookSource source = session.Source;
			(int width, int height) = session.FrameSize();
			if (source == null)
			{
				Note(StudioText.Get("effects.art.none"));
			}
			else
			{
				Note(StudioText.Get("effects.art.from", ("file", Path.GetFileName(source.Path.TrimEnd(Path.DirectorySeparatorChar)))), "text");
				List<ArtAnimationInfo> animations = session.ArtAnimations();
				if (animations.Count > 1)
				{
					string shown = source.Animation ?? animations[0].ArtistName;
					ChoiceChip(StudioText.Get("effects.art.animation", ("name", shown)), anchor => Choices(anchor, StudioText.Get("effects.ask.animation"), animations.Select(a => (a.ArtistName, StudioText.Plural("effects.art.animation_frames", a.Frames), a.ArtistName == shown, (Action)(() =>
					{
						string why = session.UseArt(session.Source.Path, a.ArtistName);
						if (why != null)
						{
							Debug.LogWarning("STUDIO_EFFECTS " + why);
						}
					})))));
				}
			}
			Note(StudioText.Plural("effects.art.frames", session.FrameCount, ("width", width), ("height", height)));
			if (source != null && session.Draft != null)
			{
				DetailSetting(null, session.ArtDetail, session.Draft.Kind, width, height, session.ArtMemory, session.FrameCount, d => session.SetDetail(d));
			}
			if (session.Draft?.Shader?.Preset == Warp)
			{
				Note(StudioText.Get("effects.shader.warp.mask_frames"), "text");
			}
			if (session.ArtUpdate != null && session.ArtUpdate.Report != null && session.ArtUpdate.Files.Count > 0)
			{
				Note(StudioText.Get("workbench.art.updated", ("seconds", (session.ArtUpdate.SaveToWrittenMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture))));
			}
			if (session.ArtProblem != null)
			{
				Note(session.ArtProblem, "error");
			}
			ArtNote problem = session.ArtReport?.Notes.All.FirstOrDefault(n => n.Severity == ArtSeverity.Error);
			if (problem != null)
			{
				Note(StudioText.Sentence(ArtWords.Text(problem)), "error");
			}
			SentenceView.WrapChip(settingsBox, StudioText.Get("effects.art.change"), "text", () => app?.ShowDialog(new LookArtDialog(session, () => Changed(true))));
		}

		/// <summary>A projectile's template: the chip opening the game's projectiles (each flown on the stage as it is picked; a ray making it a ray of its art, a lightning a lightning; those the game can't draw the art on greyed, saying why), how it flies, whether it spins (naming ones that do when it doesn't) and leaves a trail, and when the game can't draw the art on it, why.</summary>
		private void FliesLike(LookDraft draft)
		{
			Heading(StudioText.Get("effects.settings.flies_like"));
			ChoiceChip(LookNames.Words(draft.Template), anchor => popover = LookPicker.Show(popLayer, anchor, StudioText.Get("effects.ask.flies_like"), LookKind.Projectile, session.Draft.Template, content, true, false, true, picked =>
			{
				if (!string.IsNullOrEmpty(picked))
				{
					Said(session.FlyLike(picked));
				}
			}, null, true));
			LookEntry template = GameLooks.Projectile(draft.Template);
			if (template == null)
			{
				Note(StudioText.Get("effects.flies.unknown", ("template", draft.Template)), "error");
				return;
			}
			if (!template.CarriesArt)
			{
				Note(StudioText.Get("effects.flies.cant_carry", ("template", LookNames.Words(template.Name)), ("why", LookPicker.ArtWords(template.Art))), "error");
			}
			if (template.IsRay || template.IsLightning)
			{
				Note(template.IsRay ? StudioText.Get("effects.flies.ray") : StudioText.Get("effects.flies.lightning"), "text");
				return;
			}
			Note(StudioText.Get("effects.flies.how", ("flight", MotionWords(template.Motion))), "text");
			if (template.Spins)
			{
				Note(StudioText.Get("effects.flies.spins"));
			}
			else
			{
				List<string> spinners = GameLooks.Spinners().Select(p => LookNames.Words(p.Name)).ToList();
				Note(spinners.Count > 0 ? StudioText.Get("effects.flies.no_spin_these", ("projectiles", StudioText.List(spinners))) : StudioText.Get("effects.flies.no_spin"));
			}
			if (template.Trail)
			{
				Note(StudioText.Get("effects.flies.trail"));
				TrailSetting(draft);
			}
		}

		/// <summary>What becomes of the template's trail (the projectile.json "trail"): its pictures drawn as this one's first frame (the default), the game's as they are, or none; each choice saying what it does.</summary>
		private void TrailSetting(LookDraft draft)
		{
			Heading(StudioText.Get("effects.settings.trail"));
			string now = ModAssets.ProjectileTrails.Contains(draft.Trail) ? draft.Trail : ModAssets.OwnTrail;
			ChoiceChip(TrailWords(now), anchor => Choices(anchor, StudioText.Get("effects.ask.trail"), ModAssets.ProjectileTrails.Select(t => (TrailWords(t), TrailAbout(t), t == now, (Action)(() => session.Change(d => d.Trail = t))))));
			Note(TrailAbout(now));
		}

		/// <summary>A trail choice in words.</summary>
		public static string TrailWords(string trail)
		{
			return trail == ModAssets.TemplateTrail ? StudioText.Get("effects.trail.template") : trail == ModAssets.NoTrail ? StudioText.Get("effects.trail.none") : StudioText.Get("effects.trail.own");
		}

		/// <summary>What a trail choice does, in words.</summary>
		public static string TrailAbout(string trail)
		{
			return trail == ModAssets.TemplateTrail ? StudioText.Get("effects.trail.template_about") : trail == ModAssets.NoTrail ? StudioText.Get("effects.trail.none_about") : StudioText.Get("effects.trail.own_about");
		}

		/// <summary>How a projectile flies, in words.</summary>
		public static string MotionWords(string motion)
		{
			return motion == LookMotions.Arc ? StudioText.Get("effects.motion.arc") : motion == LookMotions.Swerve ? StudioText.Get("effects.motion.swerve") : StudioText.Get("effects.motion.straight");
		}

		/// <summary>An effect's attach point (the caster's body's points) and whether it stays put, when it shows on its caster, whether it repeats, how long it lasts and its sound.</summary>
		private void WhereAndWhen(LookDraft draft)
		{
			string caster = CasterName();
			Heading(StudioText.Get("effects.settings.where"));
			PointChip(draft.AttachPoint, caster, p => session.Change(d => d.AttachPoint = p));
			TypeName("point", StudioText.Get("effects.typed.point"), draft.AttachPoint, EffectsTyped.PointProblem, p => session.Change(d => d.AttachPoint = p), StudioText.Get("effects.typed.point_hint"));
			Toggle(StudioText.Get("effects.where.detached"), draft.Detached, on => session.Change(d => d.Detached = on));
			Heading(StudioText.Get("effects.settings.when"));
			ChoiceChip(draft.StartEvent != null ? StudioText.Get("effects.typed.on_event", ("event", draft.StartEvent)) : TimingWords(draft.Timing, caster), anchor => Choices(anchor, StudioText.Get("effects.ask.when"), new[] { LookTiming.AtStart, LookTiming.AtAction }.Select(t => (TimingWords(t, caster), (string)null, t == session.Draft.Timing && session.Draft.StartEvent == null, (Action)(() => session.Change(d =>
			{
				d.StartEvent = null;
				d.Timing = t;
			}))))));
			TypeName("event", StudioText.Get("effects.typed.event"), draft.StartEvent ?? "", EffectsTyped.EventProblem, e => session.Change(d => d.StartEvent = e), StudioText.Get("effects.typed.event_hint"));
			Note(StudioText.Get("effects.typed.event_note", ("caster", caster)));
			Note(StudioText.Get("effects.when.on_hit"));
			Toggle(StudioText.Get("effects.repeats", ("caster", caster)), draft.Loops, on => session.Change(d => d.Loops = on));
			if (draft.Loops)
			{
				Note(StudioText.Get("effects.repeats.note"));
			}
			Heading(StudioText.Get("effects.settings.how_long"));
			Stepper(draft.Duration.HasValue ? StudioText.Get("effects.how_long.seconds", ("seconds", Seconds(draft.Duration.Value))) : StudioText.Get("effects.how_long.frames"), draft.Duration.HasValue ? StudioText.Get("effects.how_long.set") : StudioText.Get("effects.how_long.frames_meaning", ("seconds", Seconds(session.FramesSeconds))), step => session.Change(d => d.Duration = StepDuration(d.Duration, step)), step => step < 0 ? draft.Duration.HasValue : !draft.Duration.HasValue || draft.Duration.Value < Durations[Durations.Length - 1]);
			TypeNumber("how long", draft.Duration ?? 0, EffectsTyped.Duration, value => session.Change(d => d.Duration = value > 0 ? value : (double?)null));
			Heading(StudioText.Get("effects.typed.draw_order"));
			int order = draft.SortingOrder ?? LookDraft.DefaultSortingOrder;
			Stepper(order.ToString(CultureInfo.InvariantCulture), StudioText.Get("effects.typed.draw_order_meaning", ("usual", LookDraft.DefaultSortingOrder)), step => session.Change(d => d.SortingOrder = Mathf.Clamp((d.SortingOrder ?? LookDraft.DefaultSortingOrder) + step, (int)EffectsTyped.SortingOrder.Least, (int)EffectsTyped.SortingOrder.Most)), step => step < 0 ? order > EffectsTyped.SortingOrder.Least : order < EffectsTyped.SortingOrder.Most);
			TypeNumber("draw order", order, EffectsTyped.SortingOrder, value => session.Change(d => d.SortingOrder = (int)Math.Round(value) == LookDraft.DefaultSortingOrder ? (int?)null : (int)Math.Round(value)));
			SoundSetting(draft.Sound, picked => session.Change(d => d.Sound = picked));
		}

		private void PointChip(string point, string caster, Action<string> picked)
		{
			ChoiceChip(PointWords(point), anchor =>
			{
				List<string> points = stage?.AttachPoints() ?? StageLooks.Usual.ToList();
				if (!points.Contains(point))
				{
					points.Insert(0, point);
				}
				Choices(anchor, StudioText.Get("effects.ask.where", ("caster", caster)), points.Select(p => (PointWords(p), (string)null, p == point, (Action)(() => picked(p)))), 360f);
			});
		}

		private void SoundSetting(string sound, Action<string> picked)
		{
			Heading(StudioText.Get("effects.settings.sound"));
			ChoiceChip(string.IsNullOrEmpty(sound) ? StudioText.Get("effects.sound.none") : sound, anchor => popover = LookPicker.Sounds(popLayer, anchor, sound, content, picked));
			OwnSoundChip(sound, picked);
			Note(StudioText.Get("effects.sound.silent"));
		}

		/// <summary>The duration a step gives: none (its frames) below the shortest, the next of Durations otherwise.</summary>
		public static double? StepDuration(double? now, int step)
		{
			if (!now.HasValue)
			{
				return step > 0 ? Durations[0] : (double?)null;
			}
			int at = Array.FindIndex(Durations, d => d >= now.Value - 0.001);
			at = at < 0 ? Durations.Length - 1 : at;
			int next = at + step;
			return next < 0 ? (double?)null : Durations[Math.Min(Durations.Length - 1, next)];
		}

		/// <summary>Where a shader preset is set: the look's own (every stage's) or one stage's, its typed boxes' names, the shader now, and changing it (set: a new one or none; edit: a change of the one there).</summary>
		private sealed class ShaderPlace
		{
			public string Prefix;

			public Func<LookShader> Now;

			public Action<LookShader> Set;

			public Action<Action<LookShader>> Edit;
		}

		/// <summary>The look's own shader preset (an effect in stages: every stage's that has none of its own).</summary>
		private void ShaderSetting(LookDraft draft)
		{
			Heading(draft.Staged ? StudioText.Get("effects.settings.shader_every_stage") : StudioText.Get("effects.settings.shader"));
			ShaderSetting(new ShaderPlace
			{
				Prefix = "shader ",
				Now = () => session?.Draft?.Shader,
				Set = shader => session.Change(d => d.Shader = shader),
				Edit = edit => session.Change(d =>
				{
					if (d.Shader != null)
					{
						edit(d.Shader);
					}
				})
			});
		}

		/// <summary>A stage's own shader preset, over the look's.</summary>
		private void StageShader(LookStage stage)
		{
			string name = stage.Name;
			Note(StudioText.Get("effects.stages.shader"), "text");
			ShaderSetting(new ShaderPlace
			{
				Prefix = "stage " + name + " shader ",
				Now = () => session?.Draft?.Stage(name)?.Shader,
				Set = shader => session.ChangeStage(name, st => st.Shader = shader),
				Edit = edit => session.ChangeStage(name, st =>
				{
					if (st.Shader != null)
					{
						edit(st.Shader);
					}
				})
			});
		}

		/// <summary>The shader preset: none or one of the game's (glow, outline, dissolve, tint, flash, warp: a look's own, never a unit's) with what each does, the game's building-block shader (BlocksSettings), or one from the mod's own bundles (BundleShaderSettings); with a preset, its colour, its strength and whether it pulses; a warp its own settings (WarpSettings).</summary>
		private void ShaderSetting(ShaderPlace place)
		{
			LookShader shader = place.Now();
			string preset = shader?.Preset ?? ShaderPresetSpec.NoneName;
			IEnumerable<(string, string, bool, Action)> presets = ShaderPresetSpec.Names.Select(p => (PresetWords(p), PresetAbout(p), p == preset, (Action)(() => place.Set(p == ShaderPresetSpec.NoneName ? null : new LookShader { Preset = p }))));
			(string, string, bool, Action) bundle = (PresetWords(ShaderPresetSpec.BundleKey), PresetAbout(ShaderPresetSpec.BundleKey), shader != null && shader.IsBundle, () =>
			{
				if (shader == null || !shader.IsBundle)
				{
					place.Set(new LookShader { Preset = ShaderPresetSpec.BundleKey, Bundle = BundleShaders.List(session?.Content, session?.ModRoot).FirstOrDefault()?.Name });
				}
			});
			(string, string, bool, Action) blocks = (PresetWords(ShaderPresetSpec.BlocksKey), PresetAbout(ShaderPresetSpec.BlocksKey), shader != null && shader.IsBlocks, () =>
			{
				if (shader == null || !shader.IsBlocks)
				{
					place.Set(LookShader.OfBlocks(new LookBlock[0]));
					StudioEvents.Raise("shader.blocks");
				}
			});
			RectTransform chosen = ChoiceChip(shader != null && shader.IsBundle ? PresetWords(ShaderPresetSpec.BundleKey) : PresetWords(preset), anchor => Choices(anchor, StudioText.Get("effects.ask.shader"), presets.Concat(new[] { blocks, bundle })));
			if (place.Prefix == "shader ")
			{
				UiAnchors.Register("effects.shader", chosen);
			}
			if (shader == null)
			{
				return;
			}
			if (shader.IsBlocks)
			{
				BlocksSettings(place.Prefix, () => place.Now()?.Blocks, edit => place.Edit(sh => edit(sh.Blocks)), ShaderBlockTarget.Effect);
				return;
			}
			if (shader.IsBundle)
			{
				BundleShaderSettings(shader, place.Prefix, picked => place.Set(picked), (key, value) => ShaderValue(place, key, value));
				return;
			}
			ShaderPresetSpec spec;
			try
			{
				spec = ShaderPresetSpec.Parse(shader.Settings());
			}
			catch (FormatException exception)
			{
				Note(exception.Message, "error");
				return;
			}
			if (spec.Name == Warp)
			{
				WarpSettings(spec, place);
				return;
			}
			foreach (string colorKey in spec.Colors.Keys.OrderBy(k => k == "color" ? 0 : 1).ThenBy(k => k, StringComparer.Ordinal).ToList())
			{
				Note(colorKey == "color" ? StudioText.Get("effects.shader.color") : ShaderKeyWords(colorKey), "text");
				string hex = ShaderPresetSpec.Hex(spec.Colors[colorKey]);
				ColourSetting(place.Prefix + colorKey, hex.Length == 9 && hex.EndsWith("FF", StringComparison.OrdinalIgnoreCase) ? hex.Substring(0, 7) : hex, picked => ShaderValue(place, colorKey, picked));
			}
			(string key, float[] steps) strength = StrengthOf(spec.Name);
			if (strength.key != null && spec.Numbers.TryGetValue(strength.key, out float value))
			{
				Note(StudioText.Get("effects.shader.strength"), "text");
				int at = Array.FindIndex(strength.steps, s => s >= value - 0.001f);
				at = at < 0 ? strength.steps.Length - 1 : at;
				Stepper(StudioText.Get("effects.shader.strength_value", ("value", value.ToString("0.##", CultureInfo.InvariantCulture))), StrengthMeaning(spec.Name), step => place.Edit(sh => sh.Values[strength.key] = strength.steps[Mathf.Clamp(at + step, 0, strength.steps.Length - 1)].ToString("0.##", CultureInfo.InvariantCulture)), step => at + step >= 0 && at + step < strength.steps.Length);
				TypeShaderNumber(place, strength.key, value, null);
			}
			if (spec.Numbers.TryGetValue("speed", out float speed))
			{
				Toggle(StudioText.Get("effects.shader.pulses"), speed > 0f, on => place.Edit(sh => sh.Values["speed"] = on ? (sh.Preset == "flash" ? "2" : "1") : "0"));
				TypeShaderNumber(place, "speed", speed, StudioText.Get("effects.typed.shader.speed"));
			}
			foreach (KeyValuePair<string, float> number in spec.Numbers.Where(n => n.Key != strength.key && n.Key != "speed").OrderBy(n => n.Key, StringComparer.Ordinal).ToList())
			{
				Note(ShaderKeyWords(number.Key), "text");
				TypeShaderNumber(place, number.Key, number.Value, null);
			}
		}

		/// <summary>A shader of the mod's own bundles (BundleShaders, the game's "shader": {"bundle": ...}): a chip naming the one used, opening the shaders and materials the bundles hold (said when there are none), notes in plain words on the mod's bundles (none yet, a platform missing), where it comes from, and each colour and number its shader takes, set or typed (a value equal to the material's own taken out). pick puts another one; set sets a value (null when taken, else why not).</summary>
		private void BundleShaderSettings(LookShader shader, string prefix, Action<LookShader> pick, Func<string, string, string> set)
		{
			List<BundleShaders.Entry> all = BundleShaders.List(session?.Content, session?.ModRoot);
			string problem = null;
			BundleShaders.Entry used = string.IsNullOrEmpty(shader.Bundle) ? null : BundleShaders.Find(session?.Content, shader.Bundle, out problem);
			string shown = string.IsNullOrEmpty(shader.Bundle) ? StudioText.Get("effects.bundle_shader.pick") : shader.Bundle;
			if (all.Count > 0)
			{
				ChoiceChip(shown, anchor => Choices(anchor, StudioText.Get("effects.bundle_shader.ask"), all.Select(e => (e.Name, BundleShaderDetail(e), string.Equals(e.Name, shader.Bundle, StringComparison.OrdinalIgnoreCase), (Action)(() => pick(new LookShader { Preset = ShaderPresetSpec.BundleKey, Bundle = e.Name })))))).name = prefix + "bundle";
			}
			else
			{
				Note(StudioText.Get("effects.bundle_shader.none_here"), "text");
			}
			foreach (string note in BundleShaders.Notes(session?.ModRoot))
			{
				Note(note, "text");
			}
			if (used == null)
			{
				if (!string.IsNullOrEmpty(shader.Bundle))
				{
					Note(StudioText.Get("effects.bundle_shader.not_found", ("name", shader.Bundle), ("why", problem ?? "")), "error");
				}
				return;
			}
			Note(BundleShaderDetail(used), "muted");
			if (!used.Draws)
			{
				Note(StudioText.Get("effects.bundle_shader.cant_draw", ("shader", used.ShaderName)), "error");
			}
			if (used.Properties.Count == 0)
			{
				Note(StudioText.Get("effects.bundle_shader.no_values"));
				return;
			}
			foreach (Ironhide.Legends.View.Game.ShaderPresets.Property property in used.Properties)
			{
				string key = property.name;
				used.Defaults.TryGetValue(key, out string own);
				string now = shader.Values.TryGetValue(key, out string set1) ? set1 : own;
				Note(BundleShaders.Words(property), "text");
				if (property.IsColor)
				{
					string hex = now != null && now.Length == 9 && now.EndsWith("FF", StringComparison.OrdinalIgnoreCase) ? now.Substring(0, 7) : now;
					ColourSetting(prefix + key, hex, picked => set(key, Own(picked, own, true)));
				}
				else
				{
					NumberRule rule = float.IsInfinity(property.min) || float.IsInfinity(property.max) ? NumberRule.Decimal(-100000, 100000, 3) : NumberRule.Decimal(property.min, property.max, 3);
					double.TryParse(now, NumberStyles.Float, CultureInfo.InvariantCulture, out double value);
					TypedBox.Number(settingsBox, prefix + key, StudioText.Get("typed.own"), value, rule, typed => set(key, Own(TypedNumber.Show(typed, rule), own, false)), 120f, 17f);
				}
			}
		}

		/// <summary>A value to write for a bundle shader's property: null (taken out) when it is the material's or shader's own.</summary>
		private static string Own(string value, string own, bool colour)
		{
			if (own == null || value == null)
			{
				return value;
			}
			if (colour)
			{
				string full = value.Length == 7 ? value + "FF" : value;
				return string.Equals(full, own, StringComparison.OrdinalIgnoreCase) ? null : value;
			}
			return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double a) && double.TryParse(own, NumberStyles.Float, CultureInfo.InvariantCulture, out double b) && Math.Abs(a - b) < 0.0005 ? null : value;
		}

		/// <summary>Where a bundle's shader or material comes from, in words: a material or a shader, its shader's name, and the mod whose bundle holds it.</summary>
		public static string BundleShaderDetail(BundleShaders.Entry entry)
		{
			return entry.IsMaterial ? StudioText.Get("effects.bundle_shader.material", ("shader", entry.ShaderName), ("mod", entry.ModName)) : StudioText.Get("effects.bundle_shader.shader", ("shader", entry.ShaderName), ("mod", entry.ModName));
		}

		/// <summary>The game's warp preset: what is behind a sprite effect or projectile bent round its middle, its picture only the mask (effects only, ShaderPresetSpec.EffectsOnly).</summary>
		public const string Warp = "warp";

		/// <summary>Warps to start from, each by its id (WarpStartWords) with the values it sets (the game's shader-presets.md): a black hole pulling in and turning, a shock ring pushing out in rings (with a ring picture), a heat haze rippling in place.</summary>
		public static readonly IReadOnlyList<(string id, (string key, string value)[] values)> WarpStarts = new[]
		{
			("black_hole", new[] { ("pinch", "0.9"), ("swirl", "0.4"), ("ripple", "0") }),
			("shock_ring", new[] { ("pinch", "-0.6"), ("swirl", "0"), ("ripple", "1"), ("wavelength", "0.6"), ("speed", "2.5") }),
			("heat_haze", new[] { ("pinch", "0.1"), ("swirl", "0"), ("ripple", "0.85"), ("wavelength", "0.3"), ("speed", "3") })
		};

		/// <summary>A warp to start from in words.</summary>
		public static string WarpStartWords(string id)
		{
			switch (id)
			{
				case "black_hole":
					return StudioText.Get("effects.shader.warp.black_hole");
				case "shock_ring":
					return StudioText.Get("effects.shader.warp.shock_ring");
				default:
					return StudioText.Get("effects.shader.warp.heat_haze");
			}
		}

		/// <summary>The steps a warp's pull to its middle takes (below 0 it pushes out).</summary>
		private static readonly float[] WarpPulls = { -1f, -0.6f, -0.3f, 0f, 0.3f, 0.6f, 0.9f, 1f };

		/// <summary>A warp's settings: that its picture is only where it bends, warps to start from (WarpStarts), its pull to its middle stepped and typed, then its swirl, rings, the room between them and their speed typed in the game's ranges, each with what it does.</summary>
		private void WarpSettings(ShaderPresetSpec spec, ShaderPlace place)
		{
			Note(StudioText.Get("effects.shader.warp.mask"));
			FlowLayout starts = SentenceView.Flow(settingsBox, "Warp starts");
			starts.wordGap = 8f;
			starts.lineGap = 6f;
			Ui.Text(starts.transform, StudioText.Get("effects.shader.warp.start"), 17f, false, "text");
			foreach ((string id, (string key, string value)[] values) start in WarpStarts)
			{
				(string key, string value)[] values = start.values;
				SentenceView.Chip(starts.transform, WarpStartWords(start.id), "text", () => place.Edit(sh =>
				{
					foreach ((string key, string value) in values)
					{
						sh.Values[key] = value;
					}
				}), 17f).name = (place.Prefix == "shader " ? "Warp " : place.Prefix + "warp ") + start.id;
			}
			float pull = spec.Numbers.TryGetValue("pinch", out float pinch) ? pinch : 0f;
			Note(StudioText.Get("effects.shader.warp.pinch"), "text");
			int at = Array.FindIndex(WarpPulls, p => p >= pull - 0.001f);
			at = at < 0 ? WarpPulls.Length - 1 : at;
			Stepper(pull.ToString("0.##", CultureInfo.InvariantCulture), StudioText.Get("effects.shader.strength_meaning.warp"), step => place.Edit(sh => sh.Values["pinch"] = WarpPulls[Mathf.Clamp(at + step, 0, WarpPulls.Length - 1)].ToString("0.##", CultureInfo.InvariantCulture)), step => at + step >= 0 && at + step < WarpPulls.Length);
			TypeShaderNumber(place, "pinch", pull, null);
			foreach (string key in new[] { "swirl", "ripple", "wavelength", "speed" })
			{
				if (spec.Numbers.TryGetValue(key, out float value))
				{
					TypeShaderNumber(place, key, value, key == "speed" ? StudioText.Get("effects.typed.shader.warp_speed") : ShaderKeyWords(key));
				}
			}
		}

		/// <summary>A shader preset's setting in words (its glow's intensity, a dissolve's edge colour, width and scale, a warp's swirl, rings and the room between them; else its key).</summary>
		public static string ShaderKeyWords(string key)
		{
			switch (key)
			{
				case "intensity":
					return StudioText.Get("effects.typed.shader.intensity");
				case "edgeColor":
					return StudioText.Get("effects.typed.shader.edge_color");
				case "edgeWidth":
					return StudioText.Get("effects.typed.shader.edge_width");
				case "scale":
					return StudioText.Get("effects.typed.shader.scale");
				case "speed":
					return StudioText.Get("effects.typed.shader.speed");
				case "pinch":
					return StudioText.Get("effects.typed.shader.pinch");
				case "swirl":
					return StudioText.Get("effects.typed.shader.swirl");
				case "ripple":
					return StudioText.Get("effects.typed.shader.ripple");
				case "wavelength":
					return StudioText.Get("effects.typed.shader.wavelength");
				default:
					return key;
			}
		}

		/// <summary>A shader preset's number typed (its game range), with words before it (null: "or type:").</summary>
		private void TypeShaderNumber(ShaderPlace place, string key, float now, string label)
		{
			NumberRule rule = EffectsTyped.ShaderNumber(key);
			if (rule == null)
			{
				return;
			}
			TypedBox.Number(settingsBox, place.Prefix + key, label ?? StudioText.Get("typed.own"), now, rule, typed => ShaderValue(place, key, TypedNumber.Show(typed, rule)), 120f, 17f);
		}

		/// <summary>Sets a shader preset's value when the game's ShaderPresetSpec reads it (null), else says why not, nothing changed; a null value takes it out.</summary>
		private string ShaderValue(ShaderPlace place, string key, string value)
		{
			LookShader shader = session == null ? null : place.Now();
			if (shader == null)
			{
				return null;
			}
			if (value == null)
			{
				if (shader.Values.ContainsKey(key))
				{
					place.Edit(sh => sh.Values.Remove(key));
				}
				return Refusal();
			}
			try
			{
				ShaderPresetSpec.Parse(shader.Settings().Where(v => v.Key != key).Concat(new[] { new KeyValuePair<string, string>(key, value) }));
			}
			catch (FormatException exception)
			{
				return StudioText.Sentence(StudioText.Get("effects.typed.shader_refused", ("why", exception.Message)));
			}
			place.Edit(sh => sh.Values[key] = value);
			return Refusal();
		}

		/// <summary>A row of colour swatches, the one now marked; picked is given "#RRGGBB".</summary>
		private void Swatch(string now, Action<string> picked)
		{
			FlowLayout swatches = SentenceView.Flow(settingsBox, "Swatches");
			foreach (string swatch in Swatches)
			{
				string chosen = swatch;
				ColorUtility.TryParseHtmlString(swatch, out Color color);
				Image face = Ui.Image(swatches.transform, string.Equals(now, swatch, StringComparison.OrdinalIgnoreCase) ? "input_focused" : "input", null, "Swatch");
				Ui.Size(face, 40f, 40f);
				Image fill = Ui.Fill(face.transform, "text", 1f, "Colour");
				fill.color = color;
				fill.raycastTarget = false;
				Ui.Stretch(fill.rectTransform, 7f, 7f, 7f, 7f);
				Button button = face.gameObject.AddComponent<Button>();
				button.targetGraphic = face;
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					picked(chosen);
				});
			}
		}

		/// <summary>The number a preset's strength sets, and the steps it takes: a glow's or outline's width, a dissolve's, tint's or flash's amount.</summary>
		public static (string key, float[] steps) StrengthOf(string preset)
		{
			switch (preset)
			{
				case "glow":
				case "outline":
					return ("width", new[] { 1f, 2f, 4f, 6f, 8f, 12f, 16f, 24f, 32f });
				case "dissolve":
				case "tint":
				case "flash":
					return ("amount", new[] { 0.2f, 0.4f, 0.5f, 0.6f, 0.8f, 1f });
				default:
					return (null, new float[0]);
			}
		}

		/// <summary>Gravity on particles in words.</summary>
		public static string GravityWords(double gravity)
		{
			return gravity < -0.2 ? StudioText.Get("effects.gravity.rise_fast") : gravity < -0.001 ? StudioText.Get("effects.gravity.rise") : gravity <= 0.001 ? StudioText.Get("effects.gravity.none") : gravity < 0.5 ? StudioText.Get("effects.gravity.fall") : StudioText.Get("effects.gravity.fall_fast");
		}

		/// <summary>A variant's base (picked from the game's effects or projectiles), its colours (hue, saturation, brightness, tint), size, speed and sound; what else its file sets kept.</summary>
		private void VariantSettings(VariantDraft draft)
		{
			LookKind kind = GameLooks.VariantKind(draft) ?? LookKind.Effect;
			Heading(StudioText.Get("effects.variant.base"));
			ChoiceChip(LookFiles.Shown(modRoot, draft.Base), anchor => popover = LookPicker.Show(popLayer, anchor, StudioText.Get("effects.ask.base"), kind, draft.Base, content, false, false, true, picked =>
			{
				if (!string.IsNullOrEmpty(picked) && picked != session.Name)
				{
					session.ChangeVariant(d => d.Base = picked);
				}
			}, null));
			Heading(StudioText.Get("effects.variant.hue"));
			Stepper(StudioText.Get("effects.variant.hue_value", ("degrees", draft.Hue)), StudioText.Get("effects.variant.hue_meaning"), step => session.ChangeVariant(d => d.Hue += step * 15), step => true);
			TypeNumber("hue", draft.Hue, EffectsTyped.Hue, value => session.ChangeVariant(d => d.Hue = (int)Math.Round(value)));
			Heading(StudioText.Get("effects.variant.saturation"));
			Stepper(StudioText.Get("effects.variant.times", ("value", draft.Saturation.ToString("0.##", CultureInfo.InvariantCulture))), StudioText.Get("effects.variant.saturation_meaning"), step => session.ChangeVariant(d => d.Saturation = Math.Round(Math.Max(0, d.Saturation + step * 0.1), 2)), step => step > 0 ? draft.Saturation < 3 : draft.Saturation > 0.001);
			TypeNumber("saturation", draft.Saturation, EffectsTyped.Saturation, value => session.ChangeVariant(d => d.Saturation = value));
			Heading(StudioText.Get("effects.variant.brightness"));
			Stepper(StudioText.Get("effects.variant.times", ("value", draft.Brightness.ToString("0.##", CultureInfo.InvariantCulture))), StudioText.Get("effects.variant.brightness_meaning"), step => session.ChangeVariant(d => d.Brightness = Math.Round(Math.Max(0, d.Brightness + step * 0.1), 2)), step => step > 0 ? draft.Brightness < 3 : draft.Brightness > 0.001);
			TypeNumber("brightness", draft.Brightness, EffectsTyped.Brightness, value => session.ChangeVariant(d => d.Brightness = value));
			Heading(StudioText.Get("effects.variant.tint"));
			Toggle(StudioText.Get("effects.variant.no_tint"), string.IsNullOrEmpty(draft.Tint), on => session.ChangeVariant(d => d.Tint = on ? null : "#FFD23F"));
			if (!string.IsNullOrEmpty(draft.Tint))
			{
				ColourSetting("tint", draft.Tint, picked => session.ChangeVariant(d => d.Tint = picked));
				Note(StudioText.Get("effects.variant.tint_note"));
			}
			Heading(StudioText.Get("effects.settings.size"));
			Stepper(StudioText.Get("effects.variant.times", ("value", draft.Scale.ToString("0.##", CultureInfo.InvariantCulture))) + (draft.ScaleY.HasValue ? " " + StudioText.Get("effects.typed.by", ("value", draft.ScaleY.Value.ToString("0.##", CultureInfo.InvariantCulture))) : ""), StudioText.Get("effects.variant.scale_meaning"), step => session.ChangeVariant(d =>
			{
				double width = Math.Round(Math.Max(0.1, d.Scale + step * 0.1), 2);
				d.SetScale(width, d.ScaleY.HasValue ? Math.Round(Math.Max(0.1, d.ScaleY.Value + step * 0.1), 2) : width);
			}), step => step > 0 ? draft.Scale < 5 : draft.Scale > 0.11);
			TypeNumber("scale", draft.ScaleY.HasValue ? (double?)null : draft.Scale, EffectsTyped.VariantScale, value => session.ChangeVariant(d => d.SetScale(value, value)));
			Note(StudioText.Get("effects.typed.stretch"), "text");
			TypedBox.Number(settingsBox, "scale width", StudioText.Get("effects.typed.width"), draft.Scale, EffectsTyped.VariantScale, value => Applied(() => session.ChangeVariant(d => d.SetScale(value, d.ScaleY ?? d.Scale))), 120f, 17f);
			TypedBox.Number(settingsBox, "scale height", StudioText.Get("effects.typed.height"), draft.ScaleY ?? draft.Scale, EffectsTyped.VariantScale, value => Applied(() => session.ChangeVariant(d => d.SetScale(d.Scale, value))), 120f, 17f);
			if (draft.Kind != "unit")
			{
				Heading(StudioText.Get("effects.variant.speed"));
				Stepper(StudioText.Get("effects.variant.times", ("value", draft.Speed.ToString("0.##", CultureInfo.InvariantCulture))), StudioText.Get("effects.variant.speed_meaning"), step => session.ChangeVariant(d => d.Speed = Math.Round(Math.Max(0.1, d.Speed + step * 0.1), 2)), step => step > 0 ? draft.Speed < 4 : draft.Speed > 0.11);
				TypeNumber("variant speed", draft.Speed, EffectsTyped.VariantSpeed, value => session.ChangeVariant(d => d.Speed = value));
			}
			SoundSetting(draft.Sound, picked => session.ChangeVariant(d => d.Sound = picked));
			if (draft.Kept.Count > 0)
			{
				Note(StudioText.Get("effects.particles.kept", ("settings", string.Join(StudioText.Get("common.list_separator"), draft.Kept.Select(k => k.Key)))));
			}
		}

		private void Stepper(string value, string meaning, Action<int> step, Func<int, bool> canStep)
		{
			HorizontalLayoutGroup row = Ui.Row(settingsBox, 10f);
			row.childAlignment = TextAnchor.MiddleLeft;
			ThemedButton less = SentenceView.Chip(row.transform, StudioText.Get("ability_screen.minus"), "text", () => step(-1), 20f);
			Ui.Size(less, 54f, SentenceView.HeightFor(20f));
			less.interactable = canStep(-1);
			Ui.WhyDisabled(less, () => StudioText.Sentence(StudioText.Get("ability_screen.why.least", ("value", value))));
			TextMeshProUGUI shown = Ui.Text(row.transform, value, 20f, true, "slotNumber", TextAlignmentOptions.Center);
			Ui.Size(shown, flexibleWidth: 1f);
			ThemedButton more = SentenceView.Chip(row.transform, StudioText.Get("ability_screen.plus"), "text", () => step(1), 20f);
			Ui.Size(more, 54f, SentenceView.HeightFor(20f));
			more.interactable = canStep(1);
			Ui.WhyDisabled(more, () => StudioText.Sentence(StudioText.Get("ability_screen.why.most", ("value", value))));
			if (!string.IsNullOrEmpty(meaning))
			{
				Note(meaning);
			}
		}

		private void Toggle(string label, bool on, Action<bool> changed)
		{
			HorizontalLayoutGroup row = Ui.Row(settingsBox, 8f);
			row.childAlignment = TextAnchor.MiddleLeft;
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Check");
			Ui.Size(box, 26f, 26f);
			TextMeshProUGUI text = Ui.Text(row.transform, label, 17f, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(text, flexibleWidth: 1f);
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("switch");
				changed(!on);
			});
		}

		/// <summary>An attach point in words: the usual ones named, others as their names.</summary>
		public static string PointWords(string point)
		{
			switch (point)
			{
				case "Chest":
					return StudioText.Get("effects.point.chest");
				case "Head":
					return StudioText.Get("effects.point.head");
				case "CastPoint":
					return StudioText.Get("effects.point.cast");
				case "Origin":
					return StudioText.Get("effects.point.feet");
				default:
					return point;
			}
		}

		/// <summary>An attach point as the look line says it after "on its" (hand, chest, head, feet), others as their names.</summary>
		public static string ShortPointWords(string point)
		{
			return point == "CastPoint" ? StudioText.Get("effects.point.cast_short") : PointWords(point).ToLowerInvariant();
		}

		/// <summary>When an effect shows on its caster, in words.</summary>
		public static string TimingWords(LookTiming timing, string caster)
		{
			return timing == LookTiming.AtStart ? StudioText.Get("effects.when.start", ("caster", caster)) : StudioText.Get("effects.when.action");
		}

		/// <summary>A shader preset's name in words.</summary>
		public static string PresetWords(string preset)
		{
			switch (preset)
			{
				case "glow":
					return StudioText.Get("effects.shader.glow");
				case "outline":
					return StudioText.Get("effects.shader.outline");
				case "dissolve":
					return StudioText.Get("effects.shader.dissolve");
				case "tint":
					return StudioText.Get("effects.shader.tint");
				case "flash":
					return StudioText.Get("effects.shader.flash");
				case Warp:
					return StudioText.Get("effects.shader.warp");
				case ShaderPresetSpec.BundleKey:
					return StudioText.Get("effects.shader.bundle");
				case ShaderPresetSpec.BlocksKey:
					return StudioText.Get("effects.shader.blocks");
				case null:
				case "":
				case "none":
					return StudioText.Get("effects.shader.none");
				default:
					return preset;
			}
		}

		/// <summary>What a shader preset does, in words.</summary>
		public static string PresetAbout(string preset)
		{
			switch (preset)
			{
				case "glow":
					return StudioText.Get("effects.shader.about.glow");
				case "outline":
					return StudioText.Get("effects.shader.about.outline");
				case "dissolve":
					return StudioText.Get("effects.shader.about.dissolve");
				case "tint":
					return StudioText.Get("effects.shader.about.tint");
				case "flash":
					return StudioText.Get("effects.shader.about.flash");
				case Warp:
					return StudioText.Get("effects.shader.about.warp");
				case ShaderPresetSpec.BundleKey:
					return StudioText.Get("effects.shader.about.bundle");
				case ShaderPresetSpec.BlocksKey:
					return StudioText.Get("effects.shader.about.blocks");
				default:
					return StudioText.Get("effects.shader.about.none");
			}
		}

		/// <summary>What a preset's strength means, in words.</summary>
		public static string StrengthMeaning(string preset)
		{
			switch (preset)
			{
				case "glow":
					return StudioText.Get("effects.shader.strength_meaning.glow");
				case "outline":
					return StudioText.Get("effects.shader.strength_meaning.outline");
				case "dissolve":
					return StudioText.Get("effects.shader.strength_meaning.dissolve");
				case "tint":
					return StudioText.Get("effects.shader.strength_meaning.tint");
				default:
					return StudioText.Get("effects.shader.strength_meaning.flash");
			}
		}

		/// <summary>Where particles start, in words.</summary>
		public static string ShapeWords(string shape)
		{
			switch (shape)
			{
				case "cone":
					return StudioText.Get("effects.particles.shape.cone");
				case "sphere":
					return StudioText.Get("effects.particles.shape.sphere");
				case "box":
					return StudioText.Get("effects.particles.shape.box");
				case "edge":
					return StudioText.Get("effects.particles.shape.edge");
				case "coneVolume":
					return StudioText.Get("effects.particles.shape.cone_volume");
				case "hemisphere":
					return StudioText.Get("effects.particles.shape.hemisphere");
				case "boxShell":
					return StudioText.Get("effects.particles.shape.box_shell");
				case "boxEdge":
					return StudioText.Get("effects.particles.shape.box_edge");
				case "donut":
					return StudioText.Get("effects.particles.shape.donut");
				case "rectangle":
					return StudioText.Get("effects.particles.shape.rectangle");
				default:
					return StudioText.Get("effects.particles.shape.circle");
			}
		}

		/// <summary>How particles blend, in words.</summary>
		public static string BlendWords(string blend)
		{
			switch (blend)
			{
				case "additive":
					return StudioText.Get("effects.particles.blend.additive");
				case "multiply":
					return StudioText.Get("effects.particles.blend.multiply");
				case "premultiplied":
					return StudioText.Get("effects.particles.blend.premultiplied");
				default:
					return StudioText.Get("effects.particles.blend.alpha");
			}
		}

		/// <summary>What a blend is for, in words.</summary>
		public static string BlendAbout(string blend)
		{
			switch (blend)
			{
				case "additive":
					return StudioText.Get("effects.particles.blend_about.additive");
				case "multiply":
					return StudioText.Get("effects.particles.blend_about.multiply");
				case "premultiplied":
					return StudioText.Get("effects.particles.blend_about.premultiplied");
				default:
					return StudioText.Get("effects.particles.blend_about.alpha");
			}
		}

		/// <summary>A particle effect's starting point, in words.</summary>
		public static string StartWords(string start)
		{
			switch (start)
			{
				case "embers":
					return StudioText.Get("effects.particles.start.embers");
				case "smoke":
					return StudioText.Get("effects.particles.start.smoke");
				case "burst":
					return StudioText.Get("effects.particles.start.burst");
				case "glow":
					return StudioText.Get("effects.particles.start.glow");
				case "layered":
					return StudioText.Get("effects.particles.start.layered");
				default:
					return StudioText.Get("effects.particles.start.sparkles");
			}
		}

		/// <summary>Seconds as the screens say them ("0.7").</summary>
		public static string Seconds(double seconds)
		{
			return seconds.ToString("0.0#", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>Picking other art for an open sprite effect or projectile: a file or folder typed, picked with Browse, or one found in the mod's source folder; Use reads it at once (its first animation; another is picked on the screen) and keeps it live, or says why it can't.</summary>
	public sealed class LookArtDialog : StudioPage
	{
		private readonly EffectsSession session;

		private readonly Action used;

		private string typed;

		/// <summary>The dialog for a look's art, used called once it is read.</summary>
		public LookArtDialog(EffectsSession session, Action used)
		{
			this.session = session;
			this.used = used;
			typed = session.Source?.Path ?? "";
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("effects.art.title");

		/// <summary>Lays out the explanation, the path field with Browse and Use, the art found in the mod's source folder, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, (session.Kind == LookKind.Projectile ? StudioText.Get("effects.new.projectile_text") : StudioText.Get("effects.new.effect_text")), WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(panel, 12f);
			TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("workbench.art.hint"), typed, text => typed = text);
			TextMeshProUGUI problem = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			FilePicker.Browse(row.transform, app, () => FileUse.Art(session.ModRoot, string.IsNullOrWhiteSpace(typed) ? session.Source?.Path : typed), path =>
			{
				if (field != null)
				{
					field.text = path;
					Use(app, path, problem);
				}
			});
			TypedFirst.Needs(Ui.Button(row.transform, StudioText.Get("common.use"), () => Use(app, typed, problem), ButtonKind.Primary, 140f), field, StudioText.Sentence(StudioText.Get("workbench.art.type_first")));
			List<string> found = ArtSourceDialog.Found(session.ModRoot);
			if (found.Count > 0)
			{
				Ui.Text(panel, StudioText.Get("workbench.art.found"), 22f, true, "text");
				foreach (string source in found.Take(4))
				{
					HorizontalLayoutGroup suggestion = Ui.Row(panel, 12f);
					TextMeshProUGUI path = Ui.Text(suggestion.transform, source, WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
					Ui.Size(path, flexibleWidth: 1f);
					string chosen = source;
					Ui.Button(suggestion.transform, StudioText.Get("common.use"), () => Use(app, chosen, problem), ButtonKind.Plain, 120f);
				}
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		private void Use(StudioApp app, string path, TextMeshProUGUI problem)
		{
			string why = session.UseArt(FilePaths.Typed(path, session.ModRoot) ?? "", null);
			if (why != null)
			{
				problem.text = StudioText.Sentence(why);
				return;
			}
			app.CloseDialog();
			used?.Invoke();
		}
	}

	/// <summary>Picking a picture of the modder's own for a particle effect: a PNG or JPEG typed, pasted or picked with Browse; Use copies it into the mod's particles folder and uses it, or says why it can't.</summary>
	public sealed class ParticlePictureDialog : StudioPage
	{
		private readonly EffectsSession session;

		private readonly Action used;

		private string typed = "";

		/// <summary>The dialog for a particle effect's picture, used called once it is in.</summary>
		public ParticlePictureDialog(EffectsSession session, Action used)
		{
			this.session = session;
			this.used = used;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("effects.particles.picture_title");

		/// <summary>Lays out the explanation, the path field with Browse and Use, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("effects.particles.picture_text"), WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(panel, 12f);
			TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("effects.particles.picture_hint"), typed, text => typed = text);
			TextMeshProUGUI problem = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			FilePicker.Browse(row.transform, app, () => FileUse.Picture(session.ModRoot, typed), path =>
			{
				if (field != null)
				{
					field.text = path;
					Use(app, path, problem);
				}
			});
			TypedFirst.Needs(Ui.Button(row.transform, StudioText.Get("common.use"), () => Use(app, typed, problem), ButtonKind.Primary, 140f), field, StudioText.Sentence(StudioText.Get("icons.own.type_first")));
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		/// <summary>Uses the picture at a path (copied into the mod's particles folder), or says why it can't.</summary>
		private void Use(StudioApp app, string typedPath, TextMeshProUGUI problem)
		{
			string path = FilePaths.Typed(typedPath, session.ModRoot) ?? "";
			if (!File.Exists(path) || !LookFiles.IsFrame(path))
			{
				problem.text = StudioText.Sentence(StudioText.Get("effects.particles.picture_missing", ("path", path)));
				return;
			}
			session.UseTexture(Path.GetFullPath(path));
			app.CloseDialog();
			used?.Invoke();
		}
	}

	/// <summary>Making a mod's particle effect: its name in words and where it starts (sparkles, embers, smoke, a burst, a glow, a glow with sparks and smoke); Make writes particles/&lt;name&gt;.json and hands its session on.</summary>
	public sealed class NewParticlesDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly StudioContent content;

		private readonly Action<EffectsSession> made;

		private string words;

		private string start = ParticleDraft.Starts[0];

		private string problem;

		/// <summary>The dialog for a new particle effect in a mod.</summary>
		public NewParticlesDialog(string modRoot, StudioContent content, Action<EffectsSession> made)
		{
			this.modRoot = modRoot;
			this.content = content;
			this.made = made;
			words = StudioText.Get("effects.particles.new_name");
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("effects.particles.new_title");

		/// <summary>Lays out the explanation, the name, the starting points, Cancel and Make.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("effects.particles.new_text"), WorkbenchUi.NoteSize, false, "muted");
			Ui.Text(panel, StudioText.Get("effects.new.name"), 20f, true, "text");
			Ui.TextField(panel, StudioText.Get("effects.new.name_hint"), words, text => words = text);
			Ui.Text(panel, StudioText.Get("effects.particles.start"), 20f, true, "text");
			FlowLayout starts = UiAnchors.Register("new_particles.starts", SentenceView.Flow(panel, "Starts"));
			foreach (string kind in ParticleDraft.Starts)
			{
				string chosen = kind;
				SentenceView.Chip(starts.transform, EffectsScreen.StartWords(kind), kind == start ? "slotNumber" : "text", () =>
				{
					start = chosen;
					app.ShowDialog(this);
				}, 19f);
			}
			if (!GameLooks.GameReadsParticles)
			{
				Ui.Text(panel, StudioText.Get("effects.stage.no_particles"), WorkbenchUi.NoteSize, false, "muted");
			}
			if (problem != null)
			{
				Ui.Text(panel, problem, WorkbenchUi.NoteSize, false, "error");
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			UiAnchors.Register("new_particles.make", Ui.Button(buttons.transform, StudioText.Get("effects.new.make"), () => Make(app), ButtonKind.Primary, 200f));
		}

		/// <summary>Why the last Make couldn't write the particle effect (in Mod Studio's words), or null.</summary>
		public string Problem => problem;

		/// <summary>Makes the particle effect, closes and hands its session on; when it can't be written (nothing is), the dialog stays and says why.</summary>
		public EffectsSession Make(StudioApp app)
		{
			EffectsSession session;
			try
			{
				session = EffectsSession.MakeParticles(modRoot, words, start, content);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				problem = StudioText.Get("effects.new_failed", ("name", (words ?? "").Trim())) + StudioText.Get("common.full_stop") + " " + ModChange.Said(failed, modRoot);
				app?.ShowDialog(this);
				return null;
			}
			app?.CloseDialog();
			made?.Invoke(session);
			return session;
		}
	}

	/// <summary>Making a variant of one of the game's (or a mod's) effects or projectiles (a copy with other colours, size or speed): its name in words and its base picked from a search list (or given, from a look's own Make a variant); Make writes variants/&lt;name&gt;.json (turned green to start: a hue of 95) and hands its session on.</summary>
	public sealed class NewVariantDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly LookKind kind;

		private readonly StudioContent content;

		private readonly Action<EffectsSession> made;

		private string words;

		private string chosen;

		private string problem;

		private bool replaces;

		/// <summary>Whether the variant takes its game base's place (named as it, so the game plays it everywhere).</summary>
		public bool Replaces
		{
			get => replaces;
			set => replaces = value;
		}

		/// <summary>The dialog for a new variant of an effect or a projectile in a mod, of a base picked already when given (its name then suggested from the base's).</summary>
		public NewVariantDialog(string modRoot, LookKind kind, StudioContent content, Action<EffectsSession> made, string baseName = null)
		{
			this.modRoot = modRoot;
			this.kind = kind;
			this.content = content;
			this.made = made;
			chosen = string.IsNullOrEmpty(baseName) ? null : baseName;
			words = chosen != null ? StudioText.Get("effects.variant.new_name_of", ("name", LookFiles.Shown(modRoot, chosen))) : kind == LookKind.Projectile ? StudioText.Get("effects.variant.new_projectile_name") : StudioText.Get("effects.variant.new_effect_name");
		}

		/// <summary>The base list's height (it gives some up when the window is short: DialogPlace), in canvas units: about six rows of the hundreds there are.</summary>
		public const float BaseListHeight = 520f;

		/// <summary>The dialog's width: wider than other dialogs, the name and what a variant is on the left and the bases' list taking the dialog's height on the right, in canvas units.</summary>
		public const float Width = 1180f;

		/// <summary>The width of the left side (what a variant is and its name), in canvas units.</summary>
		public const float LeftWidth = 400f;

		/// <summary>The base picked, or null.</summary>
		public string Chosen => chosen;

		/// <summary>The name in words given now.</summary>
		public string Words => words;

		/// <summary>What the dialog is.</summary>
		public override string Title => (kind == LookKind.Projectile ? StudioText.Get("effects.variant.title_projectile") : StudioText.Get("effects.variant.title_effect"));

		/// <summary>Lays out the title, then the explanation and the name on the left and the base's search list on the right (so the list gets the dialog's height), Cancel and Make.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			panel.sizeDelta = new Vector2(Width, panel.sizeDelta.y);
			Ui.Text(panel, Title, 32f, true);
			HorizontalLayoutGroup sides = Ui.Row(panel, 28f, null, "Sides");
			sides.childAlignment = TextAnchor.UpperLeft;
			sides.childForceExpandHeight = false;
			VerticalLayoutGroup left = Ui.Column(sides.transform, 12f, null, "Name");
			Ui.Size(left, LeftWidth, flexibleWidth: 0f).minWidth = LeftWidth;
			Ui.Text(left.transform, StudioText.Get("effects.variant.new_text"), WorkbenchUi.NoteSize, false, "muted");
			Ui.Text(left.transform, StudioText.Get("effects.new.name"), 20f, true, "text");
			TMP_InputField nameField = Ui.TextField(left.transform, StudioText.Get("effects.new.name_hint"), words, text => words = text);
			nameField.interactable = !replaces;
			FlowLayout replacing = WordsUi.Chips(left.transform, "Replacing");
			WordsUi.Choice(replacing.transform, StudioText.Get("effects.variant.replaces"), replaces, () =>
			{
				replaces = !replaces;
				problem = null;
				app.ShowDialog(this);
			}).name = "Replaces the game's look";
			Ui.Text(left.transform, replaces ? StudioText.Get("effects.variant.replaces_on") : StudioText.Get("effects.variant.replaces_off"), WorkbenchUi.NoteSize, false, "muted");
			if (!GameLooks.GameReadsVariants)
			{
				Ui.Text(left.transform, StudioText.Get("effects.stage.no_variants"), WorkbenchUi.NoteSize, false, "muted");
			}
			VerticalLayoutGroup right = Ui.Column(sides.transform, 10f, null, "Base");
			Ui.Size(right, flexibleWidth: 1f);
			Ui.Text(right.transform, StudioText.Get("effects.variant.base"), 20f, true, "text");
			ThemedButton make = null;
			SearchList.Build(right.transform, StudioText.Get("effects.picker.search"), LookPicker.Items(content, kind, false).Where(LookPicker.Pickable).ToList(), BaseListHeight, null, item =>
			{
				chosen = item.Id;
				if (make != null)
				{
					make.interactable = true;
				}
			}, chosen);
			if (problem != null)
			{
				Ui.Text(panel, problem, WorkbenchUi.NoteSize, false, "error");
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = Ui.Button(buttons.transform, StudioText.Get("effects.new.make"), () => Make(app, chosen), ButtonKind.Primary, 200f);
			make.interactable = chosen != null;
			Ui.WhyDisabled(make, () => StudioText.Sentence(StudioText.Get("effects.why.pick_base")));
		}

		/// <summary>Why the last Make couldn't write the variant (in Mod Studio's words), or null.</summary>
		public string Problem => problem;

		/// <summary>Makes the variant of a base, closes and hands its session on (nothing without a base); when it can't be written (nothing is), the dialog stays and says why.</summary>
		public EffectsSession Make(StudioApp app, string baseName)
		{
			if (string.IsNullOrEmpty(baseName))
			{
				return null;
			}
			if (replaces)
			{
				problem = !LookPicker.Items(content, kind, true).Any(i => i.Id == baseName) ? StudioText.Get("effects.variant.replaces_game_only") : ParticleFiles.List(modRoot, ParticleFiles.VariantsFolder).Any(f => string.Equals(f.name, baseName, StringComparison.OrdinalIgnoreCase)) || LookFiles.Has(modRoot, baseName) ? StudioText.Get("effects.variant.replaces_taken") : null;
				if (problem != null)
				{
					app?.ShowDialog(this);
					return null;
				}
			}
			EffectsSession session;
			try
			{
				session = EffectsSession.MakeVariant(modRoot, words, baseName, kind, content, replaces);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				problem = StudioText.Get("effects.new_failed", ("name", (words ?? "").Trim())) + StudioText.Get("common.full_stop") + " " + ModChange.Said(failed, modRoot);
				app?.ShowDialog(this);
				return null;
			}
			app?.CloseDialog();
			made?.Invoke(session);
			return session;
		}
	}
}
