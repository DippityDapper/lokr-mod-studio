using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Checks
{
	/// <summary>The game's own checks' findings about a character made into the workbench's problems (CharacterProblem, codes GameCheckWords.Prefix and the finding's), each beside the part it is about (its body, stats or abilities, the whole of it for what the game logged): its levels' findings said once (the first level's), what the program's own checks say already left out (no body, an ability neither the game nor the mod has, and what the game logged about one, no picks at a level, an enemy's abilities its AI never uses), how its duels went kept for the state line rather than listed; with a fix where one is obvious (a walking or running speed of 0 set to the game hero's, a basic attack also among what it always has taken out of them).</summary>
	public static class GameCheckProblems
	{
		/// <summary>The fix taking an ability out of what a character always has once.</summary>
		public const string FixTakeOutTrait = "take_out_trait";

		/// <summary>The game hero whose speeds a speed's fix gives.</summary>
		public const string SpeedsLike = "RLHumanGeraldLightSeekerLvl1";

		/// <summary>The character's problems the findings make, beside its own problems (own: to leave out what they say already); speedOf gives the game hero's speed of a stat at a level (null: no fix).</summary>
		public static List<CharacterProblem> Of(CharacterDraft draft, IEnumerable<GameFinding> findings, IReadOnlyCollection<CharacterProblem> own, Func<string, int, double?> speedOf = null)
		{
			List<CharacterProblem> made = new List<CharacterProblem>();
			List<string> levels = draft.LevelIds.ToList();
			HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);
			foreach (GameFinding finding in findings ?? Enumerable.Empty<GameFinding>())
			{
				if (finding.Severity == ProblemSeverity.Note || Covered(finding, own ?? new CharacterProblem[0]))
				{
					continue;
				}
				string key = finding.Code + "|" + (finding.Unit ? "" : finding.Subject) + "|" + string.Join(";", finding.Values.OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => v.Key + "=" + v.Value)) + "|" + (finding.Text ?? "");
				if (!said.Add(key))
				{
					continue;
				}
				int level = finding.Unit ? Math.Max(0, levels.IndexOf(finding.Subject)) : 0;
				CharacterProblem problem = new CharacterProblem { Code = GameCheckWords.Prefix + finding.Code, Severity = finding.Severity, Place = PlaceOf(finding) };
				foreach (KeyValuePair<string, string> value in finding.Values)
				{
					problem.Values[value.Key] = value.Value;
				}
				problem.Values["subject"] = finding.Subject;
				if (!finding.Unit)
				{
					problem.Values["of_ability"] = "1";
				}
				problem.Values["unit_level"] = (level + 1).ToString(CultureInfo.InvariantCulture);
				string first = finding.GameWordsTell ? finding.Text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) : null;
				if (first != null)
				{
					problem.Values["said"] = first;
				}
				Fix(problem, finding, draft, level, speedOf);
				made.Add(problem);
			}
			return made;
		}

		/// <summary>The part of a character a finding is about.</summary>
		public static ProblemPlace PlaceOf(GameFinding finding)
		{
			switch (finding.Code)
			{
				case GameFindings.NoModel:
				case GameFindings.NoPrefab:
				case GameFindings.NoTimelines:
					return ProblemPlace.Body;
				case GameFindings.NoMoveSpeed:
				case GameFindings.NoRunSpeed:
					return ProblemPlace.Stats;
				case GameFindings.UnitMissing:
				case GameFindings.ReadFailed:
				case GameFindings.Logged:
					return finding.Unit ? ProblemPlace.Name : ProblemPlace.Abilities;
				default:
					return ProblemPlace.Abilities;
			}
		}

		/// <summary>Whether the program's own problems say a finding already.</summary>
		public static bool Covered(GameFinding finding, IReadOnlyCollection<CharacterProblem> own)
		{
			switch (finding.Code)
			{
				case GameFindings.NoModel:
					return own.Any(p => p.Code == CharacterProblems.NoBody);
				case GameFindings.UnknownSkill:
					return own.Any(p => (p.Code == CharacterProblems.UnknownBasicAttack || p.Code == CharacterProblems.UnknownTrait || p.Code == CharacterProblems.UnknownPick) && p["ability"] == finding["skill"]);
				case GameFindings.HeroTier:
					return own.Any(p => p.Code == CharacterProblems.NoPicks && (finding["level"].Length == 0 || p["level"] == finding["level"]));
				case GameFindings.Brainless:
					return own.Any(p => p.Code == CharacterProblems.NeverUsedByEnemies);
				case GameFindings.AbilityMissing:
					return own.Any(p => (p.Code == CharacterProblems.UnknownBasicAttack || p.Code == CharacterProblems.UnknownTrait || p.Code == CharacterProblems.UnknownPick) && p["ability"] == finding.Subject);
				case GameFindings.NoUnitHasIt:
					return true;
				case GameFindings.DuelLogged:
				case GameFindings.Logged:
					return finding.Text != null && own.Any(p => (p.Code == CharacterProblems.UnknownBasicAttack || p.Code == CharacterProblems.UnknownTrait || p.Code == CharacterProblems.UnknownPick) && !string.IsNullOrEmpty(p["ability"]) && GameCheckRun.Names(finding.Text, p["ability"]));
				default:
					return false;
			}
		}

		private static void Fix(CharacterProblem problem, GameFinding finding, CharacterDraft draft, int level, Func<string, int, double?> speedOf)
		{
			switch (finding.Code)
			{
				case GameFindings.NoMoveSpeed:
				case GameFindings.NoRunSpeed:
					string stat = finding.Code == GameFindings.NoMoveSpeed ? "visualMoveSpeed" : "visualRunSpeed";
					double? speed = speedOf?.Invoke(stat, level);
					if (speed.HasValue && speed.Value > 0)
					{
						problem.Fix = CharacterProblems.FixStat;
						problem.FixValues["stat"] = stat;
						problem.FixValues["level"] = (level + 1).ToString(CultureInfo.InvariantCulture);
						problem.FixValues["value"] = CharacterJson.Number(speed.Value);
					}
					break;
				case GameFindings.DefaultInSkills:
				case GameFindings.SkillTwice:
					if (draft.Traits.Contains(finding["skill"]))
					{
						problem.Fix = FixTakeOutTrait;
						problem.FixValues["ability"] = finding["skill"];
					}
					break;
			}
		}
	}
}
