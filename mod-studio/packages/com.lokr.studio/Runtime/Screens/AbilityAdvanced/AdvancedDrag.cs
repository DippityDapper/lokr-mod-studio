using System;
using Lokr.Studio.Abilities.Advanced;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>Where a drag in the advanced view's tree would put what is dragged: the list of actions and the place in it (counted as it is before the move), or a place among the ability's modifiers; where its mark goes in the tree's content (its height and indent), the row it goes into (tinted) and the words saying where.</summary>
	public sealed class TreeDrop
	{
		/// <summary>The list an action goes into (null for a modifier).</summary>
		public JsonPath List;

		/// <summary>The place in the list or among the modifiers.</summary>
		public int Index;

		/// <summary>Whether a modifier is moved among the modifiers.</summary>
		public bool Modifier;

		/// <summary>The mark's height in the tree's content (its local y).</summary>
		public float Y;

		/// <summary>The mark's indent from the content's left edge.</summary>
		public float Indent;

		/// <summary>The row of the list it goes into, tinted while it is over it (null when it goes before or after a row in that row's list).</summary>
		public RectTransform Into;

		/// <summary>Where it goes, in words ("into If it holds", "after Hit").</summary>
		public string Words;
	}

	/// <summary>A row of the advanced view's tree that can be dragged (an action, a modifier): its drag's start, moves and end handed to the view (AdvancedView), which marks where it would go and moves it there when let go; a click without a drag still picks it, and the tree scrolls while the pointer is held near its top or bottom.</summary>
	public sealed class AdvancedDragRow : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>Called as a drag starts on the row.</summary>
		public Action<PointerEventData> Began;

		/// <summary>Called as the pointer moves while dragging (and each frame it is held still, to scroll the tree near its edges).</summary>
		public Action<PointerEventData> Moved;

		/// <summary>Called as the drag ends (let go).</summary>
		public Action<PointerEventData> Ended;

		private PointerEventData dragging;

		/// <summary>Whether the row is being dragged.</summary>
		public bool Dragging => dragging != null;

		/// <summary>A drag starts only past the event system's threshold, so a click stays a click.</summary>
		public void OnInitializePotentialDrag(PointerEventData eventData)
		{
			eventData.useDragThreshold = true;
		}

		/// <summary>Takes the press from the row's button (so letting go doesn't pick it) and starts the drag.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			if (eventData.button != PointerEventData.InputButton.Left)
			{
				return;
			}
			eventData.eligibleForClick = false;
			dragging = eventData;
			Began?.Invoke(eventData);
		}

		/// <summary>Marks where it would go.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			if (dragging != null)
			{
				Moved?.Invoke(eventData);
			}
		}

		/// <summary>Moves it there, or nowhere.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			if (dragging == null)
			{
				return;
			}
			dragging = null;
			Ended?.Invoke(eventData);
		}

		private void Update()
		{
			if (dragging != null)
			{
				Moved?.Invoke(dragging);
			}
		}
	}
}
