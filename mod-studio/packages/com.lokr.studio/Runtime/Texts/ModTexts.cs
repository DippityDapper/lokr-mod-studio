using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio.Texts
{
	/// <summary>One of a mod's text tables: its file, the language its name says, its tree and whether it changed since it was read.</summary>
	public sealed class ModTextTable
	{
		/// <summary>Its full path.</summary>
		public string Path;

		/// <summary>Its language's code (en, de, zh-hans, a mod language's id).</summary>
		public string Language;

		/// <summary>Its tree.</summary>
		public JSONNode Root;

		/// <summary>Whether it changed since it was read.</summary>
		public bool Changed;
	}

	/// <summary>A mod's own text as the game reads it (ModStrings): every strings/&lt;language&gt;.json at its root and in its packages, by language (the file's name: en, en_US, de, fr-ca, zh-Hans, ...); a text read by key and language, set into the table holding its key (else the root's table of its language, made when missing), and the changed tables written back.</summary>
	public sealed class ModTexts
	{
		private ModTexts(string modRoot)
		{
			ModRoot = modRoot;
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>Its tables, the root's first, each folder's in name order.</summary>
		public List<ModTextTable> Tables { get; } = new List<ModTextTable>();

		/// <summary>The tables that couldn't be read (their paths), which nothing is written into.</summary>
		public List<string> Broken { get; } = new List<string>();

		/// <summary>A mod's text, read now.</summary>
		public static ModTexts Read(string modRoot)
		{
			ModTexts texts = new ModTexts(modRoot);
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return texts;
			}
			foreach (string folder in ModFolders.In(modRoot, ModFolders.Strings))
			{
				foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
				{
					JSONNode root = CharacterJson.Read(File.ReadAllText(path, Encoding.UTF8));
					if (CharacterJson.Missing(root) || !root.IsObject)
					{
						texts.Broken.Add(Path.GetFullPath(path));
						continue;
					}
					texts.Tables.Add(new ModTextTable { Path = Path.GetFullPath(path), Language = TextLanguages.Code(Path.GetFileNameWithoutExtension(path)), Root = root });
				}
			}
			return texts;
		}

		/// <summary>The languages it has text in, English first, then by code.</summary>
		public IReadOnlyList<string> Languages => Tables.Select(t => t.Language).Distinct().OrderBy(l => l == TextLanguages.English ? 0 : 1).ThenBy(l => l, StringComparer.Ordinal).ToList();

		/// <summary>The text of a key in a language, or null.</summary>
		public string Get(string key, string language)
		{
			string code = TextLanguages.Code(language);
			foreach (ModTextTable table in Tables.Where(t => t.Language == code))
			{
				if (table.Root.HasKey(key) && table.Root[key].IsString)
				{
					return table.Root[key].Value;
				}
			}
			return null;
		}

		/// <summary>Sets a key's text in a language (null or blank takes it out): in the table of that language holding it, else the root's (made when missing); whether anything changed.</summary>
		public bool Set(string key, string language, string text)
		{
			string code = TextLanguages.Code(language);
			ModTextTable holding = Tables.FirstOrDefault(t => t.Language == code && t.Root.HasKey(key));
			if (string.IsNullOrWhiteSpace(text))
			{
				if (holding == null)
				{
					return false;
				}
				holding.Root.Remove(key);
				holding.Changed = true;
				return true;
			}
			if (holding == null)
			{
				string rootFolder = Path.GetFullPath(Path.Combine(ModRoot, ModFolders.Strings));
				holding = Tables.FirstOrDefault(t => t.Language == code && Path.GetDirectoryName(t.Path) == rootFolder) ?? Tables.FirstOrDefault(t => t.Language == code);
				if (holding == null)
				{
					holding = new ModTextTable { Path = Path.Combine(rootFolder, code + ".json"), Language = code, Root = new JSONObject() };
					Tables.Add(holding);
				}
			}
			if (holding.Root.HasKey(key) && holding.Root[key].IsString && holding.Root[key].Value == text)
			{
				return false;
			}
			holding.Root[key] = text;
			holding.Changed = true;
			return true;
		}

		/// <summary>Makes an empty table for a language (strings/&lt;code&gt;.json at the root) when it has none, so the language is the mod's from now on; whether it made one.</summary>
		public bool AddLanguage(string language)
		{
			string code = TextLanguages.Code(language);
			if (Tables.Any(t => t.Language == code))
			{
				return false;
			}
			Tables.Add(new ModTextTable { Path = Path.Combine(Path.GetFullPath(Path.Combine(ModRoot, ModFolders.Strings)), code + ".json"), Language = code, Root = new JSONObject(), Changed = true });
			return true;
		}

		/// <summary>The keys it has text for in a language, in its tables' order.</summary>
		public List<string> Keys(string language)
		{
			string code = TextLanguages.Code(language);
			return Tables.Where(t => t.Language == code).SelectMany(t => t.Root.Linq.Where(p => p.Value.IsString).Select(p => p.Key)).Distinct().ToList();
		}

		/// <summary>The keys with English text but none in a language (nothing for English itself), in English's order.</summary>
		public List<string> Missing(string language)
		{
			string code = TextLanguages.Code(language);
			if (code == TextLanguages.English)
			{
				return new List<string>();
			}
			HashSet<string> has = new HashSet<string>(Keys(code).Where(k => !string.IsNullOrWhiteSpace(Get(k, code))), StringComparer.Ordinal);
			return Keys(TextLanguages.English).Where(k => !has.Contains(k) && !string.IsNullOrWhiteSpace(Get(k, TextLanguages.English))).ToList();
		}

		/// <summary>Whether a table changed since it was read.</summary>
		public bool Unsaved => Tables.Any(t => t.Changed);

		/// <summary>The changed tables' files, by full path with their whole text, not written.</summary>
		public Dictionary<string, string> Changes()
		{
			return Tables.Where(t => t.Changed).ToDictionary(t => t.Path, t => CharacterJson.Write(t.Root), StringComparer.Ordinal);
		}

		/// <summary>Writes the changed tables (only a file whose text changed); the files written. Whole or not at all (ModChange): refused first when the computer won't let Mod Studio write one of them (ModChangeBlocked), put back when one fails on the way (ModChangeFailed); either way the tables stay changed, not saved.</summary>
		public List<string> Save()
		{
			List<string> written = new List<string>();
			List<KeyValuePair<string, string>> changes = Changes().Where(change => !File.Exists(change.Key) || File.ReadAllText(change.Key, Encoding.UTF8) != change.Value).ToList();
			ModChange.Run(changes.Select(change => change.Key), null, ModRoot, change =>
			{
				foreach (KeyValuePair<string, string> table in changes)
				{
					change.Write(table.Key, table.Value);
					written.Add(table.Key);
				}
			});
			foreach (ModTextTable table in Tables)
			{
				table.Changed = false;
			}
			return written;
		}
	}

	/// <summary>The languages a mod's text can be in: the game's sixteen by the codes its string tables are named with (en, en-gb, es, de, ru, fr, fr-ca, it, tr, zh-hans, zh-hant, ar, pt, ja, nl, ko), each named in itself from the game's own table of language names, and the languages a mod adds (languages/&lt;id&gt;.json, named by its "name").</summary>
	public static class TextLanguages
	{
		/// <summary>English's code, the language every other falls back to.</summary>
		public const string English = CharacterText.English;

		/// <summary>The game's languages, English first.</summary>
		public static readonly IReadOnlyList<string> Game = new[] { "en", "en-gb", "es", "de", "ru", "fr", "fr-ca", "it", "tr", "zh-hans", "zh-hant", "ar", "pt", "ja", "nl", "ko" };

		private static Dictionary<string, string> names;

		private static readonly Dictionary<string, string> seen = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>A language's code from a strings file's name, as the game reads them (case and _ or - don't matter; en_US is English, en).</summary>
		public static string Code(string fileName)
		{
			return CharacterFiles.Language(fileName);
		}

		/// <summary>A language's name in itself: the game's own name for one of its languages, a mod language's "name" (looked for in this mod; with no mod given, the name a mod's language of that code was last read with), else its code.</summary>
		public static string NameOf(string code, string modRoot = null)
		{
			code = Code(code);
			names = names ?? ReadNames();
			if (names.TryGetValue(code, out string name))
			{
				return name;
			}
			string own = ModOwn(modRoot).Where(l => l.code == code).Select(l => l.name).FirstOrDefault();
			if (string.IsNullOrWhiteSpace(own) && string.IsNullOrEmpty(modRoot))
			{
				seen.TryGetValue(code, out own);
			}
			return string.IsNullOrWhiteSpace(own) ? code : own;
		}

		/// <summary>The languages a mod adds (languages/&lt;id&gt;.json at its root and in its packages), each with its name in itself (its id when it names none).</summary>
		public static List<(string code, string name)> ModOwn(string modRoot)
		{
			List<(string, string)> found = new List<(string, string)>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return found;
			}
			foreach (string folder in ModFolders.In(modRoot, ModFolders.Languages))
			{
				foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
				{
					JSONNode root = CharacterJson.Read(File.ReadAllText(path, Encoding.UTF8));
					string id = Code(Path.GetFileNameWithoutExtension(path));
					string name = !CharacterJson.Missing(root) && root.IsObject && root.HasKey("name") ? root["name"].Value : id;
					found.Add((id, name));
					seen[id] = name;
				}
			}
			return found;
		}

		/// <summary>Whether a code is one of the game's languages.</summary>
		public static bool IsGames(string code)
		{
			return Game.Contains(Code(code));
		}

		private static Dictionary<string, string> ReadNames()
		{
			Dictionary<string, string> read = new Dictionary<string, string>(StringComparer.Ordinal);
			TextAsset file = Resources.Load<TextAsset>("localization/LanguageNames");
			JSONNode root = file == null ? null : CharacterJson.Read(file.text);
			if (CharacterJson.Missing(root) || !root.IsObject)
			{
				return read;
			}
			foreach (string code in Game)
			{
				string key = "LANGUAGE_" + code.ToUpperInvariant().Replace('-', '_') + "_NAME";
				if (root.HasKey(key))
				{
					read[code] = root[key].Value;
				}
			}
			return read;
		}
	}
}
