using TMPro;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Gives its text field the keyboard once it shows (Ui.Focus): on its first frame shown, so a click that opened it (or a layout made while it was hidden) can't take the keyboard back.</summary>
	public sealed class FocusWhenShown : MonoBehaviour
	{
		private void Start()
		{
			TMP_InputField field = GetComponent<TMP_InputField>();
			if (field != null && field.isActiveAndEnabled && field.interactable)
			{
				field.ActivateInputField();
			}
		}
	}
}
