using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Art;
using Lokr.Studio.Effects;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>One of a mod's looks open on the effects screen (a sprite effect or projectile, a particle effect or a variant of a game asset): its settings (LookDraft, ParticleDraft, VariantDraft), written into the mod at once on every change (fx.json or projectile.json: the game's own format, so the game's loader builds it as the game will), its art kept live (LookArt under an ArtWatcher: saving the art rewrites its frames), the content the screen's stage plays it from read again after each write, and a running game told (LiveSources). No interface: the screen shows it.</summary>
	public sealed partial class EffectsSession
	{
		private ArtWatcher watcher;

		private LookArt art;

		/// <summary>A session of a mod's particle effect.</summary>
		public EffectsSession(string modRoot, ParticleDraft particles, StudioContent content)
		{
			ModRoot = Path.GetFullPath(modRoot);
			Particles = particles ?? throw new ArgumentNullException(nameof(particles));
			Content = content;
		}

		/// <summary>A session of a mod's variant of a game asset.</summary>
		public EffectsSession(string modRoot, VariantDraft variant, StudioContent content)
		{
			ModRoot = Path.GetFullPath(modRoot);
			Variant = variant ?? throw new ArgumentNullException(nameof(variant));
			Content = content;
		}

		/// <summary>A session of a mod's sprite effect or projectile, its content read from the mods folder holding the mod (or the content given).</summary>
		public EffectsSession(string modRoot, LookDraft draft, StudioContent content)
		{
			ModRoot = Path.GetFullPath(modRoot);
			Draft = draft ?? throw new ArgumentNullException(nameof(draft));
			Content = content;
			RayIfItsTemplateIs(draft);
			if (draft.Staged)
			{
				foreach (LookStage stage in draft.Stages.Where(st => st.Particles == null))
				{
					LookSource staged = LookFiles.ReadStageSource(ModRoot, draft.Name, stage.Name);
					if (staged != null && (File.Exists(staged.Path) || Directory.Exists(staged.Path)))
					{
						WatchStage(stage.Name, staged);
					}
				}
				return;
			}
			LookSource source = LookFiles.ReadSource(ModRoot, draft.Name);
			if (source != null && (File.Exists(source.Path) || Directory.Exists(source.Path)))
			{
				Watch(source);
			}
		}

		private readonly Dictionary<string, (LookArt art, ArtWatcher watcher)> stageArt = new Dictionary<string, (LookArt, ArtWatcher)>(StringComparer.OrdinalIgnoreCase);

		/// <summary>Where a stage's art comes from, or null when none is known.</summary>
		public LookSource StageSource(string stage)
		{
			return stageArt.TryGetValue(stage, out (LookArt art, ArtWatcher watcher) kept) ? new LookSource { Path = kept.art.Source, Animation = kept.art.Animation, Detail = kept.art.Detail } : null;
		}

		/// <summary>The animations a stage's art holds now, for picking one.</summary>
		public List<ArtAnimationInfo> StageAnimations(string stage)
		{
			return stageArt.TryGetValue(stage, out (LookArt art, ArtWatcher watcher) kept) ? LookArt.AnimationsIn(kept.art.Source) : new List<ArtAnimationInfo>();
		}

		/// <summary>How many frames a stage plays.</summary>
		public int StageFrameCount(string stage)
		{
			return Draft == null ? 0 : LookFiles.StageFrames(ModRoot, Draft.Name, stage).Count;
		}

		/// <summary>A stage's frames' size as written (width, height), or 0, 0 without frames.</summary>
		public (int width, int height) StageFrameSize(string stage)
		{
			List<string> frames = Draft == null ? new List<string>() : LookFiles.StageFrames(ModRoot, Draft.Name, stage);
			if (frames.Count == 0)
			{
				return (0, 0);
			}
			try
			{
				ArtImage first = ArtPng.Decode(File.ReadAllBytes(frames[0]));
				return (first.Width, first.Height);
			}
			catch (Exception exception) when (exception is IOException || exception is ArtReadException)
			{
				return (0, 0);
			}
		}

		/// <summary>How long a stage's frames take once at its frame rate, in seconds (the game's 0.6 for one picture).</summary>
		public double StageFramesSeconds(LookStage stage)
		{
			int frames = StageFrameCount(stage.Name);
			return frames > 1 ? (double)frames / Math.Max(1, stage.Fps) : 0.6;
		}

		/// <summary>Makes an effect of one part an effect in stages: its frames moved into its first stage's folder named from words (their art noted for it), its place, start, delay, sound, size, speed and draw order that stage's (stopping as the effect of one part stopped when its file says, else one shown as its caster starts stopping as it strikes, else as it finishes), starting as it is put on too only where the effect of one part was put on (OnePartPutOn: shownOnHit, the stage showing it on a unit hit); the particle effects it showed with its frames (its file's own "particles", which the game would otherwise show on every stage) each a stage of its own with the same moments, the first stage itself when it had no frames; then, for one without particles of its own, a second stage following it (AddStage); nothing changed, Refused saying why, when it can't be written.</summary>
		public void MakeStaged(string firstWords, bool shownOnHit = false)
		{
			if (Draft == null || Draft.Kind != LookKind.Effect || Draft.Staged)
			{
				return;
			}
			string cast = KeptSettings.Get(Draft.Kept, "castCreateEvent") as string ?? (Draft.Timing == LookTiming.AtStart ? LookStage.AbilityStart : LookStage.AbilityAction);
			string kept = KeptSettings.Get(Draft.Kept, "removeEvent") as string;
			List<string> particles = OwnParticles(Draft);
			List<string> frames = LookFiles.FramesOf(ModRoot, Draft.Name);
			LookStage first = new LookStage
			{
				Name = LookStages.NameFrom(firstWords, new LookStage[0]),
				AttachPoint = Draft.AttachPoint,
				Detached = Draft.Detached,
				Start = cast.Length > 0 ? cast : LookStage.PutOn,
				AlsoPutOn = cast.Length > 0 && OnePartPutOn(shownOnHit),
				Stop = kept ?? (Draft.StartEvent == null && Draft.Timing == LookTiming.AtStart && particles.Count == 0 ? LookStage.AbilityAction : LookStage.AbilityEnd),
				Delay = KeptSettings.Get(Draft.Kept, "delay") is double delay && delay > 0 ? delay : 0,
				Duration = Draft.Duration,
				Loops = Draft.Loops,
				Fps = Draft.Fps,
				SizePercent = Draft.SizePercent,
				Sharp = Draft.Sharp,
				SortingOrder = Draft.SortingOrder,
				Sound = Draft.Sound,
				Shake = Draft.Shake?.Clone()
			};
			List<LookStage> stages = new List<LookStage> { first };
			foreach (string shown in particles)
			{
				if (frames.Count == 0 && first.Particles == null)
				{
					first.Particles = shown;
					continue;
				}
				if (stages.Count >= LookStages.Most)
				{
					break;
				}
				LookStage own = first.Clone();
				own.Name = LookStages.NameFrom(LookNames.Words(shown), stages);
				own.Particles = shown;
				own.Loops = false;
				own.SortingOrder = null;
				own.Sharp = null;
				own.Shader = null;
				own.Sound = null;
				own.Shake = null;
				stages.Add(own);
			}
			string folder = LookFiles.StageFolder(ModRoot, Draft.Name, first.Name);
			LookSource source = Source;
			List<string> touched = new List<string>();
			LookDraft copy = Draft.Clone();
			copy.Stages = stages;
			copy.Shake = null;
			copy.Kept = copy.Kept.Where(k => k.Key != "createEvent" && k.Key != "castCreateEvent" && k.Key != "removeEvent" && k.Key != "delay" && k.Key != "particles" && k.Key != "sortingOrder").ToList();
			if (!Wrote(() =>
			{
				ModChange.Check(frames.Concat(frames.Select(f => Path.Combine(folder, Path.GetFileName(f)))).Concat(new[] { FilePath, LookFiles.NotePath(ModRoot, Draft.Name) }), null, ModRoot);
				Directory.CreateDirectory(folder);
				foreach (string frame in frames)
				{
					string moved = Path.Combine(folder, Path.GetFileName(frame));
					File.Move(frame, moved);
					touched.Add(frame);
					touched.Add(moved);
				}
				if (source != null)
				{
					if (first.Particles == null)
					{
						LookFiles.WriteStageSource(ModRoot, Draft.Name, first.Name, source);
					}
					LookFiles.ForgetSource(ModRoot, Draft.Name);
				}
				return LookFiles.Save(ModRoot, copy).path;
			}, out string path))
			{
				return;
			}
			art = null;
			watcher = null;
			Draft = copy;
			if (source != null && first.Particles == null)
			{
				WatchStage(first.Name, source, false);
			}
			touched.Add(path);
			Touch(touched);
			if (particles.Count == 0)
			{
				AddStage(null, true);
			}
		}

		/// <summary>The particle effects an effect of one part shows with its frames (its file's own "particles", one name or a list), in its order.</summary>
		public static List<string> OwnParticles(LookDraft draft)
		{
			object own = draft == null ? null : KeptSettings.Get(draft.Kept, "particles");
			if (own is string one)
			{
				return one.Length > 0 ? new List<string> { one } : new List<string>();
			}
			return own is List<object> several ? several.OfType<string>().Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList() : new List<string>();
		}

		/// <summary>Whether an effect of one part starts as it is put on (a unit hit, a status): its file's own createEvent says so, else (the game's "start", which a cast effect never meets) the mod puts it on a unit (LookDelete.PutOnBy: an ability names it other than as its cast effect) or the stage shows it on a unit hit (shownOnHit); a cast effect, or one nothing uses yet shown on its caster, starts on its cast moment alone.</summary>
		public bool OnePartPutOn(bool shownOnHit)
		{
			if (Draft == null)
			{
				return false;
			}
			if (KeptSettings.Get(Draft.Kept, "createEvent") is string created)
			{
				return created == LookStage.PutOn;
			}
			return shownOnHit || LookDelete.PutOnBy(ModRoot, Draft.Name);
		}

		/// <summary>Adds a stage after the last (at most LookStages.Most), named from words (else stageN): a copy of the last stage's art (its frames copied, its art noted for it), place and moments (when it starts and stops, also as it is put on, how long after its moment), without its sound or shake; nothing changed, Refused saying why, when it can't be written.</summary>
		public void AddStage(string words)
		{
			AddStage(words, false);
		}

		/// <summary>Adds a stage as AddStage does; following: the stage after an effect of one part made in stages (MakeStaged), starting where the last stops (as it strikes when the last stops on its own time) and stopping as its caster finishes (once its frames are over when it starts then), not also as it is put on.</summary>
		private void AddStage(string words, bool following)
		{
			if (Draft == null || !Draft.Staged || Draft.Stages.Count >= LookStages.Most)
			{
				return;
			}
			LookStage last = Draft.Stages[Draft.Stages.Count - 1];
			LookStage made = last.Clone();
			made.Name = LookStages.NameFrom(words, Draft.Stages);
			if (following)
			{
				made.Start = string.IsNullOrEmpty(last.Stop) || last.Stop == LookStage.TakenOff ? LookStage.AbilityAction : last.Stop;
				made.AlsoPutOn = false;
				made.Delay = 0;
				made.Stop = made.Start == LookStage.AbilityEnd ? "" : LookStage.AbilityEnd;
				made.Duration = null;
				made.Loops = made.Loops && made.Stop.Length > 0;
			}
			made.Sound = null;
			made.Shake = null;
			made.Waits = false;
			made.WaitsFor = null;
			List<string> frames = last.Particles == null && !last.ShowsNothing ? LookFiles.StageFrames(ModRoot, Draft.Name, last.Name) : new List<string>();
			string folder = LookFiles.StageFolder(ModRoot, Draft.Name, made.Name);
			LookSource source = StageSource(last.Name);
			List<string> touched = new List<string>();
			LookDraft copy = Draft.Clone();
			copy.Stages.Add(made);
			if (!Wrote(() =>
			{
				ModChange.Check(frames.Select(f => Path.Combine(folder, Path.GetFileName(f))).Concat(new[] { FilePath, LookFiles.NotePath(ModRoot, Draft.Name) }), null, ModRoot);
				if (frames.Count > 0)
				{
					Directory.CreateDirectory(folder);
				}
				foreach (string frame in frames)
				{
					string target = Path.Combine(folder, Path.GetFileName(frame));
					File.Copy(frame, target, true);
					touched.Add(target);
				}
				if (source != null)
				{
					LookFiles.WriteStageSource(ModRoot, Draft.Name, made.Name, source);
				}
				return LookFiles.Save(ModRoot, copy).path;
			}, out string path))
			{
				return;
			}
			Draft = copy;
			if (source != null)
			{
				WatchStage(made.Name, source, false);
			}
			touched.Add(path);
			Touch(touched);
		}

		/// <summary>Takes a stage out (its frames' folder and the note of its art with it); the last one left stays, as an effect in stages has one at least.</summary>
		public void RemoveStage(string name)
		{
			if (Draft == null || Draft.Stages.Count <= 1 || Draft.Stage(name) == null)
			{
				return;
			}
			string folder = LookFiles.StageFolder(ModRoot, Draft.Name, Draft.Stage(name).Name);
			List<string> frames = LookFiles.StageFrames(ModRoot, Draft.Name, name);
			LookDraft copy = Draft.Clone();
			copy.Stages.RemoveAll(st => string.Equals(st.Name, name, StringComparison.OrdinalIgnoreCase));
			if (!Wrote(() =>
			{
				ModChange.Check(frames.Concat(new[] { FilePath, LookFiles.NotePath(ModRoot, Draft.Name) }), null, ModRoot);
				string written = LookFiles.Save(ModRoot, copy).path;
				if (Directory.Exists(folder))
				{
					Directory.Delete(folder, true);
				}
				LookFiles.WriteStageSource(ModRoot, Draft.Name, name, null);
				return written;
			}, out string path))
			{
				return;
			}
			Draft = copy;
			stageArt.Remove(name);
			Touch(frames.Concat(new[] { path }));
		}

		/// <summary>Moves a stage earlier (step -1) or later (+1) in the file; nothing at either end.</summary>
		public void MoveStage(string name, int step)
		{
			int at = Draft?.Stages.FindIndex(st => string.Equals(st.Name, name, StringComparison.OrdinalIgnoreCase)) ?? -1;
			int to = at + step;
			if (at < 0 || to < 0 || to >= Draft.Stages.Count)
			{
				return;
			}
			Change(d =>
			{
				LookStage moved = d.Stages[at];
				d.Stages.RemoveAt(at);
				d.Stages.Insert(to, moved);
			});
		}

		/// <summary>Renames a stage (its frames' folder and the note of its art moved with it); why not in words (a name taken or not a stage's), or null.</summary>
		public string RenameStage(string name, string newName)
		{
			LookStage stage = Draft?.Stage(name);
			if (stage == null || newName == stage.Name)
			{
				return null;
			}
			if (!LookStages.ValidName(newName))
			{
				return StudioText.Get("effects.stages.name_wrong", ("typed", newName));
			}
			if (Draft.Stages.Any(st => st != stage && string.Equals(st.Name, newName, StringComparison.OrdinalIgnoreCase)))
			{
				return StudioText.Get("effects.stages.name_taken", ("typed", newName));
			}
			string from = LookFiles.StageFolder(ModRoot, Draft.Name, stage.Name);
			string to = LookFiles.StageFolder(ModRoot, Draft.Name, newName);
			List<string> frames = LookFiles.StageFrames(ModRoot, Draft.Name, stage.Name);
			LookSource source = StageSource(stage.Name);
			LookDraft copy = Draft.Clone();
			copy.Stage(stage.Name).Name = newName;
			if (!Wrote(() =>
			{
				ModChange.Check(frames.Concat(frames.Select(f => Path.Combine(to, Path.GetFileName(f)))).Concat(new[] { FilePath, LookFiles.NotePath(ModRoot, Draft.Name) }), null, ModRoot);
				if (Directory.Exists(from))
				{
					Directory.Move(from, to);
				}
				LookFiles.WriteStageSource(ModRoot, Draft.Name, stage.Name, null);
				if (source != null)
				{
					LookFiles.WriteStageSource(ModRoot, Draft.Name, newName, source);
				}
				return LookFiles.Save(ModRoot, copy).path;
			}, out string path))
			{
				return ModChange.Said(LastRefused, ModRoot);
			}
			Draft = copy;
			stageArt.Remove(stage.Name);
			if (source != null)
			{
				WatchStage(newName, source, false);
			}
			Touch(frames.Concat(frames.Select(f => Path.Combine(to, Path.GetFileName(f)))).Concat(new[] { path }));
			return null;
		}

		/// <summary>Changes one of its stages (by name): as Change, on the stage.</summary>
		public void ChangeStage(string name, Action<LookStage> change)
		{
			Change(d =>
			{
				LookStage stage = d.Stage(name);
				if (stage != null)
				{
					change(stage);
				}
			});
		}

		/// <summary>Uses other art for a stage (a file or folder, and the animation picked in it; null: the first), read at once into its folder and kept live, its particle effect given up for it, the rest of the stage kept (its speed too, unless it had no frames and the art says its own frame rate); why it can't (in words), or null.</summary>
		public string UseStageArt(string stage, string source, string animation)
		{
			if (Draft?.Stage(stage) == null)
			{
				return null;
			}
			if (string.IsNullOrWhiteSpace(source))
			{
				return StudioText.Get("workbench.art.type_first");
			}
			string full = Path.GetFullPath(source.Trim());
			if (!File.Exists(full) && !Directory.Exists(full))
			{
				return StudioText.Get("workbench.art.not_found", ("path", full));
			}
			if (ArtSources.Find(full).Count == 0)
			{
				return StudioText.Get("workbench.art.no_art", ("path", full));
			}
			LookSource picked = new LookSource { Path = full, Animation = animation, Detail = StageSource(stage)?.Detail };
			string folder = LookFiles.StageFolder(ModRoot, Draft.Name, stage);
			bool hadFrames = Draft.Stage(stage).Particles == null && !Draft.Stage(stage).ShowsNothing;
			ArtImportReport report;
			string path;
			LookDraft copy = Draft.Clone();
			copy.Stage(stage).Particles = null;
			copy.Stage(stage).ShowsNothing = false;
			try
			{
				ModChange.Check(LookFiles.StageFrames(ModRoot, Draft.Name, stage).Concat(new[] { Path.Combine(folder, LookArt.FrameFile(0)), FilePath, LookFiles.NotePath(ModRoot, Draft.Name) }), null, ModRoot);
				LookFiles.WriteStageSource(ModRoot, Draft.Name, stage, picked);
				WatchStage(stage, picked, false);
				report = stageArt[stage].art.Import();
				ArtReport = report;
				int artFps = stageArt[stage].art.Used?.Fps ?? 0;
				if (report.Wrote && !hadFrames && artFps > 0)
				{
					copy.Stage(stage).Fps = artFps;
				}
				path = LookFiles.Save(ModRoot, copy).path;
			}
			catch (Exception problem) when (ModChange.IsFileProblem(problem))
			{
				LastRefused = problem;
				return ModChange.Said(problem, ModRoot);
			}
			Draft = copy;
			ArtProblem = null;
			Touch(report.Written.Concat(report.Removed).Concat(new[] { path }));
			return report.Wrote ? null : report.Notes.All.Count > 0 ? ArtWords.Text(report.Notes.All[0]) : StudioText.Get("workbench.art.no_art", ("path", full));
		}

		/// <summary>Has a stage show nothing (its sound and shake alone; its frames' folder taken away); nothing changed, Refused saying why, when it can't be written.</summary>
		public void UseStageNothing(string stage)
		{
			UseStageParticles(stage, null);
		}

		/// <summary>Has a stage show one of the mod's particle effects instead of frames (null: nothing), its frames' folder taken away; nothing changed, Refused saying why, when it can't be written.</summary>
		public void UseStageParticles(string stage, string particles)
		{
			if (Draft?.Stage(stage) == null)
			{
				return;
			}
			string folder = LookFiles.StageFolder(ModRoot, Draft.Name, stage);
			List<string> frames = LookFiles.StageFrames(ModRoot, Draft.Name, stage);
			LookDraft copy = Draft.Clone();
			copy.Stage(stage).Particles = string.IsNullOrEmpty(particles) ? null : particles;
			copy.Stage(stage).ShowsNothing = string.IsNullOrEmpty(particles);
			if (!Wrote(() =>
			{
				ModChange.Check(frames.Concat(new[] { FilePath, LookFiles.NotePath(ModRoot, Draft.Name) }), null, ModRoot);
				string written = LookFiles.Save(ModRoot, copy).path;
				if (Directory.Exists(folder))
				{
					Directory.Delete(folder, true);
				}
				LookFiles.WriteStageSource(ModRoot, Draft.Name, stage, null);
				return written;
			}, out string path))
			{
				return;
			}
			Draft = copy;
			stageArt.Remove(stage);
			Touch(frames.Concat(new[] { path }));
		}

		private void WatchStage(string stage, LookSource source, bool import = true)
		{
			LookArt stageImporter = new LookArt(source.Path, ModRoot, Draft.Name, Draft.Kind, source.Animation, stage) { Detail = source.Detail };
			ArtWatcher stageWatcher = new ArtWatcher(stageImporter);
			stageArt[stage] = (stageImporter, stageWatcher);
			stageWatcher.Updated += update =>
			{
				ArtUpdate = update;
				if (update.Report != null)
				{
					ArtReport = update.Report;
				}
				if (update.Report != null && update.Report.Changed)
				{
					string path;
					try
					{
						path = LookFiles.Save(ModRoot, Draft).path;
					}
					catch (Exception problem) when (ModChange.IsFileProblem(problem))
					{
						ArtProblem = ModChange.Said(problem, ModRoot);
						Changed?.Invoke();
						return;
					}
					ArtProblem = null;
					Touch(update.Report.Written.Concat(update.Report.Removed).Concat(new[] { path }));
					return;
				}
				Changed?.Invoke();
			};
			List<string> frames = LookFiles.StageFrames(ModRoot, Draft.Name, stage);
			bool stale = frames.Count == 0 || ArtSources.Files(source.Path).Any(f => File.GetLastWriteTimeUtc(f) > frames.Select(File.GetLastWriteTimeUtc).Min());
			if (import && stale)
			{
				stageWatcher.Begin();
			}
			else
			{
				stageWatcher.Resume();
			}
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The sprite effect or projectile as it is now, or null for a particle effect or variant.</summary>
		public LookDraft Draft { get; private set; }

		/// <summary>The particle effect as it is now, or null.</summary>
		public ParticleDraft Particles { get; private set; }

		/// <summary>The variant as it is now, or null.</summary>
		public VariantDraft Variant { get; private set; }

		/// <summary>How the look is made.</summary>
		public LookForm Form => Particles != null ? LookForm.Particles : Variant != null ? LookForm.Variant : LookForm.Sprite;

		/// <summary>The look's name, as abilities use it.</summary>
		public string Name => Particles?.Name ?? Variant?.Name ?? Draft.Name;

		/// <summary>The look's name as the modder gave it, in their own words (LookFiles.Shown).</summary>
		public string Shown => LookFiles.Shown(ModRoot, Name);

		/// <summary>Whether it is used as an effect or as a projectile (a variant as its base is).</summary>
		public LookKind Kind => Particles != null ? LookKind.Effect : Variant != null ? GameLooks.VariantKind(Variant) ?? LookKind.Effect : Draft.Kind;

		/// <summary>The content its stage plays it from (null: none, as in tests of the files alone).</summary>
		public StudioContent Content { get; }

		/// <summary>Where its art comes from, or null when none is known.</summary>
		public LookSource Source => art == null ? null : new LookSource { Path = art.Source, Animation = art.Animation, Detail = art.Detail };

		/// <summary>The last import of its art, or null.</summary>
		public ArtImportReport ArtReport { get; private set; }

		/// <summary>The last update of its art after a save, or null.</summary>
		public ArtUpdate ArtUpdate { get; private set; }

		/// <summary>The files its last change wrote (full paths).</summary>
		public List<string> Written { get; } = new List<string>();

		/// <summary>Raised after every change (its settings, or its art saved).</summary>
		public event Action Changed;

		/// <summary>Raised when a change couldn't be written (the computer refused it, checked first, or it stopped on the way): the look stays as it was, nothing changed; with the failure, for the screen to say why (ModChange.Said).</summary>
		public event Action<Exception> Refused;

		/// <summary>Why its art saved in the art program couldn't be read into the mod (in Mod Studio's words), or null: the frames kept as they were until it can be.</summary>
		public string ArtProblem { get; private set; }

		/// <summary>The last change that couldn't be written, or null once one was.</summary>
		public Exception LastRefused { get; private set; }

		/// <summary>A look's session made from art: its frames read from the source's animation (picked by the artist's name for it; null: the first), named from words (not one the mod has), its frame rate the art's; null with why (in words) when the art can't be read, or when the mod's folders can't be written (naming the look that wasn't made first, as every refusal does: A5-18).</summary>
		public static EffectsSession Make(string modRoot, LookKind kind, string words, string source, string animation, StudioContent content, out string why)
		{
			why = null;
			HashSet<string> others = OtherMods.LookNames(modRoot);
			string name = LookFiles.NameFrom(words, kind, n => LookFiles.Has(modRoot, n) || others.Contains(n));
			string folder = LookFiles.FolderOf(modRoot, name);
			string note = LookFiles.NotePath(modRoot, name);
			bool noteThere = File.Exists(note);
			bool folderThere = Directory.Exists(folder);
			ArtImportReport report;
			LookDraft draft;
			try
			{
				ModChange.Check(new[] { Path.Combine(folder, LookArt.FrameFile(0)), LookFiles.SettingsPath(modRoot, kind, name), note }, null, modRoot);
				LookArt importer = new LookArt(source, modRoot, name, kind, animation);
				report = importer.Import();
				if (!report.Wrote)
				{
					why = report.Notes.All.Count > 0 ? ArtWords.Text(report.Notes.All[0]) : StudioText.Get("workbench.art.no_art", ("path", source));
					return null;
				}
				draft = LookDraft.New(kind, name);
				draft.Fps = report.Fps > 0 ? report.Fps : LookDraft.DefaultFps;
				draft.DrawScale = ScaleOf(draft);
				LookFiles.Save(modRoot, draft);
				LookFiles.WriteSource(modRoot, name, new LookSource { Path = source, Animation = animation });
				LookFiles.WriteWords(modRoot, name, words);
			}
			catch (Exception problem) when (ModChange.IsFileProblem(problem))
			{
				TakeAwayNew(folderThere ? null : folder, noteThere ? null : note);
				why = StudioText.Get("effects.new_failed", ("name", string.IsNullOrWhiteSpace(words) ? name : words.Trim())) + StudioText.Get("common.full_stop") + " " + ModChange.Said(problem, modRoot);
				return null;
			}
			EffectsSession session = new EffectsSession(modRoot, draft, content);
			session.ArtReport = report;
			session.Touch(report.Written.Concat(report.Removed).Concat(new[] { LookFiles.SettingsPath(modRoot, kind, name) }));
			return session;
		}

		/// <summary>The scale the game draws a look's frames at beyond their pixels per unit: a projectile's template's sprite scale (GameLooks), 1 for an effect or when the game's bundles can't be read.</summary>
		public static double ScaleOf(LookDraft draft)
		{
			if (draft.Kind != LookKind.Projectile)
			{
				return 1;
			}
			try
			{
				return GameLooks.Projectile(draft.Template)?.SpriteScale ?? 1;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_EFFECTS no scale for " + draft.Template + ": " + exception.Message);
				return 1;
			}
		}

		/// <summary>A session of a look the mod has (a sprite effect or projectile, else a particle effect, else a variant), or null when it has none of that name.</summary>
		public static EffectsSession Open(string modRoot, string name, StudioContent content)
		{
			LookDraft draft = LookFiles.Load(modRoot, name, ScaleOf);
			if (draft != null)
			{
				return new EffectsSession(modRoot, draft, content);
			}
			ParticleDraft particles = ParticleFiles.LoadParticles(modRoot, name);
			if (particles != null)
			{
				return new EffectsSession(modRoot, particles, content);
			}
			VariantDraft variant = ParticleFiles.LoadVariant(modRoot, name);
			return variant == null ? null : new EffectsSession(modRoot, variant, content);
		}

		/// <summary>A new particle effect from a starting point (ParticleDraft.Starts), named from words (not a look the mod has), written into the mod.</summary>
		public static EffectsSession MakeParticles(string modRoot, string words, string start, StudioContent content)
		{
			HashSet<string> others = OtherMods.LookNames(modRoot);
			string name = LookFiles.NameFrom(words, LookKind.Effect, n => LookFiles.Has(modRoot, n) || others.Contains(n) || ParticleFiles.List(modRoot, ParticleFiles.ParticlesFolder).Any(f => string.Equals(f.name, n, StringComparison.OrdinalIgnoreCase)) || ParticleFiles.List(modRoot, ParticleFiles.VariantsFolder).Any(f => string.Equals(f.name, n, StringComparison.OrdinalIgnoreCase)));
			ParticleDraft draft = ParticleDraft.New(name, start);
			string path = WriteNew(modRoot, name, ParticleFiles.PathOf(modRoot, ParticleFiles.ParticlesFolder, name), () => ParticleFiles.Save(modRoot, draft).path, words);
			EffectsSession session = new EffectsSession(modRoot, draft, content);
			session.Touch(new[] { path });
			return session;
		}

		/// <summary>A new variant of one of the game's (or a mod's) effects or projectiles, named from words (not a look the mod has), written into the mod.</summary>
		public static EffectsSession MakeVariant(string modRoot, string words, string baseName, LookKind kind, StudioContent content, bool replacesBase = false)
		{
			HashSet<string> others = OtherMods.LookNames(modRoot);
			string name = replacesBase ? baseName : LookFiles.NameFrom(words, kind, n => LookFiles.Has(modRoot, n) || others.Contains(n) || ParticleFiles.List(modRoot, ParticleFiles.ParticlesFolder).Any(f => string.Equals(f.name, n, StringComparison.OrdinalIgnoreCase)) || ParticleFiles.List(modRoot, ParticleFiles.VariantsFolder).Any(f => string.Equals(f.name, n, StringComparison.OrdinalIgnoreCase)));
			VariantDraft draft = new VariantDraft { Name = name, Base = baseName, Kind = kind == LookKind.Projectile ? "projectile" : "effect", Hue = 95 };
			string path = WriteNew(modRoot, name, ParticleFiles.PathOf(modRoot, ParticleFiles.VariantsFolder, name), () => ParticleFiles.Save(modRoot, draft).path, words);
			EffectsSession session = new EffectsSession(modRoot, draft, content);
			session.Touch(new[] { path });
			return session;
		}

		/// <summary>Changes a particle effect: on a copy, written at once (only when its text changed), Changed raised; when it can't be written the effect stays as it was and Refused says why.</summary>
		public void ChangeParticles(Action<ParticleDraft> change)
		{
			ParticleDraft copy = Particles.Clone();
			change(copy);
			if (Wrote(() => ParticleFiles.Save(ModRoot, copy), out (string path, bool written) saved))
			{
				Particles = copy;
				Touch(saved.written ? new[] { saved.path } : new string[0]);
			}
		}

		/// <summary>Changes a variant: on a copy, written at once (only when its text changed), Changed raised; when it can't be written the variant stays as it was and Refused says why.</summary>
		public void ChangeVariant(Action<VariantDraft> change)
		{
			VariantDraft copy = Variant.Clone();
			change(copy);
			if (Wrote(() => ParticleFiles.Save(ModRoot, copy), out (string path, bool written) saved))
			{
				Variant = copy;
				Touch(saved.written ? new[] { saved.path } : new string[0]);
			}
		}

		/// <summary>Gives the particle effect's layer picked a picture of the modder's own (copied into the mod's particles folder), or the game's soft dot (null): UseLayerPicture.</summary>
		public void UseTexture(string picture)
		{
			UseLayerPicture(picture);
		}

		/// <summary>Changes its settings: the change made on a copy, written into the mod at once (only when the file's text changed), the content read again, Changed raised; when it can't be written the look stays as it was and Refused says why.</summary>
		public void Change(Action<LookDraft> change)
		{
			LookDraft copy = Draft.Clone();
			change(copy);
			copy.DrawScale = ScaleOf(copy);
			if (Wrote(() => LookFiles.Save(ModRoot, copy), out (string path, bool written) saved))
			{
				Draft = copy;
				Touch(saved.written ? new[] { saved.path } : new string[0]);
			}
		}

		/// <summary>The look's own file the game reads: a sprite effect's fx.json or a projectile's projectile.json, a particle effect's particles/Name.json, a variant's variants/Name.json.</summary>
		public string FilePath => Form == LookForm.Particles ? ParticleFiles.PathOf(ModRoot, ParticleFiles.ParticlesFolder, Name) : Form == LookForm.Variant ? ParticleFiles.PathOf(ModRoot, ParticleFiles.VariantsFolder, Name) : LookFiles.SettingsPath(ModRoot, Draft.Kind, Draft.Name);

		/// <summary>Writes the look's file from JSON typed in its code box (indented as the game's files are), then reads the look back from it, so what Mod Studio has no setting for (curves, gradients, layers, modules, multipliers) can be changed and is kept (a "filter" raising its mod's gameApi: SharpPixels.NeedsApi); null when done (Changed raised), else why not in words, the file as it was: JSON that doesn't read or isn't an object, a file the computer won't let it write (LastRefused set), a file Mod Studio can't read back as the look.</summary>
		public string ReplaceFile(string json)
		{
			OrderedJson read;
			try
			{
				read = OrderedJson.Parse(json);
			}
			catch (JsonMistake mistake)
			{
				return CodeBox.Words(mistake);
			}
			if (!read.IsObject)
			{
				return StudioText.Get("effects.file.object");
			}
			string path = FilePath;
			string before = File.Exists(path) ? File.ReadAllText(path) : null;
			string written = CodeEdit.Spaced(read.ToString()) + "\n";
			if (before == written)
			{
				return null;
			}
			try
			{
				ModChange.Check(new[] { path }, null, ModRoot);
				File.WriteAllText(path, written);
			}
			catch (Exception problem) when (ModChange.IsFileProblem(problem))
			{
				LastRefused = problem;
				return ModChange.Said(problem, ModRoot);
			}
			if (!ReadBack())
			{
				try
				{
					if (before != null)
					{
						File.WriteAllText(path, before);
					}
				}
				catch (Exception problem) when (ModChange.IsFileProblem(problem))
				{
					Debug.LogWarning("STUDIO_EFFECTS " + Name + " couldn't be put back: " + problem.Message);
				}
				return StudioText.Get("effects.file.unreadable");
			}
			LastRefused = null;
			if (SharpPixels.In(written))
			{
				SharpPixels.NeedsApi(ModRoot);
			}
			if (BundleShaders.In(written))
			{
				BundleShaders.NeedsApi(ModRoot);
			}
			if (BlockShaders.In(written))
			{
				BlockShaders.NeedsApi(ModRoot);
			}
			Touch(new[] { path });
			return null;
		}

		/// <summary>Reads the look again from its file (after its JSON was written by hand); false, nothing changed, when it can't be read as this look.</summary>
		private bool ReadBack()
		{
			try
			{
				switch (Form)
				{
					case LookForm.Particles:
						ParticleDraft particles = ParticleFiles.LoadParticles(ModRoot, Name);
						if (particles == null)
						{
							return false;
						}
						Particles = particles;
						return true;
					case LookForm.Variant:
						VariantDraft variant = ParticleFiles.LoadVariant(ModRoot, Name);
						if (variant == null)
						{
							return false;
						}
						Variant = variant;
						return true;
					default:
						LookDraft draft = LookFiles.Load(ModRoot, Name, ScaleOf);
						if (draft == null)
						{
							return false;
						}
						Draft = draft;
						return true;
				}
			}
			catch (Exception problem) when (!(problem is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_EFFECTS " + Name + " can't be read back from its file: " + problem.Message);
				return false;
			}
		}

		/// <summary>Runs a write: true with what it gave when it went through (LastRefused cleared); false when the computer refused it or it stopped on the way (LastRefused set, Refused raised), nothing kept of it.</summary>
		private bool Wrote<T>(Func<T> write, out T result)
		{
			try
			{
				result = write();
				LastRefused = null;
				return true;
			}
			catch (Exception problem) when (ModChange.IsFileProblem(problem))
			{
				result = default(T);
				LastRefused = problem;
				Debug.LogWarning("STUDIO_EFFECTS " + Name + " not changed: " + problem.Message);
				Refused?.Invoke(problem);
				return false;
			}
		}

		/// <summary>Writes a new particle effect's or variant's file and the note of its name in words, whole or not at all: both checked first (ModChangeBlocked, nothing written), the file taken away again when the note fails; the file's full path.</summary>
		private static string WriteNew(string modRoot, string name, string file, Func<string> write, string words)
		{
			string note = LookFiles.NotePath(modRoot, name);
			bool noteThere = File.Exists(note);
			ModChange.Check(new[] { file, note }, null, modRoot);
			string path = write();
			try
			{
				LookFiles.WriteWords(modRoot, name, words);
			}
			catch (Exception problem) when (ModChange.IsFileProblem(problem))
			{
				TakeAwayNew(null, path);
				if (!noteThere)
				{
					TakeAwayNew(null, note);
				}
				throw;
			}
			return path;
		}

		/// <summary>Takes away what a new look made that failed on the way (its folder, a file), quietly.</summary>
		private static void TakeAwayNew(string folder, string file)
		{
			try
			{
				if (folder != null && Directory.Exists(folder))
				{
					Directory.Delete(folder, true);
				}
				if (file != null && File.Exists(file))
				{
					File.Delete(file);
				}
			}
			catch (Exception problem) when (ModChange.IsFileProblem(problem))
			{
				Debug.LogWarning("STUDIO_EFFECTS couldn't take away what a new look left: " + problem.Message);
			}
		}

		/// <summary>Uses other art for it (a file or folder, and the animation picked in it; null: the first), read at once and kept live; why it can't (in words), or null.</summary>
		public string UseArt(string source, string animation)
		{
			if (string.IsNullOrWhiteSpace(source))
			{
				return StudioText.Get("workbench.art.type_first");
			}
			string full = Path.GetFullPath(source.Trim());
			if (!File.Exists(full) && !Directory.Exists(full))
			{
				return StudioText.Get("workbench.art.not_found", ("path", full));
			}
			if (ArtSources.Find(full).Count == 0)
			{
				return StudioText.Get("workbench.art.no_art", ("path", full));
			}
			LookSource picked = new LookSource { Path = full, Animation = animation, Detail = art?.Detail };
			ArtImportReport report;
			string path;
			try
			{
				ModChange.Check(LookFiles.FramesOf(ModRoot, Draft.Name).Concat(new[] { Path.Combine(LookFiles.FolderOf(ModRoot, Draft.Name), LookArt.FrameFile(0)), LookFiles.SettingsPath(ModRoot, Draft.Kind, Draft.Name), LookFiles.NotePath(ModRoot, Draft.Name) }), null, ModRoot);
				LookFiles.WriteSource(ModRoot, Draft.Name, picked);
				Watch(picked, false);
				report = art.Import();
				ArtReport = report;
				path = LookFiles.Save(ModRoot, Draft).path;
			}
			catch (Exception problem) when (ModChange.IsFileProblem(problem))
			{
				LastRefused = problem;
				return ModChange.Said(problem, ModRoot);
			}
			ArtProblem = null;
			Touch(report.Written.Concat(report.Removed).Concat(new[] { path }));
			return report.Wrote ? null : report.Notes.All.Count > 0 ? ArtWords.Text(report.Notes.All[0]) : StudioText.Get("workbench.art.no_art", ("path", full));
		}

		/// <summary>The animations its art holds now (by the artist's names for them), for picking one.</summary>
		public List<ArtAnimationInfo> ArtAnimations()
		{
			return art == null ? new List<ArtAnimationInfo>() : LookArt.AnimationsIn(art.Source);
		}

		/// <summary>Its frames' size as written (width, height), or 0, 0 without frames.</summary>
		public (int width, int height) FrameSize()
		{
			if (Draft == null)
			{
				return (0, 0);
			}
			List<string> frames = LookFiles.FramesOf(ModRoot, Draft.Name);
			if (frames.Count == 0)
			{
				return (0, 0);
			}
			try
			{
				ArtImage first = ArtPng.Decode(File.ReadAllBytes(frames[0]));
				return (first.Width, first.Height);
			}
			catch (Exception exception) when (exception is IOException || exception is ArtReadException)
			{
				return (0, 0);
			}
		}

		/// <summary>How many frames it plays (0 for a particle effect or variant).</summary>
		public int FrameCount => Draft == null ? 0 : LookFiles.FramesOf(ModRoot, Draft.Name).Count;

		/// <summary>How long its frames take once at its frame rate, in seconds (the game's 0.6 for one picture).</summary>
		public double FramesSeconds
		{
			get
			{
				int frames = FrameCount;
				return frames > 1 && Draft != null ? (double)frames / Math.Max(1, Draft.Fps) : 0.6;
			}
		}

		private void Watch(LookSource source, bool import = true)
		{
			art = new LookArt(source.Path, ModRoot, Draft.Name, Draft.Kind, source.Animation) { Detail = source.Detail };
			watcher = new ArtWatcher(art);
			watcher.Updated += update =>
			{
				ArtUpdate = update;
				if (update.Report != null)
				{
					ArtReport = update.Report;
				}
				if (update.Report != null && update.Report.Changed)
				{
					string path;
					try
					{
						path = LookFiles.Save(ModRoot, Draft).path;
					}
					catch (Exception problem) when (ModChange.IsFileProblem(problem))
					{
						ArtProblem = ModChange.Said(problem, ModRoot);
						Changed?.Invoke();
						return;
					}
					ArtProblem = null;
					Touch(update.Report.Written.Concat(update.Report.Removed).Concat(new[] { path }));
					return;
				}
				Changed?.Invoke();
			};
			if (import && Stale(source))
			{
				watcher.Begin();
			}
			else
			{
				watcher.Resume();
			}
		}

		/// <summary>Whether a look's art was saved after its frames were written (changed while Mod Studio was closed), so it is read again.</summary>
		private bool Stale(LookSource source)
		{
			List<string> frames = LookFiles.FramesOf(ModRoot, Draft.Name);
			if (frames.Count == 0)
			{
				return true;
			}
			DateTime written = frames.Select(File.GetLastWriteTimeUtc).Min();
			return ArtSources.Files(source.Path).Any(f => File.GetLastWriteTimeUtc(f) > written);
		}

		/// <summary>Looks at its art for saves (from the screen's update loop).</summary>
		public void Poll()
		{
			try
			{
				watcher?.Poll();
				foreach ((LookArt _, ArtWatcher stageWatcher) in stageArt.Values.ToList())
				{
					stageWatcher.Poll();
				}
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_EFFECTS art import failed: " + exception);
				Exception file = exception is AggregateException all ? all.InnerExceptions.FirstOrDefault(ModChange.IsFileProblem) : ModChange.IsFileProblem(exception) ? exception : exception.InnerException != null && ModChange.IsFileProblem(exception.InnerException) ? exception.InnerException : null;
				if (file != null)
				{
					ArtProblem = ModChange.Said(file, ModRoot);
					Changed?.Invoke();
				}
			}
		}

		/// <summary>Waits for an import running on its watcher (tests, captures).</summary>
		public void WaitForArt()
		{
			watcher?.Wait();
			foreach ((LookArt _, ArtWatcher stageWatcher) in stageArt.Values.ToList())
			{
				stageWatcher.Wait();
			}
		}

		/// <summary>Files changed: the content read again for them, a running game told, Changed raised.</summary>
		private void Touch(IEnumerable<string> files)
		{
			List<string> changed = files.Where(f => !string.IsNullOrEmpty(f)).Select(Path.GetFullPath).Distinct().ToList();
			Written.Clear();
			Written.AddRange(changed);
			if (changed.Count > 0)
			{
				try
				{
					Content?.Reload(changed);
					GameLooks.Forget(Content);
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_EFFECTS the content couldn't be read again: " + exception.Message);
				}
				LiveSources.Touch(ModRoot, changed);
			}
			Changed?.Invoke();
		}
	}
}
