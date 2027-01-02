using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The link's map step requests (protocol 6, the game's studio-link.md "Map steps"): mapStep (one quest step played on the running map by the game's own parser: the quest screen's Try this step in the game), answered as it starts with its kind and number, then the event mapStepDone once it has played (the done callback of the request that started it, and MapStepPlayed); show scenery (a piece of the map shown, hidden, played from its start or switched to a look, not kept with the run). Sent to a game of protocol 5 or older, the link answers oldGame itself (Needs).</summary>
	public sealed partial class GameLink
	{
		/// <summary>The mapStep request's type.</summary>
		public const string MapStepRequest = "mapStep";

		/// <summary>The event the game sends once a mapStep's step has played.</summary>
		public const string MapStepDoneEvent = "mapStepDone";

		/// <summary>The show request's what for a piece of the map's scenery.</summary>
		public const string ShowScenery = "scenery";

		/// <summary>The protocol these requests need the game to speak.</summary>
		public const int MapStepsProtocol = 6;

		private readonly Dictionary<int, Action<MapStepAnswer>> playing = new Dictionary<int, Action<MapStepAnswer>>();

		private readonly Dictionary<int, JSONNode> playedEarly = new Dictionary<int, JSONNode>();

		/// <summary>Raised when the game says a mapStep's step has played (mapStepDone: playing, kind).</summary>
		public event Action<JSONNode> MapStepPlayed;

		/// <summary>Whether the game speaks protocol 6 (mapStep and show scenery).</summary>
		public bool KnowsMapSteps => Connected && State.Protocol >= MapStepsProtocol;

		/// <summary>Whether a request is one of protocol 6's: mapStep, show scenery.</summary>
		public static bool IsMapSteps(string type, JSONObject fields)
		{
			return type == MapStepRequest || type == "show" && fields != null && fields.HasKey("what") && fields["what"].Value == ShowScenery;
		}

		/// <summary>Asks the game to play one quest step's JSON on its map (mapStep): answered as it starts (its kind and number) or refused; done (when given) once the game says it has played.</summary>
		public int MapStep(JSONNode step, Action<MapStepAnswer> answered, Action<MapStepAnswer> done = null)
		{
			JSONObject fields = new JSONObject();
			fields["step"] = step == null ? new JSONObject() : step.Clone();
			return Send(MapStepRequest, fields, reply =>
			{
				MapStepAnswer answer = MapStepAnswer.From(reply);
				JSONNode early = null;
				if (answer.Ok && answer.Playing > 0 && done != null && !playedEarly.TryGetValue(answer.Playing, out early))
				{
					playing[answer.Playing] = done;
				}
				playedEarly.Remove(answer.Playing);
				answered?.Invoke(answer);
				if (early != null)
				{
					done(MapStepAnswer.Played(early));
				}
			});
		}

		/// <summary>Asks the game to show, hide, play or switch a piece of the map shown to a look (show what: scenery), as the quest's scenery step does it, the run's kept state untouched.</summary>
		public int ShowSceneryPiece(string piece, string action, string state, Action<SceneryAnswer> answered)
		{
			JSONObject fields = new JSONObject();
			fields["what"] = ShowScenery;
			fields["scenery"] = piece ?? "";
			fields["do"] = string.IsNullOrEmpty(action) ? "show" : action;
			if (action == "state")
			{
				fields["state"] = state ?? "";
			}
			return Send("show", fields, reply => answered?.Invoke(SceneryAnswer.From(reply)));
		}

		/// <summary>A mapStepDone heard: the done callback of the step that played called (kept for its answer when it came first), and MapStepPlayed raised.</summary>
		private void ReadMapStepDone(JSONNode message)
		{
			int number = message.HasKey("playing") && message["playing"].IsNumber ? message["playing"].AsInt : 0;
			if (!playing.ContainsKey(number) && number > 0)
			{
				playedEarly[number] = message;
				if (playedEarly.Count > MostRunEvents)
				{
					playedEarly.Remove(playedEarly.Keys.Min());
				}
			}
			if (playing.TryGetValue(number, out Action<MapStepAnswer> done))
			{
				playing.Remove(number);
				try
				{
					done(MapStepAnswer.Played(message));
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogException(exception);
				}
			}
			Raise(MapStepPlayed, message);
		}

		/// <summary>Forgets the steps playing (the game gone, or a new one connected).</summary>
		private void ForgetMapSteps()
		{
			playing.Clear();
			playedEarly.Clear();
		}
	}

	/// <summary>The game's answer to a mapStep, typed: whether it plays, the kind of step the game read it as and its number this session, whether it has played (mapStepDone), and why not in words in the language in use (MapStepWords).</summary>
	public sealed class MapStepAnswer
	{
		/// <summary>The answer as it came (the link's own when no game answered; null for the done event).</summary>
		public GameReply Reply;

		/// <summary>Whether the game plays it.</summary>
		public bool Ok;

		/// <summary>The kind of step the game read it as.</summary>
		public string Kind;

		/// <summary>Its number this session (0 when refused).</summary>
		public int Playing;

		/// <summary>Whether the game says it has played (the mapStepDone event).</summary>
		public bool Done;

		/// <summary>Why the game didn't play it, in words, or null.</summary>
		public string Why;

		/// <summary>The reason code, or null.</summary>
		public string Code;

		/// <summary>A reply typed.</summary>
		public static MapStepAnswer From(GameReply reply)
		{
			GameRefusal refusal = GameRefusal.Of(reply);
			return new MapStepAnswer
			{
				Reply = reply,
				Ok = refusal == null,
				Kind = GameState.Text(reply["kind"]),
				Playing = reply.Json.HasKey("playing") && reply["playing"].IsNumber ? reply["playing"].AsInt : 0,
				Code = refusal?.Code,
				Why = refusal == null ? null : MapStepWords.Known(refusal) ?? refusal.Words()
			};
		}

		/// <summary>The mapStepDone event typed.</summary>
		public static MapStepAnswer Played(JSONNode message)
		{
			return new MapStepAnswer { Ok = true, Done = true, Kind = GameState.Text(message["kind"]), Playing = message.HasKey("playing") && message["playing"].IsNumber ? message["playing"].AsInt : 0 };
		}
	}

	/// <summary>The game's answer to a show scenery, typed: what it did, whether the piece shows, its look now and the looks it has, and why not in words (the map's pieces when it had none of the id).</summary>
	public sealed class SceneryAnswer
	{
		/// <summary>The answer as it came.</summary>
		public GameReply Reply;

		/// <summary>Whether the game did it.</summary>
		public bool Ok;

		/// <summary>What it did (show, hide, play, state).</summary>
		public string Do;

		/// <summary>Whether the piece shows now.</summary>
		public bool Shown;

		/// <summary>Its look now.</summary>
		public string State;

		/// <summary>Its looks (an unknownState refusal's too).</summary>
		public IReadOnlyList<string> States = new string[0];

		/// <summary>The map's pieces (an unknownScenery refusal's).</summary>
		public IReadOnlyList<string> Pieces = new string[0];

		/// <summary>Why not, in words, or null.</summary>
		public string Why;

		/// <summary>A reply typed.</summary>
		public static SceneryAnswer From(GameReply reply)
		{
			GameRefusal refusal = GameRefusal.Of(reply);
			JSONNode states = reply["states"];
			if ((states == null || !states.IsArray) && refusal != null)
			{
				states = refusal.ValueNode("states");
			}
			return new SceneryAnswer
			{
				Reply = reply,
				Ok = refusal == null,
				Do = GameState.Text(reply["do"]),
				Shown = reply.Json.HasKey("shown") && reply["shown"].AsBool,
				State = GameState.Text(reply["state"]),
				States = GameState.Strings(states),
				Pieces = refusal == null ? new string[0] : GameState.Strings(refusal.ValueNode("pieces")),
				Why = refusal == null ? null : MapStepWords.Known(refusal) ?? refusal.Words()
			};
		}
	}

	/// <summary>A mapStep's and a show scenery's refusals in words in the language in use (protocol 6's codes, and the map's: a test profile only, on the map, the map busy), each with its values; null for a code only another request's words know.</summary>
	public static class MapStepWords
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
				case "notTestProfile":
					return StudioText.Get("link.map_step.why.not_test_profile");
				case "notOnMap":
					return StudioText.Get("link.map_step.why.not_on_map", ("place", refusal.Value("place", "")));
				case "mapBusy":
					return StudioText.Get("link.map_step.why.map_busy");
				case "needsStep":
					return StudioText.Get("link.map_step.why.needs_step");
				case "badStep":
					return StudioText.Get("link.map_step.why.bad_step", ("problem", refusal.Value("problem") ?? refusal.GameWords ?? ""));
				case "needsQuest":
					return StudioText.Get("link.map_step.why.needs_quest", ("kind", refusal.Value("kind", "")));
				case "unknownScenery":
					return StudioText.Get("link.map_step.why.unknown_scenery", ("piece", refusal.Value("scenery", "")), ("pieces", Listed(refusal.ValueNode("pieces"))));
				case "unknownState":
					return StudioText.Get("link.map_step.why.unknown_state", ("piece", refusal.Value("scenery", "")), ("state", refusal.Value("state", "")), ("states", Listed(refusal.ValueNode("states"))));
				case "unknownDo":
					return StudioText.Get("link.map_step.why.unknown_do", ("do", refusal.Value("do", "")));
				default:
					return null;
			}
		}

		private static string Listed(JSONNode list)
		{
			List<string> names = GameState.Strings(list).ToList();
			return names.Count == 0 ? StudioText.Get("link.map_step.none") : StudioText.List(names);
		}
	}
}
