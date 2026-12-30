using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench beside a tutorial's docked card (StudioPage.Docked): its top bar and status line keep the window's whole width (the card's column starts under them, DockHead); the row of the body, the stage and the stats, the abilities strip, a panel over the stats and the problems list end before the column; and while the stage would then be narrower than its heading's buttons need, one side column folds to its strip for the tutorial (the body, unless the step points into it or the modder opened it by hand; then the stats), never changing the folds the modder chose; all as it was once the card no longer docks.</summary>
	public sealed partial class WorkbenchPage
	{
		/// <summary>The side column a docked card folds for the tutorial.</summary>
		public enum DockSide
		{
			/// <summary>None.</summary>
			None,

			/// <summary>The body and animations.</summary>
			Body,

			/// <summary>The stats.</summary>
			Stats
		}

		/// <summary>The anchors of the parts in the body column (a step pointing at one keeps the column open).</summary>
		public static readonly string[] BodyAnchors = { "workbench.body.change", "workbench.animations", "workbench.art.size", "workbench.timing" };

		/// <summary>The anchors of the parts in the stats column.</summary>
		public static readonly string[] StatsAnchors = { "workbench.stats" };

		/// <summary>The workbench's right margin, from the window's edge, in canvas units (Build lays it 24 in from the window).</summary>
		public const float RightMargin = 24f;

		private float dockClear;

		private string dockPointed;

		private DockSide dockFolds;

		private DockSide dockOpened;

		private RectTransform stageHead;

		/// <summary>The side column folded for a docked card now.</summary>
		public DockSide DockFolds => dockFolds;

		/// <summary>The top bar and the status line: they keep the window's whole width while a tutorial's card is docked, its column starting under them.</summary>
		public override RectTransform DockHead => statusRow;

		/// <summary>A tutorial's card docked beside the workbench (or no longer): the rows under the head end before its column and a side column folds while the stage needs the room (DockLayout); the workbench keeps the column clear itself.</summary>
		public override bool Docked(float units, string pointed)
		{
			if (units <= 0f)
			{
				dockOpened = DockSide.None;
			}
			dockClear = Mathf.Max(0f, units);
			dockPointed = pointed;
			DockLayout();
			return true;
		}

		/// <summary>How far in from the workbench's right edge the rows under its head end while a card is docked, in canvas units (0 while none is).</summary>
		private float DockPad => Mathf.Max(0f, dockClear - RightMargin);

		/// <summary>Whether the body column shows folded now: as the modder folded it, or for a docked card.</summary>
		private bool BodyShownFolded => bodyFolded || dockFolds == DockSide.Body;

		/// <summary>Whether the stats column shows folded now: as the modder folded it, or for a docked card.</summary>
		private bool StatsShownFolded => statsFolded || dockFolds == DockSide.Stats;

		/// <summary>The body column's fold or open button: a column folded for a docked card opens (the other one folding in its place while the stage needs it), else the modder's own fold changes.</summary>
		private void ToggleBody()
		{
			if (dockFolds == DockSide.Body && !bodyFolded)
			{
				dockOpened = DockSide.Body;
				DockLayout();
				return;
			}
			bodyFolded = !bodyFolded;
			FillBody();
			DockLayout();
		}

		/// <summary>The stats column's fold or open button, as ToggleBody.</summary>
		private void ToggleStats()
		{
			if (dockFolds == DockSide.Stats && !statsFolded)
			{
				dockOpened = DockSide.Stats;
				DockLayout();
				return;
			}
			statsFolded = !statsFolded;
			FillStats();
			DockLayout();
		}

		/// <summary>The stage's width beside a docked card with the side columns as the modder left them, in canvas units.</summary>
		private float StageBesideCard()
		{
			float width = root != null ? root.rect.width : Ui.Reference.x - 2f * RightMargin;
			float body = bodyFolded ? WorkbenchUi.FoldedWidth : LeftWidth;
			float stats = statsFolded ? WorkbenchUi.FoldedWidth : RightWidth;
			HorizontalLayoutGroup row = middle != null ? middle.GetComponent<HorizontalLayoutGroup>() : null;
			float spacing = row != null ? row.spacing : 12f;
			return width - DockPad - body - stats - 2f * spacing;
		}

		/// <summary>The least width the stage needs for its heading's buttons and its tools whole (each as wide as its label), in canvas units.</summary>
		public float StageNeeds()
		{
			float heading = 0f;
			if (stageHead != null)
			{
				HorizontalLayoutGroup row = stageHead.GetComponent<HorizontalLayoutGroup>();
				Transform more = stageHead.parent != null ? stageHead.parent.Find(stageHead.name + " more") : null;
				ThemedButton[] buttons = stageHead.Cast<Transform>().Concat(more != null ? more.Cast<Transform>() : Enumerable.Empty<Transform>()).Select(t => t.GetComponent<ThemedButton>()).Where(b => b != null).ToArray();
				heading = buttons.Sum(b => b.GetComponent<LayoutElement>().preferredWidth) + (row != null ? row.spacing : 10f) * Mathf.Max(0, buttons.Length - 1);
			}
			RectTransform tools = UiAnchors.Find("stage.tools");
			float toolsWide = tools != null && view != null && tools.IsChildOf(view.transform.parent) ? LayoutUtility.GetPreferredWidth(tools) + 16f : 0f;
			return Mathf.Max(heading, toolsWide) + 2f * 12f + 8f;
		}

		/// <summary>The side column to fold for a docked card: as it is while the workbench isn't laid out yet (its width unknown: DockRecheck asks again once it is, A4-26); none while none is docked, the stage has the room, Bigger stage hides both or the guide arranges the columns; else the body unless the step points into it or the modder opened it, then the stats unless the same holds for them.</summary>
		private DockSide WantedDockFold()
		{
			if (dockClear > 0f && root != null && root.rect.width < 1f)
			{
				return dockFolds;
			}
			if (dockClear <= 0f || WideStage || session.Guiding || StageBesideCard() >= StageNeeds())
			{
				return DockSide.None;
			}
			bool bodyWanted = BodyAnchors.Contains(dockPointed) || dockOpened == DockSide.Body;
			bool statsWanted = StatsAnchors.Contains(dockPointed) || dockOpened == DockSide.Stats;
			if (!bodyFolded && !bodyWanted)
			{
				return DockSide.Body;
			}
			if (!statsFolded && !statsWanted)
			{
				return DockSide.Stats;
			}
			return DockSide.None;
		}

		/// <summary>Lays the rows under the head out beside the docked card's column (or across the whole width again) and folds or opens the side column the card asks for.</summary>
		private void DockLayout()
		{
			if (root == null || middle == null)
			{
				return;
			}
			int pad = Mathf.RoundToInt(DockPad);
			HorizontalLayoutGroup row = middle.GetComponent<HorizontalLayoutGroup>();
			if (row != null && row.padding.right != pad)
			{
				row.padding = new RectOffset(row.padding.left, pad, row.padding.top, row.padding.bottom);
			}
			KeepBesideCard();
			DockSide fold = WantedDockFold();
			if (fold != dockFolds)
			{
				DockSide was = dockFolds;
				dockFolds = fold;
				if (was == DockSide.Body || fold == DockSide.Body)
				{
					FillBody();
				}
				if (was == DockSide.Stats || fold == DockSide.Stats)
				{
					FillStats();
				}
			}
			LayoutRebuilder.MarkLayoutForRebuild(root);
		}

		/// <summary>Ends what lies over the workbench's right end under the head (the abilities strip's panel, a panel over the stats, the problems list) before a docked card's column.</summary>
		private void KeepBesideCard()
		{
			float pad = DockPad;
			if (bottom != null)
			{
				foreach (RectTransform strip in bottom)
				{
					strip.offsetMax = new Vector2(-pad, strip.offsetMax.y);
				}
			}
			if (middle == null)
			{
				return;
			}
			foreach (DockedPanel panel in middle.GetComponentsInChildren<DockedPanel>(true))
			{
				RectTransform rect = (RectTransform)panel.transform;
				float width = rect.offsetMax.x - rect.offsetMin.x;
				rect.offsetMax = new Vector2(-pad, rect.offsetMax.y);
				rect.offsetMin = new Vector2(-pad - width, rect.offsetMin.y);
			}
			if (problemsBox != null)
			{
				problemsBox.anchoredPosition = new Vector2(-Mathf.Max(ProblemsRight, pad), problemsBox.anchoredPosition.y);
			}
		}

		/// <summary>How far in from the workbench's right edge the problems list ends (under the pill), in canvas units.</summary>
		public const float ProblemsRight = 250f;
	}

	/// <summary>Asks the workbench again which side column a docked card folds once its width is known or changes (A4-26: built before it was laid out, coming back from Timing and points, it folded Body and animations for no reason).</summary>
	public sealed class DockRecheck : MonoBehaviour
	{
		/// <summary>What runs when the width changes.</summary>
		public System.Action Changed;

		private float width = -1f;

		private void LateUpdate()
		{
			float now = ((RectTransform)transform).rect.width;
			if (Mathf.Abs(now - width) > 1f)
			{
				width = now;
				Changed?.Invoke();
			}
		}
	}

	/// <summary>Keeps a row's words and buttons whole when it is short of room for all of them side by side (a heading beside a docked tutorial card's column, a long translation): its last pieces go to a line of their own under it, at its right end (the fewest that make the room, in their order; that line wrapping onto another when even it is short of room), and come back once the row has the room again (or, while allowed says no, at once); a heading's words count at the width they read whole at their least size (they shrink to fit before any button moves: TMP's auto size), a flexible gap at nothing.</summary>
	public sealed class HeadingWrap : MonoBehaviour
	{
		/// <summary>The room a row must have past what its pieces need before moved ones come back, in canvas units (so they don't jump back and forth at the edge).</summary>
		public const float Slack = 12f;

		private RectTransform head;

		private RectTransform more;

		private RectTransform[] movable;

		private TMP_Text title;

		private int moved;

		private System.Func<bool> allowed;

		/// <summary>Whether some of the last pieces stand on their own line now.</summary>
		public bool Wrapped => moved > 0;

		/// <summary>How many of the last pieces stand on their own line now.</summary>
		public int Moved => moved;

		/// <summary>The line under the row the moved pieces stand on.</summary>
		public RectTransform More => more;

		/// <summary>Watches a row (its buttons each as wide as their labels ask), moving its last pieces given (in their order) to a line under it, of a height, while allowed (null: always) says so and the row is too short for every piece; title (may be null) is the row's words, counted whole.</summary>
		public static HeadingWrap On(HorizontalLayoutGroup row, Component[] last, float height, System.Func<bool> allowed, TMP_Text title = null)
		{
			HeadingWrap wrap = row.gameObject.AddComponent<HeadingWrap>();
			wrap.head = (RectTransform)row.transform;
			wrap.movable = last.Where(p => p != null).Select(p => (RectTransform)p.transform).ToArray();
			wrap.allowed = allowed;
			wrap.title = title;
			FlowLayout line = SentenceView.Flow(row.transform.parent, row.name + " more");
			line.OneLine = true;
			line.wordGap = row.spacing;
			line.lineGap = 6f;
			line.childAlignment = TextAnchor.MiddleRight;
			line.padding = new RectOffset(row.padding.left, row.padding.right, 0, 0);
			line.gameObject.AddComponent<LayoutElement>().minHeight = height;
			line.transform.SetSiblingIndex(row.transform.GetSiblingIndex() + 1);
			wrap.more = (RectTransform)line.transform;
			wrap.more.gameObject.SetActive(false);
			return wrap;
		}

		/// <summary>The width a title's words take whole at their least size, in canvas units.</summary>
		public static float TitleWidth(TMP_Text title)
		{
			if (title == null || string.IsNullOrEmpty(title.text))
			{
				return 0f;
			}
			float whole = title.GetPreferredValues(title.text).x;
			return title.enableAutoSizing && title.fontSizeMax > 0f ? Mathf.Ceil(whole * title.fontSizeMin / title.fontSizeMax) + 2f : whole;
		}

		private float[] widths;

		private float rest;

		private int restCount;

		private string titleText;

		private float titleLeast = -1f;

		private float titleMost = -1f;

		private TMP_FontAsset titleFont;

		private float titleWidth;

		/// <summary>The title's TitleWidth, measured again only when its words, sizes or font change.</summary>
		private float TitleWords()
		{
			if (title.text != titleText || !Mathf.Approximately(title.fontSizeMin, titleLeast) || !Mathf.Approximately(title.fontSizeMax, titleMost) || title.font != titleFont)
			{
				titleText = title.text;
				titleLeast = title.fontSizeMin;
				titleMost = title.fontSizeMax;
				titleFont = title.font;
				titleWidth = TitleWidth(title);
			}
			return titleWidth;
		}

		/// <summary>The width a piece of the row takes: the title's words whole, a flexible gap or a hidden piece nothing, anything else its preferred width.</summary>
		private float Width(RectTransform piece)
		{
			if (!piece.gameObject.activeSelf)
			{
				return 0f;
			}
			if (title != null && piece == title.transform)
			{
				return TitleWords();
			}
			LayoutElement size = piece.GetComponent<LayoutElement>();
			if (size != null && size.flexibleWidth > 0f && piece.GetComponent<ThemedButton>() == null && piece.GetComponent<LayoutGroup>() == null && piece.GetComponent<TMP_Text>() == null)
			{
				return 0f;
			}
			return LayoutUtility.GetPreferredWidth(piece);
		}

		/// <summary>The width the row needs with its last away movable pieces moved under it, in canvas units.</summary>
		public float Needs(int away)
		{
			Measure();
			return Measured(away);
		}

		/// <summary>Measures the row once for a frame: each movable piece's width in their order (-1: hidden or gone) and what the row's other shown pieces take together.</summary>
		private void Measure()
		{
			if (widths == null || widths.Length != movable.Length)
			{
				widths = new float[movable.Length];
			}
			rest = 0f;
			restCount = 0;
			for (int i = 0; i < head.childCount; i++)
			{
				RectTransform piece = (RectTransform)head.GetChild(i);
				if (piece.gameObject.activeSelf && System.Array.IndexOf(movable, piece) < 0)
				{
					rest += Width(piece);
					restCount++;
				}
			}
			for (int i = 0; i < movable.Length; i++)
			{
				RectTransform piece = movable[i];
				widths[i] = piece != null && piece.gameObject.activeSelf ? Width(piece) : -1f;
			}
		}

		/// <summary>Needs from the widths Measure took.</summary>
		private float Measured(int away)
		{
			HorizontalLayoutGroup row = head.GetComponent<HorizontalLayoutGroup>();
			float sum = rest;
			int count = restCount;
			for (int i = 0; i < movable.Length - away; i++)
			{
				if (widths[i] >= 0f)
				{
					sum += widths[i];
					count++;
				}
			}
			return sum + row.spacing * Mathf.Max(0, count - 1) + row.padding.horizontal;
		}

		private void LateUpdate()
		{
			if (head == null || more == null || head.rect.width < 1f)
			{
				return;
			}
			int wanted = 0;
			if (allowed == null || allowed())
			{
				float width = head.rect.width;
				wanted = movable.Length;
				Measure();
				for (int away = 0; away < movable.Length; away++)
				{
					if (Measured(away) <= width + 0.5f - (away < moved ? Slack : 0f))
					{
						wanted = away;
						break;
					}
				}
			}
			if (wanted == moved)
			{
				return;
			}
			moved = wanted;
			for (int i = 0; i < movable.Length; i++)
			{
				RectTransform piece = movable[i];
				if (piece == null)
				{
					continue;
				}
				piece.SetParent(i >= movable.Length - moved ? more : head, false);
				piece.SetAsLastSibling();
			}
			more.gameObject.SetActive(moved > 0);
			LayoutRebuilder.MarkLayoutForRebuild((RectTransform)head.parent);
		}
	}
}
