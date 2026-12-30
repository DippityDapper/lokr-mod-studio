using System;
using System.Collections.Generic;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Achievements;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.Model.Metagame.Arena;
using Ironhide.Legends.Model.Metagame.Dialogs;
using Ironhide.Legends.Model.Metagame.Encounters;
using Ironhide.Legends.Model.Metagame.Heroes;
using Ironhide.Legends.Model.Metagame.Inventory;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using Ironhide.Legends.Model.Metagame.Morgue;
using Ironhide.Legends.Model.RandomProviders;

namespace Lokr.Studio
{
	/// <summary>The game around a cast in the program (as the kit's StandaloneMetagame, in a runtime assembly): no save, no upgrades, no arena or adventure, no achievements or run statistics, an empty roster, the game's hero and dialog managers, a seeded random source and the fight's clock; what a cast doesn't use throws, naming itself.</summary>
	public sealed class RulesMetagame : IMetagame, IPlayerManagers, IUpgradeManagerRead
	{
		private readonly NoEncounter none = new NoEncounter();

		private IEncounterManager session;

		private DialogManager dialogManager;

		private HeroManager heroManager;

		/// <summary>A metagame whose random source starts from this seed.</summary>
		public RulesMetagame(int seed)
		{
			Random = new SeededRandom(seed);
		}

		/// <summary>Makes this the metagame the game's code sees until the returned scope is disposed, then the one before it again.</summary>
		public IDisposable Use()
		{
			return new Scope(this);
		}

		private static NotSupportedException Missing(string member)
		{
			return new NotSupportedException("A cast in the program used the metagame's " + member + ", which its metagame doesn't have.");
		}

		public IEncounterManager EncounterManager => session ?? none;

		public EncounterManager MetagameEncounterManager => throw Missing("MetagameEncounterManager");

		public void UseEncounterSession(IEncounterManager encounterSession)
		{
			session = encounterSession;
		}

		public ISimRandom Random { get; }

		/// <summary>None: a cast is no run, so it records no choices.</summary>
		public IChoiceLog Choices => null;

		/// <summary>The fight's clock once a cast's fight runs (Cast sets it), the game's clock before.</summary>
		public ISimClock Clock { get; set; } = UnityClock.Instance;

		public IDialogManager DialogManager => dialogManager ?? (dialogManager = new DialogManager { loader = new DialogHelperLoader() });

		public IMorgueFights MorgueManager => NothingRecorded.Instance;

		public IInventoryChecks InventoryManager => throw Missing("InventoryManager");

		public IGuildManager GuildManager => throw Missing("GuildManager");

		public IHeroManager HeroManager => heroManager ?? (heroManager = new HeroManager { upgradeManager = this });

		public IArenaCombat ArenaManager => NoArena.Instance;

		public IQuestFights MapManager => throw Missing("MapManager");

		public IPlayerManagers Player => this;

		public IHeroRosterRun HeroRosterManager => NoRoster.Instance;

		public IUpgradeManagerRead UpgradeManager => this;

		public IAchievementProgress AchievementManager => NothingRecorded.Instance;

		public IAdventureRun AdventureManager => NoAdventure.Instance;

		public UpgradeDefinitionConfig UpgradeDefinitionConfig => throw Missing("Player.UpgradeManager.UpgradeDefinitionConfig");

		public int StarsAvailable => 0;

		public int StarsGained => 0;

		public bool IsEnabled(string id, bool inRun)
		{
			return false;
		}

		public int CategoryLevel(int category, bool inRun)
		{
			return 0;
		}

		public List<UpgradeDefinition> UpgradesAffecting(UnitDefinition unitDefinition)
		{
			return null;
		}

		/// <summary>Puts the metagame the game's code saw before back when disposed.</summary>
		private sealed class Scope : IDisposable
		{
			private readonly Func<IMetagame> before;

			private bool done;

			public Scope(RulesMetagame metagame)
			{
				before = MetagameSession.Provider;
				MetagameSession.Provider = () => metagame;
			}

			public void Dispose()
			{
				if (!done)
				{
					MetagameSession.Provider = before;
					done = true;
				}
			}
		}

		/// <summary>No encounter: the default logic only (no encounter script, an empty context), so nothing queues cinematics.</summary>
		private sealed class NoEncounter : IEncounterManager
		{
			private EncounterLogic logic;

			public EncounterLogic EncounterLogic => logic;

			public AbilityContext RoomContext => throw Missing("EncounterManager.RoomContext (no encounter)");

			public bool IsInQuest => false;

			public MapQuestStatus QuestStatus => null;

			public bool CanAbandonCombat => false;

			public RandomProvider Random => throw Missing("EncounterManager.Random (no encounter)");

			public void StartEncounters()
			{
				throw Missing("EncounterManager.StartEncounters (no encounter)");
			}

			public List<Unit> GetPartyUnits()
			{
				throw Missing("EncounterManager.GetPartyUnits (no encounter)");
			}

			public void LoadEncounterLogic(string encounter)
			{
				if (encounter != EncounterSession.DefaultLogic)
				{
					throw Missing("EncounterManager.LoadEncounterLogic (no encounter)");
				}
				logic = new EncounterHelper().LoadEncounterLogic(encounter, EncounterSession.DefaultLogic);
			}

			public List<string> GetEncounterRooms()
			{
				throw Missing("EncounterManager.GetEncounterRooms (no encounter)");
			}

			public string GetEncounterId()
			{
				return null;
			}

			public void AdventureSummaryIncrement(string id, int increment)
			{
			}

			public void FinishedStartEncounter()
			{
			}

			public void RegisterFightResult(FightResult result)
			{
			}

			public bool HandlesExit(EncounterFlow.Outcome outcome)
			{
				return true;
			}
		}

		/// <summary>No arena: a cast is never an arena combat.</summary>
		private sealed class NoArena : IArenaCombat
		{
			public static readonly NoArena Instance = new NoArena();

			public bool IsInArena => false;

			public string Combat => null;

			public MapQuestStatus QuestStatus => null;

			public RandomProvider CombatRandom => throw Missing("ArenaManager.CombatRandom (no arena)");

			public List<ArenaDiversifier> ActiveDiversifiersConfigs => new List<ArenaDiversifier>();

			public void AdventureSummaryIncrement(string id, int increment)
			{
			}

			public List<UnitDefinition> GetPartyUnits()
			{
				throw Missing("ArenaManager.GetPartyUnits (no arena)");
			}

			public void StartedCombat()
			{
			}

			public void FinishedStartedCombat()
			{
			}

			public bool IsDiversifierActive(string diversifierId)
			{
				return false;
			}

			public void ClearArena()
			{
			}
		}

		/// <summary>An empty roster: no party, no skill variant locked.</summary>
		private sealed class NoRoster : IHeroRosterRun
		{
			public static readonly NoRoster Instance = new NoRoster();

			public List<string> Party => new List<string>();

			public bool IsSkillVariantLockedInRun(string heroId, int skillIndex, int skillVariant)
			{
				return false;
			}
		}

		/// <summary>No adventure: not the arena, not the tutorial.</summary>
		private sealed class NoAdventure : IAdventureRun
		{
			public static readonly NoAdventure Instance = new NoAdventure();

			public bool IsPlayingArena => false;

			public bool IsCurrentRunTutorial()
			{
				return false;
			}
		}

		/// <summary>Drops fight reports and achievement progress.</summary>
		private sealed class NothingRecorded : IMorgueFights, IAchievementProgress
		{
			public static readonly NothingRecorded Instance = new NothingRecorded();

			public void ReportStartedFight(MapQuestStatus runtimeQuestStatus)
			{
			}

			public void ReportEndedFight(MapQuestStatus runtimeQuestStatus)
			{
			}

			public bool IncrementProgress(string id, int progress)
			{
				return false;
			}

			public bool IncrementProgress(string id, int index, int progress)
			{
				return false;
			}

			public void ClearProgress(string id)
			{
			}

			public void ClearCurrentsForScope(AchievementScope scope)
			{
			}
		}
	}
}
