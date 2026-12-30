using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Keeps a list's lines clear of its scroll bar as its content grows or shrinks after the list was laid out (a feed's lines added one by one): uGUI's ScrollRect makes room for its bar only when it is laid out itself, so lines added later ran under the bar; a change of the content's size has the list laid out again on the next frame.</summary>
	public sealed class ListViewportFit : UIBehaviour
	{
		private ScrollRect scroll;

		private bool stale;

		/// <summary>Watches a list's content (once per list).</summary>
		public static void Watch(ScrollRect list)
		{
			if (list == null || list.content == null || list.content.GetComponent<ListViewportFit>() != null)
			{
				return;
			}
			list.content.gameObject.AddComponent<ListViewportFit>().scroll = list;
		}

		/// <summary>The content's size changed (during a layout pass, when nothing may be marked): the list is laid out again on the next frame.</summary>
		protected override void OnRectTransformDimensionsChange()
		{
			stale = true;
		}

		private void LateUpdate()
		{
			if (!stale || scroll == null)
			{
				return;
			}
			stale = false;
			LayoutRebuilder.MarkLayoutForRebuild((RectTransform)scroll.transform);
		}
	}
}
