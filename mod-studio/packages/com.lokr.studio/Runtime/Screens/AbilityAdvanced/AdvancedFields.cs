using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The advanced view's small pieces, built from the theme: a field's label (its plain name with the game's name small beside it), one-line and many-line text fields (changed when typing ends, a check as letters are typed), a check box, rows of choice chips, small buttons, and problem lines with their one-click fixes.</summary>
	public static class AdvancedFields
	{
		/// <summary>The text size of fields and labels.</summary>
		public const float TextSize = 17f;

		/// <summary>The text size of the game's names shown small.</summary>
		public const float GameSize = 14f;

		/// <summary>A one-line field's height.</summary>
		public const float FieldHeight = 40f;

		/// <summary>The least width a label's plain name keeps beside its note (it wraps onto a second line under that), in canvas units.</summary>
		public const float LabelLeast = 140f;

		/// <summary>A label: the plain name in bold (wrapping onto a second line rather than running into the note), the game's name small and muted after it (left out when it is the same; cut with "…" first when the row is short, its whole name kept for the tooltip), and a note at the row's end, never squeezed (needed, left out: ...).</summary>
		public static HorizontalLayoutGroup Label(Transform parent, string plain, string game, string note = null, string noteColor = "muted")
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Label");
			row.childAlignment = TextAnchor.LowerLeft;
			TextMeshProUGUI name = Ui.Text(row.transform, plain, TextSize, true, "text");
			TextLines.Name(name, 2);
			LayoutElement nameSize = Ui.Size(name);
			nameSize.minWidth = Mathf.Min(name.preferredWidth, LabelLeast);
			nameSize.preferredWidth = name.preferredWidth;
			if (!string.IsNullOrEmpty(game) && game != plain)
			{
				TextMeshProUGUI small = Ui.Text(row.transform, game, GameSize, false, "muted");
				small.enableWordWrapping = false;
				small.overflowMode = TextOverflowModes.Ellipsis;
				small.richText = false;
				LayoutElement room = Ui.Size(small, flexibleWidth: 1f);
				room.minWidth = 0f;
				room.preferredWidth = Mathf.Min(small.preferredWidth, 1f);
			}
			else
			{
				Ui.Space(row.transform);
			}
			if (!string.IsNullOrEmpty(note))
			{
				TextMeshProUGUI said = Ui.Text(row.transform, note, GameSize + 1f, false, noteColor, TextAlignmentOptions.BottomRight);
				said.enableWordWrapping = false;
				LayoutElement noteSize = Ui.Size(said);
				noteSize.minWidth = noteSize.preferredWidth = said.preferredWidth;
			}
			return row;
		}

		/// <summary>A field's label (Label: its plain name and the game's) with a note and the buttons the caller adds after it (the row returned): beside the label while its plain name keeps its one-line width there, else under it at the right (SideOrUnder), so a long translation's name isn't cut short beside a long note.</summary>
		public static HorizontalLayoutGroup LabelWithNote(Transform parent, string plain, string game, string note, string noteColor = "muted")
		{
			SideOrUnder side = SideOrUnder.Make(parent, 8f, 2f, "Label row");
			side.underRight = true;
			side.childAlignment = TextAnchor.LowerLeft;
			HorizontalLayoutGroup lead = Label(side.transform, plain, game);
			HorizontalLayoutGroup rest = Ui.Row(side.transform, 8f, null, "Note and buttons");
			rest.childAlignment = TextAnchor.LowerRight;
			rest.childForceExpandWidth = false;
			if (!string.IsNullOrEmpty(note))
			{
				TextMeshProUGUI said = Ui.Text(rest.transform, note, GameSize + 1f, false, noteColor, TextAlignmentOptions.BottomRight);
				said.enableWordWrapping = false;
				LayoutElement noteSize = Ui.Size(said);
				noteSize.minWidth = noteSize.preferredWidth = said.preferredWidth;
			}
			side.measured = new[] { (RectTransform)lead.transform.GetChild(0) };
			return rest;
		}

		/// <summary>A one-line text field: ended is called when typing ends with a changed text, typing as each letter is typed.</summary>
		public static TMP_InputField Field(Transform parent, string value, string hint, Action<string> ended, Action<string> typing = null, float size = TextSize)
		{
			TMP_InputField field = Make(parent, value, hint, size, false);
			Ui.Size(field, height: FieldHeight, flexibleWidth: 1f);
			string start = value ?? "";
			field.onEndEdit.AddListener(text =>
			{
				if (text != start)
				{
					start = text;
					ended?.Invoke(text);
				}
			});
			if (typing != null)
			{
				field.onValueChanged.AddListener(text => typing(text));
			}
			return field;
		}

		/// <summary>A text field of many lines (JSON, a description), its height given; ended is called when typing ends with a changed text.</summary>
		public static TMP_InputField Area(Transform parent, string value, float height, Action<string> ended, float size = 15f)
		{
			TMP_InputField field = Make(parent, value, "", size, true);
			Ui.Size(field, height: height, flexibleWidth: 1f);
			string start = value ?? "";
			field.onEndEdit.AddListener(text =>
			{
				if (text != start)
				{
					start = text;
					ended?.Invoke(text);
				}
			});
			return field;
		}

		private static TMP_InputField Make(Transform parent, string value, string hint, float size, bool lines)
		{
			RectTransform root = Ui.Node("Field", parent);
			root.gameObject.SetActive(false);
			Image back = root.gameObject.AddComponent<Image>();
			back.sprite = StudioTheme.Current.SpriteOf("input");
			back.type = StudioTheme.Current.Sliced("input") ? Image.Type.Sliced : Image.Type.Simple;
			RectTransform area = Ui.Stretch(Ui.Node("Text area", root), 12f, 5f, 12f, 5f);
			area.gameObject.AddComponent<RectMask2D>();
			TextMeshProUGUI placeholder = Ui.Text(area, hint ?? "", size, false, "muted", lines ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft);
			placeholder.enableWordWrapping = false;
			placeholder.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Stretch(placeholder.rectTransform);
			TextMeshProUGUI shown = Ui.Text(area, "", size, false, "text", lines ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft);
			shown.enableWordWrapping = lines;
			shown.richText = false;
			Ui.Stretch(shown.rectTransform);
			TMP_InputField field = root.gameObject.AddComponent<WheelField>();
			field.targetGraphic = back;
			field.textViewport = area;
			field.textComponent = shown;
			field.placeholder = placeholder;
			field.fontAsset = StudioTheme.Current.Body;
			field.pointSize = size;
			field.richText = false;
			field.caretWidth = 2;
			field.customCaretColor = true;
			field.caretColor = StudioTheme.Current.ColorOf("text");
			field.lineType = lines ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
			Color selection = StudioTheme.Current.ColorOf("accent");
			selection.a = 0.35f;
			field.selectionColor = selection;
			field.text = value ?? "";
			field.onSelect.AddListener(text => back.sprite = StudioTheme.Current.SpriteOf("input_focused"));
			field.onDeselect.AddListener(text => back.sprite = StudioTheme.Current.SpriteOf("input"));
			root.gameObject.SetActive(true);
			return field;
		}

		/// <summary>A check box with a label, calling changed when clicked.</summary>
		public static Button Check(Transform parent, string label, bool on, Action<bool> changed)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Check");
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Box");
			Ui.Size(box, 24f, 24f);
			TextMeshProUGUI text = Ui.Text(row.transform, label, TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			text.enableWordWrapping = false;
			bool state = on;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				state = !state;
				box.sprite = StudioTheme.Current.SpriteOf(state ? "check_on" : "check_off");
				StudioSound.Play("switch");
				changed(state);
			});
			return button;
		}

		/// <summary>A row of choice chips, wrapping: each its label, the chosen ones marked (the number colour on the focused field's picture); a chip wider than the column its words wrapping inside it (AdvancedChipWidth.Wrap), so a long translation stays in the column.</summary>
		public static FlowLayout Chips(Transform parent, IEnumerable<(string label, bool on, Action click)> chips, float size = 16f)
		{
			FlowLayout flow = SentenceView.Flow(parent, "Chips");
			flow.wordGap = 6f;
			flow.lineGap = 6f;
			flow.Shrinks = true;
			foreach ((string label, bool on, Action click) in chips)
			{
				ThemedButton chip = Chip(flow.transform, label, on ? "onBackground" : "text", click, size);
				AdvancedChipWidth.Wrap(chip);
				Mark(chip, on);
			}
			return flow;
		}

		/// <summary>A chip: the theme's button around its label, as wide as the label needs at any time (a layout group measures it, so letters a fallback font draws later still fit), clicking with the theme's sound.</summary>
		public static ThemedButton Chip(Transform parent, string text, string color, Action click, float size = 16f)
		{
			Image face = Ui.Image(parent, "button", null, "Chip");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.normalSprite = face.sprite;
			button.pressedSprite = StudioTheme.Current.SpriteOf("button_pressed");
			button.disabledSprite = StudioTheme.Current.SpriteOf("button_disabled");
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			ColorBlock colors = button.colors;
			colors.highlightedColor = new Color(0.9f, 0.95f, 1f, 1f);
			colors.fadeDuration = 0.05f;
			button.colors = colors;
			HorizontalLayoutGroup inside = face.gameObject.AddComponent<HorizontalLayoutGroup>();
			int vertical = Mathf.RoundToInt(size * 0.25f);
			inside.padding = Ui.Pad(12, 12, vertical, vertical + 3);
			inside.childControlWidth = true;
			inside.childControlHeight = true;
			inside.childForceExpandWidth = false;
			inside.childForceExpandHeight = false;
			inside.childAlignment = TextAnchor.MiddleCenter;
			TextMeshProUGUI label = Ui.Text(face.transform, text, size, true, color, TextAlignmentOptions.Center);
			label.enableWordWrapping = false;
			label.richText = false;
			button.label = label;
			button.labelColor = label.color;
			button.disabledLabelColor = StudioTheme.Current.ColorOf("disabledText");
			button.raise = 0f;
			AdvancedChipWidth width = face.gameObject.AddComponent<AdvancedChipWidth>();
			width.label = label;
			width.padding = inside.padding.horizontal;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				click?.Invoke();
			});
			return button;
		}

		/// <summary>A row of choice chips on one line (a few, such as the view's two), the chosen ones marked.</summary>
		public static HorizontalLayoutGroup ChipRow(Transform parent, IEnumerable<(string label, bool on, Action click)> chips, float size = 16f)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 6f, null, "Chip row");
			foreach ((string label, bool on, Action click) in chips)
			{
				Mark(Chip(row.transform, label, on ? "onBackground" : "text", click, size), on);
			}
			return row;
		}

		/// <summary>Marks a chip as chosen (the primary button's picture), or leaves it.</summary>
		private static void Mark(ThemedButton chip, bool on)
		{
			if (!on)
			{
				return;
			}
			Image face = chip.GetComponent<Image>();
			face.sprite = StudioTheme.Current.SpriteOf("button_primary");
			chip.normalSprite = face.sprite;
			chip.pressedSprite = StudioTheme.Current.SpriteOf("button_primary_pressed");
		}

		/// <summary>A small button (a chip) with a label.</summary>
		public static ThemedButton Small(Transform parent, string text, Action click, string color = "text", float size = 16f)
		{
			return Chip(parent, text, color, click, size);
		}

		/// <summary>Problem lines: each in the error colour (a warning in the status colour) with its fix's chip; fix is called with the problem picked.</summary>
		public static void Problems(Transform parent, IEnumerable<AdvancedProblem> problems, Action<AdvancedProblem> fix)
		{
			foreach (AdvancedProblem problem in problems)
			{
				HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Problem");
				row.childAlignment = TextAnchor.UpperLeft;
				Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(problem.Level == ProblemLevel.Error ? "error" : "slotStatus"));
				Ui.Size(mark, 16f, 16f);
				VerticalLayoutGroup words = Ui.Column(row.transform, 4f);
				Ui.Size(words, flexibleWidth: 1f);
				TextMeshProUGUI text = Ui.Text(words.transform, AdvancedWords.Problem(problem), 16f, false, problem.Level == ProblemLevel.Error ? "error" : "slotStatus");
				text.richText = false;
				string label = AdvancedWords.Fix(problem);
				if (label != null && problem.Fixed != null)
				{
					AdvancedProblem fixing = problem;
					SentenceView.WrapChip(words.transform, label, "slotNumber", () => fix(fixing), 16f);
				}
				Details(words.transform, AdvancedWords.Detail(problem));
			}
		}

		/// <summary>A problem's details folded under it (the game's own words): a small "Details" link showing them, or hiding them again (toggled called after); nothing when there are none.</summary>
		public static void Details(Transform parent, string detail, Action toggled = null)
		{
			if (string.IsNullOrEmpty(detail))
			{
				return;
			}
			HorizontalLayoutGroup row = Ui.Row(parent, 0f, null, "Details");
			ThemedButton open = Small(row.transform, StudioText.Get("ability_advanced.problems.details"), null, "muted", 14f);
			TextMeshProUGUI said = Note(parent, detail, 14f);
			said.gameObject.SetActive(false);
			open.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				bool shown = !said.gameObject.activeSelf;
				said.gameObject.SetActive(shown);
				if (open.label != null)
				{
					open.label.text = shown ? StudioText.Get("ability_advanced.problems.hide_details") : StudioText.Get("ability_advanced.problems.details");
				}
				toggled?.Invoke();
			});
		}

		/// <summary>A line of muted text.</summary>
		public static TextMeshProUGUI Note(Transform parent, string text, float size = 16f, string color = "muted")
		{
			TextMeshProUGUI note = Ui.Text(parent, text, size, false, color);
			note.richText = false;
			return note;
		}

		/// <summary>A heading of a section in the part's panel.</summary>
		public static TextMeshProUGUI Heading(Transform parent, string text, float size = 19f)
		{
			return Ui.Text(parent, text, size, true, "text");
		}

		/// <summary>A thin line between sections.</summary>
		public static void Divider(Transform parent)
		{
			Image line = Ui.Fill(parent, "muted", 0.25f, "Divider");
			Ui.Size(line, height: 2f, flexibleWidth: 1f);
		}

		/// <summary>The text a value shows in a field (a number's or a string's text, else its JSON on one line).</summary>
		public static string TextOf(OrderedJson value)
		{
			if (value == null)
			{
				return "";
			}
			if (value.IsString || value.IsNumber || value.Kind == OrderedJson.Kinds.Bool)
			{
				return value.Text;
			}
			return value.ToString().Replace("\n", " ").Replace("\t", "");
		}

		/// <summary>The flags of a value's text (trimmed, without empty ones).</summary>
		public static List<string> FlagsOf(OrderedJson value)
		{
			return (value?.Text ?? "").Split('|').Select(f => f.Trim()).Where(f => f.Length > 0).ToList();
		}
	}
}
