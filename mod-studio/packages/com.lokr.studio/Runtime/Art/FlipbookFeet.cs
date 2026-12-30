using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Studio.Art
{
	/// <summary>A standing frame whose feet are off the ground line: its animation, its frames (a run of frames off alike, first to last) and how far (pixels of its frame, above the line when more than 0).</summary>
	public sealed class FeetOff
	{
		/// <summary>The animation, as the game plays it.</summary>
		public string Animation = "";

		/// <summary>The first frame off.</summary>
		public int First;

		/// <summary>The last frame off alike (First when one).</summary>
		public int Last;

		/// <summary>How far off, in the frame's pixels: above the line when more than 0, below when less.</summary>
		public int Pixels;
	}

	/// <summary>The feet check of a flipbook (the kit's FlipbookFrames.OffTheGround): read from its frames as written for a flipbook without its art (art read live is measured before a shadow is drawn under it: ArtImportReport.FeetOff), every frame of the animations the unit plays standing (FlipbookGround.Standing) whose feet, its lowest solid row (FlipbookGround.Solid, so a soft shadow under them doesn't count), are more than FlipbookGround.Tolerance pixels off the ground line (its pivot), runs of frames off alike together. Frames are read once per change of their files.</summary>
	public static class FlipbookFeet
	{
		/// <summary>Each frame file's lowest solid row from its top, by its path, with the file's time and length when measured.</summary>
		static readonly Dictionary<string, (DateTime written, long length, int lowest, int height)> Measured = new Dictionary<string, (DateTime, long, int, int)>(StringComparer.Ordinal);

		/// <summary>The standing frames of a flipbook whose feet are off its ground line, in animation and frame order, runs off alike together.</summary>
		public static List<FeetOff> Check(FlipbookDetails flipbook)
		{
			List<(string animation, int frame, int pixels)> found = new List<(string, int, int)>();
			if (flipbook == null || flipbook.Height <= 0)
				return new List<FeetOff>();
			foreach (FlipbookAnimation a in flipbook.Animations.Where(a => FlipbookGround.IsStanding(a.Name)))
			{
				for (int f = 0; f < a.Files.Count; f++)
				{
					(int lowest, int height) = Measure(a.Files[f]);
					if (lowest < 0 || height <= 0)
						continue;
					int ground = (int)Math.Round(height - flipbook.PivotY * height);
					int pixels = ground - (lowest + 1);
					if (Math.Abs(pixels) > FlipbookGround.Tolerance)
						found.Add((a.Name, f, pixels));
				}
			}
			return Runs(found);
		}

		/// <summary>Frames off the ground line (each animation's in frame order) as runs: frames in a row off alike together.</summary>
		public static List<FeetOff> Runs(IEnumerable<(string animation, int frame, int pixels)> frames)
		{
			List<FeetOff> off = new List<FeetOff>();
			foreach ((string animation, int frame, int pixels) in frames)
			{
				FeetOff last = off.LastOrDefault();
				if (last != null && last.Animation == animation && last.Last == frame - 1 && last.Pixels == pixels)
					last.Last = frame;
				else
					off.Add(new FeetOff { Animation = animation, First = frame, Last = frame, Pixels = pixels });
			}
			return off;
		}

		/// <summary>How many frames a check found off.</summary>
		public static int Count(IEnumerable<FeetOff> off)
		{
			return off.Sum(o => o.Last - o.First + 1);
		}

		/// <summary>A frame file's lowest solid row from its top and its height (-1 when it has none or can't be read), measured again only when the file changed.</summary>
		static (int lowest, int height) Measure(string path)
		{
			try
			{
				if (!ArtFileTimes.Get(path, out long size, out long ticks))
					return (-1, 0);
				DateTime written = new DateTime(ticks, DateTimeKind.Utc);
				lock (Measured)
				{
					if (Measured.TryGetValue(path, out (DateTime written, long length, int lowest, int height) known) && known.written == written && known.length == size)
						return (known.lowest, known.height);
				}
				ArtImage frame = ArtPng.Load(path);
				int lowest = FlipbookGround.LowestSolid(frame);
				lock (Measured)
					Measured[path] = (written, size, lowest, frame.Height);
				return (lowest, frame.Height);
			}
			catch (Exception e)
			{
				if (!(e is IOException || e is UnauthorizedAccessException || e is ArtReadException))
					throw;
				return (-1, 0);
			}
		}
	}
}
