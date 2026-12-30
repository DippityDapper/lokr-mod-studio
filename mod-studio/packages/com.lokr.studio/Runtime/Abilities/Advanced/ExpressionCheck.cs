using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Ironhide.Legends.Model.Game.Units.Abilities;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>Why an expression can't be read, as a code (ExpressionCheck's constants) with a value: what is wrong with it, found with the game's own grammar and functions.</summary>
	public readonly struct ExpressionFault
	{
		/// <summary>A fault; fatal when the game can't read the expression at all (the ability doesn't load), else the game reads only part of it; at is where (its letter, from 1; 0: not said), detail the game's own words for it (null: none).</summary>
		public ExpressionFault(string code, string value, bool fatal = true, int at = 0, string detail = null, string word = null)
		{
			Code = code;
			Value = value ?? "";
			Fatal = fatal;
			At = at;
			Detail = detail;
			Word = word;
		}

		/// <summary>Where in the formula it is: its letter, counted from 1 (0: not said).</summary>
		public int At { get; }

		/// <summary>The game's own words for it (its grammar's complaint), or null.</summary>
		public string Detail { get; }

		/// <summary>For a MathsWord: the maths word inside the name.</summary>
		public string Word { get; }

		/// <summary>Whether the game can't read it at all (the ability doesn't load); else it reads a part of it, skipping or guessing the rest.</summary>
		public bool Fatal { get; }

		/// <summary>Its code.</summary>
		public string Code { get; }

		/// <summary>What it is about (a function's name, the text after the end, the game's words).</summary>
		public string Value { get; }
	}

	/// <summary>Reads an expression as the game does (its Antlr grammar, Ironhide.Legends.Rules' ExpressionsParser, then its RealExpressionsVisitor with the parser's functions and enums) and says why it can't be read: empty, brackets that don't pair, text after its end, a function the game hasn't (or given the wrong values), an enum it hasn't (@Name(VALUE)), the grammar's own complaint, or a value's name the game's lexer splits at a maths word (cos, sin, tan, acos, asin, atan, ln, log: tokens no rule of its grammar uses), which its error recovery still reads whole but complains of in its log; and whether a name is one its lexer reads as one word.</summary>
	public static class ExpressionCheck
	{
		/// <summary>A value's name with a maths word inside it ("distance2" has "tan"): the game reads the name whole after complaining in its log (Value: the name, Word: the maths word); a warning, never fatal.</summary>
		public const string MathsWord = "maths_word";

		/// <summary>The words the game's lexer always takes as maths words wherever they stand, even inside a name (its COS to LOG tokens).</summary>
		public static readonly IReadOnlyList<string> MathsWords = Enumerable.Range(ExpressionsLexer.COS, ExpressionsLexer.LOG - ExpressionsLexer.COS + 1).Select(t => ExpressionsLexer.DefaultVocabulary.GetLiteralName(t).Trim('\'')).ToList();

		private static readonly Regex NameAt = new Regex("\\G%[A-Za-z_][A-Za-z0-9_]*");

		/// <summary>Whether the game's lexer reads a value's name as one word (a letter, then letters, digits and _, with no maths word inside it), so "%name" reads without a complaint.</summary>
		public static bool SafeName(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return false;
			}
			IList<IToken> tokens = Tokens("%" + name);
			return tokens.Count > 1 && tokens[0].Type == ExpressionsLexer.MODULO && tokens[1].Type == ExpressionsLexer.LETTER && tokens.Skip(2).All(t => t.Type == ExpressionsLexer.LETTER || t.Type == ExpressionsLexer.DIGIT || t.Type == ExpressionsLexer.UNDERSCORE);
		}

		/// <summary>The first maths word the game's lexer finds inside a name, or null.</summary>
		public static string MathsWordIn(string name)
		{
			return Tokens("%" + (name ?? "")).Where(IsMaths).Select(t => t.Text).FirstOrDefault();
		}

		/// <summary>A name the game's lexer reads as one word, made from a name: each maths word inside it with its first letter made a capital ("distance2" as "disTance2"); the name itself when it is safe already.</summary>
		public static string MadeSafe(string name)
		{
			string made = name ?? "";
			for (int i = 0; i <= made.Length && !SafeName(made); i++)
			{
				IToken maths = Tokens("%" + made).FirstOrDefault(IsMaths);
				if (maths == null)
				{
					break;
				}
				int at = maths.StartIndex - 1;
				made = made.Substring(0, at) + char.ToUpperInvariant(made[at]) + made.Substring(at + 1);
			}
			return made;
		}

		/// <summary>Whether a token is one of the lexer's maths words.</summary>
		private static bool IsMaths(IToken token)
		{
			return token.Type >= ExpressionsLexer.COS && token.Type <= ExpressionsLexer.LOG;
		}

		/// <summary>A text's tokens as the game's lexer makes them (without the end).</summary>
		private static IList<IToken> Tokens(string text)
		{
			ExpressionsLexer lexer = new ExpressionsLexer(new AntlrInputStream(text));
			lexer.RemoveErrorListeners();
			return lexer.GetAllTokens();
		}
		/// <summary>Nothing written.</summary>
		public const string Empty = "empty";

		/// <summary>A ( without its ), or a ) without its (.</summary>
		public const string Brackets = "brackets";

		/// <summary>Text after the end of the expression the game reads (Value: that text).</summary>
		public const string After = "after";

		/// <summary>A function the game hasn't (Value: its name).</summary>
		public const string Function = "function";

		/// <summary>A function given values it can't take (Value: its name).</summary>
		public const string Arguments = "arguments";

		/// <summary>An enum the game hasn't, or a value it hasn't (Value: what was written).</summary>
		public const string Enum = "enum";

		/// <summary>The grammar can't read it (Value: where, in the game's words).</summary>
		public const string Grammar = "grammar";

		/// <summary>Why an expression can't be read, or null when the game reads it: fatal when the game's reading of it fails (a function or an enum it hasn't, values a function can't take, nothing it can make a value of), else what its grammar skips or guesses (brackets that don't pair, text after the end, its complaint), which the game loads but likely not as meant; and a value's name with a maths word inside it, which the game reads whole after a complaint in its log (MathsWord, a warning). A maths word inside a function's or a tag's name is no fault: the game reads those whole too, and their names are the game's.</summary>
		public static ExpressionFault? Check(string text, AdvancedFormat format = null)
		{
			format = format ?? AdvancedFormat.Current;
			string trimmed = (text ?? "").Trim();
			if (trimmed.Length == 0)
			{
				return new ExpressionFault(Empty, "");
			}
			Listener listener = new Listener();
			ExpressionsParser.StartContext tree;
			ExpressionsParser parser;
			try
			{
				ExpressionsLexer lexer = new ExpressionsLexer(new AntlrInputStream(trimmed));
				lexer.RemoveErrorListeners();
				lexer.AddErrorListener(listener);
				parser = new ExpressionsParser(new CommonTokenStream(lexer));
				parser.RemoveErrorListeners();
				parser.AddErrorListener(listener);
				tree = parser.start();
			}
			catch (Exception exception)
			{
				return new ExpressionFault(Grammar, "", true, 0, exception.Message);
			}
			ExpressionFault? read = Visit(tree, format, listener.Complaints.Count > 0 ? listener.Complaints[0] : new Complaint { Message = trimmed });
			int depth = 0;
			bool closedEarly = false;
			foreach (char c in trimmed)
			{
				depth += c == '(' ? 1 : c == ')' ? -1 : 0;
				closedEarly |= depth < 0;
			}
			if (closedEarly || depth > 0)
			{
				return new ExpressionFault(Brackets, closedEarly ? ")" : "(", read.HasValue);
			}
			if (read.HasValue)
			{
				return read;
			}
			List<(ITerminalNode node, ParserRuleContext word)> inNames = new List<(ITerminalNode, ParserRuleContext)>();
			MathsInWords(tree, inNames);
			HashSet<IToken> explained = new HashSet<IToken>(inNames.Where(n => Whole(n.word, trimmed)).Select(n => n.node.Symbol));
			Complaint other = listener.Complaints.FirstOrDefault(c => c.Token == null || !explained.Contains(c.Token));
			if (other != null)
			{
				return new ExpressionFault(Grammar, Shown(other.Token), false, other.At, other.Message);
			}
			IToken next = parser.CurrentToken;
			if (next != null && next.Type != TokenConstants.Eof)
			{
				return new ExpressionFault(After, trimmed.Substring(Math.Min(trimmed.Length, Math.Max(0, next.StartIndex))), false, next.StartIndex + 1);
			}
			(ITerminalNode node, ParserRuleContext word) value = inNames.FirstOrDefault(n => n.word.Parent is ExpressionsParser.VariableContext);
			if (value.node != null)
			{
				return new ExpressionFault(MathsWord, value.word.GetText(), false, value.node.Symbol.StartIndex + 1, listener.Complaints.FirstOrDefault()?.Message, value.node.Symbol.Text);
			}
			return null;
		}

		/// <summary>A token's text as a problem names it ("" for none or the formula's end).</summary>
		private static string Shown(IToken token)
		{
			return token == null || token.Type == TokenConstants.Eof ? "" : token.Text ?? "";
		}

		/// <summary>Every maths word in a read tree that the grammar's recovery kept inside a name (a word's own token), with that word.</summary>
		private static void MathsInWords(IParseTree node, List<(ITerminalNode node, ParserRuleContext word)> found)
		{
			for (int i = 0; i < node.ChildCount; i++)
			{
				IParseTree child = node.GetChild(i);
				if (child is ITerminalNode terminal && terminal.Symbol != null && IsMaths(terminal.Symbol) && node is ExpressionsParser.WordContext word)
				{
					found.Add((terminal, word));
				}
				MathsInWords(child, found);
			}
		}

		/// <summary>Whether a word the grammar read is the whole name written there: a variable's the % name as the text has it from where it starts; any other's (a function's, a tag's) whole once the game made the expression of it.</summary>
		private static bool Whole(ParserRuleContext word, string text)
		{
			if (!(word.Parent is ExpressionsParser.VariableContext variable) || variable.Start == null)
			{
				return true;
			}
			Match name = NameAt.Match(text, Math.Max(0, variable.Start.StartIndex));
			return name.Success && name.Value == variable.GetText();
		}

		/// <summary>Makes the game's expression of a read tree as its parser does (its functions and enums), or why it can't (fatal; grammar is the complaint it is put down to when nothing else is).</summary>
		private static ExpressionFault? Visit(ExpressionsParser.StartContext tree, AdvancedFormat format, Complaint grammar)
		{
			string calling = null;
			try
			{
				RealExpressionsVisitor visitor = new RealExpressionsVisitor
				{
					functionEvaluator = (name, values) =>
					{
						calling = name;
						if (!format.Parser.expressionFunctions.ContainsKey(name))
						{
							throw new MissingFunction(name);
						}
						IExpression made = format.Parser.FunctionExpressionGenerator(name, values);
						calling = null;
						return made;
					},
					enumEvaluator = format.Parser.FunctionEnumEvaluator
				};
				return visitor.Visit(tree) == null ? new ExpressionFault(Grammar, Shown(grammar.Token), true, grammar.At, grammar.Message) : (ExpressionFault?)null;
			}
			catch (MissingFunction missing)
			{
				return new ExpressionFault(Function, missing.Name);
			}
			catch (Exception exception)
			{
				if (calling != null)
				{
					return new ExpressionFault(Arguments, calling);
				}
				string message = (exception.InnerException ?? exception).Message;
				return message.StartsWith("Enum Type", StringComparison.Ordinal) || exception is ArgumentException ? new ExpressionFault(Enum, message) : new ExpressionFault(Grammar, Shown(grammar.Token), true, grammar.At, grammar.Message);
			}
		}

		/// <summary>The expression the game makes of a text, exactly as its parser does (its grammar with its own error recovery, then its visitor with its functions and enums), or null when it makes none; complaints are its grammar's, in order.</summary>
		public static IExpression AsTheGameReads(string text, out List<string> complaints, AdvancedFormat format = null)
		{
			format = format ?? AdvancedFormat.Current;
			Listener listener = new Listener();
			ExpressionsLexer lexer = new ExpressionsLexer(new AntlrInputStream(text ?? ""));
			lexer.RemoveErrorListeners();
			lexer.AddErrorListener(listener);
			ExpressionsParser parser = new ExpressionsParser(new CommonTokenStream(lexer));
			parser.RemoveErrorListeners();
			parser.AddErrorListener(listener);
			ExpressionsParser.StartContext tree = parser.start();
			complaints = listener.Complaints.Select(c => c.Message).ToList();
			return new RealExpressionsVisitor { functionEvaluator = format.Parser.FunctionExpressionGenerator, enumEvaluator = format.Parser.FunctionEnumEvaluator }.Visit(tree);
		}

		/// <summary>Whether a text parameter's value is read as an expression (it starts with % or #, or calls a function), as the game's STRING_EXPRESSION is.</summary>
		public static bool ReadAsExpression(string text)
		{
			string value = text ?? "";
			return value.StartsWith("%", StringComparison.Ordinal) || value.StartsWith("#", StringComparison.Ordinal) || value.Contains("(");
		}

		/// <summary>The functions whose names are closest to a name (the same start, or one letter off), for "did you mean".</summary>
		public static IReadOnlyList<string> Closest(string name, IEnumerable<string> names, int most = 3)
		{
			string lower = (name ?? "").ToLowerInvariant();
			return names.Select(n => (n, d: Distance(lower, n.ToLowerInvariant()))).Where(p => p.d <= Math.Max(2, lower.Length / 3)).OrderBy(p => p.d).ThenBy(p => p.n, StringComparer.Ordinal).Take(most).Select(p => p.n).ToList();
		}

		/// <summary>How many letters to change, add or take out to make one word the other.</summary>
		public static int Distance(string a, string b)
		{
			int[] row = Enumerable.Range(0, b.Length + 1).ToArray();
			for (int i = 1; i <= a.Length; i++)
			{
				int previous = row[0];
				row[0] = i;
				for (int j = 1; j <= b.Length; j++)
				{
					int keep = row[j];
					row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), previous + (a[i - 1] == b[j - 1] ? 0 : 1));
					previous = keep;
				}
			}
			return row[b.Length];
		}

		/// <summary>One complaint of the grammar: where (a letter, from 1), the token it is about (null for the lexer's) and its words as "where: words".</summary>
		private sealed class Complaint
		{
			public int At;

			public IToken Token;

			public string Message;
		}

		/// <summary>Keeps the grammar's complaints, in order.</summary>
		private sealed class Listener : BaseErrorListener, IAntlrErrorListener<int>
		{
			public readonly List<Complaint> Complaints = new List<Complaint>();

			public override void SyntaxError(IRecognizer recognizer, IToken offendingSymbol, int line, int charPositionInLine, string msg, RecognitionException e)
			{
				Complaints.Add(new Complaint { At = charPositionInLine + 1, Token = offendingSymbol, Message = (charPositionInLine + 1) + ": " + msg });
			}

			public void SyntaxError(IRecognizer recognizer, int offendingSymbol, int line, int charPositionInLine, string msg, RecognitionException e)
			{
				Complaints.Add(new Complaint { At = charPositionInLine + 1, Message = (charPositionInLine + 1) + ": " + msg });
			}
		}

		/// <summary>A function the game hasn't, met while reading.</summary>
		private sealed class MissingFunction : Exception
		{
			public MissingFunction(string name) : base(name)
			{
				Name = name;
			}

			public string Name { get; }
		}
	}
}
