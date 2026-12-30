using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio.Ai
{
	/// <summary>An ability's named brains in its JSON (AIBrain&lt;name&gt;, the brains its move actions and RunThisSkillAI name by "BrainId": "#&lt;name&gt;", as the game's parser keeps them by name): their names, who names each, one added after its AI and other brains, renamed with every BrainId naming it, or taken out.</summary>
	public static class AiNamed
	{
		/// <summary>The name a new brain gets when none is asked for (as the game's own brains are named).</summary>
		public const string UsualName = "Custom";

		/// <summary>The parameter naming a brain in a move action or RunThisSkillAI.</summary>
		public const string BrainParam = "BrainId";

		/// <summary>The weight a new brain starts with (an ability's usual AI is worth 2 to 5; a move skill's brains weigh its own moves).</summary>
		public const double StartWeight = 1;

		/// <summary>The field of a named brain (Custom: AIBrainCustom).</summary>
		public static string Field(string name)
		{
			return AbilityJson.BrainPrefix + name;
		}

		/// <summary>Whether a name can be a brain's as the game reads one ("#name" in BrainId: a letter, then letters, digits or _).</summary>
		public static bool IsName(string name)
		{
			return !string.IsNullOrEmpty(name) && name.Length <= ModBrains.MostName && char.IsLetter(name[0]) && name[0] < 128 && name.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '_'));
		}

		/// <summary>A brain's name made from what was typed (ModBrains.NameFrom: "keep away" KeepAway), or "" when nothing is left.</summary>
		public static string NameFrom(string typed)
		{
			string trimmed = (typed ?? "").Trim();
			if (IsName(trimmed))
			{
				return trimmed;
			}
			string made = ModBrains.NameFrom(trimmed);
			return made.Length > 0 && char.IsLetter(made[0]) ? made : "";
		}

		/// <summary>The ability's named brains, by name, in its order.</summary>
		public static List<string> Names(OrderedJson ability)
		{
			return (ability?.Members ?? new List<KeyValuePair<string, OrderedJson>>()).Select(m => AiAbility.NameOfField(m.Key)).Where(n => n != null).Distinct().ToList();
		}

		/// <summary>Whether the ability has a named brain of a name.</summary>
		public static bool Has(OrderedJson ability, string name)
		{
			return !string.IsNullOrEmpty(name) && ability?[Field(name)] != null;
		}

		/// <summary>A name no brain of the ability has: the wanted one (Custom unless given), else it with 2, 3, ... after it.</summary>
		public static string NewName(OrderedJson ability, string wanted = null)
		{
			string name = IsName(wanted) ? wanted : UsualName;
			if (!Has(ability, name))
			{
				return name;
			}
			for (int n = 2; ; n++)
			{
				if (!Has(ability, name + n))
				{
					return name + n;
				}
			}
		}

		/// <summary>The brain a new named brain starts with: worth StartWeight, looking at nothing yet (the AI editor adds what it looks at).</summary>
		public static AiBrain Starting()
		{
			return AiBrain.New(StartWeight);
		}

		/// <summary>The brain name a BrainId's text names ("#Custom": Custom), or null when it names none plainly (empty, a formula).</summary>
		public static string Named(string brainId)
		{
			string text = (brainId ?? "").Trim();
			return text.Length > 1 && text[0] == '#' && IsName(text.Substring(1)) ? text.Substring(1) : null;
		}

		/// <summary>Where the ability's actions name a brain (each BrainId's path, the action holding it, and the name it names), in the file's order; a name given keeps those naming it.</summary>
		public static List<(JsonPath path, string action, string name)> Users(OrderedJson ability, string name = null)
		{
			List<(JsonPath, string, string)> found = new List<(JsonPath, string, string)>();
			Walk(ability, JsonPath.Root, null, found);
			return found.Where(u => name == null || u.Item3 == name).ToList();
		}

		private static void Walk(OrderedJson value, JsonPath at, string action, List<(JsonPath, string, string)> found)
		{
			if (value == null)
			{
				return;
			}
			if (value.IsObject)
			{
				foreach (KeyValuePair<string, OrderedJson> member in value.Members)
				{
					if (at.IsRoot && AiAbility.NameOfField(member.Key) != null || at.IsRoot && member.Key == AiAbility.Field)
					{
						continue;
					}
					if (member.Key == BrainParam && member.Value.IsString && action != null)
					{
						string named = Named(member.Value.Text);
						if (named != null)
						{
							found.Add((at.Key(member.Key), action, named));
						}
						continue;
					}
					bool isAction = value.Members.Count == 1 && member.Value.IsObject && at.Last is int;
					Walk(member.Value, at.Key(member.Key), isAction ? member.Key : action, found);
				}
				return;
			}
			for (int i = 0; i < value.Items.Count; i++)
			{
				Walk(value.Items[i], at.Index(i), action, found);
			}
		}

		/// <summary>The ability with a named brain added (or put in place of one of that name), after its AI and its other brains (last when it has neither).</summary>
		public static OrderedJson Added(OrderedJson ability, string name, AiBrain brain)
		{
			OrderedJson copy = ability.Clone();
			string field = Field(name);
			if (copy[field] != null)
			{
				copy.Set(field, brain.Json.Clone());
				return copy;
			}
			OrderedJson made = OrderedJson.Object();
			bool placed = false;
			List<KeyValuePair<string, OrderedJson>> members = copy.Members.ToList();
			int last = members.FindLastIndex(m => m.Key == AiAbility.Field || AiAbility.NameOfField(m.Key) != null);
			for (int i = 0; i < members.Count; i++)
			{
				made.Set(members[i].Key, members[i].Value);
				if (i == last)
				{
					made.Set(field, brain.Json.Clone());
					placed = true;
				}
			}
			if (!placed)
			{
				made.Set(field, brain.Json.Clone());
			}
			return made;
		}

		/// <summary>The ability with a named brain renamed in its place, and every BrainId naming it naming the new name; unchanged when the new name can't be one or is taken.</summary>
		public static OrderedJson Renamed(OrderedJson ability, string from, string to)
		{
			if (!Has(ability, from) || !IsName(to) || Has(ability, to))
			{
				return ability;
			}
			OrderedJson made = OrderedJson.Object();
			foreach (KeyValuePair<string, OrderedJson> member in ability.Members)
			{
				made.Set(member.Key == Field(from) ? Field(to) : member.Key, member.Value.Clone());
			}
			foreach ((JsonPath path, string action, string name) in Users(made, from))
			{
				made = AdvancedEdits.Set(made, path, OrderedJson.String("#" + to));
			}
			return made;
		}

		/// <summary>The ability without a named brain (what names it left as it is: the checks then say it names none).</summary>
		public static OrderedJson Without(OrderedJson ability, string name)
		{
			OrderedJson copy = ability.Clone();
			copy.Remove(Field(name));
			return copy;
		}
	}
}
