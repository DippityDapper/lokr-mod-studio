using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>Marks a one-line field whose Return presses its own button (DialogKeys.OwnReturn).</summary>
	public sealed class OwnReturnMark : MonoBehaviour
	{
	}

	/// <summary>The keyboard in a dialog (StudioApp's): Return (or the keypad's Enter) presses its main button (Main), also while a one-line field has the keyboard (the field's Return ends its edit the same frame); Escape presses its Cancel, else closes it. A field taking several lines keeps Return for its new lines.</summary>
	public static class DialogKeys
	{
		private static TMP_InputField lastTyping;

		/// <summary>A dialog's main button: its one Primary or Go theme button shown (Ui.Button's kind), else the one beside its Cancel (a choice shown as blue buttons above them, such as Hero or Enemy, doesn't count), or null when there is none or it is unclear (pressed only when it works).</summary>
		public static ThemedButton Main(Transform dialog)
		{
			ThemedButton[] main = Shown(dialog).Where(b => b.kind == ButtonKind.Primary || b.kind == ButtonKind.Go).ToArray();
			if (main.Length == 1)
			{
				return main[0];
			}
			ThemedButton cancel = Cancel(dialog);
			ThemedButton[] beside = cancel == null ? new ThemedButton[0] : main.Where(b => b.transform.parent == cancel.transform.parent).ToArray();
			return beside.Length == 1 ? beside[0] : null;
		}

		/// <summary>A dialog's Cancel button shown (labelled with StudioText's common.cancel), or null.</summary>
		public static ThemedButton Cancel(Transform dialog)
		{
			string cancel = StudioText.Get("common.cancel");
			return Shown(dialog).LastOrDefault(b => b.label != null && b.label.text == cancel);
		}

		/// <summary>Clicks a button when it is shown and works (its click sound too); whether it did.</summary>
		public static bool Press(ThemedButton button)
		{
			if (button == null || !button.gameObject.activeInHierarchy || !button.IsInteractable())
			{
				return false;
			}
			button.onClick.Invoke();
			return true;
		}

		/// <summary>Whether Return is a field's own key now: a field taking several lines has the keyboard, or had it last frame (the event system may have ended its edit earlier this frame), or a field whose Return presses its own button (OwnReturn).</summary>
		public static bool ReturnTyped(TMP_InputField typing)
		{
			return typing != null && (typing.lineType == TMP_InputField.LineType.MultiLineNewline || typing.GetComponent<OwnReturnMark>() != null);
		}

		/// <summary>Makes Return in a one-line field press its own button (press: a Save beside it) instead of the dialog's main one.</summary>
		public static void OwnReturn(TMP_InputField field, Action press)
		{
			if (field == null || field.GetComponent<OwnReturnMark>() != null)
			{
				return;
			}
			field.gameObject.AddComponent<OwnReturnMark>();
			field.onSubmit.AddListener(text => press?.Invoke());
		}

		/// <summary>Handles this frame's Return and Escape for the dialog shown under a layer (close closes it when it has no Cancel); call once a frame while a dialog is shown and nothing over it holds the keys.</summary>
		public static void Keys(Transform dialog, Action close)
		{
			TMP_InputField typing = Typing() ?? lastTyping;
			if (Input.GetKeyDown(KeyCode.Escape))
			{
				if (!Press(Cancel(dialog)))
				{
					close?.Invoke();
				}
			}
			else if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && !ReturnTyped(typing))
			{
				Press(Main(dialog));
			}
		}

		/// <summary>Notes the field typed in this frame, for Keys next frame; call once a frame after Keys.</summary>
		public static void Remember()
		{
			lastTyping = Typing();
		}

		/// <summary>The text field with the keyboard now, or null.</summary>
		private static TMP_InputField Typing()
		{
			GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField field = selected != null ? selected.GetComponent<TMP_InputField>() : null;
			return field != null && field.isFocused ? field : null;
		}

		/// <summary>The theme buttons shown under a dialog, in the hierarchy's order.</summary>
		private static ThemedButton[] Shown(Transform dialog)
		{
			return dialog == null ? new ThemedButton[0] : dialog.GetComponentsInChildren<ThemedButton>().Where(b => b.enabled).ToArray();
		}
	}
}
