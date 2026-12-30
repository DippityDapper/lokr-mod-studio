using System.Collections;
using System.Reflection;
using System.Runtime.Loader;

/// <summary>The game's own code run without Unity: the compiled Ironhide.Legends.dll loaded into this .NET process (Unity's logger off, the base game's content only, so no Unity engine call is reached) for its KeyValues conversion (KeyValuesConversion, as the Unity builder's KeyValuesJsonCli runs it) and its moddable-game marker.</summary>
static class Kv
{
	/// <summary>Loads the compiled game code (its references from BUILD_DIR, then the game's MANAGED) with Unity's logger switched off, so no Unity engine call is reached by what it logs.</summary>
	static Assembly Load(string buildDir, string managed)
	{
		buildDir = Path.GetFullPath(buildDir);
		managed = Path.GetFullPath(managed);
		AssemblyLoadContext.Default.Resolving += (context, name) =>
		{
			foreach (string dir in new[] { buildDir, managed })
			{
				string path = Path.Combine(dir, name.Name + ".dll");
				if (File.Exists(path)) return context.LoadFromAssemblyPath(path);
			}
			return null;
		};
		var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(buildDir, "Ironhide.Legends.dll"));
		var core = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(managed, "UnityEngine.CoreModule.dll"));
		object logger = core.GetType("UnityEngine.Debug").GetProperty("unityLogger").GetValue(null);
		logger.GetType().GetProperty("logEnabled").SetValue(logger, false);
		return game;
	}

	/// <summary>Writes the moddable-game marker into DATA_DIR with the game's own ModdableGame.WriteMarker (its content API version, the platform).</summary>
	public static int Marker(string buildDir, string managed, string dataDir, string platform)
	{
		var game = Load(buildDir, managed);
		game.GetType("Ironhide.Legends.Model.Content.ModdableGame").GetMethod("WriteMarker").Invoke(null, new object[] { Path.GetFullPath(dataDir), platform });
		Console.WriteLine("marker: " + File.ReadAllText(Path.Combine(dataDir, "moddable-game.json")).Replace("\n", " ").Trim());
		return 0;
	}

	/// <summary>Converts the KeyValues files (or with --localization the text tables) under RESOURCES into OUT as JSON; exit 1 when any file can't be converted.</summary>
	public static int Convert(string buildDir, string managed, string resources, string outDir, bool localization, bool keepFirst)
	{
		var game = Load(buildDir, managed);
		game.GetType("Ironhide.Legends.Model.Content.ContentFileSystem").GetMethod("UseCoreOnly").Invoke(null, null);
		game.GetType("Ironhide.Legends.Model.Content.KeyValuesJson").GetProperty("KeepFirstOfRepeats").SetValue(null, keepFirst);
		var conversion = game.GetType("KeyValuesConversion");
		string root = Path.GetFullPath(resources);
		object files = conversion.GetMethod(localization ? "LocalizationFiles" : "Files").Invoke(null, new object[] { root });
		var results = (IList)conversion.GetMethod(localization ? "ConvertLocalization" : "Convert").Invoke(null, new[] { root, files });
		var result = conversion.GetNestedType("Result");
		int written = 0, problems = 0;
		foreach (object r in results)
		{
			string json = (string)result.GetField("json").GetValue(r);
			string relative = (string)result.GetField("relative").GetValue(r);
			string problem = (string)result.GetField("problem").GetValue(r);
			if (problem != null)
			{
				problems++;
				Console.WriteLine($"  {relative}: {problem}");
			}
			if (json == null) continue;
			string path = Path.Combine(outDir, Path.ChangeExtension(relative, ".json"));
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, json);
			written++;
		}
		Console.WriteLine($"kv{(localization ? " localization" : "")}: {results.Count} files, {written} written, {problems} problems");
		return problems == 0 ? 0 : 1;
	}
}
