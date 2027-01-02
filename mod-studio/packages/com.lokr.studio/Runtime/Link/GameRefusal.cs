using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The one place Mod Studio reads why the game didn't do a request (docs/link.md, refusals): the reason code ("why": a code, or an object with "code"), the values its words name ("whyValues", else the why object's own fields, else an older game's "values" object, else the answer's fields), and the game's English words ("whyText", else "words", else the why object's "text", else "why" itself when it is words rather than a code); for an answer the link made itself (no game, or the game gone), its own code (notRunning, lost). Each kind of request words the codes it knows from this (GameReasons, PlayTestWhy, RunSetupUi.Why, ShowAnswer); Words tries them all.</summary>
	public sealed class GameRefusal
	{
		/// <summary>The link's own code when no game is connected.</summary>
		public const string NotRunning = "notRunning";

		/// <summary>The link's own code when the game went before answering.</summary>
		public const string Lost = "lost";

		/// <summary>The link's own code when the game's protocol is older than the request needs (needs, has): not sent.</summary>
		public const string OldGame = "oldGame";

		private static readonly Regex CodePattern = new Regex("^[a-z][A-Za-z0-9]*$");

		private readonly JSONNode answer;

		private readonly JSONNode why;

		private GameRefusal(JSONNode answer, bool fromGame)
		{
			this.answer = answer;
			why = answer["why"];
			FromGame = fromGame;
			string code = why != null && why.IsObject ? GameState.Text(why["code"]) : GameState.Text(why);
			Code = code != null && CodePattern.IsMatch(code) ? code : null;
			GameWords = GameState.Text(answer["whyText"]) ?? GameState.Text(answer["words"]) ?? (why != null && why.IsObject ? GameState.Text(why["text"]) : Code == null ? GameState.Text(why) : null);
		}

		/// <summary>Whether the game itself refused (false: the link answered for it, no game or the game gone).</summary>
		public bool FromGame { get; }

		/// <summary>The request's type.</summary>
		public string Type => answer["type"].Value;

		/// <summary>The reason code (one word, as notInFight), or null when the game gave only words or nothing.</summary>
		public string Code { get; }

		/// <summary>The game's own English words for it, or null when it sent none.</summary>
		public string GameWords { get; }

		/// <summary>Why the link answered for the game: no game connected, or the game gone before answering.</summary>
		public bool LinkLost => !FromGame && Code == Lost;

		/// <summary>The refusal of a reply, or null when the game did it.</summary>
		public static GameRefusal Of(GameReply reply)
		{
			return reply == null || reply.Ok ? null : new GameRefusal(reply.Json, reply.FromGame);
		}

		/// <summary>The refusal of an answer the game sent, or null when it did it (or it is no answer).</summary>
		public static GameRefusal Of(JSONNode answer)
		{
			return answer == null || !answer.IsObject || answer["ok"].AsBool ? null : new GameRefusal(answer, true);
		}

		/// <summary>Whether the refusal names a value of this name.</summary>
		public bool Has(string field)
		{
			return ValueNode(field) != null;
		}

		/// <summary>A value the refusal names, as JSON: its whyValues' field, else the why object's, else an older game's values object's, else the answer's own field; null when none says it.</summary>
		public JSONNode ValueNode(string field)
		{
			foreach (JSONNode holder in new[] { answer["whyValues"], why, answer["values"], answer })
			{
				if (holder != null && holder.IsObject && holder.HasKey(field) && !holder[field].IsNull)
				{
					return holder[field];
				}
			}
			return null;
		}

		/// <summary>A value the refusal names, as text (a list such as a hex [q, r] as "q, r"), or fallback when none says it.</summary>
		public string Value(string field, string fallback = null)
		{
			JSONNode value = ValueNode(field);
			if (value != null && value.IsArray)
			{
				return StudioText.List(value.Children.Select(v => v.Value));
			}
			return GameState.Text(value) ?? fallback;
		}

		/// <summary>The refusal in words when no kind of request knows its code: the link's own (no game, the game gone) in the language in use, else the game's English words, else its code, else that it didn't say.</summary>
		public string Fallback
		{
			get
			{
				if (!FromGame)
				{
					return Code == Lost ? GameLink.LostWhy : Code == OldGame ? GameLink.OldGameWhy : GameLink.NotRunningWhy;
				}
				return GameWords ?? Code ?? StudioText.Get("link.why.unsaid");
			}
		}

		/// <summary>The refusal in words in the language in use, worded by the kind of request it answers (fight controls, play tests, test controls, show in game), else by any that knows its code, else Fallback.</summary>
		public string Words()
		{
			if (!FromGame || Code == null)
			{
				return Fallback;
			}
			string type = Type;
			string worded;
			switch (type)
			{
				case "playtest":
				case "fight":
					worded = PlayTestWhy.Known(this);
					break;
				case "profile":
				case "goto":
				case "run":
				case "unlock":
				case "snapshot":
				case "cinematic":
				case "screenshot":
				case GameLink.MapRequest:
				case GameLink.AssignRequest:
				case GameLink.CheckRequest:
					worded = RunSetupUi.Known(this, null, null);
					break;
				case "show":
				case "aim":
				case "answer":
					worded = ShowAnswer.Known(this, null, null);
					break;
				default:
					worded = GameReasons.Known(this, null, null);
					break;
			}
			return worded ?? GameReasons.Known(this, null, null) ?? PlayTestWhy.Known(this) ?? RunSetupUi.Known(this, null, null) ?? ShowAnswer.Known(this, null, null) ?? Fallback;
		}
	}
}
