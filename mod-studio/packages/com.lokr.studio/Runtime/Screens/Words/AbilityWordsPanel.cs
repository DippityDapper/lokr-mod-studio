using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The ability screen's Words panel, docked over its card, in the language written on every screen (WritingLanguage, picked with the screen's Writing in, followed as it changes): its name, its description (written for it from the sentence in the program's language, or the modder's own words with value chips putting in {name}, which the game fills for each hero and level) and the tooltip's three more paragraphs, each with the English beneath while another language is written, Not translated where it has none and the letters its font lacks; the game's tooltip shown live as it is typed (the caster's numbers in it, its style tags coloured); and the words' problems with their fixes. Changes are the ability's, saved with it.</summary>
	public static class AbilityWordsPanel
	{
		/// <summary>The panel's kind.</summary>
		public const string Kind = "ability_words";

		/// <summary>The language the panel writes in now (the one written on every screen).</summary>
		public static string Writing => WritingLanguage.Current;

		/// <summary>Opens the panel for the screen's ability over its root, top canvas units below its top, writing in a language (null: the one written now).</summary>
		public static DockedPanel Open(AbilitySentenceScreen screen, RectTransform root, StudioApp app, string language = null, float top = DockedPanel.AbilityPanelTop)
		{
			if (language != null)
			{
				WritingLanguage.Set(language);
			}
			DockedPanel panel = null;
			panel = DockedPanel.Open(root, Kind, StudioText.Get("words.ability.title", ("name", NameOf(screen.Editor, TextLanguages.English))), content => Fill(content, screen, app, () => panel), top, DockedPanel.AbilityWidth);
			DockedPanel opened = panel;
			WritingFollower.On(panel.gameObject, () => opened.Refill());
			return panel;
		}

		/// <summary>An ability's name in a language as its tooltip shows it (else in English, else the new ability's name).</summary>
		public static string NameOf(AbilityEditor editor, string language)
		{
			string name = editor.TextOf(AbilityTextPart.Name, language);
			if (string.IsNullOrWhiteSpace(name))
			{
				name = editor.TextOf(AbilityTextPart.Name, TextLanguages.English);
			}
			if (string.IsNullOrWhiteSpace(name))
			{
				name = editor.Name;
			}
			return string.IsNullOrWhiteSpace(name) ? StudioText.Get("ability_screen.new.name") : name;
		}

		/// <summary>The tooltip's text in a language as the game shows it for the caster: its description and paragraphs (each its English where the language has none), the values filled.</summary>
		public static string Tooltip(AbilityEditor editor, string language)
		{
			string Part(AbilityTextPart part)
			{
				string text = editor.TextOf(part, language);
				return string.IsNullOrWhiteSpace(text) ? editor.TextOf(part, TextLanguages.English) : text;
			}
			Dictionary<string, string> values = editor.Values.Where(v => v.value != null).GroupBy(v => v.name).ToDictionary(g => g.Key, g => g.First().value);
			return TooltipText.Fill(TooltipText.Whole(Part(AbilityTextPart.Description), TooltipText.Paragraphs.Select(Part)), values);
		}

		private static void Fill(RectTransform content, AbilitySentenceScreen screen, StudioApp app, Func<DockedPanel> panel)
		{
			AbilityEditor editor = screen.Editor;
			string writing = WritingLanguage.Current;
			WritingSwitch.Note(content, editor.ModRoot);
			bool english = writing == TextLanguages.English;
			bool program = writing == AbilityEditor.ProgramLanguage;
			TextMeshProUGUI previewName = null;
			TextMeshProUGUI previewText = null;
			Action update = () =>
			{
				if (previewName != null)
				{
					previewName.text = NameOf(editor, writing);
					previewText.text = TooltipText.Styled(Tooltip(editor, writing));
				}
			};
			TMP_InputField target = null;
			TextBeneath descriptionBeneath = null;
			WordsUi.Heading(content, StudioText.Get("words.ability.name"));
			TextBeneath nameBeneath = null;
			TMP_InputField name = Ui.TextField(content, StudioText.Get("words.ability.name_hint", ("language", SoundWordsText.Language(writing, editor.ModRoot))), editor.TextOf(AbilityTextPart.Name, writing) ?? "", text =>
			{
				editor.SetText(AbilityTextPart.Name, writing, text);
				nameBeneath?.Update(text);
				update();
			});
			name.name = "Name";
			nameBeneath = WordsUi.Beneath(content, editor.ModRoot, writing, editor.TextOf(AbilityTextPart.Name, TextLanguages.English), editor.TextOf(AbilityTextPart.Name, writing));
			WordsUi.Heading(content, StudioText.Get("words.ability.description"));
			if (!editor.Advanced && program)
			{
				FlowLayout mode = WordsUi.Chips(content, "Description mode");
				WordsUi.Choice(mode.transform, StudioText.Get("words.ability.written_for_you"), !editor.OwnWords, () =>
				{
					editor.SetOwnWords(false);
					panel()?.Refill();
				}).name = "Written for you";
				WordsUi.Choice(mode.transform, StudioText.Get("words.ability.own_words"), editor.OwnWords, () =>
				{
					editor.SetOwnWords(true);
					panel()?.Refill();
				}).name = "Own words";
			}
			if (!editor.Advanced && program && !editor.OwnWords)
			{
				VerticalLayoutGroup written = WordsUi.Card(content, "Written for you");
				Ui.Text(written.transform, editor.TextOf(AbilityTextPart.Description, writing) ?? "", WordsUi.TextSize, false, "text");
				WordsUi.Note(content, StudioText.Get("words.ability.written_note"));
			}
			else
			{
				TMP_InputField description = WordsUi.TextBox(content, StudioText.Get("words.ability.description_hint"), editor.TextOf(AbilityTextPart.Description, writing) ?? "", text =>
				{
					editor.SetText(AbilityTextPart.Description, writing, text);
					descriptionBeneath?.Update(text);
					update();
				}, 120f);
				description.name = "Description";
				target = description;
				description.onSelect.AddListener(text => target = description);
				Values(content, editor, () => target);
			}
			descriptionBeneath = WordsUi.Beneath(content, editor.ModRoot, writing, editor.TextOf(AbilityTextPart.Description, TextLanguages.English), editor.TextOf(AbilityTextPart.Description, writing));
			WordsUi.Heading(content, StudioText.Get("words.ability.more"));
			WordsUi.Note(content, StudioText.Get("words.ability.more_note"));
			foreach (AbilityTextPart part in TooltipText.Paragraphs)
			{
				AbilityTextPart editing = part;
				Ui.Text(content, ParagraphTitle(part), WordsUi.TextSize, true, "text");
				TextBeneath paragraphBeneath = null;
				TMP_InputField box = WordsUi.TextBox(content, ParagraphHint(part), editor.TextOf(part, writing) ?? "", text =>
				{
					editor.SetText(editing, writing, text);
					paragraphBeneath?.Update(text);
					update();
				}, 64f);
				box.name = "Paragraph " + part;
				box.onSelect.AddListener(text => target = box);
				if (english || !string.IsNullOrWhiteSpace(editor.TextOf(part, TextLanguages.English)))
				{
					paragraphBeneath = WordsUi.Beneath(content, editor.ModRoot, writing, editor.TextOf(part, TextLanguages.English), editor.TextOf(part, writing));
				}
			}
			WordsUi.Heading(content, StudioText.Get("words.ability.preview"));
			VerticalLayoutGroup tooltip = Ui.Card(content, Ui.Pad(16, 16, 12, 14), 8f);
			tooltip.name = "Tooltip";
			tooltip.GetComponent<Image>().color = StudioTheme.Current.ColorOf("shade");
			previewName = Ui.Text(tooltip.transform, "", 22f, true, "onBackground");
			previewText = Ui.Text(tooltip.transform, "", WordsUi.TextSize, false, "onBackground");
			previewText.richText = true;
			update();
			WordsUi.Note(content, StudioText.Get("words.ability.preview_note", ("caster", editor.Caster.Name)));
			List<PanelProblem> problems = editor.PanelChecks().Where(p => p.Fix == PanelProblems.FixWrite).ToList();
			if (problems.Count > 0)
			{
				WordsUi.Heading(content, StudioText.Get("words.checks"));
			}
			foreach (PanelProblem problem in problems)
			{
				PanelProblem fixing = problem;
				WordsUi.Problem(content, problem, fixing.FixValue("language") == writing ? null : (Action)(() => WritingLanguage.Set(fixing.FixValue("language") ?? writing)));
			}
		}

		/// <summary>The value chips: each of the ability's values as {name} with what it is for the caster; a click puts {name} where the caret was in the description or a paragraph.</summary>
		private static void Values(RectTransform content, AbilityEditor editor, Func<TMP_InputField> target)
		{
			List<(string name, string value)> values = editor.Values;
			if (values.Count == 0)
			{
				return;
			}
			WordsUi.Note(content, StudioText.Get("words.ability.values_note"));
			FlowLayout chips = WordsUi.Chips(content, "Values");
			foreach ((string name, string value) in values)
			{
				string put = "{" + name + "}";
				string label = value == null ? StudioText.Get("words.ability.value_unknown", ("name", put)) : StudioText.Get("words.ability.value", ("name", put), ("value", value));
				SentenceView.Chip(chips.transform, label, "slotNumber", () => WordsUi.Insert(target(), put), 17f).name = "Value " + name;
			}
		}

		private static string ParagraphTitle(AbilityTextPart part)
		{
			switch (part)
			{
				case AbilityTextPart.Epic: return StudioText.Get("words.ability.epic");
				case AbilityTextPart.Data: return StudioText.Get("words.ability.data");
				default: return StudioText.Get("words.ability.extra");
			}
		}

		private static string ParagraphHint(AbilityTextPart part)
		{
			switch (part)
			{
				case AbilityTextPart.Epic: return StudioText.Get("words.ability.epic_hint");
				case AbilityTextPart.Data: return StudioText.Get("words.ability.data_hint");
				default: return StudioText.Get("words.ability.extra_hint");
			}
		}
	}
}
