using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>How a piece of a flowing line joins the piece before it: with a word's gap or none, and whether the line may break before it.</summary>
	public sealed class FlowItem : MonoBehaviour
	{
		/// <summary>Whether a word's gap comes before it.</summary>
		public bool space = true;

		/// <summary>Whether the line may break before it (false keeps it with the piece before, as a comma after a word).</summary>
		public bool breakable = true;

		/// <summary>How far below the line's middle it sits, in canvas units (so a word's baseline meets the chips').</summary>
		public float drop;
	}
}
