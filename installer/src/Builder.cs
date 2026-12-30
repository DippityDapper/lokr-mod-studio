using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Lokr.Installer
{
	/// <summary>Running the carried builder (builder/lokr-game.py) with the installer's Python and .NET runtime: the build with its steps shown as they go, Steam's launch option, and its uninstall; everything it prints goes to the installer's log too.</summary>
	internal sealed class Builder
	{
		/// <summary>The builder's exit code when Steam runs and must be closed first (it writes its settings back when it quits).</summary>
		internal const int SteamRunning = 3;

		/// <summary>The builder's steps, as the player reads them.</summary>
		internal static readonly Dictionary<string, string> StepTitles = new Dictionary<string, string>
		{
			["check"] = "Checking your game and the tools",
			["rip"] = "Reading your game's files (AssetRipper)",
			["place"] = "Placing the builder's own files",
			["apply-rip"] = "Rebuilding the game's code",
			["convert"] = "Converting the game's content",
			["apply"] = "Rebuilding the game's content",
			["roslyn"] = "The compiler for mods' C#",
			["patcher"] = "The builder's data tool",
			["compile"] = "Compiling the game's code",
			["kv"] = "Converting abilities, units and text",
			["apply-kv"] = "Rebuilding the rest of the content",
			["copy"] = "Making the modded copy of your game",
			["content"] = "Writing the content into the copy",
			["generate"] = "Making the units' animation timelines",
			["patches"] = "Applying the data patches",
			["identity"] = "Naming the copy (its own saves)",
			["studio"] = "Putting LoKR Mod Studio in",
			["smoke"] = "Testing the copy with a quick fight",
			["launch"] = "Launchers and shortcuts",
			["tidy"] = "Tidying up",
		};

		private readonly string python;

		private readonly string payload;

		private readonly string dotnet;

		private readonly Action<string> log;

		/// <summary>A builder in an unpacked payload, run by python, with the .NET runtime in dotnet (or none), its lines to log.</summary>
		internal Builder(string python, string payload, string dotnet, Action<string> log)
		{
			this.python = python;
			this.payload = payload;
			this.dotnet = dotnet;
			this.log = log;
		}

		/// <summary>The builder's script.</summary>
		internal string Script => Path.Combine(payload, "builder", "lokr-game.py");

		/// <summary>Whether the payload is a local test build (the reconstruction's sources instead of the recipe).</summary>
		internal bool FromSources => !File.Exists(Path.Combine(payload, "recipe", "reconstruction.recipe.gz"));

		/// <summary>The build's arguments: the workspace, the game and the Steam folder it was found through, the prebuilt tools and their Roslyn, the sources of a local test build, developer mode for the launch option it shows, no shortcuts when asked.</summary>
		internal List<string> BuildArguments(string workspace, string game, string steam, bool dev, bool shortcuts)
		{
			string tools = Path.Combine(payload, "tools");
			List<string> args = new List<string> { Script, "--out", workspace, "--game", game, "--tools", tools, "--roslyn-from", Path.Combine(tools, "csc") };
			if (steam != null)
			{
				args.AddRange(new[] { "--steam", steam });
			}
			if (FromSources)
			{
				args.AddRange(new[] { "--sources", Path.Combine(payload, "project") });
			}
			if (dev)
			{
				args.Add("--dev");
			}
			if (!shortcuts)
			{
				args.Add("--no-shortcuts");
			}
			return args;
		}

		/// <summary>Builds (or updates) the copy; step (name, index, count) as each starts; the builder's exit code.</summary>
		internal int Build(string workspace, string game, string steam, bool dev, bool shortcuts, Action<string, int, int> step)
		{
			List<string> todo = new List<string>();
			return Run(BuildArguments(workspace, game, steam, dev, shortcuts), line =>
			{
				if (line.StartsWith("STEPS "))
				{
					todo = line.Substring(6).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
				}
				else if (line.StartsWith("== "))
				{
					string name = line.Substring(3).Trim();
					step(name, Math.Max(0, todo.IndexOf(name)), Math.Max(todo.Count, 1));
				}
			});
		}

		/// <summary>The builder's exit code when the game has another launch option, which --replace replaces (kept, and put back when ours is removed).</summary>
		internal const int OtherOption = 4;

		/// <summary>Sets (on, in developer mode with dev, replacing another launch option with replace) or removes (off) Steam's launch option for the workspace's copy; the builder's exit code (SteamRunning when Steam must be closed first, OtherOption with that option in other).</summary>
		internal int SteamLaunch(string action, string workspace, string steam, bool dev, bool replace, out string other)
		{
			List<string> args = new List<string> { Script, "steam-launch", action, "--out", workspace };
			if (steam != null)
			{
				args.AddRange(new[] { "--steam", steam });
			}
			if (dev)
			{
				args.Add("--dev");
			}
			if (replace)
			{
				args.Add("--replace");
			}
			string found = null;
			int code = Run(args, line =>
			{
				int start = line.IndexOf("another launch option (", StringComparison.Ordinal);
				int end = line.LastIndexOf("): not changed", StringComparison.Ordinal);
				if (start >= 0 && end > start)
				{
					found = line.Substring(start + "another launch option (".Length, end - start - "another launch option (".Length);
				}
			});
			other = found;
			return code;
		}

		/// <summary>The builder's uninstall (Play put back, shortcuts and the workspace's files removed, the mods kept unless deleteMods); its exit code (SteamRunning when Steam must be closed first).</summary>
		internal int Uninstall(string workspace, string steam, bool deleteMods)
		{
			List<string> args = new List<string> { Script, "uninstall", "--out", workspace, "--yes" };
			if (steam != null)
			{
				args.AddRange(new[] { "--steam", steam });
			}
			if (deleteMods)
			{
				args.Add("--delete-mods");
			}
			return Run(args, null);
		}

		/// <summary>The builder's process while one runs (any instance), so closing the installer's window can stop it.</summary>
		private static Process running;

		/// <summary>Stops the builder's process and everything it started (Windows: taskkill /T), if one runs; whether one did.</summary>
		internal static bool StopRunning()
		{
			Process process = running;
			if (process == null || process.HasExited)
			{
				return false;
			}
			if (Platform.IsWindows)
			{
				Platform.Start("taskkill.exe", "/PID " + process.Id + " /T /F", null, true);
			}
			else
			{
				process.Kill();
			}
			return true;
		}

		/// <summary>Runs the builder's Python with args, each line it prints to the log and to seen; its exit code.</summary>
		internal int Run(List<string> args, Action<string> seen)
		{
			ProcessStartInfo start = new ProcessStartInfo(python, string.Join(" ", args.Select(QuoteArgument)))
			{
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true,
				WorkingDirectory = payload,
				StandardOutputEncoding = Encoding.UTF8,
				StandardErrorEncoding = Encoding.UTF8,
			};
			start.EnvironmentVariables["PYTHONUTF8"] = "1";
			start.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
			start.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
			start.EnvironmentVariables["PYTHONDONTWRITEBYTECODE"] = "1";
			if (dotnet != null)
			{
				string path = start.EnvironmentVariables["PATH"] ?? "";
				start.EnvironmentVariables["PATH"] = dotnet + Path.PathSeparator + path;
				start.EnvironmentVariables["DOTNET_ROOT"] = dotnet;
				start.EnvironmentVariables["DOTNET_MULTILEVEL_LOOKUP"] = "0";
				start.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
				start.EnvironmentVariables["DOTNET_NOLOGO"] = "1";
			}
			using (Process process = Process.Start(start))
			{
				running = process;
				object gate = new object();
				Thread errors = new Thread(() =>
				{
					string line;
					while ((line = process.StandardError.ReadLine()) != null)
					{
						lock (gate)
						{
							log(line);
						}
					}
				}) { IsBackground = true };
				errors.Start();
				string output;
				while ((output = process.StandardOutput.ReadLine()) != null)
				{
					lock (gate)
					{
						log(output);
						seen?.Invoke(output);
					}
				}
				errors.Join();
				process.WaitForExit();
				running = null;
				return process.ExitCode;
			}
		}

		/// <summary>One argument quoted for a Windows command line (CommandLineToArgvW's rules, which .NET on Linux follows too).</summary>
		internal static string QuoteArgument(string argument)
		{
			if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
			{
				return argument;
			}
			StringBuilder quoted = new StringBuilder("\"");
			int slashes = 0;
			foreach (char c in argument)
			{
				if (c == '\\')
				{
					slashes++;
					continue;
				}
				quoted.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
				slashes = 0;
				quoted.Append(c);
			}
			quoted.Append('\\', slashes * 2);
			return quoted.Append('"').ToString();
		}
	}
}
