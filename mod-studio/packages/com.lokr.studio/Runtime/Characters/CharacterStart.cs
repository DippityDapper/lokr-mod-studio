using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Characters
{
	/// <summary>What a game unit mainly does in a fight, judged from its basic attack, its armor and its abilities: holds the front line, hits up close, shoots from afar, casts spells over an area, helps its side (heals, shields), or calls others to fight beside it.</summary>
	public enum StartRole
	{
		Tough,
		Melee,
		Ranged,
		Caster,
		Healer,
		Summoner
	}

	/// <summary>Which of the game's units a start is: one of its heroes, an everyday enemy, a boss (from a boss fight), one of the arena's elites, or the tutorial's.</summary>
	public enum StartKind
	{
		Hero,
		Enemy,
		Boss,
		Elite,
		Tutorial
	}

	/// <summary>A game unit a new character can start from: its first level's unit id, whether it is one of the game's heroes and which kind of unit it is, its name key, its role, its first level's main stats, its levels, its basic attack and other abilities, its body and (for an enemy) the family file it comes from.</summary>
	public sealed class StartChoice
	{
		public string UnitId;

		public bool Hero;

		public StartKind Kind;

		public string NameKey;

		public StartRole Role;

		public double Health;

		public double Armor;

		public double Damage;

		public double Move;

		public double Range;

		public bool Ranged;

		public int Levels;

		public string BasicAttack;

		public List<string> Abilities = new List<string>();

		public string Model;

		public string Rig;

		public string Family;
	}

	/// <summary>Starting a new character from one of the game's units ("Start from a game hero", design C): the units offered (the game's heroes in the roster's order, then every enemy of its families: everyday ones, bosses, the arena's elites and the tutorial's), what each is like (StartChoice), and the new character itself (a copy of the unit's levels as the mod's own, a hero on the roster or an enemy, CharacterFiles.FromGameHero underneath).</summary>
	public static class CharacterStart
	{
		/// <summary>Words in an enemy family's file name marking units that aren't the game's content (work in progress, the developers' own): its enemies aren't offered.</summary>
		public static readonly IReadOnlyList<string> NotOffered = new[] { "WIP", "DevOnly" };

		/// <summary>The kind of an enemy by the words in its family file's name: a boss fight's, the arena's elites, the tutorial's, else an everyday enemy.</summary>
		public static StartKind KindOf(string family)
		{
			family = family ?? "";
			if (family.IndexOf("BossFight", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return StartKind.Boss;
			}
			if (family.IndexOf("Arena", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return StartKind.Elite;
			}
			return family.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0 ? StartKind.Tutorial : StartKind.Enemy;
		}

		/// <summary>The units a new character can start from: the game's heroes (roster order, legends first), then every enemy by family (everyday ones, bosses, the arena's elites, the tutorial's: those with a body and health that aren't another's later level).</summary>
		public static List<StartChoice> Choices(ICharacterSource source)
		{
			List<StartChoice> choices = new List<StartChoice>();
			if (source == null)
			{
				return choices;
			}
			CharacterChain chain = new CharacterChain(null, source);
			foreach (string hero in source.Heroes)
			{
				StartChoice choice = Describe(source, chain, hero, true);
				if (choice != null)
				{
					choices.Add(choice);
				}
			}
			HashSet<string> laterLevels = new HashSet<string>(source.Enemies.Select(e => source.Unit(e)?.Next).Where(n => !string.IsNullOrEmpty(n)), StringComparer.Ordinal);
			HashSet<string> offered = new HashSet<string>(choices.Select(c => c.UnitId), StringComparer.Ordinal);
			foreach (string enemy in source.Enemies.Distinct())
			{
				string family = FamilyOf(source, enemy);
				if (laterLevels.Contains(enemy) || offered.Contains(enemy) || NotOffered.Any(s => family.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0))
				{
					continue;
				}
				StartChoice choice = Describe(source, chain, enemy, false);
				if (choice == null || choice.Health <= 0)
				{
					continue;
				}
				offered.Add(enemy);
				choices.Add(choice);
			}
			return choices;
		}

		/// <summary>What a game unit is like as a start (null when the game has no such unit, or it has no body).</summary>
		public static StartChoice Describe(ICharacterSource source, string unitId, bool hero)
		{
			return source == null ? null : Describe(source, new CharacterChain(null, source), unitId, hero);
		}

		private static StartChoice Describe(ICharacterSource source, CharacterChain chain, string unitId, bool hero)
		{
			if (source.Unit(unitId) == null || chain.FieldText(unitId, "Model") == null)
			{
				return null;
			}
			StartChoice choice = new StartChoice
			{
				UnitId = unitId,
				Hero = hero,
				NameKey = chain.FieldText(unitId, "Name"),
				Health = chain.Stat(unitId, CharacterStats.Health) ?? 0,
				Armor = chain.Stat(unitId, CharacterStats.Armor) ?? 0,
				Damage = chain.Stat(unitId, CharacterStats.Damage) ?? 0,
				Move = chain.Stat(unitId, CharacterStats.Move) ?? 0,
				Range = chain.Stat(unitId, CharacterStats.Range) ?? 0,
				Levels = Math.Max(1, chain.Levels(unitId).Count),
				BasicAttack = chain.FieldText(unitId, "defaultSkill"),
				Model = chain.FieldText(unitId, "Model"),
				Rig = chain.FieldText(unitId, "MetaExo"),
				Family = hero ? null : FamilyOf(source, unitId)
			};
			choice.Kind = hero ? StartKind.Hero : KindOf(choice.Family);
			choice.Abilities = AbilitiesOf(chain, unitId);
			choice.Ranged = CharacterMoves.Ranged(choice.BasicAttack, source.AbilityBehavior);
			choice.Role = RoleOf(choice, source.AbilityBehavior);
			return choice;
		}

		/// <summary>A unit's abilities beyond its basic attack: its skills (the AI's moves aside), then its level picks, each once.</summary>
		private static List<string> AbilitiesOf(CharacterChain chain, string unitId)
		{
			List<string> abilities = (chain.Names(unitId, "skills") ?? new List<string>()).Where(s => !CharacterMoves.IsMove(s)).ToList();
			JSONNode progression = chain.Field(unitId, "skillProgression");
			if (!CharacterJson.Missing(progression) && progression.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> level in progression.Linq.OrderBy(l => l.Key, StringComparer.Ordinal))
				{
					abilities.AddRange(CharacterChain.Names(level.Value) ?? new List<string>());
				}
			}
			return abilities.Where(a => !string.IsNullOrEmpty(a)).Distinct().ToList();
		}

		/// <summary>A unit's role from what its abilities and stats say: calls others to fight (an ability named for summoning), helps its side (two abilities or more named for healing), casts over an area (a ranged basic attack and two area abilities or more), shoots (a ranged basic attack), holds the line (armor of 4 or more up close), else hits up close.</summary>
		public static StartRole RoleOf(StartChoice choice, Func<string, string> behaviorOf)
		{
			if (choice.Abilities.Any(a => a.IndexOf("summon", StringComparison.OrdinalIgnoreCase) >= 0))
			{
				return StartRole.Summoner;
			}
			if (choice.Abilities.Count(a => a.IndexOf("heal", StringComparison.OrdinalIgnoreCase) >= 0) >= 2)
			{
				return StartRole.Healer;
			}
			if (choice.Ranged)
			{
				return choice.Abilities.Count(a => (behaviorOf?.Invoke(a) ?? "").Contains("AOE")) >= 2 ? StartRole.Caster : StartRole.Ranged;
			}
			return choice.Armor >= 4 ? StartRole.Tough : StartRole.Melee;
		}

		/// <summary>The family an enemy comes from: its unit file's name (EnemiesDefinitions_Orcs), or "" when not known.</summary>
		public static string FamilyOf(ICharacterSource source, string unitId)
		{
			string path = source?.Unit(unitId)?.File?.Path;
			return string.IsNullOrEmpty(path) ? "" : Path.GetFileNameWithoutExtension(path);
		}

		/// <summary>A new character in a mod started from a game unit (its first level's unit id), not saved yet: the unit's levels copied as its own (CharacterFiles.FromGameHero), a hero on the roster where the game's hero is, an enemy (a unit not of the game's heroes) off the roster with no level picks; its id made from its English name; StartedFrom names the unit. Null when the game has no such unit.</summary>
		public static CharacterDraft FromGameUnit(string modRoot, ICharacterSource source, string unitId, string englishName)
		{
			CharacterDraft draft = CharacterFiles.FromGameHero(modRoot, source, unitId, englishName);
			if (draft == null)
			{
				return null;
			}
			if (!IsHero(source, unitId))
			{
				draft.Kind = CharacterKind.Enemy;
				draft.Roster.OnRoster = false;
				draft.Roster.Legend = false;
				draft.Picks.ForEach(p => p.Clear());
			}
			return draft;
		}

		/// <summary>Whether a game unit is one of the game's heroes (on its roster, or a level of one, or inheriting its Hero).</summary>
		public static bool IsHero(ICharacterSource source, string unitId)
		{
			if (source == null || unitId == null)
			{
				return false;
			}
			CharacterChain chain = new CharacterChain(null, source);
			return source.Heroes.Contains(unitId) || source.Heroes.Any(h => chain.Levels(h).Contains(unitId)) || chain.Ancestry(unitId).Any(u => u.Id == "Hero");
		}

		/// <summary>A game unit's name in English (the game's text of its name key), or its id.</summary>
		public static string NameOf(ICharacterSource source, string unitId)
		{
			if (source == null || unitId == null)
			{
				return unitId;
			}
			string key = new CharacterChain(null, source).FieldText(unitId, "Name");
			return (key == null ? null : source.Text(CharacterIds.NameText(key), CharacterText.English)) ?? unitId;
		}
	}
}
