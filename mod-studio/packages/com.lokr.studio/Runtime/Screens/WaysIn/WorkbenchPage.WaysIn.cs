using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The workbench page's part for the other ways in (WorkbenchWaysIn lays them out): the hook Build calls with its status line, the sections the guide folds and highlights, what the stage saw of the body's animations, and a card's Change opening the library of abilities (AbilityLibraryPage).</summary>
	public sealed partial class WorkbenchPage
	{
		private WorkbenchWaysIn waysIn;

		/// <summary>The other ways in on the workbench (the Guide me toggle, what's different from the start, the guide's strip), or null before it is laid out.</summary>
		public WorkbenchWaysIn WaysIn => waysIn;

		/// <summary>Lays out the other ways in, after the rest of the page (Build calls it with the status line).</summary>
		private void BuildWaysIn(Transform status)
		{
			waysIn = WorkbenchWaysIn.Build(this, app, session, root, status);
		}

		/// <summary>The app the page is shown in.</summary>
		internal StudioApp App => app;

		private RectTransform guideColumn;

		private bool guideOnLeft;

		/// <summary>The stats column (the guide's offer lies at its top), or null before the page is laid out.</summary>
		internal RectTransform StatsColumn => right;

		/// <summary>Starts what the stats column shows this many canvas units under its top (0: at its top), leaving room above it for the guide's offer.</summary>
		internal void StatsFrom(float top)
		{
			if (right == null)
			{
				return;
			}
			foreach (RectTransform part in right)
			{
				if (!Mathf.Approximately(part.offsetMax.y, -top) && Mathf.Approximately(part.anchorMax.y, 1f) && Mathf.Approximately(part.anchorMin.y, 0f))
				{
					part.offsetMax = new Vector2(part.offsetMax.x, -top);
				}
			}
		}

		/// <summary>The row of the body panel, the stage and the stats, where the guide's column stands while it guides.</summary>
		internal RectTransform MiddleRow => middle;

		/// <summary>Puts the guide's column in the row of the body, stage and stats, on the left in place of the body panel or on the right in place of the stats (the section it stands in for hidden while it shows, its step having folded it); the columns shown as they are when it doesn't show.</summary>
		internal void PlaceGuide(RectTransform column, bool onLeft)
		{
			guideColumn = column;
			guideOnLeft = onLeft;
			if (column != null && middle != null)
			{
				if (column.parent != middle)
				{
					column.SetParent(middle, false);
				}
				int at = onLeft ? 0 : middle.childCount - 1;
				if (column.GetSiblingIndex() != at)
				{
					column.SetSiblingIndex(at);
				}
			}
			ShowColumns();
		}

		/// <summary>Shows the side columns as the stage's size and the guide ask: none with Bigger stage, and not the one the guide's column stands in for.</summary>
		private void ShowColumns()
		{
			bool guide = guideColumn != null && guideColumn.gameObject.activeSelf;
			if (left != null)
			{
				left.gameObject.SetActive(!WideStage && !(guide && guideOnLeft));
			}
			if (right != null)
			{
				right.gameObject.SetActive(!WideStage && !(guide && !guideOnLeft));
			}
		}

		/// <summary>The part of the page a guide step is about: the body panel (body, animations), the stats panel, the abilities strip, the stage (Try it); null for the steps the guide's own strip holds (portraits, story).</summary>
		internal RectTransform SectionOf(GuideStep step)
		{
			switch (step)
			{
				case GuideStep.Body:
				case GuideStep.Animations:
					return left;
				case GuideStep.Stats:
					return right;
				case GuideStep.Abilities:
					return bottom;
				case GuideStep.TryIt:
					return view != null && view.transform.parent != null ? view.transform.parent.parent as RectTransform : null;
				default:
					return null;
			}
		}

		/// <summary>Whether the body panel, the stats and the abilities are folded now.</summary>
		public (bool body, bool stats, bool abilities) Folds => (bodyFolded, statsFolded, abilitiesFolded);

		/// <summary>Folds or opens the body panel, the stats and the abilities, each laid out again when it changed.</summary>
		internal void Fold(bool body, bool stats, bool abilities)
		{
			bool bodyChanged = bodyFolded != body;
			bool statsChanged = statsFolded != stats;
			bool abilitiesChanged = abilitiesFolded != abilities;
			bodyFolded = body;
			statsFolded = stats;
			abilitiesFolded = abilities;
			if (bodyChanged)
			{
				FillBody();
			}
			if (statsChanged || stats && statsLaidForGuide != WorkbenchWaysIn.StepHasControls(session))
			{
				FillStats();
			}
			if (abilitiesChanged)
			{
				FillAbilities();
			}
		}

		/// <summary>Says something under the stage.</summary>
		internal void Say(string text)
		{
			ShowCaption(text);
		}

		/// <summary>Says under the stage what an undo put back, forgetting what happened before it (no longer true).</summary>
		internal void Undone(string text)
		{
			session.Happened = null;
			ShowCaption(text);
		}

		/// <summary>Shows the character's name in the top bar's field again (changed elsewhere: the guide's story step).</summary>
		internal void ShowName(string name)
		{
			TMP_InputField field = top != null ? top.GetComponentInChildren<TMP_InputField>() : null;
			if (field != null && field.text != name)
			{
				field.SetTextWithoutNotify(name);
			}
		}

		/// <summary>How many of the animations every body needs (CharacterGuide.Needed) the character's body lacks, as the stage drew it; null before the stage has drawn it.</summary>
		internal int? MissingAnimations()
		{
			if (view == null || view.Character == null)
			{
				return null;
			}
			return CharacterGuide.MissingOf(view.Character.Animations.Select(a => (a.name, a.kind == StageAnimationKinds.Missing)));
		}

		/// <summary>A card's Change: the library of the game's and the mod's abilities, to put another in the slot as it is or a copy of one (made in the mod and opened on the sentence screen to change it).</summary>
		private void ChangeAbility(WorkbenchSlot slot)
		{
			if (slot == null || session.Content == null)
			{
				return;
			}
			WorkbenchPage page = this;
			string caster = session.Draft.Saved ? session.Shown.UnitId : null;
			app.Show(new AbilityLibraryPage(session.ModRoot, caster, slot.Ability, () => app.Show(new WorkbenchPage(session)), used =>
			{
				WorkbenchPage shown = new WorkbenchPage(session);
				app.Show(shown);
				shown.PutInSlot(slot, used);
				shown.pickedSlot = new WorkbenchSlot { Kind = slot.Kind, Level = slot.Level, Index = slot.Index, Ability = used };
				shown.FillAbilities();
				shown.FillPicked();
				shown.TryIt(used);
			}, copied =>
			{
				session.Ready();
				PutInSlot(slot, copied);
				if (AbilityEditing.Available)
				{
					page.EditAbility(copied, new WorkbenchSlot { Kind = slot.Kind, Level = slot.Level, Index = slot.Index, Ability = copied });
				}
				else
				{
					app.Show(new WorkbenchPage(session));
				}
			}));
		}

		/// <summary>Puts an ability in a card's slot (the basic attack, a level pick or one of an enemy's abilities); one that is always on, which the game can't cast as a basic attack or offer as a level's choice, goes with what a hero always has instead (an enemy's: left out), and says so.</summary>
		private void PutInSlot(WorkbenchSlot slot, string abilityId)
		{
			if (string.IsNullOrEmpty(abilityId))
			{
				return;
			}
			if ((slot.Kind == WorkbenchSlotKind.Basic || slot.Kind == WorkbenchSlotKind.Pick) && session.AlwaysOn(abilityId))
			{
				string name = WorkbenchAbilities.Name(session.Content, abilityId);
				if (session.Draft.Kind == CharacterKind.Hero && !session.Draft.Traits.Contains(abilityId))
				{
					session.SetTrait(session.Draft.Traits.Count, abilityId);
					session.Happened = StudioText.Get("workbench.abilities.went_always", ("ability", name));
				}
				else
				{
					session.Happened = StudioText.Get("workbench.abilities.not_a_choice", ("ability", name));
				}
				return;
			}
			switch (slot.Kind)
			{
				case WorkbenchSlotKind.Basic:
					session.SetBasicAttack(abilityId);
					break;
				case WorkbenchSlotKind.Pick:
					session.SetPick(slot.Level, slot.Index, abilityId);
					break;
				default:
					session.SetTrait(slot.Index, abilityId);
					break;
			}
			session.Picked = abilityId;
		}
	}
}
