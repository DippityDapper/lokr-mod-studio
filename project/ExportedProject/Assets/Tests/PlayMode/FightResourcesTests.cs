using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Records what a fight loads from Resources by name, which no asset reference shows (the mod tools project's fight-view data): run by hand, `tools/run-tests.sh playmode FightResourcesTests`.</summary>
public class FightResourcesTests
{
	/// <summary>Where the list goes: one project path per line.</summary>
	public static string ListPath => Path.Combine(Directory.GetParent(Application.dataPath).Parent.FullName, "test-output", "assets", "fight-resources.txt");

	[UnityTearDown]
	public IEnumerator TearDown()
	{
		return FullEncounterPlaythroughTests.UnloadAllScenes();
	}

	/// <summary>Plays the quick test encounter in the fight scene with the AI on every side, then lists every loaded asset that lives in a Resources folder.</summary>
	[UnityTest]
	[Explicit("A recorder for the tools project's data, run by hand.")]
	public IEnumerator RecordResourcesAFightLoads()
	{
#if UNITY_EDITOR
		LogAssert.ignoreFailingMessages = true;
		yield return FullEncounterPlaythroughTests.RunArenaEncounter(true, "combatTest_Quick", false);
		string[] paths = Resources.FindObjectsOfTypeAll<Object>().Select(AssetDatabase.GetAssetPath).Where(path => path.Contains("/Resources/")).Distinct().OrderBy(path => path).ToArray();
		Directory.CreateDirectory(Path.GetDirectoryName(ListPath));
		File.WriteAllLines(ListPath, paths);
		Debug.Log("FIGHT_RESOURCES " + paths.Length + " assets, " + ListPath);
		Assert.IsNotEmpty(paths);
#else
		Assert.Ignore("Needs the Editor's asset database.");
		yield break;
#endif
	}
}
