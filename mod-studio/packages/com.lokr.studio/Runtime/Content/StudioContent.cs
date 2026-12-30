using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using UnityEngine;
using Path = System.IO.Path;

namespace Lokr.Studio
{
	/// <summary>How a read got its abilities, as codes.</summary>
	public static class AbilityReads
	{
		/// <summary>Kept from the read before (the change couldn't touch them).</summary>
		public const string Kept = "kept";

		/// <summary>The game's, parsed once a session, with only the mods' ability files parsed over them (ModAbilities).</summary>
		public const string ModsOnly = "mods_only";

		/// <summary>Everything parsed, the game's files too (the game's own content alone, or when only that gives them right: ModAbilities.LastRefusal says why).</summary>
		public const string Full = "full";
	}

	/// <summary>What one read of the content took, in milliseconds: the mods folder scanned (a new content set, given the game's content registry when it can be: ContentShares), the unit definitions and the abilities parsed (0 when the last read's were kept), and in all; how the abilities were got (AbilityReads) and, read in full with mods, why not the cheap way (ModAbilities' codes).</summary>
	[Serializable]
	public sealed class ContentTimes
	{
		public double configureMs;

		public double unitsMs;

		public double abilitiesMs;

		public double totalMs;

		public string abilities;

		public string fullBecause;

		/// <summary>Whether the set took the game's content registry instead of scanning its own (ContentShares).</summary>
		public bool sharedRegistry;

		/// <summary>The times as one log line.</summary>
		public override string ToString()
		{
			return "configure " + configureMs.ToString("F0") + " ms, units " + unitsMs.ToString("F0") + " ms, abilities " + abilitiesMs.ToString("F0") + " ms (" + abilities + (fullBecause != null ? ": " + fullBecause : "") + "), total " + totalMs.ToString("F0") + " ms";
		}
	}

	/// <summary>What a reload did: the kinds of change it was given (ContentChanges), whether the parsed unit definitions and abilities were kept from the read before, and its times.</summary>
	[Serializable]
	public sealed class StudioReload
	{
		public List<string> changes = new List<string>();

		public bool keptUnits;

		public bool keptAbilities;

		public ContentTimes times = new ContentTimes();
	}

	/// <summary>The kinds of change to a mod's file, as codes: what a reload must read again.</summary>
	public static class ContentChanges
	{
		/// <summary>A unit definition (units/, a package's units/): the units are parsed again.</summary>
		public const string Units = "units";

		/// <summary>An ability (abilities/): the abilities are parsed again.</summary>
		public const string Abilities = "abilities";

		/// <summary>Art, rigs, flipbooks, sounds and other loose assets (assets/, art/, rig/, ...): made again when next asked for, nothing parsed again.</summary>
		public const string Art = "art";

		/// <summary>The mod's text (strings/, languages/): read again when next asked for, nothing parsed again.</summary>
		public const string Text = "text";

		/// <summary>Other content (quests, encounters, items, ...): read again when next asked for; units and abilities kept.</summary>
		public const string Other = "other";

		/// <summary>Something everything may depend on (mod.json, C#, assemblies, bundles, a file outside any mod): everything read again.</summary>
		public const string Everything = "everything";

		/// <summary>A file the game never reads (kit/, source/): nothing changes.</summary>
		public const string Unread = "unread";
	}

	/// <summary>The game's content and a mods folder's, read once for the program and shared by its stage, its casts and its catalogue: a content set of its own (ContentSet; never the game's current one, so nothing else sees it), with the program's unsaved files over what's on disk, its unit definitions and abilities parsed up front (the base game's content alone read once a session, Game, and a mods folder's abilities parsed over the game's: ModAbilities); Reload reads one change again the cheapest correct way (a new set always, so caches start again, but the parsed units or abilities kept when the change can't touch them).</summary>
	public sealed class StudioContent
	{
		private static ContentSet game;

		private static ContentTimes gameTimes;

		private static readonly List<string> GameErrors = new List<string>();

		private ContentCatalogue catalogue;

		private StudioContent(string modsRoot)
		{
			ModsRoot = string.IsNullOrEmpty(modsRoot) ? null : Path.GetFullPath(modsRoot);
		}

		/// <summary>The mods folder read over the game's content, or null for the game's content alone.</summary>
		public string ModsRoot { get; }

		/// <summary>The content set the program's stage, casts and catalogue read.</summary>
		public ContentSet Set { get; private set; }

		/// <summary>Unsaved files given as text in place of what's on disk, by full path.</summary>
		public IReadOnlyDictionary<string, string> Edits { get; private set; } = new Dictionary<string, string>();

		/// <summary>Goes up by one on every reload, so what was made from the content (stage actors) knows it is older.</summary>
		public int Version { get; private set; }

		/// <summary>What the last read took.</summary>
		public ContentTimes Times { get; private set; }

		/// <summary>Errors logged while reading, beyond the shipped game's known ones, in the game's own words (a mod's broken JSON shows here).</summary>
		public List<string> Errors { get; } = new List<string>();

		/// <summary>The game's units and abilities, with the mods' and which mod each comes from, for pickers (made when first asked for after each read).</summary>
		public ContentCatalogue Catalogue => catalogue ?? (catalogue = ContentCatalogue.Of(this));

		/// <summary>The base game's content alone, read once a session (its unit definitions and abilities parsed).</summary>
		public static ContentSet Game
		{
			get
			{
				if (game == null)
				{
					GameErrors.Clear();
					game = Read(null, null, null, out gameTimes, GameErrors);
				}
				return game;
			}
		}

		/// <summary>What reading the base game's content alone took (null before Game is first asked for).</summary>
		public static ContentTimes GameTimes => gameTimes;

		/// <summary>The game's content with a mods folder's over it (null: the game's alone), unsaved files (full path to text) in place of what's on disk.</summary>
		public static StudioContent Load(string modsRoot, IReadOnlyDictionary<string, string> edits = null)
		{
			StudioContent content = new StudioContent(modsRoot);
			content.Edits = Normalized(edits);
			if (content.ModsRoot == null && content.Edits.Count == 0)
			{
				content.Set = Game;
				content.Times = gameTimes;
				content.Errors.AddRange(GameErrors);
			}
			else
			{
				content.Set = Read(content.ModsRoot, content.Edits, null, out ContentTimes times, content.Errors);
				content.Times = times;
			}
			return content;
		}

		/// <summary>Makes this content the one the game's code reads until the returned scope is disposed.</summary>
		public IDisposable Use()
		{
			return ContentSet.Use(Set);
		}

		/// <summary>A unit definition by id, or null.</summary>
		public UnitDefinition Unit(string id)
		{
			using (Use())
			{
				return id != null && UnityDefinitionsParser.instance.Definitions.TryGetValue(id, out UnitDefinition definition) ? definition : null;
			}
		}

		/// <summary>Whether the content has a unit definition of this id.</summary>
		public bool HasUnit(string id)
		{
			return Unit(id) != null;
		}

		/// <summary>Whether the content has an ability of this id.</summary>
		public bool HasAbility(string id)
		{
			using (Use())
			{
				return id != null && AbilitiesDefinitions.instance.abilities.ContainsKey(id);
			}
		}

		/// <summary>Reads the content again after these files changed (full paths in the mods folder; saved, or unsaved in edits, which replaces the unsaved files held when given): a new set, keeping the parsed unit definitions unless a unit or everything changed, and the abilities unless an ability or everything changed.</summary>
		public StudioReload Reload(IEnumerable<string> changed, IReadOnlyDictionary<string, string> edits = null)
		{
			StudioReload reload = new StudioReload();
			reload.changes = (changed ?? Enumerable.Empty<string>()).Select(path => Classify(ModsRoot, path)).Distinct().ToList();
			if (edits != null)
			{
				Edits = Normalized(edits);
			}
			bool everything = reload.changes.Contains(ContentChanges.Everything);
			reload.keptUnits = !everything && !reload.changes.Contains(ContentChanges.Units);
			reload.keptAbilities = !everything && !reload.changes.Contains(ContentChanges.Abilities);
			Errors.Clear();
			Set = Read(ModsRoot, Edits, (reload.keptUnits || reload.keptAbilities) ? Set : null, out ContentTimes times, Errors, reload.keptUnits, reload.keptAbilities);
			Times = times;
			reload.times = times;
			Version++;
			catalogue = null;
			return reload;
		}

		/// <summary>Reads everything again (a mod added or taken away, the folder changed outside the program).</summary>
		public StudioReload ReloadAll(IReadOnlyDictionary<string, string> edits = null)
		{
			return Reload(new[] { ModsRoot ?? "" }, edits);
		}

		/// <summary>What a change to a file means for the content (ContentChanges): read from its path inside its mod folder under the mods root, at the mod's root or inside one of its packages, as the game's content layer sorts a mod's files.</summary>
		public static string Classify(string modsRoot, string path)
		{
			if (string.IsNullOrEmpty(modsRoot) || string.IsNullOrEmpty(path))
			{
				return ContentChanges.Everything;
			}
			string root = Path.GetFullPath(modsRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			if (!full.StartsWith(root, StringComparison.Ordinal))
			{
				return ContentChanges.Everything;
			}
			string[] parts = full.Substring(root.Length).Replace('\\', '/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length < 2 || (parts.Length == 2 && parts[1].Equals("mod.json", StringComparison.OrdinalIgnoreCase)))
			{
				return ContentChanges.Everything;
			}
			int first = 1;
			if (parts.Length >= 4 && parts[1].Equals(ContentPackages.Root, StringComparison.OrdinalIgnoreCase))
			{
				for (first = 3; first < parts.Length - 1 && !Decides(parts[first]); first++)
				{
				}
			}
			if (first >= parts.Length - 1)
			{
				return ContentChanges.Everything;
			}
			return KindOf(parts[first].ToLowerInvariant());
		}

		private static bool Decides(string folder)
		{
			return ContentPackages.Kinds.ContainsKey(folder.ToLowerInvariant()) || ModFolders.IsOne(folder);
		}

		private static string KindOf(string folder)
		{
			if (folder == "units")
			{
				return ContentChanges.Units;
			}
			if (folder == "abilities")
			{
				return ContentChanges.Abilities;
			}
			if (ContentPackages.Kinds.ContainsKey(folder))
			{
				return ContentChanges.Other;
			}
			if (folder == ModFolders.Strings || folder == ModFolders.Languages)
			{
				return ContentChanges.Text;
			}
			if (folder == ModFolders.Assets || ModFolders.Named.ContainsKey(folder))
			{
				return ContentChanges.Art;
			}
			if (folder == ModFolders.Kit || folder == ModFolders.Source)
			{
				return ContentChanges.Unread;
			}
			return ContentChanges.Everything;
		}

		private static IReadOnlyDictionary<string, string> Normalized(IReadOnlyDictionary<string, string> edits)
		{
			return (edits ?? new Dictionary<string, string>()).ToDictionary(edit => Path.GetFullPath(edit.Key), edit => edit.Value);
		}

		private static ContentSet Read(string modsRoot, IReadOnlyDictionary<string, string> edits, ContentSet before, out ContentTimes times, List<string> errors, bool keepUnits = false, bool keepAbilities = false)
		{
			times = new ContentTimes();
			Application.LogCallback collect = (message, stack, type) =>
			{
				if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !ShippedErrors.Patterns.Any(known => known.IsMatch(message)))
				{
					errors.Add(message.Split('\n')[0]);
				}
			};
			UnityDefinitionsParser units = null;
			AbilitiesDefinitions abilities = null;
			if (before != null)
			{
				using (ContentSet.Use(before))
				{
					units = keepUnits ? UnityDefinitionsParser.instance : null;
					abilities = keepAbilities ? AbilitiesDefinitions.instance : null;
				}
			}
			if (modsRoot != null)
			{
				_ = Game;
			}
			Stopwatch total = Stopwatch.StartNew();
			Stopwatch step = Stopwatch.StartNew();
			Application.logMessageReceived += collect;
			try
			{
				ContentSet set = ContentSet.Create(modsRoot, edits != null && edits.Count > 0 ? edits : null);
				if (modsRoot != null)
				{
					times.sharedRegistry = ContentShares.Registry(set);
				}
				times.configureMs = step.Elapsed.TotalMilliseconds;
				using (ContentSet.Use(set))
				{
					step.Restart();
					if (units != null)
					{
						UnityDefinitionsParser.instance = units;
					}
					_ = UnityDefinitionsParser.instance.Definitions.Count;
					times.unitsMs = units != null ? 0 : step.Elapsed.TotalMilliseconds;
					step.Restart();
					times.abilities = abilities != null ? AbilityReads.Kept : AbilityReads.Full;
					if (abilities == null && modsRoot != null)
					{
						abilities = ModAbilities.Parse(errors, edits);
						times.abilities = abilities != null ? AbilityReads.ModsOnly : AbilityReads.Full;
						times.fullBecause = ModAbilities.LastRefusal;
						UnityEngine.Debug.Log("STUDIO_CONTENT abilities " + times.abilities + ": " + ModAbilities.LastSteps);
					}
					if (abilities != null)
					{
						AbilitiesDefinitions.instance = abilities;
					}
					_ = AbilitiesDefinitions.instance.abilities.Count;
					times.abilitiesMs = times.abilities == AbilityReads.Kept ? 0 : step.Elapsed.TotalMilliseconds;
				}
				times.totalMs = total.Elapsed.TotalMilliseconds;
				return set;
			}
			finally
			{
				Application.logMessageReceived -= collect;
			}
		}
	}
}
