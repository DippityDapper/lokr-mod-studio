using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using UnityEngine;

namespace Lokr.Studio.Sounds
{
	/// <summary>The program's sound previews: a sound played by name (one of the mod's own variations at random, read from its files, else one of the game's clips), at the loudness and mute the program keeps (StudioSettings), on one source of its own, one at a time; never aloud in batch mode or a capture (captures and tests), where it still says what it would have played (LastPlayed), so tests check it without a sound.</summary>
	public static class SoundPlayer
	{
		private static AudioSource source;

		private static readonly Dictionary<string, (DateTime stamp, AudioClip clip)> loaded = new Dictionary<string, (DateTime, AudioClip)>(StringComparer.Ordinal);

		private static readonly System.Random pick = new System.Random();

		/// <summary>Raised when the loudness or mute changes.</summary>
		public static event Action Changed;

		/// <summary>What was asked to play last (a sound's name, or a file's), or null.</summary>
		public static string LastPlayed { get; private set; }

		/// <summary>Whether the last thing asked for was played aloud (false in batch mode or a capture, muted, or with nothing to play).</summary>
		public static bool LastAloud { get; private set; }

		/// <summary>How loud previews play, 0 to 1.</summary>
		public static float Volume
		{
			get => StudioSettings.SoundVolume;
			set
			{
				StudioSettings.SoundVolume = value;
				if (source != null)
				{
					source.volume = Muted ? 0f : StudioSettings.SoundVolume;
				}
				Changed?.Invoke();
			}
		}

		/// <summary>Whether previews are muted.</summary>
		public static bool Muted
		{
			get => StudioSettings.SoundMuted;
			set
			{
				StudioSettings.SoundMuted = value;
				if (value)
				{
					Stop();
				}
				Changed?.Invoke();
			}
		}

		/// <summary>Plays a sound by name: the mod's own (a variation at random) when it has files of that name, else the game's; whether it had anything to play.</summary>
		public static bool Play(string modRoot, string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return false;
			}
			ModSoundGroup own = ModSoundGroups.Find(modRoot, name.Trim());
			if (own != null && own.Files.Count > 0)
			{
				string game = SoundReplacements.GameNameOf(name);
				if (game != null)
				{
					Debug.Log("STUDIO_SOUNDS " + game + " plays as the mod's own " + System.IO.Path.GetFileName(own.Files[0]) + (own.Files.Count > 1 ? " (" + own.Files.Count + " files)" : "") + " in place of the game's");
				}
				return PlayFile(own.Files[pick.Next(own.Files.Count)], name.Trim(), own.Volume);
			}
			IReadOnlyList<AudioClip> clips = GameSounds.Clips(name.Trim());
			LastPlayed = name.Trim();
			if (clips.Count == 0)
			{
				LastAloud = false;
				return GameSounds.Has(name.Trim());
			}
			Aloud(clips[pick.Next(clips.Count)], 1f);
			return true;
		}

		/// <summary>Plays one sound file (a WAV or OGG); whether it could be read.</summary>
		public static bool PlayFile(string path, string what = null, float loudness = 1f)
		{
			LastPlayed = what ?? path;
			LastAloud = false;
			if (Application.isBatchMode || StudioCapture.Running || Muted)
			{
				return File.Exists(path ?? "");
			}
			AudioClip clip = Load(path);
			if (clip == null)
			{
				return false;
			}
			Aloud(clip, loudness);
			return true;
		}

		/// <summary>Plays a clip already loaded (one of the game's songs, by name what); whether there was one to play.</summary>
		public static bool PlayClip(AudioClip clip, string what)
		{
			LastPlayed = what;
			LastAloud = false;
			if (clip == null)
			{
				return false;
			}
			Aloud(clip, 1f);
			return true;
		}

		/// <summary>Stops what is playing.</summary>
		public static void Stop()
		{
			if (source != null)
			{
				source.Stop();
			}
		}

		/// <summary>A sound file as a clip (a WAV through the game's reader, an OGG through Unity's decoder), read again when the file changed; null with a warning when it can't be read.</summary>
		public static AudioClip Load(string path)
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
			{
				return null;
			}
			DateTime stamp = File.GetLastWriteTimeUtc(path);
			if (loaded.TryGetValue(path, out (DateTime stamp, AudioClip clip) known) && known.stamp == stamp && known.clip != null)
			{
				return known.clip;
			}
			try
			{
				string name = Path.GetFileNameWithoutExtension(path);
				AudioClip clip = SoundFile.KindOf(path) == SoundKind.Wav ? WavFile.Load(name, File.ReadAllBytes(path)) : SoundFile.KindOf(path) == SoundKind.Ogg ? OggFile.Load(name, path) : null;
				loaded[path] = (stamp, clip);
				return clip;
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_SOUNDS " + path + " can't be played: " + exception.Message);
				return null;
			}
		}

		private static void Aloud(AudioClip clip, float loudness)
		{
			LastAloud = false;
			if (Application.isBatchMode || StudioCapture.Running || Muted || clip == null)
			{
				return;
			}
			if (source == null)
			{
				GameObject holder = new GameObject("Studio sound previews");
				UnityEngine.Object.DontDestroyOnLoad(holder);
				source = holder.AddComponent<AudioSource>();
				source.playOnAwake = false;
			}
			source.Stop();
			source.clip = clip;
			source.volume = Volume * Mathf.Clamp01(loudness);
			source.Play();
			LastAloud = true;
		}
	}
}
