using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Metagame;
using Lokr.Studio.Adventures;
using Debug = UnityEngine.Debug;

namespace Lokr.Studio.Encounters
{
	/// <summary>What one headless fight of an encounter did: its seed, how it ended (EncounterFlow.Outcome's name: Victory, Defeat, LeftToMap, None), the game time it took, the cinematics and handlers it played, the rooms, where it stopped when it never ended, the last lines of its combat log, the errors the game logged, a crash, and the time it took.</summary>
	[Serializable]
	public sealed class FightRun
	{
		public int seed;

		public string outcome;

		public float simulatedSeconds;

		public List<string> cinematics = new List<string>();

		public List<string> played = new List<string>();

		public List<string> skipped = new List<string>();

		public string stall;

		public List<string> log = new List<string>();

		public List<string> errors = new List<string>();

		public string crash;

		public long wallMs;
	}

	/// <summary>An encounter played headless in Mod Studio by the game's own fight code, never a copy of it, as check-content plays one: an EncounterSession of its rooms (its stages after it) with the game's check party (FightContentCheck.EncounterParty, as many as its battlefield seats) on a metagame of its own (no save read or written), every side under the game's AI, in the mods folder's content with the encounter's unsaved files; and the game's checks of it (EncounterJsonLoader.Check at once, FightContentCheck.CheckDraft in full, a playthrough with it).</summary>
	public static class EncounterRuns
	{
		/// <summary>How many seeds Play it headless plays.</summary>
		public const int Seeds = AdventureRuns.Seeds;

		/// <summary>The game frames a headless fight may take (the game's check's).</summary>
		public const int MostTicks = 60 * 60 * 30;

		/// <summary>The party a fight of an encounter is played with: the game's check party, as many as its battlefield seats (at least one).</summary>
		public static List<string> Party(StudioContent content, string encounter)
		{
			int seats = 3;
			try
			{
				using (content.Use())
				{
					GameBundles.Ensure();
					AssetBundleManager.LoadAssetBundle(FightLoadouts.TemplatesBundle);
					seats = EncounterSession.Seats(encounter);
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ENCOUNTER the seats of " + encounter + " can't be read: " + exception.Message);
			}
			return FightContentCheck.EncounterParty.Take(Math.Max(1, seats)).ToList();
		}

		/// <summary>Plays an encounter of a content once for a seed (with the party given, else Party), never throwing: a crash is said in the result.</summary>
		public static FightRun Play(StudioContent content, string encounter, int seed, IEnumerable<string> party = null)
		{
			FightRun run = new FightRun { seed = seed };
			Stopwatch watch = Stopwatch.StartNew();
			bool fileAccess = SaveGameManager.disableFileAccess;
			List<string> members = party?.ToList() ?? Party(content, encounter);
			try
			{
				GameBundles.Ensure();
				foreach (string bundle in AdventureRuns.RunBundles)
				{
					AssetBundleManager.LoadAssetBundle(bundle);
				}
				using (content.Use())
				using (FightGlobals.Isolate(seed))
				{
					SaveGameManager.disableFileAccess = true;
					using (MetagameManager.Use(AdventureRuns.FreshMetagame()))
					{
						EncounterScenario.Result result = null;
						Ironhide.Legends.Model.Game.Fight.FightRoles roles = null;
						IReadOnlyList<string> fired = null;
						Exception crash = FightContentCheck.Capture(() =>
						{
							EncounterSession session = EncounterSession.Start(new[] { encounter }, members, seed);
							try
							{
								result = session.RunHeadless(MostTicks, stage =>
								{
									roles = stage.Roles;
									fired = stage.Encounter?.ScriptEvents?.Fired;
								});
							}
							finally
							{
								session.End();
							}
						}, out List<string> errors);
						run.errors = errors.Distinct().ToList();
						if (crash != null)
						{
							run.crash = FightContentCheck.CrashText(crash);
						}
						if (result != null)
						{
							run.outcome = result.outcome.ToString();
							run.simulatedSeconds = result.simulatedSeconds;
							run.cinematics = result.cinematics?.ToList() ?? new List<string>();
							run.stall = result.outcome == EncounterFlow.Outcome.None ? result.stall : null;
							run.log = (result.combatLog ?? "").Split('\n').Where(l => l.Trim().Length > 0).Reverse().Take(8).Reverse().ToList();
						}
						run.played = fired?.ToList() ?? new List<string>();
						run.skipped = roles?.Skipped?.ToList() ?? new List<string>();
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				run.crash = exception.GetType().Name + ": " + exception.Message;
				Debug.LogWarning("STUDIO_ENCOUNTER the headless fight of " + encounter + " (seed " + seed + ") stopped: " + exception);
			}
			finally
			{
				SaveGameManager.disableFileAccess = fileAccess;
				run.wallMs = watch.ElapsedMilliseconds;
			}
			Debug.Log("STUDIO_ENCOUNTER headless " + encounter + " seed " + seed + ": " + (run.crash ?? run.outcome + " after " + run.simulatedSeconds.ToString("F1") + " s") + " in " + run.wallMs + " ms");
			return run;
		}

		/// <summary>Whether a fight played to an end with no crash and nothing the game logged as an error.</summary>
		public static bool PlayedThrough(FightRun run)
		{
			return run != null && run.crash == null && run.errors.Count == 0 && run.outcome != null && run.outcome != EncounterFlow.Outcome.None.ToString();
		}

		/// <summary>A fight in words.</summary>
		public static string Words(FightRun run)
		{
			if (run.crash != null)
			{
				return StudioText.Get("encounters.play.crashed", ("seed", run.seed), ("why", run.crash));
			}
			string seconds = run.simulatedSeconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
			switch (run.outcome)
			{
				case "Victory": return StudioText.Get("encounters.play.won", ("seed", run.seed), ("seconds", seconds));
				case "Defeat": return StudioText.Get("encounters.play.lost", ("seed", run.seed), ("seconds", seconds));
				case "None": return StudioText.Get("encounters.play.stall", ("seed", run.seed), ("seconds", seconds));
				default: return StudioText.Get("encounters.play.ended", ("seed", run.seed), ("end", run.outcome ?? ""));
			}
		}

		/// <summary>What the game's loader finds in the file as it is now (EncounterJsonLoader.Check: keys, shapes and every step by CinematicJson's binding), in the content of the mods folder the fight's mod is in (so the mod's own music tracks, effects and C# are found), each with where it is; empty when the game loads it.</summary>
		public static List<string> QuickProblems(EncounterDraft draft)
		{
			try
			{
				StudioContent content = EncounterPickers.ContentOf(draft.ModRoot);
				using (content != null ? content.Use() : null)
				{
					return EncounterJsonLoader.Check(draft.AsGameReads());
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				return new List<string> { exception.Message };
			}
		}

		/// <summary>The game's full check of the encounter as it is now (FightContentCheck.CheckDraft: its file, a mod's own or its patch of a game encounter, and its battlefield, unsaved, built and fought once under the AI), on a metagame of its own; never throws.</summary>
		public static CheckReport FullCheck(EncounterDraft draft)
		{
			string modsRoot = Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar));
			bool fileAccess = SaveGameManager.disableFileAccess;
			try
			{
				GameBundles.Ensure();
				foreach (string bundle in AdventureRuns.RunBundles)
				{
					AssetBundleManager.LoadAssetBundle(bundle);
				}
				using (FightGlobals.Isolate(FightContentCheck.Seed))
				{
					SaveGameManager.disableFileAccess = true;
					using (MetagameManager.Use(AdventureRuns.FreshMetagame()))
					{
						return FightContentCheck.CheckDraft(modsRoot, draft.FilePath, draft.FileText(), draft.NewBoardPath, draft.NewBoard == null ? null : Characters.CharacterJson.Write(draft.NewBoard));
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				CheckReport report = new CheckReport { subject = "encounter " + draft.Id };
				report.Add(CheckSeverity.Error, "check", FightContentCheck.CrashText(exception));
				Debug.LogWarning("STUDIO_ENCOUNTER the check of " + draft.Id + " stopped: " + exception);
				return report;
			}
			finally
			{
				SaveGameManager.disableFileAccess = fileAccess;
			}
		}
	}
}
