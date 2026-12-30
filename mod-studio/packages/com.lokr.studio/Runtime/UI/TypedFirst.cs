using TMPro;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A button that works only once a field has something in it (a path's Use, Read or Add beside Browse): greyed while the field is empty or blank, saying why on hover (Ui.WhyDisabled), working again as soon as something is typed, pasted or picked into it.</summary>
	public static class TypedFirst
	{
		/// <summary>Greys a button while a field is empty, its reason (from StudioText) on hover; returns the button.</summary>
		public static T Needs<T>(T button, TMP_InputField field, string why) where T : Selectable
		{
			if (button == null || field == null)
			{
				return button;
			}
			field.onValueChanged.AddListener(text => Follow(button, text));
			Follow(button, field.text);
			Ui.WhyDisabled(button, () => why);
			return button;
		}

		private static void Follow(Selectable button, string text)
		{
			if (button != null)
			{
				button.interactable = !string.IsNullOrWhiteSpace(text);
			}
		}
	}
}
