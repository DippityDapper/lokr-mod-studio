using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Services.UserReports;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What a Mod Studio bug report holds besides its summary and Mod Studio's logs (always in): the Report a bug dialog's ticks, the modder's words and how to reach them.</summary>
	public sealed class StudioReportChoice
	{
		/// <summary>The game link's log: connections, requests, answers and the game's events (ticked at first).</summary>
		public bool linkLog = true;

		/// <summary>The mods in the mods folder, by id, version and name (ticked at first).</summary>
		public bool modList = true;

		/// <summary>A picture of Mod Studio without the dialog (ticked at first).</summary>
		public bool screenshot = true;

		/// <summary>The open mod's own files, within BugReport.ModFilesCap (not ticked at first).</summary>
		public bool modFiles;

		/// <summary>What happened, in the modder's words (at the top of the summary).</summary>
		public string description = "";

		/// <summary>How to reach them (a Discord name or an email), sent only as the upload's field.</summary>
		public string contact = "";

		/// <summary>A copy, to keep as it was when a report was made.</summary>
		public StudioReportChoice Copy()
		{
			return (StudioReportChoice)MemberwiseClone();
		}
	}

	/// <summary>Where Mod Studio was when Report a bug was opened: the screen (its kind and title), the dialog over it, the open mod (its folder, id and name), and the character and ability open, when any.</summary>
	public sealed class StudioReportPlace
	{
		/// <summary>The kind of screen shown (its class's name), or null.</summary>
		public string screen;

		/// <summary>The screen's title as the bar says it.</summary>
		public string title;

		/// <summary>The kind of dialog shown over it when Report a bug was opened, or null.</summary>
		public string dialog;

		/// <summary>The open mod's folder (full path), or null.</summary>
		public string modRoot;

		/// <summary>The open mod's id, or null.</summary>
		public string modId;

		/// <summary>The open mod's name.</summary>
		public string modName;

		/// <summary>The open mod's version.</summary>
		public string modVersion;

		/// <summary>The character open (on the workbench, its hero page or timing, or the one the ability screen was opened from), or null.</summary>
		public string character;

		/// <summary>The ability open on the ability screen, or null.</summary>
		public string ability;

		/// <summary>Whether a mod is open, whose own files a report can take.</summary>
		public bool HasMod => !string.IsNullOrEmpty(modRoot) && !string.IsNullOrEmpty(modId) && Directory.Exists(modRoot);

		/// <summary>Where a program is now: its page and dialog, the page's mod (IModPage), and the character or ability its page has open.</summary>
		public static StudioReportPlace Of(StudioApp app)
		{
			StudioReportPlace place = new StudioReportPlace();
			if (app == null)
			{
				return place;
			}
			StudioPage page = app.Page;
			place.dialog = app.Dialog?.GetType().Name;
			if (page == null)
			{
				return place;
			}
			place.screen = page.GetType().Name;
			place.title = Safely(() => page.Title);
			place.modRoot = page is IModPage modPage ? Safely(() => modPage.ModRoot) : null;
			place.character = Safely(() => CharacterOf(page));
			place.ability = Safely(() => (page as AbilitySentenceScreen)?.Editor?.Draft?.Id);
			StudioMod mod = place.modRoot != null ? Safely(() => StudioMods.Read(place.modRoot)) : null;
			if (mod != null)
			{
				place.modId = mod.Id;
				place.modName = mod.Name;
				place.modVersion = mod.Version;
			}
			return place;
		}

		private static string CharacterOf(StudioPage page)
		{
			switch (page)
			{
				case WorkbenchPage workbench:
					return workbench.Session?.Draft?.Id;
				case HeroPage hero:
					return hero.Session?.Draft?.Id;
				case AnimationDetailsPage details:
					return details.Session?.Draft?.Id;
				case AbilitySentenceScreen ability:
					return ability.Character?.Draft?.Id;
				default:
					return null;
			}
		}

		private static T Safely<T>(Func<T> read) where T : class
		{
			try
			{
				return read();
			}
			catch (Exception)
			{
				return null;
			}
		}
	}

	/// <summary>Mod Studio's bug report (sent as kind studio): the game's BugReport zip (summary.txt first, the home folder shown as ~, the last BugReport.Kept kept in Mod Studio's own reports folder) holding a summary of Mod Studio's version, the platform, the language, the game it is linked to, where it was, its recent events, its settings (secrets hidden) and what was left out, then Mod Studio's logs (this session's and the one before), the game link's log, the mods list, a picture of Mod Studio and the open mod's own files as the ticks say; its upload's fields (the version line LoKR Mod Studio and its version, kind studio) and user agent; and where it may go: never from a test run, a picture run (-capture...) or any batch run, unless to a loopback override.</summary>
	public static class StudioReport
	{
		/// <summary>The folder under Mod Studio's settings folder that holds its reports.</summary>
		public const string FolderName = "reports";

		/// <summary>The game link's log's name in the zip.</summary>
		public const string LinkLogName = "link.log";

		/// <summary>The picture's name in the zip.</summary>
		public const string ScreenshotName = "screenshot.png";

		/// <summary>How many of the program's recent events the summary lists.</summary>
		public const int RecentShown = 20;

		/// <summary>The longest a setting's value is in the summary before it is cut.</summary>
		public const int MostSettingChars = 300;

		/// <summary>What the summary writes in place of a secret setting's value.</summary>
		public const string Hidden = "(hidden)";

		private static readonly Regex SecretName = new Regex("(token|secret|password|passwd|apikey|api_key|auth|cookie|credential|session)", RegexOptions.IgnoreCase);

		/// <summary>The folder reports are written to: Mod Studio's settings folder's reports/ (Application.persistentDataPath) unless set (tests and picture runs); null for the default again.</summary>
		public static string Folder
		{
			get
			{
				return folder ?? Path.Combine(Application.persistentDataPath, FolderName);
			}
			set
			{
				folder = value;
			}
		}

		private static string folder;

		/// <summary>Mod Studio's log of this session as the report takes it: Unity's player log (Application.consoleLogPath; none in the editor) unless set (tests); null for the default again.</summary>
		public static string LogPath
		{
			get
			{
				return logPath ?? (Application.isEditor ? null : Application.consoleLogPath);
			}
			set
			{
				logPath = value;
			}
		}

		private static string logPath;

		/// <summary>The log of the session before this one, beside it: its name with -prev (as Unity keeps it), or null.</summary>
		public static string PreviousLogPath(string log)
		{
			if (string.IsNullOrEmpty(log))
			{
				return null;
			}
			return Path.Combine(Path.GetDirectoryName(log) ?? "", Path.GetFileNameWithoutExtension(log) + "-prev" + Path.GetExtension(log));
		}

		/// <summary>The version line an upload sends as its game field: the program's name and version.</summary>
		public static string VersionLine => StudioApp.ProgramName + " " + Application.version;

		/// <summary>The user agent its uploads name: Mod Studio, its version, Unity's version and the platform.</summary>
		public static string UserAgent => "LoKR-Mod-Studio/" + Application.version + " (Unity " + Application.unityVersion + "; " + Application.platform + ")";

		/// <summary>The fields of an upload from Mod Studio: the description and contact trimmed, the version line (at most BugReportUpload.MaxGame characters), the kind studio.</summary>
		public static BugReportUpload.Fields FieldsOf(string description, string contact)
		{
			string version = VersionLine;
			return new BugReportUpload.Fields
			{
				description = (description ?? "").Trim(),
				contact = (contact ?? "").Trim(),
				game = version.Length > BugReportUpload.MaxGame ? version.Substring(0, BugReportUpload.MaxGame) : version,
				kind = BugReportUpload.StudioKind
			};
		}

		/// <summary>Whether a run of Mod Studio is one that never sends without a loopback override: the game's test runs (the editor, tests, a batch-mode or smoke-test player) and any of Mod Studio's picture runs (an argument starting -capture).</summary>
		public static bool IsTestRun(string[] arguments, bool editor, bool batch)
		{
			return BugReportUpload.IsTestRun(arguments, editor, batch) || arguments.Any(a => a != null && a.StartsWith(StudioCapture.Option, StringComparison.Ordinal));
		}

		/// <summary>Whether this run is a test or picture run (IsTestRun of its command line).</summary>
		public static bool TestRun => IsTestRun(Environment.GetCommandLineArgs(), Application.isEditor, Application.isBatchMode);

		/// <summary>Where this run's reports go, or null with why (BugReportUpload.Resolve, with this run's test-run rule: IsTestRun).</summary>
		public static string Address(out BugReportUpload.Refusal why)
		{
			return BugReportUpload.Resolve(Environment.GetCommandLineArgs(), Environment.GetEnvironmentVariable(BugReportUpload.AddressVariable), BugReportUpload.TestAddress, TestRun, out why);
		}

		/// <summary>The server's name Send would put a report on: the address this run resolves to, else the real one's.</summary>
		public static string Host
		{
			get
			{
				string address = Address(out BugReportUpload.Refusal _) ?? BugReportUpload.Address;
				return Uri.TryCreate(address, UriKind.Absolute, out Uri uri) ? uri.Host : address;
			}
		}

		/// <summary>The report, as a choice says, of Mod Studio at a place, linked by a link (or none), with the picture taken when the dialog opened (or why it couldn't be): the summary's lines (Summary), Mod Studio's logs, the game link's log, the mods list and the picture as ticked, each part left out named. The open mod's own files are added after, off the main thread (AddModFiles).</summary>
		public static BugReport Make(StudioReportChoice choice, StudioReportPlace place, GameLink link, byte[] screenshot, string screenshotProblem)
		{
			BugReport report = new BugReport();
			report.Description = string.IsNullOrWhiteSpace(choice.description) ? null : choice.description.Trim();
			Summary(report, place ?? new StudioReportPlace(), link);
			AddLogs(report);
			if (choice.linkLog)
			{
				if (link != null)
				{
					report.AddText(LinkLogName, link.Log.Text(), "the game link's log: connections, requests and answers, the game's events");
				}
				else
				{
					report.Note("game link's log: none (no link)");
				}
			}
			else
			{
				report.Note("game link's log: left out (not ticked)");
			}
			if (choice.modList)
			{
				AddMods(report, StudioSettings.ModsFolder);
			}
			else
			{
				report.Note("mods: left out (not ticked)");
			}
			if (!choice.screenshot)
			{
				report.Note("screenshot: left out (not ticked)");
			}
			else if (screenshot != null)
			{
				report.AddBytes(ScreenshotName, screenshot, "Mod Studio as it was when Report a bug was opened, without the dialog");
			}
			else
			{
				report.Note(ScreenshotName + ": couldn't be made (" + (screenshotProblem ?? "no graphics") + ")");
			}
			if (!choice.modFiles)
			{
				report.Note("open mod's own files: left out (not ticked)");
			}
			else if (place == null || !place.HasMod)
			{
				report.Note("open mod's own files: none (no mod open)");
			}
			return report;
		}

		/// <summary>Adds the open mod's own files, when ticked and a mod is open (BugReport.AddModFiles: under mods/&lt;id&gt;/, hidden folders left out, none over BugReport.ModFileMax, at most BugReport.ModFilesCap, the others named in the summary). Reads only the disk, so it can run off the main thread.</summary>
		public static void AddModFiles(BugReport report, StudioReportChoice choice, StudioReportPlace place)
		{
			if (choice.modFiles && place != null && place.HasMod)
			{
				report.AddModFiles(new[] { (place.modId, place.modRoot) });
			}
		}

		/// <summary>The summary's own lines: Mod Studio and the platform, the language, the command line, the game link, where it was, its recent events and its settings.</summary>
		public static void Summary(BugReport report, StudioReportPlace place, GameLink link)
		{
			report.Note("studio: " + StudioApp.ProgramName + " " + Application.version + ", Unity " + Application.unityVersion + " (sent as kind " + BugReportUpload.StudioKind + ")");
			report.Note("platform: " + Application.platform + ", " + SystemInfo.operatingSystem + ", " + SystemInfo.processorType + ", " + SystemInfo.systemMemorySize + " MB, " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ", " + SystemInfo.graphicsMemorySize + " MB), screen " + Screen.width + "x" + Screen.height + " " + Screen.fullScreenMode);
			report.Note("language: " + (StudioText.Current?.Code ?? "?") + " (system " + Application.systemLanguage + ")");
			report.Note("command line: " + Environment.CommandLine);
			report.Note("game link: " + LinkLine(link));
			report.Note("screen: " + (place.screen == null ? "none" : place.screen + (string.IsNullOrEmpty(place.title) ? "" : " \"" + place.title + "\"")));
			if (place.dialog != null)
			{
				report.Note("dialog: " + place.dialog + " (shown when Report a bug was opened)");
			}
			if (place.modRoot != null)
			{
				report.Note("mod: " + (place.modId ?? "?") + " " + (place.modVersion ?? "") + " \"" + (place.modName ?? "") + "\" (" + place.modRoot + ")");
			}
			if (place.character != null)
			{
				report.Note("character: " + place.character);
			}
			if (place.ability != null)
			{
				report.Note("ability: " + place.ability);
			}
			List<StudioEvent> recent = StudioEvents.Recent.Skip(Math.Max(0, StudioEvents.Recent.Count - RecentShown)).ToList();
			report.Note("recent: " + (recent.Count == 0 ? "nothing" : recent.Count + " events, oldest first"));
			foreach (StudioEvent happened in recent)
			{
				report.Note("  " + happened);
			}
			string settings = StudioSettings.Path;
			List<string> lines = SettingsLines(settings);
			report.Note("settings: " + settings + (File.Exists(settings) ? "" : " (none saved)"));
			foreach (string line in lines)
			{
				report.Note("  " + line);
			}
		}

		/// <summary>The game link in a line: its port, and whether a game is connected (which game, its version and content API, where it is, the mods folder it reads), being reached, or not answering.</summary>
		public static string LinkLine(GameLink link)
		{
			if (link == null)
			{
				return "none";
			}
			string port = "127.0.0.1:" + link.Port.ToString(CultureInfo.InvariantCulture);
			if (!link.Running)
			{
				return "not started (" + port + ")";
			}
			switch (link.Status)
			{
				case LinkStatus.Connected:
					GameState state = link.State;
					return "connected on " + port + " to the " + (state.Game ?? "unknown") + " game " + (state.Version ?? "") + (string.IsNullOrEmpty(state.ContentApi) ? "" : ", content API " + state.ContentApi) + ", at " + (state.Place ?? "?") + (state.Encounter != null ? " (" + state.Encounter + ")" : "") + ", reading mods from " + (state.ModsFolder ?? "(not told)");
				case LinkStatus.Connecting:
					return "a game answered on " + port + ", its hello not answered yet";
				default:
					return "no game connected (" + port + ")";
			}
		}

		/// <summary>The settings in a file, one "name: value" line each (the value as JSON, cut past MostSettingChars), a secret's value (a name with token, secret, password, key, auth, cookie, credential or session in it) written Hidden; none when the file is missing or unreadable (said in a line).</summary>
		public static List<string> SettingsLines(string path)
		{
			List<string> lines = new List<string>();
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
			{
				return lines;
			}
			JSONNode settings;
			try
			{
				settings = JSONNode.Parse(File.ReadAllText(path));
			}
			catch (Exception exception)
			{
				lines.Add("(couldn't be read: " + exception.Message + ")");
				return lines;
			}
			if (settings == null || !settings.IsObject)
			{
				lines.Add("(not a JSON object)");
				return lines;
			}
			foreach (KeyValuePair<string, JSONNode> setting in settings.Linq)
			{
				lines.Add(setting.Key + ": " + (Secret(setting.Key) ? Hidden : Cut(Hide(setting.Value).ToString())));
			}
			return lines;
		}

		/// <summary>Whether a setting's name says it holds a secret.</summary>
		public static bool Secret(string name)
		{
			return !string.IsNullOrEmpty(name) && (SecretName.IsMatch(name) || name.EndsWith("Key", StringComparison.Ordinal) || name.EndsWith("_key", StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>A setting's value with every secret inside it (an object's field of a secret's name, at any depth) written Hidden.</summary>
		private static JSONNode Hide(JSONNode value)
		{
			if (value == null || !(value.IsObject || value.IsArray))
			{
				return value;
			}
			JSONNode copy = JSONNode.Parse(value.ToString());
			if (copy.IsObject)
			{
				foreach (string name in copy.Linq.Select(f => f.Key).ToList())
				{
					copy[name] = Secret(name) ? (JSONNode)Hidden : Hide(copy[name]);
				}
			}
			else
			{
				for (int i = 0; i < copy.Count; i++)
				{
					copy[i] = Hide(copy[i]);
				}
			}
			return copy;
		}

		private static string Cut(string text)
		{
			return text.Length > MostSettingChars ? text.Substring(0, MostSettingChars) + "…" : text;
		}

		/// <summary>Adds Mod Studio's logs: this session's (LogPath) and the one before (PreviousLogPath), or says there is none (the editor's tests have none).</summary>
		private static void AddLogs(BugReport report)
		{
			string log = LogPath;
			if (string.IsNullOrEmpty(log) || !File.Exists(log))
			{
				report.Note("Mod Studio's log: none" + (string.IsNullOrEmpty(log) ? "" : " at " + log));
				return;
			}
			report.AddFile("logs/" + Path.GetFileName(log), log, "Mod Studio's log of this session");
			string before = PreviousLogPath(log);
			if (!report.AddFile("logs/" + Path.GetFileName(before), before, "Mod Studio's log of the session before"))
			{
				report.Note("Mod Studio's log of the session before: none");
			}
		}

		/// <summary>Adds the mods list: the mods folder and each mod in it by id, version and name, switched off or with a problem when so.</summary>
		private static void AddMods(BugReport report, string modsFolder)
		{
			if (string.IsNullOrEmpty(modsFolder))
			{
				report.Note("mods: no mods folder picked");
				return;
			}
			List<StudioMod> mods = StudioMods.In(modsFolder);
			report.Note("mods: " + mods.Count + " in " + modsFolder + (Directory.Exists(modsFolder) ? "" : " (missing)"));
			foreach (StudioMod mod in mods)
			{
				report.Note("  " + mod.Id + " " + (string.IsNullOrEmpty(mod.Version) ? "(no version)" : mod.Version) + " \"" + mod.Name + "\"" + (mod.Enabled ? "" : ", switched off") + (string.IsNullOrEmpty(mod.Problem) ? "" : ", problem: " + mod.Problem));
			}
		}
	}
}
