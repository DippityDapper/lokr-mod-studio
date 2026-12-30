using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Utils;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The program's pictures of itself (-capture DIR), in the language -lang names (else English, the language picked last left alone): in a mods folder of its own made for the run (the user's settings left alone), it shows each screen in turn, writes it as a PNG of the size screens are laid out for (ScreenImage, which works in a batch-mode player), and quits; the log says STUDIO_CAPTURE for each picture and STUDIO_CAPTURE_DONE at the end.</summary>
	public static class StudioCapture
	{
		/// <summary>The command-line option naming the folder the pictures go in.</summary>
		public const string Option = "-capture";

		/// <summary>The command-line option that goes on, after the screens, with a running game (started with -dev and -mods the same folder as -capture-mods): reload, a test fight of a mod's character, a swap, leaving.</summary>
		public const string LinkOption = "-capture-link";

		/// <summary>The command-line option naming the (empty) mods folder to use instead of a temporary one, the game's when it goes on with the game.</summary>
		public const string ModsOption = "-capture-mods";

		/// <summary>Whether this run is a capture (-capture on the command line), windowed or not: it makes no sound and opens no system file picker, as in batch mode.</summary>
		public static bool Running => running ?? (running = Folder(Environment.GetCommandLineArgs()) != null).Value;

		private static bool? running;

		/// <summary>The command-line option that takes only the game link's screens' pictures: the play test dialog's, the test controls', the Game panel's (with a port of its own, -studio-port) and Show in game's and Try in game's.</summary>
		public const string LinkScreensOption = "-capture-link-screens";

		/// <summary>How long each step with the game may take, in seconds.</summary>
		public const float GameStep = 120f;

		/// <summary>The folder these command-line arguments name after -capture, as a full path, or null.</summary>
		public static string Folder(IReadOnlyList<string> args)
		{
			for (int i = 0; i + 1 < args.Count; i++)
			{
				if (args[i] == Option)
				{
					return Path.GetFullPath(args[i + 1]);
				}
			}
			return null;
		}

		/// <summary>Shows and pictures the screens (with -capture-stage only the stage set up like a fight's start on the workbench and the ability screen: StageCapture; with -capture-wbfit only the workbench's layout under strain: WorkbenchFitCapture; with -capture-window-size every picture at the window's own size; with -capture-ability-screen only the ability screen's: AbilityScreenCapture; with -capture-live only live changes with the running game: LiveCapture; with -capture-game-panel only the Game panel's steps; with -capture-link-screens only the game link's screens (PlayTestCapture, RunSetupCapture, GameDropdownCapture, ShowInGameCapture); with -capture-game-e2e the whole program with the real game: GameEndToEnd; with -capture-tutorials only the written tutorials' steps, without the game's art: TutorialCapture; with -capture-effects ART only the effects screen and the ability sentence's look: EffectsCapture; with -capture-ai only the AI editor's: AiCapture; with -capture-waysin only the other ways in: WaysInCapture; with -capture-advanced only the advanced ability view: AdvancedCapture; with -capture-soundwords only the sounds and words panels: SoundWordsCapture; with -capture-quickfight only the quick fight: QuickFightCapture; with -capture-anim-details only a character's timing and points: AnimationDetailsCapture; with -capture-hero only a hero's portraits, roster and story: HeroCapture; with -capture-wbart only the workbench's art, size, ability picks, undo and delete fixes: WorkbenchArtCapture; with -capture-chars3 only the characters re-play's fixes: CharactersFixCapture; with -capture-tutorial-overlay only the Tutorials menu and the guided tutorials' overlay: TutorialOverlayCapture; with -capture-report only Report a bug's, against a local stand-in for the report server: ReportCapture): the folder choice, no mods yet, the New mod dialog, two mods (one with a character), that mod's page, New mod with a taken id, the test fight dialog with no game, the settings, the character workbench's (WorkbenchCapture), the ability sentence screen's (AbilitySentenceCapture), the AI editor's (AiCapture), the play test dialog's (PlayTestCapture), the test controls' steps (RunSetupCapture), the other ways in (WaysInCapture), the sounds and words panels (SoundWordsCapture), a hero's portraits, roster and story (HeroCapture), the Tutorials menu and overlay (TutorialOverlayCapture), the Game panel's steps (GameDropdownCapture) and Show in game's and Try in game's with a stand-in game (ShowInGameCapture); with -capture-link goes on with the running game (WithTheGame); then quits (exit code 1 when a picture or a step failed).</summary>
		public static IEnumerator Run(StudioApp app, string folder)
		{
			Directory.CreateDirectory(folder);
			string work = Path.Combine(Path.GetTempPath(), "lokr-studio-capture-" + Guid.NewGuid().ToString("N"));
			string[] args = Environment.GetCommandLineArgs();
			string mods = ValueAfter(args, ModsOption) ?? Path.Combine(work, "LoKR Mods");
			Directory.CreateDirectory(work);
			StudioSettings.Path = Path.Combine(work, "studio-settings.json");
			StudioText.Use(StudioText.CodeToUse(args));
			int failed = 0;
			if (args.Contains(StageCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return StageCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(WorkbenchFitCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return WorkbenchFitCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(AbilityScreenCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return AbilityScreenCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(SoundWordsCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return SoundWordsCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(FilePickerCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return FilePickerCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(AdvancedCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return AdvancedCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(QuickFightCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return QuickFightCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(LiveCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return LiveCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(GameEndToEnd.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return GameEndToEnd.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(LinkScreensOption))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return PlayTestCapture.Run(app, folder, n => failed += n);
				yield return RunSetupCapture.Run(app, folder, n => failed += n);
				yield return GameDropdownCapture.Run(app, folder, mods, n => failed += n);
				yield return ShowInGameCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(GameDropdownCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return GameDropdownCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			string tutorialArt = TutorialCapture.ArtFolder(args);
			if (tutorialArt != null)
			{
				yield return TutorialCapture.Run(app, folder, mods, tutorialArt, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			string effectsArt = ValueAfter(args, EffectsCapture.Option);
			if (effectsArt != null)
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return EffectsCapture.Run(app, folder, mods, effectsArt, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(AiCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return AiCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(WaysInCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return WaysInCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(AnimationDetailsCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return AnimationDetailsCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(CharactersFixCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return CharactersFixCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(WorkbenchArtCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return WorkbenchArtCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(HeroCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return HeroCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(ReportCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return ReportCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			if (args.Contains(TutorialOverlayCapture.Option))
			{
				Directory.CreateDirectory(mods);
				StudioSettings.ModsFolder = mods;
				yield return TutorialOverlayCapture.Run(app, folder, mods, n => failed += n);
				Finish(work, folder, failed);
				yield break;
			}
			app.Show(new FolderPage());
			yield return Shot(folder, "1-folder", ok => failed += ok ? 0 : 1);
			Directory.CreateDirectory(mods);
			StudioSettings.ModsFolder = mods;
			app.Show(new ModsPage(mods));
			yield return Shot(folder, "2-mods-empty", ok => failed += ok ? 0 : 1);
			app.ShowDialog(new NewModDialog(mods, "Bog Raiders"));
			yield return Shot(folder, "3-new-mod", ok => failed += ok ? 0 : 1);
			StudioMod raiders = StudioMods.Create(mods, "bog-raiders", "Bog Raiders");
			StudioMods.Create(mods, "knights-of-ash", "Knights of Ash");
			Directory.CreateDirectory(Path.Combine(raiders.Root, "units"));
			File.WriteAllText(Path.Combine(raiders.Root, "units", "BogTroll.json"), "{\n  \"units\" : {\n    \"BogTroll\" : {\n      \"InheritsFrom\" : \"OrcWarrior\",\n      \"Name\" : \"Bog Troll\"\n    }\n  }\n}\n");
			app.Show(new ModsPage(mods));
			yield return Shot(folder, "4-mods", ok => failed += ok ? 0 : 1);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Shot(folder, "5-mod", ok => failed += ok ? 0 : 1);
			app.ShowDialog(new NewModDialog(mods, "Bog Raiders"));
			yield return Shot(folder, "6-new-mod-taken", ok => failed += ok ? 0 : 1);
			app.ShowDialog(new FightDialog(new[] { "BogTroll" }));
			yield return Shot(folder, "7-fight-no-game", ok => failed += ok ? 0 : 1);
			app.ShowDialog(new SettingsDialog());
			yield return Shot(folder, "8-settings", ok => failed += ok ? 0 : 1);
			app.CloseDialog();
			yield return WorkbenchCapture.Run(app, folder, mods, n => failed += n);
			yield return AbilitySentenceCapture.Run(app, folder, StudioMods.Read(raiders.Root), n => failed += n);
			yield return AiCapture.Run(app, folder, mods, n => failed += n);
			yield return PlayTestCapture.Run(app, folder, n => failed += n);
			yield return RunSetupCapture.Run(app, folder, n => failed += n);
			yield return GameDropdownCapture.Run(app, folder, mods, n => failed += n);
			yield return ShowInGameCapture.Run(app, folder, mods, n => failed += n);
			yield return WaysInCapture.Run(app, folder, mods, n => failed += n);
			yield return SoundWordsCapture.Run(app, folder, mods, n => failed += n);
			yield return HeroCapture.Run(app, folder, mods, n => failed += n);
			yield return TutorialOverlayCapture.Run(app, folder, mods, n => failed += n);
			if (args.Contains(LinkOption))
			{
				yield return WithTheGame(app, folder, raiders, n => failed += n);
			}
			Finish(work, folder, failed);
		}

		/// <summary>Ends the capture: its scratch folder deleted, STUDIO_CAPTURE_DONE logged, the program quit (exit code 1 when anything failed).</summary>
		private static void Finish(string work, string folder, int failed)
		{
			try
			{
				Directory.Delete(work, true);
			}
			catch (IOException exception)
			{
				Debug.LogWarning("STUDIO_CAPTURE left " + work + ": " + exception.Message);
			}
			Debug.Log("STUDIO_CAPTURE_LABELS " + LabelsOff + " buttons shown with their words off their face");
			Debug.Log("STUDIO_CAPTURE_DONE " + folder + (failed > 0 ? " (" + failed + " failed)" : ""));
			Application.Quit(failed > 0 ? 1 : 0);
		}

		/// <summary>Goes on with the running game: connected (the mod's page, Fight with it working), the mods reloaded so the game knows the mod's character, the test fight dialog for it, the fight going on (Swap in working), a game hero swapped in, then the test fight left for the title; each a picture, a step that doesn't happen in time a failure (STUDIO_CAPTURE_FAILED).</summary>
		private static IEnumerator WithTheGame(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			GameLink link = app.Link;
			link.Start();
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			bool ok = false;
			yield return Until(() => link.Connected && link.State.Place == "title", r => ok = r);
			if (!Step(ok, "the game connected at its title", failures))
			{
				yield break;
			}
			yield return Shot(folder, "9-linked", r => failures(r ? 0 : 1));
			GameReply reloaded = null;
			link.Reload(reply => reloaded = reply);
			yield return Until(() => reloaded != null, r => ok = r);
			if (!Step(ok && reloaded.Ok, "the mods reloaded" + (reloaded != null && !reloaded.Ok ? ": " + reloaded.Why : ""), failures))
			{
				yield break;
			}
			yield return Until(() => link.State.Place == "title", r => ok = r);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			app.LinkBar?.Say(StudioText.Get("link.reloaded"), false);
			yield return Shot(folder, "10-reloaded", r => failures(r ? 0 : 1));
			string character = StudioMods.Read(raiders.Root).Characters.FirstOrDefault() ?? "BogTroll";
			app.ShowDialog(new FightDialog(new[] { character }, "combat_swampInvaders"));
			yield return Shot(folder, "11-fight-dialog", r => failures(r ? 0 : 1));
			ThemedButton start = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.label != null && b.label.text == StudioText.Get("fight.start"));
			if (!Step(start != null && start.interactable, "the dialog's Start working", failures))
			{
				yield break;
			}
			start.onClick.Invoke();
			yield return Until(() => link.State.Fighting && link.State.TestFight, r => ok = r);
			if (!Step(ok, "the test fight going on with " + character, failures))
			{
				yield break;
			}
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Shot(folder, "12-fighting", r => failures(r ? 0 : 1));
			GameReply swapped = null;
			link.Swap("RLHumanGeraldLightSeekerLvl1", null, reply => swapped = reply);
			yield return Until(() => swapped != null && link.State.Party.Contains("RLHumanGeraldLightSeekerLvl1"), r => ok = r);
			if (!Step(ok && swapped.Ok, "a hero swapped into the fight" + (swapped != null && !swapped.Ok ? ": " + swapped.Why : ""), failures))
			{
				yield break;
			}
			app.LinkBar?.Say(StudioText.Get("mod.swapped", ("id", "RLHumanGeraldLightSeekerLvl1"), ("out", swapped["out"].Value)), false);
			yield return Shot(folder, "13-swapped", r => failures(r ? 0 : 1));
			GameReply left = null;
			link.Send("leave", null, reply => left = reply);
			yield return Until(() => left != null && link.State.Place == "title", r => ok = r);
			Step(ok && left.Ok, "the test fight left for the title", failures);
			link.Stop();
		}

		/// <summary>Logs a step with the game done, or failed (counted); whether it was done.</summary>
		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
		}

		/// <summary>Waits until a condition holds, at most GameStep seconds; result says whether it did.</summary>
		private static IEnumerator Until(Func<bool> condition, Action<bool> result)
		{
			float deadline = Time.realtimeSinceStartup + GameStep;
			while (!condition() && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			result(condition());
		}

		/// <summary>The value after an option in command-line arguments, as a full path, or null.</summary>
		private static string ValueAfter(IReadOnlyList<string> args, string option)
		{
			for (int i = 0; i + 1 < args.Count; i++)
			{
				if (args[i] == option)
				{
					return Path.GetFullPath(args[i + 1]);
				}
			}
			return null;
		}

		/// <summary>How many times a picture that came out of one colour (nothing of the window drawn) is taken again.</summary>
		public const int BlankRetries = 3;

		/// <summary>Waits for the screen to lay itself out, then writes it as name.png in the folder (a picture of one colour taken again, after a frame, up to BlankRetries times, each logged STUDIO_CAPTURE_RETRY) and logs each button shown with its words off its face (LabelCheck: STUDIO_CAPTURE_LABEL); done says whether it could.</summary>
		internal static IEnumerator Shot(string folder, string name, Action<bool> done)
		{
			for (int i = 0; i < 4; i++)
			{
				yield return null;
			}
			yield return new WaitForEndOfFrame();
			Vector2Int size = PictureSize;
			byte[] png = ScreenImage.Png(size.x, size.y);
			for (int retry = 1; png != null && retry <= BlankRetries && Blank(png); retry++)
			{
				Debug.LogWarning("STUDIO_CAPTURE_RETRY " + name + ": the picture came out of one colour (try " + retry + ")");
				yield return null;
				yield return new WaitForEndOfFrame();
				png = ScreenImage.Png(size.x, size.y);
			}
			if (png == null)
			{
				Debug.LogError("STUDIO_CAPTURE_FAILED " + name + ": no graphics device");
				done(false);
				yield break;
			}
			string path = Path.Combine(folder, name + ".png");
			File.WriteAllBytes(path, png);
			Debug.Log("STUDIO_CAPTURE " + path);
			foreach (string label in LabelCheck.Shown())
			{
				LabelsOff++;
				Debug.LogWarning("STUDIO_CAPTURE_LABEL " + name + ": " + label);
			}
			done(true);
		}

		/// <summary>The command-line option that pictures the window at its own size (else at the canvas's reference size, Ui.Reference).</summary>
		public const string WindowSizeOption = "-capture-window-size";

		/// <summary>The size pictures are taken at: the window's own with WindowSizeOption (outside batch mode), else Ui.Reference.</summary>
		public static Vector2Int PictureSize => !Application.isBatchMode && Environment.GetCommandLineArgs().Contains(WindowSizeOption) && Screen.width >= 16 && Screen.height >= 16 ? new Vector2Int(Screen.width, Screen.height) : new Vector2Int((int)Ui.Reference.x, (int)Ui.Reference.y);

		/// <summary>How many buttons the pictures so far showed with their words off their face (LabelCheck, each logged STUDIO_CAPTURE_LABEL with its picture).</summary>
		public static int LabelsOff { get; private set; }

		/// <summary>Whether a picture is all one colour (a grid of its pixels the same).</summary>
		private static bool Blank(byte[] png)
		{
			Texture2D image = new Texture2D(2, 2, TextureFormat.RGB24, false);
			try
			{
				if (!image.LoadImage(png))
				{
					return false;
				}
				Color32 first = image.GetPixel(0, 0);
				for (int y = 0; y < 16; y++)
				{
					for (int x = 0; x < 16; x++)
					{
						Color32 pixel = image.GetPixel(x * image.width / 16, y * image.height / 16);
						if (pixel.r != first.r || pixel.g != first.g || pixel.b != first.b)
						{
							return false;
						}
					}
				}
				return true;
			}
			finally
			{
				UnityEngine.Object.Destroy(image);
			}
		}
	}
}
