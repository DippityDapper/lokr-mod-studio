using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Game.Units;
using Path = System.IO.Path;

namespace Lokr.Studio
{
	/// <summary>A unit chosen for a quick fight: its unit id (a hero's first level for a hero), the level it fights at (a hero's) and its level picks (by level).</summary>
	public sealed class QuickFightPick
	{
		public string Unit;

		public int Level = 1;

		public Dictionary<int, string> Picks = new Dictionary<int, string>();

		/// <summary>The hex it starts on when the fight was taken from a stage (null: its side's next place).</summary>
		public BoardHex? Hex;

		/// <summary>A pick of this unit at this level.</summary>
		public static QuickFightPick Of(string unit, int level = 1)
		{
			return new QuickFightPick { Unit = unit, Level = level };
		}
	}

	/// <summary>Why the session restarted its fight, as codes.</summary>
	public static class QuickFightRestarts
	{
		/// <summary>The fight was started for the first time.</summary>
		public const string First = "first";

		/// <summary>Restart, with the same seed.</summary>
		public const string Again = "again";

		/// <summary>A new seed.</summary>
		public const string NewSeed = "new_seed";

		/// <summary>The fight was changed (its units, levels or seed).</summary>
		public const string Changed = "changed";

		/// <summary>The character or an ability changed (on the workbench, the ability screen, a save or an art file).</summary>
		public const string Edited = "edited";
	}

	/// <summary>A quick fight kept while the program runs (so leaving it for the workbench or the ability screen and coming back finds it): the character it is for (a workbench character, else a unit, with an ability being made given to it) or the unit picked to play in its place, its level and picks, its allies and enemies (or a game encounter's first room), the seed and whether the AI plays the player's side; the content it is played in (the mods folder with every unsaved change open in the program laid over it, as saving would write them: LiveSources), read again when anything open changes and applied to the fight in place (its units keep their damage and place: QuickFight.Refresh), the fight restarted with the same seed only when it can't be; the board's places for each side; the testing tools that need the content (a level, a unit added, the turn restarted).</summary>
	public sealed partial class QuickFightSession : IDisposable
	{
		/// <summary>Where the player's side starts: the character first, then its allies, spread so no two figures overlap (a hex and a half apart across on rows next to each other).</summary>
		public static readonly BoardHex[] SideHexes = { new BoardHex(4, 4), new BoardHex(4, 2), new BoardHex(4, 6), new BoardHex(2, 3), new BoardHex(2, 5) };

		/// <summary>Where the enemies start.</summary>
		public static readonly BoardHex[] EnemyHexes = { new BoardHex(9, 4), new BoardHex(9, 2), new BoardHex(9, 6), new BoardHex(10, 3), new BoardHex(10, 5), new BoardHex(10, 1), new BoardHex(10, 7) };

		/// <summary>The game's common orc, the default enemy.</summary>
		public const string Orc = WorkbenchSession.Orc;

		/// <summary>The game's melee hero at level 1, the default enemy of an enemy character and the default ally.</summary>
		public const string Gerald = WorkbenchSession.Gerald;

		private static QuickFightSession last;

		private readonly HashSet<string> touched = new HashSet<string>(StringComparer.Ordinal);

		private Dictionary<string, string> edits = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly Stopwatch sinceChange = Stopwatch.StartNew();

		private QuickFightSession(string modsRoot)
		{
			ModsRoot = string.IsNullOrEmpty(modsRoot) ? null : Path.GetFullPath(modsRoot).TrimEnd(Path.DirectorySeparatorChar);
			Seed = new System.Random().Next(1, 100000);
			LiveSources.Changed += OnChanged;
			LiveSources.Saved += OnSaved;
			LiveSources.Touched += OnSaved;
		}

		/// <summary>The session used last, or null.</summary>
		public static QuickFightSession Last => last;

		/// <summary>The mods folder the fight is played in (null: the game's content alone).</summary>
		public string ModsRoot { get; }

		/// <summary>The workbench character the fight is for, or null.</summary>
		public WorkbenchSession Character { get; private set; }

		/// <summary>The unit the fight is for when it isn't a workbench character (the ability screen's caster).</summary>
		public string CharacterUnit { get; private set; }

		/// <summary>An ability being made, given to the character when it lacks it (the ability screen's), or null.</summary>
		public string GivenAbility { get; set; }

		/// <summary>The unit the player plays in place of the character (a game hero or a mod's character picked in Change the fight, at its first level), given the ability being made as the character would be; null: the character.</summary>
		public string ChosenUnit { get; set; }

		/// <summary>The level the character fights at (1 to 3).</summary>
		public int Level { get; set; } = 1;

		/// <summary>The character's level picks, by level.</summary>
		public Dictionary<int, string> Picks { get; } = new Dictionary<int, string>();

		/// <summary>The character's allies.</summary>
		public List<QuickFightPick> Allies { get; } = new List<QuickFightPick>();

		/// <summary>The enemies.</summary>
		public List<QuickFightPick> Enemies { get; } = new List<QuickFightPick>();

		/// <summary>The game encounter whose first room gave the enemies, or null.</summary>
		public string Encounter { get; set; }

		/// <summary>Where the player's unit starts when the fight was taken from a stage (null: the side's first place).</summary>
		public BoardHex? PlayerHex { get; set; }

		/// <summary>The rocks on the board (from a stage).</summary>
		public List<BoardHex> Rocks { get; } = new List<BoardHex>();

		private string givenStage;

		private bool restage;

		/// <summary>Takes a stage's setup as the fight's: its allies and enemies at their first level where they stand, the caster's hex for the player's unit and its rocks; unless it is the setup given last time (so Change the fight's changes stay while the stage isn't changed); the fight starts again with it the next time the page looks. Whether it took it.</summary>
		public bool FromStage(StageSetup stage)
		{
			if (stage == null)
			{
				return false;
			}
			string json = stage.ToJson().ToString();
			if (json == givenStage)
			{
				return false;
			}
			givenStage = json;
			Allies.Clear();
			Enemies.Clear();
			Encounter = null;
			foreach (SetupUnit ally in stage.Allies)
			{
				Allies.Add(new QuickFightPick { Unit = ally.unit, Hex = ally.hex });
			}
			foreach (SetupUnit enemy in stage.Enemies)
			{
				Enemies.Add(new QuickFightPick { Unit = enemy.unit, Hex = enemy.hex });
			}
			PlayerHex = stage.Caster.hex;
			Rocks.Clear();
			Rocks.AddRange(stage.Rocks);
			if (Fight != null)
			{
				Stale = true;
				restage = true;
			}
			return true;
		}

		/// <summary>The seed of every chance.</summary>
		public int Seed { get; set; }

		/// <summary>Whether the game's AI plays the player's side too.</summary>
		public bool AiPlaysPlayer { get; set; }

		/// <summary>Who plays each unit the fight is set up with (by its place in the setup: the player's unit first, then the allies, then the enemies), where the player changed it in the turn order (true: by hand, false: the AI); the others as they start (the player's unit by hand, the rest by the AI). Kept for Restart and a new seed; Change the fight clears it.</summary>
		public Dictionary<int, bool> ByHand { get; } = new Dictionary<int, bool>();

		/// <summary>The content the fight is played in, read when first started.</summary>
		public StudioContent Content { get; private set; }

		/// <summary>The fight playing, or null before the first start.</summary>
		public QuickFight Fight { get; private set; }

		/// <summary>Why the fight was last started (QuickFightRestarts).</summary>
		public string Started { get; private set; }

		/// <summary>How many times it was started.</summary>
		public int Starts { get; private set; }

		/// <summary>Whether something open in the program changed since the fight started (read again and restarted when the page next looks: Refresh).</summary>
		public bool Stale { get; private set; }

		/// <summary>What reading the content again took last, in milliseconds.</summary>
		public double ReadMs { get; private set; }

		/// <summary>Raised after the fight was started again.</summary>
		public event Action Restarted;

		/// <summary>How many times a change made in the program was applied to the fight in place (QuickFight.Refresh) rather than starting it again.</summary>
		public int Refreshes { get; private set; }

		/// <summary>Why the last change made in the program started the fight again rather than applying in place (FightRefreshes), or null.</summary>
		public string RestartedBecause { get; private set; }

		/// <summary>How many times Restart the turn put the fight back at its turn's start.</summary>
		public int Rewinds { get; private set; }

		private readonly List<(IReadOnlyDictionary<int, string> picks, string given)> memberPicks = new List<(IReadOnlyDictionary<int, string> picks, string given)>();

		/// <summary>The session for a workbench character: the one kept for it (its fight as it was), else a new one at the level shown, a hero against two of the game's orcs, an enemy against the game's Gerald.</summary>
		public static QuickFightSession For(WorkbenchSession character)
		{
			if (last != null && last.Character == character)
			{
				return last;
			}
			QuickFightSession session = new QuickFightSession(character.ModsRoot) { Character = character, Level = character.Level + 1 };
			bool hero = character.Draft.Kind == Characters.CharacterKind.Hero;
			session.Enemies.Add(QuickFightPick.Of(hero ? Orc : Gerald));
			if (hero)
			{
				session.Enemies.Add(QuickFightPick.Of(Orc));
			}
			Keep(session);
			return session;
		}

		/// <summary>The session for a unit of a mods folder (null: the game's content) with an ability being made given to it: the one kept for the same unit and ability, else a new one against two of the game's orcs.</summary>
		public static QuickFightSession For(string modsRoot, string unit, string ability)
		{
			string root = string.IsNullOrEmpty(modsRoot) ? null : Path.GetFullPath(modsRoot).TrimEnd(Path.DirectorySeparatorChar);
			if (last != null && last.Character == null && last.CharacterUnit == unit && last.ModsRoot == root)
			{
				last.GivenAbility = ability;
				return last;
			}
			QuickFightSession session = new QuickFightSession(root) { CharacterUnit = unit, GivenAbility = ability };
			session.Enemies.Add(QuickFightPick.Of(Orc));
			session.Enemies.Add(QuickFightPick.Of(Orc));
			Keep(session);
			return session;
		}

		private static void Keep(QuickFightSession session)
		{
			if (last != null && last != session)
			{
				last.Dispose();
			}
			last = session;
		}

		/// <summary>The unit the player fights as: the chosen unit when one is, else the character's own (OwnUnit).</summary>
		public string PlayerUnit => string.IsNullOrEmpty(ChosenUnit) ? OwnUnit : ChosenUnit;

		/// <summary>The character's own unit, whoever is chosen: the workbench character's level's unit (as saving would write it), else the unit.</summary>
		public string OwnUnit
		{
			get
			{
				if (Character == null)
				{
					return CharacterUnit;
				}
				IReadOnlyList<Characters.CharacterLevel> levels = Character.Draft.Levels;
				return levels.Count == 0 ? null : levels[Math.Max(0, Math.Min(levels.Count, Level) - 1)].UnitId;
			}
		}

		/// <summary>Whether a unit id is the character's own (one of the workbench character's levels, else the unit itself).</summary>
		public bool IsOwn(string unit)
		{
			return Character != null ? Character.Is(unit) : unit == CharacterUnit;
		}

		/// <summary>The name of whoever the player plays: the workbench character's English name, else the unit's in the game's or its mod's words (the content read first when it isn't yet), else its id.</summary>
		public string PlayerName
		{
			get
			{
				if (Character != null && string.IsNullOrEmpty(ChosenUnit))
				{
					return WorkbenchPage.NameOf(Character);
				}
				string id = string.IsNullOrEmpty(ChosenUnit) ? CharacterUnit : ChosenUnit;
				try
				{
					CatalogueUnit unit = Ready().Catalogue.Unit(id);
					string text = unit == null ? null : Content.Catalogue.Text(unit.nameKey);
					return string.IsNullOrEmpty(text) ? id ?? "" : text;
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogWarning("STUDIO_QUICKFIGHT the content couldn't be read for a name: " + exception.Message);
					return id ?? "";
				}
			}
		}

		/// <summary>How many levels whoever the player plays has (1 for a unit that isn't a hero).</summary>
		public int Levels => LevelsOf(ChosenUnit);

		/// <summary>How many levels a chosen unit has (null: the character's own), 1 for a unit that isn't a hero.</summary>
		public int LevelsOf(string chosen)
		{
			if (Character != null && string.IsNullOrEmpty(chosen))
			{
				return Math.Max(1, Character.Draft.Levels.Count);
			}
			CatalogueUnit unit = Content?.Catalogue.Unit(string.IsNullOrEmpty(chosen) ? CharacterUnit : chosen);
			return unit == null ? 1 : Math.Max(1, Math.Min(FightLoadouts.MostLevel, unit.levels));
		}

		/// <summary>The unit id of a hero's level (following its levels from its first), the unit itself for one with a single level.</summary>
		public string AtLevel(string unit, int level)
		{
			ContentCatalogue catalogue = Content?.Catalogue;
			CatalogueUnit found = catalogue?.Unit(unit);
			if (found == null)
			{
				return unit;
			}
			string id = string.IsNullOrEmpty(found.firstLevel) ? found.id : found.firstLevel;
			for (int i = 1; i < level; i++)
			{
				string next = catalogue.Unit(id)?.nextLevel;
				if (string.IsNullOrEmpty(next))
				{
					break;
				}
				id = next;
			}
			return id;
		}

		/// <summary>The fight's setup as the session holds it, in its content: the character (the player's) and its allies on the left, the enemies on the right, each with the skills of its level and picks (the given ability added to the character's).</summary>
		public FightSetup Setup()
		{
			if (OnBattlefield)
			{
				return BattlefieldSetup();
			}
			FightSetup setup = new FightSetup { seed = Seed, aiPlaysPlayer = AiPlaysPlayer, rocks = Rocks.ToList() };
			HashSet<BoardHex> taken = new HashSet<BoardHex>(Rocks);
			memberPicks.Clear();
			using (Content.Use())
			{
				setup.members.Add(Member(PlayerUnit, Level, Picks, Place(PlayerHex, SideHexes, 0, taken), true, true, GivenAbility));
				memberPicks.Add((Picks, GivenAbility));
				for (int i = 0; i < Allies.Count && (Allies[i].Hex.HasValue || i + 1 < SideHexes.Length); i++)
				{
					setup.members.Add(Member(AtLevel(Allies[i].Unit, Allies[i].Level), Allies[i].Level, Allies[i].Picks, Place(Allies[i].Hex, SideHexes, i + 1, taken), true, false, null));
					memberPicks.Add((Allies[i].Picks, null));
				}
				for (int i = 0; i < Enemies.Count && (Enemies[i].Hex.HasValue || i < EnemyHexes.Length); i++)
				{
					setup.members.Add(Member(AtLevel(Enemies[i].Unit, Enemies[i].Level), Enemies[i].Level, Enemies[i].Picks, Place(Enemies[i].Hex, EnemyHexes, i, taken), false, false, null));
					memberPicks.Add((Enemies[i].Picks, null));
				}
			}
			foreach (KeyValuePair<int, bool> played in ByHand.Where(p => p.Key >= 0 && p.Key < setup.members.Count))
			{
				setup.members[played.Key].player = played.Value;
			}
			return setup;
		}

		/// <summary>Where a unit starts: the hex it was given when free, else its side's place for its turn in the list when free, else the free hex nearest that place; the hex is then taken.</summary>
		private static BoardHex Place(BoardHex? given, BoardHex[] places, int index, HashSet<BoardHex> taken)
		{
			BoardHex wanted = given ?? places[Math.Min(index, places.Length - 1)];
			if (!RulesBoard.Contains(wanted) || taken.Contains(wanted))
			{
				BoardHex start = wanted;
				wanted = Enumerable.Range(0, RulesBoard.Width * RulesBoard.Height).Select(n => new BoardHex(n % RulesBoard.Width, n / RulesBoard.Width)).Where(h => !taken.Contains(h)).OrderBy(h => BoardHex.Distance(start, h)).ThenBy(h => h.row).ThenBy(h => h.column).DefaultIfEmpty(start).First();
			}
			taken.Add(wanted);
			return wanted;
		}

		private static FightMember Member(string unit, int level, IReadOnlyDictionary<int, string> picks, BoardHex hex, bool ally, bool player, string given)
		{
			return new FightMember { unit = unit, hex = hex, ally = ally, player = player, skills = SkillsOf(unit, level, picks, given) };
		}

		/// <summary>The skills a unit fights with at a level, in the content in use, as the fight is set up (its own and its level picks: FightLoadouts.SkillsAt, an ability given added), or null when they are its definition's own.</summary>
		private static List<string> SkillsOf(string unit, int level, IReadOnlyDictionary<int, string> picks, string given)
		{
			if (unit == null || !UnityDefinitionsParser.instance.Definitions.TryGetValue(unit, out UnitDefinition definition))
			{
				return null;
			}
			List<string> skills = FightLoadouts.SkillsAt(definition, level, picks, FightLoadouts.Passive);
			if (!string.IsNullOrEmpty(given) && given != definition.defaultSkill && !skills.Contains(given))
			{
				skills.Add(given);
			}
			return skills.SequenceEqual(definition.skills ?? new List<string>()) ? null : skills;
		}

		/// <summary>The unit ids of a unit's levels (from its first, following its next levels, at most FightLoadouts.MostLevel), in the content as read now; the unit alone when it has one level or isn't known.</summary>
		public List<string> LevelChain(string unit)
		{
			List<string> chain = new List<string>();
			ContentCatalogue catalogue = Content?.Catalogue;
			CatalogueUnit found = catalogue?.Unit(unit);
			string id = found == null ? unit : string.IsNullOrEmpty(found.firstLevel) ? found.id : found.firstLevel;
			while (!string.IsNullOrEmpty(id) && chain.Count < FightLoadouts.MostLevel && !chain.Contains(id))
			{
				chain.Add(id);
				id = catalogue?.Unit(id)?.nextLevel;
			}
			if (!chain.Contains(unit))
			{
				chain = new List<string> { unit };
			}
			return chain;
		}

		/// <summary>A unit of the fight (an index) to another of its levels in place (QuickFight.SetLevel), with the skills of that level and its picks (the character's own, an ally's or enemy's as set up; the ability being made kept for the character); null when done, else why not (FightToolRefusals).</summary>
		public string SetLevel(int unit, int level)
		{
			QuickFight fight = Fight;
			FightUnitState state = fight?.Units.FirstOrDefault(u => u.index == unit);
			if (fight == null || fight.Over)
			{
				return FightToolRefusals.Over;
			}
			if (state == null)
			{
				return FightToolRefusals.NoUnit;
			}
			List<string> chain = LevelChain(state.unit);
			if (level < 1 || level > chain.Count)
			{
				return FightToolRefusals.NoLevel;
			}
			if (chain[level - 1] == state.unit)
			{
				return FightToolRefusals.SameLevel;
			}
			(IReadOnlyDictionary<int, string> picks, string given) = unit < memberPicks.Count && unit < fight.Setup.members.Count ? memberPicks[unit] : (null, null);
			List<string> skills;
			using (Content.Use())
			{
				skills = SkillsOf(chain[level - 1], level, picks, given);
			}
			return fight.SetLevel(unit, level, chain[level - 1], skills);
		}

		/// <summary>A unit's level in the fight (an index) and how many it has, read from its unit id now (1 of 1 when it has one level).</summary>
		public (int level, int levels) LevelOf(int unit)
		{
			FightUnitState state = Fight?.Units.FirstOrDefault(u => u.index == unit);
			if (state == null)
			{
				return (1, 1);
			}
			List<string> chain = LevelChain(state.unit);
			return (Math.Max(1, chain.IndexOf(state.unit) + 1), chain.Count);
		}

		/// <summary>A free hex for a unit added to the fight: its side's first place no unit stands on (the player's side's or the enemies'), else the free hex nearest it; null when the board is full.</summary>
		public BoardHex? FreeHex(bool ally)
		{
			QuickFight fight = Fight;
			if (OnBattlefield)
			{
				FightUnitState near = fight?.Units.FirstOrDefault(u => u.ally == ally && !u.dead && !u.gone) ?? fight?.Units.FirstOrDefault(u => !u.dead && !u.gone);
				List<BoardHex> open = fight?.FreeHexes() ?? new List<BoardHex>();
				return open.Count == 0 ? (BoardHex?)null : near == null ? open[0] : open.OrderBy(h => BoardHex.Distance(near.hex, h)).ThenBy(h => h.row).ThenBy(h => h.column).First();
			}
			HashSet<BoardHex> taken = new HashSet<BoardHex>(Rocks);
			taken.UnionWith((fight?.Setup.rocks ?? new List<BoardHex>()));
			taken.UnionWith((fight?.Units ?? new List<FightUnitState>()).Where(u => !u.dead && !u.gone).Select(u => u.hex));
			BoardHex[] places = ally ? SideHexes : EnemyHexes;
			foreach (BoardHex place in places)
			{
				if (!taken.Contains(place))
				{
					return place;
				}
			}
			BoardHex start = places[0];
			List<BoardHex> free = Enumerable.Range(0, RulesBoard.Width * RulesBoard.Height).Select(n => new BoardHex(n % RulesBoard.Width, n / RulesBoard.Width)).Where(h => !taken.Contains(h)).OrderBy(h => BoardHex.Distance(start, h)).ThenBy(h => h.row).ThenBy(h => h.column).ToList();
			return free.Count == 0 ? (BoardHex?)null : free[0];
		}

		/// <summary>Adds a unit (by id: a hero at its first level, with its skills at that level) to the fight on a hex, on the player's side or the enemies' (QuickFight.AddUnit); null when done, else why not.</summary>
		public string AddUnit(string unit, bool ally, BoardHex hex)
		{
			QuickFight fight = Fight;
			if (fight == null || fight.Over)
			{
				return FightToolRefusals.Over;
			}
			List<string> skills;
			using (Content.Use())
			{
				skills = SkillsOf(unit, 1, null, null);
			}
			return fight.AddUnit(unit, skills, ally, hex);
		}

		/// <summary>Puts the fight back at the start of the turn playing now (QuickFight.RestartTurn), the fight played again from the seed and its calls; null when done, else why not.</summary>
		public string RestartTurn()
		{
			QuickFight fight = Fight;
			if (fight == null)
			{
				return FightToolRefusals.Over;
			}
			QuickFight again = fight.RestartTurn(out string refused);
			if (again == null)
			{
				return refused ?? FightToolRefusals.Failed;
			}
			fight.Dispose();
			Fight = again;
			Rewinds++;
			UnityEngine.Debug.Log("STUDIO_QUICKFIGHT the turn started again: " + again.Beats.Count + " beats, round " + again.Round + ", " + again.Calls + " calls played again");
			return null;
		}

		/// <summary>The level picks the character is offered, by level (in the content as read now).</summary>
		public Dictionary<int, List<string>> Choices(string unit)
		{
			using (Content.Use())
			{
				return unit != null && UnityDefinitionsParser.instance.Definitions.TryGetValue(unit, out UnitDefinition definition) ? FightLoadouts.Choices(definition, FightLoadouts.Passive) : new Dictionary<int, List<string>>();
			}
		}

		/// <summary>Takes a game encounter's first room's enemies as the enemies (none: keeps those there were); returns how many.</summary>
		public int UseRoom(string encounter)
		{
			List<string> enemies;
			using (Content.Use())
			{
				enemies = FightLoadouts.RoomEnemies(encounter);
			}
			if (enemies.Count == 0)
			{
				return 0;
			}
			Enemies.Clear();
			Enemies.AddRange(enemies.Take(EnemyHexes.Length).Select(e => QuickFightPick.Of(e)));
			Encounter = encounter;
			return Enemies.Count;
		}

		/// <summary>Reads the content when it isn't read yet (the mods folder with every unsaved change laid over it).</summary>
		public StudioContent Ready()
		{
			if (Content == null)
			{
				Stopwatch watch = Stopwatch.StartNew();
				edits = Edits();
				Content = StudioContent.Load(ModsRoot, edits);
				ReadMs = watch.Elapsed.TotalMilliseconds;
				Stale = false;
				touched.Clear();
			}
			return Content;
		}

		/// <summary>Starts the fight (again) as the session holds it, why given (QuickFightRestarts): the content read again first when something changed, the fight before put away.</summary>
		public QuickFight Start(string why)
		{
			RestartedBecause = null;
			restage = false;
			Ready();
			if (Stale)
			{
				Read();
			}
			Fight?.Dispose();
			Fight = QuickFight.Start(Content.Set, Setup());
			if (OnBattlefield)
			{
				foreach (KeyValuePair<int, bool> played in ByHand)
				{
					Fight.PlayByHand(played.Key, played.Value);
				}
			}
			Started = why;
			Starts++;
			UnityEngine.Debug.Log("STUDIO_QUICKFIGHT started (" + why + ", seed " + Seed + "): " + PlayerUnit + " and " + Allies.Count + " allies against " + string.Join(", ", Enemies.Select(e => e.Unit)) + "; " + Fight.State + (Fight.Problems.Count > 0 ? ", problems " + string.Join("; ", Fight.Problems.Select(p => p.code + " " + p.value)) : ""));
			Restarted?.Invoke();
			return Fight;
		}

		/// <summary>Takes what changed since the fight started, as the page shows again: a stage's new setup starts the fight again (QuickFightRestarts.Edited); a change made in the program is applied in place when it can be (Refresh).</summary>
		public void ApplyChanges()
		{
			if (restage)
			{
				Start(QuickFightRestarts.Edited);
				return;
			}
			Refresh(0);
		}

		/// <summary>When something changed (Stale) and a moment has passed since the last change, reads the content again and, when what the fight is played with really changed (not only a screen closing on files as they are saved), applies it to the fight in place, or restarts the fight with the same seed when it can't be (Apply); returns whether it did either.</summary>
		public bool Refresh(double quietSeconds = 0.4)
		{
			if (!Stale || sinceChange.Elapsed.TotalSeconds < quietSeconds || Content == null)
			{
				return false;
			}
			if (!Read())
			{
				return false;
			}
			Apply();
			return true;
		}

		/// <summary>Applies the content read again to the fight in place (QuickFight.Refresh: its units keep their damage and get the new stats, abilities and looks), else starts it again with the same seed (QuickFightRestarts.Edited), keeping why (RestartedBecause: its board or units changed, or it was over).</summary>
		private void Apply()
		{
			string why;
			try
			{
				why = Fight == null ? FightRefreshes.Over : Fight.Refresh(Content.Set, Setup());
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("STUDIO_QUICKFIGHT the change couldn't be applied in place: " + exception);
				why = FightRefreshes.Over;
			}
			if (why == null)
			{
				Refreshes++;
				UnityEngine.Debug.Log("STUDIO_QUICKFIGHT changed in place (" + Refreshes + "): " + string.Join(", ", (Fight.Beats.LastOrDefault()?.events ?? new List<FightEvent>()).Where(e => e.kind == FightEventKinds.Changed).Select(e => e.unit.ToString(System.Globalization.CultureInfo.InvariantCulture))) + "; reading took " + ReadMs.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " ms");
				return;
			}
			Start(QuickFightRestarts.Edited);
			RestartedBecause = why;
		}

		/// <summary>Reads the content again with the files that changed since (the unsaved ones that changed, those saved, art rewritten; an unsaved file that comes or goes counts only when it differs from the file saved); whether any did.</summary>
		private bool Read()
		{
			Stopwatch watch = Stopwatch.StartNew();
			Dictionary<string, string> now = Edits();
			HashSet<string> changed = new HashSet<string>(touched, StringComparer.Ordinal);
			foreach (KeyValuePair<string, string> file in now)
			{
				if (edits.TryGetValue(file.Key, out string was) ? was != file.Value : file.Value != Saved(file.Key))
				{
					changed.Add(file.Key);
				}
			}
			changed.UnionWith(edits.Where(e => !now.ContainsKey(e.Key) && e.Value != Saved(e.Key)).Select(e => e.Key));
			edits = now;
			if (changed.Count > 0)
			{
				Content.Reload(changed, edits);
			}
			ReadMs = watch.Elapsed.TotalMilliseconds;
			Stale = false;
			touched.Clear();
			return changed.Count > 0;
		}

		/// <summary>A file's text as saved, or null when there is none.</summary>
		private static string Saved(string path)
		{
			try
			{
				return File.Exists(path) ? File.ReadAllText(path) : null;
			}
			catch (IOException)
			{
				return null;
			}
		}

		/// <summary>Every unsaved file open in the program for the mods folder's mods, as saving would write them (full path to text), from each thing open (LiveSources: workbench characters, the ability screen); a thing that can't say is passed over with a warning.</summary>
		public Dictionary<string, string> Edits()
		{
			Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.Ordinal);
			if (ModsRoot == null || !Directory.Exists(ModsRoot))
			{
				return files;
			}
			foreach (StudioMod mod in StudioMods.In(ModsRoot))
			{
				foreach (ILiveSource source in LiveSources.Of(mod.Root))
				{
					try
					{
						LiveFiles rendered = source.Render();
						if (rendered == null)
						{
							continue;
						}
						foreach (KeyValuePair<string, string> file in rendered.Files)
						{
							files[Path.GetFullPath(Path.Combine(mod.Root, file.Key.Replace('/', Path.DirectorySeparatorChar)))] = file.Value;
						}
					}
					catch (Exception exception)
					{
						UnityEngine.Debug.LogWarning("STUDIO_QUICKFIGHT the unsaved files of " + source + " can't be rendered: " + exception.Message);
					}
				}
			}
			foreach (KeyValuePair<string, string> file in Unsaved)
			{
				files[Path.GetFullPath(file.Key)] = file.Value;
			}
			return files;
		}

		private bool Mine(string modRoot)
		{
			if (ModsRoot == null || string.IsNullOrEmpty(modRoot))
			{
				return false;
			}
			string key = LiveChanges.Key(modRoot);
			return key.StartsWith(ModsRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal);
		}

		private void OnChanged(string modRoot)
		{
			if (Mine(modRoot))
			{
				Stale = true;
				sinceChange.Restart();
			}
		}

		private void OnSaved(string modRoot, IReadOnlyList<string> paths)
		{
			if (Mine(modRoot))
			{
				touched.UnionWith(paths.Select(Path.GetFullPath));
				Stale = true;
				sinceChange.Restart();
			}
		}

		/// <summary>Puts the fight away and stops listening for changes.</summary>
		public void Dispose()
		{
			LiveSources.Changed -= OnChanged;
			LiveSources.Saved -= OnSaved;
			LiveSources.Touched -= OnSaved;
			Fight?.Dispose();
			Fight = null;
			if (last == this)
			{
				last = null;
			}
		}
	}
}
