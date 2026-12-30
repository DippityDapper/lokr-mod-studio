using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Lokr.Studio.Art
{
	/// <summary>Choices for a written flipbook that the art doesn't make itself.</summary>
	public sealed class FlipbookSettings
	{
		/// <summary>The feet across the frame from its left, as a fraction, or null to take them from the art: where the artist marked them (an Aseprite slice or a Photoshop layer; Stand's first), else in Stand: the middle of its lowest pixels (its first frame's bottom band), on its lowest row.</summary>
		public float? PivotX;
		/// <summary>The feet up the frame from its bottom, as a fraction, or null (with PivotX) to find them.</summary>
		public float? PivotY;
		/// <summary>"point" (sharp pixels) or "smooth"; "auto" to decide by the art (small with hard edges is pixel art); null to keep what flipbook.json says, else decide.</summary>
		public string Filter;
		/// <summary>The tallest a figure is written, in pixels: taller art is scaled down to it (0: as drawn, scaled only as much as the game's one picture needs), or null to keep the unit's last choice (FlipbookWriter.DefaultDetail at first).</summary>
		public int? Detail;
	}

	/// <summary>Writes animations as the game's flipbook unit in a mod folder (assets/units/Name/Animation/0.png.., flipbook.json with fps, pivot, filter and pixels per unit): every frame of every animation cut to one box (the game wants one frame size per unit, and one box keeps the feet in place), canvases lined up by their bottom middle, scaled down when the figure is taller than the detail asked for or the frames wouldn't fit the game's one picture (ArtScale; the pixels per unit scaled with them, so the character keeps its size, the scale kept in the mod's source/studio/art), only files whose bytes changed rewritten, frames and animations the art no longer has taken out.</summary>
	public sealed class FlipbookWriter
	{
		/// <summary>The most pixels a side of the game's one picture per unit has (ModFlipbooks.MostAtlas).</summary>
		public const int MostAtlas = 4096;
		/// <summary>The biggest frame side read as pixel art when its edges are hard.</summary>
		public const int PixelArtMost = 256;
		/// <summary>The settings file's name (ModFlipbooks.SettingsFile).</summary>
		public const string SettingsFile = "flipbook.json";
		/// <summary>The unit's frame rate when nothing says one.</summary>
		public const int DefaultFps = 12;
		/// <summary>The tallest a figure is written by default, in pixels: twice and more the detail the game draws its own heroes with (Gerald's whole rig is one 512 pixel wide picture at 100 pixels a unit), so a big drawing doesn't fill the game's picture with detail the battlefield never shows.</summary>
		public const int DefaultDetail = 512;
		/// <summary>The high detail choice, in pixels.</summary>
		public const int HighDetail = 1024;
		/// <summary>The game's pixels per unit for a flipbook whose flipbook.json says none.</summary>
		public const double DefaultPixelsPerUnit = 100;
		/// <summary>Where in a mod the program keeps each unit's art settings (Unit.json: the scale its frames were written at, the detail chosen), under source/, which the game never reads.</summary>
		public const string ArtSettingsFolder = "source/studio/art";
		/// <summary>This process's id, naming its temporary files.</summary>
		static readonly int ProcessId = Process.GetCurrentProcess().Id;
		/// <summary>A frame file's name, as the game reads them.</summary>
		static readonly Regex FrameFile = new Regex(@"^(\d+)\.png$", RegexOptions.IgnoreCase);

		/// <summary>The mod folder written into.</summary>
		public readonly string ModFolder;
		/// <summary>The unit's name.</summary>
		public readonly string Unit;
		/// <summary>The unit's folder (assets/units/Name).</summary>
		public readonly string Folder;
		/// <summary>What each frame file was last written with (a hash of its pixels and box), so unchanged frames skip encoding.</summary>
		readonly Dictionary<string, ulong> written = new Dictionary<string, ulong>(StringComparer.Ordinal);

		/// <summary>A writer of one unit in one mod folder.</summary>
		public FlipbookWriter(string modFolder, string unit)
		{
			ModFolder = modFolder;
			Unit = unit;
			Folder = UnitFolder(modFolder, unit);
		}

		/// <summary>A unit's folder in a mod folder.</summary>
		public static string UnitFolder(string modFolder, string unit)
		{
			return Path.Combine(Path.Combine(Path.Combine(modFolder, "assets"), "units"), unit);
		}

		/// <summary>A unit's art settings file in a mod folder (ArtSettingsFolder/Unit.json).</summary>
		public static string ArtSettingsFile(string modFolder, string unit)
		{
			return Path.Combine(Path.Combine(modFolder, ArtSettingsFolder.Replace('/', Path.DirectorySeparatorChar)), unit + ".json");
		}

		/// <summary>The detail a unit's frames are written with, as last chosen (DefaultDetail when never chosen).</summary>
		public static int DetailOf(string modFolder, string unit)
		{
			object detail = ReadArtSettings(ArtSettingsFile(modFolder, unit)).Get("detail");
			return detail is double ? Math.Max(0, (int)(double)detail) : DefaultDetail;
		}

		/// <summary>How much smaller than drawn a unit's frames were last written (ArtScale; 1: as drawn), as its art settings keep it.</summary>
		public static double ScaleOf(string modFolder, string unit)
		{
			object scale = ReadArtSettings(ArtSettingsFile(modFolder, unit)).Get("scale");
			return scale is double && (double)scale > 0 ? (double)scale : 1;
		}

		/// <summary>Writes the animations (one per name), filling the report's frame size, box, fps, pivot, filter, files and notes; writes nothing when there are none.</summary>
		public void Write(IList<ArtAnimation> animations, FlipbookSettings settings, ArtImportReport report)
		{
			Stopwatch sw = Stopwatch.StartNew();
			report.Folder = Folder;
			settings = settings ?? new FlipbookSettings();
			if (animations.Count == 0)
				return;
			ArtAnimation first = animations[0];
			ArtAnimation drawn = animations.FirstOrDefault(a => !a.Transformed) ?? first;
			ArtRect box = new ArtRect(0, 0, 0, 0);
			foreach (ArtAnimation a in animations)
			{
				if (!a.Transformed && (a.CanvasWidth != drawn.CanvasWidth || a.CanvasHeight != drawn.CanvasHeight))
					report.Notes.Add(ArtCode.CanvasSizeDiffers, a.SourceName, "", "width", a.CanvasWidth, "height", a.CanvasHeight, "first_file", drawn.SourceName, "first_width", drawn.CanvasWidth, "first_height", drawn.CanvasHeight);
				box = box.Union(Shift(a.Bounds, -(a.CanvasWidth / 2), -a.CanvasHeight));
			}
			if (box.IsEmpty)
			{
				box = new ArtRect(-(first.CanvasWidth / 2), -first.CanvasHeight, first.CanvasWidth, first.CanvasHeight);
				report.Notes.Add(ArtCode.AllEmpty, "", "");
				if (box.IsEmpty)
					return;
			}
			FlipbookChoices choices = FlipbookChoices.Of(ModFolder, Unit);
			FlipbookGround ground = FlipbookGround.Of(animations, choices, box);
			ArtRect figure = new ArtRect(0, 0, 0, 0);
			foreach (ArtAnimation a in animations)
				if (!a.Moved)
					figure = figure.Union(Shift(a.Bounds, -(a.CanvasWidth / 2), -a.CanvasHeight));
			if (figure.IsEmpty)
				figure = box;
			box = ground.Grow(box, animations);
			report.Box = box;
			report.DrawnWidth = box.Width;
			report.DrawnHeight = box.Height;

			List<ArtImage> distinct = new List<ArtImage>();
			List<ArtAnimation> owner = new List<ArtAnimation>();
			Dictionary<ArtImage, int> index = new Dictionary<ArtImage, int>();
			foreach (ArtAnimation a in animations)
				foreach (ArtImage f in a.Frames)
					if (!index.ContainsKey(f))
					{
						index[f] = distinct.Count;
						distinct.Add(f);
						owner.Add(a);
					}
			ArtRect[] trimmed = new ArtRect[distinct.Count];
			bool[] hard = new bool[distinct.Count];
			Parallel.For(0, distinct.Count, i =>
			{
				ArtAnimation a = owner[i];
				trimmed[i] = Shift(distinct[i].OpaqueBounds(), -(a.CanvasWidth / 2) - box.X, -a.CanvasHeight - box.Y + ground.LiftOf(distinct[i]));
				hard[i] = HardEdged(distinct[i]);
			});

			Directory.CreateDirectory(Folder);
			string json = Path.Combine(Folder, SettingsFile);
			bool readable;
			ArtJsonObject root = ReadSettings(json, report, out readable);
			string filter = settings.Filter ?? choices.Filter;
			if (filter == null)
			{
				string had = root.Get("filter") as string;
				if (had == "point" || had == "smooth")
					filter = had;
			}
			if (filter == null || filter == "auto")
			{
				bool pixelArt = box.Width <= PixelArtMost && box.Height <= PixelArtMost && Array.TrueForAll(hard, h => h);
				filter = pixelArt ? "point" : "smooth";
				if (pixelArt)
					report.Notes.Add(ArtCode.PixelArtFilter, "", "");
			}
			report.Filter = filter;
			report.LooksPixelArt = LooksPixelArt(distinct, box);

			string artSettings = ArtSettingsFile(ModFolder, Unit);
			ArtJsonObject studio = ReadArtSettings(artSettings);
			object chosen = studio.Get("detail");
			int detail = settings.Detail.HasValue ? Math.Max(0, settings.Detail.Value) : chosen is double ? Math.Max(0, (int)(double)chosen) : DefaultDetail;
			ArtScaleChoice scale = ArtScale.Choose(trimmed, box.Width, box.Height, detail, filter == "point");
			double[] room = FlipbookRoom.Of(studio);
			if (room != null)
			{
				object ppuSeen = root.Get("pixelsPerUnit");
				object scaleSeen = studio.Get("scale");
				double sourcePpu = (ppuSeen is double ppuWas && ppuWas > 0 ? ppuWas : DefaultPixelsPerUnit) / (scaleSeen is double scaleWas && scaleWas > 0 ? scaleWas : 1);
				ArtRect roomy = FlipbookRoom.Grow(box, ground.FeetX, ground.FeetY, room, sourcePpu);
				if (roomy.X != box.X || roomy.Y != box.Y || roomy.Width != box.Width || roomy.Height != box.Height)
				{
					box = roomy;
					scale = ArtScale.Choose(trimmed, box.Width, box.Height, detail, filter == "point");
				}
			}
			report.Detail = detail;
			report.Scale = scale.Y;
			report.FrameWidth = scale.Width;
			report.FrameHeight = scale.Height;
			if (scale.Width > MostAtlas || scale.Height > MostAtlas)
				report.Notes.Add(ArtCode.FramesTooBig, "", "", "width", scale.Width, "height", scale.Height, "most", MostAtlas);
			if (scale.Overflows)
				report.Notes.Add(ArtCode.AtlasMayOverflow, "", "", "count", distinct.Count, "most", MostAtlas);
			if (!scale.Full && scale.ToFit)
				report.Notes.Add(ArtCode.ScaledToFit, "", "", "percent", scale.Percent, "most", MostAtlas, "height", scale.Tallest);
			else if (!scale.Full)
				report.Notes.Add(ArtCode.ScaledForDetail, "", "", "percent", scale.Percent, "height", Math.Min(scale.Tallest, detail), "pixels", detail);

			bool cleanEdges = choices.CleanEdges;
			report.CleanEdges = cleanEdges;
			ArtImage[] crops = new ArtImage[distinct.Count];
			ulong[] hashes = new ulong[distinct.Count];
			ParallelOptions parallel = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(Environment.ProcessorCount, 8)) };
			Parallel.For(0, distinct.Count, parallel, i =>
			{
				ArtAnimation a = owner[i];
				ArtRect r = Shift(box, a.CanvasWidth / 2, a.CanvasHeight - ground.LiftOf(distinct[i]));
				ArtImage source = distinct[i];
				if (ground.HasShadow)
				{
					source = distinct[i].Crop(r);
					ground.DrawUnder(source, distinct[i], box);
					r = new ArtRect(0, 0, box.Width, box.Height);
				}
				crops[i] = scale.Full ? source.Crop(r) : scale.Step > 0 ? ArtScale.Steps(source, r, scale.Step, scale.Width, scale.Height) : ArtScale.Area(source, r, scale.Width, scale.Height);
				if (cleanEdges)
					ArtScale.Bleed(crops[i]);
				hashes[i] = Hash(crops[i], box);
			});
			if (ground.HasShadow)
				report.Notes.Add(ArtCode.ShadowDrawn, "", "");
			if (ground.Lifted > 0)
				report.Notes.Add(ArtCode.FeetLinedUp, "", "", "count", ground.Lifted);
			report.FeetOff.AddRange(ground.Off());

			ArtAnimation stand = null;
			foreach (ArtAnimation a in animations)
				if (a.Name == "Stand")
					stand = a;
			double px, py;
			if (settings.PivotX.HasValue && settings.PivotY.HasValue)
			{
				px = settings.PivotX.Value;
				py = settings.PivotY.Value;
			}
			else
			{
				ArtAnimation marked = stand != null && stand.Feet != null ? stand : null;
				foreach (ArtAnimation a in animations)
					if (marked == null && a.Feet != null)
						marked = a;
				double feetX = box.X + box.Width / 2.0;
				double feetY = box.Y + box.Height;
				if (marked != null)
				{
					feetX = marked.Feet.X - marked.CanvasWidth / 2;
					feetY = marked.Feet.Y - marked.CanvasHeight;
				}
				else if (stand != null && !stand.Bounds.IsEmpty)
				{
					int y;
					Feet(stand, out feetX, out y);
					feetY = y;
				}
				px = Math.Round((feetX - box.X) * scale.X / scale.Width, 4);
				py = Math.Round((box.Y + box.Height - feetY) * scale.Y / scale.Height, 4);
				if (marked != null && !marked.Feet.Found)
					report.Notes.Add(marked.Feet.Layer ? ArtCode.PivotFromLayer : ArtCode.PivotFromSlice, marked.SourceName, "", "slice", marked.Feet.Slice, "x", (int)Math.Round(px * 100), "y", (int)Math.Round(py * 100));
				else if (stand != null)
					report.Notes.Add(ArtCode.PivotFromStand, "", "", "x", (int)Math.Round(px * 100), "y", (int)Math.Round(py * 100));
			}
			report.PivotX = (float)px;
			report.PivotY = (float)py;

			FlipbookKept.Apply(root, animations, Folder, figure, box, ground.FeetX, ground.FeetY, choices, report);

			List<KeyValuePair<string, int>> toWrite = new List<KeyValuePair<string, int>>();
			HashSet<int> toEncode = new HashSet<int>();
			foreach (ArtAnimation a in animations)
			{
				string dir = Path.Combine(Folder, a.Name);
				Directory.CreateDirectory(dir);
				for (int i = 0; i < a.Frames.Count; i++)
				{
					string path = Path.Combine(dir, i + ".png");
					int d = index[a.Frames[i]];
					ulong before;
					if (written.TryGetValue(path, out before) && before == hashes[d] && File.Exists(path))
					{
						report.Unchanged++;
						continue;
					}
					toWrite.Add(new KeyValuePair<string, int>(path, d));
					toEncode.Add(d);
				}
			}
			bool[] seenSame = new bool[toWrite.Count];
			Parallel.For(0, toWrite.Count, parallel, k => seenSame[k] = SeenSame(toWrite[k].Key, crops[toWrite[k].Value], cleanEdges));
			toEncode.Clear();
			for (int k = 0; k < toWrite.Count; k++)
				if (!seenSame[k])
					toEncode.Add(toWrite[k].Value);
			byte[][] encoded = new byte[distinct.Count][];
			List<int> encodeList = new List<int>(toEncode);
			Parallel.For(0, encodeList.Count, k => encoded[encodeList[k]] = ArtPng.Encode(crops[encodeList[k]], CompressionLevel.Fastest));
			for (int k = 0; k < toWrite.Count; k++)
			{
				KeyValuePair<string, int> w = toWrite[k];
				if (!seenSame[k] && WriteIfChanged(w.Key, encoded[w.Value]))
					report.Written.Add(w.Key);
				else
					report.Unchanged++;
				written[w.Key] = hashes[w.Value];
			}

			HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
			foreach (ArtAnimation a in animations)
			{
				names.Add(a.Name);
				string dir = Path.Combine(Folder, a.Name);
				foreach (string f in Directory.GetFiles(dir))
				{
					Match m = FrameFile.Match(Path.GetFileName(f));
					if (!m.Success)
						continue;
					int n;
					if (!int.TryParse(m.Groups[1].Value, out n) || n >= a.Frames.Count || Path.GetFileName(f) != n + ".png")
					{
						File.Delete(f);
						written.Remove(f);
						report.Removed.Add(f);
					}
				}
			}
			List<string> gone = new List<string>();
			if (report.Unreadable.Count == 0)
			{
				foreach (string dir in Directory.GetDirectories(Folder))
				{
					string name = Path.GetFileName(dir);
					if (names.Contains(name) || !OnlyFrames(dir))
						continue;
					foreach (string f in Directory.GetFiles(dir))
						written.Remove(f);
					Directory.Delete(dir, true);
					report.Removed.Add(dir);
					report.Notes.Add(ArtCode.AnimationRemoved, "", "", "animation", name);
					gone.Add(name);
				}
			}
			object ppuHad = root.Get("pixelsPerUnit");
			double ppu = ppuHad is double && (double)ppuHad > 0 ? (double)ppuHad : DefaultPixelsPerUnit;
			object scaleHad = studio.Get("scale");
			double was = scaleHad is double && (double)scaleHad > 0 ? (double)scaleHad : 1;
			if (Math.Abs(was - scale.Y) > 1e-6)
			{
				ppu = Math.Round(ppu / was * scale.Y, 3);
				root.Set("pixelsPerUnit", ppu);
			}
			report.PixelsPerUnit = ppu;
			if (readable && UpdateSettings(root, json, animations, stand, gone, px, py, filter, report, choices))
				report.Written.Add(json);
			if (readable)
				WriteArtSettings(artSettings, scale.Y, settings.Detail.HasValue ? (int?)detail : null);
			report.Wrote = true;
			report.WriteMs = sw.Elapsed.TotalMilliseconds;
		}

		/// <summary>Where Stand's feet are, with the canvas's bottom middle at 0,0: across, the middle of the pixels in its first frame's bottom band (the lowest 8% of the figure, at least 2 rows); down, its lowest pixel over all its frames.</summary>
		internal static void Feet(ArtAnimation stand, out double x, out int y)
		{
			int ox = -(stand.CanvasWidth / 2), oy = -stand.CanvasHeight;
			y = stand.Bounds.Y + stand.Bounds.Height + oy;
			ArtImage frame = stand.Frames[0];
			ArtRect b = frame.OpaqueBounds();
			if (b.IsEmpty)
				b = stand.Bounds;
			int band = Math.Max(2, b.Height * 8 / 100);
			int x0 = int.MaxValue, x1 = -1;
			for (int row = Math.Max(b.Y, b.Y + b.Height - band); row < b.Y + b.Height && row < frame.Height; row++)
				for (int col = b.X; col < b.X + b.Width && col < frame.Width; col++)
					if (frame.Rgba[(row * frame.Width + col) * 4 + 3] != 0)
					{
						if (col < x0) x0 = col;
						if (col > x1) x1 = col;
					}
			x = x1 < 0 ? b.X + b.Width / 2.0 + ox : (x0 + x1 + 1) / 2.0 + ox;
		}

		/// <summary>Whether a folder holds only frame files (0.png ...), at least one, and no folders: an animation the art wrote, safe to take out.</summary>
		static bool OnlyFrames(string dir)
		{
			if (Directory.GetDirectories(dir).Length > 0)
				return false;
			string[] files = Directory.GetFiles(dir);
			if (files.Length == 0)
				return false;
			foreach (string f in files)
				if (!FrameFile.IsMatch(Path.GetFileName(f)))
					return false;
			return true;
		}

		/// <summary>A rectangle moved by dx, dy.</summary>
		static ArtRect Shift(ArtRect r, int dx, int dy)
		{
			return r.IsEmpty ? r : new ArtRect(r.X + dx, r.Y + dy, r.Width, r.Height);
		}

		/// <summary>The most different colours art of pixel art's size has to look like pixel art.</summary>
		public const int PixelArtColours = 48;

		/// <summary>Whether frames look like pixel art: small (a box of at most PixelArtMost a side) and drawn with few colours (at most PixelArtColours, counted on the visible pixels).</summary>
		public static bool LooksPixelArt(IList<ArtImage> frames, ArtRect box)
		{
			if (box.IsEmpty || box.Width > PixelArtMost || box.Height > PixelArtMost)
				return false;
			HashSet<uint> colours = new HashSet<uint>();
			foreach (ArtImage f in frames)
			{
				byte[] p = f.Rgba;
				for (int i = 0; i + 3 < p.Length; i += 4)
				{
					if (p[i + 3] == 0)
						continue;
					colours.Add((uint)(p[i] | p[i + 1] << 8 | p[i + 2] << 16 | p[i + 3] << 24));
					if (colours.Count > PixelArtColours)
						return false;
				}
			}
			return colours.Count > 0;
		}

		/// <summary>Whether a unit's art is drawn sharp (pixel art): as its settings say, else as its art settings chose, else as its flipbook.json says.</summary>
		public static bool Sharp(string unitFolder, FlipbookChoices choices, FlipbookSettings settings)
		{
			string filter = settings?.Filter ?? choices?.Filter;
			if (filter == null)
			{
				try
				{
					string json = Path.Combine(unitFolder, SettingsFile);
					if (File.Exists(json))
						filter = (ArtJson.Parse(File.ReadAllText(json)) as ArtJsonObject)?.Get("filter") as string;
				}
				catch (Exception e)
				{
					if (!(e is FormatException || e is IOException || e is UnauthorizedAccessException))
						throw;
				}
			}
			return filter == "point";
		}

		/// <summary>Takes the filter out of a unit's flipbook.json (so the next write decides it by the art again, the pixel-art switch's choice undone); whether it changed.</summary>
		public static bool ForgetFilter(string unitFolder)
		{
			string json = Path.Combine(unitFolder, SettingsFile);
			try
			{
				if (!File.Exists(json) || !(ArtJson.Parse(File.ReadAllText(json)) is ArtJsonObject root) || root.Get("filter") == null)
					return false;
				root.Remove("filter");
				return WriteIfChanged(json, System.Text.Encoding.UTF8.GetBytes(ArtJson.Write(root)));
			}
			catch (Exception e)
			{
				if (!(e is FormatException || e is IOException || e is UnauthorizedAccessException))
					throw;
				return false;
			}
		}

		/// <summary>Whether every pixel is fully transparent or fully opaque (pixel art's hard edges).</summary>
		internal static bool HardEdged(ArtImage img)
		{
			byte[] p = img.Rgba;
			for (int i = 3; i < p.Length; i += 4)
				if (p[i] != 0 && p[i] != 255)
					return false;
			return true;
		}

		/// <summary>A 64-bit FNV-1a hash of a cropped frame's pixels and its box.</summary>
		static ulong Hash(ArtImage img, ArtRect box)
		{
			ulong h = 14695981039346656037UL;
			h = (h ^ (ulong)(uint)box.X) * 1099511628211UL;
			h = (h ^ (ulong)(uint)box.Y) * 1099511628211UL;
			h = (h ^ (ulong)(uint)img.Width) * 1099511628211UL;
			h = (h ^ (ulong)(uint)img.Height) * 1099511628211UL;
			byte[] p = img.Rgba;
			for (int i = 0; i + 8 <= p.Length; i += 8)
				h = (h ^ BitConverter.ToUInt64(p, i)) * 1099511628211UL;
			for (int i = p.Length & ~7; i < p.Length; i++)
				h = (h ^ p[i]) * 1099511628211UL;
			return h;
		}

		/// <summary>The unit's flipbook.json as an object (an empty one when there is none); readable is false, with a note, when it can't be read, so it is left as it is.</summary>
		static ArtJsonObject ReadSettings(string path, ArtImportReport report, out bool readable)
		{
			readable = true;
			if (!File.Exists(path))
				return new ArtJsonObject();
			try
			{
				ArtJsonObject root = ArtJson.Parse(File.ReadAllText(path)) as ArtJsonObject;
				if (root != null)
					return root;
				report.Notes.Add(ArtCode.SettingsUnreadable, SettingsFile, "", "at", 0);
			}
			catch (ArtJsonException e)
			{
				report.Notes.Add(ArtCode.SettingsUnreadable, SettingsFile, "", "at", e.At);
			}
			catch (Exception e)
			{
				if (!(e is FormatException || e is ArgumentException || e is IOException))
					throw;
				report.Notes.Add(ArtCode.SettingsUnreadable, SettingsFile, "", "at", 0);
			}
			readable = false;
			return new ArtJsonObject();
		}

		/// <summary>A unit's art settings (an empty object when there are none or they can't be read).</summary>
		static ArtJsonObject ReadArtSettings(string path)
		{
			try
			{
				if (File.Exists(path))
					return ArtJson.Parse(File.ReadAllText(path)) as ArtJsonObject ?? new ArtJsonObject();
			}
			catch (Exception e)
			{
				if (!(e is FormatException || e is ArgumentException || e is IOException || e is UnauthorizedAccessException))
					throw;
			}
			return new ArtJsonObject();
		}

		/// <summary>Keeps the scale a unit's frames were written at and the detail chosen (when one was), so the next import knows how to keep its size, beside what else the file holds as it is now (FlipbookChoices: the shadow, feet, frame rates and points chosen in the program); written only when there is something to keep.</summary>
		static void WriteArtSettings(string path, double scale, int? detail)
		{
			ArtJsonObject studio = ReadArtSettings(path);
			if (detail.HasValue)
				studio.Set("detail", (double)detail.Value);
			if (Math.Abs(scale - 1) < 1e-9)
				studio.Remove("scale");
			else
				studio.Set("scale", Math.Round(scale, 6));
			if (studio.Keys.Count == 0 && !File.Exists(path))
				return;
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			WriteIfChanged(path, System.Text.Encoding.UTF8.GetBytes(ArtJson.Write(studio)));
		}

		/// <summary>Sets flipbook.json's fps (Stand's, else the first animation's that says one, else the file's, else 12), each animation's own fps when it differs, the pivot and filter; drops the settings of animations taken out and events on frames an animation no longer has; keeps everything else; returns whether the file changed.</summary>
		static bool UpdateSettings(ArtJsonObject root, string path, IList<ArtAnimation> animations, ArtAnimation stand, List<string> gone, double px, double py, string filter, ArtImportReport report, FlipbookChoices choices)
		{
			string old = File.Exists(path) ? File.ReadAllText(path) : null;
			double Exact(ArtAnimation a)
			{
				double chosen = choices?.ExactFpsOf(a.Name) ?? 0;
				return chosen > 0 && a.Fps > 0 && (int)Math.Round(chosen) == a.Fps ? chosen : a.Fps;
			}
			int fps = 0;
			if (stand != null && stand.Fps > 0)
				fps = stand.Fps;
			foreach (ArtAnimation a in animations)
				if (fps == 0 && a.Fps > 0)
					fps = a.Fps;
			if (fps == 0 && root.Get("fps") is double)
				fps = (int)Math.Round((double)root.Get("fps"));
			if (fps <= 0)
				fps = DefaultFps;
			report.Fps = fps;
			double unitFps = stand != null && stand.Fps == fps ? Exact(stand) : fps;
			root.Set("fps", unitFps);
			root.Set("pivot", new List<object> { px, py });
			root.Set("filter", filter);
			ArtJsonObject anims = root.Get("animations") as ArtJsonObject;
			if (anims != null)
				foreach (string name in gone)
					anims.Remove(name);
			foreach (ArtAnimation a in animations)
			{
				ArtJsonObject own = anims != null ? anims.Get(a.Name) as ArtJsonObject : null;
				if (a.Fps > 0 && Math.Abs(Exact(a) - unitFps) > 1e-6)
				{
					if (anims == null)
						anims = root.Child("animations");
					anims.Child(a.Name).Set("fps", Exact(a));
					report.Notes.Add(ArtCode.OwnFps, a.SourceName, "", "animation", a.Name, "fps", a.Fps, "unit_fps", fps);
				}
				else if (a.Fps > 0 && own != null)
					own.Remove("fps");
				own = anims != null ? anims.Get(a.Name) as ArtJsonObject : null;
				if (own != null)
					DropEvents(own, a, report);
				if (own != null && own.Keys.Count == 0)
					anims.Remove(a.Name);
			}
			if (anims != null && anims.Keys.Count == 0)
				root.Remove("animations");
			string text = ArtJson.Write(root);
			if (text == old)
				return false;
			WriteIfChanged(path, System.Text.Encoding.UTF8.GetBytes(text));
			return true;
		}

		/// <summary>Takes out an animation's events on frames it no longer has (the game refuses them), noting each.</summary>
		static void DropEvents(ArtJsonObject own, ArtAnimation a, ArtImportReport report)
		{
			ArtJsonObject events = own.Get("events") as ArtJsonObject;
			if (events == null)
				return;
			foreach (string e in new List<string>(events.Keys))
			{
				object v = events.Get(e);
				List<object> frames = v as List<object>;
				List<object> kept = new List<object>();
				List<string> dropped = new List<string>();
				foreach (object f in frames ?? new List<object> { v })
				{
					if (f is double && (double)f >= 0 && (double)f < a.Frames.Count)
						kept.Add(f);
					else
						dropped.Add(f is double ? ((double)f + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : Convert.ToString(f, System.Globalization.CultureInfo.InvariantCulture));
				}
				if (dropped.Count == 0)
					continue;
				report.Notes.Add(ArtCode.EventsDropped, SettingsFile, "", "animation", a.Name, "event", e, "frames", string.Join(", ", dropped.ToArray()));
				if (kept.Count == 0)
					events.Remove(e);
				else if (frames == null)
					events.Set(e, kept[0]);
				else
					events.Set(e, kept);
			}
			if (events.Keys.Count == 0)
				own.Remove("events");
		}

		/// <summary>Whether a picture file already shows what a picture would (another program's encoding of the same pixels): the same size, the same alpha everywhere and the same colour wherever a pixel shows; a fully transparent pixel's colour counts only when keepHidden says so (edges cleaned for filtering, ArtScale.Bleed). False when the file is missing or can't be read.</summary>
		public static bool SeenSame(string path, ArtImage picture, bool keepHidden = false)
		{
			if (picture == null || !File.Exists(path))
				return false;
			ArtImage had;
			try
			{
				had = ArtPng.Load(path);
			}
			catch (Exception)
			{
				return false;
			}
			if (had == null || had.Width != picture.Width || had.Height != picture.Height || had.Rgba.Length != picture.Rgba.Length)
				return false;
			byte[] a = had.Rgba;
			byte[] b = picture.Rgba;
			for (int i = 0; i < a.Length; i += 4)
			{
				if (a[i + 3] != b[i + 3])
					return false;
				if (a[i + 3] == 0 && !keepHidden)
					continue;
				if (a[i] != b[i] || a[i + 1] != b[i + 1] || a[i + 2] != b[i + 2])
					return false;
			}
			return true;
		}

		/// <summary>Writes a picture (encoded only when needed) unless its file already shows the same (SeenSame) or holds the same bytes; returns whether it wrote.</summary>
		public static bool WriteIfSeenChanged(string path, ArtImage picture, Func<byte[]> encode, bool keepHidden = false)
		{
			if (SeenSame(path, picture, keepHidden))
				return false;
			return WriteIfChanged(path, encode());
		}

		/// <summary>Writes bytes through a temporary file and a rename (so a reader, such as the game's live reload, never sees half a file), unless the file already holds them; returns whether it wrote. Whole or not at all: a file the computer won't let be written (read-only) or a folder it won't let a file be made in is refused first (ModChangeBlocked, nothing changed), and a write failing on the way takes its temporary file away.</summary>
		public static bool WriteIfChanged(string path, byte[] data)
		{
			if (File.Exists(path))
			{
				FileInfo fi = new FileInfo(path);
				if (fi.Length == data.Length)
				{
					byte[] old = File.ReadAllBytes(path);
					bool same = true;
					for (int i = 0; i < old.Length && same; i++)
						same = old[i] == data[i];
					if (same)
						return false;
				}
			}
			if (File.Exists(path) && !ModChange.CanWrite(path))
				throw new ModChangeBlocked(new[] { Path.GetFullPath(path) }, null);
			string tmp = path + ".tmp-" + ProcessId;
			try
			{
				File.WriteAllBytes(tmp, data);
			}
			catch (UnauthorizedAccessException)
			{
				TakeAway(tmp);
				throw new ModChangeBlocked(new[] { Path.GetDirectoryName(Path.GetFullPath(path)) + Path.DirectorySeparatorChar }, null);
			}
			catch (IOException)
			{
				TakeAway(tmp);
				throw;
			}
			try
			{
				if (!File.Exists(path))
				{
					File.Move(tmp, path);
					return true;
				}
				try
				{
					File.Replace(tmp, path, null);
				}
				catch (Exception e)
				{
					if (!(e is PlatformNotSupportedException || e is IOException))
						throw;
					File.Delete(path);
					File.Move(tmp, path);
				}
			}
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				TakeAway(tmp);
				throw;
			}
			return true;
		}

		/// <summary>Takes a temporary file away when it is there, quietly (it is a write that failed).</summary>
		private static void TakeAway(string tmp)
		{
			try
			{
				if (File.Exists(tmp))
					File.Delete(tmp);
			}
			catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
			{
				UnityEngine.Debug.LogWarning("STUDIO_ART couldn't take " + tmp + " away: " + e.Message);
			}
		}
	}
}
