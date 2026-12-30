using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>What the game link did, for a bug report (StudioBugReport, "the game link's log"): the link started and stopped, connections made and lost, each request sent (its type, id and short fields) and the game's answer to it, and each event the game sent, one line each with its time; the last MostLines are kept. Callable from any thread.</summary>
	public sealed class GameLinkLog
	{
		/// <summary>How many lines are kept, the newest.</summary>
		public const int MostLines = 500;

		/// <summary>How long a field's value may be in a line before it is cut.</summary>
		public const int MostValueChars = 80;

		private readonly object gate = new object();

		private readonly Queue<string> lines = new Queue<string>();

		private int dropped;

		/// <summary>The lines kept, oldest first.</summary>
		public IReadOnlyList<string> Lines
		{
			get
			{
				lock (gate)
				{
					return lines.ToList();
				}
			}
		}

		/// <summary>How many older lines were let go to keep MostLines.</summary>
		public int Dropped
		{
			get
			{
				lock (gate)
				{
					return dropped;
				}
			}
		}

		/// <summary>Adds a line, after the time it is added.</summary>
		public void Add(string line)
		{
			string stamped = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + (line ?? "");
			lock (gate)
			{
				lines.Enqueue(stamped);
				while (lines.Count > MostLines)
				{
					lines.Dequeue();
					dropped++;
				}
			}
		}

		/// <summary>The log as a text file's lines, a line first saying how many older ones were let go when any were (a line saying so when there are none).</summary>
		public string Text()
		{
			StringBuilder text = new StringBuilder();
			lock (gate)
			{
				if (dropped > 0)
				{
					text.Append("(").Append(dropped.ToString(CultureInfo.InvariantCulture)).Append(" older lines left out)\n");
				}
				foreach (string line in lines)
				{
					text.Append(line).Append('\n');
				}
				if (lines.Count == 0)
				{
					text.Append("(nothing yet: the link hasn't been started, or did nothing)\n");
				}
			}
			return text.ToString();
		}

		/// <summary>A message's fields but its type and id, short: " name=value" for text, numbers and true or false (text past MostValueChars cut with "…"), " name=[n]" for a list and " name={n}" for an object (how many they hold), so a line never carries a whole file.</summary>
		public static string Fields(JSONNode message)
		{
			if (message == null || !message.IsObject)
			{
				return "";
			}
			StringBuilder text = new StringBuilder();
			foreach (KeyValuePair<string, JSONNode> field in message.Linq)
			{
				if (field.Key == "type" || field.Key == "id")
				{
					continue;
				}
				text.Append(' ').Append(field.Key).Append('=');
				JSONNode value = field.Value;
				if (value == null || value.IsNull)
				{
					text.Append("null");
				}
				else if (value.IsArray)
				{
					text.Append('[').Append(value.Count.ToString(CultureInfo.InvariantCulture)).Append(']');
				}
				else if (value.IsObject)
				{
					text.Append('{').Append(value.Count.ToString(CultureInfo.InvariantCulture)).Append('}');
				}
				else if (value.IsBoolean)
				{
					text.Append(value.AsBool ? "true" : "false");
				}
				else
				{
					string said = value.Value ?? "";
					said = said.Replace("\r", " ").Replace("\n", " ");
					text.Append(said.Length > MostValueChars ? said.Substring(0, MostValueChars) + "…" : said);
				}
			}
			return text.ToString();
		}
	}
}
