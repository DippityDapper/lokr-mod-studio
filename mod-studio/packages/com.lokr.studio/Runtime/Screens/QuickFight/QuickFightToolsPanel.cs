using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The fight box's testing tools (D4), a card at the top of the quick fight's side column while open (Tools on its top bar, or Tools for it in a portrait's menu): the unit they act on (each unit standing, the one whose turn it is picked first), then for it Refill actions and walk, Reset cooldowns, its health typed (0 defeats it), its level (Lvl 1 to 3, in place, keeping its damage), a status put on (picked by name from the game's and the mods' statuses, its turns typed or for good) and those on it taken off, and Take out of the fight; for the whole fight Reset every unit's cooldowns and Restart the turn; and adding a unit (the mods' or the game's, on the player's side or the enemies', on a free hex or a hex clicked on the stage). Each tool acts through the page (QuickFightPage.UseTool), said in What happened.</summary>
	public sealed class QuickFightToolsPanel
	{
		/// <summary>The status picker open.</summary>
		public const string StatusPicker = "status";

		/// <summary>The unit picker open.</summary>
		public const string UnitPicker = "unit";

		/// <summary>The width of a row's label, so the rows' controls line up, in canvas units.</summary>
		public const float LabelWidth = 76f;

		/// <summary>The height of a picker's list, in canvas units (five rows).</summary>
		public const float PickerHeight = 230f;

		/// <summary>The text size of the card's rows.</summary>
		public const float RowText = 18f;

		private readonly QuickFightPage page;

		private readonly RectTransform card;

		private readonly RectTransform content;

		private List<PickerItem> statusItems;

		private List<PickerItem> unitItems;

		private string statusName;

		private string addName;

		private bool revealPicker;

		private RectTransform pickerBox;

		/// <summary>The card of a page, laid out (hidden) in the side column.</summary>
		public QuickFightToolsPanel(QuickFightPage page, Transform side)
		{
			this.page = page;
			VerticalLayoutGroup box = UiAnchors.Register("quick_fight.tools", Ui.Card(side, Ui.Pad(16, 10, 10, 12), 6f));
			box.name = "Tools";
			card = (RectTransform)box.transform;
			LayoutElement size = Ui.Size(box, flexibleHeight: 1f);
			size.minHeight = 260f;
			HorizontalLayoutGroup head = Ui.Row(card, 8f, null, "Tools heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI title = Ui.Text(head.transform, StudioText.Get("quick_fight.tools.title"), 22f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(title, flexibleWidth: 1f);
			WorkbenchUi.Small(head.transform, StudioText.Get("quick_fight.tools.close"), page.CloseTools, ButtonKind.Plain, 80f, 38f).name = "Close tools";
			ScrollRect scroll = Ui.List(card, out content, 8f);
			scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 16, 2, 8);
			Ui.Size(scroll, flexibleHeight: 1f, flexibleWidth: 1f);
			FitContent fit = scroll.gameObject.AddComponent<FitContent>();
			fit.content = content;
			fit.least = 200f;
			card.gameObject.SetActive(false);
		}

		/// <summary>Whether the card shows.</summary>
		public bool Open => card != null && card.gameObject.activeSelf;

		/// <summary>The card (tests).</summary>
		public RectTransform Card => card;

		/// <summary>The unit (an index) the tools act on, or -1.</summary>
		public int Unit { get; private set; } = -1;

		/// <summary>The status picked to put on (an id, "" while none).</summary>
		public string Status { get; private set; } = "";

		/// <summary>The turns a status is put on for (-1 for good).</summary>
		public int Turns { get; private set; } = 2;

		/// <summary>The unit picked to add (an id, "" while none).</summary>
		public string Adding { get; private set; } = "";

		/// <summary>Whether a unit added goes on the player's side (else the enemies').</summary>
		public bool AddAlly { get; private set; }

		/// <summary>The picker open in the card (StatusPicker, UnitPicker), or null.</summary>
		public string Picking { get; private set; }

		/// <summary>Whether the card is to be laid out again on the page's next frame (after a value typed in it was taken, so the field isn't taken away while it is still being left).</summary>
		public bool Stale { get; set; }

		/// <summary>Shows the card on a unit (an index; -1: the unit whose turn it is), or hides it.</summary>
		public void Show(bool open, int unit = -1)
		{
			card.gameObject.SetActive(open);
			if (open)
			{
				Unit = unit;
				Fill();
			}
		}

		/// <summary>Picks the unit the tools act on (an index).</summary>
		public void Pick(int unit)
		{
			Unit = unit;
			Picking = Picking == StatusPicker ? null : Picking;
			Fill();
		}

		/// <summary>Picks the status to put on, by id (and its name, null: worked out).</summary>
		public void PickStatus(string id, string name = null)
		{
			Status = id ?? "";
			statusName = name;
			Picking = null;
			Fill();
		}

		/// <summary>Picks the unit to add, by id (and its name, null: worked out), and its side.</summary>
		public void PickAdding(string id, bool ally, string name = null)
		{
			Adding = id ?? "";
			AddAlly = ally;
			addName = name;
			Picking = null;
			Fill();
		}

		/// <summary>Opens a picker in the card (null: none), folding another; the card scrolled to show it.</summary>
		public void OpenPicker(string picker)
		{
			Picking = picker;
			revealPicker = picker != null;
			Fill();
		}

		/// <summary>Lays the card's rows out again as the fight stands now (unless a field of it is being typed in, when keep is set).</summary>
		public void Fill(bool keep = false)
		{
			if (!Open)
			{
				return;
			}
			if (keep && content.GetComponentsInChildren<TMP_InputField>().Any(f => f.isFocused))
			{
				return;
			}
			Stale = false;
			pickerBox = null;
			Clear(content);
			QuickFight fight = page.Session.Fight;
			IReadOnlyList<FightUnitState> units = fight?.Units ?? new List<FightUnitState>();
			List<FightUnitState> standing = units.Where(u => !u.dead && !u.gone && !u.notInOrder).ToList();
			bool over = fight == null || fight.Over;
			if (!standing.Any(u => u.index == Unit))
			{
				int turn = page.TurnUnit;
				Unit = standing.Any(u => u.index == turn) ? turn : standing.FirstOrDefault()?.index ?? -1;
			}
			if (over)
			{
				Note(StudioText.Get("quick_fight.tools.after_end"));
			}
			else if (Unit < 0)
			{
				Note(StudioText.Get("quick_fight.tools.none"));
			}
			else
			{
				UnitRows(fight, units, standing);
			}
			FightRows(fight, over);
			if (!over)
			{
				AddRows();
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(content);
			if (revealPicker && pickerBox != null)
			{
				UiAnchors.Reveal(pickerBox);
			}
			revealPicker = false;
		}

		private void UnitRows(QuickFight fight, IReadOnlyList<FightUnitState> units, List<FightUnitState> standing)
		{
			FightUnitState state = standing.First(u => u.index == Unit);
			string name = page.Names.Unit(Unit, units);
			HorizontalLayoutGroup who = Row("Tools unit");
			Label(who.transform, StudioText.Get("quick_fight.tools.unit"));
			FlowLayout chips = SentenceView.Flow(who.transform, "Units");
			chips.wordGap = 6f;
			chips.lineGap = 6f;
			Ui.Size(chips, flexibleWidth: 1f);
			foreach (FightUnitState each in standing)
			{
				int index = each.index;
				ThemedButton chip = WorkbenchUi.Small(chips.transform, page.Names.Unit(index, units), () => Pick(index), index == Unit ? ButtonKind.Primary : ButtonKind.Plain, 44f, 38f);
				chip.name = "Tools unit " + index.ToString(CultureInfo.InvariantCulture);
				chip.label.fontSize = 17f;
			}
			FlowLayout turn = Flow("Tools turn");
			ThemedButton refill = WorkbenchUi.Small(turn.transform, StudioText.Get("quick_fight.tools.refill"), () => page.UseTool(() => fight.RefillTurn(Unit), name), ButtonKind.Plain, 120f, 42f);
			refill.name = "Refill";
			Ui.Tooltip(refill.gameObject, () => StudioText.Get("quick_fight.tools.refill_tip", ("unit", name)));
			ThemedButton cooldowns = WorkbenchUi.Small(turn.transform, StudioText.Get("quick_fight.tools.cooldowns"), () => page.UseTool(() => fight.ResetCooldowns(Unit), name), ButtonKind.Plain, 120f, 42f);
			cooldowns.name = "Reset cooldowns";
			Ui.Tooltip(cooldowns.gameObject, () => StudioText.Get("quick_fight.tools.cooldowns_tip", ("unit", name)));
			HorizontalLayoutGroup life = Row("Tools health");
			life.childAlignment = TextAnchor.UpperLeft;
			Label(life.transform, StudioText.Get("quick_fight.tools.health"));
			int most = Mathf.Max(1, Mathf.RoundToInt(state.healthMax));
			TypedBox.Number(life.transform, "Tool health", null, Mathf.RoundToInt(state.health), NumberRule.Wholes(0, most), value => page.UseTool(() => fight.SetHealth(Unit, (float)value), name, refill: false), 80f, RowText);
			TextMeshProUGUI of = Ui.Text(life.transform, StudioText.Get("quick_fight.tools.health_of", ("most", most)), RowText - 1f, false, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(of, -1f, 40f, 1f);
			(int level, int levels) = page.Session.LevelOf(Unit);
			HorizontalLayoutGroup grow = Row("Tools level");
			Label(grow.transform, StudioText.Get("quick_fight.tools.level"));
			for (int each = 1; each <= Mathf.Max(1, levels); each++)
			{
				int chosen = each;
				ThemedButton pick = WorkbenchUi.Small(grow.transform, StudioText.Get("quick_fight.tools.level_n", ("level", chosen)), () => page.UseTool(() => page.Session.SetLevel(Unit, chosen), name, level: chosen), chosen == level ? ButtonKind.Primary : ButtonKind.Plain, 64f, 40f);
				pick.name = "Level " + chosen.ToString(CultureInfo.InvariantCulture);
				pick.interactable = levels > 1;
				Ui.Tooltip(pick.gameObject, () => StudioText.Get("quick_fight.tools.level_tip", ("unit", name), ("level", chosen)));
			}
			Ui.Space(grow.transform);
			HorizontalLayoutGroup status = Row("Tools status");
			Label(status.transform, StudioText.Get("quick_fight.tools.status"));
			ThemedButton choose = WorkbenchUi.Small(status.transform, Status.Length == 0 ? StudioText.Get("quick_fight.tools.pick_status") : statusName ?? page.Names.Status(Status), () => OpenPicker(Picking == StatusPicker ? null : StatusPicker), Picking == StatusPicker ? ButtonKind.Primary : ButtonKind.Plain, 150f, 40f);
			choose.name = "Pick a status";
			choose.label.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement chooseSize = choose.GetComponent<LayoutElement>();
			chooseSize.minWidth = 120f;
			chooseSize.preferredWidth = Mathf.Min(chooseSize.preferredWidth, 220f);
			chooseSize.flexibleWidth = 1f;
			ThemedButton put = WorkbenchUi.Small(status.transform, StudioText.Get("quick_fight.tools.put_on"), () =>
			{
				if (Status.Length == 0)
				{
					OpenPicker(StatusPicker);
					return;
				}
				page.UseTool(() => fight.PutStatus(Unit, Status, Turns), name, Status);
			}, ButtonKind.Primary, 80f, 40f);
			put.name = "Put on";
			HorizontalLayoutGroup turnsRow = Row("Tools turns");
			turnsRow.childAlignment = TextAnchor.UpperLeft;
			Label(turnsRow.transform, StudioText.Get("quick_fight.tools.turns"));
			TypedBox.Number(turnsRow.transform, "Tool turns", null, Turns, GamePanel.TurnsRule(), value =>
			{
				Turns = (int)Math.Round(value);
				Stale = true;
				return null;
			}, 120f, RowText);
			TextMeshProUGUI turnsNow = Ui.Text(turnsRow.transform, GamePanel.TurnsWords(Turns), RowText - 1f, false, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(turnsNow, -1f, 40f, 1f);
			if (Picking == StatusPicker)
			{
				Picker(StudioText.Get("quick_fight.tools.status_search"), statusItems ?? (statusItems = GamePicks.Statuses(page.Session.ModsRoot)), Status, picked => PickStatus(picked.Id, picked.Name));
			}
			List<(string id, int turns)> on = state.statuses.Select((s, i) => (s, i < state.statusTurns.Count ? state.statusTurns[i] : -1)).Where(s => page.Names.Shows(s.Item1)).ToList();
			if (on.Count > 0)
			{
				HorizontalLayoutGroup off = Row("Tools statuses");
				Label(off.transform, StudioText.Get("quick_fight.tools.on_now"));
				FlowLayout list = SentenceView.Flow(off.transform, "Statuses on");
				list.wordGap = 6f;
				list.lineGap = 6f;
				Ui.Size(list, flexibleWidth: 1f);
				foreach ((string id, int turns) each in on)
				{
					string taken = each.id;
					string shown = page.Names.Status(taken);
					ThemedButton chip = WorkbenchUi.Small(list.transform, StudioText.Get("quick_fight.tools.status_chip", ("status", shown), ("turns", each.turns > 0 ? GamePanel.TurnsWords(each.turns) : GamePanel.TurnsWords(GamePanel.ForGood))), () => page.UseTool(() => fight.TakeStatus(Unit, taken), name, taken), ButtonKind.Plain, 44f, 38f);
					chip.name = "Take off " + taken;
					chip.label.fontSize = 17f;
					Ui.Tooltip(chip.gameObject, () => StudioText.Get("quick_fight.tools.status_chip_tip", ("status", shown), ("unit", name)));
				}
			}
			FlowLayout leave = Flow("Tools remove");
			WorkbenchUi.Small(leave.transform, StudioText.Get("quick_fight.tools.remove"), () => page.UseTool(() => fight.RemoveUnit(Unit), name), ButtonKind.Plain, 120f, 42f).name = "Take out";
		}

		private void FightRows(QuickFight fight, bool over)
		{
			Ui.Fill(content, "muted", 0.35f, "Tools divider").gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;
			TextMeshProUGUI heading = Ui.Text(content, StudioText.Get("quick_fight.tools.fight"), RowText + 1f, true, "text");
			heading.name = "Tools fight heading";
			FlowLayout row = Flow("Tools fight");
			ThemedButton all = WorkbenchUi.Small(row.transform, StudioText.Get("quick_fight.tools.cooldowns_all"), () => page.UseTool(() => fight.ResetCooldowns(-1)), ButtonKind.Plain, 120f, 42f);
			all.name = "Reset every cooldown";
			all.interactable = !over;
			int whose = fight?.TurnStartUnit ?? -1;
			string turnName = whose >= 0 ? page.Names.Unit(whose, fight.Units) : "";
			ThemedButton again = WorkbenchUi.Small(row.transform, StudioText.Get("quick_fight.tools.restart_turn"), () => page.RestartTurn(), ButtonKind.Primary, 120f, 42f);
			again.name = "Restart the turn";
			again.interactable = whose >= 0;
			Ui.Tooltip(again.gameObject, () => StudioText.Get("quick_fight.tools.restart_turn_tip", ("unit", turnName)));
			Ui.WhyDisabled(again, () => StudioText.Sentence(QuickFightWords.ToolRefusal(FightToolRefusals.NoTurnStart)));
		}

		private void AddRows()
		{
			TextMeshProUGUI heading = Ui.Text(content, StudioText.Get("quick_fight.tools.add"), RowText + 1f, true, "text");
			heading.name = "Tools add heading";
			HorizontalLayoutGroup pickRow = Row("Tools add unit");
			ThemedButton choose = WorkbenchUi.Small(pickRow.transform, Adding.Length == 0 ? StudioText.Get("quick_fight.tools.pick_unit") : addName ?? page.Names.Plain(Adding), () => OpenPicker(Picking == UnitPicker ? null : UnitPicker), Picking == UnitPicker ? ButtonKind.Primary : ButtonKind.Plain, 150f, 40f);
			choose.name = "Pick a unit";
			choose.label.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement chooseSize = choose.GetComponent<LayoutElement>();
			chooseSize.minWidth = 120f;
			chooseSize.preferredWidth = Mathf.Min(chooseSize.preferredWidth, 240f);
			chooseSize.flexibleWidth = 1f;
			foreach (bool side in new[] { true, false })
			{
				bool ally = side;
				ThemedButton pick = WorkbenchUi.Small(pickRow.transform, ally ? StudioText.Get("quick_fight.tools.ally") : StudioText.Get("quick_fight.tools.enemy"), () =>
				{
					AddAlly = ally;
					Fill();
				}, AddAlly == ally ? ButtonKind.Primary : ButtonKind.Plain, 60f, 40f);
				pick.name = ally ? "Add on your side" : "Add as an enemy";
			}
			if (Picking == UnitPicker)
			{
				Picker(StudioText.Get("quick_fight.tools.unit_search"), unitItems ?? (unitItems = GamePicks.Units(page.Session.ModsRoot)), Adding, picked => PickAdding(picked.Id, AddAlly, picked.Name));
			}
			FlowLayout where = Flow("Tools add where");
			ThemedButton free = WorkbenchUi.Small(where.transform, StudioText.Get("quick_fight.tools.free_hex"), () => page.AddUnit(Adding, AddAlly, null, addName), ButtonKind.Go, 120f, 42f);
			free.name = "Add on a free hex";
			ThemedButton hex = WorkbenchUi.Small(where.transform, StudioText.Get("quick_fight.tools.pick_hex"), () => page.PickHex(Adding, AddAlly, addName), page.PickingHex ? ButtonKind.Primary : ButtonKind.Plain, 100f, 42f);
			hex.name = "Pick a hex";
			free.interactable = hex.interactable = Adding.Length > 0;
			Ui.WhyDisabled(free, () => StudioText.Sentence(StudioText.Get("quick_fight.tools.why.pick_first")));
			Ui.WhyDisabled(hex, () => StudioText.Sentence(StudioText.Get("quick_fight.tools.why.pick_first")));
		}

		/// <summary>A searchable list under the row that opened it: a search box over the items, a click picking one; Close the list folds it.</summary>
		private void Picker(string hint, IReadOnlyList<PickerItem> items, string chosen, Action<PickerItem> take)
		{
			VerticalLayoutGroup box = Ui.Column(content, 6f, Ui.Pad(0, 0, 2, 4), "Tools picker");
			pickerBox = (RectTransform)box.transform;
			SearchList list = SearchList.Build(box.transform, hint, items, PickerHeight, null, take, string.IsNullOrEmpty(chosen) ? null : chosen).ShrinkToRows();
			WorkbenchUi.Small(box.transform, StudioText.Get("quick_fight.tools.close_list"), () => OpenPicker(null), ButtonKind.Plain, 120f, 38f).name = "Close the list";
			if (Application.isPlaying)
			{
				list.Field.ActivateInputField();
			}
		}

		private HorizontalLayoutGroup Row(string name)
		{
			HorizontalLayoutGroup row = Ui.Row(content, 8f, null, name);
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			return row;
		}

		private FlowLayout Flow(string name)
		{
			FlowLayout flow = SentenceView.Flow(content, name);
			flow.wordGap = 8f;
			flow.lineGap = 6f;
			return flow;
		}

		private static void Label(Transform row, string text)
		{
			TextMeshProUGUI label = Ui.Text(row, text, RowText, true, "text", TextAlignmentOptions.MidlineLeft);
			label.enableWordWrapping = false;
			LayoutElement size = Ui.Size(label, LabelWidth, 40f);
			size.minWidth = LabelWidth;
		}

		private void Note(string text)
		{
			TextMeshProUGUI note = Ui.Text(content, text, RowText, false, "muted");
			note.name = "Tools note";
		}

		private static void Clear(RectTransform rect)
		{
			for (int i = rect.childCount - 1; i >= 0; i--)
			{
				GameObject child = rect.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(child);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(child);
				}
			}
		}
	}
}
