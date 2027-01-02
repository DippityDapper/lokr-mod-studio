using System;
using UnityEngine;

namespace Ironhide.Legends.View.Scenery
{
	/// <summary>A picture as a scenery piece draws it: its frames (one for a still picture), bottom middle pivot, and its frame rate.</summary>
	[Serializable]
	public sealed class PiecePicture
	{
		/// <summary>Its name: a state's, or the picture's own for a picture played once.</summary>
		public string name;

		/// <summary>Its frames in order.</summary>
		public Sprite[] frames = new Sprite[0];

		/// <summary>Frames a second.</summary>
		public float fps = 12f;

		/// <summary>Whether it has more than one frame.</summary>
		public bool Animated => frames != null && frames.Length > 1;

		/// <summary>How long its frames take once through, in seconds (0 for a still picture).</summary>
		public float Duration => Animated && fps > 0f ? frames.Length / fps : 0f;

		/// <summary>The same frames under another name.</summary>
		public PiecePicture Named(string other)
		{
			return new PiecePicture { name = other, frames = frames, fps = fps };
		}
	}
}
