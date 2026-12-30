using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench's Words panel, docked over its stats: for an enemy, its name in the language written on every screen (WritingLanguage, picked with the workbench's Writing in), the English beneath, Not translated where it has none and the letters its font lacks, and the words' problems with their fixes; for a hero, the way to its page, where its name, story and recruit lines are written in every language (one place for a hero's text). Its English name is the one typed at the top; changes are the character's, saved with it. It follows the language written as it changes.</summary>
	public static class CharacterWordsPanel
	{
		/// <summary>The panel's kind.</summary>
		public const string Kind = "character_words";

		/// <summary>The language the panel writes in now (the one written on every screen).</summary>
		public static string Writing => WritingLanguage.Current;

		/// <summary>Opens the panel for the workbench's character over its stats column (WorkbenchPage.PanelArea; its root without one), its heading on one line ending in "…", writing in a language (null: the one written now).</summary>
		public static DockedPanel Open(WorkbenchPage page, RectTransform root, StudioApp app, string language = null)
		{
			if (language != null)
			{
				WritingLanguage.Set(language);
			}
			DockedPanel panel = null;
			RectTransform over = page.PanelArea ?? root;
			panel = DockedPanel.Open(over, Kind, StudioText.Get("words.character.title", ("name", WorkbenchPage.NameOf(page.Session))), content => Fill(content, page, app, () => panel), over == root ? DockedPanel.WorkbenchTop(page) : 0f, DockedPanel.WorkbenchWidth);
			panel.Heading.enableWordWrapping = false;
			DockedPanel opened = panel;
			WritingFollower.On(panel.gameObject, () => opened.Refill());
			return panel;
		}

		private static void Fill(RectTransform content, WorkbenchPage page, StudioApp app, System.Func<DockedPanel> panel)
		{
			WorkbenchSession session = page.Session;
			CharacterDraft draft = session.Draft;
			if (draft.Kind == CharacterKind.Hero)
			{
				HeroLink(content, session, app);
				return;
			}
			string writing = WritingLanguage.Current;
			WritingSwitch.Note(content, draft.ModRoot);
			bool english = writing == TextLanguages.English;
			WordsUi.Heading(content, StudioText.Get("words.character.name"));
			if (english)
			{
				Ui.Text(content, string.IsNullOrWhiteSpace(draft.Name.InEnglish) ? StudioText.Get("words.character.no_name") : draft.Name.InEnglish, WordsUi.TextSize, true, "text");
				WordsUi.Note(content, StudioText.Get("words.character.name_at_top"));
				WordsUi.Beneath(content, draft.ModRoot, writing, draft.Name.InEnglish, draft.Name.InEnglish);
			}
			else
			{
				TextBeneath nameBeneath = null;
				TMP_InputField name = Ui.TextField(content, StudioText.Get("words.character.name_hint", ("language", SoundWordsText.Language(writing, draft.ModRoot))), draft.Name[writing] ?? "", text =>
				{
					draft.Name[writing] = string.IsNullOrWhiteSpace(text) ? null : text;
					nameBeneath?.Update(text);
				});
				name.name = "Name";
				name.onEndEdit.AddListener(text => session.Touch(WorkbenchChange.Name));
				nameBeneath = WordsUi.Beneath(content, draft.ModRoot, writing, draft.Name.InEnglish, draft.Name[writing]);
			}
			MoreNames.Build(content, session, writing, () => panel()?.Refill(), WordsUi.TextSize);
			if (draft.Kind == CharacterKind.Hero)
			{
				WordsUi.Heading(content, StudioText.Get("words.character.story"));
				WordsUi.Note(content, StudioText.Get("words.character.story_note"));
				TextBeneath storyBeneath = null;
				TMP_InputField story = WordsUi.TextBox(content, StudioText.Get("words.character.story_hint"), draft.Lore[writing] ?? "", text =>
				{
					draft.Lore[writing] = string.IsNullOrWhiteSpace(text) ? null : text;
					storyBeneath?.Update(text);
				}, 150f);
				story.name = "Story";
				story.onEndEdit.AddListener(text => session.Touch(WorkbenchChange.Name));
				storyBeneath = WordsUi.Beneath(content, draft.ModRoot, writing, draft.Lore.InEnglish, draft.Lore[writing]);
			}
			List<PanelProblem> problems = TextChecks.Of(draft);
			if (problems.Count > 0)
			{
				WordsUi.Heading(content, StudioText.Get("words.checks"));
			}
			foreach (PanelProblem problem in problems)
			{
				PanelProblem fixing = problem;
				WordsUi.Problem(content, problem, fixing.FixValue("language") == writing ? null : (System.Action)(() => WritingLanguage.Set(fixing.FixValue("language") ?? writing)));
			}
		}

		/// <summary>For a hero: its name and story in every language are written in one place, its page (HeroPage: portraits, roster and story, with its recruit lines), so the panel says so and opens it, with the words' problems.</summary>
		private static void HeroLink(RectTransform content, WorkbenchSession session, StudioApp app)
		{
			WordsUi.Heading(content, StudioText.Get("words.character.hero_heading"));
			WordsUi.Note(content, StudioText.Get("words.character.hero_text"));
			ThemedButton open = UiAnchors.Register("words.hero_page", Ui.Button(content, StudioText.Get("workbench.hero_section"), () => app.Show(new HeroPage(session)), ButtonKind.Primary));
			open.name = "Hero section";
			WorkbenchUi.WrapWithin(open, DockedPanel.WorkbenchWidth - 64f);
			List<PanelProblem> problems = TextChecks.Of(session.Draft);
			if (problems.Count > 0)
			{
				WordsUi.Heading(content, StudioText.Get("words.checks"));
			}
			foreach (PanelProblem problem in problems)
			{
				WordsUi.Problem(content, problem, () => app.Show(new HeroPage(session)));
			}
		}
	}
}
