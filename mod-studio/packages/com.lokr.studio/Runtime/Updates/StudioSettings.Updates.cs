using Ironhide.Legends.Services.Releases;

namespace Lokr.Studio
{
	/// <summary>The program's settings for telling of a newer release (UpdateNotice).</summary>
	public static partial class StudioSettings
	{
		/// <summary>The key of whether Mod Studio tells of a newer release.</summary>
		private const string UpdateNoticesKey = "updateNotices";

		/// <summary>The key of what the release notice remembers.</summary>
		private const string ReleaseStateKey = "releaseNotice";

		/// <summary>Whether Mod Studio tells of a newer release (asking GitHub at most once a day): on until turned off in Settings, kept in the file only when off; setting it saves the file.</summary>
		public static bool UpdateNotices
		{
			get
			{
				return !Settings.HasKey(UpdateNoticesKey) || Settings[UpdateNoticesKey].AsBool;
			}
			set
			{
				if (value)
				{
					Settings.Remove(UpdateNoticesKey);
				}
				else
				{
					Settings[UpdateNoticesKey] = false;
				}
				Save();
			}
		}

		/// <summary>What the release notice remembers (when it last asked, the newest release seen, the one put off), read from the file; setting it saves the file.</summary>
		public static ReleaseNotice.State ReleaseState
		{
			get
			{
				return ReleaseNotice.State.Read(Settings.HasKey(ReleaseStateKey) ? Settings[ReleaseStateKey] : null);
			}
			set
			{
				Settings[ReleaseStateKey] = value.ToJson();
				Save();
			}
		}
	}
}
