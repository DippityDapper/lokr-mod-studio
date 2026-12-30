using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Abilities
{
	/// <summary>The words of the sentence's further kinds (B15), every one from the language files: a summon's, a cleanse's, a teleport's, a swap's and an always-on ability's sentences (abilities.sentence.*), the clauses of a cleanse and armor given (abilities.then.*), a following effect's clause without its "then" for a condition (abilities.do.*), the condition and one-of-two clauses (abilities.if.*, abilities.then.if*), how many times, and the labels of their choices.</summary>
	public static partial class AbilityWords
	{
		/// <summary>The template of a further kind's sentence in a form.</summary>
		private static string KindTemplate(AbilityKind kind, AbilityForm form)
		{
			switch (kind)
			{
				case AbilityKind.Summon:
					return form == AbilityForm.Hex
						? StudioText.Get("abilities.sentence.summon_hex", ("caster", "{caster}"), ("unit", "{unit}"), ("reach", "{reach}"), ("turns", "{turns}"))
						: StudioText.Get("abilities.sentence.summon_itself", ("caster", "{caster}"), ("unit", "{unit}"), ("turns", "{turns}"));
				case AbilityKind.Cleanse:
					switch (form)
					{
						case AbilityForm.Itself:
							return StudioText.Get("abilities.sentence.cleanse_itself", ("caster", "{caster}"), ("status", "{status}"));
						case AbilityForm.Area:
							return StudioText.Get("abilities.sentence.cleanse_area", ("caster", "{caster}"), ("status", "{status}"), ("target", "{target}"), ("area", "{area}"), ("reach", "{reach}"));
						case AbilityForm.Around:
							return StudioText.Get("abilities.sentence.cleanse_around", ("caster", "{caster}"), ("status", "{status}"), ("target", "{target}"), ("area", "{area}"));
						default:
							return StudioText.Get("abilities.sentence.cleanse_one", ("caster", "{caster}"), ("status", "{status}"), ("target", "{target}"), ("reach", "{reach}"));
					}
				case AbilityKind.Teleport:
					return form == AbilityForm.Hex
						? StudioText.Get("abilities.sentence.teleport_hex", ("caster", "{caster}"), ("reach", "{reach}"))
						: StudioText.Get("abilities.sentence.teleport_one", ("caster", "{caster}"), ("target", "{target}"), ("reach", "{reach}"));
				case AbilityKind.Swap:
					return StudioText.Get("abilities.sentence.swap_one", ("caster", "{caster}"), ("target", "{target}"), ("reach", "{reach}"));
				default:
					return Always();
			}
		}

		/// <summary>The sentence of a teleport bringing the unit aimed at next to its user.</summary>
		public static string TeleportBring()
		{
			return StudioText.Get("abilities.sentence.teleport_bring", ("caster", "{caster}"), ("target", "{target}"), ("reach", "{reach}"));
		}

		/// <summary>The clause of a cleanse or armor given ("then cleanses a burn from it"), as it is (abilities.then.) or without its "then" (abilities.do., bare).</summary>
		private static string ThenKind(EffectKind what, ThenForm form, bool bare)
		{
			if (what == EffectKind.Cleanse)
			{
				switch (form)
				{
					case ThenForm.Them:
						return bare ? StudioText.Get("abilities.do.cleanse_them", ("status", "{status}")) : StudioText.Get("abilities.then.cleanse_them", ("status", "{status}"));
					case ThenForm.Itself:
						return bare ? StudioText.Get("abilities.do.cleanse_itself", ("status", "{status}")) : StudioText.Get("abilities.then.cleanse_itself", ("status", "{status}"));
					case ThenForm.Around:
						return bare ? StudioText.Get("abilities.do.cleanse_around", ("status", "{status}")) : StudioText.Get("abilities.then.cleanse_around", ("status", "{status}"));
					default:
						return bare ? StudioText.Get("abilities.do.cleanse_it", ("status", "{status}")) : StudioText.Get("abilities.then.cleanse_it", ("status", "{status}"));
				}
			}
			switch (form)
			{
				case ThenForm.Them:
					return bare ? StudioText.Get("abilities.do.armor_them", ("amount", "{amount}")) : StudioText.Get("abilities.then.armor_them", ("amount", "{amount}"));
				case ThenForm.Itself:
					return bare ? StudioText.Get("abilities.do.armor_itself", ("amount", "{amount}")) : StudioText.Get("abilities.then.armor_itself", ("amount", "{amount}"));
				case ThenForm.Around:
					return bare ? StudioText.Get("abilities.do.armor_around", ("amount", "{amount}")) : StudioText.Get("abilities.then.armor_around", ("amount", "{amount}"));
				default:
					return bare ? StudioText.Get("abilities.do.armor_it", ("amount", "{amount}")) : StudioText.Get("abilities.then.armor_it", ("amount", "{amount}"));
			}
		}

		/// <summary>The clause finishing a unit off ("then finishes it off"), as it is or without its "then" (bare).</summary>
		private static string KillClause(ThenForm form, bool bare)
		{
			switch (form)
			{
				case ThenForm.Them:
					return bare ? StudioText.Get("abilities.do.kill_them") : StudioText.Get("abilities.then.kill_them");
				case ThenForm.Around:
					return bare ? StudioText.Get("abilities.do.kill_around") : StudioText.Get("abilities.then.kill_around");
				default:
					return bare ? StudioText.Get("abilities.do.kill_it") : StudioText.Get("abilities.then.kill_it");
			}
		}

		/// <summary>A following effect's clause without its "then" ("hits it for ..."), for a condition or a pick at random (a pair the sentence never makes taken as "it").</summary>
		public static string Do(EffectKind what, ThenForm form)
		{
			switch (what)
			{
				case EffectKind.Cleanse:
				case EffectKind.Armor:
					return ThenKind(what, form, true);
				case EffectKind.Kill:
					return KillClause(form, true);
				case EffectKind.Heal:
					switch (form)
					{
						case ThenForm.Them:
							return StudioText.Get("abilities.do.heal_them", ("amount", "{amount}"));
						case ThenForm.Itself:
							return StudioText.Get("abilities.do.heal_itself", ("amount", "{amount}"));
						default:
							return StudioText.Get("abilities.do.heal_it", ("amount", "{amount}"));
					}
				case EffectKind.Status:
					switch (form)
					{
						case ThenForm.Them:
							return StudioText.Get("abilities.do.status_them", ("status", "{status}"), ("turns", "{turns}"));
						case ThenForm.Itself:
							return StudioText.Get("abilities.do.status_itself", ("status", "{status}"), ("turns", "{turns}"));
						case ThenForm.Around:
							return StudioText.Get("abilities.do.status_around", ("status", "{status}"), ("turns", "{turns}"));
						default:
							return StudioText.Get("abilities.do.status_it", ("status", "{status}"), ("turns", "{turns}"));
					}
				case EffectKind.Push:
					switch (form)
					{
						case ThenForm.Them:
							return StudioText.Get("abilities.do.push_them", ("distance", "{distance}"));
						case ThenForm.Around:
							return StudioText.Get("abilities.do.push_around", ("distance", "{distance}"));
						default:
							return StudioText.Get("abilities.do.push_it", ("distance", "{distance}"));
					}
				case EffectKind.Pull:
					return form == ThenForm.Them ? StudioText.Get("abilities.do.pull_them", ("distance", "{distance}")) : StudioText.Get("abilities.do.pull_it", ("distance", "{distance}"));
				default:
					switch (form)
					{
						case ThenForm.Them:
							return StudioText.Get("abilities.do.damage_them", ("amount", "{amount}"), ("type", "{type}"));
						case ThenForm.Itself:
							return StudioText.Get("abilities.do.damage_itself", ("amount", "{amount}"), ("type", "{type}"));
						case ThenForm.Around:
							return StudioText.Get("abilities.do.damage_around", ("amount", "{amount}"), ("type", "{type}"));
						default:
							return StudioText.Get("abilities.do.damage_it", ("amount", "{amount}"), ("type", "{type}"));
					}
			}
		}

		/// <summary>How all of a sentence and how many times it is done join ("{sentence}, {times}").</summary>
		public static string TimesJoined()
		{
			return StudioText.Get("abilities.sentence.times", ("sentence", "{sentence}"), ("times", "{times}"));
		}

		/// <summary>How many times ("3 times", "once").</summary>
		public static string Times(int times)
		{
			return StudioText.Plural("abilities.word.times", Math.Max(1, times));
		}

		/// <summary>A following effect with a condition ("then if {condition}, {do}").</summary>
		public static string If()
		{
			return StudioText.Get("abilities.then.if", ("condition", "{condition}"), ("do", "{do}"));
		}

		/// <summary>A following effect with a condition and another effect when it doesn't hold.</summary>
		public static string IfElse()
		{
			return StudioText.Get("abilities.then.if_else", ("condition", "{condition}"), ("do", "{do}"), ("else", "{else}"));
		}

		/// <summary>One of two following effects picked at random ("then {chance}: {do}, or {else}").</summary>
		public static string OneOf()
		{
			return StudioText.Get("abilities.then.one_of", ("chance", "{chance}"), ("do", "{do}"), ("else", "{else}"));
		}

		/// <summary>The chip of a pick at random ("one of").</summary>
		public static string ChanceWord()
		{
			return StudioText.Get("abilities.word.chance");
		}

		/// <summary>A condition's clause about the unit of a following effect ("it has {cstatus}", "they have less than {cvalue} health").</summary>
		public static string Condition(ConditionKind kind, ThenForm form)
		{
			bool them = form == ThenForm.Them || form == ThenForm.Around;
			bool itself = form == ThenForm.Itself;
			if (kind == ConditionKind.HealthBelow)
			{
				return them ? StudioText.Get("abilities.if.health_them", ("cvalue", "{cvalue}")) : itself ? StudioText.Get("abilities.if.health_itself", ("cvalue", "{cvalue}")) : StudioText.Get("abilities.if.health_it", ("cvalue", "{cvalue}"));
			}
			return them ? StudioText.Get("abilities.if.status_them", ("cstatus", "{cstatus}")) : itself ? StudioText.Get("abilities.if.status_itself", ("cstatus", "{cstatus}")) : StudioText.Get("abilities.if.status_it", ("cstatus", "{cstatus}"));
		}

		/// <summary>A condition's label in its chip's choices; null: no condition.</summary>
		public static string ConditionLabel(ConditionKind? kind)
		{
			switch (kind)
			{
				case ConditionKind.HasStatus:
					return StudioText.Get("abilities.choice.condition.status");
				case ConditionKind.HealthBelow:
					return StudioText.Get("abilities.choice.condition.health");
				case ConditionKind.Chance:
					return StudioText.Get("abilities.choice.condition.chance");
				default:
					return StudioText.Get("abilities.choice.condition.none");
			}
		}

		/// <summary>Taking a following effect's other effect out, as a choice.</summary>
		public static string OtherwiseRemoveLabel()
		{
			return StudioText.Get("abilities.choice.otherwise_remove");
		}

		/// <summary>A target's label among a summon's or a teleport's (where it goes: next to its user, on a hex; to a hex, one enemy, one ally).</summary>
		public static string TargetChoice(AbilityKind kind, AbilityTarget target)
		{
			if (kind == AbilityKind.Summon)
			{
				return target == AbilityTarget.Hex ? StudioText.Get("abilities.choice.summon.hex") : StudioText.Get("abilities.choice.summon.itself");
			}
			return target == AbilityTarget.Hex ? StudioText.Get("abilities.choice.teleport.hex") : Target(target);
		}

		/// <summary>Who a teleport moves, as a choice.</summary>
		public static string MovesLabel(TeleportHow how)
		{
			return how == TeleportHow.Bring ? StudioText.Get("abilities.choice.moves.bring") : StudioText.Get("abilities.choice.moves.to_target");
		}

		/// <summary>A unit by its name (the game's or a mod's), else its id in words.</summary>
		public static string Unit(string unit)
		{
			if (string.IsNullOrEmpty(unit))
			{
				return StudioText.Get("abilities.word.no_unit");
			}
			return GameNames.Unit(unit, null) ?? EncounterWords.Readable(unit);
		}

		/// <summary>An always-on ability's sentence's start ("{caster} always has {body}").</summary>
		public static string Always()
		{
			return StudioText.Get("abilities.sentence.always", ("caster", "{caster}"), ("body", "{body}"));
		}

		/// <summary>How an always-on ability's clauses join ("{first}, and {then}").</summary>
		public static string AlwaysJoined()
		{
			return StudioText.Get("abilities.sentence.always_joined", ("first", "{first}"), ("then", "{then}"));
		}

		/// <summary>What an always-on ability does at the start of each turn ("at the start of each turn, heals itself for {amount}").</summary>
		public static string EachTurn(EffectKind what)
		{
			return what == EffectKind.Heal ? StudioText.Get("abilities.always.turn_heal", ("amount", "{amount}")) : StudioText.Get("abilities.always.turn_damage", ("amount", "{amount}"), ("type", "{type}"));
		}

		/// <summary>What an always-on ability does when hit ("when hit, deals {amount} {type} damage back").</summary>
		public static string WhenHit(EffectKind what)
		{
			return what == EffectKind.Heal ? StudioText.Get("abilities.always.hit_heal", ("amount", "{amount}")) : StudioText.Get("abilities.always.hit_damage", ("amount", "{amount}"), ("type", "{type}"));
		}

		/// <summary>Each turn's choice ("Heals itself", "Hurts itself").</summary>
		public static string EachTurnLabel(EffectKind what)
		{
			return what == EffectKind.Heal ? StudioText.Get("abilities.choice.turn.heal") : StudioText.Get("abilities.choice.turn.damage");
		}

		/// <summary>When hit's choice ("Deals damage back", "Heals itself").</summary>
		public static string WhenHitLabel(EffectKind what)
		{
			return what == EffectKind.Heal ? StudioText.Get("abilities.choice.hit.heal") : StudioText.Get("abilities.choice.hit.damage");
		}

		/// <summary>A status body's stats and states in words ("+2 armor and can't be knocked back"; "nothing more" for none).</summary>
		public static string Body(StatusBody body)
		{
			List<string> parts = body.Stats.Select(Stat).Concat(body.States.Select(State)).ToList();
			if (parts.Count == 0)
			{
				return StudioText.Get("abilities.word.body_nothing");
			}
			return StudioText.List(parts);
		}

		/// <summary>A stat a status changes in words ("+2 armor", "×1.5 damage", "−1 move").</summary>
		public static string Stat(StatusStat stat)
		{
			string value = Math.Abs(stat.Value).ToString("0.##", CultureInfo.InvariantCulture);
			string name = CharacterWords.Stat(stat.Stat).ToLowerInvariant();
			if (stat.Times)
			{
				return StudioText.Get("abilities.word.stat_times", ("value", stat.Value.ToString("0.##", CultureInfo.InvariantCulture)), ("stat", name));
			}
			return stat.Value < 0 ? StudioText.Get("abilities.word.stat_minus", ("value", value), ("stat", name)) : StudioText.Get("abilities.word.stat_plus", ("value", value), ("stat", name));
		}

		/// <summary>A state a status turns on, in words ("can't be knocked back").</summary>
		public static string State(string state)
		{
			switch (state)
			{
				case "CANT_BE_KNOCKED_BACK": return StudioText.Get("abilities.word.state.cant_be_knocked_back");
				case "CANT_BE_STUNNED": return StudioText.Get("abilities.word.state.cant_be_stunned");
				case "CANT_BE_FROZEN": return StudioText.Get("abilities.word.state.cant_be_frozen");
				case "CANT_BE_ROOTED": return StudioText.Get("abilities.word.state.cant_be_rooted");
				case "CANT_BE_ASLEEP": return StudioText.Get("abilities.word.state.cant_be_asleep");
				case "CANT_BE_POISONED": return StudioText.Get("abilities.word.state.cant_be_poisoned");
				case "CANT_BE_BLED": return StudioText.Get("abilities.word.state.cant_be_bled");
				case "CANT_BE_BURNT": return StudioText.Get("abilities.word.state.cant_be_burnt");
				case "NON_TARGETABLE": return StudioText.Get("abilities.word.state.non_targetable");
				case "ROOTED": return StudioText.Get("abilities.word.state.rooted");
				case "WALKING_ENDS_TURN": return StudioText.Get("abilities.word.state.walking_ends_turn");
				default: return StudioText.Get("abilities.word.state.other", ("state", state));
			}
		}

		/// <summary>A formula of one's own as a chip shows it (shortened past 28 letters).</summary>
		public static string OwnFormula(string text)
		{
			string shown = (text ?? "").Trim();
			if (shown.Length > 28)
			{
				shown = shown.Substring(0, 27) + "…";
			}
			return StudioText.Get("abilities.word.amount.own_formula", ("formula", shown));
		}
	}
}
