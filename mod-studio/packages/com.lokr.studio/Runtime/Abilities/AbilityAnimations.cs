using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Abilities
{
	/// <summary>The animation an ability plays by default for its user: a shot's is a throw or a cast, never the melee swing when its user has better (its own ranged attack's animation, else a cast, else Attack); used for a new shot's sentence and the effects screen's projectile preview.</summary>
	public static class AbilityAnimations
	{
		/// <summary>The game's melee attack, every body's.</summary>
		public const string Attack = "Attack";

		/// <summary>The casts a shot plays when its user has no ranged attack of its own, in the order tried.</summary>
		public static readonly string[] Casts = { "SpellCastA", "SpellCastB", "SpellCastC", "SpellCastD" };

		/// <summary>The animation a shot plays by default for a unit of a content whose body plays these animations (null: not known yet): the animation of its own ranged harming ability (its default attack first) when its body has it, else its first cast, else Attack.</summary>
		public static string ForShot(StudioContent content, string unitId, IReadOnlyCollection<string> bodyAnimations)
		{
			string own = OwnRanged(content, unitId, bodyAnimations);
			if (own != null)
			{
				return own;
			}
			if (bodyAnimations == null)
			{
				return Attack;
			}
			return Casts.FirstOrDefault(bodyAnimations.Contains) ?? Attack;
		}

		/// <summary>The animation of a unit's own ranged harming ability (its default attack first) when its body has it, or null.</summary>
		private static string OwnRanged(StudioContent content, string unitId, IReadOnlyCollection<string> bodyAnimations)
		{
			CatalogueUnit unit = content?.Catalogue?.Unit(unitId);
			if (unit == null)
			{
				return null;
			}
			IEnumerable<string> ids = new[] { unit.defaultAbility }.Concat(unit.abilities ?? new List<string>()).Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal);
			foreach (string id in ids)
			{
				CatalogueAbility ability = content.Catalogue.Ability(id);
				if (ability == null || string.IsNullOrEmpty(ability.animation) || ability.hints == null)
				{
					continue;
				}
				if (ability.hints.Contains(AbilityHints.Ranged) && ability.hints.Contains(AbilityHints.Harms) && !ability.hints.Contains(AbilityHints.Trait) && (bodyAnimations == null || bodyAnimations.Contains(ability.animation)))
				{
					return ability.animation;
				}
			}
			return null;
		}
	}
}
