using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The flow view's words and colours for a block: an "if"'s condition as its own line, its key values in words (a named value with its number or its formula in words, else as the advanced view says it: AdvancedWords.Said), a status's name, and the theme colour of each group of actions.</summary>
	public static class FlowWords
	{
		/// <summary>The most value lines a block shows.</summary>
		public const int MostValues = 3;

		/// <summary>The parameters shown first on a block, in this order (the rest follow in the parser's order).</summary>
		public static readonly IReadOnlyList<string> First = new[] { "Damage", "HealAmount", "ArmorAmount", "ModifierName", "ModifierTag", "Duration", "Times", "Time", "Strength", "UnitName", "Model", "EffectName", "Animation", "Sound", "Stat", "State", "Value", "Type", "Function", "Skill" };

		/// <summary>The parameters never shown on a block (placing and wiring the panel shows).</summary>
		public static readonly IReadOnlyCollection<string> Left = new HashSet<string> { "Condition", "Tags", "SourcePos", "TargetPos", "MissPosition", "IteratorName", "Refresh", "Center", "Position", "Source", "Params", "Target" };

		/// <summary>A block's own line under its name: an "if"'s condition in words (as written when the words don't cover it), or null.</summary>
		public static string Head(OutlineNode node, OrderedJson parameters, OrderedJson ability, IReadOnlyCollection<string> stats)
		{
			OrderedJson condition = parameters["Condition"];
			if (condition == null || !(condition.IsString || condition.IsNumber))
			{
				return null;
			}
			string text = AdvancedValues.Text(condition);
			string words = ConditionWords.Of(text) ?? FormulaWords.Of(text, stats) ?? text;
			return StudioText.Get("condition_words.if", ("condition", words));
		}

		/// <summary>A block's key values in words ("Damage: 4 (damage)"), at most MostValues: the parameters set with a single value, those in First first, then the rest in the parser's order, never those in Left; a formula's result for the caster after it (result: B1's words, "= 3 for Gerald"; null: none), but for a named value whose number is shown.</summary>
		public static List<string> Values(OutlineNode node, OrderedJson parameters, OrderedJson ability, IReadOnlyCollection<string> stats, System.Func<string, string> result = null)
		{
			return Chips(node, parameters, ability, stats, result).Select(c => c.Words).ToList();
		}

		/// <summary>A block's key values as chips (Values' words, each with its parameter, spec and path).</summary>
		public static List<FlowValue> Chips(OutlineNode node, OrderedJson parameters, OrderedJson ability, IReadOnlyCollection<string> stats, System.Func<string, string> result = null)
		{
			List<FlowValue> chips = new List<FlowValue>();
			if (node.Spec == null || parameters == null || !parameters.IsObject)
			{
				return chips;
			}
			IEnumerable<string> order = First.Concat(node.Spec.Params.Select(p => p.Name)).Distinct();
			foreach (string key in order)
			{
				if (chips.Count >= MostValues)
				{
					break;
				}
				OrderedJson value = parameters[key];
				ParamSpec spec = node.Spec.Param(key);
				if (value == null || spec == null || spec.HoldsActions || Left.Contains(key) || !(value.IsString || value.IsNumber))
				{
					continue;
				}
				string said = spec.EnumName != null && value.IsString ? Flags(spec.EnumName, value.Text) : Value(key, AdvancedValues.Text(value), ability, stats);
				if (string.IsNullOrWhiteSpace(said))
				{
					continue;
				}
				string worked = result != null && value.IsString && IsFormula(value.Text) && !NamedNumber(value.Text, ability) ? result(value.Text.Trim()) : null;
				string words = string.IsNullOrEmpty(worked)
					? StudioText.Get("ability_flow.block.value", ("name", AdvancedWords.Param(node.Name, key)), ("value", Short(said)))
					: StudioText.Get("ability_flow.block.value_result", ("name", AdvancedWords.Param(node.Name, key)), ("value", Short(said)), ("result", worked));
				FlowValue chip = new FlowValue { Name = key, Spec = spec, Path = node.Path.Key(key), Words = words };
				Match named = value.IsString ? Regex.Match(value.Text.Trim(), "^(?:expr\\(\\s*)?%([A-Za-z_][A-Za-z0-9_]*)\\s*\\)?$") : Match.Empty;
				(JsonPath path, string name, string type, OrderedJson value)? found = named.Success && ability != null ? AdvancedValues.Find(ability, named.Groups[1].Value) : null;
				if (found.HasValue && found.Value.value != null && (found.Value.value.IsNumber || found.Value.value.IsString))
				{
					chip.Named = found.Value.name;
					chip.ValuePath = found.Value.path;
					chip.ValueType = found.Value.type;
				}
				chips.Add(chip);
			}
			return chips;
		}

		/// <summary>Whether a text may be a formula (it names a value, a stat or a function), as B1's results take them.</summary>
		public static bool IsFormula(string text)
		{
			return (text ?? "").IndexOfAny(new[] { '%', '#', '(' }) >= 0;
		}

		/// <summary>Whether a text is one of the ability's named values (%name, expr(%name)) holding a plain number, which the block shows already.</summary>
		private static bool NamedNumber(string text, OrderedJson ability)
		{
			Match named = Regex.Match((text ?? "").Trim(), "^(?:expr\\(\\s*)?%([A-Za-z_][A-Za-z0-9_]*)\\s*\\)?$");
			if (!named.Success || ability == null)
			{
				return false;
			}
			OrderedJson value = AdvancedValues.Find(ability, named.Groups[1].Value)?.value;
			return value != null && (value.IsNumber || double.TryParse(value.Text ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out double _));
		}

		/// <summary>A value in words: one of the ability's named values (%name, expr(%name)) with its number, or its formula in words, and its name ("3 (arrows)"); else as the advanced view says it (an effect's, sound's or status's name in words, a unit the game names, a formula in words, or as written).</summary>
		public static string Value(string key, string text, OrderedJson ability, IReadOnlyCollection<string> stats)
		{
			string bare = (text ?? "").Trim();
			Match named = Regex.Match(bare, "^(?:expr\\(\\s*)?%([A-Za-z_][A-Za-z0-9_]*)\\s*\\)?$");
			if (named.Success && ability != null)
			{
				(JsonPath path, string name, string type, OrderedJson value)? found = AdvancedValues.Find(ability, named.Groups[1].Value);
				if (found.HasValue && found.Value.value != null)
				{
					return StudioText.Get("ability_flow.value.named", ("value", Number(found.Value.value, stats)), ("name", found.Value.name));
				}
			}
			return AdvancedWords.Said(key, text);
		}

		/// <summary>An enum or flags value in plain words ("DAMAGE_PHYSICAL" is "physical"), each flag of a combination said, as written where the program has no words.</summary>
		public static string Flags(string enumName, string text)
		{
			string[] flags = (text ?? "").Split('|').Select(f => f.Trim()).Where(f => f.Length > 0).ToArray();
			return flags.Length == 0 ? text : StudioText.List(flags.Select(f => AdvancedWords.Flag(enumName, f)));
		}

		/// <summary>A named value's own value in words: a number as it is, a formula in words (FormulaWords) or as written.</summary>
		private static string Number(OrderedJson value, IReadOnlyCollection<string> stats)
		{
			if (value.IsNumber)
			{
				return value.Number.ToString("0.##", CultureInfo.InvariantCulture);
			}
			string text = value.Text ?? "";
			return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number.ToString("0.##", CultureInfo.InvariantCulture) : FormulaWords.Of(text, stats) ?? text;
		}

		/// <summary>A line cut short with "…" past a length a block keeps on few lines.</summary>
		public static string Short(string text)
		{
			const int most = 64;
			return text == null || text.Length <= most ? text : text.Substring(0, most - 1) + "…";
		}

		/// <summary>A modifier's id in words, without its "modifier_" or "_modifier".</summary>
		public static string Status(string id)
		{
			string bare = id ?? "";
			bare = bare.StartsWith("modifier_") ? bare.Substring("modifier_".Length) : bare;
			bare = bare.EndsWith("_modifier") && bare.Length > "_modifier".Length ? bare.Substring(0, bare.Length - "_modifier".Length) : bare;
			return Lokr.Studio.Effects.LookNames.Words(bare);
		}

		/// <summary>The theme colour of a group of actions (a block's stripe and arms): hits and healing, statuses, moving, summons and shots, "for each" and repeats, flow, looks and sounds, a mod's C#, the rest muted.</summary>
		public static string ColorOf(ActionGroup? group)
		{
			switch (group)
			{
				case ActionGroup.Damage:
					return "area";
				case ActionGroup.Statuses:
					return "slotStatus";
				case ActionGroup.Movement:
					return "slotAction";
				case ActionGroup.Spawning:
					return "ok";
				case ActionGroup.Targets:
					return "target";
				case ActionGroup.Flow:
					return "pulse";
				case ActionGroup.Look:
					return "slotLook";
				case ActionGroup.Mods:
					return "codeName";
				default:
					return "muted";
			}
		}

		/// <summary>The theme colour of a palette group's heading (its blocks' own colour, the rest muted).</summary>
		public static string PaletteColor(PaletteKind kind)
		{
			switch (kind)
			{
				case PaletteKind.Hits:
					return "area";
				case PaletteKind.Statuses:
					return "slotStatus";
				case PaletteKind.Moving:
					return "slotAction";
				case PaletteKind.Shots:
				case PaletteKind.Summons:
					return "ok";
				case PaletteKind.Flow:
					return "pulse";
				case PaletteKind.Looks:
					return "slotLook";
				case PaletteKind.CSharp:
					return "codeName";
				default:
					return "muted";
			}
		}

		/// <summary>A block's face: the theme's card colour with some of its group's colour in it (light words read on it).</summary>
		public static Color Face(string color, float share = 0.3f)
		{
			StudioTheme theme = StudioTheme.Current;
			return Color.Lerp(theme.ColorOf("card"), theme.ColorOf(color), share);
		}
	}
}
