using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lokr.Studio.Art
{
	/// <summary>Keeps what the user chose for a flipbook when its art is written again (FlipbookWriter, ArtImporter): the frames a second chosen in the program over the art's own; an animation's events through a change of its length (its end follows its last frame, the hit and the end on frames it no longer has move to its last one, noted, so the fight still hears them); attach points placed in the program, else where an art program's slices mark them (head, chest, cast), else the game's defaults on the figure.</summary>
	public static class FlipbookKept
	{
		/// <summary>A frame file's name, as the game reads them.</summary>
		static readonly Regex FrameFile = new Regex(@"^(\d+)\.png$", RegexOptions.IgnoreCase);

		/// <summary>The animations with the frames a second the unit's choices give them in place of the art's (copies; the rest as they are); when the art says none (PNG frames) and some animation is given its own, each other one keeps what the unit's folder plays it at now (its own in flipbook.json, else the unit's, else 12), so a choice for one changes no other.</summary>
		public static List<ArtAnimation> WithChosenFps(IList<ArtAnimation> animations, FlipbookChoices choices, string folder)
		{
			bool any = choices != null && animations.Any(a => choices.FpsOf(a.Name) > 0 && choices.FpsOf(a.Name) != a.Fps);
			if (!any)
				return new List<ArtAnimation>(animations);
			FlipbookDetails now = FlipbookDetails.Read(folder);
			List<ArtAnimation> kept = new List<ArtAnimation>();
			foreach (ArtAnimation a in animations)
			{
				int fps = choices.FpsOf(a.Name);
				if (fps <= 0 && a.Fps <= 0)
					fps = (int)Math.Round(now.Animation(a.Name)?.Fps ?? now.Fps);
				if (fps <= 0 || fps == a.Fps)
				{
					kept.Add(a);
					continue;
				}
				ArtAnimation copy = new ArtAnimation { Name = a.Name, ArtistName = a.ArtistName, Played = a.Played, Alias = a.Alias, Source = a.Source, Scene = a.Scene, Tag = a.Tag, Feet = a.Feet, Fps = fps, CanvasWidth = a.CanvasWidth, CanvasHeight = a.CanvasHeight, Bounds = a.Bounds, DistinctFrames = a.DistinctFrames };
				copy.Frames.AddRange(a.Frames);
				copy.Times.AddRange(a.Times);
				foreach (KeyValuePair<string, ArtPoint> p in a.Points)
					copy.Points[p.Key] = p.Value;
				kept.Add(copy);
			}
			return kept;
		}

		/// <summary>Before flipbook.json's settings are updated for animations about to be written into the unit's folder (its frames still as last written): each animation's events follow a change of its length (Events), and the attach points are placed (Points: what the art's slices mark, the game's defaults kept on the figure; figure is what the art draws, box the frames with a shadow and feet moved, from a canvas's bottom middle).</summary>
		public static void Apply(ArtJsonObject root, IList<ArtAnimation> animations, string folder, ArtRect figure, ArtRect box, double feetX, double feetY, FlipbookChoices choices, ArtImportReport report)
		{
			ArtJsonObject anims = root.Get("animations") as ArtJsonObject;
			if (anims != null)
				foreach (ArtAnimation a in animations)
					if (anims.Get(a.Name) is ArtJsonObject own)
						Events(own, a.Name, FramesIn(Path.Combine(folder, a.Name)), a.Frames.Count, report);
			Points(root, animations, figure, box, feetX, feetY, choices, report);
		}

		/// <summary>An animation's events through a change of its length (before frames, now frames): an event on its old last frame moves to its new last one; the hit and the end on frames past its new end move to its last frame, noted; others are left (FlipbookWriter takes out what is past its end).</summary>
		public static void Events(ArtJsonObject own, string animation, int before, int now, ArtImportReport report)
		{
			ArtJsonObject events = own.Get("events") as ArtJsonObject;
			if (events == null || now <= 0)
				return;
			foreach (string e in new List<string>(events.Keys))
			{
				object v = events.Get(e);
				List<object> list = v as List<object> ?? new List<object> { v };
				bool core = e == FlipbookDetails.Action || e == FlipbookDetails.End;
				List<object> moved = new List<object>();
				bool changed = false;
				List<string> past = new List<string>();
				foreach (object f in list)
				{
					if (!(f is double))
					{
						moved.Add(f);
						continue;
					}
					double frame = (double)f;
					if (before > 0 && before != now && frame == before - 1 && e == FlipbookDetails.End)
					{
						frame = now - 1;
						changed = true;
					}
					else if (core && frame >= now)
					{
						past.Add(((int)frame + 1).ToString(CultureInfo.InvariantCulture));
						frame = now - 1;
						changed = true;
					}
					if (!moved.Contains(frame))
						moved.Add(frame);
				}
				if (!changed)
					continue;
				events.Set(e, moved.Count == 1 ? moved[0] : moved);
				if (past.Count > 0)
					report.Notes.Add(ArtCode.EventsMoved, FlipbookWriter.SettingsFile, "", "animation", animation, "event", e, "frames", string.Join(", ", past.ToArray()), "frame", now);
			}
		}

		/// <summary>Places the attach points as fractions of the frames' box (feet: the ground line under the feet, from a canvas's bottom middle): a point placed in the program stays the same pixels from the feet (the unit's choices; as written when they don't say where); one an art program's slice marks (on Stand, else the first animation marking it) goes there, noted; one of the four every unit has that is missing, or still where the program last put it by default, goes where the game puts it by default but on the figure (so a shadow or feet moved, which grow the frames past it, don't move it off the body); any other is left as flipbook.json has it (the kit's, or typed in). Nothing is written while the game's own defaults would put them in the same places (no slices, no attachPoints yet, the frames the figure's size).</summary>
		public static void Points(ArtJsonObject root, IList<ArtAnimation> animations, ArtRect figure, ArtRect box, double feetX, double feetY, FlipbookChoices choices, ArtImportReport report)
		{
			if (box.IsEmpty || figure.IsEmpty)
				return;
			Dictionary<string, (ArtAnimation from, ArtPoint at)> marked = new Dictionary<string, (ArtAnimation, ArtPoint)>(StringComparer.Ordinal);
			foreach (ArtAnimation a in animations.OrderBy(a => a.Name == "Stand" ? 0 : 1))
				foreach (KeyValuePair<string, ArtPoint> p in a.Points)
					if (!marked.ContainsKey(p.Key))
						marked[p.Key] = (a, p.Value);
			ArtJsonObject points = root.Get("attachPoints") as ArtJsonObject;
			bool same = figure.X == box.X && figure.Y == box.Y && figure.Width == box.Width && figure.Height == box.Height;
			if (points == null && marked.Count == 0 && same)
				return;
			ArtJsonObject written = points ?? new ArtJsonObject();
			if (choices != null)
				foreach (string name in new List<string>(written.Keys))
				{
					(double right, double up)? at = choices.PlacedAt(name);
					if (at.HasValue && !marked.ContainsKey(name))
						written.Set(name, new List<object> { Math.Round((feetX + at.Value.right - box.X) / box.Width, 4), Math.Round((box.Y + box.Height - (feetY - at.Value.up)) / box.Height, 4) });
				}
			foreach ((string name, double fx, double fy) in FlipbookDetails.DefaultPoints)
			{
				if (marked.ContainsKey(name) || (choices != null && choices.Placed(name) && written.Get(name) != null))
					continue;
				List<object> had = written.Get(name) as List<object>;
				(double x, double y)? mine = choices?.DefaultAt(name);
				bool ours = had == null || (mine.HasValue && had.Count == 2 && had[0] is double && had[1] is double && Math.Abs((double)had[0] - mine.Value.x) < 1e-6 && Math.Abs((double)had[1] - mine.Value.y) < 1e-6);
				if (!ours)
					continue;
				double x = figure.X + fx * figure.Width;
				double y = figure.Y + figure.Height - fy * figure.Height;
				double nx = Math.Round((x - box.X) / box.Width, 4), ny = Math.Round((box.Y + box.Height - y) / box.Height, 4);
				written.Set(name, new List<object> { nx, ny });
				choices?.SetDefaultAt(name, nx, ny);
			}
			choices?.Save();
			foreach (KeyValuePair<string, (ArtAnimation from, ArtPoint at)> m in marked)
			{
				if (choices != null && choices.Placed(m.Key))
					continue;
				double x = Math.Round((m.Value.at.X - m.Value.from.CanvasWidth / 2 - box.X) / box.Width, 4);
				double y = Math.Round((box.Y + box.Height - (m.Value.at.Y - m.Value.from.CanvasHeight)) / box.Height, 4);
				List<object> had = written.Get(m.Key) as List<object>;
				if (had != null && had.Count == 2 && had[0] is double && had[1] is double && (double)had[0] == x && (double)had[1] == y)
					continue;
				written.Set(m.Key, new List<object> { x, y });
				report.Notes.Add(ArtCode.PointFromSlice, m.Value.from.SourceName, "", "slice", m.Value.at.Slice, "point", m.Key);
			}
			root.Set("attachPoints", written);
		}

		/// <summary>How many frame files an animation's folder holds (0 when there is none).</summary>
		static int FramesIn(string dir)
		{
			if (!Directory.Exists(dir))
				return 0;
			return Directory.GetFiles(dir).Count(f => FrameFile.IsMatch(Path.GetFileName(f)));
		}
	}
}
