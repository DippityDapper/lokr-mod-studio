using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Abilities;

namespace Lokr.Studio.Ai
{
	/// <summary>One action of a move skill's OnThink: where it is in the list, its type (RetreatIfWeakAI, GetCloseToUnitAI, ...) and its parameters' object.</summary>
	public sealed class AiMoveAction
	{
		public int Index;

		public string Type;

		public OrderedJson Params;

		/// <summary>A parameter as written (a number's own text, a string's text), or null when it hasn't it.</summary>
		public string Param(string name)
		{
			OrderedJson value = Params?[name];
			return value == null ? null : value.IsObject || value.IsArray ? value.ToString() : value.Text;
		}

		/// <summary>The named brain's field its BrainId names ("#Custom": AIBrainCustom), or null.</summary>
		public string BrainField
		{
			get
			{
				string id = Param("BrainId");
				return string.IsNullOrEmpty(id) ? null : AbilityJson.BrainPrefix + id.TrimStart('#');
			}
		}
	}

	/// <summary>Moves of a unit's own (the kit's UnitMoves, past its four ways): a move skill's OnThink actions and their parameters, set one by one; and "retreats when weak", the game's RetreatIfWeakAI in a move skill Mod Studio writes for a unit, its health threshold typed (below it the unit steps away from enemies, as the game's trolls do).</summary>
	public static class AiMoves
	{
		/// <summary>The game's move action that steps a hurt unit away.</summary>
		public const string RetreatAction = "RetreatIfWeakAI";

		/// <summary>The named brain a retreat Mod Studio writes uses ("BrainId": "#Retreat").</summary>
		public const string RetreatBrain = "Retreat";

		/// <summary>The part of the retreat's brain that is its threshold (the health its unit misses, from the game's health_missing_percent stat, against its Max).</summary>
		public const string HurtPart = "Hurt enough";

		/// <summary>The part of the retreat's brain that prefers hexes away from enemies (the game's influence map of enemies).</summary>
		public const string AwayPart = "Away from enemies";

		/// <summary>The threshold a new retreat starts with: below 30% of its health.</summary>
		public const int UsualThreshold = 30;

		/// <summary>The game's stat a retreat's threshold measures.</summary>
		public const string HurtStat = "#health_missing_percent";

		/// <summary>The id of the move skill retreating a unit: made from its id ("&lt;unit&gt; retreats when weak").</summary>
		public static string RetreatId(string unitId)
		{
			return AbilityFiles.IdFrom((unitId ?? "") + " retreats when weak");
		}

		/// <summary>Whether an ability's JSON decides for its unit itself (an OnThink list): a move skill.</summary>
		public static bool IsMoveSkill(OrderedJson ability)
		{
			return ability?["OnThink"] != null && ability["OnThink"].IsArray;
		}

		/// <summary>A move skill's OnThink actions in their order (each a one-key object: its type, its parameters).</summary>
		public static List<AiMoveAction> Actions(OrderedJson ability)
		{
			List<AiMoveAction> found = new List<AiMoveAction>();
			OrderedJson list = ability?["OnThink"];
			if (list == null || !list.IsArray)
			{
				return found;
			}
			for (int i = 0; i < list.Items.Count; i++)
			{
				OrderedJson item = list.Items[i];
				if (item == null || !item.IsObject || item.Members.Count == 0)
				{
					continue;
				}
				KeyValuePair<string, OrderedJson> action = item.Members[0];
				found.Add(new AiMoveAction { Index = i, Type = action.Key, Params = action.Value != null && action.Value.IsObject ? action.Value : null });
			}
			return found;
		}

		/// <summary>A copy of an ability's JSON with one OnThink action's parameter set (null or empty: taken out), everything else as it was.</summary>
		public static OrderedJson WithParam(OrderedJson ability, int index, string parameter, OrderedJson value)
		{
			OrderedJson copy = ability.Clone();
			OrderedJson list = copy["OnThink"];
			if (list == null || !list.IsArray || index < 0 || index >= list.Items.Count || !list.Items[index].IsObject || list.Items[index].Members.Count == 0)
			{
				return copy;
			}
			OrderedJson item = list.Items[index];
			string type = item.Members[0].Key;
			OrderedJson parameters = item.Members[0].Value != null && item.Members[0].Value.IsObject ? item.Members[0].Value : null;
			if (parameters == null)
			{
				parameters = OrderedJson.Object();
				item.Set(type, parameters);
			}
			if (value == null || (value.IsString && value.Text.Length == 0))
			{
				parameters.Remove(parameter);
			}
			else
			{
				parameters.Set(parameter, value);
			}
			return copy;
		}

		/// <summary>The JSON of a move skill retreating its unit when its health is below a threshold (a percent of its most): the game's RetreatIfWeakAI over as far as it can still walk, its brain (AIBrainRetreat) worth 10 (more than an ability's usual 2 to 5, so a hurt unit retreats before it strikes) once its unit misses (100 - threshold)% of its health, preferring hexes away from enemies.</summary>
		public static OrderedJson Retreat(int threshold)
		{
			AiBrain brain = AiBrain.New(10,
				(HurtPart, AiBrain.Consideration("UnitStat", "Linear|1000|1|0|0.99", ("Stat", OrderedJson.String(HurtStat)), ("Min", AiBrain.Number(0)), ("Max", AiBrain.Number(MaxOf(threshold))), ("Owner", AiBrain.Number(1)))),
				(AwayPart, AiBrain.Consideration("InfluenceMap", "Linear|-0.5|1|1|0", ("MapId", OrderedJson.String("#Enemies")), ("Min", AiBrain.Number(0)), ("Max", AiBrain.Number(5)))));
			OrderedJson action = OrderedJson.Object().Set(RetreatAction, OrderedJson.Object().Set("MaxDistance", "stat(%CASTER, #walkSpeedAvailable)").Set("BrainId", "#" + RetreatBrain));
			return OrderedJson.Object()
				.Set("AbilityBehavior", "MELEE")
				.Set("AbilityTeamFilter", "TEAM_ENEMY")
				.Set("AbilityCastRange", OrderedJson.NumberText("999"))
				.Set("AbilityCooldown", OrderedJson.NumberText("0"))
				.Set("AbilityAPCost", OrderedJson.NumberText("0"))
				.Set("AnimationID", "Attack")
				.Set("AbilitySpecial", OrderedJson.Object())
				.Set("OnThink", OrderedJson.Array(action))
				.Set(AbilityJson.BrainPrefix + RetreatBrain, brain.Json);
		}

		/// <summary>A retreat's threshold (a percent of its unit's health) when an ability's JSON is one retreating its unit as Mod Studio writes it (a RetreatIfWeakAI whose brain's threshold part reads the health it misses against a number), else null.</summary>
		public static int? ThresholdOf(OrderedJson ability)
		{
			AiMoveAction retreat = Actions(ability).FirstOrDefault(a => a.Type == RetreatAction);
			AiBrain brain = retreat?.BrainField == null ? null : AiBrain.Read(ability[retreat.BrainField]);
			AiConsideration hurt = brain?.Considerations.FirstOrDefault(c => c.Type == "UnitStat" && c.Param("Stat") == HurtStat);
			if (hurt == null || !double.TryParse(hurt.Param("Max"), NumberStyles.Float, CultureInfo.InvariantCulture, out double max))
			{
				return null;
			}
			return (int)Math.Round((1 - max) * 100);
		}

		/// <summary>Whether an ability's JSON retreats its unit (a RetreatIfWeakAI among its OnThink actions), Mod Studio's or another.</summary>
		public static bool Retreats(OrderedJson ability)
		{
			return Actions(ability).Any(a => a.Type == RetreatAction);
		}

		/// <summary>A copy of a retreat's JSON with another threshold (its threshold part's Max), everything else as it was; unchanged when it isn't one Mod Studio writes.</summary>
		public static OrderedJson WithThreshold(OrderedJson ability, int threshold)
		{
			AiMoveAction retreat = Actions(ability).FirstOrDefault(a => a.Type == RetreatAction);
			AiBrain brain = retreat?.BrainField == null ? null : AiBrain.Read(ability[retreat.BrainField]);
			AiConsideration hurt = brain?.Considerations.FirstOrDefault(c => c.Type == "UnitStat" && c.Param("Stat") == HurtStat);
			if (hurt == null)
			{
				return ability.Clone();
			}
			return ability.Clone().Set(retreat.BrainField, brain.WithParam(hurt.Name, "Max", AiBrain.Number(MaxOf(threshold))).Json);
		}

		/// <summary>Writes the move skill retreating a unit into its mod (RetreatId: a new one, or the one there with its threshold changed and the rest as it was), a new one named in a language when a name is given (its SKILL_&lt;id&gt;_NAME in the mod's strings); whole or not at all (ModChangeBlocked when a file can't be written); returns its id.</summary>
		public static string WriteRetreat(string modRoot, string unitId, int threshold, string name = null, string language = null)
		{
			string id = RetreatId(unitId);
			AbilityDraft there = AbilityFiles.Load(modRoot, id);
			OrderedJson json = there?.Original != null && ThresholdOf(there.Original).HasValue ? WithThreshold(there.Original, threshold) : Retreat(threshold);
			AbilityDraft draft = AbilityJson.Read(id, json.Detached());
			(string file, string text) = AbilityFiles.Saved(modRoot, draft);
			Dictionary<string, string> writes = new Dictionary<string, string> { [file] = text };
			if (there == null && !string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(language))
			{
				foreach (KeyValuePair<string, string> table in AbilityFiles.Texts(modRoot, language, new Dictionary<string, string> { [draft.NameKey] = name }))
				{
					writes[table.Key] = table.Value;
				}
			}
			ModChange.Run(writes.Keys, null, modRoot, change =>
			{
				foreach (KeyValuePair<string, string> write in writes)
				{
					change.Write(write.Key, write.Value);
				}
			});
			return id;
		}

		/// <summary>A threshold kept to what a unit can be: 1 to 99 percent.</summary>
		public static int Clamp(int threshold)
		{
			return Math.Max(1, Math.Min(99, threshold));
		}

		private static double MaxOf(int threshold)
		{
			return Math.Round(1 - Clamp(threshold) / 100.0, 4);
		}
	}
}
