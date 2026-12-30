using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Lays a line of the ability out as large readable text that wraps like a paragraph (FlowLayout): its literal words as text, its slots as chips (the theme's button, coloured by what they are: what it does, numbers, statuses and kinds of damage, how it looks), a slot that only shows (the caster's name) as bold text; chips that changed pulse; extra pieces (a following effect's take-out button, "+ and then...") put in where asked.</summary>
	public static class SentenceView
	{
		/// <summary>The sentence's text size, when it has the room.</summary>
		public const float TextSize = 22f;

		/// <summary>A chip's height at the sentence's text size.</summary>
		public const float ChipHeight = 40f;

		/// <summary>How far above a chip's middle the middle of its face sits (Kenney's buttons have a raised edge along their bottom), in canvas units.</summary>
		public const float FaceLift = 2f;

		/// <summary>How far below a box's middle a text's baseline goes so its capitals sit centred, as a share of the text size.</summary>
		public const float BaselineDrop = 0.33f;

		/// <summary>How far below a box's middle a text of this size puts its baseline.</summary>
		public static float Drop(float size)
		{
			return Mathf.Round(size * BaselineDrop);
		}

		/// <summary>A chip's height (and a line's) for a text size.</summary>
		public static float HeightFor(float size)
		{
			return Mathf.Round(size * ChipHeight / TextSize);
		}

		/// <summary>Sets a text on its baseline: the baseline at its box's middle whatever letters it has (so every word, punctuation mark and chip label of a line can share one); the box is moved down by Drop to centre the capitals.</summary>
		public static void OnBaseline(TextMeshProUGUI text)
		{
			text.alignment = text.alignment == TextAlignmentOptions.Center || text.alignment == TextAlignmentOptions.Midline || text.alignment == TextAlignmentOptions.Baseline ? TextAlignmentOptions.Baseline : TextAlignmentOptions.BaselineLeft;
		}

		/// <summary>A flowing line under a parent, its pieces made by fill.</summary>
		public static FlowLayout Flow(Transform parent, string name = "Line")
		{
			RectTransform node = Ui.Node(name, parent);
			FlowLayout flow = node.gameObject.AddComponent<FlowLayout>();
			flow.wordGap = 7f;
			flow.lineGap = 6f;
			flow.childAlignment = TextAnchor.UpperLeft;
			return flow;
		}

		/// <summary>Lays parts out into a flowing line: literal words as text, slots as chips calling clicked with the part and the chip (pulsing when their key is in pulse), each following effect's take-out button after its clause's last slot when remove is given.</summary>
		public static Dictionary<string, RectTransform> Fill(FlowLayout flow, IReadOnlyList<LinePart> parts, Action<LinePart, RectTransform> clicked, ICollection<string> pulse = null, Action<int> remove = null, float size = TextSize)
		{
			Dictionary<string, RectTransform> chips = new Dictionary<string, RectTransform>();
			Dictionary<int, int> lastOfClause = new Dictionary<int, int>();
			for (int i = 0; i < parts.Count; i++)
			{
				if (parts[i].Slot != null && parts[i].Slot.Clause > 0)
				{
					lastOfClause[parts[i].Slot.Clause] = i;
				}
			}
			bool spaceBefore = false;
			for (int i = 0; i < parts.Count; i++)
			{
				LinePart part = parts[i];
				if (part.Slot == null && part.Extra == null)
				{
					spaceBefore = Words(flow.transform, part.Text, spaceBefore, size);
					continue;
				}
				RectTransform piece;
				if (part.Editable)
				{
					LinePart picked = part;
					ThemedButton chip = Chip(flow.transform, part.Text, ColorOf(part), null, size);
					piece = (RectTransform)chip.transform;
					chip.onClick.AddListener(() => clicked?.Invoke(picked, piece));
					if (pulse != null && part.Key != null && pulse.Contains(part.Key))
					{
						ChipPulse.Begin(chip.image);
					}
				}
				else
				{
					TextMeshProUGUI text = Ui.Text(flow.transform, part.Text, size, true, "text", TextAlignmentOptions.MidlineLeft);
					text.enableWordWrapping = false;
					OnChipLine(text, size);
					piece = text.rectTransform;
				}
				Join(piece, spaceBefore, spaceBefore);
				if (part.Key != null)
				{
					chips[part.Key] = piece;
				}
				spaceBefore = false;
				if (remove != null && part.Slot != null && part.Slot.Clause > 0 && lastOfClause.TryGetValue(part.Slot.Clause, out int last) && last == i)
				{
					int clause = part.Slot.Clause;
					RectTransform cross = IconChip(flow.transform, "icon_cross", () => remove(clause), HeightFor(size));
					Join(cross, true, false);
				}
			}
			return chips;
		}

		/// <summary>Literal text as words: each word its own piece, a gap before it where the text has a space, punctuation kept with what it follows, letters of scripts written without spaces (Chinese, Japanese) each a piece the line may break before; returns whether the text ended with a space.</summary>
		public static bool Words(Transform parent, string text, bool spaceBefore, float size = TextSize)
		{
			if (string.IsNullOrEmpty(text))
			{
				return spaceBefore;
			}
			int at = 0;
			bool gap = spaceBefore;
			while (at < text.Length)
			{
				if (char.IsWhiteSpace(text[at]))
				{
					gap = true;
					at++;
					continue;
				}
				int end = at;
				if (Unspaced(text[at]))
				{
					end = at + 1;
					while (end < text.Length && char.IsPunctuation(text[end]))
					{
						end++;
					}
				}
				else
				{
					while (end < text.Length && !char.IsWhiteSpace(text[end]) && !Unspaced(text[end]))
					{
						end++;
					}
				}
				string word = text.Substring(at, end - at);
				TextMeshProUGUI piece = Ui.Text(parent, word, size, false, "text", TextAlignmentOptions.MidlineLeft);
				piece.enableWordWrapping = false;
				OnChipLine(piece, size);
				bool breakable = gap || Unspaced(text[at]) && !char.IsPunctuation(text[at]);
				Join(piece.rectTransform, gap, breakable);
				gap = false;
				at = end;
			}
			return char.IsWhiteSpace(text[text.Length - 1]);
		}

		/// <summary>Gives a text of the sentence a line's height and the chips' baseline (its box dropped as far as a chip's label sits below the face's middle, less the face's lift).</summary>
		public static void OnChipLine(TextMeshProUGUI text, float size)
		{
			OnBaseline(text);
			Ui.Size(text, -1f, HeightFor(size));
			FlowItem item = text.GetComponent<FlowItem>();
			if (item == null)
			{
				item = text.gameObject.AddComponent<FlowItem>();
			}
			item.drop = Drop(size) - FaceLift;
		}

		/// <summary>Whether a letter belongs to a script written without spaces between words.</summary>
		private static bool Unspaced(char c)
		{
			return c >= '\u2E80' && c <= '\u9FFF' || c >= '\uAC00' && c <= '\uD7AF' || c >= '\uF900' && c <= '\uFAFF' || c >= '\uFF00' && c <= '\uFFEF';
		}

		private static void Join(RectTransform piece, bool space, bool breakable)
		{
			FlowItem item = piece.GetComponent<FlowItem>();
			if (item == null)
			{
				item = piece.gameObject.AddComponent<FlowItem>();
			}
			item.space = space;
			item.breakable = breakable;
		}

		/// <summary>A chip: the theme's button sized to its label (from StudioText or the sentence), its label bold in a theme colour.</summary>
		public static ThemedButton Chip(Transform parent, string text, string color, Action click, float size = TextSize)
		{
			Image face = Ui.Image(parent, "button", null, "Chip");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.normalSprite = face.sprite;
			button.pressedSprite = StudioTheme.Current.SpriteOf("button_pressed");
			button.disabledSprite = StudioTheme.Current.SpriteOf("button_disabled");
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			ColorBlock colors = button.colors;
			colors.highlightedColor = new Color(0.9f, 0.95f, 1f, 1f);
			colors.fadeDuration = 0.05f;
			button.colors = colors;
			RectTransform box = Ui.Stretch(Ui.Node("Label box", face.transform), 12f, Drop(size), 12f, -Drop(size));
			TextMeshProUGUI label = Ui.Text(box, text, size, true, color, TextAlignmentOptions.Midline);
			label.enableWordWrapping = false;
			Ui.Stretch(label.rectTransform);
			OnBaseline(label);
			button.label = label;
			button.labelColor = label.color;
			button.disabledLabelColor = StudioTheme.Current.ColorOf("disabledText");
			button.raise = 2f;
			label.rectTransform.anchoredPosition = new Vector2(0f, button.raise);
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				click?.Invoke();
			});
			Ui.Size(face, label.GetPreferredValues(text).x + 26f, HeightFor(size));
			return button;
		}

		/// <summary>A button of the theme's button picture whose label wraps onto more lines when the row is short of room (a fix's longer words), hugging its label otherwise.</summary>
		public static ThemedButton WrapChip(Transform parent, string text, string color, Action click, float size = 19f, bool fill = false)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 0f);
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandWidth = fill;
			Image face = Ui.Image(row.transform, "button", null, "Wrapping chip");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.normalSprite = face.sprite;
			button.pressedSprite = StudioTheme.Current.SpriteOf("button_pressed");
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			VerticalLayoutGroup inside = face.gameObject.AddComponent<VerticalLayoutGroup>();
			inside.padding = Ui.Pad(12, 12, 5, 9);
			inside.childControlWidth = true;
			inside.childControlHeight = true;
			inside.childForceExpandWidth = true;
			inside.childForceExpandHeight = false;
			TextMeshProUGUI label = Ui.Text(face.transform, text, size, true, color, fill ? TextAlignmentOptions.Center : TextAlignmentOptions.Left);
			button.label = label;
			button.labelColor = label.color;
			button.raise = 0f;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				click?.Invoke();
			});
			return button;
		}

		/// <summary>A small square button showing one of the theme's icons.</summary>
		public static RectTransform IconChip(Transform parent, string icon, Action click, float side = ChipHeight)
		{
			Image face = Ui.Image(parent, "button", null, "Icon chip");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.normalSprite = face.sprite;
			button.pressedSprite = StudioTheme.Current.SpriteOf("button_pressed");
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			Image mark = Ui.Image(face.transform, icon, StudioTheme.Current.ColorOf("muted"));
			float inset = side * 0.3f;
			Ui.Stretch(mark.rectTransform, inset, inset - FaceLift, inset, inset + FaceLift);
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				click?.Invoke();
			});
			Ui.Size(face, side, side);
			return face.rectTransform;
		}

		/// <summary>The theme colour a slot's chip text has: what it does and following effects' kinds in the action colour, numbers in the number colour, statuses and kinds of damage in the status colour, how it looks in the look colour, who and where in the text colour.</summary>
		public static string ColorOf(LinePart part)
		{
			if (part.Extra != null)
			{
				return part.Extra.Field == ExtraField.Animation ? "slotLook" : "slotNumber";
			}
			switch (part.Slot?.Field)
			{
				case SlotField.Kind:
				case SlotField.Then:
					return "slotAction";
				case SlotField.Amount:
				case SlotField.Turns:
				case SlotField.Distance:
				case SlotField.Reach:
					return "slotNumber";
				case SlotField.Status:
				case SlotField.Type:
					return "slotStatus";
				default:
					return "text";
			}
		}
	}
}
