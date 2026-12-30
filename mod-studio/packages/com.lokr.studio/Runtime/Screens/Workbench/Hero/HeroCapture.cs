using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Utils;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The hero section's steps in the program's pictures of itself (the hero card is shown by placing the column at it, as the pictures are laid out at another height than the batch player's screen) (StudioCapture; alone with -capture-hero), with the base game's Gerald as the new hero's body in a mod of its own: the workbench's entry, the section as it opens, a portrait moved and zoomed and shown bigger, another pose, the recruit offer, writing in German and the hero card, the checks, the picture dialog and a picture used, saved (each portrait checked written at its size, the banner left out without a picture of its own), the modder's own art (-capture-art) with the fight's poses placed, and an enemy's page. Each a picture; a step that fails is logged STUDIO_CAPTURE_FAILED.</summary>
	public static class HeroCapture
	{
		/// <summary>The command-line option that pictures only the hero section's steps.</summary>
		public const string Option = "-capture-hero";

		/// <summary>Shows and pictures the hero section's steps in the capture's mods folder (a mod of their own); failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			StudioMod mod = StudioMods.In(modsFolder).FirstOrDefault(m => m.Id == "hero-capture") ?? StudioMods.Create(modsFolder, "hero-capture", "Hero capture");
			WorkbenchSession ana = WorkbenchSession.New(mod.Root, "Ana the Adventurer", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage workbench = new WorkbenchPage(ana);
			app.Show(workbench);
			yield return Settle(1.2f);
			ThemedButton entry = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Hero section");
			Step(entry != null && entry.gameObject.activeInHierarchy, "the workbench's Portraits, roster, story button", failures);
			yield return Shot(folder, "h01-workbench-entry", failures);
			entry?.onClick.Invoke();
			HeroPage page = app.Page as HeroPage;
			Step(page != null, "the hero section opened", failures);
			if (page == null)
			{
				yield break;
			}
			yield return Until(() => page.Portraits?.Painter != null && page.Portraits.Drawn.Count >= CharacterPortraits.Places.Length - 2, 20f);
			yield return Settle(0.4f);
			Step(page.Portraits.Painter != null && page.Portraits.Painter.CanDraw, "the body drawn for its portraits", failures);
			Step(CharacterPortraits.Places.Where(p => p != PortraitPlace.Initiative && p != PortraitPlace.Turn && CharacterPortraits.DrawnFromBody(p)).All(p => page.Portraits.Drawn.ContainsKey(p)), "every picture place drawn (" + string.Join(", ", page.Portraits.Drawn.Keys) + ")", failures);
			yield return Shot(folder, "h02-hero-section", failures);
			page.Portraits.Select(PortraitPlace.Big);
			page.Portraits.Zoom(PortraitPlace.Big, 1.6);
			page.Portraits.Drag(PortraitPlace.Big, new Vector2(0.12f, -0.08f));
			page.Portraits.Moved();
			yield return Settle(0.4f);
			yield return Shot(folder, "h03-big-placed", failures);
			app.ShowDialog(new HeroPortraitDialog(page.Portraits, ana, PortraitPlace.Big));
			yield return Settle(0.4f);
			yield return Shot(folder, "h03b-bigger", failures);
			app.CloseDialog();
			string pose = page.Portraits.Painter?.Animations.Keys.FirstOrDefault(a => a.StartsWith("Attack", StringComparison.Ordinal)) ?? page.Portraits.Painter?.Animations.Keys.FirstOrDefault();
			if (pose != null)
			{
				page.Portraits.UsePose(pose, 2);
				yield return Settle(0.4f);
				yield return Shot(folder, "h04-pose", failures);
				page.Portraits.UsePose(null, 0);
			}
			page.Details.SetRecruit(true);
			page.Details.StepGold(12);
			page.Details.StepWeight(-2);
			page.Details.AddQuest("TavernNew");
			page.Details.SetLine(RecruitLine.Talk, "Care for a drink, adventurer?");
			page.Details.SetLine(RecruitLine.Text, "Ana looks up from her map. \"Only if it comes with a road out of here.\"");
			page.Details.SetLine(RecruitLine.Join, "The road is yours. Join us.");
			page.Details.SetStory("Ana mapped every road of the forest before she was twenty, and walked most of them twice.");
			yield return Settle(0.3f);
			page.Details.ScrollTo("Recruiting");
			yield return Shot(folder, "h05-recruit", failures);
			page.Details.AddLanguage("de");
			page.Details.SetName("Ana die Abenteurerin");
			page.Details.SetStory("Ana kannte jeden Weg des Waldes, bevor sie zwanzig war.");
			yield return Settle(0.3f);
			page.Details.ScrollTo("Text");
			yield return Shot(folder, "h06-german", failures);
			page.Details.ScrollTo("Hero card preview");
			yield return null;
			Debug.Log("STUDIO_HERO_CAPTURE the column: " + page.Details.Measured());
			UnityEngine.UI.ScrollRect column = app.GetComponentsInChildren<UnityEngine.UI.ScrollRect>().FirstOrDefault(s => s.content.Cast<Transform>().Any(t => t.name == "Hero card"));
			RectTransform card = column == null ? null : column.content.Cast<Transform>().First(t => t.name == "Hero card") as RectTransform;
			if (column != null && card != null)
			{
				column.movementType = UnityEngine.UI.ScrollRect.MovementType.Unrestricted;
				column.velocity = Vector2.zero;
				column.content.anchoredPosition = new Vector2(column.content.anchoredPosition.x, -card.anchoredPosition.y - card.rect.height / 2f - 10f);
			}
			yield return Shot(folder, "h06b-hero-card", failures);
			if (column != null)
			{
				column.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
			}
			page.Details.Write(CharacterText.English);
			page.Details.SetLocked(true);
			yield return Settle(0.3f);
			page.Details.ScrollTo("Checks");
			Step(HeroDetailsPanel.Problems(ana).Any(p => p.Code == CharacterProblems.LockedForever), "locked for good is said", failures);
			yield return Shot(folder, "h07-checks", failures);
			CharacterProblem locked = HeroDetailsPanel.Problems(ana).FirstOrDefault(p => p.Code == CharacterProblems.LockedForever);
			if (locked != null)
			{
				page.Details.Fix(locked);
			}
			string picture = Path.Combine(mod.Root, ModFolders.Source, "art", "ana-portrait.png");
			Directory.CreateDirectory(Path.GetDirectoryName(picture));
			File.WriteAllBytes(picture, ArtPng.Encode(Sample(), System.IO.Compression.CompressionLevel.Fastest));
			page.Portraits.Select(PortraitPlace.Mini);
			app.ShowDialog(new HeroPictureDialog(ana, PortraitPlace.Mini, path => page.Portraits.UsePicture(PortraitPlace.Mini, path)));
			yield return Settle(0.3f);
			yield return Shot(folder, "h08-picture-dialog", failures);
			app.CloseDialog();
			page.Portraits.UsePicture(PortraitPlace.Mini, picture);
			yield return Settle(0.5f);
			yield return Shot(folder, "h09-picture", failures);
			page.Save();
			yield return Settle(0.5f);
			foreach (PortraitSlot slot in Enum.GetValues(typeof(PortraitSlot)))
			{
				string file = Path.Combine(mod.Root, CharacterFiles.ImagesAssets, CharacterIds.PortraitPicture(slot, ana.Draft.UniqueId) + ".png");
				(int width, int height) wanted = CharacterPortraits.Size(CharacterPortraits.PlaceOf(slot));
				(int width, int height)? size = File.Exists(file) ? ArtPortraits.PngSize(file) : null;
				if (!CharacterPortraits.DrawnFromBody(CharacterPortraits.PlaceOf(slot)))
				{
					Step(!size.HasValue, "the " + slot + " portrait left out without a picture of its own (the game shows its emblem)", failures);
					continue;
				}
				Step(size.HasValue && (wanted.width <= 0 ? size.Value.height > 20 : size.Value.width == wanted.width && size.Value.height == wanted.height), "the " + slot + " portrait written at its size (" + (size.HasValue ? size.Value.width + "x" + size.Value.height : "none") + ")", failures);
			}
			yield return Shot(folder, "h10-saved", failures);
			string art = ValueAfter(Environment.GetCommandLineArgs(), WorkbenchCapture.ArtOption);
			if (art != null)
			{
				string why = ana.UseArt(art);
				Step(why == null, "the art " + art + " read" + (why != null ? ": " + why : ""), failures);
				yield return Until(() => ana.ArtReport != null, 30f);
				yield return Settle(1.0f);
				yield return Until(() => page.Portraits?.Painter != null && page.Portraits.Drawn.ContainsKey(PortraitPlace.Turn), 20f);
				yield return Settle(0.5f);
				Step(page.Portraits.Placeable(PortraitPlace.Turn), "the fight's portraits placeable for the modder's art", failures);
				page.Portraits.Select(PortraitPlace.Turn);
				yield return Shot(folder, "h11-own-art", failures);
				page.Save();
				yield return Settle(0.5f);
				string poses = Path.Combine(mod.Root, ana.Draft.Body.Folder.Replace('/', Path.DirectorySeparatorChar));
				Step(File.Exists(Path.Combine(poses, "PortraitTurn", "0.png")) && File.Exists(Path.Combine(poses, "PortraitTurn", CharacterPortraits.PoseNote)), "the turn portrait's own pose written into the art's frames", failures);
			}
			WorkbenchSession troll = WorkbenchSession.New(mod.Root, "Bog Troll", CharacterKind.Enemy, ContentCharacterSource.Game);
			app.Show(new HeroPage(troll));
			yield return Settle(0.3f);
			yield return Shot(folder, "h12-enemy", failures);
			troll.Forget();
			ana.Forget();
		}

		/// <summary>A picture of the capture's own (no game art): a warm gradient with a pale disc, as a modder's portrait stands in.</summary>
		private static ArtImage Sample()
		{
			ArtImage image = ArtPortraits.Gradient(300, 340, new ArtTint(0.95, 0.75, 0.35), new ArtTint(0.55, 0.2, 0.25));
			ArtImage disc = ArtPortraits.Gradient(300, 340, new ArtTint(1, 0.96, 0.85), new ArtTint(0.95, 0.85, 0.7));
			ArtPortraits.Cut(disc, (u, v) => (u - 0.5) * (u - 0.5) + (v - 0.42) * (v - 0.42) * 0.8 < 0.06);
			ArtPortraits.Over(image, disc);
			return image;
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

		/// <summary>Waits for the screen to lay itself out and writes it as name.png (StudioCapture.Shot; failures counts one that couldn't be written).</summary>
		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
		}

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
	}
}
