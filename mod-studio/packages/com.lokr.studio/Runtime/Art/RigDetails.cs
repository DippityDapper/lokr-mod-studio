using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Studio.Art
{
	/// <summary>One animation of a mod's part rig as its rig.json has it: its frames' durations, the events each frame fires and the attach points its frames place.</summary>
	public sealed class RigAnimation
	{
		/// <summary>Its name, as the game plays it.</summary>
		public string Name = "";

		/// <summary>Each frame's duration, in seconds.</summary>
		public readonly List<double> Durations = new List<double>();

		/// <summary>Each frame's events.</summary>
		public readonly List<List<string>> Events = new List<List<string>>();

		/// <summary>How many frames it has.</summary>
		public int Frames => Durations.Count;

		/// <summary>How long it plays, in seconds.</summary>
		public double Seconds => Durations.Sum();

		/// <summary>Its frames a second on average (its frames over its length), 0 when it has no length.</summary>
		public double Fps => Seconds > 0 ? Frames / Seconds : 0;

		/// <summary>The first frame an event is fired on, or -1.</summary>
		public int FrameOf(string ev)
		{
			return Events.FindIndex(e => e.Contains(ev));
		}
	}

	/// <summary>A mod's part rig (assets/units/Name/rig.json, the format ExoSkeletonDataAsset.ReloadData reads) for the program to show and change its timing and points: each animation's frames, durations and events, its attach points; changes written into rig.json keeping everything else it holds: an event moved to one frame (taken off the others), an animation played at other frames a second (every frame's duration scaled, so its own rhythm stays), an attach point moved in every frame of every animation (its motion kept) or added still.</summary>
	public sealed class RigDetails
	{
		/// <summary>The rig's file name.</summary>
		public const string File = "rig.json";

		/// <summary>The unit's folder.</summary>
		public string Folder = "";

		/// <summary>The rig file's path.</summary>
		public string RigPath => Path.Combine(Folder, File);

		/// <summary>Its pixels per unit (pixelsToUnits, 100 when it says none).</summary>
		public double PixelsPerUnit = 100;

		/// <summary>Its animations in the file's order.</summary>
		public readonly List<RigAnimation> Animations = new List<RigAnimation>();

		/// <summary>The attach points its frames place, by name, in the order first met.</summary>
		public readonly List<string> Points = new List<string>();

		/// <summary>What couldn't be read, or null.</summary>
		public string Problem;

		/// <summary>An animation by name, or null.</summary>
		public RigAnimation Animation(string name)
		{
			return Animations.FirstOrDefault(a => a.Name == name);
		}

		/// <summary>Whether a folder holds a rig.json.</summary>
		public static bool Is(string folder)
		{
			return !string.IsNullOrEmpty(folder) && System.IO.File.Exists(Path.Combine(folder, File));
		}

		/// <summary>Reads a rig folder's rig.json; Problem says what couldn't be read.</summary>
		public static RigDetails Read(string folder)
		{
			RigDetails d = new RigDetails { Folder = folder };
			ArtJsonObject root = d.Root(out d.Problem);
			if (root == null)
				return d;
			if (root.Get("pixelsToUnits") is double && (double)root.Get("pixelsToUnits") > 0)
				d.PixelsPerUnit = (double)root.Get("pixelsToUnits");
			foreach (ArtJsonObject anim in List(root.Get("animations")).OfType<ArtJsonObject>())
			{
				RigAnimation a = new RigAnimation { Name = anim.Get("name") as string ?? "" };
				foreach (ArtJsonObject frame in List(anim.Get("frames")).OfType<ArtJsonObject>())
				{
					a.Durations.Add(frame.Get("duration") is double ? (double)frame.Get("duration") : 0);
					a.Events.Add(List(frame.Get("events")).OfType<string>().ToList());
					foreach (ArtJsonObject point in List(frame.Get("attachPoints")).OfType<ArtJsonObject>())
					{
						string name = point.Get("name") as string;
						if (!string.IsNullOrEmpty(name) && !d.Points.Contains(name))
							d.Points.Add(name);
					}
				}
				d.Animations.Add(a);
			}
			return d;
		}

		/// <summary>Puts an event of an animation on a frame (kept where the fight still hears it: FlipbookDetails.Allowed): added there when the animation doesn't fire it; else the nearest frame firing it moves. Returns whether rig.json changed.</summary>
		public static bool SetEvent(string folder, string animation, string ev, int frame)
		{
			RigAnimation a = Read(folder).Animation(animation);
			if (a == null)
				return false;
			List<int> on = Enumerable.Range(0, a.Frames).Where(i => a.Events[i].Contains(ev)).ToList();
			int from = on.Count > 0 ? on.OrderBy(f => Math.Abs(f - frame)).First() : -1;
			return MoveEvent(folder, animation, ev, from, frame);
		}

		/// <summary>Moves one frame of an event (from: -1 adds one) to another, kept where the fight still hears it (FlipbookDetails.Allowed); its other frames stay. Returns whether rig.json changed.</summary>
		public static bool MoveEvent(string folder, string animation, string ev, int from, int to)
		{
			RigAnimation a = Read(folder).Animation(animation);
			if (a == null || a.Frames == 0)
				return false;
			Dictionary<string, List<int>> events = new Dictionary<string, List<int>>(StringComparer.Ordinal);
			for (int i = 0; i < a.Frames; i++)
				foreach (string e in a.Events[i])
				{
					if (!events.ContainsKey(e))
						events[e] = new List<int>();
					if (!(e == ev && i == from))
						events[e].Add(i);
				}
			int at = FlipbookDetails.Allowed(animation, ev, to, a.Frames, events);
			return EditFrames(folder, animation, frames =>
			{
				for (int i = 0; i < frames.Count; i++)
				{
					List<object> fired = frames[i].Get("events") as List<object>;
					if (fired == null)
					{
						fired = new List<object>();
						frames[i].Set("events", fired);
					}
					if (i == from)
						fired.RemoveAll(e => e as string == ev);
					if (i == at && !fired.Contains(ev))
					{
						int place = fired.FindIndex(e => e is string other && FlipbookDetails.EventOrder(other) > FlipbookDetails.EventOrder(ev));
						fired.Insert(place < 0 ? fired.Count : place, ev);
					}
				}
			});
		}

		/// <summary>Takes an event out of every frame of an animation. Returns whether rig.json changed.</summary>
		public static bool RemoveEvent(string folder, string animation, string ev)
		{
			return EditFrames(folder, animation, frames =>
			{
				foreach (ArtJsonObject frame in frames)
					(frame.Get("events") as List<object>)?.RemoveAll(e => e as string == ev);
			});
		}

		/// <summary>Plays an animation at other frames a second: every frame's duration scaled by its frames a second over the new, so its rhythm stays. Returns whether rig.json changed.</summary>
		public static bool SetFps(string folder, string animation, double fps)
		{
			RigDetails d = Read(folder);
			RigAnimation a = d.Animation(animation);
			if (a == null || fps <= 0 || a.Fps <= 0)
				return false;
			double scale = a.Fps / fps;
			return EditFrames(folder, animation, frames =>
			{
				foreach (ArtJsonObject frame in frames)
					if (frame.Get("duration") is double)
						frame.Set("duration", Math.Round((double)frame.Get("duration") * scale, 5));
			});
		}

		/// <summary>Moves an attach point by so many of the rig's pixels (right and up) in every frame of every animation, its motion kept; one the rig hasn't is added still, at that place from its root. Returns whether rig.json changed.</summary>
		public static bool MovePoint(string folder, string point, double right, double up)
		{
			RigDetails d = Read(folder);
			if (d.Problem != null || string.IsNullOrEmpty(point))
				return false;
			bool has = d.Points.Contains(point);
			return Edit(d, root =>
			{
				foreach (ArtJsonObject anim in List(root.Get("animations")).OfType<ArtJsonObject>())
				{
					foreach (ArtJsonObject frame in List(anim.Get("frames")).OfType<ArtJsonObject>())
					{
						List<object> points = frame.Get("attachPoints") as List<object>;
						if (points == null)
						{
							points = new List<object>();
							frame.Set("attachPoints", points);
						}
						if (!has)
						{
							ArtJsonObject made = new ArtJsonObject();
							made.Set("name", point);
							made.Set("matrix", new List<object> { 1.0, 0.0, 0.0, 1.0, Math.Round(right, 3), Math.Round(-up, 3) });
							made.Set("index", (double)points.Count);
							points.Add(made);
							continue;
						}
						foreach (ArtJsonObject p in points.OfType<ArtJsonObject>().Where(p => p.Get("name") as string == point))
						{
							List<object> m = p.Get("matrix") as List<object>;
							if (m != null && m.Count == 6 && m[4] is double && m[5] is double)
							{
								m[4] = Math.Round((double)m[4] + right, 3);
								m[5] = Math.Round((double)m[5] - up, 3);
							}
						}
					}
				}
			});
		}

		/// <summary>Changes one animation's frames (rig.json read again now) and writes the file when it changed.</summary>
		static bool EditFrames(string folder, string animation, Action<List<ArtJsonObject>> change)
		{
			RigDetails d = Read(folder);
			if (d.Problem != null || d.Animation(animation) == null || d.Animation(animation).Frames == 0)
				return false;
			return Edit(d, root =>
			{
				ArtJsonObject anim = List(root.Get("animations")).OfType<ArtJsonObject>().FirstOrDefault(a => a.Get("name") as string == animation);
				if (anim != null)
					change(List(anim.Get("frames")).OfType<ArtJsonObject>().ToList());
			});
		}

		/// <summary>Changes rig.json and writes it when it changed; returns whether it did.</summary>
		static bool Edit(RigDetails d, Action<ArtJsonObject> change)
		{
			ArtJsonObject root = d.Root(out string problem);
			if (root == null || problem != null)
				return false;
			string before = ArtJson.Write(root);
			change(root);
			string after = ArtJson.Write(root);
			if (after == before)
				return false;
			return FlipbookWriter.WriteIfChanged(d.RigPath, System.Text.Encoding.UTF8.GetBytes(after));
		}

		/// <summary>rig.json as an object, or null with the problem.</summary>
		ArtJsonObject Root(out string problem)
		{
			problem = null;
			if (!System.IO.File.Exists(RigPath))
			{
				problem = "no " + File;
				return null;
			}
			try
			{
				ArtJsonObject root = ArtJson.Parse(System.IO.File.ReadAllText(RigPath)) as ArtJsonObject;
				if (root == null)
					problem = "not an object";
				return root;
			}
			catch (Exception e)
			{
				if (!(e is FormatException || e is ArgumentException || e is IOException || e is UnauthorizedAccessException))
					throw;
				problem = e.Message;
				return null;
			}
		}

		/// <summary>A JSON array's items, or none.</summary>
		static List<object> List(object v)
		{
			return v as List<object> ?? new List<object>();
		}
	}
}
