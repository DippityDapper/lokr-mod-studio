using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Lokr.Studio.Art.Aseprite
{
	/// <summary>A layer to write into an Aseprite file: an image layer with its pixels (a canvas-sized picture, trimmed to what it paints as the cel), or a group; how deep it is in groups, and whether it is shown, a reference layer (shown in Aseprite only, never exported) or locked.</summary>
	public sealed class AseLayerOut
	{
		/// <summary>Its name in the layer panel.</summary>
		public string Name = "";
		/// <summary>Whether it is a group (holding the layers after it one level deeper).</summary>
		public bool Group;
		/// <summary>How deep it is in groups (0 at the top).</summary>
		public int Level;
		/// <summary>Whether its eye is open.</summary>
		public bool Visible = true;
		/// <summary>Whether it is a reference layer.</summary>
		public bool Reference;
		/// <summary>Whether it is locked (not editable).</summary>
		public bool Locked;
		/// <summary>An image layer's pixels, the canvas's size (null or empty: no cel).</summary>
		public ArtImage Pixels;
	}

	/// <summary>Writes an RGBA Aseprite file of one frame (Aseprite's docs/ase-file-specs.md): its header, an sRGB colour profile, a small palette, the layers bottom first (each group before the layers in it) and each image layer's cel compressed, trimmed to what it paints, so Aseprite opens it as made and AseFile reads it back.</summary>
	public static class AseWriter
	{
		/// <summary>The layer flags written: visible, editable, reference.</summary>
		public const int Visible = 1, Editable = 2, ReferenceLayer = 64;

		/// <summary>The bytes of an Aseprite file with a canvas of this size and these layers (bottom first).</summary>
		public static byte[] Write(int width, int height, IList<AseLayerOut> layers, int durationMs = 100)
		{
			if (width < 1 || height < 1 || width > 65535 || height > 65535)
				throw new ArgumentException("an Aseprite canvas is 1 to 65535 pixels a side");
			List<byte[]> chunks = new List<byte[]>();
			chunks.Add(Chunk(0x2007, w =>
			{
				U16(w, 1);
				U16(w, 0);
				U32(w, 0);
				w.Write(new byte[8], 0, 8);
			}));
			chunks.Add(Chunk(0x2019, w =>
			{
				U32(w, 2);
				U32(w, 0);
				U32(w, 1);
				w.Write(new byte[8], 0, 8);
				foreach (byte[] c in new[] { new byte[] { 0, 0, 0, 255 }, new byte[] { 255, 255, 255, 255 } })
				{
					U16(w, 0);
					w.Write(c, 0, 4);
				}
			}));
			for (int i = 0; i < layers.Count; i++)
			{
				AseLayerOut l = layers[i];
				chunks.Add(Chunk(0x2004, w =>
				{
					int flags = (l.Visible ? Visible : 0) | (l.Locked ? 0 : Editable) | (l.Reference ? ReferenceLayer : 0);
					U16(w, flags);
					U16(w, l.Group ? 1 : 0);
					U16(w, Math.Max(0, l.Level));
					U16(w, 0);
					U16(w, 0);
					U16(w, 0);
					w.WriteByte(255);
					w.Write(new byte[3], 0, 3);
					Str(w, l.Name ?? "");
				}));
			}
			for (int i = 0; i < layers.Count; i++)
			{
				AseLayerOut l = layers[i];
				if (l.Group || l.Pixels == null)
					continue;
				if (l.Pixels.Width != width || l.Pixels.Height != height)
					throw new ArgumentException("layer " + l.Name + " isn't the canvas's size");
				ArtRect box = l.Pixels.OpaqueBounds();
				if (box.IsEmpty)
					continue;
				ArtImage cel = l.Pixels.Crop(box);
				int index = i;
				chunks.Add(Chunk(0x2005, w =>
				{
					U16(w, index);
					U16(w, (ushort)(short)box.X);
					U16(w, (ushort)(short)box.Y);
					w.WriteByte(255);
					U16(w, 2);
					U16(w, 0);
					w.Write(new byte[5], 0, 5);
					U16(w, box.Width);
					U16(w, box.Height);
					byte[] z = Zlib(cel.Rgba);
					w.Write(z, 0, z.Length);
				}));
			}
			MemoryStream frame = new MemoryStream();
			int frameSize = 16;
			foreach (byte[] c in chunks)
				frameSize += c.Length;
			U32(frame, (uint)frameSize);
			U16(frame, 0xF1FA);
			U16(frame, chunks.Count < 0xFFFF ? chunks.Count : 0xFFFF);
			U16(frame, Math.Max(1, Math.Min(65535, durationMs)));
			frame.Write(new byte[2], 0, 2);
			U32(frame, (uint)chunks.Count);
			foreach (byte[] c in chunks)
				frame.Write(c, 0, c.Length);
			MemoryStream file = new MemoryStream();
			U32(file, (uint)(128 + frame.Length));
			U16(file, 0xA5E0);
			U16(file, 1);
			U16(file, width);
			U16(file, height);
			U16(file, 32);
			U32(file, 1);
			U16(file, Math.Max(1, Math.Min(65535, durationMs)));
			U32(file, 0);
			U32(file, 0);
			file.WriteByte(0);
			file.Write(new byte[3], 0, 3);
			U16(file, 2);
			file.WriteByte(1);
			file.WriteByte(1);
			U16(file, 0);
			U16(file, 0);
			U16(file, 16);
			U16(file, 16);
			file.Write(new byte[84], 0, 84);
			frame.Position = 0;
			frame.CopyTo(file);
			return file.ToArray();
		}

		/// <summary>One chunk: its size and type, then what body writes.</summary>
		static byte[] Chunk(int type, Action<Stream> body)
		{
			MemoryStream data = new MemoryStream();
			body(data);
			MemoryStream o = new MemoryStream();
			U32(o, (uint)(data.Length + 6));
			U16(o, type);
			data.Position = 0;
			data.CopyTo(o);
			return o.ToArray();
		}

		/// <summary>Data compressed as a zlib stream (header, deflate, Adler-32), as Aseprite stores cels.</summary>
		static byte[] Zlib(byte[] data)
		{
			MemoryStream ms = new MemoryStream();
			ms.WriteByte(0x78);
			ms.WriteByte(0x9C);
			using (DeflateStream d = new DeflateStream(ms, CompressionLevel.Optimal, true))
				d.Write(data, 0, data.Length);
			uint a = 1, b = 0;
			for (int i = 0; i < data.Length; i++)
			{
				a = (a + data[i]) % 65521;
				b = (b + a) % 65521;
			}
			uint adler = (b << 16) | a;
			ms.WriteByte((byte)(adler >> 24));
			ms.WriteByte((byte)(adler >> 16));
			ms.WriteByte((byte)(adler >> 8));
			ms.WriteByte((byte)adler);
			return ms.ToArray();
		}

		/// <summary>A little-endian 16-bit value.</summary>
		static void U16(Stream s, int v)
		{
			s.WriteByte((byte)v);
			s.WriteByte((byte)(v >> 8));
		}

		/// <summary>A little-endian 32-bit value.</summary>
		static void U32(Stream s, uint v)
		{
			s.WriteByte((byte)v);
			s.WriteByte((byte)(v >> 8));
			s.WriteByte((byte)(v >> 16));
			s.WriteByte((byte)(v >> 24));
		}

		/// <summary>A string: a 16-bit length and its UTF-8 bytes.</summary>
		static void Str(Stream s, string text)
		{
			byte[] b = Encoding.UTF8.GetBytes(text);
			U16(s, b.Length);
			s.Write(b, 0, b.Length);
		}
	}
}
