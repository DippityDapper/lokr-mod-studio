using System;
using System.Collections.Generic;

namespace Lokr.Studio
{
	/// <summary>The kinds of technical text a code box holds: JSON (a file, a part of one), a formula or condition the game's grammar reads, C# (a mod's script, shown), or plain text.</summary>
	public enum CodeLanguage
	{
		Json,
		Formula,
		CSharp,
		Plain
	}

	/// <summary>What a character of a code box's text is, for its colour: plain, a JSON key, a string, a number, a word of the language (true, false, null, a C# keyword, an enum), a bracket, punctuation, a comment, a value's name (%name), a stat (#stat), a function.</summary>
	public enum CodeToken : byte
	{
		Plain,
		Key,
		String,
		Number,
		Word,
		Bracket,
		Punctuation,
		Comment,
		Name,
		Stat,
		Function
	}

	/// <summary>What a word being typed into a formula names, for completing it: a value's name (%), a stat (#) or a function; None when the caret isn't at the end of one.</summary>
	public enum CodeWordKind
	{
		None,
		Name,
		Stat,
		Function
	}

	/// <summary>Reads a code box's text for its colours, its brackets and the word being typed: each character's kind (CodeToken) by language, the bracket pairing the one beside the caret (strings and comments skipped), the theme colour of each kind, and the word before the caret a formula can complete. Pure: the box (CodeBox) and its tests use it.</summary>
	public static class CodeSyntax
	{
		private static readonly HashSet<string> CSharpWords = new HashSet<string>(StringComparer.Ordinal)
		{
			"abstract", "as", "base", "bool", "break", "case", "catch", "char", "class", "const", "continue", "default", "do", "double", "else", "enum", "event", "false", "finally", "float", "for", "foreach", "get", "if", "in", "int", "interface", "internal", "is", "long", "namespace", "new", "null", "object", "out", "override", "private", "protected", "public", "readonly", "ref", "return", "sealed", "set", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "using", "var", "virtual", "void", "while", "yield"
		};

		private static readonly HashSet<string> FormulaWords = new HashSet<string>(StringComparer.Ordinal) { "true", "false", "and", "or", "not" };

		/// <summary>The theme colour role a kind of character is drawn in.</summary>
		public static string Role(CodeToken token)
		{
			switch (token)
			{
				case CodeToken.Key:
					return "codeKey";
				case CodeToken.String:
					return "codeString";
				case CodeToken.Number:
					return "codeNumber";
				case CodeToken.Word:
					return "codeWord";
				case CodeToken.Bracket:
					return "codeBracket";
				case CodeToken.Punctuation:
					return "muted";
				case CodeToken.Comment:
					return "codeComment";
				case CodeToken.Name:
					return "codeName";
				case CodeToken.Stat:
					return "codeStat";
				case CodeToken.Function:
					return "codeFunction";
				default:
					return "text";
			}
		}

		/// <summary>Every kind a code box draws, in order.</summary>
		public static IEnumerable<CodeToken> Kinds => (CodeToken[])Enum.GetValues(typeof(CodeToken));

		/// <summary>Each character's kind in a text of a language (Plain throughout for plain text).</summary>
		public static CodeToken[] Colour(string text, CodeLanguage language)
		{
			text = text ?? "";
			CodeToken[] kinds = new CodeToken[text.Length];
			switch (language)
			{
				case CodeLanguage.Json:
					Json(text, kinds);
					break;
				case CodeLanguage.Formula:
					Formula(text, kinds);
					break;
				case CodeLanguage.CSharp:
					CSharp(text, kinds);
					break;
			}
			return kinds;
		}

		private static void Json(string text, CodeToken[] kinds)
		{
			int i = 0;
			while (i < text.Length)
			{
				char c = text[i];
				if (c == '"')
				{
					int end = StringEnd(text, i, '"');
					int after = end;
					while (after < text.Length && (text[after] == ' ' || text[after] == '\t' || text[after] == '\r' || text[after] == '\n'))
					{
						after++;
					}
					Fill(kinds, i, end, after < text.Length && text[after] == ':' ? CodeToken.Key : CodeToken.String);
					i = end;
				}
				else if (c == '/' && i + 1 < text.Length && (text[i + 1] == '/' || text[i + 1] == '*'))
				{
					int end = CommentEnd(text, i);
					Fill(kinds, i, end, CodeToken.Comment);
					i = end;
				}
				else if (c == '-' && i + 1 < text.Length && char.IsDigit(text[i + 1]) || char.IsDigit(c))
				{
					int end = i + 1;
					while (end < text.Length && "+-.eE0123456789".IndexOf(text[end]) >= 0)
					{
						end++;
					}
					Fill(kinds, i, end, CodeToken.Number);
					i = end;
				}
				else if (char.IsLetter(c))
				{
					int end = WordEnd(text, i);
					string word = text.Substring(i, end - i);
					Fill(kinds, i, end, word == "true" || word == "false" || word == "null" ? CodeToken.Word : CodeToken.Plain);
					i = end;
				}
				else
				{
					kinds[i] = IsBracket(c) ? CodeToken.Bracket : c == ',' || c == ':' ? CodeToken.Punctuation : CodeToken.Plain;
					i++;
				}
			}
		}

		private static void Formula(string text, CodeToken[] kinds)
		{
			int i = 0;
			while (i < text.Length)
			{
				char c = text[i];
				if ((c == '%' || c == '#' || c == '@') && i + 1 < text.Length && (char.IsLetter(text[i + 1]) || text[i + 1] == '_'))
				{
					int end = WordEnd(text, i + 1);
					Fill(kinds, i, end, c == '%' ? CodeToken.Name : c == '#' ? CodeToken.Stat : CodeToken.Word);
					i = end;
				}
				else if (c == '"' || c == '\'')
				{
					int end = StringEnd(text, i, c);
					Fill(kinds, i, end, CodeToken.String);
					i = end;
				}
				else if (char.IsDigit(c) || c == '.' && i + 1 < text.Length && char.IsDigit(text[i + 1]))
				{
					int end = i + 1;
					while (end < text.Length && (char.IsDigit(text[end]) || text[end] == '.'))
					{
						end++;
					}
					Fill(kinds, i, end, CodeToken.Number);
					i = end;
				}
				else if (char.IsLetter(c) || c == '_')
				{
					int end = WordEnd(text, i);
					string word = text.Substring(i, end - i);
					Fill(kinds, i, end, Called(text, end) ? CodeToken.Function : FormulaWords.Contains(word.ToLowerInvariant()) ? CodeToken.Word : CodeToken.Plain);
					i = end;
				}
				else
				{
					kinds[i] = IsBracket(c) ? CodeToken.Bracket : char.IsWhiteSpace(c) ? CodeToken.Plain : CodeToken.Punctuation;
					i++;
				}
			}
		}

		private static void CSharp(string text, CodeToken[] kinds)
		{
			int i = 0;
			while (i < text.Length)
			{
				char c = text[i];
				if (c == '/' && i + 1 < text.Length && (text[i + 1] == '/' || text[i + 1] == '*'))
				{
					int end = CommentEnd(text, i);
					Fill(kinds, i, end, CodeToken.Comment);
					i = end;
				}
				else if (c == '"' || c == '\'')
				{
					int end = StringEnd(text, i, c);
					Fill(kinds, i, end, CodeToken.String);
					i = end;
				}
				else if (c == '@' && i + 1 < text.Length && text[i + 1] == '"')
				{
					int end = text.IndexOf('"', i + 2);
					end = end < 0 ? text.Length : end + 1;
					Fill(kinds, i, end, CodeToken.String);
					i = end;
				}
				else if (char.IsDigit(c))
				{
					int end = i + 1;
					while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '.'))
					{
						end++;
					}
					Fill(kinds, i, end, CodeToken.Number);
					i = end;
				}
				else if (char.IsLetter(c) || c == '_')
				{
					int end = WordEnd(text, i);
					string word = text.Substring(i, end - i);
					Fill(kinds, i, end, CSharpWords.Contains(word) ? CodeToken.Word : Called(text, end) ? CodeToken.Function : char.IsUpper(c) ? CodeToken.Key : CodeToken.Plain);
					i = end;
				}
				else
				{
					kinds[i] = IsBracket(c) ? CodeToken.Bracket : char.IsWhiteSpace(c) ? CodeToken.Plain : CodeToken.Punctuation;
					i++;
				}
			}
		}

		/// <summary>Whether a character is a bracket: ( ) [ ] { }.</summary>
		public static bool IsBracket(char c)
		{
			return "()[]{}".IndexOf(c) >= 0;
		}

		/// <summary>The bracket closing an opening one (or opening a closing one), or the character itself.</summary>
		public static char Pair(char c)
		{
			switch (c)
			{
				case '(':
					return ')';
				case '[':
					return ']';
				case '{':
					return '}';
				case ')':
					return '(';
				case ']':
					return '[';
				case '}':
					return '{';
				default:
					return c;
			}
		}

		/// <summary>The bracket beside the caret (just before it first, else just after it) and the one it pairs with, as places in the text; (-1, -1) when there is none beside it, (place, -1) when it pairs with none. Brackets in strings and comments (kinds, Colour's) are skipped.</summary>
		public static (int at, int match) Match(string text, int caret, CodeToken[] kinds)
		{
			text = text ?? "";
			foreach (int at in new[] { caret - 1, caret })
			{
				if (at >= 0 && at < text.Length && IsBracket(text[at]) && (kinds == null || at >= kinds.Length || kinds[at] == CodeToken.Bracket))
				{
					return (at, Partner(text, at, kinds));
				}
			}
			return (-1, -1);
		}

		/// <summary>The bracket pairing the one at a place, or -1.</summary>
		public static int Partner(string text, int at, CodeToken[] kinds)
		{
			char c = text[at];
			char pair = Pair(c);
			bool forward = c == '(' || c == '[' || c == '{';
			int depth = 0;
			for (int i = at; forward ? i < text.Length : i >= 0; i += forward ? 1 : -1)
			{
				if (kinds != null && i < kinds.Length && kinds[i] != CodeToken.Bracket)
				{
					continue;
				}
				if (text[i] == c)
				{
					depth++;
				}
				else if (text[i] == pair)
				{
					depth--;
					if (depth == 0)
					{
						return i;
					}
				}
			}
			return -1;
		}

		/// <summary>The word a formula's caret is at the end of, to complete: its kind (a %name, a #stat, a function's name), where it starts (its sign included) and what is typed of it (without the sign); None when the caret isn't right after a word, or after a number or a name's dot.</summary>
		public static (CodeWordKind kind, int start, string typed) WordAt(string text, int caret)
		{
			text = text ?? "";
			caret = Math.Max(0, Math.Min(caret, text.Length));
			int start = caret;
			while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == '_'))
			{
				start--;
			}
			if (caret < text.Length && (char.IsLetterOrDigit(text[caret]) || text[caret] == '_'))
			{
				return (CodeWordKind.None, caret, "");
			}
			string typed = text.Substring(start, caret - start);
			if (start > 0 && text[start - 1] == '%')
			{
				return (CodeWordKind.Name, start - 1, typed);
			}
			if (start > 0 && text[start - 1] == '#')
			{
				return (CodeWordKind.Stat, start - 1, typed);
			}
			if (typed.Length == 0 || !char.IsLetter(typed[0]) || start > 0 && (text[start - 1] == '.' || text[start - 1] == '@'))
			{
				return (CodeWordKind.None, caret, "");
			}
			return (CodeWordKind.Function, start, typed);
		}

		/// <summary>Where a string opened at a place ends: after its closing quote (a quote after a backslash doesn't close it), else at the end of its line.</summary>
		private static int StringEnd(string text, int open, char quote)
		{
			int i = open + 1;
			while (i < text.Length)
			{
				char c = text[i];
				if (c == '\\')
				{
					i += 2;
					continue;
				}
				if (c == quote)
				{
					return i + 1;
				}
				if (c == '\n')
				{
					return i;
				}
				i++;
			}
			return text.Length;
		}

		/// <summary>Where a comment opened at a place ends: a line comment at its line's end, a block comment after its */ (or the text's end).</summary>
		private static int CommentEnd(string text, int open)
		{
			if (text[open + 1] == '/')
			{
				int line = text.IndexOf('\n', open);
				return line < 0 ? text.Length : line;
			}
			int end = text.IndexOf("*/", open + 2, StringComparison.Ordinal);
			return end < 0 ? text.Length : end + 2;
		}

		/// <summary>Where a word (letters, digits, _) starting at a place ends.</summary>
		private static int WordEnd(string text, int start)
		{
			int end = start;
			while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '_'))
			{
				end++;
			}
			return end;
		}

		/// <summary>Whether a word ending at a place is called (a ( after it, spaces between allowed).</summary>
		private static bool Called(string text, int end)
		{
			while (end < text.Length && text[end] == ' ')
			{
				end++;
			}
			return end < text.Length && text[end] == '(';
		}

		private static void Fill(CodeToken[] kinds, int from, int to, CodeToken kind)
		{
			for (int i = from; i < to && i < kinds.Length; i++)
			{
				kinds[i] = kind;
			}
		}
	}
}
