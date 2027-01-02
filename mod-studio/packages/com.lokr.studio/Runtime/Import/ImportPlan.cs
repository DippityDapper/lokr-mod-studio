using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using KVLib;

namespace Lokr.Studio.Import
{
	/// <summary>What a piece of an older mod is: units (heroes and enemies), abilities, a roster entry, an ability icon, a hero's portrait, a unit's sounds, a reskinned body, text, a language, a sprite effect, a projectile, a part rig, a script, a Lab adventure project (its adventure, map and quests), a Lab atlas project, a Lab encounter project (its battlefield and encounter), a Lab project of a kind Mod Studio doesn't take, or something not taken at all.</summary>
	public enum ImportKind
	{
		Units,
		Abilities,
		Roster,
		Icon,
		Portrait,
		Sounds,
		Reskin,
		Text,
		Language,
		Effect,
		Projectile,
		Rig,
		Script,
		Adventure,
		Atlas,
		Encounter,
		Project,
		NotTaken
	}

	/// <summary>The format a pack is in: an older mod's folder (the DLL mod's, with the BepInEx loader's further folders), the older mods' shared folder (Mods/Resources), the prototype Lab's projects, one Lab project, or loose files picked on their own.</summary>
	public enum ImportFormat
	{
		OldMod,
		Shared,
		LabProjects,
		LabProject,
		Loose
	}

	/// <summary>What an import found: each pack (an older mod's folder, its shared folder, the Lab's projects), with what it holds piece by piece, what each becomes and what can't be taken, with why; and what was picked but holds nothing Mod Studio knows.</summary>
	public sealed class ImportPlan
	{
		/// <summary>The packs found, each going into a mod of its own (or the one chosen).</summary>
		public readonly List<ImportPack> Packs = new List<ImportPack>();

		/// <summary>What was picked but holds nothing the importer knows, with why.</summary>
		public readonly List<ImportItem> Unknown = new List<ImportItem>();

		/// <summary>Every piece, pack by pack, then the unknown.</summary>
		public IEnumerable<ImportItem> Items => Packs.SelectMany(p => p.Items).Concat(Unknown);

		/// <summary>The pieces to import (ticked and takeable).</summary>
		public int TakenCount => Packs.Sum(p => p.Items.Count(i => i.Taken));
	}

	/// <summary>One pack found: its folder, its format, the mod it goes into when none is chosen (an id and name made from its folder's name), its pieces, and what the options decided for it (ImportDecide): the mod it goes into and the ids it renames.</summary>
	public sealed class ImportPack
	{
		/// <summary>Its folder, a full path.</summary>
		public string Folder;

		/// <summary>Its format.</summary>
		public ImportFormat Format;

		/// <summary>The id of the new mod it goes into when none is chosen (its folder's name as an id: "Arcane Archer" is arcane-archer).</summary>
		public string ModId;

		/// <summary>That mod's name (its folder's name).</summary>
		public string ModName;

		/// <summary>Its pieces, in the order found.</summary>
		public readonly List<ImportItem> Items = new List<ImportItem>();

		/// <summary>The KeyValues trees of its units and abilities, which decide how lists are written as JSON (KeyValuesJson.Schema).</summary>
		internal readonly List<KeyValue> Trees = new List<KeyValue>();

		/// <summary>The mod folder it goes into, as decided (an existing mod's, or a new one's to make), or null before ImportDecide.</summary>
		public string Target;

		/// <summary>Whether its mod is to be made (the target folder isn't a mod yet).</summary>
		public bool NewMod;

		/// <summary>The folder an earlier import of it came from, as the import record of the mod it goes into names it (its own folder, or where it was before its author's update was downloaded again elsewhere), or null when it wasn't imported into that mod before.</summary>
		public string Earlier;

		/// <summary>The ids it renames (old to new), as decided: units, unique ids and abilities the game or another mod has, with the rename option, and those another mod has with either.</summary>
		public readonly Dictionary<string, string> Renames = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The game's units it replaces whole (their ids), as decided.</summary>
		public readonly HashSet<string> ReplacesUnits = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>The game's abilities it replaces whole (their ids), as decided.</summary>
		public readonly HashSet<string> ReplacesAbilities = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>How many of its pieces are of a kind (only those that can be taken).</summary>
		public int Count(ImportKind kind)
		{
			return Items.Count(i => i.Kind == kind && i.Problem == null);
		}

		/// <summary>Its heroes' unique ids (units stating one, from its RLHeroes or a Lab character), in the order found.</summary>
		public IEnumerable<string> Heroes => Items.Where(i => i.Kind == ImportKind.Units && i.Problem == null).SelectMany(i => i.Heroes).Distinct();

		/// <summary>How many enemies (units stating no unique id) it has.</summary>
		public int Enemies => Items.Where(i => i.Kind == ImportKind.Units && i.Problem == null).Sum(i => i.Enemies);

		/// <summary>How many abilities it has.</summary>
		public int Abilities => Items.Where(i => i.Kind == ImportKind.Abilities && i.Problem == null).Sum(i => i.AbilityIds.Count);
	}

	/// <summary>One piece found: its kind, what it is (a name), where it is (relative to its pack's folder), what it becomes in the mod and why it can't be taken (null when it can), in the language in use; ticked to be imported.</summary>
	public sealed class ImportItem
	{
		/// <summary>Its kind.</summary>
		public ImportKind Kind;

		/// <summary>What it is, in words.</summary>
		public string Name;

		/// <summary>Its file or folder, relative to its pack's folder ('/' between folders).</summary>
		public string Source;

		/// <summary>What it becomes in the mod, in words (ImportDecide).</summary>
		public string Becomes;

		/// <summary>Notes about what it becomes (renames, what isn't kept), in words.</summary>
		public readonly List<string> Notes = new List<string>();

		/// <summary>Why it can't be taken, in words, or null.</summary>
		public string Problem;

		/// <summary>Whether to import it (only a piece that can be taken).</summary>
		public bool Ticked = true;

		/// <summary>The full paths of the files it was read from, so an import again tells when it changed.</summary>
		public readonly List<string> Read = new List<string>();

		/// <summary>The unit ids it defines, in its file's order.</summary>
		public readonly List<string> UnitIds = new List<string>();

		/// <summary>The unique ids its units state (its heroes).</summary>
		public readonly List<string> Heroes = new List<string>();

		/// <summary>How many of its units state no unique id (enemies, summons).</summary>
		public int Enemies;

		/// <summary>The ability ids it defines.</summary>
		public readonly List<string> AbilityIds = new List<string>();

		/// <summary>The adventures it makes (a Lab adventure project's), by id.</summary>
		public readonly List<string> Adventures = new List<string>();

		/// <summary>The atlases it makes or adds polaroids to (a Lab atlas project's), by id (main for the game's).</summary>
		public readonly List<string> Atlases = new List<string>();

		/// <summary>The maps it makes (a map drawn in the Lab), by name.</summary>
		public readonly List<string> Maps = new List<string>();

		/// <summary>The quests it makes (a Lab adventure's combat quests), by id.</summary>
		public readonly List<string> Quests = new List<string>();

		/// <summary>The encounters it makes (a Lab encounter project's, each with its battlefield of the same name), by id.</summary>
		public readonly List<string> Encounters = new List<string>();

		/// <summary>The mod's files (relative to the mod) its own content goes in by a name of its own (a Lab adventure's entry, an atlas's file, an encounter's file and its battlefield's), by which an import of its pack again finds the mod an earlier import made.</summary>
		internal readonly List<string> Owns = new List<string>();

		/// <summary>What a Lab adventure, atlas or encounter piece becomes in words for the mod its pack goes into (notes it adds for that mod go in the list given), or null.</summary>
		internal Func<ImportPack, List<string>, string> Say;

		/// <summary>Puts what it becomes into an import's output.</summary>
		internal Action<ImportOutput> Fill;

		/// <summary>Its KeyValues tree (units under a "units" root, abilities under an "abilities" one), when it is KeyValues text.</summary>
		internal KeyValue Tree;

		/// <summary>Its KeyValues as JSON, converted with its pack's list shapes and the game's renames.</summary>
		internal JSONNode Json;

		/// <summary>The names the game renamed since that it uses (old names).</summary>
		internal readonly HashSet<string> GameRenamed = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>Keys it repeats, kept as the game read them (where, and which was kept).</summary>
		internal readonly List<string> Repeats = new List<string>();

		/// <summary>The name its own file in the mod is made from (the old file's, or a Lab project's id).</summary>
		internal string Stem;

		/// <summary>The mod's file its own content goes in (relative to the mod), as decided.</summary>
		internal string Target;

		/// <summary>Whether it is imported: takeable and ticked.</summary>
		public bool Taken => Problem == null && Ticked;
	}

	/// <summary>How the import goes: into one mod or a new mod per pack (named after its folder), the mod to import into (an existing mod's folder, or null for new ones), the one mod's name when it is new, and what happens to an id the game or another mod already has (replaced as the old mod did, or renamed).</summary>
	public sealed class ImportOptions
	{
		/// <summary>The mods folder the mods go in.</summary>
		public string ModsFolder;

		/// <summary>Whether every pack goes into one mod.</summary>
		public bool OneMod;

		/// <summary>The existing mod to import into (its folder), or null for a new one (one for all, or one per pack).</summary>
		public string Into;

		/// <summary>The name of the one new mod every pack goes into (OneMod without Into); its id is made from it.</summary>
		public string OneModName;

		/// <summary>Whether an id the game already has is renamed (true) or the game's is replaced whole, as the old mod did (false). An id another mod has is always renamed, since a mod can't replace another's without depending on it.</summary>
		public bool RenameTaken;
	}

	/// <summary>What the ticked pieces of a pack become, gathered before anything is written: files by path in the mod, units and abilities as JSON (sounds and reskinned bodies given to units before they're written), text by language and key, and bodies to repaint from a reskin.</summary>
	internal sealed class ImportOutput
	{
		/// <summary>Files by path relative to the mod, with the piece that makes each.</summary>
		public readonly Dictionary<string, (byte[] bytes, ImportItem item)> Files = new Dictionary<string, (byte[] bytes, ImportItem item)>(StringComparer.Ordinal);

		/// <summary>Unit files (units/&lt;name&gt;.json, or a patch) as JSON, with the piece each comes from.</summary>
		public readonly Dictionary<string, (JSONNode json, ImportItem item)> Units = new Dictionary<string, (JSONNode json, ImportItem item)>(StringComparer.Ordinal);

		/// <summary>Ability files as JSON, with the piece each comes from.</summary>
		public readonly Dictionary<string, (JSONNode json, ImportItem item)> Abilities = new Dictionary<string, (JSONNode json, ImportItem item)>(StringComparer.Ordinal);

		/// <summary>Text by language (a mod's strings file code: en, es, zh-hans, a mod language's id) and key, in the order read, a later key's text winning.</summary>
		public readonly Dictionary<string, List<KeyValuePair<string, string>>> Text = new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.Ordinal);

		/// <summary>The piece each language's text comes from (the first).</summary>
		public readonly Dictionary<string, ImportItem> TextItems = new Dictionary<string, ImportItem>(StringComparer.Ordinal);

		/// <summary>Sound groups a unit plays, by its unique id (or unit id) and moment (its soundConfig's "sounds").</summary>
		public readonly Dictionary<string, SortedDictionary<string, string>> Sounds = new Dictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);

		/// <summary>Bodies to repaint from a reskin: the game rig, the image, the mod rig's name, the unique ids (or unit ids) drawn with it, and the piece.</summary>
		public readonly List<ImportReskin> Reskins = new List<ImportReskin>();

		/// <summary>Adds text for a language, a key read again keeping its place and taking the later text.</summary>
		public void AddText(string language, string key, string value, ImportItem item)
		{
			if (!Text.TryGetValue(language, out List<KeyValuePair<string, string>> pairs))
			{
				pairs = new List<KeyValuePair<string, string>>();
				Text[language] = pairs;
				TextItems[language] = item;
			}
			int index = pairs.FindIndex(p => p.Key == key);
			if (index >= 0)
			{
				pairs[index] = new KeyValuePair<string, string>(key, value);
			}
			else
			{
				pairs.Add(new KeyValuePair<string, string>(key, value));
			}
		}
	}

	/// <summary>A body to repaint from a reskin: the game rig it repaints, the reskin image (a full path), the mod rig's name (its folder in assets/units), the units drawn with it (by unique id, or unit id), and the piece it comes from.</summary>
	internal sealed class ImportReskin
	{
		/// <summary>The game rig repainted.</summary>
		public string GameRig;

		/// <summary>The reskin's picture, a full path.</summary>
		public string Image;

		/// <summary>The mod rig's name, its folder in assets/units.</summary>
		public string Name;

		/// <summary>The units drawn with it, by unique id or unit id.</summary>
		public readonly List<string> Units = new List<string>();

		/// <summary>The piece it comes from.</summary>
		public ImportItem Item;
	}
}
