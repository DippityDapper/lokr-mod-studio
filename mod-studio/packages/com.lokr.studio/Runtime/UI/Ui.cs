using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A kind of button: which of the theme's button sprites it wears and the colour of its label.</summary>
	public enum ButtonKind
	{
		Plain,
		Primary,
		Danger,
		Go
	}

	/// <summary>Builds the program's uGUI from the theme in use (StudioTheme.Current): screens are laid out in code from these pieces, and no piece names a picture, only a theme role. Every text given to them comes from StudioText (a test fails on a text written into a screen), and none is given a width that only fits English: texts wrap, and a button's width is only its narrowest.</summary>
	public static class Ui
	{
		/// <summary>The canvas size screens are laid out for (the canvas a 1920x1080 window shows); the canvas scales to the window from it as the UI size says (UiScale), never leaving less room than this.</summary>
		public static readonly Vector2 Reference = new Vector2(1600f, 900f);

		/// <summary>The body text size.</summary>
		public const float BodySize = 24f;

		private static StudioTheme Theme => StudioTheme.Current;

		/// <summary>A screen-space canvas scaling with the window from Reference as the UI size says (StudioScaler, UiScale; in Play mode scaled at once, so what is laid out in it right away has its real size), drawn above canvases of lower order, its raycaster leaving out what a shown overlay covers (StudioRaycaster).</summary>
		public static Canvas Canvas(string name, int order)
		{
			GameObject root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(StudioScaler), typeof(StudioRaycaster));
			Canvas canvas = root.GetComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			canvas.sortingOrder = order;
			StudioScaler scaler = root.GetComponent<StudioScaler>();
			scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			scaler.referenceResolution = Reference;
			scaler.matchWidthOrHeight = 0.5f;
			if (Application.isPlaying)
			{
				scaler.Apply();
			}
			return canvas;
		}

		/// <summary>An empty rectangle under a parent.</summary>
		public static RectTransform Node(string name, Transform parent)
		{
			GameObject made = new GameObject(name, typeof(RectTransform));
			made.transform.SetParent(parent, false);
			return (RectTransform)made.transform;
		}

		/// <summary>Stretches a rectangle over its parent, inset by these margins; returns it.</summary>
		public static RectTransform Stretch(RectTransform rect, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.offsetMin = new Vector2(left, bottom);
			rect.offsetMax = new Vector2(-right, -top);
			return rect;
		}

		/// <summary>An image of a theme role's sprite (sliced when the theme gives it a border), tinted.</summary>
		public static Image Image(Transform parent, string role, Color? tint = null, string name = null)
		{
			Image image = Node(name ?? role, parent).gameObject.AddComponent<Image>();
			image.sprite = Theme.SpriteOf(role);
			image.type = Theme.Sliced(role) ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
			image.preserveAspect = !Theme.Sliced(role);
			image.color = tint ?? Color.white;
			return image;
		}

		/// <summary>A rectangle of one of the theme's colours, of that alpha.</summary>
		public static Image Fill(Transform parent, string color, float alpha = 1f, string name = "Fill")
		{
			Image image = Node(name, parent).gameObject.AddComponent<Image>();
			Color tint = Theme.ColorOf(color);
			tint.a = alpha;
			image.color = tint;
			return image;
		}

		/// <summary>A text (from StudioText, or the mod's own) in the theme's heading or body font, of a theme colour, wrapping, not catching clicks.</summary>
		public static TextMeshProUGUI Text(Transform parent, string text, float size = BodySize, bool heading = false, string color = "text", TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
		{
			TextMeshProUGUI label = Node("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
			label.font = heading ? Theme.Heading : Theme.Body;
			label.fontSize = size;
			label.color = Theme.ColorOf(color);
			label.alignment = align;
			label.enableWordWrapping = true;
			label.raycastTarget = false;
			label.text = text;
			return label;
		}

		/// <summary>A file or folder name as a text shows it within a width: kept on one line (never broken at its hyphen or in the middle of a word: a nobr tag), and when wider than the width shortened in the middle with "…", its start and its extension kept (proto-bl…ade.aseprite), the label's text with the whole name then its tooltip (Tooltip).</summary>
		public static string WholeName(TMP_Text label, string name, float width)
		{
			if (string.IsNullOrEmpty(name) || label == null)
			{
				return name ?? "";
			}
			string shown = name;
			if (width > 0f && label.GetPreferredValues(name).x > width)
			{
				string extension = System.IO.Path.GetExtension(name);
				string stem = name.Substring(0, name.Length - extension.Length);
				int keep = stem.Length - 1;
				for (; keep > 1; keep--)
				{
					int front = (keep + 1) / 2;
					shown = stem.Substring(0, front) + "…" + stem.Substring(stem.Length - (keep - front)) + extension;
					if (label.GetPreferredValues(shown).x <= width)
					{
						break;
					}
				}
			}
			string marked = label.richText ? "<nobr>" + shown + "</nobr>" : shown;
			Tooltip(label, shown == name ? (Func<string>)null : () => label != null && label.text.Contains(marked) ? label.text.Replace(marked, name) : null);
			return marked;
		}

		/// <summary>Gives a piece a tooltip (StudioTooltip) of these words (from StudioText, or the mod's own), shown when the pointer rests on it, whether it takes clicks or not; returns it.</summary>
		public static T Tooltip<T>(T piece, string text) where T : Component
		{
			return Tooltip(piece, string.IsNullOrEmpty(text) ? (Func<string>)null : () => text);
		}

		/// <summary>Gives a piece a tooltip whose words are asked each time it shows and while it does (live; null or empty: none); returns it.</summary>
		public static T Tooltip<T>(T piece, Func<string> text) where T : Component
		{
			if (piece != null)
			{
				Source(piece.gameObject).Words = text;
			}
			return piece;
		}

		/// <summary>Tooltip, for a piece given by its object.</summary>
		public static void Tooltip(GameObject piece, string text)
		{
			Tooltip(piece != null ? piece.transform : null, text);
		}

		/// <summary>Tooltip with live words, for a piece given by its object.</summary>
		public static void Tooltip(GameObject piece, Func<string> text)
		{
			Tooltip(piece != null ? piece.transform : null, text);
		}

		/// <summary>Gives a button why it is off (live, from StudioText; null or empty: no reason), its tooltip only while it isn't interactable, in place of its own tooltip words (Tooltip) while it is; works over a disabled button, which takes no clicks; returns it.</summary>
		public static T WhyDisabled<T>(T button, Func<string> why) where T : Selectable
		{
			if (button != null)
			{
				TooltipSource source = Source(button.gameObject);
				source.Button = button;
				source.WhyOff = why;
			}
			return button;
		}

		/// <summary>The tooltip words of an object, made when it has none.</summary>
		private static TooltipSource Source(GameObject piece)
		{
			TooltipSource source = piece.GetComponent<TooltipSource>();
			return source != null ? source : piece.AddComponent<TooltipSource>();
		}

		/// <summary>A column laying its children out top to bottom, each as wide as it is.</summary>
		public static VerticalLayoutGroup Column(Transform parent, float spacing = 12f, RectOffset padding = null, string name = "Column")
		{
			VerticalLayoutGroup column = Node(name, parent).gameObject.AddComponent<VerticalLayoutGroup>();
			column.spacing = spacing;
			column.padding = padding ?? new RectOffset();
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			column.childAlignment = TextAnchor.UpperLeft;
			return column;
		}

		/// <summary>A row laying its children out left to right, centred on its middle.</summary>
		public static HorizontalLayoutGroup Row(Transform parent, float spacing = 12f, RectOffset padding = null, string name = "Row")
		{
			HorizontalLayoutGroup row = Node(name, parent).gameObject.AddComponent<HorizontalLayoutGroup>();
			row.spacing = spacing;
			row.padding = padding ?? new RectOffset();
			row.childControlWidth = true;
			row.childControlHeight = true;
			row.childForceExpandWidth = false;
			row.childForceExpandHeight = false;
			row.childAlignment = TextAnchor.MiddleLeft;
			return row;
		}

		/// <summary>Gives a piece the sizes a layout uses (a negative one is left to the layout); returns its layout element.</summary>
		public static LayoutElement Size(Component piece, float width = -1f, float height = -1f, float flexibleWidth = -1f, float flexibleHeight = -1f)
		{
			LayoutElement element = piece.GetComponent<LayoutElement>();
			if (element == null)
			{
				element = piece.gameObject.AddComponent<LayoutElement>();
			}
			element.preferredWidth = width;
			element.preferredHeight = height;
			element.flexibleWidth = flexibleWidth;
			element.flexibleHeight = flexibleHeight;
			return element;
		}

		/// <summary>An empty piece taking the width a row has left (pushing what follows it to the row's right end), without making the row any taller.</summary>
		public static RectTransform Space(Transform parent)
		{
			RectTransform space = Node("Space", parent);
			Size(space, flexibleWidth: 1f);
			return space;
		}

		/// <summary>Padding of these margins.</summary>
		public static RectOffset Pad(int left, int right, int top, int bottom)
		{
			return new RectOffset(left, right, top, bottom);
		}

		/// <summary>The narrowest a button fitting its label gets, in canvas units.</summary>
		public const float ButtonMinWidth = 150f;

		/// <summary>A button of a kind with a label (from StudioText), clicking with the theme's click sound; as wide as its label needs, at least width (by default ButtonMinWidth), so a longer translation widens it, and never squeezed narrower by a row short of room.</summary>
		public static ThemedButton Button(Transform parent, string text, Action click, ButtonKind kind = ButtonKind.Plain, float width = -1f)
		{
			string role = kind == ButtonKind.Primary ? "button_primary" : kind == ButtonKind.Danger ? "button_danger" : kind == ButtonKind.Go ? "button_go" : "button";
			Image face = Image(parent, role, null, "Button " + text);
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.kind = kind;
			button.targetGraphic = face;
			button.normalSprite = face.sprite;
			button.pressedSprite = Theme.SpriteOf(role + "_pressed");
			button.disabledSprite = Theme.SpriteOf("button_disabled");
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			ColorBlock colors = button.colors;
			colors.normalColor = Color.white;
			colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
			colors.pressedColor = Color.white;
			colors.selectedColor = Color.white;
			colors.disabledColor = Color.white;
			colors.fadeDuration = 0.05f;
			button.colors = colors;
			TextMeshProUGUI label = Text(face.transform, text, 22f, true, kind == ButtonKind.Plain ? "text" : "onBackground", TextAlignmentOptions.Center);
			label.enableWordWrapping = false;
			Stretch(label.rectTransform, 14f, 4f, 14f, 6f);
			button.label = label;
			button.labelColor = label.color;
			button.disabledLabelColor = Theme.ColorOf("disabledText");
			label.rectTransform.anchoredPosition = new Vector2(0f, button.raise);
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				click?.Invoke();
			});
			float wide = Mathf.Max(width < 0f ? ButtonMinWidth : width, label.preferredWidth + 56f);
			Size(face, wide, 56f).minWidth = wide;
			return button;
		}

		/// <summary>The size of an icon beside a button's label, in canvas units.</summary>
		public const float ButtonIconSize = 26f;

		/// <summary>Puts the theme's picture of a role (a gear, a folder) just left of a button's label, in its label's colour, the button widened to hold it and the two centred on its face together; the picture moves with the label as the button is pressed. Returns it, or null when the theme has no such picture (the button stays as it was).</summary>
		public static Image ButtonIcon(ThemedButton button, string role)
		{
			Sprite sprite = Theme.SpriteOf(role);
			if (button == null || button.label == null || sprite == null)
			{
				return null;
			}
			const float gap = 6f;
			Image icon = Image(button.label.transform, role, button.label.color, "Icon");
			icon.raycastTarget = false;
			RectTransform rect = icon.rectTransform;
			rect.anchorMin = new Vector2(0f, 0.5f);
			rect.anchorMax = new Vector2(0f, 0.5f);
			rect.pivot = new Vector2(1f, 0.5f);
			rect.sizeDelta = new Vector2(ButtonIconSize, ButtonIconSize);
			RectTransform label = button.label.rectTransform;
			label.offsetMin += new Vector2(ButtonIconSize + gap, 0f);
			LayoutElement size = button.GetComponent<LayoutElement>();
			float spare = 0f;
			if (size != null)
			{
				size.preferredWidth += ButtonIconSize + gap;
				size.minWidth = Mathf.Max(size.minWidth, size.preferredWidth);
				spare = Mathf.Max(0f, size.preferredWidth - label.offsetMin.x + label.offsetMax.x - button.label.GetPreferredValues(button.label.text).x);
			}
			button.label.alignment = TextAlignmentOptions.MidlineLeft;
			button.label.margin = new Vector4(spare / 2f, 0f, 0f, 0f);
			rect.anchoredPosition = new Vector2(spare / 2f - gap, 0f);
			return icon;
		}

		/// <summary>A one-line text field in the theme's input sprite (its focused sprite while typing), showing a hint (from StudioText, ending in "…" when longer than the field) while empty, calling changed as it is edited.</summary>
		public static TMP_InputField TextField(Transform parent, string hint, string value, Action<string> changed)
		{
			RectTransform root = Node("Text field", parent);
			root.gameObject.SetActive(false);
			Image back = root.gameObject.AddComponent<Image>();
			back.sprite = Theme.SpriteOf("input");
			back.type = Theme.Sliced("input") ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
			RectTransform area = Stretch(Node("Text area", root), 16f, 6f, 16f, 6f);
			area.gameObject.AddComponent<RectMask2D>();
			TextMeshProUGUI placeholder = Text(area, hint, BodySize, false, "muted", TextAlignmentOptions.MidlineLeft);
			placeholder.enableWordWrapping = false;
			placeholder.overflowMode = TextOverflowModes.Ellipsis;
			Stretch(placeholder.rectTransform);
			TextMeshProUGUI shown = Text(area, "", BodySize, false, "text", TextAlignmentOptions.MidlineLeft);
			shown.enableWordWrapping = false;
			Stretch(shown.rectTransform);
			TMP_InputField field = root.gameObject.AddComponent<StudioTextField>();
			field.targetGraphic = back;
			field.textViewport = area;
			field.textComponent = shown;
			field.placeholder = placeholder;
			field.fontAsset = Theme.Body;
			field.pointSize = BodySize;
			field.caretWidth = 2;
			field.customCaretColor = true;
			field.caretColor = Theme.ColorOf("text");
			Color selection = Theme.ColorOf("accent");
			selection.a = 0.35f;
			field.selectionColor = selection;
			field.text = value ?? "";
			field.onValueChanged.AddListener(text => changed?.Invoke(text));
			field.onSelect.AddListener(text => back.sprite = Theme.SpriteOf("input_focused"));
			field.onDeselect.AddListener(text => back.sprite = Theme.SpriteOf("input"));
			Size(field, height: 56f, flexibleWidth: 1f);
			root.gameObject.SetActive(true);
			return field;
		}

		/// <summary>Gives a text field the keyboard as soon as it shows, so what is typed goes straight in (a picker's search box, a dialog's first field); returns it. Outside Play mode it does nothing.</summary>
		public static TMP_InputField Focus(TMP_InputField field)
		{
			if (field != null && Application.isPlaying && field.GetComponent<FocusWhenShown>() == null)
			{
				field.gameObject.AddComponent<FocusWhenShown>();
			}
			return field;
		}

		/// <summary>A card (the theme's card sprite) laying its children out top to bottom inside a padding.</summary>
		public static VerticalLayoutGroup Card(Transform parent, RectOffset padding = null, float spacing = 6f, string role = "card")
		{
			Image back = Image(parent, role, null, "Card");
			VerticalLayoutGroup column = back.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = padding ?? Pad(22, 22, 16, 18);
			column.spacing = spacing;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			return column;
		}

		/// <summary>What a role's picked picture is called: the role with this after it (card_picked).</summary>
		public const string PickedSuffix = "_picked";

		/// <summary>Shows a card, row or face of a theme role picked or not: picked, the theme's picked picture of its role (card_picked, or pickedRole's when given) untinted, or when the theme has none its own picture tinted toward the accent by strength; not picked, its role's own picture untinted.</summary>
		public static void Picked(Image image, bool picked, float strength = 0.3f, string pickedRole = null)
		{
			if (image == null)
			{
				return;
			}
			string role = image.sprite == null ? null : image.sprite.name.EndsWith(PickedSuffix, StringComparison.Ordinal) ? image.sprite.name.Substring(0, image.sprite.name.Length - PickedSuffix.Length) : image.sprite.name;
			string drawnRole = pickedRole ?? (role == null ? null : role + PickedSuffix);
			bool drawn = drawnRole != null && Theme.HasSprite(drawnRole);
			if (drawn && picked)
			{
				image.sprite = Theme.SpriteOf(drawnRole);
			}
			else if (drawn && pickedRole == null)
			{
				image.sprite = Theme.SpriteOf(role);
			}
			image.color = picked && !drawn ? Color.Lerp(Color.white, Theme.ColorOf("accent"), strength) : Color.white;
		}

		/// <summary>The theme colour role a text over a fill of this colour reads best in: the background's light words (onBackground) or the shade's dark ones, whichever contrasts more with it (a number on a hex or badge of any colour).</summary>
		public static string TextOn(Color fill)
		{
			return StudioTheme.Contrast(Theme.ColorOf("onBackground"), fill) >= StudioTheme.Contrast(Theme.ColorOf("shade"), fill) ? "onBackground" : "shade";
		}

		/// <summary>A scrolling list: its content (returned in content) lays its children out top to bottom and grows with them; the theme's scrollbar shows only when they don't fit, the lines kept clear of it as they come and go (ListViewportFit).</summary>
		public static ScrollRect List(Transform parent, out RectTransform content, float spacing = 10f)
		{
			RectTransform root = Node("List", parent);
			ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();
			RectTransform viewport = Stretch(Node("Viewport", root));
			Image catcher = viewport.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			viewport.gameObject.AddComponent<RectMask2D>();
			content = Node("Content", viewport);
			content.anchorMin = new Vector2(0f, 1f);
			content.anchorMax = new Vector2(1f, 1f);
			content.pivot = new Vector2(0.5f, 1f);
			content.sizeDelta = Vector2.zero;
			content.anchoredPosition = Vector2.zero;
			VerticalLayoutGroup column = content.gameObject.AddComponent<VerticalLayoutGroup>();
			column.spacing = spacing;
			column.padding = Pad(0, 0, 0, 6);
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			RectTransform bar = Node("Scrollbar", root);
			bar.anchorMin = new Vector2(1f, 0f);
			bar.anchorMax = new Vector2(1f, 1f);
			bar.pivot = new Vector2(1f, 0.5f);
			bar.sizeDelta = new Vector2(16f, 0f);
			bar.anchoredPosition = Vector2.zero;
			Image track = bar.gameObject.AddComponent<Image>();
			track.sprite = Theme.SpriteOf("scroll_track");
			track.type = UnityEngine.UI.Image.Type.Sliced;
			track.pixelsPerUnitMultiplier = 2f;
			RectTransform slide = Stretch(Node("Sliding area", bar));
			RectTransform handle = Node("Handle", slide);
			handle.offsetMin = Vector2.zero;
			handle.offsetMax = Vector2.zero;
			Image knob = handle.gameObject.AddComponent<Image>();
			knob.sprite = Theme.SpriteOf("scroll_handle");
			knob.type = UnityEngine.UI.Image.Type.Sliced;
			knob.pixelsPerUnitMultiplier = 2f;
			Scrollbar scrollbar = bar.gameObject.AddComponent<Scrollbar>();
			scrollbar.handleRect = handle;
			scrollbar.targetGraphic = knob;
			scrollbar.direction = Scrollbar.Direction.BottomToTop;
			scroll.viewport = viewport;
			scroll.content = content;
			scroll.horizontal = false;
			scroll.vertical = true;
			scroll.movementType = ScrollRect.MovementType.Clamped;
			scroll.scrollSensitivity = 40f;
			scroll.verticalScrollbar = scrollbar;
			scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
			scroll.verticalScrollbarSpacing = 10f;
			ListViewportFit.Watch(scroll);
			return scroll;
		}
	}
}
