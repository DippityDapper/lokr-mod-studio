using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Lokr.Studio.Abilities
{
	/// <summary>A JSON value that keeps what the game's files hold as they are: an object's keys in their order, a number's own text, and for each member of a parsed object the source text of its value (Raw), so a part the program doesn't model can be written back untouched; read with the game's comments (// and /* */) allowed.</summary>
	public sealed class OrderedJson
	{
		/// <summary>The kinds of JSON value.</summary>
		public enum Kinds
		{
			Object,
			Array,
			String,
			Number,
			Bool,
			Null
		}

		private readonly List<KeyValuePair<string, OrderedJson>> members;

		private readonly List<OrderedJson> items;

		private OrderedJson(Kinds kind, string text)
		{
			Kind = kind;
			Text = text;
			members = kind == Kinds.Object ? new List<KeyValuePair<string, OrderedJson>>() : null;
			items = kind == Kinds.Array ? new List<OrderedJson>() : null;
		}

		/// <summary>Its kind.</summary>
		public Kinds Kind { get; }

		/// <summary>A string's text, a number's own text ("1", "0.5"), "true"/"false", or null for objects, arrays and null.</summary>
		public string Text { get; }

		/// <summary>The source text this value was parsed from, when it was a member of a parsed object (else null).</summary>
		public string Raw { get; private set; }

		/// <summary>Whether it is an object.</summary>
		public bool IsObject => Kind == Kinds.Object;

		/// <summary>Whether it is an array.</summary>
		public bool IsArray => Kind == Kinds.Array;

		/// <summary>Whether it is a string.</summary>
		public bool IsString => Kind == Kinds.String;

		/// <summary>Whether it is a number.</summary>
		public bool IsNumber => Kind == Kinds.Number;

		/// <summary>An object's members, in order.</summary>
		public IReadOnlyList<KeyValuePair<string, OrderedJson>> Members => members ?? (IReadOnlyList<KeyValuePair<string, OrderedJson>>)System.Array.Empty<KeyValuePair<string, OrderedJson>>();

		/// <summary>An array's items, in order.</summary>
		public IReadOnlyList<OrderedJson> Items => items ?? (IReadOnlyList<OrderedJson>)System.Array.Empty<OrderedJson>();

		/// <summary>A number's value (NaN when it isn't one).</summary>
		public double Number => Kind == Kinds.Number && double.TryParse(Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : double.NaN;

		/// <summary>An object's member of this key, or null.</summary>
		public OrderedJson this[string key]
		{
			get
			{
				if (members == null)
				{
					return null;
				}
				foreach (KeyValuePair<string, OrderedJson> member in members)
				{
					if (member.Key == key)
					{
						return member.Value;
					}
				}
				return null;
			}
		}

		/// <summary>A new empty object.</summary>
		public static OrderedJson Object()
		{
			return new OrderedJson(Kinds.Object, null);
		}

		/// <summary>A new array of these items.</summary>
		public static OrderedJson Array(params OrderedJson[] values)
		{
			OrderedJson array = new OrderedJson(Kinds.Array, null);
			array.items.AddRange(values.Where(v => v != null));
			return array;
		}

		/// <summary>A string.</summary>
		public static OrderedJson String(string text)
		{
			return new OrderedJson(Kinds.String, text ?? "");
		}

		/// <summary>A number, written as the game writes numbers (3, 0.5).</summary>
		public static OrderedJson Of(double value)
		{
			return new OrderedJson(Kinds.Number, value.ToString("R", CultureInfo.InvariantCulture));
		}

		/// <summary>A number from its own text, kept as written.</summary>
		public static OrderedJson NumberText(string text)
		{
			return new OrderedJson(Kinds.Number, text);
		}

		/// <summary>true or false.</summary>
		public static OrderedJson Bool(bool value)
		{
			return new OrderedJson(Kinds.Bool, value ? "true" : "false");
		}

		/// <summary>null.</summary>
		public static OrderedJson Null()
		{
			return new OrderedJson(Kinds.Null, null);
		}

		/// <summary>Sets an object's member: replaced where it is, else added at the end; returns the object.</summary>
		public OrderedJson Set(string key, OrderedJson value)
		{
			if (members == null)
			{
				throw new InvalidOperationException("only an object has members");
			}
			for (int i = 0; i < members.Count; i++)
			{
				if (members[i].Key == key)
				{
					members[i] = new KeyValuePair<string, OrderedJson>(key, value);
					return this;
				}
			}
			members.Add(new KeyValuePair<string, OrderedJson>(key, value));
			return this;
		}

		/// <summary>Sets an object's member to a string; returns the object.</summary>
		public OrderedJson Set(string key, string value)
		{
			return Set(key, String(value));
		}

		/// <summary>Sets an object's member to a number; returns the object.</summary>
		public OrderedJson Set(string key, double value)
		{
			return Set(key, Of(value));
		}

		/// <summary>Removes an object's member of this key; whether there was one.</summary>
		public bool Remove(string key)
		{
			return members != null && members.RemoveAll(m => m.Key == key) > 0;
		}

		/// <summary>Adds an item to an array; returns the array.</summary>
		public OrderedJson Add(OrderedJson value)
		{
			if (items == null)
			{
				throw new InvalidOperationException("only an array has items");
			}
			items.Add(value);
			return this;
		}

		/// <summary>Puts an item into an array at a place (0 the first; past the end adds it last); returns the array.</summary>
		public OrderedJson Insert(int index, OrderedJson value)
		{
			if (items == null)
			{
				throw new InvalidOperationException("only an array has items");
			}
			items.Insert(Math.Max(0, Math.Min(index, items.Count)), value);
			return this;
		}

		/// <summary>Replaces an array's item at a place; returns the array.</summary>
		public OrderedJson SetItem(int index, OrderedJson value)
		{
			if (items == null)
			{
				throw new InvalidOperationException("only an array has items");
			}
			items[index] = value;
			return this;
		}

		/// <summary>Takes an array's item out at a place; whether there was one.</summary>
		public bool RemoveAt(int index)
		{
			if (items == null || index < 0 || index >= items.Count)
			{
				return false;
			}
			items.RemoveAt(index);
			return true;
		}

		/// <summary>Puts a member into an object at a place (an existing one of the key taken out first; past the end adds it last); returns the object.</summary>
		public OrderedJson InsertMember(int index, string key, OrderedJson value)
		{
			if (members == null)
			{
				throw new InvalidOperationException("only an object has members");
			}
			int at = members.FindIndex(m => m.Key == key);
			if (at >= 0)
			{
				members.RemoveAt(at);
				index = at < index ? index - 1 : index;
			}
			members.Insert(Math.Max(0, Math.Min(index, members.Count)), new KeyValuePair<string, OrderedJson>(key, value));
			return this;
		}

		/// <summary>Gives an object's member a new key where it is (its value kept); whether there was one of the old key and none of the new.</summary>
		public bool Rename(string key, string newKey)
		{
			if (members == null || key == newKey || members.Any(m => m.Key == newKey))
			{
				return false;
			}
			int at = members.FindIndex(m => m.Key == key);
			if (at < 0)
			{
				return false;
			}
			members[at] = new KeyValuePair<string, OrderedJson>(newKey, members[at].Value);
			return true;
		}

		/// <summary>A deep copy without the source text it was read from (Raw null throughout), for a value that is changed and written afresh.</summary>
		public OrderedJson Detached()
		{
			OrderedJson copy = new OrderedJson(Kind, Text);
			if (members != null)
			{
				copy.members.AddRange(members.Select(m => new KeyValuePair<string, OrderedJson>(m.Key, m.Value.Detached())));
			}
			if (items != null)
			{
				copy.items.AddRange(items.Select(i => i.Detached()));
			}
			return copy;
		}

		/// <summary>A deep copy (Raw kept).</summary>
		public OrderedJson Clone()
		{
			OrderedJson copy = new OrderedJson(Kind, Text) { Raw = Raw };
			if (members != null)
			{
				copy.members.AddRange(members.Select(m => new KeyValuePair<string, OrderedJson>(m.Key, m.Value.Clone())));
			}
			if (items != null)
			{
				copy.items.AddRange(items.Select(i => i.Clone()));
			}
			return copy;
		}

		/// <summary>Whether two values hold the same: the same kinds, texts, keys in the same order and items.</summary>
		public bool SameAs(OrderedJson other)
		{
			if (other == null || other.Kind != Kind || other.Text != Text)
			{
				return false;
			}
			if (members != null)
			{
				return members.Count == other.members.Count && members.Zip(other.members, (a, b) => a.Key == b.Key && a.Value.SameAs(b.Value)).All(same => same);
			}
			return items == null || items.Count == other.items.Count && items.Zip(other.items, (a, b) => a.SameAs(b)).All(same => same);
		}

		/// <summary>The value as JSON text, indented with tabs as the game's files are.</summary>
		public override string ToString()
		{
			StringBuilder text = new StringBuilder();
			Write(text, 0);
			return text.ToString();
		}

		/// <summary>Writes the value at this depth of tabs.</summary>
		public void Write(StringBuilder text, int depth)
		{
			switch (Kind)
			{
				case Kinds.String:
					Quote(text, Text);
					break;
				case Kinds.Number:
				case Kinds.Bool:
					text.Append(Text);
					break;
				case Kinds.Null:
					text.Append("null");
					break;
				case Kinds.Object:
					if (members.Count == 0)
					{
						text.Append("{}");
						break;
					}
					text.Append("{\n");
					for (int i = 0; i < members.Count; i++)
					{
						text.Append('\t', depth + 1);
						Quote(text, members[i].Key);
						text.Append(": ");
						members[i].Value.Write(text, depth + 1);
						text.Append(i + 1 < members.Count ? ",\n" : "\n");
					}
					text.Append('\t', depth).Append('}');
					break;
				case Kinds.Array:
					if (items.Count == 0)
					{
						text.Append("[]");
						break;
					}
					text.Append("[\n");
					for (int i = 0; i < items.Count; i++)
					{
						text.Append('\t', depth + 1);
						items[i].Write(text, depth + 1);
						text.Append(i + 1 < items.Count ? ",\n" : "\n");
					}
					text.Append('\t', depth).Append(']');
					break;
			}
		}

		/// <summary>Parses JSON text (comments allowed). Throws a JsonMistake (a FormatException) naming the line and column of a mistake.</summary>
		public static OrderedJson Parse(string text)
		{
			Reader reader = new Reader(text ?? "");
			reader.Skip();
			OrderedJson value = reader.Value();
			reader.Skip();
			if (!reader.AtEnd)
			{
				throw reader.Mistake("text after the end of the JSON", JsonMistake.After);
			}
			return value;
		}

		/// <summary>Writes a string in quotes with JSON's escapes.</summary>
		private static void Quote(StringBuilder text, string value)
		{
			text.Append('"');
			foreach (char c in value)
			{
				switch (c)
				{
					case '"':
						text.Append("\\\"");
						break;
					case '\\':
						text.Append("\\\\");
						break;
					case '\n':
						text.Append("\\n");
						break;
					case '\r':
						text.Append("\\r");
						break;
					case '\t':
						text.Append("\\t");
						break;
					default:
						if (c < ' ')
						{
							text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
						}
						else
						{
							text.Append(c);
						}
						break;
				}
			}
			text.Append('"');
		}

		/// <summary>Reads JSON text a character at a time.</summary>
		private sealed class Reader
		{
			private readonly string text;

			private int at;

			public Reader(string text)
			{
				this.text = text;
			}

			public bool AtEnd => at >= text.Length;

			/// <summary>Skips whitespace and comments.</summary>
			public void Skip()
			{
				while (at < text.Length)
				{
					char c = text[at];
					if (char.IsWhiteSpace(c) || c == '\uFEFF')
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
						at = end < 0 ? text.Length : end + 2;
					}
					else
					{
						return;
					}
				}
			}

			public OrderedJson Value()
			{
				if (AtEnd)
				{
					throw Mistake("the text ends where a value should be", JsonMistake.EndValue);
				}
				char c = text[at];
				if (c == '{')
				{
					return ObjectValue();
				}
				if (c == '[')
				{
					return ArrayValue();
				}
				if (c == '"')
				{
					return String(StringValue());
				}
				if (c == '-' || char.IsDigit(c))
				{
					int start = at;
					while (at < text.Length && "+-.eE0123456789".IndexOf(text[at]) >= 0)
					{
						at++;
					}
					string number = text.Substring(start, at - start);
					if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
					{
						throw Mistake("a number that can't be read: " + number, JsonMistake.Number, number, start);
					}
					return NumberText(number);
				}
				foreach ((string word, OrderedJson value) in new[] { ("true", Bool(true)), ("false", Bool(false)), ("null", Null()) })
				{
					if (string.CompareOrdinal(text, at, word, 0, word.Length) == 0)
					{
						at += word.Length;
						return value;
					}
				}
				throw Mistake("an unexpected " + c, JsonMistake.Unexpected, c.ToString());
			}

			private OrderedJson ObjectValue()
			{
				OrderedJson value = OrderedJson.Object();
				at++;
				Skip();
				if (!AtEnd && text[at] == '}')
				{
					at++;
					return value;
				}
				while (true)
				{
					Skip();
					if (AtEnd || text[at] != '"')
					{
						throw Mistake("a key in quotes was expected", JsonMistake.Key);
					}
					string key = StringValue();
					Skip();
					if (AtEnd || text[at] != ':')
					{
						throw Mistake("a : after the key " + key + " was expected", JsonMistake.Colon, key);
					}
					at++;
					Skip();
					int start = at;
					OrderedJson member = Value();
					member.Raw = text.Substring(start, at - start);
					value.members.Add(new KeyValuePair<string, OrderedJson>(key, member));
					Skip();
					if (AtEnd)
					{
						throw Mistake("the text ends inside an object", JsonMistake.EndObject);
					}
					if (text[at] == ',')
					{
						at++;
						Skip();
						if (!AtEnd && text[at] == '}')
						{
							at++;
							return value;
						}
						continue;
					}
					if (text[at] == '}')
					{
						at++;
						return value;
					}
					throw Mistake("a , or } was expected", JsonMistake.CommaObject);
				}
			}

			private OrderedJson ArrayValue()
			{
				OrderedJson value = OrderedJson.Array();
				at++;
				Skip();
				if (!AtEnd && text[at] == ']')
				{
					at++;
					return value;
				}
				while (true)
				{
					Skip();
					value.items.Add(Value());
					Skip();
					if (AtEnd)
					{
						throw Mistake("the text ends inside a list", JsonMistake.EndList);
					}
					if (text[at] == ',')
					{
						at++;
						Skip();
						if (!AtEnd && text[at] == ']')
						{
							at++;
							return value;
						}
						continue;
					}
					if (text[at] == ']')
					{
						at++;
						return value;
					}
					throw Mistake("a , or ] was expected", JsonMistake.CommaList);
				}
			}

			private string StringValue()
			{
				StringBuilder value = new StringBuilder();
				int opened = at;
				at++;
				while (at < text.Length)
				{
					char c = text[at++];
					if (c == '"')
					{
						return value.ToString();
					}
					if (c != '\\')
					{
						value.Append(c);
						continue;
					}
					if (at >= text.Length)
					{
						break;
					}
					char escaped = text[at++];
					switch (escaped)
					{
						case 'n':
							value.Append('\n');
							break;
						case 'r':
							value.Append('\r');
							break;
						case 't':
							value.Append('\t');
							break;
						case 'b':
							value.Append('\b');
							break;
						case 'f':
							value.Append('\f');
							break;
						case 'u':
							if (at + 4 > text.Length || !int.TryParse(text.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
							{
								throw Mistake("a \\u escape that can't be read", JsonMistake.Escape);
							}
							value.Append((char)code);
							at += 4;
							break;
						default:
							value.Append(escaped);
							break;
					}
				}
				throw Mistake("a string that never ends", JsonMistake.StringEnd, null, opened);
			}

			public JsonMistake Mistake(string what, string code, string value = null, int where = -1)
			{
				int place = Math.Min(where >= 0 ? where : at, text.Length);
				int line = 1 + text.Take(place).Count(c => c == '\n');
				int column = place - (place > 0 ? text.LastIndexOf('\n', place - 1) + 1 : 0) + 1;
				return new JsonMistake(what + " (line " + line + ")", code, value, line, column, place);
			}
		}
	}

	/// <summary>A mistake in JSON text (OrderedJson.Parse): its message in English with its line (as before), and what it is (Code, a value it names), its line and column (from 1) and its place in the text (from 0), so a code box marks it where it is and words it in the language in use.</summary>
	public sealed class JsonMistake : FormatException
	{
		/// <summary>The text goes on after the end of the JSON.</summary>
		public const string After = "after";

		/// <summary>The text ends where a value should be.</summary>
		public const string EndValue = "end_value";

		/// <summary>A number that can't be read (Value: it).</summary>
		public const string Number = "number";

		/// <summary>A character no value starts with (Value: it).</summary>
		public const string Unexpected = "unexpected";

		/// <summary>A key in quotes was expected.</summary>
		public const string Key = "key";

		/// <summary>A : after a key was expected (Value: the key).</summary>
		public const string Colon = "colon";

		/// <summary>The text ends inside an object.</summary>
		public const string EndObject = "end_object";

		/// <summary>A , or } was expected.</summary>
		public const string CommaObject = "comma_object";

		/// <summary>The text ends inside a list.</summary>
		public const string EndList = "end_list";

		/// <summary>A , or ] was expected.</summary>
		public const string CommaList = "comma_list";

		/// <summary>A backslash-u escape that can't be read.</summary>
		public const string Escape = "escape";

		/// <summary>A string that never ends (placed at its opening quote).</summary>
		public const string StringEnd = "string_end";

		/// <summary>A mistake: its English message, code, the value it names (or null), line and column (from 1), place (from 0).</summary>
		public JsonMistake(string message, string code, string value, int line, int column, int place) : base(message)
		{
			Code = code;
			Value = value;
			Line = line;
			Column = column;
			Place = place;
		}

		/// <summary>What the mistake is (one of the constants).</summary>
		public string Code { get; }

		/// <summary>The value it names (a number, a character, a key), or null.</summary>
		public string Value { get; }

		/// <summary>Its line, from 1.</summary>
		public int Line { get; }

		/// <summary>Its column, from 1.</summary>
		public int Column { get; }

		/// <summary>Its place in the text, from 0.</summary>
		public int Place { get; }
	}
}
