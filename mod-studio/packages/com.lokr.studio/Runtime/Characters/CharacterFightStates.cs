using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Characters
{
	/// <summary>When an ability makes the unit holding it impossible to aim at for the rest of the fight, as codes: always (a passive modifier of its own has the state), once it is hit (put on from a hit's event: Bloom), or later (put on from another event).</summary>
	public static class UntargetableWhen
	{
		public const string Always = "always";

		public const string Hit = "hit";

		public const string Later = "later";
	}

	/// <summary>What an ability does to the unit holding it for the rest of a fight, read from its JSON as the game reads it: whether a modifier it puts on its holder (its passive ones, or one it applies to its holder by name, found in any ability) has the state NON_TARGETABLE with no Duration given and nothing taking it off again (no RemoveModifier of it in what was read), so nobody can aim at that unit any more: an AI never attacks it, and a fight the AI plays on both sides may never end (Bloom's healing aura).</summary>
	public static class CharacterFightStates
	{
		/// <summary>The state that keeps every ability from aiming at a unit.</summary>
		public const string Untargetable = "NON_TARGETABLE";

		/// <summary>When the ability makes its holder impossible to aim at for good (UntargetableWhen), or null when it never does. abilityOf finds an ability's JSON by id (the mod's, else the game's), modifierOf a modifier's by name.</summary>
		public static string UntargetableForGood(string abilityId, Func<string, JSONNode> abilityOf, Func<string, JSONNode> modifierOf)
		{
			JSONNode ability = abilityOf?.Invoke(abilityId);
			if (CharacterJson.Missing(ability) || !ability.IsObject)
			{
				return null;
			}
			Dictionary<string, JSONNode> own = new Dictionary<string, JSONNode>(StringComparer.Ordinal);
			JSONNode defined = ability["Modifiers"];
			if (!CharacterJson.Missing(defined) && defined.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> modifier in defined.Linq.Where(m => m.Value != null && m.Value.IsObject))
				{
					own[modifier.Key] = modifier.Value;
				}
			}
			Func<string, JSONNode> find = name => name != null && own.TryGetValue(name, out JSONNode mine) ? mine : modifierOf?.Invoke(name);
			List<(string modifier, string when)> put = new List<(string, string)>();
			HashSet<string> removed = new HashSet<string>(StringComparer.Ordinal);
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, JSONNode> modifier in own.Where(m => Passive(m.Value)))
			{
				seen.Add(modifier.Key);
				if (HasState(modifier.Value))
				{
					put.Add((modifier.Key, UntargetableWhen.Always));
				}
			}
			foreach (KeyValuePair<string, JSONNode> member in ability.Linq.Where(m => IsEvent(m.Key)))
			{
				Walk(member.Value, member.Key, false, find, put, removed, seen);
			}
			foreach (KeyValuePair<string, JSONNode> modifier in own.Where(m => Passive(m.Value)))
			{
				foreach (KeyValuePair<string, JSONNode> member in modifier.Value.Linq.Where(m => IsEvent(m.Key)))
				{
					Walk(member.Value, member.Key, true, find, put, removed, seen);
				}
			}
			List<string> lasting = put.Where(p => !removed.Contains(p.modifier)).Select(p => p.when).ToList();
			return lasting.Contains(UntargetableWhen.Always) ? UntargetableWhen.Always : lasting.Contains(UntargetableWhen.Hit) ? UntargetableWhen.Hit : lasting.FirstOrDefault();
		}

		private static void Walk(JSONNode node, string eventName, bool inModifier, Func<string, JSONNode> find, List<(string, string)> put, HashSet<string> removed, HashSet<string> seen)
		{
			if (CharacterJson.Missing(node))
			{
				return;
			}
			if (node.IsArray)
			{
				foreach (JSONNode child in node.Children)
				{
					Walk(child, eventName, inModifier, find, put, removed, seen);
				}
				return;
			}
			if (!node.IsObject)
			{
				return;
			}
			foreach (KeyValuePair<string, JSONNode> member in node.Linq)
			{
				JSONNode value = member.Value;
				if (CharacterJson.Missing(value))
				{
					continue;
				}
				if (member.Key == "RemoveModifier" && value.IsObject)
				{
					string name = value["ModifierName"]?.Value;
					if (!string.IsNullOrEmpty(name))
					{
						removed.Add(name.Trim());
					}
				}
				else if (member.Key == "ApplyModifier" && value.IsObject && OnHolder(value["Target"], inModifier) && CharacterJson.Missing(value["Duration"]))
				{
					string name = value["ModifierName"]?.Value?.Trim();
					JSONNode applied = string.IsNullOrEmpty(name) ? null : find(name);
					if (!CharacterJson.Missing(applied) && applied.IsObject)
					{
						if (HasState(applied))
						{
							put.Add((name, eventName.IndexOf("Hit", StringComparison.Ordinal) >= 0 || eventName.IndexOf("Damage", StringComparison.Ordinal) >= 0 ? UntargetableWhen.Hit : UntargetableWhen.Later));
						}
						if (seen.Add(name))
						{
							foreach (KeyValuePair<string, JSONNode> handler in applied.Linq.Where(m => IsEvent(m.Key)))
							{
								Walk(handler.Value, handler.Key, true, find, put, removed, seen);
							}
						}
					}
				}
				Walk(value, eventName, inModifier, find, put, removed, seen);
			}
		}

		/// <summary>Whether a modifier gives its holder the untargetable state.</summary>
		private static bool HasState(JSONNode modifier)
		{
			JSONNode states = modifier["States"];
			if (CharacterJson.Missing(states) || !states.IsObject)
			{
				return false;
			}
			JSONNode state = states[Untargetable];
			return !CharacterJson.Missing(state) && state.Value != "0" && !string.Equals(state.Value, "false", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>Whether a key is an event's (OnHitPreResult, OnAdded, ...): its actions run when the game sends it.</summary>
		private static bool IsEvent(string key)
		{
			return key != null && key.Length > 2 && key.StartsWith("On", StringComparison.Ordinal) && char.IsUpper(key[2]);
		}

		/// <summary>Whether a modifier is passive (its holder always has it).</summary>
		private static bool Passive(JSONNode modifier)
		{
			JSONNode passive = modifier["Passive"];
			return !CharacterJson.Missing(passive) && (passive.Value == "1" || string.Equals(passive.Value, "true", StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Whether an action's target is the ability's holder: its caster or source, or in a modifier the unit holding it (%TARGET).</summary>
		private static bool OnHolder(JSONNode target, bool inModifier)
		{
			string said = CharacterJson.Missing(target) ? "" : target.Value.Trim();
			return said == "%CASTER" || said == "%SOURCE" || inModifier && said == "%TARGET";
		}
	}
}
