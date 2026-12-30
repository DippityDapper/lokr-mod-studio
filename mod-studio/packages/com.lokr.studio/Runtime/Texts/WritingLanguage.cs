using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Texts
{
	/// <summary>The language a mod's text is written in, on every screen at once (the workbench's Words, the hero page, the ability screen's Words, the Translations page), apart from the program's own language: English, another of the game's sixteen, or a language the mod adds; changing it raises Changed, and each screen's texts show it, the English beneath and Not translated where it has none.</summary>
	public static class WritingLanguage
	{
		private static string current = TextLanguages.English;

		/// <summary>Raised when the language written changes.</summary>
		public static event Action Changed;

		/// <summary>The language written now (a strings file's code).</summary>
		public static string Current => current;

		/// <summary>Whether English is written now.</summary>
		public static bool InEnglish => current == TextLanguages.English;

		/// <summary>Writes in a language from now on, on every screen (Changed raised when it is another; empty: English).</summary>
		public static void Set(string language)
		{
			string code = TextLanguages.Code(string.IsNullOrWhiteSpace(language) ? TextLanguages.English : language);
			if (code == current)
			{
				return;
			}
			current = code;
			Changed?.Invoke();
		}

		/// <summary>The languages a mod has: English, those it has a table of (strings/&lt;code&gt;.json) and those it adds (languages/), the game's first in the game's order, then the others by code.</summary>
		public static List<string> OfMod(string modRoot)
		{
			IEnumerable<string> tables = ModTexts.Read(modRoot).Languages;
			IEnumerable<string> own = TextLanguages.ModOwn(modRoot).Select(l => l.code);
			return Ordered(new[] { TextLanguages.English }.Concat(tables).Concat(own));
		}

		/// <summary>The languages offered to write in: English, the game's other fifteen in the game's order, then the mod's own and any other it has text in, and the one written now.</summary>
		public static List<string> Offered(string modRoot)
		{
			return Ordered(TextLanguages.Game.Concat(OfMod(modRoot)).Concat(new[] { current }));
		}

		/// <summary>Languages each once, English and the game's first in the game's order, then the others by code.</summary>
		public static List<string> Ordered(IEnumerable<string> languages)
		{
			List<string> codes = languages.Where(l => !string.IsNullOrWhiteSpace(l)).Select(TextLanguages.Code).Where(c => !c.EndsWith(".patch", StringComparison.Ordinal)).Distinct().ToList();
			return codes.OrderBy(c => TextLanguages.IsGames(c) ? TextLanguages.Game.ToList().IndexOf(c) : TextLanguages.Game.Count).ThenBy(c => c, StringComparer.Ordinal).ToList();
		}

		/// <summary>Whether a text isn't translated into a language: it has English but nothing in the language (never so for English).</summary>
		public static bool NotTranslated(string language, string english, string translated)
		{
			return TextLanguages.Code(language) != TextLanguages.English && !string.IsNullOrWhiteSpace(english) && string.IsNullOrWhiteSpace(translated);
		}

		/// <summary>How much of a mod's English a language has: the texts with English, and how many of them have text in the language too (English: all of them).</summary>
		public static (int done, int of) Progress(ModTexts texts, string language)
		{
			int of = texts.Keys(TextLanguages.English).Count(k => !string.IsNullOrWhiteSpace(texts.Get(k, TextLanguages.English)));
			return (of - texts.Missing(language).Count, of);
		}

		/// <summary>A character's texts not translated into a language, by part code (name, story, a recruit's talk, text and join lines), in that order.</summary>
		public static List<string> NotTranslated(CharacterDraft draft, string language)
		{
			List<(string part, CharacterText text)> parts = new List<(string, CharacterText)> { ("name", draft.Name), ("story", draft.Lore) };
			if (draft.Roster.Recruit != null)
			{
				parts.Add(("talk", draft.RecruitLines[RecruitLine.Talk]));
				parts.Add(("text", draft.RecruitLines[RecruitLine.Text]));
				parts.Add(("join", draft.RecruitLines[RecruitLine.Join]));
			}
			return parts.Where(p => NotTranslated(language, p.text.InEnglish, p.text[language])).Select(p => p.part).ToList();
		}

		/// <summary>Whether a language is one the mod adds itself (languages/&lt;code&gt;.json), not one of the game's.</summary>
		public static bool IsModsOwn(string modRoot, string language)
		{
			string code = TextLanguages.Code(language);
			return !TextLanguages.IsGames(code) && TextLanguages.ModOwn(modRoot).Any(l => l.code == code);
		}

		/// <summary>The mod's strings table a language's text goes in (it may not be there yet).</summary>
		public static string TablePath(string modRoot, string language)
		{
			return Path.Combine(modRoot, ModFolders.Strings, TextLanguages.Code(language) + ".json");
		}
	}
}
