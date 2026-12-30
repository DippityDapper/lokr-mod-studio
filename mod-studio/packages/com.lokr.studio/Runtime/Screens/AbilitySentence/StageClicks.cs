using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>Hands a click on the picture of the stage to the screen.</summary>
	public sealed class StageClicks : MonoBehaviour, IPointerClickHandler
	{
		/// <summary>Called with each click.</summary>
		public Action<PointerEventData> Clicked;

		/// <summary>Hands the click on.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			Clicked?.Invoke(eventData);
		}
	}
}
