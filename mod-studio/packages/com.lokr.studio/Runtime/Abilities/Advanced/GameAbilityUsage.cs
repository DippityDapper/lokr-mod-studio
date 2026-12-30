using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Content;
using UnityEngine;

namespace Lokr.Studio.Abilities.Advanced
{
	/// <summary>What the game's own abilities hold, read once a session from its ability files (its Resources folder's and its packages'): each ability's JSON by id (parents for InheritsFrom), the modifiers they define, the values they give each action's parameter, each field and each modifier field (the most used first: suggestions in the pickers), how often each action is used, and the names their expressions read in each event that nothing in the ability itself makes (the game's own names there: %CASTER, %HITTARGET, ..., which AdvancedChecks accepts).</summary>
	public sealed class GameAbilityUsage
	{
		private static GameAbilityUsage game;

		private readonly Dictionary<string, Dictionary<string, int>> values = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);

		private readonly Dictionary<string, HashSet<string>> contextNames = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

		/// <summary>The key of the values any action gives a parameter of a name.</summary>
		public const string AnyAction = "*";

		/// <summary>The key part naming an ability's own field.</summary>
		public const string AbilityKey = "ability";

		/// <summary>The key part naming a modifier's field.</summary>
		public const string ModifierKey = "modifier";

		/// <summary>The game's abilities' JSON by id.</summary>
		public Dictionary<string, OrderedJson> Abilities { get; } = new Dictionary<string, OrderedJson>(StringComparer.Ordinal);

		/// <summary>The modifiers the game's abilities define.</summary>
		public HashSet<string> Modifiers { get; } = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>How often each action is used.</summary>
		public Dictionary<string, int> ActionCounts { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

		/// <summary>Every game name some event reads (all events' together).</summary>
		public HashSet<string> AllContextNames { get; } = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>The game's usage, read from its ability files the first time it is asked for (empty when they can't be read).</summary>
		public static GameAbilityUsage Game
		{
			get
			{
				if (game == null)
				{
					List<string> texts = new List<string>();
					try
					{
						foreach (TextAsset text in ContentPackages.WithPackages(ModAbilities.Folder, Resources.LoadAll<TextAsset>(ModAbilities.Folder)))
						{
							texts.Add(text.text);
							Resources.UnloadAsset(text);
						}
					}
					catch (Exception exception)
					{
						Debug.LogWarning("STUDIO_ADVANCED the game's abilities couldn't be read for suggestions: " + exception.Message);
					}
					game = Of(texts);
				}
				return game;
			}
		}

		/// <summary>The usage of abilities in these files' texts (a file that isn't JSON passed over).</summary>
		public static GameAbilityUsage Of(IEnumerable<string> fileTexts, AdvancedFormat format = null)
		{
			format = format ?? AdvancedFormat.Current;
			GameAbilityUsage usage = new GameAbilityUsage();
			foreach (string text in fileTexts)
			{
				OrderedJson root;
				try
				{
					root = OrderedJson.Parse(text);
				}
				catch (FormatException)
				{
					continue;
				}
				if (!root.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, OrderedJson> ability in root.Members.Where(m => m.Value.IsObject))
				{
					if (!usage.Abilities.ContainsKey(ability.Key))
					{
						usage.Abilities[ability.Key] = ability.Value;
					}
				}
			}
			foreach (OrderedJson ability in usage.Abilities.Values)
			{
				usage.Read(ability, format);
			}
			return usage;
		}

		/// <summary>The values the game's abilities give a parameter of an action (or, for AbilityKey or ModifierKey, a field), the most used first; those any action gives a parameter of that name when the action has none.</summary>
		public IReadOnlyList<string> ValuesOf(string action, string parameter, int most = 12)
		{
			if (values.TryGetValue(action + "." + parameter, out Dictionary<string, int> found) || values.TryGetValue(AnyAction + "." + parameter, out found))
			{
				return found.OrderByDescending(v => v.Value).ThenBy(v => v.Key, StringComparer.Ordinal).Take(most).Select(v => v.Key).ToList();
			}
			return Array.Empty<string>();
		}

		/// <summary>The game's own names an event reads ("ability:OnAbilityAction", "modifier:OnAdded"); every event's together for one the game's abilities never use.</summary>
		public IReadOnlyCollection<string> ContextNames(string eventKey)
		{
			return contextNames.TryGetValue(eventKey ?? "", out HashSet<string> names) ? names : (IReadOnlyCollection<string>)AllContextNames;
		}

		/// <summary>The ability's JSON with its parents' fields under its own (InheritsFrom, as the game resolves it: a field it sets replaces the parent's, values merge by name), looking parents up in the game's and others (a mod's); null parents ignored, circles stopped.</summary>
		public OrderedJson Resolved(OrderedJson ability, Func<string, OrderedJson> others = null)
		{
			OrderedJson resolved = ability;
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			string parentId = ability?[AdvancedFormat.ParentField]?.Text;
			while (!string.IsNullOrEmpty(parentId) && seen.Add(parentId))
			{
				OrderedJson parent = others?.Invoke(parentId) ?? (Abilities.TryGetValue(parentId, out OrderedJson own) ? own : null);
				if (parent == null)
				{
					break;
				}
				resolved = Merge(parent, resolved);
				parentId = parent[AdvancedFormat.ParentField]?.Text;
			}
			return resolved;
		}

		/// <summary>A child laid over its parent: the parent's fields, each the child sets replaced, the values merged by name.</summary>
		private static OrderedJson Merge(OrderedJson parent, OrderedJson child)
		{
			OrderedJson merged = parent.Detached();
			merged.Remove(AdvancedFormat.ParentField);
			foreach (KeyValuePair<string, OrderedJson> member in child.Members)
			{
				if (member.Key == AdvancedFormat.ValuesField && merged[AdvancedFormat.ValuesField] != null)
				{
					OrderedJson table = merged;
					foreach ((JsonPath _, string name, string type, OrderedJson value) in AdvancedValues.All(child))
					{
						(JsonPath path, string, string, OrderedJson)? there = AdvancedValues.Find(table, name);
						table = there != null ? AdvancedValues.Remove(table, name) : table;
						table = AdvancedValues.Add(table, name, type, AdvancedValues.Text(value));
					}
					merged = table;
					continue;
				}
				merged.Set(member.Key, member.Value.Detached());
			}
			return merged;
		}

		private void Read(OrderedJson ability, AdvancedFormat format)
		{
			foreach (KeyValuePair<string, OrderedJson> modifier in ability[AdvancedFormat.ModifiersField]?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>())
			{
				Modifiers.Add(modifier.Key);
				foreach (KeyValuePair<string, OrderedJson> field in modifier.Value.Members.Where(m => !AdvancedFormat.IsEventName(m.Key)))
				{
					Count(ModifierKey + "." + field.Key, field.Value);
					if (field.Value.IsObject && (field.Key == "PropertiesAdd" || field.Key == "PropertiesMult" || field.Key == "States"))
					{
						foreach (KeyValuePair<string, OrderedJson> entry in field.Value.Members)
						{
							Count(ModifierKey + "." + field.Key + "#key", OrderedJson.String(entry.Key));
						}
					}
				}
			}
			foreach (KeyValuePair<string, OrderedJson> field in ability.Members.Where(m => !AdvancedFormat.IsEventName(m.Key)))
			{
				Count(AbilityKey + "." + field.Key, field.Value);
			}
			HashSet<string> wide = AdvancedScope.AbilityWide(ability);
			HashSet<string> projectile = AdvancedScope.ToProjectile(ability);
			HashSet<string> modifiers = AdvancedScope.ToModifiers(ability);
			AdvancedWalk.Walk(ability, new Reader(this, wide, projectile, modifiers), format);
		}

		private void Count(string key, OrderedJson value)
		{
			if (value == null || !(value.IsString || value.IsNumber))
			{
				return;
			}
			if (!values.TryGetValue(key, out Dictionary<string, int> counts))
			{
				counts = new Dictionary<string, int>(StringComparer.Ordinal);
				values[key] = counts;
			}
			counts[value.Text] = counts.TryGetValue(value.Text, out int n) ? n + 1 : 1;
		}

		/// <summary>Counts what a game ability's actions use.</summary>
		private sealed class Reader : IAbilityVisitor
		{
			private readonly GameAbilityUsage usage;

			private readonly HashSet<string> wide;

			private readonly HashSet<string> projectile;

			private readonly HashSet<string> modifiers;

			public Reader(GameAbilityUsage usage, HashSet<string> wide, HashSet<string> projectile, HashSet<string> modifiers)
			{
				this.usage = usage;
				this.wide = wide;
				this.projectile = projectile;
				this.modifiers = modifiers;
			}

			public void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope)
			{
				string plain = AdvancedWalk.Plain(name);
				usage.ActionCounts[plain] = usage.ActionCounts.TryGetValue(plain, out int n) ? n + 1 : 1;
				if (!parameters.IsObject)
				{
					return;
				}
				foreach (KeyValuePair<string, OrderedJson> parameter in parameters.Members)
				{
					usage.Count(plain + "." + parameter.Key, parameter.Value);
					usage.Count(AnyAction + "." + parameter.Key, parameter.Value);
				}
			}

			public void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope)
			{
				if (scope.Event == null)
				{
					return;
				}
				foreach (System.Text.RegularExpressions.Match reference in AdvancedWalk.Reference.Matches(text))
				{
					string name = reference.Groups[2].Value;
					if (scope.Names.Contains(name) || wide.Contains(name) || scope.InProjectile && projectile.Contains(name) || scope.Modifier != null && modifiers.Contains(name))
					{
						continue;
					}
					if (!usage.contextNames.TryGetValue(scope.EventKey, out HashSet<string> names))
					{
						names = new HashSet<string>(StringComparer.Ordinal);
						usage.contextNames[scope.EventKey] = names;
					}
					names.Add(name);
					usage.AllContextNames.Add(name);
				}
			}
		}
	}
}
