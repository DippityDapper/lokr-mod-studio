using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;

namespace Lokr.Studio
{
	/// <summary>JSON in a code box: whether it reads (the mistake, with its line and column, when it doesn't: OrderedJson's), and the line each part of it starts on (a member at its key, an item at its value), read as far as the text reads, so a problem about a part (Advanced's checks) is shown on its line.</summary>
	public static class CodeJson
	{
		/// <summary>The mistake that stops a text reading as JSON, or null when it reads (an empty text doesn't).</summary>
		public static JsonMistake Mistake(string text)
		{
			try
			{
				OrderedJson.Parse(text ?? "");
				return null;
			}
			catch (JsonMistake mistake)
			{
				return mistake;
			}
		}

		/// <summary>A path's key in Lines: its steps (keys and item numbers) joined.</summary>
		public static string Key(IEnumerable<object> steps)
		{
			return string.Join("\u001f", (steps ?? Enumerable.Empty<object>()).Select(s => s is int i ? "#" + i : "." + s));
		}

		/// <summary>The line (from 1) each part of a JSON text starts on, by its path's Key (the whole value's at the empty path), as far as the text reads.</summary>
		public static Dictionary<string, int> Lines(string text)
		{
			Dictionary<string, int> lines = new Dictionary<string, int>(StringComparer.Ordinal);
			Walker walker = new Walker(text ?? "", lines);
			walker.Skip();
			walker.Value(new List<object>(), walker.Line);
			return lines;
		}

		/// <summary>The line (from 1) a part of a JSON text starts on: the part's own, else the nearest part holding it that the text has; 1 when none.</summary>
		public static int LineOf(string text, IReadOnlyList<object> steps)
		{
			return LineOf(Lines(text), steps);
		}

		/// <summary>The line of a part from Lines already read: its own, else the nearest part holding it; 1 when none.</summary>
		public static int LineOf(Dictionary<string, int> lines, IReadOnlyList<object> steps)
		{
			List<object> path = (steps ?? Array.Empty<object>()).ToList();
			while (true)
			{
				if (lines.TryGetValue(Key(path), out int line))
				{
					return line;
				}
				if (path.Count == 0)
				{
					return 1;
				}
				path.RemoveAt(path.Count - 1);
			}
		}

		/// <summary>Reads JSON text leniently for where its parts are, stopping where it stops reading.</summary>
		private sealed class Walker
		{
			private readonly string text;

			private readonly Dictionary<string, int> lines;

			private int at;

			/// <summary>A walker of a text, noting each part's line in lines.</summary>
			public Walker(string text, Dictionary<string, int> lines)
			{
				this.text = text;
				this.lines = lines;
			}

			/// <summary>The line it is on, from 1.</summary>
			public int Line { get; private set; } = 1;

			private bool AtEnd => at >= text.Length;

			/// <summary>Skips whitespace and comments, counting lines.</summary>
			public void Skip()
			{
				while (at < text.Length)
				{
					char c = text[at];
					if (c == '\n')
					{
						Line++;
						at++;
					}
					else if (char.IsWhiteSpace(c) || c == '\uFEFF')
					{
						at++;
					}
					else if (c == '/' && at + 1 < text.Length && text[at + 1] == '/')
					{
						while (at < text.Length && text[at] != '\n')
						{
							at++;
						}
					}
					else if (c == '/' && at + 1 < text.Length && text[at + 1] == '*')
					{
						int end = text.IndexOf("*/", at + 2, StringComparison.Ordinal);
						end = end < 0 ? text.Length : end + 2;
						Line += text.Substring(at, end - at).Count(ch => ch == '\n');
						at = end;
					}
					else
					{
						return;
					}
				}
			}

			/// <summary>Reads a value at a path that starts on a line (a member's key's); false where the text stops reading.</summary>
			public bool Value(List<object> path, int line)
			{
				if (AtEnd)
				{
					return false;
				}
				lines[Key(path)] = line;
				char c = text[at];
				if (c == '{')
				{
					at++;
					return Members(path);
				}
				if (c == '[')
				{
					at++;
					return Items(path);
				}
				if (c == '"')
				{
					return StringValue() != null;
				}
				int start = at;
				while (at < text.Length && (char.IsLetterOrDigit(text[at]) || "+-.".IndexOf(text[at]) >= 0))
				{
					at++;
				}
				return at > start;
			}

			private bool Members(List<object> path)
			{
				Skip();
				if (!AtEnd && text[at] == '}')
				{
					at++;
					return true;
				}
				while (true)
				{
					Skip();
					if (AtEnd || text[at] != '"')
					{
						return false;
					}
					int keyLine = Line;
					string key = StringValue();
					if (key == null)
					{
						return false;
					}
					Skip();
					if (AtEnd || text[at] != ':')
					{
						return false;
					}
					at++;
					Skip();
					path.Add(key);
					bool read = Value(path, keyLine);
					path.RemoveAt(path.Count - 1);
					if (!read)
					{
						return false;
					}
					Skip();
					if (AtEnd)
					{
						return false;
					}
					if (text[at] == ',')
					{
						at++;
						Skip();
						if (!AtEnd && text[at] == '}')
						{
							at++;
							return true;
						}
						continue;
					}
					if (text[at] == '}')
					{
						at++;
						return true;
					}
					return false;
				}
			}

			private bool Items(List<object> path)
			{
				Skip();
				if (!AtEnd && text[at] == ']')
				{
					at++;
					return true;
				}
				for (int index = 0; ; index++)
				{
					Skip();
					path.Add(index);
					bool read = Value(path, Line);
					path.RemoveAt(path.Count - 1);
					if (!read)
					{
						return false;
					}
					Skip();
					if (AtEnd)
					{
						return false;
					}
					if (text[at] == ',')
					{
						at++;
						Skip();
						if (!AtEnd && text[at] == ']')
						{
							at++;
							return true;
						}
						continue;
					}
					if (text[at] == ']')
					{
						at++;
						return true;
					}
					return false;
				}
			}

			private string StringValue()
			{
				int start = ++at;
				while (at < text.Length)
				{
					char c = text[at++];
					if (c == '\\')
					{
						at++;
						continue;
					}
					if (c == '"')
					{
						return text.Substring(start, at - 1 - start).Replace("\\\"", "\"").Replace("\\\\", "\\");
					}
					if (c == '\n')
					{
						return null;
					}
				}
				return null;
			}
		}
	}
}
