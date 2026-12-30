using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio.Ai
{
	/// <summary>An ability draft's AI (its AIConfigB): read from the fields the draft keeps as they are (an advanced draft's from its file's JSON), set or taken out in a copy of the draft (an advanced draft's JSON changed in that one field only, written again without its old text), the modifier its buff preset names, and what it inherits.</summary>
	public static class AiAbility
	{
		/// <summary>The ability field holding its AI.</summary>
		public const string Field = "AIConfigB";

		/// <summary>The draft's own AI, or null when it has none (or its AIConfigB isn't an object).</summary>
		public static AiBrain Of(AbilityDraft draft)
		{
			return Of(draft, Field);
		}

		/// <summary>One of the draft's brains by its field (AIConfigB, or a named brain AIBrain&lt;name&gt;), or null when it has none there (or it isn't an object).</summary>
		public static AiBrain Of(AbilityDraft draft, string field)
		{
			if (draft == null)
			{
				return null;
			}
			field = field ?? Field;
			if (draft.IsAdvanced)
			{
				return AiBrain.Read(draft.Original?[field]);
			}
			OrderedJson kept = draft.Kept.Where(k => k.Key == field).Select(k => k.Value).FirstOrDefault();
			return AiBrain.Read(kept);
		}

		/// <summary>The fields of the draft's named brains (AIBrain&lt;name&gt;: the brains its OnThink move actions name by "BrainId": "#&lt;name&gt;"), in its order.</summary>
		public static List<string> Named(AbilityDraft draft)
		{
			if (draft == null)
			{
				return new List<string>();
			}
			IEnumerable<string> keys = draft.IsAdvanced ? (draft.Original?.Members ?? new List<KeyValuePair<string, OrderedJson>>()).Select(m => m.Key) : draft.Kept.Select(k => k.Key);
			return keys.Where(k => k.StartsWith(AbilityJson.BrainPrefix, System.StringComparison.Ordinal) && k.Length > AbilityJson.BrainPrefix.Length).Distinct().ToList();
		}

		/// <summary>A named brain's name from its field (AIBrainCustom: Custom), or null for a field that isn't one.</summary>
		public static string NameOfField(string field)
		{
			return field != null && field.StartsWith(AbilityJson.BrainPrefix, System.StringComparison.Ordinal) && field.Length > AbilityJson.BrainPrefix.Length ? field.Substring(AbilityJson.BrainPrefix.Length) : null;
		}

		/// <summary>Whether an ability is aimed at a hex (POINT_TARGET in its behaviour): the game's AI then weighs each hex it could aim at, with no unit as its target, so a part looking at its target finds none.</summary>
		public static bool AimsAtHex(AbilityDraft draft)
		{
			if (draft == null)
			{
				return false;
			}
			OrderedJson json;
			try
			{
				json = draft.IsAdvanced ? draft.Original : AbilityJson.Write(draft);
			}
			catch (System.Exception)
			{
				return false;
			}
			return AdvancedChecks.FlagSet(json?["AbilityBehavior"]?.Text).Contains("POINT_TARGET");
		}

		/// <summary>A draft given another id (a new ability saved under its name) with its AI's parts that named its own modifier by the old id naming it by the new one (a status of its own has its modifier named after the ability); unchanged when nothing named it.</summary>
		public static AbilityDraft Renamed(AbilityDraft before, AbilityDraft after)
		{
			string was = ModifierOf(before);
			string now = ModifierOf(after);
			AiBrain brain = Of(after);
			if (brain == null || was == null || now == null || was == now)
			{
				return after;
			}
			AiBrain renamed = brain;
			foreach (AiConsideration consideration in brain.Considerations.Where(c => c.Param("ModifierName") == was))
			{
				renamed = renamed.WithParam(consideration.Name, "ModifierName", OrderedJson.String(now));
			}
			return ReferenceEquals(renamed, brain) ? after : With(after, renamed);
		}

		/// <summary>Whether the draft has an AI field of its own (even one the game can't read).</summary>
		public static bool Has(AbilityDraft draft)
		{
			return Has(draft, Field);
		}

		/// <summary>Whether the draft has a brain field (AIConfigB or AIBrain&lt;name&gt;), even one the game can't read.</summary>
		public static bool Has(AbilityDraft draft, string field)
		{
			if (draft == null)
			{
				return false;
			}
			field = field ?? Field;
			return draft.IsAdvanced ? draft.Original?[field] != null : draft.Kept.Any(k => k.Key == field);
		}

		/// <summary>A copy of the draft with this AI (null: none), everything else as it was.</summary>
		public static AbilityDraft With(AbilityDraft draft, AiBrain brain)
		{
			return With(draft, brain, Field);
		}

		/// <summary>A copy of the draft with a brain in a field (AIConfigB, or a named brain AIBrain&lt;name&gt;; null: taken out), everything else as it was.</summary>
		public static AbilityDraft With(AbilityDraft draft, AiBrain brain, string field)
		{
			field = field ?? Field;
			AbilityDraft copy = draft.Clone();
			if (copy.IsAdvanced)
			{
				OrderedJson changed = copy.Original.Clone();
				if (brain == null)
				{
					changed.Remove(field);
				}
				else
				{
					changed.Set(field, brain.Json.Clone());
				}
				copy.Original = OrderedJson.Parse(changed.ToString());
				return copy;
			}
			int at = copy.Kept.FindIndex(k => k.Key == field);
			if (brain == null)
			{
				if (at >= 0)
				{
					copy.Kept.RemoveAt(at);
				}
				return copy;
			}
			KeyValuePair<string, OrderedJson> kept = new KeyValuePair<string, OrderedJson>(field, brain.Json.Clone());
			if (at >= 0)
			{
				copy.Kept[at] = kept;
			}
			else if (field == Field)
			{
				copy.Kept.Insert(0, kept);
			}
			else
			{
				copy.Kept.Add(kept);
			}
			return copy;
		}

		/// <summary>The ability another it inherits from ("InheritsFrom" of an advanced draft's JSON), or null.</summary>
		public static string Parent(AbilityDraft draft)
		{
			return draft != null && draft.IsAdvanced ? draft.Original?["InheritsFrom"]?.Text : null;
		}

		/// <summary>The first modifier the ability adds (its own Modifiers' first, else the first ModifierName its actions name), or null.</summary>
		public static string ModifierOf(AbilityDraft draft)
		{
			if (draft == null)
			{
				return null;
			}
			OrderedJson json;
			try
			{
				json = AbilityJson.Write(draft);
			}
			catch (System.Exception)
			{
				return null;
			}
			return ModifierOf(json);
		}

		/// <summary>The first modifier an ability's JSON adds, or null.</summary>
		public static string ModifierOf(OrderedJson ability)
		{
			OrderedJson own = ability?["Modifiers"];
			if (own != null && own.IsObject && own.Members.Count > 0)
			{
				return own.Members[0].Key;
			}
			return Named(ability);
		}

		private static string Named(OrderedJson value)
		{
			if (value == null)
			{
				return null;
			}
			foreach (KeyValuePair<string, OrderedJson> member in value.Members)
			{
				if (member.Key == Field || member.Key.StartsWith(AbilityJson.BrainPrefix, System.StringComparison.Ordinal))
				{
					continue;
				}
				if (member.Key == "ModifierName" && member.Value.IsString && member.Value.Text.Length > 0 && !member.Value.Text.Contains("%"))
				{
					return member.Value.Text;
				}
				string inside = Named(member.Value);
				if (inside != null)
				{
					return inside;
				}
			}
			foreach (OrderedJson item in value.Items)
			{
				string inside = Named(item);
				if (inside != null)
				{
					return inside;
				}
			}
			return null;
		}
	}
}
