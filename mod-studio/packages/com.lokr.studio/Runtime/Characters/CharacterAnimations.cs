using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Characters
{
	/// <summary>How an ability plays one of its user's animations, so the game's answer to a body without it can be said: cast as its action (AnimationID), played as an activity the fight waits on (PlayActivityAnimation), played as a picture only (PlayAnimation), or put in place of one of its own while a modifier lasts (AnimationOverride, OverrideAnimation).</summary>
	public enum AnimationUse
	{
		Cast,
		Played,
		Picture,
		Override
	}

	/// <summary>What the game does for an animation a body hasn't, as codes: the unit stands still for it (a cast or an activity the fight waits on), or it keeps playing what it played (a picture or an override).</summary>
	public static class AnimationInstead
	{
		public const string Stands = "stands";

		public const string Keeps = "keeps";

		/// <summary>The game's answer to a body without an animation played so.</summary>
		public static string For(AnimationUse use)
		{
			return use == AnimationUse.Cast || use == AnimationUse.Played ? Stands : Keeps;
		}
	}

	/// <summary>An animation an ability plays on its user: its name and how it is played.</summary>
	public struct PlayedAnimation
	{
		public string Name;

		public AnimationUse Use;
	}

	/// <summary>The animations the game's abilities play on the unit that has them, read from their JSON as the game reads it: an ability's AnimationID (its parents' through InheritsFrom), its actions playing an animation on its user (PlayActivityAnimation, PlayAnimation on %CASTER or %SOURCE; in a modifier on %TARGET, the unit holding it, too), and in each modifier on its user (a passive one, which its holder always has, and each it applies to its user by name, found in any ability: Bloom's passive modifier applies an aura that plays Bloom) those actions, its AnimationOverride and OverrideAnimation's NewAnimation.</summary>
	public static class CharacterAnimations
	{
		/// <summary>The targets that are the ability's user wherever an action is.</summary>
		private static readonly string[] Users = { "%CASTER", "%SOURCE" };

		/// <summary>The animations an ability plays on its user, each once (its first use kept), in the order met; none for an ability not found. abilityOf finds an ability's JSON by id (the mod's, else the game's), modifierOf a modifier's by name.</summary>
		public static List<PlayedAnimation> Of(string abilityId, Func<string, JSONNode> abilityOf, Func<string, JSONNode> modifierOf)
		{
			List<PlayedAnimation> found = new List<PlayedAnimation>();
			HashSet<string> modifiers = new HashSet<string>(StringComparer.Ordinal);
			JSONNode ability = abilityOf?.Invoke(abilityId);
			for (int depth = 0; !CharacterJson.Missing(ability) && depth < 20; depth++)
			{
				if (ability.HasKey("AnimationID"))
				{
					Add(found, ability["AnimationID"].Value, AnimationUse.Cast);
					break;
				}
				ability = ability.HasKey("InheritsFrom") ? abilityOf(ability["InheritsFrom"].Value) : null;
			}
			Walk(abilityOf?.Invoke(abilityId), false, found, modifiers, modifierOf);
			return found;
		}

		/// <summary>Every modifier the abilities define, by name (the first met kept), for ApplyModifier's lookups.</summary>
		public static Dictionary<string, JSONNode> Modifiers(IEnumerable<JSONNode> abilities)
		{
			Dictionary<string, JSONNode> all = new Dictionary<string, JSONNode>(StringComparer.Ordinal);
			foreach (JSONNode ability in abilities ?? Enumerable.Empty<JSONNode>())
			{
				JSONNode defined = CharacterJson.Missing(ability) || !ability.IsObject ? null : ability["Modifiers"];
				if (CharacterJson.Missing(defined) || !defined.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, JSONNode> modifier in defined.Linq.Where(m => m.Value != null && m.Value.IsObject && !all.ContainsKey(m.Key)))
				{
					all[modifier.Key] = modifier.Value;
				}
			}
			return all;
		}

		private static void Walk(JSONNode node, bool inModifier, List<PlayedAnimation> found, HashSet<string> modifiers, Func<string, JSONNode> modifierOf)
		{
			if (CharacterJson.Missing(node))
			{
				return;
			}
			if (node.IsArray)
			{
				foreach (JSONNode child in node.Children)
				{
					Walk(child, inModifier, found, modifiers, modifierOf);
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
				switch (member.Key)
				{
					case "Modifiers" when value.IsObject:
						foreach (KeyValuePair<string, JSONNode> modifier in value.Linq.Where(m => m.Value != null && m.Value.IsObject && Passive(m.Value)))
						{
							if (modifiers.Add(modifier.Key))
							{
								Walk(modifier.Value, true, found, modifiers, modifierOf);
							}
						}
						continue;
					case "AnimationOverride" when inModifier && value.IsString:
						Add(found, value.Value, AnimationUse.Override);
						continue;
					case "PlayActivityAnimation":
					case "PlayAnimation":
						if (value.IsObject && OnUser(value["Target"], inModifier))
						{
							Add(found, value["Animation"]?.Value, member.Key == "PlayAnimation" ? AnimationUse.Picture : AnimationUse.Played);
						}
						break;
					case "OverrideAnimation":
						if (value.IsObject && OnUser(value["Target"], inModifier))
						{
							Add(found, value["NewAnimation"]?.Value, AnimationUse.Override);
						}
						break;
					case "ApplyModifier":
						string name = value.IsObject ? value["ModifierName"]?.Value : null;
						if (!string.IsNullOrEmpty(name) && OnUser(value["Target"], inModifier) && modifiers.Add(name))
						{
							Walk(modifierOf?.Invoke(name), true, found, modifiers, modifierOf);
						}
						break;
				}
				Walk(value, inModifier, found, modifiers, modifierOf);
			}
		}

		/// <summary>Whether a modifier is passive (its holder always has it, as the ability's own).</summary>
		private static bool Passive(JSONNode modifier)
		{
			JSONNode passive = modifier["Passive"];
			return !CharacterJson.Missing(passive) && (passive.Value == "1" || string.Equals(passive.Value, "true", StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Whether an action's target is the ability's user: its caster or source, or in a modifier the unit holding it (%TARGET).</summary>
		private static bool OnUser(JSONNode target, bool inModifier)
		{
			string said = CharacterJson.Missing(target) ? "" : target.Value.Trim();
			return Users.Contains(said) || inModifier && said == "%TARGET";
		}

		/// <summary>Adds an animation named literally (an expression or a value to fill in, %name, is left out) once.</summary>
		private static void Add(List<PlayedAnimation> found, string name, AnimationUse use)
		{
			if (string.IsNullOrWhiteSpace(name) || name.Contains("%") || name.Contains("(") || found.Any(f => f.Name == name))
			{
				return;
			}
			found.Add(new PlayedAnimation { Name = name.Trim(), Use = use });
		}
	}
}
