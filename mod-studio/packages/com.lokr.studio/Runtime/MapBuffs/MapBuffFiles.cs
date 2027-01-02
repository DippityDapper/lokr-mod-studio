using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.MapBuffs
{
	/// <summary>One of a mod's map buffs as its files have it: its id, the file it is in (a file of the mod's own, which may hold several, or its patch of one of the game's files), and the game's file it changes (null for one of its own).</summary>
	public sealed class ModMapBuff
	{
		public string Id;

		public string Path;

		public string GameFile;

		/// <summary>Whether it changes one of the game's map buffs (its patch of the game's file).</summary>
		public bool ChangesGame => GameFile != null;
	}

	/// <summary>One of the game's own map buffs, as its content has it with no mod over it: its id, the game's file it is in (its name, as the game's folder load keys it) and that file's text.</summary>
	public sealed class GameMapBuff
	{
		public string Id;

		public string File;

		public string FileText;

		/// <summary>Its entry in the game's file (a copy).</summary>
		public JSONNode Entry => CharacterJson.Read(FileText)?[Id]?.Clone();
	}

	/// <summary>Where a mod's map buffs are, as the game finds them (the game's DataJson.Files("MapModifiers"): mapmodifiers/&lt;name&gt;.json at the mod's root, in the old layout's balance/content/mapmodifiers/ or in its packages, each file {id: {category, level, icon, visible, events}}; a file named as one of the game's, name.patch.json, changes the game's); the game's own map buffs; an id a new map buff may have.</summary>
	public static class MapBuffFiles
	{
		/// <summary>The Resources folder the game reads its map buffs from (DataJson.Files("MapModifiers") under Balance/Content).</summary>
		public const string SystemFolder = "balance/content/mapmodifiers";

		/// <summary>The folder of a mod's map buffs at its root (the content kind mapmodifiers).</summary>
		public const string Folder = "mapmodifiers";

		/// <summary>The folder under the mod's art/ its buffs' own icons are written into (read as the game's images by name).</summary>
		public const string PicturesFolder = "mapbuffs";

		/// <summary>The start of the image name a buff's own icon goes by (then its id), so it replaces none of the game's images.</summary>
		public const string IconPrefix = "mapbuff_";

		/// <summary>What a map buff's id is made of (as the game's adventure and quest ids): letters, digits, _ and -, starting with a letter.</summary>
		public static readonly Regex IdPattern = new Regex("^[A-Za-z][A-Za-z0-9_-]*$");

		private const string PatchEnd = ContentFileSystem.PatchSuffix + ".json";

		private static List<GameMapBuff> game;

		/// <summary>The game's own map buffs (read once a session from its content, no mod's over it), in its files' order.</summary>
		public static IReadOnlyList<GameMapBuff> Game
		{
			get
			{
				if (game == null)
				{
					List<GameMapBuff> found = new List<GameMapBuff>();
					foreach (TextAsset file in ContentPackages.WithPackages(SystemFolder, Resources.LoadAll<TextAsset>(SystemFolder)).Where(f => f != null))
					{
						JSONNode root = CharacterJson.Read(file.text);
						if (root == null || !root.IsObject)
						{
							continue;
						}
						foreach (KeyValuePair<string, JSONNode> entry in root.Linq)
						{
							if (!found.Any(b => b.Id == entry.Key))
							{
								found.Add(new GameMapBuff { Id = entry.Key, File = file.name, FileText = file.text });
							}
						}
					}
					game = found;
				}
				return game;
			}
		}

		/// <summary>One of the game's own map buffs by id, or null.</summary>
		public static GameMapBuff GameBuff(string id)
		{
			return id == null ? null : Game.FirstOrDefault(b => b.Id == id);
		}

		/// <summary>The names of the game's own map buff files (as its folder load keys them).</summary>
		public static IEnumerable<string> GameFiles => Game.Select(b => b.File).Distinct();

		/// <summary>The mod's map buffs: those of its own files by id (each file's in its order, files by name), then its changes to the game's.</summary>
		public static List<ModMapBuff> Of(string modRoot)
		{
			List<ModMapBuff> found = new List<ModMapBuff>();
			foreach (string file in Files(modRoot))
			{
				string name = Path.GetFileName(file);
				bool patch = name.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase);
				string fileName = patch ? name.Substring(0, name.Length - PatchEnd.Length) : Path.GetFileNameWithoutExtension(file);
				JSONNode root;
				try
				{
					root = CharacterJson.Read(File.ReadAllText(file));
				}
				catch (Exception exception) when (ModChange.IsFileProblem(exception))
				{
					Debug.LogWarning("STUDIO_MAPBUFF " + file + " couldn't be read: " + exception.Message);
					continue;
				}
				if (root == null || !root.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, JSONNode> entry in root.Linq)
				{
					string gameFile = patch && GameBuff(entry.Key)?.File == fileName ? fileName : null;
					if (patch && gameFile == null || found.Any(b => b.Id == entry.Key && b.ChangesGame == (gameFile != null)))
					{
						continue;
					}
					found.Add(new ModMapBuff { Id = entry.Key, Path = file, GameFile = gameFile });
				}
			}
			return found.OrderBy(b => b.ChangesGame ? 1 : 0).ToList();
		}

		/// <summary>The file one of the mod's own buffs is in: the one holding it, else mapmodifiers/&lt;id&gt;.json at its root.</summary>
		public static string PathOf(string modRoot, string id)
		{
			return Of(modRoot).FirstOrDefault(b => !b.ChangesGame && b.Id == id)?.Path ?? Path.GetFullPath(Path.Combine(modRoot, Folder, id + ".json"));
		}

		/// <summary>The mod's patch of one of the game's map buff files: the one it has, else mapmodifiers/&lt;file&gt;.patch.json at its root.</summary>
		public static string PatchPath(string modRoot, string gameFile)
		{
			string wanted = gameFile + PatchEnd;
			return Files(modRoot).FirstOrDefault(f => string.Equals(Path.GetFileName(f), wanted, StringComparison.OrdinalIgnoreCase)) ?? Path.GetFullPath(Path.Combine(modRoot, Folder, wanted));
		}

		/// <summary>Why an id can't be a new map buff's, as a text key (StudioText), or null: none typed, not letters, digits, _ and -, one of the game's buffs (change it instead), the name of one of the game's buff files (a file of that name would replace the game's), or a buff the mod has.</summary>
		public static string IdProblem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return "mapbuff.new.id_empty";
			}
			if (!IdPattern.IsMatch(typed))
			{
				return "mapbuff.new.id_letters";
			}
			if (GameBuff(typed) != null)
			{
				return "mapbuff.new.id_game";
			}
			if (GameFiles.Any(f => string.Equals(f, typed, StringComparison.OrdinalIgnoreCase)))
			{
				return "mapbuff.new.id_game_file";
			}
			return Of(modRoot).Any(b => b.Id == typed) ? "mapbuff.new.id_taken" : null;
		}

		/// <summary>An id made from a name typed (its words run together, each after the first starting with a capital, as the game's ids are; other letters left out), or "mapBuff".</summary>
		public static string IdFrom(string name)
		{
			string[] words = Regex.Split((name ?? "").Trim(), "[^A-Za-z0-9]+").Where(w => w.Length > 0).ToArray();
			string id = string.Concat(words.Select((w, i) => i == 0 ? w.Substring(0, 1).ToLowerInvariant() + w.Substring(1) : w.Substring(0, 1).ToUpperInvariant() + w.Substring(1)));
			id = Regex.Replace(id, "^[^A-Za-z]+", "");
			return id.Length == 0 ? "mapBuff" : id;
		}

		/// <summary>The image name a buff's own icon picture goes by (mapbuff_ and its id, made safe for a file).</summary>
		public static string OwnIconName(string id)
		{
			return IconPrefix + new string((id ?? "").Select(c => char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-' ? c : '_').ToArray());
		}

		private static IEnumerable<string> Files(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return Enumerable.Empty<string>();
			}
			return ContentPackages.ModFoldersOnDisk(SystemFolder, modRoot).Where(Directory.Exists).Distinct().SelectMany(folder => Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal)).Select(Path.GetFullPath).ToList();
		}
	}
}
