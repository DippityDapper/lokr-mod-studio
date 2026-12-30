using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The file picker's pictures (-capture-picker, with -capture-picker-art naming the art tests' fixtures, Tests/Editor/Art~): in a made-up home folder (never the computer's own) holding art made from those fixtures, the workbench's own-art dialog with Browse, the picker over it with a Krita file, an Aseprite file, a folder of PNG frames and a frame selected (each previewed), a name typed, a folder without art, the Aseprite file picked and drawn on the stage; the mods folder picker (over the mods page: the folder page lists the computer's own folders) with a mods folder and a new folder typed; the note while the system's picker is open; Settings with a system picker found. Each a picture, a step that fails logged STUDIO_CAPTURE_FAILED.</summary>
	public static class FilePickerCapture
	{
		/// <summary>The command-line option picturing only the file picker.</summary>
		public const string Option = "-capture-picker";

		/// <summary>The command-line option naming the art tests' fixtures folder (Tests/Editor/Art~).</summary>
		public const string ArtOption = "-capture-picker-art";

		/// <summary>How long a preview may take to read, in milliseconds.</summary>
		public const int PreviewWait = 20000;

		/// <summary>Pictures the picker's steps in the capture's mods folder; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			string fixtures = ValueAfter(Environment.GetCommandLineArgs(), ArtOption);
			string work = Path.Combine(Path.GetTempPath(), "lokr-studio-picker-" + Guid.NewGuid().ToString("N"));
			string home = Path.Combine(work, "home");
			string art = Path.Combine(home, "Art");
			try
			{
				MakeHome(home, art, fixtures);
				StudioMod mod = StudioMods.Create(modsFolder, "bog-raiders", "Bog Raiders");
				Directory.CreateDirectory(Path.Combine(mod.Root, Ironhide.Legends.Model.Content.ModFolders.Source));
				List<FilePlace> places = FilePlaces.For(new FilePlacesSetup { Home = home, ModsFolder = modsFolder, Mod = mod.Root, Recent = new List<string> { Path.Combine(art, "Ana frames"), Path.Combine(home, "Downloads") } });
				WorkbenchSession ana = WorkbenchSession.New(mod.Root, "Ana the Adventurer", CharacterKind.Hero, ContentCharacterSource.Game);
				WorkbenchPage page = new WorkbenchPage(ana);
				app.Show(page);
				yield return Settle(1.2f);
				app.ShowDialog(new ArtSourceDialog(ana, null));
				yield return Shot(folder, "p01-art-dialog", failures);
				string picked = null;
				FilePickerView view = FilePicker.OpenOwn(app, FileUse.Art(mod.Root, null), home, art, path => picked = path, places);
				yield return Select(view, Path.Combine(art, "Hero.kra"), folder, "p02-picker-krita", failures);
				yield return Select(view, Path.Combine(art, "Hero.aseprite"), folder, "p03-picker-aseprite", failures);
				yield return Select(view, Path.Combine(art, "Ana frames"), folder, "p04-picker-folder", failures);
				view.Go(Path.Combine(art, "Ana frames", "walk"));
				yield return Select(view, Path.Combine(art, "Ana frames", "walk", "0000.png"), folder, "p05-picker-png", failures);
				Step(view.UseButton.label.text == StudioText.Get("picker.use_named", ("name", "walk")) && view.Model.Result == Path.Combine(art, "Ana frames", "walk"), "a frame picks its folder", failures);
				view.Go(art);
				view.Type(FilePaths.Shown(art) + "wa");
				view.WaitForPreview(PreviewWait);
				yield return Shot(folder, "p06-picker-typed", failures);
				Step(view.Model.Selected != null && view.Model.Selected.Name == "Walk.aseprite", "typing a name selects it", failures);
				view.Type(FilePaths.Shown(art));
				yield return Select(view, Path.Combine(art, "Old sketches"), folder, "p07-picker-no-art", failures);
				Step(!view.UseButton.interactable, "a folder without art can't be picked", failures);
				view.Go(art);
				FileEntry hero = view.Model.Visible.FirstOrDefault(e => e.Name == "Hero.aseprite");
				Step(hero != null, "Hero.aseprite listed again in the art folder", failures);
				if (hero != null)
				{
					view.Select(hero);
					view.Choose();
				}
				Step(picked == Path.Combine(art, "Hero.aseprite") && FilePicker.Shown == null, "the Aseprite file picked", failures);
				if (picked != null)
				{
					string why = ana.UseArt(picked);
					Step(why == null, "the picked art read" + (why != null ? ": " + why : ""), failures);
					app.CloseDialog();
					float until = Time.realtimeSinceStartup + 30f;
					while (ana.ArtReport == null && Time.realtimeSinceStartup < until)
					{
						yield return null;
					}
					yield return Settle(1.5f);
					page.FitIfFarOff(true);
					yield return Settle(1.0f);
					yield return Shot(folder, "p08-art-used", failures);
				}
				page.Leave();
				app.Show(new ModsPage(modsFolder));
				string documents = Path.Combine(home, "Documents");
				FilePickerView mods = FilePicker.OpenOwn(app, FileUse.ModsFolder(null, documents), home, Path.GetDirectoryName(modsFolder), path => { }, places);
				mods.Select(mods.Model.Visible.FirstOrDefault(e => FilePaths.Same(e.Path, modsFolder)));
				yield return Shot(folder, "p09-mods-picker", failures);
				Step(mods.Preview != null && mods.Preview.Mods.Contains("Bog Raiders"), "the mods folder's mods shown", failures);
				mods.Go(documents);
				mods.Type(FilePaths.Shown(documents) + "My mods");
				yield return Shot(folder, "p10-mods-new-folder", failures);
				Step(mods.Model.NewFolder == Path.Combine(documents, "My mods") && mods.UseButton.interactable, "a new folder can be picked", failures);
				mods.Cancel();
				NativeWait wait = NativeWait.Show(app.transform, new NativePick(), true, null, null);
				yield return Shot(folder, "p11-system-waiting", failures);
				wait.Close();
				NativeFilePicker.Force(NativePickerTool.Kdialog);
				app.ShowDialog(new SettingsDialog());
				yield return Shot(folder, "p12-settings", failures);
				app.CloseDialog();
				NativeFilePicker.Force(null);
			}
			finally
			{
				FilePicker.Close();
				try
				{
					Directory.Delete(work, true);
				}
				catch (IOException exception)
				{
					Debug.LogWarning("STUDIO_CAPTURE left " + work + ": " + exception.Message);
				}
			}
		}

		/// <summary>A home folder of its own: Desktop, Documents, Downloads and Pictures, and Art holding the fixtures' Hero.kra, Hero.aseprite and Walk.aseprite, a folder of PNG frames (idle, walk, attack), a folder without art, a text file and a hidden folder.</summary>
		private static void MakeHome(string home, string art, string fixtures)
		{
			foreach (string place in new[] { "Desktop", "Documents", "Downloads", "Pictures" })
			{
				Directory.CreateDirectory(Path.Combine(home, place));
			}
			Directory.CreateDirectory(art);
			Directory.CreateDirectory(Path.Combine(art, "Old sketches"));
			Directory.CreateDirectory(Path.Combine(art, ".thumbnails"));
			File.WriteAllText(Path.Combine(art, "notes.txt"), "-");
			File.WriteAllText(Path.Combine(art, "Old sketches", "ideas.txt"), "-");
			if (fixtures == null || !Directory.Exists(fixtures))
			{
				Debug.LogError("STUDIO_CAPTURE_FAILED no art fixtures: give " + ArtOption + " the art tests' Art~ folder");
				return;
			}
			File.Copy(Path.Combine(fixtures, "Hero.kra"), Path.Combine(art, "Hero.kra"));
			File.Copy(Path.Combine(fixtures, "Aseprite", "Hero.aseprite"), Path.Combine(art, "Hero.aseprite"));
			File.Copy(Path.Combine(fixtures, "Aseprite", "Walk.aseprite"), Path.Combine(art, "Walk.aseprite"));
			CopyFrames(Path.Combine(fixtures, "Aseprite", "ref", "Hero"), Path.Combine(art, "Ana frames", "idle"), 0, 4);
			CopyFrames(Path.Combine(fixtures, "WalkRender"), Path.Combine(art, "Ana frames", "walk"), 0, 8);
			CopyFrames(Path.Combine(fixtures, "Aseprite", "ref", "Hero"), Path.Combine(art, "Ana frames", "attack"), 10, 6);
		}

		private static void CopyFrames(string from, string to, int first, int count)
		{
			Directory.CreateDirectory(to);
			List<string> frames = Directory.GetFiles(from, "*.png").OrderBy(f => f, StringComparer.Ordinal).Skip(first).Take(count).ToList();
			for (int i = 0; i < frames.Count; i++)
			{
				File.Copy(frames[i], Path.Combine(to, i.ToString("0000") + ".png"));
			}
		}

		private static IEnumerator Select(FilePickerView view, string path, string folder, string name, Action<int> failures)
		{
			bool found = view.Model.SelectPath(path);
			view.Refresh();
			view.ScrollTo(view.Model.Visible.IndexOf(view.Model.Selected));
			Step(found, Path.GetFileName(path) + " selected", failures);
			Step(view.WaitForPreview(PreviewWait) && view.Preview != null, Path.GetFileName(path) + " previewed", failures);
			yield return Shot(folder, name, failures);
		}

		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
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
