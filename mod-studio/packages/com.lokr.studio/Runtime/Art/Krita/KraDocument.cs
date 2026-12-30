using System;
using System.Collections.Generic;

namespace Lokr.Studio.Art.Krita
{
	/// <summary>What a node in Krita's layer tree is, as far as the reader is concerned.</summary>
	public enum KraNodeKind
	{
		/// <summary>A paint layer (pixels, maybe animated).</summary>
		Paint,
		/// <summary>A group layer holding other layers.</summary>
		Group,
		/// <summary>A vector (shape) layer, stored as SVG: not drawn by the reader.</summary>
		Vector,
		/// <summary>A filter (adjustment) layer: not applied by the reader.</summary>
		Filter,
		/// <summary>A fill (generator) layer: not drawn by the reader.</summary>
		Fill,
		/// <summary>A clone layer showing another layer's pixels.</summary>
		Clone,
		/// <summary>A file layer showing an outside picture: not drawn by the reader.</summary>
		File,
		/// <summary>A selection mask: ignored.</summary>
		SelectionMask,
		/// <summary>A transparency mask on a layer.</summary>
		TransparencyMask,
		/// <summary>A filter, transform or colourise mask: not applied by the reader.</summary>
		OtherMask,
		/// <summary>A node type the reader doesn't know.</summary>
		Unknown
	}

	/// <summary>One keyframe of a raster layer: from Time on, the layer shows the pixels in Frame.</summary>
	public sealed class KraKeyframe
	{
		/// <summary>The frame number where it starts.</summary>
		public int Time;
		/// <summary>The pixel file's name under the document's layers folder.</summary>
		public string Frame;
		/// <summary>Extra offset of this keyframe's pixels, added to the layer's own.</summary>
		public int OffsetX;
		/// <summary>Extra offset of this keyframe's pixels, added to the layer's own.</summary>
		public int OffsetY;
	}

	/// <summary>A node in the layer tree, as maindoc.xml describes it.</summary>
	public sealed class KraNode
	{
		/// <summary>Its name in Krita's layer list.</summary>
		public string Name = "";
		/// <summary>The nodetype attribute as written (paintlayer, grouplayer, ...).</summary>
		public string NodeType = "";
		/// <summary>What it is.</summary>
		public KraNodeKind Kind;
		/// <summary>Its pixel file's name under the layers folder (also the base of its other files).</summary>
		public string FileName = "";
		/// <summary>Its unique id.</summary>
		public string Uuid = "";
		/// <summary>The blend mode id (normal, multiply, ...).</summary>
		public string CompositeOp = "normal";
		/// <summary>Its colour space name (RGBA, RGBA16, ...), or empty to use the document's.</summary>
		public string ColorSpace = "";
		/// <summary>Horizontal offset of its pixels.</summary>
		public int X;
		/// <summary>Vertical offset of its pixels.</summary>
		public int Y;
		/// <summary>Whether its eye is on.</summary>
		public bool Visible = true;
		/// <summary>Opacity 0 to 255.</summary>
		public int Opacity = 255;
		/// <summary>A group in pass-through mode (its children blend straight into what is below it).</summary>
		public bool PassThrough;
		/// <summary>For a clone layer, the uuid of the layer it shows.</summary>
		public string CloneFromUuid = "";
		/// <summary>For a clone layer, the name of the layer it shows.</summary>
		public string CloneFrom = "";
		/// <summary>The keyframes file named by maindoc.xml, or empty when the node isn't animated.</summary>
		public string KeyframesFile = "";
		/// <summary>The raster keyframes in time order (empty when the layer isn't animated).</summary>
		public readonly List<KraKeyframe> Keyframes = new List<KraKeyframe>();
		/// <summary>Names of keyframe channels other than the pixels (opacity, transform, ...).</summary>
		public readonly List<string> OtherChannels = new List<string>();
		/// <summary>The node it is in (null for the root).</summary>
		public KraNode Parent;
		/// <summary>Its child layers, bottom first (the order they're drawn in).</summary>
		public readonly List<KraNode> Children = new List<KraNode>();
		/// <summary>Its masks.</summary>
		public readonly List<KraNode> Masks = new List<KraNode>();

		/// <summary>True when its pixels change over time.</summary>
		public bool IsAnimated { get { return Keyframes.Count > 0; } }

		/// <summary>The keyframe showing at a frame: the last at or before it, or null before the first (Krita draws nothing there).</summary>
		public KraKeyframe KeyframeAt(int time)
		{
			KraKeyframe best = null;
			foreach (KraKeyframe k in Keyframes)
				if (k.Time <= time)
					best = k;
			return best;
		}

		/// <summary>Its path in the layer tree, for messages ("Body / Arm").</summary>
		public string Path
		{
			get
			{
				if (Parent == null || Parent.Parent == null)
					return Name;
				return Parent.Path + " / " + Name;
			}
		}

		/// <summary>Every node under it, depth first, bottom first.</summary>
		public IEnumerable<KraNode> Descendants()
		{
			foreach (KraNode c in Children)
			{
				yield return c;
				foreach (KraNode m in c.Masks)
					yield return m;
				foreach (KraNode d in c.Descendants())
					yield return d;
			}
		}

		/// <summary>True when it and every group above it are visible.</summary>
		public bool ShownInTree
		{
			get
			{
				for (KraNode n = this; n != null && n.Parent != null; n = n.Parent)
					if (!n.Visible)
						return false;
				return true;
			}
		}
	}

	/// <summary>A storyboard scene: a named run of frames.</summary>
	public sealed class KraScene
	{
		/// <summary>Its name as typed in the storyboard docker.</summary>
		public string Name = "";
		/// <summary>Its first frame.</summary>
		public int Start;
		/// <summary>How many frames it lasts.</summary>
		public int Length;
	}

	/// <summary>What a .kra file holds, read from maindoc.xml and its animation and keyframe files.</summary>
	public sealed class KraDocument
	{
		/// <summary>The Krita version that saved it.</summary>
		public string KritaVersion = "";
		/// <summary>The syntax version of maindoc.xml.</summary>
		public string SyntaxVersion = "";
		/// <summary>The image's name (also the folder its layers are stored in).</summary>
		public string ImageName = "";
		/// <summary>Canvas width in pixels.</summary>
		public int Width;
		/// <summary>Canvas height in pixels.</summary>
		public int Height;
		/// <summary>The image colour space name (RGBA, RGBA16, GRAYA, ...).</summary>
		public string ColorSpace = "RGBA";
		/// <summary>The colour profile's file name.</summary>
		public string Profile = "";
		/// <summary>Frames per second of the animation.</summary>
		public int FramesPerSecond = 24;
		/// <summary>First frame of the animation's range.</summary>
		public int RangeStart;
		/// <summary>Last frame of the animation's range (inclusive).</summary>
		public int RangeEnd;
		/// <summary>The frame Krita showed when the file was saved (mergedimage.png is that frame).</summary>
		public int CurrentTime;
		/// <summary>The projection's background colour as RGBA8 (transparent unless the canvas was made with a colour background).</summary>
		public byte[] Background = new byte[4];
		/// <summary>The layer tree's root (not itself a layer).</summary>
		public readonly KraNode Root = new KraNode { Name = "", Kind = KraNodeKind.Group, NodeType = "root" };
		/// <summary>Storyboard scenes, when the file has any.</summary>
		public readonly List<KraScene> Scenes = new List<KraScene>();
		/// <summary>What reading the file found (each about its layer), as codes.</summary>
		public readonly ArtNotes Notes = new ArtNotes();

		/// <summary>Number of frames in the animation's range.</summary>
		public int FrameCount { get { return Math.Max(1, RangeEnd - RangeStart + 1); } }

		/// <summary>True when any layer has keyframes.</summary>
		public bool IsAnimated
		{
			get
			{
				foreach (KraNode n in Root.Descendants())
					if (n.IsAnimated)
						return true;
				return false;
			}
		}

		/// <summary>Every node in the tree, depth first.</summary>
		public IEnumerable<KraNode> AllNodes() { return Root.Descendants(); }

		/// <summary>Finds a node by uuid, or null.</summary>
		public KraNode FindByUuid(string uuid)
		{
			foreach (KraNode n in Root.Descendants())
				if (n.Uuid == uuid)
					return n;
			return null;
		}

		/// <summary>Finds a node by name, or null.</summary>
		public KraNode FindByName(string name)
		{
			foreach (KraNode n in Root.Descendants())
				if (n.Name == name)
					return n;
			return null;
		}
	}
}
