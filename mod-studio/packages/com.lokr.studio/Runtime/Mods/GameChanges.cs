using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>What of the game's own content a change is about: one of its heroes, an enemy or an ability.</summary>
	public enum GameChangeKind
	{
		Hero,
		Enemy,
		Ability
	}

	/// <summary>One of the game's own heroes, enemies or abilities a mod changes: its id (a character's as the workbench opens it, an ability's), its name in the game's words, the mod's patch it is in (as the mod's own path), whether it is saved whole (the same id replaced) and how many of the game's values it changes (keys set or taken out, its roster entry's and its words included).</summary>
	public sealed class GameChange
	{
		public GameChangeKind Kind;

		public string Id;

		public string Name;

		public string File;

		public bool Whole;

		public int Count;
	}

	/// <summary>The game's own content a mod changes, read from its patches (GameUnitPatches, GameAbilityPatches): for the mod's page, each with Open and Undo all changes, which takes the mod's changes to it away (its entries in the patch, the patch itself once empty, a hero's roster patch, its words and portraits over the game's, its recoloured look, the program's notes), whole or not at all (ModChange).</summary>
	public static class GameChanges
	{
		/// <summary>The game's heroes, enemies and abilities a mod changes, heroes first, then enemies, then abilities, each by name.</summary>
		public static List<GameChange> Of(string modRoot, ICharacterSource source)
		{
			List<GameChange> found = new List<GameChange>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return found;
			}
			Dictionary<string, string> previous = Previous(source);
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			foreach (CharacterUnitFile file in GameUnitPatches.In(modRoot, source).Where(f => f.Root != null))
			{
				JSONNode patch = CharacterJson.Read(file.Text);
				foreach (CharacterUnit unit in file.Units.Where(u => file.Named.Contains(u.Id)))
				{
					string first = FirstLevel(source, unit.Id, previous);
					string id = GameUnitPatches.CharacterIdOf(source, first) ?? first;
					if (!seen.Add(id))
					{
						continue;
					}
					List<CharacterUnit> levels = GameUnitPatches.LevelsOf(source, first);
					string uniqueId = new CharacterChain(null, source).FieldText(first, "UniqueId");
					found.Add(new GameChange
					{
						Kind = CharacterStart.IsHero(source, first) ? GameChangeKind.Hero : GameChangeKind.Enemy,
						Id = id,
						Name = CharacterStart.NameOf(source, first),
						File = CharacterFiles.Relative(modRoot, file.Path),
						Whole = levels.Count > 0 && levels.All(l => file.Whole.Contains(l.Id)),
						Count = levels.Sum(l => GameUnitPatches.Count(GameUnitPatches.At(patch, l))) + RosterCount(modRoot, uniqueId) + TextKeys(modRoot, UnitTextKeys(source, first)).Count
					});
				}
			}
			foreach ((string id, string file) in GameAbilityPatches.In(modRoot))
			{
				if (!seen.Add("ability:" + id))
				{
					continue;
				}
				JSONNode entry = CharacterJson.Read(System.IO.File.ReadAllText(file))?[id];
				AbilityDraft draft = GameAbilityPatches.Original(id);
				found.Add(new GameChange
				{
					Kind = GameChangeKind.Ability,
					Id = id,
					Name = (draft == null ? null : source?.Text(draft.NameKey, CharacterText.English)) ?? id,
					File = CharacterFiles.Relative(modRoot, file),
					Whole = GameAbilityPatches.Load(modRoot, id)?.GameWhole ?? false,
					Count = GameUnitPatches.Count(entry) + (draft == null ? 0 : TextKeys(modRoot, new[] { draft.NameKey, draft.DescriptionKey }).Count)
				});
			}
			return found.OrderBy(c => c.Kind).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
		}

		/// <summary>Takes a mod's changes to one of the game's heroes, enemies or abilities away, whole or not at all (ModChange): its entries in its patch (the patch deleted once empty), for a hero its roster patch, its words over the game's in the mod's text tables, its portraits over the game's and the program's notes on it; any of it open on the workbench is forgotten.</summary>
		public static void UndoAll(string modRoot, GameChange change, ICharacterSource source)
		{
			modRoot = Path.GetFullPath(modRoot);
			Dictionary<string, string> written = new Dictionary<string, string>(StringComparer.Ordinal);
			List<string> removed = new List<string>();
			if (change.Kind == GameChangeKind.Ability)
			{
				AbilityDraft draft = GameAbilityPatches.Original(change.Id);
				string patchFile = GameAbilityPatches.In(modRoot).Where(a => a.id == change.Id).Select(a => a.file).FirstOrDefault();
				Take(patchFile, root => root.Remove(change.Id) != null, written, removed);
				if (draft != null)
				{
					TakeTexts(modRoot, new[] { draft.NameKey, draft.DescriptionKey }, written);
				}
				removed.Add(AbilityCopy.NoteOf(modRoot, change.Id));
				removed.Add(AbilityEditor.NotesPath(modRoot, change.Id));
			}
			else
			{
				List<CharacterUnit> levels = GameUnitPatches.LevelsOf(source, FirstLevel(source, change.Id, Previous(source)));
				string patchFile = levels.Count == 0 ? null : GameUnitPatches.PatchPath(modRoot, GameUnitPatches.FileName(levels[0].File.Path));
				Take(patchFile, root => GameUnitPatches.Take(root, levels), written, removed);
				string first = levels.Count > 0 ? levels[0].Id : change.Id;
				string uniqueId = new CharacterChain(null, source).FieldText(first, "UniqueId");
				if (!string.IsNullOrEmpty(uniqueId))
				{
					removed.Add(Path.Combine(modRoot, CharacterFiles.RosterFolder, uniqueId + GameUnitPatches.Suffix));
					foreach (PortraitSlot slot in Enum.GetValues(typeof(PortraitSlot)))
					{
						removed.Add(Path.Combine(modRoot, CharacterFiles.ImagesAssets.Replace('/', Path.DirectorySeparatorChar), CharacterIds.PortraitPicture(slot, uniqueId) + ".png"));
					}
				}
				TakeTexts(modRoot, UnitTextKeys(source, first), written);
				removed.Add(Path.Combine(modRoot, CharacterFiles.NotesFolder.Replace('/', Path.DirectorySeparatorChar), change.Id + ".json"));
				Lokr.Studio.Effects.VariantDraft look = Lokr.Studio.Effects.ParticleFiles.LoadVariant(modRoot, change.Id + "Look");
				if (look != null && look.Kind == "unit")
				{
					removed.Add(Path.GetFullPath(Lokr.Studio.Effects.ParticleFiles.PathOf(modRoot, Lokr.Studio.Effects.ParticleFiles.VariantsFolder, change.Id + "Look")));
				}
			}
			removed = removed.Where(p => p != null && System.IO.File.Exists(p) && !written.ContainsKey(p)).Distinct().ToList();
			ModChange.Run(written.Keys, removed, modRoot, run =>
			{
				foreach (KeyValuePair<string, string> file in written)
				{
					System.IO.File.WriteAllText(file.Key, file.Value, new UTF8Encoding(false));
				}
				foreach (string path in removed)
				{
					System.IO.File.Delete(path);
				}
			});
			if (change.Kind != GameChangeKind.Ability)
			{
				WorkbenchSession.Opened(modRoot, change.Id)?.Forget();
			}
		}

		/// <summary>The text keys of a game unit's words a mod may lay over the game's: its name (and its further names), its story and its recruit lines.</summary>
		public static List<string> UnitTextKeys(ICharacterSource source, string firstLevel)
		{
			CharacterChain chain = new CharacterChain(null, source);
			string nameKey = chain.FieldText(firstLevel, "Name");
			string uniqueId = chain.FieldText(firstLevel, "UniqueId") ?? firstLevel;
			List<string> keys = new List<string>();
			if (nameKey != null)
			{
				keys.Add(CharacterIds.NameText(nameKey));
				keys.Add(CharacterIds.LoreText(nameKey));
				keys.Add("UNIT_" + nameKey + "_NAME_*");
			}
			foreach (RecruitLine line in Enum.GetValues(typeof(RecruitLine)))
			{
				keys.Add(CharacterIds.RecruitText(uniqueId, line));
			}
			return keys;
		}

		/// <summary>The keys of these a mod's text tables hold (a key ending in * any key starting so).</summary>
		public static List<string> TextKeys(string modRoot, IEnumerable<string> keys)
		{
			List<string> wanted = keys.Where(k => !string.IsNullOrEmpty(k)).ToList();
			HashSet<string> held = new HashSet<string>(StringComparer.Ordinal);
			foreach ((string path, JSONNode root) in Tables(modRoot))
			{
				foreach (string key in root.Keys)
				{
					if (wanted.Any(w => w.EndsWith("*", StringComparison.Ordinal) ? key.StartsWith(w.Substring(0, w.Length - 1), StringComparison.Ordinal) : key == w))
					{
						held.Add(key);
					}
				}
			}
			return held.OrderBy(k => k, StringComparer.Ordinal).ToList();
		}

		/// <summary>The keys a hero's roster patch sets, its id aside (0 without one).</summary>
		private static int RosterCount(string modRoot, string uniqueId)
		{
			if (string.IsNullOrEmpty(uniqueId))
			{
				return 0;
			}
			string path = Path.Combine(modRoot, CharacterFiles.RosterFolder, uniqueId + GameUnitPatches.Suffix);
			JSONNode patch = System.IO.File.Exists(path) ? CharacterJson.Read(System.IO.File.ReadAllText(path)) : null;
			if (CharacterJson.Missing(patch) || !patch.IsObject)
			{
				return 0;
			}
			JSONNode counted = patch.Clone();
			counted.Remove("id");
			return GameUnitPatches.Count(counted);
		}

		/// <summary>A game unit's first level: the unit itself, or the unit whose next level it is, back to the first.</summary>
		private static string FirstLevel(ICharacterSource source, string unitId, Dictionary<string, string> previous)
		{
			CharacterUnit unit = source?.Unit(unitId);
			if (unit?.Character != null)
			{
				return unit.File.Units.First(u => u.Character == unit.Character).Id;
			}
			string first = unitId;
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			while (previous.TryGetValue(first, out string before) && seen.Add(before))
			{
				first = before;
			}
			return first;
		}

		/// <summary>Each game unit named as another's next level, by the unit it follows.</summary>
		private static Dictionary<string, string> Previous(ICharacterSource source)
		{
			Dictionary<string, string> previous = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (string id in source?.UnitIds ?? new List<string>())
			{
				CharacterUnit unit = source.Unit(id);
				if (unit?.Character == null && !string.IsNullOrEmpty(unit?.Next) && !previous.ContainsKey(unit.Next))
				{
					previous[unit.Next] = id;
				}
			}
			return previous;
		}

		/// <summary>A patch file with what take takes out of it: written again, or deleted when nothing is left.</summary>
		private static void Take(string path, Func<JSONNode, bool> take, Dictionary<string, string> written, List<string> removed)
		{
			if (path == null || !System.IO.File.Exists(path))
			{
				return;
			}
			JSONNode root = CharacterJson.Read(System.IO.File.ReadAllText(path));
			if (CharacterJson.Missing(root) || !root.IsObject || !take(root))
			{
				return;
			}
			if (root.Count == 0)
			{
				removed.Add(path);
			}
			else
			{
				written[path] = CharacterJson.Write(root);
			}
		}

		/// <summary>The mod's text tables with these keys taken out (a key ending in * every key starting so).</summary>
		private static void TakeTexts(string modRoot, IEnumerable<string> keys, Dictionary<string, string> written)
		{
			List<string> held = TextKeys(modRoot, keys);
			if (held.Count == 0)
			{
				return;
			}
			foreach ((string path, JSONNode root) in Tables(modRoot))
			{
				bool changed = false;
				foreach (string key in held.Where(root.HasKey))
				{
					root.Remove(key);
					changed = true;
				}
				if (changed)
				{
					written[path] = CharacterJson.Write(root);
				}
			}
		}

		/// <summary>The mod's text tables (strings/&lt;language&gt;.json at its root and in its packages), each by full path with its tree.</summary>
		private static List<(string path, JSONNode root)> Tables(string modRoot)
		{
			List<(string, JSONNode)> tables = new List<(string, JSONNode)>();
			foreach (string folder in Ironhide.Legends.Model.Content.ModFolders.In(modRoot, Ironhide.Legends.Model.Content.ModFolders.Strings))
			{
				foreach (string path in Directory.GetFiles(folder, "*.json").Where(p => !GameAbilityPatches.IsPatch(p)).OrderBy(p => p, StringComparer.Ordinal))
				{
					JSONNode root = CharacterJson.Read(System.IO.File.ReadAllText(path));
					if (!CharacterJson.Missing(root) && root.IsObject)
					{
						tables.Add((Path.GetFullPath(path), root));
					}
				}
			}
			return tables;
		}
	}
}
