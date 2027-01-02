using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Lokr.Installer
{
	/// <summary>What the installer shows and asks while it works (the window on Windows, the terminal on Linux or with --console).</summary>
	internal interface IUi
	{
		/// <summary>A line of what is happening (also in the log).</summary>
		void Say(string line);

		/// <summary>The overall progress: what is being done, and how far along (done of total).</summary>
		void Progress(string title, int done, int total);

		/// <summary>A download's progress, in bytes.</summary>
		void Download(string what, long done, long total);

		/// <summary>Asks a yes-or-no question (unattended: the default answer).</summary>
		bool Confirm(string question, bool yes);

		/// <summary>Asks the player to close Steam and waits until it is closed (true), or they skip it (false).</summary>
		bool WaitForSteam(string why);

		/// <summary>Asks the player to close the modded game and Mod Studio and waits until stillOpen says they are closed (true), or they cancel (false).</summary>
		bool WaitForCopyClosed(Func<bool> stillOpen);
	}

	/// <summary>What to install: the game, the workspace, Steam's Play (and developer mode), shortcuts, bringing the Steam game's progress on a first install, and for tests a Python and a list of downloads given.</summary>
	internal sealed class Plan
	{
		internal SteamGame Game;

		internal string Workspace;

		internal bool Play = true;

		internal bool Dev = true;

		internal bool Shortcuts = true;

		internal bool SteamProgress = true;

		internal string Python;

		internal string Fetches;

		internal bool DeleteMods;
	}

	/// <summary>How an install ended, for the last page.</summary>
	internal sealed class Outcome
	{
		internal string Workspace;

		internal string Mods;

		internal string Studio;

		internal bool PlaySet;

		internal string Message;
	}

	/// <summary>Raised with a message for the player when the install or uninstall can't go on.</summary>
	internal sealed class SetupException : Exception
	{
		internal SetupException(string message) : base(message)
		{
		}
	}

	/// <summary>The installer's work: getting what the builder needs (Python and the .NET runtime 10, fetched and checked, into the workspace's installer/tools), unpacking the builder it carries, running it with its steps shown, setting Steam's Play (Steam closed first), and recording it all; and uninstalling again.</summary>
	internal sealed class Setup
	{
		/// <summary>The installer's own folder in the workspace (its tools, the unpacked builder, its log, its copy).</summary>
		internal const string OwnFolder = "installer";

		/// <summary>The installer's name, with its extension on Windows.</summary>
		internal static string ProgramName => "lokr-moddable-installer" + (Platform.IsWindows ? ".exe" : "");

		private readonly IUi ui;

		private readonly Plan plan;

		private StreamWriter log;

		private readonly List<string> stepLines = new List<string>();

		internal Setup(IUi ui, Plan plan)
		{
			this.ui = ui;
			this.plan = plan;
		}

		/// <summary>The default workspace: the one an earlier install noted, else "LoKR Moddable" in the home folder.</summary>
		internal static string DefaultWorkspace()
		{
			string noted = Record.NotedWorkspace();
			return !string.IsNullOrEmpty(noted) && Directory.Exists(noted) ? noted : Path.Combine(Platform.Home, "LoKR Moddable");
		}

		/// <summary>Whether a workspace holds an install (a built copy, this installer's record, or an install it started: its unpacked builder).</summary>
		internal static bool Installed(string workspace)
		{
			return workspace != null && (File.Exists(Path.Combine(workspace, Record.FileName)) || File.Exists(Path.Combine(workspace, "game", "legends.exe"))
				|| File.Exists(Path.Combine(workspace, OwnFolder, "payload", "builder", "lokr-game.py")));
		}

		/// <summary>The payload's version line (version.txt), or "unknown".</summary>
		internal static string Version => (Payload.Text("version.txt") ?? "unknown").Trim();

		private string Own => Path.Combine(plan.Workspace, OwnFolder);

		private string Tools => Path.Combine(Own, "tools");

		private string Unpacked => Path.Combine(Own, "payload");

		/// <summary>A line to the player and the log.</summary>
		private void Say(string line)
		{
			ui.Say(line);
			Log(line);
		}

		private void Log(string line)
		{
			try
			{
				log?.WriteLine(DateTime.Now.ToString("HH:mm:ss") + " " + line);
			}
			catch (Exception)
			{
			}
		}

		/// <summary>A line of the builder's to the log, the running step's last lines kept to say why it stopped.</summary>
		private void BuilderLog(string line)
		{
			Log(line);
			if (line.StartsWith("== "))
			{
				stepLines.Clear();
			}
			else if (line.Trim().Length > 0 && !line.StartsWith("   done in") && !line.StartsWith("   FAILED in") && !line.StartsWith("BUILD STOPPED"))
			{
				stepLines.Add(line.Trim().Length > 200 ? line.Trim().Substring(0, 200) + "..." : line.Trim());
				if (stepLines.Count > 4)
				{
					stepLines.RemoveAt(0);
				}
			}
		}

		/// <summary>The running step's last lines, to show when it stopped (empty when it said nothing).</summary>
		private string WhyStopped()
		{
			return stepLines.Count > 0 ? ":\n" + string.Join("\n", stepLines) + "\n" : " ";
		}

		private void OpenLog()
		{
			Directory.CreateDirectory(Own);
			log = new StreamWriter(Path.Combine(Own, "install.log"), true) { AutoFlush = true };
			Log("---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ", installer " + Version);
		}

		/// <summary>Installs, or updates (the builder goes on from what changed; game/Mods is kept).</summary>
		internal Outcome Install()
		{
			if (plan.Game == null || !SteamGame.IsGame(plan.Game.Folder))
			{
				throw new SetupException("Legends of Kingdom Rush wasn't found in Steam's libraries. Install it from Steam (and start it once), or give its folder.");
			}
			if (!Platform.IsWindows && plan.Game.Prefix == null)
			{
				throw new SetupException("The game's Proton prefix isn't there yet: start Legends of Kingdom Rush once from Steam, quit it, and run the installer again.");
			}
			string workspace = Path.GetFullPath(plan.Workspace);
			string game = Path.GetFullPath(plan.Game.Folder).TrimEnd(Path.DirectorySeparatorChar);
			if (workspace.StartsWith(game + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || game.StartsWith(workspace.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || workspace.TrimEnd(Path.DirectorySeparatorChar) == game)
			{
				throw new SetupException("The modded game can't go inside the Steam game's folder, nor hold it: choose another folder.");
			}
			plan.Workspace = workspace;
			OpenLog();
			try
			{
				Say("LoKR Moddable installer (" + Version + ")");
				Say("Your game: " + plan.Game.Folder);
				Say("The modded game goes in: " + workspace);
				int phase = 0, phases = 4;
				ui.Progress("Getting what the builder needs", phase++, phases);
				FetchList fetches = FetchList.Load(plan.Fetches);
				List<string> fetched = new List<string>();
				string python = FindPython(fetches, fetched);
				string dotnet = Get(fetches, "dotnet", fetched);
				ui.Progress("Unpacking the builder", phase++, phases);
				Say(Payload.Unpack(Unpacked, Payload.Hash()) ? "Unpacked the builder (" + Version + ")" : "The builder is unpacked already (" + Version + ")");
				if (CopyOpen(workspace) && !ui.WaitForCopyClosed(() => CopyOpen(workspace)))
				{
					throw new SetupException("The modded game or Mod Studio is still open: close them, then run the installer again.");
				}
				Builder builder = new Builder(python, Unpacked, dotnet, BuilderLog);
				string failedStep = null;
				int code = builder.Build(workspace, plan.Game.Folder, plan.Game.Steam, plan.Dev, plan.Shortcuts, (name, index, count) =>
				{
					failedStep = name;
					string title = Builder.StepTitles.TryGetValue(name, out string t) ? t : name;
					ui.Say(title + " ...");
					ui.Progress(title + " (step " + (index + 1) + " of " + count + ")", phase * count + index, phases * count);
				});
				if (code != 0)
				{
					throw new SetupException("The build stopped" + (failedStep != null ? " at \"" + failedStep + "\"" : "") + WhyStopped() + "(its log: " + Path.Combine(Own, "install.log") + "). Run the installer again to go on from there.");
				}
				phase++;
				if (plan.SteamProgress)
				{
					BringSteamProgress();
				}
				ui.Progress("Steam's Play button", phase * 4, phases * 4);
				Record record = Record.Read(workspace) ?? new Record();
				string steam = plan.Game.Steam;
				bool playSet = SetPlay(builder, steam, plan.Play, plan.Dev);
				record.Version = Version;
				record.Installed = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
				record.Game = plan.Game.Folder;
				record.Steam = steam ?? "";
				record.Play = plan.Play ? (playSet ? (plan.Dev ? "on dev" : "on") : "not set") : "off";
				record.Tools = record.Tools.Union(fetched).ToList();
				string copy = CopySelf();
				if (Platform.IsWindows && copy != null)
				{
					Platform.AddUninstallEntry(copy, workspace, Version);
					record.AppsEntry = true;
				}
				record.Write(workspace);
				Record.Note(workspace);
				ui.Progress("Done", phases, phases);
				Outcome outcome = new Outcome
				{
					Workspace = workspace,
					Mods = Path.Combine(workspace, "game", "Mods"),
					Studio = Path.Combine(workspace, Platform.IsWindows ? "play-studio.cmd" : "play-studio.sh"),
					PlaySet = plan.Play && playSet,
				};
				outcome.Message = outcome.PlaySet
					? "Done. Press Play in Steam: it starts the modded game" + (plan.Dev ? " (in developer mode, so LoKR Mod Studio connects to it)" : "") + "."
					: plan.Play
						? "Done, but Steam's Play button isn't set (" + (playNotSet ?? "Steam stayed open") + "): " + (playNotSet == null || playNotSet == "Steam stayed open" ? "run the installer again with Steam closed, or start" : "start") + " the game with the LoKR Moddable shortcut."
						: "Done. Start the modded game with the LoKR Moddable shortcut (Steam's Play starts your Steam game as before).";
				Say(outcome.Message);
				Say("LoKR Mod Studio: " + (Platform.IsWindows ? "its shortcut on your desktop and in the Start menu" : "LoKR Mod Studio in your applications menu") + " (or " + outcome.Studio + ").");
				Say("Your mods go in " + outcome.Mods + ".");
				return outcome;
			}
			catch (SetupException error)
			{
				Log("STOPPED: " + error.Message);
				throw;
			}
			catch (Exception error)
			{
				Log("FAILED: " + error);
				throw new SetupException("The installer stopped: " + error.Message + " (its log: " + Path.Combine(Own, "install.log") + ").");
			}
			finally
			{
				log?.Dispose();
				log = null;
			}
		}

		/// <summary>Whether the workspace's game or Mod Studio runs.</summary>
		private static bool CopyOpen(string workspace)
		{
			return Platform.RunsFrom(Path.Combine(workspace, "game"), "legends.exe", "lokr-mod-studio.exe");
		}

		/// <summary>Why Steam's Play button wasn't set, in words for the last message (null when it was, or wasn't asked for).</summary>
		private string playNotSet;

		/// <summary>Sets Steam's Play to the copy (play) or puts it back (not play: only the copy's own option is removed), Steam closed first; whether it is as asked.</summary>
		private bool SetPlay(Builder builder, string steam, bool play, bool dev)
		{
			if (steam == null)
			{
				Say("Steam's folder wasn't found: Steam's Play button can't be set (start the game with the LoKR Moddable shortcut).");
				playNotSet = "Steam's folder wasn't found";
				return false;
			}
			bool replace = false;
			while (true)
			{
				int code = builder.SteamLaunch(play ? "on" : "off", plan.Workspace, steam, dev, replace, out string other);
				if (code == 0)
				{
					return true;
				}
				if (code == Builder.OtherOption && !replace)
				{
					if (!ui.Confirm("Steam's Play button already has a launch option for the game: " + (other ?? "(not this installer's)").Trim() + "\nReplace it, so Play starts the modded game? Uninstalling puts it back.", true))
					{
						Say("Steam's Play button wasn't changed: the game keeps its own launch option.");
						playNotSet = "the game keeps its own launch option";
						return false;
					}
					replace = true;
					continue;
				}
				if (code != Builder.SteamRunning)
				{
					Say("Steam's Play button couldn't be set (the builder's exit " + code + ").");
					playNotSet = "the installer couldn't change Steam's settings; its log: " + Path.Combine(Own, "install.log");
					return false;
				}
				if (!ui.WaitForSteam(play ? "so its Play button can start the modded game" : "so its Play button can start your Steam game again"))
				{
					Say("Steam stayed open: its Play button wasn't changed.");
					playNotSet = "Steam stayed open";
					return false;
				}
			}
		}

		/// <summary>The Python the builder runs with: on Windows the fetched embeddable one, on Linux the one given or the system's python3 (3.8 or later).</summary>
		private string FindPython(FetchList fetches, List<string> fetched)
		{
			if (plan.Python != null)
			{
				return plan.Python;
			}
			if (Platform.IsWindows)
			{
				return Path.Combine(Get(fetches, "python", fetched), "python.exe");
			}
			string found = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':').Select(d => Path.Combine(d, "python3")).FirstOrDefault(File.Exists);
			if (found == null || !PythonRecent(found))
			{
				throw new SetupException("Python 3.8 or later is needed (python3): install it with your system's package manager, then run the installer again.");
			}
			return found;
		}

		/// <summary>Whether a Python is 3.8 or later.</summary>
		private static bool PythonRecent(string python)
		{
			try
			{
				ProcessStartInfo start = new ProcessStartInfo(python, "-c \"import sys; print(sys.version_info >= (3, 8))\"") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
				using (Process process = Process.Start(start))
				{
					string output = process.StandardOutput.ReadToEnd();
					process.WaitForExit();
					return output.Trim() == "True";
				}
			}
			catch (Exception)
			{
				return false;
			}
		}

		/// <summary>One of the downloads for this system, fetched into the tools folder unless it is there; its folder.</summary>
		private string Get(FetchList fetches, string folder, List<string> fetched)
		{
			Fetch fetch = fetches.For(folder) ?? throw new SetupException("this installer has no " + folder + " download for this system");
			Fetcher.Get(fetch, Tools, Say, (done, total) => ui.Download(fetch.About, done, total));
			fetched.Add(folder);
			return Path.Combine(Tools, fetch.Folder);
		}

		/// <summary>Copies the running installer into the workspace (uninstalling and updating start from there); its path, or null when it couldn't.</summary>
		private string CopySelf()
		{
			try
			{
				string self = Process.GetCurrentProcess().MainModule.FileName;
				string target = Path.Combine(Own, ProgramName);
				if (string.Equals(Path.GetFullPath(self), Path.GetFullPath(target), Platform.IsWindows ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
				{
					return target;
				}
				File.Copy(self, target, true);
#if !NETFRAMEWORK
				File.SetUnixFileMode(target, File.GetUnixFileMode(self));
#endif
				return target;
			}
			catch (Exception error)
			{
				Log("the installer couldn't copy itself into the workspace: " + error.Message);
				return null;
			}
		}

		/// <summary>Uninstalls: Steam's Play put back and the copy, its shortcuts and the installer's tools removed by the builder's uninstall (Steam closed first), the mods kept unless asked; then the installer's own folder, record, note and Apps and features entry.</summary>
		/// <summary>Whether the modded copy has no saves yet (so a first install offers to bring the Steam game's progress).</summary>
		internal static bool CopyHasNoSaves(SteamGame game)
		{
			string company = SteamSaves.Company(game);
			return company == null || !SteamSaves.HasSaves(Path.Combine(company, SteamSaves.CopyProduct));
		}

		/// <summary>Copies the Steam game's newest saves into the modded copy once, when it has none yet (SteamSaves); the Steam side only read, the copy's own saves never overwritten; a problem only said, the install goes on.</summary>
		private void BringSteamProgress()
		{
			try
			{
				string company = SteamSaves.Company(plan.Game);
				if (company == null)
				{
					return;
				}
				string copy = Path.Combine(company, SteamSaves.CopyProduct);
				if (SteamSaves.HasSaves(copy))
				{
					Say("The modded game has saves of its own already: they're kept (SYNC STEAM SAVES on its slots screen replaces them with your Steam saves, keeping a backup).");
					return;
				}
				string steamFolder = Path.Combine(company, SteamSaves.SteamProduct);
				List<int> slots = SteamSaves.BringOnce(steamFolder, SteamSaves.CloudFolders(plan.Game.Steam), copy);
				Say(slots.Count > 0
					? "Copied your Steam saves into the modded game (slot " + string.Join(", ", slots) + "); your Steam game's saves aren't changed, and what you play in the modded game stays there."
					: "No saves of the Steam game were found (in " + steamFolder + " and Steam Cloud's copy), so the modded game starts fresh.");
			}
			catch (Exception error)
			{
				Say("Your Steam saves couldn't be copied (" + error.Message + "): SYNC STEAM SAVES on the modded game's slots screen can do it later.");
			}
		}

		internal void Uninstall()
		{
			string workspace = Path.GetFullPath(plan.Workspace);
			plan.Workspace = workspace;
			if (!Installed(workspace))
			{
				throw new SetupException("There's no LoKR Moddable install in " + workspace + ".");
			}
			OpenLog();
			try
			{
				Record record = Record.Read(workspace) ?? new Record();
				Say("Uninstalling LoKR Moddable from " + workspace);
				ui.Progress("Getting what the builder needs", 0, 3);
				List<string> fetched = new List<string>();
				string python = FindPython(FetchList.Load(plan.Fetches), fetched);
				if (!File.Exists(Path.Combine(Unpacked, "builder", "lokr-game.py")))
				{
					Payload.Unpack(Unpacked, Payload.Hash());
				}
				if (CopyOpen(workspace) && !ui.WaitForCopyClosed(() => CopyOpen(workspace)))
				{
					throw new SetupException("The modded game or Mod Studio is still open: close them, then uninstall again.");
				}
				ui.Progress("Removing the modded game", 1, 3);
				Builder builder = new Builder(python, Unpacked, null, Log);
				string steam = record.Steam.Length > 0 ? record.Steam : plan.Game?.Steam;
				while (true)
				{
					int code = builder.Uninstall(workspace, steam, plan.DeleteMods);
					if (code == 0)
					{
						break;
					}
					if (code != Builder.SteamRunning)
					{
						throw new SetupException("The uninstall stopped (the builder's exit " + code + "; its log: " + Path.Combine(Own, "install.log") + ").");
					}
					if (!ui.WaitForSteam("so its Play button can start your Steam game again"))
					{
						throw new SetupException("Steam stayed open: nothing was removed. Close Steam and uninstall again.");
					}
				}
				ui.Progress("Removing the installer's own files", 2, 3);
				log.Dispose();
				log = null;
				string recordPath = Path.Combine(workspace, Record.FileName);
				if (File.Exists(recordPath))
				{
					File.Delete(recordPath);
				}
				if (Platform.RemoveUninstallEntry())
				{
					ui.Say("Removed LoKR Moddable from Apps and features.");
				}
				Record.Forget();
				string self = Process.GetCurrentProcess().MainModule.FileName;
				if (Platform.IsWindows && Path.GetFullPath(self).StartsWith(Path.GetFullPath(Own) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
				{
					Platform.DeleteAfterExit(Own);
					ui.Say("The installer's own folder is removed once it closes.");
				}
				else
				{
					Patient.DeleteFolder(Own);
				}
				if (Directory.Exists(workspace) && !Directory.EnumerateFileSystemEntries(workspace).Any())
				{
					Directory.Delete(workspace);
				}
				ui.Progress("Done", 3, 3);
				string mods = Path.Combine(workspace, "game", "Mods");
				ui.Say(Directory.Exists(mods) ? "Uninstalled. Your mods stay in " + mods + "." : "Uninstalled.");
			}
			catch (SetupException error)
			{
				Log("STOPPED: " + error.Message);
				throw;
			}
			catch (Exception error)
			{
				Log("FAILED: " + error);
				throw new SetupException("The uninstall failed: " + error.Message);
			}
			finally
			{
				log?.Dispose();
				log = null;
			}
		}
	}
}
