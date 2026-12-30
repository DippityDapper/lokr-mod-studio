using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Lokr.Studio
{
	/// <summary>Doing something once the game is ready for it: a condition on what the link knows (its context, state) checked each Pump until it holds or a time runs out, then the action done once (told whether it held).</summary>
	public sealed partial class GameLink
	{
		private static readonly Stopwatch Clock = Stopwatch.StartNew();

		private readonly List<Wait> waits = new List<Wait>();

		/// <summary>How many waits are pending.</summary>
		public int Waiting => waits.Count;

		/// <summary>Does then once until holds (checked at once, then each Pump) or seconds have gone by, whichever is first; then is told whether until held. Call on the main thread.</summary>
		public void When(Func<bool> until, float seconds, Action<bool> then)
		{
			if (Holds(until))
			{
				then?.Invoke(true);
				return;
			}
			waits.Add(new Wait { until = until, by = Clock.Elapsed.TotalSeconds + Math.Max(0f, seconds), then = then });
		}

		/// <summary>The waits whose condition now holds or whose time ran out, done and let go.</summary>
		private void CheckWaits()
		{
			if (waits.Count == 0)
			{
				return;
			}
			double now = Clock.Elapsed.TotalSeconds;
			foreach (Wait wait in waits.ToArray())
			{
				bool held = Holds(wait.until);
				if (!held && now < wait.by)
				{
					continue;
				}
				waits.Remove(wait);
				try
				{
					wait.then?.Invoke(held);
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogException(exception);
				}
			}
		}

		/// <summary>Whether a condition holds, false when it threw (logged).</summary>
		private static bool Holds(Func<bool> until)
		{
			try
			{
				return until == null || until();
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogException(exception);
				return false;
			}
		}

		/// <summary>A condition waited for, the time it may take, and what is done after.</summary>
		private sealed class Wait
		{
			public Func<bool> until;

			public double by;

			public Action<bool> then;
		}
	}
}
