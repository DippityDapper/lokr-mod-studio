using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;

namespace Lokr.Studio.Texts
{
	/// <summary>A language a mod adds, as its languages/&lt;id&gt;.json says it (the game's ModLanguages): its id (the file's name, and its strings table's), its name in itself as the game's options list it, the game's language whose font, pictures and text direction it borrows, and the device languages it is the default for (none named: its id).</summary>
	public sealed class ModLanguageDraft
	{
		/// <summary>Its id: lower-case letters, digits and -, not one of the game's languages.</summary>
		public string Id = "";

		/// <summary>Its name in itself.</summary>
		public string Name = "";

		/// <summary>The game's language whose font it borrows (a strings file's code: en, ru, ja, ...).</summary>
		public string Base = TextLanguages.English;

		/// <summary>The device languages it is the default for, as culture names (uk, uk-ua); none: its id.</summary>
		public List<string> Cultures = new List<string>();

		/// <summary>Its file's full path, once read or written.</summary>
		public string Path;

		/// <summary>The device languages it starts in as the game reads them: its cultures in lower case, else its id.</summary>
		public List<string> DefaultFor => Cultures.Count > 0 ? Cultures.Select(c => c.Trim().ToLowerInvariant()).Where(c => c.Length > 0).Distinct().ToList() : new List<string> { Id };
	}

	/// <summary>A mod's own languages as the game reads them (ModLanguages: languages/&lt;id&gt;.json at the mod's root and in its packages, {"name", "base", "cultures"}): read, checked as the game checks them (an id the game can use, a name, a base among the game's sixteen, culture names), and written with an empty strings table beside them, so the language is the mod's from then on.</summary>
	public static class ModLanguageFiles
	{
		/// <summary>An id or culture name the game takes: lower-case letters, digits and -, a letter first.</summary>
		public static readonly Regex IdPattern = new Regex("^[a-z][a-z0-9-]*$");

		/// <summary>The code of an id left empty.</summary>
		public const string IdEmpty = "id_empty";

		/// <summary>The code of an id with letters the game refuses.</summary>
		public const string IdLetters = "id_letters";

		/// <summary>The code of an id that is one of the game's own languages.</summary>
		public const string IdGames = "id_games";

		/// <summary>The code of an id the mod has a language of already.</summary>
		public const string IdTaken = "id_taken";

		/// <summary>The code of a language with no name.</summary>
		public const string NameEmpty = "name_empty";

		/// <summary>The code of a base that isn't one of the game's languages.</summary>
		public const string BaseUnknown = "base_unknown";

		/// <summary>The code of a culture name the game refuses.</summary>
		public const string CultureLetters = "culture_letters";

		/// <summary>A mod's own languages, by id, from its languages folders (the root's first); a file the game couldn't read is still listed, with what it could read.</summary>
		public static List<ModLanguageDraft> Read(string modRoot)
		{
			List<ModLanguageDraft> found = new List<ModLanguageDraft>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return found;
			}
			foreach (string folder in ModFolders.In(modRoot, ModFolders.Languages))
			{
				foreach (string path in Directory.GetFiles(folder, "*.json").OrderBy(p => p, StringComparer.Ordinal))
				{
					JSONNode root = CharacterJson.Read(File.ReadAllText(path, Encoding.UTF8));
					bool readable = !CharacterJson.Missing(root) && root.IsObject;
					ModLanguageDraft language = new ModLanguageDraft { Id = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), Path = System.IO.Path.GetFullPath(path) };
					if (readable)
					{
						language.Name = root.HasKey("name") ? root["name"].Value : "";
						language.Base = root.HasKey("base") && !root["base"].IsNull ? TextLanguages.Code(root["base"].Value) : TextLanguages.English;
						if (root.HasKey("cultures") && root["cultures"].IsArray)
						{
							language.Cultures = root["cultures"].Children.Where(c => c.IsString).Select(c => c.Value).ToList();
						}
					}
					if (found.All(l => l.Id != language.Id))
					{
						found.Add(language);
					}
				}
			}
			return found;
		}

		/// <summary>A mod's own language of an id (any case), or null.</summary>
		public static ModLanguageDraft Find(string modRoot, string id)
		{
			return Read(modRoot).FirstOrDefault(l => string.Equals(l.Id, (id ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Why the game couldn't use a language as given, as a code (null: it can): an id empty, with other letters, one of the game's or (new) one the mod has; no name; a base not among the game's languages; a culture name with other letters.</summary>
		public static string Problem(ModLanguageDraft language, string modRoot, bool made)
		{
			string id = (language.Id ?? "").Trim();
			if (id.Length == 0)
			{
				return IdEmpty;
			}
			if (!IdPattern.IsMatch(id))
			{
				return IdLetters;
			}
			if (ModStrings.BuiltInLanguageOf(id) != null || TextLanguages.IsGames(id))
			{
				return IdGames;
			}
			if (made && Find(modRoot, id) != null)
			{
				return IdTaken;
			}
			if (string.IsNullOrWhiteSpace(language.Name))
			{
				return NameEmpty;
			}
			if (!TextLanguages.IsGames(language.Base ?? ""))
			{
				return BaseUnknown;
			}
			return language.Cultures.Any(c => !IdPattern.IsMatch((c ?? "").Trim().ToLowerInvariant())) ? CultureLetters : null;
		}

		/// <summary>Device languages as typed (separated by commas or spaces), each kept as typed.</summary>
		public static List<string> Cultures(string typed)
		{
			return (typed ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(c => c.Trim()).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>A language's file as the game reads it: its name, its base, and its cultures when it names any.</summary>
		public static string Json(ModLanguageDraft language)
		{
			JSONObject root = new JSONObject();
			root["name"] = language.Name.Trim();
			root["base"] = TextLanguages.Code(language.Base);
			if (language.Cultures.Count > 0)
			{
				JSONArray cultures = new JSONArray();
				foreach (string culture in language.Cultures.Select(c => c.Trim()).Where(c => c.Length > 0))
				{
					cultures.Add(culture);
				}
				root["cultures"] = cultures;
			}
			return CharacterJson.Write(root);
		}

		/// <summary>Writes a language (languages/&lt;id&gt;.json, where it was read from when it has a file) and makes its strings table at the mod's root when it has none (strings/&lt;id&gt;.json, {}), whole or not at all (ModChange); returns its file, or throws ArgumentException with the problem's code when the game couldn't use it.</summary>
		public static string Write(string modRoot, ModLanguageDraft language, bool made)
		{
			language.Id = (language.Id ?? "").Trim().ToLowerInvariant();
			string problem = Problem(language, modRoot, made);
			if (problem != null)
			{
				throw new ArgumentException(problem);
			}
			string path = language.Path ?? Find(modRoot, language.Id)?.Path ?? System.IO.Path.Combine(System.IO.Path.GetFullPath(modRoot), ModFolders.Languages, language.Id + ".json");
			string table = WritingLanguage.TablePath(System.IO.Path.GetFullPath(modRoot), language.Id);
			bool hasTable = ModTexts.Read(modRoot).Tables.Any(t => t.Language == language.Id);
			string json = Json(language);
			ModChange.Run(hasTable ? new[] { path } : new[] { path, table }, null, modRoot, change =>
			{
				change.Write(path, json);
				if (!hasTable)
				{
					change.Write(table, "{\n}\n");
				}
			});
			language.Path = path;
			return path;
		}
	}
}
