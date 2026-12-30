using System;
using System.Collections.Generic;
using System.Diagnostics;
using Ironhide.Legends.Controller.Game;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units;
using UnityEngine;

namespace Lokr.Studio.Checks
{
	/// <summary>The game's duel (DuelScenario.RunHeadless: a hero and an enemy a few hexes apart, one frame to start, then played to its end scripted or under the game's AI, at most DuelScenario.MaxTicks frames) played in slices across the program's frames, each slice a few milliseconds kept apart from the program in a fight scope of its own (FightScope: its content, a metagame, the fight's globals), so the same seed gives the same fight as the game's own run; the errors it logs and a crash are kept.</summary>
	public sealed class SlicedDuel : IDisposable
	{
		private readonly FightScope scope;

		private readonly string heroId;

		private readonly string enemyId;

		private readonly bool useAI;

		private readonly int seed;

		private readonly List<string> errors = new List<string>();

		private Stage stage;

		private CombatSimulation simulation;

		private FightRecording recording;

		private ScriptedCombatDriver driver;

		private AITurnRunner ai;

		private int ticks;

		private bool built;

		/// <summary>A duel over this content between a hero and an enemy (unit ids), scripted or under the AI, its randomness from seed; nothing is made until it first runs.</summary>
		public SlicedDuel(ContentSet content, int seed, string heroId, string enemyId, bool useAI)
		{
			this.seed = seed;
			this.heroId = heroId;
			this.enemyId = enemyId;
			this.useAI = useAI;
			scope = new FightScope(content, new RulesMetagame(seed), seed);
		}

		/// <summary>What happened, filled in once it is over.</summary>
		public DuelScenario.Result Result { get; } = new DuelScenario.Result();

		/// <summary>Whether it is over (ended, out of frames, or crashed).</summary>
		public bool Over { get; private set; }

		/// <summary>The exception it threw, or null.</summary>
		public Exception Crash { get; private set; }

		/// <summary>The errors the game logged while it ran.</summary>
		public IReadOnlyList<string> Errors => errors;

		/// <summary>How many slices it ran in.</summary>
		public int Slices { get; private set; }

		/// <summary>The longest one slice took, in milliseconds.</summary>
		public double LongestSliceMs { get; private set; }

		/// <summary>Plays it on for about this many milliseconds (at least one frame of the fight); returns whether it is over.</summary>
		public bool Run(double budgetMs)
		{
			if (Over)
			{
				return true;
			}
			Stopwatch watch = Stopwatch.StartNew();
			Application.LogCallback collect = (message, stack, type) =>
			{
				if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
				{
					errors.Add(message);
				}
			};
			Application.logMessageReceived += collect;
			try
			{
				using (scope.Enter())
				{
					if (!built)
					{
						Build();
					}
					while (!Over && (watch.Elapsed.TotalMilliseconds < budgetMs || ticks == 0))
					{
						Step();
					}
				}
			}
			catch (Exception exception)
			{
				Crash = exception;
				Over = true;
			}
			finally
			{
				Application.logMessageReceived -= collect;
			}
			if (Over)
			{
				Dispose();
			}
			Slices++;
			LongestSliceMs = Math.Max(LongestSliceMs, watch.Elapsed.TotalMilliseconds);
			return Over;
		}

		/// <summary>Builds the duel as DuelScenario.RunHeadless does: the fight's globals reset, the stage, its recording and simulation, both units, the scripted driver or the AI, one frame for the units to start, then the fight started.</summary>
		private void Build()
		{
			built = true;
			DuelScenario.ResetGlobalState();
			stage = new Stage();
			Stage.instance = stage;
			recording = new FightRecording(Result);
			simulation = new CombatSimulation(stage, seed);
			DuelScenario.Build(stage, simulation.AddUnit, heroId, enemyId, out Unit _, out Unit _, useAI);
			driver = useAI ? null : new ScriptedCombatDriver(stage);
			ai = useAI ? new AITurnRunner(stage) : null;
			stage.TurnDriver = ai;
			simulation.Tick();
			stage.StartFight();
		}

		/// <summary>One turn of RunHeadless's loop: the driver or the AI looks, the fight ends when no one fights, else one frame is played; past DuelScenario.MaxTicks frames it is over unfinished (after one last look, as the loop's last condition).</summary>
		private void Step()
		{
			if (Ended())
			{
				Finish(true);
				return;
			}
			if (ticks >= DuelScenario.MaxTicks)
			{
				Finish(false);
				return;
			}
			simulation.Tick();
			ticks++;
		}

		private bool Ended()
		{
			if (useAI)
			{
				ai.LateUpdate();
			}
			else
			{
				driver.Update();
			}
			return !stage.isFighting;
		}

		private void Finish(bool finished)
		{
			Result.finished = finished;
			recording.Finish(stage, simulation, useAI ? ai.Decisions : driver.Decisions);
			Result.heroSkillUses = driver?.ChosenSkillUses ?? 0;
			Over = true;
		}

		/// <summary>Lets the fight go (its simulation and recording), and leaves nothing of it in the game's globals.</summary>
		public void Dispose()
		{
			if (scope.Disposed)
			{
				return;
			}
			try
			{
				using (scope.Enter())
				{
					simulation?.Dispose();
					recording?.Dispose();
				}
			}
			finally
			{
				simulation = null;
				recording = null;
				scope.Dispose();
			}
		}
	}
}
