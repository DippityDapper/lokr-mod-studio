using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Lokr.Studio.Art.Krita
{
	/// <summary>The colour profile the program's Krita files carry for the image and each paint layer (Krita looks for one beside each layer and warns when it is missing): an sRGB display profile made here, ICC version 2 (the sRGB primaries adapted to D50, the sRGB tone curve as a table), so Krita reads the layers' 8-bit colours as the sRGB they are.</summary>
	public static class KraProfile
	{
		/// <summary>The profile's name (its description), as the image names it.</summary>
		public const string Name = "sRGB (LoKR Mod Studio)";

		private static byte[] made;

		/// <summary>The profile's bytes (made once).</summary>
		public static byte[] Bytes => made ?? (made = Make());

		private static byte[] Make()
		{
			List<(string sig, byte[] data)> tags = new List<(string, byte[])>
			{
				("desc", Description(Name)),
				("cprt", Text("No copyright, use freely")),
				("wtpt", Xyz(0.9642, 1.0, 0.8249)),
				("rXYZ", Xyz(0.4361, 0.2225, 0.0139)),
				("gXYZ", Xyz(0.3851, 0.7169, 0.0971)),
				("bXYZ", Xyz(0.1431, 0.0606, 0.7141)),
				("rTRC", Curve()),
			};
			int count = tags.Count + 2;
			int offset = 128 + 4 + count * 12;
			MemoryStream body = new MemoryStream();
			List<(string sig, int at, int size)> table = new List<(string, int, int)>();
			int curve = 0;
			foreach ((string sig, byte[] data) in tags)
			{
				while ((offset + body.Length) % 4 != 0)
				{
					body.WriteByte(0);
				}
				int at = offset + (int)body.Length;
				body.Write(data, 0, data.Length);
				table.Add((sig, at, data.Length));
				if (sig == "rTRC")
				{
					curve = table.Count - 1;
				}
			}
			table.Add(("gTRC", table[curve].at, table[curve].size));
			table.Add(("bTRC", table[curve].at, table[curve].size));
			while (body.Length % 4 != 0)
			{
				body.WriteByte(0);
			}
			int total = offset + (int)body.Length;
			MemoryStream o = new MemoryStream();
			Int(o, total);
			Ascii(o, "lcms");
			Int(o, 0x02100000);
			Ascii(o, "mntr");
			Ascii(o, "RGB ");
			Ascii(o, "XYZ ");
			foreach (int part in new[] { 2026, 12, 24, 0, 0, 0 })
			{
				Short(o, part);
			}
			Ascii(o, "acsp");
			Int(o, 0);
			Int(o, 0);
			Int(o, 0);
			Int(o, 0);
			Int(o, 0);
			Int(o, 0);
			Int(o, 0);
			Fixed(o, 0.9642);
			Fixed(o, 1.0);
			Fixed(o, 0.8249);
			Ascii(o, "lokr");
			o.Write(new byte[44], 0, 44);
			Int(o, table.Count);
			foreach ((string sig, int at, int size) in table)
			{
				Ascii(o, sig);
				Int(o, at);
				Int(o, size);
			}
			body.Position = 0;
			body.CopyTo(o);
			return o.ToArray();
		}

		private static byte[] Description(string text)
		{
			MemoryStream o = new MemoryStream();
			Ascii(o, "desc");
			Int(o, 0);
			byte[] ascii = Encoding.ASCII.GetBytes(text + "\0");
			Int(o, ascii.Length);
			o.Write(ascii, 0, ascii.Length);
			Int(o, 0);
			Int(o, 0);
			Short(o, 0);
			o.WriteByte(0);
			o.Write(new byte[67], 0, 67);
			return o.ToArray();
		}

		private static byte[] Text(string text)
		{
			MemoryStream o = new MemoryStream();
			Ascii(o, "text");
			Int(o, 0);
			byte[] ascii = Encoding.ASCII.GetBytes(text + "\0");
			o.Write(ascii, 0, ascii.Length);
			return o.ToArray();
		}

		private static byte[] Xyz(double x, double y, double z)
		{
			MemoryStream o = new MemoryStream();
			Ascii(o, "XYZ ");
			Int(o, 0);
			Fixed(o, x);
			Fixed(o, y);
			Fixed(o, z);
			return o.ToArray();
		}

		/// <summary>The sRGB tone curve as a 1024-entry table.</summary>
		private static byte[] Curve()
		{
			const int entries = 1024;
			MemoryStream o = new MemoryStream();
			Ascii(o, "curv");
			Int(o, 0);
			Int(o, entries);
			for (int i = 0; i < entries; i++)
			{
				double v = i / (double)(entries - 1);
				double linear = v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
				Short(o, (int)Math.Round(linear * 65535));
			}
			return o.ToArray();
		}

		private static void Int(Stream o, int value)
		{
			o.WriteByte((byte)(value >> 24));
			o.WriteByte((byte)(value >> 16));
			o.WriteByte((byte)(value >> 8));
			o.WriteByte((byte)value);
		}

		private static void Short(Stream o, int value)
		{
			o.WriteByte((byte)(value >> 8));
			o.WriteByte((byte)value);
		}

		private static void Fixed(Stream o, double value)
		{
			Int(o, (int)Math.Round(value * 65536));
		}

		private static void Ascii(Stream o, string text)
		{
			byte[] bytes = Encoding.ASCII.GetBytes(text);
			o.Write(bytes, 0, bytes.Length);
		}
	}
}
