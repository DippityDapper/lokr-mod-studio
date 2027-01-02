using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Assigners;
using Ironhide.Legends.View.Map;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Lokr.Studio.Adventures
{
	/// <summary>The game's own adventures as its content has them, no mod's over them (read once a session): their ids in the game's order, each one's entry (its adventures/&lt;id&gt;.json as the game's list reads it) and its quest assigner's file; the maps a run can be on (the game's maps in its scenario bundle, the mod's own) and a map's nodes and stops as the game builds it (MapGraphBuilder).</summary>
	public static class GameAdventures
	{
		private static List<string> ids;

		private static JSONNode list;

		private static readonly Dictionary<string, string> assigners = new Dictionary<string, string>(StringComparer.Ordinal);

		private static List<string> maps;

		/// <summary>How long listing the game's maps took, in milliseconds (0 before).</summary>
		public static double MapsMs { get; private set; }

		/// <summary>The game's adventures' ids, in its order.</summary>
		public static IReadOnlyList<string> Ids
		{
			get
			{
				if (ids == null)
				{
					ids = (List() ?? new JSONArray())["adventures"].Children.Select(a => a[ContentLists.IdKey].Value).Where(id => !string.IsNullOrEmpty(id)).ToList();
				}
				return ids;
			}
		}

		/// <summary>The game's adventures that have a quest assigner (those a new adventure can start from: the arena has none).</summary>
		public static List<string> WithAssigners => Ids.Where(id => AssignerText(id) != null).ToList();

		/// <summary>The game's entry of an adventure (a copy), or null when the game has none.</summary>
		public static JSONNode Entry(string id)
		{
			JSONNode entry = (List() ?? new JSONArray())["adventures"].Children.FirstOrDefault(a => a[ContentLists.IdKey].Value == id);
			return entry == null || !entry.IsObject ? null : entry.Clone();
		}

		/// <summary>The game's quest assigner file of an adventure as the game reads it (comments left out), or null when it has none.</summary>
		public static string AssignerText(string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return null;
			}
			if (!assigners.TryGetValue(id, out string text))
			{
				using (ContentSet.Use(StudioContent.Game))
				{
					try
					{
						text = new MapQuestAssignerProvider().GetJSON(AdventureRules.AssignerName(id));
					}
					catch (Exception exception) when (!(exception is OutOfMemoryException))
					{
						Debug.LogWarning("STUDIO_ADVENTURE couldn't read the game's quest assigner of " + id + ": " + exception.Message);
						text = null;
					}
				}
				assigners[id] = text;
			}
			return text;
		}

		/// <summary>The game's quest assigner file of an adventure (a copy), or null.</summary>
		public static JSONNode Assigner(string id)
		{
			string text = AssignerText(id);
			try
			{
				return text == null ? null : JSONNode.Parse(JsonText.StripComments(text));
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>The map an adventure of the game's is on (its assigner's mapPrefab), or null.</summary>
		public static string MapOf(string id)
		{
			JSONNode config = AdventureRules.AssignerEntry(Assigner(id), id);
			return config == null ? null : GameState.Text(config["mapPrefab"]);
		}

		/// <summary>The game's maps: those its adventures are on first, in their order, then the other shipped maps (GameMaps.All: the map screen's list, each a map prefab of the scenario bundle with the map's data), by name; listed once a session.</summary>
		public static List<string> Maps()
		{
			if (maps != null)
			{
				return maps;
			}
			Stopwatch watch = Stopwatch.StartNew();
			List<string> found = new List<string>();
			foreach (string map in Ids.Select(MapOf).Where(m => m != null))
			{
				if (!found.Contains(map))
				{
					found.Add(map);
				}
			}
			try
			{
				found.AddRange(Lokr.Studio.Maps.GameMaps.All.Where(m => !found.Any(f => string.Equals(f, m, StringComparison.OrdinalIgnoreCase))).OrderBy(m => m, StringComparer.Ordinal));
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ADVENTURE couldn't list the game's maps: " + exception.Message);
			}
			MapsMs = watch.Elapsed.TotalMilliseconds;
			Debug.Log("STUDIO_ADVENTURE the game's maps: " + string.Join(", ", found) + " (" + MapsMs.ToString("F0") + " ms)");
			maps = found;
			return maps;
		}

		/// <summary>A map as the game builds it, with a content in use (a mod's map.json map, or the game's): null with why when it isn't a map (or the game's scenario bundle couldn't load).</summary>
		public static MapGraph Graph(StudioContent content, string mapPrefab, out string problem)
		{
			problem = null;
			try
			{
				GameBundles.Ensure();
			}
			catch (InvalidOperationException exception)
			{
				problem = exception.Message;
				return null;
			}
			using (content?.Use() ?? ContentSet.Use(StudioContent.Game))
			{
				try
				{
					MapGraph graph = MapGraphBuilder.Of(mapPrefab, out problem);
					if (graph == null && problem == null)
					{
						problem = "the game's scenario bundle isn't loaded";
					}
					return graph;
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					problem = exception.Message;
					return null;
				}
			}
		}

		/// <summary>The ids of a map's nodes (not its stops) and then its stops, as the game builds it, or none.</summary>
		public static List<string> NodesOf(MapGraph graph, bool stops)
		{
			if (graph == null)
			{
				return new List<string>();
			}
			return graph.Nodes.Where(n => stops || !n.isIntermediate).OrderBy(n => n.isIntermediate ? 1 : 0).Select(n => n.nodeId).ToList();
		}

		private static JSONNode List()
		{
			if (list == null)
			{
				using (ContentSet.Use(StudioContent.Game))
				{
					try
					{
						list = JSONNode.Parse(JsonText.StripComments(ContentLists.Adventures()));
					}
					catch (Exception exception) when (!(exception is OutOfMemoryException))
					{
						Debug.LogWarning("STUDIO_ADVENTURE couldn't read the game's adventures: " + exception.Message);
					}
				}
			}
			return list;
		}
	}
}
