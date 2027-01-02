using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content.Quests;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using Ironhide.Legends.View.Metagame.Screens.Logic;
using Lokr.Studio.Adventures;
using Debug = UnityEngine.Debug;

namespace Lokr.Studio.Quests
{
	/// <summary>What the game's own code found in a quest: the rules' problems (QuestRules, the same the game reports at load and check-content says), and why the game's builder can't build it (QuestJsonLoader.Check), or null when it builds.</summary>
	public sealed class QuestChecking
	{
		public List<QuestRules.Problem> Problems = new List<QuestRules.Problem>();

		public string Build;

		/// <summary>Whether anything stops it working (a serious problem, or the builder refusing it).</summary>
		public bool Stops => Build != null || Problems.Any(p => p.serious);
	}

	/// <summary>A quest checked by the game's own code, never a copy of its rules: QuestRules on its JSON as the game would read it (the draft's, a game quest's with its patch laid over it), with the facts of a content (its C# hooks, reward types and reply subtypes as the game has them loaded, its encounters by the game's battlefield lookup), and the game's quest builder on it (QuestJsonLoader.Check, the quests it clones from built from the content's files).</summary>
	public static class QuestChecks
	{
		private static readonly Dictionary<string, bool> encounters = new Dictionary<string, bool>(StringComparer.Ordinal);

		private static StudioContent encountersOf;

		/// <summary>Checks a draft on a content (null: the game's alone); never throws (a check that stops is said as a builder's problem).</summary>
		public static QuestChecking Check(StudioContent content, QuestDraft draft)
		{
			QuestChecking checking = new QuestChecking();
			try
			{
				GameBundles.Ensure();
				AssetBundleManager.LoadAssetBundle("templates");
				StudioContent used = content ?? StudioContent.Load(null);
				if (encountersOf != used)
				{
					encounters.Clear();
					encountersOf = used;
				}
				using (used.Use())
				{
					JSONObject quest = draft.AsGameReads();
					checking.Problems = QuestRules.Check(quest, QuestRules.GameFacts(EncounterExists));
					checking.Build = QuestJsonLoader.Check(quest);
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_QUEST the checks of " + draft.Id + " stopped: " + exception);
				checking.Build = StudioText.Get("quest.checks.stopped", ("why", exception.Message));
			}
			return checking;
		}

		/// <summary>Whether an encounter has a battlefield, as the game looks one up (AdventureContentCheck.EncounterExists), kept for the content checked.</summary>
		private static bool EncounterExists(string id)
		{
			if (!encounters.TryGetValue(id, out bool exists))
			{
				try
				{
					exists = AdventureContentCheck.EncounterExists(id);
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_QUEST couldn't look encounter " + id + " up: " + exception.Message);
					exists = false;
				}
				encounters[id] = exists;
			}
			return exists;
		}

		/// <summary>Forgets the encounters looked up (after a save, the content read again).</summary>
		public static void Forget()
		{
			encounters.Clear();
			encountersOf = null;
		}
	}

	/// <summary>A quest played headless in Mod Studio by the game's own run code, as check-content's quest check plays one: a metagame of its own on a fresh profile, a new run of an adventure (the game's default party) whose start node's quest is replaced by this one (MapFlow.ReplaceQuest), played by AdventureRun.Play with the choices made at random by the seed and its fight by the game's AI, up to its first fight and the next node choice; the content the mods folder's with the quest's unsaved file (StudioContent).</summary>
	public static class QuestRuns
	{
		/// <summary>How many seeds Play it headless plays.</summary>
		public const int Seeds = AdventureRuns.Seeds;

		/// <summary>The adventure a quest is played in when no adventure offers it.</summary>
		public const string DefaultAdventure = "forest";

		/// <summary>The game time the map may take before a run counts as stuck, in seconds (check-content's).</summary>
		public const float MostMapSeconds = 300f;

		/// <summary>The adventure a quest is played in: the first (not the tutorial) whose quest assigner offers it in a content, else the forest.</summary>
		public static string AdventureOf(StudioContent content, string questId)
		{
			try
			{
				using (content.Use())
				{
					bool fileAccess = SaveGameManager.disableFileAccess;
					SaveGameManager.disableFileAccess = true;
					try
					{
						using (MetagameManager.Use(AdventureRuns.FreshMetagame()))
						{
							Ironhide.Legends.Model.Metagame.Adventures.AdventureDefinitionConfig config = MetagameManager.instance.Player.AdventureManager.AdventuresConfig;
							return AdventureContentCheck.AdventuresOffering(questId).FirstOrDefault(a => config.Find(a) != null && !config.IsTutorial(a)) ?? DefaultAdventure;
						}
					}
					finally
					{
						SaveGameManager.disableFileAccess = fileAccess;
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_QUEST couldn't find the adventures offering " + questId + ": " + exception.Message);
				return DefaultAdventure;
			}
		}

		/// <summary>Plays a quest of a content once for a seed in an adventure, never throwing: a crash, an unknown quest or adventure, or a quest with no onReach is said in the result.</summary>
		public static HeadlessRun Play(StudioContent content, string questId, string adventureId, int seed)
		{
			HeadlessRun run = new HeadlessRun { seed = seed };
			Stopwatch watch = Stopwatch.StartNew();
			bool fileAccess = SaveGameManager.disableFileAccess;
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
					MetagameManager metagame = AdventureRuns.FreshMetagame();
					using (MetagameManager.Use(metagame))
					{
						if (metagame.Player.AdventureManager.AdventuresConfig.Find(adventureId) == null)
						{
							run.crash = StudioText.Get("adventure.play.unknown", ("adventure", adventureId));
							return run;
						}
						MapQuestDefinition quest = metagame.MapManager.GetMapQuestDefinition(questId);
						if (quest == null)
						{
							run.crash = StudioText.Get("quest.play.unknown", ("quest", questId));
							return run;
						}
						if (quest.cinematics == null || !quest.cinematics.ContainsKey("onReach"))
						{
							run.crash = StudioText.Get("quest.play.no_reach", ("quest", questId));
							return run;
						}
						AdventureScenario.NewRun(adventureId, HeroRosterConfig.DefaultParty(), seed);
						MapGraph graph = AdventureScenario.Start(adventureId, seed);
						string startNode = metagame.Player.AdventureManager.AdventuresConfig.StartNodeOf(adventureId);
						MapQuestStatus start = metagame.MapManager.GetAllQuestStatuses().First(status => status.nodeId == startNode);
						new MapFlow(graph).ReplaceQuest(start, quest);
						AdventureRun.Result result = AdventureRun.Play(adventureId, seed, new RandomRunDecisions(seed), maxFights: 1, maxMapSeconds: MostMapSeconds, continueToNextAdventure: false, stopAtNodeChoice: true);
						run.end = result.end.ToString();
						run.fights = result.fights;
						run.stall = result.stall;
						run.log = result.log.ToList();
						run.errors = result.errors.Distinct().ToList();
						run.simulatedSeconds = result.simulatedSeconds;
						run.lastNode = AdventureRuns.LastNode(result.log);
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				run.crash = exception.GetType().Name + ": " + exception.Message;
				Debug.LogWarning("STUDIO_QUEST the headless run of " + questId + " in " + adventureId + " (seed " + seed + ") stopped: " + exception);
			}
			finally
			{
				SaveGameManager.disableFileAccess = fileAccess;
				run.wallMs = watch.ElapsedMilliseconds;
			}
			Debug.Log("STUDIO_QUEST headless " + questId + " in " + adventureId + " seed " + seed + ": " + (run.crash ?? run.end + " after " + run.fights + " fight(s)") + " in " + run.wallMs + " ms");
			return run;
		}

		/// <summary>Whether a run played the quest through: it reached the next node choice, or its fight and what follows it (won or lost), with no crash, stall or error the game logged.</summary>
		public static bool PlayedThrough(HeadlessRun run)
		{
			return run != null && run.crash == null && run.errors.Count == 0 && run.end != null && run.end != AdventureRun.End.Stall.ToString();
		}

		/// <summary>A run in words.</summary>
		public static string Words(HeadlessRun run)
		{
			if (run.crash != null)
			{
				return StudioText.Get("quest.play.crashed", ("seed", run.seed), ("why", run.crash));
			}
			switch (run.end)
			{
				case "NodeChoice": return run.fights == 0 ? StudioText.Get("quest.play.through_none", ("seed", run.seed)) : StudioText.Plural("quest.play.through", run.fights, ("seed", run.seed));
				case "FightLimit": return StudioText.Get("quest.play.fought", ("seed", run.seed));
				case "Victory": return StudioText.Get("quest.play.victory", ("seed", run.seed));
				case "NextAdventure": return StudioText.Get("quest.play.next", ("seed", run.seed));
				case "Defeat": return StudioText.Get("quest.play.defeat", ("seed", run.seed));
				case "Stall": return StudioText.Get("quest.play.stall", ("seed", run.seed), ("why", run.stall ?? ""));
				default: return StudioText.Get("quest.play.ended", ("seed", run.seed), ("end", run.end ?? ""));
			}
		}
	}
}
