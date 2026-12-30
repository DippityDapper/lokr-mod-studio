using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Keeps a layout group from being given less height than it asks for (its least height its preferred one), so a column short of room squeezes the pieces beside it that scroll rather than its buttons: a heading row whose buttons flow onto more lines in a long translation (B8-01: Taller parts drawn 10 units tall, its words over the line under it).</summary>
	public sealed class NoSqueeze : UIBehaviour, ILayoutElement
	{
		private LayoutGroup group;

		/// <summary>Keeps a piece's layout group whole in height; returns the keeper.</summary>
		public static NoSqueeze On(Component piece)
		{
			NoSqueeze keeper = piece.GetComponent<NoSqueeze>();
			return keeper != null ? keeper : piece.gameObject.AddComponent<NoSqueeze>();
		}

		private LayoutGroup Group => group != null ? group : group = GetComponent<LayoutGroup>();

		/// <summary>The group's preferred height, as it was worked out at its width now.</summary>
		public float minHeight => Group != null ? Group.preferredHeight : -1f;

		/// <summary>Left to the group.</summary>
		public float minWidth => -1f;

		/// <summary>Left to the group.</summary>
		public float preferredWidth => -1f;

		/// <summary>Left to the group.</summary>
		public float flexibleWidth => -1f;

		/// <summary>Left to the group.</summary>
		public float preferredHeight => -1f;

		/// <summary>Left to the group.</summary>
		public float flexibleHeight => -1f;

		/// <summary>Above the group's own, so its least height wins.</summary>
		public int layoutPriority => 2;

		/// <summary>Nothing to work out ahead.</summary>
		public void CalculateLayoutInputHorizontal()
		{
		}

		/// <summary>Nothing to work out ahead (the group works its height out first).</summary>
		public void CalculateLayoutInputVertical()
		{
		}
	}
}
