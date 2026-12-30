using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Sounds
{
	/// <summary>The game's volume sliders a mod's own sound follows (MasterAudio's buses, by the game's names): Effects (skills and fights, the default), Voices (characters), Interface (buttons and menus) and Comics.</summary>
	public static class SoundBuses
	{
		/// <summary>Effects: skills and fights, the game's default for a mod's new sound.</summary>
		public const string Effects = "SkillsSoundsFX";

		/// <summary>Voices: characters' voices.</summary>
		public const string Voices = "CharactersVA";

		/// <summary>Interface: buttons and menus.</summary>
		public const string Interface = "UISoundsFX";

		/// <summary>Comics.</summary>
		public const string Comics = "UIComicFX";

		/// <summary>Every bus, Effects first.</summary>
		public static readonly IReadOnlyList<string> All = new[] { Effects, Voices, Interface, Comics };
	}

	/// <summary>One of a mod's sound groups as the game reads it: its name (what content plays it by), its files (one, or several variations, in the order the game takes them), the folder they are in, its volume slider and loudness (its settings file: the game's defaults when it has none), and whether the game has a sound of that name (the mod's then replaces it everywhere).</summary>
	public sealed class ModSoundGroup
	{
		/// <summary>Its name.</summary>
		public string Name;

		/// <summary>Its files (full paths), in the order the game takes them.</summary>
		public List<string> Files = new List<string>();

		/// <summary>The folder its files are in (where its settings file goes).</summary>
		public string Folder;

		/// <summary>Its volume slider (SoundBuses).</summary>
		public string Bus = SoundBuses.Effects;

		/// <summary>How loud it plays, 0 to 1 (1 its files as they are).</summary>
		public float Volume = 1f;

		/// <summary>Its settings file's full path (it may not be there).</summary>
		public string SettingsPath => Path.Combine(Folder ?? "", Name + ".json");

		/// <summary>Whether its settings file is there but the game can't read it (an unknown key or broken JSON).</summary>
		public bool BadSettings;
	}

	/// <summary>A mod's own sounds as the game reads them (mod-assets.md, Sounds): every WAV and OGG under its sounds/ or assets/sounds/ folders (the mod's own, then its packages'), grouped by name (group.wav one clip; group.1.wav, group.2.ogg, ... variations), with each group's settings (group.json beside its first file: bus and volume); and made: a group's files written from sound files (WAV and OGG copied as they are), a variation added or taken out, its settings written only when not the game's defaults, a group taken away.</summary>
	public static class ModSoundGroups
	{
		/// <summary>The folder (at the mod's root) the program writes a mod's sounds to, which the game reads as assets/sounds/.</summary>
		public const string Folder = "sounds";

		/// <summary>The settings a sound group's file may hold, as the game knows them.</summary>
		public static readonly IReadOnlyList<string> SettingsKeys = new[] { "bus", "volume" };

		/// <summary>The folders a mod's sound files are read from: sounds/ and assets/sounds/, at its root and in its packages.</summary>
		public static IEnumerable<string> Folders(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return Enumerable.Empty<string>();
			}
			return ModFolders.In(modRoot, Folder).Concat(ModFolders.In(modRoot, ModFolders.Assets).Select(a => Path.Combine(a, ModAssets.SoundsFolder)).Where(Directory.Exists));
		}

		/// <summary>A mod's sound groups, by name (any case, the first folder's spelling).</summary>
		public static List<ModSoundGroup> In(string modRoot)
		{
			Dictionary<string, ModSoundGroup> groups = new Dictionary<string, ModSoundGroup>(StringComparer.OrdinalIgnoreCase);
			HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string folder in Folders(modRoot))
			{
				foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(SoundFile.IsSound).OrderBy(f => f, StringComparer.Ordinal))
				{
					string name = Path.GetFileNameWithoutExtension(file);
					if (!names.Add(name))
					{
						continue;
					}
					string group = GroupOf(name);
					if (!groups.TryGetValue(group, out ModSoundGroup found))
					{
						found = new ModSoundGroup { Name = group, Folder = Path.GetDirectoryName(Path.GetFullPath(file)) };
						groups[group] = found;
					}
					found.Files.Add(Path.GetFullPath(file));
				}
			}
			foreach (ModSoundGroup group in groups.Values)
			{
				group.Files = group.Files.OrderBy(f => Path.GetFileNameWithoutExtension(f), StringComparer.Ordinal).ToList();
				group.Folder = Path.GetDirectoryName(group.Files[0]);
				ReadSettings(group);
			}
			return groups.Values.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>A mod's sound group of a name (any case), or null.</summary>
		public static ModSoundGroup Find(string modRoot, string name)
		{
			return string.IsNullOrEmpty(name) ? null : In(modRoot).FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>A sound file's group, as the game reads it: its name without a trailing ".n" variation number.</summary>
		public static string GroupOf(string fileName)
		{
			string name = fileName ?? "";
			int dot = name.LastIndexOf('.');
			return dot > 0 && dot < name.Length - 1 && name.Substring(dot + 1).All(char.IsDigit) ? name.Substring(0, dot) : name;
		}

		/// <summary>Why a sound of a mod's own can't have this name, as a code (null: it can): "empty", "characters" (only letters a to z, digits, _ and - make a name every system keeps), "number" (a name ending in a dot and a number reads as another's variation).</summary>
		public static string NameProblem(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return "empty";
			}
			if (GroupOf(name) != name)
			{
				return "number";
			}
			return name.All(c => c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '-') ? null : "characters";
		}

		/// <summary>The name of a content's own sound for a moment or use: its id and the moment (MyKnight_hurt, fire_bolt_hit), kept to letters, digits, _ and -.</summary>
		public static string OwnName(string contentId, string what)
		{
			StringBuilder name = new StringBuilder();
			foreach (char c in (contentId ?? "") + "_" + (what ?? ""))
			{
				if (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '-')
				{
					name.Append(c);
				}
			}
			return name.ToString().Trim('_');
		}

		/// <summary>Makes a group's files these sound files, in order (a WAV or OGG copied as it is; one file is name.ext, several are name.1.ext, name.2.ext, ...), in the folder its files were in (else the mod's sounds/), its old files taken away first; its settings file moves with it. Returns the group, or throws ArgumentException for a name the game would misread or a file that isn't a WAV or OGG. Whole or not at all (ModChange): refused first when the computer won't let Mod Studio change one of the files (ModChangeBlocked), its old files put back when a step fails on the way (ModChangeFailed).</summary>
		public static ModSoundGroup Write(string modRoot, string name, IReadOnlyList<string> sources)
		{
			if (NameProblem(name) != null)
			{
				throw new ArgumentException("a sound can't be named " + name);
			}
			List<(byte[] bytes, string extension)> files = new List<(byte[], string)>();
			foreach (string source in sources ?? new string[0])
			{
				if (!SoundFile.IsSound(source))
				{
					throw new ArgumentException(source + " isn't a WAV or OGG file");
				}
				files.Add((File.ReadAllBytes(source), Path.GetExtension(source).ToLowerInvariant()));
			}
			ModSoundGroup old = Find(modRoot, name);
			string folder = old?.Folder ?? Path.Combine(modRoot, Folder);
			string settings = old != null && File.Exists(old.SettingsPath) ? File.ReadAllText(old.SettingsPath, Encoding.UTF8) : null;
			List<string> gone = new List<string>();
			if (old != null)
			{
				gone.AddRange(old.Files);
				if (File.Exists(old.SettingsPath))
				{
					gone.Add(old.SettingsPath);
				}
				name = old.Name;
			}
			List<(string path, byte[] bytes)> made = new List<(string, byte[])>();
			for (int i = 0; i < files.Count; i++)
			{
				string file = files.Count == 1 ? name + files[i].extension : name + "." + (i + 1).ToString(CultureInfo.InvariantCulture) + files[i].extension;
				made.Add((Path.Combine(folder, file), files[i].bytes));
			}
			string settingsPath = Path.Combine(folder, name + ".json");
			bool keepSettings = settings != null && made.Count > 0;
			ModChange.Run(made.Select(m => m.path).Concat(keepSettings ? new[] { settingsPath } : new string[0]), gone, modRoot, change =>
			{
				foreach (string file in gone)
				{
					change.Delete(file);
				}
				foreach ((string path, byte[] bytes) in made)
				{
					change.WriteBytes(path, bytes);
				}
				if (keepSettings)
				{
					change.Write(settingsPath, settings);
				}
			});
			return made.Count == 0 ? null : Find(modRoot, name);
		}

		/// <summary>Adds a sound file as another variation of a group (making the group when the mod has none of that name); returns the group.</summary>
		public static ModSoundGroup Add(string modRoot, string name, string source)
		{
			List<string> files = Find(modRoot, name)?.Files ?? new List<string>();
			string scratch = Path.Combine(Path.GetTempPath(), "lokr-studio-sound-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(scratch);
			try
			{
				List<string> kept = files.Select((f, i) => Copy(f, Path.Combine(scratch, i.ToString(CultureInfo.InvariantCulture) + Path.GetExtension(f)))).ToList();
				kept.Add(source);
				return Write(modRoot, name, kept);
			}
			finally
			{
				Directory.Delete(scratch, true);
			}
		}

		/// <summary>Takes one of a group's files out (the rest numbered again; the last taken out takes the group away); returns the group, or null when nothing is left.</summary>
		public static ModSoundGroup Remove(string modRoot, string name, string file)
		{
			ModSoundGroup group = Find(modRoot, name);
			if (group == null)
			{
				return null;
			}
			string scratch = Path.Combine(Path.GetTempPath(), "lokr-studio-sound-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(scratch);
			try
			{
				List<string> kept = group.Files.Where(f => !string.Equals(Path.GetFullPath(f), Path.GetFullPath(file ?? ""), StringComparison.Ordinal)).Select((f, i) => Copy(f, Path.Combine(scratch, i.ToString(CultureInfo.InvariantCulture) + Path.GetExtension(f)))).ToList();
				return Write(modRoot, name, kept);
			}
			finally
			{
				Directory.Delete(scratch, true);
			}
		}

		/// <summary>Takes a group's files and its settings away.</summary>
		public static void Delete(string modRoot, string name)
		{
			Write(modRoot, name, new string[0]);
		}

		/// <summary>Sets a group's volume slider and loudness: its settings file written beside its first file with what isn't the game's default (Effects, 1), taken away when nothing is; whole or not at all (ModChange).</summary>
		public static void SetSettings(string modRoot, string name, string bus, float volume)
		{
			ModSoundGroup group = Find(modRoot, name);
			if (group == null)
			{
				return;
			}
			JSONObject settings = new JSONObject();
			if (!string.IsNullOrEmpty(bus) && bus != SoundBuses.Effects)
			{
				settings["bus"] = bus;
			}
			volume = (float)Math.Round(Math.Max(0, Math.Min(1, volume)), 2);
			if (Math.Abs(volume - 1f) > 0.001f)
			{
				settings["volume"] = volume;
			}
			if (settings.Count == 0)
			{
				if (File.Exists(group.SettingsPath))
				{
					ModChange.Run(null, new[] { group.SettingsPath }, modRoot, change => change.Delete(group.SettingsPath));
				}
				return;
			}
			string text = CharacterJson.Write(settings);
			ModChange.Run(new[] { group.SettingsPath }, null, modRoot, change => change.Write(group.SettingsPath, text));
		}

		/// <summary>Sound files in the mod's source folder (where the game never reads), for the modder to bring in, nearest first.</summary>
		public static List<string> InSource(string modRoot)
		{
			string source = Path.Combine(modRoot ?? "", ModFolders.Source);
			if (!Directory.Exists(source))
			{
				return new List<string>();
			}
			return Directory.GetFiles(source, "*", SearchOption.AllDirectories).Where(f => SoundFile.IsSound(f) || string.Equals(Path.GetExtension(f), ".mp3", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.Count(c => c == Path.DirectorySeparatorChar)).ThenBy(f => f, StringComparer.Ordinal).ToList();
		}

		private static void ReadSettings(ModSoundGroup group)
		{
			if (!File.Exists(group.SettingsPath))
			{
				return;
			}
			try
			{
				string text = File.ReadAllText(group.SettingsPath, Encoding.UTF8);
				JsonSyntax.Check(text);
				JSONNode settings = JSONNode.Parse(text);
				if (settings == null || !settings.IsObject || settings.Linq.Any(f => !SettingsKeys.Contains(f.Key)))
				{
					group.BadSettings = true;
					return;
				}
				group.Bus = settings.HasKey("bus") ? settings["bus"].Value : group.Bus;
				group.Volume = settings.HasKey("volume") ? settings["volume"].AsFloat : group.Volume;
			}
			catch (Exception)
			{
				group.BadSettings = true;
			}
		}

		private static string Copy(string from, string to)
		{
			File.Copy(from, to, true);
			return to;
		}
	}
}
