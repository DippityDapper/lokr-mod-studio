using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>The stats a character's levels set, by the names the game's unit files use: the five the workbench shows (health, armor, damage, move, ranged range) and the ones it keeps under "more", each with the game's default from the unit it inherits (the game's Base, through ICharacterSource).</summary>
	public static class CharacterStats
	{
		/// <summary>Health: hit points (health_max).</summary>
		public const string Health = "health_max";

		/// <summary>Armor: a pool physical damage drains before health (armor_max).</summary>
		public const string Armor = "armor_max";

		/// <summary>Damage: the base of its attacks' damage (baseDamage; attackDamage is baseDamage times bonusDamageMultiplier plus extraDamage).</summary>
		public const string Damage = "baseDamage";

		/// <summary>Move: hexes walked a turn (walkSpeed).</summary>
		public const string Move = "walkSpeed";

		/// <summary>Ranged range: how far its ranged attacks reach, in hexes (rangedAttackRange; melee attacks reach meleeRange).</summary>
		public const string Range = "rangedAttackRange";

		/// <summary>The level stat each level states (1, 2, 3), which the workbench doesn't edit.</summary>
		public const string Level = "level";

		/// <summary>The stats the workbench shows first, in its order.</summary>
		public static readonly IReadOnlyList<string> Main = new[] { Health, Armor, Damage, Move, Range };

		/// <summary>The stats kept under "more", in the order shown: action points, an attack's cost in them, armor regained each turn and when passing the turn, evasion, spell power, initiative bonus, melee reach, damage multiplier and extra damage.</summary>
		public static readonly IReadOnlyList<string> More = new[] { "actionPointsMax", "attackCostAP", "armor_regen_per_turn", "armor_gain_passTurn", "evasion", "spellpower", "initiativeModifier", "meleeRange", "bonusDamageMultiplier", "extraDamage" };

		/// <summary>The stats that can't go below 0 (health, armor, move, ranged range, action points, melee reach); every other one takes negatives (14 of the 27 game units with an initiative bonus have a negative one) and decimals.</summary>
		public static readonly IReadOnlyList<string> Floored = new[] { Health, Armor, Move, Range, "actionPointsMax", "meleeRange" };

		/// <summary>The least a stat can be set to (0 for Floored), or null for none.</summary>
		public static double? Floor(string stat)
		{
			return Floored.Contains(stat) ? 0 : (double?)null;
		}

		/// <summary>Whether a stat is one of the main five.</summary>
		public static bool IsMain(string stat)
		{
			return Main.Contains(stat);
		}

		/// <summary>A stat's value as a whole number when it is one (the files write most stats as whole numbers), else the number.</summary>
		public static double Round(double value)
		{
			return Math.Abs(value - Math.Round(value)) < 1e-9 ? Math.Round(value) : value;
		}
	}

	/// <summary>The usual range of each stat at each level among some of the game's units (its heroes, or its enemies), for the checks to say when a character's value is outside it.</summary>
	public sealed class CharacterStatRanges
	{
		private readonly Dictionary<(string stat, int level), (double min, double max)> ranges = new Dictionary<(string, int), (double, double)>();

		/// <summary>How many units the ranges were taken from.</summary>
		public int Units { get; private set; }

		/// <summary>The ranges of the main stats among these units of the game (each a first level; its levels followed through its next levels, at most three), as the source resolves their stats.</summary>
		public static CharacterStatRanges Of(ICharacterSource source, IEnumerable<string> firstLevels)
		{
			CharacterStatRanges made = new CharacterStatRanges();
			if (source == null || firstLevels == null)
			{
				return made;
			}
			CharacterChain chain = new CharacterChain(null, source);
			foreach (string first in firstLevels)
			{
				List<string> levels = chain.Levels(first);
				if (levels.Count == 0)
				{
					continue;
				}
				made.Units++;
				for (int i = 0; i < levels.Count; i++)
				{
					foreach (string stat in CharacterStats.Main)
					{
						double? value = chain.Stat(levels[i], stat);
						if (value.HasValue)
						{
							made.Note(stat, i + 1, value.Value);
						}
					}
				}
			}
			return made;
		}

		/// <summary>The usual range of a stat at a level (1 to 3), or null when none of the units had it there.</summary>
		public (double min, double max)? Of(string stat, int level)
		{
			return ranges.TryGetValue((stat, level), out (double min, double max) range) ? range : ((double, double)?)null;
		}

		private void Note(string stat, int level, double value)
		{
			ranges[(stat, level)] = ranges.TryGetValue((stat, level), out (double min, double max) range) ? (Math.Min(range.min, value), Math.Max(range.max, value)) : (value, value);
		}
	}
}
