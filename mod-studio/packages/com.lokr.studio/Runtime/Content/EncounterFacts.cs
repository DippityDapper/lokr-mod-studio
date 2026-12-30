using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Units;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>An encounter as a picker shows it (the game has no names for them): its readable name (EncounterWords.Readable), where it comes from (the adventure whose package holds a game encounter, by the adventure's name in the game's text, or the mod a mod's comes from) and the enemies a test fight of it meets in its first room, counted ("Wulf ×5, Warg ×2", by their names in the content's text; a range for those a chance decides); the adventures read once a session, each encounter's enemies once a content.</summary>
	public static class EncounterFacts
	{
		private static Dictionary<string, string> adventures;

		private static readonly Dictionary<string, string> enemies = new Dictionary<string, string>(StringComparer.Ordinal);

		private static StudioContent enemiesOf;

		/// <summary>An encounter's readable name.</summary>
		public static string Name(string encounter)
		{
			return GameNames.Encounter(encounter);
		}

		/// <summary>The adventure (its id) whose content package holds a game encounter's file ("forest" for a file in packages/forest/... or packages/forest/fauna/...), or null for one outside an adventure's package (the arena's, the test fights').</summary>
		public static string AdventureOf(string encounter)
		{
			if (encounter == null)
			{
				return null;
			}
			if (adventures == null)
			{
				adventures = new Dictionary<string, string>(StringComparer.Ordinal);
				try
				{
					foreach (string package in ContentPackages.Core)
					{
						string first = package.Split('/')[0];
						foreach (TextAsset file in Resources.LoadAll<TextAsset>(ContentPackages.Root + "/" + package + "/encounters"))
						{
							if (!adventures.ContainsKey(file.name))
							{
								adventures[file.name] = first;
							}
						}
					}
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_ENCOUNTERS couldn't read which adventure holds each encounter: " + exception.Message);
				}
			}
			return adventures.TryGetValue(encounter, out string adventure) ? adventure : null;
		}

		/// <summary>Where an encounter comes from, in words: a mod's ("from Swamp Test"), a game encounter of an adventure (its name as the atlas shows it, when the catalogue knows the adventure: "Krum'Thak's Dominion"), else the game's.</summary>
		public static string Where(CatalogueEncounter encounter, ContentCatalogue catalogue, Func<string, string> modName)
		{
			if (encounter == null)
			{
				return null;
			}
			if (encounter.mod != null)
			{
				return StudioText.Get("playtest.encounter_mod", ("mod", modName?.Invoke(encounter.mod) ?? catalogue?.ModName(encounter.mod) ?? encounter.mod));
			}
			string adventure = AdventureOf(encounter.id);
			CatalogueAdventure known = adventure == null || catalogue == null ? null : catalogue.Adventures.FirstOrDefault(a => a.id == adventure);
			string name = known == null ? null : catalogue.Text(known.nameKey);
			return name == null ? StudioText.Get("playtest.encounter_game") : StudioText.Get("playtest.encounter_adventure", ("adventure", name));
		}

		/// <summary>The enemies of an encounter's first room in words, counted in the order they first come ("Wulf ×5, Warg ×2"), named from a content's text; null when it has none to tell (no battlefield, a mod's own board) or they can't be read; read once a content.</summary>
		public static string Enemies(string encounter, StudioContent content)
		{
			if (string.IsNullOrEmpty(encounter) || content == null)
			{
				return null;
			}
			if (enemiesOf != content)
			{
				enemies.Clear();
				enemiesOf = content;
			}
			if (enemies.TryGetValue(encounter, out string known))
			{
				return known;
			}
			string words = null;
			try
			{
				List<string> sure;
				List<string> maybe;
				using (content.Use())
				{
					RoomEnemies(encounter, out sure, out maybe);
				}
				words = Counted(sure, maybe, id => content.Catalogue.Text(content.Catalogue.Unit(id)?.nameKey) ?? GameNames.Unit(id, null) ?? id);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ENCOUNTERS the enemies of " + encounter + " can't be read: " + exception.Message);
			}
			enemies[encounter] = words;
			return words;
		}

		/// <summary>Unit ids in words, each name once with how many there are, in the order they first come ("Wulf ×5, Warg ×2"; one alone without a count), or null for none.</summary>
		public static string Counted(IEnumerable<string> ids, Func<string, string> name)
		{
			return Counted(ids, null, name);
		}

		/// <summary>Unit ids in words, each name once with how many there are, in the order they first come: those sure to come counted ("Wulf ×5"; one alone without a count), those that may come (a chance) as a range ("Warg ×1–3"); null for none.</summary>
		public static string Counted(IEnumerable<string> sure, IEnumerable<string> maybe, Func<string, string> name)
		{
			List<(string name, int least, int most)> counted = new List<(string, int, int)>();
			void Add(string id, bool certain)
			{
				string named = name(id) ?? id;
				int at = counted.FindIndex(c => c.name == named);
				(string name, int least, int most) now = at < 0 ? (named, 0, 0) : counted[at];
				now = (named, now.least + (certain ? 1 : 0), now.most + 1);
				if (at < 0)
				{
					counted.Add(now);
				}
				else
				{
					counted[at] = now;
				}
			}
			foreach (string id in sure ?? Enumerable.Empty<string>())
			{
				Add(id, true);
			}
			foreach (string id in maybe ?? Enumerable.Empty<string>())
			{
				Add(id, false);
			}
			if (counted.Count == 0)
			{
				return null;
			}
			return StudioText.List(counted.Select(c => c.least == c.most ? (c.most == 1 ? c.name : StudioText.Get("playtest.enemy_count", ("name", c.name), ("count", c.most))) : StudioText.Get("playtest.enemy_range", ("name", c.name), ("least", c.least), ("most", c.most))));
		}

		/// <summary>The enemies a test fight of an encounter meets in its first room, in the content in use, as unit ids: those sure to come and those a chance decides (variant-chance). From its battlefield (the game's battlefields' bundle loaded the first time): the variant its file names, else the first; the enemy spawns of the bad side that aren't cinematic, kept out of quests or for raised darkness, and whose quest condition the quest context a test fight plays holds (EncounterSetup.DefaultQuestContext: each condition's first value); then its file's own spawns on the bad side arriving at the start (of its first spawn group). None for an encounter without a battlefield.</summary>
		public static void RoomEnemies(string encounter, out List<string> sure, out List<string> maybe)
		{
			sure = new List<string>();
			maybe = new List<string>();
			if (string.IsNullOrEmpty(encounter))
			{
				return;
			}
			GameBundles.Ensure();
			AssetBundleManager.LoadAssetBundle(FightLoadouts.TemplatesBundle);
			EncounterTemplate template = EncounterSession.Template(encounter);
			if (template == null || template.encounterDefinitions.Count == 0)
			{
				return;
			}
			JSONNode file = EncounterJsonLoader.Read(encounter);
			EncounterDefinition variant = template.encounterDefinitions[0];
			if (file != null && file.HasKey("variant") && file["variant"].IsString)
			{
				variant = template.encounterDefinitions.FirstOrDefault(d => d.name == file["variant"].Value) ?? variant;
			}
			Dictionary<string, string> context = EncounterSetup.DefaultQuestContext(template);
			IDictionary<string, UnitDefinition> definitions = UnityDefinitionsParser.instance.Definitions;
			foreach (SpawnUnitData spawn in variant.encounterData.spawnDataEnemies)
			{
				if (spawn?.config == null || string.IsNullOrEmpty(spawn.unitId) || !definitions.ContainsKey(spawn.unitId))
				{
					continue;
				}
				bool bad = spawn.config.GetEnum<UnitGroup>("unitGroup", null) == UnitGroup.BadSide;
				bool cinematic = spawn.config.GetBool("isCinematic", null) ?? false;
				bool kept = spawn.config.GetBool("notInQuest", null) == true || spawn.config.GetInt("variant-darkness-min", null, 0) > 0 || spawn.config.GetInt("variant-darkness-max", null, 1000) < 0;
				if (!bad || cinematic || kept || !Holds(spawn.config.GetConfig("variant-quest-context", null), context))
				{
					continue;
				}
				(spawn.config.GetFloat("variant-chance", null).HasValue ? maybe : sure).Add(spawn.unitId);
			}
			if (file != null && file.HasKey("spawns"))
			{
				List<EncounterSpawn> spawns = EncounterSpawn.ParseList(file["spawns"]);
				string firstGroup = spawns.FirstOrDefault(s => s.Group != null)?.Group.Name;
				foreach (EncounterSpawn spawn in spawns.Where(s => s.AtStart && !s.Decorative && s.Side == UnitGroup.BadSide && (s.Group == null || s.Group.Name == firstGroup)))
				{
					if (definitions.ContainsKey(spawn.UnitId))
					{
						sure.Add(spawn.UnitId);
					}
				}
			}
		}

		/// <summary>Whether a spawn's quest condition ("key=value", "key=!value"; none: always) holds in a quest context.</summary>
		private static bool Holds(string condition, IReadOnlyDictionary<string, string> context)
		{
			if (string.IsNullOrEmpty(condition) || !condition.Contains("="))
			{
				return true;
			}
			string[] parts = condition.Split('=');
			string expected = parts[1];
			bool negated = expected.StartsWith("!", StringComparison.Ordinal);
			if (negated)
			{
				expected = expected.Substring(1);
			}
			context.TryGetValue(parts[0], out string actual);
			return negated ? actual != expected : actual == expected;
		}
	}
}
