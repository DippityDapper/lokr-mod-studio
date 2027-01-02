using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Adventures;
using Lokr.Studio.Maps;

namespace Lokr.Studio.Drafts
{
	/// <summary>Where a mod's scenario folders of one kind are, as the game finds them (ModAssets' folder templates): assets/scenario/&lt;Name&gt;/ holding a spec file (marker.json, comic.json), at the mod's root or in a package; one folder is one thing, named by its folder.</summary>
	public static class ScenarioFiles
	{
		/// <summary>The mod's folders holding this spec file, by name (their folder's), in name order.</summary>
		public static List<ModContentFile> Of(string modRoot, string specFile)
		{
			List<ModContentFile> found = new List<ModContentFile>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return found;
			}
			foreach (string folder in ModFolders.In(modRoot, Path.Combine(ModFolders.Assets, MapDraft.Folder)))
			{
				foreach (string file in Directory.GetFiles(folder, specFile, SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
				{
					string id = Path.GetFileName(Path.GetDirectoryName(file));
					if (!found.Any(f => f.Id == id))
					{
						found.Add(new ModContentFile { Id = id, Path = Path.GetFullPath(file) });
					}
				}
			}
			return found.OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The folder of one of the mod's things of this kind: the one it has, else assets/scenario/&lt;name&gt;/ at its root.</summary>
		public static string FolderOf(string modRoot, string specFile, string id)
		{
			string file = Of(modRoot, specFile).FirstOrDefault(f => f.Id == id)?.Path;
			return file != null ? Path.GetDirectoryName(file) : Path.GetFullPath(Path.Combine(modRoot, ModFolders.Assets, MapDraft.Folder, id));
		}

		/// <summary>Why a name can't be a new scenario folder's (a marker's, a comic's) in a mod, in words, or null: none typed, not a letter then letters, digits, _ and -, a folder the mod's scenario has already (a map's, a piece's, a marker's...), or one of the others named being made.</summary>
		public static string NameProblem(string modRoot, string id, IEnumerable<string> beingMade)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return StudioText.Get("scenario.new.name_empty");
			}
			if (!NewMapDialog.NamePattern.IsMatch(typed))
			{
				return StudioText.Get("scenario.new.name_letters");
			}
			bool taken = PieceFiles.Taken(modRoot, typed) || (beingMade ?? Enumerable.Empty<string>()).Any(d => string.Equals(d, typed, StringComparison.OrdinalIgnoreCase)) || PieceScreen.KeptOf(modRoot).Any(d => d.IsNew && string.Equals(d.Id, typed, StringComparison.OrdinalIgnoreCase)) || MapScreen.KeptOf(modRoot).Any(d => d.IsNew && string.Equals(d.Id, typed, StringComparison.OrdinalIgnoreCase));
			return taken ? StudioText.Get("scenario.new.name_taken") : null;
		}
	}
}
