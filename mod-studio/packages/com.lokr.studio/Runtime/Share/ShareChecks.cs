using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Abilities;
using Lokr.Studio.Art;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Adventures;
using Lokr.Studio.Characters;
using Lokr.Studio.Checks;
using Lokr.Studio.Effects;
using Lokr.Studio.Import;
using Lokr.Studio.Maps;
using Lokr.Studio.Scripts;
using Lokr.Studio.Sounds;

namespace Lokr.Studio.Share
{
	/// <summary>Every check of every thing in a mod, as Share this mod runs them before making its zip, the same ones the screens show, on the mod's files as saved (what the zip holds): its needs kept first (ModNeeds.Keep, so mod.json is current), its mod.json as the game reads it with the folder's other mods (the mod page's problem card), its version and name; its needs (Needs: what it uses of another mod without needing it, needs missing, switched off or outside their range, updates not marked Checked, a hand-added need with no range); changes open in the program not saved yet; each character as the workbench and the import check it (CharacterChecks against the game: body, stats, abilities, hero's roster and portraits, sounds and words, unit fields) with its art file still there; each ability as its screen and the import check it (AbilityChecks), its C# actions (ScriptChecks), its sounds (SoundChecks) and its looks (an effect or projectile neither the game nor the mod has); the mod's C# compiled as the game does (ScriptCompile); the game's own checks (a GameCheckRun of every unit and ability, its duels played in slices) and what the game logged reading the mod; each of its sounds' files; the game's whole checks of its adventures, atlases, maps and quests and its quick checks of its encounters and battlefields (ModAdventureChecks); the case warnings (ShareCase). Run a slice at a time (Run) or all at once (All).</summary>
	public static class ShareChecks
	{
		/// <summary>The code of the game wouldn't load the mod (the mod page's problem card).</summary>
		public const string WontLoad = "wont_load";

		/// <summary>The code of a version the game can't read.</summary>
		public const string BadVersion = "bad_version";

		/// <summary>The code of a mod with no version.</summary>
		public const string NoVersion = "no_version";

		/// <summary>The code of a mod with no name of its own.</summary>
		public const string NoName = "no_name";

		/// <summary>The code of a version shared already (raise it).</summary>
		public const string SharedAlready = "shared_already";

		/// <summary>The code of changes open in the program not saved.</summary>
		public const string Unsaved = "unsaved";

		/// <summary>The code of a character or ability whose files can't be read.</summary>
		public const string Unreadable = "unreadable";

		/// <summary>The code of a character's art file no longer there.</summary>
		public const string ArtGone = "art_gone";

		/// <summary>The code of a look neither the game nor the mod has.</summary>
		public const string LookMissing = "look_missing";

		/// <summary>The code of the mod's C# not compiling at all.</summary>
		public const string ScriptsFailed = "scripts_failed";

		/// <summary>The code of a compiler message.</summary>
		public const string CompilerMessage = "script_message";

		/// <summary>The code of what the game logged reading the mod.</summary>
		public const string GameLogged = "game_logged";

		/// <summary>The code of a mod with nothing in it.</summary>
		public const string Empty = "empty";

		/// <summary>The code of another switched-on mod changing the same parts of the same items, loot tables, units or abilities.</summary>
		public const string ChangesToo = "changes_too";

		/// <summary>The code of what the game's adventure, atlas, map or quest checks found.</summary>
		public const string AdventureCheck = "adventure_check";

		/// <summary>The code of another switched-on mod replacing the same atlas, adventure, map or battlefield of the game's.</summary>
		public const string ReplacesToo = "replaces_too";

		/// <summary>The code of another mod the mod uses something of without needing it (taken out with Undo, or it needs the mod back).</summary>
		public const string NeedNotKept = "need_not_kept";

		/// <summary>The code of a need not in the mods folder.</summary>
		public const string NeedMissing = "need_missing";

		/// <summary>The code of a need switched off, or one the game won't load.</summary>
		public const string NeedOff = "need_off";

		/// <summary>The code of a need whose version is outside the range the mod names.</summary>
		public const string NeedOutside = "need_outside";

		/// <summary>The code of a need updated since it was last checked (ModNeeds.Updates, not marked Checked).</summary>
		public const string NeedUpdate = "need_update";

		/// <summary>The code of a need added by hand with no version range.</summary>
		public const string NeedNoRange = "need_no_range";

		/// <summary>The milliseconds of work a slice of the checks does before it yields (the game's own checks run in slices of this too).</summary>
		public const double SliceMs = 12;

		/// <summary>Runs every check on a mod into a report, a slice at a time (yielding after about sliceMs of work), telling progress (0 to 1) and what it checks now; the report sorted and Done at the end.</summary>
		public static IEnumerator Run(string modRoot, ShareReport report, Action<float, string> progress = null, double sliceMs = SliceMs)
		{
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			string modsRoot = Path.GetDirectoryName(root);
			report.ModRoot = root;
			progress?.Invoke(0f, StudioText.Get("share.doing.mod"));
			if (ModNeeds.Automatic)
			{
				ModNeeds.Keep(root);
			}
			StudioMod mod = StudioMods.In(modsRoot).FirstOrDefault(m => m.Root == root) ?? StudioMods.Read(root);
			report.ModId = mod?.Id ?? Path.GetFileName(root);
			report.ModName = mod?.Name ?? report.ModId;
			report.Version = mod?.Version ?? "";
			Settings(root, mod, report);
			Replacements(modsRoot, mod, report);
			Needs(root, report);
			UnsavedChanges(root, modsRoot, report);
			yield return null;
			ICharacterSource game = ContentCharacterSource.Game;
			List<string> characters = mod?.Characters?.ToList() ?? new List<string>();
			List<string> abilities = AbilityFiles.List(root).Select(a => a.id).Distinct().ToList();
			int total = characters.Count + abilities.Count + 4;
			int done = 1;
			Stopwatch clock = Stopwatch.StartNew();
			Dictionary<string, CharacterDraft> drafts = new Dictionary<string, CharacterDraft>(StringComparer.Ordinal);
			Dictionary<string, List<CharacterProblem>> own = new Dictionary<string, List<CharacterProblem>>(StringComparer.Ordinal);
			foreach (string id in characters)
			{
				progress?.Invoke(done / (float)total, StudioText.Get("share.doing.thing", ("name", id)));
				Character(root, id, game, report, drafts, own);
				done++;
				if (clock.Elapsed.TotalMilliseconds > sliceMs)
				{
					yield return null;
					clock.Restart();
				}
			}
			HashSet<string> stats = Stats(root);
			ScriptResult compiled = ScriptCompile.Sources(root).Count > 0 ? Compiled(root, report) : null;
			foreach (string id in abilities)
			{
				progress?.Invoke(done / (float)total, StudioText.Get("share.doing.thing", ("name", id)));
				Ability(root, id, stats, compiled, report);
				done++;
				if (clock.Elapsed.TotalMilliseconds > sliceMs)
				{
					yield return null;
					clock.Restart();
				}
			}
			Sounds(root, report);
			List<ModAdventureFinding> adventures = new List<ModAdventureFinding>();
			if (ModAdventureChecks.Things(root).Count > 0)
			{
				progress?.Invoke(done / (float)total, StudioText.Get("share.doing.adventures"));
				yield return null;
				adventures = Adventures(root, modsRoot, report);
			}
			progress?.Invoke(done / (float)total, StudioText.Get("share.doing.game"));
			yield return null;
			GameCheckRun run = new GameCheckRun(modsRoot, () => new Dictionary<string, string>(), drafts.Values.SelectMany(d => d.LevelIds).Distinct().ToList(), abilities.Select(a => (root, a)).ToList());
			try
			{
				float from = done / (float)total;
				int slices = 0;
				while (!run.Step(sliceMs))
				{
					slices++;
					progress?.Invoke(from + (1f - from) * 0.9f * (1f - 1f / (1f + slices / 40f)), StudioText.Get("share.doing.game"));
					yield return null;
				}
				Game(root, run, drafts, own, adventures, report);
			}
			finally
			{
				run.Dispose();
			}
			List<string> files = ShareZip.Files(root).kept;
			foreach (ShareFinding found in ShareCase.Find(root, files))
			{
				report.Add(found);
			}
			if (characters.Count == 0 && abilities.Count == 0 && files.Count(f => f != StudioMods.ManifestFile) == 0)
			{
				report.Add(new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Settings, Code = Empty, Text = StudioText.Get("share.problem.empty") });
			}
			report.Sort();
			report.Done = true;
			progress?.Invoke(1f, "");
		}

		/// <summary>Every check on a mod at once (tests, a picture run).</summary>
		public static ShareReport All(string modRoot)
		{
			ShareReport report = new ShareReport();
			IEnumerator run = Run(modRoot, report, null, 1000);
			while (run.MoveNext())
			{
			}
			return report;
		}

		/// <summary>The mod.json's findings: why the game wouldn't load it, a version it can't read or none, no name of its own, a version shared already.</summary>
		/// <summary>Warns of each other switched-on mod of the mods folder that replaces the game's atlas, or an adventure, map or battlefield of the game's, that this mod replaces too (the game's clash list, ModClashes).</summary>
		public static void Replacements(string modsRoot, StudioMod mod, ShareReport report)
		{
			if (mod == null)
			{
				return;
			}
			List<ClashMod> mods = StudioMods.In(modsRoot).Where(m => m.Enabled || m.Root == mod.Root).Select(m => ModClashes.Read(m.Root)).ToList();
			foreach (ContentClash clash in ModClashes.Find(mods).Where(c => c.Involves(mod.Id) && (c.kind == "atlasreplace" || c.kind == "adventure" && GameAdventures.Ids.Contains(c.thing) || c.kind == "map" && GameMaps.InBundle(c.thing) || c.kind == "battlefield" && StageBattlefield.GameBattlefields().Contains(c.thing, StringComparer.OrdinalIgnoreCase))))
			{
				string others = string.Join(", ", clash.mods.Where(id => id != mod.Id));
				string thing = clash.kind == "atlasreplace" ? StudioText.Get("share.replaces.atlas") : clash.thing;
				report.Add(new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Settings, Code = ReplacesToo, Text = StudioText.Get("share.problem.replaces_too", ("mod", others), ("thing", thing)) });
			}
			foreach (ContentClash clash in ModClashes.Find(mods).Where(c => c.Involves(mod.Id) && (c.how == ClashHow.SameValues || c.how == ClashHow.PatchLost) && (c.kind == "item" || c.kind == "loot" || c.kind == "unit" || c.kind == "ability")))
			{
				string others = string.Join(", ", clash.mods.Where(id => id != mod.Id));
				report.Add(new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Settings, Code = ChangesToo, Text = StudioText.Get("share.problem.changes_too", ("mod", others), ("thing", clash.thing)) });
			}
		}

		private static void Settings(string root, StudioMod mod, ShareReport report)
		{
			if (mod?.Problem != null)
			{
				report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Settings, Code = WontLoad, Text = StudioText.Get("share.problem.wont_load", ("why", StudioText.Sentence(mod.Problem))) });
			}
			string version = mod?.Version ?? "";
			string versionProblem = version.Length == 0 ? null : ModManifestDraft.VersionProblem(version);
			if (versionProblem != null)
			{
				report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Settings, Code = BadVersion, Text = versionProblem });
			}
			else if (version.Length == 0)
			{
				report.Add(new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Settings, Code = NoVersion, Text = StudioText.Get("share.problem.no_version") });
			}
			else if (ShareNotes.LastShared(root) == version)
			{
				report.Add(Shared(version));
			}
			ModManifestDraft manifest = ModManifestDraft.Read(root, out string _);
			if (manifest != null && string.IsNullOrWhiteSpace(manifest.Name))
			{
				report.Add(new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Settings, Code = NoName, Text = StudioText.Get("share.problem.no_name", ("id", report.ModId)) });
			}
		}

		/// <summary>The mod's needs as Share checks them, each with the way to the mod page's needs card: an error for each mod of the folder it uses something of (ModUses) without needing it (taken out with Undo, or one that needs it back); errors for a need not in the mods folder, switched off (or one the game won't load), or of a version outside its range; for each need updated since it was last checked (ModNeeds.Updates) a warning to try it and press Checked, an error when the new version is outside the range; a note for a need added by hand with no range, with the range ModNeeds.RangeFor gives its version.</summary>
		public static void Needs(string root, ShareReport report)
		{
			ModManifestDraft draft = ModManifestDraft.Read(root, out string _);
			if (draft == null)
			{
				return;
			}
			List<ModNeed> needs = draft.Dependencies;
			HashSet<string> needed = new HashSet<string>(needs.Select(n => n.Id), StringComparer.Ordinal);
			foreach (ModUsesOf used in ModUses.Of(root).Where(u => !needed.Contains(u.Mod.Id)))
			{
				string what = ModUses.WhatWords(used.Uses[0], used.Mod) + (used.Uses.Count > 1 ? " " + StudioText.Plural("share.problem.need_more", used.Uses.Count - 1) : "");
				report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Needs, Code = NeedNotKept, Id = used.Mod.Id, Name = used.Mod.Name, Text = StudioText.Get("share.problem.need_not_kept", ("mod", used.Mod.Name), ("what", what)) });
			}
			List<StudioMod> folder = OtherMods.Of(root);
			List<NeedUpdate> updates = ModNeeds.Updates(root);
			NeedRecord record = NeedRecord.Read(root);
			foreach (ModNeed need in needs)
			{
				StudioMod mod = folder.FirstOrDefault(m => m.Id == need.Id);
				string range = (need.Range ?? "").Trim();
				bool anyVersion = range.Length == 0 || range == "*";
				if (mod == null)
				{
					report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Needs, Code = NeedMissing, Id = need.Id, Name = need.Id, Text = StudioText.Get("share.problem.need_missing", ("id", need.Id)) });
					continue;
				}
				NeedState state = ModNeeds.StateOf(mod);
				if (state == NeedState.Off)
				{
					report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Needs, Code = NeedOff, Id = need.Id, Name = mod.Name, Text = StudioText.Get("share.problem.need_off", ("mod", mod.Name)) });
				}
				else if (state == NeedState.WontLoad)
				{
					report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Needs, Code = NeedOff, Id = need.Id, Name = mod.Name, Text = StudioText.Get("share.problem.need_wont_load", ("mod", mod.Name), ("why", StudioText.Sentence(mod.Problem))) });
				}
				NeedUpdate update = updates.FirstOrDefault(u => u.Id == need.Id);
				if (update != null)
				{
					report.Add(new ShareFinding { Level = update.Outside ? ShareLevel.Error : ShareLevel.Warning, Where = ShareWhere.Needs, Code = NeedUpdate, Id = need.Id, Name = mod.Name, Text = update.Outside ? StudioText.Get("share.problem.need_update_outside", ("mod", mod.Name), ("now", update.Now), ("range", ModNeeds.RangeWords(range))) : StudioText.Get("share.problem.need_update", ("mod", mod.Name), ("now", update.Now), ("checked", update.Checked)) });
				}
				else if (!anyVersion && Ironhide.Legends.Model.Content.ModVersions.IsRange(range) && Ironhide.Legends.Model.Content.ModVersions.Misfit(range, mod.Version) != null)
				{
					report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Needs, Code = NeedOutside, Id = need.Id, Name = mod.Name, Text = StudioText.Get("share.problem.need_outside", ("mod", mod.Name), ("version", mod.Version ?? ""), ("range", ModNeeds.RangeWords(range))) });
				}
				NeedNote note = record.Need(need.Id);
				string suggested = ModNeeds.RangeFor(mod.Version);
				if (anyVersion && (note == null || note.ByHand) && !string.IsNullOrEmpty(suggested))
				{
					report.Add(new ShareFinding { Level = ShareLevel.Note, Where = ShareWhere.Needs, Code = NeedNoRange, Id = need.Id, Name = mod.Name, Text = StudioText.Get("share.problem.need_no_range", ("mod", mod.Name), ("range", suggested)) });
				}
			}
		}

		/// <summary>The warning of a version shared already, saying the version to raise it to.</summary>
		public static ShareFinding Shared(string version)
		{
			return new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Settings, Code = SharedAlready, Text = StudioText.Get("share.problem.shared_already", ("version", version), ("next", ShareNotes.Next(version))) };
		}

		/// <summary>A warning for each file of the mod with changes open in the program not saved (the zip holds the files as saved).</summary>
		private static void UnsavedChanges(string root, string modsRoot, ShareReport report)
		{
			IReadOnlyDictionary<string, string> edits;
			try
			{
				edits = GameCheckRun.ProgramEdits(modsRoot);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARE the unsaved changes couldn't be asked for: " + exception.Message);
				return;
			}
			List<string> mine = edits.Keys.Where(p => Path.GetFullPath(p).StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)).Select(p => Path.GetFullPath(p).Substring(root.Length + 1).Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal).ToList();
			foreach (WorkbenchSession session in WorkbenchSession.Kept(root).Where(s => s.Unsaved))
			{
				report.Add(new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Character, Code = Unsaved, Id = session.Draft.Saved ? session.Draft.Id : null, Name = WorkbenchPage.NameOf(session), Text = StudioText.Get("share.problem.unsaved_character", ("name", WorkbenchPage.NameOf(session))) });
			}
			if (mine.Count > 0 && !WorkbenchSession.Kept(root).Any(s => s.Unsaved))
			{
				report.Add(new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Files, Code = Unsaved, Text = StudioText.Plural("share.problem.unsaved_files", mine.Count, ("files", StudioText.List(mine.Take(4)))) });
			}
		}

		/// <summary>A character's findings as the workbench and the import check it (its notes left out), and its art file gone; its draft and own problems kept for the game's findings.</summary>
		private static void Character(string root, string id, ICharacterSource game, ShareReport report, Dictionary<string, CharacterDraft> drafts, Dictionary<string, List<CharacterProblem>> own)
		{
			ImportChecked found = ImportChecks.Character(root, id);
			CharacterDraft draft = null;
			try
			{
				draft = found.Unreadable == null ? CharacterFiles.Load(root, id, game) : null;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				found.Unreadable = exception.Message;
			}
			if (found.Unreadable != null || draft == null)
			{
				report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Character, Code = Unreadable, Id = id, Name = id, Text = StudioText.Get("share.problem.unreadable", ("name", id), ("why", StudioText.Sentence(found.Unreadable ?? StudioText.Get("import.report.unreadable")))) });
				return;
			}
			drafts[id] = draft;
			own[id] = found.CharacterProblems;
			foreach (CharacterProblem problem in found.CharacterProblems.Where(p => p.Severity != ProblemSeverity.Note))
			{
				report.Add(OfCharacter(id, found.Name, problem));
			}
			Feet(root, id, found.Name, draft, report);
			string art = draft.Body?.Sources?.FirstOrDefault();
			if (ModPage.DrawnFromOwnArt(draft.Body) && !string.IsNullOrEmpty(art))
			{
				string full = Path.IsPathRooted(art) ? art : Path.Combine(root, art.Replace('/', Path.DirectorySeparatorChar));
				if (!File.Exists(full) && !Directory.Exists(full))
				{
					report.Add(new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Character, Code = ArtGone, Id = id, Name = found.Name, Part = Part(ProblemPlace.Body), Text = StudioText.Get("share.problem.art_gone", ("name", found.Name), ("path", art)) });
				}
			}
		}

		/// <summary>A flipbook body's standing frames whose feet are off the ground line, as the workbench's background check measures them (FlipbookFeet), with its fix (lining them up when drawn from art, else the Timing page).</summary>
		private static void Feet(string root, string id, string name, CharacterDraft draft, ShareReport report)
		{
			CharacterBody body = draft.Body;
			if (body == null || body.Kind != BodyKind.Flipbook || string.IsNullOrEmpty(body.Folder))
			{
				return;
			}
			string folder = Path.Combine(root, body.Folder.Replace('/', Path.DirectorySeparatorChar));
			FlipbookDetails flipbook = Directory.Exists(folder) ? FlipbookDetails.Read(folder) : null;
			List<FeetOff> off = flipbook == null ? new List<FeetOff>() : FlipbookFeet.Check(flipbook);
			if (off.Count == 0)
			{
				return;
			}
			CharacterProblem feet = new CharacterProblem { Code = CharacterProblems.FeetOff, Severity = ProblemSeverity.Warning, Place = ProblemPlace.Body };
			feet.Values["count"] = FlipbookFeet.Count(off).ToString(System.Globalization.CultureInfo.InvariantCulture);
			feet.Values["first"] = AnimationDetailsPage.FeetWords(off[0]);
			feet.Fix = body.Sources.Count > 0 ? CharacterProblems.FixFeet : CharacterProblems.FixTiming;
			report.Add(OfCharacter(id, name, feet));
		}

		/// <summary>A character's problem as a finding: its words, its part, the problem kept for its fix.</summary>
		private static ShareFinding OfCharacter(string id, string name, CharacterProblem problem)
		{
			return new ShareFinding
			{
				Level = problem.Severity == ProblemSeverity.Error ? ShareLevel.Error : ShareLevel.Warning,
				Where = ShareWhere.Character,
				Code = problem.Code,
				Id = id,
				Name = name,
				Part = Part(problem.Place),
				Problem = problem,
				Text = StudioText.Sentence(CharacterWords.Problem(problem))
			};
		}

		/// <summary>The part of the workbench a place is, in words.</summary>
		public static string Part(ProblemPlace place)
		{
			switch (place)
			{
				case ProblemPlace.Name: return StudioText.Get("share.part.name");
				case ProblemPlace.Body: return StudioText.Get("share.part.body");
				case ProblemPlace.Stats: return StudioText.Get("share.part.stats");
				case ProblemPlace.Abilities: return StudioText.Get("share.part.abilities");
				case ProblemPlace.Roster: return StudioText.Get("share.part.roster");
				case ProblemPlace.Portraits: return StudioText.Get("share.part.portraits");
				default: return StudioText.Get("share.part.lore");
			}
		}

		/// <summary>The stat names a unit can have (the game's and those the mod's abilities set), or null when they can't be read.</summary>
		private static HashSet<string> Stats(string root)
		{
			try
			{
				HashSet<string> stats = new HashSet<string>(GameStats.Of(null), StringComparer.Ordinal);
				stats.UnionWith(GameStats.SetIn(root));
				return stats;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARE the stat names couldn't be read: " + exception.Message);
				return null;
			}
		}

		/// <summary>An ability's findings as its screen and the import check it: its own checks, its C# actions', its sounds' and its looks'.</summary>
		private static void Ability(string root, string id, HashSet<string> stats, ScriptResult compiled, ShareReport report)
		{
			ImportChecked found = ImportChecks.Ability(root, id, stats);
			if (found.Unreadable != null)
			{
				report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Ability, Code = Unreadable, Id = id, Name = id, Text = StudioText.Get("share.problem.unreadable", ("name", id), ("why", StudioText.Sentence(found.Unreadable))) });
				return;
			}
			string name = found.Name ?? id;
			foreach (AbilityProblem problem in found.AbilityProblems)
			{
				report.Add(new ShareFinding { Level = problem.Level == ProblemLevel.Error ? ShareLevel.Error : ShareLevel.Warning, Where = ShareWhere.Ability, Code = problem.Code, Id = id, Name = name, Text = StudioText.Sentence(AbilityWords.Problem(problem)) });
			}
			AbilityDraft draft = AbilityFiles.Load(root, id);
			if (draft == null)
			{
				return;
			}
			if (compiled != null && draft.IsAdvanced)
			{
				foreach (AdvancedProblem problem in ScriptChecks.Of(draft.Original ?? AbilityJson.Write(draft), AdvancedFormat.Current, compiled))
				{
					report.Add(new ShareFinding { Level = problem.Level == ProblemLevel.Error ? ShareLevel.Error : ShareLevel.Warning, Where = ShareWhere.Ability, Code = problem.Code, Id = id, Name = name, Part = StudioText.Get("share.part.csharp"), Text = StudioText.Sentence(ScriptChecks.Words(problem)) });
				}
			}
			foreach (PanelProblem problem in SoundChecks.Of(root, draft).Where(p => !p.Note))
			{
				report.Add(new ShareFinding { Level = problem.Error ? ShareLevel.Error : ShareLevel.Warning, Where = ShareWhere.Ability, Code = problem.Code, Id = id, Name = name, Part = StudioText.Get("share.part.sounds"), Text = StudioText.Sentence(SoundWordsText.Problem(problem)) });
			}
			foreach (string status in StatusTexts.Missing(draft.Original ?? AbilityJson.Write(draft), key => AbilityFiles.Text(root, key, StudioText.English) ?? ContentCharacterSource.Game.Text(key, StudioText.English)))
			{
				report.Add(new ShareFinding { Level = ShareLevel.Warning, Where = ShareWhere.Ability, Code = StatusTexts.NoText, Id = id, Name = name, Part = StudioText.Get("share.part.status"), Text = StudioText.Sentence(StudioText.Get("ability_screen.problem.status_no_text", ("status", status))) });
			}
			foreach ((LookKind kind, string look) in new[] { (LookKind.Projectile, draft.Kind == AbilityKind.Shoot ? draft.Projectile : null), (LookKind.Effect, draft.CastEffect), (LookKind.Effect, draft.HitEffect) })
			{
				if (!string.IsNullOrEmpty(look) && !LookThere(root, kind, look))
				{
					report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Ability, Code = LookMissing, Id = id, Name = name, Part = StudioText.Get("share.part.look"), Text = kind == LookKind.Projectile ? StudioText.Get("ability_screen.problem.no_projectile", ("name", look)) : StudioText.Get("ability_screen.problem.no_effect", ("name", look)) });
				}
			}
		}

		/// <summary>Whether the game or the mod has a look of a kind and name.</summary>
		private static bool LookThere(string root, LookKind kind, string name)
		{
			if (LookFiles.List(root).Any(l => l.kind == kind && string.Equals(l.name, name, StringComparison.OrdinalIgnoreCase)) || ParticleFiles.List(root, ParticleFiles.ParticlesFolder).Any(f => string.Equals(f.name, name, StringComparison.OrdinalIgnoreCase)) || ParticleFiles.List(root, ParticleFiles.VariantsFolder).Any(f => string.Equals(f.name, name, StringComparison.OrdinalIgnoreCase)))
			{
				return true;
			}
			try
			{
				return kind == LookKind.Projectile ? GameLooks.IsGameProjectile(name) : GameLooks.Effects().Contains(name, StringComparer.OrdinalIgnoreCase);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARE the game's looks couldn't be read: " + exception.Message);
				return true;
			}
		}

		/// <summary>The mod's C# compiled as the game compiles it: a finding for each error and warning (at its file and line), or for not compiling at all; the result.</summary>
		private static ScriptResult Compiled(string root, ShareReport report)
		{
			ScriptResult result = ScriptCompile.Of(root);
			if (result == null)
			{
				return null;
			}
			if (result.Failed != null)
			{
				report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Script, Code = ScriptsFailed, Text = StudioText.Get("share.problem.scripts_failed", ("why", result.Failed)) });
			}
			foreach (ScriptMessage message in result.Messages.Where(m => m.Level == ScriptLevel.Error || m.Level == ScriptLevel.Warning))
			{
				report.Add(new ShareFinding
				{
					Level = message.Level == ScriptLevel.Error ? ShareLevel.Error : ShareLevel.Warning,
					Where = ShareWhere.Script,
					Code = CompilerMessage,
					Id = message.File,
					Name = message.File == null ? null : Path.GetFileName(message.File),
					File = message.File,
					Line = message.Line,
					Text = message.Level == ScriptLevel.Error ? StudioText.Get("share.problem.script_error", ("file", message.File ?? ""), ("line", message.Line), ("code", message.Code ?? ""), ("text", message.Text ?? "")) : StudioText.Get("share.problem.script_warning", ("file", message.File ?? ""), ("line", message.Line), ("code", message.Code ?? ""), ("text", message.Text ?? ""))
				});
			}
			return result;
		}

		/// <summary>Each of the mod's sounds' file and settings problems (its notes left out).</summary>
		private static void Sounds(string root, ShareReport report)
		{
			foreach (ModSoundGroup group in ModSoundGroups.In(root))
			{
				foreach (PanelProblem problem in SoundChecks.OfGroup(group).Where(p => !p.Note))
				{
					report.Add(new ShareFinding { Level = problem.Error ? ShareLevel.Error : ShareLevel.Warning, Where = ShareWhere.Sound, Code = problem.Code, Id = group.Name, Name = group.Name, Text = StudioText.Sentence(SoundWordsText.Problem(problem)) });
				}
			}
		}

		/// <summary>What the game's own checks find in the mod's adventures, atlases, maps, quests, encounters and battlefields as saved (ModAdventureChecks, on the mods folder's content), each a finding of its screen; the findings, so what the game logged saying the same isn't said twice.</summary>
		private static List<ModAdventureFinding> Adventures(string root, string modsRoot, ShareReport report)
		{
			List<ModAdventureFinding> found;
			try
			{
				found = ModAdventureChecks.Of(StudioContent.Load(modsRoot), root);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_SHARE the adventure checks couldn't run: " + exception.Message);
				found = new List<ModAdventureFinding> { new ModAdventureFinding { Kind = AdventureThing.Adventure, Error = true, Text = StudioText.Get("adventure.checks.stopped", ("why", exception.Message)) } };
			}
			foreach (ModAdventureFinding finding in found)
			{
				report.Add(new ShareFinding { Level = finding.Error ? ShareLevel.Error : ShareLevel.Warning, Where = WhereOf(finding.Kind), Code = AdventureCheck, Id = finding.Id, Name = finding.Id, Text = StudioText.Sentence(finding.Text) });
			}
			return found;
		}

		/// <summary>Where a finding of the game's adventure checks is shown.</summary>
		public static ShareWhere WhereOf(AdventureThing kind)
		{
			switch (kind)
			{
				case AdventureThing.Atlas: return ShareWhere.Atlas;
				case AdventureThing.Map: return ShareWhere.Map;
				case AdventureThing.Quest: return ShareWhere.Quest;
				case AdventureThing.Encounter: return ShareWhere.Encounter;
				case AdventureThing.Battlefield: return ShareWhere.Battlefield;
				default: return ShareWhere.Adventure;
			}
		}

		/// <summary>The game's own findings: a unit's go to its character as the workbench words them (what it says already left out), an ability's to the ability as its screen words them (a value nothing uses only for an ability beyond the sentence), and what the game logged reading the mod that names it but no unit or ability checked (nor the adventure checks said).</summary>
		private static void Game(string root, GameCheckRun run, Dictionary<string, CharacterDraft> drafts, Dictionary<string, List<CharacterProblem>> own, List<ModAdventureFinding> adventures, ShareReport report)
		{
			foreach (KeyValuePair<string, CharacterDraft> pair in drafts)
			{
				HashSet<string> levels = new HashSet<string>(pair.Value.LevelIds, StringComparer.Ordinal);
				List<GameFinding> findings = run.Findings.Where(f => f.Unit && levels.Contains(f.Subject)).ToList();
				string name = string.IsNullOrWhiteSpace(pair.Value.Name.InEnglish) ? pair.Key : pair.Value.Name.InEnglish;
				foreach (CharacterProblem problem in GameCheckProblems.Of(pair.Value, findings, own.TryGetValue(pair.Key, out List<CharacterProblem> said) ? said : new List<CharacterProblem>()))
				{
					report.Add(OfCharacter(pair.Key, name, problem));
				}
			}
			foreach (GameFinding finding in run.Findings.Where(f => !f.Unit && f.Severity != ProblemSeverity.Note))
			{
				AbilityDraft draft = AbilityFiles.Load(root, finding.Subject);
				if (finding.Code == GameFindings.UnusedValue && draft != null && !draft.IsAdvanced)
				{
					continue;
				}
				report.Add(new ShareFinding { Level = finding.Severity == ProblemSeverity.Error ? ShareLevel.Error : ShareLevel.Warning, Where = ShareWhere.Ability, Code = GameCheckWords.Prefix + finding.Code, Id = finding.Subject, Name = AbilityFiles.NameOf(root, finding.Subject, StudioText.Current.Code) ?? finding.Subject, Text = StudioText.Sentence(GameCheckWords.WithGameWords(finding)) });
			}
			string id = report.ModId;
			string folder = Path.GetFileName(root);
			foreach (string line in run.Logged.Select(l => l.Split('\n')[0].Trim()).Where(l => l.Length > 0).Distinct())
			{
				bool names = GameCheckRun.Names(line, id) || GameCheckRun.Names(line, folder);
				bool covered = run.Findings.Any(f => f.Text != null && f.Text.Contains(line)) || adventures.Any(f => f.Text != null && (f.Text.Contains(line) || line.Contains(f.Text)));
				if (names && !covered)
				{
					report.Add(new ShareFinding { Level = ShareLevel.Error, Where = ShareWhere.Files, Code = GameLogged, Text = StudioText.Get("share.problem.game_logged", ("said", line)) });
				}
			}
		}
	}
}
