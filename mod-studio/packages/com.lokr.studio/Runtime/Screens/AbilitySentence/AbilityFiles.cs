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
	/// <summary>A mod's abilities as the sentence screen reads and saves them: each in abilities/&lt;id&gt;.json at the mod's root (a file holding several keeps the others as they were read), its name and description in the mod's strings/&lt;language&gt;.json (SKILL_&lt;text id&gt;_NAME and _DESCRIPTION, the game's keys), a file written only when something in it changed.</summary>
	public static class AbilityFiles
	{
		/// <summary>The folder of a mod's abilities, at its root.</summary>
		public const string Folder = "abilities";

		/// <summary>The folder of a mod's text tables, at its root.</summary>
		public const string StringsFolder = "strings";

		/// <summary>The id given when a name has no letter or digit an id can hold.</summary>
		public const string FallbackId = "ability";

		/// <summary>The file a new ability of this id is saved in.</summary>
		public static string FileOf(string modRoot, string id)
		{
			return Path.Combine(modRoot, Folder, id + ".json");
		}

		/// <summary>The abilities in a mod's abilities folder, each by id with its file, in file then key order; files that aren't JSON skipped, and patches of the game's abilities (name.patch.json: GameAbilityPatches lists the game's abilities a mod changes).</summary>
		public static List<(string id, string file)> List(string modRoot)
		{
			List<(string, string)> found = new List<(string, string)>();
			string folder = Path.Combine(modRoot ?? "", Folder);
			if (!Directory.Exists(folder))
			{
				return found;
			}
			foreach (string file in Directory.GetFiles(folder, "*.json").Where(f => !GameAbilityPatches.IsPatch(f)).OrderBy(f => f, StringComparer.Ordinal))
			{
				OrderedJson root = ReadFile(file);
				if (root == null || !root.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, OrderedJson> member in root.Members.Where(m => m.Value.IsObject))
				{
					found.Add((member.Key, file));
				}
			}
			return found;
		}

		/// <summary>An ability of the mod by id, read from its file (advanced when the draft doesn't model it), with the mod's named brain its notes say its AI is a copy of (ModBrains); one of the game's the mod changes read with its patch merged in (GameAbilityPatches.Load); null when the mod has none of that id.</summary>
		public static AbilityDraft Load(string modRoot, string id)
		{
			AbilityDraft own = LoadOwn(modRoot, id);
			return own ?? GameAbilityPatches.Load(modRoot, id);
		}

		private static AbilityDraft LoadOwn(string modRoot, string id)
		{
			foreach ((string found, string file) in List(modRoot))
			{
				if (found == id)
				{
					AbilityDraft draft = AbilityJson.Read(File.ReadAllText(file, Encoding.UTF8)).FirstOrDefault(d => d.Id == id);
					if (draft != null)
					{
						draft.SharedBrain = Lokr.Studio.Ai.ModBrains.NoteOf(modRoot, id);
					}
					return draft;
				}
			}
			return null;
		}

		/// <summary>Saves an ability into its mod: into the file that holds it (the file's other abilities kept), else abilities/&lt;id&gt;.json; returns the file, written only when its text changed.</summary>
		public static string Save(string modRoot, AbilityDraft draft)
		{
			(string file, string text) = Saved(modRoot, draft);
			WriteIfChanged(file, text);
			return file;
		}

		/// <summary>The file an ability is saved in and its text once saved (the file's other abilities kept), without writing it: the unsaved file the stage casts from.</summary>
		public static (string file, string text) Saved(string modRoot, AbilityDraft draft)
		{
			if (draft.GameFile != null)
			{
				return GameAbilityPatches.Saved(modRoot, draft);
			}
			string file = List(modRoot).Where(f => f.id == draft.Id).Select(f => f.file).FirstOrDefault() ?? FileOf(modRoot, draft.Id);
			if (!File.Exists(file))
			{
				return (file, AbilityJson.File(draft));
			}
			List<AbilityDraft> all = AbilityJson.Read(File.ReadAllText(file, Encoding.UTF8));
			int at = all.FindIndex(d => d.Id == draft.Id);
			if (at >= 0)
			{
				all[at] = draft;
			}
			else
			{
				all.Add(draft);
			}
			return (file, AbilityJson.File(all));
		}

		/// <summary>An id made from a name: lower case, letters a to z and digits, words joined by _, a letter first (FallbackId when nothing is left); with _2, _3, ... after it while taken says it's in use.</summary>
		public static string IdFrom(string name, Func<string, bool> taken = null)
		{
			StringBuilder id = new StringBuilder();
			bool gap = false;
			foreach (char c in (name ?? "").Normalize(NormalizationForm.FormD).ToLowerInvariant())
			{
				if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9')
				{
					if (gap && id.Length > 0)
					{
						id.Append('_');
					}
					id.Append(c);
					gap = false;
				}
				else if (char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
				{
					gap = true;
				}
			}
			string made = id.Length == 0 ? FallbackId : char.IsDigit(id[0]) ? FallbackId + "_" + id : id.ToString();
			if (taken == null || !taken(made))
			{
				return made;
			}
			for (int n = 2; ; n++)
			{
				string next = made + "_" + n;
				if (!taken(next))
				{
					return next;
				}
			}
		}

		/// <summary>An ability's name as the mod writes it in a language (else in English), or its id when it has none.</summary>
		public static string NameOf(string modRoot, string id, string language)
		{
			AbilityDraft draft = Load(modRoot, id);
			return draft == null ? id : Text(modRoot, draft.NameKey, language) ?? Text(modRoot, draft.NameKey, StudioText.English) ?? id;
		}

		/// <summary>A text of the mod's in a language (en, de, ... as its strings files are named), from its strings tables at its root, or null.</summary>
		public static string Text(string modRoot, string key, string language)
		{
			foreach ((string path, JSONNode root) in Tables(modRoot, language))
			{
				if (root.HasKey(key) && root[key].IsString)
				{
					return root[key].Value;
				}
			}
			return null;
		}

		/// <summary>Writes texts into the mod's table of a language (strings/&lt;language&gt;.json at its root, made when missing; a key already in another of its tables of that language changed there), a null text taking its key out; the files written.</summary>
		public static List<string> WriteTexts(string modRoot, string language, IReadOnlyDictionary<string, string> texts)
		{
			Dictionary<string, string> changed = Texts(modRoot, language, texts);
			foreach (KeyValuePair<string, string> table in changed)
			{
				WriteIfChanged(table.Key, table.Value);
			}
			return changed.Keys.ToList();
		}

		/// <summary>The mod's tables of a language that writing these texts would change (WriteTexts), each by its full path with its whole text afterwards, without writing them.</summary>
		public static Dictionary<string, string> Texts(string modRoot, string language, IReadOnlyDictionary<string, string> texts)
		{
			List<(string path, JSONNode root)> tables = Tables(modRoot, language);
			HashSet<string> changed = new HashSet<string>();
			foreach (KeyValuePair<string, string> text in texts)
			{
				(string path, JSONNode root) holding = tables.FirstOrDefault(t => t.root.HasKey(text.Key));
				if (holding.root == null)
				{
					if (text.Value == null)
					{
						continue;
					}
					holding = tables.FirstOrDefault();
					if (holding.root == null)
					{
						holding = (Path.GetFullPath(Path.Combine(modRoot, StringsFolder, language + ".json")), new JSONObject());
						tables.Add(holding);
					}
				}
				if (text.Value == null)
				{
					holding.root.Remove(text.Key);
					changed.Add(holding.path);
				}
				else if (!holding.root[text.Key].IsString || holding.root[text.Key].Value != text.Value)
				{
					holding.root[text.Key] = text.Value;
					changed.Add(holding.path);
				}
			}
			return tables.Where(t => changed.Contains(t.path)).ToDictionary(t => t.path, t => CharacterJson.Write(t.root), StringComparer.Ordinal);
		}

		/// <summary>The mod's tables of a language at its root (its strings files whose names say that language), in name order.</summary>
		private static List<(string path, JSONNode root)> Tables(string modRoot, string language)
		{
			List<(string, JSONNode)> tables = new List<(string, JSONNode)>();
			string folder = Path.Combine(modRoot ?? "", StringsFolder);
			if (!Directory.Exists(folder))
			{
				return tables;
			}
			foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
			{
				if (CharacterFiles.Language(Path.GetFileNameWithoutExtension(path)) != CharacterFiles.Language(language))
				{
					continue;
				}
				JSONNode root = CharacterJson.Read(File.ReadAllText(path, Encoding.UTF8));
				if (!CharacterJson.Missing(root) && root.IsObject)
				{
					tables.Add((Path.GetFullPath(path), root));
				}
			}
			return tables;
		}

		private static OrderedJson ReadFile(string file)
		{
			try
			{
				return OrderedJson.Parse(File.ReadAllText(file, Encoding.UTF8));
			}
			catch (Exception)
			{
				return null;
			}
		}

		/// <summary>Writes a file's text (UTF-8, no byte order mark) unless it holds it already, whole or not at all (through a temporary file, refused first when the computer won't let it be written: FlipbookWriter.WriteIfChanged).</summary>
		private static void WriteIfChanged(string path, string text)
		{
			if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == text)
			{
				return;
			}
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			Art.FlipbookWriter.WriteIfChanged(path, new UTF8Encoding(false).GetBytes(text));
		}
	}
}
