using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The game's own abilities as a mod changes them: each a patch of the game's ability file it is in (abilities/&lt;the game's file&gt;.patch.json, as the game merges it: GamePatch), read as that file with the patch merged in (a draft whose GameFile names it), so the ability screen opens and saves the game's ability under its own id; saving writes only what differs from the game's (or the whole ability, when it is replaced whole), the patch's other abilities kept.</summary>
	public static class GameAbilityPatches
	{
		private static ContentSet readFrom;

		private static Dictionary<string, string> fileTexts;

		private static Dictionary<string, string> fileOf;

		/// <summary>The patch file name's ending.</summary>
		public const string Suffix = ContentFileSystem.PatchSuffix + ".json";

		/// <summary>The game's ability file an ability of the game is in (its name, without folder or ending), or null when the game hasn't it.</summary>
		public static string GameFileOf(string id)
		{
			Read();
			return id != null && fileOf.TryGetValue(id, out string file) ? file : null;
		}

		/// <summary>A game ability file's text by its name, or null.</summary>
		public static string GameFileText(string file)
		{
			Read();
			return file != null && fileTexts.TryGetValue(file, out string text) ? text : null;
		}

		/// <summary>A game ability as its file writes it, or null.</summary>
		public static JSONNode GameAbility(string id)
		{
			string file = GameFileOf(id);
			JSONNode root = file == null ? null : CharacterJson.Read(GameFileText(file));
			return CharacterJson.Missing(root) || !root.HasKey(id) ? null : root[id];
		}

		/// <summary>The patch a mod writes for a game ability file of this name.</summary>
		public static string PatchPath(string modRoot, string gameFile)
		{
			return Path.Combine(Path.GetFullPath(modRoot), AbilityFiles.Folder, gameFile + Suffix);
		}

		/// <summary>The game's abilities a mod changes, each by id with its patch file, in file then key order: every key of a patch in the mod's abilities folder that names one of the game's abilities in the file the patch is named after.</summary>
		public static List<(string id, string file)> In(string modRoot)
		{
			List<(string, string)> found = new List<(string, string)>();
			string folder = Path.Combine(modRoot ?? "", AbilityFiles.Folder);
			if (!Directory.Exists(folder))
			{
				return found;
			}
			foreach (string file in Directory.GetFiles(folder, "*" + Suffix).OrderBy(f => f, StringComparer.Ordinal))
			{
				string gameFile = GameFileName(file);
				JSONNode patch = CharacterJson.Read(SafeRead(file));
				if (CharacterJson.Missing(patch) || !patch.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, JSONNode> entry in patch.Linq.Where(e => e.Value.IsObject && GameFileOf(e.Key) != null && string.Equals(GameFileOf(e.Key), gameFile, StringComparison.OrdinalIgnoreCase)))
				{
					found.Add((entry.Key, Path.GetFullPath(file)));
				}
			}
			return found;
		}

		/// <summary>Whether a mod changes this game ability (a patch of its file names it).</summary>
		public static bool Changes(string modRoot, string id)
		{
			return In(modRoot).Any(a => a.id == id);
		}

		/// <summary>A game ability the mod changes, read as the game reads it with the mod's patch merged in (its GameFile set, GameWhole when the patch states it whole), or null when the mod doesn't change it or its patch can't be read.</summary>
		public static AbilityDraft Load(string modRoot, string id)
		{
			string patchFile = In(modRoot).Where(a => a.id == id).Select(a => a.file).FirstOrDefault();
			string gameFile = GameFileOf(id);
			if (patchFile == null || gameFile == null)
			{
				return null;
			}
			string merged;
			try
			{
				merged = GamePatch.Apply(GameFileText(gameFile), SafeRead(patchFile));
			}
			catch (FormatException exception)
			{
				Debug.LogWarning("STUDIO_ABILITY " + patchFile + " can't be read over the game's " + gameFile + ": " + exception.Message);
				return null;
			}
			AbilityDraft draft;
			try
			{
				draft = AbilityJson.Read(merged).FirstOrDefault(d => d.Id == id);
			}
			catch (FormatException)
			{
				return null;
			}
			if (draft == null)
			{
				return null;
			}
			draft.GameFile = gameFile;
			JSONNode entry = CharacterJson.Read(SafeRead(patchFile))?[id];
			JSONNode game = GameAbility(id);
			draft.GameWhole = !CharacterJson.Missing(entry) && !CharacterJson.Missing(game) && game.Count > 2 && game.Linq.All(p => entry.HasKey(p.Key) || Removed(entry, p.Key));
			draft.SharedBrain = Lokr.Studio.Ai.ModBrains.NoteOf(modRoot, id);
			return draft;
		}

		/// <summary>The file a game ability the mod changes is saved in and its text once saved, without writing it: the patch of its game file, its entry what differs from the game's (every key when it is saved whole; an empty object when nothing does, so the mod still says it changes it), the patch's other entries kept.</summary>
		public static (string file, string text) Saved(string modRoot, AbilityDraft draft)
		{
			string path = PatchPath(modRoot, draft.GameFile);
			JSONNode patch = File.Exists(path) ? CharacterJson.Read(SafeRead(path)) : null;
			if (CharacterJson.Missing(patch) || !patch.IsObject)
			{
				patch = new JSONObject();
			}
			patch[draft.Id] = Entry(draft);
			return (path, CharacterJson.Write(patch));
		}

		/// <summary>A changed game ability's entry in its patch as saving writes it now: the whole when saved whole; else what differs from the game's, nothing while it is as it opened. Mod Studio may write an ability it reads in its own form (its values in another order, a formula spaced or a value renamed together with what reads it), so the keys it changes the same way and the modder didn't touch stay the game's own; once one of them is changed, all of them are written, as they belong together.</summary>
		public static JSONObject Entry(AbilityDraft draft)
		{
			JSONNode game = GameAbility(draft.Id) ?? new JSONObject();
			JSONNode now = CharacterJson.Read(AbilityJson.File(draft))?[draft.Id];
			if (CharacterJson.Missing(now))
			{
				return new JSONObject();
			}
			if (draft.GameWhole)
			{
				return GamePatch.Whole(game, now);
			}
			AbilityDraft original = Original(draft.Id);
			JSONNode read = original == null ? null : CharacterJson.Read(AbilityJson.File(original))?[draft.Id];
			if (CharacterJson.Missing(read) || !read.IsObject)
			{
				return GamePatch.Diff(game, now);
			}
			if (GamePatch.Same(read, now))
			{
				return new JSONObject();
			}
			HashSet<string> changed = TopKeys(GamePatch.Diff(read, now));
			HashSet<string> own = TopKeys(GamePatch.Diff(game, read));
			if (changed.Overlaps(own))
			{
				changed.UnionWith(own);
			}
			JSONObject patch = GamePatch.Diff(game, now);
			JSONObject kept = new JSONObject();
			foreach (KeyValuePair<string, JSONNode> pair in patch.Linq)
			{
				if (pair.Key == GamePatch.Remove)
				{
					JSONObject removed = new JSONObject();
					foreach (KeyValuePair<string, JSONNode> gone in pair.Value.Linq.Where(g => changed.Contains(g.Key)))
					{
						removed[gone.Key] = gone.Value;
					}
					if (removed.Count > 0)
					{
						kept[GamePatch.Remove] = removed;
					}
				}
				else if (changed.Contains(pair.Key))
				{
					kept[pair.Key] = pair.Value;
				}
			}
			return kept;
		}

		/// <summary>The keys a patch sets or takes out at its top.</summary>
		private static HashSet<string> TopKeys(JSONNode patch)
		{
			HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, JSONNode> pair in patch.Linq)
			{
				if (pair.Key == GamePatch.Remove)
				{
					keys.UnionWith(pair.Value.Linq.Select(g => g.Key));
				}
				else
				{
					keys.Add(pair.Key);
				}
			}
			return keys;
		}

		/// <summary>How many of the game's values a changed game ability changes as it would be saved now (GameUnitPatches.Count).</summary>
		public static int ChangeCount(AbilityDraft draft)
		{
			return draft?.GameFile == null || draft.GameWhole ? 0 : GameUnitPatches.Count(Entry(draft));
		}

		/// <summary>The game ability as it ships, read as a draft (the mod's patch left out), what the ability screen compares a changed one with; null when the game hasn't it.</summary>
		public static AbilityDraft Original(string id)
		{
			string gameFile = GameFileOf(id);
			if (gameFile == null)
			{
				return null;
			}
			try
			{
				AbilityDraft draft = AbilityJson.Read(GameFileText(gameFile)).FirstOrDefault(d => d.Id == id);
				if (draft != null)
				{
					draft.GameFile = gameFile;
				}
				return draft;
			}
			catch (FormatException)
			{
				return null;
			}
		}

		/// <summary>Starts changing one of the game's abilities in a mod: named in a patch of its game file (abilities/&lt;file&gt;.patch.json, made when missing, a patch there kept), so it opens on the ability screen under its own id and the mod's page lists it; changes nothing of the game's yet. Returns its id, or null when the game hasn't it.</summary>
		public static string Start(string modRoot, string id)
		{
			string gameFile = GameFileOf(id);
			if (gameFile == null)
			{
				return null;
			}
			string path = PatchPath(modRoot, gameFile);
			JSONNode patch = File.Exists(path) ? CharacterJson.Read(SafeRead(path)) : null;
			if (CharacterJson.Missing(patch) || !patch.IsObject)
			{
				patch = new JSONObject();
			}
			if (patch.HasKey(id) && File.Exists(path))
			{
				return id;
			}
			patch[id] = new JSONObject();
			ModChange.Run(new[] { path }, null, Path.GetFullPath(modRoot), change =>
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, CharacterJson.Write(patch), new UTF8Encoding(false));
			});
			return id;
		}

		/// <summary>The texts a changed game ability saves: each one the game words the same way taken out (null: the mod's table loses it), so the game's own words stay the game's; the rest as given.</summary>
		public static Dictionary<string, string> Texts(AbilityDraft draft, Dictionary<string, string> texts, Func<string, string> gameText)
		{
			if (draft?.GameFile == null || gameText == null)
			{
				return texts;
			}
			Dictionary<string, string> kept = new Dictionary<string, string>(StringComparer.Ordinal);
			bool changed = !GamePatch.Empty(Entry(draft));
			foreach (KeyValuePair<string, string> text in texts)
			{
				string game = gameText(text.Key);
				bool same = game != null && string.Equals((game ?? "").Trim(), (text.Value ?? "").Trim(), StringComparison.Ordinal);
				bool madeDescription = text.Key == draft.DescriptionKey && !changed;
				kept[text.Key] = same || madeDescription ? null : text.Value;
			}
			return kept;
		}

		/// <summary>A patch file's game file name (without folder and ending).</summary>
		public static string GameFileName(string path)
		{
			string name = Path.GetFileName(path ?? "");
			return name.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - Suffix.Length) : Path.GetFileNameWithoutExtension(name);
		}

		/// <summary>Whether a path is a patch (name.patch.json).</summary>
		public static bool IsPatch(string path)
		{
			return path != null && path.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase);
		}

		private static bool Removed(JSONNode entry, string key)
		{
			JSONNode removed = entry[GamePatch.Remove];
			return !CharacterJson.Missing(removed) && removed.IsObject && removed.HasKey(key);
		}

		/// <summary>Reads the game's ability files (once per content set of the base game).</summary>
		private static void Read()
		{
			ContentSet set = StudioContent.Game;
			if (fileTexts != null && readFrom == set)
			{
				return;
			}
			Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			Dictionary<string, string> owners = new Dictionary<string, string>(StringComparer.Ordinal);
			using (ContentSet.Use(set))
			{
				foreach (TextAsset asset in ContentFileSystem.LoadFolder(CharacterFiles.AbilitiesSystemFolder).Where(a => a != null))
				{
					if (texts.ContainsKey(asset.name))
					{
						continue;
					}
					texts[asset.name] = asset.text;
					JSONNode root = CharacterJson.Read(asset.text);
					if (CharacterJson.Missing(root) || !root.IsObject)
					{
						continue;
					}
					foreach (KeyValuePair<string, JSONNode> ability in root.Linq.Where(a => a.Value != null && a.Value.IsObject && !owners.ContainsKey(a.Key)))
					{
						owners[ability.Key] = asset.name;
					}
				}
			}
			fileTexts = texts;
			fileOf = owners;
			readFrom = set;
		}

		private static string SafeRead(string path)
		{
			try
			{
				return File.ReadAllText(path, Encoding.UTF8);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}
	}
}
