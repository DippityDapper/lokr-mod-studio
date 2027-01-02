using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.Model.Metagame.Map.Assigners;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A map quest as the quest catalogue lists it: its id, its first dialog's title and first line (the English its file has), its node flag (kindFlag), its category tag (the one the game's assigner draws a node's kind by), its difficulty and terrain tags and all its tags, its encounters, the game's region it comes with (its package: forest, mountain, ...; general for the shared quests; null for a mod's), the mod it comes from (null: the game's) and whether it plays on no node of its own (a global or helper quest: no onReach).</summary>
	[Serializable]
	public sealed class CatalogueQuest
	{
		public string id;

		public string title;

		public string line;

		public string kindFlag;

		public string category;

		public string difficulty;

		public List<string> terrains = new List<string>();

		public List<string> tags = new List<string>();

		public List<string> encounters = new List<string>();

		public string region;

		public string mod;

		public bool global;

		/// <summary>The quest it is a copy of (cloneOf), or null.</summary>
		public string copyOf;
	}

	/// <summary>The catalogue's map quests (read when first asked for, from the content as it is read now: the game's quest files and the mods', a later file of an id replacing an earlier one, as the game loads them).</summary>
	public sealed partial class ContentCatalogue
	{
		/// <summary>The region of the game's quests that come with no region's package (Balance/Quests).</summary>
		public const string GeneralRegion = "general";

		/// <summary>The difficulty tags of the game's quests, easiest first.</summary>
		public static readonly string[] Difficulties = { "EASY", "NORMAL", "HARD", "ADVANCED" };

		/// <summary>What a terrain tag starts with.</summary>
		public const string TerrainPrefix = "TERRAIN_";

		private List<CatalogueQuest> quests;

		private static ContentSet gameRegionsOf;

		private static Dictionary<string, string> gameRegions;

		/// <summary>Every map quest, by id order.</summary>
		public List<CatalogueQuest> Quests => quests ?? (quests = ReadQuests());

		/// <summary>A quest by id, or null.</summary>
		public CatalogueQuest Quest(string id)
		{
			return id == null ? null : Quests.FirstOrDefault(q => q.id == id);
		}

		private List<CatalogueQuest> ReadQuests()
		{
			Dictionary<string, string> regions = GameQuestRegions();
			return Read("quests", () =>
			{
				Dictionary<string, JSONNode> byId = new Dictionary<string, JSONNode>(StringComparer.Ordinal);
				foreach (TextAsset file in ContentFileSystem.LoadFolder(QuestJsonLoader.Folder))
				{
					JSONNode root = Parse(file.text);
					if (root == null)
					{
						continue;
					}
					foreach (JSONNode definition in root.IsArray ? root.Children.ToList() : new List<JSONNode> { root })
					{
						string id = definition.IsObject ? GameState.Text(definition["id"]) : null;
						if (!string.IsNullOrEmpty(id))
						{
							byId[id] = definition;
						}
					}
				}
				Dictionary<string, string> mods = ModOwners(byId.Keys.Where(id => !regions.ContainsKey(id)), "balance/quests");
				RoadQuestAssigner assigner = new RoadQuestAssigner();
				return byId.OrderBy(q => q.Key, StringComparer.Ordinal).Select(q => Describe(q.Key, q.Value, byId, assigner, regions, mods)).ToList();
			});
		}

		private static CatalogueQuest Describe(string id, JSONNode definition, Dictionary<string, JSONNode> all, RoadQuestAssigner assigner, Dictionary<string, string> regions, Dictionary<string, string> mods)
		{
			string copyOf = GameState.Text(definition["cloneOf"]);
			JSONNode source = copyOf != null && all.TryGetValue(copyOf, out JSONNode copied) ? copied : null;
			JSONNode tagsNode = definition.HasKey("tags") || source == null ? definition["tags"] : source["tags"];
			List<string> tags = tagsNode.IsArray ? tagsNode.Children.Select(t => t.Value).Where(t => !string.IsNullOrEmpty(t)).ToList() : new List<string>();
			JSONNode dialogs = definition.HasKey("dialogs") || source == null ? definition["dialogs"] : source["dialogs"];
			(string title, string line) = FirstLine(dialogs);
			JSONNode cinematics = definition.HasKey("cinematics") || source == null ? definition["cinematics"] : source["cinematics"];
			JSONNode encounters = definition.HasKey("encounters") || source == null ? definition["encounters"] : source["encounters"];
			return new CatalogueQuest
			{
				id = id,
				title = title,
				line = line,
				kindFlag = GameState.Text(definition.HasKey("kindFlag") || source == null ? definition["kindFlag"] : source["kindFlag"]),
				category = assigner.FindTypeTag(tags),
				difficulty = tags.FirstOrDefault(Difficulties.Contains),
				terrains = tags.Where(t => t.StartsWith(TerrainPrefix, StringComparison.Ordinal)).ToList(),
				tags = tags,
				encounters = encounters.IsArray ? encounters.Children.Select(e => e.Value).ToList() : new List<string>(),
				region = regions.TryGetValue(id, out string region) ? region : null,
				mod = mods.TryGetValue(id, out string mod) ? mod : null,
				global = !(cinematics.IsObject && cinematics.HasKey("onReach")),
				copyOf = copyOf
			};
		}

		/// <summary>A quest's first dialog's title (its narrator) and first line (its text up to the game's line break, ##), in the English its file has, or nulls.</summary>
		private static (string title, string line) FirstLine(JSONNode dialogs)
		{
			if (!dialogs.IsObject)
			{
				return (null, null);
			}
			foreach (KeyValuePair<string, JSONNode> dialog in dialogs.Linq)
			{
				JSONNode first = dialog.Value["nodes"].Children.FirstOrDefault(n => n["type"].Value == "Dialog");
				if (CharacterJson.Missing(first))
				{
					continue;
				}
				string title = English(first["narrator"]);
				string text = English(first["text"]);
				string line = text?.Split(new[] { "##" }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
				return (string.IsNullOrWhiteSpace(title) ? null : title.Trim(), line);
			}
			return (null, null);
		}

		private static string English(JSONNode text)
		{
			if (CharacterJson.Missing(text))
			{
				return null;
			}
			return text.IsString ? text.Value : text.IsObject && text["en"].IsString ? text["en"].Value : null;
		}

		/// <summary>The game's own quests' regions by id (read once a session): each package's quests by the package's first folder, the shared ones (Balance/Quests) general.</summary>
		private static Dictionary<string, string> GameQuestRegions()
		{
			if (gameRegions != null && gameRegionsOf == StudioContent.Game)
			{
				return gameRegions;
			}
			Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.Ordinal);
			using (ContentSet.Use(StudioContent.Game))
			{
				try
				{
					foreach (TextAsset file in Resources.LoadAll<TextAsset>(QuestJsonLoader.Folder))
					{
						foreach (string id in Ids(file.text))
						{
							found[id] = GeneralRegion;
						}
					}
					foreach (string package in ContentPackages.Core)
					{
						foreach (TextAsset file in Resources.LoadAll<TextAsset>(ContentPackages.Root + "/" + package + "/quests"))
						{
							foreach (string id in Ids(file.text))
							{
								found[id] = package.Split('/')[0];
							}
						}
					}
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_CONTENT couldn't read the game's quests' regions: " + exception.Message);
				}
			}
			gameRegions = found;
			gameRegionsOf = StudioContent.Game;
			return found;
		}

		private static IEnumerable<string> Ids(string text)
		{
			JSONNode root = Parse(text);
			if (root == null)
			{
				yield break;
			}
			foreach (JSONNode definition in root.IsArray ? root.Children.ToList() : new List<JSONNode> { root })
			{
				string id = definition.IsObject ? GameState.Text(definition["id"]) : null;
				if (!string.IsNullOrEmpty(id))
				{
					yield return id;
				}
			}
		}

		private static JSONNode Parse(string text)
		{
			try
			{
				return string.IsNullOrWhiteSpace(text) ? null : JSONNode.Parse(JsonText.StripComments(text));
			}
			catch (Exception)
			{
				return null;
			}
		}
	}
}
