using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Lokr.Studio.Art
{
	/// <summary>An ability's own icon picture: the first frame of the modder's art (a PNG, or an art program's file the Art module reads: Krita, Aseprite, and the others as they are added), cut to what is drawn, made square and shrunk (or grown) to the game's skill icons' size (144 pixels a side, as all 309 of the game's are), written as the image the game shows for the ability's icon (art/skill_icon_&lt;icon&gt;.png, which the game reads as assets/images/).</summary>
	public static class ArtIcon
	{
		/// <summary>The game's skill icons' side, in pixels.</summary>
		public const int Size = 144;

		/// <summary>The prefix of a skill icon's image name, before the ability's icon field.</summary>
		public const string Prefix = "skill_icon_";

		/// <summary>The folder (at the mod's root) the program writes icons to, which the game reads as assets/images/.</summary>
		public const string Folder = "art";

		/// <summary>The first frame of a picture or art file (its first animation's), or null with why (a code: missing, not_art, unreadable, empty).</summary>
		public static ArtImage FirstFrame(string path, out string problem)
		{
			problem = null;
			if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
			{
				problem = "missing";
				return null;
			}
			List<ArtPart> parts = ArtSources.Find(path);
			if (parts.Count == 0)
			{
				problem = "not_art";
				return null;
			}
			try
			{
				ArtNotes notes = new ArtNotes();
				ArtImage frame = parts[0].Read(notes).SelectMany(a => a.Frames).FirstOrDefault();
				if (frame == null || frame.OpaqueBounds().IsEmpty)
				{
					problem = "empty";
					return null;
				}
				return frame;
			}
			catch (Exception)
			{
				problem = "unreadable";
				return null;
			}
		}

		/// <summary>A picture made into an icon: cut to what is drawn, centred on a transparent square (its longer side), then shrunk (or grown) to side pixels, each pixel the average of what it covers (colours weighed by their alpha, so edges don't darken).</summary>
		public static ArtImage Square(ArtImage image, int side = Size)
		{
			ArtRect bounds = image.OpaqueBounds();
			ArtImage cut = bounds.IsEmpty ? image : image.Crop(bounds);
			int longer = Math.Max(cut.Width, cut.Height);
			ArtImage square = new ArtImage(longer, longer);
			int left = (longer - cut.Width) / 2;
			int top = (longer - cut.Height) / 2;
			for (int y = 0; y < cut.Height; y++)
			{
				Buffer.BlockCopy(cut.Rgba, y * cut.Width * 4, square.Rgba, ((top + y) * longer + left) * 4, cut.Width * 4);
			}
			return Resize(square, side, side);
		}

		/// <summary>A picture resized by area averaging (alpha-weighted colours).</summary>
		public static ArtImage Resize(ArtImage image, int width, int height)
		{
			ArtImage result = new ArtImage(width, height);
			double sx = (double)image.Width / width;
			double sy = (double)image.Height / height;
			for (int y = 0; y < height; y++)
			{
				double y0 = y * sy;
				double y1 = Math.Min(image.Height, (y + 1) * sy);
				for (int x = 0; x < width; x++)
				{
					double x0 = x * sx;
					double x1 = Math.Min(image.Width, (x + 1) * sx);
					double r = 0, g = 0, b = 0, a = 0, area = 0;
					for (int py = (int)Math.Floor(y0); py < Math.Ceiling(y1); py++)
					{
						double hy = Math.Min(y1, py + 1) - Math.Max(y0, py);
						if (hy <= 0)
						{
							continue;
						}
						for (int px = (int)Math.Floor(x0); px < Math.Ceiling(x1); px++)
						{
							double hx = Math.Min(x1, px + 1) - Math.Max(x0, px);
							if (hx <= 0)
							{
								continue;
							}
							double weight = hx * hy;
							int at = (py * image.Width + px) * 4;
							double alpha = image.Rgba[at + 3] / 255.0;
							r += image.Rgba[at] * alpha * weight;
							g += image.Rgba[at + 1] * alpha * weight;
							b += image.Rgba[at + 2] * alpha * weight;
							a += alpha * weight;
							area += weight;
						}
					}
					int to = (y * width + x) * 4;
					if (a > 0)
					{
						result.Rgba[to] = (byte)Math.Round(Math.Min(255, r / a));
						result.Rgba[to + 1] = (byte)Math.Round(Math.Min(255, g / a));
						result.Rgba[to + 2] = (byte)Math.Round(Math.Min(255, b / a));
					}
					result.Rgba[to + 3] = (byte)Math.Round(Math.Min(255, area > 0 ? a / area * 255 : 0));
				}
			}
			return result;
		}

		/// <summary>The image name the game shows for an icon field (skill_icon_&lt;icon&gt;).</summary>
		public static string ImageName(string icon)
		{
			return Prefix + icon;
		}

		/// <summary>The side of the game's status icons (Asst_EncounterModifierIcons_, shown beside a unit's health and in its details), in pixels: all 35 of the game's are 64.</summary>
		public const int StatusSize = 64;

		/// <summary>Where in a mod the program writes a status's icon picture: assets/images/, where the game finds the images it shows by name.</summary>
		public static readonly string StatusFolder = Path.Combine(Ironhide.Legends.Model.Content.ModFolders.Assets, "images");

		/// <summary>Writes an icon picture into a mod as the image of an icon field (art/skill_icon_&lt;icon&gt;.png, replacing the mod's own picture of that name wherever it is), whole or not at all (refused first, ModChangeBlocked, when the computer won't let it be written); its full path.</summary>
		public static string Write(string modRoot, string icon, ArtImage picture)
		{
			return Write(modRoot, icon, picture, Prefix, Folder);
		}

		/// <summary>Writes an icon picture into a mod as the image an icon field of a prefix names (prefix + icon, .png), replacing the mod's own picture of that name wherever it is, else in a folder of the mod's (art/ for a skill's, assets/images/ for a status's); whole or not at all; its full path.</summary>
		public static string Write(string modRoot, string icon, ArtImage picture, string prefix, string folder)
		{
			string path = PathOf(modRoot, icon, prefix) ?? Path.Combine(modRoot, folder, prefix + icon + ".png");
			ModChange.Check(new[] { path }, null, modRoot);
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			FlipbookWriter.WriteIfChanged(path, ArtPng.Encode(picture, CompressionLevel.Optimal));
			return Path.GetFullPath(path);
		}

		/// <summary>The mod's own picture of an icon field (art/**/skill_icon_&lt;icon&gt;.png or under assets/images/, any case, at its root or in its packages; another prefix for a status's icon), or null.</summary>
		public static string PathOf(string modRoot, string icon, string prefix = Prefix)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(icon) || !Directory.Exists(modRoot))
			{
				return null;
			}
			string wanted = prefix + icon;
			IEnumerable<string> folders = Ironhide.Legends.Model.Content.ModFolders.In(modRoot, Folder).Concat(Ironhide.Legends.Model.Content.ModFolders.In(modRoot, Ironhide.Legends.Model.Content.ModFolders.Assets).Select(a => Path.Combine(a, "images")).Where(Directory.Exists));
			foreach (string folder in folders)
			{
				string found = Directory.GetFiles(folder, "*.png", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), wanted, StringComparison.OrdinalIgnoreCase));
				if (found != null)
				{
					return Path.GetFullPath(found);
				}
			}
			return null;
		}
	}
}
