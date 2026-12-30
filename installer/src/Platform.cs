using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Lokr.Installer
{
	/// <summary>What differs between Windows and Linux for the installer: where Steam says it is, running processes, the user's folders, showing a folder or starting a program, and on Windows the Apps and features entry and the parent's console.</summary>
	internal static class Platform
	{
		/// <summary>The Apps and features (uninstall) key the installer adds on Windows, under HKEY_CURRENT_USER.</summary>
		private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LokrModdable";

		/// <summary>Whether this is Windows.</summary>
		internal static bool IsWindows => Path.DirectorySeparatorChar == '\\';

		/// <summary>The user's home folder.</summary>
		internal static string Home => IsWindows ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : Environment.GetEnvironmentVariable("HOME") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

		/// <summary>The installer's own settings folder, where it notes which workspace it installed (Windows: %LOCALAPPDATA%\LokrModding\installer; Linux: $XDG_DATA_HOME/lokr-modding/installer).</summary>
		internal static string SettingsFolder
		{
			get
			{
				if (IsWindows)
				{
					return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LokrModding", "installer");
				}
				string data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
				return Path.Combine(string.IsNullOrEmpty(data) ? Path.Combine(Home, ".local", "share") : data, "lokr-modding", "installer");
			}
		}

		/// <summary>The Steam folder the registry names (HKCU\Software\Valve\Steam SteamPath), or null.</summary>
		internal static string SteamPathFromRegistry()
		{
#if NETFRAMEWORK
			try
			{
				using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
				{
					return key?.GetValue("SteamPath") as string;
				}
			}
			catch (Exception)
			{
				return null;
			}
#else
			return null;
#endif
		}

		/// <summary>The running processes' names (Linux: /proc/PID/comm).</summary>
		internal static List<string> ProcessNames()
		{
			if (IsWindows)
			{
				return Process.GetProcesses().Select(p => SafeName(p)).Where(n => n != null).ToList();
			}
			List<string> names = new List<string>();
			foreach (string folder in Directory.GetDirectories("/proc"))
			{
				try
				{
					if (char.IsDigit(Path.GetFileName(folder)[0]))
					{
						names.Add(File.ReadAllText(Path.Combine(folder, "comm")).Trim());
					}
				}
				catch (Exception)
				{
				}
			}
			return names;
		}

		/// <summary>Whether a program inside a folder runs (Windows: by the processes' own files; Linux: their command lines, as Proton gives them, Unix or Wine's Z: form).</summary>
		internal static bool RunsFrom(string folder, params string[] programs)
		{
			string full = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			if (IsWindows)
			{
				foreach (string program in programs)
				{
					foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(program)))
					{
						try
						{
							if (process.MainModule.FileName.StartsWith(full, StringComparison.OrdinalIgnoreCase))
							{
								return true;
							}
						}
						catch (Exception)
						{
						}
					}
				}
				return false;
			}
			string wine = ("Z:" + full).Replace('/', '\\');
			foreach (string proc in Directory.GetDirectories("/proc"))
			{
				try
				{
					if (!char.IsDigit(Path.GetFileName(proc)[0]))
					{
						continue;
					}
					string line = File.ReadAllText(Path.Combine(proc, "cmdline")).Replace('\0', ' ');
					if (programs.Any(p => line.Contains(full + p) || line.IndexOf(wine + p, StringComparison.OrdinalIgnoreCase) >= 0))
					{
						return true;
					}
				}
				catch (Exception)
				{
				}
			}
			return false;
		}

		private static string SafeName(Process process)
		{
			try
			{
				return process.ProcessName;
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>Shows a folder in the system's file browser, if there is one.</summary>
		internal static void Show(string folder)
		{
			Start(IsWindows ? "explorer.exe" : "xdg-open", "\"" + folder + "\"", null);
		}

		/// <summary>Starts a program (its window apart from the installer's), or says nothing when it can't.</summary>
		internal static bool Start(string program, string arguments, string folder, bool hidden = false)
		{
			try
			{
				Process.Start(new ProcessStartInfo(program, arguments ?? "") { UseShellExecute = false, WorkingDirectory = folder ?? "", CreateNoWindow = hidden });
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}

		/// <summary>Whether the installer's input is a terminal (Linux: a double-click from a file browser has none).</summary>
		internal static bool InTerminal => !Console.IsInputRedirected;

		/// <summary>Starts the installer again in a terminal window (Linux, double-clicked from a file browser), with the same arguments; whether one started.</summary>
		internal static bool RelaunchInTerminal(string self, string[] args)
		{
#if NETFRAMEWORK
			return false;
#else
			if (IsWindows || (Environment.GetEnvironmentVariable("DISPLAY") == null && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") == null))
			{
				return false;
			}
			string command = Quote(self) + " " + string.Join(" ", args.Select(Quote)) + "; echo; read -p 'Press Enter to close. ' _";
			string[][] terminals =
			{
				new[] { "konsole", "-e", "bash", "-c", command },
				new[] { "gnome-terminal", "--", "bash", "-c", command },
				new[] { "xfce4-terminal", "-x", "bash", "-c", command },
				new[] { "kitty", "bash", "-c", command },
				new[] { "alacritty", "-e", "bash", "-c", command },
				new[] { "x-terminal-emulator", "-e", "bash", "-c", command },
				new[] { "xterm", "-e", "bash", "-c", command },
			};
			foreach (string[] terminal in terminals)
			{
				string found = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Select(d => Path.Combine(d, terminal[0])).FirstOrDefault(File.Exists);
				if (found == null)
				{
					continue;
				}
				ProcessStartInfo start = new ProcessStartInfo(found) { UseShellExecute = false };
				foreach (string argument in terminal.Skip(1))
				{
					start.ArgumentList.Add(argument);
				}
				try
				{
					Process.Start(start);
					return true;
				}
				catch (Exception)
				{
				}
			}
			return false;
#endif
		}

		/// <summary>A word quoted for bash.</summary>
		internal static string Quote(string text)
		{
			return "'" + text.Replace("'", "'\\''") + "'";
		}

		/// <summary>Writes the Apps and features entry (Windows): uninstalling runs the installer's copy in the workspace.</summary>
		internal static void AddUninstallEntry(string installer, string workspace, string version)
		{
#if NETFRAMEWORK
			using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(UninstallKey))
			{
				key.SetValue("DisplayName", "LoKR Moddable (Legends of Kingdom Rush with mods, and LoKR Mod Studio)");
				key.SetValue("DisplayVersion", version);
				key.SetValue("Publisher", "LoKR modding (lokr-modding)");
				key.SetValue("InstallLocation", workspace);
				key.SetValue("DisplayIcon", Path.Combine(workspace, "game", "lokr-mod-studio.exe") + ",0");
				key.SetValue("UninstallString", "\"" + installer + "\" --window uninstall --out \"" + workspace + "\"");
				key.SetValue("ModifyPath", "\"" + installer + "\"");
				key.SetValue("NoRepair", 1, Microsoft.Win32.RegistryValueKind.DWord);
				key.SetValue("EstimatedSize", 2 * 1024 * 1024, Microsoft.Win32.RegistryValueKind.DWord);
			}
#endif
		}

		/// <summary>Removes the Apps and features entry (Windows); whether there was one.</summary>
		internal static bool RemoveUninstallEntry()
		{
#if NETFRAMEWORK
			using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(UninstallKey))
			{
				if (key == null)
				{
					return false;
				}
			}
			Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
			return true;
#else
			return false;
#endif
		}

		[DllImport("kernel32.dll")]
		private static extern bool AttachConsole(int process);

		/// <summary>Writes to the console the installer was started from (Windows: the installer is a windowed program, so a terminal's output needs attaching), unless its output is redirected already.</summary>
		internal static void UseParentConsole()
		{
			if (!IsWindows || Console.IsOutputRedirected)
			{
				return;
			}
			try
			{
				if (AttachConsole(-1))
				{
					Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
					Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
					Console.WriteLine();
				}
			}
			catch (Exception)
			{
			}
		}

		/// <summary>Deletes a folder the running installer is in (Windows can't delete a running program), once it has quit (its window may stay open long after): a hidden PowerShell waits for this process to exit, then removes the folder, and its parent when that is left empty.</summary>
		internal static void DeleteAfterExit(string folder)
		{
			if (!IsWindows)
			{
				return;
			}
			Start("powershell.exe", DeleteAfterExitArguments(folder, Process.GetCurrentProcess().Id), Path.GetTempPath(), true);
		}

		/// <summary>The hidden PowerShell's arguments for DeleteAfterExit: wait for the process, remove the folder, then its parent if empty.</summary>
		internal static string DeleteAfterExitArguments(string folder, int process)
		{
			string own = folder.Replace("'", "''");
			string parent = Path.GetDirectoryName(folder).Replace("'", "''");
			return "-NoProfile -NonInteractive -WindowStyle Hidden -Command \"Wait-Process -Id " + process + " -ErrorAction SilentlyContinue; Start-Sleep 1; "
				+ "Remove-Item -LiteralPath '" + own + "' -Recurse -Force -ErrorAction SilentlyContinue; "
				+ "if (-not (Get-ChildItem -Force -LiteralPath '" + parent + "' -ErrorAction SilentlyContinue)) { Remove-Item -LiteralPath '" + parent + "' -ErrorAction SilentlyContinue }\"";
		}
	}
}
