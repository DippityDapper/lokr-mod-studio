using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>Marks a field that keeps Tab for its own use (the file picker's path bar completes a name with it), so Tab doesn't leave it.</summary>
	public sealed class OwnTabMark : MonoBehaviour
	{
	}

	/// <summary>Tab and Shift+Tab between the typed fields of the dialog or form in front (every dialog's and page's: typed boxes, searches, names, formulas): the next field in the order they are laid out in (Shift: the one before), round to the first after the last; a field under a shown overlay (the page behind a dialog, a popover's or the file picker's) is passed over. Leaving a field ends its edit as Enter or a click away does, so a typed box tries what was typed and says under it why not when it doesn't take it; the field Tab goes to is scrolled into sight with its text selected. A code box of several lines keeps Tab for its indent (Ctrl+Tab leaves it), a formula's completion list takes Tab while it is open, and a field marked OwnTab keeps it.</summary>
	public static class FieldTab
	{
		private static int movedFrame = -100;

		private static int keyFrame = -100;

		/// <summary>Whether Tab moved the keyboard in this frame already (a field took the key), so the program's own Tab doesn't move it again.</summary>
		public static bool MovedThisFrame => movedFrame == Time.frameCount;

		/// <summary>Makes a field keep Tab for its own use; returns it.</summary>
		public static TMP_InputField OwnTab(TMP_InputField field)
		{
			if (field != null && field.GetComponent<OwnTabMark>() == null)
			{
				field.gameObject.AddComponent<OwnTabMark>();
			}
			return field;
		}

		/// <summary>Whether a field keeps a plain Tab for its own use: one marked OwnTab, or a code box of several lines that can be typed in (its indent).</summary>
		public static bool KeepsTab(TMP_InputField field)
		{
			if (field == null)
			{
				return false;
			}
			if (field.GetComponent<OwnTabMark>() != null)
			{
				return true;
			}
			return field is CodeBoxField code && code.Box != null && code.Box.Language != CodeLanguage.Formula && !field.readOnly;
		}

		/// <summary>Whether a field is one Tab stops at: shown and working, not read-only, not a code box of several lines (reached by a click; it keeps Tab for its indent), and not under a shown overlay.</summary>
		public static bool Stop(TMP_InputField field)
		{
			if (field == null || !field.isActiveAndEnabled || !field.IsInteractable() || field.readOnly)
			{
				return false;
			}
			if (field is CodeBoxField code && code.Box != null && code.Box.Language != CodeLanguage.Formula)
			{
				return false;
			}
			return !OverlayBlock.Under(field.transform);
		}

		/// <summary>The fields Tab stops at (Stop) under a root (null: every one shown), in the order they are drawn: canvas by canvas, then as laid out.</summary>
		public static List<TMP_InputField> Stops(Transform root = null)
		{
			IEnumerable<TMP_InputField> fields = root != null ? root.GetComponentsInChildren<TMP_InputField>() : Object.FindObjectsOfType<TMP_InputField>();
			List<TMP_InputField> stops = fields.Where(Stop).ToList();
			stops.Sort((a, b) => Compare(a.transform, b.transform));
			return stops;
		}

		/// <summary>The field Tab goes to from an object (back: Shift+Tab's): the stop after it (before it), round past the ends; from an object that isn't a stop, the first stop drawn after it (the last before it); from nothing, the first (the last); null when there are no stops.</summary>
		public static TMP_InputField Next(IReadOnlyList<TMP_InputField> stops, GameObject from, bool back)
		{
			if (stops == null || stops.Count == 0)
			{
				return null;
			}
			int at = -1;
			for (int i = 0; i < stops.Count; i++)
			{
				if (from != null && stops[i].gameObject == from)
				{
					at = i;
					break;
				}
			}
			if (at >= 0)
			{
				return stops[(at + (back ? stops.Count - 1 : 1)) % stops.Count];
			}
			if (from == null)
			{
				return back ? stops[stops.Count - 1] : stops[0];
			}
			if (back)
			{
				TMP_InputField before = stops.LastOrDefault(s => Compare(s.transform, from.transform) < 0);
				return before != null ? before : stops[stops.Count - 1];
			}
			TMP_InputField after = stops.FirstOrDefault(s => Compare(s.transform, from.transform) > 0);
			return after != null ? after : stops[0];
		}

		/// <summary>A key a field was given (StudioTextField.Intercept): Tab (Shift+Tab back; with Control also out of a field that keeps a plain Tab) moves the keyboard on and is taken; true when it was taken. The character Tab sends by itself straight after its key is taken too, so one Tab moves once.</summary>
		public static bool Key(TMP_InputField field, Event key)
		{
			if (key == null || (key.modifiers & EventModifiers.Alt) != 0)
			{
				return false;
			}
			bool tabKey = key.keyCode == KeyCode.Tab;
			bool tabCharacter = key.keyCode == KeyCode.None && key.character == '\t';
			if (!tabKey && !tabCharacter)
			{
				return false;
			}
			bool control = (key.modifiers & (EventModifiers.Control | EventModifiers.Command)) != 0;
			if (!control && KeepsTab(field))
			{
				return false;
			}
			if (tabCharacter && Time.frameCount - keyFrame <= 1)
			{
				return true;
			}
			keyFrame = Time.frameCount;
			Move(field != null ? field.gameObject : null, (key.modifiers & EventModifiers.Shift) != 0);
			return true;
		}

		/// <summary>Tab pressed while no field has the keyboard (a button was clicked last, or nothing): the keyboard goes to the field after what is selected (back: before it), or to the first field (the last) of what is in front; nothing when a field that has the keyboard takes the key itself or Tab moved already this frame.</summary>
		public static void FromSelection(bool back)
		{
			if (MovedThisFrame || Time.frameCount - keyFrame <= 1)
			{
				return;
			}
			GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField field = selected != null ? selected.GetComponent<TMP_InputField>() : null;
			if (field != null && field.isFocused)
			{
				return;
			}
			Move(selected, back);
		}

		/// <summary>Moves the keyboard from an object (a field, a button, or nothing) to the next field (back: the one before): the field left ends its edit first (its onEndEdit, as Enter or a click away: a typed box tries what was typed, saying why not under it), then the next is given the keyboard, scrolled into sight, its text selected; when ending the edit laid the form out again, the field at the same place in the new one. Returns the field given the keyboard, or null.</summary>
		public static TMP_InputField Move(GameObject from, bool back)
		{
			movedFrame = Time.frameCount;
			List<TMP_InputField> stops = Stops();
			TMP_InputField next = Next(stops, from, back);
			int place = next != null ? stops.IndexOf(next) : -1;
			TMP_InputField leaving = from != null ? from.GetComponent<TMP_InputField>() : null;
			if (leaving != null && leaving.isFocused)
			{
				leaving.DeactivateInputField();
			}
			if (next == null || !next.isActiveAndEnabled)
			{
				List<TMP_InputField> again = Stops();
				next = place >= 0 && place < again.Count ? again[place] : Next(again, null, back);
			}
			if (next == null)
			{
				return null;
			}
			UiAnchors.Reveal((RectTransform)next.transform);
			if (EventSystem.current != null)
			{
				EventSystem.current.SetSelectedGameObject(next.gameObject);
			}
			next.ActivateInputField();
			return next;
		}

		/// <summary>The field being typed in under a root, kept to be given back after the root is laid out again (Restore): a re-layout that comes later, such as the art read again after a typed change, took the keyboard, and what was typed, from the field Tab had just moved to. Null when no field under the root is being typed in, or the one that is is ending its edit (Enter, Tab or a click away: its change is what lays the root out).</summary>
		public static KeptField Keep(Transform root)
		{
			GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField field = selected != null ? selected.GetComponent<TMP_InputField>() : null;
			if (field == null || root == null || !field.transform.IsChildOf(root) || !field.isActiveAndEnabled || !field.isFocused || field is StudioTextField studio && studio.Ending)
			{
				return null;
			}
			return new KeptField { Name = field.name, Text = field.text, Caret = field.stringPosition, Anchor = field.selectionStringAnchorPosition };
		}

		/// <summary>Gives the keyboard back to the field of the same name under a root laid out again (Keep), with what was typed in it and its caret; returns it, or null when it is no longer there.</summary>
		public static TMP_InputField Restore(Transform root, KeptField kept)
		{
			if (kept == null || root == null)
			{
				return null;
			}
			TMP_InputField field = root.GetComponentsInChildren<TMP_InputField>().FirstOrDefault(f => f.name == kept.Name && Stop(f));
			if (field == null)
			{
				return null;
			}
			if (field.text != kept.Text)
			{
				field.SetTextWithoutNotify(kept.Text);
			}
			if (EventSystem.current != null)
			{
				EventSystem.current.SetSelectedGameObject(field.gameObject);
			}
			field.ActivateInputField();
			CaretBack.On(field, kept.Caret, kept.Anchor);
			return field;
		}

		/// <summary>The order two things are drawn in: their canvases' (by sorting order), then where they are on the same canvas (earlier in the hierarchy first).</summary>
		public static int Compare(Transform a, Transform b)
		{
			if (a == b)
			{
				return 0;
			}
			Canvas first = RootOf(a);
			Canvas second = RootOf(b);
			if (first != second)
			{
				int sorting = (first != null ? first.sortingOrder : 0).CompareTo(second != null ? second.sortingOrder : 0);
				if (sorting != 0)
				{
					return sorting;
				}
				return (first != null ? first.GetInstanceID() : 0).CompareTo(second != null ? second.GetInstanceID() : 0);
			}
			return OverlayBlock.DrawnBefore(a, b) ? -1 : OverlayBlock.DrawnBefore(b, a) ? 1 : 0;
		}

		private static Canvas RootOf(Transform at)
		{
			Canvas canvas = at != null ? at.GetComponentInParent<Canvas>() : null;
			return canvas != null ? canvas.rootCanvas : null;
		}
	}

	/// <summary>A field being typed in as FieldTab.Keep found it: its name, its text, its caret and where its selection began.</summary>
	public sealed class KeptField
	{
		/// <summary>Its name.</summary>
		public string Name;

		/// <summary>Its text.</summary>
		public string Text;

		/// <summary>Its caret, in its text.</summary>
		public int Caret;

		/// <summary>Where its selection began, in its text.</summary>
		public int Anchor;
	}

	/// <summary>Puts a field's caret and selection back once its edit has begun (a field given the keyboard selects all of its text first), then goes.</summary>
	public sealed class CaretBack : MonoBehaviour
	{
		private TMP_InputField field;

		private int caret;

		private int anchor;

		private bool selectAll;

		private int frames;

		/// <summary>Puts a field's caret and selection back once it has the keyboard.</summary>
		public static void On(TMP_InputField field, int caret, int anchor)
		{
			if (field == null || !Application.isPlaying)
			{
				return;
			}
			CaretBack back = field.gameObject.AddComponent<CaretBack>();
			back.field = field;
			back.caret = caret;
			back.anchor = anchor;
			back.selectAll = field.onFocusSelectAll;
			field.onFocusSelectAll = false;
		}

		private void LateUpdate()
		{
			if (field != null && !field.isFocused && ++frames < 5)
			{
				return;
			}
			if (field != null)
			{
				int most = field.text.Length;
				field.stringPosition = Mathf.Clamp(caret, 0, most);
				field.selectionStringAnchorPosition = Mathf.Clamp(anchor, 0, most);
				field.onFocusSelectAll = selectAll;
			}
			Destroy(this);
		}
	}
}
