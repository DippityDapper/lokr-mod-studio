using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The ability screen beside a tutorial's docked card (StudioPage.Docked): while the middle would be narrower than its view reads at (the advanced view's tree and parts side by side) or than its pieces ask for (so the column on the right never reaches under the card), the abilities list folds to a strip reading down, unless the step points into it (+ New ability, Copy a game ability, Sounds, Words, How enemies use it) or the modder opened it again (the page's Back stays above the strip), and then the column on the right (Save, Play it, the checks, the card) folds instead unless the step points into that; each opens again when the card no longer docks.</summary>
	public sealed partial class AbilitySentenceScreen
	{
		/// <summary>The least width the middle column keeps for the advanced view beside a docked card (its tree and the part picked side by side, the parts' chips whole), in canvas units; narrower, the list folds.</summary>
		public const float AdvancedMiddleLeast = 720f;

		/// <summary>The least width the middle column keeps for the sentence beside a docked card, in canvas units; narrower, the list folds.</summary>
		public const float SentenceMiddleLeast = 560f;

		private RectTransform sidePanel;

		private RectTransform middlePanel;

		private ThemedButton sideStrip;

		private float dockUnits;

		private string dockPointed;

		private bool sideOpenedByHand;

		private bool sideFolded;

		private ThemedButton rightStrip;

		private bool rightOpenedByHand;

		private bool rightFolded;

		/// <summary>Whether the column on the right is folded to its strip beside a docked card.</summary>
		public bool RightFolded => rightFolded;

		/// <summary>Whether the abilities list is folded to its strip beside a docked card.</summary>
		public bool SideFolded => sideFolded;

		/// <summary>A tutorial's card docked beside the screen (or no longer): the abilities list folded or opened again to match (FoldSide); the page's area ends before the column as usual.</summary>
		public override bool Docked(float units, string pointed)
		{
			if (units <= 0f)
			{
				sideOpenedByHand = false;
				rightOpenedByHand = false;
			}
			dockUnits = units;
			dockPointed = pointed;
			FoldSide();
			return false;
		}

		/// <summary>The middle column's width with the list open, beside a column this wide at the window's right edge (the page's area ending before it, as StudioApp lays it out), in canvas units.</summary>
		private float MiddleBeside(float units)
		{
			Canvas canvas = root != null ? root.GetComponentInParent<Canvas>() : null;
			Canvas top = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
			float window = top != null ? ((RectTransform)top.transform).rect.width : Ui.Reference.x;
			float right = Mathf.Max(StudioApp.PageMargin, units + Wider);
			float width = window - StudioApp.PageMargin - right + 2f * Wider;
			return width - ListWidth - CardWidth - 2f * 14f;
		}

		/// <summary>The least width the middle column's pieces ask for as last laid out (a long translation's buttons in a row), in canvas units; 0 before it was laid out.</summary>
		private float MiddleNeeds()
		{
			return middlePanel != null ? LayoutUtility.GetMinWidth(middlePanel) : 0f;
		}

		/// <summary>Looks again whether a column folds beside a docked card once the screen has been laid out (the middle's least width known only then: MiddleNeeds).</summary>
		private void FoldSideLaidOut()
		{
			if (dockUnits > 0f)
			{
				FoldSide();
			}
		}

		/// <summary>Whether the step docked beside the screen points into a column of it.</summary>
		private bool PointsInto(RectTransform column)
		{
			RectTransform part = UiAnchors.Part(dockPointed);
			return part != null && column != null && part.IsChildOf(column);
		}

		/// <summary>Folds the abilities list to a strip reading down (its other parts hidden, kept) while a docked card leaves the middle narrower than its view reads at and the step doesn't point into the list, or opens it again; a card that went while another page showed (the library) counts as gone, so the screen shown again gives back both columns.</summary>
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
				rightOpenedByHand = false;
			}
			float least = Mathf.Max(advancedView ? AdvancedMiddleLeast : SentenceMiddleLeast, MiddleNeeds());
			bool narrow = dockUnits > 0f && MiddleBeside(dockUnits) < least;
			bool sideWanted = sideOpenedByHand || PointsInto(sidePanel);
			bool rightWanted = rightOpenedByHand || PointsInto(rightColumn);
			bool side = Fold(sidePanel, ref sideStrip, ref sideFolded, narrow && !sideWanted, ListWidth, StudioText.Get("ability_screen.list.title"), () => sideOpenedByHand = true);
			bool right = Fold(rightColumn, ref rightStrip, ref rightFolded, narrow && sideWanted && !rightWanted, CardWidth, StudioText.Get("ability_screen.right.folded"), () => rightOpenedByHand = true);
			if (side || right)
			{
				Relayout();
			}
		}

		/// <summary>Folds a column to a strip reading down (its parts hidden, kept; opened returns when its strip is clicked) or opens it again at its width; whether it changed.</summary>
		private bool Fold(RectTransform column, ref ThemedButton strip, ref bool folded, bool fold, float width, string title, System.Action opened)
		{
			if (column == null || fold == folded && (strip != null && strip.gameObject.activeSelf) == fold)
			{
				return false;
			}
			folded = fold;
			foreach (Transform part in column.Cast<Transform>().ToList())
			{
				if ((strip == null || part != strip.transform) && !WorkbenchUi.IsBack(part))
				{
					part.gameObject.SetActive(!fold);
				}
			}
			if (fold && strip == null)
			{
				strip = WorkbenchUi.FoldedStrip(column, title, editor != null ? new[] { NameOrNew() } : null, () =>
				{
					opened();
					FoldSide();
				});
			}
			if (strip != null)
			{
				strip.gameObject.SetActive(fold);
			}
			WorkbenchUi.FoldBack(column, strip, fold);
			LayoutElement size = column.GetComponent<LayoutElement>();
			if (size != null)
			{
				size.preferredWidth = size.minWidth = fold ? WorkbenchUi.FoldedWidth : width;
			}
			return true;
		}
	}
}
