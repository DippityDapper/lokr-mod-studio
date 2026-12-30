using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>The steps "Guide me" walks a character through, one section of the workbench at a time.</summary>
	public enum GuideStep
	{
		Body,
		Animations,
		Portraits,
		Stats,
		Abilities,
		Story,
		TryIt
	}

	/// <summary>How a step of the guide looks: good, good but with something to look at, a problem to fix, not done yet (or waiting for another step), or not needed for this character (an enemy's portraits).</summary>
	public enum GuideMark
	{
		Good,
		Warning,
		Problem,
		Waiting,
		NotNeeded
	}

	/// <summary>One step's check: the step, its mark, the problem it shows first (null when none) and, for the animations, how many of the main ones the body lacks.</summary>
	public sealed class GuideCheck
	{
		public GuideStep Step;

		public GuideMark Mark;

		public CharacterProblem Problem;

		public int Missing;
	}

	/// <summary>The guide's steps and their checks ("Guide me", design A, a mode of the workbench): each step's mark from the character's problems (CharacterChecks, by the part each is about), the animations its body lacks (as the stage saw them) and whether it was tried; how many look good; the next and the one before.</summary>
	public static class CharacterGuide
	{
		/// <summary>The animations every body needs for a fight: standing, walking, attacking, being hit and dying (the fight's names).</summary>
		public static readonly IReadOnlyList<string> Needed = new[] { "Idle", "Walk", "Attack", "TakeDamage", "Death" };

		/// <summary>The steps in order.</summary>
		public static readonly IReadOnlyList<GuideStep> Steps = (GuideStep[])Enum.GetValues(typeof(GuideStep));

		/// <summary>A step's check: Body (a body, its art made), Animations (a Stand, none of the needed ones missing; waiting until the stage has shown the body), Portraits (a hero's pictures or its pose; not needed for an enemy), Stats, Abilities (errors and warnings; notes such as free pick slots don't count), Story (its name and ids, a hero's roster; waiting while a hero has no lore), Try it (tried at least once).</summary>
		public static GuideCheck Check(GuideStep step, CharacterDraft draft, IReadOnlyList<CharacterProblem> problems, int? missingAnimations, int tries)
		{
			problems = problems ?? new List<CharacterProblem>();
			bool hero = draft.Kind == CharacterKind.Hero;
			GuideCheck check = new GuideCheck { Step = step, Mark = GuideMark.Good };
			switch (step)
			{
				case GuideStep.Body:
					return Marked(check, problems.Where(p => p.Code == CharacterProblems.NoBody || p.Code == CharacterProblems.ArtNotMade));
				case GuideStep.Animations:
					if (problems.Any(p => p.Code == CharacterProblems.NoBody))
					{
						check.Mark = GuideMark.Waiting;
						return check;
					}
					Marked(check, problems.Where(p => p.Code == CharacterProblems.NoStand));
					if (check.Mark != GuideMark.Good)
					{
						return check;
					}
					if (!missingAnimations.HasValue)
					{
						check.Mark = GuideMark.Waiting;
					}
					else if (missingAnimations.Value > 0)
					{
						check.Mark = GuideMark.Warning;
						check.Missing = missingAnimations.Value;
					}
					return check;
				case GuideStep.Portraits:
					if (!hero)
					{
						check.Mark = GuideMark.NotNeeded;
						return check;
					}
					return Marked(check, problems.Where(p => p.Place == ProblemPlace.Portraits));
				case GuideStep.Stats:
					return Marked(check, problems.Where(p => p.Place == ProblemPlace.Stats));
				case GuideStep.Abilities:
					return Marked(check, problems.Where(p => p.Place == ProblemPlace.Abilities));
				case GuideStep.Story:
					Marked(check, problems.Where(p => p.Place == ProblemPlace.Name || (hero && (p.Place == ProblemPlace.Roster || p.Place == ProblemPlace.Lore))));
					if (check.Mark == GuideMark.Good && hero && string.IsNullOrWhiteSpace(draft.Lore.InEnglish))
					{
						check.Mark = GuideMark.Waiting;
					}
					return check;
				default:
					check.Mark = tries > 0 ? GuideMark.Good : GuideMark.Waiting;
					return check;
			}
		}

		/// <summary>Every step's check, in order.</summary>
		public static List<GuideCheck> All(CharacterDraft draft, IReadOnlyList<CharacterProblem> problems, int? missingAnimations, int tries)
		{
			return Steps.Select(s => Check(s, draft, problems, missingAnimations, tries)).ToList();
		}

		/// <summary>How many checks look good (good, or not needed).</summary>
		public static int Good(IEnumerable<GuideCheck> checks)
		{
			return checks.Count(c => c.Mark == GuideMark.Good || c.Mark == GuideMark.NotNeeded);
		}

		/// <summary>The step after one, or null after the last.</summary>
		public static GuideStep? Next(GuideStep step)
		{
			int at = Steps.ToList().IndexOf(step);
			return at + 1 < Steps.Count ? Steps[at + 1] : (GuideStep?)null;
		}

		/// <summary>The step before one, or null before the first.</summary>
		public static GuideStep? Previous(GuideStep step)
		{
			int at = Steps.ToList().IndexOf(step);
			return at > 0 ? Steps[at - 1] : (GuideStep?)null;
		}

		/// <summary>How many of the needed animations an actor's list lacks: those it doesn't name, or names as missing.</summary>
		public static int MissingOf(IEnumerable<(string name, bool missing)> animations)
		{
			List<(string name, bool missing)> listed = animations.ToList();
			return Needed.Count(n => !listed.Any(a => a.name == n && !a.missing));
		}

		/// <summary>Marks a check by the worst of some problems (an error a problem, a warning a warning; notes don't count), the worst one kept to show.</summary>
		private static GuideCheck Marked(GuideCheck check, IEnumerable<CharacterProblem> problems)
		{
			CharacterProblem worst = problems.Where(p => p.Severity != ProblemSeverity.Note).OrderBy(p => p.Severity).FirstOrDefault();
			if (worst != null)
			{
				check.Problem = worst;
				check.Mark = worst.Severity == ProblemSeverity.Error ? GuideMark.Problem : GuideMark.Warning;
			}
			return check;
		}
	}
}
