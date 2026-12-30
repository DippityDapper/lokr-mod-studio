using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Lokr.Studio.Art.Photoshop
{
	/// <summary>A layer's or a group's mask, as its layer record says: where it is on the canvas, its value outside that box, whether it is turned off, and its pixels (one byte each, 255 showing the layer).</summary>
	public sealed class PsdMask
	{
		/// <summary>Its box on the canvas.</summary>
		public ArtRect Bounds;
		/// <summary>Its value outside its box (0 or 255).</summary>
		public int DefaultColor;
		/// <summary>Its flags (1 position relative to the layer, 2 turned off, 4 inverted when blending).</summary>
		public int Flags;
		/// <summary>Its pixels, Bounds.Width * Bounds.Height bytes, rows top to bottom; null until the layer is decoded or when it has none.</summary>
		public byte[] Pixels;
		/// <summary>In a 16-bit file, its pixels at the file's precision (0 to 65535), else null.</summary>
		public ushort[] Wide;

		/// <summary>Whether it is turned off (Shift-clicked in Photoshop).</summary>
		public bool Disabled { get { return (Flags & 2) != 0; } }

		/// <summary>How much it shows of a pixel of the canvas, 0 to 1.</summary>
		public float At(int x, int y)
		{
			if (Pixels == null || x < Bounds.X || y < Bounds.Y || x >= Bounds.X + Bounds.Width || y >= Bounds.Y + Bounds.Height)
				return DefaultColor / 255f;
			int i = (y - Bounds.Y) * Bounds.Width + x - Bounds.X;
			return Wide != null ? Wide[i] / 65535f : Pixels[i] / 255f;
		}
	}

	/// <summary>One channel of a layer record: its id (0 red or grey, 1 green, 2 blue, -1 transparency, -2 the layer mask, -3 the real user mask) and where its data is in the file.</summary>
	public struct PsdChannel
	{
		/// <summary>Its id.</summary>
		public int Id;
		/// <summary>Where its data starts (its compression first).</summary>
		public long Offset;
		/// <summary>How many bytes its data takes, compression included.</summary>
		public long Length;
	}

	/// <summary>A layer or group of a Photoshop file, as its layer record says (groups are made of section dividers, as Photoshop saves them).</summary>
	public sealed class PsdLayer
	{
		/// <summary>An ordinary layer.</summary>
		public const int LayerSection = 0;
		/// <summary>A group shown open in the layer panel.</summary>
		public const int OpenGroup = 1;
		/// <summary>A group shown closed in the layer panel.</summary>
		public const int ClosedGroup = 2;
		/// <summary>The hidden record that ends a group, under its layers.</summary>
		public const int Divider = 3;

		/// <summary>Its record's place in the file (bottom first).</summary>
		public int Index;
		/// <summary>Its name (the Unicode name when the file has one).</summary>
		public string Name = "";
		/// <summary>Its pixels' box on the canvas.</summary>
		public ArtRect Bounds;
		/// <summary>Its blend mode key (norm, pass, mul ...; the mron ImageMagick writes for a background read as norm); a group's from its section divider setting when it has one.</summary>
		public string BlendKey = "norm";
		/// <summary>Its opacity, 0 to 255.</summary>
		public int Opacity = 255;
		/// <summary>Its fill opacity (the pixels' own, under the opacity), 0 to 255.</summary>
		public int FillOpacity = 255;
		/// <summary>Whether it is clipped to the layer under it.</summary>
		public bool Clipped;
		/// <summary>Its flags (1 transparency locked, 2 hidden, 8 and 16 pixel data irrelevant).</summary>
		public int Flags;
		/// <summary>LayerSection, OpenGroup, ClosedGroup or Divider.</summary>
		public int Section;
		/// <summary>Its layer mask, or null.</summary>
		public PsdMask Mask;
		/// <summary>The key of the adjustment or fill layer it is (levl, curv, SoCo ...), or null for a pixel layer.</summary>
		public string Adjustment;
		/// <summary>Whether it has layer style effects (lfx2, lrFX), which aren't drawn.</summary>
		public bool HasEffects;
		/// <summary>Whether it has a vector mask (vmsk, vsms), which isn't applied.</summary>
		public bool HasVectorMask;
		/// <summary>Its channels, in the record's order.</summary>
		public readonly List<PsdChannel> Channels = new List<PsdChannel>();
		/// <summary>The group holding it, or null at the top.</summary>
		public PsdLayer Parent;
		/// <summary>A group's layers, bottom first.</summary>
		public readonly List<PsdLayer> Children = new List<PsdLayer>();

		/// <summary>Whether it is a group.</summary>
		public bool IsGroup { get { return Section == OpenGroup || Section == ClosedGroup; } }
		/// <summary>Whether its eye is open.</summary>
		public bool Visible { get { return (Flags & 2) == 0; } }
		/// <summary>Its path in the layer panel ("Group / Layer").</summary>
		public string Path { get { return Parent == null ? Name : Parent.Path + " / " + Name; } }
	}

	/// <summary>A Photoshop file (.psd, or .psb for large documents) read from Adobe's published format: its header, the layer and mask section (layer records, groups from section dividers, masks, Unicode names, fill opacity, 16-bit layers kept in an Lr16 block), each layer's channels (raw, RLE, ZIP with and without prediction) decoded when first drawn, and the merged picture. RGB and grayscale at 8 and 16 bits a channel; image resources and other blocks are skipped.</summary>
	public sealed class PsdFile
	{
		/// <summary>Grayscale colour mode.</summary>
		public const int Grayscale = 1;
		/// <summary>RGB colour mode.</summary>
		public const int Rgb = 3;

		/// <summary>The tagged blocks whose length takes 8 bytes in a .psb file.</summary>
		static readonly string[] LongKeys = { "LMsk", "Lr16", "Lr32", "Layr", "Mt16", "Mt32", "Mtrn", "Alph", "FMsk", "lnk2", "FEid", "FXid", "PxSD" };
		/// <summary>The tagged blocks that make a layer an adjustment or fill layer.</summary>
		static readonly string[] AdjustmentKeys = { "SoCo", "GdFl", "PtFl", "brit", "levl", "curv", "expA", "vibA", "hue ", "hue2", "blnc", "blwh", "phfl", "mixr", "clrL", "nvrt", "post", "thrs", "grdm", "selc" };

		/// <summary>The file's path.</summary>
		public readonly string Path;
		/// <summary>The file's name, as notes give it.</summary>
		public readonly string Name;
		/// <summary>1 for .psd, 2 for .psb.</summary>
		public int Version;
		/// <summary>How many channels the merged picture has.</summary>
		public int ChannelCount;
		/// <summary>The canvas width.</summary>
		public int Width;
		/// <summary>The canvas height.</summary>
		public int Height;
		/// <summary>Bits a channel: 8 or 16.</summary>
		public int Depth;
		/// <summary>Its colour mode (Grayscale or Rgb).</summary>
		public int ColorMode;
		/// <summary>Whether the merged picture's first extra channel is its transparency (the layer count saved negative).</summary>
		public bool MergedHasAlpha;
		/// <summary>The layers and groups in file order (bottom first, each group after its layers), section dividers left out.</summary>
		public readonly List<PsdLayer> Layers = new List<PsdLayer>();
		/// <summary>The layers and groups at the top level, bottom first.</summary>
		public readonly List<PsdLayer> Root = new List<PsdLayer>();
		/// <summary>What reading met that drawing doesn't (a channel stored in a way not read).</summary>
		public readonly ArtNotes Notes = new ArtNotes();

		/// <summary>The bytes read.</summary>
		readonly byte[] data;
		/// <summary>Where reading is.</summary>
		long at;
		/// <summary>Where the merged picture's data starts.</summary>
		long mergedAt;
		/// <summary>Each layer's decoded pixels (straight RGBA at its bounds' size), null when it has none.</summary>
		readonly Dictionary<PsdLayer, ArtImage> decoded = new Dictionary<PsdLayer, ArtImage>();
		/// <summary>A 16-bit file's layers' decoded samples (straight RGBA at its bounds' size), null when it has none.</summary>
		readonly Dictionary<PsdLayer, ushort[]> wide = new Dictionary<PsdLayer, ushort[]>();

		/// <summary>How many colour channels the mode has.</summary>
		public int ColorChannels { get { return ColorMode == Rgb ? 3 : 1; } }

		/// <summary>Opens and reads a Photoshop file; throws ArtReadException when it isn't a complete Photoshop file in a colour mode and depth read.</summary>
		public static PsdFile Open(string path)
		{
			return new PsdFile(path, File.ReadAllBytes(path));
		}

		/// <summary>Reads a Photoshop file already in memory; throws ArtReadException when it isn't a complete Photoshop file in a colour mode and depth read.</summary>
		public PsdFile(string path, byte[] bytes)
		{
			Path = path;
			Name = System.IO.Path.GetFileName(path);
			data = bytes;
			try
			{
				Parse();
			}
			catch (Exception e)
			{
				if (!IsDamage(e))
					throw;
				throw Incomplete(e.Message, e);
			}
		}

		/// <summary>Whether an exception is what a damaged or cut short file throws (rather than a bug).</summary>
		public static bool IsDamage(Exception e)
		{
			return !(e is ArtReadException) && (e is IndexOutOfRangeException || e is ArgumentException || e is InvalidDataException || e is IOException || e is OverflowException);
		}

		/// <summary>The note for a file cut short or damaged.</summary>
		ArtReadException Incomplete(string why, Exception inner)
		{
			return new ArtReadException(new ArtNote(ArtCode.PsdIncomplete, Name, "", "why", why), inner);
		}

		/// <summary>Reads the header, skips the colour mode data and image resources, reads the layers and finds the merged picture.</summary>
		void Parse()
		{
			if (data.Length < 26 || data[0] != '8' || data[1] != 'B' || data[2] != 'P' || data[3] != 'S')
			{
				if (data.Length < 4)
					throw Incomplete("the file is " + data.Length + " bytes, shorter than its header", null);
				throw new ArtReadException(new ArtNote(ArtCode.PsdNotPhotoshop, Name, ""), null);
			}
			at = 4;
			Version = U16();
			if (Version != 1 && Version != 2)
				throw new ArtReadException(new ArtNote(ArtCode.PsdNotPhotoshop, Name, ""), null);
			at += 6;
			ChannelCount = U16();
			Height = (int)U32();
			Width = (int)U32();
			Depth = U16();
			ColorMode = U16();
			if (ColorMode != Rgb && ColorMode != Grayscale)
				throw new ArtReadException(new ArtNote(ArtCode.PsdColorMode, Name, "", "mode", ModeName(ColorMode)), null);
			if (Depth != 8 && Depth != 16)
				throw new ArtReadException(new ArtNote(ArtCode.PsdDepth, Name, "", "depth", Depth), null);
			if (Width < 1 || Height < 1 || ChannelCount < ColorChannels)
				throw Incomplete("the canvas is " + Width + "x" + Height + " with " + ChannelCount + " channels", null);
			Skip(U32());
			Skip(U32());
			long sectionLength = Version == 2 ? (long)U64() : U32();
			long sectionEnd = at + sectionLength;
			Need(sectionLength);
			if (sectionLength > 0)
			{
				long infoLength = Version == 2 ? (long)U64() : U32();
				long infoEnd = at + infoLength;
				if (infoEnd > sectionEnd)
					throw Incomplete("the layer section runs past its end", null);
				if (infoLength > 0)
					ReadLayerInfo(infoEnd);
				at = infoEnd;
				if (at + 4 <= sectionEnd)
				{
					long maskLength = U32();
					at = Math.Min(sectionEnd, at + maskLength);
				}
				ReadGlobalBlocks(sectionEnd);
			}
			at = sectionEnd;
			mergedAt = at;
			Need(2);
		}

		/// <summary>The tagged blocks after the layer section: 16-bit layers kept in an Lr16 block, as Photoshop saves 16-bit documents.</summary>
		void ReadGlobalBlocks(long end)
		{
			while (at + 12 <= end)
			{
				string signature = Ascii(at, 4);
				if (signature != "8BIM" && signature != "8B64")
				{
					at++;
					continue;
				}
				at += 4;
				string key = Ascii(at, 4);
				at += 4;
				long length = Version == 2 && Array.IndexOf(LongKeys, key) >= 0 ? (long)U64() : U32();
				long blockEnd = at + length;
				if (blockEnd > end)
					throw Incomplete("the block " + key + " runs past the layer section", null);
				if ((key == "Lr16" || key == "Layr") && Layers.Count == 0 && length > 0)
					ReadLayerInfo(blockEnd);
				at = blockEnd;
			}
		}

		/// <summary>Reads the layer records and their channels' places, up to end, then makes the groups from the section dividers.</summary>
		void ReadLayerInfo(long end)
		{
			int count = S16();
			if (count < 0)
			{
				MergedHasAlpha = true;
				count = -count;
			}
			List<PsdLayer> records = new List<PsdLayer>();
			for (int i = 0; i < count; i++)
				records.Add(ReadRecord(i, end));
			foreach (PsdLayer l in records)
				for (int c = 0; c < l.Channels.Count; c++)
				{
					PsdChannel ch = l.Channels[c];
					ch.Offset = at;
					if (at + ch.Length > end)
						throw Incomplete("the pixels of \"" + l.Name + "\" run past the layer section", null);
					at += ch.Length;
					l.Channels[c] = ch;
				}
			Group(records);
		}

		/// <summary>Reads one layer record.</summary>
		PsdLayer ReadRecord(int index, long end)
		{
			PsdLayer l = new PsdLayer { Index = index };
			int top = S32(), left = S32(), bottom = S32(), right = S32();
			l.Bounds = new ArtRect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
			int channels = U16();
			for (int c = 0; c < channels; c++)
			{
				int id = S16();
				long length = Version == 2 ? (long)U64() : U32();
				l.Channels.Add(new PsdChannel { Id = id, Length = length });
			}
			if (Ascii(at, 4) != "8BIM")
				throw Incomplete("layer record " + index + " is damaged", null);
			at += 4;
			l.BlendKey = Ascii(at, 4);
			if (l.BlendKey == "mron")
				l.BlendKey = "norm";
			at += 4;
			Need(4);
			l.Opacity = data[at++];
			l.Clipped = data[at++] != 0;
			l.Flags = data[at++];
			at++;
			long extraLength = U32();
			long extraEnd = at + extraLength;
			if (extraEnd > end)
				throw Incomplete("layer record " + index + " runs past the layer section", null);
			long maskLength = U32();
			long maskEnd = at + maskLength;
			if (maskLength >= 18)
			{
				int mt = S32(), ml = S32(), mb = S32(), mr = S32();
				l.Mask = new PsdMask { Bounds = new ArtRect(ml, mt, Math.Max(0, mr - ml), Math.Max(0, mb - mt)), DefaultColor = data[at], Flags = data[at + 1] };
			}
			at = maskEnd;
			long rangesLength = U32();
			at += rangesLength;
			Need(1);
			int nameLength = data[at];
			l.Name = Latin1(at + 1, nameLength);
			at += (1 + nameLength + 3) / 4 * 4;
			while (at + 12 <= extraEnd)
			{
				string signature = Ascii(at, 4);
				if (signature != "8BIM" && signature != "8B64")
				{
					at++;
					continue;
				}
				at += 4;
				string key = Ascii(at, 4);
				at += 4;
				long length = Version == 2 && Array.IndexOf(LongKeys, key) >= 0 ? (long)U64() : U32();
				long blockStart = at;
				if (blockStart + length > extraEnd)
					throw Incomplete("a block of layer record " + index + " runs past it", null);
				ReadLayerBlock(l, key, length);
				at = blockStart + length;
			}
			at = extraEnd;
			if (l.Section == PsdLayer.LayerSection && l.Mask == null)
				foreach (PsdChannel ch in l.Channels)
					if (ch.Id == -2)
						l.Mask = new PsdMask { Bounds = l.Bounds, DefaultColor = 255 };
			return l;
		}

		/// <summary>Reads what a layer's tagged block says that drawing needs.</summary>
		void ReadLayerBlock(PsdLayer l, string key, long length)
		{
			switch (key)
			{
				case "luni":
					if (length >= 4)
					{
						long chars = U32();
						if (chars * 2 <= length - 4)
						{
							string name = Encoding.BigEndianUnicode.GetString(data, (int)at, (int)chars * 2).TrimEnd('\0');
							if (name.Length > 0)
								l.Name = name;
						}
					}
					break;
				case "lsct":
				case "lsdk":
					if (length >= 4)
					{
						l.Section = (int)U32();
						if (length >= 12 && Ascii(at, 4) == "8BIM")
							l.BlendKey = Ascii(at + 4, 4);
					}
					break;
				case "iOpa":
					if (length >= 1)
						l.FillOpacity = data[at];
					break;
				case "lfx2":
				case "lrFX":
				case "lmfx":
					l.HasEffects = true;
					break;
				case "vmsk":
				case "vsms":
					l.HasVectorMask = true;
					break;
				default:
					if (Array.IndexOf(AdjustmentKeys, key) >= 0)
						l.Adjustment = key;
					break;
			}
		}

		/// <summary>Makes groups from the records: a section divider opens one, the group's own record (above its layers) closes it.</summary>
		void Group(List<PsdLayer> records)
		{
			List<List<PsdLayer>> open = new List<List<PsdLayer>>();
			List<PsdLayer> current = Root;
			foreach (PsdLayer l in records)
			{
				if (l.Section == PsdLayer.Divider)
				{
					open.Add(current);
					current = new List<PsdLayer>();
					continue;
				}
				if (l.Section != PsdLayer.LayerSection && l.Section != PsdLayer.OpenGroup && l.Section != PsdLayer.ClosedGroup)
					l.Section = PsdLayer.LayerSection;
				Layers.Add(l);
				if (l.IsGroup)
				{
					if (open.Count > 0)
					{
						foreach (PsdLayer c in current)
						{
							c.Parent = l;
							l.Children.Add(c);
						}
						current = open[open.Count - 1];
						open.RemoveAt(open.Count - 1);
					}
				}
				current.Add(l);
			}
			while (open.Count > 0)
			{
				List<PsdLayer> outer = open[open.Count - 1];
				open.RemoveAt(open.Count - 1);
				outer.AddRange(current);
				current = outer;
			}
		}

		/// <summary>A layer's pixels as straight RGBA at its bounds' size (a 16-bit file's rounded to 8 bits; its mask's pixels put in its mask), decoded once; null when it has none or they can't be read (noted).</summary>
		public ArtImage Pixels(PsdLayer l)
		{
			ArtImage img;
			lock (decoded)
			{
				if (decoded.TryGetValue(l, out img))
					return img;
			}
			ushort[] samples = Wide(l);
			if (samples != null || Depth == 16)
				img = samples == null ? null : new ArtImage(l.Bounds.Width, l.Bounds.Height, ToBytes(samples));
			else
			{
				byte[][] planes = Planes(l);
				img = planes == null ? null : new ArtImage(l.Bounds.Width, l.Bounds.Height, Interleave(planes, l.Bounds.Width * l.Bounds.Height));
			}
			lock (decoded)
				decoded[l] = img;
			return img;
		}

		/// <summary>A 16-bit file's layer pixels as straight RGBA samples (0 to 65535) at its bounds' size, decoded once, for drawing at the file's own precision; null in an 8-bit file, or when it has none.</summary>
		public ushort[] Wide(PsdLayer l)
		{
			if (Depth != 16)
				return null;
			ushort[] samples;
			lock (wide)
			{
				if (wide.TryGetValue(l, out samples))
					return samples;
			}
			byte[][] planes = Planes(l);
			samples = planes == null ? null : Interleave16(planes, l.Bounds.Width * l.Bounds.Height);
			lock (wide)
				wide[l] = samples;
			return samples;
		}

		/// <summary>A layer's channels as planes of the file's samples, red (or grey), green, blue, transparency (null where it has none), its mask decoded into its mask; null when it has no pixels or they can't be read (noted).</summary>
		byte[][] Planes(PsdLayer l)
		{
			DecodeMask(l);
			int w = l.Bounds.Width, h = l.Bounds.Height;
			if (l.IsGroup || l.Adjustment != null || w <= 0 || h <= 0)
				return null;
			byte[][] planes = new byte[4][];
			foreach (PsdChannel ch in l.Channels)
			{
				int slot = ch.Id == -1 ? 3 : ch.Id >= 0 && ch.Id < ColorChannels ? ch.Id : -1;
				if (slot < 0)
					continue;
				byte[] plane = Channel(ch, w, h, l);
				if (plane == null)
					return null;
				planes[slot] = plane;
			}
			if (ColorMode == Grayscale)
				planes[1] = planes[2] = planes[0];
			return planes;
		}

		/// <summary>8-bit planes as RGBA bytes (opaque where there is no transparency channel, black where a colour is missing).</summary>
		static byte[] Interleave(byte[][] planes, int n)
		{
			byte[] rgba = new byte[n * 4];
			for (int s = 0; s < 4; s++)
			{
				byte[] p = planes[s];
				if (p == null)
				{
					if (s == 3)
						for (int i = 0; i < n; i++)
							rgba[i * 4 + 3] = 255;
					continue;
				}
				for (int i = 0; i < n; i++)
					rgba[i * 4 + s] = p[i];
			}
			return rgba;
		}

		/// <summary>16-bit planes (big-endian) as RGBA samples (opaque where there is no transparency channel).</summary>
		static ushort[] Interleave16(byte[][] planes, int n)
		{
			ushort[] rgba = new ushort[n * 4];
			for (int s = 0; s < 4; s++)
			{
				byte[] p = planes[s];
				if (p == null)
				{
					if (s == 3)
						for (int i = 0; i < n; i++)
							rgba[i * 4 + 3] = 65535;
					continue;
				}
				for (int i = 0; i < n; i++)
					rgba[i * 4 + s] = (ushort)((p[i * 2] << 8) | p[i * 2 + 1]);
			}
			return rgba;
		}

		/// <summary>16-bit samples rounded to 8 bits.</summary>
		static byte[] ToBytes(ushort[] samples)
		{
			byte[] o = new byte[samples.Length];
			for (int i = 0; i < samples.Length; i++)
				o[i] = (byte)((samples[i] + 128) / 257);
			return o;
		}

		/// <summary>Decodes a layer's mask channel into its mask, when it has one (a 16-bit file's at both precisions).</summary>
		void DecodeMask(PsdLayer l)
		{
			PsdMask m = l.Mask;
			if (m == null || m.Pixels != null || m.Bounds.Width <= 0 || m.Bounds.Height <= 0)
				return;
			foreach (PsdChannel ch in l.Channels)
			{
				if (ch.Id != -2)
					continue;
				int n = m.Bounds.Width * m.Bounds.Height;
				byte[] raw = Channel(ch, m.Bounds.Width, m.Bounds.Height, l);
				if (raw == null)
					return;
				if (Depth == 16)
				{
					byte[][] one = { raw, raw, raw, raw };
					ushort[] samples = Interleave16(one, n);
					m.Wide = new ushort[n];
					for (int i = 0; i < n; i++)
						m.Wide[i] = samples[i * 4];
					m.Pixels = ToBytes(m.Wide);
				}
				else
					m.Pixels = raw;
			}
		}

		/// <summary>One channel's samples as the file stores them (big-endian for 16 bits), or null when its compression isn't read (noted).</summary>
		byte[] Channel(PsdChannel ch, int w, int h, PsdLayer l)
		{
			if (ch.Length < 2)
				return new byte[w * h * Depth / 8];
			long p = ch.Offset;
			int compression = (data[p] << 8) | data[p + 1];
			p += 2;
			long end = ch.Offset + ch.Length;
			byte[] raw = Samples(compression, p, end, w, h, 1);
			if (raw == null)
			{
				Notes.Add(ArtCode.PsdChannelUnreadable, Name, l.Path, "compression", compression);
				return null;
			}
			return raw;
		}

		/// <summary>The merged picture Photoshop saved with the layers (its own drawing of the whole file), as straight RGBA; transparent only where the file says its first extra channel is the transparency.</summary>
		public ArtImage Merged()
		{
			try
			{
				long p = mergedAt;
				int compression = (data[p] << 8) | data[p + 1];
				p += 2;
				int channels = ColorChannels + (MergedHasAlpha && ChannelCount > ColorChannels ? 1 : 0);
				byte[] raw = Samples(compression, p, data.Length, Width, Height, ChannelCount, channels);
				if (raw == null)
				{
					Notes.Add(ArtCode.PsdChannelUnreadable, Name, "", "compression", compression);
					return new ArtImage(Width, Height);
				}
				int n = Width * Height;
				byte[] rgba = new byte[n * 4];
				for (int i = 3; i < rgba.Length; i += 4)
					rgba[i] = 255;
				int bytes = Depth / 8;
				for (int c = 0; c < channels; c++)
				{
					byte[] plane = ToBytes(Slice(raw, (long)c * n * bytes, n * bytes), n);
					int slot = c < ColorChannels ? c : 3;
					for (int i = 0; i < n; i++)
					{
						if (ColorMode == Grayscale && slot == 0)
							rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = plane[i];
						else
							rgba[i * 4 + slot] = plane[i];
					}
				}
				return new ArtImage(Width, Height, rgba);
			}
			catch (Exception e)
			{
				if (!IsDamage(e))
					throw;
				throw Incomplete(e.Message, e);
			}
		}

		/// <summary>Samples of planes (each w by h, one after another) stored with a compression (0 raw, 1 RLE, 2 ZIP, 3 ZIP with prediction), as the file's bytes a sample; null for a compression not read.</summary>
		byte[] Samples(int compression, long p, long end, int w, int h, int planes, int wanted = -1)
		{
			if (wanted < 0)
				wanted = planes;
			int bytes = Depth / 8;
			int row = w * bytes;
			long size = (long)row * h * wanted;
			byte[] o = new byte[size];
			switch (compression)
			{
				case 0:
					if (p + size > end)
						throw new InvalidDataException("raw pixels cut short");
					Buffer.BlockCopy(data, (int)p, o, 0, (int)size);
					return o;
				case 1:
					{
						int countSize = Version == 2 ? 4 : 2;
						long counts = p;
						long src = p + (long)countSize * h * planes;
						for (int r = 0; r < h * wanted; r++)
						{
							long c = counts + (long)r * countSize;
							int n = countSize == 4 ? (int)((data[c] << 24) | (data[c + 1] << 16) | (data[c + 2] << 8) | data[c + 3]) : (data[c] << 8) | data[c + 1];
							if (src + n > end)
								throw new InvalidDataException("RLE pixels cut short");
							UnpackBits(src, n, o, (long)r * row, row);
							src += n;
						}
						return o;
					}
				case 2:
				case 3:
					{
						if (p + 2 > end)
							throw new InvalidDataException("ZIP pixels cut short");
						using (MemoryStream ms = new MemoryStream(data, (int)p + 2, (int)(end - p - 2)))
						using (DeflateStream z = new DeflateStream(ms, CompressionMode.Decompress))
						{
							int got = 0;
							while (got < o.Length)
							{
								int k = z.Read(o, got, o.Length - got);
								if (k <= 0)
									throw new InvalidDataException("ZIP pixels cut short");
								got += k;
							}
						}
						if (compression == 3)
							Unpredict(o, w, h * wanted, bytes);
						return o;
					}
				default:
					return null;
			}
		}

		/// <summary>Undoes ZIP prediction: each sample was stored as its difference from the one before it in its row.</summary>
		static void Unpredict(byte[] o, int w, int rows, int bytes)
		{
			for (int r = 0; r < rows; r++)
			{
				int s = r * w * bytes;
				if (bytes == 1)
				{
					for (int x = 1; x < w; x++)
						o[s + x] = (byte)(o[s + x] + o[s + x - 1]);
				}
				else
				{
					for (int x = 1; x < w; x++)
					{
						int i = s + x * 2;
						int v = ((o[i] << 8) | o[i + 1]) + ((o[i - 2] << 8) | o[i - 1]);
						o[i] = (byte)(v >> 8);
						o[i + 1] = (byte)v;
					}
				}
			}
		}

		/// <summary>Unpacks one PackBits row of n bytes at src into o at dst, length bytes long.</summary>
		void UnpackBits(long src, int n, byte[] o, long dst, int length)
		{
			long end = src + n;
			long d = dst, dEnd = dst + length;
			while (src < end && d < dEnd)
			{
				int b = (sbyte)data[src++];
				if (b >= 0)
				{
					int k = b + 1;
					if (src + k > end || d + k > dEnd)
						throw new InvalidDataException("an RLE row runs past its end");
					Buffer.BlockCopy(data, (int)src, o, (int)d, k);
					src += k;
					d += k;
				}
				else if (b != -128)
				{
					int k = 1 - b;
					if (src >= end || d + k > dEnd)
						throw new InvalidDataException("an RLE row runs past its end");
					byte v = data[src++];
					for (int i = 0; i < k; i++)
						o[d++] = v;
				}
			}
		}

		/// <summary>Samples as bytes: 8-bit ones as they are, 16-bit ones (big-endian) rounded to 8 bits.</summary>
		byte[] ToBytes(byte[] raw, int n)
		{
			if (Depth == 8)
				return raw.Length == n ? raw : Slice(raw, 0, n);
			byte[] o = new byte[n];
			for (int i = 0; i < n; i++)
				o[i] = (byte)((((raw[i * 2] << 8) | raw[i * 2 + 1]) + 128) / 257);
			return o;
		}

		/// <summary>A piece of an array.</summary>
		static byte[] Slice(byte[] a, long start, int length)
		{
			byte[] o = new byte[length];
			Buffer.BlockCopy(a, (int)start, o, 0, length);
			return o;
		}

		/// <summary>A colour mode's name, for notes.</summary>
		public static string ModeName(int mode)
		{
			switch (mode)
			{
				case 0: return "Bitmap";
				case 1: return "Grayscale";
				case 2: return "Indexed";
				case 3: return "RGB";
				case 4: return "CMYK";
				case 7: return "Multichannel";
				case 8: return "Duotone";
				case 9: return "Lab";
				default: return mode.ToString(System.Globalization.CultureInfo.InvariantCulture);
			}
		}

		/// <summary>Throws when fewer than n bytes are left.</summary>
		void Need(long n)
		{
			if (at + n > data.Length)
				throw new InvalidDataException("the file ends " + (at + n - data.Length) + " bytes early");
		}

		/// <summary>Moves on n bytes.</summary>
		void Skip(long n)
		{
			Need(n);
			at += n;
		}

		/// <summary>Reads a big-endian unsigned 16-bit number.</summary>
		int U16()
		{
			Need(2);
			int v = (data[at] << 8) | data[at + 1];
			at += 2;
			return v;
		}

		/// <summary>Reads a big-endian signed 16-bit number.</summary>
		int S16()
		{
			return (short)U16();
		}

		/// <summary>Reads a big-endian unsigned 32-bit number.</summary>
		uint U32()
		{
			Need(4);
			uint v = ((uint)data[at] << 24) | ((uint)data[at + 1] << 16) | ((uint)data[at + 2] << 8) | data[at + 3];
			at += 4;
			return v;
		}

		/// <summary>Reads a big-endian signed 32-bit number.</summary>
		int S32()
		{
			return (int)U32();
		}

		/// <summary>Reads a big-endian unsigned 64-bit number.</summary>
		ulong U64()
		{
			ulong hi = U32();
			return (hi << 32) | U32();
		}

		/// <summary>n bytes at p as ASCII.</summary>
		string Ascii(long p, int n)
		{
			if (p + n > data.Length)
				throw new InvalidDataException("the file ends early");
			return Encoding.ASCII.GetString(data, (int)p, n);
		}

		/// <summary>n bytes at p as Latin-1 (a layer's Pascal name).</summary>
		string Latin1(long p, int n)
		{
			if (p + n > data.Length)
				throw new InvalidDataException("the file ends early");
			StringBuilder sb = new StringBuilder(n);
			for (int i = 0; i < n; i++)
				sb.Append((char)data[p + i]);
			return sb.ToString();
		}
	}
}
