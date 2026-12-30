using System;
using System.IO;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Ironhide.IronJSON;

namespace Lokr.Studio
{
	/// <summary>The workbench session's size of its own art, always a percent of a game hero's height, worked out from the mod's files alone (the flipbook's pixels per unit and its standing frame's drawn height), so it reads the same before and after the stage draws it, after a save, after a reopen and after its poses are added: Size 100% stands as tall as Gerald.</summary>
	public sealed partial class WorkbenchSession
	{
		/// <summary>A game hero's height in its rig's units: Gerald standing (his first idle frame, as the stage draws him), what Size's 100% is.</summary>
		public const double HeroHeightUnits = 1.0;

		/// <summary>The fewest and most Size a step goes to, in percent.</summary>
		public const int LeastSize = 10, MostSize = 400;

		/// <summary>The fewest and most Size a typed percent takes.</summary>
		public const double LeastTypedSize = 5, MostTypedSize = 1000;

		/// <summary>How much one step of Size changes it, in percent.</summary>
		public const int SizeStep = 10;

		private string standSeen;

		private DateTime standTime;

		private long standLength;

		private int standPixels;

		/// <summary>Whether its own art was just chosen with no size of its own yet (its flipbook said no pixels per unit), so it is sized to a game hero once it is read.</summary>
		public bool SizeWanted { get; private set; }

		/// <summary>How tall its own art stands in the flipbook's pixels (Stand's first frame, its drawn part, from the frame's lowest to its highest pixel), or 0 when it has no frames yet.</summary>
		public int StandPixels
		{
			get
			{
				string folder = FlipbookSettingsPath == null ? null : Path.GetDirectoryName(FlipbookSettingsPath);
				string first = folder == null ? null : Path.Combine(folder, "Stand", "0.png");
				if (first == null || !File.Exists(first))
				{
					return 0;
				}
				FileInfo info = new FileInfo(first);
				if (first != standSeen || info.LastWriteTimeUtc != standTime || info.Length != standLength)
				{
					standSeen = first;
					standTime = info.LastWriteTimeUtc;
					standLength = info.Length;
					standPixels = 0;
					try
					{
						ArtImage image = ArtPng.Load(first);
						ArtRect drawn = image == null ? new ArtRect(0, 0, 0, 0) : image.OpaqueBounds();
						standPixels = drawn.IsEmpty ? image?.Height ?? 0 : drawn.Height;
					}
					catch (Exception exception) when (exception is IOException || exception is ArtReadException || exception is UnauthorizedAccessException)
					{
						standPixels = 0;
					}
				}
				return standPixels;
			}
		}

		/// <summary>Its own art's size as a percent of a game hero's height (StandPixels over its pixels per unit, over HeroHeightUnits), or null when it has no frames yet.</summary>
		public double? SizePercent
		{
			get
			{
				int pixels = StandPixels;
				double ppu = PixelsPerUnit;
				if (pixels <= 0 || ppu <= 0)
				{
					return null;
				}
				return pixels / ppu / HeroHeightUnits * 100.0;
			}
		}

		/// <summary>Its own art's size as a whole percent, or null.</summary>
		public int? SizeShown => SizePercent.HasValue ? (int?)(int)Math.Round(SizePercent.Value) : null;

		/// <summary>Sizes its own art to a percent of a game hero's height (its pixels per unit set from its standing height), a change Undo takes back; false when it has no frames yet.</summary>
		public bool SetSizePercent(double percent)
		{
			return SetSizePercent(percent, true);
		}

		private bool SetSizePercent(double percent, bool remember)
		{
			int pixels = StandPixels;
			if (pixels <= 0)
			{
				return false;
			}
			percent = Math.Max(LeastTypedSize, Math.Min(MostTypedSize, percent));
			return SetPixelsPerUnit(pixels / (HeroHeightUnits * percent / 100.0), remember);
		}

		/// <summary>Sizes its own art to a typed percent of a game hero's height (OwnValues.Size), a change Undo takes back: null when done, else why not (out of range, no frames yet, not written).</summary>
		public string TypeSizePercent(double percent)
		{
			if (percent < LeastTypedSize || percent > MostTypedSize)
			{
				TypedNumber.Read(percent.ToString(System.Globalization.CultureInfo.InvariantCulture), OwnValues.Size, out string problem);
				return problem;
			}
			return SetSizePercent(percent) ? null : StudioText.Sentence(StudioText.Get("workbench.size.not_changed"));
		}

		/// <summary>One step bigger (1) or smaller (-1), to the next whole step of SizeStep.</summary>
		public bool StepSize(int steps)
		{
			int? now = SizeShown;
			if (now == null)
			{
				return false;
			}
			int wanted = steps > 0 ? now.Value / SizeStep * SizeStep + SizeStep : (now.Value + SizeStep - 1) / SizeStep * SizeStep - SizeStep;
			return SetSizePercent(wanted);
		}

		/// <summary>Notes, before its own art is chosen, whether its flipbook has a size of its own (one already made for it is kept; new art is sized to a game hero once read).</summary>
		private void NoteSizeWanted()
		{
			string path = FlipbookSettingsPath;
			JSONNode settings = path != null && File.Exists(path) ? CharacterJson.Read(File.ReadAllText(path)) : null;
			SizeWanted = CharacterJson.Missing(settings) || !settings.HasKey("pixelsPerUnit");
		}

		/// <summary>Sizes its own art to a game hero once its art is read, when it was just chosen with no size of its own, as part of choosing it (one Undo takes back both); returns whether it did.</summary>
		public bool SizeIfWanted()
		{
			if (!SizeWanted || StandPixels <= 0)
			{
				return false;
			}
			SizeWanted = false;
			return SetSizePercent(100, false);
		}
	}
}
