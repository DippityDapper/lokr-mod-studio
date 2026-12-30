using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The answers a cast gives, as codes the program's language files word (with the record's numbers in their slots).</summary>
	public static class CastAnswers
	{
		/// <summary>The ability was cast and the record says what happened.</summary>
		public const string Done = "done";

		/// <summary>The ability was aimed only (CastRequest.aimOnly): reach, area, target and chances are in the record, nothing was cast.</summary>
		public const string Aimed = "aimed";

		/// <summary>What it was aimed at is out of reach (distance, reach and minReach say by how much).</summary>
		public const string OutOfRange = "out_of_range";

		/// <summary>It can't be aimed at that unit (the wrong side, a unit it can't target) or at a hex (it takes a unit).</summary>
		public const string InvalidTarget = "invalid_target";

		/// <summary>The caster can't use it now (not enough actions, on cooldown) or it is never aimed (a trait).</summary>
		public const string CannotCast = "cannot_cast";

		/// <summary>No unit definition of an id the request names (problems say which).</summary>
		public const string UnknownUnit = "unknown_unit";

		/// <summary>No ability of the id asked for (problems say which).</summary>
		public const string UnknownAbility = "unknown_ability";

		/// <summary>The game's code threw (problems say what).</summary>
		public const string Failed = "failed";
	}

	/// <summary>What a cast's record warns of, as codes.</summary>
	public static class CastWarnings
	{
		/// <summary>The ability is always on (a trait, PASSIVE): it is never cast, so it wasn't aimed.</summary>
		public const string AlwaysOn = "always_on";

		/// <summary>The cast hadn't ended after 30 seconds of game time.</summary>
		public const string NotFinished = "not_finished";

		/// <summary>The caster never used the ability.</summary>
		public const string NotUsed = "not_used";

		/// <summary>It was used, but nobody was hurt, given a status, moved, missed or dodged.</summary>
		public const string NothingFollowed = "nothing_followed";

		/// <summary>A hit did no damage (an ability value read as 0, such as an expression written without expr()).</summary>
		public const string ZeroDamageHit = "zero_damage_hit";

		/// <summary>The ability can't be aimed (a trait or passive).</summary>
		public const string NotAimed = "not_aimed";
	}

	/// <summary>What went wrong in a cast, as codes with a value.</summary>
	public static class CastProblems
	{
		/// <summary>No unit definition of the id in value.</summary>
		public const string UnknownUnit = "unknown_unit";

		/// <summary>No ability of the id in value.</summary>
		public const string UnknownAbility = "unknown_ability";

		/// <summary>A unit's hex (value: column,row) is off the board.</summary>
		public const string OffTheBoard = "off_the_board";

		/// <summary>The game's code threw an exception of the type in value.</summary>
		public const string Exception = "exception";

		/// <summary>The game logged an error during the cast; value is its line, in the game's own words.</summary>
		public const string GameError = "game_error";

		/// <summary>A hex in reach the ability can't be aimed at all the same; value says why (AimReach.Taken, Rock or Line).</summary>
		public const string Blocked = "blocked";
	}

	/// <summary>One problem of a cast: its code (CastProblems) and its value.</summary>
	[Serializable]
	public sealed class CastProblem
	{
		public string code;

		public string value;

		/// <summary>A problem of this code and value.</summary>
		public static CastProblem Of(string code, string value)
		{
			return new CastProblem { code = code, value = value };
		}
	}

	/// <summary>One hit or damage a unit took: when (game frames after the ability was used, 60 a second), the type the game's damage event gives (magical for a hit whose physical damage armor took whole; true damage folded into magical), the physical and the magic-or-true damage read from it (a hit mixing physical and magic damage can't be split from the event: all of it counts as physical), the health lost, the armor broken, and how it came (hit, damage, removehealth).</summary>
	[Serializable]
	public sealed class DamageRecord
	{
		public int frame;

		public string gameType;

		public float physical;

		public float magicOrTrue;

		public float trueDamage;

		public float healthLost;

		public float armorBroken;

		public string by;

		/// <summary>The damage of one game damage event (its type, damage before armor, health lost, armor broken, instigator) at a frame, split as far as the event allows.</summary>
		public static DamageRecord Of(int frame, string gameType, float damage, float lost, float broken, string by)
		{
			DamageRecord record = new DamageRecord { frame = frame, gameType = gameType, healthLost = lost, armorBroken = broken, by = by };
			if (by != "hit" && gameType == "DAMAGE_TRUE")
			{
				record.trueDamage = damage;
				record.magicOrTrue = damage;
			}
			else if (gameType == "DAMAGE_PHYSICAL" || gameType == "DAMAGE_ARMOR")
			{
				record.physical = damage;
			}
			else if (broken > 0)
			{
				record.physical = Math.Min(damage, broken);
				record.magicOrTrue = damage - record.physical;
			}
			else
			{
				record.magicOrTrue = damage;
			}
			return record;
		}
	}

	/// <summary>A status put on a unit by the cast: the modifier's id, its turns (0 or less: until removed), who put it on, and when (game frames after the ability was used).</summary>
	[Serializable]
	public sealed class StatusRecord
	{
		public string status;

		public int turns;

		public string from;

		public int frame;
	}

	/// <summary>How a unit came to move during a cast.</summary>
	public static class CastMoves
	{
		/// <summary>Knocked back away from its user (a push).</summary>
		public const string Pushed = "pushed";

		/// <summary>Knocked back toward its user (a pull).</summary>
		public const string Pulled = "pulled";

		/// <summary>Moved on its own (a walk, a dash, a jump).</summary>
		public const string Moved = "moved";
	}

	/// <summary>One hex a unit moved into during the cast: when (game frames after the ability was used, as it entered it), the hex it left and the one it entered, and how (CastMoves).</summary>
	[Serializable]
	public sealed class MoveRecord
	{
		public int frame;

		public BoardHex from;

		public BoardHex to;

		public string how;
	}

	/// <summary>An ability used during the cast: by whom (a unit's label) and which.</summary>
	[Serializable]
	public sealed class AbilityUse
	{
		public string unit;

		public string ability;

		public int frame;
	}

	/// <summary>What happened to one unit: where it stood (and once it was over, with each hex it moved into: pushed, pulled or on its own), whether it was aimed at or in the area, its chance to be hit, health and armor before and after, damage by type, every hit, statuses put on and taken off, a miss or dodge, whether it died, and when (game frames after the ability was used; -1: never).</summary>
	[Serializable]
	public sealed class UnitRecord
	{
		/// <summary>The unit definition id.</summary>
		public string unit;

		/// <summary>The unit's label in the record: its id, with #2, #3 for later units of the same id.</summary>
		public string label;

		public bool caster;

		public bool ally;

		public BoardHex hex;

		/// <summary>Where it stood once the cast was over (its hex when it never moved).</summary>
		public BoardHex hexAfter;

		/// <summary>Each hex it moved into during the cast, in order.</summary>
		public List<MoveRecord> moves = new List<MoveRecord>();

		/// <summary>Hexes from the caster.</summary>
		public int distance;

		public bool aimedAt;

		/// <summary>In the ability's area as the game shows it to the player (its AOE filter).</summary>
		public bool inArea;

		/// <summary>The chance the ability hits it, 0 to 1, or -1 when the ability always hits (or it isn't aimed at it).</summary>
		public float chanceToHit = -1f;

		public float healthBefore;

		/// <summary>Its most health when the cast began (0 when not known).</summary>
		public float healthMax;

		public float healthAfter;

		public float armorBefore;

		public float armorAfter;

		public float physicalDamage;

		/// <summary>Magic damage, with true damage from hits (the game's event can't tell them apart).</summary>
		public float magicOrTrueDamage;

		/// <summary>True damage the event names as such (a Damage or RemoveHealth action's), a part of magicOrTrueDamage.</summary>
		public float trueDamage;

		public float healthLost;

		public float armorBroken;

		public List<DamageRecord> hits = new List<DamageRecord>();

		public List<StatusRecord> statuses = new List<StatusRecord>();

		public List<string> statusesRemoved = new List<string>();

		/// <summary>The caster's attack on it missed.</summary>
		public bool missed;

		/// <summary>It dodged the caster's attack.</summary>
		public bool dodged;

		public bool killed;

		/// <summary>When the attack missed it or it dodged, or -1.</summary>
		public int missFrame = -1;

		/// <summary>When it died, or -1.</summary>
		public int deathFrame = -1;

		/// <summary>Adds one damage event to its totals and hits.</summary>
		public void Add(DamageRecord hit)
		{
			hits.Add(hit);
			healthLost += hit.healthLost;
			armorBroken += hit.armorBroken;
			physicalDamage += hit.physical;
			magicOrTrueDamage += hit.magicOrTrue;
			trueDamage += hit.trueDamage;
		}
	}

	/// <summary>A unit that joined the fight during the cast (a summon): its unit definition id, the hex it appeared on, when, and when it left the fight (died, or taken away; -1: it stayed).</summary>
	[Serializable]
	public sealed class SummonRecord
	{
		public string unit;

		public BoardHex hex;

		public int frame;

		public int goneFrame = -1;
	}

	/// <summary>What a cast did: the answer (CastAnswers), the ability and the animation it plays, its reach (the hexes it can be aimed at from where the caster stands), its area round what it was aimed at and that hex, each unit's record, the abilities used, the effects and projectiles shown, problems (CastProblems) and warnings (CastWarnings) as codes, and how long it took in game frames, game seconds and real milliseconds.</summary>
	[Serializable]
	public sealed class CastRecord
	{
		public string name;

		public string answer;

		public string caster;

		public string ability;

		/// <summary>The animation the ability names (its AnimationID): what the caster's view plays when it has it.</summary>
		public string animation;

		/// <summary>The ability strikes next to the caster (MELEE).</summary>
		public bool melee;

		/// <summary>The ability helps (POSITIVE_EFFECT): its reach and area are the caster's side's.</summary>
		public bool positive;

		public int seed;

		/// <summary>Hexes from the caster to what it aimed at.</summary>
		public int distance = -1;

		/// <summary>The ability's reach, in hexes (1 for a melee ability).</summary>
		public float reach = -1f;

		/// <summary>The ability's nearest reach, in hexes (0: none).</summary>
		public float minReach;

		/// <summary>The hexes it can be aimed at from the caster's hex (for a melee ability, the hexes next to it).</summary>
		public List<BoardHex> range = new List<BoardHex>();

		/// <summary>The hexes its area covers round what it was aimed at (empty when it has no area).</summary>
		public List<BoardHex> area = new List<BoardHex>();

		/// <summary>Whether it was aimed (target is set).</summary>
		public bool aimed;

		/// <summary>The hex it was aimed at: the unit's, or the hex asked for.</summary>
		public BoardHex target;

		public List<UnitRecord> units = new List<UnitRecord>();

		/// <summary>Abilities used during the cast, in order.</summary>
		public List<AbilityUse> used = new List<AbilityUse>();

		/// <summary>Units that joined the fight during the cast and the rounds after it (summons), in order.</summary>
		public List<SummonRecord> summoned = new List<SummonRecord>();

		/// <summary>The effects and projectiles the fight showed while watching the cast, in order (LookRecorder).</summary>
		public List<LookRecord> looks = new List<LookRecord>();

		public List<CastProblem> problems = new List<CastProblem>();

		public List<string> warnings = new List<string>();

		/// <summary>Game frames from the ability's use to the end of the cast (before any rounds played after).</summary>
		public int castFrames;

		/// <summary>Game frames simulated in all (60 a second).</summary>
		public int frames;

		public float gameSeconds;

		/// <summary>Real time taken, in milliseconds (left out of Signature).</summary>
		public double ms;

		/// <summary>The record of a unit by its label, or null.</summary>
		public UnitRecord Of(string label)
		{
			return units.FirstOrDefault(u => u.label == label);
		}

		/// <summary>The record of the unit on a hex, or null.</summary>
		public UnitRecord At(BoardHex hex)
		{
			return units.FirstOrDefault(u => u.hex == hex);
		}

		/// <summary>The caster's record, or null.</summary>
		public UnitRecord Caster => units.FirstOrDefault(u => u.caster);

		/// <summary>Whether a problem of this code was recorded.</summary>
		public bool Has(string problem)
		{
			return problems.Any(p => p.code == problem);
		}

		/// <summary>The record as JSON without its real time, for comparing two runs.</summary>
		public string Signature()
		{
			double kept = ms;
			ms = 0;
			string json = JsonUtility.ToJson(this);
			ms = kept;
			return json;
		}
	}
}
