using System;
using System.Collections.Generic;

namespace Lokr.Studio.Art
{
	/// <summary>One animation drawn bigger or smaller, moved, turned or faded (kept per animation in the unit's art settings: FlipbookChoices.TransformOf): its size (1 as drawn), how far it moves in the art's pixels (right and up), how far it turns (degrees, clockwise) and how much of it shows (1 all of it); scaled and turned round the unit's feet.</summary>
	public sealed class ArtTransform
	{
		/// <summary>The smallest size.</summary>
		public const double LeastScale = 0.1;
		/// <summary>The biggest size.</summary>
		public const double MostScale = 10;
		/// <summary>The farthest it moves each way, in the art's pixels.</summary>
		public const double MostMove = 4096;

		/// <summary>Its size (1: as drawn).</summary>
		public double Scale = 1;
		/// <summary>How far right it moves, in the art's pixels.</summary>
		public double X;
		/// <summary>How far up it moves, in the art's pixels.</summary>
		public double Y;
		/// <summary>How far it turns, in degrees clockwise.</summary>
		public double Rotation;
		/// <summary>How much of it shows, 0 to 1.</summary>
		public double Alpha = 1;

		/// <summary>Whether it changes nothing.</summary>
		public bool Identity => Math.Abs(Scale - 1) < 1e-6 && Math.Abs(X) < 1e-6 && Math.Abs(Y) < 1e-6 && Math.Abs(Rotation) < 1e-6 && Math.Abs(Alpha - 1) < 1e-6;

		/// <summary>A transform read from its kept object (the identity for null).</summary>
		public static ArtTransform From(ArtJsonObject o)
		{
			ArtTransform t = new ArtTransform();
			if (o == null)
				return t;
			t.Scale = Clamp(Number(o.Get("scale"), 1), LeastScale, MostScale);
			t.X = Clamp(Number(o.Get("x"), 0), -MostMove, MostMove);
			t.Y = Clamp(Number(o.Get("y"), 0), -MostMove, MostMove);
			t.Rotation = Number(o.Get("rotation"), 0) % 360;
			t.Alpha = Clamp(Number(o.Get("alpha"), 1), 0, 1);
			return t;
		}

		/// <summary>The transform as its kept object (only what it changes).</summary>
		public ArtJsonObject ToJson()
		{
			ArtJsonObject o = new ArtJsonObject();
			if (Math.Abs(Scale - 1) >= 1e-6)
				o.Set("scale", Math.Round(Scale, 4));
			if (Math.Abs(X) >= 1e-6)
				o.Set("x", Math.Round(X, 2));
			if (Math.Abs(Y) >= 1e-6)
				o.Set("y", Math.Round(Y, 2));
			if (Math.Abs(Rotation) >= 1e-6)
				o.Set("rotation", Math.Round(Rotation, 2));
			if (Math.Abs(Alpha - 1) >= 1e-6)
				o.Set("alpha", Math.Round(Alpha, 4));
			return o;
		}

		/// <summary>A copy.</summary>
		public ArtTransform Clone()
		{
			return new ArtTransform { Scale = Scale, X = X, Y = Y, Rotation = Rotation, Alpha = Alpha };
		}

		/// <summary>The same transform kept within its limits.</summary>
		public ArtTransform Limited()
		{
			return new ArtTransform { Scale = Clamp(Scale, LeastScale, MostScale), X = Clamp(X, -MostMove, MostMove), Y = Clamp(Y, -MostMove, MostMove), Rotation = Rotation % 360, Alpha = Clamp(Alpha, 0, 1) };
		}

		/// <summary>Whether it is the same as another.</summary>
		public bool Same(ArtTransform o)
		{
			return o != null && ArtJson.Write(ToJson()) == ArtJson.Write(o.ToJson());
		}

		/// <summary>A kept number, or a default.</summary>
		static double Number(object v, double otherwise)
		{
			return v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : otherwise;
		}

		/// <summary>A number kept within limits.</summary>
		static double Clamp(double v, double least, double most)
		{
			return Math.Max(least, Math.Min(most, v));
		}
	}

	/// <summary>Draws animations as their transforms ask (FlipbookChoices.TransformOf) before they are written: each frame of a transformed animation scaled and turned round the unit's feet (Stand's, as the pivot is found), moved, and faded, on a canvas grown to hold it; when one reaches below the feet, every animation's canvas grows down alike, so all stay lined up by their bottom middle. A transformed animation keeps the feet it had (so Stand moved still stands where the unit stands, not where its art moved to).</summary>
	public static class ArtTransforms
	{
		/// <summary>The animations with their transforms drawn (the same list when none has one); sharp samples the nearest pixel (pixel art), else blends four.</summary>
		public static List<ArtAnimation> Apply(List<ArtAnimation> animations, FlipbookChoices choices, bool sharp)
		{
			if (choices == null || animations.TrueForAll(a => choices.TransformOf(a.Name).Identity))
				return animations;
			ArtAnimation stand = animations.Find(a => a.Name == "Stand");
			double feetX = 0, feetY = 0;
			ArtFeet standFeet = null;
			if (stand != null && stand.Feet != null)
			{
				feetX = stand.Feet.X - stand.CanvasWidth / 2;
				feetY = stand.Feet.Y - stand.CanvasHeight;
			}
			else if (stand != null && !stand.Bounds.IsEmpty)
			{
				int y;
				FlipbookWriter.Feet(stand, out feetX, out y);
				feetY = y;
				standFeet = new ArtFeet { X = feetX + stand.CanvasWidth / 2, Y = feetY + stand.CanvasHeight, Found = true };
			}
			List<KeyValuePair<ArtAnimation, ArtTransform>> work = new List<KeyValuePair<ArtAnimation, ArtTransform>>();
			int below = 0;
			Dictionary<ArtAnimation, int[]> extent = new Dictionary<ArtAnimation, int[]>();
			foreach (ArtAnimation a in animations)
			{
				ArtTransform t = choices.TransformOf(a.Name);
				if (t.Identity || a.Bounds.IsEmpty)
					continue;
				double minX, minY, maxX, maxY;
				Reach(a, t, feetX, feetY, out minX, out minY, out maxX, out maxY);
				int half = (int)Math.Ceiling(Math.Max(Math.Max(-minX, maxX) + 1, a.CanvasWidth / 2));
				int top = (int)Math.Ceiling(Math.Max(-minY + 1, a.CanvasHeight));
				below = Math.Max(below, (int)Math.Ceiling(Math.Max(0, maxY + 1)));
				extent[a] = new[] { half, top };
				work.Add(new KeyValuePair<ArtAnimation, ArtTransform>(a, t));
			}
			List<ArtAnimation> result = new List<ArtAnimation>();
			foreach (ArtAnimation a in animations)
			{
				int[] e;
				if (extent.TryGetValue(a, out e))
				{
					ArtTransform t = choices.TransformOf(a.Name);
					result.Add(Transformed(a, t, e[0], e[1], below, feetX, feetY, sharp, a == stand ? standFeet : null));
				}
				else if (below > 0)
					result.Add(Padded(a, below));
				else
					result.Add(a);
			}
			return result;
		}

		/// <summary>How far an animation's figures reach once transformed, from the canvas's bottom middle (y down).</summary>
		static void Reach(ArtAnimation a, ArtTransform t, double feetX, double feetY, out double minX, out double minY, out double maxX, out double maxY)
		{
			ArtRect b = a.Bounds;
			double ox = -(a.CanvasWidth / 2), oy = -a.CanvasHeight;
			minX = minY = double.MaxValue;
			maxX = maxY = double.MinValue;
			foreach (double cx in new[] { b.X + ox, b.X + b.Width + ox })
				foreach (double cy in new[] { b.Y + oy, b.Y + b.Height + oy })
				{
					double x, y;
					Forward(t, feetX, feetY, cx, cy, out x, out y);
					minX = Math.Min(minX, x);
					maxX = Math.Max(maxX, x);
					minY = Math.Min(minY, y);
					maxY = Math.Max(maxY, y);
				}
		}

		/// <summary>Where a point (from the canvas's bottom middle, y down) goes: scaled and turned round the feet, then moved.</summary>
		static void Forward(ArtTransform t, double feetX, double feetY, double x, double y, out double tx, out double ty)
		{
			double r = t.Rotation * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
			double dx = (x - feetX) * t.Scale, dy = (y - feetY) * t.Scale;
			tx = feetX + dx * c - dy * s + t.X;
			ty = feetY + dx * s + dy * c - t.Y;
		}

		/// <summary>An animation with its frames transformed onto a canvas half wide each way of its middle, top above and below under its bottom middle; its feet as they were (or found: those of Stand untransformed), its points moved with its art.</summary>
		static ArtAnimation Transformed(ArtAnimation a, ArtTransform t, int half, int top, int below, double feetX, double feetY, bool sharp, ArtFeet found)
		{
			ArtAnimation copy = Copy(a, half * 2, top + below);
			copy.Moved = true;
			Dictionary<ArtImage, ArtImage> made = new Dictionary<ArtImage, ArtImage>();
			for (int i = 0; i < a.Frames.Count; i++)
			{
				ArtImage f = a.Frames[i];
				ArtImage o;
				if (!made.TryGetValue(f, out o))
				{
					o = Draw(f, a.CanvasWidth / 2, a.CanvasHeight, t, half, top, top + below, feetX, feetY, sharp);
					made[f] = o;
				}
				copy.Add(o, a.Times[i]);
			}
			int dx = half - a.CanvasWidth / 2, dy = top - a.CanvasHeight;
			ArtFeet feet = a.Feet ?? found;
			if (feet != null)
				copy.Feet = new ArtFeet { X = feet.X + dx, Y = feet.Y + dy, Slice = feet.Slice, Layer = feet.Layer, Found = feet.Found };
			foreach (KeyValuePair<string, ArtPoint> p in a.Points)
			{
				double px, py;
				Forward(t, feetX, feetY, p.Value.X - a.CanvasWidth / 2, p.Value.Y - a.CanvasHeight, out px, out py);
				copy.Points[p.Key] = new ArtPoint { X = px + half, Y = py + top, Slice = p.Value.Slice };
			}
			return copy;
		}

		/// <summary>An animation on a canvas grown down by rows under its frames (everything else as it was).</summary>
		static ArtAnimation Padded(ArtAnimation a, int below)
		{
			ArtAnimation copy = Copy(a, a.CanvasWidth, a.CanvasHeight + below);
			Dictionary<ArtImage, ArtImage> made = new Dictionary<ArtImage, ArtImage>();
			for (int i = 0; i < a.Frames.Count; i++)
			{
				ArtImage f = a.Frames[i];
				ArtImage o;
				if (!made.TryGetValue(f, out o))
				{
					o = new ArtImage(f.Width, f.Height + below);
					Buffer.BlockCopy(f.Rgba, 0, o.Rgba, 0, f.Rgba.Length);
					made[f] = o;
				}
				copy.Add(o, a.Times[i]);
			}
			copy.Feet = a.Feet;
			foreach (KeyValuePair<string, ArtPoint> p in a.Points)
				copy.Points[p.Key] = p.Value;
			return copy;
		}

		/// <summary>An empty copy of an animation (no frames) on a canvas of a size.</summary>
		static ArtAnimation Copy(ArtAnimation a, int width, int height)
		{
			return new ArtAnimation { Name = a.Name, ArtistName = a.ArtistName, Played = a.Played, Alias = a.Alias, UnusedUnlessChosen = a.UnusedUnlessChosen, Chosen = a.Chosen, Source = a.Source, Scene = a.Scene, Tag = a.Tag, Fps = a.Fps, CanvasWidth = width, CanvasHeight = height, Transformed = true };
		}

		/// <summary>A frame drawn transformed onto a new canvas width by height whose bottom middle is half, top (it may reach below that): each pixel read back through the transform, the nearest (sharp) or four blended by their alpha (so edges don't darken), then faded.</summary>
		static ArtImage Draw(ArtImage f, int fromX, int fromY, ArtTransform t, int half, int top, int height, double feetX, double feetY, bool sharp)
		{
			ArtImage o = new ArtImage(half * 2, height);
			double r = t.Rotation * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
			byte[] src = f.Rgba, dst = o.Rgba;
			for (int py = 0; py < o.Height; py++)
			{
				for (int px = 0; px < o.Width; px++)
				{
					double u = px + 0.5 - half - t.X - feetX, v = py + 0.5 - top + t.Y - feetY;
					double sx = feetX + (u * c + v * s) / t.Scale + fromX, sy = feetY + (-u * s + v * c) / t.Scale + fromY;
					int q = (py * o.Width + px) * 4;
					if (sharp)
					{
						int ix = (int)Math.Floor(sx), iy = (int)Math.Floor(sy);
						if (ix < 0 || iy < 0 || ix >= f.Width || iy >= f.Height)
							continue;
						int at = (iy * f.Width + ix) * 4;
						if (src[at + 3] == 0)
							continue;
						dst[q] = src[at];
						dst[q + 1] = src[at + 1];
						dst[q + 2] = src[at + 2];
						dst[q + 3] = (byte)Math.Round(src[at + 3] * t.Alpha);
						continue;
					}
					double fx = sx - 0.5, fy = sy - 0.5;
					int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
					double ax = fx - x0, ay = fy - y0;
					double rr = 0, gg = 0, bb = 0, aa = 0;
					for (int k = 0; k < 4; k++)
					{
						int x = x0 + (k & 1), y = y0 + (k >> 1);
						if (x < 0 || y < 0 || x >= f.Width || y >= f.Height)
							continue;
						int at = (y * f.Width + x) * 4;
						double w = ((k & 1) == 1 ? ax : 1 - ax) * ((k >> 1) == 1 ? ay : 1 - ay) * src[at + 3];
						if (w <= 0)
							continue;
						rr += src[at] * w;
						gg += src[at + 1] * w;
						bb += src[at + 2] * w;
						aa += w;
					}
					int alpha = (int)Math.Round(aa * t.Alpha);
					if (alpha <= 0)
						continue;
					dst[q] = (byte)Math.Min(255, (int)Math.Round(rr / aa));
					dst[q + 1] = (byte)Math.Min(255, (int)Math.Round(gg / aa));
					dst[q + 2] = (byte)Math.Min(255, (int)Math.Round(bb / aa));
					dst[q + 3] = (byte)Math.Min(255, alpha);
				}
			}
			return o;
		}
	}
}
