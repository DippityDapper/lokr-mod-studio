using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Art;
using Lokr.Studio.Art.Repaint;
using Lokr.Studio.Characters;
using Lokr.Studio.Checks;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What a change to the character touched, so the workbench updates only what shows it.</summary>
	public enum WorkbenchChange
	{
		Name,
		Kind,
		Level,
		Stats,
		Body,
		Art,
		Abilities,
		Opponent,
		Saved,
		Fields
	}

	/// <summary>What the workbench does for a problem's fix: done here, or a picker or field it opens.</summary>
	public enum WorkbenchFix
	{
		None,
		Done,
		PickBody,
		PickBasicAttack,
		PickAbility,
		Name,
		Ai,
		ChangeAbility,
		UnitFile,
		Timing,
		PlaysAs,
		DrawArt,
		AddPoint,
		AddMoment,
		EditAbility
	}

	/// <summary>One character open on the workbench, kept while the program runs so unsaved changes survive switching screens: its draft (CharacterDraft, read and saved by CharacterFiles), the level shown, the game unit it is tried against, the content the stage and the rules read (StudioContent of the mods folder, the draft as an unsaved preview unit over it: WorkbenchPreview), its own art kept live (ArtImporter, ArtWatcher), whether it changed since saved, and its problems (CharacterChecks). While kept, its unsaved files go live in a running game (a LiveSources source: each change, its art rewritten on disk, its saves). No interface: the page shows it.</summary>
	public sealed partial class WorkbenchSession : ILiveSource, ILiveUnits
	{
		/// <summary>The game's melee hero at level 1, the stats' marker and an enemy's default opponent.</summary>
		public const string Gerald = "RLHumanGeraldLightSeekerLvl1";

		/// <summary>The game's common orc, a hero's default opponent.</summary>
		public const string Orc = "OrcWarrior";

		/// <summary>Where the character stands on the stage.</summary>
		public static readonly BoardHex CharacterHex = new BoardHex(5, 4);

		/// <summary>Where the opponent starts, next to the character.</summary>
		public static readonly BoardHex OpponentStart = new BoardHex(6, 4);

		/// <summary>Where the size guide stands, behind the character.</summary>
		public static readonly BoardHex GuideHex = new BoardHex(3, 4);

		/// <summary>Where a hero on the character's side stands for an ability that helps (next to it).</summary>
		public static readonly BoardHex AllyHex = new BoardHex(4, 4);

		private static readonly List<WorkbenchSession> Open = new List<WorkbenchSession>();

		private static readonly Dictionary<string, StudioContent> Contents = new Dictionary<string, StudioContent>(StringComparer.Ordinal);

		private int revision;

		private int savedRevision;

		private bool previewStale = true;

		private bool bodyStale = true;

		private int problemsRevision = -1;

		private List<CharacterProblem> problems = new List<CharacterProblem>();

		private bool opponentChosen;

		private int tries;

		private ArtWatcher watcher;

		private Func<string, string> behaviorOf;

		private WorkbenchSession(CharacterDraft draft, ICharacterSource source)
		{
			Draft = draft;
			Source = source;
			ModRoot = draft.ModRoot;
			ModsRoot = Path.GetDirectoryName(draft.ModRoot.TrimEnd(Path.DirectorySeparatorChar));
			behaviorOf = CharacterFiles.BehaviorLookup(ModRoot, source);
			HeroPortraits.NotFitted += PosesNotFitted;
			Hold();
			OpenStage();
		}

		/// <summary>Says why its own art's fight portrait poses weren't fitted to its new frames (HeroPortraits.NotFitted, for its body's folder) where its art's problems are said (ArtProblem: the workbench's status line, the hero page's).</summary>
		private void PosesNotFitted(string folder, string why)
		{
			string body = string.IsNullOrEmpty(Draft.Body.Folder) || Draft.Body.Kind == BodyKind.Game || Draft.Body.Kind == BodyKind.Repaint ? null : Path.Combine(ModRoot, Draft.Body.Folder.Replace('/', Path.DirectorySeparatorChar));
			if (body == null || !SamePath(body, folder))
			{
				return;
			}
			ArtProblem = why;
			ArtProblemShort = StudioText.Get("workbench.art.poses_not_fitted_short");
			posesNotFitted = true;
			Changed?.Invoke(WorkbenchChange.Art);
		}

		/// <summary>Whether ArtProblem says its fight portrait poses weren't fitted (a save, which poses them again, lets it go).</summary>
		private bool posesNotFitted;

		/// <summary>The character.</summary>
		public CharacterDraft Draft { get; }

		/// <summary>The game's units, abilities and text the character is read and checked against.</summary>
		public ICharacterSource Source { get; }

		/// <summary>The mod folder (full path).</summary>
		public string ModRoot { get; }

		/// <summary>The mods folder the mod is in.</summary>
		public string ModsRoot { get; }

		/// <summary>The level shown (0 for the first).</summary>
		public int Level { get; private set; }

		/// <summary>The game unit the character is tried against: the stage's first enemy (the default one for its kind when the stage has none).</summary>
		public string Opponent => Setup.Enemies.FirstOrDefault()?.unit ?? DefaultOpponent(Draft.Kind);

		/// <summary>Where the opponent stands: the stage's first enemy's hex (OpponentStart when the stage has none); setting it moves that enemy (when the hex is free).</summary>
		public BoardHex OpponentHex
		{
			get => Setup.Enemies.FirstOrDefault()?.hex ?? OpponentStart;
			set
			{
				SetupUnit first = Setup.Enemies.FirstOrDefault();
				if (first != null && Setup.Move(first, value) == null)
				{
					SaveStage();
				}
			}
		}

		/// <summary>Whether the size guide (a game unit standing behind the character) shows.</summary>
		public bool SizeGuide { get; set; }

		/// <summary>The ability whose card is picked, or null; picking another forgets the hex aimed at (AimedHex).</summary>
		public string Picked
		{
			get => picked;
			set
			{
				if (picked != value)
				{
					AimedHex = null;
				}
				picked = value;
			}
		}

		private string picked;

		/// <summary>The last "what happened" line, kept while the page is laid out again.</summary>
		public string Happened { get; set; }

		/// <summary>The import of the character's own art last done, or null.</summary>
		public ArtImportReport ArtReport { get; private set; }

		/// <summary>The last update of its own art (when it was saved and how long it took to show), or null.</summary>
		public ArtUpdate ArtUpdate { get; private set; }

		/// <summary>Whether it changed since it was last saved (a new one always has).</summary>
		public bool Unsaved => !Draft.Saved || revision != savedRevision;

		/// <summary>Raised after each change, with what it touched.</summary>
		public event Action<WorkbenchChange> Changed;

		/// <summary>The content the stage and the rules read: the mods folder's, with the character as its preview unit (EnsurePreview).</summary>
		public StudioContent Content => Contents.TryGetValue(ModsRoot, out StudioContent content) ? content : null;

		/// <summary>The unit the stage draws for the character (its first level's preview).</summary>
		public string StageUnit => WorkbenchPreview.UnitId(0);

		/// <summary>The unit that casts for the level shown.</summary>
		public string CastUnit => WorkbenchPreview.UnitId(Math.Min(Level, Draft.Levels.Count - 1));

		/// <summary>The character's own art watched for saves, or null for a game body.</summary>
		public ArtWatcher Watcher => watcher;

		/// <summary>The characters open in a mod with changes not saved.</summary>
		public static IEnumerable<WorkbenchSession> Kept(string modRoot)
		{
			string full = Path.GetFullPath(modRoot);
			return Open.Where(s => s.ModRoot == full && s.Unsaved).ToList();
		}

		/// <summary>The characters open on the workbench this session in a mod, saved or not.</summary>
		public static IEnumerable<WorkbenchSession> OpenIn(string modRoot)
		{
			string full = Path.GetFullPath(modRoot);
			return Open.Where(s => s.ModRoot == full).ToList();
		}

		/// <summary>The character open on the workbench this session that a unit or hero id is (one of its levels, its unique id) in a mod, or null.</summary>
		public static WorkbenchSession Having(string modRoot, string id)
		{
			string full = Path.GetFullPath(modRoot);
			return Open.FirstOrDefault(s => s.ModRoot == full && s.Is(id));
		}

		/// <summary>A mod's character open on the workbench this session (saved or not), or null.</summary>
		public static WorkbenchSession Opened(string modRoot, string characterId)
		{
			string full = Path.GetFullPath(modRoot);
			return Open.FirstOrDefault(s => s.ModRoot == full && s.Draft.Id == characterId);
		}

		/// <summary>A mod's character on the workbench: the one kept open (with its unsaved changes), else read from the mod's files; null when the mod has no such character.</summary>
		public static WorkbenchSession Of(string modRoot, string characterId, ICharacterSource source)
		{
			string full = Path.GetFullPath(modRoot);
			WorkbenchSession kept = Open.FirstOrDefault(s => s.ModRoot == full && s.Draft.Id == characterId);
			if (kept != null)
			{
				return kept;
			}
			CharacterDraft draft = CharacterFiles.Load(full, characterId, source);
			if (draft == null)
			{
				return null;
			}
			WorkbenchSession made = new WorkbenchSession(draft, source);
			made.ReadArtSource();
			Open.Add(made);
			LiveSources.Add(made);
			return made;
		}

		/// <summary>A new character in a mod, not saved yet, playable at once: a hero like Gerald (his stats, body and basic attack) or an enemy like an orc warrior.</summary>
		public static WorkbenchSession New(string modRoot, string englishName, CharacterKind kind, ICharacterSource source)
		{
			string like = kind == CharacterKind.Hero ? Gerald : Orc;
			CharacterDraft draft = CharacterFiles.New(Path.GetFullPath(modRoot), englishName, kind, source, like);
			CharacterUnit unit = source?.Unit(like);
			if (unit != null)
			{
				CharacterChain chain = new CharacterChain(null, source);
				draft.Body = CharacterBody.OfGame(chain.FieldText(like, "Model"), chain.FieldText(like, "MetaExo"));
				draft.BasicAttack = chain.FieldText(like, "defaultSkill");
			}
			WorkbenchSession made = new WorkbenchSession(draft, source);
			Open.Add(made);
			LiveSources.Add(made);
			StudioEvents.Raise("character.created", ("kind", kind));
			return made;
		}

		/// <summary>Stops keeping it (its changes are dropped, in a running game too) and stops watching its art.</summary>
		public void Forget()
		{
			StopGameChecks();
			Open.Remove(this);
			ForgetHistory();
			watcher = null;
			HeroPortraits.NotFitted -= PosesNotFitted;
			LiveSources.Remove(this);
		}

		/// <summary>Its unsaved files as saving would write them now (CharacterFiles.Render), for a running game; null when nothing is unsaved.</summary>
		public LiveFiles Render()
		{
			if (!Unsaved)
			{
				return null;
			}
			CharacterFilesOut would = CharacterFiles.Render(Draft, Source);
			return LiveFiles.Of(ModRoot, would.Written, would.Removed);
		}

		/// <summary>Whether it is one of these unit or hero ids (its levels', its unique id).</summary>
		public bool Is(string id)
		{
			return id != null && (id == Draft.Id || id == Draft.UniqueId || Draft.LevelIds.Contains(id));
		}

		/// <summary>What a refresh of the game's roster did to it, by what saving would do to its roster entry: added (a hero on the roster with no entry on disk yet), taken off (an entry on disk it no longer wants), else updated.</summary>
		public LiveRosterNews RosterNews()
		{
			bool wanted = Draft.Kind == CharacterKind.Hero && Draft.Roster.OnRoster;
			bool onDisk = Draft.RosterOnDisk;
			return wanted && !onDisk ? LiveRosterNews.Added : !wanted && onDisk ? LiveRosterNews.Removed : LiveRosterNews.Updated;
		}

		/// <summary>Tells the mods folder's content kept for the screens that files of a mod were written (a map, an adventure or an atlas saved, an Example made), so what the screens read next has them (a map saved after the content was read was unknown to the adventure screen's checks and runs); nothing when none is kept.</summary>
		public static void FilesWritten(string modRoot, IEnumerable<string> files)
		{
			if (string.IsNullOrEmpty(modRoot) || files == null)
			{
				return;
			}
			string modsRoot = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			foreach (KeyValuePair<string, StudioContent> kept in Contents.Where(c => !string.IsNullOrEmpty(c.Key) && Path.GetFullPath(c.Key).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) == modsRoot).ToList())
			{
				kept.Value.Reload(files.ToList());
			}
		}

		/// <summary>A mods folder's content as the workbench reads it, for drawing its units elsewhere (the mod page's pictures): the one the workbench keeps, read again when it lacks one of these units (saved since), else read now and kept for the workbench; null when it can't be read.</summary>
		public static StudioContent ContentOf(string modsRoot, IEnumerable<string> units)
		{
			try
			{
				if (!Contents.TryGetValue(modsRoot, out StudioContent content))
				{
					content = StudioContent.Load(modsRoot);
					Contents[modsRoot] = content;
				}
				else if (units != null && units.Any(u => content.Catalogue.Unit(u) == null))
				{
					content.ReloadAll(null);
				}
				return content;
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_WORKBENCH the mods folder's content couldn't be read: " + exception);
				return null;
			}
		}

		/// <summary>The mods folder's content made ready for the stage and the rules (read once, read again when coming back to it so files changed outside the program show), with this character's preview.</summary>
		public StudioContent Ready()
		{
			if (!Contents.TryGetValue(ModsRoot, out StudioContent content))
			{
				content = StudioContent.Load(ModsRoot, Edits());
				Contents[ModsRoot] = content;
			}
			else
			{
				content.ReloadAll(Edits());
			}
			previewStale = false;
			return content;
		}

		/// <summary>Reads the character's preview again when it changed since (a units reload of a few milliseconds); returns whether its body changed, so the stage draws it again.</summary>
		public bool EnsurePreview()
		{
			StudioContent content = Content;
			if (content == null)
			{
				Ready();
				bool first = bodyStale;
				bodyStale = false;
				return first;
			}
			if (previewStale)
			{
				content.Reload(new[] { WorkbenchPreview.FilePath(ModRoot) }, Edits());
				previewStale = false;
			}
			bool body = bodyStale;
			bodyStale = false;
			return body;
		}

		/// <summary>The unsaved files the content reads: the preview unit file.</summary>
		public Dictionary<string, string> Edits()
		{
			List<string> parents = WorkbenchPreview.Parents(Draft, id => Draft.Saved && File.Exists(UnitFileOf(id)), Source);
			Dictionary<string, string> edits = new Dictionary<string, string> { [WorkbenchPreview.FilePath(ModRoot)] = WorkbenchPreview.Text(Draft, parents, behaviorOf, Source) };
			LookEdits(edits);
			return edits;
		}

		/// <summary>The file a saved level's unit is in, or a path that isn't there.</summary>
		private string UnitFileOf(string unitId)
		{
			CharacterUnitFile file = CharacterUnits.InMod(ModRoot).FirstOrDefault(f => f.Units.Any(u => u.Id == unitId));
			return file?.Path ?? (Draft.LevelIds.Contains(unitId) ? GameUnitPatches.FileOf(Draft) : null) ?? Path.Combine(ModRoot, "-");
		}

		/// <summary>Notes a change: unsaved from now, the preview read again when next needed, problems checked again, and Changed raised.</summary>
		public void Touch(WorkbenchChange change)
		{
			revision = NextRevision();
			Remember();
			Refresh(change);
		}

		/// <summary>Notes a change another page wrote into the mod's files at once (the timing and points page's events, points and art choices): read again as Refresh does, without making it unsaved or an undo step, since saving has nothing more to write for it.</summary>
		public void Written(WorkbenchChange change)
		{
			Hold();
			Refresh(change);
		}

		/// <summary>Notes a change already written into the mod (its own art read again, its size): the preview, body and problems read again and Changed raised, without making it unsaved, since saving has nothing more to write for it.</summary>
		private void Refresh(WorkbenchChange change)
		{
			previewStale = true;
			RecheckGame();
			if (change == WorkbenchChange.Body || change == WorkbenchChange.Art || change == WorkbenchChange.Kind)
			{
				bodyStale = true;
				BodyPlays = null;
				BodyFacts = null;
			}
			if (change == WorkbenchChange.Abilities || change == WorkbenchChange.Kind)
			{
				behaviorOf = CharacterFiles.BehaviorLookup(ModRoot, Source);
			}
			Changed?.Invoke(change);
			LiveSources.Change(this);
		}

		/// <summary>Shows another level (0 to 2); a level an enemy doesn't have yet is added.</summary>
		public void ShowLevel(int level)
		{
			level = Math.Max(0, Math.Min(CharacterIds.MaxLevels - 1, level));
			if (level >= Draft.Levels.Count)
			{
				Draft.SetLevelCount(level + 1);
				Level = level;
				Touch(WorkbenchChange.Stats);
				return;
			}
			Level = level;
			Changed?.Invoke(WorkbenchChange.Level);
		}

		/// <summary>The level shown.</summary>
		public CharacterLevel Shown => Draft.Levels[Math.Min(Level, Draft.Levels.Count - 1)];

		/// <summary>Renames it (its id follows its name until it is saved).</summary>
		public void Rename(string englishName)
		{
			if ((Draft.Name.InEnglish ?? "") == (englishName ?? ""))
			{
				return;
			}
			Draft.Rename(englishName, CharacterFiles.Taken(ModRoot, Source));
			Touch(WorkbenchChange.Name);
		}

		/// <summary>Makes it a hero (three levels, the game's Hero as its base, the tags of its place on the roster: CharacterRoles) or an enemy (the game's Base, those tags of its own taken off), its opponent following unless one was picked.</summary>
		public void SetKind(CharacterKind kind)
		{
			if (Draft.Kind == kind)
			{
				return;
			}
			Draft.Kind = kind;
			if (kind == CharacterKind.Hero)
			{
				Draft.SetLevelCount(CharacterIds.MaxLevels);
				if (Draft.Base == null || Draft.Base == "Base")
				{
					Draft.Base = "Hero";
				}
				CharacterRoles.Give(Draft, Source);
			}
			else
			{
				if (Draft.Base == "Hero")
				{
					Draft.Base = "Base";
				}
				CharacterRoles.TakeOff(Draft, Source);
			}
			if (!opponentChosen)
			{
				SetupUnit first = Setup.Enemies.FirstOrDefault();
				if (first != null && first.unit == DefaultOpponent(kind == CharacterKind.Enemy ? CharacterKind.Hero : CharacterKind.Enemy))
				{
					Setup.Replace(first, DefaultOpponent(kind));
					SaveStage();
				}
			}
			Touch(WorkbenchChange.Kind);
		}

		/// <summary>Tries it against another game unit from now on.</summary>
		public void UseOpponent(string unitId)
		{
			if (string.IsNullOrEmpty(unitId))
			{
				return;
			}
			SetupUnit first = Setup.Enemies.FirstOrDefault();
			if (first != null)
			{
				Setup.Replace(first, unitId);
			}
			else
			{
				Setup.Add(unitId, false, out string _, Setup.Caster.hex.column + 1 < RulesBoard.Width ? new BoardHex(Setup.Caster.hex.column + 1, Setup.Caster.hex.row) : (BoardHex?)null);
			}
			opponentChosen = true;
			SaveStage();
			Changed?.Invoke(WorkbenchChange.Opponent);
		}

		/// <summary>A stat's value at the level shown, 0 when nothing states it.</summary>
		public double Stat(string stat)
		{
			return Shown.Get(stat) ?? 0;
		}

		/// <summary>How much one step of a stat changes it: a tenth for a multiplier, a twentieth for a chance (evasion, block chance, hit chances), else one.</summary>
		public static double StepOf(string stat)
		{
			if (stat == null)
			{
				return 1;
			}
			return stat.EndsWith("Multiplier", StringComparison.Ordinal) ? 0.1 : stat == "evasion" || stat.IndexOf("chance", StringComparison.OrdinalIgnoreCase) >= 0 ? 0.05 : 1;
		}

		/// <summary>Changes a stat at the level shown by steps (below 0 too, but for a stat with a floor: CharacterStats.Floor).</summary>
		public void Step(string stat, int steps)
		{
			double? floor = CharacterStats.Floor(stat);
			double stepped = Math.Round((Stat(stat) + steps * StepOf(stat)) * 100) / 100;
			double value = floor.HasValue ? Math.Max(floor.Value, stepped) : stepped;
			if (Math.Abs(value - Stat(stat)) < 1e-9)
			{
				return;
			}
			Shown.Set(stat, value);
			Touch(WorkbenchChange.Stats);
			StudioEvents.Raise("stat.changed", ("stat", stat));
		}

		/// <summary>Whether its basic attack reaches further than next to it (a ranged attack, by its behaviour).</summary>
		public bool Ranged => CharacterMoves.Ranged(Draft.BasicAttack, behaviorOf);

		/// <summary>Whether an ability is always on (a trait, PASSIVE): never cast, so it can't be tried on the stage, nor be a basic attack or a level's choice.</summary>
		public bool AlwaysOn(string abilityId)
		{
			return !string.IsNullOrEmpty(abilityId) && CharacterMoves.Passive(behaviorOf(abilityId));
		}

		/// <summary>An ability's behaviour flags (the mod's, else the game's), or null.</summary>
		public string BehaviorOf(string abilityId)
		{
			return behaviorOf(abilityId);
		}

		/// <summary>Draws it with a game unit's body (its Model and rig): its own art is no longer watched.</summary>
		public void UseGameBody(string model, string metaExo)
		{
			KeepBody();
			watcher = null;
			ArtReport = null;
			ArtUpdate = null;
			Draft.Body = CharacterBody.OfGame(model, metaExo);
			Touch(WorkbenchChange.Body);
			StudioEvents.Raise("body.chosen", ("from", "game"));
		}

		/// <summary>The game unit view own art is drawn in (Model): the body's view when it plays its main animations (WorkbenchAnimations.MainOrder) by names a flipbook of own art has (PlaysOwnArt: Asra's AttackH too, which a flipbook plays as its Attack), else the view a new character of its kind gets, Gerald's or an orc warrior's (a view playing a main animation by a name no flipbook has would make own art stand for it, in Mod Studio and in the game).</summary>
		public static string OwnArtView(string model, CharacterKind kind, ICharacterSource source)
		{
			if (!string.IsNullOrEmpty(model) && PlaysOwnArt(model))
			{
				return model;
			}
			string like = kind == CharacterKind.Hero ? Gerald : Orc;
			return source?.Unit(like) == null ? model : new CharacterChain(null, source).FieldText(like, "Model") ?? model;
		}

		/// <summary>Whether a game unit view (a Model) plays each of its main animations, at every angle, by a name a flipbook of own art has (ModFlipbooks.AllPlayed: those it draws and those it stands in for, as Asra's AttackH and Bruxa's VoodooBlast for Attack; its exported animation timelines read); a view without timelines counts as playing them.</summary>
		public static bool PlaysOwnArt(string model)
		{
			Ironhide.Legends.Model.Game.Simulation.UnitAnimationTimelines timelines = string.IsNullOrEmpty(model) ? null : Ironhide.Legends.Model.Game.Simulation.UnitAnimationTimelines.Load(model);
			if (timelines == null)
			{
				return true;
			}
			HashSet<string> flipbook = new HashSet<string>(Ironhide.Legends.Model.Content.ModFlipbooks.AllPlayed, StringComparer.Ordinal);
			return timelines.controllers.Where(c => c.controllerType == Ironhide.Legends.Model.Game.Simulation.AnimationControllerTimeline.ExoType && WorkbenchAnimations.MainOrder.Contains(c.name)).All(c => flipbook.Contains(c.sequenceName) && c.angledSequences.All(a => flipbook.Contains(a.sequenceName)));
		}

		/// <summary>Draws it with its own art: a .kra, Aseprite or Photoshop file, a folder of them or of PNG frames, made into the mod's flipbook (assets/units/&lt;its id&gt;Body) and made again each time the art is saved; drawn in its current body's view when that view plays own art's animations, else in the view a new character of its kind gets (OwnArtView); art other than the art it had is sized to a game hero once read (its frames may be of another size). Returns why it can't (a problem in words), or null.</summary>
		public string UseArt(string source)
		{
			if (string.IsNullOrWhiteSpace(source))
			{
				return StudioText.Get("workbench.art.type_first");
			}
			string full;
			try
			{
				full = Path.GetFullPath(source.Trim());
			}
			catch (Exception exception)
			{
				return exception.Message;
			}
			if (!File.Exists(full) && !Directory.Exists(full))
			{
				return StudioText.Get("workbench.art.not_found", ("path", full));
			}
			if (ArtSources.Find(full).Count == 0)
			{
				return StudioText.Get("workbench.art.no_art", ("path", full));
			}
			string frames = Path.Combine(ModRoot, "assets", "units", Draft.Id + "Body");
			List<string> blocked = ModChange.Blocked((Directory.Exists(frames) ? Directory.GetFiles(frames, "*", SearchOption.AllDirectories) : new string[0]).Concat(new[] { Path.Combine(frames, FlipbookWriter.SettingsFile) }), null);
			if (blocked.Count > 0)
			{
				return ModChange.Said(new ModChangeBlocked(blocked, ModRoot), ModRoot);
			}
			string before = ArtSource;
			KeepBody();
			string model = OwnArtView(Draft.Body.Model, Draft.Kind, Source);
			string name = Draft.Id + "Body";
			string inMod = CharacterFiles.Relative(ModRoot, full);
			bool program = ArtSources.Files(full).Any(ArtSources.IsProgramFile);
			Draft.Body = program ? CharacterBody.OfKrita(name, model, new[] { inMod ?? full }) : CharacterBody.OfFlipbook(name, model, inMod ?? full);
			NoteSizeWanted();
			if (!string.IsNullOrEmpty(before) && !SamePath(before, full))
			{
				SizeWanted = true;
				ArtReport = null;
				ArtUpdate = null;
			}
			CleanEdgesForNewArt(name);
			Watch(full, name);
			Touch(WorkbenchChange.Body);
			StudioEvents.Raise("body.chosen", ("from", "art"));
			return null;
		}

		/// <summary>Whether two paths name the same file or folder (their full forms, without a trailing separator).</summary>
		private static bool SamePath(string a, string b)
		{
			try
			{
				return string.Equals(Path.GetFullPath(a).TrimEnd('/', '\\'), Path.GetFullPath(b).TrimEnd('/', '\\'), StringComparison.Ordinal);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException)
			{
				return false;
			}
		}

		/// <summary>The folder in a mod the paint files of repainted game bodies are made in (the game never reads source/).</summary>
		public const string RepaintFolder = "source/repaint";

		/// <summary>Draws it with a game unit's body repainted part by part: the paint file (Aseprite or Krita) of that unit's rig is made in the mod's source folder from the player's own game (RepaintSheet; one already made for this rig is kept, the modder's painting in it), read back into the mod's repaint (assets/units/&lt;its id&gt;Body/, RepaintImporter) and read again each time it is saved; drawn in that unit's view. Returns why it can't (a problem in words), or null.</summary>
		public string UseRepaint(string model, string metaExo, RepaintFormat format)
		{
			string rig = RepaintSheet.RigOf(model, metaExo);
			if (rig == null)
			{
				return StudioText.Get("workbench.repaint.no_rig", ("unit", model ?? metaExo ?? ""));
			}
			string name = Draft.Id + "Body";
			string folder = Path.Combine(ModRoot, RepaintFolder.Replace('/', Path.DirectorySeparatorChar));
			string file = Path.Combine(folder, name + RepaintSheet.Extension(format));
			for (int n = 2; File.Exists(file) && !Same(file, rig, name); n++)
			{
				file = Path.Combine(folder, name + "-" + n + RepaintSheet.Extension(format));
			}
			try
			{
				string bodyFolder = Path.Combine(ModRoot, "assets", "units", name);
				ModChange.Check(new[] { File.Exists(file) ? null : file, File.Exists(file) ? null : RepaintLayout.PathFor(file), Path.Combine(bodyFolder, "frame.png") }.Where(path => path != null), null, ModRoot);
				if (!File.Exists(file))
				{
					RepaintSheet.Make(rig, model, name, file);
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return ModChange.Said(exception, ModRoot);
			}
			catch (ArgumentException exception)
			{
				return exception.Message;
			}
			KeepBody();
			Draft.Body = CharacterBody.OfRepaint(name, model, rig, CharacterFiles.Relative(ModRoot, file) ?? file);
			Watch(new RepaintImporter(file, ModRoot, name));
			Touch(WorkbenchChange.Body);
			StudioEvents.Raise("body.chosen", ("from", "repaint"));
			return null;
		}

		/// <summary>Whether a paint file there is one made for this rig and mod rig (its layout says so), so it is kept.</summary>
		private static bool Same(string file, string rig, string unit)
		{
			try
			{
				RepaintLayout layout = RepaintLayout.Load(file);
				return layout.Rig == rig && layout.Unit == unit;
			}
			catch (Exception)
			{
				return false;
			}
		}

		/// <summary>The source its own art is read from (a full path), or null for a game body.</summary>
		public string ArtSource => watcher?.Importer.Source;

		/// <summary>Whether its body is a game body repainted (its art read part by part).</summary>
		public bool Repainting => Draft.Body.Kind == BodyKind.Repaint;

		/// <summary>For a character read from its mod with its art noted (Krita, Aseprite or Photoshop files, a folder of PNG frames, a repaint's paint file), watches it again.</summary>
		private void ReadArtSource()
		{
			if (Draft.Body.Kind != BodyKind.Krita && Draft.Body.Kind != BodyKind.Flipbook && Draft.Body.Kind != BodyKind.Repaint || Draft.Body.Sources.Count == 0 || string.IsNullOrEmpty(Draft.Body.MetaExo))
			{
				return;
			}
			string first = Draft.Body.Sources[0];
			string full = Path.IsPathRooted(first) ? first : Path.Combine(ModRoot, first.Replace('/', Path.DirectorySeparatorChar));
			if (Draft.Body.Kind == BodyKind.Repaint && File.Exists(full))
			{
				Watch(new RepaintImporter(full, ModRoot, Draft.Body.MetaExo));
			}
			else if (Draft.Body.Kind != BodyKind.Repaint && (File.Exists(full) || Directory.Exists(full)))
			{
				Watch(full, Draft.Body.MetaExo);
			}
			Hold();
		}

		private void Watch(string source, string unit)
		{
			Watch(new ArtImporter(source, ModRoot, unit));
		}

		private void Watch(IArtImporter importer)
		{
			watcher = new ArtWatcher(importer);
			watcher.Updated += update =>
			{
				ArtUpdate = update;
				ArtProblem = null;
				ArtProblemShort = null;
				posesNotFitted = false;
				StudioEvents.ArtRead(importer.Source, update);
				if (update.Report != null)
				{
					ArtReport = update.Report;
				}
				Draft.Body.Animations = Draft.Body.Kind == BodyKind.Repaint ? null : CharacterFiles.FlipbookAnimations(ModRoot, Draft.Body.Folder);
				if (update.Report != null && update.Report.Changed)
				{
					LiveSources.Touch(ModRoot, update.Report.Written.Concat(update.Report.Removed).Select(f => Path.IsPathRooted(f) ? f : Path.Combine(ModRoot, f.Replace('/', Path.DirectorySeparatorChar))));
				}
				else if (Draft.Body.Kind != BodyKind.Repaint && !string.IsNullOrEmpty(Draft.Body.Folder))
				{
					HeroPortraits.Fit(ModRoot, new[] { Path.Combine(ModRoot, Draft.Body.Folder.Replace('/', Path.DirectorySeparatorChar), "Stand", "0.png") });
				}
				if (update.Report == null || update.Report.Changed || update.Files.Count == 0)
				{
					Refresh(WorkbenchChange.Art);
				}
				else
				{
					Changed?.Invoke(WorkbenchChange.Art);
				}
			};
			watcher.Begin();
		}

		/// <summary>Looks at its own art for saves (from the program's update loop).</summary>
		public void Poll()
		{
			try
			{
				watcher?.Poll();
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_WORKBENCH art import failed: " + exception);
				Exception file = exception is AggregateException all ? all.InnerExceptions.FirstOrDefault(ModChange.IsFileProblem) : ModChange.IsFileProblem(exception) ? exception : exception.InnerException != null && ModChange.IsFileProblem(exception.InnerException) ? exception.InnerException : null;
				if (file != null)
				{
					ArtProblem = StudioText.Sentence(StudioText.Get("workbench.art.not_read_in")) + " " + ModChange.Said(file, ModRoot);
					ArtProblemShort = StudioText.Get("workbench.art.not_read_in_short");
					posesNotFitted = false;
					Changed?.Invoke(WorkbenchChange.Art);
				}
			}
		}

		/// <summary>The flipbook's settings file of its own art, or null for a game body.</summary>
		public string FlipbookSettingsPath => string.IsNullOrEmpty(Draft.Body.Folder) || Draft.Body.Kind == BodyKind.Game || Draft.Body.Kind == BodyKind.Repaint ? null : Path.Combine(ModRoot, Draft.Body.Folder.Replace('/', Path.DirectorySeparatorChar), FlipbookWriter.SettingsFile);

		/// <summary>The pixels of its own art that make one unit of the stage (the flipbook's pixelsPerUnit, 100 when it says none).</summary>
		public double PixelsPerUnit
		{
			get
			{
				string path = FlipbookSettingsPath;
				if (path == null || !File.Exists(path))
				{
					return DefaultPixelsPerUnit;
				}
				JSONNode settings = CharacterJson.Read(File.ReadAllText(path));
				return !CharacterJson.Missing(settings) && settings.HasKey("pixelsPerUnit") && settings["pixelsPerUnit"].AsDouble > 0 ? settings["pixelsPerUnit"].AsDouble : DefaultPixelsPerUnit;
			}
		}

		/// <summary>The game's pixels per unit for a flipbook that says none.</summary>
		public const double DefaultPixelsPerUnit = 100;

		/// <summary>Why its own art, saved in the art program, couldn't be read into the mod, or its fight portrait poses fitted to the new frames (in Mod Studio's words: the computer wouldn't let its frames, or the poses, be written), or null once it was.</summary>
		public string ArtProblem { get; private set; }

		/// <summary>ArtProblem in a few words for a one-line status, pointing to the body panel that says it whole; null when there is none.</summary>
		public string ArtProblemShort { get; private set; }

		/// <summary>Why the last change written into the mod at once (its art's size, an undo of it or of its body) couldn't be, in Mod Studio's words, nothing changed; null once one was.</summary>
		public string WriteProblem { get; private set; }

		/// <summary>Sets its own art's pixels per unit (the flipbook's size on the stage and in the game), keeping the rest of its settings, a change Undo takes back; false when it has no flipbook yet, or when the computer won't let its settings be written (WriteProblem says why, nothing changed).</summary>
		public bool SetPixelsPerUnit(double pixelsPerUnit)
		{
			return SetPixelsPerUnit(pixelsPerUnit, true);
		}

		/// <summary>Sets its own art's pixels per unit, remembered for undo as a change of its own or as part of the last one (remember false: own art sized as it is first read, its frames then written again when they keep room round the feet for a hero's portraits: that first writing measured the room by the art it replaced, so its frames, feet and points sat wrong until the art was read again).</summary>
		private bool SetPixelsPerUnit(double pixelsPerUnit, bool remember)
		{
			WriteProblem = null;
			string path = FlipbookSettingsPath;
			if (path == null || !Directory.Exists(Path.GetDirectoryName(path)))
			{
				return false;
			}
			JSONNode settings = File.Exists(path) ? CharacterJson.Read(File.ReadAllText(path)) : null;
			if (CharacterJson.Missing(settings) || !settings.IsObject)
			{
				settings = new JSONObject();
			}
			settings["pixelsPerUnit"] = Math.Round(Math.Max(1, pixelsPerUnit), 2);
			try
			{
				FlipbookWriter.WriteIfChanged(path, new System.Text.UTF8Encoding(false).GetBytes(CharacterJson.Write(settings)));
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				WriteProblem = ModChange.Said(exception, ModRoot);
				Debug.LogWarning("STUDIO_WORKBENCH size not written: " + exception.Message);
				return false;
			}
			WriteProblem = null;
			LiveSources.Touch(ModRoot, new[] { path });
			if (remember)
			{
				Remember();
			}
			else
			{
				Hold();
				if (watcher != null && FlipbookRoom.Of(ModRoot, Path.GetFileName(Path.GetDirectoryName(path))) != null)
				{
					watcher.Rewrite();
				}
			}
			Refresh(WorkbenchChange.Art);
			return true;
		}

		/// <summary>Sets its basic attack.</summary>
		public void SetBasicAttack(string abilityId)
		{
			Draft.BasicAttack = abilityId;
			Touch(WorkbenchChange.Abilities);
		}

		/// <summary>Puts an ability in a level pick's slot (null takes the slot's ability away); a new choice past the most the game holds there (CharacterDraft.MostPicks) isn't added. Returns whether it changed anything.</summary>
		public bool SetPick(int level, int slot, string abilityId)
		{
			List<string> picks = Draft.Picks[level];
			if (abilityId == null)
			{
				if (slot >= picks.Count)
				{
					return false;
				}
				picks.RemoveAt(slot);
			}
			else if (slot < picks.Count)
			{
				picks[slot] = abilityId;
			}
			else if (picks.Count < CharacterDraft.MostPicksAt(level))
			{
				picks.Add(abilityId);
			}
			else
			{
				return false;
			}
			Touch(WorkbenchChange.Abilities);
			return true;
		}

		/// <summary>The first level (0 to 2) with room for another choice in the game, or -1 when every level is full.</summary>
		public int FreePickLevel()
		{
			for (int level = 0; level < Draft.Picks.Count; level++)
			{
				if (Draft.Picks[level].Count < Math.Min(Draft.PickSlots[level], CharacterDraft.MostPicksAt(level)))
				{
					return level;
				}
			}
			return -1;
		}

		/// <summary>Moves a level's choice that is always on among the abilities it always has (its traits), where the game shows it under Traits.</summary>
		public void MakeAlwaysOn(int level, string abilityId)
		{
			if (level < 0 || level >= Draft.Picks.Count || !Draft.Picks[level].Remove(abilityId))
			{
				return;
			}
			if (!Draft.Traits.Contains(abilityId))
			{
				Draft.Traits.Add(abilityId);
			}
			Touch(WorkbenchChange.Abilities);
		}

		/// <summary>Takes a level's choices past the most the game holds there away (the last ones).</summary>
		public void TakeOutExtraPicks(int level)
		{
			if (level < 0 || level >= Draft.Picks.Count || Draft.Picks[level].Count <= CharacterDraft.MostPicksAt(level))
			{
				return;
			}
			Draft.Picks[level].RemoveRange(CharacterDraft.MostPicksAt(level), Draft.Picks[level].Count - CharacterDraft.MostPicksAt(level));
			Touch(WorkbenchChange.Abilities);
		}

		/// <summary>Puts an ability among its traits (an enemy's abilities its AI uses) at a place (past the end adds it; null takes it away).</summary>
		public void SetTrait(int index, string abilityId)
		{
			List<string> traits = Draft.Traits;
			if (abilityId == null)
			{
				if (index < traits.Count)
				{
					traits.RemoveAt(index);
				}
			}
			else if (index < traits.Count)
			{
				traits[index] = abilityId;
			}
			else
			{
				traits.Add(abilityId);
			}
			Touch(WorkbenchChange.Abilities);
		}

		/// <summary>Moves an enemy the next of the game's ways.</summary>
		public void NextMoveWay()
		{
			int at = CharacterMoves.Offered.ToList().IndexOf(Draft.Moves);
			Draft.Moves = CharacterMoves.Offered[(at + 1) % CharacterMoves.Offered.Count];
			Touch(WorkbenchChange.Abilities);
		}

		/// <summary>Swaps an ability for another wherever it is (basic attack, picks, traits).</summary>
		public void Replace(string abilityId, string with)
		{
			if (Draft.BasicAttack == abilityId)
			{
				Draft.BasicAttack = with;
			}
			foreach (List<string> picks in Draft.Picks)
			{
				for (int i = 0; i < picks.Count; i++)
				{
					if (picks[i] == abilityId)
					{
						picks[i] = with;
					}
				}
			}
			for (int i = 0; i < Draft.Traits.Count; i++)
			{
				if (Draft.Traits[i] == abilityId)
				{
					Draft.Traits[i] = with;
				}
			}
			Touch(WorkbenchChange.Abilities);
		}

		/// <summary>The animations its body can play in a fight as the stage last drew it (the view's own, mapped and stand-ins; none it lacks), or null before the stage has drawn this body.</summary>
		public IReadOnlyCollection<string> BodyPlays { get; private set; }

		/// <summary>Every animation its unit view knows by name as the stage last drew it (null before).</summary>
		public IReadOnlyCollection<string> BodyNames { get; private set; }

		/// <summary>Remembers what its body can play in a fight as the stage drew it (and every animation its view knows, played or not), and checks it again (its abilities' animations among its problems).</summary>
		public void TellBodyPlays(IEnumerable<string> animations, IEnumerable<string> known = null)
		{
			BodyPlays = animations?.Distinct(StringComparer.Ordinal).ToList();
			BodyNames = known?.Distinct(StringComparer.Ordinal).ToList();
			Recheck();
		}

		/// <summary>What its body has (its animations as the fight asks them, their moments, its points) as the stage last drew it, or null before (what its abilities need of it is checked against it: BodyNeedChecks).</summary>
		public BodyFacts BodyFacts { get; private set; }

		/// <summary>Remembers what its body has as the stage drew it, and checks it again.</summary>
		public void TellBodyFacts(BodyFacts facts)
		{
			BodyFacts = facts;
			Recheck();
		}

		/// <summary>What one of its abilities needs of its body that it lacks (BodyNeedChecks' warnings), in order.</summary>
		public List<CharacterProblem> BodyProblems(string abilityId)
		{
			return Problems().Where(p => BodyNeedChecks.Owns(p) && p["ability"] == abilityId).ToList();
		}

		/// <summary>Its abilities' animations its body can't play (AbilityAnimationMissing problems) for one ability.</summary>
		public List<CharacterProblem> AnimationProblems(string abilityId)
		{
			return Problems().Where(p => p.Code == CharacterProblems.AbilityAnimationMissing && p["ability"] == abilityId).ToList();
		}

		/// <summary>Its problems now (checked again after each change), errors first.</summary>
		public List<CharacterProblem> Problems()
		{
			if (problemsRevision == revision)
			{
				return problems;
			}
			CharacterCheckContext context = CharacterCheckContext.For(Draft, Source);
			context.BodyPlays = BodyPlays;
			context.BodyNames = BodyNames;
			context.Body = BodyFacts;
			StudioContent content = Content;
			context.EffectParts = effect => StageBodyFacts.PartsOf(content, effect);
			if (Draft.Body.Kind == BodyKind.Krita && Draft.Body.Animations != null)
			{
				context.BodyAnimations = Draft.Body.Animations;
			}
			if (Draft.Kind == CharacterKind.Enemy && Content != null)
			{
				context.NeverUsedByEnemies = Lokr.Studio.Ai.AiLookup.NeverUsed(Draft, Content).Select(f => f.Id).ToList();
			}
			context.FieldNames = FieldNames;
			problems = GameUnitPatches.Excuse(Draft, CharacterChecks.Of(Draft, context));
			foreach (ArtNote note in ArtReport == null ? Enumerable.Empty<ArtNote>() : ArtReport.Notes.All.Where(n => n.Severity == ArtSeverity.Error))
			{
				problems.Add(BodyProblem(CharacterProblems.ArtUnusable, "what", ArtWords.Text(note)));
			}
			foreach (string why in BodyErrors())
			{
				problems.Add(BodyProblem(CharacterProblems.BodyNotLoaded, "why", why));
			}
			problems.AddRange(BackgroundProblems(problems));
			problems = problems.OrderBy(p => p.Severity).ToList();
			problemsRevision = revision;
			return problems;
		}

		private static CharacterProblem BodyProblem(string code, string name, string value)
		{
			CharacterProblem problem = new CharacterProblem { Code = code, Severity = ProblemSeverity.Error, Place = ProblemPlace.Body, Fix = CharacterProblems.FixArtFile };
			problem.Values[name] = value;
			return problem;
		}

		/// <summary>What the game's content layer couldn't load of the character's own body (its flipbook or rig in the mod: "Content: mod: assets/units/Name/: why" in the log), each in the game's words without the mod and file it names, from the stage's last try to draw it; empty for a game body, or before the stage drew it.</summary>
		public List<string> BodyErrors()
		{
			List<string> found = new List<string>();
			string folder = Draft.Body.Kind == BodyKind.Game || Draft.Body.Kind == BodyKind.None ? null : Draft.Body.Folder;
			StudioContent content = Content;
			if (content == null || content.Set == null || string.IsNullOrEmpty(folder))
			{
				return found;
			}
			List<string> errors;
			using (content.Use())
			{
				errors = Ironhide.Legends.Model.Content.ContentFileSystem.Report.errors.ToList();
			}
			foreach (string error in errors)
			{
				string why = BodyError(error, folder);
				if (why != null && !found.Contains(why))
				{
					found.Add(why);
				}
			}
			return found;
		}

		/// <summary>The reason a content error ("mod: path: why") gives when its path is a body's folder (relative to its mod, as assets/units/Name) or a file in it, at the mod's root or in a package; null otherwise.</summary>
		public static string BodyError(string error, string folder)
		{
			int first = error.IndexOf(": ", StringComparison.Ordinal);
			int second = first < 0 ? -1 : error.IndexOf(": ", first + 2, StringComparison.Ordinal);
			if (second < 0)
			{
				return null;
			}
			string path = error.Substring(first + 2, second - first - 2).Replace('\\', '/').TrimEnd('/');
			string body = folder.Replace('\\', '/').TrimEnd('/');
			bool ours = path == body || path.StartsWith(body + "/", StringComparison.Ordinal) || path.EndsWith("/" + body, StringComparison.Ordinal) || path.Contains("/" + body + "/");
			return ours ? error.Substring(second + 2) : null;
		}

		/// <summary>The importer of its own art (a unit's flipbook), or null when it has none.</summary>
		private ArtImporter ArtImporter => watcher?.Importer as ArtImporter;

		/// <summary>The tallest its own art's figure is written, in pixels (0: as drawn, made smaller only to fit the game's picture).</summary>
		public int ArtDetail => ArtImporter == null ? FlipbookWriter.DefaultDetail : ArtImporter.Settings.Detail ?? FlipbookWriter.DetailOf(ModRoot, ArtImporter.Unit);

		/// <summary>Writes its own art again with the next detail (standard, high, as drawn), without reading the art again.</summary>
		public void NextArtDetail()
		{
			if (ArtImporter == null)
			{
				return;
			}
			int now = ArtDetail;
			ArtImporter.Settings.Detail = now == FlipbookWriter.DefaultDetail ? FlipbookWriter.HighDetail : now == FlipbookWriter.HighDetail ? 0 : FlipbookWriter.DefaultDetail;
			watcher.Rewrite();
			Changed?.Invoke(WorkbenchChange.Art);
		}

		/// <summary>Writes its own art again with a detail typed (the tallest its figure is written, in pixels; 0: as drawn), without reading the art again: null when done, else why not (no own art, out of OwnValues.Detail's range).</summary>
		public string SetArtDetail(int pixels)
		{
			if (ArtImporter == null)
			{
				return StudioText.Sentence(StudioText.Get("workbench.art.detail_not_changed"));
			}
			if (pixels != 0 && (pixels < OwnValues.LeastDetail || pixels > FlipbookWriter.MostAtlas))
			{
				TypedNumber.Read(pixels.ToString(CultureInfo.InvariantCulture), OwnValues.Detail, out string problem);
				return problem;
			}
			ArtImporter.Settings.Detail = pixels;
			watcher.Rewrite();
			Changed?.Invoke(WorkbenchChange.Art);
			return null;
		}

		/// <summary>Forgets the problems checked, so they are checked again (after the stage learnt a body's animations).</summary>
		public void Recheck()
		{
			problemsRevision = -1;
		}

		/// <summary>Carries out a problem's fix when it is done with a click (a stat, health, three levels, the roster, portraits from the pose, unlocking), or says which picker or field the workbench opens for it.</summary>
		public WorkbenchFix Fix(CharacterProblem problem)
		{
			return Fix(problem, problem.Fix);
		}

		/// <summary>Carries out one of a problem's fixes (its Fix or one of its MoreFixes), as Fix does.</summary>
		public WorkbenchFix Fix(CharacterProblem problem, string fix)
		{
			string Value(string name) => problem.FixValues.TryGetValue(name, out string value) ? value : null;
			int LevelOf() => int.TryParse(Value("level"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int level) ? Math.Max(0, Math.Min(Draft.Levels.Count - 1, level - 1)) : Level;
			switch (fix)
			{
				case BodyNeedChecks.FixPlaysAs:
					return WorkbenchFix.PlaysAs;
				case BodyNeedChecks.FixDrawArt:
					return ArtSource != null ? WorkbenchFix.DrawArt : WorkbenchFix.PlaysAs;
				case BodyNeedChecks.FixAddPoint:
					return WorkbenchFix.AddPoint;
				case BodyNeedChecks.FixAddMoment:
					return WorkbenchFix.AddMoment;
				case BodyNeedChecks.FixEditAbility:
					return WorkbenchFix.EditAbility;
				case CharacterProblems.FixStat:
					if (double.TryParse(Value("value"), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && Value("stat") != null)
					{
						Draft.Levels[LevelOf()].Set(Value("stat"), value);
						Level = LevelOf();
						Touch(WorkbenchChange.Stats);
						return WorkbenchFix.Done;
					}
					return WorkbenchFix.None;
				case CharacterProblems.FixHealth:
					Draft.Levels[LevelOf()].Set(CharacterStats.Health, new CharacterChain(null, Source).Stat(Gerald, CharacterStats.Health) ?? 10);
					Level = LevelOf();
					Touch(WorkbenchChange.Stats);
					return WorkbenchFix.Done;
				case CharacterProblems.FixLevels:
					Draft.SetLevelCount(CharacterIds.MaxLevels);
					Touch(WorkbenchChange.Stats);
					return WorkbenchFix.Done;
				case CharacterProblems.FixRoster:
					Draft.Roster.OnRoster = true;
					Touch(WorkbenchChange.Kind);
					return WorkbenchFix.Done;
				case CharacterProblems.FixPortrait:
					Draft.PortraitsFromPose = true;
					Touch(WorkbenchChange.Kind);
					return WorkbenchFix.Done;
				case CharacterProblems.FixUnlock:
					Draft.Roster.Locked = false;
					Touch(WorkbenchChange.Kind);
					return WorkbenchFix.Done;
				case CharacterProblems.FixBody:
				case CharacterProblems.FixStand:
					return WorkbenchFix.PickBody;
				case CharacterProblems.FixBasicAttack:
					return WorkbenchFix.PickBasicAttack;
				case CharacterProblems.FixMakeAlwaysOn:
					MakeAlwaysOn(LevelOf(), Value("ability"));
					return WorkbenchFix.Done;
				case CharacterProblems.FixTakeOutExtra:
					TakeOutExtraPicks(LevelOf());
					return WorkbenchFix.Done;
				case CharacterProblems.FixPick:
				case CharacterProblems.FixAbility:
					return WorkbenchFix.PickAbility;
				case CharacterProblems.FixAnimation:
					return WorkbenchFix.ChangeAbility;
				case CharacterProblems.FixName:
				case CharacterProblems.FixRename:
					return WorkbenchFix.Name;
				case CharacterProblems.FixAi:
					return WorkbenchFix.Ai;
				case PanelProblems.FixUseSound:
					List<(string moment, string sound)> given = Lokr.Studio.Sounds.SoundChecks.Given(Value("what"), Value("sound"));
					if (given.Count == 0)
					{
						return WorkbenchFix.None;
					}
					foreach ((string moment, string sound) in given)
					{
						Draft.Sounds[moment] = sound;
					}
					Touch(WorkbenchChange.Name);
					return WorkbenchFix.Done;
				case CharacterProblems.FixDrawPoses:
					Draft.PortraitsFromPose = true;
					Touch(WorkbenchChange.Kind);
					return WorkbenchFix.Done;
				case CharacterProblems.FixFeet:
					LineUpFeet();
					return WorkbenchFix.Done;
				case CharacterProblems.FixTiming:
					return WorkbenchFix.Timing;
				case CharacterProblems.FixMarkChecked:
					if (ModNeeds.Checked(ModRoot, Value("need")) == null)
					{
						return WorkbenchFix.None;
					}
					Recheck();
					Written(WorkbenchChange.Abilities);
					return WorkbenchFix.Done;
				case GameCheckProblems.FixTakeOutTrait:
					if (Draft.Traits.Remove(Value("ability")))
					{
						Touch(WorkbenchChange.Abilities);
						return WorkbenchFix.Done;
					}
					return WorkbenchFix.None;
				case CharacterFieldChecks.FixOpen:
					Level = LevelOf();
					return WorkbenchFix.UnitFile;
				default:
					return WorkbenchFix.None;
			}
		}

		/// <summary>Whether a problem's fix is one the workbench does or opens.</summary>
		public static bool HasFix(CharacterProblem problem)
		{
			return HasFix(problem.Fix);
		}

		/// <summary>Whether a fix (by its code) is one the workbench does or opens.</summary>
		public static bool HasFix(string fix)
		{
			switch (fix)
			{
				case CharacterProblems.FixArt:
				case CharacterProblems.FixLore:
				case null:
					return false;
				default:
					return true;
			}
		}

		/// <summary>Saves it as the mod's files (CharacterFiles.Save; its id kept from now on) and reads the content again, a running game reading the files again (LiveSources.Save); returns why it couldn't, or null.</summary>
		public string Save()
		{
			CharacterFilesOut written;
			try
			{
				using (IPortraitPainter painter = HeroPortraits.PainterFor(this))
				{
					written = CharacterFiles.Save(Draft, Source, painter);
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
			{
				Debug.LogWarning("STUDIO_WORKBENCH save failed: " + exception);
				return exception is ArgumentException ? exception.Message : ModChange.Why(exception, ModRoot) + (ModChange.Refused(exception) ? ". " + StudioText.Sentence(StudioText.Get("mod_change.blocked_hint")) : "");
			}
			savedRevision = revision;
			problemsRevision = -1;
			if (posesNotFitted)
			{
				posesNotFitted = false;
				ArtProblem = null;
				ArtProblemShort = null;
			}
			behaviorOf = CharacterFiles.BehaviorLookup(ModRoot, Source);
			Content?.ReloadAll(Edits());
			previewStale = false;
			bodyStale = true;
			Changed?.Invoke(WorkbenchChange.Saved);
			LiveSources.Save(this, written.Paths);
			SaveStage();
			StudioEvents.Raise("character.saved", ("id", Draft.Id));
			return null;
		}

		/// <summary>Casts an ability (null: the basic attack) of the level shown with the game's rules against the stage as it is set up (StageSetup: every unit where it stands, the rocks), on the preview read again first; aimOnly gives only its reach and area. One that harms is aimed at the enemy given (one picked on the stage), else the nearest; one that helps at the ally given, else the nearest ally, else a game hero put beside the character for the cast (HelperHex, on its side); an area falls back to the target's hex when a unit can't be aimed at; one the game lets its user use only on itself (SELF_TARGET, or aimed at a unit with a reach of 0, as Jade Ascendant) at the character (ReachesOnlyItself).</summary>
		public CastRecord Cast(string abilityId, bool aimOnly)
		{
			return Cast(abilityId, aimOnly, null);
		}

		/// <summary>Cast, aimed at a unit of the stage given (one picked; null: the nearest on the side the ability is used on); one out of reach of its target standing in the room the start gives a big body is worked out with the character stepped in next to it (StepsIn: its record's caster then stands on StepHex, and the stage walks it there first).</summary>
		public CastRecord Cast(string abilityId, bool aimOnly, SetupUnit target)
		{
			EnsurePreview();
			string ability = abilityId ?? Draft.BasicAttack ?? "";
			bool helps = ability.Length > 0 && Helps(ability);
			CastRecord record = RulesCaster.Cast(Content, Request(ability, helps, false, aimOnly, target));
			if (record.answer == CastAnswers.InvalidTarget)
			{
				CastRecord other = RulesCaster.Cast(Content, Request(ability, helps, true, aimOnly, target));
				if (other.answer != CastAnswers.InvalidTarget)
				{
					record = other;
				}
			}
			if ((record.answer == CastAnswers.OutOfRange || record.answer == CastAnswers.InvalidTarget) && ReachesOnlyItself(ability.Length == 0 ? null : ability, record))
			{
				CastRecord itself = RulesCaster.Cast(Content, Request(ability, helps, false, aimOnly, target, true));
				if (itself.answer == CastAnswers.Done || itself.answer == CastAnswers.Aimed)
				{
					record = itself;
				}
			}
			if (record.answer == CastAnswers.OutOfRange && !helps && !HexAimed(ability.Length == 0 ? null : ability, target) && StepsIn(TargetOf(ability.Length == 0 ? null : ability, target)))
			{
				CastRequest stepped = Request(ability, helps, false, aimOnly, target);
				stepped.casterHex = StepHex;
				CastRecord near = RulesCaster.Cast(Content, stepped);
				if (near.answer == CastAnswers.Done || near.answer == CastAnswers.Aimed)
				{
					record = near;
				}
			}
			if (!aimOnly)
			{
				tries++;
			}
			return record;
		}

		/// <summary>Whether a cast's request puts a game hero beside the character for the cast (an ability that helps, with no ally on the stage), not for a cast aimed at the character itself (record given: AimedAtItself).</summary>
		public bool CastsWithAlly(string abilityId, CastRecord record = null)
		{
			string ability = abilityId ?? Draft.BasicAttack ?? "";
			return ability.Length > 0 && Helps(ability) && !Setup.Allies.Any() && !AimedAtItself(record);
		}

		/// <summary>Whether an ability (null: the basic attack) is one the game lets its user use only on itself, by the cast tried at a unit (its record): aimed at itself (SELF_TARGET), or aimed at a unit and reaching less than a hex (AbilityCastRange 0, as Jade Ascendant: the game's only target for it is its user), not one aimed at a hex.</summary>
		public bool ReachesOnlyItself(string abilityId, CastRecord record)
		{
			string ability = abilityId ?? Draft.BasicAttack ?? "";
			return ability.Length > 0 && !AimsAtHex(ability) && (OnItself(ability) || record != null && record.reach >= 0f && record.reach < 1f);
		}

		/// <summary>Whether a cast was aimed at the character itself (its record's caster aimed at).</summary>
		public static bool AimedAtItself(CastRecord record)
		{
			return record?.Caster?.aimedAt ?? false;
		}

		/// <summary>Whether an ability (null: the basic attack) helps, so it is aimed at the character's side.</summary>
		public bool CastHelps(string abilityId)
		{
			string ability = abilityId ?? Draft.BasicAttack ?? "";
			return ability.Length > 0 && Helps(ability);
		}

		/// <summary>The unit of the stage a cast of an ability (null: the basic attack) is aimed at: the one given when it is on the side the ability is used on, else the nearest of that side to the character (the first listed among those as near); null when that side has none (an ability that helps then has a hero put beside the character).</summary>
		public SetupUnit TargetOf(string abilityId, SetupUnit given)
		{
			bool helps = CastHelps(abilityId);
			if (given != null && Setup.Has(given) && !Setup.IsCaster(given) && given.ally == helps)
			{
				return given;
			}
			BoardHex from = Setup.Caster.hex;
			return (helps ? Setup.Allies : Setup.Enemies).OrderBy(u => BoardHex.Distance(from, u.hex)).FirstOrDefault();
		}

		/// <summary>The free hex clicked on the stage for an ability aimed at a hex (AimsAtHex), which its casts aim at while no unit is picked; null: aimed at a unit as before. Forgotten when another ability is picked or the stage is reset.</summary>
		public BoardHex? AimedHex { get; set; }

		/// <summary>Whether an ability (null: the basic attack) is aimed at a hex in the game (POINT_TARGET: a blink, a leap, a blast on a hex), so a click on a free hex of the stage aims it there.</summary>
		public bool AimsAtHex(string abilityId)
		{
			string ability = abilityId ?? Draft.BasicAttack ?? "";
			return ability.Length > 0 && (behaviorOf(ability) ?? "").Contains("POINT_TARGET");
		}

		/// <summary>Whether a cast of an ability is aimed at the hex clicked (AimedHex) rather than a unit: one aimed at a hex, with a hex clicked and no unit picked (given).</summary>
		public bool HexAimed(string abilityId, SetupUnit given)
		{
			return given == null && AimedHex.HasValue && AimsAtHex(abilityId);
		}

		/// <summary>Where the game hero put beside the character for an ability that helps stands: the free hex nearest the one on the character's left.</summary>
		public BoardHex HelperHex => Setup.NearestFree(new BoardHex(Math.Max(0, Setup.Caster.hex.column - 1), Setup.Caster.hex.row)) ?? AllyHex;

		private CastRequest Request(string ability, bool helps, bool atHex, bool aimOnly, SetupUnit given, bool itself = false)
		{
			CastRequest request = new CastRequest
			{
				name = "workbench",
				caster = CastUnit,
				casterHex = Setup.Caster.hex,
				ability = ability == Draft.BasicAttack ? "" : ability,
				others = Setup.BoardUnits(),
				rocks = Setup.Rocks.ToList(),
				seed = 4242 + tries,
				aimOnly = aimOnly
			};
			if (HexAimed(ability.Length == 0 ? null : ability, given))
			{
				request.atHex = true;
				request.hex = AimedHex.Value;
				return request;
			}
			if (itself)
			{
				request.aimAt = CastRequest.AtCaster;
				return request;
			}
			SetupUnit target = TargetOf(ability.Length == 0 ? null : ability, given);
			BoardHex aimed;
			if (target != null)
			{
				request.aimAt = Setup.OtherIndex(target);
				aimed = target.hex;
			}
			else if (helps)
			{
				aimed = HelperHex;
				request.others.Add(new BoardUnit { unit = Gerald, hex = aimed, ally = true });
				request.aimAt = request.others.Count - 1;
			}
			else
			{
				aimed = Setup.NearestFree(new BoardHex(Math.Min(RulesBoard.Width - 1, Setup.Caster.hex.column + 1), Setup.Caster.hex.row)) ?? Setup.Caster.hex;
				atHex = true;
			}
			if (atHex)
			{
				request.atHex = true;
				request.hex = aimed;
			}
			return request;
		}

		/// <summary>Whether an ability is aimed at its caster itself (which the stage can't try yet).</summary>
		public bool OnItself(string abilityId)
		{
			return (behaviorOf(abilityId) ?? "").Contains("SELF_TARGET");
		}

		/// <summary>Whether an ability helps (heals, shields, strengthens), by its behaviour flags.</summary>
		public bool Helps(string abilityId)
		{
			string flags = behaviorOf(abilityId) ?? "";
			return flags.Contains("POSITIVE_EFFECT");
		}
	}
}
