using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Lokr.Studio.Art
{
	/// <summary>A colour as red, green and blue from 0 to 1.</summary>
	public struct ArtTint
	{
		public double R;

		public double G;

		public double B;

		/// <summary>A colour of these parts.</summary>
		public ArtTint(double r, double g, double b)
		{
			R = r;
			G = g;
			B = b;
		}

		/// <summary>A colour from six hex digits (rrggbb, a leading # allowed), or null when it isn't one.</summary>
		public static ArtTint? FromHex(string hex)
		{
			string digits = (hex ?? "").Trim().TrimStart('#');
			if (digits.Length != 6 || !int.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value))
			{
				return null;
			}
			return new ArtTint(((value >> 16) & 255) / 255.0, ((value >> 8) & 255) / 255.0, (value & 255) / 255.0);
		}

		/// <summary>Its six hex digits, lower case.</summary>
		public string Hex => ((int)Math.Round(Clamp(R) * 255)).ToString("x2", CultureInfo.InvariantCulture) + ((int)Math.Round(Clamp(G) * 255)).ToString("x2", CultureInfo.InvariantCulture) + ((int)Math.Round(Clamp(B) * 255)).ToString("x2", CultureInfo.InvariantCulture);

		/// <summary>It mixed toward another colour by an amount from 0 (itself) to 1 (the other).</summary>
		public ArtTint Toward(ArtTint other, double amount)
		{
			return new ArtTint(R + (other.R - R) * amount, G + (other.G - G) * amount, B + (other.B - B) * amount);
		}

		private static double Clamp(double v)
		{
			return v < 0 ? 0 : v > 1 ? 1 : v;
		}
	}

	/// <summary>The picture work of a hero's portraits, with no outside library: a picture read from any art file (its first frame), part of it drawn into a size (shrunk smoothly, grown smoothly), backgrounds, the shapes portraits are cut to (rounded box, circle, shield) and a flipbook frame moved to another frame size by its feet.</summary>
	public static class ArtPortraits
	{
		private static readonly Dictionary<string, (long size, long ticks, ArtImage image)> Read = new Dictionary<string, (long, long, ArtImage)>(StringComparer.Ordinal);

		/// <summary>A picture's first frame from its file (a PNG, an Aseprite or Krita file, or a folder of frames: whatever the Art module reads), read again only when the file changed; null with the reason when it can't be read.</summary>
		public static ArtImage Load(string path, out string problem)
		{
			problem = null;
			if (string.IsNullOrEmpty(path) || (!File.Exists(path) && !Directory.Exists(path)))
			{
				problem = "missing";
				return null;
			}
			string full = Path.GetFullPath(path);
			long size = 0, ticks = 0;
			if (File.Exists(full))
			{
				ArtFileTimes.Get(full, out size, out ticks);
			}
			lock (Read)
			{
				if (Read.TryGetValue(full, out (long size, long ticks, ArtImage image) kept) && kept.size == size && kept.ticks == ticks && File.Exists(full))
				{
					return kept.image;
				}
			}
			try
			{
				List<ArtPart> parts = ArtSources.Find(full);
				foreach (ArtPart part in parts)
				{
					List<ArtAnimation> animations = part.Read(new ArtNotes());
					foreach (ArtAnimation animation in animations)
					{
						if (animation.Frames.Count > 0 && animation.Frames[0].Width > 0 && animation.Frames[0].Height > 0)
						{
							ArtImage first = animation.Frames[0];
							lock (Read)
							{
								Read[full] = (size, ticks, first);
							}
							return first;
						}
					}
				}
				problem = "not_art";
				return null;
			}
			catch (Exception exception) when (exception is ArtReadException || exception is IOException || exception is UnauthorizedAccessException || exception is InvalidDataException || exception is FormatException)
			{
				problem = exception.Message;
				return null;
			}
		}

		/// <summary>A PNG file's size from its header, or null when it isn't a PNG.</summary>
		public static (int width, int height)? PngSize(string path)
		{
			try
			{
				using (FileStream stream = File.OpenRead(path))
				{
					byte[] head = new byte[24];
					if (stream.Read(head, 0, 24) < 24 || head[0] != 137 || head[1] != 80 || head[2] != 78 || head[3] != 71)
					{
						return null;
					}
					int width = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
					int height = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
					return (width, height);
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}

		/// <summary>An area of a picture (in its pixels from its top left, any size, partly or wholly outside it) drawn into a picture of this size: each pixel the average of several smooth samples across what it covers, so a big picture shrinks without jagged edges; outside the picture is clear.</summary>
		public static ArtImage Sample(ArtImage source, double x, double y, double width, double height, int toWidth, int toHeight)
		{
			ArtImage made = new ArtImage(Math.Max(1, toWidth), Math.Max(1, toHeight));
			double stepX = width / made.Width;
			double stepY = height / made.Height;
			int samplesX = Math.Max(1, Math.Min(6, (int)Math.Ceiling(stepX)));
			int samplesY = Math.Max(1, Math.Min(6, (int)Math.Ceiling(stepY)));
			double weight = 1.0 / (samplesX * samplesY);
			for (int row = 0; row < made.Height; row++)
			{
				for (int column = 0; column < made.Width; column++)
				{
					double r = 0, g = 0, b = 0, a = 0;
					for (int sy = 0; sy < samplesY; sy++)
					{
						double py = y + (row + (sy + 0.5) / samplesY) * stepY;
						for (int sx = 0; sx < samplesX; sx++)
						{
							double px = x + (column + (sx + 0.5) / samplesX) * stepX;
							Bilinear(source, px, py, ref r, ref g, ref b, ref a, weight);
						}
					}
					Put(made, column, row, r, g, b, a);
				}
			}
			return made;
		}

		/// <summary>A picture of this size filled from one colour at its top to another at its bottom.</summary>
		public static ArtImage Gradient(int width, int height, ArtTint top, ArtTint bottom)
		{
			ArtImage made = new ArtImage(width, height);
			for (int row = 0; row < height; row++)
			{
				ArtTint tint = top.Toward(bottom, height <= 1 ? 0 : row / (double)(height - 1));
				byte r = Byte(tint.R), g = Byte(tint.G), b = Byte(tint.B);
				for (int column = 0; column < width; column++)
				{
					int at = (row * width + column) * 4;
					made.Rgba[at] = r;
					made.Rgba[at + 1] = g;
					made.Rgba[at + 2] = b;
					made.Rgba[at + 3] = 255;
				}
			}
			return made;
		}

		/// <summary>Lays a picture of the same size over another (its clear parts showing what is under).</summary>
		public static void Over(ArtImage under, ArtImage over)
		{
			if (under.Width != over.Width || under.Height != over.Height)
			{
				throw new ArgumentException("pictures laid over each other share a size");
			}
			for (int at = 0; at < under.Rgba.Length; at += 4)
			{
				double sa = over.Rgba[at + 3] / 255.0;
				if (sa <= 0)
				{
					continue;
				}
				double da = under.Rgba[at + 3] / 255.0;
				double oa = sa + da * (1 - sa);
				for (int c = 0; c < 3; c++)
				{
					double value = (over.Rgba[at + c] / 255.0 * sa + under.Rgba[at + c] / 255.0 * da * (1 - sa)) / oa;
					under.Rgba[at + c] = Byte(value);
				}
				under.Rgba[at + 3] = Byte(oa);
			}
		}

		/// <summary>Cuts a picture to a shape: each pixel kept by how much of it the shape covers (inside takes a point from 0 to 1 across, 0 to 1 down), its edge smoothed.</summary>
		public static void Cut(ArtImage image, Func<double, double, bool> inside)
		{
			const int Samples = 4;
			for (int row = 0; row < image.Height; row++)
			{
				for (int column = 0; column < image.Width; column++)
				{
					int covered = 0;
					for (int sy = 0; sy < Samples; sy++)
					{
						for (int sx = 0; sx < Samples; sx++)
						{
							if (inside((column + (sx + 0.5) / Samples) / image.Width, (row + (sy + 0.5) / Samples) / image.Height))
							{
								covered++;
							}
						}
					}
					int at = (row * image.Width + column) * 4 + 3;
					image.Rgba[at] = (byte)(image.Rgba[at] * covered / (Samples * Samples));
				}
			}
		}

		/// <summary>A box with rounded corners (radius as a share of the shorter side), for a picture of this shape.</summary>
		public static Func<double, double, bool> RoundedBox(int width, int height, double radius)
		{
			double r = radius * Math.Min(width, height);
			return (u, v) =>
			{
				double x = u * width, y = v * height;
				double cx = Math.Max(r, Math.Min(width - r, x)), cy = Math.Max(r, Math.Min(height - r, y));
				return (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
			};
		}

		/// <summary>The circle filling a square picture (an ellipse in another).</summary>
		public static bool Circle(double u, double v)
		{
			double x = u - 0.5, y = v - 0.5;
			return x * x + y * y <= 0.25;
		}

		/// <summary>A shield: straight sides from the top to two thirds down, then curving in to a point at the bottom middle, its top corners rounded a little.</summary>
		public static bool Shield(double u, double v)
		{
			const double Margin = 0.06;
			double x = (u - Margin) / (1 - 2 * Margin), y = (v - Margin) / (1 - 2 * Margin);
			if (x < 0 || x > 1 || y < 0 || y > 1)
			{
				return false;
			}
			if (y < 0.08)
			{
				double cx = Math.Max(0.08, Math.Min(0.92, x));
				return (x - cx) * (x - cx) + (y - 0.08) * (y - 0.08) <= 0.0064;
			}
			if (y <= 0.62)
			{
				return true;
			}
			double t = (y - 0.62) / 0.38;
			double half = 0.5 * Math.Sqrt(Math.Max(0, 1 - t * t));
			return Math.Abs(x - 0.5) <= half;
		}

		/// <summary>An outline of a shape drawn over a picture: the pixels inside the shape but not inside it shrunk by width pixels, in a colour.</summary>
		public static void Outline(ArtImage image, Func<double, double, bool> inside, double width, ArtTint tint)
		{
			double du = width / image.Width, dv = width / image.Height;
			ArtImage ring = new ArtImage(image.Width, image.Height);
			byte r = Byte(tint.R), g = Byte(tint.G), b = Byte(tint.B);
			for (int at = 0; at < ring.Rgba.Length; at += 4)
			{
				ring.Rgba[at] = r;
				ring.Rgba[at + 1] = g;
				ring.Rgba[at + 2] = b;
				ring.Rgba[at + 3] = 255;
			}
			Cut(ring, (u, v) => inside(u, v) && !(inside(u - du, v) && inside(u + du, v) && inside(u, v - dv) && inside(u, v + dv)));
			Over(image, ring);
		}

		/// <summary>A flipbook frame moved into a frame of another size so its feet (its pivot, in pixels from the left and from the bottom) stay over the new frame's feet; what falls outside is cut off.</summary>
		public static ArtImage Recut(ArtImage frame, double pivotX, double pivotY, int width, int height, double toPivotX, double toPivotY)
		{
			ArtImage made = new ArtImage(width, height);
			int dx = (int)Math.Round(toPivotX - pivotX);
			int dy = (int)Math.Round((height - toPivotY) - (frame.Height - pivotY));
			for (int row = 0; row < height; row++)
			{
				int from = row - dy;
				if (from < 0 || from >= frame.Height)
				{
					continue;
				}
				for (int column = 0; column < width; column++)
				{
					int fromColumn = column - dx;
					if (fromColumn < 0 || fromColumn >= frame.Width)
					{
						continue;
					}
					Buffer.BlockCopy(frame.Rgba, (from * frame.Width + fromColumn) * 4, made.Rgba, (row * width + column) * 4, 4);
				}
			}
			return made;
		}

		/// <summary>Whether a picture shows anything (any pixel not wholly clear).</summary>
		public static bool Shows(ArtImage image)
		{
			for (int at = 3; at < image.Rgba.Length; at += 4)
			{
				if (image.Rgba[at] > 0)
				{
					return true;
				}
			}
			return false;
		}

		private static void Bilinear(ArtImage source, double x, double y, ref double r, ref double g, ref double b, ref double a, double weight)
		{
			double fx = x - 0.5, fy = y - 0.5;
			int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
			double tx = fx - x0, ty = fy - y0;
			for (int j = 0; j < 2; j++)
			{
				for (int i = 0; i < 2; i++)
				{
					double w = (i == 0 ? 1 - tx : tx) * (j == 0 ? 1 - ty : ty) * weight;
					int px = x0 + i, py = y0 + j;
					if (w <= 0 || px < 0 || py < 0 || px >= source.Width || py >= source.Height)
					{
						continue;
					}
					int at = (py * source.Width + px) * 4;
					double alpha = source.Rgba[at + 3] / 255.0;
					r += source.Rgba[at] / 255.0 * alpha * w;
					g += source.Rgba[at + 1] / 255.0 * alpha * w;
					b += source.Rgba[at + 2] / 255.0 * alpha * w;
					a += alpha * w;
				}
			}
		}

		private static void Put(ArtImage image, int column, int row, double r, double g, double b, double a)
		{
			int at = (row * image.Width + column) * 4;
			if (a <= 1e-6)
			{
				return;
			}
			image.Rgba[at] = Byte(r / a);
			image.Rgba[at + 1] = Byte(g / a);
			image.Rgba[at + 2] = Byte(b / a);
			image.Rgba[at + 3] = Byte(a);
		}

		private static byte Byte(double value)
		{
			return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(value * 255)));
		}
	}
}
