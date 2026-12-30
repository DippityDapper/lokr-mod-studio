using System;
using System.Collections.Generic;
using Ironhide.IronJSON;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The link's reading of the game's context and action events: Context (where the game is and what is open and chosen there; for an old game that sends only state, made from its state), the fight's actions as they happen (Actions, the last MostActions kept for the fight going on, with the swaps that ended a unit's turn), and, for a game that sends context but no longer state, State kept from the context.</summary>
	public sealed partial class GameLink
	{
		/// <summary>How many of the fight's actions the link keeps (the oldest let go).</summary>
		public const int MostActions = 200;

		private static readonly GameAction[] NoActions = new GameAction[0];

		private readonly List<GameAction> actions = new List<GameAction>();

		private readonly Dictionary<string, string> unitNames = new Dictionary<string, string>(StringComparer.Ordinal);

		private readonly HashSet<string> swapsEndedTurns = new HashSet<string>(StringComparer.Ordinal);

		private int swapsConnection;

		private int unitNamesConnection;

		private GameContext context;

		private int contextConnection;

		private int stateConnection;

		private int actionsConnection;

		/// <summary>How many fights the game said started (fightStarted) since the link was made, so what was said about one fight is told from what a later one says.</summary>
		public int FightNumber { get; private set; }

		/// <summary>How the last fight ended, as its fightEnded told (once its end was decided, before its closing cinematic), with the fight it ended (FightNumber then); null before any.</summary>
		public FightEnd LastEnd { get; private set; }

		/// <summary>Where the game is and what is open and chosen there, as its last context event told; made from State for a game that sends no context; GameContext.None while no game is connected.</summary>
		public GameContext Context
		{
			get
			{
				if (!Connected)
				{
					return GameContext.None;
				}
				return SendsContext ? context : GameContext.FromState(State);
			}
		}

		/// <summary>Whether the connected game sends context events (else its Context is made from its state).</summary>
		public bool SendsContext => Connected && context != null && contextConnection == shown;

		/// <summary>The fight's actions as they happened, oldest first (the last MostActions); none while no game is connected or before the fight's first.</summary>
		public IReadOnlyList<GameAction> Actions => Connected && actionsConnection == shown ? (IReadOnlyList<GameAction>)actions : NoActions;

		/// <summary>The fight's units by name as the context last showed each (GameWords.UnitName: "Wulf 3"), by runtime id, kept for the fight after a unit leaves it (swapped out, removed), so what it did earlier is still told by its name; let go when a new fight starts.</summary>
		public IReadOnlyDictionary<string, string> UnitNames => Connected && unitNamesConnection == shown ? (IReadOnlyDictionary<string, string>)unitNames : NoNames;

		private static readonly Dictionary<string, string> NoNames = new Dictionary<string, string>();

		/// <summary>Whether a swap Mod Studio asked in the fight going on ended the turn of this unit (its runtime id) to take it out (Swap, EndedTurn).</summary>
		public bool SwapEndedTurnOf(string unit)
		{
			return unit != null && Connected && swapsConnection == shown && swapsEndedTurns.Contains(unit);
		}

		/// <summary>Keeps that a swap ended the turn of a unit (its runtime id) to take it out, for the fight going on.</summary>
		internal void NoteSwapEndedTurn(string unit)
		{
			if (swapsConnection != shown)
			{
				swapsEndedTurns.Clear();
				swapsConnection = shown;
			}
			swapsEndedTurns.Add(unit);
		}

		/// <summary>Raised when Context changes: a context event that says something new, or for a game that sends no context a change of its state.</summary>
		public event Action ContextChanged;

		/// <summary>Raised for each action the game reports, after it is kept in Actions.</summary>
		public event Action<GameAction> ActionHappened;

		/// <summary>A context event: kept when it says something new (and, while the game has sent no state on this connection, the state it implies taken as State), ContextChanged raised.</summary>
		private void ReadContext(JSONNode message)
		{
			GameContext read = GameContext.From(message);
			if (SendsContext && read.Text == context.Text)
			{
				return;
			}
			context = read;
			contextConnection = shown;
			RememberNames(read);
			if (stateConnection != shown)
			{
				GameState implied = GameState.From(read.AsState(), State);
				if (!implied.Same(State))
				{
					State = implied;
					Raise(StateChanged);
				}
			}
			Raise(ContextChanged);
		}

		/// <summary>A state event was read on the connection shown: from now on State follows the game's state events, not its context.</summary>
		private void StateRead(bool changed)
		{
			stateConnection = shown;
			if (changed && !SendsContext)
			{
				Raise(ContextChanged);
			}
		}

		/// <summary>An action event: kept (the oldest let go past MostActions), ActionHappened raised.</summary>
		private void ReadAction(JSONNode message)
		{
			if (actionsConnection != shown)
			{
				actions.Clear();
				actionsConnection = shown;
			}
			GameAction action = GameAction.From(message);
			actions.Add(action);
			if (actions.Count > MostActions)
			{
				actions.RemoveRange(0, actions.Count - MostActions);
			}
			Raise(ActionHappened, action);
		}

		/// <summary>A new fight started: the last one's actions and units' names let go, counted.</summary>
		private void NewFight()
		{
			actions.Clear();
			actionsConnection = shown;
			unitNames.Clear();
			unitNamesConnection = shown;
			swapsEndedTurns.Clear();
			swapsConnection = shown;
			FightNumber++;
		}

		/// <summary>Keeps the name the context gives each unit of the fight (another connection's let go first).</summary>
		private void RememberNames(GameContext read)
		{
			if (unitNamesConnection != shown)
			{
				unitNames.Clear();
				unitNamesConnection = shown;
			}
			if (read.Fight == null)
			{
				return;
			}
			foreach (FightUnit unit in read.Fight.Units)
			{
				if (unit.Unit != null)
				{
					unitNames[unit.Unit] = GameWords.UnitName(read, unit.Unit);
				}
			}
		}

		/// <summary>A fight's end decided (fightEnded): kept as LastEnd for the fight going on.</summary>
		private void ReadFightEnd(JSONNode message)
		{
			LastEnd = new FightEnd { Encounter = GameState.Text(message["encounter"]), Result = GameState.Text(message["result"]), TestFight = message["testFight"].AsBool, Fight = FightNumber };
		}

		/// <summary>Calls each handler of an event with the action, logging the exception of any.</summary>
		private static void Raise(Action<GameAction> handlers, GameAction action)
		{
			if (handlers == null)
			{
				return;
			}
			foreach (Delegate handler in handlers.GetInvocationList())
			{
				try
				{
					((Action<GameAction>)handler)(action);
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		}
	}

	/// <summary>How a fight ended, as the game's fightEnded told it: its encounter, its result (victory, defeat, leftToMap, stopped), whether it was a test fight, and the fight it was (GameLink.FightNumber when it came).</summary>
	public sealed class FightEnd
	{
		/// <summary>The encounter, or null when not told.</summary>
		public string Encounter;

		/// <summary>Its result: victory, defeat, leftToMap or stopped.</summary>
		public string Result;

		/// <summary>Whether it was a test fight.</summary>
		public bool TestFight;

		/// <summary>The fight it ended, as GameLink.FightNumber counted it.</summary>
		public int Fight;
	}
}
