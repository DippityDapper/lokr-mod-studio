using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lokr.Installer
{
	/// <summary>Legends of Kingdom Rush as Steam installed it: its folder, found through Steam's own library list (steamapps/libraryfolders.vdf and the game's appmanifest), the Steam folder whose users' settings hold its launch option, and on Linux the Proton prefix the game runs in.</summary>
	internal sealed class SteamGame
	{
		/// <summary>The game's Steam app id.</summary>
		internal const string AppId = "1904860";

		/// <summary>The game's folder name under steamapps/common when its manifest doesn't say.</summary>
		private const string DefaultFolder = "Legends of Kingdom Rush";

		/// <summary>The game's folder (where legends.exe is).</summary>
		internal string Folder { get; private set; }

		/// <summary>The Steam folder the game was found through (its userdata holds the launch option), or null when the folder was given.</summary>
		internal string Steam { get; private set; }

		/// <summary>The Steam library the game is in, or null when the folder was given.</summary>
		internal string Library { get; private set; }

		/// <summary>The game's Proton prefix (compatdata/1904860/pfx), or null on Windows or when Steam hasn't made it yet (the game never started).</summary>
		internal string Prefix { get; private set; }

		/// <summary>Whether a folder holds the game.</summary>
		internal static bool IsGame(string folder)
		{
			return folder != null && File.Exists(Path.Combine(folder, "legends.exe")) && Directory.Exists(Path.Combine(folder, "legends_Data"));
		}

		/// <summary>The game at a folder given by the player, with the Steam folder given (or none), its prefix looked for beside it (steamapps/common/../compatdata).</summary>
		internal static SteamGame At(string folder, string steam)
		{
			string full = Path.GetFullPath(folder);
			string library = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(full)));
			return new SteamGame { Folder = full, Steam = steam == null ? null : Path.GetFullPath(steam), Library = library, Prefix = PrefixIn(library) };
		}

		/// <summary>The game in one of Steam's libraries (Steam's own folders on this system, or the one given), or null.</summary>
		internal static SteamGame Find(string steamRoot)
		{
			foreach (string root in steamRoot != null ? new[] { steamRoot } : SteamRoots())
			{
				foreach (string library in Libraries(root))
				{
					string manifest = Path.Combine(library, "steamapps", "appmanifest_" + AppId + ".acf");
					if (!File.Exists(manifest))
					{
						continue;
					}
					string folder = Path.Combine(library, "steamapps", "common", Value(File.ReadAllText(manifest), "installdir") ?? DefaultFolder);
					if (IsGame(folder))
					{
						return new SteamGame { Folder = folder, Steam = Path.GetFullPath(root), Library = library, Prefix = PrefixIn(library) };
					}
				}
			}
			return null;
		}

		/// <summary>A Steam folder's libraries: its own and the ones its libraryfolders.vdf lists, once each.</summary>
		internal static List<string> Libraries(string root)
		{
			List<string> libraries = new List<string>();
			if (!Directory.Exists(root))
			{
				return libraries;
			}
			libraries.Add(root);
			string list = Path.Combine(root, "steamapps", "libraryfolders.vdf");
			if (File.Exists(list))
			{
				libraries.AddRange(Values(File.ReadAllText(list), "path").Select(p => p.Replace("\\\\", "\\")));
			}
			return libraries.Where(Directory.Exists).Select(l => Path.GetFullPath(l).TrimEnd(Path.DirectorySeparatorChar)).Distinct(Platform.IsWindows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal).ToList();
		}

		/// <summary>Where Steam may be installed: the registry's and the default folders on Windows; the native, Flatpak and Snap folders on Linux.</summary>
		internal static IEnumerable<string> SteamRoots()
		{
			if (Platform.IsWindows)
			{
				string registered = Platform.SteamPathFromRegistry();
				if (registered != null)
				{
					yield return registered.Replace('/', '\\');
				}
				yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
				yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam");
				yield break;
			}
			string home = Environment.GetEnvironmentVariable("HOME") ?? "";
			yield return Path.Combine(home, ".local/share/Steam");
			yield return Path.Combine(home, ".steam/steam");
			yield return Path.Combine(home, ".steam/root");
			yield return Path.Combine(home, ".var/app/com.valvesoftware.Steam/.local/share/Steam");
			yield return Path.Combine(home, "snap/steam/common/.local/share/Steam");
		}

		/// <summary>The process names that mean Steam runs (steam on Windows; steam and steamwebhelper on Linux), or the comma-separated LOKR_STEAM_PROCESS_NAMES (tests, whose made-up Steam must not wait for the machine's own), as the builder reads them.</summary>
		internal static List<string> ProcessNames()
		{
			string given = Environment.GetEnvironmentVariable("LOKR_STEAM_PROCESS_NAMES");
			if (given != null)
			{
				return given.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
			}
			return Platform.IsWindows ? new List<string> { "steam.exe" } : new List<string> { "steam", "steamwebhelper" };
		}

		/// <summary>Whether the Steam client runs (it writes its settings back when it quits, over a launch option set meanwhile).</summary>
		internal static bool Running()
		{
			List<string> names = ProcessNames();
			if (Platform.IsWindows)
			{
				return names.Any(n => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(n)).Length > 0);
			}
			return Platform.ProcessNames().Any(names.Contains);
		}

		/// <summary>The game's Proton prefix in a library, or null (Windows, or the game not run yet).</summary>
		private static string PrefixIn(string library)
		{
			if (Platform.IsWindows || library == null)
			{
				return null;
			}
			string prefix = Path.Combine(library, "steamapps", "compatdata", AppId, "pfx");
			return File.Exists(Path.Combine(prefix, "user.reg")) ? prefix : null;
		}

		/// <summary>The first value of a key in Valve's KeyValues text ("key" "value"), or null.</summary>
		private static string Value(string text, string key)
		{
			return Values(text, key).FirstOrDefault();
		}

		private static IEnumerable<string> Values(string text, string key)
		{
			foreach (Match match in Regex.Matches(text, "\"" + Regex.Escape(key) + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase))
			{
				yield return match.Groups[1].Value;
			}
		}
	}
}
