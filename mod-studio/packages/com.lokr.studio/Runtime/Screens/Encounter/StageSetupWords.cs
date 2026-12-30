namespace Lokr.Studio
{
	/// <summary>The stage setup's words (encounter.* in the language files): refusals, what each edit did and which side a unit is on.</summary>
	public static class StageSetupWords
	{
		/// <summary>Why an edit was refused, in words: the unit refused (null: a rock), whoever stands on the hex it was refused (null: none) and the caster's name.</summary>
		public static string Refusal(string problem, string unit, string standing, string caster)
		{
			string who = unit ?? StudioText.Get("encounter.rock");
			switch (problem)
			{
				case SetupProblems.Taken:
					return StudioText.Get("encounter.refused.taken", ("unit", who), ("other", standing ?? StudioText.Get("encounter.someone")));
				case SetupProblems.Blocked:
					return StudioText.Get("encounter.refused.blocked", ("unit", who));
				case SetupProblems.OffTheBoard:
					return StudioText.Get("encounter.refused.off_the_board");
				case SetupProblems.SideFull:
					return unit == null && standing == null ? StudioText.Get("encounter.refused.side_full", ("count", StageSetup.MostPerSide)) : StudioText.Get("encounter.refused.other_side_full", ("unit", who), ("count", StageSetup.MostPerSide));
				case SetupProblems.Caster:
					return StudioText.Get("encounter.refused.caster", ("unit", caster ?? who));
				case SetupProblems.NoRoom:
					return StudioText.Get("encounter.refused.no_room");
				case SetupProblems.TooManyRocks:
					return StudioText.Get("encounter.refused.too_many_rocks", ("count", StageSetup.MostRocks));
				default:
					return StudioText.Get("encounter.refused.other");
			}
		}

		/// <summary>Which side a unit is on, from the caster's side: the caster itself, on its side, or against it.</summary>
		public static string Side(StageSetup setup, SetupUnit unit, string caster)
		{
			if (setup.IsCaster(unit))
			{
				return StudioText.Get("encounter.side.caster");
			}
			return unit.ally ? StudioText.Get("encounter.side.ally", ("caster", caster)) : StudioText.Get("encounter.side.enemy", ("caster", caster));
		}

		/// <summary>What an edit did, in words (null: nothing to say), the unit edited named (null for a rock).</summary>
		public static string Done(string change, StageSetup setup, SetupUnit unit, string name, string caster)
		{
			switch (change)
			{
				case EncounterChanges.Moved:
					if (unit == null)
					{
						return StudioText.Get("encounter.done.rock_moved");
					}
					if (setup.IsCaster(unit))
					{
						return StudioText.Get("encounter.done.caster_moved", ("unit", name));
					}
					return StudioText.Plural("encounter.done.moved", BoardHex.Distance(unit.hex, setup.Caster.hex), ("unit", name), ("caster", caster));
				case EncounterChanges.Added:
					if (unit == null)
					{
						return StudioText.Get("encounter.done.rock_added");
					}
					return unit.ally ? StudioText.Get("encounter.done.added_ally", ("unit", name), ("caster", caster)) : StudioText.Get("encounter.done.added_enemy", ("unit", name), ("caster", caster));
				case EncounterChanges.Removed:
					return name == null ? StudioText.Get("encounter.done.rock_removed") : StudioText.Get("encounter.done.removed", ("unit", name));
				case EncounterChanges.Side:
					return unit != null && unit.ally ? StudioText.Get("encounter.done.now_ally", ("unit", name), ("caster", caster)) : StudioText.Get("encounter.done.now_enemy", ("unit", name), ("caster", caster));
				case EncounterChanges.Reset:
					return StudioText.Get("encounter.done.reset");
				default:
					return null;
			}
		}
	}
}
