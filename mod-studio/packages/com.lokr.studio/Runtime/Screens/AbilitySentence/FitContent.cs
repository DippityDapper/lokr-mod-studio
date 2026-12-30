using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Asks a scrolling list's column for the height its content wants, and lets it be squeezed down to a least height (it scrolls then), so a block that grows with long translations gives room back instead of pushing what's below it off the screen.</summary>
	public sealed class FitContent : UIBehaviour, ILayoutElement
	{
		/// <summary>The list's content, whose height it asks for.</summary>
		public RectTransform content;

		/// <summary>The least height it is squeezed to, in canvas units.</summary>
		public float least = 110f;

		private float Wanted => content != null ? LayoutUtility.GetPreferredHeight(content) : -1f;

		/// <summary>The smallest width: left to others.</summary>
		public float minWidth => -1f;

		/// <summary>The preferred width: left to others.</summary>
		public float preferredWidth => -1f;

		/// <summary>The flexible width: left to others.</summary>
		public float flexibleWidth => -1f;

		/// <summary>The smallest height: the least height, or less when the content wants less.</summary>
		public float minHeight => Mathf.Min(least, Mathf.Max(0f, Wanted));

		/// <summary>The preferred height: what the content wants.</summary>
		public float preferredHeight => Wanted;

		/// <summary>The flexible height: none.</summary>
		public float flexibleHeight => 0f;

		/// <summary>Above the list's own.</summary>
		public int layoutPriority => 2;

		/// <summary>Nothing to work out: the content has worked its size out first.</summary>
		public void CalculateLayoutInputHorizontal()
		{
		}

		/// <summary>Nothing to work out: the content has worked its size out first.</summary>
		public void CalculateLayoutInputVertical()
		{
		}
	}
}
