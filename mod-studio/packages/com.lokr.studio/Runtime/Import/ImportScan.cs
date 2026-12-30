using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Studio.Import
{
	/// <summary>Finds what files and folders hold, recursively: each older mod's pack (OldPacks), its shared folder, or Lab project (LabProjects) is a pack of its own, read whole or, for a file or a pack's folder picked, only that piece (a whole Mods/ folder is every pack in it); what holds nothing known is listed with why.</summary>
	public static class ImportScan
	{
		/// <summary>What the files and folders (full paths) hold, in one plan.</summary>
		public static ImportPlan Find(IEnumerable<string> paths)
		{
			ImportPlan plan = new ImportPlan();
			Dictionary<string, (ImportPack pack, HashSet<string> only)> pieces = new Dictionary<string, (ImportPack pack, HashSet<string> only)>(StringComparer.Ordinal);
			foreach (string given in paths.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => Path.GetFullPath(p.Trim()).TrimEnd(Path.DirectorySeparatorChar)).Distinct())
			{
				if (File.Exists(given) || Directory.Exists(given))
				{
					Walk(plan, given, pieces, true);
				}
				else
				{
					plan.Unknown.Add(new ImportItem { Kind = ImportKind.NotTaken, Name = Path.GetFileName(given), Source = given, Problem = StudioText.Get("import.why.not_found"), Ticked = false });
				}
			}
			foreach ((ImportPack pack, HashSet<string> only) in pieces.Values)
			{
				OldPacks.Read(pack, only);
			}
			return plan;
		}

		private static void Walk(ImportPlan plan, string path, Dictionary<string, (ImportPack pack, HashSet<string> only)> pieces, bool picked)
		{
			if (File.Exists(path))
			{
				string pack = PackAbove(path);
				if (pack != null && !LabProjects.IsProject(pack))
				{
					Piece(plan, pack, path, pieces);
				}
				else if (LabProjects.ProjectAbove(path) is string project)
				{
					Whole(plan, project);
				}
				else
				{
					plan.Unknown.Add(new ImportItem { Kind = ImportKind.NotTaken, Name = Path.GetFileName(path), Source = path, Problem = StudioText.Get("import.why.unknown_file"), Ticked = false });
				}
				return;
			}
			if (File.Exists(Path.Combine(path, StudioMods.ManifestFile)))
			{
				if (picked)
				{
					plan.Unknown.Add(new ImportItem { Kind = ImportKind.NotTaken, Name = Path.GetFileName(path), Source = path, Problem = StudioText.Get("import.why.already_mod"), Ticked = false });
				}
				return;
			}
			if (LabProjects.IsProject(path))
			{
				Whole(plan, path);
				return;
			}
			if (OldPacks.IsPack(path))
			{
				pieces[path] = (Pack(plan, path, OldPacks.Format(path)), null);
				return;
			}
			if (picked && OldPacks.CategoryOf(path) != null && OldPacks.IsPack(Path.GetDirectoryName(path)))
			{
				Piece(plan, Path.GetDirectoryName(path), path, pieces);
				return;
			}
			int before = plan.Packs.Count + pieces.Count;
			foreach (string folder in OldPacks.SafeFolders(path))
			{
				Walk(plan, folder, pieces, false);
			}
			if (picked && plan.Packs.Count + pieces.Count == before)
			{
				plan.Unknown.Add(new ImportItem { Kind = ImportKind.NotTaken, Name = Path.GetFileName(path), Source = path, Problem = StudioText.Get("import.why.unknown_folder"), Ticked = false });
			}
		}

		/// <summary>The pack folder a file is in: the folder above its category folder (Portraits/&lt;hero&gt;/... and Sounds/&lt;unit&gt;/... deeper), or null.</summary>
		private static string PackAbove(string file)
		{
			for (DirectoryInfo at = new DirectoryInfo(Path.GetDirectoryName(file)); at?.Parent != null; at = at.Parent)
			{
				if (OldPacks.CategoryOf(at.FullName) != null && OldPacks.IsPack(at.Parent.FullName))
				{
					return at.Parent.FullName.TrimEnd(Path.DirectorySeparatorChar);
				}
			}
			return null;
		}

		private static void Piece(ImportPlan plan, string pack, string path, Dictionary<string, (ImportPack pack, HashSet<string> only)> pieces)
		{
			if (!pieces.TryGetValue(pack, out (ImportPack pack, HashSet<string> only) found))
			{
				found = (Pack(plan, pack, OldPacks.Format(pack)), new HashSet<string>(StringComparer.Ordinal));
				pieces[pack] = found;
			}
			found.only?.Add(path);
		}

		private static void Whole(ImportPlan plan, string project)
		{
			if (plan.Packs.Any(p => p.Folder == project))
			{
				return;
			}
			LabProjects.Read(Pack(plan, project, ImportFormat.LabProject), project);
		}

		/// <summary>The pack of a folder in the plan, made when it has none yet: its mod's id and name made from the folder's name.</summary>
		internal static ImportPack Pack(ImportPlan plan, string folder, ImportFormat format)
		{
			ImportPack pack = plan.Packs.FirstOrDefault(p => p.Folder == folder);
			if (pack == null)
			{
				string name = Path.GetFileName(folder);
				pack = new ImportPack { Folder = folder, Format = format, ModId = ModId(name), ModName = name };
				plan.Packs.Add(pack);
			}
			return pack;
		}

		/// <summary>A mod id made from a name: lower case, letters and digits kept, others a dash ("Arcane Archer" is arcane-archer), "imported" when nothing is left.</summary>
		public static string ModId(string name)
		{
			string id = NewModDialog.IdFrom(name);
			return id.Length == 0 ? "imported" : id;
		}
	}
}
