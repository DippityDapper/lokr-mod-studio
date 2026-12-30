using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.Checks
{
	/// <summary>The game's unit check (FightContentCheck.CheckUnit) on a unit of a content set, as codes: the unit validator's issues and warnings (UnitDefinitionValidator, each worded by what it says, else in the game's words), its body (a unit view the game or a mod has, animation timelines for headless fights), its skills (one no ability is, an enemy's with no AI brain) and whether the game's AI can play it; then its two duels, scripted and under the AI (the latter only when the AI can play it), against the game's reference opponent (FightContentCheck.ReferenceHero or ReferenceEnemy) with the check's seed, played in slices (SlicedDuel), each read as the game's check reads it (crashed, never ended, ended without the unit using an ability, errors it logged, how it went).</summary>
	public static class GameUnitCheck
	{
		/// <summary>The findings of the unit's definition, body and skills (with the content in use); hero says whether the game plays it as a hero, aiCanPlay whether its AI duel is played.</summary>
		public static List<GameFinding> Definition(string unitId, out bool hero, out bool aiCanPlay)
		{
			List<GameFinding> found = new List<GameFinding>();
			hero = false;
			aiCanPlay = false;
			if (!UnityDefinitionsParser.instance.Definitions.TryGetValue(unitId, out UnitDefinition definition))
			{
				found.Add(GameFinding.Of(GameFindings.UnitMissing, ProblemSeverity.Error, true, unitId));
				return found;
			}
			hero = definition.IsPlayableHero;
			foreach (string issue in UnitDefinitionValidator.Validate(definition))
			{
				found.Add(Issue(unitId, issue, ProblemSeverity.Error));
			}
			foreach (string warning in UnitDefinitionValidator.Warnings(definition))
			{
				found.Add(Issue(unitId, warning, ProblemSeverity.Warning));
			}
			Visuals(unitId, definition, found);
			aiCanPlay = Skills(unitId, definition, hero, found);
			return found;
		}

		/// <summary>A validator's issue as a code with its values (by what it says: the game's wording names each), else as the game's own words.</summary>
		public static GameFinding Issue(string unitId, string text, ProblemSeverity severity)
		{
			GameFinding Made(string code, params (string, string)[] values) => GameFinding.Of(code, severity, true, unitId, values).Said(text);
			if (text.StartsWith("defaultSkill '", StringComparison.Ordinal))
			{
				return Made(GameFindings.DefaultInSkills, ("skill", Quoted(text)));
			}
			if (text.StartsWith("skills contains '", StringComparison.Ordinal))
			{
				return Made(GameFindings.SkillTwice, ("skill", Quoted(text)));
			}
			if (text.StartsWith("kind (Model) is not set", StringComparison.Ordinal))
			{
				return Made(GameFindings.NoModel);
			}
			if (text.StartsWith("visualMoveSpeed ", StringComparison.Ordinal))
			{
				return Made(GameFindings.NoMoveSpeed);
			}
			if (text.StartsWith("visualRunSpeed ", StringComparison.Ordinal))
			{
				return Made(GameFindings.NoRunSpeed);
			}
			if (text.StartsWith("a playable hero (inherits Hero) but skillProgression tier ", StringComparison.Ordinal))
			{
				string tier = new string(text.Substring("a playable hero (inherits Hero) but skillProgression tier ".Length).TakeWhile(char.IsDigit).ToArray());
				return Made(GameFindings.HeroTier, ("level", tier));
			}
			if (text.StartsWith("a playable hero (inherits Hero) but skillProgression is null", StringComparison.Ordinal))
			{
				return Made(GameFindings.HeroTier, ("level", ""));
			}
			if (text.StartsWith("a playable hero with no active skill at level 1", StringComparison.Ordinal))
			{
				return Made(GameFindings.NoActiveAtFirst);
			}
			return Made(GameFindings.Logged);
		}

		/// <summary>The text between a game message's first pair of quotes ('...'), or "".</summary>
		private static string Quoted(string text)
		{
			int start = text.IndexOf('\'');
			int end = start < 0 ? -1 : text.IndexOf('\'', start + 1);
			return end < 0 ? "" : text.Substring(start + 1, end - start - 1);
		}

		/// <summary>The body's checks as the game's (CheckVisuals): a unit view of its Model in the game's units bundle or a mod's, and animation timelines for headless fights.</summary>
		private static void Visuals(string unitId, UnitDefinition definition, List<GameFinding> found)
		{
			if (string.IsNullOrEmpty(definition.kind))
			{
				return;
			}
			bool view = Ironhide.Legends.Model.Content.ModBundles.Load<GameObject>("units", definition.kind) != null || (GameBundles.Loaded && Ironhide.AssetBundles.AssetBundleManager.FindAsset<GameObject>("units", definition.kind, out string _) != null) || !GameBundles.Loaded;
			if (!view)
			{
				found.Add(GameFinding.Of(GameFindings.NoPrefab, ProblemSeverity.Error, true, unitId, ("model", definition.kind)));
			}
			if (UnitAnimationTimelines.For(definition.kind, definition.metaExo) == null)
			{
				found.Add(GameFinding.Of(GameFindings.NoTimelines, ProblemSeverity.Error, true, unitId, ("model", definition.kind)));
			}
		}

		/// <summary>The skills' checks as the game's (CheckSkills): each skill, basic attack or level pick no ability is; an enemy's active skills with no AI brain (FightContentCheck.AISkills), when no skill of its own decides for it; returns whether the game's AI has a skill it can pick for it.</summary>
		private static bool Skills(string unitId, UnitDefinition definition, bool hero, List<GameFinding> found)
		{
			Dictionary<string, Ability> abilities = AbilitiesDefinitions.instance.abilities;
			List<string> skills = new[] { definition.defaultSkill }.Concat(definition.skills ?? new List<string>()).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
			List<string> picks = (definition.skillProgression ?? new Dictionary<int, List<string>>()).SelectMany(tier => tier.Value ?? new List<string>()).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
			foreach (string id in skills.Concat(picks).Distinct().Where(id => !abilities.ContainsKey(id)))
			{
				found.Add(GameFinding.Of(GameFindings.UnknownSkill, ProblemSeverity.Error, true, unitId, ("skill", id), ("pick", picks.Contains(id) && !skills.Contains(id) ? "1" : "0")));
			}
			bool aiCanPlay = FightContentCheck.AISkills(definition, out List<string> thinkers, out List<string> brainless);
			if (!hero && thinkers.Count == 0 && brainless.Count > 0)
			{
				found.Add(GameFinding.Of(GameFindings.Brainless, ProblemSeverity.Warning, true, unitId, ("skills", string.Join(", ", brainless))));
			}
			return aiCanPlay;
		}

		/// <summary>A duel of the unit as the game's unit check plays it (it the hero or the enemy as it is one, against the reference opponent, the check's seed), not started yet.</summary>
		public static SlicedDuel Duel(Ironhide.Legends.Model.Content.ContentSet content, string unitId, bool hero, bool useAI)
		{
			return new SlicedDuel(content, FightContentCheck.Seed, hero ? unitId : FightContentCheck.ReferenceHero, hero ? FightContentCheck.ReferenceEnemy : unitId, useAI);
		}

		/// <summary>The most errors one duel's findings name (the rest are alike, as a rule).</summary>
		public const int MostLogged = 3;

		/// <summary>What a duel over says, as the game's check reads it (CheckDuel): a crash; the errors it logged (the shipped game's own left out); never ending; ending without the unit using an ability; else how it went.</summary>
		public static List<GameFinding> Read(SlicedDuel duel, string unitId, bool hero, bool useAI)
		{
			List<GameFinding> found = new List<GameFinding>();
			string opponent = hero ? FightContentCheck.ReferenceEnemy : FightContentCheck.ReferenceHero;
			string ai = useAI ? "1" : "0";
			if (duel.Crash != null)
			{
				found.Add(GameFinding.Of(GameFindings.DuelCrashed, ProblemSeverity.Error, true, unitId, ("opponent", opponent), ("ai", ai)).Said(FightContentCheck.CrashText(duel.Crash)));
				return found;
			}
			foreach (string error in duel.Errors.Select(e => e.Split('\n')[0]).Distinct().Where(e => !ShippedErrors.IsKnown(e)).Take(MostLogged))
			{
				found.Add(GameFinding.Of(GameFindings.DuelLogged, ProblemSeverity.Warning, true, unitId, ("opponent", opponent), ("ai", ai)).Said(error));
			}
			DuelScenario.Result result = duel.Result;
			string seconds = result.simulatedSeconds.ToString("F0", CultureInfo.InvariantCulture);
			if (!result.finished)
			{
				found.Add(GameFinding.Of(GameFindings.DuelNeverEnded, ProblemSeverity.Error, true, unitId, ("opponent", opponent), ("ai", ai), ("seconds", seconds)).Said(Tail(result.combatLog, 8)));
				return found;
			}
			string side = hero ? "[1]" : "[2]";
			if (result.combatLog == null || !result.combatLog.Contains(unitId + side + " used ability"))
			{
				found.Add(GameFinding.Of(GameFindings.DuelNoAbility, ProblemSeverity.Error, true, unitId, ("opponent", opponent), ("ai", ai)));
				return found;
			}
			bool won = result.winner == (hero ? UnitGroup.GoodSide : UnitGroup.BadSide);
			found.Add(GameFinding.Of(GameFindings.DuelResult, ProblemSeverity.Note, true, unitId, ("opponent", opponent), ("ai", ai), ("won", won ? "1" : "0"), ("seconds", result.simulatedSeconds.ToString("F1", CultureInfo.InvariantCulture))));
			return found;
		}

		private static string Tail(string text, int lines)
		{
			string[] all = (text ?? "").Split('\n').Where(l => l.Trim().Length > 0).ToArray();
			return string.Join("\n", all.Skip(Math.Max(0, all.Length - lines)));
		}
	}
}
