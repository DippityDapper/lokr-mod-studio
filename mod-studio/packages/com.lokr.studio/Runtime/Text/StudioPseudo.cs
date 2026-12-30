using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Lokr.Studio
{
	/// <summary>The test language (qps, -lang qps): made from English, never a file translators keep; each text's letters accented (so a text left in plain English stands out), stretched about a third longer with words added (as many translations are), and wrapped in brackets (so a cut-off end shows); placeholders ({mod}) and rich-text tags kept as they are, and texts without letters (a full stop, a separator) left alone.</summary>
	public static class StudioPseudo
	{
		/// <summary>How much longer than English each text is made, as a share of its own length.</summary>
		public const float Stretch = 0.35f;

		/// <summary>The test language's name in the language picker.</summary>
		public const string Name = "Pseudo (qps)";

		private const string Plain = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

		private const string Accented = "áƀçðéƒĝĥîĵķļɱñöþǫŕšţûṽŵẋýžÅƁÇĐÉƑĜĤÎĴĶĻṀÑÖÞǪŔŠŢÛṼŴẊÝŽ";

		private static readonly string[] Filler = { "ļöŕéɱ", "îþšûɱ", "ðöļöŕ", "šîţ", "åɱéţ", "çöñšé", "ţéţûŕ", "åðîþ", "éļîţ", "šéð" };

		/// <summary>The test language from the source language's strings.</summary>
		public static StudioLanguage From(StudioLanguage english)
		{
			Dictionary<string, string> strings = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, string> entry in english.Strings)
			{
				strings[entry.Key] = Of(entry.Value);
			}
			return StudioLanguage.Made(StudioText.Pseudo, Name, english.BodyFonts, strings);
		}

		/// <summary>One English text in the test language: "[Ŷöûŕ ɱöðš ļöŕéɱ]"; a text without letters as it is.</summary>
		public static string Of(string english)
		{
			if (string.IsNullOrEmpty(english) || !english.Any(char.IsLetter))
			{
				return english ?? "";
			}
			StringBuilder made = new StringBuilder("[");
			int shown = 0;
			for (int i = 0; i < english.Length; i++)
			{
				char c = english[i];
				char close = c == '{' ? '}' : c == '<' ? '>' : '\0';
				int end = close == '\0' ? -1 : english.IndexOf(close, i + 1);
				if (end > i)
				{
					made.Append(english, i, end - i + 1);
					i = end;
					continue;
				}
				int at = Plain.IndexOf(c);
				made.Append(at >= 0 ? Accented[at] : c);
				shown++;
			}
			int wanted = (int)Math.Ceiling(shown * Stretch);
			int added = 0;
			for (int word = 0; added < wanted; word++)
			{
				string next = Filler[word % Filler.Length];
				made.Append(' ').Append(next);
				added += next.Length + 1;
			}
			return made.Append(']').ToString();
		}
	}
}
