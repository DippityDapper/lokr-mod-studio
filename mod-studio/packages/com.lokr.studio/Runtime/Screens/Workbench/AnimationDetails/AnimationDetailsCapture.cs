using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The animation details' steps in the program's pictures of itself (StudioCapture with -capture-anim-details, alone): a new hero drawn from the art -capture-art names on the workbench with its attack picked (the way in), the details of its attack playing beside an orc warrior (hurt on the hit), a frame held on the hit, the hit moved to another frame, onion skin, a point dragged into place, a ground shadow, the feet lined up, the speed changed, the picture of every animation (written beside the pictures too), the attack tried with the game's rules, and a game unit's body (read only). Each a picture; a step that fails logged STUDIO_CAPTURE_FAILED.</summary>
	public static class AnimationDetailsCapture
	{
		/// <summary>The command-line option that pictures only these steps.</summary>
		public const string Option = "-capture-anim-details";

		/// <summary>Shows and pictures the steps in a new mod of the capture's mods folder; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			string art = After(Environment.GetCommandLineArgs(), WorkbenchCapture.ArtOption);
			StudioMod mod = StudioMods.Create(modsFolder, "timing-test", "Timing test");
			if (!Step(art != null, "the art to draw from given with " + WorkbenchCapture.ArtOption, failures))
			{
				yield break;
			}
			string copy = Path.Combine(Path.GetDirectoryName(modsFolder) ?? modsFolder, "art", Path.GetFileName(art));
			Directory.CreateDirectory(Path.GetDirectoryName(copy));
			File.Copy(art, copy, true);
			WorkbenchSession ana = WorkbenchSession.New(mod.Root, "Ana the Adventurer", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage bench = new WorkbenchPage(ana);
			app.Show(bench);
			yield return Settle(1.2f);
			string why = ana.UseArt(copy);
			Step(why == null, "the art read" + (why != null ? ": " + why : ""), failures);
			yield return Until(() => ana.ArtReport != null, 30f);
			yield return Until(() => bench.View != null && bench.View.Character != null && bench.View.Character.Body == UnitBodies.ModFlipbook, 10f);
			yield return Settle(0.6f);
			bench.PlayAnimation("Attack", WorkbenchAnimations.Label("Attack"));
			yield return Settle(0.4f);
			ScrollTo(app, "Animation details");
			Step(app.GetComponentsInChildren<ThemedButton>().Any(b => b.name == "Animation details"), "the selected animation offers its timing and points", failures);
			yield return Shot(folder, "a01-workbench-entry", failures);

			AnimationDetailsPage page = new AnimationDetailsPage(ana, "Attack");
			app.Show(page);
			yield return Until(() => page.View != null && page.View.Character != null, 10f);
			yield return Settle(0.3f);
			page.Pick("Attack");
			yield return Until(() => page.Stage.Hits > 0, 6f);
			Step(page.Stage.Hits > 0, "the attack's hit hurt the orc as it played", failures);
			yield return Settle(0.15f);
			yield return Shot(folder, "a02-details-playing", failures);

			int hit = page.Track.FrameOf(FlipbookDetails.Action);
			page.ShowFrame(hit);
			yield return Settle(0.3f);
			Step(page.Stage.Frame == hit && !page.Stage.Playing, "held on the hit frame", failures);
			yield return Shot(folder, "a03-held-on-hit", failures);

			int moved = Mathf.Max(0, hit - 1);
			page.MoveEvent(FlipbookDetails.Action, moved);
			yield return Until(() => page.Track != null && page.Track.FrameOf(FlipbookDetails.Action) == moved, 8f);
			Step(FlipbookDetails.Read(page.Editing.Folder).Animation("Attack").FrameOf(FlipbookDetails.Action) == moved, "the hit moved in flipbook.json", failures);
			page.ShowFrame(moved);
			yield return Settle(0.4f);
			yield return Shot(folder, "a04-hit-moved", failures);

			ClickToggle(app, "Onion skin");
			page.ShowDetail("Onion skin");
			page.ShowFrame(Moving(page.Track));
			yield return Settle(0.4f);
			Step(page.Stage.OnionSkin && page.Stage.Ghosted, "onion skin on: the frames before and after ghosted", failures);
			yield return Shot(folder, "a05-onion-skin", failures);
			ClickToggle(app, "Onion skin");

			FlipbookPoint head = FlipbookDetails.Read(page.Editing.Folder).Point("Head");
			page.Editing.SetPoint("Head", head.X - 0.15, head.Y + 0.05);
			yield return Until(() => Math.Abs(FlipbookDetails.Read(page.Editing.Folder).Point("Head").X - (head.X - 0.15)) < 1e-3, 5f);
			yield return Settle(1f);
			Step(page.Stage.Markers.ContainsKey("Head"), "the points marked on the stage", failures);
			yield return Shot(folder, "a06-point-moved", failures);

			page.Editing.SetShadow(1.2);
			yield return Until(() => ana.ArtReport != null && ana.ArtReport.Notes.Has(ArtCode.ShadowDrawn), 20f);
			yield return Settle(1f);
			Step(ana.ArtReport.Notes.Has(ArtCode.ShadowDrawn), "the shadow drawn into the frames", failures);
			page.ShowFrame(0);
			yield return Settle(0.3f);
			page.ShowDetail("Shadow");
			yield return Settle(0.1f);
			yield return Shot(folder, "a07-shadow", failures);

			page.Editing.SetFeetOnGround(true);
			yield return Until(() => FlipbookChoices.Of(ana.ModRoot, page.Editing.Unit).FeetOnGround, 5f);
			yield return Settle(2f);
			Step(page.Editing.FeetOff().Count == 0, "the feet on the ground line", failures);
			page.ShowDetail("Line up feet");
			yield return Settle(0.1f);
			yield return Shot(folder, "a08-feet", failures);

			page.SetSpeed(4);
			yield return Settle(1.5f);
			Step(page.Track != null && Math.Abs(page.Track.Fps - FlipbookDetails.Read(page.Editing.Folder).Animation("Attack").Fps) < 0.01, "the speed changed", failures);
			page.PlayPause();
			yield return Settle(0.5f);
			yield return Shot(folder, "a09-speed", failures);

			page.MakeSheet();
			string sheet = Path.Combine(ana.ModRoot, FlipbookContactSheet.Folder.Replace('/', Path.DirectorySeparatorChar), page.Editing.Unit + ".png");
			Step(File.Exists(sheet), "the picture of every animation written", failures);
			if (File.Exists(sheet))
			{
				File.Copy(sheet, Path.Combine(folder, "a10b-contact-sheet.png"), true);
			}
			page.ShowDetail("Contact sheet");
			yield return Settle(0.1f);
			yield return Shot(folder, "a10-contact-sheet", failures);

			page.TryAttack();
			yield return Until(() => page.View.Casting, 3f);
			yield return Until(() => !page.View.Casting, 12f);
			yield return Settle(0.3f);
			Step(page.Caption != null && page.Caption.Length > 0, "the attack tried with the game's rules", failures);
			yield return Shot(folder, "a11-tried", failures);

			page.Back();
			yield return Settle(0.8f);
			Step(app.Page is WorkbenchPage, "back on the workbench", failures);
			ana.Forget();

			WorkbenchSession gerald = WorkbenchSession.New(mod.Root, "Gerald's twin", CharacterKind.Hero, ContentCharacterSource.Game);
			AnimationDetailsPage game = new AnimationDetailsPage(gerald, "Attack");
			app.Show(game);
			yield return Until(() => game.View != null && game.View.Character != null, 10f);
			yield return Settle(0.4f);
			game.Refresh();
			game.Pick(game.Sequences().FirstOrDefault(s => s.StartsWith("Attack", StringComparison.Ordinal)) ?? game.Sequence);
			yield return Settle(0.8f);
			Step(!game.Editing.Editable && game.Track != null, "a game body shown, not changed", failures);
			yield return Shot(folder, "a12-game-body", failures);
			gerald.Forget();
		}

		/// <summary>A frame whose pictures before and after differ from its own (so their ghosts show), else the second.</summary>
		private static int Moving(AnimationTrack track)
		{
			for (int f = 1; f + 1 < track.Files.Count; f++)
			{
				byte[] own = File.ReadAllBytes(track.Files[f]);
				if (!own.SequenceEqual(File.ReadAllBytes(track.Files[f - 1])) && !own.SequenceEqual(File.ReadAllBytes(track.Files[f + 1])))
				{
					return f;
				}
			}
			return Mathf.Min(1, track.Frames - 1);
		}

		/// <summary>Scrolls the list holding a named piece so the piece shows.</summary>
		private static void ScrollTo(StudioApp app, string name)
		{
			RectTransform piece = app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == name);
			UnityEngine.UI.ScrollRect list = piece == null ? null : piece.GetComponentInParent<UnityEngine.UI.ScrollRect>();
			if (list == null)
			{
				return;
			}
			UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(list.content);
			Vector3 inContent = list.content.InverseTransformPoint(piece.position);
			list.content.anchoredPosition = new Vector2(list.content.anchoredPosition.x, Mathf.Max(0f, -inContent.y - list.viewport.rect.height / 2f));
		}

		private static void ClickToggle(StudioApp app, string name)
		{
			UnityEngine.UI.Button toggle = app.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b => b.name == name);
			toggle?.onClick.Invoke();
		}

		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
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
			return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
		}

		private static string After(IReadOnlyList<string> args, string option)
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
