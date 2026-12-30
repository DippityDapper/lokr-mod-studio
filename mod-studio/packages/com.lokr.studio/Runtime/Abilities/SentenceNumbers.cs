namespace Lokr.Studio.Abilities
{
	/// <summary>The numbers a modder may type into the ability sentence's slots, beside their choices (B1), as the game copes with them: reach and area in hexes, a line's width, a cone's angle, push and pull hexes, a sized status's strength, a status's turns (or for good), cooldown, cost and amounts.</summary>
	public static class SentenceNumbers
	{
		/// <summary>The most hexes a reach, an area's size or a push or pull is typed to (wider than any of the game's boards).</summary>
		public const int MostHexes = 20;

		/// <summary>The most turns a status, or a cooldown, is typed to.</summary>
		public const int MostTurns = 99;

		/// <summary>The most action points a cost is typed to.</summary>
		public const int MostCost = 20;

		/// <summary>The most a typed amount, or a status's damage or armor added, can be.</summary>
		public const int MostAmount = 999;

		/// <summary>An ability's reach in hexes.</summary>
		public static NumberRule Reach => NumberRule.Wholes(1, MostHexes);

		/// <summary>An area's size: a circle's or cone's radius, a line's length, in hexes.</summary>
		public static NumberRule AreaSize => NumberRule.Wholes(1, MostHexes);

		/// <summary>A line's width in hexes.</summary>
		public static NumberRule LineWidth => NumberRule.Wholes(1, 10);

		/// <summary>A cone's angle in degrees.</summary>
		public static NumberRule ConeAngle => NumberRule.Wholes(1, 360);

		/// <summary>How many hexes a push or pull moves its unit.</summary>
		public static NumberRule Distance => NumberRule.Wholes(1, MostHexes);

		/// <summary>A sized status's strength: walk speed taken (Slow, up to 20), damage or armor added.</summary>
		public static NumberRule Size(StatusKind status)
		{
			return NumberRule.Wholes(1, status == StatusKind.Slow ? 20 : MostAmount);
		}

		/// <summary>A status's turns, or −1 (its words) for one that never runs out.</summary>
		public static NumberRule Turns => NumberRule.Wholes(1, MostTurns).With(AbilitySentence.ForGood, StudioText.Get("abilities.word.for_good"));

		/// <summary>Turns before an ability can be used again (0: on the next turn).</summary>
		public static NumberRule Cooldown => NumberRule.Wholes(0, MostTurns);

		/// <summary>Action points an ability costs (0: free).</summary>
		public static NumberRule Cost => NumberRule.Wholes(0, MostCost);

		/// <summary>An amount's number: a flat amount from 0, a bonus over its user's Damage either way.</summary>
		public static NumberRule Amount(bool fromAttack)
		{
			return NumberRule.Wholes(fromAttack ? -MostAmount : 0, MostAmount);
		}
	}
}
