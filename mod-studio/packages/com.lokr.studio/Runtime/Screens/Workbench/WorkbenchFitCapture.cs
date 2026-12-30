using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The workbench's layout under strain, alone in the program's capture (-capture DIR -capture-wbfit, with -capture-window-size for pictures at the window's own size, and -lang qps for the long-word language): a hero with a long name on its first open (the guide's offer over it) and after, Guide me's animations and abilities steps, ten abilities it always has and their dialog, the same character as an enemy (its abilities scrolling sideways, How it fights), Gerald's picks on an Orc Champion's body (its things to look at), six a side with one picked, the Sounds and Words panels, a long answer in the status line, timing and points on a long animation and the own-art dialog; each a STUDIO_CAPTURE picture, a step that doesn't happen a STUDIO_CAPTURE_FAILED.</summary>
	public static class WorkbenchFitCapture
	{
		/// <summary>The command-line option that captures only the workbench's layout under strain.</summary>
		public const string Option = "-capture-wbfit";

		/// <summary>A long name with spaces.</summary>
		public const string LongName = "Sir Bartholomew Maximilian Wolfeschlegelsteinhausenbergerdorff The Unbreakable Third";

		/// <summary>A long name without spaces.</summary>
		public const string NoSpaceName = "Supercalifragilisticexpialidocious_Pneumonoultramicroscopicsilicovolcanoconiosis_Floccinaucinihilipilification_Antidisestablishmentarianism";

		/// <summary>Shows and pictures the workbench's states in a mod of a mods folder.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string mods, Action<int> failures)
		{
			StudioSettings.GuideOffered = false;
			StudioMod mod = StudioMods.Create(mods, "fit-capture", "Fit capture");
			WorkbenchSession hero = WorkbenchSession.New(mod.Root, LongName, CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(hero);
			app.Show(page);
			bool ok = false;
			yield return AbilitySentenceCapture.Until(() => page.View != null && page.View.Character != null && page.Encounter != null && page.Encounter.Stage != null, r => ok = r);
			Step(ok, "the workbench's stage is up", failures);
			if (!ok)
			{
				yield break;
			}
			yield return Settle(0.6f);
			WorkbenchWaysIn ways = page.View.GetComponentInParent<WorkbenchWaysIn>();
			Step(ways != null && ways.OfferCard != null, "the guide's offer shows over the workbench", failures);
			yield return Shot(folder, "f01-first-open", failures);
			ways?.SetGuiding(false);
			yield return Settle(0.6f);
			yield return Shot(folder, "f02-workbench", failures);
			ways?.SetGuiding(true);
			ways?.GoTo(GuideStep.Animations);
			yield return Settle(0.6f);
			yield return Shot(folder, "f03-guide-animations", failures);
			ways?.GoTo(GuideStep.Abilities);
			yield return Settle(0.6f);
			yield return Shot(folder, "f04-guide-abilities", failures);
			ways?.GoTo(GuideStep.TryIt);
			yield return Settle(0.6f);
			yield return Shot(folder, "f05-guide-try-it", failures);
			ways?.SetGuiding(false);
			yield return Settle(0.3f);
			List<PickerItem> always = CataloguePicker.Abilities(hero.Content, CataloguePicker.AlwaysOnOnly);
			for (int i = 0; i < Math.Min(10, always.Count); i++)
			{
				hero.SetTrait(hero.Draft.Traits.Count, always[i].Id);
			}
			hero.Rename(NoSpaceName);
			yield return Settle(0.5f);
			Step(hero.Draft.Traits.Count >= 10, "ten abilities always had (" + hero.Draft.Traits.Count + ")", failures);
			yield return Shot(folder, "f06-no-space-name", failures);
			app.ShowDialog(new AlwaysHasDialog(hero));
			yield return Settle(0.6f);
			yield return Shot(folder, "f07-always-has", failures);
			app.CloseDialog();
			hero.SetKind(CharacterKind.Enemy);
			yield return Settle(0.8f);
			Step(page.Cards != null && page.Cards.content.rect.width > page.Cards.viewport.rect.width, "an enemy's many abilities scroll sideways", failures);
			yield return Shot(folder, "f08-enemy-abilities", failures);
			if (page.Cards != null)
			{
				page.Cards.horizontalNormalizedPosition = 1f;
				yield return Settle(0.3f);
				yield return Shot(folder, "f09-enemy-abilities-end", failures);
			}
			app.ShowDialog(new CharacterAiDialog(hero));
			yield return Settle(1.2f);
			yield return Shot(folder, "f10-how-it-fights", failures);
			app.CloseDialog();
			hero.SetKind(CharacterKind.Hero);
			for (int i = hero.Draft.Traits.Count - 1; i >= 0; i--)
			{
				hero.SetTrait(i, null);
			}
			GiveGeraldsPicks(hero);
			CatalogueUnit champion = hero.Content.Catalogue.Units.FirstOrDefault(u => hero.Content.Catalogue.Text(u.nameKey) == "Orc Champion" && !string.IsNullOrEmpty(u.model));
			if (champion != null)
			{
				hero.UseGameBody(champion.model, champion.rig);
			}
			yield return Settle(1.5f);
			yield return Shot(folder, "f11-orc-champion", failures);
			if (!page.ProblemsOpen)
			{
				page.ToggleProblems();
			}
			yield return Settle(0.5f);
			Step(page.ProblemsRows != null, "the things to look at open, their rows in a list", failures);
			yield return Shot(folder, "f12-things-to-look-at", failures);
			page.ToggleProblems();
			EncounterStageView stage = page.Encounter;
			List<PickerItem> units = CataloguePicker.Units(hero.Content, hero.Source, false);
			int n = 0;
			while (hero.Setup.WhyNotAdd(false) == null && n < units.Count)
			{
				stage.Add(units[n++].Id, false);
			}
			while (hero.Setup.WhyNotAdd(true) == null && n < units.Count)
			{
				stage.Add(units[n++].Id, true);
			}
			yield return Settle(1.2f);
			yield return Shot(folder, "f13-six-a-side", failures);
			stage.ClickHex(hero.Setup.Enemies.Last().hex);
			yield return Settle(0.6f);
			Step(stage.PickedShown, "a unit picked, its bar over the stage", failures);
			yield return Shot(folder, "f14-picked-unit", failures);
			stage.Editing.LetGo();
			stage.Reset();
			yield return Settle(0.4f);
			page.OpenSounds();
			yield return Settle(0.6f);
			yield return Shot(folder, "f15-sounds", failures);
			page.OpenWords(null);
			yield return Settle(0.6f);
			yield return Shot(folder, "f16-words", failures);
			DockedPanel open = DockedPanel.Find(page.PanelArea, CharacterWordsPanel.Kind);
			open?.Close();
			page.SayRight(NoSpaceName + " takes Bog Knight's place: Bog Knight's turn ended first, so " + NoSpaceName + " comes in as the next turn starts");
			yield return Settle(0.4f);
			yield return Shot(folder, "f17-long-answer", failures);
			page.PlayAnimation("Idle", WorkbenchAnimations.Label("Idle"));
			app.Show(new AnimationDetailsPage(hero, "Idle"));
			yield return Settle(1.5f);
			yield return Shot(folder, "f18-timing", failures);
			app.Show(new WorkbenchPage(hero));
			yield return Settle(1.2f);
			app.ShowDialog(new ArtSourceDialog(hero, null));
			yield return Settle(0.4f);
			yield return Shot(folder, "f19-own-art", failures);
			app.CloseDialog();
		}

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

		private static void Step(bool done, string what, Action<int> failures)
		{
			AbilitySentenceCapture.Step(done, what, failures);
		}

		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			yield return StudioCapture.Shot(folder, name, r => failures(r ? 0 : 1));
		}

		private static IEnumerator Settle(float seconds)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}
	}
}
