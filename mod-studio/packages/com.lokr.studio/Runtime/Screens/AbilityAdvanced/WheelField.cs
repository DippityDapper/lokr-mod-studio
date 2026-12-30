using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The program's text field (StudioTextField) inside a scrolling panel, that leaves the mouse wheel to the panel unless it is being typed in and holds more lines than it shows, so the wheel scrolls the panel over a field too (a plain field of many lines keeps the wheel even when it has nothing to scroll).</summary>
	public sealed class WheelField : StudioTextField
	{
		/// <summary>Scrolls its own lines while typed in and too long to show, else the scrolling panel it is in.</summary>
		public override void OnScroll(PointerEventData eventData)
		{
			if (isFocused && textComponent != null && textViewport != null && textComponent.preferredHeight > textViewport.rect.height + 1f)
			{
				base.OnScroll(eventData);
				return;
			}
			ScrollRect outer = transform.parent != null ? transform.parent.GetComponentInParent<ScrollRect>() : null;
			if (outer != null)
			{
				outer.OnScroll(eventData);
			}
		}
	}
}
