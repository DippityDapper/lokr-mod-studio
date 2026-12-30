using System;
using System.Collections;
using System.IO;
using Ironhide.Legends.Services.UserReports;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Report a bug's pictures in a capture run (StudioCapture with -capture-report), against a local stand-in for the report server (ReportTestServer, BugReportUpload.TestAddress; a picture run never sends anywhere else): the Settings with Report a bug at their top; the dialog opened on a mod's page; filled in, the mod's own files ticked; sending (the stand-in reading slowly, so the progress shows); sent, with its id; a Send without words refused; and not sent, the stand-in answering too many reports. Each a picture, a step that doesn't happen in time a failure (STUDIO_CAPTURE_FAILED).</summary>
	public static class ReportCapture
	{
		/// <summary>The command-line option that runs only these steps.</summary>
		public const string Option = "-capture-report";

		/// <summary>The longest a step waits, in seconds.</summary>
		public const float StepSeconds = 60f;

		/// <summary>The id the stand-in gives the report sent.</summary>
		public const string SentId = "20261225-7f3a9c";

		/// <summary>Shows and pictures the steps with a mod made in the capture's mods folder (a character file and three big files of noise, so the zip is big enough for a send's progress to show); failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string mods, Action<int> failures)
		{
			StudioMod mod = StudioMods.Create(mods, "bog-raiders", "Bog Raiders");
			Directory.CreateDirectory(Path.Combine(mod.Root, "units"));
			File.WriteAllText(Path.Combine(mod.Root, "units", "BogTroll.json"), "{\n  \"units\" : {\n    \"BogTroll\" : {\n      \"InheritsFrom\" : \"OrcWarrior\",\n      \"Name\" : \"Bog Troll\"\n    }\n  }\n}\n");
			Directory.CreateDirectory(Path.Combine(mod.Root, "art"));
			System.Random noise = new System.Random(7);
			for (int i = 1; i <= 3; i++)
			{
				byte[] bytes = new byte[1800 * 1024];
				noise.NextBytes(bytes);
				File.WriteAllBytes(Path.Combine(mod.Root, "art", "troll-" + i + ".kra"), bytes);
			}
			byte[] big = new byte[3 * 1024 * 1024];
			noise.NextBytes(big);
			File.WriteAllBytes(Path.Combine(mod.Root, "art", "troll-big.psd"), big);
			StudioBugReport.Forget();
			using (ReportTestServer server = new ReportTestServer())
			{
				server.Answer(200, "{\"id\": \"" + SentId + "\", \"bytes\": 1}");
				server.ReadBytesPerSecond = 700 * 1024;
				server.AnswerDelayMilliseconds = 1500;
				BugReportUpload.TestAddress = server.Address;
				try
				{
					app.Show(new ModPage(StudioMods.Read(mod.Root)));
					app.ShowDialog(new SettingsDialog());
					yield return Shot(folder, "r1-settings", failures);
					StudioBugReport.Open(app);
					yield return Shot(folder, "r2-open", failures);
					BugReportDialog dialog = app.Dialog as BugReportDialog;
					if (!Step(dialog != null, "Report a bug opened from the settings", failures))
					{
						yield break;
					}
					dialog.DescriptionBox.text = StudioText.Get("report.capture.example");
					dialog.ContactField.text = StudioText.Get("report.capture.contact");
					dialog.Click(4);
					yield return Shot(folder, "r3-filled", failures);
					StudioBugReport.Send(app);
					yield return Until(() => StudioBugReport.State == StudioBugReport.Phase.Sending && StudioBugReport.Status != StudioText.Get("report.connecting"), StepSeconds);
					yield return new WaitForSeconds(1.2f);
					Step(StudioBugReport.State == StudioBugReport.Phase.Sending, "the report is being sent", failures);
					yield return Shot(folder, "r4-sending", failures);
					yield return Until(() => !StudioBugReport.Busy, StepSeconds);
					if (!Step(StudioBugReport.State == StudioBugReport.Phase.Sent && StudioBugReport.SentId == SentId, "the report sent, id " + StudioBugReport.SentId, failures))
					{
						yield break;
					}
					yield return Shot(folder, "r5-sent", failures);
					app.CloseDialog();
					server.Answer(429, "{\"error\": \"tooMany\", \"retryAfter\": 600}", "Retry-After", "600");
					server.ReadBytesPerSecond = 0;
					server.AnswerDelayMilliseconds = 0;
					StudioBugReport.Open(app);
					StudioBugReport.Send(app);
					yield return Shot(folder, "r6-needs-words", failures);
					dialog = app.Dialog as BugReportDialog;
					dialog.DescriptionBox.text = StudioText.Get("report.capture.example_again");
					StudioBugReport.Send(app);
					yield return Until(() => StudioBugReport.State == StudioBugReport.Phase.Editing && StudioBugReport.LastAnswer != null && StudioBugReport.LastAnswer.outcome == BugReportUpload.Outcome.TooMany, StepSeconds);
					Step(StudioBugReport.LastAnswer != null && StudioBugReport.LastAnswer.outcome == BugReportUpload.Outcome.TooMany, "too many reports said", failures);
					yield return Shot(folder, "r7-not-sent", failures);
					app.CloseDialog();
				}
				finally
				{
					BugReportUpload.TestAddress = null;
				}
			}
		}

		private static IEnumerator Shot(string folder, string name, Action<int> failures)
		{
			yield return StudioCapture.Shot(folder, name, ok => failures(ok ? 0 : 1));
		}

		private static IEnumerator Until(Func<bool> condition, float seconds)
		{
			float deadline = Time.realtimeSinceStartup + seconds;
			while (!condition() && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
		}

		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
		}
	}
}
