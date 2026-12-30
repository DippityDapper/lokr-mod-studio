using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Lokr.Studio
{
	/// <summary>The system file picker the program can open: KDE's (kdialog), GNOME's and others' (zenity), Windows' own dialogs (also under Proton and Wine), or none.</summary>
	public enum NativePickerTool
	{
		None,
		Kdialog,
		Zenity,
		Windows
	}

	/// <summary>How a system file picker ended: still open, a path chosen, cancelled, or failed (the program's own picker opens instead).</summary>
	public enum NativeOutcome
	{
		Waiting,
		Chosen,
		Cancelled,
		Failed
	}

	/// <summary>What finding a system file picker looks at, so tests give their own: the system, the PATH, the desktop's name, whether there is a display, and whether the program runs without a window (captures, tests: never a system picker).</summary>
	public sealed class NativeSetup
	{
		/// <summary>Whether the computer runs Windows (or the program runs under Proton or Wine).</summary>
		public bool Windows;

		/// <summary>The PATH's folders, separated as the system separates them.</summary>
		public string Path = "";

		/// <summary>The desktop's names (XDG_CURRENT_DESKTOP, e.g. KDE or GNOME:Unity), or empty.</summary>
		public string Desktop = "";

		/// <summary>Whether there is a display to open a window on (DISPLAY or WAYLAND_DISPLAY).</summary>
		public bool Display;

		/// <summary>Whether the program runs without a window (batch mode).</summary>
		public bool Batch;
	}

	/// <summary>A program and its arguments, as a system file picker is started.</summary>
	public sealed class NativeCommand
	{
		/// <summary>The program, a full path.</summary>
		public string Program = "";

		/// <summary>Its arguments, each whole.</summary>
		public readonly List<string> Arguments = new List<string>();

		/// <summary>The arguments as one command line, each quoted as Mono splits them on Linux and macOS (double quotes, with \, ", $ and ` escaped).</summary>
		public string Line => string.Join(" ", Arguments.Select(NativeFilePicker.Quote));
	}

	/// <summary>The system's own file pickers: which one this computer has (kdialog on KDE, else zenity, else kdialog; Windows' dialogs on Windows; none without a display or in batch mode), the command each is started with for a use (its title, start folder, a file or a folder, the use's filter), how its exit is read, and failures remembered for the run so a broken one isn't tried again.</summary>
	public static class NativeFilePicker
	{
		private static NativePickerTool? found;

		private static readonly HashSet<NativePickerTool> broken = new HashSet<NativePickerTool>();

		/// <summary>Whether system pickers may be used at all in this run (off in tests and captures unless they turn it on).</summary>
		public static bool Allowed = true;

		/// <summary>The system picker of this computer, found once a run (None when not Allowed or one failed this run).</summary>
		public static NativePickerTool Available
		{
			get
			{
				if (!Allowed)
				{
					return NativePickerTool.None;
				}
				if (found == null)
				{
					found = Detect(Here(), File.Exists);
				}
				return broken.Contains(found.Value) ? NativePickerTool.None : found.Value;
			}
		}

		/// <summary>Whether the program opens the system's picker: one is available and Settings didn't turn it off.</summary>
		public static bool InUse => Available != NativePickerTool.None && FilePickerSettings.UseSystemPicker;

		/// <summary>Takes a picker as this computer's (tests, and captures picturing Settings with one), or finds it again (null).</summary>
		public static void Force(NativePickerTool? tool)
		{
			found = tool;
			broken.Clear();
		}

		/// <summary>Remembers a picker that failed, so the program's own opens instead for the rest of the run.</summary>
		public static void Failed(NativePickerTool tool)
		{
			broken.Add(tool);
		}

		/// <summary>This computer's setup.</summary>
		public static NativeSetup Here()
		{
			return new NativeSetup
			{
				Windows = System.IO.Path.DirectorySeparatorChar == '\\',
				Path = Environment.GetEnvironmentVariable("PATH") ?? "",
				Desktop = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "",
				Display = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")),
				Batch = UnityEngine.Application.isBatchMode || StudioCapture.Running
			};
		}

		/// <summary>The picker a setup has: none in batch mode; Windows' dialogs on Windows; none without a display; kdialog first on KDE, else zenity first; the other when the first isn't on the PATH.</summary>
		public static NativePickerTool Detect(NativeSetup setup, Func<string, bool> exists)
		{
			if (setup.Batch)
			{
				return NativePickerTool.None;
			}
			if (setup.Windows)
			{
				return NativePickerTool.Windows;
			}
			if (!setup.Display)
			{
				return NativePickerTool.None;
			}
			bool kde = setup.Desktop.Split(':', ';').Any(d => d.Trim().Equals("KDE", StringComparison.OrdinalIgnoreCase));
			NativePickerTool[] order = kde ? new[] { NativePickerTool.Kdialog, NativePickerTool.Zenity } : new[] { NativePickerTool.Zenity, NativePickerTool.Kdialog };
			foreach (NativePickerTool tool in order)
			{
				if (Find(ProgramName(tool), setup.Path, exists) != null)
				{
					return tool;
				}
			}
			return NativePickerTool.None;
		}

		/// <summary>A tool's program name.</summary>
		public static string ProgramName(NativePickerTool tool)
		{
			return tool == NativePickerTool.Kdialog ? "kdialog" : tool == NativePickerTool.Zenity ? "zenity" : "";
		}

		/// <summary>A program's full path in the PATH's folders, or null.</summary>
		public static string Find(string program, string path, Func<string, bool> exists)
		{
			if (string.IsNullOrEmpty(program))
			{
				return null;
			}
			foreach (string folder in (path ?? "").Split(System.IO.Path.PathSeparator))
			{
				if (folder.Length == 0)
				{
					continue;
				}
				string candidate = System.IO.Path.Combine(folder, program);
				if (exists(candidate))
				{
					return candidate;
				}
			}
			return null;
		}

		/// <summary>kdialog's command for a use: --getexistingdirectory for folders, else --getopenfilename with the use's filter ("Art (*.kra *.png)"), starting at the start file or folder, with the use's title.</summary>
		public static NativeCommand Kdialog(string program, FileUse use, string startFolder, string startFile)
		{
			NativeCommand command = new NativeCommand { Program = program };
			if (use.Kind == FilePickKind.Folder)
			{
				command.Arguments.Add("--getexistingdirectory");
				command.Arguments.Add(startFolder ?? "");
			}
			else
			{
				command.Arguments.Add("--getopenfilename");
				command.Arguments.Add(startFile ?? startFolder ?? "");
				if (use.Extensions.Count > 0)
				{
					command.Arguments.Add(use.FilterName + " (" + string.Join(" ", use.Extensions.Select(e => "*" + e)) + ")");
				}
			}
			command.Arguments.Add("--title");
			command.Arguments.Add(use.Title);
			return command;
		}

		/// <summary>zenity's command for a use: --file-selection (with --directory for folders), its title, starting at the start file or in the start folder (a separator at its end), with the use's filter (each extension in lower and upper case, as GTK's patterns heed case).</summary>
		public static NativeCommand Zenity(string program, FileUse use, string startFolder, string startFile)
		{
			NativeCommand command = new NativeCommand { Program = program };
			command.Arguments.Add("--file-selection");
			if (use.Kind == FilePickKind.Folder)
			{
				command.Arguments.Add("--directory");
			}
			command.Arguments.Add("--title=" + use.Title);
			string start = startFile ?? (string.IsNullOrEmpty(startFolder) ? null : FilePaths.Shown(startFolder));
			if (start != null)
			{
				command.Arguments.Add("--filename=" + start);
			}
			if (use.Kind != FilePickKind.Folder && use.Extensions.Count > 0)
			{
				IEnumerable<string> patterns = use.Extensions.SelectMany(e => new[] { "*" + e, "*" + e.ToUpperInvariant() }).Distinct();
				command.Arguments.Add("--file-filter=" + use.FilterName + " | " + string.Join(" ", patterns));
			}
			return command;
		}

		/// <summary>The filter Windows' open dialog takes for a use: its name with its patterns, then the patterns, each ended by a null character, the whole ended by another; null for any file.</summary>
		public static string WindowsFilter(FileUse use)
		{
			if (use.Extensions.Count == 0)
			{
				return null;
			}
			string patterns = string.Join(";", use.Extensions.Select(e => "*" + e));
			return use.FilterName + " (" + patterns + ")\0" + patterns + "\0\0";
		}

		/// <summary>The command for a use with a tool (kdialog or zenity) found on the PATH, or null when the tool isn't there.</summary>
		public static NativeCommand Command(NativePickerTool tool, FileUse use, string startFolder, string startFile, string path, Func<string, bool> exists)
		{
			string program = Find(ProgramName(tool), path, exists);
			if (program == null)
			{
				return null;
			}
			return tool == NativePickerTool.Kdialog ? Kdialog(program, use, startFolder, startFile) : Zenity(program, use, startFolder, startFile);
		}

		/// <summary>How a picker's exit reads: 0 with a path, chosen (its first line); 0 without, or 1, cancelled, unless 1 came quickly with words on its error stream (it couldn't open: failed); anything else failed.</summary>
		public static (NativeOutcome outcome, string path) Outcome(int exit, string output, string errors, double seconds)
		{
			string first = (output ?? "").Split('\n').Select(l => l.TrimEnd('\r')).FirstOrDefault(l => l.Length > 0);
			if (exit == 0)
			{
				return first != null ? (NativeOutcome.Chosen, first) : (NativeOutcome.Cancelled, (string)null);
			}
			if (exit == 1)
			{
				return (seconds < 1.0 && !string.IsNullOrWhiteSpace(errors) ? NativeOutcome.Failed : NativeOutcome.Cancelled, (string)null);
			}
			return (NativeOutcome.Failed, (string)null);
		}

		/// <summary>An argument quoted as Mono splits a command line on Linux and macOS: in double quotes, with \, ", $ and ` escaped.</summary>
		public static string Quote(string argument)
		{
			StringBuilder quoted = new StringBuilder("\"");
			foreach (char c in argument ?? "")
			{
				if (c == '\\' || c == '"' || c == '$' || c == '`')
				{
					quoted.Append('\\');
				}
				quoted.Append(c);
			}
			return quoted.Append('"').ToString();
		}
	}

	/// <summary>A system file picker open on a thread of its own, so the program's window keeps drawing: started from a command (kdialog, zenity) or Windows' dialogs; Done once it ends, with its outcome and the path chosen; Cancel closes a started program.</summary>
	public sealed class NativePick
	{
		private readonly object gate = new object();

		private Process process;

		private volatile bool done;

		private bool cancelled;

		/// <summary>Whether it has ended.</summary>
		public bool Done => done;

		/// <summary>How it ended (Waiting until Done).</summary>
		public NativeOutcome Outcome { get; private set; } = NativeOutcome.Waiting;

		/// <summary>The path chosen, or null.</summary>
		public string Path { get; private set; }

		/// <summary>Why it failed (for the log), or null.</summary>
		public string Why { get; private set; }

		/// <summary>The tool it opened.</summary>
		public NativePickerTool Tool { get; private set; }

		/// <summary>Starts a command's picker on a thread.</summary>
		public static NativePick Run(NativePickerTool tool, NativeCommand command)
		{
			NativePick pick = new NativePick { Tool = tool };
			Thread thread = new Thread(() => pick.RunProcess(command)) { IsBackground = true, Name = "System file picker" };
			thread.Start();
			return pick;
		}

		/// <summary>Opens Windows' dialog for a use on a thread of its own (single-threaded for the shell's dialogs), owned by the program's window.</summary>
		public static NativePick RunWindows(FileUse use, string startFolder, string startFile, IntPtr owner)
		{
			NativePick pick = new NativePick { Tool = NativePickerTool.Windows };
			Thread thread = new Thread(() =>
			{
				try
				{
					string chosen = WindowsFileDialogs.Show(use, startFolder, startFile, owner, out bool failed, out string why);
					pick.Finish(failed ? NativeOutcome.Failed : chosen != null ? NativeOutcome.Chosen : NativeOutcome.Cancelled, chosen, why);
				}
				catch (Exception exception)
				{
					pick.Finish(NativeOutcome.Failed, null, exception.GetType().Name + ": " + exception.Message);
				}
			}) { IsBackground = true, Name = "System file picker" };
			try
			{
				thread.SetApartmentState(ApartmentState.STA);
			}
			catch (Exception exception) when (exception is PlatformNotSupportedException || exception is ThreadStateException || exception is NotImplementedException)
			{
			}
			thread.Start();
			return pick;
		}

		/// <summary>Closes a started program (as if cancelled).</summary>
		public void Cancel()
		{
			lock (gate)
			{
				cancelled = true;
				try
				{
					if (process != null && !process.HasExited)
					{
						process.Kill();
					}
				}
				catch (Exception exception) when (exception is InvalidOperationException || exception is System.ComponentModel.Win32Exception || exception is NotSupportedException)
				{
				}
			}
		}

		private void RunProcess(NativeCommand command)
		{
			Stopwatch clock = Stopwatch.StartNew();
			try
			{
				ProcessStartInfo how = new ProcessStartInfo(command.Program, command.Line)
				{
					UseShellExecute = false,
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					RedirectStandardInput = false,
					CreateNoWindow = true,
					StandardOutputEncoding = Encoding.UTF8,
					StandardErrorEncoding = Encoding.UTF8
				};
				StringBuilder output = new StringBuilder();
				StringBuilder errors = new StringBuilder();
				using (Process started = new Process { StartInfo = how })
				{
					started.OutputDataReceived += (sender, line) =>
					{
						if (line.Data != null)
						{
							lock (output)
							{
								output.Append(line.Data).Append('\n');
							}
						}
					};
					started.ErrorDataReceived += (sender, line) =>
					{
						if (line.Data != null)
						{
							lock (errors)
							{
								errors.Append(line.Data).Append('\n');
							}
						}
					};
					lock (gate)
					{
						if (cancelled)
						{
							Finish(NativeOutcome.Cancelled, null, null);
							return;
						}
						started.Start();
						process = started;
					}
					started.BeginOutputReadLine();
					started.BeginErrorReadLine();
					started.WaitForExit();
					int exit = started.ExitCode;
					lock (gate)
					{
						process = null;
					}
					string said;
					string complained;
					lock (output)
					{
						said = output.ToString();
					}
					lock (errors)
					{
						complained = errors.ToString();
					}
					if (cancelled)
					{
						Finish(NativeOutcome.Cancelled, null, null);
						return;
					}
					(NativeOutcome outcome, string path) = NativeFilePicker.Outcome(exit, said, complained, clock.Elapsed.TotalSeconds);
					Finish(outcome, path, outcome == NativeOutcome.Failed ? "exit " + exit + ": " + complained.Trim() : null);
				}
			}
			catch (Exception exception)
			{
				Finish(NativeOutcome.Failed, null, exception.GetType().Name + ": " + exception.Message);
			}
		}

		private void Finish(NativeOutcome outcome, string path, string why)
		{
			Outcome = outcome;
			Path = path;
			Why = why;
			done = true;
		}

		/// <summary>Waits for it to end (tests), at most a time in milliseconds; whether it ended.</summary>
		public bool Wait(int milliseconds)
		{
			Stopwatch clock = Stopwatch.StartNew();
			while (!done && clock.ElapsedMilliseconds < milliseconds)
			{
				Thread.Sleep(10);
			}
			return done;
		}
	}
}
