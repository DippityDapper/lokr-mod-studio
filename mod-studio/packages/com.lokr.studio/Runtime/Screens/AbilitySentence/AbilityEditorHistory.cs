using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Sounds;

namespace Lokr.Studio
{
	/// <summary>The ability editor's history and the parts of its words and files that follow it: Undo and Redo over its drafts and its name (a run of letters typed into the name one step), whether it differs from what was last saved, its sounds' names as words, and its own sounds and statuses renamed after it when a new one is first saved.</summary>
	public sealed partial class AbilityEditor
	{
		/// <summary>The most changes Undo goes back.</summary>
		public const int MostUndo = 100;

		private readonly List<(AbilityDraft draft, string name)> undo = new List<(AbilityDraft, string)>();

		private readonly List<(AbilityDraft draft, string name)> redo = new List<(AbilityDraft, string)>();

		private bool naming;

		private AbilityDraft savedDraft;

		private string savedName;

		/// <summary>Whether something besides its draft and name changed since it was saved (its texts, names an older program wrote badly), which going back to the saved draft doesn't undo.</summary>
		private bool otherChanges;

		/// <summary>Whether Undo has a change to go back.</summary>
		public bool CanUndo => undo.Count > 0;

		/// <summary>Whether Redo has a change undone to do again.</summary>
		public bool CanRedo => redo.Count > 0;

		/// <summary>Goes back one change (its draft and name as they were before it); whether there was one.</summary>
		public bool Undo()
		{
			return Step(undo, redo);
		}

		/// <summary>Does the last change undone again; whether there was one.</summary>
		public bool Redo()
		{
			return Step(redo, undo);
		}

		private bool Step(List<(AbilityDraft draft, string name)> from, List<(AbilityDraft draft, string name)> to)
		{
			if (from.Count == 0)
			{
				return false;
			}
			(AbilityDraft draft, string name) back = from[from.Count - 1];
			from.RemoveAt(from.Count - 1);
			to.Add((Draft, Name));
			naming = false;
			Draft = back.draft;
			Name = back.name;
			Dirty = !AtSaved;
			Changed?.Invoke();
			return true;
		}

		/// <summary>Whether it is as last saved: the saved draft itself, the saved name, and no other change (its texts, names an older program wrote badly) since.</summary>
		private bool AtSaved => ReferenceEquals(Draft, savedDraft) && Name == savedName && !otherChanges;

		/// <summary>Keeps the draft and name before a change of the draft for Undo (a new change forgets what was undone).</summary>
		private void Remember()
		{
			naming = false;
			Keep();
		}

		/// <summary>Keeps the draft and name before a change of the name for Undo, once for a run of letters typed.</summary>
		private void RememberName()
		{
			if (naming)
			{
				return;
			}
			naming = true;
			Keep();
		}

		private void Keep()
		{
			undo.Add((Draft, Name));
			if (undo.Count > MostUndo)
			{
				undo.RemoveAt(0);
			}
			redo.Clear();
		}

		/// <summary>Notes the draft and name as saved (Dirty tells a change from them).</summary>
		private void MarkSaved()
		{
			savedDraft = Draft;
			savedName = Name;
			otherChanges = false;
			naming = false;
		}

		/// <summary>The history's drafts given the id a new ability was saved under and its statuses' new ids (old id to new), so an undo never brings the ids they had before back.</summary>
		private void Renamed(string was, string now, IReadOnlyDictionary<string, string> statuses)
		{
			if (was == now && statuses.Count == 0)
			{
				return;
			}
			foreach (List<(AbilityDraft draft, string name)> list in new[] { undo, redo })
			{
				for (int i = 0; i < list.Count; i++)
				{
					if (list[i].draft.Id == was)
					{
						AbilityDraft moved = list[i].draft.Clone();
						moved.Id = now;
						RenameStatuses(moved, statuses);
						list[i] = (moved, list[i].name);
					}
				}
			}
		}

		/// <summary>The ids a new ability had when statuses of its own were made for it (NewStatusId), which they start with.</summary>
		private readonly HashSet<string> statusStems = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>A new ability's own statuses' ids once it is first saved under id (bottle_toss_status, not new_ability_status, when it was named after they were made), old id to new: each status card made while it was new that still starts with the id it had then, when the new id is free and no other ability of the mod names either; none for an advanced one (its JSON is kept as written).</summary>
		private Dictionary<string, string> StatusesFollowing(AbilityDraft named)
		{
			Dictionary<string, string> renamed = new Dictionary<string, string>(StringComparer.Ordinal);
			if (named.IsAdvanced || statusStems.Count == 0 || named.Statuses.Count == 0)
			{
				return renamed;
			}
			HashSet<string> taken = new HashSet<string>(named.Statuses.Select(c => c.Id), StringComparer.Ordinal);
			List<string> others = OtherAbilitiesFiles(named.Id);
			foreach (StatusCard card in named.Statuses)
			{
				string stem = statusStems.Where(s => s != named.Id && card.Id.StartsWith(s + "_", StringComparison.Ordinal)).OrderByDescending(s => s.Length).FirstOrDefault();
				if (stem == null)
				{
					continue;
				}
				string now = named.Id + card.Id.Substring(stem.Length);
				if (taken.Contains(now) || others.Any(text => text.Contains("\"" + card.Id + "\"") || text.Contains("\"" + now + "\"")))
				{
					continue;
				}
				renamed[card.Id] = now;
				taken.Add(now);
			}
			return renamed;
		}

		/// <summary>A draft's statuses of its own renamed (old id to new), with every effect and condition naming them, its statuses' own effects too.</summary>
		private static void RenameStatuses(AbilityDraft draft, IReadOnlyDictionary<string, string> renamed)
		{
			if (renamed.Count == 0)
			{
				return;
			}
			foreach (StatusCard card in draft.Statuses)
			{
				card.Id = renamed.TryGetValue(card.Id, out string now) ? now : card.Id;
			}
			IEnumerable<AbilityEffect> roots = new[] { draft.Main }.Concat(draft.Then).Concat(draft.Always?.Effects ?? Enumerable.Empty<AbilityEffect>()).Concat(draft.Statuses.SelectMany(c => c.Body.Effects));
			foreach (AbilityEffect root in roots)
			{
				for (AbilityEffect effect = root; effect != null; effect = effect.Otherwise)
				{
					if (effect.StatusId != null && renamed.TryGetValue(effect.StatusId, out string given))
					{
						effect.StatusId = given;
					}
					if (effect.If?.StatusId != null && renamed.TryGetValue(effect.If.StatusId, out string asked))
					{
						effect.If.StatusId = asked;
					}
				}
			}
		}

		/// <summary>Its texts with the words of statuses renamed (old id to new) under their new keys: as set here, else as its mod has them.</summary>
		private Dictionary<string, string> TextsMoved(IReadOnlyDictionary<string, string> statuses)
		{
			Dictionary<string, string> moved = new Dictionary<string, string>(texts);
			foreach (KeyValuePair<string, string> status in statuses ?? new Dictionary<string, string>())
			{
				foreach ((string was, string now) in new[] { (StatusCard.NameKeyOf(status.Key), StatusCard.NameKeyOf(status.Value)), (new StatusCard { Id = status.Key }.DescriptionKey, new StatusCard { Id = status.Value }.DescriptionKey) })
				{
					string text = TextOf(was);
					moved.Remove(was);
					if (text != null)
					{
						moved[now] = text;
					}
				}
			}
			return moved;
		}

		/// <summary>The ability files of the mod's other abilities, as text.</summary>
		private List<string> OtherAbilitiesFiles(string id)
		{
			List<string> files = new List<string>();
			foreach ((string other, string file) in AbilityFiles.List(ModRoot))
			{
				if (other == id || other == Draft.Id || !File.Exists(file))
				{
					continue;
				}
				try
				{
					files.Add(File.ReadAllText(file));
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					UnityEngine.Debug.LogWarning("STUDIO_ABILITY_SCREEN " + file + " couldn't be read for its statuses: " + exception.Message);
				}
			}
			return files;
		}

		/// <summary>A sound's name as words for the sentence: the game's without its "krl_" and kind ("krl_sfx_combatGeneric_arrowRelease" is "Combat generic arrow release"; PlainPictures.Sound's stand-in while the tutorials' pictures are taken), the mod's own as its name in words ("bottle_toss_hit" is "Bottle toss hit").</summary>
		public static string SoundWords(string name)
		{
			(string family, string rest) = SoundParts(name);
			if (family == null)
			{
				return name ?? "";
			}
			return PlainPictures.Sound(name, rest == null ? family : family + " " + char.ToLowerInvariant(rest[0]) + rest.Substring(1));
		}

		/// <summary>A sound's name in words as its family and the rest, for lists grouped by family: the game's "krl_sfx_combatGeneric_arrowRelease" is ("Combat generic", "Arrow release"); a name of one part is (its words, null); (null, null) for none.</summary>
		public static (string family, string rest) SoundParts(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return (null, null);
			}
			List<string> parts = name.Trim().Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries).ToList();
			if (parts.Count > 1 && string.Equals(parts[0], "krl", StringComparison.OrdinalIgnoreCase))
			{
				parts.RemoveAt(0);
				if (parts.Count > 1 && SoundKinds.Contains(parts[0].ToLowerInvariant()))
				{
					parts.RemoveAt(0);
				}
			}
			string family = FamilyWords(parts[0]);
			string rest = parts.Count > 1 ? Lokr.Studio.Effects.LookNames.Words(string.Join("_", parts.Skip(1))) : null;
			if (string.IsNullOrEmpty(family))
			{
				return (name.Trim(), null);
			}
			return (family, string.IsNullOrEmpty(rest) ? null : rest);
		}

		private static readonly HashSet<string> SoundKinds = new HashSet<string> { "sfx", "va", "vo", "ui", "amb", "mus", "music" };

		private static List<string[]> nameRuns;

		/// <summary>Words too small to name a unit alone: a run of only these (the "The" of "The Overseer") keeps no capitals.</summary>
		private static readonly HashSet<string> SmallWords = new HashSet<string>(StringComparer.Ordinal) { "the", "a", "an", "of", "and" };

		/// <summary>A sound family's name in words ("combatGerald" is "Combat Gerald", "combatGeneric" "Combat generic", a mod's "AnaTheAdventurer" "Ana the adventurer"): split where the case changes, the first word capitalised, a run of words that starts the name of one of the game's units keeping its capitals (NameRuns; not a run of SmallWords alone), letters written all in capitals kept so, the rest lower case.</summary>
		public static string FamilyWords(string family)
		{
			List<string> words = System.Text.RegularExpressions.Regex.Matches(family ?? "", "[A-Z]?[a-z]+|[A-Z]+(?![a-z])|[0-9]+").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).ToList();
			if (words.Count == 0)
			{
				return Lokr.Studio.Effects.LookNames.Words(family);
			}
			List<string> lower = words.Select(w => w.ToLowerInvariant()).ToList();
			bool[] named = new bool[words.Count];
			List<string[]> names = NameRuns();
			for (int i = 0; i < words.Count;)
			{
				int end = i;
				for (int j = words.Count; j > i && end == i; j--)
				{
					string[] run = lower.Skip(i).Take(j - i).ToArray();
					if (run.Any(w => !SmallWords.Contains(w)) && names.Any(n => n.Length >= run.Length && run.Select((w, k) => n[k] == w).All(same => same)))
					{
						end = j;
					}
				}
				for (int k = i; k < end; k++)
				{
					named[k] = true;
				}
				i = end > i ? end : i + 1;
			}
			IEnumerable<string> said = words.Select((w, i) => w.Length > 1 && w.All(char.IsUpper) ? w : i == 0 || named[i] ? char.ToUpperInvariant(w[0]) + lower[i].Substring(1) : lower[i]);
			return string.Join(" ", said);
		}

		/// <summary>The game's units' names as runs of lower-case words ("gerald", "sylvan elf", "krum thak ragestorm"), read once a session from its content's text; none when it can't be read.</summary>
		private static List<string[]> NameRuns()
		{
			if (nameRuns != null)
			{
				return nameRuns;
			}
			nameRuns = new List<string[]>();
			try
			{
				ContentCatalogue catalogue = StudioContent.Load(null).Catalogue;
				foreach (string name in catalogue.Units.Where(u => u.mod == null).Select(u => catalogue.Text(u.nameKey)).Where(n => !string.IsNullOrEmpty(n)).Distinct())
				{
					string[] run = System.Text.RegularExpressions.Regex.Matches(name, "[A-Za-z]+").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value.ToLowerInvariant()).ToArray();
					if (run.Length > 0)
					{
						nameRuns.Add(run);
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_SOUNDS the game's unit names couldn't be read for sound words: " + exception.Message);
			}
			return nameRuns;
		}

		/// <summary>A new ability's own sounds renamed after the id it is first saved under (bottle_toss_hit, not new_ability_hit, when it was named after its sounds were added): each of its two sounds that is a sound of the mod's own named for its moment ("..._use", "..._hit"), used by no other ability of the mod, and whose new name is free; the draft given the new names. Returns the files written and taken away.</summary>
		private List<string> OwnSoundsFollow(AbilityDraft named)
		{
			List<string> touched = new List<string>();
			if (string.IsNullOrEmpty(ModRoot) || !Directory.Exists(ModRoot))
			{
				return touched;
			}
			HashSet<string> others = OtherAbilitiesSounds(named.Id);
			named.UseSound = Follow(named.UseSound, ModSoundGroups.OwnName(named.Id, "use"), "use", others, touched);
			named.HitSound = Follow(named.HitSound, ModSoundGroups.OwnName(named.Id, "hit"), "hit", others, touched);
			return touched;
		}

		private string Follow(string sound, string wanted, string moment, HashSet<string> others, List<string> touched)
		{
			if (string.IsNullOrEmpty(sound) || string.Equals(sound, wanted, StringComparison.OrdinalIgnoreCase) || !sound.EndsWith("_" + moment, StringComparison.OrdinalIgnoreCase) || others.Contains(sound))
			{
				return sound;
			}
			ModSoundGroup group = ModSoundGroups.Find(ModRoot, sound);
			if (group == null || ModSoundGroups.Find(ModRoot, wanted) != null || ModSoundGroups.NameProblem(wanted) != null)
			{
				return sound;
			}
			try
			{
				List<string> old = group.Files.Concat(File.Exists(group.SettingsPath) ? new[] { group.SettingsPath } : new string[0]).ToList();
				ModSoundGroup made = ModSoundGroups.Write(ModRoot, wanted, group.Files);
				if (made == null)
				{
					return sound;
				}
				ModSoundGroups.SetSettings(ModRoot, wanted, group.Bus, group.Volume);
				ModSoundGroups.Delete(ModRoot, group.Name);
				touched.AddRange(old.Select(Path.GetFullPath));
				touched.AddRange(made.Files.Select(Path.GetFullPath));
				return made.Name;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
			{
				UnityEngine.Debug.LogWarning("STUDIO_ABILITY_SCREEN " + sound + " couldn't be renamed " + wanted + ": " + exception.Message);
				return sound;
			}
		}

		/// <summary>The sounds the mod's other abilities play.</summary>
		private HashSet<string> OtherAbilitiesSounds(string id)
		{
			HashSet<string> sounds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach ((string other, string file) in AbilityFiles.List(ModRoot))
			{
				if (other == id || other == Draft.Id)
				{
					continue;
				}
				AbilityDraft read = AbilityFiles.Load(ModRoot, other);
				foreach (string sound in new[] { read?.UseSound, read?.HitSound }.Where(s => !string.IsNullOrEmpty(s)))
				{
					sounds.Add(sound);
				}
			}
			return sounds;
		}
	}
}
