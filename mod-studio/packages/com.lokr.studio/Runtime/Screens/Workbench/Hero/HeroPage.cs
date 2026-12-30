using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A hero's own section, opened from the workbench (its Portraits, roster, story button): across the top back to the workbench, the hero's name, what is left to look at and Save; on the left its portraits in every place the game shows it (HeroPortraitsPanel), on the right its roster place, challenge skills, recruit offer, name and story in the language written on every screen (its Writing in at the top), and how its hero card reads (HeroDetailsPanel). It edits the workbench's own session, so unsaved changes are the same and Save saves the character (its portraits drawn from its body as saved). An enemy has none of it: it says so, with Make it a hero.</summary>
	public sealed class HeroPage : StudioPage, IModPage
	{
		/// <summary>The widest the pill saying what is left to look at gets (the top bar has room for a translation a third longer; longer ends in "…").</summary>
		public const float PillMost = 460f;

		/// <summary>The width of the right column (roster, recruiting, text).</summary>
		public const float RightWidth = 540f;

		private readonly WorkbenchSession session;

		private StudioApp app;

		private RectTransform root;

		private RectTransform top;

		private RectTransform left;

		private RectTransform right;

		private NameLine status;

		private ThemedButton saveButton;

		/// <summary>Whether Save was clicked and its save is still to run (once its words are drawn, StudioFrames.AfterDrawn): Save says Saving… and is greyed.</summary>
		private bool saving;

		private ThemedButton pending;

		private TextMeshProUGUI title;

		/// <summary>The section for a workbench's session.</summary>
		public HeroPage(WorkbenchSession session)
		{
			this.session = session;
		}

		/// <summary>The session it edits.</summary>
		public WorkbenchSession Session => session;

		/// <summary>The portraits panel, once laid out.</summary>
		public HeroPortraitsPanel Portraits { get; private set; }

		/// <summary>The line under the top saying whether the character is saved (only its name shortened when the line is short of room), once laid out.</summary>
		public NameLine Status => status;

		/// <summary>The roster, recruiting and text panel, once laid out.</summary>
		public HeroDetailsPanel Details { get; private set; }

		/// <summary>What the window's bar says it is.</summary>
		public override string Title => StudioText.Get("hero.title", ("name", WorkbenchPage.NameOf(session)));

		/// <summary>The character's mod's folder (Report a bug offers its files from here, as from the workbench).</summary>
		public string ModRoot => session.ModRoot;

		/// <summary>Lays the section out over the page and its margins.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			root = Ui.Stretch(Ui.Node("Hero", page), 24f - StudioApp.PageMargin, -10f, 24f - StudioApp.PageMargin, -18f);
			VerticalLayoutGroup column = root.gameObject.AddComponent<VerticalLayoutGroup>();
			column.spacing = 8f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			RectTransform built = root;
			session.Changed -= OnChanged;
			session.Changed += OnChanged;
			root.gameObject.AddComponent<WorkbenchHook>().Gone = () =>
			{
				if (root == built)
				{
					session.Changed -= OnChanged;
				}
				Portraits?.Close();
			};
			top = Ui.Row(root, 10f, null, "Top").GetComponent<RectTransform>();
			Ui.Size(top, height: 54f);
			FillTop();
			HorizontalLayoutGroup statusRow = Ui.Row(root, 12f, Ui.Pad(4, 0, 0, 0), "Status");
			Ui.Size(statusRow, height: WorkbenchPage.StatusHeight);
			status = NameLine.Make(statusRow.transform, WorkbenchUi.NoteSize, false, "onBackgroundMuted", "Status line");
			Ui.Size(status, flexibleWidth: 1f).minWidth = 0f;
			HorizontalLayoutGroup middle = Ui.Row(root, 12f, null, "Middle");
			middle.childForceExpandHeight = true;
			middle.childAlignment = TextAnchor.UpperLeft;
			Ui.Size(middle, flexibleHeight: 1f);
			left = Ui.Node("Left", middle.transform);
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f);
			right = Ui.Node("Right", middle.transform);
			Ui.Size(right, RightWidth, flexibleHeight: 1f).minWidth = RightWidth;
			if (session.Draft.Kind != CharacterKind.Hero)
			{
				NotAHero();
				UpdateStatus();
				return;
			}
			Portraits = new HeroPortraitsPanel(session, app);
			Portraits.Build(left);
			Details = new HeroDetailsPanel(session, app, () => Portraits?.Picture(PortraitPlace.Mini));
			Details.Build(right);
			UpdateTop();
			UpdateStatus();
		}

		private void FillTop()
		{
			HorizontalLayoutGroup row = top.GetComponent<HorizontalLayoutGroup>();
			row.childAlignment = TextAnchor.MiddleLeft;
			row.spacing = 8f;
			ThemedButton back = UiAnchors.Register("page.back", WorkbenchUi.Small(top, "", Back, ButtonKind.Plain, 50f, 50f));
			back.name = "Back";
			Image arrow = Ui.Image(back.transform, "arrow_left", StudioTheme.Current.ColorOf("text"), "Arrow");
			arrow.raycastTarget = false;
			Ui.Stretch(arrow.rectTransform, 13f, 12f, 13f, 14f);
			title = Ui.Text(top, WorkbenchPage.NameOf(session), 26f, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			ThemedButton writingIn = WritingSwitch.Build(top, app, session.ModRoot, 50f);
			writingIn.gameObject.SetActive(session.Draft.Kind == CharacterKind.Hero);
			pending = WorkbenchUi.Small(top, "", () => Details?.ScrollTo("Checks"), ButtonKind.Plain, 120f, 50f);
			pending.name = "Problems pill";
			pending.label.overflowMode = TextOverflowModes.Ellipsis;
			saveButton = UiAnchors.Register("hero.save", WorkbenchUi.Small(top, StudioText.Get("workbench.save"), Save, ButtonKind.Primary, 110f, 50f));
			saveButton.name = "Save";
			LayoutElement saveSize = saveButton.GetComponent<LayoutElement>();
			saveSize.preferredWidth = WorkbenchPage.SaveWidth(saveButton);
			saveSize.minWidth = saveSize.preferredWidth;
			Ui.WhyDisabled(saveButton, () => StudioText.Get("common.nothing_to_save"));
			UpdateTop();
		}

		private void UpdateTop()
		{
			if (saveButton == null)
			{
				return;
			}
			title.text = WorkbenchPage.NameOf(session);
			saveButton.interactable = session.Unsaved && !saving;
			saveButton.label.text = saving ? StudioText.Get("workbench.saving") : session.Unsaved ? StudioText.Get("workbench.save") : StudioText.Get("workbench.saved");
			WorkbenchPage.Face(saveButton, session.Unsaved || saving ? ButtonKind.Primary : ButtonKind.Plain);
			List<CharacterProblem> problems = HeroDetailsPanel.Problems(session);
			int count = problems.Count;
			pending.label.text = count == 0 ? StudioText.Get("hero.pill.none") : StudioText.Plural("hero.pill.count", count);
			bool errors = problems.Any(p => p.Severity == ProblemSeverity.Error);
			pending.labelColor = StudioTheme.Current.ColorOf(errors ? "error" : count > 0 ? "text" : "ok");
			pending.label.color = pending.labelColor;
			LayoutElement size = pending.GetComponent<LayoutElement>();
			float wide = Mathf.Min(PillMost, Mathf.Max(120f, pending.label.preferredWidth + 26f));
			size.preferredWidth = wide;
			size.minWidth = wide;
			pending.gameObject.SetActive(Portraits != null);
		}

		/// <summary>The status line: why its art saved couldn't be read in or its fight portraits fitted, in red, while that holds (ArtProblem); else whether it is saved.</summary>
		private void UpdateStatus()
		{
			if (status == null)
			{
				return;
			}
			status.Tint(StudioTheme.Current.ColorOf(session.ArtProblem != null ? "error" : "onBackgroundMuted"));
			if (session.ArtProblem != null)
			{
				status.Show(session.ArtProblem);
				return;
			}
			if (!session.Draft.Saved)
			{
				status.Show(StudioText.Get("workbench.status.new", ("id", NameLine.Marker)), session.Draft.Id);
				return;
			}
			string name = WorkbenchPage.NameOf(session);
			status.Show(session.Unsaved ? StudioText.Get("workbench.status.changed", ("name", NameLine.Marker)) : StudioText.Get("workbench.status.saved", ("name", NameLine.Marker)), name);
		}

		/// <summary>An enemy's page: what the section is for, and Make it a hero.</summary>
		private void NotAHero()
		{
			VerticalLayoutGroup panel = WorkbenchUi.Panel(left, Ui.Pad(24, 24, 20, 20), 12f, "Not a hero");
			RectTransform rect = panel.GetComponent<RectTransform>();
			rect.anchorMin = new Vector2(0f, 1f);
			rect.anchorMax = new Vector2(1f, 1f);
			rect.pivot = new Vector2(0.5f, 1f);
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;
			panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			Ui.Text(panel.transform, StudioText.Get("hero.enemy.heading"), 24f, true);
			Ui.Text(panel.transform, StudioText.Get("hero.enemy.text"), WorkbenchUi.RowSize, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(panel.transform, 10f);
			WorkbenchUi.Small(row.transform, StudioText.Get("hero.enemy.make_hero"), () => session.SetKind(CharacterKind.Hero), ButtonKind.Primary, 160f, 46f);
			Ui.Space(row.transform);
		}

		/// <summary>Back to the workbench (the changes stay with the session).</summary>
		public void Back()
		{
			app.Show(new WorkbenchPage(session));
		}

		/// <summary>Saves the character (its portraits drawn from its body) and says how it went: by its name, as the workbench does ("Quentin Quickrename is saved"), or why it couldn't. Save says Saving… and is greyed at once, the save (about a second, the mod read again) running once that is drawn (StudioFrames.AfterDrawn; at once outside Play mode).</summary>
		public void Save()
		{
			if (saving)
			{
				return;
			}
			saving = true;
			UpdateTop();
			StudioFrames.AfterDrawn(app, () =>
			{
				saving = false;
				string why = session.Save();
				UpdateTop();
				if (status != null && why != null)
				{
					status.Show(StudioText.Get("workbench.save.failed", ("why", why)));
				}
				else
				{
					UpdateStatus();
				}
			});
		}

		private void OnChanged(WorkbenchChange change)
		{
			if (root == null)
			{
				return;
			}
			if (change == WorkbenchChange.Kind && (session.Draft.Kind == CharacterKind.Hero) != (Portraits != null))
			{
				app.Show(new HeroPage(session));
				return;
			}
			switch (change)
			{
				case WorkbenchChange.Body:
				case WorkbenchChange.Art:
				case WorkbenchChange.Saved:
					Portraits?.BodyChanged();
					Details?.Refresh();
					break;
				case WorkbenchChange.Name:
				case WorkbenchChange.Kind:
					Portraits?.LookChanged();
					Details?.Refresh();
					break;
				case WorkbenchChange.Fields:
					Details?.Refresh();
					break;
			}
			UpdateTop();
			UpdateStatus();
		}
	}
}
