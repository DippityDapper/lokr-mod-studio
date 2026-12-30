using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Game.Units;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Pictures without the game's art, for tutorials that ship publicly (TutorialCapture): while On, the stage lays its board out as plain hexes of its own, draws any unit with a game body as a stand-in unit of a mod (a hero's or an enemy's, made from Kenney's CC0 art), plays none of the game's own effects and projectiles (the mods' own still play), skill and status icons are plain placeholders, and the game's own writing (a game ability's description, a game sound's title) is a plain stand-in in Mod Studio's words; the game's names and ids stay as they are.</summary>
	public static class PlainPictures
	{
		/// <summary>The pixels of the plain hex picture across.</summary>
		public const int HexPixels = 220;

		/// <summary>How much of a hex's cell the plain hex fills, leaving a gap between hexes.</summary>
		public const float HexFill = 0.93f;

		/// <summary>The pixels of a placeholder icon a side.</summary>
		public const int IconPixels = 64;

		private static readonly Dictionary<string, Sprite> Icons = new Dictionary<string, Sprite>(StringComparer.Ordinal);

		private static Sprite hex;

		/// <summary>Whether pictures are drawn without the game's art.</summary>
		public static bool On { get; set; }

		/// <summary>The mod unit drawn in place of a game hero's body, or null.</summary>
		public static string HeroStandIn { get; set; }

		/// <summary>The mod unit drawn in place of any other game body, or null.</summary>
		public static string EnemyStandIn { get; set; }

		/// <summary>Whether a look (an effect or a projectile, by name) is drawn on a stage: always while Off; while On only the mods' own, never one of the game's effects or projectiles.</summary>
		public static bool Shows(string look)
		{
			if (!On || string.IsNullOrEmpty(look))
			{
				return true;
			}
			return !Effects.GameLooks.Effects().Contains(look, StringComparer.OrdinalIgnoreCase) && !Effects.GameLooks.IsGameProjectile(look);
		}

		/// <summary>A game ability's description as the screens show it: while On a plain stand-in naming the ability (the game's prose kept out of the pictures, as its art is), else the description itself.</summary>
		public static string Description(string description, string name)
		{
			return On && !string.IsNullOrWhiteSpace(description) ? StudioText.Get("plain_pictures.description", ("name", name ?? "")) : description;
		}

		/// <summary>A sound's name in words as the screens show it: while On a plain stand-in for one of the game's sounds (its title kept out of the pictures with the game's writing), else the words.</summary>
		public static string Sound(string name, string words)
		{
			return On && Sounds.GameSounds.Has(name) ? StudioText.Get("plain_pictures.sound") : words;
		}

		/// <summary>The stand-in unit for a unit's game body: the hero's for a hero, else the enemy's (null when none is set).</summary>
		public static string StandInFor(UnitDefinition definition)
		{
			return definition != null && definition.IsPlayableHero ? HeroStandIn : EnemyStandIn;
		}

		/// <summary>The unit a unit's body is drawn from in a portrait, in the content in use: while On, a unit with a game body (no mod's own rig or flipbook of its body's name) is drawn as its stand-in (when the content has it); else the unit itself.</summary>
		public static UnitDefinition Drawn(UnitDefinition definition)
		{
			if (!On || definition == null || !string.IsNullOrEmpty(definition.metaExo) && Ironhide.Legends.Model.Content.ModAssets.Has("units", definition.metaExo))
			{
				return definition;
			}
			return UnityDefinitionsParser.instance.Definitions.TryGetValue(StandInFor(definition) ?? "", out UnitDefinition standIn) ? standIn : definition;
		}

		/// <summary>The colour a plain hex takes for a tint (StageTints), the theme's colours for an ability's reach, area and target.</summary>
		public static Color TintColor(string tint, bool helps)
		{
			StudioTheme theme = StudioTheme.Current;
			switch (tint)
			{
				case StageTints.Range:
					return Faded(theme.ColorOf("reach"), 0.75f);
				case StageTints.Area:
					return helps ? theme.ColorOf("ok") : theme.ColorOf("area");
				case StageTints.Target:
					return helps ? Color.Lerp(theme.ColorOf("ok"), Color.white, 0.35f) : theme.ColorOf("target");
				case StageTints.Caster:
					return theme.ColorOf("accent");
				case StageTints.Unreachable:
				case StageTints.NoMove:
					return theme.ColorOf("error");
				case StageTints.MoveTo:
				case StageTints.PathEnd:
					return Color.Lerp(theme.ColorOf("accent"), Color.white, 0.45f);
				case StageTints.Path:
					return Color.Lerp(theme.ColorOf("accent"), Color.white, 0.2f);
				case StageTints.PathBeyond:
					return Faded(theme.ColorOf("error"), 0.75f);
				default:
					return new Color(0.30f, 0.32f, 0.37f, 1f);
			}
		}

		/// <summary>The size of the plain hex picture in stage units (as wide as RulesBoard's hex, as tall as a pointy-topped hex of its rows).</summary>
		public static Vector2 HexSize => new Vector2(RulesBoard.HexSize.x, Mathf.Abs(RulesBoard.HexSize.y) / 0.75f);

		/// <summary>The plain hex: a pointy-topped hexagon of the board's cell shape (HexSize), white with a lighter rim, tinted by its renderer's colour.</summary>
		public static Sprite Hex()
		{
			if (hex != null)
			{
				return hex;
			}
			Vector2 cell = HexSize;
			int width = HexPixels;
			int height = Mathf.RoundToInt(HexPixels * cell.y / cell.x);
			Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
			{
				name = "Plain hex",
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp
			};
			Color32[] pixels = new Color32[width * height];
			float halfWidth = width * HexFill / 2f;
			float halfHeight = height * HexFill / 2f;
			float rim = width * 0.045f;
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					float inside = Inside(x + 0.5f - width / 2f, y + 0.5f - height / 2f, halfWidth, halfHeight);
					float alpha = Mathf.Clamp01(inside + 0.5f);
					float shade = inside < rim ? 1f : 0.82f;
					byte value = (byte)Mathf.RoundToInt(255f * shade);
					pixels[y * width + x] = new Color32(value, value, value, (byte)Mathf.RoundToInt(255f * alpha));
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply(false, true);
			hex = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), width / cell.x);
			hex.name = "Plain hex";
			return hex;
		}

		/// <summary>How far a point is inside a pointy-topped hexagon of these half sizes, in pixels (negative outside).</summary>
		private static float Inside(float x, float y, float halfWidth, float halfHeight)
		{
			float ax = Mathf.Abs(x);
			float ay = Mathf.Abs(y);
			float side = halfWidth - ax;
			float slope = halfHeight / 2f / halfWidth;
			float edgeLength = Mathf.Sqrt(1f + slope * slope);
			float slanted = (halfHeight - ay - slope * ax) / edgeLength;
			return Mathf.Min(side, slanted);
		}

		/// <summary>A placeholder for a skill icon: a rounded square in a colour of its own (from the icon's name) with a lighter diamond in it.</summary>
		public static Sprite Icon(string name)
		{
			string key = name ?? "";
			if (Icons.TryGetValue(key, out Sprite made))
			{
				return made;
			}
			int hash = 17;
			foreach (char c in key)
			{
				hash = unchecked(hash * 31 + c);
			}
			Color back = Color.HSVToRGB(Mathf.Abs(hash % 360) / 360f, 0.45f, 0.62f);
			Color front = Color.Lerp(back, Color.white, 0.55f);
			Texture2D texture = new Texture2D(IconPixels, IconPixels, TextureFormat.RGBA32, false)
			{
				name = "Placeholder icon " + key,
				filterMode = FilterMode.Bilinear,
				wrapMode = TextureWrapMode.Clamp
			};
			Color32[] pixels = new Color32[IconPixels * IconPixels];
			float half = IconPixels / 2f;
			float corner = IconPixels * 0.18f;
			for (int y = 0; y < IconPixels; y++)
			{
				for (int x = 0; x < IconPixels; x++)
				{
					float px = Mathf.Abs(x + 0.5f - half);
					float py = Mathf.Abs(y + 0.5f - half);
					float cx = Mathf.Max(0f, px - (half - corner));
					float cy = Mathf.Max(0f, py - (half - corner));
					float outside = Mathf.Sqrt(cx * cx + cy * cy) - corner;
					float alpha = Mathf.Clamp01(0.5f - outside);
					Color color = px + py < half * 0.6f ? front : back;
					color.a = alpha;
					pixels[y * IconPixels + x] = color;
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply(false, true);
			made = Sprite.Create(texture, new Rect(0f, 0f, IconPixels, IconPixels), new Vector2(0.5f, 0.5f), IconPixels);
			made.name = texture.name;
			Icons[key] = made;
			return made;
		}

		private static Color Faded(Color color, float strength)
		{
			return Color.Lerp(TintColor(StageTints.Plain, false), color, strength);
		}
	}
}
