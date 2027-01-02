using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.Quests
{
	/// <summary>One of the game's own quests as its content has it with no mod over it: its id, the game's file it is in (its name, as the game's folder load keys it), that file's text, and whether the file holds several quests (an array, patched entry by entry by id).</summary>
	public sealed class GameQuest
	{
		public string Id;

		public string File;

		public string FileText;

		public bool InArray;

		/// <summary>Its JSON as the game's file has it (a copy).</summary>
		public JSONObject Definition
		{
			get
			{
				JSONNode root = CharacterJson.Read(FileText);
				JSONNode found = CharacterJson.Missing(root) ? null : root.IsArray ? root.Children.FirstOrDefault(q => q.IsObject && q.HasKey("id") && q["id"].Value == Id) : root;
				return found?.Clone() as JSONObject;
			}
		}
	}

	/// <summary>One of a mod's quests as its files have it: its id, the file it is in (a file of the mod's own, which may hold several, or its patch of one of the game's files), and the game's file it changes (null for one of its own).</summary>
	public sealed class ModQuest
	{
		public string Id;

		public string Path;

		public string GameFile;

		/// <summary>Whether it changes one of the game's quests (its patch of the game's file).</summary>
		public bool ChangesGame => GameFile != null;
	}

	/// <summary>Where a mod's quests are, as the game finds them (QuestJsonLoader.Folder through the content file system: quests/&lt;name&gt;.json at the mod's root, the old layout's balance/quests/ or its packages, a file one quest or an array of them; a file named as one of the game's, name.patch.json, changes the game's); the game's own quests; an id a new quest may have.</summary>
	public static class QuestFiles
	{
		/// <summary>The folder of a mod's quests at its root (the content kind quests).</summary>
		public const string Folder = "quests";

		/// <summary>What a quest's id is made of (as the game's): letters, digits, _ and -, starting with a letter.</summary>
		public static readonly Regex IdPattern = new Regex("^[A-Za-z][A-Za-z0-9_-]*$");

		private const string PatchEnd = ContentFileSystem.PatchSuffix + ".json";

		private static List<GameQuest> game;

		private static ContentSet gameOf;

		/// <summary>The game's own quests (read once a session from its content, no mod's over it), in its files' order.</summary>
		public static IReadOnlyList<GameQuest> Game
		{
			get
			{
				if (game == null || gameOf != StudioContent.Game)
				{
					List<GameQuest> found = new List<GameQuest>();
					using (ContentSet.Use(StudioContent.Game))
					{
						foreach (TextAsset file in ContentPackages.WithPackages(QuestJsonLoader.Folder, Resources.LoadAll<TextAsset>(QuestJsonLoader.Folder)).Where(f => f != null))
						{
							JSONNode root = CharacterJson.Read(file.text);
							if (CharacterJson.Missing(root))
							{
								continue;
							}
							foreach (JSONNode quest in root.IsArray ? root.Children.ToList() : new List<JSONNode> { root })
							{
								string id = quest.IsObject && quest.HasKey("id") ? quest["id"].Value : null;
								if (!string.IsNullOrEmpty(id))
								{
									found.RemoveAll(q => q.Id == id);
									found.Add(new GameQuest { Id = id, File = file.name, FileText = file.text, InArray = root.IsArray });
								}
							}
						}
					}
					game = found;
					gameOf = StudioContent.Game;
				}
				return game;
			}
		}

		/// <summary>One of the game's own quests by id, or null.</summary>
		public static GameQuest GameQuestOf(string id)
		{
			return id == null ? null : Game.FirstOrDefault(q => q.Id == id);
		}

		/// <summary>The mod's quests: those of its own files by id (each file's in its order, files by name), then its changes to the game's (a patch of a file of one quest, which holds only what differs, is that quest's; a file of several, its entries by id).</summary>
		public static List<ModQuest> Of(string modRoot)
		{
			List<ModQuest> found = new List<ModQuest>();
			foreach (string file in Files(modRoot))
			{
				string name = System.IO.Path.GetFileName(file);
				bool patch = name.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase);
				string fileName = patch ? name.Substring(0, name.Length - PatchEnd.Length) : System.IO.Path.GetFileNameWithoutExtension(file);
				JSONNode root;
				try
				{
					root = CharacterJson.Read(File.ReadAllText(file));
				}
				catch (Exception exception) when (ModChange.IsFileProblem(exception))
				{
					Debug.LogWarning("STUDIO_QUEST " + file + " couldn't be read: " + exception.Message);
					continue;
				}
				if (CharacterJson.Missing(root))
				{
					continue;
				}
				foreach (JSONNode quest in root.IsArray ? root.Children.ToList() : new List<JSONNode> { root })
				{
					string id = quest.IsObject && quest.HasKey("id") ? quest["id"].Value : null;
					if (string.IsNullOrEmpty(id) && patch && !root.IsArray)
					{
						id = Game.FirstOrDefault(q => !q.InArray && string.Equals(q.File, fileName, StringComparison.OrdinalIgnoreCase))?.Id;
					}
					if (string.IsNullOrEmpty(id))
					{
						continue;
					}
					string gameFile = patch && string.Equals(GameQuestOf(id)?.File, fileName, StringComparison.OrdinalIgnoreCase) ? GameQuestOf(id).File : null;
					if (patch && gameFile == null || found.Any(q => q.Id == id && q.ChangesGame == (gameFile != null)))
					{
						continue;
					}
					found.Add(new ModQuest { Id = id, Path = file, GameFile = gameFile });
				}
			}
			return found.OrderBy(q => q.ChangesGame ? 1 : 0).ToList();
		}

		/// <summary>The file one of the mod's own quests is in: the one holding it, else quests/&lt;id&gt;.json at its root.</summary>
		public static string PathOf(string modRoot, string id)
		{
			return Of(modRoot).FirstOrDefault(q => !q.ChangesGame && q.Id == id)?.Path ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(modRoot, Folder, id + ".json"));
		}

		/// <summary>The mod's patch of one of the game's quest files: the one it has, else quests/&lt;file&gt;.patch.json at its root.</summary>
		public static string PatchPath(string modRoot, string gameFile)
		{
			string wanted = gameFile + PatchEnd;
			return Files(modRoot).FirstOrDefault(f => string.Equals(System.IO.Path.GetFileName(f), wanted, StringComparison.OrdinalIgnoreCase)) ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(modRoot, Folder, wanted));
		}

		/// <summary>Why an id can't be a new quest's, as a text key (StudioText), or null: none typed, not letters, digits, _ and -, one of the game's quests (change it instead), the name of one of the game's quest files (a file of that name would replace the game's), or a quest the mod has.</summary>
		public static string IdProblem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return "quest.new.id_empty";
			}
			if (!IdPattern.IsMatch(typed))
			{
				return "quest.new.id_letters";
			}
			if (GameQuestOf(typed) != null)
			{
				return "quest.new.id_game";
			}
			if (Game.Any(q => string.Equals(q.File, typed, StringComparison.OrdinalIgnoreCase)))
			{
				return "quest.new.id_game_file";
			}
			return Of(modRoot).Any(q => q.Id == typed) ? "quest.new.id_taken" : null;
		}

		/// <summary>An id made from a name typed (its words run together, each starting with a capital, as the game's quest ids are; other letters left out), or "MyQuest".</summary>
		public static string IdFrom(string name)
		{
			string[] words = Regex.Split((name ?? "").Trim(), "[^A-Za-z0-9]+").Where(w => w.Length > 0).ToArray();
			string id = string.Concat(words.Select(w => w.Substring(0, 1).ToUpperInvariant() + w.Substring(1)));
			id = Regex.Replace(id, "^[^A-Za-z]+", "");
			return id.Length == 0 ? "MyQuest" : id;
		}

		private static IEnumerable<string> Files(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return Enumerable.Empty<string>();
			}
			return ContentPackages.ModFoldersOnDisk(QuestJsonLoader.Folder, modRoot).Where(Directory.Exists).Distinct().SelectMany(folder => Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)).Select(System.IO.Path.GetFullPath).Distinct().ToList();
		}
	}
}
