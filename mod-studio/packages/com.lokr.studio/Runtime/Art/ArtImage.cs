using System;

namespace Lokr.Studio.Art
{
	/// <summary>A plain RGBA8 picture, straight (not premultiplied) alpha, rows top to bottom.</summary>
	public sealed class ArtImage
	{
		/// <summary>Width in pixels.</summary>
		public readonly int Width;
		/// <summary>Height in pixels.</summary>
		public readonly int Height;
		/// <summary>Width * Height * 4 bytes, red, green, blue, alpha.</summary>
		public readonly byte[] Rgba;

		/// <summary>Makes a transparent picture.</summary>
		public ArtImage(int width, int height)
		{
			Width = width;
			Height = height;
			Rgba = new byte[(long)width * height * 4 > int.MaxValue ? 0 : width * height * 4];
		}

		/// <summary>Wraps existing pixels.</summary>
		public ArtImage(int width, int height, byte[] rgba)
		{
			Width = width;
			Height = height;
			Rgba = rgba;
		}

		/// <summary>The box holding every pixel with alpha above zero, or an empty rectangle.</summary>
		public ArtRect OpaqueBounds()
		{
			int x0 = Width, y0 = Height, x1 = -1, y1 = -1;
			for (int y = 0; y < Height; y++)
			{
				int row = y * Width * 4;
				for (int x = 0; x < Width; x++)
				{
					if (Rgba[row + x * 4 + 3] == 0)
						continue;
					if (x < x0) x0 = x;
					if (x > x1) x1 = x;
					if (y < y0) y0 = y;
					y1 = y;
				}
			}
			return x1 < 0 ? new ArtRect(0, 0, 0, 0) : new ArtRect(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
		}

		/// <summary>A copy of one rectangle of it (parts outside it are transparent).</summary>
		public ArtImage Crop(ArtRect r)
		{
			ArtImage o = new ArtImage(r.Width, r.Height);
			ArtRect inside = r.Intersect(new ArtRect(0, 0, Width, Height));
			for (int y = inside.Y; y < inside.Y + inside.Height; y++)
				Buffer.BlockCopy(Rgba, (y * Width + inside.X) * 4, o.Rgba, ((y - r.Y) * r.Width + inside.X - r.X) * 4, inside.Width * 4);
			return o;
		}

		/// <summary>True when both have the same size and bytes.</summary>
		public bool SameAs(ArtImage o)
		{
			if (o == null || o.Width != Width || o.Height != Height)
				return false;
			for (int i = 0; i < Rgba.Length; i++)
				if (Rgba[i] != o.Rgba[i])
					return false;
			return true;
		}
	}

	/// <summary>An integer rectangle.</summary>
	public struct ArtRect
	{
		/// <summary>Left edge.</summary>
		public int X;
		/// <summary>Top edge.</summary>
		public int Y;
		/// <summary>Width.</summary>
		public int Width;
		/// <summary>Height.</summary>
		public int Height;

		/// <summary>Makes a rectangle.</summary>
		public ArtRect(int x, int y, int width, int height) { X = x; Y = y; Width = width; Height = height; }

		/// <summary>True when it holds no pixels.</summary>
		public bool IsEmpty { get { return Width <= 0 || Height <= 0; } }

		/// <summary>The smallest rectangle holding both (an empty one is ignored).</summary>
		public ArtRect Union(ArtRect o)
		{
			if (IsEmpty)
				return o;
			if (o.IsEmpty)
				return this;
			int x0 = Math.Min(X, o.X), y0 = Math.Min(Y, o.Y);
			int x1 = Math.Max(X + Width, o.X + o.Width), y1 = Math.Max(Y + Height, o.Y + o.Height);
			return new ArtRect(x0, y0, x1 - x0, y1 - y0);
		}

		/// <summary>The overlap of both, possibly empty.</summary>
		public ArtRect Intersect(ArtRect o)
		{
			int x0 = Math.Max(X, o.X), y0 = Math.Max(Y, o.Y);
			int x1 = Math.Min(X + Width, o.X + o.Width), y1 = Math.Min(Y + Height, o.Y + o.Height);
			return new ArtRect(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0));
		}

		/// <summary>Readable form.</summary>
		public override string ToString() { return X + "," + Y + " " + Width + "x" + Height; }
	}
}
