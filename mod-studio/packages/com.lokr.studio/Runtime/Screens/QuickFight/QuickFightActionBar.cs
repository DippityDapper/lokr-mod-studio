using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The quick fight's action bar along the bottom of its stage (D2), laid out as the game's fight HUD in Mod Studio's theme: the unit played by hand whose turn it is (its portrait, its name, its actions left and its walk left as pips, as the game's action points), then its abilities in the order the game's skill bar has them (SkillsBar: the default attack first), each its own icon with its key (1 to 5, the game's five keys, on the first five), its cost in action pips (the game's yellow for one action, blue for two), the turns left on its cooldown over it, greyed when it can't be used now, its name and its cost or why not under it, and the game's tooltip on hover (QuickFightPage.AbilityTip); then Walk (the hexes of walk left) and End turn (E, Space or Enter; pressed once it asks, End it?, as the game's, unless that setting is off). Outside the player's turn the same room says what is going on.</summary>
	public sealed class QuickFightActionBar
	{
		/// <summary>The bar's height, kept on every turn so the stage over it keeps its frame, in canvas units.</summary>
		public const float Height = 118f;

		/// <summary>An ability's button's side at its largest, in canvas units.</summary>
		public const float SlotMost = 64f;

		/// <summary>An ability's button's side at its smallest (a unit with many abilities), in canvas units.</summary>
		public const float SlotLeast = 44f;

		/// <summary>The gap between the bar's parts, in canvas units.</summary>
		public const float Gap = 8f;

		/// <summary>How many abilities have a key (the game's Skill1 to Skill5).</summary>
		public const int Keyed = 5;

		/// <summary>The most pips a row of the unit's block draws (more say their number only).</summary>
		public const int MostPips = 8;

		/// <summary>The portrait's side in the unit's block, in canvas units.</summary>
		public const float PortraitSide = 72f;

		private readonly RectTransform holder;

		private RawImage portrait;

		private string portraitOf;

		private StudioContent portraitContent;

		/// <summary>The bar of a page, laid out in its holder (the stage panel's row under the stage).</summary>
		public QuickFightActionBar(RectTransform holder)
		{
			this.holder = holder;
			LayoutElement size = Ui.Size(holder, height: Height);
			size.minHeight = Height;
		}

		/// <summary>The abilities on the bar, in its order (the first five keyed 1 to 5).</summary>
		public List<string> Shown { get; } = new List<string>();

		/// <summary>The ability whose button is picked, or null (none, or Walk).</summary>
		public string Picked { get; private set; }

		/// <summary>The words shown while it isn't the player's turn, or null on the player's turn.</summary>
		public string Said { get; private set; }

		/// <summary>An ability's button on the bar, or null.</summary>
		public ThemedButton Button(string ability)
		{
			Transform found = holder.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Ability " + ability);
			return found != null ? found.GetComponent<ThemedButton>() : null;
		}

		/// <summary>Says what is going on in the bar's room while it isn't the player's turn (watching the AI, paused, over).</summary>
		public void Watching(string text)
		{
			Clear();
			Shown.Clear();
			Picked = null;
			Said = text;
			TextMeshProUGUI words = Ui.Text(holder, text, WorkbenchUi.RowSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			words.name = "Watching";
			LayoutElement size = Ui.Size(words, flexibleWidth: 1f);
			size.minHeight = Height - 8f;
		}

		/// <summary>Lays the bar out for the player's turn: the unit's block, its abilities (selected picked; none while walking), Walk (picked while walking) and End turn.</summary>
		public void Fill(QuickFightPage page, PlayerTurn turn, string selected, bool walking)
		{
			Clear();
			Shown.Clear();
			Said = null;
			Picked = walking ? null : selected;
			HorizontalLayoutGroup row = Ui.Row(holder, Gap, Ui.Pad(2, 2, 2, 2), "Action bar");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandHeight = false;
			LayoutElement rowSize = Ui.Size(row, flexibleWidth: 1f, height: Height);
			rowSize.minHeight = Height;
			FightUnitState unit = page.Session.Fight?.Units.FirstOrDefault(u => u.index == turn.unit);
			string user = page.Names.Unit(turn.unit);
			UnitBlock(row.transform, page, unit, turn, user);
			float room = holder.rect.width > 1f ? holder.rect.width : 1000f;
			float side = Mathf.Clamp((room - 300f - 280f) / Mathf.Max(1, turn.abilities.Count) - 44f - Gap, SlotLeast, SlotMost);
			HorizontalLayoutGroup slots = Ui.Row(row.transform, Gap, null, "Abilities");
			slots.childAlignment = TextAnchor.MiddleLeft;
			for (int i = 0; i < turn.abilities.Count; i++)
			{
				PlayerAbility card = turn.abilities[i];
				Shown.Add(card.id);
				Slot(slots.transform, page, card, i < Keyed ? i + 1 : 0, card.id == Picked, side, user);
			}
			Ui.Space(row.transform);
			ThemedButton walk = TwoLines(row.transform, StudioText.Get("quick_fight.card.walk"), StudioText.Plural("quick_fight.bar.walk_left", turn.walk.Count > 0 ? turn.walkLeft : 0), page.PickWalk, walking ? ButtonKind.Primary : ButtonKind.Plain, 126f);
			walk.name = "Walk";
			walk.interactable = turn.walk.Count > 0;
			Ui.Tooltip(walk.gameObject, () => StudioText.Get("quick_fight.bar.walk_button_tip", ("unit", user)));
			Ui.WhyDisabled(walk, () => StudioText.Sentence(StudioText.Get("quick_fight.why.no_walk")));
			ThemedButton end = TwoLines(row.transform, page.EndArmed ? StudioText.Get("quick_fight.end_again") : StudioText.Get("quick_fight.end_turn"), StudioText.Get("quick_fight.bar.end_keys"), page.PressEndTurn, page.EndArmed ? ButtonKind.Go : ButtonKind.Plain, 140f);
			end.name = "End turn";
			Ui.Tooltip(end.gameObject, () => StudioText.Get("quick_fight.bar.end_tip", ("unit", user)));
		}

		/// <summary>Puts the playing unit's portrait in its block once drawn (QuickFightPortraits draws one a frame).</summary>
		public void Tick()
		{
			if (portrait == null || portraitOf == null || portraitContent == null)
			{
				return;
			}
			Texture2D drawn = QuickFightPortraits.Of(portraitContent, portraitOf);
			if (drawn != null)
			{
				portrait.texture = drawn;
				portrait.color = Color.white;
				portraitOf = null;
			}
			else if (QuickFightPortraits.Tried(portraitContent, portraitOf))
			{
				portraitOf = null;
			}
		}

		/// <summary>The unit's block: its portrait (its initials until drawn), its name, its actions left and its walk left as pips with their numbers, each explained on hover.</summary>
		private void UnitBlock(Transform row, QuickFightPage page, FightUnitState unit, PlayerTurn turn, string user)
		{
			HorizontalLayoutGroup block = Ui.Row(row, 10f, null, "Unit");
			block.childAlignment = TextAnchor.MiddleLeft;
			Image frame = Ui.Fill(block.transform, "shade", 0.9f, "Portrait frame");
			Ui.Size(frame, PortraitSide, PortraitSide).minWidth = PortraitSide;
			portrait = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			portrait.transform.SetParent(frame.transform, false);
			Ui.Stretch(portrait.rectTransform, 3f, 3f, 3f, 3f);
			portrait.raycastTarget = false;
			portrait.color = new Color(1f, 1f, 1f, 0f);
			TextMeshProUGUI initials = Ui.Text(frame.transform, QuickFightTurnBar.Initials(user), 24f, true, "onBackground", TextAlignmentOptions.Center);
			Ui.Stretch(initials.rectTransform);
			initials.transform.SetAsFirstSibling();
			portraitOf = unit?.unit;
			portraitContent = page.Session.Content;
			Tick();
			VerticalLayoutGroup words = Ui.Column(block.transform, 4f, null, "Unit words");
			words.childAlignment = TextAnchor.MiddleLeft;
			words.childForceExpandWidth = false;
			TextMeshProUGUI name = Ui.Text(words.transform, user, 18f, true, "text", TextAlignmentOptions.MidlineLeft);
			name.enableWordWrapping = false;
			name.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(name, 190f).minWidth = 120f;
			int actions = Mathf.RoundToInt(turn.actions);
			int actionsMost = Mathf.Max(actions, Mathf.RoundToInt(turn.actionsMost), 1);
			Pips(words.transform, "Actions", StudioText.Get("quick_fight.bar.actions"), actions, actionsMost, "target", () => StudioText.Get("quick_fight.bar.actions_tip", ("unit", user), ("left", actions), ("most", actionsMost)));
			int walkMost = Mathf.Max(turn.walkLeft, turn.walkMost);
			Pips(words.transform, "Walk left", StudioText.Get("quick_fight.bar.walk"), turn.walkLeft, walkMost, "ok", () => StudioText.Get("quick_fight.bar.walk_tip", ("unit", user), ("left", turn.walkLeft), ("most", walkMost)));
		}

		/// <summary>A row of the unit's block: its word, a pip for each point (filled for each left, in a theme colour; its number only past MostPips), and its numbers (left of most), explained on hover.</summary>
		private static void Pips(Transform parent, string name, string word, int left, int most, string color, System.Func<string> tip)
		{
			HorizontalLayoutGroup line = Ui.Row(parent, 4f, null, name);
			line.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI label = Ui.Text(line.transform, word, 15f, false, "muted", TextAlignmentOptions.MidlineLeft);
			label.enableWordWrapping = false;
			Ui.Size(label, 54f).minWidth = 54f;
			if (most <= MostPips)
			{
				for (int i = 0; i < most; i++)
				{
					Image pip = Ui.Fill(line.transform, i < left ? color : "shade", i < left ? 1f : 0.9f, i < left ? "Pip" : "Pip spent");
					pip.raycastTarget = false;
					Ui.Size(pip, 13f, 13f).minWidth = 13f;
				}
			}
			TextMeshProUGUI count = Ui.Text(line.transform, StudioText.Get("quick_fight.bar.count", ("left", left), ("most", most)), 15f, false, "text", TextAlignmentOptions.MidlineLeft);
			count.enableWordWrapping = false;
			Ui.Size(count).minWidth = count.preferredWidth;
			Image catcher = line.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			Ui.Tooltip(line.gameObject, tip);
		}

		/// <summary>An ability's slot: its button (its icon, its key's chip, its cost's pips, its cooldown's turns over it; picked in the main colour, greyed when it can't be used now) picking it, with its name and its cost or why not under it; the game's tooltip on hover (with why not first when greyed).</summary>
		private static void Slot(Transform parent, QuickFightPage page, PlayerAbility card, int key, bool picked, float side, string user)
		{
			string id = card.id;
			float wide = side + 44f;
			VerticalLayoutGroup column = Ui.Column(parent, 2f, null, "Slot " + id);
			column.childAlignment = TextAnchor.UpperCenter;
			column.childForceExpandWidth = false;
			column.childControlWidth = true;
			Ui.Size(column, wide).minWidth = wide;
			ThemedButton face = WorkbenchUi.Small(column.transform, "", () => page.Pick(id), picked ? ButtonKind.Primary : ButtonKind.Plain, side, side);
			face.name = "Ability " + id;
			face.interactable = card.usable;
			LayoutElement faceSize = face.GetComponent<LayoutElement>();
			faceSize.minWidth = side;
			faceSize.minHeight = side;
			Sprite sprite = page.AbilityIcon(card);
			if (sprite != null)
			{
				Image icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
				icon.transform.SetParent(face.transform, false);
				Ui.Stretch(icon.rectTransform, 9f, 8f, 9f, 10f);
				icon.sprite = sprite;
				icon.preserveAspect = true;
				icon.raycastTarget = false;
				icon.color = card.usable ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.75f);
			}
			else
			{
				TextMeshProUGUI initials = Ui.Text(face.transform, QuickFightTurnBar.Initials(page.Names.Ability(id)), side * 0.36f, true, card.usable ? "text" : "disabledText", TextAlignmentOptions.Center);
				Ui.Stretch(initials.rectTransform, 4f, 4f, 4f, 6f);
			}
			if (card.cooldown > 0)
			{
				Image cover = Ui.Fill(face.transform, "shade", 0.62f, "Cooldown");
				cover.raycastTarget = false;
				Ui.Stretch(cover.rectTransform, 4f, 4f, 4f, 6f);
				TextMeshProUGUI turns = Ui.Text(cover.transform, card.cooldown.ToString(CultureInfo.InvariantCulture), side * 0.45f, true, "onBackground", TextAlignmentOptions.Center);
				Ui.Stretch(turns.rectTransform);
			}
			if (key > 0)
			{
				Chip(face.transform, "Key", key.ToString(CultureInfo.InvariantCulture), new Vector2(0f, 1f), new Vector2(-4f, 4f));
			}
			for (int i = 0; i < Mathf.Min(card.cost, 3); i++)
			{
				Image pip = Ui.Fill(face.transform, card.cost >= 2 ? "accent" : "target", card.usable ? 1f : 0.5f, "Cost pip");
				pip.raycastTarget = false;
				RectTransform rect = pip.rectTransform;
				rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
				rect.sizeDelta = new Vector2(10f, 10f);
				rect.anchoredPosition = new Vector2(-5f - i * 13f, 6f);
			}
			TextMeshProUGUI name = Ui.Text(column.transform, page.Names.Ability(id), 15f, true, card.usable ? "text" : "muted", TextAlignmentOptions.Top);
			name.enableWordWrapping = false;
			name.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(name, wide, 23f).minWidth = 0f;
			TextMeshProUGUI detail = Ui.Text(column.transform, QuickFightWords.CardDetail(card), 13f, false, "muted", TextAlignmentOptions.Top);
			detail.enableWordWrapping = false;
			detail.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(detail, wide, 20f).minWidth = 0f;
			string tip = page.AbilityTip(id);
			Ui.Tooltip(face.gameObject, () => tip);
			Ui.WhyDisabled(face, () => QuickFightWords.WhyNotTip(card, tip));
		}

		/// <summary>A small dark chip with words in a corner of a button (its key).</summary>
		private static void Chip(Transform face, string name, string words, Vector2 corner, Vector2 offset)
		{
			Image chip = Ui.Fill(face, "shade", 0.96f, name);
			chip.raycastTarget = false;
			RectTransform rect = chip.rectTransform;
			rect.anchorMin = rect.anchorMax = rect.pivot = corner;
			rect.sizeDelta = new Vector2(22f, 22f);
			rect.anchoredPosition = offset;
			TextMeshProUGUI text = Ui.Text(rect, words, 16f, true, "onBackground", TextAlignmentOptions.Center);
			text.enableWordWrapping = false;
			Ui.Stretch(text.rectTransform);
		}

		/// <summary>A button with a name on its first line and words under it (what it does or costs), as wide as given.</summary>
		private static ThemedButton TwoLines(Transform parent, string name, string detail, System.Action click, ButtonKind kind, float wide)
		{
			ThemedButton button = WorkbenchUi.Small(parent, name, click, kind, wide, 62f);
			button.label.fontSize = 18f;
			button.label.enableWordWrapping = false;
			button.label.overflowMode = TextOverflowModes.Ellipsis;
			button.label.alignment = TextAlignmentOptions.Top;
			Ui.Stretch(button.label.rectTransform, 10f, 7f, 10f, 28f);
			TextMeshProUGUI under = Ui.Text(button.transform, detail, 14f, false, kind == ButtonKind.Plain ? "muted" : "onBackground", TextAlignmentOptions.Bottom);
			under.enableWordWrapping = false;
			under.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Stretch(under.rectTransform, 10f, 30f, 10f, 9f);
			LayoutElement size = button.GetComponent<LayoutElement>();
			float fit = Mathf.Max(wide, Mathf.Max(button.label.preferredWidth, under.preferredWidth) + 24f);
			size.preferredWidth = fit;
			size.minWidth = fit;
			size.minHeight = 62f;
			return button;
		}

		private void Clear()
		{
			for (int i = holder.childCount - 1; i >= 0; i--)
			{
				GameObject child = holder.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					Object.Destroy(child);
				}
				else
				{
					Object.DestroyImmediate(child);
				}
			}
			portrait = null;
		}
	}
}
