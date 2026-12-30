using System;

namespace Lokr.Studio
{
	/// <summary>What an edit of the stage's setup did, as codes (EncounterEditing.Changed).</summary>
	public static class EncounterChanges
	{
		/// <summary>A unit or a rock moved to another hex.</summary>
		public const string Moved = "moved";

		/// <summary>A unit or a rock was added.</summary>
		public const string Added = "added";

		/// <summary>A unit or a rock was taken off.</summary>
		public const string Removed = "removed";

		/// <summary>A unit changed sides.</summary>
		public const string Side = "side";

		/// <summary>The setup was put back to its start (or another setup used).</summary>
		public const string Reset = "reset";

		/// <summary>A unit or a rock was picked up to move.</summary>
		public const string Picked = "picked";

		/// <summary>What was picked was let go.</summary>
		public const string LetGo = "let_go";

		/// <summary>An edit was refused (EncounterEditing.Refusal says why).</summary>
		public const string Refused = "refused";
	}

	/// <summary>How the modder edits a stage setup by pointing, as a tactics game moves its units, kept apart from the stage's pictures so it is tested without them: a click on a unit picks it up (ringed; a click on it again lets go) and hands it to the screen (UnitClicked: the ability screen aims at it); a click on a free hex with a unit picked moves it there and lets go; with nothing picked, a click on a hex is the screen's own (GroundClicked: the workbench moves the enemy, the ability screen aims there); a click off the board, or Escape, lets go; dragging a unit (or a rock) to a hex moves it; units and rocks added, taken off and units changing sides, each answered with a refusal code (SetupProblems) kept with the unit or hex refused, and every change raised (Changed, EncounterChanges).</summary>
	public sealed class EncounterEditing
	{
		/// <summary>Editing a setup.</summary>
		public EncounterEditing(StageSetup setup)
		{
			Setup = setup ?? throw new ArgumentNullException(nameof(setup));
		}

		/// <summary>The setup edited.</summary>
		public StageSetup Setup { get; private set; }

		/// <summary>The unit picked up to move, or null.</summary>
		public SetupUnit Picked { get; private set; }

		/// <summary>The rock picked up to move (its hex), or null.</summary>
		public BoardHex? PickedRock { get; private set; }

		/// <summary>Why the last edit was refused (SetupProblems), or null when it went.</summary>
		public string Refusal { get; private set; }

		/// <summary>The unit the last refusal was about, or null.</summary>
		public SetupUnit Refused { get; private set; }

		/// <summary>The hex the last refusal was about, or null.</summary>
		public BoardHex? RefusedHex { get; private set; }

		/// <summary>The screen's own use of a click on a unit, after it was picked (the ability screen aims at it); whether it used it.</summary>
		public Func<SetupUnit, bool> UnitClicked;

		/// <summary>The screen's own use of a click on a free hex while nothing is picked (the workbench moves the enemy there, the ability screen aims there); whether it used it.</summary>
		public Func<BoardHex, bool> GroundClicked;

		/// <summary>Raised after every change, with what it was (EncounterChanges).</summary>
		public event Action<string> Changed;

		/// <summary>Edits another setup from now on (Reset the stage, another character or ability), whatever was picked let go.</summary>
		public void Use(StageSetup setup)
		{
			Setup = setup ?? throw new ArgumentNullException(nameof(setup));
			Picked = null;
			PickedRock = null;
			Refusal = null;
			Changed?.Invoke(EncounterChanges.Reset);
		}

		/// <summary>A click on the stage: on a unit (the one drawn under the pointer, or standing on the hex), on a rock, on a free hex of the board (hex) or off it (all null).</summary>
		public void Click(SetupUnit unit, BoardHex? hex, BoardHex? rock = null)
		{
			Refusal = null;
			if (unit != null && Setup.Has(unit))
			{
				if (ReferenceEquals(unit, Picked))
				{
					LetGo();
					return;
				}
				Pick(unit);
				UnitClicked?.Invoke(unit);
				return;
			}
			if (rock.HasValue && Setup.HasRock(rock.Value))
			{
				if (Picked != null)
				{
					Refuse(SetupProblems.Blocked, Picked, rock.Value);
					return;
				}
				if (PickedRock == rock)
				{
					LetGo();
					return;
				}
				PickRock(rock.Value);
				return;
			}
			if (!hex.HasValue || !RulesBoard.Contains(hex.Value))
			{
				LetGo();
				return;
			}
			if (Picked != null)
			{
				Drop(Picked, hex.Value);
				return;
			}
			if (PickedRock.HasValue)
			{
				DropRock(PickedRock.Value, hex.Value);
				return;
			}
			GroundClicked?.Invoke(hex.Value);
		}

		/// <summary>Picks a unit up to move (null: lets go).</summary>
		public void Pick(SetupUnit unit)
		{
			if (unit == null || !Setup.Has(unit))
			{
				LetGo();
				return;
			}
			Picked = unit;
			PickedRock = null;
			Changed?.Invoke(EncounterChanges.Picked);
		}

		/// <summary>Picks a rock up to move.</summary>
		public void PickRock(BoardHex hex)
		{
			if (!Setup.HasRock(hex))
			{
				LetGo();
				return;
			}
			Picked = null;
			PickedRock = hex;
			Changed?.Invoke(EncounterChanges.Picked);
		}

		/// <summary>Lets go of what was picked (nothing raised when nothing was).</summary>
		public void LetGo()
		{
			if (Picked == null && !PickedRock.HasValue)
			{
				return;
			}
			Picked = null;
			PickedRock = null;
			Changed?.Invoke(EncounterChanges.LetGo);
		}

		/// <summary>Moves a unit to a hex (a drop after a drag, or a click with it picked), letting go of it when it moved; why not (SetupProblems, kept as the refusal; it stays picked), or null.</summary>
		public string Drop(SetupUnit unit, BoardHex hex)
		{
			Refusal = null;
			string problem = Setup.Move(unit, hex);
			if (problem != null)
			{
				return Refuse(problem, unit, hex);
			}
			Picked = null;
			PickedRock = null;
			Changed?.Invoke(EncounterChanges.Moved);
			return null;
		}

		/// <summary>Moves a rock to a hex, letting go of it when it moved; why not (SetupProblems), or null.</summary>
		public string DropRock(BoardHex rock, BoardHex hex)
		{
			Refusal = null;
			string problem = Setup.MoveRock(rock, hex);
			if (problem != null)
			{
				return Refuse(problem, null, hex);
			}
			Picked = null;
			PickedRock = null;
			Changed?.Invoke(EncounterChanges.Moved);
			return null;
		}

		/// <summary>Adds a unit on a side (on its side's first free place); why not (SetupProblems), or null.</summary>
		public string Add(string unitId, bool ally)
		{
			Refusal = null;
			Setup.Add(unitId, ally, out string problem);
			if (problem != null)
			{
				return Refuse(problem, null, null);
			}
			Picked = null;
			PickedRock = null;
			Changed?.Invoke(EncounterChanges.Added);
			return null;
		}

		/// <summary>Adds a rock (on the first free hex near the caster); why not (SetupProblems), or null.</summary>
		public string AddRock()
		{
			Refusal = null;
			Setup.AddRock(out string problem);
			if (problem != null)
			{
				return Refuse(problem, null, null);
			}
			Changed?.Invoke(EncounterChanges.Added);
			return null;
		}

		/// <summary>Takes off the unit or rock picked (the caster stays); why not (SetupProblems), or null.</summary>
		public string TakeOffPicked()
		{
			if (PickedRock.HasValue)
			{
				Setup.RemoveRock(PickedRock.Value);
				PickedRock = null;
				Changed?.Invoke(EncounterChanges.Removed);
				return null;
			}
			return TakeOff(Picked);
		}

		/// <summary>Takes a unit off (the caster stays); why not (SetupProblems), or null.</summary>
		public string TakeOff(SetupUnit unit)
		{
			Refusal = null;
			string problem = Setup.Remove(unit);
			if (problem != null)
			{
				return Refuse(problem, unit, null);
			}
			if (ReferenceEquals(unit, Picked))
			{
				Picked = null;
			}
			Changed?.Invoke(EncounterChanges.Removed);
			return null;
		}

		/// <summary>Puts a unit on the other side (the caster stays on its own, a full side takes no more); why not (SetupProblems), or null.</summary>
		public string ChangeSide(SetupUnit unit)
		{
			Refusal = null;
			string problem = Setup.ChangeSide(unit);
			if (problem != null)
			{
				return Refuse(problem, unit, null);
			}
			Changed?.Invoke(EncounterChanges.Side);
			return null;
		}

		/// <summary>The mark a hex gets under the pointer while something is picked or dragged (StageTints.MoveTo where it can go, NoMove where it can't), or null when nothing is picked, it is off the board or it is where the picked thing stands.</summary>
		public string MarkFor(BoardHex? hex, SetupUnit dragged = null, BoardHex? draggedRock = null)
		{
			SetupUnit unit = dragged ?? Picked;
			BoardHex? rock = draggedRock ?? (unit == null ? PickedRock : null);
			if (!hex.HasValue || !RulesBoard.Contains(hex.Value) || unit == null && !rock.HasValue)
			{
				return null;
			}
			if (unit != null)
			{
				return unit.hex == hex.Value ? null : Setup.WhyNotStand(unit, hex.Value) == null ? StageTints.MoveTo : StageTints.NoMove;
			}
			return rock.Value == hex.Value ? null : Setup.WhyNotStand(null, hex.Value) == null ? StageTints.MoveTo : StageTints.NoMove;
		}

		private string Refuse(string problem, SetupUnit unit, BoardHex? hex)
		{
			Refusal = problem;
			Refused = unit;
			RefusedHex = hex;
			Changed?.Invoke(EncounterChanges.Refused);
			return problem;
		}
	}
}
