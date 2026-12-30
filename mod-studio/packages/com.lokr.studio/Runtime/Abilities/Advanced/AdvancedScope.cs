using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>The names an ability's expressions can read with %name, as the game makes them: its own values (AbilitySpecial, and the cooldown, cost and ranges the game adds), names its actions set (SetToContext keys, CreateObjectList lists), the names an action makes visible inside its own lists (an ActOnTargets' or ActOnHexas' iterator, EachInList's and Times' too, a Delay's Params, a hit's HIT and HITTARGET), values passed to its projectile (TrackingProjectile Params, read in its projectile events) and to its modifiers (ApplyModifier Params, read in their events); and the game's own names for each event (the caster, the target, ...), from what the game's own abilities read there (GameAbilityUsage).</summary>
	public static class AdvancedScope
	{
		/// <summary>The names a hit's actions can read (the hit and who is in it).</summary>
		public static readonly IReadOnlyList<string> HitNames = new[] { "HIT", "HITTARGET", "HITSOURCE", "HITEXECUTION", "HITCONNECTED", "ATTACKER", "ATTACKED" };

		/// <summary>The names the game gives every ability context, whatever its event.</summary>
		public static readonly IReadOnlyList<string> Always = new[] { "CASTER", "SOURCE", "TARGET", "UNIT", "ABILITY" };

		/// <summary>The names the game adds to an ability's values from its fields.</summary>
		public static readonly IReadOnlyList<string> FromFields = new[] { "AbilityCooldown", "AbilityAPCost", "AbilityCastRange", "AbilityCastMinRange" };

		/// <summary>The names an action makes visible inside its own lists (its iterator and its index, its Params, a hit's names).</summary>
		public static IEnumerable<string> Made(string action, OrderedJson parameters)
		{
			switch (action)
			{
				case "ActOnTargets":
					return Names(parameters, ("IteratorName", "#TARGET"), ("IteratorIndexName", null));
				case "ActOnHexas":
					return Names(parameters, ("IteratorName", "#TARGET"), ("IteratorIndexName", "#INDEX"));
				case "EachInList":
					return Names(parameters, ("IteratorName", null), ("IteratorIndexName", null));
				case "Times":
					return Names(parameters, ("IteratorName", "#index"));
				case "Delay":
					return Keys(parameters["Params"]);
				case "Hit":
				case "QueueHit":
					return HitNames;
				default:
					return Array.Empty<string>();
			}
		}

		/// <summary>The names readable anywhere in an ability: its values, the game's names for its fields, the keys its SetToContext actions set and the lists its CreateObjectList actions make.</summary>
		public static HashSet<string> AbilityWide(OrderedJson ability)
		{
			HashSet<string> names = new HashSet<string>(AdvancedValues.All(ability).Select(v => v.name), StringComparer.Ordinal);
			names.UnionWith(FromFields);
			Collector collector = new Collector();
			AdvancedWalk.Walk(ability, collector);
			names.UnionWith(collector.Set);
			return names;
		}

		/// <summary>The names an ability passes to its projectile (its TrackingProjectile actions' Params), read in its projectile events.</summary>
		public static HashSet<string> ToProjectile(OrderedJson ability)
		{
			Collector collector = new Collector();
			AdvancedWalk.Walk(ability, collector);
			return collector.Projectile;
		}

		/// <summary>The names an ability passes to the modifiers it gives (its ApplyModifier actions' Params), read in their events.</summary>
		public static HashSet<string> ToModifiers(OrderedJson ability)
		{
			Collector collector = new Collector();
			AdvancedWalk.Walk(ability, collector);
			return collector.Modifier;
		}

		/// <summary>What a "#name" value names (name), or null for anything else.</summary>
		public static string Named(string value)
		{
			string text = value?.Trim();
			if (text == null || text.Length < 2 || text[0] != '#')
			{
				return null;
			}
			string name = text.Substring(1);
			return name.All(c => char.IsLetterOrDigit(c) || c == '_') ? name : null;
		}

		private static IEnumerable<string> Names(OrderedJson parameters, params (string key, string otherwise)[] keys)
		{
			foreach ((string key, string otherwise) in keys)
			{
				string named = Named(parameters[key]?.Text ?? otherwise);
				if (named != null)
				{
					yield return named;
				}
			}
		}

		private static IEnumerable<string> Keys(OrderedJson parameters)
		{
			return parameters != null && parameters.IsObject ? parameters.Members.Select(m => m.Key) : Enumerable.Empty<string>();
		}

		/// <summary>Collects the names an ability's actions set or pass.</summary>
		private sealed class Collector : IAbilityVisitor
		{
			public readonly HashSet<string> Set = new HashSet<string>(StringComparer.Ordinal);

			public readonly HashSet<string> Projectile = new HashSet<string>(StringComparer.Ordinal);

			public readonly HashSet<string> Modifier = new HashSet<string>(StringComparer.Ordinal);

			public void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope)
			{
				if (!parameters.IsObject)
				{
					return;
				}
				switch (AdvancedWalk.Plain(name))
				{
					case "SetToContext":
						Add(Set, Named(parameters["Key"]?.Text));
						break;
					case "CreateObjectList":
						Add(Set, Named(parameters["Name"]?.Text));
						break;
					case "TrackingProjectile":
						Projectile.UnionWith(Keys(parameters["Params"]));
						break;
					case "ApplyModifier":
						Modifier.UnionWith(Keys(parameters["Params"]));
						break;
				}
			}

			public void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope)
			{
			}

			private static void Add(HashSet<string> names, string name)
			{
				if (name != null)
				{
					names.Add(name);
				}
			}
		}
	}
}
