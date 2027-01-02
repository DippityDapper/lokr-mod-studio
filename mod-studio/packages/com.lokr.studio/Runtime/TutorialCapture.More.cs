using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Ai;
using Lokr.Studio.Characters;
using Lokr.Studio.Effects;
using Lokr.Studio.Sounds;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The newer written tutorials' pictures (26 to 44), in the same mods folder after the first ones: Proto Blade's Photoshop and big art, its hero's page, its timing and points, its sounds and words, Grub's words and How it fights, the file picker, Bog Orc's repaint dialogs, Bog Knight started from Gerald with Guide me, a copy of a game ability, the advanced view, Proto Arcanist's arcane bolt and burst, a glow in stages, Proto Marksman's laser beam, particles and a copy of a game effect, a quick fight, an older mod imported, and the link's Game panel and Show and Try in game with their stand-in games (GameDropdownCapture, ShowInGameCapture, AdvancedCapture's pictures kept under their own names).</summary>
	public static partial class TutorialCapture
	{
		/// <summary>The game's Melee Attack, copied in tutorial 33.</summary>
		public const string MeleeAttack = "common_melee_attack";

		/// <summary>The name tutorial 32 gives the hero started from Gerald.</summary>
		public const string KnightName = "Bog Knight";

		/// <summary>The ability tutorial 38 makes, shooting the arcane bolt.</summary>
		public const string ShotName = "Arcane Shot";

		/// <summary>The game effect the copy in tutorial 39 starts from.</summary>
		public const string FireballHit = "FireballHitFXMega";

		/// <summary>Takes the newer tutorials' pictures; each part on its own, so one that fails leaves the others.</summary>
		private static IEnumerator Newer(StudioApp app, string folder, StudioMod raiders, string blade, string art, Action<int> failures)
		{
			string source = Path.Combine(raiders.Root, "source");
			WorkbenchSession her = WorkbenchSession.Of(raiders.Root, blade, ContentCharacterSource.Game);
			if (!Step(her != null, "Proto Blade opened for the newer tutorials", failures))
			{
				yield break;
			}
			her.Picked = null;
			yield return Safely(OwnArt(app, folder, her, source, art, failures), "Photoshop and big art", failures);
			yield return Safely(Hero(app, folder, her, failures), "the hero's page", failures);
			yield return Safely(Timing(app, folder, her, raiders, failures), "timing and points", failures);
			yield return Safely(Picker(app, folder, raiders, failures), "the file picker", failures);
			yield return Safely(Copy(app, folder, raiders, blade, failures), "Copy a game ability", failures);
			yield return Safely(Advanced(app, folder, raiders, blade, failures), "the advanced view", failures);
			yield return Safely(SoundsAndWords(app, folder, raiders, her, art, failures), "sounds and words", failures);
			yield return Safely(Fights(app, folder, raiders, blade, failures), "How it fights", failures);
			yield return Safely(Repaint(app, folder, raiders, failures), "Repaint a game body", failures);
			yield return Safely(StartFrom(app, folder, raiders, failures), "Start from a game hero", failures);
			yield return Safely(Looks(app, folder, raiders, blade, art, failures), "effects", failures);
			yield return Safely(QuickFightPictures(app, folder, her, failures), "a quick fight", failures);
			yield return Safely(UnitFilePictures(app, folder, her, failures), "the unit file", failures);
			yield return Safely(GameOwnPictures(app, folder, raiders, failures), "the game's own changed", failures);
			yield return Safely(ImportPictures(app, folder, Path.GetDirectoryName(raiders.Root), art, failures), "importing older mods", failures);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
		}

		/// <summary>Tutorial 45's pictures: Proto Blade's More stats scrolled to a stat added and typed, its unit file's fields with a state and a tag of its own, and its first level as JSON; every change undone after, so the pictures after are as before.</summary>
		private static IEnumerator UnitFilePictures(StudioApp app, string folder, WorkbenchSession her, Action<int> failures)
		{
			bool more = WorkbenchPage.MoreStatsShown;
			int changes = 0;
			her.ShowLevel(0);
			WorkbenchPage bench = new WorkbenchPage(her);
			app.Show(bench);
			yield return Settle(0.8f);
			WorkbenchPage.MoreStatsShown = true;
			changes += her.SetStat("rangedAttackMinRange", 2) ? 1 : 0;
			changes += her.SetStat("initiativeModifier", -2) ? 1 : 0;
			yield return Settle(0.4f);
			bench.ShowStatRow("rangedAttackMinRange");
			yield return Settle(0.6f);
			yield return Shot(folder, "t45-stats", failures);
			changes += her.SetState("CANT_BE_STUNNED", true, 0) ? 1 : 0;
			changes += her.AddTag("UPGRADES_mighty", 0) ? 1 : 0;
			changes += her.SetField(CharacterFields.AttackType, "PHYSICAL", 0) ? 1 : 0;
			UnitFilePage page = new UnitFilePage(her);
			app.Show(page);
			page.ShowJson(false);
			yield return Settle(0.8f);
			yield return Shot(folder, "t45-fields", failures);
			page.ShowJson(true);
			yield return Settle(0.8f);
			Step(page.Box != null, "Proto Blade's first level shown as JSON", failures);
			yield return Shot(folder, "t45-json", failures);
			page.ShowJson(false);
			for (int i = 0; i < changes && her.CanUndo; i++)
			{
				her.Undo();
			}
			WorkbenchPage.MoreStatsShown = more;
			app.Show(new WorkbenchPage(her));
			yield return Settle(0.4f);
		}

		/// <summary>The game's unit tutorials 47 and 48 change.</summary>
		public const string GameMage = "MinionArcaneMage";

		/// <summary>Tutorials 47 and 48's pictures: Change the game's own under Make it mine for the Arcane Mage, the Arcane Mage changed with its list of what's different and how saving writes it, the mod's page scrolled to the game's own content it changes, and its body panel's Recolour turned (the panel alone, the stage left out: a recoloured game body has no stand-in); the mod's changes undone after, so the pictures after are as before.</summary>
		private static IEnumerator GameOwnPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			StartFromPage gallery = new StartFromPage(StudioMods.Read(raiders.Root));
			app.Show(gallery);
			yield return Settle(2.0f);
			gallery.Search("arcane");
			yield return Settle(1.5f);
			StartChoice mage = gallery.Shown.FirstOrDefault(c => c.UnitId == GameMage);
			if (!Step(mage != null, "the Arcane Mage in the gallery", failures))
			{
				yield break;
			}
			gallery.Pick(mage);
			yield return Settle(0.8f);
			yield return Shot(folder, "t47-offer", failures);
			string id = GameUnitPatches.Start(raiders.Root, ContentCharacterSource.Game, GameMage);
			WorkbenchSession changed = id == null ? null : WorkbenchSession.Of(raiders.Root, id, ContentCharacterSource.Game);
			if (!Step(changed != null, "the game's Arcane Mage opened as the mod's change", failures))
			{
				yield break;
			}
			changed.Step(CharacterStats.Health, 1);
			changed.Step(CharacterStats.Health, 1);
			WorkbenchPage page = new WorkbenchPage(changed);
			app.Show(page);
			yield return Settle(1.5f);
			page.WaysIn?.ToggleList();
			yield return Settle(0.6f);
			yield return Shot(folder, "t47-differences", failures);
			page.WaysIn?.ToggleList();
			page.ToggleLook();
			changed.ChangeLook(l => l.Hue = 90);
			app.Show(new WorkbenchPage(changed));
			yield return Settle(1.0f);
			if (app.Page is WorkbenchPage again && !again.LookOpen)
			{
				again.ToggleLook();
			}
			yield return Settle(0.6f);
			yield return Shot(folder, "t48-recolour", failures);
			changed.ClearLook();
			changed.Save();
			ModPage modPage = new ModPage(StudioMods.Read(raiders.Root));
			app.Show(modPage);
			yield return Settle(1.5f);
			ShowAtTop(Under(app, "Game's own heading") as RectTransform, 8f);
			yield return Settle(0.6f);
			yield return Shot(folder, "t47-mod-page", failures);
			GameChange change = GameChanges.Of(raiders.Root, ContentCharacterSource.Game).FirstOrDefault(c => c.Id == id);
			if (Step(change != null, "the mod's page lists the Arcane Mage", failures))
			{
				GameChanges.UndoAll(raiders.Root, change, ContentCharacterSource.Game);
			}
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.4f);
		}

		/// <summary>Tutorial 44's pictures: Import older mods on the Mods page, the importer before anything is picked, the example older mod (art/older-mods/Mods, our own made-up Bog Pack) listed with its pieces shown, the report after Import, and the new mod's page.</summary>
		private static IEnumerator ImportPictures(StudioApp app, string folder, string mods, string art, Action<int> failures)
		{
			app.Show(new ModsPage(mods));
			yield return Shot(folder, "t44-mods", failures);
			ImportPage page = new ImportPage(mods);
			app.Show(page);
			yield return Shot(folder, "t44-pick", failures);
			string pack = Path.Combine(art, "older-mods", "Mods");
			page.Take(new[] { pack });
			yield return Until(() => !page.Busy && page.Plan != null, 60f);
			if (!Step(page.Plan != null && page.Plan.Packs.Count == 1, "the example older mod read", failures))
			{
				yield break;
			}
			page.ShowPieces(page.Plan.Packs[0].Folder);
			yield return Shot(folder, "t44-list", failures);
			page.Import();
			yield return Until(() => !page.Busy && page.Report != null, 120f);
			if (!Step(page.Report != null && page.Report.Mods.Count == 1, "the example older mod imported", failures))
			{
				yield break;
			}
			yield return Shot(folder, "t44-report", failures);
			app.Show(new ModPage(StudioMods.Read(page.Report.Mods[0].Root)));
			yield return Shot(folder, "t44-mod", failures);
		}

		/// <summary>The link's pictures (41, 42): the Game panel with GameDropdownCapture's own stand-in game, on a link of a free port, then Show and Try in game with ShowInGameCapture's; the program's own link put back after.</summary>
		private static IEnumerator Link(StudioApp app, string folder, string mods, Action<int> failures)
		{
			GameLink own = app.Link;
			System.Net.Sockets.TcpListener probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
			probe.Start();
			int port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
			probe.Stop();
			GameLink link = new GameLink(port, 150);
			app.UseLink(link);
			yield return Safely(GameDropdownCapture.Run(app, folder, mods, failures), "the Game panel", failures);
			link.Stop();
			app.UseLink(own);
			yield return Settle(0.3f);
			yield return Safely(ShowInGameCapture.Run(app, folder, mods, failures), "Show in game and Try in game", failures);
			app.UseLink(own);
			yield return Settle(0.3f);
		}

		/// <summary>Runs steps, logging a step that fails (the capture goes on with the next part).</summary>
		private static IEnumerator Safely(IEnumerator steps, string what, Action<int> failures)
		{
			while (true)
			{
				object current;
				try
				{
					if (!steps.MoveNext())
					{
						yield break;
					}
					current = steps.Current;
				}
				catch (Exception thrown)
				{
					Debug.LogError("STUDIO_CAPTURE_FAILED " + what + ": " + thrown.Message + "\n" + thrown.StackTrace);
					failures(1);
					yield break;
				}
				yield return current;
			}
		}

		/// <summary>Tutorial 26's and 28's pictures: Proto Blade from its Photoshop file, then from big PNG frames (Hero size pressed; the body panel scrolled to Size, Detail and the note under it); its Aseprite art again after.</summary>
		private static IEnumerator OwnArt(StudioApp app, string folder, WorkbenchSession her, string source, string art, Action<int> failures)
		{
			File.Copy(Path.Combine(art, "proto-blade.psd"), Path.Combine(source, "proto-blade.psd"), true);
			CopyFolder(Path.Combine(art, "proto-blade-big"), Path.Combine(source, "proto-blade-big"));
			WorkbenchPage page = new WorkbenchPage(her);
			app.Show(page);
			yield return Settle(1.2f);
			yield return UseArt(page, Path.Combine(source, "proto-blade.psd"), "Proto Blade's Photoshop file", failures);
			page.FitIfFarOff(true);
			yield return Settle(1.0f);
			yield return Shot(folder, "t26-photoshop", failures);
			yield return UseArt(page, Path.Combine(source, "proto-blade-big"), "Proto Blade's big frames", failures);
			page.FitToHero();
			yield return Settle(1.0f);
			Step(her.SizeShown == 100, "Proto Blade's big frames at a hero's size (Size " + her.SizeShown + "%)", failures);
			yield return Shot(folder, "t28-scaled", failures);
			InPanel(app, "Abilities", StudioText.Get("workbench.hide"))?.onClick.Invoke();
			yield return Settle(0.3f);
			ShowAtTop(TextIn(Under(app, "Body"), StudioText.Get("workbench.art.size")), 6f);
			yield return Settle(0.3f);
			yield return Shot(folder, "t28-detail", failures);
			InPanel(app, "Abilities", StudioText.Get("workbench.show"))?.onClick.Invoke();
			yield return Settle(0.3f);
			yield return UseArt(page, Path.Combine(source, BladeFile), "Proto Blade's Aseprite file again", failures);
			page.FitIfFarOff(true);
			yield return Settle(0.5f);
			string why = her.Save();
			Step(why == null, "Proto Blade saved with its Aseprite art" + (why != null ? ": " + why : ""), failures);
		}

		/// <summary>Tutorial 31's pictures: Proto Blade's page as it opens, Use a picture for the hero screen, the recruit's card with its three lines typed.</summary>
		private static IEnumerator Hero(StudioApp app, string folder, WorkbenchSession her, Action<int> failures)
		{
			HeroPage hero = new HeroPage(her);
			app.Show(hero);
			yield return Settle(2.0f);
			Step(hero.Portraits != null && hero.Details != null, "Proto Blade's hero page laid out", failures);
			yield return Shot(folder, "t31-hero-page", failures);
			app.ShowDialog(new HeroPictureDialog(her, PortraitPlace.Big, path => { }));
			yield return Settle(0.5f);
			yield return Shot(folder, "t31-picture-dialog", failures);
			app.CloseDialog();
			hero.Details.SetRecruit(true);
			hero.Details.SetLine(RecruitLine.Talk, "Who goes there?");
			hero.Details.SetLine(RecruitLine.Text, "Proto Blade, a sword for hire. Gold first.");
			hero.Details.SetLine(RecruitLine.Join, "You're hired.");
			hero.Details.Refresh();
			yield return Settle(0.3f);
			TMP_InputField join = app.GetComponentsInChildren<TMP_InputField>().FirstOrDefault(f => f.name == "Line join");
			Step(join != null && join.text == "You're hired.", "the recruit's three lines typed", failures);
			hero.Details.Reveal(join == null ? null : (RectTransform)join.transform);
			yield return Settle(0.3f);
			yield return Shot(folder, "t31-recruit", failures);
			foreach (RecruitLine line in new[] { RecruitLine.Talk, RecruitLine.Text, RecruitLine.Join })
			{
				hero.Details.SetLine(line, "");
			}
			hero.Details.SetRecruit(false);
			her.Save();
			yield return Settle(0.2f);
		}

		/// <summary>Tutorial 27's pictures: Proto Blade's Attack on the timing and points page, its hit moved to a later frame while paused, and the picture of every animation (copied beside the others).</summary>
		private static IEnumerator Timing(StudioApp app, string folder, WorkbenchSession her, StudioMod raiders, Action<int> failures)
		{
			AnimationDetailsPage details = new AnimationDetailsPage(her, "Attack");
			app.Show(details);
			yield return Settle(2.5f);
			yield return Shot(folder, "t27-page", failures);
			details.Pause();
			yield return Settle(0.2f);
			details.MoveEvent(Art.FlipbookDetails.Action, 6);
			yield return Settle(0.6f);
			yield return Shot(folder, "t27-hit-moved", failures);
			details.MakeSheet();
			yield return Settle(0.5f);
			string sheets = Path.Combine(raiders.Root, "source", "contact-sheets");
			string sheet = Directory.Exists(sheets) ? Directory.GetFiles(sheets, "*.png").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() : null;
			if (Step(sheet != null, "the picture of every animation written: " + sheet, failures))
			{
				File.Copy(sheet, Path.Combine(folder, "t27-contact-sheet.png"), true);
			}
			details.Back();
			yield return Settle(0.5f);
		}

		/// <summary>Tutorial 29's pictures: Mod Studio's own file picker in the mod's source folder (home /home/you), Proto Blade's Aseprite file picked with its preview, a PNG frame in Proto Marksman's Idle folder, and Settings scrolled down to Files as on a KDE desktop (the system picker's checkbox ticked and the line saying it is KDE's).</summary>
		private static IEnumerator Picker(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			string source = Path.Combine(raiders.Root, "source");
			string home = Environment.GetEnvironmentVariable("HOME") ?? Path.GetDirectoryName(StudioSettings.ModsFolder);
			List<FilePlace> places = FilePlaces.For(new FilePlacesSetup { Home = home, ModsFolder = StudioSettings.ModsFolder, Mod = raiders.Root, Recent = new List<string>() });
			FilePickerView view = FilePicker.OpenOwn(app, FileUse.Art(raiders.Root, null), home, source, path => { }, places);
			yield return Settle(0.3f);
			yield return Picked(view, Path.Combine(source, BladeFile), folder, "t29-picker", failures);
			view.Go(Path.Combine(source, "proto-marksman", "Idle"));
			yield return Settle(0.3f);
			yield return Picked(view, Path.Combine(source, "proto-marksman", "Idle", "0.png"), folder, "t29-png-frame", failures);
			view.Cancel();
			yield return Settle(0.2f);
			NativeFilePicker.Force(NativePickerTool.Kdialog);
			app.ShowDialog(new SettingsDialog());
			yield return Settle(0.3f);
			GameObject picker = GameObject.Find("System picker");
			if (picker != null && picker.transform.parent != null && picker.transform.GetSiblingIndex() + 1 < picker.transform.parent.childCount)
			{
				UiAnchors.Reveal((RectTransform)picker.transform.parent.GetChild(picker.transform.GetSiblingIndex() + 1));
			}
			yield return Settle(0.3f);
			yield return Shot(folder, "t29-settings", failures);
			app.CloseDialog();
			NativeFilePicker.Force(null);
		}

		/// <summary>Selects an entry in the file picker, waits for its preview and takes the picture.</summary>
		private static IEnumerator Picked(FilePickerView view, string path, string folder, string name, Action<int> failures)
		{
			bool found = view.Model.SelectPath(path);
			view.Refresh();
			view.ScrollTo(view.Model.Visible.IndexOf(view.Model.Selected));
			Step(found, Path.GetFileName(path) + " selected in the picker", failures);
			Step(view.WaitForPreview(FilePickerCapture.PreviewWait) && view.Preview != null, Path.GetFileName(path) + " previewed", failures);
			yield return Settle(0.3f);
			yield return Shot(folder, name, failures);
		}

		/// <summary>Tutorial 36's and 37's pictures: Proto Blade's Sounds panel (When hurt a game sound), its own death sound's files, Fire Slash's Sounds, Grub's Words in German (English written again after), Fire Slash's Words (its own description and value chip, then In the game's tooltip), its own icon on its card (the column scrolled to In the game), Proto Blade's story and German name as tutorial 37 writes them, the mod's languages in German.</summary>
		private static IEnumerator SoundsAndWords(StudioApp app, string folder, StudioMod raiders, WorkbenchSession her, string art, Action<int> failures)
		{
			string source = Path.Combine(raiders.Root, "source");
			WorkbenchPage page = new WorkbenchPage(her);
			app.Show(page);
			yield return Settle(1.2f);
			her.Draft.Sounds["receiveDamage"] = "krl_va_combatGerald_hit";
			her.Touch(WorkbenchChange.Name);
			DockedPanel sounds = page.OpenSounds();
			yield return Settle(0.5f);
			Step(sounds != null, "Proto Blade's Sounds panel opened", failures);
			yield return Shot(folder, "t36-character-sounds", failures);
			string tone = Path.Combine(source, "low tone.wav");
			File.WriteAllBytes(tone, SoundFile.Tone(0.8, 261.63));
			SoundFileDialog files = new SoundFileDialog(raiders.Root, ModSoundGroups.OwnName(her.Draft.Id, "death"), SoundWordsText.Moment("death"), name => { });
			string added = files.Add(tone);
			Step(added == null, "a sound file added to its own death sound" + (added != null ? ": " + added : ""), failures);
			app.ShowDialog(files);
			yield return Settle(0.3f);
			yield return Shot(folder, "t36-sound-file", failures);
			app.CloseDialog();
			her.Save();
			string grubId = StudioMods.Read(raiders.Root).Characters.FirstOrDefault(c => c.StartsWith("Grub", StringComparison.Ordinal));
			WorkbenchSession grub = grubId == null ? null : WorkbenchSession.Of(raiders.Root, grubId, ContentCharacterSource.Game);
			if (Step(grub != null, "Grub opened for his words", failures))
			{
				grub.Draft.Name["de"] = "Grub der Zombie";
				grub.Touch(WorkbenchChange.Name);
				WorkbenchPage grubPage = new WorkbenchPage(grub);
				app.Show(grubPage);
				yield return Settle(1.2f);
				grubPage.OpenWords("de");
				yield return Settle(0.5f);
				yield return Shot(folder, "t37-enemy-words", failures);
				string why = grub.Save();
				Step(why == null, "Grub saved with his German name" + (why != null ? ": " + why : ""), failures);
			}
			WritingLanguage.Set(TextLanguages.English);
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, raiders.Root, "fire_slash", her.Draft.Id, id => { });
			yield return Until(() => screen.Editor != null && screen.Live != null, 30f);
			app.Show(screen);
			yield return Played(screen);
			AbilityEditor editor = screen.Editor;
			string hit = ModSoundGroups.OwnName(editor.IdWhenSaved, "hit");
			ModSoundGroups.Write(raiders.Root, hit, new[] { tone });
			editor.SetSounds("krl_sfx_combatGeneric_knockback", hit);
			yield return Played(screen);
			screen.OpenSounds();
			yield return Settle(0.5f);
			yield return Shot(folder, "t36-ability-sounds", failures);
			editor.SetOwnWords(true);
			editor.SetText(AbilityTextPart.Description, TextLanguages.English, "A burning blade: {" + (editor.Values.Select(v => v.name).FirstOrDefault() ?? "damage") + "} magic damage, and the enemy burns for 2 turns.");
			yield return Played(screen);
			DockedPanel words = screen.OpenWords(TextLanguages.English);
			yield return Settle(0.5f);
			ShowAtTop(TextIn(words == null ? null : words.Content, StudioText.Get("words.ability.description")), 4f);
			yield return Settle(0.3f);
			yield return Shot(folder, "t37-ability-words", failures);
			ShowAtTop(TextIn(words == null ? null : words.Content, StudioText.Get("words.ability.preview")), 4f);
			yield return Settle(0.3f);
			yield return Shot(folder, "t37-tooltip", failures);
			IconPictureDialog own = new IconPictureDialog(raiders.Root, IconPictureDialog.IconFor(editor.IdWhenSaved, screen.Live.Content.Catalogue.Abilities.Select(a => a.icon)), made => { });
			string read = own.Read(Path.Combine(art, "arcane-burst", "6.png"));
			if (Step(read == null, "a picture of the arcane burst made into an icon" + (read != null ? ": " + read : ""), failures))
			{
				editor.SetIcon(own.Use());
			}
			app.Show(screen);
			yield return Played(screen);
			UiAnchors.Reveal(UiAnchors.Find("ability.card"));
			yield return Settle(0.3f);
			yield return Shot(folder, "t37-icon-card", failures);
			screen.Save();
			Step(!screen.Editor.Dirty && File.Exists(AbilityFiles.FileOf(raiders.Root, screen.Editor.Draft.Id)), "Fire Slash saved with its sounds and own icon", failures);
			her.Draft.Lore[CharacterText.English] = "A blade from the bogs that never leaves a friend behind.";
			her.Draft.Name["de"] = "Proto-Klinge";
			her.Draft.Lore["de"] = "Eine Klinge aus den Sümpfen, die nie jemanden zurücklässt.";
			her.Touch(WorkbenchChange.Name);
			string written = her.Save();
			Step(written == null, "Proto Blade saved with its story and German name" + (written != null ? ": " + written : ""), failures);
			TranslationsPage languages = new TranslationsPage(StudioMods.Read(raiders.Root), "de");
			app.Show(languages);
			yield return Settle(0.5f);
			yield return Shot(folder, "t37-languages", failures);
			WritingLanguage.Set(TextLanguages.English);
		}

		/// <summary>Tutorial 35's pictures: Grub given Fire Slash, How it fights with its AI given (closest first) and walking to the nearest enemy, the AI playing three rounds, and How enemies use Fire Slash alone with Finisher picked.</summary>
		private static IEnumerator Fights(StudioApp app, string folder, StudioMod raiders, string blade, Action<int> failures)
		{
			string grubId = StudioMods.Read(raiders.Root).Characters.FirstOrDefault(c => c.StartsWith("Grub", StringComparison.Ordinal));
			WorkbenchSession grub = grubId == null ? null : WorkbenchSession.Of(raiders.Root, grubId, ContentCharacterSource.Game);
			if (!Step(grub != null, "Grub opened for How it fights", failures))
			{
				yield break;
			}
			grub.SetTrait(grub.Draft.Traits.Count, "fire_slash");
			WorkbenchPage page = new WorkbenchPage(grub);
			app.Show(page);
			yield return Settle(1.2f);
			CharacterAiDialog fights = new CharacterAiDialog(grub);
			app.ShowDialog(fights);
			yield return Settle(0.5f);
			fights.Move(MoveWay.Nearest);
			fights.Give("fire_slash", AiPreset.Closest);
			yield return Settle(2.0f);
			yield return Shot(folder, "t35-how-it-fights", failures);
			ThemedButton rounds = Button(app, StudioText.Get("ai.watch.play"));
			if (Step(rounds != null, "Let the AI play 3 rounds", failures))
			{
				rounds.onClick.Invoke();
				yield return Settle(3.0f);
				yield return Shot(folder, "t35-rounds", failures);
			}
			app.CloseDialog();
			AbilityAiDialog ability = AbilityAiDialog.Alone(app, raiders.Root, "fire_slash", grub.Content, grub.CastUnit, new Dictionary<string, string>(), () => { });
			yield return Settle(0.5f);
			ability.UsePreset(AiPreset.Finisher);
			yield return Settle(2.0f);
			yield return Shot(folder, "t35-ability-ai", failures);
			app.CloseDialog();
			string why = grub.Save();
			Step(why == null, "Grub saved with Fire Slash for his AI" + (why != null ? ": " + why : ""), failures);
		}

		/// <summary>Tutorial 30's pictures: a new enemy, Bog Orc: where its body comes from, Repaint a game body for the orc warrior, and the body panel once its Aseprite paint file is made (the panel alone: the stage would show the game's parts).</summary>
		private static IEnumerator Repaint(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			WorkbenchSession orc = WorkbenchSession.New(raiders.Root, "Bog Orc", CharacterKind.Enemy, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(orc);
			app.Show(page);
			yield return Settle(1.2f);
			app.ShowDialog(new BodyDialog(() => { }, () => { }, () => { }));
			yield return Settle(0.3f);
			yield return Shot(folder, "t30-body-choice", failures);
			app.CloseDialog();
			CatalogueUnit unit = orc.Content?.Catalogue.Unit(WorkbenchSession.Orc);
			string name = unit == null ? WorkbenchSession.Orc : orc.Content.Catalogue.Text(unit.nameKey) ?? unit.id;
			app.ShowDialog(new RepaintDialog(orc, name, unit?.model, unit?.rig, null));
			yield return Settle(0.3f);
			yield return Shot(folder, "t30-repaint-dialog", failures);
			app.CloseDialog();
			string why = unit == null ? "no orc warrior in the game's units" : orc.UseRepaint(unit.model, unit.rig, Art.Repaint.RepaintFormat.Aseprite);
			if (Step(why == null, "Bog Orc's paint file made" + (why != null ? ": " + why : ""), failures))
			{
				yield return Until(() => orc.ArtReport != null, 30f);
				app.Show(new WorkbenchPage(orc));
				yield return Settle(1.5f);
				yield return Shot(folder, "t30-body-panel", failures);
			}
			orc.Forget();
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>Tutorial 32's pictures: the Start from gallery with Gerald picked and named Bog Knight, Bog Knight's workbench with Guide me, and what was changed from Gerald.</summary>
		private static IEnumerator StartFrom(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			StartFromPage gallery = new StartFromPage(StudioMods.Read(raiders.Root));
			app.Show(gallery);
			yield return Settle(2.5f);
			StartChoice gerald = gallery.Shown.FirstOrDefault(c => c.UnitId == WorkbenchSession.Gerald);
			if (Step(gerald != null, "Gerald in the gallery", failures))
			{
				gallery.Pick(gerald);
				yield return Settle(0.5f);
				TMP_InputField named = app.GetComponentsInChildren<TMP_InputField>().FirstOrDefault(f => f.name == "New name");
				if (named != null)
				{
					named.text = KnightName;
				}
				yield return Settle(0.5f);
				yield return Shot(folder, "t32-gallery", failures);
			}
			WorkbenchSession knight = WorkbenchSession.StartedFrom(raiders.Root, WorkbenchSession.Gerald, KnightName, ContentCharacterSource.Game);
			if (!Step(knight != null, "Bog Knight started from Gerald", failures))
			{
				yield break;
			}
			WorkbenchPage page = new WorkbenchPage(knight);
			app.Show(page);
			yield return Settle(1.5f);
			page.WaysIn?.SetGuiding(true);
			yield return Settle(1.0f);
			yield return Shot(folder, "t32-guide", failures);
			page.WaysIn?.SetGuiding(false);
			knight.Step(CharacterStats.Health, 1);
			knight.Draft.Lore[CharacterText.English] = "A knight of the bog, who learnt the sword from Gerald.";
			knight.Touch(WorkbenchChange.Name);
			app.Show(new WorkbenchPage(knight));
			yield return Settle(1.2f);
			WorkbenchPage shown = app.Page as WorkbenchPage;
			shown?.WaysIn?.ToggleList();
			yield return Settle(0.5f);
			yield return Shot(folder, "t32-differences", failures);
			knight.Forget();
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>Tutorial 33's pictures: the ability library searched for the game's Melee Attack, a copy changed on the ability screen (Bog Smash), and the library's area group with an ability beyond the sentence picked.</summary>
		private static IEnumerator Copy(StudioApp app, string folder, StudioMod raiders, string blade, Action<int> failures)
		{
			string copied = null;
			AbilityLibraryPage library = new AbilityLibraryPage(raiders.Root, blade, MeleeAttack, () => { }, null, id => copied = id);
			app.Show(library);
			yield return Until(() => library.Entries != null, 30f);
			library.Search("melee attack");
			LibraryEntry melee = library.Entries?.FirstOrDefault(e => e.Id == MeleeAttack);
			if (melee != null)
			{
				library.Pick(melee);
			}
			yield return Settle(1.5f);
			yield return Shot(folder, "t33-library", failures);
			library.Search("");
			library.UseGroup(LibraryGroup.Blast, false);
			LibraryEntry beyond = library.Entries?.FirstOrDefault(e => e.Group == LibraryGroup.Blast && e.Advanced && e.Mod == null);
			if (Step(beyond != null, "an area ability beyond the sentence in the library", failures))
			{
				library.Pick(beyond);
				yield return Settle(1.5f);
				yield return Shot(folder, "t33-advanced", failures);
			}
			library.UseGroup(null, false);
			if (melee != null)
			{
				library.Pick(melee);
				library.Copy();
			}
			if (!Step(copied != null, "Melee Attack copied into the mod: " + copied, failures))
			{
				yield break;
			}
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, raiders.Root, copied, blade, id => { });
			yield return Until(() => screen.Editor != null && screen.Live != null, 30f);
			app.Show(screen);
			yield return Played(screen);
			screen.Editor.SetName("Bog Smash");
			PickIn(screen, SlotField.Amount, c => c.Value is AbilityAmount a && a.FromAttack && a.Value == 2 && a.Spread == 0);
			PickExtra(screen, ExtraField.Cooldown, 2);
			yield return Played(screen);
			app.Show(screen);
			yield return Played(screen);
			ThemedButton changed = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Changed from");
			if (Step(changed != null, "the copy's Changed from", failures))
			{
				screen.ShowChanges((RectTransform)changed.transform);
				yield return Settle(0.3f);
			}
			yield return Shot(folder, "t33-changes", failures);
			screen.OpenPopover?.Close();
			screen.Save();
			yield return Settle(0.5f);
		}

		/// <summary>Tutorial 34's first picture: Fire Slash in the advanced view, its settings picked (the other two are AdvancedCapture's own, kept for the same tutorial).</summary>
		private static IEnumerator Advanced(StudioApp app, string folder, StudioMod raiders, string blade, Action<int> failures)
		{
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, raiders.Root, "fire_slash", blade, id => { });
			yield return Until(() => screen.Editor != null && screen.Live != null, 30f);
			app.Show(screen);
			yield return Played(screen);
			screen.ShowAdvanced(true);
			yield return Played(screen);
			yield return Settle(0.5f);
			yield return Shot(folder, "t34-tree", failures);
			yield return Dragged(screen, folder, failures);
			screen.ShowAdvanced(false);
			yield return Safely(AdvancedCapture.Run(app, folder, StudioSettings.ModsFolder, failures), "the advanced view's own pictures", failures);
		}

		/// <summary>Tutorial 34's drag: a Take health added after Fire Slash's burn, dragged in the tree over the top of the burn's Give a modifier (its mark and words showing), pictured, let go outside the tree, and the Take health undone.</summary>
		private static IEnumerator Dragged(AbilitySentenceScreen screen, string folder, Action<int> failures)
		{
			AdvancedSession session = screen.Advanced;
			Lokr.Studio.Abilities.Advanced.OutlineNode burn = Lokr.Studio.Abilities.Advanced.AbilityOutline.All(session.Outline).FirstOrDefault(n => n.Kind == Lokr.Studio.Abilities.Advanced.OutlineKind.Action && n.Name == "ApplyModifier");
			if (!Step(burn != null, "Fire Slash's burn is in its advanced tree", failures))
			{
				yield break;
			}
			session.AddAction(Lokr.Studio.Abilities.Advanced.AdvancedEdits.ItemOf(burn.Path).Parent, int.MaxValue, "RemoveHealth");
			yield return Played(screen);
			Lokr.Studio.Abilities.Advanced.OutlineNode take = session.Picked;
			AdvancedView view = screen.AdvancedPanel;
			if (view != null && view.Rows.TryGetValue(take.Key, out RectTransform from) && view.Rows.TryGetValue(burn.Key, out RectTransform over) && from.GetComponent<AdvancedDragRow>() is AdvancedDragRow drag && drag)
			{
				UnityEngine.EventSystems.PointerEventData data = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, position = Across(from, 0.5f) };
				drag.OnBeginDrag(data);
				data.position = Across(over, 0.25f);
				drag.OnDrag(data);
				yield return Settle(0.3f);
				Step(view.Drop != null, "Take health dragged over Give a modifier shows where it would go", failures);
				yield return Shot(folder, "t34-drag", failures);
				data.position = new Vector2(-100f, -100f);
				drag.OnEndDrag(data);
			}
			else
			{
				Step(false, "Take health's and Give a modifier's rows can be dragged", failures);
			}
			session.Undo();
			yield return Played(screen);
		}

		/// <summary>A screen point down a row (0 its top, 1 its bottom), a third of the way across.</summary>
		private static Vector2 Across(RectTransform row, float down)
		{
			Vector3[] corners = new Vector3[4];
			row.GetWorldCorners(corners);
			Vector3 top = Vector3.Lerp(corners[1], corners[2], 0.33f);
			Vector3 bottom = Vector3.Lerp(corners[0], corners[3], 0.33f);
			return RectTransformUtility.WorldToScreenPoint(null, Vector3.Lerp(top, bottom, down));
		}

		/// <summary>Tutorial 38's staged glow (from PVFX's arcane burst, drawn with Sharp pixels): a glow on the caster's hand from as it starts, made in stages, its second stage a burst from the strike until it finishes, shaking the screen; the effects screen with its stage cards, shown as the caster's cast effect, the burst playing.</summary>
		private static IEnumerator StagedGlow(StudioApp app, string folder, StudioMod raiders, string caster, string source, Action<int> failures)
		{
			EffectsSession glow = EffectsSession.Make(raiders.Root, LookKind.Effect, "Glow", Path.Combine(source, "arcane-burst"), null, null, out string why);
			if (!Step(glow != null, "the glow made" + (why != null ? ": " + why : ""), failures))
			{
				yield break;
			}
			glow.Change(d =>
			{
				d.AttachPoint = "CastPoint";
				d.Timing = LookTiming.AtStart;
				d.Loops = true;
				d.SizePercent = 50;
			});
			glow.SetSharp(true);
			glow.MakeStaged(StudioText.Get("effects.stages.first_name"));
			glow.RenameStage("stage2", "burst");
			foreach (string stage in glow.Draft.Stages.Select(st => st.Name).ToList())
			{
				glow.SetStageSharp(stage, true);
			}
			glow.ChangeStage("burst", st =>
			{
				st.Shake = new LookShake();
				st.Loops = false;
				st.SizePercent = 110;
			});
			Step(glow.Draft.Staged && glow.Draft.Stages.Count == 2, "the glow made in stages (" + string.Join(", ", glow.Draft.Stages.Select(st => st.Name)) + ")", failures);
			EffectsScreen screen = EffectsScreen.Open(app, raiders.Root, glow.Name, caster);
			yield return Until(() => screen.Content != null && screen.Stage?.Stage != null && screen.Session != null, 30f);
			screen.AsCast = true;
			yield return Settle(1.0f);
			screen.Replay();
			yield return null;
			yield return Until(() => screen.Stage?.Look != null && screen.Stage.Look.Effect == glow.Name && screen.Stage.Look.Sent.Contains("AbilityAction") && screen.Stage.Look.Showing, 15f);
			float scale = Time.timeScale;
			Time.timeScale = 0f;
			Step(screen.Stage?.Look != null && screen.Stage.Look.Showing, "the glow's burst shows on the caster (" + (screen.Stage?.Look != null ? screen.Stage.Look.Effect + ", sent " + string.Join(" ", screen.Stage.Look.Sent) : "no look on the stage: " + (screen.Stage == null ? "no stage" : "nothing played") + ", session " + screen.Session?.Name) + ")", failures);
			yield return Shot(folder, "t38-stages", failures);
			Time.timeScale = scale;
		}

		/// <summary>Tutorial 55's ray (from PVFX's laser beam, drawn with Sharp pixels): a projectile made a ray of the beam's frames, as wide as a fifth of a hero, its picture repeating and moving toward the target; the effects screen with its ray settings, the ray on the stage from the caster's cast point to the orc.</summary>
		private static IEnumerator BeamRay(StudioApp app, string folder, StudioMod raiders, string caster, string source, Action<int> failures)
		{
			EffectsSession beam = EffectsSession.Make(raiders.Root, LookKind.Projectile, "Beam", Path.Combine(source, "laser-beam"), null, null, out string why);
			if (!Step(beam != null, "the beam made" + (why != null ? ": " + why : ""), failures))
			{
				yield break;
			}
			beam.SetSharp(true);
			string said = beam.UseShot(ShotKind.Ray);
			beam.Change(d => d.Ray = new LookRay { Width = 0.2, Scroll = 2, Repeats = true });
			Step(said == null && beam.Draft.Shot == ShotKind.Ray, "the beam made a ray (" + (said ?? beam.Draft.Describe().Split('\n')[1]) + ")", failures);
			EffectsScreen screen = EffectsScreen.Open(app, raiders.Root, beam.Name, caster);
			yield return Until(() => screen.Content != null && screen.Stage?.Stage != null && screen.Session != null, 30f);
			yield return Settle(1.0f);
			screen.Replay();
			yield return null;
			yield return Until(() => screen.Stage?.Shot != null && screen.Stage.Shot.Flown >= 0.3f && screen.Stage.Shot.GetComponentInChildren<Ironhide.Legends.View.Game.Projectiles.ModRayPicture>() != null, 20f);
			float scale = Time.timeScale;
			Time.timeScale = 0f;
			Step(screen.Stage?.Shot != null && screen.Stage.Shot.GetComponentInChildren<Ironhide.Legends.View.Game.Projectiles.ModRayPicture>() != null, "the beam's ray on the stage", failures);
			yield return Shot(folder, "t55-ray", failures);
			Time.timeScale = scale;
		}

		/// <summary>Tutorial 38's and 39's pictures: Arcane Shot (Proto Arcanist shoots) with New projectile from art reading the arcane bolt, the bolt (Sharp pixels ticked, as the tutorial says) mid-flight on the effects screen, the sentence's look with the arcane burst on each unit hit; New particle effect (Fire sparks from Embers), its settings once orange, rising slowly and glowing (scrolled to How it is drawn), and a copy of the game's fireball hit with its colours turned to −160°.</summary>
		private static IEnumerator Looks(StudioApp app, string folder, StudioMod raiders, string blade, string art, Action<int> failures)
		{
			string source = Path.Combine(raiders.Root, "source");
			string caster = arcanist ?? blade;
			CopyFolder(Path.Combine(art, "arcane-bolt"), Path.Combine(source, "arcane-bolt"));
			CopyFolder(Path.Combine(art, "arcane-burst"), Path.Combine(source, "arcane-burst"));
			AbilitySentenceScreen toss = AbilitySentenceScreen.Open(app, raiders.Root, null, caster, id => { });
			yield return Until(() => toss.Editor != null && toss.Live != null && app.Dialog is AbilityKindDialog, 30f);
			app.CloseDialog();
			toss.UseEditor(AbilityEditor.New(raiders.Root, AbilityKind.Shoot, StudioText.Get("ability_screen.new.name"), toss.Editor.Caster));
			toss.Editor.SetName(ShotName);
			EffectsScreen effects = EffectsScreen.Open(app, raiders.Root, null, caster, name => { }, null, ShotName);
			yield return Until(() => effects.Content != null, 30f);
			NewLookDialog look = new NewLookDialog(raiders.Root, LookKind.Projectile, effects.Content, made => effects.UseSession(made), "Arcane bolt");
			app.ShowDialog(look);
			look.Read(app, Path.Combine(source, "arcane-bolt"));
			yield return Settle(0.3f);
			Step(look.Found.Count > 0, "the arcane bolt's frames read", failures);
			yield return Shot(folder, "t38-new-projectile", failures);
			EffectsSession bottle = look.Make(app);
			if (!Step(bottle != null, "the arcane bolt made", failures))
			{
				yield break;
			}
			bottle.SetSharp(true);
			yield return Settle(1.0f);
			effects.Replay();
			yield return null;
			yield return Until(() => effects.Stage?.Shot != null && !effects.Stage.Shot.Arrived && effects.Stage.Shot.Progress >= 0.45f, 20f);
			float scale = Time.timeScale;
			Time.timeScale = 0f;
			yield return Shot(folder, "t38-bolt-flying", failures);
			Time.timeScale = scale;
			EffectsSession pop = EffectsSession.Make(raiders.Root, LookKind.Effect, "Arcane burst", Path.Combine(source, "arcane-burst"), null, effects.Content, out string why);
			Step(pop != null, "the arcane burst made" + (why != null ? ": " + why : ""), failures);
			pop?.SetSharp(true);
			toss.Editor.SetLook(ExtraField.Projectile, bottle.Name);
			if (pop != null)
			{
				toss.Editor.SetLook(ExtraField.HitEffect, pop.Name);
			}
			app.Show(toss);
			yield return Played(toss);
			yield return Shot(folder, "t38-look-line", failures);
			toss.Save();
			Step(!toss.Editor.Dirty && !toss.Editor.IsNew && File.Exists(AbilityFiles.FileOf(raiders.Root, toss.Editor.Draft.Id)), ShotName + " saved", failures);
			yield return StagedGlow(app, folder, raiders, caster, source, failures);
			CopyFolder(Path.Combine(art, "laser-beam"), Path.Combine(source, "laser-beam"));
			yield return BeamRay(app, folder, raiders, caster, source, failures);
			EffectsScreen screen = EffectsScreen.Open(app, raiders.Root, null, blade);
			yield return Until(() => screen.Content != null, 30f);
			NewParticlesDialog particles = new NewParticlesDialog(raiders.Root, screen.Content, made => screen.UseSession(made));
			app.ShowDialog(particles);
			yield return Settle(0.3f);
			Button(app, EffectsScreen.StartWords("embers"))?.onClick.Invoke();
			yield return Settle(0.2f);
			Search(app, "Fire sparks");
			yield return Settle(0.2f);
			yield return Shot(folder, "t39-new-particles", failures);
			EffectsSession sparks = particles.Make(app);
			Step(sparks != null && LookNames.Words(sparks.Name) == "Fire sparks", "Fire sparks made from Embers (" + sparks?.Name + ")", failures);
			yield return Settle(1.0f);
			if (sparks != null && sparks.Particles != null)
			{
				sparks.ChangeParticles(d =>
				{
					d.Color = "#FF6A3D";
					d.Gravity = -0.1;
					d.Blend = "additive";
				});
				yield return Settle(1.0f);
				ThemedButton glowing = Button(app, EffectsScreen.BlendWords("additive"));
				UiAnchors.Reveal(glowing == null ? null : (RectTransform)glowing.transform);
				yield return Settle(0.3f);
			}
			yield return Shot(folder, "t39-particle-settings", failures);
			EffectsSession copy = EffectsSession.MakeVariant(raiders.Root, "Blue fire", FireballHit, LookKind.Effect, screen.Content);
			if (Step(copy != null, "a copy of the game's fireball hit made", failures))
			{
				copy.ChangeVariant(d =>
				{
					d.Hue = -160;
					d.Scale = 1.2;
				});
				screen.UseSession(copy);
				yield return Settle(1.0f);
				yield return Shot(folder, "t39-copy-settings", failures);
			}
			yield return LayeredGlow(app, folder, raiders, blade, source, failures);
			yield return BundleShaderPictures(app, folder, raiders, blade, art, pop?.Name, failures);
			yield return BlockShaderPictures(app, folder, raiders, blade, pop?.Name, failures);
		}

		/// <summary>The sprites drawn with the game's building-block shader now.</summary>
		private static List<SpriteRenderer> Blocked()
		{
			return UnityEngine.Object.FindObjectsOfType<SpriteRenderer>().Where(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "LoKR Modding/Blocks").ToList();
		}

		/// <summary>Tutorial 58's pictures: the arcane burst drawn with the game's building blocks: Draw it with's choices with Building blocks, the stack Burning away starts (three cards with their settings), a picture layer of our spark added (adding light, moving up) with the dissolve's amount typed, and the burst burning away with sparks on the unit hit on the stage.</summary>
		private static IEnumerator BlockShaderPictures(StudioApp app, string folder, StudioMod raiders, string caster, string burst, Action<int> failures)
		{
			if (!Step(burst != null, "the arcane burst for tutorial 58", failures))
			{
				yield break;
			}
			EffectsScreen screen = EffectsScreen.Open(app, raiders.Root, burst, caster);
			yield return Until(() => screen.Content != null && screen.Session != null, 30f);
			screen.Session.Change(d => d.Shader = LookShader.OfBlocks(new LookBlock[0]));
			yield return Settle(1.0f);
			RectTransform choice = Chip(app, EffectsScreen.PresetWords(Ironhide.Legends.Model.Content.ShaderPresetSpec.BlocksKey));
			if (!Step(choice != null, "the look's shader chip says Building blocks", failures))
			{
				yield break;
			}
			UiAnchors.Reveal(choice);
			yield return Settle(0.3f);
			choice.GetComponent<ThemedButton>().onClick.Invoke();
			yield return Settle(0.3f);
			Step(screen.OpenPopover != null, "Draw it with's choices open", failures);
			yield return Shot(folder, "t58-choice", failures);
			screen.OpenPopover?.Close();
			yield return Settle(0.2f);
			ThemedButton burning = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "shader preset burning");
			if (!Step(burning != null, "the ready stack Burning away", failures))
			{
				yield break;
			}
			burning.onClick.Invoke();
			yield return Settle(1.0f);
			Step(screen.Session.Draft.Shader != null && screen.Session.Draft.Shader.Blocks.Count == 3, "Burning away's three blocks", failures);
			UiAnchors.Reveal(app.GetComponentsInChildren<TMP_InputField>().Where(f => f.name == "Typed shader block 1 amount").Select(f => (RectTransform)f.transform.parent.parent).FirstOrDefault());
			yield return Settle(0.3f);
			yield return Shot(folder, "t58-stack", failures);
			screen.Session.Change(d =>
			{
				d.Shader.Blocks[0].Values["amount"] = "0.8";
				d.Shader.Blocks.Add(new LookBlock { Name = "layer", Values = { ["image"] = "fx-spark", ["mix"] = "add", ["scrollY"] = "0.6" } });
			});
			yield return Settle(1.0f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "shader block 4 mix"));
			yield return Settle(0.3f);
			Step(app.GetComponentsInChildren<RectTransform>().Any(r => r.name == "shader block 4 image"), "the layer's picture chip", failures);
			yield return Shot(folder, "t58-layer", failures);
			screen.AsCast = false;
			yield return null;
			yield return Until(() => screen.Stage?.Look != null && screen.Stage.Look.Showing && Blocked().Count > 0, 15f);
			yield return Settle(0.4f);
			float scale = Time.timeScale;
			Time.timeScale = 0f;
			Step(Blocked().Count > 0, "the burst drawn with the building blocks shows on the unit hit on the stage (" + Blocked().Count + " sprites drawn with LoKR Modding/Blocks)", failures);
			yield return Shot(folder, "t58-stage", failures);
			Time.timeScale = scale;
		}

		/// <summary>The sprites drawn with the tutorial's own shader (My Mod/Stripes) now.</summary>
		private static List<SpriteRenderer> Striped()
		{
			return UnityEngine.Object.FindObjectsOfType<SpriteRenderer>().Where(r => r.enabled && r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "My Mod/Stripes").ToList();
		}

		/// <summary>Tutorial 57's pictures: the tutorial's own bundle of shaders (art/my-shader/bundles: My Mod/Stripes and its material my-stripes, built for Linux and Windows) put in the mod, the arcane burst drawn with the material: Draw it with's choices ending in From your bundle, the bundle's material and shader to pick, the material's colours and numbers (its stripes made 8), and the burst in its stripes on the unit hit on the stage.</summary>
		private static IEnumerator BundleShaderPictures(StudioApp app, string folder, StudioMod raiders, string caster, string art, string burst, Action<int> failures)
		{
			string bundles = Path.Combine(art, "my-shader", Ironhide.Legends.Model.Content.ModBundles.Folder);
			if (!Step(burst != null && Directory.Exists(bundles), "the arcane burst and the tutorial's bundles for tutorial 57", failures))
			{
				yield break;
			}
			CopyFolder(bundles, Path.Combine(raiders.Root, Ironhide.Legends.Model.Content.ModBundles.Folder));
			EffectsScreen screen = EffectsScreen.Open(app, raiders.Root, burst, caster);
			yield return Until(() => screen.Content != null && screen.Session != null, 30f);
			screen.Session.Change(d => d.Shader = new LookShader { Preset = Ironhide.Legends.Model.Content.ShaderPresetSpec.BundleKey, Bundle = "my-stripes" });
			yield return Settle(1.0f);
			RectTransform choice = Chip(app, EffectsScreen.PresetWords(Ironhide.Legends.Model.Content.ShaderPresetSpec.BundleKey));
			if (!Step(choice != null, "the look's shader chip says From your bundle", failures))
			{
				yield break;
			}
			UiAnchors.Reveal(choice);
			yield return Settle(0.3f);
			choice.GetComponent<ThemedButton>().onClick.Invoke();
			yield return Settle(0.3f);
			Step(screen.OpenPopover != null, "Draw it with's choices open", failures);
			yield return Shot(folder, "t57-choice", failures);
			screen.OpenPopover?.Close();
			yield return Settle(0.2f);
			ThemedButton pick = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "shader bundle");
			if (Step(pick != null, "the bundle's shaders and materials chip", failures))
			{
				UiAnchors.Reveal((RectTransform)pick.transform);
				yield return Settle(0.3f);
				pick.onClick.Invoke();
				yield return Settle(0.3f);
				Step(screen.OpenPopover != null, "the bundle's material and shader listed", failures);
				yield return Shot(folder, "t57-pick", failures);
				screen.OpenPopover?.Close();
				yield return Settle(0.2f);
			}
			screen.Session.Change(d => d.Shader.Values["_Stripes"] = "8");
			yield return Settle(0.5f);
			UiAnchors.Reveal(app.GetComponentsInChildren<TMP_InputField>().Where(f => f.name == "Typed shader _Speed").Select(f => (RectTransform)f.transform.parent.parent).FirstOrDefault());
			yield return Settle(0.3f);
			Step(app.GetComponentsInChildren<TMP_InputField>().Any(f => f.name == "Typed shader _Stripes"), "the material's numbers typed", failures);
			yield return Shot(folder, "t57-values", failures);
			screen.AsCast = false;
			yield return null;
			yield return Until(() => screen.Stage?.Look != null && screen.Stage.Look.Showing && Striped().Count > 0, 15f);
			yield return Settle(0.2f);
			float scale = Time.timeScale;
			Time.timeScale = 0f;
			Step(Striped().Count > 0, "the striped burst shows on the unit hit on the stage (" + Striped().Count + " sprites drawn with My Mod/Stripes; its look " + (screen.Stage?.Look == null ? "none" : screen.Stage.Look.Effect + (screen.Stage.Look.Showing ? " showing" : " not showing")) + ")", failures);
			yield return Shot(folder, "t57-stage", failures);
			Time.timeScale = scale;
		}

		/// <summary>Tutorial 56's pictures: New particle effect starting from A glow with sparks and smoke (Magic glow), its layers' cards with the sparks picked, their size over their life growing then shrinking (the curve graph), their colour over their life white to blue (the gradient bar) with the arcane burst's frames as their sprite sheet, and the glow on the caster on the stage.</summary>
		private static IEnumerator LayeredGlow(StudioApp app, string folder, StudioMod raiders, string caster, string source, Action<int> failures)
		{
			EffectsScreen screen = EffectsScreen.Open(app, raiders.Root, null, caster);
			yield return Until(() => screen.Content != null, 30f);
			NewParticlesDialog particles = new NewParticlesDialog(raiders.Root, screen.Content, made => screen.UseSession(made));
			app.ShowDialog(particles);
			yield return Settle(0.3f);
			Button(app, EffectsScreen.StartWords("layered"))?.onClick.Invoke();
			yield return Settle(0.2f);
			Search(app, "Magic glow");
			yield return Settle(0.2f);
			yield return Shot(folder, "t56-new", failures);
			EffectsSession glow = particles.Make(app);
			if (!Step(glow != null && glow.Particles != null && glow.Particles.Layers.Count == 3, "Magic glow made of three layers (" + glow?.Name + ")", failures))
			{
				yield break;
			}
			yield return Until(() => screen.Session != null && screen.Session.Name == glow.Name, 10f);
			screen.Session.PickLayer(1);
			string why = screen.Session.UseFrames(Directory.GetFiles(Path.Combine(source, "arcane-burst"), "*.png").OrderBy(f => int.Parse(Path.GetFileNameWithoutExtension(f), System.Globalization.CultureInfo.InvariantCulture)).ToList());
			Step(why == null, "the sparks play the arcane burst's frames" + (why != null ? ": " + why : ""), failures);
			screen.Session.ChangeLayer(l =>
			{
				l.SetValue("sizeOverLifetime.size", ParticlePresets.Curve("up_down"));
				l.SetColour("colorOverLifetime.color", ParticleColour.Over(ParticlePresets.Gradient("white_blue")));
			});
			yield return Settle(1.0f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(t => t.name == "Layer 1"));
			yield return Settle(0.3f);
			yield return Shot(folder, "t56-layers", failures);
			UiAnchors.Reveal(app.GetComponentsInChildren<TMP_InputField>().Where(f => f.name == "Typed sizeOverLifetime.size keys").Select(f => (RectTransform)f.transform.parent.parent).FirstOrDefault());
			yield return Settle(0.3f);
			Step(app.GetComponentsInChildren<ParticleCurveGraph>().Any(), "the sparks' size over their life as a curve graph", failures);
			yield return Shot(folder, "t56-curve", failures);
			UiAnchors.Reveal(app.GetComponentsInChildren<ParticleGradientBar>().Select(g => (RectTransform)g.transform.parent).FirstOrDefault());
			yield return Settle(0.3f);
			Step(app.GetComponentsInChildren<ParticleGradientBar>().Any(), "their colour over their life as a gradient bar", failures);
			yield return Shot(folder, "t56-gradient", failures);
			screen.AsCast = true;
			screen.Replay();
			yield return null;
			yield return Until(() => screen.Stage?.Look != null && screen.Stage.Look.Effect == glow.Name && screen.Stage.Look.Showing, 15f);
			yield return Settle(0.35f);
			float scale = Time.timeScale;
			Time.timeScale = 0f;
			Step(screen.Stage?.Look != null && screen.Stage.Look.Showing, "the magic glow shows on the caster", failures);
			yield return Shot(folder, "t56-stage", failures);
			Time.timeScale = scale;
		}

		/// <summary>Tutorial 40's pictures: a quick fight from Proto Blade's workbench on its first turn (its action bar, an aim, a walk, an orc's portrait menu, the Tools card), Change the fight, its end with the AI playing its side, and a fight of the game on its battlefield after its opening.</summary>
		private static IEnumerator QuickFightPictures(StudioApp app, string folder, WorkbenchSession her, Action<int> failures)
		{
			app.Show(new WorkbenchPage(her));
			yield return Settle(1.0f);
			QuickFightPage page = QuickFightPage.Open(app, her);
			page.Session.Seed = QuickFightCapture.Seed;
			page.Restart();
			page.SetSpeed(2f);
			yield return Until(() => page.Waiting || page.Session.Fight == null || page.Session.Fight.Over, 30f);
			if (!Step(page.Waiting, "Proto Blade's first turn waits for an order", failures))
			{
				yield break;
			}
			yield return Settle(0.5f);
			yield return Shot(folder, "t40-your-turn", failures);
			yield return AimPicture(folder, page, failures);
			if (!Step(page.Waiting, "Proto Blade's first turn waits for an order after the aim", failures))
			{
				yield break;
			}
			QuickFight aimed = page.Session.Fight;
			page.PickWalk();
			BoardHex walkFrom = aimed.Units[aimed.Turn.unit].hex;
			BoardHex walkTo = aimed.Turn.walk.OrderByDescending(h => QuickFightCapture.Distance(h, walkFrom)).ThenBy(h => h.row).FirstOrDefault();
			page.Tint(-1, walkTo);
			yield return Settle(0.4f);
			Step(page.ShownPath != null, "pointing at a lit hex draws the walk", failures);
			yield return Shot(folder, "t40-walk", failures);
			page.CancelAim();
			int orc = page.Session.Fight.Units.Where(u => !u.ally && !u.dead && !u.gone).Select(u => u.index).DefaultIfEmpty(-1).First();
			page.TurnBar?.Open(orc);
			yield return Settle(0.4f);
			Step(page.TurnBar != null && page.TurnBar.MenuOf == orc, "an orc's portrait menu opens in the turn order", failures);
			yield return Shot(folder, "t40-turn-order", failures);
			page.TurnBar?.Close();
			page.ToggleTools();
			yield return Settle(0.4f);
			Step(page.Tools != null && page.Tools.Open, "the Tools card opens on Proto Blade", failures);
			yield return Shot(folder, "t40-tools", failures);
			page.CloseTools();
			page.ChangeFight();
			yield return Settle(0.4f);
			yield return Shot(folder, "t40-change", failures);
			app.CloseDialog();
			page.SetSpeed(4f);
			page.AiPlays(true);
			yield return Until(() => page.Session.Fight != null && page.Session.Fight.Over && page.Player.CaughtUp, 120f);
			Step(page.Session.Fight != null && page.Session.Fight.Over, "the quick fight ended", failures);
			yield return Settle(0.6f);
			yield return Shot(folder, "t40-the-end", failures);
			page.Session.OnEncounter = "combat_shrine";
			page.Session.Seed = QuickFightCapture.Seed;
			page.Session.ByHand.Clear();
			page.AiPlays(false);
			page.SetSpeed(1f);
			page.Restart();
			yield return Until(() => page.Waiting || page.Session.Fight == null || page.Session.Fight.Over, 60f);
			Step(page.Waiting && page.Player.Place != null, "Proto Blade's first turn on the fight's battlefield, after its opening", failures);
			yield return Settle(0.4f);
			yield return Shot(folder, "t40-battlefield", failures);
			page.Session.Dispose();
		}

		/// <summary>Tutorial 40's aim picture: the ability picked pointed at an orc it reaches this turn, its damage shown (when none does from where the orcs start, the first orc stands a walk away from Proto Blade, two hexes, else next to it, for it, the fight restarted with its seed, and is put back after); a step that fails when none can be reached.</summary>
		private static IEnumerator AimPicture(string folder, QuickFightPage page, Action<int> failures)
		{
			QuickFightSession session = page.Session;
			BoardHex? kept = session.Enemies.Count > 0 ? session.Enemies[0].Hex : null;
			FightUnitState reached = Reachable(page);
			for (int away = 2; reached == null && away >= 1 && session.Enemies.Count > 0 && session.Fight?.Turn != null; away--)
			{
				BoardHex her = session.Fight.Units[session.Fight.Turn.unit].hex;
				session.Enemies[0].Hex = new BoardHex(her.column + away, her.row);
				page.Restart();
				yield return Until(() => page.Waiting || session.Fight == null || session.Fight.Over, 30f);
				yield return Settle(0.3f);
				reached = page.Waiting ? Reachable(page) : null;
			}
			if (Step(reached != null, "an orc " + page.Selected + " reaches this turn", failures))
			{
				page.Tint(reached.index);
				page.FinishPreview();
				yield return Settle(0.4f);
				Step(page.ShownPreview != null, "pointing at an orc in reach works out what " + page.Selected + " does", failures);
				yield return Shot(folder, "t40-aim", failures);
				page.CancelAim();
			}
			if (session.Enemies.Count > 0 && session.Enemies[0].Hex != kept)
			{
				session.Enemies[0].Hex = kept;
				page.Restart();
				yield return Until(() => page.Waiting || session.Fight == null || session.Fight.Over, 30f);
				yield return Settle(0.3f);
			}
		}

		/// <summary>The orc nearest the unit whose turn it is that the ability picked reaches this turn (walking up to it first, as a click does), or null.</summary>
		private static FightUnitState Reachable(QuickFightPage page)
		{
			QuickFight fight = page.Session.Fight;
			if (fight == null || fight.Turn == null || page.Selected == null)
			{
				return null;
			}
			BoardHex at = fight.Units[fight.Turn.unit].hex;
			return fight.Units.Where(u => !u.ally && !u.dead && !u.gone && fight.Reach(page.Selected, u.index).refusal == null).OrderBy(u => QuickFightCapture.Distance(u.hex, at)).FirstOrDefault();
		}

		/// <summary>The first object of a name on the screen, or null.</summary>
		private static Transform Under(StudioApp app, string name)
		{
			return app.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == name);
		}

		/// <summary>The text showing these words inside a part of the screen, as a rectangle, or null.</summary>
		private static RectTransform TextIn(Transform inside, string words)
		{
			TextMeshProUGUI text = inside == null ? null : inside.GetComponentsInChildren<TextMeshProUGUI>().FirstOrDefault(t => t.text == words);
			return text == null ? null : text.rectTransform;
		}

		/// <summary>Scrolls the nearest list a part is in so the part's top is a gap under the list's top (as far as the list scrolls).</summary>
		private static void ShowAtTop(RectTransform part, float gap)
		{
			UnityEngine.UI.ScrollRect list = part == null ? null : part.GetComponentInParent<UnityEngine.UI.ScrollRect>();
			if (list == null || list.content == null)
			{
				return;
			}
			Canvas.ForceUpdateCanvases();
			RectTransform view = list.viewport != null ? list.viewport : (RectTransform)list.transform;
			Vector3[] corners = new Vector3[4];
			part.GetWorldCorners(corners);
			float top = list.content.rect.yMax - list.content.InverseTransformPoint(corners[1]).y;
			float room = Mathf.Max(0f, list.content.rect.height - view.rect.height);
			list.content.anchoredPosition = new Vector2(list.content.anchoredPosition.x, Mathf.Clamp(top - gap, 0f, room));
			list.velocity = Vector2.zero;
			Canvas.ForceUpdateCanvases();
		}
	}
}
