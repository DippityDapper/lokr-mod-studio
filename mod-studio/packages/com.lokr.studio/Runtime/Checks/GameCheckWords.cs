using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Checks
{
	/// <summary>The game's own checks' findings in the language in use (StudioText, keys under game_checks.): each code as a sentence piece (lower case, no full stop), the game's own words after it where it gave some, the character problems they are made into (codes game_ and the finding's) and their fixes, and the line saying how the checks stand (checking, passed with how its duels went, how many found).</summary>
	public static class GameCheckWords
	{
		/// <summary>The start of the character problem codes made of the game's findings.</summary>
		public const string Prefix = "game_";

		/// <summary>A finding in words, without the game's own words.</summary>
		public static string Finding(GameFinding finding)
		{
			return Words(finding.Code, finding.Values.ToDictionary(v => v.Key, v => v.Value), finding.Subject);
		}

		/// <summary>A finding in words, then the game's own first line in quotes when it gave some.</summary>
		public static string WithGameWords(GameFinding finding)
		{
			string said = finding.GameWordsTell ? finding.Text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) : null;
			return said == null ? Finding(finding) : StudioText.Get("game_checks.game_said", ("what", Finding(finding)), ("said", said));
		}

		/// <summary>A character problem made of a finding in words (null for another problem).</summary>
		public static string Character(CharacterProblem problem)
		{
			if (problem?.Code == null || !problem.Code.StartsWith(Prefix, System.StringComparison.Ordinal))
			{
				return null;
			}
			string words = Words(problem.Code.Substring(Prefix.Length), problem.Values, problem["subject"] ?? "");
			string said = problem["said"];
			words = string.IsNullOrEmpty(said) ? words : StudioText.Get("game_checks.game_said", ("what", words), ("said", said));
			return problem["of_ability"] == "1" && problem.Code != Prefix + GameFindings.AbilityUnread && problem.Code != Prefix + GameFindings.AbilityMissing ? StudioText.Get("game_checks.of_ability", ("ability", GameNames.Ability(problem["subject"]) ?? problem["subject"]), ("what", words)) : words;
		}

		/// <summary>An Advanced problem made of a finding in words (null for another).</summary>
		public static string Advanced(Abilities.Advanced.AdvancedProblem problem)
		{
			if (problem?.Code == null || !problem.Code.StartsWith(Prefix, System.StringComparison.Ordinal))
			{
				return null;
			}
			Dictionary<string, string> values = new Dictionary<string, string>(System.StringComparer.Ordinal);
			foreach ((string name, string value) in problem.Values)
			{
				values[name] = value;
			}
			string words = Words(problem.Code.Substring(Prefix.Length), values, problem.Value("subject"));
			string said = problem.Value("said");
			return string.IsNullOrEmpty(said) ? words : StudioText.Get("game_checks.game_said", ("what", words), ("said", said));
		}

		/// <summary>A character problem's fix made of a finding in words (null for another).</summary>
		public static string CharacterFix(CharacterProblem problem)
		{
			string Value(string name) => problem.FixValues.TryGetValue(name, out string value) ? value : "";
			switch (problem?.Fix)
			{
				case GameCheckProblems.FixTakeOutTrait: return StudioText.Get("game_checks.fix.take_out_trait", ("ability", Value("ability")));
				default: return null;
			}
		}

		private static string Words(string code, IReadOnlyDictionary<string, string> values, string subject)
		{
			string Get(string name) => values.TryGetValue(name, out string value) ? value ?? "" : "";
			string opponent = GameNames.Unit(Get("opponent"), null) ?? Get("opponent");
			bool ai = Get("ai") == "1";
			switch (code)
			{
				case GameFindings.UnitMissing: return StudioText.Get("game_checks.unit_missing", ("unit", subject));
				case GameFindings.DefaultInSkills: return StudioText.Get("game_checks.default_in_skills", ("ability", Get("skill")));
				case GameFindings.SkillTwice: return StudioText.Get("game_checks.skill_twice", ("ability", Get("skill")));
				case GameFindings.NoModel: return StudioText.Get("game_checks.no_model");
				case GameFindings.NoMoveSpeed: return StudioText.Get("game_checks.no_move_speed");
				case GameFindings.NoRunSpeed: return StudioText.Get("game_checks.no_run_speed");
				case GameFindings.HeroTier: return Get("level").Length == 0 ? StudioText.Get("game_checks.hero_no_picks") : StudioText.Get("game_checks.hero_tier", ("level", Get("level")));
				case GameFindings.NoActiveAtFirst: return StudioText.Get("game_checks.no_active_at_first");
				case GameFindings.UnknownSkill: return Get("pick") == "1" ? StudioText.Get("game_checks.unknown_pick", ("ability", Get("skill"))) : StudioText.Get("game_checks.unknown_skill", ("ability", Get("skill")));
				case GameFindings.Brainless: return StudioText.Get("game_checks.brainless", ("abilities", Get("skills")));
				case GameFindings.NoPrefab: return StudioText.Get("game_checks.no_prefab", ("model", Get("model")));
				case GameFindings.NoTimelines: return StudioText.Get("game_checks.no_timelines", ("model", Get("model")));
				case GameFindings.DuelCrashed: return ai ? StudioText.Get("game_checks.duel_crashed_ai", ("opponent", opponent)) : StudioText.Get("game_checks.duel_crashed", ("opponent", opponent));
				case GameFindings.DuelNeverEnded: return ai ? StudioText.Get("game_checks.duel_never_ended_ai", ("opponent", opponent), ("seconds", Get("seconds"))) : StudioText.Get("game_checks.duel_never_ended", ("opponent", opponent), ("seconds", Get("seconds")));
				case GameFindings.DuelNoAbility: return ai ? StudioText.Get("game_checks.duel_no_ability_ai", ("opponent", opponent)) : StudioText.Get("game_checks.duel_no_ability", ("opponent", opponent));
				case GameFindings.DuelLogged: return ai ? StudioText.Get("game_checks.duel_logged_ai", ("opponent", opponent)) : StudioText.Get("game_checks.duel_logged", ("opponent", opponent));
				case GameFindings.DuelResult: return Duel(Get("won") == "1", ai, opponent, Get("seconds"));
				case GameFindings.AbilityUnread: return Get("where").Length == 0 ? StudioText.Get("game_checks.ability_unread", ("ability", subject)) : StudioText.Get("game_checks.ability_unread_at", ("ability", subject), ("where", Get("where")));
				case GameFindings.AbilityMissing: return StudioText.Get("game_checks.ability_missing", ("ability", subject));
				case GameFindings.UnusedValue: return StudioText.Get("game_checks.unused_value", ("name", Get("name")));
				case GameFindings.IconMissing: return StudioText.Get("game_checks.icon_missing", ("icon", Get("icon")));
				case GameFindings.NoUnitHasIt: return StudioText.Get("game_checks.no_unit_has_it");
				case GameFindings.Logged: return StudioText.Get("game_checks.logged");
				case GameFindings.ReadFailed: return StudioText.Get("game_checks.read_failed");
				default: return code;
			}
		}

		/// <summary>How a duel went, in words.</summary>
		private static string Duel(bool won, bool ai, string opponent, string seconds)
		{
			if (ai)
			{
				return won ? StudioText.Get("game_checks.duel_won_ai", ("opponent", opponent), ("seconds", seconds)) : StudioText.Get("game_checks.duel_lost_ai", ("opponent", opponent), ("seconds", seconds));
			}
			return won ? StudioText.Get("game_checks.duel_won", ("opponent", opponent), ("seconds", seconds)) : StudioText.Get("game_checks.duel_lost", ("opponent", opponent), ("seconds", seconds));
		}

		/// <summary>The line saying how the game's checks of a thing stand: not run yet, checking, else what the last run found (problems, or passed with how its first level's duels went).</summary>
		public static string State(GameChecks checks, IEnumerable<GameFinding> shown)
		{
			if (checks == null || checks.Checked < 0)
			{
				return StudioText.Get("game_checks.state.waiting");
			}
			List<GameFinding> listed = (shown ?? Enumerable.Empty<GameFinding>()).Where(f => f.Severity != ProblemSeverity.Note).ToList();
			string line;
			if (listed.Count > 0)
			{
				line = StudioText.Plural("game_checks.state.found", listed.Count);
			}
			else
			{
				List<string> duels = checks.Findings.Where(f => f.Code == GameFindings.DuelResult).GroupBy(f => f["ai"]).Select(g => Finding(g.First())).ToList();
				line = duels.Count == 0 ? StudioText.Get("game_checks.state.passed") : StudioText.Get("game_checks.state.passed_duels", ("duels", StudioText.List(duels)));
			}
			return checks.Checking ? StudioText.Get("game_checks.state.checking_again", ("last", line)) : line;
		}
	}
}
