using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio.Scripts
{
	/// <summary>The code editor a script opened from Mod Studio goes to: the one the settings name (studio-settings.json "codeEditor": a program, or a command with {file}, {line} and {folder} in it), else Visual Studio Code or VSCodium where it is installed (the scripts folder opened as its folder, so the project file beside the scripts gives completion, at the file's line), else the computer's own program for .cs files. Starting it goes through Launch, which tests replace (no editor is started in tests).</summary>
	public static class ScriptEditors
	{
		/// <summary>The settings key naming the code editor.</summary>
		public const string SettingsKey = "codeEditor";

		/// <summary>Starts a program; returns why it couldn't, or null. Replaced by tests.</summary>
		public static Func<ProcessStartInfo, string> Launch = Run;

		/// <summary>The last program asked to open a script, for tests and logs.</summary>
		public static ProcessStartInfo Last { get; private set; }

		/// <summary>Visual Studio Code's and VSCodium's commands on Linux and macOS, in the order they are looked for.</summary>
		public static readonly IReadOnlyList<string> Commands = new[] { "code", "codium", "code-oss", "vscodium" };

		/// <summary>Where Visual Studio Code or VSCodium is installed off PATH, by platform: Flatpak's and Snap's commands on Linux (under a home folder), the user's and the computer's programs on Windows, the applications on macOS.</summary>
		public static IEnumerable<string> Places(RuntimePlatform platform, string home, string localAppData, string programFiles)
		{
			switch (platform)
			{
				case RuntimePlatform.WindowsPlayer:
				case RuntimePlatform.WindowsEditor:
					foreach (string root in new[] { localAppData != null ? Path.Combine(localAppData, "Programs") : null, programFiles }.Where(r => !string.IsNullOrEmpty(r)))
					{
						yield return Path.Combine(root, "Microsoft VS Code", "Code.exe");
						yield return Path.Combine(root, "VSCodium", "VSCodium.exe");
					}
					break;
				case RuntimePlatform.OSXPlayer:
				case RuntimePlatform.OSXEditor:
					yield return "/Applications/Visual Studio Code.app/Contents/Resources/app/bin/code";
					yield return "/Applications/VSCodium.app/Contents/Resources/app/bin/codium";
					yield return "/usr/local/bin/code";
					break;
				default:
					foreach (string flatpak in new[] { "com.visualstudio.code", "com.vscodium.codium" })
					{
						yield return Path.Combine("/var/lib/flatpak/exports/bin", flatpak);
						if (!string.IsNullOrEmpty(home))
						{
							yield return Path.Combine(home, ".local/share/flatpak/exports/bin", flatpak);
						}
					}
					yield return "/snap/bin/code";
					yield return "/snap/bin/codium";
					break;
			}
		}

		/// <summary>Visual Studio Code or VSCodium on this computer (on PATH, then in its Places), or null.</summary>
		public static string VisualStudioCode(RuntimePlatform platform, string path, string home, string localAppData, string programFiles)
		{
			bool windows = platform == RuntimePlatform.WindowsPlayer || platform == RuntimePlatform.WindowsEditor;
			if (!windows)
			{
				foreach (string command in Commands)
				{
					string found = Art.ArtPrograms.OnPath(command, path);
					if (found != null)
					{
						return found;
					}
				}
			}
			return Places(platform, home, localAppData, programFiles).FirstOrDefault(File.Exists);
		}

		/// <summary>The editor the settings name, or null.</summary>
		public static string Chosen()
		{
			string chosen = StudioSettings.Get(SettingsKey)?.Value;
			return string.IsNullOrWhiteSpace(chosen) ? null : chosen.Trim();
		}

		/// <summary>What opens a script at a line (from 1; 0 for none), with the folder it is in as a code editor's folder: the settings' editor, else Visual Studio Code or VSCodium (code is given, or null for none), else the computer's own program for the file; words names it for the modder.</summary>
		public static ProcessStartInfo Command(string file, int line, string folder, string chosen, string code, RuntimePlatform platform, out string words)
		{
			if (chosen != null)
			{
				words = Path.GetFileNameWithoutExtension(chosen.Split(' ')[0]);
				if (chosen.Contains("{file}"))
				{
					string filled = chosen.Replace("{file}", Quote(file)).Replace("{line}", Math.Max(1, line).ToString()).Replace("{folder}", Quote(folder));
					int space = filled.IndexOf(' ');
					return space < 0 ? new ProcessStartInfo(filled) { UseShellExecute = false } : new ProcessStartInfo(filled.Substring(0, space), filled.Substring(space + 1)) { UseShellExecute = false };
				}
				return new ProcessStartInfo(chosen, Quote(file)) { UseShellExecute = false };
			}
			if (code != null)
			{
				string name = Path.GetFileNameWithoutExtension(code).ToLowerInvariant();
				words = name.Contains("codium") ? "VSCodium" : "Visual Studio Code";
				string at = line > 0 ? file + ":" + line : file;
				return new ProcessStartInfo(code, Quote(folder) + " -g " + Quote(at)) { UseShellExecute = false };
			}
			words = null;
			switch (platform)
			{
				case RuntimePlatform.WindowsPlayer:
				case RuntimePlatform.WindowsEditor:
					return new ProcessStartInfo(file) { UseShellExecute = true };
				case RuntimePlatform.OSXPlayer:
				case RuntimePlatform.OSXEditor:
					return new ProcessStartInfo("open", Quote(file)) { UseShellExecute = false };
				default:
					return new ProcessStartInfo("xdg-open", Quote(file)) { UseShellExecute = false };
			}
		}

		/// <summary>Opens a mod's script at a line in the code editor (the project file written beside it first, so completion works); returns why it couldn't, or null; used names the editor in words (null: the computer's own program for .cs files).</summary>
		public static string Open(string modRoot, string modId, string file, int line, out string used)
		{
			used = null;
			if (!File.Exists(file))
			{
				return StudioText.Get("csharp.open.not_found", ("path", file ?? ""));
			}
			ScriptProject.Write(modRoot, modId);
			string folder = Path.GetDirectoryName(ScriptProject.FileOf(modRoot, modId));
			string code = Chosen() == null ? VisualStudioCode(Application.platform, Environment.GetEnvironmentVariable("PATH"), Environment.GetEnvironmentVariable("HOME"), Environment.GetEnvironmentVariable("LOCALAPPDATA"), Environment.GetEnvironmentVariable("ProgramFiles")) : null;
			ProcessStartInfo how = Command(file, line, folder, Chosen(), code, Application.platform, out used);
			Last = how;
			string why = Launch(how);
			UnityEngine.Debug.Log("STUDIO_SCRIPTS opened " + file + ":" + line + " with " + how.FileName + " " + how.Arguments + (why != null ? " (failed: " + why + ")" : ""));
			return why;
		}

		private static string Run(ProcessStartInfo how)
		{
			try
			{
				using (Process.Start(how))
				{
				}
				return null;
			}
			catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException || exception is FileNotFoundException)
			{
				return exception.Message;
			}
		}

		private static string Quote(string path)
		{
			return "\"" + (path ?? "").Replace("\"", "\\\"") + "\"";
		}
	}
}
