using System;
using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Art
{
	/// <summary>What a flipbook's ground asks of its frames as they are written (FlipbookWriter): where the ground line under the feet is (Stand's feet, as the pivot is found), each standing frame's feet moved onto it when the unit's choices ask (those more than Tolerance pixels off), and a soft ground shadow drawn under each frame but the portrait poses' (the kit's RigShadows: a dark ellipse two thirds as wide as what the unit draws standing, fading to its edge, under the feet), the frames' box grown to hold both. Coordinates are a canvas's, from its bottom middle, y down.</summary>
	public sealed class FlipbookGround
	{
		/// <summary>The alpha a pixel needs to be part of the feet (a soft shadow drawn under them is fainter).</summary>
		public const byte Solid = 128;

		/// <summary>How many pixels a standing frame's feet may be off the ground line before they are moved or said.</summary>
		public const int Tolerance = 2;

		/// <summary>How wide the shadow is drawn at its usual size, of what the unit draws standing.</summary>
		public const double ShadowWidth = 0.65;

		/// <summary>How tall the shadow is, of its width.</summary>
		public const double Flatness = 0.3;

		/// <summary>How dark the shadow's middle is (its alpha, 0 to 1).</summary>
		public const double ShadowAlpha = 0.4;

		/// <summary>The animations a unit plays standing on the ground, whose frames' feet are checked and lined up (by the start of their names: an attack or cast of any angle or letter too); not Run, Victory, Death, Dodge, Spawn, the teleports or the portrait poses, which may leave it (the kit's FlipbookFrames.Standing).</summary>
		public static readonly string[] Standing = { "Stand", "Idle", "Vanilla", "Walk", "Attack", "SpecialAttack", "SpellCast", "TakeDamage", "Speak", "Angry", "Crippled", "Frozen", "Fear", "Enraged", "Activate" };

		/// <summary>The portrait poses, which the game draws portraits from, so no shadow goes under them.</summary>
		public static readonly string[] Portraits = { "Portrait", "PortraitMap", "PortraitInitiative", "PortraitTurn" };

		/// <summary>The ground line across, from the canvas's bottom middle.</summary>
		public double FeetX;

		/// <summary>The ground line's height, from the canvas's bottom (0, or less: above it).</summary>
		public double FeetY;

		/// <summary>The shadow's box, or an empty one when it has none.</summary>
		public ArtRect Shadow;

		/// <summary>How far down each frame moved to put its feet on the ground line (up when less than 0).</summary>
		readonly Dictionary<ArtImage, int> lift = new Dictionary<ArtImage, int>();

		/// <summary>How far each standing animation's frames' feet are off the ground line in the art (above when more than 0), in frame order.</summary>
		readonly List<(string animation, int frame, int pixels)> measured = new List<(string, int, int)>();

		/// <summary>The frames shown only in portrait poses, which have no shadow.</summary>
		readonly HashSet<ArtImage> unshadowed = new HashSet<ArtImage>();

		/// <summary>How many standing frames were moved onto the ground line (a picture shown by several frames counted for each).</summary>
		public int Lifted { get; private set; }

		/// <summary>Whether a shadow is drawn.</summary>
		public bool HasShadow => !Shadow.IsEmpty;

		/// <summary>Whether an animation is one played standing (Standing).</summary>
		public static bool IsStanding(string animation)
		{
			return Standing.Any(s => animation == s || animation.StartsWith(s, StringComparison.Ordinal) && s != "Stand");
		}

		/// <summary>Whether an animation is one a shadow goes under: not a portrait pose, nor StandStatic when there is no Portrait (the game draws the portraits from it then).</summary>
		public static bool Shadowed(string animation, ICollection<string> names)
		{
			if (Portraits.Contains(animation))
				return false;
			return !(animation == "StandStatic" && !names.Contains("Portrait"));
		}

		/// <summary>What the ground asks of these animations' frames (box: what they draw, from a canvas's bottom middle) by the unit's choices.</summary>
		public static FlipbookGround Of(IList<ArtAnimation> animations, FlipbookChoices choices, ArtRect box)
		{
			FlipbookGround g = new FlipbookGround();
			ArtAnimation stand = animations.FirstOrDefault(a => a.Name == "Stand");
			ArtAnimation marked = stand != null && stand.Feet != null ? stand : animations.FirstOrDefault(a => a.Feet != null);
			g.FeetX = box.X + box.Width / 2.0;
			g.FeetY = box.Y + box.Height;
			if (marked != null)
			{
				g.FeetX = marked.Feet.X - marked.CanvasWidth / 2;
				g.FeetY = marked.Feet.Y - marked.CanvasHeight;
			}
			else if (stand != null && !stand.Bounds.IsEmpty)
			{
				FlipbookWriter.Feet(stand, out g.FeetX, out int y);
				g.FeetY = y;
			}
			bool lineUp = choices != null && choices.FeetOnGround;
			Dictionary<ArtImage, int> offOf = new Dictionary<ArtImage, int>();
			foreach (ArtAnimation a in animations.Where(a => IsStanding(a.Name)))
			{
				for (int f = 0; f < a.Frames.Count; f++)
				{
					ArtImage frame = a.Frames[f];
					if (!offOf.TryGetValue(frame, out int d))
					{
						int lowest = LowestSolid(frame);
						d = lowest < 0 ? 0 : (int)Math.Round(g.FeetY - (lowest + 1 - a.CanvasHeight));
						offOf[frame] = d;
					}
					if (Math.Abs(d) <= Tolerance)
						continue;
					if (lineUp)
					{
						g.lift[frame] = d;
						g.Lifted++;
					}
					else
						g.measured.Add((a.Name, f, d));
				}
			}
			HashSet<string> names = new HashSet<string>(animations.Select(a => a.Name), StringComparer.Ordinal);
			HashSet<ArtImage> shadowed = new HashSet<ArtImage>(animations.Where(a => Shadowed(a.Name, names)).SelectMany(a => a.Frames));
			foreach (ArtImage frame in animations.SelectMany(a => a.Frames))
				if (!shadowed.Contains(frame))
					g.unshadowed.Add(frame);
			double size = choices == null ? 0 : choices.Shadow;
			if (size > 0)
			{
				double standing = box.Width;
				if (stand != null && stand.Frames.Count > 0)
				{
					ArtRect b = stand.Frames[0].OpaqueBounds();
					if (!b.IsEmpty)
						standing = b.Width;
				}
				int w = Math.Max(8, (int)Math.Round(standing * ShadowWidth * size));
				int h = Math.Max(4, (int)Math.Round(w * Flatness));
				g.Shadow = new ArtRect((int)Math.Floor(g.FeetX - w / 2.0), (int)Math.Floor(g.FeetY - h / 2.0), w, h);
			}
			return g;
		}

		/// <summary>The standing frames still off the ground line as written (none moved onto it is), runs off alike together.</summary>
		public List<FeetOff> Off()
		{
			return FlipbookFeet.Runs(measured);
		}

		/// <summary>The frames' box grown to hold the frames moved and the shadow.</summary>
		public ArtRect Grow(ArtRect box, IList<ArtAnimation> animations)
		{
			foreach (ArtAnimation a in animations)
				foreach (ArtImage frame in a.Frames.Distinct())
					if (lift.TryGetValue(frame, out int d))
					{
						ArtRect b = frame.OpaqueBounds();
						if (!b.IsEmpty)
							box = box.Union(new ArtRect(b.X - a.CanvasWidth / 2, b.Y - a.CanvasHeight + d, b.Width, b.Height));
					}
			return HasShadow ? box.Union(Shadow) : box;
		}

		/// <summary>How far down a frame is moved (0 when it isn't).</summary>
		public int LiftOf(ArtImage frame)
		{
			return lift.TryGetValue(frame, out int d) ? d : 0;
		}

		/// <summary>Draws the shadow under a frame cropped to the box (its top left at the box's), unless the frame is only in portrait poses.</summary>
		public void DrawUnder(ArtImage cropped, ArtImage frame, ArtRect box)
		{
			if (!HasShadow || unshadowed.Contains(frame))
				return;
			Under(cropped, Shadow.X - box.X, Shadow.Y - box.Y, Shadow.Width, Shadow.Height);
		}

		/// <summary>Draws a soft shadow ellipse (its box at x, y in the picture) under a picture's pixels.</summary>
		public static void Under(ArtImage picture, int x, int y, int width, int height)
		{
			byte[] p = picture.Rgba;
			for (int row = Math.Max(0, y); row < Math.Min(picture.Height, y + height); row++)
			{
				for (int col = Math.Max(0, x); col < Math.Min(picture.Width, x + width); col++)
				{
					double dx = (col - x + 0.5 - width / 2.0) / (width / 2.0), dy = (row - y + 0.5 - height / 2.0) / (height / 2.0);
					double t = Math.Max(0, Math.Min(1, (1 - Math.Sqrt(dx * dx + dy * dy)) / 0.45));
					double sa = ShadowAlpha * t * t * (3 - 2 * t);
					if (sa <= 0)
						continue;
					int i = (row * picture.Width + col) * 4;
					double fa = p[i + 3] / 255.0;
					double oa = fa + sa * (1 - fa);
					if (oa <= 0)
						continue;
					p[i] = (byte)Math.Round((p[i] * fa + 20 * sa * (1 - fa)) / oa);
					p[i + 1] = (byte)Math.Round((p[i + 1] * fa + 26 * sa * (1 - fa)) / oa);
					p[i + 2] = (byte)Math.Round((p[i + 2] * fa + 20 * sa * (1 - fa)) / oa);
					p[i + 3] = (byte)Math.Round(oa * 255);
				}
			}
		}

		/// <summary>A picture's lowest row holding a solid pixel (Solid), or -1.</summary>
		public static int LowestSolid(ArtImage picture)
		{
			byte[] p = picture.Rgba;
			for (int row = picture.Height - 1; row >= 0; row--)
			{
				int start = row * picture.Width * 4;
				for (int col = 0; col < picture.Width; col++)
					if (p[start + col * 4 + 3] >= Solid)
						return row;
			}
			return -1;
		}
	}
}
