using System;
using System.Collections.Generic;
using Ironhide.Legends.Model.Game.Units;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The unit an ability is tried by: its unit id, its name as the game or its mod writes it, its Damage (an attack's damage: baseDamage times bonusDamageMultiplier plus extraDamage), its action points a turn, its body's rig and its body's animations and what it has (its moments and points) once the stage has drawn it (null before).</summary>
	public sealed class AbilityCaster
	{
		/// <summary>The base game's melee hero at level 1, who tries abilities when no caster is given.</summary>
		public const string Gerald = "RLHumanGeraldLightSeekerLvl1";

		/// <summary>The unit id.</summary>
		public string UnitId;

		/// <summary>Its name, as the game or its mod writes it (the unit id when it has none).</summary>
		public string Name;

		/// <summary>Its Damage, or null when not known.</summary>
		public int? Damage;

		/// <summary>Its action points a turn.</summary>
		public int ActionPoints = 2;

		/// <summary>The animations its body plays, or null before the stage has drawn it.</summary>
		public IReadOnlyCollection<string> Animations;

		/// <summary>Its body's rig name (MetaExo), or null when not known.</summary>
		public string Rig;

		/// <summary>What its body has (its animations as the fight asks them, their moments, its points: StageBodyFacts), or null before the stage has drawn it.</summary>
		public Lokr.Studio.Characters.BodyFacts Body;

		/// <summary>A caster of this content's unit, or null when the content has none of that id.</summary>
		public static AbilityCaster Of(StudioContent content, string unitId)
		{
			UnitDefinition definition = content?.Unit(unitId);
			if (definition == null)
			{
				return null;
			}
			CatalogueUnit unit = content.Catalogue.Unit(unitId);
			string name = unit != null ? content.Catalogue.Text(unit.nameKey) : null;
			return new AbilityCaster
			{
				UnitId = unitId,
				Name = string.IsNullOrEmpty(name) ? unitId : name,
				Rig = definition.metaExo,
				Damage = DamageOf(definition.stats),
				ActionPoints = definition.stats != null && definition.stats.TryGetValue("actionPointsMax", out float points) ? Mathf.RoundToInt(points) : 2
			};
		}

		/// <summary>An attack's damage from a unit's stats (baseDamage times bonusDamageMultiplier plus extraDamage), or null without baseDamage.</summary>
		public static int? DamageOf(IReadOnlyDictionary<string, float> stats)
		{
			if (stats == null || !stats.TryGetValue("baseDamage", out float damage))
			{
				return null;
			}
			float multiplier = stats.TryGetValue("bonusDamageMultiplier", out float m) && m > 0f ? m : 1f;
			float extra = stats.TryGetValue("extraDamage", out float e) ? e : 0f;
			return Mathf.RoundToInt(damage * multiplier + extra);
		}

		/// <summary>DamageOf for a unit definition's stats dictionary.</summary>
		public static int? DamageOf(Dictionary<string, float> stats)
		{
			return DamageOf((IReadOnlyDictionary<string, float>)stats);
		}
	}
}
