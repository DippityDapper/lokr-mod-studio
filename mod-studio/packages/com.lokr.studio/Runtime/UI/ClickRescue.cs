using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>Makes a click on a theme button count when uGUI drops it: the screen was built again between the press and the release (a step ticking, a field's edit ending, a status line redrawn), so the button pressed is gone and its twin (the same name and words, in the same place) is under the pointer, or the press met nothing clickable (a card still moving, an overlay not drawn yet) and the release is on a button. It only acts on a press the event system took (its window in front: in the background Unity doesn't follow the pointer, so the press's place is old; FocusClick gives such clicks back), when no theme button was clicked since the press (also one clicked in the press's own frame before it saw the press: the game's event system runs at the same early order, so a press and release falling in one slow frame may be clicked before it looks), when no overlay was shown or hidden since the press (OverlayBlock.Generation), and when the pointer moved less than the drag threshold; it logs each click it gives (STUDIO_CLICK). It runs before the event system each frame where it can, to see the press as the event system does.</summary>
	[DefaultExecutionOrder(-2000)]
	public sealed class ClickRescue : MonoBehaviour
	{
		private static int clickedFrame = -1;

		private bool pressing;

		private int pressedFrame;

		private int pressedOverlays;

		private Vector2 pressedAt;

		private ThemedButton pressed;

		private bool pressedOther;

		private string pressedName;

		private string pressedWords;

		private readonly List<RaycastResult> hits = new List<RaycastResult>();

		/// <summary>A theme button was clicked (ThemedButton tells), so the press of this frame or an earlier one needs no help.</summary>
		public static void Clicked()
		{
			clickedFrame = Time.frameCount;
		}

		/// <summary>Whether a press may be helped at its release: no theme button was clicked since its frame, and no overlay was shown or hidden since.</summary>
		public static bool Unanswered(int pressedFrame, int clickedFrame, int pressedOverlays, int overlaysNow)
		{
			return clickedFrame < pressedFrame && pressedOverlays == overlaysNow;
		}

		/// <summary>Whether the button found at a release should be clicked for a press that got no click: the one pressed, a twin of a pressed one that is gone, or any when the press met nothing clickable.</summary>
		public static bool Twin(ThemedButton released, ThemedButton pressed, bool pressedOther, string pressedName, string pressedWords)
		{
			if (released == null || !released.gameObject.activeInHierarchy || !released.IsInteractable())
			{
				return false;
			}
			if (pressed != null && pressed.gameObject.activeInHierarchy)
			{
				return released == pressed;
			}
			if (pressedName != null)
			{
				return released.name == pressedName && (released.label != null ? released.label.text : null) == pressedWords;
			}
			return !pressedOther;
		}

		private void Update()
		{
			if (!Input.GetMouseButtonDown(0))
			{
				return;
			}
			pressedFrame = Time.frameCount;
			pressedOverlays = OverlayBlock.Generation;
			pressedAt = StudioInput.Pointer();
			EventSystem events = EventSystem.current;
			pressing = clickedFrame < pressedFrame && events != null && events.isFocused;
			if (!pressing)
			{
				return;
			}
			GameObject handler = Under(pressedAt);
			pressed = handler != null ? handler.GetComponent<ThemedButton>() : null;
			pressedOther = handler != null && pressed == null;
			pressedName = pressed != null ? pressed.name : null;
			pressedWords = pressed != null && pressed.label != null ? pressed.label.text : null;
		}

		private void LateUpdate()
		{
			if (!pressing || !Input.GetMouseButtonUp(0))
			{
				return;
			}
			pressing = false;
			Vector2 releasedAt = StudioInput.Pointer();
			EventSystem events = EventSystem.current;
			if (!Unanswered(pressedFrame, clickedFrame, pressedOverlays, OverlayBlock.Generation) || events == null || (releasedAt - pressedAt).magnitude > events.pixelDragThreshold)
			{
				return;
			}
			GameObject handler = Under(releasedAt);
			ThemedButton released = handler != null ? handler.GetComponent<ThemedButton>() : null;
			if (!Twin(released, pressed, pressedOther, pressedName, pressedWords))
			{
				return;
			}
			Debug.Log("STUDIO_CLICK gave a dropped click to \"" + (released.label != null ? released.label.text : released.name) + "\" (" + (pressed != null && released == pressed ? "pressed and released on it" : pressedName != null ? "built again since the press" : "the press met nothing clickable") + ")");
			StudioFrames.Wake();
			released.onClick.Invoke();
		}

		/// <summary>The object that takes a press or click at a screen point (as the event system finds it), or null.</summary>
		private GameObject Under(Vector2 point)
		{
			EventSystem events = EventSystem.current;
			if (events == null)
			{
				return null;
			}
			hits.Clear();
			events.RaycastAll(new PointerEventData(events) { position = point }, hits);
			foreach (RaycastResult hit in hits)
			{
				if (hit.gameObject == null)
				{
					continue;
				}
				GameObject handler = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit.gameObject) ?? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject);
				return handler;
			}
			return null;
		}
	}
}
