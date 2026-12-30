using System;
using System.Collections.Generic;

namespace Lokr.Studio.Art
{
	/// <summary>The scale a unit's frames are written at: how much smaller than drawn each way, the whole step pixel art is thinned by, the size of a written frame, and why.</summary>
	public sealed class ArtScaleChoice
	{
		/// <summary>Written pixels per drawn pixel across (1: as drawn).</summary>
		public double X = 1;
		/// <summary>Written pixels per drawn pixel down (1: as drawn).</summary>
		public double Y = 1;
		/// <summary>For pixel art, the whole step it is thinned by (one pixel of each Step by Step block kept); 0 when scaled by area.</summary>
		public int Step;
		/// <summary>A written frame's width.</summary>
		public int Width;
		/// <summary>A written frame's height.</summary>
		public int Height;
		/// <summary>The tallest written frame once trimmed, as the game trims it (at most).</summary>
		public int Tallest;
		/// <summary>Whether the frames as drawn don't fit the game's one picture, so they were made smaller for it (not only for the detail asked).</summary>
		public bool ToFit;
		/// <summary>Whether even the smallest scale leaves them too big for the game's one picture.</summary>
		public bool Overflows;

		/// <summary>Whether the frames are written as drawn.</summary>
		public bool Full { get { return X == 1 && Y == 1; } }

		/// <summary>The scale as a whole percentage, as notes give it.</summary>
		public int Percent { get { return Math.Max(1, (int)Math.Round(Y * 100)); } }
	}

	/// <summary>Scaling a unit's frames down so the game can pack them (ModFlipbooks packs every distinct frame, trimmed of its empty border, into one picture of at most 4096 a side at full size, and refuses the unit when they don't fit): the scale chosen (the tallest frame no taller than the detail asked for, and every frame then fitting that picture by a measure stricter than the game's packer), and frames scaled by area (each pixel the alpha-weighted average of what it covers) or, for pixel art, by whole steps (one pixel of each block kept, so its pixels stay sharp).</summary>
	public static class ArtScale
	{
		/// <summary>The most pixels a side of the game's one picture per unit has (ModFlipbooks.MostAtlas).</summary>
		public const int MostAtlas = 4096;
		/// <summary>The pixels the game's packer leaves between frames (ModFlipbooks' PackTextures padding).</summary>
		public const int Padding = 2;
		/// <summary>The most of the game's picture the frames, with their padding, may fill: Unity's packer wastes more than a shelf's rows sometimes, so frames are made to fit with room to spare.</summary>
		public const double Fill = 0.8;
		/// <summary>The smallest scale frames are written at.</summary>
		public const double Least = 1.0 / 64;
		/// <summary>How much smaller each try is than the last while looking for a scale that fits.</summary>
		public const double Shrink = 0.97;

		/// <summary>The scale for frames of a box drawn so large whose figures, trimmed, are these rectangles (in the box): no taller than detail (0: as drawn) and fitting the game's one picture; pixel art (sharp) thinned by whole steps.</summary>
		public static ArtScaleChoice Choose(IList<ArtRect> trimmed, int boxWidth, int boxHeight, int detail, bool sharp)
		{
			int tallest = 0;
			foreach (ArtRect r in trimmed)
				if (!r.IsEmpty && r.Height > tallest)
					tallest = r.Height;
			double wanted = detail > 0 && tallest > detail ? (double)detail / tallest : 1;
			ArtScaleChoice c = new ArtScaleChoice { ToFit = !Fits(trimmed, 1, 1) };
			if (sharp)
			{
				int k = Math.Max(1, (int)Math.Ceiling(1 / wanted - 1e-9));
				while (!Fits(trimmed, 1.0 / k, 1.0 / k) && 1.0 / k > Least)
					k++;
				c.Step = k == 1 ? 0 : k;
				c.Width = (boxWidth + k - 1) / k;
				c.Height = (boxHeight + k - 1) / k;
				c.X = c.Y = 1.0 / k;
				c.Overflows = !Fits(trimmed, c.X, c.Y);
			}
			else
			{
				double s = wanted;
				if (!Fits(trimmed, s, s))
				{
					long area = 0;
					foreach (ArtRect r in trimmed)
						if (!r.IsEmpty)
							area += (long)(r.Width + Padding) * (r.Height + Padding);
					s = Math.Min(s, Math.Sqrt(Fill * MostAtlas * MostAtlas / Math.Max(1, area)));
					while (!Fits(trimmed, s, s) && s * Shrink >= Least)
						s *= Shrink;
				}
				if (s >= 1)
				{
					c.Width = boxWidth;
					c.Height = boxHeight;
				}
				else
				{
					c.Width = Math.Max(1, (int)Math.Round(boxWidth * s));
					c.Height = Math.Max(1, (int)Math.Round(boxHeight * s));
					c.X = (double)c.Width / boxWidth;
					c.Y = (double)c.Height / boxHeight;
				}
				c.Overflows = !Fits(trimmed, c.X, c.Y);
			}
			c.Tallest = Math.Min(c.Height, Scaled(tallest, c.Y));
			return c;
		}

		/// <summary>How many pixels a run of so many drawn pixels takes at most once scaled (one more than its share, for the pixel it may straddle).</summary>
		static int Scaled(int pixels, double scale)
		{
			return scale >= 1 ? pixels : (int)Math.Ceiling(pixels * scale - 1e-9) + 1;
		}

		/// <summary>Whether frames trimmed to these rectangles, scaled so, fit the game's one picture: with the packer's padding, no more than Fill of its area, and packed in rows (tallest first) within its sides.</summary>
		public static bool Fits(IList<ArtRect> trimmed, double sx, double sy)
		{
			List<KeyValuePair<int, int>> sizes = new List<KeyValuePair<int, int>>();
			long area = 0;
			foreach (ArtRect r in trimmed)
			{
				if (r.IsEmpty)
					continue;
				int w = Scaled(r.Width, sx) + Padding, h = Scaled(r.Height, sy) + Padding;
				if (w > MostAtlas || h > MostAtlas)
					return false;
				sizes.Add(new KeyValuePair<int, int>(w, h));
				area += (long)w * h;
			}
			if (area > Fill * MostAtlas * MostAtlas)
				return false;
			sizes.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : b.Key.CompareTo(a.Key));
			int x = 0, y = 0, row = 0;
			foreach (KeyValuePair<int, int> s in sizes)
			{
				if (x + s.Key > MostAtlas)
				{
					y += row;
					x = 0;
					row = 0;
				}
				if (y + s.Value > MostAtlas)
					return false;
				x += s.Key;
				row = Math.Max(row, s.Value);
			}
			return true;
		}

		/// <summary>A box of a canvas frame scaled by area to width by height: each pixel the average of the drawn pixels it covers, weighted by how much of each it covers and by their alpha (so edges don't darken); the box's parts off the canvas are transparent.</summary>
		public static ArtImage Area(ArtImage canvas, ArtRect box, int width, int height)
		{
			Span[] cols = Spans(box.Width, width);
			Span[] rows = Spans(box.Height, height);
			float[] across = new float[(long)box.Height * width * 4];
			byte[] p = canvas.Rgba;
			for (int y = 0; y < box.Height; y++)
			{
				int sy = box.Y + y;
				if (sy < 0 || sy >= canvas.Height)
					continue;
				int line = sy * canvas.Width;
				int at = y * width * 4;
				for (int ox = 0; ox < width; ox++, at += 4)
				{
					Span span = cols[ox];
					float r = 0, g = 0, b = 0, a = 0;
					for (int i = 0; i < span.Weights.Length; i++)
					{
						int sx = box.X + span.First + i;
						if (sx < 0 || sx >= canvas.Width)
							continue;
						int q = (line + sx) * 4;
						byte alpha = p[q + 3];
						if (alpha == 0)
							continue;
						float w = span.Weights[i] * alpha;
						r += p[q] * w;
						g += p[q + 1] * w;
						b += p[q + 2] * w;
						a += w;
					}
					across[at] = r;
					across[at + 1] = g;
					across[at + 2] = b;
					across[at + 3] = a;
				}
			}
			ArtImage o = new ArtImage(width, height);
			byte[] d = o.Rgba;
			for (int oy = 0; oy < height; oy++)
			{
				Span span = rows[oy];
				for (int ox = 0; ox < width; ox++)
				{
					float r = 0, g = 0, b = 0, a = 0;
					for (int i = 0; i < span.Weights.Length; i++)
					{
						int at = ((span.First + i) * width + ox) * 4;
						float w = span.Weights[i];
						r += across[at] * w;
						g += across[at + 1] * w;
						b += across[at + 2] * w;
						a += across[at + 3] * w;
					}
					if (a <= 0)
						continue;
					int q = (oy * width + ox) * 4;
					float covered = cols[ox].Total * span.Total;
					int alpha = (int)Math.Round(a / covered);
					if (alpha <= 0)
						continue;
					d[q] = (byte)Math.Min(255, (int)Math.Round(r / a));
					d[q + 1] = (byte)Math.Min(255, (int)Math.Round(g / a));
					d[q + 2] = (byte)Math.Min(255, (int)Math.Round(b / a));
					d[q + 3] = (byte)Math.Min(255, alpha);
				}
			}
			return o;
		}

		/// <summary>A box of a canvas frame thinned by a whole step to width by height, as pixel art wants: each written pixel the drawn pixel in the middle of its step by step block (art drawn that many times bigger comes back pixel for pixel).</summary>
		public static ArtImage Steps(ArtImage canvas, ArtRect box, int step, int width, int height)
		{
			ArtImage o = new ArtImage(width, height);
			for (int oy = 0; oy < height; oy++)
			{
				int sy = box.Y + Math.Min(oy * step + step / 2, box.Height - 1);
				if (sy < 0 || sy >= canvas.Height)
					continue;
				for (int ox = 0; ox < width; ox++)
				{
					int sx = box.X + Math.Min(ox * step + step / 2, box.Width - 1);
					if (sx < 0 || sx >= canvas.Width)
						continue;
					Buffer.BlockCopy(canvas.Rgba, (sy * canvas.Width + sx) * 4, o.Rgba, (oy * width + ox) * 4, 4);
				}
			}
			return o;
		}

		/// <summary>How many pixels out from the visible ones Bleed colours the clear pixels.</summary>
		public const int BleedReach = 8;

		/// <summary>Clean edges (the kit's ImageBleed): colours each fully clear pixel within BleedReach of a visible one, ring by ring outwards, with the average colour of its visible (or already coloured) neighbours, its alpha left at 0 and every visible pixel as it was; so art saved with black or white in its clear pixels draws without a dark or light fringe where the game blends its edges. Changes the picture in place; whether it coloured any.</summary>
		public static bool Bleed(ArtImage img, int reach = BleedReach)
		{
			int width = img.Width, height = img.Height;
			byte[] p = img.Rgba;
			int count = width * height;
			if (count == 0)
				return false;
			bool[] known = new bool[count];
			for (int i = 0; i < count; i++)
				known[i] = p[i * 4 + 3] != 0;
			List<int> edge = new List<int>();
			bool[] queued = new bool[count];
			for (int i = 0; i < count; i++)
			{
				if (known[i])
					continue;
				int x = i % width, y = i / width;
				for (int dy = -1; dy <= 1 && !queued[i]; dy++)
					for (int dx = -1; dx <= 1; dx++)
					{
						int nx = x + dx, ny = y + dy;
						if ((dx != 0 || dy != 0) && nx >= 0 && ny >= 0 && nx < width && ny < height && known[ny * width + nx])
						{
							queued[i] = true;
							edge.Add(i);
							break;
						}
					}
			}
			bool any = false;
			int[] grown = new int[0];
			for (int ring = 0; ring < reach && edge.Count > 0; ring++)
			{
				if (grown.Length < edge.Count * 3)
					grown = new int[edge.Count * 3];
				for (int e = 0; e < edge.Count; e++)
				{
					int i = edge[e], x = i % width, y = i / width;
					int r = 0, g = 0, b = 0, seen = 0;
					for (int dy = -1; dy <= 1; dy++)
						for (int dx = -1; dx <= 1; dx++)
						{
							int nx = x + dx, ny = y + dy;
							if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= width || ny >= height)
								continue;
							int n = ny * width + nx;
							if (!known[n])
								continue;
							r += p[n * 4];
							g += p[n * 4 + 1];
							b += p[n * 4 + 2];
							seen++;
						}
					grown[e * 3] = seen > 0 ? (r + seen / 2) / seen : p[i * 4];
					grown[e * 3 + 1] = seen > 0 ? (g + seen / 2) / seen : p[i * 4 + 1];
					grown[e * 3 + 2] = seen > 0 ? (b + seen / 2) / seen : p[i * 4 + 2];
				}
				List<int> next = new List<int>();
				for (int e = 0; e < edge.Count; e++)
				{
					int i = edge[e];
					any |= p[i * 4] != grown[e * 3] || p[i * 4 + 1] != grown[e * 3 + 1] || p[i * 4 + 2] != grown[e * 3 + 2];
					p[i * 4] = (byte)grown[e * 3];
					p[i * 4 + 1] = (byte)grown[e * 3 + 1];
					p[i * 4 + 2] = (byte)grown[e * 3 + 2];
					known[i] = true;
				}
				foreach (int i in edge)
				{
					int x = i % width, y = i / width;
					for (int dy = -1; dy <= 1; dy++)
						for (int dx = -1; dx <= 1; dx++)
						{
							int nx = x + dx, ny = y + dy;
							if (nx < 0 || ny < 0 || nx >= width || ny >= height)
								continue;
							int n = ny * width + nx;
							if (!known[n] && !queued[n])
							{
								queued[n] = true;
								next.Add(n);
							}
						}
				}
				edge = next;
			}
			return any;
		}

		/// <summary>The drawn pixels one written pixel covers along a side: the first, how much of each, and how much in all.</summary>
		struct Span
		{
			/// <summary>The first drawn pixel covered.</summary>
			public int First;
			/// <summary>How much of each drawn pixel from the first is covered (0 to 1).</summary>
			public float[] Weights;
			/// <summary>The weights' sum.</summary>
			public float Total;
		}

		/// <summary>What each of so many written pixels covers of so many drawn ones along a side.</summary>
		static Span[] Spans(int drawn, int written)
		{
			Span[] spans = new Span[written];
			double per = (double)drawn / written;
			for (int i = 0; i < written; i++)
			{
				double start = i * per, end = Math.Min(drawn, (i + 1) * per);
				int first = (int)Math.Floor(start);
				int last = Math.Min(drawn - 1, (int)Math.Ceiling(end) - 1);
				float[] weights = new float[Math.Max(0, last - first + 1)];
				float total = 0;
				for (int c = first; c <= last; c++)
				{
					float w = (float)(Math.Min(end, c + 1) - Math.Max(start, c));
					weights[c - first] = w;
					total += w;
				}
				spans[i] = new Span { First = first, Weights = weights, Total = total };
			}
			return spans;
		}
	}
}
