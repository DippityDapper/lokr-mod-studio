using System;
using System.Collections;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Ai;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The AI editor's pictures in the program's capture (-capture DIR, after the ability screen's; with -capture-ai only these): in a mod of its own (an orc of the mod's with a spit of the mod's and a hex without AI), the enemy's workbench with How it fights, the dialog (how it moves, its abilities, the never-used check, Watch it think), keeping its distance, the spit's AI editor (closest first, then the finisher picking the hurt hero, your own with a part added and a curve dragged, what it looks at), the AI playing three rounds, no AI, the hex given its preset, and the ability screen's card with the editor over it. Each a STUDIO_CAPTURE picture, a step that doesn't happen a STUDIO_CAPTURE_FAILED.</summary>
	public static class AiCapture
	{
		/// <summary>The command-line option that pictures only the AI editor.</summary>
		public const string Option = "-capture-ai";

		/// <summary>The capture mod's folder name and id.</summary>
		public const string ModId = "ai-capture";

		/// <summary>The mod's orc.</summary>
		public const string Brute = "BogBrute";

		/// <summary>The mod's shot, nearest first.</summary>
		public const string Spit = "bog_spit";

		/// <summary>The mod's status without an AI.</summary>
		public const string Hex = "bog_hex";

		/// <summary>The mod's poison on every enemy in a circle on a hex (aimed at a hex: no target unit for the AI).</summary>
		public const string Cloud = "bog_cloud";

		/// <summary>Writes the mod (once) into a mods folder: its orc inheriting the game's orc warrior, its spit and its hex.</summary>
		public static string WriteMod(string modsFolder)
		{
			string root = Path.Combine(modsFolder, ModId);
			if (!Directory.Exists(root))
			{
				StudioMods.Create(modsFolder, ModId, "Bog Brutes");
			}
			Directory.CreateDirectory(Path.Combine(root, "units"));
			File.WriteAllText(Path.Combine(root, "units", Brute + ".json"), "{\n  \"units\" : {\n    \"" + Brute + "\" : {\n      \"InheritsFrom\" : \"OrcWarrior\",\n      \"Name\" : \"" + Brute + "\"\n    }\n  }\n}\n");
			AbilityDraft spit = AbilityDraft.New(AbilityKind.Shoot, Spit);
			spit.Reach = new AbilityReach(ReachKind.Hexes, 6);
			spit.Main.Type = Lokr.Studio.Abilities.DamageKind.Magic;
			spit = AiAbility.With(spit, AiPresets.Make(AiPresets.For(spit)));
			AbilityDraft hex = AbilityDraft.New(AbilityKind.Status, Hex);
			hex.Main.Status = StatusKind.Slow;
			hex.Reach = new AbilityReach(ReachKind.Hexes, 5);
			AbilityFiles.Save(root, spit);
			AbilityFiles.Save(root, hex);
			AbilityFiles.WriteTexts(root, StudioText.English, new System.Collections.Generic.Dictionary<string, string> { [spit.NameKey] = "Bog Spit", [hex.NameKey] = "Bog Hex", ["UNIT_" + Brute + "_NAME_0001"] = "Bog Brute" });
			return root;
		}

		/// <summary>Shows and pictures the AI editor's steps; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			string root = WriteMod(modsFolder);
			WorkbenchSession brute = WorkbenchSession.Of(root, Brute, ContentCharacterSource.Game);
			Step(brute != null, "the mod's orc opened on the workbench", failures);
			if (brute == null)
			{
				yield break;
			}
			brute.Ready();
			brute.SetTrait(brute.Draft.Traits.Count, Spit);
			brute.SetTrait(brute.Draft.Traits.Count, Hex);
			WorkbenchPage page = new WorkbenchPage(brute);
			app.Show(page);
			yield return Settle(1.2f);
			Step(app.GetComponentsInChildren<ThemedButton>().Any(b => b.name == "How it fights"), "the workbench has How it fights for the enemy", failures);
			yield return StudioCapture.Shot(folder, "ai01-workbench-enemy", r => failures(r ? 0 : 1));
			CharacterAiDialog fights = new CharacterAiDialog(brute);
			app.ShowDialog(fights);
			yield return Settle(0.3f);
			Step(fights.Watch?.Last != null && fights.Watch.Last.answer == AiAnswers.Done && fights.Watch.Last.decisions.Count > 0, "the orc thought its turn: " + fights.Watch?.Last?.answer + ", " + fights.Watch?.Last?.decisions.Count + " decisions", failures);
			Step(AiLookup.NeverUsed(brute.Draft, brute.Content).Any(f => f.Id == Hex), "the hex is said never to be used", failures);
			yield return StudioCapture.Shot(folder, "ai02-how-it-fights", r => failures(r ? 0 : 1));
			fights.Move(MoveWay.Distance);
			yield return Settle(0.3f);
			yield return StudioCapture.Shot(folder, "ai03-keeps-distance", r => failures(r ? 0 : 1));
			fights.Move(MoveWay.Plain);
			fights.Edit(Spit);
			yield return Settle(0.3f);
			AbilityAiDialog spit = app.Dialog as AbilityAiDialog;
			Step(spit != null && AiPresets.Which(spit.Brain) == AiPreset.Closest, "the spit's AI editor opened, nearest first", failures);
			if (spit == null)
			{
				yield break;
			}
			yield return StudioCapture.Shot(folder, "ai04-ability-closest", r => failures(r ? 0 : 1));
			string near = Picked(spit);
			spit.UsePreset(AiPreset.Finisher);
			yield return Settle(0.3f);
			string weak = Picked(spit);
			Step(near != null && weak != null && near != weak, "the finisher picks another target (" + near + " then " + weak + ")", failures);
			yield return StudioCapture.Shot(folder, "ai05-finisher", r => failures(r ? 0 : 1));
			spit.Add("UnitStat");
			yield return Settle(0.3f);
			AiCurveGraph graph = app.GetComponentsInChildren<AiCurveGraph>().FirstOrDefault();
			if (graph != null && graph.Curve != null && graph.Curve.Draggable)
			{
				graph.Drag(0, new Vector2(0.05f, 0.85f), graph.Curve.Other(0));
				graph.Release();
				yield return Settle(0.3f);
			}
			Step(spit.Brain != null && AiPresets.Which(spit.Brain) == null && spit.Brain.Considerations.Count == 3, "your own: a part added and a curve dragged (" + spit.Brain + ")", failures);
			yield return StudioCapture.Shot(folder, "ai06-own", r => failures(r ? 0 : 1));
			spit.OpenAdd();
			yield return Settle(0.2f);
			Step(spit.OpenPopover != null, "what it looks at opened", failures);
			yield return StudioCapture.Shot(folder, "ai07-what-it-looks-at", r => failures(r ? 0 : 1));
			spit.OpenPopover?.Close();
			spit.Watch.Think(true);
			yield return Settle(0.3f);
			Step(spit.Watch.Last != null && spit.Watch.Last.decisions.Select(d => d.unit).Distinct().Count() > 1, "the AI played three rounds: " + spit.Watch.Last?.decisions.Count + " decisions", failures);
			yield return StudioCapture.Shot(folder, "ai08-ai-plays", r => failures(r ? 0 : 1));
			spit.UseNone();
			spit.Watch.Think(false);
			yield return Settle(0.3f);
			yield return StudioCapture.Shot(folder, "ai09-no-ai", r => failures(r ? 0 : 1));
			app.CloseDialog();
			yield return Settle(0.3f);
			Step(app.Dialog is CharacterAiDialog, "cancelled, How it fights is back", failures);
			Step(AiPresets.Which(AiAbility.Of(AbilityFiles.Load(root, Spit))) == AiPreset.Closest, "cancelled, the spit's file is as it was", failures);
			fights = app.Dialog as CharacterAiDialog ?? fights;
			fights.Give(Hex, AiPresets.For(AbilityFiles.Load(root, Hex)));
			yield return Settle(0.3f);
			Step(!AiLookup.NeverUsed(brute.Draft, brute.Content).Any(), "the hex given its preset: every ability is used", failures);
			yield return StudioCapture.Shot(folder, "ai10-hex-given", r => failures(r ? 0 : 1));
			app.CloseDialog();
			bool back = false;
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, root, Spit, Brute, id => back = true);
			yield return Until(() => screen.Editor != null && screen.Live != null, 60f);
			yield return Settle(1.5f);
			Step(screen.Editor != null && app.GetComponentsInChildren<UnityEngine.RectTransform>().Any(r => r.name == "How enemies use it"), "the ability screen shows how enemies use it", failures);
			yield return StudioCapture.Shot(folder, "ai11-ability-card", r => failures(r ? 0 : 1));
			if (screen.Editor != null)
			{
				AbilityAiDialog over = AbilityAiDialog.Over(app, screen);
				yield return Settle(0.3f);
				over.UsePreset(AiPreset.Distance);
				yield return Settle(0.3f);
				Step(AiPresets.Which(AiAbility.Of(screen.Editor.Draft)) == AiPreset.Distance && screen.Editor.Dirty, "over the ability screen its change goes into the ability", failures);
				yield return StudioCapture.Shot(folder, "ai12-over-ability-screen", r => failures(r ? 0 : 1));
				app.CloseDialog();
				yield return Settle(0.3f);
				yield return StudioCapture.Shot(folder, "ai13-ability-card-changed", r => failures(r ? 0 : 1));
				AbilityDraft cloud = AbilityDraft.New(AbilityKind.Status, Cloud);
				cloud.Target = AbilityTarget.EveryEnemy;
				cloud.Area = new AbilityArea(AreaShape.Circle, 1);
				cloud.Main.Status = StatusKind.Poison;
				cloud.Fix();
				AbilityFiles.Save(root, cloud);
				AbilityFiles.WriteTexts(root, StudioText.English, new System.Collections.Generic.Dictionary<string, string> { [cloud.NameKey] = "Bog Cloud" });
				AbilityAiDialog alone = AbilityAiDialog.Alone(app, root, Cloud, screen.Live.Content, Brute, new System.Collections.Generic.Dictionary<string, string> { [Brute] = "Bog Brute" }, null);
				yield return Settle(0.5f);
				if (alone != null)
				{
					alone.UseOwn();
					alone.Add("TargetHasModifier");
					yield return Settle(0.8f);
					AiConsideration looks = alone.Brain?.Considerations.LastOrDefault(c => c.Type == "TargetHasModifier");
					Step(looks != null && AiTypes.Problems(alone.Brain, true).Any(p => p.Code == AiProblems.NeedsTarget) && alone.Watch?.Last?.brokeIn == "TargetHasModifier", "a part looking at its target on an ability aimed at a hex is said to break the enemy's turn, and Watch it think says why (" + alone.Watch?.Last?.brokeIn + ")", failures);
					yield return StudioCapture.Shot(folder, "ai14-hex-ability", r => failures(r ? 0 : 1));
					if (looks != null)
					{
						alone.ShowNumbers(looks.Name);
						yield return Settle(0.3f);
					}
					yield return StudioCapture.Shot(folder, "ai15-numbers", r => failures(r ? 0 : 1));
					app.CloseDialog();
					yield return Settle(0.3f);
				}
				Step(alone != null, "the cloud's AI editor opened alone", failures);
			}
			app.Show(new ModPage(StudioMods.Read(root)));
			yield return null;
		}

		/// <summary>The target of the spit's best use in the dialog's last thinking.</summary>
		private static string Picked(AbilityAiDialog dialog)
		{
			return dialog.Watch?.Last?.Thinkers.FirstOrDefault()?.options.Where(o => o.kind == AiOptionKind.Use && o.ability == Spit).OrderByDescending(o => o.score).FirstOrDefault()?.target;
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
