using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.Items
{
	/// <summary>One of a mod's items or loot tables as its files have it: its id and the file it is in (a file of the mod's own, which may hold several).</summary>
	public sealed class ModEntry
	{
		public string Id;

		public string Path;
	}

	/// <summary>One of the game's own items, as its content has it with no mod over it: its id and its settings (icon, baseCost, parameters, hooks).</summary>
	public sealed class GameItem
	{
		public string Id;

		public JSONNode Entry;

		/// <summary>The game's items file it is in, by name.</summary>
		public string File;

		/// <summary>Its hook named by a setting ("mapUseHandler", "mapCanUseOnTarget"), or null.</summary>
		public string Hook(string key)
		{
			return Entry.HasKey(key) && Entry[key].IsObject && Entry[key].HasKey("hook") && Entry[key]["hook"].IsString ? Entry[key]["hook"].Value : null;
		}

		/// <summary>Its icon's picture name, or null.</summary>
		public string Icon => Entry.HasKey("icon") && Entry["icon"].IsString ? Entry["icon"].Value : null;
	}

	/// <summary>Where a mod's items and loot tables are, as the game finds them (DataJson.Files("Items") and ("LootTables"): items/&lt;name&gt;.json and loottables/&lt;name&gt;.json at the mod's root, in the old layout's balance/content/ or in its packages; an items file {id: {settings}}, a loot tables file [{"id", "items"}]); the game's own items and loot tables; the ids a new one may have.</summary>
	public static class ItemFiles
	{
		/// <summary>The Resources folder the game reads its items from.</summary>
		public const string ItemsSystem = "balance/content/items";

		/// <summary>The Resources folder the game reads its loot tables from.</summary>
		public const string LootSystem = "balance/content/loottables";

		/// <summary>The folder of a mod's items at its root.</summary>
		public const string ItemsFolder = "items";

		/// <summary>The folder of a mod's loot tables at its root.</summary>
		public const string LootFolder = "loottables";

		/// <summary>The folder under the mod's art/ its items' own icons are written into (read as the game's pictures by name).</summary>
		public const string IconsFolder = "items";

		/// <summary>The start of the picture name an item's own icon goes by (then its id), so it replaces none of the game's pictures.</summary>
		public const string IconPrefix = "item_";

		/// <summary>What an item's or a loot table's id is made of: letters, digits, _ and -, starting with a letter.</summary>
		public static readonly Regex IdPattern = new Regex("^[A-Za-z][A-Za-z0-9_-]*$");

		private const string PatchEnd = ContentFileSystem.PatchSuffix + ".json";

		/// <summary>Whether a path is a patch of one of the game's files (name.patch.json).</summary>
		public static bool IsPatch(string path)
		{
			return path != null && path.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase);
		}

		private static List<GameItem> game;

		private static List<(string file, JSONNode table)> gameTables;

		/// <summary>The game's own items (read once a session from its content, no mod's over it), in its file's order.</summary>
		public static IReadOnlyList<GameItem> Game
		{
			get
			{
				if (game == null)
				{
					List<GameItem> found = new List<GameItem>();
					foreach (TextAsset file in ContentPackages.WithPackages(ItemsSystem, Resources.LoadAll<TextAsset>(ItemsSystem)).Where(f => f != null))
					{
						JSONNode root = CharacterJson.Read(file.text);
						if (root == null || !root.IsObject)
						{
							continue;
						}
						foreach (KeyValuePair<string, JSONNode> entry in root.Linq.Where(p => p.Value.IsObject && !found.Any(g => g.Id == p.Key)))
						{
							found.Add(new GameItem { Id = entry.Key, Entry = entry.Value.Clone(), File = file.name });
						}
					}
					game = found;
				}
				return game;
			}
		}

		/// <summary>The game's own loot tables (read once a session), each with its file's name.</summary>
		public static IReadOnlyList<(string file, JSONNode table)> GameTables
		{
			get
			{
				if (gameTables == null)
				{
					List<(string, JSONNode)> found = new List<(string, JSONNode)>();
					foreach (TextAsset file in ContentPackages.WithPackages(LootSystem, Resources.LoadAll<TextAsset>(LootSystem)).Where(f => f != null))
					{
						JSONNode root = CharacterJson.Read(file.text);
						if (root == null || !root.IsArray)
						{
							continue;
						}
						foreach (JSONNode table in root.Children.Where(t => t.IsObject && t.HasKey("id") && t["id"].IsString))
						{
							found.Add((file.name, table.Clone()));
						}
					}
					gameTables = found;
				}
				return gameTables;
			}
		}

		/// <summary>One of the game's own items by id, or null.</summary>
		public static GameItem GameItemOf(string id)
		{
			return id == null ? null : Game.FirstOrDefault(i => i.Id == id);
		}

		/// <summary>One of the game's own loot tables by id, or null.</summary>
		public static JSONNode GameTable(string id)
		{
			return id == null ? null : GameTables.FirstOrDefault(t => t.table["id"].Value == id).table;
		}

		/// <summary>The mod's own items (its items files' entries by id, files by name) and the game's items its patches change.</summary>
		public static List<ModEntry> Items(string modRoot)
		{
			List<ModEntry> found = new List<ModEntry>();
			foreach (string file in Files(modRoot, ItemsSystem).Where(f => !f.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase)))
			{
				JSONNode root = ReadFile(file);
				if (root == null || !root.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, JSONNode> entry in root.Linq.Where(p => p.Key != "$comment" && !found.Any(f => f.Id == p.Key)))
				{
					found.Add(new ModEntry { Id = entry.Key, Path = file });
				}
			}
			foreach (string file in Files(modRoot, ItemsSystem).Where(f => f.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase)))
			{
				JSONNode root = ReadFile(file);
				if (root == null || !root.IsObject)
				{
					continue;
				}
				foreach (string id in root.Linq.Select(p => p.Key).Where(k => GameItemOf(k) != null && !found.Any(f => f.Id == k)))
				{
					found.Add(new ModEntry { Id = id, Path = file });
				}
			}
			return found;
		}

		/// <summary>The mod's own loot tables (its loot tables files' tables by id, files by name) and the game's tables its patches change.</summary>
		public static List<ModEntry> Tables(string modRoot)
		{
			List<ModEntry> found = new List<ModEntry>();
			foreach (string file in Files(modRoot, LootSystem).Where(f => !f.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase)))
			{
				JSONNode root = ReadFile(file);
				if (root == null || !root.IsArray)
				{
					continue;
				}
				foreach (JSONNode table in root.Children.Where(t => t.IsObject && t.HasKey("id") && t["id"].IsString))
				{
					string id = table["id"].Value;
					if (!found.Any(f => f.Id == id))
					{
						found.Add(new ModEntry { Id = id, Path = file });
					}
				}
			}
			foreach (string file in Files(modRoot, LootSystem).Where(f => f.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase)))
			{
				JSONNode root = ReadFile(file);
				if (root == null || !root.IsArray)
				{
					continue;
				}
				foreach (string id in root.Children.Where(t => t.IsObject && t.HasKey("id") && t["id"].IsString).Select(t => t["id"].Value).Where(k => GameTable(k) != null))
				{
					if (!found.Any(f => f.Id == id))
					{
						found.Add(new ModEntry { Id = id, Path = file });
					}
				}
			}
			return found;
		}

		/// <summary>The file one of the mod's own items is in: the one holding it, else items/&lt;id&gt;.json at its root; one of the game's changed by the mod, the mod's patch of the game's file.</summary>
		public static string ItemPath(string modRoot, string id)
		{
			GameItem theirs = GameItemOf(id);
			return Items(modRoot).FirstOrDefault(i => i.Id == id)?.Path ?? Path.GetFullPath(Path.Combine(modRoot, ItemsFolder, theirs != null ? theirs.File + PatchEnd : id + ".json"));
		}

		/// <summary>The file one of the mod's own loot tables is in: the one holding it, else loottables/&lt;id&gt;.json at its root.</summary>
		public static string TablePath(string modRoot, string id)
		{
			string theirs = GameTables.FirstOrDefault(t => t.table["id"].Value == id).file;
			return Tables(modRoot).FirstOrDefault(t => t.Id == id)?.Path ?? Path.GetFullPath(Path.Combine(modRoot, LootFolder, theirs != null ? theirs + PatchEnd : id + ".json"));
		}

		/// <summary>Why an id can't be a new item's, as a text key (StudioText), or null: none typed, not letters, digits, _ and -, one of the game's items, or an item the mod has.</summary>
		public static string ItemIdProblem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return "item.new.id_empty";
			}
			if (!IdPattern.IsMatch(typed))
			{
				return "item.new.id_letters";
			}
			if (GameItemOf(typed) != null)
			{
				return "item.new.id_game";
			}
			return Items(modRoot).Any(i => i.Id == typed) ? "item.new.id_taken" : null;
		}

		/// <summary>Why an id can't be a new loot table's, as a text key (StudioText), or null: none typed, not letters, digits, _ and -, one of the game's tables, or a table the mod has.</summary>
		public static string TableIdProblem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return "loot.new.id_empty";
			}
			if (!IdPattern.IsMatch(typed))
			{
				return "loot.new.id_letters";
			}
			if (GameTable(typed) != null)
			{
				return "loot.new.id_game";
			}
			return Tables(modRoot).Any(t => t.Id == typed) ? "loot.new.id_taken" : null;
		}

		/// <summary>An id made from a name typed (its words run together, each after the first starting with a capital, as the game's ids are), or the fallback.</summary>
		public static string IdFrom(string name, string fallback)
		{
			string[] words = Regex.Split((name ?? "").Trim(), "[^A-Za-z0-9]+").Where(w => w.Length > 0).ToArray();
			string id = string.Concat(words.Select((w, i) => i == 0 ? w.Substring(0, 1).ToLowerInvariant() + w.Substring(1) : w.Substring(0, 1).ToUpperInvariant() + w.Substring(1)));
			id = Regex.Replace(id, "^[^A-Za-z]+", "");
			return id.Length == 0 ? fallback : id;
		}

		/// <summary>The picture name an item's own icon goes by (item_ and its id, made safe for a file).</summary>
		public static string OwnIconName(string id)
		{
			return IconPrefix + new string((id ?? "").Select(c => char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-' ? c : '_').ToArray());
		}

		/// <summary>A mod's file read as JSON (comments allowed), or null when it can't be read.</summary>
		public static JSONNode ReadFile(string file)
		{
			try
			{
				return CharacterJson.Read(File.ReadAllText(file));
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				Debug.LogWarning("STUDIO_ITEMS " + file + " couldn't be read: " + exception.Message);
				return null;
			}
		}

		private static IEnumerable<string> Files(string modRoot, string system)
		{
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return Enumerable.Empty<string>();
			}
			return ContentPackages.ModFoldersOnDisk(system, modRoot).Where(Directory.Exists).Distinct().SelectMany(folder => Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal)).Select(Path.GetFullPath).ToList();
		}
	}
}
