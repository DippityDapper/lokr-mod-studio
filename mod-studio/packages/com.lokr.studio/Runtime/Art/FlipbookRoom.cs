using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Lokr.Studio.Art
{
	/// <summary>Room a flipbook's frames leave round its pivot (the feet), in the rig's units, kept in its art settings ("room": [left, right, below, above]): a flipbook's frames share one size and pivot, and a hero's fight portraits are poses drawn as frames, which the game shows round the pivot (the turn order's and its turn's masks), so the frames must reach that far round it or the pose is cut at their edges (the feet are at the frames' bottom). FlipbookWriter grows its frames to the room on each import; Pad grows frames already written.</summary>
	public static class FlipbookRoom
	{
		/// <summary>The art settings key the room is kept under.</summary>
		public const string Key = "room";

		/// <summary>The room a hero's poses need: the fight portraits' masks round the pivot (turn order and its turn, their union), half as much again so the art can be made a third smaller without the room running short.</summary>
		public static readonly double[] Portraits = { 0.46, 0.53, 0.59, 0.49 };

		/// <summary>How much of a pixel short of the room still counts as holding it (a pivot is kept to four decimals).</summary>
		private const double Slack = 0.5;

		/// <summary>The room kept in a unit's art settings (left, right, below, above, in rig units), or null.</summary>
		public static double[] Of(string modFolder, string unit)
		{
			return Of(Settings(modFolder, unit));
		}

		/// <summary>The room kept in art settings read, or null.</summary>
		public static double[] Of(ArtJsonObject studio)
		{
			if (!(studio?.Get(Key) is List<object> list) || list.Count != 4)
			{
				return null;
			}
			double[] room = new double[4];
			for (int i = 0; i < 4; i++)
			{
				room[i] = list[i] is double d && d > 0 ? d : 0;
			}
			return room;
		}

		/// <summary>Keeps a room in a unit's art settings (beside what else they hold); returns whether they changed.</summary>
		public static bool Keep(string modFolder, string unit, double[] room)
		{
			string path = FlipbookWriter.ArtSettingsFile(modFolder, unit);
			ArtJsonObject studio = Settings(modFolder, unit);
			double[] had = Of(studio);
			if (had != null && had[0] >= room[0] && had[1] >= room[1] && had[2] >= room[2] && had[3] >= room[3])
			{
				return false;
			}
			studio.Set(Key, new List<object> { room[0], room[1], room[2], room[3] });
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, ArtJson.Write(studio));
			return true;
		}

		/// <summary>The box (frame coordinates round the canvas's bottom middle, y down) grown to hold the room round the feet, at so many of the art's own pixels a unit.</summary>
		public static ArtRect Grow(ArtRect box, double feetX, double feetY, double[] room, double sourcePixelsPerUnit)
		{
			if (room == null || sourcePixelsPerUnit <= 0)
			{
				return box;
			}
			int left = (int)Math.Ceiling(room[0] * sourcePixelsPerUnit) + 1, right = (int)Math.Ceiling(room[1] * sourcePixelsPerUnit) + 1;
			int below = (int)Math.Ceiling(room[2] * sourcePixelsPerUnit) + 1, above = (int)Math.Ceiling(room[3] * sourcePixelsPerUnit) + 1;
			int x = (int)Math.Floor(feetX) - left, y = (int)Math.Floor(feetY) - above;
			return box.Union(new ArtRect(x, y, left + right, above + below));
		}

		/// <summary>How many clear pixels frames of this size and pivot (a fraction from their bottom left) need on each side (left, right, bottom, top) to hold a room at a number of pixels a unit; all 0 when they do.</summary>
		public static (int left, int right, int bottom, int top) Lacking(int width, int height, double pivotX, double pivotY, double pixelsPerUnit, double[] room)
		{
			if (room == null || pixelsPerUnit <= 0 || width <= 0 || height <= 0)
			{
				return (0, 0, 0, 0);
			}
			double x = pivotX * width, y = pivotY * height;
			int left = Math.Max(0, (int)Math.Ceiling(room[0] * pixelsPerUnit - x - Slack));
			int right = Math.Max(0, (int)Math.Ceiling(room[1] * pixelsPerUnit - (width - x) - Slack));
			int bottom = Math.Max(0, (int)Math.Ceiling(room[2] * pixelsPerUnit - y - Slack));
			int top = Math.Max(0, (int)Math.Ceiling(room[3] * pixelsPerUnit - (height - y) - Slack));
			return (left, right, bottom, top);
		}

		/// <summary>Grows a flipbook folder's frames already written to hold a room round its pivot: every frame of every animation gets the clear pixels it lacks, and flipbook.json's pivot and attach points (fractions of the frame; the game's default points written out when it names none, else they would sink to the grown frame's bottom) follow, so nothing moves in the game; with the mod's folder given, the program's own default points (written out here, or where it last put them by default: FlipbookChoices.DefaultAt) are noted where they are now, so the next reading of the art still places them on the figure rather than keeping them as the modder's; returns the files rewritten (none when the frames already hold it).</summary>
		public static List<string> Pad(string folder, double[] room, string modFolder = null)
		{
			List<string> rewritten = new List<string>();
			string json = Path.Combine(folder, FlipbookWriter.SettingsFile);
			string first = Path.Combine(folder, "Stand", "0.png");
			if (room == null || !File.Exists(first))
			{
				return rewritten;
			}
			ArtJsonObject root = File.Exists(json) ? ArtJson.Parse(File.ReadAllText(json)) as ArtJsonObject ?? new ArtJsonObject() : new ArtJsonObject();
			double ppu = root.Get("pixelsPerUnit") is double p && p > 0 ? p : FlipbookWriter.DefaultPixelsPerUnit;
			List<object> pivot = root.Get("pivot") as List<object>;
			double pivotX = pivot != null && pivot.Count == 2 && pivot[0] is double px ? px : 0.5;
			double pivotY = pivot != null && pivot.Count == 2 && pivot[1] is double py ? py : 0;
			ArtImage stand = ArtPng.Load(first);
			int width = stand.Width, height = stand.Height;
			(int left, int right, int bottom, int top) lack = Lacking(width, height, pivotX, pivotY, ppu, room);
			if (lack.left == 0 && lack.right == 0 && lack.bottom == 0 && lack.top == 0)
			{
				return rewritten;
			}
			int wide = width + lack.left + lack.right, tall = height + lack.bottom + lack.top;
			foreach (string animation in Directory.GetDirectories(folder))
			{
				foreach (string file in Directory.GetFiles(animation, "*.png"))
				{
					ArtImage frame = ArtPng.Load(file);
					if (frame.Width != width || frame.Height != height)
					{
						continue;
					}
					ArtImage grown = new ArtImage(wide, tall);
					for (int row = 0; row < height; row++)
					{
						Buffer.BlockCopy(frame.Rgba, row * width * 4, grown.Rgba, ((row + lack.top) * wide + lack.left) * 4, width * 4);
					}
					ArtPng.Save(grown, file, CompressionLevel.Optimal);
					rewritten.Add(file);
				}
			}
			root.Set("pivot", new List<object> { Math.Round((pivotX * width + lack.left) / wide, 4), Math.Round((pivotY * height + lack.bottom) / tall, 4) });
			bool hadPoints = root.Get("attachPoints") is ArtJsonObject;
			FlipbookChoices choices = modFolder == null ? null : FlipbookChoices.Of(modFolder, Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
			if (!hadPoints)
			{
				ArtJsonObject defaults = new ArtJsonObject();
				foreach ((string name, double x, double y) in FlipbookDetails.DefaultPoints)
				{
					defaults.Set(name, new List<object> { x, y });
				}
				root.Set("attachPoints", defaults);
			}
			if (root.Get("attachPoints") is ArtJsonObject points)
			{
				foreach (string name in new List<string>(points.Keys))
				{
					if (points.Get(name) is List<object> at && at.Count == 2 && at[0] is double ax && at[1] is double ay)
					{
						double nx = Math.Round((ax * width + lack.left) / wide, 4), ny = Math.Round((ay * height + lack.bottom) / tall, 4);
						points.Set(name, new List<object> { nx, ny });
						(double x, double y)? mine = choices?.DefaultAt(name);
						bool ours = FlipbookDetails.MainPoints.Contains(name) && (!hadPoints || (mine.HasValue && Math.Abs(mine.Value.x - ax) < 1e-6 && Math.Abs(mine.Value.y - ay) < 1e-6));
						if (choices != null && ours && !choices.Placed(name))
						{
							choices.SetDefaultAt(name, nx, ny);
						}
					}
				}
			}
			File.WriteAllText(json, ArtJson.Write(root));
			choices?.Save();
			rewritten.Add(json);
			return rewritten;
		}

		private static ArtJsonObject Settings(string modFolder, string unit)
		{
			string path = FlipbookWriter.ArtSettingsFile(modFolder, unit);
			try
			{
				if (File.Exists(path))
				{
					return ArtJson.Parse(File.ReadAllText(path)) as ArtJsonObject ?? new ArtJsonObject();
				}
			}
			catch (Exception exception) when (exception is FormatException || exception is ArgumentException || exception is IOException)
			{
				return new ArtJsonObject();
			}
			return new ArtJsonObject();
		}
	}
}
