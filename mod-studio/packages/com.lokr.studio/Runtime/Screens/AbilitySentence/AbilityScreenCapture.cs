using System;
using System.Collections;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The ability screen alone in the program's capture (-capture DIR -capture-ability-screen): the sentence screen's usual steps (AbilitySentenceCapture), then a mod of nine abilities (the side column and its list scrolling, names over kinds, the game's sounds as words), a heal played on the hurt ally with its legend, an amount of one's own typed, a rename shown at once with Undo ready, Delete's question for an ability a character uses, a copy's Reset all question, and the ability tried by a workbench character it was opened from; each a STUDIO_CAPTURE picture, a step that doesn't happen a STUDIO_CAPTURE_FAILED.</summary>
	public static class AbilityScreenCapture
	{
		/// <summary>The command-line option that captures only the ability screen.</summary>
		public const string Option = "-capture-ability-screen";

		/// <summary>The abilities the many-abilities mod is given (the open one among them).</summary>
		public const int Many = 9;

		/// <summary>Shows and pictures the ability screen's steps in mods of a mods folder.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string mods, Action<int> failures)
		{
			StudioMod first = StudioMods.Create(mods, "sentence-capture", "Sentence capture");
			yield return AbilitySentenceCapture.Run(app, folder, first, failures);
			StudioMod mod = StudioMods.Create(mods, "bottle-tossers", "Bottle Tossers");
			string[] names = { "Bottle Bonk", "Bottle Toss", "Bottle Party", "Bottle Poison", "Bottle Bash", "Bottle Chomp", "Bottle Rain", "Bottle Shield", "Bottle Dash" };
			AbilityKind[] kinds = { AbilityKind.Strike, AbilityKind.Shoot, AbilityKind.Heal, AbilityKind.Status, AbilityKind.Strike, AbilityKind.Strike, AbilityKind.Blast, AbilityKind.Status, AbilityKind.Dash };
			AbilityCaster gerald = new AbilityCaster { UnitId = AbilityCaster.Gerald, Name = "Gerald", Damage = 4 };
			for (int i = 0; i < Many; i++)
			{
				AbilityEditor made = AbilityEditor.New(mod.Root, kinds[i], names[i], gerald);
				if (kinds[i] == AbilityKind.Shoot)
				{
					made.SetSounds("krl_sfx_combatGeneric_arrowRelease", null);
				}
				made.Save();
			}
			string units = Path.Combine(mod.Root, CharacterUnits.Folder);
			Directory.CreateDirectory(units);
			File.WriteAllText(Path.Combine(units, "asra.json"), "{\n\t\"units\": {\n\t\t\"TinkerAsraLvl1\": {\n\t\t\t\"InheritsFrom\": \"" + AbilityCaster.Gerald + "\",\n\t\t\t\"Name\": \"CHARACTER_TinkerAsra_NAME\",\n\t\t\t\"skills\": [\"bottle_bonk\"]\n\t\t}\n\t}\n}\n");
			AbilityFiles.WriteTexts(mod.Root, StudioText.English, new System.Collections.Generic.Dictionary<string, string> { ["CHARACTER_TinkerAsra_NAME"] = "Tinker Asra" });
			bool ok = false;
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, "bottle_toss", AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			yield return AbilitySentenceCapture.Until(() => screen.Editor != null && screen.Live != null, r => ok = r);
			yield return AbilitySentenceCapture.Played(screen);
			int listed = app.GetComponentsInChildren<TextMeshProUGUI>().Count(t => names.Contains(t.text));
			AbilitySentenceCapture.Step(ok && listed >= Many, "the side list names every ability (" + listed + " of " + Many + " names shown)", failures);
			yield return StudioCapture.Shot(folder, "ab01-many-abilities", r => failures(r ? 0 : 1));
			UnityEngine.UI.ScrollRect side = app.GetComponentsInChildren<UnityEngine.UI.ScrollRect>().FirstOrDefault(s => s.name == "Side list");
			if (side != null)
			{
				side.verticalNormalizedPosition = 0f;
			}
			yield return Settle(0.3f);
			yield return StudioCapture.Shot(folder, "ab02-side-scrolled", r => failures(r ? 0 : 1));
			AbilitySentenceScreen party = AbilitySentenceScreen.Open(app, mod.Root, "bottle_party", AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			yield return AbilitySentenceCapture.Until(() => party.Editor != null && party.Live != null, r => ok = r);
			AbilitySentenceCapture.PickIn(party, SlotField.Target, c => Equals(c.Value, AbilityTarget.OneAlly));
			yield return AbilitySentenceCapture.Played(party);
			party.Play();
			yield return AbilitySentenceCapture.Played(party);
			bool healed = party.Readout != null && party.Readout.Any(l => !l.Bad && !l.Note && l.Who != null && l.Who != StudioText.Get("ability_screen.readout.untouched"));
			AbilitySentenceCapture.Step(healed, "the heal on the hurt ally says it healed: " + string.Join(" | ", (party.Readout ?? new ReadoutLine[0]).Select(l => l.Who + " " + l.What)), failures);
			yield return StudioCapture.Shot(folder, "ab03-heal-hurt-ally", r => failures(r ? 0 : 1));
			LinePart amount = party.Editor.Sentence().First(p => p.Slot != null && p.Slot.Field == SlotField.Amount);
			party.OpenSlot(amount, AbilitySentenceCapture.Chip(app, amount.Text));
			TMP_InputField own = app.GetComponentsInChildren<TMP_InputField>().FirstOrDefault(f => f.name == "Own amount");
			if (own != null)
			{
				own.text = 10.ToString(System.Globalization.CultureInfo.InvariantCulture);
			}
			yield return Settle(0.3f);
			AbilitySentenceCapture.Step(own != null && party.OpenPopover != null, "How much takes a number of one's own", failures);
			yield return StudioCapture.Shot(folder, "ab04-own-amount", r => failures(r ? 0 : 1));
			party.PickAmount(amount, AbilityAmount.Flat(10));
			party.Editor.SetName("Bottle Party Deluxe");
			yield return AbilitySentenceCapture.Played(party);
			AbilitySentenceCapture.Step(party.Editor.CanUndo && app.GetComponentsInChildren<TextMeshProUGUI>().Any(t => t.text == StudioText.Get("ability_screen.sentence.heading", ("name", "Bottle Party Deluxe"))), "a rename shows in the heading at once, with Undo ready", failures);
			yield return StudioCapture.Shot(folder, "ab05-renamed-unsaved", r => failures(r ? 0 : 1));
			party.Save();
			yield return Settle(0.3f);
			AbilitySentenceScreen bonk = AbilitySentenceScreen.Open(app, mod.Root, "bottle_bonk", AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			yield return AbilitySentenceCapture.Until(() => bonk.Editor != null && bonk.Live != null, r => ok = r);
			yield return AbilitySentenceCapture.Played(bonk);
			bonk.AskDelete();
			yield return Settle(0.3f);
			AbilitySentenceCapture.Step(app.Dialog is ConfirmDialog, "Delete asks first", failures);
			yield return StudioCapture.Shot(folder, "ab06-delete-ask", r => failures(r ? 0 : 1));
			app.CloseDialog();
			string copied = AbilityCopy.Make(mod.Root, AbilityFiles.Load(mod.Root, "bottle_bash"), "Bottle Bash", mod.Id, null, gerald, id => false, AbilityEditor.ProgramLanguage);
			AbilitySentenceScreen copy = AbilitySentenceScreen.Open(app, mod.Root, copied, AbilityCaster.Gerald, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			yield return AbilitySentenceCapture.Until(() => copy.Editor != null && copy.Live != null, r => ok = r);
			AbilitySentenceCapture.PickExtra(copy, ExtraField.Cooldown, 3);
			yield return AbilitySentenceCapture.Played(copy);
			copy.AskResetAll();
			yield return Settle(0.3f);
			AbilitySentenceCapture.Step(app.Dialog is ConfirmDialog, "Reset all asks first", failures);
			yield return StudioCapture.Shot(folder, "ab07-reset-all-ask", r => failures(r ? 0 : 1));
			app.CloseDialog();
			WorkbenchSession asra = WorkbenchSession.New(mod.Root, "Tinker Asra", CharacterKind.Hero, ContentCharacterSource.Game);
			AbilitySentenceScreen tried = AbilitySentenceScreen.Open(app, mod.Root, "bottle_toss", asra.CastUnit, id => app.Show(new ModPage(StudioMods.Read(mod.Root))));
			yield return AbilitySentenceCapture.Until(() => tried.Editor != null && tried.Live != null, r => ok = r);
			yield return AbilitySentenceCapture.Played(tried);
			bool named = tried.Editor.Caster.Name == "Tinker Asra" && !app.GetComponentsInChildren<TextMeshProUGUI>().Any(t => t.text.Contains(WorkbenchPreview.IdPrefix));
			AbilitySentenceCapture.Step(named, "opened from a workbench character, it is tried by that character (" + tried.Editor.Caster.Name + ")", failures);
			yield return StudioCapture.Shot(folder, "ab08-workbench-caster", r => failures(r ? 0 : 1));
			asra.Forget();
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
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
