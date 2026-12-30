using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;

namespace Lokr.Studio.Characters
{
	/// <summary>One part of an effect as the game shows it on a unit (an FXMega action): the moment it starts on (its create event; "start" for at once), the moment it stops on (its remove event, or none), the attach point it shows at, and whether it shows something (art) or plays a sound.</summary>
	public sealed class EffectPart
	{
		public string Start;

		public string Stop;

		public string Point;

		public bool Shows;

		public bool Sounds;
	}

	/// <summary>One animation of a body as the fight asks it of the unit's view, by the fight's name: how the body has it (StageAnimationKinds' codes: own, mapped, fallback, missing), the body's animation that really plays (a flipbook's stand-in plays one it draws: its Attack for a SpecialAttack it lacks), the moments it fires (null when not known: a view's own controller that isn't the body's frames) and the attach points on its frames, and whether the body draws it itself (its timing can be changed).</summary>
	public sealed class BodyAnimation
	{
		public string Name;

		public string Kind;

		public string Plays;

		public List<string> Moments;

		public List<string> Points = new List<string>();

		public bool Drawn;
	}

	/// <summary>What a character's body has, as the stage drew it, for checking what its abilities need of it (BodyNeedChecks): its animations by the fight's names, every attach point on it, whether it is the mod's own art (a flipbook or rig whose points and timing can be changed) drawn from an art file (which can be opened to draw an animation), and whether its animations can be set to play as the game's (Plays as).</summary>
	public sealed class BodyFacts
	{
		public Dictionary<string, BodyAnimation> Animations = new Dictionary<string, BodyAnimation>(StringComparer.Ordinal);

		public List<string> Points = new List<string>();

		public bool OwnArt;

		public bool ArtFile;

		public bool Roles;

		/// <summary>An animation by the fight's name, or null when the view can't be asked for it.</summary>
		public BodyAnimation Animation(string name)
		{
			return name != null && Animations.TryGetValue(name, out BodyAnimation found) ? found : null;
		}

		/// <summary>Whether the body has an attach point by name.</summary>
		public bool HasPoint(string point)
		{
			return Points.Contains(point);
		}
	}

	/// <summary>What an ability needs of its caster's body, read from its JSON as the game reads it (its parents' through InheritsFrom): the animation it is cast with (AnimationID; none for a trait or NOANIMATION), whether it does something on its strike (OnAbilityAction), the attach points its shots start from on the caster (unitPosition(%SOURCE or %CASTER, #Point)), its cast effect (CastFXId) and the moments its steps wait for by name (OnAbilityCustomEvent's equal(%customEvent, #Moment)).</summary>
	public sealed class AbilityNeeds
	{
		public string Ability;

		public string Animation;

		public bool Strikes;

		public List<string> ShotPoints = new List<string>();

		public string CastEffect;

		public List<string> OwnMoments = new List<string>();

		/// <summary>The other animations it plays on its user (its steps' PlayActivityAnimation and PlayAnimation, its modifiers' AnimationOverride: CharacterAnimations), by name.</summary>
		public List<string> Steps = new List<string>();

		private static readonly Regex CasterPoint = new Regex(@"unitPosition\s*\(\s*%(?:SOURCE|CASTER)\s*,\s*#?(\w+)\s*\)");

		private static readonly Regex CustomMoment = new Regex(@"%customEvent\s*,\s*#(\w+)|#(\w+)\s*,\s*%customEvent");

		/// <summary>The AnimationIDs that name no animation (the unit stands, on purpose).</summary>
		public static readonly string[] NotAnimations = { "NOANIMATION", "STANDIN" };

		/// <summary>An ability's needs by id (abilityOf finds an ability's JSON: the mod's, else the game's; modifierOf a modifier's by name, for the animations its modifiers play), or null when it isn't found.</summary>
		public static AbilityNeeds Of(string abilityId, Func<string, JSONNode> abilityOf, Func<string, JSONNode> modifierOf = null)
		{
			List<JSONNode> chain = Chain(abilityId, abilityOf);
			if (chain.Count == 0)
			{
				return null;
			}
			AbilityNeeds needs = new AbilityNeeds { Ability = abilityId };
			needs.Steps = CharacterAnimations.Of(abilityId, abilityOf, modifierOf).Where(a => a.Use != AnimationUse.Cast).Select(a => a.Name).Distinct(StringComparer.Ordinal).ToList();
			string behavior = Field(chain, "AbilityBehavior")?.Value ?? "";
			bool passive = behavior.Split('|').Any(f => f.Trim() == "PASSIVE");
			string animation = Field(chain, "AnimationID")?.Value;
			needs.Animation = passive || string.IsNullOrWhiteSpace(animation) || NotAnimations.Contains(animation.Trim()) ? null : animation.Trim();
			if (needs.Animation == null)
			{
				return needs;
			}
			JSONNode strike = Field(chain, "OnAbilityAction");
			needs.Strikes = strike != null && strike.IsArray && strike.Children.Any(a => a != null && a.IsObject && a.Linq.Any(m => !m.Key.StartsWith("#", StringComparison.Ordinal)));
			string effect = Field(chain, "CastFXId")?.Value;
			needs.CastEffect = string.IsNullOrWhiteSpace(effect) ? null : effect.Trim();
			foreach (JSONNode ability in chain)
			{
				foreach (string text in Strings(ability, false))
				{
					foreach (Match point in CasterPoint.Matches(text))
					{
						if (!needs.ShotPoints.Contains(point.Groups[1].Value))
						{
							needs.ShotPoints.Add(point.Groups[1].Value);
						}
					}
				}
			}
			JSONNode custom = Field(chain, "OnAbilityCustomEvent");
			foreach (string text in Strings(custom, false))
			{
				foreach (Match moment in CustomMoment.Matches(text))
				{
					string name = moment.Groups[1].Success ? moment.Groups[1].Value : moment.Groups[2].Value;
					if (!needs.OwnMoments.Contains(name))
					{
						needs.OwnMoments.Add(name);
					}
				}
			}
			return needs;
		}

		/// <summary>An ability and the ones it inherits from, nearest first (at most 20, a loop cut).</summary>
		private static List<JSONNode> Chain(string abilityId, Func<string, JSONNode> abilityOf)
		{
			List<JSONNode> chain = new List<JSONNode>();
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			for (string id = abilityId; id != null && chain.Count < 20 && seen.Add(id);)
			{
				JSONNode ability = abilityOf?.Invoke(id);
				if (CharacterJson.Missing(ability) || !ability.IsObject)
				{
					break;
				}
				chain.Add(ability);
				id = ability.HasKey("InheritsFrom") ? ability["InheritsFrom"].Value : null;
			}
			return chain;
		}

		/// <summary>A field as the game reads it: the nearest ability's in the chain that has it.</summary>
		private static JSONNode Field(List<JSONNode> chain, string key)
		{
			JSONNode found = chain.FirstOrDefault(a => a.HasKey(key));
			return found == null ? null : found[key];
		}

		/// <summary>Every text in a JSON node (its values, not its keys), those under a switched-off key (#...) left out, its Modifiers too when asked.</summary>
		private static IEnumerable<string> Strings(JSONNode node, bool modifiers)
		{
			if (CharacterJson.Missing(node))
			{
				yield break;
			}
			if (node.IsArray)
			{
				foreach (JSONNode child in node.Children)
				{
					foreach (string text in Strings(child, modifiers))
					{
						yield return text;
					}
				}
				yield break;
			}
			if (node.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> member in node.Linq.Where(m => !m.Key.StartsWith("#", StringComparison.Ordinal) && (modifiers || m.Key != "Modifiers")))
				{
					foreach (string text in Strings(member.Value, modifiers))
					{
						yield return text;
					}
				}
				yield break;
			}
			yield return node.Value;
		}
	}
}
