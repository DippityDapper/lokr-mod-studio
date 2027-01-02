using System;
using System.IO;
using System.Linq;

namespace Lokr.Installer
{
	/// <summary>The LoKR Moddable installer: one double-click makes the modded game (a moddable copy of the player's Steam game, with LoKR Mod Studio) with the builder it carries, sets Steam's Play to start it, and uninstalls it again. Usage: lokr-moddable-installer [install|uninstall|status] [--out FOLDER] [--game FOLDER] [--steam FOLDER] [--play|--no-play] [--no-dev] [--no-shortcuts] [--no-steam-progress] [--delete-mods] [--yes] [--console] [--window] [--steam-wait SECONDS] [--python PATH] [--fetches FILE]; with no command (or with --window: Settings > Apps' Uninstall opens the window on its uninstall question), the window on Windows, the questions in a terminal on Linux; an update keeps the Play choice recorded unless told.</summary>
	internal static class Program
	{
		[STAThread]
		private static int Main(string[] args)
		{
			string command = args.FirstOrDefault(a => !a.StartsWith("--") && !IsValue(args, a));
			bool yes = args.Contains("--yes");
			bool window = args.Contains("--window") && !args.Contains("--console") && !yes;
			bool console = !window && (args.Contains("--console") || command != null || yes);
			if (Platform.IsWindows && console)
			{
				Platform.UseParentConsole();
			}
			string steam = Option(args, "--steam");
			Plan plan = new Plan
			{
				Game = Option(args, "--game") is string folder ? SteamGame.At(folder, steam ?? SteamGame.Find(null)?.Steam) : SteamGame.Find(steam),
				Workspace = Option(args, "--out") is string given ? Path.GetFullPath(given) : Setup.DefaultWorkspace(),
				Play = !args.Contains("--no-play"),
				Dev = !args.Contains("--no-dev"),
				Shortcuts = !args.Contains("--no-shortcuts"),
				SteamProgress = !args.Contains("--no-steam-progress"),
				DeleteMods = args.Contains("--delete-mods"),
				Python = Option(args, "--python"),
				Fetches = Option(args, "--fetches"),
			};
			Record installed = Record.Read(plan.Workspace);
			if (installed != null && !args.Contains("--no-play") && !args.Contains("--play"))
			{
				plan.Play = installed.Play != "off";
				plan.Dev = !args.Contains("--no-dev") && installed.Play != "on";
			}
#if NETFRAMEWORK
			if (!console)
			{
				return WindowUi.Run(plan, command == "uninstall");
			}
#else
			if (command == null && !yes && !Platform.InTerminal && Platform.RelaunchInTerminal(Environment.ProcessPath, args))
			{
				return 0;
			}
#endif
			return RunInConsole(command, plan, yes, int.TryParse(Option(args, "--steam-wait"), out int wait) ? wait : 600);
		}

		/// <summary>The installer in a terminal: what it finds, the questions (unless --yes), then the work.</summary>
		private static int RunInConsole(string command, Plan plan, bool yes, int wait)
		{
			Console.WriteLine("LoKR Moddable installer (" + Setup.Version + ")");
			Console.WriteLine("Your game: " + (plan.Game?.Folder ?? "not found in Steam's libraries (install it from Steam, or give its folder: --game FOLDER)"));
			bool installed = Setup.Installed(plan.Workspace);
			Console.WriteLine("The modded game: " + plan.Workspace + (installed ? " (installed)" : " (not installed yet)"));
			if (command == null)
			{
				string answer = yes ? "" : Ask(installed ? "Update it (U), uninstall it (R) or quit (Q)? [U] " : "Install it (I) or quit (Q)? [I] ").ToUpperInvariant();
				command = answer == "Q" ? "quit" : answer == "R" && installed ? "uninstall" : "install";
			}
			if (command == "quit")
			{
				return 0;
			}
			if (command == "status")
			{
				Record record = Record.Read(plan.Workspace);
				if (record != null)
				{
					Console.WriteLine("Installed " + record.Installed + " (" + record.Version + "); Steam's Play: " + record.Play);
				}
				return 0;
			}
			ConsoleUi ui = new ConsoleUi(yes, wait);
			try
			{
				if (command == "install")
				{
					if (!yes)
					{
						string folder = Ask("Put the modded game in [" + plan.Workspace + "]: ");
						if (folder.Length > 0)
						{
							plan.Workspace = Path.GetFullPath(folder);
						}
						string play = Ask("Set Steam's Play button to start the modded game, in developer mode so LoKR Mod Studio connects to it? " + (plan.Play ? "[Y/n] " : "[y/N] "));
						plan.Play = play.Length == 0 ? plan.Play : play.StartsWith("y", StringComparison.OrdinalIgnoreCase);
						if (plan.SteamProgress && Setup.CopyHasNoSaves(plan.Game))
						{
							string progress = Ask("Copy your Steam saves into the modded game (your Steam saves aren't changed)? [Y/n] ");
							plan.SteamProgress = progress.Length == 0 || progress.StartsWith("y", StringComparison.OrdinalIgnoreCase);
						}
					}
					new Setup(ui, plan).Install();
					return 0;
				}
				if (command == "uninstall")
				{
					if (!yes && !Ask("Uninstall LoKR Moddable from " + plan.Workspace + "? Steam's Play starts your Steam game again; the modded game, its shortcuts and the installer's files are removed; your mods are kept. [y/N] ").StartsWith("y", StringComparison.OrdinalIgnoreCase))
					{
						return 1;
					}
					new Setup(ui, plan).Uninstall();
					return 0;
				}
				Console.WriteLine("Unknown command " + command + " (install, uninstall or status).");
				return 2;
			}
			catch (SetupException error)
			{
				Console.WriteLine(error.Message);
				return 1;
			}
		}

		private static string Ask(string question)
		{
			Console.Write(question);
			return (Console.ReadLine() ?? "").Trim();
		}

		private static string Option(string[] args, string name)
		{
			int index = Array.IndexOf(args, name);
			return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
		}

		/// <summary>Whether an argument is an option's value (the word after --out and the others taking one).</summary>
		private static bool IsValue(string[] args, string word)
		{
			int index = Array.IndexOf(args, word);
			return index > 0 && new[] { "--out", "--game", "--steam", "--python", "--fetches", "--steam-wait" }.Contains(args[index - 1]);
		}
	}
}
