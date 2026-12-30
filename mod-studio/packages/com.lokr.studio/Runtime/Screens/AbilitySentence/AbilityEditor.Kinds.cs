using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Abilities;

namespace Lokr.Studio
{
	public sealed partial class AbilityEditor
	{
		/// <summary>Whether all it does can be done several times (not a dash, teleport, swap or always-on ability).</summary>
		public bool CanRepeat => AbilitySentence.CanRepeat(Draft);

		/// <summary>Has it do all it does this many times (1: once).</summary>
		public void SetRepeat(int times)
		{
			ReadOnly();
			Change(AbilitySentence.WithRepeat(Draft, times));
			StudioEvents.Raise("ability.changed", ("part", SlotField.Times));
		}

		/// <summary>Adds a following effect with a condition ("then if it has a burn, gives it a stun") or one of two at random.</summary>
		public void AddConditioned(ConditionKind kind)
		{
			ReadOnly();
			Change(AbilitySentence.AddConditioned(Draft, kind));
			StudioEvents.Raise("ability.changed", ("part", SlotField.Condition));
		}

		/// <summary>Whether an always-on ability can have what it does at the start of each turn (or when hit) added: it has none yet.</summary>
		public bool CanAddAlways(bool eachTurn)
		{
			return !Advanced && Draft.Kind == AbilityKind.Passive && Draft.Always != null && (eachTurn ? Draft.Always.EachTurn == null : Draft.Always.WhenHit == null);
		}

		/// <summary>Whether the sentence's "+" offers anything: a following effect, a condition, several times, or an always-on ability's each turn or when hit.</summary>
		public bool CanAddMore => CanAddThen || CanRepeat && Draft.Repeat == 1 || CanAddAlways(true) || CanAddAlways(false);

		/// <summary>Adds what an always-on ability does at the start of each turn (a heal of 1) or when hit (1 damage back).</summary>
		public void AddAlways(bool eachTurn)
		{
			ReadOnly();
			Change(AbilitySentence.WithAlways(Draft, eachTurn));
			StudioEvents.Raise("ability.changed", ("part", eachTurn ? SlotField.EachTurn : SlotField.WhenHit));
		}

		/// <summary>Sets a status body: the always-on ability's (statusId null), or a status of its own by id (made when it has none of that id).</summary>
		public void SetBody(string statusId, StatusBody body)
		{
			ReadOnly();
			Change(AbilitySentence.WithBody(Draft, statusId, body));
			StudioEvents.Raise("ability.changed", ("part", SlotField.Body));
		}

		/// <summary>Takes a status of its own out (the effects giving it give a burn instead).</summary>
		public void RemoveStatus(string statusId)
		{
			ReadOnly();
			Change(AbilitySentence.WithoutStatus(Draft, statusId));
			StudioEvents.Raise("ability.changed", ("part", SlotField.Status));
		}

		/// <summary>Gives an amount slot a formula of one's own (checked as the game reads formulas: ExpressionCheck); null when taken, else why not.</summary>
		public string SetFormula(SentenceSlot slot, string formula)
		{
			string text = (formula ?? "").Trim();
			if (slot == null || slot.Field != SlotField.Amount)
			{
				return StudioText.Sentence(StudioText.Get("ability_screen.formula.not_here"));
			}
			if (text.Length == 0)
			{
				return StudioText.Sentence(StudioText.Get("ability_screen.formula.empty"));
			}
			Lokr.Studio.Abilities.Advanced.ExpressionFault? fault = Lokr.Studio.Abilities.Advanced.ExpressionCheck.Check(text, Lokr.Studio.Abilities.Advanced.AdvancedFormat.Current);
			if (fault.HasValue && fault.Value.Fatal)
			{
				return StudioText.Sentence(StudioText.Get("ability_screen.formula.bad", ("why", AdvancedWords.Fault(fault.Value, null))));
			}
			if (Regex.IsMatch(text, "^%[A-Za-z_][A-Za-z0-9_]*$"))
			{
				return StudioText.Sentence(StudioText.Get("ability_screen.formula.bare_name"));
			}
			Apply(slot, new SlotChoice(AbilityAmount.Formula(text), text, false));
			return null;
		}

		/// <summary>Sets a summon's unit (a unit definition id of the game's or a mod's).</summary>
		public void SetUnit(SentenceSlot slot, string unit)
		{
			Apply(slot, new SlotChoice(unit, unit, false));
		}

		/// <summary>An id for a new status of its own named so (&lt;ability id&gt;_&lt;name in letters&gt;), not one of its own nor one of the mod's others; a new ability's follows the id it is first saved under (StatusesFollowing).</summary>
		public string NewStatusId(string name, IEnumerable<string> taken = null)
		{
			string stem = Regex.Replace((name ?? "").ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');
			string ability = IsNew ? SavedId() : Draft.Id;
			if (IsNew)
			{
				statusStems.Add(ability);
			}
			string start = ability + "_" + (stem.Length == 0 ? "status" : stem);
			HashSet<string> used = new HashSet<string>(taken ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
			used.UnionWith(Draft.Statuses.Select(c => c.Id));
			for (int n = 1; ; n++)
			{
				string id = n == 1 ? start : start + "_" + n;
				if (!used.Contains(id))
				{
					return id;
				}
			}
		}

		/// <summary>The mod's statuses of its own, each once (modifier ids are shared by every ability), with the ability defining it and those giving it, cleansing it or asking for it (by id), this ability as it is now in place of its saved file.</summary>
		public List<ModStatus> ModStatuses()
		{
			Dictionary<string, ModStatus> found = new Dictionary<string, ModStatus>(StringComparer.Ordinal);
			Action<string, OrderedJson> scan = (abilityId, json) =>
			{
				foreach (KeyValuePair<string, OrderedJson> modifier in json?[Abilities.Advanced.AdvancedFormat.ModifiersField]?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>())
				{
					if (Regex.IsMatch(modifier.Key, "_(slow|shield|damage_up|armor_up|summoned)(_[0-9]+)?$") || modifier.Key == AbilityJson.AlwaysModifier(abilityId))
					{
						continue;
					}
					if (!found.TryGetValue(modifier.Key, out ModStatus status))
					{
						found[modifier.Key] = status = new ModStatus { Id = modifier.Key, DefinedIn = abilityId, Body = AbilityJson.ReadBody(modifier.Value, false) };
					}
				}
			};
			Dictionary<string, OrderedJson> abilities = new Dictionary<string, OrderedJson>(StringComparer.Ordinal);
			foreach ((string id, string file) in AbilityFiles.List(ModRoot))
			{
				if (id == Draft.Id)
				{
					continue;
				}
				try
				{
					AbilityDraft other = AbilityFiles.Load(ModRoot, id);
					if (other != null)
					{
						abilities[id] = AbilityJson.Write(other);
					}
				}
				catch (Exception exception) when (exception is IOException || exception is FormatException)
				{
					UnityEngine.Debug.LogWarning("STUDIO_ABILITY_SCREEN " + id + " couldn't be read for its statuses: " + exception.Message);
				}
			}
			abilities[GameId] = AbilityJson.Write(Draft);
			foreach (KeyValuePair<string, OrderedJson> ability in abilities)
			{
				scan(ability.Key, ability.Value);
			}
			foreach (KeyValuePair<string, OrderedJson> ability in abilities)
			{
				string text = ability.Value.ToString();
				foreach (ModStatus status in found.Values)
				{
					if (Regex.IsMatch(text, "[\"#]" + Regex.Escape(status.Id) + "[\"),]") && !status.UsedBy.Contains(ability.Key))
					{
						status.UsedBy.Add(ability.Key);
					}
				}
			}
			return found.Values.OrderBy(s => s.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The problems of the further kinds: a summon of a unit the game and the mods haven't, a summon with no name (as the import's checks say), a status of its own with no name.</summary>
		private IEnumerable<ScreenProblem> KindProblems()
		{
			if (Advanced)
			{
				yield break;
			}
			foreach (AbilityEffect summon in Draft.Effects.Where(e => e.What == EffectKind.Summon))
			{
				if (UnitExists != null && !UnitExists(summon.Unit))
				{
					yield return new ScreenProblem
					{
						Text = StudioText.Sentence(StudioText.Get("ability_screen.problem.no_unit", ("unit", summon.Unit ?? ""))),
						Fix = StudioText.Get("ability_screen.fix.summon", ("unit", AbilityWords.Unit(AbilityDraft.SummonUsual))),
						Fixed = d => With(d, c => c.Main.Unit = AbilityDraft.SummonUsual),
						Error = true
					};
				}
				else if (UnitNamed != null && !UnitNamed(summon.Unit))
				{
					yield return new ScreenProblem { Text = StudioText.Sentence(StudioText.Get("ability_screen.problem.summon_no_name", ("unit", summon.Unit ?? ""))) };
				}
			}
			foreach (StatusCard card in Draft.Statuses)
			{
				if (string.IsNullOrWhiteSpace(TextOf(card.NameKey)))
				{
					yield return new ScreenProblem { Text = StudioText.Sentence(StudioText.Get("ability_screen.problem.status_no_name", ("status", card.Id))) };
				}
			}
		}

		/// <summary>A status slot's words when it names a status of the ability's own its name was given here (the name typed on its card, not yet saved), else null.</summary>
		private string OwnStatusName(SentencePart part)
		{
			if (part.Slot == null || part.Slot.Field != SlotField.Status && part.Slot.Field != SlotField.ConditionStatus || !(part.Slot.Value is string id) || Draft.Statuses.All(c => c.Id != id))
			{
				return null;
			}
			string name = TextOf(StatusCard.NameKeyOf(id));
			return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
		}

		/// <summary>A description with each status of the ability's own named as its card names it (its name typed here may not be in the mod's texts yet).</summary>
		private string OwnStatusNames(string description)
		{
			string text = description ?? "";
			foreach (StatusCard card in Draft.Statuses)
			{
				string name = TextOf(card.NameKey);
				if (!string.IsNullOrWhiteSpace(name))
				{
					text = text.Replace(GameNames.Status(card.Id), name.Trim());
				}
			}
			return text;
		}

		/// <summary>Says whether the game or a mod has a unit of an id (set by the screen from its content; null: not checked).</summary>
		public Func<string, bool> UnitExists { get; set; }

		/// <summary>Says whether a unit of an id has a name the fight shows (set by the screen; null: not checked).</summary>
		public Func<string, bool> UnitNamed { get; set; }
	}

	/// <summary>One of a mod's statuses of its own: its modifier's id, the ability defining it, its body when the card models it (else null: edited in Advanced), and the abilities naming it (giving, cleansing or asking for it).</summary>
	public sealed class ModStatus
	{
		/// <summary>Its modifier's id.</summary>
		public string Id;

		/// <summary>The ability whose Modifiers define it.</summary>
		public string DefinedIn;

		/// <summary>What it is while on, or null when the card can't show it all.</summary>
		public StatusBody Body;

		/// <summary>The abilities naming it, the one defining it among them when it gives it.</summary>
		public List<string> UsedBy = new List<string>();
	}
}
