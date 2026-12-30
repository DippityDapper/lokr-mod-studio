using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The ability screen's Tried by (fix24): beside the note saying who tries the ability, a picker of who else can (TriedBy.Choices: the mod's own characters first, the workbench character the screen was opened from before all, then the game's heroes and its enemies, with their portraits and a search); picking one redraws the stage with that body where the caster stood (its animations, cast point, rig and stats), and the sentence, the look's choices, the checks and the skill card follow, the ability's unsaved changes and Undo kept; remembered for the ability (TriedBy.Remember) and used again when it is opened, unless a workbench character opens it; with none remembered, the mod's character that has it tries it (TriedBy.Having), else Gerald.</summary>
	public sealed partial class AbilitySentenceScreen
	{
		private ThemedButton triedByButton;

		/// <summary>Who can try the ability, in the picker's order (TriedBy.Choices), the workbench character the screen was opened from first.</summary>
		public List<TriedByChoice> TriedByChoices()
		{
			return live == null ? new List<TriedByChoice>() : TriedBy.Choices(live.Content, modRoot, openedFrom);
		}

		/// <summary>Who tries the ability now, as a choice (its unit, and its workbench character when it is one).</summary>
		public TriedByChoice TriedNow => editor == null ? null : new TriedByChoice { Unit = editor.Caster.UnitId, Session = character, Name = editor.Caster.Name };

		/// <summary>Opens the Tried by picker: who can try the ability (TriedByChoices) under their groups' headings, each with its portrait, where it comes from and which tries it now; a click has it try the ability (UseCaster).</summary>
		public void PickCaster()
		{
			if (editor == null || live == null || app == null)
			{
				return;
			}
			ClosePopover();
			List<TriedByChoice> choices = TriedByChoices();
			TriedByChoice now = TriedNow;
			List<PickerItem> items = choices.Select(c => new PickerItem
			{
				Id = c.Unit,
				Name = c.Name,
				Detail = TriesNow(c, now) ? StudioText.Get("ability_screen.tried_by.now", ("detail", c.Detail)) : c.Detail,
				Group = TriedBy.Heading(c.Group),
				Portrait = PortraitOf(c),
				Also = string.Join(" ", new[] { c.Character, c.Saved }.Where(a => !string.IsNullOrEmpty(a)))
			}).ToList();
			CataloguePicker picker = new CataloguePicker(StudioText.Get("ability_screen.tried_by.title"), StudioText.Get("ability_screen.tried_by.intro"), items, item =>
			{
				int at = items.IndexOf(item);
				if (at >= 0)
				{
					UseCaster(choices[at]);
				}
			}).WithPortraits(live.Content);
			app.ShowDialog(picker);
		}

		/// <summary>Whether a choice's row is marked as trying it now: the same character (TriedByChoice.Same), or the workbench character whose saved unit tries it.</summary>
		private static bool TriesNow(TriedByChoice choice, TriedByChoice now)
		{
			return choice.Same(now) || now != null && now.Session == null && choice.Session != null && !string.IsNullOrEmpty(choice.Saved) && choice.Saved == now.Unit;
		}

		/// <summary>The unit whose portrait a choice's row shows, in the stage's content: a workbench character's stand-in while its unsaved unit is the one read, else its saved unit; null when the content has neither.</summary>
		private string PortraitOf(TriedByChoice choice)
		{
			string unit = choice.Session == null || choice.Session == loadedFor ? choice.Unit : choice.Saved;
			return !string.IsNullOrEmpty(unit) && live.Content.HasUnit(unit) ? unit : null;
		}

		/// <summary>Has another character try the ability (picked in Tried by): its workbench character's unsaved unit read first, its body drawn where the caster stood (the other units and the aim as they were), the sentence, the look's choices, the checks and the card laid out again for it, played again with Play after every change on (once its body has drawn), the side list kept where it was and on Tried by, the draft, its unsaved changes and Undo kept; remembered for the ability (a new one once it is first saved).</summary>
		public void UseCaster(TriedByChoice choice)
		{
			if (choice == null || editor == null || live == null)
			{
				return;
			}
			ClosePopover();
			if (editor.IsNew)
			{
				unsavedTriedBy = choice;
			}
			else
			{
				TriedBy.Remember(modRoot, editor.Draft.Id, choice);
			}
			if (choice.Same(TriedNow))
			{
				return;
			}
			StopPlaying();
			AbilityCaster caster = CasterOf(choice);
			character = choice.Session;
			asked = null;
			editor.Caster = caster;
			live.UseCaster(caster, editor.Draft);
			Debug.Log("STUDIO_ABILITY_SCREEN tried by " + caster.UnitId + (character != null ? " (" + character.Draft.Id + " on the workbench)" : "") + ": " + editor.Draft.Id);
			shownLines = null;
			bool wait = replay && live.Stage != null;
			Recast(replay && !wait);
			firstPlay = wait;
			firstPlayFrom = -1;
			if (app != null && app.Page == this)
			{
				app.Show(this);
				if (triedByButton != null)
				{
					entryToShow = (RectTransform)triedByButton.transform;
				}
			}
		}

		private TriedByChoice unsavedTriedBy;

		/// <summary>Remembers who was picked to try a new ability once it is first saved, under the id it was saved as (an ability never saved isn't remembered).</summary>
		private void RememberSaved(string id)
		{
			if (unsavedTriedBy != null && !string.IsNullOrEmpty(id))
			{
				TriedBy.Remember(modRoot, id, unsavedTriedBy);
			}
			unsavedTriedBy = null;
		}

		/// <summary>The caster a choice stands for in the stage's content (a workbench character's unsaved unit read first, when another one's was), named as the workbench names it; Gerald when the content has none of its unit.</summary>
		private AbilityCaster CasterOf(TriedByChoice choice)
		{
			if (choice.Session != null && choice.Session != loadedFor)
			{
				live.UseCasterFiles(choice.Session.Edits());
				loadedFor = choice.Session;
				live.Update(AbilityFiles.Saved(modRoot, editor.Draft));
			}
			AbilityCaster caster = live.CasterFor(choice.Unit);
			if (choice.Session != null && caster.UnitId == choice.Unit)
			{
				caster.Name = WorkbenchPage.NameOf(choice.Session);
			}
			return caster;
		}

		/// <summary>Another ability opened on a screen no workbench character opened: who was picked to try it (TriedBy.Remembered), else the mod's character that has it (TriedBy.Having), tries it, on a board of its own (its stage set up after, UseKeptSetup); else whoever tries the one before.</summary>
		private void UseRemembered()
		{
			unsavedTriedBy = null;
			if (openedFrom != null || live == null || editor == null)
			{
				return;
			}
			TriedByChoice kept = TriedBy.Remembered(modRoot, editor.Draft.Id) ?? (editor.IsNew ? null : TriedBy.Having(modRoot, editor.Draft.Id));
			if (kept == null || kept.Same(TriedNow))
			{
				return;
			}
			AbilityCaster caster = CasterOf(kept);
			character = kept.Session;
			asked = null;
			editor.Caster = caster;
			live.MakeBoard(caster);
		}
	}
}
