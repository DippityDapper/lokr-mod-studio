using System;
using System.Collections.Generic;
using System.Reflection;
using Ironhide.Legends;
using Ironhide.Legends.Controller.Game.Activities;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;

namespace Lokr.Studio
{
	/// <summary>A fight that lasts across many frames of the program, kept apart from what lives around it (the stage's views) as FightGlobals keeps a cast apart: the fight's own game globals (the events object, the interface data, the combat log, the fight's stage, unit ids and code names, the AI take-over switch, Unity's random numbers seeded from the fight's seed), its content and its metagame are put in place for each step it runs (Enter) and put aside after it, the program's own put back; Dispose resets what the fight left, as the game does after a fight, and puts the program's back for good.</summary>
	public sealed class FightScope : IDisposable
	{
		private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;

		private static readonly FieldInfo EventsField = typeof(Events).GetField("instanceInternal", Hidden);

		private static readonly FieldInfo InterfaceField = typeof(InterfaceDataRepository).GetField("instanceInternal", Hidden);

		private static readonly FieldInfo CombatLogField = typeof(CombatLog).GetField("instanceInternal", Hidden);

		private ContentSet content;

		private readonly Func<IDisposable> useMetagame;

		private readonly Globals fight = new Globals();

		private Entered inside;

		private bool disposed;

		/// <summary>A fight's scope over this content and metagame, its random numbers starting from seed; nothing of the fight is made until it is first entered.</summary>
		public FightScope(ContentSet content, RulesMetagame metagame, int seed) : this(content, (metagame ?? throw new ArgumentNullException(nameof(metagame))).Use, seed)
		{
		}

		/// <summary>A fight's scope over this content, with the metagame (and whatever else the fight's steps need in place) put in place by useMetagame for each step until what it returns is disposed; its random numbers starting from seed.</summary>
		public FightScope(ContentSet content, Func<IDisposable> useMetagame, int seed)
		{
			if (EventsField == null || InterfaceField == null || CombatLogField == null)
			{
				throw new MissingFieldException("the game's Events, InterfaceDataRepository or CombatLog no longer keeps its instance in instanceInternal");
			}
			this.content = content ?? throw new ArgumentNullException(nameof(content));
			this.useMetagame = useMetagame ?? throw new ArgumentNullException(nameof(useMetagame));
			UnityEngine.Random.State outside = UnityEngine.Random.state;
			UnityEngine.Random.InitState(seed);
			fight.random = UnityEngine.Random.state;
			UnityEngine.Random.state = outside;
			fight.nextUnitId = 1;
		}

		/// <summary>The content the fight's steps read; changed (between steps) when a change made in the program is applied to the fight in place (QuickFight.Refresh).</summary>
		public ContentSet Content
		{
			get => content;
			set
			{
				if (inside != null)
				{
					throw new InvalidOperationException("the fight's content can't change in the middle of one of its steps");
				}
				content = value ?? throw new ArgumentNullException(nameof(value));
			}
		}

		/// <summary>Whether a step of the fight is running now (between Enter and its Dispose).</summary>
		public bool Inside => inside != null;

		/// <summary>Whether the fight was put away for good.</summary>
		public bool Disposed => disposed;

		/// <summary>Puts the fight's globals, content and metagame in place until the returned scope is disposed, then the program's back; entering again while inside only nests (the outer scope puts them back).</summary>
		public IDisposable Enter()
		{
			if (disposed)
			{
				throw new ObjectDisposedException(nameof(FightScope));
			}
			if (inside != null)
			{
				return new Nested();
			}
			inside = new Entered(this);
			return inside;
		}

		/// <summary>Resets what the fight left (as the game resets after a fight) inside its scope, then puts the program's globals back for good.</summary>
		public void Dispose()
		{
			if (disposed)
			{
				return;
			}
			using (Enter())
			{
				DuelScenario.ResetGlobalState();
			}
			disposed = true;
		}

		/// <summary>The game's globals a fight uses, as one side (the fight's, or the program's around it) holds them.</summary>
		private sealed class Globals
		{
			public object events;

			public object interfaceData;

			public object combatLog;

			public Stage stage;

			public int nextUnitId;

			public List<string> codeNames;

			public bool takeOverAI;

			public UnityEngine.Random.State random;

			/// <summary>Reads the globals as the game holds them now.</summary>
			public void Read()
			{
				events = EventsField.GetValue(null);
				interfaceData = InterfaceField.GetValue(null);
				combatLog = CombatLogField.GetValue(null);
				stage = Stage.IsInstanceValid ? Stage.instance : null;
				nextUnitId = Unit.nextUnitId;
				codeNames = Unit.codeNames;
				takeOverAI = Stage.TakeOverAICheat;
				random = UnityEngine.Random.state;
			}

			/// <summary>Gives the game these globals (fresh code names when none are held yet and fresh is set).</summary>
			public void Write(bool fresh)
			{
				EventsField.SetValue(null, events);
				InterfaceField.SetValue(null, interfaceData);
				CombatLogField.SetValue(null, combatLog);
				Stage.instance = stage;
				Unit.nextUnitId = nextUnitId;
				if (codeNames == null && fresh)
				{
					Unit.ResetCodeNames();
					codeNames = Unit.codeNames;
				}
				Unit.codeNames = codeNames;
				Stage.TakeOverAICheat = takeOverAI;
				UnityEngine.Random.state = random;
			}
		}

		/// <summary>A scope entered while one is open already: nothing to put back.</summary>
		private sealed class Nested : IDisposable
		{
			public void Dispose()
			{
			}
		}

		/// <summary>One step of the fight: the program's globals kept aside, the fight's in place, its content and metagame in use; disposing keeps the fight's globals as they are now and puts the program's back.</summary>
		private sealed class Entered : IDisposable
		{
			private readonly FightScope scope;

			private readonly Globals program = new Globals();

			private readonly IDisposable usedContent;

			private readonly IDisposable usedMetagame;

			private bool done;

			public Entered(FightScope scope)
			{
				this.scope = scope;
				program.Read();
				usedContent = ContentSet.Use(scope.content);
				usedMetagame = scope.useMetagame();
				scope.fight.Write(true);
			}

			public void Dispose()
			{
				if (done)
				{
					return;
				}
				done = true;
				scope.fight.Read();
				program.Write(false);
				usedMetagame.Dispose();
				usedContent.Dispose();
				scope.inside = null;
			}
		}
	}
}
