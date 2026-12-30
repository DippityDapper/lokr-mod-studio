using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A stage setup drawn on a stage: each of its units an actor on its hex, turned the way it faces in a fight (StageSetup.FacesLeft), made when it comes, taken off when it goes, made again when its unit changes or the content was read again, and its rocks; which unit an actor is.</summary>
	public sealed class SetupActors
	{
		private readonly Dictionary<SetupUnit, StageActor> drawn = new Dictionary<SetupUnit, StageActor>();

		private readonly Dictionary<SetupUnit, string> problems = new Dictionary<SetupUnit, string>();

		private readonly Dictionary<SetupUnit, StageActor> adopted = new Dictionary<SetupUnit, StageActor>();

		/// <summary>The units drawn (null: all of them).</summary>
		public System.Func<SetupUnit, bool> Only;

		/// <summary>The setup's units drawn on a stage.</summary>
		public SetupActors(StudioStage stage, StageSetup setup)
		{
			Stage = stage;
			Setup = setup;
		}

		/// <summary>The stage they are drawn on.</summary>
		public StudioStage Stage { get; }

		/// <summary>The setup drawn (another one given takes the place of the last at the next Sync).</summary>
		public StageSetup Setup { get; set; }

		/// <summary>The actors drawn, by unit.</summary>
		public IReadOnlyDictionary<SetupUnit, StageActor> Drawn => drawn;

		/// <summary>Why units couldn't be drawn (StageProblems), by unit.</summary>
		public IReadOnlyDictionary<SetupUnit, string> Problems => problems;

		/// <summary>Takes an actor the screen made and keeps for a unit (the workbench's character, made again when its art changes): moved and turned with the others, never made or taken off here.</summary>
		public void Adopt(SetupUnit unit, StageActor actor)
		{
			if (unit == null)
			{
				return;
			}
			if (actor == null)
			{
				adopted.Remove(unit);
				drawn.Remove(unit);
				return;
			}
			adopted[unit] = actor;
			drawn[unit] = actor;
			problems.Remove(unit);
		}

		/// <summary>The actor of a unit, or null.</summary>
		public StageActor Of(SetupUnit unit)
		{
			return unit != null && drawn.TryGetValue(unit, out StageActor actor) && actor != null ? actor : null;
		}

		/// <summary>The unit an actor is, or null (another actor of the stage: a size guide, a helper).</summary>
		public SetupUnit UnitOf(StageActor actor)
		{
			return actor == null ? null : drawn.FirstOrDefault(d => d.Value == actor).Key;
		}

		/// <summary>Draws the setup as it is now: actors of units no longer on it taken off, those whose unit changed or that were made from an older read of the content made again, those missing made, each moved to its hex and turned as it faces in a fight; the rocks put where they are; the stage's other actors on a hex a unit wants are left to the screen. The caster's actor first.</summary>
		public void Sync()
		{
			if (Stage == null || Setup == null)
			{
				return;
			}
			foreach (KeyValuePair<SetupUnit, StageActor> gone in adopted.Where(a => !Setup.Has(a.Key) || a.Value == null).ToList())
			{
				adopted.Remove(gone.Key);
				drawn.Remove(gone.Key);
			}
			foreach (KeyValuePair<SetupUnit, StageActor> gone in drawn.Where(d => !adopted.ContainsKey(d.Key) && (!Setup.Has(d.Key) || Only != null && !Only(d.Key) || d.Value == null || d.Value.Unit != d.Key.unit || d.Value.ContentVersion != Stage.Content.Version)).ToList())
			{
				if (gone.Value != null)
				{
					Stage.Remove(gone.Value);
				}
				drawn.Remove(gone.Key);
			}
			foreach (SetupUnit gone in problems.Keys.Where(u => !Setup.Has(u)).ToList())
			{
				problems.Remove(gone);
			}
			Stage.ShowRocks(Setup.Rocks);
			foreach (SetupUnit unit in Setup.Units)
			{
				if (Only != null && !Only(unit) && !adopted.ContainsKey(unit))
				{
					continue;
				}
				if (drawn.TryGetValue(unit, out StageActor actor))
				{
					if (actor.Hex != unit.hex || Vector2.Distance(actor.transform.position, Stage.Center(unit.hex)) > 0.01f)
					{
						actor.MoveTo(unit.hex, Stage.Center(unit.hex));
					}
					continue;
				}
				if (adopted.ContainsKey(unit))
				{
					continue;
				}
				if (Stage.ActorAt(unit.hex) != null && UnitOf(Stage.ActorAt(unit.hex)) != null)
				{
					StageActor other = Stage.ActorAt(unit.hex);
					other.MoveTo(UnitOf(other).hex, Stage.Center(UnitOf(other).hex));
				}
				if (Stage.ActorAt(unit.hex) != null)
				{
					problems[unit] = StageProblems.Taken;
					continue;
				}
				if (Stage.TryAdd(unit.unit, unit.hex, Setup.FacesLeft(unit), out StageActor made, out string problem))
				{
					drawn[unit] = made;
					problems.Remove(unit);
				}
				else
				{
					problems[unit] = problem;
				}
			}
			Face();
		}

		/// <summary>Turns every actor the way its unit faces in a fight.</summary>
		public void Face()
		{
			foreach (KeyValuePair<SetupUnit, StageActor> unit in drawn)
			{
				if (unit.Value != null)
				{
					unit.Value.Face(Setup.FacesLeft(unit.Key));
				}
			}
		}

		/// <summary>Takes every actor of the setup off the stage.</summary>
		public void Clear()
		{
			foreach (KeyValuePair<SetupUnit, StageActor> actor in drawn)
			{
				if (actor.Value != null && Stage != null && !adopted.ContainsKey(actor.Key))
				{
					Stage.Remove(actor.Value);
				}
			}
			drawn.Clear();
			adopted.Clear();
			problems.Clear();
			Stage?.ShowRocks(null);
		}
	}
}
