using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>What a piece's tooltip says, given by Ui.Tooltip and Ui.WhyDisabled: its own words (live), and for a button why it is off, shown only while it isn't interactable. Found under the pointer by its rectangle, so it works on pieces that take no clicks (a label, a disabled button).</summary>
	public sealed class TooltipSource : MonoBehaviour
	{
		/// <summary>The piece's own words, or null.</summary>
		public Func<string> Words;

		/// <summary>Why the button is off, asked only while it isn't interactable, or null.</summary>
		public Func<string> WhyOff;

		/// <summary>The button WhyOff is about, or null.</summary>
		public Selectable Button;

		/// <summary>What it says now: why its button is off while it is (when there is a why), else its own words; null or empty for nothing.</summary>
		public string Says()
		{
			if (Button != null && WhyOff != null && !Button.IsInteractable())
			{
				string why = WhyOff();
				if (!string.IsNullOrEmpty(why))
				{
					return why;
				}
			}
			return Words?.Invoke();
		}
	}
}
