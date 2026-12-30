using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Lokr.Studio.Art.Repaint
{
	/// <summary>One game part in a paint file: its layer (named after the part), the game picture's size, where the picture sits on the canvas, whether the Stand pose draws it, and its layer's pixels as written (a fingerprint, so a layer left as it was is known and stays the game's).</summary>
	public sealed class RepaintPart
	{
		/// <summary>The game part's name, also its layer's.</summary>
		public string Name = "";
		/// <summary>The game picture's width in its pixels (the part's rectangle on the game's atlas).</summary>
		public int Width;
		/// <summary>The game picture's height in its pixels.</summary>
		public int Height;
		/// <summary>Where a point of the part's picture (its pixels from its top left) lands on the canvas: x = Map[0] * px + Map[2] * py + Map[4], y = Map[1] * px + Map[3] * py + Map[5].</summary>
		public double[] Map = { 1, 0, 0, 1, 0, 0 };
		/// <summary>Whether the Stand pose draws it (else it is laid out below the figure, upright).</summary>
		public bool InStand;
		/// <summary>The layer's pixels as written (RepaintMath.Fingerprint).</summary>
		public string Written = "";
	}

	/// <summary>The paint file's layout, kept beside it (its name with .layout.json, in the mod's source folder like the file): the game rig repainted, the mod rig written, the canvas, and each part's place on it. Reading the paint file back needs only it and the file; the game's art is read once, when the file is made.</summary>
	public sealed class RepaintLayout
	{
		/// <summary>The ending of a layout file's name: the paint file's name without its extension, then this.</summary>
		public const string Ending = ".layout.json";

		/// <summary>The game rig repainted (a unit's MetaExo).</summary>
		public string Rig = "";
		/// <summary>The game unit whose view the body is drawn in (Model), as the workbench picked it.</summary>
		public string Model = "";
		/// <summary>The mod rig the repaint is written as (its folder in the mod's assets/units).</summary>
		public string Unit = "";
		/// <summary>The canvas width in pixels.</summary>
		public int Width;
		/// <summary>The canvas height in pixels.</summary>
		public int Height;
		/// <summary>The canvas's pixels a game unit (the rig's own scale).</summary>
		public double PixelsPerUnit;
		/// <summary>The parts, in the order their layers are drawn (Stand's draw order, then those it doesn't draw).</summary>
		public readonly List<RepaintPart> Parts = new List<RepaintPart>();

		/// <summary>The layout file of a paint file.</summary>
		public static string PathFor(string paintFile)
		{
			string full = Path.GetFullPath(paintFile);
			return Path.Combine(Path.GetDirectoryName(full), Path.GetFileNameWithoutExtension(full) + Ending);
		}

		/// <summary>A part by name, or null.</summary>
		public RepaintPart Part(string name)
		{
			return Parts.Find(p => p.Name == name);
		}

		/// <summary>The layout as JSON.</summary>
		public string Write()
		{
			ArtJsonObject o = new ArtJsonObject();
			o.Set("rig", Rig);
			o.Set("model", Model);
			o.Set("unit", Unit);
			o.Set("canvas", new List<object> { (double)Width, (double)Height });
			o.Set("pixelsPerUnit", Math.Round(PixelsPerUnit, 4));
			List<object> parts = new List<object>();
			foreach (RepaintPart p in Parts)
			{
				ArtJsonObject j = new ArtJsonObject();
				j.Set("name", p.Name);
				j.Set("size", new List<object> { (double)p.Width, (double)p.Height });
				List<object> map = new List<object>();
				foreach (double v in p.Map)
					map.Add(Math.Round(v, 6));
				j.Set("map", map);
				j.Set("inStand", p.InStand);
				j.Set("written", p.Written);
				parts.Add(j);
			}
			o.Set("parts", parts);
			return ArtJson.Write(o);
		}

		/// <summary>Saves the layout beside a paint file.</summary>
		public void Save(string paintFile)
		{
			File.WriteAllText(PathFor(paintFile), Write());
		}

		/// <summary>Reads a layout from JSON; throws FormatException when it isn't one.</summary>
		public static RepaintLayout Parse(string text)
		{
			ArtJsonObject o = ArtJson.Parse(text) as ArtJsonObject;
			if (o == null)
				throw new FormatException("not a JSON object");
			RepaintLayout layout = new RepaintLayout
			{
				Rig = o.Get("rig") as string ?? "",
				Model = o.Get("model") as string ?? "",
				Unit = o.Get("unit") as string ?? "",
				PixelsPerUnit = Number(o.Get("pixelsPerUnit"), 100)
			};
			List<object> canvas = o.Get("canvas") as List<object>;
			if (canvas == null || canvas.Count != 2)
				throw new FormatException("no canvas size");
			layout.Width = (int)Number(canvas[0], 0);
			layout.Height = (int)Number(canvas[1], 0);
			if (layout.Rig.Length == 0 || layout.Unit.Length == 0 || layout.Width < 1 || layout.Height < 1)
				throw new FormatException("no rig, unit or canvas");
			List<object> parts = o.Get("parts") as List<object> ?? new List<object>();
			foreach (object item in parts)
			{
				ArtJsonObject j = item as ArtJsonObject;
				List<object> size = j?.Get("size") as List<object>;
				List<object> map = j?.Get("map") as List<object>;
				if (j == null || size == null || size.Count != 2 || map == null || map.Count != 6)
					throw new FormatException("a part without its size or place");
				RepaintPart p = new RepaintPart
				{
					Name = j.Get("name") as string ?? "",
					Width = (int)Number(size[0], 0),
					Height = (int)Number(size[1], 0),
					InStand = j.Get("inStand") is bool b && b,
					Written = j.Get("written") as string ?? ""
				};
				for (int i = 0; i < 6; i++)
					p.Map[i] = Number(map[i], 0);
				if (p.Name.Length == 0 || p.Width < 1 || p.Height < 1)
					throw new FormatException("a part without a name or size");
				layout.Parts.Add(p);
			}
			return layout;
		}

		/// <summary>Reads the layout beside a paint file; throws FormatException or IOException when it is missing or broken.</summary>
		public static RepaintLayout Load(string paintFile)
		{
			return Parse(File.ReadAllText(PathFor(paintFile)));
		}

		/// <summary>A JSON number (or numeric text), or a fallback.</summary>
		static double Number(object v, double fallback)
		{
			return v is double d ? d : v is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double p) ? p : fallback;
		}
	}

	/// <summary>The drawing a repaint needs: a part's picture placed on the canvas by its map (and taken back off it), sampled exactly when the map moves whole pixels (turned by quarter turns or mirrored at most), else bilinearly on premultiplied colour; and a layer's fingerprint.</summary>
	public static class RepaintMath
	{
		/// <summary>How near a map's numbers must be to a quarter turn or mirror of whole pixels to be made one (so a part standing straight is copied pixel for pixel).</summary>
		public const double SnapWithin = 0.03;

		/// <summary>A map made exact when it is nearly a whole-pixel move (each of its first four numbers near -1, 0 or 1, one per row and column, and the move rounded); otherwise as it is.</summary>
		public static double[] Snap(double[] map)
		{
			double[] m = (double[])map.Clone();
			double[] lin = { m[0], m[1], m[2], m[3] };
			double[] near = new double[4];
			for (int i = 0; i < 4; i++)
			{
				near[i] = Math.Round(lin[i]);
				if (Math.Abs(lin[i] - near[i]) > SnapWithin || Math.Abs(near[i]) > 1)
					return m;
			}
			bool straight = Math.Abs(near[0]) == 1 && Math.Abs(near[3]) == 1 && near[1] == 0 && near[2] == 0;
			bool turned = Math.Abs(near[1]) == 1 && Math.Abs(near[2]) == 1 && near[0] == 0 && near[3] == 0;
			if (!straight && !turned)
				return m;
			for (int i = 0; i < 4; i++)
				m[i] = near[i];
			m[4] = Math.Round(m[4]);
			m[5] = Math.Round(m[5]);
			return m;
		}

		/// <summary>The inverse of a map (canvas to picture); throws ArgumentException for one that flattens.</summary>
		public static double[] Invert(double[] m)
		{
			double det = m[0] * m[3] - m[1] * m[2];
			if (Math.Abs(det) < 1e-12)
				throw new ArgumentException("the map flattens the picture");
			double a = m[3] / det, b = -m[1] / det, c = -m[2] / det, d = m[0] / det;
			return new[] { a, b, c, d, -(a * m[4] + c * m[5]), -(b * m[4] + d * m[5]) };
		}

		/// <summary>Where a point goes by a map.</summary>
		public static void Apply(double[] m, double x, double y, out double ox, out double oy)
		{
			ox = m[0] * x + m[2] * y + m[4];
			oy = m[1] * x + m[3] * y + m[5];
		}

		/// <summary>The pixels a rectangle covers after a map (whole pixels, rounded outward).</summary>
		public static ArtRect Bounds(double[] m, double x, double y, double width, double height)
		{
			double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
			foreach (double[] p in new[] { new[] { x, y }, new[] { x + width, y }, new[] { x, y + height }, new[] { x + width, y + height } })
			{
				Apply(m, p[0], p[1], out double ox, out double oy);
				x0 = Math.Min(x0, ox);
				y0 = Math.Min(y0, oy);
				x1 = Math.Max(x1, ox);
				y1 = Math.Max(y1, oy);
			}
			int ix = (int)Math.Floor(x0 + 1e-6), iy = (int)Math.Floor(y0 + 1e-6);
			return new ArtRect(ix, iy, (int)Math.Ceiling(x1 - 1e-6) - ix, (int)Math.Ceiling(y1 - 1e-6) - iy);
		}

		/// <summary>Draws a picture onto a canvas by a map (picture to canvas), over what the canvas holds (Normal blending); returns the canvas pixels it covered.</summary>
		public static ArtRect Place(ArtImage picture, double[] map, ArtImage canvas, float opacity = 1f)
		{
			ArtRect box = Bounds(map, 0, 0, picture.Width, picture.Height).Intersect(new ArtRect(0, 0, canvas.Width, canvas.Height));
			double[] inv = Invert(map);
			byte[] o = canvas.Rgba;
			for (int y = box.Y; y < box.Y + box.Height; y++)
			{
				for (int x = box.X; x < box.X + box.Width; x++)
				{
					Apply(inv, x + 0.5, y + 0.5, out double px, out double py);
					Sample(picture, px - 0.5, py - 0.5, out double r, out double g, out double b, out double a);
					a *= opacity;
					if (a <= 0)
						continue;
					int i = (y * canvas.Width + x) * 4;
					double da = o[i + 3] / 255.0;
					double outA = a + da * (1 - a);
					if (outA <= 0)
						continue;
					o[i] = Channel((r * a + o[i] * da * (1 - a)) / outA);
					o[i + 1] = Channel((g * a + o[i + 1] * da * (1 - a)) / outA);
					o[i + 2] = Channel((b * a + o[i + 2] * da * (1 - a)) / outA);
					o[i + 3] = Channel(outA * 255.0);
				}
			}
			return box;
		}

		/// <summary>The part's picture over a rectangle of the part (in the game picture's pixels from its top left, reaching past it when painted past it), taken from a canvas-sized layer by a map (picture to canvas).</summary>
		public static ArtImage Take(ArtImage layer, double[] map, ArtRect rect)
		{
			ArtImage o = new ArtImage(Math.Max(1, rect.Width), Math.Max(1, rect.Height));
			for (int y = 0; y < o.Height; y++)
			{
				for (int x = 0; x < o.Width; x++)
				{
					Apply(map, rect.X + x + 0.5, rect.Y + y + 0.5, out double cx, out double cy);
					Sample(layer, cx - 0.5, cy - 0.5, out double r, out double g, out double b, out double a);
					int i = (y * o.Width + x) * 4;
					o.Rgba[i + 3] = Channel(a * 255.0);
					if (o.Rgba[i + 3] == 0)
						continue;
					o.Rgba[i] = Channel(r);
					o.Rgba[i + 1] = Channel(g);
					o.Rgba[i + 2] = Channel(b);
				}
			}
			return o;
		}

		/// <summary>The part's own rectangle a layer's painted pixels need (the game picture's, grown to hold every painted pixel the map brings back), in the game picture's pixels from its top left.</summary>
		public static ArtRect PartRect(ArtImage layer, double[] map, int width, int height)
		{
			ArtRect game = new ArtRect(0, 0, width, height);
			ArtRect painted = layer.OpaqueBounds();
			if (painted.IsEmpty)
				return game;
			ArtRect back = Bounds(Invert(map), painted.X, painted.Y, painted.Width, painted.Height);
			return game.Union(back);
		}

		/// <summary>A layer's fingerprint: its painted box and pixels (a fully transparent pixel counting the same whatever its colour), as an FNV-1a hash, so two savings of the same picture match.</summary>
		public static string Fingerprint(ArtImage layer)
		{
			ArtRect box = layer.OpaqueBounds();
			ulong h = 14695981039346656037UL;
			Mix(ref h, box.X);
			Mix(ref h, box.Y);
			Mix(ref h, box.Width);
			Mix(ref h, box.Height);
			for (int y = box.Y; y < box.Y + box.Height; y++)
			{
				for (int x = box.X; x < box.X + box.Width; x++)
				{
					int i = (y * layer.Width + x) * 4;
					bool clear = layer.Rgba[i + 3] == 0;
					for (int c = 0; c < 4; c++)
					{
						h ^= clear ? (byte)0 : layer.Rgba[i + c];
						h *= 1099511628211UL;
					}
				}
			}
			return h.ToString("x16", CultureInfo.InvariantCulture);
		}

		/// <summary>A picture's colour at a point between its pixel centres (pixel x at x), interpolated on premultiplied colour, transparent outside it; channels 0 to 255, alpha 0 to 1.</summary>
		static void Sample(ArtImage p, double x, double y, out double r, out double g, out double b, out double a)
		{
			int x0 = (int)Math.Floor(x + 1e-9), y0 = (int)Math.Floor(y + 1e-9);
			double fx = x - x0, fy = y - y0;
			if (fx < 1e-9)
				fx = 0;
			if (fy < 1e-9)
				fy = 0;
			double pr = 0, pg = 0, pb = 0, pa = 0;
			for (int k = 0; k < 4; k++)
			{
				int sx = x0 + (k & 1), sy = y0 + (k >> 1);
				double w = ((k & 1) == 1 ? fx : 1 - fx) * ((k >> 1) == 1 ? fy : 1 - fy);
				if (w <= 0 || sx < 0 || sy < 0 || sx >= p.Width || sy >= p.Height)
					continue;
				int i = (sy * p.Width + sx) * 4;
				double al = p.Rgba[i + 3] / 255.0 * w;
				pr += p.Rgba[i] * al;
				pg += p.Rgba[i + 1] * al;
				pb += p.Rgba[i + 2] * al;
				pa += al;
			}
			a = pa;
			r = pa > 0 ? pr / pa : 0;
			g = pa > 0 ? pg / pa : 0;
			b = pa > 0 ? pb / pa : 0;
		}

		/// <summary>A channel from 0 to 255, rounded and clamped.</summary>
		static byte Channel(double v)
		{
			return (byte)Math.Max(0, Math.Min(255, Math.Round(v)));
		}

		/// <summary>Mixes a number's four bytes into an FNV-1a hash.</summary>
		static void Mix(ref ulong h, int v)
		{
			for (int s = 0; s < 32; s += 8)
			{
				h ^= (byte)(v >> s);
				h *= 1099511628211UL;
			}
		}
	}
}
