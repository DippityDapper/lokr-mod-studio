using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Characters
{
	/// <summary>One unit definition as its file writes it: its own fields (the file's own object, edited in place), and what its place in the file implies, as the game reads both forms (ability-unit-json.md, "Characters"): under "units" its parent is its InheritsFrom and its next level its nextLevelArchetype; as a level of a "characters" entry it inherits the level before it (the first its character's base), leads to the next and has its place as its level, unless it states these itself.</summary>
	public sealed class CharacterUnit
	{
		/// <summary>Its unit id.</summary>
		public string Id;

		/// <summary>Its own fields, the object in its file's tree.</summary>
		public JSONNode Own;

		/// <summary>The unit it inherits from, or null.</summary>
		public string Parent;

		/// <summary>Its next level's unit id, or null.</summary>
		public string Next;

		/// <summary>Its level (its level stat, else its place among its character's levels), or null when neither says.</summary>
		public int? Level;

		/// <summary>The character whose level it is (the "characters" entry's key), or null under "units".</summary>
		public string Character;

		/// <summary>The file it is in, or null for one not from a file on disk.</summary>
		public CharacterUnitFile File;
	}

	/// <summary>A unit file: its path, its tree (edited in place when a character in it is saved), its units in the file's order, and why it couldn't be read.</summary>
	public sealed class CharacterUnitFile
	{
		/// <summary>Its full path.</summary>
		public string Path;

		/// <summary>Its text as read, null for a file not written yet.</summary>
		public string Text;

		/// <summary>Its tree, or null when it couldn't be read.</summary>
		public JSONNode Root;

		/// <summary>Its units, in the file's order (a character's levels in theirs).</summary>
		public List<CharacterUnit> Units = new List<CharacterUnit>();

		/// <summary>Why it couldn't be read, or null.</summary>
		public string Problem;

		/// <summary>Whether its tree was changed since it was read, so saving writes it.</summary>
		public bool Changed;

		/// <summary>For a patch of one of the game's unit files (name.patch.json, GameUnitPatches): that file as the game ships it, which the patch is written against (its tree then holds the game's file with the patch merged in); null for a file of the mod's own.</summary>
		public JSONNode Game;

		/// <summary>For a patch: the units it names, written even when they no longer differ from the game's (so the mod still says it changes them).</summary>
		public HashSet<string> Named;

		/// <summary>For a patch: the units it states whole (the same id replaced as a whole) rather than only what differs.</summary>
		public HashSet<string> Whole;
	}

	/// <summary>Unit files read as the game reads them, in both forms ("units" and "characters"), and a mod's unit files found where the game finds them (ContentPackages: the old balance/unitdefinitions layout, units/, and each package's units/; patches of other units left out).</summary>
	public static class CharacterUnits
	{
		/// <summary>The game's folder of unit definitions, as a Resources path.</summary>
		public const string SystemFolder = "balance/unitdefinitions";

		/// <summary>The kind folder a mod's unit files are in.</summary>
		public const string Folder = "units";

		/// <summary>A unit file's units from its text (comments allowed); a file that isn't a JSON object, or whose "units" or "characters" isn't one, has a Problem and the units it could read.</summary>
		public static CharacterUnitFile Read(string path, string text)
		{
			CharacterUnitFile file = new CharacterUnitFile { Path = path, Text = text, Root = CharacterJson.Read(text) };
			if (CharacterJson.Missing(file.Root) || !file.Root.IsObject)
			{
				file.Root = null;
				file.Problem = "not a JSON object";
				return file;
			}
			Index(file);
			return file;
		}

		/// <summary>A new unit file's tree at this path, holding nothing yet.</summary>
		public static CharacterUnitFile New(string path)
		{
			return new CharacterUnitFile { Path = path, Root = new JSONObject(), Changed = true };
		}

		/// <summary>Reads the file's units from its tree again (after its tree was changed).</summary>
		public static void Index(CharacterUnitFile file)
		{
			file.Units.Clear();
			if (file.Root == null)
			{
				return;
			}
			JSONNode units = file.Root["units"];
			if (!CharacterJson.Missing(units) && units.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> unit in units.Linq)
				{
					if (unit.Value != null && unit.Value.IsObject)
					{
						file.Units.Add(new CharacterUnit { Id = unit.Key, Own = unit.Value, Parent = Text(unit.Value, "InheritsFrom"), Next = Text(unit.Value, "nextLevelArchetype"), Level = LevelStat(unit.Value), File = file });
					}
				}
			}
			else if (!CharacterJson.Missing(units))
			{
				file.Problem = "\"units\" isn't an object";
			}
			JSONNode characters = file.Root["characters"];
			if (!CharacterJson.Missing(characters) && characters.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> character in characters.Linq)
				{
					JSONNode levels = character.Value != null && character.Value.IsObject ? character.Value["levels"] : null;
					if (CharacterJson.Missing(levels) || !levels.IsObject)
					{
						continue;
					}
					string previous = Text(character.Value, "base");
					List<KeyValuePair<string, JSONNode>> ordered = levels.Linq.Where(l => l.Value != null && l.Value.IsObject).ToList();
					for (int i = 0; i < ordered.Count; i++)
					{
						JSONNode own = ordered[i].Value;
						file.Units.Add(new CharacterUnit
						{
							Id = ordered[i].Key,
							Own = own,
							Parent = Text(own, "InheritsFrom") ?? previous,
							Next = Text(own, "nextLevelArchetype") ?? (i + 1 < ordered.Count ? ordered[i + 1].Key : null),
							Level = LevelStat(own) ?? i + 1,
							Character = character.Key,
							File = file
						});
						previous = ordered[i].Key;
					}
				}
			}
			else if (!CharacterJson.Missing(characters))
			{
				file.Problem = "\"characters\" isn't an object";
			}
		}

		/// <summary>The unit files of a mod, in path order: every .json under the folders the game reads its units from (not patches, name.patch.json), read; none when it has none.</summary>
		public static List<CharacterUnitFile> InMod(string modRoot)
		{
			List<CharacterUnitFile> files = new List<CharacterUnitFile>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return files;
			}
			foreach (string path in Paths(modRoot))
			{
				string text;
				try
				{
					text = System.IO.File.ReadAllText(path);
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					files.Add(new CharacterUnitFile { Path = path, Problem = exception.Message });
					continue;
				}
				files.Add(Read(path, text));
			}
			return files;
		}

		/// <summary>The paths of a mod's unit files, in path order.</summary>
		public static List<string> Paths(string modRoot)
		{
			return ContentPackages.ModFoldersOnDisk(SystemFolder, modRoot).Where(Directory.Exists).SelectMany(f => SafeFiles(f)).Where(p => !p.EndsWith(ContentFileSystem.PatchSuffix + ".json", StringComparison.OrdinalIgnoreCase)).Select(System.IO.Path.GetFullPath).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
		}

		/// <summary>A field's text when it is one (a string or number), else null.</summary>
		public static string Text(JSONNode node, string key)
		{
			if (node == null || !node.IsObject || !node.HasKey(key))
			{
				return null;
			}
			JSONNode value = node[key];
			return value.IsString || value.IsNumber ? value.Value : null;
		}

		private static int? LevelStat(JSONNode own)
		{
			JSONNode stats = own["stats"];
			if (CharacterJson.Missing(stats) || !stats.IsObject || !stats.HasKey(CharacterStats.Level))
			{
				return null;
			}
			return CharacterChain.Number(stats[CharacterStats.Level]) is double level ? (int)Math.Round(level) : (int?)null;
		}

		private static IEnumerable<string> SafeFiles(string folder)
		{
			try
			{
				return Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return Enumerable.Empty<string>();
			}
		}
	}

	/// <summary>A unit's values as the game builds them by inheritance (UnityDefinitionsParser): a field from the nearest unit in its chain (itself, its parent, ...) that has it, stats merged stat by stat, the skills and skill progression lists whole; a mod's units looked up before the game's.</summary>
	public sealed class CharacterChain
	{
		private const int Deepest = 50;

		private readonly Dictionary<string, CharacterUnit> mod;

		private readonly ICharacterSource game;

		/// <summary>A chain over a mod's units (the first of an id in files' order wins, as the game keeps the first; a preferred file's before all) and the game's.</summary>
		public CharacterChain(IEnumerable<CharacterUnitFile> modFiles, ICharacterSource game, CharacterUnitFile preferred = null)
		{
			this.game = game;
			mod = new Dictionary<string, CharacterUnit>(StringComparer.Ordinal);
			List<CharacterUnitFile> files = (modFiles ?? Enumerable.Empty<CharacterUnitFile>()).ToList();
			if (preferred != null && files.Remove(preferred))
			{
				files.Insert(0, preferred);
			}
			foreach (CharacterUnit unit in files.SelectMany(f => f.Units))
			{
				if (!mod.ContainsKey(unit.Id))
				{
					mod[unit.Id] = unit;
				}
			}
		}

		/// <summary>The game's content the chain ends in (its units, heroes and abilities), or null.</summary>
		public ICharacterSource Game => game;

		/// <summary>A unit by id, the mod's before the game's; null when neither has it.</summary>
		public CharacterUnit Unit(string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return null;
			}
			return mod.TryGetValue(id, out CharacterUnit unit) ? unit : game?.Unit(id);
		}

		/// <summary>Whether the mod (not the game) has a unit of this id.</summary>
		public bool InMod(string id)
		{
			return id != null && mod.ContainsKey(id);
		}

		/// <summary>The units a unit inherits from, itself first, as far as they are known (a loop or a missing parent ends it).</summary>
		public List<CharacterUnit> Ancestry(string id)
		{
			List<CharacterUnit> chain = new List<CharacterUnit>();
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			for (CharacterUnit unit = Unit(id); unit != null && chain.Count < Deepest && seen.Add(unit.Id); unit = Unit(unit.Parent))
			{
				chain.Add(unit);
			}
			return chain;
		}

		/// <summary>A field's value from the nearest unit in the chain that has it, or null; nextLevelArchetype is never inherited.</summary>
		public JSONNode Field(string id, string key)
		{
			foreach (CharacterUnit unit in Ancestry(id))
			{
				if (unit.Own.HasKey(key))
				{
					return unit.Own[key];
				}
				if (key == "nextLevelArchetype")
				{
					return null;
				}
			}
			return null;
		}

		/// <summary>A field's text from the nearest unit in the chain that has it, or null.</summary>
		public string FieldText(string id, string key)
		{
			JSONNode value = Field(id, key);
			return value != null && (value.IsString || value.IsNumber) ? value.Value : null;
		}

		/// <summary>A stat's value from the nearest unit in the chain that states it (or, for level, its place), or null.</summary>
		public double? Stat(string id, string stat)
		{
			foreach (CharacterUnit unit in Ancestry(id))
			{
				JSONNode stats = unit.Own["stats"];
				if (!CharacterJson.Missing(stats) && stats.IsObject && stats.HasKey(stat))
				{
					return Number(stats[stat]);
				}
				if (stat == CharacterStats.Level && unit.Level.HasValue)
				{
					return unit.Level.Value;
				}
			}
			return null;
		}

		/// <summary>Every stat the chain states, each from the nearest unit stating it, in the order the farthest unit first states them.</summary>
		public Dictionary<string, double> Stats(string id)
		{
			Dictionary<string, double> stats = new Dictionary<string, double>(StringComparer.Ordinal);
			List<CharacterUnit> chain = Ancestry(id);
			for (int i = chain.Count - 1; i >= 0; i--)
			{
				JSONNode own = chain[i].Own["stats"];
				if (CharacterJson.Missing(own) || !own.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, JSONNode> stat in own.Linq)
				{
					if (Number(stat.Value) is double value)
					{
						stats[stat.Key] = value;
					}
				}
			}
			return stats;
		}

		/// <summary>A list of names (skills, a skill progression level) as the chain has it, or null.</summary>
		public List<string> Names(string id, string key)
		{
			JSONNode value = Field(id, key);
			return Names(value);
		}

		/// <summary>A list of names a node holds: an array's, or an object's values (as the game reads both), or null.</summary>
		public static List<string> Names(JSONNode value)
		{
			if (CharacterJson.Missing(value))
			{
				return null;
			}
			if (value.IsArray || value.IsObject)
			{
				return value.Children.Where(c => c.IsString || c.IsNumber).Select(c => c.Value).ToList();
			}
			return null;
		}

		/// <summary>A unit's levels from it on, following each one's next level (at most three, a loop ending them).</summary>
		public List<string> Levels(string firstId)
		{
			List<string> levels = new List<string>();
			for (CharacterUnit unit = Unit(firstId); unit != null && levels.Count < CharacterIds.MaxLevels && !levels.Contains(unit.Id); unit = Unit(unit.Next))
			{
				levels.Add(unit.Id);
			}
			return levels;
		}

		/// <summary>A value as the game reads a stat: a number, or text that reads as one ("1.0"), else null.</summary>
		public static double? Number(JSONNode value)
		{
			if (CharacterJson.Missing(value))
			{
				return null;
			}
			if (value.IsNumber)
			{
				return value.AsDouble;
			}
			if (value.IsBoolean)
			{
				return value.AsBool ? 1 : 0;
			}
			return value.IsString && double.TryParse(value.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double parsed) ? parsed : (double?)null;
		}
	}
}
