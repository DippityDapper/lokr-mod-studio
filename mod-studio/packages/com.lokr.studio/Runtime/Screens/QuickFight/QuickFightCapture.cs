using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The quick fight's pictures in a capture run (StudioCapture with -capture-quickfight), with the base game's units on a fixed seed: Gerald's first turn with his basic attack's reach tinted toward an orc out of reach, a walk to a hex out of reach refused (the hex in the error colour, the refusal on a chip), an orc's attack playing, Gerald's cards back on his next turn, Gerald's swing at an orc next to him with its numbers, Change the fight and its Who you play picker, the end with the banner and the summary (the AI playing Gerald's side to the end), a workbench hero in its quick fight, and that hero's fight started again after a change on the workbench. Each a picture, a step that doesn't happen in time a failure (STUDIO_CAPTURE_FAILED).</summary>
	public static class QuickFightCapture
	{
		/// <summary>The command-line option that runs only these steps.</summary>
		public const string Option = "-capture-quickfight";

		/// <summary>The seed the pictures' fights are played with.</summary>
		public const int Seed = 4242;

		/// <summary>The longest a step waits, in seconds.</summary>
		public const float StepSeconds = 90f;

		/// <summary>Shows and pictures the steps in the capture's mods folder (a mod made there for the workbench hero); failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string mods, Action<int> failures)
		{
			StudioMod mod = StudioMods.In(mods).FirstOrDefault() ?? StudioMods.Create(mods, "bog-raiders", "Bog Raiders");
			QuickFightSession session = QuickFightSession.For(mods, QuickFightSession.Gerald, null);
			session.Seed = Seed;
			QuickFightPage page = new QuickFightPage(session, () => app.Show(new ModsPage(mods)));
			app.Show(page);
			page.SetSpeed(2f);
			yield return Until(() => page.Waiting || session.Fight == null || session.Fight.Over, StepSeconds);
			if (!Step(page.Waiting, "Gerald's first turn waits for an order", failures))
			{
				yield break;
			}
			QuickFight fight = session.Fight;
			yield return new WaitForSeconds(0.25f);
			int orc = Nearest(fight, false);
			page.Tint(orc);
			yield return Shot(folder, "q1-your-turn", failures);
			BoardHex me = fight.Units[fight.Turn.unit].hex;
			BoardHex far = fight.Units[orc].hex;
			BoardHex beyond = new BoardHex(far.column - 2, far.row);
			if (!fight.Turn.walk.Contains(beyond) && fight.Units.All(u => u.hex != beyond))
			{
				far = beyond;
			}
			page.PickWalk();
			Step(page.Order(-1, far) == FightRefusals.CantWalk, "a walk to a hex out of reach is refused", failures);
			page.Tint(-1, far);
			yield return Shot(folder, "q1b-out-of-reach", failures);
			page.PickWalk();
			BoardHex toward = fight.Turn.walk.OrderBy(h => Distance(h, fight.Units[orc].hex)).ThenBy(h => Distance(h, me)).First();
			Step(page.Order(-1, toward) == null, "Gerald walks toward the orcs", failures);
			FightBeat attack = null;
			for (int i = 0; i < 6 && attack == null && !fight.Over; i++)
			{
				yield return Until(() => OrcAttacking(page) || page.Waiting || fight.Over, StepSeconds);
				if (OrcAttacking(page))
				{
					attack = page.Player.Playing;
				}
				else if (page.Waiting && !Closer(page, fight))
				{
					page.EndTurn();
				}
			}
			if (Step(attack != null, "an orc attacks", failures))
			{
				float hit = attack.events.Where(e => e.kind == FightEventKinds.Damage || e.kind == FightEventKinds.Missed || e.kind == FightEventKinds.Dodged).Select(e => e.frame / StageCast.FramesPerSecond).DefaultIfEmpty(0.6f).First();
				yield return Until(() => page.Player.Playing != attack || PlayedFor(page) >= hit + 0.15f, 10f);
				yield return Shot(folder, "q2-orc-attacks", failures);
			}
			yield return Until(() => (page.Waiting && Cards(app)) || fight.Over, StepSeconds);
			if (Step(page.Waiting && Cards(app), "Gerald's cards are back on his next turn (round " + fight.Round + ")", failures))
			{
				yield return Shot(folder, "q2b-cards-back", failures);
			}
			for (int turn = 0; turn < 6 && !fight.Over; turn++)
			{
				yield return Until(() => page.Waiting || fight.Over, StepSeconds);
				if (!page.Waiting)
				{
					break;
				}
				int target = fight.Reach(page.Selected ?? fight.Turn.abilities.First(a => a.basic).id)?.targets.FirstOrDefault(t => !fight.Units[t].ally) ?? -1;
				if (target > 0 && page.Order(target, null) == null)
				{
					yield return Until(() => page.Player.Playing != null && page.Player.Playing.actor == 0 && page.Player.Playing.Of(FightEventKinds.Used).Any(), 20f);
					FightBeat swing = page.Player.Playing;
					float hit = swing == null ? 0.6f : swing.events.Where(e => e.kind == FightEventKinds.Damage).Select(e => e.frame / StageCast.FramesPerSecond).DefaultIfEmpty(0.6f).First();
					yield return Until(() => page.Player.Playing != swing || PlayedFor(page) >= hit + 0.15f, 10f);
					yield return Shot(folder, "q3-gerald-swings", failures);
					break;
				}
				if (!Closer(page, fight))
				{
					page.EndTurn();
				}
			}
			yield return Until(() => page.Waiting || fight.Over, StepSeconds);
			page.ChangeFight();
			yield return Shot(folder, "q4-change-the-fight", failures);
			ThemedButton side = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Change side");
			if (Step(side != null, "Change the fight offers to change who you play", failures))
			{
				side.onClick.Invoke();
				yield return null;
				Step(app.Dialog is CataloguePicker, "Who you play opens", failures);
				yield return Shot(folder, "q4b-who-you-play", failures);
			}
			app.CloseDialog();
			page.SetSpeed(4f);
			page.AiPlays(true);
			yield return Until(() => fight.Over && page.Player.CaughtUp, StepSeconds * 2f);
			Step(fight.Over, "the fight ends (" + fight.State + " after " + fight.Round + " rounds)", failures);
			yield return new WaitForSeconds(0.4f);
			yield return Shot(folder, "q5-the-end", failures);
			WorkbenchSession ana = WorkbenchSession.New(mod.Root, "Ana the Adventurer", CharacterKind.Hero, ContentCharacterSource.Game);
			app.Show(new WorkbenchPage(ana));
			yield return new WaitForSeconds(0.6f);
			QuickFightPage hers = QuickFightPage.Open(app, ana);
			hers.Session.Seed = Seed;
			hers.Restart();
			hers.SetSpeed(2f);
			yield return Until(() => hers.Waiting || hers.Session.Fight == null || hers.Session.Fight.Over, StepSeconds);
			Step(hers.Waiting, "the workbench hero's turn waits for an order", failures);
			yield return new WaitForSeconds(0.25f);
			hers.Tint(Nearest(hers.Session.Fight, false));
			yield return Shot(folder, "q6-workbench-hero", failures);
			int starts = hers.Session.Starts;
			ana.Step(CharacterStats.Health, 4);
			yield return Until(() => hers.Session.Starts > starts && hers.Waiting, StepSeconds);
			Step(hers.Session.Starts > starts && hers.Session.Started == QuickFightRestarts.Edited, "a change on the workbench restarts the fight", failures);
			yield return Shot(folder, "q7-restarted-with-a-change", failures);
			hers.Session.Dispose();
			ana.Forget();
		}

		private static bool Cards(StudioApp app)
		{
			return app.GetComponentsInChildren<ThemedButton>().Any(b => b.name == "End turn");
		}

		private static bool OrcAttacking(QuickFightPage page)
		{
			FightBeat playing = page.Player?.Playing;
			return playing != null && playing.actor > 0 && playing.Of(FightEventKinds.Used).Any();
		}

		/// <summary>Walks the player's unit to the hex in reach nearest the nearest enemy; false when it can't.</summary>
		private static bool Closer(QuickFightPage page, QuickFight fight)
		{
			int foe = Nearest(fight, false);
			if (fight.Turn == null || fight.Turn.walk.Count == 0 || foe < 0)
			{
				return false;
			}
			BoardHex closer = fight.Turn.walk.OrderBy(h => Distance(h, fight.Units[foe].hex)).First();
			return page.Order(-1, closer) == null;
		}

		private static float PlayedFor(QuickFightPage page)
		{
			return page.Player == null ? 0f : page.Player.BeatTime;
		}

		private static int Nearest(QuickFight fight, bool ally)
		{
			FightUnitState me = fight.Units.FirstOrDefault(u => u.player) ?? fight.Units[0];
			return fight.Units.Where(u => u.ally == ally && !u.dead && !u.gone).OrderBy(u => Distance(u.hex, me.hex)).Select(u => u.index).DefaultIfEmpty(-1).First();
		}

		/// <summary>Hexes between two hexes of the board (odd rows shifted right).</summary>
		public static int Distance(BoardHex a, BoardHex b)
		{
			return BoardHex.Distance(a, b);
		}

		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			yield return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
		}

		private static IEnumerator Until(Func<bool> condition, float seconds)
		{
			float deadline = Time.realtimeSinceStartup + seconds;
			while (!condition() && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
		}

		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
		}
	}
}
