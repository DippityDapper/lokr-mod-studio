using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>The flow view's own canvas (uGUI, no editor-only views): a window onto its lanes, panned by dragging (on the background or a block: a drag never clicks) or with the mouse wheel (Shift: sideways), zoomed with Ctrl and the wheel (about the pointer) or by the view's buttons; it shows a lane or block asked for, and keeps where it is panned and its zoom in the view's state (FlowState) across layouts.</summary>
	public sealed class FlowCanvas : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
	{
		/// <summary>The room kept round the lanes, in canvas units.</summary>
		public const float Margin = 16f;

		/// <summary>The smallest zoom.</summary>
		public const float Least = 0.4f;

		/// <summary>The largest zoom.</summary>
		public const float Most = 1.6f;

		/// <summary>How far a wheel click pans, in canvas units.</summary>
		public const float WheelStep = 60f;

		/// <summary>The lanes (anchored at the window's top left).</summary>
		public RectTransform Content;

		/// <summary>The state its pan and zoom are kept in.</summary>
		public FlowState State;

		/// <summary>Called after the zoom changes.</summary>
		public Action Zoomed;

		private RectTransform Window => (RectTransform)transform;

		/// <summary>Whether a drag is panning now.</summary>
		public bool Dragging { get; private set; }

		/// <summary>Puts the lanes where the state says (after a layout).</summary>
		public void Restore()
		{
			if (Content == null || State == null)
			{
				return;
			}
			Content.localScale = new Vector3(State.Zoom, State.Zoom, 1f);
			Content.anchoredPosition = State.Pan;
			Clamp();
		}

		/// <summary>Starts panning.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			Dragging = eventData.button == PointerEventData.InputButton.Left || eventData.button == PointerEventData.InputButton.Middle;
		}

		/// <summary>Pans with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			if (Dragging)
			{
				Move(eventData.delta / Scale());
			}
		}

		/// <summary>Stops panning.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Dragging = false;
		}

		/// <summary>The wheel pans up and down (Shift: sideways); with Ctrl it zooms about the pointer.</summary>
		public void OnScroll(PointerEventData eventData)
		{
			float wheel = eventData.scrollDelta.y;
			if (Mathf.Approximately(wheel, 0f) && Mathf.Approximately(eventData.scrollDelta.x, 0f))
			{
				return;
			}
			bool control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
			bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
			if (control)
			{
				ZoomAt(State.Zoom * (wheel > 0f ? 1.1f : 1f / 1.1f), eventData.position, eventData.pressEventCamera ?? eventData.enterEventCamera);
				return;
			}
			if (shift)
			{
				Move(new Vector2(wheel * WheelStep, 0f));
				return;
			}
			Move(new Vector2(-eventData.scrollDelta.x * WheelStep, -wheel * WheelStep));
		}

		/// <summary>Pans the lanes by an amount in canvas units (kept within reach).</summary>
		public void Move(Vector2 by)
		{
			if (Content == null)
			{
				return;
			}
			Content.anchoredPosition += by;
			Clamp();
		}

		/// <summary>Zooms to a value (within Least and Most) about the window's top left.</summary>
		public void ZoomTo(float zoom)
		{
			ZoomAbout(zoom, new Vector2(Window.rect.xMin, Window.rect.yMax));
		}

		/// <summary>Zooms to a value about a screen point (the pointer).</summary>
		public void ZoomAt(float zoom, Vector2 screen, Camera camera)
		{
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Window, screen, camera, out Vector2 local))
			{
				local = new Vector2(Window.rect.xMin, Window.rect.yMax);
			}
			ZoomAbout(zoom, local);
		}

		/// <summary>Zooms so every lane fits the window (never larger than as laid out), panned to their top left.</summary>
		public void Fit()
		{
			if (Content == null)
			{
				return;
			}
			Vector2 size = Content.rect.size;
			Vector2 room = Window.rect.size - new Vector2(2f * Margin, 2f * Margin);
			float zoom = size.x <= 0f || size.y <= 0f ? 1f : Mathf.Min(1f, room.x / size.x, room.y / size.y);
			State.Zoom = Mathf.Clamp(zoom, Least, Most);
			Content.localScale = new Vector3(State.Zoom, State.Zoom, 1f);
			Content.anchoredPosition = new Vector2(Margin, -Margin);
			Clamp();
			Zoomed?.Invoke();
		}

		/// <summary>Pans just enough to show a piece of the lanes (a lane's hat, a block), its top left kept in the window when it is bigger than it, with room above it (in canvas units) when it has to pan.</summary>
		public void Show(RectTransform piece, float above = 2f * Margin)
		{
			if (Content == null || piece == null)
			{
				return;
			}
			Vector3[] corners = new Vector3[4];
			piece.GetWorldCorners(corners);
			Vector2 topLeft = Window.InverseTransformPoint(corners[1]);
			Vector2 bottomRight = Window.InverseTransformPoint(corners[3]);
			Rect room = Window.rect;
			Vector2 by = Vector2.zero;
			if (topLeft.x < room.xMin + Margin || bottomRight.x > room.xMax - Margin)
			{
				by.x = room.xMin + 2f * Margin - topLeft.x;
			}
			if (topLeft.y > room.yMax - Margin || bottomRight.y < room.yMin + Margin)
			{
				by.y = room.yMax - above - topLeft.y;
			}
			Move(by);
		}

		/// <summary>Zooms about a point of the window, keeping what is under it there.</summary>
		private void ZoomAbout(float zoom, Vector2 local)
		{
			if (Content == null || State == null)
			{
				return;
			}
			float was = Mathf.Max(0.01f, State.Zoom);
			float now = Mathf.Clamp(zoom, Least, Most);
			Vector2 anchor = new Vector2(Window.rect.xMin, Window.rect.yMax);
			Vector2 under = (local - anchor - Content.anchoredPosition) / was;
			State.Zoom = now;
			Content.localScale = new Vector3(now, now, 1f);
			Content.anchoredPosition = local - anchor - under * now;
			Clamp();
			Zoomed?.Invoke();
		}

		/// <summary>Keeps some of the lanes in the window (never panned past their ends), and the state told.</summary>
		private void Clamp()
		{
			if (Content == null)
			{
				return;
			}
			float zoom = State != null ? State.Zoom : 1f;
			Vector2 size = Content.rect.size * zoom;
			Vector2 room = Window.rect.size;
			Vector2 at = Content.anchoredPosition;
			at.x = Mathf.Clamp(at.x, Mathf.Min(Margin, room.x - size.x - Margin), Margin);
			at.y = Mathf.Clamp(at.y, -Margin, Mathf.Max(-Margin, size.y - room.y + Margin));
			Content.anchoredPosition = at;
			if (State != null)
			{
				State.Pan = at;
			}
		}

		/// <summary>Canvas units per screen pixel's inverse (the canvas's scale), for a drag's movement.</summary>
		private float Scale()
		{
			float scale = Window.lossyScale.x;
			return scale <= 0f ? 1f : scale;
		}
	}
}
