using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What Mod Studio remembers of one mod a mod needs (source/studio/needs.json): its name, the version it was last checked with, whether the modder added it by hand (kept while nothing uses it) or Mod Studio did (taken out once nothing uses it), and what the mod uses of it (kind:id keys).</summary>
	public sealed class NeedNote
	{
		public string Id;

		public string Name;

		public string Checked;

		public bool ByHand;

		public List<string> Uses = new List<string>();
	}

	/// <summary>What Mod Studio remembers of a mod's needs, which the game never reads (source/studio/needs.json): a note of each need (NeedNote), and the mods the modder took out with Undo though the mod uses them (with what it used then, so a change of what it uses offers them again). Read and written whole, its other keys kept.</summary>
	public sealed class NeedRecord
	{
		/// <summary>The file, under the mod.</summary>
		public const string File = ModFolders.Source + "/studio/needs.json";

		private readonly JSONObject json;

		private NeedRecord(JSONObject json)
		{
			this.json = json;
		}

		/// <summary>The record's path in a mod.</summary>
		public static string PathOf(string modRoot)
		{
			return Path.Combine(Path.GetFullPath(modRoot), File.Replace('/', Path.DirectorySeparatorChar));
		}

		/// <summary>A mod's record (empty when it has none, or it can't be read).</summary>
		public static NeedRecord Read(string modRoot)
		{
			string path = PathOf(modRoot);
			try
			{
				return FromText(System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : null);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_NEEDS couldn't read " + path + ": " + exception.Message);
				return FromText(null);
			}
		}

		/// <summary>A record from its text (empty for none, or text that isn't a JSON object).</summary>
		public static NeedRecord FromText(string text)
		{
			JSONNode read = null;
			try
			{
				read = string.IsNullOrWhiteSpace(text) ? null : JSONNode.Parse(JsonText.StripComments(text));
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_NEEDS a needs record that isn't JSON: " + exception.Message);
			}
			return new NeedRecord(read is JSONObject found ? found : new JSONObject());
		}

		/// <summary>Its text as written: IronJSON's indented writer, a newline at the end.</summary>
		public string Text()
		{
			return json.ToString(2) + "\n";
		}

		/// <summary>Whether it holds nothing (no needs, none left out, no other keys).</summary>
		public bool Empty => json.Count == 0;

		/// <summary>The note of a need, or null.</summary>
		public NeedNote Need(string id)
		{
			JSONNode needs = json.HasKey("needs") ? json["needs"] : null;
			if (id == null || needs == null || !needs.IsObject || !needs.HasKey(id) || !needs[id].IsObject)
			{
				return null;
			}
			JSONNode entry = needs[id];
			NeedNote note = new NeedNote
			{
				Id = id,
				Name = entry.HasKey("name") ? entry["name"].Value : null,
				Checked = entry.HasKey("checked") ? entry["checked"].Value : null,
				ByHand = entry.HasKey("by") && entry["by"].Value == "hand"
			};
			if (entry.HasKey("uses") && entry["uses"].IsArray)
			{
				note.Uses.AddRange(entry["uses"].Children.Where(u => u != null && u.IsString).Select(u => u.Value));
			}
			return note;
		}

		/// <summary>Every need noted, in the record's order.</summary>
		public List<NeedNote> Needs => json.HasKey("needs") && json["needs"].IsObject ? json["needs"].Linq.Select(n => Need(n.Key)).Where(n => n != null).ToList() : new List<NeedNote>();

		/// <summary>Notes a need (replacing its note).</summary>
		public void Put(NeedNote note)
		{
			if (!json.HasKey("needs") || !json["needs"].IsObject)
			{
				json["needs"] = new JSONObject();
			}
			JSONObject entry = new JSONObject();
			if (!string.IsNullOrEmpty(note.Name))
			{
				entry["name"] = note.Name;
			}
			if (!string.IsNullOrEmpty(note.Checked))
			{
				entry["checked"] = note.Checked;
			}
			entry["by"] = note.ByHand ? "hand" : "studio";
			JSONArray uses = new JSONArray();
			foreach (string use in note.Uses)
			{
				uses.Add(use);
			}
			entry["uses"] = uses;
			json["needs"][note.Id] = entry;
		}

		/// <summary>Takes a need's note out.</summary>
		public void Remove(string id)
		{
			if (json.HasKey("needs") && json["needs"].IsObject && json["needs"].HasKey(id))
			{
				json["needs"].Remove(id);
				if (json["needs"].Count == 0)
				{
					json.Remove("needs");
				}
			}
		}

		/// <summary>What the mod used of a mod the modder took out (kind:id keys joined), or null when it isn't left out.</summary>
		public string LeftOut(string id)
		{
			return id != null && json.HasKey("leftOut") && json["leftOut"].IsObject && json["leftOut"].HasKey(id) ? json["leftOut"][id].Value : null;
		}

		/// <summary>The mods left out, by id.</summary>
		public List<string> LeftOutIds => json.HasKey("leftOut") && json["leftOut"].IsObject ? json["leftOut"].Linq.Select(l => l.Key).ToList() : new List<string>();

		/// <summary>Notes a mod as left out while the mod uses these (null: no longer left out).</summary>
		public void SetLeftOut(string id, string uses)
		{
			if (uses == null)
			{
				if (json.HasKey("leftOut") && json["leftOut"].IsObject && json["leftOut"].HasKey(id))
				{
					json["leftOut"].Remove(id);
					if (json["leftOut"].Count == 0)
					{
						json.Remove("leftOut");
					}
				}
				return;
			}
			if (!json.HasKey("leftOut") || !json["leftOut"].IsObject)
			{
				json["leftOut"] = new JSONObject();
			}
			json["leftOut"][id] = uses;
		}
	}

	/// <summary>One change Mod Studio made to a mod's needs (ModNeeds): the mods added (with the range each got and what the mod uses of it), those taken out, the ranges changed by Checked, in one line; with the files as they were and became, so Undo takes it back.</summary>
	public sealed class NeedsChange
	{
		/// <summary>The mod changed.</summary>
		public string ModRoot;

		/// <summary>The mods added, each with its range and what uses it.</summary>
		public List<(StudioMod mod, string range, List<ModUse> uses)> Added = new List<(StudioMod, string, List<ModUse>)>();

		/// <summary>The mods taken out, by id with their names.</summary>
		public List<(string id, string name)> Removed = new List<(string, string)>();

		/// <summary>A need marked checked with a newer version (Checked), or null: its id, name, version and range now.</summary>
		public (string id, string name, string version, string range)? MarkedChecked;

		/// <summary>The change in one line.</summary>
		public string Line;

		internal string manifestBefore;

		internal string manifestAfter;

		internal string recordBefore;

		internal string recordAfter;
	}

	/// <summary>A need whose mod in the folder is now of a newer version than the one it was last checked with: its id and name, the versions, the range the mod says works, and whether the new one is outside it (the game then skips the mod).</summary>
	public sealed class NeedUpdate
	{
		public string Id;

		public string Name;

		public string Checked;

		public string Now;

		public string Range;

		public bool Outside;

		public List<string> Uses = new List<string>();
	}

	/// <summary>Whether another mod an ability or a thing comes from loads with the mod: on, switched off, there but the game won't load it, or not in the mods folder.</summary>
	public enum NeedState
	{
		On,
		Off,
		WontLoad,
		Missing
	}

	/// <summary>Another mod a thing comes from, as the checks say it: its id, name and folder, whether it loads, and why not when the game won't.</summary>
	public sealed class ThingSource
	{
		public string ModId;

		public string ModName;

		/// <summary>The mod's folder, or null when it isn't in the mods folder.</summary>
		public string ModRoot;

		public NeedState State;

		public string Problem;
	}

	/// <summary>A mod's needs kept as automatic as can be (the mod.json "dependencies" the game reads): after every save of the mod's files and whenever its page is shown (Keep), they become exactly the other mods of its folder it uses (ModUses), each added with the range ">=&lt;its version now&gt; &lt;&lt;next major&gt;" (so its compatible updates still load for players) and taken out once nothing uses it (a need whose mod isn't in the folder is kept: what it offers can't be seen), beside those the modder added by hand, which stay; each change said in a line (Said) and one step of Undo. What was checked is remembered in source/studio/needs.json (NeedRecord): a newer version of a needed mod in the folder is an update to try and mark Checked (Updates, Checked), one outside the range said plainly, Checked widening it.</summary>
	public static class ModNeeds
	{
		[ThreadStatic]
		private static bool keeping;

		private static readonly Dictionary<string, List<NeedsChange>> History = new Dictionary<string, List<NeedsChange>>(StringComparer.Ordinal);

		private static readonly Dictionary<string, (string signature, Dictionary<string, JSONNode> abilities)> AbilityCache = new Dictionary<string, (string, Dictionary<string, JSONNode>)>(StringComparer.Ordinal);

		/// <summary>The most changes a mod's Undo goes back.</summary>
		public const int MostUndo = 20;

		/// <summary>Raised with a mod's folder and the line saying what changed, each time its needs change (the app says it in its bar).</summary>
		public static event Action<string, string> Said;

		/// <summary>Whether Mod Studio keeps needs after saves (tests of other things may turn it off for a block).</summary>
		public static bool Automatic = true;

		/// <summary>The range a need gets: this version or newer, up to the next major version (none: any version, for a mod naming no version the game reads).</summary>
		public static string RangeFor(string version)
		{
			int[] numbers = ModVersions.Parse(version);
			if (numbers == null || numbers.Length == 0)
			{
				return "";
			}
			return ">=" + version.Trim() + " <" + (numbers[0] + 1).ToString(CultureInfo.InvariantCulture);
		}

		/// <summary>A range widened to take a newer version in: each comparison the version fails made to take it (an upper bound raised to the version's next major, a lower bound or an exact version kept as the lower bound); the range for the version alone when that can't be read.</summary>
		public static string Widened(string range, string version)
		{
			int[] now = ModVersions.Parse(version);
			if (now == null || string.IsNullOrWhiteSpace(range) || range.Trim() == "*")
			{
				return range ?? "";
			}
			string next = (now[0] + 1).ToString(CultureInfo.InvariantCulture);
			List<string> parts = new List<string>();
			foreach (string part in range.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
			{
				if (ModVersions.Misfit(part, version) == null)
				{
					parts.Add(part);
				}
				else if (part.StartsWith("<", StringComparison.Ordinal))
				{
					parts.Add("<" + next);
				}
				else if (part.StartsWith(">", StringComparison.Ordinal))
				{
					parts.Add(">=" + version.Trim());
				}
				else
				{
					parts.Add(">=" + part.TrimStart('=').Trim());
					parts.Add("<" + next);
				}
			}
			string widened = string.Join(" ", parts.Distinct());
			return ModVersions.IsRange(widened) && ModVersions.Misfit(widened, version) == null ? widened : RangeFor(version);
		}

		/// <summary>Called after files of a mod were written or taken away (ModChange, LiveSources' saves and touches): keeps its needs when any of them is content the game reads (JSON outside source/, not mod.json itself), never failing the save.</summary>
		public static void AfterChange(string modRoot, IEnumerable<string> paths)
		{
			if (!Automatic || keeping || string.IsNullOrWhiteSpace(modRoot))
			{
				return;
			}
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			if (!System.IO.File.Exists(Path.Combine(root, StudioMods.ManifestFile)) || !(paths ?? Enumerable.Empty<string>()).Any(p => Counts(root, p)))
			{
				return;
			}
			try
			{
				Keep(root);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_NEEDS couldn't keep the needs of " + root + ": " + exception.Message);
			}
		}

		/// <summary>Whether a changed file can change what a mod uses: JSON of the mod's outside source/ and other than mod.json, or a folder taken away.</summary>
		private static bool Counts(string root, string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return false;
			}
			string full = Path.GetFullPath(path);
			if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
			{
				return false;
			}
			string relative = full.Substring(root.Length + 1).Replace('\\', '/');
			if (relative.StartsWith(ModFolders.Source + "/", StringComparison.Ordinal) || relative == StudioMods.ManifestFile)
			{
				return false;
			}
			return relative.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || relative.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(Path.GetExtension(relative));
		}

		/// <summary>Makes a mod's needs what it uses (see the class), writing mod.json and its record whole or not at all when they change; the change (said, and one step of Undo), or null when nothing changed or the mod can't be read or written.</summary>
		public static NeedsChange Keep(string modRoot)
		{
			if (keeping || string.IsNullOrWhiteSpace(modRoot))
			{
				return null;
			}
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			ModManifestDraft draft = ModManifestDraft.Read(root, out string _);
			if (draft == null || string.IsNullOrEmpty(draft.Id))
			{
				return null;
			}
			string manifestBefore = draft.Text();
			NeedRecord record = NeedRecord.Read(root);
			string recordBefore = record.Text();
			List<ModUsesOf> uses = ModUses.Of(root);
			List<ModNeed> needs = draft.Dependencies;
			Dictionary<string, StudioMod> folder = FolderMods(root);
			NeedsChange change = new NeedsChange { ModRoot = root };
			List<string> cycles = new List<string>();
			foreach (ModUsesOf used in uses)
			{
				string id = used.Mod.Id;
				List<string> keys = used.Uses.Select(u => u.Key).ToList();
				string signature = string.Join("|", keys.OrderBy(k => k, StringComparer.Ordinal));
				string leftOut = record.LeftOut(id);
				if (leftOut != null)
				{
					if (leftOut == signature)
					{
						continue;
					}
					record.SetLeftOut(id, null);
				}
				NeedNote note = record.Need(id);
				if (needs.Any(n => n.Id == id))
				{
					note = note ?? new NeedNote { Id = id, ByHand = true, Checked = used.Mod.Version };
					note.Name = used.Mod.Name;
					note.Uses = keys;
					record.Put(note);
					continue;
				}
				if (Needs(folder, id, draft.Id, new HashSet<string>(StringComparer.Ordinal)))
				{
					cycles.Add(used.Mod.Name);
					continue;
				}
				string range = RangeFor(used.Mod.Version);
				if (draft.AddDependency(id, range) != null)
				{
					continue;
				}
				record.Put(new NeedNote { Id = id, Name = used.Mod.Name, Checked = used.Mod.Version, ByHand = false, Uses = keys });
				change.Added.Add((used.Mod, range, used.Uses));
			}
			HashSet<string> usedIds = new HashSet<string>(uses.Select(u => u.Mod.Id), StringComparer.Ordinal);
			foreach (ModNeed need in needs)
			{
				NeedNote note = record.Need(need.Id);
				if (usedIds.Contains(need.Id) || !folder.ContainsKey(need.Id))
				{
					continue;
				}
				if (note != null && !note.ByHand)
				{
					draft.RemoveDependency(need.Id);
					record.Remove(need.Id);
					change.Removed.Add((need.Id, note.Name ?? (folder.TryGetValue(need.Id, out StudioMod gone) ? gone.Name : need.Id)));
					continue;
				}
				if (note == null && folder.TryGetValue(need.Id, out StudioMod there))
				{
					record.Put(new NeedNote { Id = need.Id, Name = there.Name, Checked = there.Version, ByHand = true });
				}
				else if (note != null && note.Uses.Count > 0 && folder.ContainsKey(need.Id))
				{
					note.Uses = new List<string>();
					record.Put(note);
				}
			}
			foreach (string left in record.LeftOutIds.Where(id => !usedIds.Contains(id)))
			{
				record.SetLeftOut(left, null);
			}
			string manifestAfter = draft.Text();
			string recordAfter = record.Text();
			if (manifestAfter == manifestBefore && recordAfter == recordBefore)
			{
				return null;
			}
			if (!Write(root, manifestAfter == manifestBefore ? null : manifestAfter, recordAfter == recordBefore ? null : (record.Empty ? "" : recordAfter)))
			{
				return null;
			}
			change.manifestBefore = manifestBefore;
			change.manifestAfter = manifestAfter;
			change.recordBefore = recordBefore;
			change.recordAfter = recordAfter;
			change.Line = LineOf(change, draft.Name.Length > 0 ? draft.Name : draft.Id, cycles);
			if (change.Added.Count == 0 && change.Removed.Count == 0)
			{
				return null;
			}
			Remember(change);
			return change;
		}

		/// <summary>Whether another mod of a mod's folder needs the mod (itself, or through the mods it needs), so the mod can't need it back.</summary>
		public static bool NeedsBack(string modRoot, string otherId)
		{
			string root = Key(modRoot);
			StudioMod own = root == null ? null : StudioMods.Read(root);
			return own != null && Needs(FolderMods(root), otherId, own.Id, new HashSet<string>(StringComparer.Ordinal));
		}

		/// <summary>Whether a mod of the folder needs another (itself, or through the mods it needs), so needing it back would be a cycle the game skips both for.</summary>
		private static bool Needs(Dictionary<string, StudioMod> folder, string id, string target, HashSet<string> seen)
		{
			if (!seen.Add(id) || !folder.TryGetValue(id, out StudioMod mod))
			{
				return false;
			}
			return mod.Dependencies.Any(d => d == target || Needs(folder, d, target, seen));
		}

		/// <summary>A change in words: what was added and what uses it, what was taken out, and the mods a need would make a cycle with.</summary>
		private static string LineOf(NeedsChange change, string modName, List<string> cycles)
		{
			List<string> parts = new List<string>();
			foreach ((StudioMod mod, string range, List<ModUse> uses) in change.Added)
			{
				string first = ModUses.Words(uses[0], mod, change.ModRoot);
				parts.Add(uses.Count > 1 ? StudioText.Plural("needs.said.added_more", uses.Count - 1, ("mod", mod.Name), ("range", RangeWords(range)), ("use", first)) : StudioText.Get("needs.said.added", ("mod", mod.Name), ("range", RangeWords(range)), ("use", first)));
			}
			foreach ((string id, string name) in change.Removed)
			{
				parts.Add(StudioText.Get("needs.said.removed", ("mod", name ?? id)));
			}
			foreach (string cycle in cycles)
			{
				parts.Add(StudioText.Get("needs.said.cycle", ("mod", cycle), ("own", modName)));
			}
			return string.Join(" ", parts.Select(StudioText.Sentence));
		}

		/// <summary>A range in words: as typed, or "any version" when empty.</summary>
		public static string RangeWords(string range)
		{
			return string.IsNullOrWhiteSpace(range) || range.Trim() == "*" ? StudioText.Get("needs.any_version") : range.Trim();
		}

		/// <summary>Notes a change for Undo (the most kept MostUndo) and says it.</summary>
		private static void Remember(NeedsChange change)
		{
			if (!History.TryGetValue(change.ModRoot, out List<NeedsChange> changes))
			{
				changes = History[change.ModRoot] = new List<NeedsChange>();
			}
			changes.Add(change);
			if (changes.Count > MostUndo)
			{
				changes.RemoveAt(0);
			}
			if (!string.IsNullOrEmpty(change.Line))
			{
				Said?.Invoke(change.ModRoot, change.Line);
			}
		}

		/// <summary>The last change of a mod's needs Undo would take back, or null.</summary>
		public static NeedsChange Last(string modRoot)
		{
			string root = Key(modRoot);
			return root != null && History.TryGetValue(root, out List<NeedsChange> changes) && changes.Count > 0 ? changes[changes.Count - 1] : null;
		}

		/// <summary>Takes a mod's last needs change back (mod.json's needs and the record as they were): a mod it added is left out from then on while the mod uses the same of it (so the next save doesn't add it again), one it took out comes back as added by the modder (kept); null when done, else why not (nothing to undo, the files changed since, or they couldn't be written).</summary>
		public static string Undo(string modRoot)
		{
			NeedsChange last = Last(modRoot);
			if (last == null)
			{
				return StudioText.Sentence(StudioText.Get("needs.undo_nothing"));
			}
			ModManifestDraft draft = ModManifestDraft.Read(last.ModRoot, out string unreadable);
			if (draft == null)
			{
				return StudioText.Sentence(unreadable);
			}
			if (draft.Text() != last.manifestAfter || NeedRecord.Read(last.ModRoot).Text() != last.recordAfter)
			{
				History[last.ModRoot].Remove(last);
				return StudioText.Sentence(StudioText.Get("needs.undo_changed"));
			}
			NeedRecord record = NeedRecord.FromText(last.recordBefore);
			foreach ((StudioMod mod, string _, List<ModUse> uses) in last.Added)
			{
				record.SetLeftOut(mod.Id, string.Join("|", uses.Select(u => u.Key).OrderBy(k => k, StringComparer.Ordinal)));
			}
			foreach ((string id, string name) in last.Removed)
			{
				NeedNote note = record.Need(id) ?? new NeedNote { Id = id, Name = name };
				note.ByHand = true;
				record.Put(note);
			}
			if (!Write(last.ModRoot, last.manifestBefore, record.Empty ? "" : record.Text()))
			{
				return StudioText.Sentence(StudioText.Get("needs.undo_failed"));
			}
			History[last.ModRoot].Remove(last);
			Said?.Invoke(last.ModRoot, StudioText.Sentence(StudioText.Get("needs.said.undone")));
			return null;
		}

		/// <summary>Notes a need the modder added by hand (the card's Add), kept while nothing uses it, checked with the version of it in the folder; no longer left out.</summary>
		public static void AddedByHand(string modRoot, string id)
		{
			Edit(modRoot, record =>
			{
				StudioMod mod = FolderMods(Key(modRoot)).TryGetValue(id, out StudioMod there) ? there : null;
				NeedNote note = record.Need(id) ?? new NeedNote { Id = id };
				note.ByHand = true;
				note.Name = mod?.Name ?? note.Name;
				note.Checked = note.Checked ?? mod?.Version;
				record.Put(note);
				record.SetLeftOut(id, null);
			});
		}

		/// <summary>Forgets a need the modder took out by hand (the card's Remove).</summary>
		public static void RemovedByHand(string modRoot, string id)
		{
			Edit(modRoot, record => record.Remove(id));
		}

		/// <summary>The needs whose mod in the folder is newer than the version each was last checked with, in mod.json's order.</summary>
		public static List<NeedUpdate> Updates(string modRoot)
		{
			List<NeedUpdate> updates = new List<NeedUpdate>();
			string root = Key(modRoot);
			ModManifestDraft draft = root == null ? null : ModManifestDraft.Read(root, out string _);
			if (draft == null)
			{
				return updates;
			}
			NeedRecord record = NeedRecord.Read(root);
			Dictionary<string, StudioMod> folder = FolderMods(root);
			foreach (ModNeed need in draft.Dependencies)
			{
				NeedNote note = record.Need(need.Id);
				if (note?.Checked == null || !folder.TryGetValue(need.Id, out StudioMod mod))
				{
					continue;
				}
				int[] was = ModVersions.Parse(note.Checked);
				int[] now = ModVersions.Parse(mod.Version);
				if (was == null || now == null || ModVersions.Compare(now, was) <= 0)
				{
					continue;
				}
				updates.Add(new NeedUpdate { Id = need.Id, Name = mod.Name, Checked = note.Checked, Now = mod.Version, Range = need.Range, Outside = ModVersions.IsRange(need.Range) && ModVersions.Misfit(need.Range, mod.Version) != null, Uses = note.Uses });
			}
			return updates;
		}

		/// <summary>Marks a need checked with the version of it in the folder now: remembered, and the range widened to take it in when it is outside, or its lowest version raised to it when raise is asked (one step of Undo); the change, or null when there is no such need or mod, or the files couldn't be written.</summary>
		public static NeedsChange Checked(string modRoot, string id, bool raise = false)
		{
			string root = Key(modRoot);
			ModManifestDraft draft = root == null ? null : ModManifestDraft.Read(root, out string _);
			ModNeed need = draft?.Dependencies.FirstOrDefault(n => n.Id == id);
			if (need == null || !FolderMods(root).TryGetValue(id, out StudioMod mod))
			{
				return null;
			}
			string manifestBefore = draft.Text();
			NeedRecord record = NeedRecord.Read(root);
			string recordBefore = record.Text();
			NeedNote note = record.Need(id) ?? new NeedNote { Id = id, ByHand = true };
			note.Name = mod.Name;
			note.Checked = mod.Version;
			record.Put(note);
			string range = need.Range;
			if (raise)
			{
				range = RangeFor(mod.Version);
			}
			else if (ModVersions.IsRange(range) && ModVersions.Misfit(range, mod.Version) != null)
			{
				range = Widened(range, mod.Version);
			}
			if (range != need.Range && draft.SetRange(id, range) != null)
			{
				return null;
			}
			string manifestAfter = draft.Text();
			string recordAfter = record.Text();
			if (!Write(root, manifestAfter == manifestBefore ? null : manifestAfter, recordAfter == recordBefore ? null : recordAfter))
			{
				return null;
			}
			NeedsChange change = new NeedsChange { ModRoot = root, manifestBefore = manifestBefore, manifestAfter = manifestAfter, recordBefore = recordBefore, recordAfter = recordAfter, MarkedChecked = (id, mod.Name, mod.Version, range) };
			change.Line = StudioText.Sentence(StudioText.Get("needs.said.checked", ("mod", mod.Name), ("version", mod.Version), ("range", RangeWords(range))));
			Remember(change);
			return change;
		}

		/// <summary>The abilities the other mods of a mod's folder have (and those its needs remember using from a mod no longer in the folder), each with the mod it comes from and whether that loads (a mod that loads preferred); the mod's own abilities left out.</summary>
		public static Dictionary<string, ThingSource> OtherAbilities(string modRoot, out Dictionary<string, JSONNode> json)
		{
			Dictionary<string, ThingSource> sources = new Dictionary<string, ThingSource>(StringComparer.Ordinal);
			json = new Dictionary<string, JSONNode>(StringComparer.Ordinal);
			string root = Key(modRoot);
			if (root == null)
			{
				return sources;
			}
			HashSet<string> own = new HashSet<string>(AbilitiesOf(root).Keys, StringComparer.Ordinal);
			List<StudioMod> others = OtherMods.Of(root);
			foreach (StudioMod other in others.OrderBy(m => StateOf(m) == NeedState.On ? 1 : 0))
			{
				foreach (KeyValuePair<string, JSONNode> ability in AbilitiesOf(other.Root).Where(a => !own.Contains(a.Key)))
				{
					sources[ability.Key] = new ThingSource { ModId = other.Id, ModName = other.Name, ModRoot = other.Root, State = StateOf(other), Problem = other.Problem };
					json[ability.Key] = ability.Value;
				}
			}
			HashSet<string> there = new HashSet<string>(others.Select(m => m.Id), StringComparer.Ordinal);
			ModManifestDraft draft = ModManifestDraft.Read(root, out string _);
			HashSet<string> needed = new HashSet<string>((draft?.Dependencies ?? new List<ModNeed>()).Select(n => n.Id), StringComparer.Ordinal);
			foreach (NeedNote note in NeedRecord.Read(root).Needs.Where(n => needed.Contains(n.Id) && !there.Contains(n.Id)))
			{
				foreach (string use in note.Uses.Where(u => u.StartsWith(ModUseKinds.Ability + ":", StringComparison.Ordinal)))
				{
					string id = use.Substring(ModUseKinds.Ability.Length + 1);
					if (!own.Contains(id) && !sources.ContainsKey(id))
					{
						sources[id] = new ThingSource { ModId = note.Id, ModName = note.Name ?? note.Id, State = NeedState.Missing };
					}
				}
			}
			return sources;
		}

		/// <summary>Whether a mod of the folder loads: on, switched off, or there with a problem the game won't load it for.</summary>
		public static NeedState StateOf(StudioMod mod)
		{
			if (mod == null)
			{
				return NeedState.Missing;
			}
			if (!mod.Enabled)
			{
				return NeedState.Off;
			}
			return mod.Problem == null ? NeedState.On : NeedState.WontLoad;
		}

		/// <summary>A mod's abilities as its files write them (CharacterFiles.ModAbilityFiles), kept while its ability files are unchanged.</summary>
		private static Dictionary<string, JSONNode> AbilitiesOf(string modRoot)
		{
			string signature = string.Join("\n", ContentPackages.ModFoldersOnDisk(CharacterFiles.AbilitiesSystemFolder, modRoot).Where(Directory.Exists).SelectMany(f => Directory.GetFiles(f, "*.json", SearchOption.AllDirectories)).OrderBy(p => p, StringComparer.Ordinal).Select(p => p + "|" + new FileInfo(p).Length + "|" + System.IO.File.GetLastWriteTimeUtc(p).Ticks));
			string key = Key(modRoot);
			if (AbilityCache.TryGetValue(key, out (string signature, Dictionary<string, JSONNode> abilities) kept) && kept.signature == signature)
			{
				return kept.abilities;
			}
			Dictionary<string, JSONNode> abilities = CharacterFiles.ModAbilityFiles(modRoot);
			AbilityCache[key] = (signature, abilities);
			return abilities;
		}

		/// <summary>The mods of a mod's folder by id (the first of an id kept), the mod itself among them.</summary>
		private static Dictionary<string, StudioMod> FolderMods(string root)
		{
			Dictionary<string, StudioMod> mods = new Dictionary<string, StudioMod>(StringComparer.Ordinal);
			if (root == null)
			{
				return mods;
			}
			foreach (StudioMod mod in StudioMods.In(Path.GetDirectoryName(root)).Where(m => m.readable))
			{
				if (!mods.ContainsKey(mod.Id))
				{
					mods[mod.Id] = mod;
				}
			}
			return mods;
		}

		/// <summary>Changes a mod's record alone and writes it when it changed.</summary>
		private static void Edit(string modRoot, Action<NeedRecord> edit)
		{
			string root = Key(modRoot);
			if (root == null)
			{
				return;
			}
			NeedRecord record = NeedRecord.Read(root);
			string before = record.Text();
			edit(record);
			if (record.Text() != before)
			{
				Write(root, null, record.Empty ? "" : record.Text());
			}
		}

		/// <summary>Writes mod.json (null: as it is) and the record (null: as it is; empty: taken away) whole or not at all (ModChange); whether written.</summary>
		private static bool Write(string root, string manifest, string record)
		{
			string manifestPath = Path.Combine(root, StudioMods.ManifestFile);
			string recordPath = NeedRecord.PathOf(root);
			List<string> writes = new List<string>();
			List<string> deletes = new List<string>();
			if (manifest != null)
			{
				writes.Add(manifestPath);
			}
			if (record != null)
			{
				(record.Length > 0 ? writes : deletes).Add(recordPath);
			}
			if (record == "" && !System.IO.File.Exists(recordPath))
			{
				deletes.Remove(recordPath);
			}
			if (writes.Count == 0 && deletes.Count == 0)
			{
				return true;
			}
			bool was = keeping;
			keeping = true;
			try
			{
				ModChange.Run(writes, deletes, root, change =>
				{
					if (manifest != null)
					{
						change.Write(manifestPath, manifest);
					}
					if (record != null && record.Length > 0)
					{
						Directory.CreateDirectory(Path.GetDirectoryName(recordPath));
						change.Write(recordPath, record);
					}
					else if (deletes.Contains(recordPath))
					{
						change.Delete(recordPath);
					}
				});
				LiveSources.Touch(root, writes.Where(w => w == manifestPath));
				return true;
			}
			catch (Exception exception) when (exception is ModChangeBlocked || exception is ModChangeFailed || ModChange.IsFileProblem(exception))
			{
				Debug.LogWarning("STUDIO_NEEDS couldn't write the needs of " + root + ": " + ModChange.Said(exception, root));
				return false;
			}
			finally
			{
				keeping = was;
			}
		}

		/// <summary>A mod folder's key: its full path without a trailing separator, or null.</summary>
		private static string Key(string modRoot)
		{
			return string.IsNullOrWhiteSpace(modRoot) ? null : Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		}
	}
}
