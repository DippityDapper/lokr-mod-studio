using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Characters
{
	/// <summary>A mod's content files read and written as the game's own and the kit's are: comments allowed when reading (as the game reads mods' files); written with tab indents, one key per line, arrays of plain values on one line and keys in the order they came, a newline at the end.</summary>
	public static class CharacterJson
	{
		/// <summary>A file's text as a node (comments stripped, as the game reads mods' files); null when it isn't JSON.</summary>
		public static JSONNode Read(string text)
		{
			if (text == null)
			{
				return null;
			}
			try
			{
				return JSONNode.Parse(JsonText.StripComments(text));
			}
			catch (System.Exception)
			{
				return null;
			}
		}

		/// <summary>A node as a content file's text, ending with a newline.</summary>
		public static string Write(JSONNode node)
		{
			StringBuilder text = new StringBuilder();
			Write(text, node, 0);
			return text.Append('\n').ToString();
		}

		/// <summary>Whether two nodes hold the same JSON (keys in the same order, numbers by value).</summary>
		public static bool Same(JSONNode a, JSONNode b)
		{
			if (Missing(a) || Missing(b))
			{
				return Missing(a) && Missing(b);
			}
			return Write(a) == Write(b);
		}

		/// <summary>Whether a node is absent: null or the lazy stand-in IronJSON gives for a missing key.</summary>
		public static bool Missing(JSONNode node)
		{
			return ReferenceEquals(node, null) || node == null;
		}

		/// <summary>A number as the files write it: as short as reads back the same.</summary>
		public static string Number(double value)
		{
			return value.ToString("R", CultureInfo.InvariantCulture);
		}

		private static void Write(StringBuilder text, JSONNode node, int depth)
		{
			if (node.IsObject)
			{
				List<KeyValuePair<string, JSONNode>> pairs = node.Linq.ToList();
				if (pairs.Count == 0)
				{
					text.Append("{}");
					return;
				}
				text.Append("{\n");
				for (int i = 0; i < pairs.Count; i++)
				{
					text.Append('\t', depth + 1).Append(JsonText.Quote(pairs[i].Key)).Append(": ");
					Write(text, pairs[i].Value, depth + 1);
					text.Append(i < pairs.Count - 1 ? ",\n" : "\n");
				}
				text.Append('\t', depth).Append('}');
			}
			else if (node.IsArray)
			{
				List<JSONNode> items = node.Children.ToList();
				if (items.All(item => !item.IsObject && !item.IsArray))
				{
					text.Append('[').Append(string.Join(", ", items.Select(Scalar))).Append(']');
					return;
				}
				text.Append("[\n");
				for (int i = 0; i < items.Count; i++)
				{
					text.Append('\t', depth + 1);
					Write(text, items[i], depth + 1);
					text.Append(i < items.Count - 1 ? ",\n" : "\n");
				}
				text.Append('\t', depth).Append(']');
			}
			else
			{
				text.Append(Scalar(node));
			}
		}

		private static string Scalar(JSONNode node)
		{
			if (node.IsString)
			{
				return JsonText.Quote(node.Value);
			}
			if (node.IsNumber)
			{
				return Number(node.AsDouble);
			}
			if (node.IsBoolean)
			{
				return node.AsBool ? "true" : "false";
			}
			return "null";
		}
	}
}
