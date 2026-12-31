using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;

namespace Lokr.Studio.Characters
{
	/// <summary>A mod's text table: its file, the language its name says and its tree.</summary>
	internal sealed class CharacterStringsTable
	{
		public string path;

		public string language;

		public JSONNode root;

		public bool changed;
	}

	/// <summary>What a draft was read from (or will be saved to), so saving changes only what it must.</summary>
	internal sealed class CharacterDraftFiles
	{
		public List<CharacterUnitFile> unitFiles = new List<CharacterUnitFile>();

		public CharacterUnitFile pending;

		public List<JSONNode> pendingLevels;

		public List<CharacterUnit> levelUnits = new List<CharacterUnit>();

		public string rosterPath;

		public JSONNode roster;

		public List<CharacterStringsTable> tables = new List<CharacterStringsTable>();

		public Dictionary<PortraitSlot, string> portraits = new Dictionary<PortraitSlot, string>();

		public HashSet<PortraitSlot> drawn = new HashSet<PortraitSlot>();

		public Dictionary<PortraitSlot, string> pictureSources = new Dictionary<PortraitSlot, string>();

		public string notesPath;

		public JSONNode notes;

		public bool nameKeyOwn;

		public Dictionary<string, string> loadedFields = new Dictionary<string, string>(StringComparer.Ordinal);

		public CharacterUnitFile preferred;

		/// <summary>For one of the game's heroes changed by the mod: its roster entry as the game ships it (the roster file a patch is written against), else null.</summary>
		public JSONNode rosterGame;

		/// <summary>For one of the game's units changed by the mod: the game's own words by text key (shown until the mod writes its own, never written into the mod's tables as they are).</summary>
		public Dictionary<string, string> gameTexts = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The skill pool the game made the hero's picks of when read (its first level's own skillPool, with skills and no skillProgression of its own: the game makes pool[0] a skill, pool[1] the level 2 pick and pool[2] the level 3 pick), with the traits and picks read from it; null when it had none.</summary>
		public CharacterPoolPicks poolPicks;

		/// <summary>The unit variant the draft's look was read from (variants/&lt;name&gt;.json's full path), taken away when the look is; null for none.</summary>
		public string lookPath;

		/// <summary>A copy to change apart from these: every tree cloned, the units read again from the copies.</summary>
		public CharacterDraftFiles Clone()
		{
			CharacterDraftFiles copy = new CharacterDraftFiles
			{
				pendingLevels = pendingLevels?.Select(l => l?.Clone()).ToList(),
				rosterPath = rosterPath,
				roster = roster?.Clone(),
				tables = tables.Select(t => new CharacterStringsTable { path = t.path, language = t.language, root = t.root?.Clone(), changed = t.changed }).ToList(),
				portraits = new Dictionary<PortraitSlot, string>(portraits),
				drawn = new HashSet<PortraitSlot>(drawn),
				pictureSources = new Dictionary<PortraitSlot, string>(pictureSources),
				notesPath = notesPath,
				notes = notes?.Clone(),
				nameKeyOwn = nameKeyOwn,
				loadedFields = new Dictionary<string, string>(loadedFields, StringComparer.Ordinal),
				rosterGame = rosterGame,
				gameTexts = new Dictionary<string, string>(gameTexts, StringComparer.Ordinal),
				poolPicks = poolPicks,
				lookPath = lookPath
			};
			Dictionary<CharacterUnitFile, CharacterUnitFile> copied = new Dictionary<CharacterUnitFile, CharacterUnitFile>();
			foreach (CharacterUnitFile file in unitFiles)
			{
				CharacterUnitFile same = new CharacterUnitFile { Path = file.Path, Text = file.Text, Root = file.Root?.Clone(), Problem = file.Problem, Changed = file.Changed, Game = file.Game, Named = file.Named == null ? null : new HashSet<string>(file.Named, StringComparer.Ordinal), Whole = file.Whole == null ? null : new HashSet<string>(file.Whole, StringComparer.Ordinal) };
				if (same.Root != null)
				{
					CharacterUnits.Index(same);
					same.Problem = file.Problem;
				}
				copied[file] = same;
				copy.unitFiles.Add(same);
			}
			CharacterUnitFile Of(CharacterUnitFile file) => file != null && copied.TryGetValue(file, out CharacterUnitFile same) ? same : file;
			copy.pending = Of(pending);
			copy.preferred = Of(preferred);
			foreach (CharacterUnit unit in levelUnits)
			{
				CharacterUnitFile file = Of(unit.File);
				CharacterUnit same = file?.Units.FirstOrDefault(u => u.Id == unit.Id && u.Character == unit.Character);
				if (same != null)
				{
					same.Parent = unit.Parent;
				}
				copy.levelUnits.Add(same ?? unit);
			}
			return copy;
		}
	}

	/// <summary>The files saving a character writes (full path to its text) and takes away, and the pictures it copies in (to, from): as Save wrote them (through a ModChange, so a save failing on the way is put back), or as Render says they would be, without touching disk.</summary>
	public sealed class CharacterFilesOut
	{
		private readonly bool disk;

		private readonly ModChange change;

		/// <summary>Files written into, writing to disk too when disk (through change when given, which can put them back).</summary>
		internal CharacterFilesOut(bool disk, ModChange change = null)
		{
			this.disk = disk;
			this.change = change;
		}

		/// <summary>The files written, by full path, with their whole text.</summary>
		public Dictionary<string, string> Written { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The files taken away, by full path.</summary>
		public List<string> Removed { get; } = new List<string>();

		/// <summary>The pictures copied into the mod: where to (full path) from where.</summary>
		public Dictionary<string, string> Copied { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The pictures made and written into the mod (portraits drawn from the body or framed from a picture), by full path, as PNG bytes.</summary>
		public Dictionary<string, byte[]> Pictures { get; } = new Dictionary<string, byte[]>(StringComparer.Ordinal);

		/// <summary>Every file written, taken away or copied in, by full path.</summary>
		public IEnumerable<string> Paths => Written.Keys.Concat(Removed).Concat(Copied.Keys).Concat(Pictures.Keys).Distinct();

		/// <summary>Whether it writes to disk (Save) rather than only saying what saving would write (Render).</summary>
		internal bool Disk => disk;

		/// <summary>Writes a file's text.</summary>
		internal void Write(string path, string text)
		{
			Written[path] = text;
			Removed.Remove(path);
			if (disk && change != null)
			{
				change.Write(path, text);
			}
			else if (disk)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, text);
			}
		}

		/// <summary>Takes a file away.</summary>
		internal void Delete(string path)
		{
			Written.Remove(path);
			if (!Removed.Contains(path))
			{
				Removed.Add(path);
			}
			if (disk && change != null)
			{
				change.Delete(path);
			}
			else if (disk)
			{
				File.Delete(path);
			}
		}

		/// <summary>Takes a folder away once nothing is left in it (but what this save took away from it).</summary>
		internal void DeleteFolderIfEmpty(string folder)
		{
			if (!disk || !Directory.Exists(folder))
			{
				return;
			}
			string[] left = Directory.GetFileSystemEntries(folder);
			if (change == null)
			{
				if (left.Length == 0)
				{
					Directory.Delete(folder);
				}
				return;
			}
			if (left.All(entry => Path.GetFileName(entry).Contains(ModChange.AsideEnd)))
			{
				change.Delete(folder);
			}
		}

		/// <summary>Writes a picture made in the program (only when its bytes differ from the file's).</summary>
		internal void WritePicture(string path, byte[] png)
		{
			if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(png))
			{
				return;
			}
			Pictures[path] = png;
			Removed.Remove(path);
			if (disk && change != null)
			{
				change.WriteBytes(path, png);
			}
			else if (disk)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllBytes(path, png);
			}
		}

		/// <summary>Copies a picture into the mod.</summary>
		internal void Copy(string from, string to)
		{
			Copied[to] = from;
			if (disk)
			{
				change?.Keep(to);
				Directory.CreateDirectory(Path.GetDirectoryName(to));
				File.Copy(from, to, true);
			}
		}
	}

	/// <summary>A character read from a mod's own files and saved back to them, exactly as the moddable game reads them: its unit file (units/&lt;id&gt;.json in the "characters" form the kit writes for a new one: its levels inheriting one another; a character in the "units" form, as the kit's prefabs export one file per level, stays in it), its roster entry (roster/&lt;unique id&gt;.json), its text in the mod's strings/&lt;language&gt;.json tables, its portrait pictures (assets/images/), and what only the program needs (source/studio/characters/&lt;id&gt;.json, which the game never reads). Everything the draft doesn't model stays as the files have it, and a file is written only when something in it changed.</summary>
	public static class CharacterFiles
	{
		/// <summary>The folder of a mod's flipbook and rig folders (the units bundle's loose assets).</summary>
		public const string UnitsAssets = "assets/units";

		/// <summary>The folder a mod's new pictures go in (the images bundle's loose assets).</summary>
		public const string ImagesAssets = "assets/images";

		/// <summary>The folder of a mod's hero roster entries.</summary>
		public const string RosterFolder = "roster";

		/// <summary>The game's folder of roster entries, as a Resources path.</summary>
		public const string RosterSystemFolder = "balance/heroroster";

		/// <summary>The game's folder of abilities, as a Resources path.</summary>
		public const string AbilitiesSystemFolder = "balance/abilitiesscript";

		/// <summary>The folder of what only the program keeps about a character (the game never reads source/).</summary>
		public const string NotesFolder = ModFolders.Source + "/studio/characters";

		/// <summary>The notes' body word for a flipbook made from a folder of PNG frames outside it (its sources noted, so it is watched again when reopened).</summary>
		public const string FramesNote = "frames";

		private static readonly Regex FirstFrame = new Regex("^0+\\.png$", RegexOptions.IgnoreCase);

		private static readonly string[] PictureExtensions = { ".png", ".jpg", ".jpeg" };

		/// <summary>A language's code from a strings file's name, as the game reads them (case and _ or - don't matter; en_US is English, en).</summary>
		public static string Language(string fileName)
		{
			string code = (fileName ?? "").Trim().ToLowerInvariant().Replace('_', '-');
			return code == "en-us" ? CharacterText.English : code;
		}

		/// <summary>The characters a mod's unit files define (StudioMod.Characters), sorted; none for a folder that isn't a mod.</summary>
		public static IReadOnlyList<string> In(string modRoot)
		{
			return StudioMods.Read(modRoot)?.Characters ?? (IReadOnlyList<string>)new List<string>();
		}

		/// <summary>A character of a mod read from its files (characterId: a "characters" entry's key, or a "units" entry's id: its first level), the game's units it inherits from read through source (null: none known); null when the mod defines no such character.</summary>
		public static CharacterDraft Load(string modRoot, string characterId, ICharacterSource source)
		{
			modRoot = Path.GetFullPath(modRoot);
			CharacterDraftFiles files = new CharacterDraftFiles { unitFiles = CharacterUnits.InMod(modRoot) };
			CharacterUnit first = files.unitFiles.SelectMany(f => f.Units).FirstOrDefault(u => u.Character == characterId) ?? files.unitFiles.SelectMany(f => f.Units).FirstOrDefault(u => u.Id == characterId && u.Character == null);
			if (first == null)
			{
				List<CharacterUnitFile> patches = GameUnitPatches.In(modRoot, source).Where(f => f.Root != null).ToList();
				List<CharacterUnit> named = patches.SelectMany(f => f.Units.Where(u => f.Named.Contains(u.Id))).ToList();
				first = named.FirstOrDefault(u => u.Character == characterId) ?? named.FirstOrDefault(u => u.Id == characterId && u.Character == null);
				files.unitFiles.AddRange(patches);
			}
			if (first == null)
			{
				return null;
			}
			CharacterChain chain = new CharacterChain(files.unitFiles, source, first.File);
			foreach (string id in chain.Levels(first.Id).TakeWhile(chain.InMod))
			{
				files.levelUnits.Add(chain.Unit(id));
			}
			files.preferred = first.File;
			CharacterDraft draft = new CharacterDraft { Id = characterId, Saved = true, ModRoot = modRoot, files = files };
			Read(draft, chain, source);
			return draft;
		}

		/// <summary>A copy of a mod's character under a new id made from its English name (not taken in the mod or the game), not saved yet: each level's unit as saving the original writes it (its unique id, name key and links made the copy's own, a level inheriting another of its levels inheriting the copy's), its kind, name in English, story, further names, recruit lines, roster entry, body, portraits and their look; the body's own art folder is the caller's to duplicate (CharacterDuplicate). Null for a draft not read from a mod's files.</summary>
		public static CharacterDraft Duplicate(CharacterDraft original, ICharacterSource source, string englishName)
		{
			if (original?.files == null || original.levels.Count == 0)
			{
				return null;
			}
			string modRoot = original.ModRoot;
			List<JSONNode> owns = UnitObjects(original, source);
			CharacterDraftFiles files = new CharacterDraftFiles { unitFiles = CharacterUnits.InMod(modRoot) };
			string id = CharacterIds.FromName(englishName, Taken(modRoot, source, files.unitFiles));
			List<string> oldIds = original.levels.Select(l => l.UnitId).ToList();
			List<string> ids = CharacterIds.LevelIds(id, owns.Count);
			files.pendingLevels = new List<JSONNode>();
			for (int i = 0; i < owns.Count; i++)
			{
				JSONNode own = owns[i].Clone();
				string parent = CharacterUnits.Text(owns[i], "InheritsFrom") ?? ImpliedParent(original, i) ?? original.files.levelUnits[i].Parent;
				foreach (string key in new[] { "UniqueId", "Name", "nextLevelArchetype", "InheritsFrom" })
				{
					own.Remove(key);
				}
				int at = oldIds.IndexOf(parent);
				if (at >= 0 && at != i - 1)
				{
					own["InheritsFrom"] = ids[at];
				}
				else if (at < 0 && parent != null && !(i == 0 && parent == original.Base))
				{
					own["InheritsFrom"] = parent;
				}
				files.pendingLevels.Add(own);
			}
			CharacterDraft copy = Pending(modRoot, id, original.Base, files, source);
			CharacterDraft values = original.CloneValues();
			copy.Kind = values.Kind;
			copy.Name[CharacterText.English] = englishName;
			foreach (string language in values.Lore.Languages.ToList())
			{
				copy.Lore[language] = values.Lore[language];
			}
			copy.MoreNames.Clear();
			copy.MoreNames.AddRange(values.MoreNames);
			foreach (KeyValuePair<RecruitLine, CharacterText> line in values.RecruitLines)
			{
				foreach (string language in line.Value.Languages.ToList())
				{
					copy.RecruitLines[line.Key][language] = line.Value[language];
				}
			}
			copy.Roster.OnRoster = values.Roster.OnRoster;
			copy.Roster.Legend = values.Roster.Legend;
			copy.Roster.Locked = values.Roster.Locked;
			copy.Roster.UnlockAchievement = values.Roster.UnlockAchievement;
			copy.Roster.Recruit = values.Roster.Recruit;
			copy.Body = values.Body;
			copy.PortraitsFromPose = values.PortraitsFromPose;
			copy.TakePortraitLook(values.PortraitLook);
			foreach (KeyValuePair<PortraitSlot, string> portrait in values.Portraits)
			{
				copy.Portraits[portrait.Key] = CharacterPortraits.Full(original, portrait.Value);
			}
			copy.PickSlots.Clear();
			copy.PickSlots.AddRange(values.PickSlots);
			copy.StartedFrom = values.StartedFrom;
			return copy;
		}

		/// <summary>For a draft of one of the game's own units the mod changes: the game's own as it ships (no patch, roster patch or words of the mod's), read as a draft of the same id, what the workbench compares the draft with; null for a draft that isn't one.</summary>
		public static CharacterDraft GameOriginal(CharacterDraft draft, ICharacterSource source)
		{
			if (!GameUnitPatches.ChangesGame(draft))
			{
				return null;
			}
			CharacterUnit now = draft.files.levelUnits[0];
			CharacterUnitFile shipped = new CharacterUnitFile { Path = now.File.Path, Root = now.File.Game.Clone(), Game = now.File.Game, Named = new HashSet<string>(now.File.Named, StringComparer.Ordinal), Whole = new HashSet<string>(StringComparer.Ordinal) };
			CharacterUnits.Index(shipped);
			CharacterUnit first = shipped.Units.FirstOrDefault(u => u.Id == now.Id);
			if (first == null)
			{
				return null;
			}
			CharacterDraftFiles files = new CharacterDraftFiles { unitFiles = new List<CharacterUnitFile> { shipped }, preferred = shipped };
			CharacterChain chain = new CharacterChain(files.unitFiles, source, shipped);
			foreach (string id in chain.Levels(first.Id).TakeWhile(chain.InMod))
			{
				files.levelUnits.Add(chain.Unit(id));
			}
			CharacterDraft original = new CharacterDraft { Id = draft.Id, Saved = true, ModRoot = Path.Combine(Path.GetTempPath(), "lokr-studio-no-mod"), files = files };
			Read(original, chain, source);
			return original;
		}

		/// <summary>A new character in a mod, not saved yet: its id made from its English name (not taken in the mod or the game), a hero (three levels, inheriting the game's Hero, on the roster as a companion unlocked from the start, tagged as one: Hero, Minion and ct_minion, CharacterRoles) or an enemy (one level, inheriting Base); its stats the game's defaults, or like a game unit's levels (likeUnit: a first level's unit id, its main stats copied level by level).</summary>
		public static CharacterDraft New(string modRoot, string englishName, CharacterKind kind, ICharacterSource source, string likeUnit = null)
		{
			modRoot = Path.GetFullPath(modRoot);
			CharacterDraftFiles files = new CharacterDraftFiles { unitFiles = CharacterUnits.InMod(modRoot) };
			int count = kind == CharacterKind.Hero ? CharacterIds.MaxLevels : 1;
			files.pendingLevels = Enumerable.Range(0, count).Select(i => (JSONNode)new JSONObject()).ToList();
			if (kind == CharacterKind.Hero)
			{
				files.pendingLevels[0][CharacterFields.Tags] = string.Join("|", CharacterRoles.PlaceTags(false));
			}
			string id = CharacterIds.FromName(englishName, Taken(modRoot, source, files.unitFiles));
			CharacterDraft draft = Pending(modRoot, id, kind == CharacterKind.Hero ? "Hero" : "Base", files, source);
			draft.Name[CharacterText.English] = englishName;
			draft.Roster.OnRoster = kind == CharacterKind.Hero;
			draft.Kind = kind;
			if (!string.IsNullOrEmpty(likeUnit))
			{
				CharacterChain game = new CharacterChain(null, source);
				List<string> like = game.Levels(likeUnit);
				for (int i = 0; i < draft.levels.Count && like.Count > 0; i++)
				{
					string from = like[Math.Min(i, like.Count - 1)];
					foreach (string stat in CharacterStats.Main)
					{
						if (game.Stat(from, stat) is double value)
						{
							draft.levels[i].Set(stat, value);
						}
					}
				}
			}
			return draft;
		}

		/// <summary>A new character in a mod started from a game hero (heroFirstLevel: its first level's unit id), not saved yet: the hero's levels copied as its own (stats, basic attack, traits, level picks, body, sounds and the rest; its unique id, name key and the hero's own tag not), its id made from its English name, on the roster where the hero is (legend or companion), unlocked; StartedFrom names the hero. Null when the game has no such unit.</summary>
		public static CharacterDraft FromGameHero(string modRoot, ICharacterSource source, string heroFirstLevel, string englishName)
		{
			modRoot = Path.GetFullPath(modRoot);
			CharacterChain game = new CharacterChain(null, source);
			List<string> hero = game.Levels(heroFirstLevel);
			if (hero.Count == 0)
			{
				return null;
			}
			CharacterDraftFiles files = new CharacterDraftFiles { unitFiles = CharacterUnits.InMod(modRoot) };
			string id = CharacterIds.FromName(englishName, Taken(modRoot, source, files.unitFiles));
			List<string> ids = CharacterIds.LevelIds(id, hero.Count);
			string heroUnique = game.FieldText(heroFirstLevel, "UniqueId");
			string baseUnit = game.Unit(heroFirstLevel).Parent;
			files.pendingLevels = new List<JSONNode>();
			for (int i = 0; i < hero.Count; i++)
			{
				CharacterUnit level = game.Unit(hero[i]);
				JSONNode own = level.Own.Clone();
				foreach (string key in new[] { "UniqueId", "Name", "nextLevelArchetype", "InheritsFrom" })
				{
					own.Remove(key);
				}
				int parent = hero.IndexOf(level.Parent);
				if (parent >= 0 && parent != i - 1)
				{
					own["InheritsFrom"] = ids[parent];
				}
				else if (parent < 0 && level.Parent != (i == 0 ? baseUnit : null) && level.Parent != null)
				{
					own["InheritsFrom"] = level.Parent;
				}
				if (!string.IsNullOrEmpty(heroUnique) && own.HasKey("cinematicTags") && own["cinematicTags"].IsString)
				{
					own["cinematicTags"] = string.Join("|", own["cinematicTags"].Value.Split('|').Where(tag => tag != heroUnique));
				}
				files.pendingLevels.Add(own);
			}
			CharacterDraft draft = Pending(modRoot, id, baseUnit, files, source);
			draft.Name[CharacterText.English] = englishName;
			draft.Kind = CharacterKind.Hero;
			draft.Roster.OnRoster = true;
			JSONNode entry = string.IsNullOrEmpty(heroUnique) ? null : source?.Roster(heroUnique);
			draft.Roster.Legend = !CharacterJson.Missing(entry) && entry.HasKey("legend") && entry["legend"].AsBool;
			draft.StartedFrom = heroFirstLevel;
			return draft;
		}

		/// <summary>Saves a draft as its mod's files, whole or not at all (ModChange: what it would write checked first, nothing written when the computer won't let it, ModChangeBlocked; what was written put back when a step fails, ModChangeFailed; only what changed is written; a new one's id is kept from now on) and reads it back, so the draft is what the files now hold; its mod's gameApi raised when a body draws a shader of its bundles (BundleShaders.NeedsApi) or the building-block shader (BlockShaders.NeedsApi). A hero off the roster, or an enemy, loses the roster entry it was read with; a portrait taken off loses its picture; a hero's pictures are written at their slots' sizes, and with a painter the slots without one are drawn from its body (and a flipbook body's fight portraits given their own poses when placed). Returns what it wrote.</summary>
		public static CharacterFilesOut Save(CharacterDraft draft, ICharacterSource source, IPortraitPainter painter = null)
		{
			CharacterFilesOut would = Render(draft, source);
			CharacterFilesOut written = null;
			List<string> poses = new List<string>();
			if (painter != null && (draft.Body.Kind == BodyKind.Flipbook || draft.Body.Kind == BodyKind.Krita) && !string.IsNullOrEmpty(draft.Body.Folder))
			{
				string body = Path.Combine(draft.ModRoot, draft.Body.Folder.Replace('/', Path.DirectorySeparatorChar));
				poses.AddRange(new[] { "PortraitInitiative", "PortraitTurn" }.Select(place => Path.Combine(body, place, "frame_000.png")));
			}
			ModChange.Run(would.Written.Keys.Concat(would.Copied.Keys).Concat(poses), would.Removed, draft.ModRoot, change =>
			{
				written = new CharacterFilesOut(true, change);
				Write(draft, source, written, painter);
			});
			if (written != null && written.Written.Values.Any(Effects.BundleShaders.In))
			{
				Effects.BundleShaders.NeedsApi(draft.ModRoot);
			}
			if (written != null && written.Written.Values.Any(Effects.BlockShaders.In))
			{
				Effects.BlockShaders.NeedsApi(draft.ModRoot);
			}
			CharacterDraftFiles files = draft.files;
			string id = draft.Id;
			string character = files.levelUnits.FirstOrDefault()?.Character;
			CharacterDraft read = Load(draft.ModRoot, character ?? draft.levels[0].UnitId, source);
			draft.files = read.files;
			draft.Saved = true;
			draft.Id = character ?? id;
			Read(draft, new CharacterChain(read.files.unitFiles, source, read.files.preferred), source);
			return written;
		}

		/// <summary>The files saving a draft would write and take away now (whole texts, by full path), without touching disk or the draft: what the running game lays over the mod's files while it is unsaved.</summary>
		public static CharacterFilesOut Render(CharacterDraft draft, ICharacterSource source)
		{
			CharacterFilesOut would = new CharacterFilesOut(false);
			Write(draft.Clone(), source, would, null);
			return would;
		}

		/// <summary>Saves a draft into files (to disk or memory): its units, roster entry, texts (into its text tables as they are on disk now, so text others wrote since it was read stays), portraits (pictures only on disk) and notes.</summary>
		private static void Write(CharacterDraft draft, ICharacterSource source, CharacterFilesOut output, IPortraitPainter painter)
		{
			CharacterDraftFiles files = draft.files;
			files.tables = Tables(draft.ModRoot);
			WriteUnitTrees(draft, source);
			if (GameUnitPatches.ChangesGame(draft))
			{
				files.levelUnits[0].File.Named.UnionWith(files.levelUnits.Where(u => u.File == files.levelUnits[0].File).Select(u => u.Id));
			}
			foreach (CharacterUnitFile file in files.unitFiles.Where(f => f.Changed && f.Root != null))
			{
				if (file.Game != null)
				{
					string patch = GameUnitPatches.Text(file);
					if (patch != null)
					{
						output.Write(file.Path, patch);
					}
					else if (File.Exists(file.Path))
					{
						output.Delete(file.Path);
					}
					continue;
				}
				if (file.Root.IsObject && file.Root.Count == 1 && file.Root.HasKey("units") && file.Root["units"].Count == 0 && File.Exists(file.Path))
				{
					output.Delete(file.Path);
					continue;
				}
				output.Write(file.Path, CharacterJson.Write(file.Root));
			}
			WriteRoster(draft, output);
			BodyLooks.Write(draft, output);
			WriteTexts(draft, output);
			WritePortraits(draft, source, output, painter);
			WritePortraitPoses(draft, source, output, painter);
			WriteNotes(draft, output);
		}

		/// <summary>Writes the draft's units into its files' trees (in memory): its levels made or restructured, every level's Fields where they differ from what was read, then what the draft models (WriteUnits).</summary>
		private static void WriteUnitTrees(CharacterDraft draft, ICharacterSource source)
		{
			CharacterDraftFiles files = draft.files;
			if (draft.Kind == CharacterKind.Enemy)
			{
				draft.Picks.ForEach(p => p.Clear());
				if (draft.Base == "Hero")
				{
					draft.Base = "Base";
				}
			}
			if (!draft.Saved)
			{
				BuildPending(draft);
			}
			else
			{
				Restructure(draft);
			}
			WriteFields(draft);
			CharacterChain chain = new CharacterChain(files.unitFiles, source, files.levelUnits[0].File);
			WriteUnits(draft, chain, source);
		}

		/// <summary>Writes each level's Fields into its unit's own object where they differ from what was read: a key changed or added set (a copy), a key read and since taken out removed, any other key left as the file has it (what the levels' restructuring wrote too); the files' units read again when a level's InheritsFrom or next level changed.</summary>
		private static void WriteFields(CharacterDraft draft)
		{
			CharacterDraftFiles files = draft.files;
			bool linked = false;
			for (int i = 0; i < draft.levels.Count && i < files.levelUnits.Count; i++)
			{
				CharacterUnit unit = files.levelUnits[i];
				CharacterLevel level = draft.levels[i];
				foreach (KeyValuePair<string, JSONNode> field in level.fields.Linq.ToList())
				{
					if (CharacterFields.Modeled(field.Key, i) || level.loadedFields.HasKey(field.Key) && CharacterJson.Same(level.loadedFields[field.Key], field.Value) || unit.Own.HasKey(field.Key) && CharacterJson.Same(unit.Own[field.Key], field.Value))
					{
						continue;
					}
					unit.Own[field.Key] = field.Value.Clone();
					unit.File.Changed = true;
					linked |= field.Key == "InheritsFrom" || field.Key == "nextLevelArchetype";
				}
				foreach (string key in level.loadedFields.Linq.Select(f => f.Key).ToList())
				{
					if (!level.fields.HasKey(key) && unit.Own.HasKey(key) && !CharacterFields.Modeled(key, i))
					{
						unit.Own.Remove(key);
						unit.File.Changed = true;
						linked |= key == "InheritsFrom" || key == "nextLevelArchetype";
					}
				}
			}
			if (!linked)
			{
				return;
			}
			foreach (CharacterUnitFile file in files.levelUnits.Select(u => u.File).Distinct().ToList())
			{
				CharacterUnits.Index(file);
			}
			files.levelUnits = files.levelUnits.Select(u => u.File.Units.First(n => n.Id == u.Id)).ToList();
		}

		/// <summary>A level's unit (0 for the first) as saving the draft now would write it in its file: its own object's text (CharacterJson), without touching disk or the draft.</summary>
		public static string UnitText(CharacterDraft draft, ICharacterSource source, int level)
		{
			JSONNode own = UnitObject(draft, source, level);
			return own == null ? null : CharacterJson.Write(own);
		}

		/// <summary>A level's unit as saving the draft now would write it (a copy), or null for a level it hasn't.</summary>
		public static JSONNode UnitObject(CharacterDraft draft, ICharacterSource source, int level)
		{
			if (draft?.files == null || level < 0 || level >= draft.levels.Count)
			{
				return null;
			}
			CharacterDraft copy = draft.Clone();
			WriteUnitTrees(copy, source);
			return copy.files.levelUnits[level].Own.Clone();
		}

		/// <summary>Every level's unit as saving the draft now would write it (copies, first to last), made at once; empty for a draft not read from files.</summary>
		public static List<JSONNode> UnitObjects(CharacterDraft draft, ICharacterSource source)
		{
			if (draft?.files == null || draft.levels.Count == 0)
			{
				return new List<JSONNode>();
			}
			CharacterDraft copy = draft.Clone();
			WriteUnitTrees(copy, source);
			return copy.files.levelUnits.Take(draft.levels.Count).Select(u => u.Own.Clone()).ToList();
		}

		/// <summary>The unit a level's file entry inherits from when it doesn't state InheritsFrom itself: a character's base for its first level (its "characters" entry's), the level before for a later one; null for one under "units", which states its own.</summary>
		public static string ImpliedParent(CharacterDraft draft, int level)
		{
			CharacterUnit unit = draft?.files != null && level >= 0 && level < draft.files.levelUnits.Count ? draft.files.levelUnits[level] : null;
			if (unit?.Character == null)
			{
				return null;
			}
			return level == 0 ? draft.Base : draft.levels[level - 1].UnitId;
		}

		/// <summary>Takes a level's unit as typed in full (the Advanced view's apply: its own object's every field) into the draft as one change: what the draft models read from it as the game would (stats, and for the first level its body, basic attack, skills, level picks, sounds, name key, portrait colour and base), every other field kept as given; returns why not as a code (null: taken): "object" (not a JSON object), "stats" (stats not an object), "stat:&lt;name&gt;" (a stat that isn't a number), "unique_id" (a changed unique id: the workbench keeps it). A first level left without its unique id or name key keeps the draft's.</summary>
		public static string ApplyUnit(CharacterDraft draft, ICharacterSource source, int level, JSONNode typed)
		{
			if (draft == null || level < 0 || level >= draft.levels.Count)
			{
				return "level";
			}
			if (CharacterJson.Missing(typed) || !typed.IsObject)
			{
				return "object";
			}
			JSONNode stats = typed["stats"];
			if (!CharacterJson.Missing(stats) && !stats.IsObject)
			{
				return "stats";
			}
			if (!CharacterJson.Missing(stats) && stats.Linq.Any(s => CharacterChain.Number(s.Value) == null))
			{
				return "stat:" + stats.Linq.First(s => CharacterChain.Number(s.Value) == null).Key;
			}
			CharacterDraft copy = draft.Clone();
			WriteUnitTrees(copy, source);
			CharacterUnit unit = copy.files.levelUnits[level];
			if (level == 0 && typed.HasKey("UniqueId") && CharacterFields.TextOf(typed["UniqueId"]) != copy.UniqueId)
			{
				return "unique_id";
			}
			foreach (string key in unit.Own.Linq.Select(f => f.Key).ToList())
			{
				unit.Own.Remove(key);
			}
			foreach (KeyValuePair<string, JSONNode> field in typed.Linq)
			{
				unit.Own[field.Key] = field.Value.Clone();
			}
			if (level == 0 && !typed.HasKey("UniqueId"))
			{
				unit.Own["UniqueId"] = copy.UniqueId;
			}
			if (level == 0 && !typed.HasKey("Name") && copy.NameKey != null)
			{
				unit.Own["Name"] = copy.NameKey;
			}
			if (level == 0 && unit.Character != null && unit.Own.HasKey("InheritsFrom") && CharacterUnits.Text(unit.Own, "InheritsFrom") == ImpliedParent(copy, 0))
			{
				unit.Own.Remove("InheritsFrom");
			}
			CharacterUnits.Index(unit.File);
			copy.files.levelUnits = copy.files.levelUnits.Select(u => u.File.Units.First(n => n.Id == u.Id)).ToList();
			CharacterChain chain = new CharacterChain(copy.files.unitFiles, source, copy.files.levelUnits[0].File);
			ReadUnits(copy, chain, source);
			copy.files.poolPicks = level == 0 && copy.Kind == CharacterKind.Hero ? CharacterPoolPicks.Read(copy, copy.files.levelUnits[0].Own) : draft.files.poolPicks;
			string firstId = copy.files.levelUnits[0].Id;
			if (chain.FieldText(firstId, "Model") != draft.Body.Model || chain.FieldText(firstId, "MetaExo") != draft.Body.MetaExo)
			{
				draft.Body = ReadBody(copy, chain);
			}
			for (int i = 0; i < draft.levels.Count; i++)
			{
				CharacterLevel into = draft.levels[i];
				CharacterLevel from = copy.levels[i];
				into.values.Clear();
				foreach (KeyValuePair<string, double> value in from.values)
				{
					into.values[value.Key] = value.Value;
				}
				into.fields = from.fields.Clone();
			}
			draft.Base = copy.Base;
			draft.NameKey = copy.NameKey;
			draft.BasicAttack = copy.BasicAttack;
			draft.Traits = copy.Traits.ToList();
			draft.moveSkills = copy.moveSkills.ToList();
			draft.Moves = copy.Moves;
			draft.files.poolPicks = copy.files.poolPicks;
			for (int i = 0; i < draft.Picks.Count; i++)
			{
				draft.Picks[i] = copy.Picks[i].ToList();
				draft.PickSlots[i] = Math.Max(draft.PickSlots[i], copy.PickSlots[i]);
			}
			draft.PortraitLook.Background = copy.PortraitLook.Background;
			draft.Sounds.Clear();
			foreach (KeyValuePair<string, string> sound in copy.Sounds)
			{
				draft.Sounds[sound.Key] = sound.Value;
			}
			return null;
		}

		/// <summary>The mod's abilities' behaviour flags by id (an ability inheriting another its parent's), read from its ability files.</summary>
		public static Dictionary<string, string> ModAbilities(string modRoot)
		{
			return Behaviors(ModAbilityFiles(modRoot));
		}

		/// <summary>The behaviour flags by id of abilities read from a mod's files (ModAbilityFiles).</summary>
		public static Dictionary<string, string> Behaviors(Dictionary<string, JSONNode> abilities)
		{
			return abilities.ToDictionary(a => a.Key, a => BehaviorOf(a.Key, abilities, 0), StringComparer.Ordinal);
		}

		/// <summary>The mod's abilities as its ability files write them, by id (the first file in name order keeps an id).</summary>
		public static Dictionary<string, JSONNode> ModAbilityFiles(string modRoot)
		{
			Dictionary<string, JSONNode> abilities = new Dictionary<string, JSONNode>(StringComparer.Ordinal);
			foreach (string folder in ContentPackages.ModFoldersOnDisk(AbilitiesSystemFolder, modRoot).Where(Directory.Exists))
			{
				foreach (string path in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).Where(p => !p.EndsWith(ContentFileSystem.PatchSuffix + ".json", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p, StringComparer.Ordinal))
				{
					JSONNode root = CharacterJson.Read(SafeRead(path));
					if (CharacterJson.Missing(root) || !root.IsObject)
					{
						continue;
					}
					foreach (KeyValuePair<string, JSONNode> ability in root.Linq.Where(a => a.Value != null && a.Value.IsObject))
					{
						if (!abilities.ContainsKey(ability.Key))
						{
							abilities[ability.Key] = ability.Value;
						}
					}
				}
			}
			return abilities;
		}

		/// <summary>An ability's behaviour flags from the mod's abilities, else the game's (null when neither has it).</summary>
		public static Func<string, string> BehaviorLookup(string modRoot, ICharacterSource source)
		{
			Dictionary<string, string> mod = ModAbilities(modRoot);
			return id => id == null ? null : mod.TryGetValue(id, out string behavior) ? behavior : source?.AbilityBehavior(id);
		}

		/// <summary>The ids in use that a new character's id must not take: a unit of the mod, of another mod of its folder (OtherMods: both loaded, the later one's would win) or of the game (or that id's later levels'), a unit file of that name in the mod or another, a game hero's unique id.</summary>
		public static Func<string, bool> Taken(string modRoot, ICharacterSource source, IEnumerable<CharacterUnitFile> modFiles = null)
		{
			List<CharacterUnitFile> files = (modFiles ?? CharacterUnits.InMod(modRoot)).ToList();
			HashSet<string> units = new HashSet<string>(files.SelectMany(f => f.Units.Select(u => u.Id).Concat(f.Units.Where(u => u.Character != null).Select(u => u.Character))), StringComparer.OrdinalIgnoreCase);
			HashSet<string> names = new HashSet<string>(files.Select(f => Path.GetFileNameWithoutExtension(f.Path)), StringComparer.OrdinalIgnoreCase);
			HashSet<string> others = OtherMods.CharacterIds(modRoot);
			return id => CharacterIds.LevelIds(id, CharacterIds.MaxLevels).Any(level => units.Contains(level) || others.Contains(level) || source?.Unit(level) != null) || names.Contains(id) || others.Contains(id) || (source != null && source.HasUniqueId(id));
		}

		/// <summary>The animations a flipbook folder in the mod has (its subfolders holding a first frame, 0.png), or null when the folder isn't there.</summary>
		public static List<string> FlipbookAnimations(string modRoot, string folder)
		{
			if (string.IsNullOrEmpty(folder))
			{
				return null;
			}
			string full = Path.Combine(modRoot, folder.Replace('/', Path.DirectorySeparatorChar));
			if (!Directory.Exists(full))
			{
				return null;
			}
			return Directory.GetDirectories(full).Where(d => Directory.GetFiles(d).Any(f => FirstFrame.IsMatch(Path.GetFileName(f)))).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		/// <summary>A mod folder's path for a full path inside it ('/' between folders), or null when it isn't inside.</summary>
		public static string Relative(string modRoot, string path)
		{
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : null;
		}

		private static CharacterDraft Pending(string modRoot, string id, string baseUnit, CharacterDraftFiles files, ICharacterSource source)
		{
			CharacterDraft draft = new CharacterDraft { Id = id, ModRoot = modRoot, files = files, Base = baseUnit, UniqueId = id, NameKey = CharacterIds.NameKey(id) };
			files.pending = CharacterUnits.New(Path.Combine(modRoot, CharacterUnits.Folder, id + ".json"));
			files.unitFiles.Add(files.pending);
			BuildPending(draft);
			CharacterChain chain = new CharacterChain(files.unitFiles, source, files.pending);
			files.levelUnits = files.pending.Units.ToList();
			Read(draft, chain, source);
			draft.Saved = false;
			return draft;
		}

		/// <summary>The new draft's file tree made again from its levels' own fields under its current ids (it may have been renamed, or levels added or taken off), its first level stating its unique id and name key.</summary>
		private static void BuildPending(CharacterDraft draft)
		{
			CharacterDraftFiles files = draft.files;
			while (files.pendingLevels.Count < draft.levels.Count)
			{
				files.pendingLevels.Add(new JSONObject());
			}
			if (draft.levels.Count == 0)
			{
				for (int i = 0; i < files.pendingLevels.Count; i++)
				{
					draft.levels.Add(new CharacterLevel(CharacterIds.LevelIds(draft.Id, files.pendingLevels.Count)[i]));
				}
			}
			files.pending.Path = Path.Combine(draft.ModRoot, CharacterUnits.Folder, draft.Id + ".json");
			JSONObject root = new JSONObject();
			JSONObject character = new JSONObject();
			if (!string.IsNullOrEmpty(draft.Base))
			{
				character["base"] = draft.Base;
			}
			JSONObject levels = new JSONObject();
			for (int i = 0; i < draft.levels.Count; i++)
			{
				JSONNode own = files.pendingLevels[i];
				if (i == 0)
				{
					JSONObject first = new JSONObject();
					first["UniqueId"] = draft.UniqueId;
					first["Name"] = draft.NameKey;
					foreach (KeyValuePair<string, JSONNode> field in own.Linq.Where(f => f.Key != "UniqueId" && f.Key != "Name"))
					{
						first[field.Key] = field.Value;
					}
					own = first;
					files.pendingLevels[0] = own;
				}
				levels[draft.levels[i].UnitId] = own;
			}
			character["levels"] = levels;
			root["characters"] = new JSONObject();
			root["characters"][draft.Id] = character;
			files.pending.Root = root;
			files.pending.Changed = true;
			CharacterUnits.Index(files.pending);
			files.levelUnits = files.pending.Units.ToList();
		}

		/// <summary>A saved draft's files given the levels it now has: a level added after its last (in the last one's file: a "characters" entry's next level, or a "units" entry inheriting the last and named its next), a level taken off (its entry gone, a file left with no unit deleted on saving).</summary>
		private static void Restructure(CharacterDraft draft)
		{
			CharacterDraftFiles files = draft.files;
			while (files.levelUnits.Count > draft.levels.Count)
			{
				CharacterUnit last = files.levelUnits[files.levelUnits.Count - 1];
				JSONNode holder = last.Character != null ? last.File.Root["characters"][last.Character]["levels"] : last.File.Root["units"];
				holder.Remove(last.Id);
				last.File.Changed = true;
				files.levelUnits.RemoveAt(files.levelUnits.Count - 1);
				CharacterUnit before = files.levelUnits.LastOrDefault();
				if (before != null && before.Own.HasKey("nextLevelArchetype") && before.Own["nextLevelArchetype"].Value == last.Id)
				{
					before.Own.Remove("nextLevelArchetype");
					before.File.Changed = true;
				}
				CharacterUnits.Index(last.File);
			}
			while (files.levelUnits.Count < draft.levels.Count)
			{
				CharacterUnit last = files.levelUnits[files.levelUnits.Count - 1];
				string id = draft.levels[files.levelUnits.Count].UnitId;
				JSONObject own = new JSONObject();
				if (last.Character != null)
				{
					last.File.Root["characters"][last.Character]["levels"][id] = own;
				}
				else
				{
					own["InheritsFrom"] = last.Id;
					own["stats"] = new JSONObject();
					own["stats"][CharacterStats.Level] = files.levelUnits.Count + 1;
					last.Own["nextLevelArchetype"] = id;
					last.File.Root["units"][id] = own;
				}
				last.File.Changed = true;
				CharacterUnits.Index(last.File);
				files.levelUnits = files.levelUnits.Select(u => u.File.Units.First(n => n.Id == u.Id)).ToList();
				files.levelUnits.Add(last.File.Units.First(u => u.Id == id));
			}
			files.levelUnits = files.levelUnits.Select(u => u.File.Units.First(n => n.Id == u.Id)).ToList();
		}

		/// <summary>Reads what the draft models from its files (through the chain: inherited values included) and the mod's other files.</summary>
		private static void Read(CharacterDraft draft, CharacterChain chain, ICharacterSource source)
		{
			CharacterDraftFiles files = draft.files;
			CharacterUnit first = files.levelUnits[0];
			ReadUnits(draft, chain, source);
			foreach (CharacterLevel level in draft.levels)
			{
				foreach (KeyValuePair<string, double> stat in level.values)
				{
					level.loaded[stat.Key] = stat.Value;
				}
				level.loadedFields = level.fields.Clone();
			}
			files.nameKeyOwn = first.Own.HasKey("Name") || GameUnitPatches.ChangesGame(draft) && draft.NameKey != null;
			files.loadedFields.Clear();
			foreach (string field in new[] { "Name", "Model", "MetaExo", "defaultSkill", "PortraitBackgroundColor" })
			{
				files.loadedFields[field] = chain.FieldText(first.Id, field);
			}
			for (int i = 0; i < draft.Picks.Count; i++)
			{
				draft.PickSlots[i] = Math.Max(CharacterDraft.DefaultPickSlots[i], draft.Picks[i].Count);
			}
			ReadNotes(draft);
			draft.Body = ReadBody(draft, chain);
			BodyLooks.Read(draft);
			ReadRoster(draft, source);
			JSONNode progression = chain.Field(first.Id, "skillProgression");
			bool hero = files.roster != null || chain.Ancestry(first.Id).Any(u => u.Id == "Hero") || !CharacterJson.Missing(progression);
			if (draft.Saved || files.pending == null)
			{
				draft.Kind = hero ? CharacterKind.Hero : CharacterKind.Enemy;
			}
			files.poolPicks = draft.Kind == CharacterKind.Hero ? CharacterPoolPicks.Read(draft, first.Own) : null;
			ReadTexts(draft, source);
			ReadPortraits(draft);
		}

		/// <summary>Reads what the draft models of its units from its files' trees (through the chain: inherited values included): each level's stats and Fields, its base, unique id, name key, basic attack, skills (move skills and traits, the AI's way), level picks, portrait colour and sounds; nothing of the mod's other files.</summary>
		private static void ReadUnits(CharacterDraft draft, CharacterChain chain, ICharacterSource source)
		{
			CharacterDraftFiles files = draft.files;
			CharacterUnit first = files.levelUnits[0];
			draft.levels.Clear();
			for (int i = 0; i < files.levelUnits.Count; i++)
			{
				CharacterUnit level = files.levelUnits[i];
				CharacterLevel read = new CharacterLevel(level.Id);
				foreach (KeyValuePair<string, double> stat in chain.Stats(level.Id))
				{
					read.values[stat.Key] = stat.Value;
				}
				if (level.Level.HasValue)
				{
					read.values[CharacterStats.Level] = level.Level.Value;
				}
				read.fields = CharacterFields.FieldsOf(level.Own, i);
				draft.levels.Add(read);
			}
			draft.Base = first.Parent;
			draft.UniqueId = chain.FieldText(first.Id, "UniqueId") ?? first.Id;
			draft.NameKey = chain.FieldText(first.Id, "Name");
			draft.BasicAttack = chain.FieldText(first.Id, "defaultSkill");
			List<string> skills = chain.Names(first.Id, "skills") ?? new List<string>();
			draft.moveSkills = skills.Where(CharacterMoves.IsMove).ToList();
			draft.Traits = skills.Where(s => !CharacterMoves.IsMove(s)).ToList();
			Func<string, string> behaviorOf = BehaviorLookup(draft.ModRoot, source);
			draft.Moves = CharacterMoves.Of(skills, CharacterMoves.Ranged(draft.BasicAttack, behaviorOf));
			JSONNode progression = chain.Field(first.Id, "skillProgression");
			for (int i = 0; i < draft.Picks.Count; i++)
			{
				string place = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
				draft.Picks[i] = CharacterJson.Missing(progression) || !progression.IsObject ? new List<string>() : CharacterChain.Names(progression[place]) ?? new List<string>();
				draft.PickSlots[i] = Math.Max(draft.PickSlots[i], draft.Picks[i].Count);
			}
			draft.PortraitLook.Background = chain.FieldText(first.Id, "PortraitBackgroundColor");
			Sounds.CharacterSounds.Read(draft, chain, first.Id);
		}

		private static CharacterBody ReadBody(CharacterDraft draft, CharacterChain chain)
		{
			string first = draft.files.levelUnits[0].Id;
			string model = chain.FieldText(first, "Model");
			string metaExo = chain.FieldText(first, "MetaExo");
			CharacterBody body = new CharacterBody { Model = model, MetaExo = metaExo, Kind = model == null && metaExo == null ? BodyKind.None : BodyKind.Game };
			string folder = metaExo == null ? null : BodyFolder(draft.ModRoot, metaExo);
			JSONNode notes = draft.files.notes;
			bool repaint = folder != null && File.Exists(Path.Combine(draft.ModRoot, folder.Replace('/', Path.DirectorySeparatorChar), ModRepaints.File));
			if (!CharacterJson.Missing(notes) && notes.HasKey("body") && notes["body"].Value == "repaint" || repaint)
			{
				body.Kind = BodyKind.Repaint;
				body.Sources = CharacterJson.Missing(notes) ? new List<string>() : CharacterChain.Names(notes["sources"]) ?? new List<string>();
				body.Folder = folder ?? (metaExo == null ? null : UnitsAssets + "/" + metaExo);
				body.Repaints = body.Folder == null ? null : ModRepaints.RigOf(Path.Combine(draft.ModRoot, body.Folder.Replace('/', Path.DirectorySeparatorChar), ModRepaints.File));
			}
			else if (!CharacterJson.Missing(notes) && notes.HasKey("body") && notes["body"].Value == "krita")
			{
				body.Kind = BodyKind.Krita;
				body.Sources = CharacterChain.Names(notes["sources"]) ?? new List<string>();
				body.Folder = folder ?? (metaExo == null ? null : UnitsAssets + "/" + metaExo);
			}
			else if (!CharacterJson.Missing(notes) && notes.HasKey("body") && notes["body"].Value == FramesNote && (folder == null || !File.Exists(Path.Combine(draft.ModRoot, folder.Replace('/', Path.DirectorySeparatorChar), "rig.json"))))
			{
				body.Kind = BodyKind.Flipbook;
				body.Sources = CharacterChain.Names(notes["sources"]) ?? new List<string>();
				body.Folder = folder ?? (metaExo == null ? null : UnitsAssets + "/" + metaExo);
			}
			else if (folder != null)
			{
				string full = Path.Combine(draft.ModRoot, folder.Replace('/', Path.DirectorySeparatorChar));
				body.Kind = File.Exists(Path.Combine(full, "rig.json")) ? BodyKind.Rig : BodyKind.Flipbook;
				body.Folder = folder;
			}
			if (body.Folder != null && body.Kind != BodyKind.Rig && body.Kind != BodyKind.Repaint)
			{
				body.Animations = FlipbookAnimations(draft.ModRoot, body.Folder);
			}
			return body;
		}

		/// <summary>The mod's folder (relative) of a flipbook or rig of this name: under assets/units/ or rig/, at the root or in a package; null when there's none.</summary>
		private static string BodyFolder(string modRoot, string name)
		{
			IEnumerable<string> roots = ModFolders.In(modRoot, ModFolders.Assets).Select(a => Path.Combine(a, "units")).Concat(ModFolders.In(modRoot, "rig"));
			foreach (string root in roots.Where(Directory.Exists))
			{
				string found = Directory.GetDirectories(root).FirstOrDefault(d => string.Equals(Path.GetFileName(d), name, StringComparison.OrdinalIgnoreCase));
				if (found != null)
				{
					return Relative(modRoot, found);
				}
			}
			return null;
		}

		private static void ReadRoster(CharacterDraft draft, ICharacterSource source)
		{
			CharacterDraftFiles files = draft.files;
			files.rosterPath = null;
			files.roster = null;
			files.rosterGame = null;
			foreach (string folder in ContentPackages.ModFoldersOnDisk(RosterSystemFolder, draft.ModRoot).Where(Directory.Exists))
			{
				foreach (string path in Directory.GetFiles(folder, "*.json").Where(p => !p.EndsWith(ContentFileSystem.PatchSuffix + ".json", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p, StringComparer.Ordinal))
				{
					JSONNode entry = CharacterJson.Read(SafeRead(path));
					if (!CharacterJson.Missing(entry) && entry.IsObject && entry["id"].Value == draft.UniqueId)
					{
						files.rosterPath = Path.GetFullPath(path);
						files.roster = entry;
						break;
					}
				}
				if (files.roster != null)
				{
					break;
				}
			}
			if (files.roster == null && GameUnitPatches.ChangesGame(draft))
			{
				GameRoster(draft, source);
			}
			JSONNode roster = files.roster;
			CharacterRoster read = draft.Roster;
			read.OnRoster = roster != null;
			read.Legend = roster != null && roster.HasKey("legend") && roster["legend"].AsBool;
			read.Locked = roster != null && roster.HasKey("locked") && roster["locked"].AsBool;
			read.UnlockAchievement = roster != null && roster.HasKey("unlockAchievement") ? roster["unlockAchievement"].Value : "";
			read.Recruit = null;
			if (roster != null && roster.HasKey("recruit") && roster["recruit"].IsObject)
			{
				JSONNode block = roster["recruit"];
				read.Recruit = new CharacterRecruit
				{
					Gold = block.HasKey("gold") ? block["gold"].AsInt : 0,
					Gems = block.HasKey("gems") ? block["gems"].AsInt : 0,
					Weight = block.HasKey("weight") ? block["weight"].AsDouble : 1,
					RequiresTag = block.HasKey("requiresTag") ? block["requiresTag"].Value : "",
					UnlockAchievement = block.HasKey("unlockAchievement") ? block["unlockAchievement"].Value : "",
					Quests = CharacterChain.Names(block["quests"]) ?? new List<string>()
				};
			}
		}

		/// <summary>For one of the game's heroes the mod changes: its roster entry as the game ships it, with the mod's patch of it (roster/&lt;unique id&gt;.patch.json) merged in, saved as that patch.</summary>
		private static void GameRoster(CharacterDraft draft, ICharacterSource source)
		{
			CharacterDraftFiles files = draft.files;
			JSONNode shipped = source?.Roster(draft.UniqueId);
			if (CharacterJson.Missing(shipped) || !shipped.IsObject)
			{
				return;
			}
			files.rosterGame = shipped.Clone();
			files.rosterPath = Path.GetFullPath(Path.Combine(draft.ModRoot, RosterFolder, draft.UniqueId + GameUnitPatches.Suffix));
			files.roster = shipped.Clone();
			JSONNode patch = File.Exists(files.rosterPath) ? CharacterJson.Read(SafeRead(files.rosterPath)) : null;
			if (!CharacterJson.Missing(patch) && patch.IsObject)
			{
				try
				{
					files.roster = GamePatch.Apply(shipped, patch);
				}
				catch (FormatException)
				{
					files.roster = shipped.Clone();
				}
			}
		}

		private static void ReadTexts(CharacterDraft draft, ICharacterSource source)
		{
			CharacterDraftFiles files = draft.files;
			files.tables = Tables(draft.ModRoot);
			files.gameTexts.Clear();
			Fill(draft.Name, files.tables, draft.NameKey == null ? null : CharacterIds.NameText(draft.NameKey));
			Fill(draft.Lore, files.tables, draft.NameKey == null ? null : CharacterIds.LoreText(draft.NameKey));
			draft.MoreNames.Clear();
			foreach (int number in draft.NameKey == null ? new List<int>() : MoreNameNumbers(files.tables, draft.NameKey))
			{
				CharacterText name = new CharacterText();
				Fill(name, files.tables, CharacterIds.NameText(draft.NameKey, number));
				draft.MoreNames.Add(name);
			}
			foreach (KeyValuePair<RecruitLine, CharacterText> line in draft.RecruitLines)
			{
				Fill(line.Value, files.tables, CharacterIds.RecruitText(draft.UniqueId, line.Key));
			}
			if (!GameUnitPatches.ChangesGame(draft) || source == null || draft.NameKey == null)
			{
				return;
			}
			List<(CharacterText text, string key)> game = new List<(CharacterText, string)> { (draft.Name, CharacterIds.NameText(draft.NameKey)), (draft.Lore, CharacterIds.LoreText(draft.NameKey)) };
			game.AddRange(draft.RecruitLines.Select(l => (l.Value, CharacterIds.RecruitText(draft.UniqueId, l.Key))));
			foreach ((CharacterText text, string key) in game)
			{
				string words = source.Text(key, CharacterText.English);
				if (words == null)
				{
					continue;
				}
				files.gameTexts[key] = words;
				if (text[CharacterText.English] == null)
				{
					text[CharacterText.English] = words;
				}
			}
		}

		/// <summary>The numbers of a name key's names besides its first that the mod's tables hold (UNIT_&lt;key&gt;_NAME_0002 and on, in any language), in order.</summary>
		private static List<int> MoreNameNumbers(List<CharacterStringsTable> tables, string nameKey)
		{
			string start = "UNIT_" + nameKey + "_NAME_";
			SortedSet<int> numbers = new SortedSet<int>();
			foreach (CharacterStringsTable table in tables)
			{
				foreach (string key in table.root.Keys)
				{
					if (key.Length == start.Length + 4 && key.StartsWith(start, StringComparison.Ordinal) && int.TryParse(key.Substring(start.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number) && number >= 2)
					{
						numbers.Add(number);
					}
				}
			}
			return numbers.ToList();
		}

		private static void Fill(CharacterText text, List<CharacterStringsTable> tables, string key)
		{
			text.texts.Clear();
			if (key == null)
			{
				return;
			}
			foreach (CharacterStringsTable table in tables)
			{
				if (!text.texts.ContainsKey(table.language) && table.root.HasKey(key) && table.root[key].IsString)
				{
					text.texts[table.language] = table.root[key].Value;
				}
			}
		}

		/// <summary>The mod's text tables: each strings/&lt;language&gt;.json (at its root, then its packages'), in that order.</summary>
		private static List<CharacterStringsTable> Tables(string modRoot)
		{
			List<CharacterStringsTable> tables = new List<CharacterStringsTable>();
			foreach (string folder in ModFolders.In(modRoot, ModFolders.Strings))
			{
				foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
				{
					JSONNode root = CharacterJson.Read(SafeRead(path));
					if (!CharacterJson.Missing(root) && root.IsObject)
					{
						tables.Add(new CharacterStringsTable { path = Path.GetFullPath(path), language = Language(Path.GetFileNameWithoutExtension(path)), root = root });
					}
				}
			}
			return tables;
		}

		/// <summary>Reads the slots' pictures: each slot's picture in the mod (its file, as the game finds it by name); a slot the program drew from the body has no picture of the hero's (it is drawn again when saved), a slot whose picture the program framed from another file has that file as its picture, any other picture found is the slot's own, used as it is.</summary>
		private static void ReadPortraits(CharacterDraft draft)
		{
			CharacterDraftFiles files = draft.files;
			files.portraits.Clear();
			draft.Portraits.Clear();
			List<string> folders = ModFolders.In(draft.ModRoot, ModFolders.Assets).Select(a => Path.Combine(a, "images")).Concat(ModFolders.In(draft.ModRoot, "art")).Where(Directory.Exists).ToList();
			List<string> pictures = folders.SelectMany(f => Directory.GetFiles(f, "*", SearchOption.AllDirectories)).Where(p => PictureExtensions.Contains(Path.GetExtension(p).ToLowerInvariant())).OrderBy(p => p, StringComparer.Ordinal).ToList();
			foreach (PortraitSlot slot in Enum.GetValues(typeof(PortraitSlot)))
			{
				string name = CharacterIds.PortraitPicture(slot, draft.UniqueId);
				string found = pictures.FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase));
				if (found != null)
				{
					files.portraits[slot] = Relative(draft.ModRoot, found);
				}
				if (files.pictureSources.TryGetValue(slot, out string source))
				{
					draft.Portraits[slot] = source;
					files.drawn.Remove(slot);
				}
				else if (found != null && !files.drawn.Contains(slot))
				{
					draft.Portraits[slot] = files.portraits[slot];
				}
				else if (found == null)
				{
					files.drawn.Remove(slot);
				}
			}
		}

		/// <summary>Reads the portraits' part of the program's notes: the pose drawn and its frame, each place's framing, the pictures framed from other files and the slots drawn from the body.</summary>
		private static void ReadPortraitNotes(CharacterDraft draft, JSONNode portraits)
		{
			if (CharacterJson.Missing(portraits) || !portraits.IsObject)
			{
				return;
			}
			CharacterPortraitLook look = draft.PortraitLook;
			look.Pose = portraits.HasKey("pose") && portraits["pose"].Value.Length > 0 ? portraits["pose"].Value : null;
			look.Frame = portraits.HasKey("frame") ? Math.Max(0, portraits["frame"].AsInt) : 0;
			if (portraits.HasKey("places") && portraits["places"].IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> place in portraits["places"].Linq)
				{
					PortraitPlace? known = CharacterPortraits.FromCode(place.Key);
					if (known == null || !place.Value.IsObject)
					{
						continue;
					}
					PortraitFraming framing = look.Of(known.Value);
					framing.X = CharacterChain.Number(place.Value["x"]) ?? 0;
					framing.Y = CharacterChain.Number(place.Value["y"]) ?? 0;
					framing.Zoom = CharacterChain.Number(place.Value["zoom"]) ?? 1;
				}
			}
			if (portraits.HasKey("pictures") && portraits["pictures"].IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> picture in portraits["pictures"].Linq)
				{
					PortraitPlace? place = CharacterPortraits.FromCode(picture.Key);
					PortraitSlot? slot = place == null ? null : CharacterPortraits.Slot(place.Value);
					if (slot.HasValue && picture.Value.IsString && picture.Value.Value.Length > 0)
					{
						draft.files.pictureSources[slot.Value] = picture.Value.Value;
					}
				}
			}
			foreach (string code in CharacterChain.Names(portraits["drawn"]) ?? new List<string>())
			{
				PortraitPlace? place = CharacterPortraits.FromCode(code);
				PortraitSlot? slot = place == null ? null : CharacterPortraits.Slot(place.Value);
				if (slot.HasValue)
				{
					draft.files.drawn.Add(slot.Value);
				}
			}
		}

		private static void ReadNotes(CharacterDraft draft)
		{
			CharacterDraftFiles files = draft.files;
			files.notesPath = Path.Combine(draft.ModRoot, NotesFolder.Replace('/', Path.DirectorySeparatorChar), draft.Id + ".json");
			files.notes = File.Exists(files.notesPath) ? CharacterJson.Read(SafeRead(files.notesPath)) : null;
			JSONNode notes = files.notes;
			draft.PortraitsFromPose = true;
			draft.PortraitLook.Pose = null;
			draft.PortraitLook.Frame = 0;
			draft.PortraitLook.Framing.Clear();
			files.drawn.Clear();
			files.pictureSources.Clear();
			if (CharacterJson.Missing(notes) || !notes.IsObject)
			{
				files.notes = null;
				return;
			}
			if (notes.HasKey("portraitsFromPose"))
			{
				draft.PortraitsFromPose = notes["portraitsFromPose"].AsBool;
			}
			ReadPortraitNotes(draft, notes["portraits"]);
			if (notes.HasKey("startedFrom"))
			{
				draft.StartedFrom = notes["startedFrom"].Value;
			}
			List<string> slots = CharacterChain.Names(notes["pickSlots"]);
			for (int i = 0; slots != null && i < slots.Count && i < draft.PickSlots.Count; i++)
			{
				if (int.TryParse(slots[i], out int count))
				{
					draft.PickSlots[i] = Math.Max(draft.PickSlots[i], count);
				}
			}
		}

		/// <summary>Writes what the draft models into its levels' own fields, where the files would otherwise give another value: the first level's unique id (unless its files give that one already: inherited, or its own id, as the game takes it, for a unit off the roster), name key (made from its id when it has a name and no key of its own), body, basic attack, skills (the same ones in another order left as the file has them) and picks (a saved hero's empty ones only when its files have picks to change); each level's stats, level by level, so a level after a changed one keeps the value the draft shows; a value made the one it inherits takes its own away, and a stat taken off goes from the level's own stats.</summary>
		private static void WriteUnits(CharacterDraft draft, CharacterChain chain, ICharacterSource source)
		{
			CharacterDraftFiles files = draft.files;
			CharacterUnit first = files.levelUnits[0];
			string inheritedUnique = chain.FieldText(first.Id, "UniqueId");
			bool uniqueStated = first.Own.HasKey("UniqueId") ? first.Own["UniqueId"].Value == draft.UniqueId : inheritedUnique == draft.UniqueId || inheritedUnique == null && draft.UniqueId == first.Id && !(draft.Kind == CharacterKind.Hero && draft.Roster.OnRoster);
			if (!uniqueStated)
			{
				Set(first, "UniqueId", draft.UniqueId);
			}
			if (!string.IsNullOrEmpty(draft.Base) && first.Parent != draft.Base)
			{
				if (first.Character != null && !first.Own.HasKey("InheritsFrom"))
				{
					first.File.Root["characters"][first.Character]["base"] = draft.Base;
					first.File.Changed = true;
				}
				else
				{
					Set(first, "InheritsFrom", draft.Base);
				}
				first.Parent = draft.Base;
			}
			if (draft.Kind == CharacterKind.Enemy && first.Own.HasKey("skillProgression"))
			{
				first.Own.Remove("skillProgression");
				first.File.Changed = true;
			}
			bool named = draft.Name.Languages.Any();
			if (named && (draft.NameKey == null || !files.nameKeyOwn))
			{
				draft.NameKey = CharacterIds.NameKey(draft.Id);
			}
			SetText(files, chain, first, "Name", draft.NameKey);
			SetText(files, chain, first, "Model", BodyLooks.Model(draft));
			SetText(files, chain, first, "MetaExo", draft.Body.MetaExo);
			SetText(files, chain, first, "defaultSkill", draft.BasicAttack);
			SetText(files, chain, first, "PortraitBackgroundColor", string.IsNullOrEmpty(draft.PortraitLook.Background) ? null : draft.PortraitLook.Background);
			List<string> skills = draft.Skills(BehaviorLookup(draft.ModRoot, source));
			List<string> hadSkills = chain.Names(first.Id, "skills") ?? new List<string>();
			bool poolKept = files.poolPicks != null && files.poolPicks.Kept(draft);
			if (poolKept)
			{
				skills = files.poolPicks.Written(skills, hadSkills);
			}
			if (!hadSkills.OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(skills.OrderBy(n => n, StringComparer.Ordinal)))
			{
				Set(first, "skills", Array(skills));
			}
			JSONNode progression = chain.Field(first.Id, "skillProgression");
			bool hasPicks = draft.Picks.Any(p => p.Count > 0);
			bool samePicks = !CharacterJson.Missing(progression) && progression.IsObject && Enumerable.Range(0, draft.Picks.Count).All(i => (CharacterChain.Names(progression[(i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)]) ?? new List<string>()).SequenceEqual(draft.Picks[i]));
			if (!poolKept && !samePicks && (hasPicks || draft.Kind == CharacterKind.Hero && (!draft.Saved || !CharacterJson.Missing(progression))))
			{
				JSONObject picks = new JSONObject();
				for (int i = 0; i < draft.Picks.Count; i++)
				{
					picks[(i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)] = Array(draft.Picks[i].Where(p => !string.IsNullOrEmpty(p)));
				}
				Set(first, "skillProgression", picks);
			}
			Sounds.CharacterSounds.Write(draft, chain, first);
			for (int i = 0; i < draft.levels.Count; i++)
			{
				CharacterUnit unit = files.levelUnits[i];
				JSONNode own = unit.Own["stats"];
				bool ownStats = !CharacterJson.Missing(own) && own.IsObject;
				foreach (KeyValuePair<string, double> stat in draft.levels[i].values)
				{
					if (stat.Key == CharacterStats.Level)
					{
						continue;
					}
					double? now = chain.Stat(unit.Id, stat.Key);
					bool touched = !draft.levels[i].loaded.TryGetValue(stat.Key, out double loaded) || Math.Abs(loaded - stat.Value) > 1e-9;
					if (now.HasValue ? Math.Abs(now.Value - stat.Value) < 1e-9 : !touched)
					{
						continue;
					}
					double? inherited = chain.Stat(unit.Parent, stat.Key);
					if (ownStats && own.HasKey(stat.Key) && inherited.HasValue && Math.Abs(inherited.Value - stat.Value) < 1e-9)
					{
						own.Remove(stat.Key);
						unit.File.Changed = true;
						continue;
					}
					if (!ownStats)
					{
						own = new JSONObject();
						unit.Own["stats"] = own;
						ownStats = true;
					}
					own[stat.Key] = stat.Value;
					unit.File.Changed = true;
				}
				foreach (string gone in draft.levels[i].loaded.Keys.Where(k => k != CharacterStats.Level && !draft.levels[i].values.ContainsKey(k)).ToList())
				{
					if (ownStats && own.HasKey(gone))
					{
						own.Remove(gone);
						unit.File.Changed = true;
					}
				}
			}
		}

		private static void SetText(CharacterDraftFiles files, CharacterChain chain, CharacterUnit unit, string key, string value)
		{
			string now = chain.FieldText(unit.Id, key);
			if (now == value || (now == null && files.loadedFields.TryGetValue(key, out string loaded) && loaded == value))
			{
				return;
			}
			if (value != null && unit.Own.HasKey(key) && chain.FieldText(unit.Parent, key) == value)
			{
				unit.Own.Remove(key);
				unit.File.Changed = true;
				return;
			}
			if (value == null)
			{
				if (unit.Own.HasKey(key))
				{
					unit.Own.Remove(key);
					unit.File.Changed = true;
				}
				return;
			}
			Set(unit, key, value);
		}

		private static void Set(CharacterUnit unit, string key, JSONNode value)
		{
			unit.Own[key] = value;
			unit.File.Changed = true;
		}

		private static JSONArray Array(IEnumerable<string> names)
		{
			JSONArray array = new JSONArray();
			foreach (string name in names)
			{
				array.Add(name);
			}
			return array;
		}

		private static void WriteRoster(CharacterDraft draft, CharacterFilesOut output)
		{
			CharacterDraftFiles files = draft.files;
			CharacterRoster roster = draft.Roster;
			bool wanted = draft.Kind == CharacterKind.Hero && roster.OnRoster;
			if (!wanted)
			{
				if (files.rosterPath != null && File.Exists(files.rosterPath))
				{
					output.Delete(files.rosterPath);
				}
				return;
			}
			JSONNode entry = files.roster == null ? new JSONObject() : files.roster.Clone();
			bool made = files.roster == null;
			if (!entry.HasKey("id") || entry["id"].Value != draft.UniqueId)
			{
				entry["id"] = draft.UniqueId;
			}
			if (roster.Legend != (entry.HasKey("legend") && entry["legend"].AsBool))
			{
				if (roster.Legend)
				{
					entry["legend"] = true;
				}
				else
				{
					entry.Remove("legend");
				}
			}
			if (made || roster.Locked != (entry.HasKey("locked") && entry["locked"].AsBool))
			{
				entry["locked"] = roster.Locked;
			}
			string unlock = roster.UnlockAchievement ?? "";
			if (unlock != (entry.HasKey("unlockAchievement") ? entry["unlockAchievement"].Value : ""))
			{
				if (unlock.Length > 0)
				{
					entry["unlockAchievement"] = unlock;
				}
				else
				{
					entry.Remove("unlockAchievement");
				}
			}
			WriteRecruit(draft, entry);
			if (!made && CharacterJson.Same(entry, files.roster))
			{
				return;
			}
			if (files.rosterGame != null)
			{
				WriteRosterPatch(files, entry, output);
				return;
			}
			string path = files.rosterPath ?? Path.Combine(draft.ModRoot, RosterFolder, draft.UniqueId + ".json");
			output.Write(path, CharacterJson.Write(entry));
		}

		/// <summary>Writes a game hero's roster entry as a patch of the game's (its id and what differs; its place among the legends or companions stays the game's, as the roster's lists give it), or takes the patch away when nothing differs.</summary>
		private static void WriteRosterPatch(CharacterDraftFiles files, JSONNode entry, CharacterFilesOut output)
		{
			JSONNode shipped = files.rosterGame.Clone();
			JSONNode now = entry.Clone();
			shipped.Remove("legend");
			now.Remove("legend");
			JSONObject differs = GamePatch.Diff(shipped, now);
			if (differs.Count == 0)
			{
				if (File.Exists(files.rosterPath))
				{
					output.Delete(files.rosterPath);
				}
				return;
			}
			JSONObject patch = new JSONObject();
			patch["id"] = now["id"].Value;
			foreach (KeyValuePair<string, JSONNode> pair in differs.Linq)
			{
				patch[pair.Key] = pair.Value;
			}
			output.Write(files.rosterPath, CharacterJson.Write(patch));
		}

		private static void WriteRecruit(CharacterDraft draft, JSONNode entry)
		{
			CharacterRecruit recruit = draft.Roster.Recruit;
			if (recruit == null)
			{
				entry.Remove("recruit");
				return;
			}
			JSONNode block = entry.HasKey("recruit") && entry["recruit"].IsObject ? entry["recruit"] : new JSONObject();
			string firstLevel = draft.levels[0].UnitId;
			Put(block, "unit", firstLevel != draft.UniqueId ? firstLevel : null);
			PutNumber(block, "gold", recruit.Gold, 0);
			PutNumber(block, "gems", recruit.Gems, 0);
			PutNumber(block, "weight", Math.Max(0, recruit.Weight), 1);
			Put(block, "requiresTag", string.IsNullOrEmpty(recruit.RequiresTag) ? null : recruit.RequiresTag);
			Put(block, "unlockAchievement", string.IsNullOrEmpty(recruit.UnlockAchievement) ? null : recruit.UnlockAchievement);
			List<string> quests = (recruit.Quests ?? new List<string>()).Where(q => !string.IsNullOrWhiteSpace(q)).Select(q => q.Trim()).Distinct().ToList();
			if (!quests.SequenceEqual(CharacterChain.Names(block["quests"]) ?? new List<string>()))
			{
				if (quests.Count > 0)
				{
					block["quests"] = Array(quests);
				}
				else
				{
					block.Remove("quests");
				}
			}
			entry["recruit"] = block;
		}

		private static void Put(JSONNode block, string key, string value)
		{
			if (value == null)
			{
				block.Remove(key);
			}
			else if (!block.HasKey(key) || block[key].Value != value)
			{
				block[key] = value;
			}
		}

		private static void PutNumber(JSONNode block, string key, double value, double unset)
		{
			double now = block.HasKey(key) ? CharacterChain.Number(block[key]) ?? unset : unset;
			if (Math.Abs(now - value) < 1e-9)
			{
				return;
			}
			if (Math.Abs(value - unset) < 1e-9)
			{
				block.Remove(key);
			}
			else
			{
				block[key] = value;
			}
		}

		/// <summary>Writes its name, story and recruit lines into the mod's strings, language by language; a hero's story is always written in English (empty when it has none), so the game never shows its text key on the hero screen.</summary>
		private static void WriteTexts(CharacterDraft draft, CharacterFilesOut output)
		{
			CharacterDraftFiles files = draft.files;
			List<(CharacterText text, string key)> texts = new List<(CharacterText, string)>
			{
				(draft.Name, CharacterIds.NameText(draft.NameKey)),
				(draft.Lore, CharacterIds.LoreText(draft.NameKey))
			};
			for (int i = 0; i < draft.MoreNames.Count; i++)
			{
				texts.Add((draft.MoreNames[i], CharacterIds.NameText(draft.NameKey, i + 2)));
			}
			foreach (int number in MoreNameNumbers(files.tables, draft.NameKey).Where(n => n > draft.MoreNames.Count + 1))
			{
				texts.Add((new CharacterText(), CharacterIds.NameText(draft.NameKey, number)));
			}
			texts.AddRange(draft.RecruitLines.Select(l => (l.Value, CharacterIds.RecruitText(draft.UniqueId, l.Key))));
			bool storyKept = draft.Kind == CharacterKind.Hero && draft.NameKey != null && !GameUnitPatches.ChangesGame(draft);
			foreach ((CharacterText text, string key) in texts)
			{
				bool story = storyKept && ReferenceEquals(text, draft.Lore);
				IEnumerable<string> languages = text.Languages.Concat(files.tables.Where(t => t.root.HasKey(key)).Select(t => t.language)).Concat(story ? new[] { CharacterText.English } : new string[0]).Distinct().ToList();
				foreach (string language in languages)
				{
					string wanted = text[language] ?? (story && language == CharacterText.English ? "" : null);
					if (language == CharacterText.English && wanted != null && files.gameTexts.TryGetValue(key, out string gameWords) && gameWords == wanted)
					{
						wanted = null;
					}
					CharacterStringsTable holding = files.tables.FirstOrDefault(t => t.language == language && t.root.HasKey(key));
					if (holding != null)
					{
						if (wanted == null)
						{
							holding.root.Remove(key);
							holding.changed = true;
						}
						else if (holding.root[key].Value != wanted || !holding.root[key].IsString)
						{
							holding.root[key] = wanted;
							holding.changed = true;
						}
						continue;
					}
					if (wanted == null)
					{
						continue;
					}
					CharacterStringsTable table = files.tables.FirstOrDefault(t => t.language == language && Path.GetDirectoryName(t.path) == Path.Combine(draft.ModRoot, ModFolders.Strings));
					table = table ?? files.tables.FirstOrDefault(t => t.language == language);
					if (table == null)
					{
						table = new CharacterStringsTable { path = Path.Combine(draft.ModRoot, ModFolders.Strings, language + ".json"), language = language, root = new JSONObject() };
						files.tables.Add(table);
					}
					table.root[key] = wanted;
					table.changed = true;
				}
			}
			foreach (CharacterStringsTable table in files.tables.Where(t => t.changed))
			{
				output.Write(table.path, CharacterJson.Write(table.root));
			}
		}

		/// <summary>Writes the slots' pictures (on disk only; what saving would write in memory leaves them): a slot's own picture in the mod is kept as it is; a picture from another file (PNG, Aseprite, Krita) is written as a PNG at the slot's size, framed as the hero section shows it (a PNG already that size, unframed, copied as it is); a hero's slot without one, while drawn from the body and a painter is given, is drawn from its body (a game hero keeps the game's own); a drawn slot stays as drawn when there's no painter to draw it again; any other slot's old picture is taken away.</summary>
		private static void WritePortraits(CharacterDraft draft, ICharacterSource source, CharacterFilesOut output, IPortraitPainter painter)
		{
			CharacterDraftFiles files = draft.files;
			bool drawing = draft.Kind == CharacterKind.Hero && draft.PortraitsFromPose && !(source != null && source.HasUniqueId(draft.UniqueId));
			HashSet<PortraitSlot> drawn = new HashSet<PortraitSlot>();
			foreach (PortraitSlot slot in Enum.GetValues(typeof(PortraitSlot)))
			{
				string had = files.portraits.TryGetValue(slot, out string relative) ? Path.Combine(draft.ModRoot, relative.Replace('/', Path.DirectorySeparatorChar)) : null;
				string to = had != null && string.Equals(Path.GetExtension(had), ".png", StringComparison.OrdinalIgnoreCase) ? had : Path.Combine(draft.ModRoot, ImagesAssets.Replace('/', Path.DirectorySeparatorChar), CharacterIds.PortraitPicture(slot, draft.UniqueId) + ".png");
				PortraitPlace place = CharacterPortraits.PlaceOf(slot);
				if (draft.Portraits.TryGetValue(slot, out string picture))
				{
					string from = CharacterPortraits.Full(draft, picture);
					if (had != null && string.Equals(Path.GetFullPath(from), Path.GetFullPath(had), StringComparison.Ordinal))
					{
						continue;
					}
					if (!output.Disk)
					{
						continue;
					}
					(int width, int height) size = CharacterPortraits.Size(place);
					PortraitFraming framing = draft.PortraitLook.Of(place);
					(int width, int height)? own = string.Equals(Path.GetExtension(from), ".png", StringComparison.OrdinalIgnoreCase) ? ArtPortraits.PngSize(from) : null;
					if (framing.IsDefault && own.HasValue && (size.width <= 0 ? own.Value.height == size.height : own.Value.width == size.width && own.Value.height == size.height))
					{
						Move(output, had, to);
						output.WritePicture(to, File.ReadAllBytes(from));
						continue;
					}
					ArtImage made = CharacterPortraits.FromPicture(from, place, framing, size.width, size.height);
					if (made == null)
					{
						continue;
					}
					Move(output, had, to);
					output.WritePicture(to, ArtPng.Encode(made, System.IO.Compression.CompressionLevel.Optimal));
					continue;
				}
				if (drawing && CharacterPortraits.DrawnFromBody(place) && output.Disk && painter != null && painter.CanDraw)
				{
					(int width, int height) size = CharacterPortraits.Size(place);
					ArtImage made = CharacterPortraits.FromBody(painter, place, draft.PortraitLook, size.width, size.height);
					if (made != null && ArtPortraits.Shows(made))
					{
						Move(output, had, to);
						output.WritePicture(to, ArtPng.Encode(made, System.IO.Compression.CompressionLevel.Optimal));
						drawn.Add(slot);
						continue;
					}
				}
				if (drawing && CharacterPortraits.DrawnFromBody(place) && had != null && files.drawn.Contains(slot))
				{
					drawn.Add(slot);
					continue;
				}
				if (had != null && File.Exists(had))
				{
					output.Delete(had);
				}
			}
			files.drawn = drawn;
		}

		/// <summary>Takes a slot's old picture away when its new one goes elsewhere.</summary>
		private static void Move(CharacterFilesOut output, string had, string to)
		{
			if (had != null && File.Exists(had) && !string.Equals(Path.GetFullPath(had), Path.GetFullPath(to), StringComparison.Ordinal))
			{
				output.Delete(had);
			}
		}

		/// <summary>Writes a flipbook body's own poses for the fight's portraits (PortraitInitiative/, PortraitTurn/: a frame at the flipbook's size and a note marking it the program's) where a hero's placement, or an enemy's (its face raised into the turn order's card as a hero's is, never its feet), differs from what the game would draw on its own, and takes the program's away where it no longer does; a pose folder of the art's own is never touched. On disk only, with a painter.</summary>
		private static void WritePortraitPoses(CharacterDraft draft, ICharacterSource source, CharacterFilesOut output, IPortraitPainter painter)
		{
			if (!output.Disk || painter == null || (draft.Body.Kind != BodyKind.Flipbook && draft.Body.Kind != BodyKind.Krita) || string.IsNullOrEmpty(draft.Body.Folder))
			{
				return;
			}
			string folder = Path.Combine(draft.ModRoot, draft.Body.Folder.Replace('/', Path.DirectorySeparatorChar));
			string stand = Path.Combine(folder, "Stand");
			string first = Directory.Exists(stand) ? Directory.GetFiles(stand, "*.png").Where(f => FirstFrame.IsMatch(Path.GetFileName(f))).FirstOrDefault() : null;
			(int width, int height)? size = first == null ? null : ArtPortraits.PngSize(first);
			if (size == null || File.Exists(Path.Combine(folder, "rig.json")))
			{
				return;
			}
			bool drawing = draft.Kind == CharacterKind.Enemy || draft.PortraitsFromPose && !(source != null && source.HasUniqueId(draft.UniqueId));
			if (drawing && painter.CanDraw && new[] { PortraitPlace.Initiative, PortraitPlace.Turn }.Any(place => CharacterPortraits.NeedsOwnPose(painter, place, draft.PortraitLook)))
			{
				FlipbookRoom.Keep(draft.ModRoot, Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar)), FlipbookRoom.Portraits);
				foreach (string padded in FlipbookRoom.Pad(folder, FlipbookRoom.Portraits, draft.ModRoot))
				{
					if (padded.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
					{
						output.Pictures[padded] = File.ReadAllBytes(padded);
					}
					else
					{
						output.Written[padded] = SafeRead(padded);
					}
				}
				size = ArtPortraits.PngSize(first);
			}
			JSONNode settings = File.Exists(Path.Combine(folder, "flipbook.json")) ? CharacterJson.Read(SafeRead(Path.Combine(folder, "flipbook.json"))) : null;
			bool read = !CharacterJson.Missing(settings) && settings.IsObject;
			double pixelsPerUnit = read && settings.HasKey("pixelsPerUnit") && settings["pixelsPerUnit"].AsDouble > 0 ? settings["pixelsPerUnit"].AsDouble : 100;
			double pivotX = read && settings.HasKey("pivot") && settings["pivot"].Count == 2 ? settings["pivot"][0].AsDouble : 0.5;
			double pivotY = read && settings.HasKey("pivot") && settings["pivot"].Count == 2 ? settings["pivot"][1].AsDouble : 0;
			foreach (PortraitPlace place in new[] { PortraitPlace.Initiative, PortraitPlace.Turn })
			{
				string poseFolder = Path.Combine(folder, CharacterPortraits.PoseFolder(place));
				string note = Path.Combine(poseFolder, CharacterPortraits.PoseNote);
				bool ours = File.Exists(note);
				if (Directory.Exists(poseFolder) && !ours)
				{
					continue;
				}
				if (drawing && painter.CanDraw && CharacterPortraits.NeedsOwnPose(painter, place, draft.PortraitLook))
				{
					ArtImage made = CharacterPortraits.OwnPose(painter, place, draft.PortraitLook, size.Value.width, size.Value.height, pixelsPerUnit, pivotX, pivotY);
					if (made != null)
					{
						(string animation, int frame) = painter.PoseOf(place, draft.PortraitLook);
						output.WritePicture(Path.Combine(poseFolder, "0.png"), ArtPng.Encode(made, System.IO.Compression.CompressionLevel.Optimal));
						JSONObject placed = new JSONObject();
						placed["from"] = animation;
						placed["frame"] = frame;
						JSONArray pivot = new JSONArray();
						pivot.Add(pivotX * size.Value.width);
						pivot.Add(pivotY * size.Value.height);
						placed["pivot"] = pivot;
						string text = CharacterJson.Write(placed);
						if (!File.Exists(note) || SafeRead(note) != text)
						{
							output.Write(note, text);
						}
						continue;
					}
				}
				if (ours)
				{
					foreach (string file in Directory.GetFiles(poseFolder))
					{
						output.Delete(file);
					}
					output.DeleteFolderIfEmpty(poseFolder);
				}
			}
		}

		private static void WriteNotes(CharacterDraft draft, CharacterFilesOut output)
		{
			CharacterDraftFiles files = draft.files;
			JSONNode notes = CharacterJson.Missing(files.notes) ? new JSONObject() : files.notes.Clone();
			if (draft.Body.Kind == BodyKind.Krita || (draft.Body.Kind == BodyKind.Repaint || draft.Body.Kind == BodyKind.Flipbook) && draft.Body.Sources.Count > 0)
			{
				notes["body"] = draft.Body.Kind == BodyKind.Repaint ? "repaint" : draft.Body.Kind == BodyKind.Flipbook ? FramesNote : "krita";
				notes["sources"] = Array(draft.Body.Sources);
			}
			else
			{
				notes.Remove("body");
				notes.Remove("sources");
			}
			if (draft.PortraitsFromPose)
			{
				notes.Remove("portraitsFromPose");
			}
			else
			{
				notes["portraitsFromPose"] = false;
			}
			JSONObject portraits = PortraitNotes(draft);
			if (portraits.Count > 0)
			{
				notes["portraits"] = portraits;
			}
			else
			{
				notes.Remove("portraits");
			}
			if (draft.StartedFrom != null)
			{
				notes["startedFrom"] = draft.StartedFrom;
			}
			else
			{
				notes.Remove("startedFrom");
			}
			bool moreSlots = Enumerable.Range(0, draft.PickSlots.Count).Any(i => draft.PickSlots[i] > Math.Max(CharacterDraft.DefaultPickSlots[i], draft.Picks[i].Count));
			if (moreSlots)
			{
				notes["pickSlots"] = Array(draft.PickSlots.Select(s => s.ToString(System.Globalization.CultureInfo.InvariantCulture)));
			}
			else
			{
				notes.Remove("pickSlots");
			}
			string path = Path.Combine(draft.ModRoot, NotesFolder.Replace('/', Path.DirectorySeparatorChar), draft.Id + ".json");
			if (notes.Count == 0)
			{
				if (File.Exists(path))
				{
					output.Delete(path);
				}
				return;
			}
			if (!CharacterJson.Missing(files.notes) && CharacterJson.Same(notes, files.notes) && File.Exists(path))
			{
				return;
			}
			output.Write(path, CharacterJson.Write(notes));
		}

		/// <summary>The portraits' part of the program's notes: the pose drawn and its frame (when not the game's own), each place moved or zoomed, the pictures framed from other files (relative to the mod when inside it) and the slots drawn from the body.</summary>
		private static JSONObject PortraitNotes(CharacterDraft draft)
		{
			CharacterPortraitLook look = draft.PortraitLook;
			JSONObject portraits = new JSONObject();
			if (!string.IsNullOrEmpty(look.Pose))
			{
				portraits["pose"] = look.Pose;
				if (look.Frame > 0)
				{
					portraits["frame"] = look.Frame;
				}
			}
			JSONObject places = new JSONObject();
			foreach (PortraitPlace place in CharacterPortraits.Places)
			{
				if (look.Framing.TryGetValue(place, out PortraitFraming framing) && !framing.IsDefault)
				{
					JSONObject placed = new JSONObject();
					placed["x"] = Math.Round(framing.X, 4);
					placed["y"] = Math.Round(framing.Y, 4);
					placed["zoom"] = Math.Round(framing.Zoom, 4);
					places[CharacterPortraits.Code(place)] = placed;
				}
			}
			if (places.Count > 0)
			{
				portraits["places"] = places;
			}
			JSONObject pictures = new JSONObject();
			foreach (KeyValuePair<PortraitSlot, string> picture in draft.Portraits.OrderBy(p => p.Key))
			{
				string full = CharacterPortraits.Full(draft, picture.Value);
				string own = draft.files.portraits.TryGetValue(picture.Key, out string kept) ? CharacterPortraits.Full(draft, kept) : null;
				if (own != null && string.Equals(Path.GetFullPath(own), Path.GetFullPath(full), StringComparison.Ordinal))
				{
					continue;
				}
				pictures[CharacterPortraits.Code(CharacterPortraits.PlaceOf(picture.Key))] = Relative(draft.ModRoot, full) ?? full;
			}
			if (pictures.Count > 0)
			{
				portraits["pictures"] = pictures;
			}
			if (draft.files.drawn.Count > 0)
			{
				portraits["drawn"] = Array(draft.files.drawn.OrderBy(s => s).Select(s => CharacterPortraits.Code(CharacterPortraits.PlaceOf(s))));
			}
			return portraits;
		}

		private static string BehaviorOf(string id, Dictionary<string, JSONNode> abilities, int depth)
		{
			JSONNode ability = abilities[id];
			if (ability.HasKey("AbilityBehavior"))
			{
				return ability["AbilityBehavior"].Value;
			}
			string parent = ability.HasKey("InheritsFrom") ? ability["InheritsFrom"].Value : null;
			return parent != null && depth < 50 && abilities.ContainsKey(parent) ? BehaviorOf(parent, abilities, depth + 1) : "";
		}

		private static string SafeRead(string path)
		{
			try
			{
				return File.ReadAllText(path);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}
	}
}
