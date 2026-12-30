using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Lays out a lead (a name and what is said under it) and what goes with it (a row of buttons): side by side, the lead taking the width the other leaves, while the lead keeps the width it needs there (its own preferred width, the widest of its measured parts, or leadWidth when given, so cards of a list all choose alike); else the other goes under the lead, at its left end (or its right end), so a long name or a long translation gets the whole width instead of being squeezed into a narrow column. Side by side, each is placed up, down or in the middle of the row by childAlignment; its height follows.</summary>
	public sealed class SideOrUnder : LayoutGroup
	{
		/// <summary>The gap between the two side by side, in canvas units.</summary>
		public float spacing = 16f;

		/// <summary>The gap between the lead and the other under it, in canvas units.</summary>
		public float lineGap = 8f;

		/// <summary>The width the lead must keep beside the other, in canvas units; negative for its own preferred width.</summary>
		public float leadWidth = -1f;

		/// <summary>The parts of the lead whose widest one-line width it needs beside the other (a name and the line under it, not a long path that may wrap); none: the lead's own preferred width.</summary>
		public RectTransform[] measured;

		/// <summary>Whether the other goes at the right end when under the lead.</summary>
		public bool underRight;

		/// <summary>Whether the other takes the whole width when under the lead (a row with a gap pushing its last piece to the right end), rather than its preferred width.</summary>
		public bool otherFills;

		/// <summary>Whether the other is under the lead now (as last laid out).</summary>
		public bool Stacked { get; private set; }

		/// <summary>A lead-and-other layout under a parent, its pieces to be added in that order.</summary>
		public static SideOrUnder Make(Transform parent, float spacing = 16f, float lineGap = 8f, string name = "Side or under")
		{
			SideOrUnder layout = Ui.Node(name, parent).gameObject.AddComponent<SideOrUnder>();
			layout.spacing = spacing;
			layout.lineGap = lineGap;
			layout.childAlignment = TextAnchor.UpperLeft;
			return layout;
		}

		private RectTransform Lead => rectChildren.Count > 0 ? rectChildren[0] : null;

		private RectTransform Other => rectChildren.Count > 1 ? rectChildren[1] : null;

		/// <summary>The width it asks for: both side by side; the least, whichever of the two is wider (they can be stacked).</summary>
		public override void CalculateLayoutInputHorizontal()
		{
			base.CalculateLayoutInputHorizontal();
			RectTransform lead = Lead;
			RectTransform other = Other;
			float least = Mathf.Max(lead != null ? LayoutUtility.GetMinWidth(lead) : 0f, other != null ? LayoutUtility.GetMinWidth(other) : 0f);
			float wanted = (lead != null ? LayoutUtility.GetPreferredWidth(lead) : 0f) + (other != null ? spacing + LayoutUtility.GetPreferredWidth(other) : 0f);
			SetLayoutInputForAxis(least + padding.horizontal, Mathf.Max(least, wanted) + padding.horizontal, 1f, 0);
		}

		/// <summary>The height at its width now: the taller of the two side by side, or both stacked.</summary>
		public override void CalculateLayoutInputVertical()
		{
			Decide();
			float height = Heights(out float _, out float _);
			SetLayoutInputForAxis(height + padding.vertical, height + padding.vertical, -1f, 1);
		}

		/// <summary>Places the two across.</summary>
		public override void SetLayoutHorizontal()
		{
			Decide();
			RectTransform lead = Lead;
			RectTransform other = Other;
			float inner = Mathf.Max(0f, rectTransform.rect.width - padding.horizontal);
			float otherWidth = other == null ? 0f : Stacked && otherFills ? inner : Mathf.Min(LayoutUtility.GetPreferredWidth(other), inner);
			if (lead != null)
			{
				SetChildAlongAxis(lead, 0, padding.left, Stacked || other == null ? inner : Mathf.Max(0f, inner - spacing - otherWidth));
			}
			if (other != null)
			{
				float x = Stacked ? (underRight ? inner - otherWidth : 0f) : inner - otherWidth;
				SetChildAlongAxis(other, 0, padding.left + x, otherWidth);
			}
		}

		/// <summary>Places the two down.</summary>
		public override void SetLayoutVertical()
		{
			RectTransform lead = Lead;
			RectTransform other = Other;
			float height = Heights(out float leadHeight, out float otherHeight);
			float down = childAlignment == TextAnchor.LowerLeft || childAlignment == TextAnchor.LowerCenter || childAlignment == TextAnchor.LowerRight ? 1f : childAlignment == TextAnchor.MiddleLeft || childAlignment == TextAnchor.MiddleCenter || childAlignment == TextAnchor.MiddleRight ? 0.5f : 0f;
			if (lead != null)
			{
				SetChildAlongAxis(lead, 1, padding.top + (Stacked ? 0f : (height - leadHeight) * down), leadHeight);
			}
			if (other != null)
			{
				SetChildAlongAxis(other, 1, padding.top + (Stacked ? leadHeight + lineGap : (height - otherHeight) * down), otherHeight);
			}
		}

		/// <summary>Whether the other must go under the lead at the width it has now.</summary>
		private void Decide()
		{
			RectTransform lead = Lead;
			RectTransform other = Other;
			if (lead == null || other == null)
			{
				Stacked = false;
				return;
			}
			float inner = rectTransform.rect.width - padding.horizontal;
			float needed = leadWidth >= 0f ? leadWidth : measured != null && measured.Length > 0 ? measured.Where(m => m != null && m.gameObject.activeSelf).Select(m => LayoutUtility.GetPreferredWidth(m)).DefaultIfEmpty(0f).Max() : LayoutUtility.GetPreferredWidth(lead);
			Stacked = needed + spacing + LayoutUtility.GetPreferredWidth(other) > inner + 0.5f;
		}

		private float Heights(out float leadHeight, out float otherHeight)
		{
			RectTransform lead = Lead;
			RectTransform other = Other;
			leadHeight = lead != null ? LayoutUtility.GetPreferredHeight(lead) : 0f;
			otherHeight = other != null ? LayoutUtility.GetPreferredHeight(other) : 0f;
			if (other == null)
			{
				return leadHeight;
			}
			return Stacked ? leadHeight + lineGap + otherHeight : Mathf.Max(leadHeight, otherHeight);
		}
	}
}
