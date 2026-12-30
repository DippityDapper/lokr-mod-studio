using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio.Examples
{
	/// <summary>The Examples' art and sounds shipped with Mod Studio (the Pixel Prototype Player's heroes, PVFX Foundry's effects, Kenney's chime; their CREDITS.md beside them): beside the program in its folder's examples/ (the player build copies them there: StudioBuild), else in the package's Examples~ folder (the Editor, the tests); and an Example's files copied into a mod's sources (source/examples/&lt;name&gt;/), which the mod's things then read, never the program's folder.</summary>
	public static class ExampleArt
	{
		/// <summary>The folder beside the program the player build copies the art to.</summary>
		public const string PlayerFolder = "examples";

		/// <summary>The package's folder of the art (Unity imports no folder ending in ~).</summary>
		public const string PackageFolder = "Examples~";

		/// <summary>The credits file beside the art.</summary>
		public const string CreditsFile = "CREDITS.md";

		private static string found;

		/// <summary>The art's folder on this computer, a full path, or null when it isn't there.</summary>
		public static string Folder
		{
			get
			{
				if (found != null && Directory.Exists(found))
				{
					return found;
				}
				found = Folders().FirstOrDefault(f => File.Exists(Path.Combine(f, CreditsFile)));
				return found;
			}
		}

		/// <summary>The folders the art is looked for in: beside the program, the package's (in the Editor), the mod-studio folder beside the host project.</summary>
		private static IEnumerable<string> Folders()
		{
			string beside = Path.GetDirectoryName(Application.dataPath);
			if (!string.IsNullOrEmpty(beside))
			{
				yield return Path.GetFullPath(Path.Combine(beside, PlayerFolder));
			}
#if UNITY_EDITOR
			UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ExampleArt).Assembly);
			if (package != null)
			{
				yield return Path.Combine(Path.GetFullPath(package.resolvedPath), PackageFolder);
			}
#endif
			if (!string.IsNullOrEmpty(beside))
			{
				yield return Path.GetFullPath(Path.Combine(beside, "..", "..", "mod-studio", "packages", "com.lokr.studio", PackageFolder));
			}
		}

		/// <summary>A file or folder of the art (a path inside it with /, such as "bolt" or "icons/medal.png") as a full path, or null when it isn't there.</summary>
		public static string Find(string inside)
		{
			string folder = Folder;
			if (folder == null || string.IsNullOrEmpty(inside))
			{
				return null;
			}
			string path = Path.Combine(folder, inside.Replace('/', Path.DirectorySeparatorChar));
			return File.Exists(path) || Directory.Exists(path) ? path : null;
		}

		/// <summary>The folder of a mod's sources an Example's files go in: source/examples/&lt;name&gt;.</summary>
		public static string Target(string modRoot, string name)
		{
			return Path.Combine(modRoot, "source", "examples", name);
		}

		/// <summary>Copies files and folders of the art (paths inside it) into a mod's sources (source/examples/&lt;name&gt;/, numbered name2, name3, ... when that is there), with the credits beside them; the folder they went to. Throws ArgumentException when the art isn't on this computer, IOException or UnauthorizedAccessException when the mod's folder can't be written.</summary>
		public static string Copy(string modRoot, string name, params string[] inside)
		{
			if (Folder == null)
			{
				throw new ArgumentException(StudioText.Get("examples.problem.no_art"));
			}
			string to = Target(modRoot, name);
			for (int n = 2; Directory.Exists(to); n++)
			{
				to = Target(modRoot, name + n);
			}
			Directory.CreateDirectory(to);
			foreach (string item in inside.Concat(new[] { CreditsFile }))
			{
				string from = Find(item) ?? throw new ArgumentException(StudioText.Get("examples.problem.no_art"));
				string into = Path.Combine(to, Path.GetFileName(from));
				if (Directory.Exists(from))
				{
					foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
					{
						string target = Path.Combine(into, file.Substring(from.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
						Directory.CreateDirectory(Path.GetDirectoryName(target));
						File.Copy(file, target, true);
					}
				}
				else
				{
					File.Copy(from, into, true);
				}
			}
			Debug.Log("STUDIO_EXAMPLES copied " + string.Join(", ", inside) + " into " + to);
			return to;
		}
	}
}
