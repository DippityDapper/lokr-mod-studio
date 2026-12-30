using System;
using Lokr.Studio.Abilities.Advanced;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>What is dragged in the flow view: a new block from the palette (an action's game name, or Add a C# action…) or a block of the canvas (its action's path; a C-shaped block carries the blocks inside it), with its words for the ghost beside the pointer.</summary>
	public sealed class FlowDragged
	{
		/// <summary>The new block's action (a game name, or FlowPaletteView.CSharpKey), or null for a block of the canvas.</summary>
		public string NewAction;

		/// <summary>The block's action's path, or null for a new block.</summary>
		public JsonPath Action;

		/// <summary>Its words.</summary>
		public string Words;

		/// <summary>How many blocks it carries inside it.</summary>
		public int Inside;

		/// <summary>Whether it is a new block from the palette.</summary>
		public bool IsNew => NewAction != null;

		/// <summary>A new block from the palette.</summary>
		public static FlowDragged New(string action, string words)
		{
			return new FlowDragged { NewAction = action, Words = words };
		}

		/// <summary>A block of the canvas.</summary>
		public static FlowDragged Of(FlowBlock block)
		{
			return new FlowDragged { Action = block.Node.Path, Words = block.Title, Inside = block.Inside };
		}
	}

	/// <summary>Where a drag in the flow view would put what is dragged: a stack (a lane's or a C-shaped block's arm) and the place in it (counted as the list is before the move), where its mark goes on the canvas (in the lanes' own units), the words saying where; or, for a block of the canvas dragged off it, that letting go deletes it.</summary>
	public sealed class FlowDrop
	{
		/// <summary>The list it goes into (null when it deletes).</summary>
		public JsonPath List;

		/// <summary>The place in the list.</summary>
		public int Index;

		/// <summary>Whether letting go deletes the block dragged (dragged off the canvas).</summary>
		public bool Deletes;

		/// <summary>The mark's left, top and width on the lanes (their local units), when it goes into a list.</summary>
		public Rect Mark;

		/// <summary>Where it goes, in words.</summary>
		public string Words;
	}

	/// <summary>One stack of the flow view a block can be dropped into: a lane (under its hat) or a C-shaped block's arm, its list, its area on the canvas, its blocks in order and how deep it is.</summary>
	public sealed class FlowStack
	{
		/// <summary>The list its blocks are in.</summary>
		public JsonPath List;

		/// <summary>Its area (the lane's column, or the arm's stack).</summary>
		public RectTransform Area;

		/// <summary>Its blocks' roots, in order (none when it is folded or empty).</summary>
		public System.Collections.Generic.List<RectTransform> Blocks = new System.Collections.Generic.List<RectTransform>();

		/// <summary>Where its first block would go when it has none: under its hat, or the arm's top.</summary>
		public RectTransform Top;

		/// <summary>How deep it is (0: a lane).</summary>
		public int Depth;

		/// <summary>Whether it is folded (a drop goes last in it).</summary>
		public bool Folded;

		/// <summary>How many items its list has.</summary>
		public int Count;

		/// <summary>Its words for a drop's line ("When it strikes", "If it holds").</summary>
		public string Words;
	}

	/// <summary>A piece of the flow view that can be dragged (a palette's block, a block of the canvas): its drag's start, moves and end handed to the view, which marks where it would go and puts it there when let go; a click without a drag still clicks it; a drag with another button than the left pans the canvas (Pans).</summary>
	public sealed class FlowDragSource : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>Called as a drag starts.</summary>
		public Action<PointerEventData> Began;

		/// <summary>Called as the pointer moves while dragging, and each frame it is held still (to pan the canvas near its edges).</summary>
		public Action<PointerEventData> Moved;

		/// <summary>Called as the drag ends (let go).</summary>
		public Action<PointerEventData> Ended;

		/// <summary>The canvas another button's drag pans, or null.</summary>
		public FlowCanvas Pans;

		private PointerEventData dragging;

		private bool panning;

		/// <summary>Whether it is being dragged.</summary>
		public bool Dragging => dragging != null;

		/// <summary>A drag starts only past the event system's threshold, so a click stays a click.</summary>
		public void OnInitializePotentialDrag(PointerEventData eventData)
		{
			eventData.useDragThreshold = true;
		}

		/// <summary>Starts dragging it with the left button (letting go then doesn't click it), else pans the canvas.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			if (eventData.button != PointerEventData.InputButton.Left)
			{
				if (Pans != null)
				{
					panning = true;
					Pans.OnBeginDrag(eventData);
				}
				return;
			}
			eventData.eligibleForClick = false;
			dragging = eventData;
			Began?.Invoke(eventData);
		}

		/// <summary>Marks where it would go, or pans.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			if (panning)
			{
				Pans?.OnDrag(eventData);
				return;
			}
			if (dragging != null)
			{
				Moved?.Invoke(eventData);
			}
		}

		/// <summary>Puts it there (or nowhere), or stops panning.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			if (panning)
			{
				panning = false;
				Pans?.OnEndDrag(eventData);
				return;
			}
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

	/// <summary>Opens a piece's menu on a right click (a block's, a lane's, an arm's in the flow view).</summary>
	public sealed class FlowRightClick : MonoBehaviour, IPointerClickHandler
	{
		/// <summary>Called on a right click.</summary>
		public Action Clicked;

		/// <summary>Opens the menu on a right click.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (eventData.button == PointerEventData.InputButton.Right)
			{
				StudioSound.Play("click");
				Clicked?.Invoke();
			}
		}
	}
}
