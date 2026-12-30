using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lokr.Studio.Abilities
{
	/// <summary>Who a teleport moves and where: its user to the hex aimed at, its user next to the unit aimed at, or that unit next to its user.</summary>
	public enum TeleportHow
	{
		ToHex,
		ToTarget,
		Bring
	}

	/// <summary>What a following effect's condition asks: whether its unit has a status, whether it has less health than a number, or a pick at random between it and its other effect.</summary>
	public enum ConditionKind
	{
		HasStatus,
		HealthBelow,
		Chance
	}

	/// <summary>When a following effect happens ("if it has a burn", "if it has less than 5 health", one of two at random), about the unit the effect is on.</summary>
	public sealed class EffectCondition
	{
		/// <summary>What it asks.</summary>
		public ConditionKind Kind;

		/// <summary>The status asked about (HasStatus).</summary>
		public StatusKind Status = StatusKind.Burn;

		/// <summary>A status asked about by its modifier's id instead, or null: Status.</summary>
		public string StatusId;

		/// <summary>The health asked about (HealthBelow).</summary>
		public int Value = 5;

		/// <summary>A condition of this kind with its usual values.</summary>
		public static EffectCondition Of(ConditionKind kind)
		{
			return new EffectCondition { Kind = kind };
		}

		/// <summary>A copy.</summary>
		public EffectCondition Clone()
		{
			return (EffectCondition)MemberwiseClone();
		}

		/// <summary>"HasStatus Burn", "HealthBelow 5", "Chance", for comparing and logs.</summary>
		public string Describe()
		{
			switch (Kind)
			{
				case ConditionKind.HasStatus:
					return "HasStatus " + (StatusId ?? Status.ToString());
				case ConditionKind.HealthBelow:
					return "HealthBelow " + Value;
				default:
					return "Chance";
			}
		}
	}

	/// <summary>A stat a status changes while it is on: added to (+2 armor) or multiplied (×1.5 damage), by the unit files' names (CharacterStats).</summary>
	public sealed class StatusStat
	{
		/// <summary>The stat's name (armor_max, baseDamage, walkSpeed, ...).</summary>
		public string Stat;

		/// <summary>What is added, or what it is multiplied by.</summary>
		public double Value;

		/// <summary>Whether it multiplies (PropertiesMult) rather than adds (PropertiesAdd).</summary>
		public bool Times;

		/// <summary>A copy.</summary>
		public StatusStat Clone()
		{
			return (StatusStat)MemberwiseClone();
		}

		/// <summary>"armor_max +2", "baseDamage x1.5".</summary>
		public override string ToString()
		{
			return Stat + (Times ? " x" : " +") + Value.ToString("R", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>What a status (a modifier the game puts on a unit) is while it is on, as the status card and an always-on ability edit it: its icon, an effect shown on its unit, stats added or multiplied, states (can't be knocked back, ...), what it does at the start of each of its unit's turns (heals it, or hurts it) and when its unit is hit (hurts the hitter back, or heals it). Its every other field and event stays in the Advanced view (a modifier with any is beyond the card).</summary>
	public sealed class StatusBody
	{
		/// <summary>The stat armor is (armor_max: a pool physical damage drains first).</summary>
		public const string ArmorStat = "armor_max";

		/// <summary>The states the card offers as switches, in order (the game's, CharacterVocabulary's).</summary>
		public static readonly IReadOnlyList<string> CardStates = new[] { "CANT_BE_KNOCKED_BACK", "CANT_BE_STUNNED", "CANT_BE_FROZEN", "CANT_BE_ROOTED", "CANT_BE_ASLEEP", "CANT_BE_POISONED", "CANT_BE_BLED", "CANT_BE_BURNT", "NON_TARGETABLE", "ROOTED", "WALKING_ENDS_TURN" };

		/// <summary>The priority a new status's icon is written with (the game's own statuses' usual).</summary>
		public const int UsualIconPriority = 50;

		/// <summary>Its icon (the game's or a mod's), or null.</summary>
		public string Icon;

		/// <summary>Where its icon goes among a unit's others (IconPriority: higher first).</summary>
		public int IconPriority = UsualIconPriority;

		/// <summary>The effect shown on its unit while it is on (EffectName), or null.</summary>
		public string Effect;

		/// <summary>The stats it changes, in order.</summary>
		public List<StatusStat> Stats = new List<StatusStat>();

		/// <summary>The states it turns on, in order.</summary>
		public List<string> States = new List<string>();

		/// <summary>What it does at the start of each of its unit's turns (a heal of its unit, or damage to it), or null.</summary>
		public AbilityEffect EachTurn;

		/// <summary>What it does when its unit is hit (damage back to the hitter, or a heal of its unit), or null.</summary>
		public AbilityEffect WhenHit;

		/// <summary>Whether it stays on its unit when it dies (StayOnDeath).</summary>
		public bool StaysOnDeath;

		/// <summary>Its each turn and when hit effects, those it has.</summary>
		public IEnumerable<AbilityEffect> Effects => new[] { EachTurn, WhenHit }.Where(e => e != null);

		/// <summary>A copy.</summary>
		public StatusBody Clone()
		{
			StatusBody copy = (StatusBody)MemberwiseClone();
			copy.Stats = Stats.Select(s => s.Clone()).ToList();
			copy.States = States.ToList();
			copy.EachTurn = EachTurn?.Clone();
			copy.WhenHit = WhenHit?.Clone();
			return copy;
		}

		/// <summary>Makes its parts fit: each stat named once, states once each, each turn a heal or damage and when hit damage or a heal, both on its own unit, with no condition.</summary>
		public void Fix()
		{
			Stats = Stats.Where(s => !string.IsNullOrEmpty(s.Stat)).GroupBy(s => (s.Stat, s.Times)).Select(g => g.Last()).ToList();
			States = States.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
			foreach (AbilityEffect effect in Effects)
			{
				if (effect.What != EffectKind.Heal && effect.What != EffectKind.Damage)
				{
					effect.What = EffectKind.Damage;
				}
				effect.Who = EffectWho.Caster;
				effect.If = null;
				effect.Otherwise = null;
				if (effect.Amount.FromAttack)
				{
					effect.Amount = AbilityAmount.Flat(Math.Max(1, effect.Amount.Value));
				}
			}
		}

		/// <summary>Whether it does nothing at all.</summary>
		public bool Empty => Stats.Count == 0 && States.Count == 0 && EachTurn == null && WhenHit == null && string.IsNullOrEmpty(Effect);

		/// <summary>Its values as text, for comparing and logs.</summary>
		public string Describe()
		{
			List<string> parts = new List<string>();
			parts.AddRange(Stats.Select(s => s.ToString()));
			parts.AddRange(States);
			if (EachTurn != null)
			{
				parts.Add("each turn " + EachTurn.Describe());
			}
			if (WhenHit != null)
			{
				parts.Add("when hit " + WhenHit.Describe());
			}
			if (!string.IsNullOrEmpty(Icon))
			{
				parts.Add("icon " + Icon);
			}
			if (!string.IsNullOrEmpty(Effect))
			{
				parts.Add("effect " + Effect);
			}
			if (StaysOnDeath)
			{
				parts.Add("stays on death");
			}
			return string.Join(", ", parts);
		}
	}

	/// <summary>A status of the mod's own, as its card shows it: its modifier's id (shared by every ability: any applies it by id) and what it is while on (StatusBody); its name and description are the mod's texts COMBAT_MODIFIER_&lt;id&gt;_TITLE and _DESCRIPTION.</summary>
	public sealed class StatusCard
	{
		/// <summary>Its modifier's id.</summary>
		public string Id;

		/// <summary>What it is while on.</summary>
		public StatusBody Body = new StatusBody();

		/// <summary>Its name's text key (the game's).</summary>
		public string NameKey => NameKeyOf(Id);

		/// <summary>Its description's text key (the game's).</summary>
		public string DescriptionKey => "COMBAT_MODIFIER_" + Id + "_DESCRIPTION";

		/// <summary>A status's name's text key by its modifier's id.</summary>
		public static string NameKeyOf(string id)
		{
			return "COMBAT_MODIFIER_" + id + "_TITLE";
		}

		/// <summary>A copy.</summary>
		public StatusCard Clone()
		{
			return new StatusCard { Id = Id, Body = Body.Clone() };
		}
	}
}
