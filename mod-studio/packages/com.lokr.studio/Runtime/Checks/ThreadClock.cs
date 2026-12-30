using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Lokr.Studio.Checks
{
	/// <summary>The processor time the calling thread has used (clock_gettime's thread clock on Linux, GetThreadTimes on Windows), so a slice of work is measured by what it did rather than by the wall clock, which also counts the time the computer gave other programs; null where it can't be read.</summary>
	public static class ThreadClock
	{
		[StructLayout(LayoutKind.Sequential)]
		private struct TimeSpec
		{
			public long seconds;

			public long nanoseconds;
		}

		private const int ThreadCpuTime = 3;

		[DllImport("libc.so.6", EntryPoint = "clock_gettime")]
		private static extern int ClockGetTime(int clock, out TimeSpec time);

		[DllImport("kernel32.dll")]
		private static extern IntPtr GetCurrentThread();

		[DllImport("kernel32.dll")]
		private static extern bool GetThreadTimes(IntPtr thread, out long creation, out long exit, out long kernel, out long user);

		private static bool broken;

		/// <summary>The calling thread's processor time so far, in milliseconds, or null where it can't be read.</summary>
		public static double? Ms()
		{
			if (broken)
			{
				return null;
			}
			try
			{
				switch (Application.platform)
				{
					case RuntimePlatform.LinuxPlayer:
					case RuntimePlatform.LinuxEditor:
						if (ClockGetTime(ThreadCpuTime, out TimeSpec time) == 0)
						{
							return time.seconds * 1000.0 + time.nanoseconds / 1000000.0;
						}
						break;
					case RuntimePlatform.WindowsPlayer:
					case RuntimePlatform.WindowsEditor:
						if (GetThreadTimes(GetCurrentThread(), out long _, out long _, out long kernel, out long user))
						{
							return (kernel + user) / 10000.0;
						}
						break;
				}
			}
			catch (Exception exception) when (exception is DllNotFoundException || exception is EntryPointNotFoundException)
			{
			}
			broken = true;
			return null;
		}
	}
}
