using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The program's canvases' raycaster: uGUI's, leaving out what lies under a shown overlay's block (OverlayBlock), so a press on a dialog or a popover never reaches the page behind it, even before the canvas has drawn the overlay.</summary>
	public sealed class StudioRaycaster : GraphicRaycaster
	{
		/// <summary>uGUI's hits at the pointer, without those under a shown overlay.</summary>
		public override void Raycast(PointerEventData eventData, List<RaycastResult> hits)
		{
			int from = hits.Count;
			base.Raycast(eventData, hits);
			for (int i = hits.Count - 1; i >= from; i--)
			{
				if (hits[i].gameObject != null && OverlayBlock.Covered(hits[i].gameObject.transform, eventData.position))
				{
					hits.RemoveAt(i);
				}
			}
		}
	}
}
