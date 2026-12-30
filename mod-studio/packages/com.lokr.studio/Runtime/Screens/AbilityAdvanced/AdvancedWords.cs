using System;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio
{
	/// <summary>The advanced view's words for what it shows: a part of the outline's title, a field's, a parameter's or an event's name in plain words (the game's name when the program has none), a problem as a sentence and its fix's button.</summary>
	public static class AdvancedWords
	{
		/// <summary>An action's plain name, or the game's (without a switched-off #).</summary>
		public static string Action(string name)
		{
			string plain = AdvancedWalk.Plain(name ?? "");
			return AdvancedNames.Action(plain) ?? plain;
		}

		/// <summary>A parameter's plain name, or the game's.</summary>
		public static string Param(string action, string param)
		{
			return AdvancedNames.Param(AdvancedWalk.Plain(action ?? ""), param) ?? param;
		}

		/// <summary>An event's plain name (a modifier's or the ability's), or the game's.</summary>
		public static string Event(string name, bool modifier)
		{
			string plain = AdvancedWalk.Plain(name ?? "");
			return (modifier ? AdvancedNames.ModifierEvent(plain) : AdvancedNames.AbilityEvent(plain)) ?? plain;
		}

		/// <summary>When an event runs, or null.</summary>
		public static string EventText(string name, bool modifier)
		{
			string plain = AdvancedWalk.Plain(name ?? "");
			return modifier ? AdvancedNames.ModifierEventText(plain) : AdvancedNames.AbilityEventText(plain);
		}

		/// <summary>A field's plain name (a modifier's or the ability's), or the game's.</summary>
		public static string Field(string name, bool modifier)
		{
			return (modifier ? AdvancedNames.ModifierField(name) : AdvancedNames.Field(name)) ?? name;
		}

		/// <summary>A flag's plain words, or the game's value.</summary>
		public static string Flag(string enumName, string value)
		{
			return AdvancedNames.Flag(enumName ?? "", value) ?? value;
		}

		/// <summary>A part of the outline's title in the tree.</summary>
		public static string Title(OutlineNode node)
		{
			switch (node.Kind)
			{
				case OutlineKind.Settings:
					return StudioText.Get("ability_advanced.tree.settings");
				case OutlineKind.Values:
					return StudioText.Get("ability_advanced.tree.values");
				case OutlineKind.Event:
					return Event(node.Name, node.Modifier != null);
				case OutlineKind.Action:
					return string.IsNullOrEmpty(node.Name) ? StudioText.Get("ability_advanced.tree.unreadable") : Action(node.Name);
				case OutlineKind.List:
					return Param(ActionOf(node), node.Name);
				case OutlineKind.Handler:
					return node.Name;
				case OutlineKind.Modifiers:
					return StudioText.Get("ability_advanced.tree.modifiers");
				case OutlineKind.Modifier:
					return node.Name;
				default:
					return node.Name == AdvancedFormat.AiField ? StudioText.Get("ability_advanced.tree.ai") : StudioText.Get("ability_advanced.tree.brain", ("name", node.Name.Substring(AdvancedFormat.BrainPrefix.Length)));
			}
		}

		/// <summary>The action a list part is a parameter of (its path's step before the list).</summary>
		public static string ActionOf(OutlineNode node)
		{
			return node.Path.Parent.LastKey ?? "";
		}

		/// <summary>A problem as a sentence.</summary>
		public static string Problem(AdvancedProblem problem)
		{
			string text;
			switch (problem.Code)
			{
				case Lokr.Studio.Scripts.ScriptChecks.DoesntCompile:
				case Lokr.Studio.Scripts.ScriptChecks.Warnings:
					text = Lokr.Studio.Scripts.ScriptChecks.Words(problem);
					break;
				case AdvancedChecks.UnknownField:
					text = StudioText.Get("ability_advanced.problem.unknown_field", ("field", problem.Value("field")));
					break;
				case AdvancedChecks.MissingField:
					text = StudioText.Get("ability_advanced.problem.missing_field", ("field", Field(problem.Value("field"), false)));
					break;
				case AdvancedChecks.NoArea:
					text = StudioText.Get("ability_advanced.problem.no_area", ("field", Field(problem.Value("field"), false)));
					break;
				case AdvancedChecks.BadFlag:
					text = StudioText.Get("ability_advanced.problem.bad_flag", ("value", problem.Value("value")));
					break;
				case AdvancedChecks.OneValue:
					text = StudioText.Get("ability_advanced.problem.one_value");
					break;
				case AdvancedChecks.UnknownEvent:
					text = StudioText.Get("ability_advanced.problem.unknown_event", ("event", problem.Value("event")));
					break;
				case AdvancedChecks.NeverSent:
					text = StudioText.Get("ability_advanced.problem.never_sent");
					break;
				case AdvancedChecks.UnknownAction:
					text = StudioText.Get("ability_advanced.problem.unknown_action", ("action", problem.Value("action")));
					break;
				case AdvancedChecks.BadItem:
					text = StudioText.Get("ability_advanced.problem.bad_item");
					break;
				case AdvancedChecks.MissingParam:
					text = StudioText.Get("ability_advanced.problem.missing_param", ("action", Action(problem.Value("action"))), ("param", Param(problem.Value("action"), problem.Value("param"))));
					break;
				case AdvancedChecks.UnknownParam:
					text = StudioText.Get("ability_advanced.problem.unknown_param", ("action", Action(problem.Value("action"))), ("param", problem.Value("param")));
					break;
				case AdvancedChecks.NotAList:
					text = StudioText.Get("ability_advanced.problem.not_a_list");
					break;
				case AdvancedChecks.BadExpression:
					string why = Fault(problem.Value("fault"), problem.Value("about"), problem.Value("closest"), problem.Value("at"), problem.Value("word"));
					text = problem.Value("fault") == ExpressionCheck.MathsWord ? why : problem.Level == ProblemLevel.Error ? StudioText.Get("ability_advanced.fault.prefix", ("why", why)) : StudioText.Get("ability_advanced.fault.partly", ("why", why));
					break;
				case AdvancedChecks.SameName:
					text = StudioText.Get("ability_advanced.problem.same_name", ("name", problem.Value("name")), ("used", problem.Value("used")));
					break;
				case AdvancedChecks.MathsName:
					text = StudioText.Get("ability_advanced.problem.maths_name", ("name", problem.Value("name")), ("word", problem.Value("word")));
					break;
				case AdvancedChecks.ReadsZero:
					text = StudioText.Get("ability_advanced.problem.reads_zero", ("value", problem.Value("value")));
					break;
				case AdvancedChecks.ExprOfNumber:
					text = StudioText.Get("ability_advanced.problem.expr_of_number", ("value", problem.Value("value")));
					break;
				case AdvancedChecks.HashColour:
					text = StudioText.Get("ability_advanced.problem.hash_colour", ("value", problem.Value("value")), ("bare", problem.Value("bare")));
					break;
				case AdvancedChecks.NotPassed:
					text = StudioText.Get("ability_advanced.problem.not_passed", ("value", problem.Value("value")));
					break;
				case AdvancedChecks.UnknownName:
					text = StudioText.Get("ability_advanced.problem.unknown_name", ("name", problem.Value("name")));
					break;
				case AdvancedChecks.BadValueType:
					text = StudioText.Get("ability_advanced.problem.bad_value_type", ("name", problem.Value("name")), ("type", problem.Value("type")));
					break;
				case AdvancedChecks.NotANumber:
					text = StudioText.Get("ability_advanced.problem.not_a_number", ("value", problem.Value("value")));
					break;
				case AdvancedChecks.BadValueEntry:
					text = StudioText.Get("ability_advanced.problem.bad_value_entry");
					break;
				case AdvancedChecks.UnknownModifier:
					text = StudioText.Get("ability_advanced.problem.unknown_modifier", ("modifier", problem.Value("modifier")));
					break;
				case AdvancedChecks.IconPriority:
					text = StudioText.Get("ability_advanced.problem.icon_priority");
					break;
				case StatusTexts.NoText:
					text = StudioText.Get("ability_advanced.problem.status_no_text", ("status", problem.Value("status")), ("name", StudioText.Get("ability_advanced.modifier.text_name")), ("description", StudioText.Get("ability_advanced.modifier.text_description")));
					break;
				case AdvancedChecks.UnknownFunction:
					text = StudioText.Get("ability_advanced.problem.unknown_function", ("type", problem.Value("type")));
					break;
				case AdvancedChecks.BadPassed:
					text = StudioText.Get("ability_advanced.problem.bad_passed", ("name", problem.Value("name")));
					break;
				case AdvancedChecks.NeedsOneOf:
					text = StudioText.Get("ability_advanced.problem.needs_one_of", ("action", Action(problem.Value("action"))), ("params", StudioText.List(problem.Value("params").Split(',').Select(p => Param(problem.Value("action"), p.Trim())))));
					break;
				case AdvancedChecks.BadHitTag:
					text = StudioText.Get("ability_advanced.problem.bad_hit_tag", ("tag", problem.Value("tag")), ("add", Action("AddHitTag")));
					break;
				case AdvancedChecks.UnknownBrain:
					text = StudioText.Get("ability_advanced.problem.unknown_brain", ("brain", problem.Value("brain")), ("action", Action(problem.Value("action"))));
					break;
				case AdvancedChecks.PointAsUnit:
					text = string.IsNullOrEmpty(problem.Value("value")) ? StudioText.Get("ability_advanced.problem.point_as_unit", ("call", problem.Value("call"))) : StudioText.Get("ability_advanced.problem.point_as_unit_value", ("call", problem.Value("call")), ("value", problem.Value("value")));
					break;
				case AdvancedChecks.UnknownStat:
					text = StudioText.Get("ability_advanced.problem.unknown_stat", ("stat", problem.Value("stat")), ("call", problem.Value("call")));
					text = StatClosest(text, problem.Value("closest"));
					break;
				default:
					text = Checks.GameCheckWords.Advanced(problem) ?? StudioText.Get("ability_advanced.problem.not_an_object");
					break;
			}
			return StudioText.Sentence(text);
		}

		/// <summary>An unknown stat's problem with the closest stat names said after it (comma separated, best first; none: as it is).</summary>
		public static string StatClosest(string problem, string closest)
		{
			string[] names = (closest ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(n => "#" + n.Trim()).ToArray();
			return names.Length == 0 ? problem : StudioText.Plural("ability_advanced.problem.unknown_stat_closest", names.Length, ("problem", problem), ("closest", StudioText.List(names)));
		}

		/// <summary>Why an expression can't be read, in words.</summary>
		public static string Fault(ExpressionFault fault, string closest = null)
		{
			return Fault(fault.Code, fault.Value, closest, fault.At > 0 ? fault.At.ToString(System.Globalization.CultureInfo.InvariantCulture) : "", fault.Word);
		}

		/// <summary>The game's own words for a problem (its grammar's complaint), shown folded under the plain ones, or null when it has none.</summary>
		public static string Detail(AdvancedProblem problem)
		{
			string detail = problem.Value("detail");
			return string.IsNullOrEmpty(detail) ? null : StudioText.Get("ability_advanced.fault.game_words", ("words", detail));
		}

		/// <summary>Why an expression can't be read, in words: at is where (its letter, from 1; empty: not said), word a maths word inside a name.</summary>
		public static string Fault(string code, string about, string closest = null, string at = null, string word = null)
		{
			switch (code)
			{
				case ExpressionCheck.MathsWord:
					return StudioText.Get("ability_advanced.fault.maths_word", ("name", about), ("word", word ?? ""));
				case ExpressionCheck.Empty:
					return StudioText.Get("ability_advanced.fault.empty");
				case ExpressionCheck.Brackets:
					return about == "(" ? StudioText.Get("ability_advanced.fault.brackets_open") : StudioText.Get("ability_advanced.fault.brackets_close");
				case ExpressionCheck.After:
					return StudioText.Get("ability_advanced.fault.after", ("about", about));
				case ExpressionCheck.Function:
					return string.IsNullOrEmpty(closest) ? StudioText.Get("ability_advanced.fault.function", ("about", about)) : StudioText.Get("ability_advanced.fault.function_closest", ("about", about), ("closest", closest));
				case ExpressionCheck.Arguments:
					return StudioText.Get("ability_advanced.fault.arguments", ("about", about));
				case ExpressionCheck.Enum:
					return StudioText.Get("ability_advanced.fault.enum", ("about", about));
				default:
					if (string.IsNullOrEmpty(about))
					{
						return StudioText.Get("ability_advanced.fault.grammar");
					}
					return string.IsNullOrEmpty(at) ? StudioText.Get("ability_advanced.fault.grammar_about", ("about", about)) : StudioText.Get("ability_advanced.fault.grammar_at", ("about", about), ("at", at));
			}
		}

		/// <summary>A problem's fix as its button says it, or null.</summary>
		public static string Fix(AdvancedProblem problem)
		{
			switch (problem.Fix)
			{
				case "add":
					return StudioText.Get("ability_advanced.fix.add", ("value", problem.Value("usual").Length > 0 ? problem.Value("usual") : "1"));
				case "remove":
					return StudioText.Get("ability_advanced.fix.remove");
				case "closest":
					return StudioText.Get("ability_advanced.fix.closest", ("value", problem.Value("closest")));
				case "close":
					return StudioText.Get("ability_advanced.fix.close", ("value", problem.Value("brackets")));
				case "wrap":
					return StudioText.Get("ability_advanced.fix.wrap", ("value", problem.Value("value")));
				case "unwrap":
					return StudioText.Get("ability_advanced.fix.unwrap", ("value", problem.Value("value")));
				case "bare":
					return StudioText.Get("ability_advanced.fix.bare", ("value", problem.Value("bare")));
				case "pass":
					return StudioText.Get("ability_advanced.fix.pass", ("value", problem.Value("value")));
				case "rename":
					return StudioText.Get("ability_advanced.fix.rename", ("value", problem.Value("safe")));
				case "remove_unused":
					return StudioText.Get("ability_advanced.fix.remove_unused");
				case "unit_hit":
					return StudioText.Get("ability_advanced.fix.unit_hit", ("value", problem.Value("instead")));
				case "stat":
					return StudioText.Get("ability_advanced.fix.stat", ("value", problem.Value("fix")));
				case "instead":
					return StudioText.Get("ability_advanced.fix.instead", ("value", Event(problem.Value("instead"), problem.Path.Depth > 1)));
				case "add_brain":
					return StudioText.Get("ability_advanced.fix.add_brain", ("value", problem.Value("brain")));
				default:
					return null;
			}
		}

		/// <summary>A short summary of an action's main values for its tree row ("Wulf rupture hit, its target"), at most a few: the names of effects, projectiles, sounds and statuses and the units the game names in words (Said), the rest as written.</summary>
		public static string Summary(OrderedJson parameters, ActionSpec spec)
		{
			if (parameters == null || !parameters.IsObject || spec == null)
			{
				return "";
			}
			string[] first = { "ModifierName", "EffectName", "Model", "UnitName", "Animation", "Sound", "Condition", "Target", "Damage", "HealAmount", "Duration", "Time", "Times", "Strength", "Stat", "State", "Value" };
			string[] shown = first.Where(k => parameters[k] != null && (parameters[k].IsString || parameters[k].IsNumber)).Take(2).Select(k => Said(k, AdvancedValues.Text(parameters[k]))).ToArray();
			string joined = string.Join(StudioText.Get("common.list_separator"), shown);
			return joined.Length > 48 ? joined.Substring(0, 47) + "…" : joined;
		}

		/// <summary>An action's value in words for its tree row when it is a plain name: an effect's or projectile's name ("WulfRuptureHitFXMega" is "Wulf rupture hit"), a sound's (AbilityEditor.SoundWords), a status's without its "modifier_", a unit the game names (%TARGET is "its target"); a formula the words cover said in words (FormulaWords: expr(%damage) is "its damage"); anything else as written.</summary>
		public static string Said(string key, string text)
		{
			string bare = (text ?? "").Trim();
			if (key == "Condition")
			{
				string condition = ConditionWords.Of(bare);
				if (condition != null)
				{
					return StudioText.Get("condition_words.if", ("condition", condition));
				}
			}
			if (!System.Text.RegularExpressions.Regex.IsMatch(bare, "^[%#]?[A-Za-z][A-Za-z0-9_]*$"))
			{
				return FormulaWords.Of(bare) ?? text;
			}
			switch (key)
			{
				case "EffectName":
				case "Model":
					return Lokr.Studio.Effects.LookNames.Words(bare);
				case "Sound":
					return AbilityEditor.SoundWords(bare.TrimStart('#'));
				case "ModifierName":
					return Lokr.Studio.Effects.LookNames.Words(bare.StartsWith("modifier_") ? bare.Substring("modifier_".Length) : bare);
				default:
					switch (bare)
					{
						case "%TARGET":
							return StudioText.Get("ability_advanced.summary.target");
						case "%SOURCE":
						case "%CASTER":
							return StudioText.Get("ability_advanced.summary.caster");
						case "%HITTARGET":
							return StudioText.Get("ability_advanced.summary.hit");
						case "%HITSOURCE":
							return StudioText.Get("ability_advanced.summary.hitter");
						default:
							return text;
					}
			}
		}
	}
}
