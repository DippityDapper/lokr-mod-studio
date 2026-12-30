using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What a quick fight's units fight with and against, read from the content in use: a hero's skills at a level with its level picks (as the game gives a hero its skills when it levels up, Hero.UpdateSkills), and the enemies of a game encounter's first room (its battlefield's spawns, the game's battlefields' bundle loaded the first time in the variant its file names, else the first, and its file's own spawns arriving at the start).</summary>
	public static class FightLoadouts
	{
		/// <summary>The highest level a hero reaches.</summary>
		public const int MostLevel = 3;

		/// <summary>The game's bundle of battlefields (their spawns), loaded when an encounter's room is first asked for.</summary>
		public const string TemplatesBundle = "templates";

		/// <summary>The most enemies a room gives a quick fight.</summary>
		public const int MostRoomEnemies = 7;

		/// <summary>The level picks a unit is offered at levels 1 to 3, by level: none for a unit without a skill progression or at a level its own active skills already fill (a hero's own first skills come before its picks: Hero.UpdateSkills starts picking after them).</summary>
		public static Dictionary<int, List<string>> Choices(UnitDefinition definition, Func<string, bool> passive)
		{
			Dictionary<int, List<string>> choices = new Dictionary<int, List<string>>();
			if (definition?.skillProgression == null || definition.skillProgression.Count == 0)
			{
				return choices;
			}
			int own = (definition.skills ?? new List<string>()).Count(s => !string.IsNullOrEmpty(s) && !passive(s));
			for (int level = own + 1; level <= MostLevel; level++)
			{
				if (definition.skillProgression.TryGetValue(level, out List<string> offered) && offered != null && offered.Any(s => !string.IsNullOrEmpty(s)))
				{
					choices[level] = offered.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
				}
			}
			return choices;
		}

		/// <summary>The skills a unit fights with at a level (1 to 3): its own, and a pick for each level its progression offers one at up to that level (the one asked for in picks when it is offered there, else the first offered).</summary>
		public static List<string> SkillsAt(UnitDefinition definition, int level, IReadOnlyDictionary<int, string> picks, Func<string, bool> passive)
		{
			List<string> skills = (definition?.skills ?? new List<string>()).Where(s => !string.IsNullOrEmpty(s)).ToList();
			foreach (KeyValuePair<int, List<string>> offered in Choices(definition, passive).Where(c => c.Key <= level).OrderBy(c => c.Key))
			{
				string picked = picks != null && picks.TryGetValue(offered.Key, out string asked) && offered.Value.Contains(asked) ? asked : offered.Value[0];
				if (!skills.Contains(picked))
				{
					skills.Add(picked);
				}
			}
			return skills;
		}

		/// <summary>Whether an ability is a passive trait, in the content in use.</summary>
		public static bool Passive(string ability)
		{
			return ability != null && AbilitiesDefinitions.instance.abilities.TryGetValue(ability, out Ability found) && found.AbilityBehavior.HasFlag(AbilityBehavior.PASSIVE);
		}

		/// <summary>The enemies of an encounter's first room as unit ids, in the content in use (at most MostRoomEnemies): the battlefield's enemy spawns (not the cinematic ones, those kept out of quests or for raised darkness), in the variant the encounter's file names (else the first), and the file's own spawns on the bad side that arrive at the start (of its first spawn group when it has groups); empty for an encounter without a battlefield.</summary>
		public static List<string> RoomEnemies(string encounter)
		{
			List<string> enemies = new List<string>();
			if (string.IsNullOrEmpty(encounter))
			{
				return enemies;
			}
			GameBundles.Ensure();
			AssetBundleManager.LoadAssetBundle(TemplatesBundle);
			EncounterTemplate template = EncounterSession.Template(encounter);
			if (template == null || template.encounterDefinitions.Count == 0)
			{
				return enemies;
			}
			JSONNode file = EncounterJsonLoader.Read(encounter);
			EncounterDefinition variant = template.encounterDefinitions[0];
			if (file != null && file.HasKey("variant") && file["variant"].IsString)
			{
				variant = template.encounterDefinitions.FirstOrDefault(d => d.name == file["variant"].Value) ?? variant;
			}
			IDictionary<string, UnitDefinition> definitions = UnityDefinitionsParser.instance.Definitions;
			foreach (SpawnUnitData spawn in variant.encounterData.spawnDataEnemies)
			{
				if (spawn?.config == null || string.IsNullOrEmpty(spawn.unitId) || !definitions.ContainsKey(spawn.unitId))
				{
					continue;
				}
				bool bad = spawn.config.GetEnum<UnitGroup>("unitGroup", null) == UnitGroup.BadSide;
				bool cinematic = spawn.config.GetBool("isCinematic", null) ?? false;
				bool kept = spawn.config.GetBool("notInQuest", null) == true || spawn.config.GetInt("variant-darkness-min", null, 0) > 0;
				if (bad && !cinematic && !kept)
				{
					enemies.Add(spawn.unitId);
				}
			}
			if (file != null && file.HasKey("spawns"))
			{
				try
				{
					List<EncounterSpawn> spawns = EncounterSpawn.ParseList(file["spawns"]);
					string firstGroup = spawns.FirstOrDefault(s => s.Group != null)?.Group.Name;
					foreach (EncounterSpawn spawn in spawns.Where(s => s.AtStart && !s.Decorative && s.Side == UnitGroup.BadSide && (s.Group == null || s.Group.Name == firstGroup)))
					{
						if (definitions.ContainsKey(spawn.UnitId))
						{
							enemies.Add(spawn.UnitId);
						}
					}
				}
				catch (FormatException exception)
				{
					Debug.LogWarning("STUDIO_QUICKFIGHT the spawns of " + encounter + " can't be read: " + exception.Message);
				}
			}
			return enemies.Take(MostRoomEnemies).ToList();
		}
	}
}
