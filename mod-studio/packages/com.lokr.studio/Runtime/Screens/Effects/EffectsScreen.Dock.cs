using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The effects screen beside a tutorial's docked card (StudioPage.Docked): while the stage would be narrower than it shows a throw at (MiddleLeast), the list of effects folds to a strip reading down, unless the step points into it (+ Projectile from art…, + Effect from art…) or the modder opened it again (the page's Back stays above the strip); it opens again when the card no longer docks.</summary>
	public sealed partial class EffectsScreen
	{
		/// <summary>A tutorial's card docks beside the effects screen at once, also at a step whose part is on another page (L5-08: floating, it sat over the stage).</summary>
		public override bool DocksCard => true;

		/// <summary>The least width the stage keeps beside a docked card (a throw from one side to the other whole), in canvas units; narrower, the list folds.</summary>
		public const float MiddleLeast = 600f;

		private RectTransform sidePanel;

		private ThemedButton sideStrip;

		private float dockUnits;

		private string dockPointed;

		private bool sideOpenedByHand;

		private bool sideFolded;

		/// <summary>Whether the list of effects is folded to its strip beside a docked card.</summary>
		public bool SideFolded => sideFolded;

		/// <summary>A tutorial's card docked beside the screen (or no longer): the list folded or opened again to match (FoldSide); the page's area ends before the column as usual.</summary>
		public override bool Docked(float units, string pointed)
		{
			if (units <= 0f)
			{
				sideOpenedByHand = false;
			}
			dockUnits = units;
			dockPointed = pointed;
			FoldSide();
			return false;
		}

		/// <summary>The stage's width with the list open beside a column this wide at the window's right edge (the page's area ending before it), in canvas units.</summary>
		private float MiddleBeside(float units)
		{
			Canvas canvas = root != null ? root.GetComponentInParent<Canvas>() : null;
			Canvas top = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
			float window = top != null ? ((RectTransform)top.transform).rect.width : Ui.Reference.x;
			float width = window - StudioApp.PageMargin - Mathf.Max(StudioApp.PageMargin, units + Wider) + 2f * Wider;
			return width - ListWidth - SettingsWidth - 2f * 14f;
		}

		/// <summary>Folds the list to a strip reading down (its parts hidden, kept) while a docked card leaves the stage narrower than MiddleLeast and the step doesn't point into the list, or opens it again; a card that went while another page showed counts as gone.</summary>
		private void FoldSide()
		{
			if (sidePanel == null)
			{
				return;
			}
			if (app != null && app.RightClear <= 0f && dockUnits > 0f)
			{
				dockUnits = 0f;
				dockPointed = null;
				sideOpenedByHand = false;
			}
			RectTransform part = UiAnchors.Part(dockPointed);
			bool wanted = sideOpenedByHand || part != null && part.IsChildOf(sidePanel);
			bool fold = dockUnits > 0f && !wanted && MiddleBeside(dockUnits) < MiddleLeast;
			if (fold == sideFolded && (sideStrip != null && sideStrip.gameObject.activeSelf) == fold)
			{
				return;
			}
			sideFolded = fold;
			foreach (Transform piece in sidePanel.Cast<Transform>().ToList())
			{
				if ((sideStrip == null || piece != sideStrip.transform) && !WorkbenchUi.IsBack(piece))
				{
					piece.gameObject.SetActive(!fold);
				}
			}
			if (fold && sideStrip == null)
			{
				sideStrip = WorkbenchUi.FoldedStrip(sidePanel, StudioText.Get("effects.list.title"), null, () =>
				{
					sideOpenedByHand = true;
					FoldSide();
				});
			}
			if (sideStrip != null)
			{
				sideStrip.gameObject.SetActive(fold);
			}
			WorkbenchUi.FoldBack(sidePanel, sideStrip, fold);
			LayoutElement size = sidePanel.GetComponent<LayoutElement>();
			if (size != null)
			{
				size.preferredWidth = size.minWidth = fold ? WorkbenchUi.FoldedWidth : ListWidth;
			}
			if (root != null)
			{
				LayoutRebuilder.MarkLayoutForRebuild(root);
			}
		}
	}
}
