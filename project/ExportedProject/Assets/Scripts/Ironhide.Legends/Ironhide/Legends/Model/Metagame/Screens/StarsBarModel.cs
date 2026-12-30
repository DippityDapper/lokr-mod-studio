namespace Ironhide.Legends.Model.Metagame.Screens
{
	/// <summary>The guild's stars bar on the map as it shows (step 6; StarsBar): the stars the guild has, how full the bar is toward the next one (its experience over a star's), and what changed since the bar last looked, which it animates (a star lost, a star gained, experience gained or lost). Runs headless.</summary>
	public sealed class StarsBarModel
	{
		/// <summary>What changed since the bar last looked.</summary>
		public enum Change
		{
			None,
			StarLost,
			StarGained,
			Experience
		}

		private readonly MetagameManager metagame;

		private int seenStars;

		private int seenXp;

		/// <summary>The bar of a metagame's guild, having seen its stars and experience as they are now.</summary>
		public StarsBarModel(MetagameManager metagame)
		{
			this.metagame = metagame;
			seenStars = Guild.Stars;
			seenXp = Guild.Xp;
		}

		private IGuildManager Guild => metagame.GuildManager;

		/// <summary>The stars the guild has.</summary>
		public int Stars => Guild.Stars;

		/// <summary>How full the bar is toward the next star (0 to 1).</summary>
		public float Fill => (float)Guild.Xp / (float)Guild.XpPerStar;

		/// <summary>Looks again and says what changed since the last look, as the bar takes it: a star lost first; then a star gained, unless one is still being shown (then only noted); experience only once the stars are as last seen and none is being shown.</summary>
		public Change Look(bool showingGain)
		{
			int stars = Guild.Stars;
			if (seenStars > stars)
			{
				seenStars = stars;
				return Change.StarLost;
			}
			if (seenStars != stars && !showingGain)
			{
				seenStars = stars;
				return Change.StarGained;
			}
			if (showingGain)
			{
				seenStars = stars;
				return Change.None;
			}
			if (seenXp != Guild.Xp)
			{
				seenXp = Guild.Xp;
				return Change.Experience;
			}
			return Change.None;
		}
	}
}
