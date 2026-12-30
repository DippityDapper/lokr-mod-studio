using System;
using System.Collections.Generic;

namespace Lokr.Studio.Art.Photoshop
{
	/// <summary>Draws a Photoshop file's layers onto its canvas as Photoshop documents its layer stack: bottom to top, each layer at its opacity times its fill opacity, through its layer mask, blended Normal (straight-alpha "over", in floating point from the file's own 8 or 16-bit samples, rounded to 8 bits once at the end); a group drawn on its own and then at its opacity through its mask (which is how a pass-through group of Normal layers draws too); a clipped layer drawn only where the layer or group it is clipped to has pixels (SrcAtop), the clipping set then at the base's opacity. Other blend modes are drawn as Normal, adjustment and fill layers are left out, layer effects and vector masks aren't drawn: each noted once.</summary>
	public sealed class PsdCompositor
	{
		/// <summary>The file drawn.</summary>
		readonly PsdFile file;
		/// <summary>Layers and groups never drawn (guides, the feet layer, a flat background).</summary>
		public readonly HashSet<PsdLayer> LeftOut = new HashSet<PsdLayer>();
		/// <summary>What drawing met (blend modes, effects, adjustment layers), each once.</summary>
		public readonly ArtNotes Notes = new ArtNotes();
		/// <summary>Rows of premultiplied RGBA floats, one per depth of drawing on their own.</summary>
		readonly List<float[]> rows = new List<float[]>();
		/// <summary>The node drawn even when its eye is closed (a frame of an animation group), or null.</summary>
		PsdLayer forced;

		/// <summary>A compositor of a file.</summary>
		public PsdCompositor(PsdFile file)
		{
			this.file = file;
		}

		/// <summary>The file's visible layers drawn on its canvas (a still).</summary>
		public ArtImage Render()
		{
			return Draw(file.Root, null);
		}

		/// <summary>One layer or group drawn on the canvas alone, shown even when its own eye is closed (its layers' eyes still count): a frame.</summary>
		public ArtImage Render(PsdLayer frame)
		{
			return Draw(new List<PsdLayer> { frame }, frame);
		}

		/// <summary>Draws nodes row by row and rounds each pixel to 8 bits once.</summary>
		ArtImage Draw(IList<PsdLayer> nodes, PsdLayer shown)
		{
			forced = shown;
			int w = file.Width, h = file.Height;
			ArtImage img = new ArtImage(w, h);
			float[] row = Row(0);
			ArtRect extent = Extent(nodes);
			for (int y = Math.Max(0, extent.Y); y < Math.Min(h, extent.Y + extent.Height); y++)
			{
				int x0 = Math.Max(0, extent.X), x1 = Math.Min(w, extent.X + extent.Width);
				Array.Clear(row, x0 * 4, (x1 - x0) * 4);
				DrawList(nodes, y, x0, x1, row, 1);
				int o = y * w * 4;
				for (int x = x0; x < x1; x++)
				{
					int i = x * 4;
					float a = row[i + 3];
					if (a <= 0f)
						continue;
					img.Rgba[o + i] = Byte(row[i] / a);
					img.Rgba[o + i + 1] = Byte(row[i + 1] / a);
					img.Rgba[o + i + 2] = Byte(row[i + 2] / a);
					img.Rgba[o + i + 3] = Byte(a);
				}
			}
			forced = null;
			return img;
		}

		/// <summary>A value from 0 to 1 as a byte, rounded.</summary>
		static byte Byte(float v)
		{
			int b = (int)(v * 255f + 0.5f);
			return (byte)(b < 0 ? 0 : b > 255 ? 255 : b);
		}

		/// <summary>The row buffer for a depth of drawing on its own.</summary>
		float[] Row(int depth)
		{
			while (rows.Count <= depth)
				rows.Add(new float[file.Width * 4]);
			return rows[depth];
		}

		/// <summary>Whether a node is drawn: not left out, not an adjustment layer, and its eye open (or it is the frame shown).</summary>
		bool Shown(PsdLayer l)
		{
			if (LeftOut.Contains(l))
				return false;
			if (l.Adjustment != null)
			{
				Notes.Add(ArtCode.PsdAdjustmentLayer, file.Name, l.Path, "kind", l.Adjustment.Trim());
				return false;
			}
			return l == forced || l.Visible;
		}

		/// <summary>The canvas box nodes may draw into (the union of their layers' boxes).</summary>
		ArtRect Extent(IList<PsdLayer> nodes)
		{
			ArtRect r = new ArtRect(0, 0, 0, 0);
			foreach (PsdLayer l in nodes)
				r = r.Union(l.IsGroup ? Extent(l.Children) : l.Bounds);
			return r.Intersect(new ArtRect(0, 0, file.Width, file.Height));
		}

		/// <summary>Draws a list of siblings (bottom first) onto one row, a layer and the clipped layers above it together.</summary>
		void DrawList(IList<PsdLayer> nodes, int y, int x0, int x1, float[] dst, int depth)
		{
			for (int i = 0; i < nodes.Count; i++)
			{
				PsdLayer node = nodes[i];
				int j = i + 1;
				while (j < nodes.Count && nodes[j].Clipped)
					j++;
				bool shown = Shown(node);
				if (!shown)
				{
					i = j - 1;
					continue;
				}
				if (j == i + 1)
				{
					DrawNode(node, y, x0, x1, dst, depth, Opacity(node), false);
					continue;
				}
				float[] set = Row(depth);
				Array.Clear(set, x0 * 4, (x1 - x0) * 4);
				DrawNode(node, y, x0, x1, set, depth + 1, node.FillOpacity / 255f, false);
				for (int k = i + 1; k < j; k++)
					if (Shown(nodes[k]))
						DrawNode(nodes[k], y, x0, x1, set, depth + 1, Opacity(nodes[k]), true);
				Blend(set, dst, x0, x1, node.Opacity / 255f, null, y, false);
				i = j - 1;
			}
		}

		/// <summary>A layer's opacity times its fill opacity (a group's opacity), 0 to 1.</summary>
		static float Opacity(PsdLayer l)
		{
			return l.IsGroup ? l.Opacity / 255f : l.Opacity / 255f * (l.FillOpacity / 255f);
		}

		/// <summary>Draws one layer or group onto a row at an opacity, over what is there or, when atop, only where it has pixels.</summary>
		void DrawNode(PsdLayer node, int y, int x0, int x1, float[] dst, int depth, float opacity, bool atop)
		{
			NoteLooks(node);
			PsdMask mask = node.Mask != null && !node.Mask.Disabled ? node.Mask : null;
			if (node.IsGroup)
			{
				ArtRect e = Extent(node.Children);
				if (y < e.Y || y >= e.Y + e.Height)
					return;
				int gx0 = Math.Max(x0, e.X), gx1 = Math.Min(x1, e.X + e.Width);
				if (gx1 <= gx0)
					return;
				file.Pixels(node);
				float[] own = Row(depth);
				Array.Clear(own, gx0 * 4, (gx1 - gx0) * 4);
				DrawList(node.Children, y, gx0, gx1, own, depth + 1);
				Blend(own, dst, gx0, gx1, opacity, mask, y, atop);
				return;
			}
			ushort[] wide = file.Wide(node);
			ArtImage px = wide == null ? file.Pixels(node) : null;
			if (px == null && wide == null)
				return;
			ArtRect b = node.Bounds;
			if (y < b.Y || y >= b.Y + b.Height)
				return;
			int lx0 = Math.Max(x0, b.X), lx1 = Math.Min(x1, b.X + b.Width);
			int src = ((y - b.Y) * b.Width + lx0 - b.X) * 4;
			for (int x = lx0; x < lx1; x++, src += 4)
			{
				float sr, sg, sb, sa;
				if (wide != null)
				{
					if (wide[src + 3] == 0)
						continue;
					sr = wide[src] / 65535f;
					sg = wide[src + 1] / 65535f;
					sb = wide[src + 2] / 65535f;
					sa = wide[src + 3] / 65535f * opacity;
				}
				else
				{
					if (px.Rgba[src + 3] == 0)
						continue;
					sr = px.Rgba[src] / 255f;
					sg = px.Rgba[src + 1] / 255f;
					sb = px.Rgba[src + 2] / 255f;
					sa = px.Rgba[src + 3] / 255f * opacity;
				}
				if (mask != null)
					sa *= mask.At(x, y);
				if (sa <= 0f)
					continue;
				int i = x * 4;
				float keep = 1f - sa;
				float cover = atop ? sa * dst[i + 3] : sa;
				dst[i] = sr * cover + dst[i] * keep;
				dst[i + 1] = sg * cover + dst[i + 1] * keep;
				dst[i + 2] = sb * cover + dst[i + 2] * keep;
				if (!atop)
					dst[i + 3] = sa + dst[i + 3] * keep;
			}
		}

		/// <summary>Blends a premultiplied row drawn on its own onto another at an opacity, through a mask, over or atop.</summary>
		static void Blend(float[] src, float[] dst, int x0, int x1, float opacity, PsdMask mask, int y, bool atop)
		{
			for (int x = x0; x < x1; x++)
			{
				int i = x * 4;
				float f = opacity;
				if (mask != null)
					f *= mask.At(x, y);
				float sa = src[i + 3] * f;
				if (sa <= 0f)
					continue;
				float keep = 1f - sa;
				float da = atop ? dst[i + 3] : 1f;
				dst[i] = src[i] * f * da + dst[i] * keep;
				dst[i + 1] = src[i + 1] * f * da + dst[i + 1] * keep;
				dst[i + 2] = src[i + 2] * f * da + dst[i + 2] * keep;
				if (!atop)
					dst[i + 3] = sa + dst[i + 3] * keep;
			}
		}

		/// <summary>Notes, once, what of a drawn node isn't drawn as Photoshop draws it.</summary>
		void NoteLooks(PsdLayer l)
		{
			string key = l.BlendKey;
			if (key != "norm" && !(l.IsGroup && key == "pass"))
				Notes.Add(l.IsGroup ? ArtCode.PsdGroupBlendMode : ArtCode.PsdBlendMode, file.Name, l.Path, "mode", BlendName(key));
			if (l.HasEffects)
				Notes.Add(ArtCode.PsdEffects, file.Name, l.Path);
			if (l.HasVectorMask)
				Notes.Add(ArtCode.PsdVectorMask, file.Name, l.Path);
		}

		/// <summary>A blend mode key's name as Photoshop's menu gives it.</summary>
		public static string BlendName(string key)
		{
			switch (key)
			{
				case "pass": return "Pass Through";
				case "norm": return "Normal";
				case "diss": return "Dissolve";
				case "dark": return "Darken";
				case "mul ": return "Multiply";
				case "idiv": return "Color Burn";
				case "lbrn": return "Linear Burn";
				case "dkCl": return "Darker Color";
				case "lite": return "Lighten";
				case "scrn": return "Screen";
				case "div ": return "Color Dodge";
				case "lddg": return "Linear Dodge (Add)";
				case "lgCl": return "Lighter Color";
				case "over": return "Overlay";
				case "sLit": return "Soft Light";
				case "hLit": return "Hard Light";
				case "vLit": return "Vivid Light";
				case "lLit": return "Linear Light";
				case "pLit": return "Pin Light";
				case "hMix": return "Hard Mix";
				case "diff": return "Difference";
				case "smud": return "Exclusion";
				case "fsub": return "Subtract";
				case "fdiv": return "Divide";
				case "hue ": return "Hue";
				case "sat ": return "Saturation";
				case "colr": return "Color";
				case "lum ": return "Luminosity";
				default: return (key ?? "").Trim();
			}
		}
	}
}
