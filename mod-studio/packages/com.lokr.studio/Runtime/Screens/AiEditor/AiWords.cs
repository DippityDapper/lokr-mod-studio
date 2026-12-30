using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.Legends.Controller.Game.AI;
using Lokr.Studio.Ai;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The AI editor's words, every one from the language files (ai.* keys): the presets and what each does, what a consideration looks at and how it measures it, its parameters, the curves' shapes and types, a brain's problems, what an AI goes for as a sentence, the ways an enemy moves, and the reasoning's options, parts, reasons and whys; numbers as the reasoning shows them.</summary>
	public static class AiWords
	{
		/// <summary>A number as the AI's screens show it: invariant, at most two decimals (four for a tiny one).</summary>
		public static string Number(double value)
		{
			if (double.IsNaN(value))
			{
				return "–";
			}
			return value.ToString(value != 0 && System.Math.Abs(value) < 0.01 ? "0.####" : "0.##", CultureInfo.InvariantCulture);
		}

		/// <summary>A preset's name.</summary>
		public static string Preset(AiPreset preset)
		{
			switch (preset)
			{
				case AiPreset.Finisher: return StudioText.Get("ai.preset.finisher");
				case AiPreset.Healer: return StudioText.Get("ai.preset.healer");
				case AiPreset.Distance: return StudioText.Get("ai.preset.distance");
				case AiPreset.Buff: return StudioText.Get("ai.preset.buff");
				case AiPreset.Area: return StudioText.Get("ai.preset.area");
				case AiPreset.Never: return StudioText.Get("ai.preset.never");
				default: return StudioText.Get("ai.preset.closest");
			}
		}

		/// <summary>What a preset does, in a short sentence.</summary>
		public static string PresetText(AiPreset preset)
		{
			switch (preset)
			{
				case AiPreset.Finisher: return StudioText.Get("ai.preset.finisher_text");
				case AiPreset.Healer: return StudioText.Get("ai.preset.healer_text");
				case AiPreset.Distance: return StudioText.Get("ai.preset.distance_text");
				case AiPreset.Buff: return StudioText.Get("ai.preset.buff_text");
				case AiPreset.Area: return StudioText.Get("ai.preset.area_text");
				case AiPreset.Never: return StudioText.Get("ai.preset.never_text");
				default: return StudioText.Get("ai.preset.closest_text");
			}
		}

		/// <summary>What a consideration type looks at, as a short label (a mod's own type named as it is).</summary>
		public static string Type(string type)
		{
			switch (type)
			{
				case "DistanceToTarget": return StudioText.Get("ai.type.distance");
				case "HealthMissingRelativeToValue": return StudioText.Get("ai.type.health_missing");
				case "UnitsAffected": return StudioText.Get("ai.type.units_affected");
				case "TargetHasModifier": return StudioText.Get("ai.type.has_status");
				case "UnitStat": return StudioText.Get("ai.type.stat");
				case "UnitStateOn": return StudioText.Get("ai.type.state");
				case "UnitsSurrounding": return StudioText.Get("ai.type.surrounding");
				case "PathDistance": return StudioText.Get("ai.type.path");
				case "NumberOfFreeHexesAroundHex": return StudioText.Get("ai.type.free_hexes");
				case "InfluenceMap": return StudioText.Get("ai.type.influence");
				case "CurrentHealth": return StudioText.Get("ai.type.exact_health");
				case "UnitID": return StudioText.Get("ai.type.unit_id");
				case "Random": return StudioText.Get("ai.type.random");
				case "DistanceToCamera": return StudioText.Get("ai.type.camera");
				default: return AiTypes.Known(type) ? StudioText.Get("ai.type.mod", ("type", type)) : StudioText.Get("ai.type.unknown", ("type", type ?? ""));
			}
		}

		/// <summary>How a consideration type measures what it looks at, 0 to 1 before its curve.</summary>
		public static string Measures(string type)
		{
			switch (type)
			{
				case "DistanceToTarget": return StudioText.Get("ai.measures.distance");
				case "HealthMissingRelativeToValue": return StudioText.Get("ai.measures.health_missing");
				case "UnitsAffected": return StudioText.Get("ai.measures.units_affected");
				case "TargetHasModifier": return StudioText.Get("ai.measures.has_status");
				case "UnitStat": return StudioText.Get("ai.measures.stat");
				case "UnitStateOn": return StudioText.Get("ai.measures.state");
				case "UnitsSurrounding": return StudioText.Get("ai.measures.surrounding");
				case "PathDistance": return StudioText.Get("ai.measures.path");
				case "NumberOfFreeHexesAroundHex": return StudioText.Get("ai.measures.free_hexes");
				case "InfluenceMap": return StudioText.Get("ai.measures.influence");
				case "CurrentHealth": return StudioText.Get("ai.measures.exact_health");
				case "UnitID": return StudioText.Get("ai.measures.unit_id");
				case "Random": return StudioText.Get("ai.measures.random");
				case "DistanceToCamera": return StudioText.Get("ai.measures.camera");
				default: return AiTypes.Known(type) ? StudioText.Get("ai.measures.mod") : StudioText.Get("ai.measures.unknown");
			}
		}

		/// <summary>A parameter's label: the game's name with what it means for the common ones.</summary>
		public static string Param(string name)
		{
			switch (name)
			{
				case "MinRange": return StudioText.Get("ai.param.min_range");
				case "MaxRange": return StudioText.Get("ai.param.max_range");
				case "Min": return StudioText.Get("ai.param.min");
				case "Max": return StudioText.Get("ai.param.max");
				case "TeamFilter": return StudioText.Get("ai.param.team");
				case "ModifierName": return StudioText.Get("ai.param.modifier");
				case "ModifierTag": return StudioText.Get("ai.param.tag");
				case "Owner": return StudioText.Get("ai.param.owner");
				case "Stat": return StudioText.Get("ai.param.stat");
				case "State": return StudioText.Get("ai.param.state");
				case "Range": return StudioText.Get("ai.param.range");
				case "Value": return StudioText.Get("ai.param.value");
				case "ExactValue": return StudioText.Get("ai.param.exact");
				case "MapId": return StudioText.Get("ai.param.map");
				case "IncludeUnreachable": return StudioText.Get("ai.param.unreachable");
				default: return name;
			}
		}

		/// <summary>The teams a part can count, as the game names them.</summary>
		public static readonly string[] Teams = { "TEAM_ENEMY", "TEAM_FRIENDLY", "TEAM_ALL" };

		/// <summary>A team the game names (TEAM_ENEMY) in words, from the side of the unit thinking; null for one the program doesn't know (shown as written).</summary>
		public static string Team(string team)
		{
			switch ((team ?? "").Trim())
			{
				case "TEAM_ENEMY": return StudioText.Get("ai.param.team_enemy");
				case "TEAM_FRIENDLY": return StudioText.Get("ai.param.team_friendly");
				case "TEAM_ALL": return StudioText.Get("ai.param.team_all");
				default: return null;
			}
		}

		/// <summary>A common curve shape's name.</summary>
		public static string Shape(AiShape shape)
		{
			switch (shape)
			{
				case AiShape.Rises: return StudioText.Get("ai.shape.rises");
				case AiShape.Falls: return StudioText.Get("ai.shape.falls");
				case AiShape.FallsALittle: return StudioText.Get("ai.shape.falls_a_little");
				case AiShape.RisesALittle: return StudioText.Get("ai.shape.rises_a_little");
				case AiShape.OnlyWhenYes: return StudioText.Get("ai.shape.only_yes");
				case AiShape.OnlyWhenNo: return StudioText.Get("ai.shape.only_no");
				case AiShape.OnlyAboveHalf: return StudioText.Get("ai.shape.above_half");
				case AiShape.OnlyBelowHalf: return StudioText.Get("ai.shape.below_half");
				case AiShape.SCurve: return StudioText.Get("ai.shape.s_curve");
				default: return StudioText.Get("ai.shape.always");
			}
		}

		/// <summary>What a common curve shape does, in a short line.</summary>
		public static string ShapeText(AiShape shape)
		{
			switch (shape)
			{
				case AiShape.Rises: return StudioText.Get("ai.shape.rises_text");
				case AiShape.Falls: return StudioText.Get("ai.shape.falls_text");
				case AiShape.FallsALittle: return StudioText.Get("ai.shape.falls_a_little_text");
				case AiShape.RisesALittle: return StudioText.Get("ai.shape.rises_a_little_text");
				case AiShape.OnlyWhenYes: return StudioText.Get("ai.shape.only_yes_text");
				case AiShape.OnlyWhenNo: return StudioText.Get("ai.shape.only_no_text");
				case AiShape.OnlyAboveHalf: return StudioText.Get("ai.shape.above_half_text");
				case AiShape.OnlyBelowHalf: return StudioText.Get("ai.shape.below_half_text");
				case AiShape.SCurve: return StudioText.Get("ai.shape.s_curve_text");
				default: return StudioText.Get("ai.shape.always_text");
			}
		}

		/// <summary>A curve type's name.</summary>
		public static string CurveType(ResponseCurveType type)
		{
			switch (type)
			{
				case ResponseCurveType.Quadratic: return StudioText.Get("ai.curve.quadratic");
				case ResponseCurveType.Logistic: return StudioText.Get("ai.curve.logistic");
				case ResponseCurveType.Logit: return StudioText.Get("ai.curve.logit");
				case ResponseCurveType.Sin: return StudioText.Get("ai.curve.sin");
				default: return StudioText.Get("ai.curve.linear");
			}
		}

		/// <summary>The name of one of a curve's four numbers (0 to 3: m, k, b, c, as the game reads "Type|m|k|b|c") for its type.</summary>
		public static string CurveNumber(ResponseCurveType type, int which)
		{
			switch (type)
			{
				case ResponseCurveType.Logistic:
					return which == 0 ? StudioText.Get("ai.numbers.logistic.m") : which == 1 ? StudioText.Get("ai.numbers.logistic.k") : which == 2 ? StudioText.Get("ai.numbers.logistic.b") : StudioText.Get("ai.numbers.logistic.c");
				case ResponseCurveType.Logit:
					return which == 0 ? StudioText.Get("ai.numbers.logit.m") : which == 1 ? StudioText.Get("ai.numbers.logit.k") : which == 2 ? StudioText.Get("ai.numbers.logit.b") : StudioText.Get("ai.numbers.logit.c");
				case ResponseCurveType.Sin:
					return which == 0 ? StudioText.Get("ai.numbers.sin.m") : which == 1 ? StudioText.Get("ai.numbers.sin.k") : which == 2 ? StudioText.Get("ai.numbers.sin.b") : StudioText.Get("ai.numbers.sin.c");
				default:
					return which == 0 ? StudioText.Get("ai.numbers.linear.m") : which == 1 ? StudioText.Get("ai.numbers.linear.k") : which == 2 ? StudioText.Get("ai.numbers.linear.b") : StudioText.Get("ai.numbers.linear.c");
			}
		}

		/// <summary>How a curve's type makes what it gives from what it measures, with its numbers' names.</summary>
		public static string CurveRule(ResponseCurveType type)
		{
			switch (type)
			{
				case ResponseCurveType.Logistic: return StudioText.Get("ai.numbers.logistic.rule");
				case ResponseCurveType.Logit: return StudioText.Get("ai.numbers.logit.rule");
				case ResponseCurveType.Sin: return StudioText.Get("ai.numbers.sin.rule");
				default: return StudioText.Get("ai.numbers.linear.rule");
			}
		}

		/// <summary>Why a think gave no decision, as a sentence: the AI broke on a part looking at its target (an ability aimed at a hex has none), on something else (the game's first words), the fight couldn't be played, or the thinker simply got no turn.</summary>
		public static string WhyNoTurn(AiThinking thought)
		{
			if (thought.brokeIn != null && (AiTypes.ReadTarget.Contains(thought.brokeIn) || thought.brokeIn == "UnitStatValue"))
			{
				return StudioText.Get("ai.watch.no_target");
			}
			if (thought.errors.Count > 0 && (thought.answer == AiAnswers.Done || thought.answer == AiAnswers.NoTurn || thought.brokeIn != null))
			{
				return StudioText.Get("ai.watch.broke", ("why", thought.errors[0]));
			}
			if (thought.answer == AiAnswers.Done || thought.answer == AiAnswers.NoTurn)
			{
				return StudioText.Get("ai.watch.no_turn");
			}
			return StudioText.Get("ai.watch.failed", ("why", string.Join(", ", thought.errors.Take(2))));
		}

		/// <summary>A brain's problem as a sentence.</summary>
		public static string Problem(AiProblem problem)
		{
			string name = problem.Consideration ?? "";
			string value = problem.Value ?? "";
			switch (problem.Code)
			{
				case AiProblems.NoWeight: return StudioText.Sentence(StudioText.Get("ai.problem.no_weight"));
				case AiProblems.UnknownType: return StudioText.Sentence(StudioText.Get("ai.problem.unknown_type", ("name", name), ("type", value)));
				case AiProblems.BadCurve: return StudioText.Sentence(StudioText.Get("ai.problem.bad_curve", ("name", name), ("curve", value)));
				case AiProblems.MissingParam: return StudioText.Sentence(StudioText.Get("ai.problem.missing_param", ("name", name), ("param", Param(value))));
				case AiProblems.Unreadable: return StudioText.Sentence(StudioText.Get("ai.problem.unreadable", ("why", value)));
				case AiProblems.NoConsiderations: return StudioText.Sentence(StudioText.Get("ai.problem.no_considerations"));
				case AiProblems.ZeroWeight: return StudioText.Sentence(StudioText.Get("ai.problem.zero_weight"));
				case AiProblems.NeedsTarget: return StudioText.Sentence(StudioText.Get("ai.problem.needs_target", ("name", name)));
				default: return StudioText.Sentence(StudioText.Get("ai.problem.not_a_brain"));
			}
		}

		/// <summary>What an AI goes for, as a sentence naming its ability.</summary>
		public static string Gist(AiGist gist, string ability)
		{
			switch (gist.Focus)
			{
				case AiFocus.None: return StudioText.Get("ai.gist.none", ("ability", ability));
				case AiFocus.Never: return StudioText.Get("ai.gist.never", ("ability", ability));
				case AiFocus.Broken: return StudioText.Get("ai.gist.broken", ("ability", ability));
				case AiFocus.Nearest: return gist.Helps ? StudioText.Get("ai.gist.nearest_ally", ("ability", ability)) : StudioText.Get("ai.gist.nearest_enemy", ("ability", ability));
				case AiFocus.Farthest: return gist.Helps ? StudioText.Get("ai.gist.farthest_ally", ("ability", ability)) : StudioText.Get("ai.gist.farthest_enemy", ("ability", ability));
				case AiFocus.Weakest: return StudioText.Get("ai.gist.weakest", ("ability", ability));
				case AiFocus.MostHurt: return StudioText.Get("ai.gist.most_hurt", ("ability", ability));
				case AiFocus.WithoutStatus: return StudioText.Get("ai.gist.without_status", ("ability", ability));
				case AiFocus.MostInArea: return StudioText.Get("ai.gist.most_in_area", ("ability", ability));
				case AiFocus.Random: return StudioText.Get("ai.gist.random", ("ability", ability));
				default: return StudioText.Get("ai.gist.own", ("ability", ability), ("looks", StudioText.List(gist.Looks.Select(t => Lower(Type(t))))));
			}
		}

		/// <summary>An enemy's way of moving: its name.</summary>
		public static string Way(MoveWay way)
		{
			return CharacterWords.Moves(way);
		}

		/// <summary>What an enemy's way of moving does (a ranged one's or a melee one's), with the game's units that move so.</summary>
		public static string WayText(MoveWay way, bool ranged)
		{
			switch (way)
			{
				case MoveWay.Plain: return StudioText.Get("ai.move.plain_text");
				case MoveWay.Nearest: return ranged ? StudioText.Get("ai.move.nearest_ranged_text") : StudioText.Get("ai.move.nearest_melee_text");
				case MoveWay.Distance: return StudioText.Get("ai.move.distance_text");
				case MoveWay.Stays: return StudioText.Get("ai.move.stays_text");
				default: return StudioText.Get("ai.move.own_text");
			}
		}

		/// <summary>Why an ability wasn't weighed, as a line naming it.</summary>
		public static string Skip(AiSkipped skipped, string ability = null)
		{
			ability = ability ?? skipped.ability;
			switch (skipped.reason)
			{
				case AiSkipReason.NoAi: return StudioText.Get("ai.skip.no_ai", ("ability", ability));
				case AiSkipReason.DecidesItself: return StudioText.Get("ai.skip.decides_itself", ("ability", ability));
				case AiSkipReason.Cooldown: return StudioText.Plural("ai.skip.cooldown", skipped.turns, ("ability", ability));
				case AiSkipReason.Actions: return StudioText.Plural("ai.skip.actions", skipped.cost, ("ability", ability));
				case AiSkipReason.CantNow: return StudioText.Get("ai.skip.cant_now", ("ability", ability));
				case AiSkipReason.NoTarget: return StudioText.Get("ai.skip.no_target", ("ability", ability));
				default: return StudioText.Get("ai.skip.no_enemies", ("ability", ability));
			}
		}

		/// <summary>Why no walk was weighed.</summary>
		public static string NoWalk(AiNoWalk why)
		{
			switch (why)
			{
				case AiNoWalk.MoveSkills: return StudioText.Get("ai.no_walk.move_skills");
				case AiNoWalk.NoEnemies: return StudioText.Get("ai.no_walk.no_enemies");
				case AiNoWalk.CanUse: return StudioText.Get("ai.no_walk.can_use");
				default: return StudioText.Get("ai.no_walk.no_path");
			}
		}

		/// <summary>What an option is, in words: an ability on a unit or at a hex, a move or walk to a hex, passing.</summary>
		public static string Option(AiOption option, System.Func<string, string> unitName, System.Func<string, string> abilityName)
		{
			string hex = option.atHex ? option.hex.ToString() : "";
			string target = option.target == null ? "" : unitName(option.target);
			switch (option.kind)
			{
				case AiOptionKind.Use:
					return option.atHex ? StudioText.Get("ai.option.use_hex", ("ability", abilityName(option.ability)), ("hex", hex)) : StudioText.Get("ai.option.use_unit", ("ability", abilityName(option.ability)), ("target", target));
				case AiOptionKind.Walk:
					return StudioText.Get("ai.option.walk", ("target", target));
				case AiOptionKind.Pass:
					return StudioText.Get("ai.option.pass");
				case AiOptionKind.Move:
					switch (option.move)
					{
						case AiMoveKind.StepAway: return StudioText.Get("ai.option.step_away", ("hex", hex));
						case AiMoveKind.IntoRange: return StudioText.Get("ai.option.into_range", ("hex", hex));
						case AiMoveKind.Closer: return StudioText.Get("ai.option.closer", ("hex", hex));
						case AiMoveKind.Retreat: return StudioText.Get("ai.option.retreat", ("hex", hex));
						default: return StudioText.Get("ai.option.move", ("hex", hex));
					}
				default:
					return StudioText.Get("ai.option.other", ("name", option.ability ?? ""));
			}
		}

		/// <summary>How an option's score was made: its weight times its parts evened out (their product before), or a fixed score (walking, passing), or no AI.</summary>
		public static string How(AiOption option)
		{
			if (option.noAi)
			{
				return StudioText.Get("ai.option.no_ai");
			}
			if (option.kind == AiOptionKind.Walk || option.kind == AiOptionKind.Pass)
			{
				return StudioText.Get("ai.option.fixed");
			}
			if (option.parts.Count == 0)
			{
				return "";
			}
			if (option.parts.Count == 1)
			{
				return StudioText.Get("ai.option.how_single", ("weight", Number(option.weight)), ("part", Number(option.evened)));
			}
			return StudioText.Plural("ai.option.how", option.parts.Count, ("weight", Number(option.weight)), ("evened", Number(option.evened)), ("raw", Number(option.raw)));
		}

		/// <summary>A consideration's part of a score, in words: its name, what it looks at, what it measured and what its curve made of it.</summary>
		public static string Part(AiPart part)
		{
			string looks = Type(part.type);
			if (!float.IsNaN(part.raw))
			{
				string what;
				switch (part.type)
				{
					case "DistanceToTarget":
					case "PathDistance":
					case "DistanceToCamera":
						what = StudioText.Plural("ai.part.hexes", Mathf.RoundToInt(part.raw));
						break;
					case "UnitsAffected":
					case "UnitsSurrounding":
					case "NumberOfFreeHexesAroundHex":
						what = StudioText.Plural("ai.part.counted", Mathf.RoundToInt(part.raw));
						break;
					default:
						what = StudioText.Get("ai.part.value", ("value", Number(part.raw)));
						break;
				}
				return StudioText.Get("ai.part.raw", ("name", part.name ?? ""), ("what", what), ("output", Number(part.output)));
			}
			if (string.Equals(looks, part.name, System.StringComparison.OrdinalIgnoreCase))
			{
				return StudioText.Get("ai.part.line_plain", ("name", looks), ("input", Number(part.input)), ("output", Number(part.output)));
			}
			return StudioText.Get("ai.part.line", ("name", part.name ?? ""), ("looks", Lower(looks)), ("input", Number(part.input)), ("output", Number(part.output)));
		}

		/// <summary>Why the AI picked what it picked: the rank rule, then the best score of those of that rank, or that nothing scored (passing).</summary>
		public static string Why(AiDecision decision, System.Func<string, string> unitName, System.Func<string, string> abilityName)
		{
			AiOption picked = decision.Picked;
			if (picked == null)
			{
				return StudioText.Get("ai.why.nothing");
			}
			string what = Option(picked, unitName, abilityName);
			int uses = decision.options.Count(o => o.kind == AiOptionKind.Use && o.score > 0.001f);
			switch (picked.kind)
			{
				case AiOptionKind.Pass:
					return StudioText.Get("ai.why.pass");
				case AiOptionKind.Walk:
					return StudioText.Get("ai.why.walk", ("what", what));
				case AiOptionKind.Move:
					return StudioText.Get("ai.why.move", ("what", what), ("score", Number(picked.score)));
				default:
					int same = decision.options.Count(o => o.rank == picked.rank && o.score > 0.001f);
					return same <= 1 ? StudioText.Get("ai.why.only", ("what", what), ("score", Number(picked.score))) : StudioText.Plural("ai.why.best", same, ("what", what), ("score", Number(picked.score)));
			}
		}

		/// <summary>A part of a brain in words, as a preview reads it: its name and what it looks at, with its curve's shape (or that it is a curve of its own).</summary>
		public static string PartWords(AiConsideration part)
		{
			AiShape? shape = part?.Curve?.Shape;
			string looks = Type(part?.Type);
			string curve = shape.HasValue ? Lower(Shape(shape.Value)) : StudioText.Get("ai.like.own_curve");
			if (string.Equals(looks, part?.Name, System.StringComparison.OrdinalIgnoreCase))
			{
				return StudioText.Get("ai.like.part_plain", ("looks", looks), ("shape", curve));
			}
			return StudioText.Get("ai.like.part", ("name", part?.Name ?? ""), ("looks", Lower(looks)), ("shape", curve));
		}

		/// <summary>What one of the game's move actions does, in a line (one it doesn't know: a move of its own).</summary>
		public static string MoveAction(string type)
		{
			switch (type)
			{
				case "GetCloseToUnitAI": return StudioText.Get("ai.move_action.closer");
				case "GetInRangeAI": return StudioText.Get("ai.move_action.into_range");
				case "KeepDistanceAI":
				case "KeepDistanceAI2": return StudioText.Get("ai.move_action.step_away");
				case "RetreatIfWeakAI": return StudioText.Get("ai.move_action.retreat");
				case "RunThisSkillAI": return StudioText.Get("ai.move_action.run_skill");
				default: return StudioText.Get("ai.move_action.other");
			}
		}

		/// <summary>A text with its first letter in lower case (a label put inside a sentence), unless the language writes it in capitals (two capitals in a row).</summary>
		public static string Lower(string text)
		{
			if (string.IsNullOrEmpty(text) || (text.Length > 1 && char.IsUpper(text[1])))
			{
				return text;
			}
			return char.ToLowerInvariant(text[0]) + text.Substring(1);
		}

		/// <summary>A unit's name as the reasoning says it: its character's or the game's name, a second of the same with its number.</summary>
		public static string UnitName(StudioContent content, string label, IReadOnlyDictionary<string, string> names = null)
		{
			if (string.IsNullOrEmpty(label))
			{
				return "";
			}
			int hash = label.IndexOf('#');
			string id = hash < 0 ? label : label.Substring(0, hash);
			string number = hash < 0 ? null : label.Substring(hash + 1);
			string name = names != null && names.TryGetValue(id, out string given) ? given : null;
			if (name == null && content != null)
			{
				CatalogueUnit unit = content.Catalogue.Unit(id);
				name = unit == null ? null : content.Catalogue.Text(unit.nameKey);
			}
			name = string.IsNullOrEmpty(name) ? id : name;
			return number == null ? name : StudioText.Get("ai.unit.numbered", ("name", name), ("number", number));
		}
	}
}
