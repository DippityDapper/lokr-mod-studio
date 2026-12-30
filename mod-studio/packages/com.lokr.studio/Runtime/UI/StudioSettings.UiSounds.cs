namespace Lokr.Studio
{
	/// <summary>The program's settings for its interface sounds (StudioSound).</summary>
	public static partial class StudioSettings
	{
		/// <summary>The key of whether the interface makes its sounds.</summary>
		private const string UiSoundsKey = "uiSounds";

		/// <summary>Whether the interface makes its sounds (the theme's clicks and the like, StudioSound): on until turned off in Settings, kept in the file only when off; setting it saves the file.</summary>
		public static bool UiSounds
		{
			get
			{
				return !Settings.HasKey(UiSoundsKey) || Settings[UiSoundsKey].AsBool;
			}
			set
			{
				if (value)
				{
					Settings.Remove(UiSoundsKey);
				}
				else
				{
					Settings[UiSoundsKey] = false;
				}
				Save();
			}
		}
	}
}
