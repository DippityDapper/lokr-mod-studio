using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.View.Metagame.Screens.Logic;
using Debug = UnityEngine.Debug;

namespace Lokr.Studio.Adventures
{
	/// <summary>What one headless run of an adventure did: its seed, how it ended (AdventureRun.End's name: Victory, Defeat, Stall, FightLimit, NextAdventure), its fights, where it stalled, the node it was last on, its log and the errors the game logged, a crash, and the time it took.</summary>
	[Serializable]
	public sealed class HeadlessRun
	{
		public int seed;

		public string end;

		public int fights;

		public string stall;

		public string lastNode;

		public List<string> log = new List<string>();

		public List<string> errors = new List<string>();

		/// <summary>Why it couldn't be played at all (an exception's message), or null.</summary>
		public string crash;

		public long wallMs;

		public float simulatedSeconds;
	}

	/// <summary>An adventure played headless in Mod Studio by the game's own run code, never a copy of it, as the kit's adventure sandbox and the game's AdventureRunTests do: a metagame of its own on a fresh profile (MetagameManager.Create, no save read or written), the game's default party (HeroRosterConfig.DefaultParty) on a new run (AdventureScenario.NewRun), played by AdventureRun.Play with the choices made at random by the seed (RandomRunDecisions) and every fight by the game's AI, until it ends or the fight limit; the content the mods folder's with the adventure's unsaved files (StudioContent), the fight's globals put aside for the run (FightGlobals) so the program's stage is never touched.</summary>
	public static class AdventureRuns
	{
		/// <summary>How many seeds Play it headless plays.</summary>
		public const int Seeds = 3;

		/// <summary>The fights a headless run stops after.</summary>
		public const int MostFights = 6;

		/// <summary>The game time a run's map may take between fights before it counts as stuck, in seconds.</summary>
		public const float MostMapSeconds = 600f;

		/// <summary>The bundles a run's map and fights need besides the program's (GameBundles): the battlefields, the scenes' objects and the sprite sheets.</summary>
		public static readonly string[] RunBundles = { "templates", "scenes", "spritesheets" };

		/// <summary>Plays an adventure of a content once for a seed (its first fights up to most), never throwing: a crash is said in the result.</summary>
		public static HeadlessRun Play(StudioContent content, string adventureId, int seed, int most = MostFights)
		{
			HeadlessRun run = new HeadlessRun { seed = seed };
			Stopwatch watch = Stopwatch.StartNew();
			bool fileAccess = SaveGameManager.disableFileAccess;
			try
			{
				GameBundles.Ensure();
				foreach (string bundle in RunBundles)
				{
					AssetBundleManager.LoadAssetBundle(bundle);
				}
				using (content.Use())
				using (FightGlobals.Isolate(seed))
				{
					SaveGameManager.disableFileAccess = true;
					MetagameManager metagame = FreshMetagame();
					using (MetagameManager.Use(metagame))
					{
						if (metagame.Player.AdventureManager.AdventuresConfig.Find(adventureId) == null)
						{
							run.crash = StudioText.Get("adventure.play.unknown", ("adventure", adventureId));
							return run;
						}
						AdventureScenario.NewRun(adventureId, HeroRosterConfig.DefaultParty(), seed);
						AdventureRun.Result result = AdventureRun.Play(adventureId, seed, new RandomRunDecisions(seed), maxFights: most, maxMapSeconds: MostMapSeconds, continueToNextAdventure: false);
						run.end = result.end.ToString();
						run.fights = result.fights;
						run.stall = result.stall;
						run.log = result.log.ToList();
						run.errors = result.errors.Distinct().ToList();
						run.simulatedSeconds = result.simulatedSeconds;
						run.lastNode = LastNode(result.log);
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				run.crash = exception.GetType().Name + ": " + exception.Message;
				Debug.LogWarning("STUDIO_ADVENTURE the headless run of " + adventureId + " (seed " + seed + ") stopped: " + exception);
			}
			finally
			{
				SaveGameManager.disableFileAccess = fileAccess;
				run.wallMs = watch.ElapsedMilliseconds;
			}
			Debug.Log("STUDIO_ADVENTURE headless " + adventureId + " seed " + seed + ": " + (run.crash ?? run.end + " after " + run.fights + " fight(s)") + " in " + run.wallMs + " ms");
			return run;
		}

		/// <summary>A metagame of its own on a fresh profile, read from the content in use (MetagameManager.Create: not made current, no save slot read; call with SaveGameManager.disableFileAccess on, so nothing is written).</summary>
		public static MetagameManager FreshMetagame()
		{
			SaveGame profile = SaveGame.CreateEmpty();
			profile.saveId = "mod-studio";
			profile.saveGuid = Guid.NewGuid().ToString();
			return MetagameManager.Create(profile);
		}

		/// <summary>The map node a run's log says it was last on (its last "MAP at" line), or null.</summary>
		public static string LastNode(IEnumerable<string> log)
		{
			const string At = "MAP at ";
			string line = (log ?? Enumerable.Empty<string>()).LastOrDefault(l => l.StartsWith(At, StringComparison.Ordinal));
			return line?.Substring(At.Length).Split(' ')[0];
		}
	}
}
