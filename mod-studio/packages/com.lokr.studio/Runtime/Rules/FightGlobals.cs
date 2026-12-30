using System;
using System.Reflection;
using Ironhide.Legends;
using Ironhide.Legends.Controller.Game.Activities;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;

namespace Lokr.Studio
{
	/// <summary>The game's globals a fight uses, put aside while a cast runs and put back after it, so casts and the stage's live unit views never meet: the game's events object (the views subscribe to it as they are enabled, and a fight's reset throws it away; a cast's damage events would reach the views, and UnitViewHitFx's handler fails on a unit with no view), the interface data (hex tiles' SetState reads it), the fight's stage, combat log, unit ids and code names, the AI take-over switch, and Unity's own random numbers (the views draw from them for animation starts, and a few of the game's rules do too), seeded from the cast's seed so a cast's outcome never depends on what the stage drew.</summary>
	public sealed class FightGlobals : IDisposable
	{
		private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;

		private static readonly FieldInfo EventsField = typeof(Events).GetField("instanceInternal", Hidden);

		private static readonly FieldInfo InterfaceField = typeof(InterfaceDataRepository).GetField("instanceInternal", Hidden);

		private static readonly FieldInfo CombatLogField = typeof(CombatLog).GetField("instanceInternal", Hidden);

		private readonly object events;

		private readonly object interfaceData;

		private readonly object combatLog;

		private readonly Stage stage;

		private readonly int nextUnitId;

		private readonly System.Collections.Generic.List<string> codeNames;

		private readonly bool takeOverAI;

		private readonly UnityEngine.Random.State random;

		private bool done;

		private FightGlobals(int seed)
		{
			if (EventsField == null || InterfaceField == null || CombatLogField == null)
			{
				throw new MissingFieldException("the game's Events, InterfaceDataRepository or CombatLog no longer keeps its instance in instanceInternal");
			}
			events = EventsField.GetValue(null);
			interfaceData = InterfaceField.GetValue(null);
			combatLog = CombatLogField.GetValue(null);
			stage = Stage.IsInstanceValid ? Stage.instance : null;
			nextUnitId = Unit.nextUnitId;
			codeNames = Unit.codeNames;
			takeOverAI = Stage.TakeOverAICheat;
			random = UnityEngine.Random.state;
			EventsField.SetValue(null, null);
			InterfaceField.SetValue(null, null);
			CombatLogField.SetValue(null, null);
			Stage.instance = null;
			Unit.nextUnitId = 1;
			Unit.ResetCodeNames();
			Stage.TakeOverAICheat = false;
			UnityEngine.Random.InitState(seed);
		}

		/// <summary>Puts the game's fight globals aside for fresh ones (Unity's random numbers seeded from seed) until disposed.</summary>
		public static FightGlobals Isolate(int seed)
		{
			return new FightGlobals(seed);
		}

		/// <summary>The game's events object as it is now, or null when none was made yet (Events.instance makes one).</summary>
		public static object CurrentEvents => EventsField?.GetValue(null);

		/// <summary>Resets what the cast left (as the game resets after a fight) and puts the globals put aside back.</summary>
		public void Dispose()
		{
			if (done)
			{
				return;
			}
			done = true;
			DuelScenario.ResetGlobalState();
			EventsField.SetValue(null, events);
			InterfaceField.SetValue(null, interfaceData);
			CombatLogField.SetValue(null, combatLog);
			Stage.instance = stage;
			Unit.nextUnitId = nextUnitId;
			Unit.codeNames = codeNames;
			Stage.TakeOverAICheat = takeOverAI;
			UnityEngine.Random.state = random;
		}
	}
}
