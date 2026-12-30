using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;

namespace Lokr.Studio.Ai
{
	/// <summary>The kit's starting AIs (AIBrains.Presets, friction 2026-12-21), each built from considerations the game's own brains use: the nearest enemy first, the enemy closest to dying, the ally missing the most health, the farthest enemy in reach, first and again when its status wears off, where its area takes the most, and never on its own (only when a script casts it).</summary>
	public enum AiPreset
	{
		Closest,
		Finisher,
		Healer,
		Distance,
		Buff,
		Area,
		Never
	}

	/// <summary>The presets' brains, made exactly as the kit makes them (its weights, consideration names, curves and parameters), the preset a brain is, and the one a new ability of a kind starts with.</summary>
	public static class AiPresets
	{
		/// <summary>The presets in the order offered.</summary>
		public static readonly IReadOnlyList<AiPreset> Offered = new[] { AiPreset.Closest, AiPreset.Finisher, AiPreset.Healer, AiPreset.Distance, AiPreset.Buff, AiPreset.Area, AiPreset.Never };

		/// <summary>The modifier name the buff preset names when the ability adds none, as the kit's.</summary>
		public const string NoModifier = "its_modifier";

		/// <summary>A preset's brain (the buff's names modifier: the ability's own, else NoModifier).</summary>
		public static AiBrain Make(AiPreset preset, string modifier = null)
		{
			switch (preset)
			{
				case AiPreset.Finisher:
					return AiBrain.New(2.5, ("Weakest first", AiBrain.Consideration("HealthMissingRelativeToValue", "Linear|0.8|1|0.2|0")), ("Prefers the closest", AiBrain.Consideration("DistanceToTarget", "Linear|-0.2|1|1|0", ("MaxRange", AiBrain.Number(10)))));
				case AiPreset.Healer:
					return AiBrain.New(3, ("Hurt allies only", AiBrain.Consideration("HealthMissingRelativeToValue", "Linear|2.5|1|-0.25|0")));
				case AiPreset.Distance:
					return AiBrain.New(2.3, ("Farthest first", AiBrain.Consideration("DistanceToTarget", "Linear|0.6|1|0.4|0", ("MaxRange", OrderedJson.String("expr(%AbilityCastRange)")))));
				case AiPreset.Buff:
					return AiBrain.New(5, ("Not while it has it", AiBrain.Consideration("TargetHasModifier", "Linear|-1|1|1|0", ("ModifierName", OrderedJson.String(string.IsNullOrEmpty(modifier) ? NoModifier : modifier)))));
				case AiPreset.Area:
					return AiBrain.New(2.6, ("Hits the most enemies", AiBrain.Consideration("UnitsAffected", "Linear|1|1|0|0", ("TeamFilter", OrderedJson.String("TEAM_ENEMY")), ("Max", AiBrain.Number(4)))));
				case AiPreset.Never:
					return AiBrain.New(0, ("Never", AiBrain.Consideration("Random", "Linear|0|1|1|0")));
				default:
					return AiBrain.New(2, ("Closest first", AiBrain.Consideration("DistanceToTarget", "Linear|-0.5|1|1|0", ("MaxRange", AiBrain.Number(10)))));
			}
		}

		/// <summary>The preset a brain is exactly (the buff's whatever modifier it names), or null for a brain of its own.</summary>
		public static AiPreset? Which(AiBrain brain)
		{
			if (brain == null)
			{
				return null;
			}
			string modifier = brain.Considerations.FirstOrDefault(c => c.Type == "TargetHasModifier")?.Param("ModifierName");
			foreach (AiPreset preset in Offered)
			{
				if (Make(preset, modifier).SameAs(brain))
				{
					return preset;
				}
			}
			return null;
		}

		/// <summary>Whether a preset's brain looks at its target unit (the finisher's, the healer's, the buff's), which an ability aimed at a hex hasn't.</summary>
		public static bool LooksAtTarget(AiPreset preset)
		{
			return preset == AiPreset.Finisher || preset == AiPreset.Healer || preset == AiPreset.Buff;
		}

		/// <summary>The preset a new ability starts with, from what it does: a heal the healer, a status first and again when it wears off, an area attack where it takes the most, any other (a strike, a shot, a push, a pull, a dash) the nearest enemy first; for one aimed at a hex never one that looks at its target (it has none): where its area takes the most enemies, the nearest for one that helps.</summary>
		public static AiPreset For(AbilityDraft draft)
		{
			if (draft == null)
			{
				return AiPreset.Closest;
			}
			AiPreset usual = Usual(draft);
			if (LooksAtTarget(usual) && AiAbility.AimsAtHex(draft))
			{
				return AiLookup.Helps(draft) ? AiPreset.Closest : AiPreset.Area;
			}
			return usual;
		}

		private static AiPreset Usual(AbilityDraft draft)
		{
			switch (draft.Kind)
			{
				case AbilityKind.Heal:
					return AiPreset.Healer;
				case AbilityKind.Status:
					return AiPreset.Buff;
				case AbilityKind.Blast:
					return draft.Target == AbilityTarget.EveryAlly ? AiPreset.Buff : AiPreset.Area;
				default:
					return draft.Target == AbilityTarget.EveryEnemy ? AiPreset.Area : AiPreset.Closest;
			}
		}
	}
}
