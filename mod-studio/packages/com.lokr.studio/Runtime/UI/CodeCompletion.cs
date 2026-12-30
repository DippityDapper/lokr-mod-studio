using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A formula box's completion list (CodeBox): the names, stats or functions starting with the word typed, under the caret's line, over everything (a canvas of its own, so the panel's edge doesn't cut it) yet inside the field's own objects (a click on a row doesn't take the keyboard from the field); Up and Down move, Tab or Enter put the one marked in, a click puts that one in, Escape closes it.</summary>
	public sealed class CodeCompletion : MonoBehaviour
	{
		/// <summary>The most words it offers at once.</summary>
		public const int Most = 8;

		/// <summary>Its width, in canvas units.</summary>
		public const float Width = 440f;

		private CodeBox box;

		private RectTransform panel;

		private TMP_FontAsset font;

		private readonly List<(Image back, TextMeshProUGUI word, TextMeshProUGUI note)> rows = new List<(Image, TextMeshProUGUI, TextMeshProUGUI)>();

		private readonly List<CodeChoice> shown = new List<CodeChoice>();

		private int picked;

		/// <summary>The words it offers now.</summary>
		public IReadOnlyList<CodeChoice> Shown => shown;

		/// <summary>Whether it is open.</summary>
		public bool Open => panel != null && panel.gameObject.activeSelf && shown.Count > 0;

		/// <summary>The word marked (Tab or Enter puts it in), or null.</summary>
		public CodeChoice? Picked => Open && picked >= 0 && picked < shown.Count ? shown[picked] : (CodeChoice?)null;

		/// <summary>Makes a box's completion list under its field's object.</summary>
		public static CodeCompletion Make(CodeBox box, RectTransform field, TMP_FontAsset font)
		{
			RectTransform holder = Ui.Node("Completion", field);
			holder.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			Canvas canvas = holder.gameObject.AddComponent<Canvas>();
			canvas.overrideSorting = true;
			canvas.sortingOrder = 30000;
			holder.gameObject.AddComponent<GraphicRaycaster>();
			holder.anchorMin = holder.anchorMax = new Vector2(0f, 1f);
			holder.pivot = new Vector2(0f, 1f);
			holder.sizeDelta = new Vector2(Width, 10f);
			CodeCompletion list = holder.gameObject.AddComponent<CodeCompletion>();
			list.box = box;
			list.font = font;
			Image back = holder.gameObject.AddComponent<Image>();
			back.sprite = StudioTheme.Current.SpriteOf("panel");
			back.type = StudioTheme.Current.Sliced("panel") ? Image.Type.Sliced : Image.Type.Simple;
			Shadow shadow = holder.gameObject.AddComponent<Shadow>();
			shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
			shadow.effectDistance = new Vector2(4f, -6f);
			VerticalLayoutGroup column = holder.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(6, 6, 6, 8);
			column.spacing = 2f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			ContentSizeFitter fit = holder.gameObject.AddComponent<ContentSizeFitter>();
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			list.panel = holder;
			holder.gameObject.SetActive(false);
			return list;
		}

		/// <summary>Shows words of a kind for the word starting at a place, its top left at a point in world space (above it when there's no room under it in the window).</summary>
		public void Show(List<CodeChoice> choices, CodeWordKind kind, int start, Vector3 at)
		{
			shown.Clear();
			shown.AddRange(choices);
			picked = 0;
			panel.gameObject.SetActive(true);
			while (rows.Count < shown.Count)
			{
				rows.Add(Row());
			}
			for (int i = 0; i < rows.Count; i++)
			{
				bool used = i < shown.Count;
				rows[i].back.gameObject.SetActive(used);
				if (!used)
				{
					continue;
				}
				CodeChoice choice = shown[i];
				rows[i].word.text = choice.Text;
				rows[i].word.color = StudioTheme.Current.ColorOf(CodeSyntax.Role(choice.Kind == CodeWordKind.Name ? CodeToken.Name : choice.Kind == CodeWordKind.Stat ? CodeToken.Stat : CodeToken.Function));
				rows[i].note.text = choice.Note ?? "";
				rows[i].note.gameObject.SetActive(!string.IsNullOrEmpty(choice.Note));
			}
			Mark();
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			Place(at);
		}

		/// <summary>Moves the mark up or down the list (round its ends).</summary>
		public void Move(int by)
		{
			if (shown.Count == 0)
			{
				return;
			}
			picked = (picked + by + shown.Count) % shown.Count;
			Mark();
		}

		/// <summary>Closes it.</summary>
		public void Hide()
		{
			shown.Clear();
			if (panel != null)
			{
				panel.gameObject.SetActive(false);
			}
		}

		/// <summary>A click on a row: puts its word in.</summary>
		public void Clicked(int index)
		{
			if (index >= 0 && index < shown.Count)
			{
				CodeChoice choice = shown[index];
				StudioSound.Play("click");
				box.Accept(choice);
			}
		}

		/// <summary>Marks the picked row.</summary>
		private void Mark()
		{
			Color tint = StudioTheme.Current.ColorOf("accent");
			tint.a = 0.3f;
			for (int i = 0; i < rows.Count; i++)
			{
				rows[i].back.color = i == picked ? tint : new Color(1f, 1f, 1f, 0f);
			}
		}

		/// <summary>Places its top left at a point in world space, kept inside the window (above the caret's line when there's no room under it).</summary>
		private void Place(Vector3 at)
		{
			Canvas root = panel.GetComponentInParent<Canvas>().rootCanvas;
			Vector3[] window = new Vector3[4];
			((RectTransform)root.transform).GetWorldCorners(window);
			float scale = panel.lossyScale.y;
			float height = LayoutUtility.GetPreferredHeight(panel) * scale;
			float width = panel.rect.width * panel.lossyScale.x;
			float x = Mathf.Clamp(at.x, window[0].x + 4f, window[2].x - width - 4f);
			float y = at.y;
			if (y - height < window[0].y + 4f)
			{
				y = at.y + height + (StudioTextField.LineSizes(box.Field.textComponent).pitch + 8f) * scale;
			}
			panel.position = new Vector3(x, y, panel.position.z);
		}

		/// <summary>A row: the word in the code font and colour of its kind, what it stands for small beside it.</summary>
		private (Image back, TextMeshProUGUI word, TextMeshProUGUI note) Row()
		{
			int index = rows.Count;
			Image back = Ui.Node("Choice", panel).gameObject.AddComponent<Image>();
			back.color = new Color(1f, 1f, 1f, 0f);
			HorizontalLayoutGroup line = back.gameObject.AddComponent<HorizontalLayoutGroup>();
			line.padding = Ui.Pad(8, 8, 3, 4);
			line.spacing = 10f;
			line.childControlWidth = true;
			line.childControlHeight = true;
			line.childForceExpandWidth = false;
			line.childForceExpandHeight = false;
			line.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI word = Ui.Text(back.transform, "", 15f, false, "text", TextAlignmentOptions.MidlineLeft);
			word.font = font;
			word.enableWordWrapping = false;
			word.richText = false;
			TextMeshProUGUI note = Ui.Text(back.transform, "", 14f, false, "muted", TextAlignmentOptions.MidlineLeft);
			note.enableWordWrapping = false;
			note.overflowMode = TextOverflowModes.Ellipsis;
			note.richText = false;
			Ui.Size(note, flexibleWidth: 1f).minWidth = 0f;
			CodeChoiceRow row = back.gameObject.AddComponent<CodeChoiceRow>();
			row.List = this;
			row.Index = index;
			return (back, word, note);
		}
	}

	/// <summary>A row of a completion list: a press puts its word in; it takes no selection (not a Selectable), so the field keeps the keyboard, and it takes the drag so the press doesn't select the field's text.</summary>
	public sealed class CodeChoiceRow : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler
	{
		/// <summary>Its list.</summary>
		public CodeCompletion List;

		/// <summary>Its place in the list.</summary>
		public int Index;

		/// <summary>Puts its word in.</summary>
		public void OnPointerDown(PointerEventData eventData)
		{
			List?.Clicked(Index);
		}

		/// <summary>Taken, so the field's own click doesn't move its caret.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
		}

		/// <summary>Taken, so the press doesn't drag a selection in the field.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
		}

		/// <summary>Taken, so the press doesn't drag a selection in the field.</summary>
		public void OnDrag(PointerEventData eventData)
		{
		}
	}
}
