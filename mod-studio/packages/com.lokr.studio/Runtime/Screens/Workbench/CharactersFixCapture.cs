using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ironhide.Legends.Utils;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The characters re-play's fixes in the program's pictures of itself (alone with -capture-chars3), in a mod of their own with art made here: an always-on game ability whose animation the body lacks said among the problems and in What it always has, a level's number kept with its word; a frames body opened again still watched; art that can't be used said first, its long name kept whole; the guide's folded sections showing what they hold; the hero section's previews with what the game's frames cover; timing and points with its timeline across the panel; a quick fight's number badges; Your mods with what next; a missing art program; the guide not offered under a tutorial. Each a picture; a step that fails is logged STUDIO_CAPTURE_FAILED.</summary>
	public static class CharactersFixCapture
	{
		/// <summary>The command-line option that pictures only these steps.</summary>
		public const string Option = "-capture-chars3";

		private const string Bloom = "healstalk_healing_bloom_trait";

		/// <summary>Shows and pictures the steps in the capture's mods folder; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			StudioMod mod = StudioMods.Create(modsFolder, "replay-fixes", "Replay fixes");
			string art = Frames(Path.Combine(Path.GetDirectoryName(modsFolder), "hero-frames"), 90, 180);
			WorkbenchSession ownHero = WorkbenchSession.New(mod.Root, "Test Hero", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(ownHero);
			app.Show(page);
			yield return Settle(1.2f);
			Step(ownHero.UseArt(art) == null, "the art chosen", failures);
			yield return Until(() => ownHero.ArtReport != null, 30f);
			yield return Settle(1.5f);
			ownHero.SetTrait(0, Bloom);
			yield return Until(() => ownHero.BodyPlays != null, 20f);
			yield return Settle(0.8f);
			Step(ownHero.AnimationProblems(Bloom).Any() || ownHero.BodyProblems(Bloom).Any(p => p.Code == BodyNeedChecks.StepsFallback), "Bloom's animations said missing or played by stand-ins", failures);
			page.ToggleProblems();
			yield return Settle(0.4f);
			yield return Shot(folder, "c01-problems-bloom-level", failures);
			page.ToggleProblems();
			app.ShowDialog(new AlwaysHasDialog(ownHero));
			yield return Shot(folder, "c02-always-has-bloom", failures);
			app.CloseDialog();

			Step(ownHero.Save() == null, "the hero saved", failures);
			HeroPage hero = new HeroPage(ownHero);
			app.Show(hero);
			yield return Until(() => hero.Portraits?.Painter != null && hero.Portraits.Drawn.Count >= CharacterPortraits.Places.Length - 2, 20f);
			yield return Settle(0.6f);
			yield return Shot(folder, "c03-hero-portraits-covered", failures);
			app.Show(new AnimationDetailsPage(ownHero, "Attack"));
			yield return Settle(2f);
			yield return Shot(folder, "c04-timing-timeline", failures);

			string grubArt = Frames(Path.Combine(Path.GetDirectoryName(modsFolder), "grub-frames"), 60, 120);
			WorkbenchSession grub = WorkbenchSession.New(mod.Root, "Bog Grub", CharacterKind.Enemy, ContentCharacterSource.Game);
			Step(grub.UseArt(grubArt) == null, "the grub's frames", failures);
			yield return Until(() => grub.ArtReport != null, 30f);
			Step(grub.Save() == null, "the grub saved", failures);
			string grubId = grub.Draft.Id;
			grub.Forget();
			grub = WorkbenchSession.Of(mod.Root, grubId, ContentCharacterSource.Game);
			Step(grub.Watcher != null && grub.ArtSource != null, "the frames body watched again when opened", failures);
			WorkbenchPage grubPage = new WorkbenchPage(grub);
			app.Show(grubPage);
			yield return Until(() => grub.ArtReport != null, 30f);
			yield return Settle(1.2f);
			yield return Shot(folder, "c05-frames-reopened", failures);
			string broken = Path.Combine(Path.GetDirectoryName(modsFolder), "Unsupported-paint-from-another-program.psd");
			File.WriteAllText(broken, "not a Photoshop file");
			Step(grub.UseArt(broken) == null, "art that can't be read chosen", failures);
			yield return Until(() => grub.ArtReport != null, 30f);
			yield return Settle(1.2f);
			yield return Shot(folder, "c06-unusable-art-first", failures);
			grubPage.Undo();
			yield return Settle(1.2f);

			WorkbenchPage guided = new WorkbenchPage(ownHero);
			app.Show(guided);
			yield return Settle(1f);
			guided.WaysIn.SetGuiding(true);
			guided.WaysIn.GoTo(GuideStep.Abilities);
			yield return Settle(1f);
			yield return Shot(folder, "c07-guide-folded-summaries", failures);
			guided.WaysIn.SetGuiding(false);
			yield return Settle(0.5f);

			app.Show(new ModsPage(modsFolder));
			yield return Settle(0.5f);
			yield return Shot(folder, "c08-mods-what-next", failures);
			app.ShowDialog(new ProgramMissingDialog("Aseprite", Path.Combine(Path.GetDirectoryName(modsFolder), "test-hero.aseprite")));
			yield return Shot(folder, "c09-program-missing", failures);
			app.CloseDialog();

			QuickFightSession fight = QuickFightSession.For(modsFolder, QuickFightSession.Gerald, null);
			QuickFightPage quick = new QuickFightPage(fight, () => app.Show(new ModsPage(modsFolder)));
			app.Show(quick);
			yield return Until(() => quick.Waiting || fight.Fight == null || fight.Fight.Over, 40f);
			yield return Settle(0.5f);
			yield return Shot(folder, "c10-quick-fight-badges", failures);

			StudioSettings.GuideOffered = false;
			WorkbenchSession first = WorkbenchSession.New(mod.Root, "First Hero", CharacterKind.Hero, ContentCharacterSource.Game);
			Tutorials.Start("first_character", true);
			app.Show(new WorkbenchPage(first));
			yield return Settle(1.2f);
			Step(!app.GetComponentsInChildren<ThemedButton>().Any(b => b.name == "Guide me yes"), "no guide offer under the tutorial", failures);
			yield return Shot(folder, "c11-tutorial-no-offer", failures);
			Tutorials.Close();
			first.Forget();
		}

		/// <summary>A folder of PNG frames (Stand, Attack): a figure with a head, this wide and tall.</summary>
		private static string Frames(string dir, int width, int height)
		{
			ArtImage a = new ArtImage(width, height), b = new ArtImage(width, height);
			foreach (ArtImage frame in new[] { a, b })
			{
				PixelFont.Fill(frame, width / 5, height / 3, width * 3 / 5, height * 2 / 3, 60, 90, 160, 255);
				PixelFont.Fill(frame, width * 3 / 10, height / 18, width * 2 / 5, height / 3, 230, 190, 150, 255);
			}
			PixelFont.Fill(b, width * 3 / 4, height * 4 / 9, width / 5, height / 15, 200, 200, 210, 255);
			foreach ((string animation, ArtImage[] frames) in new[] { ("Stand", new[] { a }), ("Attack", new[] { a, b, b, a, b, a }) })
			{
				Directory.CreateDirectory(Path.Combine(dir, animation));
				for (int i = 0; i < frames.Length; i++)
				{
					ArtPng.Save(frames[i], Path.Combine(dir, animation, i + ".png"), System.IO.Compression.CompressionLevel.Fastest);
				}
			}
			return dir;
		}

		private static void Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
		}

		private static IEnumerator Settle(float seconds)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}

		private static IEnumerator Until(Func<bool> condition, float seconds)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (!condition() && Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}

		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			for (int i = 0; i < 4; i++)
			{
				yield return null;
			}
			yield return new WaitForEndOfFrame();
			byte[] png = ScreenImage.Png((int)Ui.Reference.x, (int)Ui.Reference.y);
			if (png == null)
			{
				Debug.LogError("STUDIO_CAPTURE_FAILED " + name + ": no graphics device");
				failures(1);
				yield break;
			}
			File.WriteAllBytes(Path.Combine(folder, name + ".png"), png);
			Debug.Log("STUDIO_CAPTURE " + name);
		}
	}
}
