using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>What an ability slot of the strip holds: the basic attack, a level's pick, an enemy's ability its AI uses, or how an enemy moves.</summary>
	public enum WorkbenchSlotKind
	{
		Basic,
		Pick,
		Trait,
		Moves
	}

	/// <summary>One card of the abilities strip: what it is, the level (for a pick) and place, and the ability in it (null: empty).</summary>
	public sealed class WorkbenchSlot
	{
		public WorkbenchSlotKind Kind;

		public int Level;

		public int Index;

		public string Ability;
	}

	/// <summary>A group of cards under one heading: the basic attack, each level's picks (a hero's), its abilities and how it moves (an enemy's).</summary>
	public sealed class WorkbenchSlotGroup
	{
		public string Title;

		public List<WorkbenchSlot> Slots = new List<WorkbenchSlot>();
	}

	/// <summary>The abilities strip's cards for a character: a hero's basic attack and its level picks (1, 3 and 3 slots, the most the game holds; more only while it has more, which its checks flag), an enemy's basic attack, the abilities its AI uses (with an empty slot to add one) and how it moves; and each ability's words for its card (its name in the game's or mod's text, a short hint of what it is).</summary>
	public static class WorkbenchAbilities
	{
		/// <summary>The groups of cards for a draft.</summary>
		public static List<WorkbenchSlotGroup> Groups(CharacterDraft draft)
		{
			List<WorkbenchSlotGroup> groups = new List<WorkbenchSlotGroup>();
			WorkbenchSlotGroup basic = new WorkbenchSlotGroup { Title = StudioText.Get("workbench.abilities.basic") };
			basic.Slots.Add(new WorkbenchSlot { Kind = WorkbenchSlotKind.Basic, Ability = draft.BasicAttack });
			groups.Add(basic);
			if (draft.Kind == CharacterKind.Hero)
			{
				for (int level = 0; level < draft.Picks.Count; level++)
				{
					int slots = Math.Max(Math.Min(draft.PickSlots[level], CharacterDraft.MostPicksAt(level)), draft.Picks[level].Count);
					WorkbenchSlotGroup picks = new WorkbenchSlotGroup { Title = StudioText.Plural("workbench.abilities.level_picks", slots, ("level", level + 1)) };
					for (int i = 0; i < slots; i++)
					{
						picks.Slots.Add(new WorkbenchSlot { Kind = WorkbenchSlotKind.Pick, Level = level, Index = i, Ability = i < draft.Picks[level].Count ? draft.Picks[level][i] : null });
					}
					groups.Add(picks);
				}
				return groups;
			}
			WorkbenchSlotGroup traits = new WorkbenchSlotGroup { Title = StudioText.Get("workbench.abilities.enemy_abilities") };
			for (int i = 0; i < draft.Traits.Count; i++)
			{
				traits.Slots.Add(new WorkbenchSlot { Kind = WorkbenchSlotKind.Trait, Index = i, Ability = draft.Traits[i] });
			}
			traits.Slots.Add(new WorkbenchSlot { Kind = WorkbenchSlotKind.Trait, Index = draft.Traits.Count });
			groups.Add(traits);
			WorkbenchSlotGroup moves = new WorkbenchSlotGroup { Title = StudioText.Get("workbench.abilities.moves") };
			moves.Slots.Add(new WorkbenchSlot { Kind = WorkbenchSlotKind.Moves });
			groups.Add(moves);
			return groups;
		}

		/// <summary>An ability's name for its card: the game's or the mod's own text for it; one the content has without a name (the game's AI helpers, such as retreat_if_weak_troll_ai) by its id made readable (Readable); one the content doesn't know by its id, so the modder sees what is named.</summary>
		public static string Name(StudioContent content, string abilityId)
		{
			if (string.IsNullOrEmpty(abilityId))
			{
				return null;
			}
			CatalogueAbility ability = content?.Catalogue.Ability(abilityId);
			if (ability == null)
			{
				return abilityId;
			}
			return content.Catalogue.Text(ability.nameKey) ?? Readable(abilityId);
		}

		/// <summary>The words an id's name is read without (what kind of skill it is, not what it does).</summary>
		private static readonly string[] Unsaid = { "ai", "trait", "skill", "modifier" };

		/// <summary>An ability's id as words to show: split at _ and capitals, its kind words (ai, trait) dropped, the first word capitalised ("retreat_if_weak_troll_ai": "Retreat if weak troll"); the id itself when nothing is left.</summary>
		public static string Readable(string abilityId)
		{
			string spaced = System.Text.RegularExpressions.Regex.Replace(abilityId ?? "", "([a-z0-9])([A-Z])", "$1 $2").Replace('_', ' ').Replace('-', ' ');
			List<string> words = spaced.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(w => w.ToLowerInvariant()).Where(w => !Unsaid.Contains(w)).ToList();
			if (words.Count == 0)
			{
				return abilityId;
			}
			string said = string.Join(" ", words);
			return char.ToUpperInvariant(said[0]) + said.Substring(1);
		}

		/// <summary>A short hint of what an ability is, from what its settings say (AbilityHints): always on, an area, helps, melee, ranged or on itself; null when nothing says.</summary>
		public static string Hint(IEnumerable<string> hints)
		{
			List<string> said = (hints ?? Enumerable.Empty<string>()).ToList();
			if (said.Contains(AbilityHints.Trait))
			{
				return StudioText.Get("workbench.hint.trait");
			}
			if (said.Contains(AbilityHints.Area))
			{
				return StudioText.Get("workbench.hint.area");
			}
			if (said.Contains(AbilityHints.Helps))
			{
				return StudioText.Get("workbench.hint.helps");
			}
			if (said.Contains(AbilityHints.Melee))
			{
				return StudioText.Get("workbench.hint.melee");
			}
			if (said.Contains(AbilityHints.Ranged))
			{
				return StudioText.Get("workbench.hint.ranged");
			}
			if (said.Contains(AbilityHints.Self))
			{
				return StudioText.Get("workbench.hint.self");
			}
			return null;
		}
	}
}
