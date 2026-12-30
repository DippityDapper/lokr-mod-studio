using System;
using System.IO;
using System.Threading;

namespace Lokr.Installer
{
	/// <summary>File moves and deletes that wait out a short hold on the files (Windows' virus scan reading what was just written, an indexer, a window open on the folder): tried again for a few seconds before the error is said.</summary>
	internal static class Patient
	{
		/// <summary>How many times a refused move or delete is tried in all (about 15 seconds of waiting with the default first wait).</summary>
		internal static int Tries = 12;

		/// <summary>The wait before the first retry in milliseconds, doubling each time to at most two seconds; tests make it short.</summary>
		internal static int FirstWait = 100;

		/// <summary>Moves a folder, trying again while it is held.</summary>
		internal static void MoveFolder(string from, string to)
		{
			Do(() => Directory.Move(from, to));
		}

		/// <summary>Deletes a folder and everything in it when it is there, trying again while it is held.</summary>
		internal static void DeleteFolder(string folder)
		{
			Do(() =>
			{
				if (Directory.Exists(folder))
				{
					Directory.Delete(folder, true);
				}
			});
		}

		/// <summary>Moves a file, trying again while it is held.</summary>
		internal static void MoveFile(string from, string to)
		{
			Do(() => File.Move(from, to));
		}

		/// <summary>Runs a file action, again after a growing wait while it is refused (IOException or UnauthorizedAccessException, not a missing file or folder), the last refusal thrown once the tries are used.</summary>
		internal static void Do(Action action)
		{
			int wait = FirstWait;
			for (int tried = 1; ; tried++)
			{
				try
				{
					action();
					return;
				}
				catch (Exception e) when (Held(e) && tried < Tries)
				{
					Thread.Sleep(wait);
					wait = Math.Min(wait * 2, 2000);
				}
			}
		}

		/// <summary>Whether an error is one a short wait can clear: access refused or the file in use, not a file or folder that isn't there.</summary>
		private static bool Held(Exception e)
		{
			if (e is FileNotFoundException || e is DirectoryNotFoundException)
			{
				return false;
			}
			return e is IOException || e is UnauthorizedAccessException;
		}
	}
}
