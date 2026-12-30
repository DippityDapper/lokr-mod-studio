using System;
using System.Collections.Generic;
using System.Globalization;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>What a show request asks the game to show (the link's batch 3): a hero in the atlas's roster, an adventure's brief, a party hero's details on the map, a map node, a unit's details in a fight.</summary>
	public enum ShowWhat
	{
		RosterHero,
		AdventureBrief,
		HeroDetails,
		Node,
		UnitDetails
	}

	/// <summary>Why the game didn't do a show, aim, answer or test fight, as Mod Studio knows the game's reason codes (Other: a code it doesn't know, or an older game's own words).</summary>
	public enum ShowRefusal
	{
		None,
		NotRunning,
		Lost,
		Busy,
		NotOnAtlas,
		NotOnMap,
		NotInParty,
		NotInFight,
		NotPlayersTurn,
		Unknown,
		UnknownAbility,
		CantUse,
		CantReach,
		OwnHex,
		NoTarget,
		NoDialog,
		NotEnabled,
		Locked,
		RunInProgress,
		PassiveAbility,
		AlreadyHas,
		UnknownRequest,
		WaitsForClick,
		NeedsAnswer,
		Other
	}

	/// <summary>The game's answer to a show, aim, answer or test fight request, typed: ok, or the reason code it gave (Refusal) worded in the language in use (Why), about the thing asked for (its name filling the words).</summary>
	public sealed class ShowAnswer
	{
		/// <summary>How a game that sends words instead of codes starts refusing a request it doesn't know (the game's own English, matched, never shown).</summary>
		public const string OlderGameUnknownRequest = "the game doesn't know the request";

		private ShowAnswer(GameReply reply, ShowRefusal refusal, string code, string why)
		{
			Reply = reply;
			Refusal = refusal;
			Code = code;
			Why = why;
		}

		/// <summary>The answer as it came (the link's own when no game answered).</summary>
		public GameReply Reply { get; }

		/// <summary>Whether the game did it.</summary>
		public bool Ok => Refusal == ShowRefusal.None;

		/// <summary>Why not, as a known reason (None when it did).</summary>
		public ShowRefusal Refusal { get; }

		/// <summary>Why not, as the game sent it (a reason code, or an older game's words), or null when it did.</summary>
		public string Code { get; }

		/// <summary>Why not, in words in the language in use (a code Mod Studio doesn't know: the English words the game sent with it), or null when it did.</summary>
		public string Why { get; }

		/// <summary>A reply typed, its reason (read by GameRefusal) worded about a thing (a hero's or unit's name; for an aim the unit whose turn it is, null: said so) and an ability (its name; null: the thing).</summary>
		public static ShowAnswer From(GameReply reply, string about = null, string ability = null)
		{
			GameRefusal refusal = GameRefusal.Of(reply);
			if (refusal == null)
			{
				return new ShowAnswer(reply, ShowRefusal.None, null, null);
			}
			if (!refusal.FromGame)
			{
				return new ShowAnswer(reply, refusal.LinkLost ? ShowRefusal.Lost : ShowRefusal.NotRunning, refusal.Code, refusal.Fallback);
			}
			return new ShowAnswer(reply, RefusalOf(refusal), refusal.Code ?? refusal.GameWords, Known(refusal, about, ability) ?? refusal.Words());
		}

		/// <summary>The reason a refusal names: its code's (RefusalOf), or for an older game that gave only words, a request it doesn't know known by their start.</summary>
		public static ShowRefusal RefusalOf(GameRefusal refusal)
		{
			if (refusal.Code != null)
			{
				return RefusalOf(refusal.Code);
			}
			return RefusalOf(refusal.GameWords);
		}

		/// <summary>A show's, aim's, answer's or quick test fight's refusal in words when its code is one known here (about and ability naming the thing and the ability; for an aim the unit whose turn it is when about is null), else null.</summary>
		public static string Known(GameRefusal refusal, string about, string ability)
		{
			if (refusal == null || !refusal.FromGame)
			{
				return null;
			}
			ShowRefusal reason = RefusalOf(refusal);
			string type = refusal.Type;
			string name = about ?? refusal.Value("hero") ?? refusal.Value("unit") ?? (type == "aim" ? StudioText.Get("show_in_game.the_unit") : "");
			return Words(reason, type, name, ability ?? refusal.Value("ability") ?? name);
		}

		/// <summary>The reason a code names (the game's codes for show, aim, answer and playtest; Other for one Mod Studio doesn't know; an older game's words for an unknown request known by their start).</summary>
		public static ShowRefusal RefusalOf(string code)
		{
			switch (code)
			{
				case null:
					return ShowRefusal.Other;
				case "notRunning":
					return ShowRefusal.NotRunning;
				case "lost":
					return ShowRefusal.Lost;
				case "busy":
				case "mapBusy":
					return ShowRefusal.Busy;
				case "notOnAtlas":
					return ShowRefusal.NotOnAtlas;
				case "notOnMap":
					return ShowRefusal.NotOnMap;
				case "notInParty":
					return ShowRefusal.NotInParty;
				case "notInFight":
					return ShowRefusal.NotInFight;
				case "notPlayersTurn":
					return ShowRefusal.NotPlayersTurn;
				case "unknown":
				case "unknownWhat":
				case "unknownHero":
				case "unknownAdventure":
				case "unknownNode":
				case "unknownUnit":
				case "unknownAnswer":
				case "noSuchUnit":
					return ShowRefusal.Unknown;
				case "unknownAbility":
				case "noSuchAbility":
					return ShowRefusal.UnknownAbility;
				case "cantUse":
					return ShowRefusal.CantUse;
				case "cantReach":
					return ShowRefusal.CantReach;
				case "ownHex":
					return ShowRefusal.OwnHex;
				case "noTarget":
				case "needsTarget":
					return ShowRefusal.NoTarget;
				case "noDialog":
					return ShowRefusal.NoDialog;
				case "notEnabled":
					return ShowRefusal.NotEnabled;
				case "locked":
					return ShowRefusal.Locked;
				case "runInProgress":
					return ShowRefusal.RunInProgress;
				case "passiveAbility":
					return ShowRefusal.PassiveAbility;
				case "defaultAttack":
				case "abilityTwice":
					return ShowRefusal.AlreadyHas;
				case "unknownRequest":
					return ShowRefusal.UnknownRequest;
				case GameReasons.WaitsForClick:
					return ShowRefusal.WaitsForClick;
				case GameReasons.NeedsAnswer:
					return ShowRefusal.NeedsAnswer;
				default:
					return code.StartsWith(OlderGameUnknownRequest, StringComparison.Ordinal) ? ShowRefusal.UnknownRequest : ShowRefusal.Other;
			}
		}

		/// <summary>A reason in words (for a request type, about a thing and an ability), or null for one only the game can word.</summary>
		private static string Words(ShowRefusal refusal, string type, string name, string ability)
		{
			switch (refusal)
			{
				case ShowRefusal.Busy:
					return StudioText.Get("show_in_game.why.busy");
				case ShowRefusal.NotOnAtlas:
					return StudioText.Get("show_in_game.why.not_on_atlas");
				case ShowRefusal.NotOnMap:
					return StudioText.Get("show_in_game.why.not_on_map");
				case ShowRefusal.NotInParty:
					return StudioText.Get("show_in_game.why.not_in_party", ("name", name));
				case ShowRefusal.NotInFight:
					return StudioText.Get("show_in_game.why.not_in_fight");
				case ShowRefusal.NotPlayersTurn:
					return StudioText.Get("show_in_game.why.not_players_turn");
				case ShowRefusal.Unknown:
					return type == "answer" ? StudioText.Get("show_in_game.why.no_such_answer") : StudioText.Get("show_in_game.why.unknown", ("name", name));
				case ShowRefusal.UnknownAbility:
					return type == "aim" ? StudioText.Get("show_in_game.why.unknown_ability", ("name", name), ("ability", ability)) : StudioText.Get("show_in_game.why.unknown", ("name", ability));
				case ShowRefusal.CantUse:
					return StudioText.Get("show_in_game.why.cant_use", ("name", ability));
				case ShowRefusal.CantReach:
					return type == "aim" ? StudioText.Get("show_in_game.why.cant_reach", ("name", name)) : StudioText.Get("show_in_game.why.cant_open");
				case ShowRefusal.OwnHex:
					return StudioText.Get("show_in_game.why.own_hex", ("name", name), ("ability", ability));
				case ShowRefusal.NoTarget:
					return StudioText.Get("show_in_game.why.no_target");
				case ShowRefusal.NoDialog:
					return StudioText.Get("show_in_game.why.no_dialog");
				case ShowRefusal.NotEnabled:
					return StudioText.Get("show_in_game.why.not_enabled");
				case ShowRefusal.Locked:
					return StudioText.Get("show_in_game.why.locked", ("name", name));
				case ShowRefusal.RunInProgress:
					return StudioText.Get("show_in_game.why.run_in_progress");
				case ShowRefusal.PassiveAbility:
					return StudioText.Get("show_in_game.why.passive", ("name", ability));
				case ShowRefusal.UnknownRequest:
					return StudioText.Get("show_in_game.why.unknown_request");
				default:
					return null;
			}
		}
	}

	/// <summary>The link's requests that show things in the game (batch 3: show, aim, answer) and the quick test fight Try in game starts (playtest), each answered with a typed ShowAnswer; kept apart from GameLink so the link's own file stays as it is. A request's "id" is the link's own (its number), so what is shown is named by its kind's field: hero, adventure, node or unit.</summary>
	public static class GameShowRequests
	{
		/// <summary>The encounter a quick test fight is fought in.</summary>
		public const string QuickEncounter = FightDialog.DefaultEncounter;

		/// <summary>How a show request names what it shows (rosterHero, adventureBrief, heroDetails, node, unitDetails).</summary>
		public static string Name(ShowWhat what)
		{
			string name = what.ToString();
			return char.ToLowerInvariant(name[0]) + name.Substring(1);
		}

		/// <summary>The field a show request names its thing by: hero (rosterHero, heroDetails), adventure, node or unit (a runtime id).</summary>
		public static string FieldOf(ShowWhat what)
		{
			switch (what)
			{
				case ShowWhat.AdventureBrief:
					return "adventure";
				case ShowWhat.Node:
					return "node";
				case ShowWhat.UnitDetails:
					return "unit";
				default:
					return "hero";
			}
		}

		/// <summary>Asks the game to show something (show): a hero in the roster (its hero id), an adventure's brief, a party hero's details (its hero id), a node, a unit's details (its runtime id); about names it in the words of a refusal.</summary>
		public static int Show(this GameLink link, ShowWhat what, string id, Action<ShowAnswer> answered, string about = null)
		{
			JSONObject fields = new JSONObject();
			fields["what"] = Name(what);
			fields[FieldOf(what)] = Id(id);
			return link.Send("show", fields, Typed(answered, about, null));
		}

		/// <summary>Asks the game, on the player's turn, to aim an ability of the unit whose turn it is at a unit (its runtime id) and, with cast, to use it (aim); about names the ability and by the unit whose turn it is in the words of a refusal.</summary>
		public static int AimAtUnit(this GameLink link, string ability, string unit, bool cast, Action<ShowAnswer> answered, string about = null, string by = null)
		{
			JSONObject fields = new JSONObject();
			fields["ability"] = ability ?? "";
			fields["unit"] = Id(unit);
			fields["cast"] = cast;
			return link.Send("aim", fields, Typed(answered, by, about));
		}

		/// <summary>Asks the game, on the player's turn, to aim an ability at a hex ([q, r] as the battlefield's board gives hexes) and, with cast, to use it (aim); about and by as AimAtUnit's.</summary>
		public static int AimAtHex(this GameLink link, string ability, int x, int y, bool cast, Action<ShowAnswer> answered, string about = null, string by = null)
		{
			JSONObject fields = new JSONObject();
			fields["ability"] = ability ?? "";
			JSONArray hex = new JSONArray();
			hex.Add(x);
			hex.Add(y);
			fields["hex"] = hex;
			fields["cast"] = cast;
			return link.Send("aim", fields, Typed(answered, by, about));
		}

		/// <summary>Asks the game to pick a reply of the dialog open, counted from 0 (-1: its continue) (answer).</summary>
		public static int AnswerDialog(this GameLink link, int choice, Action<ShowAnswer> answered)
		{
			JSONObject fields = new JSONObject();
			fields["choice"] = choice;
			return link.Send("answer", fields, Typed(answered, null, null));
		}

		/// <summary>Asks the game for a quick test fight (the Play test's playtest call, GameLinkPlayTest.PlayTest) of QuickEncounter where a unit has an ability (given as its first level's pick; none: as it is); about and abilityName word a refusal.</summary>
		public static int QuickTestFight(this GameLink link, string unit, string ability, Action<ShowAnswer> answered, string about = null, string abilityName = null)
		{
			return link.PlayTest(QuickFight(unit, ability), answered == null ? (Action<PlayTestAnswer>)null : answer => answered(ShowAnswer.From(answer.Reply, about, abilityName)));
		}

		/// <summary>A quick test fight's play test: QuickEncounter, a party of the unit alone at level 1, the ability (when given) as its first level's pick.</summary>
		public static PlayTestRequest QuickFight(string unit, string ability)
		{
			PlayTestMember member = new PlayTestMember { Unit = unit ?? "", Level = 1 };
			member.Pick(1, ability);
			return new PlayTestRequest { Encounter = QuickEncounter, Party = new List<PlayTestMember> { member } };
		}

		/// <summary>Try in game's quick test fight of an ability: in an encounter (null: QuickEncounter), the character trying it as its line's first level at the level it was opened at (the content's, else 1), with the ability as its first level's pick when picked (else as it is: it has it already), and an ally of the game's joining for an ability that helps allies.</summary>
		public static PlayTestRequest QuickFight(ShowAbility ability, string encounter, bool picked)
		{
			string first = ability.FirstLevelOf?.Invoke(ability.Caster) ?? ability.Caster;
			int level = Math.Max(1, Math.Min(PlayTestMember.MostLevel, ability.LevelOf?.Invoke(ability.Caster) ?? 1));
			PlayTestMember member = new PlayTestMember { Unit = first ?? "", Level = level };
			if (picked)
			{
				member.Pick(1, ability.Id);
			}
			PlayTestRequest request = new PlayTestRequest { Encounter = string.IsNullOrEmpty(encounter) ? QuickEncounter : encounter, Party = new List<PlayTestMember> { member } };
			if (!string.IsNullOrEmpty(ability.Ally) && ability.Ally != first)
			{
				request.Party.Add(new PlayTestMember { Unit = ability.Ally, Level = 1 });
			}
			return request;
		}

		/// <summary>An id as a request carries it: a runtime id (digits only) as a number, anything else as text.</summary>
		public static JSONNode Id(string id)
		{
			if (!string.IsNullOrEmpty(id) && id.Length < 10 && int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
			{
				return number;
			}
			return id ?? "";
		}

		/// <summary>A reply's callback typed (none when not given).</summary>
		private static Action<GameReply> Typed(Action<ShowAnswer> answered, string about, string ability)
		{
			if (answered == null)
			{
				return null;
			}
			return reply => answered(ShowAnswer.From(reply, about, ability));
		}
	}
}
