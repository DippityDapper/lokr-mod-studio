using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>What Send to game does in a test fight once the game has read the character again (A5-03: each Send put it in again, in place of whichever hero came first, so the fight had two of it and another hero gone): nothing more when its level shown is in the fight on the player's side, alive (the game refreshed it where it stands); else a swap of that level in place of the character's other level in the fight (Out); else in place of the party's first member (Out null).</summary>
	public sealed class SendSwap
	{
		/// <summary>The character's level shown, already in the fight (nothing to swap), or null.</summary>
		public FightUnit InFight { get; private set; }

		/// <summary>The character's other level in the fight, swapped out for the one shown, or null (the party's first member is).</summary>
		public FightUnit Out { get; private set; }

		/// <summary>The level (from 1) of Out, or 0.</summary>
		public int OutLevel { get; private set; }

		/// <summary>The level (from 1) of the level shown.</summary>
		public int Level { get; private set; }

		/// <summary>The plan for a fight (null: not known, so a swap for the first member as before), the character's level unit ids in order, and the level shown's.</summary>
		public static SendSwap Plan(FightContext fight, IList<string> levels, string shown)
		{
			SendSwap plan = new SendSwap { Level = levels.IndexOf(shown) + 1 };
			if (fight == null || string.IsNullOrEmpty(shown))
			{
				return plan;
			}
			List<FightUnit> ours = fight.Units.Where(u => u.Ally && !u.Dead && !(u.HealthTold && u.Defeated)).ToList();
			plan.InFight = ours.FirstOrDefault(u => u.Def == shown);
			if (plan.InFight == null)
			{
				plan.Out = ours.FirstOrDefault(u => u.Def != null && levels.Contains(u.Def));
				plan.OutLevel = plan.Out == null ? 0 : levels.IndexOf(plan.Out.Def) + 1;
			}
			return plan;
		}

		/// <summary>What the swap did, in words, from the game's answer (its out and was): in place of its other level, or of the hero it took out by name (whose turn ended first when it was theirs: turn, the runtime id whose turn it was when asked).</summary>
		public string Said(JSONNode answer, string name, string turn, StudioContent content)
		{
			if (Out != null)
			{
				return StudioText.Get("workbench.send.swapped_level", ("level", Level), ("was", OutLevel));
			}
			string outDef = answer?["out"].Value;
			if (string.IsNullOrEmpty(outDef))
			{
				return StudioText.Get("workbench.send.swapped_name", ("name", name));
			}
			string outName = LiveNote.NameIn(content, outDef) ?? GameNames.Unit(outDef, null) ?? outDef;
			return GameLink.EndedTurn(answer, turn) ? StudioText.Get("workbench.send.swapped_for_turn", ("name", name), ("out", outName)) : StudioText.Get("workbench.send.swapped_for", ("name", name), ("out", outName));
		}
	}
}
