using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Lokr.Studio.Sounds
{
	/// <summary>The fight box's own sounds: each sound a quick fight asks for (its abilities' PlaySound, its units' moments: a turn starting, a hit, a death, a walk's footsteps), played as its beat plays, the mods' own sound of that name when a mod has one (ModSoundGroups, at its loudness), else one of the game's clips; at the fight box's own volume and mute (StudioSettings.FightVolume, FightMuted), apart from the interface's sounds and the sound previews; several at once on a few sources of its own, a walk's footsteps stopped as the walk ends; never aloud in batch mode or a capture, where it still keeps what it was asked for (Asked), so tests check the sounds a fight asks for without one.</summary>
	public static class FightSounds
	{
		/// <summary>How many sounds play at once at most (the oldest is cut for another).</summary>
		public const int MostAtOnce = 6;

		/// <summary>How many of the last sounds asked for are kept in Asked.</summary>
		public const int MostKept = 400;

		private static readonly List<AudioSource> sources = new List<AudioSource>();

		private static readonly Dictionary<AudioSource, (string name, float loudness)> playing = new Dictionary<AudioSource, (string, float)>();

		private static readonly List<string> asked = new List<string>();

		private static readonly List<string> inGamesPlace = new List<string>();

		private static readonly Dictionary<string, ModSoundGroup> own = new Dictionary<string, ModSoundGroup>(StringComparer.OrdinalIgnoreCase);

		private static readonly System.Random pick = new System.Random();

		private static IReadOnlyList<string> mods = new string[0];

		private static GameObject holder;

		/// <summary>Raised when the volume or mute changes.</summary>
		public static event Action Changed;

		/// <summary>Every sound asked for since ClearAsked, in order (the last MostKept), a stop as "stop " and its name.</summary>
		public static IReadOnlyList<string> Asked => asked;

		/// <summary>The game's sounds a mod's own played in place of since ClearAsked (SoundReplacements), each once, in the order first asked for; each said once in the log.</summary>
		public static IReadOnlyList<string> InGamesPlace => inGamesPlace;

		/// <summary>How many sounds were played aloud since ClearAsked.</summary>
		public static int Aloud { get; private set; }

		/// <summary>How loud the fight box plays, 0 to 1.</summary>
		public static float Volume
		{
			get => StudioSettings.FightVolume;
			set
			{
				StudioSettings.FightVolume = value;
				foreach (KeyValuePair<AudioSource, (string name, float loudness)> source in playing.Where(p => p.Key != null))
				{
					source.Key.volume = Loudness(source.Value.loudness);
				}
				Changed?.Invoke();
			}
		}

		/// <summary>Whether the fight box is muted.</summary>
		public static bool Muted
		{
			get => StudioSettings.FightMuted;
			set
			{
				StudioSettings.FightMuted = value;
				if (value)
				{
					StopAll();
				}
				Changed?.Invoke();
			}
		}

		/// <summary>The mods whose own sounds the fight plays (their roots, first found first used), the sounds found in them forgotten.</summary>
		public static void UseMods(IEnumerable<string> modRoots)
		{
			mods = (modRoots ?? Enumerable.Empty<string>()).Where(r => !string.IsNullOrEmpty(r)).ToList();
			own.Clear();
		}

		/// <summary>Plays a sound the fight asked for by name: a mod's own of that name (a variation at random), else the game's; whether it had anything to play (also when it isn't played aloud).</summary>
		public static bool Play(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return false;
			}
			name = name.Trim();
			Keep(name);
			ModSoundGroup group = Own(name);
			if (group != null && group.Files.Count > 0)
			{
				InPlace(name, group);
				if (Silent)
				{
					return true;
				}
				AudioClip clip = SoundPlayer.Load(group.Files[pick.Next(group.Files.Count)]);
				return clip != null && Start(name, clip, group.Volume);
			}
			if (Silent)
			{
				return GameSounds.Has(name);
			}
			IReadOnlyList<AudioClip> clips = GameSounds.Clips(name);
			return clips.Count > 0 && Start(name, clips[pick.Next(clips.Count)], 1f);
		}

		/// <summary>Stops every playing sound of a name (a walk's footsteps as the walk ends).</summary>
		public static void Stop(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return;
			}
			name = name.Trim();
			Keep("stop " + name);
			foreach (AudioSource source in playing.Where(p => p.Key != null && string.Equals(p.Value.name, name, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).ToList())
			{
				source.Stop();
				playing.Remove(source);
			}
		}

		/// <summary>Stops every sound playing.</summary>
		public static void StopAll()
		{
			foreach (AudioSource source in sources.Where(s => s != null))
			{
				source.Stop();
			}
			playing.Clear();
		}

		/// <summary>Forgets what was asked for (Asked, InGamesPlace, Aloud).</summary>
		public static void ClearAsked()
		{
			asked.Clear();
			inGamesPlace.Clear();
			Aloud = 0;
		}

		/// <summary>Whether nothing plays aloud now: batch mode, a capture, or muted.</summary>
		public static bool Silent => Application.isBatchMode || StudioCapture.Running || Muted || !Application.isPlaying;

		private static void InPlace(string name, ModSoundGroup group)
		{
			string game = SoundReplacements.GameNameOf(name);
			if (game == null || inGamesPlace.Contains(game))
			{
				return;
			}
			inGamesPlace.Add(game);
			Debug.Log("STUDIO_SOUNDS the fight plays " + game + " as the mod's own " + System.IO.Path.GetFileName(group.Files[0]) + (group.Files.Count > 1 ? " (" + group.Files.Count + " files)" : "") + " in place of the game's");
		}

		private static void Keep(string what)
		{
			asked.Add(what);
			if (asked.Count > MostKept)
			{
				asked.RemoveRange(0, asked.Count - MostKept);
			}
		}

		private static ModSoundGroup Own(string name)
		{
			if (own.TryGetValue(name, out ModSoundGroup known))
			{
				return known;
			}
			ModSoundGroup found = null;
			foreach (string root in mods)
			{
				try
				{
					found = ModSoundGroups.Find(root, name);
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_SOUNDS the fight couldn't read " + root + "'s sounds: " + exception.Message);
				}
				if (found != null)
				{
					break;
				}
			}
			own[name] = found;
			return found;
		}

		private static float Loudness(float loudness)
		{
			return Muted ? 0f : Volume * Mathf.Clamp01(loudness);
		}

		private static bool Start(string name, AudioClip clip, float loudness)
		{
			if (clip == null)
			{
				return false;
			}
			if (holder == null)
			{
				holder = new GameObject("Studio fight sounds");
				UnityEngine.Object.DontDestroyOnLoad(holder);
				sources.Clear();
				playing.Clear();
			}
			foreach (AudioSource done in playing.Keys.Where(s => s == null || !s.isPlaying).ToList())
			{
				playing.Remove(done);
			}
			AudioSource source = sources.FirstOrDefault(s => s != null && !s.isPlaying);
			if (source == null && sources.Count < MostAtOnce)
			{
				source = holder.AddComponent<AudioSource>();
				source.playOnAwake = false;
				sources.Add(source);
			}
			if (source == null)
			{
				source = sources[0];
				sources.RemoveAt(0);
				sources.Add(source);
				source.Stop();
			}
			source.clip = clip;
			source.loop = false;
			source.volume = Loudness(loudness);
			source.Play();
			playing[source] = (name, loudness);
			Aloud++;
			return true;
		}
	}
}
