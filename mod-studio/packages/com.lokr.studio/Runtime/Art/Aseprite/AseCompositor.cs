using System;
using System.Collections.Generic;

namespace Lokr.Studio.Art.Aseprite
{
	/// <summary>Draws an Aseprite file's frames as Aseprite draws them (its render plan and its integer Normal blending, render.cpp and blend_funcs.cpp): the Background layer first, then the rest bottom to top, each cel at its layer's and its own opacity, cels moved by their z-index, groups drawn on their own first only when the file says so (otherwise their opacity isn't used, as in Aseprite), indexed colours through the frame's palette with the transparent entry left out, grey as grey, tilemaps from their tilesets with flips; hidden layers, reference layers and those left out are not drawn; other blend modes are drawn as Normal and noted.</summary>
	public sealed class AseCompositor
	{
		/// <summary>One thing to draw: a layer (or a group drawn on its own) and its cel on the frame.</summary>
		struct Item
		{
			/// <summary>Its place in drawing order.</summary>
			public int Order;
			/// <summary>The layer.</summary>
			public AseLayer Layer;
			/// <summary>Its cel on the frame, or null.</summary>
			public AseCel Cel;
			/// <summary>The cel's z-index (0 without one).</summary>
			public int ZIndex { get { return Cel != null ? Cel.ZIndex : 0; } }
		}

		/// <summary>Aseprite's blend modes by number, for notes.</summary>
		static readonly string[] BlendNames = { "Normal", "Multiply", "Screen", "Overlay", "Darken", "Lighten", "Color Dodge", "Color Burn", "Hard Light", "Soft Light", "Difference", "Exclusion", "Hue", "Saturation", "Color", "Luminosity", "Addition", "Subtract", "Divide" };

		/// <summary>The file drawn.</summary>
		public readonly AseFile File;
		/// <summary>What drawing met (blend modes not drawn, tilesets missing).</summary>
		public readonly ArtNotes Notes = new ArtNotes();
		/// <summary>Leave the Background layer out (a character is drawn on the battlefield).</summary>
		public bool SkipBackground;
		/// <summary>Layers left out besides hidden and reference ones (guides).</summary>
		public readonly HashSet<AseLayer> LeftOut = new HashSet<AseLayer>();

		/// <summary>A compositor of a file.</summary>
		public AseCompositor(AseFile file)
		{
			File = file;
		}

		/// <summary>The name of a blend mode by its number.</summary>
		public static string BlendName(int mode)
		{
			return mode >= 0 && mode < BlendNames.Length ? BlendNames[mode] : "#" + mode;
		}

		/// <summary>Whether a layer is drawn: visible with every group holding it, not a reference layer, not left out, and not the Background when that is left out.</summary>
		public bool Drawn(AseLayer layer)
		{
			for (AseLayer l = layer; l != null; l = l.Parent)
				if (!l.Visible || l.IsReference || LeftOut.Contains(l))
					return false;
			return !(SkipBackground && layer.IsBackground);
		}

		/// <summary>Draws one frame as a picture of the whole canvas.</summary>
		public ArtImage Render(int frame)
		{
			uint[] canvas = new uint[File.Width * File.Height];
			uint[] palette = File.Palette(frame);
			if (File.Indexed && !SkipBackground)
			{
				foreach (AseLayer l in File.Layers)
					if (l.IsBackground && l.VisibleInHierarchy)
					{
						uint bg = File.TransparentIndex < palette.Length ? palette[File.TransparentIndex] : 0;
						for (int i = 0; i < canvas.Length; i++)
							canvas[i] = bg;
						break;
					}
			}
			List<Item> plan = File.ComposeGroups ? Plan(new List<AseLayer> { null }, frame) : Plan(File.Root, frame);
			DrawPlan(plan, canvas, frame, palette, true);
			DrawPlan(plan, canvas, frame, palette, false);
			ArtImage img = new ArtImage(File.Width, File.Height);
			byte[] p = img.Rgba;
			for (int i = 0; i < canvas.Length; i++)
			{
				uint c = canvas[i];
				p[i * 4] = (byte)c;
				p[i * 4 + 1] = (byte)(c >> 8);
				p[i * 4 + 2] = (byte)(c >> 16);
				p[i * 4 + 3] = (byte)(c >> 24);
			}
			return img;
		}

		/// <summary>The render plan of some layers (null for the whole sprite, a group of its own): each layer numbered in order, groups opened unless drawn on their own, moved by their cels' z-index, those not drawn taken out.</summary>
		List<Item> Plan(List<AseLayer> layers, int frame)
		{
			List<Item> items = new List<Item>();
			int order = 0;
			foreach (AseLayer l in layers)
				Add(items, l, frame, ref order);
			bool z = false;
			foreach (Item i in items)
				if (i.ZIndex != 0)
					z = true;
			if (z)
			{
				for (int i = 0; i < items.Count; i++)
				{
					Item it = items[i];
					it.Order += it.ZIndex;
					items[i] = it;
				}
				List<KeyValuePair<int, Item>> keyed = new List<KeyValuePair<int, Item>>();
				for (int i = 0; i < items.Count; i++)
					keyed.Add(new KeyValuePair<int, Item>(i, items[i]));
				keyed.Sort((a, b) =>
				{
					int c = a.Value.Order.CompareTo(b.Value.Order);
					if (c == 0)
						c = a.Value.ZIndex.CompareTo(b.Value.ZIndex);
					return c != 0 ? c : a.Key.CompareTo(b.Key);
				});
				items.Clear();
				foreach (KeyValuePair<int, Item> kv in keyed)
					items.Add(kv.Value);
			}
			items.RemoveAll(i => i.Layer != null && !Drawn(i.Layer));
			return items;
		}

		/// <summary>Adds a layer to a plan (null: the whole sprite as one group); a group is opened into its layers unless groups are drawn on their own.</summary>
		void Add(List<Item> items, AseLayer layer, int frame, ref int order)
		{
			order++;
			bool group = layer == null || layer.Kind == AseLayer.GroupKind;
			if (group && !File.ComposeGroups)
			{
				foreach (AseLayer child in layer == null ? File.Root : layer.Children)
					Add(items, child, frame, ref order);
				return;
			}
			items.Add(new Item { Order = order, Layer = layer, Cel = layer == null || group ? null : File.Cel(frame, layer.Index) });
		}

		/// <summary>Draws a plan's Background layers (background) or its other layers onto a canvas.</summary>
		void DrawPlan(List<Item> plan, uint[] canvas, int frame, uint[] palette, bool background)
		{
			foreach (Item item in plan)
			{
				AseLayer layer = item.Layer;
				if (layer == null || layer.Kind == AseLayer.GroupKind)
				{
					List<Item> sub = Plan(layer == null ? File.Root : layer.Children, frame);
					uint[] own = new uint[canvas.Length];
					DrawPlan(sub, own, frame, palette, background);
					int opacity = layer == null ? 255 : layer.Opacity;
					if (layer != null && layer.BlendMode != 0)
						Notes.Add(ArtCode.AsepriteGroupBlendMode, File.Name, layer.Path, "mode", BlendName(layer.BlendMode));
					for (int i = 0; i < canvas.Length; i++)
						if (own[i] != 0)
							canvas[i] = Normal(canvas[i], own[i], opacity);
					continue;
				}
				if (layer.IsBackground != background || item.Cel == null)
					continue;
				if (layer.Kind != AseLayer.ImageKind && layer.Kind != AseLayer.TilemapKind)
					continue;
				int alpha = Mul(item.Cel.Opacity, layer.Opacity);
				if (layer.BlendMode != 0)
					Notes.Add(ArtCode.AsepriteBlendMode, File.Name, layer.Path, "mode", BlendName(layer.BlendMode));
				AseCel cel = item.Cel;
				AseCel pixels = File.Source(cel);
				if (pixels == null)
					continue;
				if (pixels.Tiles != null)
					DrawTiles(canvas, layer, cel, pixels, palette, alpha);
				else if (pixels.Pixels != null)
					DrawImage(canvas, pixels.Pixels, pixels.Width, pixels.Height, cel.X, cel.Y, palette, alpha, 0, 0, pixels.Width, false, false, false);
			}
		}

		/// <summary>Draws a tilemap cel: each tile but the empty one from the layer's tileset, at its place on the cel's grid, flipped as the tile says.</summary>
		void DrawTiles(uint[] canvas, AseLayer layer, AseCel cel, AseCel tiles, uint[] palette, int alpha)
		{
			AseTileset ts;
			if (!File.Tilesets.TryGetValue(layer.TilesetIndex, out ts) || ts.Pixels == null)
			{
				Notes.Add(ArtCode.AsepriteTilesetMissing, File.Name, layer.Path);
				return;
			}
			int shift = 0;
			uint mask = tiles.TileIdMask;
			while (mask != 0 && (mask & 1) == 0)
			{
				mask >>= 1;
				shift++;
			}
			bool zeroIsEmpty = (ts.Flags & 4) != 0;
			uint oldEmpty = tiles.TileIdMask >> shift;
			for (int v = 0; v < tiles.Height; v++)
				for (int u = 0; u < tiles.Width; u++)
				{
					uint t = tiles.Tiles[v * tiles.Width + u];
					uint id = (t & tiles.TileIdMask) >> shift;
					if ((zeroIsEmpty && id == 0) || (!zeroIsEmpty && id == oldEmpty) || id >= ts.Count)
						continue;
					bool xf = tiles.XFlipMask != 0 && (t & tiles.XFlipMask) == tiles.XFlipMask;
					bool yf = tiles.YFlipMask != 0 && (t & tiles.YFlipMask) == tiles.YFlipMask;
					bool df = tiles.DFlipMask != 0 && (t & tiles.DFlipMask) == tiles.DFlipMask;
					DrawImage(canvas, ts.Pixels, ts.TileWidth, ts.TileHeight, cel.X + u * ts.TileWidth, cel.Y + v * ts.TileHeight, palette, alpha, 0, (int)id * ts.TileHeight, ts.TileWidth, xf, yf, df);
				}
		}

		/// <summary>Blends a picture in the file's colour depth (width by height, read from a source of the given row width starting at row sy0) onto the canvas at x, y, skipping the transparent colour, flipped across, up and down or on its diagonal as a tile can be.</summary>
		void DrawImage(uint[] canvas, byte[] src, int width, int height, int x, int y, uint[] palette, int alpha, int sx0, int sy0, int stride, bool xflip, bool yflip, bool dflip)
		{
			int depth = File.Depth;
			int bpp = depth / 8;
			uint maskIndex = (uint)File.TransparentIndex;
			int least = Math.Min(width, height);
			int cw = File.Width, ch = File.Height;
			for (int row = 0; row < height; row++)
			{
				int dy = y + row;
				if (dy < 0 || dy >= ch)
					continue;
				for (int col = 0; col < width; col++)
				{
					int dx = x + col;
					if (dx < 0 || dx >= cw)
						continue;
					int px = xflip ? width - 1 - col : col;
					int py = yflip ? height - 1 - row : row;
					if (dflip)
					{
						int s = px;
						px = py;
						py = s;
						if (px >= least || py >= least)
							continue;
					}
					int o = ((sy0 + py) * stride + sx0 + px) * bpp;
					uint color;
					if (depth == 32)
					{
						color = (uint)(src[o] | src[o + 1] << 8 | src[o + 2] << 16 | src[o + 3] << 24);
						if (color == 0)
							continue;
					}
					else if (depth == 16)
					{
						int value = src[o], a = src[o + 1];
						if (value == 0 && a == 0)
							continue;
						color = AseFile.Rgba(value, value, value, a);
					}
					else
					{
						uint index = src[o];
						if (index == maskIndex)
							continue;
						color = index < palette.Length ? palette[index] : 0;
					}
					int at = dy * cw + dx;
					canvas[at] = Normal(canvas[at], color, alpha);
				}
			}
		}

		/// <summary>Aseprite's MUL_UN8: a times b over 255, rounded as pixman rounds.</summary>
		public static int Mul(int a, int b)
		{
			int t = a * b + 0x80;
			return ((t >> 8) + t) >> 8;
		}

		/// <summary>Aseprite's Normal blend (rgba_blender_normal): src over backdrop at an opacity, straight alpha, in its integer steps.</summary>
		public static uint Normal(uint backdrop, uint src, int opacity)
		{
			if ((backdrop & 0xFF000000u) == 0)
			{
				int a = Mul((int)(src >> 24), opacity);
				return (src & 0x00FFFFFFu) | (uint)a << 24;
			}
			if ((src & 0xFF000000u) == 0)
				return backdrop;
			int br = (int)(backdrop & 0xFF), bg = (int)(backdrop >> 8 & 0xFF), bb = (int)(backdrop >> 16 & 0xFF), ba = (int)(backdrop >> 24);
			int sr = (int)(src & 0xFF), sg = (int)(src >> 8 & 0xFF), sb = (int)(src >> 16 & 0xFF);
			int sa = Mul((int)(src >> 24), opacity);
			int ra = sa + ba - Mul(ba, sa);
			int rr = br + (sr - br) * sa / ra;
			int rg = bg + (sg - bg) * sa / ra;
			int rb = bb + (sb - bb) * sa / ra;
			return AseFile.Rgba(rr, rg, rb, ra);
		}
	}
}
