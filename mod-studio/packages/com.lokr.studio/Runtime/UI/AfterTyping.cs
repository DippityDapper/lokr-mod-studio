using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>Holds a panel's rebuild while one of its text fields has the keyboard or the pointer is pressing into one (H4: the hero page laid itself out again from the name's end-edit as the story box was clicked, so that click and what was typed after it were lost): the rebuild runs once none of the panel's fields is being typed in.</summary>
	public sealed class AfterTyping : MonoBehaviour
	{
		private Action waiting;

		/// <summary>Runs work now, or, while a text field under the object has the keyboard (or the pointer or Tab is moving the keyboard into one), once it hasn't; at once outside Play mode.</summary>
		public static void Run(GameObject owner, Action work)
		{
			if (work == null)
			{
				return;
			}
			if (owner == null || !Application.isPlaying || !Typing(owner.transform))
			{
				work();
				return;
			}
			AfterTyping after = owner.GetComponent<AfterTyping>() ?? owner.AddComponent<AfterTyping>();
			after.waiting = work;
		}

		/// <summary>Whether a text field under the transform is selected and has the keyboard, or is selected while a click or Tab moves the keyboard on (the end-edit of the field being left).</summary>
		public static bool Typing(Transform root)
		{
			EventSystem events = EventSystem.current;
			GameObject chosen = events != null ? events.currentSelectedGameObject : null;
			TMP_InputField field = chosen != null && chosen.activeInHierarchy ? chosen.GetComponent<TMP_InputField>() : null;
			return field != null && chosen.transform.IsChildOf(root) && (field.isFocused || Input.GetMouseButton(0) || Input.GetMouseButtonUp(0) || Input.GetKeyDown(KeyCode.Tab));
		}

		private void Update()
		{
			if (waiting == null || Typing(transform))
			{
				return;
			}
			Action work = waiting;
			waiting = null;
			work();
		}
	}
}
