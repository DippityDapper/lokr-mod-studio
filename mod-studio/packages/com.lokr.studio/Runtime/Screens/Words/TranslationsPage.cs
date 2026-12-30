using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A mod's languages, its Translations page (from its mod page): the languages its text is in, each with how much of its English it has (English being the text every other falls back to), a language the mod adds with the font it borrows and the devices it is the default for (Change…), + Language and + A new language…; picking one writes in it on every screen (WritingLanguage), or All languages shows each beside the English; every text of the mod (what it is, the English, each language's own typed in place, Not translated, the letters its font lacks, a {value} it lost), only what is missing or everything. Save writes the changed tables; leaving with changes asks.</summary>
	public sealed class TranslationsPage : StudioPage
	{
		/// <summary>A tutorial's card docks beside the languages at once (A4-14: floating, it moved about over the empty column between steps).</summary>
		public override bool DocksCard => true;

		/// <summary>How many texts the page lists at first, and how many more each Show more adds (a mod with hundreds of texts in many languages stays quick).</summary>
		public const int TextsShown = 60;

		private static readonly Regex SkillKey = new Regex("^SKILL_(.+?)_(NAME|DESCRIPTION|DESCRIPTION_EPIC|DESCRIPTION_DATA|DESCRIPTION_EXTRA)$");

		private static readonly Regex UnitKey = new Regex("^UNIT_(.+?)_(NAME_\\d+|LORE)$");

		private static readonly Regex StatusKey = new Regex("^COMBAT_MODIFIER_(.+?)_(TITLE|DESCRIPTION)$");

		private static readonly Regex RecruitKey = new Regex("^RECRUIT_(.+?)_(TALK|TEXT|JOIN)$");

		private readonly StudioMod mod;

		private ModTexts texts;

		private bool allLanguages;

		private bool missingOnly = true;

		private int shown = TextsShown;

		private StudioApp app;

		private ThemedButton saveButton;

		private readonly Dictionary<string, ThemedButton> languageChips = new Dictionary<string, ThemedButton>();

		private ThemedButton missingChip;

		private readonly KeptScrolls scrolls = new KeptScrolls();

		private string textsOf;

		/// <summary>The name the languages' list is kept by while the page is laid out again (KeptScrolls).</summary>
		public const string LanguagesScroll = "languages";

		/// <summary>The name the texts' list is kept by while the page is laid out again showing the same (Show more, Save; another language or filter starts it at its top).</summary>
		public const string TextsScroll = "texts";

		/// <summary>The page of a mod's languages, writing in a language (null: the one written now).</summary>
		public TranslationsPage(StudioMod mod, string language = null)
		{
			this.mod = mod;
			if (language != null)
			{
				WritingLanguage.Set(language);
			}
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("translations.title", ("mod", mod.Name));

		/// <summary>The mod's text as the page holds it (with its unsaved changes).</summary>
		public ModTexts Texts => texts;

		/// <summary>The language shown beside English (the one written on every screen).</summary>
		public string Language => WritingLanguage.Current;

		/// <summary>Whether every language is shown beside the English.</summary>
		public bool AllLanguages => allLanguages;

		/// <summary>The languages the page has: English, those the mod has text in or adds, and the one written now.</summary>
		public List<string> Languages()
		{
			texts = texts ?? ModTexts.Read(mod.Root);
			return WritingLanguage.Ordered(new[] { TextLanguages.English }.Concat(texts.Languages).Concat(TextLanguages.ModOwn(mod.Root).Select(l => l.code)).Concat(new[] { WritingLanguage.Current }));
		}

		/// <summary>The languages shown beside the English now: every other language the page has, or the one written (none while English is).</summary>
		public List<string> Shown()
		{
			return allLanguages ? Languages().Where(l => l != TextLanguages.English).ToList() : Language == TextLanguages.English ? new List<string>() : new List<string> { Language };
		}

		/// <summary>The texts listed now, by key in English's order: every text with English, or (only what's missing) those a language shown has nothing for, each with the languages to show for it.</summary>
		public List<(string key, List<string> languages)> Listed()
		{
			texts = texts ?? ModTexts.Read(mod.Root);
			List<string> languages = Shown();
			List<(string, List<string>)> listed = new List<(string, List<string>)>();
			foreach (string key in texts.Keys(TextLanguages.English))
			{
				string english = texts.Get(key, TextLanguages.English);
				List<string> here = missingOnly && languages.Count > 0 ? languages.Where(l => WritingLanguage.NotTranslated(l, english, texts.Get(key, l))).ToList() : languages;
				if (languages.Count == 0 || here.Count > 0)
				{
					listed.Add((key, here));
				}
			}
			return listed;
		}

		/// <summary>Shows only what is missing (true) or everything.</summary>
		public void MissingOnly(bool only)
		{
			missingOnly = only;
			shown = TextsShown;
			app?.Show(this);
		}

		/// <summary>Shows every language beside the English (true), or the one written.</summary>
		public void ShowAll(bool all)
		{
			allLanguages = all;
			shown = TextsShown;
			app?.Show(this);
		}

		/// <summary>Lays out the heading with Back, Writing in and Save, the languages on the left, and the texts on the right; laid out again when the language written changes.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			languageChips.Clear();
			missingChip = null;
			texts = texts ?? ModTexts.Read(mod.Root);
			List<string> languages = Languages();
			VerticalLayoutGroup column = Ui.Column(page, 14f);
			Ui.Stretch((RectTransform)column.transform);
			WritingFollower.On(column.gameObject, () =>
			{
				allLanguages = false;
				shown = TextsShown;
				app.Show(this);
			});
			HorizontalLayoutGroup head = Ui.Row(column.transform, 14f);
			head.childAlignment = TextAnchor.MiddleLeft;
			UiAnchors.Register("page.back", Ui.Button(head.transform, StudioText.Get("translations.back"), Back, ButtonKind.Plain));
			TextMeshProUGUI title = Ui.Text(head.transform, StudioText.Get("translations.heading"), 32f, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			WritingSwitch.Build(head.transform, app, mod.Root, 50f);
			saveButton = Ui.Button(head.transform, StudioText.Get("translations.save"), () => Save(), ButtonKind.Primary);
			Typed();
			HorizontalLayoutGroup body = Ui.Row(column.transform, 16f);
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			body.childForceExpandWidth = false;
			Ui.Size(body, flexibleHeight: 1f);
			VerticalLayoutGroup left = UiAnchors.Register("translations.languages", Ui.Card(body.transform, Ui.Pad(16, 16, 14, 16), 8f));
			Ui.Size(left, 330f, flexibleWidth: 0f, flexibleHeight: 1f).minWidth = 330f;
			ScrollRect leftList = Ui.List(left.transform, out RectTransform leftColumn, 8f);
			Ui.Size(leftList, flexibleHeight: 1f);
			scrolls.Keep(LanguagesScroll, leftList);
			WordsUi.Heading(leftColumn, StudioText.Get("translations.languages"));
			WordsUi.Note(leftColumn, StudioText.Get("translations.languages_note"));
			int english = texts.Keys(TextLanguages.English).Count;
			foreach (string code in languages)
			{
				LanguageRow(leftColumn, code, english);
			}
			if (languages.Count > 2)
			{
				ThemedButton all = SentenceView.WrapChip(leftColumn, StudioText.Get("translations.all_languages"), allLanguages ? "onBackground" : "text", () => ShowAll(true), 20f, true);
				WorkbenchPage.Face(all, allLanguages ? ButtonKind.Primary : ButtonKind.Plain);
				all.name = "All languages";
			}
			SentenceView.WrapChip(leftColumn, StudioText.Get("words.add_language"), "slotNumber", () => app.ShowDialog(new WritingInDialog(mod.Root, code =>
			{
				texts.AddLanguage(code);
				Typed();
				WritingLanguage.Set(code);
				app.Show(this);
			}, true)), 20f, true).name = "Add language";
			UiAnchors.Register("translations.new_language", SentenceView.WrapChip(leftColumn, StudioText.Get("writing.new_language"), "slotNumber", () => app.ShowDialog(new NewLanguageDialog(mod.Root, null, code =>
			{
				texts = null;
				WritingLanguage.Set(code);
				app.Show(this);
			})), 20f, true)).name = "New language";
			VerticalLayoutGroup right = UiAnchors.Register("translations.texts", Ui.Card(body.transform, Ui.Pad(18, 18, 14, 16), 8f));
			Ui.Size(right, flexibleWidth: 1f, flexibleHeight: 1f);
			Side(right.transform);
		}

		/// <summary>A language on the left: its name and how much it has (the one written picked), and for a language the mod adds, the font it borrows and the devices it starts on with Change…; the letters its font lacks in all of its text.</summary>
		private void LanguageRow(Transform parent, string code, int english)
		{
			string chosen = code;
			bool picked = !allLanguages && code == Language;
			ThemedButton row = SentenceView.WrapChip(parent, LanguageWords(code, english), picked ? "onBackground" : "text", () =>
			{
				allLanguages = false;
				if (chosen == Language)
				{
					app.Show(this);
				}
				WritingLanguage.Set(chosen);
			}, 20f, true);
			WorkbenchPage.Face(row, picked ? ButtonKind.Primary : ButtonKind.Plain);
			row.name = "Language " + code;
			languageChips[code] = row;
			ModLanguageDraft own = WritingLanguage.IsModsOwn(mod.Root, code) ? ModLanguageFiles.Find(mod.Root, code) : null;
			if (own != null)
			{
				HorizontalLayoutGroup about = Ui.Row(parent, 8f, Ui.Pad(12, 0, 0, 0), "About " + code);
				about.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI said = Ui.Text(about.transform, StudioText.Get("translations.own_language", ("font", SoundWordsText.Language(own.Base)), ("devices", string.Join(", ", own.DefaultFor))), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
				said.enableWordWrapping = true;
				Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
				WorkbenchUi.Small(about.transform, StudioText.Get("translations.own_change"), () => app.ShowDialog(new NewLanguageDialog(mod.Root, own, changed => app.Show(this))), ButtonKind.Plain, 90f, 34f).name = "Change " + code;
			}
			List<char> lacks = FontLetters.Lacks(mod.Root, code, texts.Keys(code).Select(k => texts.Get(k, code)));
			if (lacks.Count > 0)
			{
				TextMeshProUGUI letters = Ui.Text(parent, StudioText.Get("translations.lacks", ("letters", FontLetters.Named(lacks))), WordsUi.NoteSize, false, "slotStatus");
				letters.richText = false;
				letters.name = "Letters " + code;
			}
		}

		/// <summary>A language's name with how much of the English it has (English: how many texts it has).</summary>
		private string LanguageWords(string code, int english)
		{
			(int done, int of) = WritingLanguage.Progress(texts, code);
			string count = code == TextLanguages.English ? StudioText.Plural("translations.source", english) : StudioText.Get("translations.count", ("done", done), ("all", of));
			return StudioText.Get("translations.language", ("name", SoundWordsText.Language(code, mod.Root)), ("count", count));
		}

		/// <summary>How many texts the languages shown beside English have nothing for, as Missing only says.</summary>
		private string MissingWords()
		{
			return StudioText.Plural("translations.missing_only", Shown().Sum(l => texts.Missing(l).Count));
		}

		/// <summary>The counts kept up to date as texts are typed: each language's on the left and Missing only's (the list itself stays as it is until Save, a filter or a language picked lays it out again, so the text typed in keeps its place).</summary>
		private void ShowCounts()
		{
			int english = texts.Keys(TextLanguages.English).Count;
			foreach (KeyValuePair<string, ThemedButton> chip in languageChips)
			{
				if (chip.Value != null && chip.Value.label != null)
				{
					chip.Value.label.text = LanguageWords(chip.Key, english);
				}
			}
			if (missingChip != null && missingChip.label != null)
			{
				string words = MissingWords();
				missingChip.label.text = words;
				LayoutElement size = missingChip.GetComponent<LayoutElement>();
				if (size != null)
				{
					size.preferredWidth = missingChip.label.GetPreferredValues(words).x + 26f;
				}
			}
		}

		/// <summary>The texts: the language shown (or all) beside English, only what's missing or everything.</summary>
		private void Side(Transform parent)
		{
			bool english = Shown().Count == 0;
			WordsUi.Heading(parent, english ? StudioText.Get("translations.english") : allLanguages ? StudioText.Get("translations.beside_all") : StudioText.Get("translations.beside", ("language", SoundWordsText.Language(Language, mod.Root))));
			List<(string key, List<string> languages)> listed = Listed();
			if (!english)
			{
				FlowLayout filter = WordsUi.Chips(parent, "Filter");
				missingChip = WordsUi.Choice(filter.transform, MissingWords(), missingOnly, () => MissingOnly(true));
				missingChip.name = "Missing only";
				WordsUi.Choice(filter.transform, StudioText.Get("translations.everything"), !missingOnly, () => MissingOnly(false)).name = "Everything";
				WordsUi.Note(parent, StudioText.Get("translations.keep_marks"));
			}
			ScrollRect list = Ui.List(parent, out RectTransform content, 12f);
			Ui.Size(list, flexibleHeight: 1f);
			string view = (allLanguages ? "*" : Language) + (missingOnly ? " missing" : " all");
			if (view != textsOf)
			{
				scrolls.Forget(TextsScroll);
				textsOf = view;
			}
			scrolls.Keep(TextsScroll, list);
			if (listed.Count == 0)
			{
				Ui.Text(content, texts.Keys(TextLanguages.English).Count == 0 ? StudioText.Get("translations.no_text") : allLanguages ? StudioText.Get("translations.all_done_all") : StudioText.Get("translations.all_done", ("language", SoundWordsText.Language(Language, mod.Root))), WordsUi.TextSize, false, "muted");
				return;
			}
			foreach ((string key, List<string> languages) in listed.Take(shown))
			{
				Row(content, key, languages);
			}
			if (listed.Count > shown)
			{
				Ui.Button(content, StudioText.Get("translations.show_more", ("count", Math.Min(TextsShown, listed.Count - shown)), ("left", listed.Count - shown)), () =>
				{
					shown += TextsShown;
					app.Show(this);
				}, ButtonKind.Plain).name = "Show more";
			}
		}

		/// <summary>A text: what it is, its English (typed in place while English is written), then each language shown typed in place with what's under it.</summary>
		private void Row(RectTransform content, string key, List<string> languages)
		{
			VerticalLayoutGroup card = WordsUi.Card(content, "Text " + key);
			Ui.Text(card.transform, What(key), WordsUi.NoteSize, true, "accent");
			string source = texts.Get(key, TextLanguages.English) ?? "";
			string key0 = key;
			if (languages.Count == 0)
			{
				TextBeneath beneath = null;
				WordsUi.TextBox(card.transform, StudioText.Get("translations.type", ("language", SoundWordsText.Language(TextLanguages.English, mod.Root))), source, text =>
				{
					Typed(texts.Set(key0, TextLanguages.English, text));
					beneath?.Update(text);
				}, BoxHeight(source, source)).name = "Type en";
				beneath = WordsUi.Beneath(card.transform, mod.Root, TextLanguages.English, source, source);
				return;
			}
			Ui.Text(card.transform, source, WordsUi.TextSize, false, "muted").richText = false;
			foreach (string language in languages)
			{
				string editing = language;
				string now = texts.Get(key, editing) ?? "";
				if (allLanguages)
				{
					Ui.Text(card.transform, SoundWordsText.Language(editing, mod.Root), WordsUi.NoteSize, true, "text").name = "Language " + editing;
				}
				TextMeshProUGUI lost = null;
				TextBeneath beneath = null;
				WordsUi.TextBox(card.transform, StudioText.Get("translations.type", ("language", SoundWordsText.Language(editing, mod.Root))), now, text =>
				{
					Typed(texts.Set(key0, editing, text));
					beneath?.Update(text);
					Lost(lost, source, text);
				}, BoxHeight(source, now)).name = "Type " + editing;
				beneath = WordsUi.Beneath(card.transform, mod.Root, editing, source, now, WordsUi.NoteSize, false);
				lost = Ui.Text(card.transform, "", WordsUi.NoteSize, false, "slotStatus");
				lost.name = "Lost";
				Lost(lost, source, now);
			}
		}

		private static float BoxHeight(string source, string now)
		{
			return Math.Min(180f, 64f + 22f * (Math.Max(source.Length, now.Length) / 60));
		}

		private static void Lost(TextMeshProUGUI line, string source, string translated)
		{
			if (line == null)
			{
				return;
			}
			List<string> lost = TooltipText.Lost(source, translated);
			line.text = lost.Count == 0 ? "" : StudioText.Get("translations.lost", ("names", string.Join(", ", lost.Select(n => "{" + n + "}"))));
			line.gameObject.SetActive(lost.Count > 0);
		}

		/// <summary>Save as it should be after typing (Save while there are changes, else Saved and not pressable), and the counts as typed (ShowCounts).</summary>
		private void Typed(bool changed = true)
		{
			if (saveButton == null)
			{
				return;
			}
			saveButton.interactable = texts.Unsaved;
			saveButton.label.text = texts.Unsaved ? StudioText.Get("translations.save") : StudioText.Get("translations.saved");
			saveButton.label.color = saveButton.interactable ? saveButton.labelColor : saveButton.disabledLabelColor;
			ShowCounts();
		}

		/// <summary>What a text is, from its key: an ability's or a character's name or one of its texts, a status's, else the key.</summary>
		public string What(string key)
		{
			Match skill = SkillKey.Match(key);
			if (skill.Success)
			{
				string thing = texts.Get("SKILL_" + skill.Groups[1].Value + "_NAME", TextLanguages.English) ?? skill.Groups[1].Value;
				string part = skill.Groups[2].Value == "NAME" ? "name" : skill.Groups[2].Value == "DESCRIPTION" ? "description" : skill.Groups[2].Value.Substring("DESCRIPTION_".Length).ToLowerInvariant();
				return StudioText.Get("translations.what.ability", ("thing", thing), ("part", SoundWordsText.Part(part)));
			}
			Match unit = UnitKey.Match(key);
			if (unit.Success)
			{
				string thing = texts.Get("UNIT_" + unit.Groups[1].Value + "_NAME_0001", TextLanguages.English) ?? unit.Groups[1].Value;
				return StudioText.Get("translations.what.character", ("thing", thing), ("part", SoundWordsText.Part(unit.Groups[2].Value == "LORE" ? "story" : "name")));
			}
			Match recruit = RecruitKey.Match(key);
			if (recruit.Success)
			{
				string thing = RecruitName(recruit.Groups[1].Value);
				string part = recruit.Groups[2].Value == "TALK" ? "talk" : recruit.Groups[2].Value == "TEXT" ? "text" : "join";
				return StudioText.Get("translations.what.character", ("thing", thing), ("part", SoundWordsText.Part(part)));
			}
			Match status = StatusKey.Match(key);
			if (status.Success)
			{
				string thing = texts.Get("COMBAT_MODIFIER_" + status.Groups[1].Value + "_TITLE", TextLanguages.English) ?? status.Groups[1].Value;
				return StudioText.Get("translations.what.status", ("thing", thing), ("part", SoundWordsText.Part(status.Groups[2].Value == "TITLE" ? "name" : "description")));
			}
			return key;
		}

		/// <summary>A recruit's name from its hero's id: the name of the mod's character of that id in English, else the id.</summary>
		private string RecruitName(string heroId)
		{
			string key = texts.Keys(TextLanguages.English).FirstOrDefault(k => k.StartsWith("UNIT_", StringComparison.Ordinal) && k.EndsWith("_NAME_0001", StringComparison.Ordinal) && k.Substring(5, k.Length - 15).Replace("_", "").Equals(heroId, StringComparison.OrdinalIgnoreCase));
			return key == null ? heroId : texts.Get(key, TextLanguages.English) ?? heroId;
		}

		/// <summary>Writes the changed tables and shows the page again; whether they were saved. When the computer won't let them be written, nothing is (each table as it was, the changes kept on the page to save again) and a dialog says why.</summary>
		public bool Save()
		{
			List<string> written;
			try
			{
				written = texts.Save();
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				app?.Show(this);
				app?.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("translations.save_failed_title"), "", StudioText.Get("translations.save_failed_kept"), failed, mod.Root));
				return false;
			}
			app?.LinkBar?.Say(StudioText.Plural("translations.saved_note", written.Count), false);
			app?.Show(this);
			return true;
		}

		/// <summary>Back to the mod's page, asking first when there are changes not saved.</summary>
		public void Back()
		{
			if (texts != null && texts.Unsaved)
			{
				app.ShowDialog(new TranslationsLeaveDialog(() =>
				{
					if (Save())
					{
						app.Show(new ModPage(StudioMods.Read(mod.Root)));
					}
				}, () => app.Show(new ModPage(StudioMods.Read(mod.Root)))));
				return;
			}
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
		}
	}

	/// <summary>Leaving a mod's languages with changes not saved: Save and go back, go back without them, or stay.</summary>
	public sealed class TranslationsLeaveDialog : StudioPage
	{
		private readonly Action save;

		private readonly Action leave;

		/// <summary>The dialog, save called for Save and go back, leave for going back without the changes.</summary>
		public TranslationsLeaveDialog(Action save, Action leave)
		{
			this.save = save;
			this.leave = leave;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("translations.leave.title");

		/// <summary>Lays out what it asks and Stay, Don't save and Save and go back.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("translations.leave.title"), 30f, true);
			Ui.Text(panel, StudioText.Get("translations.leave.text"), WordsUi.TextSize, false, "muted");
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Button(buttons.transform, StudioText.Get("translations.leave.stay"), app.CloseDialog, ButtonKind.Plain);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("translations.leave.drop"), () =>
			{
				app.CloseDialog();
				leave?.Invoke();
			}, ButtonKind.Danger);
			Ui.Button(buttons.transform, StudioText.Get("translations.leave.save"), () =>
			{
				app.CloseDialog();
				save?.Invoke();
			}, ButtonKind.Primary);
		}
	}
}
