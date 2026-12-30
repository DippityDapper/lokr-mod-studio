using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Abilities
{
	/// <summary>Which draft field a sentence slot shows and changes.</summary>
	public enum SlotField
	{
		Caster,
		Kind,
		Target,
		Reach,
		Area,
		Amount,
		Type,
		Status,
		Turns,
		Distance,
		Then,
		Who,
		Unit,
		Moves,
		Times,
		Condition,
		ConditionStatus,
		ConditionValue,
		Body,
		EachTurn,
		WhenHit
	}

	/// <summary>One choice a slot offers: the value it sets and its label; whether it is the slot's value now.</summary>
	public sealed class SlotChoice
	{
		/// <summary>A choice of this value and label.</summary>
		public SlotChoice(object value, string label, bool current)
		{
			Value = value;
			Label = label;
			Current = current;
		}

		/// <summary>The value it sets (an AbilityKind, AbilityTarget, AbilityReach, AbilityArea, AbilityAmount, DamageKind, StatusKind, turns or distance as an int, an EffectKind or null to take a following effect out, an EffectWho).</summary>
		public object Value { get; }

		/// <summary>Its label, in the language in use.</summary>
		public string Label { get; }

		/// <summary>Whether it is the slot's value now.</summary>
		public bool Current { get; }
	}

	/// <summary>A clickable part of the sentence: the field it shows, the clause it belongs to (0 the main one, 1 to 3 the following effects), its text as the sentence shows it, its value and the choices it offers (none for the user's name, which only shows).</summary>
	public sealed class SentenceSlot
	{
		/// <summary>A slot.</summary>
		public SentenceSlot(SlotField field, int clause, string text, object value, IReadOnlyList<SlotChoice> choices, int? number = null)
		{
			Field = field;
			Clause = clause;
			Text = text;
			Value = value;
			Choices = choices ?? Array.Empty<SlotChoice>();
			Number = number;
		}

		/// <summary>The draft field it shows.</summary>
		public SlotField Field { get; }

		/// <summary>0 for the main clause, 1 to 3 for the following effects.</summary>
		public int Clause { get; }

		/// <summary>Its text in the sentence.</summary>
		public string Text { get; }

		/// <summary>Its value (as SlotChoice.Value).</summary>
		public object Value { get; }

		/// <summary>The values it can take, the current one marked.</summary>
		public IReadOnlyList<SlotChoice> Choices { get; }

		/// <summary>For an amount, the number it is for the user given (else null).</summary>
		public int? Number { get; }

		/// <summary>Whether it can be changed.</summary>
		public bool Editable => Choices.Count > 0;

		/// <summary>A copy with another text (a sentence's first letter capitalised).</summary>
		internal SentenceSlot WithText(string text)
		{
			return new SentenceSlot(Field, Clause, text, Value, Choices, Number);
		}
	}

	/// <summary>A piece of the sentence: literal text, or a slot.</summary>
	public sealed class SentencePart
	{
		/// <summary>Literal text.</summary>
		public SentencePart(string text)
		{
			Text = text;
		}

		/// <summary>A slot.</summary>
		public SentencePart(SentenceSlot slot)
		{
			Slot = slot;
			Text = slot.Text;
		}

		/// <summary>Its text.</summary>
		public string Text { get; }

		/// <summary>Its slot, or null for literal text.</summary>
		public SentenceSlot Slot { get; }
	}

	/// <summary>An ability as a sentence of literal text and slots ("Gerald [strikes] [one enemy] [up close], dealing [6 (Damage + 2)] [physical] damage, then [gives] [it] [a burn] [for 2 turns]."), built from the language in use's templates (AbilityWords), so each language has its own word order; Apply changes the draft through a slot's choice.</summary>
	public sealed class AbilitySentence
	{
		private static readonly Regex Token = new Regex("\\{([A-Za-z_][A-Za-z0-9_]*)\\}|<([a-z_]+)>(.*?)</\\2>", RegexOptions.Singleline);

		private AbilitySentence(List<SentencePart> parts)
		{
			Parts = parts;
		}

		/// <summary>Its parts in order.</summary>
		public IReadOnlyList<SentencePart> Parts { get; }

		/// <summary>Its slots in order.</summary>
		public IEnumerable<SentenceSlot> Slots => Parts.Where(p => p.Slot != null).Select(p => p.Slot);

		/// <summary>The whole sentence as plain text.</summary>
		public string Text => string.Concat(Parts.Select(p => p.Text));

		/// <summary>The sentence of a draft in the language in use: its user named (else "its user"), and for a known user's Damage each amount with its number ("6 (Damage + 2)").</summary>
		public static AbilitySentence Of(AbilityDraft draft, string caster = null, int? attackDamage = null)
		{
			return new AbilitySentence(new Builder(draft, caster, attackDamage, null).Parts());
		}

		/// <summary>A sentence with every amount's words given by amountWords (its clause's effect and place, 0 for the main one), for descriptions.</summary>
		internal static AbilitySentence With(AbilityDraft draft, string caster, Func<AbilityEffect, int, string> amountWords)
		{
			return new AbilitySentence(new Builder(draft, caster, null, amountWords).Parts());
		}

		/// <summary>A template split into its literal text, its {name} slots and its &lt;name&gt;text&lt;/name&gt; slots, in order: (text, null, null) for literal text, (null, name, null) for {name}, (null, name, text) for a span.</summary>
		public static List<(string text, string name, string span)> Tokens(string template)
		{
			List<(string, string, string)> tokens = new List<(string, string, string)>();
			int at = 0;
			foreach (Match match in Token.Matches(template ?? ""))
			{
				if (match.Index > at)
				{
					tokens.Add((template.Substring(at, match.Index - at), null, null));
				}
				tokens.Add(match.Groups[1].Success ? ((string)null, match.Groups[1].Value, (string)null) : ((string)null, match.Groups[2].Value, match.Groups[3].Value));
				at = match.Index + match.Length;
			}
			if (at < (template ?? "").Length)
			{
				tokens.Add((template.Substring(at), null, null));
			}
			return tokens;
		}

		/// <summary>The turns of a status that never runs out (the game's modifier counts its turns down to 0, so −1 never gets there).</summary>
		public const int ForGood = -1;

		/// <summary>Whether another following effect can be added (at most AbilityDraft.MostThen; not to an advanced or always-on ability).</summary>
		public static bool CanAddThen(AbilityDraft draft)
		{
			return !draft.IsAdvanced && draft.Kind != AbilityKind.Passive && draft.Then.Count < AbilityDraft.MostThen;
		}

		/// <summary>A copy of the draft with a following effect of this kind added (on its targets, or on its user for an ability used on itself).</summary>
		public static AbilityDraft AddThen(AbilityDraft draft, EffectKind what)
		{
			if (!CanAddThen(draft))
			{
				throw new InvalidOperationException(draft.IsAdvanced ? "an advanced ability is read-only" : "an ability has at most " + AbilityDraft.MostThen + " following effects");
			}
			AbilityDraft copy = draft.Clone();
			AbilityEffect added = AbilityEffect.Of(what, copy.Form == AbilityForm.Itself ? EffectWho.Caster : EffectWho.Targets);
			if (what == EffectKind.Kill)
			{
				added.If = new EffectCondition { Kind = ConditionKind.HealthBelow, Value = 3 };
			}
			copy.Then.Add(added);
			copy.Fix();
			return copy;
		}

		/// <summary>The label of the button adding a following effect.</summary>
		public static string AddThenLabel => AbilityWords.AddThen();

		/// <summary>A copy of the draft with a slot set to one of its choices, its parts made to fit again (AbilityDraft.Fix). Throws InvalidOperationException for an advanced draft (read-only) or a slot that can't change.</summary>
		public static AbilityDraft Apply(AbilityDraft draft, SentenceSlot slot, SlotChoice choice)
		{
			if (draft.IsAdvanced)
			{
				throw new InvalidOperationException("an advanced ability is read-only");
			}
			AbilityDraft copy = draft.Clone();
			AbilityEffect effect = slot.Clause >= 0 ? copy.EffectAt(slot.Clause) : null;
			switch (slot.Field)
			{
				case SlotField.Unit:
				case SlotField.Moves:
				case SlotField.Times:
				case SlotField.Condition:
				case SlotField.ConditionStatus:
				case SlotField.ConditionValue:
				case SlotField.EachTurn:
				case SlotField.WhenHit:
					ApplyKind(copy, effect, slot, choice);
					break;
				case SlotField.Kind:
					copy = Converted(copy, (AbilityKind)choice.Value);
					break;
				case SlotField.Target:
					copy.Target = (AbilityTarget)choice.Value;
					if ((copy.Target == AbilityTarget.EveryEnemy || copy.Target == AbilityTarget.EveryAlly) && copy.Area.Shape == AreaShape.None && AbilityDraft.ShapesOf(copy.Kind).Count > 0)
					{
						copy.Area = new AbilityArea(AbilityDraft.ShapesOf(copy.Kind)[0], 1);
					}
					break;
				case SlotField.Reach:
					copy.Reach = (AbilityReach)choice.Value;
					break;
				case SlotField.Area:
					copy.Area = (AbilityArea)choice.Value;
					if (copy.Area.Shape == AreaShape.Circle && copy.Reach.Kind == ReachKind.Itself)
					{
						copy.Reach = new AbilityReach(ReachKind.Hexes, 4);
					}
					break;
				case SlotField.Amount:
					Need(effect).Amount = (AbilityAmount)choice.Value;
					break;
				case SlotField.Type:
					Need(effect).Type = (DamageKind)choice.Value;
					break;
				case SlotField.Status:
					if (choice.Value is string named)
					{
						if (!AbilityJson.NamedStatus(named))
						{
							throw new InvalidOperationException("not a status's id: " + named);
						}
						Need(effect).StatusId = named;
						break;
					}
					StatusKind status = (StatusKind)choice.Value;
					if (Need(effect).Status != status || effect.StatusId != null)
					{
						effect.Status = status;
						effect.StatusId = null;
						effect.Size = AbilityEffect.UsualSize(status);
					}
					break;
				case SlotField.Turns:
					Need(effect).Turns = (int)choice.Value;
					break;
				case SlotField.Distance:
					Need(effect).Distance = (int)choice.Value;
					break;
				case SlotField.Then:
					if (slot.Clause > AbilityDraft.OtherwiseClause && slot.Clause - AbilityDraft.OtherwiseClause <= copy.Then.Count)
					{
						AbilityEffect owner = copy.Then[slot.Clause - AbilityDraft.OtherwiseClause - 1];
						if (choice.Value == null)
						{
							owner.Otherwise = null;
						}
						else if (effect == null || effect.What != (EffectKind)choice.Value)
						{
							owner.Otherwise = Changed(effect ?? AbilityEffect.Of(EffectKind.Damage, owner.Who), (EffectKind)choice.Value);
						}
						break;
					}
					if (slot.Clause < 1 || slot.Clause > copy.Then.Count)
					{
						throw new InvalidOperationException("only a following effect's kind changes there");
					}
					if (choice.Value == null)
					{
						copy.Then.RemoveAt(slot.Clause - 1);
					}
					else if (effect.What != (EffectKind)choice.Value)
					{
						AbilityEffect changed = Changed(effect, (EffectKind)choice.Value);
						changed.If = effect.If;
						changed.Otherwise = effect.Otherwise;
						copy.Then[slot.Clause - 1] = changed;
					}
					break;
				case SlotField.Who:
					Need(effect).Who = (EffectWho)choice.Value;
					break;
				default:
					throw new InvalidOperationException("the user's name only shows");
			}
			copy.Fix();
			return copy;
		}

		/// <summary>A copy of the draft with a sized status's size (walk speed taken, damage or armor added) set in a clause (0 the main effect, 1 to 3 the following ones). Throws InvalidOperationException for an advanced draft, a clause with no status, or a status without a size.</summary>
		public static AbilityDraft WithSize(AbilityDraft draft, int clause, int size)
		{
			if (draft.IsAdvanced)
			{
				throw new InvalidOperationException("an advanced ability is read-only");
			}
			AbilityDraft copy = draft.Clone();
			AbilityEffect effect = copy.EffectAt(clause);
			if (effect == null || effect.What != EffectKind.Status || effect.StatusId != null || !AbilityEffect.Sized(effect.Status))
			{
				throw new InvalidOperationException("no sized status in that clause");
			}
			effect.Size = size;
			copy.Fix();
			return copy;
		}

		/// <summary>A draft made another kind: the new kind's usual values, keeping its id, text id, icon, effects, cost, cooldown, animation, the following effects and the fields it keeps, and its main effect when the new kind's is of the same sort.</summary>
		private static AbilityDraft Converted(AbilityDraft draft, AbilityKind kind)
		{
			if (draft.Kind == kind)
			{
				return draft;
			}
			AbilityDraft fresh = AbilityDraft.New(kind, draft.Id);
			fresh.TextId = draft.TextId;
			fresh.Icon = draft.Icon;
			fresh.CastEffect = draft.CastEffect;
			fresh.HitEffect = draft.HitEffect;
			fresh.ApCost = draft.ApCost;
			fresh.Cooldown = draft.Cooldown;
			fresh.Animation = draft.Animation;
			fresh.Then = draft.Then;
			fresh.Kept = draft.Kept;
			fresh.Repeat = draft.Repeat;
			fresh.Statuses = draft.Statuses;
			if (fresh.Main != null && draft.Main != null && fresh.Main.What == draft.Main.What)
			{
				fresh.Main = draft.Main;
			}
			else if (fresh.Main != null && draft.Main != null)
			{
				fresh.Main.Amount = draft.Main.Amount;
			}
			if (AbilityDraft.TargetsOf(kind).Contains(draft.Target))
			{
				fresh.Target = draft.Target;
				fresh.Area = draft.Area;
				fresh.Reach = draft.Reach;
			}
			return fresh;
		}

		private static AbilityEffect Need(AbilityEffect effect)
		{
			return effect ?? throw new InvalidOperationException("no effect in that clause");
		}

		/// <summary>The kinds a following effect can be, in the order offered.</summary>
		public static readonly IReadOnlyList<EffectKind> ThenKinds = new[] { EffectKind.Damage, EffectKind.Heal, EffectKind.Status, EffectKind.Push, EffectKind.Pull, EffectKind.Cleanse, EffectKind.Armor, EffectKind.Kill };

		/// <summary>An effect made another kind, keeping its unit, amount, damage kind and turns.</summary>
		private static AbilityEffect Changed(AbilityEffect effect, EffectKind what)
		{
			AbilityEffect changed = AbilityEffect.Of(what, effect.Who);
			if (what != EffectKind.Armor)
			{
				changed.Amount = effect.Amount;
			}
			changed.Type = effect.Type;
			changed.Turns = effect.Turns;
			return changed;
		}

		/// <summary>Whether a following effect of this kind finishes its unit off (KillUnit), most often with "if it has less than ... health".</summary>
		public static bool Kills(EffectKind what)
		{
			return what == EffectKind.Kill;
		}

		/// <summary>Sets a further kind's slot (a summon's unit, who a teleport moves, how many times, a condition and what it asks, an always-on ability's each turn and when hit) on a copy.</summary>
		private static void ApplyKind(AbilityDraft copy, AbilityEffect effect, SentenceSlot slot, SlotChoice choice)
		{
			switch (slot.Field)
			{
				case SlotField.Unit:
					string unit = choice.Value as string;
					if (string.IsNullOrEmpty(unit) || !Regex.IsMatch(unit, "^[A-Za-z0-9_]+$"))
					{
						throw new InvalidOperationException("not a unit's id: " + unit);
					}
					Need(effect).Unit = unit;
					return;
				case SlotField.Moves:
					Need(effect).Moves = (TeleportHow)choice.Value;
					return;
				case SlotField.Times:
					int times = Convert.ToInt32(choice.Value, System.Globalization.CultureInfo.InvariantCulture);
					if (times < 1 || times > MostTimes)
					{
						throw new InvalidOperationException("it is done 1 to " + MostTimes + " times");
					}
					copy.Repeat = times;
					return;
				case SlotField.Condition:
					if (slot.Clause < 1 || slot.Clause > copy.Then.Count)
					{
						throw new InvalidOperationException("only a following effect has a condition");
					}
					if (choice.Value == null)
					{
						effect.If = null;
						effect.Otherwise = null;
					}
					else if (effect.If == null || effect.If.Kind != (ConditionKind)choice.Value)
					{
						effect.If = EffectCondition.Of((ConditionKind)choice.Value);
					}
					return;
				case SlotField.ConditionStatus:
					if (Need(effect).If == null)
					{
						throw new InvalidOperationException("no condition in that clause");
					}
					if (choice.Value is string named)
					{
						if (!AbilityJson.NamedStatus(named))
						{
							throw new InvalidOperationException("not a status's id: " + named);
						}
						effect.If.StatusId = named;
					}
					else
					{
						effect.If.Status = (StatusKind)choice.Value;
						effect.If.StatusId = null;
					}
					return;
				case SlotField.ConditionValue:
					if (Need(effect).If == null)
					{
						throw new InvalidOperationException("no condition in that clause");
					}
					effect.If.Value = Math.Max(1, Convert.ToInt32(choice.Value, System.Globalization.CultureInfo.InvariantCulture));
					return;
				default:
					if (copy.Always == null)
					{
						throw new InvalidOperationException("only an always-on ability does things each turn and when hit");
					}
					AbilityEffect next = choice.Value == null ? null : Changed(effect ?? AbilityEffect.Of(EffectKind.Heal, EffectWho.Caster), (EffectKind)choice.Value);
					if (next != null && next.Amount.FromAttack)
					{
						next.Amount = AbilityAmount.Flat(1);
					}
					if (slot.Field == SlotField.EachTurn)
					{
						copy.Always.EachTurn = next;
					}
					else
					{
						copy.Always.WhenHit = next;
					}
					return;
			}
		}

		/// <summary>The most times an ability does all it does (a typed one up to this).</summary>
		public const int MostTimes = 9;

		/// <summary>A copy of the draft with a following effect with a condition added (an "if": a status given if it has a burn), or one of two at random (a hit or a stun). Throws InvalidOperationException as AddThen does.</summary>
		public static AbilityDraft AddConditioned(AbilityDraft draft, ConditionKind kind)
		{
			AbilityDraft copy = AddThen(draft, kind == ConditionKind.Chance ? EffectKind.Damage : EffectKind.Status);
			AbilityEffect added = copy.Then[copy.Then.Count - 1];
			added.If = EffectCondition.Of(kind);
			if (kind == ConditionKind.Chance)
			{
				added.Otherwise = AbilityEffect.Of(EffectKind.Status, added.Who);
			}
			copy.Fix();
			return copy;
		}

		/// <summary>Whether it can be made to do all it does several times (not a dash, a teleport, a swap or an always-on ability).</summary>
		public static bool CanRepeat(AbilityDraft draft)
		{
			return !draft.IsAdvanced && draft.Kind != AbilityKind.Dash && draft.Kind != AbilityKind.Teleport && draft.Kind != AbilityKind.Swap && draft.Kind != AbilityKind.Passive;
		}

		/// <summary>A copy of the draft doing all it does this many times (1: once). Throws InvalidOperationException when it can't.</summary>
		public static AbilityDraft WithRepeat(AbilityDraft draft, int times)
		{
			if (!CanRepeat(draft) || times < 1 || times > MostTimes)
			{
				throw new InvalidOperationException("it can't be done that many times");
			}
			AbilityDraft copy = draft.Clone();
			copy.Repeat = times;
			copy.Fix();
			return copy;
		}

		/// <summary>A copy of an always-on draft with what it does each turn (a heal of 1) or when hit (1 damage back) added, unless it has it.</summary>
		public static AbilityDraft WithAlways(AbilityDraft draft, bool eachTurn)
		{
			if (draft.IsAdvanced || draft.Kind != AbilityKind.Passive)
			{
				throw new InvalidOperationException("only an always-on ability does things each turn and when hit");
			}
			AbilityDraft copy = draft.Clone();
			AbilityEffect effect = AbilityEffect.Of(eachTurn ? EffectKind.Heal : EffectKind.Damage, EffectWho.Caster);
			effect.Amount = AbilityAmount.Flat(1);
			if (eachTurn)
			{
				copy.Always.EachTurn = copy.Always.EachTurn ?? effect;
			}
			else
			{
				copy.Always.WhenHit = copy.Always.WhenHit ?? effect;
			}
			copy.Fix();
			return copy;
		}

		/// <summary>A copy of the draft with a status body set: an always-on ability's (statusId null), or one of its statuses of its own by id (added when it has none of that id).</summary>
		public static AbilityDraft WithBody(AbilityDraft draft, string statusId, StatusBody body)
		{
			if (draft.IsAdvanced)
			{
				throw new InvalidOperationException("an advanced ability is read-only");
			}
			AbilityDraft copy = draft.Clone();
			if (statusId == null)
			{
				if (copy.Kind != AbilityKind.Passive)
				{
					throw new InvalidOperationException("only an always-on ability has a body of its own");
				}
				copy.Always = body.Clone();
			}
			else
			{
				if (!AbilityJson.NamedStatus(statusId))
				{
					throw new InvalidOperationException("not a status's id: " + statusId);
				}
				StatusCard card = copy.Statuses.FirstOrDefault(c => c.Id == statusId);
				if (card == null)
				{
					copy.Statuses.Add(new StatusCard { Id = statusId, Body = body.Clone() });
				}
				else
				{
					card.Body = body.Clone();
				}
			}
			copy.Fix();
			return copy;
		}

		/// <summary>A copy of the draft without one of its statuses of its own (the effects giving it given a burn instead).</summary>
		public static AbilityDraft WithoutStatus(AbilityDraft draft, string statusId)
		{
			if (draft.IsAdvanced)
			{
				throw new InvalidOperationException("an advanced ability is read-only");
			}
			AbilityDraft copy = draft.Clone();
			copy.Statuses.RemoveAll(c => c.Id == statusId);
			foreach (AbilityEffect effect in copy.AllEffects.Where(e => e.StatusId == statusId))
			{
				effect.StatusId = null;
				effect.Status = StatusKind.Burn;
			}
			foreach (AbilityEffect effect in copy.Then.Where(t => t.If?.StatusId == statusId))
			{
				effect.If.StatusId = null;
			}
			copy.Fix();
			return copy;
		}

		/// <summary>How a following effect's clause names who it is on.</summary>
		public static ThenForm FormOf(AbilityDraft draft, AbilityEffect then)
		{
			if (then.Who == EffectWho.Caster || draft.Form == AbilityForm.Itself)
			{
				return ThenForm.Itself;
			}
			if (draft.Kind == AbilityKind.Dash || draft.Kind == AbilityKind.Teleport && draft.Target == AbilityTarget.Hex)
			{
				return ThenForm.Around;
			}
			return draft.Form == AbilityForm.One ? ThenForm.It : ThenForm.Them;
		}

		/// <summary>Builds one draft's sentence.</summary>
		private sealed class Builder
		{
			private readonly AbilityDraft draft;

			private readonly string caster;

			private readonly int? attackDamage;

			private readonly Func<AbilityEffect, int, string> amountWords;

			public Builder(AbilityDraft draft, string caster, int? attackDamage, Func<AbilityEffect, int, string> amountWords)
			{
				this.draft = draft;
				this.caster = caster;
				this.attackDamage = attackDamage;
				this.amountWords = amountWords;
			}

			public List<SentencePart> Parts()
			{
				if (draft.Kind == AbilityKind.Passive)
				{
					return Finished(AlwaysParts());
				}
				string main = draft.Kind == AbilityKind.Teleport && draft.Main?.Moves == TeleportHow.Bring ? AbilityWords.TeleportBring() : AbilityWords.Template(draft.Kind, draft.Form);
				List<SentencePart> sentence = Expand(main, 0, null);
				for (int i = 0; i < draft.Then.Count; i++)
				{
					List<SentencePart> clause = ThenParts(draft.Then[i], i + 1);
					List<SentencePart> first = sentence;
					sentence = Expand(AbilityWords.Joined(), -1, name => name == "first" ? first : name == "then" ? clause : null);
				}
				if (draft.Repeat > 1)
				{
					List<SentencePart> whole = sentence;
					List<SentencePart> times = new List<SentencePart> { new SentencePart(TimesSlot()) };
					sentence = Expand(AbilityWords.TimesJoined(), -1, name => name == "sentence" ? whole : name == "times" ? times : null);
				}
				return Finished(sentence);
			}

			/// <summary>A following effect's clause: as it is ("then hits it ..."), with its condition ("then if it has a burn, hits it ..., otherwise ..."), or one of two at random.</summary>
			private List<SentencePart> ThenParts(AbilityEffect then, int clause)
			{
				ThenForm form = FormOf(draft, then);
				if (then.If == null)
				{
					string template = AbilityWords.Then(then.What, form) ?? AbilityWords.Then(then.What, ThenForm.It) ?? AbilityWords.Then(EffectKind.Damage, ThenForm.It);
					return Expand(template, clause, null);
				}
				List<SentencePart> does = Expand(AbilityWords.Do(then.What, form), clause, null);
				List<SentencePart> otherwise = then.Otherwise != null ? Expand(AbilityWords.Do(then.Otherwise.What, form), AbilityDraft.OtherwiseClause + clause, null) : null;
				if (then.If.Kind == ConditionKind.Chance)
				{
					List<SentencePart> chance = new List<SentencePart> { new SentencePart(ConditionSlot(then, clause, AbilityWords.ChanceWord())) };
					return Expand(AbilityWords.OneOf(), -1, name => name == "chance" ? chance : name == "do" ? does : name == "else" ? otherwise : null);
				}
				List<SentencePart> condition = Expand(AbilityWords.Condition(then.If.Kind, form), clause, null);
				return Expand(otherwise != null ? AbilityWords.IfElse() : AbilityWords.If(), -1, name => name == "condition" ? condition : name == "do" ? does : name == "else" ? otherwise : null);
			}

			/// <summary>An always-on ability's sentence: what it always has ("Gerald always has +2 armor"), then what it does at the start of each turn and when hit, each when it has one.</summary>
			private List<SentencePart> AlwaysParts()
			{
				StatusBody body = draft.Always ?? new StatusBody();
				List<SentencePart> sentence = Expand(AbilityWords.Always(), 0, null);
				foreach ((AbilityEffect effect, int clause, string template) in new[] { (body.EachTurn, AbilityDraft.EachTurnClause, AbilityWords.EachTurn(body.EachTurn?.What ?? EffectKind.Heal)), (body.WhenHit, AbilityDraft.WhenHitClause, AbilityWords.WhenHit(body.WhenHit?.What ?? EffectKind.Damage)) })
				{
					if (effect == null)
					{
						continue;
					}
					List<SentencePart> part = Expand(template, clause, null);
					List<SentencePart> first = sentence;
					sentence = Expand(AbilityWords.AlwaysJoined(), -1, name => name == "first" ? first : name == "then" ? part : null);
				}
				return sentence;
			}

			private List<SentencePart> Expand(string template, int clause, Func<string, List<SentencePart>> pieces)
			{
				List<SentencePart> parts = new List<SentencePart>();
				foreach ((string text, string name, string span) in Tokens(template))
				{
					if (name == null)
					{
						parts.Add(new SentencePart(text));
						continue;
					}
					List<SentencePart> piece = pieces?.Invoke(name);
					if (piece != null)
					{
						parts.AddRange(piece);
						continue;
					}
					SentenceSlot slot = clause >= 0 ? Slot(name, span, clause) : null;
					parts.Add(slot != null ? new SentencePart(slot) : new SentencePart(span ?? "{" + name + "}"));
				}
				return parts;
			}

			private SentenceSlot Slot(string name, string span, int clause)
			{
				AbilityEffect effect = draft.EffectAt(clause);
				int place = clause == 0 ? 0 : clause;
				switch (name)
				{
					case "caster":
						return new SentenceSlot(SlotField.Caster, clause, string.IsNullOrEmpty(caster) ? AbilityWords.Caster() : caster, caster, null);
					case "kind":
						return new SentenceSlot(SlotField.Kind, clause, span, draft.Kind, Enum.GetValues(typeof(AbilityKind)).Cast<AbilityKind>().Select(k => new SlotChoice(k, AbilityWords.KindLabel(k), k == draft.Kind)).ToList());
					case "target":
						if (draft.Kind == AbilityKind.Summon || draft.Kind == AbilityKind.Teleport)
						{
							return new SentenceSlot(SlotField.Target, clause, span ?? AbilityWords.Target(draft.Target), draft.Target, AbilityDraft.TargetsOf(draft.Kind).Select(t => new SlotChoice(t, AbilityWords.TargetChoice(draft.Kind, t), t == draft.Target)).ToList());
						}
						return new SentenceSlot(SlotField.Target, clause, span ?? AbilityWords.Target(draft.Target), draft.Target, AbilityDraft.TargetsOf(draft.Kind).Where(t => t != AbilityTarget.Hex).Select(t => new SlotChoice(t, AbilityWords.Target(t), t == draft.Target)).ToList());
					case "reach":
						return new SentenceSlot(SlotField.Reach, clause, AbilityWords.Reach(draft.Reach), draft.Reach, Choices(Reaches(), draft.Reach, r => AbilityWords.Reach(r)));
					case "area":
						return new SentenceSlot(SlotField.Area, clause, AbilityWords.Area(draft.Area), draft.Area, Choices(Areas(), draft.Area, AreaLabel));
					case "amount":
						if (effect == null)
						{
							return null;
						}
						bool health = effect.What == EffectKind.Heal;
						Func<AbilityAmount, string> worded = a => attackDamage.HasValue ? AbilityWords.Known(a, attackDamage.Value, health) : AbilityWords.Health(AbilityWords.Formula(a), health);
						string words = amountWords != null ? AbilityWords.Health(amountWords(effect, place), health) : worded(effect.Amount);
						bool flatOnly = clause == AbilityDraft.EachTurnClause || clause == AbilityDraft.WhenHitClause || effect.What == EffectKind.Armor;
						IEnumerable<AbilityAmount> offered = flatOnly ? Enumerable.Range(1, 6).Select(v => AbilityAmount.Flat(v)) : Amounts();
						return new SentenceSlot(SlotField.Amount, clause, words, effect.Amount, Choices(offered, effect.Amount, worded), attackDamage.HasValue && !effect.Amount.IsFormula ? effect.Amount.For(attackDamage.Value) : (int?)null);
					case "type":
						return effect == null ? null : new SentenceSlot(SlotField.Type, clause, AbilityWords.Type(effect.Type), effect.Type, Enum.GetValues(typeof(DamageKind)).Cast<DamageKind>().Select(t => new SlotChoice(t, AbilityWords.Type(t), t == effect.Type)).ToList());
					case "status":
						if (effect == null)
						{
							return null;
						}
						bool named = !string.IsNullOrEmpty(effect.StatusId);
						IEnumerable<StatusKind> kinds = Enum.GetValues(typeof(StatusKind)).Cast<StatusKind>().Where(s => effect.What != EffectKind.Cleanse || AbilityJson.GameModifiers.ContainsKey(s));
						List<SlotChoice> statuses = kinds.Select(s => new SlotChoice(s, AbilityWords.Status(s, s == effect.Status ? effect.Size : AbilityEffect.UsualSize(s)), !named && s == effect.Status)).ToList();
						foreach (StatusCard card in draft.Statuses.Where(c => c.Id != effect.StatusId))
						{
							statuses.Add(new SlotChoice(card.Id, GameNames.Status(card.Id), false));
						}
						if (named)
						{
							statuses.Insert(0, new SlotChoice(effect.StatusId, AbilityWords.Status(effect), true));
						}
						return new SentenceSlot(SlotField.Status, clause, AbilityWords.Status(effect), named ? (object)effect.StatusId : effect.Status, statuses);
					case "turns":
						return effect == null ? null : new SentenceSlot(SlotField.Turns, clause, AbilityWords.Turns(effect.Turns), effect.Turns, InOrder(new[] { 1, 2, 3, 4 }, effect.Turns, AbilityWords.Turns, ForGood));
					case "distance":
						return effect == null ? null : new SentenceSlot(SlotField.Distance, clause, AbilityWords.Distance(effect.What, effect.Distance), effect.Distance, InOrder(new[] { 1, 2, 3 }, effect.Distance, d => AbilityWords.Distance(effect.What, d)));
					case "then":
						if (clause == 0 || effect == null)
						{
							return null;
						}
						List<SlotChoice> thenKinds = ThenKinds.Select(k => new SlotChoice(k, AbilityWords.ThenLabel(k), k == effect.What)).ToList();
						bool chance = clause > AbilityDraft.OtherwiseClause && draft.Then[clause - AbilityDraft.OtherwiseClause - 1].If?.Kind == ConditionKind.Chance;
						if (!chance)
						{
							thenKinds.Add(new SlotChoice(null, clause > AbilityDraft.OtherwiseClause ? AbilityWords.OtherwiseRemoveLabel() : AbilityWords.ThenLabel(null), false));
						}
						return new SentenceSlot(SlotField.Then, clause, span, effect.What, thenKinds);
					case "unit":
					case "moves":
					case "condition":
					case "cstatus":
					case "cvalue":
					case "body":
					case "eachturn":
					case "whenhit":
						return KindSlot(name, span, clause);
					case "who":
						if (clause == 0 || clause > AbilityDraft.OtherwiseClause)
						{
							return null;
						}
						IEnumerable<EffectWho> whos = draft.Form == AbilityForm.Itself || effect.What == EffectKind.Push || effect.What == EffectKind.Pull ? new EffectWho[0] : new[] { EffectWho.Targets, EffectWho.Caster };
						return new SentenceSlot(SlotField.Who, clause, span, effect.Who, whos.Select(w => new SlotChoice(w, AbilityWords.WhoLabel(w), w == effect.Who)).ToList());
					default:
						return null;
				}
			}

			/// <summary>"3 times": how many times it does all it does.</summary>
			private SentenceSlot TimesSlot()
			{
				return new SentenceSlot(SlotField.Times, 0, AbilityWords.Times(draft.Repeat), draft.Repeat, InOrder(new[] { 1, 2, 3, 4, 5 }, draft.Repeat, AbilityWords.Times));
			}

			/// <summary>A following effect's condition chip: what it asks (a status, low health, a pick at random) or none.</summary>
			private SentenceSlot ConditionSlot(AbilityEffect then, int clause, string text)
			{
				List<SlotChoice> asks = new List<SlotChoice>
				{
					new SlotChoice(ConditionKind.HasStatus, AbilityWords.ConditionLabel(ConditionKind.HasStatus), then.If?.Kind == ConditionKind.HasStatus),
					new SlotChoice(ConditionKind.HealthBelow, AbilityWords.ConditionLabel(ConditionKind.HealthBelow), then.If?.Kind == ConditionKind.HealthBelow),
					new SlotChoice(ConditionKind.Chance, AbilityWords.ConditionLabel(ConditionKind.Chance), then.If?.Kind == ConditionKind.Chance),
					new SlotChoice(null, AbilityWords.ConditionLabel(null), false)
				};
				return new SentenceSlot(SlotField.Condition, clause, text, then.If?.Kind, asks);
			}

			/// <summary>The further kinds' slots: a summon's unit, who a teleport moves, a condition and what it asks about, an always-on ability's stats and states, and what it does each turn and when hit.</summary>
			private SentenceSlot KindSlot(string name, string span, int clause)
			{
				AbilityEffect effect = draft.EffectAt(clause);
				switch (name)
				{
					case "unit":
						return effect == null ? null : new SentenceSlot(SlotField.Unit, clause, AbilityWords.Unit(effect.Unit), effect.Unit, new List<SlotChoice> { new SlotChoice(effect.Unit, AbilityWords.Unit(effect.Unit), true) });
					case "moves":
						if (effect == null || effect.What != EffectKind.Teleport || effect.Moves == TeleportHow.ToHex)
						{
							return null;
						}
						return new SentenceSlot(SlotField.Moves, clause, span, effect.Moves, new[] { TeleportHow.ToTarget, TeleportHow.Bring }.Select(m => new SlotChoice(m, AbilityWords.MovesLabel(m), m == effect.Moves)).ToList());
					case "condition":
						return effect?.If == null ? null : ConditionSlot(effect, clause, span);
					case "cstatus":
						if (effect?.If == null)
						{
							return null;
						}
						bool named = !string.IsNullOrEmpty(effect.If.StatusId);
						List<SlotChoice> statuses = AbilityJson.GameModifiers.Keys.Select(s => new SlotChoice(s, AbilityWords.Status(s, 1), !named && s == effect.If.Status)).ToList();
						foreach (StatusCard card in draft.Statuses.Where(c => c.Id != effect.If.StatusId))
						{
							statuses.Add(new SlotChoice(card.Id, GameNames.Status(card.Id), false));
						}
						if (named)
						{
							statuses.Insert(0, new SlotChoice(effect.If.StatusId, GameNames.Status(effect.If.StatusId), true));
						}
						string shown = named ? GameNames.Status(effect.If.StatusId) : AbilityWords.Status(effect.If.Status, 1);
						return new SentenceSlot(SlotField.ConditionStatus, clause, shown, named ? (object)effect.If.StatusId : effect.If.Status, statuses);
					case "cvalue":
						return effect?.If == null ? null : new SentenceSlot(SlotField.ConditionValue, clause, effect.If.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), effect.If.Value, InOrder(Enumerable.Range(1, 10), effect.If.Value, v => v.ToString(System.Globalization.CultureInfo.InvariantCulture)));
					case "body":
						StatusBody body = draft.Always ?? new StatusBody();
						string words = AbilityWords.Body(body);
						return new SentenceSlot(SlotField.Body, clause, words, body, new List<SlotChoice> { new SlotChoice(body, words, true) });
					case "eachturn":
					case "whenhit":
						if (effect == null)
						{
							return null;
						}
						bool turn = name == "eachturn";
						SlotField field = turn ? SlotField.EachTurn : SlotField.WhenHit;
						List<SlotChoice> does = new[] { EffectKind.Heal, EffectKind.Damage }.Select(k => new SlotChoice(k, turn ? AbilityWords.EachTurnLabel(k) : AbilityWords.WhenHitLabel(k), k == effect.What)).ToList();
						does.Add(new SlotChoice(null, AbilityWords.ThenLabel(null), false));
						return new SentenceSlot(field, clause, span, effect.What, does);
					default:
						return null;
				}
			}

			private IEnumerable<AbilityReach> Reaches()
			{
				if (draft.Kind == AbilityKind.Dash)
				{
					return Enumerable.Range(2, 5).Select(h => new AbilityReach(ReachKind.Hexes, h));
				}
				List<AbilityReach> reaches = new List<AbilityReach>();
				if (draft.Form == AbilityForm.One)
				{
					reaches.Add(new AbilityReach(ReachKind.Adjacent));
				}
				reaches.AddRange(Enumerable.Range(draft.Form == AbilityForm.One ? 2 : 1, draft.Form == AbilityForm.One ? 5 : 6).Select(h => new AbilityReach(ReachKind.Hexes, h)));
				reaches.Add(new AbilityReach(ReachKind.AttackRange));
				return reaches;
			}

			private IEnumerable<AbilityArea> Areas()
			{
				foreach (AreaShape shape in AbilityDraft.ShapesOf(draft.Kind))
				{
					IEnumerable<int> sizes = shape == AreaShape.Line ? new[] { 3, 4, 5 } : shape == AreaShape.Cone ? new[] { 2, 3 } : shape == AreaShape.Around ? new[] { 1, 2 } : new[] { 1, 2, 3 };
					foreach (int size in sizes)
					{
						yield return new AbilityArea(shape, size, shape == draft.Area.Shape ? draft.Area.Width : 0);
					}
				}
			}

			private static IEnumerable<AbilityAmount> Amounts()
			{
				return new[] { AbilityAmount.Attack(0, 1) }.Concat(new[] { 0, 1, 2, 3, -1 }.Select(b => AbilityAmount.Attack(b))).Concat(Enumerable.Range(1, 6).Select(v => AbilityAmount.Flat(v)));
			}

			private static string AreaLabel(AbilityArea area)
			{
				return area.Shape == AreaShape.Around ? AbilityWords.AroundChoice(AbilityWords.Area(area)) : AbilityWords.Area(area);
			}

			/// <summary>Whole-number choices with the current one put in its place among them (a typed one between the others, so a stepper moves on from it), and a last one after them all (a status's "for good"), when given.</summary>
			private static List<SlotChoice> InOrder(IEnumerable<int> values, int current, Func<int, string> label, int? last = null)
			{
				List<int> all = values.Where(v => v != last).ToList();
				if (!all.Contains(current) && current != last)
				{
					all.Add(current);
				}
				all.Sort();
				if (last.HasValue)
				{
					all.Add(last.Value);
				}
				return all.Select(v => new SlotChoice(v, label(v), v == current)).ToList();
			}

			private static List<SlotChoice> Choices<T>(IEnumerable<T> values, T current, Func<T, string> label)
			{
				List<T> all = values.ToList();
				if (!all.Contains(current))
				{
					all.Insert(0, current);
				}
				return all.Select(v => new SlotChoice(v, label(v), Equals(v, current))).ToList();
			}

			/// <summary>The parts with neighbouring texts joined, runs of spaces made one and spaces before punctuation taken out, the first letter capitalised and the language's full stop at the end.</summary>
			private static List<SentencePart> Finished(List<SentencePart> parts)
			{
				List<SentencePart> joined = new List<SentencePart>();
				StringBuilder text = new StringBuilder();
				foreach (SentencePart part in parts)
				{
					if (part.Slot == null)
					{
						text.Append(part.Text);
						continue;
					}
					if (string.IsNullOrEmpty(part.Text))
					{
						continue;
					}
					if (text.Length > 0)
					{
						joined.Add(new SentencePart(text.ToString()));
						text.Clear();
					}
					joined.Add(part);
				}
				if (text.Length > 0)
				{
					joined.Add(new SentencePart(text.ToString()));
				}
				for (int i = 0; i < joined.Count; i++)
				{
					if (joined[i].Slot != null)
					{
						continue;
					}
					string tidy = Regex.Replace(joined[i].Text, " {2,}", " ");
					tidy = Regex.Replace(tidy, " +([,.;:!?。，、])", "$1");
					if (i == 0)
					{
						tidy = tidy.TrimStart();
					}
					if (i == joined.Count - 1)
					{
						tidy = tidy.TrimEnd();
					}
					joined[i] = new SentencePart(tidy);
				}
				joined.RemoveAll(p => p.Slot == null && p.Text.Length == 0);
				if (joined.Count > 0)
				{
					SentencePart first = joined[0];
					string capital = Capitalised(first.Text);
					joined[0] = first.Slot != null ? new SentencePart(first.Slot.WithText(capital)) : new SentencePart(capital);
					string last = joined[joined.Count - 1].Text;
					if (last.Length == 0 || ".!?。！？…".IndexOf(last[last.Length - 1]) < 0)
					{
						joined.Add(new SentencePart(StudioText.Get("common.full_stop")));
					}
				}
				return joined;
			}

			private static string Capitalised(string text)
			{
				return string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
			}
		}
	}
}
