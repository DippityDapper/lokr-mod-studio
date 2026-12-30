using System;
using System.Collections.Generic;
using System.IO;
using Lokr.Studio.Art.Aseprite;
using Lokr.Studio.Art.Krita;

namespace Lokr.Studio.Art.Repaint
{
	/// <summary>Paints a repaint's paint file by code, as a modder would in Aseprite or Krita (for the program's pictures of itself and the tests): each part's layer through a function, the file written again in its format with its layers as they were made (the hidden reference first, the parts, the group of parts below the figure); and Kenney's flat colours (CC0) to paint parts with, their shapes kept.</summary>
	public static class RepaintDemo
	{
		/// <summary>Kenney's UI colours, as RGB: blue, green, yellow, red, purple, grey.</summary>
		public static readonly byte[][] Kenney =
		{
			new byte[] { 30, 167, 225 },
			new byte[] { 115, 205, 75 },
			new byte[] { 255, 204, 0 },
			new byte[] { 232, 106, 23 },
			new byte[] { 160, 100, 220 },
			new byte[] { 120, 130, 140 }
		};

		/// <summary>Writes a paint file again with each part's layer as paint gives it (the part, its layer as it is now; return the layer for one left alone), the reference layer as it is.</summary>
		public static void Paint(string paintFile, Func<RepaintPart, ArtImage, ArtImage> paint, string referenceName, string asideName)
		{
			RepaintLayout layout = RepaintLayout.Load(paintFile);
			Dictionary<string, ArtImage> layers = RepaintLayers.Read(paintFile, out int width, out int height);
			List<AseLayerOut> made = new List<AseLayerOut>();
			layers.TryGetValue(referenceName, out ArtImage reference);
			made.Add(new AseLayerOut { Name = referenceName, Visible = false, Reference = true, Locked = true, Pixels = reference ?? new ArtImage(width, height) });
			ArtImage merged = new ArtImage(width, height);
			bool group = false;
			foreach (RepaintPart part in layout.Parts)
			{
				if (!part.InStand && !group)
				{
					made.Add(new AseLayerOut { Name = asideName, Group = true });
					group = true;
				}
				layers.TryGetValue(part.Name, out ArtImage layer);
				ArtImage now = paint(part, layer ?? new ArtImage(width, height)) ?? layer;
				made.Add(new AseLayerOut { Name = part.Name, Level = part.InStand ? 0 : 1, Pixels = now });
				if (now != null)
					RepaintMath.Place(now, new double[] { 1, 0, 0, 1, 0, 0 }, merged);
			}
			byte[] bytes = Path.GetExtension(paintFile).ToLowerInvariant() == KraReader.Extension
				? KraWriter.Write(layout.Unit, width, height, made, merged)
				: AseWriter.Write(width, height, made);
			string temp = paintFile + ".writing";
			File.WriteAllBytes(temp, bytes);
			File.Delete(paintFile);
			File.Move(temp, paintFile);
		}

		/// <summary>A layer painted over in one flat colour, its shape kept (each pixel's alpha as it was), with a darker edge a pixel wide where it meets the clear.</summary>
		public static ArtImage Flat(ArtImage layer, byte[] rgb)
		{
			ArtImage o = new ArtImage(layer.Width, layer.Height);
			for (int y = 0; y < layer.Height; y++)
			{
				for (int x = 0; x < layer.Width; x++)
				{
					int i = (y * layer.Width + x) * 4;
					byte a = layer.Rgba[i + 3];
					if (a == 0)
						continue;
					bool edge = Clear(layer, x - 1, y) || Clear(layer, x + 1, y) || Clear(layer, x, y - 1) || Clear(layer, x, y + 1);
					double shade = edge ? 0.6 : 1.0;
					o.Rgba[i] = (byte)(rgb[0] * shade);
					o.Rgba[i + 1] = (byte)(rgb[1] * shade);
					o.Rgba[i + 2] = (byte)(rgb[2] * shade);
					o.Rgba[i + 3] = a;
				}
			}
			return o;
		}

		/// <summary>Kenney's colour for a part by what its name says it is (head, body, cape, arm or hand, leg, else weapons and the rest), or null for one left as the game's.</summary>
		public static byte[] ColourFor(string part)
		{
			string n = part.ToLowerInvariant();
			if (n.Contains("shadow") || n.Contains("swipe") || n.Contains("hit") || n.Contains("lip"))
				return null;
			if (n.Contains("head"))
				return Kenney[2];
			if (n.Contains("cape") || n.Contains("skirt"))
				return Kenney[3];
			if (n.Contains("body") || n.Contains("shoulder") || n.Contains("chain"))
				return Kenney[0];
			if (n.Contains("arm") || n.Contains("hand"))
				return Kenney[4];
			if (n.Contains("leg") || n.Contains("foot"))
				return Kenney[1];
			return Kenney[5];
		}

		/// <summary>Whether a pixel is clear (or off the picture).</summary>
		static bool Clear(ArtImage p, int x, int y)
		{
			return x < 0 || y < 0 || x >= p.Width || y >= p.Height || p.Rgba[(y * p.Width + x) * 4 + 3] == 0;
		}
	}
}
