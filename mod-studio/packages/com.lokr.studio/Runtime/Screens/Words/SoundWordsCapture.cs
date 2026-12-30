using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Abilities;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Sounds;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The sounds, icons and words panels' pictures in the program's capture (-capture DIR, or alone with -capture-soundwords), in a mod of their own with a tone, a long tone and a picture in its source folder (all made here): a new hero's Sounds panel beside the stage (a game sound, its own sound, a moment silent), the sound picker searching, its own sound's files with a long one noted, its Words panel pointing to its page (a hero's text is written there), an ability's Sounds panel, its Words in its own words with value chips and the tooltip, the same in German with a missing paragraph noted, the icon dialog with My own picture..., the picture made into an icon in the game's frame, the card with it, the mod's languages side by side and Add a language (WritingInDialog). Each a STUDIO_CAPTURE picture; a step that doesn't happen a STUDIO_CAPTURE_FAILED.</summary>
	public static class SoundWordsCapture
	{
		/// <summary>The command-line option that pictures only these steps.</summary>
		public const string Option = "-capture-soundwords";

		/// <summary>How long a step may take, in seconds.</summary>
		public const float StepSeconds = 60f;

		/// <summary>Shows and pictures the steps in a mod of their own in the capture's mods folder.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			StudioMod mod = StudioMods.Create(modsFolder, "songs-of-ash", "Songs of Ash");
			string source = Path.Combine(mod.Root, ModFolders.Source);
			Directory.CreateDirectory(Path.Combine(source, "sounds"));
			Directory.CreateDirectory(Path.Combine(source, "art"));
			string tone = Path.Combine(source, "sounds", "lute_pluck.wav");
			File.WriteAllBytes(tone, SoundFile.Tone(0.6, 523.25));
			string low = Path.Combine(source, "sounds", "lute_low.wav");
			File.WriteAllBytes(low, SoundFile.Tone(0.8, 261.63));
			string drone = Path.Combine(source, "sounds", "long_drone.wav");
			File.WriteAllBytes(drone, SoundFile.Tone(12, 110, 0.2f));
			string picture = Path.Combine(source, "art", "lute_icon.png");
			ArtPng.Save(Picture(), picture, System.IO.Compression.CompressionLevel.Optimal);
			WorkbenchSession ana = WorkbenchSession.New(mod.Root, "Ana the Bard", CharacterKind.Hero, ContentCharacterSource.Game);
			ana.Draft.Sounds["receiveDamage"] = "krl_va_combatGerald_hit";
			string death = ModSoundGroups.OwnName(ana.Draft.Id, "death");
			ModSoundGroups.Write(mod.Root, death, new[] { tone, low });
			ana.Draft.Sounds["death"] = death;
			ana.Draft.Sounds["walk"] = "";
			ana.Touch(WorkbenchChange.Name);
			WorkbenchPage page = new WorkbenchPage(ana);
			app.Show(page);
			yield return Settle(1.2f);
			DockedPanel sounds = page.OpenSounds();
			yield return Settle(0.4f);
			Step(sounds != null && sounds.Kind == CharacterSoundsPanel.Kind, "the character's Sounds panel opened beside the stage", failures);
			CharacterSoundsPanel.Play(page, CharacterSounds.Moment("death"));
			Step(SoundPlayer.LastPlayed == death && !SoundPlayer.LastAloud, "▶ asked for its own death sound (" + SoundPlayer.LastPlayed + "), silently in a capture", failures);
			yield return Settle(0.3f);
			yield return StudioCapture.Shot(folder, "s01-character-sounds", r => failures(r ? 0 : 1));
			app.ShowDialog(new SoundPickerDialog(mod.Root, SoundWordsText.Moment("receiveDamage"), "krl_va_combatGerald_hit", name => { }, "gerald hit"));
			yield return Settle(0.2f);
			Step(app.Dialog is SoundPickerDialog picker && picker.Shown.Contains("krl_va_combatGerald_hit"), "the picker found Gerald's hurt sound", failures);
			yield return StudioCapture.Shot(folder, "s02-sound-picker", r => failures(r ? 0 : 1));
			SoundFileDialog files = new SoundFileDialog(mod.Root, ModSoundGroups.OwnName(ana.Draft.Id, "victory"), SoundWordsText.Moment("victory"), name => { });
			Step(files.Add(tone) == null && files.Add(drone) == null, "two files added to its own victory sound, the long one too", failures);
			app.ShowDialog(files);
			yield return Settle(0.2f);
			yield return StudioCapture.Shot(folder, "s03-sound-files", r => failures(r ? 0 : 1));
			app.CloseDialog();
			ana.Draft.Name["de"] = "Ana die Bardin";
			ana.Draft.Lore[CharacterText.English] = "Ana sings the old songs of the Linirean coast, and her lute has turned more than one battle.";
			ana.Touch(WorkbenchChange.Name);
			DockedPanel words = page.OpenWords("de");
			yield return Settle(0.4f);
			Step(words != null && CharacterWordsPanel.Writing == "de", "the hero's Words panel points to its page, where its name and story are written (German kept for an enemy's)", failures);
			yield return StudioCapture.Shot(folder, "s04-character-words", r => failures(r ? 0 : 1));
			string saved = ana.Save();
			Step(saved == null && File.ReadAllText(Path.Combine(mod.Root, "strings", "de.json")).Contains("Ana die Bardin"), "the hero saved with its German name" + (saved != null ? ": " + saved : ""), failures);
			bool returned = false;
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, null, AbilityCaster.Gerald, id =>
			{
				returned = true;
				ModPage.Saved(app, mod.Root, id);
			});
			yield return Until(() => screen.Editor != null && screen.Live != null && app.Dialog is AbilityKindDialog, StepSeconds);
			app.CloseDialog();
			AbilityEditor editor = screen.Editor;
			Step(editor != null, "the ability screen opened a new strike", failures);
			if (editor == null)
			{
				yield break;
			}
			editor.SetName("Chord of Thunder");
			string strum = ModSoundGroups.OwnName(editor.IdWhenSaved, "hit");
			ModSoundGroups.Write(mod.Root, strum, new[] { low });
			editor.SetSounds("krl_sfx_combatGeneric_knockback", strum);
			yield return Played(screen);
			app.Show(screen);
			yield return Played(screen);
			screen.OpenSounds();
			yield return Settle(0.3f);
			yield return StudioCapture.Shot(folder, "s05-ability-sounds", r => failures(r ? 0 : 1));
			editor.SetOwnWords(true);
			editor.SetText(AbilityTextPart.Description, TextLanguages.English, StudioText.Sentence(AbilityDescription.ForGame(editor.Draft, editor.Caster.Name)) + " " + "{" + (editor.Values.Select(v => v.name).FirstOrDefault() ?? "damage") + "}");
			editor.SetText(AbilityTextPart.Data, TextLanguages.English, "<style=\"rangeofdamage\">{" + (editor.Values.Select(v => v.name).FirstOrDefault() ?? "damage") + "}</style>");
			screen.OpenWords(TextLanguages.English);
			yield return Settle(0.3f);
			Step(DockedPanel.Find(Root(app), AbilityWordsPanel.Kind) != null && editor.OwnWords, "the ability's Words panel in its own words", failures);
			yield return StudioCapture.Shot(folder, "s06-ability-words", r => failures(r ? 0 : 1));
			editor.SetText(AbilityTextPart.Name, "de", "Donnerakkord");
			screen.OpenWords("de");
			yield return Settle(0.3f);
			Step(editor.PanelChecks().Any(p => p.Code == PanelProblems.TextMissing && p["language"] == "de"), "the German description noted as missing", failures);
			yield return StudioCapture.Shot(folder, "s07-ability-words-german", r => failures(r ? 0 : 1));
			screen.PickIcon();
			yield return Settle(0.3f);
			yield return StudioCapture.Shot(folder, "s08-icon-dialog", r => failures(r ? 0 : 1));
			string icon = null;
			IconPictureDialog own = new IconPictureDialog(mod.Root, IconPictureDialog.IconFor(editor.IdWhenSaved, screen.Live.Content.Catalogue.Abilities.Select(a => a.icon)), made => icon = made);
			string why = own.Read(picture);
			Step(why == null && own.Made != null && own.Made.Width == ArtIcon.Size, "the picture made into an icon of the game's size" + (why != null ? ": " + why : ""), failures);
			app.ShowDialog(own);
			yield return Settle(0.3f);
			yield return StudioCapture.Shot(folder, "s09-icon-picture", r => failures(r ? 0 : 1));
			icon = own.Use();
			app.CloseDialog();
			editor.SetIcon(icon);
			yield return Played(screen);
			app.Show(screen);
			yield return Played(screen);
			Step(icon != null && ArtIcon.PathOf(mod.Root, icon) != null, "the icon written into the mod as " + ArtIcon.PathOf(mod.Root, icon), failures);
			yield return StudioCapture.Shot(folder, "s10-icon-card", r => failures(r ? 0 : 1));
			screen.Save();
			screen.Back();
			yield return Until(() => returned, StepSeconds);
			TranslationsPage languages = new TranslationsPage(StudioMods.Read(mod.Root), "de");
			app.Show(languages);
			yield return Settle(0.3f);
			Step(languages.Texts.Missing("de").Count > 0, "the mod's languages show what German still lacks (" + languages.Texts.Missing("de").Count + ")", failures);
			yield return StudioCapture.Shot(folder, "s11-translations", r => failures(r ? 0 : 1));
			app.ShowDialog(new WritingInDialog(mod.Root, code => { }, true));
			yield return Settle(0.2f);
			yield return StudioCapture.Shot(folder, "s12-add-language", r => failures(r ? 0 : 1));
			app.CloseDialog();
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
		}

		/// <summary>A lute-ish picture for the icon: an orange round body with a dark hole and a brown neck on a transparent ground, drawn here (no art of anyone's).</summary>
		public static ArtImage Picture()
		{
			ArtImage image = new ArtImage(220, 260);
			for (int y = 0; y < image.Height; y++)
			{
				for (int x = 0; x < image.Width; x++)
				{
					double body = Math.Sqrt((x - 110) * (x - 110) + (y - 170) * (y - 170));
					bool neck = x > 98 && x < 122 && y > 12 && y < 120;
					byte[] color = body < 18 ? new byte[] { 50, 30, 20, 255 } : body < 80 ? new byte[] { 230, 140, 50, 255 } : neck ? new byte[] { 120, 70, 35, 255 } : new byte[] { 0, 0, 0, 0 };
					Buffer.BlockCopy(color, 0, image.Rgba, (y * image.Width + x) * 4, 4);
				}
			}
			return image;
		}

		/// <summary>The page's root on screen (the docked panels' parent), found from the app.</summary>
		private static RectTransform Root(StudioApp app)
		{
			DockedPanel any = app.GetComponentsInChildren<DockedPanel>().FirstOrDefault();
			return any == null ? null : (RectTransform)any.transform.parent;
		}

		private static IEnumerator Played(AbilitySentenceScreen screen)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			yield return null;
			while (screen.Playing && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			for (int i = 0; i < 10; i++)
			{
				yield return null;
			}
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
	}
}
