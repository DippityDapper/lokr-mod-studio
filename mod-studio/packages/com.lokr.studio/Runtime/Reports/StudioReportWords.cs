using Ironhide.Legends.Services.UserReports;

namespace Lokr.Studio
{
	/// <summary>The words of Mod Studio's Report a bug for the game's sender (BugReportUpload.Words, Problem, SizeWords and WaitWords ask by the game's text keys, BUG_REPORT_..., filling {0}, {1}): each key's text from Mod Studio's own language files (report.*), its named placeholders given as {0}, {1} for the sender to fill.</summary>
	public static class StudioReportWords
	{
		/// <summary>The text of one of the sender's keys in the language in use, with {0}, {1} where its values go; an unknown key as it is.</summary>
		public static string Text(string key)
		{
			switch (key)
			{
				case "BUG_REPORT_SENT":
					return StudioText.Get("report.sent", ("id", "{0}"));
				case "BUG_REPORT_NEED_DESCRIPTION":
					return StudioText.Get("report.need_description");
				case "BUG_REPORT_ERROR_NOT_ZIP":
					return StudioText.Get("report.error.not_zip");
				case "BUG_REPORT_ERROR_NO_SUMMARY":
					return StudioText.Get("report.error.no_summary");
				case "BUG_REPORT_ERROR_NO_DESCRIPTION":
					return StudioText.Get("report.error.no_description");
				case "BUG_REPORT_ERROR_TOO_LONG":
					return StudioText.Get("report.error.too_long", ("description", "{0}"), ("contact", "{1}"));
				case "BUG_REPORT_ERROR_BAD_KIND":
					return StudioText.Get("report.error.bad_kind");
				case "BUG_REPORT_ERROR_BAD_REQUEST":
					return StudioText.Get("report.error.bad_request");
				case "BUG_REPORT_ERROR_REFUSED":
					return StudioText.Get("report.error.refused", ("why", "{0}"));
				case "BUG_REPORT_ERROR_TOO_BIG":
					return StudioText.Get("report.error.too_big", ("limit", "{0}"));
				case "BUG_REPORT_ERROR_TOO_MANY":
					return StudioText.Get("report.error.too_many", ("wait", "{0}"));
				case "BUG_REPORT_ERROR_TOO_MANY_LATER":
					return StudioText.Get("report.error.too_many_later");
				case "BUG_REPORT_ERROR_FULL":
					return StudioText.Get("report.error.full");
				case "BUG_REPORT_ERROR_NO_NETWORK":
					return StudioText.Get("report.error.no_network");
				case "BUG_REPORT_ERROR_UNREACHABLE":
					return StudioText.Get("report.error.unreachable", ("host", "{0}"));
				case "BUG_REPORT_ERROR_TIMEOUT":
					return StudioText.Get("report.error.timeout");
				case "BUG_REPORT_ERROR_SERVER_TIMEOUT":
					return StudioText.Get("report.error.server_timeout");
				case "BUG_REPORT_ERROR_CANCELLED":
					return StudioText.Get("report.error.cancelled");
				case "BUG_REPORT_ERROR_SERVER":
					return StudioText.Get("report.error.server", ("answer", "{0}"));
				case "BUG_REPORT_ERROR_TEST_RUN":
					return StudioText.Get("report.error.test_run");
				case "BUG_REPORT_ERROR_NOT_LOCAL":
					return StudioText.Get("report.error.not_local", ("address", "{0}"));
				case "BUG_REPORT_ERROR_BAD_ADDRESS":
					return StudioText.Get("report.error.bad_address", ("address", "{0}"));
				case "BUG_REPORT_WAIT_SECONDS":
					return StudioText.Get("report.wait.seconds", ("seconds", "{0}"));
				case "BUG_REPORT_WAIT_MINUTES":
					return StudioText.Get("report.wait.minutes", ("minutes", "{0}"));
				case "BUG_REPORT_WAIT_HOURS":
					return StudioText.Get("report.wait.hours", ("hours", "{0}"));
				case "BUG_REPORT_SIZE_KIB":
					return StudioText.Get("report.size.kib", ("size", "{0}"));
				case "BUG_REPORT_SIZE_MIB":
					return StudioText.Get("report.size.mib", ("size", "{0}"));
				default:
					return key ?? "";
			}
		}

		/// <summary>What an answer means in the modder's words, in the language in use (BugReportUpload.Words over Text).</summary>
		public static string Of(BugReportUpload.Answer answer)
		{
			return BugReportUpload.Words(answer, Text);
		}

		/// <summary>A size in the modder's words (KiB under a MiB, else MiB).</summary>
		public static string Size(long bytes)
		{
			return BugReportUpload.SizeWords(bytes, Text);
		}
	}
}
