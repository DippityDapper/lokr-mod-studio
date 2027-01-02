using System;
using System.Globalization;
using System.Linq;

namespace Lokr.Studio.Share
{
	/// <summary>Publishing's words: a server's own text made safe to show, an upload's state and date, and why an address can't be asked.</summary>
	public static class PublishWords
	{
		/// <summary>The most of a server's text shown.</summary>
		public const int Longest = 600;

		/// <summary>Text from a server on one line, control characters gone, cut past Longest.</summary>
		public static string Plain(string text)
		{
			string line = new string((text ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
			return line.Length > Longest ? line.Substring(0, Longest) + "\u2026" : line;
		}

		/// <summary>An upload's state in words (the server's own for one not known).</summary>
		public static string State(string state)
		{
			switch (state)
			{
				case "waiting": return StudioText.Get("publish.state.waiting");
				case "approved": return StudioText.Get("publish.state.approved");
				case "rejected": return StudioText.Get("publish.state.rejected");
				case "taken down": return StudioText.Get("publish.state.taken_down");
				case "revoked": return StudioText.Get("publish.state.revoked");
				default: return state;
			}
		}

		/// <summary>The server's time in this computer's, to the minute.</summary>
		public static string When(string utc)
		{
			return DateTime.TryParse(utc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime time) ? time.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : utc;
		}

		/// <summary>Why a server's address can't be used, from the game's text key for it.</summary>
		public static string Address(string key)
		{
			switch (key)
			{
				case "MODS_MENU_ADDRESS_NOT_HTTPS":
				case "MODS_MENU_NET_NOT_HTTPS": return StudioText.Get("publish.problem.not_https");
				case "MODS_MENU_NET_TEST_RUN": return StudioText.Get("publish.problem.test_run");
				default: return StudioText.Get("publish.problem.address");
			}
		}
	}
}
