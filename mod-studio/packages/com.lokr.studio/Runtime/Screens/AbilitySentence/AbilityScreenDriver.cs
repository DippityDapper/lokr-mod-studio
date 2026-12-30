using System;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Lives on the ability screen's layout while it shows: runs its coroutines, tells it each frame and tells it when its layout goes (the screen left, or laid out again).</summary>
	public sealed class AbilityScreenDriver : MonoBehaviour
	{
		/// <summary>Called each frame.</summary>
		public Action Ticked;

		/// <summary>Called when the layout goes.</summary>
		public Action Gone;

		private void Update()
		{
			Ticked?.Invoke();
		}

		private void OnDestroy()
		{
			Gone?.Invoke();
		}
	}
}
