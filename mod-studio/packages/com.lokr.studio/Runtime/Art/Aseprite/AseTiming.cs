using System;
using System.Collections.Generic;

namespace Lokr.Studio.Art.Aseprite
{
	/// <summary>Turns Aseprite's per-frame durations into the game's one frame rate per animation: the lowest whole frame rate up to MostFps at which every frame lasts a whole number of game frames (exact); when there is none, the rate needing the fewest game frames with every frame within Tolerance of its duration (then the closest); each frame is repeated as many game frames as it lasts.</summary>
	public static class AseTiming
	{
		/// <summary>The highest frame rate chosen.</summary>
		public const int MostFps = 60;
		/// <summary>How far, as a fraction of its duration, a frame may be off when no rate is exact.</summary>
		public const double Tolerance = 0.05;

		/// <summary>The frame rate for frames of these durations (milliseconds), how many game frames each lasts, and the most milliseconds any frame is off (0 when exact).</summary>
		public static int Fps(IList<int> durations, out int[] counts, out double mostOffMs)
		{
			counts = new int[durations.Count];
			mostOffMs = 0;
			if (durations.Count == 0)
				return FlipbookWriter.DefaultFps;
			int g = 0;
			foreach (int d in durations)
				g = Gcd(g, Math.Max(1, d));
			int exact = 1000 / Gcd(1000, g);
			if (exact <= MostFps)
			{
				for (int i = 0; i < durations.Count; i++)
					counts[i] = Math.Max(1, durations[i]) * exact / 1000;
				return exact;
			}
			int best = 0;
			bool bestOk = false;
			long bestTotal = 0;
			double bestErr = 0;
			for (int f = 1; f <= MostFps; f++)
			{
				long total = 0;
				double err = 0;
				foreach (int d0 in durations)
				{
					int d = Math.Max(1, d0);
					int n = Count(d, f);
					total += n;
					err = Math.Max(err, Math.Abs(n * 1000.0 / f - d) / d);
				}
				bool ok = err <= Tolerance + 1e-9;
				bool better;
				if (best == 0)
					better = true;
				else if (ok != bestOk)
					better = ok;
				else if (ok)
					better = total < bestTotal || (total == bestTotal && err < bestErr - 1e-12);
				else
					better = err < bestErr - 1e-12 || (Math.Abs(err - bestErr) <= 1e-12 && total < bestTotal);
				if (better)
				{
					best = f;
					bestOk = ok;
					bestTotal = total;
					bestErr = err;
				}
			}
			for (int i = 0; i < durations.Count; i++)
			{
				int d = Math.Max(1, durations[i]);
				counts[i] = Count(d, best);
				mostOffMs = Math.Max(mostOffMs, Math.Abs(counts[i] * 1000.0 / best - d));
			}
			return best;
		}

		/// <summary>How many game frames at a rate a frame of a duration lasts, rounded half up, at least one.</summary>
		static int Count(int durationMs, int fps)
		{
			return Math.Max(1, (int)Math.Floor(durationMs * fps / 1000.0 + 0.5));
		}

		/// <summary>The greatest common divisor (of 0 and n: n).</summary>
		static int Gcd(int a, int b)
		{
			while (b != 0)
			{
				int t = a % b;
				a = b;
				b = t;
			}
			return a;
		}
	}
}
