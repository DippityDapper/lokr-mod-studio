using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The interface's sounds: the theme's, played on one source; silent in batch mode and in captures, so captures and tests make no sound, and when turned off in Settings (StudioSettings.UiSounds).</summary>
	public static class StudioSound
	{
		private static AudioSource source;

		/// <summary>Whether the interface makes no sound now: in batch mode, in a capture, or turned off in Settings.</summary>
		public static bool Silent => Application.isBatchMode || StudioCapture.Running || !StudioSettings.UiSounds;

		/// <summary>Plays the theme's sound of a role, unless the interface is silent (Silent) or the theme has none.</summary>
		public static void Play(string role)
		{
			if (Silent)
			{
				return;
			}
			AudioClip clip = StudioTheme.Current.SoundOf(role);
			if (clip == null)
			{
				return;
			}
			if (source == null)
			{
				GameObject holder = new GameObject("Studio sound");
				Object.DontDestroyOnLoad(holder);
				source = holder.AddComponent<AudioSource>();
				source.playOnAwake = false;
			}
			source.PlayOneShot(clip, 0.6f);
		}
	}
}
