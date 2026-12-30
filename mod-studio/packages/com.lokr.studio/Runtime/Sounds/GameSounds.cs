using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Game.Units;
using UnityEngine;

namespace Lokr.Studio.Sounds
{
	/// <summary>The game's sounds as the program offers them: every sound group the game's index names (balance/sounds/soundgroups.json, with the prefab holding each), searched by what is typed, and a group's clips (its variations', the audio sources under the prefab's child of its name) read from the game's sounds bundle when it is loaded (GameBundles), once a prefab; and the sounds each game unit plays at each moment (its soundConfig as the game merges it over its parents), for "sounds like" a game hero.</summary>
	public static class GameSounds
	{
		/// <summary>The index's Resources path.</summary>
		public const string IndexPath = "balance/sounds/soundgroups";

		/// <summary>The game's sounds bundle's name.</summary>
		public const string Bundle = "sounds";

		private static Dictionary<string, string> prefabs;

		private static readonly Dictionary<string, Dictionary<string, List<AudioClip>>> clips = new Dictionary<string, Dictionary<string, List<AudioClip>>>(StringComparer.Ordinal);

		/// <summary>Every sound group of the game by name, with the prefab holding it (none when the index can't be read).</summary>
		public static IReadOnlyDictionary<string, string> Prefabs => prefabs ?? (prefabs = ReadIndex());

		/// <summary>The game's sound names, sorted.</summary>
		public static IReadOnlyList<string> Names => Prefabs.Keys.OrderBy(n => n, StringComparer.Ordinal).ToList();

		/// <summary>Whether the game has a sound of this name (exactly: the game finds a group by its name as written).</summary>
		public static bool Has(string name)
		{
			return !string.IsNullOrEmpty(name) && Prefabs.ContainsKey(name.Trim());
		}

		/// <summary>The names holding every word typed (any case; _ and spaces between words, a word may match the middle of a name: "gerald hit" finds krl_va_combatGerald_hit), those starting with what is typed first, then by name, at most this many; all (up to most) when nothing is typed.</summary>
		public static List<string> Search(IEnumerable<string> names, string typed, int most = 80)
		{
			string[] words = (typed ?? "").ToLowerInvariant().Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
			string start = (typed ?? "").Trim().ToLowerInvariant();
			return (names ?? Enumerable.Empty<string>())
				.Where(n => n != null && words.All(w => n.ToLowerInvariant().Contains(w)))
				.OrderBy(n => start.Length > 0 && n.ToLowerInvariant().StartsWith(start, StringComparison.Ordinal) ? 0 : 1)
				.ThenBy(n => n, StringComparer.Ordinal)
				.Take(most)
				.ToList();
		}

		/// <summary>A game sound group's clips (its variations'), from the game's sounds bundle; empty when the game has no such sound or its bundles aren't loaded (outside the program's player and its stage tests).</summary>
		public static IReadOnlyList<AudioClip> Clips(string name)
		{
			if (string.IsNullOrEmpty(name) || !Prefabs.TryGetValue(name.Trim(), out string prefab) || !GameBundles.Loaded)
			{
				return new AudioClip[0];
			}
			if (!clips.TryGetValue(prefab, out Dictionary<string, List<AudioClip>> groups))
			{
				groups = new Dictionary<string, List<AudioClip>>(StringComparer.Ordinal);
				try
				{
					GameObject asset = AssetBundleManager.LoadAsset<GameObject>(Bundle, prefab);
					foreach (Transform group in asset == null ? new Transform[0] : asset.GetComponentsInChildren<Transform>(true).Where(t => t.parent != null && t.parent == asset.transform))
					{
						if (!groups.ContainsKey(group.name))
						{
							groups[group.name] = group.GetComponentsInChildren<AudioSource>(true).Where(a => a.transform != group).Select(a => a.clip).Where(c => c != null).ToList();
						}
					}
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_SOUNDS the game's sound prefab " + prefab + " can't be read: " + exception.Message);
				}
				clips[prefab] = groups;
			}
			return groups.TryGetValue(name.Trim(), out List<AudioClip> found) ? found : new List<AudioClip>();
		}

		/// <summary>The sounds a game unit plays at each moment (its soundConfig's, merged over its parents as the game merges them), from the game's own content; empty for a unit the game hasn't.</summary>
		public static Dictionary<string, string> OfUnit(string unitId)
		{
			Dictionary<string, string> sounds = new Dictionary<string, string>(StringComparer.Ordinal);
			if (string.IsNullOrEmpty(unitId))
			{
				return sounds;
			}
			using (Ironhide.Legends.Model.Content.ContentSet.Use(StudioContent.Game))
			{
				if (UnityDefinitionsParser.instance.Definitions.TryGetValue(unitId, out UnitDefinition definition) && definition.soundConfig?.soundClips != null)
				{
					foreach (KeyValuePair<string, string> sound in definition.soundConfig.soundClips)
					{
						sounds[sound.Key] = sound.Value;
					}
				}
			}
			return sounds;
		}

		private static Dictionary<string, string> ReadIndex()
		{
			Dictionary<string, string> index = new Dictionary<string, string>(StringComparer.Ordinal);
			TextAsset file = Resources.Load<TextAsset>(IndexPath);
			if (file == null)
			{
				Debug.LogWarning("STUDIO_SOUNDS the game's sound index " + IndexPath + " isn't there");
				return index;
			}
			try
			{
				foreach (KeyValuePair<string, JSONNode> group in JSONNode.Parse(file.text)["groups"].Linq)
				{
					index[group.Key] = group.Value.Value;
				}
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_SOUNDS the game's sound index can't be read: " + exception.Message);
			}
			return index;
		}
	}
}
