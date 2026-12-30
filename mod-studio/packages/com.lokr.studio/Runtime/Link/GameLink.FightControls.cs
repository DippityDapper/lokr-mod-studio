using System;
using System.Globalization;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>What a fightcontrol request asks the game to do to the fight going on (its "do").</summary>
	public static class FightControls
	{
		/// <summary>Starts the fight again from its first room.</summary>
		public const string RestartFight = "restartFight";

		/// <summary>Starts the room being fought again.</summary>
		public const string RestartRoom = "restartRoom";

		/// <summary>Wins the fight.</summary>
		public const string Win = "win";

		/// <summary>Loses the fight.</summary>
		public const string Lose = "lose";

		/// <summary>Defeats every enemy in the room.</summary>
		public const string BeatEnemies = "beatEnemies";

		/// <summary>Goes on to the encounter's next room.</summary>
		public const string NextRoom = "nextRoom";

		/// <summary>Heals every unit of the player's side to full.</summary>
		public const string HealAll = "healAll";

		/// <summary>Refills action points and cooldowns.</summary>
		public const string Refill = "refill";

		/// <summary>Turns unlimited actions on or off ("on").</summary>
		public const string Unlimited = "unlimited";

		/// <summary>Lets the game's AI play the player's side, or stops it ("on").</summary>
		public const string AiPlaysPlayer = "aiPlaysPlayer";

		/// <summary>Pauses the fight, or goes on ("on").</summary>
		public const string Pause = "pause";

		/// <summary>Goes on until the next turn starts, then pauses.</summary>
		public const string Step = "step";

		/// <summary>Sets the game's speed ("value": MinSpeed to MaxSpeed).</summary>
		public const string Speed = "speed";

		/// <summary>The slowest speed the game takes.</summary>
		public const float MinSpeed = 0.25f;

		/// <summary>The fastest speed the game takes.</summary>
		public const float MaxSpeed = 4f;
	}

	/// <summary>What a unit request asks the game to do to one unit of the fight (its "do").</summary>
	public static class UnitControls
	{
		/// <summary>Defeats it.</summary>
		public const string Kill = "kill";

		/// <summary>Brings it back from defeat.</summary>
		public const string Revive = "revive";

		/// <summary>Sets its health ("value").</summary>
		public const string SetHealth = "setHealth";

		/// <summary>Sets its armor ("value").</summary>
		public const string SetArmor = "setArmor";

		/// <summary>Puts a status on it ("status", "turns").</summary>
		public const string AddStatus = "addStatus";

		/// <summary>Takes a status off it ("status").</summary>
		public const string RemoveStatus = "removeStatus";

		/// <summary>Changes who controls it ("control": player, ai, passive).</summary>
		public const string Control = "control";

		/// <summary>Gives it an ability ("ability").</summary>
		public const string GiveAbility = "giveAbility";
	}

	/// <summary>The game's answer to a fight control, a unit control or a spawn: whether it did it, why not (its reason code, and the reason in words in the language in use: GameReasons), and for a spawn the new unit's runtime id.</summary>
	public sealed class GameControlReply
	{
		/// <summary>The answer as it came (or the link's own when it didn't reach the game).</summary>
		public GameReply Reply { get; private set; }

		/// <summary>Whether the game did it.</summary>
		public bool Ok => Reply.Ok;

		/// <summary>The game's reason code (notInFight, unknownUnit, ...), or null when it did it or gave words instead of a code.</summary>
		public string Code => Ok ? null : GameReasons.CodeOf(Reply);

		/// <summary>Why not, in words in the language in use (a code worded, the game's own words as they came, or the link's), or null when it did it.</summary>
		public string Why => Ok ? null : GameReasons.Words(Reply);

		/// <summary>A spawn's new unit (its runtime id), or null.</summary>
		public string Unit => Ok ? GameState.Text(Reply["unit"]) : null;

		/// <summary>The typed answer of a reply.</summary>
		public static GameControlReply Of(GameReply reply)
		{
			return new GameControlReply { Reply = reply };
		}
	}

	/// <summary>The link's fight controls (the protocol's batch 1: fightcontrol, unit, spawn), each answered with a GameControlReply.</summary>
	public sealed partial class GameLink
	{
		/// <summary>Asks the game to do one of FightControls to the fight going on (one without "on" or "value": restart, win, lose, beat the enemies, next room, heal all, refill, step).</summary>
		public int FightControl(string what, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["do"] = what ?? "";
			return Send("fightcontrol", fields, Typed(answered));
		}

		/// <summary>Asks the game to turn one of FightControls on or off (unlimited, aiPlaysPlayer, pause).</summary>
		public int FightControl(string what, bool on, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["do"] = what ?? "";
			fields["on"] = on;
			return Send("fightcontrol", fields, Typed(answered));
		}

		/// <summary>Asks the game to run at a speed (kept between FightControls.MinSpeed and MaxSpeed).</summary>
		public int FightSpeed(float speed, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["do"] = FightControls.Speed;
			fields["value"] = Math.Max(FightControls.MinSpeed, Math.Min(FightControls.MaxSpeed, speed));
			return Send("fightcontrol", fields, Typed(answered));
		}

		/// <summary>Asks the game to defeat a unit of the fight (its runtime id).</summary>
		public int KillUnit(string unit, Action<GameControlReply> answered)
		{
			return UnitControl(unit, UnitControls.Kill, null, answered);
		}

		/// <summary>Asks the game to bring a defeated unit back.</summary>
		public int ReviveUnit(string unit, Action<GameControlReply> answered)
		{
			return UnitControl(unit, UnitControls.Revive, null, answered);
		}

		/// <summary>Asks the game to set a unit's health.</summary>
		public int SetUnitHealth(string unit, int health, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["value"] = health;
			return UnitControl(unit, UnitControls.SetHealth, fields, answered);
		}

		/// <summary>Asks the game to set a unit's armor.</summary>
		public int SetUnitArmor(string unit, int armor, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["value"] = armor;
			return UnitControl(unit, UnitControls.SetArmor, fields, answered);
		}

		/// <summary>Asks the game to put a status on a unit for some turns.</summary>
		public int AddUnitStatus(string unit, string status, int turns, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["status"] = status ?? "";
			fields["turns"] = turns;
			return UnitControl(unit, UnitControls.AddStatus, fields, answered);
		}

		/// <summary>Asks the game to take a status off a unit.</summary>
		public int RemoveUnitStatus(string unit, string status, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["status"] = status ?? "";
			return UnitControl(unit, UnitControls.RemoveStatus, fields, answered);
		}

		/// <summary>Asks the game to change who controls a unit (FightSides: player, ai, passive).</summary>
		public int SetUnitControl(string unit, string control, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["control"] = control ?? "";
			return UnitControl(unit, UnitControls.Control, fields, answered);
		}

		/// <summary>Asks the game to give a unit an ability.</summary>
		public int GiveUnitAbility(string unit, string ability, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["ability"] = ability ?? "";
			return UnitControl(unit, UnitControls.GiveAbility, fields, answered);
		}

		/// <summary>Asks the game to put a new unit (a unit id) into the fight on a side, controlled by the player, the AI or no one, on a hex (null: next to the unit whose turn it is); the answer's Unit is its runtime id.</summary>
		public int Spawn(string def, string side, string control, (int x, int y)? hex, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["def"] = def ?? "";
			fields["side"] = side ?? FightSides.Enemy;
			if (!string.IsNullOrEmpty(control))
			{
				fields["control"] = control;
			}
			if (hex.HasValue)
			{
				JSONArray at = new JSONArray();
				at.Add(hex.Value.x);
				at.Add(hex.Value.y);
				fields["hex"] = at;
			}
			return Send("spawn", fields, Typed(answered));
		}

		/// <summary>A unit request: one of UnitControls on a unit, with its fields.</summary>
		private int UnitControl(string unit, string what, JSONObject extra, Action<GameControlReply> answered)
		{
			JSONObject fields = new JSONObject();
			fields["unit"] = RuntimeId(unit);
			fields["do"] = what;
			if (extra != null)
			{
				foreach (System.Collections.Generic.KeyValuePair<string, JSONNode> field in extra.Linq)
				{
					fields[field.Key] = field.Value;
				}
			}
			return Send("unit", fields, Typed(answered));
		}

		/// <summary>A runtime id as the game wrote it: a number when it reads as one, else its text.</summary>
		private static JSONNode RuntimeId(string unit)
		{
			if (int.TryParse(unit, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
			{
				return number;
			}
			return unit ?? "";
		}

		/// <summary>A callback of the typed answer, as one of the plain answer.</summary>
		private static Action<GameReply> Typed(Action<GameControlReply> answered)
		{
			if (answered == null)
			{
				return null;
			}
			return reply => answered(GameControlReply.Of(reply));
		}
	}
}
