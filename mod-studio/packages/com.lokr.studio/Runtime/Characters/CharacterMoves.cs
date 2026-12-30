using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>How the game's AI moves a unit it plays, as the game's own units move: by the game's move skills among its skills (OnThink skills; any of them turns off the plain walk toward an enemy), as the kit's "How it moves" sets them.</summary>
	public static class CharacterMoves
	{
		/// <summary>The game's move skills the ways set, in the order its units list them.</summary>
		public static readonly IReadOnlyList<string> Known = new[] { "keepDistance_ai", "get_in_range_ai", "walk_to_closest_ranged_ai", "walk_to_closest_melee_ai", "disable_default_walk_ai" };

		/// <summary>The ways offered, in the order shown.</summary>
		public static readonly IReadOnlyList<MoveWay> Offered = new[] { MoveWay.Plain, MoveWay.Nearest, MoveWay.Distance, MoveWay.Stays };

		/// <summary>Whether an ability is one of the move skills the ways set.</summary>
		public static bool IsMove(string abilityId)
		{
			return Known.Contains(abilityId);
		}

		/// <summary>The move skills of a way, for a unit whose basic attack is ranged or not.</summary>
		public static List<string> SkillsOf(MoveWay way, bool ranged)
		{
			switch (way)
			{
				case MoveWay.Nearest:
					return ranged ? new List<string> { "get_in_range_ai", "walk_to_closest_ranged_ai" } : new List<string> { "walk_to_closest_melee_ai" };
				case MoveWay.Distance:
					return new List<string> { "keepDistance_ai", "get_in_range_ai", "walk_to_closest_ranged_ai" };
				case MoveWay.Stays:
					return new List<string> { "disable_default_walk_ai" };
				default:
					return new List<string>();
			}
		}

		/// <summary>The way a unit's skills move it: the way whose move skills they hold exactly (in any order; the nearest-enemy walk of either kind), Own for any other mix.</summary>
		public static MoveWay Of(IEnumerable<string> skills, bool ranged)
		{
			HashSet<string> moves = new HashSet<string>((skills ?? Enumerable.Empty<string>()).Where(IsMove), StringComparer.Ordinal);
			foreach (MoveWay way in Offered)
			{
				if (moves.SetEquals(SkillsOf(way, ranged)) || (way == MoveWay.Nearest && moves.SetEquals(SkillsOf(way, !ranged))))
				{
					return way;
				}
			}
			return MoveWay.Own;
		}

		/// <summary>Whether a basic attack is ranged: its behaviour (behaviorOf: the ability's flags, null when unknown) has neither MELEE nor PASSIVE; a melee one when it isn't known.</summary>
		public static bool Ranged(string basicAttack, Func<string, string> behaviorOf)
		{
			string behavior = string.IsNullOrEmpty(basicAttack) || behaviorOf == null ? null : behaviorOf(basicAttack);
			if (behavior == null)
			{
				return false;
			}
			List<string> flags = behavior.Split('|').Select(f => f.Trim()).ToList();
			return !flags.Contains("MELEE") && !flags.Contains("PASSIVE");
		}

		/// <summary>Whether an ability's behaviour flags make it a passive trait.</summary>
		public static bool Passive(string behavior)
		{
			return behavior != null && behavior.Split('|').Any(f => f.Trim() == "PASSIVE");
		}
	}
}
