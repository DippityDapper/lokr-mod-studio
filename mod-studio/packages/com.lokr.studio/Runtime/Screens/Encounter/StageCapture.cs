using System;
using System.Collections;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The stage set up like a fight's start, alone in the program's capture (-capture DIR -capture-stage, with -capture-window-size for pictures at the window's own size): on the workbench a hero against several enemies with an ally and a rock, the hero picked with its reach, an orc dragged over a free hex, a move refused onto the rock (the hex red under it), Try it with what happened to every unit, Bigger stage; on the ability screen an area aimed over several units and played with what happened, an orc picked, and the caster moved with its reach from there; each a STUDIO_CAPTURE picture, a step that doesn't happen a STUDIO_CAPTURE_FAILED.</summary>
	public static class StageCapture
	{
		/// <summary>The command-line option that captures only the stage's setup.</summary>
		public const string Option = "-capture-stage";

		/// <summary>Shows and pictures the stage's setup on the workbench and the ability screen, in a mod of a mods folder.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string mods, Action<int> failures)
		{
			StudioSettings.GuideOffered = true;
			StudioMod mod = StudioMods.Create(mods, "stage-capture", "Stage capture");
			WorkbenchSession ana = WorkbenchSession.New(mod.Root, "Ana the Adventurer", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(ana);
			app.Show(page);
			bool ok = false;
			yield return AbilitySentenceCapture.Until(() => page.View != null && page.View.Character != null && page.Encounter != null && page.Encounter.Stage != null, r => ok = r);
			Step(ok, "the workbench's stage is up", failures);
			if (!ok)
			{
				yield break;
			}
			EncounterStageView stage = page.Encounter;
			string orc = WorkbenchSession.Orc;
			string other = ContentCharacterSource.Game.Enemies.FirstOrDefault(e => e != orc && ana.Content.Catalogue.Unit(e)?.model != null && ana.Content.Catalogue.Unit(e).mod == null) ?? orc;
			string hero = ana.Content.Catalogue.Heroes.Where(h => h.id != WorkbenchSession.Gerald && h.mod == null && !string.IsNullOrEmpty(h.model)).Select(h => h.id).FirstOrDefault() ?? WorkbenchSession.Gerald;
			stage.Add(orc, false);
			stage.Add(other, false);
			stage.Add(hero, true);
			stage.AddRock();
			StageSetup setup = ana.Setup;
			SetupUnit first = setup.Enemies.First();
			SetupUnit second = setup.Enemies.ElementAt(1);
			stage.DragTo(second, setup.NearestFree(new BoardHex(setup.Caster.hex.column + 3, setup.Caster.hex.row + 1)) ?? new BoardHex(8, 5));
			stage.Editing.LetGo();
			yield return Settle(1.2f);
			Step(setup.Units.Count == 5 && setup.Rocks.Count == 1 && setup.Units.All(u => page.View.Actors.Of(u) != null), "a hero, three enemies, an ally and a rock on the stage (" + setup.Units.Count + " units, " + setup.Rocks.Count + " rock)", failures);
			yield return Shot(folder, "st01-workbench-encounter", failures);
			stage.ClickHex(setup.Caster.hex);
			yield return Settle(0.5f);
			Step(stage.Editing.Picked == setup.Caster && page.ShownAim != null && page.ShownAim.range.Count > 0, "the hero picked, its basic attack's reach shown", failures);
			yield return Shot(folder, "st02-workbench-picked-reach", failures);
			stage.Editing.LetGo();
			BoardHex free = setup.NearestFree(new BoardHex(setup.Caster.hex.column + 4, setup.Caster.hex.row - 1)) ?? new BoardHex(9, 3);
			stage.ShowDrag(first, free);
			yield return Settle(0.3f);
			yield return Shot(folder, "st03-workbench-dragging", failures);
			stage.EndShowDrag();
			BoardHex rock = setup.Rocks.First();
			string refused = stage.DragTo(first, rock);
			stage.ShowDrag(first, rock);
			yield return Settle(0.3f);
			Step(refused == SetupProblems.Blocked && page.View.Stage.TintOf(rock) == StageTints.NoMove, "a move onto the rock refused (" + refused + "), the rock's hex red under the unit dragged", failures);
			yield return Shot(folder, "st04-workbench-refused", failures);
			stage.EndShowDrag();
			page.TryIt(null);
			yield return Settle(0.3f);
			yield return Until(() => page.View == null || !page.View.Casting, 10f);
			yield return Settle(0.4f);
			Step(ana.Happened != null && ana.Happened.Contains(StudioText.Get("ability_screen.readout.untouched")), "what happened names every unit: " + ana.Happened, failures);
			yield return Shot(folder, "st05-workbench-what-happened", failures);
			page.ToggleWideStage();
			yield return Settle(0.8f);
			Step(WorkbenchPage.WideStage, "Bigger stage gives the stage the whole middle", failures);
			yield return Shot(folder, "st09-workbench-bigger", failures);
			page.ToggleWideStage();
			yield return Settle(0.3f);

			AbilityCaster gerald = new AbilityCaster { UnitId = AbilityCaster.Gerald, Name = "Gerald", Damage = 4 };
			AbilityEditor made = AbilityEditor.New(mod.Root, AbilityKind.Blast, "Fire Rain", gerald);
			made.Save();
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, made.Draft.Id, AbilityCaster.Gerald, id => { });
			yield return AbilitySentenceCapture.Until(() => screen.Editor != null && screen.Live != null && screen.Encounter != null && screen.Live.Stage != null, r => ok = r);
			yield return AbilitySentenceCapture.Played(screen);
			Step(ok, "the ability screen's stage is up", failures);
			if (!ok)
			{
				yield break;
			}
			EncounterStageView board = screen.Encounter;
			StageSetup fight = screen.Live.Board.Setup;
			board.Add(orc, false);
			board.Add(hero, true);
			yield return AbilitySentenceCapture.Played(screen);
			BoardHex amid = new BoardHex(AbilityBoard.EnemyHexes[1].column, AbilityBoard.CasterHex.row);
			screen.AimAt(fight.At(amid) == null ? amid : fight.Enemies.ElementAt(1).hex);
			yield return AbilitySentenceCapture.Played(screen);
			yield return Settle(0.4f);
			int hit = screen.Readout?.Count(l => l.Who != null && l.Who != StudioText.Get("ability_screen.readout.untouched")) ?? 0;
			Step(hit >= 2, "the area hits several units, each named (" + hit + ")", failures);
			yield return Shot(folder, "st06-ability-area", failures);
			board.ClickHex(fight.Enemies.Last().hex);
			yield return AbilitySentenceCapture.Played(screen);
			yield return Settle(0.4f);
			Step(board.Editing.Picked != null, "an orc picked on the ability screen; what happened: " + string.Join(" | ", (screen.Readout ?? new ReadoutLine[0]).Select(l => l.Who + ": " + l.What)), failures);
			yield return Shot(folder, "st07-ability-picked", failures);
			board.Editing.LetGo();
			BoardHex away = fight.NearestFree(new BoardHex(fight.Caster.hex.column - 2, fight.Caster.hex.row - 2)) ?? new BoardHex(1, 1);
			board.DragTo(fight.Caster, away);
			yield return AbilitySentenceCapture.Played(screen);
			yield return Settle(0.4f);
			Step(screen.Live.LastAim != null && screen.Live.LastAim.Caster != null && screen.Live.LastAim.Caster.hex == away, "the caster moved, its reach worked out from there", failures);
			yield return Shot(folder, "st08-ability-caster-moved", failures);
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
