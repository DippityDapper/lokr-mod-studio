using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Lokr.Studio.Checks
{
	/// <summary>The game's own checks of one thing open in the program (a character on the workbench, an ability on its screen), kept up to date in the background: told each change (Want, with the thing's revision), it waits for a pause in editing (QuietSeconds), then runs a new GameCheckRun a few milliseconds a frame (BudgetMs, shared by every thing checked), never on a frame with a key or a mouse button pressed or held, so a click is never slowed; a change during a run stops it and waits for the next pause. The findings of the last run that ended stay until the next one ends (Done is raised then).</summary>
	public sealed class GameChecks
	{
		/// <summary>How long editing must pause before a run starts, in seconds.</summary>
		public static double QuietSeconds = 0.8;

		/// <summary>The milliseconds a frame the runs take between them.</summary>
		public static double BudgetMs = 6;

		private static readonly List<GameChecks> Live = new List<GameChecks>();

		private static int turn;

		private readonly Func<GameCheckRun> make;

		private readonly Stopwatch since = new Stopwatch();

		private GameCheckRun run;

		private int wanted = -1;

		private int running = -1;

		/// <summary>Checks made by make (a new run of the thing as it is now, each time).</summary>
		public GameChecks(Func<GameCheckRun> make)
		{
			this.make = make ?? throw new ArgumentNullException(nameof(make));
		}

		/// <summary>The findings of the last run that ended (none before).</summary>
		public List<GameFinding> Findings { get; private set; } = new List<GameFinding>();

		/// <summary>The revision the findings are of (-1 before any run ended).</summary>
		public int Checked { get; private set; } = -1;

		/// <summary>The run ended last, or null.</summary>
		public GameCheckRun Last { get; private set; }

		/// <summary>Whether the findings aren't of the thing as it is now (a run is waiting for a pause, or under way).</summary>
		public bool Checking => wanted != Checked;

		/// <summary>Whether a run is under way.</summary>
		public bool Running => run != null;

		/// <summary>Raised when a run ended, its findings in place.</summary>
		public event Action Done;

		/// <summary>The thing is now at this revision: a run follows the next pause (none when its findings are of it already).</summary>
		public void Want(int revision)
		{
			if (revision == wanted)
			{
				return;
			}
			wanted = revision;
			since.Restart();
			if (!Live.Contains(this))
			{
				Live.Add(this);
			}
			GameChecksPump.Ensure();
		}

		/// <summary>Stops checking it (a run under way let go; the findings of the last one kept, a later Want of another revision starting again).</summary>
		public void Stop()
		{
			run?.Dispose();
			run = null;
			wanted = Checked;
			Live.Remove(this);
		}

		/// <summary>Runs the checks of the revision wanted to their end now, without waiting for a pause (tests; the slices still run one after another).</summary>
		public void RunNow(double sliceMs = 8)
		{
			if (!Checking)
			{
				return;
			}
			run?.Dispose();
			run = make();
			running = wanted;
			run.RunAll(sliceMs);
			End();
		}

		/// <summary>Runs the checks waiting, up to budgetMs this frame between them, each in turn: a run starts once its thing has paused long enough; none on a frame where the player presses or holds a key or a mouse button (in Play).</summary>
		public static void Pump(double budgetMs)
		{
			if (Live.Count == 0 || (Application.isPlaying && Busy()))
			{
				return;
			}
			Stopwatch watch = Stopwatch.StartNew();
			for (int tried = 0; tried < Live.Count && watch.Elapsed.TotalMilliseconds < budgetMs; tried++)
			{
				GameChecks checks = Live[turn++ % Live.Count];
				checks.Work(budgetMs - watch.Elapsed.TotalMilliseconds);
			}
		}

		/// <summary>Whether the player is pressing or holding a key or a mouse button this frame.</summary>
		private static bool Busy()
		{
			return Input.anyKeyDown || Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2);
		}

		private void Work(double budgetMs)
		{
			if (run != null && running != wanted)
			{
				run.Dispose();
				run = null;
			}
			if (run == null)
			{
				if (!Checking || since.Elapsed.TotalSeconds < QuietSeconds)
				{
					return;
				}
				run = make();
				running = wanted;
			}
			if (run.Step(Math.Max(1.0, budgetMs)))
			{
				End();
			}
		}

		private void End()
		{
			Findings = run.Findings;
			Checked = running;
			Last = run;
			run.Dispose();
			run = null;
			Done?.Invoke();
		}
	}

	/// <summary>Runs the game's checks waiting (GameChecks.Pump) on each of the program's frames, made the first time a check is wanted in Play.</summary>
	public sealed class GameChecksPump : MonoBehaviour
	{
		private static GameChecksPump made;

		/// <summary>Makes the pump unless there is one (in Play only: tests run the checks themselves).</summary>
		public static void Ensure()
		{
			if (made != null || !Application.isPlaying)
			{
				return;
			}
			GameObject holder = new GameObject("Game checks");
			DontDestroyOnLoad(holder);
			made = holder.AddComponent<GameChecksPump>();
		}

		private void Update()
		{
			GameChecks.Pump(GameChecks.BudgetMs);
		}
	}
}
