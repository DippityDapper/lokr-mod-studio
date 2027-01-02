using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The link's fight step request (protocol 7, the game's studio-link.md "Fight steps"): fightStep (one encounter step played in the running test fight by the game's own binding, between actions on the player's turn: the encounter screen's Try this step in the game), answered as it starts with its kind and number, then the event fightStepDone once it has played (the done callback of the request that started it, and FightStepPlayed). Sent to a game of protocol 6 or older, the link answers oldGame itself (Needs).</summary>
	public sealed partial class GameLink
	{
		/// <summary>The fightStep request's type.</summary>
		public const string FightStepRequest = "fightStep";

		/// <summary>The event the game sends once a fightStep's step has played.</summary>
		public const string FightStepDoneEvent = "fightStepDone";

		/// <summary>The protocol fightStep needs the game to speak.</summary>
		public const int FightStepsProtocol = 7;

		private readonly Dictionary<int, Action<MapStepAnswer>> fighting = new Dictionary<int, Action<MapStepAnswer>>();

		private readonly Dictionary<int, JSONNode> foughtEarly = new Dictionary<int, JSONNode>();

		/// <summary>Raised when the game says a fightStep's step has played (fightStepDone: playing, kind).</summary>
		public event Action<JSONNode> FightStepPlayed;

		/// <summary>Whether the game speaks protocol 7 (fightStep).</summary>
		public bool KnowsFightSteps => Connected && State.Protocol >= FightStepsProtocol;

		/// <summary>Whether a request is protocol 7's: fightStep.</summary>
		public static bool IsFightSteps(string type)
		{
			return type == FightStepRequest;
		}

		/// <summary>Asks the game to play one encounter step's JSON in its running test fight (fightStep): answered as it starts (its kind and number) or refused; done (when given) once the game says it has played (a step ending the fight may end before).</summary>
		public int FightStep(JSONNode step, Action<MapStepAnswer> answered, Action<MapStepAnswer> done = null)
		{
			JSONObject fields = new JSONObject();
			fields["step"] = step == null ? new JSONObject() : step.Clone();
			return Send(FightStepRequest, fields, reply =>
			{
				MapStepAnswer answer = MapStepAnswer.From(reply);
				if (answer.Why != null && answer.Code != null)
				{
					answer.Why = FightStepWords.Known(GameRefusal.Of(reply)) ?? answer.Why;
				}
				JSONNode early = null;
				if (answer.Ok && answer.Playing > 0 && done != null && !foughtEarly.TryGetValue(answer.Playing, out early))
				{
					fighting[answer.Playing] = done;
				}
				foughtEarly.Remove(answer.Playing);
				answered?.Invoke(answer);
				if (early != null)
				{
					done(MapStepAnswer.Played(early));
				}
			});
		}

		/// <summary>A fightStepDone heard: the done callback of the step that played called (kept for its answer when it came first), and FightStepPlayed raised.</summary>
		private void ReadFightStepDone(JSONNode message)
		{
			int number = message.HasKey("playing") && message["playing"].IsNumber ? message["playing"].AsInt : 0;
			if (!fighting.ContainsKey(number) && number > 0)
			{
				foughtEarly[number] = message;
				if (foughtEarly.Count > MostRunEvents)
				{
					foughtEarly.Remove(foughtEarly.Keys.Min());
				}
			}
			if (fighting.TryGetValue(number, out Action<MapStepAnswer> done))
			{
				fighting.Remove(number);
				try
				{
					done(MapStepAnswer.Played(message));
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogException(exception);
				}
			}
			Raise(FightStepPlayed, message);
		}

		/// <summary>Forgets the fight steps playing (the game gone, or a new one connected).</summary>
		private void ForgetFightSteps()
		{
			fighting.Clear();
			foughtEarly.Clear();
		}
	}

	/// <summary>A fightStep's refusals in words in the language in use (protocol 7's codes: not in a fight, not a test fight, the fight not going on, busy, no step, a step the game's binding can't read), each with its values; null for a code only another request's words know.</summary>
	public static class FightStepWords
	{
		/// <summary>The refusal in words, or null.</summary>
		public static string Known(GameRefusal refusal)
		{
			if (refusal == null || !refusal.FromGame || refusal.Code == null)
			{
				return null;
			}
			switch (refusal.Code)
			{
				case "notInFight":
					return StudioText.Get("link.fight_step.why.not_in_fight", ("place", refusal.Value("place", "")));
				case "notTestFight":
					return StudioText.Get("link.fight_step.why.not_test_fight");
				case "fightNotGoingOn":
					return StudioText.Get("link.fight_step.why.not_going_on");
				case "fightBusy":
					return StudioText.Get("link.fight_step.why.busy");
				case "needsStep":
					return StudioText.Get("link.fight_step.why.needs_step");
				case "badStep":
					return StudioText.Get("link.fight_step.why.bad_step", ("problem", refusal.Value("problem") ?? refusal.GameWords ?? ""));
				default:
					return null;
			}
		}
	}
}
