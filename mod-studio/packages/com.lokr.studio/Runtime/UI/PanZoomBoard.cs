using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A board of our own canvas the atlas and map screens draw on: what it shows laid out in its own units round their origin in Content (scaled by the zoom, moved by panning), dragging the background pans, the wheel zooms about the pointer, Fit shows a box whole; with the helpers both boards draw with (layers, lines as bars).</summary>
	public abstract class PanZoomBoard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler, IPointerClickHandler
	{
		/// <summary>The room Fit leaves round the box, in screen units.</summary>
		public const float Margin = 24f;

		/// <summary>How thick lines are drawn, in screen units.</summary>
		public const float Line = 3f;

		/// <summary>What the board shows, scaled by the zoom and moved by panning (its middle the origin of the board's units).</summary>
		public RectTransform Content;

		/// <summary>A click on the board's background (not a drag).</summary>
		public Action BackgroundClicked;

		/// <summary>The zoom now.</summary>
		protected float zoom = 0.4f;

		private bool panning;

		/// <summary>The zoom now.</summary>
		public float Zoom => zoom;

		/// <summary>The smallest zoom.</summary>
		protected virtual float LeastZoom => 0.05f;

		/// <summary>The largest zoom.</summary>
		protected virtual float MostZoom => 1.5f;

		/// <summary>The board's canvas units for one of its own.</summary>
		protected abstract float PerUnit { get; }

		/// <summary>The window the board shows through.</summary>
		protected RectTransform Window => (RectTransform)transform;

		/// <summary>Zooms and pans so a box (in the board's units) shows whole in the window.</summary>
		public void FitBox(Rect shown)
		{
			Rect room = Window.rect;
			Vector2 size = shown.size * PerUnit;
			float fit = size.x <= 0f || size.y <= 0f ? 1f : Mathf.Min((room.width - 2f * Margin) / size.x, (room.height - 2f * Margin) / size.y);
			SetZoom(Mathf.Clamp(fit, LeastZoom, MostZoom));
			Content.anchoredPosition = -shown.center * PerUnit * zoom;
		}

		/// <summary>The place (in the board's units) under a screen point.</summary>
		public Vector2 BoardPoint(Vector2 screen, Camera camera)
		{
			RectTransformUtility.ScreenPointToLocalPointInRectangle(Content, screen, camera, out Vector2 local);
			return local / PerUnit;
		}

		/// <summary>The place (in the board's units) at the window's middle.</summary>
		public Vector2 Middle()
		{
			return -Content.anchoredPosition / Mathf.Max(0.0001f, zoom) / PerUnit;
		}

		/// <summary>Starts panning.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			panning = eventData.button == PointerEventData.InputButton.Left || eventData.button == PointerEventData.InputButton.Middle || eventData.button == PointerEventData.InputButton.Right;
		}

		/// <summary>Pans with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			if (panning)
			{
				float scale = Window.lossyScale.x <= 0f ? 1f : Window.lossyScale.x;
				Content.anchoredPosition += eventData.delta / scale;
			}
		}

		/// <summary>Stops panning.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			panning = false;
		}

		/// <summary>The wheel zooms about the pointer.</summary>
		public void OnScroll(PointerEventData eventData)
		{
			float wheel = eventData.scrollDelta.y;
			if (Mathf.Approximately(wheel, 0f))
			{
				return;
			}
			ZoomAt(zoom * (wheel > 0f ? 1.15f : 1f / 1.15f), eventData.position, eventData.enterEventCamera);
		}

		/// <summary>A click on the board's background (not a drag).</summary>
		public virtual void OnPointerClick(PointerEventData eventData)
		{
			if (!eventData.dragging)
			{
				BackgroundClicked?.Invoke();
			}
		}

		/// <summary>Zooms to a value about a screen point, keeping what is under it there.</summary>
		public void ZoomAt(float to, Vector2 screen, Camera camera)
		{
			float now = Mathf.Clamp(to, LeastZoom, MostZoom);
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Window, screen, camera, out Vector2 local))
			{
				local = Vector2.zero;
			}
			Vector2 under = (local - Content.anchoredPosition) / zoom;
			SetZoom(now);
			Content.anchoredPosition = local - under * now;
		}

		/// <summary>Zooms by a step about the window's middle (the screens' + and − buttons).</summary>
		public void ZoomBy(float factor)
		{
			float now = Mathf.Clamp(zoom * factor, LeastZoom, MostZoom);
			Vector2 under = -Content.anchoredPosition / zoom;
			SetZoom(now);
			Content.anchoredPosition = -under * now;
		}

		/// <summary>Sets the zoom (Content scaled) and lets the board redraw what keeps its size on screen.</summary>
		protected void SetZoom(float value)
		{
			zoom = value;
			Content.localScale = new Vector3(zoom, zoom, 1f);
			Zoomed();
		}

		/// <summary>Called after the zoom changed, to redraw lines and handles that keep their size on screen.</summary>
		protected virtual void Zoomed()
		{
		}

		/// <summary>A layer of the board: an empty node at Content's middle, drawn over the layers made before it.</summary>
		public static RectTransform Layer(RectTransform parent, string name)
		{
			RectTransform layer = Ui.Node(name, parent);
			layer.anchorMin = layer.anchorMax = layer.pivot = new Vector2(0.5f, 0.5f);
			layer.sizeDelta = Vector2.zero;
			return layer;
		}

		/// <summary>A line from one place to another (in canvas units) as a bar of a thickness and colour, catching no clicks.</summary>
		public static Image Bar(RectTransform parent, Vector2 from, Vector2 to, float thick, Color color, string name)
		{
			Image bar = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			bar.rectTransform.SetParent(parent, false);
			bar.raycastTarget = false;
			Place(bar, from, to, thick, color);
			return bar;
		}

		/// <summary>Moves a bar to run from one place to another.</summary>
		public static void Place(Image bar, Vector2 from, Vector2 to, float thick, Color color)
		{
			RectTransform rect = bar.rectTransform;
			bar.color = color;
			Vector2 way = to - from;
			rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
			rect.pivot = new Vector2(0f, 0.5f);
			rect.sizeDelta = new Vector2(way.magnitude + thick, thick);
			rect.anchoredPosition = from - way.normalized * thick / 2f;
			rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
		}

		/// <summary>Takes everything off a layer.</summary>
		public static void Clear(RectTransform layer)
		{
			for (int i = layer.childCount - 1; i >= 0; i--)
			{
				GameObject child = layer.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(child);
				}
				else
				{
					DestroyImmediate(child);
				}
			}
		}
	}
}
