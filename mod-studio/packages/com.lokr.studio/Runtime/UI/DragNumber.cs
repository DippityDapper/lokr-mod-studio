using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>A number changed by dragging its words left or right (beside the box it is typed in): Showing is told the number as it changes, Dropped once when the drag ends (so a change written to files is written once, an undo step); kept within Least and Most, rounded to Step.</summary>
	public sealed class DragNumber : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The number now.</summary>
		public double Value;

		/// <summary>How much a pixel dragged right adds (left takes away).</summary>
		public double PerPixel = 1;

		/// <summary>What the number is rounded to.</summary>
		public double Step = 1;

		/// <summary>The least it can be.</summary>
		public double Least = double.MinValue;

		/// <summary>The most it can be.</summary>
		public double Most = double.MaxValue;

		/// <summary>Told the number while it is dragged.</summary>
		public Action<double> Showing;

		/// <summary>Told the number once the drag ends, when it changed.</summary>
		public Action<double> Dropped;

		private double started;

		private float moved;

		/// <summary>Whether it is being dragged.</summary>
		public bool Dragging { get; private set; }

		/// <summary>Starts a drag from the number now.</summary>
		public void OnBeginDrag(PointerEventData data)
		{
			started = Value;
			moved = 0f;
			Dragging = true;
		}

		/// <summary>Follows the pointer: the number moves with how far it went right or left.</summary>
		public void OnDrag(PointerEventData data)
		{
			moved += data.delta.x;
			Value = At(started + moved * PerPixel);
			Showing?.Invoke(Value);
		}

		/// <summary>Ends the drag, telling Dropped the number when it changed.</summary>
		public void OnEndDrag(PointerEventData data)
		{
			Dragging = false;
			if (Math.Abs(Value - started) > 1e-9)
			{
				Dropped?.Invoke(Value);
			}
		}

		/// <summary>A number kept within its limits and rounded to its step.</summary>
		public double At(double value)
		{
			double rounded = Step > 0 ? Math.Round(value / Step) * Step : value;
			return Math.Max(Least, Math.Min(Most, Math.Round(rounded, 6)));
		}
	}
}
