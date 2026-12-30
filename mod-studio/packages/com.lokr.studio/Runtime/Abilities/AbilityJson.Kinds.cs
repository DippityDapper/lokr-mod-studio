using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Abilities
{
	/// <summary>The JSON of the sentence's further kinds (B15) and back: a summon (SpawnUnit, a modifier of its own that takes it away after its turns), a cleanse (RemoveModifier), armor given (GiveArmor), a teleport (MoveUnit: its user off the board and onto the hex, its user next to the unit aimed at, or that unit next to its user), a swap (both places kept, then each unit moved into the other's), a following effect with a condition (Conditional: a status, health below a number, or one of two at random), all it does several times (Times), an always-on ability (PASSIVE, its passive modifier &lt;id&gt;_modifier) and the statuses of its own the status card edits (its Modifiers, a StatusBody each).</summary>
	public static partial class AbilityJson
	{
		/// <summary>Where the game puts a unit off the board for a moment (its own teleports do the same).</summary>
		private const string OffBoard = "newPoint(1000, 1000, 0)";

		/// <summary>The condition of damage dealt back: a hit that landed, not itself dealt back (the game's own thorns).</summary>
		private const string HitBack = "hitConnected(%HIT) && not(hasTags(hitTags(%HIT), #REFLECTED))";

		/// <summary>The condition of a heal when hit: a hit that landed.</summary>
		private const string HitLanded = "hitConnected(%HIT)";

		/// <summary>A pick at random between a following effect and its other one.</summary>
		private const string Chance = "equal(randomI(1, 2), 1)";

		/// <summary>The modifier a summon puts on what it summons to take it away after its turns: &lt;id&gt;_summoned, then _2, _3, ... for the effect at that place.</summary>
		public static string SummonModifier(string abilityId, int place)
		{
			return abilityId + "_summoned" + (place > 0 ? "_" + (place + 1) : "");
		}

		/// <summary>The passive modifier of an always-on ability: &lt;id&gt;_modifier, as the game names its traits'.</summary>
		public static string AlwaysModifier(string abilityId)
		{
			return abilityId + "_modifier";
		}

		/// <summary>The condition's text the game reads, about a unit.</summary>
		public static string ConditionText(EffectCondition condition, string unit, string abilityId, int place)
		{
			switch (condition.Kind)
			{
				case ConditionKind.HasStatus:
					string modifier = !string.IsNullOrEmpty(condition.StatusId) ? condition.StatusId : ModifierOf(abilityId, condition.Status, place);
					return "hasModifier(" + unit + ", #" + modifier + ")";
				case ConditionKind.HealthBelow:
					return "stat(" + unit + ", #health) < " + condition.Value.ToString(CultureInfo.InvariantCulture);
				default:
					return Chance;
			}
		}

		/// <summary>A status body as a modifier's JSON (Passive for an always-on ability's).</summary>
		public static OrderedJson BodyJson(StatusBody body, bool passive)
		{
			OrderedJson json = OrderedJson.Object();
			if (passive)
			{
				json.Set("Passive", 1);
			}
			if (!string.IsNullOrEmpty(body.Icon))
			{
				json.Set("Icon", body.Icon).Set("IconPriority", body.IconPriority);
			}
			if (!string.IsNullOrEmpty(body.Effect))
			{
				json.Set("EffectName", body.Effect);
			}
			if (body.StaysOnDeath)
			{
				json.Set("StayOnDeath", 1);
			}
			Properties(json, "PropertiesAdd", body.Stats.Where(s => !s.Times));
			Properties(json, "PropertiesMult", body.Stats.Where(s => s.Times));
			if (body.States.Count > 0)
			{
				OrderedJson states = OrderedJson.Object();
				foreach (string state in body.States)
				{
					states.Set(state, 1);
				}
				json.Set("States", states);
			}
			if (body.EachTurn != null)
			{
				json.Set("OnTurnStarted", OrderedJson.Array(BodyEffect(body.EachTurn, "%TARGET", false)));
			}
			if (body.WhenHit != null)
			{
				bool back = body.WhenHit.What == EffectKind.Damage;
				OrderedJson conditional = OrderedJson.Object().Set("Condition", back ? HitBack : HitLanded).Set("Actions", OrderedJson.Array(BodyEffect(body.WhenHit, back ? "%ATTACKER" : "%TARGET", back)));
				json.Set("OnPostHit", OrderedJson.Array(OrderedJson.Object().Set("Conditional", conditional)));
			}
			return json;
		}

		private static void Properties(OrderedJson json, string key, IEnumerable<StatusStat> stats)
		{
			List<StatusStat> all = stats.ToList();
			if (all.Count == 0)
			{
				return;
			}
			OrderedJson table = OrderedJson.Object();
			foreach (StatusStat stat in all)
			{
				table.Set(stat.Stat, stat.Value);
			}
			json.Set(key, table);
		}

		/// <summary>A status body's effect: a heal of its unit, damage to its unit (each turn) or damage dealt back to its hitter (when hit, a queued hit tagged as dealt back).</summary>
		private static OrderedJson BodyEffect(AbilityEffect effect, string unit, bool back)
		{
			OrderedJson amount = effect.Amount.IsFormula ? OrderedJson.String(effect.Amount.Text) : OrderedJson.Of(effect.Amount.Value);
			if (effect.What == EffectKind.Heal)
			{
				return OrderedJson.Object().Set("Heal", OrderedJson.Object().Set("Target", unit).Set("HealAmount", amount));
			}
			OrderedJson add = OrderedJson.Array(OrderedJson.Object().Set("AddDamage", OrderedJson.Object().Set("Type", DamageTypeOf(effect.Type)).Set("Damage", amount)));
			if (back)
			{
				return OrderedJson.Object().Set("QueueHit", OrderedJson.Object().Set("Target", unit).Set("Source", "%TARGET").Set("Tags", "stringList(#REFLECTED)").Set("InitActions", add));
			}
			return OrderedJson.Object().Set("Hit", OrderedJson.Object().Set("Target", unit).Set("Tags", "stringList(#INTERNAL)").Set("InitActions", add));
		}

		/// <summary>The game's damage type of a damage kind.</summary>
		private static string DamageTypeOf(DamageKind type)
		{
			return type == DamageKind.Magic ? "DAMAGE_MAGICAL" : type == DamageKind.True ? "DAMAGE_TRUE" : type == DamageKind.Armor ? "DAMAGE_ARMOR" : "DAMAGE_PHYSICAL";
		}

		/// <summary>The damage kind of a game damage type, or null for one it doesn't know.</summary>
		private static DamageKind? DamageKindOf(string type)
		{
			switch ((type ?? "DAMAGE_PHYSICAL").Trim())
			{
				case "DAMAGE_MAGICAL":
					return DamageKind.Magic;
				case "DAMAGE_TRUE":
					return DamageKind.True;
				case "DAMAGE_ARMOR":
					return DamageKind.Armor;
				case "DAMAGE_PHYSICAL":
					return DamageKind.Physical;
				default:
					return null;
			}
		}

		/// <summary>A modifier's JSON read as a status body when the card models all of it (else null): its icon, effect, stats added and multiplied, states, staying on death, each turn's heal or damage and when hit's damage back or heal, nothing else; passive says it must be (or must not be) an always-on ability's.</summary>
		public static StatusBody ReadBody(OrderedJson json, bool passive)
		{
			if (json == null || !json.IsObject)
			{
				return null;
			}
			StatusBody body = new StatusBody();
			bool isPassive = false;
			foreach (KeyValuePair<string, OrderedJson> member in json.Members)
			{
				switch (member.Key)
				{
					case "Passive":
						isPassive = Flag(member.Value) == 1;
						if (Flag(member.Value) < 0)
						{
							return null;
						}
						break;
					case "Icon":
						body.Icon = member.Value.Text;
						break;
					case "IconPriority":
						double priority = FlatNumber(member.Value);
						if (double.IsNaN(priority))
						{
							return null;
						}
						body.IconPriority = (int)Math.Round(priority);
						break;
					case "EffectName":
						body.Effect = member.Value.Text;
						break;
					case "StayOnDeath":
						body.StaysOnDeath = Flag(member.Value) == 1;
						break;
					case "PropertiesAdd":
					case "PropertiesMult":
						if (!member.Value.IsObject)
						{
							return null;
						}
						foreach (KeyValuePair<string, OrderedJson> stat in member.Value.Members)
						{
							double value = FlatNumber(stat.Value);
							if (double.IsNaN(value))
							{
								return null;
							}
							body.Stats.Add(new StatusStat { Stat = stat.Key, Value = value, Times = member.Key == "PropertiesMult" });
						}
						break;
					case "States":
						if (!member.Value.IsObject || member.Value.Members.Any(s => Flag(s.Value) != 1))
						{
							return null;
						}
						body.States.AddRange(member.Value.Members.Select(s => s.Key));
						break;
					case "OnTurnStarted":
						body.EachTurn = member.Value.IsArray && member.Value.Items.Count == 1 ? ReadBodyEffect(member.Value.Items[0], "%TARGET", false) : null;
						if (body.EachTurn == null)
						{
							return null;
						}
						break;
					case "OnPostHit":
						body.WhenHit = ReadWhenHit(member.Value);
						if (body.WhenHit == null)
						{
							return null;
						}
						break;
					default:
						return null;
				}
			}
			if (isPassive != passive || !string.IsNullOrEmpty(body.Icon) && json["IconPriority"] == null)
			{
				return null;
			}
			return body;
		}

		/// <summary>1 for a switch that is on (1, true), 0 for off, -1 for anything else.</summary>
		private static int Flag(OrderedJson value)
		{
			if (value == null)
			{
				return -1;
			}
			if (value.Kind == OrderedJson.Kinds.Bool)
			{
				return value.Text == "true" ? 1 : 0;
			}
			double number = FlatNumber(value);
			return number == 1 ? 1 : number == 0 ? 0 : -1;
		}

		/// <summary>A number written as a number (or as its text), else NaN.</summary>
		private static double FlatNumber(OrderedJson value)
		{
			if (value == null)
			{
				return double.NaN;
			}
			if (value.IsNumber)
			{
				return value.Number;
			}
			return value.IsString && double.TryParse(value.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number : double.NaN;
		}

		/// <summary>An amount written in a modifier: a number, else a formula of one's own.</summary>
		private static AbilityAmount? BodyAmount(OrderedJson value)
		{
			double number = FlatNumber(value);
			if (!double.IsNaN(number))
			{
				return number == Math.Round(number) ? AbilityAmount.Flat((int)number) : (AbilityAmount?)null;
			}
			return value != null && value.IsString && !string.IsNullOrWhiteSpace(value.Text) ? AbilityAmount.Formula(value.Text) : (AbilityAmount?)null;
		}

		private static AbilityEffect ReadBodyEffect(OrderedJson action, string unit, bool back)
		{
			if (action == null || !action.IsObject || action.Members.Count != 1)
			{
				return null;
			}
			string name = action.Members[0].Key;
			OrderedJson parameters = action.Members[0].Value;
			if (!parameters.IsObject)
			{
				return null;
			}
			string target = Regex.Replace(parameters["Target"]?.Text ?? "", "\\s+", "");
			if (name == "Heal" && !back && target == unit && parameters.Members.Count == 2)
			{
				AbilityAmount? heal = BodyAmount(parameters["HealAmount"]);
				return heal.HasValue ? new AbilityEffect { What = EffectKind.Heal, Who = EffectWho.Caster, Amount = heal.Value } : null;
			}
			string wantName = back ? "QueueHit" : "Hit";
			string tags = Regex.Replace(parameters["Tags"]?.Text ?? "", "\\s+", "");
			if (name != wantName || target != unit || tags != (back ? "stringList(#REFLECTED)" : "stringList(#INTERNAL)") || parameters.Members.Count != (back ? 4 : 3) || back && Regex.Replace(parameters["Source"]?.Text ?? "", "\\s+", "") != "%TARGET")
			{
				return null;
			}
			OrderedJson init = parameters["InitActions"];
			if (init == null || !init.IsArray || init.Items.Count != 1 || init.Items[0]["AddDamage"] == null || init.Items[0].Members.Count != 1)
			{
				return null;
			}
			OrderedJson add = init.Items[0]["AddDamage"];
			AbilityAmount? damage = BodyAmount(add["Damage"]);
			DamageKind? type = DamageKindOf(add["Type"]?.Text);
			if (!damage.HasValue || !type.HasValue || add.Members.Count != 2)
			{
				return null;
			}
			return new AbilityEffect { What = EffectKind.Damage, Who = EffectWho.Caster, Amount = damage.Value, Type = type.Value };
		}

		private static AbilityEffect ReadWhenHit(OrderedJson list)
		{
			if (list == null || !list.IsArray || list.Items.Count != 1)
			{
				return null;
			}
			OrderedJson conditional = list.Items[0]["Conditional"];
			if (conditional == null || list.Items[0].Members.Count != 1 || conditional.Members.Count != 2)
			{
				return null;
			}
			string condition = Regex.Replace(conditional["Condition"]?.Text ?? "", "\\s+", "");
			OrderedJson actions = conditional["Actions"];
			if (actions == null || !actions.IsArray || actions.Items.Count != 1)
			{
				return null;
			}
			if (condition == Regex.Replace(HitBack, "\\s+", ""))
			{
				return ReadBodyEffect(actions.Items[0], "%ATTACKER", true);
			}
			if (condition == Regex.Replace(HitLanded, "\\s+", ""))
			{
				AbilityEffect heal = ReadBodyEffect(actions.Items[0], "%TARGET", false);
				return heal != null && heal.What == EffectKind.Heal ? heal : null;
			}
			return null;
		}

		/// <summary>The parts of a draft's JSON the further kinds write.</summary>
		private sealed partial class Writer
		{
			/// <summary>An always-on ability: PASSIVE, its icon and text id, its values, and its passive modifier (what it always has and does) with its statuses of its own beside it.</summary>
			private OrderedJson PassiveAbility()
			{
				OrderedJson ability = OrderedJson.Object();
				ability.Set("AbilityBehavior", "POSITIVE_EFFECT | PASSIVE");
				if (!string.IsNullOrEmpty(draft.Icon))
				{
					ability.Set("Icon", draft.Icon);
				}
				if (!string.IsNullOrEmpty(draft.TextId) && draft.TextId != draft.Id)
				{
					ability.Set("LocalizationId", draft.TextId);
				}
				foreach ((string name, string type, OrderedJson value) in draft.KeptValues)
				{
					Add(name, type, value);
				}
				ability.Set("AbilitySpecial", SpecialTable());
				modifiers.Set(AlwaysModifier(draft.Id), BodyJson(draft.Always ?? new StatusBody(), true));
				OwnStatuses();
				ability.Set("Modifiers", modifiers);
				foreach (KeyValuePair<string, OrderedJson> kept in draft.Kept)
				{
					ability.Set(kept.Key, kept.Value);
				}
				return ability;
			}

			/// <summary>All it does wrapped in one Times when it does it several times.</summary>
			private void Repeated(OrderedJson onAction)
			{
				if (draft.Repeat <= 1 || onAction.Items.Count == 0)
				{
					return;
				}
				OrderedJson inner = OrderedJson.Array(onAction.Items.ToArray());
				while (onAction.Items.Count > 0)
				{
					onAction.RemoveAt(0);
				}
				onAction.Add(Action("Times", OrderedJson.Object().Set("Times", Number(draft.RepeatName ?? "times", draft.Repeat)).Set("Actions", inner)));
			}

			/// <summary>Its statuses of its own into its Modifiers.</summary>
			private void OwnStatuses()
			{
				foreach (StatusCard card in draft.Statuses)
				{
					if (!string.IsNullOrEmpty(card.Id))
					{
						modifiers.Set(card.Id, BodyJson(card.Body, false));
					}
				}
			}

			/// <summary>A following effect with a condition: a Conditional on its unit, the effect in its Actions and its other one in its ElseActions.</summary>
			private OrderedJson Conditional(OrderedJson into, AbilityEffect effect, int place, string targets, AbilityForm form, string caster, string unit)
			{
				AbilityEffect plain = effect.Clone();
				plain.If = null;
				plain.Otherwise = null;
				OrderedJson yes = OrderedJson.Array();
				Effect(yes, plain, place, targets, form, caster);
				OrderedJson conditional = OrderedJson.Object().Set("Condition", ConditionText(effect.If, unit, draft.Id, place)).Set("Actions", yes);
				if (effect.Otherwise != null)
				{
					OrderedJson no = OrderedJson.Array();
					Effect(no, effect.Otherwise, AbilityDraft.OtherwiseClause + place, targets, form, caster);
					conditional.Set("ElseActions", no);
				}
				into.Add(Action("Conditional", conditional));
				return conditional;
			}

			/// <summary>A further kind's effect on its unit: a status taken off, armor given back, a unit summoned, a teleport, a swap.</summary>
			private OrderedJson KindEffect(OrderedJson into, AbilityEffect effect, int place, string targets, AbilityForm form, string caster, string unit)
			{
				switch (effect.What)
				{
					case EffectKind.Cleanse:
						OrderedJson remove = OrderedJson.Object().Set("ModifierName", ModifierOf(draft.Id, effect, place)).Set("Target", unit);
						into.Add(Action("RemoveModifier", remove));
						return remove;
					case EffectKind.Armor:
						OrderedJson armor = OrderedJson.Object().Set("Target", unit).Set("ArmorAmount", Amount(effect, "armor", place));
						into.Add(Action("GiveArmor", armor));
						return armor;
					case EffectKind.Summon:
						OrderedJson spawn = OrderedJson.Object().Set("UnitName", "#" + (string.IsNullOrEmpty(effect.Unit) ? AbilityDraft.SummonUsual : effect.Unit));
						if (form == AbilityForm.Hex)
						{
							spawn.Set("Position", "%TARGET");
						}
						else
						{
							spawn.Set("Position", "unitPosition(" + caster + ")").Set("FindFreeHexaInRange", 1);
						}
						spawn.Set("UnitGroup", "unitGroup(" + caster + ")").Set("IsAI", "isAI(" + caster + ")").Set("AddToInitiativeOrder", 0);
						OrderedJson onSpawn = OrderedJson.Array();
						if (effect.Turns != AbilitySentence.ForGood)
						{
							string gone = SummonModifier(draft.Id, place);
							modifiers.Set(gone, OrderedJson.Object()
								.Set("Icon", "Summoned")
								.Set("IconPriority", 60)
								.Set("LocalizationId", "generic_modifier_summoned")
								.Set("OnRemoved", OrderedJson.Array(Action("KillUnit", OrderedJson.Object().Set("Target", "%TARGET")))));
							onSpawn.Add(Action("ApplyModifier", OrderedJson.Object().Set("ModifierName", gone).Set("Target", "%UNIT").Set("Duration", Read(effect.TurnsName ?? Named("turns", place), effect.Turns))));
						}
						spawn.Set("OnSpawn", onSpawn);
						into.Add(Action("SpawnUnit", spawn));
						return spawn;
					case EffectKind.Kill:
						OrderedJson kill = OrderedJson.Object().Set("Target", unit);
						into.Add(Action("KillUnit", kill));
						return kill;
					case EffectKind.Teleport:
						bool bring = effect.Moves == TeleportHow.Bring;
						string mover = bring ? targets : caster;
						string beside = bring ? caster : targets;
						OrderedJson move = OrderedJson.Object().Set("Target", mover).Set("Position", "hexPosition(hexNeighbourOrNextFree(unitHex(" + beside + "), unitHex(" + mover + "), 0))");
						into.Add(Action("MoveUnit", move));
						return move;
					default:
						into.Add(Action("SetToContext", OrderedJson.Object().Set("Context", "currentContext()").Set("Key", "#swapFrom").Set("Value", "unitPosition(" + caster + ")").Set("Type", "FIELD_OBJECT")));
						into.Add(Action("SetToContext", OrderedJson.Object().Set("Context", "currentContext()").Set("Key", "#swapTo").Set("Value", "unitPosition(" + targets + ")").Set("Type", "FIELD_OBJECT")));
						into.Add(Action("MoveUnit", OrderedJson.Object().Set("Target", caster).Set("Position", OffBoard)));
						into.Add(Action("MoveUnit", OrderedJson.Object().Set("Target", targets).Set("Position", "%swapFrom")));
						OrderedJson last = OrderedJson.Object().Set("Target", caster).Set("Position", "%swapTo");
						into.Add(Action("MoveUnit", last));
						return last;
				}
			}
		}

		/// <summary>The parts of a draft the further kinds read.</summary>
		private sealed partial class Reader
		{
			private static readonly HashSet<string> KindActions = new HashSet<string> { "RemoveModifier", "GiveArmor", "SpawnUnit", "MoveUnit", "SetToContext", "Conditional", "KillUnit" };

			private readonly Dictionary<string, StatusBody> cards = new Dictionary<string, StatusBody>(StringComparer.Ordinal);

			private readonly HashSet<string> summoned = new HashSet<string>(StringComparer.Ordinal);

			/// <summary>Whether a modifier this ability defines is a status the card models (read once).</summary>
			private bool IsCard(string modifier)
			{
				if (cards.TryGetValue(modifier, out StatusBody known))
				{
					return known != null;
				}
				StatusBody body = Regex.IsMatch(modifier, "^" + Regex.Escape(id) + "_(slow|shield|damage_up|armor_up|summoned)(_[0-9]+)?$") || modifier == AlwaysModifier(id) ? null : ReadBody(ability["Modifiers"]?[modifier], false);
				cards[modifier] = body;
				return body != null;
			}

			/// <summary>Its statuses of its own (in its Modifiers): each the card models, else it is beyond the sentence; the modifiers its own effects make (its own statuses, a summon's) are left to them.</summary>
			private void ReadStatuses()
			{
				foreach (KeyValuePair<string, OrderedJson> member in ability["Modifiers"]?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>())
				{
					if (summoned.Contains(member.Key) || Regex.IsMatch(member.Key, "^" + Regex.Escape(id) + "_(slow|shield|damage_up|armor_up)(_[0-9]+)?$") || draft.Kind == AbilityKind.Passive && member.Key == AlwaysModifier(id))
					{
						continue;
					}
					if (!IsCard(member.Key))
					{
						throw new Unreadable("modifier:" + member.Key);
					}
					draft.Statuses.Add(new StatusCard { Id = member.Key, Body = cards[member.Key] });
				}
			}

			/// <summary>An always-on ability: PASSIVE (POSITIVE_EFFECT beside it), its passive modifier read as a status body, its other modifiers as its statuses.</summary>
			private void ReadPassive(HashSet<string> flags)
			{
				if (flags.Any(f => f != "PASSIVE" && f != "POSITIVE_EFFECT"))
				{
					throw new Unreadable("passive");
				}
				foreach (string field in new[] { "OnAbilityAction", "OnProjectileHitUnit", "AbilityCastRange", "AbilityTeamFilter", "AbilityAOERange" })
				{
					if (ability[field] != null)
					{
						throw new Unreadable("passive:" + field);
					}
				}
				draft.Kind = AbilityKind.Passive;
				draft.Target = AbilityTarget.Itself;
				draft.Reach = new AbilityReach(ReachKind.Itself);
				draft.Main = null;
				draft.Always = ReadBody(ability["Modifiers"]?[AlwaysModifier(id)], true) ?? throw new Unreadable("passive:modifier");
				ReadStatuses();
			}

			/// <summary>Whether an action moves its user off the board for a moment.</summary>
			private static bool IsHop(OrderedJson action)
			{
				OrderedJson move = action["MoveUnit"];
				return move != null && Compact(move["Target"]?.Text) == "%SOURCE" && Compact(move["Position"]?.Text) == Compact(OffBoard);
			}

			/// <summary>The actions inside one Times around them all (how many times noted), else the actions as they are.</summary>
			private List<OrderedJson> Unrepeated(List<OrderedJson> actions)
			{
				if (actions.Count != 1 || NameOf(actions[0]) != "Times")
				{
					return actions;
				}
				OrderedJson times = actions[0]["Times"];
				if (times.Members.Any(m => m.Key != "Times" && m.Key != "Actions") || !Number(times["Times"], out double count, out string name) || count < 2 || count != Math.Round(count))
				{
					throw new Unreadable("times");
				}
				draft.Repeat = (int)count;
				draft.RepeatName = name;
				return List(times["Actions"], "Actions");
			}

			/// <summary>A further kind's effect from the action at i (a swap's five actions moving i past them), on targets or its user.</summary>
			private AbilityEffect KindEffect(List<OrderedJson> actions, ref int i, string targets, string caster)
			{
				string name = NameOf(actions[i]);
				OrderedJson parameters = actions[i][name];
				string unit = Compact(parameters["Target"]?.Text);
				Func<EffectWho> who = () => unit == caster ? EffectWho.Caster : unit == targets ? EffectWho.Targets : throw new Unreadable("target");
				switch (name)
				{
					case "RemoveModifier":
						if (parameters.Members.Any(m => m.Key != "Target" && m.Key != "ModifierName"))
						{
							throw new Unreadable("cleanse");
						}
						AbilityEffect cleanse = new AbilityEffect { What = EffectKind.Cleanse, Who = who() };
						StatusOf(parameters["ModifierName"]?.Text, cleanse);
						return cleanse;
					case "GiveArmor":
						AbilityEffect armor = new AbilityEffect { What = EffectKind.Armor, Who = who() };
						armor.Amount = AmountOf(parameters["ArmorAmount"], armor);
						return armor;
					case "SpawnUnit":
						return Summoned(parameters, targets, caster);
					case "KillUnit":
						if (parameters.Members.Count != 1)
						{
							throw new Unreadable("kill");
						}
						return new AbilityEffect { What = EffectKind.Kill, Who = who() };
					case "Conditional":
						return Conditioned(parameters, targets, caster);
					case "MoveUnit":
						string position = Compact(parameters["Position"]?.Text);
						if (parameters.Members.Count != 2)
						{
							throw new Unreadable("teleport");
						}
						if (unit == caster && position == Compact("hexPosition(hexNeighbourOrNextFree(unitHex(" + targets + "), unitHex(" + caster + "), 0))"))
						{
							return new AbilityEffect { What = EffectKind.Teleport, Moves = TeleportHow.ToTarget };
						}
						if (unit == targets && position == Compact("hexPosition(hexNeighbourOrNextFree(unitHex(" + caster + "), unitHex(" + targets + "), 0))"))
						{
							return new AbilityEffect { What = EffectKind.Teleport, Moves = TeleportHow.Bring };
						}
						throw new Unreadable("teleport");
					default:
						if (i + 4 >= actions.Count)
						{
							throw new Unreadable("swap");
						}
						string[] wanted =
						{
							Compact("{\"SetToContext\":{\"Context\":\"currentContext()\",\"Key\":\"#swapFrom\",\"Value\":\"unitPosition(" + caster + ")\",\"Type\":\"FIELD_OBJECT\"}}"),
							Compact("{\"SetToContext\":{\"Context\":\"currentContext()\",\"Key\":\"#swapTo\",\"Value\":\"unitPosition(" + targets + ")\",\"Type\":\"FIELD_OBJECT\"}}"),
							Compact("{\"MoveUnit\":{\"Target\":\"" + caster + "\",\"Position\":\"" + OffBoard + "\"}}"),
							Compact("{\"MoveUnit\":{\"Target\":\"" + targets + "\",\"Position\":\"%swapFrom\"}}"),
							Compact("{\"MoveUnit\":{\"Target\":\"" + caster + "\",\"Position\":\"%swapTo\"}}")
						};
						for (int k = 0; k < wanted.Length; k++)
						{
							if (Compact(actions[i + k].ToString()) != wanted[k])
							{
								throw new Unreadable("swap");
							}
						}
						i += 4;
						return new AbilityEffect { What = EffectKind.Swap };
				}
			}

			/// <summary>A summon: its unit, next to its user (the nearest free hex) or on the hex aimed at, on its user's side, played as its user is, and for some turns (the modifier its own taking it away then) or for good.</summary>
			private AbilityEffect Summoned(OrderedJson spawn, string targets, string caster)
			{
				string unitName = (spawn["UnitName"]?.Text ?? "").Trim();
				if (!Regex.IsMatch(unitName, "^#[A-Za-z0-9_]+$"))
				{
					throw new Unreadable("summon");
				}
				string position = Compact(spawn["Position"]?.Text);
				bool onHex = position == "%TARGET" && targets == "%TARGET";
				bool nextTo = position == Compact("unitPosition(" + caster + ")") && FlatNumber(spawn["FindFreeHexaInRange"]) == 1;
				if (!onHex && !nextTo || Compact(spawn["UnitGroup"]?.Text) != Compact("unitGroup(" + caster + ")") || Compact(spawn["IsAI"]?.Text) != Compact("isAI(" + caster + ")") || FlatNumber(spawn["AddToInitiativeOrder"]) != 0)
				{
					throw new Unreadable("summon");
				}
				if (spawn.Members.Any(m => m.Key != "UnitName" && m.Key != "Position" && m.Key != "FindFreeHexaInRange" && m.Key != "UnitGroup" && m.Key != "IsAI" && m.Key != "AddToInitiativeOrder" && m.Key != "OnSpawn"))
				{
					throw new Unreadable("summon");
				}
				AbilityEffect effect = new AbilityEffect { What = EffectKind.Summon, Who = EffectWho.Targets, Unit = unitName.Substring(1), Turns = AbilitySentence.ForGood };
				List<OrderedJson> onSpawn = List(spawn["OnSpawn"], "OnSpawn");
				if (onSpawn.Count == 0)
				{
					return effect;
				}
				OrderedJson apply = onSpawn.Count == 1 ? onSpawn[0]["ApplyModifier"] : null;
				string gone = apply?["ModifierName"]?.Text;
				if (apply == null || gone == null || Compact(apply["Target"]?.Text) != "%UNIT" || apply.Members.Count != 3 || ability["Modifiers"]?[gone] == null || !Regex.IsMatch(gone, "^" + Regex.Escape(id) + "_summoned(_[0-9]+)?$"))
				{
					throw new Unreadable("summon");
				}
				effect.Turns = (int)Math.Round(Number(apply["Duration"], out double turns, out effect.TurnsName) ? turns : throw new Unreadable("turns"));
				summoned.Add(gone);
				return effect;
			}

			/// <summary>A following effect with a condition: a status its unit has, health below a number, or one of two at random; one effect when it holds, one or none when not.</summary>
			private AbilityEffect Conditioned(OrderedJson conditional, string targets, string caster)
			{
				if (conditional.Members.Any(m => m.Key != "Condition" && m.Key != "Actions" && m.Key != "ElseActions"))
				{
					throw new Unreadable("condition");
				}
				List<AbilityEffect> yes = Effects(List(conditional["Actions"], "Actions"), targets, caster);
				List<AbilityEffect> no = Effects(List(conditional["ElseActions"], "ElseActions"), targets, caster);
				if (yes.Count != 1 || no.Count > 1 || yes[0].If != null || no.Count == 1 && (no[0].If != null || no[0].Who != yes[0].Who))
				{
					throw new Unreadable("condition");
				}
				AbilityEffect effect = yes[0];
				effect.Otherwise = no.Count == 1 ? no[0] : null;
				string unit = effect.Who == EffectWho.Caster ? caster : targets;
				string text = Compact(conditional["Condition"]?.Text);
				Match status = Regex.Match(text ?? "", "^hasModifier\\(" + Regex.Escape(unit) + ",#([A-Za-z_][A-Za-z0-9_]*)\\)$");
				Match health = Regex.Match(text ?? "", "^stat\\(" + Regex.Escape(unit) + ",#health\\)<([0-9]+)$");
				if (status.Success)
				{
					effect.If = EffectCondition.Of(ConditionKind.HasStatus);
					string modifier = status.Groups[1].Value;
					KeyValuePair<StatusKind, string> game = GameModifiers.FirstOrDefault(g => g.Value == modifier);
					if (game.Value != null)
					{
						effect.If.Status = game.Key;
					}
					else
					{
						effect.If.StatusId = modifier;
					}
				}
				else if (health.Success)
				{
					effect.If = EffectCondition.Of(ConditionKind.HealthBelow);
					effect.If.Value = int.Parse(health.Groups[1].Value, CultureInfo.InvariantCulture);
				}
				else if (text == Compact(Chance) && effect.Otherwise != null)
				{
					effect.If = EffectCondition.Of(ConditionKind.Chance);
				}
				else
				{
					throw new Unreadable("condition");
				}
				return effect;
			}
		}
	}
}
