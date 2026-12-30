using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>One character an ability can be tried by (the ability screen's Tried by picker): the unit the stage draws and casts with (a workbench character's stand-in unit at the level it shows), its name, where it comes from, its group in the picker, the workbench character it is (null for any other), the mod's character it is (null for the game's) and the saved unit it falls back on once that workbench character is closed.</summary>
	public sealed class TriedByChoice
	{
		/// <summary>The unit the stage draws and casts with.</summary>
		public string Unit;

		/// <summary>Its name, as the game, its mod or the workbench writes it.</summary>
		public string Name;

		/// <summary>Where it comes from, in the unit pickers' words.</summary>
		public string Detail;

		/// <summary>Its group in the picker (TriedBy.ModGroup, HeroGroup or EnemyGroup).</summary>
		public string Group;

		/// <summary>The workbench character it is (its unsaved unit read with the content), or null.</summary>
		public WorkbenchSession Session;

		/// <summary>The mod's character it is, by its id, or null for one of the game's.</summary>
		public string Character;

		/// <summary>The saved unit it stands for (a workbench character's at the level shown, null when it was never saved), remembered for when the workbench character is closed.</summary>
		public string Saved;

		/// <summary>Whether it is the same character as another (the same workbench character, or the same unit).</summary>
		public bool Same(TriedByChoice other)
		{
			return other != null && (Session != null || other.Session != null ? Session == other.Session && Unit == other.Unit : Unit == other.Unit);
		}
	}

	/// <summary>Who tries an ability on the ability screen: the choices its Tried by picker offers (the mod's own characters first, a workbench character through its stand-in unit at the level shown and the one the screen was opened from before all, then the game's heroes, then the game's enemies, each by name) and the one picked for each ability, kept for the user beside the stage setups (StageSetups, never in the mod) and found again when the ability is opened.</summary>
	public static class TriedBy
	{
		/// <summary>The group of the mod's own characters.</summary>
		public const string ModGroup = "mod";

		/// <summary>The group of the game's heroes.</summary>
		public const string HeroGroup = "hero";

		/// <summary>The group of the game's enemies.</summary>
		public const string EnemyGroup = "enemy";

		/// <summary>The game's units no picker offers (the base units every other is built on, the turn marker).</summary>
		private static readonly HashSet<string> NotOffered = new HashSet<string>(StringComparer.Ordinal) { "Base", "Hero", "TURNMARKER" };

		/// <summary>The characters a content's ability of a mod can be tried by, in the picker's order: the mod's own (first the workbench character the screen was opened from, then the others open on the workbench through their stand-in units at the level shown, then its saved ones by their first level, each by name), the game's heroes at their first level, then the game's enemies (those its encounters fight, when known), each group by name, same names told apart.</summary>
		public static List<TriedByChoice> Choices(StudioContent content, string modRoot, WorkbenchSession first = null)
		{
			List<TriedByChoice> made = new List<TriedByChoice>();
			if (content == null)
			{
				return made;
			}
			ContentCatalogue catalogue = content.Catalogue;
			List<WorkbenchSession> open = string.IsNullOrEmpty(modRoot) ? new List<WorkbenchSession>() : WorkbenchSession.OpenIn(modRoot).ToList();
			if (first != null && !open.Contains(first))
			{
				open.Insert(0, first);
			}
			List<TriedByChoice> own = open.Select(s => OfSession(catalogue, s)).ToList();
			HashSet<string> taken = new HashSet<string>(open.Select(s => s.Draft.Id), StringComparer.Ordinal);
			StudioMod mod = string.IsNullOrEmpty(modRoot) ? null : StudioMods.Read(modRoot);
			foreach (string character in mod?.Characters ?? new List<string>())
			{
				if (taken.Contains(character))
				{
					continue;
				}
				string unit = FirstUnitOf(modRoot, character);
				if (unit == null || !content.HasUnit(unit))
				{
					continue;
				}
				CatalogueUnit known = catalogue.Unit(unit);
				own.Add(new TriedByChoice
				{
					Unit = unit,
					Name = (known != null ? catalogue.UnitName(known) : null) ?? character,
					Detail = known != null ? CataloguePicker.UnitDetail(catalogue, known, false) : StudioText.Get("unit_picker.from_mod", ("mod", mod.Name)),
					Group = ModGroup,
					Character = character,
					Saved = unit
				});
			}
			TriedByChoice opener = first != null ? own.FirstOrDefault(c => c.Session == first) : null;
			made.AddRange(own.Where(c => c != opener).OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase));
			if (opener != null)
			{
				made.Insert(0, opener);
			}
			IReadOnlyList<string> enemies = ContentCharacterSource.Game.Enemies;
			HashSet<string> fought = new HashSet<string>(enemies ?? new List<string>(), StringComparer.Ordinal);
			List<TriedByChoice> heroes = new List<TriedByChoice>();
			List<TriedByChoice> others = new List<TriedByChoice>();
			foreach (CatalogueUnit unit in catalogue.Units)
			{
				if (unit.mod != null || string.IsNullOrEmpty(unit.model) || WorkbenchPreview.IsPreview(unit.id) || NotOffered.Contains(unit.id) || !string.IsNullOrEmpty(unit.firstLevel) && unit.firstLevel != unit.id)
				{
					continue;
				}
				bool hero = unit.hero;
				if (!hero && fought.Count > 0 && !fought.Contains(unit.id))
				{
					continue;
				}
				(hero ? heroes : others).Add(new TriedByChoice
				{
					Unit = unit.id,
					Name = catalogue.UnitName(unit) ?? EncounterWords.Readable(unit.id),
					Detail = CataloguePicker.UnitDetail(catalogue, unit, false),
					Group = hero ? HeroGroup : EnemyGroup
				});
			}
			made.AddRange(heroes.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase));
			made.AddRange(others.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase));
			foreach (IGrouping<string, TriedByChoice> same in made.GroupBy(c => c.Name + "\n" + c.Detail).Where(g => g.Count() > 1))
			{
				foreach (TriedByChoice choice in same.Where(c => c.Session == null))
				{
					choice.Detail = StudioText.Get("unit_picker.told_apart", ("detail", choice.Detail), ("words", EncounterWords.Readable(choice.Unit)));
				}
			}
			return made;
		}

		/// <summary>A workbench character as a choice: its stand-in unit at the level it shows, its name on the workbench, its level and that it is tried as it is now.</summary>
		public static TriedByChoice OfSession(ContentCatalogue catalogue, WorkbenchSession session)
		{
			string where = StudioText.Get("ability_screen.tried_by.workbench");
			int levels = session.Draft.Levels.Count;
			return new TriedByChoice
			{
				Unit = session.CastUnit,
				Name = WorkbenchPage.NameOf(session),
				Detail = levels > 1 ? StudioText.Get("unit_picker.level", ("level", Math.Min(session.Level, levels - 1) + 1), ("source", where)) : where,
				Group = ModGroup,
				Session = session,
				Character = session.Draft.Id,
				Saved = session.Draft.Saved ? session.Shown.UnitId : null
			};
		}

		/// <summary>The unit of a mod's character's first level, or null when it can't be read.</summary>
		private static string FirstUnitOf(string modRoot, string character)
		{
			try
			{
				CharacterDraft draft = CharacterFiles.Load(modRoot, character, ContentCharacterSource.Game);
				return draft != null && draft.Levels.Count > 0 ? draft.Levels[0].UnitId : null;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN " + character + " couldn't be read for Tried by: " + exception.Message);
				return null;
			}
		}

		/// <summary>Keeps who tries an ability of a mod folder (by its id): a workbench character by its id with the saved unit it stands for, any other by its unit (and the mod's character it is); false when it couldn't be written.</summary>
		public static bool Remember(string modRoot, string abilityId, TriedByChoice choice)
		{
			if (choice == null)
			{
				return false;
			}
			JSONObject kept = new JSONObject();
			string unit = choice.Session != null ? choice.Saved : choice.Unit;
			if (!string.IsNullOrEmpty(unit))
			{
				kept["unit"] = unit;
			}
			if (!string.IsNullOrEmpty(choice.Character))
			{
				kept["character"] = choice.Character;
			}
			return StageSetups.Keep(SetupOwners.TriedBy, modRoot, abilityId, "caster", kept);
		}

		/// <summary>Who was picked to try an ability of a mod folder (Remember), found again: the mod's character open on the workbench through its stand-in unit (its unsaved unit), else the unit kept; null when none was kept.</summary>
		public static TriedByChoice Remembered(string modRoot, string abilityId)
		{
			JSONNode kept = StageSetups.Kept(SetupOwners.TriedBy, modRoot, abilityId, "caster");
			if (kept == null || !kept.IsObject)
			{
				return null;
			}
			string unit = kept.HasKey("unit") ? kept["unit"].Value : null;
			string character = kept.HasKey("character") ? kept["character"].Value : null;
			WorkbenchSession session = string.IsNullOrEmpty(character) ? null : WorkbenchSession.Opened(modRoot, character);
			if (session != null)
			{
				return new TriedByChoice { Unit = session.CastUnit, Session = session, Character = character, Saved = unit, Group = ModGroup, Name = WorkbenchPage.NameOf(session) };
			}
			return string.IsNullOrEmpty(unit) ? null : new TriedByChoice { Unit = unit, Character = string.IsNullOrEmpty(character) ? null : character, Saved = unit };
		}

		/// <summary>The mod's character that has an ability (its basic attack, a skill or a level pick: in the mod's unit files, or in its slots on the workbench now), as who tries it when no one was picked for it: a hero before an enemy, else in the files' order; a character open on the workbench through its stand-in unit (its unsaved unit), else its saved first level; null when none of the mod's characters has it.</summary>
		public static TriedByChoice Having(string modRoot, string abilityId)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(abilityId))
			{
				return null;
			}
			try
			{
				Func<string, string> characterOf = CharacterOfUnits(modRoot);
				List<string> having = new List<string>();
				foreach (string unit in AbilityDelete.UnitsUsing(modRoot, abilityId))
				{
					string character = characterOf(unit);
					if (character != null && !having.Contains(character))
					{
						having.Add(character);
					}
				}
				foreach (WorkbenchSession open in WorkbenchSession.OpenIn(modRoot).Where(s => Has(s, abilityId) && !having.Contains(s.Draft.Id)))
				{
					having.Add(open.Draft.Id);
				}
				List<(TriedByChoice choice, bool hero)> found = new List<(TriedByChoice, bool)>();
				foreach (string character in having)
				{
					WorkbenchSession session = WorkbenchSession.Opened(modRoot, character);
					if (session != null)
					{
						if (Has(session, abilityId))
						{
							found.Add((new TriedByChoice { Unit = session.CastUnit, Session = session, Character = character, Saved = session.Draft.Saved ? session.Shown.UnitId : null, Group = ModGroup, Name = WorkbenchPage.NameOf(session) }, session.Draft.Kind == CharacterKind.Hero));
						}
						continue;
					}
					CharacterDraft draft = CharacterFiles.Load(modRoot, character, ContentCharacterSource.Game);
					string first = draft != null && draft.Levels.Count > 0 ? draft.Levels[0].UnitId : null;
					if (first != null)
					{
						found.Add((new TriedByChoice { Unit = first, Character = character, Saved = first, Group = ModGroup }, draft.Kind == CharacterKind.Hero));
					}
				}
				return found.OrderBy(f => f.hero ? 0 : 1).Select(f => f.choice).FirstOrDefault();
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN who has " + abilityId + " couldn't be read for Tried by: " + exception.Message);
				return null;
			}
		}

		/// <summary>Whether a character on the workbench has an ability in its slots now (its basic attack, a skill or a level pick).</summary>
		private static bool Has(WorkbenchSession session, string abilityId)
		{
			return session.Draft.BasicAttack == abilityId || session.Draft.Traits.Contains(abilityId) || session.Draft.Picks.Any(p => p.Contains(abilityId));
		}

		/// <summary>Which of a mod's characters a unit of its files is a level of (CharacterOfUnit), the mod's unit files read once; null for a unit that is none of its characters'.</summary>
		public static Func<string, string> CharacterOfUnits(string modRoot)
		{
			IReadOnlyList<string> characters = CharacterFiles.In(modRoot);
			Dictionary<string, CharacterUnit> units = new Dictionary<string, CharacterUnit>(StringComparer.Ordinal);
			foreach (CharacterUnit unit in CharacterUnits.InMod(modRoot).Where(f => f.Root != null).SelectMany(f => f.Units))
			{
				if (!units.ContainsKey(unit.Id))
				{
					units[unit.Id] = unit;
				}
			}
			return unit => string.IsNullOrEmpty(unit) ? null : CharacterOfUnit(unit, units, characters);
		}

		/// <summary>The mod's character a unit of its files is a level of (its "characters" entry, else the first level it inherits from that is a character), or null.</summary>
		private static string CharacterOfUnit(string unitId, IReadOnlyDictionary<string, CharacterUnit> units, IReadOnlyList<string> characters)
		{
			string at = unitId;
			for (int steps = 0; at != null && steps < 16; steps++)
			{
				if (characters.Contains(at))
				{
					return at;
				}
				if (!units.TryGetValue(at, out CharacterUnit unit))
				{
					return null;
				}
				if (!string.IsNullOrEmpty(unit.Character))
				{
					return unit.Character;
				}
				at = unit.Parent;
			}
			return null;
		}

		/// <summary>The picker's heading over a group's first character.</summary>
		public static string Heading(string group)
		{
			switch (group)
			{
				case ModGroup:
					return StudioText.Get("ability_screen.tried_by.mod");
				case HeroGroup:
					return StudioText.Get("ability_screen.tried_by.heroes");
				default:
					return StudioText.Get("ability_screen.tried_by.enemies");
			}
		}
	}
}
