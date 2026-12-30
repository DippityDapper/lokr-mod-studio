using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The program's one tooltip, on its own canvas above every other (dialogs, popovers, the file picker, the tutorial), taking no clicks: after the pointer rests Delay seconds on a piece with a TooltipSource (Ui.Tooltip, Ui.WhyDisabled) or on a text cut off with "…" (TMP's isTextTruncated: any label, a button's too, with no wiring), it shows what the piece says or the whole text in the theme's panel and body font, wrapping at spaces within MaxWidth (wider for a word longer than that, so a long name is never broken inside it where the window has room; a little wider for a short text to keep to one line, OneLineMore), placed beside what it explains (below it, else above, right or left, or past its row of buttons), near it, where it covers neither that piece (or the control the piece is in), nor the label in line with it, nor the controls around it as far as room allows, greyed ones mattering less (Placement); it goes when the pointer leaves the piece, on a click, a key, the wheel, an overlay shown or hidden, or when the piece goes or has nothing to say.</summary>
	public sealed class StudioTooltip : MonoBehaviour
	{
		/// <summary>How long the pointer rests on a piece before its tooltip shows, in seconds.</summary>
		public const float Delay = 0.5f;

		/// <summary>The widest the tooltip gets, in canvas units (420 px at 1920x1080, scaling with the window).</summary>
		public const float MaxWidth = 350f;

		/// <summary>How much wider than MaxWidth a tooltip gets to say a short text on one line rather than leave a word or two alone on a second line (a shorter, lower panel covers less above or below its button).</summary>
		public const float OneLineMore = 1.2f;

		/// <summary>The tooltip's text size, in canvas units.</summary>
		public const float TextSize = 20f;

		/// <summary>The tooltip canvas's order, above every other canvas of the program.</summary>
		public const int Order = 100;

		/// <summary>How far the pointer may move while resting, in screen pixels.</summary>
		public const float Still = 4f;

		/// <summary>The panel's padding around its text, in canvas units.</summary>
		public static readonly Vector2 Padding = new Vector2(14f, 10f);

		/// <summary>Where the tooltip starts from the pointer (right and below, clear of the arrow), in canvas units.</summary>
		public static readonly Vector2 Offset = new Vector2(14f, -24f);

		/// <summary>The gap kept between the window's edges and the tooltip, in canvas units.</summary>
		public const float Margin = 6f;

		/// <summary>The gap kept between the tooltip and what it explains, in canvas units.</summary>
		public const float Gap = 6f;

		/// <summary>The most of the window a piece may cover and still be kept clear of (a bigger one is explained by the pointer instead), as a share of the window's area.</summary>
		public const float MostTarget = 0.4f;

		/// <summary>How much covering a text near what it explains counts against a place for the tooltip, beside covering a control (1).</summary>
		public const float TextWeight = 0.3f;

		/// <summary>How much covering a text in line with what it explains and near it (its label: a name beside its Level buttons, a row's word) counts against a place, beside covering a control (1).</summary>
		public const float LabelWeight = 1f;

		/// <summary>How much covering a greyed control counts against a place, beside covering one that works (1): it can't be clicked, and in a row greyed for one reason the tooltip says why for it too.</summary>
		public const float IdleWeight = 0.1f;

		/// <summary>How far from a piece a text in line with it still counts as its label (InLine), in canvas units: a card's title at its left beside Level buttons at its right.</summary>
		public const float LabelReach = 480f;

		/// <summary>How much each canvas unit between the tooltip and what it explains (past Gap) counts against a place, beside covering a control (1): a place 600 units away costs as much as covering a whole control, so the tooltip stays by its piece unless the near places cover much more.</summary>
		public const float FarWeight = 1f / 600f;

		/// <summary>The farthest from what it explains the tooltip goes, in canvas units (past a row of two or three buttons, not of six): a place farther than this is taken only when every nearer one covers the piece itself.</summary>
		public const float MostApart = 240f;

		/// <summary>The widest gap between two controls of a row the tooltip may go past (a row of buttons), in canvas units: a control farther along is another part of the screen, not the same row.</summary>
		public const float RowGap = 24f;

		/// <summary>How much taller than the piece a control may be and still count as in its row, as a factor of the piece's height (a list's scroll bar, standing beside every row, never does).</summary>
		public const float RowTallest = 1.6f;

		private RectTransform area;

		private RectTransform panel;

		private TextMeshProUGUI words;

		private Vector2 restAt;

		private float restSince;

		private bool spent;

		private RectTransform target;

		private Func<string> source;

		private int overlays;

		private Vector2 shownAt;

		private Rect? around;

		private readonly List<Rect> controls = new List<Rect>();

		private readonly List<Rect> idle = new List<Rect>();

		private readonly List<Rect> texts = new List<Rect>();

		private readonly Vector3[] corners = new Vector3[4];

		private static readonly Func<Vector2, Transform> topHit = TopHit;

		/// <summary>The tooltip of the program (the last attached), or null.</summary>
		public static StudioTooltip Current { get; private set; }

		/// <summary>Whether it shows now.</summary>
		public bool Showing => panel != null && panel.gameObject.activeSelf;

		/// <summary>What it shows (empty while hidden).</summary>
		public string Shown => Showing ? words.text : "";

		/// <summary>The piece it is about while it shows, or null.</summary>
		public RectTransform Target => Showing ? target : null;

		/// <summary>Its panel.</summary>
		public RectTransform Panel => panel;

		/// <summary>Makes the program's tooltip on its own canvas under parent (the program's object, so a change of language that builds the window again keeps it); returns it.</summary>
		public static StudioTooltip Attach(Transform parent)
		{
			Canvas canvas = Ui.Canvas("Tooltip", Order);
			canvas.transform.SetParent(parent, false);
			GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
			if (raycaster != null)
			{
				raycaster.enabled = false;
			}
			CanvasGroup group = canvas.gameObject.AddComponent<CanvasGroup>();
			group.blocksRaycasts = false;
			group.interactable = false;
			StudioTooltip tooltip = canvas.gameObject.AddComponent<StudioTooltip>();
			tooltip.area = (RectTransform)canvas.transform;
			Image back = Ui.Image(canvas.transform, "panel", null, "Tooltip");
			back.raycastTarget = false;
			Shadow shadow = back.gameObject.AddComponent<Shadow>();
			shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
			shadow.effectDistance = new Vector2(4f, -5f);
			tooltip.panel = back.rectTransform;
			tooltip.panel.anchorMin = tooltip.panel.anchorMax = new Vector2(0.5f, 0.5f);
			tooltip.panel.pivot = new Vector2(0f, 1f);
			tooltip.words = Ui.Text(back.transform, "", TextSize, false, "text");
			tooltip.words.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Stretch(tooltip.words.rectTransform, Padding.x, Padding.y, Padding.x, Padding.y);
			back.gameObject.SetActive(false);
			Current = tooltip;
			return tooltip;
		}

		private void OnDestroy()
		{
			if (Current == this)
			{
				Current = null;
			}
		}

		private void Update()
		{
			bool interrupted = Input.anyKeyDown || Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetMouseButton(2) || Input.mouseScrollDelta != Vector2.zero;
			Step(Input.mousePosition, Time.unscaledTime, interrupted, topHit);
		}

		/// <summary>One frame of it: the pointer at a screen point at a time, whether a click, key or the wheel came, what takes clicks at a point (TopHit; asked only when it is about to show): hides it when interrupted, when the pointer left its piece, an overlay was shown or hidden or the piece has nothing left to say (then, unless the pointer moved on, waits for it to move before showing again); shows the piece's (Find) once the pointer rested Delay seconds.</summary>
		public void Step(Vector2 pointer, float now, bool interrupted, Func<Vector2, Transform> hit)
		{
			bool moved = (pointer - restAt).magnitude > Still;
			if (moved)
			{
				restAt = pointer;
				restSince = now;
				spent = false;
			}
			if (interrupted)
			{
				Hide();
				spent = true;
				return;
			}
			if (Showing)
			{
				string still = target != null && overlays == OverlayBlock.Generation && target.gameObject.activeInHierarchy && Over(target, pointer) ? Ask(source) : null;
				if (string.IsNullOrEmpty(still))
				{
					Hide();
					spent = !moved;
				}
				else if (still != words.text)
				{
					Lay(still, shownAt);
				}
				return;
			}
			if (spent || now - restSince < Delay)
			{
				return;
			}
			spent = true;
			(RectTransform piece, Func<string> says) = Find(pointer, hit?.Invoke(pointer));
			if (piece != null)
			{
				Show(piece, says, pointer);
			}
		}

		/// <summary>Shows a piece's tooltip now near a screen point (what says gives, kept up to date while it shows); nothing when it says nothing.</summary>
		public void Show(RectTransform piece, Func<string> says, Vector2 pointer)
		{
			string text = Ask(says);
			if (piece == null || string.IsNullOrEmpty(text))
			{
				Hide();
				return;
			}
			target = piece;
			source = says;
			overlays = OverlayBlock.Generation;
			restAt = pointer;
			shownAt = LocalOf(pointer);
			Around(piece);
			panel.gameObject.SetActive(true);
			Lay(text, shownAt);
			StudioFrames.Wake();
		}

		/// <summary>Hides it.</summary>
		public void Hide()
		{
			target = null;
			source = null;
			if (panel != null && panel.gameObject.activeSelf)
			{
				panel.gameObject.SetActive(false);
			}
		}

		/// <summary>Sizes the panel to a text (as wide as its longest line up to MaxWidth, or its longest word when that is wider and the window has room, wrapping at spaces past it; on one line up to OneLineMore past MaxWidth; no taller than the window) and places it beside the piece it is about (Placement).</summary>
		private void Lay(string text, Vector2 at)
		{
			words.font = StudioTheme.Current.Body;
			words.color = StudioTheme.Current.ColorOf("text");
			words.text = text;
			Rect room = area.rect;
			float most = Mathf.Min(Mathf.Max(MaxWidth - 2f * Padding.x, LongestWord(words, text) + 1f), room.width - 2f * Margin - 2f * Padding.x);
			float whole = words.GetPreferredValues(text).x + 1f;
			float width = whole <= Mathf.Min(most * OneLineMore, room.width - 2f * Margin - 2f * Padding.x) ? whole : Mathf.Min(whole, most);
			float height = Mathf.Min(words.GetPreferredValues(text, width, 0f).y + 1f, Mathf.Max(TextSize * 1.5f, room.height - 2f * Margin - 2f * Padding.y));
			Vector2 size = new Vector2(width + 2f * Padding.x, height + 2f * Padding.y);
			panel.sizeDelta = size;
			panel.anchoredPosition = Placement(at, size, room, around, controls, texts, idle) - room.center;
		}

		/// <summary>The width of a text's longest word (between spaces and line breaks) in a label's font and size.</summary>
		public static float LongestWord(TMP_Text label, string text)
		{
			float longest = 0f;
			foreach (string word in (text ?? "").Split(' ', '\n', '\t', '\u200B'))
			{
				if (word.Length > 0)
				{
					longest = Mathf.Max(longest, label.GetPreferredValues(word).x);
				}
			}
			return longest;
		}

		/// <summary>Where a tooltip of a size goes for a pointer, both in a canvas area's units: its top left corner Offset right of and below the pointer, flipped to the pointer's left when it would pass the area's right edge and above it when it would pass the bottom, then kept Margin inside the area (its top left first when it is bigger than the area).</summary>
		public static Vector2 Placement(Vector2 pointer, Vector2 size, Rect room)
		{
			Vector2 at = pointer + Offset;
			if (at.x + size.x > room.xMax - Margin)
			{
				at.x = pointer.x - Offset.x / 2f - size.x;
			}
			if (at.y - size.y < room.yMin + Margin)
			{
				at.y = pointer.y + Offset.x / 2f + size.y;
			}
			return Inside(at, size, room);
		}

		/// <summary>Where a tooltip of a size goes beside the piece it explains (target, null: by the pointer alone), all in a canvas area's units: of below the piece (from the pointer's right), above it, right of it and left of it (tops in line), past its row of controls on its right and on its left (Row), by the pointer (Placement), then below and above it lined up with its left edge, its right edge or its middle, and right and left of it with bottoms or middles in line, each kept Margin inside the area, the one covering least of the piece first, then least of the controls around it (each control's share covered, summed; a greyed one counting IdleWeight), of the texts near it (counting TextWeight as much, the label in line with it LabelWeight) and of the way to the piece (FarWeight for each unit past Gap, so a place kept inside the window far from its piece loses to a near one; past MostApart, only when every nearer place covers the piece), the first in that order when they tie.</summary>
		public static Vector2 Placement(Vector2 pointer, Vector2 size, Rect room, Rect? target, IList<Rect> controls, IList<Rect> texts = null, IList<Rect> idle = null)
		{
			Vector2 byPointer = Placement(pointer, size, room);
			if (target == null)
			{
				return byPointer;
			}
			Rect piece = target.Value;
			List<Rect> all = new List<Rect>();
			if (controls != null)
			{
				all.AddRange(controls);
			}
			if (idle != null)
			{
				all.AddRange(idle);
			}
			(float rowLeft, float rowRight) = Row(piece, all);
			float below = piece.yMin - Gap;
			float above = piece.yMax + Gap + size.y;
			float right = piece.xMax + Gap;
			float left = piece.xMin - Gap - size.x;
			Vector2[] tries =
			{
				new Vector2(pointer.x + Offset.x, below),
				new Vector2(pointer.x + Offset.x, above),
				new Vector2(right, piece.yMax),
				new Vector2(left, piece.yMax),
				new Vector2(rowRight + Gap, piece.yMax),
				new Vector2(rowLeft - Gap - size.x, piece.yMax),
				byPointer,
				new Vector2(piece.xMin, below),
				new Vector2(piece.xMax - size.x, below),
				new Vector2(piece.center.x - size.x / 2f, below),
				new Vector2(piece.xMin, above),
				new Vector2(piece.xMax - size.x, above),
				new Vector2(piece.center.x - size.x / 2f, above),
				new Vector2(right, piece.yMin + size.y),
				new Vector2(left, piece.yMin + size.y),
				new Vector2(right, piece.center.y + size.y / 2f),
				new Vector2(left, piece.center.y + size.y / 2f)
			};
			Vector2 best = byPointer;
			float bestScore = float.MaxValue;
			for (int i = 0; i < tries.Length; i++)
			{
				Vector2 at = Inside(tries[i], size, room);
				Rect shown = new Rect(at.x, at.y - size.y, size.x, size.y);
				float score = Share(shown, piece) * 1000f + i * 0.001f;
				if (controls != null)
				{
					foreach (Rect control in controls)
					{
						score += Share(shown, control);
					}
				}
				if (idle != null)
				{
					foreach (Rect control in idle)
					{
						score += IdleWeight * Share(shown, control);
					}
				}
				if (texts != null)
				{
					foreach (Rect text in texts)
					{
						score += (InLine(text, piece) ? LabelWeight : TextWeight) * Share(shown, text);
					}
				}
				float apart = Apart(shown, piece);
				score += apart > MostApart ? 100f : FarWeight * Mathf.Max(0f, apart - Gap);
				if (score < bestScore - 0.0001f)
				{
					bestScore = score;
					best = at;
				}
			}
			return best;
		}

		/// <summary>Whether a text is in line with a piece and near it (its middle inside the piece's height, no farther than LabelReach): the piece's label, such as a name beside its Level buttons or a row's word.</summary>
		public static bool InLine(Rect text, Rect piece)
		{
			return text.center.y >= piece.yMin && text.center.y <= piece.yMax && Apart(text, piece) <= LabelReach;
		}

		/// <summary>Where a piece's row of controls ends on its left and on its right: the controls beside it in line with it (their middles inside its height, none much taller than it: RowTallest), each no farther than RowGap from the last, so the row stops at a gap (another part of the screen) and never takes a list's scroll bar, which stands beside every row.</summary>
		public static (float left, float right) Row(Rect piece, IList<Rect> controls)
		{
			float left = piece.xMin;
			float right = piece.xMax;
			if (controls == null)
			{
				return (left, right);
			}
			List<Rect> inLine = new List<Rect>();
			foreach (Rect control in controls)
			{
				if (control.center.y >= piece.yMin && control.center.y <= piece.yMax && control.height <= piece.height * RowTallest)
				{
					inLine.Add(control);
				}
			}
			inLine.Sort((a, b) => a.xMin.CompareTo(b.xMin));
			foreach (Rect control in inLine)
			{
				if (control.xMin >= piece.xMin && control.xMin <= right + RowGap)
				{
					right = Mathf.Max(right, control.xMax);
				}
			}
			for (int i = inLine.Count - 1; i >= 0; i--)
			{
				Rect control = inLine[i];
				if (control.xMax <= piece.xMax && control.xMax >= left - RowGap)
				{
					left = Mathf.Min(left, control.xMin);
				}
			}
			return (left, right);
		}

		/// <summary>The shortest way between two rectangles (0 when they touch or overlap).</summary>
		public static float Apart(Rect a, Rect b)
		{
			float x = Mathf.Max(0f, Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax));
			float y = Mathf.Max(0f, Mathf.Max(a.yMin - b.yMax, b.yMin - a.yMax));
			return Mathf.Sqrt(x * x + y * y);
		}

		/// <summary>A tooltip's top left corner kept Margin inside an area (its top left first when it is bigger than the area).</summary>
		private static Vector2 Inside(Vector2 at, Vector2 size, Rect room)
		{
			at.x = Mathf.Max(room.xMin + Margin, Mathf.Min(at.x, room.xMax - Margin - size.x));
			at.y = Mathf.Min(room.yMax - Margin, Mathf.Max(at.y, room.yMin + Margin + size.y));
			return at;
		}

		/// <summary>How much of a rectangle another covers, as a share of its area (0 to 1).</summary>
		public static float Share(Rect over, Rect under)
		{
			float width = Mathf.Min(over.xMax, under.xMax) - Mathf.Max(over.xMin, under.xMin);
			float height = Mathf.Min(over.yMax, under.yMax) - Mathf.Max(over.yMin, under.yMin);
			float area = under.width * under.height;
			return width <= 0f || height <= 0f || area <= 0.01f ? 0f : width * height / area;
		}

		/// <summary>What a piece's tooltip keeps clear of, in the tooltip canvas's units: the piece, or the control it is in (a button's label: the button), unless that covers more than MostTarget of the window; the other controls taking clicks that show on screen (inside their lists' masks, not under an overlay), those that work and the greyed ones apart; and the texts showing that aren't a control's.</summary>
		private void Around(RectTransform piece)
		{
			controls.Clear();
			idle.Clear();
			texts.Clear();
			around = null;
			Rect room = area.rect;
			Selectable own = piece.GetComponentInParent<Selectable>();
			RectTransform explained = own != null ? (RectTransform)own.transform : piece;
			Rect? shown = Seen(explained);
			if (shown == null || shown.Value.width * shown.Value.height > MostTarget * room.width * room.height)
			{
				explained = piece;
				shown = Seen(piece);
			}
			if (shown == null || shown.Value.width * shown.Value.height > MostTarget * room.width * room.height)
			{
				return;
			}
			around = shown;
			foreach (Selectable control in Selectable.allSelectablesArray)
			{
				if (control == null || !control.isActiveAndEnabled || control.transform.IsChildOf(explained) || explained.IsChildOf(control.transform))
				{
					continue;
				}
				Rect? seen = Seen((RectTransform)control.transform);
				if (seen == null || seen.Value.width * seen.Value.height > MostTarget * room.width * room.height || OverlayBlock.Covered(control.transform, ScreenOf(seen.Value.center)))
				{
					continue;
				}
				(control.IsInteractable() ? controls : idle).Add(seen.Value);
			}
			foreach (TextMeshProUGUI text in FindObjectsOfType<TextMeshProUGUI>())
			{
				if (!text.enabled || string.IsNullOrEmpty(text.text) || text.transform.IsChildOf(explained) || text.GetComponentInParent<Selectable>() != null || text.GetComponentInParent<StudioTooltip>() != null)
				{
					continue;
				}
				Rect? seen = Seen(text.rectTransform);
				if (seen == null || seen.Value.width * seen.Value.height > MostTarget * room.width * room.height || OverlayBlock.Covered(text.transform, ScreenOf(seen.Value.center)))
				{
					continue;
				}
				texts.Add(seen.Value);
			}
		}

		/// <summary>The part of a piece that shows, in the tooltip canvas's units (cut by the masks of the lists it is in), or null when none does.</summary>
		private Rect? Seen(RectTransform piece)
		{
			Rect? seen = LocalRect(piece);
			for (Transform at = piece.parent; at != null && seen != null; at = at.parent)
			{
				RectMask2D mask = at.GetComponent<RectMask2D>();
				CanvasGroup group = at.GetComponent<CanvasGroup>();
				if (group != null && group.enabled && group.alpha < 0.01f)
				{
					return null;
				}
				if (mask != null && mask.enabled)
				{
					Rect? clip = LocalRect((RectTransform)at);
					if (clip == null)
					{
						return null;
					}
					float xMin = Mathf.Max(seen.Value.xMin, clip.Value.xMin);
					float yMin = Mathf.Max(seen.Value.yMin, clip.Value.yMin);
					float xMax = Mathf.Min(seen.Value.xMax, clip.Value.xMax);
					float yMax = Mathf.Min(seen.Value.yMax, clip.Value.yMax);
					seen = xMax - xMin < 1f || yMax - yMin < 1f ? (Rect?)null : Rect.MinMaxRect(xMin, yMin, xMax, yMax);
				}
			}
			return seen;
		}

		/// <summary>A piece's rectangle in the tooltip canvas's units (its corners on the screen, as the screen-space canvases draw it), or null when it has no size.</summary>
		private Rect? LocalRect(RectTransform piece)
		{
			if (piece == null)
			{
				return null;
			}
			piece.GetWorldCorners(corners);
			Vector2 low = LocalOf(corners[0]);
			Vector2 high = LocalOf(corners[2]);
			Rect rect = Rect.MinMaxRect(Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y), Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
			return rect.width < 1f || rect.height < 1f ? (Rect?)null : rect;
		}

		/// <summary>A point of the tooltip canvas as a screen point.</summary>
		private Vector2 ScreenOf(Vector2 local)
		{
			return RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(local));
		}

		/// <summary>The piece under a screen point with something to say, and what it says: the frontmost TooltipSource there that says something, else the frontmost text there cut off with "…" (its whole text); only what isn't hidden by a list's mask, a see-through group or something taking clicks drawn over it (hit: the frontmost piece taking clicks there, null for none).</summary>
		public static (RectTransform piece, Func<string> says) Find(Vector2 point, Transform hit)
		{
			TooltipSource best = null;
			foreach (TooltipSource candidate in FindObjectsOfType<TooltipSource>())
			{
				RectTransform rect = candidate.transform as RectTransform;
				if (rect != null && Over(rect, point) && Visible(rect, hit) && !string.IsNullOrEmpty(Ask(candidate.Says)) && (best == null || InFront(rect, best.transform)))
				{
					best = candidate;
				}
			}
			if (best != null)
			{
				return ((RectTransform)best.transform, best.Says);
			}
			TextMeshProUGUI cut = null;
			foreach (TextMeshProUGUI label in FindObjectsOfType<TextMeshProUGUI>())
			{
				if (label.enabled && label.isTextTruncated && !string.IsNullOrEmpty(label.text) && Over(label.rectTransform, point) && Visible(label.rectTransform, hit) && (cut == null || InFront(label.transform, cut.transform)))
				{
					cut = label;
				}
			}
			if (cut != null)
			{
				TextMeshProUGUI label = cut;
				return (label.rectTransform, () => label != null && label.isTextTruncated ? label.text : null);
			}
			return (null, null);
		}

		/// <summary>The frontmost piece taking clicks at a screen point, as the event system finds it (overlays' covers left out, StudioRaycaster), or null.</summary>
		public static Transform TopHit(Vector2 point)
		{
			EventSystem events = EventSystem.current;
			if (events == null)
			{
				return null;
			}
			List<RaycastResult> hits = new List<RaycastResult>();
			events.RaycastAll(new PointerEventData(events) { position = point }, hits);
			foreach (RaycastResult result in hits)
			{
				if (result.gameObject != null)
				{
					return result.gameObject.transform;
				}
			}
			return null;
		}

		/// <summary>Whether a screen point is on a piece and inside every list mask around it.</summary>
		public static bool Over(RectTransform rect, Vector2 point)
		{
			if (!RectTransformUtility.RectangleContainsScreenPoint(rect, point, null))
			{
				return false;
			}
			for (Transform at = rect.parent; at != null; at = at.parent)
			{
				RectMask2D mask = at.GetComponent<RectMask2D>();
				if (mask != null && mask.enabled && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)at, point, null))
				{
					return false;
				}
				CanvasGroup group = at.GetComponent<CanvasGroup>();
				if (group != null && group.enabled && group.alpha < 0.01f)
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>Whether a piece is seen at the point where hit (the frontmost piece taking clicks there, or null) is: hit is the piece or inside it, or the piece is drawn over hit.</summary>
		public static bool Visible(Transform piece, Transform hit)
		{
			return hit == null || hit == piece || hit.IsChildOf(piece) || InFront(piece, hit);
		}

		/// <summary>Whether a is drawn over b: on a canvas of a higher order, or on the same canvas after it (inside it, or later in the hierarchy).</summary>
		public static bool InFront(Transform a, Transform b)
		{
			Canvas first = a.GetComponentInParent<Canvas>();
			Canvas second = b.GetComponentInParent<Canvas>();
			first = first != null ? first.rootCanvas : null;
			second = second != null ? second.rootCanvas : null;
			if (first != second)
			{
				return first != null && second != null && first.sortingOrder > second.sortingOrder;
			}
			return OverlayBlock.DrawnBefore(b, a);
		}

		/// <summary>A screen point in the tooltip canvas's units.</summary>
		private Vector2 LocalOf(Vector2 point)
		{
			RectTransformUtility.ScreenPointToLocalPointInRectangle(area, point, null, out Vector2 local);
			return local;
		}

		/// <summary>What a source says, or null when it has none or fails.</summary>
		private static string Ask(Func<string> says)
		{
			if (says == null)
			{
				return null;
			}
			try
			{
				return says();
			}
			catch (Exception problem)
			{
				Debug.LogWarning("STUDIO_TOOLTIP a tooltip's words failed: " + problem.Message);
				return null;
			}
		}
	}
}
