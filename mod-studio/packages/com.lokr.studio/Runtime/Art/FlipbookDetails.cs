using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Art
{
	/// <summary>One animation of a flipbook as the game plays it: its frames' files, its frames a second (its own or the unit's), the events it fires on each frame (its own from flipbook.json, else the game's defaults) and whether the game loops it.</summary>
	public sealed class FlipbookAnimation
	{
		/// <summary>Its name, as the game plays it (its folder's).</summary>
		public string Name = "";

		/// <summary>Its frames' files, in order.</summary>
		public readonly List<string> Files = new List<string>();

		/// <summary>Its frames a second.</summary>
		public double Fps;

		/// <summary>Whether flipbook.json gives it frames a second of its own.</summary>
		public bool OwnFps;

		/// <summary>The events it fires, each on its frames (its own, else the defaults).</summary>
		public Dictionary<string, List<int>> Events = new Dictionary<string, List<int>>(StringComparer.Ordinal);

		/// <summary>Whether flipbook.json names its events (they replace the defaults).</summary>
		public bool OwnEvents;

		/// <summary>Whether the game loops it (it then fires no events of its own by default).</summary>
		public bool Loops;

		/// <summary>How many frames it has.</summary>
		public int Frames => Files.Count;

		/// <summary>How long it plays, in seconds.</summary>
		public double Seconds => Fps > 0 ? Frames / Fps : 0;

		/// <summary>The events fired on a frame, in the game's order (start, hit, end, then the others by name).</summary>
		public List<string> EventsOn(int frame)
		{
			return Events.Where(e => e.Value.Contains(frame)).Select(e => e.Key).OrderBy(FlipbookDetails.EventOrder).ThenBy(e => e, StringComparer.Ordinal).ToList();
		}

		/// <summary>The first frame an event is fired on, or -1.</summary>
		public int FrameOf(string ev)
		{
			return Events.TryGetValue(ev, out List<int> frames) && frames.Count > 0 ? frames.Min() : -1;
		}
	}

	/// <summary>An attach point of a flipbook, where the game's effects and shots start or land on the unit: its name and place as fractions of the frame from its bottom left; whether it is one of the game's defaults (flipbook.json names none) and one of the four every unit has.</summary>
	public sealed class FlipbookPoint
	{
		/// <summary>Its name, as the game's effects ask for it (Head, Chest, Base, CastPoint, or one of the mod's).</summary>
		public string Name = "";

		/// <summary>Across the frame from its left, as a fraction.</summary>
		public double X;

		/// <summary>Up the frame from its bottom, as a fraction.</summary>
		public double Y;

		/// <summary>Whether it is the game's default (flipbook.json names no attach points).</summary>
		public bool Default;

		/// <summary>Whether it is one of the four every unit has (Base, Chest, Head, CastPoint).</summary>
		public bool Main => FlipbookDetails.MainPoints.Contains(Name);
	}

	/// <summary>A mod's flipbook unit (assets/units/Name/) as the game reads it, for the program to show and change what the art doesn't make: its frame size, pixels per unit and pivot (the feet), each animation's frames, frames a second and events, and its attach points; and the changes, written into its flipbook.json keeping everything else it holds, always as the game's loader takes them (events given replace the defaults, so the others are written with a moved one; attach points given replace the defaults, so all are written; frames kept within the animation). Plain C#: reads frame sizes from the PNG files' headers.</summary>
	public sealed class FlipbookDetails
	{
		/// <summary>The event an animation that isn't looped fires on its first frame.</summary>
		public const string Start = "AbilityStart";

		/// <summary>The event the fight lands an attack's or a cast's damage on.</summary>
		public const string Action = "AbilityAction";

		/// <summary>The event the fight waits for before going on.</summary>
		public const string End = "AbilityEnd";

		/// <summary>The attach points every unit has, in the order shown.</summary>
		public static readonly string[] MainPoints = { "Head", "Chest", "CastPoint", "Base" };

		/// <summary>The game's attach points for a flipbook whose flipbook.json names none (ModFlipbooks): Base at the feet, Chest at 45% of the height, Head at 85%, CastPoint ahead at 75% of the width and 55% of the height.</summary>
		public static readonly IReadOnlyList<(string name, double x, double y)> DefaultPoints = new[] { ("Base", 0.5, 0.0), ("Chest", 0.5, 0.45), ("Head", 0.5, 0.85), ("CastPoint", 0.75, 0.55) };

		/// <summary>A frame file's name, as the game reads them.</summary>
		static readonly Regex FrameFile = new Regex(@"^(\d+)\.png$", RegexOptions.IgnoreCase);

		/// <summary>The unit's folder.</summary>
		public string Folder = "";

		/// <summary>The settings file's path (there or not).</summary>
		public string SettingsPath => Path.Combine(Folder, FlipbookWriter.SettingsFile);

		/// <summary>Every frame's width, in pixels (its first frame's; 0 when it has none).</summary>
		public int Width;

		/// <summary>Every frame's height, in pixels.</summary>
		public int Height;

		/// <summary>Its pixels per unit (100 when flipbook.json says none).</summary>
		public double PixelsPerUnit = 100;

		/// <summary>Its feet across the frame, as a fraction from its left.</summary>
		public double PivotX = 0.5;

		/// <summary>Its feet up the frame, as a fraction from its bottom.</summary>
		public double PivotY;

		/// <summary>The unit's frames a second.</summary>
		public double Fps = FlipbookWriter.DefaultFps;

		/// <summary>Its animations, Stand first, then by name.</summary>
		public readonly List<FlipbookAnimation> Animations = new List<FlipbookAnimation>();

		/// <summary>Its attach points (its own, else the game's defaults).</summary>
		public readonly List<FlipbookPoint> Points = new List<FlipbookPoint>();

		/// <summary>Whether flipbook.json names its attach points.</summary>
		public bool OwnPoints;

		/// <summary>What couldn't be read of flipbook.json (it is then left as it is), or null.</summary>
		public string Problem;

		/// <summary>An animation by name, or null.</summary>
		public FlipbookAnimation Animation(string name)
		{
			return Animations.FirstOrDefault(a => a.Name == name);
		}

		/// <summary>An attach point by name, or null.</summary>
		public FlipbookPoint Point(string name)
		{
			return Points.FirstOrDefault(p => p.Name == name);
		}

		/// <summary>Where an event comes in a frame's list: start, hit, end, then the others.</summary>
		public static int EventOrder(string ev)
		{
			return ev == Start ? 0 : ev == Action ? 1 : ev == End ? 2 : 3;
		}

		/// <summary>Whether a folder is a flipbook unit (as the game decides: a flipbook.json, or a Stand folder of frames from 0).</summary>
		public static bool Is(string folder)
		{
			return !string.IsNullOrEmpty(folder) && Directory.Exists(folder) && ModFlipbooks.IsFlipbook(folder);
		}

		/// <summary>Reads a flipbook folder as the game would play it; Problem says what of flipbook.json couldn't be read (its settings then the defaults).</summary>
		public static FlipbookDetails Read(string folder)
		{
			FlipbookDetails d = new FlipbookDetails { Folder = folder };
			ArtJsonObject root = d.Settings(out d.Problem) ?? new ArtJsonObject();
			if (root.Get("pixelsPerUnit") is double && (double)root.Get("pixelsPerUnit") > 0)
				d.PixelsPerUnit = (double)root.Get("pixelsPerUnit");
			List<object> pivot = root.Get("pivot") as List<object>;
			if (pivot != null && pivot.Count == 2 && pivot[0] is double && pivot[1] is double)
			{
				d.PivotX = (double)pivot[0];
				d.PivotY = (double)pivot[1];
			}
			if (root.Get("fps") is double && (double)root.Get("fps") > 0)
				d.Fps = (double)root.Get("fps");
			ArtJsonObject points = root.Get("attachPoints") as ArtJsonObject;
			d.OwnPoints = points != null;
			if (points != null)
			{
				foreach (string name in points.Keys)
				{
					List<object> at = points.Get(name) as List<object>;
					if (at != null && at.Count == 2 && at[0] is double && at[1] is double)
						d.Points.Add(new FlipbookPoint { Name = name, X = (double)at[0], Y = (double)at[1] });
				}
			}
			else
			{
				foreach ((string name, double x, double y) in DefaultPoints)
					d.Points.Add(new FlipbookPoint { Name = name, X = x, Y = y, Default = true });
			}
			ArtJsonObject named = root.Get("animations") as ArtJsonObject;
			if (Directory.Exists(folder))
			{
				foreach (string dir in Directory.GetDirectories(folder).OrderBy(x => Path.GetFileName(x) == "Stand" ? 0 : 1).ThenBy(x => Path.GetFileName(x), StringComparer.Ordinal))
				{
					SortedDictionary<int, string> frames = new SortedDictionary<int, string>();
					foreach (string file in Directory.GetFiles(dir))
					{
						Match m = FrameFile.Match(Path.GetFileName(file));
						if (m.Success && int.TryParse(m.Groups[1].Value, out int n) && !frames.ContainsKey(n))
							frames[n] = file;
					}
					if (frames.Count == 0)
						continue;
					FlipbookAnimation a = new FlipbookAnimation { Name = Path.GetFileName(dir), Fps = d.Fps, Loops = ModFlipbooks.Looping.Contains(Path.GetFileName(dir)) };
					a.Files.AddRange(frames.Values);
					ArtJsonObject own = named == null ? null : named.Get(a.Name) as ArtJsonObject;
					if (own != null && own.Get("fps") is double && (double)own.Get("fps") > 0)
					{
						a.Fps = (double)own.Get("fps");
						a.OwnFps = true;
					}
					ArtJsonObject events = own == null ? null : own.Get("events") as ArtJsonObject;
					if (events != null)
					{
						a.OwnEvents = true;
						foreach (string e in events.Keys)
						{
							List<int> on = Frames(events.Get(e)).Where(f => f >= 0 && f < a.Frames).Distinct().OrderBy(f => f).ToList();
							if (on.Count > 0)
								a.Events[e] = on;
						}
					}
					else
						a.Events = Defaults(a.Name, a.Frames);
					d.Animations.Add(a);
				}
			}
			FlipbookAnimation first = d.Animation("Stand") ?? d.Animations.FirstOrDefault();
			if (first != null && first.Files.Count > 0)
				PngSize(first.Files[0], out d.Width, out d.Height);
			return d;
		}

		/// <summary>The events the game fires on an animation of so many frames by default (ModFlipbooks.DefaultEvents).</summary>
		public static Dictionary<string, List<int>> Defaults(string animation, int frames)
		{
			Dictionary<string, List<int>> events = new Dictionary<string, List<int>>(StringComparer.Ordinal);
			if (frames <= 0)
				return events;
			foreach (KeyValuePair<string, List<int>> e in ModFlipbooks.DefaultEvents(animation, frames))
				events[e.Key] = e.Value.ToList();
			return events;
		}

		/// <summary>Whether an animation's events are the game's defaults for it (whether written or not).</summary>
		public static bool AreDefaults(FlipbookAnimation a)
		{
			Dictionary<string, List<int>> defaults = Defaults(a.Name, a.Frames);
			return defaults.Count == a.Events.Count && defaults.All(e => a.Events.TryGetValue(e.Key, out List<int> on) && on.SequenceEqual(e.Value));
		}

		/// <summary>Puts an event of an animation on a frame (kept where the fight still hears it: Allowed), writing every event it fires, so the game's defaults it keeps stay: an event it didn't fire is added there; one it fires on one frame moves; one it fires on several has the nearest of them moved. Returns whether flipbook.json changed.</summary>
		public static bool SetEvent(string folder, string animation, string ev, int frame)
		{
			FlipbookDetails d = Read(folder);
			FlipbookAnimation a = d.Animation(animation);
			if (a == null || a.Frames == 0 || string.IsNullOrEmpty(ev) || d.Problem != null)
				return false;
			int from = a.Events.TryGetValue(ev, out List<int> had) && had.Count > 0 ? had.OrderBy(f => Math.Abs(f - frame)).First() : -1;
			return MoveEvent(folder, animation, ev, from, frame);
		}

		/// <summary>Moves one frame of an event (from: -1 adds a frame) to another, kept where the fight still hears it (Allowed); its other frames stay. Returns whether flipbook.json changed.</summary>
		public static bool MoveEvent(string folder, string animation, string ev, int from, int to)
		{
			FlipbookDetails d = Read(folder);
			FlipbookAnimation a = d.Animation(animation);
			if (a == null || a.Frames == 0 || string.IsNullOrEmpty(ev) || d.Problem != null)
				return false;
			Dictionary<string, List<int>> events = a.Events.ToDictionary(e => e.Key, e => e.Value.ToList(), StringComparer.Ordinal);
			List<int> frames = events.TryGetValue(ev, out List<int> had) ? had : new List<int>();
			frames.Remove(from);
			events[ev] = frames;
			frames.Add(Allowed(a.Name, ev, to, a.Frames, events));
			events[ev] = frames.Distinct().OrderBy(f => f).ToList();
			return WriteEvents(d, a, events);
		}

		/// <summary>Where an event can go so the fight still hears it, nearest the frame asked for: within the animation; in an animation the game doesn't loop, the hit and the end not on its first frame (fired as the clip starts, before the fight listens) when it has more, no hit after its first end and no end before its last hit (the fight goes on at the end, so a later hit lands nothing).</summary>
		public static int Allowed(string animation, string ev, int frame, int frames, IDictionary<string, List<int>> events)
		{
			frame = Math.Max(0, Math.Min(frames - 1, frame));
			if (ModFlipbooks.Looping.Contains(animation) || frames <= 1)
				return frame;
			if (ev == Action || ev == End)
				frame = Math.Max(1, frame);
			if (ev == Action && events.TryGetValue(End, out List<int> ends) && ends.Count > 0)
				frame = Math.Min(frame, ends.Min());
			if (ev == End && events.TryGetValue(Action, out List<int> hits) && hits.Count > 0)
				frame = Math.Max(frame, hits.Max());
			return frame;
		}

		/// <summary>Takes an event out of an animation (it then never fires it), writing every other event it fires. Returns whether flipbook.json changed.</summary>
		public static bool RemoveEvent(string folder, string animation, string ev)
		{
			FlipbookDetails d = Read(folder);
			FlipbookAnimation a = d.Animation(animation);
			if (a == null || !a.Events.ContainsKey(ev) || d.Problem != null)
				return false;
			Dictionary<string, List<int>> events = a.Events.Where(e => e.Key != ev).ToDictionary(e => e.Key, e => e.Value.ToList(), StringComparer.Ordinal);
			return WriteEvents(d, a, events);
		}

		/// <summary>Gives an animation the game's default events again (its events taken out of flipbook.json). Returns whether the file changed.</summary>
		public static bool ResetEvents(string folder, string animation)
		{
			FlipbookDetails d = Read(folder);
			if (d.Problem != null)
				return false;
			return Edit(d, root =>
			{
				ArtJsonObject anims = root.Get("animations") as ArtJsonObject;
				ArtJsonObject own = anims == null ? null : anims.Get(animation) as ArtJsonObject;
				if (own == null)
					return;
				own.Remove("events");
				Tidy(root, animation);
			});
		}

		/// <summary>Sets an animation's own frames a second in flipbook.json, changing no other animation's (when Stand's changes, those playing at the unit's are given it as their own first). Returns whether the file changed.</summary>
		public static bool SetFps(string folder, string animation, double fps)
		{
			FlipbookDetails d = Read(folder);
			if (d.Problem != null || fps <= 0 || d.Animation(animation) == null)
				return false;
			return Edit(d, root =>
			{
				ArtJsonObject anims = root.Child("animations");
				anims.Child(animation).Set("fps", fps);
				if (animation != "Stand")
					return;
				foreach (FlipbookAnimation other in d.Animations.Where(a => a.Name != "Stand" && !a.OwnFps))
					anims.Child(other.Name).Set("fps", other.Fps);
				root.Set("fps", fps);
			});
		}

		/// <summary>Places an attach point (as fractions of the frame from its bottom left, kept a frame's width or height beyond it at most), writing every attach point it has, so the defaults it keeps stay; a point it didn't have is added. Returns whether flipbook.json changed.</summary>
		public static bool SetPoint(string folder, string point, double x, double y)
		{
			FlipbookDetails d = Read(folder);
			if (d.Problem != null || string.IsNullOrEmpty(point))
				return false;
			List<FlipbookPoint> points = d.Points.Select(p => new FlipbookPoint { Name = p.Name, X = p.X, Y = p.Y }).ToList();
			FlipbookPoint at = points.FirstOrDefault(p => p.Name == point);
			if (at == null)
			{
				at = new FlipbookPoint { Name = point };
				points.Add(at);
			}
			at.X = Math.Round(Math.Max(-1, Math.Min(2, x)), 4);
			at.Y = Math.Round(Math.Max(-1, Math.Min(2, y)), 4);
			return WritePoints(d, points);
		}

		/// <summary>Takes an attach point out (not one of the four every unit has). Returns whether flipbook.json changed.</summary>
		public static bool RemovePoint(string folder, string point)
		{
			FlipbookDetails d = Read(folder);
			if (d.Problem != null || MainPoints.Contains(point) || d.Point(point) == null)
				return false;
			return WritePoints(d, d.Points.Where(p => p.Name != point).ToList());
		}

		/// <summary>Gives the unit the game's default attach points again (attachPoints taken out of flipbook.json; points of the mod's own go with them). Returns whether the file changed.</summary>
		public static bool ResetPoints(string folder)
		{
			FlipbookDetails d = Read(folder);
			if (d.Problem != null)
				return false;
			return Edit(d, root => root.Remove("attachPoints"));
		}

		/// <summary>Writes an animation's events: taken out of flipbook.json when they are the game's defaults, else every one with its frames.</summary>
		static bool WriteEvents(FlipbookDetails d, FlipbookAnimation a, Dictionary<string, List<int>> events)
		{
			FlipbookAnimation probe = new FlipbookAnimation { Name = a.Name, Events = events };
			probe.Files.AddRange(a.Files);
			bool defaults = AreDefaults(probe);
			return Edit(d, root =>
			{
				if (defaults)
				{
					ArtJsonObject anims = root.Get("animations") as ArtJsonObject;
					ArtJsonObject own = anims == null ? null : anims.Get(a.Name) as ArtJsonObject;
					if (own != null)
					{
						own.Remove("events");
						Tidy(root, a.Name);
					}
					return;
				}
				ArtJsonObject written = new ArtJsonObject();
				foreach (KeyValuePair<string, List<int>> e in events.OrderBy(e => EventOrder(e.Key)).ThenBy(e => e.Key, StringComparer.Ordinal))
				{
					List<int> on = e.Value.Distinct().OrderBy(f => f).ToList();
					written.Set(e.Key, on.Count == 1 ? (object)(double)on[0] : on.Select(f => (object)(double)f).ToList());
				}
				root.Child("animations").Child(a.Name).Set("events", written);
			});
		}

		/// <summary>Writes the attach points, every one with its place.</summary>
		static bool WritePoints(FlipbookDetails d, List<FlipbookPoint> points)
		{
			return Edit(d, root =>
			{
				ArtJsonObject written = new ArtJsonObject();
				foreach (FlipbookPoint p in points)
					written.Set(p.Name, new List<object> { p.X, p.Y });
				root.Set("attachPoints", written);
			});
		}

		/// <summary>Takes out an animation's entry when nothing is left in it, and animations when none is left.</summary>
		static void Tidy(ArtJsonObject root, string animation)
		{
			ArtJsonObject anims = root.Get("animations") as ArtJsonObject;
			if (anims == null)
				return;
			ArtJsonObject own = anims.Get(animation) as ArtJsonObject;
			if (own != null && own.Keys.Count == 0)
				anims.Remove(animation);
			if (anims.Keys.Count == 0)
				root.Remove("animations");
		}

		/// <summary>Changes flipbook.json (read again now, so nothing written since is lost) and writes it when it changed; returns whether it did.</summary>
		static bool Edit(FlipbookDetails d, Action<ArtJsonObject> change)
		{
			ArtJsonObject root = d.Settings(out string problem);
			if (problem != null)
				return false;
			root = root ?? new ArtJsonObject();
			string before = ArtJson.Write(root);
			change(root);
			string after = ArtJson.Write(root);
			if (after == before && File.Exists(d.SettingsPath))
				return false;
			Directory.CreateDirectory(d.Folder);
			return FlipbookWriter.WriteIfChanged(d.SettingsPath, System.Text.Encoding.UTF8.GetBytes(after));
		}

		/// <summary>flipbook.json as an object (null when there is none); problem says why it can't be read.</summary>
		ArtJsonObject Settings(out string problem)
		{
			problem = null;
			if (!File.Exists(SettingsPath))
				return null;
			try
			{
				ArtJsonObject root = ArtJson.Parse(File.ReadAllText(SettingsPath)) as ArtJsonObject;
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

		/// <summary>A frame or a list of frames, as numbers.</summary>
		static IEnumerable<int> Frames(object v)
		{
			if (v is double)
				yield return (int)Math.Round((double)v);
			List<object> list = v as List<object>;
			if (list != null)
				foreach (object f in list)
					if (f is double)
						yield return (int)Math.Round((double)f);
		}

		/// <summary>A PNG file's size from its header (0 by 0 when it can't be read).</summary>
		public static bool PngSize(string path, out int width, out int height)
		{
			width = 0;
			height = 0;
			try
			{
				using (FileStream f = File.OpenRead(path))
				{
					byte[] head = new byte[24];
					if (f.Read(head, 0, 24) < 24 || head[0] != 0x89 || head[1] != 0x50 || head[12] != (byte)'I' || head[13] != (byte)'H')
						return false;
					width = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
					height = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
					return true;
				}
			}
			catch (IOException)
			{
				return false;
			}
		}

		/// <summary>A number the invariant way, for notes.</summary>
		public static string Number(double v)
		{
			return v.ToString("0.##", CultureInfo.InvariantCulture);
		}
	}
}
