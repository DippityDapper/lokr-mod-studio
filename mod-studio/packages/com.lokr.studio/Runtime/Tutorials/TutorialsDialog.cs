using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The Tutorials menu (the bar's Tutorials button): what the tutorials are and how they behave, then every group (getting started, characters, abilities, effects, testing, sharing) with its tutorials, each with its summary, how far the modder got (steps done, skipped ones not counted; finished with a tick; running now), where its written version is for reading outside the program, and Start or Continue, and Start again once started (only that once finished); a group with none yet says they come as its features are finished.</summary>
	public sealed class TutorialsDialog : StudioPage
	{
		/// <summary>The list's height, in canvas units.</summary>
		public const float ListHeight = 540f;

		/// <summary>The dialog's width, in canvas units (wider than a dialog's usual, for the summaries).</summary>
		public const float Width = 860f;

		/// <summary>The width of each tutorial's buttons, the same on every row (a longer label widens its own), in canvas units.</summary>
		public const float ButtonsWidth = 200f;

		/// <summary>The menu's list kept where it was scrolled to while the program runs: opened again (after a tutorial started from far down it, or finished), it shows the same tutorials.</summary>
		public static readonly KeptScrolls Scrolls = new KeptScrolls();

		/// <summary>The name the menu's list is kept by (KeptScrolls).</summary>
		public const string ListScroll = "tutorials";

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("tutorials.menu.title");

		/// <summary>Lays out the heading with Close, the intro and the groups' list.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			panel.sizeDelta = new Vector2(Width, panel.sizeDelta.y);
			HorizontalLayoutGroup head = Ui.Row(panel, 12f);
			TextMeshProUGUI heading = Ui.Text(head.transform, StudioText.Get("tutorials.menu.title"), 34f, true);
			Ui.Size(heading, flexibleWidth: 1f);
			Ui.Button(head.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 150f);
			Ui.Text(panel, StudioText.Get("tutorials.menu.intro"), 19f, false, "muted");
			ScrollRect list = UiAnchors.Register("tutorials.list", Ui.List(panel, out RectTransform content, 10f));
			Ui.Size(list, height: ListHeight);
			Scrolls.Keep(ListScroll, list);
			foreach (string group in TutorialLibrary.Groups)
			{
				Ui.Text(content, GroupTitle(group), 26f, true, "text");
				IReadOnlyList<Tutorial> tutorials = TutorialLibrary.In(group);
				if (tutorials.Count == 0)
				{
					Ui.Text(content, StudioText.Get("tutorials.menu.group_empty"), 18f, false, "muted");
					continue;
				}
				foreach (Tutorial tutorial in tutorials)
				{
					Row(content, app, tutorial);
				}
			}
		}

		/// <summary>The least width "Builds on …" keeps beside its button that starts the tutorial before, in canvas units: with less, the button goes under it (in qps at 1080 a long button left it a column a few letters wide).</summary>
		public const float NeedsLeast = 260f;

		private static void Row(RectTransform content, StudioApp app, Tutorial tutorial)
		{
			VerticalLayoutGroup card = Ui.Card(content, Ui.Pad(20, 18, 12, 14), 4f);
			card.gameObject.name = "Tutorial " + tutorial.Id;
			HorizontalLayoutGroup row = Ui.Row(card.transform, 14f);
			row.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup about = Ui.Column(row.transform, 3f);
			Ui.Size(about, flexibleWidth: 1f);
			Ui.Text(about.transform, Tutorials.Words(tutorial.Title), 23f, true, "text");
			Ui.Text(about.transform, Tutorials.Words(tutorial.Summary), 18f, false, "muted");
			TutorialRecord record = TutorialProgress.Of(tutorial.Id);
			bool running = Tutorials.Running == tutorial && !Tutorials.Finished;
			HorizontalLayoutGroup progress = Ui.Row(about.transform, 6f);
			if (record.Finished)
			{
				Image tick = Ui.Image(progress.transform, "icon_check", StudioTheme.Current.ColorOf("ok"), "Tick");
				tick.raycastTarget = false;
				Ui.Size(tick, 20f, 20f);
			}
			string said = running ? StudioText.Get("tutorials.menu.running", ("step", Tutorials.StepIndex + 1), ("count", tutorial.Steps.Count)) : record.Finished ? StudioText.Get("tutorials.menu.finished") : record.Started ? StudioText.Get("tutorials.menu.progress", ("done", Tutorials.DoneCount(tutorial)), ("count", tutorial.Steps.Count)) : StudioText.Plural("tutorials.menu.steps", tutorial.Steps.Count);
			TextMeshProUGUI line = Ui.Text(progress.transform, said, 17f, true, record.Finished ? "ok" : running || record.Started ? "accent" : "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(line, flexibleWidth: 1f);
			if (!string.IsNullOrEmpty(tutorial.Written))
			{
				HorizontalLayoutGroup written = Ui.Row(about.transform, 8f, null, "Written");
				TextMeshProUGUI where = Ui.Text(written.transform, StudioText.Get("tutorials.menu.written", ("path", tutorial.Written)), 16f, false, "muted", TextAlignmentOptions.MidlineLeft);
				Ui.Size(where, flexibleWidth: 1f);
				if (TutorialFiles.Find(tutorial.Written) != null)
				{
					string page = tutorial.Written;
					WorkbenchUi.Small(written.transform, StudioText.Get("tutorials.menu.open_written"), () => TutorialFiles.Open(page), ButtonKind.Plain, 90f, 34f).name = "Open the written page";
				}
			}
			List<Tutorial> needed = record.Started || record.Finished ? new List<Tutorial>() : Tutorials.NeedsLeft(tutorial);
			if (needed.Count > 0)
			{
				SideOrUnder first = SideOrUnder.Make(about.transform, 8f, 6f, "Needs");
				first.childAlignment = TextAnchor.MiddleLeft;
				first.leadWidth = NeedsLeast;
				TextMeshProUGUI builds = Ui.Text(first.transform, StudioText.Get("tutorials.menu.needs", ("tutorials", Tutorials.TitlesOf(needed))), 16f, false, "accent", TextAlignmentOptions.MidlineLeft);
				builds.richText = true;
				Ui.Size(builds, flexibleWidth: 1f).minWidth = 0f;
				Tutorial before = needed[0];
				WorkbenchUi.Small(first.transform, StudioText.Get("tutorials.menu.start_needed", ("tutorial", Tutorials.Words(before.Title))), () =>
				{
					app.CloseDialog();
					Tutorials.Start(before);
				}, ButtonKind.Plain, 120f, 34f).name = "Start the one before";
			}
			VerticalLayoutGroup buttons = Ui.Column(row.transform, 6f);
			Tutorial chosen = tutorial;
			if (!record.Finished)
			{
				string go = running ? StudioText.Get("tutorials.menu.show") : record.Started ? StudioText.Get("tutorials.menu.continue") : StudioText.Get("tutorials.menu.start");
				Ui.Button(buttons.transform, go, () =>
				{
					app.CloseDialog();
					if (Tutorials.Running == chosen && !Tutorials.Finished)
					{
						Tutorials.Hide(false);
						return;
					}
					Tutorials.Start(chosen);
				}, ButtonKind.Primary, ButtonsWidth);
			}
			if (record.Started)
			{
				Ui.Button(buttons.transform, StudioText.Get("tutorials.menu.again"), () =>
				{
					app.CloseDialog();
					Tutorials.Start(chosen, true);
				}, record.Finished ? ButtonKind.Primary : ButtonKind.Plain, ButtonsWidth);
			}
			float widest = buttons.transform.Cast<Transform>().Select(b => b.GetComponent<LayoutElement>()).Where(e => e != null).Select(e => e.minWidth).DefaultIfEmpty(ButtonsWidth).Max();
			LayoutElement column = Ui.Size(buttons, Mathf.Max(ButtonsWidth, widest));
			column.minWidth = Mathf.Max(ButtonsWidth, widest);
		}

		/// <summary>A group's title in the language in use.</summary>
		public static string GroupTitle(string group)
		{
			switch (group)
			{
				case "getting_started":
					return StudioText.Get("tutorials.group.getting_started");
				case "characters":
					return StudioText.Get("tutorials.group.characters");
				case "abilities":
					return StudioText.Get("tutorials.group.abilities");
				case "effects":
					return StudioText.Get("tutorials.group.effects");
				case "adventures":
					return StudioText.Get("tutorials.group.adventures");
				case "testing":
					return StudioText.Get("tutorials.group.testing");
				default:
					return StudioText.Get("tutorials.group.sharing");
			}
		}
	}
}
