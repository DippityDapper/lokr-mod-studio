using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The written tutorials on this computer: beside the program (its folder's docs/tutorials, which the player build copies there: StudioBuild), else in the mod-studio folder beside the host project (the Editor), and opening one with the computer's own program for it.</summary>
	public static class TutorialFiles
	{
		/// <summary>Where a written page (its path in the mod-studio folder, docs/tutorials/02-first-mod.md) is on this computer, as a full path, or null when it isn't there.</summary>
		public static string Find(string written)
		{
			if (string.IsNullOrEmpty(written))
			{
				return null;
			}
			string relative = written.Replace('/', Path.DirectorySeparatorChar);
			foreach (string folder in Folders())
			{
				try
				{
					string path = Path.GetFullPath(Path.Combine(folder, relative));
					if (File.Exists(path))
					{
						return path;
					}
				}
				catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException)
				{
				}
			}
			return null;
		}

		/// <summary>Where a folder of the written tutorials (docs/tutorials/art/arcane-bolt) is on this computer, as a full path, or null when it isn't there.</summary>
		public static string FindFolder(string written)
		{
			if (string.IsNullOrEmpty(written))
			{
				return null;
			}
			string relative = written.Replace('/', Path.DirectorySeparatorChar);
			foreach (string folder in Folders())
			{
				try
				{
					string path = Path.GetFullPath(Path.Combine(folder, relative));
					if (Directory.Exists(path))
					{
						return path;
					}
				}
				catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException)
				{
				}
			}
			return null;
		}

		/// <summary>Where a step's example art is on this computer: a folder of it (FindFolder), else a file (docs/tutorials/art/proto-blade.aseprite), as a full path, or null when it isn't there.</summary>
		public static string FindArt(string written)
		{
			return FindFolder(written) ?? Find(written);
		}

		/// <summary>Whether a step's example art is in a mod already, as a folder or a file, at its CopyTarget.</summary>
		public static bool InMod(string written, string modRoot)
		{
			string target = CopyTarget(written, modRoot);
			return Directory.Exists(target) || File.Exists(target);
		}

		/// <summary>Where a folder (or file) of the tutorials' example art goes in a mod: its source folder, under its own name.</summary>
		public static string CopyTarget(string written, string modRoot)
		{
			return Path.Combine(modRoot, "source", Path.GetFileName(written.TrimEnd('/')));
		}

		/// <summary>Copies a folder of the tutorials' example art (FindFolder) into a mod's source folder (CopyTarget), its folders too, a file already there kept as it is, or one file of it (FindArt) unless the mod has it; the folder or file it went to, or null when the art isn't on this computer. Whole or not at all: refused first when the computer won't let Mod Studio make the folder (ModChangeBlocked), and a new folder or file is made under a hidden name and moved to its own once whole.</summary>
		public static string CopyIntoMod(string written, string modRoot)
		{
			string from = FindArt(written);
			if (from == null || string.IsNullOrEmpty(modRoot))
			{
				return null;
			}
			string to = CopyTarget(written, modRoot);
			if (File.Exists(from))
			{
				return CopyFileIntoMod(from, to, modRoot);
			}
			bool whole = !Directory.Exists(to);
			string making = whole ? Path.Combine(Path.GetDirectoryName(to) ?? "", "." + Path.GetFileName(to) + ".copying") : to;
			ModChange.Check(new[] { Path.Combine(making, "art") }, null, modRoot);
			try
			{
				foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
				{
					string target = Path.Combine(making, file.Substring(from.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
					Directory.CreateDirectory(Path.GetDirectoryName(target));
					if (!File.Exists(target))
					{
						File.Copy(file, target);
					}
				}
				if (whole)
				{
					Directory.Move(making, to);
				}
			}
			catch (Exception exception) when (whole && ModChange.IsFileProblem(exception))
			{
				try
				{
					if (Directory.Exists(making))
					{
						Directory.Delete(making, true);
					}
				}
				catch (Exception left) when (ModChange.IsFileProblem(left))
				{
					Debug.LogWarning("STUDIO_TUTORIALS couldn't take " + making + " away: " + left.Message);
				}
				throw;
			}
			Debug.Log("STUDIO_TUTORIALS copied " + from + " into " + to);
			return to;
		}

		/// <summary>Copies one file of the tutorials' example art to its place in a mod's source folder (kept when the mod has one there), through a hidden name; where it is.</summary>
		private static string CopyFileIntoMod(string from, string to, string modRoot)
		{
			if (File.Exists(to))
			{
				return to;
			}
			string making = Path.Combine(Path.GetDirectoryName(to) ?? "", "." + Path.GetFileName(to) + ".copying");
			ModChange.Check(new[] { making }, null, modRoot);
			Directory.CreateDirectory(Path.GetDirectoryName(to));
			File.Copy(from, making, true);
			File.Move(making, to);
			Debug.Log("STUDIO_TUTORIALS copied " + from + " into " + to);
			return to;
		}

		/// <summary>Opens a folder in the computer's file manager (the system's handler of folder links).</summary>
		public static void ShowFolder(string path)
		{
			if (!string.IsNullOrEmpty(path) && Directory.Exists(path) && !Application.isBatchMode)
			{
				Application.OpenURL(new Uri(path).AbsoluteUri);
			}
		}

		/// <summary>Opens a written page with the computer's own program for it (the system's handler of file links); whether there was one to open.</summary>
		public static bool Open(string written)
		{
			string path = Find(written);
			if (path == null)
			{
				return false;
			}
			if (!Application.isBatchMode)
			{
				Application.OpenURL(new Uri(path).AbsoluteUri);
			}
			Debug.Log("STUDIO_TUTORIALS opened " + path);
			return true;
		}

		/// <summary>The folders a written page's path is looked for in: the program's own (beside its data folder), then the mod-studio folder beside the host project.</summary>
		private static IEnumerable<string> Folders()
		{
			string beside = Path.GetDirectoryName(Application.dataPath);
			if (string.IsNullOrEmpty(beside))
			{
				yield break;
			}
			yield return beside;
			yield return Path.Combine(beside, "..", "..", "mod-studio");
		}
	}
}
