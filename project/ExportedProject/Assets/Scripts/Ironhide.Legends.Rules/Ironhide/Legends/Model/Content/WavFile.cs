using System;
using System.Text;
using UnityEngine;

namespace Ironhide.Legends.Model.Content
{
	/// <summary>Reads WAV files into AudioClips: PCM at 8, 16, 24 or 32 bits and 32-bit float, any channel count and rate, plain or WAVE_FORMAT_EXTENSIBLE.</summary>
	public static class WavFile
	{
		private const int FormatPcm = 1;

		private const int FormatFloat = 3;

		private const int FormatExtensible = 0xFFFE;

		/// <summary>The samples of a WAV file, interleaved, from -1 to 1, with its channel count and rate; throws FormatException for anything else.</summary>
		public static (float[] samples, int channels, int frequency) Read(byte[] bytes)
		{
			if (bytes.Length < 12 || Ascii(bytes, 0) != "RIFF" || Ascii(bytes, 8) != "WAVE")
			{
				throw new FormatException("not a WAV file");
			}
			int format = 0;
			int channels = 0;
			int frequency = 0;
			int bits = 0;
			int position = 12;
			while (position + 8 <= bytes.Length)
			{
				string id = Ascii(bytes, position);
				int size = BitConverter.ToInt32(bytes, position + 4);
				int body = position + 8;
				if (size < 0 || body + size > bytes.Length)
				{
					size = bytes.Length - body;
				}
				if (id == "fmt ")
				{
					format = BitConverter.ToUInt16(bytes, body);
					channels = BitConverter.ToUInt16(bytes, body + 2);
					frequency = BitConverter.ToInt32(bytes, body + 4);
					bits = BitConverter.ToUInt16(bytes, body + 14);
					if (format == FormatExtensible && size >= 26)
					{
						format = BitConverter.ToUInt16(bytes, body + 24);
					}
				}
				else if (id == "data")
				{
					if (channels <= 0 || frequency <= 0)
					{
						throw new FormatException("WAV data before its format");
					}
					return (Samples(bytes, body, size, format, bits), channels, frequency);
				}
				position = body + size + (size & 1);
			}
			throw new FormatException("WAV file without data");
		}

		/// <summary>An AudioClip named name from a WAV file's bytes.</summary>
		public static AudioClip Load(string name, byte[] bytes)
		{
			(float[] samples, int channels, int frequency) = Read(bytes);
			if (samples.Length < channels)
			{
				throw new FormatException("WAV file without samples");
			}
			AudioClip clip = AudioClip.Create(name, samples.Length / channels, channels, frequency, false);
			clip.SetData(samples, 0);
			return clip;
		}

		private static float[] Samples(byte[] bytes, int start, int size, int format, int bits)
		{
			if (!(format == FormatPcm && (bits == 8 || bits == 16 || bits == 24 || bits == 32) || format == FormatFloat && bits == 32))
			{
				throw new FormatException("unsupported WAV encoding (format " + format + ", " + bits + " bits); use PCM or 32-bit float");
			}
			int width = bits / 8;
			float[] samples = new float[size / width];
			for (int i = 0; i < samples.Length; i++)
			{
				int at = start + i * width;
				if (format == FormatFloat)
				{
					samples[i] = BitConverter.ToSingle(bytes, at);
					continue;
				}
				switch (bits)
				{
				case 8:
					samples[i] = (bytes[at] - 128) / 128f;
					break;
				case 16:
					samples[i] = BitConverter.ToInt16(bytes, at) / 32768f;
					break;
				case 24:
					samples[i] = ((bytes[at] | bytes[at + 1] << 8 | (sbyte)bytes[at + 2] << 16)) / 8388608f;
					break;
				default:
					samples[i] = BitConverter.ToInt32(bytes, at) / 2147483648f;
					break;
				}
			}
			return samples;
		}

		private static string Ascii(byte[] bytes, int at)
		{
			return Encoding.ASCII.GetString(bytes, at, 4);
		}
	}
}
