using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A one-line sentence about something named ("{name} is saved"): the words around the name always whole, and only the name shortened with "…" when the line is short of room, in any language's order of words. Three labels in a row (the words before the name, the name, the words after it), read as one sentence: the spaces at the parts' ends keep their width, and a shortened name takes only the width of what it shows, so the words after it follow its "…" with no gap. The name's label keeps the whole name, for the tooltip shown over a text cut short.</summary>
	public sealed class NameLine : HorizontalLayoutGroup
	{
		/// <summary>What stands for the name in a sentence while it is split.</summary>
		public const string Marker = "\u0001";

		/// <summary>The words before the name.</summary>
		public TextMeshProUGUI Before;

		/// <summary>The name, shortened with "…" when the line is short of room.</summary>
		public TextMeshProUGUI Name;

		/// <summary>The words after the name.</summary>
		public TextMeshProUGUI After;

		/// <summary>The sentence as shown in full.</summary>
		public string Text => Before.text + Name.text + After.text;

		/// <summary>A name line under a parent, its labels in the theme's body or heading font of a size and colour, along the middle of the row.</summary>
		public static NameLine Make(Transform parent, float size, bool heading = false, string color = "text", string objectName = "Name line")
		{
			NameLine line = Ui.Node(objectName, parent).gameObject.AddComponent<NameLine>();
			line.spacing = 0f;
			line.padding = new RectOffset();
			line.childControlWidth = true;
			line.childControlHeight = true;
			line.childForceExpandWidth = false;
			line.childForceExpandHeight = false;
			line.childAlignment = TextAnchor.MiddleLeft;
			line.Before = Part(line.transform, size, heading, color, "Before");
			line.Name = Part(line.transform, size, heading, color, "Name");
			line.After = Part(line.transform, size, heading, color, "After");
			Ui.Space(line.transform);
			return line;
		}

		private static TextMeshProUGUI Part(Transform row, float size, bool heading, string color, string objectName)
		{
			TextMeshProUGUI part = Ui.Text(row, "", size, heading, color, TextAlignmentOptions.Left);
			part.name = objectName;
			part.enableWordWrapping = false;
			part.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(part, flexibleWidth: 0f);
			return part;
		}

		/// <summary>Shows a sentence holding Marker where the name goes, the name put there (shortened when the line is short of room); a sentence without the marker is shown whole, shortened at its end.</summary>
		public void Show(string marked, string value)
		{
			int at = (marked ?? "").IndexOf(Marker, StringComparison.Ordinal);
			if (at < 0)
			{
				Set(Before, "", false);
				Set(Name, marked ?? "", true);
				Set(After, "", false);
				return;
			}
			Set(Before, Hard(marked.Substring(0, at)), false);
			Set(Name, value ?? "", true);
			Set(After, Hard(marked.Substring(at + Marker.Length).Replace(Marker, value ?? "")), false);
		}

		/// <summary>Shows a plain text (no name in it), shortened at its end when the line is short of room.</summary>
		public void Show(string text)
		{
			Show(text, null);
		}

		/// <summary>Sets the colour of the whole line.</summary>
		public void Tint(Color color)
		{
			Before.color = color;
			Name.color = color;
			After.color = color;
		}

		/// <summary>Lays the parts out along the row, then closes a shortened name up to the width of what it shows (TMP's "…" ending, as TMP drew it: Shown), the words after it moved up beside it.</summary>
		public override void SetLayoutHorizontal()
		{
			base.SetLayoutHorizontal();
			CloseUp();
		}

		private void CloseUp()
		{
			if (Name == null || !Name.gameObject.activeSelf || string.IsNullOrEmpty(Name.text))
			{
				return;
			}
			RectTransform rect = Name.rectTransform;
			float room = rect.rect.width;
			if (room + 0.5f >= Width(Name, Name.text))
			{
				return;
			}
			float wide = Mathf.Min(room, Shortened(Name, Name.text, room));
			float left = rect.anchoredPosition.x - room * rect.pivot.x;
			SetChildAlongAxis(rect, 0, left, wide);
			if (After != null && After.gameObject.activeSelf)
			{
				SetChildAlongAxis(After.rectTransform, 0, left + Shown(Name, wide) + spacing, After.rectTransform.rect.width);
			}
		}

		/// <summary>The width a label cut with "…" shows at a width: from its left edge to the end of the "…" TMP drew there (moved back over the spaces before it: TidyEllipsis), so what follows it can close up whatever letters TMP kept; the width itself when nothing was cut.</summary>
		public static float Shown(TMP_Text label, float width)
		{
			label.ForceMeshUpdate();
			TMP_TextInfo info = label.textInfo;
			if (!label.isTextTruncated || info == null || info.characterCount == 0)
			{
				return width;
			}
			for (int i = Mathf.Min(info.characterCount, info.characterInfo.Length) - 1; i >= 0; i--)
			{
				if (info.characterInfo[i].isVisible)
				{
					float right = info.characterInfo[i].xAdvance - TidyEllipsis.Gap(label);
					return Mathf.Clamp(right - label.rectTransform.rect.xMin, 0f, width);
				}
			}
			return width;
		}

		/// <summary>The width a text takes on one line in a label's font and size, the spaces at its end included (TMP leaves them out of its preferred width, so the gap after "saved as " was lost).</summary>
		public static float Width(TMP_Text label, string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return 0f;
			}
			if (!char.IsWhiteSpace(text[text.Length - 1]))
			{
				return label.GetPreferredValues(text).x;
			}
			return label.GetPreferredValues(text + "|").x - label.GetPreferredValues("|").x;
		}

		/// <summary>The width of a text cut with "…" to fit a room as TMP cuts it (the longest start that fits with "…" after it), a hair over, so TMP's own cut in that width keeps the same letters.</summary>
		private static float Shortened(TMP_Text label, string text, float room)
		{
			float best = label.GetPreferredValues("…").x;
			int low = 1;
			int high = text.Length - 1;
			while (low <= high)
			{
				int keep = (low + high) / 2;
				float wide = label.GetPreferredValues(text.Substring(0, keep) + "…").x;
				if (wide + 0.5f <= room)
				{
					best = wide;
					low = keep + 1;
				}
				else
				{
					high = keep - 1;
				}
			}
			return best + 0.5f;
		}

		/// <summary>A sentence with a name shortened with "…" so the whole sentence fits a width on one line in a label's font and size (a button's words, where three labels can't go): sentence makes the sentence for a name as shown; the whole sentence when it fits or no label is given.</summary>
		public static string Fit(TMP_Text label, float width, string value, Func<string, string> sentence)
		{
			string whole = sentence(value ?? "");
			if (label == null || string.IsNullOrEmpty(value) || label.GetPreferredValues(whole).x <= width)
			{
				return whole;
			}
			string best = sentence("…");
			int low = 1;
			int high = value.Length - 1;
			while (low <= high)
			{
				int keep = (low + high) / 2;
				string tried = sentence(value.Substring(0, keep).TrimEnd() + "…");
				if (label.GetPreferredValues(tried).x <= width)
				{
					best = tried;
					low = keep + 1;
				}
				else
				{
					high = keep - 1;
				}
			}
			return best;
		}

		private static void Set(TextMeshProUGUI part, string text, bool shrinks)
		{
			part.text = text;
			part.gameObject.SetActive(text.Length > 0);
			LayoutElement size = part.GetComponent<LayoutElement>();
			float wide = text.Length == 0 ? 0f : Width(part, text) + 1f;
			size.preferredWidth = wide;
			size.minWidth = shrinks ? 0f : wide;
		}

		/// <summary>The spaces at a part's ends made non-breaking, so the gap between the words and the name keeps its width.</summary>
		private static string Hard(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return text ?? "";
			}
			int start = 0;
			while (start < text.Length && text[start] == ' ')
			{
				start++;
			}
			int end = text.Length;
			while (end > start && text[end - 1] == ' ')
			{
				end--;
			}
			return new string('\u00a0', start) + text.Substring(start, end - start) + new string('\u00a0', text.Length - end);
		}
	}
}
