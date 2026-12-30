using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Lokr.Studio
{
	/// <summary>The fonts a language needs beyond the theme's (Noto Sans has Latin, Greek and Cyrillic; Chinese, Japanese, Korean and other scripts need their own): the names its language file gives are looked for on this computer, and each font found becomes a TextMeshPro fallback of the theme's heading and body fonts, so a letter the theme's font lacks is drawn from it. A name is a font file (a full path, or one beside the language file), an installed font's file name (msyh.ttc, NotoSansCJK-Regular), or an installed font's family (Microsoft YaHei, Noto Sans CJK SC, through Unity's own lookup of the system's fonts, bold looked for first for headings). TextMeshPro draws the first font of a collection (.ttc), which in the CJK collections has every CJK letter.</summary>
	public static class StudioFonts
	{
		private static readonly Dictionary<string, TMP_FontAsset> made = new Dictionary<string, TMP_FontAsset>(StringComparer.Ordinal);

		private static readonly Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.Ordinal);

		private static readonly HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);

		private static string[] installed;

		/// <summary>Gives the theme's body and heading fonts (and its code font, after the body font) as fallbacks the fonts the language in use names, then those the other languages name (so the language picker shows each language's own name in its letters); returns whether a font was found for the language in use's text, or none was needed (a language none of whose fonts is found is logged once).</summary>
		public static bool Apply(StudioTheme theme, StudioLanguage language, IEnumerable<StudioLanguage> others)
		{
			List<StudioLanguage> all = new[] { language }.Concat((others ?? Enumerable.Empty<StudioLanguage>()).Where(l => l != null && l != language)).ToList();
			List<TMP_FontAsset> body = all.SelectMany(l => Fallbacks(l, l.BodyFonts, false)).Distinct().ToList();
			List<TMP_FontAsset> heading = all.SelectMany(l => Fallbacks(l, l.HeadingFonts, true)).Distinct().ToList();
			bool has = Has(language);
			if (theme.Body != null)
			{
				theme.Body.fallbackFontAssetTable = body;
			}
			if (theme.Heading != null)
			{
				theme.Heading.fallbackFontAssetTable = heading.Count > 0 ? heading : body;
			}
			TMP_FontAsset code = theme.Code;
			if (code != null && code != theme.Body && theme.Body != null)
			{
				code.fallbackFontAssetTable = new[] { theme.Body }.Concat(body).Distinct().ToList();
			}
			if (!has && reported.Add(language.Code))
			{
				Debug.LogWarning("Studio fonts: none of the fonts the language " + language.Code + " names is on this computer (" + string.Join(", ", language.BodyFonts) + "); its letters the theme's font lacks show as boxes");
			}
			return has;
		}

		/// <summary>Whether this computer has a font for the language's text, or it needs none.</summary>
		public static bool Has(StudioLanguage language)
		{
			return language.BodyFonts.Count == 0 || language.BodyFonts.Any(name => FileOf(name, false, Beside(language)) != null);
		}

		/// <summary>The font file a name means on this computer (bold looked for first when bold): a font file (a full path, or one in the folder beside), an installed font's file name, or an installed font's family; null when none is found.</summary>
		public static string FileOf(string name, bool bold, string beside)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return null;
			}
			string key = name + (bold ? "|bold|" : "|regular|") + beside;
			if (found.TryGetValue(key, out string known))
			{
				return known;
			}
			string file = AsFile(name.Trim(), beside) ?? Installed(name.Trim()) ?? (bold ? Family(name.Trim(), "Bold") : null) ?? Family(name.Trim(), "Regular");
			found[key] = file;
			return file;
		}

		/// <summary>The TextMeshPro fonts of the names found, in their order, each file once.</summary>
		private static List<TMP_FontAsset> Fallbacks(StudioLanguage language, IReadOnlyList<string> names, bool bold)
		{
			List<TMP_FontAsset> fonts = new List<TMP_FontAsset>();
			foreach (string name in names)
			{
				string file = FileOf(name, bold, Beside(language));
				TMP_FontAsset font = file == null ? null : FontFrom(file);
				if (font != null && !fonts.Contains(font))
				{
					fonts.Add(font);
				}
			}
			return fonts;
		}

		/// <summary>The folder a language file is in, or null for one built in or made.</summary>
		private static string Beside(StudioLanguage language)
		{
			return language.Source != null && Path.IsPathRooted(language.Source) ? Path.GetDirectoryName(language.Source) : null;
		}

		/// <summary>A name as a font file: a full path, or a path in the folder beside, that is there; else null.</summary>
		private static string AsFile(string name, string beside)
		{
			string extension = Path.GetExtension(name).ToLowerInvariant();
			if (extension != ".ttf" && extension != ".otf" && extension != ".ttc" && extension != ".otc")
			{
				return null;
			}
			try
			{
				if (Path.IsPathRooted(name))
				{
					return File.Exists(name) ? Path.GetFullPath(name) : null;
				}
				string there = beside == null ? null : Path.Combine(beside, name);
				return there != null && File.Exists(there) ? Path.GetFullPath(there) : null;
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException)
			{
				return null;
			}
		}

		/// <summary>The installed font whose file is so named (with or without its extension, ignoring case), or null.</summary>
		private static string Installed(string name)
		{
			if (installed == null)
			{
				installed = Font.GetPathsToOSFonts() ?? new string[0];
			}
			return installed.FirstOrDefault(path => string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>The file of an installed font family in a style, through Unity's own lookup of the system's fonts (FontEngine.TryGetSystemFontReference, not public in Unity 2020.3: null, with a warning once, when it isn't there).</summary>
		private static string Family(string family, string style)
		{
			MethodInfo lookup = typeof(FontEngine).GetMethod("TryGetSystemFontReference", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (lookup == null || lookup.GetParameters().Length != 3)
			{
				if (reported.Add("lookup"))
				{
					Debug.LogWarning("Studio fonts: this Unity has no FontEngine.TryGetSystemFontReference, so fonts are found by file name only");
				}
				return null;
			}
			try
			{
				FontEngine.InitializeFontEngine();
				object[] arguments = { family, style, null };
				if (!(bool)lookup.Invoke(null, arguments) || arguments[2] == null)
				{
					return null;
				}
				object reference = arguments[2];
				const BindingFlags members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
				string path = reference.GetType().GetField("filePath", members)?.GetValue(reference) as string ?? reference.GetType().GetProperty("filePath", members)?.GetValue(reference) as string;
				return !string.IsNullOrEmpty(path) && File.Exists(path) ? path : null;
			}
			catch (Exception exception) when (exception is TargetInvocationException || exception is ArgumentException || exception is InvalidCastException)
			{
				Debug.LogWarning("Studio fonts: looking for the font " + family + " " + style + " failed: " + exception.Message);
				return null;
			}
		}

		/// <summary>The TextMeshPro font of a font file, made once (its glyphs added as text needs them); null, with a warning, when it can't be read.</summary>
		private static TMP_FontAsset FontFrom(string file)
		{
			if (made.TryGetValue(file, out TMP_FontAsset known))
			{
				return known;
			}
			TMP_FontAsset font = null;
			try
			{
				Font source = new Font(file);
				font = StudioTheme.MakeFont(source);
				if (font != null)
				{
					font.name = Path.GetFileNameWithoutExtension(file);
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("Studio fonts: " + file + " can't be read: " + exception.Message);
			}
			if (font == null && reported.Add(file))
			{
				Debug.LogWarning("Studio fonts: " + file + " can't be made a font");
			}
			made[file] = font;
			return font;
		}
	}
}
