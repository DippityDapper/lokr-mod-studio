using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>A play test's party member: a unit (its first level's id), the level it plays at (1 to MostLevel, the game following the unit's next-level chain) and the skills picked per level (a level not given gets the game's default there, its first choice); as a request and a saved setup both write it.</summary>
	public sealed class PlayTestMember
	{
		/// <summary>The highest level a play test member plays at.</summary>
		public const int MostLevel = 3;

		/// <summary>The unit's id (its first level's).</summary>
		public string Unit;

		/// <summary>The level it plays at, 1 to MostLevel.</summary>
		public int Level = 1;

		/// <summary>The skills picked, by level (1 to MostLevel).</summary>
		public SortedDictionary<int, List<string>> Picks = new SortedDictionary<int, List<string>>();

		/// <summary>The skill picked at a level, or null when none is.</summary>
		public string PickAt(int level)
		{
			return Picks.TryGetValue(level, out List<string> picked) ? picked.FirstOrDefault(p => !string.IsNullOrEmpty(p)) : null;
		}

		/// <summary>Picks a skill at a level (null or empty: the game's default again).</summary>
		public void Pick(int level, string ability)
		{
			if (string.IsNullOrEmpty(ability))
			{
				Picks.Remove(level);
			}
			else
			{
				Picks[level] = new List<string> { ability };
			}
		}

		/// <summary>A copy of it, its picks copied too.</summary>
		public PlayTestMember Copy()
		{
			PlayTestMember copy = new PlayTestMember { Unit = Unit, Level = Level };
			foreach (KeyValuePair<int, List<string>> level in Picks)
			{
				copy.Picks[level.Key] = new List<string>(level.Value);
			}
			return copy;
		}

		/// <summary>It as JSON: {"def" (the unit's id, as protocol 2 names a unit definition), "level", "picks": {"1": [ability ids], ...}} (picks left out when none).</summary>
		public JSONObject ToJson()
		{
			JSONObject json = new JSONObject();
			json["def"] = Unit ?? "";
			json["level"] = Level;
			if (Picks.Count > 0)
			{
				JSONObject picks = new JSONObject();
				foreach (KeyValuePair<int, List<string>> level in Picks)
				{
					picks[level.Key.ToString(CultureInfo.InvariantCulture)] = GameLink.List(level.Value.Where(p => !string.IsNullOrEmpty(p)));
				}
				json["picks"] = picks;
			}
			return json;
		}

		/// <summary>A member read from JSON (as ToJson writes it, or with "unit" as protocol 1 and saved setups before it named it; a unit id alone too, at level 1), or null when it names no unit; a level outside 1 to MostLevel is kept within it, levels of picks that aren't 1 to MostLevel left out.</summary>
		public static PlayTestMember FromJson(JSONNode json)
		{
			if (json == null)
			{
				return null;
			}
			if (json.IsString)
			{
				string id = GameState.Text(json);
				return id == null ? null : new PlayTestMember { Unit = id };
			}
			if (!json.IsObject)
			{
				return null;
			}
			string unit = GameState.Text(json["def"]) ?? GameState.Text(json["unit"]);
			if (unit == null)
			{
				return null;
			}
			PlayTestMember member = new PlayTestMember { Unit = unit, Level = json.HasKey("level") ? Math.Max(1, Math.Min(MostLevel, json["level"].AsInt)) : 1 };
			JSONNode picks = json["picks"];
			if (picks != null && picks.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> level in picks.Linq)
				{
					if (int.TryParse(level.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int at) && at >= 1 && at <= MostLevel)
					{
						string one = level.Value.IsString ? GameState.Text(level.Value) : null;
						List<string> picked = level.Value.IsString ? (one == null ? new List<string>() : new List<string> { one }) : GameState.Strings(level.Value).ToList();
						if (picked.Count > 0)
						{
							member.Picks[at] = picked;
						}
					}
				}
			}
			return member;
		}
	}

	/// <summary>The link's playtest request (the game link spec's batch 1): an encounter, a party of members with their levels and picks, a seed (null: the game picks one), and whether it starts quickly.</summary>
	public sealed class PlayTestRequest
	{
		/// <summary>The encounter's id.</summary>
		public string Encounter;

		/// <summary>The party, in order.</summary>
		public List<PlayTestMember> Party = new List<PlayTestMember>();

		/// <summary>The seed the fight's random draws follow, or null for one the game picks.</summary>
		public int? Seed;

		/// <summary>Whether the game skips the fight's intro and runs fast until the party's first turn (the game's quickStart; a game without it starts the fight as it always did).</summary>
		public bool QuickStart;

		/// <summary>The request's fields: {"encounter", "party": [members], "seed" (only when given), "quickStart": true (only when asked)}.</summary>
		public JSONObject ToJson()
		{
			JSONObject json = new JSONObject();
			json["encounter"] = Encounter ?? "";
			JSONArray party = new JSONArray();
			foreach (PlayTestMember member in Party)
			{
				party.Add(member.ToJson());
			}
			json["party"] = party;
			if (Seed.HasValue)
			{
				json["seed"] = Seed.Value;
			}
			if (QuickStart)
			{
				json["quickStart"] = true;
			}
			return json;
		}

		/// <summary>It asked to start quickly when the program's setting says test fights start quickly (StudioSettings.QuickTestFights); returns it.</summary>
		public PlayTestRequest QuickAsSet()
		{
			QuickStart = StudioSettings.QuickTestFights;
			return this;
		}
	}

	/// <summary>The game's answer to a playtest request: ok with the encounter, the party and the seed it used, or why not (worded by PlayTestWhy).</summary>
	public sealed class PlayTestAnswer
	{
		/// <summary>The answer read from a reply.</summary>
		public PlayTestAnswer(GameReply reply)
		{
			Reply = reply;
			Encounter = GameState.Text(reply["encounter"]);
			List<PlayTestMember> party = new List<PlayTestMember>();
			JSONNode members = reply["party"];
			if (members != null && members.IsArray)
			{
				foreach (JSONNode member in members.Children)
				{
					PlayTestMember read = PlayTestMember.FromJson(member);
					if (read != null)
					{
						party.Add(read);
					}
				}
			}
			Party = party;
			Seed = SeedOf(reply["seed"]);
			QuickStart = reply.Json.HasKey("quickStart") && reply["quickStart"].AsBool;
		}

		/// <summary>The reply as it came (from the game, or the link's own when no game was connected).</summary>
		public GameReply Reply { get; }

		/// <summary>Whether the game started the play test.</summary>
		public bool Ok => Reply.Ok;

		/// <summary>The encounter it plays, or null when the answer doesn't say.</summary>
		public string Encounter { get; }

		/// <summary>The party it plays with, as the answer says (none when it doesn't).</summary>
		public IReadOnlyList<PlayTestMember> Party { get; }

		/// <summary>The seed the game used, or null when the answer doesn't say.</summary>
		public int? Seed { get; }

		/// <summary>Whether the game says it starts the fight quickly (false from a game without quick starts).</summary>
		public bool QuickStart { get; }

		/// <summary>Why not, in words in the language in use (PlayTestWhy), or null when it started.</summary>
		public string Why => Ok ? null : PlayTestWhy.Words(Reply);

		/// <summary>A seed as JSON gives it (a number, or digits as text), or null when it isn't a whole number a seed can be.</summary>
		public static int? SeedOf(JSONNode json)
		{
			if (json == null || json.IsNull)
			{
				return null;
			}
			string text = json.Value;
			return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed) ? seed : (int?)null;
		}
	}

	/// <summary>Why the game didn't start a play test, in the program's words: the game's reason codes (read by GameRefusal) worded from the language files with their values, the link's own reasons, and anything else as GameRefusal.Fallback says it.</summary>
	public static class PlayTestWhy
	{
		/// <summary>Why a reply refused, in words (a piece of a sentence: no capital, no full stop), or null when it didn't.</summary>
		public static string Words(GameReply reply)
		{
			GameRefusal refusal = GameRefusal.Of(reply);
			return refusal == null ? null : Known(refusal) ?? refusal.Words();
		}

		/// <summary>A play test's refusal in words when its code is one of the game's play test codes (the older names too), else null.</summary>
		public static string Known(GameRefusal refusal)
		{
			string code = refusal?.FromGame == true ? refusal.Code : null;
			switch (code)
			{
				case null:
					return null;
				case "busy":
				case "mapBusy":
					return StudioText.Get("playtest.why.busy");
				case "unknownEncounter":
				case "noSuchEncounter":
					return StudioText.Get("playtest.why.unknown_encounter", ("encounter", refusal.Value("encounter", "?")));
				case "unknownUnit":
				case "noSuchUnit":
					return StudioText.Get("playtest.why.unknown_unit", ("unit", Def(refusal)));
				case "badLevel":
				case "noSuchLevel":
				case "noLevel":
				case "noSlotAtLevel":
					return StudioText.Get("playtest.why.no_level", ("unit", Def(refusal)), ("level", refusal.Value("level", "?")));
				case "unknownAbility":
				case "noSuchAbility":
					return StudioText.Get("playtest.why.unknown_ability", ("ability", refusal.Value("ability", "?")));
				case "passiveAbility":
				case "defaultAttack":
				case "abilityTwice":
				case "onePickALevel":
				case "badPicks":
				case "twoLoadouts":
				case "cantTake":
					return StudioText.Get("playtest.why.cant_take", ("unit", Def(refusal)), ("ability", refusal.Value("ability", "?")));
				case "needsEncounter":
				case "needsParty":
				case "noParty":
					return StudioText.Get("playtest.why.no_party");
				case "tooManyInParty":
					return StudioText.Get("playtest.why.too_many", ("seats", refusal.Value("seats", "?")));
				case "badSeed":
					return StudioText.Get("playtest.why.bad_seed", ("seed", refusal.Value("seed", "?")));
				case "cantStart":
					return StudioText.Get("playtest.why.cant_start", ("reason", refusal.Value("reason", "?")));
				default:
					return null;
			}
		}

		/// <summary>The unit a refusal names: its def (protocol 2), else its unit (protocol 1), else "?".</summary>
		private static string Def(GameRefusal refusal)
		{
			return refusal.Value("def") ?? refusal.Value("unit", "?");
		}
	}

	/// <summary>The link's playtest call: a test fight of an encounter with a party at chosen levels and skill picks, and a seed, answered with the seed the game used.</summary>
	public static class GameLinkPlayTest
	{
		/// <summary>The request's type.</summary>
		public const string Type = "playtest";

		/// <summary>Asks the game for a play test; answered (if given) gets its answer, or the link's own when no game is connected or it goes before answering. Returns the request's id.</summary>
		public static int PlayTest(this GameLink link, PlayTestRequest request, Action<PlayTestAnswer> answered)
		{
			return link.Send(Type, request.ToJson(), answered == null ? (Action<GameReply>)null : reply => answered(new PlayTestAnswer(reply)));
		}
	}
}
