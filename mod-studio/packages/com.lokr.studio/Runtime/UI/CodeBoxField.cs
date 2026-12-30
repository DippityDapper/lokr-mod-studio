using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A code box's text field (CodeBox): the program's text field (StudioTextField, its key fixes kept) whose keys the box takes first (Tab and Shift+Tab, Enter, brackets and quotes, Backspace in a pair or an indent, Ctrl+Z, Ctrl+Y and Ctrl+Shift+Z for its own Undo and Redo, Ctrl+F, the completion list's keys), whose letters are drawn in the colours of what they are (after TMP lays its text out, before it is drawn), and that leaves the mouse wheel to the panel it is in unless it is typed in and holds more lines than it shows (no scroll trap).</summary>
	public sealed class CodeBoxField : StudioTextField
	{
		/// <summary>The box it belongs to.</summary>
		public CodeBox Box;

		/// <summary>Whether a letter is being typed by a key (not pasted or set), for the box's Undo to join a run of letters.</summary>
		public bool TypingKey { get; private set; }

		/// <summary>Gives the box a key first; then Tab moving to the next field (FieldTab: a formula's, or Ctrl+Tab out of a box of several lines); TMP takes it when neither does.</summary>
		protected override bool Intercept(Event key)
		{
			if (Box == null)
			{
				return false;
			}
			if (Box.Key(key))
			{
				return true;
			}
			TypingKey = key.character != '\0' && !char.IsControl(key.character);
			return base.Intercept(key);
		}

		/// <summary>Types a character as the program's field does; a formula's new lines become spaces (it is one line, wrapping).</summary>
		protected override void Append(char input)
		{
			if (Box != null && Box.Language == CodeLanguage.Formula && (input == '\n' || input == '\r' || input == '\v'))
			{
				input = ' ';
			}
			base.Append(input);
			TypingKey = false;
		}

		/// <summary>Scrolls its own lines while typed in and holding more than it shows (a read-only box, which can't be typed in: in a dialog, or clicked into), else the scrolling panel it is in (StudioTextField's rule otherwise).</summary>
		public override void OnScroll(PointerEventData eventData)
		{
			bool taller = textComponent != null && textViewport != null && textComponent.preferredHeight > textViewport.rect.height + 1f;
			ScrollRect outer = transform.parent != null ? transform.parent.GetComponentInParent<ScrollRect>() : null;
			if (readOnly && taller && Box != null && (outer == null || EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject))
			{
				Box.ScrollBy(-eventData.scrollDelta.y * ReadOnlyLines);
				return;
			}
			if (isFocused && taller)
			{
				base.OnScroll(eventData);
				return;
			}
			if (outer != null)
			{
				outer.OnScroll(eventData);
			}
		}

		/// <summary>How many lines a read-only box moves for one turn of the wheel.</summary>
		public const float ReadOnlyLines = 3f;

		/// <summary>Draws the box's marks after TMP's own work of the frame (the caret's line, the bracket paired, marks beside their lines).</summary>
		protected override void LateUpdate()
		{
			base.LateUpdate();
			if (Box != null)
			{
				Box.AfterField();
			}
		}

		/// <summary>The field gives up the keyboard: the box closes its completion list first.</summary>
		public override void OnDeselect(BaseEventData eventData)
		{
			if (Box != null)
			{
				Box.Leaving();
			}
			base.OnDeselect(eventData);
		}
	}
}
