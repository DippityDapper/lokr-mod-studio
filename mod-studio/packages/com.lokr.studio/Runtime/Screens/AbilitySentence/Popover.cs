using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A small panel opened under a chip of the sentence, over the screen (a click beside it closes it): a title with a close button, then what fill lays in it (a list of choices, a stepper); placed under the chip, or above it when there's no room below, and kept inside the screen (its scrolling lists shortened when it is taller than the screen: FitInside).</summary>
	public sealed class Popover
	{
		/// <summary>The popover's width, in canvas units.</summary>
		public const float Width = 400f;

		private readonly RectTransform catcher;

		private readonly RectTransform panel;

		private RectTransform layer;

		private static readonly List<Popover> opened = new List<Popover>();

		private Popover(RectTransform catcher, RectTransform panel)
		{
			this.catcher = catcher;
			this.panel = panel;
		}

		/// <summary>Shows what it shows again after the ability changed (a stepper's value and meaning), or null.</summary>
		public Action Refresh;

		/// <summary>Raised when it closes.</summary>
		public event Action Closed;

		/// <summary>Whether it is open.</summary>
		public bool Open => panel != null && panel.gameObject.activeSelf;

		/// <summary>Its panel, where its pieces are.</summary>
		public RectTransform Panel => panel;

		/// <summary>Opens a popover in a layer (covering the screen), under a chip, titled, its pieces laid in by fill.</summary>
		public static Popover Show(RectTransform layer, RectTransform chip, string title, Action<Popover, RectTransform> fill, float width = Width)
		{
			RectTransform catcher = OverlayBlock.On(Ui.Stretch(Ui.Node("Popover catcher", layer)));
			Image clear = catcher.gameObject.AddComponent<Image>();
			clear.color = Color.clear;
			Image back = UiAnchors.Register("popover", Ui.Image(layer, "panel", null, "Popover"));
			Shadow shadow = back.gameObject.AddComponent<Shadow>();
			shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
			shadow.effectDistance = new Vector2(5f, -7f);
			RectTransform panel = back.rectTransform;
			panel.anchorMin = new Vector2(0.5f, 0.5f);
			panel.anchorMax = new Vector2(0.5f, 0.5f);
			panel.pivot = new Vector2(0f, 1f);
			panel.sizeDelta = new Vector2(width, 100f);
			VerticalLayoutGroup column = back.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(20, 20, 14, 20);
			column.spacing = 8f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			ContentSizeFitter fit = back.gameObject.AddComponent<ContentSizeFitter>();
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			Popover popover = new Popover(catcher, panel);
			opened.Add(popover);
			catcher.gameObject.AddComponent<Button>().onClick.AddListener(popover.Close);
			HorizontalLayoutGroup head = Ui.Row(panel, 8f);
			TextMeshProUGUI heading = Ui.Text(head.transform, title, 21f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(heading, flexibleWidth: 1f);
			RectTransform close = SentenceView.IconChip(head.transform, "icon_cross", popover.Close);
			LayoutElement closeSize = Ui.Size(close, 40f, 40f);
			closeSize.minWidth = 40f;
			closeSize.minHeight = 40f;
			fill(popover, panel);
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			popover.FitInside(layer);
			popover.layer = layer;
			popover.Anchor = chip;
			popover.Follow();
			Canvas.willRenderCanvases += popover.Follow;
			return popover;
		}

		/// <summary>The least height a scrolling list of a popover keeps when FitInside shortens it.</summary>
		public const float LeastList = 150f;

		/// <summary>Shortens its scrolling lists (the tallest first, each down to LeastList) when it is taller than the layer, so a popover of many rows (a status's: the game's statuses, then the mod's own) fits on the screen whole, its title and its last buttons in sight.</summary>
		public void FitInside(RectTransform layer)
		{
			float over = panel.rect.height - (layer.rect.height - 8f);
			if (over <= 0f)
			{
				return;
			}
			foreach (LayoutElement list in panel.GetComponentsInChildren<ScrollRect>(true).Select(l => l.GetComponent<LayoutElement>()).Where(l => l != null && l.preferredHeight > LeastList).OrderByDescending(l => l.preferredHeight).ToList())
			{
				float taken = Mathf.Min(over, list.preferredHeight - LeastList);
				list.preferredHeight -= taken;
				over -= taken;
				if (over <= 0f)
				{
					break;
				}
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
		}

		/// <summary>The chip it opens under (the screen gives it the new chip when the sentence is laid out again).</summary>
		public RectTransform Anchor { get; set; }

		/// <summary>What it keeps clear of when it opens beside its chip (a panel the chip lies in, so its edge and words stay in sight), or null: the chip.</summary>
		public RectTransform Side { get; set; }

		/// <summary>Puts it under its chip again, each time the canvases are laid out (so it stays under the chip whatever the window's size).</summary>
		public void Follow()
		{
			if (panel == null || layer == null || !panel.gameObject.activeSelf)
			{
				Canvas.willRenderCanvases -= Follow;
				return;
			}
			Place(layer, Anchor != null ? Anchor : null);
		}

		/// <summary>Puts the panel under the chip (above it when there's no room below, beside it when there's room neither below nor above, so a tall popover never lies over what it opened from), inside the layer; once placed by a chip it keeps its top and left where they were against that chip, so typing in it (a search narrowing its list) or a change behind it doesn't move it about.</summary>
		private void Place(RectTransform layer, RectTransform chip)
		{
			Rect area = layer.rect;
			Vector2 size = panel.rect.size;
			Vector3[] corners = new Vector3[4];
			Vector2 below = new Vector2(area.center.x - size.x / 2f, area.center.y);
			Vector2 above = below;
			Vector2 beside = below;
			bool sideways = false;
			float chipBottom = 0f;
			float chipLeft = 0f;
			if (chip != null)
			{
				chip.GetWorldCorners(corners);
				Vector2 bottomLeft = layer.InverseTransformPoint(corners[0]);
				Vector2 topLeft = layer.InverseTransformPoint(corners[1]);
				Vector2 topRight = layer.InverseTransformPoint(corners[2]);
				chipBottom = bottomLeft.y;
				chipLeft = bottomLeft.x;
				below = new Vector2(bottomLeft.x, bottomLeft.y - 6f);
				above = new Vector2(topLeft.x, topLeft.y + 6f + size.y);
				if (below.y - size.y < area.yMin + 4f && above.y > area.yMax - 4f)
				{
					float middle = (topLeft.y + bottomLeft.y) / 2f + size.y / 2f;
					float right = topRight.x;
					float left = topLeft.x;
					if (Side != null)
					{
						Side.GetWorldCorners(corners);
						left = Mathf.Min(left, layer.InverseTransformPoint(corners[1]).x);
						right = Mathf.Max(right, layer.InverseTransformPoint(corners[2]).x);
					}
					if (right + 6f + size.x <= area.xMax - 4f)
					{
						beside = new Vector2(right + 6f, middle);
						sideways = true;
					}
					else if (left - 6f - size.x >= area.xMin + 4f)
					{
						beside = new Vector2(left - 6f - size.x, middle);
						sideways = true;
					}
				}
			}
			Vector2 at = sideways ? beside : below.y - size.y >= area.yMin + 4f ? below : above;
			if (chip != null && keptTop.HasValue)
			{
				at.y = chipBottom + keptTop.Value;
				at.x = chipLeft + keptLeft;
			}
			at.x = Mathf.Clamp(at.x, area.xMin + 4f, area.xMax - size.x - 4f);
			at.y = Mathf.Clamp(at.y, area.yMin + size.y + 4f, area.yMax - 4f);
			if (chip != null && !keptTop.HasValue && size.y > 1f)
			{
				keptTop = at.y - chipBottom;
				keptLeft = at.x - chipLeft;
			}
			panel.anchoredPosition = at - area.center;
		}

		private float? keptTop;

		private float keptLeft;

		/// <summary>Closes the popover opened last that is still open (Escape does, before a dialog's Cancel: a popover in a dialog closes first); whether there was one.</summary>
		public static bool CloseTop()
		{
			opened.RemoveAll(p => !p.Open);
			if (opened.Count == 0)
			{
				return false;
			}
			opened[opened.Count - 1].Close();
			return true;
		}

		/// <summary>Closes it.</summary>
		public void Close()
		{
			opened.Remove(this);
			if (catcher == null || panel == null || !panel.gameObject.activeSelf)
			{
				return;
			}
			Canvas.willRenderCanvases -= Follow;
			catcher.gameObject.SetActive(false);
			panel.gameObject.SetActive(false);
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(catcher.gameObject);
				UnityEngine.Object.Destroy(panel.gameObject);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(catcher.gameObject);
				UnityEngine.Object.DestroyImmediate(panel.gameObject);
			}
			Closed?.Invoke();
		}

		/// <summary>A list of choices: each a row button (its label, with a short line under it when given), the current one marked; picking one calls picked and closes the popover.</summary>
		public static void Choices(Popover popover, RectTransform panel, IReadOnlyList<(string label, string note, bool current, Action pick)> choices, float most = 480f)
		{
			Choices(popover, panel, choices, most, null, 0);
		}

		/// <summary>A list of choices as Choices lays it, with a search box over it when search names its hint: the keyboard in it as it opens, typing narrowing the rows at once to those whose label or line holds every word typed (SearchWords; the last keepLast rows, ways to make one of one's own, always shown), the current one marked and the list brought to it as it opens; the list keeps its height while it narrows, so nothing under the pointer moves.</summary>
		public static void Choices(Popover popover, RectTransform panel, IReadOnlyList<(string label, string note, bool current, Action pick)> choices, float most, string search, int keepLast)
		{
			Transform holder = panel;
			float tall = 0f;
			foreach ((string label, string note, bool current, Action pick) in choices)
			{
				tall += string.IsNullOrEmpty(note) ? 50f : 72f;
			}
			List<(GameObject row, string label, string note)> rows = new List<(GameObject, string, string)>();
			TextMeshProUGUI none = null;
			TMP_InputField field = null;
			if (search != null)
			{
				field = UiAnchors.Register("popover.search", Ui.TextField(panel, search, "", typed =>
				{
					int shown = 0;
					for (int i = 0; i < rows.Count; i++)
					{
						bool on = i >= rows.Count - keepLast || SearchWords.Matches(typed, rows[i].label, rows[i].note);
						rows[i].row.SetActive(on);
						shown += on && i < rows.Count - keepLast ? 1 : 0;
					}
					if (none != null)
					{
						none.text = shown == 0 ? StudioText.Get("popover.none_found", ("search", (typed ?? "").Trim())) : "";
						none.gameObject.SetActive(none.text.Length > 0);
					}
				}));
				field.name = "Choice search";
			}
			ScrollRect scroll = null;
			if (tall > most)
			{
				scroll = Ui.List(panel, out RectTransform content, 4f);
				Ui.Size(scroll, height: most);
				holder = content;
			}
			if (search != null)
			{
				none = Ui.Text(holder, "", 17f, false, "muted");
				none.name = "No choice found";
				none.gameObject.SetActive(false);
			}
			RectTransform marked = null;
			foreach ((string label, string note, bool current, Action pick) in choices)
			{
				Image face = Ui.Image(holder, current ? "input_focused" : "input", null, "Choice");
				rows.Add((face.gameObject, label, note));
				marked = current && marked == null ? face.rectTransform : marked;
				ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
				button.targetGraphic = face;
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
				words.padding = Ui.Pad(14, 14, 7, 9);
				words.spacing = 0f;
				words.childControlWidth = true;
				words.childControlHeight = true;
				words.childForceExpandWidth = true;
				words.childForceExpandHeight = false;
				Ui.Text(face.transform, label, 21f, true, current ? "slotNumber" : "text");
				if (!string.IsNullOrEmpty(note))
				{
					Ui.Text(face.transform, note, 17f, false, "muted");
				}
				Action chosen = pick;
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					popover.Close();
					chosen?.Invoke();
				});
			}
			if (scroll != null && marked != null)
			{
				ScrollPlace.Keep(scroll, 0f, null, marked);
			}
			if (field != null)
			{
				Ui.Focus(field);
			}
		}

		/// <summary>A stepper for a number: − and + either side of its value in words (on one line, set smaller to fit between them), and what the number means under it; value and meaning are asked again after each step (step is given -1 or +1 and says whether it moved).</summary>
		public static void Stepper(Popover popover, RectTransform panel, Func<string> value, Func<string> meaning, Func<int, bool> step, Func<int, bool> canStep)
		{
			HorizontalLayoutGroup row = Ui.Row(panel, 10f);
			ThemedButton less = SentenceView.Chip(row.transform, StudioText.Get("ability_screen.minus"), "text", null);
			TextMeshProUGUI shown = Ui.Text(row.transform, value(), 24f, true, "slotNumber", TextAlignmentOptions.Center);
			shown.enableWordWrapping = false;
			shown.enableAutoSizing = true;
			shown.fontSizeMin = 14f;
			shown.fontSizeMax = 24f;
			shown.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement shownSize = Ui.Size(shown, flexibleWidth: 1f);
			shownSize.minWidth = 0f;
			shownSize.minHeight = shownSize.preferredHeight = SentenceView.ChipHeight;
			ThemedButton more = SentenceView.Chip(row.transform, StudioText.Get("ability_screen.plus"), "text", null);
			Ui.Size(less, 64f, SentenceView.ChipHeight);
			Ui.Size(more, 64f, SentenceView.ChipHeight);
			Ui.WhyDisabled(less, () => StudioText.Sentence(StudioText.Get("ability_screen.why.least", ("value", value()))));
			Ui.WhyDisabled(more, () => StudioText.Sentence(StudioText.Get("ability_screen.why.most", ("value", value()))));
			TextMeshProUGUI said = Ui.Text(panel, meaning(), 18f, false, "muted");
			Action refresh = () =>
			{
				if (shown == null)
				{
					return;
				}
				shown.text = value();
				said.text = meaning();
				less.interactable = canStep(-1);
				more.interactable = canStep(1);
			};
			popover.Refresh = refresh;
			less.onClick.AddListener(() =>
			{
				if (step(-1))
				{
					refresh();
				}
			});
			more.onClick.AddListener(() =>
			{
				if (step(1))
				{
					refresh();
				}
			});
			refresh();
		}
	}
}
