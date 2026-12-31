using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Builds your mod's bundle of shaders and materials for both platforms the game runs on, into your mod's bundles/Linux and bundles/Windows: My Mod > Build the mod's bundles (it asks for your mod's folder the first time), or in batch mode -executeMethod BuildModBundles.Build -modFolder PATH.</summary>
public static class BuildModBundles
{
	/// <summary>The bundle's name: shaders, a dot, then your mod's id.</summary>
	public const string BundleName = "shaders.my-mod";

	/// <summary>The project folder whose shaders and materials go into the bundle.</summary>
	public const string SourceFolder = "Assets/MyMod";

	/// <summary>Builds the bundle for Linux and Windows into the mod's folder.</summary>
	[MenuItem("My Mod/Build the mod's bundles")]
	public static void Build()
	{
		string mod = Argument("-modFolder") ?? EditorPrefs.GetString("MyMod.modFolder", "");
		if (!Application.isBatchMode && !File.Exists(Path.Combine(mod, "mod.json")))
		{
			mod = EditorUtility.OpenFolderPanel("Your mod's folder (the one holding mod.json)", mod, "");
		}
		if (string.IsNullOrEmpty(mod) || !File.Exists(Path.Combine(mod, "mod.json")))
		{
			throw new ArgumentException("Pick your mod's folder: the one holding mod.json.");
		}
		EditorPrefs.SetString("MyMod.modFolder", mod);
		string[] assets = AssetDatabase.FindAssets("t:Shader t:Material", new[] { SourceFolder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
		if (assets.Length == 0)
		{
			throw new ArgumentException("No shader or material in " + SourceFolder + ".");
		}
		foreach ((string platform, BuildTarget target) in new[] { ("Linux", BuildTarget.StandaloneLinux64), ("Windows", BuildTarget.StandaloneWindows64) })
		{
			string output = Path.Combine(mod, "bundles", platform);
			Directory.CreateDirectory(output);
			AssetBundleBuild bundle = new AssetBundleBuild { assetBundleName = BundleName, assetNames = assets };
			if (BuildPipeline.BuildAssetBundles(output, new[] { bundle }, BuildAssetBundleOptions.ChunkBasedCompression, target) == null)
			{
				throw new InvalidOperationException("The bundle didn't build for " + platform + ": is Unity's " + platform + " Build Support installed (Unity Hub, Installs, Add modules)?");
			}
		}
		Debug.Log("Built " + BundleName + " (" + string.Join(", ", assets) + ") into " + Path.Combine(mod, "bundles") + ", Linux and Windows");
	}

	private static string Argument(string name)
	{
		string[] args = Environment.GetCommandLineArgs();
		int at = Array.IndexOf(args, name);
		return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
	}
}
