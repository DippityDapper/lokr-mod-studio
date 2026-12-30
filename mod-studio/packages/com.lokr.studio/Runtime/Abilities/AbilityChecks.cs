using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio.Abilities
{
	/// <summary>How bad a problem is: an error (it won't work as meant) or a warning (it works, but likely not as wanted).</summary>
	public enum ProblemLevel
	{
		Error,
		Warning
	}

	/// <summary>A problem found in an ability, as a code with values (never words: Text words it in the language in use), the slot it is about (null: the whole ability) and its clause (0 the main one).</summary>
	public sealed class AbilityProblem
	{
		/// <summary>A problem.</summary>
		public AbilityProblem(string code, ProblemLevel level, SlotField? field, int clause, params (string name, string value)[] values)
		{
			Code = code;
			Level = level;
			Field = field;
			Clause = clause;
			Values = values ?? new (string, string)[0];
		}

		/// <summary>Its code (AbilityChecks.ZeroDamageHit, ...).</summary>
		public string Code { get; }

		/// <summary>How bad it is.</summary>
		public ProblemLevel Level { get; }

		/// <summary>The slot it is about, or null for the whole ability.</summary>
		public SlotField? Field { get; }

		/// <summary>The clause it is about (0 the main one, 1 to 3 the following effects).</summary>
		public int Clause { get; }

		/// <summary>Its values by name.</summary>
		public IReadOnlyList<(string name, string value)> Values { get; }

		/// <summary>The ability's JSON with the problem fixed by one change (an advanced check's own fix), or null.</summary>
		public Func<OrderedJson, OrderedJson> Fixed { get; set; }

		/// <summary>One of its values, or null.</summary>
		public string Value(string name)
		{
			foreach ((string n, string v) in Values)
			{
				if (n == name)
				{
					return v;
				}
			}
			return null;
		}

		/// <summary>It in words, lower case without a full stop (AbilityWords.Problem).</summary>
		public string Text(Func<string, string> animationName = null)
		{
			return AbilityWords.Problem(this, animationName);
		}

		/// <summary>"code clause field values", for logs and tests.</summary>
		public override string ToString()
		{
			return Code + " " + Clause + " " + Field + " " + string.Join(" ", Values.Select(v => v.name + "=" + v.value));
		}
	}

	/// <summary>An ability's checks, as problem codes: a hit that does no damage (0, or a formula the game reads as 0: %name for an expression, an expression a projectile's hit reads without its Params passing it), nothing ever in its reach, an animation its user's body lacks (given the body's animations: what plays instead), a strong ability with no cooldown, no icon, a formula in its JSON the game can't read (or reads only part of), a unit read from %TARGET where the cast is aimed at a hex (the game fails that action), and two values of one name (the game uses the last).</summary>
	public static class AbilityChecks
	{
		/// <summary>A hit that does no damage.</summary>
		public const string ZeroDamageHit = "zero_damage_hit";

		/// <summary>Nothing is ever in its reach.</summary>
		public const string OutOfReach = "out_of_reach";

		/// <summary>Its animation is one its user's body lacks.</summary>
		public const string AnimationMissing = "animation_missing";

		/// <summary>A strong ability with no cooldown.</summary>
		public const string NoCooldown = "no_cooldown";

		/// <summary>No icon.</summary>
		public const string NoIcon = "no_icon";

		/// <summary>A formula the game can't read, or reads only part of (Values: fault, about, at, word, closest, formula, action, param: as the advanced checks say it).</summary>
		public const string BadFormula = "bad_formula";

		/// <summary>Two values of one name: the game reads them in order, so only the last counts (Values: name, used).</summary>
		public const string SameName = "same_name";

		/// <summary>A unit read from %TARGET in a cast of an ability aimed at a hex, where %TARGET is a place: the game fails that action (Values: call, value, instead, action, param: as the advanced checks say it).</summary>
		public const string PointAsUnit = "point_as_unit";

		/// <summary>A formula reading a stat no unit of the game has, so the game reads 0 (Values: stat, call, closest: the closest stat names, comma separated; fix: the one a fix writes, else ""; action, param, value: where, as BadFormula's).</summary>
		public const string UnknownStat = "unknown_stat";

		/// <summary>A ZeroDamageHit's "why": an expression read as %name.</summary>
		public const string WhyFormula = "formula";

		/// <summary>A ZeroDamageHit's "why": an expression a projectile's hit reads without its Params passing it.</summary>
		public const string WhyProjectile = "projectile";

		private static readonly string[] ProjectileEvents = { "OnProjectileHitUnit", "OnProjectileMissedUnit", "OnProjectileDestinationReached" };

		private static readonly HashSet<StatusKind> Disabling = new HashSet<StatusKind> { StatusKind.Stun, StatusKind.Sleep, StatusKind.Freeze, StatusKind.Root };

		/// <summary>An ability's problems: bodyAnimations, when given, are the animations its user's body has; attackDamage, when given, its user's Damage (an amount below it that comes to 0 or less, even at its most, is then a hit for nothing); stats the stat names a unit can have (null: the game's own).</summary>
		public static List<AbilityProblem> Of(AbilityDraft draft, IReadOnlyCollection<string> bodyAnimations = null, int? attackDamage = null, IReadOnlyCollection<string> stats = null)
		{
			List<AbilityProblem> problems = new List<AbilityProblem>();
			if (draft.IsAdvanced)
			{
				problems.AddRange(Formulas(draft.Original));
			}
			else
			{
				Damage(draft, attackDamage, problems);
				Reach(draft, problems);
				if (draft.Cooldown <= 0 && Strong(draft))
				{
					problems.Add(new AbilityProblem(NoCooldown, ProblemLevel.Warning, null, 0));
				}
			}
			if (draft.IsAdvanced && draft.Cooldown <= 0 && (draft.Original["AbilityBehavior"]?.Text ?? "").Contains("AOE"))
			{
				problems.Add(new AbilityProblem(NoCooldown, ProblemLevel.Warning, null, 0));
			}
			if (bodyAnimations != null)
			{
				Animation(draft, bodyAnimations, problems);
			}
			problems.AddRange(Readable(draft.IsAdvanced ? draft.Original : AbilityJson.Write(draft), stats));
			if (string.IsNullOrEmpty(draft.Icon) && string.IsNullOrEmpty(draft.Original?["InheritsFrom"]?.Text))
			{
				problems.Add(new AbilityProblem(NoIcon, ProblemLevel.Warning, null, 0));
			}
			return problems;
		}

		/// <summary>What the game's reading of an ability's JSON would trip on, as the advanced checks find it: each formula it can't read or reads only part of (a maths word inside a value's name isn't one: the game reads it whole), each unit read from %TARGET where it is a hex's place, each stat read that no unit has (stats: the names a unit can have; null: the game's own), and each value named like a later one.</summary>
		public static List<AbilityProblem> Readable(OrderedJson ability, IReadOnlyCollection<string> stats = null)
		{
			List<AbilityProblem> problems = new List<AbilityProblem>();
			if (ability == null || !ability.IsObject)
			{
				return problems;
			}
			foreach (AdvancedProblem found in AdvancedChecks.Of(ability, stats: stats))
			{
				if (found.Code == AdvancedChecks.BadExpression && found.Value("fault") != ExpressionCheck.MathsWord)
				{
					string param = found.Path.LastKey ?? "";
					bool value = found.Path.Depth > 0 && (found.Path.Steps[0] as string) == AdvancedFormat.ValuesField;
					string action = !value && found.Path.Depth > 1 ? found.Path.Parent.LastKey ?? "" : "";
					problems.Add(new AbilityProblem(BadFormula, found.Level, null, 0, ("fault", found.Value("fault")), ("about", found.Value("about")), ("at", found.Value("at")), ("word", found.Value("word")), ("closest", found.Value("closest")), ("formula", found.Value("formula")), ("action", action), ("param", param), ("value", value ? param : "")));
				}
				else if (found.Code == AdvancedChecks.SameName)
				{
					problems.Add(new AbilityProblem(SameName, ProblemLevel.Warning, null, 0, ("name", found.Value("name")), ("used", found.Value("used"))));
				}
				else if (found.Code == AdvancedChecks.PointAsUnit)
				{
					string param = found.Path.LastKey ?? "";
					string action = found.Path.Depth > 1 ? found.Path.Parent.LastKey ?? "" : "";
					problems.Add(new AbilityProblem(PointAsUnit, ProblemLevel.Error, null, 0, ("call", found.Value("call")), ("value", found.Value("value")), ("instead", found.Value("instead")), ("action", action), ("param", param)));
				}
				else if (found.Code == AdvancedChecks.UnknownStat)
				{
					string param = found.Path.LastKey ?? "";
					bool value = found.Path.Depth > 0 && (found.Path.Steps[0] as string) == AdvancedFormat.ValuesField;
					string action = !value && found.Path.Depth > 1 ? found.Path.Parent.LastKey ?? "" : "";
					problems.Add(new AbilityProblem(UnknownStat, found.Level, null, 0, ("stat", found.Value("stat")), ("call", found.Value("call")), ("closest", found.Value("closest")), ("fix", found.Value("fix")), ("action", action), ("param", param), ("value", value ? param : "")) { Fixed = found.Fixed });
				}
			}
			return problems;
		}

		/// <summary>What a body plays for an animation it lacks, as the game's views fall back: a cast plays Attack, Run plays Walk, anything else Stand; null when the body has none of these either.</summary>
		public static string FallbackOf(string animation, IReadOnlyCollection<string> bodyAnimations)
		{
			if (bodyAnimations.Contains(animation))
			{
				return animation;
			}
			string wanted = animation != null && animation.StartsWith("SpellCast", StringComparison.Ordinal) ? "Attack" : animation == "Run" ? "Walk" : "Stand";
			if (bodyAnimations.Contains(wanted))
			{
				return wanted;
			}
			return bodyAnimations.Contains("Stand") ? "Stand" : null;
		}

		/// <summary>Whether an ability is strong enough to need a cooldown: an area, a status that takes turns away (stun, sleep, freeze, roots), a heal, something more after its first effect, or two or more over its user's Damage.</summary>
		public static bool Strong(AbilityDraft draft)
		{
			if (draft.Form == AbilityForm.Area || draft.Form == AbilityForm.Around || draft.Form == AbilityForm.From || draft.Kind == AbilityKind.Heal || draft.Kind == AbilityKind.Dash || draft.Then.Count > 0)
			{
				return true;
			}
			return draft.Effects.Any(e => e.What == EffectKind.Status && e.StatusId == null && Disabling.Contains(e.Status) || (e.What == EffectKind.Damage || e.What == EffectKind.Heal) && e.Amount.FromAttack && e.Amount.Value >= 2);
		}

		private static void Damage(AbilityDraft draft, int? attackDamage, List<AbilityProblem> problems)
		{
			int clause = draft.Main != null ? 0 : 1;
			foreach (AbilityEffect effect in draft.Effects)
			{
				if (effect.What == EffectKind.Damage && !effect.Amount.IsFormula && (!effect.Amount.FromAttack && effect.Amount.Most <= 0 || effect.Amount.FromAttack && attackDamage.HasValue && attackDamage.Value + effect.Amount.Most <= 0))
				{
					problems.Add(new AbilityProblem(ZeroDamageHit, ProblemLevel.Error, SlotField.Amount, clause));
				}
				clause++;
			}
		}

		private static void Reach(AbilityDraft draft, List<AbilityProblem> problems)
		{
			AbilityForm form = draft.Form;
			if (form == AbilityForm.One || form == AbilityForm.Area || form == AbilityForm.Hex)
			{
				if (draft.Reach.Kind == ReachKind.Itself || draft.Reach.Kind == ReachKind.Hexes && draft.Reach.Hexes < 1)
				{
					problems.Add(new AbilityProblem(OutOfReach, ProblemLevel.Error, SlotField.Reach, 0));
				}
				else if (draft.MinReach > 0 && (draft.Reach.Kind == ReachKind.Hexes && draft.MinReach > draft.Reach.Hexes || draft.Reach.Kind == ReachKind.Adjacent && draft.MinReach > 1))
				{
					string most = draft.Reach.Kind == ReachKind.Hexes ? draft.Reach.Hexes.ToString() : "1";
					problems.Add(new AbilityProblem(OutOfReach, ProblemLevel.Error, SlotField.Reach, 0, ("least", draft.MinReach.ToString()), ("most", most)));
				}
			}
			if (draft.Area.Shape != AreaShape.None && draft.Area.Size < 1 && draft.Area.Shape != AreaShape.Circle)
			{
				problems.Add(new AbilityProblem(OutOfReach, ProblemLevel.Error, SlotField.Area, 0));
			}
		}

		private static void Animation(AbilityDraft draft, IReadOnlyCollection<string> body, List<AbilityProblem> problems)
		{
			string animation = string.IsNullOrEmpty(draft.Animation) ? "Attack" : draft.Animation;
			if (body.Contains(animation))
			{
				return;
			}
			string fallback = FallbackOf(animation, body);
			problems.Add(new AbilityProblem(AnimationMissing, fallback == null ? ProblemLevel.Error : ProblemLevel.Warning, null, 0, ("animation", animation), ("fallback", fallback ?? "")));
		}

		/// <summary>The hits and heals of an ability's JSON that read 0 from a formula: an expression read as %name, or one a projectile's event reads that no projectile passes in its Params; and literal 0 damage.</summary>
		public static List<AbilityProblem> Formulas(OrderedJson ability)
		{
			List<AbilityProblem> problems = new List<AbilityProblem>();
			if (ability == null || !ability.IsObject)
			{
				return problems;
			}
			Dictionary<string, (string type, OrderedJson value)> specials = AbilityJson.Specials(ability);
			HashSet<string> expressions = new HashSet<string>(specials.Where(s => s.Value.type == "FIELD_EXPRESSION").Select(s => s.Key));
			HashSet<string> passed = new HashSet<string>();
			Walk(ability, (name, parameters, inProjectile) =>
			{
				if (name == "TrackingProjectile")
				{
					foreach (KeyValuePair<string, OrderedJson> param in parameters["Params"]?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>())
					{
						passed.Add(param.Key);
					}
				}
			}, false);
			HashSet<string> said = new HashSet<string>();
			Walk(ability, (name, parameters, inProjectile) =>
			{
				OrderedJson amount = name == "AddDamage" ? parameters["Damage"] : name == "Heal" ? parameters["HealAmount"] : null;
				if (amount == null)
				{
					return;
				}
				if (amount.IsNumber && amount.Number <= 0 && name == "AddDamage")
				{
					problems.Add(new AbilityProblem(ZeroDamageHit, ProblemLevel.Error, SlotField.Amount, 0));
					return;
				}
				string text = amount.Text ?? "";
				foreach (Match plain in Regex.Matches(text, "(?<!expr\\(\\s*)%([A-Za-z_][A-Za-z0-9_]*)"))
				{
					string value = plain.Groups[1].Value;
					if (expressions.Contains(value) && !(inProjectile && passed.Contains(value)) && said.Add(WhyFormula + value))
					{
						problems.Add(new AbilityProblem(ZeroDamageHit, ProblemLevel.Error, SlotField.Amount, 0, ("why", WhyFormula), ("value", value)));
					}
				}
				if (inProjectile)
				{
					foreach (Match wrapped in Regex.Matches(text, "expr\\(\\s*%([A-Za-z_][A-Za-z0-9_]*)\\s*\\)"))
					{
						string value = wrapped.Groups[1].Value;
						if (expressions.Contains(value) && !passed.Contains(value) && said.Add(WhyProjectile + value))
						{
							problems.Add(new AbilityProblem(ZeroDamageHit, ProblemLevel.Error, SlotField.Amount, 0, ("why", WhyProjectile), ("value", value)));
						}
					}
				}
			}, false);
			return problems;
		}

		/// <summary>Calls visit for every action in an ability's events and their nested action lists (name, parameters, whether it is inside a projectile's event), its modifiers' too.</summary>
		private static void Walk(OrderedJson node, Action<string, OrderedJson, bool> visit, bool inProjectile)
		{
			if (node == null)
			{
				return;
			}
			if (node.IsArray)
			{
				foreach (OrderedJson item in node.Items)
				{
					if (item.IsObject && item.Members.Count == 1 && item.Members[0].Value.IsObject)
					{
						visit(item.Members[0].Key, item.Members[0].Value, inProjectile);
					}
					Walk(item, visit, inProjectile);
				}
				return;
			}
			if (node.IsObject)
			{
				foreach (KeyValuePair<string, OrderedJson> member in node.Members)
				{
					if (member.Key == "AbilitySpecial" || member.Key == "AIConfigB" || member.Key.StartsWith(AbilityJson.BrainPrefix, StringComparison.Ordinal))
					{
						continue;
					}
					Walk(member.Value, visit, inProjectile || ProjectileEvents.Contains(member.Key));
				}
			}
		}
	}
}
