using System;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Runs an action once after the frame's layout (the advanced view scrolling its tree to the part picked once its rows have their sizes), then switches itself off.</summary>
	public sealed class AdvancedReveal : MonoBehaviour
	{
		/// <summary>What runs once.</summary>
		public Action Act;

		private void LateUpdate()
		{
			Action act = Act;
			Act = null;
			enabled = false;
			act?.Invoke();
		}
	}
}
