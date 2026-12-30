using System.Collections.Generic;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Legends.Model.Metagame.Encounters;
using Ironhide.Legends.Model.Metagame.Map.Quests;
using Ironhide.Legends.Model.RandomProviders;

namespace Lokr.Studio
{
	/// <summary>The encounter a quick fight stands in (as the metagame's encounter manager, RulesMetagame.UseEncounterSession): no battlefield, quest or script, the game's default fight rules (EncounterSession.DefaultLogic), a room context of its own and a seeded random, the fight's end left in the fight.</summary>
	public sealed class QuickFightEncounter : IEncounterManager
	{
		/// <summary>The id it gives itself, never a game encounter's.</summary>
		public const string Id = "STUDIO-QUICKFIGHT";

		private readonly MapQuestStatus status = MapQuestStatus.Create(Id, Id);

		private readonly int seed;

		private EncounterLogic logic;

		private AbilityContext roomContext = new AbilityContext();

		private RandomProvider random;

		/// <summary>An encounter whose random starts from this seed.</summary>
		public QuickFightEncounter(int seed)
		{
			this.seed = seed;
			random = new SystemRandomProvider(seed);
		}

		public EncounterLogic EncounterLogic => logic;

		public AbilityContext RoomContext => roomContext;

		/// <summary>True, as an encounter session plays battlefields.</summary>
		public bool IsInQuest => true;

		public MapQuestStatus QuestStatus => status;

		public bool CanAbandonCombat => false;

		public RandomProvider Random => random;

		public void StartEncounters()
		{
			random = new SystemRandomProvider(seed);
			roomContext = new AbilityContext();
		}

		/// <summary>None: the fight's units are put on the board by the fight itself.</summary>
		public List<Unit> GetPartyUnits()
		{
			return new List<Unit>();
		}

		/// <summary>The default fight rules, whatever is asked for, with the room context.</summary>
		public void LoadEncounterLogic(string encounter)
		{
			logic = new EncounterHelper().LoadEncounterLogic(EncounterSession.DefaultLogic, EncounterSession.DefaultLogic);
			logic.roomContext = roomContext;
		}

		public List<string> GetEncounterRooms()
		{
			return new List<string>();
		}

		public string GetEncounterId()
		{
			return Id;
		}

		public void AdventureSummaryIncrement(string id, int increment)
		{
		}

		public void FinishedStartEncounter()
		{
		}

		public void RegisterFightResult(Ironhide.Legends.Model.Metagame.Map.FightResult result)
		{
		}

		/// <summary>Always: the fight stays where it is.</summary>
		public bool HandlesExit(EncounterFlow.Outcome outcome)
		{
			return true;
		}
	}
}
