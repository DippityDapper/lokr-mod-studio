using System;
using System.Collections;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The ability sentence screen's pictures in the program's capture (-capture DIR, after the first screens): a new ability's kinds, a fire slash made by its chips and played on Gerald against the game's orcs (what happened in words), a chip's choices, the turns stepper after a step, an orc aimed out of reach with its fix, an area blast's reach and area, the ability saved and opened again, and an ability the sentence can't say; each a STUDIO_CAPTURE picture, a step that doesn't happen a STUDIO_CAPTURE_FAILED.</summary>
	public static class AbilitySentenceCapture
	{
		/// <summary>How long a step may take, in seconds.</summary>
		public const float StepSeconds = 60f;

		/// <summary>Shows and pictures the screen's steps in a mod of the capture's folder.</summary>
		public static IEnumerator Run(StudioApp app, string folder, StudioMod mod, Action<int> failures)
		{
			Debug.Log("STUDIO_CAPTURE_SCREEN " + Screen.width + "x" + Screen.height);
			string saved = null;
			bool returned = false;
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, null, AbilityCaster.Gerald, id =>
			{
				saved = id;
				returned = true;
				ModPage.Saved(app, mod.Root, id);
			});
			bool ok = false;
			yield return Until(() => screen.Editor != null && app.Dialog is AbilityKindDialog, r => ok = r);
			if (!Step(ok, "the ability screen read the content and asked for a kind", failures))
			{
				yield break;
			}
			yield return StudioCapture.Shot(folder, "20-ability-kinds", r => failures(r ? 0 : 1));
			app.CloseDialog();
			AbilityEditor editor = screen.Editor;
			editor.SetName("Fire Slash");
			PickIn(screen, SlotField.Amount, c => c.Value is AbilityAmount a && a.FromAttack && a.Value == 2 && a.Spread == 0);
			PickIn(screen, SlotField.Type, c => c.Value is DamageKind k && k == DamageKind.Magic);
			editor.AddThen(EffectKind.Status);
			PickIn(screen, SlotField.Status, c => c.Value is StatusKind s && s == StatusKind.Burn);
			PickExtra(screen, ExtraField.Cooldown, 3);
			string icon = screen.Live.Content.Catalogue.Abilities.Where(a => a.mod == null && !string.IsNullOrEmpty(a.icon) && AbilityIconDialog.Load(a.icon) != null).Select(a => a.icon).FirstOrDefault(i => i.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0);
			editor.SetIcon(icon);
			yield return Played(screen);
			app.Show(screen);
			yield return Played(screen);
			Step(screen.Readout != null && screen.Readout.Count > 0, "the fire slash was played and said what happened: " + string.Join(" | ", (screen.Readout ?? new ReadoutLine[0]).Select(l => l.Who + " " + l.What)), failures);
			yield return StudioCapture.Shot(folder, "21-ability-sentence", r => failures(r ? 0 : 1));
			LinePart kind = screen.Editor.Sentence().First(p => p.Slot != null && p.Slot.Field == SlotField.Kind);
			screen.OpenSlot(kind, Chip(app, kind.Text));
			RectTransform kindChip = Chip(app, kind.Text);
			Step(screen.OpenPopover != null && kindChip != null, "the kind's choices opened under its chip (" + (kindChip != null ? Bottom(kindChip, screen.OpenPopover?.Panel) : "no chip") + ")", failures);
			yield return StudioCapture.Shot(folder, "22-ability-choices", r => failures(r ? 0 : 1));
			LinePart turns = screen.Editor.Sentence().First(p => p.Slot != null && p.Slot.Field == SlotField.Turns);
			screen.OpenSlot(turns, Chip(app, turns.Text));
			screen.Step(turns.Key, 1);
			yield return null;
			yield return StudioCapture.Shot(folder, "23-ability-stepper", r => failures(r ? 0 : 1));
			screen.OpenPopover?.Close();
			yield return Played(screen);
			screen.AimAt(AbilityBoard.EnemyHexes[2]);
			yield return Played(screen);
			Step(screen.Aimed != null && screen.Aimed.answer == CastAnswers.OutOfRange, "the far orc is out of reach (" + screen.Aimed?.answer + ")", failures);
			yield return StudioCapture.Shot(folder, "24-ability-out-of-reach", r => failures(r ? 0 : 1));
			ScreenProblem far = screen.Editor.Problems(screen.Aimed, screen.Live.Board.AimedName).FirstOrDefault(p => p.Fixed != null && p.Text.Length > 0 && screen.Aimed.answer == CastAnswers.OutOfRange);
			if (far != null)
			{
				screen.FixProblem(far);
			}
			Step(screen.Aimed != null && screen.Aimed.answer == CastAnswers.Aimed, "the reach fix let it reach the far orc (" + screen.Aimed?.answer + ")", failures);
			yield return StudioCapture.Shot(folder, "25-ability-reach-fixed", r => failures(r ? 0 : 1));
			yield return Played(screen);
			PickIn(screen, SlotField.Kind, c => c.Value is AbilityKind k && k == AbilityKind.Blast);
			screen.AimAt(AbilityBoard.EnemyHexes[1]);
			yield return Played(screen);
			Step(screen.Aimed != null && screen.Aimed.area.Count > 1, "the blast shows its area (" + screen.Aimed?.area.Count + " hexes)", failures);
			yield return StudioCapture.Shot(folder, "26-ability-blast", r => failures(r ? 0 : 1));
			screen.Save();
			yield return null;
			Step(app.Page == screen && screen.LastSaved != null && !screen.Editor.Dirty, "Save kept the screen open on the saved ability (" + screen.LastSaved + ")", failures);
			yield return StudioCapture.Shot(folder, "26b-ability-saved-in-place", r => failures(r ? 0 : 1));
			screen.Back();
			yield return Until(() => returned && app.Page is ModPage, r => ok = r);
			string file = saved == null ? null : AbilityFiles.FileOf(mod.Root, saved);
			Step(ok && file != null && File.Exists(file) && AbilityFiles.Text(mod.Root, "SKILL_" + saved + "_NAME", AbilityEditor.ProgramLanguage) == "Fire Slash", "the ability was saved as " + file + " and the screen went back", failures);
			yield return StudioCapture.Shot(folder, "27-ability-saved", r => failures(r ? 0 : 1));
			AbilitySentenceScreen again = AbilitySentenceScreen.Open(app, mod.Root, saved, AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			yield return Until(() => again.Editor != null && again.Live != null, r => ok = r);
			yield return Played(again);
			Step(ok && again.Editor.Draft.Kind == AbilityKind.Blast && !again.Editor.Dirty, "the saved ability opened again as it was saved", failures);
			yield return StudioCapture.Shot(folder, "28-ability-reopened", r => failures(r ? 0 : 1));
			File.WriteAllText(Path.Combine(mod.Root, AbilityFiles.Folder, "studio_capture_chain.json"), "{\n\t\"studio_capture_chain\": {\n\t\t\"InheritsFrom\": \"" + (again.Live.Content.Catalogue.Unit(AbilityCaster.Gerald)?.defaultAbility ?? "gerald_swing") + "\",\n\t\t\"AbilityCooldown\": 2\n\t}\n}\n");
			AbilitySentenceScreen advanced = AbilitySentenceScreen.Open(app, mod.Root, "studio_capture_chain", AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			yield return Until(() => advanced.Editor != null && advanced.Live != null, r => ok = r);
			yield return Played(advanced);
			Step(ok && advanced.Editor.Advanced, "an ability the sentence can't say shows as its file", failures);
			yield return StudioCapture.Shot(folder, "29-ability-advanced", r => failures(r ? 0 : 1));
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
		}

		/// <summary>Picks a choice of the first slot of a field in the sentence.</summary>
		internal static void PickIn(AbilitySentenceScreen screen, SlotField field, Func<SlotChoice, bool> wanted)
		{
			LinePart part = screen.Editor.Sentence().LastOrDefault(p => p.Slot != null && p.Slot.Field == field);
			SlotChoice choice = part?.Slot.Choices.FirstOrDefault(wanted);
			if (choice != null)
			{
				screen.Pick(part, choice);
			}
		}

		/// <summary>Picks a value of one of the screen's own slots.</summary>
		internal static void PickExtra(AbilitySentenceScreen screen, ExtraField field, object value)
		{
			LinePart part = screen.Editor.Timing().Concat(screen.Editor.Look()).FirstOrDefault(p => p.Extra != null && p.Extra.Field == field);
			SlotChoice choice = part?.Extra.Choices.FirstOrDefault(c => Equals(c.Value, value));
			if (choice != null)
			{
				screen.Pick(part, choice);
			}
		}

		/// <summary>The chip showing a text, on the screen now.</summary>
		internal static RectTransform Chip(StudioApp app, string text)
		{
			return app.GetComponentsInChildren<ThemedButton>().Where(b => b.label != null && b.label.text == text).Select(b => (RectTransform)b.transform).FirstOrDefault();
		}

		/// <summary>Where a chip's bottom-left corner and a popover's top-left corner are on the canvas, for the log.</summary>
		private static string Bottom(RectTransform chip, RectTransform panel)
		{
			Vector3[] corners = new Vector3[4];
			chip.GetWorldCorners(corners);
			string at = "chip " + corners[0];
			if (panel != null)
			{
				panel.GetWorldCorners(corners);
				at += ", popover " + corners[1];
			}
			return at;
		}

		/// <summary>Waits until a cast being played is over and the stage has settled.</summary>
		internal static IEnumerator Played(AbilitySentenceScreen screen)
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

		internal static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
		}

		internal static IEnumerator Until(Func<bool> condition, Action<bool> result)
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
