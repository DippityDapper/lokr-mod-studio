using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The program's settings for how large it draws its canvases (UiScale).</summary>
	public static partial class StudioSettings
	{
		/// <summary>The key of the UI size.</summary>
		private const string UiSizeKey = "uiSize";

		/// <summary>The UI size picked in Settings (UiScale.Sizes: a part of the 1920x1080 window's look, 1 for 100%), kept in the file as a whole percentage ("uiSize": 115), or UiScale.Auto (0, also when unset or unreadable); setting it saves the file (Auto forgets it).</summary>
		public static float UiSize
		{
			get
			{
				return Settings.HasKey(UiSizeKey) && Settings[UiSizeKey].IsNumber ? Mathf.Max(0f, Settings[UiSizeKey].AsFloat / 100f) : UiScale.Auto;
			}
			set
			{
				if (value <= UiScale.Auto)
				{
					Settings.Remove(UiSizeKey);
				}
				else
				{
					Settings[UiSizeKey] = Mathf.RoundToInt(value * 100f);
				}
				Save();
			}
		}
	}
}
