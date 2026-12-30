using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Content;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Lokr.Studio
{
	/// <summary>Starts the program inside the game's own player in a moddable copy of the game (Mod Studio built without Unity by the copy's builder, tools/lokr-game.py: its own program, lokr-mod-studio.exe, beside the game's, with a data folder of its own named as the program, so its window's title, settings, prefs and log are its own), or with -studio: the game's first scene is put away before anything in it starts, the program's scene is made in its place with the program in it, and what it found of its theme is logged (STUDIO_UNITYLESS lines); with -studio-check it checks its start and quits (the builder's).</summary>
	public static class StudioInGame
	{
		/// <summary>The command-line option that starts the program instead of the game.</summary>
		public const string Option = "-studio";

		/// <summary>The command-line option that checks the program's start (its theme's pictures, fonts and sounds, its text and tutorials, the game's content) and quits: STUDIO_CHECK PASS or FAIL in the log, exit code 0 or 1 (the copy's builder runs it).</summary>
		public const string CheckOption = "-studio-check";

		/// <summary>The window's size, as the program's own player opens it.</summary>
		public static readonly Vector2Int WindowSize = new Vector2Int(1600, 900);

		/// <summary>The program's own preference saying its window was sized once, so later starts keep the size and mode Unity remembers.</summary>
		public const string WindowSizedKey = "lokr-studio-window-sized";

		/// <summary>How long the check waits for the theme's sounds to load, in seconds.</summary>
		public const float CheckWait = 15f;

		/// <summary>Whether the program took over a game's player in this run (it runs in a moddable copy, or with -studio).</summary>
		public static bool TookOver { get; private set; }

		/// <summary>Whether these command-line arguments start the program instead of the game.</summary>
		public static bool Asked(string[] args)
		{
			return args != null && args.Contains(Option);
		}

		/// <summary>Whether a player of this product name is the program's own: Mod Studio's program in a moddable copy, named as the program (StudioApp.ProgramName) by the builder.</summary>
		public static bool IsProgramsName(string product)
		{
			return product == StudioApp.ProgramName;
		}

		/// <summary>Whether the window is sized as the program's own at this start: on the first start of a player with a window (later starts keep the size and mode the player remembers).</summary>
		public static bool SizesWindow(bool batchMode, bool sizedBefore)
		{
			return !batchMode && !sizedBefore;
		}

		/// <summary>In a player named as the program, or with -studio, once the game's first scene has loaded and before anything in it starts: the program's scene made the active one, the game's scene (and its disclaimer, kept across scenes) taken away, the window sized as the program's own on its first start, the program started in it and its sounds' loading begun.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void TakeOver()
		{
			string[] args = Environment.GetCommandLineArgs();
			if (!(Asked(args) || IsProgramsName(Application.productName)) || SceneManager.GetActiveScene().name == StudioApp.SceneName || Object.FindObjectOfType<StudioApp>() != null)
			{
				return;
			}
			TookOver = true;
			Scene game = SceneManager.GetActiveScene();
			Debug.Log("STUDIO_UNITYLESS taking over the game's first scene " + game.name + " (" + Application.productName + ", " + Application.persistentDataPath + ")");
			Scene studio = SceneManager.CreateScene(StudioApp.SceneName);
			SceneManager.SetActiveScene(studio);
			PutAway(game.GetRootGameObjects());
			PutAway(Object.FindObjectsOfType<DisclaimerMessage>().Select(message => message.transform.root.gameObject).ToArray());
			SceneManager.UnloadSceneAsync(game);
			if (SizesWindow(Application.isBatchMode, PlayerPrefs.HasKey(WindowSizedKey)))
			{
				Screen.SetResolution(WindowSize.x, WindowSize.y, FullScreenMode.Windowed);
				PlayerPrefs.SetInt(WindowSizedKey, 1);
				PlayerPrefs.Save();
			}
			StudioApp app = new GameObject(StudioApp.ProgramName).AddComponent<StudioApp>();
			foreach (string role in StudioTheme.Current.SoundRoles)
			{
				StudioTheme.Current.SoundOf(role);
			}
			app.StartCoroutine(Report(args.Contains(CheckOption)));
		}

		/// <summary>Takes objects away at once, so nothing of them starts.</summary>
		private static void PutAway(GameObject[] objects)
		{
			foreach (GameObject thing in objects)
			{
				if (thing != null)
				{
					thing.SetActive(false);
					Object.DestroyImmediate(thing);
				}
			}
		}

		/// <summary>Logs, a moment after the start, what the program found of its theme: its sprites, fonts (with their atlas and shader) and sounds; with check, then checks the start (Check) and quits.</summary>
		private static IEnumerator Report(bool check)
		{
			yield return new WaitForSecondsRealtime(2f);
			StudioTheme theme = StudioTheme.Current;
			for (float waited = 0f; check && waited < CheckWait && theme.SoundRoles.Any(role => theme.SoundOf(role) == null); waited += 0.25f)
			{
				yield return new WaitForSecondsRealtime(0.25f);
			}
			int sprites = theme.SpriteRoles.Count(role => theme.SpriteOf(role) != null);
			Debug.Log("STUDIO_UNITYLESS sprites " + sprites + " of " + theme.SpriteRoles.Count() + " (from " + StudioTheme.LooseFolder + ")");
			foreach (TMP_FontAsset font in new[] { theme.Body, theme.Heading })
			{
				Debug.Log("STUDIO_UNITYLESS font " + (font == null ? "none" : font.name + ", " + font.characterTable.Count + " letters, atlas " + (font.atlasTexture == null ? "none" : font.atlasTexture.width + "x" + font.atlasTexture.height) + ", shader " + (font.material == null || font.material.shader == null ? "none" : font.material.shader.name)) + (font == TMP_Settings.defaultFontAsset ? " (TextMeshPro's default: the theme's font didn't load)" : ""));
			}
			foreach (string role in theme.SoundRoles)
			{
				AudioClip clip = theme.SoundOf(role);
				Debug.Log("STUDIO_UNITYLESS sound " + role + " " + (clip == null ? "not loaded" : clip.length.ToString("0.00") + " s, " + clip.frequency + " Hz"));
			}
			if (check)
			{
				List<string> problems = Check(theme);
				Debug.Log("STUDIO_CHECK " + (problems.Count == 0 ? "PASS" : "FAIL " + string.Join("; ", problems)) + " (" + Application.productName + ", " + Application.persistentDataPath + ")");
				Application.Quit(problems.Count == 0 ? 0 : 1);
			}
		}

		/// <summary>What is wrong with the program's start, in a few words each (none when it is whole): a picture, font or sound of the theme missing, a font that is TextMeshPro's default (the theme's didn't load), the program's English text or its tutorials missing, or the game's abilities not found in its content.</summary>
		public static List<string> Check(StudioTheme theme)
		{
			List<string> problems = new List<string>();
			List<string> sprites = theme.SpriteRoles.Where(role => theme.SpriteOf(role) == null).ToList();
			if (sprites.Count > 0)
			{
				problems.Add("pictures missing: " + string.Join(", ", sprites));
			}
			foreach ((string role, TMP_FontAsset font) in new[] { ("body", theme.Body), ("heading", theme.Heading) })
			{
				if (font == null || font == TMP_Settings.defaultFontAsset)
				{
					problems.Add("the " + role + " font didn't load");
				}
			}
			List<string> sounds = theme.SoundRoles.Where(role => theme.SoundOf(role) == null).ToList();
			if (sounds.Count > 0)
			{
				problems.Add("sounds missing: " + string.Join(", ", sounds));
			}
			if (StudioText.Source == null || StudioText.Source.Strings.Count == 0)
			{
				problems.Add("no English text");
			}
			if (TutorialLibrary.All.Count == 0)
			{
				problems.Add("no tutorials");
			}
			if (!ContentPackages.WithPackages(ModAbilities.Folder, Resources.LoadAll<TextAsset>(ModAbilities.Folder)).Any())
			{
				problems.Add("the game's abilities weren't found in its content");
			}
			return problems;
		}
	}
}
