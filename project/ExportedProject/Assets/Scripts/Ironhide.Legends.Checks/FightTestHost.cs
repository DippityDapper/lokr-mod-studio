#if UNITY_EDITOR
using System;

/// <summary>Readies the editor for the test helpers' headless fights (AbilityTest, EncounterTest), which run on the fight rules alone, as the checks do: each host adds its part (the game's tools: its bundles and a fresh profile, saves isolated; the kit: the game's bundles, and a standalone metagame when none is installed, as in the tools project), and every part runs before each fight.</summary>
public static class FightTestHost
{
	/// <summary>Raised before each fight; a part does nothing when it is done already.</summary>
	public static event Action Readying;

	/// <summary>Runs every host's part.</summary>
	public static void Ready()
	{
		Readying?.Invoke();
	}
}
#endif
