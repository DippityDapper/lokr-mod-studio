using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The workbench session's part for the other ways in: a new character started from a game unit, what's different from that unit (each difference undone, or all), the guide's state (on or off, the step it is at) and the story and portraits the guide edits.</summary>
	public sealed partial class WorkbenchSession
	{
		private CharacterDraft start;

		private string startOf;

		/// <summary>A new character in a mod started from a game unit (a hero or an enemy, its first level's unit id: CharacterStart.FromGameUnit), not saved yet, playable at once; null when the game has no such unit.</summary>
		public static WorkbenchSession StartedFrom(string modRoot, string unitId, string englishName, ICharacterSource source)
		{
			CharacterDraft draft = CharacterStart.FromGameUnit(Path.GetFullPath(modRoot), source, unitId, englishName);
			if (draft == null)
			{
				return null;
			}
			WorkbenchSession made = new WorkbenchSession(draft, source);
			Open.Add(made);
			LiveSources.Add(made);
			StudioEvents.Raise("character.created", ("kind", draft.Kind));
			return made;
		}

		/// <summary>Whether "Guide me" walks the workbench's sections one at a time for this character.</summary>
		public bool Guiding { get; set; }

		/// <summary>The step the guide is at.</summary>
		public GuideStep GuideAt { get; set; }

		/// <summary>How many times an ability or the basic attack was tried on the stage.</summary>
		public int Tries => tries;

		/// <summary>The game unit the character was started from as it started (that unit copied under the character's English name, kind and levels as they were), or null when it wasn't started from one; made once and kept.</summary>
		public CharacterDraft Start
		{
			get
			{
				if (GameUnitPatches.ChangesGame(Draft))
				{
					return GameStart;
				}
				if (Draft.StartedFrom == null)
				{
					return null;
				}
				if (start == null || startOf != Draft.StartedFrom)
				{
					start = CharacterStart.FromGameUnit(ModRoot, Source, Draft.StartedFrom, CharacterStart.NameOf(Source, Draft.StartedFrom));
					startOf = Draft.StartedFrom;
				}
				return start;
			}
		}

		/// <summary>The name of the game unit the character was started from (the game's words), or null.</summary>
		public string StartName => GameUnitPatches.ChangesGame(Draft) ? GameName : Draft.StartedFrom == null ? null : CharacterStart.NameOf(Source, Draft.StartedFrom);

		/// <summary>What's different now from the game unit it was started from (none when it wasn't).</summary>
		public List<CharacterDifference> Differences()
		{
			return CharacterDifferences.Of(Draft, Start);
		}

		/// <summary>Puts the game unit's value back for one difference, through the change it is (a kind as SetKind, a game body as UseGameBody, the rest noted as their part's change).</summary>
		public void Undo(CharacterDifference difference)
		{
			CharacterDraft from = Start;
			if (from == null || difference == null || !difference.CanUndo)
			{
				return;
			}
			switch (difference.Field)
			{
				case CharacterDifferenceFields.Kind:
					SetKind(from.Kind);
					if (Draft.Levels.Count != from.Levels.Count && CharacterDifferences.Undo(Draft, from, new CharacterDifference { Field = CharacterDifferenceFields.Levels }))
					{
						Touch(WorkbenchChange.Stats);
					}
					return;
				case CharacterDifferenceFields.Body:
					if (from.Body.Kind == BodyKind.Game)
					{
						UseGameBody(from.Body.Model, from.Body.MetaExo);
						return;
					}
					StopArt();
					CharacterDifferences.Undo(Draft, from, difference);
					Touch(WorkbenchChange.Body);
					return;
			}
			if (!CharacterDifferences.Undo(Draft, from, difference))
			{
				return;
			}
			Touch(ChangeOf(difference.Field));
		}

		/// <summary>Puts every difference back but the name (the character's own), at once.</summary>
		public void UndoAll()
		{
			CharacterDraft from = Start;
			if (from == null)
			{
				return;
			}
			List<CharacterDifference> all = Differences().Where(d => d.CanUndo).ToList();
			if (all.Count == 0)
			{
				return;
			}
			if (all.Any(d => d.Field == CharacterDifferenceFields.Body))
			{
				StopArt();
			}
			foreach (CharacterDifference difference in all.Where(d => d.Field != CharacterDifferenceFields.Stat))
			{
				CharacterDifferences.Undo(Draft, from, difference);
			}
			foreach (CharacterDifference difference in Differences().Where(d => d.Field == CharacterDifferenceFields.Stat))
			{
				CharacterDifferences.Undo(Draft, from, difference);
			}
			Touch(WorkbenchChange.Kind);
		}

		/// <summary>Sets a hero's lore in English (blank takes it away).</summary>
		public void SetLore(string english)
		{
			string text = string.IsNullOrWhiteSpace(english) ? null : english.Trim();
			if ((Draft.Lore.InEnglish ?? "") == (text ?? ""))
			{
				return;
			}
			Draft.Lore[CharacterText.English] = text;
			Touch(WorkbenchChange.Name);
		}

		/// <summary>Puts a hero on the roster or takes it off, with the legends or the companions, locked or not (its unlock achievement kept).</summary>
		public void SetRoster(bool onRoster, bool legend, bool locked)
		{
			if (Draft.Roster.OnRoster == onRoster && Draft.Roster.Legend == legend && Draft.Roster.Locked == locked)
			{
				return;
			}
			Draft.Roster.OnRoster = onRoster;
			Draft.Roster.Legend = legend;
			Draft.Roster.Locked = locked;
			Touch(WorkbenchChange.Name);
		}

		/// <summary>Draws a hero's portraits without pictures from its body's portrait pose, or not.</summary>
		public void SetPortraitsFromPose(bool fromPose)
		{
			if (Draft.PortraitsFromPose == fromPose)
			{
				return;
			}
			Draft.PortraitsFromPose = fromPose;
			Touch(WorkbenchChange.Name);
		}

		/// <summary>Stops watching its own art (its body goes back to a game unit's or a start's).</summary>
		private void StopArt()
		{
			watcher = null;
			ArtReport = null;
			ArtUpdate = null;
		}

		/// <summary>The workbench change a difference's undo is.</summary>
		private static WorkbenchChange ChangeOf(string field)
		{
			switch (field)
			{
				case CharacterDifferenceFields.Stat:
				case CharacterDifferenceFields.Levels:
					return WorkbenchChange.Stats;
				case CharacterDifferenceFields.BasicAttack:
				case CharacterDifferenceFields.TraitAdded:
				case CharacterDifferenceFields.TraitRemoved:
				case CharacterDifferenceFields.PickAdded:
				case CharacterDifferenceFields.PickRemoved:
				case CharacterDifferenceFields.Moves:
					return WorkbenchChange.Abilities;
				default:
					return WorkbenchChange.Name;
			}
		}
	}
}
