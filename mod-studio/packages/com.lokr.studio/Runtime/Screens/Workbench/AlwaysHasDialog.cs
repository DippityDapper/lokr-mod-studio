using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>What a hero always has (its traits: abilities that are always on, never cast, working by themselves in every fight): each with its icon, its name and Take out, and Add one, which offers only abilities that are always on and not had yet, each by its name and where it comes from (its id found by the search, not shown). The game lists those with an icon under Traits on its hero screen; they can never be a level's choice.</summary>
	public sealed class AlwaysHasDialog : StudioPage
	{
		private readonly WorkbenchSession session;

		private float scrolledTo = 1f;

		/// <summary>The dialog for a hero on the workbench.</summary>
		public AlwaysHasDialog(WorkbenchSession session)
		{
			this.session = session;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("workbench.always.title");

		/// <summary>The rows' list, which scrolls when the dialog would be taller than the window (DialogPlace gives the list up to that height).</summary>
		public ScrollRect List { get; private set; }

		/// <summary>Lays out what it is for, a row per ability it always has (in a list as tall as they are, scrolling when the window is shorter: DialogPlace), then Add one and Close, always in the window.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("workbench.always.title"), 32f, true);
			Ui.Text(panel, StudioText.Get("workbench.always.text"), Ui.BodySize, false, "text");
			List<string> traits = session.Draft.Traits.ToList();
			if (traits.Count == 0)
			{
				Ui.Text(panel, StudioText.Get("workbench.always.none"), WorkbenchUi.RowSize, false, "muted");
			}
			else
			{
				List = Ui.List(panel, out RectTransform rows, 10f);
				List.name = "Always has list";
				for (int i = 0; i < traits.Count; i++)
				{
					Row(rows, app, i, traits[i]);
				}
				LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
				LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
				Ui.Size(List, height: Mathf.Max(LayoutUtility.GetPreferredHeight(rows), 60f));
				ScrollWhenLaidOut.To(List, scrolledTo);
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Button(buttons.transform, StudioText.Get("workbench.always.add"), () => Add(app), ButtonKind.Primary, 220f).name = "Add always on";
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 150f);
		}

		private void Row(RectTransform panel, StudioApp app, int index, string abilityId)
		{
			HorizontalLayoutGroup row = Ui.Row(panel, 12f, null, "Always has " + abilityId);
			row.childAlignment = TextAnchor.MiddleLeft;
			CatalogueAbility known = session.Content?.Catalogue.Ability(abilityId);
			Sprite icon = WorkbenchIcons.Ability(known?.icon);
			Image picture = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			picture.transform.SetParent(row.transform, false);
			picture.sprite = icon;
			picture.color = icon == null ? new Color(1f, 1f, 1f, 0f) : Color.white;
			picture.preserveAspect = true;
			picture.raycastTarget = false;
			LayoutElement size = Ui.Size(picture, 40f, 40f);
			size.minWidth = 40f;
			size.minHeight = 40f;
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, WorkbenchAbilities.Name(session.Content, abilityId), WorkbenchUi.RowSize, true, "text");
			string note = known == null ? StudioText.Get("workbench.abilities.unknown") : !AlwaysOn(abilityId) ? StudioText.Get("workbench.always.not_always_on") : string.IsNullOrEmpty(known.icon) ? StudioText.Get("workbench.always.no_icon") : StudioText.Get("workbench.always.shown");
			TextMeshProUGUI said = Ui.Text(words.transform, note, WorkbenchUi.NoteSize, false, known == null || !AlwaysOn(abilityId) ? "error" : "muted");
			said.enableWordWrapping = true;
			foreach (CharacterProblem lacking in session.AnimationProblems(abilityId))
			{
				Ui.Text(words.transform, StudioText.Sentence(CharacterWords.Problem(lacking)), WorkbenchUi.NoteSize, false, "error").gameObject.name = "Animations missing";
			}
			foreach (CharacterProblem lasting in session.Problems().Where(p => p.Code == CharacterProblems.UntargetableForGood && p["ability"] == abilityId))
			{
				TextMeshProUGUI fight = Ui.Text(words.transform, StudioText.Sentence(CharacterWords.Problem(lasting)), WorkbenchUi.NoteSize, false, "error");
				fight.gameObject.name = "In a fight";
				fight.enableWordWrapping = true;
			}
			WorkbenchUi.Small(row.transform, StudioText.Get("workbench.abilities.take_out"), () =>
			{
				float at = List != null ? List.verticalNormalizedPosition : 1f;
				session.SetTrait(index, null);
				app.ShowDialog(new AlwaysHasDialog(session) { scrolledTo = at });
			}, ButtonKind.Plain, 110f, 40f).name = "Take out " + abilityId;
		}

		private bool AlwaysOn(string abilityId)
		{
			return CharacterMoves.Passive(session.BehaviorOf(abilityId));
		}

		private void Add(StudioApp app)
		{
			if (session.Content == null)
			{
				return;
			}
			List<PickerItem> offered = CataloguePicker.Abilities(session.Content, CataloguePicker.AlwaysOnOnly).Where(i => !session.Draft.Traits.Contains(i.Id)).ToList();
			foreach (PickerItem item in offered)
			{
				string mod = session.Content.Catalogue.Ability(item.Id)?.mod;
				item.Detail = mod != null ? StudioText.Get("workbench.always.pick_from_mod", ("mod", session.Content.Catalogue.ModName(mod))) : StudioText.Get("workbench.always.pick_from_game");
			}
			app.ShowDialog(new CataloguePicker(StudioText.Get("workbench.always.pick_title"), StudioText.Get("workbench.always.pick_intro"), offered, item =>
			{
				if (!session.Draft.Traits.Contains(item.Id))
				{
					session.SetTrait(session.Draft.Traits.Count, item.Id);
				}
				app.ShowDialog(new AlwaysHasDialog(session) { scrolledTo = 0f });
			}));
		}
	}

	/// <summary>The abilities strip's button for what a hero always has (AlwaysHasDialog), with how many.</summary>
	public static class AlwaysHasButton
	{
		/// <summary>Adds the button under a parent for a hero (nothing for an enemy, whose abilities are cards).</summary>
		public static ThemedButton Add(Transform parent, StudioApp app, WorkbenchSession session)
		{
			if (session == null || session.Draft.Kind != CharacterKind.Hero)
			{
				return null;
			}
			ThemedButton button = WorkbenchUi.Small(parent, StudioText.Get("workbench.always.button", ("count", session.Draft.Traits.Count)), () => app.ShowDialog(new AlwaysHasDialog(session)), ButtonKind.Plain, 64f, 34f);
			button.gameObject.name = "Always has";
			button.label.fontSize = 16f;
			button.label.enableWordWrapping = false;
			button.label.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement size = button.GetComponent<LayoutElement>();
			size.preferredWidth = button.label.preferredWidth + 26f;
			size.minWidth = Mathf.Min(size.preferredWidth, 100f);
			return button;
		}
	}
}
