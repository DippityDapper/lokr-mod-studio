using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Abilities;
using KVLib;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What a formula comes to for a caster: its number, or that it depends on the target (it reads a unit or value only a cast has), or nothing when it can't be worked out (it doesn't read, or the game threw on it); random when it picks a number at random each time.</summary>
	public readonly struct FormulaResult
	{
		/// <summary>A result.</summary>
		public FormulaResult(double? value, bool needsTarget, bool random)
		{
			Value = value;
			NeedsTarget = needsTarget;
			Random = random;
		}

		/// <summary>Its number for the caster, or null.</summary>
		public double? Value { get; }

		/// <summary>Whether it reads a target (or another value only a cast has), so it can't be worked out alone.</summary>
		public bool NeedsTarget { get; }

		/// <summary>Whether it picks a number at random each time it is read.</summary>
		public bool Random { get; }

		/// <summary>The result beside the formula: "= 12 for Gerald" (", picked at random" after it), "depends on the target", or null when there is nothing to say.</summary>
		public string Words(string caster)
		{
			if (NeedsTarget)
			{
				return StudioText.Get("formula_result.depends");
			}
			if (!Value.HasValue)
			{
				return null;
			}
			string number = Math.Round(Value.Value, 2).ToString("0.##", CultureInfo.InvariantCulture);
			if (Random)
			{
				return StudioText.Get("formula_result.random", ("value", number), ("caster", caster ?? ""));
			}
			return StudioText.Get("formula_result.value", ("value", number), ("caster", caster ?? ""));
		}
	}

	/// <summary>Works formulas out for the caster on the stage with the game's own expression evaluator (B1): the caster made as the game's Unit (its stats at its level) on a board of its own in an isolated fight (FightGlobals, as RulesCaster casts), the ability's values read by the game's own parser (AbilitySpecial), each formula read as the game reads it (ExpressionCheck.AsTheGameReads) and evaluated with %CASTER and %SOURCE the caster; a formula naming anything else a cast gives (%TARGET, a hit, a loop's unit) depends on the target.</summary>
	public static class FormulaResults
	{
		private static readonly Regex Name = new Regex("%([A-Za-z_][A-Za-z0-9_]*)");

		/// <summary>The names a formula reads that are the caster.</summary>
		public static readonly IReadOnlyCollection<string> CasterNames = new[] { "CASTER", "SOURCE" };

		/// <summary>The values the game puts beside an ability's own (its cooldown, cost, reach, whether it is melee).</summary>
		public static readonly IReadOnlyCollection<string> AbilityNames = new[] { "AbilityCooldown", "AbilityAPCost", "AbilityCastRange", "AbilityCastMinRange", "isMelee" };

		/// <summary>Whether a formula can be worked out without a cast: every %name it reads is the caster, one of the ability's values or one the game puts beside them.</summary>
		public static bool Alone(string formula, IEnumerable<string> values)
		{
			HashSet<string> known = new HashSet<string>(values ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
			known.UnionWith(CasterNames);
			known.UnionWith(AbilityNames);
			return Name.Matches(formula ?? "").Cast<Match>().All(m => known.Contains(m.Groups[1].Value));
		}

		/// <summary>Whether a formula picks a number at random (random, randomI, chance).</summary>
		public static bool PicksAtRandom(string formula)
		{
			return Regex.IsMatch(formula ?? "", "\\b(random[A-Za-z]*|chance)\\s*\\(", RegexOptions.IgnoreCase);
		}

		/// <summary>The results of these formulas for a caster (a unit id of the content) with an ability's values (its JSON: its AbilitySpecial), by formula; a caster the content lacks gives each formula reading it no number.</summary>
		public static Dictionary<string, FormulaResult> Work(ContentSet content, string casterUnit, OrderedJson ability, IEnumerable<string> formulas, int seed = 1)
		{
			Dictionary<string, FormulaResult> results = new Dictionary<string, FormulaResult>(StringComparer.Ordinal);
			List<string> values = AdvancedValues.All(ability).Select(v => v.name).ToList();
			List<string> wanted = new List<string>();
			foreach (string formula in (formulas ?? Enumerable.Empty<string>()).Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.Ordinal))
			{
				if (!Alone(formula, values))
				{
					results[formula] = new FormulaResult(null, true, false);
				}
				else
				{
					wanted.Add(formula);
				}
			}
			if (wanted.Count == 0 || content == null)
			{
				return results;
			}
			RulesMetagame metagame = new RulesMetagame(seed);
			using (ContentSet.Use(content))
			using (metagame.Use())
			using (FightGlobals.Isolate(seed))
			{
				Unit caster = null;
				Stage stage = null;
				CombatSimulation simulation = null;
				try
				{
					if (!string.IsNullOrEmpty(casterUnit) && UnityDefinitionsParser.instance.Definitions.TryGetValue(casterUnit, out UnitDefinition definition))
					{
						stage = new Stage();
						Stage.instance = stage;
						DuelScenario.Seed(stage, seed);
						simulation = new CombatSimulation(stage, seed);
						metagame.Clock = simulation.Clock;
						stage.CreateBoard(RulesBoard.HexSize, RulesBoard.Offset, RulesBoard.Width, RulesBoard.Height);
						var hex = stage.board.GetHexItem(new OffsetCoord(1, 1));
						caster = new Unit(hex.data.position, false, "", UnitClass.Generic, UnitGroup.GoodSide, definition);
						caster.isAI = false;
						caster.HexGridItem = hex;
						simulation.AddUnit(caster);
					}
					AbilityContext special = Special(ability);
					foreach (string formula in wanted)
					{
						results[formula] = One(formula, special, caster);
					}
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_FORMULA the caster " + casterUnit + " couldn't be made to work formulas out: " + exception.Message);
				}
				finally
				{
					simulation?.Dispose();
				}
			}
			return results;
		}

		/// <summary>An ability's values as the game's parser reads them (its AbilitySpecial), or an empty context.</summary>
		private static AbilityContext Special(OrderedJson ability)
		{
			OrderedJson table = ability?[AdvancedFormat.ValuesField];
			if (table == null || !table.IsObject)
			{
				return new AbilityContext();
			}
			try
			{
				KeyValue[] read = KeyValuesJson.Read("{\"" + AdvancedFormat.ValuesField + "\": " + table + "}");
				KeyValue kv = read.FirstOrDefault(r => r.Key == AdvancedFormat.ValuesField) ?? read.FirstOrDefault()?[AdvancedFormat.ValuesField];
				return kv == null ? new AbilityContext() : AdvancedFormat.Current.Parser.ParseAbilitySpecial(kv);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_FORMULA the ability's values couldn't be read: " + exception.Message);
				return new AbilityContext();
			}
		}

		/// <summary>One formula evaluated with the ability's values and the caster as %CASTER and %SOURCE (no number when it names the caster and there is none, doesn't read, or the game threw).</summary>
		private static FormulaResult One(string formula, AbilityContext special, Unit caster)
		{
			bool random = PicksAtRandom(formula);
			if (caster == null && Name.Matches(formula).Cast<Match>().Any(m => CasterNames.Contains(m.Groups[1].Value)))
			{
				return new FormulaResult(null, false, random);
			}
			try
			{
				IExpression expression = ExpressionCheck.AsTheGameReads(formula, out List<string> complaints);
				if (expression == null || complaints.Count > 0)
				{
					return new FormulaResult(null, false, random);
				}
				AbilityContext context = new AbilityContext(special);
				if (caster != null)
				{
					foreach (string name in CasterNames)
					{
						context.SetObject(name, caster);
					}
				}
				float value = expression.GetFloat(context);
				return float.IsNaN(value) || float.IsInfinity(value) ? new FormulaResult(null, false, random) : new FormulaResult(value, false, random);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				return new FormulaResult(null, false, random);
			}
		}
	}
}
