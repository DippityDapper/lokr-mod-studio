using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.Legends.View.Map;
using UnityEngine;

namespace Lokr.Studio.Maps
{
	/// <summary>The game's adventure maps for the map screen, read from its scenario bundle at run time: each a map prefab with the game's map data and nodes whose export works (the adventures' maps and the game's older ones), written as map.json by the game's own export (ModMaps.Export), the start of a map of the mod's own.</summary>
	public static class GameMaps
	{
		/// <summary>The maps the game's adventures are on, first in the list.</summary>
		public static readonly string[] AdventureMaps = { "MapTutorial", "MapContentZogMapWIP", "MapContentMountains", "MapContentWasteland", "MapSilveroak", "MapTrollTavern" };

		private static List<string> all;

		/// <summary>The maps the game's adventures are on that this copy of the game has (read without loading the others).</summary>
		public static IReadOnlyList<string> Adventures => AdventureMaps.Where(m => Candidates().Contains(m, StringComparer.OrdinalIgnoreCase)).ToList();

		/// <summary>Every shipped map (the adventures' first, then the rest by name): each map prefab of the bundle is loaded once to tell, so this is read only when asked for (the tests, More of the game's maps).</summary>
		public static IReadOnlyList<string> All
		{
			get
			{
				if (all == null)
				{
					List<string> maps = Candidates().Select(Load).Where(Exports).Select(data => data.name).Distinct(StringComparer.Ordinal).ToList();
					all = AdventureMaps.Where(maps.Contains).Concat(maps.Where(m => !AdventureMaps.Contains(m)).OrderBy(m => m, StringComparer.OrdinalIgnoreCase)).ToList();
				}
				return all;
			}
		}

		/// <summary>Whether a name is one of the scenario bundle's own assets (a mod's map of that name would take its place), told without loading it.</summary>
		public static bool InBundle(string name)
		{
			return !string.IsNullOrEmpty(name) && Candidates().Contains(name, StringComparer.OrdinalIgnoreCase);
		}

		/// <summary>The names of the scenario bundle's assets that may be maps (starting with "map").</summary>
		private static List<string> Candidates()
		{
			GameBundles.Ensure();
			AssetBundle bundle = AssetBundleManager.GetBundle("scenario");
			return bundle == null ? new List<string>() : bundle.GetAllAssetNames().Select(Path.GetFileNameWithoutExtension).Where(n => n.StartsWith("map", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>Whether a name is one of the shipped maps (one a map.json can build on): its prefab has the game's map data.</summary>
		public static bool Has(string name)
		{
			return !string.IsNullOrEmpty(name) && (AdventureMaps.Contains(name) && Candidates().Contains(name, StringComparer.OrdinalIgnoreCase) || Load(name) != null);
		}

		/// <summary>A shipped map as the game exports it (its map.json, "base" the map itself), or null when there is none of the name.</summary>
		public static string Export(string name)
		{
			MapContentData data = string.IsNullOrEmpty(name) ? null : Load(name);
			return data == null ? null : ModMaps.Export(data, data.name);
		}

		/// <summary>A shipped map's prefab's map data, or null.</summary>
		public static MapContentData Load(string name)
		{
			GameBundles.Ensure();
			GameObject prefab = AssetBundleManager.LoadCoreAsset<GameObject>("scenario", name);
			return prefab == null ? null : prefab.GetComponent<MapContentData>();
		}

		private static bool Exports(MapContentData data)
		{
			if (data == null || data.GetComponentsInChildren<MapNodeDataComponent>(true).Length == 0)
			{
				return false;
			}
			try
			{
				ModMaps.Export(data, data.name);
				return true;
			}
			catch (Exception exception) when (exception is NullReferenceException || exception is InvalidOperationException || exception is ArgumentException)
			{
				return false;
			}
		}
	}
}
