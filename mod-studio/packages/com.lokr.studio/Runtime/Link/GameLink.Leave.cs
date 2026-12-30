using System;

namespace Lokr.Studio
{
	/// <summary>Leaving a test fight (the protocol's leave): whether the game is in one (going on, or over with its result still shown), the request that leaves it (back to the title, the save read again), and doing something only once it is left (a profile switch, a run's controls).</summary>
	public sealed partial class GameLink
	{
		/// <summary>The request that leaves a test fight.</summary>
		public const string LeaveRequest = "leave";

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
}
