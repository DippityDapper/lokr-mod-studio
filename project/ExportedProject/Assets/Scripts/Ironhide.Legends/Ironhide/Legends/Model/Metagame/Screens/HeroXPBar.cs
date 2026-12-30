namespace Ironhide.Legends.Model.Metagame.Screens
{
	/// <summary>A roster hero's experience as the hero panels' bars show it (step 1; UIHeroRoomSmallXPBar, UIHeroRoomBigXPBar): its level and maximum, how far its experience is through its level's bracket (HeroRosterManager.XP_BRACKETS; none at its maximum level), the big bar's fill over every level, which of the bar's skills it has reached, and its rank. Runs headless.</summary>
	public sealed class HeroXPBar
	{
		public int level;

		public int maxLevel;

		public int xp;

		private HeroRosterManager.HeroRosterXPBracket bracket;

		private HeroXPBar()
		{
		}

		/// <summary>Whether it is at its maximum level (the small bar then shows full).</summary>
		public bool AtMaxLevel => level == maxLevel;

		/// <summary>How far its experience is through its level's bracket (0 to 1), or 0 at its maximum level.</summary>
		public float BracketFill => level < maxLevel ? (float)(xp - bracket.min) / (float)bracket.width : 0f;

		/// <summary>The big bar's levels done: each level an equal part of the bar.</summary>
		public float LevelsFill => 1f / (float)maxLevel * (float)level;

		/// <summary>The big bar's fill: the levels done, then the part of the next one its bracket's experience fills.</summary>
		public float Fill => LevelsFill + (level < maxLevel ? 1f / (float)maxLevel * (float)(xp - bracket.min) / (float)bracket.width : 0f);

		/// <summary>The rank the small bar shows (its level counted from one).</summary>
		public int Rank => level + 1;

		/// <summary>Whether it has reached the bar's skill at an index (the big bar grays the others).</summary>
		public bool Reached(int skill)
		{
			return skill <= level - 1;
		}

		/// <summary>A roster hero's bar.</summary>
		public static HeroXPBar Of(IHeroRosterManager roster, string heroId)
		{
			int level = roster.GetHeroLevel(heroId);
			int maxLevel = roster.GetHeroMaxLevel(heroId);
			return new HeroXPBar
			{
				level = level,
				maxLevel = maxLevel,
				xp = roster.GetXP(heroId),
				bracket = level < maxLevel ? HeroRosterManager.XP_BRACKETS[level] : default(HeroRosterManager.HeroRosterXPBracket)
			};
		}
	}
}
