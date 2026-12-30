using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Lokr.Studio.Art.Krita
{
	/// <summary>Draws a .kra file's layers into one picture at a given frame, the way Krita's Normal blend does for 8-bit RGBA.</summary>
	public sealed class KraCompositor
	{
		/// <summary>The file drawn.</summary>
		readonly KraFile file;
		/// <summary>Tile lookups by device, for layers with a filled default pixel.</summary>
		readonly Dictionary<KraPaintDevice, Dictionary<long, KraTile>> indexes = new Dictionary<KraPaintDevice, Dictionary<long, KraTile>>();
		/// <summary>What drawing met, each about its layer, once each, in the order met.</summary>
		public readonly ArtNotes Notes = new ArtNotes();
		/// <summary>Blend tiles on several threads.</summary>
		public bool Parallel = true;
		/// <summary>Leave out the canvas's background colour and a bottom layer that only fills the canvas with one colour (a character drawn for the battlefield wants neither), each with a note; off, the canvas is drawn as Krita draws it.</summary>
		public bool SkipBackground;

		/// <summary>Draws the given file.</summary>
		public KraCompositor(KraFile file)
		{
			this.file = file;
		}

		/// <summary>The whole canvas at a frame with every visible layer.</summary>
		public ArtImage Render(int time)
		{
			return Render(time, null);
		}

		/// <summary>The whole canvas at a frame, drawing only the top-level layers include accepts (all when null).</summary>
		public ArtImage Render(int time, Func<KraNode, bool> include)
		{
			KraDocument doc = file.Document;
			ArtImage image = new ArtImage(doc.Width, doc.Height);
			if (doc.Background[3] != 0)
			{
				if (SkipBackground)
					Notes.Add(new ArtNote(ArtCode.KritaCanvasColorLeftOut, file.Name, ""));
				else
					Fill(image.Rgba, doc.Background);
			}
			DrawChildren(doc.Root, image.Rgba, time, include);
			return image;
		}

		/// <summary>Whether a node is the background SkipBackground leaves out: the lowest visible top-level layer, a still paint layer without masks whose pixels are one opaque colour everywhere (no tiles, a filled default pixel); one filled everywhere but painted on too is kept, with a note (the frames are then the canvas's size).</summary>
		bool IsBackground(KraNode n)
		{
			if (!SkipBackground || n.Parent != file.Document.Root || n.Kind != KraNodeKind.Paint || n.IsAnimated || n.Masks.Count > 0)
				return false;
			foreach (KraNode c in n.Parent.Children)
			{
				if (c == n)
					break;
				if (c.Visible && c.Opacity > 0)
					return false;
			}
			KraPaintDevice dev = file.Pixels(n, null);
			if (dev.HasOpaqueDefault && dev.Tiles.Count > 0)
				Warn(n, ArtCode.KritaFilledLayer);
			return dev.Tiles.Count == 0 && dev.HasOpaqueDefault;
		}

		/// <summary>A string that changes whenever what Render would draw at a frame changes (the pixel files showing), to find held frames without drawing them.</summary>
		public string FrameKey(int time, Func<KraNode, bool> include)
		{
			System.Text.StringBuilder sb = new System.Text.StringBuilder();
			KeyOf(file.Document.Root, time, include, sb);
			return sb.ToString();
		}

		/// <summary>Appends the pixel files a group's visible layers show at a frame.</summary>
		void KeyOf(KraNode group, int time, Func<KraNode, bool> include, System.Text.StringBuilder sb)
		{
			foreach (KraNode c in group.Children)
			{
				if (!c.Visible || (include != null && !include(c)))
					continue;
				if (c.Kind == KraNodeKind.Group)
				{
					sb.Append('[');
					KeyOf(c, time, null, sb);
					sb.Append(']');
				}
				else if (c.Kind == KraNodeKind.Paint)
				{
					KraKeyframe k = c.KeyframeAt(time);
					sb.Append(k != null ? k.Frame : c.IsAnimated ? "-" : c.FileName).Append(';');
				}
				else if (c.Kind == KraNodeKind.Clone)
				{
					KraNode src = Source(c);
					KraKeyframe k = src != null ? src.KeyframeAt(time) : null;
					sb.Append("clone:").Append(k != null ? k.Frame : src != null ? src.FileName : "").Append(';');
				}
			}
		}

		/// <summary>Records a note about a node once.</summary>
		void Warn(KraNode n, ArtCode code, params object[] values)
		{
			Notes.Add(new ArtNote(code, file.Name, n.Path, values));
		}

		/// <summary>Draws a group's visible children, bottom first, onto dst (canvas-sized RGBA8).</summary>
		void DrawChildren(KraNode group, byte[] dst, int time, Func<KraNode, bool> include)
		{
			KraDocument doc = file.Document;
			foreach (KraNode c in group.Children)
			{
				if (!c.Visible || (include != null && !include(c)))
					continue;
				if (c.Opacity == 0)
					continue;
				if (IsBackground(c))
				{
					Warn(c, ArtCode.KritaBackgroundLeftOut);
					continue;
				}
				if (c.CompositeOp != "normal" && c.CompositeOp != "" && c.Kind != KraNodeKind.Group)
					Warn(c, ArtCode.KritaBlendMode, "mode", c.CompositeOp);
				if (c.OtherChannels.Count > 0)
					Warn(c, ArtCode.KritaKeyframeChannels, "channels", string.Join(", ", c.OtherChannels.ToArray()));
				foreach (KraNode m in c.Masks)
				{
					if (m.Kind == KraNodeKind.SelectionMask || !m.Visible)
						continue;
					if (m.Kind != KraNodeKind.TransparencyMask)
						Warn(c, ArtCode.KritaMaskIgnored, "mask", m.Name);
					else if (!string.IsNullOrEmpty(m.KeyframesFile))
						Warn(c, ArtCode.KritaMaskAnimated, "mask", m.Name);
				}
				float opacity = c.Opacity / 255f;
				switch (c.Kind)
				{
					case KraNodeKind.Paint:
						DrawPaint(c, c, 0, 0, dst, time, opacity);
						break;
					case KraNodeKind.Group:
						if (c.CompositeOp != "normal" && c.CompositeOp != "")
							Warn(c, ArtCode.KritaGroupBlendMode, "mode", c.CompositeOp);
						if (c.PassThrough)
						{
							if (c.Opacity != 255)
								Warn(c, ArtCode.KritaPassThroughOpacity, "percent", (int)Math.Round(c.Opacity * 100.0 / 255));
							DrawChildren(c, dst, time, null);
							break;
						}
						byte[] buf = new byte[doc.Width * doc.Height * 4];
						DrawChildren(c, buf, time, null);
						ApplyMasks(c, buf, 0, 0);
						BlendWhole(buf, dst, opacity);
						break;
					case KraNodeKind.Clone:
						KraNode src = Source(c);
						if (src == null || src.Kind != KraNodeKind.Paint)
						{
							Warn(c, ArtCode.KritaCloneUnreadable, "source", c.CloneFrom);
							break;
						}
						Warn(c, ArtCode.KritaCloneDrawn, "source", src.Path);
						DrawPaint(src, c, c.X, c.Y, dst, time, opacity);
						break;
					case KraNodeKind.Vector:
						if (HasVectorContent(c))
							Warn(c, ArtCode.KritaVectorLayer);
						break;
					case KraNodeKind.Filter:
						Warn(c, ArtCode.KritaFilterLayer);
						break;
					case KraNodeKind.Fill:
						Warn(c, ArtCode.KritaFillLayer);
						break;
					case KraNodeKind.File:
						Warn(c, ArtCode.KritaFileLayer);
						break;
					default:
						Warn(c, ArtCode.KritaUnknownLayer, "type", c.NodeType);
						break;
				}
			}
		}

		/// <summary>Draws a paint layer's pixels at a frame: an animated layer's keyframe at that keyframe's own offset (it replaces the layer's), a still layer at the layer's offset, plus an extra offset (a clone layer's).</summary>
		void DrawPaint(KraNode pixelsOf, KraNode about, int extraX, int extraY, byte[] dst, int time, float opacity)
		{
			KraKeyframe k = pixelsOf.KeyframeAt(time);
			string name = k != null ? k.Frame : pixelsOf.FileName;
			int x = (k != null ? k.OffsetX : pixelsOf.X) + extraX;
			int y = (k != null ? k.OffsetY : pixelsOf.Y) + extraY;
			if (pixelsOf.IsAnimated && k == null)
				return;
			KraPaintDevice dev = file.Pixels(pixelsOf, name);
			foreach (ArtNote problem in dev.Problems)
				Notes.Add(problem.About(file.Name, about.Path));
			if (!HasTransparencyMask(pixelsOf))
			{
				BlendDevice(dev, x, y, dst, opacity);
				return;
			}
			byte[] buf = new byte[file.Document.Width * file.Document.Height * 4];
			BlendDevice(dev, x, y, buf, 1f);
			ApplyMasks(pixelsOf, buf, extraX, extraY);
			BlendWhole(buf, dst, opacity);
		}

		/// <summary>True when a layer has a visible transparency mask.</summary>
		static bool HasTransparencyMask(KraNode n)
		{
			foreach (KraNode m in n.Masks)
				if (m.Kind == KraNodeKind.TransparencyMask && m.Visible)
					return true;
			return false;
		}

		/// <summary>Multiplies a canvas-sized buffer's alpha by each of a layer's visible transparency masks (moved by an extra offset, a clone layer's), the way Krita's 8-bit alpha multiply rounds.</summary>
		void ApplyMasks(KraNode layer, byte[] buf, int extraX, int extraY)
		{
			KraDocument doc = file.Document;
			foreach (KraNode m in layer.Masks)
			{
				if (m.Kind != KraNodeKind.TransparencyMask || !m.Visible)
					continue;
				KraPaintDevice mask = file.Pixels(m.FileName + ".pixelselection", "ALPHA", false);
				byte[] cover = new byte[doc.Width * doc.Height * 4];
				BlendDevice(mask, m.X + extraX, m.Y + extraY, cover, 1f, true);
				Action<int> row = y =>
				{
					for (int i = y * doc.Width * 4 + 3, end = i + doc.Width * 4; i < end; i += 4)
					{
						int c = buf[i] * cover[i] + 0x80;
						buf[i] = (byte)(((c >> 8) + c) >> 8);
					}
				};
				if (Parallel)
					System.Threading.Tasks.Parallel.For(0, doc.Height, row);
				else
					for (int y = 0; y < doc.Height; y++)
						row(y);
			}
		}

		/// <summary>The layer a clone layer shows, or null.</summary>
		KraNode Source(KraNode clone)
		{
			KraNode n = string.IsNullOrEmpty(clone.CloneFromUuid) ? null : file.Document.FindByUuid(clone.CloneFromUuid);
			return n ?? (string.IsNullOrEmpty(clone.CloneFrom) ? null : file.Document.FindByName(clone.CloneFrom));
		}

		/// <summary>True when a vector layer's SVG holds any shape.</summary>
		bool HasVectorContent(KraNode n)
		{
			byte[] svg = file.ReadEntry(file.LayerEntry(n.FileName + ".shapelayer/content.svg"));
			if (svg == null || svg.Length == 0)
				return false;
			string s = System.Text.Encoding.UTF8.GetString(svg);
			return s.IndexOf("<path", StringComparison.Ordinal) >= 0 || s.IndexOf("<rect", StringComparison.Ordinal) >= 0
				|| s.IndexOf("<ellipse", StringComparison.Ordinal) >= 0 || s.IndexOf("<circle", StringComparison.Ordinal) >= 0
				|| s.IndexOf("<text", StringComparison.Ordinal) >= 0 || s.IndexOf("<image", StringComparison.Ordinal) >= 0
				|| s.IndexOf("<polygon", StringComparison.Ordinal) >= 0 || s.IndexOf("<line", StringComparison.Ordinal) >= 0
				|| s.IndexOf("<polyline", StringComparison.Ordinal) >= 0;
		}

		/// <summary>Blends a decoded layer onto the canvas at an offset.</summary>
		void BlendDevice(KraPaintDevice dev, int ox, int oy, byte[] dst, float opacity)
		{
			BlendDevice(dev, ox, oy, dst, opacity, false);
		}

		/// <summary>Blends a decoded layer onto the canvas at an offset, or copies it there (copy: for masks, whose coverage is kept as it is, default pixel included).</summary>
		void BlendDevice(KraPaintDevice dev, int ox, int oy, byte[] dst, float opacity, bool copy)
		{
			KraDocument doc = file.Document;
			int w = doc.Width, h = doc.Height;
			ArtRect canvas = new ArtRect(0, 0, w, h);
			int tw = dev.TileWidth, th = dev.TileHeight;
			if (!dev.HasOpaqueDefault && !copy)
			{
				Action<int> one = i =>
				{
					KraTile t = dev.Tiles[i];
					ArtRect r = new ArtRect(t.X + ox, t.Y + oy, tw, th).Intersect(canvas);
					if (r.IsEmpty)
						return;
					for (int yy = r.Y; yy < r.Y + r.Height; yy++)
					{
						int s = ((yy - t.Y - oy) * tw + (r.X - t.X - ox)) * 4;
						BlendRow(t.Rgba, s, dst, (yy * w + r.X) * 4, r.Width, opacity);
					}
				};
				if (Parallel && dev.Tiles.Count > 8)
					System.Threading.Tasks.Parallel.For(0, dev.Tiles.Count, one);
				else
					for (int i = 0; i < dev.Tiles.Count; i++)
						one(i);
				return;
			}
			Dictionary<long, KraTile> index = Index(dev);
			int cx0 = FloorDiv(-ox, tw), cx1 = FloorDiv(w - 1 - ox, tw);
			int cy0 = FloorDiv(-oy, th), cy1 = FloorDiv(h - 1 - oy, th);
			int cols = cx1 - cx0 + 1, rows = cy1 - cy0 + 1;
			Action<int> cell = i =>
			{
				int cx = cx0 + i % cols, cy = cy0 + i / cols;
				int lx = cx * tw, ly = cy * th;
				ArtRect r = new ArtRect(lx + ox, ly + oy, tw, th).Intersect(canvas);
				if (r.IsEmpty)
					return;
				KraTile t;
				index.TryGetValue(Key(lx, ly), out t);
				for (int yy = r.Y; yy < r.Y + r.Height; yy++)
				{
					if (copy && t != null)
						Buffer.BlockCopy(t.Rgba, ((yy - ly - oy) * tw + (r.X - lx - ox)) * 4, dst, (yy * w + r.X) * 4, r.Width * 4);
					else if (copy)
						for (int q = (yy * w + r.X) * 4, e = q + r.Width * 4; q < e; q += 4)
							dst[q + 3] = dev.DefaultPixel[3];
					else if (t != null)
						BlendRow(t.Rgba, ((yy - ly - oy) * tw + (r.X - lx - ox)) * 4, dst, (yy * w + r.X) * 4, r.Width, opacity);
					else
						BlendSolid(dev.DefaultPixel, dst, (yy * w + r.X) * 4, r.Width, opacity);
				}
			};
			if (Parallel)
				System.Threading.Tasks.Parallel.For(0, cols * rows, cell);
			else
				for (int i = 0; i < cols * rows; i++)
					cell(i);
		}

		/// <summary>The tile lookup of a device, built once.</summary>
		Dictionary<long, KraTile> Index(KraPaintDevice dev)
		{
			lock (indexes)
			{
				Dictionary<long, KraTile> d;
				if (indexes.TryGetValue(dev, out d))
					return d;
				d = new Dictionary<long, KraTile>();
				foreach (KraTile t in dev.Tiles)
					d[Key(t.X, t.Y)] = t;
				indexes[dev] = d;
				return d;
			}
		}

		/// <summary>A tile position as one dictionary key.</summary>
		static long Key(int x, int y) { return ((long)x << 32) | (uint)y; }

		/// <summary>Integer division rounding toward negative infinity.</summary>
		static int FloorDiv(int a, int b) { return a >= 0 ? a / b : -((-a + b - 1) / b); }

		/// <summary>Blends a canvas-sized buffer onto another, rows in parallel.</summary>
		void BlendWhole(byte[] src, byte[] dst, float opacity)
		{
			int w = file.Document.Width, h = file.Document.Height;
			if (Parallel)
				System.Threading.Tasks.Parallel.For(0, h, y => BlendRow(src, y * w * 4, dst, y * w * 4, w, opacity));
			else
				for (int y = 0; y < h; y++)
					BlendRow(src, y * w * 4, dst, y * w * 4, w, opacity);
		}

		/// <summary>Fills a buffer with one RGBA8 pixel.</summary>
		static void Fill(byte[] dst, byte[] px)
		{
			for (int i = 0; i < dst.Length; i += 4)
			{
				dst[i] = px[0];
				dst[i + 1] = px[1];
				dst[i + 2] = px[2];
				dst[i + 3] = px[3];
			}
		}

		/// <summary>Blends count source pixels over count destination pixels.</summary>
		static void BlendRow(byte[] src, int s, byte[] dst, int d, int count, float opacity)
		{
			for (int i = 0; i < count; i++, s += 4, d += 4)
			{
				if (src[s + 3] == 0)
					continue;
				Over(src[s], src[s + 1], src[s + 2], src[s + 3], dst, d, opacity);
			}
		}

		/// <summary>Blends one pixel over count destination pixels.</summary>
		static void BlendSolid(byte[] px, byte[] dst, int d, int count, float opacity)
		{
			for (int i = 0; i < count; i++, d += 4)
				Over(px[0], px[1], px[2], px[3], dst, d, opacity);
		}

		/// <summary>Krita's 8-bit Normal (over) blend of one straight-alpha pixel, in the same float steps and rounding as its scalar path.</summary>
		static void Over(byte sr, byte sg, byte sb, byte sa, byte[] d, int i, float opacity)
		{
			const float rec = 1f / 255f;
			float srcAlpha = sa * opacity;
			if (srcAlpha == 0f)
				return;
			float dstAlpha = d[i + 3];
			float blend;
			if (dstAlpha == 255f)
				blend = srcAlpha * rec;
			else if (dstAlpha == 0f)
			{
				dstAlpha = srcAlpha;
				blend = 1f;
			}
			else
			{
				dstAlpha += (255f - dstAlpha) * srcAlpha * rec;
				blend = srcAlpha / dstAlpha;
			}
			if (blend == 1f)
			{
				d[i] = sr;
				d[i + 1] = sg;
				d[i + 2] = sb;
			}
			else
			{
				d[i] = Lerp(d[i], sr, blend);
				d[i + 1] = Lerp(d[i + 1], sg, blend);
				d[i + 2] = Lerp(d[i + 2], sb, blend);
			}
			d[i + 3] = (byte)(int)(dstAlpha + 0.5f);
		}

		/// <summary>a + (b - a) * t rounded to a byte.</summary>
		static byte Lerp(byte a, byte b, float t)
		{
			float v = (b - a) * t + a;
			return (byte)(int)(v + 0.5f);
		}
	}
}
