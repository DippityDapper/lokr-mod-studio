using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Import
{
	/// <summary>One imported character or ability as the checks found it: its mod, id and name (a character's kind too), its problems (the workbench's or the ability screen's), or why it couldn't be read at all.</summary>
	public sealed class ImportChecked
	{
		/// <summary>Its mod's folder.</summary>
		public string ModRoot;

		/// <summary>Its id.</summary>
		public string Id;

		/// <summary>Its name in English, else its id.</summary>
		public string Name;

		/// <summary>A character's kind in words (hero or enemy).</summary>
		public string Kind;

		/// <summary>Why it couldn't be read, or null.</summary>
		public string Unreadable;

		/// <summary>A character's problems (CharacterChecks), errors first, its notes last (free pick slots left out).</summary>
		public readonly List<CharacterProblem> CharacterProblems = new List<CharacterProblem>();

		/// <summary>The stat names an ability was checked with (null: the game's own).</summary>
		public IReadOnlyCollection<string> Stats;

		/// <summary>An ability's problems (AbilityChecks).</summary>
		public readonly List<AbilityProblem> AbilityProblems = new List<AbilityProblem>();

		/// <summary>How many problems it has (a character's notes left out: something to know, not to fix).</summary>
		public int Problems => CharacterProblems.Count(p => p.Severity != ProblemSeverity.Note) + AbilityProblems.Count + (Unreadable != null ? 1 : 0);
	}

	/// <summary>The checks run on everything an import brought in: each character read as the workbench reads it (CharacterFiles) and checked as the workbench checks it (CharacterChecks, against the game), each ability read as the ability screen reads it (AbilityFiles) and checked (AbilityChecks), a step at a time; and an ability's own fix applied to its file.</summary>
	public static class ImportChecks
	{
		/// <summary>Checks every character and ability of a report's mods into the lists, a step at a time (each yielding once it worked ImportRun.StepMs), telling progress (0 to 1) and what it checks now: first the game reads the mods folder (its errors naming an imported mod, unit or ability go into the report's GameErrors), then each character and each ability (its stats known as the game's units' and those the mod's abilities set).</summary>
		public static IEnumerator Run(ImportReport report, List<ImportChecked> characters, List<ImportChecked> abilities, Action<float, string> progress)
		{
			int total = Math.Max(1, report.Mods.Sum(m => m.Characters.Count + m.Abilities.Count) + 1);
			int done = 0;
			progress?.Invoke(0f, StudioText.Get("import.doing.game"));
			yield return null;
			StudioContent content = null;
			string modsFolder = report.Mods.Select(m => Path.GetDirectoryName(m.Root)).FirstOrDefault();
			try
			{
				content = modsFolder == null ? null : StudioContent.Load(modsFolder);
				report.GameErrors.AddRange(Relevant(content?.Errors ?? new List<string>(), report));
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				report.Problems.Add(StudioText.Get("import.problem.game_read", ("why", exception.Message)));
			}
			done++;
			Stopwatch clock = Stopwatch.StartNew();
			foreach (ImportModResult mod in report.Mods)
			{
				HashSet<string> stats = null;
				try
				{
					stats = new HashSet<string>(Lokr.Studio.Abilities.Advanced.GameStats.Of(content), StringComparer.Ordinal);
					stats.UnionWith(Lokr.Studio.Abilities.Advanced.GameStats.SetIn(mod.Root));
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					UnityEngine.Debug.LogWarning("STUDIO_IMPORT the stat names couldn't be read: " + exception.Message);
					stats = null;
				}
				foreach (string id in mod.Characters)
				{
					progress?.Invoke(done / (float)total, StudioText.Get("import.doing.check", ("name", id)));
					characters.Add(Character(mod.Root, id));
					done++;
					if (clock.Elapsed.TotalMilliseconds > ImportRun.StepMs)
					{
						yield return null;
						clock.Restart();
					}
				}
				foreach (string id in mod.Abilities.Distinct())
				{
					progress?.Invoke(done / (float)total, StudioText.Get("import.doing.check", ("name", id)));
					abilities.Add(Ability(mod.Root, id, stats));
					done++;
					if (clock.Elapsed.TotalMilliseconds > ImportRun.StepMs)
					{
						yield return null;
						clock.Restart();
					}
				}
			}
			foreach (ImportModResult mod in report.Mods.Where(m => m.GotAdventures && content != null))
			{
				progress?.Invoke(0.95f, StudioText.Get("import.doing.adventures", ("mod", mod.Name)));
				yield return null;
				ImportModResult got = mod;
				mod.AdventureFindings.AddRange(Lokr.Studio.Adventures.ModAdventureChecks.Of(content, mod.Root, (kind, id) => Brought(got, kind, id)));
			}
			progress?.Invoke(1f, "");
		}

		/// <summary>Whether an import brought one of a mod's adventures, atlases, maps, quests, encounters or battlefields (a Lab encounter's battlefield has its encounter's name).</summary>
		private static bool Brought(ImportModResult mod, Lokr.Studio.Adventures.AdventureThing kind, string id)
		{
			switch (kind)
			{
				case Lokr.Studio.Adventures.AdventureThing.Adventure: return mod.Adventures.Contains(id);
				case Lokr.Studio.Adventures.AdventureThing.Atlas: return mod.Atlases.Contains(id);
				case Lokr.Studio.Adventures.AdventureThing.Map: return mod.Maps.Contains(id);
				case Lokr.Studio.Adventures.AdventureThing.Encounter:
				case Lokr.Studio.Adventures.AdventureThing.Battlefield: return mod.Encounters.Contains(id);
				default: return mod.Quests.Contains(id);
			}
		}

		/// <summary>The game's errors reading a mods folder that name one of the report's mods, units or abilities (the folder's other mods' own left out), each once.</summary>
		public static List<string> Relevant(IEnumerable<string> errors, ImportReport report)
		{
			List<string> names = report.Mods.SelectMany(m => m.Characters.Concat(m.Abilities).Concat(new[] { Path.GetFileName(m.Root) })).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
			return errors.Select(e => e.Split('\n')[0]).Where(e => names.Any(n => System.Text.RegularExpressions.Regex.IsMatch(e, "(?<![A-Za-z0-9_])" + System.Text.RegularExpressions.Regex.Escape(n) + "(?![A-Za-z0-9_])"))).Distinct().ToList();
		}

		/// <summary>A character of a mod read and checked as the workbench does (against the base game).</summary>
		public static ImportChecked Character(string modRoot, string id)
		{
			ImportChecked found = new ImportChecked { ModRoot = modRoot, Id = id, Name = id };
			try
			{
				ICharacterSource game = ContentCharacterSource.Game;
				CharacterDraft draft = CharacterFiles.Load(modRoot, id, game);
				if (draft == null)
				{
					found.Unreadable = StudioText.Get("import.report.unreadable");
					return found;
				}
				found.Name = string.IsNullOrWhiteSpace(draft.Name.InEnglish) ? id : draft.Name.InEnglish;
				found.Kind = CharacterWords.Kind(draft.Kind);
				found.CharacterProblems.AddRange(CharacterChecks.Of(draft, CharacterCheckContext.For(draft, game)).Where(p => p.Code != CharacterProblems.FreePickSlots));
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				found.Unreadable = exception.Message;
			}
			return found;
		}

		/// <summary>An ability of a mod read and checked as the ability screen does (stats: the stat names a unit can have; null: the game's own).</summary>
		public static ImportChecked Ability(string modRoot, string id, IReadOnlyCollection<string> stats = null)
		{
			ImportChecked found = new ImportChecked { ModRoot = modRoot, Id = id, Name = id, Stats = stats };
			Again(found);
			return found;
		}

		/// <summary>Reads and checks an ability again (after its fix), with the stat names it was checked with.</summary>
		public static void Again(ImportChecked ability)
		{
			ability.AbilityProblems.Clear();
			ability.Unreadable = null;
			try
			{
				AbilityDraft draft = AbilityFiles.Load(ability.ModRoot, ability.Id);
				if (draft == null)
				{
					ability.Unreadable = StudioText.Get("import.report.unreadable");
					return;
				}
				ability.Name = AbilityFiles.NameOf(ability.ModRoot, ability.Id, StudioText.English);
				ability.AbilityProblems.AddRange(AbilityChecks.Of(draft, null, null, ability.Stats));
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				ability.Unreadable = exception.Message;
			}
		}

		/// <summary>Applies an ability problem's own fix to its file (the ability screen's way of saving it); whether it was.</summary>
		public static bool FixAbility(string modRoot, string id, AbilityProblem problem)
		{
			AbilityDraft draft = AbilityFiles.Load(modRoot, id);
			if (draft == null || problem.Fixed == null)
			{
				return false;
			}
			OrderedJson fixedJson = problem.Fixed(draft.IsAdvanced ? draft.Original : AbilityJson.Write(draft));
			if (fixedJson == null)
			{
				return false;
			}
			try
			{
				AbilityFiles.Save(modRoot, AbilityJson.Read(id, fixedJson));
				return true;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is FormatException)
			{
				UnityEngine.Debug.LogWarning("STUDIO_IMPORT the fix of " + id + " wasn't saved: " + exception.Message);
				return false;
			}
		}
	}
}
