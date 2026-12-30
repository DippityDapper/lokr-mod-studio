using System.Collections.Generic;
using System.Linq;
using Ironhide.Battlechest.Common.Game.Gameboard;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Ironhide.Legends.Model.Game.Units.ActivityInterfaces;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Where an ability can be aimed from where its user stands, as the game's fight lets a player aim it (MoveAndSkillController): a melee one at the hexes next to it; one aimed at units at those within its cast range counted in hexes, no nearer than its nearest reach; one aimed at a hex at the hexes the game offers (GetValidHexes: within its cast range counted in hexes, the terrain it needs allowing, its nearest reach not held to), never by the straight-line distance BaseActivityInterface.IsPossibleTarget(point) measures, which the game's fight doesn't use and which refused a hex as far as the reach (3 hexes along a row, reach 3) while the reach drew it.</summary>
	public static class AimReach
	{
		/// <summary>A hex in reach the ability needs empty has a unit or a rock on it (or is its user's own).</summary>
		public const string Taken = "taken";

		/// <summary>A hex in reach the ability can't be aimed at holds a rock.</summary>
		public const string Rock = "rock";

		/// <summary>A rock stands on the line from the user to a hex in reach, and the ability needs a clear line.</summary>
		public const string Line = "line";

		/// <summary>The hexes drawn as the ability's reach: those next to the user for a melee one, else those in its cast range the terrain allows (GetValidHexes), no nearer than its nearest reach for one aimed at units (the game holds only units to it), the user's own only for one aimed at itself.</summary>
		public static List<HexGridItem<GameHexGridItemData>> Hexes(Stage stage, Unit caster, MoveAndSkillInterface skill)
		{
			GameHexGrid<GameHexGridItemData> grid = stage.board.HexGrid;
			IEnumerable<HexGridItem<GameHexGridItemData>> hexes = skill.IsMelee ? grid.GetHexsInRange(caster.HexGridItem, 1) : skill.GetValidHexes();
			bool self = skill.AbilityInstance.AbilityBehavior.HasFlag(AbilityBehavior.SELF_TARGET);
			int nearest = skill.TargetsUnits ? Mathf.RoundToInt(skill.AbilityInstance.AbilityCastMinRange) : 0;
			return hexes.Where(hex => hex != null).Where(hex =>
			{
				int distance = grid.Distance(caster.HexGridItem, hex);
				return distance >= nearest && (distance != 0 || self);
			}).ToList();
		}

		/// <summary>Whether an ability aimed at a hex can be aimed at this one, as the game's fight lets a player: one of the hexes it offers (GetValidHexes).</summary>
		public static bool Allows(MoveAndSkillInterface skill, HexGridItem<GameHexGridItemData> hex)
		{
			return hex != null && skill.GetValidHexes().Contains(hex);
		}

		/// <summary>Why a hex within an ability's cast range can't be aimed at all the same (Taken, Rock, Line), or null: one it allows, or one past its reach.</summary>
		public static string Blocked(Stage stage, Unit caster, MoveAndSkillInterface skill, HexGridItem<GameHexGridItemData> hex)
		{
			if (hex == null || Allows(skill, hex))
			{
				return null;
			}
			GameHexGrid<GameHexGridItemData> grid = stage.board.HexGrid;
			HexGridItem<GameHexGridItemData> from = caster.HexGridItem;
			if (grid.Distance(from, hex) > Mathf.RoundToInt(skill.CastRange))
			{
				return null;
			}
			AbilityBehavior behavior = skill.AbilityInstance.AbilityBehavior;
			if (behavior.HasFlag(AbilityBehavior.NEEDS_CLEAR_TERRAIN) && (!hex.data.isPassable || hex == from))
			{
				return hex.data.hasObstacle ? Rock : Taken;
			}
			if (behavior.HasFlag(AbilityBehavior.NEEDS_VALID_TERRAIN) && hex.data.hasObstacle)
			{
				return Rock;
			}
			if (behavior.HasFlag(AbilityBehavior.NEEDS_CLEAR_LINE_OF_SIGHT_EXCEPT_UNITS) && grid.Line(from, hex).Any(h => h.data.hasObstacle))
			{
				return Line;
			}
			return null;
		}
	}
}
