using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;

namespace Lokr.Studio
{
	/// <summary>A skill a party member can be given at a level: its id, its name (the game's or the mod's words, else its id), its icon (or null) and the folder of the mod it comes from (null: the game's), where a picture of the mod's own for its icon is.</summary>
	public sealed class PlayTestSkill
	{
		public string Id;

		public string Name;

		public string Icon;

		public string ModRoot;
	}

	/// <summary>A unit a play test's party can take: its id (its first level's), its name, the mod it comes from (null: the game's), whether it is a hero, how many levels it plays (1 to PlayTestMember.MostLevel) and the skills it is offered at each, as the game gives a hero its skills (the kit's HeroLoadout, moved into the game): at a level its own active skill in that place when it has one, then its skill progression's choices there; the first is the game's default. A unit without a skill progression plays its own skills (no choices).</summary>
	public sealed class PlayTestUnit
	{
		public string Id;

		public string Name;

		public string Mod;

		public bool Hero;

		public int Levels = 1;

		/// <summary>The skills offered at each level, from level 1 (each list empty when none).</summary>
		public List<List<PlayTestSkill>> Choices = new List<List<PlayTestSkill>>();

		/// <summary>Whether it is offered skills at any level.</summary>
		public bool HasPicks => Choices.Any(c => c.Count > 0);

		/// <summary>The skills offered at a level (from 1; none past its choices).</summary>
		public IReadOnlyList<PlayTestSkill> ChoicesAt(int level)
		{
			return level >= 1 && level <= Choices.Count ? Choices[level - 1] : (IReadOnlyList<PlayTestSkill>)new PlayTestSkill[0];
		}
	}

	/// <summary>What a play test can be made of, read once from a content (the game's with a mods folder's) when the dialog opens: the encounters (the catalogue's), the units a party takes (the mods' characters at their first level, then the game's heroes, each by name) with their levels and skill choices; and how a setup becomes the link's request (levels kept within the unit's, each level's pick the one chosen when still offered, else the game's default).</summary>
	public sealed class PlayTestChoices
	{
		/// <summary>The encounter a new setup plays when the game has it.</summary>
		public const string DefaultEncounter = "combat_caveWolves";

		/// <summary>The game hero a new setup's party has.</summary>
		public const string DefaultHero = WorkbenchSession.Gerald;

		/// <summary>Choices made of these encounters and units, with the mods' names by id (tests make their own).</summary>
		public PlayTestChoices(IEnumerable<CatalogueEncounter> encounters, IEnumerable<PlayTestUnit> units, IReadOnlyDictionary<string, string> modNames = null)
		{
			Encounters = (encounters ?? Enumerable.Empty<CatalogueEncounter>()).ToList();
			Units = (units ?? Enumerable.Empty<PlayTestUnit>()).ToList();
			ModNames = modNames ?? new Dictionary<string, string>();
		}

		/// <summary>The encounters, by id.</summary>
		public List<CatalogueEncounter> Encounters { get; }

		/// <summary>The units a party takes: the mods' first, then the game's heroes, each by name.</summary>
		public List<PlayTestUnit> Units { get; }

		/// <summary>The mods' names (their mod.json's) by id.</summary>
		public IReadOnlyDictionary<string, string> ModNames { get; }

		/// <summary>The content they were read from (null when made by hand), which names an encounter's enemies.</summary>
		public StudioContent Content { get; private set; }

		/// <summary>How long reading them took, in milliseconds (0 when made by hand).</summary>
		public double ReadMs { get; private set; }

		/// <summary>The most a party holds: the game's (team management allows four).</summary>
		public static int MostInParty => Ironhide.Legends.Model.Game.Simulation.RandomRunDecisions.MaxParty;

		/// <summary>A unit by id, or null.</summary>
		public PlayTestUnit Unit(string id)
		{
			return Units.FirstOrDefault(u => u.Id == id);
		}

		/// <summary>A mod's name by its id (the id itself when it isn't known).</summary>
		public string ModName(string id)
		{
			return id != null && ModNames.TryGetValue(id, out string name) && !string.IsNullOrEmpty(name) ? name : id;
		}

		/// <summary>An encounter by id, or null.</summary>
		public CatalogueEncounter Encounter(string id)
		{
			return Encounters.FirstOrDefault(e => e.id == id);
		}

		/// <summary>The choices of a mods folder's content (null: the game's alone), read now, with what is open and unsaved in the program read as it is (LiveSources.UnsavedIn: a hero made on the workbench and only sent live is one to play).</summary>
		public static PlayTestChoices Load(string modsRoot)
		{
			Stopwatch watch = Stopwatch.StartNew();
			PlayTestChoices choices = From(StudioContent.Load(modsRoot, LiveSources.UnsavedIn(modsRoot)));
			choices.ReadMs = watch.Elapsed.TotalMilliseconds;
			UnityEngine.Debug.Log("STUDIO_PLAYTEST choices of " + (modsRoot ?? "the game") + ": " + choices.Encounters.Count + " encounters, " + choices.Units.Count + " units, read in " + choices.ReadMs.ToString("F0") + " ms");
			return choices;
		}

		/// <summary>The choices of a content: its catalogue's encounters, its mods' names, and its mods' characters and game heroes at their first level (the workbench's previews and the base units Base and Hero left out) with their skills by level.</summary>
		public static PlayTestChoices From(StudioContent content)
		{
			ContentCatalogue catalogue = content.Catalogue;
			Dictionary<string, CatalogueAbility> abilities = catalogue.Abilities.GroupBy(a => a.id).ToDictionary(g => g.Key, g => g.First());
			List<CatalogueUnit> wanted = catalogue.Units.Where(u => u.firstLevel == u.id && !WorkbenchPreview.IsPreview(u.id) && u.id != "Base" && u.id != "Hero" && (u.mod != null || u.hero)).ToList();
			List<PlayTestUnit> units = new List<PlayTestUnit>();
			Dictionary<PlayTestUnit, List<List<string>>> skills = new Dictionary<PlayTestUnit, List<List<string>>>();
			using (content.Use())
			{
				IDictionary<string, UnitDefinition> definitions = UnityDefinitionsParser.instance.Definitions;
				Dictionary<string, Ability> known = AbilitiesDefinitions.instance.abilities;
				foreach (CatalogueUnit unit in wanted)
				{
					PlayTestUnit made = new PlayTestUnit
					{
						Id = unit.id,
						Mod = unit.mod,
						Hero = unit.hero,
						Levels = Math.Max(1, Math.Min(PlayTestMember.MostLevel, unit.levels))
					};
					definitions.TryGetValue(unit.id, out UnitDefinition definition);
					skills[made] = SkillsByLevel(definition, id => known.TryGetValue(id ?? "", out Ability ability) && ability.AbilityBehavior.HasFlag(AbilityBehavior.PASSIVE));
					units.Add(made);
				}
			}
			Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.Ordinal);
			Dictionary<string, string> roots = new Dictionary<string, string>(StringComparer.Ordinal);
			if (content.ModsRoot != null)
			{
				foreach (StudioMod mod in StudioMods.In(content.ModsRoot))
				{
					names[mod.Id] = mod.Name;
					roots[mod.Id] = mod.Root;
				}
			}
			foreach (PlayTestUnit unit in units)
			{
				unit.Name = catalogue.Text(catalogue.Unit(unit.Id)?.nameKey) ?? unit.Id;
				unit.Choices = skills[unit].Select(level => level.Select(id => Skill(catalogue, abilities, roots, id)).ToList()).ToList();
			}
			List<PlayTestUnit> ordered = units.OrderBy(u => u.Mod == null ? 1 : 0).ThenBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(u => u.Id, StringComparer.Ordinal).ToList();
			return new PlayTestChoices(catalogue.Encounters, ordered, names) { Content = content };
		}

		/// <summary>The skills a unit is offered at levels 1 to PlayTestMember.MostLevel, as the game gives a hero its skills (Hero.UpdateSkills, the kit's HeroLoadout): at a level, its own active skill in that place when it has one, then its skill progression's choices there (each once); none at any level for a unit without a skill progression.</summary>
		public static List<List<string>> SkillsByLevel(UnitDefinition definition, Func<string, bool> passive)
		{
			List<List<string>> levels = new List<List<string>>();
			bool picks = definition?.skillProgression != null && definition.skillProgression.Count > 0;
			List<string> own = picks ? (definition.skills ?? new List<string>()).Where(s => !string.IsNullOrEmpty(s) && !passive(s)).ToList() : new List<string>();
			for (int level = 1; level <= PlayTestMember.MostLevel; level++)
			{
				List<string> offered = new List<string>();
				if (picks)
				{
					if (level <= own.Count)
					{
						offered.Add(own[level - 1]);
					}
					if (definition.skillProgression.TryGetValue(level, out List<string> choices) && choices != null)
					{
						offered.AddRange(choices.Where(c => !string.IsNullOrEmpty(c) && !offered.Contains(c)));
					}
				}
				levels.Add(offered);
			}
			return levels;
		}

		/// <summary>A new setup: the default encounter (else the first of the game's), and a party of the mods' first character (when there is one) with the default hero (else the first hero), each at level 1.</summary>
		public PlayTestSetup Fresh()
		{
			PlayTestSetup setup = new PlayTestSetup { Encounter = Encounter(DefaultEncounter)?.id ?? Encounters.FirstOrDefault(e => e.mod == null)?.id ?? Encounters.FirstOrDefault()?.id };
			PlayTestUnit character = Units.FirstOrDefault(u => u.Mod != null);
			PlayTestUnit hero = Unit(DefaultHero) ?? Units.FirstOrDefault(u => u.Mod == null && u.Hero);
			foreach (PlayTestUnit unit in new[] { character, hero }.Where(u => u != null))
			{
				setup.Party.Add(new PlayTestMember { Unit = unit.Id, Level = 1 });
			}
			return setup;
		}

		/// <summary>The skill a member plays at a level: the one picked when its unit is still offered it there, else the game's default (its first choice; null when it is offered none); for a unit these choices don't know, the one picked as it is.</summary>
		public string PickAt(PlayTestMember member, int level)
		{
			string picked = member.PickAt(level);
			PlayTestUnit unit = Unit(member.Unit);
			if (unit == null)
			{
				return picked;
			}
			IReadOnlyList<PlayTestSkill> offered = unit.ChoicesAt(level);
			return offered.Any(s => s.Id == picked) ? picked : offered.FirstOrDefault()?.Id;
		}

		/// <summary>The level a member plays at: its own, kept within 1 and its unit's levels (PlayTestMember.MostLevel for a unit these choices don't know).</summary>
		public int LevelOf(PlayTestMember member)
		{
			int most = Unit(member.Unit)?.Levels ?? PlayTestMember.MostLevel;
			return Math.Max(1, Math.Min(most, member.Level));
		}

		/// <summary>The link's request for a setup: its encounter and seed, and each member at its level (LevelOf) with the skill it plays at each level up to it (PickAt; levels with none left out).</summary>
		public PlayTestRequest Request(PlayTestSetup setup)
		{
			PlayTestRequest request = new PlayTestRequest { Encounter = setup.Encounter, Seed = setup.Seed };
			foreach (PlayTestMember member in setup.Party.Where(m => !string.IsNullOrEmpty(m.Unit)))
			{
				PlayTestMember sent = new PlayTestMember { Unit = member.Unit, Level = LevelOf(member) };
				for (int level = 1; level <= sent.Level; level++)
				{
					sent.Pick(level, PickAt(member, level));
				}
				request.Party.Add(sent);
			}
			return request;
		}

		/// <summary>A skill as the dialog shows it: its id, name and icon from the catalogue, and the folder of its mod (roots: each mod's folder by its id).</summary>
		private static PlayTestSkill Skill(ContentCatalogue catalogue, Dictionary<string, CatalogueAbility> abilities, Dictionary<string, string> roots, string id)
		{
			abilities.TryGetValue(id, out CatalogueAbility ability);
			string root = ability?.mod != null && roots.TryGetValue(ability.mod, out string folder) ? folder : null;
			return new PlayTestSkill { Id = id, Name = (ability == null ? null : catalogue.Text(ability.nameKey)) ?? id, Icon = ability?.icon, ModRoot = root };
		}
	}
}
