using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Lokr.Studio.Art
{
	/// <summary>A JSON object that keeps its keys in the order they were read or added.</summary>
	public sealed class ArtJsonObject
	{
		/// <summary>The keys in order.</summary>
		public readonly List<string> Keys = new List<string>();
		/// <summary>The values by key.</summary>
		public readonly Dictionary<string, object> Values = new Dictionary<string, object>();

		/// <summary>Gets a value, or null when the key is missing.</summary>
		public object Get(string key)
		{
			object v;
			return Values.TryGetValue(key, out v) ? v : null;
		}

		/// <summary>Sets a value, adding the key at the end when it is new.</summary>
		public void Set(string key, object value)
		{
			if (!Values.ContainsKey(key))
				Keys.Add(key);
			Values[key] = value;
		}

		/// <summary>Removes a key when present.</summary>
		public void Remove(string key)
		{
			if (Values.Remove(key))
				Keys.Remove(key);
		}

		/// <summary>The object under a key, made when it is missing or not an object.</summary>
		public ArtJsonObject Child(string key)
		{
			ArtJsonObject o = Get(key) as ArtJsonObject;
			if (o == null)
			{
				o = new ArtJsonObject();
				Set(key, o);
			}
			return o;
		}
	}

	/// <summary>JSON that can't be read, and where (for the log: notes give only the place).</summary>
	public sealed class ArtJsonException : FormatException
	{
		/// <summary>The character where it went wrong.</summary>
		public readonly int At;

		/// <summary>A mistake at a character.</summary>
		public ArtJsonException(string what, int at) : base(what + " at " + at)
		{
			At = at;
		}
	}

	/// <summary>A small JSON reader and writer (objects, arrays, strings, numbers, true, false, null), enough to update flipbook.json and keep what else it holds.</summary>
	public static class ArtJson
	{
		/// <summary>Parses JSON text into ArtJsonObject, List of object, string, double, bool or null; throws ArtJsonException when it isn't JSON.</summary>
		public static object Parse(string text)
		{
			int i = 0;
			object v = Value(text, ref i);
			Skip(text, ref i);
			if (i < text.Length)
				throw new ArtJsonException("unexpected text after the JSON value", i);
			return v;
		}

		/// <summary>Writes a value as indented JSON.</summary>
		public static string Write(object value)
		{
			StringBuilder sb = new StringBuilder();
			Write(sb, value, 0);
			sb.Append('\n');
			return sb.ToString();
		}

		/// <summary>Appends one value at an indent depth.</summary>
		static void Write(StringBuilder sb, object v, int depth)
		{
			if (v == null) { sb.Append("null"); return; }
			if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
			if (v is string) { Quote(sb, (string)v); return; }
			if (v is double || v is float || v is int || v is long)
			{
				double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
				sb.Append(d == Math.Floor(d) && Math.Abs(d) < 1e15 ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString("R", CultureInfo.InvariantCulture));
				return;
			}
			ArtJsonObject o = v as ArtJsonObject;
			if (o != null)
			{
				if (o.Keys.Count == 0) { sb.Append("{}"); return; }
				sb.Append("{\n");
				for (int k = 0; k < o.Keys.Count; k++)
				{
					sb.Append(' ', (depth + 1) * 2);
					Quote(sb, o.Keys[k]);
					sb.Append(": ");
					Write(sb, o.Values[o.Keys[k]], depth + 1);
					sb.Append(k + 1 < o.Keys.Count ? ",\n" : "\n");
				}
				sb.Append(' ', depth * 2).Append('}');
				return;
			}
			List<object> list = v as List<object>;
			if (list != null)
			{
				sb.Append('[');
				for (int k = 0; k < list.Count; k++)
				{
					if (k > 0) sb.Append(", ");
					Write(sb, list[k], depth + 1);
				}
				sb.Append(']');
				return;
			}
			Quote(sb, v.ToString());
		}

		/// <summary>Appends a quoted, escaped string.</summary>
		static void Quote(StringBuilder sb, string s)
		{
			sb.Append('"');
			foreach (char c in s)
			{
				switch (c)
				{
					case '"': sb.Append("\\\""); break;
					case '\\': sb.Append("\\\\"); break;
					case '\n': sb.Append("\\n"); break;
					case '\r': sb.Append("\\r"); break;
					case '\t': sb.Append("\\t"); break;
					default:
						if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
						else sb.Append(c);
						break;
				}
			}
			sb.Append('"');
		}

		/// <summary>Skips white space.</summary>
		static void Skip(string t, ref int i)
		{
			while (i < t.Length && char.IsWhiteSpace(t[i]))
				i++;
		}

		/// <summary>Reads one value at i.</summary>
		static object Value(string t, ref int i)
		{
			Skip(t, ref i);
			if (i >= t.Length)
				throw new ArtJsonException("JSON ends too early", i);
			char c = t[i];
			if (c == '{')
			{
				i++;
				ArtJsonObject o = new ArtJsonObject();
				Skip(t, ref i);
				if (i < t.Length && t[i] == '}') { i++; return o; }
				while (true)
				{
					Skip(t, ref i);
					string key = Value(t, ref i) as string;
					if (key == null)
						throw new ArtJsonException("a JSON object's key must be a string", i);
					Skip(t, ref i);
					Expect(t, ref i, ':');
					o.Set(key, Value(t, ref i));
					Skip(t, ref i);
					if (i < t.Length && t[i] == ',') { i++; continue; }
					Expect(t, ref i, '}');
					return o;
				}
			}
			if (c == '[')
			{
				i++;
				List<object> list = new List<object>();
				Skip(t, ref i);
				if (i < t.Length && t[i] == ']') { i++; return list; }
				while (true)
				{
					list.Add(Value(t, ref i));
					Skip(t, ref i);
					if (i < t.Length && t[i] == ',') { i++; continue; }
					Expect(t, ref i, ']');
					return list;
				}
			}
			if (c == '"')
			{
				i++;
				StringBuilder sb = new StringBuilder();
				while (i < t.Length && t[i] != '"')
				{
					if (t[i] == '\\' && i + 1 < t.Length)
					{
						char e = t[i + 1];
						i += 2;
						switch (e)
						{
							case 'n': sb.Append('\n'); break;
							case 'r': sb.Append('\r'); break;
							case 't': sb.Append('\t'); break;
							case 'b': sb.Append('\b'); break;
							case 'f': sb.Append('\f'); break;
							case 'u':
								sb.Append((char)int.Parse(t.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
								i += 4;
								break;
							default: sb.Append(e); break;
						}
					}
					else
						sb.Append(t[i++]);
				}
				Expect(t, ref i, '"');
				return sb.ToString();
			}
			if (t.Length - i >= 4 && string.CompareOrdinal(t, i, "true", 0, 4) == 0) { i += 4; return true; }
			if (t.Length - i >= 5 && string.CompareOrdinal(t, i, "false", 0, 5) == 0) { i += 5; return false; }
			if (t.Length - i >= 4 && string.CompareOrdinal(t, i, "null", 0, 4) == 0) { i += 4; return null; }
			int start = i;
			while (i < t.Length && "+-0123456789.eE".IndexOf(t[i]) >= 0)
				i++;
			double d;
			if (i == start || !double.TryParse(t.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
				throw new ArtJsonException("not a JSON value", start);
			return d;
		}

		/// <summary>Consumes one expected character.</summary>
		static void Expect(string t, ref int i, char c)
		{
			if (i >= t.Length || t[i] != c)
				throw new ArtJsonException("expected '" + c + "'", i);
			i++;
		}
	}
}
