using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>A hero's tags for its place on the roster and its challenge skills, as the game's heroes carry them: every hero Hero; a legend Legend, ct_legend and the LEGEND state; a companion Minion and ct_minion (since 2026-12-28 the game itself gives them to a roster hero whose file leaves them out); and the challenge skills dice challenges ask a hero for (two to four on each of the game's heroes; with none it takes part in no dice challenge). A new hero gets its place's tags, putting it with the legends or the companions swaps them, and the hero page picks its skills.</summary>
	public static class CharacterRoles
	{
		/// <summary>The tag every hero has.</summary>
		public const string Hero = "Hero";

		/// <summary>A legend's tag.</summary>
		public const string Legend = "Legend";

		/// <summary>A legend's challenge tag (dice challenges for a legend, quests finding the party's legend).</summary>
		public const string LegendChallenge = "ct_legend";

		/// <summary>A companion's tag.</summary>
		public const string Minion = "Minion";

		/// <summary>A companion's challenge tag (the party's level counts it).</summary>
		public const string MinionChallenge = "ct_minion";

		/// <summary>The state a legend starts with (its legend frame in fights; the run's end looks for it).</summary>
		public const string LegendState = "LEGEND";

		/// <summary>The challenge skills quests ask a hero for, by how often the game's quests ask.</summary>
		public static readonly IReadOnlyList<string> ChallengeSkills = new[] { "ct_might", "ct_magic", "ct_athletics", "ct_craft", "ct_survival", "ct_ranged", "ct_social", "ct_stealth", "ct_perception", "ct_knowledge", "ct_wisdom", "ct_holy", "ct_unholy" };

		/// <summary>The tags of a place on the roster: Hero, then Legend and ct_legend for a legend, Minion and ct_minion for a companion.</summary>
		public static IReadOnlyList<string> PlaceTags(bool legend)
		{
			return legend ? new[] { Hero, Legend, LegendChallenge } : new[] { Hero, Minion, MinionChallenge };
		}

		/// <summary>The tags of its place (and a legend's LEGEND state) a hero's first level has neither of its own nor inherited; none for an enemy or a hero off the roster.</summary>
		public static List<string> Missing(CharacterDraft draft, ICharacterSource source)
		{
			if (draft == null || draft.Kind != CharacterKind.Hero || !draft.Roster.OnRoster || draft.Levels.Count == 0)
			{
				return new List<string>();
			}
			List<string> tags = CharacterFields.TagList(draft, 0, source);
			List<string> missing = PlaceTags(draft.Roster.Legend).Where(tag => !tags.Contains(tag)).ToList();
			if (draft.Roster.Legend && !CharacterFields.StatesOn(draft, 0, source).Contains(LegendState))
			{
				missing.Add(LegendState);
			}
			return missing;
		}

		/// <summary>Gives a hero's first level the tags of its place on the roster it lacks and takes off the other place's of its own (the LEGEND state on for a legend, off for a companion); returns whether anything changed.</summary>
		public static bool Give(CharacterDraft draft, ICharacterSource source)
		{
			if (draft == null || draft.Kind != CharacterKind.Hero || draft.Levels.Count == 0)
			{
				return false;
			}
			bool legend = draft.Roster.Legend;
			bool changed = false;
			foreach (string other in PlaceTags(!legend).Where(tag => tag != Hero))
			{
				changed |= CharacterFields.RemoveTag(draft, 0, other);
			}
			foreach (string tag in PlaceTags(legend))
			{
				changed |= CharacterFields.AddTag(draft, 0, tag, source);
			}
			changed |= CharacterFields.SetState(draft, 0, LegendState, legend, source);
			return changed;
		}

		/// <summary>Takes a character's first level's own tags of a place on the roster off, and its LEGEND state (for one made an enemy); returns whether anything changed.</summary>
		public static bool TakeOff(CharacterDraft draft, ICharacterSource source)
		{
			if (draft == null || draft.Levels.Count == 0)
			{
				return false;
			}
			bool changed = false;
			foreach (string tag in PlaceTags(true).Concat(PlaceTags(false)).Distinct())
			{
				changed |= CharacterFields.RemoveTag(draft, 0, tag);
			}
			changed |= CharacterFields.SetState(draft, 0, LegendState, false, source);
			return changed;
		}

		/// <summary>The challenge skills a hero's first level has (its own and inherited), in ChallengeSkills' order.</summary>
		public static List<string> Skills(CharacterDraft draft, ICharacterSource source)
		{
			if (draft == null || draft.Levels.Count == 0)
			{
				return new List<string>();
			}
			List<string> tags = CharacterFields.TagList(draft, 0, source);
			return ChallengeSkills.Where(tags.Contains).ToList();
		}

		/// <summary>Gives a hero's first level a challenge skill, or takes one of its own off (an inherited one stays); returns whether it changed.</summary>
		public static bool SetSkill(CharacterDraft draft, string skill, bool on, ICharacterSource source)
		{
			if (draft == null || draft.Levels.Count == 0 || !ChallengeSkills.Contains(skill))
			{
				return false;
			}
			return on ? CharacterFields.AddTag(draft, 0, skill, source) : CharacterFields.RemoveTag(draft, 0, skill);
		}
	}
}
