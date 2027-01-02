using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Assigners;
using UnityEngine;

namespace Lokr.Studio.Maps
{
	/// <summary>What one node's quests are on an adventure, as its quest assigner names them: the quest it always has, the quests it picks from, its quest group (or the adventure's default group).</summary>
	public sealed class MapNodeQuests
	{
		public string Forced;

		public List<string> Quests = new List<string>();

		public string Group;

		/// <summary>Whether it comes from the adventure's default group rather than a line of its own.</summary>
		public bool Default;

		/// <summary>What the node draws, in a few words: its forced quest, else its quests, else its group.</summary>
		public string Short()
		{
			if (!string.IsNullOrEmpty(Forced))
			{
				return Forced;
			}
			if (Quests.Count > 0)
			{
				return Quests.Count == 1 ? Quests[0] : StudioText.Get("map.quests.some", ("first", Quests[0]), ("count", (Quests.Count - 1).ToString()));
			}
			return string.IsNullOrEmpty(Group) ? null : Default ? StudioText.Get("map.quests.default_group", ("group", Group)) : StudioText.Get("map.quests.group", ("group", Group));
		}
	}

	/// <summary>An adventure of the mod whose runs are on a map: its id, its start and boss nodes, the way its party walks (mapOrientation), each node's quests as its quest assigner names them, and the facts the game's adventure rules check it on (AdventureRules.Facts, its map left for the map screen to give).</summary>
	public sealed class MapAdventure
	{
		public string Id;

		public string Start = AdventureDefinition.DefaultStartNode;

		public string Boss = AdventureDefinition.DefaultBossNode;

		public string Orientation;

		public Dictionary<string, MapNodeQuests> Nodes = new Dictionary<string, MapNodeQuests>(StringComparer.Ordinal);

		public string DefaultGroup;

		public string DefaultQuest;

		public AdventureRules.Facts Facts;

		/// <summary>Its quest assigner's entry as the game reads it, or null.</summary>
		public MapQuestAssignerPerNodeList.AdventureConfig Config;

		/// <summary>A node's quests on this adventure: its own line in the assigner, else the default group's, or null when neither names any.</summary>
		public MapNodeQuests QuestsOf(string node)
		{
			if (node != null && Nodes.TryGetValue(node, out MapNodeQuests own))
			{
				return own;
			}
			return string.IsNullOrEmpty(DefaultGroup) ? null : new MapNodeQuests { Group = DefaultGroup, Default = true };
		}

		/// <summary>The problems the game's adventure rules find that come from the map: those found with the map given and not without it (AdventureRules.Check, the map's part of the rules only checked when the map is there).</summary>
		public List<AdventureRules.Problem> MapProblems(MapGraph map)
		{
			if (Facts == null || map == null)
			{
				return new List<AdventureRules.Problem>();
			}
			MapGraph had = Facts.map;
			string hadProblem = Facts.mapProblem;
			try
			{
				Facts.map = null;
				Facts.mapProblem = null;
				HashSet<string> without = new HashSet<string>(AdventureRules.Check(Facts).Select(p => p.ToString()), StringComparer.Ordinal);
				Facts.map = map;
				return AdventureRules.Check(Facts).Where(p => !without.Contains(p.ToString())).ToList();
			}
			finally
			{
				Facts.map = had;
				Facts.mapProblem = hadProblem;
			}
		}
	}

	/// <summary>The mod's adventures on a map, read through the mod's content as the game reads it (its adventures' entries and quest assigners, patches and packages included: AdventureContentReport.FactsOf), so the map screen can draw each node's quests and say what the game's adventure rules find on the map.</summary>
	public static class MapAdventures
	{
		/// <summary>The mod's adventures whose quest assigner names this map (mapPrefab), each with its nodes' quests; none when the mod's content can't be read.</summary>
		public static List<MapAdventure> On(string modRoot, string mapId)
		{
			List<MapAdventure> found = new List<MapAdventure>();
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(mapId))
			{
				return found;
			}
			List<string> ids = Adventures.AtlasFiles.Adventures(modRoot).Select(f => f.Id).Distinct(StringComparer.Ordinal).ToList();
			if (ids.Count == 0)
			{
				return found;
			}
			string mods = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			StudioContent content = WorkbenchSession.ContentOf(mods, null);
			if (content == null)
			{
				return found;
			}
			using (content.Use())
			{
				foreach (string id in ids)
				{
					try
					{
						AdventureRules.Facts facts = AdventureContentReport.FactsOf(id, null, null, null);
						JSONNode entry = AdventureRules.AssignerEntry(facts.assigner, id);
						if (entry == null || entry["mapPrefab"].Value != mapId)
						{
							continue;
						}
						found.Add(Of(id, facts, entry));
					}
					catch (Exception exception) when (!(exception is OutOfMemoryException))
					{
						Debug.LogWarning("STUDIO_MAP the adventure " + id + " couldn't be read for the map " + mapId + ": " + exception.Message);
					}
				}
			}
			return found;
		}

		/// <summary>An adventure on a map from the facts the game reads it by and its assigner's entry (read by the game's own classes: AdventureDefinition, MapQuestAssignerPerNodeList.AdventureConfig).</summary>
		public static MapAdventure Of(string id, AdventureRules.Facts facts, JSONNode entry)
		{
			MapAdventure adventure = new MapAdventure { Id = id, Facts = facts };
			if (facts?.adventure != null)
			{
				AdventureDefinition definition = JsonUtility.FromJson<AdventureDefinition>(facts.adventure.ToString());
				if (definition != null)
				{
					adventure.Start = definition.StartNode;
					adventure.Boss = definition.BossNode;
				}
			}
			MapQuestAssignerPerNodeList.AdventureConfig config = entry == null ? null : JsonUtility.FromJson<MapQuestAssignerPerNodeList.AdventureConfig>(entry.ToString());
			if (config == null)
			{
				return adventure;
			}
			adventure.Config = config;
			adventure.Orientation = config.mapOrientation;
			adventure.DefaultGroup = config.defaultQuestGroup;
			adventure.DefaultQuest = config.defaultQuest;
			foreach (MapQuestAssignerPerNodeList.ConfigNode node in config.nodes ?? new List<MapQuestAssignerPerNodeList.ConfigNode>())
			{
				if (string.IsNullOrEmpty(node.name))
				{
					continue;
				}
				adventure.Nodes[node.name] = new MapNodeQuests
				{
					Forced = string.IsNullOrEmpty(node.forcedQuest) ? null : node.forcedQuest,
					Quests = (node.quests ?? new List<MapQuestAssignerPerNodeList.ConfigQuest>()).Where(q => !string.IsNullOrEmpty(q.name)).Select(q => q.name.Split('|')[0]).ToList(),
					Group = string.IsNullOrEmpty(node.questGroup) ? config.defaultQuestGroup : node.questGroup,
					Default = string.IsNullOrEmpty(node.questGroup)
				};
			}
			return adventure;
		}

		/// <summary>The quests a seed lays out on a map for one of the mod's adventures, by the game's own draw (QuestLayout.Assign's plain form: its assigner's entry, the map's nodes and stops in the game's order, the quests' ids and tags as the mod's content has them, read by QuestJsonLoader.IdsAndTags), each node with its quest and why; null with a problem in words when it can't be laid out.</summary>
		public static QuestLayout.Layout LayOut(string modRoot, MapAdventure adventure, MapGraph graph, int seed, out string problem)
		{
			problem = null;
			if (adventure?.Config == null || graph == null)
			{
				problem = StudioText.Get("map.seed.cant");
				return null;
			}
			string mods = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			StudioContent content = WorkbenchSession.ContentOf(mods, null);
			if (content == null)
			{
				problem = StudioText.Get("map.seed.cant");
				return null;
			}
			try
			{
				using (content.Use())
				{
					return QuestLayout.Assign(adventure.Config, graph.Nodes.Select(n => n.nodeId).ToList(), Ironhide.Legends.Model.Content.Quests.QuestJsonLoader.IdsAndTags(), seed);
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				problem = StudioText.Get("map.seed.failed", ("why", exception.Message));
				return null;
			}
		}

		/// <summary>Whether going from one node to another moves a party forward on a map of this orientation, by the game's own rule (MapFlow.IsForward); false when either isn't on the map or the rule can't tell.</summary>
		public static bool Forward(MapGraph graph, string orientation, string from, string to)
		{
			MapNode a = graph?.FindNode(from);
			MapNode b = graph?.FindNode(to);
			if (a == null || b == null || a == b)
			{
				return false;
			}
			try
			{
				return MapFlow.IsForward(orientation, a, b);
			}
			catch (Exception exception) when (exception is NullReferenceException || exception is ArgumentException || exception is InvalidOperationException || exception is IndexOutOfRangeException)
			{
				return false;
			}
		}
	}
}
