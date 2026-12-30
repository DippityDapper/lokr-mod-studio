namespace FixtureMods
{
	/// <summary>Reads a member marked [Obsolete], so its compile reports a deprecation.</summary>
	public static class UsesDeprecated
	{
		/// <summary>The spawn's obsolete initiative flag.</summary>
		public static bool Initiative(SpawnUnitData spawn)
		{
			return spawn.hasInitiative;
		}
	}
}
