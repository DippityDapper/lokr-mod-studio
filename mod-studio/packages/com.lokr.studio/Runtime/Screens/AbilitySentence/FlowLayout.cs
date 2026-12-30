using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Lays its children out like the words of a paragraph: left to right, as wide as each wants, onto the next line when the width runs out (a piece that may not break before it going along with the one before), each line as tall as its tallest piece and its pieces centred on it, lined up at its left (or right, or centred: childAlignment) end; its height grows with the lines.</summary>
	public sealed class FlowLayout : LayoutGroup
	{
		/// <summary>The gap between words, in canvas units.</summary>
		public float wordGap = 8f;

		/// <summary>The gap before a piece joined without a space (a comma after a chip), in canvas units.</summary>
		public float glueGap = 2f;

		/// <summary>The gap between lines, in canvas units.</summary>
		public float lineGap = 8f;

		/// <summary>Whether it asks for the width of all its pieces on one line (a row of buttons wrapping only when it is given less), rather than for its widest piece.</summary>
		public bool OneLine;

		/// <summary>Whether a piece may be given less than it asks for (a chip whose words wrap): its least width is then its widest piece's least width, so a column narrower than its widest piece still holds it, rather than that piece's whole width.</summary>
		public bool Shrinks;

		private float height;

		/// <summary>The width it asks for: its widest piece (it wraps to whatever width it is given beyond that, so it never asks a row for the width of all its pieces on one line), or with OneLine all of them on one line, its widest piece still the least (with Shrinks, its widest piece's least width).</summary>
		public override void CalculateLayoutInputHorizontal()
		{
			base.CalculateLayoutInputHorizontal();
			float widest = 0f;
			float least = 0f;
			float all = 0f;
			for (int i = 0; i < rectChildren.Count; i++)
			{
				float wide = LayoutUtility.GetPreferredWidth(rectChildren[i]);
				widest = Mathf.Max(widest, wide);
				least = Mathf.Max(least, Shrinks ? LayoutUtility.GetMinWidth(rectChildren[i]) : wide);
				all += wide + (i > 0 ? Gap(rectChildren[i]) : 0f);
			}
			SetLayoutInputForAxis(least + padding.horizontal, (OneLine ? all : widest) + padding.horizontal, -1f, 0);
		}

		/// <summary>Whether its lines are lined up at its right end (childAlignment on the right) rather than its left.</summary>
		private bool AtRight => childAlignment == TextAnchor.UpperRight || childAlignment == TextAnchor.MiddleRight || childAlignment == TextAnchor.LowerRight;

		/// <summary>Whether each of its lines is centred in its width (childAlignment in the middle) rather than lined up at an end.</summary>
		private bool AtCentre => childAlignment == TextAnchor.UpperCenter || childAlignment == TextAnchor.MiddleCenter || childAlignment == TextAnchor.LowerCenter;

		/// <summary>The height its lines take at its width now.</summary>
		public override void CalculateLayoutInputVertical()
		{
			height = Place(false);
			SetLayoutInputForAxis(height, height, -1f, 1);
		}

		/// <summary>Places the pieces across.</summary>
		public override void SetLayoutHorizontal()
		{
			Place(true);
		}

		/// <summary>Places the pieces down (done with across).</summary>
		public override void SetLayoutVertical()
		{
			Place(true);
		}

		/// <summary>Works out the lines at the width it has (placing the pieces when told to), returning their height with the padding.</summary>
		private float Place(bool set)
		{
			float width = rectTransform.rect.width - padding.horizontal;
			List<List<RectTransform>> lines = new List<List<RectTransform>>();
			List<float> widths = new List<float>();
			List<RectTransform> line = new List<RectTransform>();
			float used = 0f;
			int i = 0;
			while (i < rectChildren.Count)
			{
				int end = i + 1;
				while (end < rectChildren.Count && !Breakable(rectChildren[end]))
				{
					end++;
				}
				float run = 0f;
				for (int k = i; k < end; k++)
				{
					run += (k == i ? 0f : Gap(rectChildren[k])) + LayoutUtility.GetPreferredWidth(rectChildren[k]);
				}
				float before = line.Count == 0 ? 0f : Gap(rectChildren[i]);
				if (line.Count > 0 && used + before + run > width + 0.5f)
				{
					lines.Add(line);
					widths.Add(used);
					line = new List<RectTransform>();
					used = 0f;
					before = 0f;
				}
				used += before + run;
				for (int k = i; k < end; k++)
				{
					line.Add(rectChildren[k]);
				}
				i = end;
			}
			if (line.Count > 0)
			{
				lines.Add(line);
				widths.Add(used);
			}
			float y = padding.top;
			for (int n = 0; n < lines.Count; n++)
			{
				float tall = 0f;
				foreach (RectTransform piece in lines[n])
				{
					tall = Mathf.Max(tall, LayoutUtility.GetPreferredHeight(piece));
				}
				if (set)
				{
					float x = padding.left + (AtRight ? Mathf.Max(0f, width - widths[n]) : AtCentre ? Mathf.Max(0f, width - widths[n]) / 2f : 0f);
					for (int k = 0; k < lines[n].Count; k++)
					{
						RectTransform piece = lines[n][k];
						if (k > 0)
						{
							x += Gap(piece);
						}
						float w = Mathf.Min(LayoutUtility.GetPreferredWidth(piece), width);
						float h = LayoutUtility.GetPreferredHeight(piece);
						SetChildAlongAxis(piece, 0, x, w);
						FlowItem item = piece.GetComponent<FlowItem>();
						SetChildAlongAxis(piece, 1, y + (tall - h) / 2f + (item != null ? item.drop : 0f), h);
						x += w;
					}
				}
				y += tall + (n + 1 < lines.Count ? lineGap : 0f);
			}
			return y + padding.bottom;
		}

		private float Gap(RectTransform piece)
		{
			FlowItem item = piece.GetComponent<FlowItem>();
			return item == null || item.space ? wordGap : glueGap;
		}

		private static bool Breakable(RectTransform piece)
		{
			FlowItem item = piece.GetComponent<FlowItem>();
			return item == null || item.breakable;
		}
	}
}
