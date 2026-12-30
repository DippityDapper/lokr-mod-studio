using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio
{
	/// <summary>The mods in a mods folder, which the program edits there directly: listed with what the game would make of each, read one at a time, and made new with a mod.json as the Unity kit writes it (KitMods.Create).</summary>
	public static class StudioMods
	{
		/// <summary>A mod's settings file, in its folder.</summary>
		public const string ManifestFile = "mod.json";

		/// <summary>A new mod's version.</summary>
		public const string FirstVersion = "0.1.0";

		/// <summary>The kind Holds counts content files of no content kind as.</summary>
		public const string OtherKind = "other";

		/// <summary>The kind Holds counts patches of the game's content (name.patch.json) as.</summary>
		public const string PatchesKind = "patches";

		/// <summary>The kind folder of unit definitions (ContentPackages.Kinds).</summary>
		private const string UnitsKind = "units";

		/// <summary>A mod id's form, as the kit allows it (KitMods.IdProblem).</summary>
		private static readonly Regex IdPattern = new Regex("^[a-z0-9][a-z0-9._-]*$");

		/// <summary>A unit id naming a level: &lt;first&gt;Lvl&lt;place&gt;.</summary>
		private static readonly Regex LevelId = new Regex("^(.+)Lvl([0-9]+)$");

		/// <summary>The names Windows keeps for its devices, which no folder there can have (with or without an extension).</summary>
		private static readonly HashSet<string> WindowsNames = new HashSet<string>(new[] { "con", "prn", "aux", "nul" }.Concat(Enumerable.Range(1, 9).SelectMany(i => new[] { "com" + i, "lpt" + i })));

		/// <summary>What a mod's files hold: its characters and its file counts by kind.</summary>
		internal sealed class Contents
		{
			/// <summary>The ids of the characters its unit files define, sorted.</summary>
			public IReadOnlyList<string> characters;

			/// <summary>How many files of each kind it holds, in Holds' order.</summary>
			public IReadOnlyDictionary<string, int> holds;
		}

		/// <summary>The mods in a folder: each subfolder with a mod.json, ordered by name (then id), with the problems the game would find among them (StudioMod.Problem); empty when the folder is missing or can't be read.</summary>
		public static List<StudioMod> In(string folder)
		{
			if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
			{
				return new List<StudioMod>();
			}
			List<StudioMod> mods = Folders(folder).OrderBy(f => f, StringComparer.Ordinal).Select(Read).Where(mod => mod != null).ToList();
			NoteFolderProblems(mods);
			return mods.OrderBy(mod => mod.Name, StringComparer.OrdinalIgnoreCase).ThenBy(mod => mod.Id, StringComparer.Ordinal).ThenBy(mod => mod.Root, StringComparer.Ordinal).ToList();
		}

		/// <summary>The mod in a folder, or null when it has no mod.json; its Problem is what its own mod.json shows (In adds what the other mods in its folder show).</summary>
		public static StudioMod Read(string modFolder)
		{
			if (string.IsNullOrWhiteSpace(modFolder))
			{
				return null;
			}
			string manifestPath = Path.Combine(modFolder, ManifestFile);
			if (!File.Exists(manifestPath))
			{
				return null;
			}
			string root = Path.GetFullPath(modFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			ModManifest manifest = null;
			string problem = null;
			try
			{
				manifest = ContentFileSystem.ReadManifest(File.ReadAllText(manifestPath));
			}
			catch (Exception exception)
			{
				problem = StudioText.Get("mods.problem.unreadable", ("file", ManifestFile), ("why", exception.Message));
			}
			bool readable = manifest != null && !string.IsNullOrEmpty(manifest.id);
			if (!readable)
			{
				manifest = manifest ?? new ModManifest();
				manifest.id = Path.GetFileName(root);
				problem = problem ?? StudioText.Get("mods.problem.no_id", ("file", ManifestFile));
			}
			else if (manifest.id == ModPack.CoreId)
			{
				problem = StudioText.Get("mods.problem.core", ("core", ModPack.CoreId));
			}
			else
			{
				problem = ContentApiVersion.Incompatibility(manifest.gameApi);
			}
			return new StudioMod(root, manifest, readable, problem);
		}

		/// <summary>Null when the id can be a new mod's id in that folder, else why not in plain words (in the language in use): its form (as the kit allows: lowercase letters, digits, '.', '_' and '-', starting with a letter or digit), a name Windows can't give a folder, the base game's id, a mod there with that id or a folder of that name, or the folder itself not one to keep mods in (ModsFolders.Problem).</summary>
		public static string IdProblem(string folder, string id)
		{
			if (string.IsNullOrWhiteSpace(folder))
			{
				return StudioText.Get("mods.problem.no_folder");
			}
			if (string.IsNullOrEmpty(id) || !IdPattern.IsMatch(id))
			{
				return StudioText.Get("mods.problem.id_form");
			}
			if (id.EndsWith(".", StringComparison.Ordinal))
			{
				return StudioText.Get("mods.problem.id_dot");
			}
			if (WindowsNames.Contains(id.Split('.')[0]))
			{
				return StudioText.Get("mods.problem.id_windows", ("name", id.Split('.')[0]));
			}
			if (id == ModPack.CoreId)
			{
				return StudioText.Get("mods.problem.id_core", ("core", ModPack.CoreId));
			}
			string folderProblem = ModsFolders.Problem(folder);
			if (folderProblem != null)
			{
				return StudioText.Get("mods.problem.folder", ("why", folderProblem));
			}
			if (In(folder).Any(mod => mod.Id == id) || Directory.Exists(Path.Combine(folder, id)) || File.Exists(Path.Combine(folder, id)))
			{
				return StudioText.Get("mods.problem.id_taken", ("id", id));
			}
			return null;
		}

		/// <summary>Makes &lt;folder&gt;/&lt;id&gt;/mod.json as the kit does (the folder made when missing; NewManifestText) and returns the mod; throws ArgumentException with IdProblem's words when the id can't be used there. Whole or not at all: refused first (ModChangeBlocked, nothing made) when the computer won't let Mod Studio make the folder in the mods folder, and a mod folder made but left without its mod.json is taken away again.</summary>
		public static StudioMod Create(string folder, string id, string name)
		{
			string problem = IdProblem(folder, id);
			if (problem != null)
			{
				throw new ArgumentException(problem);
			}
			string root = Path.Combine(Path.GetFullPath(folder), id);
			string manifest = Path.Combine(root, ManifestFile);
			ModChange.Check(new[] { manifest }, null, null);
			try
			{
				Directory.CreateDirectory(root);
				File.WriteAllText(manifest, NewManifestText(id, name));
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				try
				{
					if (Directory.Exists(root) && !File.Exists(manifest) && !Directory.EnumerateFileSystemEntries(root).Any())
					{
						Directory.Delete(root);
					}
				}
				catch (Exception left) when (ModChange.IsFileProblem(left))
				{
					UnityEngine.Debug.LogWarning("STUDIO_MODS couldn't take the empty folder " + root + " away: " + left.Message);
				}
				throw;
			}
			return Read(root);
		}

		/// <summary>A new mod's mod.json text, byte for byte as the kit writes it (KitMods.Create, KitMod.Save): its id, its name (the id when none is given), FirstVersion and the content API version it needs (NewModApi), by IronJSON's indented writer, with a newline at the end.</summary>
		public static string NewManifestText(string id, string name)
		{
			JSONObject manifest = new JSONObject();
			manifest["id"] = id;
			manifest["name"] = string.IsNullOrEmpty(name) ? id : name;
			manifest["version"] = FirstVersion;
			manifest["gameApi"] = NewModApi;
			return manifest.ToString(2) + "\n";
		}

		/// <summary>The oldest content API whose game reads everything Mod Studio writes into a mod without a newer setting: 3.25 (the game changed nothing else Mod Studio writes since), each newer setting raising its mod's "gameApi" as it is written (3.26: Sharp pixels, SharpPixels.NeedsApi). Raise it with a game change that makes Mod Studio's own writing need a newer game.</summary>
		public const int NewModMinor = 25;

		/// <summary>The content API version a new mod names ("gameApi"): NewModMinor under the game's major version, never newer than the game Mod Studio is built from, so a mod made here loads in every game that reads it, not only the newest (an older game skips a mod naming a newer version, saying so only in its log).</summary>
		public static string NewModApi => ContentApiVersion.Major + "." + Math.Min(NewModMinor, ContentApiVersion.Minor);

		/// <summary>What a mod's files hold (StudioMod.Characters, StudioMod.Holds), read as the game indexes them: every .json file not in one of the folders the content layer skips (ModFolders: strings, assets, scripts, source, ...), standing for the game's folder its path maps to (ContentPackages.ModPath: kind folders at the root or in packages, or the old layout mirroring the game's).</summary>
		internal static Contents ContentsOf(string root)
		{
			Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
			List<string> unitFiles = new List<string>();
			foreach (string path in FilesUnder(root))
			{
				string relative = path.Substring(root.Length).Replace('\\', '/').TrimStart('/');
				if (!relative.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || relative.Equals(ManifestFile, StringComparison.OrdinalIgnoreCase) || ModFolders.Holds(relative))
				{
					continue;
				}
				if (relative.EndsWith(ContentFileSystem.PatchSuffix + ".json", StringComparison.OrdinalIgnoreCase))
				{
					Count(counts, PatchesKind, 1);
					continue;
				}
				string stands = ContentPackages.ModPath(relative).ToLowerInvariant();
				string kind = ContentPackages.Kinds.FirstOrDefault(k => stands.StartsWith(k.Value + "/", StringComparison.Ordinal)).Key ?? OtherKind;
				Count(counts, kind, 1);
				if (kind == UnitsKind)
				{
					unitFiles.Add(path);
				}
			}
			Count(counts, ModFolders.Scripts, ModFolders.In(root, ModFolders.Scripts).Sum(folder => FilesIn(folder, "*.cs", SearchOption.AllDirectories).Length));
			Count(counts, ModFolders.Strings, ModFolders.In(root, ModFolders.Strings).Sum(folder => FilesIn(folder, "*.json", SearchOption.TopDirectoryOnly).Length));
			Dictionary<string, int> holds = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (string kind in ContentPackages.Kinds.Keys.Concat(new[] { OtherKind, PatchesKind, ModFolders.Scripts, ModFolders.Strings }))
			{
				if (counts.TryGetValue(kind, out int count) && count > 0)
				{
					holds[kind] = count;
				}
			}
			return new Contents { characters = CharactersIn(unitFiles), holds = holds };
		}

		/// <summary>The characters these unit files define, sorted (StudioMod.Characters): a file that can't be read is passed over.</summary>
		private static List<string> CharactersIn(IEnumerable<string> unitFiles)
		{
			List<string> units = new List<string>();
			HashSet<string> characters = new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> levels = new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> named = new HashSet<string>(StringComparer.Ordinal);
			foreach (string path in unitFiles)
			{
				JSONNode file;
				try
				{
					file = JSONNode.Parse(JsonText.StripComments(File.ReadAllText(path)));
				}
				catch (Exception)
				{
					continue;
				}
				if (file == null || !file.IsObject)
				{
					continue;
				}
				if (file["units"].IsObject)
				{
					foreach (KeyValuePair<string, JSONNode> unit in file["units"].Linq)
					{
						units.Add(unit.Key);
						NoteNext(unit.Key, unit.Value, named);
					}
				}
				if (file["characters"].IsObject)
				{
					foreach (KeyValuePair<string, JSONNode> character in file["characters"].Linq)
					{
						characters.Add(character.Key);
						if (character.Value != null && character.Value.IsObject && character.Value["levels"].IsObject)
						{
							foreach (KeyValuePair<string, JSONNode> level in character.Value["levels"].Linq)
							{
								levels.Add(level.Key);
								NoteNext(level.Key, level.Value, named);
							}
						}
					}
				}
			}
			HashSet<string> all = new HashSet<string>(units.Concat(characters), StringComparer.Ordinal);
			return units.Where(id => !named.Contains(id) && !levels.Contains(id) && !NamedAsLevel(id, all)).Concat(characters).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
		}

		/// <summary>Notes the next level a unit names (nextLevelArchetype), unless it names itself or none.</summary>
		private static void NoteNext(string id, JSONNode unit, HashSet<string> named)
		{
			if (unit == null || !unit.IsObject || !unit.HasKey("nextLevelArchetype"))
			{
				return;
			}
			string next = unit["nextLevelArchetype"].Value;
			if (!string.IsNullOrWhiteSpace(next) && next != id)
			{
				named.Add(next);
			}
		}

		/// <summary>Whether an id is named as a later level of another of these ids, as the kit and the game name characters' levels (UnitRanks.IdFor): &lt;id&gt;Lvl2 (or higher) beside &lt;id&gt; or &lt;id&gt;Lvl1.</summary>
		private static bool NamedAsLevel(string id, HashSet<string> all)
		{
			Match match = LevelId.Match(id);
			if (!match.Success || !int.TryParse(match.Groups[2].Value, out int place) || place < 2)
			{
				return false;
			}
			string first = match.Groups[1].Value;
			return all.Contains(first) || all.Contains(first + "Lvl1");
		}

		/// <summary>Adds to a kind's count.</summary>
		private static void Count(Dictionary<string, int> counts, string kind, int count)
		{
			counts.TryGetValue(kind, out int before);
			counts[kind] = before + count;
		}

		/// <summary>Notes the problems the game finds among the mods of one folder (given in the folder order it reads them in), as its ContentFileSystem does when it loads them: an id another mod has (the later one's), then a dependency missing, switched off or with a problem, or of a version outside the range named (and so on for the mods needing those), then dependency cycles. Mods switched off in mod.json take no part.</summary>
		private static void NoteFolderProblems(List<StudioMod> mods)
		{
			Dictionary<string, StudioMod> first = new Dictionary<string, StudioMod>(StringComparer.Ordinal);
			foreach (StudioMod mod in mods.Where(m => m.readable && m.Enabled && m.Id != ModPack.CoreId))
			{
				if (first.TryGetValue(mod.Id, out StudioMod earlier))
				{
					mod.Problem = StudioText.Get("mods.problem.duplicate", ("folder", Path.GetFileName(earlier.Root)), ("id", mod.Id));
				}
				else
				{
					first[mod.Id] = mod;
				}
			}
			List<StudioMod> loaded = mods.Where(m => m.readable && m.Enabled && m.Problem == null).ToList();
			bool changed = true;
			while (changed)
			{
				changed = false;
				Dictionary<string, StudioMod> available = loaded.Where(m => m.Problem == null).ToDictionary(m => m.Id, StringComparer.Ordinal);
				foreach (StudioMod mod in loaded.Where(m => m.Problem == null))
				{
					string missing = mod.manifest.dependencies.FirstOrDefault(d => d != ModPack.CoreId && !available.ContainsKey(d));
					if (missing != null)
					{
						mod.Problem = StudioText.Get("mods.problem.needs_mod", ("id", missing));
						changed = true;
						continue;
					}
					foreach (KeyValuePair<string, string> needed in mod.manifest.dependencyVersions.Where(d => d.Key != ModPack.CoreId))
					{
						if (!ModVersions.IsRange(needed.Value))
						{
							mod.Problem = StudioText.Get("mods.problem.bad_range", ("id", needed.Key), ("range", needed.Value));
							changed = true;
							break;
						}
						string misfit = ModVersions.Misfit(needed.Value, available[needed.Key].Version);
						if (misfit != null)
						{
							mod.Problem = StudioText.Get("mods.problem.misfit", ("id", needed.Key), ("range", needed.Value), ("misfit", misfit));
							changed = true;
							break;
						}
					}
				}
			}
			List<StudioMod> pending = loaded.Where(m => m.Problem == null).ToList();
			while (pending.Count > 0)
			{
				HashSet<string> waiting = new HashSet<string>(pending.Select(m => m.Id), StringComparer.Ordinal);
				StudioMod ready = pending.FirstOrDefault(m => !m.manifest.dependencies.Concat(m.manifest.loadAfter ?? new List<string>()).Any(waiting.Contains));
				if (ready == null)
				{
					string among = StudioText.List(pending.Select(m => m.Id));
					foreach (StudioMod mod in pending)
					{
						mod.Problem = StudioText.Get("mods.problem.cycle", ("mods", among));
					}
					break;
				}
				pending.Remove(ready);
			}
		}

		/// <summary>The folders in a folder, none when it can't be read.</summary>
		private static string[] Folders(string folder)
		{
			try
			{
				return Directory.GetDirectories(folder);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return new string[0];
			}
		}

		/// <summary>Every file under a folder, in name order, none when it can't be read.</summary>
		private static IEnumerable<string> FilesUnder(string root)
		{
			return FilesIn(root, "*", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal);
		}

		/// <summary>The files in a folder matching a pattern, none when it can't be read.</summary>
		private static string[] FilesIn(string folder, string pattern, SearchOption option)
		{
			try
			{
				return Directory.Exists(folder) ? Directory.GetFiles(folder, pattern, option) : new string[0];
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return new string[0];
			}
		}
	}
}
