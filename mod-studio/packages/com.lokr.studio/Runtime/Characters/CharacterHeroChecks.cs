using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>The hero section's own checks (joined to CharacterChecks.Of): a hero with no challenge skills (it takes part in no dice challenge), one lacking the tags of its place on the roster (CharacterRoles), a recruit offer met never (weight 0), an offer with no lines of its own in English (the game then shows plain ones with its name). Their fixes are the hero section's (no fix code, so the workbench shows no button for them).</summary>
	public static class CharacterHeroChecks
	{
		/// <summary>A recruit offer whose weight is 0, so it is never drawn.</summary>
		public const string RecruitNever = "recruit_never";

		/// <summary>A recruit offer with none of its three lines in English.</summary>
		public const string RecruitNoLines = "recruit_no_lines";

		/// <summary>A hero with none of the challenge skills (CharacterRoles.ChallengeSkills), so it can't take part in dice challenges.</summary>
		public const string NoChallengeSkills = "no_challenge_skills";

		/// <summary>A hero on the roster lacking tags of its place (Hero, then Legend and ct_legend or Minion and ct_minion, and a legend's LEGEND state; named in its "tags"): the game gives them, but the mod's files then don't say so.</summary>
		public const string PlaceTagsMissing = "place_tags_missing";

		/// <summary>Adds a hero's challenge skill and roster place problems (the game's units read through game), then its recruit problems.</summary>
		public static void Add(CharacterDraft draft, ICharacterSource game, List<CharacterProblem> problems)
		{
			if (CharacterRoles.Skills(draft, game).Count == 0)
			{
				problems.Add(new CharacterProblem { Code = NoChallengeSkills, Severity = ProblemSeverity.Warning, Place = ProblemPlace.Roster });
			}
			List<string> missing = CharacterRoles.Missing(draft, game);
			if (missing.Count > 0)
			{
				CharacterProblem place = new CharacterProblem { Code = PlaceTagsMissing, Severity = ProblemSeverity.Note, Place = ProblemPlace.Roster };
				place.Values["tags"] = string.Join(", ", missing);
				problems.Add(place);
			}
			Add(draft, problems);
		}

		/// <summary>Adds a hero's recruit problems.</summary>
		public static void Add(CharacterDraft draft, List<CharacterProblem> problems)
		{
			CharacterRecruit recruit = draft.Roster.Recruit;
			if (!draft.Roster.OnRoster || recruit == null)
			{
				return;
			}
			if (recruit.Weight <= 0)
			{
				problems.Add(new CharacterProblem { Code = RecruitNever, Severity = ProblemSeverity.Warning, Place = ProblemPlace.Roster });
			}
			if (draft.RecruitLines.Values.All(line => string.IsNullOrWhiteSpace(line.InEnglish)))
			{
				problems.Add(new CharacterProblem { Code = RecruitNoLines, Severity = ProblemSeverity.Note, Place = ProblemPlace.Roster });
			}
		}
	}
}
