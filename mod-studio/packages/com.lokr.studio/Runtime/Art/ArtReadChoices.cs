using System;
using System.Collections.Generic;

namespace Lokr.Studio.Art
{
	/// <summary>How a grid sprite sheet is cut: frames of a size (FrameWidth by FrameHeight), or so many across and down (Columns by Rows), inside a margin round the sheet and a gap between frames, left to right then top to bottom.</summary>
	public sealed class SheetGrid
	{
		/// <summary>A frame's width in pixels (0: from Columns).</summary>
		public int FrameWidth;
		/// <summary>A frame's height in pixels (0: from Rows).</summary>
		public int FrameHeight;
		/// <summary>How many frames across (0: from FrameWidth).</summary>
		public int Columns;
		/// <summary>How many frames down (0: from FrameHeight).</summary>
		public int Rows;
		/// <summary>Pixels left empty round the sheet's edge.</summary>
		public int Margin;
		/// <summary>Pixels left empty between frames.</summary>
		public int Gap;

		/// <summary>Whether it says how to cut a sheet (a frame size or a number of frames each way).</summary>
		public bool Valid => (FrameWidth > 0 || Columns > 0) && (FrameHeight > 0 || Rows > 0) && Margin >= 0 && Gap >= 0;

		/// <summary>The frames it cuts from a sheet of a size, left to right then top to bottom (none when they don't fit).</summary>
		public List<ArtRect> Cells(int width, int height)
		{
			List<ArtRect> cells = new List<ArtRect>();
			int fw, fh, cols, rows;
			if (!Measure(width, height, out fw, out fh, out cols, out rows))
				return cells;
			for (int r = 0; r < rows; r++)
				for (int c = 0; c < cols; c++)
					cells.Add(new ArtRect(Margin + c * (fw + Gap), Margin + r * (fh + Gap), fw, fh));
			return cells;
		}

		/// <summary>The frame size and how many fit each way on a sheet of a size; false when no frame fits.</summary>
		public bool Measure(int width, int height, out int frameWidth, out int frameHeight, out int columns, out int rows)
		{
			frameWidth = frameHeight = columns = rows = 0;
			if (!Valid || width <= 0 || height <= 0)
				return false;
			int innerW = width - 2 * Margin, innerH = height - 2 * Margin;
			if (FrameWidth > 0)
			{
				frameWidth = FrameWidth;
				columns = Columns > 0 ? Columns : (innerW + Gap) / (FrameWidth + Gap);
			}
			else
			{
				columns = Columns;
				frameWidth = (innerW - (Columns - 1) * Gap) / Columns;
			}
			if (FrameHeight > 0)
			{
				frameHeight = FrameHeight;
				rows = Rows > 0 ? Rows : (innerH + Gap) / (FrameHeight + Gap);
			}
			else
			{
				rows = Rows;
				frameHeight = (innerH - (Rows - 1) * Gap) / Rows;
			}
			while (columns > 0 && Margin + columns * frameWidth + (columns - 1) * Gap > width)
				columns--;
			while (rows > 0 && Margin + rows * frameHeight + (rows - 1) * Gap > height)
				rows--;
			return frameWidth > 0 && frameHeight > 0 && columns > 0 && rows > 0;
		}

		/// <summary>A grid read from its kept object (null when it says nothing usable).</summary>
		public static SheetGrid From(ArtJsonObject o)
		{
			if (o == null)
				return null;
			SheetGrid g = new SheetGrid { FrameWidth = Whole(o.Get("width")), FrameHeight = Whole(o.Get("height")), Columns = Whole(o.Get("columns")), Rows = Whole(o.Get("rows")), Margin = Whole(o.Get("margin")), Gap = Whole(o.Get("gap")) };
			return g.Valid ? g : null;
		}

		/// <summary>The grid as its kept object (only what it says).</summary>
		public ArtJsonObject ToJson()
		{
			ArtJsonObject o = new ArtJsonObject();
			if (FrameWidth > 0)
				o.Set("width", (double)FrameWidth);
			if (FrameHeight > 0)
				o.Set("height", (double)FrameHeight);
			if (Columns > 0)
				o.Set("columns", (double)Columns);
			if (Rows > 0)
				o.Set("rows", (double)Rows);
			if (Margin > 0)
				o.Set("margin", (double)Margin);
			if (Gap > 0)
				o.Set("gap", (double)Gap);
			return o;
		}

		/// <summary>A copy.</summary>
		public SheetGrid Clone()
		{
			return new SheetGrid { FrameWidth = FrameWidth, FrameHeight = FrameHeight, Columns = Columns, Rows = Rows, Margin = Margin, Gap = Gap };
		}

		/// <summary>A kept number as a whole one (0 when it isn't one).</summary>
		static int Whole(object v)
		{
			return v is double d && d > 0 && d < 1e6 ? (int)Math.Round(d) : 0;
		}

		/// <summary>The frame sides a guess tries, biggest first.</summary>
		static readonly int[] Sides = { 512, 384, 256, 192, 128, 96, 64, 48, 32, 24, 16 };

		/// <summary>A guess at how a sheet of a size is cut: square frames as tall as a strip (at least twice as wide as tall, its width a whole number of its height), else the biggest of the usual frame sides that divides each way into two or more (one frame the whole way when none does).</summary>
		public static SheetGrid Guess(int width, int height)
		{
			if (height > 0 && width >= 2 * height && width % height == 0)
				return new SheetGrid { FrameWidth = height, FrameHeight = height };
			int fw = Array.Find(Sides, s => width % s == 0 && width / s >= 2);
			int fh = Array.Find(Sides, s => height % s == 0 && height / s >= 2);
			return new SheetGrid { FrameWidth = fw > 0 ? fw : Math.Max(1, width), FrameHeight = fh > 0 ? fh : Math.Max(1, height) };
		}
	}

	/// <summary>Animations typed for art whose frames are picked by name or number (a sheet's, a pack of named poses'): each its artist's name and its frames as typed (ArtFrameText), in order.</summary>
	public sealed class ArtPicks
	{
		/// <summary>The animations: name and frames as typed.</summary>
		public readonly List<KeyValuePair<string, string>> Animations = new List<KeyValuePair<string, string>>();

		/// <summary>Whether any was typed (then they are the art's animations, in place of those its names or tags make).</summary>
		public bool Any => Animations.Count > 0;

		/// <summary>Picks read from their kept object ({name: frames}).</summary>
		public static ArtPicks From(ArtJsonObject o)
		{
			ArtPicks p = new ArtPicks();
			if (o != null)
				foreach (string k in o.Keys)
					if (o.Get(k) is string s && k.Trim().Length > 0)
						p.Animations.Add(new KeyValuePair<string, string>(k, s));
			return p;
		}

		/// <summary>The picks as their kept object.</summary>
		public ArtJsonObject ToJson()
		{
			ArtJsonObject o = new ArtJsonObject();
			foreach (KeyValuePair<string, string> kv in Animations)
				o.Set(kv.Key, kv.Value);
			return o;
		}
	}

	/// <summary>How a sheet file is read: its grid (a plain PNG cut into frames; null for a sheet with its own data file) and its animations typed.</summary>
	public sealed class SheetChoice
	{
		/// <summary>How a plain PNG is cut, or null.</summary>
		public SheetGrid Grid;
		/// <summary>The animations typed (none: those its rows, tags or frame names make).</summary>
		public ArtPicks Picks = new ArtPicks();

		/// <summary>The choice as one text, telling a part read with it from one read otherwise.</summary>
		public string Text => ArtJson.Write(ToJson());

		/// <summary>A choice read from its kept object.</summary>
		public static SheetChoice From(ArtJsonObject o)
		{
			return o == null ? null : new SheetChoice { Grid = SheetGrid.From(o.Get("grid") as ArtJsonObject), Picks = ArtPicks.From(o.Get("animations") as ArtJsonObject) };
		}

		/// <summary>The choice as its kept object.</summary>
		public ArtJsonObject ToJson()
		{
			ArtJsonObject o = new ArtJsonObject();
			if (Grid != null)
				o.Set("grid", Grid.ToJson());
			if (Picks.Any)
				o.Set("animations", Picks.ToJson());
			return o;
		}
	}

	/// <summary>The choices that change how a unit's art is read (kept in its art settings: FlipbookChoices.Reading): the loose PNG frames of a folder read as a pack of named poses with their animations typed, and how each sheet is cut and its animations typed, by the sheet file's name.</summary>
	public sealed class ArtReadChoices
	{
		/// <summary>Whether a folder's loose PNG files are named poses (idle, walk0 to walk7, hit, ...) rather than numbered frames grouped by name.</summary>
		public bool Poses;
		/// <summary>The animations typed from the poses (none: one per pose name, walk0 to walk7 as Walk).</summary>
		public ArtPicks PosePicks = new ArtPicks();
		/// <summary>Each sheet's choice, by its file's name.</summary>
		public readonly Dictionary<string, SheetChoice> Sheets = new Dictionary<string, SheetChoice>(StringComparer.Ordinal);

		/// <summary>A sheet's choice by its file (its name), or null.</summary>
		public SheetChoice Sheet(string file)
		{
			SheetChoice c;
			return file != null && Sheets.TryGetValue(System.IO.Path.GetFileName(file), out c) ? c : null;
		}

		/// <summary>The poses' choice as one text, telling a part read with it from one read otherwise.</summary>
		public string PosesText => ArtJson.Write(PosePicks.ToJson());
	}
}
