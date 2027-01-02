using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.Model.Metagame.Map.Assigners;

namespace Lokr.Studio.Adventures
{
	/// <summary>One of a mod's adventures as its files have it: its id, its entry file and its quest assigner's file (null for one it lacks), and whether they change the game's adventure of that id (patches).</summary>
	public sealed class ModAdventureFiles
	{
		public string Id;

		public string EntryPath;

		public string AssignerPath;

		public bool ChangesGame;
	}

	/// <summary>Where a mod's adventures are, as the game finds them: adventures/&lt;id&gt;.json (the entry) and assigners/questAssigner-&lt;id&gt;.json (the run's settings), or their patches (&lt;name&gt;.patch.json) of a game adventure, at the mod's root, in the old layout's balance/ folders or in its packages; and the ids a new adventure may have.</summary>
	public static class AdventureFiles
	{
		/// <summary>The folder of a mod's adventure entries, at its root (the content kind adventures).</summary>
		public const string EntryFolder = "adventures";

		/// <summary>The folder of a mod's quest assigners, at its root (the content kind assigners).</summary>
		public const string AssignerFolder = "assigners";

		/// <summary>The adventures' system folder (Resources).</summary>
		public const string EntrySystemFolder = "Balance/Adventures";

		/// <summary>What an adventure's id is made of (as the game's own and the kit's): letters, digits, _ and -, starting with a letter.</summary>
		public static readonly Regex IdPattern = new Regex("^[A-Za-z][A-Za-z0-9_-]*$");

		private const string PatchEnd = ContentFileSystem.PatchSuffix + ".json";

		/// <summary>The mod's adventures (its own and its changes to the game's), by id: each with the entry and assigner files it has.</summary>
		public static List<ModAdventureFiles> Of(string modRoot)
		{
			List<ModAdventureFiles> found = new List<ModAdventureFiles>();
			foreach ((string id, string path, bool patch) in Files(modRoot, EntrySystemFolder, ""))
			{
				if (id == Path.GetFileNameWithoutExtension(ContentLists.AdventuresList))
				{
					continue;
				}
				ModAdventureFiles adventure = Find(found, id, patch);
				adventure.EntryPath = adventure.EntryPath ?? path;
			}
			foreach ((string name, string path, bool patch) in Files(modRoot, MapQuestAssignerProvider.ASSIGNER_FOLDER, AdventureRules.AssignerName("")))
			{
				ModAdventureFiles adventure = Find(found, name.Substring(AdventureRules.AssignerName("").Length), patch);
				adventure.AssignerPath = adventure.AssignerPath ?? path;
			}
			return found.Where(a => a.Id.Length > 0).OrderBy(a => a.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The file of an adventure's entry in a mod: the one it has, else adventures/&lt;id&gt;.json (or its patch) at its root.</summary>
		public static string EntryPath(string modRoot, string id, bool patch)
		{
			ModAdventureFiles had = Of(modRoot).FirstOrDefault(a => a.Id == id && a.ChangesGame == patch);
			return had?.EntryPath ?? Path.GetFullPath(Path.Combine(modRoot, EntryFolder, id + (patch ? PatchEnd : ".json")));
		}

		/// <summary>The file of an adventure's quest assigner in a mod: the one it has, else assigners/questAssigner-&lt;id&gt;.json (or its patch) at its root.</summary>
		public static string AssignerPath(string modRoot, string id, bool patch)
		{
			ModAdventureFiles had = Of(modRoot).FirstOrDefault(a => a.Id == id && a.ChangesGame == patch);
			return had?.AssignerPath ?? Path.GetFullPath(Path.Combine(modRoot, AssignerFolder, AdventureRules.AssignerName(id) + (patch ? PatchEnd : ".json")));
		}

		/// <summary>Why an id can't be a new adventure's, as a text key (StudioText), or null: none typed, not letters, digits, _ and - starting with a letter, one of the game's adventures, or one the mod has.</summary>
		public static string IdProblem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return "adventure.new.id_empty";
			}
			if (!IdPattern.IsMatch(typed))
			{
				return "adventure.new.id_letters";
			}
			if (GameAdventures.Ids.Contains(typed))
			{
				return "adventure.new.id_game";
			}
			return Of(modRoot).Any(a => a.Id == typed) ? "adventure.new.id_taken" : null;
		}

		/// <summary>An id made from a name typed (its words run together, each after the first starting with a capital, as the game's ids are; other letters left out), or "adventure".</summary>
		public static string IdFrom(string name)
		{
			string[] words = Regex.Split((name ?? "").Trim(), "[^A-Za-z0-9]+").Where(w => w.Length > 0).ToArray();
			string id = string.Concat(words.Select((w, i) => i == 0 ? w.Substring(0, 1).ToLowerInvariant() + w.Substring(1) : w.Substring(0, 1).ToUpperInvariant() + w.Substring(1)));
			id = Regex.Replace(id, "^[^A-Za-z]+", "");
			return id.Length == 0 ? "adventure" : id;
		}

		private static ModAdventureFiles Find(List<ModAdventureFiles> found, string id, bool patch)
		{
			ModAdventureFiles adventure = found.FirstOrDefault(a => a.Id == id && a.ChangesGame == patch);
			if (adventure == null)
			{
				adventure = new ModAdventureFiles { Id = id, ChangesGame = patch };
				found.Add(adventure);
			}
			return adventure;
		}

		private static IEnumerable<(string id, string path, bool patch)> Files(string modRoot, string systemFolder, string prefix)
		{
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				yield break;
			}
			foreach (string folder in ContentPackages.ModFoldersOnDisk(systemFolder, modRoot).Where(Directory.Exists).Distinct())
			{
				foreach (string file in Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal))
				{
					string name = Path.GetFileName(file);
					bool patch = name.EndsWith(PatchEnd, StringComparison.OrdinalIgnoreCase);
					string id = patch ? name.Substring(0, name.Length - PatchEnd.Length) : Path.GetFileNameWithoutExtension(file);
					if (id.StartsWith(prefix, StringComparison.Ordinal))
					{
						yield return (id, Path.GetFullPath(file), patch);
					}
				}
			}
		}
	}
}
