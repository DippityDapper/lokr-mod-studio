using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Lokr.Studio.Abilities;

namespace Lokr.Studio
{
	/// <summary>The results the advanced view shows beside its formulas (B1: "= 12 for Gerald", "depends on the target"), worked out for the caster on the stage with the game's evaluator (FormulaResults): every formula of the ability at once when the ability, its caster or the content changed, a formula typed since then on its own; kept until then.</summary>
	public static class AdvancedResults
	{
		private static string key;

		private static Dictionary<string, FormulaResult> known = new Dictionary<string, FormulaResult>(StringComparer.Ordinal);

		/// <summary>A formula's result in words for the session's caster (null when there is nothing to say: no caster, a formula that doesn't read).</summary>
		public static string Words(AdvancedSession session, string formula)
		{
			FormulaResult? result = Of(session, formula);
			return result?.Words(session?.Editor?.Caster?.Name);
		}

		/// <summary>A formula's result for the session's caster, or null when it has no ability or the text is empty.</summary>
		public static FormulaResult? Of(AdvancedSession session, string formula)
		{
			if (session?.Json == null || string.IsNullOrWhiteSpace(formula))
			{
				return null;
			}
			StudioContent content = AdvancedIdPickers.ContentOf(session);
			if (content?.Set == null)
			{
				return null;
			}
			string caster = session.Editor?.Caster?.UnitId;
			string now = RuntimeHelpers.GetHashCode(content.Set) + "|" + caster + "|" + session.Json;
			if (now != key)
			{
				key = now;
				known = FormulaResults.Work(content.Set, caster, session.Json, Formulas(session.Json));
			}
			string typed = formula.Trim();
			if (!known.TryGetValue(typed, out FormulaResult result))
			{
				Dictionary<string, FormulaResult> one = FormulaResults.Work(content.Set, caster, session.Json, new[] { typed });
				result = one.TryGetValue(typed, out FormulaResult worked) ? worked : new FormulaResult(null, false, false);
				known[typed] = result;
			}
			return result;
		}

		/// <summary>The texts in an ability that may be formulas (each string naming a value, a stat or a function), trimmed.</summary>
		public static IEnumerable<string> Formulas(OrderedJson json)
		{
			HashSet<string> found = new HashSet<string>(StringComparer.Ordinal);
			Walk(json, found);
			return found;
		}

		private static void Walk(OrderedJson node, HashSet<string> found)
		{
			if (node == null)
			{
				return;
			}
			if (node.IsString)
			{
				string text = (node.Text ?? "").Trim();
				if (text.IndexOfAny(new[] { '%', '#', '(' }) >= 0)
				{
					found.Add(text);
				}
				return;
			}
			foreach (OrderedJson item in node.Items)
			{
				Walk(item, found);
			}
			if (node.IsObject)
			{
				foreach (KeyValuePair<string, OrderedJson> member in node.Members)
				{
					Walk(member.Value, found);
				}
			}
		}
	}
}
