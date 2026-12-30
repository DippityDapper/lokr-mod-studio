using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The written tutorials' pictures (-capture DIR -capture-tutorials ART; the newer tutorials' in TutorialCapture.More): with the game's art kept out (PlainPictures: plain hexes, stand-in units drawn from Kenney's CC0 art in ART/stand-ins, placeholder icons), it walks each tutorial's steps in a mods folder of its own (Bog Raiders: Proto Blade from ART's Aseprite and Krita files, Proto Arcanist from its sprite sheet, Proto Marksman and Grub the Zombie from their PNG frames, a fire slash), from the first screens to the workbench, the ability screen, the play test dialog, the test profile dialogs (RunSetupCapture), the link to a stand-in game and, last, the latest tutorials' screens (TutorialCapture.Later); each picture tNN-name.png (NN the tutorial's number), a step that fails logged STUDIO_CAPTURE_FAILED.</summary>
	public static partial class TutorialCapture
	{
		/// <summary>The command-line option that pictures the tutorials, naming the folder of their example art.</summary>
		public const string Option = "-capture-tutorials";

		/// <summary>How tall the stand-ins are drawn when the game's own units can't be measured, in stage units.</summary>
		public const float StandInHeight = 1.15f;

		/// <summary>How long a step may take, in seconds.</summary>
		public const float StepSeconds = 60f;

		/// <summary>The hero the tutorials make first, from its Aseprite file.</summary>
		public const string BladeName = "Proto Blade";

		/// <summary>Proto Blade's Aseprite file in the tutorials' art.</summary>
		public const string BladeFile = "proto-blade.aseprite";

		/// <summary>The id of Proto Arcanist, the hero tutorial 5 makes from its sprite sheet (the effects tutorials' caster), once saved.</summary>
		private static string arcanist;

		/// <summary>The id of Proto Marksman, the hero tutorial 7 makes from PNG frames, once saved.</summary>
		private static string marksman;

		/// <summary>The folder of the tutorials' example art these command-line arguments name, as a full path, or null.</summary>
		public static string ArtFolder(IReadOnlyList<string> args)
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

		/// <summary>Pictures every tutorial's steps into folder, in the mods folder mods (made empty), with the example art in art; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string mods, string art, Action<int> failures)
		{
			AudioListener.volume = 0f;
			Directory.CreateDirectory(mods);
			app.Show(new FolderPage());
			yield return Shot(folder, "t02-folder", failures);
			StudioSettings.ModsFolder = mods;
			app.Show(new ModsPage(mods));
			yield return Shot(folder, "t02-mods-empty", failures);
			app.ShowDialog(new NewModDialog(mods, "Bog Raiders"));
			yield return Shot(folder, "t02-new-mod", failures);
			app.CloseDialog();
			StudioMod raiders = StudioMods.Create(mods, "bog-raiders", "Bog Raiders");
			app.Show(new ModsPage(mods));
			yield return Shot(folder, "t02-mods", failures);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Shot(folder, "t02-mod-page", failures);
			app.ShowDialog(new SettingsDialog());
			yield return Shot(folder, "t02-settings", failures);
			app.CloseDialog();
			yield return StandIns(mods, art, failures);
			string source = Path.Combine(raiders.Root, "source");
			Directory.CreateDirectory(source);
			foreach (string file in new[] { BladeFile, "proto-blade-odd-names.aseprite", "proto-blade-storyboard.kra" })
			{
				File.Copy(Path.Combine(art, file), Path.Combine(source, file), true);
			}
			Directory.CreateDirectory(Path.Combine(source, "proto-arcanist"));
			foreach (string file in new[] { "proto-arcanist.png", "proto-arcanist.json" })
			{
				File.Copy(Path.Combine(art, file), Path.Combine(source, "proto-arcanist", file), true);
			}
			foreach (string frames in new[] { "proto-blade-krita", "proto-marksman", "grub-frames" })
			{
				CopyFolder(Path.Combine(art, frames), Path.Combine(source, frames));
			}
			string blade = null;
			yield return Characters(app, folder, raiders, source, failures, id => blade = id);
			if (blade == null)
			{
				Step(false, "Proto Blade saved, for the ability steps", failures);
				yield break;
			}
			yield return Abilities(app, folder, raiders, blade, failures);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Newer(app, folder, raiders, blade, art, failures);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(LinkBar.SaySeconds + 0.5f);
			yield return WithAGame(app, folder, raiders, blade, failures);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return PlayTest(app, folder, blade, failures);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return RunSetupCapture.Run(app, folder, failures);
			yield return Link(app, folder, mods, failures);
			yield return Later(app, folder, raiders, blade, art, failures);
		}

		/// <summary>Makes the stand-ins drawn in place of the game's units (PlainPictures): a hero and an enemy of a mod of their own, each from a folder of PNG frames in art/stand-ins, as tall as the game's hero and orc measured on a stage no picture is taken of; then turns PlainPictures on.</summary>
		private static IEnumerator StandIns(string mods, string art, Action<int> failures)
		{
			float hero = StandInHeight;
			float enemy = StandInHeight;
			StudioStage measure = null;
			StageActor heroActor = null;
			StageActor enemyActor = null;
			try
			{
				measure = StudioStage.Create(StudioContent.Load(mods), 64, 64);
				measure.TryAdd(WorkbenchSession.Gerald, new BoardHex(2, 4), false, out heroActor, out string _);
				measure.TryAdd(WorkbenchSession.Orc, new BoardHex(6, 4), false, out enemyActor, out string _);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_CAPTURE the game's units couldn't be measured: " + exception.Message);
			}
			yield return null;
			yield return null;
			if (heroActor != null && heroActor.Drawn().size.y > 0.1f)
			{
				hero = heroActor.Drawn().size.y;
			}
			if (enemyActor != null && enemyActor.Drawn().size.y > 0.1f)
			{
				enemy = enemyActor.Drawn().size.y;
			}
			if (measure != null)
			{
				measure.Close();
			}
			Debug.Log("STUDIO_CAPTURE_STEP stand-in heights: hero " + hero + ", enemy " + enemy);
			StudioMod standIns = StudioMods.Create(mods, "picture-stand-ins", "Picture stand-ins");
			string heroId = null;
			string enemyId = null;
			yield return StandIn(standIns.Root, "Stand-in Hero", CharacterKind.Hero, Path.Combine(art, "stand-ins", "hero"), hero, failures, id => heroId = id);
			yield return StandIn(standIns.Root, "Stand-in Enemy", CharacterKind.Enemy, Path.Combine(art, "stand-ins", "enemy"), enemy, failures, id => enemyId = id);
			PlainPictures.HeroStandIn = heroId;
			PlainPictures.EnemyStandIn = enemyId;
			PlainPictures.On = true;
			Step(heroId != null && enemyId != null, "the stand-ins made: " + heroId + ", " + enemyId, failures);
		}

		/// <summary>Makes one stand-in: a new character drawn with the art, sized to a height on the stage, saved and forgotten; made gets its id (null when it couldn't be made).</summary>
		private static IEnumerator StandIn(string modRoot, string name, CharacterKind kind, string art, float height, Action<int> failures, Action<string> made)
		{
			WorkbenchSession session = WorkbenchSession.New(modRoot, name, kind, ContentCharacterSource.Game);
			string why = session.UseArt(art);
			if (!Step(why == null, name + " drawn from " + art + (why != null ? ": " + why : ""), failures))
			{
				made(null);
				yield break;
			}
			yield return Read(session);
			if (!Step(session.ArtReport != null && session.ArtReport.FrameHeight > 0, name + "'s art read", failures))
			{
				made(null);
				yield break;
			}
			session.SetPixelsPerUnit(session.ArtReport.FrameHeight / Mathf.Max(0.1f, height));
			session.Draft.Roster.OnRoster = false;
			string saved = session.Save();
			session.Forget();
			made(Step(saved == null, name + " saved" + (saved != null ? ": " + saved : ""), failures) ? session.Draft.Id : null);
		}

		/// <summary>The character tutorials' steps (3 to 12): Proto Blade made, its body, its own art from Aseprite, Krita and storyboard scenes, Proto Arcanist from its sprite sheet, Proto Marksman and Grub the Zombie from PNG frames, animations, stats, levels and abilities, hero and enemy, saving; saved gets Proto Blade's id once it is saved.</summary>
		private static IEnumerator Characters(StudioApp app, string folder, StudioMod raiders, string source, Action<int> failures, Action<string> saved)
		{
			StudioMod mod = StudioMods.Read(raiders.Root);
			app.Show(new ModPage(mod));
			app.ShowDialog(new NewCharacterDialog(mod, BladeName));
			yield return Shot(folder, "t03-new-character", failures);
			app.CloseDialog();
			WorkbenchSession blade = WorkbenchSession.New(raiders.Root, BladeName, CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(blade);
			app.Show(page);
			yield return Settle(1.5f);
			Step(page.View != null && page.View.Character != null, "Proto Blade stands on the stage", failures);
			yield return Shot(folder, "t03-workbench", failures);
			page.WaysIn?.SetGuiding(false);
			yield return Settle(0.5f);
			page.ToggleProblems();
			yield return Shot(folder, "t03-problems", failures);
			page.ToggleProblems();
			yield return Settle(0.3f);
			app.ShowDialog(new BodyDialog(() => { }, () => { }, () => { }));
			yield return Shot(folder, "t04-body-choice", failures);
			app.CloseDialog();
			app.ShowDialog(new CataloguePicker(StudioText.Get("workbench.picker.body_title"), StudioText.Get("workbench.picker.body_intro"), CataloguePicker.Units(blade.Content, blade.Source, true), item => { }));
			Search(app, "orc");
			yield return Shot(folder, "t04-body-picker", failures);
			app.CloseDialog();
			app.ShowDialog(new ArtSourceDialog(blade, null));
			yield return Settle(0.3f);
			yield return Shot(folder, "t05-art-dialog", failures);
			app.CloseDialog();
			yield return UseArt(page, Path.Combine(source, BladeFile), "Proto Blade's Aseprite file", failures);
			page.FitIfFarOff(true);
			yield return Settle(1.0f);
			yield return Shot(folder, "t05-own-art", failures);
			page.PlayAnimation("Attack", WorkbenchAnimations.Label("Attack"));
			yield return Settle(0.35f);
			yield return Shot(folder, "t08-animation-playing", failures);
			InPanel(app, "Abilities", StudioText.Get("workbench.hide"))?.onClick.Invoke();
			yield return Settle(0.3f);
			ThemedButton more = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.label != null && Under(b.transform, "Body") && Enumerable.Range(1, 40).Any(n => b.label.text == StudioText.Plural("workbench.animation.more", n)));
			more?.onClick.Invoke();
			yield return Settle(0.2f);
			page.PlayAnimation("Speak", WorkbenchAnimations.Label("Speak"));
			yield return Settle(0.3f);
			ScrollTo(app, "Body", WorkbenchAnimations.Label("Speak"));
			yield return Settle(0.2f);
			yield return Shot(folder, "t08-animation-list", failures);
			InPanel(app, "Body", StudioText.Get("workbench.animation.fewer"))?.onClick.Invoke();
			yield return Settle(0.2f);
			UnityEngine.UI.ScrollRect bodyList = app.GetComponentsInChildren<UnityEngine.UI.ScrollRect>().FirstOrDefault(r => Under(r.transform, "Body"));
			if (bodyList != null)
			{
				bodyList.verticalNormalizedPosition = 1f;
			}
			InPanel(app, "Abilities", StudioText.Get("workbench.show"))?.onClick.Invoke();
			yield return Settle(0.3f);
			page.ToggleGuide();
			yield return Settle(0.8f);
			yield return Shot(folder, "t04-size-guide", failures);
			page.ToggleGuide();
			yield return Settle(0.3f);
			page.StepStat(CharacterStats.Damage, 2);
			yield return Settle(0.3f);
			ScrollTo(app, "Stats", StudioText.Get("characters.stat.damage"));
			yield return Settle(0.2f);
			yield return Shot(folder, "t09-stat-damage", failures);
			page.StepStat(CharacterStats.Move, 1);
			yield return Settle(0.3f);
			ScrollTo(app, "Stats", StudioText.Get("characters.stat.move"));
			yield return Settle(0.2f);
			yield return Shot(folder, "t09-walk-reach", failures);
			page.ToggleMoreStats();
			yield return Shot(folder, "t09-more-stats", failures);
			page.ToggleMoreStats();
			GiveGeraldsPicks(blade);
			yield return Settle(1.5f);
			yield return Shot(folder, "t10-abilities", failures);
			app.ShowDialog(new CataloguePicker(StudioText.Get("workbench.picker.pick_title", ("level", 2)), StudioText.Get("workbench.picker.ability_intro"), CataloguePicker.Abilities(blade.Content), item => { }));
			Search(app, "shield");
			yield return Shot(folder, "t10-pick-dialog", failures);
			app.CloseDialog();
			WorkbenchSlot pick = WorkbenchAbilities.Groups(blade.Draft).SelectMany(g => g.Slots).FirstOrDefault(s => s.Kind == WorkbenchSlotKind.Pick && s.Ability != null);
			if (Step(pick != null, "Proto Blade has picks to try", failures))
			{
				page.ClickCard(pick);
				yield return Settle(0.45f);
				yield return Shot(folder, "t10-cast", failures);
				yield return Until(() => page.View == null || !page.View.Casting, 10f);
				yield return Settle(0.2f);
				yield return Shot(folder, "t10-happened", failures);
			}
			WorkbenchSlot basic = WorkbenchAbilities.Groups(blade.Draft).SelectMany(g => g.Slots).First(s => s.Kind == WorkbenchSlotKind.Basic);
			yield return ClosePicked(app, page);
			page.View?.MoveOpponent(new BoardHex(9, 4));
			page.ClickCard(basic);
			yield return Settle(0.4f);
			yield return Shot(folder, "t10-out-of-reach", failures);
			yield return ClosePicked(app, page);
			page.ResetStage();
			yield return Settle(0.5f);
			Step(blade.Picked == null, "the ability bar closed and the stage reset after tutorial 10's tries", failures);
			blade.ShowLevel(1);
			yield return Settle(0.4f);
			yield return Shot(folder, "t10-level-2", failures);
			blade.ShowLevel(0);
			yield return Settle(0.3f);
			app.ShowDialog(new CataloguePicker(StudioText.Get("workbench.picker.opponent_title"), StudioText.Get("workbench.picker.opponent_intro"), CataloguePicker.Units(blade.Content, blade.Source, false), item => { }));
			Search(app, "orc");
			yield return Shot(folder, "t11-opponent-picker", failures);
			app.CloseDialog();
			string why = blade.Save();
			Step(why == null, "Proto Blade saved" + (why != null ? ": " + why : ""), failures);
			yield return Settle(0.5f);
			yield return Shot(folder, "t12-saved", failures);
			blade.Rename("Proto Blade the Bold");
			yield return Settle(0.2f);
			page.Leave();
			yield return Shot(folder, "t12-leave", failures);
			ThemedButton keep = Button(app, StudioText.Get("workbench.leave.keep"));
			Step(keep != null, "the leave dialog's Keep them for later", failures);
			keep?.onClick.Invoke();
			yield return Shot(folder, "t12-mod-page-kept", failures);
			blade.Rename(BladeName);
			blade.Save();
			string bladeId = blade.Draft.Id;
			saved(why == null ? bladeId : null);
			page = new WorkbenchPage(blade);
			app.Show(page);
			yield return Settle(1.0f);
			yield return UseArt(page, Path.Combine(source, "proto-blade-krita"), "Proto Blade's Krita files", failures);
			page.FitIfFarOff(true);
			yield return Settle(1.0f);
			yield return Shot(folder, "t06-krita-files", failures);
			yield return UseArt(page, Path.Combine(source, "proto-blade-storyboard.kra"), "Proto Blade's storyboard scenes", failures);
			yield return Settle(0.5f);
			yield return Shot(folder, "t06-storyboard", failures);
			yield return PlaysAs(app, folder, page, source, failures);
			yield return UseArt(page, Path.Combine(source, BladeFile), "Proto Blade's Aseprite file again", failures);
			blade.RolePlans(out List<ArtRoleGone> gone);
			foreach (ArtRoleGone kept in gone)
			{
				blade.ForgetRole(kept.ArtistName);
			}
			blade.RolePlans(out List<ArtRoleGone> left);
			Step(left.Count == 0, "Proto Blade's roles for its other tags forgotten", failures);
			blade.Save();
			yield return Settle(0.5f);
			yield return OtherHero(app, folder, raiders, "Proto Arcanist", Path.Combine(source, "proto-arcanist"), "t05-sprite-sheet", failures, id => arcanist = id);
			yield return OtherHero(app, folder, raiders, "Proto Marksman", Path.Combine(source, "proto-marksman"), "t07-png-frames", failures, id => marksman = id);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			app.ShowDialog(new NewCharacterDialog(StudioMods.Read(raiders.Root), "Grub the Zombie"));
			ToggleEnemy(app);
			yield return Shot(folder, "t11-new-enemy", failures);
			app.CloseDialog();
			WorkbenchSession grub = WorkbenchSession.New(raiders.Root, "Grub the Zombie", CharacterKind.Enemy, ContentCharacterSource.Game);
			WorkbenchPage grubPage = new WorkbenchPage(grub);
			app.Show(grubPage);
			yield return Settle(1.2f);
			yield return UseArt(grubPage, Path.Combine(source, "grub-frames"), "Grub's PNG frames", failures);
			grubPage.FitIfFarOff(true);
			yield return Settle(1.0f);
			yield return Shot(folder, "t07-grub-frames", failures);
			ThemedButton bigger = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Bigger" && Under(b.transform, "Body"));
			Step(bigger != null, "Grub's size +", failures);
			bigger?.onClick.Invoke();
			yield return Settle(1.0f);
			Step(grub.SizeShown == 100 + WorkbenchSession.SizeStep, "Grub a step bigger than a game hero (Size " + grub.SizeShown + "%)", failures);
			yield return Shot(folder, "t07-hero-size", failures);
			grubPage.TryIt(null);
			yield return Until(() => grubPage.View == null || !grubPage.View.Casting, 10f);
			yield return Settle(0.2f);
			yield return Shot(folder, "t11-enemy", failures);
			string grubSaved = grub.Save();
			Step(grubSaved == null, "Grub saved" + (grubSaved != null ? ": " + grubSaved : ""), failures);
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Shot(folder, "t12-mod-page", failures);
		}

		/// <summary>The ability tutorials' steps (13 to 20) on the sentence screen, tried by Proto Blade against the stand-in enemies: a new ability's kinds, its first sentence and checks, Tried by's picker of the mod's characters, each slot's choices, a fire slash with a burn and a cooldown played and what happened, out of reach and its fix, an area blast, the icon picker, saving, and an ability shown as its file.</summary>
		private static IEnumerator Abilities(StudioApp app, string folder, StudioMod raiders, string blade, Action<int> failures)
		{
			string saved = null;
			bool returned = false;
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, raiders.Root, null, blade, id =>
			{
				saved = id;
				returned = true;
				ModPage.Saved(app, raiders.Root, id);
			});
			bool ok = false;
			yield return Until(() => screen.Editor != null && app.Dialog is AbilityKindDialog, r => ok = r);
			if (!Step(ok, "the ability screen asked for a kind", failures))
			{
				yield break;
			}
			yield return Shot(folder, "t13-kinds", failures);
			app.CloseDialog();
			AbilityEditor editor = screen.Editor;
			yield return Played(screen);
			app.Show(screen);
			yield return Played(screen);
			yield return Shot(folder, "t13-first-sentence", failures);
			screen.PickCaster();
			yield return Settle(2.0f);
			if (Step(app.Dialog is CataloguePicker, "Tried by opened its picker", failures))
			{
				yield return Shot(folder, "t13-tried-by", failures);
				app.CloseDialog();
			}
			editor.SetName("Fire Slash");
			yield return Played(screen);
			yield return Popover(app, screen, SlotField.Kind, folder, "t14-kind-choices", failures);
			yield return Popover(app, screen, SlotField.Target, folder, "t14-target-choices", failures);
			yield return Popover(app, screen, SlotField.Reach, folder, "t15-reach-choices", failures);
			yield return Popover(app, screen, SlotField.Amount, folder, "t16-amount-choices", failures);
			PickIn(screen, SlotField.Amount, c => c.Value is AbilityAmount a && a.FromAttack && a.Value == 2 && a.Spread == 0);
			yield return Popover(app, screen, SlotField.Type, folder, "t16-type-choices", failures);
			PickIn(screen, SlotField.Type, c => c.Value is Lokr.Studio.Abilities.DamageKind k && k == Lokr.Studio.Abilities.DamageKind.Magic);
			screen.OpenPopover?.Close();
			ThemedButton addThen = Button(app, AbilitySentence.AddThenLabel);
			if (Step(addThen != null, "the sentence's Add then", failures))
			{
				addThen.onClick.Invoke();
				yield return null;
				yield return Shot(folder, "t17-then-choices", failures);
				screen.OpenPopover?.Close();
			}
			editor.AddThen(EffectKind.Status);
			yield return Played(screen);
			yield return Popover(app, screen, SlotField.Status, folder, "t17-status-choices", failures);
			PickIn(screen, SlotField.Status, c => c.Value is StatusKind s && s == StatusKind.Burn);
			yield return Played(screen);
			LinePart turns = screen.Editor.Sentence().LastOrDefault(p => p.Slot != null && p.Slot.Field == SlotField.Turns);
			if (Step(turns != null, "the burn's turns", failures))
			{
				screen.OpenSlot(turns, Chip(app, turns.Text));
				screen.Step(turns.Key, 1);
				yield return null;
				yield return Shot(folder, "t17-turns", failures);
				screen.OpenPopover?.Close();
			}
			yield return ExtraPopover(app, screen, ExtraField.Cooldown, folder, "t18-cooldown-choices", failures);
			PickExtra(screen, ExtraField.Cooldown, 3);
			yield return ExtraPopover(app, screen, ExtraField.Cost, folder, "t18-cost-choices", failures);
			yield return ExtraPopover(app, screen, ExtraField.Animation, folder, "t18-animation-choices", failures);
			screen.OpenPopover?.Close();
			yield return Played(screen);
			yield return Shot(folder, "t20-checks", failures);
			screen.PickIcon();
			yield return Settle(0.3f);
			yield return Shot(folder, "t18-icon-dialog", failures);
			app.CloseDialog();
			string icon = screen.Live.Content.Catalogue.Abilities.Where(a => a.mod == null && !string.IsNullOrEmpty(a.icon)).Select(a => a.icon).FirstOrDefault(i => i.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0);
			editor.SetIcon(icon);
			screen.Play();
			yield return Settle(0.5f);
			yield return Shot(folder, "t19-playing", failures);
			yield return Played(screen);
			Step(screen.Readout != null && screen.Readout.Count > 0, "the fire slash was played and said what happened", failures);
			yield return Shot(folder, "t13-sentence", failures);
			screen.AimAt(AbilityBoard.EnemyHexes[1]);
			yield return Played(screen);
			yield return Shot(folder, "t19-aimed", failures);
			screen.AimAt(AbilityBoard.EnemyHexes[2]);
			yield return Played(screen);
			Step(screen.Aimed != null && screen.Aimed.answer == CastAnswers.OutOfRange, "the far enemy is out of reach (" + screen.Aimed?.answer + ")", failures);
			yield return Shot(folder, "t15-out-of-reach", failures);
			ScreenProblem far = screen.Editor.Problems(screen.Aimed, screen.Live.Board.AimedName).FirstOrDefault(p => p.Fixed != null && p.Text.Length > 0);
			if (far != null && screen.Aimed != null && screen.Aimed.answer == CastAnswers.OutOfRange)
			{
				screen.FixProblem(far);
			}
			yield return Played(screen);
			Step(screen.Aimed != null && screen.Aimed.answer == CastAnswers.Aimed, "the reach fix let it reach the far enemy (" + screen.Aimed?.answer + ")", failures);
			yield return Shot(folder, "t15-reach-fixed", failures);
			PickIn(screen, SlotField.Kind, c => c.Value is AbilityKind k && k == AbilityKind.Blast);
			screen.AimAt(AbilityBoard.EnemyHexes[1]);
			yield return Played(screen);
			Step(screen.Aimed != null && screen.Aimed.area.Count > 1, "the blast shows its area (" + screen.Aimed?.area.Count + " hexes)", failures);
			yield return Shot(folder, "t15-blast", failures);
			yield return Popover(app, screen, SlotField.Area, folder, "t15-area-choices", failures);
			PickIn(screen, SlotField.Kind, c => c.Value is AbilityKind k && k == AbilityKind.Strike);
			screen.OpenPopover?.Close();
			yield return Played(screen);
			screen.Save();
			screen.Back();
			yield return Until(() => returned && app.Page is ModPage, r => ok = r);
			Step(ok && saved != null, "the ability was saved as " + saved + " and the screen went back", failures);
			yield return Shot(folder, "t13-saved", failures);
			File.WriteAllText(Path.Combine(raiders.Root, AbilityFiles.Folder, "studio_tutorial_chain.json"), "{\n\t\"studio_tutorial_chain\": {\n\t\t\"InheritsFrom\": \"" + (screen.Live.Content.Catalogue.Unit(WorkbenchSession.Gerald)?.defaultAbility ?? "gerald_swing") + "\",\n\t\t\"AbilityCooldown\": 2\n\t}\n}\n");
			AbilitySentenceScreen advanced = AbilitySentenceScreen.Open(app, raiders.Root, "studio_tutorial_chain", blade, id => app.Show(new ModPage(StudioMods.Read(raiders.Root))));
			yield return Until(() => advanced.Editor != null && advanced.Live != null, r => ok = r);
			yield return Played(advanced);
			Step(ok && advanced.Editor.Advanced, "an ability the sentence can't say shows as its file", failures);
			yield return Shot(folder, "t20-advanced", failures);
			File.Delete(Path.Combine(raiders.Root, AbilityFiles.Folder, "studio_tutorial_chain.json"));
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
		}

		/// <summary>The testing tutorials' steps (21 to 23) with a stand-in game (RunSetupCaptureGame) in place of the game: the bar before it is connected, then connected on the mod page, the workbench with its live note and Send to game, and Play test opened by Fight with it (Proto Blade first in its party); the program's own link put back after.</summary>
		private static IEnumerator WithAGame(StudioApp app, string folder, StudioMod raiders, string blade, Action<int> failures)
		{
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Shot(folder, "t21-not-running", failures);
			GameLink own = app.Link;
			RunSetupCaptureGame game = new RunSetupCaptureGame();
			GameLink link = new GameLink(game.Port, 150);
			app.UseLink(link);
			link.Start();
			float deadline = Time.realtimeSinceStartup + 20f;
			while (!link.Connected && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			if (Step(link.Connected, "the stand-in game connected", failures))
			{
				RunChoices choices = null;
				try
				{
					choices = RunChoices.For(StudioSettings.ModsFolder);
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
				game.Own(choices ?? new RunChoices());
				yield return Settle(0.5f);
				app.Show(new ModPage(StudioMods.Read(raiders.Root)));
				yield return Settle(0.3f);
				yield return Shot(folder, "t21-connected", failures);
				WorkbenchSession session = WorkbenchSession.Of(raiders.Root, blade, ContentCharacterSource.Game);
				if (Step(session != null, "Proto Blade opened again", failures))
				{
					WorkbenchPage page = new WorkbenchPage(session);
					app.Show(page);
					yield return Settle(1.2f);
					page.StepStat(CharacterStats.Health, 1);
					yield return Settle(1.5f);
					yield return Shot(folder, "t22-live", failures);
					page.Send();
					yield return Settle(1.5f);
					yield return Shot(folder, "t22-send", failures);
					page.StepStat(CharacterStats.Health, -1);
					session.Save();
					yield return Settle(0.5f);
				}
				app.Show(new ModPage(StudioMods.Read(raiders.Root)));
				PlayTestDialog.Open(app, new[] { blade });
				yield return Shot(folder, "t23-fight-dialog", failures);
				app.CloseDialog();
			}
			link.Stop();
			game.Dispose();
			app.UseLink(own);
			yield return Settle(0.3f);
		}

		/// <summary>The play test dialog's steps (tutorial 23, no game connected): Proto Blade with Gerald at level 3, the encounters' picker, a level's skills, a setup saved with the seed the game said it used.</summary>
		private static IEnumerator PlayTest(StudioApp app, string folder, string blade, Action<int> failures)
		{
			PlayTestDialog.Open(app);
			PlayTestDialog dialog = PlayTestDialog.Last;
			if (!Step(dialog != null, "the play test dialog opened", failures))
			{
				yield break;
			}
			PlayTestSetup setup = dialog.Setup;
			setup.Party.Clear();
			setup.Party.Add(new PlayTestMember { Unit = blade, Level = 1 });
			PlayTestMember gerald = new PlayTestMember { Unit = PlayTestChoices.DefaultHero, Level = 3 };
			gerald.Pick(2, dialog.Choices.Unit(gerald.Unit)?.ChoicesAt(2).Skip(1).FirstOrDefault()?.Id);
			setup.Party.Add(gerald);
			setup.Encounter = dialog.Choices.Encounter("combat_swampInvaders")?.id ?? setup.Encounter;
			PlayTestDialog.Show(app, dialog);
			yield return Shot(folder, "t23-play-test", failures);
			dialog.ShowPicker("encounter", -1, 0, "swamp");
			yield return Shot(folder, "t23-encounters", failures);
			dialog.ShowPicker("skill", 1, 2, "");
			yield return Shot(folder, "t23-skills", failures);
			PlayTestDialog.Show(app, dialog);
			dialog.Type(name: "Proto Blade in the swamp", seed: "");
			dialog.Save();
			Ironhide.IronJSON.JSONObject json = new Ironhide.IronJSON.JSONObject();
			json["type"] = GameLinkPlayTest.Type;
			json["id"] = 1;
			json["ok"] = true;
			json["encounter"] = setup.Encounter ?? "";
			json["seed"] = 1234567;
			dialog.Answered(new PlayTestAnswer(new GameReply(json, true)));
			yield return Shot(folder, "t23-saved", failures);
			app.CloseDialog();
		}

		/// <summary>Presses Close on the workbench's picked ability (its bar under the stage), as a player would, so its reach and the hero beside the character go.</summary>
		private static IEnumerator ClosePicked(StudioApp app, WorkbenchPage page)
		{
			if (page.Session.Picked == null)
			{
				yield break;
			}
			InPanel(app, "Picked ability", StudioText.Get("common.close"))?.onClick.Invoke();
			yield return Settle(0.3f);
		}

		/// <summary>Tutorials 5 and 8's animation roles: Proto Blade from the example file whose tags have its artist's own names (proto-blade-odd-names.aseprite), the Plays as choices of blade_breathe_loop, Your animations once its tags are set to play as Idle, Walk, Attack and Special attack, Hurt, Death and Cast (the stage playing its new Idle), and the From choices of Attack.</summary>
		private static IEnumerator PlaysAs(StudioApp app, string folder, WorkbenchPage page, string source, Action<int> failures)
		{
			WorkbenchSession session = page.Session;
			yield return UseArt(page, Path.Combine(source, "proto-blade-odd-names.aseprite"), "Proto Blade's tags with names of its artist's own", failures);
			page.FitIfFarOff(true);
			yield return Settle(0.8f);
			page.ShowRoles();
			yield return Settle(0.2f);
			Step(page.OpenPlaysAs("blade_breathe_loop"), "blade_breathe_loop's Plays as", failures);
			yield return Settle(0.4f);
			yield return Shot(folder, "t05-plays-as-choices", failures);
			page.CloseRoleChoices();
			foreach ((string artist, ArtRole role) in new[] { ("blade_breathe_loop", ArtRole.As("Stand")), ("blade_dash", ArtRole.As("Walk")), ("blade_big_swing", ArtRole.As("Attack", "SpecialAttack")), ("ouch", ArtRole.As("TakeDamage")), ("blade_faint", ArtRole.As("Death")), ("zap_v2", ArtRole.As("SpellCastA")) })
			{
				session.SetPlaysAs(artist, role);
			}
			yield return Until(() => session.ArtReport != null && session.ArtReport.Animation("Stand")?.ArtistName == "blade_breathe_loop", 30f);
			yield return Settle(1.5f);
			Step(session.ArtReport != null && session.ArtReport.Animation("SpecialAttack")?.ArtistName == "blade_big_swing", "Proto Blade's tags set to play as the game's", failures);
			page.PlayAnimation(StageActor.Idle, WorkbenchAnimations.Label(StageActor.Idle));
			yield return Settle(0.3f);
			page.ShowRoles();
			yield return Settle(0.2f);
			yield return Shot(folder, "t05-plays-as", failures);
			ScrollTo(app, "Body", WorkbenchAnimations.Label("Attack"));
			yield return Settle(0.2f);
			Step(page.OpenFrom("Attack"), "Attack's From", failures);
			yield return Settle(0.4f);
			yield return Shot(folder, "t08-from-choices", failures);
			page.CloseRoleChoices();
			yield return Settle(0.2f);
		}

		/// <summary>Tutorial 5's and 7's other heroes: a new hero of the mod drawn with art (sized to a game hero as it is first read), pictured on its workbench, given Gerald's level picks (as tutorial 10 gives Proto Blade them) and saved; made gets its id (null when it couldn't be saved).</summary>
		private static IEnumerator OtherHero(StudioApp app, string folder, StudioMod raiders, string name, string art, string picture, Action<int> failures, Action<string> made)
		{
			WorkbenchSession hero = WorkbenchSession.New(raiders.Root, name, CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(hero);
			app.Show(page);
			yield return Settle(1.2f);
			page.WaysIn?.SetGuiding(false);
			yield return UseArt(page, art, name + "'s art", failures);
			page.FitIfFarOff(true);
			yield return Settle(1.0f);
			yield return Shot(folder, picture, failures);
			GiveGeraldsPicks(hero);
			string why = hero.Save();
			made(Step(why == null, name + " saved" + (why != null ? ": " + why : ""), failures) ? hero.Draft.Id : null);
		}

		/// <summary>Draws a workbench's character with art and waits until it is read and drawn.</summary>
		private static IEnumerator UseArt(WorkbenchPage page, string art, string what, Action<int> failures)
		{
			string why = page.Session.UseArt(art);
			if (!Step(why == null, what + " used" + (why != null ? ": " + why : ""), failures))
			{
				yield break;
			}
			yield return Until(() => page.Session.ArtReport != null && page.Session.ArtSource == art, 30f);
			yield return Settle(1.5f);
			Step(page.View != null && page.View.Character != null && page.View.Character.Body == UnitBodies.ModFlipbook, what + " drawn on the stage", failures);
		}

		/// <summary>Waits until a session's art was read once, looking for it each frame.</summary>
		private static IEnumerator Read(WorkbenchSession session)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			while (session.ArtReport == null && Time.realtimeSinceStartup < deadline)
			{
				session.Poll();
				yield return null;
			}
		}

		/// <summary>Fills a hero's level picks with Gerald's, as the game offers them.</summary>
		private static void GiveGeraldsPicks(WorkbenchSession session)
		{
			CharacterChain chain = new CharacterChain(null, session.Source);
			Ironhide.IronJSON.JSONNode progression = chain.Field(WorkbenchSession.Gerald, "skillProgression");
			if (CharacterJson.Missing(progression) || !progression.IsObject)
			{
				return;
			}
			for (int level = 0; level < session.Draft.Picks.Count; level++)
			{
				List<string> picks = CharacterChain.Names(progression[(level + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)]) ?? new List<string>();
				for (int i = 0; i < picks.Count; i++)
				{
					session.SetPick(level, i, picks[i]);
				}
			}
		}

		/// <summary>Opens the choices of the last slot of a field in the sentence and pictures them.</summary>
		private static IEnumerator Popover(StudioApp app, AbilitySentenceScreen screen, SlotField field, string folder, string name, Action<int> failures)
		{
			screen.OpenPopover?.Close();
			yield return Played(screen);
			LinePart part = screen.Editor.Sentence().LastOrDefault(p => p.Slot != null && p.Slot.Field == field);
			RectTransform chip = part == null ? null : Chip(app, part.Text);
			if (!Step(part != null && chip != null, "the " + field + " chip", failures))
			{
				yield break;
			}
			screen.OpenSlot(part, chip);
			yield return null;
			yield return Shot(folder, name, failures);
		}

		/// <summary>Opens the choices of one of the screen's own slots (cooldown, cost, animation) and pictures them.</summary>
		private static IEnumerator ExtraPopover(StudioApp app, AbilitySentenceScreen screen, ExtraField field, string folder, string name, Action<int> failures)
		{
			screen.OpenPopover?.Close();
			yield return Played(screen);
			LinePart part = screen.Editor.Timing().Concat(screen.Editor.Look()).FirstOrDefault(p => p.Extra != null && p.Extra.Field == field);
			RectTransform chip = part == null ? null : Chip(app, part.Text);
			if (!Step(part != null && chip != null, "the " + field + " chip", failures))
			{
				yield break;
			}
			screen.OpenSlot(part, chip);
			yield return null;
			yield return Shot(folder, name, failures);
		}

		/// <summary>Picks a choice of the last slot of a field in the sentence.</summary>
		private static void PickIn(AbilitySentenceScreen screen, SlotField field, Func<SlotChoice, bool> wanted)
		{
			LinePart part = screen.Editor.Sentence().LastOrDefault(p => p.Slot != null && p.Slot.Field == field);
			SlotChoice choice = part?.Slot.Choices.FirstOrDefault(wanted);
			if (choice != null)
			{
				screen.Pick(part, choice);
			}
		}

		/// <summary>Picks a value of one of the screen's own slots.</summary>
		private static void PickExtra(AbilitySentenceScreen screen, ExtraField field, object value)
		{
			LinePart part = screen.Editor.Timing().Concat(screen.Editor.Look()).FirstOrDefault(p => p.Extra != null && p.Extra.Field == field);
			SlotChoice choice = part?.Extra.Choices.FirstOrDefault(c => Equals(c.Value, value));
			if (choice != null)
			{
				screen.Pick(part, choice);
			}
		}

		/// <summary>Types into the last text field on the screen (a picker's search).</summary>
		private static void Search(StudioApp app, string text)
		{
			TMP_InputField search = app.GetComponentsInChildren<TMP_InputField>().LastOrDefault();
			if (search != null)
			{
				search.text = text;
			}
		}

		/// <summary>Presses the New character dialog's Enemy.</summary>
		private static void ToggleEnemy(StudioApp app)
		{
			Button(app, StudioText.Get("characters.kind.enemy"))?.onClick.Invoke();
		}

		/// <summary>The button showing a text inside the panel of a name (a workbench panel: Body, Stats, Abilities), or null.</summary>
		private static ThemedButton InPanel(StudioApp app, string panel, string text)
		{
			return app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.label != null && b.label.text == text && Under(b.transform, panel));
		}

		/// <summary>Whether a transform is inside an object of a name.</summary>
		private static bool Under(Transform transform, string name)
		{
			for (Transform at = transform; at != null; at = at.parent)
			{
				if (at.name == name)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Scrolls the first list inside the panel of a name so the row showing a text is in the middle of its view.</summary>
		private static void ScrollTo(StudioApp app, string panel, string text)
		{
			UnityEngine.UI.ScrollRect list = app.GetComponentsInChildren<UnityEngine.UI.ScrollRect>().FirstOrDefault(r => Under(r.transform, panel));
			TextMeshProUGUI row = list == null ? null : list.content.GetComponentsInChildren<TextMeshProUGUI>().FirstOrDefault(t => t.text == text);
			if (row == null)
			{
				return;
			}
			Canvas.ForceUpdateCanvases();
			RectTransform view = list.viewport != null ? list.viewport : (RectTransform)list.transform;
			float fromTop = list.content.rect.yMax - list.content.InverseTransformPoint(row.transform.position).y;
			float room = Mathf.Max(1f, list.content.rect.height - view.rect.height);
			list.verticalNormalizedPosition = Mathf.Clamp01(1f - (fromTop - view.rect.height / 2f) / room);
		}

		/// <summary>The button on the screen showing a text, or null.</summary>
		private static ThemedButton Button(StudioApp app, string text)
		{
			return app.GetComponentsInChildren<ThemedButton>().LastOrDefault(b => b.label != null && b.label.text == text);
		}

		/// <summary>The chip showing a text, on the screen now.</summary>
		private static RectTransform Chip(StudioApp app, string text)
		{
			return app.GetComponentsInChildren<ThemedButton>().Where(b => b.label != null && b.label.text == text).Select(b => (RectTransform)b.transform).FirstOrDefault();
		}

		/// <summary>Copies a folder's files and folders into another.</summary>
		private static void CopyFolder(string from, string to)
		{
			Directory.CreateDirectory(to);
			foreach (string file in Directory.GetFiles(from))
			{
				File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
			}
			foreach (string inner in Directory.GetDirectories(from))
			{
				CopyFolder(inner, Path.Combine(to, Path.GetFileName(inner)));
			}
		}

		/// <summary>Waits until a cast being played is over and the stage has settled.</summary>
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

		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			yield return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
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

		private static IEnumerator Until(Func<bool> condition, Action<bool> result)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			while (!condition() && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			result(condition());
		}
	}
}
