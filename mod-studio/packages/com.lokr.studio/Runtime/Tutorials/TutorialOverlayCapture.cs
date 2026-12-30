using System;
using System.Collections;
using System.Linq;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The guided tutorials in the program's pictures of itself (StudioCapture; only these with -capture-tutorial-overlay; the written tutorials' pictures are TutorialCapture's): the Tutorials menu, Your first mod's welcome, its step framing New mod, Show me opening the dialog and the step ticking itself off, the card hidden to its button, the line when a step's part isn't on screen, Your first character at its stats on the workbench and a stat changed ticking it off, Your first ability at its kinds and at its reach chip, Try it in the game framing Play test in the Game panel, the card kept clear of what steps ask for (a dialog, a chip's list, the stage, the Sounds panel, the quick fight; checked in a window 1200 wide or more), a finished card, and the menu with that progress. Each a picture (the card is placed again for the picture's size, but laid out for the batch player's own window); a step that fails is logged STUDIO_CAPTURE_FAILED.</summary>
	public static class TutorialOverlayCapture
	{
		/// <summary>The command-line option that pictures only the tutorials.</summary>
		public const string Option = "-capture-tutorial-overlay";

		/// <summary>Shows and pictures the tutorials over the capture's mods folder (its first mod, made when there is none); failures counts the pictures and steps that failed. Leaves no tutorial running.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			StudioMod mod = StudioMods.In(modsFolder).FirstOrDefault() ?? StudioMods.Create(modsFolder, "bog-raiders", "Bog Raiders");
			TutorialOverlay overlay = app.GetComponentInChildren<TutorialOverlay>();
			Step(overlay != null, "the tutorial overlay is on the program", failures);
			app.Show(new ModsPage(modsFolder));
			app.ShowDialog(new TutorialsDialog());
			yield return Shot(folder, "t01-menu", failures);
			app.CloseDialog();
			Tutorials.Start("first_mod", true);
			yield return Shot(folder, "t02-first-mod-welcome", failures);
			Tutorials.Next();
			Tutorials.Next();
			yield return Frames(3);
			Step(Tutorials.Step?.Id == "new_mod" && overlay != null && overlay.Framing, "Your first mod frames New mod", failures);
			yield return Shot(folder, "t03-step-new-mod", failures);
			UiAnchors.ShowMe("mods.new_mod");
			yield return Frames(3);
			Step(app.Dialog is NewModDialog && Tutorials.Step?.Id == "name" && Tutorials.JustDone?.Id == "new_mod", "Show me opened New mod and the step ticked itself off", failures);
			yield return Shot(folder, "t04-step-name-in-dialog", failures);
			Tutorials.Hide(true);
			yield return Shot(folder, "t05-hidden", failures);
			Tutorials.Hide(false);
			app.CloseDialog();
			yield return Frames(3);
			Step(overlay != null && overlay.Away != null, "a step whose part isn't on screen says so", failures);
			yield return Shot(folder, "t06-not-on-screen", failures);
			WorkbenchSession knight = WorkbenchSession.New(mod.Root, "Bog Knight", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(knight);
			app.Show(page);
			yield return Settle(1.2f);
			Tutorials.Start("first_character", true);
			To("stats");
			yield return Frames(3);
			Step(Tutorials.Step?.Id == "stats" && overlay != null && overlay.Framing, "Your first character frames the stats", failures);
			yield return Shot(folder, "t07-workbench-stats", failures);
			page.StepStat(CharacterStats.Health, 1);
			yield return Settle(0.3f);
			Step(Tutorials.Step?.Id == "abilities" && Tutorials.JustDone?.Id == "stats", "a stat changed ticked the step off", failures);
			yield return Shot(folder, "t08-workbench-ticked", failures);
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, null, AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			Tutorials.Start("first_ability", true);
			To("kind");
			yield return Until(() => screen.Editor != null && app.Dialog is AbilityKindDialog, 60f);
			yield return Frames(3);
			Step(app.Dialog is AbilityKindDialog && overlay != null && overlay.Framing, "Your first ability frames the kinds", failures);
			yield return Shot(folder, "t09-ability-kinds", failures);
			UiAnchors.ShowMe("ability.kinds");
			yield return Settle(0.8f);
			Step(Tutorials.Step?.Id == "sentence", "picking a kind ticked the step off", failures);
			To("reach");
			yield return Frames(3);
			Step(overlay != null && overlay.Framing, "Your first ability frames the reach chip", failures);
			yield return Shot(folder, "t10-ability-reach", failures);
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
			Tutorials.Start("try_in_game", true);
			To("play_test");
			app.LinkBar.GameButton.onClick.Invoke();
			yield return Frames(4);
			Step(GamePanel.IsOpenIn(app) && overlay != null && overlay.Framing, "Try it in the game frames Play test in the Game panel", failures);
			yield return Shot(folder, "t11-game-panel", failures);
			GamePanel.Of(app).Close();
			yield return KeptClear(app, folder, mod, modsFolder, knight, overlay, failures);
			Tutorials.Start("first_mod");
			while (Tutorials.Running != null && !Tutorials.Finished)
			{
				Tutorials.Next();
			}
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
			yield return Frames(3);
			yield return Shot(folder, "t12-finished", failures);
			Tutorials.Close();
			app.ShowDialog(new TutorialsDialog());
			yield return Shot(folder, "t13-menu-progress", failures);
			app.CloseDialog();
			knight.Forget();
			app.Show(new ModsPage(modsFolder));
			yield return Frames(2);
		}

		/// <summary>The card kept clear of what a step asks for, each checked and pictured: New mod's Make in its dialog, the amount's list open on the ability screen, Play it with the stage it plays on, the small button while hidden beside Rename, New projectile from art's name, the Sounds panel, the quick fight's cards with its stage, and How it fights (a dialog nearly the window's size, pictured only).</summary>
		private static IEnumerator KeptClear(StudioApp app, string folder, StudioMod mod, string modsFolder, WorkbenchSession knight, TutorialOverlay overlay, Action<int> failures)
		{
			app.Show(new ModsPage(modsFolder));
			app.ShowDialog(new NewModDialog(modsFolder));
			Tutorials.Start("first_mod", true);
			To("make");
			yield return Frames(4);
			Kept(Clear(overlay?.Card, Dialog(app)), "the card keeps clear of New mod's dialog and its Make", failures);
			yield return Shot(folder, "t14-new-mod-make", failures);
			app.CloseDialog();
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
			app.ShowDialog(new NewCharacterDialog(StudioMods.Read(mod.Root)));
			Tutorials.Start("first_character", true);
			To("name");
			yield return Frames(4);
			Kept(Clear(overlay?.Card, Dialog(app)), "the card keeps clear of New character's dialog, its Hero and Enemy and Make it", failures);
			yield return Shot(folder, "t14b-new-character-name", failures);
			app.CloseDialog();
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, null, AbilityCaster.Gerald, id => { });
			yield return Until(() => screen.Editor != null && app.Dialog is AbilityKindDialog, 60f);
			app.CloseDialog();
			app.Show(screen);
			yield return Settle(1.0f);
			Tutorials.Start("first_ability", true);
			To("amount");
			LinePart amount = screen.Editor.Sentence().FirstOrDefault(p => p.Slot != null && p.Slot.Field == Abilities.SlotField.Amount);
			RectTransform chip = UiAnchors.Find("ability.chip.amount");
			if (amount != null && chip != null)
			{
				screen.OpenSlot(amount, chip);
			}
			yield return Frames(4);
			Kept(UiAnchors.Find("popover") != null && Clear(overlay?.Card, UiAnchors.Find("popover")), "the card keeps clear of the amount's list", failures);
			yield return Shot(folder, "t15-ability-amount-list", failures);
			screen.OpenPopover?.Close();
			To("play");
			yield return Frames(4);
			Kept(Clear(overlay?.Card, UiAnchors.Find("ability.stage")) && Clear(overlay?.Card, UiAnchors.Find("ability.play")), "the card keeps clear of Play it and the stage it plays on", failures);
			yield return Shot(folder, "t16-ability-play", failures);
			To("name");
			Tutorials.Hide(true);
			yield return Frames(4);
			Kept(Clear(overlay?.Pill, UiAnchors.Find("ability.card")), "the small button keeps clear of the skill card and its Rename", failures);
			yield return Shot(folder, "t17-ability-name-hidden", failures);
			Tutorials.Hide(false);
			EffectsScreen effects = EffectsScreen.Open(app, mod.Root, null);
			yield return Until(() => effects.Content != null, 30f);
			app.ShowDialog(new NewLookDialog(mod.Root, Effects.LookKind.Projectile, effects.Content, made => { }));
			Tutorials.Start("effects_arcane_bolt", true);
			To("name");
			yield return Frames(4);
			Kept(Clear(overlay?.Card, Dialog(app)), "the card keeps clear of New projectile from art", failures);
			yield return Shot(folder, "t18-effects-name", failures);
			app.CloseDialog();
			WorkbenchPage page = new WorkbenchPage(knight);
			app.Show(page);
			yield return Settle(1.0f);
			page.OpenSounds();
			Tutorials.Start("sounds_words", true);
			To("moment");
			yield return Frames(4);
			Kept(Clear(overlay?.Card, UiAnchors.Find("panel.docked")), "the card keeps clear of the Sounds panel", failures);
			yield return Shot(folder, "t19-sounds-panel", failures);
			QuickFightPage fight = QuickFightPage.Open(app, knight);
			yield return Until(() => fight.Waiting || fight.Session.Fight == null || fight.Session.Fight.Over, 60f);
			Tutorials.Start("quick_fight", true);
			To("cards");
			yield return Frames(4);
			Kept(Clear(overlay?.Card, UiAnchors.Find("quick_fight.stage")) && Clear(overlay?.Card, UiAnchors.Find("quick_fight.cards")), "the card keeps clear of the quick fight's cards and stage", failures);
			yield return Shot(folder, "t20-quick-fight-cards", failures);
			fight.Session.Dispose();
			WorkbenchSession troll = WorkbenchSession.New(mod.Root, "Bog Troll", CharacterKind.Enemy, ContentCharacterSource.Game);
			app.Show(new WorkbenchPage(troll));
			yield return Settle(1.0f);
			app.ShowDialog(new CharacterAiDialog(troll));
			Tutorials.Start("enemy_ai", true);
			To("moves");
			yield return Settle(1.0f);
			yield return Shot(folder, "t21-ai-moves", failures);
			app.CloseDialog();
			troll.Forget();
			Tutorials.Close();
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
			yield return Frames(2);
		}

		/// <summary>The least window width the card's clearances are checked in (a batch capture lays the window out at 640 by 480, where a card can't keep clear of a dialog; its pictures are placed again at their own size).</summary>
		public const int CheckedWidth = 1200;

		/// <summary>A clearance checked as a step in a window CheckedWidth wide or more, else only logged.</summary>
		private static void Kept(bool done, string what, Action<int> failures)
		{
			if (Screen.width < CheckedWidth)
			{
				Debug.Log("STUDIO_CAPTURE_STEP " + what + ": checked in a window " + CheckedWidth + " wide or more, this one is " + Screen.width + " (" + (done ? "clear" : "not clear") + " here)");
				return;
			}
			Step(done, what, failures);
		}

		/// <summary>The open dialog's panel, or null.</summary>
		private static RectTransform Dialog(StudioApp app)
		{
			Transform panel = app.transform.Find("Window/Dialogs/Dialog");
			return panel != null && panel.gameObject.activeInHierarchy ? panel as RectTransform : null;
		}

		/// <summary>Whether a piece (the card or the small button) is on screen and doesn't overlap another part (none: nothing to keep clear of).</summary>
		private static bool Clear(RectTransform piece, RectTransform other)
		{
			if (piece == null)
			{
				return false;
			}
			if (other == null)
			{
				return true;
			}
			Rect a = WorldRect(piece);
			Rect b = WorldRect(other);
			return !a.Overlaps(b);
		}

		private static Rect WorldRect(RectTransform rect)
		{
			Vector3[] corners = new Vector3[4];
			rect.GetWorldCorners(corners);
			return Rect.MinMaxRect(corners.Min(c => c.x), corners.Min(c => c.y), corners.Max(c => c.x), corners.Max(c => c.y));
		}

		/// <summary>Moves the running tutorial on to a step by its id (each passed as done).</summary>
		private static void To(string stepId)
		{
			while (Tutorials.Step != null && Tutorials.Step.Id != stepId)
			{
				Tutorials.Next();
			}
		}

		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
		}

		private static void Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what + (done ? "" : " (tutorial " + Tutorials.Running?.Id + " at " + Tutorials.Step?.Id + "; recent events: " + string.Join(", ", StudioEvents.Recent.Skip(Math.Max(0, StudioEvents.Recent.Count - 6)).Select(e => e.ToString())) + ")"));
			failures(done ? 0 : 1);
		}

		private static IEnumerator Frames(int count)
		{
			for (int i = 0; i < count; i++)
			{
				yield return null;
			}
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
