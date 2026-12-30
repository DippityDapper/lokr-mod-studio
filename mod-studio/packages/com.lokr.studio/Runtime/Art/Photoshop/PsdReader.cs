using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Lokr.Studio.Art.Aseprite;

namespace Lokr.Studio.Art.Photoshop
{
	/// <summary>Reads the animations a Photoshop file holds: one per top-level group named after an animation (or whose name ends in a frame rate, "Fireball 12 fps"; beside those, any other top-level group too, left out unless set to play as something: ArtAnimationRoles), its layers the frames (bottom to top, as Photoshop's Make Frames From Layers takes them, or by the numbers ending their names when every one has its own), each frame drawn alone whatever its eye says (the group's own eye, opacity and mask only name it), a frame's duration from its name ("300 ms"), a group without a frame rate at the character's (Idle's, else 12 a second when other groups have their own); else one still named after the file, of every visible layer (the merged picture when the file has no layers). A layer named feet, pivot, origin, anchor, base or ground marks the feet, one named head point, chest point or cast point (or "point: Name") an attach point; a flat bottom layer, hidden layers and guides (a name starting with "_", or ref or reference) are left out, with notes.</summary>
	public static class PsdReader
	{
		/// <summary>The file extensions Photoshop saves (.psb: its large document format).</summary>
		public static readonly string[] Extensions = { ".psd", ".psb" };

		/// <summary>A frame rate ending a group's name: "12 fps", "(12fps)", "@12".</summary>
		static readonly Regex FpsSuffix = new Regex(@"^(.*?)[\s_\-]*(?:[\(\[]\s*)?(?:@\s*(\d{1,3})|(\d{1,3})\s*fps)\s*[\)\]]?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		/// <summary>A duration ending a frame's name: "300 ms", "(300ms)".</summary>
		static readonly Regex MsSuffix = new Regex(@"^(.*?)[\s_\-]*(?:[\(\[]\s*)?(\d{1,5})\s*ms\s*[\)\]]?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		/// <summary>The number ending a frame's name ("walk 03", "Frame 2").</summary>
		static readonly Regex Number = new Regex(@"(\d+)\s*$", RegexOptions.CultureInvariant);

		/// <summary>Opens a Photoshop file and reads its animations (with others: its other top-level groups too, beside the animation groups, left out unless chosen); throws ArtReadException when it can't be read (a file still being saved reads as incomplete).</summary>
		public static List<ArtAnimation> Read(string path, ArtNotes notes, bool others = false)
		{
			byte[] bytes;
			try
			{
				bytes = File.ReadAllBytes(path);
			}
			catch (Exception e)
			{
				if (e is IOException || e is UnauthorizedAccessException)
					throw new ArtReadException(new ArtNote(ArtCode.FileUnreadable, Path.GetFileName(path), "", "why", e.Message), e);
				throw;
			}
			PsdFile file = new PsdFile(path, bytes);
			try
			{
				return Read(file, notes, others);
			}
			catch (Exception e)
			{
				if (!PsdFile.IsDamage(e))
					throw;
				throw new ArtReadException(new ArtNote(ArtCode.PsdIncomplete, file.Name, "", "why", e.Message), e);
			}
		}

		/// <summary>Reads an opened file's animations (with others: its other top-level groups too, left out unless chosen), adding what reading and drawing met to notes.</summary>
		public static List<ArtAnimation> Read(PsdFile file, ArtNotes notes, bool withOthers = false)
		{
			List<ArtAnimation> result = new List<ArtAnimation>();
			Dictionary<ulong, List<ArtImage>> byHash = new Dictionary<ulong, List<ArtImage>>();
			Func<ArtImage, ArtImage> same = img =>
			{
				ulong h = Hash(img);
				List<ArtImage> list;
				if (!byHash.TryGetValue(h, out list))
					byHash[h] = list = new List<ArtImage>();
				ArtImage known = list.Find(o => o.SameAs(img));
				if (known != null)
					return known;
				list.Add(img);
				return img;
			};
			string stem = Path.GetFileNameWithoutExtension(file.Path);
			if (file.Layers.Count == 0)
			{
				ArtAnimation still = Start(file, stem, 0);
				still.Add(file.Merged(), 0);
				result.Add(still);
				notes.Add(ArtCode.PsdMergedUsed, file.Name, "");
				notes.AddRange(file.Notes.All);
				return result;
			}
			PsdCompositor comp = new PsdCompositor(file);
			ArtFeet feet = Feet(file, comp, notes);
			Dictionary<string, ArtPoint> points = Points(file, comp);
			List<PsdLayer> groups = file.Root.FindAll(l => l.IsGroup && !AseReader.IsGuide(l.Name) && IsAnimationGroup(l.Name));
			LeaveOut(file, comp, notes, groups.Count > 0);
			if (groups.Count == 0)
			{
				ArtAnimation still = Start(file, stem, 0);
				still.Add(same(comp.Render()), 0);
				still.Feet = feet;
				foreach (KeyValuePair<string, ArtPoint> p in points)
					still.Points[p.Key] = p.Value;
				result.Add(still);
			}
			HashSet<PsdLayer> others = new HashSet<PsdLayer>(groups.Count == 0 || !withOthers ? new List<PsdLayer>() : file.Root.FindAll(l => l.IsGroup && !AseReader.IsGuide(l.Name) && !IsAnimationGroup(l.Name) && l.Children.Exists(c => !AseReader.IsGuide(c.Name))));
			List<PsdLayer> read = file.Root.FindAll(l => groups.Contains(l) || others.Contains(l));
			for (int g = read.Count - 1; g >= 0; g--)
			{
				PsdLayer group = read[g];
				bool other = others.Contains(group);
				int fps;
				string name = Split(group.Name, FpsSuffix, out fps);
				List<PsdLayer> frames = group.Children.FindAll(l => !comp.LeftOut.Contains(l) && !AseReader.IsGuide(l.Name));
				if (frames.Count == 0)
				{
					if (!other)
						notes.Add(ArtCode.PsdEmptyGroup, file.Name, group.Path);
					continue;
				}
				bool numbered = ByNumbers(frames);
				ArtAnimation a = Start(file, name.Length > 0 ? name : stem, fps);
				a.Tag = group.Name;
				a.UnusedUnlessChosen = other;
				List<int> durations = new List<int>();
				bool timed = false;
				foreach (PsdLayer f in frames)
				{
					int ms;
					Split(f.Name, MsSuffix, out ms);
					timed |= ms > 0;
					durations.Add(ms > 0 ? ms : (int)Math.Round(1000.0 / (fps > 0 ? fps : FlipbookWriter.DefaultFps)));
				}
				int[] counts = new int[frames.Count];
				for (int i = 0; i < counts.Length; i++)
					counts[i] = 1;
				if (timed)
				{
					double off;
					a.Fps = AseTiming.Fps(durations, out counts, out off);
					if (off > 0)
						notes.Add(ArtCode.PsdTimingRounded, file.Name, group.Path, "animation", a.Name, "fps", a.Fps, "ms", Math.Round(off, 1));
				}
				for (int i = 0; i < frames.Count; i++)
				{
					ArtImage img = same(comp.Render(frames[i]));
					for (int k = 0; k < counts[i]; k++)
						a.Add(img, i);
				}
				a.Feet = feet;
				foreach (KeyValuePair<string, ArtPoint> p in points)
					a.Points[p.Key] = p.Value;
				result.Add(a);
				if (!other)
					notes.Add(ArtCode.PsdGroupUsed, file.Name, group.Path, "animation", a.Name, "frames", frames.Count, "order", numbered ? "numbers" : "stack", "fps", a.Fps);
			}
			ArtAnimation stand = result.Find(x => x.Name == "Stand");
			if (stand != null && stand.Fps == 0 && result.Exists(x => x.Fps > 0))
				stand.Fps = FlipbookWriter.DefaultFps;
			notes.AddRange(file.Notes.All);
			notes.AddRange(comp.Notes.All);
			return result;
		}

		/// <summary>A new animation as an artist named it, of the file's canvas.</summary>
		static ArtAnimation Start(PsdFile file, string artistName, int fps)
		{
			ArtAnimation a = ArtAnimationNames.Named(artistName);
			a.Source = file.Path;
			a.CanvasWidth = file.Width;
			a.CanvasHeight = file.Height;
			a.Fps = fps;
			return a;
		}

		/// <summary>Whether a top-level group is an animation: named after one the game plays (or by an everyday name), or its name ending in a frame rate.</summary>
		public static bool IsAnimationGroup(string name)
		{
			int fps;
			string bare = Split(name, FpsSuffix, out fps);
			return fps > 0 || ArtAnimationNames.IsAnimation(bare);
		}

		/// <summary>A name without the number a pattern finds at its end (a frame rate, a duration), and that number (0 when none).</summary>
		static string Split(string name, Regex pattern, out int number)
		{
			number = 0;
			Match m = pattern.Match(name ?? "");
			if (!m.Success)
				return (name ?? "").Trim();
			for (int g = 2; g < m.Groups.Count; g++)
				if (m.Groups[g].Success)
					number = int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
			return m.Groups[1].Value.Trim();
		}

		/// <summary>Orders frames by the numbers ending their names (durations taken off first) when every one has a number of its own, else keeps them bottom to top; whether the numbers were used.</summary>
		static bool ByNumbers(List<PsdLayer> frames)
		{
			if (frames.Count < 2)
				return false;
			Dictionary<PsdLayer, long> numbers = new Dictionary<PsdLayer, long>();
			HashSet<long> seen = new HashSet<long>();
			foreach (PsdLayer f in frames)
			{
				int ms;
				Match m = Number.Match(Split(f.Name, MsSuffix, out ms));
				long n;
				if (!m.Success || !long.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out n) || !seen.Add(n))
					return false;
				numbers[f] = n;
			}
			List<PsdLayer> sorted = new List<PsdLayer>(frames);
			sorted.Sort((x, y) => numbers[x].CompareTo(numbers[y]));
			frames.Clear();
			frames.AddRange(sorted);
			return true;
		}

		/// <summary>The feet a layer named feet (or pivot, origin, anchor, base, ground) marks: the middle of the bottom edge of its pixels' box; the layer is never drawn. Null when there is none with pixels.</summary>
		static ArtFeet Feet(PsdFile file, PsdCompositor comp, ArtNotes notes)
		{
			foreach (string wanted in AseReader.FeetSlices)
				foreach (PsdLayer l in file.Layers)
				{
					if (l.IsGroup || Letters(l.Name) != wanted)
						continue;
					comp.LeftOut.Add(l);
					ArtImage px = file.Pixels(l);
					ArtRect box = px == null ? new ArtRect(0, 0, 0, 0) : px.OpaqueBounds();
					if (box.IsEmpty)
						continue;
					return new ArtFeet { X = l.Bounds.X + box.X + box.Width / 2.0, Y = l.Bounds.Y + box.Y + box.Height, Slice = l.Name, Layer = true };
				}
			return null;
		}

		/// <summary>The layer names (as letters only, any case) that mark an attach point, with the game's name for it: a Photoshop layer is art, so a point's layer says it is one (head point, chest point, cast point; a layer named "point: Name" marks a point of the mod's own).</summary>
		public static readonly (string layer, string point)[] PointLayers = { ("headpoint", "Head"), ("chestpoint", "Chest"), ("castpoint", "CastPoint") };

		/// <summary>The attach points layers mark (PointLayers, or "point: Name"), anywhere and shown or hidden: the middle of each one's pixels; such a layer is never drawn. The first of a name counts.</summary>
		static Dictionary<string, ArtPoint> Points(PsdFile file, PsdCompositor comp)
		{
			Dictionary<string, ArtPoint> points = new Dictionary<string, ArtPoint>();
			foreach (PsdLayer l in file.Layers)
			{
				if (l.IsGroup)
					continue;
				string letters = Letters(l.Name);
				string point = null;
				foreach ((string layer, string name) in PointLayers)
					if (letters == layer)
						point = name;
				string trimmed = l.Name.Trim();
				if (point == null && trimmed.StartsWith("point:", StringComparison.OrdinalIgnoreCase) && trimmed.Length > 6)
					point = trimmed.Substring(6).Trim();
				if (point == null)
					continue;
				comp.LeftOut.Add(l);
				ArtImage px = file.Pixels(l);
				ArtRect box = px == null ? new ArtRect(0, 0, 0, 0) : px.OpaqueBounds();
				if (box.IsEmpty || points.ContainsKey(point))
					continue;
				points[point] = new ArtPoint { X = l.Bounds.X + box.X + box.Width / 2.0, Y = l.Bounds.Y + box.Y + box.Height / 2.0, Slice = l.Name };
			}
			return points;
		}

		/// <summary>Marks what an import leaves out, with notes: guides (anywhere), a flat bottom layer (a background), hidden layers that hold pixels where they would be drawn, and, when the file has animation groups, the other top-level layers.</summary>
		static void LeaveOut(PsdFile file, PsdCompositor comp, ArtNotes notes, bool animated)
		{
			foreach (PsdLayer l in file.Layers)
				if (AseReader.IsGuide(l.Name))
				{
					comp.LeftOut.Add(l);
					if (HasPixels(file, l))
						notes.Add(ArtCode.PsdGuideLeftOut, file.Name, l.Path);
				}
			PsdLayer bottom = file.Root.Count > 0 ? file.Root[0] : null;
			bool flat = false;
			if (bottom != null && !bottom.IsGroup && bottom.Visible && !comp.LeftOut.Contains(bottom) && Covers(file, bottom, out flat))
			{
				if (flat)
				{
					comp.LeftOut.Add(bottom);
					notes.Add(ArtCode.PsdBackgroundLeftOut, file.Name, bottom.Path);
				}
				else if (!animated)
					notes.Add(ArtCode.PsdFilledBackground, file.Name, bottom.Path);
			}
			foreach (PsdLayer l in file.Root)
			{
				if (comp.LeftOut.Contains(l))
					continue;
				bool group = l.IsGroup && IsAnimationGroup(l.Name);
				if (animated && !group)
				{
					if (l.Visible && HasPixels(file, l))
						notes.Add(ArtCode.PsdOutsideAnimations, file.Name, l.Path);
					comp.LeftOut.Add(l);
					continue;
				}
				if (animated)
					foreach (PsdLayer frame in l.Children)
						NoteHidden(file, comp, frame.Children, notes);
				else
					NoteHidden(file, comp, new List<PsdLayer> { l }, notes);
			}
		}

		/// <summary>Notes the hidden layers among nodes (and inside their visible groups) that hold pixels.</summary>
		static void NoteHidden(PsdFile file, PsdCompositor comp, List<PsdLayer> nodes, ArtNotes notes)
		{
			foreach (PsdLayer l in nodes)
			{
				if (comp.LeftOut.Contains(l))
					continue;
				if (!l.Visible)
				{
					if (HasPixels(file, l))
						notes.Add(ArtCode.PsdHiddenLeftOut, file.Name, l.Path);
					continue;
				}
				if (l.IsGroup)
					NoteHidden(file, comp, l.Children, notes);
			}
		}

		/// <summary>Whether a layer (or any layer in a group) has a pixel that isn't transparent.</summary>
		static bool HasPixels(PsdFile file, PsdLayer l)
		{
			if (l.IsGroup)
			{
				foreach (PsdLayer c in l.Children)
					if (HasPixels(file, c))
						return true;
				return false;
			}
			ArtImage px = file.Pixels(l);
			if (px == null)
				return false;
			for (int i = 3; i < px.Rgba.Length; i += 4)
				if (px.Rgba[i] != 0)
					return true;
			return false;
		}

		/// <summary>Whether a layer covers the whole canvas with opaque pixels, and whether they are all one colour.</summary>
		static bool Covers(PsdFile file, PsdLayer l, out bool flat)
		{
			flat = false;
			ArtImage px = file.Pixels(l);
			ArtRect b = l.Bounds;
			if (px == null || b.X > 0 || b.Y > 0 || b.X + b.Width < file.Width || b.Y + b.Height < file.Height || l.Opacity < 255 || (l.Mask != null && !l.Mask.Disabled))
				return false;
			bool one = true;
			int first = -1;
			for (int y = -b.Y; y < file.Height - b.Y; y++)
				for (int x = -b.X; x < file.Width - b.X; x++)
				{
					int i = (y * b.Width + x) * 4;
					if (px.Rgba[i + 3] != 255)
						return false;
					if (first < 0)
						first = i;
					else if (px.Rgba[i] != px.Rgba[first] || px.Rgba[i + 1] != px.Rgba[first + 1] || px.Rgba[i + 2] != px.Rgba[first + 2])
						one = false;
				}
			flat = one;
			return true;
		}

		/// <summary>A name as letters only, lower case.</summary>
		static string Letters(string name)
		{
			StringBuilder sb = new StringBuilder();
			foreach (char c in name ?? "")
				if (char.IsLetter(c))
					sb.Append(char.ToLowerInvariant(c));
			return sb.ToString();
		}

		/// <summary>A 64-bit FNV-1a hash of a picture's pixels.</summary>
		static ulong Hash(ArtImage img)
		{
			ulong h = 14695981039346656037UL;
			byte[] p = img.Rgba;
			for (int i = 0; i + 8 <= p.Length; i += 8)
				h = (h ^ BitConverter.ToUInt64(p, i)) * 1099511628211UL;
			for (int i = p.Length & ~7; i < p.Length; i++)
				h = (h ^ p[i]) * 1099511628211UL;
			return h;
		}
	}
}
