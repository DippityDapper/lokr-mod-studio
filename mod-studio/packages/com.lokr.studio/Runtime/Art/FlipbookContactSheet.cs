using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Lokr.Studio.Art
{
	/// <summary>A flipbook's animations on one picture (the kit's RigContactSheet, for artists to check their work and show it): a row an animation (not the portrait poses a hero's page adds: they are no animation, and their pictures are cut for the portraits), its name as the program shows it (the game's name when the pixel font can't draw that), frames and frames a second above it in the program's pixel font, then every frame at one scale for the whole sheet (so sizes compare), on grey, its ground line drawn, its number under it (from 1, as the program counts frames), and coloured bars over the frames its events fire on (start green, hit red, end blue, others yellow); a long animation wraps onto more rows. Written as a PNG.</summary>
	public static class FlipbookContactSheet
	{
		/// <summary>The most pixels a frame is drawn across or up.</summary>
		public const int Cell = 160;

		/// <summary>The most frames on one row before an animation wraps.</summary>
		public const int Columns = 12;

		/// <summary>The space round the sheet and between frames, in pixels.</summary>
		const int Margin = 16, Gap = 6, Text = 2, BarHeight = 6;

		/// <summary>Where in a mod the sheets are written (under source/, which the game never reads).</summary>
		public const string Folder = "source/contact-sheets";

		/// <summary>The sheet of a flipbook as a picture, its rows named by names (an animation's own name to the one the program shows; null: its own); null when it has no frames.</summary>
		public static ArtImage Make(FlipbookDetails flipbook, Func<string, string> names = null)
		{
			List<FlipbookAnimation> rows = flipbook.Animations.Where(a => a.Frames > 0 && !FlipbookGround.Portraits.Contains(a.Name)).ToList();
			if (rows.Count == 0 || flipbook.Width <= 0 || flipbook.Height <= 0)
				return null;
			double scale = Math.Min(1.0, (double)Cell / Math.Max(flipbook.Width, flipbook.Height));
			int cw = Math.Max(1, (int)Math.Round(flipbook.Width * scale)), ch = Math.Max(1, (int)Math.Round(flipbook.Height * scale));
			int line = PixelFont.Height * Text;
			int label = line + 8;
			int strip = BarHeight + 2 + ch + 4 + line + 10;
			int columns = Math.Min(Columns, rows.Max(a => a.Frames));
			int width = Math.Max(Margin * 2 + columns * (cw + Gap) - Gap, Margin * 2 + rows.Max(a => PixelFont.Measure(Label(a, names), Text)));
			int height = Margin;
			foreach (FlipbookAnimation a in rows)
				height += label + strip * ((a.Frames + Columns - 1) / Columns) + 8;
			height += Margin - 8;
			ArtImage sheet = new ArtImage(width, height);
			PixelFont.Fill(sheet, 0, 0, width, height, 84, 87, 92, 255);
			int y = Margin;
			int ground = ch - (int)Math.Round(flipbook.PivotY * ch);
			foreach (FlipbookAnimation a in rows)
			{
				PixelFont.Draw(sheet, Label(a, names), Margin, y, Text, 240, 242, 245, 255);
				y += label;
				for (int f = 0; f < a.Frames; f++)
				{
					int x = Margin + (f % Columns) * (cw + Gap);
					int top = y + (f / Columns) * strip;
					List<string> events = a.EventsOn(f);
					for (int e = 0; e < events.Count; e++)
					{
						(byte r, byte g, byte b) = Colour(events[e]);
						int part = cw / Math.Max(1, events.Count);
						PixelFont.Fill(sheet, x + e * part, top, e == events.Count - 1 ? cw - e * part : part, BarHeight, r, g, b, 255);
					}
					int cy = top + BarHeight + 2;
					PixelFont.Fill(sheet, x, cy, cw, ch, 104, 108, 114, 255);
					ArtImage frame = Load(a.Files[f]);
					if (frame != null)
						Over(sheet, Scaled(frame, cw, ch), x, cy);
					if (ground >= 0 && ground < ch)
						Blend(sheet, x, cy + ground, cw, 1, 140, 217, 140, 200);
					string number = (f + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
					PixelFont.Draw(sheet, number, x + (cw - PixelFont.Measure(number, Text)) / 2, cy + ch + 4, Text, 200, 204, 210, 255);
				}
				y += strip * ((a.Frames + Columns - 1) / Columns) + 8;
			}
			return sheet;
		}

		/// <summary>Writes a flipbook's sheet (its rows named by names, as Make) into its mod's contact sheet folder (Folder/Unit.png); the file's path, or null when it has no frames.</summary>
		public static string Write(string modFolder, string unit, FlipbookDetails flipbook, Func<string, string> names = null)
		{
			ArtImage sheet = Make(flipbook, names);
			if (sheet == null)
				return null;
			string folder = Path.Combine(modFolder, Folder.Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(folder);
			string path = Path.Combine(folder, unit + ".png");
			FlipbookWriter.WriteIfChanged(path, ArtPng.Encode(sheet, CompressionLevel.Optimal));
			return path;
		}

		/// <summary>A row's label: the animation's name (as names shows it, when the pixel font draws that; else its own), its frames and frames a second.</summary>
		public static string Label(FlipbookAnimation a, Func<string, string> names = null)
		{
			string shown = names?.Invoke(a.Name);
			string name = PixelFont.Draws(shown) ? shown : a.Name;
			return name + "  " + a.Frames + " FR  " + FlipbookDetails.Number(a.Fps) + " FPS";
		}

		/// <summary>An event's bar colour.</summary>
		static (byte, byte, byte) Colour(string ev)
		{
			switch (ev)
			{
				case FlipbookDetails.Start: return (64, 200, 120);
				case FlipbookDetails.Action: return (232, 52, 79);
				case FlipbookDetails.End: return (60, 150, 235);
				default: return (242, 180, 65);
			}
		}

		/// <summary>A frame file's picture, or null when it can't be read.</summary>
		static ArtImage Load(string path)
		{
			try
			{
				return ArtPng.Load(path);
			}
			catch (Exception e)
			{
				if (!(e is IOException || e is UnauthorizedAccessException || e is ArtReadException))
					throw;
				return null;
			}
		}

		/// <summary>A picture made smaller to a size, each pixel the average of those it covers (alpha weighted), or as it is when it already has that size.</summary>
		public static ArtImage Scaled(ArtImage source, int width, int height)
		{
			if (source.Width == width && source.Height == height)
				return source;
			ArtImage o = new ArtImage(width, height);
			double sx = (double)source.Width / width, sy = (double)source.Height / height;
			for (int y = 0; y < height; y++)
			{
				int y0 = (int)Math.Floor(y * sy), y1 = Math.Max(y0 + 1, (int)Math.Floor((y + 1) * sy));
				for (int x = 0; x < width; x++)
				{
					int x0 = (int)Math.Floor(x * sx), x1 = Math.Max(x0 + 1, (int)Math.Floor((x + 1) * sx));
					double r = 0, g = 0, b = 0, a = 0;
					int n = 0;
					for (int yy = y0; yy < Math.Min(y1, source.Height); yy++)
						for (int xx = x0; xx < Math.Min(x1, source.Width); xx++)
						{
							int i = (yy * source.Width + xx) * 4;
							double al = source.Rgba[i + 3];
							r += source.Rgba[i] * al;
							g += source.Rgba[i + 1] * al;
							b += source.Rgba[i + 2] * al;
							a += al;
							n++;
						}
					int o4 = (y * width + x) * 4;
					if (a > 0 && n > 0)
					{
						o.Rgba[o4] = (byte)Math.Round(r / a);
						o.Rgba[o4 + 1] = (byte)Math.Round(g / a);
						o.Rgba[o4 + 2] = (byte)Math.Round(b / a);
						o.Rgba[o4 + 3] = (byte)Math.Round(a / n);
					}
				}
			}
			return o;
		}

		/// <summary>Draws a picture over another with its top left at x, y.</summary>
		static void Over(ArtImage under, ArtImage over, int x, int y)
		{
			for (int row = 0; row < over.Height; row++)
			{
				int ty = y + row;
				if (ty < 0 || ty >= under.Height)
					continue;
				for (int col = 0; col < over.Width; col++)
				{
					int tx = x + col;
					if (tx < 0 || tx >= under.Width)
						continue;
					int s = (row * over.Width + col) * 4;
					Mix(under, tx, ty, over.Rgba[s], over.Rgba[s + 1], over.Rgba[s + 2], over.Rgba[s + 3]);
				}
			}
		}

		/// <summary>Blends a colour over a rectangle.</summary>
		static void Blend(ArtImage picture, int x, int y, int width, int height, byte r, byte g, byte b, byte a)
		{
			for (int row = Math.Max(0, y); row < Math.Min(picture.Height, y + height); row++)
				for (int col = Math.Max(0, x); col < Math.Min(picture.Width, x + width); col++)
					Mix(picture, col, row, r, g, b, a);
		}

		/// <summary>Blends one colour over one pixel of an opaque picture.</summary>
		static void Mix(ArtImage picture, int x, int y, byte r, byte g, byte b, byte a)
		{
			if (a == 0)
				return;
			int i = (y * picture.Width + x) * 4;
			double t = a / 255.0;
			picture.Rgba[i] = (byte)Math.Round(picture.Rgba[i] * (1 - t) + r * t);
			picture.Rgba[i + 1] = (byte)Math.Round(picture.Rgba[i + 1] * (1 - t) + g * t);
			picture.Rgba[i + 2] = (byte)Math.Round(picture.Rgba[i + 2] * (1 - t) + b * t);
			picture.Rgba[i + 3] = 255;
		}
	}
}
