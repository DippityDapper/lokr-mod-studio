using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;

namespace Lokr.Studio.Art.Krita
{
	/// <summary>One decoded tile of a layer: its top-left in the layer's own coordinates and its pixels as straight RGBA8.</summary>
	public sealed class KraTile
	{
		/// <summary>Left edge in the layer's coordinates (before the layer's offset).</summary>
		public int X;
		/// <summary>Top edge in the layer's coordinates (before the layer's offset).</summary>
		public int Y;
		/// <summary>TileWidth x TileHeight pixels, RGBA8, rows top to bottom.</summary>
		public byte[] Rgba;
	}

	/// <summary>A layer's pixels as Krita stores them, decoded: tiles over a default pixel that fills everything else.</summary>
	public sealed class KraPaintDevice
	{
		/// <summary>Width of every tile in pixels (64 in every Krita file seen).</summary>
		public int TileWidth = 64;
		/// <summary>Height of every tile in pixels.</summary>
		public int TileHeight = 64;
		/// <summary>The pixel everywhere no tile covers, RGBA8 (usually transparent; a filled background is opaque).</summary>
		public byte[] DefaultPixel = new byte[4];
		/// <summary>The stored tiles.</summary>
		public readonly List<KraTile> Tiles = new List<KraTile>();
		/// <summary>What converting or reading the pixels met (converted approximately, left out), as notes about no file or layer yet.</summary>
		public readonly List<ArtNote> Problems = new List<ArtNote>();

		/// <summary>True when the default pixel is not fully transparent, so the layer covers the whole canvas.</summary>
		public bool HasOpaqueDefault { get { return DefaultPixel[3] != 0; } }

		/// <summary>The bounding box of the stored tiles in layer coordinates, or an empty rectangle when there are none.</summary>
		public ArtRect TileBounds
		{
			get
			{
				if (Tiles.Count == 0)
					return new ArtRect(0, 0, 0, 0);
				int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
				foreach (KraTile t in Tiles)
				{
					x0 = Math.Min(x0, t.X);
					y0 = Math.Min(y0, t.Y);
					x1 = Math.Max(x1, t.X + TileWidth);
					y1 = Math.Max(y1, t.Y + TileHeight);
				}
				return new ArtRect(x0, y0, x1 - x0, y1 - y0);
			}
		}
	}

	/// <summary>The pixel formats a layer's colour space can have, as far as the reader converts them.</summary>
	public enum KraPixelFormat
	{
		/// <summary>8-bit RGBA, stored blue, green, red, alpha: read exactly.</summary>
		Bgra8,
		/// <summary>16-bit integer RGBA, stored blue, green, red, alpha: rounded to 8 bits.</summary>
		Bgra16,
		/// <summary>16-bit float RGBA, stored red, green, blue, alpha: clamped to 8 bits.</summary>
		RgbaF16,
		/// <summary>32-bit float RGBA, stored red, green, blue, alpha: clamped to 8 bits.</summary>
		RgbaF32,
		/// <summary>8-bit grey and alpha.</summary>
		GrayA8,
		/// <summary>16-bit grey and alpha: rounded to 8 bits.</summary>
		GrayA16,
		/// <summary>One byte per pixel, a mask's or selection's coverage: read into the alpha channel.</summary>
		Alpha8,
		/// <summary>A colour space the reader can't convert (CMYK, Lab, XYZ, YCbCr, ...).</summary>
		Unsupported
	}

	/// <summary>Reads Krita's tiled pixel files (VERSION 2: a text header, then per tile "x,y,LZF,size" and its bytes).</summary>
	public static class KraTileReader
	{
		/// <summary>Tile bytes start with this flag when they are LZF-compressed (and stored one byte plane after another).</summary>
		const byte CompressedFlag = 1;

		/// <summary>The pixel format a maindoc.xml colour space name means.</summary>
		public static KraPixelFormat FormatOf(string colorSpace)
		{
			switch (colorSpace ?? "RGBA")
			{
				case "RGBA": return KraPixelFormat.Bgra8;
				case "RGBA16": return KraPixelFormat.Bgra16;
				case "RGBAF16": return KraPixelFormat.RgbaF16;
				case "RGBAF32": return KraPixelFormat.RgbaF32;
				case "GRAYA": return KraPixelFormat.GrayA8;
				case "GRAYA16": return KraPixelFormat.GrayA16;
				case "ALPHA": return KraPixelFormat.Alpha8;
				default: return KraPixelFormat.Unsupported;
			}
		}

		/// <summary>Decodes a tile file and its default pixel (null for transparent) into straight sRGB RGBA8 tiles (linear-light colour encoded as sRGB when linear is set), decompressing tiles in parallel when asked.</summary>
		public static KraPaintDevice Read(byte[] data, byte[] defaultPixel, string colorSpace, bool linear, bool parallel)
		{
			KraPaintDevice dev = new KraPaintDevice();
			KraPixelFormat format = FormatOf(colorSpace);
			if (format == KraPixelFormat.Unsupported)
			{
				dev.Problems.Add(new ArtNote(ArtCode.KritaColorSpaceUnreadable, "", "", "space", colorSpace));
				return dev;
			}
			if (format != KraPixelFormat.Bgra8 && format != KraPixelFormat.Alpha8)
				dev.Problems.Add(new ArtNote(ArtCode.KritaColorConverted, "", "", "space", colorSpace));
			if (linear)
				dev.Problems.Add(new ArtNote(ArtCode.KritaLinearConverted, "", ""));
			if (defaultPixel != null)
				dev.DefaultPixel = ConvertPixel(defaultPixel, 0, format, linear);
			if (data == null || data.Length == 0)
				return dev;

			int pos = 0;
			int version = 0, pixelSize = 4, count = 0;
			while (pos < data.Length)
			{
				string line = ReadLine(data, ref pos);
				if (line == null)
					break;
				int space = line.IndexOf(' ');
				string key = space < 0 ? line : line.Substring(0, space);
				string value = space < 0 ? "" : line.Substring(space + 1).Trim();
				if (key == "VERSION") version = ParseInt(value);
				else if (key == "TILEWIDTH") dev.TileWidth = ParseInt(value);
				else if (key == "TILEHEIGHT") dev.TileHeight = ParseInt(value);
				else if (key == "PIXELSIZE") pixelSize = ParseInt(value);
				else if (key == "DATA") { count = ParseInt(value); break; }
			}
			if (version != 2)
			{
				dev.Problems.Add(new ArtNote(ArtCode.KritaTileVersion, "", "", "version", version));
				return dev;
			}
			if (pixelSize != PixelSizeOf(format))
			{
				dev.Problems.Add(new ArtNote(ArtCode.KritaPixelSize, "", "", "size", pixelSize, "expected", PixelSizeOf(format), "space", colorSpace));
				return dev;
			}

			int[] tx = new int[count], ty = new int[count], offs = new int[count], sizes = new int[count];
			int found = 0;
			for (int i = 0; i < count && pos < data.Length; i++)
			{
				string header = ReadLine(data, ref pos);
				if (header == null)
					break;
				string[] parts = header.Split(',');
				if (parts.Length < 4)
					break;
				tx[found] = ParseInt(parts[0]);
				ty[found] = ParseInt(parts[1]);
				sizes[found] = ParseInt(parts[3]);
				offs[found] = pos;
				if (parts[2] != "LZF" || pos + sizes[found] > data.Length)
					break;
				pos += sizes[found];
				found++;
			}
			if (found < count)
				dev.Problems.Add(new ArtNote(ArtCode.KritaTilesMissing, "", "", "found", found, "count", count));

			KraTile[] tiles = new KraTile[found];
			int tileBytes = dev.TileWidth * dev.TileHeight * pixelSize;
			int pixels = dev.TileWidth * dev.TileHeight;
			int bad = 0;
			Action<int> decode = i =>
			{
				byte[] raw = new byte[tileBytes];
				int off = offs[i], size = sizes[i];
				bool ok;
				if (size > 0 && data[off] == CompressedFlag)
				{
					byte[] planar = new byte[tileBytes];
					int n = KraLzf.Decompress(data, off + 1, size - 1, planar, 0, tileBytes);
					ok = n == tileBytes;
					if (ok)
					{
						for (int c = 0; c < pixelSize; c++)
						{
							int src = c * pixels;
							int dst = c;
							for (int p = 0; p < pixels; p++, dst += pixelSize)
								raw[dst] = planar[src + p];
						}
					}
				}
				else
				{
					ok = size - 1 >= tileBytes;
					if (ok)
						Buffer.BlockCopy(data, off + 1, raw, 0, tileBytes);
				}
				if (!ok)
				{
					System.Threading.Interlocked.Increment(ref bad);
					return;
				}
				tiles[i] = new KraTile { X = tx[i], Y = ty[i], Rgba = format == KraPixelFormat.Bgra8 && !linear ? SwapBgra(raw) : ConvertTile(raw, pixels, format, linear) };
			};
			if (parallel && found > 8)
				Parallel.For(0, found, decode);
			else
				for (int i = 0; i < found; i++)
					decode(i);
			foreach (KraTile t in tiles)
				if (t != null)
					dev.Tiles.Add(t);
			if (bad > 0)
				dev.Problems.Add(new ArtNote(ArtCode.KritaTilesDamaged, "", "", "count", bad));
			return dev;
		}

		/// <summary>Bytes per pixel of a format.</summary>
		public static int PixelSizeOf(KraPixelFormat format)
		{
			switch (format)
			{
				case KraPixelFormat.Bgra8: return 4;
				case KraPixelFormat.Bgra16: return 8;
				case KraPixelFormat.RgbaF16: return 8;
				case KraPixelFormat.RgbaF32: return 16;
				case KraPixelFormat.GrayA8: return 2;
				case KraPixelFormat.GrayA16: return 4;
				case KraPixelFormat.Alpha8: return 1;
				default: return 0;
			}
		}

		/// <summary>Swaps BGRA8 into RGBA8 in place and returns the same array.</summary>
		static byte[] SwapBgra(byte[] p)
		{
			for (int i = 0; i < p.Length; i += 4)
			{
				byte b = p[i];
				p[i] = p[i + 2];
				p[i + 2] = b;
			}
			return p;
		}

		/// <summary>Converts a whole tile of another format (or linear-light colour) into sRGB RGBA8.</summary>
		static byte[] ConvertTile(byte[] raw, int pixels, KraPixelFormat format, bool linear)
		{
			byte[] o = new byte[pixels * 4];
			int size = PixelSizeOf(format);
			for (int p = 0; p < pixels; p++)
			{
				byte[] px = ConvertPixel(raw, p * size, format, linear);
				Buffer.BlockCopy(px, 0, o, p * 4, 4);
			}
			return o;
		}

		/// <summary>Converts one stored pixel at offset into sRGB RGBA8 (encoding linear-light colour as sRGB when linear is set).</summary>
		public static byte[] ConvertPixel(byte[] raw, int at, KraPixelFormat format, bool linear)
		{
			byte[] o = new byte[4];
			if (raw == null || at + PixelSizeOf(format) > raw.Length)
				return o;
			switch (format)
			{
				case KraPixelFormat.Bgra8:
					o[0] = C8(raw[at + 2], linear); o[1] = C8(raw[at + 1], linear); o[2] = C8(raw[at], linear); o[3] = raw[at + 3];
					break;
				case KraPixelFormat.Bgra16:
					o[0] = C16(raw, at + 4, linear); o[1] = C16(raw, at + 2, linear); o[2] = C16(raw, at, linear); o[3] = C16(raw, at + 6, false);
					break;
				case KraPixelFormat.RgbaF16:
					for (int c = 0; c < 4; c++) o[c] = CF(HalfToFloat((ushort)(raw[at + c * 2] | raw[at + c * 2 + 1] << 8)), linear && c < 3);
					break;
				case KraPixelFormat.RgbaF32:
					for (int c = 0; c < 4; c++) o[c] = CF(BitConverter.ToSingle(raw, at + c * 4), linear && c < 3);
					break;
				case KraPixelFormat.GrayA8:
					o[0] = o[1] = o[2] = C8(raw[at], linear); o[3] = raw[at + 1];
					break;
				case KraPixelFormat.GrayA16:
					o[0] = o[1] = o[2] = C16(raw, at, linear); o[3] = C16(raw, at + 2, false);
					break;
				case KraPixelFormat.Alpha8:
					o[3] = raw[at];
					break;
			}
			return o;
		}

		/// <summary>An 8-bit colour channel, sRGB-encoded first when it is linear.</summary>
		static byte C8(byte v, bool linear)
		{
			return linear ? ArtColor.LinearToSrgb(v / 255.0) : v;
		}

		/// <summary>A little-endian 16-bit channel as 8 bits, sRGB-encoded first when it is linear.</summary>
		static byte C16(byte[] raw, int at, bool linear)
		{
			int v = raw[at] | raw[at + 1] << 8;
			return linear ? ArtColor.LinearToSrgb16(v) : (byte)((v * 255 + 32767) / 65535);
		}

		/// <summary>A float channel clamped to 0..1 as 8 bits, sRGB-encoded first when it is linear.</summary>
		static byte CF(float f, bool linear)
		{
			if (linear)
				return ArtColor.LinearToSrgb(f);
			if (!(f > 0f)) return 0;
			if (f >= 1f) return 255;
			return (byte)(f * 255f + 0.5f);
		}

		/// <summary>An IEEE half float's value.</summary>
		static float HalfToFloat(ushort h)
		{
			int sign = (h >> 15) & 1, exp = (h >> 10) & 31, mant = h & 1023;
			float v;
			if (exp == 0) v = mant / 1024f * (float)Math.Pow(2, -14);
			else if (exp == 31) v = mant == 0 ? float.PositiveInfinity : float.NaN;
			else v = (1f + mant / 1024f) * (float)Math.Pow(2, exp - 15);
			return sign == 1 ? -v : v;
		}

		/// <summary>Reads ASCII up to the next newline, moving pos past it; null at the end.</summary>
		static string ReadLine(byte[] data, ref int pos)
		{
			if (pos >= data.Length)
				return null;
			int start = pos;
			while (pos < data.Length && data[pos] != (byte)'\n')
				pos++;
			string s = Encoding.ASCII.GetString(data, start, pos - start);
			if (pos < data.Length)
				pos++;
			return s.TrimEnd('\r');
		}

		/// <summary>An integer, 0 when it isn't one.</summary>
		static int ParseInt(string s)
		{
			int v;
			int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
			return v;
		}
	}
}
