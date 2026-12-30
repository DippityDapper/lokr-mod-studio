using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>Where a value or an action is: the event it runs in (the ability's or a modifier's), the modifier, whether it is inside a projectile's event or a hit's actions, and the names its enclosing actions make visible there (iterators, a delay's or a hit's own values).</summary>
	public sealed class WalkScope
	{
		/// <summary>The event it runs in (OnAbilityAction, OnAdded, ...), or null outside any.</summary>
		public string Event;

		/// <summary>The modifier whose event it runs in, or null for the ability's own events.</summary>
		public string Modifier;

		/// <summary>Whether it is in one of the ability's projectile events.</summary>
		public bool InProjectile;

		/// <summary>The names enclosing actions make visible (without %).</summary>
		public HashSet<string> Names = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>The scope one action deeper, with these names added.</summary>
		public WalkScope With(IEnumerable<string> names)
		{
			WalkScope deeper = new WalkScope { Event = Event, Modifier = Modifier, InProjectile = InProjectile, Names = new HashSet<string>(Names, StringComparer.Ordinal) };
			deeper.Names.UnionWith(names);
			return deeper;
		}

		/// <summary>The key context names are counted under: "ability:Event" or "modifier:Event".</summary>
		public string EventKey => (Modifier != null ? "modifier:" : "ability:") + (Event ?? "");
	}

	/// <summary>What a walk visits: an action (where it is, its name as written, the format's spec of it or null, its parameters' object, its scope) and an expression the game reads (where, its text, the spec of the field or parameter it is, the action it is a parameter of or null, its scope).</summary>
	public interface IAbilityVisitor
	{
		/// <summary>An action of a list.</summary>
		void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope);

		/// <summary>A value the game reads as an expression (or text that may be one).</summary>
		void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope);
	}

	/// <summary>Walks an ability's JSON as the game reads it: its fields, values, events and modifiers' events, every action list down through nested lists and events (the parameters each action's spec says hold actions), each expression with the names visible where it is (AdvancedScope).</summary>
	public static class AdvancedWalk
	{
		/// <summary>The ability events whose actions run when its projectile lands, hits or misses.</summary>
		public static readonly IReadOnlyList<string> ProjectileEvents = new[] { "OnProjectileHitUnit", "OnProjectileMissedUnit", "OnProjectileDestinationReached" };

		/// <summary>A %name reference in an expression (group 1: expr( before it, group 2: the name).</summary>
		public static readonly Regex Reference = new Regex("(expr\\(\\s*)?%([A-Za-z_][A-Za-z0-9_]*)");

		/// <summary>Walks an ability with a visitor.</summary>
		public static void Walk(OrderedJson ability, IAbilityVisitor visitor, AdvancedFormat format = null)
		{
			if (ability == null || !ability.IsObject)
			{
				return;
			}
			format = format ?? AdvancedFormat.Current;
			foreach (KeyValuePair<string, OrderedJson> member in ability.Members)
			{
				JsonPath path = JsonPath.Root.Key(member.Key);
				if (AdvancedFormat.IsEventName(member.Key))
				{
					string plain = Plain(member.Key);
					WalkScope scope = new WalkScope { Event = plain, InProjectile = ProjectileEvents.Contains(plain) };
					List(member.Value, path, scope, visitor, format);
				}
				else if (member.Key == AdvancedFormat.ValuesField)
				{
					foreach ((JsonPath at, string name, string type, OrderedJson value) in AdvancedValues.All(ability))
					{
						if (type == "FIELD_EXPRESSION" && value.IsString)
						{
							visitor.Expression(at, value.Text, new ParamSpec { Name = name, Kind = ParamKind.Expression }, null, new WalkScope());
						}
					}
				}
				else if (member.Key == AdvancedFormat.ModifiersField && member.Value.IsObject)
				{
					foreach (KeyValuePair<string, OrderedJson> modifier in member.Value.Members.Where(m => m.Value.IsObject))
					{
						Modifier(modifier.Key, modifier.Value, path.Key(modifier.Key), visitor, format);
					}
				}
				else
				{
					ParamSpec field = format.AbilityField(member.Key);
					if (field != null && field.Kind == ParamKind.Expression && member.Value.IsString)
					{
						visitor.Expression(path, member.Value.Text, field, null, new WalkScope());
					}
				}
			}
		}

		/// <summary>A key without the # that switches it off.</summary>
		public static string Plain(string key)
		{
			return key != null && key.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal) ? key.Substring(AdvancedFormat.Off.Length) : key;
		}

		private static void Modifier(string id, OrderedJson modifier, JsonPath path, IAbilityVisitor visitor, AdvancedFormat format)
		{
			foreach (KeyValuePair<string, OrderedJson> member in modifier.Members)
			{
				JsonPath at = path.Key(member.Key);
				if (AdvancedFormat.IsEventName(member.Key))
				{
					List(member.Value, at, new WalkScope { Event = Plain(member.Key), Modifier = id, InProjectile = ProjectileEvents.Contains(Plain(member.Key)) }, visitor, format);
				}
				else if ((member.Key == "PropertiesAdd" || member.Key == "PropertiesMult") && member.Value.IsObject)
				{
					foreach (KeyValuePair<string, OrderedJson> stat in member.Value.Members.Where(m => m.Value.IsString))
					{
						visitor.Expression(at.Key(stat.Key), stat.Value.Text, new ParamSpec { Name = stat.Key, Kind = ParamKind.Expression }, null, new WalkScope { Modifier = id });
					}
				}
			}
		}

		/// <summary>Walks an action list: each item an action ({"Name": {parameters}}), its parameters' expressions and nested lists.</summary>
		public static void List(OrderedJson list, JsonPath path, WalkScope scope, IAbilityVisitor visitor, AdvancedFormat format)
		{
			if (list == null || !list.IsArray)
			{
				return;
			}
			for (int i = 0; i < list.Items.Count; i++)
			{
				OrderedJson item = list.Items[i];
				if (!item.IsObject || item.Members.Count != 1)
				{
					continue;
				}
				string name = item.Members[0].Key;
				OrderedJson parameters = item.Members[0].Value;
				JsonPath at = path.Index(i).Key(name);
				ActionSpec spec = format.Action(name);
				visitor.Action(at, name, spec, parameters, scope);
				if (!parameters.IsObject)
				{
					continue;
				}
				WalkScope inner = scope.With(AdvancedScope.Made(Plain(name), parameters));
				Parameters(parameters, at, Plain(name), spec?.Params, inner, visitor, format);
			}
		}

		/// <summary>Walks an action's (or an object's) parameters: expressions to the visitor, lists and events walked, target helpers walked as objects, CallFunction's function's own parameters read by its type.</summary>
		private static void Parameters(OrderedJson parameters, JsonPath at, string action, IReadOnlyList<ParamSpec> specs, WalkScope inner, IAbilityVisitor visitor, AdvancedFormat format)
		{
			IReadOnlyList<ParamSpec> all = specs ?? Array.Empty<ParamSpec>();
			if (action == "CallFunction")
			{
				IReadOnlyList<ParamSpec> function = format.FunctionParams(parameters["Function"]?.Text);
				if (function != null)
				{
					all = all.Concat(function).ToList();
				}
			}
			foreach (KeyValuePair<string, OrderedJson> parameter in parameters.Members)
			{
				ParamSpec spec = all.FirstOrDefault(p => p.Name == parameter.Key);
				JsonPath here = at.Key(parameter.Key);
				if (spec == null)
				{
					continue;
				}
				switch (spec.Kind)
				{
					case ParamKind.Expression:
					case ParamKind.Text:
						if (parameter.Value.IsString)
						{
							visitor.Expression(here, parameter.Value.Text, spec, action, inner);
						}
						break;
					case ParamKind.Actions:
						List(parameter.Value, here, inner, visitor, format);
						break;
					case ParamKind.Events:
						foreach (KeyValuePair<string, OrderedJson> handler in parameter.Value.Members)
						{
							List(handler.Value, here.Key(handler.Key), inner, visitor, format);
						}
						break;
					case ParamKind.Object:
						if (parameter.Value.IsObject && spec.ObjectName != null && format.Objects.TryGetValue(spec.ObjectName, out ActionSpec helper))
						{
							Parameters(parameter.Value, here, spec.ObjectName, helper.Params, inner, visitor, format);
						}
						break;
					case ParamKind.Params:
						foreach (KeyValuePair<string, OrderedJson> passed in parameter.Value.Members.Where(m => m.Value.IsObject))
						{
							OrderedJson value = passed.Value["value"];
							if (value != null && value.IsString)
							{
								visitor.Expression(here.Key(passed.Key).Key("value"), value.Text, new ParamSpec { Name = "value", Kind = ParamKind.Expression, PassedAs = passed.Value["type"]?.Text }, action, inner);
							}
						}
						break;
				}
			}
		}
	}
}
