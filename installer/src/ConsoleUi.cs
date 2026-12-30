using System;
using System.Threading;

namespace Lokr.Installer
{
	/// <summary>The installer in a terminal (Linux, or --console and command lines on Windows): lines as it works, a download's progress, and waiting for Steam or the modded game to close (Enter and S skips; unattended runs give up after --steam-wait seconds).</summary>
	internal sealed class ConsoleUi : IUi
	{
		private readonly bool unattended;

		private readonly int waitSeconds;

		private int lastPercent = -1;

		private string lastDownload;

		internal ConsoleUi(bool unattended, int waitSeconds)
		{
			this.unattended = unattended;
			this.waitSeconds = waitSeconds;
		}

		/// <summary>A line.</summary>
		public void Say(string line)
		{
			Console.WriteLine(line);
		}

		/// <summary>The overall progress, as a line.</summary>
		public void Progress(string title, int done, int total)
		{
			Console.WriteLine("[" + (total > 0 ? done * 100 / total : 0) + "%] " + title);
		}

		/// <summary>A download's progress: a line every tenth.</summary>
		public void Download(string what, long done, long total)
		{
			int percent = total > 0 ? (int)(done * 100 / total) : 0;
			if (what != lastDownload)
			{
				lastDownload = what;
				lastPercent = -1;
			}
			if (percent / 10 != lastPercent / 10 || percent == 100 && lastPercent != 100)
			{
				lastPercent = percent;
				Console.WriteLine("  " + what + ": " + Fetcher.Megabytes(done) + " of " + Fetcher.Megabytes(total) + " (" + percent + "%)");
			}
		}

		/// <summary>Asks a yes-or-no question in the terminal (unattended: the default answer, said).</summary>
		public bool Confirm(string question, bool yes)
		{
			if (unattended || Console.IsInputRedirected)
			{
				Say(question + " " + (yes ? "Yes" : "No") + " (unattended).");
				return yes;
			}
			Console.Write(question + (yes ? " [Y/n] " : " [y/N] "));
			string answer = (Console.ReadLine() ?? "").Trim();
			return answer.Length == 0 ? yes : answer.StartsWith("y", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>Asks to close Steam and waits.</summary>
		public bool WaitForSteam(string why)
		{
			return Wait("Steam is running: close it (in Steam: Steam > Exit) " + why + ". The installer goes on once Steam is closed.", SteamGame.Running);
		}

		/// <summary>Asks to close the modded game and Mod Studio and waits.</summary>
		public bool WaitForCopyClosed(Func<bool> stillOpen)
		{
			return Wait("The modded game or LoKR Mod Studio is open: close them so the installer can go on.", stillOpen);
		}

		private bool Wait(string question, Func<bool> running)
		{
			Say(question + (unattended ? "" : " (S and Enter skips this.)"));
			bool skipped = false;
			if (!unattended && !Console.IsInputRedirected)
			{
				new Thread(() =>
				{
					string answer = Console.ReadLine();
					if (answer != null && answer.Trim().ToUpperInvariant() == "S")
					{
						skipped = true;
					}
				}) { IsBackground = true }.Start();
			}
			DateTime until = DateTime.Now.AddSeconds(waitSeconds);
			while (running())
			{
				if (skipped || unattended && DateTime.Now > until)
				{
					return false;
				}
				Thread.Sleep(1000);
			}
			Say("Closed: going on.");
			return true;
		}
	}
}
