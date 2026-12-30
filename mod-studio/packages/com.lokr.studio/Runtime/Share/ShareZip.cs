using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using Lokr.Studio.Effects;
using Lokr.Studio.Sounds;

namespace Lokr.Studio.Share
{
	/// <summary>The zip Share this mod writes: &lt;id&gt;-&lt;version&gt;.zip holding the mod's folder as &lt;id&gt;/ (its mod.json and the game's files, a README.txt of the modder's own kept) with Mod Studio's short README-&lt;id&gt;.txt in it, leaving out what players don't need: Mod Studio's source/ (the modder's art files and notes with their computer's paths), the C# project's build files (the .csproj, bin/, obj/), the kit's tools, hidden files and folders (a code editor's, version control's, Mod Studio's half-written ones) and the system's own litter.</summary>
	public static class ShareZip
	{
		/// <summary>The README Mod Studio writes into a mod's zip, beside its mod.json: README-&lt;id&gt;.txt, a name of the mod's own, so it never takes the place of a README.txt of the modder's, nor clashes with another shared mod's in the game's reader (which reads every top-level .txt of a mod as a content file by its name: two mods' README.txt were "readme: one replaced by the other").</summary>
		public static string ReadmeName(string id)
		{
			return "README-" + id + ".txt";
		}

		/// <summary>The id a mod's zip and README go by: its mod.json's, else its folder's name.</summary>
		public static string IdOf(string modRoot)
		{
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			return StudioMods.Read(root)?.Id ?? Path.GetFileName(root);
		}

		/// <summary>Folders left out wherever they are (build output).</summary>
		public static readonly string[] BuildFolders = { "bin", "obj" };

		/// <summary>Folders left out at the mod's top and in its packages: Mod Studio's sources and the kit's tools.</summary>
		public static readonly string[] SourceFolders = { ModFolders.Source, ModFolders.Kit };

		/// <summary>File extensions left out: the C# project's and a code editor's, temporary and backup files, zips.</summary>
		public static readonly string[] LeftOutExtensions = { ".csproj", ".sln", ".user", ".suo", ".tmp", ".bak", ".writing", ".zip", ".swp" };

		/// <summary>File names the system leaves about, left out.</summary>
		public static readonly string[] Litter = { "Thumbs.db", "desktop.ini", "Desktop.ini" };

		/// <summary>A mod's files from its folder (with / between folders, in path order): those shared, and those left out.</summary>
		public static (List<string> kept, List<string> left) Files(string modRoot)
		{
			List<string> kept = new List<string>();
			List<string> left = new List<string>();
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			if (!Directory.Exists(root))
			{
				return (kept, left);
			}
			string ours = ReadmeName(IdOf(root));
			foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
			{
				string relative = file.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/');
				(LeftOut(relative, ours) ? left : kept).Add(relative);
			}
			kept.Sort(StringComparer.Ordinal);
			left.Sort(StringComparer.Ordinal);
			return (kept, left);
		}

		/// <summary>Whether a file (from the mod's folder, / between folders) is left out of the zip; ours, Mod Studio's README name for the mod (ReadmeName), at its top: an earlier zip's README, written afresh.</summary>
		public static bool LeftOut(string relative, string ours = null)
		{
			string[] parts = relative.Split('/');
			int top = parts.Length > 2 && parts[0] == "packages" ? 2 : 0;
			if (parts.Length > top + 1 && SourceFolders.Any(f => string.Equals(parts[top], f, StringComparison.OrdinalIgnoreCase)))
			{
				return true;
			}
			for (int i = 0; i < parts.Length; i++)
			{
				if (parts[i].StartsWith(".", StringComparison.Ordinal) || (i < parts.Length - 1 && BuildFolders.Any(f => string.Equals(parts[i], f, StringComparison.OrdinalIgnoreCase))))
				{
					return true;
				}
			}
			string name = parts[parts.Length - 1];
			return Litter.Contains(name) || name.EndsWith("~", StringComparison.Ordinal) || LeftOutExtensions.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase)) || ours != null && parts.Length == 1 && string.Equals(name, ours, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>The zip's name: &lt;id&gt;-&lt;version&gt;.zip (its version's letters a name can't hold made _), &lt;id&gt;.zip without a version.</summary>
		public static string FileName(string id, string version)
		{
			string safe = new string((version ?? "").Trim().Select(c => char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '+' ? c : '_').ToArray());
			return id + (safe.Length > 0 ? "-" + safe : "") + ".zip";
		}

		/// <summary>Writes a mod's zip into a folder (made when missing): its files shared (Files) under &lt;id&gt;/ in path order, each with its own time, and Mod Studio's README (Readme, as ReadmeName) beside its mod.json; written under a temporary name and put in place once whole, replacing a zip of that name. Returns its full path; throws ArgumentException when the folder is inside the mod, IOException or UnauthorizedAccessException when it can't be written.</summary>
		public static string Write(string modRoot, string folder, string readme = null)
		{
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			string into = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			if (into == root || into.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
			{
				throw new ArgumentException(StudioText.Get("share.problem.inside_mod"));
			}
			StudioMod mod = StudioMods.Read(root);
			string id = mod?.Id ?? Path.GetFileName(root);
			string path = Path.Combine(into, FileName(id, mod?.Version));
			string writing = path + ".writing";
			Directory.CreateDirectory(into);
			try
			{
				using (FileStream stream = new FileStream(writing, FileMode.Create, FileAccess.Write))
				using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create))
				{
					foreach (string file in Files(root).kept)
					{
						string full = Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar));
						ZipArchiveEntry entry = zip.CreateEntry(id + "/" + file, CompressionLevel.Optimal);
						entry.LastWriteTime = Clamp(File.GetLastWriteTime(full));
						using (Stream to = entry.Open())
						using (FileStream from = File.OpenRead(full))
						{
							from.CopyTo(to);
						}
					}
					ZipArchiveEntry about = zip.CreateEntry(id + "/" + ReadmeName(id), CompressionLevel.Optimal);
					about.LastWriteTime = Clamp(DateTime.Now);
					using (StreamWriter to = new StreamWriter(about.Open(), new UTF8Encoding(false)))
					{
						to.Write((readme ?? Readme(root)).Replace("\r\n", "\n").Replace("\n", "\r\n"));
					}
				}
				if (File.Exists(path))
				{
					File.Delete(path);
				}
				File.Move(writing, path);
			}
			finally
			{
				if (File.Exists(writing))
				{
					File.Delete(writing);
				}
			}
			UnityEngine.Debug.Log("STUDIO_SHARE wrote " + path);
			return path;
		}

		/// <summary>A time a zip entry can hold (1980 to 2107).</summary>
		private static DateTimeOffset Clamp(DateTime time)
		{
			DateTime least = new DateTime(1980, 1, 2), most = new DateTime(2107, 12, 30);
			return new DateTimeOffset(time < least ? least : time > most ? most : time);
		}

		/// <summary>The README a mod's zip carries, in the language in use: its name and version, what it adds (its heroes, enemies, abilities, effects and projectiles, sounds, C# scripts by name), the mods it needs with their versions, how to install it and switch it off, and the credits (made with Mod Studio; the Examples' art packs when an Example's art is in it).</summary>
		public static string Readme(string modRoot)
		{
			StudioMod mod = StudioMods.Read(modRoot);
			string id = mod?.Id ?? Path.GetFileName(modRoot);
			StringBuilder text = new StringBuilder();
			string title = (mod?.Name ?? id) + (string.IsNullOrEmpty(mod?.Version) ? "" : " " + mod.Version);
			text.Append(title).Append('\n').Append(new string('=', Math.Max(4, title.Length))).Append('\n');
			text.Append(StudioText.Get("share.readme.id", ("id", id))).Append("\n\n");
			text.Append(StudioText.Get("share.readme.adds")).Append('\n');
			List<string> adds = Adds(modRoot, mod);
			foreach (string line in adds.Count > 0 ? adds : new List<string> { StudioText.Get("share.readme.adds_nothing") })
			{
				text.Append("- ").Append(line).Append('\n');
			}
			text.Append('\n').Append(StudioText.Get("share.readme.needs")).Append('\n');
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string _);
			List<ModNeed> needs = manifest?.Dependencies ?? new List<ModNeed>();
			if (needs.Count == 0)
			{
				text.Append("- ").Append(StudioText.Get("share.readme.needs_none")).Append('\n');
			}
			foreach (ModNeed need in needs)
			{
				text.Append("- ").Append(string.IsNullOrWhiteSpace(need.Range) || need.Range.Trim() == "*" ? StudioText.Get("share.readme.need_any", ("id", need.Id)) : StudioText.Get("share.readme.need_range", ("id", need.Id), ("range", need.Range.Trim()))).Append('\n');
			}
			text.Append('\n').Append(StudioText.Get("share.readme.install_title")).Append('\n');
			text.Append(StudioText.Get("share.readme.install", ("id", id))).Append('\n');
			text.Append('\n').Append(StudioText.Get("share.readme.credits_title")).Append('\n');
			text.Append("- ").Append(StudioText.Get("share.readme.made_with")).Append('\n');
			if (Examples.ExampleRecords.ArtIn(modRoot))
			{
				text.Append("- ").Append(StudioText.Get("share.readme.examples")).Append('\n');
			}
			return text.ToString();
		}

		/// <summary>What a mod adds, a line each kind it has: heroes, enemies, abilities, effects and projectiles, sounds and C# scripts, each by name.</summary>
		public static List<string> Adds(string modRoot, StudioMod mod)
		{
			List<string> lines = new List<string>();
			List<string> heroes = new List<string>(), enemies = new List<string>();
			foreach (string character in mod?.Characters ?? new string[0])
			{
				CharacterDraft draft = null;
				try
				{
					draft = CharacterFiles.Load(modRoot, character, ContentCharacterSource.Game);
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					UnityEngine.Debug.LogWarning("STUDIO_SHARE " + character + " isn't named in the README: " + exception.Message);
				}
				string name = draft != null && !string.IsNullOrWhiteSpace(draft.Name.InEnglish) ? draft.Name.InEnglish : character;
				(draft?.Kind == CharacterKind.Hero ? heroes : enemies).Add(name);
			}
			Line(lines, n => StudioText.Get("share.readme.heroes", ("names", n)), heroes);
			Line(lines, n => StudioText.Get("share.readme.enemies", ("names", n)), enemies);
			Line(lines, n => StudioText.Get("share.readme.abilities", ("names", n)), AbilityFiles.List(modRoot).Select(a => AbilityFiles.NameOf(modRoot, a.id, StudioText.English) ?? a.id));
			Line(lines, n => StudioText.Get("share.readme.looks", ("names", n)), LookFiles.List(modRoot).Select(l => LookFiles.Shown(modRoot, l.name)));
			Line(lines, n => StudioText.Get("share.readme.sounds", ("names", n)), ModSoundGroups.In(modRoot).Select(g => g.Name));
			Line(lines, n => StudioText.Get("share.readme.scripts", ("names", n)), Scripts.ScriptCompile.Sources(modRoot).Select(s => Path.GetFileNameWithoutExtension(s.relative)));
			return lines;
		}

		private static void Line(List<string> lines, Func<string, string> words, IEnumerable<string> names)
		{
			List<string> list = names.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
			if (list.Count > 0)
			{
				lines.Add(words(StudioText.List(list)));
			}
		}
	}
}
