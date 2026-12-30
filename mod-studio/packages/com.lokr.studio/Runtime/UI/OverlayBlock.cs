using System.Collections.Generic;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Marks what lies over everything behind an overlay (a dialog's dimmed page, a popover's or the Game panel's catcher, the file picker's shade): while it is shown, nothing drawn before it under it takes a press or a click (StudioRaycaster), also in the frames before the canvas has drawn the overlay (when uGUI doesn't yet hit the overlay's own pieces and would hit the page behind them); every overlay shown or hidden moves Generation on, so ClickRescue never carries a press across one.</summary>
	[ExecuteAlways]
	public sealed class OverlayBlock : MonoBehaviour
	{
		private static readonly List<OverlayBlock> shown = new List<OverlayBlock>();

		/// <summary>Moves on each time an overlay is shown or hidden.</summary>
		public static int Generation { get; private set; }

		/// <summary>Marks a rectangle as an overlay's block; returns it.</summary>
		public static RectTransform On(RectTransform rect)
		{
			if (rect != null && rect.GetComponent<OverlayBlock>() == null)
			{
				rect.gameObject.AddComponent<OverlayBlock>();
			}
			return rect;
		}

		private void OnEnable()
		{
			shown.Add(this);
			Generation++;
		}

		private void OnDisable()
		{
			shown.Remove(this);
			Generation++;
		}

		/// <summary>Whether something hit at a screen point lies under a shown overlay's block there: drawn before the block on the same canvas, or on a canvas drawn under the block's.</summary>
		public static bool Covered(Transform hit, Vector2 point)
		{
			if (shown.Count == 0 || hit == null)
			{
				return false;
			}
			Canvas hitCanvas = RootOf(hit);
			foreach (OverlayBlock block in shown)
			{
				if (block == null || !block.isActiveAndEnabled)
				{
					continue;
				}
				Canvas blockCanvas = RootOf(block.transform);
				bool under = blockCanvas == hitCanvas ? DrawnBefore(hit, block.transform) : hitCanvas != null && blockCanvas != null && hitCanvas.sortingOrder < blockCanvas.sortingOrder;
				if (under && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)block.transform, point, null))
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether something lies under a shown overlay's block wherever it is (the blocks cover the screen): drawn before the block on the same canvas, or on a canvas drawn under the block's (FieldTab passes over a field so covered).</summary>
		public static bool Under(Transform at)
		{
			if (shown.Count == 0 || at == null)
			{
				return false;
			}
			Canvas canvas = RootOf(at);
			foreach (OverlayBlock block in shown)
			{
				if (block == null || !block.isActiveAndEnabled)
				{
					continue;
				}
				Canvas blockCanvas = RootOf(block.transform);
				if (blockCanvas == canvas ? DrawnBefore(at, block.transform) : canvas != null && blockCanvas != null && canvas.sortingOrder < blockCanvas.sortingOrder)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Whether a is drawn before b on their canvas (earlier in the hierarchy, b's ancestors included), so b lies over it; never for b itself or what is inside b.</summary>
		public static bool DrawnBefore(Transform a, Transform b)
		{
			if (a == b || a.IsChildOf(b))
			{
				return false;
			}
			if (b.IsChildOf(a))
			{
				return true;
			}
			List<int> first = Path(a);
			List<int> second = Path(b);
			for (int i = 0; i < first.Count && i < second.Count; i++)
			{
				if (first[i] != second[i])
				{
					return first[i] < second[i];
				}
			}
			return first.Count < second.Count;
		}

		private static List<int> Path(Transform at)
		{
			List<int> path = new List<int>();
			for (; at != null; at = at.parent)
			{
				path.Insert(0, at.GetSiblingIndex());
			}
			return path;
		}

		private static Canvas RootOf(Transform at)
		{
			Canvas canvas = at.GetComponentInParent<Canvas>();
			return canvas != null ? canvas.rootCanvas : null;
		}
	}
}
