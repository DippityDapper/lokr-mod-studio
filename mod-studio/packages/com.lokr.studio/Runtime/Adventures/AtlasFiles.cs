using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;

namespace Lokr.Studio.Adventures
{
	/// <summary>One of a mod's atlas files: an atlas of its own, or its patch of the game's atlas.</summary>
	public sealed class ModAtlasFile
	{
		/// <summary>The atlas's id (main for the patch of the game's).</summary>
		public string Id;

		/// <summary>The file's full path.</summary>
		public string Path;

		/// <summary>Whether it is the patch of the game's atlas.</summary>
		public bool ChangesGame;
	}

	/// <summary>One of a mod's adventure or map files, as the Adventures page lists it: its id (an adventure's, or a map's folder name), its file, and whether it changes the game's (a patch).</summary>
	public sealed class ModContentFile
	{
		public string Id;

		public string Path;

		public bool ChangesGame;
	}

	/// <summary>Where a mod's atlases, adventures and maps are, as the game finds them: atlases/&lt;id&gt;.json and atlases/main.patch.json (at the mod's root, in the old layout's balance/atlases/ or in its packages), adventures/&lt;id&gt;.json (or a patch of a game adventure), maps as assets/scenario/&lt;Map&gt;/map.json or maps/&lt;Map&gt;/map.json; an atlas id a new atlas may have; an image of the mod's by name.</summary>
	public static class AtlasFiles
	{
		/// <summary>What an atlas id is made of (as the game's other ids): lower-case letters, digits, _ and -, starting with a letter.</summary>
		public static readonly Regex IdPattern = new Regex("^[a-z][a-z0-9_-]*$");

		/// <summary>The image files the game reads by name.</summary>
		public static readonly string[] PictureExtensions = { ".png", ".jpg", ".jpeg" };

		private const string PatchEnd = ContentFileSystem.PatchSuffix + ".json";

		/// <summary>The mod's atlas files: its own atlases by id, then its patch of the game's atlas, if any.</summary>
		public static List<ModAtlasFile> Of(string modRoot)
		{
			List<ModAtlasFile> found = new List<ModAtlasFile>();
			foreach (string file in Files(modRoot, AtlasConfig.Folder))
			{
				string name = System.IO.Path.GetFileName(file);
				bool patch = name.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase);
				string id = patch ? name.Substring(0, name.Length - PatchEnd.Length) : System.IO.Path.GetFileNameWithoutExtension(file);
				if (patch && id != AtlasConfig.MainId || found.Any(f => f.Id == id && f.ChangesGame == patch))
				{
					continue;
				}
				found.Add(new ModAtlasFile { Id = id, Path = file, ChangesGame = patch });
			}
			return found.OrderBy(f => f.ChangesGame ? 1 : 0).ThenBy(f => f.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The mod's adventure files (its own adventures and its patches of the game's), by id.</summary>
		public static List<ModContentFile> Adventures(string modRoot)
		{
			List<ModContentFile> found = new List<ModContentFile>();
			foreach (string file in Files(modRoot, "Balance/Adventures"))
			{
				string name = System.IO.Path.GetFileName(file);
				bool patch = name.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase);
				string id = patch ? name.Substring(0, name.Length - PatchEnd.Length) : System.IO.Path.GetFileNameWithoutExtension(file);
				if (!found.Any(f => f.Id == id))
				{
					found.Add(new ModContentFile { Id = id, Path = file, ChangesGame = patch });
				}
			}
			return found.OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The mod's maps (each a folder holding map.json, under assets/scenario/ or maps/), by folder name.</summary>
		public static List<ModContentFile> Maps(string modRoot)
		{
			List<ModContentFile> found = new List<ModContentFile>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return found;
			}
			IEnumerable<string> folders = ModFolders.In(modRoot, System.IO.Path.Combine(ModFolders.Assets, "scenario")).Concat(ModFolders.In(modRoot, "maps"));
			foreach (string folder in folders)
			{
				foreach (string map in Directory.GetFiles(folder, ModAssets.MapFile, SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
				{
					string id = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(map));
					if (!found.Any(f => f.Id == id))
					{
						found.Add(new ModContentFile { Id = id, Path = System.IO.Path.GetFullPath(map) });
					}
				}
			}
			return found.OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The file of one of the mod's own atlases: the one it has, else atlases/&lt;id&gt;.json at its root.</summary>
		public static string PathOf(string modRoot, string id)
		{
			return Of(modRoot).FirstOrDefault(f => !f.ChangesGame && f.Id == id)?.Path ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(modRoot, AtlasDraft.Folder, id + ".json"));
		}

		/// <summary>The mod's patch of the game's atlas: the one it has, else atlases/main.patch.json at its root.</summary>
		public static string PatchPath(string modRoot)
		{
			return Of(modRoot).FirstOrDefault(f => f.ChangesGame)?.Path ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(modRoot, AtlasDraft.Folder, AtlasDraft.PatchFile));
		}

		/// <summary>Why an id can't be a new atlas's, as a text key (StudioText), or null: none typed, not made of lower-case letters, digits, _ and -, the game's own atlas's, or an atlas the mod has.</summary>
		public static string IdProblem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return "atlas.new.id_empty";
			}
			if (!IdPattern.IsMatch(typed))
			{
				return "atlas.new.id_letters";
			}
			if (typed == AtlasConfig.MainId)
			{
				return "atlas.new.id_main";
			}
			return Of(modRoot).Any(f => !f.ChangesGame && f.Id == typed) ? "atlas.new.id_taken" : null;
		}

		/// <summary>An id made from a name typed (lower case, spaces as -, other letters left out), or "atlas".</summary>
		public static string IdFrom(string name)
		{
			string id = Regex.Replace(Regex.Replace((name ?? "").Trim().ToLowerInvariant(), "\\s+", "-"), "[^a-z0-9_-]", "").Trim('-', '_');
			id = Regex.Replace(id, "^[^a-z]+", "");
			return id.Length == 0 ? "atlas" : id;
		}

		/// <summary>The mod's own image file of a name (a PNG or JPEG anywhere in its art/ or assets/images/, as the game finds images by name), or null.</summary>
		public static string PictureFile(string modRoot, string name)
		{
			if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return null;
			}
			IEnumerable<string> folders = ModFolders.In(modRoot, Lokr.Studio.Art.ArtIcon.Folder).Concat(ModFolders.In(modRoot, System.IO.Path.Combine(ModFolders.Assets, "images")));
			foreach (string folder in folders)
			{
				string found = Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(f => PictureExtensions.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault(f => string.Equals(System.IO.Path.GetFileNameWithoutExtension(f), name, StringComparison.OrdinalIgnoreCase));
				if (found != null)
				{
					return System.IO.Path.GetFullPath(found);
				}
			}
			return null;
		}

		/// <summary>Whether two paths name the same file.</summary>
		public static bool Same(string a, string b)
		{
			return string.Equals(System.IO.Path.GetFullPath(a), System.IO.Path.GetFullPath(b), StringComparison.Ordinal);
		}

		private static IEnumerable<string> Files(string modRoot, string systemFolder)
		{
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				yield break;
			}
			foreach (string folder in ContentPackages.ModFoldersOnDisk(systemFolder, modRoot).Where(Directory.Exists).Distinct())
			{
				foreach (string file in Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal))
				{
					yield return System.IO.Path.GetFullPath(file);
				}
			}
		}
	}
}
