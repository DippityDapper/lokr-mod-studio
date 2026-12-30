using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Lokr.Studio.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>How much a mark in a code box matters: an error (the error colour) or a warning (the status colour).</summary>
	public enum CodeMarkLevel
	{
		Error,
		Warning
	}

	/// <summary>A mark in a code box with its message beside its line: at a line and column (from 1) over some characters (0: the whole line), or on a part of a JSON text (Path: its steps, keys and item numbers; its line found in the text as it is typed, CodeJson).</summary>
	public struct CodeMark
	{
		/// <summary>Its line, from 1 (with Path: found from the text).</summary>
		public int Line;

		/// <summary>Its column, from 1 (0: the whole line).</summary>
		public int Column;

		/// <summary>How many characters it covers (0: the whole line).</summary>
		public int Length;

		/// <summary>What it says, beside its line.</summary>
		public string Message;

		/// <summary>How much it matters.</summary>
		public CodeMarkLevel Level;

		/// <summary>The part of a JSON text it is about (null: at Line and Column).</summary>
		public IReadOnlyList<object> Path;

		/// <summary>A mark at a line and column over some characters.</summary>
		public static CodeMark At(int line, int column, int length, string message, CodeMarkLevel level = CodeMarkLevel.Error)
		{
			return new CodeMark { Line = line, Column = column, Length = length, Message = message, Level = level };
		}

		/// <summary>A mark on a part of a JSON text (its line, wherever it is as the text is typed).</summary>
		public static CodeMark OnPart(IReadOnlyList<object> path, string message, CodeMarkLevel level = CodeMarkLevel.Error)
		{
			return new CodeMark { Path = path ?? Array.Empty<object>(), Message = message, Level = level };
		}
	}

	/// <summary>A word a formula's completion list offers: the text put in place of the word typed (its sign included: %name, #Stat, a function with its brackets), what it stands for (or null), and its kind (for its colour).</summary>
	public struct CodeChoice
	{
		/// <summary>The text put in.</summary>
		public string Text;

		/// <summary>What it stands for, small beside it, or null.</summary>
		public string Note;

		/// <summary>Its kind.</summary>
		public CodeWordKind Kind;
	}

	/// <summary>What a code box is made with (CodeBox.Make): its language and text, its size, which helpers it shows, and what it calls.</summary>
	public sealed class CodeBoxOptions
	{
		/// <summary>The language of its text.</summary>
		public CodeLanguage Language = CodeLanguage.Json;

		/// <summary>The text it opens with.</summary>
		public string Text = "";

		/// <summary>The text Undo my changes goes back to (null: Text): what it held when it opened, kept by the caller across the screen laying it out again.</summary>
		public string Original;

		/// <summary>Its letters' size, in canvas units (the canvas scales with the UI size).</summary>
		public float TextSize = 15f;

		/// <summary>The fewest lines it shows.</summary>
		public int LeastLines = 3;

		/// <summary>The tallest it grows with its text before it scrolls, in canvas units (0: no limit).</summary>
		public float MostHeight = 380f;

		/// <summary>A height it keeps whatever its text (0: it grows with its text): the Bigger dialog's.</summary>
		public float Height;

		/// <summary>Whether its lines are numbered.</summary>
		public bool LineNumbers = true;

		/// <summary>Whether it shows its helpers under it: Format (JSON), Copy, Undo my changes, Bigger.</summary>
		public bool Tools = true;

		/// <summary>Whether its Bigger button shows (with Tools).</summary>
		public bool Bigger = true;

		/// <summary>Whether it can only be read (and copied): a script shown with its compile errors.</summary>
		public bool ReadOnly;

		/// <summary>The Bigger dialog's title (null: As JSON's words).</summary>
		public string Title;

		/// <summary>What it shows while empty.</summary>
		public string Hint;

		/// <summary>Called with its text when typing ends with a change that reads (JSON: OrderedJson reads it), and by Format and Undo my changes: null when it was taken, else why not (said under the box, nothing changed).</summary>
		public Func<string, string> Apply;

		/// <summary>Called with its text as each change is typed.</summary>
		public Action<string> Typing;

		/// <summary>Marks for its text as it is typed (a formula's grammar fault at its place), or null.</summary>
		public Func<string, IEnumerable<CodeMark>> Check;

		/// <summary>A formula's completion: the words of a kind starting with what is typed (or holding it), or null for none.</summary>
		public Func<CodeWordKind, string, IEnumerable<CodeChoice>> Complete;

		/// <summary>What the text means where the pointer rests (its text and the place under the pointer, from 0), shown as a tooltip; null or empty: none (a JSON key's help).</summary>
		public Func<string, int, string> Hover;
	}

	/// <summary>The program's code box, used wherever technical text is typed (Advanced's JSON, a look's file, a formula or condition, later a unit's file and a mod's C#): the code font (DejaVu Sans Mono) at the UI's scale, keys, strings, numbers, words and brackets in the theme's colours (CodeSyntax), line numbers with the caret's line marked, the bracket paired with the one at the caret marked; typing as a code editor (CodeEdit: Tab indents, Enter keeps the indent, brackets close themselves) with its own Undo and Redo until its text is applied (the screen's Undo after); a JSON mistake marked at its line and column with its message beside that line, and marks given from outside (Advanced's problems, on the line of the part they are about); growing with its text to a height, then scrolling (the wheel going to the panel unless it is typed in); Format, Copy, Undo my changes and Bigger (CodeBoxDialog, with Find) under it. A formula is one line that wraps, coloured by %names, #stats, functions and numbers, with a completion list as it is typed and its grammar's fault marked at its place. API for other screens: Make with CodeBoxOptions, Text, SetMarks, Reads, Mistake, Format, UndoAll, OpenBigger.</summary>
	public sealed class CodeBox : MonoBehaviour
	{
		/// <summary>The room between the line numbers and the text, in canvas units.</summary>
		public const float GutterGap = 8f;

		/// <summary>The least width a message beside its line keeps after the line's end before it moves to the box's right edge over the line, in canvas units.</summary>
		public const float MessageLeast = 150f;

		/// <summary>What stands for a message beside a line too long to leave it room (the message itself on hover, and in the list under the box): the code box never covers the text it is about.</summary>
		public const string MessageMark = "!";

		/// <summary>The room above and below a code box's text, in canvas units.</summary>
		public const float Inset = 6f;

		private CodeBoxOptions options;

		private CodeBoxField field;

		private RectTransform face;

		private RectTransform area;

		private RectTransform gutter;

		private TextMeshProUGUI numbers;

		private RectTransform marks;

		private RectTransform messages;

		private TextMeshProUGUI status;

		private LayoutElement size;

		private ThemedButton formatButton;

		private ThemedButton copyButton;

		private ThemedButton undoAllButton;

		private ThemedButton biggerButton;

		private CodeCompletion completion;

		private readonly CodeHistory history = new CodeHistory();

		private readonly Dictionary<CodeToken, Color32> palette = new Dictionary<CodeToken, Color32>();

		private readonly List<Image> markPool = new List<Image>();

		private readonly List<(Image back, TextMeshProUGUI text)> messagePool = new List<(Image, TextMeshProUGUI)>();

		private readonly List<CodeMark> outside = new List<CodeMark>();

		private readonly List<CodeMark> shown = new List<CodeMark>();

		private readonly List<(int start, int length)> found = new List<(int, int)>();

		private CodeToken[] kinds = new CodeToken[0];

		private string kindsOf;

		private string applied;

		private string original;

		private string refused;

		private CodeState last;

		private bool restoring;

		private string drawnSignature;

		private float topInset;

		private float bottomInset;

		private int swallowFrame = -1;

		private char swallowCharacter;

		private int foundAt = -1;

		/// <summary>The text field it types in.</summary>
		public TMP_InputField Field => field;

		/// <summary>The language of its text.</summary>
		public CodeLanguage Language => options.Language;

		/// <summary>What it was made with.</summary>
		public CodeBoxOptions Options => options;

		/// <summary>Its own Undo and Redo while typed in.</summary>
		public CodeHistory History => history;

		/// <summary>Its text and selection now.</summary>
		public CodeState State => field == null ? new CodeState("", 0) : new CodeState(field.text, field.selectionStringAnchorPosition, field.selectionStringFocusPosition);

		/// <summary>The text Undo my changes goes back to.</summary>
		public string Original => original;

		/// <summary>The text last applied (or opened with).</summary>
		public string Applied => applied;

		/// <summary>Why the last change wasn't taken (Apply's words), or null.</summary>
		public string Refused => refused;

		/// <summary>The marks shown now, each on its line (a JSON mistake, the live check's, those given from outside).</summary>
		public IReadOnlyList<CodeMark> Marks => shown;

		/// <summary>The line numbers' text as shown (for tests): a number where each line starts, an empty line where a long one wraps.</summary>
		public string Numbers => numbers != null ? numbers.text : "";

		/// <summary>What the line under the box says (a JSON mistake with its line and column, why a change wasn't taken), or "".</summary>
		public string Status => status != null && status.gameObject.activeSelf ? status.text : "";

		/// <summary>The places found by Find, and which is the current one.</summary>
		public IReadOnlyList<(int start, int length)> Found => found;

		/// <summary>The completion list shown now (empty when closed).</summary>
		public IReadOnlyList<CodeChoice> Choices => completion != null && completion.Open ? completion.Shown : (IReadOnlyList<CodeChoice>)Array.Empty<CodeChoice>();

		/// <summary>The kind of each of its characters (for tests and its colours).</summary>
		public CodeToken[] Kinds
		{
			get
			{
				Recolour();
				return kinds;
			}
		}

		/// <summary>Its text; set from outside, it replaces the text and forgets the box's own Undo (the text applied and Undo my changes' text stay as they are).</summary>
		public string Text
		{
			get => field != null ? field.text : "";
			set
			{
				restoring = true;
				field.text = Shown(value);
				restoring = false;
				history.Clear();
				last = State;
				TextChanged(false);
			}
		}

		/// <summary>Whether its text reads: JSON that OrderedJson reads (anything for other languages).</summary>
		public bool Reads => options.Language != CodeLanguage.Json || CodeJson.Mistake(Text) == null;

		/// <summary>The mistake stopping its JSON from reading, or null.</summary>
		public JsonMistake Mistake => options.Language == CodeLanguage.Json ? CodeJson.Mistake(Text) : null;

		/// <summary>Raised when a change is taken (Apply returned null).</summary>
		public event Action<string> Taken;

		/// <summary>Makes a code box under a parent.</summary>
		public static CodeBox Make(Transform parent, CodeBoxOptions options)
		{
			options = options ?? new CodeBoxOptions();
			StudioTheme theme = StudioTheme.Current;
			VerticalLayoutGroup root = Ui.Column(parent, 4f, null, "Code box");
			CodeBox box = root.gameObject.AddComponent<CodeBox>();
			box.options = options;
			foreach (CodeToken kind in CodeSyntax.Kinds)
			{
				box.palette[kind] = theme.ColorOf(CodeSyntax.Role(kind));
			}
			box.Build(root.transform, theme);
			return box;
		}

		private static string Shown(string text)
		{
			return CodeEdit.Spaced(text);
		}

		private void Build(Transform root, StudioTheme theme)
		{
			bool formula = options.Language == CodeLanguage.Formula;
			face = Ui.Node("Field", root);
			face.gameObject.SetActive(false);
			Image back = face.gameObject.AddComponent<Image>();
			back.sprite = theme.SpriteOf("input");
			back.type = theme.Sliced("input") ? Image.Type.Sliced : Image.Type.Simple;
			size = Ui.Size(back, height: AdvancedFields.FieldHeight, flexibleWidth: 1f);
			size.layoutPriority = 2;
			size.flexibleHeight = 0f;
			TMP_FontAsset code = theme.Code;
			float first = LineFirst(code, options.TextSize);
			topInset = formula ? Mathf.Max(4f, (AdvancedFields.FieldHeight - first) / 2f) : Inset;
			bottomInset = topInset;
			if (options.LineNumbers)
			{
				gutter = Ui.Node("Line numbers", face);
				gutter.anchorMin = new Vector2(0f, 0f);
				gutter.anchorMax = new Vector2(0f, 1f);
				gutter.pivot = new Vector2(0f, 0.5f);
				gutter.gameObject.AddComponent<RectMask2D>();
				numbers = Ui.Text(gutter, "", options.TextSize, false, "muted", TextAlignmentOptions.TopRight);
				numbers.font = code;
				numbers.enableWordWrapping = false;
				numbers.richText = true;
				Ui.Stretch(numbers.rectTransform);
			}
			area = Ui.Stretch(Ui.Node("Text area", face), 12f, topInset, 10f, bottomInset);
			area.gameObject.AddComponent<RectMask2D>();
			marks = Ui.Stretch(Ui.Node("Marks", area));
			TextMeshProUGUI placeholder = Ui.Text(area, options.Hint ?? "", options.TextSize, false, "muted", TextAlignmentOptions.TopLeft);
			placeholder.enableWordWrapping = true;
			placeholder.richText = false;
			Ui.Stretch(placeholder.rectTransform);
			TextMeshProUGUI text = Ui.Text(area, "", options.TextSize, false, "text", TextAlignmentOptions.TopLeft);
			text.font = code;
			text.enableWordWrapping = true;
			text.richText = false;
			Ui.Stretch(text.rectTransform);
			text.OnPreRenderText += Paint;
			messages = Ui.Stretch(Ui.Node("Messages", area));
			field = face.gameObject.AddComponent<CodeBoxField>();
			field.Box = this;
			field.targetGraphic = back;
			field.textViewport = area;
			field.textComponent = text;
			field.placeholder = placeholder;
			field.fontAsset = code;
			field.pointSize = options.TextSize;
			field.richText = false;
			field.caretWidth = 2;
			field.customCaretColor = true;
			field.caretColor = theme.ColorOf("text");
			field.lineType = formula ? TMP_InputField.LineType.MultiLineSubmit : TMP_InputField.LineType.MultiLineNewline;
			field.onFocusSelectAll = false;
			field.restoreOriginalTextOnEscape = false;
			field.readOnly = options.ReadOnly;
			Color selection = theme.ColorOf("accent");
			selection.a = 0.35f;
			field.selectionColor = selection;
			field.text = Shown(options.Text);
			applied = field.text;
			original = options.Original != null ? Shown(options.Original) : applied;
			field.onSelect.AddListener(t => back.sprite = theme.SpriteOf("input_focused"));
			field.onDeselect.AddListener(t => back.sprite = theme.SpriteOf("input"));
			field.onValueChanged.AddListener(Typed);
			field.onEndEdit.AddListener(t => Commit());
			if (options.Hover != null)
			{
				Ui.Tooltip(face, () => options.Hover(Text, PlaceAt(Input.mousePosition)));
			}
			face.gameObject.SetActive(true);
			if (formula)
			{
				completion = CodeCompletion.Make(this, face, code);
			}
			status = Ui.Text(root, "", 15f, false, "error");
			status.richText = false;
			status.gameObject.SetActive(false);
			if (options.Tools)
			{
				Tools(root);
			}
			last = State;
			TextChanged();
		}

		/// <summary>The helpers under the box: Format (JSON), Copy, Undo my changes, Bigger.</summary>
		private void Tools(Transform root)
		{
			FlowLayout bar = SentenceView.Flow(root, "Code tools");
			bar.wordGap = 6f;
			bar.lineGap = 6f;
			if (options.Language == CodeLanguage.Json && !options.ReadOnly)
			{
				formatButton = AdvancedFields.Small(bar.transform, StudioText.Get("code_box.format"), Format, "text", 15f);
				Ui.WhyDisabled(formatButton, () => StudioText.Sentence(StudioText.Get("code_box.why.no_format")));
			}
			copyButton = AdvancedFields.Small(bar.transform, StudioText.Get("code_box.copy"), CopyAll, "text", 15f);
			if (!options.ReadOnly)
			{
				undoAllButton = AdvancedFields.Small(bar.transform, StudioText.Get("code_box.undo_all"), UndoAll, "text", 15f);
				Ui.WhyDisabled(undoAllButton, () => StudioText.Sentence(StudioText.Get("code_box.why.no_changes")));
			}
			if (options.Bigger)
			{
				biggerButton = AdvancedFields.Small(bar.transform, StudioText.Get("code_box.bigger"), OpenBigger, "slotNumber", 15f);
			}
		}

		/// <summary>The height of a line of text in a font at a size (its first line's, as TMP lays it out).</summary>
		private static float LineFirst(TMP_FontAsset font, float pointSize)
		{
			if (font == null || font.faceInfo.pointSize <= 0)
			{
				return pointSize * 1.3f;
			}
			float scale = pointSize / font.faceInfo.pointSize;
			return (font.faceInfo.ascentLine - font.faceInfo.descentLine) * scale;
		}

		/// <summary>The place in its text under a point on the screen (from 0; -1 when it isn't over a letter's line).</summary>
		public int PlaceAt(Vector2 screen)
		{
			TMP_Text text = field != null ? field.textComponent : null;
			if (text == null || text.textInfo == null || text.textInfo.characterCount == 0)
			{
				return -1;
			}
			Canvas canvas = text.canvas;
			Camera camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
			int line = TMP_TextUtilities.FindIntersectingLine(text, screen, camera);
			if (line < 0 || line >= text.textInfo.lineCount)
			{
				return -1;
			}
			TMP_LineInfo info = text.textInfo.lineInfo[line];
			int first = Mathf.Clamp(info.firstCharacterIndex, 0, text.textInfo.characterCount - 1);
			int nearest = TMP_TextUtilities.FindNearestCharacterOnLine(text, screen, line, camera, false);
			int at = nearest >= 0 && nearest < text.textInfo.characterCount ? nearest : first;
			return Mathf.Min(text.textInfo.characterInfo[at].index, Text.Length);
		}

		/// <summary>Sets the marks given from outside (Advanced's problems on their parts' lines, a script's compile errors), shown with the box's own.</summary>
		public void SetMarks(IEnumerable<CodeMark> given)
		{
			outside.Clear();
			outside.AddRange(given ?? Enumerable.Empty<CodeMark>());
			Remark();
		}

		/// <summary>A key pressed in its field (CodeBoxField): the completion list's keys, its own Undo and Redo, Find, and a code editor's typing; true when it used it.</summary>
		public bool Key(Event key)
		{
			bool control = (key.modifiers & (EventModifiers.Control | EventModifiers.Command)) != 0;
			bool shift = (key.modifiers & EventModifiers.Shift) != 0;
			bool alt = (key.modifiers & EventModifiers.Alt) != 0;
			if (key.keyCode == KeyCode.None && key.character != '\0' && swallowFrame == Time.frameCount && key.character == swallowCharacter)
			{
				swallowFrame = -1;
				return true;
			}
			if (completion != null && completion.Open)
			{
				switch (key.keyCode)
				{
					case KeyCode.UpArrow:
						completion.Move(-1);
						return true;
					case KeyCode.DownArrow:
						completion.Move(1);
						return true;
					case KeyCode.Tab:
					case KeyCode.Return:
					case KeyCode.KeypadEnter:
						Swallow(key.keyCode == KeyCode.Tab ? '\t' : '\n', key);
						Accept(completion.Picked);
						return true;
					case KeyCode.Escape:
						completion.Hide();
						return true;
				}
			}
			if (control && !alt)
			{
				switch (key.keyCode)
				{
					case KeyCode.Z:
						return shift ? Redo() || true : Undo() || true;
					case KeyCode.Y:
						return Redo() || true;
					case KeyCode.F:
						if (Finding != null)
						{
							Finding();
							return true;
						}
						return false;
					case KeyCode.V:
						if (options.ReadOnly)
						{
							return false;
						}
						Paste(GUIUtility.systemCopyBuffer);
						return true;
					default:
						return false;
				}
			}
			if (options.ReadOnly || alt)
			{
				return false;
			}
			if ((key.keyCode == KeyCode.Tab || key.keyCode == KeyCode.None && key.character == '\t') && options.Language != CodeLanguage.Formula)
			{
				Swallow('\t', key);
				Perform(CodeEdit.Tab(State, shift));
				return true;
			}
			bool enter = key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter || key.keyCode == KeyCode.None && (key.character == '\n' || key.character == '\r');
			if (enter && options.Language != CodeLanguage.Formula)
			{
				Swallow('\n', key);
				CodeState? line = CodeEdit.NewLine(State, options.Language);
				if (line.HasValue)
				{
					Perform(line.Value);
				}
				return true;
			}
			if (key.keyCode == KeyCode.Backspace)
			{
				CodeState? taken = CodeEdit.Backspace(State, options.Language);
				if (taken.HasValue)
				{
					Swallow('\b', key);
					Perform(taken.Value);
					return true;
				}
				return false;
			}
			if (key.character != '\0' && !control && !char.IsControl(key.character))
			{
				CodeState? typed = CodeEdit.Typed(State, key.character, options.Language);
				if (typed.HasValue)
				{
					Perform(typed.Value);
					return true;
				}
			}
			return false;
		}

		/// <summary>Puts a text in place of the selection as one change (Ctrl+V: TMP's own paste typed it a letter at a time), its tabs as the indent's spaces, a formula's new lines as spaces.</summary>
		public void Paste(string text)
		{
			string put = CodeEdit.Spaced(text ?? "");
			if (options.Language == CodeLanguage.Formula)
			{
				put = put.Replace('\n', ' ');
			}
			CodeState state = State;
			Perform(new CodeState(state.Text.Substring(0, state.Start) + put + state.Text.Substring(state.End), state.Start + put.Length), false);
		}

		/// <summary>After a key handled by its key code, its character coming in an event of its own in the same frame is dropped (Unity sends some keys as two events).</summary>
		private void Swallow(char character, Event key)
		{
			if (key.keyCode != KeyCode.None && (key.character == '\0' || key.character == character))
			{
				swallowFrame = Time.frameCount;
				swallowCharacter = key.character == '\0' ? character : '\0';
			}
		}

		/// <summary>Called by Ctrl+F in its field (the Bigger dialog's Find), or null.</summary>
		public Action Finding;

		/// <summary>Puts a typed change in its field (the text and its selection), as one change of its own Undo; offer: the completion list follows the word typed (not after a word put in from it, Format or Undo my changes).</summary>
		public void Perform(CodeState next, bool offer = true)
		{
			CodeState before = State;
			Put(next);
			history.Changed(before, State, false);
			last = State;
			TextChanged(offer);
		}

		/// <summary>Sets the field's text and selection without noting a change.</summary>
		private void Put(CodeState next)
		{
			restoring = true;
			field.text = next.Text;
			field.selectionStringAnchorPosition = next.Anchor;
			field.selectionStringFocusPosition = next.Caret;
			restoring = false;
			if (field.isFocused)
			{
				field.ForceLabelUpdate();
			}
		}

		/// <summary>Goes back one change of its own (while typed in, before it is applied); whether there was one.</summary>
		public bool Undo()
		{
			CodeState? back = history.Undo(State);
			if (!back.HasValue)
			{
				return false;
			}
			Put(back.Value);
			last = State;
			TextChanged(false);
			return true;
		}

		/// <summary>Does its last change undone again; whether there was one.</summary>
		public bool Redo()
		{
			CodeState? again = history.Redo(State);
			if (!again.HasValue)
			{
				return false;
			}
			Put(again.Value);
			last = State;
			TextChanged(false);
			return true;
		}

		/// <summary>A change typed into the field (TMP's): noted for its own Undo, then the box follows it.</summary>
		private void Typed(string text)
		{
			if (restoring)
			{
				return;
			}
			history.Changed(last, State, field.TypingKey);
			last = State;
			TextChanged();
		}

		/// <summary>After each change: the colours, marks, line numbers and height follow, the caller is told; offer: the completion list follows the word typed (else it closes).</summary>
		private void TextChanged(bool offer = true)
		{
			refused = null;
			kindsOf = null;
			Remark();
			options.Typing?.Invoke(Text);
			if (copyButton != null && copyButton.label != null)
			{
				copyButton.label.text = StudioText.Get("code_box.copy");
			}
			Refresh();
			if (offer)
			{
				Complete();
			}
			else
			{
				completion?.Hide();
			}
		}

		/// <summary>Works out the marks shown: a JSON mistake (at its line and column, worded), the live check's, those given from outside (on a part's line when they name one).</summary>
		private void Remark()
		{
			shown.Clear();
			string text = Text;
			if (options.Language == CodeLanguage.Json)
			{
				JsonMistake mistake = CodeJson.Mistake(text);
				if (mistake != null)
				{
					shown.Add(CodeMark.At(mistake.Line, mistake.Column, 1, Words(mistake)));
				}
			}
			if (options.Check != null)
			{
				shown.AddRange(options.Check(text) ?? Enumerable.Empty<CodeMark>());
			}
			Dictionary<string, int> lines = outside.Any(m => m.Path != null) ? CodeJson.Lines(text) : null;
			foreach (CodeMark mark in outside)
			{
				CodeMark placed = mark;
				if (mark.Path != null)
				{
					placed.Line = CodeJson.LineOf(lines, mark.Path);
					placed.Column = 0;
					placed.Length = 0;
				}
				shown.Add(placed);
			}
			drawnSignature = null;
		}

		/// <summary>A JSON mistake in the language in use.</summary>
		public static string Words(JsonMistake mistake)
		{
			switch (mistake.Code)
			{
				case JsonMistake.After:
					return StudioText.Get("code_box.json.after");
				case JsonMistake.EndValue:
					return StudioText.Get("code_box.json.end_value");
				case JsonMistake.Number:
					return StudioText.Get("code_box.json.number", ("value", mistake.Value ?? ""));
				case JsonMistake.Unexpected:
					return StudioText.Get("code_box.json.unexpected", ("value", mistake.Value ?? ""));
				case JsonMistake.Key:
					return StudioText.Get("code_box.json.key");
				case JsonMistake.Colon:
					return StudioText.Get("code_box.json.colon", ("value", mistake.Value ?? ""));
				case JsonMistake.EndObject:
					return StudioText.Get("code_box.json.end_object");
				case JsonMistake.CommaObject:
					return StudioText.Get("code_box.json.comma_object");
				case JsonMistake.EndList:
					return StudioText.Get("code_box.json.end_list");
				case JsonMistake.CommaList:
					return StudioText.Get("code_box.json.comma_list");
				case JsonMistake.Escape:
					return StudioText.Get("code_box.json.escape");
				default:
					return StudioText.Get("code_box.json.string_end");
			}
		}

		/// <summary>The marks given from outside (SetMarks).</summary>
		public IReadOnlyList<CodeMark> Given => outside;

		/// <summary>Says under the box why a change wasn't taken (until the text changes again).</summary>
		public void Say(string why)
		{
			refused = why;
			ShowStatus();
		}

		/// <summary>Takes the text when typing ends with a change: JSON only when it reads (its mistake said under it otherwise); Apply's refusal said under it.</summary>
		public void Commit()
		{
			completion?.Hide();
			string text = Text;
			if (options.Apply == null || text == applied || options.ReadOnly)
			{
				ShowStatus();
				return;
			}
			if (!Reads)
			{
				ShowStatus();
				return;
			}
			string why = options.Apply(text);
			if (why == null)
			{
				applied = text;
				history.Clear();
				refused = null;
				Taken?.Invoke(text);
			}
			else
			{
				refused = why;
			}
			if (this != null && status != null)
			{
				ShowStatus();
			}
		}

		/// <summary>The line under the box: why a change wasn't taken, else a JSON mistake with its line and column, else nothing.</summary>
		private void ShowStatus()
		{
			if (status == null)
			{
				return;
			}
			string said = refused;
			if (said == null && options.Language == CodeLanguage.Json)
			{
				JsonMistake mistake = CodeJson.Mistake(Text);
				if (mistake != null)
				{
					said = StudioText.Get("code_box.mistake", ("line", mistake.Line), ("column", mistake.Column), ("why", Words(mistake)));
				}
			}
			status.text = said ?? "";
			status.gameObject.SetActive(!string.IsNullOrEmpty(said));
			if (formatButton != null)
			{
				formatButton.interactable = Reads;
			}
			if (undoAllButton != null)
			{
				undoAllButton.interactable = Text != original;
			}
		}

		/// <summary>Indents its JSON neatly (it must read) and takes it.</summary>
		public void Format()
		{
			if (options.Language != CodeLanguage.Json || !Reads)
			{
				return;
			}
			string neat = CodeEdit.Format(Text);
			if (neat != Text)
			{
				Perform(new CodeState(neat, 0), false);
			}
			Commit();
		}

		/// <summary>Copies its whole text to the clipboard (the button then says so until the text changes).</summary>
		public void CopyAll()
		{
			GUIUtility.systemCopyBuffer = Text;
			if (copyButton != null && copyButton.label != null)
			{
				copyButton.label.text = StudioText.Get("code_box.copied");
			}
		}

		/// <summary>Takes it back to what it held when it opened (Original), and takes that.</summary>
		public void UndoAll()
		{
			if (Text == original)
			{
				return;
			}
			Perform(new CodeState(original, 0), false);
			Commit();
		}

		/// <summary>Opens it full size in a dialog with Find (CodeBoxDialog), its text as typed and its marks; Apply there takes it.</summary>
		public void OpenBigger()
		{
			StudioApp app = GetComponentInParent<StudioApp>();
			if (app == null)
			{
				return;
			}
			Commit();
			app.ShowDialog(new CodeBoxDialog(this));
		}

		/// <summary>Called by its field as it gives up the keyboard: the completion list closes.</summary>
		public void Leaving()
		{
			completion?.Hide();
		}

		private readonly List<Action> later = new List<Action>();

		/// <summary>Does something on the next frame (after TMP's work: giving another field the keyboard once this one has let it go).</summary>
		public void Later(Action act)
		{
			if (act != null)
			{
				later.Add(act);
			}
		}

		/// <summary>Called by its field after TMP's work each frame: what was asked for Later, then its height, line numbers and marks follow its text, its scroll and the caret.</summary>
		public void AfterField()
		{
			if (later.Count > 0)
			{
				List<Action> due = new List<Action>(later);
				later.Clear();
				foreach (Action act in due)
				{
					act();
				}
			}
			if (!field.isFocused && completion != null && completion.Open)
			{
				completion.Hide();
			}
			CodeState now = State;
			if (!now.Equals(last) && now.Text == last.Text)
			{
				last = now;
				if (completion != null && completion.Open)
				{
					Complete();
				}
			}
			Refresh();
		}

		/// <summary>Lays the box out from its text now: its colours, height, line numbers and marks (each frame from its field, and at once for tests and pictures).</summary>
		public void Refresh()
		{
			if (field == null || field.textComponent == null || area == null)
			{
				return;
			}
			Fit();
			TMP_Text text = field.textComponent;
			if (text.text != Text + "\u200b")
			{
				return;
			}
			string signature = Signature();
			if (signature == drawnSignature)
			{
				return;
			}
			drawnSignature = signature;
			if (text.textInfo == null || text.textInfo.characterCount != Text.Length + 1)
			{
				text.ForceMeshUpdate();
			}
			LineNumbers();
			DrawMarks();
			ShowStatus();
		}

		/// <summary>What the marks depend on: the text, the caret, the scroll, the size, the marks, the finds.</summary>
		private string Signature()
		{
			RectTransform text = field.textComponent.rectTransform;
			return Text.GetHashCode() + "|" + Text.Length + "|" + field.selectionStringAnchorPosition + "|" + field.selectionStringFocusPosition + "|" + field.isFocused + "|" + text.anchoredPosition.y.ToString("0.0") + "|" + area.rect.width.ToString("0") + "|" + area.rect.height.ToString("0") + "|" + shown.Count + "|" + string.Join(",", shown.Select(m => m.Line)) + "|" + found.Count + "|" + foundAt;
		}

		/// <summary>The height it wants: its text's at its width, between its fewest lines and its tallest (or its fixed height).</summary>
		private void Fit()
		{
			float width = area.rect.width;
			TMP_Text text = field.textComponent;
			(float first, float pitch) = StudioTextField.LineSizes(text);
			float wanted;
			if (options.Height > 0f)
			{
				wanted = options.Height;
			}
			else
			{
				float content = first;
				if (width > 1f)
				{
					content = Mathf.Max(first, text.GetPreferredValues(Text + "\u200b", width, 0f).y);
				}
				else
				{
					content = first + pitch * (Text.Count(c => c == '\n'));
				}
				float least = first + pitch * Mathf.Max(0, options.LeastLines - 1);
				wanted = Mathf.Max(content, least) + topInset + bottomInset + 1f;
				if (options.MostHeight > 0f)
				{
					wanted = Mathf.Min(wanted, Mathf.Max(options.MostHeight, least + topInset + bottomInset + 1f));
				}
			}
			if (Mathf.Abs(size.preferredHeight - wanted) > 0.5f)
			{
				size.preferredHeight = wanted;
				size.minHeight = wanted;
				LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
			}
		}

		/// <summary>The line numbers: a number where each line starts (in a mark's colour on a marked line), nothing where a long line wraps; the gutter as wide as the most digits, scrolled with the text.</summary>
		private void LineNumbers()
		{
			if (numbers == null)
			{
				area.offsetMin = new Vector2(12f, area.offsetMin.y);
				return;
			}
			TMP_Text text = field.textComponent;
			TMP_TextInfo info = text.textInfo;
			string value = Text;
			int lineCount = value.Count(c => c == '\n') + 1;
			int digits = Mathf.Max(2, lineCount.ToString().Length);
			float digit = numbers.GetPreferredValues("0").x;
			float width = digits * digit + 4f;
			gutter.offsetMin = new Vector2(6f, area.offsetMin.y);
			gutter.offsetMax = new Vector2(6f + width, -topInset);
			float left = 6f + width + GutterGap;
			if (Mathf.Abs(area.offsetMin.x - left) > 0.5f)
			{
				area.offsetMin = new Vector2(left, area.offsetMin.y);
				field.ForceLabelUpdate();
			}
			Dictionary<int, CodeMarkLevel> marked = new Dictionary<int, CodeMarkLevel>();
			foreach (CodeMark mark in shown)
			{
				if (!marked.TryGetValue(mark.Line, out CodeMarkLevel level) || mark.Level == CodeMarkLevel.Error)
				{
					marked[mark.Line] = mark.Level;
				}
			}
			int caretLine = CodeEdit.LineAndColumn(value, field.selectionStringFocusPosition).line;
			StringBuilder built = new StringBuilder();
			int logical = 0;
			int visual = info != null ? info.lineCount : 0;
			if (visual == 0)
			{
				for (int i = 1; i <= lineCount; i++)
				{
					Number(built, i, marked, caretLine);
				}
			}
			for (int n = 0; n < visual; n++)
			{
				int firstChar = info.lineInfo[n].firstCharacterIndex;
				int at = firstChar < info.characterCount ? info.characterInfo[firstChar].index : value.Length;
				bool starts = n == 0 || at <= 0 || at > value.Length || value[at - 1] == '\n';
				if (starts)
				{
					logical++;
					Number(built, logical, marked, caretLine);
				}
				else
				{
					built.Append('\n');
				}
			}
			if (built.Length > 0)
			{
				built.Length--;
			}
			numbers.text = built.ToString();
			numbers.rectTransform.anchoredPosition = new Vector2(0f, text.rectTransform.anchoredPosition.y);
		}

		/// <summary>One line's number (coloured when the line is marked, brighter on the caret's line).</summary>
		private void Number(StringBuilder built, int line, Dictionary<int, CodeMarkLevel> marked, int caretLine)
		{
			string colour = marked.TryGetValue(line, out CodeMarkLevel level) ? (level == CodeMarkLevel.Error ? "error" : "slotStatus") : line == caretLine && field.isFocused ? "text" : null;
			if (colour != null)
			{
				built.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(StudioTheme.Current.ColorOf(colour))).Append('>').Append(line).Append("</color>\n");
			}
			else
			{
				built.Append(line).Append('\n');
			}
		}

		/// <summary>Draws its marks under the text: the caret's line, the bracket paired with the one at the caret, each mark's characters (or line) tinted and underlined with its message beside its line, the places found.</summary>
		private void DrawMarks()
		{
			int used = 0;
			int messagesUsed = 0;
			TMP_Text text = field.textComponent;
			TMP_TextInfo info = text.textInfo;
			if (info == null || info.characterCount == 0 || info.lineCount == 0)
			{
				Hide(used, messagesUsed);
				return;
			}
			string value = Text;
			StudioTheme theme = StudioTheme.Current;
			float width = area.rect.width;
			if (field.isFocused)
			{
				int caret = field.selectionStringFocusPosition;
				(int from, int to) = LineRange(value, caret);
				Row(ref used, from, to, theme.ColorOf("codeLine"));
				Recolour();
				(int at, int match) = CodeSyntax.Match(value, caret, kinds);
				if (at >= 0 && match >= 0)
				{
					Characters(ref used, at, 1, theme.ColorOf("codeMatch"), false);
					Characters(ref used, match, 1, theme.ColorOf("codeMatch"), false);
				}
			}
			for (int i = 0; i < found.Count; i++)
			{
				Color tint = theme.ColorOf(i == foundAt ? "codeMatch" : "codeFound");
				Characters(ref used, found[i].start, found[i].length, tint, false);
			}
			foreach (IGrouping<int, CodeMark> line in shown.GroupBy(m => m.Line))
			{
				int start = CodeEdit.PlaceOf(value, line.Key, 1);
				if (start > value.Length || line.Key > value.Count(c => c == '\n') + 1)
				{
					continue;
				}
				bool error = line.Any(m => m.Level == CodeMarkLevel.Error);
				Color colour = theme.ColorOf(error ? "error" : "slotStatus");
				Color tint = colour;
				tint.a = 0.14f;
				foreach (CodeMark mark in line)
				{
					if (mark.Column > 0)
					{
						int at = CodeEdit.PlaceOf(value, mark.Line, mark.Column);
						Characters(ref used, at, Mathf.Max(1, mark.Length), tint, true, colour);
					}
					else
					{
						(int from, int to) = LineRange(value, start);
						Row(ref used, from, to, tint);
					}
				}
				Message(ref messagesUsed, value, start, string.Join("  ·  ", line.Select(m => m.Message).Where(m => !string.IsNullOrEmpty(m)).Distinct()), colour, width);
			}
			Hide(used, messagesUsed);
		}

		/// <summary>The first and last places of the line holding a place.</summary>
		private static (int from, int to) LineRange(string text, int at)
		{
			int from = CodeEdit.LineStart(text, at);
			int to = text.IndexOf('\n', from);
			return (from, to < 0 ? text.Length : to);
		}

		/// <summary>The text's visual line holding a place (its character's, the last one's past the end).</summary>
		private int VisualLine(int place)
		{
			TMP_TextInfo info = field.textComponent.textInfo;
			int index = Mathf.Clamp(place, 0, info.characterCount - 1);
			return Mathf.Clamp(info.characterInfo[index].lineNumber, 0, info.lineCount - 1);
		}

		/// <summary>The top and bottom of a visual line in the marks' layer, the rows of a text touching one another.</summary>
		private (float top, float bottom) RowOf(int line)
		{
			TMP_Text text = field.textComponent;
			TMP_LineInfo info = text.textInfo.lineInfo[line];
			float pitch = StudioTextField.LineSizes(text).pitch;
			float gap = Mathf.Max(0f, pitch - (info.ascender - info.descender)) / 2f;
			return (Layer(new Vector2(0f, info.ascender + gap)).y, Layer(new Vector2(0f, info.descender - gap)).y);
		}

		/// <summary>A point of the text's own space in the marks' layer.</summary>
		private Vector2 Layer(Vector2 point)
		{
			return marks.InverseTransformPoint(field.textComponent.rectTransform.TransformPoint(point));
		}

		/// <summary>Tints the rows of a line from one place to another across the box.</summary>
		private void Row(ref int used, int from, int to, Color tint)
		{
			int first = VisualLine(from);
			int lastLine = VisualLine(Mathf.Max(from, to));
			float top = RowOf(first).top;
			float bottom = RowOf(lastLine).bottom;
			Rect layer = marks.rect;
			Place(Mark(used++), new Rect(layer.xMin, bottom, layer.width, top - bottom), tint);
		}

		/// <summary>Tints characters (each visual line they cross), underlined in a colour when asked; a place past its line's end gets a block a character wide.</summary>
		private void Characters(ref int used, int start, int length, Color tint, bool underline, Color line = default)
		{
			TMP_TextInfo info = field.textComponent.textInfo;
			string value = Text;
			float advance = field.textComponent.GetPreferredValues("0").x;
			int end = Mathf.Min(start + length, value.Length);
			if (start >= value.Length || value[start] == '\n')
			{
				int visual = VisualLine(start);
				(float top, float bottom) = RowOf(visual);
				float x = Layer(new Vector2(info.characterInfo[Mathf.Clamp(start, 0, info.characterCount - 1)].origin, 0f)).x;
				Rect block = new Rect(x, bottom, advance, top - bottom);
				Place(Mark(used++), block, tint);
				if (underline)
				{
					Place(Mark(used++), new Rect(block.xMin, block.yMin, block.width, 2f), line);
				}
				return;
			}
			int i = start;
			while (i < end)
			{
				int visual = VisualLine(i);
				int stop = i;
				while (stop + 1 < end && VisualLine(stop + 1) == visual && value[stop + 1] != '\n')
				{
					stop++;
				}
				(float top, float bottom) = RowOf(visual);
				float left = Layer(new Vector2(info.characterInfo[i].origin, 0f)).x;
				float right = Layer(new Vector2(info.characterInfo[stop].xAdvance, 0f)).x;
				if (right - left < 2f)
				{
					right = left + advance;
				}
				Rect box = new Rect(left, bottom, right - left, top - bottom);
				Place(Mark(used++), box, tint);
				if (underline)
				{
					Place(Mark(used++), new Rect(box.xMin, box.yMin, box.width, 2f), line);
				}
				i = stop + 1;
				while (i < end && value[i] == '\n')
				{
					i++;
				}
			}
		}

		/// <summary>A message beside a line: after the line's last character, cut with "…" to the room there (whole on hover); where the line leaves less than MessageLeast, a mark (MessageMark) after it, the message on hover, so the text is never covered.</summary>
		private void Message(ref int used, string value, int lineStart, string message, Color colour, float width)
		{
			if (string.IsNullOrEmpty(message))
			{
				return;
			}
			(int from, int to) = LineRange(value, lineStart);
			int lastChar = to > from ? to - 1 : from;
			int visual = VisualLine(to > from ? lastChar : from);
			(float top, float bottom) = RowOf(visual);
			TMP_TextInfo info = field.textComponent.textInfo;
			float end = to > from && lastChar < info.characterCount ? Layer(new Vector2(info.characterInfo[lastChar].xAdvance, 0f)).x : marks.rect.xMin;
			(Image back, TextMeshProUGUI said) = MessageAt(used++);
			said.color = colour;
			float whole = said.GetPreferredValues(message).x + 4f;
			float gap = field.textComponent.GetPreferredValues("00").x;
			Rect layer = marks.rect;
			float x = end + gap;
			float room = layer.xMax - x - 12f;
			float wide;
			if (room >= Mathf.Min(whole, MessageLeast))
			{
				said.text = message;
				wide = Mathf.Min(whole, room);
			}
			else
			{
				said.text = MessageMark;
				wide = said.GetPreferredValues(MessageMark).x + 4f;
				x = Mathf.Min(end + gap / 2f, layer.xMax - wide - 12f);
				whole = float.MaxValue;
			}
			float height = Mathf.Max(top - bottom, said.GetPreferredValues("Ag").y + 2f);
			RectTransform rect = back.rectTransform;
			rect.localPosition = new Vector3(x + (wide + 12f) / 2f, (top + bottom) / 2f, 0f);
			rect.sizeDelta = new Vector2(wide + 12f, height);
			RectTransform words = said.rectTransform;
			words.anchorMin = Vector2.zero;
			words.anchorMax = Vector2.one;
			words.offsetMin = new Vector2(8f, 0f);
			words.offsetMax = new Vector2(-4f, 0f);
			Ui.Tooltip(said, whole > wide + 1f ? message : null);
		}

		/// <summary>The marks' tint at an index of the pool, made when needed.</summary>
		private Image Mark(int index)
		{
			while (markPool.Count <= index)
			{
				Image made = Ui.Node("Mark", marks).gameObject.AddComponent<Image>();
				made.raycastTarget = false;
				RectTransform rect = made.rectTransform;
				rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
				markPool.Add(made);
			}
			Image mark = markPool[index];
			mark.gameObject.SetActive(true);
			return mark;
		}

		/// <summary>A message's background and words at an index of the pool, made when needed.</summary>
		private (Image back, TextMeshProUGUI text) MessageAt(int index)
		{
			while (messagePool.Count <= index)
			{
				Image back = Ui.Node("Message", messages).gameObject.AddComponent<Image>();
				back.raycastTarget = true;
				Color fill = StudioTheme.Current.ColorOf("shade");
				fill.a = 0.94f;
				back.color = fill;
				RectTransform rect = back.rectTransform;
				rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
				TextMeshProUGUI words = Ui.Text(back.transform, "", Mathf.Max(12f, options.TextSize - 1f), false, "error", TextAlignmentOptions.MidlineLeft);
				words.enableWordWrapping = false;
				words.overflowMode = TextOverflowModes.Ellipsis;
				words.richText = false;
				messagePool.Add((back, words));
			}
			(Image back, TextMeshProUGUI text) message = messagePool[index];
			message.back.gameObject.SetActive(true);
			return message;
		}

		/// <summary>Places a tint over a rectangle of the marks' layer.</summary>
		private static void Place(Image mark, Rect rect, Color tint)
		{
			mark.color = tint;
			RectTransform transform = mark.rectTransform;
			transform.localPosition = new Vector3(rect.center.x, rect.center.y, 0f);
			transform.sizeDelta = new Vector2(Mathf.Max(1f, rect.width), Mathf.Max(1f, rect.height));
		}

		/// <summary>Hides the pools' pieces past those used.</summary>
		private void Hide(int marksUsed, int messagesUsed)
		{
			for (int i = marksUsed; i < markPool.Count; i++)
			{
				markPool[i].gameObject.SetActive(false);
			}
			for (int i = messagesUsed; i < messagePool.Count; i++)
			{
				messagePool[i].back.gameObject.SetActive(false);
			}
		}

		/// <summary>Works out its characters' kinds again when its text changed.</summary>
		private void Recolour()
		{
			string text = Text;
			if (kindsOf != text)
			{
				kinds = CodeSyntax.Colour(text, options.Language);
				kindsOf = text;
			}
		}

		/// <summary>Colours the laid-out letters (TMP's OnPreRenderText) by their kinds.</summary>
		private void Paint(TMP_TextInfo info)
		{
			if (info == null || field == null)
			{
				return;
			}
			Recolour();
			byte alpha = (byte)Mathf.RoundToInt(255f * field.textComponent.color.a);
			for (int i = 0; i < info.characterCount; i++)
			{
				TMP_CharacterInfo character = info.characterInfo[i];
				if (!character.isVisible || character.index >= kinds.Length)
				{
					continue;
				}
				Color32 colour = palette[kinds[character.index]];
				colour.a = alpha;
				Color32[] colours = info.meshInfo[character.materialReferenceIndex].colors32;
				int vertex = character.vertexIndex;
				if (colours == null || vertex + 3 >= colours.Length)
				{
					continue;
				}
				colours[vertex] = colour;
				colours[vertex + 1] = colour;
				colours[vertex + 2] = colour;
				colours[vertex + 3] = colour;
			}
		}

		/// <summary>The colour its letters of a kind are drawn in (for tests).</summary>
		public Color32 ColourOf(CodeToken kind)
		{
			return palette[kind];
		}

		/// <summary>Finds every place of a text in it (case ignored); the count; the current place is the first after the caret.</summary>
		public int FindAll(string wanted)
		{
			found.Clear();
			foundAt = -1;
			string text = Text;
			if (!string.IsNullOrEmpty(wanted))
			{
				for (int at = text.IndexOf(wanted, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(wanted, at + Math.Max(1, wanted.Length), StringComparison.OrdinalIgnoreCase))
				{
					found.Add((at, wanted.Length));
				}
			}
			drawnSignature = null;
			return found.Count;
		}

		/// <summary>Goes to the next place found (back: the one before), selecting it in the field and scrolling it into view; its number from 0, or -1 when none.</summary>
		public int FindNext(bool back = false)
		{
			if (found.Count == 0)
			{
				foundAt = -1;
				return -1;
			}
			foundAt = foundAt < 0 ? 0 : (foundAt + (back ? found.Count - 1 : 1)) % found.Count;
			(int start, int length) = found[foundAt];
			field.selectionStringAnchorPosition = start;
			field.selectionStringFocusPosition = start + length;
			ScrollTo(start);
			drawnSignature = null;
			return foundAt;
		}

		/// <summary>Scrolls its text by a number of lines (down when more than 0), kept between its first line and its last.</summary>
		public void ScrollBy(float lines)
		{
			TMP_Text text = field.textComponent;
			if (text.textInfo == null || text.textInfo.lineCount == 0)
			{
				text.ForceMeshUpdate();
			}
			float line = text.textInfo != null && text.textInfo.lineCount > 0 ? text.preferredHeight / text.textInfo.lineCount : options.TextSize * 1.3f;
			Vector2 position = text.rectTransform.anchoredPosition;
			float most = Mathf.Max(0f, text.preferredHeight - area.rect.height);
			position.y = Mathf.Clamp(position.y + lines * line, 0f, most);
			text.rectTransform.anchoredPosition = position;
			drawnSignature = null;
		}

		/// <summary>Scrolls its text so the line holding a place shows (the field not typed in: TMP scrolls to the caret itself while it is).</summary>
		public void ScrollTo(int place)
		{
			TMP_Text text = field.textComponent;
			if (text.textInfo == null || text.textInfo.lineCount == 0)
			{
				text.ForceMeshUpdate();
			}
			if (text.textInfo == null || text.textInfo.lineCount == 0)
			{
				return;
			}
			int line = VisualLine(place);
			TMP_LineInfo info = text.textInfo.lineInfo[line];
			float viewTop = area.rect.yMax;
			float viewBottom = area.rect.yMin;
			Vector2 position = text.rectTransform.anchoredPosition;
			float top = area.InverseTransformPoint(text.rectTransform.TransformPoint(new Vector3(0f, info.ascender))).y;
			float bottom = area.InverseTransformPoint(text.rectTransform.TransformPoint(new Vector3(0f, info.descender))).y;
			float shift = 0f;
			if (top > viewTop)
			{
				shift = viewTop - top;
			}
			else if (bottom < viewBottom)
			{
				shift = viewBottom - bottom;
			}
			float most = Mathf.Max(0f, text.preferredHeight - area.rect.height);
			position.y = Mathf.Clamp(position.y + shift, 0f, most);
			text.rectTransform.anchoredPosition = position;
			drawnSignature = null;
		}

		/// <summary>Offers words for the one typed before the caret (a formula's %name, #stat or function), or closes the list.</summary>
		private void Complete()
		{
			if (completion == null || options.Complete == null)
			{
				return;
			}
			if (!field.isFocused)
			{
				completion.Hide();
				return;
			}
			CodeState state = State;
			(CodeWordKind kind, int start, string typed) = state.Selected ? (CodeWordKind.None, 0, "") : CodeSyntax.WordAt(state.Text, state.Caret);
			if (kind == CodeWordKind.None || kind == CodeWordKind.Function && typed.Length < 1)
			{
				completion.Hide();
				return;
			}
			List<CodeChoice> choices = Offered(kind, typed);
			if (choices.Count == 0 || choices.Count == 1 && choices[0].Text == state.Text.Substring(start, state.Caret - start))
			{
				completion.Hide();
				return;
			}
			completion.Show(choices, kind, start, CaretBottom());
		}

		/// <summary>The words offered for one typed: the one that is just what is typed first (Tab keeps it, as %burnt over %burnTurns), then those starting with it, then those holding it, at most CodeCompletion.Most.</summary>
		public List<CodeChoice> Offered(CodeWordKind kind, string typed)
		{
			List<CodeChoice> all = (options.Complete?.Invoke(kind, typed) ?? Enumerable.Empty<CodeChoice>()).ToList();
			string wanted = (typed ?? "").ToLowerInvariant();
			Func<CodeChoice, string> word = c => Bare(c.Text).ToLowerInvariant();
			Func<CodeChoice, bool> exact = c => string.Equals(Bare(c.Text), typed ?? "", StringComparison.Ordinal);
			return all.Where(exact).Concat(all.Where(c => word(c).StartsWith(wanted, StringComparison.Ordinal))).Concat(all.Where(c => !word(c).StartsWith(wanted, StringComparison.Ordinal) && word(c).Contains(wanted))).GroupBy(c => c.Text).Select(g => g.First()).Take(CodeCompletion.Most).ToList();
		}

		/// <summary>A choice's word without its sign and brackets (expr(%name) as name).</summary>
		private static string Bare(string text)
		{
			string bare = text ?? "";
			if (bare.StartsWith("expr(", StringComparison.Ordinal))
			{
				bare = bare.Substring(5);
			}
			return bare.TrimStart('%', '#').TrimEnd(')', '(');
		}

		/// <summary>Puts a choice in place of the word typed before the caret (a function's brackets closed, the caret between them).</summary>
		public void Accept(CodeChoice? choice)
		{
			completion?.Hide();
			if (!choice.HasValue)
			{
				return;
			}
			CodeState state = State;
			(CodeWordKind kind, int start, string typed) = CodeSyntax.WordAt(state.Text, state.Caret);
			if (kind == CodeWordKind.None)
			{
				start = state.Caret;
			}
			if (start > 0 && state.Text[start - 1] == '(' && start >= 5 && state.Text.Substring(start - 5, 5) == "expr(" && choice.Value.Text.StartsWith("expr(", StringComparison.Ordinal))
			{
				start -= 5;
			}
			string put = choice.Value.Text;
			int end = state.Caret;
			int caret = start + put.Length;
			if (put.EndsWith("(", StringComparison.Ordinal))
			{
				bool closed = end < state.Text.Length && state.Text[end] == ')';
				put += closed ? "" : ")";
				caret = start + put.Length - (closed ? 0 : 1);
			}
			Perform(new CodeState(state.Text.Substring(0, start) + put + state.Text.Substring(end), caret), false);
		}

		/// <summary>The bottom left of the caret's line, in world space (where the completion list opens).</summary>
		private Vector3 CaretBottom()
		{
			TMP_Text text = field.textComponent;
			if (text.textInfo == null || text.textInfo.characterCount == 0)
			{
				text.ForceMeshUpdate();
			}
			TMP_TextInfo info = text.textInfo;
			int caret = Mathf.Clamp(field.selectionStringFocusPosition, 0, Mathf.Max(0, info.characterCount - 1));
			if (info.characterCount == 0)
			{
				return face.TransformPoint(new Vector3(face.rect.xMin, face.rect.yMin));
			}
			TMP_CharacterInfo at = info.characterInfo[caret];
			TMP_LineInfo line = info.lineInfo[Mathf.Clamp(at.lineNumber, 0, info.lineCount - 1)];
			return text.rectTransform.TransformPoint(new Vector3(at.origin, line.descender - 4f));
		}
	}
}
