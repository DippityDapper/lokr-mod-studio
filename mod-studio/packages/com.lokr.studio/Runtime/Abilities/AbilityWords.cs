using System;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio.Abilities
{
	/// <summary>How a following effect's clause names who it is on: the one target (it), the targets of an area (them), its user (itself), or the enemies next to where a dash lands.</summary>
	public enum ThenForm
	{
		It,
		Them,
		Itself,
		Around
	}

	/// <summary>The ability sentence's words, every one from the language files (Resources/StudioText, "abilities." keys) by its literal key: the whole-sentence templates of each kind and form (abilities.sentence.*), the clauses of following effects (abilities.then.*), the words slots show (abilities.word.*), the labels of their choices (abilities.choice.*) and the problems' texts (abilities.problem.*). A template's {name} is a slot filled with a word; its &lt;name&gt;text&lt;/name&gt; is a slot whose word is written in the template (a verb, a pronoun), so each language puts both where its grammar wants them. Templates are asked for with each {name} filled with itself, so they come back whole.</summary>
	public static partial class AbilityWords
	{
		/// <summary>The template of a kind's sentence in a form, in the language in use (null for a pair the draft never makes).</summary>
		public static string Template(AbilityKind kind, AbilityForm form)
		{
			switch (kind)
			{
				case AbilityKind.Strike:
					return StudioText.Get("abilities.sentence.strike_one", ("caster", "{caster}"), ("target", "{target}"), ("reach", "{reach}"), ("amount", "{amount}"), ("type", "{type}"));
				case AbilityKind.Shoot:
					return StudioText.Get("abilities.sentence.shoot_one", ("caster", "{caster}"), ("target", "{target}"), ("reach", "{reach}"), ("amount", "{amount}"), ("type", "{type}"));
				case AbilityKind.Blast:
					switch (form)
					{
						case AbilityForm.Around:
							return StudioText.Get("abilities.sentence.blast_around", ("caster", "{caster}"), ("area", "{area}"), ("amount", "{amount}"), ("type", "{type}"), ("target", "{target}"));
						case AbilityForm.From:
							return StudioText.Get("abilities.sentence.blast_from", ("caster", "{caster}"), ("area", "{area}"), ("amount", "{amount}"), ("type", "{type}"), ("target", "{target}"));
						default:
							return StudioText.Get("abilities.sentence.blast_area", ("caster", "{caster}"), ("area", "{area}"), ("reach", "{reach}"), ("amount", "{amount}"), ("type", "{type}"), ("target", "{target}"));
					}
				case AbilityKind.Heal:
					switch (form)
					{
						case AbilityForm.Itself:
							return StudioText.Get("abilities.sentence.heal_itself", ("caster", "{caster}"), ("amount", "{amount}"));
						case AbilityForm.Area:
							return StudioText.Get("abilities.sentence.heal_area", ("caster", "{caster}"), ("target", "{target}"), ("area", "{area}"), ("reach", "{reach}"), ("amount", "{amount}"));
						case AbilityForm.Around:
							return StudioText.Get("abilities.sentence.heal_around", ("caster", "{caster}"), ("target", "{target}"), ("area", "{area}"), ("amount", "{amount}"));
						default:
							return StudioText.Get("abilities.sentence.heal_one", ("caster", "{caster}"), ("target", "{target}"), ("reach", "{reach}"), ("amount", "{amount}"));
					}
				case AbilityKind.Status:
					switch (form)
					{
						case AbilityForm.Itself:
							return StudioText.Get("abilities.sentence.status_itself", ("caster", "{caster}"), ("status", "{status}"), ("turns", "{turns}"));
						case AbilityForm.Area:
							return StudioText.Get("abilities.sentence.status_area", ("caster", "{caster}"), ("target", "{target}"), ("area", "{area}"), ("reach", "{reach}"), ("status", "{status}"), ("turns", "{turns}"));
						case AbilityForm.Around:
							return StudioText.Get("abilities.sentence.status_around", ("caster", "{caster}"), ("target", "{target}"), ("area", "{area}"), ("status", "{status}"), ("turns", "{turns}"));
						case AbilityForm.From:
							return StudioText.Get("abilities.sentence.status_from", ("caster", "{caster}"), ("target", "{target}"), ("area", "{area}"), ("status", "{status}"), ("turns", "{turns}"));
						default:
							return StudioText.Get("abilities.sentence.status_one", ("caster", "{caster}"), ("target", "{target}"), ("reach", "{reach}"), ("status", "{status}"), ("turns", "{turns}"));
					}
				case AbilityKind.Push:
					switch (form)
					{
						case AbilityForm.Area:
							return StudioText.Get("abilities.sentence.push_area", ("caster", "{caster}"), ("target", "{target}"), ("area", "{area}"), ("reach", "{reach}"), ("distance", "{distance}"));
						case AbilityForm.Around:
							return StudioText.Get("abilities.sentence.push_around", ("caster", "{caster}"), ("target", "{target}"), ("area", "{area}"), ("distance", "{distance}"));
						default:
							return StudioText.Get("abilities.sentence.push_one", ("caster", "{caster}"), ("target", "{target}"), ("reach", "{reach}"), ("distance", "{distance}"));
					}
				case AbilityKind.Pull:
					return StudioText.Get("abilities.sentence.pull_one", ("caster", "{caster}"), ("target", "{target}"), ("reach", "{reach}"), ("distance", "{distance}"));
				case AbilityKind.Summon:
				case AbilityKind.Cleanse:
				case AbilityKind.Teleport:
				case AbilityKind.Swap:
				case AbilityKind.Passive:
					return KindTemplate(kind, form);
				default:
					return StudioText.Get("abilities.sentence.dash_hex", ("caster", "{caster}"), ("reach", "{reach}"));
			}
		}

		/// <summary>The template of a following effect's clause ("then hits it for ..."), in the language in use (null for a pair the draft never makes).</summary>
		public static string Then(EffectKind what, ThenForm form)
		{
			switch (what)
			{
				case EffectKind.Cleanse:
				case EffectKind.Armor:
					return ThenKind(what, form, false);
				case EffectKind.Kill:
					return KillClause(form, false);
				case EffectKind.Damage:
					switch (form)
					{
						case ThenForm.Them:
							return StudioText.Get("abilities.then.damage_them", ("amount", "{amount}"), ("type", "{type}"));
						case ThenForm.Itself:
							return StudioText.Get("abilities.then.damage_itself", ("amount", "{amount}"), ("type", "{type}"));
						case ThenForm.Around:
							return StudioText.Get("abilities.then.damage_around", ("amount", "{amount}"), ("type", "{type}"));
						default:
							return StudioText.Get("abilities.then.damage_it", ("amount", "{amount}"), ("type", "{type}"));
					}
				case EffectKind.Heal:
					switch (form)
					{
						case ThenForm.Them:
							return StudioText.Get("abilities.then.heal_them", ("amount", "{amount}"));
						case ThenForm.Itself:
							return StudioText.Get("abilities.then.heal_itself", ("amount", "{amount}"));
						case ThenForm.Around:
							return null;
						default:
							return StudioText.Get("abilities.then.heal_it", ("amount", "{amount}"));
					}
				case EffectKind.Status:
					switch (form)
					{
						case ThenForm.Them:
							return StudioText.Get("abilities.then.status_them", ("status", "{status}"), ("turns", "{turns}"));
						case ThenForm.Itself:
							return StudioText.Get("abilities.then.status_itself", ("status", "{status}"), ("turns", "{turns}"));
						case ThenForm.Around:
							return StudioText.Get("abilities.then.status_around", ("status", "{status}"), ("turns", "{turns}"));
						default:
							return StudioText.Get("abilities.then.status_it", ("status", "{status}"), ("turns", "{turns}"));
					}
				case EffectKind.Push:
					switch (form)
					{
						case ThenForm.Them:
							return StudioText.Get("abilities.then.push_them", ("distance", "{distance}"));
						case ThenForm.Around:
							return StudioText.Get("abilities.then.push_around", ("distance", "{distance}"));
						case ThenForm.Itself:
							return null;
						default:
							return StudioText.Get("abilities.then.push_it", ("distance", "{distance}"));
					}
				default:
					switch (form)
					{
						case ThenForm.Them:
							return StudioText.Get("abilities.then.pull_them", ("distance", "{distance}"));
						case ThenForm.It:
							return StudioText.Get("abilities.then.pull_it", ("distance", "{distance}"));
						default:
							return null;
					}
			}
		}

		/// <summary>How a sentence and its next clause join ("{first}, {then}").</summary>
		public static string Joined()
		{
			return StudioText.Get("abilities.sentence.joined", ("first", "{first}"), ("then", "{then}"));
		}

		/// <summary>The ability's user when no name is given.</summary>
		public static string Caster()
		{
			return StudioText.Get("abilities.word.caster");
		}

		/// <summary>A target's word ("one enemy", "every ally", "itself").</summary>
		public static string Target(AbilityTarget target)
		{
			switch (target)
			{
				case AbilityTarget.OneAlly:
					return StudioText.Get("abilities.word.target.one_ally");
				case AbilityTarget.Itself:
					return StudioText.Get("abilities.word.target.itself");
				case AbilityTarget.EveryEnemy:
					return StudioText.Get("abilities.word.target.every_enemy");
				case AbilityTarget.EveryAlly:
					return StudioText.Get("abilities.word.target.every_ally");
				default:
					return StudioText.Get("abilities.word.target.one_enemy");
			}
		}

		/// <summary>A reach's words ("up close", "up to 3 hexes away", "within attack range").</summary>
		public static string Reach(AbilityReach reach)
		{
			switch (reach.Kind)
			{
				case ReachKind.Adjacent:
					return StudioText.Get("abilities.word.reach.adjacent");
				case ReachKind.AttackRange:
					return StudioText.Get("abilities.word.reach.attack_range");
				case ReachKind.Hexes:
					return StudioText.Plural("abilities.word.reach.hexes", reach.Hexes);
				default:
					return "";
			}
		}

		/// <summary>An area's words ("a circle of radius 1", "a line 3 hexes long", "a cone 2 hexes deep").</summary>
		public static string Area(AbilityArea area)
		{
			switch (area.Shape)
			{
				case AreaShape.Line:
					return StudioText.Plural("abilities.word.area.line", area.Size);
				case AreaShape.Cone:
					return StudioText.Plural("abilities.word.area.cone", area.Size);
				case AreaShape.None:
					return "";
				default:
					return StudioText.Get("abilities.word.area.circle", ("count", area.Size));
			}
		}

		/// <summary>An area around its user as a choice ("a circle of radius 1 around itself").</summary>
		public static string AroundChoice(string area)
		{
			return StudioText.Get("abilities.choice.area_around", ("area", area));
		}

		/// <summary>An amount's formula in words ("Damage + 2", "Damage", "3", "Damage ± 1").</summary>
		public static string Formula(AbilityAmount amount)
		{
			if (amount.IsFormula)
			{
				return OwnFormula(amount.Text);
			}
			string exact;
			if (!amount.FromAttack)
			{
				exact = StudioText.Get("abilities.word.amount.flat", ("value", amount.Value));
			}
			else if (amount.Value > 0)
			{
				exact = StudioText.Get("abilities.word.amount.damage_plus", ("bonus", amount.Value));
			}
			else if (amount.Value < 0)
			{
				exact = StudioText.Get("abilities.word.amount.damage_minus", ("bonus", -amount.Value));
			}
			else
			{
				exact = StudioText.Get("abilities.word.amount.damage");
			}
			if (!amount.IsRange)
			{
				return exact;
			}
			if (amount.IsEven)
			{
				return StudioText.Get("abilities.word.amount.spread", ("amount", exact), ("spread", amount.Spread));
			}
			if (!amount.FromAttack)
			{
				return Range(amount.Least, amount.Most);
			}
			return StudioText.Get("abilities.word.amount.formula_range", ("low", Formula(AbilityAmount.Attack(amount.Least))), ("high", Formula(AbilityAmount.Attack(amount.Most))));
		}

		/// <summary>An amount of its user's Damage for a known user ("6 (Damage + 2)", "3–5 (Damage ± 1)"); a flat one as its formula; of health ("4 health (Damage)") for healing.</summary>
		public static string Known(AbilityAmount amount, int attackDamage, bool health = false)
		{
			if (amount.IsFormula)
			{
				return Health(OwnFormula(amount.Text), health);
			}
			if (!amount.FromAttack)
			{
				return Health(Formula(amount), health);
			}
			if (health)
			{
				return StudioText.Get("abilities.word.amount.known_health", ("value", Number(amount, attackDamage)), ("formula", Formula(amount)));
			}
			return StudioText.Get("abilities.word.amount.known", ("value", Number(amount, attackDamage)), ("formula", Formula(amount)));
		}

		/// <summary>An amount's words as an amount of health ("4 health") for healing, else as they are.</summary>
		public static string Health(string amount, bool health)
		{
			return health ? StudioText.Get("abilities.word.amount.health", ("amount", amount)) : amount;
		}

		/// <summary>An amount as its number for a user of this Damage ("6"), a spread one as its range ("3–5").</summary>
		public static string Number(AbilityAmount amount, int attackDamage)
		{
			int start = amount.FromAttack ? attackDamage : 0;
			return amount.IsRange ? Range(start + amount.Least, start + amount.Most) : amount.For(attackDamage).ToString(System.Globalization.CultureInfo.InvariantCulture);
		}

		/// <summary>A range of numbers or placeholders ("3–5", "{minDamage}–{maxDamage}").</summary>
		public static string Range(object low, object high)
		{
			return StudioText.Get("abilities.word.amount.range", ("low", low), ("high", high));
		}

		/// <summary>A damage kind's word ("physical").</summary>
		public static string Type(DamageKind type)
		{
			switch (type)
			{
				case DamageKind.Magic:
					return StudioText.Get("abilities.word.type.magic");
				case DamageKind.True:
					return StudioText.Get("abilities.word.type.true");
				case DamageKind.Armor:
					return StudioText.Get("abilities.word.type.armor");
				default:
					return StudioText.Get("abilities.word.type.physical");
			}
		}

		/// <summary>A status's words ("a burn", "+2 damage").</summary>
		public static string Status(StatusKind status, int size)
		{
			switch (status)
			{
				case StatusKind.Stun:
					return StudioText.Get("abilities.word.status.stun");
				case StatusKind.Burn:
					return StudioText.Get("abilities.word.status.burn");
				case StatusKind.Poison:
					return StudioText.Get("abilities.word.status.poison");
				case StatusKind.Bleed:
					return StudioText.Get("abilities.word.status.bleed");
				case StatusKind.Root:
					return StudioText.Get("abilities.word.status.root");
				case StatusKind.Sleep:
					return StudioText.Get("abilities.word.status.sleep");
				case StatusKind.Freeze:
					return StudioText.Get("abilities.word.status.freeze");
				case StatusKind.Slow:
					return StudioText.Get("abilities.word.status.slow", ("count", size));
				case StatusKind.Shield:
					return StudioText.Get("abilities.word.status.shield");
				case StatusKind.DamageUp:
					return StudioText.Get("abilities.word.status.damage_up", ("count", size));
				default:
					return StudioText.Get("abilities.word.status.armor_up", ("count", size));
			}
		}

		/// <summary>An effect's status in words: a status named by its modifier's id by that modifier's name (GameNames.Status: the game's or its mod's, else its id in words), else Status.</summary>
		public static string Status(AbilityEffect effect)
		{
			return !string.IsNullOrEmpty(effect.StatusId) ? GameNames.Status(effect.StatusId) : Status(effect.Status, effect.Size);
		}

		/// <summary>A status's turns ("for 2 turns"; "for good" for a status that never runs out, AbilitySentence.ForGood).</summary>
		public static string Turns(int turns)
		{
			if (turns < 0)
			{
				return StudioText.Get("abilities.word.turns_for_good");
			}
			return StudioText.Plural("abilities.word.turns", turns);
		}

		/// <summary>A push's or pull's distance ("1 hex back", "2 hexes closer").</summary>
		public static string Distance(EffectKind what, int hexes)
		{
			return what == EffectKind.Pull ? StudioText.Plural("abilities.word.pull", hexes) : StudioText.Plural("abilities.word.push", hexes);
		}

		/// <summary>A kind's label in the kind slot's choices ("Area blast").</summary>
		public static string KindLabel(AbilityKind kind)
		{
			switch (kind)
			{
				case AbilityKind.Strike:
					return StudioText.Get("abilities.choice.kind.strike");
				case AbilityKind.Shoot:
					return StudioText.Get("abilities.choice.kind.shoot");
				case AbilityKind.Blast:
					return StudioText.Get("abilities.choice.kind.blast");
				case AbilityKind.Heal:
					return StudioText.Get("abilities.choice.kind.heal");
				case AbilityKind.Status:
					return StudioText.Get("abilities.choice.kind.status");
				case AbilityKind.Push:
					return StudioText.Get("abilities.choice.kind.push");
				case AbilityKind.Pull:
					return StudioText.Get("abilities.choice.kind.pull");
				case AbilityKind.Summon:
					return StudioText.Get("abilities.choice.kind.summon");
				case AbilityKind.Cleanse:
					return StudioText.Get("abilities.choice.kind.cleanse");
				case AbilityKind.Teleport:
					return StudioText.Get("abilities.choice.kind.teleport");
				case AbilityKind.Swap:
					return StudioText.Get("abilities.choice.kind.swap");
				case AbilityKind.Passive:
					return StudioText.Get("abilities.choice.kind.passive");
				default:
					return StudioText.Get("abilities.choice.kind.dash");
			}
		}

		/// <summary>A following effect's label in its slot's choices; null: taking it out.</summary>
		public static string ThenLabel(EffectKind? what)
		{
			switch (what)
			{
				case EffectKind.Damage:
					return StudioText.Get("abilities.choice.then.damage");
				case EffectKind.Heal:
					return StudioText.Get("abilities.choice.then.heal");
				case EffectKind.Status:
					return StudioText.Get("abilities.choice.then.status");
				case EffectKind.Push:
					return StudioText.Get("abilities.choice.then.push");
				case EffectKind.Pull:
					return StudioText.Get("abilities.choice.then.pull");
				case EffectKind.Cleanse:
					return StudioText.Get("abilities.choice.then.cleanse");
				case EffectKind.Armor:
					return StudioText.Get("abilities.choice.then.armor");
				case EffectKind.Kill:
					return StudioText.Get("abilities.choice.then.kill");
				default:
					return StudioText.Get("abilities.choice.then.remove");
			}
		}

		/// <summary>Who a following effect is on, as a choice.</summary>
		public static string WhoLabel(EffectWho who)
		{
			return who == EffectWho.Caster ? StudioText.Get("abilities.choice.who.caster") : StudioText.Get("abilities.choice.who.targets");
		}

		/// <summary>The label of the button adding a following effect.</summary>
		public static string AddThen()
		{
			return StudioText.Get("abilities.add_then");
		}

		/// <summary>What the screen says of an ability beyond what the sentence models.</summary>
		public static string Advanced()
		{
			return StudioText.Get("abilities.advanced");
		}

		/// <summary>A problem in words, lower case and without a full stop (StudioText.Sentence makes it one), an animation's name given by animationName (the game's name itself when null).</summary>
		public static string Problem(AbilityProblem problem, Func<string, string> animationName = null)
		{
			string value = problem.Value("value");
			switch (problem.Code)
			{
				case AbilityChecks.ZeroDamageHit:
					if (problem.Value("why") == AbilityChecks.WhyFormula)
					{
						return StudioText.Get("abilities.problem.zero_damage_formula", ("value", value));
					}
					if (problem.Value("why") == AbilityChecks.WhyProjectile)
					{
						return StudioText.Get("abilities.problem.zero_damage_projectile", ("value", value));
					}
					return StudioText.Get("abilities.problem.zero_damage_hit");
				case AbilityChecks.OutOfReach:
					if (problem.Value("least") != null)
					{
						return StudioText.Get("abilities.problem.reach_below_least", ("least", problem.Value("least")), ("most", problem.Value("most")));
					}
					return StudioText.Get("abilities.problem.out_of_reach");
				case AbilityChecks.AnimationMissing:
					Func<string, string> name = animationName ?? (a => a);
					string fallback = problem.Value("fallback");
					if (string.IsNullOrEmpty(fallback))
					{
						return StudioText.Get("abilities.problem.animation_missing_still", ("animation", name(problem.Value("animation"))));
					}
					return StudioText.Get("abilities.problem.animation_missing", ("animation", name(problem.Value("animation"))), ("fallback", name(fallback)));
				case AbilityChecks.NoCooldown:
					return StudioText.Get("abilities.problem.no_cooldown");
				case AbilityChecks.BadFormula:
					string action = problem.Value("action");
					string param = problem.Value("param");
					string where = !string.IsNullOrEmpty(value) ? StudioText.Get("abilities.problem.where_value", ("name", value)) : string.IsNullOrEmpty(action) || AdvancedFormat.IsEventName(action) ? AdvancedWords.Field(param, false) : StudioText.Get("abilities.problem.where_param", ("param", AdvancedWords.Param(action, param)), ("action", AdvancedWords.Action(action)));
					string why = AdvancedWords.Fault(problem.Value("fault"), problem.Value("about"), problem.Value("closest"), problem.Value("at"), problem.Value("word"));
					return problem.Level == ProblemLevel.Error ? StudioText.Get("abilities.problem.bad_formula", ("where", where), ("formula", problem.Value("formula")), ("why", why)) : StudioText.Get("abilities.problem.bad_formula_partly", ("where", where), ("formula", problem.Value("formula")), ("why", why));
				case AbilityChecks.SameName:
					return StudioText.Get("abilities.problem.same_name", ("name", problem.Value("name")), ("used", problem.Value("used")));
				case AbilityChecks.PointAsUnit:
					string partOf = problem.Value("action");
					string place = string.IsNullOrEmpty(partOf) || AdvancedFormat.IsEventName(partOf) ? AdvancedWords.Field(problem.Value("param"), false) : StudioText.Get("abilities.problem.where_param", ("param", AdvancedWords.Param(partOf, problem.Value("param"))), ("action", AdvancedWords.Action(partOf)));
					string said = string.IsNullOrEmpty(value) ? StudioText.Get("abilities.problem.point_as_unit", ("where", place), ("call", problem.Value("call"))) : StudioText.Get("abilities.problem.point_as_unit_value", ("where", place), ("call", problem.Value("call")), ("value", value));
					return string.IsNullOrEmpty(problem.Value("instead")) ? said : StudioText.Get("abilities.problem.point_as_unit_instead", ("problem", said), ("instead", problem.Value("instead")));
				case AbilityChecks.UnknownStat:
					string statAction = problem.Value("action");
					string statWhere = !string.IsNullOrEmpty(value) ? StudioText.Get("abilities.problem.where_value", ("name", value)) : string.IsNullOrEmpty(statAction) || AdvancedFormat.IsEventName(statAction) ? AdvancedWords.Field(problem.Value("param"), false) : StudioText.Get("abilities.problem.where_param", ("param", AdvancedWords.Param(statAction, problem.Value("param"))), ("action", AdvancedWords.Action(statAction)));
					return AdvancedWords.StatClosest(StudioText.Get("abilities.problem.unknown_stat", ("where", statWhere), ("call", problem.Value("call")), ("stat", problem.Value("stat"))), problem.Value("closest"));
				default:
					return StudioText.Get("abilities.problem.no_icon");
			}
		}
	}
}
