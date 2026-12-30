using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>One language the program can show, read from its language file (&lt;code&gt;.json: {"name": its own name for itself, "fonts": fonts it needs beyond the theme's, "strings": {key: text}}): its code, name, fonts and strings; never changed once read.</summary>
	public sealed class StudioLanguage
	{
		/// <summary>The language file's key holding the language's own name for itself.</summary>
		public const string NameKey = "name";

		/// <summary>The language file's key holding the fonts it needs: a list of names (for headings and text alike), or {"body": [...], "heading": [...]}.</summary>
		public const string FontsKey = "fonts";

		/// <summary>The language file's key holding its strings, {key: text}.</summary>
		public const string StringsKey = "strings";

		private readonly Dictionary<string, string> strings;

		private StudioLanguage(string code, string name, string source, IReadOnlyList<string> bodyFonts, IReadOnlyList<string> headingFonts, Dictionary<string, string> strings)
		{
			Code = code;
			Name = name;
			Source = source;
			BodyFonts = bodyFonts;
			HeadingFonts = headingFonts;
			this.strings = strings;
		}

		/// <summary>Its code: the language file's name without .json (en, de, pt-BR, zh-Hans, ...).</summary>
		public string Code { get; }

		/// <summary>Its own name for itself, as the language picker shows it (Deutsch, 中文); its code when the file names none.</summary>
		public string Name { get; }

		/// <summary>Where it was read from: a file's full path, Resources/StudioText/&lt;code&gt; for one built in, or null for one made by the program (the test language).</summary>
		public string Source { get; }

		/// <summary>The fonts it names for text, first found first used, when the theme's font lacks its letters: family names (Noto Sans CJK SC, Microsoft YaHei) or font files (msyh.ttc, a path beside its file).</summary>
		public IReadOnlyList<string> BodyFonts { get; }

		/// <summary>The fonts it names for headings and buttons (looked for in bold first); its BodyFonts unless it names others.</summary>
		public IReadOnlyList<string> HeadingFonts { get; }

		/// <summary>Its strings, key to text.</summary>
		public IReadOnlyDictionary<string, string> Strings => strings;

		/// <summary>Reads a language file's text; throws InvalidOperationException saying why when it isn't a JSON object with a strings object of texts.</summary>
		public static StudioLanguage Parse(string code, string json, string source)
		{
			if (string.IsNullOrWhiteSpace(code))
			{
				throw new InvalidOperationException("a language needs a code (its file's name)");
			}
			JSONNode parsed;
			try
			{
				parsed = JSONNode.Parse(json ?? "");
			}
			catch (Exception exception)
			{
				throw new InvalidOperationException((source ?? code) + " isn't JSON: " + exception.Message);
			}
			if (parsed == null || !parsed.IsObject)
			{
				throw new InvalidOperationException((source ?? code) + " isn't a JSON object");
			}
			JSONNode table = parsed[StringsKey];
			if (table == null || !table.IsObject)
			{
				throw new InvalidOperationException((source ?? code) + " has no \"" + StringsKey + "\" object");
			}
			Dictionary<string, string> strings = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, JSONNode> entry in table.Linq)
			{
				if (entry.Value == null || entry.Value.IsObject || entry.Value.IsArray)
				{
					throw new InvalidOperationException((source ?? code) + ": the string " + entry.Key + " isn't a text");
				}
				strings[entry.Key] = entry.Value.Value;
			}
			JSONNode fonts = parsed[FontsKey];
			IReadOnlyList<string> body = Names(fonts != null && fonts.IsObject ? fonts["body"] : fonts);
			IReadOnlyList<string> heading = fonts != null && fonts.IsObject && fonts["heading"].IsArray ? Names(fonts["heading"]) : body;
			string name = parsed[NameKey].Value;
			return new StudioLanguage(code, string.IsNullOrWhiteSpace(name) ? code : name.Trim(), source, body, heading, strings);
		}

		/// <summary>A language made by the program from strings it has (the test language), with fonts of its own.</summary>
		public static StudioLanguage Made(string code, string name, IReadOnlyList<string> fonts, IDictionary<string, string> strings)
		{
			IReadOnlyList<string> named = (fonts ?? new string[0]).ToList();
			return new StudioLanguage(code, name, null, named, named, new Dictionary<string, string>(strings, StringComparer.Ordinal));
		}

		/// <summary>Its text of a key, or null when it has none.</summary>
		public string TextOf(string key)
		{
			return key != null && strings.TryGetValue(key, out string text) ? text : null;
		}

		/// <summary>The non-empty names of a JSON list (none for anything else).</summary>
		private static IReadOnlyList<string> Names(JSONNode list)
		{
			List<string> names = new List<string>();
			if (list != null && list.IsArray)
			{
				foreach (JSONNode item in list.Children)
				{
					string name = item?.Value?.Trim();
					if (!string.IsNullOrEmpty(name))
					{
						names.Add(name);
					}
				}
			}
			return names;
		}
	}
}
