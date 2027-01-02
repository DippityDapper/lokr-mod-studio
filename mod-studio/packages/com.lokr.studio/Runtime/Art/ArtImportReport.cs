using System.Collections.Generic;

namespace Lokr.Studio.Art
{
	/// <summary>One animation an import found, as the report lists it.</summary>
	public sealed class ArtAnimationInfo
	{
		/// <summary>The name the game plays it by.</summary>
		public string Name = "";
		/// <summary>The name the artist gave it.</summary>
		public string ArtistName = "";
		/// <summary>The file or folder name it came from.</summary>
		public string File = "";
		/// <summary>The storyboard scene it is, or null.</summary>
		public string Scene;
		/// <summary>How many frames it plays.</summary>
		public int Frames;
		/// <summary>How many of them are different pictures.</summary>
		public int DistinctFrames;
		/// <summary>Frames per second it plays at (the unit's when its source doesn't say).</summary>
		public int Fps;
		/// <summary>Whether its name was an everyday one (idle, hurt) read as the game's.</summary>
		public bool Alias;
		/// <summary>Whether the game's unit views play it on their own.</summary>
		public bool Played;
		/// <summary>Whether what it plays as was chosen in the program (ArtAnimationRoles), not read from its name.</summary>
		public bool Chosen;
	}

	/// <summary>What importing a unit's art did: the animations found, the frame size, frame rate, feet (pivot) and filter written, the files written, and what it met as notes (codes the screens word through ArtWords).</summary>
	public sealed class ArtImportReport
	{
		/// <summary>The source read (a file or a folder).</summary>
		public string Source = "";
		/// <summary>The unit's name (its folder in the mod's assets/units).</summary>
		public string Unit = "";
		/// <summary>The unit's folder written into.</summary>
		public string Folder = "";
		/// <summary>The animations found, in the order the source gives them (the one used when two have one name).</summary>
		public readonly List<ArtAnimationInfo> Animations = new List<ArtAnimationInfo>();
		/// <summary>Every animation the art holds (those left out too), in the order read, with what each plays as (ArtAnimationRoles: chosen in the program, or its name's guess).</summary>
		public readonly List<ArtRolePlan> Plans = new List<ArtRolePlan>();
		/// <summary>Choices of what an animation plays as kept for animations the art no longer has by that name (renamed or taken out).</summary>
		public readonly List<ArtRoleGone> GoneRoles = new List<ArtRoleGone>();
		/// <summary>The standing frames whose feet are off the ground line as written (measured on the art, before a shadow is drawn under them: FlipbookGround), runs off alike together.</summary>
		public readonly List<FeetOff> FeetOff = new List<FeetOff>();
		/// <summary>Every frame's width as written (one size for the whole unit).</summary>
		public int FrameWidth;
		/// <summary>Every frame's height as written.</summary>
		public int FrameHeight;
		/// <summary>The frames' width as drawn (the crop box's), before any scaling.</summary>
		public int DrawnWidth;
		/// <summary>The frames' height as drawn, before any scaling.</summary>
		public int DrawnHeight;
		/// <summary>How much smaller than drawn the frames were written (1: as drawn).</summary>
		public double Scale = 1;
		/// <summary>The tallest a figure was let be, in pixels (0: as drawn).</summary>
		public int Detail;
		/// <summary>The pixels per unit flipbook.json gives the frames as written (scaled with them, so the character keeps its size).</summary>
		public double PixelsPerUnit = FlipbookWriter.DefaultPixelsPerUnit;
		/// <summary>The crop box every frame was cut to, with the canvases' bottom middle at 0,0.</summary>
		public ArtRect Box;
		/// <summary>The unit's frame rate (flipbook.json's fps).</summary>
		public int Fps;
		/// <summary>The feet across the frame, from its left (flipbook.json's pivot x).</summary>
		public float PivotX = 0.5f;
		/// <summary>The feet up the frame, from its bottom (flipbook.json's pivot y).</summary>
		public float PivotY;
		/// <summary>How the frames are drawn: "smooth" or "point" (sharp pixels).</summary>
		public string Filter = "smooth";
		/// <summary>Whether the art looks like pixel art (small, few colours: FlipbookWriter.LooksPixelArt), whatever its filter.</summary>
		public bool LooksPixelArt;
		/// <summary>Whether colour was bled into the clear pixels round the art (FlipbookChoices.CleanEdges).</summary>
		public bool CleanEdges;
		/// <summary>The art's own colours as the recolour lists them (ArtPalette: each colour of pixel art, ranges of painted art), the most covering first; empty before the art is read.</summary>
		public readonly List<ArtSwatch> Swatches = new List<ArtSwatch>();
		/// <summary>Whether the swatches are ranges of alike colours (painted art).</summary>
		public bool SwatchesGrouped;
		/// <summary>Whether the frames were written recoloured (ArtRecolour).</summary>
		public bool Recoloured;
		/// <summary>What the import met.</summary>
		public readonly ArtNotes Notes = new ArtNotes();
		/// <summary>The files written (files already holding the same bytes are not rewritten).</summary>
		public readonly List<string> Written = new List<string>();
		/// <summary>Files and folders taken out (frames past an animation's new end, animations whose source is gone).</summary>
		public readonly List<string> Removed = new List<string>();
		/// <summary>How many frame files were left as they were.</summary>
		public int Unchanged;
		/// <summary>Source files that couldn't be read this time (their last reading is used, when there was one).</summary>
		public readonly List<string> Unreadable = new List<string>();
		/// <summary>The animations read again this time (all on a first import).</summary>
		public readonly List<string> Reread = new List<string>();
		/// <summary>For a repaint of a game body: the game's parts drawn with the modder's pictures (the layers painted), in the rig's order.</summary>
		public readonly List<string> Repainted = new List<string>();
		/// <summary>Milliseconds spent reading and drawing the source.</summary>
		public double ReadMs;
		/// <summary>Milliseconds spent cropping, encoding and writing the flipbook.</summary>
		public double WriteMs;
		/// <summary>Whether anything was written to the unit's folder at all.</summary>
		public bool Wrote;

		/// <summary>Whether any note is an error (the game can't use the unit as it is).</summary>
		public bool HasErrors { get { return Notes.HasErrors; } }

		/// <summary>Whether the unit's files changed (the stage should load it again).</summary>
		public bool Changed { get { return Written.Count > 0 || Removed.Count > 0; } }

		/// <summary>The notes of one severity, in order.</summary>
		public List<ArtNote> Of(ArtSeverity severity)
		{
			List<ArtNote> list = new List<ArtNote>();
			foreach (ArtNote n in Notes.All)
				if (n.Severity == severity)
					list.Add(n);
			return list;
		}

		/// <summary>The animation of a game name the report lists, or null.</summary>
		public ArtAnimationInfo Animation(string name)
		{
			foreach (ArtAnimationInfo a in Animations)
				if (a.Name == name)
					return a;
			return null;
		}
	}
}
