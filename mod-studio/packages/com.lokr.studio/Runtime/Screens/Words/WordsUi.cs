using System;
using System.Collections.Generic;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The pieces the sounds, icons and words panels share: a text box of several lines that wraps, a play button, the lines under a text written in a language (its English, Not translated, the letters its font lacks), a stepper, a problem line with its fix, and small headings and notes.</summary>
	public static class WordsUi
	{
		/// <summary>The panels' text size.</summary>
		public const float TextSize = 18f;

		/// <summary>The panels' notes' size.</summary>
		public const float NoteSize = 16f;

		/// <summary>A text box of several lines that wraps (Enter starts a new line), showing a hint (from StudioText) while empty, calling changed as it is edited.</summary>
		public static TMP_InputField TextBox(Transform parent, string hint, string value, Action<string> changed, float height = 104f)
		{
			RectTransform root = Ui.Node("Text box", parent);
			root.gameObject.SetActive(false);
			Image back = root.gameObject.AddComponent<Image>();
			back.sprite = StudioTheme.Current.SpriteOf("input");
			back.type = StudioTheme.Current.Sliced("input") ? Image.Type.Sliced : Image.Type.Simple;
			RectTransform area = Ui.Stretch(Ui.Node("Text area", root), 14f, 8f, 14f, 8f);
			area.gameObject.AddComponent<RectMask2D>();
			TextMeshProUGUI placeholder = Ui.Text(area, hint, TextSize, false, "muted", TextAlignmentOptions.TopLeft);
			Ui.Stretch(placeholder.rectTransform);
			TextMeshProUGUI shown = Ui.Text(area, "", TextSize, false, "text", TextAlignmentOptions.TopLeft);
			shown.enableWordWrapping = true;
			Ui.Stretch(shown.rectTransform);
			TMP_InputField field = root.gameObject.AddComponent<StudioTextField>();
			field.targetGraphic = back;
			field.textViewport = area;
			field.textComponent = shown;
			field.placeholder = placeholder;
			field.fontAsset = StudioTheme.Current.Body;
			field.pointSize = TextSize;
			field.lineType = TMP_InputField.LineType.MultiLineNewline;
			field.richText = false;
			field.caretWidth = 2;
			field.customCaretColor = true;
			field.caretColor = StudioTheme.Current.ColorOf("text");
			Color selection = StudioTheme.Current.ColorOf("accent");
			selection.a = 0.35f;
			field.selectionColor = selection;
			field.text = value ?? "";
			field.onValueChanged.AddListener(text => changed?.Invoke(text));
			field.onSelect.AddListener(text => back.sprite = StudioTheme.Current.SpriteOf("input_focused"));
			field.onDeselect.AddListener(text => back.sprite = StudioTheme.Current.SpriteOf("input"));
			Ui.Size(field, height: height, flexibleWidth: 1f);
			root.gameObject.SetActive(true);
			return field;
		}

		/// <summary>Puts a text in a field where its caret is (at its end when it never had one), and keeps typing there.</summary>
		public static void Insert(TMP_InputField field, string text)
		{
			if (field == null)
			{
				return;
			}
			int at = Mathf.Clamp(field.stringPosition, 0, field.text.Length);
			if (!field.isFocused && at == 0)
			{
				at = field.text.Length;
			}
			field.text = field.text.Insert(at, text);
			field.stringPosition = at + text.Length;
			if (Application.isPlaying)
			{
				field.ActivateInputField();
			}
		}

		/// <summary>A name made of words joined by _ (a sound's) that may break onto the next line only after each _, never inside a word.</summary>
		public static string Breakable(string name)
		{
			return (name ?? "").Replace("_", "_\u200B");
		}

		/// <summary>A square play button (the theme's right arrow).</summary>
		public static RectTransform Play(Transform parent, Action click)
		{
			RectTransform button = SentenceView.IconChip(parent, "arrow_right", click, 40f);
			button.name = "Play";
			return button;
		}

		/// <summary>A heading inside a panel.</summary>
		public static TextMeshProUGUI Heading(Transform parent, string text)
		{
			return Ui.Text(parent, text, 20f, true, "text");
		}

		/// <summary>A muted note inside a panel.</summary>
		public static TextMeshProUGUI Note(Transform parent, string text)
		{
			return Ui.Text(parent, text, NoteSize, false, "muted");
		}

		/// <summary>A wrapping row of chips.</summary>
		public static FlowLayout Chips(Transform parent, string name = "Chips")
		{
			return SentenceView.Flow(parent, name);
		}

		/// <summary>A chip that is on (the primary face) or off.</summary>
		public static ThemedButton Choice(Transform parent, string text, bool on, Action click)
		{
			ThemedButton chip = SentenceView.Chip(parent, text, on ? "onBackground" : "text", click, 18f);
			WorkbenchPage.Face(chip, on ? ButtonKind.Primary : ButtonKind.Plain);
			return chip;
		}

		/// <summary>What goes under a text written in a language: its English (in another language than English, unless shown already: showEnglish false), Not translated when it has English but nothing in the language, and the letters of what is typed its font in the game lacks (each shown as a box), each a line of its own; returns the lines' column, kept up to date by Update as the text is typed.</summary>
		public static TextBeneath Beneath(Transform parent, string modRoot, string language, string english, string translated, float size = NoteSize, bool showEnglish = true)
		{
			TextBeneath beneath = new TextBeneath(Ui.Column(parent, 2f, null, "Beneath"), modRoot, language, english, size, showEnglish);
			beneath.Update(translated);
			return beneath;
		}

		/// <summary>A stepper: − value +, each step calling step with -1 or 1.</summary>
		public static TextMeshProUGUI Stepper(Transform parent, string value, Action<int> step)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 6f, null, "Stepper");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			WorkbenchUi.Small(row.transform, StudioText.Get("words.less"), () => step(-1), ButtonKind.Plain, 40f, 40f);
			TextMeshProUGUI shown = Ui.Text(row.transform, value, TextSize, true, "text", TextAlignmentOptions.Center);
			shown.enableWordWrapping = false;
			float wide = Mathf.Max(64f, shown.GetPreferredValues(value).x + 16f);
			Ui.Size(shown, wide, 40f).minWidth = wide;
			WorkbenchUi.Small(row.transform, StudioText.Get("words.more"), () => step(1), ButtonKind.Plain, 40f, 40f);
			return shown;
		}

		/// <summary>A problem line: its mark (red for an error), its words and its fix's button (when it has one).</summary>
		public static void Problem(Transform parent, PanelProblem problem, Action fix)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 10f, null, "Problem");
			row.childAlignment = TextAnchor.UpperLeft;
			Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(problem.Error ? "error" : problem.Note ? "muted" : "slotStatus"));
			Ui.Size(mark, 18f, 18f);
			VerticalLayoutGroup words = Ui.Column(row.transform, 4f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, SoundWordsText.Problem(problem), TextSize, false, "text");
			string fixing = SoundWordsText.Fix(problem);
			if (fix != null && !string.IsNullOrEmpty(fixing))
			{
				SentenceView.WrapChip(words.transform, fixing, "slotNumber", fix, 17f);
			}
		}

		/// <summary>A card inside a panel.</summary>
		public static VerticalLayoutGroup Card(Transform parent, string name = "Card")
		{
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(14, 14, 10, 12), 6f);
			card.name = name;
			return card;
		}
	}

	/// <summary>The lines under a text written in a language (WordsUi.Beneath): its English, Not translated, and the letters its font lacks.</summary>
	public sealed class TextBeneath
	{
		private readonly string modRoot;

		private readonly string language;

		private readonly string english;

		private readonly TextMeshProUGUI missing;

		private readonly TextMeshProUGUI letters;

		/// <summary>The lines in a column, for a language and the English text (said first unless showEnglish is false).</summary>
		public TextBeneath(VerticalLayoutGroup column, string modRoot, string language, string english, float size, bool showEnglish = true)
		{
			this.modRoot = modRoot;
			this.language = TextLanguages.Code(language);
			this.english = english;
			Column = column;
			if (this.language != TextLanguages.English && showEnglish)
			{
				TextMeshProUGUI inEnglish = Ui.Text(column.transform, string.IsNullOrWhiteSpace(english) ? StudioText.Get("words.no_english") : StudioText.Get("words.in_english", ("text", english)), size, false, "muted");
				inEnglish.richText = false;
				inEnglish.name = "In English";
			}
			missing = Ui.Text(column.transform, StudioText.Get("writing.not_translated"), size, true, "slotStatus");
			missing.name = "Not translated";
			letters = Ui.Text(column.transform, "", size, false, "slotStatus");
			letters.name = "Letters the font lacks";
			letters.richText = false;
		}

		/// <summary>The column holding the lines.</summary>
		public VerticalLayoutGroup Column { get; }

		/// <summary>Whether it says Not translated now.</summary>
		public bool NotTranslated => missing.gameObject.activeSelf;

		/// <summary>The letters line's words now (empty when the font has every letter).</summary>
		public string Letters => letters.gameObject.activeSelf ? letters.text : "";

		/// <summary>Shows the lines for the text as typed now.</summary>
		public void Update(string translated)
		{
			missing.gameObject.SetActive(WritingLanguage.NotTranslated(language, english, translated));
			List<char> lacks = FontLetters.Lacks(modRoot, language, translated);
			letters.text = lacks.Count == 0 ? "" : StudioText.Get("writing.letters_lacks", ("font", SoundWordsText.Language(FontLetters.FontOf(modRoot, language), modRoot)), ("letters", FontLetters.Named(lacks)));
			letters.gameObject.SetActive(lacks.Count > 0);
		}
	}
}
