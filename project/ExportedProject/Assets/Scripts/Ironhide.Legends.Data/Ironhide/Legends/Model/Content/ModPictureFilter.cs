using System;
using System.Linq;
using UnityEngine;

namespace Ironhide.Legends.Model.Content
{
	/// <summary>How a mod's pictures are drawn when shown bigger or smaller than drawn (content API 3.26): "point" keeps every pixel a sharp square (Sharp pixels, for pixel art), "smooth" blends neighbouring pixels (the game's own pictures, the default). A look (fx.json, a stage, projectile.json), a particle system, a flipbook (flipbook.json), an image's settings file and a mod as a whole (mod.json "filter", the default of all its pictures) may say which.</summary>
	public static class ModPictureFilter
	{
		/// <summary>The setting's name in every file that has it.</summary>
		public const string Key = "filter";

		/// <summary>Sharp pixels: each pixel drawn as a square of its own colour.</summary>
		public const string Point = "point";

		/// <summary>Neighbouring pixels blended, as the game draws its own pictures.</summary>
		public const string Smooth = "smooth";

		/// <summary>Whether a "filter" value asks for sharp pixels (true for "point", false for "smooth"); throws FormatException saying where and what it may be for anything else.</summary>
		public static bool Read(string value, string where)
		{
			if (value == Point || value == Smooth)
			{
				return value == Point;
			}
			throw new FormatException(where + ": \"" + value + "\": it may be \"" + Point + "\" (sharp pixels, for pixel art) or \"" + Smooth + "\" (blended, the default)");
		}

		/// <summary>The texture filter for sharp pixels or not.</summary>
		public static FilterMode Mode(bool sharp)
		{
			return sharp ? FilterMode.Point : FilterMode.Bilinear;
		}

		/// <summary>Whether a mod's mod.json asks for its pictures drawn sharp by default ("filter": "point"); false for one that says "smooth", none or something else (reported when the mods are configured).</summary>
		public static bool SharpByDefault(ModManifest manifest)
		{
			return manifest != null && manifest.filter == Point;
		}

		/// <summary>Whether the loaded mod with this id asks for its pictures drawn sharp by default (false when there is none).</summary>
		public static bool SharpByDefault(string modId)
		{
			return modId != null && SharpByDefault(ContentFileSystem.Mods.FirstOrDefault(m => m.Id == modId)?.manifest);
		}

		/// <summary>Why a mod.json's "filter" can't be read, or null when it is "point", "smooth" or absent.</summary>
		public static string Problem(ModManifest manifest)
		{
			if (manifest == null || string.IsNullOrEmpty(manifest.filter) || manifest.filter == Point || manifest.filter == Smooth)
			{
				return null;
			}
			return "mod.json's \"filter\" is \"" + manifest.filter + "\": it may be \"" + Point + "\" (all its pictures drawn with sharp pixels, for pixel art) or \"" + Smooth + "\" (blended, the default); its pictures are drawn smooth";
		}
	}
}
