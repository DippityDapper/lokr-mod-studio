using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Checks
{
	/// <summary>One thing the game's own checks found about a unit or an ability of the mod, as a code with values (GameCheckWords words it), how much it matters, what it is about (a unit's id or an ability's), the game's own words when the game said it (a validator's issue, a logged error, a crash), and for an ability where in its JSON (an event, an action and a parameter, or a value's name).</summary>
	public sealed class GameFinding
	{
		/// <summary>What it is (GameFindings' codes).</summary>
		public string Code;

		/// <summary>How much it matters.</summary>
		public ProblemSeverity Severity;

		/// <summary>Whether it is about a unit (else an ability).</summary>
		public bool Unit;

		/// <summary>The unit's or the ability's id.</summary>
		public string Subject;

		/// <summary>Its values by name.</summary>
		public Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The game's own words, or null.</summary>
		public string Text;

		/// <summary>For an ability: the steps to the part of its JSON it is about (keys and list places), or null for the whole ability.</summary>
		public List<object> Path;

		/// <summary>A value by name, or null.</summary>
		public string this[string name] => Values.TryGetValue(name, out string value) ? value : null;

		/// <summary>Whether its game words say more than the program's own words of it (an error the game logged, a crash, why its parser stopped), so they are shown after them.</summary>
		public bool GameWordsTell => Text != null && (Code == GameFindings.Logged || Code == GameFindings.ReadFailed || Code == GameFindings.DuelCrashed || Code == GameFindings.DuelLogged || Code == GameFindings.AbilityUnread);

		/// <summary>A finding.</summary>
		public static GameFinding Of(string code, ProblemSeverity severity, bool unit, string subject, params (string name, string value)[] values)
		{
			GameFinding finding = new GameFinding { Code = code, Severity = severity, Unit = unit, Subject = subject };
			foreach ((string name, string value) in values ?? new (string, string)[0])
			{
				finding.Values[name] = value ?? "";
			}
			return finding;
		}

		/// <summary>It with the game's own words.</summary>
		public GameFinding Said(string text)
		{
			Text = text;
			return this;
		}

		/// <summary>The finding in the log's words, for developers.</summary>
		public override string ToString()
		{
			return Severity.ToString().ToLowerInvariant() + " " + Code + " " + (Unit ? "unit " : "ability ") + Subject + (Values.Count == 0 ? "" : " {" + string.Join(", ", Values.Select(v => v.Key + "=" + v.Value)) + "}") + (Path == null ? "" : " at " + string.Join("/", Path)) + (Text == null ? "" : ": " + Text.Split('\n')[0]);
		}
	}

	/// <summary>The codes of the game's own checks (its unit check: the unit validator, its body, its skills and two duels, one scripted and one under the AI; its ability check: it loads, its values are used, its icon is there, a unit has it), and what the game logged reading the mod.</summary>
	public static class GameFindings
	{
		/// <summary>The game reads no unit of this id from the mod as it is (its file doesn't load).</summary>
		public const string UnitMissing = "unit_missing";

		/// <summary>Its basic attack is also among its skills, so the game leaves the second out.</summary>
		public const string DefaultInSkills = "default_in_skills";

		/// <summary>A skill is in its skills more than once (Values: skill).</summary>
		public const string SkillTwice = "skill_twice";

		/// <summary>It names no body (Model).</summary>
		public const string NoModel = "no_model";

		/// <summary>Its walking speed (visualMoveSpeed) is 0, so it hangs the fight when it walks.</summary>
		public const string NoMoveSpeed = "no_move_speed";

		/// <summary>Its running speed (visualRunSpeed) is 0, so it hangs the fight when it runs.</summary>
		public const string NoRunSpeed = "no_run_speed";

		/// <summary>A hero without picks at a level the hero room needs (Values: level; "" when none at all).</summary>
		public const string HeroTier = "hero_tier";

		/// <summary>A hero with nothing to use at level 1 but its basic attack.</summary>
		public const string NoActiveAtFirst = "no_active_at_first";

		/// <summary>A skill no ability is (Values: skill, pick: 1 when only a level's pick).</summary>
		public const string UnknownSkill = "unknown_skill";

		/// <summary>An enemy's skills with no AI brain, so it only walks or passes (Values: skills, comma separated).</summary>
		public const string Brainless = "brainless";

		/// <summary>No unit view of its body (Values: model).</summary>
		public const string NoPrefab = "no_prefab";

		/// <summary>No animation timelines for its body, so headless fights can't play it (Values: model).</summary>
		public const string NoTimelines = "no_timelines";

		/// <summary>A duel crashed (Values: opponent, ai: 1 under the AI; Text: the crash).</summary>
		public const string DuelCrashed = "duel_crashed";

		/// <summary>A duel never ended (Values: opponent, ai, seconds; Text: its last log lines).</summary>
		public const string DuelNeverEnded = "duel_never_ended";

		/// <summary>A duel ended without the unit using an ability (Values: opponent, ai).</summary>
		public const string DuelNoAbility = "duel_no_ability";

		/// <summary>An error a duel logged (Values: opponent, ai; Text: the error).</summary>
		public const string DuelLogged = "duel_logged";

		/// <summary>How a duel went (a note: Values: opponent, ai, won: 1 or 0, seconds).</summary>
		public const string DuelResult = "duel_result";

		/// <summary>An ability the game can't read, so it doesn't load (Values: event, action, param: where the parser stopped, "" when it didn't say; where: the parts it was in, joined; Text: what it said).</summary>
		public const string AbilityUnread = "ability_unread";

		/// <summary>An ability the game doesn't have once the mod is read (nothing said why).</summary>
		public const string AbilityMissing = "ability_missing";

		/// <summary>A value of the ability (AbilitySpecial) nothing in it uses (Values: name).</summary>
		public const string UnusedValue = "unused_value";

		/// <summary>Its icon is in neither the game's pictures nor the mod's (Values: icon).</summary>
		public const string IconMissing = "icon_missing";

		/// <summary>No unit of the game or the mods has the ability (in its skills, level picks or skill pool).</summary>
		public const string NoUnitHasIt = "no_unit_has_it";

		/// <summary>The game couldn't read the mod's content as it is at all (Text: why, in its words).</summary>
		public const string ReadFailed = "read_failed";

		/// <summary>An error the game logged reading the mod that names the unit or ability (Text: the error).</summary>
		public const string Logged = "logged";

		/// <summary>Every code.</summary>
		public static readonly IReadOnlyList<string> All = new[] { UnitMissing, DefaultInSkills, SkillTwice, NoModel, NoMoveSpeed, NoRunSpeed, HeroTier, NoActiveAtFirst, UnknownSkill, Brainless, NoPrefab, NoTimelines, DuelCrashed, DuelNeverEnded, DuelNoAbility, DuelLogged, DuelResult, AbilityUnread, AbilityMissing, UnusedValue, IconMissing, NoUnitHasIt, ReadFailed, Logged };
	}
}
