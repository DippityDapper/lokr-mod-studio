using System;
using System.Collections.Generic;
using System.Globalization;

namespace Lokr.Studio.Characters
{
	/// <summary>The kinds of damage a hit deals, as the game's damage types: physical (armor first, then health), magic and true (straight to health), armor (armor only).</summary>
	public enum DamageKind
	{
		Physical,
		Magic,
		True,
		Armor
	}

	/// <summary>A fighter as the meaning lines need it: health, armor now and at most, armor regained at the start of each of its turns.</summary>
	public struct Fighter
	{
		public int Health;

		public int Armor;

		public int ArmorMax;

		public int ArmorPerTurn;

		/// <summary>A fighter at full health and armor.</summary>
		public static Fighter Fresh(double health, double armor, double armorPerTurn = 0)
		{
			int max = (int)Math.Round(Math.Max(0, armor));
			return new Fighter { Health = (int)Math.Round(Math.Max(0, health)), Armor = max, ArmorMax = max, ArmorPerTurn = (int)Math.Round(Math.Max(0, armorPerTurn)) };
		}

		/// <summary>A level's fighter at full health and armor (health_max, armor_max, armor_regen_per_turn).</summary>
		public static Fighter Of(CharacterLevel level)
		{
			return Fresh(level.Get(CharacterStats.Health) ?? 0, level.Get(CharacterStats.Armor) ?? 0, level.Get("armor_regen_per_turn") ?? 0);
		}
	}

	/// <summary>One hit's damage: from Min to Max (the game draws a whole number between them), of a kind.</summary>
	public struct Hit
	{
		public int Min;

		public int Max;

		public DamageKind Kind;

		/// <summary>A hit of exactly this damage.</summary>
		public static Hit Of(double damage, DamageKind kind = DamageKind.Physical)
		{
			int value = (int)Math.Round(Math.Max(0, damage));
			return new Hit { Min = value, Max = value, Kind = kind };
		}

		/// <summary>A hit from min to max damage.</summary>
		public static Hit Between(double min, double max, DamageKind kind = DamageKind.Physical)
		{
			int low = (int)Math.Round(Math.Max(0, Math.Min(min, max)));
			int high = (int)Math.Round(Math.Max(0, Math.Max(min, max)));
			return new Hit { Min = low, Max = high, Kind = kind };
		}
	}

	/// <summary>What one hit did: health and armor after it, armor broken and health lost.</summary>
	public struct HitResult
	{
		public int Health;

		public int Armor;

		public int ArmorBroken;

		public int HealthLost;
	}

	/// <summary>A line the workbench shows under a stat, as a code with values (CharacterWords words it): how many of an enemy's hits the character survives, how many hits it needs to defeat the enemy, how far it walks and reaches.</summary>
	public sealed class MeaningLine
	{
		/// <summary>The line's code (MeaningLines' codes).</summary>
		public string Code;

		/// <summary>Its values by name.</summary>
		public Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>A value by name, or null.</summary>
		public string this[string name] => Values.TryGetValue(name, out string value) ? value : null;
	}

	/// <summary>The meaning lines' codes.</summary>
	public static class MeaningLines
	{
		public const string Survives = "survives";
		public const string SurvivesRange = "survives_range";
		public const string Defeats = "defeats";
		public const string DefeatsRange = "defeats_range";
		public const string CantHurt = "cant_hurt";
		public const string Walks = "walks";
		public const string Reaches = "reaches";
	}

	/// <summary>Numbers turned into what they mean in a fight, by the game's damage rules (Unit.ProcessHitDamages, DoDamage): physical damage drains the armor pool first and the rest comes off health; magic and true damage come straight off health; armor damage only breaks armor; health stops at 0, which defeats. A unit regains armor_regen_per_turn armor (up to its armor_max) at the start of each of its turns. Damage an attack deals is attackDamage (baseDamage × bonusDamageMultiplier + extraDamage) as its ability says; the game's basic attacks draw it between their own min and max (Gerald's swing: attackDamage − 1 to + 1). Assumed, not modelled: dodges and misses (hit chance), statuses, damage reduction and shields, and more than one hit a turn unless asked.</summary>
	public static class CharacterMeaning
	{
		/// <summary>A hit that never defeats (no damage to health, ever): HitsToDefeat's answer for it.</summary>
		public const int Never = int.MaxValue;

		/// <summary>What one hit of this damage and kind does to a fighter with this health and armor.</summary>
		public static HitResult Apply(int health, int armor, int damage, DamageKind kind)
		{
			damage = Math.Max(0, damage);
			HitResult result = new HitResult { Health = health, Armor = armor };
			int toHealth = 0;
			if (kind == DamageKind.Physical || kind == DamageKind.Armor)
			{
				int broken = Math.Min(Math.Max(0, armor), damage);
				result.Armor = armor - broken;
				result.ArmorBroken = broken;
				toHealth = kind == DamageKind.Physical ? damage - broken : 0;
			}
			else
			{
				toHealth = damage;
			}
			result.Health = Math.Max(0, health - toHealth);
			result.HealthLost = health - result.Health;
			return result;
		}

		/// <summary>The hits of this damage in a row that defeat a fighter (health to 0), no turn passing between them; Never when they can't (no damage reaches its health).</summary>
		public static int HitsToDefeat(Fighter target, int damage, DamageKind kind)
		{
			if (target.Health <= 0)
			{
				return 0;
			}
			if (damage <= 0 || kind == DamageKind.Armor)
			{
				return Never;
			}
			int armor = kind == DamageKind.Physical ? Math.Max(0, target.Armor) : 0;
			return (int)Math.Ceiling((armor + target.Health) / (double)damage);
		}

		/// <summary>The hits a fighter survives (it falls on the next one); Never when it can't be defeated.</summary>
		public static int HitsSurvived(Fighter target, int damage, DamageKind kind)
		{
			int hits = HitsToDefeat(target, damage, kind);
			return hits == Never ? Never : Math.Max(0, hits - 1);
		}

		/// <summary>The fewest and the most hits that defeat a fighter, for a hit drawn between its min (the most hits) and max (the fewest).</summary>
		public static (int fewest, int most) HitsToDefeat(Fighter target, Hit hit)
		{
			return (HitsToDefeat(target, hit.Max, hit.Kind), HitsToDefeat(target, hit.Min, hit.Kind));
		}

		/// <summary>The attacker's turns that defeat a fighter when the attacker lands hitsPerTurn hits of this damage each turn and the fighter regains its armor per turn (up to its most) on each of its own turns between them; Never when it can't be defeated (its armor comes back faster than the hits break it, or no damage reaches its health).</summary>
		public static int TurnsToDefeat(Fighter target, int damage, DamageKind kind, int hitsPerTurn = 1)
		{
			if (target.Health <= 0)
			{
				return 0;
			}
			if (damage <= 0 || kind == DamageKind.Armor || hitsPerTurn <= 0)
			{
				return Never;
			}
			int health = target.Health;
			int armor = target.Armor;
			for (int turn = 1; turn <= 10000; turn++)
			{
				int healthBefore = health;
				int armorBefore = armor;
				for (int i = 0; i < hitsPerTurn; i++)
				{
					HitResult result = Apply(health, armor, damage, kind);
					health = result.Health;
					armor = result.Armor;
					if (health <= 0)
					{
						return turn;
					}
				}
				armor = Math.Min(Math.Max(target.ArmorMax, armorBefore), armor + target.ArmorPerTurn);
				if (health == healthBefore && armor >= armorBefore)
				{
					return Never;
				}
			}
			return Never;
		}

		/// <summary>A unit's attack damage from its stats, as the game's attackDamage stat: baseDamage × bonusDamageMultiplier + extraDamage.</summary>
		public static double AttackDamage(double baseDamage, double multiplier = 1, double extra = 0)
		{
			return baseDamage * multiplier + extra;
		}

		/// <summary>A level's attack damage (its baseDamage, bonusDamageMultiplier and extraDamage, 1 and 0 when it states none).</summary>
		public static double AttackDamage(CharacterLevel level)
		{
			return AttackDamage(level.Get(CharacterStats.Damage) ?? 0, level.Get("bonusDamageMultiplier") ?? 1, level.Get("extraDamage") ?? 0);
		}

		/// <summary>The hexes a unit walks in one turn (its walkSpeed).</summary>
		public static int WalkReach(double walkSpeed)
		{
			return (int)Math.Max(0, Math.Round(walkSpeed));
		}

		/// <summary>How many hexes lie within a number of steps on an open board, its own not counted (6, 18, 36, ...: 3n(n+1)).</summary>
		public static int HexesWithin(int steps)
		{
			return steps <= 0 ? 0 : 3 * steps * (steps + 1);
		}

		/// <summary>The farthest an enemy can be (in hexes) for the unit to hit it this turn: its walk and then its attack's reach (1 for melee, its rangedAttackRange for ranged).</summary>
		public static int StrikeReach(double walkSpeed, double attackRange)
		{
			return WalkReach(walkSpeed) + (int)Math.Max(1, Math.Round(attackRange));
		}

		/// <summary>The workbench's lines for one level against an enemy (its fighter and name as shown), the level's basic attack hitting it with hit and the enemy's hitting back with enemyHit: hits it survives, hits it needs, its walk and strike reach (attackRange: 1 for melee).</summary>
		public static List<MeaningLine> Lines(CharacterLevel level, Hit hit, double attackRange, Fighter enemy, Hit enemyHit, string enemyName)
		{
			List<MeaningLine> lines = new List<MeaningLine>();
			Fighter self = Fighter.Of(level);
			(int fewestSurvived, int mostSurvived) = HitsToDefeat(self, enemyHit);
			if (fewestSurvived != Never)
			{
				int low = Math.Max(0, fewestSurvived - 1);
				int high = mostSurvived == Never ? low : Math.Max(0, mostSurvived - 1);
				lines.Add(low == high ? Line(MeaningLines.Survives, ("count", low), ("enemy", enemyName)) : Line(MeaningLines.SurvivesRange, ("fewest", low), ("most", high), ("enemy", enemyName)));
			}
			(int fewest, int most) = HitsToDefeat(enemy, hit);
			if (most == Never && fewest == Never)
			{
				lines.Add(Line(MeaningLines.CantHurt, ("enemy", enemyName)));
			}
			else
			{
				lines.Add(fewest == most || most == Never ? Line(MeaningLines.Defeats, ("count", fewest), ("enemy", enemyName)) : Line(MeaningLines.DefeatsRange, ("fewest", fewest), ("most", most), ("enemy", enemyName)));
			}
			double walk = level.Get(CharacterStats.Move) ?? 0;
			lines.Add(Line(MeaningLines.Walks, ("count", WalkReach(walk))));
			lines.Add(Line(MeaningLines.Reaches, ("count", StrikeReach(walk, attackRange))));
			return lines;
		}

		private static MeaningLine Line(string code, params (string name, object value)[] values)
		{
			MeaningLine line = new MeaningLine { Code = code };
			foreach ((string name, object value) in values)
			{
				line.Values[name] = value is int number ? number.ToString(CultureInfo.InvariantCulture) : value?.ToString() ?? "";
			}
			return line;
		}
	}
}
