using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Lokr.Studio.Art.Aseprite;
using Lokr.Studio.Art.Png;

namespace Lokr.Studio.Art.Sheets
{
	/// <summary>One frame of a sprite sheet: its name, where it is on the sheet, whether the packer turned it a quarter clockwise, the canvas it was cut from and where it sits on it (a trimmed frame), and how long it lasts (0: not said).</summary>
	public sealed class SheetFrame
	{
		/// <summary>Its name (a packer's file name without its extension, a grid cell's number).</summary>
		public string Name = "";
		/// <summary>Where it is on the sheet (as stored: a turned frame is Height wide).</summary>
		public ArtRect Rect;
		/// <summary>Whether it is stored turned a quarter clockwise.</summary>
		public bool Rotated;
		/// <summary>The canvas it was cut from.</summary>
		public int CanvasWidth;
		/// <summary>The canvas it was cut from.</summary>
		public int CanvasHeight;
		/// <summary>Where its pixels sit on the canvas (its trimmed part's left and top).</summary>
		public int X;
		/// <summary>Where its pixels sit on the canvas (its trimmed part's left and top).</summary>
		public int Y;
		/// <summary>How long it lasts in milliseconds (0: not said).</summary>
		public int Duration;
	}

	/// <summary>A sprite sheet as read: its picture, its kind (a grid cut by the program, or Aseprite's or TexturePacker's data file), its frames, Aseprite's tags, and the feet and points Aseprite's slices mark.</summary>
	public sealed class SheetData
	{
		/// <summary>A plain PNG cut by a grid.</summary>
		public const string Grid = "grid";
		/// <summary>Aseprite's sheet data (its JSON, hash or array).</summary>
		public const string Aseprite = "aseprite";
		/// <summary>TexturePacker's JSON (hash or array), or another packer writing the same.</summary>
		public const string TexturePacker = "texturepacker";

		/// <summary>The data file (or the PNG for a grid).</summary>
		public string File = "";
		/// <summary>The sheet's picture.</summary>
		public string Image = "";
		/// <summary>Grid, Aseprite or TexturePacker.</summary>
		public string Kind = Grid;
		/// <summary>The frames in order.</summary>
		public readonly List<SheetFrame> Frames = new List<SheetFrame>();
		/// <summary>Aseprite's tags (frames From to To).</summary>
		public readonly List<AseTag> Tags = new List<AseTag>();
		/// <summary>Where a slice marks the feet on a canvas, or null.</summary>
		public ArtFeet Feet;
		/// <summary>Attach points slices mark, by the game's name for them.</summary>
		public readonly Dictionary<string, ArtPoint> Points = new Dictionary<string, ArtPoint>();
		/// <summary>The grid it was cut by (Grid only): columns across.</summary>
		public int Columns;
		/// <summary>The grid it was cut by (Grid only): rows down.</summary>
		public int Rows;

		/// <summary>The frames' names, in order.</summary>
		public List<string> Names()
		{
			List<string> names = new List<string>();
			foreach (SheetFrame f in Frames)
				names.Add(f.Name);
			return names;
		}
	}

	/// <summary>Sprite sheets as art: a plain PNG cut by a grid (frames of a size, or so many across and down), or a sheet with its data file, Aseprite's (frames, durations, tags and slices) or TexturePacker's (frames by name; hash or array, trimmed and turned frames put back). Each animation is a tag, a row of a grid, or frames sharing a name (walk_01 ...), unless animations were typed (ArtPicks: frames by name or number, with holds and runs).</summary>
	public static class SheetReader
	{
		/// <summary>A sheet's data file's extension.</summary>
		public const string DataExtension = ".json";

		/// <summary>The data files read and what they named as their picture, by file and stamp (so watching a sheet doesn't read its data every look).</summary>
		static readonly Dictionary<string, KeyValuePair<long, string>> imageOf = new Dictionary<string, KeyValuePair<long, string>>(StringComparer.Ordinal);

		/// <summary>Whether a file is a sheet's data file: a .json naming a picture and holding frames (Aseprite's, TexturePacker's).</summary>
		public static bool IsData(string path)
		{
			return path != null && Path.GetExtension(path).ToLowerInvariant() == DataExtension && ImageOf(path) != null;
		}

		/// <summary>The picture a sheet's data file names (beside it), or null when it isn't one; kept while the file is unchanged.</summary>
		public static string ImageOf(string json)
		{
			long size, ticks;
			if (!ArtFileTimes.Get(json, out size, out ticks))
				return null;
			long stamp = size * 31 + ticks;
			lock (imageOf)
			{
				KeyValuePair<long, string> kept;
				if (imageOf.TryGetValue(json, out kept) && kept.Key == stamp)
					return kept.Value;
			}
			string image = null;
			try
			{
				if (size < 16 * 1024 * 1024 && ArtJson.Parse(File.ReadAllText(json)) is ArtJsonObject root && (root.Get("frames") is ArtJsonObject || root.Get("frames") is List<object>) && root.Get("meta") is ArtJsonObject meta)
				{
					string named = meta.Get("image") as string;
					string folder = Path.GetDirectoryName(Path.GetFullPath(json));
					string beside = Path.Combine(folder, Path.GetFileNameWithoutExtension(json) + PngFramesReader.Extension);
					image = !string.IsNullOrEmpty(named) ? Path.GetFullPath(Path.Combine(folder, named.Replace('\\', Path.DirectorySeparatorChar))) : beside;
				}
			}
			catch (Exception e)
			{
				if (!(e is FormatException || e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException))
					throw;
			}
			lock (imageOf)
				imageOf[json] = new KeyValuePair<long, string>(stamp, image);
			return image;
		}

		/// <summary>A sheet's data file read; throws ArtReadException naming it when it can't be read.</summary>
		public static SheetData ReadData(string json)
		{
			string name = Path.GetFileName(json);
			ArtJsonObject root;
			try
			{
				root = ArtJson.Parse(File.ReadAllText(json)) as ArtJsonObject;
			}
			catch (Exception e)
			{
				if (!(e is FormatException || e is IOException || e is UnauthorizedAccessException))
					throw;
				throw new ArtReadException(new ArtNote(ArtCode.SheetUnreadable, name, "", "why", e.Message), e);
			}
			ArtJsonObject meta = root?.Get("meta") as ArtJsonObject;
			if (root == null || meta == null)
				throw new ArtReadException(new ArtNote(ArtCode.SheetUnreadable, name, "", "why", "no frames and meta"), null);
			SheetData data = new SheetData { File = Path.GetFullPath(json), Image = ImageOf(json) ?? "" };
			string app = meta.Get("app") as string ?? "";
			data.Kind = app.IndexOf("aseprite", StringComparison.OrdinalIgnoreCase) >= 0 ? SheetData.Aseprite : SheetData.TexturePacker;
			if (root.Get("frames") is ArtJsonObject hash)
			{
				foreach (string key in hash.Keys)
					if (hash.Get(key) is ArtJsonObject f)
						data.Frames.Add(Frame(key, f));
			}
			else if (root.Get("frames") is List<object> array)
			{
				for (int i = 0; i < array.Count; i++)
					if (array[i] is ArtJsonObject f)
						data.Frames.Add(Frame(f.Get("filename") as string ?? i.ToString(CultureInfo.InvariantCulture), f));
			}
			if (meta.Get("frameTags") is List<object> tags)
				foreach (object t in tags)
					if (t is ArtJsonObject tag && tag.Get("name") is string tagName)
						data.Tags.Add(new AseTag { Name = tagName, From = Whole(tag.Get("from")), To = Whole(tag.Get("to")), Direction = Direction(tag.Get("direction") as string), Repeat = Whole(tag.Get("repeat")) });
			if (meta.Get("slices") is List<object> slices)
				Slices(data, slices);
			return data;
		}

		/// <summary>A frame of a data file by its name and object.</summary>
		static SheetFrame Frame(string name, ArtJsonObject f)
		{
			ArtJsonObject rect = f.Get("frame") as ArtJsonObject;
			ArtJsonObject placed = f.Get("spriteSourceSize") as ArtJsonObject;
			ArtJsonObject canvas = f.Get("sourceSize") as ArtJsonObject;
			bool rotated = f.Get("rotated") is bool r && r;
			int w = Whole(rect?.Get("w")), h = Whole(rect?.Get("h"));
			SheetFrame frame = new SheetFrame
			{
				Name = Stem(name),
				Rotated = rotated,
				Rect = new ArtRect(Whole(rect?.Get("x")), Whole(rect?.Get("y")), rotated ? h : w, rotated ? w : h),
				X = placed != null ? Whole(placed.Get("x")) : 0,
				Y = placed != null ? Whole(placed.Get("y")) : 0,
				CanvasWidth = canvas != null ? Whole(canvas.Get("w")) : w,
				CanvasHeight = canvas != null ? Whole(canvas.Get("h")) : h,
				Duration = Whole(f.Get("duration"))
			};
			if (frame.CanvasWidth <= 0)
				frame.CanvasWidth = w;
			if (frame.CanvasHeight <= 0)
				frame.CanvasHeight = h;
			return frame;
		}

		/// <summary>Aseprite's slices: one named after the feet marks them, one named after an attach point marks it (its first key; its pivot when it has one, else its middle for a point, its bottom middle for the feet).</summary>
		static void Slices(SheetData data, List<object> slices)
		{
			foreach (object s in slices)
			{
				if (!(s is ArtJsonObject slice) || !(slice.Get("name") is string name) || !(slice.Get("keys") is List<object> keys) || keys.Count == 0 || !(keys[0] is ArtJsonObject key) || !(key.Get("bounds") is ArtJsonObject b))
					continue;
				double x = Whole(b.Get("x")), y = Whole(b.Get("y")), w = Whole(b.Get("w")), h = Whole(b.Get("h"));
				ArtJsonObject pivot = key.Get("pivot") as ArtJsonObject;
				string letters = ArtAnimationNames.Key(name);
				if (Array.IndexOf(FeetSlices, letters) >= 0 && data.Feet == null)
				{
					data.Feet = new ArtFeet { X = pivot != null ? x + Whole(pivot.Get("x")) + 0.5 : x + w / 2, Y = pivot != null ? y + Whole(pivot.Get("y")) + 1 : y + h, Slice = name };
					continue;
				}
				foreach ((string slice, string point) p in AseReader.PointSlices)
					if (p.slice == letters && !data.Points.ContainsKey(p.point))
						data.Points[p.point] = new ArtPoint { X = pivot != null ? x + Whole(pivot.Get("x")) + 0.5 : x + w / 2, Y = pivot != null ? y + Whole(pivot.Get("y")) + 0.5 : y + h / 2, Slice = name };
			}
		}

		/// <summary>Slice names (letters only) that mark the feet, as an Aseprite file's do.</summary>
		static readonly string[] FeetSlices = { "feet", "pivot", "origin", "anchor", "base", "ground" };

		/// <summary>A plain PNG cut by a grid into numbered frames (1 to N, left to right then top to bottom).</summary>
		public static SheetData Cut(string png, SheetGrid grid, int width, int height)
		{
			SheetData data = new SheetData { File = Path.GetFullPath(png), Image = Path.GetFullPath(png), Kind = SheetData.Grid };
			int fw, fh, cols, rows;
			if (grid == null || !grid.Measure(width, height, out fw, out fh, out cols, out rows))
				return data;
			data.Columns = cols;
			data.Rows = rows;
			List<ArtRect> cells = grid.Cells(width, height);
			for (int i = 0; i < cells.Count; i++)
				data.Frames.Add(new SheetFrame { Name = (i + 1).ToString(CultureInfo.InvariantCulture), Rect = cells[i], CanvasWidth = fw, CanvasHeight = fh });
			return data;
		}

		/// <summary>A sheet as read: its data file read (or its PNG cut by its grid, noted), with its picture; a sheet's picture or data that can't be read throws ArtReadException.</summary>
		public static SheetData Load(string file, SheetChoice choice, ArtNotes notes, out ArtImage sheet)
		{
			SheetData data;
			if (!IsData(file))
			{
				sheet = PngFramesReader.Load(file);
				data = Cut(file, choice?.Grid, sheet.Width, sheet.Height);
				notes?.Add(ArtCode.SheetCut, Path.GetFileName(file), "", "frames", data.Frames.Count, "columns", data.Columns, "rows", data.Rows, "width", data.Frames.Count > 0 ? data.Frames[0].CanvasWidth : 0, "height", data.Frames.Count > 0 ? data.Frames[0].CanvasHeight : 0);
				return data;
			}
			data = ReadData(file);
			if (!File.Exists(data.Image))
				throw new ArtReadException(new ArtNote(ArtCode.SheetImageMissing, Path.GetFileName(file), "", "image", Path.GetFileName(data.Image)), null);
			sheet = PngFramesReader.Load(data.Image);
			notes?.Add(ArtCode.SheetData, Path.GetFileName(file), "", "kind", data.Kind, "frames", data.Frames.Count, "tags", data.Tags.Count);
			return data;
		}

		/// <summary>Reads a sheet (its data file, or a PNG with its grid) into animations (Orders), each timed by its frames' durations when the sheet gives them; a sheet's picture or data that can't be read throws ArtReadException.</summary>
		public static List<ArtAnimation> Read(string file, SheetChoice choice, ArtNotes notes)
		{
			ArtImage sheet;
			SheetData data = Load(file, choice, notes, out sheet);
			List<ArtImage> images = Images(sheet, data);
			List<ArtAnimation> animations = new List<ArtAnimation>();
			foreach (KeyValuePair<string, List<int>> order in Orders(file, data, images, choice?.Picks, notes))
				animations.Add(Animation(order.Key, file, data, images, order.Value, notes));
			return animations;
		}

		/// <summary>The animations a sheet makes, each its name and its frames in play order (before timing): those typed in picks (a word naming no frame noted, that one left out), else one per tag (Aseprite, in its direction), per row of a grid's drawn frames (only one, named after the sheet, when it has a single row), or per name its frames share (walk_01 ...).</summary>
		public static List<KeyValuePair<string, List<int>>> Orders(string file, SheetData data, List<ArtImage> images, ArtPicks picks, ArtNotes notes)
		{
			List<KeyValuePair<string, List<int>>> orders = new List<KeyValuePair<string, List<int>>>();
			string stem = Path.GetFileNameWithoutExtension(file);
			if (picks != null && picks.Any)
			{
				List<string> names = data.Names();
				foreach (KeyValuePair<string, string> pick in picks.Animations)
				{
					ArtFrameTextProblem problem;
					string word;
					List<int> order = ArtFrameText.Parse(pick.Value, names, out problem, out word);
					if (order == null)
					{
						notes?.Add(ArtCode.FramesTypedWrong, Path.GetFileName(file), "", "animation", pick.Key, "word", word ?? "", "problem", problem.ToString());
						continue;
					}
					orders.Add(new KeyValuePair<string, List<int>>(pick.Key, order));
				}
				return orders;
			}
			if (data.Tags.Count > 0)
			{
				foreach (AseTag tag in data.Tags)
				{
					bool looped = Array.IndexOf(ArtAnimationNames.Looping, ArtAnimationNames.GameName(tag.Name)) >= 0;
					orders.Add(new KeyValuePair<string, List<int>>(tag.Name, AseReader.Sequence(tag, data.Frames.Count, looped)));
				}
				return orders;
			}
			if (data.Kind == SheetData.Grid)
			{
				for (int r = 0; r < data.Rows; r++)
				{
					List<int> order = new List<int>();
					for (int c = 0; c < data.Columns; c++)
					{
						int i = r * data.Columns + c;
						if (i < images.Count && !images[i].OpaqueBounds().IsEmpty)
							order.Add(i);
					}
					if (order.Count > 0)
						orders.Add(new KeyValuePair<string, List<int>>(data.Rows == 1 ? stem : stem + " " + (r + 1).ToString(CultureInfo.InvariantCulture), order));
				}
				return orders;
			}
			List<string> groups = new List<string>();
			Dictionary<string, List<KeyValuePair<int, int>>> members = new Dictionary<string, List<KeyValuePair<int, int>>>(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < data.Frames.Count; i++)
			{
				PngFrameFile f = PngFramesReader.Frame(data.Frames[i].Name + PngFramesReader.Extension);
				string group = f.Prefix.Length > 0 ? f.Prefix : stem;
				List<KeyValuePair<int, int>> list;
				if (!members.TryGetValue(group, out list))
				{
					list = new List<KeyValuePair<int, int>>();
					members[group] = list;
					groups.Add(group);
				}
				list.Add(new KeyValuePair<int, int>(f.Number >= 0 ? f.Number : int.MaxValue, i));
			}
			foreach (string group in groups)
			{
				List<KeyValuePair<int, int>> list = members[group];
				list.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.CompareTo(b.Value));
				List<int> order = new List<int>();
				foreach (KeyValuePair<int, int> kv in list)
					order.Add(kv.Value);
				orders.Add(new KeyValuePair<string, List<int>>(group, order));
			}
			return orders;
		}

		/// <summary>The animations a sheet makes by itself (its tags, rows or frame names: Orders with nothing typed), each its name and its frames as words (ArtFrameText), to start typing one's own from; empty when it can't be read.</summary>
		public static List<KeyValuePair<string, string>> OwnPicks(string file, SheetGrid grid)
		{
			List<KeyValuePair<string, string>> picks = new List<KeyValuePair<string, string>>();
			try
			{
				ArtImage sheet;
				SheetData data = Load(file, new SheetChoice { Grid = grid }, null, out sheet);
				List<string> names = data.Names();
				foreach (KeyValuePair<string, List<int>> order in Orders(file, data, Images(sheet, data), null, null))
					picks.Add(new KeyValuePair<string, string>(order.Key, ArtFrameText.Write(order.Value, names)));
			}
			catch (ArtReadException)
			{
			}
			return picks;
		}

		/// <summary>Each frame of a sheet as its whole canvas (a trimmed frame put back where it sat, a turned one turned back); frames of different canvases are lined up by their bottom middle on the largest.</summary>
		public static List<ArtImage> Images(ArtImage sheet, SheetData data)
		{
			int width = 1, height = 1;
			foreach (SheetFrame f in data.Frames)
			{
				width = Math.Max(width, f.CanvasWidth);
				height = Math.Max(height, f.CanvasHeight);
			}
			List<ArtImage> images = new List<ArtImage>();
			foreach (SheetFrame f in data.Frames)
			{
				ArtImage canvas = new ArtImage(width, height);
				int ox = width / 2 - f.CanvasWidth / 2 + f.X, oy = height - f.CanvasHeight + f.Y;
				int w = f.Rotated ? f.Rect.Height : f.Rect.Width, h = f.Rotated ? f.Rect.Width : f.Rect.Height;
				for (int y = 0; y < h; y++)
				{
					int dy = oy + y;
					if (dy < 0 || dy >= height)
						continue;
					for (int x = 0; x < w; x++)
					{
						int dx = ox + x;
						if (dx < 0 || dx >= width)
							continue;
						int sx = f.Rotated ? f.Rect.X + f.Rect.Width - 1 - y : f.Rect.X + x;
						int sy = f.Rotated ? f.Rect.Y + x : f.Rect.Y + y;
						if (sx < 0 || sy < 0 || sx >= sheet.Width || sy >= sheet.Height)
							continue;
						Buffer.BlockCopy(sheet.Rgba, (sy * sheet.Width + sx) * 4, canvas.Rgba, (dy * width + dx) * 4, 4);
					}
				}
				images.Add(canvas);
			}
			return images;
		}

		/// <summary>An animation of a sheet's frames in an order: its frame rate from their durations when the sheet gives them (each repeated as long as it lasts: AseTiming), else the unit's; identical frames one picture; the feet and points the sheet's slices mark.</summary>
		static ArtAnimation Animation(string name, string file, SheetData data, List<ArtImage> images, List<int> order, ArtNotes notes)
		{
			ArtAnimation a = ArtAnimationNames.Named(name);
			a.Source = file;
			a.Tag = name;
			a.CanvasWidth = images.Count > 0 ? images[0].Width : 0;
			a.CanvasHeight = images.Count > 0 ? images[0].Height : 0;
			List<int> runs = new List<int>();
			List<int> held = new List<int>();
			foreach (int f in order)
			{
				if (runs.Count > 0 && runs[runs.Count - 1] == f)
					held[held.Count - 1]++;
				else
				{
					runs.Add(f);
					held.Add(1);
				}
			}
			List<int> durations = new List<int>();
			bool timed = runs.Count > 0;
			foreach (int f in runs)
			{
				durations.Add(data.Frames[f].Duration);
				timed &= data.Frames[f].Duration > 0;
			}
			int[] counts = null;
			if (timed)
			{
				double off;
				a.Fps = AseTiming.Fps(durations, out counts, out off);
				if (off > 0)
					notes?.Add(ArtCode.AsepriteTimingRounded, Path.GetFileName(file), "", "animation", a.Name, "fps", a.Fps, "ms", Math.Round(off, 1));
			}
			Dictionary<int, ArtImage> same = new Dictionary<int, ArtImage>();
			for (int i = 0; i < runs.Count; i++)
			{
				int f = runs[i];
				ArtImage img;
				if (!same.TryGetValue(f, out img))
				{
					img = images[f];
					foreach (ArtImage seen in same.Values)
						if (seen.SameAs(img))
						{
							img = seen;
							break;
						}
					same[f] = img;
				}
				int times = (counts != null ? counts[i] : 1) * held[i];
				for (int k = 0; k < times; k++)
					a.Add(img, f);
			}
			if (data.Feet != null)
				a.Feet = new ArtFeet { X = data.Feet.X + a.CanvasWidth / 2 - (data.Frames.Count > 0 ? data.Frames[0].CanvasWidth / 2 : 0), Y = data.Feet.Y + a.CanvasHeight - (data.Frames.Count > 0 ? data.Frames[0].CanvasHeight : 0), Slice = data.Feet.Slice };
			foreach (KeyValuePair<string, ArtPoint> p in data.Points)
				a.Points[p.Key] = new ArtPoint { X = p.Value.X + a.CanvasWidth / 2 - (data.Frames.Count > 0 ? data.Frames[0].CanvasWidth / 2 : 0), Y = p.Value.Y + a.CanvasHeight - (data.Frames.Count > 0 ? data.Frames[0].CanvasHeight : 0), Slice = p.Value.Slice };
			return a;
		}

		/// <summary>A tag's direction word as Aseprite writes it.</summary>
		static int Direction(string word)
		{
			switch ((word ?? "").ToLowerInvariant())
			{
				case "reverse": return AseTag.Reverse;
				case "pingpong": return AseTag.PingPong;
				case "pingpong_reverse": return AseTag.PingPongReverse;
				default: return AseTag.Forward;
			}
		}

		/// <summary>A frame's name without a picture or Aseprite file extension (walk_01.png is walk_01, "ana 3.aseprite" is "ana 3").</summary>
		static string Stem(string name)
		{
			string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
			return ext == ".png" || ext == ".aseprite" || ext == ".ase" || ext == ".psd" || ext == ".gif" || ext == ".jpg" || ext == ".bmp" ? name.Substring(0, name.Length - ext.Length) : name ?? "";
		}

		/// <summary>A kept number as a whole one (numbers written as text too: Aseprite's repeat), 0 when it isn't one.</summary>
		static int Whole(object v)
		{
			if (v is double d)
				return (int)Math.Round(d);
			int n;
			return v is string s && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
		}
	}
}
