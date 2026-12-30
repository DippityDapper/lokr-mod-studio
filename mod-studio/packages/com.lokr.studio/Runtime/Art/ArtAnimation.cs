using System.Collections.Generic;
using System.IO;

namespace Lokr.Studio.Art
{
	/// <summary>Feet an artist marked on the canvas (an Aseprite slice or a Photoshop layer named feet or pivot).</summary>
	public sealed class ArtFeet
	{
		/// <summary>Across the canvas from its left edge, in pixels.</summary>
		public double X;
		/// <summary>Down the canvas from its top edge, in pixels (the ground line under the feet).</summary>
		public double Y;
		/// <summary>The slice's (or layer's) name.</summary>
		public string Slice = "";
		/// <summary>Whether a layer marked them (a Photoshop layer named feet), not a slice.</summary>
		public bool Layer;
		/// <summary>Whether they were found in the art (Stand's lowest pixels, kept through a transform), not marked by the artist.</summary>
		public bool Found;
	}

	/// <summary>A point an artist marked on the canvas for an attach point (an Aseprite slice named head, chest, cast or after one of the unit's points).</summary>
	public sealed class ArtPoint
	{
		/// <summary>Across the canvas from its left edge, in pixels.</summary>
		public double X;
		/// <summary>Down the canvas from its top edge, in pixels.</summary>
		public double Y;
		/// <summary>The slice's name.</summary>
		public string Slice = "";
	}

	/// <summary>One animation read from an art program's file or a folder of frames: its frames in order (a held frame is the same picture again), each the whole canvas.</summary>
	public sealed class ArtAnimation
	{
		/// <summary>The name the game plays it by (ArtAnimationNames).</summary>
		public string Name = "";
		/// <summary>The name the artist gave it (file, folder, scene or frame name).</summary>
		public string ArtistName = "";
		/// <summary>Whether the game's unit views play an animation of this name.</summary>
		public bool Played;
		/// <summary>Whether the artist's name was an everyday one (idle, hurt) read as the game's.</summary>
		public bool Alias;
		/// <summary>Whether it is left out of the game's frames unless set to play as something (ArtAnimationRoles): a Photoshop group not named after an animation, beside groups that are.</summary>
		public bool UnusedUnlessChosen;
		/// <summary>Whether what it plays as was chosen in the program (ArtAnimationRoles), not read from its name.</summary>
		public bool Chosen;
		/// <summary>Whether its canvas was grown for a transform (its own, or another animation's reaching below the feet: ArtTransforms), so its size differing from the art's is no surprise.</summary>
		public bool Transformed;
		/// <summary>Whether its own art was drawn otherwise by a transform (bigger, moved, turned: ArtTransforms), so the unit's default attach points aren't placed by it.</summary>
		public bool Moved;
		/// <summary>The file or folder it came from.</summary>
		public string Source = "";
		/// <summary>The storyboard scene it is, or null.</summary>
		public string Scene;
		/// <summary>The Aseprite tag or Photoshop group it is, or null.</summary>
		public string Tag;
		/// <summary>Where the artist marked its feet (an Aseprite slice), or null to find them in the art.</summary>
		public ArtFeet Feet;
		/// <summary>Attach points the artist marked (an Aseprite slice), by the game's name for them (Head, Chest, CastPoint, ...).</summary>
		public readonly Dictionary<string, ArtPoint> Points = new Dictionary<string, ArtPoint>();
		/// <summary>Frames per second, or 0 when the source doesn't say (PNG frames).</summary>
		public int Fps;
		/// <summary>The canvas width every frame has.</summary>
		public int CanvasWidth;
		/// <summary>The canvas height every frame has.</summary>
		public int CanvasHeight;
		/// <summary>Its frames in order, each the whole canvas (a held frame is the same object again).</summary>
		public readonly List<ArtImage> Frames = new List<ArtImage>();
		/// <summary>The source's frame numbers its frames came from.</summary>
		public readonly List<int> Times = new List<int>();
		/// <summary>The union of every frame's non-empty pixels, in canvas coordinates.</summary>
		public ArtRect Bounds;
		/// <summary>How many of its frames are different pictures.</summary>
		public int DistinctFrames;

		/// <summary>Its source's file or folder name, as notes give it.</summary>
		public string SourceName { get { return Path.GetFileName(Source.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)); } }

		/// <summary>Adds a frame, counting a picture not seen before and growing the bounds by it.</summary>
		public void Add(ArtImage frame, int time)
		{
			if (!Frames.Contains(frame))
			{
				DistinctFrames++;
				Bounds = Bounds.Union(frame.OpaqueBounds());
			}
			Frames.Add(frame);
			Times.Add(time);
		}
	}
}
