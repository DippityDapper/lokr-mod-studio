using System.Collections;
using Ironhide.Legends.Controller.Game;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;

namespace Lokr.Studio
{
	/// <summary>An order of the player for its unit: use an ability on a unit or at a hex, walk to a hex, or end the turn.</summary>
	public sealed class FightOrder
	{
		/// <summary>The kinds of order, as codes.</summary>
		public const string UseOnUnit = "use_on_unit";

		public const string UseAtHex = "use_at_hex";

		public const string Walk = "walk";

		public const string EndTurn = "end_turn";

		public string kind;

		public string ability;

		public int target = -1;

		public BoardHex hex;

		/// <summary>A copy, to give again apart from it.</summary>
		public FightOrder Copy()
		{
			return new FightOrder { kind = kind, ability = ability, target = target, hex = hex };
		}
	}

	/// <summary>The player's side of a quick fight as the headless fight's party (IPartyTurns): the player's own unit waits for its order (Waiting, with no frames passing, so the fight goes on the same however long the player takes) and carries it out as the player's input does; the rest of the side (allies, summons, or every unit while the AI plays the player's side) is played by the game's AI deciding with a random of its own, as a player decides (AIPartyTurns), so only actions draw from the fight's.</summary>
	internal sealed class QuickFightParty : IPartyTurns
	{
		private readonly QuickFight fight;

		private readonly SeededRandom random;

		/// <summary>The party of a fight, its AI deciding from this seed.</summary>
		public QuickFightParty(QuickFight fight, int seed)
		{
			this.fight = fight;
			random = new SeededRandom(seed);
		}

		/// <summary>Whether the player's unit waits for an order.</summary>
		public bool Waiting { get; private set; }

		/// <summary>The unit waiting for an order, or null.</summary>
		public Unit WaitingUnit { get; private set; }

		/// <summary>The order given, until it is carried out.</summary>
		public FightOrder Pending { get; set; }

		/// <summary>Whether the rest of the side is played by the game's AI with the fight's own random, as the game's headless fight of an encounter plays its party (a fight on its battlefield), rather than one of its own.</summary>
		public bool SharedAI { get; set; }

		public void Starting()
		{
		}

		public IEnumerable Act(Unit unit, AIExperiment ai)
		{
			return Play(unit, ai);
		}

		private IEnumerable Play(Unit unit, AIExperiment ai)
		{
			while (Pending == null && fight.PlayerPlays(unit))
			{
				Waiting = true;
				WaitingUnit = unit;
				yield return null;
			}
			Waiting = false;
			WaitingUnit = null;
			FightOrder order = Pending;
			Pending = null;
			if (order == null)
			{
				foreach (object item in SharedAI ? ai.Check(unit) : ai.Check(unit, random))
				{
					yield return item;
				}
				yield break;
			}
			fight.Carry(unit, order);
		}
	}
}
