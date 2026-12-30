using System;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Runs the flow view's work each frame (lighting its blocks as the cast plays) and once after the first layout (putting its lanes where they were panned to, once they have their sizes).</summary>
	public sealed class FlowDriver : MonoBehaviour
	{
		/// <summary>What runs each frame.</summary>
		public Action Ticked;

		/// <summary>What runs once after the frame's layout.</summary>
		public Action Laid;

		private void Update()
		{
			Ticked?.Invoke();
		}

		private void LateUpdate()
		{
			Action laid = Laid;
			Laid = null;
			laid?.Invoke();
		}
	}
}
