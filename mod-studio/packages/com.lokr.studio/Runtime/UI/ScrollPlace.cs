using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Puts a scrolling list back where it was scrolled to before its page or dialog was laid out again (a pick that lays the screen out anew, Settings after a language or a UI size is picked): its content's offset from its top, in canvas units (so the lines above keep their places however long the list is now), set at once and on each of its first Frames frames while the layout settles (within the list's room once it is laid out; no longer once something else scrolled it, as the wheel or a tutorial's step revealing a part), a line given to Show brought into sight from there as little as it takes; from then on handed to Scrolled whenever the list is scrolled, and once more as the list is put away (StudioApp.Show hides the old page before it lays the new one out; outside Play mode too, as tests lay pages out), so the page laid out again finds it (KeptScrolls).</summary>
	[ExecuteAlways]
	public sealed class ScrollPlace : MonoBehaviour
	{
		/// <summary>How many frames the place is set again while the layout settles.</summary>
		public const int Frames = 4;

		private ScrollRect list;

		private float offset;

		private int left = Frames;

		private Action<float> scrolled;

		private RectTransform show;

		private float placed = float.NaN;

		/// <summary>Puts a list at an offset from its top (canvas units) now and while it settles, a line of it (show, when given; the canvases laid out first when the list isn't yet) brought into sight from there, then tells scrolled where it is each time it is scrolled and as it is put away; returns the keeper.</summary>
		public static ScrollPlace Keep(ScrollRect list, float offset, Action<float> scrolled, RectTransform show = null)
		{
			if (list == null || list.content == null)
			{
				return null;
			}
			ScrollPlace place = list.gameObject.AddComponent<ScrollPlace>();
			place.list = list;
			place.offset = Mathf.Max(0f, offset);
			place.scrolled = scrolled;
			place.show = show;
			if (show != null && Room(list) < 0f)
			{
				Canvas.ForceUpdateCanvases();
			}
			place.Put();
			return place;
		}

		/// <summary>The list's offset from its top now, in canvas units.</summary>
		public float Offset => list != null && list.content != null ? list.content.anchoredPosition.y : offset;

		/// <summary>Brings a line of the list into sight from where the list is (as little as it takes), now and while the layout settles; whether the list was laid out to tell.</summary>
		public bool Show(RectTransform line)
		{
			if (list == null || list.content == null || line == null)
			{
				return true;
			}
			if (Room(list) < 0f)
			{
				return false;
			}
			if (left == 0)
			{
				offset = list.content.anchoredPosition.y;
				left = 1;
			}
			show = line;
			Put();
			return true;
		}

		/// <summary>Stops following the list: nothing more goes to Scrolled (its place is forgotten).</summary>
		public void Drop()
		{
			scrolled = null;
		}

		/// <summary>The offset from a list's top that brings a line of it into sight from the offset at (as little as it takes: its top at the view's top when it was above, its bottom at the view's bottom when it was below), within the list's room; at itself while the list or the line isn't laid out.</summary>
		public static float InSight(ScrollRect list, RectTransform line, float at)
		{
			float room = list == null || list.content == null ? -1f : Room(list);
			if (room < 0f || line == null || line.rect.height <= 0f || !line.IsChildOf(list.content))
			{
				return at;
			}
			float view = View(list).rect.height;
			Vector3[] corners = new Vector3[4];
			line.GetWorldCorners(corners);
			float top = list.content.rect.yMax - list.content.InverseTransformPoint(corners[1]).y;
			float bottom = list.content.rect.yMax - list.content.InverseTransformPoint(corners[0]).y;
			if (top < at)
			{
				at = top;
			}
			else if (bottom > at + view)
			{
				at = bottom - view;
			}
			return Mathf.Clamp(at, 0f, room);
		}

		/// <summary>The part of a list its lines are seen through.</summary>
		private static RectTransform View(ScrollRect list)
		{
			return list.viewport != null ? list.viewport : (RectTransform)list.transform;
		}

		/// <summary>How far a list scrolls (its content's height past its view's), or -1 while it isn't laid out.</summary>
		private static float Room(ScrollRect list)
		{
			float content = list.content.rect.height;
			float view = View(list).rect.height;
			if (content <= 0f || view <= 0f)
			{
				return -1f;
			}
			return Mathf.Max(0f, content - view);
		}

		private void Put()
		{
			float at = show != null ? InSight(list, show, offset) : offset;
			float room = Room(list);
			if (room >= 0f)
			{
				at = Mathf.Min(at, room);
			}
			Vector2 now = list.content.anchoredPosition;
			list.content.anchoredPosition = new Vector2(now.x, at);
			list.velocity = Vector2.zero;
			placed = room >= 0f ? at : float.NaN;
		}

		/// <summary>Whether the list was scrolled by something else since it was last put, laid out (the wheel, the scroll bar, a tutorial's step revealing a part): then it is left where that put it.</summary>
		private bool MovedSince()
		{
			return !float.IsNaN(placed) && Mathf.Abs(list.content.anchoredPosition.y - placed) > 0.5f;
		}

		private void LateUpdate()
		{
			if (list == null || list.content == null || !Application.isPlaying)
			{
				return;
			}
			if (left > 0 && MovedSince())
			{
				left = 0;
				show = null;
			}
			if (left > 0)
			{
				left--;
				Put();
				if (left == 0)
				{
					show = null;
				}
				return;
			}
			float now = list.content.anchoredPosition.y;
			if (!Mathf.Approximately(now, offset))
			{
				offset = now;
				scrolled?.Invoke(now);
			}
		}

		/// <summary>The list is put away (its page laid out again, or folded): where it is now goes to Scrolled.</summary>
		private void OnDisable()
		{
			if (list == null || list.content == null)
			{
				return;
			}
			offset = list.content.anchoredPosition.y;
			scrolled?.Invoke(offset);
		}
	}
}
