using System.Collections.Generic;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>Something the game took but can only show later (an apply's or a refreshed event's nextTime entry): what, in the game's words, why as a code the program words (LiveWords.Why), and the entry's other fields as values for that wording.</summary>
	public sealed class GameNextTime
	{
		/// <summary>What waits, as the game wrote it (an id or plain words).</summary>
		public string What { get; private set; }

		/// <summary>Why it waits: a code (docs/link.md lists the ones the program words), or null.</summary>
		public string Why { get; private set; }

		/// <summary>The entry as the game sent it (its other fields are values for the code's words).</summary>
		public JSONNode Json { get; private set; }

		/// <summary>A value of the entry other than what and why, as text, or null.</summary>
		public string Value(string name)
		{
			return Json == null ? null : GameState.Text(Json[name]);
		}

		/// <summary>The entries of a nextTime list, in its order (none for anything else).</summary>
		public static IReadOnlyList<GameNextTime> ListFrom(JSONNode list)
		{
			List<GameNextTime> read = new List<GameNextTime>();
			if (list != null && list.IsArray)
			{
				foreach (JSONNode entry in list.Children)
				{
					if (entry != null && entry.IsObject)
					{
						read.Add(new GameNextTime { What = GameState.Text(entry["what"]), Why = GameState.Text(entry["why"]), Json = entry });
					}
					else if (GameState.Text(entry) != null)
					{
						read.Add(new GameNextTime { What = GameState.Text(entry), Json = new JSONObject() });
					}
				}
			}
			return read;
		}
	}

	/// <summary>What the game refreshed in place, now, after an apply, a reload or its own F5 (docs/link.md: an apply's or reload's answer, or the refreshed event): the units refreshed in the fight, the heroes on the roster, the party members, the screens redrawn, what can only show next time and why, and the problems it found; what caused it (apply, reload, F5) when the event says.</summary>
	public sealed class GameRefresh
	{
		/// <summary>The cause of a refresh after an apply.</summary>
		public const string Apply = "apply";

		/// <summary>The cause of a refresh after a reload asked over the link (the program's or the kit's).</summary>
		public const string Reload = "reload";

		/// <summary>The cause of a refresh after the game's own reload key.</summary>
		public const string F5 = "F5";

		/// <summary>The cause of a refresh after the mod kit sent files.</summary>
		public const string Kit = "kit";

		private static readonly IReadOnlyList<string> None = new string[0];

		/// <summary>What caused it (Apply, Reload, F5, Kit), or null when not told (an answer).</summary>
		public string Cause { get; private set; }

		/// <summary>The unit ids of the fight's live units refreshed.</summary>
		public IReadOnlyList<string> Fight { get; private set; } = None;

		/// <summary>The hero ids added to, changed on or taken off the roster.</summary>
		public IReadOnlyList<string> Roster { get; private set; } = None;

		/// <summary>The unit ids of the party members refreshed.</summary>
		public IReadOnlyList<string> Party { get; private set; } = None;

		/// <summary>The game's screens redrawn, by the game's names for them.</summary>
		public IReadOnlyList<string> Screens { get; private set; } = None;

		/// <summary>The game's screens it draws again only once they are at rest (atRest: the atlas, while a window or its unlock reveal is open over it), told later by a refresh with Later.</summary>
		public IReadOnlyList<string> AtRest { get; private set; } = None;

		/// <summary>Whether this is the later refresh of a screen that waited to be at rest (the refreshed event's later), not a reload's own.</summary>
		public bool Later { get; private set; }

		/// <summary>What the game took but can only show later, with why.</summary>
		public IReadOnlyList<GameNextTime> NextTime { get; private set; } = new GameNextTime[0];

		/// <summary>The problems the game found in what it read.</summary>
		public IReadOnlyList<GameProblem> Problems { get; private set; } = new GameProblem[0];

		/// <summary>Whether anything showing in the game was refreshed (fight, roster, party or a screen).</summary>
		public bool Shown => Fight.Count > 0 || Roster.Count > 0 || Party.Count > 0 || Screens.Count > 0;

		/// <summary>The same refresh with some unit and hero ids left out of the fight's, the roster's and the party's lists (the screens too when every id it named was left out, as they were redrawn for those); what shows next time, the problems and the cause kept.</summary>
		public GameRefresh Without(System.Func<string, bool> leftOut)
		{
			if (leftOut == null)
			{
				return this;
			}
			GameRefresh kept = new GameRefresh
			{
				Cause = Cause,
				Fight = Keep(Fight, leftOut),
				Roster = Keep(Roster, leftOut),
				Party = Keep(Party, leftOut),
				Screens = Screens,
				AtRest = AtRest,
				Later = Later,
				NextTime = NextTime,
				Problems = Problems
			};
			bool named = Fight.Count + Roster.Count + Party.Count > 0;
			if (named && kept.Fight.Count + kept.Roster.Count + kept.Party.Count == 0)
			{
				kept.Screens = None;
			}
			return kept;
		}

		private static IReadOnlyList<string> Keep(IReadOnlyList<string> ids, System.Func<string, bool> leftOut)
		{
			List<string> kept = new List<string>();
			foreach (string id in ids)
			{
				if (!leftOut(id))
				{
					kept.Add(id);
				}
			}
			return kept.Count == ids.Count ? ids : kept;
		}

		/// <summary>A refresh as an answer or the refreshed event tells it: its "refreshed" object's lists (or the message's own fields when it has none), its nextTime, problems and cause.</summary>
		public static GameRefresh From(JSONNode message)
		{
			GameRefresh read = new GameRefresh();
			if (message == null || !message.IsObject)
			{
				return read;
			}
			JSONNode lists = message["refreshed"] != null && message["refreshed"].IsObject ? message["refreshed"] : message;
			read.Fight = GameState.Strings(lists["fight"]);
			read.Roster = GameState.Strings(lists["roster"]);
			read.Party = GameState.Strings(lists["party"]);
			read.Screens = GameState.Strings(lists["screens"]);
			read.AtRest = GameState.Strings(message["atRest"]);
			read.Later = message["later"].AsBool;
			read.NextTime = GameNextTime.ListFrom(message["nextTime"]);
			read.Problems = GameProblem.ListFrom(message["problems"]);
			read.Cause = GameState.Text(message["cause"]);
			return read;
		}
	}
}
