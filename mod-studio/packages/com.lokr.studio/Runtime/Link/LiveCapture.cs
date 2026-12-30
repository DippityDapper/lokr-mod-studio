using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Pictures of live changes with a running game (-capture DIR -capture-live, the game listening on -studio-port, started with -dev and -mods the folder -capture-mods names; a real game or tools/fake-game.py): a new hero on the workbench sent to the game and added to its roster, with -capture-live-fight ENCOUNTER a test fight of it, a stat changed and the hero refreshed in the fight, live changes paused, the hero saved and read again, and an ability named on the sentence screen sent; each a picture and a STUDIO_CAPTURE_STEP with what the game refreshed, a step that doesn't happen in time a STUDIO_CAPTURE_FAILED.</summary>
	public static class LiveCapture
	{
		/// <summary>The command-line option that pictures live changes with the running game (and only those).</summary>
		public const string Option = "-capture-live";

		/// <summary>The command-line option naming an encounter to start a test fight of the new hero in, so its refresh in the fight is seen.</summary>
		public const string FightOption = "-capture-live-fight";

		/// <summary>How long each step with the game may take, in seconds.</summary>
		public const float StepSeconds = 90f;

		/// <summary>Pictures the steps in a mod made in the capture's mods folder; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			string[] args = Environment.GetCommandLineArgs();
			string encounter = After(args, FightOption);
			GameLink link = app.Link;
			LiveChanges live = app.Live;
			link.Start();
			StudioMod mod = StudioMods.Read(Path.Combine(modsFolder, "live-raiders")) ?? StudioMods.Create(modsFolder, "live-raiders", "Live Raiders");
			bool ok = false;
			yield return Until(() => link.Connected, r => ok = r);
			if (!Step(ok, "the game connected (" + (link.State.Game ?? "none") + " " + (link.State.Version ?? "") + ", reading " + (link.State.ModsFolder ?? "?") + ")", failures))
			{
				yield break;
			}
			int answers = live.Answers;
			WorkbenchSession ana = WorkbenchSession.New(mod.Root, "Ana the Adventurer", CharacterKind.Hero, ContentCharacterSource.Game);
			WorkbenchPage page = new WorkbenchPage(ana);
			app.Show(page);
			yield return Until(() => live.Answers > answers, r => ok = r);
			yield return Settle(1.2f);
			Step(ok && Refreshed(live, mod.Root), "the new hero sent: " + Said(page, live, mod.Root), failures);
			yield return Shot(folder, "l01-live-added", failures);
			string unit = ana.Draft.Levels[0].UnitId;
			if (encounter != null)
			{
				GameReply fought = null;
				link.Fight(encounter, new[] { unit }, reply => fought = reply);
				yield return Until(() => fought != null && (!fought.Ok || (link.State.Fighting && link.State.Party.Contains(unit))), r => ok = r);
				if (!Step(ok && fought.Ok, "a test fight of " + encounter + " with " + unit + (fought != null && !fought.Ok ? ": " + fought.Why : ""), failures))
				{
					yield break;
				}
				yield return Settle(2f);
			}
			answers = live.Answers;
			page.StepStat(CharacterStats.Health, 3);
			page.StepStat(CharacterStats.Damage, 2);
			yield return Settle(0.05f);
			Debug.Log("STUDIO_CAPTURE_STEP right after the change: " + page.LiveInGame.Shown);
			yield return Until(() => live.Answers > answers && !Busy(live, mod.Root), r => ok = r);
			GameRefresh refresh = live.StatusOf(mod.Root).Refresh;
			bool inFight = encounter == null || (refresh != null && refresh.Fight.Contains(unit));
			Step(ok && inFight, "health " + ana.Draft.Levels[0].Health + " and damage " + ana.Draft.Levels[0].Damage + " sent: " + Said(page, live, mod.Root), failures);
			yield return Shot(folder, "l02-live-refreshed", failures);
			page.LiveInGame.Toggle();
			page.StepStat(CharacterStats.Armor, 1);
			yield return Settle(1.5f);
			Step(!page.LiveInGame.On, "paused: " + page.LiveInGame.Shown, failures);
			yield return Shot(folder, "l03-live-paused", failures);
			answers = live.Answers;
			page.LiveInGame.Toggle();
			yield return Until(() => live.Answers > answers && !Busy(live, mod.Root), r => ok = r);
			Step(ok, "resumed: " + Said(page, live, mod.Root), failures);
			answers = live.Answers;
			page.Save();
			yield return Until(() => live.Answers > answers && !Busy(live, mod.Root), r => ok = r);
			yield return Settle(0.5f);
			Step(ok && live.StatusOf(mod.Root).AfterSave, "saved and read again: " + Said(page, live, mod.Root), failures);
			yield return Shot(folder, "l04-live-saved", failures);
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, null, unit, id => app.Show(page));
			yield return Until(() => screen.Editor != null && app.Dialog is AbilityKindDialog, r => ok = r);
			app.CloseDialog();
			answers = live.Answers;
			screen.Editor.SetName("Venom Shot");
			yield return Until(() => live.Answers > answers && !Busy(live, mod.Root), r => ok = r);
			yield return Settle(0.8f);
			Step(ok, "a new ability named and sent: " + (screen.LiveInGame != null ? screen.LiveInGame.Shown : ""), failures);
			yield return Shot(folder, "l05-ability-live", failures);
			if (encounter != null)
			{
				GameReply left = null;
				link.Send("leave", null, reply => left = reply);
				yield return Until(() => left != null, r => ok = r);
				Step(ok && left.Ok, "the test fight left", failures);
			}
			link.Stop();
		}

		/// <summary>Whether a mod's live changes are still on their way.</summary>
		private static bool Busy(LiveChanges live, string modRoot)
		{
			return live.StatusOf(modRoot).State == LiveState.Sending;
		}

		/// <summary>Whether the game's last answer for a mod was a refresh.</summary>
		private static bool Refreshed(LiveChanges live, string modRoot)
		{
			return live.StatusOf(modRoot).State == LiveState.Refreshed;
		}

		/// <summary>What the workbench's note says, with the game's lists, for the log.</summary>
		private static string Said(WorkbenchPage page, LiveChanges live, string modRoot)
		{
			GameRefresh refresh = live.StatusOf(modRoot).Refresh;
			string lists = refresh == null ? "" : " [fight " + string.Join(",", refresh.Fight) + "; roster " + string.Join(",", refresh.Roster) + "; party " + string.Join(",", refresh.Party) + "; screens " + string.Join(",", refresh.Screens) + "; next time " + string.Join(",", refresh.NextTime.Select(n => n.What + ":" + n.Why)) + "; problems " + string.Join(" | ", refresh.Problems.Select(p => p.Text)) + "]";
			return "\"" + page.LiveInGame.Shown + "\"" + lists;
		}

		/// <summary>Takes a picture, counting a failure.</summary>
		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			return StudioCapture.Shot(folder, name, r => failures(r ? 0 : 1));
		}

		/// <summary>Logs a step done, or failed (counted); whether it was done.</summary>
		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
		}

		/// <summary>Waits a while, in real seconds.</summary>
		private static IEnumerator Settle(float seconds)
		{
			float until = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < until)
			{
				yield return null;
			}
		}

		/// <summary>Waits until a condition holds, at most StepSeconds; result says whether it did.</summary>
		private static IEnumerator Until(Func<bool> condition, Action<bool> result)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			while (!condition() && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			result(condition());
		}

		/// <summary>The value after an option in command-line arguments, or null.</summary>
		private static string After(IReadOnlyList<string> args, string option)
		{
			for (int i = 0; i + 1 < args.Count; i++)
			{
				if (args[i] == option)
				{
					return args[i + 1];
				}
			}
			return null;
		}
	}
}
