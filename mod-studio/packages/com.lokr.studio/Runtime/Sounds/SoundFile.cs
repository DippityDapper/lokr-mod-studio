using System;
using System.IO;
using System.Text;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Sounds
{
	/// <summary>The kinds of sound file: a WAV or an OGG, which the game reads, or anything else, which it doesn't.</summary>
	public enum SoundKind
	{
		Wav,
		Ogg,
		Other
	}

	/// <summary>What can be wrong with a sound file, as codes (SoundWords words them): not a sound file, an MP3 (the game reads only WAV and OGG), a WAV or OGG the game can't read, one without sound, one longer than a moment's sound usually is (a warning), a file that isn't there.</summary>
	public static class SoundProblems
	{
		/// <summary>Not a sound file the program knows.</summary>
		public const string NotSound = "not_sound";

		/// <summary>An MP3, which the game doesn't read.</summary>
		public const string Mp3 = "mp3";

		/// <summary>A WAV or OGG the game can't read (its Why says what), left out of its group by the game.</summary>
		public const string Unreadable = "unreadable";

		/// <summary>A file with no sound in it.</summary>
		public const string Empty = "empty";

		/// <summary>Longer than SoundFile.LongSeconds: it plays whole each time, over what follows (a warning).</summary>
		public const string Long = "long";

		/// <summary>No such file.</summary>
		public const string Missing = "missing";
	}

	/// <summary>A sound file as the program read it: its path, its kind, channels, rate and length, and what is wrong with it (a SoundProblems code with the reader's own words for an unreadable one), if anything.</summary>
	public sealed class SoundFileInfo
	{
		/// <summary>Its full path.</summary>
		public string Path;

		/// <summary>Its kind.</summary>
		public SoundKind Kind;

		/// <summary>Its channels (1 mono, 2 stereo), 0 when not read.</summary>
		public int Channels;

		/// <summary>Its samples a second, 0 when not read.</summary>
		public int Rate;

		/// <summary>How long it plays, in seconds.</summary>
		public double Seconds;

		/// <summary>What is wrong with it (SoundProblems), or null.</summary>
		public string Problem;

		/// <summary>For an unreadable file, the reader's own words (the game's WAV reader's, in English as the game logs them), else null.</summary>
		public string Why;

		/// <summary>Whether the game reads and plays it (a long one does).</summary>
		public bool Plays => Problem == null || Problem == SoundProblems.Long;
	}

	/// <summary>Reads sound files as the game would before a mod gets them: a WAV through the game's own reader (WavFile: PCM at 8, 16, 24 or 32 bits or 32-bit float), an OGG's Vorbis headers and last page for its channels, rate and length (the game decodes it with Unity's own decoder, which needs a player; Opus in an OGG is refused), an MP3 or anything else named for what it is.</summary>
	public static class SoundFile
	{
		/// <summary>The extensions of the files the game reads as sounds.</summary>
		public static readonly string[] Extensions = { ".wav", ".ogg" };

		/// <summary>Longer than this many seconds, a moment's or an ability's sound is noted as long.</summary>
		public const double LongSeconds = 10;

		/// <summary>The kind of a file by its extension.</summary>
		public static SoundKind KindOf(string path)
		{
			string extension = System.IO.Path.GetExtension(path ?? "").ToLowerInvariant();
			return extension == ".wav" ? SoundKind.Wav : extension == ".ogg" ? SoundKind.Ogg : SoundKind.Other;
		}

		/// <summary>Whether a file's extension is one the game reads as a sound.</summary>
		public static bool IsSound(string path)
		{
			return KindOf(path) != SoundKind.Other;
		}

		/// <summary>Reads a file on disk.</summary>
		public static SoundFileInfo Inspect(string path)
		{
			SoundFileInfo info = new SoundFileInfo { Path = path, Kind = KindOf(path) };
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
			{
				info.Problem = SoundProblems.Missing;
				return info;
			}
			byte[] bytes;
			try
			{
				bytes = File.ReadAllBytes(path);
			}
			catch (Exception exception)
			{
				info.Problem = SoundProblems.Unreadable;
				info.Why = exception.Message;
				return info;
			}
			return Inspect(bytes, path);
		}

		/// <summary>Reads a file's bytes, its kind taken from what the bytes are (a WAV named .ogg is still read as a WAV, and so noted unreadable for the game, which goes by the name).</summary>
		public static SoundFileInfo Inspect(byte[] bytes, string path)
		{
			SoundFileInfo info = new SoundFileInfo { Path = path, Kind = KindOf(path) };
			bytes = bytes ?? new byte[0];
			if (IsMp3(bytes) || string.Equals(System.IO.Path.GetExtension(path ?? ""), ".mp3", StringComparison.OrdinalIgnoreCase))
			{
				info.Problem = SoundProblems.Mp3;
				return info;
			}
			bool wav = Ascii(bytes, 0) == "RIFF" && Ascii(bytes, 8) == "WAVE";
			bool ogg = Ascii(bytes, 0) == "OggS";
			if (!wav && !ogg)
			{
				info.Problem = info.Kind == SoundKind.Other ? SoundProblems.NotSound : SoundProblems.Unreadable;
				info.Why = info.Kind == SoundKind.Other ? null : "not a " + (info.Kind == SoundKind.Wav ? "WAV" : "OGG") + " file";
				return info;
			}
			if (info.Kind == SoundKind.Other || (wav && info.Kind != SoundKind.Wav) || (ogg && info.Kind != SoundKind.Ogg))
			{
				info.Problem = SoundProblems.Unreadable;
				info.Why = "a " + (wav ? "WAV" : "OGG") + " file named " + System.IO.Path.GetFileName(path ?? "");
				return info;
			}
			try
			{
				if (wav)
				{
					(float[] samples, int channels, int frequency) = WavFile.Read(bytes);
					info.Channels = channels;
					info.Rate = frequency;
					info.Seconds = channels > 0 && frequency > 0 ? (double)samples.Length / channels / frequency : 0;
				}
				else
				{
					(int channels, int rate, long samples) = Ogg(bytes);
					info.Channels = channels;
					info.Rate = rate;
					info.Seconds = rate > 0 ? (double)samples / rate : 0;
				}
			}
			catch (FormatException exception)
			{
				info.Problem = SoundProblems.Unreadable;
				info.Why = exception.Message;
				return info;
			}
			if (info.Seconds <= 0)
			{
				info.Problem = SoundProblems.Empty;
			}
			else if (info.Seconds > LongSeconds)
			{
				info.Problem = SoundProblems.Long;
			}
			return info;
		}

		/// <summary>An OGG's channels, rate and samples from its Vorbis identification header and its last page's granule position; throws FormatException for an OGG that isn't Vorbis.</summary>
		public static (int channels, int rate, long samples) Ogg(byte[] bytes)
		{
			if (Ascii(bytes, 0) != "OggS" || bytes.Length < 28)
			{
				throw new FormatException("not an OGG file");
			}
			int segments = bytes[26];
			int body = 27 + segments;
			if (body + 16 > bytes.Length)
			{
				throw new FormatException("an OGG file cut short");
			}
			if (Ascii(bytes, body, 8) == "OpusHead")
			{
				throw new FormatException("Opus in an OGG file, which the game doesn't read; save it as Vorbis");
			}
			if (bytes[body] != 1 || Ascii(bytes, body + 1, 6) != "vorbis")
			{
				throw new FormatException("an OGG file without Vorbis sound");
			}
			int channels = bytes[body + 11];
			int rate = BitConverter.ToInt32(bytes, body + 12);
			long samples = 0;
			for (int at = bytes.Length - 27; at >= 0; at--)
			{
				if (bytes[at] == (byte)'O' && Ascii(bytes, at) == "OggS")
				{
					samples = BitConverter.ToInt64(bytes, at + 6);
					break;
				}
			}
			if (channels <= 0 || rate <= 0)
			{
				throw new FormatException("an OGG file whose Vorbis header names no channels or rate");
			}
			return (channels, rate, Math.Max(0, samples));
		}

		/// <summary>A 16-bit PCM WAV file of samples (interleaved, -1 to 1), as the game reads it.</summary>
		public static byte[] Wav(float[] samples, int channels, int rate)
		{
			using (MemoryStream stream = new MemoryStream())
			using (BinaryWriter writer = new BinaryWriter(stream))
			{
				int data = samples.Length * 2;
				writer.Write(Encoding.ASCII.GetBytes("RIFF"));
				writer.Write(36 + data);
				writer.Write(Encoding.ASCII.GetBytes("WAVE"));
				writer.Write(Encoding.ASCII.GetBytes("fmt "));
				writer.Write(16);
				writer.Write((short)1);
				writer.Write((short)channels);
				writer.Write(rate);
				writer.Write(rate * channels * 2);
				writer.Write((short)(channels * 2));
				writer.Write((short)16);
				writer.Write(Encoding.ASCII.GetBytes("data"));
				writer.Write(data);
				foreach (float sample in samples)
				{
					writer.Write((short)Math.Round(Math.Max(-1f, Math.Min(1f, sample)) * 32767f));
				}
				writer.Flush();
				return stream.ToArray();
			}
		}

		/// <summary>A short tone as a WAV file (mono, 22050 a second), fading out: the program's example sound and the tests'.</summary>
		public static byte[] Tone(double seconds, double frequency, float loudness = 0.4f)
		{
			const int rate = 22050;
			int count = Math.Max(1, (int)(seconds * rate));
			float[] samples = new float[count];
			for (int i = 0; i < count; i++)
			{
				double fade = 1.0 - (double)i / count;
				samples[i] = (float)(Math.Sin(2 * Math.PI * frequency * i / rate) * loudness * fade);
			}
			return Wav(samples, 1, rate);
		}

		private static bool IsMp3(byte[] bytes)
		{
			return Ascii(bytes, 0, 3) == "ID3" || bytes.Length > 2 && bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0 && Ascii(bytes, 0) != "RIFF";
		}

		private static string Ascii(byte[] bytes, int at, int length = 4)
		{
			return bytes != null && at >= 0 && at + length <= bytes.Length ? Encoding.ASCII.GetString(bytes, at, length) : "";
		}
	}
}
