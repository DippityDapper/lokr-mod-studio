using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The program's words: every text a screen shows comes from here by its key ("mods.new_mod"), in the language in use, with named placeholders filled ({mod}, {count}); a key the language lacks shows its English text (Resources/StudioText/en.json, the source), and one even English lacks shows "[missing: key]" with an error logged. Languages are built in (Resources/StudioText/&lt;code&gt;.json), or files in languages/ beside the program or the folder -languages DIR names, plus the test language qps made from English; the one in use is -lang CODE, else the one picked last (StudioSettings.Language), else English. Docs: docs/translating.md.</summary>
	public static class StudioText
	{
		/// <summary>The source language's code, whose file holds every key.</summary>
		public const string English = "en";

		/// <summary>The test language's code: every English text accented, stretched and in brackets (StudioPseudo).</summary>
		public const string Pseudo = "qps";

		/// <summary>The Resources folder of the built-in languages.</summary>
		public const string ResourcesFolder = "StudioText";

		/// <summary>The folder beside the program a translator puts language files in.</summary>
		public const string FolderName = "languages";

		/// <summary>The command-line option naming the language to use: -lang CODE.</summary>
		public const string LanguageOption = "-lang";

		/// <summary>The command-line option naming another folder of language files: -languages DIR.</summary>
		public const string LanguagesOption = "-languages";

		/// <summary>What a key no language has shows, its key in place of {key}.</summary>
		public const string MissingText = "[missing: {key}]";

		private static readonly Regex PlaceholderPattern = new Regex("\\{([A-Za-z_][A-Za-z0-9_]*)\\}");

		private static readonly HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);

		private static List<StudioLanguage> available;

		private static StudioLanguage english;

		private static StudioLanguage current;

		/// <summary>Raised when the language in use changes (Use), so the screens are laid out again in it.</summary>
		public static event Action Changed;

		/// <summary>The language in use, read on first use.</summary>
		public static StudioLanguage Current
		{
			get
			{
				Ensure();
				return current;
			}
		}

		/// <summary>The source language, English.</summary>
		public static StudioLanguage Source
		{
			get
			{
				Ensure();
				return english;
			}
		}

		/// <summary>Every language the program can show: English first, then the others by name, the test language last.</summary>
		public static IReadOnlyList<StudioLanguage> Available
		{
			get
			{
				Ensure();
				return available;
			}
		}

		/// <summary>The text of a key in the language in use (else in English, else "[missing: key]" with an error logged once), its placeholders filled from these named values.</summary>
		public static string Get(string key, params (string name, object value)[] values)
		{
			Ensure();
			string text = current.TextOf(key) ?? english.TextOf(key);
			if (text == null)
			{
				Missing(key);
				return MissingText.Replace("{key}", key ?? "");
			}
			return Fill(text, values);
		}

		/// <summary>The text of a count: the key's _zero form for none (when the language has one), _one for one, else _other, looked for in the language in use and then in English; {count} and these named values filled.</summary>
		public static string Plural(string key, int count, params (string name, object value)[] values)
		{
			Ensure();
			string[] forms = count == 0 ? new[] { key + "_zero", key + "_other" } : count == 1 ? new[] { key + "_one", key + "_other" } : new[] { key + "_other" };
			string text = forms.Select(current.TextOf).FirstOrDefault(t => t != null) ?? forms.Select(english.TextOf).FirstOrDefault(t => t != null);
			if (text == null)
			{
				Missing(key + "_other");
				return MissingText.Replace("{key}", key + "_other");
			}
			return Fill(text, new[] { ("count", (object)count) }.Concat(values ?? new (string, object)[0]).ToArray());
		}

		/// <summary>A text as a sentence: its first letter capitalised and, unless it already ends a sentence, the language's full stop (common.full_stop) after it.</summary>
		public static string Sentence(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return "";
			}
			string started = char.ToUpperInvariant(text[0]) + text.Substring(1);
			return ".!?。！？…".IndexOf(started[started.Length - 1]) >= 0 ? started : started + StudioText.Get("common.full_stop");
		}

		/// <summary>A text ended as a sentence (the language's full stop after it unless it already ends one), its first letter kept as it is, for a text that starts with a name as typed (a fight's role).</summary>
		public static string Ended(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return "";
			}
			return ".!?。！？…".IndexOf(text[text.Length - 1]) >= 0 ? text : text + StudioText.Get("common.full_stop");
		}

		/// <summary>Items as one text, separated as the language separates a list (common.list_separator).</summary>
		public static string List(IEnumerable<string> items)
		{
			return string.Join(StudioText.Get("common.list_separator"), items ?? Enumerable.Empty<string>());
		}

		/// <summary>A text with each {name} replaced by the value of that name (numbers written as the program writes them everywhere); a placeholder with no value given is left as it is.</summary>
		public static string Fill(string text, params (string name, object value)[] values)
		{
			if (string.IsNullOrEmpty(text) || values == null || values.Length == 0)
			{
				return text ?? "";
			}
			return PlaceholderPattern.Replace(text, match =>
			{
				foreach ((string name, object value) in values)
				{
					if (name == match.Groups[1].Value)
					{
						return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
					}
				}
				return match.Value;
			});
		}

		/// <summary>The placeholders a text holds ({name}), each once, sorted.</summary>
		public static IReadOnlyList<string> Placeholders(string text)
		{
			return PlaceholderPattern.Matches(text ?? "").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		/// <summary>Uses a language from now on (one of Available, by code; English, with a warning, when there is none of that code) and raises Changed.</summary>
		public static void Use(string code)
		{
			Ensure();
			StudioLanguage chosen = Find(code);
			if (chosen == null)
			{
				Debug.LogWarning("Studio text: there is no language " + code + "; using English (languages: " + string.Join(", ", available.Select(l => l.Code)) + ")");
				chosen = english;
			}
			current = chosen;
			Changed?.Invoke();
		}

		/// <summary>Reads the languages again as these command-line arguments name them (-languages, -lang) and uses the one they choose, without raising Changed (start-up and tests).</summary>
		public static void Reload(IReadOnlyList<string> args)
		{
			available = Read(args ?? new string[0]);
			english = available.First(l => l.Code == English);
			current = Find(CodeToUse(args ?? new string[0])) ?? english;
		}

		/// <summary>The language of a code among Available, or null.</summary>
		public static StudioLanguage Find(string code)
		{
			Ensure();
			return string.IsNullOrWhiteSpace(code) ? null : available.FirstOrDefault(l => string.Equals(l.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>The language code these command-line arguments name (-lang CODE), else the one picked last (StudioSettings.Language), else English.</summary>
		public static string CodeToUse(IReadOnlyList<string> args)
		{
			return ValueAfter(args, LanguageOption) ?? StudioSettings.Language ?? English;
		}

		/// <summary>The folders language files are read from, in this order: languages/ beside the program, then the folder -languages names (a later file of a code replacing an earlier one).</summary>
		public static IReadOnlyList<string> Folders(IReadOnlyList<string> args)
		{
			List<string> folders = new List<string> { Path.Combine(Directory.GetParent(Application.dataPath).FullName, FolderName) };
			string named = ValueAfter(args, LanguagesOption);
			if (named != null)
			{
				folders.Add(Path.GetFullPath(named));
			}
			return folders;
		}

		/// <summary>The languages there are: the built-in ones (English required), then each folder's &lt;code&gt;.json (replacing a built-in one of its code, but never English or the test language; a file that can't be read passed over with a warning), then the test language made from English.</summary>
		public static List<StudioLanguage> Read(IReadOnlyList<string> args)
		{
			Dictionary<string, StudioLanguage> byCode = new Dictionary<string, StudioLanguage>(StringComparer.OrdinalIgnoreCase);
			foreach (TextAsset asset in Resources.LoadAll<TextAsset>(ResourcesFolder))
			{
				try
				{
					byCode[asset.name] = StudioLanguage.Parse(asset.name, asset.text, "Resources/" + ResourcesFolder + "/" + asset.name);
				}
				catch (InvalidOperationException exception)
				{
					Debug.LogError("Studio text: the built-in language " + asset.name + " can't be read: " + exception.Message);
				}
			}
			if (!byCode.ContainsKey(English))
			{
				Debug.LogError("Studio text: there is no Resources/" + ResourcesFolder + "/" + English + ".json; every text shows as missing");
				byCode[English] = StudioLanguage.Made(English, "English", null, new Dictionary<string, string>());
			}
			foreach (string folder in Folders(args).Where(Directory.Exists))
			{
				foreach (string file in Directory.GetFiles(folder, "*.json").OrderBy(f => f, StringComparer.Ordinal))
				{
					string code = Path.GetFileNameWithoutExtension(file);
					if (string.Equals(code, English, StringComparison.OrdinalIgnoreCase) || string.Equals(code, Pseudo, StringComparison.OrdinalIgnoreCase))
					{
						Debug.LogWarning("Studio text: " + file + " is passed over: " + code + " is the program's own (English is the source, " + Pseudo + " the test language)");
						continue;
					}
					try
					{
						byCode[code] = StudioLanguage.Parse(code, File.ReadAllText(file, Encoding.UTF8), file);
					}
					catch (Exception exception) when (exception is InvalidOperationException || exception is IOException || exception is UnauthorizedAccessException)
					{
						Debug.LogWarning("Studio text: the language file " + file + " can't be read: " + exception.Message);
					}
				}
			}
			StudioLanguage source = byCode[English];
			List<StudioLanguage> languages = new List<StudioLanguage> { source };
			languages.AddRange(byCode.Values.Where(l => l != source).OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.Code, StringComparer.Ordinal));
			languages.Add(StudioPseudo.From(source));
			return languages;
		}

		/// <summary>Reads the languages and picks the one to use on first use.</summary>
		private static void Ensure()
		{
			if (available == null)
			{
				Reload(Environment.GetCommandLineArgs());
			}
		}

		/// <summary>Logs, once, a key even English lacks.</summary>
		private static void Missing(string key)
		{
			if (reported.Add(key ?? ""))
			{
				Debug.LogError("Studio text: no text for the key " + key + " (add it to Resources/" + ResourcesFolder + "/" + English + ".json)");
			}
		}

		/// <summary>The value after an option in command-line arguments, or null.</summary>
		private static string ValueAfter(IReadOnlyList<string> args, string option)
		{
			for (int i = 0; args != null && i + 1 < args.Count; i++)
			{
				if (args[i] == option && !string.IsNullOrWhiteSpace(args[i + 1]))
				{
					return args[i + 1].Trim();
				}
			}
			return null;
		}
	}
}
