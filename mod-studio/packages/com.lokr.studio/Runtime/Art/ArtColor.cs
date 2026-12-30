using System;
using System.Text;

namespace Lokr.Studio.Art
{
	/// <summary>The little colour management the reader does: telling a linear-light profile from an sRGB-like one, and encoding linear values as sRGB.</summary>
	public static class ArtColor
	{
		/// <summary>sRGB-encoded 8-bit values for 4096 evenly spaced linear values, for quick conversion.</summary>
		static readonly byte[] Encode4096 = MakeTable();

		/// <summary>True when an ICC profile's tone curve is linear (gamma 1.0, as Krita's "g10" and scRGB profiles are), so its values need encoding as sRGB for the game.</summary>
		public static bool IsLinear(byte[] icc)
		{
			if (icc == null || icc.Length < 132)
				return false;
			int count = (int)U32(icc, 128);
			for (int i = 0; i < count && 144 + i * 12 <= icc.Length; i++)
			{
				string sig = Encoding.ASCII.GetString(icc, 132 + i * 12, 4);
				int off = (int)U32(icc, 136 + i * 12);
				if ((sig != "rTRC" && sig != "kTRC") || off + 12 > icc.Length)
					continue;
				string type = Encoding.ASCII.GetString(icc, off, 4);
				if (type == "curv")
				{
					uint n = U32(icc, off + 8);
					if (n == 0)
						return true;
					if (n == 1 && off + 14 <= icc.Length)
						return Math.Abs((icc[off + 12] << 8 | icc[off + 13]) / 256.0 - 1.0) < 0.05;
					return false;
				}
				if (type == "para" && off + 16 <= icc.Length)
				{
					int fn = icc[off + 8] << 8 | icc[off + 9];
					double g = (int)U32(icc, off + 12) / 65536.0;
					return fn == 0 && Math.Abs(g - 1.0) < 0.05;
				}
			}
			string text = Encoding.ASCII.GetString(icc);
			return text.IndexOf("g10", StringComparison.Ordinal) >= 0 || text.IndexOf("linear", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("scRGB", StringComparison.Ordinal) >= 0;
		}

		/// <summary>A linear value 0..1 as an sRGB-encoded byte.</summary>
		public static byte LinearToSrgb(double v)
		{
			if (!(v > 0)) return 0;
			if (v >= 1) return 255;
			double s = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
			return (byte)(s * 255 + 0.5);
		}

		/// <summary>A linear 16-bit value as an sRGB-encoded byte (by table, to 1/4096).</summary>
		public static byte LinearToSrgb16(int v)
		{
			return v >= 65535 ? (byte)255 : v <= 0 ? (byte)0 : LinearToSrgb(v / 65535.0);
		}

		/// <summary>Converts RGBA8 pixels holding linear-light colour into sRGB in place (alpha untouched).</summary>
		public static void LinearToSrgbInPlace(byte[] rgba)
		{
			for (int i = 0; i < rgba.Length; i += 4)
			{
				rgba[i] = Encode4096[rgba[i] * 4095 / 255];
				rgba[i + 1] = Encode4096[rgba[i + 1] * 4095 / 255];
				rgba[i + 2] = Encode4096[rgba[i + 2] * 4095 / 255];
			}
		}

		/// <summary>Builds the 4096-entry encoding table.</summary>
		static byte[] MakeTable()
		{
			byte[] t = new byte[4096];
			for (int i = 0; i < 4096; i++)
				t[i] = LinearToSrgb(i / 4095.0);
			return t;
		}

		/// <summary>A big-endian 32-bit value.</summary>
		static uint U32(byte[] b, int at)
		{
			return (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]);
		}
	}
}
