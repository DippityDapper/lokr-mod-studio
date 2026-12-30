using System;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The reason codes the game gives for not doing a fight control, a unit control, a spawn or a command (protocol 4's commandRefused, notHere, unknownCommand, unknownKey, unknownPanel), and those any request may give (busy, waitsForClick, needsAnswer, failed...) (read by GameRefusal: a code with its values), worded in the language in use; a code not known here, or a why that isn't a code (an older game's own words), is shown as GameRefusal.Fallback says it.</summary>
	public static class GameReasons
	{
		/// <summary>The game is changing scenes.</summary>
		public const string Busy = "busy";

		/// <summary>No fight is going on.</summary>
		public const string NotInFight = "notInFight";

		/// <summary>The fight hasn't begun yet or is over (result).</summary>
		public const string FightNotGoingOn = "fightNotGoingOn";

		/// <summary>The fight isn't shown in the fight scene, so it can't start again.</summary>
		public const string NoFightScene = "noFightScene";

		/// <summary>It works only in a test fight.</summary>
		public const string NotTestFight = "notTestFight";

		/// <summary>The room is the encounter's last (room, rooms).</summary>
		public const string NoNextRoom = "noNextRoom";

		/// <summary>The control needs a value (do).</summary>
		public const string NeedsValue = "needsValue";

		/// <summary>The control needs on or off (do).</summary>
		public const string NeedsOn = "needsOn";

		/// <summary>A unit request named no unit.</summary>
		public const string NeedsUnit = "needsUnit";

		/// <summary>No unit's turn to spawn next to: a hex is needed.</summary>
		public const string NeedsHex = "needsHex";

		/// <summary>A value out of its range (do, value, min, max).</summary>
		public const string BadValue = "badValue";

		/// <summary>A control the game doesn't have (do).</summary>
		public const string UnknownDo = "unknownDo";

		/// <summary>No such unit, in the fight (unit) or the game (def).</summary>
		public const string UnknownUnit = "unknownUnit";

		/// <summary>The unit is defeated (unit).</summary>
		public const string UnitDead = "unitDead";

		/// <summary>The unit isn't defeated (unit).</summary>
		public const string NotDead = "notDead";

		/// <summary>The game has no such status (status).</summary>
		public const string UnknownStatus = "unknownStatus";

		/// <summary>The unit hasn't got the status (unit, status).</summary>
		public const string HasNoStatus = "hasNoStatus";

		/// <summary>Not one of player, ai, passive (control).</summary>
		public const string UnknownControl = "unknownControl";

		/// <summary>The game has no such ability (ability).</summary>
		public const string UnknownAbility = "unknownAbility";

		/// <summary>The unit has the ability already (unit, ability).</summary>
		public const string HasAbility = "hasAbility";

		/// <summary>Not one of the sides (side).</summary>
		public const string UnknownSide = "unknownSide";

		/// <summary>A hex that isn't [q, r] (hex).</summary>
		public const string BadHex = "badHex";

		/// <summary>The room's board has no such hex (hex).</summary>
		public const string UnknownHex = "unknownHex";

		/// <summary>No free hex near there.</summary>
		public const string NoFreeHex = "noFreeHex";

		/// <summary>An apply without the mod's folder name (mod).</summary>
		public const string NeedsMod = "needsMod";

		/// <summary>The mods folder has no such mod folder (mod, modsFolder).</summary>
		public const string UnknownMod = "unknownMod";

		/// <summary>A path outside the mod's folder (mod, path).</summary>
		public const string OutsideMod = "outsideMod";

		/// <summary>A swap without the unit to put in.</summary>
		public const string NeedsIn = "needsIn";

		/// <summary>The party has no such hero or unit (hero; swap: unit or def).</summary>
		public const string NotInParty = "notInParty";

		/// <summary>The unit can't join the party (def, reason).</summary>
		public const string CantSwap = "cantSwap";

		/// <summary>A line the game couldn't read (line).</summary>
		public const string BadRequest = "badRequest";

		/// <summary>A request the game doesn't know (request).</summary>
		public const string UnknownRequest = "unknownRequest";

		/// <summary>The game threw doing it (reason).</summary>
		public const string Failed = "failed";

		/// <summary>The game waits for a click on what it shows (layer: unlock, modal, dialog, comic, rewards): close it first (show, playtest).</summary>
		public const string WaitsForClick = "waitsForClick";

		/// <summary>A book asks to choose among several replies, which cinematic skip can't (dialog, answers).</summary>
		public const string NeedsAnswer = "needsAnswer";

		/// <summary>The reason code of a refusal from the game (GameRefusal.Code), or null when it gave words, no reason, or didn't answer.</summary>
		public static string CodeOf(GameReply reply)
		{
			return reply == null || reply.Ok || !reply.FromGame ? null : GameRefusal.Of(reply)?.Code;
		}

		/// <summary>A command didn't run (protocol 4: it refused, a value didn't fit, or it threw; result: the game's words).</summary>
		public const string CommandRefused = "commandRefused";

		/// <summary>A command or key applies elsewhere (where, place).</summary>
		public const string NotHere = "notHere";

		/// <summary>No command of that id (command).</summary>
		public const string UnknownCommand = "unknownCommand";

		/// <summary>No key of that id (key).</summary>
		public const string UnknownKey = "unknownKey";

		/// <summary>No panel of that id (panel).</summary>
		public const string UnknownPanel = "unknownPanel";

		/// <summary>A runCommand named no command.</summary>
		public const string NeedsCommand = "needsCommand";

		/// <summary>The reason code of an answer the game sent (GameRefusal.Code), or null when it did it, gave words or no reason.</summary>
		public static string CodeOf(JSONNode answer)
		{
			return GameRefusal.Of(answer)?.Code;
		}

		/// <summary>Why the game didn't do it, in words in the language in use (Words of its refusal, or the link's words when the game didn't answer); null when it did it.</summary>
		public static string Words(GameReply reply, Func<string, string> unitName = null, string about = null)
		{
			GameRefusal refusal = GameRefusal.Of(reply);
			return refusal == null ? null : Known(refusal, unitName, about) ?? refusal.Words();
		}

		/// <summary>Why an answer the game sent says it didn't do it, in words in the language in use: a known code worded with its values, an unknown code or the game's own words as they came, that it didn't say when it gave nothing; null when it did it.</summary>
		public static string Words(JSONNode answer, Func<string, string> unitName = null, string about = null)
		{
			GameRefusal refusal = GameRefusal.Of(answer);
			return refusal == null ? null : Known(refusal, unitName, about) ?? refusal.Words();
		}

		/// <summary>A fight control's, unit control's or spawn's refusal in words, its code known here worded with its values (a unit's runtime id named by unitName when given, else as it came; the unit the request was about when the refusal names none); null for a code not known here (or none).</summary>
		public static string Known(GameRefusal refusal, Func<string, string> unitName, string about)
		{
			string code = refusal?.FromGame == true ? refusal.Code : null;
			if (code == null)
			{
				return null;
			}
			string unit = refusal.Value("unit") ?? refusal.Value("def") ?? about;
			string named = unit == null ? "" : int.TryParse(unit, out int _) ? unitName?.Invoke(unit) ?? unit : unit;
			switch (code)
			{
				case Busy:
					return StudioText.Get("game.why.busy");
				case NotInFight:
					return StudioText.Get("game.why.not_in_fight");
				case FightNotGoingOn:
					return StudioText.Get("game.why.fight_not_going_on");
				case NoFightScene:
					return StudioText.Get("game.why.no_fight_scene");
				case NotTestFight:
					return StudioText.Get("game.why.not_test_fight");
				case NoNextRoom:
					return StudioText.Get("game.why.no_next_room", ("room", refusal.Value("room", "")), ("rooms", refusal.Value("rooms", "")));
				case NeedsValue:
				case NeedsOn:
				case NeedsUnit:
				case NeedsHex:
					return StudioText.Get("game.why.needs_more", ("code", code));
				case BadValue:
				case "speedOutOfRange":
					return refusal.Has("min") && refusal.Has("max") ? StudioText.Get("game.why.speed_out_of_range", ("value", refusal.Value("value", "")), ("min", refusal.Value("min", "")), ("max", refusal.Value("max", ""))) : null;
				case UnknownDo:
					return StudioText.Get("game.why.unknown_do", ("do", refusal.Value("do", "")));
				case UnknownUnit:
				case "noSuchUnit":
					return StudioText.Get("game.why.no_such_unit", ("unit", named));
				case UnitDead:
					return StudioText.Get("game.why.unit_dead", ("unit", named));
				case NotDead:
					return StudioText.Get("game.why.not_dead", ("unit", named));
				case UnknownStatus:
				case "noSuchStatus":
					return StudioText.Get("game.why.no_such_status", ("status", refusal.Value("status", "")));
				case HasNoStatus:
					return StudioText.Get("game.why.has_no_status", ("unit", named), ("status", refusal.Value("status", "")));
				case UnknownControl:
					return StudioText.Get("game.why.unknown_control", ("control", refusal.Value("control", "")));
				case UnknownAbility:
				case "noSuchAbility":
					return StudioText.Get("game.why.no_such_ability", ("ability", refusal.Value("ability", "")));
				case HasAbility:
					return StudioText.Get("game.why.has_ability", ("unit", named), ("ability", refusal.Value("ability", "")));
				case UnknownSide:
					return StudioText.Get("game.why.unknown_side", ("side", refusal.Value("side", "")));
				case BadHex:
					return StudioText.Get("game.why.bad_hex", ("hex", refusal.Value("hex", "")));
				case UnknownHex:
				case "noSuchHex":
					return StudioText.Get("game.why.no_such_hex", ("hex", refusal.Value("hex", "")));
				case NoFreeHex:
					return StudioText.Get("game.why.no_free_hex");
				case NeedsMod:
				case NeedsIn:
				case BadRequest:
					return StudioText.Get("game.why.needs_more", ("code", code));
				case UnknownMod:
					return StudioText.Get("game.why.unknown_mod", ("mod", refusal.Value("mod", "")));
				case OutsideMod:
					return StudioText.Get("game.why.outside_mod", ("path", refusal.Value("path", "")));
				case NotInParty:
					return StudioText.Get("game.why.not_in_party", ("unit", refusal.Value("hero") ?? named));
				case CantSwap:
					return StudioText.Get("game.why.cant_swap", ("unit", named), ("reason", refusal.Value("reason", "")));
				case UnknownRequest:
					return StudioText.Get("game.why.unknown_request", ("request", refusal.Value("request", refusal.Type)));
				case Failed:
					return StudioText.Get("game.why.failed", ("reason", refusal.Value("reason", "")));
				case WaitsForClick:
					switch (refusal.Value("layer"))
					{
						case GameClicks.Unlock:
							return StudioText.Get("game.why.waits_unlock");
						case GameClicks.Modal:
							return StudioText.Get("game.why.waits_message");
						case GameClicks.Dialog:
							return StudioText.Get("game.why.waits_book");
						case GameClicks.Comic:
							return StudioText.Get("game.why.waits_comic");
						case GameClicks.Rewards:
							return StudioText.Get("game.why.waits_rewards");
						default:
							return StudioText.Get("game.why.waits_click");
					}
				case NeedsAnswer:
					return StudioText.Get("game.why.needs_answer", ("answers", refusal.Value("answers", "")));
				case CommandRefused:
					return StudioText.Get("game.why.command_refused", ("result", refusal.Value("result") ?? refusal.GameWords ?? ""));
				case NotHere:
					return StudioText.Get("game.why.not_here", ("where", CommandWords.Places(refusal.ValueNode("where"))), ("place", CommandWords.Place(refusal.Value("place", ""))));
				case UnknownCommand:
					return StudioText.Get("game.why.unknown_command", ("command", refusal.Value("command", "")));
				case UnknownKey:
					return StudioText.Get("game.why.unknown_key", ("key", refusal.Value("key", "")));
				case UnknownPanel:
					return StudioText.Get("game.why.unknown_panel", ("panel", refusal.Value("panel", "")));
				case NeedsCommand:
					return StudioText.Get("game.why.needs_more", ("code", code));
				default:
					return null;
			}
		}
	}
}
