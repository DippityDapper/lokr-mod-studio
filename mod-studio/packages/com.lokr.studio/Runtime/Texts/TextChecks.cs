using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Texts
{
	/// <summary>The words checks: text the mod has in English but not in another of its languages (one note per language, naming the parts), a translation that lost a {placeholder} its English has, and a {placeholder} naming a value the ability hasn't; each fixed by writing in that language.</summary>
	public static class TextChecks
	{
		/// <summary>The part codes a character's text has: its name, and a hero's story (the hero room's lore).</summary>
		public static readonly IReadOnlyList<string> CharacterParts = new[] { "name", "story" };

		/// <summary>The part codes of an ability's text, by part.</summary>
		public static string PartCode(AbilityTextPart part)
		{
			return part.ToString().ToLowerInvariant();
		}

		/// <summary>Problems of some parts' text (each a part code with its key) in the languages given (English's left out of missing), a text read by key and language; values, when given, the names a text's placeholders may use.</summary>
		public static List<PanelProblem> Of(IEnumerable<string> languages, IReadOnlyList<(string part, string key)> parts, Func<string, string, string> text, IReadOnlyCollection<string> values = null)
		{
			List<PanelProblem> problems = new List<PanelProblem>();
			List<string> all = languages.Select(TextLanguages.Code).Distinct().OrderBy(l => l == TextLanguages.English ? 0 : 1).ThenBy(l => l, StringComparer.Ordinal).ToList();
			foreach (string language in all.Where(l => l != TextLanguages.English))
			{
				List<string> missing = parts.Where(p => !string.IsNullOrWhiteSpace(text(p.key, TextLanguages.English)) && string.IsNullOrWhiteSpace(text(p.key, language))).Select(p => p.part).ToList();
				if (missing.Count > 0)
				{
					problems.Add(PanelProblem.Of(PanelProblems.TextMissing, false, PanelProblems.FixWrite, ("language", language), ("parts", string.Join(",", missing))).Fixing("language", language));
					problems[problems.Count - 1].Note = true;
				}
			}
			foreach ((string part, string key) in parts)
			{
				string english = text(key, TextLanguages.English);
				foreach (string language in all.Where(l => l != TextLanguages.English))
				{
					List<string> lost = TooltipText.Lost(english, text(key, language));
					if (lost.Count > 0)
					{
						problems.Add(PanelProblem.Of(PanelProblems.PlaceholderLost, false, PanelProblems.FixWrite, ("language", language), ("part", part), ("names", string.Join(", ", lost.Select(n => "{" + n + "}")))).Fixing("language", language));
					}
				}
				if (values == null)
				{
					continue;
				}
				foreach (string language in all.Count == 0 ? new List<string> { TextLanguages.English } : all)
				{
					foreach (string name in TooltipText.Placeholders(text(key, language)).Where(n => !values.Contains(n)))
					{
						problems.Add(PanelProblem.Of(PanelProblems.PlaceholderUnknown, false, PanelProblems.FixWrite, ("language", language), ("part", part), ("name", "{" + name + "}")).Fixing("language", language));
					}
				}
			}
			return problems;
		}

		/// <summary>A hero's recruit lines as text parts (the reply that goes to talk to it, what it says, the reply that recruits it), by part code.</summary>
		public static readonly IReadOnlyList<(string part, RecruitLine line)> RecruitParts = new[] { ("talk", RecruitLine.Talk), ("text", RecruitLine.Text), ("join", RecruitLine.Join) };

		/// <summary>A character's words problems: its name, and a hero's story and, while it has a recruit offer, its three recruit lines, in each of the mod's languages and those it has text in.</summary>
		public static List<PanelProblem> Of(CharacterDraft draft)
		{
			if (draft.NameKey == null && !draft.Name.Languages.Any())
			{
				return new List<PanelProblem>();
			}
			IEnumerable<string> languages = ModTexts.Read(draft.ModRoot).Languages.Concat(draft.Name.Languages).Concat(draft.Lore.Languages);
			List<(string part, string key)> parts = new List<(string, string)> { ("name", "name") };
			if (draft.Kind == CharacterKind.Hero)
			{
				parts.Add(("story", "story"));
				if (draft.Roster.Recruit != null)
				{
					parts.AddRange(RecruitParts.Select(p => (p.part, p.part)));
					languages = languages.Concat(draft.RecruitLines.Values.SelectMany(l => l.Languages));
				}
			}
			return Of(languages, parts, (key, language) => Text(draft, key)[language]);
		}

		/// <summary>A character's text of a part (name, story, or a recruit line's talk, text or join).</summary>
		private static CharacterText Text(CharacterDraft draft, string part)
		{
			switch (part)
			{
				case "name": return draft.Name;
				case "story": return draft.Lore;
				default: return draft.RecruitLines[RecruitParts.First(p => p.part == part).line];
			}
		}
	}
}
