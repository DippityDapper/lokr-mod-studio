using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ironhide.Legends.Utils;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The other ways in, in the program's pictures of itself (StudioCapture; alone with -capture-waysin), with the base game's units and abilities in a mod of their own: New character's offer, the gallery (all, a hero picked, enemies), the workbench of a character made from it with its guide offered, what's different, the guide's steps (body, stats, story, tried), the ability library from the ability screen (searched, one beyond the sentence), a copy unchanged and changed with its list, and the library from a card's Change. Each a picture, a step that fails logged STUDIO_CAPTURE_FAILED.</summary>
	public static class WaysInCapture
	{
		/// <summary>The command-line option that pictures only the other ways in.</summary>
		public const string Option = "-capture-waysin";

		/// <summary>Shows and pictures the other ways in, in a new mod of the capture's mods folder; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, Action<int> failures)
		{
			StudioMod mod = StudioMods.Create(modsFolder, "ways-in", "Ways In");
			StudioSettings.GuideOffered = false;
			app.ShowDialog(new NewCharacterDialog(mod, ""));
			yield return Shot(folder, "x01-new-character-offer", failures);
			app.CloseDialog();
			StartFromPage gallery = new StartFromPage(mod);
			app.Show(gallery);
			yield return Settle(2.2f);
			Step(gallery.Stage != null && gallery.Stage.Units.Count == StartFromPage.PerPage, "the gallery's units stand on its stage", failures);
			yield return Shot(folder, "x02-gallery", failures);
			StartChoice gerald = gallery.Choices.FirstOrDefault(c => c.UnitId == WorkbenchSession.Gerald) ?? gallery.Choices.First();
			gallery.Pick(gerald);
			gallery.Stage?.Attack(gerald.UnitId);
			yield return Settle(0.35f);
			yield return Shot(folder, "x03-gallery-picked", failures);
			gallery.UseFilter(StartFilter.Enemies);
			yield return Settle(1.6f);
			yield return Shot(folder, "x04-gallery-enemies", failures);
			gallery.UseFilter(StartFilter.All);
			gallery.Pick(gerald);
			gallery.Make();
			WorkbenchPage page = app.Page as WorkbenchPage;
			Step(page != null && page.Session.Draft.StartedFrom == gerald.UnitId, "Make it mine opened the workbench", failures);
			if (page == null)
			{
				yield break;
			}
			WorkbenchSession session = page.Session;
			page.FoldAll(false);
			yield return Settle(1.4f);
			yield return Shot(folder, "x05-workbench-offer", failures);
			page.StepStat(CharacterStats.Health, 2);
			page.StepStat(CharacterStats.Damage, 1);
			session.SetLore("A copy of the light seeker, sworn to a borrowed sword.");
			page.WaysIn.ToggleList();
			yield return Settle(0.4f);
			yield return Shot(folder, "x06-differences", failures);
			page.WaysIn.ToggleList();
			page.WaysIn.SetGuiding(true);
			page.WaysIn.GoTo(GuideStep.Body);
			yield return Settle(0.6f);
			yield return Shot(folder, "x07-guide-body", failures);
			page.WaysIn.GoTo(GuideStep.Stats);
			yield return Settle(0.5f);
			yield return Shot(folder, "x08-guide-stats", failures);
			page.WaysIn.GoTo(GuideStep.Story);
			yield return Settle(0.5f);
			yield return Shot(folder, "x09-guide-story", failures);
			page.WaysIn.GoTo(GuideStep.TryIt);
			page.TryIt(null);
			yield return Until(() => page.View == null || !page.View.Casting, 10f);
			yield return Settle(0.4f);
			yield return Shot(folder, "x10-guide-tried", failures);
			page.WaysIn.SetGuiding(false);
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, null, AbilityCaster.Gerald, id => { });
			yield return Until(() => screen.Editor != null && app.Dialog is AbilityKindDialog, 30f);
			yield return Shot(folder, "x11-new-ability-kinds", failures);
			app.CloseDialog();
			screen.OpenLibrary();
			AbilityLibraryPage library = app.Page as AbilityLibraryPage;
			Step(library != null, "the library opened from the ability screen", failures);
			if (library == null)
			{
				yield break;
			}
			yield return Until(() => library.Entries != null, 60f);
			yield return Settle(1.6f);
			yield return Shot(folder, "x12-library", failures);
			library.Search("fire");
			LibraryEntry fire = library.Listed.FirstOrDefault(e => !e.Advanced) ?? library.Listed.FirstOrDefault();
			if (fire != null)
			{
				library.Pick(fire);
			}
			yield return Settle(1.4f);
			yield return Shot(folder, "x13-library-search", failures);
			library.Search("");
			LibraryEntry beyond = library.Entries.FirstOrDefault(e => e.Advanced && e.Group == LibraryGroup.Blast) ?? library.Entries.FirstOrDefault(e => e.Advanced);
			if (beyond != null)
			{
				library.Pick(beyond);
				yield return Settle(1.4f);
				yield return Shot(folder, "x14-library-advanced", failures);
			}
			LibraryEntry strike = library.Entries.FirstOrDefault(e => e.Id == "common_melee_attack") ?? library.Entries.First(e => !e.Advanced);
			library.Pick(strike);
			library.Copy();
			AbilitySentenceScreen copy = app.Page as AbilitySentenceScreen;
			Step(copy != null, "Make a copy opened the copy", failures);
			if (copy == null)
			{
				yield break;
			}
			yield return Until(() => copy.Editor != null, 30f);
			yield return Settle(1.0f);
			Step(copy.CopiedFrom != null, "the copy knows its original", failures);
			yield return Shot(folder, "x15-copy-unchanged", failures);
			AbilityDraft changed = copy.Editor.Draft.Clone();
			if (changed.Main != null)
			{
				changed.Main.Amount = AbilityAmount.Attack(2);
			}
			changed.Cooldown = 2;
			copy.Editor.Fix(new ScreenProblem { Fixed = d => changed });
			yield return Settle(0.6f);
			ThemedButton pill = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.name == "Changed from");
			if (pill != null)
			{
				copy.ShowChanges((RectTransform)pill.transform);
			}
			yield return Settle(0.3f);
			yield return Shot(folder, "x16-copy-changed", failures);
			copy.Save();
			WorkbenchPage back = new WorkbenchPage(session);
			app.Show(back);
			yield return Settle(1.2f);
			WorkbenchSlot basic = WorkbenchAbilities.Groups(session.Draft).SelectMany(g => g.Slots).First(s => s.Kind == WorkbenchSlotKind.Basic);
			back.ClickCard(basic);
			yield return Settle(0.3f);
			ThemedButton change = app.GetComponentsInChildren<ThemedButton>().FirstOrDefault(b => b.transform.parent != null && b.transform.parent.name == "Picked ability" && b.label != null && b.label.text == StudioText.Get("workbench.abilities.change"));
			Step(change != null, "the card's Change", failures);
			change?.onClick.Invoke();
			AbilityLibraryPage fromCard = app.Page as AbilityLibraryPage;
			Step(fromCard != null, "a card's Change opened the library", failures);
			if (fromCard != null)
			{
				yield return Until(() => fromCard.Entries != null, 60f);
				yield return Settle(1.4f);
				yield return Shot(folder, "x17-library-from-card", failures);
				fromCard.Back();
			}
			session.Forget();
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

		/// <summary>Waits for the screen to lay itself out and writes it as name.png (StudioCapture.Shot; failures counts one that couldn't be written).</summary>
		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
		}
	}
}
