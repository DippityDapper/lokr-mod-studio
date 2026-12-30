using System;
using System.IO;
using System.Text;
using Ironhide.Legends.Model.Content;
using NUnit.Framework;
using UnityEngine;

public class WavFileTests
{
	private static byte[] Wav(int format, int channels, int frequency, int bits, byte[] data, bool extensible = false)
	{
		using (MemoryStream stream = new MemoryStream())
		using (BinaryWriter writer = new BinaryWriter(stream))
		{
			int fmtSize = extensible ? 40 : 16;
			writer.Write(Encoding.ASCII.GetBytes("RIFF"));
			writer.Write(4 + 8 + fmtSize + 8 + 4 + 8 + data.Length);
			writer.Write(Encoding.ASCII.GetBytes("WAVE"));
			writer.Write(Encoding.ASCII.GetBytes("fmt "));
			writer.Write(fmtSize);
			writer.Write((ushort)(extensible ? 0xFFFE : format));
			writer.Write((ushort)channels);
			writer.Write(frequency);
			writer.Write(frequency * channels * bits / 8);
			writer.Write((ushort)(channels * bits / 8));
			writer.Write((ushort)bits);
			if (extensible)
			{
				writer.Write((ushort)22);
				writer.Write((ushort)bits);
				writer.Write(0);
				writer.Write((ushort)format);
				writer.Write(new byte[14]);
			}
			writer.Write(Encoding.ASCII.GetBytes("LIST"));
			writer.Write(4);
			writer.Write(Encoding.ASCII.GetBytes("INFO"));
			writer.Write(Encoding.ASCII.GetBytes("data"));
			writer.Write(data.Length);
			writer.Write(data);
			return stream.ToArray();
		}
	}

	/// <summary>Every supported encoding reads to the same samples from -1 to 1 (8-bit unsigned, 16, 24 and 32-bit signed PCM, 32-bit float, and an extensible header), skipping chunks it doesn't know.</summary>
	[Test]
	public void ReadsEverySupportedEncoding()
	{
		AssertSamples(Wav(1, 1, 8000, 8, new byte[] { 0, 128, 192 }), -1f, 0f, 0.5f);
		AssertSamples(Wav(1, 1, 8000, 16, new byte[] { 0x00, 0x80, 0x00, 0x00, 0x00, 0x40 }), -1f, 0f, 0.5f);
		AssertSamples(Wav(1, 1, 8000, 24, new byte[] { 0x00, 0x00, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x40 }), -1f, 0f, 0.5f);
		AssertSamples(Wav(1, 1, 8000, 32, new byte[] { 0, 0, 0, 0x80, 0, 0, 0, 0, 0, 0, 0, 0x40 }), -1f, 0f, 0.5f);
		byte[] floats = new byte[12];
		Buffer.BlockCopy(new[] { -1f, 0f, 0.5f }, 0, floats, 0, 12);
		AssertSamples(Wav(3, 1, 8000, 32, floats), -1f, 0f, 0.5f);
		AssertSamples(Wav(1, 1, 8000, 16, new byte[] { 0x00, 0x80, 0x00, 0x00, 0x00, 0x40 }, extensible: true), -1f, 0f, 0.5f);
	}

	/// <summary>Channels and rate come through, and the clip has one sample frame per channel group.</summary>
	[Test]
	public void LoadsAStereoClip()
	{
		AudioClip clip = WavFile.Load("stereo", Wav(1, 2, 44100, 16, new byte[8]));
		Assert.AreEqual(2, clip.channels);
		Assert.AreEqual(44100, clip.frequency);
		Assert.AreEqual(2, clip.samples);
		Assert.AreEqual("stereo", clip.name);
	}

	/// <summary>Files that aren't WAVs, unsupported encodings and files without data are refused with a reason.</summary>
	[Test]
	public void RefusesWhatItCannotRead()
	{
		Assert.That(() => WavFile.Read(Encoding.ASCII.GetBytes("not a wav file at all")), Throws.TypeOf<FormatException>().With.Message.Contains("not a WAV"));
		Assert.That(() => WavFile.Read(Wav(2, 1, 8000, 4, new byte[4])), Throws.TypeOf<FormatException>().With.Message.Contains("unsupported WAV encoding"));
		byte[] noData = Wav(1, 1, 8000, 16, new byte[0]);
		Array.Resize(ref noData, noData.Length - 8);
		Assert.That(() => WavFile.Read(noData), Throws.TypeOf<FormatException>().With.Message.Contains("without data"));
	}

	private static void AssertSamples(byte[] wav, params float[] expected)
	{
		(float[] samples, int channels, int frequency) = WavFile.Read(wav);
		Assert.AreEqual(1, channels);
		Assert.AreEqual(8000, frequency);
		Assert.AreEqual(expected.Length, samples.Length);
		for (int i = 0; i < expected.Length; i++)
		{
			Assert.AreEqual(expected[i], samples[i], 0.01f, "sample " + i);
		}
	}
}
