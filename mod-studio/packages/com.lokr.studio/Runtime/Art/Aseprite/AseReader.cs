using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Lokr.Studio.Art.Aseprite
{
	/// <summary>Reads the animations an Aseprite file holds: one per tag (named by the tag, its frames in the tag's direction and repeats, a looped animation one seamless cycle), else one named after the file over all its frames; per-frame durations become one frame rate per animation with frames repeated (AseTiming); a slice named feet, pivot, origin, anchor, base or ground marks the feet, and slices named head, chest or cast (or point: Name) attach points; a flat Background layer, hidden layers, reference layers and guides (a name starting with "_", or ref or reference) are left out, with notes.</summary>
	public static class AseReader
	{
		/// <summary>The file extensions Aseprite saves.</summary>
		public static readonly string[] Extensions = { ".aseprite", ".ase" };

		/// <summary>The names of slices that mark the feet (compared as letters only, any case).</summary>
		public static readonly string[] FeetSlices = { "feet", "foot", "pivot", "origin", "anchor", "base", "ground" };

		/// <summary>Opens an Aseprite file and reads its animations; throws ArtReadException when it can't be read (a file still being saved reads as incomplete).</summary>
		public static List<ArtAnimation> Read(string path, ArtNotes notes)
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
			return Read(new AseFile(path, bytes), notes);
		}

		/// <summary>Reads an opened file's animations, adding what reading and drawing met to notes.</summary>
		public static List<ArtAnimation> Read(AseFile file, ArtNotes notes)
		{
			AseCompositor comp = Compositor(file, notes);
			Dictionary<int, ArtImage> drawn = new Dictionary<int, ArtImage>();
			Dictionary<ulong, List<ArtImage>> byHash = new Dictionary<ulong, List<ArtImage>>();
			Func<int, ArtImage> frame = f =>
			{
				ArtImage img;
				if (drawn.TryGetValue(f, out img))
					return img;
				img = comp.Render(f);
				ulong h = Hash(img);
				List<ArtImage> same;
				if (!byHash.TryGetValue(h, out same))
					byHash[h] = same = new List<ArtImage>();
				ArtImage known = same.Find(o => o.SameAs(img));
				if (known != null)
					img = known;
				else
					same.Add(img);
				drawn[f] = img;
				return img;
			};
			List<ArtAnimation> result = new List<ArtAnimation>();
			int count = file.FrameCount;
			List<AseTag> tags = file.Tags.FindAll(t => Math.Min(t.From, t.To) < count);
			if (tags.Count > 0)
			{
				bool[] tagged = new bool[count];
				foreach (AseTag tag in tags)
				{
					string name = tag.Name.Trim().Length > 0 ? tag.Name : Path.GetFileNameWithoutExtension(file.Path);
					ArtAnimation a = ArtAnimationNames.Named(name);
					bool looped = ArtAnimationNames.IsLooped(a.Name);
					List<int> order = Sequence(tag, count, looped);
					for (int f = Math.Min(tag.From, tag.To); f <= Math.Min(count - 1, Math.Max(tag.From, tag.To)); f++)
						tagged[f] = true;
					a.Tag = tag.Name;
					Fill(a, file, order, frame, notes);
					result.Add(a);
					notes.Add(ArtCode.AsepriteTagUsed, file.Name, "", "tag", tag.Name, "animation", a.Name, "first", tag.From, "last", tag.To, "direction", DirectionKey(tag.Direction), "frames", a.Frames.Count, "fps", a.Fps);
					if (looped && tag.Repeat > 1)
						notes.Add(ArtCode.AsepriteRepeatIgnored, file.Name, "", "tag", tag.Name, "animation", a.Name, "repeat", tag.Repeat);
				}
				string untagged = Ranges(tagged);
				if (untagged.Length > 0)
					notes.Add(ArtCode.AsepriteUntaggedFrames, file.Name, "", "frames", untagged);
			}
			else
			{
				ArtAnimation a = ArtAnimationNames.Named(Path.GetFileNameWithoutExtension(file.Path));
				List<int> order = new List<int>();
				for (int f = 0; f < count; f++)
					order.Add(f);
				Fill(a, file, order, frame, notes);
				result.Add(a);
			}
			notes.AddRange(file.Notes.All);
			notes.AddRange(comp.Notes.All);
			return result;
		}

		/// <summary>A compositor for a file with the layers an import leaves out (a flat Background, guides and reference layers) and notes saying so, and for hidden layers that hold pixels.</summary>
		public static AseCompositor Compositor(AseFile file, ArtNotes notes)
		{
			AseCompositor comp = new AseCompositor(file);
			foreach (AseLayer l in file.Layers)
			{
				bool parentShown = l.Parent == null || l.Parent.VisibleInHierarchy;
				if (!parentShown)
					continue;
				if (!l.Visible)
				{
					if (HasPixels(file, l))
						notes.Add(ArtCode.AsepriteHiddenLeftOut, file.Name, l.Path);
					continue;
				}
				if (l.IsReference || IsGuide(l.Name))
				{
					comp.LeftOut.Add(l);
					if (HasPixels(file, l))
						notes.Add(ArtCode.AsepriteGuideLeftOut, file.Name, l.Path);
				}
			}
			AseLayer bg = file.Layers.Find(l => l.IsBackground);
			if (bg != null && comp.Drawn(bg))
			{
				if (FlatBackground(file, bg))
				{
					comp.SkipBackground = true;
					notes.Add(ArtCode.AsepriteBackgroundLeftOut, file.Name, bg.Path);
				}
				else
					notes.Add(ArtCode.AsepriteFilledBackground, file.Name, bg.Path);
			}
			return comp;
		}

		/// <summary>Whether a layer name marks a guide the game leaves out: it starts with "_", or its first word is ref or reference.</summary>
		public static bool IsGuide(string name)
		{
			string n = (name ?? "").Trim();
			if (n.StartsWith("_", StringComparison.Ordinal))
				return true;
			StringBuilder word = new StringBuilder();
			foreach (char c in n)
			{
				if (!char.IsLetter(c))
					break;
				word.Append(char.ToLowerInvariant(c));
			}
			string w = word.ToString();
			return w == "ref" || w == "reference";
		}

		/// <summary>The frames a tag plays in order: forward, reverse or ping-pong; an animation the game loops is one seamless cycle (ping-pong without its two ends repeated), one it plays once is the tag played as Aseprite plays it once (its repeats, a ping-pong once each way unless it says otherwise).</summary>
		public static List<int> Sequence(AseTag tag, int frameCount, bool looped)
		{
			int from = Math.Max(0, Math.Min(tag.From, tag.To));
			int to = Math.Min(frameCount - 1, Math.Max(tag.From, tag.To));
			List<int> forward = new List<int>();
			for (int f = from; f <= to; f++)
				forward.Add(f);
			List<int> backward = new List<int>(forward);
			backward.Reverse();
			bool reverseFirst = tag.Direction == AseTag.Reverse || tag.Direction == AseTag.PingPongReverse;
			bool pingPong = tag.Direction == AseTag.PingPong || tag.Direction == AseTag.PingPongReverse;
			List<int> pass = reverseFirst ? backward : forward;
			List<int> other = reverseFirst ? forward : backward;
			List<int> order = new List<int>(pass);
			if (looped)
			{
				if (pingPong)
					for (int i = 1; i < other.Count - 1; i++)
						order.Add(other[i]);
				return order;
			}
			int passes = tag.Repeat > 0 ? tag.Repeat : pingPong ? 2 : 1;
			for (int p = 1; p < passes; p++)
			{
				if (pingPong)
				{
					List<int> now = p % 2 == 1 ? other : pass;
					for (int i = 1; i < now.Count; i++)
						order.Add(now[i]);
				}
				else
					order.AddRange(pass);
			}
			return order;
		}

		/// <summary>Fills an animation with frames in an order: its frame rate from their durations, each frame repeated as long as it lasts, the canvas's size, and the feet a slice marks on its first frame.</summary>
		static void Fill(ArtAnimation a, AseFile file, List<int> order, Func<int, ArtImage> frame, ArtNotes notes)
		{
			a.Source = file.Path;
			a.CanvasWidth = file.Width;
			a.CanvasHeight = file.Height;
			List<int> durations = new List<int>();
			foreach (int f in order)
				durations.Add(file.Durations[f]);
			int[] counts;
			double off;
			a.Fps = AseTiming.Fps(durations, out counts, out off);
			for (int i = 0; i < order.Count; i++)
			{
				ArtImage img = frame(order[i]);
				for (int k = 0; k < counts[i]; k++)
					a.Add(img, order[i]);
			}
			if (off > 0)
				notes.Add(ArtCode.AsepriteTimingRounded, file.Name, "", "animation", a.Name, "fps", a.Fps, "ms", Math.Round(off, 1));
			a.Feet = Feet(file, order.Count > 0 ? order[0] : 0);
			foreach (KeyValuePair<string, ArtPoint> p in Points(file, order.Count > 0 ? order[0] : 0))
				a.Points[p.Key] = p.Value;
		}

		/// <summary>The names of slices that mark an attach point (compared as letters only, any case), with the game's name for the point; a slice named "point: Name" marks a point of the mod's own.</summary>
		public static readonly (string slice, string point)[] PointSlices = { ("head", "Head"), ("chest", "Chest"), ("cast", "CastPoint"), ("castpoint", "CastPoint"), ("hand", "CastPoint") };

		/// <summary>The attach points slices mark on a frame (PointSlices, and a slice named point: Name for a point of the mod's own): each at its pivot pixel when it has one, else its middle.</summary>
		public static Dictionary<string, ArtPoint> Points(AseFile file, int frame)
		{
			Dictionary<string, ArtPoint> points = new Dictionary<string, ArtPoint>();
			foreach (AseSlice s in file.Slices)
			{
				string letters = Letters(s.Name);
				string point = null;
				foreach ((string slice, string name) in PointSlices)
					if (letters == slice)
						point = name;
				string trimmed = s.Name.Trim();
				if (point == null && trimmed.StartsWith("point:", StringComparison.OrdinalIgnoreCase) && trimmed.Length > 6)
					point = trimmed.Substring(6).Trim();
				if (point == null || points.ContainsKey(point))
					continue;
				AseSliceKey k = s.At(frame);
				if (k == null || k.Bounds.IsEmpty)
					continue;
				points[point] = k.HasPivot
					? new ArtPoint { X = k.Bounds.X + k.PivotX + 0.5, Y = k.Bounds.Y + k.PivotY + 0.5, Slice = s.Name }
					: new ArtPoint { X = k.Bounds.X + k.Bounds.Width / 2.0, Y = k.Bounds.Y + k.Bounds.Height / 2.0, Slice = s.Name };
			}
			return points;
		}

		/// <summary>The feet a slice named feet (or pivot, origin, anchor, base, ground) marks on a frame: its pivot pixel when it has one (across its middle, under its bottom), else the middle of its bottom edge; null when there is no such slice.</summary>
		public static ArtFeet Feet(AseFile file, int frame)
		{
			foreach (string wanted in FeetSlices)
				foreach (AseSlice s in file.Slices)
				{
					if (Letters(s.Name) != wanted)
						continue;
					AseSliceKey k = s.At(frame);
					if (k == null || k.Bounds.IsEmpty)
						continue;
					if (k.HasPivot)
						return new ArtFeet { X = k.Bounds.X + k.PivotX + 0.5, Y = k.Bounds.Y + k.PivotY + 1, Slice = s.Name };
					return new ArtFeet { X = k.Bounds.X + k.Bounds.Width / 2.0, Y = k.Bounds.Y + k.Bounds.Height, Slice = s.Name };
				}
			return null;
		}

		/// <summary>A tag direction's key in the words (art.aseprite.direction.*).</summary>
		public static string DirectionKey(int direction)
		{
			switch (direction)
			{
				case AseTag.Reverse: return "reverse";
				case AseTag.PingPong: return "ping_pong";
				case AseTag.PingPongReverse: return "ping_pong_reverse";
				default: return "forward";
			}
		}

		/// <summary>Whether a layer (or any layer in a group) has a cel on some frame.</summary>
		static bool HasPixels(AseFile file, AseLayer layer)
		{
			if (layer.Kind == AseLayer.GroupKind)
			{
				foreach (AseLayer c in layer.Children)
					if (HasPixels(file, c))
						return true;
				return false;
			}
			for (int f = 0; f < file.FrameCount; f++)
				if (file.Cel(f, layer.Index) != null)
					return true;
			return false;
		}

		/// <summary>Whether the Background layer only fills the canvas with one colour on every frame it has a cel on (so it is left out, as a battlefield is behind a character).</summary>
		static bool FlatBackground(AseFile file, AseLayer bg)
		{
			int bpp = file.BytesPerPixel;
			bool any = false;
			for (int f = 0; f < file.FrameCount; f++)
			{
				AseCel cel = file.Cel(f, bg.Index);
				if (cel == null)
					continue;
				AseCel src = file.Source(cel);
				if (src == null || src.Pixels == null)
					return false;
				if (cel.X > 0 || cel.Y > 0 || cel.X + src.Width < file.Width || cel.Y + src.Height < file.Height)
					return false;
				byte[] p = src.Pixels;
				for (int i = bpp; i + bpp <= p.Length; i += bpp)
					for (int b = 0; b < bpp; b++)
						if (p[i + b] != p[b])
							return false;
				any = true;
			}
			return any;
		}

		/// <summary>Frame numbers as ranges ("0, 4-6"), of those marked false.</summary>
		static string Ranges(bool[] tagged)
		{
			List<string> parts = new List<string>();
			for (int i = 0; i < tagged.Length; i++)
			{
				if (tagged[i])
					continue;
				int j = i;
				while (j + 1 < tagged.Length && !tagged[j + 1])
					j++;
				parts.Add(i == j ? i.ToString(System.Globalization.CultureInfo.InvariantCulture) : i.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-" + j.ToString(System.Globalization.CultureInfo.InvariantCulture));
				i = j;
			}
			return string.Join(", ", parts.ToArray());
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
