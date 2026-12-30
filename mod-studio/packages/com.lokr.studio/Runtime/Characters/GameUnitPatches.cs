using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Characters
{
	/// <summary>The game's own heroes and enemies as a mod changes them: each a patch of the game's unit file it is in (units/&lt;the game's file&gt;.patch.json, as the game merges it: GamePatch), read as that file with the patch merged in (a CharacterUnitFile whose Game is the game's file), so the workbench opens and saves the game's unit under its own id; saving writes only what differs from the game's (or the whole unit, when it is replaced whole), its roster entry a patch of the game's (roster/&lt;unique id&gt;.patch.json) and its words over the game's in the mod's text tables.</summary>
	public static class GameUnitPatches
	{
		private static readonly Dictionary<ICharacterSource, Dictionary<string, CharacterUnitFile>> filesBySource = new Dictionary<ICharacterSource, Dictionary<string, CharacterUnitFile>>();

		/// <summary>The patch file name's ending.</summary>
		public const string Suffix = ContentFileSystem.PatchSuffix + ".json";

		/// <summary>The game's unit files by name (without folder or ending), read from the game's units once per source.</summary>
		public static Dictionary<string, CharacterUnitFile> GameFiles(ICharacterSource source)
		{
			if (source == null)
			{
				return new Dictionary<string, CharacterUnitFile>(StringComparer.OrdinalIgnoreCase);
			}
			if (filesBySource.TryGetValue(source, out Dictionary<string, CharacterUnitFile> known))
			{
				return known;
			}
			Dictionary<string, CharacterUnitFile> files = new Dictionary<string, CharacterUnitFile>(StringComparer.OrdinalIgnoreCase);
			foreach (string id in source.UnitIds)
			{
				CharacterUnitFile file = source.Unit(id)?.File;
				string name = file?.Path == null ? null : FileName(file.Path);
				if (name != null && file.Root != null && !files.ContainsKey(name))
				{
					files[name] = file;
				}
			}
			filesBySource[source] = files;
			return files;
		}

		/// <summary>A unit file's name as the game knows it: without folder and ending.</summary>
		public static string FileName(string path)
		{
			string name = Path.GetFileName(path ?? "");
			if (name.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase))
			{
				return name.Substring(0, name.Length - Suffix.Length);
			}
			return Path.GetFileNameWithoutExtension(name);
		}

		/// <summary>The patch a mod writes for a game unit file of this name.</summary>
		public static string PatchPath(string modRoot, string gameFile)
		{
			return Path.Combine(Path.GetFullPath(modRoot), CharacterUnits.Folder, gameFile + Suffix);
		}

		/// <summary>The paths of a mod's patches of unit files (name.patch.json in the folders the game reads units from), in path order.</summary>
		public static List<string> Paths(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return new List<string>();
			}
			return ContentPackages.ModFoldersOnDisk(CharacterUnits.SystemFolder, modRoot).Where(Directory.Exists).SelectMany(f => SafeFiles(f)).Where(p => p.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)).Select(Path.GetFullPath).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
		}

		/// <summary>A mod's patches of the game's unit files, each read as the game's file with the patch merged in (its Game the game's file, its Named the units the patch names); a patch of a file the game hasn't, or that can't be read, has a Problem and no tree. None without a source.</summary>
		public static List<CharacterUnitFile> In(string modRoot, ICharacterSource source)
		{
			List<CharacterUnitFile> found = new List<CharacterUnitFile>();
			if (source == null)
			{
				return found;
			}
			Dictionary<string, CharacterUnitFile> game = GameFiles(source);
			foreach (string path in Paths(modRoot))
			{
				string text;
				try
				{
					text = File.ReadAllText(path);
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					found.Add(new CharacterUnitFile { Path = path, Problem = exception.Message });
					continue;
				}
				found.Add(Read(path, text, game.TryGetValue(FileName(path), out CharacterUnitFile shipped) ? shipped : null));
			}
			return found;
		}

		/// <summary>A patch's text read over the game's file it patches (null: the game has none of that name, a Problem).</summary>
		public static CharacterUnitFile Read(string path, string text, CharacterUnitFile game)
		{
			if (game?.Root == null)
			{
				return new CharacterUnitFile { Path = path, Text = text, Problem = "the game has no unit file " + FileName(path) };
			}
			JSONNode patch = CharacterJson.Read(text);
			if (CharacterJson.Missing(patch) || !patch.IsObject)
			{
				return new CharacterUnitFile { Path = path, Text = text, Problem = "not a JSON object" };
			}
			JSONNode merged;
			try
			{
				merged = GamePatch.Apply(game.Root, patch);
			}
			catch (FormatException exception)
			{
				return new CharacterUnitFile { Path = path, Text = text, Problem = exception.Message };
			}
			CharacterUnitFile file = new CharacterUnitFile { Path = path, Text = text, Root = merged, Game = game.Root.Clone(), Named = NamedIn(patch), Whole = new HashSet<string>(StringComparer.Ordinal) };
			CharacterUnits.Index(file);
			foreach (CharacterUnit unit in file.Units.Where(u => file.Named.Contains(u.Id)))
			{
				JSONNode entry = At(patch, unit);
				if (!CharacterJson.Missing(entry) && entry.IsObject && unit.Own.Count > 0 && StatesAll(entry, unit.Own))
				{
					file.Whole.Add(unit.Id);
				}
			}
			return file;
		}

		/// <summary>Whether a patch's entry states every key of an object, each object in it in turn (as a whole replacement does; what differs states only some).</summary>
		public static bool StatesAll(JSONNode entry, JSONNode own)
		{
			foreach (KeyValuePair<string, JSONNode> pair in own.Linq)
			{
				if (!entry.HasKey(pair.Key))
				{
					return false;
				}
				if (pair.Value.IsObject && (!entry[pair.Key].IsObject || !StatesAll(entry[pair.Key], pair.Value)))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>The text a patch file is saved with: what differs between the game's file and its tree (the units it states whole whole), every unit it names there even when it no longer differs; null when it would hold nothing (it can go).</summary>
		public static string Text(CharacterUnitFile file)
		{
			JSONObject patch = GamePatch.Diff(file.Game, file.Root);
			foreach (CharacterUnit unit in file.Units)
			{
				JSONNode shipped = At(file.Game, unit);
				if (file.Whole != null && file.Whole.Contains(unit.Id) && !CharacterJson.Missing(shipped))
				{
					Put(patch, unit, GamePatch.Whole(shipped, unit.Own));
				}
				else if (file.Named != null && file.Named.Contains(unit.Id) && CharacterJson.Missing(At(patch, unit)))
				{
					Put(patch, unit, new JSONObject());
				}
			}
			return patch.Count == 0 ? null : CharacterJson.Write(patch);
		}

		/// <summary>Whether a draft is one of the game's own units the mod changes (its first level in a patch of the game's file).</summary>
		public static bool ChangesGame(CharacterDraft draft)
		{
			return draft?.files?.levelUnits.FirstOrDefault()?.File?.Game != null;
		}

		/// <summary>A character's problems without those a draft of the game's own has by being the game's (its ids and unique id are the game's on purpose); the same list for any other draft.</summary>
		public static List<CharacterProblem> Excuse(CharacterDraft draft, List<CharacterProblem> problems)
		{
			if (!ChangesGame(draft))
			{
				return problems;
			}
			return problems.Where(p => p.Code != CharacterProblems.IdTakenByGame).ToList();
		}

		/// <summary>The patch file a draft of the game's own is saved in, or null.</summary>
		public static string FileOf(CharacterDraft draft)
		{
			return ChangesGame(draft) ? draft.files.levelUnits[0].File.Path : null;
		}

		/// <summary>Whether a draft of the game's own is saved whole (the same id replaced) rather than as what differs.</summary>
		public static bool IsWhole(CharacterDraft draft)
		{
			CharacterUnitFile file = ChangesGame(draft) ? draft.files.levelUnits[0].File : null;
			return file?.Whole != null && draft.files.levelUnits.All(u => file.Whole.Contains(u.Id));
		}

		/// <summary>Saves a draft of the game's own whole (the same id replaced, every key stated) or as what differs from the game's; false when it isn't one, or already is.</summary>
		public static bool SetWhole(CharacterDraft draft, bool whole)
		{
			if (!ChangesGame(draft) || IsWhole(draft) == whole)
			{
				return false;
			}
			CharacterUnitFile file = draft.files.levelUnits[0].File;
			foreach (CharacterUnit unit in draft.files.levelUnits)
			{
				if (whole)
				{
					file.Whole.Add(unit.Id);
				}
				else
				{
					file.Whole.Remove(unit.Id);
				}
			}
			file.Changed = true;
			return true;
		}

		/// <summary>How many of the game's values a draft of the game's own changes as it would be saved now (keys set, added or taken out, counted at the deepest object), 0 for none.</summary>
		public static int ChangeCount(CharacterDraft draft, ICharacterSource source)
		{
			if (!ChangesGame(draft))
			{
				return 0;
			}
			List<JSONNode> now = CharacterFiles.UnitObjects(draft, source);
			int count = 0;
			for (int i = 0; i < now.Count && i < draft.files.levelUnits.Count; i++)
			{
				JSONNode shipped = At(draft.files.levelUnits[i].File.Game, draft.files.levelUnits[i]);
				count += Count(GamePatch.Diff(shipped, now[i]));
			}
			return count;
		}

		/// <summary>The keys a patch sets or takes out, counted at the deepest object.</summary>
		public static int Count(JSONNode patch)
		{
			if (CharacterJson.Missing(patch) || !patch.IsObject)
			{
				return 0;
			}
			int count = 0;
			foreach (KeyValuePair<string, JSONNode> pair in patch.Linq)
			{
				if (pair.Key == GamePatch.Remove)
				{
					count += pair.Value.Count;
				}
				else if (pair.Value.IsObject && pair.Value.Count > 0)
				{
					count += Count(pair.Value);
				}
				else
				{
					count++;
				}
			}
			return count;
		}

		/// <summary>The units a game unit's character is made of, first level first: a "characters" entry's levels, else the unit and its next levels; empty when the game hasn't it.</summary>
		public static List<CharacterUnit> LevelsOf(ICharacterSource source, string unitId)
		{
			CharacterUnit unit = source?.Unit(unitId);
			if (unit == null)
			{
				return new List<CharacterUnit>();
			}
			if (unit.Character != null)
			{
				return unit.File.Units.Where(u => u.Character == unit.Character).ToList();
			}
			CharacterChain chain = new CharacterChain(null, source);
			return chain.Levels(unitId).Select(source.Unit).Where(u => u != null).ToList();
		}

		/// <summary>The id a game unit's character is opened by in a mod: its "characters" entry's key, else its first level's id.</summary>
		public static string CharacterIdOf(ICharacterSource source, string unitId)
		{
			CharacterUnit unit = source?.Unit(unitId);
			return unit == null ? null : unit.Character ?? unitId;
		}

		/// <summary>Starts changing one of the game's own units in a mod: its character named in a patch of the game's file (units/&lt;file&gt;.patch.json, made when missing; a patch there already kept, the character added to it), so it opens on the workbench under its own id and the mod's page lists it; changes nothing of the game's yet. Returns the id it opens by (CharacterIdOf), or null when the game hasn't the unit.</summary>
		public static string Start(string modRoot, ICharacterSource source, string unitId)
		{
			List<CharacterUnit> levels = LevelsOf(source, unitId);
			if (levels.Count == 0)
			{
				return null;
			}
			string gameFile = FileName(levels[0].File.Path);
			string path = PatchPath(modRoot, gameFile);
			JSONNode patch = File.Exists(path) ? CharacterJson.Read(File.ReadAllText(path)) : null;
			if (CharacterJson.Missing(patch) || !patch.IsObject)
			{
				patch = new JSONObject();
			}
			bool added = false;
			foreach (CharacterUnit level in levels)
			{
				if (CharacterJson.Missing(At(patch, level)))
				{
					Put(patch, level, new JSONObject());
					added = true;
				}
			}
			if (added || !File.Exists(path))
			{
				ModChange.Run(new[] { path }, null, Path.GetFullPath(modRoot), change =>
				{
					Directory.CreateDirectory(Path.GetDirectoryName(path));
					File.WriteAllText(path, CharacterJson.Write(patch));
				});
			}
			return CharacterIdOf(source, unitId);
		}

		/// <summary>The unit's own object at its place in a unit file's tree (or a patch of one): under "units", or its character's "levels"; null when it isn't there.</summary>
		public static JSONNode At(JSONNode root, CharacterUnit unit)
		{
			if (CharacterJson.Missing(root) || unit == null)
			{
				return null;
			}
			JSONNode holder = unit.Character != null ? root["characters"]?[unit.Character]?["levels"] : root["units"];
			if (CharacterJson.Missing(holder) || !holder.IsObject || !holder.HasKey(unit.Id))
			{
				return null;
			}
			return holder[unit.Id];
		}

		/// <summary>Puts an object at a unit's place in a tree (making the objects on the way).</summary>
		public static void Put(JSONNode root, CharacterUnit unit, JSONNode value)
		{
			JSONNode at = root;
			foreach (string step in unit.Character != null ? new[] { "characters", unit.Character, "levels" } : new[] { "units" })
			{
				if (CharacterJson.Missing(at[step]) || !at[step].IsObject)
				{
					at[step] = new JSONObject();
				}
				at = at[step];
			}
			at[unit.Id] = value;
		}

		/// <summary>Takes a character's units out of a patch's tree (and the objects left empty on the way); whether any was there.</summary>
		public static bool Take(JSONNode root, IEnumerable<CharacterUnit> units)
		{
			bool taken = false;
			foreach (CharacterUnit unit in units)
			{
				JSONNode holder = unit.Character != null ? root["characters"]?[unit.Character]?["levels"] : root["units"];
				if (!CharacterJson.Missing(holder) && holder.IsObject && holder.HasKey(unit.Id))
				{
					holder.Remove(unit.Id);
					taken = true;
				}
				if (unit.Character != null)
				{
					JSONNode character = root["characters"]?[unit.Character];
					if (!CharacterJson.Missing(character) && character.IsObject && (CharacterJson.Missing(character["levels"]) || character["levels"].Count == 0) && character.Linq.All(p => p.Key == "levels"))
					{
						root["characters"].Remove(unit.Character);
					}
				}
			}
			foreach (string key in new[] { "characters", "units" })
			{
				if (root.HasKey(key) && root[key].IsObject && root[key].Count == 0)
				{
					root.Remove(key);
				}
			}
			return taken;
		}

		/// <summary>The units a patch names: under "units", and in each character's "levels".</summary>
		public static HashSet<string> NamedIn(JSONNode patch)
		{
			HashSet<string> named = new HashSet<string>(StringComparer.Ordinal);
			JSONNode units = patch["units"];
			if (!CharacterJson.Missing(units) && units.IsObject)
			{
				named.UnionWith(units.Linq.Where(p => p.Key != GamePatch.Remove).Select(p => p.Key));
			}
			JSONNode characters = patch["characters"];
			if (!CharacterJson.Missing(characters) && characters.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> character in characters.Linq.Where(c => c.Value.IsObject))
				{
					JSONNode levels = character.Value["levels"];
					if (!CharacterJson.Missing(levels) && levels.IsObject)
					{
						named.UnionWith(levels.Linq.Where(p => p.Key != GamePatch.Remove).Select(p => p.Key));
					}
				}
			}
			return named;
		}

		private static IEnumerable<string> SafeFiles(string folder)
		{
			try
			{
				return Directory.GetFiles(folder, "*" + Suffix, SearchOption.AllDirectories);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return Enumerable.Empty<string>();
			}
		}
	}
}
