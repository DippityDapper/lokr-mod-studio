using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The quick fight's end banner over the stage: its title, the sentence under it and its buttons (centred on their lines), as wide as the buttons need on one line (at least Least, at most the stage's width less a margin), their lines wrapping when even that is too narrow, and always as tall as all of it takes at its width (at least LeastHeight): fitted again on the frame after the stage's width or what it says changes (a card docked beside the page, a long translation's buttons wrapping onto a second line), so the title never lies over the sentence (B8-02).</summary>
	public sealed class QuickFightBanner : UIBehaviour
	{
		/// <summary>The banner's panel (its title, sentence and buttons, top to bottom).</summary>
		public RectTransform Panel;

		/// <summary>The line of buttons.</summary>
		public FlowLayout Buttons;

		/// <summary>The least width, in canvas units.</summary>
		public float Least = 600f;

		/// <summary>The least height, in canvas units.</summary>
		public float LeastHeight = 176f;

		/// <summary>The room kept between the banner and the stage's sides, in canvas units.</summary>
		public const float Margin = 24f;

		/// <summary>The few canvas units the banner is given past its buttons' width, so a label measured a hair narrower than it draws doesn't wrap the line.</summary>
		public const float Slack = 4f;

		private float fittedWidth = -1f;

		/// <summary>Fills a banner (a rectangle anchored at the bottom middle of the stage) with a title in a colour, the sentence under it and buttons (label, click, kind, least width, name); returns its keeper, fitted now.</summary>
		public static QuickFightBanner Fill(RectTransform banner, string title, string titleColor, string sentence, IEnumerable<(string label, Action click, ButtonKind kind, float width, string name)> buttons)
		{
			VerticalLayoutGroup panel = WorkbenchUi.Panel(banner, Ui.Pad(24, 24, 12, 14), 6f, "Banner panel");
			Ui.Stretch((RectTransform)panel.transform);
			panel.childAlignment = TextAnchor.MiddleCenter;
			Ui.Text(panel.transform, title, 34f, true, titleColor, TextAlignmentOptions.Center).name = "Banner title";
			Ui.Text(panel.transform, sentence, 20f, false, "text", TextAlignmentOptions.Center).name = "Banner sentence";
			FlowLayout row = SentenceView.Flow(panel.transform, "Banner buttons");
			row.wordGap = 10f;
			row.lineGap = 8f;
			row.childAlignment = TextAnchor.UpperCenter;
			foreach ((string label, Action click, ButtonKind kind, float width, string name) in buttons)
			{
				WorkbenchUi.Small(row.transform, label, click, kind, width, 50f).name = name;
			}
			QuickFightBanner keeper = banner.GetComponent<QuickFightBanner>() ?? banner.gameObject.AddComponent<QuickFightBanner>();
			keeper.Panel = (RectTransform)panel.transform;
			keeper.Buttons = row;
			keeper.Fit();
			return keeper;
		}

		/// <summary>The width the banner takes in a stage of a width: its buttons' on one line with the panel's padding and the slack, at least Least, at most the stage's width less the margin (any width when the stage isn't laid out yet).</summary>
		public float WidthIn(float stage)
		{
			RectOffset padding = Panel != null ? Panel.GetComponent<LayoutGroup>().padding : new RectOffset();
			List<RectTransform> pieces = Buttons != null ? Buttons.transform.Cast<Transform>().OfType<RectTransform>().Where(p => p.gameObject.activeSelf).ToList() : new List<RectTransform>();
			float row = pieces.Sum(p => LayoutUtility.GetPreferredWidth(p)) + (Buttons != null ? Buttons.wordGap : 0f) * Mathf.Max(0, pieces.Count - 1);
			float most = stage > 100f ? stage - Margin : float.MaxValue;
			return Mathf.Min(most, Mathf.Max(Least, row + padding.horizontal + Slack));
		}

		/// <summary>Fits the banner to the stage's width now and to what it says at that width (its panel laid out there first: a rebuild of the banner itself, which has no layout of its own, lays nothing out, so the height was read from the panel as laid out before, one line of buttons, B8-02).</summary>
		public void Fit()
		{
			RectTransform banner = (RectTransform)transform;
			RectTransform holder = banner.parent as RectTransform;
			float stage = holder != null ? holder.rect.width : 0f;
			float width = WidthIn(stage);
			banner.sizeDelta = new Vector2(width, Mathf.Max(LeastHeight, banner.sizeDelta.y));
			if (Panel != null)
			{
				LayoutRebuilder.ForceRebuildLayoutImmediate(Panel);
			}
			banner.sizeDelta = new Vector2(width, Wanted());
			fittedWidth = stage;
		}

		/// <summary>The height what it says takes at its width now (at least LeastHeight).</summary>
		public float Wanted()
		{
			return Panel == null ? LeastHeight : Mathf.Max(LeastHeight, LayoutUtility.GetPreferredHeight(Panel));
		}

		private void LateUpdate()
		{
			Follow();
		}

		/// <summary>Fits the banner again when the stage's width changed since it was fitted, else gives it the height what it says takes now.</summary>
		public void Follow()
		{
			RectTransform banner = (RectTransform)transform;
			RectTransform holder = banner.parent as RectTransform;
			if (holder != null && Mathf.Abs(holder.rect.width - fittedWidth) > 0.5f)
			{
				Fit();
				return;
			}
			float wanted = Wanted();
			if (Mathf.Abs(banner.sizeDelta.y - wanted) > 0.5f)
			{
				banner.sizeDelta = new Vector2(banner.sizeDelta.x, wanted);
			}
		}
	}
}
