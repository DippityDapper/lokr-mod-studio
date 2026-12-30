using System;
using System.Collections;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The advanced view's pictures in the program's capture (-capture DIR -capture-advanced: only these): a copy of a game ability with nested conditions (brutal_strike) in a mod opened in the advanced view, a nested action with its problem and fix, the list of actions to add, the values, help writing a formula, a modifier of its own added, it tried on the stage with what happened, its sentence view, and a sentence ability in the advanced view; each a STUDIO_CAPTURE picture, a step that doesn't happen a STUDIO_CAPTURE_FAILED.</summary>
	public static class AdvancedCapture
	{
		/// <summary>The command-line option that pictures only the advanced view.</summary>
		public const string Option = "-capture-advanced";

		/// <summary>The game ability copied for the pictures.</summary>
		public const string GameAbility = "brutal_strike";

		/// <summary>The copy's id in the capture's mod.</summary>
		public const string CopyId = "studio_capture_brutal";

		/// <summary>How long a step may take, in seconds.</summary>
		public const float StepSeconds = 60f;

		/// <summary>Shows and pictures the advanced view's steps in a mod of the capture's mods folder.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string mods, Action<int> failures)
		{
			StudioMod mod = StudioMods.Create(mods, "advanced-abilities", "Advanced abilities");
			OrderedJson game = GameAbilityUsage.Game.Abilities.TryGetValue(GameAbility, out OrderedJson found) ? found : null;
			if (!Step(game != null, "the game's " + GameAbility + " was read", failures))
			{
				yield break;
			}
			Directory.CreateDirectory(Path.Combine(mod.Root, AbilityFiles.Folder));
			File.WriteAllText(AbilityFiles.FileOf(mod.Root, CopyId), "{\n\t\"" + CopyId + "\": " + Indented(game) + "\n}\n");
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, CopyId, AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			bool ok = false;
			yield return Until(() => screen.Editor != null && screen.Live != null && screen.AdvancedPanel != null, r => ok = r);
			if (!Step(ok && screen.AdvancedShown && screen.Editor.Advanced, "the copy beyond the sentence opened in the advanced view", failures))
			{
				yield break;
			}
			screen.Editor.SetName("Brutal Strike (copy)");
			yield return Played(screen);
			yield return StudioCapture.Shot(folder, "40-advanced-settings", r => failures(r ? 0 : 1));
			AdvancedSession session = screen.Advanced;
			OutlineNode nested = AbilityOutline.All(session.Outline).FirstOrDefault(n => n.Kind == OutlineKind.Action && n.Name == "ApplyModifier");
			Step(nested != null && nested.Depth >= 3, "a nested action was found (" + nested?.Path + ")", failures);
			if (nested != null)
			{
				session.Pick(OutlineKind.Action, nested.Path);
				screen.AdvancedPanel.Relay();
			}
			yield return Frames();
			Step(session.At(nested?.Path ?? JsonPath.Root, true).Any(p => p.Code == AdvancedChecks.ReadsZero), "its formula read as %name is a problem next to it", failures);
			yield return StudioCapture.Shot(folder, "41-advanced-action", r => failures(r ? 0 : 1));
			RectTransform row = Chip(screen.AdvancedPanel.Detail, StudioText.Get("ability_advanced.tree.add_action")) ?? screen.AdvancedPanel.Rows.Values.FirstOrDefault();
			Popover picker = AdvancedPickers.Actions(PopLayer(app), row, name => { });
			yield return Frames();
			Step(picker.Open, "the list of actions to add opened", failures);
			yield return StudioCapture.Shot(folder, "42-advanced-add-action", r => failures(r ? 0 : 1));
			picker.Close();
			AdvancedProblem wrap = session.At(nested?.Path ?? JsonPath.Root, true).FirstOrDefault(p => p.Code == AdvancedChecks.ReadsZero);
			session.Fix(wrap);
			yield return Played(screen);
			Step(!session.At(nested?.Path ?? JsonPath.Root, true).Any(p => p.Code == AdvancedChecks.ReadsZero), "the fix wrote expr(%name) and the problem went", failures);
			session.Pick(OutlineKind.Values, JsonPath.Root.Key(AdvancedFormat.ValuesField));
			screen.AdvancedPanel.Relay();
			yield return Frames();
			yield return StudioCapture.Shot(folder, "43-advanced-values", r => failures(r ? 0 : 1));
			RectTransform help = Chip(screen.AdvancedPanel.Detail, StudioText.Get("ability_advanced.help.button"));
			Popover formula = AdvancedPickers.Formula(PopLayer(app), help ?? row, session, AdvancedValues.All(session.Json).Select(v => v.path).FirstOrDefault() ?? JsonPath.Root, null, null, text => { });
			yield return Frames();
			Step(formula.Open, "help writing a formula opened", failures);
			yield return StudioCapture.Shot(folder, "44-advanced-formula", r => failures(r ? 0 : 1));
			formula.Close();
			session.AddModifier();
			yield return Played(screen);
			OutlineNode modifier = session.Picked;
			Step(modifier.Kind == OutlineKind.Modifier, "a modifier of its own was added and picked (" + modifier.Name + ")", failures);
			yield return StudioCapture.Shot(folder, "45-advanced-modifier", r => failures(r ? 0 : 1));
			screen.Play();
			yield return Played(screen);
			Step(screen.Readout != null && screen.Readout.Count > 0, "it was tried on the stage: " + string.Join(" | ", (screen.Readout ?? new ReadoutLine[0]).Select(l => l.Who + " " + l.What)), failures);
			yield return StudioCapture.Shot(folder, "46-advanced-try", r => failures(r ? 0 : 1));
			screen.ShowAdvanced(false);
			yield return Frames();
			Step(!screen.AdvancedShown, "its sentence view shows its description", failures);
			yield return StudioCapture.Shot(folder, "47-advanced-sentence-view", r => failures(r ? 0 : 1));
			AbilitySentenceScreen strike = AbilitySentenceScreen.Open(app, mod.Root, null, AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			yield return Until(() => strike.Editor != null && strike.Live != null && app.Dialog is AbilityKindDialog, r => ok = r);
			app.CloseDialog();
			strike.ShowAdvanced(true);
			OutlineNode hit = AbilityOutline.All(strike.Advanced.Outline).FirstOrDefault(n => n.Kind == OutlineKind.Action);
			if (hit != null)
			{
				strike.Advanced.Pick(OutlineKind.Action, hit.Path);
				strike.AdvancedPanel?.Relay();
			}
			yield return Played(strike);
			Step(ok && strike.AdvancedShown && !strike.Editor.Advanced, "a sentence ability shows in the advanced view and stays one the sentence says", failures);
			yield return StudioCapture.Shot(folder, "48-advanced-sentence-ability", r => failures(r ? 0 : 1));
			yield return Fixes(app, folder, mod, strike, failures);
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
		}

		/// <summary>The play test's fixes (2026-12-24): a poison-and-push area aimed beside the first orc pushing it on the stage and saying so; in the advanced view a formula the game can't read listed over the part's panel (the tree in sight) in plain words with the game's own folded; two values of one name warned of at the values; a copy of a game ability with a switched-off part saying so.</summary>
		private static IEnumerator Fixes(StudioApp app, string folder, StudioMod mod, AbilitySentenceScreen strike, Action<int> failures)
		{
			AbilityDraft cloud = AbilityDraft.New(AbilityKind.Status, strike.Editor.Draft.Id);
			cloud.Target = AbilityTarget.EveryEnemy;
			cloud.Area = new AbilityArea(AreaShape.Circle, 1);
			cloud.Main.Status = StatusKind.Poison;
			cloud.Main.Turns = 3;
			cloud.Then.Add(new AbilityEffect { What = EffectKind.Push, Distance = 1 });
			cloud.Fix();
			strike.ShowAdvanced(false);
			strike.Editor.Replace(cloud);
			yield return Played(strike);
			strike.AimAt(new BoardHex(5, 3));
			yield return Played(strike);
			strike.Play();
			yield return Played(strike);
			string readout = string.Join(" | ", (strike.Readout ?? new ReadoutLine[0]).Select(l => l.Who + " " + l.What));
			Step(readout.ToLowerInvariant().Contains(StudioText.Plural("ability_screen.readout.pushed", 1).ToLowerInvariant()), "the poison-and-push area, aimed beside the first orc, said what its push did: " + readout, failures);
			yield return StudioCapture.Shot(folder, "49-sentence-push", r => failures(r ? 0 : 1));
			strike.ShowAdvanced(true);
			yield return Frames();
			AdvancedSession session = strike.Advanced;
			OutlineNode push = AbilityOutline.All(session.Outline).FirstOrDefault(n => n.Kind == OutlineKind.Action && n.Name == "Knockback");
			if (push != null)
			{
				session.Pick(OutlineKind.Action, push.Path);
				session.Set(push.Path.Key("Strength"), OrderedJson.String("1 + * 2"));
				yield return Played(strike);
			}
			strike.AdvancedPanel?.OpenProblems();
			yield return Frames();
			RectTransform layer = PopLayer(app);
			ThemedButton details = layer == null ? null : layer.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.label != null && b.label.text == StudioText.Get("ability_advanced.problems.details"));
			Step(push != null && details != null, "a formula the game can't read is listed in plain words with its details folded", failures);
			yield return StudioCapture.Shot(folder, "4a-advanced-problems-list", r => failures(r ? 0 : 1));
			if (details != null)
			{
				details.onClick.Invoke();
				yield return Frames();
			}
			yield return StudioCapture.Shot(folder, "4b-advanced-problem-details", r => failures(r ? 0 : 1));
			app.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b => b.name == "Popover catcher")?.onClick.Invoke();
			if (push != null)
			{
				session.Set(push.Path.Key("Strength"), OrderedJson.NumberText("1"));
			}
			session.Apply(AdvancedValues.Add(session.Json, "turns", "FIELD_FLOAT", "5"), OutlineKind.Values, JsonPath.Root.Key(AdvancedFormat.ValuesField));
			strike.AdvancedPanel?.Relay();
			yield return Played(strike);
			Step(session.Problems.Any(p => p.Code == AdvancedChecks.SameName), "two values named turns are warned of", failures);
			yield return StudioCapture.Shot(folder, "4c-advanced-same-name", r => failures(r ? 0 : 1));
			const string chomp = "sasquatch_abominable_chomp";
			OrderedJson game = GameAbilityUsage.Game.Abilities.TryGetValue(chomp, out OrderedJson found) ? found : null;
			if (game == null)
			{
				Step(false, "the game's " + chomp + " was read", failures);
				yield break;
			}
			File.WriteAllText(AbilityFiles.FileOf(mod.Root, chomp + "_copy"), "{\n\t\"" + chomp + "_copy\": " + Indented(game) + "\n}\n");
			AbilitySentenceScreen copy = AbilitySentenceScreen.Open(app, mod.Root, chomp + "_copy", AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			bool ok = false;
			yield return Until(() => copy.Editor != null && copy.Live != null && copy.AdvancedPanel != null, r => ok = r);
			yield return Played(copy);
			Step(ok && AbilityOutline.All(copy.Advanced.Outline).Any(n => n.Off), "the copy's switched-off part is said", failures);
			yield return StudioCapture.Shot(folder, "4d-advanced-switched-off", r => failures(r ? 0 : 1));
		}

		/// <summary>The JSON indented one level more, as it sits under its id in a file.</summary>
		private static string Indented(OrderedJson value)
		{
			System.Text.StringBuilder text = new System.Text.StringBuilder();
			value.Detached().Write(text, 1);
			return text.ToString();
		}

		/// <summary>The first chip under a part showing a label, or null.</summary>
		private static RectTransform Chip(Transform under, string label)
		{
			return under == null ? null : under.GetComponentsInChildren<ThemedButton>().Where(b => b.label != null && b.label.text == label).Select(b => (RectTransform)b.transform).FirstOrDefault();
		}

		/// <summary>The screen's layer for popovers (the page's last child named Popovers).</summary>
		private static RectTransform PopLayer(StudioApp app)
		{
			return app.GetComponentsInChildren<RectTransform>(true).LastOrDefault(r => r.name == "Popovers");
		}

		private static IEnumerator Frames()
		{
			for (int i = 0; i < 6; i++)
			{
				yield return null;
			}
		}

		private static IEnumerator Played(AbilitySentenceScreen screen)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			yield return null;
			while (screen.Playing && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			yield return Frames();
		}

		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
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
