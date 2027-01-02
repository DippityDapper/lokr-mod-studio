using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Lokr.Studio.Art;
using Lokr.Studio.Art.Png;

namespace Lokr.Studio.Adventures
{
	/// <summary>A picture of the modder's for an atlas (a polaroid's picture, one of the atlas's own parts), read as characters' art is (ArtSources: a PNG, an Aseprite file or its first tag, a Krita file or its first scene, a Photoshop file, a folder of PNG frames): its frames, each the whole canvas (one for a still picture), the rate they play at and whether they are drawn sharp (pixel art, as the character pipeline tells it: FlipbookWriter.LooksPixelArt); written into the mod as the game reads pictures (ModPictureFrames): a still as name.png, an animated one as a folder name/ of frames 0.png to N-1.png with a flipbook.json (fps, filter), played in a loop.</summary>
	public sealed class AtlasArt
	{
		/// <summary>The most pixels a frame is on its longer side; bigger art is shrunk (pixel art by whole steps, so its pixels stay sharp).</summary>
		public const int MostPixels = 1024;

		/// <summary>The most frames an animated picture keeps.</summary>
		public const int MostFrames = 120;

		/// <summary>The most pixels an animated picture's different frames hold together (32 million: 128 MB, in Mod Studio and in the game, which makes each frame a texture); more frames are shrunk further to fit.</summary>
		public const long MostArea = 32L * 1024 * 1024;

		/// <summary>The frame rate when the art doesn't say (PNG frames): the game's (ModPictureFrames' default).</summary>
		public const float DefaultFps = 12f;

		/// <summary>The fastest frame rate a picture can play at.</summary>
		public const float MostFps = 60f;

		/// <summary>An animated picture's settings file (ModPictureFrames.SettingsFile).</summary>
		public const string SettingsFile = "flipbook.json";

		/// <summary>Its frames in play order, all one size (a held frame is the same picture again).</summary>
		public readonly List<ArtImage> Frames = new List<ArtImage>();

		/// <summary>Frames a second.</summary>
		public float Fps = DefaultFps;

		/// <summary>Whether its pixels are drawn sharp (filter point), as for pixel art.</summary>
		public bool Sharp;

		/// <summary>Whether its art looked like pixel art when it was read.</summary>
		public bool LooksPixelArt;

		/// <summary>The file or folder it was read from, or null.</summary>
		public string Source;

		/// <summary>The art's own size before it was shrunk (its canvas), in pixels.</summary>
		public int DrawnWidth;

		/// <summary>The art's own height before it was shrunk, in pixels.</summary>
		public int DrawnHeight;

		/// <summary>Whether it plays (more than one frame).</summary>
		public bool Animated => Frames.Count > 1;

		/// <summary>Its first frame, for still previews.</summary>
		public ArtImage First => Frames.Count == 0 ? null : Frames[0];

		/// <summary>Its width in pixels.</summary>
		public int Width => First?.Width ?? 0;

		/// <summary>Its height in pixels.</summary>
		public int Height => First?.Height ?? 0;

		/// <summary>How long one loop takes, in seconds.</summary>
		public float Seconds => Frames.Count / Math.Max(0.01f, Fps);

		/// <summary>A still picture of one frame.</summary>
		public static AtlasArt Still(ArtImage image, bool sharp = false)
		{
			AtlasArt art = new AtlasArt { Sharp = sharp, DrawnWidth = image?.Width ?? 0, DrawnHeight = image?.Height ?? 0 };
			if (image != null)
			{
				art.Frames.Add(image);
			}
			return art;
		}

		/// <summary>Reads a file or folder of the modder's art: its first animation (an Aseprite file's first tag, a Krita file's first scene, a Photoshop file's first group, a folder's frames), each frame the whole canvas, shrunk to MostPixels on its longer side (and further when its different frames would hold more than MostArea pixels together), at its own frame rate (else DefaultFps), sharp when it looks like pixel art; null with why ("missing", "not_art", "empty", "unreadable").</summary>
		public static AtlasArt Read(string path, out string problem)
		{
			problem = null;
			if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) && !Directory.Exists(path))
			{
				problem = "missing";
				return null;
			}
			List<ArtPart> parts = ArtSources.Find(path);
			if (parts.Count == 0)
			{
				problem = "not_art";
				return null;
			}
			ArtAnimation used;
			try
			{
				ArtNotes notes = new ArtNotes();
				used = parts.SelectMany(p => p.Read(notes)).FirstOrDefault(a => a.Frames.Count > 0);
			}
			catch (Exception exception) when (exception is ArtReadException || exception is IOException || exception is FormatException || exception is InvalidDataException || exception is UnauthorizedAccessException)
			{
				problem = "unreadable";
				return null;
			}
			if (used == null || used.Bounds.IsEmpty)
			{
				problem = "empty";
				return null;
			}
			List<ArtImage> frames = used.Frames.Take(MostFrames).ToList();
			AtlasArt art = new AtlasArt { Source = Path.GetFullPath(path), Fps = used.Fps > 0 ? Math.Min(MostFps, used.Fps) : DefaultFps, DrawnWidth = frames[0].Width, DrawnHeight = frames[0].Height };
			List<ArtImage> distinct = frames.Distinct().ToList();
			art.LooksPixelArt = FlipbookWriter.LooksPixelArt(distinct, used.Bounds);
			art.Sharp = art.LooksPixelArt;
			ArtRect whole = new ArtRect(0, 0, frames[0].Width, frames[0].Height);
			int longest = Math.Max(whole.Width, whole.Height);
			double fit = Math.Min(1.0, Math.Min((double)MostPixels / longest, Math.Sqrt((double)MostArea / Math.Max(1L, (long)distinct.Count * whole.Width * whole.Height))));
			int width = whole.Width, height = whole.Height, step = 0;
			if (fit < 1.0)
			{
				if (art.LooksPixelArt)
				{
					step = (int)Math.Ceiling(1.0 / fit - 1e-9);
					width = (whole.Width + step - 1) / step;
					height = (whole.Height + step - 1) / step;
				}
				else
				{
					width = Math.Max(1, (int)Math.Round(whole.Width * fit));
					height = Math.Max(1, (int)Math.Round(whole.Height * fit));
				}
			}
			Dictionary<ArtImage, ArtImage> made = new Dictionary<ArtImage, ArtImage>();
			foreach (ArtImage frame in frames)
			{
				if (!made.TryGetValue(frame, out ArtImage shown))
				{
					shown = width == whole.Width && height == whole.Height ? frame : step > 0 ? ArtScale.Steps(frame, whole, step, width, height) : ArtScale.Area(frame, whole, width, height);
					made[frame] = shown;
				}
				art.Frames.Add(shown);
			}
			return art;
		}

		/// <summary>A picture of a mod's read back from its files as the game finds them (a still's one PNG, an animated picture's frames in order), at a frame rate and drawn sharp or not; null when a file can't be read.</summary>
		public static AtlasArt FromFiles(IList<string> files, float fps, bool sharp)
		{
			if (files == null || files.Count == 0)
			{
				return null;
			}
			AtlasArt art = new AtlasArt { Fps = fps > 0f ? fps : DefaultFps, Sharp = sharp, Source = files.Count == 1 ? files[0] : Path.GetDirectoryName(files[0]) };
			try
			{
				foreach (string file in files.Take(MostFrames))
				{
					art.Frames.Add(PngFramesReader.Load(file));
				}
			}
			catch (ArtReadException)
			{
				return null;
			}
			art.DrawnWidth = art.Width;
			art.DrawnHeight = art.Height;
			return art;
		}

		/// <summary>Whether a mod's picture says it is drawn sharp: an animated picture's flipbook.json, a still's settings file beside it (name.json, "filter"), as the game reads them; null when it says nothing (its mod's default).</summary>
		public static bool? SaysSharp(Ironhide.Legends.Model.Content.ModPictureFrames.Picture picture)
		{
			if (picture == null)
			{
				return null;
			}
			if (picture.animated || picture.files.Count == 0)
			{
				return picture.sharp;
			}
			string settings = Path.ChangeExtension(picture.files[0], ".json");
			try
			{
				return File.Exists(settings) && ArtJson.Parse(File.ReadAllText(settings)) is ArtJsonObject json ? Effects.SharpPixels.Read(json.Get(Effects.SharpPixels.Key)) : null;
			}
			catch (Exception exception) when (exception is ArtJsonException || exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}

		/// <summary>A copy playing at another rate (clamped to 1 to MostFps).</summary>
		public AtlasArt At(float fps)
		{
			AtlasArt copy = Copy();
			copy.Fps = Math.Max(1f, Math.Min(MostFps, fps));
			return copy;
		}

		/// <summary>A copy drawn sharp or blended.</summary>
		public AtlasArt Drawn(bool sharp)
		{
			AtlasArt copy = Copy();
			copy.Sharp = sharp;
			return copy;
		}

		/// <summary>The frame shown at a time (seconds since it started, looping).</summary>
		public ArtImage FrameAt(double seconds)
		{
			if (Frames.Count <= 1)
			{
				return First;
			}
			int index = (int)Math.Floor(seconds * Fps) % Frames.Count;
			return Frames[index < 0 ? index + Frames.Count : index];
		}

		/// <summary>Its frame rate as text (up to two decimals).</summary>
		public string FpsText => Fps.ToString("0.##", CultureInfo.InvariantCulture);

		/// <summary>The files it is written as for an image name, in a folder, for a mod that draws its pictures sharp or not by default (its filter written only where it differs, as SharpPixels writes one): a still's name.png (and name.json with its "filter"), an animated picture's name/0.png to N-1.png and name/flipbook.json (its fps, and its filter), each with its bytes.</summary>
		public List<(string path, byte[] bytes)> Files(string folder, string name, bool modSharp = false)
		{
			string filter = Sharp == modSharp ? null : Effects.SharpPixels.Word(Sharp);
			List<(string path, byte[] bytes)> files = new List<(string, byte[])>();
			if (Frames.Count == 0)
			{
				return files;
			}
			if (!Animated)
			{
				files.Add((Path.Combine(folder, name + ".png"), ArtPng.Encode(First, CompressionLevel.Optimal)));
				if (filter != null)
				{
					files.Add((Path.Combine(folder, name + ".json"), System.Text.Encoding.UTF8.GetBytes("{\n\t\"filter\": \"" + filter + "\"\n}\n")));
				}
				return files;
			}
			string frames = Path.Combine(folder, name);
			Dictionary<ArtImage, byte[]> encoded = new Dictionary<ArtImage, byte[]>();
			for (int i = 0; i < Frames.Count; i++)
			{
				if (!encoded.TryGetValue(Frames[i], out byte[] png))
				{
					png = ArtPng.Encode(Frames[i], CompressionLevel.Optimal);
					encoded[Frames[i]] = png;
				}
				files.Add((Path.Combine(frames, i.ToString(CultureInfo.InvariantCulture) + ".png"), png));
			}
			string settings = "{\n\t\"fps\": " + Fps.ToString("0.###", CultureInfo.InvariantCulture) + (filter != null ? ",\n\t\"filter\": \"" + filter + "\"" : "") + "\n}\n";
			files.Add((Path.Combine(frames, SettingsFile), System.Text.Encoding.UTF8.GetBytes(settings)));
			return files;
		}

		/// <summary>What it holds as one text (its frames' identities, rate and filter), so a draft's state tells two apart.</summary>
		public string Key => string.Join(":", Frames.Select(f => f.GetHashCode().ToString(CultureInfo.InvariantCulture))) + "@" + FpsText + (Sharp ? "s" : "");

		private AtlasArt Copy()
		{
			AtlasArt copy = new AtlasArt { Fps = Fps, Sharp = Sharp, LooksPixelArt = LooksPixelArt, Source = Source, DrawnWidth = DrawnWidth, DrawnHeight = DrawnHeight };
			copy.Frames.AddRange(Frames);
			return copy;
		}
	}
}
