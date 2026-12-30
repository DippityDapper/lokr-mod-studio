namespace Lokr.Studio
{
	/// <summary>The program's settings for the other ways in: whether the guide was offered on a first character.</summary>
	public static partial class StudioSettings
	{
		/// <summary>The key of whether the guide was offered and answered.</summary>
		private const string GuideOfferedKey = "guideOffered";

		/// <summary>Whether "Guide me" was offered on a first character and answered (it isn't offered again); setting it saves the file.</summary>
		public static bool GuideOffered
		{
			get
			{
				return Settings.HasKey(GuideOfferedKey) && Settings[GuideOfferedKey].AsBool;
			}
			set
			{
				Settings[GuideOfferedKey] = value;
				Save();
			}
		}
	}
}
