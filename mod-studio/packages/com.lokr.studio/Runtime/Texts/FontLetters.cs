using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Localization;

namespace Lokr.Studio.Texts
{
	/// <summary>The letters a language's text uses that its font in the game lacks (the game shows a box for each): the font of the language itself, or for a language a mod adds the font of the game's language it borrows (its base), as the game's own text check finds them (ModStrings.FontCharacters and MissingCharacters: the game's lists of each font's letters); none when the game has no lists to tell.</summary>
	public static class FontLetters
	{
		private static readonly Dictionary<string, HashSet<char>> fonts = new Dictionary<string, HashSet<char>>();

		/// <summary>The game's language whose font a language is drawn with: itself for one of the game's, a mod's own language's base (English when the mod has no such language).</summary>
		public static string FontOf(string modRoot, string language)
		{
			string code = TextLanguages.Code(language);
			if (TextLanguages.IsGames(code))
			{
				return code;
			}
			string based = ModLanguageFiles.Find(modRoot, code)?.Base;
			return TextLanguages.IsGames(based ?? "") ? TextLanguages.Code(based) : TextLanguages.English;
		}

		/// <summary>The letters of a game language's font (an empty set when the game has no lists).</summary>
		public static HashSet<char> Of(string gameLanguage)
		{
			string code = TextLanguages.Code(gameLanguage);
			if (!fonts.TryGetValue(code, out HashSet<char> font))
			{
				LocalizationManager.LanguageCode? language = ModStrings.BuiltInLanguageOf(code);
				font = language == null ? new HashSet<char>() : ModStrings.FontCharacters(language.Value);
				fonts[code] = font;
			}
			return font;
		}

		/// <summary>The letters of texts in a language its font lacks, each once in order (the game's MissingCharacters).</summary>
		public static List<char> Lacks(string modRoot, string language, IEnumerable<string> texts)
		{
			string font = FontOf(modRoot, language);
			LocalizationManager.LanguageCode? code = ModStrings.BuiltInLanguageOf(font);
			return code == null ? new List<char>() : ModStrings.MissingCharacters(code.Value, (texts ?? Enumerable.Empty<string>()).Where(t => !string.IsNullOrEmpty(t)), Of(font));
		}

		/// <summary>The letters of one text in a language its font lacks, each once in order.</summary>
		public static List<char> Lacks(string modRoot, string language, string text)
		{
			return Lacks(modRoot, language, new[] { text });
		}

		/// <summary>Letters as a modder reads them: each with a space between, at most most of them, "…" after when there are more.</summary>
		public static string Named(IReadOnlyList<char> letters, int most = 12)
		{
			return string.Join(" ", letters.Take(most).Select(c => c.ToString())) + (letters.Count > most ? " …" : "");
		}
	}
}
