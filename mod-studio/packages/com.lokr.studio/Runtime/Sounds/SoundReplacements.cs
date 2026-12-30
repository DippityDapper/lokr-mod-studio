using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Studio.Sounds
{
	/// <summary>A mod's sound in place of one of the game's, as the game reads it (mod-assets.md, Sounds; ModSounds and ModAssets.SoundGroupClips): a sound group of the mod named as a sound the game has (any case, as the game finds a mod's sounds) is played wherever the game plays that sound, each of the game's variations playing the mod's files in turn, at the game's own volume and bus. Made from the modder's files under the game's name (sounds/&lt;name&gt;.wav, or .1.wav, .2.ogg, ... for several), taken away again with Undo (its files kept in memory to put back), and checked: a name the game has no sound of replaces nothing.</summary>
	public static class SoundReplacements
	{
		/// <summary>The code of a name the game has no sound of.</summary>
		public const string NoGameSound = "no_game_sound";

		/// <summary>The code of a name differing from the game's only in case (it still replaces it: the game finds a mod's sounds in any case).</summary>
		public const string CaseDiffers = "case_differs";

		private static readonly List<Taken> taken = new List<Taken>();

		/// <summary>A replacement taken away with Undo, kept to put back: its mod, its name, its files' names and bytes and its settings file's.</summary>
		public sealed class Taken
		{
			/// <summary>The mod's folder.</summary>
			public string ModRoot;

			/// <summary>The sound's name.</summary>
			public string Name;

			/// <summary>Its files by full path, with their bytes.</summary>
			public List<(string path, byte[] bytes)> Files = new List<(string, byte[])>();
		}

		/// <summary>The game's spelling of the sound a name stands for (any case), or null when the game has no sound of that name.</summary>
		public static string GameNameOf(string name)
		{
			string trimmed = (name ?? "").Trim();
			if (trimmed.Length == 0)
			{
				return null;
			}
			return GameSounds.Prefabs.ContainsKey(trimmed) ? trimmed : GameSounds.Prefabs.Keys.FirstOrDefault(k => string.Equals(k, trimmed, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Whether a mod's sound group plays in place of one of the game's.</summary>
		public static bool Replaces(ModSoundGroup group)
		{
			return group != null && GameNameOf(group.Name) != null;
		}

		/// <summary>A mod's sounds in place of the game's, by name.</summary>
		public static List<ModSoundGroup> Of(string modRoot)
		{
			return ModSoundGroups.In(modRoot).Where(Replaces).ToList();
		}

		/// <summary>A mod's own new sounds (names the game has none of), by name.</summary>
		public static List<ModSoundGroup> Own(string modRoot)
		{
			return ModSoundGroups.In(modRoot).Where(g => !Replaces(g)).ToList();
		}

		/// <summary>What a name typed as a game sound to replace would do, as a code: null (it is one of the game's, as spelt), CaseDiffers (one of the game's in another case: it still replaces it), NoGameSound (the game has no sound of that name, so nothing would be replaced).</summary>
		public static string Check(string name)
		{
			string game = GameNameOf(name);
			return game == null ? NoGameSound : game != (name ?? "").Trim() ? CaseDiffers : null;
		}

		/// <summary>Makes a game sound play the mod's files in its place: written under the game's spelling of its name (one file name.ext, several name.1.ext, name.2.ext, ...: ModSoundGroups.Write); throws ArgumentException when the game has no sound of that name.</summary>
		public static ModSoundGroup Replace(string modRoot, string gameName, IReadOnlyList<string> files)
		{
			string name = GameNameOf(gameName);
			if (name == null)
			{
				throw new ArgumentException("the game has no sound named " + gameName);
			}
			ModSoundGroup group = ModSoundGroups.Write(modRoot, name, files);
			taken.RemoveAll(t => t.ModRoot == modRoot && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
			return group;
		}

		/// <summary>Takes a mod's sound in place of the game's away, so the game's own plays again (its files and settings kept here to put back with PutBack); returns what was taken, or null when the mod has no such sound.</summary>
		public static Taken Undo(string modRoot, string name)
		{
			ModSoundGroup group = ModSoundGroups.Find(modRoot, name);
			if (group == null)
			{
				return null;
			}
			Taken gone = new Taken { ModRoot = modRoot, Name = group.Name };
			foreach (string file in group.Files.Concat(File.Exists(group.SettingsPath) ? new[] { group.SettingsPath } : new string[0]))
			{
				gone.Files.Add((file, File.ReadAllBytes(file)));
			}
			ModChange.Run(new string[0], gone.Files.Select(f => f.path), modRoot, change =>
			{
				foreach ((string path, byte[] _) in gone.Files)
				{
					change.Delete(path);
				}
			});
			taken.RemoveAll(t => t.ModRoot == modRoot && string.Equals(t.Name, gone.Name, StringComparison.OrdinalIgnoreCase));
			taken.Add(gone);
			return gone;
		}

		/// <summary>The replacements of a mod taken away with Undo since the program started, the last first.</summary>
		public static List<Taken> TakenFrom(string modRoot)
		{
			return taken.Where(t => t.ModRoot == modRoot && ModSoundGroups.Find(modRoot, t.Name) == null).Reverse().ToList();
		}

		/// <summary>Puts a replacement taken away with Undo back as it was (its files and settings); whether it was there to put back.</summary>
		public static bool PutBack(string modRoot, string name)
		{
			Taken gone = taken.LastOrDefault(t => t.ModRoot == modRoot && string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
			if (gone == null || ModSoundGroups.Find(modRoot, gone.Name) != null)
			{
				return false;
			}
			ModChange.Run(gone.Files.Select(f => f.path), null, modRoot, change =>
			{
				foreach ((string path, byte[] bytes) in gone.Files)
				{
					change.WriteBytes(path, bytes);
				}
			});
			taken.Remove(gone);
			return true;
		}
	}
}
