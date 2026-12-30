using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Ironhide.Legends.Services.UserReports;
using Ironhide.Legends.Utils;
using Lokr.Studio.Art;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Mod Studio's Report a bug (sent as kind studio), with the game's dialog's behaviour: opened (from Settings, or with an error's words from where Mod Studio shows its own failure), it takes a picture of Mod Studio without its dialog and notes where it was, then shows the dialog (BugReportDialog). Send writes the report as the ticks say (StudioReport, written off the main thread to Mod Studio's reports folder) and sends it (BugReportUpload, with Mod Studio's fields and user agent) with its progress and a Cancel, then says "Sent, report id" or why not in plain words, and where the zip is; Save only writes it and says where; Look at it first writes it and shows its folder. The words and ticks are kept for the session until a report is sent; closing the dialog lets a send go on, and opening it again shows how it is going.</summary>
	public static class StudioBugReport
	{
		/// <summary>Where a report is.</summary>
		public enum Phase
		{
			Editing,
			Making,
			Sending,
			Sent
		}

		/// <summary>What a report is made for.</summary>
		public enum Mode
		{
			Send,
			Save,
			Look
		}

		private static StudioReportChoice draft = new StudioReportChoice();

		private static byte[] screenshot;

		private static string screenshotProblem;

		private static StudioReportPlace place = new StudioReportPlace();

		private static bool cancelling;

		/// <summary>Where the report is now.</summary>
		public static Phase State { get; private set; } = Phase.Editing;

		/// <summary>Whether a report is being made, written or sent.</summary>
		public static bool Busy => State == Phase.Making || State == Phase.Sending;

		/// <summary>The words and ticks as they stand (the dialog changes them as they are edited; kept for the session until a report is sent).</summary>
		public static StudioReportChoice Draft => draft;

		/// <summary>Where Mod Studio was when the dialog last opened.</summary>
		public static StudioReportPlace Place => place;

		/// <summary>Whether the picture taken when the dialog last opened is there (none without graphics).</summary>
		public static bool HasScreenshot => screenshot != null;

		/// <summary>What the status line says: the report's progress, or how it ended, where it is saved and what was left out (StatusMain, StatusSaved and StatusNote, a line each).</summary>
		public static string Status => string.Join("\n", new[] { StatusMain, StatusSaved, StatusNote }.Where(line => !string.IsNullOrEmpty(line)));

		/// <summary>The status line's first part: the report's progress, or how it ended.</summary>
		public static string StatusMain { get; private set; } = "";

		/// <summary>Where the report written is saved, once it is, or "".</summary>
		public static string StatusSaved { get; private set; } = "";

		/// <summary>A note on what was left out of the report (the mod's files too big), or "".</summary>
		public static string StatusNote { get; private set; } = "";

		/// <summary>Whether the status line tells of a problem.</summary>
		public static bool StatusIsProblem { get; private set; }

		/// <summary>The id the server gave the report last sent, while its dialog shows it (until the dialog opens again).</summary>
		public static string SentId { get; private set; }

		/// <summary>The last report written this session, or null.</summary>
		public static string LastReport { get; private set; }

		/// <summary>Why the last report couldn't be written, or null.</summary>
		public static string LastProblem { get; private set; }

		/// <summary>How the last send ended, or null before any.</summary>
		public static BugReportUpload.Answer LastAnswer { get; private set; }

		/// <summary>The folder Look at it first or Show the folder last showed (in a test or picture run, the one it would have shown: those never open one).</summary>
		public static string LastOpened { get; private set; }

		/// <summary>Raised when the state, the status or the draft changed, for the dialog shown to follow.</summary>
		public static event Action Changed;

		/// <summary>Forgets the report's state, the words, the ticks and the picture (tests).</summary>
		public static void Forget()
		{
			draft = new StudioReportChoice();
			screenshot = null;
			screenshotProblem = null;
			place = new StudioReportPlace();
			State = Phase.Editing;
			StatusMain = "";
			StatusSaved = "";
			StatusNote = "";
			StatusIsProblem = false;
			SentId = null;
			LastReport = null;
			LastProblem = null;
			LastAnswer = null;
			LastOpened = null;
			cancelling = false;
			Running = null;
		}

		/// <summary>Opens the Report a bug dialog over the program (in place of any dialog shown): unless a report is still being made or sent, Mod Studio is pictured without its dialog and where it is noted, a report sent last time is cleared away, and happened (an error's words, when opened from one) is put in What happened (after the modder's own words when there are some).</summary>
		public static void Open(StudioApp app, string happened = null)
		{
			if (app == null)
			{
				return;
			}
			if (!Busy)
			{
				TakePicture(app);
				place = StudioReportPlace.Of(app);
				if (State == Phase.Sent)
				{
					draft = new StudioReportChoice();
					State = Phase.Editing;
					StatusMain = "";
					StatusSaved = "";
					StatusNote = "";
					StatusIsProblem = false;
					SentId = null;
				}
				if (!string.IsNullOrWhiteSpace(happened))
				{
					string own = (draft.description ?? "").Trim();
					draft.description = own.Length == 0 ? happened.Trim() : own.Contains(happened.Trim()) ? own : own + "\n\n" + happened.Trim();
					if (draft.description.Length > BugReportUpload.MaxDescription)
					{
						draft.description = draft.description.Substring(0, BugReportUpload.MaxDescription);
					}
				}
				if (!place.HasMod)
				{
					draft.modFiles = false;
				}
			}
			app.ShowDialog(new BugReportDialog());
		}

		/// <summary>The picture of Mod Studio a report takes when opened from where it is: the window as shown, without the dialog layer (where a Settings dialog may be), at the screen's size, no wider than 1920 (ScreenImage, which works in a batch-mode player too; none outside Play mode, where it can't clean up after itself); kept for the report, with why it couldn't be made when it couldn't.</summary>
		public static void TakePicture(StudioApp app)
		{
			screenshot = null;
			screenshotProblem = null;
			if (!Application.isPlaying)
			{
				screenshotProblem = "not taken outside Play mode";
				return;
			}
			RectTransform dialogs = app != null ? app.DialogLayer : null;
			bool shown = dialogs != null && dialogs.gameObject.activeSelf;
			try
			{
				if (shown)
				{
					dialogs.gameObject.SetActive(false);
				}
				int width = Screen.width > 0 ? Screen.width : (int)Ui.Reference.x;
				int height = Screen.height > 0 ? Screen.height : (int)Ui.Reference.y;
				if (width > 1920)
				{
					height = height * 1920 / width;
					width = 1920;
				}
				screenshot = ScreenImage.Png(width, height);
				if (screenshot == null)
				{
					screenshotProblem = "no graphics device";
				}
			}
			catch (Exception exception)
			{
				screenshotProblem = exception.Message;
			}
			finally
			{
				if (shown)
				{
					dialogs.gameObject.SetActive(true);
				}
			}
		}

		/// <summary>Uses this picture in the report from now on (tests and picture runs; null for none, with why).</summary>
		public static void UsePicture(byte[] png, string problem = null)
		{
			screenshot = png;
			screenshotProblem = png == null ? problem ?? "no graphics device" : null;
		}

		/// <summary>Notes where Mod Studio is from a place told (tests).</summary>
		public static void UsePlace(StudioReportPlace told)
		{
			place = told ?? new StudioReportPlace();
		}

		/// <summary>Says something in the status line (a problem in the warm colour), with where the report is saved and a note on what was left out when there are, and tells the dialog.</summary>
		public static void Tell(string words, bool problem, string saved = "", string note = "")
		{
			StatusMain = words ?? "";
			StatusSaved = saved ?? "";
			StatusNote = note ?? "";
			StatusIsProblem = problem;
			Raise();
		}

		/// <summary>The draft changed: tells the dialog.</summary>
		public static void Edited()
		{
			Raise();
		}

		/// <summary>Send: the report as the ticks say, written, then sent; refused at once without words in What happened.</summary>
		public static void Send(StudioApp app)
		{
			Start(app, Mode.Send);
		}

		/// <summary>Save only: the report written to the reports folder, and where it is said.</summary>
		public static void SaveOnly(StudioApp app)
		{
			Start(app, Mode.Save);
		}

		/// <summary>Look at it first: the report written, and its folder shown.</summary>
		public static void LookFirst(StudioApp app)
		{
			Start(app, Mode.Look);
		}

		/// <summary>Cancel while sending: stops the send (the zip stays saved).</summary>
		public static void CancelSending()
		{
			cancelling = true;
		}

		/// <summary>Copy id once sent: the report's id on the clipboard, and said.</summary>
		public static void CopyId()
		{
			if (SentId == null)
			{
				return;
			}
			GUIUtility.systemCopyBuffer = SentId;
			Tell(StudioText.Get("report.id_copied", ("id", SentId)), false, StatusSaved, StatusNote);
		}

		/// <summary>Show the folder once a report is written: the folder holding it shown in the computer's file manager (never in a test or picture run, where it is only noted in LastOpened).</summary>
		public static void ShowFolder()
		{
			if (LastReport != null)
			{
				Reveal(LastReport);
			}
		}

		/// <summary>Starts making a report for a mode on the program (its coroutine), unless one is being made or sent.</summary>
		private static void Start(StudioApp app, Mode mode)
		{
			if (Busy || app == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				app.StartCoroutine(Run(app, mode));
				return;
			}
			IEnumerator run = Run(app, mode);
			Running = run.MoveNext() ? run : null;
		}

		/// <summary>Outside Play mode (tests), the report started by a button and not yet done, for the test to step on (null when none, or once done): a coroutine needs frames.</summary>
		public static IEnumerator Running { get; private set; }

		/// <summary>Makes, writes and (for Send) sends a report, as UIBugReport does in the game: refused without words for Send; the report made from the draft and the place (StudioReport.Make), the open mod's files and the zip written off the main thread; Save only and Look at it first end there (Look showing the folder); Send refuses a zip over the limit, then sends to the address this run may use (never the real one from a test or picture run: StudioReport.Address) with progress and Cancel, and says the answer in plain words with where the zip is. Yields only null, so tests can step it.</summary>
		public static IEnumerator Run(StudioApp app, Mode mode)
		{
			if (Busy)
			{
				yield break;
			}
			StudioReportChoice choice = draft.Copy();
			BugReportUpload.Fields fields = StudioReport.FieldsOf(choice.description, choice.contact);
			if (mode == Mode.Send)
			{
				string problem = BugReportUpload.Problem(fields);
				if (problem != null)
				{
					Tell(BugReportUpload.Fill(StudioReportWords.Text(problem), BugReportUpload.MaxDescription.ToString(), BugReportUpload.MaxContact.ToString()), true);
					yield break;
				}
			}
			State = Phase.Making;
			cancelling = false;
			Tell(StudioText.Get("report.making"), false);
			yield return null;
			string path = null;
			string failure = null;
			BugReport report = null;
			try
			{
				report = StudioReport.Make(choice, place, app != null ? app.Link : null, screenshot, screenshotProblem);
			}
			catch (Exception exception)
			{
				failure = exception.Message;
				Debug.LogError("STUDIO_REPORT the bug report couldn't be gathered: " + exception);
			}
			if (report != null)
			{
				string folder = StudioReport.Folder;
				BugReport made = report;
				StudioReportPlace where = place;
				Task<string> writing = Task.Run(() =>
				{
					StudioReport.AddModFiles(made, choice, where);
					return made.Write(folder);
				});
				while (!writing.IsCompleted)
				{
					yield return null;
				}
				if (writing.IsFaulted || writing.IsCanceled)
				{
					Exception exception = writing.Exception?.GetBaseException();
					failure = exception?.Message ?? "stopped";
					Debug.LogError("STUDIO_REPORT the bug report couldn't be written: " + exception);
				}
				else
				{
					path = writing.Result;
					Debug.Log("STUDIO_REPORT written: " + BugReport.HideHome(path));
				}
			}
			LastReport = path;
			LastProblem = failure;
			if (path == null)
			{
				Done(StudioText.Get("report.failed", ("why", failure ?? "")), true);
				yield break;
			}
			string saved = StudioText.Get("report.saved_at", ("path", BugReport.HideHome(path)));
			string skipped = report.SkippedModFiles.Count > 0 ? StudioText.Plural("report.mod_files_skipped", report.SkippedModFiles.Count) : "";
			if (mode != Mode.Send)
			{
				if (mode == Mode.Look)
				{
					Reveal(path);
				}
				Done(StudioText.Get("report.saved", ("path", BugReport.HideHome(path))), false, "", skipped);
				yield break;
			}
			long size = new FileInfo(path).Length;
			if (size > BugReportUpload.Limit)
			{
				Done(StudioText.Get("report.too_big", ("size", StudioReportWords.Size(size)), ("limit", StudioReportWords.Size(BugReportUpload.Limit))), true, saved, skipped);
				yield break;
			}
			BugReportUpload.Answer answer = null;
			string address = StudioReport.Address(out BugReportUpload.Refusal why);
			if (address == null)
			{
				answer = BugReportUpload.NotSent(why);
			}
			else
			{
				byte[] zip = File.ReadAllBytes(path);
				State = Phase.Sending;
				Tell(StudioText.Get("report.connecting"), false);
				IEnumerator sending = BugReportUpload.Send(address, fields, Path.GetFileName(path), zip, Progressed, () => cancelling, got => answer = got, StudioReport.UserAgent);
				while (sending.MoveNext())
				{
					yield return null;
				}
			}
			LastAnswer = answer;
			string words = StudioReportWords.Of(answer);
			if (answer.Sent)
			{
				Debug.Log("STUDIO_REPORT sent as " + answer.id + " (" + BugReport.HideHome(path) + ")");
				SentId = answer.id;
				State = Phase.Sent;
				Tell(words, false, saved, skipped);
				yield break;
			}
			Debug.LogWarning("STUDIO_REPORT not sent (" + answer.outcome + (answer.status > 0 ? ", " + answer.status : "") + (answer.code != null ? ", " + answer.code : "") + (answer.error != null ? ", " + answer.error : "") + "): " + words);
			Done(StudioText.Get("report.not_sent", ("why", words)), answer.outcome != BugReportUpload.Outcome.Cancelled, saved, skipped);
		}

		/// <summary>A send's progress in the status line: its share and sizes, then the wait for the server's answer.</summary>
		private static void Progressed(BugReportUpload.Progress progress)
		{
			long percent = progress.total > 0 ? progress.sent * 100 / progress.total : 0;
			string words = progress.waiting ? StudioText.Get("report.waiting") : StudioText.Get("report.sending", ("percent", percent), ("sent", StudioReportWords.Size(progress.sent)), ("total", StudioReportWords.Size(progress.total)));
			if (words != StatusMain)
			{
				Tell(words, false);
			}
		}

		/// <summary>Ends a report's making with words in the status line (warm for a problem), where it is saved and a note, the dialog changeable again.</summary>
		private static void Done(string words, bool problem, string saved = "", string note = "")
		{
			State = Phase.Editing;
			Tell(words, problem, saved, note);
		}

		/// <summary>Shows the folder holding a report (never in a test or picture run, where it is only noted).</summary>
		private static void Reveal(string path)
		{
			LastOpened = Path.GetDirectoryName(path);
			if (StudioReport.TestRun)
			{
				Debug.Log("STUDIO_REPORT a test or picture run doesn't show the reports folder: " + BugReport.HideHome(LastOpened));
				return;
			}
			string why = ArtPrograms.Reveal(path);
			if (why != null)
			{
				Debug.LogWarning("STUDIO_REPORT the reports folder couldn't be shown: " + why);
			}
		}

		private static void Raise()
		{
			try
			{
				Changed?.Invoke();
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}
	}
}
