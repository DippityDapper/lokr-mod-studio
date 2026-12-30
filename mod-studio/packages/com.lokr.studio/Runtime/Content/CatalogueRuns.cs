using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Metagame.Achievements;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.Model.Metagame.Map.Assigners;
using Ironhide.Legends.View.Metagame.Screens.Logic;
using Ironhide.Localization;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>An adventure as a picker lists it: its id, the game's text key of its name (its brief's title), whether it is the tutorial, and the mod it comes from (null: the game's).</summary>
	[Serializable]
	public sealed class CatalogueAdventure
	{
		public string id;

		/// <summary>The game's text key of its name (ADVENTURE_BRIEF_id_TITLE).</summary>
		public string nameKey;

		public bool tutorial;

		public string mod;
	}

	/// <summary>An item as a picker lists it: its id, the game's text key of its name, its icon, its cost, and the mod it comes from (null: the game's).</summary>
	[Serializable]
	public sealed class CatalogueItem
	{
		public string id;

		/// <summary>The game's text key of its name (ITEM_id_NAME).</summary>
		public string nameKey;

		public string icon;

		public int cost;

		public string mod;
	}

	/// <summary>A hero of the roster as a picker lists it: its roster id, the game's text key of its name, its unit at its first level, whether it is a legend, whether a new profile has it locked, and the mod it comes from (null: the game's).</summary>
	[Serializable]
	public sealed class CatalogueHero
	{
		public string id;

		/// <summary>The game's text key of its name (its unit's).</summary>
		public string nameKey;

		/// <summary>Its unit's id at its first level, or null when the content has none.</summary>
		public string unit;

		public bool legend;

		public bool locked;

		public string mod;
	}

	/// <summary>An achievement as a picker lists it: its id and the game's text key of its name.</summary>
	[Serializable]
	public sealed class CatalogueAchievement
	{
		public string id;

		/// <summary>The game's text key of its name (ACHIEVEMENT_id_NAME).</summary>
		public string nameKey;
	}

	/// <summary>The catalogue's adventures, items, roster heroes and achievements, for the test controls' pickers (each read when first asked for, from the content as it is read now, a mod's own told by its files).</summary>
	public sealed partial class ContentCatalogue
	{
		private List<CatalogueAdventure> adventures;

		private List<CatalogueItem> items;

		private List<CatalogueHero> roster;

		private List<CatalogueAchievement> achievements;

		/// <summary>Every adventure, in the adventures' list order.</summary>
		public List<CatalogueAdventure> Adventures => adventures ?? (adventures = ReadAdventures());

		/// <summary>Every item, by id order.</summary>
		public List<CatalogueItem> Items => items ?? (items = ReadItems());

		/// <summary>Every hero of the roster, the legends then the companions, in the roster's order.</summary>
		public List<CatalogueHero> Roster => roster ?? (roster = ReadRoster());

		/// <summary>Every achievement, in the achievements' list order.</summary>
		public List<CatalogueAchievement> Achievements => achievements ?? (achievements = ReadAchievements());

		private List<CatalogueAdventure> ReadAdventures()
		{
			HashSet<string> game = GameIds(() => AdventureDefinitionConfig.Parse(ContentLists.Adventures()).adventures.Select(a => a.id));
			return Read("adventures", () =>
			{
				List<AdventureDefinition> all = AdventureDefinitionConfig.Parse(ContentLists.Adventures()).adventures;
				Dictionary<string, string> mods = ModOwners(all.Select(a => a.id).Where(id => !game.Contains(id)), "balance/adventures");
				return all.Select(a => new CatalogueAdventure { id = a.id, nameKey = "ADVENTURE_BRIEF_" + a.id + "_TITLE", tutorial = a.isTutorial, mod = mods.TryGetValue(a.id, out string mod) ? mod : null }).ToList();
			});
		}

		private List<CatalogueItem> ReadItems()
		{
			HashSet<string> game = GameIds(() => ItemNodes().Select(i => i.Key));
			return Read("items", () =>
			{
				List<KeyValuePair<string, JSONNode>> all = ItemNodes();
				Dictionary<string, string> mods = ModOwners(all.Select(i => i.Key).Where(id => !game.Contains(id)), "balance/content/items");
				return all.OrderBy(i => i.Key, StringComparer.Ordinal).Select(i => new CatalogueItem { id = i.Key, nameKey = "ITEM_" + i.Key + "_NAME", icon = GameState.Text(i.Value["icon"]), cost = i.Value["baseCost"].AsInt, mod = mods.TryGetValue(i.Key, out string mod) ? mod : null }).ToList();
			});
		}

		private List<CatalogueHero> ReadRoster()
		{
			HashSet<string> game = GameIds(() => HeroRosterConfig.Parse(ContentLists.Roster()).allOrdered.Select(h => h.id));
			return Read("roster", () =>
			{
				HeroRosterConfig config = HeroRosterConfig.Parse(ContentLists.Roster());
				HashSet<string> legends = new HashSet<string>(config.legends.Select(h => h.id));
				IDictionary<string, UnitDefinition> units = UnityDefinitionsParser.instance.DefinitionsByUnique;
				Dictionary<string, string> mods = ModOwners(config.allOrdered.Select(h => h.id).Where(id => !game.Contains(id)), "balance/heroroster");
				return config.allOrdered.Where(h => !h.placeholder).Select(h =>
				{
					UnitDefinition unit = units.TryGetValue(h.id, out UnitDefinition found) ? found : null;
					return new CatalogueHero
					{
						id = h.id,
						nameKey = unit == null || string.IsNullOrEmpty(unit.name) ? null : TextKeys.UnitName(unit.name),
						unit = unit?.id,
						legend = legends.Contains(h.id),
						locked = h.locked,
						mod = mods.TryGetValue(h.id, out string mod) ? mod : null
					};
				}).ToList();
			});
		}

		private List<CatalogueAchievement> ReadAchievements()
		{
			return Read("achievements", () =>
			{
				TextAsset file = ResourcesWrapper.Load<TextAsset>("Balance/Achievements/AchievementsConfig");
				return file == null ? new List<CatalogueAchievement>() : AchievementDefinitionConfig.Parse(file.text).achievements.Select(a => new CatalogueAchievement { id = a.id, nameKey = "ACHIEVEMENT_" + a.id + "_NAME" }).ToList();
			});
		}

		/// <summary>The map nodes an adventure's quest assigner names (its run's map can be jumped to them), in its order; none when it has no assigner or it can't be read.</summary>
		public List<string> MapNodes(string adventure)
		{
			if (string.IsNullOrEmpty(adventure))
			{
				return new List<string>();
			}
			if (mapNodes.TryGetValue(adventure, out List<string> known))
			{
				return known;
			}
			List<string> nodes = Read("map nodes of " + adventure, () =>
			{
				string text = new MapQuestAssignerProvider().GetJSON("questAssigner-" + adventure);
				List<string> found = new List<string>();
				if (string.IsNullOrEmpty(text))
				{
					return found;
				}
				JSONNode json = JSONNode.Parse(text);
				foreach (JSONNode config in json["adventures"].Children.Where(a => a["id"].Value == adventure || json["adventures"].Count == 1))
				{
					foreach (JSONNode node in config["nodes"].Children)
					{
						string name = GameState.Text(node["name"]);
						if (name != null && !found.Contains(name))
						{
							found.Add(name);
						}
					}
				}
				return found;
			});
			mapNodes[adventure] = nodes;
			return nodes;
		}

		private readonly Dictionary<string, List<string>> mapNodes = new Dictionary<string, List<string>>(StringComparer.Ordinal);

		/// <summary>The items' JSON by id, as the game's files have them (a later file of an id replacing an earlier one).</summary>
		private static List<KeyValuePair<string, JSONNode>> ItemNodes()
		{
			Dictionary<string, JSONNode> found = new Dictionary<string, JSONNode>(StringComparer.Ordinal);
			foreach (TextAsset file in DataJson.Files("Items").Values)
			{
				JSONNode json = DataJson.Parse(file);
				foreach (KeyValuePair<string, JSONNode> item in json.Linq)
				{
					if (item.Value.IsObject)
					{
						found[item.Key] = item.Value;
					}
				}
			}
			return found.ToList();
		}

		/// <summary>Reads a list from the content (the catalogue's own content in use), or none, with a warning, when the content can't give it.</summary>
		private List<T> Read<T>(string what, Func<List<T>> read)
		{
			using (content.Use())
			{
				try
				{
					return read();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_CONTENT couldn't read the " + what + ": " + exception.Message);
					return new List<T>();
				}
			}
		}

		/// <summary>The ids the base game's own content gives (none when this catalogue is the game's own, or it can't be read).</summary>
		private HashSet<string> GameIds(Func<IEnumerable<string>> ids)
		{
			if (content.ModsRoot == null)
			{
				return new HashSet<string>();
			}
			using (ContentSet.Use(StudioContent.Game))
			{
				try
				{
					return new HashSet<string>(ids());
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_CONTENT couldn't read the game's own ids: " + exception.Message);
					return new HashSet<string>();
				}
			}
		}

		/// <summary>For ids the game hasn't, the mod whose files of a content kind name them (Owners), with the content in use.</summary>
		private Dictionary<string, string> ModOwners(IEnumerable<string> ids, string systemFolder)
		{
			List<string> wanted = ids.ToList();
			if (wanted.Count == 0 || content.ModsRoot == null)
			{
				return new Dictionary<string, string>();
			}
			return Owners(wanted, ContentFileSystem.Mods.Where(m => m.Loaded).ToList(), systemFolder, content.Edits);
		}
	}
}
