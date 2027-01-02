using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Encounters;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.Encounters
{
	/// <summary>One of a mod's encounter files: the encounter's id, its file, and whether it changes one of the game's (a patch, name.patch.json, holding only what differs).</summary>
	public sealed class ModEncounter
	{
		public string Id;

		public string Path;

		public bool ChangesGame;
	}

	/// <summary>Where encounters are: the game's own (one JSON file each, by id, as the game's content reads them), a mod's (its encounters/ files: its own, and name.patch.json changing one of the game's), where a new one or a patch is written, and which ids a new one may take.</summary>
	public static class EncounterFiles
	{
		/// <summary>The folder a mod's new encounters are written in (the package kind).</summary>
		public const string Folder = "encounters";

		/// <summary>How a patch of a game file ends.</summary>
		public const string PatchEnd = ".patch.json";

		/// <summary>What a new encounter's id may be: a letter, then letters, digits, _ and -.</summary>
		public static readonly Regex IdPattern = new Regex("^[A-Za-z][A-Za-z0-9_-]*$");

		private static Dictionary<string, string> game;

		private static ContentSet gameOf;

		/// <summary>The game's encounter files' text by id (the default script left out), read once a session.</summary>
		public static IReadOnlyDictionary<string, string> Game
		{
			get
			{
				if (game == null || gameOf != StudioContent.Game)
				{
					Dictionary<string, string> read = new Dictionary<string, string>(StringComparer.Ordinal);
					try
					{
						using (ContentSet.Use(StudioContent.Game))
						{
							foreach (KeyValuePair<string, TextAsset> file in EncounterJsonLoader.Files())
							{
								if (file.Key != EncounterJsonLoader.DefaultScript && file.Value != null)
								{
									read[file.Key] = file.Value.text;
								}
							}
						}
					}
					catch (Exception exception) when (!(exception is OutOfMemoryException))
					{
						Debug.LogWarning("STUDIO_ENCOUNTER the game's encounters can't be read: " + exception.Message);
					}
					game = read;
					gameOf = StudioContent.Game;
				}
				return game;
			}
		}

		/// <summary>The game's encounter ids, in order.</summary>
		public static List<string> GameIds => Game.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

		/// <summary>One of the game's encounters as its file reads (a fresh tree), or null when the game has none of that id or it isn't JSON.</summary>
		public static JSONObject GameEncounter(string id)
		{
			return id != null && Game.TryGetValue(id, out string text) ? CharacterJson.Read(text) as JSONObject : null;
		}

		/// <summary>The mod's encounter files: its own (by the file's name) first, then its changes to the game's (name.patch.json of a game encounter), each id once.</summary>
		public static List<ModEncounter> Of(string modRoot)
		{
			List<ModEncounter> found = new List<ModEncounter>();
			foreach (string file in Files(modRoot))
			{
				string name = System.IO.Path.GetFileName(file);
				bool patch = name.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase);
				string id = patch ? name.Substring(0, name.Length - PatchEnd.Length) : System.IO.Path.GetFileNameWithoutExtension(file);
				if (patch && !Game.ContainsKey(id) || found.Any(e => e.Id == id && e.ChangesGame == patch))
				{
					continue;
				}
				found.Add(new ModEncounter { Id = id, Path = file, ChangesGame = patch });
			}
			return found.OrderBy(e => e.ChangesGame ? 1 : 0).ThenBy(e => e.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The file of one of the mod's own encounters: the one it has, else encounters/&lt;id&gt;.json at its root.</summary>
		public static string PathOf(string modRoot, string id)
		{
			return Of(modRoot).FirstOrDefault(e => !e.ChangesGame && e.Id == id)?.Path ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(modRoot, Folder, id + ".json"));
		}

		/// <summary>The mod's patch of one of the game's encounters: the one it has, else encounters/&lt;id&gt;.patch.json at its root.</summary>
		public static string PatchPath(string modRoot, string id)
		{
			return Of(modRoot).FirstOrDefault(e => e.ChangesGame && e.Id == id)?.Path ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(modRoot, Folder, id + PatchEnd));
		}

		/// <summary>A battlefield's board.json in the mod (its folder as the battlefield screen finds it, else assets/templates/&lt;name&gt;/ at its root), whether it is there or not.</summary>
		public static string BoardPath(string modRoot, string battlefield)
		{
			return System.IO.Path.GetFullPath(System.IO.Path.Combine(Battlefields.BattlefieldFiles.FolderOf(modRoot, battlefield ?? ""), ModAssets.BoardFile));
		}

		/// <summary>The mod's own battlefields (its places to fight, as the battlefield screen lists them), by name.</summary>
		public static List<string> OwnBattlefields(string modRoot)
		{
			return Battlefields.BattlefieldFiles.Of(modRoot).Select(f => f.Id).ToList();
		}

		/// <summary>Why an id can't be a new encounter's, as a text key (StudioText), or null: none typed, not letters, digits, _ and -, one of the game's (change it instead), or one the mod has.</summary>
		public static string IdProblem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return "encounters.new.id_empty";
			}
			if (!IdPattern.IsMatch(typed))
			{
				return "encounters.new.id_letters";
			}
			if (Game.ContainsKey(typed))
			{
				return "encounters.new.id_game";
			}
			return Of(modRoot).Any(e => e.Id == typed) || Battlefields.BattlefieldFiles.Taken(modRoot, typed) ? "encounters.new.id_taken" : null;
		}

		/// <summary>An id made from a name typed, as the game's encounter ids are (combat_ then its words run together, the first in lower case, the others starting with a capital), or combat_myFight.</summary>
		public static string IdFrom(string name)
		{
			string[] words = Regex.Split((name ?? "").Trim(), "[^A-Za-z0-9]+").Where(w => w.Length > 0).ToArray();
			if (words.Length == 0)
			{
				return "combat_myFight";
			}
			string joined = words[0].Substring(0, 1).ToLowerInvariant() + words[0].Substring(1) + string.Concat(words.Skip(1).Select(w => w.Substring(0, 1).ToUpperInvariant() + w.Substring(1)));
			return "combat_" + Regex.Replace(joined, "^[^A-Za-z]+", "");
		}

		/// <summary>Forgets the game's encounters read (tests).</summary>
		public static void Forget()
		{
			game = null;
			gameOf = null;
		}

		private static IEnumerable<string> Files(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return Enumerable.Empty<string>();
			}
			return ContentPackages.ModFoldersOnDisk(EncounterJsonLoader.Folder, modRoot).Where(Directory.Exists).Distinct().SelectMany(folder => Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)).Select(System.IO.Path.GetFullPath).Distinct().ToList();
		}
	}
}
