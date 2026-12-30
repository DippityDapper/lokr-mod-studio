using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The quick fight's turn order along the top of its stage, as the game's initiative bar: every unit's portrait (QuickFightPortraits; its initials until drawn) in turn order from the unit whose turn it is (marked, larger and outlined), the round's end shown where the round marker plays ("Round 2"), the units after it playing next round; each card tinted by its side, with its health and armor under its picture and a mark when the player plays it by hand. Hovering one says its health, armor, statuses and cooldowns; clicking one opens its menu: Its turn now (the turns between skipped: QuickFight.JumpTo), Play up to it (QuickFight.PlayUpTo), Tools for it (the testing tools on it: QuickFightToolsPanel) and whether the AI plays it (QuickFight.PlayByHand).</summary>
	public sealed class QuickFightTurnBar
	{
		/// <summary>The bar's height, in canvas units.</summary>
		public const float Height = 96f;

		/// <summary>A card's widest, in canvas units.</summary>
		public const float CardMost = 74f;

		/// <summary>A card's narrowest, before the bar is too full and the rest are left out.</summary>
		public const float CardLeast = 46f;

		/// <summary>How much larger the card of the unit whose turn it is is drawn.</summary>
		public const float ActiveGrows = 1.14f;

		/// <summary>The gap between cards, in canvas units.</summary>
		public const float Gap = 6f;

		private readonly QuickFightPage page;

		private readonly RectTransform row;

		private RectTransform menu;

		private RectTransform catcher;

		private readonly List<(int unit, RawImage picture, string id)> waiting = new List<(int, RawImage, string)>();

		/// <summary>The bar of a page, laid out in a parent (the stage's panel, over the stage).</summary>
		public QuickFightTurnBar(QuickFightPage page, Transform parent)
		{
			this.page = page;
			HorizontalLayoutGroup line = Ui.Row(parent, Gap, Ui.Pad(2, 2, 2, 2), "Turn order bar");
			line.childAlignment = TextAnchor.MiddleLeft;
			line.childControlWidth = true;
			line.childControlHeight = true;
			line.childForceExpandWidth = false;
			line.childForceExpandHeight = false;
			LayoutElement size = Ui.Size(line, height: Height, flexibleWidth: 1f);
			size.minHeight = Height;
			row = UiAnchors.Register("quick_fight.turn_bar", (RectTransform)line.transform);
		}

		/// <summary>The bar's row.</summary>
		public RectTransform Row => row;

		/// <summary>The units shown, in order, as their indices (the round's end as -1).</summary>
		public List<int> Shown { get; } = new List<int>();

		/// <summary>The unit whose card is marked as playing now, or -1.</summary>
		public int Active { get; private set; } = -1;

		/// <summary>The unit whose menu is open, or -1.</summary>
		public int MenuOf { get; private set; } = -1;

		/// <summary>The bar's cards for the units as they stand, in a beat's turn order (from the unit whose turn it is; the rest standing after), the round's end where the beat puts it, active marked.</summary>
		public void Fill(IReadOnlyList<FightUnitState> units, FightBeat shown, int active)
		{
			Clear();
			Shown.Clear();
			waiting.Clear();
			Active = active;
			List<FightUnitState> order = new List<FightUnitState>();
			if (shown != null)
			{
				order.AddRange(shown.order.Select(i => units.FirstOrDefault(u => u.index == i)).Where(u => u != null));
			}
			int roundEnd = shown != null && shown.roundEnd >= 0 ? Mathf.Min(shown.roundEnd, order.Count) : -1;
			order.AddRange(units.Where(u => !order.Contains(u) && !u.dead && !u.gone).OrderBy(u => u.index));
			List<FightUnitState> playing = order.Where(u => !u.dead && !u.gone && !u.notInOrder).ToList();
			int before = roundEnd < 0 ? -1 : order.Take(roundEnd).Count(u => playing.Contains(u));
			float room = row.rect.width > 1f ? row.rect.width : 900f;
			int count = playing.Count + (before >= 0 ? 1 : 0);
			float card = Mathf.Clamp((room - 8f - Gap * count - CardMost * (ActiveGrows - 1f)) / Mathf.Max(1, count), CardLeast, CardMost);
			int round = shown != null ? shown.round : page.Session.Fight?.Round ?? 1;
			for (int i = 0; i < playing.Count; i++)
			{
				if (i == before)
				{
					Marker(card, round + 1);
				}
				Card(playing[i], card, playing[i].index == active);
			}
			if (before >= playing.Count && before >= 0)
			{
				Marker(card, round + 1);
			}
		}

		/// <summary>Puts each portrait drawn since into its card (they are drawn one a frame).</summary>
		public void Tick()
		{
			for (int i = waiting.Count - 1; i >= 0; i--)
			{
				(int unit, RawImage picture, string id) card = waiting[i];
				if (card.picture == null)
				{
					waiting.RemoveAt(i);
					continue;
				}
				Texture2D drawn = QuickFightPortraits.Of(page.Session.Content, card.id);
				if (drawn != null || QuickFightPortraits.Tried(page.Session.Content, card.id))
				{
					Picture(card.picture, drawn);
					waiting.RemoveAt(i);
				}
			}
		}

		private void Marker(float card, int round)
		{
			Image marker = Ui.Image(row, "card", StudioTheme.Current.ColorOf("shade"), "Round end");
			float wide = Mathf.Max(CardLeast, card * 0.8f);
			Ui.Size(marker, wide, card + 12f).minWidth = wide;
			TextMeshProUGUI words = Ui.Text(marker.transform, StudioText.Get("quick_fight.bar.round", ("round", round)), 15f, true, "muted", TextAlignmentOptions.Center);
			words.enableWordWrapping = true;
			words.raycastTarget = false;
			Ui.Stretch(words.rectTransform, 4f, 4f, 4f, 4f);
			Ui.Tooltip(marker.gameObject, () => StudioText.Get("quick_fight.bar.round_tip", ("round", round)));
			Shown.Add(-1);
		}

		private void Card(FightUnitState unit, float size, bool active)
		{
			float side = active ? size * ActiveGrows : size;
			bool byHand = page.Session.Fight != null && page.Session.Fight.ByHand(unit.index);
			Image card = Ui.Image(row, byHand ? "card_picked" : "card", null, "Portrait " + unit.index.ToString(CultureInfo.InvariantCulture));
			LayoutElement layout = Ui.Size(card, side, side + 14f);
			layout.minWidth = side;
			layout.minHeight = side + 14f;
			if (active)
			{
				Outline outline = card.gameObject.AddComponent<Outline>();
				outline.effectColor = StudioTheme.Current.ColorOf("pulse");
				outline.effectDistance = new Vector2(3f, -3f);
			}
			Color tint = unit.ally ? StageBar.AllyColor : StageBar.EnemyColor;
			Image back = Ui.Fill(card.transform, "shade", 1f, "Back");
			back.color = Color.Lerp(StudioTheme.Current.ColorOf("shade"), tint, 0.28f);
			back.raycastTarget = false;
			Ui.Stretch(back.rectTransform, 4f, 4f, 4f, 14f);
			RawImage picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(card.transform, false);
			picture.raycastTarget = false;
			Ui.Stretch(picture.rectTransform, 4f, 4f, 4f, 14f);
			TextMeshProUGUI initials = Ui.Text(card.transform, Initials(page.Names.Unit(unit.index, page.Session.Fight?.Units)), side * 0.3f, true, "onBackground", TextAlignmentOptions.Center);
			initials.name = "Initials";
			initials.raycastTarget = false;
			Ui.Stretch(initials.rectTransform, 4f, 4f, 4f, 14f);
			Texture2D drawn = QuickFightPortraits.Of(page.Session.Content, unit.unit);
			Picture(picture, drawn);
			if (drawn == null && !QuickFightPortraits.Tried(page.Session.Content, unit.unit))
			{
				waiting.Add((unit.index, picture, unit.unit));
			}
			Strip(card.transform, "Health", unit.healthMax > 0f ? unit.health / unit.healthMax : 0f, tint, 4f, 6f);
			if (unit.armorMax > 0f)
			{
				Strip(card.transform, "Armor", unit.armor / unit.armorMax, StageBar.ArmorColor, 10.5f, 3.5f);
			}
			if (byHand)
			{
				Image mark = Ui.Image(card.transform, "icon_check", StudioTheme.Current.ColorOf("accent"), "By hand");
				mark.raycastTarget = false;
				RectTransform rect = mark.rectTransform;
				rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
				rect.pivot = new Vector2(1f, 1f);
				rect.sizeDelta = new Vector2(18f, 18f);
				rect.anchoredPosition = new Vector2(-2f, -2f);
			}
			Button button = card.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.ColorTint;
			button.targetGraphic = card;
			int index = unit.index;
			button.onClick.AddListener(() => Open(index));
			Ui.Tooltip(card.gameObject, () => page.PortraitTip(index));
			Shown.Add(unit.index);
		}

		private static void Strip(Transform card, string name, float fraction, Color color, float bottom, float height)
		{
			Image under = Ui.Fill(card, "shade", 1f, name + " back");
			under.raycastTarget = false;
			RectTransform back = under.rectTransform;
			back.anchorMin = new Vector2(0f, 0f);
			back.anchorMax = new Vector2(1f, 0f);
			back.pivot = new Vector2(0f, 0f);
			back.offsetMin = new Vector2(5f, bottom);
			back.offsetMax = new Vector2(-5f, bottom + height);
			Image fill = Ui.Fill(under.transform, "shade", 1f, name);
			fill.color = color;
			fill.raycastTarget = false;
			RectTransform rect = fill.rectTransform;
			rect.anchorMin = new Vector2(0f, 0f);
			rect.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;
		}

		private static void Picture(RawImage picture, Texture2D drawn)
		{
			picture.texture = drawn;
			picture.color = drawn != null ? Color.white : Color.clear;
			Transform initials = picture.transform.parent.Find("Initials");
			if (initials != null)
			{
				initials.gameObject.SetActive(drawn == null);
			}
		}

		/// <summary>A name's initials (its first two words' first letters), for a card whose portrait isn't drawn.</summary>
		public static string Initials(string name)
		{
			string[] words = (name ?? "").Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
			return string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0]))).Trim();
		}

		/// <summary>Opens a unit's menu under its card: its name, Its turn now, Play up to it (neither on its own turn or after the fight), Tools for it, and whether the AI plays it; a click anywhere else closes it.</summary>
		public void Open(int unit)
		{
			Close();
			RectTransform card = row.Cast<Transform>().Select(t => t as RectTransform).FirstOrDefault(t => t != null && t.name == "Portrait " + unit.ToString(CultureInfo.InvariantCulture));
			RectTransform root = page.Root;
			if (card == null || root == null)
			{
				return;
			}
			MenuOf = unit;
			catcher = Ui.Node("Portrait menu catcher", root);
			catcher.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			Ui.Stretch(catcher);
			Image clear = catcher.gameObject.AddComponent<Image>();
			clear.color = Color.clear;
			Button away = catcher.gameObject.AddComponent<Button>();
			away.transition = Selectable.Transition.None;
			away.onClick.AddListener(Close);
			VerticalLayoutGroup box = Ui.Card(root, Ui.Pad(14, 14, 10, 12), 8f);
			box.name = "Portrait menu";
			box.childControlWidth = true;
			box.childForceExpandWidth = true;
			menu = (RectTransform)box.transform;
			menu.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			ContentSizeFitter fit = menu.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			QuickFight fight = page.Session.Fight;
			string name = page.Names.Unit(unit, fight?.Units);
			TextMeshProUGUI heading = Ui.Text(menu, name, 20f, true, "text");
			heading.enableWordWrapping = false;
			bool over = fight == null || fight.Over;
			bool itsTurn = page.TurnUnit == unit;
			ThemedButton now = WorkbenchUi.Small(menu, StudioText.Get("quick_fight.menu.now"), () => { Close(); page.JumpTo(unit); }, ButtonKind.Primary, 220f, 44f);
			now.name = "Its turn now";
			now.interactable = !over && !itsTurn;
			Ui.Tooltip(now.gameObject, () => StudioText.Get("quick_fight.menu.now_tip", ("unit", name)));
			Ui.WhyDisabled(now, () => StudioText.Sentence(over ? StudioText.Get("quick_fight.why.over") : StudioText.Get("quick_fight.menu.why_its_turn", ("unit", name))));
			ThemedButton upTo = WorkbenchUi.Small(menu, StudioText.Get("quick_fight.menu.up_to"), () => { Close(); page.PlayUpTo(unit); }, ButtonKind.Plain, 220f, 44f);
			upTo.name = "Play up to it";
			upTo.interactable = !over && !itsTurn;
			Ui.Tooltip(upTo.gameObject, () => StudioText.Get("quick_fight.menu.up_to_tip", ("unit", name)));
			Ui.WhyDisabled(upTo, () => StudioText.Sentence(over ? StudioText.Get("quick_fight.why.over") : StudioText.Get("quick_fight.menu.why_its_turn", ("unit", name))));
			ThemedButton toolsFor = WorkbenchUi.Small(menu, StudioText.Get("quick_fight.menu.tools"), () => { Close(); page.ToggleTools(unit); }, ButtonKind.Plain, 220f, 44f);
			toolsFor.name = "Tools for it";
			toolsFor.interactable = !over;
			Ui.Tooltip(toolsFor.gameObject, () => StudioText.Get("quick_fight.menu.tools_tip", ("unit", name)));
			Ui.WhyDisabled(toolsFor, () => StudioText.Sentence(StudioText.Get("quick_fight.why.over")));
			bool byAi = fight == null || !fight.ByHand(unit);
			QuickFightPage.Toggle(menu, StudioText.Get("quick_fight.menu.ai_plays"), byAi, on => page.PlayByHand(unit, !on)).name = "The AI plays it";
			Canvas.ForceUpdateCanvases();
			LayoutRebuilder.ForceRebuildLayoutImmediate(menu);
			menu.pivot = new Vector2(0f, 1f);
			Vector3[] corners = new Vector3[4];
			card.GetWorldCorners(corners);
			Vector2 local = root.InverseTransformPoint(corners[0]);
			Rect inside = root.rect;
			float x = Mathf.Clamp(local.x, inside.xMin + 4f, inside.xMax - menu.rect.width - 4f);
			float y = Mathf.Clamp(local.y - 6f, inside.yMin + menu.rect.height + 4f, inside.yMax - 4f);
			menu.anchorMin = menu.anchorMax = new Vector2(0.5f, 0.5f);
			menu.localPosition = new Vector3(x, y, 0f);
			menu.SetAsLastSibling();
		}

		/// <summary>Closes the open menu.</summary>
		public void Close()
		{
			MenuOf = -1;
			if (menu != null)
			{
				Gone(menu.gameObject);
				menu = null;
			}
			if (catcher != null)
			{
				Gone(catcher.gameObject);
				catcher = null;
			}
		}

		private void Clear()
		{
			for (int i = row.childCount - 1; i >= 0; i--)
			{
				Gone(row.GetChild(i).gameObject);
			}
		}

		private static void Gone(GameObject piece)
		{
			piece.SetActive(false);
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(piece);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(piece);
			}
		}
	}

	/// <summary>Zooms the quick fight's camera with the mouse wheel over its stage.</summary>
	public sealed class QuickFightZoom : MonoBehaviour, IScrollHandler
	{
		/// <summary>Called with the wheel's steps (up: in).</summary>
		public Action<float> Zoomed;

		/// <summary>Zooms by the wheel's turn.</summary>
		public void OnScroll(PointerEventData data)
		{
			if (Mathf.Abs(data.scrollDelta.y) > 0.01f)
			{
				Zoomed?.Invoke(Mathf.Sign(data.scrollDelta.y));
			}
		}
	}
}
