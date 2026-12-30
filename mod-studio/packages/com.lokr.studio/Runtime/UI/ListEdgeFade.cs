using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Fades a scrolling list's words out at an edge that has more beyond it (the top once scrolled down, the bottom while more is below), so a line cut by the edge fades into what the list sits on instead of being sliced: two strips over the list's edges in the colour of a theme picture's middle (the dialog's panel, so it matches any theme), see-through toward the list's middle (EdgeRamp), shown only while their edge hides something. Any text shader works with it, as no mask softness is needed.</summary>
	public sealed class ListEdgeFade : MonoBehaviour
	{
		private ScrollRect list;

		private GameObject top;

		private GameObject bottom;

		/// <summary>The strip over the top edge.</summary>
		public GameObject Top => top;

		/// <summary>The strip over the bottom edge.</summary>
		public GameObject Bottom => bottom;

		/// <summary>Fades a list's edges into the middle of a theme role's picture (its panel), height canvas units deep; returns the fade, or null when the theme has no such picture.</summary>
		public static ListEdgeFade Add(ScrollRect list, string role, float height)
		{
			Sprite picture = StudioTheme.Current.SpriteOf(role);
			if (list == null || picture == null || picture.texture == null)
			{
				return null;
			}
			Rect whole = picture.rect;
			Sprite middle = Sprite.Create(picture.texture, new Rect(whole.x + whole.width / 2f - 2f, whole.y + whole.height / 2f - 2f, 4f, 4f), new Vector2(0.5f, 0.5f), picture.pixelsPerUnit);
			middle.name = role + " middle";
			ListEdgeFade fade = list.gameObject.AddComponent<ListEdgeFade>();
			fade.list = list;
			fade.top = Strip(list, middle, height, true);
			fade.bottom = Strip(list, middle, height, false);
			fade.Follow();
			return fade;
		}

		private void LateUpdate()
		{
			Follow();
		}

		/// <summary>Shows each strip while its edge hides some of the list.</summary>
		public void Follow()
		{
			if (list == null || list.content == null || list.viewport == null)
			{
				return;
			}
			float hidden = list.content.rect.height - list.viewport.rect.height;
			float scrolled = list.content.anchoredPosition.y;
			Show(top, hidden > 1f && scrolled > 1f);
			Show(bottom, hidden > 1f && scrolled < hidden - 1f);
		}

		private static void Show(GameObject strip, bool shown)
		{
			if (strip != null && strip.activeSelf != shown)
			{
				strip.SetActive(shown);
			}
		}

		/// <summary>A strip over the list's top or bottom edge, as wide as its viewport, under its scrollbar, catching no clicks.</summary>
		private static GameObject Strip(ScrollRect list, Sprite colour, float height, bool atTop)
		{
			RectTransform rect = Ui.Node(atTop ? "Top fade" : "Bottom fade", list.transform);
			rect.SetSiblingIndex(list.viewport.GetSiblingIndex() + 1);
			rect.anchorMin = new Vector2(0f, atTop ? 1f : 0f);
			rect.anchorMax = new Vector2(1f, atTop ? 1f : 0f);
			rect.pivot = new Vector2(0.5f, atTop ? 1f : 0f);
			rect.sizeDelta = new Vector2(0f, height);
			rect.anchoredPosition = Vector2.zero;
			Image image = rect.gameObject.AddComponent<Image>();
			image.sprite = colour;
			image.type = Image.Type.Simple;
			image.raycastTarget = false;
			rect.gameObject.AddComponent<EdgeRamp>().opaqueAtTop = atTop;
			rect.gameObject.SetActive(false);
			return rect.gameObject;
		}
	}
}
