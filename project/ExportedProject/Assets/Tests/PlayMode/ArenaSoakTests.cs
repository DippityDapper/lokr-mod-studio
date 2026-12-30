using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

[Explicit("Minutes-long random arena fights; run with -testFilter ArenaSoakTests.")]
public class ArenaSoakTests
{
	/// <summary>A random full arena combat with diversifiers, AI controlling every unit; minutes long.</summary>
	[UnityTest]
	[Timeout(FullEncounterPlaythroughTests.EncounterTimeoutMs)]
	public IEnumerator RandomArenaResolves_AIControlsAllUnits()
	{
		return FullEncounterPlaythroughTests.RunArenaEncounter(aiControlsPlayers: true, combatId: null, withDiversifiers: true);
	}

	/// <summary>A random full arena combat with diversifiers, driven through the player input path; minutes long.</summary>
	[UnityTest]
	[Timeout(FullEncounterPlaythroughTests.EncounterTimeoutMs)]
	public IEnumerator RandomArenaResolves_PlayerInputPath()
	{
		return FullEncounterPlaythroughTests.RunArenaEncounter(aiControlsPlayers: false, combatId: null, withDiversifiers: true);
	}

	/// <summary>Unloads every loaded scene so the next test starts clean.</summary>
	[UnityTearDown]
	public IEnumerator TearDown()
	{
		return FullEncounterPlaythroughTests.UnloadAllScenes();
	}
}
