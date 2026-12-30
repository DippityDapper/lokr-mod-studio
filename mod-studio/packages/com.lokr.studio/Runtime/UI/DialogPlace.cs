using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Keeps a dialog (centred in the window) clear of the window's bar and the game link's strip under it: as it is laid out, it moves down just enough that its top stays under the strip, never so far that its bottom passes the window's; a dialog too tall for the room under the strip has its lists give up height (Fit) so it fits there; one that places itself (anchored elsewhere than the middle) is left where it is.</summary>
	public sealed class DialogPlace : MonoBehaviour
	{
		/// <summary>How far below the window's top the dialog's top stays (the bar and the strip), in canvas units.</summary>
		public float Top = StudioApp.BarHeight + LinkBar.StripHeight + Margin;

		/// <summary>The room kept between the dialog and the strip or the window's bottom, in canvas units.</summary>
		public const float Margin = 8f;

		/// <summary>The least height a list keeps when it gives height up for its dialog to fit, in canvas units.</summary>
		public const float LeastList = 150f;

		private readonly Dictionary<LayoutElement, (float wanted, float given)> lists = new Dictionary<LayoutElement, (float wanted, float given)>();

		private float wantedWidth = -1f;

		private float givenWidth = -1f;

		/// <summary>Whether it only keeps the dialog clear of the column at the window's right edge, leaving its height and its place up and down as they are (a picker laid out over the whole window, the bar and strip included).</summary>
		public bool AcrossOnly;

		/// <summary>The width of the column at the window's right edge the dialog keeps clear of (a tutorial's card docked beside it), in canvas units: the program's (StudioApp.DialogClear), or this when set (tests).</summary>
		public float? RightClear;

		/// <summary>Whether a dialog of a least width fits beside a column this many canvas units wide in a window this wide, with Margin each side.</summary>
		public static bool FitsBeside(float least, float window, float clear)
		{
			return least <= window - clear - 2f * Margin;
		}

		/// <summary>Keeps a dialog (centred across the window, a middle or top anchor) clear of a column at the window's right edge: moved left as far as it must (never past Margin from the window's left), then narrower (to its layout's least width at most) when that isn't enough; back to the place and width it wants when there is no column.</summary>
		private void KeepRightClear(RectTransform rect, RectTransform window)
		{
			if (!Mathf.Approximately(rect.anchorMin.x, 0.5f) || !Mathf.Approximately(rect.anchorMax.x, 0.5f) || !Mathf.Approximately(rect.pivot.x, 0.5f))
			{
				return;
			}
			if (givenWidth < 0f || !Mathf.Approximately(rect.sizeDelta.x, givenWidth))
			{
				wantedWidth = rect.sizeDelta.x;
			}
			StudioApp app = RightClear.HasValue ? null : GetComponentInParent<StudioApp>();
			float clear = RightClear ?? (app != null ? app.DialogClear : 0f);
			float room = window.rect.width - clear - 2f * Margin;
			float width = wantedWidth;
			float x = 0f;
			if (clear > 0f && wantedWidth > 0f)
			{
				width = Mathf.Min(wantedWidth, Mathf.Max(room, LayoutUtility.GetMinWidth(rect)));
				float right = window.rect.width / 2f + width / 2f;
				float limit = window.rect.width - clear - Margin;
				x = Mathf.Max(Mathf.Min(0f, limit - right), Margin - (window.rect.width / 2f - width / 2f));
			}
			givenWidth = width;
			if (!Mathf.Approximately(rect.sizeDelta.x, width))
			{
				rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
			}
			if (!Mathf.Approximately(rect.anchoredPosition.x, x))
			{
				rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
			}
		}

		private void OnEnable()
		{
			Canvas.willRenderCanvases -= Place;
			Canvas.willRenderCanvases += Place;
		}

		private void OnDisable()
		{
			Canvas.willRenderCanvases -= Place;
		}

		/// <summary>Fits the dialog in the room under the strip (Fit), then moves it down from the window's middle as far as keeping its top under the strip needs, as far as its bottom allows; each time the canvases are drawn, after their layout, so its height is the one drawn (a capture's picture included).</summary>
		public void Place()
		{
			if (this == null)
			{
				Canvas.willRenderCanvases -= Place;
				return;
			}
			RectTransform rect = (RectTransform)transform;
			RectTransform window = rect.parent as RectTransform;
			if (window == null)
			{
				return;
			}
			KeepRightClear(rect, window);
			if (AcrossOnly || !Mathf.Approximately(rect.anchorMin.y, 0.5f) || !Mathf.Approximately(rect.anchorMax.y, 0.5f) || !Mathf.Approximately(rect.pivot.y, 0.5f))
			{
				return;
			}
			float room = window.rect.height;
			Fit(room - Top - Margin);
			float high = rect.rect.height;
			float above = (room - high) / 2f;
			float down = Mathf.Clamp(Top - above, 0f, Mathf.Max(0f, above - Margin));
			if (!Mathf.Approximately(rect.anchoredPosition.y, -down))
			{
				rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -down);
			}
		}

		/// <summary>Keeps the dialog at most most tall when it can: its lists (scrolling, laid out at a height of their own, not inside another list) give height up, the tallest first, down to LeastList each, and take it back as room comes back (a taller window, a shorter dialog), never past the height the dialog gave them, but for the room the canvas has past Ui.Reference (UiScale.Spare: a window larger than 1920x1080 at Auto, a smaller UI size), which a list whose lines don't all show takes too, up to its lines' height; a list the dialog sized again since keeps that as the height it wants. The dialog is laid out again with the new heights on the next frame.</summary>
		public void Fit(float most)
		{
			RectTransform rect = (RectTransform)transform;
			if (most <= 0f || rect.rect.height <= 0f)
			{
				return;
			}
			foreach (LayoutElement gone in lists.Keys.Where(k => k == null).ToList())
			{
				lists.Remove(gone);
			}
			List<LayoutElement> sizes = new List<LayoutElement>();
			Dictionary<LayoutElement, float> tallest = new Dictionary<LayoutElement, float>();
			float spare = UiScale.Spare(rect).y;
			foreach (ScrollRect list in GetComponentsInChildren<ScrollRect>())
			{
				LayoutElement size = list.GetComponent<LayoutElement>();
				if (!list.vertical || size == null || size.ignoreLayout || list.transform.parent == null || list.transform.parent.GetComponentInParent<ScrollRect>() != null)
				{
					continue;
				}
				if (!lists.TryGetValue(size, out (float wanted, float given) known) || !Mathf.Approximately(size.preferredHeight, known.given))
				{
					if (size.preferredHeight <= LeastList)
					{
						lists.Remove(size);
						continue;
					}
					lists[size] = (size.preferredHeight, size.preferredHeight);
				}
				sizes.Add(size);
				float wanted = lists[size].wanted;
				tallest[size] = spare > 0f && list.content != null ? Mathf.Max(wanted, Mathf.Min(wanted + spare, LayoutUtility.GetPreferredHeight(list.content))) : wanted;
			}
			float excess = rect.rect.height - most;
			bool changed = false;
			if (excess > 1f)
			{
				foreach (LayoutElement size in sizes.OrderByDescending(s => lists[s].given))
				{
					(float wanted, float given) = lists[size];
					float taken = Mathf.Min(excess, given - LeastList);
					if (taken <= 0f)
					{
						continue;
					}
					lists[size] = (wanted, given - taken);
					excess -= taken;
					changed = true;
					if (excess <= 1f)
					{
						break;
					}
				}
			}
			else if (excess < -1f)
			{
				float room = -excess;
				foreach (LayoutElement size in sizes.OrderBy(s => lists[s].given))
				{
					(float wanted, float given) = lists[size];
					float back = Mathf.Min(room, tallest[size] - given);
					if (back <= 0f)
					{
						continue;
					}
					lists[size] = (wanted, given + back);
					room -= back;
					changed = true;
					if (room <= 1f)
					{
						break;
					}
				}
			}
			if (!changed)
			{
				return;
			}
			foreach (LayoutElement size in sizes)
			{
				size.preferredHeight = lists[size].given;
			}
			LayoutRebuilder.MarkLayoutForRebuild(rect);
		}
	}
}
