using System;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>Leaving a test fight (the protocol's leave): whether the game is in one (going on, or over with its result still shown), the request that leaves it (back to the title, the save read again), and doing something only once it is left (a profile switch, a run's controls); the game's own end panel over a test fight that is over (Restart, Exit: the testFightEnd layer while it shows, the testFightEnd event once pressed).</summary>
	public sealed partial class GameLink
	{
		/// <summary>The request that leaves a test fight.</summary>
		public const string LeaveRequest = "leave";

		/// <summary>The event the game sends when its test fight's end panel was pressed (Restart or Exit).</summary>
		public const string TestFightEndEvent = "testFightEnd";

		/// <summary>What the player last pressed on the game's end panel of a test fight, with the fight it was then; null before any.</summary>
		public TestFightChoice LastTestFightChoice { get; private set; }

		/// <summary>Raised when the game says its test fight's end panel was pressed: Restart (the fight started again with a new seed) or Exit (left for the atlas or the title).</summary>
		public event Action<TestFightChoice> TestFightChosen;

		/// <summary>Whether the game shows its end panel over the test fight (the context's testFightEnd layer: a game since 2027-01-01; an older one shows none).</summary>
		public bool TestFightEndShows => InTestFight && Context.Layers.Any(l => l.Kind == GameLayerKinds.TestFightEnd);

		/// <summary>Whether the game is in a test fight that leave ends: going on, over with its result shown, or on the screen after it (as its context says, else its state).</summary>
		public bool InTestFight
		{
			get
			{
				if (!Connected)
				{
					return false;
				}
				GameContext context = Context;
				bool place = context.Place == GameState.Fight || context.Place == GameState.AfterFight;
				if (place && context.Fight != null && context.Fight.TestFight)
				{
					return true;
				}
				return State.TestFight && (State.Place == GameState.Fight || State.Place == GameState.AfterFight);
			}
		}

		/// <summary>Whether the test fight's end is decided (won, lost, left), so leaving it is what is left to do.</summary>
		public bool TestFightOver => InTestFight && (Context.Place == GameState.AfterFight || (Context.Fight != null && Context.Fight.Over) || (LastEnd != null && LastEnd.Fight == FightNumber && LastEnd.TestFight));

		/// <summary>Asks the game to leave the test fight (leave): it goes back to its title screen and reads its save again.</summary>
		public int Leave(Action<GameReply> answered)
		{
			return Send(LeaveRequest, null, answered);
		}

		/// <summary>Does then once no test fight is going on: at once when none is, else after the game left it (leave); when it won't leave, refused gets its answer and then isn't done.</summary>
		public void LeavingFirst(Action then, Action<GameReply> refused)
		{
			if (!InTestFight)
			{
				then?.Invoke();
				return;
			}
			Leave(reply =>
			{
				if (reply.Ok)
				{
					then?.Invoke();
				}
				else
				{
					refused?.Invoke(reply);
				}
			});
		}

		/// <summary>The game's end panel was pressed (testFightEnd): kept as LastTestFightChoice and told (TestFightChosen).</summary>
		private void ReadTestFightChoice(JSONNode message)
		{
			TestFightChoice choice = TestFightChoice.From(message, FightNumber);
			LastTestFightChoice = choice;
			if (TestFightChosen == null)
			{
				return;
			}
			foreach (Delegate handler in TestFightChosen.GetInvocationList())
			{
				try
				{
					((Action<TestFightChoice>)handler)(choice);
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogException(exception);
				}
			}
		}

		/// <summary>What leave's answer says, in words: left (the game going back to its title screen), or why not.</summary>
		public static string LeftWords(GameReply reply)
		{
			if (reply == null)
			{
				return "";
			}
			return reply.Ok ? StudioText.Get("game.leave.done") : StudioText.Get("game.leave.cant", ("why", GameReasons.Words(reply)));
		}
	}

	/// <summary>What the player pressed on the game's end panel of a test fight, as its testFightEnd event told: Restart (the seed the fight started again with) or Exit (where it goes: the atlas or the title), the fight's result, and the fight it was (GameLink.FightNumber when it came).</summary>
	public sealed class TestFightChoice
	{
		/// <summary>Restart pressed.</summary>
		public const string Restart = "restart";

		/// <summary>Exit pressed.</summary>
		public const string Exit = "exit";

		/// <summary>Exit's way back: the atlas.</summary>
		public const string ToAtlas = "atlas";

		/// <summary>restart or exit.</summary>
		public string Choice;

		/// <summary>The fight's result (victory, defeat, leftToMap), or null.</summary>
		public string Result;

		/// <summary>Restart: the seed the fight started again with, or null.</summary>
		public int? Seed;

		/// <summary>Exit: where it goes (atlas or title), or null.</summary>
		public string To;

		/// <summary>The fight it was, as GameLink.FightNumber counted it when the event came.</summary>
		public int Fight;

		/// <summary>A choice as the game's event tells it.</summary>
		public static TestFightChoice From(JSONNode message, int fight)
		{
			return new TestFightChoice
			{
				Choice = GameState.Text(message["choice"]),
				Result = GameState.Text(message["result"]),
				Seed = message.HasKey("seed") && message["seed"].IsNumber ? message["seed"].AsInt : (int?)null,
				To = GameState.Text(message["to"]),
				Fight = fight
			};
		}

		/// <summary>The choice in words: restarted in the game (with its seed), or left in the game for its atlas or its title screen.</summary>
		public string Words()
		{
			if (Choice == Restart)
			{
				return Seed.HasValue ? StudioText.Get("game.fight_end.restarted", ("seed", Seed.Value)) : StudioText.Get("game.fight_end.restarted_no_seed");
			}
			return To == ToAtlas ? StudioText.Get("game.fight_end.left_atlas") : StudioText.Get("game.fight_end.left_title");
		}
	}
}
