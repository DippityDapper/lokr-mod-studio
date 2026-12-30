using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A folder the program suggests keeping mods in.</summary>
	public sealed class ModsFolderChoice
	{
		/// <summary>The folder, a full path.</summary>
		public string Folder;

		/// <summary>What it is, in plain words ("the moddable game's Mods folder").</summary>
		public string What;

		/// <summary>Whether it is there yet; a folder suggested but missing is made when it is used.</summary>
		public bool Exists;

		/// <summary>The folder of the game on this machine that reads mods from it, or null when none does.</summary>
		public string Game;
	}

	/// <summary>Where the program looks for mods folders on this machine, each a folder or a list of them, so tests use fake ones (as the kit's KitGamePlaces).</summary>
	public sealed class ModsFolderPlaces
	{
		/// <summary>The mods folder used last (StudioSettings.ModsFolder), or null.</summary>
		public string LastUsed;

		/// <summary>Folders holding the games' settings as &lt;company&gt;/&lt;product&gt;/mod-settings.json (~/.config/unity3d on Linux, AppData/LocalLow on Windows, Library/Application Support on macOS).</summary>
		public List<string> Settings = new List<string>();

		/// <summary>Steam's folders (native, ~/.steam, Flatpak, Snap; Program Files on Windows): each a library, or the libraries its libraryfolders.vdf names, whose games' Proton prefixes hold the settings of Windows games run on Linux.</summary>
		public List<string> Steam = new List<string>();

		/// <summary>The user's Documents folder, where a folder of their own is suggested, or null.</summary>
		public string Documents;

		/// <summary>The program's own folder (a player's, beside its data folder; in a moddable copy only its data folder), never a mods folder; null in the Unity editor.</summary>
		public string Own;

		/// <summary>The moddable game the program is part of (its folder, when Mod Studio runs from a moddable copy of the game: CopyGame), whose mods folder comes first among the games', or null.</summary>
		public string Game;
	}

	/// <summary>The folders the program can keep mods in, editing them there directly: the ones it suggests (the one used last, the folders the games on this machine read mods from, a folder of the user's own in Documents) and why a folder can't be one. The games are found as the kit finds the moddable game (KitGame: the games' own mod-settings.json, Steam's libraries and Proton prefixes), and the Steam game too, whose mod loader reads the same mods folder the moddable game does (ModsFolder: the one chosen in its Mods menu, else Mods/ in the game's folder).</summary>
	public static class ModsFolders
	{
		/// <summary>The name of the folder suggested in the user's Documents.</summary>
		public const string DefaultName = "LoKR Mods";

		/// <summary>The settings file a game keeps its mod choices in, in its settings folder (ModSettings), naming the folder it last ran from and the mods folder chosen in its Mods menu.</summary>
		public const string SettingsFile = "mod-settings.json";

		/// <summary>A game's own mods folder, in the game's folder (ContentFileSystem.DefaultModsRoot).</summary>
		public const string GameModsFolder = "Mods";

		/// <summary>The Steam game's app id.</summary>
		public const string SteamAppId = "1904860";

		/// <summary>The Steam game's folder under steamapps/common when its app manifest doesn't name one.</summary>
		public const string SteamGameFolder = "Legends of Kingdom Rush";

		/// <summary>The Steam game's program, in its folder.</summary>
		public const string SteamGameProgram = "legends.exe";

		/// <summary>The Steam game's data folder, in its folder.</summary>
		public const string SteamGameData = "legends_Data";

		/// <summary>The Steam game's mod loader, in its folder, as its installer puts it there.</summary>
		public static readonly string SteamLoader = Path.Combine("BepInEx", "plugins", "LokrSteamLoader", "LokrSteamLoader.dll");

		/// <summary>The company the Legends of Kingdom Rush games are made under, the first line of their app.info.</summary>
		private const string Company = "IronhideGameStudio";

		/// <summary>The folders suggested on this machine (Here).</summary>
		public static List<ModsFolderChoice> Suggestions()
		{
			return Suggestions(Here());
		}

		/// <summary>The folders suggested in these places, each once and none with a Problem: the one used last first, then the folders the games read mods from (Games), then a folder of the user's own in Documents (DefaultName).</summary>
		public static List<ModsFolderChoice> Suggestions(ModsFolderPlaces places)
		{
			List<ModsFolderChoice> games = Games(places).ToList();
			List<ModsFolderChoice> all = new List<ModsFolderChoice>();
			string last = string.IsNullOrWhiteSpace(places.LastUsed) ? null : TryFull(places.LastUsed);
			if (last != null)
			{
				ModsFolderChoice game = games.FirstOrDefault(g => Same(g.Folder, last));
				all.Add(Choice(last, game == null ? StudioText.Get("folders.what.last_used") : StudioText.Get("folders.what.last_used_game", ("what", game.What)), game?.Game));
			}
			all.AddRange(games);
			string documents = string.IsNullOrWhiteSpace(places.Documents) ? null : TryFull(Path.Combine(places.Documents, DefaultName));
			if (documents != null)
			{
				all.Add(Choice(documents, StudioText.Get("folders.what.documents"), null));
			}
			List<ModsFolderChoice> once = new List<ModsFolderChoice>();
			foreach (ModsFolderChoice choice in all)
			{
				if (!once.Any(c => Same(c.Folder, choice.Folder)) && Problem(choice.Folder, places) == null)
				{
					once.Add(choice);
				}
			}
			return once;
		}

		/// <summary>The mods folders the games in these places read, each game once, in this order: the moddable game the program is part of (places.Game), then those their own settings name (the latest written first; the folder chosen in a game's Mods menu, else Mods/ in the folder it last ran from), then the moddable games in Steam's libraries and the Steam game there (its Mods folder). Only the moddable game (its marker, ModdableGame) and the Steam game count, so no other game's folder is suggested.</summary>
		public static IEnumerable<ModsFolderChoice> Games(ModsFolderPlaces places)
		{
			List<ModsFolderChoice> games = GamesFound(places).ToList();
			string copy = string.IsNullOrWhiteSpace(places.Game) ? null : TryFull(places.Game);
			if (copy == null || !IsGame(copy))
			{
				return games;
			}
			ModsFolderChoice own = games.FirstOrDefault(g => g.Game != null && Same(g.Game, copy)) ?? Choice(Path.Combine(copy, GameModsFolder), What(copy, false), copy);
			return new[] { own }.Concat(games.Where(g => g != own)).ToList();
		}

		/// <summary>The games' mods folders found in these places, in Games' order without the program's own game first.</summary>
		private static IEnumerable<ModsFolderChoice> GamesFound(ModsFolderPlaces places)
		{
			List<string> libraries = Libraries(places.Steam).ToList();
			List<string> seen = new List<string>();
			foreach ((string file, JSONNode settings, string prefix) in SettingsFiles(places.Settings.Concat(libraries.SelectMany(ProtonSettingsFolders))).OrderByDescending(s => File.GetLastWriteTimeUtc(s.file)))
			{
				string game = TryFull(FromGame(settings["game"].Value, prefix));
				if (game == null || !IsGame(game) || seen.Any(g => Same(g, game)))
				{
					continue;
				}
				seen.Add(game);
				string chosen = TryFull(FromGame(settings["modsFolder"].Value, prefix));
				yield return Choice(chosen ?? Path.Combine(game, GameModsFolder), What(game, chosen != null), game);
			}
			foreach (string library in libraries)
			{
				foreach (string game in GamesIn(library))
				{
					if (seen.Any(g => Same(g, game)))
					{
						continue;
					}
					seen.Add(game);
					yield return Choice(Path.Combine(game, GameModsFolder), What(game, false), game);
				}
			}
		}

		/// <summary>Why the program can't keep mods in this folder, in plain words in the language in use, or null when it can (a folder not made yet included): no folder or not a full path, a file, this program's own folder, a mod's own folder or one inside a mod, a game's own folder (its mods go in the Mods folder inside it), inside a game's own files (its data folder, replaced when it is updated or built again), another game's or program's folder, or a folder that can't be read.</summary>
		public static string Problem(string folder)
		{
			return Problem(folder, new ModsFolderPlaces { Own = OwnFolder() });
		}

		/// <summary>Problem, with these places (their Own folder).</summary>
		public static string Problem(string folder, ModsFolderPlaces places)
		{
			if (string.IsNullOrWhiteSpace(folder))
			{
				return StudioText.Get("folders.problem.none");
			}
			if (!Path.IsPathRooted(folder))
			{
				return StudioText.Get("folders.problem.not_full");
			}
			string full;
			try
			{
				full = Full(folder);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException || exception is System.Security.SecurityException)
			{
				return StudioText.Get("folders.problem.not_a_path", ("why", exception.Message));
			}
			if (File.Exists(full))
			{
				return StudioText.Get("folders.problem.file");
			}
			if (!string.IsNullOrEmpty(places.Own) && (Same(full, places.Own) || Inside(full, places.Own)))
			{
				return StudioText.Get("folders.problem.own_folder");
			}
			for (DirectoryInfo at = new DirectoryInfo(full); at != null; at = at.Parent)
			{
				if (File.Exists(Path.Combine(at.FullName, StudioMods.ManifestFile)))
				{
					if (!Same(at.FullName, full))
					{
						return StudioText.Get("folders.problem.inside_mod", ("mod", at.FullName));
					}
					return at.Parent == null ? StudioText.Get("folders.problem.mod_folder", ("file", StudioMods.ManifestFile)) : StudioText.Get("folders.problem.mod_folder_parent", ("file", StudioMods.ManifestFile), ("parent", at.Parent.FullName));
				}
			}
			string game = GameAround(full);
			if (game != null)
			{
				string data = ModdableGame.DataFolderOf(game);
				if (!IsLegends(game))
				{
					return StudioText.Get("folders.problem.other_game", ("game", game));
				}
				if (Same(full, game))
				{
					return StudioText.Get("folders.problem.game_folder", ("folder", GameModsFolder), ("path", Path.Combine(game, GameModsFolder)));
				}
				if (data != null && (Same(full, data) || Inside(full, data)))
				{
					return StudioText.Get("folders.problem.game_files", ("data", data), ("path", Path.Combine(game, GameModsFolder)));
				}
			}
			try
			{
				if (Directory.Exists(full))
				{
					Directory.GetDirectories(full);
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return StudioText.Get("folders.problem.unreadable", ("why", exception.Message));
			}
			return null;
		}

		/// <summary>The places on this machine: the folder used last (StudioSettings), the games' settings folders and Steam's folders for this system, the user's Documents and the program's own folder.</summary>
		public static ModsFolderPlaces Here()
		{
			string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			ModsFolderPlaces places = new ModsFolderPlaces { LastUsed = StudioSettings.ModsFolder, Own = OwnFolder(), Game = CopyGame() };
			if (IsWindows)
			{
				places.Settings.Add(Path.Combine(home, "AppData", "LocalLow"));
				foreach (string programs in new[] { Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramFiles") }.Where(p => !string.IsNullOrEmpty(p)))
				{
					places.Steam.Add(Path.Combine(programs, "Steam"));
				}
				places.Documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			}
			else if (Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor)
			{
				places.Settings.Add(Path.Combine(home, "Library", "Application Support"));
				places.Steam.Add(Path.Combine(home, "Library", "Application Support", "Steam"));
				places.Documents = Path.Combine(home, "Documents");
			}
			else
			{
				places.Settings.Add(Path.Combine(ConfigHome(home), "unity3d"));
				places.Steam.Add(Path.Combine(home, ".local", "share", "Steam"));
				places.Steam.Add(Path.Combine(home, ".steam", "steam"));
				places.Steam.Add(Path.Combine(home, ".steam", "root"));
				places.Steam.Add(Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"));
				places.Steam.Add(Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam"));
				places.Steam.Add(Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam"));
				places.Documents = LinuxDocuments(home);
			}
			return places;
		}

		/// <summary>Whether a folder holds a Legends of Kingdom Rush game whose mods folder the program suggests: the moddable game (its marker) or the Steam game.</summary>
		public static bool IsGame(string folder)
		{
			return ModdableGame.MarkerOf(folder) != null || IsSteamGame(folder);
		}

		/// <summary>Whether a folder holds the Steam game (its program and data folder, as its installer looks for them, without the moddable game's marker).</summary>
		public static bool IsSteamGame(string folder)
		{
			return !string.IsNullOrEmpty(folder) && File.Exists(Path.Combine(folder, SteamGameProgram)) && Directory.Exists(Path.Combine(folder, SteamGameData)) && ModdableGame.MarkerOf(folder) == null;
		}

		/// <summary>Whether the Steam game in a folder has its mod loader installed (SteamLoader).</summary>
		public static bool HasLoader(string game)
		{
			return File.Exists(Path.Combine(game, SteamLoader));
		}

		/// <summary>The game folder this folder is or is in (a folder holding a *_Data folder with Unity's app.info), or null.</summary>
		public static string GameAround(string folder)
		{
			for (DirectoryInfo at = new DirectoryInfo(folder); at != null; at = at.Parent)
			{
				if (at.Exists && ModdableGame.DataFolderOf(at.FullName) != null)
				{
					return at.FullName;
				}
			}
			return null;
		}

		/// <summary>Steam's libraries: each folder's libraryfolders.vdf (steamapps/ or config/) names them (itself among them); a folder without one is a library itself. Each once.</summary>
		public static IEnumerable<string> Libraries(IEnumerable<string> steamFolders)
		{
			HashSet<string> seen = new HashSet<string>(IsWindows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
			foreach (string steam in steamFolders.Where(Directory.Exists))
			{
				List<string> named = new[] { Path.Combine(steam, "steamapps", "libraryfolders.vdf"), Path.Combine(steam, "config", "libraryfolders.vdf") }.Where(File.Exists).SelectMany(file => LibraryPaths(ReadText(file))).ToList();
				foreach (string library in (named.Count > 0 ? named : new List<string> { steam }).Where(Directory.Exists))
				{
					string full = TryFull(library);
					if (full != null && seen.Add(full))
					{
						yield return full;
					}
				}
			}
		}

		/// <summary>The library folders a libraryfolders.vdf names: each entry's "path" (today's format), or each numbered value of the root block (the older one).</summary>
		public static List<string> LibraryPaths(string vdf)
		{
			List<string> tokens = VdfTokens(vdf);
			List<string> paths = new List<string>();
			int depth = 0;
			for (int i = 0; i < tokens.Count; i++)
			{
				if (tokens[i] == "{")
				{
					depth++;
					continue;
				}
				if (tokens[i] == "}")
				{
					depth--;
					continue;
				}
				if (i + 1 >= tokens.Count || tokens[i + 1] == "{" || tokens[i + 1] == "}")
				{
					continue;
				}
				if (tokens[i].Equals("path", StringComparison.OrdinalIgnoreCase) || depth == 1 && tokens[i].Length > 0 && tokens[i].All(char.IsDigit))
				{
					paths.Add(tokens[i + 1].Replace("\\\\", "\\"));
				}
				i++;
			}
			return paths;
		}

		/// <summary>A folder a game wrote into its settings, on this machine: as written, or for a Windows game run through Proton (a prefix given), its drive letter as Proton maps it (Z: the root, C: the prefix's drive_c, others through its dosdevices); null for none.</summary>
		public static string FromGame(string written, string prefix)
		{
			if (string.IsNullOrEmpty(written))
			{
				return null;
			}
			if (prefix == null || written.Length < 2 || written[1] != ':')
			{
				return written;
			}
			string drive = char.ToLowerInvariant(written[0]) + ":";
			string rest = written.Substring(2).Replace('\\', '/').TrimStart('/');
			string root = drive == "z:" ? "/" : drive == "c:" ? Path.Combine(prefix, "drive_c") : Path.Combine(prefix, "dosdevices", drive);
			return Path.Combine(root, rest.Replace('/', Path.DirectorySeparatorChar));
		}

		/// <summary>What a game's mods folder is, in plain words in the language in use: the moddable game's or the Steam game's, chosen in its Mods menu or its own.</summary>
		private static string What(string game, bool chosen)
		{
			bool moddable = ModdableGame.MarkerOf(game) != null;
			string what;
			if (moddable)
			{
				what = chosen ? StudioText.Get("folders.what.moddable_chosen") : StudioText.Get("folders.what.moddable_own", ("folder", GameModsFolder));
			}
			else
			{
				what = chosen ? StudioText.Get("folders.what.steam_chosen") : StudioText.Get("folders.what.steam_own", ("folder", GameModsFolder));
			}
			return what;
		}

		/// <summary>The games in a Steam library whose mods folders are suggested: the moddable games in steamapps/common (by name), then the Steam game (in the folder its app manifest names, else SteamGameFolder) only when the retired Steam loader is installed in it (HasLoader), since nothing else reads its Mods folder.</summary>
		private static List<string> GamesIn(string library)
		{
			string common = Path.Combine(library, "steamapps", "common");
			List<string> games = SubfoldersOf(common).OrderBy(g => g, StringComparer.Ordinal).Where(g => ModdableGame.MarkerOf(g) != null).Select(TryFull).Where(g => g != null).ToList();
			string steam = TryFull(Path.Combine(common, InstallFolder(library) ?? SteamGameFolder));
			if (steam != null && IsSteamGame(steam) && HasLoader(steam))
			{
				games.Add(steam);
			}
			return games;
		}

		/// <summary>The folder the Steam game's app manifest in a library names (its "installdir"), or null.</summary>
		private static string InstallFolder(string library)
		{
			string manifest = Path.Combine(library, "steamapps", "appmanifest_" + SteamAppId + ".acf");
			List<string> tokens = File.Exists(manifest) ? VdfTokens(ReadText(manifest)) : new List<string>();
			for (int i = 0; i + 1 < tokens.Count; i++)
			{
				if (tokens[i].Equals("installdir", StringComparison.OrdinalIgnoreCase) && tokens[i + 1] != "{" && tokens[i + 1] != "}" && tokens[i + 1].Trim().Length > 0)
				{
					return tokens[i + 1].Trim();
				}
			}
			return null;
		}

		/// <summary>Whether a game folder holds a Legends of Kingdom Rush game: the moddable game's marker, the Steam game, or Unity's app.info naming the game's company and a product called Legends.</summary>
		private static bool IsLegends(string game)
		{
			if (IsGame(game))
			{
				return true;
			}
			string data = ModdableGame.DataFolderOf(game);
			string[] info = data == null ? new string[0] : ReadText(Path.Combine(data, ModdableGame.AppInfoFile)).Split('\n').Select(line => line.Trim()).ToArray();
			return info.Length >= 2 && info[0] == Company && info[1].StartsWith("Legends", StringComparison.Ordinal);
		}

		/// <summary>A Valve KeyValues text as its tokens: quoted strings (quotes taken off) and braces.</summary>
		private static List<string> VdfTokens(string vdf)
		{
			List<string> tokens = new List<string>();
			for (int i = 0; i < vdf.Length; i++)
			{
				char c = vdf[i];
				if (c == '{' || c == '}')
				{
					tokens.Add(c.ToString());
				}
				else if (c == '"')
				{
					StringBuilder token = new StringBuilder();
					for (i++; i < vdf.Length && vdf[i] != '"'; i++)
					{
						if (vdf[i] == '\\' && i + 1 < vdf.Length)
						{
							token.Append(vdf[i]);
							i++;
						}
						token.Append(vdf[i]);
					}
					tokens.Add(token.ToString());
				}
				else if (c == '/' && i + 1 < vdf.Length && vdf[i + 1] == '/')
				{
					while (i < vdf.Length && vdf[i] != '\n')
					{
						i++;
					}
				}
			}
			return tokens;
		}

		/// <summary>The settings folders of the Windows games a library runs through Proton: each prefix's AppData/LocalLow.</summary>
		private static IEnumerable<string> ProtonSettingsFolders(string library)
		{
			return SubfoldersOf(Path.Combine(library, "steamapps", "compatdata")).OrderBy(p => p, StringComparer.Ordinal).Select(p => Path.Combine(p, "pfx", "drive_c", "users", "steamuser", "AppData", "LocalLow")).Where(Directory.Exists);
		}

		/// <summary>Every readable mod-settings.json naming a game, under these folders as &lt;company&gt;/&lt;product&gt;/mod-settings.json, with the Proton prefix it is in (null when none).</summary>
		private static IEnumerable<(string file, JSONNode settings, string prefix)> SettingsFiles(IEnumerable<string> folders)
		{
			foreach (string folder in folders.Where(Directory.Exists))
			{
				foreach (string file in SubfoldersOf(folder).SelectMany(company => SubfoldersOf(company)).Select(product => Path.Combine(product, SettingsFile)).Where(File.Exists).OrderBy(f => f, StringComparer.Ordinal))
				{
					JSONNode settings;
					try
					{
						settings = JSONNode.Parse(File.ReadAllText(file));
					}
					catch (Exception)
					{
						continue;
					}
					if (settings != null && settings.IsObject && !string.IsNullOrEmpty(settings["game"].Value))
					{
						yield return (file, settings, PrefixOf(folder));
					}
				}
			}
		}

		/// <summary>The Proton prefix (its pfx folder) a settings folder is in, or null.</summary>
		private static string PrefixOf(string folder)
		{
			string marker = Path.DirectorySeparatorChar + "pfx" + Path.DirectorySeparatorChar + "drive_c" + Path.DirectorySeparatorChar;
			int at = folder.IndexOf(marker, StringComparison.Ordinal);
			return at < 0 ? null : folder.Substring(0, at + 4);
		}

		/// <summary>The user's Documents folder on Linux: the one their desktop names (XDG_DOCUMENTS_DIR in user-dirs.dirs), else ~/Documents.</summary>
		private static string LinuxDocuments(string home)
		{
			const string key = "XDG_DOCUMENTS_DIR=";
			foreach (string line in ReadText(Path.Combine(ConfigHome(home), "user-dirs.dirs")).Split('\n').Select(l => l.Trim()))
			{
				if (!line.StartsWith(key, StringComparison.Ordinal))
				{
					continue;
				}
				string value = line.Substring(key.Length).Trim().Trim('"').Replace("${HOME}", home).Replace("$HOME", home);
				if (Path.IsPathRooted(value) && TryFull(value) != null && !Same(value, home))
				{
					return TryFull(value);
				}
			}
			return Path.Combine(home, "Documents");
		}

		/// <summary>The user's settings folder on Linux: XDG_CONFIG_HOME, else ~/.config.</summary>
		private static string ConfigHome(string home)
		{
			string config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
			return string.IsNullOrEmpty(config) ? Path.Combine(home, ".config") : config;
		}

		/// <summary>The program's own folder when it runs as a player (OwnFolderOf its data folder), null in the Unity editor.</summary>
		private static string OwnFolder()
		{
			return Application.isEditor ? null : OwnFolderOf(Application.dataPath);
		}

		/// <summary>A player's own folder, from its data folder: the folder beside it, or in a moddable copy of the game (that folder holding the moddable game: CopyGameOf) only the data folder, so the game's Mods folder beside it can be the mods folder.</summary>
		public static string OwnFolderOf(string dataFolder)
		{
			string beside = string.IsNullOrEmpty(dataFolder) ? null : Directory.GetParent(Path.GetFullPath(dataFolder))?.FullName;
			return CopyGameOf(beside) != null ? Path.GetFullPath(dataFolder) : beside;
		}

		/// <summary>The moddable game the program is part of: its folder when the program runs from a moddable copy of the game (CopyGameOf the folder beside its data folder), else null (the program on its own, the Unity editor).</summary>
		public static string CopyGame()
		{
			return Application.isEditor ? null : CopyGameOf(Directory.GetParent(Application.dataPath)?.FullName);
		}

		/// <summary>A program folder as a moddable game: the folder itself when it holds the moddable game (its marker, ModdableGame), else null.</summary>
		public static string CopyGameOf(string programFolder)
		{
			return !string.IsNullOrEmpty(programFolder) && ModdableGame.MarkerOf(programFolder) != null ? Path.GetFullPath(programFolder) : null;
		}

		/// <summary>The mods folder the program opens with when none was chosen yet: in a moddable copy of the game, the game's own Mods folder beside it (made when missing); else null (the choice of folder is shown).</summary>
		public static string CopyMods()
		{
			string game = CopyGame();
			if (game == null)
			{
				return null;
			}
			string mods = Path.Combine(game, GameModsFolder);
			try
			{
				Directory.CreateDirectory(mods);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("Studio: couldn't make the copy's mods folder " + mods + ": " + exception.Message);
				return null;
			}
			return Problem(mods) == null ? mods : null;
		}

		/// <summary>Whether the program runs on Windows, whose paths ignore case.</summary>
		private static bool IsWindows => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

		/// <summary>A suggestion of a folder (a full path), saying whether it is there yet.</summary>
		private static ModsFolderChoice Choice(string folder, string what, string game)
		{
			return new ModsFolderChoice { Folder = folder, What = what, Exists = Directory.Exists(folder), Game = game };
		}

		/// <summary>The folders in a folder, none when it is missing or can't be read.</summary>
		private static string[] SubfoldersOf(string folder)
		{
			try
			{
				return Directory.Exists(folder) ? Directory.GetDirectories(folder) : new string[0];
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return new string[0];
			}
		}

		/// <summary>A file's text, empty when it is missing or can't be read.</summary>
		private static string ReadText(string file)
		{
			try
			{
				return File.Exists(file) ? File.ReadAllText(file) : "";
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return "";
			}
		}

		/// <summary>A path in full, without a separator at its end unless it is a drive's root.</summary>
		internal static string Full(string path)
		{
			string full = Path.GetFullPath(path);
			string root = Path.GetPathRoot(full) ?? "";
			return full.Length > root.Length ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : full;
		}

		/// <summary>A path in full (Full), or null when it is none or not one this computer can use.</summary>
		private static string TryFull(string path)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return null;
			}
			try
			{
				return Full(path);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException || exception is System.Security.SecurityException)
			{
				return null;
			}
		}

		/// <summary>Whether two paths are the same folder (ignoring case on Windows).</summary>
		private static bool Same(string a, string b)
		{
			string left = a == null ? null : TryFull(a);
			string right = b == null ? null : TryFull(b);
			return left != null && right != null && string.Equals(left, right, IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
		}

		/// <summary>Whether a folder is inside another (not the same one).</summary>
		private static bool Inside(string folder, string parent)
		{
			string full = TryFull(folder);
			string outer = TryFull(parent);
			if (full == null || outer == null)
			{
				return false;
			}
			string prefix = outer.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ? outer : outer + Path.DirectorySeparatorChar;
			return full.Length > prefix.Length && full.StartsWith(prefix, IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
		}
	}
}
