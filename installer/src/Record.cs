using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Installer
{
	/// <summary>What an install did, kept in the workspace as lokr-install.txt (lines "key value"), so updating and uninstalling know the game, Steam's folder and what was set; and the note in the installer's settings folder naming the workspace.</summary>
	internal sealed class Record
	{
		/// <summary>The record's name in the workspace.</summary>
		internal const string FileName = "lokr-install.txt";

		/// <summary>The note naming the workspace, in the installer's settings folder.</summary>
		internal static string Pointer => Path.Combine(Platform.SettingsFolder, "workspace.txt");

		/// <summary>The installed payload's version line.</summary>
		internal string Version = "";

		/// <summary>When it was installed (or last updated), local time.</summary>
		internal string Installed = "";

		/// <summary>The Steam game's folder it was made from.</summary>
		internal string Game = "";

		/// <summary>The Steam folder whose users' settings hold the launch option (empty when none was found).</summary>
		internal string Steam = "";

		/// <summary>Steam's Play: "on dev", "on", "off" (not asked for) or "not set" (Steam stayed open).</summary>
		internal string Play = "";

		/// <summary>The downloads the installer fetched into its tools folder, by folder.</summary>
		internal List<string> Tools = new List<string>();

		/// <summary>Whether the Apps and features entry was added (Windows).</summary>
		internal bool AppsEntry;

		/// <summary>The record in a workspace, or null when there is none.</summary>
		internal static Record Read(string workspace)
		{
			string path = Path.Combine(workspace, FileName);
			if (!File.Exists(path))
			{
				return null;
			}
			Record record = new Record();
			foreach (string line in File.ReadAllLines(path))
			{
				int space = line.IndexOf(' ');
				string key = space < 0 ? line : line.Substring(0, space);
				string value = space < 0 ? "" : line.Substring(space + 1);
				switch (key)
				{
				case "version":
					record.Version = value;
					break;
				case "installed":
					record.Installed = value;
					break;
				case "game":
					record.Game = value;
					break;
				case "steam":
					record.Steam = value;
					break;
				case "play":
					record.Play = value;
					break;
				case "tool":
					record.Tools.Add(value);
					break;
				case "apps-entry":
					record.AppsEntry = true;
					break;
				}
			}
			return record;
		}

		/// <summary>Writes the record into the workspace.</summary>
		internal void Write(string workspace)
		{
			List<string> lines = new List<string>
			{
				"# LoKR Moddable installer: what it did here (uninstalling undoes it; keep this file)",
				"version " + Version,
				"installed " + Installed,
				"game " + Game,
				"steam " + Steam,
				"play " + Play,
			};
			lines.AddRange(Tools.Distinct().Select(t => "tool " + t));
			if (AppsEntry)
			{
				lines.Add("apps-entry");
			}
			File.WriteAllLines(Path.Combine(workspace, FileName), lines);
		}

		/// <summary>The workspace the note names, or null.</summary>
		internal static string NotedWorkspace()
		{
			try
			{
				return File.Exists(Pointer) ? File.ReadAllText(Pointer).Trim() : null;
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>Notes the workspace in the installer's settings folder.</summary>
		internal static void Note(string workspace)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(Pointer));
			File.WriteAllText(Pointer, workspace + "\n");
		}

		/// <summary>Removes the note (and the settings folder and the one holding it when they are then empty).</summary>
		internal static void Forget()
		{
			if (File.Exists(Pointer))
			{
				File.Delete(Pointer);
			}
			string folder = Path.GetDirectoryName(Pointer);
			for (int i = 0; i < 2 && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any(); i++)
			{
				Directory.Delete(folder);
				folder = Path.GetDirectoryName(folder);
			}
		}
	}
}
