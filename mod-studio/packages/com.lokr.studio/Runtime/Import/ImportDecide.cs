using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;

namespace Lokr.Studio.Import
{
	/// <summary>What the options make of a plan, before anything is written: the mod each pack goes into (the one chosen, the one an earlier import of the pack made, from its folder or, updated by its author, downloaded again elsewhere, else a new one named after its folder), the ids each renames (going again into the mod an earlier import of it made, each id as that import made it; else an id another mod or an earlier pack of the plan has always; one the game has when renaming is chosen, else the game's is replaced whole, as the old mod did), each piece's file in the mod, and what each piece becomes, in words. Decided again whenever an option changes.</summary>
	public static class ImportDecide
	{
		private static readonly Regex LevelId = new Regex("^(.+)Lvl([0-9]+)$");

		/// <summary>Decides the plan's targets, renames and words for these options against the game (null: the base game's).</summary>
		public static void Decide(ImportPlan plan, ImportOptions options, ImportGame game = null)
		{
			game = game ?? ImportGame.Game;
			Targets(plan, options);
			ImportOthers others = ImportOthers.Of(options.ModsFolder, plan.Packs.Where(p => !p.NewMod).Select(p => p.Target).Distinct().ToList());
			Dictionary<string, HashSet<string>> usedFiles = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
			foreach (ImportPack pack in plan.Packs)
			{
				Renames(pack, options, game, others);
				if (!usedFiles.TryGetValue(pack.Target, out HashSet<string> used))
				{
					used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
					usedFiles[pack.Target] = used;
				}
				Words(pack, game, used);
				List<ImportItem> taken = pack.Items.Where(i => i.Taken).ToList();
				others.Add(taken.SelectMany(i => i.UnitIds).Select(i => Renamed(pack, i)), taken.Where(i => i.Kind == ImportKind.Units).SelectMany(i => i.Heroes).Select(h => Renamed(pack, h)), taken.SelectMany(i => i.AbilityIds).Select(i => Renamed(pack, i)), ModName(pack));
			}
			foreach (ImportItem item in plan.Unknown)
			{
				item.Becomes = null;
			}
		}

		/// <summary>An id as a pack's renames make it.</summary>
		public static string Renamed(ImportPack pack, string id)
		{
			return id != null && pack.Renames.TryGetValue(id, out string renamed) ? renamed : id;
		}

		/// <summary>A text key as a pack's renames make it: an ability's name and description keys (SKILL_&lt;id&gt;_...) follow its id.</summary>
		public static string RenamedKey(ImportPack pack, string key)
		{
			if (pack.Renames.Count == 0 || !key.StartsWith("SKILL_", StringComparison.Ordinal))
			{
				return key;
			}
			foreach (KeyValuePair<string, string> rename in pack.Renames.OrderByDescending(r => r.Key.Length))
			{
				if (key.StartsWith("SKILL_" + rename.Key + "_", StringComparison.Ordinal))
				{
					return "SKILL_" + rename.Value + key.Substring(6 + rename.Key.Length);
				}
			}
			return key;
		}

		/// <summary>The name of the mod a pack goes into, as shown.</summary>
		public static string ModName(ImportPack pack)
		{
			StudioMod mod = pack.NewMod ? null : StudioMods.Read(pack.Target);
			return mod != null ? mod.Name : pack.NewMod && pack.Target != null ? Path.GetFileName(pack.Target) : pack.ModName;
		}

		/// <summary>Sets each pack's target mod: the one chosen, or one new mod for all (its id made from the name given), or each pack's own: the mod an earlier import of it went into (Earlier), else a new one of its folder's id (with -2, -3 ... while a mod or folder has it, or another pack of this plan takes it); a pack going into a mod an earlier import of it went into notes where that import came from (ImportPack.Earlier).</summary>
		private static void Targets(ImportPlan plan, ImportOptions options)
		{
			string folder = options.ModsFolder ?? "";
			HashSet<string> planned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			string Free(string id)
			{
				string made = string.IsNullOrEmpty(id) ? "imported" : id;
				string free = made;
				for (int n = 2; StudioMods.IdProblem(folder, free) != null || planned.Contains(free); n++)
				{
					free = made + "-" + n;
				}
				planned.Add(free);
				return free;
			}
			if (!string.IsNullOrEmpty(options.Into))
			{
				string into = Path.GetFullPath(options.Into);
				StudioMod chosen = StudioMods.Read(into);
				foreach (ImportPack pack in plan.Packs)
				{
					pack.Target = into;
					pack.NewMod = false;
					pack.Earlier = chosen == null ? null : Earlier(new[] { chosen }, pack).folder;
				}
				return;
			}
			if (options.OneMod)
			{
				string one = Path.Combine(folder, Free(NewModDialog.IdFrom(string.IsNullOrWhiteSpace(options.OneModName) ? StudioText.Get("import.one_mod_default") : options.OneModName)));
				foreach (ImportPack pack in plan.Packs)
				{
					pack.Target = one;
					pack.NewMod = true;
					pack.Earlier = null;
				}
				return;
			}
			List<StudioMod> mods = StudioMods.In(folder);
			foreach (ImportPack pack in plan.Packs)
			{
				(StudioMod mod, string from) earlier = Earlier(mods, pack);
				if (earlier.mod != null)
				{
					pack.Target = earlier.mod.Root;
					pack.NewMod = false;
					pack.Earlier = earlier.from;
					planned.Add(earlier.mod.Id);
					continue;
				}
				pack.Target = Path.Combine(folder, Free(pack.ModId));
				pack.NewMod = true;
				pack.Earlier = null;
			}
		}

		private static readonly Regex NumberAfter = new Regex("_[0-9]+$");

		/// <summary>The earlier import of a pack among mods (the latest): one whose import record names its folder (whatever the case of its letters on Windows); else, for an older mod's folder or a Lab project (not the shared folder or loose files), one whose record names a folder of the same name and holds a units or ability file of one of its pieces, or a file one of its pieces goes in by a name of its own (a Lab adventure's entry, a Lab atlas's file: ImportItem.Owns) (its author's update, downloaded again elsewhere); the mod and the folder its record names, or nulls.</summary>
		public static (StudioMod mod, string folder) Earlier(IEnumerable<StudioMod> mods, ImportPack pack)
		{
			List<(StudioMod mod, ImportRecord record)> records = mods.Select(m => (m, ImportRecord.Of(m.Root))).ToList();
			(StudioMod mod, string folder) Latest(Func<ImportRecord, string, bool> same)
			{
				return records.SelectMany(r => r.record.Sources.Where(f => same(r.record, f)).Select(f => (r.mod, folder: f, when: r.record.When(f) ?? ""))).OrderByDescending(e => e.when, StringComparer.Ordinal).Select(e => (e.mod, e.folder)).FirstOrDefault();
			}
			(StudioMod mod, string folder) exact = Latest((record, from) => SamePath(from, pack.Folder));
			if (exact.mod != null || pack.Format != ImportFormat.OldMod && pack.Format != ImportFormat.LabProject)
			{
				return exact;
			}
			HashSet<string> stems = new HashSet<string>(pack.Items.Where(i => (i.Kind == ImportKind.Units || i.Kind == ImportKind.Abilities) && i.Problem == null && !string.IsNullOrEmpty(i.Stem)).Select(i => i.Stem), StringComparer.OrdinalIgnoreCase);
			HashSet<string> owned = new HashSet<string>(pack.Items.Where(i => i.Problem == null).SelectMany(i => i.Owns), StringComparer.Ordinal);
			string name = Path.GetFileName((pack.Folder ?? "").TrimEnd('/', '\\'));
			bool Holds(ImportRecord record) => record.Files.Any(f => owned.Contains(f) || (f.StartsWith(CharacterUnits.Folder + "/", StringComparison.Ordinal) || f.StartsWith(Lokr.Studio.AbilityFiles.Folder + "/", StringComparison.Ordinal)) && (stems.Contains(Path.GetFileNameWithoutExtension(f)) || stems.Contains(NumberAfter.Replace(Path.GetFileNameWithoutExtension(f), ""))));
			return stems.Count == 0 && owned.Count == 0 ? (null, null) : Latest((record, from) => string.Equals(Path.GetFileName(from.TrimEnd('/', '\\')), name, StringComparison.OrdinalIgnoreCase) && Holds(record));
		}

		/// <summary>Whether two paths name the same folder (their full forms without a trailing separator; any case of letters on Windows).</summary>
		private static bool SamePath(string a, string b)
		{
			try
			{
				return string.Equals(Path.GetFullPath(a).TrimEnd('/', '\\'), Path.GetFullPath(b).TrimEnd('/', '\\'), Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException)
			{
				return false;
			}
		}

		/// <summary>Decides a pack's renames and replacements: going again into the mod an earlier import of it made, each id that import took stays as it made it (renamed or not, the game's replaced again), whatever the options say now, so the new import updates what came from it; any other unit, hero (unique id) and ability id it defines that the game has is replaced (its game unit or ability, whole) or renamed as the options say; one another mod (or an earlier pack going elsewhere) has is renamed. A level named &lt;id&gt;Lvl&lt;n&gt; follows its first level's new id; another gets a number after it (an ability _2, _3 ...) while taken.</summary>
		private static void Renames(ImportPack pack, ImportOptions options, ImportGame game, ImportOthers others)
		{
			pack.Renames.Clear();
			pack.ReplacesUnits.Clear();
			pack.ReplacesAbilities.Clear();
			List<ImportItem> taken = pack.Items.Where(i => i.Taken).ToList();
			List<string> units = taken.SelectMany(i => i.UnitIds).Distinct().ToList();
			List<string> heroes = taken.Where(i => i.Kind == ImportKind.Units).SelectMany(i => i.Heroes).Distinct().ToList();
			List<string> abilities = taken.SelectMany(i => i.AbilityIds).Distinct().ToList();
			HashSet<string> defined = new HashSet<string>(units.Concat(heroes), StringComparer.Ordinal);
			HashSet<string> chosen = new HashSet<string>(StringComparer.Ordinal);
			Dictionary<string, string> before = pack.Earlier != null && !pack.NewMod ? ImportRecord.Of(pack.Target).Ids(pack.Earlier) : new Dictionary<string, string>(StringComparer.Ordinal);
			bool Kept(string id, Func<string, bool> gameHas, HashSet<string> replaces)
			{
				if (!before.TryGetValue(id, out string made) || string.IsNullOrEmpty(made))
				{
					return false;
				}
				if (made != id)
				{
					pack.Renames[id] = made;
					chosen.Add(made);
				}
				else if (replaces != null && gameHas(id))
				{
					replaces.Add(id);
				}
				return true;
			}
			bool UnitTaken(string id) => game.Unit(id) != null || game.HasUniqueId(id) || others.Unit(id) != null || others.UniqueId(id) != null || chosen.Contains(id) || defined.Contains(id);
			foreach (string id in units.OrderBy(u => LevelId.IsMatch(u) ? 1 : 0).ThenBy(u => u, StringComparer.Ordinal))
			{
				if (Kept(id, u => game.Unit(u) != null, pack.ReplacesUnits))
				{
					continue;
				}
				bool game1 = game.Unit(id) != null;
				if (others.Unit(id) == null && !(game1 && options.RenameTaken))
				{
					if (game1)
					{
						pack.ReplacesUnits.Add(id);
					}
					continue;
				}
				Match level = LevelId.Match(id);
				string made = level.Success && pack.Renames.TryGetValue(level.Groups[1].Value, out string first) ? first + "Lvl" + level.Groups[2].Value : null;
				if (made == null || UnitTaken(made))
				{
					made = Numbered(id, "", UnitTaken);
				}
				pack.Renames[id] = made;
				chosen.Add(made);
			}
			foreach (string id in heroes.Where(h => !pack.Renames.ContainsKey(h)))
			{
				if (Kept(id, game.HasUniqueId, null))
				{
					continue;
				}
				bool gameHas = game.HasUniqueId(id);
				if (others.UniqueId(id) == null && !(gameHas && options.RenameTaken))
				{
					continue;
				}
				string made = Numbered(id, "", UnitTaken);
				pack.Renames[id] = made;
				chosen.Add(made);
			}
			HashSet<string> definedAbilities = new HashSet<string>(abilities, StringComparer.Ordinal);
			bool AbilityTaken(string id) => game.Ability(id) != null || others.Ability(id) != null || chosen.Contains(id) || definedAbilities.Contains(id);
			foreach (string id in abilities)
			{
				if (Kept(id, a => game.Ability(a) != null, pack.ReplacesAbilities))
				{
					continue;
				}
				bool gameHas = game.Ability(id) != null;
				if (others.Ability(id) == null && !(gameHas && options.RenameTaken))
				{
					if (gameHas)
					{
						pack.ReplacesAbilities.Add(id);
					}
					continue;
				}
				string made = Numbered(id, "_", AbilityTaken);
				pack.Renames[id] = made;
				chosen.Add(made);
			}
		}

		/// <summary>An id with 2, 3, ... after it (joined by the separator) until one isn't taken.</summary>
		private static string Numbered(string id, string separator, Func<string, bool> taken)
		{
			for (int n = 2; ; n++)
			{
				string made = id + separator + n;
				if (!taken(made))
				{
					return made;
				}
			}
		}

		/// <summary>A file name for a mod's own file of a kind: the old file's (letters, digits, _ and - kept), unless the game has a file of that name in the kind (a mod's file of that name would replace the game's whole) or another piece going into the same mod takes it, then with a number after it.</summary>
		private static string FreeName(string name, Func<string, bool> gameHas, string folder, HashSet<string> used)
		{
			string clean = new string((name ?? "").Select(c => char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-' ? c : '_').ToArray());
			if (clean.Length == 0)
			{
				clean = "imported";
			}
			string made = clean;
			for (int n = 2; gameHas(made) || used.Contains(folder + "/" + made); n++)
			{
				made = clean + "_" + n;
			}
			used.Add(folder + "/" + made);
			return made;
		}

		/// <summary>Says what each of a pack's pieces becomes (its file in the mod decided for units and abilities, the names renamed and what isn't kept noted).</summary>
		private static void Words(ImportPack pack, ImportGame game, HashSet<string> used)
		{
			foreach (ImportItem item in pack.Items)
			{
				item.Becomes = null;
				if (item.Problem != null)
				{
					continue;
				}
				List<string> notes = new List<string>();
				switch (item.Kind)
				{
					case ImportKind.Units:
						item.Target = CharacterUnits.Folder + "/" + FreeName(item.Stem, game.HasUnitFile, CharacterUnits.Folder, used) + ".json";
						item.Becomes = Becomes(pack, item, item.UnitIds, pack.ReplacesUnits, id => game.Unit(id)?.File, CharacterUnits.Folder, notes);
						break;
					case ImportKind.Abilities:
						item.Target = Lokr.Studio.AbilityFiles.Folder + "/" + FreeName(item.Stem, game.HasAbilityFile, Lokr.Studio.AbilityFiles.Folder, used) + ".json";
						item.Becomes = Becomes(pack, item, item.AbilityIds, pack.ReplacesAbilities, game.AbilityFile, Lokr.Studio.AbilityFiles.Folder, notes);
						break;
					case ImportKind.Roster:
						item.Becomes = StudioText.List(item.Heroes.Select(h => game.Roster(Renamed(pack, h)) != null ? StudioText.Get("import.becomes.roster_game", ("hero", Renamed(pack, h)), ("file", CharacterFiles.RosterFolder + "/" + Renamed(pack, h) + ".patch.json")) : StudioText.Get("import.becomes.roster", ("hero", Renamed(pack, h)), ("file", CharacterFiles.RosterFolder + "/" + Renamed(pack, h) + ".json"))));
						break;
					case ImportKind.Icon:
						item.Becomes = StudioText.Get("import.becomes.icon", ("file", item.Target), ("icon", item.Stem));
						break;
					case ImportKind.Portrait:
						PortraitSlot slot = (PortraitSlot)Enum.Parse(typeof(PortraitSlot), item.Stem);
						item.Becomes = StudioText.Get("import.becomes.portrait", ("file", OldPacks.PortraitTarget(pack, item.Heroes[0], slot)), ("hero", Renamed(pack, item.Heroes[0])), ("place", CharacterWords.Slot(slot)));
						break;
					case ImportKind.Sounds:
						string group = OldPacks.SoundGroup(pack, item.Heroes[0], item.Stem);
						item.Becomes = StudioText.Get("import.becomes.sounds", ("group", group), ("folder", Lokr.Studio.Sounds.ModSoundGroups.Folder + "/"), ("unit", Renamed(pack, item.Heroes[0])), ("moment", item.Stem));
						break;
					case ImportKind.Reskin:
						Reskin(pack, item);
						break;
					case ImportKind.Text:
						item.Becomes = StudioText.Get("import.becomes.text", ("language", TextLanguages.NameOf(item.Stem)), ("file", Lokr.Studio.AbilityFiles.StringsFolder + "/" + item.Stem + ".json"));
						break;
					case ImportKind.Language:
					case ImportKind.Effect:
					case ImportKind.Projectile:
					case ImportKind.Rig:
						item.Becomes = item.Target;
						break;
					case ImportKind.Adventure:
					case ImportKind.Atlas:
					case ImportKind.Encounter:
						item.Becomes = item.Say?.Invoke(pack, notes);
						break;
				}
				if (item.Becomes != null && item.Notes.Count > 0)
				{
					notes.AddRange(item.Notes);
				}
				if (item.Becomes != null && notes.Count > 0)
				{
					item.Becomes = StudioText.Get("import.becomes.with_notes", ("becomes", item.Becomes), ("notes", string.Join("; ", notes)));
				}
			}
		}

		/// <summary>What a piece of units or abilities becomes: its own file (the ids not replacing the game's), each game id it replaces a patch of the game's file, with its renames, the game's renamed names it uses and the keys it repeats noted.</summary>
		private static string Becomes(ImportPack pack, ImportItem item, List<string> ids, HashSet<string> replaced, Func<string, string> gameFile, string folder, List<string> notes)
		{
			List<string> parts = new List<string>();
			if (ids.Any(i => !replaced.Contains(i)))
			{
				parts.Add(item.Target);
			}
			foreach (string id in ids.Where(replaced.Contains))
			{
				parts.Add(StudioText.Get("import.becomes.replaces", ("id", id), ("file", folder + "/" + gameFile(id) + ".patch.json")));
			}
			List<string> renamed = ids.Concat(item.Heroes).Distinct().Where(i => pack.Renames.ContainsKey(i)).Select(i => StudioText.Get("import.note.renamed_one", ("old", i), ("new", pack.Renames[i]))).ToList();
			if (renamed.Count > 0)
			{
				notes.Add(StudioText.Get("import.note.renamed", ("names", StudioText.List(renamed))));
			}
			if (item.GameRenamed.Count > 0)
			{
				notes.Add(StudioText.Get("import.note.game_renamed", ("names", StudioText.List(item.GameRenamed.OrderBy(n => n, StringComparer.Ordinal)))));
			}
			if (item.Repeats.Count > 0)
			{
				notes.Add(StudioText.Get("import.note.repeats", ("keys", StudioText.List(item.Repeats))));
			}
			return StudioText.List(parts);
		}

		/// <summary>What a reskin becomes: a repaint of each of its pack's characters drawn in the view it names (its Model, any case), their own body (assets/units/&lt;hero&gt;Rig/) drawn from the picture; none drawn with it leaves it unticked, with why.</summary>
		private static void Reskin(ImportPack pack, ImportItem item)
		{
			List<string> owners = ReskinOwners(pack, item.Stem);
			if (owners.Count == 0)
			{
				item.Problem = StudioText.Get("import.why.reskin_no_unit", ("name", item.Stem));
				item.Ticked = false;
				return;
			}
			item.Heroes.Clear();
			item.Heroes.AddRange(owners);
			item.Becomes = StudioText.List(owners.Select(o => StudioText.Get("import.becomes.reskin", ("hero", Renamed(pack, o)), ("folder", ReskinFolder(pack, o)))));
		}

		/// <summary>The characters of a pack drawn in a view of this name (its Model, any case): each by the unique id its unit states, or its unit id.</summary>
		internal static List<string> ReskinOwners(ImportPack pack, string model)
		{
			return pack.Items.Where(i => i.Kind == ImportKind.Units && i.Taken && i.Tree != null).SelectMany(i => i.Tree.Children).Where(u => string.Equals(u["Model"]?.GetString(), model, StringComparison.OrdinalIgnoreCase)).Select(u => string.IsNullOrEmpty(u["UniqueId"]?.GetString()) ? u.Key : u["UniqueId"].GetString()).Distinct().ToList();
		}

		/// <summary>The view (Model, as its unit spells it) a character of a pack is drawn in, among those a reskin of this name names (any case); the name itself when none is.</summary>
		internal static string ReskinModel(ImportPack pack, string owner, string model)
		{
			return pack.Items.Where(i => i.Kind == ImportKind.Units && i.Taken && i.Tree != null).SelectMany(i => i.Tree.Children).Where(u => string.Equals(u["Model"]?.GetString(), model, StringComparison.OrdinalIgnoreCase) && (u["UniqueId"]?.GetString() == owner || u.Key == owner)).Select(u => u["Model"].GetString()).FirstOrDefault() ?? model;
		}

		/// <summary>The folder a character's repainted body goes in (assets/units/&lt;id&gt;Rig/), its pack's renames applied.</summary>
		internal static string ReskinFolder(ImportPack pack, string owner)
		{
			return CharacterFiles.UnitsAssets + "/" + Renamed(pack, owner) + "Rig/";
		}
	}
}
