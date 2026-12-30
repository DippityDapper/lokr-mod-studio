using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Characters
{
	/// <summary>A hero's picks as the game makes them from its skill pool (UnityDefinitionsParser's "SKILLVARIANT-HACK", CharacterFieldChecks.PoolMoved): a first level with its own skillPool of three or more, its own skills and no skillProgression of its own gets pool[0] among its skills, pool[1] as the level 2 pick and pool[2] as the level 3 pick. Read so, the workbench shows those picks (and the skill) as the game will play them; left as they were, saving writes the pool back as it was (no skillProgression, so the game keeps making them); changed, they are written as picks of its own.</summary>
	public sealed class CharacterPoolPicks
	{
		/// <summary>The pool as the file holds it.</summary>
		public IReadOnlyList<string> Pool { get; private set; }

		/// <summary>The skill the game adds from the pool (pool[0]), shown among the traits.</summary>
		public string Skill => Pool[0];

		/// <summary>Whether the skill was among the file's own skills already (then nothing was added for it).</summary>
		public bool SkillWasThere { get; private set; }

		/// <summary>The traits as read (the skill from the pool among them).</summary>
		public IReadOnlyList<string> Traits { get; private set; }

		/// <summary>The picks as read, levels 1 to 3 (none at level 1).</summary>
		public IReadOnlyList<IReadOnlyList<string>> Picks { get; private set; }

		/// <summary>The pool the game makes a unit's picks of, from its own JSON: its skillPool when it has three or more, its own skills and no skillProgression of its own; else null.</summary>
		public static List<string> Of(JSONNode own)
		{
			if (CharacterJson.Missing(own) || !own.IsObject || own.HasKey("skillProgression") || !own.HasKey("skills"))
			{
				return null;
			}
			List<string> pool = CharacterChain.Names(own[CharacterFields.SkillPool]);
			return pool != null && pool.Count >= 3 && pool.Take(3).All(p => !string.IsNullOrEmpty(p)) ? pool : null;
		}

		/// <summary>Reads a hero's picks as the game makes them when its first level's own JSON has such a pool and the draft read no picks: the draft's picks set (level 2 pool[1], level 3 pool[2]) and pool[0] added to its traits unless there; the record of it, or null when the game makes none.</summary>
		public static CharacterPoolPicks Read(CharacterDraft draft, JSONNode own)
		{
			List<string> pool = Of(own);
			if (pool == null || draft.Picks.Any(p => p.Count > 0))
			{
				return null;
			}
			bool there = draft.Traits.Contains(pool[0]) || CharacterMoves.IsMove(pool[0]);
			if (!there)
			{
				draft.Traits.Add(pool[0]);
			}
			draft.Picks[0] = new List<string>();
			draft.Picks[1] = new List<string> { pool[1] };
			draft.Picks[2] = new List<string> { pool[2] };
			for (int i = 0; i < draft.Picks.Count; i++)
			{
				draft.PickSlots[i] = Math.Max(draft.PickSlots[i], draft.Picks[i].Count);
			}
			return new CharacterPoolPicks
			{
				Pool = pool,
				SkillWasThere = there,
				Traits = draft.Traits.ToList(),
				Picks = draft.Picks.Select(p => (IReadOnlyList<string>)p.ToList()).ToList()
			};
		}

		/// <summary>Whether the draft's picks and traits are still as they were read from the pool (so saving writes the pool back as it was).</summary>
		public bool Kept(CharacterDraft draft)
		{
			if (draft.Kind != CharacterKind.Hero || draft.Picks.Count != Picks.Count)
			{
				return false;
			}
			for (int i = 0; i < Picks.Count; i++)
			{
				if (!draft.Picks[i].Where(p => !string.IsNullOrEmpty(p)).SequenceEqual(Picks[i]))
				{
					return false;
				}
			}
			return draft.Traits.OrderBy(t => t, StringComparer.Ordinal).SequenceEqual(Traits.OrderBy(t => t, StringComparer.Ordinal));
		}

		/// <summary>The skills to write while the pool is kept: the draft's without the skill the game adds itself (unless the file's own skills held it), so the game's adding it doesn't make it twice.</summary>
		public List<string> Written(List<string> skills, IReadOnlyCollection<string> hadSkills)
		{
			return SkillWasThere || hadSkills.Contains(Skill) ? skills : skills.Where(s => s != Skill).ToList();
		}
	}
}
