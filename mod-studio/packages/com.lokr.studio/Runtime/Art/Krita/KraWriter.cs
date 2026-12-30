using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Lokr.Studio.Art.Aseprite;

namespace Lokr.Studio.Art.Krita
{
	/// <summary>Writes a Krita file (.kra: a ZIP of maindoc.xml, the layers' tiled pixels and colour profile, the image's profile and the merged picture) of 8-bit sRGB RGBA layers and groups, as Krita saves one, so Krita opens it as made and KraFile reads it back: the layer list Krita's way (top first, groups holding theirs), each paint layer's 64-pixel tiles that hold pixels stored uncompressed (the ZIP compresses them), hidden and locked layers as Krita marks them. Layers are given as AseLayerOut, bottom first, each group before the layers in it; a reference layer is a hidden, locked paint layer.</summary>
	public static class KraWriter
	{
		/// <summary>Krita's tile size.</summary>
		public const int Tile = 64;

		/// <summary>The colour profile named for the image and carried for it and each paint layer (KraProfile: Krita warns about a layer whose profile isn't in the file).</summary>
		public const string Profile = KraProfile.Name;

		/// <summary>The bytes of a Krita file with a canvas of this size and these layers (bottom first); name is the image's (letters, digits, - and _ are kept).</summary>
		public static byte[] Write(string name, int width, int height, IList<AseLayerOut> layers, ArtImage merged)
		{
			string image = Safe(name);
			Node root = Tree(layers);
			MemoryStream zipped = new MemoryStream();
			using (ZipArchive zip = new ZipArchive(zipped, ZipArchiveMode.Create, true))
			{
				Add(zip, "mimetype", Encoding.ASCII.GetBytes("application/x-krita"), CompressionLevel.NoCompression);
				int file = 2;
				StringBuilder xml = new StringBuilder();
				xml.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
				xml.Append("<!DOCTYPE DOC PUBLIC '-//KDE//DTD krita 2.0//EN' 'http://www.calligra.org/DTD/krita-2.0.dtd'>\n");
				xml.Append("<DOC xmlns=\"http://www.calligra.org/DTD/krita\" editor=\"Krita\" kritaVersion=\"5.2.0\" syntaxVersion=\"2.0\">\n");
				xml.Append(" <IMAGE colorspacename=\"RGBA\" description=\"\" height=\"").Append(height).Append("\" mime=\"application/x-kra\" name=\"").Append(Escape(image)).Append("\" profile=\"").Append(Profile).Append("\" width=\"").Append(width).Append("\" x-res=\"72\" y-res=\"72\">\n");
				Layers(xml, root, 2, ref file, zip, image, width, height);
				xml.Append(" </IMAGE>\n</DOC>\n");
				Add(zip, "maindoc.xml", Encoding.UTF8.GetBytes(xml.ToString()), CompressionLevel.Optimal);
				Add(zip, image + "/annotations/icc", KraProfile.Bytes, CompressionLevel.Optimal);
				Add(zip, "documentinfo.xml", Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE document-info PUBLIC '-//KDE//DTD document-info 1.1//EN' 'http://www.calligra.org/DTD/document-info-1.1.dtd'>\n<document-info xmlns=\"http://www.calligra.org/DTD/document-info\">\n <about>\n  <title>" + Escape(image) + "</title>\n </about>\n</document-info>\n"), CompressionLevel.Optimal);
				byte[] png = ArtPng.Encode(merged ?? new ArtImage(width, height), CompressionLevel.Optimal);
				Add(zip, "mergedimage.png", png, CompressionLevel.NoCompression);
				Add(zip, "preview.png", png, CompressionLevel.NoCompression);
			}
			return zipped.ToArray();
		}

		/// <summary>A layer and the layers a group holds, bottom first.</summary>
		sealed class Node
		{
			public AseLayerOut Layer;
			public readonly List<Node> Children = new List<Node>();
		}

		/// <summary>The layer list as a tree (each layer under the group before it one level up).</summary>
		static Node Tree(IList<AseLayerOut> layers)
		{
			Node root = new Node();
			List<Node> stack = new List<Node> { root };
			foreach (AseLayerOut l in layers)
			{
				int level = Math.Max(0, Math.Min(l.Level, stack.Count - 1));
				while (stack.Count > level + 1)
					stack.RemoveAt(stack.Count - 1);
				Node n = new Node { Layer = l };
				stack[stack.Count - 1].Children.Add(n);
				if (l.Group)
					stack.Add(n);
			}
			return root;
		}

		/// <summary>Writes a group's layers top first (Krita's order), each paint layer's pixels into the archive.</summary>
		static void Layers(StringBuilder xml, Node group, int indent, ref int file, ZipArchive zip, string image, int width, int height)
		{
			string pad = new string(' ', indent);
			xml.Append(pad).Append("<layers>\n");
			for (int i = group.Children.Count - 1; i >= 0; i--)
			{
				Node n = group.Children[i];
				AseLayerOut l = n.Layer;
				string fileName = "layer" + file++;
				xml.Append(pad).Append(" <layer channelflags=\"\" collapsed=\"0\" colorlabel=\"0\" colorspacename=\"RGBA\" compositeop=\"normal\" filename=\"").Append(fileName)
					.Append("\" intimeline=\"0\" locked=\"").Append(l.Locked || l.Reference ? 1 : 0).Append("\" name=\"").Append(Escape(l.Name ?? ""))
					.Append("\" nodetype=\"").Append(l.Group ? "grouplayer" : "paintlayer").Append("\" onionskin=\"0\" opacity=\"255\"")
					.Append(l.Group ? " passthrough=\"0\"" : "").Append(" uuid=\"{").Append(Guid.NewGuid().ToString("D")).Append("}\" visible=\"").Append(l.Visible && !l.Reference ? 1 : 0).Append("\" x=\"0\" y=\"0\"");
				if (l.Group)
				{
					xml.Append(">\n");
					Layers(xml, n, indent + 2, ref file, zip, image, width, height);
					xml.Append(pad).Append(" </layer>\n");
					continue;
				}
				xml.Append("/>\n");
				Add(zip, image + "/layers/" + fileName, Tiles(l.Pixels, width, height), CompressionLevel.Optimal);
				Add(zip, image + "/layers/" + fileName + ".defaultpixel", new byte[4], CompressionLevel.Optimal);
				Add(zip, image + "/layers/" + fileName + ".icc", KraProfile.Bytes, CompressionLevel.Optimal);
			}
			xml.Append(pad).Append("</layers>\n");
		}

		/// <summary>A paint layer's pixels in Krita's tile format (VERSION 2): each 64-pixel tile holding a painted pixel, blue, green, red, alpha, stored uncompressed.</summary>
		static byte[] Tiles(ArtImage pixels, int width, int height)
		{
			List<byte[]> tiles = new List<byte[]>();
			List<string> heads = new List<string>();
			if (pixels != null && pixels.Width == width && pixels.Height == height)
			{
				for (int ty = 0; ty < height; ty += Tile)
				{
					for (int tx = 0; tx < width; tx += Tile)
					{
						byte[] data = new byte[1 + Tile * Tile * 4];
						bool any = false;
						for (int y = 0; y < Tile && ty + y < height; y++)
						{
							for (int x = 0; x < Tile && tx + x < width; x++)
							{
								int s = ((ty + y) * width + tx + x) * 4;
								if (pixels.Rgba[s + 3] == 0)
									continue;
								int d = 1 + (y * Tile + x) * 4;
								data[d] = pixels.Rgba[s + 2];
								data[d + 1] = pixels.Rgba[s + 1];
								data[d + 2] = pixels.Rgba[s];
								data[d + 3] = pixels.Rgba[s + 3];
								any = true;
							}
						}
						if (!any)
							continue;
						tiles.Add(data);
						heads.Add(tx + "," + ty + ",LZF," + data.Length + "\n");
					}
				}
			}
			MemoryStream o = new MemoryStream();
			byte[] head = Encoding.ASCII.GetBytes("VERSION 2\nTILEWIDTH " + Tile + "\nTILEHEIGHT " + Tile + "\nPIXELSIZE 4\nDATA " + tiles.Count + "\n");
			o.Write(head, 0, head.Length);
			for (int i = 0; i < tiles.Count; i++)
			{
				byte[] h = Encoding.ASCII.GetBytes(heads[i]);
				o.Write(h, 0, h.Length);
				o.Write(tiles[i], 0, tiles[i].Length);
			}
			return o.ToArray();
		}

		/// <summary>Adds an entry to the archive.</summary>
		static void Add(ZipArchive zip, string name, byte[] data, CompressionLevel level)
		{
			ZipArchiveEntry e = zip.CreateEntry(name, level);
			using (Stream s = e.Open())
				s.Write(data, 0, data.Length);
		}

		/// <summary>An image name Krita keeps its layers' folder under: letters, digits, - and _ (others become _).</summary>
		static string Safe(string name)
		{
			StringBuilder sb = new StringBuilder();
			foreach (char c in name ?? "")
				sb.Append(c < 128 && (char.IsLetterOrDigit(c) || c == '-' || c == '_') ? c : '_');
			return sb.Length == 0 ? "Image" : sb.ToString();
		}

		/// <summary>Text made safe inside an XML attribute.</summary>
		static string Escape(string text)
		{
			return (text ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");
		}
	}
}
