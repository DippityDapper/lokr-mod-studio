using System;
using System.Collections.Generic;
using System.Text;
using Lokr.Studio.Abilities;

namespace Lokr.Studio
{
	/// <summary>A code box's text with its selection: from Anchor (where it started) to Caret (where the caret is); the same place when nothing is selected.</summary>
	public struct CodeState : IEquatable<CodeState>
	{
		/// <summary>A text with its caret (nothing selected).</summary>
		public CodeState(string text, int caret) : this(text, caret, caret)
		{
		}

		/// <summary>A text with a selection from anchor to caret.</summary>
		public CodeState(string text, int anchor, int caret)
		{
			Text = text ?? "";
			Anchor = Math.Max(0, Math.Min(anchor, Text.Length));
			Caret = Math.Max(0, Math.Min(caret, Text.Length));
		}

		/// <summary>The text.</summary>
		public string Text { get; }

		/// <summary>Where the selection started.</summary>
		public int Anchor { get; }

		/// <summary>Where the caret is.</summary>
		public int Caret { get; }

		/// <summary>The selection's start.</summary>
		public int Start => Math.Min(Anchor, Caret);

		/// <summary>The selection's end.</summary>
		public int End => Math.Max(Anchor, Caret);

		/// <summary>Whether something is selected.</summary>
		public bool Selected => Anchor != Caret;

		/// <summary>Whether two states hold the same text and selection.</summary>
		public bool Equals(CodeState other)
		{
			return Text == other.Text && Anchor == other.Anchor && Caret == other.Caret;
		}

		/// <summary>Whether it equals another state.</summary>
		public override bool Equals(object obj)
		{
			return obj is CodeState other && Equals(other);
		}

		/// <summary>A hash of its text and selection.</summary>
		public override int GetHashCode()
		{
			return (Text.GetHashCode() * 31 + Anchor) * 31 + Caret;
		}

		/// <summary>The text with the selection marked, for tests: | at the caret, [ ] round a selection.</summary>
		public override string ToString()
		{
			return Selected ? Text.Substring(0, Start) + "[" + Text.Substring(Start, End - Start) + "]" + Text.Substring(End) : Text.Substring(0, Caret) + "|" + Text.Substring(Caret);
		}
	}

	/// <summary>A code editor's typing, on a text and its selection (CodeState), pure so its tests read like typing: Tab and Shift+Tab indent and outdent (the lines selected, or to the next indent stop), Enter keeps the line's indent (one more after an opening bracket, the closing one put on its own line), brackets and quotes close themselves and are typed over, Backspace takes an empty pair or an indent step at once; Format indents JSON neatly; Spaced shows tabs as the indent's spaces.</summary>
	public static class CodeEdit
	{
		/// <summary>One step of indent: two spaces.</summary>
		public const string Indent = "  ";

		/// <summary>A text with its tabs as the indent's spaces (a code box shows and types spaces; JSON written from it is indented again as the game's files are).</summary>
		public static string Spaced(string text)
		{
			return (text ?? "").Replace("\r\n", "\n").Replace("\t", Indent);
		}

		/// <summary>JSON indented neatly (two spaces a step, keys in their order, numbers as written; comments dropped); throws JsonMistake when it doesn't read.</summary>
		public static string Format(string json)
		{
			return Spaced(OrderedJson.Parse(json).ToString());
		}

		/// <summary>A character typed: an opening bracket or quote closes itself (around a selection, or before a space, a closing bracket, a comma or the line's end), a closing one (or quote) just before the same is typed over; null when it is plain typing.</summary>
		public static CodeState? Typed(CodeState state, char c, CodeLanguage language)
		{
			if (language == CodeLanguage.Plain)
			{
				return null;
			}
			string text = state.Text;
			char next = state.End < text.Length ? text[state.End] : '\0';
			char before = state.Start > 0 ? text[state.Start - 1] : '\0';
			bool quote = c == '"' || c == '\'' && language != CodeLanguage.Json;
			if ((c == ')' || c == ']' || c == '}' || quote) && !state.Selected && next == c && before != '\\')
			{
				return new CodeState(text, state.Caret + 1);
			}
			if (c == '(' || c == '[' || c == '{' || quote)
			{
				char close = quote ? c : CodeSyntax.Pair(c);
				if (state.Selected)
				{
					string inside = text.Substring(state.Start, state.End - state.Start);
					return new CodeState(text.Substring(0, state.Start) + c + inside + close + text.Substring(state.End), state.Start + 1, state.Start + 1 + inside.Length);
				}
				bool roomAfter = next == '\0' || char.IsWhiteSpace(next) || next == ')' || next == ']' || next == '}' || next == ',' || next == ':';
				bool roomBefore = !quote || !(char.IsLetterOrDigit(before) || before == '\\' || before == '_' || before == c);
				if (roomAfter && roomBefore)
				{
					return new CodeState(text.Substring(0, state.Caret) + c + close + text.Substring(state.Caret), state.Caret + 1);
				}
			}
			return null;
		}

		/// <summary>Enter: a new line with the line's indent, one step more after an opening bracket; between a pair ({|}) the closing bracket goes on a line of its own at the line's indent. A formula takes no new lines (null).</summary>
		public static CodeState? NewLine(CodeState state, CodeLanguage language)
		{
			if (language == CodeLanguage.Formula)
			{
				return null;
			}
			string text = state.Text;
			int lineStart = LineStart(text, state.Start);
			string indent = LeadingSpaces(text, lineStart);
			int back = state.Start;
			while (back > lineStart && text[back - 1] == ' ')
			{
				back--;
			}
			char opened = back > lineStart ? text[back - 1] : '\0';
			int ahead = state.End;
			while (ahead < text.Length && text[ahead] == ' ')
			{
				ahead++;
			}
			char closing = ahead < text.Length ? text[ahead] : '\0';
			bool opens = opened == '{' || opened == '[' || opened == '(';
			string head = text.Substring(0, back);
			if (opens && closing == CodeSyntax.Pair(opened))
			{
				string inner = "\n" + indent + Indent;
				return new CodeState(head + inner + "\n" + indent + text.Substring(ahead), head.Length + inner.Length);
			}
			string made = "\n" + indent + (opens ? Indent : "");
			return new CodeState(head + made + text.Substring(ahead), head.Length + made.Length);
		}

		/// <summary>Tab (outdent: Shift+Tab): a selection over several lines indents (or outdents) each of them by a step, keeping them selected; otherwise Tab puts spaces to the next indent stop at the caret, Shift+Tab takes a step from the caret's line.</summary>
		public static CodeState Tab(CodeState state, bool outdent)
		{
			string text = state.Text;
			bool lines = state.Selected && text.IndexOf('\n', state.Start, state.End - state.Start) >= 0;
			if (!lines && !outdent)
			{
				int column = state.Start - LineStart(text, state.Start);
				string spaces = new string(' ', Indent.Length - column % Indent.Length);
				return new CodeState(text.Substring(0, state.Start) + spaces + text.Substring(state.End), state.Start + spaces.Length);
			}
			int first = LineStart(text, state.Start);
			int last = state.End > state.Start && state.End > 0 && text[state.End - 1] == '\n' ? state.End - 1 : state.End;
			List<int> starts = new List<int>();
			for (int at = first; at <= last && at <= text.Length; at = text.IndexOf('\n', at) < 0 ? text.Length + 1 : text.IndexOf('\n', at) + 1)
			{
				starts.Add(at);
			}
			StringBuilder made = new StringBuilder(text);
			int anchor = state.Anchor;
			int caret = state.Caret;
			for (int i = starts.Count - 1; i >= 0; i--)
			{
				int at = starts[i];
				int change;
				if (outdent)
				{
					int remove = 0;
					while (remove < Indent.Length && at + remove < made.Length && made[at + remove] == ' ')
					{
						remove++;
					}
					made.Remove(at, remove);
					change = -remove;
				}
				else
				{
					made.Insert(at, Indent);
					change = Indent.Length;
				}
				anchor = Shifted(anchor, at, change);
				caret = Shifted(caret, at, change);
			}
			return new CodeState(made.ToString(), anchor, caret);
		}

		/// <summary>Backspace: between an empty pair of brackets or quotes takes both; in a line's indent (only spaces before the caret) takes back to the indent stop before; null when it is a plain Backspace.</summary>
		public static CodeState? Backspace(CodeState state, CodeLanguage language)
		{
			if (state.Selected || state.Caret == 0 || language == CodeLanguage.Plain)
			{
				return null;
			}
			string text = state.Text;
			int caret = state.Caret;
			char before = text[caret - 1];
			char after = caret < text.Length ? text[caret] : '\0';
			bool pair = (before == '(' || before == '[' || before == '{') && after == CodeSyntax.Pair(before) || (before == '"' || before == '\'' && language != CodeLanguage.Json) && after == before;
			if (pair)
			{
				return new CodeState(text.Remove(caret - 1, 2), caret - 1);
			}
			int lineStart = LineStart(text, caret);
			int column = caret - lineStart;
			if (column >= 2 && LeadingSpaces(text, lineStart).Length >= column)
			{
				int take = column % Indent.Length == 0 ? Indent.Length : column % Indent.Length;
				return new CodeState(text.Remove(caret - take, take), caret - take);
			}
			return null;
		}

		/// <summary>Where the line holding a place starts.</summary>
		public static int LineStart(string text, int at)
		{
			at = Math.Max(0, Math.Min(at, text.Length));
			return at == 0 ? 0 : text.LastIndexOf('\n', at - 1) + 1;
		}

		/// <summary>The line (from 1) and column (from 1) of a place in a text.</summary>
		public static (int line, int column) LineAndColumn(string text, int at)
		{
			text = text ?? "";
			at = Math.Max(0, Math.Min(at, text.Length));
			int line = 1;
			for (int i = 0; i < at; i++)
			{
				if (text[i] == '\n')
				{
					line++;
				}
			}
			return (line, at - LineStart(text, at) + 1);
		}

		/// <summary>The place of a line (from 1) and column (from 1) in a text, kept inside the text and its line.</summary>
		public static int PlaceOf(string text, int line, int column)
		{
			text = text ?? "";
			int at = 0;
			for (int i = 1; i < line; i++)
			{
				int next = text.IndexOf('\n', at);
				if (next < 0)
				{
					return text.Length;
				}
				at = next + 1;
			}
			int end = text.IndexOf('\n', at);
			end = end < 0 ? text.Length : end;
			return Math.Min(at + Math.Max(0, column - 1), end);
		}

		/// <summary>The spaces a line starting at a place begins with.</summary>
		private static string LeadingSpaces(string text, int lineStart)
		{
			int end = lineStart;
			while (end < text.Length && text[end] == ' ')
			{
				end++;
			}
			return text.Substring(lineStart, end - lineStart);
		}

		/// <summary>A place after a change of some characters at another: moved with it when at or after it (a removal never moving it before the change).</summary>
		private static int Shifted(int place, int at, int change)
		{
			if (place < at)
			{
				return place;
			}
			return Math.Max(at, place + change);
		}
	}

	/// <summary>A code box's own Undo and Redo while it is typed in: the states before each change, a run of letters typed one after another kept as one change (a space, a new line or a jump of the caret starting another); emptied when the box's text is applied, the screen's own Undo taking over from there.</summary>
	public sealed class CodeHistory
	{
		private readonly List<CodeState> undo = new List<CodeState>();

		private readonly List<CodeState> redo = new List<CodeState>();

		private bool lastTyped;

		private int lastCaret = -1;

		/// <summary>The most changes kept.</summary>
		public const int Most = 200;

		/// <summary>Whether there is a change to undo.</summary>
		public bool CanUndo => undo.Count > 0;

		/// <summary>Whether there is a change to redo.</summary>
		public bool CanRedo => redo.Count > 0;

		/// <summary>How many changes it holds to undo.</summary>
		public int Count => undo.Count;

		/// <summary>Notes a change from before to after; typed: a letter typed (joined to the run before it when it continues it).</summary>
		public void Changed(CodeState before, CodeState after, bool typed)
		{
			if (before.Text == after.Text)
			{
				return;
			}
			bool joins = typed && lastTyped && before.Caret == lastCaret && !before.Selected && after.Text.Length == before.Text.Length + 1 && after.Caret == before.Caret + 1 && !char.IsWhiteSpace(after.Text[before.Caret]);
			if (!joins)
			{
				undo.Add(before);
				if (undo.Count > Most)
				{
					undo.RemoveAt(0);
				}
			}
			redo.Clear();
			lastTyped = typed;
			lastCaret = after.Caret;
		}

		/// <summary>The state before the last change (now is kept to redo), or null.</summary>
		public CodeState? Undo(CodeState now)
		{
			if (undo.Count == 0)
			{
				return null;
			}
			CodeState back = undo[undo.Count - 1];
			undo.RemoveAt(undo.Count - 1);
			redo.Add(now);
			lastTyped = false;
			return back;
		}

		/// <summary>The state of the last change undone (now kept to undo), or null.</summary>
		public CodeState? Redo(CodeState now)
		{
			if (redo.Count == 0)
			{
				return null;
			}
			CodeState again = redo[redo.Count - 1];
			redo.RemoveAt(redo.Count - 1);
			undo.Add(now);
			lastTyped = false;
			return again;
		}

		/// <summary>Forgets every change (the text applied, or set from outside).</summary>
		public void Clear()
		{
			undo.Clear();
			redo.Clear();
			lastTyped = false;
			lastCaret = -1;
		}
	}
}
