using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Lokr.Studio.Art.Aseprite
{
	/// <summary>A layer of an Aseprite file, as its layer chunk says.</summary>
	public sealed class AseLayer
	{
		/// <summary>An image layer.</summary>
		public const int ImageKind = 0;
		/// <summary>A group of layers.</summary>
		public const int GroupKind = 1;
		/// <summary>A tilemap layer (Aseprite 1.3).</summary>
		public const int TilemapKind = 2;

		/// <summary>Its index in the file (cels name their layer by it).</summary>
		public int Index;
		/// <summary>Its name.</summary>
		public string Name = "";
		/// <summary>ImageKind, GroupKind or TilemapKind (another number: a kind not known).</summary>
		public int Kind;
		/// <summary>Its flags (1 visible, 8 background, 64 reference).</summary>
		public int Flags;
		/// <summary>How deep it is in groups (0 at the top).</summary>
		public int ChildLevel;
		/// <summary>Its blend mode (0 Normal).</summary>
		public int BlendMode;
		/// <summary>Its opacity, 0 to 255 (255 when the file doesn't say).</summary>
		public int Opacity = 255;
		/// <summary>For a tilemap layer, the tileset it draws from.</summary>
		public int TilesetIndex;
		/// <summary>The group holding it, or null at the top.</summary>
		public AseLayer Parent;
		/// <summary>A group's layers, bottom first.</summary>
		public readonly List<AseLayer> Children = new List<AseLayer>();

		/// <summary>Whether its eye is open.</summary>
		public bool Visible { get { return (Flags & 1) != 0; } }
		/// <summary>Whether it is the Background layer (opaque, always at the bottom).</summary>
		public bool IsBackground { get { return (Flags & 8) != 0; } }
		/// <summary>Whether it is a reference layer (shown in Aseprite only, never exported).</summary>
		public bool IsReference { get { return (Flags & 64) != 0; } }
		/// <summary>Whether it and every group holding it are visible.</summary>
		public bool VisibleInHierarchy { get { return Visible && (Parent == null || Parent.VisibleInHierarchy); } }

		/// <summary>Its path in the layer panel ("Group / Layer").</summary>
		public string Path { get { return Parent == null ? Name : Parent.Path + " / " + Name; } }
	}

	/// <summary>A layer's cel on one frame: where it is, how opaque, and its pixels (a linked cel shares another frame's pixels).</summary>
	public sealed class AseCel
	{
		/// <summary>The layer's index.</summary>
		public int Layer;
		/// <summary>The frame it is on.</summary>
		public int Frame;
		/// <summary>Its left edge on the canvas.</summary>
		public int X;
		/// <summary>Its top edge on the canvas.</summary>
		public int Y;
		/// <summary>Its opacity, 0 to 255.</summary>
		public int Opacity = 255;
		/// <summary>How many layers later (or, below zero, earlier) it is drawn.</summary>
		public int ZIndex;
		/// <summary>Its width in pixels, or in tiles for a tilemap.</summary>
		public int Width;
		/// <summary>Its height in pixels, or in tiles for a tilemap.</summary>
		public int Height;
		/// <summary>Its pixels in the file's colour depth (RGBA 4 bytes, grey and alpha 2, an index 1), rows top to bottom; null for a tilemap.</summary>
		public byte[] Pixels;
		/// <summary>A tilemap's tiles, rows top to bottom; null for an image.</summary>
		public uint[] Tiles;
		/// <summary>The bits of a tile holding its index.</summary>
		public uint TileIdMask;
		/// <summary>The bit flipping a tile across.</summary>
		public uint XFlipMask;
		/// <summary>The bit flipping a tile up and down.</summary>
		public uint YFlipMask;
		/// <summary>The bit swapping a tile's axes.</summary>
		public uint DFlipMask;
		/// <summary>The frame whose pixels a linked cel shows, or -1.</summary>
		public int LinkedFrame = -1;
	}

	/// <summary>A tag: a named run of frames played one way, as an animation.</summary>
	public sealed class AseTag
	{
		/// <summary>Played first to last.</summary>
		public const int Forward = 0;
		/// <summary>Played last to first.</summary>
		public const int Reverse = 1;
		/// <summary>Played first to last, then back.</summary>
		public const int PingPong = 2;
		/// <summary>Played last to first, then back.</summary>
		public const int PingPongReverse = 3;

		/// <summary>Its first frame.</summary>
		public int From;
		/// <summary>Its last frame.</summary>
		public int To;
		/// <summary>Forward, Reverse, PingPong or PingPongReverse.</summary>
		public int Direction;
		/// <summary>How many times it plays (0: not said).</summary>
		public int Repeat;
		/// <summary>Its name.</summary>
		public string Name = "";
	}

	/// <summary>A slice's place from one frame on.</summary>
	public sealed class AseSliceKey
	{
		/// <summary>The frame it holds from.</summary>
		public int Frame;
		/// <summary>Its bounds on the canvas.</summary>
		public ArtRect Bounds;
		/// <summary>Whether it has a pivot point.</summary>
		public bool HasPivot;
		/// <summary>The pivot across from the slice's left edge.</summary>
		public int PivotX;
		/// <summary>The pivot down from the slice's top edge.</summary>
		public int PivotY;
	}

	/// <summary>A named slice (a rectangle the artist marks, with an optional pivot), keyed by frame.</summary>
	public sealed class AseSlice
	{
		/// <summary>Its name.</summary>
		public string Name = "";
		/// <summary>Its places, by the frame each holds from.</summary>
		public readonly List<AseSliceKey> Keys = new List<AseSliceKey>();

		/// <summary>Its place on a frame (the last key at or before it, else the first), or null when it has none.</summary>
		public AseSliceKey At(int frame)
		{
			AseSliceKey found = null;
			foreach (AseSliceKey k in Keys)
				if (k.Frame <= frame && (found == null || k.Frame >= found.Frame))
					found = k;
			return found ?? (Keys.Count > 0 ? Keys[0] : null);
		}
	}

	/// <summary>A tileset: tiles of one size stored in the file (tile 0 the empty one) or in another file.</summary>
	public sealed class AseTileset
	{
		/// <summary>Its id, as tilemap layers name it.</summary>
		public int Id;
		/// <summary>Its flags (1 in another file, 2 in this file, 4 tile 0 is empty).</summary>
		public int Flags;
		/// <summary>How many tiles it has.</summary>
		public int Count;
		/// <summary>A tile's width.</summary>
		public int TileWidth;
		/// <summary>A tile's height.</summary>
		public int TileHeight;
		/// <summary>Its tiles one under another, in the file's colour depth, or null when they aren't in the file.</summary>
		public byte[] Pixels;
		/// <summary>Its name.</summary>
		public string Name = "";
	}

	/// <summary>An Aseprite file (.aseprite, .ase) read whole from the official format (aseprite's docs/ase-file-specs.md): its header, frames and their durations, layers, cels (raw, compressed, linked, tilemaps), palettes, tags, slices and tilesets; user data, colour profiles and other chunks are skipped.</summary>
	public sealed class AseFile
	{
		/// <summary>The header's magic number.</summary>
		public const int Magic = 0xA5E0;
		/// <summary>A frame header's magic number.</summary>
		public const int FrameMagic = 0xF1FA;
		/// <summary>The header flag saying layers' opacity is valid.</summary>
		public const int FlagLayerOpacity = 1;
		/// <summary>The header flag saying groups are composited on their own first, with their opacity and blend mode.</summary>
		public const int FlagComposeGroups = 2;
		/// <summary>The header flag saying layers carry an id.</summary>
		public const int FlagLayerUuid = 4;

		/// <summary>The file's path.</summary>
		public readonly string Path;
		/// <summary>The file's name, as notes give it.</summary>
		public readonly string Name;
		/// <summary>The canvas width.</summary>
		public int Width;
		/// <summary>The canvas height.</summary>
		public int Height;
		/// <summary>Bits a pixel: 32 RGBA, 16 grey and alpha, 8 indexed.</summary>
		public int Depth;
		/// <summary>The header flags.</summary>
		public int Flags;
		/// <summary>For an indexed file, the palette entry that is transparent in layers other than the background.</summary>
		public int TransparentIndex;
		/// <summary>Each frame's duration in milliseconds.</summary>
		public int[] Durations = new int[0];
		/// <summary>The layers in file order (bottom first, each group before the layers in it).</summary>
		public readonly List<AseLayer> Layers = new List<AseLayer>();
		/// <summary>The layers at the top level, bottom first.</summary>
		public readonly List<AseLayer> Root = new List<AseLayer>();
		/// <summary>The tags in file order.</summary>
		public readonly List<AseTag> Tags = new List<AseTag>();
		/// <summary>The slices.</summary>
		public readonly List<AseSlice> Slices = new List<AseSlice>();
		/// <summary>The tilesets by id.</summary>
		public readonly Dictionary<int, AseTileset> Tilesets = new Dictionary<int, AseTileset>();
		/// <summary>What reading met that drawing doesn't (an unreadable cel).</summary>
		public readonly ArtNotes Notes = new ArtNotes();

		/// <summary>Each frame's cels by layer index (null where a layer has none).</summary>
		AseCel[][] cels = new AseCel[0][];
		/// <summary>The palette (RGBA entries) from each frame on.</summary>
		uint[][] palettes = new uint[0][];

		/// <summary>The bytes read.</summary>
		readonly byte[] data;
		/// <summary>Where reading is.</summary>
		int at;

		/// <summary>Bytes a pixel of the file's colour depth.</summary>
		public int BytesPerPixel { get { return Depth / 8; } }
		/// <summary>How many frames it has.</summary>
		public int FrameCount { get { return Durations.Length; } }
		/// <summary>Whether groups are drawn on their own first with their opacity (the header's flag, as the artist's Aseprite drew them).</summary>
		public bool ComposeGroups { get { return (Flags & FlagComposeGroups) != 0; } }
		/// <summary>Whether it is an indexed file.</summary>
		public bool Indexed { get { return Depth == 8; } }

		/// <summary>Opens and reads an Aseprite file; throws ArtReadException when it isn't a complete Aseprite file (one still being saved reads as incomplete).</summary>
		public static AseFile Open(string path)
		{
			return new AseFile(path, File.ReadAllBytes(path));
		}

		/// <summary>Reads an Aseprite file already in memory; throws ArtReadException when it isn't a complete Aseprite file.</summary>
		public AseFile(string path, byte[] bytes)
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
				if (e is ArtReadException || !(e is IndexOutOfRangeException || e is ArgumentException || e is InvalidDataException || e is IOException || e is OverflowException))
					throw;
				throw new ArtReadException(new ArtNote(ArtCode.AsepriteIncomplete, Name, "", "why", e.Message), e);
			}
		}

		/// <summary>A layer's cel on a frame, or null.</summary>
		public AseCel Cel(int frame, int layer)
		{
			if (frame < 0 || frame >= cels.Length || layer < 0 || layer >= cels[frame].Length)
				return null;
			return cels[frame][layer];
		}

		/// <summary>The palette in use on a frame (RGBA entries, red in the low byte).</summary>
		public uint[] Palette(int frame)
		{
			if (palettes.Length == 0)
				return new uint[0];
			return palettes[Math.Max(0, Math.Min(frame, palettes.Length - 1))];
		}

		/// <summary>The pixels a cel shows: its own, or for a linked cel those of the frame it links to.</summary>
		public AseCel Source(AseCel cel)
		{
			AseCel c = cel;
			for (int hops = 0; c != null && c.LinkedFrame >= 0 && hops < 0x10000; hops++)
				c = Cel(c.LinkedFrame, c.Layer);
			return c;
		}

		/// <summary>Reads the header, then every frame's chunks.</summary>
		void Parse()
		{
			if (data.Length < 128)
				throw Incomplete("the file is " + data.Length + " bytes, shorter than its header");
			int size = (int)U32();
			int magic = U16();
			if (magic != Magic)
				throw new ArtReadException(new ArtNote(ArtCode.AsepriteNotAseprite, Name, ""), null);
			if (size != data.Length)
				throw Incomplete("the header says " + size + " bytes, the file has " + data.Length);
			int frames = U16();
			Width = U16();
			Height = U16();
			Depth = U16();
			Flags = (int)U32();
			int speed = U16();
			at += 8;
			TransparentIndex = data[at];
			at = 128;
			if (Depth != 32 && Depth != 16 && Depth != 8)
				throw new ArtReadException(new ArtNote(ArtCode.AsepriteColorDepth, Name, "", "depth", Depth), null);
			if (Depth != 8)
				TransparentIndex = 0;
			if (Width < 1 || Height < 1)
				throw Incomplete("the canvas is " + Width + "x" + Height);
			Durations = new int[frames];
			cels = new AseCel[frames][];
			palettes = new uint[frames][];
			uint[] palette = new uint[0];
			bool newPalette = false;
			List<AseLayer> stack = new List<AseLayer>();
			for (int f = 0; f < frames; f++)
			{
				Durations[f] = speed;
				cels[f] = new AseCel[Layers.Count];
				int frameStart = at;
				Need(16);
				int frameSize = (int)U32();
				int frameMagic = U16();
				int oldChunks = U16();
				int duration = U16();
				at += 2;
				int newChunks = (int)U32();
				if (frameMagic != FrameMagic || frameSize < 16 || frameStart + frameSize > data.Length)
					throw Incomplete("frame " + f + " is damaged or cut short");
				if (duration > 0)
					Durations[f] = duration;
				int chunks = oldChunks == 0xFFFF && newChunks > oldChunks ? newChunks : oldChunks;
				int frameEnd = frameStart + frameSize;
				for (int c = 0; c < chunks && at < frameEnd; c++)
				{
					int chunkStart = at;
					Need(6);
					int chunkSize = (int)U32();
					int type = U16();
					int chunkEnd = chunkStart + chunkSize;
					if (chunkSize < 6 || chunkEnd > frameEnd)
						throw Incomplete("a chunk of frame " + f + " runs past its end");
					switch (type)
					{
						case 0x0004:
							if (!newPalette)
								palette = OldPalette(palette, false);
							break;
						case 0x000B:
						case 0x0011:
							if (!newPalette)
								palette = OldPalette(palette, true);
							break;
						case 0x2019:
							palette = NewPalette(palette);
							newPalette = true;
							break;
						case 0x2004:
							ReadLayer(stack);
							if (cels[f].Length < Layers.Count)
								Array.Resize(ref cels[f], Layers.Count);
							break;
						case 0x2005:
							ReadCel(f, chunkEnd);
							break;
						case 0x2018:
							ReadTags(chunkEnd);
							break;
						case 0x2022:
							ReadSlice(chunkEnd);
							break;
						case 0x2023:
							ReadTileset(chunkEnd);
							break;
					}
					at = chunkEnd;
				}
				palettes[f] = palette;
				at = frameEnd;
			}
		}

		/// <summary>An old palette chunk (0x0004 with 8-bit colours, 0x0011 with 6-bit ones): packets of colours, each after skipping entries.</summary>
		uint[] OldPalette(uint[] previous, bool sixBits)
		{
			uint[] pal = (uint[])previous.Clone();
			int packets = U16();
			int skip = 0;
			for (int p = 0; p < packets; p++)
			{
				skip += data[at++];
				int count = data[at++];
				if (count == 0)
					count = 256;
				if (pal.Length < skip + count)
					Array.Resize(ref pal, skip + count);
				for (int i = skip; i < skip + count; i++)
				{
					int r = data[at++], g = data[at++], b = data[at++];
					if (sixBits)
					{
						r = (r << 2) | (r >> 4);
						g = (g << 2) | (g >> 4);
						b = (b << 2) | (b >> 4);
					}
					pal[i] = Rgba(r, g, b, 255);
				}
			}
			return pal;
		}

		/// <summary>The palette chunk (0x2019): a new size and the entries from one index to another, alpha included.</summary>
		uint[] NewPalette(uint[] previous)
		{
			uint[] pal = (uint[])previous.Clone();
			int newSize = (int)U32();
			int from = (int)U32();
			int to = (int)U32();
			at += 8;
			if (newSize > 0x1000000)
				throw Incomplete("a palette of " + newSize + " colours");
			if (newSize > 0)
				Array.Resize(ref pal, newSize);
			from = Math.Max(0, from);
			to = Math.Min(to, pal.Length - 1);
			for (int i = from; i <= to; i++)
			{
				int flags = U16();
				int r = data[at++], g = data[at++], b = data[at++], a = data[at++];
				pal[i] = Rgba(r, g, b, a);
				if ((flags & 1) != 0)
					String();
			}
			return pal;
		}

		/// <summary>A layer chunk: its kind, flags, place in the groups, blend mode, opacity and name.</summary>
		void ReadLayer(List<AseLayer> stack)
		{
			AseLayer layer = new AseLayer { Index = Layers.Count };
			layer.Flags = U16();
			layer.Kind = U16();
			layer.ChildLevel = U16();
			at += 4;
			int blend = U16();
			int opacity = data[at++];
			at += 3;
			layer.Name = String();
			if (layer.Kind == AseLayer.TilemapKind)
				layer.TilesetIndex = (int)U32();
			bool hasBlend = layer.Kind != AseLayer.GroupKind || ComposeGroups;
			if (hasBlend && !layer.IsBackground)
			{
				layer.BlendMode = blend;
				if ((Flags & FlagLayerOpacity) != 0)
					layer.Opacity = opacity;
			}
			int level = Math.Max(0, Math.Min(layer.ChildLevel, stack.Count));
			while (stack.Count > level)
				stack.RemoveAt(stack.Count - 1);
			AseLayer parent = level > 0 ? stack[level - 1] : null;
			if (parent != null && parent.Kind != AseLayer.GroupKind)
				parent = null;
			layer.Parent = parent;
			if (parent != null)
				parent.Children.Add(layer);
			else
				Root.Add(layer);
			stack.Add(layer);
			Layers.Add(layer);
		}

		/// <summary>A cel chunk: raw or compressed pixels, a link to another frame's cel, or a compressed tilemap.</summary>
		void ReadCel(int frame, int chunkEnd)
		{
			AseCel cel = new AseCel { Frame = frame };
			cel.Layer = U16();
			cel.X = (short)U16();
			cel.Y = (short)U16();
			cel.Opacity = data[at++];
			int type = U16();
			cel.ZIndex = (short)U16();
			at += 5;
			if (cel.Layer < 0 || cel.Layer >= Layers.Count)
				return;
			AseLayer layer = Layers[cel.Layer];
			if (layer.Kind == AseLayer.GroupKind)
				return;
			switch (type)
			{
				case 0:
					cel.Width = U16();
					cel.Height = U16();
					int rawSize = cel.Width * cel.Height * BytesPerPixel;
					Need(rawSize);
					cel.Pixels = new byte[rawSize];
					Buffer.BlockCopy(data, at, cel.Pixels, 0, rawSize);
					break;
				case 1:
					cel.LinkedFrame = U16();
					if (Cel(cel.LinkedFrame, cel.Layer) == null || cel.LinkedFrame >= frame)
						return;
					break;
				case 2:
					cel.Width = U16();
					cel.Height = U16();
					cel.Pixels = Inflate(at, chunkEnd - at, cel.Width * cel.Height * BytesPerPixel);
					break;
				case 3:
					cel.Width = U16();
					cel.Height = U16();
					int bits = U16();
					cel.TileIdMask = U32();
					cel.XFlipMask = U32();
					cel.YFlipMask = U32();
					cel.DFlipMask = U32();
					at += 10;
					if (bits != 32 && bits != 16 && bits != 8)
					{
						Notes.Add(ArtCode.AsepriteCelUnreadable, Name, layer.Path, "frame", frame);
						return;
					}
					byte[] raw = Inflate(at, chunkEnd - at, cel.Width * cel.Height * (bits / 8));
					cel.Tiles = new uint[cel.Width * cel.Height];
					for (int i = 0; i < cel.Tiles.Length; i++)
						cel.Tiles[i] = bits == 32 ? BitConverter.ToUInt32(raw, i * 4) : bits == 16 ? BitConverter.ToUInt16(raw, i * 2) : raw[i];
					break;
				default:
					Notes.Add(ArtCode.AsepriteCelUnreadable, Name, layer.Path, "frame", frame);
					return;
			}
			if (cel.Width < 0 || cel.Height < 0)
				return;
			cels[frame][cel.Layer] = cel;
		}

		/// <summary>The tags chunk: each tag's frames, direction, repeats and name.</summary>
		void ReadTags(int chunkEnd)
		{
			int count = U16();
			at += 8;
			Tags.Clear();
			for (int i = 0; i < count && at < chunkEnd; i++)
			{
				AseTag tag = new AseTag();
				tag.From = U16();
				tag.To = U16();
				tag.Direction = data[at++];
				if (tag.Direction > AseTag.PingPongReverse)
					tag.Direction = AseTag.Forward;
				tag.Repeat = U16();
				at += 6 + 3 + 1;
				tag.Name = String();
				Tags.Add(tag);
			}
		}

		/// <summary>A slice chunk: its name and its keys (bounds and pivot per frame).</summary>
		void ReadSlice(int chunkEnd)
		{
			int keys = (int)U32();
			int flags = (int)U32();
			at += 4;
			AseSlice slice = new AseSlice { Name = String() };
			for (int i = 0; i < keys && at < chunkEnd; i++)
			{
				AseSliceKey k = new AseSliceKey();
				k.Frame = (int)U32();
				int x = (int)U32(), y = (int)U32();
				int w = (int)U32(), h = (int)U32();
				k.Bounds = new ArtRect(x, y, w, h);
				if ((flags & 1) != 0)
					at += 16;
				if ((flags & 2) != 0)
				{
					k.HasPivot = true;
					k.PivotX = (int)U32();
					k.PivotY = (int)U32();
				}
				slice.Keys.Add(k);
			}
			Slices.Add(slice);
		}

		/// <summary>A tileset chunk: its tiles' size and count and, when they are in this file, their pixels.</summary>
		void ReadTileset(int chunkEnd)
		{
			AseTileset ts = new AseTileset();
			ts.Id = (int)U32();
			ts.Flags = (int)U32();
			ts.Count = (int)U32();
			ts.TileWidth = U16();
			ts.TileHeight = U16();
			at += 2 + 14;
			ts.Name = String();
			if ((ts.Flags & 1) != 0)
				at += 8;
			if ((ts.Flags & 2) != 0 && ts.Count > 0 && ts.TileWidth > 0 && ts.TileHeight > 0)
			{
				int length = (int)U32();
				ts.Pixels = Inflate(at, Math.Min(length, chunkEnd - at), ts.TileWidth * ts.TileHeight * ts.Count * BytesPerPixel);
			}
			Tilesets[ts.Id] = ts;
		}

		/// <summary>Inflates zlib data (its two-byte header skipped) into exactly so many bytes; throws when it holds fewer.</summary>
		byte[] Inflate(int offset, int length, int expected)
		{
			if (length < 2 || offset + length > data.Length)
				throw Incomplete("compressed pixels are cut short");
			byte[] o = new byte[expected];
			using (DeflateStream d = new DeflateStream(new MemoryStream(data, offset + 2, length - 2, false), CompressionMode.Decompress))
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
					throw Incomplete("compressed pixels are cut short");
			}
			return o;
		}

		/// <summary>An RGBA colour packed with red in the low byte.</summary>
		public static uint Rgba(int r, int g, int b, int a)
		{
			return (uint)(r | g << 8 | b << 16 | a << 24);
		}

		/// <summary>The note that the file isn't complete, as an exception.</summary>
		ArtReadException Incomplete(string why)
		{
			return new ArtReadException(new ArtNote(ArtCode.AsepriteIncomplete, Name, "", "why", why), null);
		}

		/// <summary>Throws unless so many more bytes are there.</summary>
		void Need(int count)
		{
			if (count < 0 || at + count > data.Length)
				throw Incomplete("the file ends early");
		}

		/// <summary>A little-endian 16-bit value.</summary>
		int U16()
		{
			Need(2);
			int v = data[at] | data[at + 1] << 8;
			at += 2;
			return v;
		}

		/// <summary>A little-endian 32-bit value.</summary>
		uint U32()
		{
			Need(4);
			uint v = (uint)(data[at] | data[at + 1] << 8 | data[at + 2] << 16 | data[at + 3] << 24);
			at += 4;
			return v;
		}

		/// <summary>A string: a 16-bit length and that many UTF-8 bytes.</summary>
		string String()
		{
			int length = U16();
			Need(length);
			string s = Encoding.UTF8.GetString(data, at, length);
			at += length;
			return s;
		}
	}
}
