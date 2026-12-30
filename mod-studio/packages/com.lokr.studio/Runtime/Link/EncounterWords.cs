using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Lokr.Studio
{
	/// <summary>The game's ids in words, for things its text has no name for: an encounter's id made readable ("combat_caveWolves" is "Cave Wolves", "combat_orcAmbush2_1" is "Orc Ambush 2-1"), and an id's parts spaced ("dodge_trait", "darkArmy").</summary>
	public static class EncounterWords
	{
		/// <summary>What the game's encounter ids start with that says nothing (combat_).</summary>
		public static readonly string[] Starts = { "combat_" };

		/// <summary>The short words kept lower case inside a readable name.</summary>
		private static readonly HashSet<string> Small = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "a", "an", "and", "as", "at", "by", "for", "from", "in", "into", "of", "on", "or", "the", "to", "with" };

		/// <summary>An encounter's id made readable: without combat_ before it, its words split at capitals, digits and _ (two numbers joined by -), each word capitalised but the short ones inside it; the id itself when nothing is left.</summary>
		public static string Readable(string encounter)
		{
			if (string.IsNullOrWhiteSpace(encounter))
			{
				return encounter ?? "";
			}
			string id = encounter.Trim();
			foreach (string start in Starts)
			{
				if (id.StartsWith(start, StringComparison.OrdinalIgnoreCase) && id.Length > start.Length)
				{
					id = id.Substring(start.Length);
				}
			}
			List<string> words = Words(id);
			if (words.Count == 0)
			{
				return encounter;
			}
			StringBuilder name = new StringBuilder();
			for (int i = 0; i < words.Count; i++)
			{
				string word = words[i];
				bool number = char.IsDigit(word[0]);
				if (i > 0)
				{
					name.Append(number && char.IsDigit(words[i - 1][0]) ? "-" : " ");
				}
				if (number)
				{
					name.Append(word);
				}
				else if (i > 0 && Small.Contains(word))
				{
					name.Append(word.ToLowerInvariant());
				}
				else if (word.All(char.IsUpper))
				{
					name.Append(word);
				}
				else
				{
					name.Append(char.ToUpper(word[0], CultureInfo.InvariantCulture)).Append(word.Substring(1));
				}
			}
			return name.ToString();
		}

		/// <summary>An id's words joined by spaces, split at capitals, digits and _ ("dodge_trait" is "dodge trait", "darkArmy2" is "dark Army 2").</summary>
		public static string Spaced(string id)
		{
			return string.Join(" ", Words(id ?? ""));
		}

		/// <summary>An id's words: split at _, -, spaces, a capital after a small letter, a capital starting a word after capitals ("BFv2": "B", "Fv", "2"), and where letters and digits meet.</summary>
		public static List<string> Words(string id)
		{
			List<string> words = new List<string>();
			StringBuilder word = new StringBuilder();
			void Flush()
			{
				if (word.Length > 0)
				{
					words.Add(word.ToString());
					word.Clear();
				}
			}
			for (int i = 0; i < id.Length; i++)
			{
				char c = id[i];
				if (c == '_' || c == '-' || char.IsWhiteSpace(c))
				{
					Flush();
					continue;
				}
				if (word.Length > 0)
				{
					char last = word[word.Length - 1];
					bool next = i + 1 < id.Length && char.IsLower(id[i + 1]);
					if ((char.IsUpper(c) && (char.IsLower(last) || char.IsDigit(last))) || (char.IsUpper(c) && char.IsUpper(last) && next) || (char.IsDigit(c) != char.IsDigit(last)))
					{
						Flush();
					}
				}
				word.Append(c);
			}
			Flush();
			return words;
		}
	}
}
