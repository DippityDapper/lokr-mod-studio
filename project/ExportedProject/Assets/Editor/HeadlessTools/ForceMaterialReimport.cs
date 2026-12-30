using UnityEngine;
using UnityEditor;

public static class ForceMaterialReimport
{
	public static void Run()
	{
		string[] paths = AssetDatabase.FindAssets("t:Material")
			.ConvertAll_Paths();

		foreach (string path in paths)
		{
			AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
		}

		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();

		Debug.Log($"REIMPORT_DONE: {paths.Length} materials force-reimported");
		EditorApplication.Exit(0);
	}
}

internal static class GuidArrayExtensions
{
	public static string[] ConvertAll_Paths(this string[] guids)
	{
		string[] result = new string[guids.Length];
		for (int i = 0; i < guids.Length; i++)
		{
			result[i] = AssetDatabase.GUIDToAssetPath(guids[i]);
		}
		return result;
	}
}
