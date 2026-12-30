using System.Text;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Effects
{
	/// <summary>A look's name as words for the screens: the game's and the mods' names have no text of their own, so "GenericReviveFXMega" shows as "Generic revive" and "SparkBoltProjectile" as "Spark bolt" (the suffixes the game's names carry dropped, the words split where the case changes, the first capitalised).</summary>
	public static class LookNames
	{
		private static readonly Regex Suffix = new Regex("(_?(FX)?Mega|_?FX|_?Projectile|_?Proj)$");

		/// <summary>A look's name as words (the name itself when nothing is left of it).</summary>
		public static string Words(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return name ?? "";
			}
			string bare = Suffix.Replace(name, "");
			if (bare.Length == 0)
			{
				bare = name;
			}
			StringBuilder words = new StringBuilder();
			for (int i = 0; i < bare.Length; i++)
			{
				char c = bare[i];
				if (c == '_' || c == '-' || c == ' ')
				{
					if (words.Length > 0 && words[words.Length - 1] != ' ')
					{
						words.Append(' ');
					}
					continue;
				}
				bool split = i > 0 && words.Length > 0 && words[words.Length - 1] != ' ' && (char.IsUpper(c) && (char.IsLower(bare[i - 1]) || i + 1 < bare.Length && char.IsLower(bare[i + 1]) && char.IsUpper(bare[i - 1])) || char.IsDigit(c) && !char.IsDigit(bare[i - 1]));
				if (split)
				{
					words.Append(' ');
				}
				words.Append(words.Length == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
			}
			return words.ToString().Trim();
		}
	}
}
