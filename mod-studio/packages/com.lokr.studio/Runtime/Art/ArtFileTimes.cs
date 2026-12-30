using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Lokr.Studio.Art
{
	/// <summary>A file's size and last write time to the nanosecond the file system keeps: Unity's Mono on Linux gives file times in whole seconds (two saves within a second of the same size would look like one, and a save's time is up to a second early), so on 64-bit Linux it asks the C library's stat itself, elsewhere (Windows keeps the precision) .NET's own.</summary>
	public static class ArtFileTimes
	{
		/// <summary>Where struct stat keeps st_size on 64-bit Linux (x86-64 and ARM64 alike).</summary>
		const int SizeOffset = 48;
		/// <summary>Where struct stat keeps st_mtim (seconds, then nanoseconds) on 64-bit Linux.</summary>
		const int MtimeOffset = 88;
		/// <summary>Bigger than struct stat on 64-bit Linux (144 bytes on x86-64, 128 on ARM64).</summary>
		const int StatSize = 256;
		/// <summary>The Unix epoch in ticks.</summary>
		static readonly long EpochTicks = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;
		/// <summary>Whether the C library's stat is used: unknown until first asked, then yes, or no after it failed once.</summary>
		static int precise = Environment.OSVersion.Platform == PlatformID.Unix && IntPtr.Size == 8 && !Directory.Exists("/System/Library") ? 0 : -1;

		[DllImport("libc.so.6", EntryPoint = "stat", SetLastError = true)]
		static extern int Stat(string path, byte[] buffer);

		[DllImport("libc.so.6", EntryPoint = "__xstat", SetLastError = true)]
		static extern int XStat(int version, string path, byte[] buffer);

		/// <summary>Whether times come to the nanosecond (64-bit Linux's stat, or a system whose .NET keeps them) rather than in whole seconds.</summary>
		public static bool Precise
		{
			get
			{
				long size, ticks;
				string probe = typeof(ArtFileTimes).Assembly.Location;
				if (precise == 0 && !string.IsNullOrEmpty(probe))
					TryStat(probe, out size, out ticks);
				return precise >= 0;
			}
		}

		/// <summary>A file's size and last write time (UTC ticks); false when it isn't there or can't be looked at.</summary>
		public static bool Get(string path, out long size, out long writeTicks)
		{
			if (precise >= 0 && TryStat(path, out size, out writeTicks))
				return true;
			try
			{
				FileInfo fi = new FileInfo(path);
				if (fi.Exists)
				{
					size = fi.Length;
					writeTicks = fi.LastWriteTimeUtc.Ticks;
					return true;
				}
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
			size = 0;
			writeTicks = 0;
			return false;
		}

		/// <summary>A file's last write time (UTC), or MinValue when it isn't there.</summary>
		public static DateTime LastWriteUtc(string path)
		{
			long size, ticks;
			return Get(path, out size, out ticks) ? new DateTime(ticks, DateTimeKind.Utc) : DateTime.MinValue;
		}

		/// <summary>Asks the C library's stat (glibc 2.33 and later; __xstat before); false when the file isn't there (then .NET is asked); on a missing library or entry point stops asking for good.</summary>
		static bool TryStat(string path, out long size, out long writeTicks)
		{
			size = 0;
			writeTicks = 0;
			byte[] buffer = new byte[StatSize];
			int result;
			try
			{
				try
				{
					result = Stat(path, buffer);
				}
				catch (EntryPointNotFoundException)
				{
					result = XStat(1, path, buffer);
				}
			}
			catch (Exception e)
			{
				if (!(e is DllNotFoundException || e is EntryPointNotFoundException || e is MarshalDirectiveException || e is BadImageFormatException))
					throw;
				precise = -1;
				return false;
			}
			precise = 1;
			if (result != 0)
				return false;
			size = BitConverter.ToInt64(buffer, SizeOffset);
			long seconds = BitConverter.ToInt64(buffer, MtimeOffset);
			long nanoseconds = BitConverter.ToInt64(buffer, MtimeOffset + 8);
			writeTicks = EpochTicks + seconds * TimeSpan.TicksPerSecond + nanoseconds / 100;
			return true;
		}
	}
}
