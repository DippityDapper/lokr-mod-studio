using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Taking a mod's folder to the computer's trash rather than deleting it for good (it can be put back from there): on Linux with gio trash, else by the freedesktop.org trash spec itself (the folder moved into the home trash with its .trashinfo); on Windows into the Recycle Bin (PowerShell); on macOS into the Finder's Trash.</summary>
	public static class ModTrash
	{
		/// <summary>Takes a folder to the trash; returns why it couldn't, or null.</summary>
		public static string Trash(string folder)
		{
			if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
			{
				return StudioText.Get("workbench.art.not_found", ("path", folder ?? ""));
			}
			string full = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
			switch (Application.platform)
			{
				case RuntimePlatform.WindowsPlayer:
				case RuntimePlatform.WindowsEditor:
					return Gone(full, Run("powershell", "-NoProfile -NonInteractive -Command \"Add-Type -AssemblyName Microsoft.VisualBasic; [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory('" + full.Replace("'", "''") + "', 'OnlyErrorDialogs', 'SendToRecycleBin')\""));
				case RuntimePlatform.OSXPlayer:
				case RuntimePlatform.OSXEditor:
					return Gone(full, Run("osascript", "-e \"tell application \\\"Finder\\\" to delete POSIX file \\\"" + full.Replace("\"", "\\\"") + "\\\"\""));
				default:
					string gio = Run("gio", "trash \"" + full.Replace("\"", "\\\"") + "\"");
					return gio == null && !Directory.Exists(full) ? null : Spec(full, Environment.GetEnvironmentVariable("XDG_DATA_HOME"), Environment.GetEnvironmentVariable("HOME"));
			}
		}

		/// <summary>The folders the computer won't let Mod Studio change to take a folder to the trash (the folder it is in, and the folder itself, whose link to the folder it is in moves with it), by full path ending in the separator; empty when it may: checked first, so a refused trash changes nothing and says which.</summary>
		public static List<string> Blocked(string folder)
		{
			List<string> blocked = new List<string>();
			if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
			{
				return blocked;
			}
			string full = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
			foreach (string changed in new[] { Path.GetDirectoryName(full), full })
			{
				if (!string.IsNullOrEmpty(changed) && !ModChange.CanMakeIn(changed))
				{
					blocked.Add(changed.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
				}
			}
			return blocked;
		}

		/// <summary>Moves a folder into the home trash by the freedesktop.org trash spec ($XDG_DATA_HOME/Trash, else ~/.local/share/Trash: the folder under files/ and its .trashinfo under info/, a number added to a name taken); returns why it couldn't, or null.</summary>
		public static string Spec(string folder, string dataHome, string home)
		{
			string trash = !string.IsNullOrEmpty(dataHome) ? Path.Combine(dataHome, "Trash") : !string.IsNullOrEmpty(home) ? Path.Combine(home, ".local", "share", "Trash") : null;
			if (trash == null)
			{
				return StudioText.Get("mod.delete.no_trash");
			}
			try
			{
				string files = Path.Combine(trash, "files"), info = Path.Combine(trash, "info");
				Directory.CreateDirectory(files);
				Directory.CreateDirectory(info);
				string name = Path.GetFileName(folder);
				string taken = name;
				for (int n = 2; Directory.Exists(Path.Combine(files, taken)) || File.Exists(Path.Combine(files, taken)) || File.Exists(Path.Combine(info, taken + ".trashinfo")); n++)
				{
					taken = name + "." + n;
				}
				string note = Path.Combine(info, taken + ".trashinfo");
				File.WriteAllText(note, "[Trash Info]\nPath=" + Escaped(folder) + "\nDeletionDate=" + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) + "\n");
				try
				{
					Directory.Move(folder, Path.Combine(files, taken));
				}
				catch (Exception)
				{
					File.Delete(note);
					throw;
				}
				return null;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return exception.Message;
			}
		}

		/// <summary>A path as the trash spec writes it: its bytes in UTF-8, those other than letters, digits, '/', '-', '_', '.' and '~' as %XX.</summary>
		public static string Escaped(string path)
		{
			StringBuilder said = new StringBuilder();
			foreach (byte b in Encoding.UTF8.GetBytes(path))
			{
				char c = (char)b;
				bool plain = b < 128 && (char.IsLetterOrDigit(c) || c == '/' || c == '-' || c == '_' || c == '.' || c == '~');
				said.Append(plain ? c.ToString() : "%" + b.ToString("X2", CultureInfo.InvariantCulture));
			}
			return said.ToString();
		}

		private static string Gone(string folder, string why)
		{
			return Directory.Exists(folder) ? why ?? StudioText.Get("mod.delete.still_there") : null;
		}

		/// <summary>Runs a command and waits for it (at most 20 seconds); returns why it failed, or null.</summary>
		private static string Run(string program, string arguments)
		{
			try
			{
				using (Process process = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true }))
				{
					string error = process.StandardError.ReadToEnd();
					if (!process.WaitForExit(20000))
					{
						return program + ": " + StudioText.Get("mod.delete.timed_out");
					}
					return process.ExitCode == 0 ? null : program + ": " + error.Trim();
				}
			}
			catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException || exception is FileNotFoundException)
			{
				return program + ": " + exception.Message;
			}
		}
	}
}
