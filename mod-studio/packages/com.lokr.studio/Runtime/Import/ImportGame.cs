using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.Import
{
	/// <summary>A game unit as the importer needs it: its id, the file it is in (its name, as a mod's patch of it is named), the "characters" entry it is a level of (null under "units") and its own fields as its file writes them.</summary>
	public sealed class ImportGameUnit
	{
		/// <summary>Its unit id.</summary>
		public string Id;

		/// <summary>Its file's name, without folder or extension.</summary>
		public string File;

		/// <summary>The character whose level it is, or null under "units".</summary>
		public string Character;

		/// <summary>Its own fields.</summary>
		public JSONNode Own;
	}

	/// <summary>What the importer asks of the game's content (the base game's alone, StudioContent.Game, read once a session; tests may give their own): its units and unit files, abilities and ability files, heroes' unique ids and roster entries, so a piece naming one of the game's ids replaces it (a patch) or is renamed, and a mod's own file is never named like one of the game's (which would replace the game's whole file); and its quests' ids (read when first asked for), so a Lab quest of a game quest's id is left to the game's.</summary>
	public sealed class ImportGame
	{
		private static ImportGame game;

		private readonly Dictionary<string, ImportGameUnit> units = new Dictionary<string, ImportGameUnit>(StringComparer.Ordinal);

		private readonly Dictionary<string, (string file, JSONNode json)> abilities = new Dictionary<string, (string file, JSONNode json)>(StringComparer.Ordinal);

		private readonly HashSet<string> unitFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private readonly HashSet<string> abilityFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private readonly HashSet<string> uniqueIds = new HashSet<string>(StringComparer.Ordinal);

		private readonly Dictionary<string, JSONNode> rosters = new Dictionary<string, JSONNode>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> nextLevels = new Dictionary<string, string>(StringComparer.Ordinal);

		private ContentSet readFrom;

		private HashSet<string> quests;

		/// <summary>The base game's content, read once a session.</summary>
		public static ImportGame Game => game ?? (game = Read(StudioContent.Game));

		/// <summary>The game's view read from a content set (the base game's, or a test's).</summary>
		public static ImportGame Read(ContentSet set)
		{
			ImportGame read = new ImportGame { readFrom = set };
			using (ContentSet.Use(set))
			{
				foreach (TextAsset asset in ContentFileSystem.LoadFolder(CharacterUnits.SystemFolder).Where(a => a != null))
				{
					read.unitFiles.Add(asset.name);
					List<CharacterUnit> inFile = CharacterUnits.Read(asset.name, asset.text).Units.ToList();
					for (int at = 0; at < inFile.Count; at++)
					{
						CharacterUnit unit = inFile[at];
						CharacterUnit after = at + 1 < inFile.Count ? inFile[at + 1] : null;
						if (!read.nextLevels.ContainsKey(unit.Id))
						{
							if (unit.Own.HasKey("nextLevelArchetype") && !string.IsNullOrEmpty(unit.Own["nextLevelArchetype"].Value))
							{
								read.nextLevels[unit.Id] = unit.Own["nextLevelArchetype"].Value;
							}
							else if (unit.Character != null && after != null && after.Character == unit.Character)
							{
								read.nextLevels[unit.Id] = after.Id;
							}
						}
						if (!read.units.ContainsKey(unit.Id))
						{
							read.units[unit.Id] = new ImportGameUnit { Id = unit.Id, File = asset.name, Character = unit.Character, Own = unit.Own };
						}
						if (unit.Own.HasKey("UniqueId"))
						{
							read.uniqueIds.Add(unit.Own["UniqueId"].Value);
						}
					}
				}
				foreach (TextAsset asset in ContentFileSystem.LoadFolder(CharacterFiles.AbilitiesSystemFolder).Where(a => a != null))
				{
					read.abilityFiles.Add(asset.name);
					JSONNode root = CharacterJson.Read(asset.text);
					if (CharacterJson.Missing(root) || !root.IsObject)
					{
						continue;
					}
					foreach (KeyValuePair<string, JSONNode> ability in root.Linq.Where(a => a.Value != null && a.Value.IsObject))
					{
						if (!read.abilities.ContainsKey(ability.Key))
						{
							read.abilities[ability.Key] = (asset.name, ability.Value);
						}
					}
				}
				foreach (TextAsset asset in ContentFileSystem.LoadFolder(CharacterFiles.RosterSystemFolder).Where(a => a != null && a.name != "HeroRoster"))
				{
					JSONNode entry = CharacterJson.Read(asset.text);
					if (!CharacterJson.Missing(entry) && entry.IsObject && entry.HasKey("id"))
					{
						read.rosters[entry["id"].Value] = entry;
					}
				}
				TextAsset listed = ContentFileSystem.LoadFile(CharacterFiles.RosterSystemFolder + "/HeroRoster");
				JSONNode list = listed == null ? null : CharacterJson.Read(listed.text);
				foreach (string key in new[] { "legends", "companions" })
				{
					JSONNode named = CharacterJson.Missing(list) ? null : list[key];
					if (CharacterJson.Missing(named) || !named.IsArray)
					{
						continue;
					}
					foreach (JSONNode hero in named.Children)
					{
						string id = hero["id"].Value;
						if (string.IsNullOrEmpty(id))
						{
							continue;
						}
						if (!read.rosters.ContainsKey(id))
						{
							read.rosters[id] = new JSONObject();
							read.rosters[id]["id"] = id;
						}
						if (key == "legends")
						{
							read.rosters[id]["legend"] = true;
						}
					}
				}
			}
			return read;
		}

		/// <summary>Each game unit's next level by id: its nextLevelArchetype, else for a character's level the one after it in its file.</summary>
		public IReadOnlyDictionary<string, string> NextLevels => nextLevels;

		/// <summary>The game's unit of this id, or null.</summary>
		public ImportGameUnit Unit(string id)
		{
			return id != null && units.TryGetValue(id, out ImportGameUnit unit) ? unit : null;
		}

		/// <summary>The game's ability of this id as its file writes it, or null.</summary>
		public JSONNode Ability(string id)
		{
			return id != null && abilities.TryGetValue(id, out (string file, JSONNode json) found) ? found.json : null;
		}

		/// <summary>The name of the game's file holding an ability, or null.</summary>
		public string AbilityFile(string id)
		{
			return id != null && abilities.TryGetValue(id, out (string file, JSONNode json) found) ? found.file : null;
		}

		/// <summary>Whether the game has a unit file of this name (any case).</summary>
		public bool HasUnitFile(string name)
		{
			return unitFiles.Contains(name);
		}

		/// <summary>Whether the game has an ability file of this name (any case).</summary>
		public bool HasAbilityFile(string name)
		{
			return abilityFiles.Contains(name);
		}

		/// <summary>Whether a game hero has this unique id.</summary>
		public bool HasUniqueId(string id)
		{
			return id != null && uniqueIds.Contains(id);
		}

		/// <summary>Whether the game has a map quest of this id (its JSON quests as the game loads them, read when first asked for).</summary>
		public bool HasQuest(string id)
		{
			if (quests == null)
			{
				quests = new HashSet<string>(StringComparer.Ordinal);
				using (ContentSet.Use(readFrom))
				{
					try
					{
						quests.UnionWith(Ironhide.Legends.Model.Content.Quests.QuestJsonLoader.IdsAndTags().Select(q => q.id).Where(q => !string.IsNullOrEmpty(q)));
					}
					catch (Exception exception) when (!(exception is OutOfMemoryException))
					{
						Debug.LogWarning("STUDIO_IMPORT the game's quests couldn't be read: " + exception.Message);
					}
				}
			}
			return id != null && quests.Contains(id);
		}

		/// <summary>A game hero's roster entry by its unique id ("legend", "locked", "unlockAchievement"), or null.</summary>
		public JSONNode Roster(string uniqueId)
		{
			return uniqueId != null && rosters.TryGetValue(uniqueId, out JSONNode entry) ? entry : null;
		}
	}

	/// <summary>The ids the other mods in a mods folder define (their units, heroes' unique ids and abilities), so an import's piece naming one is renamed: a mod can't replace another mod's without depending on it.</summary>
	public sealed class ImportOthers
	{
		private readonly Dictionary<string, string> units = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> uniqueIds = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly Dictionary<string, string> abilities = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The ids of every mod in a folder but those left out (full paths of mod folders).</summary>
		public static ImportOthers Of(string modsFolder, ICollection<string> leftOut)
		{
			ImportOthers others = new ImportOthers();
			if (string.IsNullOrEmpty(modsFolder) || !Directory.Exists(modsFolder))
			{
				return others;
			}
			foreach (StudioMod mod in StudioMods.In(modsFolder))
			{
				if (leftOut != null && leftOut.Any(l => string.Equals(Path.GetFullPath(l).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(mod.Root).TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal)))
				{
					continue;
				}
				others.Add(mod.Root, mod.Name);
			}
			return others;
		}

		/// <summary>Adds a mod's ids (its folder), named as it is shown.</summary>
		public void Add(string modRoot, string name)
		{
			foreach (CharacterUnitFile file in CharacterUnits.InMod(modRoot))
			{
				foreach (CharacterUnit unit in file.Units)
				{
					if (!units.ContainsKey(unit.Id))
					{
						units[unit.Id] = name;
					}
					string unique = CharacterUnits.Text(unit.Own, "UniqueId");
					if (unique != null && !uniqueIds.ContainsKey(unique))
					{
						uniqueIds[unique] = name;
					}
				}
			}
			foreach (string id in CharacterFiles.ModAbilityFiles(modRoot).Keys)
			{
				if (!abilities.ContainsKey(id))
				{
					abilities[id] = name;
				}
			}
		}

		/// <summary>Adds ids an earlier pack of the same import defines (its mod, named as it is shown).</summary>
		public void Add(IEnumerable<string> unitIds, IEnumerable<string> heroIds, IEnumerable<string> abilityIds, string name)
		{
			foreach (string id in unitIds.Where(i => !units.ContainsKey(i)).ToList())
			{
				units[id] = name;
			}
			foreach (string id in heroIds.Where(i => !uniqueIds.ContainsKey(i)).ToList())
			{
				uniqueIds[id] = name;
			}
			foreach (string id in abilityIds.Where(i => !abilities.ContainsKey(i)).ToList())
			{
				abilities[id] = name;
			}
		}

		/// <summary>The name of the mod defining a unit of this id, or null.</summary>
		public string Unit(string id)
		{
			return id != null && units.TryGetValue(id, out string mod) ? mod : null;
		}

		/// <summary>The name of the mod defining a hero of this unique id, or null.</summary>
		public string UniqueId(string id)
		{
			return id != null && uniqueIds.TryGetValue(id, out string mod) ? mod : null;
		}

		/// <summary>The name of the mod defining an ability of this id, or null.</summary>
		public string Ability(string id)
		{
			return id != null && abilities.TryGetValue(id, out string mod) ? mod : null;
		}
	}
}
