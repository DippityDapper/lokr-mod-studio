using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Lokr.Installer
{
	/// <summary>The Steam saves copied over on a first install: the Steam game's saves (its save folder and Steam Cloud's local copy, the newest of each slot by the save's own timestamp) copied once into the modded copy's save folder beside it, only while the copy has none. The Steam side is only read; the game's SYNC STEAM SAVES (the slots screen) does the same later, wiping the copy's slots after a backup.</summary>
	internal static class SteamSaves
	{
		/// <summary>The modded copy's product folder, beside the Steam game's (the builder's identity step).</summary>
		internal const string CopyProduct = "Legends Moddable";

		/// <summary>The Steam game's product folder.</summary>
		internal const string SteamProduct = "Legends";

		/// <summary>The save slots the game shows.</summary>
		internal static readonly int[] Slots = { 1, 2, 3 };

		/// <summary>The games' company folder under LocalLow, holding both product folders (on Windows under the user's profile; on Linux in the game's Proton prefix, where the modded copy runs too), or null (Linux without the prefix).</summary>
		internal static string Company(SteamGame game)
		{
			if (Platform.IsWindows)
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "IronhideGameStudio");
			}
			return game?.Prefix == null ? null : Path.Combine(game.Prefix, "drive_c", "users", "steamuser", "AppData", "LocalLow", "IronhideGameStudio");
		}

		/// <summary>Steam Cloud's local copies of the game's saves: each account's userdata/ACCOUNT/1904860/remote in a Steam folder.</summary>
		internal static List<string> CloudFolders(string steam)
		{
			string userdata = steam == null ? null : Path.Combine(steam, "userdata");
			if (userdata == null || !Directory.Exists(userdata))
			{
				return new List<string>();
			}
			return Directory.GetDirectories(userdata).OrderBy(a => a, StringComparer.Ordinal).Select(a => Path.Combine(a, SteamGame.AppId, "remote")).Where(Directory.Exists).ToList();
		}

		/// <summary>A slot's file in a save folder.</summary>
		internal static string SlotFile(string folder, int slot)
		{
			return Path.Combine(folder, "slot_" + slot + "_steam.json");
		}

		/// <summary>Whether a save folder has any slot.</summary>
		internal static bool HasSaves(string folder)
		{
			return folder != null && Slots.Any(s => File.Exists(SlotFile(folder, s)));
		}

		/// <summary>The newest file of each slot among the Steam game's save folder (slot_N_steam.json, slot_N_cloud_steam.json) and Steam Cloud's folders (slot_N), by the save's own timestamp; a slot whose newest is a deleted marker, or with none, is left out.</summary>
		internal static Dictionary<int, string> Newest(string steamFolder, IEnumerable<string> clouds)
		{
			Dictionary<int, string> newest = new Dictionary<int, string>();
			foreach (int slot in Slots)
			{
				List<string> files = new List<string>();
				if (steamFolder != null)
				{
					files.Add(Path.Combine(steamFolder, "slot_" + slot + "_steam.json"));
					files.Add(Path.Combine(steamFolder, "slot_" + slot + "_cloud_steam.json"));
				}
				files.AddRange(clouds.Select(c => Path.Combine(c, "slot_" + slot)));
				long best = 0;
				string pick = null;
				bool deleted = false;
				foreach (string file in files.Where(File.Exists))
				{
					if (Header(ReadShared(file), out long timestamp, out bool gone) && timestamp > best)
					{
						best = timestamp;
						pick = file;
						deleted = gone;
					}
				}
				if (pick != null && !deleted)
				{
					newest[slot] = pick;
				}
			}
			return newest;
		}

		/// <summary>Copies the newest of each slot into the copy's save folder, only when it has no saves yet (never over the copy's own); returns the slots brought.</summary>
		internal static List<int> BringOnce(string steamFolder, IEnumerable<string> clouds, string copyFolder)
		{
			if (HasSaves(copyFolder))
			{
				return new List<int>();
			}
			Dictionary<int, string> newest = Newest(steamFolder, clouds);
			if (newest.Count == 0)
			{
				return new List<int>();
			}
			Directory.CreateDirectory(copyFolder);
			foreach (KeyValuePair<int, string> slot in newest.OrderBy(s => s.Key))
			{
				File.WriteAllText(SlotFile(copyFolder, slot.Key), ReadShared(slot.Value));
			}
			return newest.Keys.OrderBy(s => s).ToList();
		}

		/// <summary>A save's top-level timestamp and whether it is a deleted marker; false when it has no timestamp (not a save).</summary>
		internal static bool Header(string json, out long timestamp, out bool deleted)
		{
			timestamp = 0;
			deleted = false;
			if (string.IsNullOrEmpty(json))
			{
				return false;
			}
			int depth = 0;
			for (int i = 0; i < json.Length; i++)
			{
				char c = json[i];
				if (c == '{' || c == '[')
				{
					depth++;
				}
				else if (c == '}' || c == ']')
				{
					depth--;
				}
				else if (c == '"')
				{
					int end = i + 1;
					while (end < json.Length && json[end] != '"')
					{
						end += json[end] == '\\' ? 2 : 1;
					}
					if (end >= json.Length)
					{
						return false;
					}
					string word = json.Substring(i + 1, end - i - 1);
					i = end;
					int at = Skip(json, i + 1);
					if (depth != 1 || at >= json.Length || json[at] != ':')
					{
						continue;
					}
					at = Skip(json, at + 1);
					if (word == "timestamp")
					{
						int stop = at;
						while (stop < json.Length && (char.IsDigit(json[stop]) || json[stop] == '-' || json[stop] == '.' || json[stop] == 'e' || json[stop] == 'E' || json[stop] == '+'))
						{
							stop++;
						}
						if (double.TryParse(json.Substring(at, stop - at), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
						{
							timestamp = (long)value;
						}
					}
					else if (word == "deleted")
					{
						deleted = string.CompareOrdinal(json, at, "true", 0, 4) == 0;
					}
				}
			}
			return timestamp > 0;
		}

		private static int Skip(string text, int at)
		{
			while (at < text.Length && char.IsWhiteSpace(text[at]))
			{
				at++;
			}
			return at;
		}

		/// <summary>A file's text, opened for reading only (the Steam game or Steam may have it open).</summary>
		private static string ReadShared(string file)
		{
			try
			{
				using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
				using (StreamReader reader = new StreamReader(stream))
				{
					return reader.ReadToEnd();
				}
			}
			catch (IOException)
			{
				return null;
			}
			catch (UnauthorizedAccessException)
			{
				return null;
			}
		}
	}
}
