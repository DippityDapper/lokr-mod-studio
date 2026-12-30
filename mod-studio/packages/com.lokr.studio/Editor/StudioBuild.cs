using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lokr.Studio.Editor
{
	/// <summary>Builds the program's player (Mono) with only its own scene, under its own name, from its host project: -executeMethod Lokr.Studio.Editor.StudioBuild.Build [-out dir] [-target linux|windows].</summary>
	public static class StudioBuild
	{
		/// <summary>The program's one scene, built from the package where it lies (BuildPlayer takes a scene outside Assets when its package is mutable, as a file: package is).</summary>
		public const string Scene = "Packages/com.lokr.studio/Scenes/Studio.unity";

		/// <summary>The program's product name, so its settings and log are kept apart from the game's.</summary>
		public const string ProductName = "LoKR Mod Studio";

		/// <summary>The program's company name, so its settings and log folder are not the game's (IronhideGameStudio).</summary>
		public const string CompanyName = "LokrModding";

		/// <summary>The executable's name, without its system's extension.</summary>
		public const string ExecutableName = "lokr-mod-studio";

		/// <summary>The width of the window the program opens in.</summary>
		public const int WindowWidth = 1600;

		/// <summary>The height of the window the program opens in.</summary>
		public const int WindowHeight = 900;

		/// <summary>The program's player settings: a resizable 1600x900 window that runs in the background, without Alt+Enter fullscreen or Unity's splash (where the licence allows), on Mono; its version is the package's, set when it is built.</summary>
		private static readonly PlayerSetup ProgramSetup = new PlayerSetup
		{
			Product = ProductName,
			Company = CompanyName,
			ScreenMode = FullScreenMode.Windowed,
			NativeResolution = false,
			Width = WindowWidth,
			Height = WindowHeight,
			Resizable = true,
			RunInBackground = true,
			FullscreenSwitch = false,
			Splash = false,
			SplashLogo = false,
			Backend = ScriptingImplementation.Mono2x,
			Version = ""
		};

		/// <summary>This system's target: windows on Windows, else linux.</summary>
		public static string DefaultTarget => Application.platform == RuntimePlatform.WindowsEditor ? "windows" : "linux";

		/// <summary>The default output folder for a target: output/linux or output/windows in the mod-studio folder holding the package.</summary>
		public static string DefaultOutput(string target)
		{
			UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(StudioBuild).Assembly);
			if (package == null)
			{
				throw new Exception("The Package Manager doesn't know com.lokr.studio, so there is no default output folder (give -out)");
			}
			string folder = Path.GetFullPath(package.resolvedPath).TrimEnd(Path.DirectorySeparatorChar);
			return Path.Combine(Directory.GetParent(folder).Parent.FullName, "output", target);
		}

		/// <summary>Builds the player from the command line's -out and -target, logging STUDIO_BUILD or STUDIO_BUILD_FAILED; in batch mode Unity exits with 0 or 1.</summary>
		public static void Build()
		{
			int code = 0;
			try
			{
				string target = (Value("-target") ?? DefaultTarget).ToLowerInvariant();
				BuildTo(Value("-out") ?? DefaultOutput(target), target);
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_BUILD_FAILED " + exception);
				code = 1;
			}
			if (Application.isBatchMode)
			{
				EditorApplication.Exit(code);
			}
		}

		/// <summary>Builds the player for a target (linux or windows) into a folder, with the program's player settings for the build only (the project's are put back after it); the game's StreamingAssets go in as they are.</summary>
		public static void BuildTo(string output, string target)
		{
			BuildTarget buildTarget = target == "linux" ? BuildTarget.StandaloneLinux64 : target == "windows" ? BuildTarget.StandaloneWindows64 : throw new ArgumentException("-target is linux or windows, not " + target);
			if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene) == null)
			{
				throw new Exception("The program's scene " + Scene + " is not in the project (is com.lokr.studio in its Packages/manifest.json?)");
			}
			string executable = Path.Combine(Path.GetFullPath(output), ExecutableName + (buildTarget == BuildTarget.StandaloneWindows64 ? ".exe" : ".x86_64"));
			PlayerSetup project = PlayerSetup.Current();
			BuildReport report;
			try
			{
				ProgramSetup.Version = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(StudioBuild).Assembly)?.version ?? project.Version;
				ProgramSetup.Apply();
				report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
				{
					scenes = new[] { Scene },
					locationPathName = executable,
					target = buildTarget,
					options = BuildOptions.None
				});
			}
			finally
			{
				project.Apply();
			}
			if (report == null)
			{
				throw new Exception("BuildPlayer gave no report (its error is in the log above)");
			}
			if (report.summary.result != BuildResult.Succeeded)
			{
				throw new Exception("BuildPlayer " + report.summary.result + " with " + report.summary.totalErrors + " errors");
			}
			CopyOwnBundle(executable, buildTarget == BuildTarget.StandaloneWindows64 ? "Windows" : "Linux");
			CopyTutorials(executable);
			CopyExamples(executable);
			Debug.Log("STUDIO_BUILD " + executable + " " + (report.summary.totalSize / (1024 * 1024)) + " MB, " + report.summary.totalTime.TotalSeconds.ToString("F0") + " s");
		}

		/// <summary>Puts our own bundle (lokr-modding: the shader presets' shaders and materials, docs/modding/shader-presets.md) into the player's StreamingAssets as the game's player builds do, from the host's own-bundle folder beside its project (the program then draws effects' shader presets); a warning when the host has none.</summary>
		private static void CopyOwnBundle(string executable, string platform)
		{
			string built = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Application.dataPath)), "own-bundle", platform, "lokr-modding");
			string folder = Path.Combine(Path.GetDirectoryName(executable), Path.GetFileNameWithoutExtension(executable) + "_Data", "StreamingAssets", "AssetBundles", platform);
			if (!File.Exists(built))
			{
				Debug.LogWarning("STUDIO_BUILD no own bundle at " + built + ": the program draws effects without their shader presets");
				return;
			}
			Directory.CreateDirectory(folder);
			File.Copy(built, Path.Combine(folder, "lokr-modding"), true);
			Debug.Log("STUDIO_BUILD own bundle " + built + " into " + folder);
		}

		/// <summary>Puts the written tutorials (the mod-studio folder's docs/tutorials: pages, pictures, example art) beside the program, in its folder's docs/tutorials, where the Tutorials menu finds and opens them (TutorialFiles); a warning when the package has none beside it.</summary>
		private static void CopyTutorials(string executable)
		{
			UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(StudioBuild).Assembly);
			string studio = package == null ? null : Directory.GetParent(Path.GetFullPath(package.resolvedPath).TrimEnd(Path.DirectorySeparatorChar)).Parent.FullName;
			string from = studio == null ? null : Path.Combine(studio, "docs", "tutorials");
			if (from == null || !Directory.Exists(from))
			{
				Debug.LogWarning("STUDIO_BUILD no written tutorials at " + from + ": the Tutorials menu can't open them");
				return;
			}
			string to = Path.Combine(Path.GetDirectoryName(executable), "docs", "tutorials");
			if (Directory.Exists(to))
			{
				Directory.Delete(to, true);
			}
			int files = 0;
			foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
			{
				string into = Path.Combine(to, file.Substring(from.Length).TrimStart(Path.DirectorySeparatorChar));
				Directory.CreateDirectory(Path.GetDirectoryName(into));
				File.Copy(file, into, true);
				files++;
			}
			Debug.Log("STUDIO_BUILD written tutorials " + from + " into " + to + " (" + files + " files)");
		}

		/// <summary>Puts the Examples' art (the package's Examples~ folder: the Pixel Prototype Player's, PVFX Foundry's and Kenney's files and their CREDITS.md) beside the program, in its folder's examples/, where Start from an Example finds it (Lokr.Studio.Examples.ExampleArt); a warning when the package has none.</summary>
		private static void CopyExamples(string executable)
		{
			UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(StudioBuild).Assembly);
			string from = package == null ? null : Path.Combine(Path.GetFullPath(package.resolvedPath), Lokr.Studio.Examples.ExampleArt.PackageFolder);
			if (from == null || !Directory.Exists(from))
			{
				Debug.LogWarning("STUDIO_BUILD no Examples' art at " + from + ": Start from an Example can't make them");
				return;
			}
			string to = Path.Combine(Path.GetDirectoryName(executable), Lokr.Studio.Examples.ExampleArt.PlayerFolder);
			if (Directory.Exists(to))
			{
				Directory.Delete(to, true);
			}
			int files = 0;
			foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
			{
				string into = Path.Combine(to, file.Substring(from.Length).TrimStart(Path.DirectorySeparatorChar));
				Directory.CreateDirectory(Path.GetDirectoryName(into));
				File.Copy(file, into, true);
				files++;
			}
			Debug.Log("STUDIO_BUILD the Examples' art " + from + " into " + to + " (" + files + " files)");
		}

		/// <summary>The command-line value after an argument's name, or null.</summary>
		private static string Value(string name)
		{
			string[] args = Environment.GetCommandLineArgs();
			int index = Array.IndexOf(args, name);
			return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
		}

		/// <summary>The player settings the program's build changes, read from the project before the build and put back after it.</summary>
		private sealed class PlayerSetup
		{
			/// <summary>PlayerSettings.productName.</summary>
			public string Product;

			/// <summary>PlayerSettings.companyName.</summary>
			public string Company;

			/// <summary>PlayerSettings.fullScreenMode.</summary>
			public FullScreenMode ScreenMode;

			/// <summary>PlayerSettings.defaultIsNativeResolution.</summary>
			public bool NativeResolution;

			/// <summary>PlayerSettings.defaultScreenWidth.</summary>
			public int Width;

			/// <summary>PlayerSettings.defaultScreenHeight.</summary>
			public int Height;

			/// <summary>PlayerSettings.resizableWindow.</summary>
			public bool Resizable;

			/// <summary>PlayerSettings.runInBackground.</summary>
			public bool RunInBackground;

			/// <summary>PlayerSettings.allowFullscreenSwitch.</summary>
			public bool FullscreenSwitch;

			/// <summary>PlayerSettings.SplashScreen.show.</summary>
			public bool Splash;

			/// <summary>PlayerSettings.SplashScreen.showUnityLogo.</summary>
			public bool SplashLogo;

			/// <summary>The Standalone scripting backend.</summary>
			public ScriptingImplementation Backend;

			/// <summary>PlayerSettings.bundleVersion, the version the player's Application.version gives.</summary>
			public string Version;

			/// <summary>The project's settings as they are now.</summary>
			public static PlayerSetup Current()
			{
				return new PlayerSetup
				{
					Product = PlayerSettings.productName,
					Company = PlayerSettings.companyName,
					ScreenMode = PlayerSettings.fullScreenMode,
					NativeResolution = PlayerSettings.defaultIsNativeResolution,
					Width = PlayerSettings.defaultScreenWidth,
					Height = PlayerSettings.defaultScreenHeight,
					Resizable = PlayerSettings.resizableWindow,
					RunInBackground = PlayerSettings.runInBackground,
					FullscreenSwitch = PlayerSettings.allowFullscreenSwitch,
					Splash = PlayerSettings.SplashScreen.show,
					SplashLogo = PlayerSettings.SplashScreen.showUnityLogo,
					Backend = PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone),
					Version = PlayerSettings.bundleVersion
				};
			}

			/// <summary>Sets these settings on the project.</summary>
			public void Apply()
			{
				PlayerSettings.productName = Product;
				PlayerSettings.companyName = Company;
				PlayerSettings.fullScreenMode = ScreenMode;
				PlayerSettings.defaultIsNativeResolution = NativeResolution;
				PlayerSettings.defaultScreenWidth = Width;
				PlayerSettings.defaultScreenHeight = Height;
				PlayerSettings.resizableWindow = Resizable;
				PlayerSettings.runInBackground = RunInBackground;
				PlayerSettings.allowFullscreenSwitch = FullscreenSwitch;
				PlayerSettings.SplashScreen.show = Splash;
				PlayerSettings.SplashScreen.showUnityLogo = SplashLogo;
				PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, Backend);
				PlayerSettings.bundleVersion = Version;
			}
		}
	}
}
