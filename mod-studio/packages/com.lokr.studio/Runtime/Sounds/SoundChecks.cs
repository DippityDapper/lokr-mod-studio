using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Sounds
{
	/// <summary>The sound checks: a sound named that neither the game nor a mod in the folder has (nothing plays), and the mod's own sounds' files the game can't read (an MP3, a broken WAV, Opus in an OGG, no sound in it), long ones (a warning) and settings files it can't read; a character's moment with no sound where the game's units of its kind have one (a note, Use that sound its fix); the mod's own sounds nothing of the mod plays (a note); each with its fix. A file's reading is kept until it changes, so checks run on every change cheaply.</summary>
	public static class SoundChecks
	{
		private static readonly Dictionary<string, (long size, DateTime stamp, SoundFileInfo info)> read = new Dictionary<string, (long, DateTime, SoundFileInfo)>(StringComparer.Ordinal);

		/// <summary>A character's sound problems: each moment's; with the game's units (game given), the moments that play no sound where a game unit of its kind has one, as one note (Values: what, the moments' keys one a line; unit, the game unit's name when one gave them all, else ""), its fix giving each moment that unit's sound (FixValues: what, sound, one a line alike). A moment silenced on purpose (a blank sound) isn't one.</summary>
		public static List<PanelProblem> Of(CharacterDraft draft, ICharacterSource game = null)
		{
			List<PanelProblem> problems = new List<PanelProblem>();
			List<(string moment, string unit, string sound)> silent = new List<(string, string, string)>();
			foreach (SoundMoment moment in CharacterSounds.For(draft.Kind))
			{
				if (draft.Sounds.TryGetValue(moment.Key, out string name))
				{
					problems.AddRange(Of(draft.ModRoot, moment.Key, name));
				}
				if (game != null && !draft.Sounds.ContainsKey(moment.Key) && string.IsNullOrWhiteSpace(CharacterSounds.Played(draft, moment.Key)))
				{
					(string unit, string sound)? like = GameExample(game, draft.Kind, moment.Key);
					if (like != null)
					{
						silent.Add((moment.Key, like.Value.unit, like.Value.sound));
					}
				}
			}
			if (silent.Count > 0)
			{
				string unit = silent.Select(s => s.unit).Distinct().Count() == 1 ? UnitName(game, silent[0].unit) : "";
				PanelProblem missing = PanelProblem.Of(PanelProblems.SoundMissing, false, PanelProblems.FixUseSound, ("what", string.Join("\n", silent.Select(s => s.moment))), ("unit", unit), ("kind", draft.Kind == CharacterKind.Enemy ? "enemy" : "hero"), ("count", silent.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))).Fixing("what", string.Join("\n", silent.Select(s => s.moment))).Fixing("sound", string.Join("\n", silent.Select(s => s.sound))).Fixing("unit", unit);
				missing.Note = true;
				problems.Add(missing);
			}
			return problems;
		}

		/// <summary>The moments and sounds a SoundMissing problem's fix gives, paired (its what and sound, one a line).</summary>
		public static List<(string moment, string sound)> Given(PanelProblem problem)
		{
			return Given(problem?.FixValue("what"), problem?.FixValue("sound"));
		}

		/// <summary>Moments and sounds, one a line, paired.</summary>
		public static List<(string moment, string sound)> Given(string moments, string sounds)
		{
			string[] what = (moments ?? "").Split('\n');
			string[] played = (sounds ?? "").Split('\n');
			return Enumerable.Range(0, Math.Min(what.Length, played.Length)).Where(i => what[i].Length > 0 && played[i].Length > 0).Select(i => (what[i], played[i])).ToList();
		}

		/// <summary>A game unit's name in English, else its id.</summary>
		private static string UnitName(ICharacterSource game, string unit)
		{
			string key = new CharacterChain(null, game).FieldText(unit, "Name");
			return (key == null ? null : game.Text(CharacterIds.NameText(key), CharacterText.English)) ?? unit;
		}

		/// <summary>The units a kind's missing sounds are taken from, first found first: the game's melee hero, its common orc.</summary>
		public static readonly IReadOnlyDictionary<CharacterKind, string[]> Examples = new Dictionary<CharacterKind, string[]>
		{
			[CharacterKind.Hero] = new[] { "RLHumanGeraldLightSeekerLvl1" },
			[CharacterKind.Enemy] = new[] { "OrcWarrior" }
		};

		private static readonly Dictionary<(ICharacterSource, CharacterKind, string), (string, string)?> examples = new Dictionary<(ICharacterSource, CharacterKind, string), (string, string)?>();

		/// <summary>A game unit of a kind that plays a sound at a moment, and that sound: the kind's example unit (Examples) when it has one, else the first of the game's heroes or enemies that does; null when none does. Kept once found.</summary>
		public static (string unit, string sound)? GameExample(ICharacterSource game, CharacterKind kind, string moment)
		{
			if (examples.TryGetValue((game, kind, moment), out (string, string)? known))
			{
				return known;
			}
			CharacterChain chain = new CharacterChain(null, game);
			(string, string)? found = null;
			foreach (string unit in Examples[kind].Concat(kind == CharacterKind.Hero ? game.Heroes : game.Enemies))
			{
				if (game.Unit(unit) == null)
				{
					continue;
				}
				Dictionary<string, string> sounds = CharacterSounds.Merged(chain, unit);
				if (sounds.TryGetValue(moment, out string sound) && !string.IsNullOrWhiteSpace(sound))
				{
					found = (unit, sound.Trim());
					break;
				}
			}
			examples[(game, kind, moment)] = found;
			return found;
		}

		/// <summary>The mod's own sounds nothing of the mod names (a note each): no unit, ability, encounter or other JSON file of the mod (or unsaved file given, by full path) holds the sound's name as a text; a sound in place of one of the game's (SoundReplacements) is played by the game, so never one of them.</summary>
		public static List<PanelProblem> Unused(string modRoot, IReadOnlyDictionary<string, string> unsaved = null)
		{
			List<PanelProblem> problems = new List<PanelProblem>();
			List<ModSoundGroup> own = ModSoundGroups.In(modRoot);
			if (own.Count == 0)
			{
				return problems;
			}
			HashSet<string> named = Named(modRoot, unsaved);
			foreach (ModSoundGroup group in own.Where(g => !named.Contains(g.Name) && !SoundReplacements.Replaces(g)))
			{
				PanelProblem unused = PanelProblem.Of(PanelProblems.SoundUnused, false, null, ("name", group.Name));
				unused.Note = true;
				problems.Add(unused);
			}
			return problems;
		}

		/// <summary>Every text value of the mod's JSON files (its sounds' own settings left out), an unsaved file's text in place of what's on disk.</summary>
		private static HashSet<string> Named(string modRoot, IReadOnlyDictionary<string, string> unsaved)
		{
			HashSet<string> named = new HashSet<string>(StringComparer.Ordinal);
			string root = Path.GetFullPath(modRoot);
			HashSet<string> sounds = new HashSet<string>(ModSoundGroups.Folders(modRoot).Select(f => Path.GetFullPath(f)), StringComparer.Ordinal);
			IEnumerable<string> files = Directory.Exists(root) ? Directory.GetFiles(root, "*.json", SearchOption.AllDirectories).Select(Path.GetFullPath) : Enumerable.Empty<string>();
			files = files.Concat((unsaved ?? new Dictionary<string, string>()).Keys.Select(Path.GetFullPath).Where(f => f.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)));
			foreach (string file in files.Distinct().Where(f => !sounds.Any(folder => f.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal))))
			{
				try
				{
					string text = unsaved != null && unsaved.TryGetValue(file, out string held) ? held : File.ReadAllText(file);
					Texts(OrderedJson.Parse(text), named);
				}
				catch (Exception exception) when (exception is IOException || exception is FormatException || exception is UnauthorizedAccessException)
				{
					continue;
				}
			}
			return named;
		}

		private static void Texts(OrderedJson node, HashSet<string> named)
		{
			if (node == null)
			{
				return;
			}
			if (node.IsObject)
			{
				foreach (KeyValuePair<string, OrderedJson> member in node.Members)
				{
					Texts(member.Value, named);
				}
			}
			else if (node.IsArray)
			{
				foreach (OrderedJson item in node.Items)
				{
					Texts(item, named);
				}
			}
			else if (node.IsString)
			{
				named.Add(node.Text.Trim());
			}
		}

		/// <summary>An ability's sound problems: its sound as it is used and as it strikes.</summary>
		public static List<PanelProblem> Of(string modRoot, AbilityDraft draft)
		{
			List<PanelProblem> problems = new List<PanelProblem>();
			problems.AddRange(Of(modRoot, "use", draft.UseSound));
			problems.AddRange(Of(modRoot, "hit", draft.HitSound));
			return problems;
		}

		/// <summary>The problems of one sound a thing names for a use (a moment's key, "use" or "hit"): none for no sound; plays nothing when no one has it; its files' and settings' problems when it is the mod's own.</summary>
		public static List<PanelProblem> Of(string modRoot, string what, string name)
		{
			List<PanelProblem> problems = new List<PanelProblem>();
			if (string.IsNullOrWhiteSpace(name))
			{
				return problems;
			}
			name = name.Trim();
			ModSoundGroup own = ModSoundGroups.Find(modRoot, name);
			if (own == null)
			{
				if (!GameSounds.Has(name) && !InOtherMods(modRoot, name))
				{
					problems.Add(PanelProblem.Of(PanelProblems.SoundPlaysNothing, false, PanelProblems.FixPickSound, ("what", what), ("name", name)).Fixing("what", what));
				}
				return problems;
			}
			problems.AddRange(OfGroup(own));
			return problems;
		}

		/// <summary>The problems of one of the mod's own sounds: each file's, then its settings'.</summary>
		public static List<PanelProblem> OfGroup(ModSoundGroup group)
		{
			List<PanelProblem> problems = new List<PanelProblem>();
			foreach (string file in group.Files)
			{
				SoundFileInfo info = Inspect(file);
				if (info.Problem == null)
				{
					continue;
				}
				bool error = info.Problem != SoundProblems.Long;
				PanelProblem problem = PanelProblem.Of(PanelProblems.SoundFile, error, error ? PanelProblems.FixRemoveFile : null, ("name", group.Name), ("file", Path.GetFileName(file)), ("problem", info.Problem), ("why", info.Why ?? ""), ("seconds", Math.Round(info.Seconds).ToString(System.Globalization.CultureInfo.InvariantCulture)));
				problems.Add(error ? problem.Fixing("name", group.Name).Fixing("file", file) : problem);
			}
			if (group.BadSettings)
			{
				problems.Add(PanelProblem.Of(PanelProblems.SoundSettings, true, PanelProblems.FixSettings, ("name", group.Name)).Fixing("name", group.Name));
			}
			return problems;
		}

		/// <summary>A sound file's reading, kept until the file changes.</summary>
		public static SoundFileInfo Inspect(string path)
		{
			FileInfo file = new FileInfo(path ?? "");
			if (!file.Exists)
			{
				return SoundFile.Inspect(path);
			}
			if (read.TryGetValue(file.FullName, out (long size, DateTime stamp, SoundFileInfo info) known) && known.size == file.Length && known.stamp == file.LastWriteTimeUtc)
			{
				return known.info;
			}
			SoundFileInfo info = SoundFile.Inspect(file.FullName);
			read[file.FullName] = (file.Length, file.LastWriteTimeUtc, info);
			return info;
		}

		/// <summary>Whether another mod in the same mods folder has a sound of this name (a mod may play another's).</summary>
		private static bool InOtherMods(string modRoot, string name)
		{
			string folder = string.IsNullOrEmpty(modRoot) ? null : Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			if (folder == null || !Directory.Exists(folder))
			{
				return false;
			}
			foreach (string other in Directory.GetDirectories(folder).Where(d => !string.Equals(Path.GetFullPath(d), Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal) && File.Exists(Path.Combine(d, "mod.json"))))
			{
				if (ModSoundGroups.Find(other, name) != null)
				{
					return true;
				}
			}
			return false;
		}
	}
}
