using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Abilities
{
	/// <summary>What an ability mainly does, which picks its sentence: a melee strike, a projectile shot, an area blast, a heal, a status given, a push, a pull, a dash to a hex; a unit summoned, a status taken off, a teleport, places swapped, or always on (a passive trait).</summary>
	public enum AbilityKind
	{
		Strike,
		Shoot,
		Blast,
		Heal,
		Status,
		Push,
		Pull,
		Dash,
		Summon,
		Cleanse,
		Teleport,
		Swap,
		Passive
	}

	/// <summary>Who or where an ability is used on: one enemy, one ally, its user itself, every enemy or every ally in its area, or a hex.</summary>
	public enum AbilityTarget
	{
		OneEnemy,
		OneAlly,
		Itself,
		EveryEnemy,
		EveryAlly,
		Hex
	}

	/// <summary>How far an ability reaches: next to its user (its melee range), up to a number of hexes, as far as its user shoots (its ranged attack range), or only its user itself.</summary>
	public enum ReachKind
	{
		Adjacent,
		Hexes,
		AttackRange,
		Itself
	}

	/// <summary>The shape of an ability's area: none, a circle aimed at a hex, a circle around its user, a line from its user, a cone from its user.</summary>
	public enum AreaShape
	{
		None,
		Circle,
		Around,
		Line,
		Cone
	}

	/// <summary>The form of an ability's sentence, from its target and area: one unit, its user, an area aimed at a hex, an area around its user, an area from its user (line, cone), a hex.</summary>
	public enum AbilityForm
	{
		One,
		Itself,
		Area,
		Around,
		From,
		Hex
	}

	/// <summary>What one effect does: damage, heal, give a status, push, pull; take a status off, give armor, summon a unit, teleport, swap places, finish a unit off.</summary>
	public enum EffectKind
	{
		Damage,
		Heal,
		Status,
		Push,
		Pull,
		Cleanse,
		Armor,
		Summon,
		Teleport,
		Swap,
		Kill
	}

	/// <summary>The game's kinds of damage: physical (armor first), magic and true (straight to health), and armor (its armor only, the game's DAMAGE_ARMOR).</summary>
	public enum DamageKind
	{
		Physical,
		Magic,
		True,
		Armor
	}

	/// <summary>The statuses an effect gives: the game's own (stunned, burning, poisoned, bleeding, rooted, asleep, frozen) and four the ability defines as its own modifiers (slowed, a shield against the next hit, more damage, more armor).</summary>
	public enum StatusKind
	{
		Stun,
		Burn,
		Poison,
		Bleed,
		Root,
		Sleep,
		Freeze,
		Slow,
		Shield,
		DamageUp,
		ArmorUp
	}

	/// <summary>Who a following effect is on: the ability's target or targets, or its user.</summary>
	public enum EffectWho
	{
		Targets,
		Caster
	}

	/// <summary>An amount of damage or healing: its user's Damage stat plus a bonus (which may be negative), or a flat number; with a spread, a whole number picked at random that far either side of it (the game's basic attacks: Damage ± 1), or from any least to any most (Between: "3 to 6", one more at the top of an uneven range, Extra).</summary>
	public readonly struct AbilityAmount : IEquatable<AbilityAmount>
	{
		/// <summary>An amount of its user's Damage plus this bonus, this far either side at random.</summary>
		public static AbilityAmount Attack(int bonus = 0, int spread = 0)
		{
			return new AbilityAmount(true, bonus, spread, 0);
		}

		/// <summary>An amount of a formula of one's own, read as the game reads a FIELD_EXPRESSION ("stat(%CASTER, #attackDamage) * 2"); its number known only once worked out (FormulaResults).</summary>
		public static AbilityAmount Formula(string text)
		{
			return new AbilityAmount(false, 0, 0, 0, (text ?? "").Trim());
		}

		/// <summary>A flat amount, this far either side at random.</summary>
		public static AbilityAmount Flat(int value, int spread = 0)
		{
			return new AbilityAmount(false, value, spread, 0);
		}

		/// <summary>An amount picked at random from least to most (each a bonus over its user's Damage, or a flat number), the ends turned the right way round; one number when they are the same.</summary>
		public static AbilityAmount Between(bool fromAttack, int least, int most)
		{
			int low = Math.Min(least, most);
			int width = Math.Max(least, most) - low;
			return new AbilityAmount(fromAttack, low + width / 2, width / 2, width % 2);
		}

		private AbilityAmount(bool fromAttack, int value, int spread, int extra, string text = null)
		{
			FromAttack = fromAttack;
			Value = value;
			Spread = Math.Max(0, spread);
			Extra = extra > 0 ? 1 : 0;
			Text = string.IsNullOrEmpty(text) ? null : text;
		}

		/// <summary>A formula of one's own, or null for the others.</summary>
		public string Text { get; }

		/// <summary>Whether it is a formula of one's own.</summary>
		public bool IsFormula => Text != null;

		/// <summary>Whether it is its user's Damage plus Value.</summary>
		public bool FromAttack { get; }

		/// <summary>The bonus over its user's Damage, or the flat number (the middle of a spread; of an uneven range, the middle rounded down).</summary>
		public int Value { get; }

		/// <summary>How far below Value the amount may be picked at random (and above, with Extra; 0: exactly it).</summary>
		public int Spread { get; }

		/// <summary>One more above Value + Spread at the top of an uneven range ("3 to 6"), else 0.</summary>
		public int Extra { get; }

		/// <summary>The least it is (a bonus, or the flat number).</summary>
		public int Least => Value - Spread;

		/// <summary>The most it is (a bonus, or the flat number).</summary>
		public int Most => Value + Spread + Extra;

		/// <summary>Whether it is picked at random from a range rather than one number.</summary>
		public bool IsRange => Most > Least;

		/// <summary>Whether it is a range the same way either side of its middle (worded "± spread").</summary>
		public bool IsEven => Extra == 0;

		/// <summary>The amount (the middle of a spread) for a user of this Damage.</summary>
		public int For(int attackDamage)
		{
			return FromAttack ? attackDamage + Value : Value;
		}

		/// <summary>The same amount without its spread.</summary>
		public AbilityAmount Exact => new AbilityAmount(FromAttack, Value, 0, 0, Text);

		/// <summary>Whether two amounts are the same.</summary>
		public bool Equals(AbilityAmount other)
		{
			return FromAttack == other.FromAttack && Value == other.Value && Spread == other.Spread && Extra == other.Extra && Text == other.Text;
		}

		/// <summary>Whether two amounts are the same.</summary>
		public override bool Equals(object obj)
		{
			return obj is AbilityAmount other && Equals(other);
		}

		/// <summary>A hash of the amount.</summary>
		public override int GetHashCode()
		{
			return (FromAttack ? 100000 : 0) + Value * 10 + Spread + Extra * 5000 + (Text?.GetHashCode() ?? 0);
		}

		/// <summary>"damage+2", "3", "damage+0~1" or "3..6", for logs and tests.</summary>
		public override string ToString()
		{
			if (Text != null)
			{
				return "=" + Text;
			}
			string start = FromAttack ? "damage" + (Value >= 0 ? "+" : "") : "";
			if (Extra > 0)
			{
				return (FromAttack ? "damage" + (Least >= 0 ? "+" : "") : "") + Least + ".." + Most;
			}
			return start + Value + (Spread > 0 ? "~" + Spread : "");
		}
	}

	/// <summary>How far an ability reaches: its kind and, for Hexes, how many.</summary>
	public readonly struct AbilityReach : IEquatable<AbilityReach>
	{
		/// <summary>A reach of this kind (and hexes, for Hexes).</summary>
		public AbilityReach(ReachKind kind, int hexes = 0)
		{
			Kind = kind;
			Hexes = kind == ReachKind.Hexes ? hexes : 0;
		}

		/// <summary>Its kind.</summary>
		public ReachKind Kind { get; }

		/// <summary>For Hexes, how many.</summary>
		public int Hexes { get; }

		/// <summary>Whether two reaches are the same.</summary>
		public bool Equals(AbilityReach other)
		{
			return Kind == other.Kind && Hexes == other.Hexes;
		}

		/// <summary>Whether two reaches are the same.</summary>
		public override bool Equals(object obj)
		{
			return obj is AbilityReach other && Equals(other);
		}

		/// <summary>A hash of the reach.</summary>
		public override int GetHashCode()
		{
			return (int)Kind * 100 + Hexes;
		}

		/// <summary>"Hexes 3", for logs and tests.</summary>
		public override string ToString()
		{
			return Kind == ReachKind.Hexes ? "Hexes " + Hexes : Kind.ToString();
		}
	}

	/// <summary>An ability's area: its shape, its size (a circle's or cone's radius, a line's length, in hexes) and its width (a line's, in hexes; a cone's angle, in degrees).</summary>
	public readonly struct AbilityArea : IEquatable<AbilityArea>
	{
		/// <summary>An area of this shape and size (width: a line's 1 hex, a cone's 60 degrees, unless given).</summary>
		public AbilityArea(AreaShape shape, int size, int width = 0)
		{
			Shape = shape;
			Size = shape == AreaShape.None ? 0 : size;
			Width = shape == AreaShape.Line ? (width > 0 ? width : 1) : shape == AreaShape.Cone ? (width > 0 ? width : 60) : 0;
		}

		/// <summary>No area.</summary>
		public static AbilityArea None => new AbilityArea(AreaShape.None, 0);

		/// <summary>Its shape.</summary>
		public AreaShape Shape { get; }

		/// <summary>A circle's or cone's radius, a line's length, in hexes.</summary>
		public int Size { get; }

		/// <summary>A line's width in hexes, a cone's angle in degrees, else 0.</summary>
		public int Width { get; }

		/// <summary>Whether two areas are the same.</summary>
		public bool Equals(AbilityArea other)
		{
			return Shape == other.Shape && Size == other.Size && Width == other.Width;
		}

		/// <summary>Whether two areas are the same.</summary>
		public override bool Equals(object obj)
		{
			return obj is AbilityArea other && Equals(other);
		}

		/// <summary>A hash of the area.</summary>
		public override int GetHashCode()
		{
			return (int)Shape * 10000 + Size * 100 + Width;
		}

		/// <summary>"Circle 1", for logs and tests.</summary>
		public override string ToString()
		{
			return Shape + " " + Size + (Width > 0 ? "x" + Width : "");
		}
	}

	/// <summary>One thing an ability does: damage, heal, a status, a push or a pull, on its targets or its user, with its amount, damage kind, status, turns, the status's size (slowed by, damage or armor added) and push or pull distance; and the names of its values in the ability's AbilitySpecial (kept from a file it was read from; null for the program's own).</summary>
	public sealed class AbilityEffect
	{
		/// <summary>What it does.</summary>
		public EffectKind What;

		/// <summary>Who it is on.</summary>
		public EffectWho Who;

		/// <summary>How much damage or healing.</summary>
		public AbilityAmount Amount = AbilityAmount.Attack();

		/// <summary>The kind of damage.</summary>
		public DamageKind Type;

		/// <summary>The status it gives.</summary>
		public StatusKind Status;

		/// <summary>A status it gives by its modifier's id instead (the game's or a mod's shared modifier, one of the modder's own naming), or null: Status.</summary>
		public string StatusId;

		/// <summary>The status's turns.</summary>
		public int Turns = 1;

		/// <summary>A sized status's size: walk speed taken (Slow), damage added (DamageUp), armor added (ArmorUp).</summary>
		public int Size = 1;

		/// <summary>How many hexes it pushes or pulls.</summary>
		public int Distance = 1;

		/// <summary>The AbilitySpecial name of its amount (null: the program's own); for a shot, the name its projectile passes it by.</summary>
		public string AmountName;

		/// <summary>The AbilitySpecial name of a spread amount's least (null: the program's own).</summary>
		public string AmountMinName;

		/// <summary>The AbilitySpecial name of a spread amount's most (null: the program's own).</summary>
		public string AmountMaxName;

		/// <summary>The AbilitySpecial name of its turns (null: the program's own).</summary>
		public string TurnsName;

		/// <summary>The AbilitySpecial name of its distance (null: the program's own).</summary>
		public string DistanceName;

		/// <summary>A summon's unit (its unit definition id), or null.</summary>
		public string Unit;

		/// <summary>Who a teleport moves and where to.</summary>
		public TeleportHow Moves;

		/// <summary>When a following effect happens: always (null), or only when its condition holds (else Otherwise).</summary>
		public EffectCondition If;

		/// <summary>What a following effect with a condition does when it doesn't hold (one picked at random's other), or null for nothing.</summary>
		public AbilityEffect Otherwise;

		/// <summary>An effect of this kind with its usual values.</summary>
		public static AbilityEffect Of(EffectKind what, EffectWho who = EffectWho.Targets)
		{
			AbilityEffect effect = new AbilityEffect { What = what, Who = who };
			if (what == EffectKind.Status)
			{
				effect.Status = who == EffectWho.Caster ? StatusKind.ArmorUp : StatusKind.Stun;
				effect.Size = UsualSize(effect.Status);
			}
			if (what == EffectKind.Cleanse)
			{
				effect.Status = StatusKind.Burn;
			}
			if (what == EffectKind.Armor)
			{
				effect.Amount = AbilityAmount.Flat(2);
			}
			if (what == EffectKind.Summon)
			{
				effect.Turns = 3;
			}
			return effect;
		}

		/// <summary>A sized status's usual size (1 for the others).</summary>
		public static int UsualSize(StatusKind status)
		{
			return status == StatusKind.DamageUp || status == StatusKind.ArmorUp ? 2 : 1;
		}

		/// <summary>Whether a status has a size (Slow, DamageUp, ArmorUp).</summary>
		public static bool Sized(StatusKind status)
		{
			return status == StatusKind.Slow || status == StatusKind.DamageUp || status == StatusKind.ArmorUp;
		}

		/// <summary>A copy (its condition and other effect copied too).</summary>
		public AbilityEffect Clone()
		{
			AbilityEffect copy = (AbilityEffect)MemberwiseClone();
			copy.If = If?.Clone();
			copy.Otherwise = Otherwise?.Clone();
			return copy;
		}

		/// <summary>Its modelled values as text ("Damage on Targets: damage+2 Magic"), for comparing and logs; what doesn't matter to its kind left out.</summary>
		public string Describe()
		{
			string text = What + " on " + Who;
			string condition = If != null ? " if " + If.Describe() + (Otherwise != null ? " else " + Otherwise.Describe() : "") : "";
			switch (What)
			{
				case EffectKind.Damage:
					return text + ": " + Amount + " " + Type + condition;
				case EffectKind.Heal:
				case EffectKind.Armor:
					return text + ": " + Amount + condition;
				case EffectKind.Status:
					return text + ": " + (StatusId ?? Status + (Sized(Status) ? " " + Size : "")) + " for " + Turns + condition;
				case EffectKind.Cleanse:
					return text + ": " + (StatusId ?? Status.ToString()) + condition;
				case EffectKind.Summon:
					return text + ": " + Unit + " for " + Turns + condition;
				case EffectKind.Teleport:
					return text + ": " + Moves + condition;
				case EffectKind.Swap:
				case EffectKind.Kill:
					return text + condition;
				default:
					return text + ": " + Distance + condition;
			}
		}
	}

	/// <summary>An ability as the sentence editor edits it, for the common kinds: its id and text id, kind, target, reach, area, main effect and up to three following ones ("then ..."), cooldown, action point cost, animation, cast and hit effects, projectile and icon; the ability's fields and values it doesn't model but keeps as they are (its AI, values only its text reads); and, for an ability read from JSON beyond what it models, that JSON (Original), written back untouched and shown read-only.</summary>
	public sealed class AbilityDraft
	{
		/// <summary>The most following effects ("then ...").</summary>
		public const int MostThen = 3;

		/// <summary>The ability's id (its key in the file, lower-case letters, digits and _).</summary>
		public string Id;

		/// <summary>The id its text keys are made from (the game's LocalizationId; null: Id).</summary>
		public string TextId;

		/// <summary>Its kind.</summary>
		public AbilityKind Kind;

		/// <summary>Who or where it is used on.</summary>
		public AbilityTarget Target;

		/// <summary>How far it reaches.</summary>
		public AbilityReach Reach = new AbilityReach(ReachKind.Adjacent);

		/// <summary>The value of ApCost and MinReach that means its user's own stat (attackCostAP, rangedAttackMinRange), as the game's basic attacks have.</summary>
		public const int UsersOwn = -1;

		/// <summary>The fewest hexes away it can be used (0: none; UsersOwn: its user's ranged attack minimum range).</summary>
		public int MinReach;

		/// <summary>Whether its hits can miss or be dodged (the game's HAS_CHANCE_TO_HIT, as its basic attacks).</summary>
		public bool CanMiss;

		/// <summary>Its area.</summary>
		public AbilityArea Area = AbilityArea.None;

		/// <summary>What it does first (null for a dash, which moves).</summary>
		public AbilityEffect Main;

		/// <summary>What it does then, in order (at most MostThen).</summary>
		public List<AbilityEffect> Then = new List<AbilityEffect>();

		/// <summary>How many times it does all it does when used (1: once; the game's Times around its actions).</summary>
		public int Repeat = 1;

		/// <summary>The AbilitySpecial name of Repeat (null: the program's own).</summary>
		public string RepeatName;

		/// <summary>For an always-on ability (Passive): what it always has and does, its passive modifier; else null.</summary>
		public StatusBody Always;

		/// <summary>The statuses of its own it defines (its Modifiers the status card edits), in order; others apply them by id too, as the game's modifier ids are shared.</summary>
		public List<StatusCard> Statuses = new List<StatusCard>();

		/// <summary>Turns before it can be used again.</summary>
		public int Cooldown;

		/// <summary>Action points it costs (UsersOwn: its user's attack cost).</summary>
		public int ApCost = 1;

		/// <summary>The animation its user plays (the game's name: Attack, SpellCastA, ...).</summary>
		public string Animation = "Attack";

		/// <summary>The effect played on its user as it is used (the game's CastFXId), or null.</summary>
		public string CastEffect;

		/// <summary>The effect played on each unit it hits or heals, or null.</summary>
		public string HitEffect;

		/// <summary>A shot's projectile (the game's or a mod's), or null.</summary>
		public string Projectile;

		/// <summary>Its icon (the game's or a mod's), or null.</summary>
		public string Icon;

		/// <summary>The sound played as it is used (a sound's name, the game's or the mod's: a PlaySound first in OnAbilityStart), or null.</summary>
		public string UseSound;

		/// <summary>The sound played as it strikes (first in OnAbilityAction; a shot's as it lands, first in OnProjectileHitUnit), or null.</summary>
		public string HitSound;

		/// <summary>The AbilitySpecial name of its reach in hexes (null: the program's own).</summary>
		public string ReachName;

		/// <summary>The AbilitySpecial name of its area's size (null: the program's own).</summary>
		public string AreaSizeName;

		/// <summary>The AbilitySpecial name of its area's width (null: the program's own).</summary>
		public string AreaWidthName;

		/// <summary>The ability's fields it doesn't model, kept as they are and written after its own (its AI: AIConfigB, AIBrain...).</summary>
		public List<KeyValuePair<string, OrderedJson>> Kept = new List<KeyValuePair<string, OrderedJson>>();

		/// <summary>AbilitySpecial values no part of it reads (its description's own, such as a total over turns), kept as they are and written after its own.</summary>
		public List<(string name, string type, OrderedJson value)> KeptValues = new List<(string, string, OrderedJson)>();

		/// <summary>For an ability read from JSON beyond what the draft models: that JSON, written back untouched (the fields above are what could be read of it, for its checks).</summary>
		public OrderedJson Original;

		/// <summary>For an advanced ability: why, as codes ("field:InheritsFrom", "action:Conditional", "differs").</summary>
		public List<string> AdvancedBecause = new List<string>();

		/// <summary>Whether reading it renamed a value an older program wrote under a name the game's formula reader stumbles on ("distance2", AbilityJson.OldName): saved, its file is written with the new names.</summary>
		public bool NamesMadeSafe;

		/// <summary>The mod's named brain its AI (AIConfigB) is a copy of (ModBrains: kept in its notes, which the game never reads; editing that brain changes every ability using it), or null when its AI is its own.</summary>
		public string SharedBrain;

		/// <summary>For one of the game's own abilities the mod changes (GameAbilityPatches): the game's ability file it is in, which saving patches (abilities/&lt;file&gt;.patch.json); null for the mod's own.</summary>
		public string GameFile;

		/// <summary>For one of the game's own abilities the mod changes: whether saving states it whole (the same id replaced) rather than only what differs.</summary>
		public bool GameWhole;

		/// <summary>Whether it goes beyond what the draft models (shown read-only, written back untouched).</summary>
		public bool IsAdvanced => Original != null;

		/// <summary>Its name's text key (SKILL_&lt;text id&gt;_NAME, the game's).</summary>
		public string NameKey => "SKILL_" + (TextId ?? Id) + "_NAME";

		/// <summary>Its description's text key (SKILL_&lt;text id&gt;_DESCRIPTION, the game's).</summary>
		public string DescriptionKey => "SKILL_" + (TextId ?? Id) + "_DESCRIPTION";

		/// <summary>Its main effect and the following ones, in order.</summary>
		public IEnumerable<AbilityEffect> Effects => (Main != null ? new[] { Main } : Enumerable.Empty<AbilityEffect>()).Concat(Then);

		/// <summary>Every effect it has, the following effects' other ones and an always-on ability's each turn and when hit too.</summary>
		public IEnumerable<AbilityEffect> AllEffects => Effects.Concat(Then.Where(t => t.Otherwise != null).Select(t => t.Otherwise)).Concat(Always?.Effects ?? Enumerable.Empty<AbilityEffect>());

		/// <summary>The effect a sentence's clause is about: 0 the main effect, 1 to 3 the following ones, OtherwiseClause + 1 to 3 their other ones, EachTurnClause and WhenHitClause an always-on ability's; null when it has none there.</summary>
		public AbilityEffect EffectAt(int clause)
		{
			if (clause == 0)
			{
				return Main;
			}
			if (clause >= 1 && clause <= Then.Count)
			{
				return Then[clause - 1];
			}
			if (clause > OtherwiseClause && clause - OtherwiseClause <= Then.Count)
			{
				return Then[clause - OtherwiseClause - 1].Otherwise;
			}
			if (clause == EachTurnClause)
			{
				return Always?.EachTurn;
			}
			if (clause == WhenHitClause)
			{
				return Always?.WhenHit;
			}
			return null;
		}

		/// <summary>The clauses of the following effects' other ones start after this (11 to 13).</summary>
		public const int OtherwiseClause = 10;

		/// <summary>The clause of an always-on ability's each turn effect.</summary>
		public const int EachTurnClause = 20;

		/// <summary>The clause of an always-on ability's when hit effect.</summary>
		public const int WhenHitClause = 21;

		/// <summary>The form of its sentence, from its target and area.</summary>
		public AbilityForm Form => FormOf(Target, Area.Shape);

		/// <summary>The form of a sentence for this target and area shape.</summary>
		public static AbilityForm FormOf(AbilityTarget target, AreaShape shape)
		{
			switch (target)
			{
				case AbilityTarget.OneEnemy:
				case AbilityTarget.OneAlly:
					return AbilityForm.One;
				case AbilityTarget.Itself:
					return AbilityForm.Itself;
				case AbilityTarget.Hex:
					return AbilityForm.Hex;
				default:
					return shape == AreaShape.Around ? AbilityForm.Around : shape == AreaShape.Line || shape == AreaShape.Cone ? AbilityForm.From : AbilityForm.Area;
			}
		}

		/// <summary>The effect its kind does first (null for a dash).</summary>
		public static EffectKind? MainEffectOf(AbilityKind kind)
		{
			switch (kind)
			{
				case AbilityKind.Strike:
				case AbilityKind.Shoot:
				case AbilityKind.Blast:
					return EffectKind.Damage;
				case AbilityKind.Heal:
					return EffectKind.Heal;
				case AbilityKind.Status:
					return EffectKind.Status;
				case AbilityKind.Push:
					return EffectKind.Push;
				case AbilityKind.Pull:
					return EffectKind.Pull;
				case AbilityKind.Summon:
					return EffectKind.Summon;
				case AbilityKind.Cleanse:
					return EffectKind.Cleanse;
				case AbilityKind.Teleport:
					return EffectKind.Teleport;
				case AbilityKind.Swap:
					return EffectKind.Swap;
				default:
					return null;
			}
		}

		/// <summary>The targets an ability of this kind can have, the usual first.</summary>
		public static IReadOnlyList<AbilityTarget> TargetsOf(AbilityKind kind)
		{
			switch (kind)
			{
				case AbilityKind.Strike:
				case AbilityKind.Shoot:
				case AbilityKind.Pull:
					return new[] { AbilityTarget.OneEnemy };
				case AbilityKind.Blast:
					return new[] { AbilityTarget.EveryEnemy, AbilityTarget.EveryAlly };
				case AbilityKind.Heal:
					return new[] { AbilityTarget.OneAlly, AbilityTarget.Itself, AbilityTarget.EveryAlly };
				case AbilityKind.Status:
					return new[] { AbilityTarget.OneEnemy, AbilityTarget.OneAlly, AbilityTarget.Itself, AbilityTarget.EveryEnemy, AbilityTarget.EveryAlly };
				case AbilityKind.Push:
					return new[] { AbilityTarget.OneEnemy, AbilityTarget.EveryEnemy };
				case AbilityKind.Summon:
					return new[] { AbilityTarget.Itself, AbilityTarget.Hex };
				case AbilityKind.Cleanse:
					return new[] { AbilityTarget.OneAlly, AbilityTarget.Itself, AbilityTarget.OneEnemy, AbilityTarget.EveryAlly };
				case AbilityKind.Teleport:
					return new[] { AbilityTarget.Hex, AbilityTarget.OneEnemy, AbilityTarget.OneAlly };
				case AbilityKind.Swap:
					return new[] { AbilityTarget.OneAlly, AbilityTarget.OneEnemy };
				case AbilityKind.Passive:
					return new[] { AbilityTarget.Itself };
				default:
					return new[] { AbilityTarget.Hex };
			}
		}

		/// <summary>The area shapes an ability of this kind can have with an area target (the usual first).</summary>
		public static IReadOnlyList<AreaShape> ShapesOf(AbilityKind kind)
		{
			switch (kind)
			{
				case AbilityKind.Blast:
				case AbilityKind.Status:
					return new[] { AreaShape.Circle, AreaShape.Around, AreaShape.Line, AreaShape.Cone };
				case AbilityKind.Heal:
				case AbilityKind.Push:
				case AbilityKind.Cleanse:
					return new[] { AreaShape.Circle, AreaShape.Around };
				default:
					return new AreaShape[0];
			}
		}

		/// <summary>A new ability of a kind with the usual values for it (the game's own abilities of the kind as the guide: a strike next to its user for its Damage, a shot up to 4 hexes, a blast of radius 1 up to 4 hexes away with a cooldown of 3, ...).</summary>
		public static AbilityDraft New(AbilityKind kind, string id)
		{
			AbilityDraft draft = new AbilityDraft { Id = id, Kind = kind, Target = TargetsOf(kind)[0] };
			switch (kind)
			{
				case AbilityKind.Strike:
					draft.Reach = new AbilityReach(ReachKind.Adjacent);
					break;
				case AbilityKind.Shoot:
					draft.Reach = new AbilityReach(ReachKind.Hexes, 4);
					draft.Projectile = "SimpleArrowProjectile";
					break;
				case AbilityKind.Blast:
					draft.Reach = new AbilityReach(ReachKind.Hexes, 4);
					draft.Area = new AbilityArea(AreaShape.Circle, 1);
					draft.Animation = "SpellCastA";
					draft.Cooldown = 3;
					break;
				case AbilityKind.Heal:
					draft.Reach = new AbilityReach(ReachKind.Hexes, 3);
					draft.Animation = "SpellCastA";
					draft.Cooldown = 2;
					break;
				case AbilityKind.Status:
					draft.Reach = new AbilityReach(ReachKind.Hexes, 3);
					draft.Animation = "SpellCastA";
					draft.Cooldown = 3;
					break;
				case AbilityKind.Push:
					draft.Reach = new AbilityReach(ReachKind.Adjacent);
					draft.Cooldown = 2;
					break;
				case AbilityKind.Pull:
					draft.Reach = new AbilityReach(ReachKind.Hexes, 3);
					draft.Animation = "SpellCastB";
					draft.Cooldown = 2;
					break;
				case AbilityKind.Dash:
					draft.Reach = new AbilityReach(ReachKind.Hexes, 3);
					draft.Animation = "SpellCastA";
					draft.Cooldown = 2;
					break;
				case AbilityKind.Summon:
					draft.Reach = new AbilityReach(ReachKind.Itself);
					draft.Animation = "SpellCastB";
					draft.Cooldown = 4;
					draft.ApCost = 2;
					break;
				case AbilityKind.Cleanse:
					draft.Reach = new AbilityReach(ReachKind.Hexes, 3);
					draft.Animation = "SpellCastA";
					draft.Cooldown = 2;
					break;
				case AbilityKind.Teleport:
					draft.Reach = new AbilityReach(ReachKind.Hexes, 4);
					draft.Animation = "SpellCastA";
					draft.Cooldown = 3;
					break;
				case AbilityKind.Swap:
					draft.Reach = new AbilityReach(ReachKind.Hexes, 4);
					draft.Animation = "SpellCastA";
					draft.Cooldown = 3;
					break;
				case AbilityKind.Passive:
					draft.Reach = new AbilityReach(ReachKind.Itself);
					draft.Cooldown = 0;
					draft.Always = new StatusBody();
					draft.Always.Stats.Add(new StatusStat { Stat = StatusBody.ArmorStat, Value = 2 });
					break;
			}
			EffectKind? main = MainEffectOf(kind);
			draft.Main = main.HasValue ? AbilityEffect.Of(main.Value) : null;
			if (kind == AbilityKind.Blast)
			{
				draft.Main.Type = DamageKind.Magic;
			}
			if (kind == AbilityKind.Pull)
			{
				draft.Main.Distance = 2;
			}
			if (kind == AbilityKind.Summon)
			{
				draft.Main.Unit = SummonUsual;
			}
			if (kind == AbilityKind.Teleport)
			{
				draft.Main.Moves = TeleportHow.ToHex;
			}
			return draft;
		}

		/// <summary>The unit a new summon calls (the game's golem), until another is picked.</summary>
		public const string SummonUsual = "Golem";

		/// <summary>A deep copy (Original shared: it is never changed).</summary>
		public AbilityDraft Clone()
		{
			AbilityDraft copy = (AbilityDraft)MemberwiseClone();
			copy.Main = Main?.Clone();
			copy.Then = Then.Select(t => t.Clone()).ToList();
			copy.Kept = Kept.ToList();
			copy.KeptValues = KeptValues.ToList();
			copy.AdvancedBecause = AdvancedBecause.ToList();
			copy.Always = Always?.Clone();
			copy.Statuses = Statuses.Select(c => c.Clone()).ToList();
			return copy;
		}

		/// <summary>Makes its parts fit together after a change: a target its kind can have, an area its target needs (none for one unit, its user or a hex; a shape its kind can have for an area target), a reach its form needs (its user's own for an area around it), its main effect of its kind's sort, a projectile for a shot only, and at most MostThen following effects, none pushing or pulling its user (on an ability used on its user, every following effect is on its user; after a dash, a heal is on its user and a pull a push).</summary>
		public void Fix()
		{
			IReadOnlyList<AbilityTarget> targets = TargetsOf(Kind);
			if (!targets.Contains(Target))
			{
				Target = targets[0];
			}
			bool areaTarget = Target == AbilityTarget.EveryEnemy || Target == AbilityTarget.EveryAlly;
			if (!areaTarget)
			{
				Area = AbilityArea.None;
			}
			else if (!ShapesOf(Kind).Contains(Area.Shape))
			{
				Area = new AbilityArea(ShapesOf(Kind)[0], Math.Max(1, Area.Size));
			}
			if (Area.Size < 1 && Area.Shape != AreaShape.None)
			{
				Area = new AbilityArea(Area.Shape, Area.Shape == AreaShape.Line ? 3 : 1, Area.Width);
			}
			switch (Form)
			{
				case AbilityForm.Itself:
				case AbilityForm.Around:
				case AbilityForm.From:
					Reach = new AbilityReach(ReachKind.Itself);
					MinReach = 0;
					break;
				default:
					if (Reach.Kind == ReachKind.Itself || Reach.Kind == ReachKind.Hexes && Reach.Hexes < 1)
					{
						Reach = Form == AbilityForm.One && Kind == AbilityKind.Strike ? new AbilityReach(ReachKind.Adjacent) : new AbilityReach(ReachKind.Hexes, Reach.Kind == ReachKind.Itself && (Kind == AbilityKind.Summon || Kind == AbilityKind.Teleport) ? 3 : Math.Max(1, Reach.Hexes));
					}
					break;
			}
			EffectKind? main = MainEffectOf(Kind);
			if (!main.HasValue)
			{
				Main = null;
			}
			else if (Main == null)
			{
				Main = AbilityEffect.Of(main.Value);
			}
			else if (Main.What != main.Value)
			{
				Main = AbilityEffect.Of(main.Value);
			}
			if (Main != null)
			{
				Main.Who = EffectWho.Targets;
			}
			Projectile = Kind != AbilityKind.Shoot ? null : string.IsNullOrEmpty(Projectile) ? "SimpleArrowProjectile" : Projectile;
			if (Main != null)
			{
				Main.If = null;
				Main.Otherwise = null;
				if (Main.What == EffectKind.Teleport)
				{
					Main.Moves = Target == AbilityTarget.Hex ? TeleportHow.ToHex : Main.Moves == TeleportHow.ToHex ? TeleportHow.ToTarget : Main.Moves;
				}
				if (Main.What == EffectKind.Summon && string.IsNullOrEmpty(Main.Unit))
				{
					Main.Unit = SummonUsual;
				}
			}
			foreach (AbilityEffect effect in Effects.Concat(Then.Where(t => t.Otherwise != null).Select(t => t.Otherwise)))
			{
				if (effect.What == EffectKind.Cleanse && effect.StatusId == null && !AbilityJson.GameModifiers.ContainsKey(effect.Status))
				{
					effect.Status = StatusKind.Burn;
				}
				if (effect.If != null && effect.If.Kind == ConditionKind.HasStatus && effect.If.StatusId == null && !AbilityJson.GameModifiers.ContainsKey(effect.If.Status))
				{
					effect.If.Status = StatusKind.Burn;
				}
			}
			if (Kind == AbilityKind.Passive)
			{
				Then.Clear();
				Always = Always ?? new StatusBody();
				Always.Fix();
			}
			else
			{
				Always = null;
			}
			if (Repeat < 1 || Kind == AbilityKind.Dash || Kind == AbilityKind.Teleport || Kind == AbilityKind.Swap || Kind == AbilityKind.Passive)
			{
				Repeat = 1;
			}
			if (Then.Count > MostThen)
			{
				Then.RemoveRange(MostThen, Then.Count - MostThen);
			}
			foreach (AbilityEffect then in Then)
			{
				if (then.What == EffectKind.Summon || then.What == EffectKind.Teleport || then.What == EffectKind.Swap)
				{
					then.What = EffectKind.Damage;
				}
				if (Kind == AbilityKind.Summon)
				{
					then.Who = EffectWho.Caster;
				}
				if (Form == AbilityForm.Itself)
				{
					then.Who = EffectWho.Caster;
				}
				bool lands = Kind == AbilityKind.Dash || Kind == AbilityKind.Teleport && Target == AbilityTarget.Hex;
				if (lands && then.Who == EffectWho.Targets && then.What == EffectKind.Heal)
				{
					then.Who = EffectWho.Caster;
				}
				if (lands && then.What == EffectKind.Pull)
				{
					then.What = EffectKind.Push;
				}
				if (then.Who == EffectWho.Caster && (then.What == EffectKind.Push || then.What == EffectKind.Pull || then.What == EffectKind.Kill))
				{
					then.What = EffectKind.Damage;
				}
				FixOtherwise(then);
			}
			foreach (StatusCard card in Statuses)
			{
				card.Body.Fix();
			}
		}

		/// <summary>Makes a following effect's condition and other effect fit: none without a condition, one always for a pick at random (a hit when it has none), on the same unit, of a kind a following effect can be, with no condition of its own.</summary>
		private static void FixOtherwise(AbilityEffect then)
		{
			if (then.If == null)
			{
				then.Otherwise = null;
				return;
			}
			if (then.If.Kind == ConditionKind.Chance && then.Otherwise == null)
			{
				then.Otherwise = AbilityEffect.Of(EffectKind.Damage, then.Who);
			}
			if (then.Otherwise == null)
			{
				return;
			}
			then.Otherwise.Who = then.Who;
			then.Otherwise.If = null;
			then.Otherwise.Otherwise = null;
			if (then.Otherwise.What == EffectKind.Summon || then.Otherwise.What == EffectKind.Teleport || then.Otherwise.What == EffectKind.Swap || then.Who == EffectWho.Caster && (then.Otherwise.What == EffectKind.Push || then.Otherwise.What == EffectKind.Pull || then.Otherwise.What == EffectKind.Kill))
			{
				then.Otherwise.What = EffectKind.Damage;
			}
		}

		/// <summary>Its modelled values as text, one per line, for comparing two drafts and for logs.</summary>
		public string Describe()
		{
			List<string> lines = new List<string>
			{
				"id " + Id + (TextId != null ? " text " + TextId : ""),
				Kind + " " + Target + " reach " + Reach + (MinReach != 0 ? " min " + MinReach : "") + " area " + Area,
				"main " + (Main?.Describe() ?? "none")
			};
			lines.AddRange(Then.Select(t => "then " + t.Describe()));
			if (Repeat > 1)
			{
				lines.Add("times " + Repeat);
			}
			if (Always != null)
			{
				lines.Add("always " + Always.Describe());
			}
			lines.AddRange(Statuses.Select(c => "status " + c.Id + ": " + c.Body.Describe()));
			lines.Add("cooldown " + Cooldown + " ap " + ApCost + (CanMiss ? " can miss" : "") + " animation " + Animation + " cast " + CastEffect + " hit " + HitEffect + " projectile " + Projectile + " icon " + Icon);
			lines.AddRange(Kept.Select(k => "kept " + k.Key));
			lines.AddRange(KeptValues.Select(k => "kept value " + k.name));
			return string.Join("\n", lines);
		}
	}
}
