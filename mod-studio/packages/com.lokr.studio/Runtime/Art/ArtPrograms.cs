using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio.Art
{
	/// <summary>Opening a character's art file in its art program and showing the folder it is in, with the computer's own choice (xdg-open on Linux, the shell on Windows, open on macOS), or the program the settings name for its kind of file (studio-settings.json "artPrograms": {"kra": "/path/to/krita"}); on Linux a program that isn't there is found out first (MissingProgram: not installed where programs go, and the computer's own choice for the file a web browser or none), and the program started is watched while it opens (ArtProgramStart).</summary>
	public static class ArtPrograms
	{
		/// <summary>Words in the desktop file of a web browser, which the computer's own choice for an unknown file can be (Firefox offering to download an .aseprite file).</summary>
		public static readonly string[] Browsers = { "firefox", "chrom", "brave", "opera", "vivaldi", "epiphany", "falkon", "librewolf", "waterfox", "midori", "browser", "web" };

		/// <summary>The program started last to open an art file and still watched while it opens, or null.</summary>
		public static ArtProgramStart Starting { get; private set; }

		/// <summary>The settings key naming a program per kind of file (its extension without the dot).</summary>
		public const string SettingsKey = "artPrograms";

		/// <summary>The program a kind of art file is made in, as a button names it (Krita, Aseprite, Photoshop), or null for another kind.</summary>
		public static string NameOf(string path)
		{
			switch (Path.GetExtension(path ?? "").ToLowerInvariant())
			{
				case ".kra":
					return "Krita";
				case ".aseprite":
				case ".ase":
					return "Aseprite";
				case ".psd":
					return "Photoshop";
				default:
					return null;
			}
		}

		/// <summary>The program the settings name for a file's kind, or null.</summary>
		public static string Chosen(string path)
		{
			string kind = Path.GetExtension(path ?? "").TrimStart('.').ToLowerInvariant();
			string program = kind.Length == 0 ? null : StudioSettings.Get(SettingsKey)?[kind]?.Value;
			return string.IsNullOrWhiteSpace(program) ? null : program;
		}

		/// <summary>The command a kind of art file's program is run by on Linux (krita, aseprite), or null.</summary>
		public static string CommandOf(string path)
		{
			switch (NameOf(path))
			{
				case "Krita":
					return "krita";
				case "Aseprite":
					return "aseprite";
				default:
					return null;
			}
		}

		/// <summary>A program's full path when it is in a folder of PATH, or null.</summary>
		public static string OnPath(string command, string path)
		{
			if (string.IsNullOrEmpty(command))
			{
				return null;
			}
			foreach (string folder in (path ?? "").Split(Path.PathSeparator))
			{
				if (folder.Length > 0 && File.Exists(Path.Combine(folder, command)))
				{
					return Path.Combine(folder, command);
				}
			}
			return null;
		}

		/// <summary>Where a program is installed on Linux when not on PATH: Flatpak's and Snap's exported commands and Steam's games folder, under a home folder.</summary>
		public static IEnumerable<string> Places(string command, string home)
		{
			if (string.IsNullOrEmpty(command))
			{
				yield break;
			}
			string flatpak = command == "krita" ? "org.kde.krita" : command == "aseprite" ? "com.aseprite.Aseprite" : null;
			if (flatpak != null)
			{
				yield return Path.Combine("/var/lib/flatpak/exports/bin", flatpak);
				if (!string.IsNullOrEmpty(home))
				{
					yield return Path.Combine(home, ".local/share/flatpak/exports/bin", flatpak);
				}
			}
			yield return Path.Combine("/snap/bin", command);
			if (!string.IsNullOrEmpty(home) && command == "aseprite")
			{
				yield return Path.Combine(home, ".local/share/Steam/steamapps/common/Aseprite/aseprite");
				yield return Path.Combine(home, ".steam/steam/steamapps/common/Aseprite/aseprite");
			}
		}

		/// <summary>A program's full path on Linux: on PATH, else in one of its other Places; null when it is in none.</summary>
		public static string Installed(string command, string path, string home)
		{
			return OnPath(command, path) ?? Places(command, home).FirstOrDefault(File.Exists);
		}

		/// <summary>Whether a desktop file's name (firefox.desktop) is a web browser's.</summary>
		public static bool IsBrowser(string desktop)
		{
			string name = (desktop ?? "").ToLowerInvariant();
			return Browsers.Any(name.Contains);
		}

		/// <summary>The art program a file needs that this computer hasn't (Krita, Aseprite, Photoshop as NameOf words it), or null when it can be opened: a program chosen in the settings, a folder, another kind of file, Windows and macOS (the system answers), the program installed (Installed), or the computer's own choice for the file's type (desktopDefault: its desktop file, null or empty for none) not a web browser.</summary>
		public static string MissingProgram(string path, RuntimePlatform platform, string pathVariable, string home, Func<string, string> desktopDefault)
		{
			string program = NameOf(path);
			if (program == null || Chosen(path) != null || Directory.Exists(path ?? "") || platform != RuntimePlatform.LinuxPlayer && platform != RuntimePlatform.LinuxEditor)
			{
				return null;
			}
			if (Installed(CommandOf(path), pathVariable, home) != null)
			{
				return null;
			}
			string desktop = desktopDefault?.Invoke(path);
			return string.IsNullOrWhiteSpace(desktop) || IsBrowser(desktop) ? program : null;
		}

		/// <summary>The computer's own choice for a file on Linux (xdg-mime: its type, then the desktop file opening that type), or null when xdg-mime can't say.</summary>
		public static string DesktopDefault(string path)
		{
			string type = Ask("xdg-mime", "query filetype " + Quote(path));
			return string.IsNullOrWhiteSpace(type) ? null : Ask("xdg-mime", "query default " + type.Trim());
		}

		/// <summary>A command's first line of output (two seconds at most), or null when it couldn't run.</summary>
		private static string Ask(string command, string arguments)
		{
			try
			{
				using (Process asked = Process.Start(new ProcessStartInfo(command, arguments) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true }))
				{
					if (asked == null)
					{
						return null;
					}
					string line = asked.StandardOutput.ReadLine();
					asked.WaitForExit(2000);
					return line;
				}
			}
			catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException || exception is IOException)
			{
				UnityEngine.Debug.LogWarning("STUDIO_ART couldn't ask " + command + " " + arguments + ": " + exception.Message);
				return null;
			}
		}

		/// <summary>What opens a file: the program chosen for its kind; on Linux the program the button names when it is installed (krita, aseprite: the system's choice for a .kra can be an archive tool); else the computer's own choice.</summary>
		public static ProcessStartInfo OpenCommand(string path, RuntimePlatform platform)
		{
			string chosen = Chosen(path);
			if (chosen != null)
			{
				return new ProcessStartInfo(chosen, Quote(path)) { UseShellExecute = false };
			}
			string installed = platform == RuntimePlatform.LinuxPlayer || platform == RuntimePlatform.LinuxEditor ? Installed(CommandOf(path), Environment.GetEnvironmentVariable("PATH"), Environment.GetEnvironmentVariable("HOME")) : null;
			if (installed != null)
			{
				return new ProcessStartInfo(installed, Quote(path)) { UseShellExecute = false };
			}
			switch (platform)
			{
				case RuntimePlatform.WindowsPlayer:
				case RuntimePlatform.WindowsEditor:
					return new ProcessStartInfo(path) { UseShellExecute = true };
				case RuntimePlatform.OSXPlayer:
				case RuntimePlatform.OSXEditor:
					return new ProcessStartInfo("open", Quote(path)) { UseShellExecute = false };
				default:
					return new ProcessStartInfo("xdg-open", Quote(path)) { UseShellExecute = false };
			}
		}

		/// <summary>What shows the folder a file is in (the file picked in it where the computer can).</summary>
		public static ProcessStartInfo RevealCommand(string path, RuntimePlatform platform)
		{
			string folder = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
			switch (platform)
			{
				case RuntimePlatform.WindowsPlayer:
				case RuntimePlatform.WindowsEditor:
					return new ProcessStartInfo("explorer.exe", File.Exists(path) ? "/select," + Quote(path) : Quote(folder)) { UseShellExecute = false };
				case RuntimePlatform.OSXPlayer:
				case RuntimePlatform.OSXEditor:
					return new ProcessStartInfo("open", File.Exists(path) ? "-R " + Quote(path) : Quote(folder)) { UseShellExecute = false };
				default:
					return new ProcessStartInfo("xdg-open", Quote(folder)) { UseShellExecute = false };
			}
		}

		/// <summary>Opens a file in its program (watched while it opens: Starting); returns why it couldn't, or null; missing is the program this computer hasn't (MissingProgram), when that is why.</summary>
		public static string Open(string path, out string missing)
		{
			missing = null;
			if (!File.Exists(path) && !Directory.Exists(path))
			{
				return StudioText.Get("workbench.art.not_found", ("path", path ?? ""));
			}
			missing = MissingProgram(path, Application.platform, Environment.GetEnvironmentVariable("PATH"), Environment.GetEnvironmentVariable("HOME"), DesktopDefault);
			if (missing != null)
			{
				return StudioText.Get("workbench.art.program_missing_short", ("program", missing));
			}
			ProcessStartInfo how = OpenCommand(path, Application.platform);
			string why = Run(how, out Process started);
			Starting = why == null && started != null && how.FileName != "xdg-open" && how.FileName != "open" && !how.UseShellExecute ? new ArtProgramStart(started, NameOf(path) ?? Path.GetFileName(how.FileName), path) : null;
			return why;
		}

		/// <summary>Shows the folder a file is in; returns why it couldn't, or null.</summary>
		public static string Reveal(string path)
		{
			return File.Exists(path) || Directory.Exists(path) ? Run(RevealCommand(path, Application.platform)) : StudioText.Get("workbench.art.not_found", ("path", path ?? ""));
		}

		private static string Run(ProcessStartInfo how)
		{
			string why = Run(how, out Process started);
			started?.Dispose();
			return why;
		}

		private static string Run(ProcessStartInfo how, out Process started)
		{
			started = null;
			try
			{
				started = Process.Start(how);
				return null;
			}
			catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException || exception is FileNotFoundException)
			{
				UnityEngine.Debug.LogWarning("STUDIO_ART couldn't run " + how.FileName + " " + how.Arguments + ": " + exception.Message);
				return exception.Message;
			}
		}

		private static string Quote(string path)
		{
			return "\"" + (path ?? "").Replace("\"", "\\\"") + "\"";
		}
	}

	/// <summary>An art program started to open a file, watched while it opens (a big repaint file takes Krita a minute or two): how long since, whether it seems open (its processor time stopped growing for a few seconds after it worked, or a few minutes passed), and whether it closed (and how soon).</summary>
	public sealed class ArtProgramStart
	{
		/// <summary>The seconds a program's processor time stays still before it is taken as open and waiting.</summary>
		public const double QuietSeconds = 3;

		/// <summary>The seconds after which a program still starting is taken as open anyway.</summary>
		public const double MostSeconds = 300;

		/// <summary>The processor seconds a program must have used before it counts as having worked (and its going quiet as open).</summary>
		public double WorkedSeconds = 0.5;

		/// <summary>The program, in words (Krita).</summary>
		public readonly string Program;

		/// <summary>The file it opens.</summary>
		public readonly string File;

		private readonly Process process;

		private readonly DateTime since = DateTime.UtcNow;

		private TimeSpan lastCpu = TimeSpan.Zero;

		private DateTime lastChange = DateTime.UtcNow;

		private bool worked;

		/// <summary>Watches a program started to open a file.</summary>
		public ArtProgramStart(Process process, string program, string file)
		{
			this.process = process;
			Program = program;
			File = file;
		}

		/// <summary>The whole seconds since it was started.</summary>
		public int Seconds => (int)(DateTime.UtcNow - since).TotalSeconds;

		/// <summary>Whether it closed, and when it did, within how many seconds of starting (null while it runs).</summary>
		public int? ClosedAfter { get; private set; }

		/// <summary>The code it closed with (0: it handed the file to the same program already open), when it closed.</summary>
		public int ExitCode { get; private set; }

		/// <summary>Whether it seems open and waiting: it worked, then its processor time stayed still QuietSeconds; or MostSeconds passed.</summary>
		public bool Open { get; private set; }

		/// <summary>The processor time the program used: on Linux read from /proc (its user and system ticks, a hundredth of a second each), else as the system reports it.</summary>
		private TimeSpan Cpu()
		{
			string stat = "/proc/" + process.Id + "/stat";
			if (System.IO.File.Exists(stat))
			{
				string text = System.IO.File.ReadAllText(stat);
				string[] fields = text.Substring(text.LastIndexOf(')') + 2).Split(' ');
				if (fields.Length > 12 && long.TryParse(fields[11], out long user) && long.TryParse(fields[12], out long system))
				{
					return TimeSpan.FromSeconds((user + system) / 100.0);
				}
			}
			return process.TotalProcessorTime;
		}

		/// <summary>Looks at the program again (once a second is plenty).</summary>
		public void Look()
		{
			if (ClosedAfter.HasValue || Open)
			{
				return;
			}
			try
			{
				process.Refresh();
				if (process.HasExited)
				{
					ClosedAfter = Seconds;
					ExitCode = process.ExitCode;
					return;
				}
				TimeSpan cpu = Cpu();
				if (cpu - lastCpu > TimeSpan.FromMilliseconds(50))
				{
					worked = worked || cpu > TimeSpan.FromSeconds(WorkedSeconds);
					lastCpu = cpu;
					lastChange = DateTime.UtcNow;
				}
				Open = worked && (DateTime.UtcNow - lastChange).TotalSeconds >= QuietSeconds || Seconds >= MostSeconds;
			}
			catch (Exception exception) when (exception is InvalidOperationException || exception is Win32Exception || exception is NotSupportedException || exception is System.IO.IOException)
			{
				Open = true;
			}
		}
	}
}
