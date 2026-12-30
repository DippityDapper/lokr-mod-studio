using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

namespace Lokr.Studio
{
	/// <summary>The program's look, kept apart so an artist can replace it: every sprite, colour, font and sound the screens use, named by role in a theme.json. The default is Kenney's UI Pack, its Grey set darkened (tools/make-theme.py), with the Noto Sans font in Resources/StudioTheme; a folder holding a theme.json and its pictures (-theme DIR, else theme/ next to the program) replaces it without building the program again (its fonts and sounds name the default theme's). The fonts a language needs beyond the theme's are its fallbacks (StudioFonts).</summary>
	public sealed class StudioTheme
	{
		/// <summary>The Resources folder of the default theme.</summary>
		public const string ResourcesFolder = "StudioTheme";

		/// <summary>The theme's description file, in its folder.</summary>
		public const string FileName = "theme.json";

		/// <summary>The command-line option naming a theme folder.</summary>
		public const string ThemeOption = "-theme";

		/// <summary>The size the fonts' letters are drawn at into their atlas, in points (the screens' text is 16 to 40).</summary>
		public const int FontSampling = 64;

		/// <summary>The room around each letter in a font's atlas, in pixels.</summary>
		public const int FontPadding = 6;

		/// <summary>The width and height of a font's atlas pages, in pixels: room for several hundred letters on one page, so a page is seldom added while the program runs.</summary>
		public const int FontAtlas = 2048;

		private static StudioTheme current;

		private readonly JSONNode json;

		private readonly string folder;

		private readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

		private readonly Dictionary<string, TMP_FontAsset> fonts = new Dictionary<string, TMP_FontAsset>();

		private readonly HashSet<string> reported = new HashSet<string>();

		private readonly Dictionary<string, AudioClip> sounds = new Dictionary<string, AudioClip>();

		private readonly Dictionary<string, UnityWebRequest> soundLoads = new Dictionary<string, UnityWebRequest>();

		private StudioTheme(JSONNode json, string folder)
		{
			this.json = json;
			this.folder = folder;
		}

		/// <summary>The theme in use, read on first use.</summary>
		public static StudioTheme Current => current ?? (current = Load(FolderToUse(Environment.GetCommandLineArgs())));

		/// <summary>The theme's name.</summary>
		public string Name => json["name"].Value;

		/// <summary>Who made it, as the program credits it: for the default theme its credit in the language in use (theme.credit), for a theme folder its theme.json's credit as written.</summary>
		public string Credit => folder == null ? StudioText.Get("theme.credit") : json["credit"].Value;

		/// <summary>The folder it was read from, or null for the default theme in Resources.</summary>
		public string Folder => folder;

		/// <summary>Every sprite role its theme.json names.</summary>
		public IEnumerable<string> SpriteRoles => json["sprites"].Linq.Select(pair => pair.Key).ToList();

		/// <summary>Every colour role its theme.json names.</summary>
		public IEnumerable<string> ColorRoles => json["colors"].Linq.Select(pair => pair.Key).ToList();

		/// <summary>Every sound role its theme.json names.</summary>
		public IEnumerable<string> SoundRoles => json["sounds"].Linq.Select(pair => pair.Key).ToList();

		/// <summary>The folder the default theme's pictures, fonts and sounds are read from when the player's Resources don't hold them (the program built without Unity into a copy of the game, whose Resources get only its text): StudioTheme in the player's StreamingAssets.</summary>
		public static string LooseFolder => Path.Combine(Application.streamingAssetsPath, ResourcesFolder);

		/// <summary>The heading font (buttons, titles): its theme.json's fonts.heading.</summary>
		public TMP_FontAsset Heading => FontOf("heading");

		/// <summary>The body font (text, fields, lists): its theme.json's fonts.body.</summary>
		public TMP_FontAsset Body => FontOf("body");

		/// <summary>The default theme's code font, used when a theme names none (its fonts.code).</summary>
		public const string DefaultCodeFont = "DejaVuSansMono";

		/// <summary>The code font (JSON, formulas, scripts in the code boxes, CodeBox): its theme.json's fonts.code, else the default theme's DejaVu Sans Mono; a letter it lacks drawn from the body font and its fallbacks.</summary>
		public TMP_FontAsset Code
		{
			get
			{
				bool made = fonts.ContainsKey("code");
				TMP_FontAsset code = string.IsNullOrEmpty(json["fonts"]["code"].Value) ? CodeFallback() : FontOf("code");
				if (!made && code != null && code != Body && Body != null && (code.fallbackFontAssetTable == null || code.fallbackFontAssetTable.Count == 0))
				{
					code.fallbackFontAssetTable = new List<TMP_FontAsset> { Body };
				}
				return code;
			}
		}

		/// <summary>The default theme's code font for a theme that names none, made once.</summary>
		private TMP_FontAsset CodeFallback()
		{
			if (fonts.TryGetValue("code", out TMP_FontAsset made))
			{
				return made;
			}
			Font font = Resources.Load<Font>(ResourcesFolder + "/" + DefaultCodeFont) ?? LooseFont(DefaultCodeFont);
			TMP_FontAsset asset = font == null ? Body : MakeFont(font);
			if (font != null)
			{
				asset.name = DefaultCodeFont;
			}
			fonts["code"] = asset;
			return asset;
		}

		/// <summary>Reads a theme: theme.json and its pictures from a folder, or the default theme from Resources when folder is null; throws InvalidOperationException when its theme.json is missing or isn't JSON.</summary>
		public static StudioTheme Load(string folder)
		{
			string text = folder == null ? Resources.Load<TextAsset>(ResourcesFolder + "/theme")?.text : File.Exists(Path.Combine(folder, FileName)) ? File.ReadAllText(Path.Combine(folder, FileName)) : null;
			if (string.IsNullOrEmpty(text))
			{
				throw new InvalidOperationException("no " + FileName + " in " + (folder ?? "Resources/" + ResourcesFolder));
			}
			JSONNode parsed;
			try
			{
				parsed = JSONNode.Parse(text);
			}
			catch (Exception exception)
			{
				throw new InvalidOperationException(FileName + " in " + (folder ?? "Resources/" + ResourcesFolder) + " isn't JSON: " + exception.Message);
			}
			if (parsed == null || !parsed.IsObject)
			{
				throw new InvalidOperationException(FileName + " in " + (folder ?? "Resources/" + ResourcesFolder) + " isn't a JSON object");
			}
			return new StudioTheme(parsed, folder);
		}

		/// <summary>Uses this theme from now on (tests, or a theme picked while running).</summary>
		public static void Use(StudioTheme theme)
		{
			current = theme;
		}

		/// <summary>The theme folder these command-line arguments name (-theme DIR), else theme/ next to the program when it holds a theme.json, else null (the default theme).</summary>
		public static string FolderToUse(IReadOnlyList<string> args)
		{
			for (int i = 0; i + 1 < args.Count; i++)
			{
				if (args[i] == ThemeOption)
				{
					return Path.GetFullPath(args[i + 1]);
				}
			}
			string beside = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "theme");
			return File.Exists(Path.Combine(beside, FileName)) ? beside : null;
		}

		/// <summary>The sprite of a role: its picture, sliced by the border its theme.json gives it; null (with a warning, once) when the theme has no such role or picture.</summary>
		public Sprite SpriteOf(string role)
		{
			if (sprites.TryGetValue(role, out Sprite made))
			{
				return made;
			}
			JSONNode entry = json["sprites"][role];
			Texture2D texture = entry.IsObject ? Picture(entry["file"].Value) : null;
			if (texture == null)
			{
				Report("no picture for the sprite " + role + (entry.IsObject ? " (" + entry["file"].Value + ")" : ""));
				sprites[role] = null;
				return null;
			}
			JSONNode border = entry["border"];
			Vector4 slices = border.IsObject ? new Vector4(border["left"].AsFloat, border["bottom"].AsFloat, border["right"].AsFloat, border["top"].AsFloat) : Vector4.zero;
			Sprite sprite = UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, slices);
			sprite.name = role;
			sprites[role] = sprite;
			return sprite;
		}

		/// <summary>Whether its theme.json names a sprite for a role (an optional one, such as a button's hover picture or a card's picked one), without a warning when it doesn't.</summary>
		public bool HasSprite(string role)
		{
			return !string.IsNullOrEmpty(role) && json["sprites"][role].IsObject;
		}

		/// <summary>The WCAG 2 contrast ratio of two colours, from 1 (the same) to 21 (black on white): text wants 4.5 or more, icons and large text 3.</summary>
		public static double Contrast(Color a, Color b)
		{
			double la = Luminance(a);
			double lb = Luminance(b);
			return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
		}

		/// <summary>A colour's WCAG 2 relative luminance, from its 8-bit sRGB channels.</summary>
		public static double Luminance(Color color)
		{
			return 0.2126 * Linear(color.r) + 0.7152 * Linear(color.g) + 0.0722 * Linear(color.b);
		}

		/// <summary>An sRGB channel, rounded to 8 bits, made linear.</summary>
		private static double Linear(float channel)
		{
			double c = Math.Round(Mathf.Clamp01(channel) * 255.0) / 255.0;
			return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
		}

		/// <summary>Whether a role's sprite is sliced (its theme.json gives it a border), so an Image stretches it by its edges.</summary>
		public bool Sliced(string role)
		{
			Sprite sprite = SpriteOf(role);
			return sprite != null && sprite.border != Vector4.zero;
		}

		/// <summary>The colour of a role ("#RRGGBB" or "#RRGGBBAA" in its theme.json); magenta (with a warning, once) when the theme has none.</summary>
		public Color ColorOf(string role)
		{
			string value = json["colors"][role].Value;
			if (!string.IsNullOrEmpty(value) && ColorUtility.TryParseHtmlString(value, out Color color))
			{
				return color;
			}
			Report("no colour " + role);
			return UnityEngine.Color.magenta;
		}

		/// <summary>The font of a role (heading, body): the default theme's font its theme.json names, made a TextMeshPro font asset on first use; TextMeshPro's default font (with a warning, once) when it can't be loaded.</summary>
		public TMP_FontAsset FontOf(string role)
		{
			if (fonts.TryGetValue(role, out TMP_FontAsset made))
			{
				return made;
			}
			string name = json["fonts"][role].Value;
			Font font = string.IsNullOrEmpty(name) ? null : Resources.Load<Font>(ResourcesFolder + "/" + name) ?? LooseFont(name);
			TMP_FontAsset asset = font == null ? null : MakeFont(font);
			if (asset == null)
			{
				Report("no font for " + role + (string.IsNullOrEmpty(name) ? "" : " (" + name + ")"));
				asset = TMP_Settings.defaultFontAsset;
			}
			else
			{
				asset.name = name;
			}
			fonts[role] = asset;
			return asset;
		}

		/// <summary>A TextMeshPro font of a font file, its letters added to its atlas as text needs them (FontSampling, FontPadding, pages of FontAtlas); null when it can't be read.</summary>
		public static TMP_FontAsset MakeFont(Font font)
		{
			return TMP_FontAsset.CreateFontAsset(font, FontSampling, FontPadding, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, FontAtlas, FontAtlas);
		}

		/// <summary>The sound of a role (its theme.json's sounds, from the default theme), or null when it has none; one only in LooseFolder (an Ogg Vorbis file) is null until it has loaded, its loading started by the first ask.</summary>
		public AudioClip SoundOf(string role)
		{
			string name = json["sounds"][role].Value;
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}
			if (sounds.TryGetValue(name, out AudioClip known))
			{
				return known;
			}
			AudioClip clip = Resources.Load<AudioClip>(ResourcesFolder + "/" + name);
			if (clip != null)
			{
				sounds[name] = clip;
				return clip;
			}
			return LooseSound(name);
		}

		/// <summary>A sound of the default theme from LooseFolder: its loading started on the first ask, the clip once it has loaded (null before, and when the file is missing or can't be read, with a warning, once).</summary>
		private AudioClip LooseSound(string name)
		{
			if (!soundLoads.TryGetValue(name, out UnityWebRequest load))
			{
				string path = Path.Combine(LooseFolder, name + ".ogg");
				if (!File.Exists(path))
				{
					Report("no sound " + name);
					sounds[name] = null;
					return null;
				}
				load = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS);
				soundLoads[name] = load;
				load.SendWebRequest();
				return null;
			}
			if (!load.isDone)
			{
				return null;
			}
			AudioClip clip = load.result == UnityWebRequest.Result.Success ? DownloadHandlerAudioClip.GetContent(load) : null;
			if (clip == null)
			{
				Report("the sound " + name + " can't be read: " + load.error);
			}
			else
			{
				clip.name = name;
			}
			load.Dispose();
			soundLoads.Remove(name);
			sounds[name] = clip;
			return clip;
		}

		/// <summary>A font of the default theme from LooseFolder (its name with .ttf or .otf), or null when there is none.</summary>
		private static Font LooseFont(string name)
		{
			foreach (string extension in new[] { ".ttf", ".otf" })
			{
				string path = Path.Combine(LooseFolder, name + extension);
				if (File.Exists(path))
				{
					return new Font(path);
				}
			}
			return null;
		}

		/// <summary>A picture by its file's name without .png: from the theme's folder, else from the default theme in Resources; null when neither has it.</summary>
		private Texture2D Picture(string file)
		{
			if (string.IsNullOrEmpty(file))
			{
				return null;
			}
			Texture2D own = folder == null ? null : Png(Path.Combine(folder, file + ".png"), file);
			if (own != null)
			{
				return own;
			}
			return Resources.Load<Texture2D>(ResourcesFolder + "/" + file) ?? Png(Path.Combine(LooseFolder, file + ".png"), file);
		}

		/// <summary>A picture read from a PNG file, as the default theme's pictures are imported (no mipmaps, clamped, bilinear), or null when the file is missing or isn't a picture.</summary>
		private static Texture2D Png(string path, string name)
		{
			if (!File.Exists(path))
			{
				return null;
			}
			Texture2D loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
			if (!loaded.LoadImage(File.ReadAllBytes(path)))
			{
				return null;
			}
			loaded.name = name;
			loaded.wrapMode = TextureWrapMode.Clamp;
			loaded.filterMode = FilterMode.Bilinear;
			return loaded;
		}

		/// <summary>Logs a problem with the theme once.</summary>
		private void Report(string problem)
		{
			if (reported.Add(problem))
			{
				Debug.LogWarning("Studio theme " + (folder ?? "(default)") + ": " + problem);
			}
		}
	}
}
