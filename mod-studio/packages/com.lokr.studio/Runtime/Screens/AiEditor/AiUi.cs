using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The AI editor's small pieces, from the theme like Ui's: a checkbox with its label, a choice card (a name and a line of what it does, the chosen one highlighted), a section heading, a layer for popovers over a dialog, and the dialog's own size (wide, pinned near the window's top, of a fixed height).</summary>
	public static class AiUi
	{
		/// <summary>A checkbox of the theme's pictures with a label, calling changed when clicked.</summary>
		public static void Check(Transform parent, string label, bool on, Action<bool> changed)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Check");
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Box");
			LayoutElement boxSize = Ui.Size(box, 26f, 26f);
			boxSize.minWidth = boxSize.minHeight = 26f;
			TextMeshProUGUI text = Ui.Text(row.transform, label, 16f, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(text, flexibleWidth: 1f);
			bool state = on;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				state = !state;
				box.sprite = StudioTheme.Current.SpriteOf(state ? "check_on" : "check_off");
				StudioSound.Play("switch");
				changed(state);
			});
		}

		/// <summary>A choice card: its name, a line of what it does, highlighted when chosen (or in the warning colour), calling click.</summary>
		public static ThemedButton Choice(Transform parent, string name, string text, bool chosen, Action click, bool warning = false)
		{
			Image face = Ui.Image(parent, chosen ? "input_focused" : "input", chosen ? (Color?)Color.Lerp(Color.white, StudioTheme.Current.ColorOf("accent"), 0.22f) : null, "Choice");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
			words.padding = Ui.Pad(14, 14, 7, 9);
			words.spacing = 1f;
			words.childControlWidth = true;
			words.childControlHeight = true;
			words.childForceExpandWidth = true;
			words.childForceExpandHeight = false;
			Ui.Text(face.transform, name, 19f, true, warning ? "error" : chosen ? "slotNumber" : "text");
			if (!string.IsNullOrEmpty(text))
			{
				Ui.Text(face.transform, text, 16f, false, "muted");
			}
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				click?.Invoke();
			});
			return button;
		}

		/// <summary>Leaves room on a list's right for its scrollbar, so no text runs under it.</summary>
		public static void RoomForBar(RectTransform content)
		{
			VerticalLayoutGroup column = content.GetComponent<VerticalLayoutGroup>();
			if (column != null)
			{
				column.padding = Ui.Pad(0, 14, 0, 6);
			}
		}

		/// <summary>A section's heading, its whole height kept (a short dialog never draws what follows over it).</summary>
		public static TextMeshProUGUI Heading(Transform parent, string text)
		{
			TextMeshProUGUI heading = Ui.Text(parent, text, 22f, true, "text");
			WholeText.On(heading);
			return heading;
		}

		/// <summary>A layer over a dialog's panel, outside its layout, for popovers.</summary>
		public static RectTransform Layer(RectTransform panel)
		{
			RectTransform layer = Ui.Stretch(Ui.Node("Popovers", panel));
			layer.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			return layer;
		}

		/// <summary>Makes a dialog's panel wide and of a fixed height, pinned near the window's top (its size no longer fitted to what it holds), taller by the room the canvas has past Ui.Reference and wider by half of it (UiScale.Spare), so a larger canvas gives its columns room rather than a band under it.</summary>
		public static void Big(RectTransform panel, float width, float height)
		{
			RectTransform window = panel.parent as RectTransform;
			Vector2 spare = window != null ? UiScale.Spare(window.rect.size) : Vector2.zero;
			ContentSizeFitter fit = panel.GetComponent<ContentSizeFitter>();
			if (fit != null)
			{
				fit.enabled = false;
			}
			panel.anchorMin = new Vector2(0.5f, 1f);
			panel.anchorMax = new Vector2(0.5f, 1f);
			panel.pivot = new Vector2(0.5f, 1f);
			panel.anchoredPosition = new Vector2(0f, -12f);
			panel.sizeDelta = new Vector2(width + spare.x / 2f, height + spare.y);
			VerticalLayoutGroup column = panel.GetComponent<VerticalLayoutGroup>();
			if (column != null)
			{
				column.padding = Ui.Pad(30, 30, 22, 24);
				column.childForceExpandHeight = false;
			}
		}

		/// <summary>Clears what is under a rectangle (hidden now, destroyed at the frame's end; at once outside Play mode).</summary>
		public static void Clear(RectTransform rect)
		{
			if (rect == null)
			{
				return;
			}
			for (int i = rect.childCount - 1; i >= 0; i--)
			{
				GameObject child = rect.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(child);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(child);
				}
			}
		}
	}

	/// <summary>Calls Gone when its object goes (a dialog closed however it was: Done, a click beside it, Esc, another page).</summary>
	public sealed class AiHook : MonoBehaviour
	{
		/// <summary>Called once when the object is destroyed.</summary>
		public Action Gone;

		private void OnDestroy()
		{
			Action gone = Gone;
			Gone = null;
			gone?.Invoke();
		}
	}
}
