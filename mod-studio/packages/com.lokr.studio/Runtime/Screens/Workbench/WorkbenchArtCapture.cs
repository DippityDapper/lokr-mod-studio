using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ironhide.Legends.Utils;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The workbench's play-test fixes in the program's pictures of itself (alone with -capture-wbart), in a mod of their own with art made here: own art sized as a hero with its file, Open in and Show the folder, Undo and Redo, the body undone; Pick one for a level without abilities that are always on; wrong choices from an older file flagged with their fixes, an always-on card tried, What it always has; the hero page's banner and turn pose; the mod page's Delete and both delete dialogs; art that can't be shown with the way back. Each a picture; a step that fails is logged STUDIO_CAPTURE_FAILED.</summary>
	public static class WorkbenchArtCapture
	{
		/// <summary>The command-line option that pictures only these steps.</summary>
		public const string Option = "-capture-wbart";

		private const string Bloom = "healstalk_healing_bloom_trait";

		/// <summary>Shows and pictures the steps in the capture's mods folder; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			StudioMod mod = StudioMods.Create(modsFolder, "art-fixes", "Art fixes");
			string art = Frames(Path.Combine(Path.GetDirectoryName(modsFolder), "hero-frames"));
			WorkbenchSession ownHero = WorkbenchSession.New(mod.Root, "Tall Hero", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(ownHero);
			app.Show(page);
			yield return Settle(1.2f);
			Step(ownHero.UseArt(art) == null, "the art chosen", failures);
			yield return Until(() => ownHero.ArtReport != null, 30f);
			yield return Settle(1.5f);
			Step(ownHero.SizeShown == 100, "own art sized as tall as a hero (" + ownHero.SizeShown + "%)", failures);
			yield return Shot(folder, "x01-own-art-sized", failures);
			page.Undo();
			yield return Settle(1.2f);
			Step(ownHero.Draft.Body.Kind == BodyKind.Game, "the body undone to Gerald's", failures);
			yield return Shot(folder, "x02-body-undone", failures);
			page.Redo();
			yield return Until(() => ownHero.ArtReport != null, 30f);
			yield return Settle(1.2f);

			app.ShowDialog(page.AbilityPicker(new WorkbenchSlot { Kind = WorkbenchSlotKind.Pick, Level = 1, Index = 0 }));
			TMP_InputField search = app.GetComponentsInChildren<TMP_InputField>().LastOrDefault();
			if (search != null)
			{
				search.text = Bloom.Split('_')[2];
			}
			yield return Shot(folder, "x03-pick-without-always-on", failures);
			app.CloseDialog();

			ownHero.SetPick(0, 0, "shield_of_retribution");
			ownHero.Draft.Picks[0].Add("gerald_rally");
			ownHero.Draft.Picks[1].Add(Bloom);
			ownHero.Touch(WorkbenchChange.Abilities);
			yield return Settle(0.4f);
			page.ToggleProblems();
			Step(ownHero.Problems().Any(p => p.Code == CharacterProblems.AlwaysOnPick) && ownHero.Problems().Any(p => p.Code == CharacterProblems.TooManyPicks), "the wrong choices flagged", failures);
			yield return Shot(folder, "x04-wrong-choices", failures);
			page.ToggleProblems();
			WorkbenchSlot bloom = WorkbenchAbilities.Groups(ownHero.Draft).SelectMany(g => g.Slots).FirstOrDefault(s => s.Ability == Bloom);
			if (bloom != null)
			{
				page.ClickCard(bloom);
				yield return Settle(0.6f);
				yield return Shot(folder, "x05-always-on-tried", failures);
			}
			foreach (CharacterProblem problem in ownHero.Problems().Where(p => p.Code == CharacterProblems.AlwaysOnPick || p.Code == CharacterProblems.TooManyPicks).ToList())
			{
				ownHero.Fix(problem);
			}
			Step(ownHero.Draft.Traits.Contains(Bloom) && ownHero.Draft.Picks[0].Count == 1, "the fixes made", failures);
			yield return Settle(0.3f);
			app.ShowDialog(new AlwaysHasDialog(ownHero));
			yield return Shot(folder, "x06-always-has", failures);
			app.CloseDialog();

			Step(ownHero.Save() == null, "saved", failures);
			HeroPage hero = new HeroPage(ownHero);
			app.Show(hero);
			yield return Until(() => hero.Portraits?.Painter != null && hero.Portraits.Drawn.Count >= CharacterPortraits.Places.Length - 2, 20f);
			yield return Settle(0.5f);
			hero.Portraits.Select(PortraitPlace.Banner);
			yield return Settle(0.3f);
			yield return Shot(folder, "x07-hero-banner", failures);
			hero.Portraits.Select(PortraitPlace.Turn);
			yield return Settle(0.3f);
			yield return Shot(folder, "x08-hero-turn", failures);

			app.Show(new ModPage(StudioMods.Read(mod.Root)));
			yield return Settle(0.3f);
			yield return Shot(folder, "x09-mod-page-delete", failures);
			DeleteDialogs.AskCharacter(app, StudioMods.Read(mod.Root), ownHero.Draft.Id);
			yield return Settle(0.3f);
			yield return Shot(folder, "x10-delete-character", failures);
			app.CloseDialog();
			DeleteDialogs.AskMod(app, StudioMods.Read(mod.Root));
			yield return Settle(0.3f);
			yield return Shot(folder, "x11-delete-mod", failures);
			app.CloseDialog();

			string broken = Path.Combine(Path.GetDirectoryName(modsFolder), "Unsupported.psd");
			File.WriteAllText(broken, "not a Photoshop file");
			WorkbenchSession grub = WorkbenchSession.New(mod.Root, "Bog Grub", CharacterKind.Enemy, ContentCharacterSource.Game);
			Step(grub.UseArt(Frames(Path.Combine(Path.GetDirectoryName(modsFolder), "grub-frames"))) == null, "the grub's frames", failures);
			WorkbenchPage grubPage = new WorkbenchPage(grub);
			app.Show(grubPage);
			yield return Until(() => grub.ArtReport != null, 30f);
			yield return Settle(1.2f);
			Step(grub.UseArt(broken) == null, "art that can't be read chosen", failures);
			yield return Until(() => grub.ArtReport != null, 30f);
			yield return Settle(1.2f);
			yield return Shot(folder, "x12-unusable-art", failures);
			grubPage.Undo();
			yield return Settle(1.5f);
			Step(grub.Draft.Body.Kind == BodyKind.Flipbook, "the frames body back", failures);
			yield return Shot(folder, "x13-unusable-undone", failures);
		}

		/// <summary>A folder of PNG frames (Stand, Attack, Portrait): a tall figure with a head.</summary>
		private static string Frames(string dir)
		{
			ArtImage a = new ArtImage(90, 180), b = new ArtImage(90, 180);
			foreach (ArtImage frame in new[] { a, b })
			{
				PixelFont.Fill(frame, 20, 60, 50, 120, 60, 90, 160, 255);
				PixelFont.Fill(frame, 28, 10, 34, 50, 230, 190, 150, 255);
			}
			PixelFont.Fill(b, 70, 80, 20, 12, 200, 200, 210, 255);
			foreach ((string animation, ArtImage[] frames) in new[] { ("Stand", new[] { a }), ("Attack", new[] { a, b, b, a }), ("Portrait", new[] { a }) })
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
