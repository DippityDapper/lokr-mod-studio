using System;
using System.Collections.Generic;
using System.IO;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The program's own settings, kept apart from the game's as {"modsFolder": folder, "language": code, ...} in studio-settings.json in its settings folder; settings it doesn't know are kept when it saves, and a broken file is passed over with a warning (and replaced on the next save).</summary>
	public static partial class StudioSettings
	{
		/// <summary>The settings file's name in the program's settings folder.</summary>
		public const string FileName = "studio-settings.json";

		/// <summary>The key of the mods folder used last.</summary>
		private const string ModsFolderKey = "modsFolder";

		/// <summary>The key of the language picked last.</summary>
		private const string LanguageKey = "language";

		/// <summary>The settings file set, or null for the default.</summary>
		private static string path;

		/// <summary>The settings as read from the file, or null until they are next needed.</summary>
		private static JSONNode read;

		/// <summary>The settings file: Application.persistentDataPath/studio-settings.json unless set (tests and picture runs point it elsewhere; null for the default again); setting it reads the file afresh on next use.</summary>
		public static string Path
		{
			get
			{
				return path ?? System.IO.Path.Combine(Application.persistentDataPath, FileName);
			}
			set
			{
				path = value;
				read = null;
			}
		}

		/// <summary>The mods folder used last, a full path (no separator at its end), or null; setting it (null or blank to forget it) saves the file.</summary>
		public static string ModsFolder
		{
			get
			{
				string folder = Settings.HasKey(ModsFolderKey) ? Settings[ModsFolderKey].Value : null;
				return string.IsNullOrWhiteSpace(folder) ? null : folder;
			}
			set
			{
				if (string.IsNullOrWhiteSpace(value))
				{
					Settings.Remove(ModsFolderKey);
				}
				else
				{
					Settings[ModsFolderKey] = ModsFolders.Full(value);
				}
				Save();
			}
		}

		/// <summary>The code of the language picked last in the program (StudioText), or null; setting it (null or blank to forget it) saves the file.</summary>
		public static string Language
		{
			get
			{
				string code = Settings.HasKey(LanguageKey) ? Settings[LanguageKey].Value : null;
				return string.IsNullOrWhiteSpace(code) ? null : code.Trim();
			}
			set
			{
				if (string.IsNullOrWhiteSpace(value))
				{
					Settings.Remove(LanguageKey);
				}
				else
				{
					Settings[LanguageKey] = value.Trim();
				}
				Save();
			}
		}

		/// <summary>How loud the program plays the sounds it previews, 0 to 1 (0.8 until set); setting it saves the file.</summary>
		public static float SoundVolume
		{
			get
			{
				return Settings.HasKey(SoundVolumeKey) && Settings[SoundVolumeKey].IsNumber ? Mathf.Clamp01(Settings[SoundVolumeKey].AsFloat) : 0.8f;
			}
			set
			{
				Settings[SoundVolumeKey] = Mathf.Round(Mathf.Clamp01(value) * 100f) / 100f;
				Save();
			}
		}

		/// <summary>Whether the program's sound previews are muted; setting it saves the file.</summary>
		public static bool SoundMuted
		{
			get
			{
				return Settings.HasKey(SoundMutedKey) && Settings[SoundMutedKey].AsBool;
			}
			set
			{
				if (value)
				{
					Settings[SoundMutedKey] = true;
				}
				else
				{
					Settings.Remove(SoundMutedKey);
				}
				Save();
			}
		}

		/// <summary>Whether test fights the program starts in the game (Try in game, Play test) skip the fight's intro and run fast until the party's first turn (true until set); setting it saves the file.</summary>
		public static bool QuickTestFights
		{
			get
			{
				return !Settings.HasKey(QuickTestFightsKey) || Settings[QuickTestFightsKey].AsBool;
			}
			set
			{
				if (value)
				{
					Settings.Remove(QuickTestFightsKey);
				}
				else
				{
					Settings[QuickTestFightsKey] = false;
				}
				Save();
			}
		}

		/// <summary>The key of whether test fights start quickly.</summary>
		private const string QuickTestFightsKey = "quickTestFights";

		/// <summary>The key of the previews' loudness.</summary>
		private const string SoundVolumeKey = "soundVolume";

		/// <summary>The key of the previews being muted.</summary>
		private const string SoundMutedKey = "soundMuted";

		/// <summary>A setting another part of the program keeps under its own key (the file picker's), or null when there is none.</summary>
		public static JSONNode Get(string key)
		{
			return Settings.HasKey(key) ? Settings[key] : null;
		}

		/// <summary>Keeps a setting under its own key (null to forget it) and saves the file.</summary>
		public static void Set(string key, JSONNode value)
		{
			if (value == null)
			{
				Settings.Remove(key);
			}
			else
			{
				Settings[key] = value;
			}
			Save();
		}

		/// <summary>The settings as read from the file (once after Path is set), an empty object when there is none or it can't be read.</summary>
		private static JSONNode Settings
		{
			get
			{
				if (read == null)
				{
					read = Load();
				}
				return read;
			}
		}

		/// <summary>The file's settings, or an empty object (with a warning when the file is there but isn't a readable JSON object).</summary>
		private static JSONNode Load()
		{
			string file = Path;
			try
			{
				if (!File.Exists(file))
				{
					return new JSONObject();
				}
				JSONNode settings = JSONNode.Parse(File.ReadAllText(file));
				if (settings != null && settings.IsObject)
				{
					return settings;
				}
				Debug.LogWarning("Studio settings: " + file + " isn't a JSON object; starting from none");
			}
			catch (Exception exception)
			{
				Debug.LogWarning("Studio settings: " + file + " could not be read (" + exception.Message + "); starting from none");
			}
			return new JSONObject();
		}

		/// <summary>Why the settings couldn't be saved the last time (in Mod Studio's words, the file named whole, and how to let it), or null once they were: what was set is used until the program closes, but not kept.</summary>
		public static string Problem { get; private set; }

		/// <summary>Why the settings can't be saved now (the computer won't let Mod Studio write the file, or make one beside it to write through), checked without changing anything, in Mod Studio's words; null when they can.</summary>
		public static string CantSave()
		{
			List<string> blocked = ModChange.Blocked(new[] { Path, Path + ".writing" }, null);
			return blocked.Count == 0 ? null : ModChange.Said(new ModChangeBlocked(blocked, null), null);
		}

		/// <summary>Writes the settings to the file, making its folder when missing, whole or not at all (through a temporary file, refused first when the computer won't let it be written); never throws: when it can't, Problem says why (logged once) and the settings set are used until the program closes.</summary>
		private static void Save()
		{
			string file = Path;
			try
			{
				string folder = System.IO.Path.GetDirectoryName(file);
				ModChange.Check(new[] { file, file + ".writing" }, null, null);
				if (!string.IsNullOrEmpty(folder))
				{
					Directory.CreateDirectory(folder);
				}
				Art.FlipbookWriter.WriteIfChanged(file, new System.Text.UTF8Encoding(false).GetBytes(Settings.ToString(2) + "\n"));
				Problem = null;
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				if (Problem == null)
				{
					Debug.LogWarning("Studio settings: " + file + " could not be written (" + exception.Message + "); the settings are used until the program closes");
				}
				Problem = ModChange.Said(exception, null);
			}
		}
	}
}
