using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art.Aseprite;

namespace Lokr.Studio.Art.Repaint
{
	/// <summary>A game part as a paint file is made from it: its name, its picture as the game has it (upright, the game picture's pixels from its top left) and its rectangle in the rig's own space (units, y up).</summary>
	public sealed class RepaintSourcePart
	{
		/// <summary>The part's name.</summary>
		public string Name = "";
		/// <summary>Its picture as the game draws it, upright.</summary>
		public ArtImage Picture;
		/// <summary>Its rectangle's left edge in the rig's space.</summary>
		public double Left;
		/// <summary>Its rectangle's right edge.</summary>
		public double Right;
		/// <summary>Its rectangle's bottom edge (y up).</summary>
		public double Bottom;
		/// <summary>Its rectangle's top edge.</summary>
		public double Top;
	}

	/// <summary>One part drawn in a pose: which part (its index), where (the game's matrix, a b c d tx ty: x' = a x + c y + tx, y' = b x + d y + ty, in the rig's space) and how opaque.</summary>
	public struct RepaintDraw
	{
		/// <summary>The part's index.</summary>
		public int Part;
		/// <summary>The matrix's numbers: a, b, c, d, tx, ty.</summary>
		public double[] Matrix;
		/// <summary>Its opacity, 0 to 1.</summary>
		public float Alpha;
	}

	/// <summary>A paint file planned: its layout, its layers (bottom first: the hidden reference of the whole figure, each part in the Stand pose in its drawing order, then a group of those Stand doesn't draw, upright below the figure, smallest first so the other animations' heads and hands come before their big swooshes) and the visible layers drawn together (Krita's merged picture).</summary>
	public sealed class RepaintPlan
	{
		/// <summary>Space round the figure, in pixels.</summary>
		public const int Margin = 24;
		/// <summary>The narrowest row of parts laid out below the figure (rows are wider when the parts need it, so the canvas stays about as wide as it is tall).</summary>
		public const int AsideWidth = 512;

		/// <summary>The layout kept beside the file.</summary>
		public RepaintLayout Layout;
		/// <summary>The layers, bottom first.</summary>
		public readonly List<AseLayerOut> Layers = new List<AseLayerOut>();
		/// <summary>The visible layers drawn together.</summary>
		public ArtImage Merged;

		/// <summary>Plans the paint file of a rig's parts in its Stand pose's first frame (draws, in order): the canvas at the parts' own density (the median of their pictures' pixels a unit), each part's first draw its layer, placed pixel for pixel when it stands straight; referenceName and asideName name the reference layer and the group of parts Stand doesn't draw.</summary>
		public static RepaintPlan Make(string rig, string model, string unit, IList<RepaintSourcePart> parts, IList<RepaintDraw> stand, string referenceName, string asideName)
		{
			List<double> densities = new List<double>();
			foreach (RepaintSourcePart p in parts)
				if (p.Picture != null && p.Right > p.Left)
					densities.Add(p.Picture.Width / (p.Right - p.Left));
			densities.Sort();
			double scale = densities.Count == 0 ? 100 : Math.Round(densities[densities.Count / 2] * 1000) / 1000;
			List<double[]> maps = new List<double[]>();
			double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
			foreach (RepaintDraw d in stand)
			{
				RepaintSourcePart p = parts[d.Part];
				double[] map = Map(p, d.Matrix, scale);
				maps.Add(map);
				ArtRect b = RepaintMath.Bounds(map, 0, 0, p.Picture.Width, p.Picture.Height);
				x0 = Math.Min(x0, b.X);
				y0 = Math.Min(y0, b.Y);
				x1 = Math.Max(x1, b.X + b.Width);
				y1 = Math.Max(y1, b.Y + b.Height);
			}
			if (stand.Count == 0)
			{
				x0 = y0 = 0;
				x1 = y1 = 1;
			}
			double dx = Margin - Math.Floor(x0), dy = Margin - Math.Floor(y0);
			int figureWidth = (int)Math.Ceiling(x1 - x0) + 2 * Margin, figureHeight = (int)Math.Ceiling(y1 - y0) + 2 * Margin;
			for (int i = 0; i < maps.Count; i++)
			{
				maps[i][4] += dx;
				maps[i][5] += dy;
				maps[i] = RepaintMath.Snap(maps[i]);
			}
			RepaintLayout layout = new RepaintLayout { Rig = rig, Model = model ?? "", Unit = unit, PixelsPerUnit = scale };
			Dictionary<int, int> firstDraw = new Dictionary<int, int>();
			for (int i = 0; i < stand.Count; i++)
				if (!firstDraw.ContainsKey(stand[i].Part))
					firstDraw[stand[i].Part] = i;
			List<int> order = new List<int>(firstDraw.Keys);
			order.Sort((a, b) => firstDraw[a].CompareTo(firstDraw[b]));
			Dictionary<int, double[]> placed = new Dictionary<int, double[]>();
			foreach (int p in order)
				placed[p] = maps[firstDraw[p]];
			double asideArea = 0;
			for (int p = 0; p < parts.Count; p++)
			{
				if (!placed.ContainsKey(p) && parts[p].Picture != null)
					asideArea += (parts[p].Picture.Width + Margin) * (double)(parts[p].Picture.Height + Margin);
			}
			int rowWidth = Math.Max(Math.Max(figureWidth, AsideWidth), (int)Math.Ceiling(Math.Sqrt(asideArea * 1.6)));
			int ax = Margin, ay = figureHeight, rowHeight = 0, width = figureWidth, height = figureHeight;
			List<int> aside = new List<int>();
			List<int> beside = new List<int>();
			for (int p = 0; p < parts.Count; p++)
				if (!placed.ContainsKey(p) && parts[p].Picture != null)
					beside.Add(p);
			beside = beside.Select((p, i) => new { p, i }).OrderBy(x => (long)parts[x.p].Picture.Width * parts[x.p].Picture.Height).ThenBy(x => x.i).Select(x => x.p).ToList();
			foreach (int p in beside)
			{
				RepaintSourcePart part = parts[p];
				double sx = scale * (part.Right - part.Left) / part.Picture.Width, sy = scale * (part.Top - part.Bottom) / part.Picture.Height;
				int w = (int)Math.Ceiling(part.Picture.Width * sx), h = (int)Math.Ceiling(part.Picture.Height * sy);
				if (ax > Margin && ax + w > rowWidth - Margin)
				{
					ax = Margin;
					ay += rowHeight + Margin;
					rowHeight = 0;
				}
				placed[p] = RepaintMath.Snap(new[] { sx, 0, 0, sy, ax, ay });
				aside.Add(p);
				ax += w + Margin;
				rowHeight = Math.Max(rowHeight, h);
				width = Math.Max(width, ax);
				height = Math.Max(height, ay + rowHeight + Margin);
			}
			layout.Width = Math.Max(1, width);
			layout.Height = Math.Max(1, height);
			RepaintPlan plan = new RepaintPlan { Layout = layout };
			ArtImage reference = new ArtImage(layout.Width, layout.Height);
			for (int i = 0; i < stand.Count; i++)
				RepaintMath.Place(parts[stand[i].Part].Picture, maps[i], reference, stand[i].Alpha);
			plan.Layers.Add(new AseLayerOut { Name = referenceName, Visible = false, Reference = true, Locked = true, Pixels = reference });
			plan.Merged = new ArtImage(layout.Width, layout.Height);
			foreach (int p in order)
				plan.Add(parts[p], placed[p], true, 0);
			if (aside.Count > 0)
			{
				plan.Layers.Add(new AseLayerOut { Name = asideName, Group = true });
				foreach (int p in aside)
					plan.Add(parts[p], placed[p], false, 1);
			}
			return plan;
		}

		/// <summary>Adds a part's layer and its place in the layout, drawn on the merged picture.</summary>
		void Add(RepaintSourcePart part, double[] map, bool inStand, int level)
		{
			ArtImage layer = new ArtImage(Layout.Width, Layout.Height);
			RepaintMath.Place(part.Picture, map, layer);
			RepaintMath.Place(layer, new double[] { 1, 0, 0, 1, 0, 0 }, Merged);
			Layout.Parts.Add(new RepaintPart { Name = part.Name, Width = part.Picture.Width, Height = part.Picture.Height, Map = map, InStand = inStand, Written = RepaintMath.Fingerprint(layer) });
			Layers.Add(new AseLayerOut { Name = part.Name, Level = level, Pixels = layer });
		}

		/// <summary>Where a part's picture lands on the canvas (before the canvas's margin) when drawn by a matrix: its pixels to the rig's space (its rectangle), the matrix, then the canvas's pixels (y down, at the scale).</summary>
		static double[] Map(RepaintSourcePart p, double[] m, double scale)
		{
			double ux = (p.Right - p.Left) / p.Picture.Width, uy = (p.Top - p.Bottom) / p.Picture.Height;
			double a = m[0], b = m[1], c = m[2], d = m[3], tx = m[4], ty = m[5];
			return new[]
			{
				scale * a * ux,
				-scale * b * ux,
				-scale * c * uy,
				scale * d * uy,
				scale * (a * p.Left + c * p.Top + tx),
				-scale * (b * p.Left + d * p.Top + ty)
			};
		}
	}
}
