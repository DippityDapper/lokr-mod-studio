using System;
using System.Linq;

namespace Lokr.Studio
{
	/// <summary>Whether words typed in a search box find a line of a list: every word typed is in one of the line's texts, case, spaces and _ aside (so "flare gather" finds ArcanistFlareGather and "Arcanist flare gather").</summary>
	public static class SearchWords
	{
		/// <summary>Whether every word of a search is in one of the texts (nothing typed: true).</summary>
		public static bool Matches(string search, params string[] texts)
		{
			string[] words = (search ?? "").Split(new[] { ' ', '_' }, StringSplitOptions.RemoveEmptyEntries).Select(Squeezed).Where(w => w.Length > 0).ToArray();
			if (words.Length == 0)
			{
				return true;
			}
			string[] squeezed = (texts ?? new string[0]).Select(Squeezed).ToArray();
			return words.All(w => squeezed.Any(t => t.Contains(w)));
		}

		/// <summary>A text in lower case without spaces or _.</summary>
		public static string Squeezed(string text)
		{
			return new string((text ?? "").Where(c => !char.IsWhiteSpace(c) && c != '_').Select(char.ToLowerInvariant).ToArray());
		}
	}
}
