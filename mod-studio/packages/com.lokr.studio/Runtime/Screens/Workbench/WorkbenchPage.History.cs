using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lokr.Studio
{
	/// <summary>The workbench page's Undo and Redo: two buttons on the right of its status line (worded and placed as the ability screen's), and Ctrl+Z, Ctrl+Shift+Z and Ctrl+Y while nothing is typed into and no dialog is open; every change of the character is undone one at a time (its body too, its old frames brought back), an open Sounds or Words panel laid out again to match.</summary>
	public sealed partial class WorkbenchPage
	{
		private ThemedButton undoButton;

		private ThemedButton redoButton;

		/// <summary>Adds Undo and Redo to the status line, at its right before Show in game (the row under the top bar, as the ability screen has them on the right of the row under its title), each saying why on hover while there is nothing to undo or redo.</summary>
		private void HistoryButtons(Transform parent)
		{
			undoButton = WorkbenchUi.Small(parent, StudioText.Get("workbench.undo"), Undo, ButtonKind.Plain, 70f, StatusHeight - 2f);
			undoButton.name = "Undo";
			redoButton = WorkbenchUi.Small(parent, StudioText.Get("workbench.redo"), Redo, ButtonKind.Plain, 70f, StatusHeight - 2f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("workbench.why.no_undo")));
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("workbench.why.no_redo")));
			UpdateHistory();
		}

		/// <summary>Undo and Redo usable only when there is something to undo or redo.</summary>
		private void UpdateHistory()
		{
			if (undoButton != null)
			{
				undoButton.interactable = session.CanUndo;
				redoButton.interactable = session.CanRedo;
			}
		}

		/// <summary>Goes back one change of the character and says so.</summary>
		public void Undo()
		{
			if (session.Undo())
			{
				AfterHistory(StudioText.Get("workbench.caption.undone_last"));
			}
			else if (session.CanUndo && session.WriteProblem != null)
			{
				SayRight(StudioText.Sentence(StudioText.Get("workbench.undo.not_done")) + " " + session.WriteProblem);
			}
		}

		/// <summary>Does the last change undone again and says so.</summary>
		public void Redo()
		{
			if (session.Redo())
			{
				AfterHistory(StudioText.Get("workbench.caption.redone"));
			}
			else if (session.CanRedo && session.WriteProblem != null)
			{
				SayRight(StudioText.Sentence(StudioText.Get("workbench.redo.not_done")) + " " + session.WriteProblem);
			}
		}

		private void AfterHistory(string said)
		{
			if (root == null)
			{
				return;
			}
			if (session.Picked != null && !WorkbenchAbilities.Groups(session.Draft).Any(g => g.Slots.Any(s => s.Ability == session.Picked)))
			{
				Unpick();
			}
			session.Happened = null;
			FillTop();
			FillBody();
			FillStats();
			FillAbilities();
			FillPicked();
			foreach (DockedPanel open in root.GetComponentsInChildren<DockedPanel>())
			{
				open.Refill();
			}
			ShowCaption(said);
		}

		/// <summary>Ctrl+Z undoes, Ctrl+Shift+Z or Ctrl+Y redoes (a key event, its modifiers as they were when it was pressed, so a quick press between two frames counts), on the workbench while nothing is typed into, no dialog is open and the file picker doesn't hold the keys; returns whether it used the event.</summary>
		public bool Key(Event pressed)
		{
			if (pressed == null || pressed.type != EventType.KeyDown || !(pressed.control || pressed.command) || (pressed.keyCode != KeyCode.Z && pressed.keyCode != KeyCode.Y))
			{
				return false;
			}
			if (!Application.isPlaying || app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys)
			{
				return false;
			}
			GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField typing = selected != null ? selected.GetComponent<TMP_InputField>() : null;
			if (typing != null && typing.isFocused)
			{
				return false;
			}
			if (pressed.keyCode == KeyCode.Y || pressed.shift)
			{
				Redo();
			}
			else
			{
				Undo();
			}
			return true;
		}
	}

	/// <summary>Hands its workbench page the key events (Undo and Redo).</summary>
	public sealed class WorkbenchKeys : MonoBehaviour
	{
		/// <summary>The page it hands them to.</summary>
		public WorkbenchPage Page;

		private void OnGUI()
		{
			if (Page != null && Page.Key(Event.current))
			{
				Event.current.Use();
			}
		}
	}
}
