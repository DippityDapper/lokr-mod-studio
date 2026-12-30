using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Ai
{
	/// <summary>What an ability's AI goes for, in a word the screens turn into a sentence: nothing (no AI: enemies never use it), never on its own (a weight of 0, or nothing switched on), the nearest or farthest in reach, the enemy closest to dying, the ally missing the most health, someone without its status (first, and again when it wears off), where its area takes the most, anyone at random, or rules of its own.</summary>
	public enum AiFocus
	{
		None,
		Never,
		Broken,
		Nearest,
		Farthest,
		Weakest,
		MostHurt,
		WithoutStatus,
		MostInArea,
		Random,
		Own
	}

	/// <summary>What an AI goes for (AiFocus), whether its ability helps (aimed at allies: "the nearest ally"), and the consideration types it looks at (for a brain of its own).</summary>
	public sealed class AiGist
	{
		/// <summary>What it goes for.</summary>
		public AiFocus Focus;

		/// <summary>Whether the ability is aimed at allies.</summary>
		public bool Helps;

		/// <summary>The preset it is exactly, or null.</summary>
		public AiPreset? Preset;

		/// <summary>The consideration types it looks at, switched-on ones in their order, each once.</summary>
		public List<string> Looks = new List<string>();
	}

	/// <summary>An AI's gist (AiGist) as the screens sum it up ("Uses Fire Slash on the nearest enemy in reach"): a preset's own, else read from its considerations as the game's brains are written: how much health its target misses (the enemy closest to dying, or for a helping ability the ally missing the most), how many its area takes, a status its target mustn't have, its distance (falling: the nearest; rising: the farthest), only random; any other mix its own rules.</summary>
	public static class AiSummary
	{
		/// <summary>The gist of a brain for an ability that helps (aimed at allies) or not; a brain the game can't read is Broken, none None.</summary>
		public static AiGist Of(AiBrain brain, bool helps)
		{
			AiGist gist = new AiGist { Helps = helps };
			if (brain == null)
			{
				gist.Focus = AiFocus.None;
				return gist;
			}
			List<AiConsideration> used = brain.Used;
			gist.Looks = used.Select(c => c.Type ?? "").Distinct().ToList();
			gist.Preset = AiPresets.Which(brain);
			if (!AiTypes.Readable(brain))
			{
				gist.Focus = AiFocus.Broken;
				return gist;
			}
			if (used.Count == 0 || (brain.Weight ?? 0) <= 0)
			{
				gist.Focus = AiFocus.Never;
				return gist;
			}
			if (gist.Preset.HasValue)
			{
				AiFocus focus = FocusOf(gist.Preset.Value);
				gist.Focus = focus == AiFocus.Weakest || focus == AiFocus.MostHurt ? (helps ? AiFocus.MostHurt : AiFocus.Weakest) : focus;
				return gist;
			}
			gist.Focus = Read(used, helps);
			return gist;
		}

		/// <summary>What a preset goes for.</summary>
		public static AiFocus FocusOf(AiPreset preset)
		{
			switch (preset)
			{
				case AiPreset.Finisher:
					return AiFocus.Weakest;
				case AiPreset.Healer:
					return AiFocus.MostHurt;
				case AiPreset.Distance:
					return AiFocus.Farthest;
				case AiPreset.Buff:
					return AiFocus.WithoutStatus;
				case AiPreset.Area:
					return AiFocus.MostInArea;
				case AiPreset.Never:
					return AiFocus.Never;
				default:
					return AiFocus.Nearest;
			}
		}

		private static AiFocus Read(List<AiConsideration> used, bool helps)
		{
			if (used.Any(c => c.Type == "HealthMissingRelativeToValue" && Rises(c)))
			{
				return helps ? AiFocus.MostHurt : AiFocus.Weakest;
			}
			if (used.Any(c => c.Type == "UnitsAffected" && Rises(c)))
			{
				return AiFocus.MostInArea;
			}
			if (used.Any(c => c.Type == "TargetHasModifier" && Falls(c)))
			{
				return AiFocus.WithoutStatus;
			}
			AiConsideration distance = used.FirstOrDefault(c => c.Type == "DistanceToTarget" || c.Type == "PathDistance");
			if (distance != null && used.All(c => c == distance || c.Type == "Random" || c.Type == "DistanceToTarget" || c.Type == "PathDistance"))
			{
				return Falls(distance) ? AiFocus.Nearest : Rises(distance) ? AiFocus.Farthest : AiFocus.Own;
			}
			if (used.All(c => c.Type == "Random"))
			{
				return AiFocus.Random;
			}
			return AiFocus.Own;
		}

		/// <summary>Whether a consideration's curve gives more at a measure of 1 than of 0.</summary>
		public static bool Rises(AiConsideration consideration)
		{
			AiCurve curve = consideration.Curve;
			return curve != null && curve.Eval(1f) > curve.Eval(0f) + 0.001f;
		}

		/// <summary>Whether a consideration's curve gives less at a measure of 1 than of 0.</summary>
		public static bool Falls(AiConsideration consideration)
		{
			AiCurve curve = consideration.Curve;
			return curve != null && curve.Eval(1f) < curve.Eval(0f) - 0.001f;
		}
	}
}
