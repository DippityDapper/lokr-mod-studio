using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Lokr.Studio.Art
{
	/// <summary>Reads and writes PNG files without any outside library (8 and 16 bits, every colour type, no interlacing).</summary>
	public static class ArtPng
	{
		/// <summary>The PNG file signature.</summary>
		static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
		/// <summary>CRC-32 table for chunk checksums.</summary>
		static readonly uint[] CrcTable = MakeCrcTable();

		/// <summary>Encodes a picture as an RGBA8 PNG.</summary>
		public static byte[] Encode(ArtImage image, CompressionLevel level)
		{
			int stride = image.Width * 4;
			byte[] filtered = new byte[(stride + 1) * image.Height];
			byte[] best = new byte[stride];
			byte[] trial = new byte[stride];
			for (int y = 0; y < image.Height; y++)
			{
				int row = y * stride;
				int prev = row - stride;
				long bestScore = long.MaxValue;
				byte bestType = 0;
				byte firstType = level == CompressionLevel.Fastest ? (byte)1 : (byte)0;
				byte lastType = level == CompressionLevel.Fastest ? (byte)1 : (byte)4;
				for (byte type = firstType; type <= lastType; type++)
				{
					long score = 0;
					for (int i = 0; i < stride; i++)
					{
						int a = i >= 4 ? image.Rgba[row + i - 4] : 0;
						int b = y > 0 ? image.Rgba[prev + i] : 0;
						int c = i >= 4 && y > 0 ? image.Rgba[prev + i - 4] : 0;
						int x = image.Rgba[row + i];
						int v;
						switch (type)
						{
							case 1: v = x - a; break;
							case 2: v = x - b; break;
							case 3: v = x - ((a + b) >> 1); break;
							case 4: v = x - Paeth(a, b, c); break;
							default: v = x; break;
						}
						byte bv = (byte)v;
						trial[i] = bv;
						score += bv < 128 ? bv : 256 - bv;
					}
					if (score < bestScore)
					{
						bestScore = score;
						bestType = type;
						Buffer.BlockCopy(trial, 0, best, 0, stride);
					}
				}
				filtered[y * (stride + 1)] = bestType;
				Buffer.BlockCopy(best, 0, filtered, y * (stride + 1) + 1, stride);
			}

			MemoryStream outStream = new MemoryStream();
			outStream.Write(Signature, 0, Signature.Length);
			byte[] ihdr = new byte[13];
			WriteBE(ihdr, 0, (uint)image.Width);
			WriteBE(ihdr, 4, (uint)image.Height);
			ihdr[8] = 8;
			ihdr[9] = 6;
			WriteChunk(outStream, "IHDR", ihdr);
			WriteChunk(outStream, "IDAT", Zlib(filtered, level));
			WriteChunk(outStream, "IEND", new byte[0]);
			return outStream.ToArray();
		}

		/// <summary>Writes a picture to a PNG file.</summary>
		public static void Save(ArtImage image, string path, CompressionLevel level)
		{
			File.WriteAllBytes(path, Encode(image, level));
		}

		/// <summary>Reads a PNG file into RGBA8 (16-bit channels rounded, palettes and grey expanded).</summary>
		public static ArtImage Load(string path)
		{
			return Decode(File.ReadAllBytes(path));
		}

		/// <summary>Decodes PNG bytes into RGBA8.</summary>
		public static ArtImage Decode(byte[] png)
		{
			return Decode(png, false);
		}

		/// <summary>Decodes PNG bytes into RGBA8; when srgbIfLinear is set and the file's embedded colour profile is linear light, its colour is encoded as sRGB (at full precision, before rounding to 8 bits).</summary>
		public static ArtImage Decode(byte[] png, bool srgbIfLinear)
		{
			for (int i = 0; i < 8; i++)
				if (i >= png.Length || png[i] != Signature[i])
					throw new ArtReadException(new ArtNote(ArtCode.PngNotPng, "", ""), null);
			int pos = 8;
			int width = 0, height = 0, depth = 0, colorType = 0, interlace = 0;
			byte[] palette = null, trns = null;
			bool linear = false;
			MemoryStream idat = new MemoryStream();
			while (pos + 8 <= png.Length)
			{
				int len = (int)ReadBE(png, pos);
				string type = Encoding.ASCII.GetString(png, pos + 4, 4);
				int data = pos + 8;
				if (type == "IHDR")
				{
					width = (int)ReadBE(png, data);
					height = (int)ReadBE(png, data + 4);
					depth = png[data + 8];
					colorType = png[data + 9];
					interlace = png[data + 12];
				}
				else if (type == "PLTE")
				{
					palette = new byte[len];
					Buffer.BlockCopy(png, data, palette, 0, len);
				}
				else if (type == "iCCP" && srgbIfLinear)
				{
					int nul = Array.IndexOf(png, (byte)0, data, len);
					if (nul > 0 && nul + 2 < data + len)
					{
						try
						{
							byte[] z = new byte[data + len - nul - 2];
							Buffer.BlockCopy(png, nul + 2, z, 0, z.Length);
							MemoryStream profile = new MemoryStream();
							using (DeflateStream d = new DeflateStream(new MemoryStream(z, 2, z.Length - 2), CompressionMode.Decompress))
								d.CopyTo(profile);
							linear = ArtColor.IsLinear(profile.ToArray());
						}
						catch (InvalidDataException)
						{
						}
					}
				}
				else if (type == "tRNS")
				{
					trns = new byte[len];
					Buffer.BlockCopy(png, data, trns, 0, len);
				}
				else if (type == "IDAT")
					idat.Write(png, data, len);
				else if (type == "IEND")
					break;
				pos = data + len + 4;
			}
			if (interlace != 0)
				throw new ArtReadException(new ArtNote(ArtCode.PngInterlaced, "", ""), null);
			int channels = colorType == 0 ? 1 : colorType == 2 ? 3 : colorType == 3 ? 1 : colorType == 4 ? 2 : 4;
			int bitsPerPixel = channels * depth;
			int bpp = Math.Max(1, bitsPerPixel / 8);
			int stride = (width * bitsPerPixel + 7) / 8;
			byte[] raw = Unzlib(idat.ToArray(), (stride + 1) * height);
			byte[] cur = new byte[stride];
			byte[] prev = new byte[stride];
			ArtImage image = new ArtImage(width, height);
			for (int y = 0; y < height; y++)
			{
				int f = raw[y * (stride + 1)];
				Buffer.BlockCopy(raw, y * (stride + 1) + 1, cur, 0, stride);
				for (int i = 0; i < stride; i++)
				{
					int a = i >= bpp ? cur[i - bpp] : 0;
					int b = prev[i];
					int c = i >= bpp ? prev[i - bpp] : 0;
					switch (f)
					{
						case 1: cur[i] = (byte)(cur[i] + a); break;
						case 2: cur[i] = (byte)(cur[i] + b); break;
						case 3: cur[i] = (byte)(cur[i] + ((a + b) >> 1)); break;
						case 4: cur[i] = (byte)(cur[i] + Paeth(a, b, c)); break;
					}
				}
				for (int x = 0; x < width; x++)
				{
					int o = (y * width + x) * 4;
					byte r, g, bl, al = 255;
					if (depth < 8)
					{
						int bit = x * depth;
						int v = (cur[bit >> 3] >> (8 - depth - (bit & 7))) & ((1 << depth) - 1);
						if (colorType == 3)
						{
							r = palette[v * 3]; g = palette[v * 3 + 1]; bl = palette[v * 3 + 2];
							if (trns != null && v < trns.Length) al = trns[v];
						}
						else
						{
							r = g = bl = (byte)(v * 255 / ((1 << depth) - 1));
							if (trns != null && trns.Length >= 2 && v == (trns[0] << 8 | trns[1])) al = 0;
						}
					}
					else
					{
						int step = depth / 8;
						int at = x * channels * step;
						bool lin = linear;
						Func<int, byte> ch = k =>
						{
							bool colour = lin && !(colorType == 4 && k == 1) && !(colorType == 6 && k == 3);
							if (step == 1)
								return colour ? ArtColor.LinearToSrgb(cur[at + k] / 255.0) : cur[at + k];
							int v16 = cur[at + k * 2] << 8 | cur[at + k * 2 + 1];
							return colour ? ArtColor.LinearToSrgb16(v16) : (byte)((v16 * 255 + 32767) / 65535);
						};
						switch (colorType)
						{
							case 0: r = g = bl = ch(0); break;
							case 2: r = ch(0); g = ch(1); bl = ch(2); break;
							case 3:
								int v = cur[at];
								r = palette[v * 3]; g = palette[v * 3 + 1]; bl = palette[v * 3 + 2];
								if (trns != null && v < trns.Length) al = trns[v];
								break;
							case 4: r = g = bl = ch(0); al = ch(1); break;
							default: r = ch(0); g = ch(1); bl = ch(2); al = ch(3); break;
						}
					}
					image.Rgba[o] = r;
					image.Rgba[o + 1] = g;
					image.Rgba[o + 2] = bl;
					image.Rgba[o + 3] = al;
				}
				byte[] t = prev;
				prev = cur;
				cur = t;
			}
			return image;
		}

		/// <summary>The Paeth predictor.</summary>
		static int Paeth(int a, int b, int c)
		{
			int p = a + b - c;
			int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
			if (pa <= pb && pa <= pc) return a;
			return pb <= pc ? b : c;
		}

		/// <summary>Wraps deflate data in a zlib stream (header and Adler-32).</summary>
		static byte[] Zlib(byte[] data, CompressionLevel level)
		{
			MemoryStream ms = new MemoryStream();
			ms.WriteByte(0x78);
			ms.WriteByte(0x01);
			using (DeflateStream d = new DeflateStream(ms, level, true))
				d.Write(data, 0, data.Length);
			uint a = 1, b = 0;
			for (int i = 0; i < data.Length; i++)
			{
				a = (a + data[i]) % 65521;
				b = (b + a) % 65521;
			}
			byte[] adler = new byte[4];
			WriteBE(adler, 0, (b << 16) | a);
			ms.Write(adler, 0, 4);
			return ms.ToArray();
		}

		/// <summary>Inflates a zlib stream (its two-byte header skipped, its checksum ignored).</summary>
		static byte[] Unzlib(byte[] data, int expected)
		{
			byte[] o = new byte[expected];
			using (DeflateStream d = new DeflateStream(new MemoryStream(data, 2, data.Length - 2), CompressionMode.Decompress))
			{
				int got = 0;
				while (got < expected)
				{
					int n = d.Read(o, got, expected - got);
					if (n <= 0)
						break;
					got += n;
				}
				if (got < expected)
					throw new ArtReadException(new ArtNote(ArtCode.PngCutShort, "", ""), null);
			}
			return o;
		}

		/// <summary>Writes one chunk with its length and CRC.</summary>
		static void WriteChunk(Stream s, string type, byte[] data)
		{
			byte[] head = new byte[8];
			WriteBE(head, 0, (uint)data.Length);
			Encoding.ASCII.GetBytes(type, 0, 4, head, 4);
			s.Write(head, 0, 8);
			s.Write(data, 0, data.Length);
			uint crc = 0xffffffff;
			for (int i = 4; i < 8; i++)
				crc = CrcTable[(crc ^ head[i]) & 0xff] ^ (crc >> 8);
			for (int i = 0; i < data.Length; i++)
				crc = CrcTable[(crc ^ data[i]) & 0xff] ^ (crc >> 8);
			byte[] tail = new byte[4];
			WriteBE(tail, 0, crc ^ 0xffffffff);
			s.Write(tail, 0, 4);
		}

		/// <summary>Builds the CRC-32 table.</summary>
		static uint[] MakeCrcTable()
		{
			uint[] t = new uint[256];
			for (uint n = 0; n < 256; n++)
			{
				uint c = n;
				for (int k = 0; k < 8; k++)
					c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1;
				t[n] = c;
			}
			return t;
		}

		/// <summary>Writes a big-endian 32-bit value.</summary>
		static void WriteBE(byte[] b, int at, uint v)
		{
			b[at] = (byte)(v >> 24);
			b[at + 1] = (byte)(v >> 16);
			b[at + 2] = (byte)(v >> 8);
			b[at + 3] = (byte)v;
		}

		/// <summary>Reads a big-endian 32-bit value.</summary>
		static uint ReadBE(byte[] b, int at)
		{
			return (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]);
		}
	}
}
