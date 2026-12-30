using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The effects screen's stages (F2): an effect in stages (the game's fx.json "stages") as a list of cards, each its art (frames of its own, or one of the mod's particle effects), where on the caster it shows, when it starts and stops in words, whether its frames repeat, its size, speed, sound and camera shake, moved up or down or taken out, + Add a stage after them; an effect of one part offered to be made in stages; the camera shake and "the fight waits for it" in words for every effect (and the shake for a projectile). Every change goes to the session at once, the stage playing it again with the caster's animation.</summary>
	public sealed partial class EffectsScreen
	{
		private static readonly double[] ShakeStrengths = { 0.25, 0.5, 0.75, 1, 1.5, 2, 3, 5 };

		private static readonly double[] StageSeconds = { 0.1, 0.2, 0.3, 0.5, 0.75, 1, 1.5, 2, 3 };

		/// <summary>An effect's or projectile's camera shake (none, the game's, or one of its own strength and length) and, for an effect, whether the fight waits for it while it plays.</summary>
		private void ShakeAndWaits(LookDraft draft)
		{
			Heading(StudioText.Get("effects.settings.shake"));
			ShakeSetting(draft.Shake, draft.Kind == LookKind.Projectile ? StudioText.Get("effects.shake.toggle_projectile") : StudioText.Get("effects.shake.toggle"), shake => session.Change(d => d.Shake = shake));
			if (draft.Kind == LookKind.Effect)
			{
				WaitsSetting(draft);
				FinishSetting(draft);
			}
		}

		/// <summary>Whether the fight waits for an effect while it plays (fx.json "holdsTurn": in stages, every stage's), how long at most, and what that means.</summary>
		private void WaitsSetting(LookDraft draft)
		{
			Heading(StudioText.Get("effects.settings.waits"));
			Toggle(draft.Staged ? StudioText.Get("effects.waits.toggle_every_stage") : StudioText.Get("effects.waits.toggle"), draft.Waits, on => session.Change(d =>
			{
				d.Waits = on;
				d.WaitsFor = on ? d.WaitsFor : null;
			}));
			if (draft.Waits)
			{
				WaitsFor("waits at most", draft.WaitsFor, value => session.Change(d => d.WaitsFor = value));
			}
			Note(draft.Waits ? StudioText.Get("effects.waits.on", ("seconds", Seconds(draft.WaitsFor ?? MostWait))) : StudioText.Get("effects.waits.off"));
		}

		/// <summary>The game's most seconds the fight waits for an effect that holds the turn (ModEffectStages.HoldsTurnAtMost).</summary>
		private const double MostWait = 10;

		/// <summary>How long at most the fight waits, typed in seconds (the game's 10 when left at it: null).</summary>
		private void WaitsFor(string name, double? now, Action<double?> changed)
		{
			TypedBox.Number(settingsBox, name, StudioText.Get("effects.waits.at_most"), now ?? MostWait, EffectsTyped.Seconds, value => Applied(() => changed(Math.Abs(value - MostWait) < 1e-6 ? (double?)null : value)), 120f, 17f);
		}

		/// <summary>When the game counts an effect done (fx.json "finishEvent"): as its caster finishes (the game's), as it is taken off a unit (a status's), or on an event of its own typed; what that means.</summary>
		private void FinishSetting(LookDraft draft)
		{
			string caster = CasterName();
			Heading(StudioText.Get("effects.settings.done"));
			string now = string.IsNullOrEmpty(draft.FinishEvent) ? LookDraft.DefaultFinishEvent : draft.FinishEvent;
			ChoiceChip(FinishWords(now, caster), anchor => Choices(anchor, StudioText.Get("effects.ask.done"), new[] { LookStage.AbilityEnd, LookStage.TakenOff }.Select(e => (FinishWords(e, caster), (string)null, e == now, (Action)(() => session.Change(d => d.FinishEvent = e))))));
			TypeName("done event", StudioText.Get("effects.typed.event"), LookStage.IsOwn(now) ? now : "", EffectsTyped.EventProblem, e => session.Change(d => d.FinishEvent = e), StudioText.Get("effects.typed.event_hint"));
			Note(StudioText.Get("effects.done.note", ("caster", caster)));
		}

		/// <summary>When an effect is done, in words ("as Gerald finishes", "as it is taken off a unit", "on its event Cut3").</summary>
		public static string FinishWords(string finish, string caster)
		{
			switch (finish)
			{
				case LookStage.AbilityEnd:
					return StudioText.Get("effects.done.end", ("caster", caster));
				case LookStage.TakenOff:
					return StudioText.Get("effects.done.taken_off");
				default:
					return StudioText.Get("effects.done.own", ("event", finish));
			}
		}

		/// <summary>A shake's switch and, when on, its strength and length steppers (each with a box to type one of its own), changed given the shake (null: none).</summary>
		private void ShakeSetting(LookShake shake, string label, Action<LookShake> changed)
		{
			Toggle(label, shake != null, on => changed(on ? new LookShake() : null));
			if (shake == null)
			{
				return;
			}
			Note(StudioText.Get("effects.shake.now", ("shake", LookStages.ShakeWords(shake))));
			int strength = (int)Math.Round(shake.Strength * 100);
			Stepper(StudioText.Get("effects.shake.strength", ("percent", strength)), StudioText.Get("effects.shake.strength_meaning"), step => changed(new LookShake { Strength = StepIn(ShakeStrengths, shake.Strength, step), Length = shake.Length }), step => step < 0 ? shake.Strength > ShakeStrengths[0] + 0.001 : shake.Strength < ShakeStrengths[ShakeStrengths.Length - 1] - 0.001);
			TypeNumber("shake strength", strength, EffectsTyped.ShakeStrength, value => changed(new LookShake { Strength = value / 100.0, Length = shake.Length }));
			Stepper(StudioText.Get("effects.shake.length", ("seconds", Seconds(shake.Length))), null, step => changed(new LookShake { Strength = shake.Strength, Length = StepIn(StageSeconds, shake.Length, step) }), step => step < 0 ? shake.Length > StageSeconds[0] + 0.001 : shake.Length < StageSeconds[StageSeconds.Length - 1] - 0.001);
			TypeNumber("shake length", shake.Length, EffectsTyped.Seconds, value => changed(new LookShake { Strength = shake.Strength, Length = value }));
		}

		/// <summary>The value a step from now gives in a list of steps (the next one up or down from where now is).</summary>
		public static double StepIn(double[] steps, double now, int step)
		{
			if (step > 0)
			{
				double up = steps.FirstOrDefault(v => v > now + 0.001);
				return up > 0 ? up : steps[steps.Length - 1];
			}
			double down = steps.LastOrDefault(v => v < now - 0.001);
			return down > 0 ? down : steps[0];
		}

		/// <summary>Under an effect of one part, making it an effect in stages: what that is (a charge on the hand until it strikes, then a burst until it finishes) and the button doing it.</summary>
		private void StagesOffer()
		{
			Heading(StudioText.Get("effects.settings.stages"));
			Note(StudioText.Get("effects.stages.offer_text", ("caster", CasterName())));
			ThemedButton make = UiAnchors.Register("effects.stages.make", Ui.Button(settingsBox, StudioText.Get("effects.stages.make"), () =>
			{
				session.MakeStaged(StudioText.Get("effects.stages.first_name"), !asCast);
				StudioEvents.Raise("look.staged");
			}, ButtonKind.Plain));
			make.name = "Make it in stages";
		}

		/// <summary>An effect in stages: what its stages do, each stage's card, + Add a stage, whether the fight waits for it, and its shader preset (every stage's).</summary>
		private void StagedSettings(LookDraft draft)
		{
			string caster = CasterName();
			Heading(StudioText.Get("effects.settings.stages"));
			Note(StudioText.Get("effects.stages.text", ("caster", caster)));
			Note(StudioText.Sentence(LookStages.Line(draft.Stages, caster, ShortPointWords)), "text");
			for (int i = 0; i < draft.Stages.Count; i++)
			{
				StageCard(draft, i, caster);
			}
			ThemedButton add = UiAnchors.Register("effects.stages.add", Ui.Button(settingsBox, StudioText.Get("effects.stages.add"), () => session.AddStage(null), ButtonKind.Plain));
			add.name = "Add a stage";
			add.interactable = draft.Stages.Count < LookStages.Most;
			Ui.WhyDisabled(add, () => StudioText.Sentence(StudioText.Get("effects.stages.most", ("most", LookStages.Most))));
			WaitsSetting(draft);
			FinishSetting(draft);
		}

		/// <summary>One stage's card: its number and name with Up, Down and Take out, its name typed, its art, where it shows, when it starts and stops, whether its frames repeat, its size and speed, its sound and its camera shake.</summary>
		private void StageCard(LookDraft draft, int index, string caster)
		{
			LookStage stage = draft.Stages[index];
			string name = stage.Name;
			TextMeshProUGUI title = Ui.Text(settingsBox, StudioText.Get("effects.stages.card", ("number", index + 1), ("name", name.Replace('_', ' '))), 21f, true, "text");
			title.name = "Stage " + name;
			HorizontalLayoutGroup head = Ui.Row(settingsBox, 8f);
			head.childAlignment = TextAnchor.MiddleLeft;
			ThemedButton up = SentenceView.Chip(head.transform, StudioText.Get("effects.stages.up"), "text", () => session.MoveStage(name, -1), 17f);
			up.interactable = index > 0;
			ThemedButton down = SentenceView.Chip(head.transform, StudioText.Get("effects.stages.down"), "text", () => session.MoveStage(name, 1), 17f);
			down.interactable = index < draft.Stages.Count - 1;
			ThemedButton remove = SentenceView.Chip(head.transform, StudioText.Get("effects.stages.remove"), "error", () => session.RemoveStage(name), 17f);
			remove.interactable = draft.Stages.Count > 1;
			Ui.WhyDisabled(remove, () => StudioText.Sentence(StudioText.Get("effects.stages.keep_one")));
			TypeName("stage name " + name, StudioText.Get("effects.stages.rename"), name, typed => LookStages.ValidName(typed.Trim()) ? null : StudioText.Sentence(StudioText.Get("effects.stages.name_wrong", ("typed", typed.Trim()))), typed =>
			{
				string why = session.RenameStage(name, typed);
				if (why != null)
				{
					Debug.LogWarning("STUDIO_EFFECTS " + why);
				}
			}, StudioText.Get("effects.stages.rename_hint"));
			StageArt(stage);
			PointChip(stage.AttachPoint, caster, p => session.ChangeStage(name, st => st.AttachPoint = p));
			TypeName("stage point " + name, StudioText.Get("effects.typed.point"), stage.AttachPoint, EffectsTyped.PointProblem, p => session.ChangeStage(name, st => st.AttachPoint = p), StudioText.Get("effects.typed.point_hint"));
			Toggle(StudioText.Get("effects.where.detached"), stage.Detached, on => session.ChangeStage(name, st => st.Detached = on));
			StageStart(stage, caster);
			StageStop(stage, caster);
			if (stage.Particles == null && !stage.ShowsNothing && (!string.IsNullOrEmpty(stage.Stop) || stage.Duration.HasValue))
			{
				Toggle(StudioText.Get("effects.stages.repeats"), stage.Loops, on => session.ChangeStage(name, st => st.Loops = on));
			}
			if (stage.Particles == null && !stage.ShowsNothing)
			{
				Stepper(StudioText.Get("effects.size.value", ("percent", LookDraft.Number(stage.SizePercent))), null, step => session.ChangeStage(name, st => st.SizePercent = StepSize(st.SizePercent, step)), step => step < 0 ? stage.SizePercent > 10 : stage.SizePercent < 400);
				TypeNumber("stage size " + name, stage.SizePercent, EffectsTyped.SizePercent, value => session.ChangeStage(name, st => st.SizePercent = value));
				StageSharpSetting(stage);
				Stepper(SpeedWords(stage.Fps), StudioText.Plural("effects.speed.meaning", session.StageFrameCount(name), ("seconds", Seconds(session.StageFramesSeconds(stage)))), step => session.ChangeStage(name, st => st.Fps = StepFps(st.Fps, step)), step => step < 0 ? stage.Fps > 1 : stage.Fps < 60);
				TypeNumber("stage speed " + name, stage.Fps, EffectsTyped.StageFps, value => session.ChangeStage(name, st => st.Fps = value));
				int order = stage.SortingOrder ?? draft.SortingOrder ?? LookDraft.DefaultSortingOrder;
				Note(StudioText.Get("effects.typed.draw_order"), "text");
				Stepper(order.ToString(CultureInfo.InvariantCulture), StudioText.Get("effects.typed.draw_order_meaning", ("usual", LookDraft.DefaultSortingOrder)), step => session.ChangeStage(name, st => st.SortingOrder = Mathf.Clamp(order + step, (int)EffectsTyped.SortingOrder.Least, (int)EffectsTyped.SortingOrder.Most)), step => step < 0 ? order > EffectsTyped.SortingOrder.Least : order < EffectsTyped.SortingOrder.Most);
				TypeNumber("stage draw order " + name, order, EffectsTyped.SortingOrder, value => session.ChangeStage(name, st => st.SortingOrder = (int)Math.Round(value)));
				StageShader(stage);
			}
			SoundSetting(stage.Sound, picked => session.ChangeStage(name, st => st.Sound = picked));
			ShakeSetting(stage.Shake, StudioText.Get("effects.shake.toggle_stage"), shake => session.ChangeStage(name, st => st.Shake = shake));
			if (!draft.Waits)
			{
				Toggle(StudioText.Get("effects.stages.waits"), stage.Waits, on => session.ChangeStage(name, st =>
				{
					st.Waits = on;
					st.WaitsFor = on ? st.WaitsFor : null;
				}));
				if (stage.Waits)
				{
					WaitsFor("stage waits at most " + name, stage.WaitsFor, value => session.ChangeStage(name, st => st.WaitsFor = value));
				}
			}
		}

		/// <summary>A stage's art: its frames (from which file, how many and how big, Change art) or the particle effect it shows (a chip picking another of the mod's), and the other way round as a choice.</summary>
		private void StageArt(LookStage stage)
		{
			string name = stage.Name;
			List<string> particles = ParticleFiles.List(session.ModRoot, ParticleFiles.ParticlesFolder).Select(p => p.name).ToList();
			if (stage.ShowsNothing)
			{
				Note(StudioText.Get("effects.stages.shows_nothing"), "text");
				SentenceView.WrapChip(settingsBox, StudioText.Get("effects.stages.use_frames"), "text", () => app?.ShowDialog(new StageArtDialog(session, name, () => Changed(true))));
				return;
			}
			if (stage.Particles != null)
			{
				Note(StudioText.Get("effects.stages.shows_particles", ("particles", LookFiles.Shown(session.ModRoot, stage.Particles))), "text");
				ChoiceChip(LookFiles.Shown(session.ModRoot, stage.Particles), anchor => Choices(anchor, StudioText.Get("effects.stages.ask_particles"), particles.Select(p => (LookFiles.Shown(session.ModRoot, p), (string)null, p == stage.Particles, (Action)(() => session.UseStageParticles(name, p))))));
				SentenceView.WrapChip(settingsBox, StudioText.Get("effects.stages.use_frames"), "text", () => app?.ShowDialog(new StageArtDialog(session, name, () => Changed(true))));
				return;
			}
			LookSource source = session.StageSource(name);
			(int width, int height) = session.StageFrameSize(name);
			Note(source == null ? StudioText.Get("effects.art.none") : StudioText.Get("effects.art.from", ("file", Path.GetFileName(source.Path.TrimEnd(Path.DirectorySeparatorChar)))), source == null ? "muted" : "text");
			List<ArtAnimationInfo> animations = session.StageAnimations(name);
			if (source != null && animations.Count > 1)
			{
				string shown = source.Animation ?? animations[0].ArtistName;
				ChoiceChip(StudioText.Get("effects.art.animation", ("name", shown)), anchor => Choices(anchor, StudioText.Get("effects.ask.animation"), animations.Select(a => (a.ArtistName, StudioText.Plural("effects.art.animation_frames", a.Frames), a.ArtistName == shown, (Action)(() =>
				{
					string why = session.UseStageArt(name, session.StageSource(name).Path, a.ArtistName);
					if (why != null)
					{
						Debug.LogWarning("STUDIO_EFFECTS " + why);
					}
				})))));
			}
			Note(StudioText.Plural("effects.art.frames", session.StageFrameCount(name), ("width", width), ("height", height)));
			if (source != null)
			{
				DetailSetting(name, session.StageDetail(name), LookKind.Effect, width, height, session.StageMemory(name), session.StageFrameCount(name), d => session.SetStageDetail(name, d));
			}
			if ((stage.Shader ?? session.Draft?.Shader)?.Preset == Warp)
			{
				Note(StudioText.Get("effects.shader.warp.mask_frames"), "text");
			}
			SentenceView.WrapChip(settingsBox, StudioText.Get("effects.art.change"), "text", () => app?.ShowDialog(new StageArtDialog(session, name, () => Changed(true))));
			SentenceView.WrapChip(settingsBox, StudioText.Get("effects.stages.use_nothing"), "text", () => session.UseStageNothing(name));
			if (particles.Count > 0)
			{
				RectTransform use = ChoiceChip(StudioText.Get("effects.stages.use_particles"), anchor => Choices(anchor, StudioText.Get("effects.stages.ask_particles"), particles.Select(p => (LookFiles.Shown(session.ModRoot, p), (string)null, false, (Action)(() =>
				{
					session.UseStageParticles(name, p);
					StudioEvents.Raise("stage.particles");
				})))));
				if (stage == session.Draft.Stages.Last())
				{
					UiAnchors.Register("effects.stage.particles", use);
				}
			}
		}

		/// <summary>When a stage starts: a chip of the caster's moments (as it starts, as it strikes or throws, as it finishes, a time after it starts), an event of its own typed, and a time after its moment stepped.</summary>
		private void StageStart(LookStage stage, string caster)
		{
			string name = stage.Name;
			Note(StudioText.Get("effects.stages.starts"), "text");
			ChoiceChip(LookStages.StartWords(stage, caster), anchor => Choices(anchor, StudioText.Get("effects.stages.ask_start"), new (string words, string start, double delay)[]
			{
				(LookStages.MomentWords(LookStage.PutOn, caster), LookStage.PutOn, 0),
				(LookStages.MomentWords(LookStage.AbilityStart, caster), LookStage.AbilityStart, 0),
				(LookStages.MomentWords(LookStage.AbilityAction, caster), LookStage.AbilityAction, 0),
				(LookStages.MomentWords(LookStage.AbilityEnd, caster), LookStage.AbilityEnd, 0),
				(StudioText.Get("effects.stages.after_start", ("caster", caster)), LookStage.AbilityStart, 0.3)
			}.Select(c => (c.words, (string)null, c.start == stage.Start && (c.delay > 0) == (stage.Delay > 0), (Action)(() => session.ChangeStage(name, st =>
			{
				st.Start = c.start;
				st.Delay = c.delay;
			}))))));
			TypeName("stage start event " + name, StudioText.Get("effects.typed.event"), LookStage.IsOwn(stage.Start) ? stage.Start : "", EffectsTyped.EventProblem, e => session.ChangeStage(name, st => st.Start = e), StudioText.Get("effects.typed.event_hint"));
			if (stage.Start != LookStage.PutOn && stage.Start != LookStage.TakenOff)
			{
				Toggle(StudioText.Get("effects.stages.also_put_on"), stage.AlsoPutOn, on => session.ChangeStage(name, st => st.AlsoPutOn = on));
			}
			Stepper(stage.Delay > 0 ? StudioText.Get("effects.stages.later_by", ("seconds", Seconds(stage.Delay))) : StudioText.Get("effects.stages.at_once"), StudioText.Get("effects.stages.later_meaning"), step => session.ChangeStage(name, st => st.Delay = step < 0 && st.Delay <= StageSeconds[0] + 0.001 ? 0 : StepIn(StageSeconds, st.Delay, step)), step => step < 0 ? stage.Delay > 0 : stage.Delay < StageSeconds[StageSeconds.Length - 1] - 0.001);
			TypeNumber("stage delay " + name, stage.Delay, EffectsTyped.Seconds.With(0, StudioText.Get("effects.stages.at_once")), value => session.ChangeStage(name, st => st.Delay = value));
		}

		/// <summary>When a stage stops: a chip of the caster's moments and of the stage's own time (after a time, once its frames or particles are over), an event of its own typed, and its time stepped.</summary>
		private void StageStop(LookStage stage, string caster)
		{
			string name = stage.Name;
			Note(StudioText.Get("effects.stages.stops"), "text");
			string over = stage.Particles != null ? StudioText.Get("effects.stages.stop.particles_over") : StudioText.Get("effects.stages.stop.frames_over");
			ChoiceChip(LookStages.StopWords(stage, caster), anchor => Choices(anchor, StudioText.Get("effects.stages.ask_stop"), new (string words, string stop, double? seconds)[]
			{
				(LookStages.MomentWords(LookStage.AbilityAction, caster), LookStage.AbilityAction, null),
				(LookStages.MomentWords(LookStage.AbilityEnd, caster), LookStage.AbilityEnd, null),
				(LookStages.MomentWords(LookStage.TakenOff, caster), LookStage.TakenOff, null),
				(StudioText.Get("effects.stages.stop.after", ("seconds", Seconds(stage.Duration ?? 0.5))), "", stage.Duration ?? 0.5),
				(over, "", null)
			}.Select(c => (c.words, (string)null, c.stop == (stage.Stop ?? "") && (c.stop.Length > 0 || c.seconds.HasValue == stage.Duration.HasValue), (Action)(() => session.ChangeStage(name, st =>
			{
				st.Stop = c.stop;
				st.Duration = c.stop.Length > 0 ? st.Duration : c.seconds;
				if (c.stop.Length == 0 && !c.seconds.HasValue)
				{
					st.Loops = false;
				}
			}))))));
			TypeName("stage stop event " + name, StudioText.Get("effects.typed.event"), LookStage.IsOwn(stage.Stop) ? stage.Stop : "", EffectsTyped.EventProblem, e => session.ChangeStage(name, st => st.Stop = e), StudioText.Get("effects.typed.event_hint"));
			if (string.IsNullOrEmpty(stage.Stop) && stage.Duration.HasValue)
			{
				Stepper(StudioText.Get("effects.how_long.seconds", ("seconds", Seconds(stage.Duration.Value))), null, step => session.ChangeStage(name, st => st.Duration = StepIn(StageSeconds, st.Duration ?? 0.5, step)), step => step < 0 ? stage.Duration.Value > StageSeconds[0] + 0.001 : stage.Duration.Value < StageSeconds[StageSeconds.Length - 1] - 0.001);
				TypeNumber("stage how long " + name, stage.Duration.Value, EffectsTyped.Seconds, value => session.ChangeStage(name, st => st.Duration = value));
			}
		}
	}

	/// <summary>Picking art for one of an effect in stages' stages: a file or folder typed, picked with Browse, or one found in the mod's source folder; Use reads it at once into the stage's own folder of frames and keeps it live, or says why it can't.</summary>
	public sealed class StageArtDialog : StudioPage
	{
		private readonly EffectsSession session;

		private readonly string stage;

		private readonly Action used;

		private string typed;

		/// <summary>The dialog for a stage's art (by its name), used called once it is read.</summary>
		public StageArtDialog(EffectsSession session, string stage, Action used)
		{
			this.session = session;
			this.stage = stage;
			this.used = used;
			typed = session.StageSource(stage)?.Path ?? "";
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("effects.stages.art_title", ("name", stage.Replace('_', ' ')));

		/// <summary>Lays out the explanation, the path field with Browse and Use, the art found in the mod's source folder, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("effects.stages.art_text"), WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(panel, 12f);
			TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("workbench.art.hint"), typed, text => typed = text);
			TextMeshProUGUI problem = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			FilePicker.Browse(row.transform, app, () => FileUse.Art(session.ModRoot, string.IsNullOrWhiteSpace(typed) ? session.StageSource(stage)?.Path : typed), path =>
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
			string why = session.UseStageArt(stage, FilePaths.Typed(path, session.ModRoot) ?? "", null);
			if (why != null)
			{
				problem.text = StudioText.Sentence(why);
				return;
			}
			app.CloseDialog();
			used?.Invoke();
		}
	}
}
