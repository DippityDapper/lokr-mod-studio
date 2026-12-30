using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>The parts of a character a difference from the unit it started from is about, as codes.</summary>
	public static class CharacterDifferenceFields
	{
		public const string Name = "name";

		public const string Kind = "kind";

		public const string Body = "body";

		public const string Levels = "levels";

		public const string Stat = "stat";

		public const string BasicAttack = "basic_attack";

		public const string TraitAdded = "trait_added";

		public const string TraitRemoved = "trait_removed";

		public const string PickAdded = "pick_added";

		public const string PickRemoved = "pick_removed";

		public const string Moves = "moves";

		public const string Roster = "roster";

		public const string Legend = "legend";

		public const string Locked = "locked";

		public const string Lore = "lore";

		public const string Portraits = "portraits";
	}

	/// <summary>One way a character differs from the game unit it was started from, as a code with its values (CharacterDifferenceFields; never words): the level (0 for the first, -1 when it isn't a level's), the stat, the ability, the numbers before and now, and whether it can be undone.</summary>
	public sealed class CharacterDifference
	{
		public string Field;

		public int Level = -1;

		public string Stat;

		public string Ability;

		public double? From;

		public double? To;

		public bool CanUndo = true;

		/// <summary>"stat health_max at 0: 6 to 8", for logs and tests.</summary>
		public override string ToString()
		{
			return Field + (Stat != null ? " " + Stat : "") + (Ability != null ? " " + Ability : "") + (Level >= 0 ? " at " + Level : "") + (From.HasValue || To.HasValue ? ": " + From + " to " + To : "");
		}
	}

	/// <summary>What's different between a character and the game unit it was started from (the start: that unit copied as a new character, CharacterStart.FromGameUnit): its name, hero or enemy, body, levels and each level's stats, basic attack, abilities, level picks, how it moves, roster entry, lore and portraits; and each difference undone, the start's value put back.</summary>
	public static class CharacterDifferences
	{
		/// <summary>The differences of a character from its start, in the order the workbench lists them (its name first, then its kind, body, levels and stats level by level, its abilities, then the rest); none when there is no start.</summary>
		public static List<CharacterDifference> Of(CharacterDraft draft, CharacterDraft start)
		{
			List<CharacterDifference> found = new List<CharacterDifference>();
			if (draft == null || start == null)
			{
				return found;
			}
			if ((draft.Name.InEnglish ?? "") != (start.Name.InEnglish ?? ""))
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Name, CanUndo = false });
			}
			if (draft.Kind != start.Kind)
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Kind });
			}
			if (!SameBody(draft.Body, start.Body))
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Body });
			}
			if (draft.Levels.Count != start.Levels.Count)
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Levels, From = start.Levels.Count, To = draft.Levels.Count });
			}
			for (int level = 0; level < Math.Min(draft.Levels.Count, start.Levels.Count); level++)
			{
				CharacterLevel mine = draft.Levels[level];
				CharacterLevel theirs = start.Levels[level];
				foreach (string stat in mine.Stats.Keys.Union(theirs.Stats.Keys).Where(s => s != CharacterStats.Level).OrderBy(Order).ThenBy(s => s, StringComparer.Ordinal))
				{
					double? now = mine.Get(stat);
					double? was = theirs.Get(stat);
					if (now.HasValue != was.HasValue || (now.HasValue && Math.Abs(now.Value - was.Value) > 1e-9))
					{
						found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Stat, Level = level, Stat = stat, From = was, To = now });
					}
				}
			}
			if ((draft.BasicAttack ?? "") != (start.BasicAttack ?? ""))
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.BasicAttack, Ability = draft.BasicAttack });
			}
			foreach (string added in draft.Traits.Where(t => !string.IsNullOrEmpty(t)).Except(start.Traits))
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.TraitAdded, Ability = added });
			}
			foreach (string removed in start.Traits.Where(t => !string.IsNullOrEmpty(t)).Except(draft.Traits))
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.TraitRemoved, Ability = removed });
			}
			for (int level = 0; level < Math.Min(draft.Picks.Count, start.Picks.Count); level++)
			{
				foreach (string added in draft.Picks[level].Where(p => !string.IsNullOrEmpty(p)).Except(start.Picks[level]))
				{
					found.Add(new CharacterDifference { Field = CharacterDifferenceFields.PickAdded, Level = level, Ability = added });
				}
				foreach (string removed in start.Picks[level].Where(p => !string.IsNullOrEmpty(p)).Except(draft.Picks[level]))
				{
					found.Add(new CharacterDifference { Field = CharacterDifferenceFields.PickRemoved, Level = level, Ability = removed });
				}
			}
			if (draft.Kind == CharacterKind.Enemy && start.Kind == CharacterKind.Enemy && draft.Moves != start.Moves)
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Moves });
			}
			if (draft.Kind == CharacterKind.Hero)
			{
				if (draft.Roster.OnRoster != start.Roster.OnRoster)
				{
					found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Roster });
				}
				else if (draft.Roster.OnRoster && draft.Roster.Legend != start.Roster.Legend)
				{
					found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Legend });
				}
				if (draft.Roster.OnRoster && (draft.Roster.Locked != start.Roster.Locked || (draft.Roster.UnlockAchievement ?? "") != (start.Roster.UnlockAchievement ?? "")))
				{
					found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Locked });
				}
			}
			if ((draft.Lore.InEnglish ?? "") != (start.Lore.InEnglish ?? ""))
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Lore });
			}
			if (draft.PortraitsFromPose != start.PortraitsFromPose || !draft.Portraits.OrderBy(p => p.Key).SequenceEqual(start.Portraits.OrderBy(p => p.Key)))
			{
				found.Add(new CharacterDifference { Field = CharacterDifferenceFields.Portraits });
			}
			return found;
		}

		/// <summary>Puts the start's value back for one difference (a name can't be undone: a character has its own); returns whether anything changed.</summary>
		public static bool Undo(CharacterDraft draft, CharacterDraft start, CharacterDifference difference)
		{
			if (draft == null || start == null || difference == null || !difference.CanUndo)
			{
				return false;
			}
			switch (difference.Field)
			{
				case CharacterDifferenceFields.Kind:
					draft.Kind = start.Kind;
					draft.Base = start.Base;
					UndoLevels(draft, start);
					return true;
				case CharacterDifferenceFields.Body:
					draft.Body = CopyOf(start.Body);
					return true;
				case CharacterDifferenceFields.Levels:
					UndoLevels(draft, start);
					return true;
				case CharacterDifferenceFields.Stat:
					if (difference.Level < 0 || difference.Level >= draft.Levels.Count || difference.Level >= start.Levels.Count || difference.Stat == null)
					{
						return false;
					}
					double? was = start.Levels[difference.Level].Get(difference.Stat);
					if (was.HasValue)
					{
						draft.Levels[difference.Level].Set(difference.Stat, was.Value);
					}
					else
					{
						draft.Levels[difference.Level].values.Remove(difference.Stat);
					}
					return true;
				case CharacterDifferenceFields.BasicAttack:
					draft.BasicAttack = start.BasicAttack;
					return true;
				case CharacterDifferenceFields.TraitAdded:
					return draft.Traits.Remove(difference.Ability);
				case CharacterDifferenceFields.TraitRemoved:
					draft.Traits.Insert(Math.Min(draft.Traits.Count, Math.Max(0, start.Traits.IndexOf(difference.Ability))), difference.Ability);
					return true;
				case CharacterDifferenceFields.PickAdded:
					return difference.Level >= 0 && difference.Level < draft.Picks.Count && draft.Picks[difference.Level].Remove(difference.Ability);
				case CharacterDifferenceFields.PickRemoved:
					if (difference.Level < 0 || difference.Level >= draft.Picks.Count)
					{
						return false;
					}
					List<string> picks = draft.Picks[difference.Level];
					picks.Insert(Math.Min(picks.Count, Math.Max(0, start.Picks[difference.Level].IndexOf(difference.Ability))), difference.Ability);
					return true;
				case CharacterDifferenceFields.Moves:
					draft.Moves = start.Moves;
					return true;
				case CharacterDifferenceFields.Roster:
				case CharacterDifferenceFields.Legend:
				case CharacterDifferenceFields.Locked:
					draft.Roster.OnRoster = start.Roster.OnRoster;
					draft.Roster.Legend = start.Roster.Legend;
					draft.Roster.Locked = start.Roster.Locked;
					draft.Roster.UnlockAchievement = start.Roster.UnlockAchievement;
					return true;
				case CharacterDifferenceFields.Lore:
					draft.Lore.texts.Clear();
					foreach (KeyValuePair<string, string> text in start.Lore.texts)
					{
						draft.Lore.texts[text.Key] = text.Value;
					}
					return true;
				case CharacterDifferenceFields.Portraits:
					draft.PortraitsFromPose = start.PortraitsFromPose;
					draft.Portraits.Clear();
					foreach (KeyValuePair<PortraitSlot, string> portrait in start.Portraits)
					{
						draft.Portraits[portrait.Key] = portrait.Value;
					}
					return true;
				default:
					return false;
			}
		}

		/// <summary>Whether two bodies are the same: kind, view, rig and folder.</summary>
		public static bool SameBody(CharacterBody a, CharacterBody b)
		{
			return a.Kind == b.Kind && (a.Model ?? "") == (b.Model ?? "") && (a.MetaExo ?? "") == (b.MetaExo ?? "") && (a.Folder ?? "") == (b.Folder ?? "");
		}

		/// <summary>A copy of a body.</summary>
		public static CharacterBody CopyOf(CharacterBody body)
		{
			return new CharacterBody { Kind = body.Kind, Model = body.Model, MetaExo = body.MetaExo, Folder = body.Folder, Sources = body.Sources.ToList(), Animations = body.Animations?.ToList() };
		}

		/// <summary>Gives a character as many levels as its start has, a level added back starting with the start's stats for it.</summary>
		private static void UndoLevels(CharacterDraft draft, CharacterDraft start)
		{
			int had = draft.Levels.Count;
			draft.SetLevelCount(start.Levels.Count);
			for (int level = had; level < draft.Levels.Count && level < start.Levels.Count; level++)
			{
				foreach (KeyValuePair<string, double> stat in start.Levels[level].Stats.Where(s => s.Key != CharacterStats.Level))
				{
					draft.Levels[level].Set(stat.Key, stat.Value);
				}
			}
		}

		/// <summary>A stat's place in the lists: the main five first, then those under "more", then the rest.</summary>
		private static int Order(string stat)
		{
			int main = CharacterStats.Main.ToList().IndexOf(stat);
			if (main >= 0)
			{
				return main;
			}
			int more = CharacterStats.More.ToList().IndexOf(stat);
			return more >= 0 ? CharacterStats.Main.Count + more : CharacterStats.Main.Count + CharacterStats.More.Count;
		}
	}
}
