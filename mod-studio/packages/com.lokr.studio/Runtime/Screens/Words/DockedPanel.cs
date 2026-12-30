using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A panel docked at the right edge of a screen, over its right column, leaving the stage beside it in view (so a sound or a word shows on the stage as it is changed): a heading with Close and a scrolling column its owner fills, and fills again when what it shows changes. One at a time on a screen: opening another closes the one there.</summary>
	public sealed class DockedPanel : MonoBehaviour
	{
		/// <summary>Its width, in canvas units.</summary>
		public const float Width = 500f;

		/// <summary>How far below the workbench's top it starts when the status line is one line: under its top bar (with Save and Send) and its status line (WorkbenchTop gives it as laid out).</summary>
		public const float WorkbenchPanelTop = 54f + 8f + WorkbenchPage.StatusHeight + 8f;

		/// <summary>How far below a workbench page's top a panel starts: under its status line as laid out (it grows when its texts wrap).</summary>
		public static float WorkbenchTop(WorkbenchPage page)
		{
			return page == null ? WorkbenchPanelTop : Mathf.Max(WorkbenchPanelTop, page.StatusBottom + 8f);
		}

		/// <summary>Its width on the workbench: the stats column's it covers, so the stage and its buttons stay whole.</summary>
		public const float WorkbenchWidth = WorkbenchPage.RightWidth;

		/// <summary>Its width on the ability screen: the card column's it covers, so the sentence and the stage stay whole.</summary>
		public const float AbilityWidth = AbilitySentenceScreen.CardWidth;

		/// <summary>How deep its column's words fade out at an edge with more beyond it (ListEdgeFade), in canvas units, so a line the edge cuts fades into the panel instead of being sliced under what stays over the column.</summary>
		public const float EdgeFade = 22f;

		/// <summary>How far below the ability screen's top it starts: under the right column's Save.</summary>
		public const float AbilityPanelTop = 56f + 12f;

		private Action<RectTransform> fill;

		private ScrollRect scroll;

		private bool filled;

		/// <summary>The column its owner fills.</summary>
		public RectTransform Content { get; private set; }

		/// <summary>Its heading.</summary>
		public TextMeshProUGUI Heading { get; private set; }

		/// <summary>What it shows (the panel's own name, for captures and tests).</summary>
		public string Kind { get; private set; }

		/// <summary>Raised when it closes.</summary>
		public event Action Closed;

		/// <summary>Opens a panel of a kind over a screen's rectangle (its root), top canvas units below its top (leaving the screen's own top bar and Save in reach), its heading the title, fill laying out its column, head (when given) laying out once what stays under the heading over the column as it scrolls (a control of the program's own, such as its volume); the panel already open there closed first.</summary>
		public static DockedPanel Open(RectTransform over, string kind, string title, Action<RectTransform> fill, float top = 0f, float width = Width, Action<RectTransform> head = null)
		{
			foreach (DockedPanel open in over.GetComponentsInChildren<DockedPanel>(true))
			{
				open.Close();
			}
			Image back = UiAnchors.Register("panel.docked", Ui.Image(over, "panel", null, "Docked panel " + kind));
			back.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			RectTransform rect = back.rectTransform;
			rect.anchorMin = new Vector2(1f, 0f);
			rect.anchorMax = new Vector2(1f, 1f);
			rect.pivot = new Vector2(1f, 0.5f);
			rect.offsetMin = new Vector2(-width, 0f);
			rect.offsetMax = new Vector2(0f, -top);
			DockedPanel panel = back.gameObject.AddComponent<DockedPanel>();
			panel.Kind = kind;
			panel.fill = fill;
			VerticalLayoutGroup column = back.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(20, 14, 14, 16);
			column.spacing = 10f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			HorizontalLayoutGroup heading = Ui.Row(back.transform, 10f, null, "Heading");
			heading.childAlignment = TextAnchor.MiddleLeft;
			panel.Heading = Ui.Text(heading.transform, title, 24f, true, "text", TextAlignmentOptions.MidlineLeft);
			TextLines.Name(panel.Heading, 2);
			Ui.Size(panel.Heading, flexibleWidth: 1f).minWidth = 0f;
			WorkbenchUi.Small(heading.transform, StudioText.Get("common.close"), panel.Close, ButtonKind.Plain, 90f, 44f);
			if (head != null)
			{
				VerticalLayoutGroup kept = Ui.Column(back.transform, 6f, Ui.Pad(0, 26, 0, 0), "Panel head");
				head((RectTransform)kept.transform);
			}
			panel.scroll = Ui.List(back.transform, out RectTransform content, 10f);
			Ui.Size(panel.scroll, flexibleHeight: 1f);
			panel.scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			panel.scroll.viewport.offsetMax = new Vector2(-26f, 0f);
			ListEdgeFade.Add(panel.scroll, "panel", EdgeFade);
			panel.Content = content;
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 2, 0, 8);
			panel.Refill();
			StudioEvents.Raise("panel.shown", ("panel", kind));
			return panel;
		}

		/// <summary>The panel of a kind open over a screen's rectangle, or null.</summary>
		public static DockedPanel Find(RectTransform over, string kind)
		{
			if (over == null)
			{
				return null;
			}
			foreach (DockedPanel open in over.GetComponentsInChildren<DockedPanel>(false))
			{
				if (open.Kind == kind)
				{
					return open;
				}
			}
			return null;
		}

		/// <summary>Lays its column out again from what it shows now, keeping where it was scrolled to as a distance from its top (so the part the modder changed stays where it was while a part above or below it grows or shrinks), kept inside the column's new length.</summary>
		public void Refill()
		{
			if (Content == null)
			{
				return;
			}
			float at = scroll != null && filled ? Content.anchoredPosition.y : 0f;
			filled = true;
			for (int i = Content.childCount - 1; i >= 0; i--)
			{
				GameObject child = Content.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(child);
				}
				else
				{
					DestroyImmediate(child);
				}
			}
			fill?.Invoke(Content);
			LayoutRebuilder.ForceRebuildLayoutImmediate(Content);
			if (scroll != null)
			{
				scroll.StopMovement();
				float most = scroll.viewport != null ? Mathf.Max(0f, Content.rect.height - scroll.viewport.rect.height) : 0f;
				Content.anchoredPosition = new Vector2(Content.anchoredPosition.x, Mathf.Clamp(at, 0f, most));
			}
		}

		/// <summary>How far its column is scrolled down from its top, in canvas units.</summary>
		public float Scrolled => Content != null ? Content.anchoredPosition.y : 0f;

		/// <summary>Closes it.</summary>
		public void Close()
		{
			if (this == null)
			{
				return;
			}
			Content = null;
			gameObject.SetActive(false);
			Closed?.Invoke();
			if (Application.isPlaying)
			{
				Destroy(gameObject);
			}
			else
			{
				DestroyImmediate(gameObject);
			}
		}
	}
}
