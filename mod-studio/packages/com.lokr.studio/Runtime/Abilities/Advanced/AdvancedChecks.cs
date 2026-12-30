using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>A problem the advanced checks found, as a code with values (never words: the screens word it), how bad it is, where it is (the field, action or parameter it sits next to) and the change one click makes to fix it (null: none), with that fix's code.</summary>
	public sealed class AdvancedProblem
	{
		/// <summary>Its code (AdvancedChecks' constants).</summary>
		public string Code;

		/// <summary>How bad it is.</summary>
		public ProblemLevel Level;

		/// <summary>Where it is.</summary>
		public JsonPath Path;

		/// <summary>Its values by name.</summary>
		public List<(string name, string value)> Values = new List<(string, string)>();

		/// <summary>The ability fixed, or null when no one change fixes it.</summary>
		public Func<OrderedJson, OrderedJson> Fixed;

		/// <summary>The fix's code (what the button says), or null.</summary>
		public string Fix;

		/// <summary>One of its values, or "".</summary>
		public string Value(string name)
		{
			foreach ((string n, string v) in Values)
			{
				if (n == name)
				{
					return v;
				}
			}
			return "";
		}

		/// <summary>"code path values", for logs and tests.</summary>
		public override string ToString()
		{
			return Code + " " + Level + " at " + Path + " " + string.Join(" ", Values.Select(v => v.name + "=" + v.value));
		}
	}

	/// <summary>The advanced checks of an ability's JSON, as the game's parser would find it (AdvancedFormat): fields it doesn't read or needs and lacks (its behaviour's, an area's; a parent's fields count), flag values it hasn't, events it hasn't or never sends, actions it hasn't, parameters an action needs and lacks or doesn't read, lists that aren't lists, expressions it can't read, values (AbilitySpecial) of the wrong kind, a formula read as %name (the game reads 0: write expr(%name)), a formula a projectile's event reads that the projectile isn't given, names nothing makes visible there, modifiers no ability defines, a modifier's icon without its priority, CallFunction naming no C# action, a unit read from %TARGET where a cast aimed at a hex makes it a place; each placed at the field, action or parameter, many with a one-click fix.</summary>
	public static class AdvancedChecks
	{
		/// <summary>A field the game doesn't read.</summary>
		public const string UnknownField = "unknown_field";

		/// <summary>A field the game needs (for this behaviour) and the ability lacks.</summary>
		public const string MissingField = "missing_field";

		/// <summary>An area field on an ability with no area (AOE): the game doesn't read it.</summary>
		public const string NoArea = "no_area";

		/// <summary>A flag or enum value the game hasn't.</summary>
		public const string BadFlag = "bad_flag";

		/// <summary>Several values where the game takes one.</summary>
		public const string OneValue = "one_value";

		/// <summary>An event the game hasn't (the ability won't load).</summary>
		public const string UnknownEvent = "unknown_event";

		/// <summary>An event the game never sends (its actions never run).</summary>
		public const string NeverSent = "never_sent";

		/// <summary>An action the game hasn't.</summary>
		public const string UnknownAction = "unknown_action";

		/// <summary>A list item that isn't one action ({"Name": {...}}).</summary>
		public const string BadItem = "bad_item";

		/// <summary>A parameter an action needs and lacks.</summary>
		public const string MissingParam = "missing_param";

		/// <summary>A parameter an action doesn't read.</summary>
		public const string UnknownParam = "unknown_param";

		/// <summary>A list of actions (or events, or values passed) that isn't one.</summary>
		public const string NotAList = "not_a_list";

		/// <summary>An expression the game can't read (Values: fault, about).</summary>
		public const string BadExpression = "bad_expression";

		/// <summary>A formula value read as %name (the game reads 0).</summary>
		public const string ReadsZero = "reads_zero";

		/// <summary>A formula value a projectile's event reads that its projectile isn't given (the game reads 0).</summary>
		public const string NotPassed = "not_passed";

		/// <summary>A %name nothing makes visible where it is read.</summary>
		public const string UnknownName = "unknown_name";

		/// <summary>A value of a type the game hasn't.</summary>
		public const string BadValueType = "bad_value_type";

		/// <summary>A value that isn't the number its type says (or a whole number for FIELD_INTEGER).</summary>
		public const string NotANumber = "not_a_number";

		/// <summary>A values entry holding no value or more than one.</summary>
		public const string BadValueEntry = "bad_value_entry";

		/// <summary>A modifier no ability defines.</summary>
		public const string UnknownModifier = "unknown_modifier";

		/// <summary>A modifier with an icon and no icon priority (the game refuses it).</summary>
		public const string IconPriority = "icon_priority";

		/// <summary>CallFunction naming no C# action type.</summary>
		public const string UnknownFunction = "unknown_function";

		/// <summary>A value passed in Params without its type or value, or of a type the game hasn't.</summary>
		public const string BadPassed = "bad_passed";

		/// <summary>An ability JSON that isn't an object.</summary>
		public const string NotAnObject = "not_an_object";

		/// <summary>An action that needs one of a few parameters and has none (the game's parser refuses it).</summary>
		public const string NeedsOneOf = "needs_one_of";

		/// <summary>A hit's tag the game hasn't (the game's parser refuses it; a mod's own tag is added with AddHitTag).</summary>
		public const string BadHitTag = "bad_hit_tag";

		/// <summary>A move action or RunThisSkillAI naming a brain the ability hasn't (AIBrain&lt;name&gt;): the game stops with "Could not load brain" when its AI thinks.</summary>
		public const string UnknownBrain = "unknown_brain";

		/// <summary>A value named like a later one: the game reads every value in order, so only the last of that name counts (Values: name, used: the last one's value).</summary>
		public const string SameName = "same_name";

		/// <summary>A value whose name has a maths word inside it (Values: name, word, safe): the game reads %name whole but writes an error in its log each time it loads the ability.</summary>
		public const string MathsName = "maths_name";

		/// <summary>A formula reading a unit from %TARGET in a cast of an ability aimed at a hex, where %TARGET is the hex's place: the game fails the action holding it (an InvalidCastException in its log) and its effect never happens (Values: call: the function call, value: the formula value it is in, read with expr(%name), else "", instead: the unit hit when the fix reads it, else "").</summary>
		public const string PointAsUnit = "point_as_unit";

		/// <summary>A formula reading a stat no unit of the game has, stat(unit, #name): the game reads 0 for it without a word (Values: stat, call: the stat call, closest: the stat names closest to it, comma separated, best first; with a fix to the first when it is the only one that close).</summary>
		public const string UnknownStat = "unknown_stat";

		/// <summary>expr(%name) of a value that is a number, not a formula (a FIELD_FLOAT value, or one passed to a projectile or modifier as a number): the game's expr() can't read a number as a formula and stops the action with an InvalidCastException (AbilityCastRange: as the ability is picked); with a fix writing %name (Values: value).</summary>
		public const string ExprOfNumber = "expr_of_number";

		/// <summary>A text setting written as a colour with # before a digit ("#4a3c78"): the game reads text starting with # as a formula's name, which can't start with a digit, so it can't read it and the setting falls back (a C# action's colour turns near black); with a fix writing it without the # (Values: value, bare).</summary>
		public const string HashColour = "hash_colour";

		private static readonly Regex HashColourText = new Regex("^#[0-9][0-9A-Fa-f]{5}([0-9A-Fa-f]{2})?$");

		/// <summary>The game's formula functions that take a unit as their first input and cast what they are given to one.</summary>
		public static readonly IReadOnlyList<string> UnitFunctions = new[] { "stat", "unitPosition", "unitHex", "unitHexSide", "unitFacing", "unitIsFlipped", "unitContext", "unitConfigString", "hitChanceCalc", "hasModifier", "hasModifierByTag", "isOnState", "numberOfUnitsAffected", "matchesCinematicId" };

		/// <summary>The ability events whose %TARGET is what the cast was aimed at (a unit, or for an ability aimed at hexes the hex's place).</summary>
		public static readonly IReadOnlyList<string> CastEvents = new[] { "OnAbilityStart", "OnAbilityAction", "OnAbilityCustomEvent", "OnCustomTargeting" };

		/// <summary>A unit function given %TARGET (group 1: the function and its bracket, group 2: the function's name).</summary>
		private static readonly Regex UnitFromTarget = new Regex("(?<![A-Za-z0-9_])((" + string.Join("|", UnitFunctions) + ")\\s*\\(\\s*)%TARGET(?![A-Za-z0-9_])");

		/// <summary>The actions that need at least one of these parameters, as the game's parser checks them.</summary>
		public static readonly IReadOnlyDictionary<string, string[]> OneOf = new Dictionary<string, string[]>
		{
			["LookAt"] = new[] { "LookAt", "IsFlipped" },
			["UnitRaiseMessage"] = new[] { "Text", "Icon" },
			["Hit"] = new[] { "InitActions", "Actions", "AlwaysActions" },
			["QueueHit"] = new[] { "InitActions", "Actions", "AlwaysActions" }
		};

		/// <summary>The tags a hit's Tags may hold (reconstructed-project/docs/modding/ability-unit-json.md, "A hit's tags").</summary>
		public static readonly IReadOnlyList<string> HitTags = new[] { "MELEE", "TARGETED", "PROJECTILE", "MAGICAL", "AOE", "MODIFIER", "ENVIRONMENTAL", "RAY", "REFLECTED", "INTERNAL", "FREEZEDAMAGE", "BURNDAMAGE", "CANTBEBLOCKED", "CANTBEDODGED", "CANTBESHIELDED", "GLARE_SUPER_RAY", "GLARE_TOWER_OR_CRYSTAL", "HEX_BLAST_FIRST_TIME" };

		/// <summary>The parameters whose expressions are an amount of damage or healing (a formula read as 0 there is an error, not a warning).</summary>
		private static readonly HashSet<string> Amounts = new HashSet<string> { "AddDamage.Damage", "Damage.Damage", "Heal.HealAmount", "GiveArmor.ArmorAmount", "RemoveHealth.HealthToRemove" };

		/// <summary>An ability's problems, worst first: modifiers lists the modifier ids defined elsewhere (the game's and the mod's other abilities; null: none known), parent finds the JSON of an ability it may inherit (null: the game's own only), usage the game's names and parents, stats the stat names a unit can have (null: the game's own, GameStats.Game; the stats the ability itself sets count too).</summary>
		public static List<AdvancedProblem> Of(OrderedJson ability, ICollection<string> modifiers = null, Func<string, OrderedJson> parent = null, GameAbilityUsage usage = null, AdvancedFormat format = null, IReadOnlyCollection<string> stats = null)
		{
			format = format ?? AdvancedFormat.Current;
			List<AdvancedProblem> problems = new List<AdvancedProblem>();
			if (ability == null || !ability.IsObject)
			{
				problems.Add(new AdvancedProblem { Code = NotAnObject, Level = ProblemLevel.Error, Path = JsonPath.Root });
				return problems;
			}
			OrderedJson resolved = usage != null ? usage.Resolved(ability, parent) : ability;
			Fields(ability, resolved, format, problems);
			Values(ability, problems);
			Events(ability, JsonPath.Root, format.AbilityEvents, AdvancedFormat.AbilityNeverSent, problems);
			OrderedJson own = ability[AdvancedFormat.ModifiersField];
			if (own != null && own.IsObject)
			{
				foreach (KeyValuePair<string, OrderedJson> modifier in own.Members.Where(m => m.Value.IsObject))
				{
					Modifier(modifier.Key, modifier.Value, JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(modifier.Key), format, problems);
				}
			}
			HashSet<string> defined = new HashSet<string>(modifiers ?? Array.Empty<string>(), StringComparer.Ordinal);
			defined.UnionWith((resolved[AdvancedFormat.ModifiersField]?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>()).Select(m => m.Key));
			if (usage != null)
			{
				defined.UnionWith(usage.Modifiers);
			}
			HashSet<string> statNames = new HashSet<string>(stats ?? GameStats.Game, StringComparer.Ordinal);
			statNames.UnionWith(GameStats.Named(resolved, false));
			Actions actions = new Actions(resolved, ability, format, usage, modifiers != null || usage != null ? defined : null, problems, statNames);
			AdvancedWalk.Walk(ability, actions, format);
			return problems.OrderBy(p => p.Level == ProblemLevel.Error ? 0 : 1).ToList();
		}

		/// <summary>The problems at a path (or under it, with within).</summary>
		public static IEnumerable<AdvancedProblem> At(IEnumerable<AdvancedProblem> problems, JsonPath path, bool within = false)
		{
			return problems.Where(p => within ? p.Path.Within(path) : p.Path.Equals(path));
		}

		/// <summary>The value written for a field or parameter when a fix adds it, or the usual value for an action's parameter (the kit's: %TARGET for who, 1 for an amount, ...).</summary>
		public static string Usual(string action, ParamSpec spec)
		{
			switch (spec.Name)
			{
				case "AbilityBehavior":
					return "UNIT_TARGET";
				case "AbilityTeamFilter":
				case "AbilityAOETeamFilter":
					return "TEAM_ENEMY";
				case "AbilityCastRange":
				case "AbilityAOERange":
				case "AbilityAOEWidth":
					return "1";
				case "AbilityAOEKind":
					return "RANGE_CIRCLE";
				case "AbilityCooldown":
					return "0";
				case "AbilityAPCost":
					return "1";
				case "AnimationID":
					return "Attack";
				case "IconPriority":
					return "1";
			}
			return ActionMaker.Placeholder(action, spec);
		}

		/// <summary>The settings the game needs an ability (its fields resolved from its parent) to have, by its behaviour: how it is used, then for one that is used who it is used on (unless on a hex), its reach (unless on itself), an area's kind, size and width (a circle's none), its cooldown, cost and animation.</summary>
		public static List<string> NeededFields(OrderedJson resolved)
		{
			HashSet<string> flags = FlagSet(resolved["AbilityBehavior"]?.Text);
			bool passive = flags.Contains("PASSIVE");
			bool area = flags.Contains("AOE");
			List<string> needed = new List<string> { "AbilityBehavior" };
			if (!passive)
			{
				if (!flags.Contains("POINT_TARGET"))
				{
					needed.Add("AbilityTeamFilter");
				}
				if (!flags.Contains("SELF_TARGET"))
				{
					needed.Add("AbilityCastRange");
				}
				if (area)
				{
					needed.Add("AbilityAOERange");
					needed.Add("AbilityAOEKind");
					if ((resolved["AbilityAOEKind"]?.Text ?? "RANGE_CIRCLE").Trim() != "RANGE_CIRCLE")
					{
						needed.Add("AbilityAOEWidth");
					}
				}
				needed.Add("AbilityCooldown");
				needed.Add("AbilityAPCost");
				needed.Add("AnimationID");
			}
			return needed;
		}

		private static void Fields(OrderedJson ability, OrderedJson resolved, AdvancedFormat format, List<AdvancedProblem> problems)
		{
			bool area = FlagSet(resolved["AbilityBehavior"]?.Text).Contains("AOE");
			foreach (KeyValuePair<string, OrderedJson> member in ability.Members)
			{
				string key = member.Key;
				JsonPath path = JsonPath.Root.Key(key);
				if (AdvancedFormat.IsEventName(key) || key == AdvancedFormat.ValuesField || key == AdvancedFormat.ModifiersField || key == AdvancedFormat.AiField || key.StartsWith(AdvancedFormat.BrainPrefix, StringComparison.Ordinal))
				{
					continue;
				}
				ParamSpec field = format.AbilityField(key);
				if (field == null)
				{
					problems.Add(new AdvancedProblem { Code = UnknownField, Level = ProblemLevel.Warning, Path = path, Values = { ("field", key) }, Fix = "remove", Fixed = a => AdvancedEdits.Remove(a, path) });
					continue;
				}
				if (!area && key.StartsWith("AbilityAOE", StringComparison.Ordinal))
				{
					problems.Add(new AdvancedProblem { Code = NoArea, Level = ProblemLevel.Warning, Path = path, Values = { ("field", key) } });
				}
				Value(field, null, member.Value, path, problems);
			}
			List<string> needed = NeededFields(resolved);
			foreach (string key in needed.Where(k => resolved[k] == null))
			{
				ParamSpec field = format.AbilityField(key);
				string usual = Usual(null, field);
				JsonPath path = JsonPath.Root.Key(key);
				problems.Add(new AdvancedProblem
				{
					Code = MissingField,
					Level = ProblemLevel.Error,
					Path = path,
					Values = { ("field", key), ("usual", usual) },
					Fix = "add",
					Fixed = a => AdvancedEdits.InsertMember(a, JsonPath.Root, Place(a, format, key), key, Written(field, usual))
				});
			}
		}

		/// <summary>Where a field goes among an ability's members: after the fields shown before it in the settings, else first.</summary>
		private static int Place(OrderedJson ability, AdvancedFormat format, string key)
		{
			List<string> order = format.AbilityFields.Select(f => f.field.Name).ToList();
			int mine = order.IndexOf(key);
			int at = 0;
			for (int i = 0; i < ability.Members.Count; i++)
			{
				int theirs = order.IndexOf(ability.Members[i].Key);
				if (theirs >= 0 && theirs < mine)
				{
					at = i + 1;
				}
			}
			return at;
		}

		/// <summary>A field's or parameter's value as JSON: a number as a number, anything else as text.</summary>
		public static OrderedJson Written(ParamSpec spec, string text)
		{
			string value = text ?? "";
			if ((spec == null || spec.Kind == ParamKind.Expression || spec.Kind == ParamKind.Number || spec.Kind == ParamKind.Switch) && Regex.IsMatch(value.Trim(), "^-?[0-9]+(\\.[0-9]+)?$"))
			{
				return OrderedJson.NumberText(value.Trim());
			}
			return OrderedJson.String(value);
		}

		/// <summary>The flags of a behaviour text, trimmed.</summary>
		public static HashSet<string> FlagSet(string text)
		{
			return new HashSet<string>((text ?? "").Split('|').Select(f => f.Trim()).Where(f => f.Length > 0), StringComparer.Ordinal);
		}

		/// <summary>Checks one value of a field or parameter for its kind: flags the game has (one where it takes one), a number, an expression it can read, a list, Params entries.</summary>
		private static void Value(ParamSpec spec, string action, OrderedJson value, JsonPath path, List<AdvancedProblem> problems)
		{
			switch (spec.Kind)
			{
				case ParamKind.Flags:
					if (!value.IsString)
					{
						break;
					}
					List<string> written = value.Text.Split('|').Select(f => f.Trim()).Where(f => f.Length > 0).ToList();
					foreach (string flag in written.Where(f => !spec.Values.Contains(f)))
					{
						string closest = ExpressionCheck.Closest(flag, spec.Values, 1).FirstOrDefault();
						AdvancedProblem bad = new AdvancedProblem { Code = BadFlag, Level = ProblemLevel.Error, Path = path, Values = { ("value", flag), ("closest", closest ?? "") } };
						if (closest != null)
						{
							string replaced = string.Join(" | ", written.Select(f => f == flag ? closest : f));
							bad.Fix = "closest";
							bad.Fixed = a => AdvancedEdits.Set(a, path, OrderedJson.String(replaced));
						}
						problems.Add(bad);
					}
					if (!spec.Combines && written.Count > 1)
					{
						problems.Add(new AdvancedProblem { Code = OneValue, Level = ProblemLevel.Warning, Path = path });
					}
					break;
				case ParamKind.Number:
				case ParamKind.Switch:
					if (!value.IsNumber && !(value.IsString && double.TryParse(value.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) && value.Kind != OrderedJson.Kinds.Bool)
					{
						problems.Add(new AdvancedProblem { Code = NotANumber, Level = ProblemLevel.Error, Path = path, Values = { ("value", AdvancedValues.Text(value)) } });
					}
					break;
				case ParamKind.Actions:
					List(value, path, problems);
					break;
				case ParamKind.Events:
				case ParamKind.Object:
				case ParamKind.StatTable:
				case ParamKind.StateTable:
					if (!value.IsObject)
					{
						problems.Add(new AdvancedProblem { Code = NotAList, Level = ProblemLevel.Error, Path = path });
					}
					break;
				case ParamKind.Params:
					if (!value.IsObject)
					{
						problems.Add(new AdvancedProblem { Code = NotAList, Level = ProblemLevel.Error, Path = path });
						break;
					}
					foreach (KeyValuePair<string, OrderedJson> passed in value.Members)
					{
						string type = passed.Value["type"]?.Text?.Trim();
						if (!passed.Value.IsObject || passed.Value["value"] == null || type == null || !new[] { "FIELD_FLOAT", "FIELD_INTEGER", "FIELD_EXPRESSION", "FIELD_OBJECT" }.Contains(type))
						{
							problems.Add(new AdvancedProblem { Code = BadPassed, Level = ProblemLevel.Error, Path = path.Key(passed.Key), Values = { ("name", passed.Key) } });
						}
					}
					break;
			}
		}

		private static void Values(OrderedJson ability, List<AdvancedProblem> problems)
		{
			OrderedJson table = ability[AdvancedFormat.ValuesField];
			if (table == null)
			{
				return;
			}
			JsonPath at = JsonPath.Root.Key(AdvancedFormat.ValuesField);
			if (!table.IsObject)
			{
				problems.Add(new AdvancedProblem { Code = NotAList, Level = ProblemLevel.Error, Path = at });
				return;
			}
			List<(string name, JsonPath entry, JsonPath value, string text)> named = new List<(string, JsonPath, JsonPath, string)>();
			foreach (KeyValuePair<string, OrderedJson> entry in table.Members)
			{
				JsonPath path = at.Key(entry.Key);
				List<KeyValuePair<string, OrderedJson>> held = entry.Value.IsObject ? entry.Value.Members.Where(m => m.Key != "var_type").ToList() : new List<KeyValuePair<string, OrderedJson>>();
				if (!entry.Value.IsObject || held.Count != 1)
				{
					problems.Add(new AdvancedProblem { Code = BadValueEntry, Level = ProblemLevel.Error, Path = path, Values = { ("entry", entry.Key), ("count", held.Count.ToString(CultureInfo.InvariantCulture)) } });
					continue;
				}
				string type = entry.Value["var_type"]?.Text?.Trim();
				JsonPath valuePath = path.Key(held[0].Key);
				named.Add((held[0].Key, path, valuePath, AdvancedValues.Text(held[0].Value)));
				if (!AdvancedFormat.ValueTypes.Contains(type))
				{
					problems.Add(new AdvancedProblem { Code = BadValueType, Level = ProblemLevel.Error, Path = valuePath, Values = { ("name", held[0].Key), ("type", type ?? "") } });
					continue;
				}
				string text = AdvancedValues.Text(held[0].Value);
				if (type == "FIELD_INTEGER" && !int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) || type == "FIELD_FLOAT" && !float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
				{
					problems.Add(new AdvancedProblem { Code = NotANumber, Level = ProblemLevel.Error, Path = valuePath, Values = { ("value", text), ("type", type) } });
				}
			}
			HashSet<string> names = new HashSet<string>(named.Select(n => n.name), StringComparer.Ordinal);
			for (int i = 0; i < named.Count; i++)
			{
				(string name, JsonPath entry, JsonPath value, string text) one = named[i];
				(string name, JsonPath entry, JsonPath value, string text) last = named.Last(n => n.name == one.name);
				if (!ReferenceEquals(last.value, one.value))
				{
					JsonPath unused = one.entry;
					problems.Add(new AdvancedProblem { Code = SameName, Level = ProblemLevel.Warning, Path = one.value, Values = { ("name", one.name), ("used", last.text), ("value", one.text) }, Fix = "remove_unused", Fixed = a => AdvancedEdits.Remove(a, unused) });
				}
				else if (AdvancedValues.IsName(one.name) && !ExpressionCheck.SafeName(one.name))
				{
					string made = AbilityJson.IsOldName(one.name) ? "hexes" + one.name.Substring("distance".Length) : ExpressionCheck.MadeSafe(one.name);
					string safe = made;
					for (int n = 2; names.Contains(safe); n++)
					{
						safe = made + "_" + n;
					}
					string old = one.name;
					string renamed = safe;
					problems.Add(new AdvancedProblem { Code = MathsName, Level = ProblemLevel.Warning, Path = one.value, Values = { ("name", one.name), ("word", ExpressionCheck.MathsWordIn(one.name) ?? ""), ("safe", safe) }, Fix = "rename", Fixed = a => AdvancedValues.Rename(a, old, renamed) });
				}
			}
		}

		private static void Events(OrderedJson owner, JsonPath at, IReadOnlyList<string> known, IReadOnlyDictionary<string, string> neverSent, List<AdvancedProblem> problems)
		{
			foreach (KeyValuePair<string, OrderedJson> member in owner.Members.Where(m => AdvancedFormat.IsEventName(m.Key)))
			{
				if (member.Key.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal))
				{
					continue;
				}
				JsonPath path = at.Key(member.Key);
				if (!known.Contains(member.Key))
				{
					string closest = ExpressionCheck.Closest(member.Key, known, 1).FirstOrDefault();
					AdvancedProblem unknown = new AdvancedProblem { Code = UnknownEvent, Level = ProblemLevel.Error, Path = path, Values = { ("event", member.Key), ("closest", closest ?? "") } };
					if (closest != null && owner[closest] == null)
					{
						unknown.Fix = "closest";
						unknown.Fixed = a => AdvancedEdits.Rename(a, path, closest);
					}
					problems.Add(unknown);
				}
				else if (neverSent.TryGetValue(member.Key, out string instead))
				{
					AdvancedProblem never = new AdvancedProblem { Code = NeverSent, Level = ProblemLevel.Warning, Path = path, Values = { ("event", member.Key), ("instead", instead ?? "") } };
					if (instead != null && owner[instead] == null && known.Contains(instead))
					{
						never.Fix = "instead";
						never.Fixed = a => AdvancedEdits.Rename(a, path, instead);
					}
					problems.Add(never);
				}
				List(member.Value, path, problems);
			}
		}

		/// <summary>Checks a list of actions is a list: an object is read by the game as one (its members the actions, an empty one nothing) but shown by the program as JSON, anything else stops the ability loading.</summary>
		private static void List(OrderedJson value, JsonPath path, List<AdvancedProblem> problems)
		{
			if (value.IsArray || value.IsObject && value.Members.Count == 0)
			{
				return;
			}
			problems.Add(new AdvancedProblem { Code = NotAList, Level = value.IsObject ? ProblemLevel.Warning : ProblemLevel.Error, Path = path });
		}

		private static void Modifier(string id, OrderedJson modifier, JsonPath at, AdvancedFormat format, List<AdvancedProblem> problems)
		{
			foreach (KeyValuePair<string, OrderedJson> member in modifier.Members)
			{
				JsonPath path = at.Key(member.Key);
				if (AdvancedFormat.IsEventName(member.Key))
				{
					continue;
				}
				ParamSpec field = format.ModifierField(member.Key);
				if (field == null)
				{
					problems.Add(new AdvancedProblem { Code = UnknownField, Level = ProblemLevel.Warning, Path = path, Values = { ("field", member.Key) }, Fix = "remove", Fixed = a => AdvancedEdits.Remove(a, path) });
					continue;
				}
				Value(field, null, member.Value, path, problems);
			}
			Events(modifier, at, format.ModifierEvents, AdvancedFormat.ModifierNeverSent, problems);
			if (modifier["Icon"] != null && modifier["IconPriority"] == null)
			{
				JsonPath icon = at.Key("Icon");
				problems.Add(new AdvancedProblem { Code = IconPriority, Level = ProblemLevel.Error, Path = icon, Values = { ("modifier", id) }, Fix = "add", Fixed = a => AdvancedEdits.InsertMember(a, at, (at.In(a)?.Members.ToList().FindIndex(m => m.Key == "Icon") ?? -1) + 1, "IconPriority", OrderedJson.NumberText("1")) });
			}
		}

		/// <summary>Checks each action and expression of an ability as the walk meets them.</summary>
		private sealed class Actions : IAbilityVisitor
		{
			private readonly OrderedJson ability;

			private readonly AdvancedFormat format;

			private readonly GameAbilityUsage usage;

			private readonly HashSet<string> modifiers;

			private readonly List<AdvancedProblem> problems;

			private readonly HashSet<string> wide;

			private readonly HashSet<string> projectile;

			private readonly HashSet<string> toModifiers;

			private readonly Dictionary<string, string> types;

			private readonly Dictionary<string, string> passedTypes;

			private readonly HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);

			private readonly bool pointTarget;

			private readonly Dictionary<string, (JsonPath path, string text)> formulas = new Dictionary<string, (JsonPath, string)>(StringComparer.Ordinal);

			private readonly HashSet<string> ownFormulas = new HashSet<string>(StringComparer.Ordinal);

			private readonly HashSet<string> readOutsideHits = new HashSet<string>(StringComparer.Ordinal);

			private readonly HashSet<string> stats;

			public Actions(OrderedJson ability, OrderedJson own, AdvancedFormat format, GameAbilityUsage usage, HashSet<string> modifiers, List<AdvancedProblem> problems, HashSet<string> stats)
			{
				this.ability = ability;
				this.stats = stats;
				pointTarget = FlagSet(ability["AbilityBehavior"]?.Text).Contains("POINT_TARGET");
				if (pointTarget)
				{
					foreach ((JsonPath path, string name, string type, OrderedJson value) in AdvancedValues.All(ability).Where(v => v.type == "FIELD_EXPRESSION" && v.value.IsString))
					{
						formulas[name] = (path, value.Text);
					}
					foreach ((JsonPath path, string name, string type, OrderedJson value) in AdvancedValues.All(own).Where(v => v.type == "FIELD_EXPRESSION" && v.value.IsString))
					{
						ownFormulas.Add(name);
						formulas[name] = (path, value.Text);
					}
					AdvancedWalk.Walk(own, new Readers(readOutsideHits), format);
				}
				this.format = format;
				this.usage = usage;
				this.modifiers = modifiers;
				this.problems = problems;
				wide = AdvancedScope.AbilityWide(ability);
				projectile = AdvancedScope.ToProjectile(ability);
				toModifiers = AdvancedScope.ToModifiers(ability);
				passedTypes = PassedTypes(ability);
				types = AdvancedValues.All(ability).GroupBy(v => v.name).ToDictionary(g => g.Key, g => g.Last().type, StringComparer.Ordinal);
			}

			public void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope)
			{
				bool off = name.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal);
				if (off)
				{
					return;
				}
				if (spec == null)
				{
					string closest = ExpressionCheck.Closest(name, format.Actions.Keys, 1).FirstOrDefault();
					AdvancedProblem unknown = new AdvancedProblem { Code = UnknownAction, Level = ProblemLevel.Error, Path = path, Values = { ("action", name), ("closest", closest ?? "") } };
					if (closest != null)
					{
						unknown.Fix = "closest";
						unknown.Fixed = a => AdvancedEdits.Rename(a, path, closest);
					}
					problems.Add(unknown);
					return;
				}
				if (!parameters.IsObject)
				{
					problems.Add(new AdvancedProblem { Code = BadItem, Level = ProblemLevel.Error, Path = path });
					return;
				}
				IReadOnlyList<ParamSpec> all = spec.Params;
				if (spec.Name == "CallFunction")
				{
					string type = parameters["Function"]?.Text;
					IReadOnlyList<ParamSpec> function = format.FunctionParams(type);
					if (function == null)
					{
						problems.Add(new AdvancedProblem { Code = UnknownFunction, Level = ProblemLevel.Error, Path = path.Key("Function"), Values = { ("type", type ?? "") } });
					}
					else
					{
						all = all.Concat(function).ToList();
					}
				}
				foreach (ParamSpec param in all.Where(p => p.Required && parameters[p.Name] == null))
				{
					string usual = Usual(spec.Name, param);
					ParamSpec missing = param;
					problems.Add(new AdvancedProblem
					{
						Code = MissingParam,
						Level = ProblemLevel.Error,
						Path = path.Key(param.Name),
						Values = { ("action", spec.Name), ("param", param.Name), ("usual", usual) },
						Fix = "add",
						Fixed = a => AdvancedEdits.Set(a, path.Key(missing.Name), ActionMaker.Value(missing, usual))
					});
				}
				foreach (KeyValuePair<string, OrderedJson> parameter in parameters.Members)
				{
					JsonPath at = path.Key(parameter.Key);
					ParamSpec param = all.FirstOrDefault(p => p.Name == parameter.Key);
					if (param == null)
					{
						if (spec.Name == "CallFunction" && format.FunctionParams(parameters["Function"]?.Text) == null)
						{
							continue;
						}
						problems.Add(new AdvancedProblem { Code = UnknownParam, Level = ProblemLevel.Warning, Path = at, Values = { ("action", spec.Name), ("param", parameter.Key) }, Fix = "remove", Fixed = a => AdvancedEdits.Remove(a, at) });
						continue;
					}
					Value(param, spec.Name, parameter.Value, at, problems);
				}
				if (OneOf.TryGetValue(spec.Name, out string[] oneOf) && oneOf.All(p => parameters[p] == null))
				{
					ParamSpec first = spec.Param(oneOf[0]);
					string usual = first != null ? ActionMaker.Placeholder(spec.Name, first) : "";
					problems.Add(new AdvancedProblem
					{
						Code = NeedsOneOf,
						Level = ProblemLevel.Error,
						Path = path,
						Values = { ("action", spec.Name), ("params", string.Join(", ", oneOf)), ("param", oneOf[0]), ("usual", usual) },
						Fix = first != null ? "add" : null,
						Fixed = first == null ? (Func<OrderedJson, OrderedJson>)null : a => AdvancedEdits.Set(a, path.Key(first.Name), ActionMaker.Value(first, usual))
					});
				}
				OrderedJson tags = (spec.Name == "Hit" || spec.Name == "QueueHit") ? parameters["Tags"] : null;
				if (tags != null && tags.IsString)
				{
					foreach (Match tag in Regex.Matches(tags.Text, "#([A-Za-z_][A-Za-z0-9_]*)"))
					{
						string written = tag.Groups[1].Value;
						if (HitTags.Contains(written))
						{
							continue;
						}
						string closest = ExpressionCheck.Closest(written, HitTags, 1).FirstOrDefault();
						AdvancedProblem bad = new AdvancedProblem { Code = BadHitTag, Level = ProblemLevel.Error, Path = path.Key("Tags"), Values = { ("tag", written), ("closest", closest ?? "") } };
						if (closest != null)
						{
							JsonPath at = path.Key("Tags");
							Regex pattern = new Regex("#" + Regex.Escape(written) + "(?![A-Za-z0-9_])");
							bad.Fix = "closest";
							bad.Fixed = a => AdvancedEdits.Set(a, at, Rewritten(at.In(a), tags.Text, pattern, "#" + closest));
						}
						problems.Add(bad);
					}
				}
				OrderedJson brainId = spec.Param(Ai.AiNamed.BrainParam) != null ? parameters[Ai.AiNamed.BrainParam] : null;
				string brain = brainId != null && brainId.IsString ? Ai.AiNamed.Named(brainId.Text) : null;
				if (brain != null && !Ai.AiNamed.Has(ability, brain) && !path.Steps.OfType<string>().Any(k => k.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal)))
				{
					problems.Add(new AdvancedProblem { Code = UnknownBrain, Level = ProblemLevel.Error, Path = path.Key(Ai.AiNamed.BrainParam), Values = { ("brain", brain), ("action", spec.Name) }, Fix = "add_brain", Fixed = a => Ai.AiNamed.Added(a, brain, Ai.AiNamed.Starting()) });
				}
				if ((spec.Name == "ApplyModifier" || spec.Name == "RemoveModifier") && modifiers != null)
				{
					OrderedJson modifier = parameters["ModifierName"];
					if (modifier != null && modifier.IsString && !ExpressionCheck.ReadAsExpression(modifier.Text) && !modifiers.Contains(modifier.Text.Trim()))
					{
						problems.Add(new AdvancedProblem { Code = UnknownModifier, Level = ProblemLevel.Warning, Path = path.Key("ModifierName"), Values = { ("modifier", modifier.Text.Trim()) } });
					}
				}
			}

			public void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope)
			{
				bool textKind = spec.Kind == ParamKind.Text;
				if (textKind && !ExpressionCheck.ReadAsExpression(text))
				{
					return;
				}
				if (textKind && HashColourText.IsMatch(text.Trim()))
				{
					string bare = text.Trim().Substring(1);
					Report(new AdvancedProblem { Code = HashColour, Level = ProblemLevel.Error, Path = path, Values = { ("value", text.Trim()), ("bare", bare) }, Fix = "bare", Fixed = a => AdvancedEdits.Set(a, path, OrderedJson.String(bare)) });
					return;
				}
				ExpressionFault? fault = ExpressionCheck.Check(text, format);
				if (fault.HasValue && fault.Value.Code == ExpressionCheck.MathsWord && types.ContainsKey(fault.Value.Value))
				{
					fault = null;
				}
				if (fault.HasValue)
				{
					string closest = fault.Value.Code == ExpressionCheck.Function ? ExpressionCheck.Closest(fault.Value.Value, format.Functions, 1).FirstOrDefault() ?? "" : "";
					AdvancedProblem bad = new AdvancedProblem { Code = BadExpression, Level = fault.Value.Fatal ? ProblemLevel.Error : ProblemLevel.Warning, Path = path, Values = { ("fault", fault.Value.Code), ("about", fault.Value.Value), ("closest", closest), ("at", fault.Value.At.ToString(CultureInfo.InvariantCulture)), ("detail", fault.Value.Detail ?? ""), ("word", fault.Value.Word ?? ""), ("formula", text) } };
					if (closest.Length > 0)
					{
						Regex call = new Regex("(?<![A-Za-z0-9_])" + Regex.Escape(fault.Value.Value) + "\\s*\\(");
						bad.Fix = "closest";
						bad.Fixed = a => AdvancedEdits.Set(a, path, Rewritten(path.In(a), text, call, closest + "("));
					}
					else if (fault.Value.Code == ExpressionCheck.Brackets && fault.Value.Value == "(")
					{
						int open = text.Count(c => c == '(') - text.Count(c => c == ')');
						bad.Values.Add(("brackets", new string(')', open)));
						bad.Fix = "close";
						bad.Fixed = a => AdvancedEdits.Set(a, path, AdvancedChecks.Written(spec, (path.In(a)?.Text ?? text) + new string(')', open)));
					}
					problems.Add(bad);
					return;
				}
				if (pointTarget && InCast(scope))
				{
					UnitFromPoint(path, text, scope);
				}
				UnknownStats(path, text);
				bool amount = action != null && Amounts.Contains(action + "." + spec.Name);
				HashSet<string> local = new HashSet<string>(scope.Names, StringComparer.Ordinal);
				if (scope.InProjectile)
				{
					local.UnionWith(projectile);
				}
				if (scope.Modifier != null)
				{
					local.UnionWith(toModifiers);
				}
				foreach (Match reference in AdvancedWalk.Reference.Matches(text))
				{
					string name = reference.Groups[2].Value;
					bool wrapped = reference.Groups[1].Success;
					bool passedHere = scope.InProjectile && projectile.Contains(name) || scope.Modifier != null && toModifiers.Contains(name);
					string passedType = passedHere && passedTypes.TryGetValue(name, out string given) ? given : null;
					string valueType = !passedHere && !scope.Names.Contains(name) && types.TryGetValue(name, out string own) ? own : null;
					string read = passedType ?? valueType;
					if (wrapped && read != null && read != "FIELD_EXPRESSION")
					{
						Regex unwrapped = new Regex("expr\\(\\s*%" + Regex.Escape(name) + "\\s*\\)");
						Report(new AdvancedProblem { Code = ExprOfNumber, Level = ProblemLevel.Error, Path = path, Values = { ("value", name) }, Fix = "unwrap", Fixed = a => AdvancedEdits.Set(a, path, Rewritten(path.In(a), text, unwrapped, "%" + name)) });
						continue;
					}
					if (local.Contains(name))
					{
						continue;
					}
					if (types.TryGetValue(name, out string type))
					{
						if (type == "FIELD_EXPRESSION" && !wrapped && spec.PassedAs != "FIELD_EXPRESSION" && spec.PassedAs != "FIELD_OBJECT")
						{
							Report(new AdvancedProblem { Code = ReadsZero, Level = amount ? ProblemLevel.Error : ProblemLevel.Warning, Path = path, Values = { ("value", name) }, Fix = "wrap", Fixed = a => AdvancedEdits.Set(a, path, Rewritten(path.In(a), text, new Regex("(?<!expr\\(\\s*)%" + Regex.Escape(name) + "(?![A-Za-z0-9_])"), "expr(%" + name + ")")) });
						}
						else if (type == "FIELD_EXPRESSION" && wrapped && scope.InProjectile)
						{
							Report(new AdvancedProblem { Code = NotPassed, Level = amount ? ProblemLevel.Error : ProblemLevel.Warning, Path = path, Values = { ("value", name) }, Fix = "pass", Fixed = a => Pass(a, name) });
						}
						continue;
					}
					if (wide.Contains(name) || scope.Event == null)
					{
						continue;
					}
					IReadOnlyCollection<string> context = usage != null ? usage.ContextNames(scope.EventKey) : (IReadOnlyCollection<string>)AdvancedScope.Always;
					if (context.Contains(name) || AdvancedScope.Always.Contains(name))
					{
						continue;
					}
					IEnumerable<string> known = local.Concat(wide).Concat(context).Concat(AdvancedScope.Always).Distinct();
					string closest = ExpressionCheck.Closest(name, known, 1).FirstOrDefault();
					AdvancedProblem unknown = new AdvancedProblem { Code = UnknownName, Level = ProblemLevel.Warning, Path = path, Values = { ("name", name), ("closest", closest ?? "") } };
					if (closest != null)
					{
						unknown.Fix = "closest";
						unknown.Fixed = a => AdvancedEdits.Set(a, path, Rewritten(path.In(a), text, new Regex("%" + Regex.Escape(name) + "(?![A-Za-z0-9_])"), "%" + closest));
					}
					Report(unknown);
				}
			}

			/// <summary>Whether an expression is in one of the ability's own cast events (not a modifier's, not a projectile's), where %TARGET is what the cast was aimed at.</summary>
			private static bool InCast(WalkScope scope)
			{
				return scope.Event != null && scope.Modifier == null && !scope.InProjectile && CastEvents.Contains(scope.Event);
			}

			/// <summary>Reports a unit read from %TARGET in a cast of an ability aimed at hexes, written in the expression itself or in a formula value it reads with expr(%name); with a fix reading the unit hit (%HITTARGET) instead where the expression is inside a hit's actions (for a value, only when every read of it is).</summary>
			private void UnitFromPoint(JsonPath path, string text, WalkScope scope)
			{
				string instead = scope.Names.Contains("HITTARGET") ? "HITTARGET" : null;
				Match direct = UnitFromTarget.Match(text);
				if (direct.Success)
				{
					AdvancedProblem problem = new AdvancedProblem { Code = PointAsUnit, Level = ProblemLevel.Error, Path = path, Values = { ("call", CallAt(text, direct.Index)), ("value", ""), ("instead", instead ?? "") } };
					if (instead != null)
					{
						problem.Fix = "unit_hit";
						problem.Fixed = a => AdvancedEdits.Set(a, path, Rewritten(path.In(a), text, UnitFromTarget, "$1%" + instead));
					}
					Report(problem);
				}
				foreach (Match reference in AdvancedWalk.Reference.Matches(text))
				{
					string name = reference.Groups[2].Value;
					if (!reference.Groups[1].Success || !formulas.TryGetValue(name, out (JsonPath path, string text) formula))
					{
						continue;
					}
					Match inside = UnitFromTarget.Match(formula.text);
					if (!inside.Success)
					{
						continue;
					}
					bool fixable = instead != null && ownFormulas.Contains(name) && !readOutsideHits.Contains(name);
					AdvancedProblem problem = new AdvancedProblem { Code = PointAsUnit, Level = ProblemLevel.Error, Path = path, Values = { ("call", CallAt(formula.text, inside.Index)), ("value", name), ("instead", fixable ? instead : "") } };
					if (fixable)
					{
						JsonPath at = formula.path;
						string was = formula.text;
						problem.Fix = "unit_hit";
						problem.Fixed = a => AdvancedEdits.Set(a, at, Rewritten(at.In(a), was, UnitFromTarget, "$1%" + instead));
					}
					Report(problem);
				}
			}

			/// <summary>Reports each stat(unit, #name) of a name no unit has (the game reads 0), with the closest names and a fix to the first when it is the only one that close.</summary>
			private void UnknownStats(JsonPath path, string text)
			{
				foreach (Match read in GameStats.Read.Matches(text))
				{
					string stat = read.Groups[2].Value;
					if (stats.Contains(stat))
					{
						continue;
					}
					(IReadOnlyList<string> closest, bool sure) = GameStats.Closest(stat, stats);
					AdvancedProblem problem = new AdvancedProblem { Code = UnknownStat, Level = ProblemLevel.Warning, Path = path, Values = { ("stat", stat), ("call", CallAt(text, read.Index)), ("closest", string.Join(", ", closest)), ("name", stat) } };
					if (sure)
					{
						string wrong = stat;
						string right = closest[0];
						problem.Fix = "stat";
						problem.Values.Add(("fix", right));
						problem.Fixed = a => AdvancedEdits.Set(a, path, OrderedJson.String(GameStats.Read.Replace(path.In(a)?.Text ?? text, m => m.Groups[2].Value == wrong ? m.Groups[1].Value + "#" + right + m.Groups[3].Value : m.Value)));
					}
					Report(problem);
				}
			}

			private void Report(AdvancedProblem problem)
			{
				if (said.Add(problem.Code + " " + problem.Path + " " + problem.Value("value") + problem.Value("name")))
				{
					problems.Add(problem);
				}
			}
		}

		/// <summary>Collects the values (by name) some expression reads other than inside a hit's actions in a cast (where %HITTARGET names the unit hit), so a value's %TARGET is changed to the unit hit only when that is right everywhere it is read.</summary>
		private sealed class Readers : IAbilityVisitor
		{
			private readonly HashSet<string> outside;

			public Readers(HashSet<string> outside)
			{
				this.outside = outside;
			}

			public void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope)
			{
			}

			public void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope)
			{
				bool inHit = scope.Event != null && scope.Modifier == null && !scope.InProjectile && CastEvents.Contains(scope.Event) && scope.Names.Contains("HITTARGET");
				if (inHit)
				{
					return;
				}
				foreach (Match reference in AdvancedWalk.Reference.Matches(text))
				{
					outside.Add(reference.Groups[2].Value);
				}
			}
		}

		/// <summary>The function call starting at a place of a formula, to its closing bracket (the rest of the formula when it has none).</summary>
		public static string CallAt(string text, int start)
		{
			int depth = 0;
			for (int i = start; i < text.Length; i++)
			{
				if (text[i] == '(')
				{
					depth++;
				}
				else if (text[i] == ')' && --depth == 0)
				{
					return text.Substring(start, i - start + 1);
				}
			}
			return text.Substring(start);
		}

		/// <summary>A text value rewritten (what a pattern matches replaced), keeping it a string.</summary>
		/// <summary>The kinds of the values an ability passes on (each Params table's entries, to projectiles and modifiers: FIELD_FLOAT, FIELD_EXPRESSION), by name; a name passed as a formula anywhere counts as a formula.</summary>
		private static Dictionary<string, string> PassedTypes(OrderedJson ability)
		{
			Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.Ordinal);
			void Walk(OrderedJson node)
			{
				if (node == null)
				{
					return;
				}
				if (node.IsArray)
				{
					foreach (OrderedJson item in node.Items)
					{
						Walk(item);
					}
					return;
				}
				if (!node.IsObject)
				{
					return;
				}
				foreach (KeyValuePair<string, OrderedJson> member in node.Members)
				{
					if (member.Key == "Params" && member.Value.IsObject)
					{
						foreach (KeyValuePair<string, OrderedJson> passed in member.Value.Members.Where(p => p.Value.IsObject && p.Value["type"] != null))
						{
							string type = passed.Value["type"].Text?.Trim() ?? "";
							found[passed.Key] = found.TryGetValue(passed.Key, out string had) && had == "FIELD_EXPRESSION" ? had : type;
						}
					}
					Walk(member.Value);
				}
			}
			Walk(ability);
			return found;
		}

		private static OrderedJson Rewritten(OrderedJson now, string text, Regex pattern, string replacement)
		{
			return OrderedJson.String(pattern.Replace(now?.Text ?? text, replacement));
		}

		/// <summary>The ability with a formula value passed to its projectile: each TrackingProjectile's Params given it ({"type": "FIELD_FLOAT", "value": "expr(%name)"}) and its projectile events reading it as %name.</summary>
		public static OrderedJson Pass(OrderedJson ability, string name)
		{
			OrderedJson made = ability.Detached();
			Passer passer = new Passer();
			AdvancedWalk.Walk(made, passer);
			foreach (JsonPath projectile in passer.Projectiles)
			{
				made = AdvancedEdits.Set(made, projectile.Key("Params").Key(name), OrderedJson.Object().Set("type", "FIELD_FLOAT").Set("value", "expr(%" + name + ")"));
			}
			Regex wrapped = new Regex("expr\\(\\s*%" + Regex.Escape(name) + "\\s*\\)");
			foreach (string projectileEvent in AdvancedWalk.ProjectileEvents)
			{
				OrderedJson list = made[projectileEvent];
				if (list != null)
				{
					made.Set(projectileEvent, Replace(list, wrapped, "%" + name));
				}
			}
			return made;
		}

		private static OrderedJson Replace(OrderedJson value, Regex pattern, string replacement)
		{
			switch (value.Kind)
			{
				case OrderedJson.Kinds.String:
					return OrderedJson.String(pattern.Replace(value.Text, replacement));
				case OrderedJson.Kinds.Array:
					OrderedJson array = OrderedJson.Array();
					foreach (OrderedJson item in value.Items)
					{
						array.Add(Replace(item, pattern, replacement));
					}
					return array;
				case OrderedJson.Kinds.Object:
					OrderedJson made = OrderedJson.Object();
					foreach (KeyValuePair<string, OrderedJson> member in value.Members)
					{
						made.Set(member.Key, Replace(member.Value, pattern, replacement));
					}
					return made;
				default:
					return value;
			}
		}

		/// <summary>Finds an ability's TrackingProjectile actions (outside its projectile events).</summary>
		private sealed class Passer : IAbilityVisitor
		{
			public readonly List<JsonPath> Projectiles = new List<JsonPath>();

			public void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope)
			{
				if (name == "TrackingProjectile" && !scope.InProjectile && parameters.IsObject)
				{
					Projectiles.Add(path);
				}
			}

			public void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope)
			{
			}
		}
	}
}
