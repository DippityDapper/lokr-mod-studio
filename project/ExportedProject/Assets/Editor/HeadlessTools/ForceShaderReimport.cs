using UnityEngine;
using UnityEditor;

public static class ForceShaderReimport
{
	public static void Run()
	{
		string[] guids = AssetDatabase.FindAssets("t:Shader");
		int count = 0;
		foreach (string guid in guids)
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
			count++;
		}
		AssetDatabase.SaveAssets();
		AssetDatabase.Refresh();
		Debug.Log($"REIMPORT_DONE: {count} shaders force-reimported");
		EditorApplication.Exit(0);
	}
}
