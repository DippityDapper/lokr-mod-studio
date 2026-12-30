using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Sounds;
using Lokr.Studio.Texts;

namespace Lokr.Studio.Characters
{
	/// <summary>A character's sounds and words checks (SoundChecks, TextChecks) among its own problems (CharacterChecks.Of joins them): each a CharacterProblem of the same code, values and fix, worded and fixed by the sounds and words panels (SoundWordsText; the workbench opens the panel for its fix).</summary>
	public static class CharacterPanelChecks
	{
		/// <summary>The codes these checks give.</summary>
		public static readonly IReadOnlyList<string> Codes = new[] { PanelProblems.SoundPlaysNothing, PanelProblems.SoundFile, PanelProblems.SoundSettings, PanelProblems.SoundMissing, PanelProblems.TextMissing, PanelProblems.PlaceholderLost, PanelProblems.PlaceholderUnknown };

		/// <summary>The character's sounds and words problems.</summary>
		public static IEnumerable<CharacterProblem> Of(CharacterDraft draft, ICharacterSource game = null)
		{
			foreach (PanelProblem problem in SoundChecks.Of(draft, game))
			{
				yield return Converted(problem, ProblemPlace.Body);
			}
			foreach (PanelProblem problem in TextChecks.Of(draft))
			{
				yield return Converted(problem, ProblemPlace.Lore);
			}
		}

		/// <summary>Whether a problem is one of these checks'.</summary>
		public static bool Owns(CharacterProblem problem)
		{
			return problem != null && Codes.Contains(problem.Code);
		}

		/// <summary>A character problem of these checks as the panels' problem, or null for another.</summary>
		public static PanelProblem Back(CharacterProblem problem)
		{
			if (!Owns(problem))
			{
				return null;
			}
			PanelProblem back = new PanelProblem { Code = problem.Code, Error = problem.Severity == ProblemSeverity.Error, Note = problem.Severity == ProblemSeverity.Note, Fix = problem.Fix };
			foreach (KeyValuePair<string, string> value in problem.Values)
			{
				back.Values[value.Key] = value.Value;
			}
			foreach (KeyValuePair<string, string> value in problem.FixValues)
			{
				back.FixValues[value.Key] = value.Value;
			}
			return back;
		}

		/// <summary>A problem of these checks in words, or null for another.</summary>
		public static string Words(CharacterProblem problem)
		{
			PanelProblem back = Back(problem);
			return back == null ? null : SoundWordsText.Problem(back);
		}

		/// <summary>A problem's fix in words, or null for another.</summary>
		public static string FixWords(CharacterProblem problem)
		{
			PanelProblem back = Back(problem);
			return back == null ? null : SoundWordsText.Fix(back);
		}

		private static CharacterProblem Converted(PanelProblem problem, ProblemPlace place)
		{
			CharacterProblem converted = new CharacterProblem { Code = problem.Code, Severity = problem.Error ? ProblemSeverity.Error : problem.Note ? ProblemSeverity.Note : ProblemSeverity.Warning, Place = place, Fix = problem.Fix };
			foreach (KeyValuePair<string, string> value in problem.Values)
			{
				converted.Values[value.Key] = value.Value;
			}
			foreach (KeyValuePair<string, string> value in problem.FixValues)
			{
				converted.FixValues[value.Key] = value.Value;
			}
			return converted;
		}
	}
}
