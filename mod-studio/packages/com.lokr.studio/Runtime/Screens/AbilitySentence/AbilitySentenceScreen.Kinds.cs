using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The sentence's further kinds on the screen (B15): a summon's unit picked from the mod's and the game's (B2's picker), the status card (a status of its own, made new or changed, or an always-on ability's body), the mod's statuses each once with who gives them, the "+" offering an "if", one of two at random, several times, and an always-on ability's each turn and when hit, how many times and a condition's health typed, and a formula of one's own in any amount, typed in B12's code box with B1's live result ("= 9 for Gerald"). Each piece is named for the tests.</summary>
	public sealed partial class AbilitySentenceScreen
	{
		/// <summary>Gives the editor what its further kinds' checks ask of the content: whether a unit is there and has a name.</summary>
		private void WireKinds()
		{
			editor.UnitExists = id => live?.Content == null || string.IsNullOrEmpty(id) || live.Content.Catalogue.Unit(id) != null;
			editor.UnitNamed = id =>
			{
				Lokr.Studio.CatalogueUnit unit = live?.Content?.Catalogue.Unit(id);
				return unit == null || live.Content.Catalogue.UnitName(unit) != null;
			};
		}

		/// <summary>Opens a further kind's slot its own way (a summon's unit in the unit picker, an always-on ability's body on its card); whether it did.</summary>
		private bool OpenKindSlot(LinePart part)
		{
			switch (part.Slot.Field)
			{
				case SlotField.Unit:
					PickSummon(part);
					return true;
				case SlotField.Body:
					OpenStatusCard(null);
					return true;
				default:
					return false;
			}
		}

		/// <summary>Opens the units a summon can call (the mod's own first, then the game's, then the other mods'), to set a summon's unit to one.</summary>
		public void PickSummon(LinePart part)
		{
			ClosePopover();
			if (app == null || live == null)
			{
				return;
			}
			string key = part.Key;
			List<PickerItem> items = AdvancedIdPickers.Units(live.Content, AdvancedIdPickers.ModOf(advanced));
			app.ShowDialog(new CataloguePicker(StudioText.Get("ability_screen.summon.pick_title"), StudioText.Get("ability_screen.summon.pick_intro"), items, item =>
			{
				LinePart now = Current(key);
				if (now?.Slot != null)
				{
					editor.SetUnit(now.Slot, item.Id);
				}
			}));
		}

		/// <summary>The card of a status by id (of this ability's own, or another of the mod's abilities' shown as it is there), or of the always-on ability's body (null); done called with the id once written.</summary>
		public StatusCardDialog OpenStatusCard(string statusId, Action<string> done = null)
		{
			ClosePopover();
			StatusBody body;
			List<string> users = new List<string>();
			if (statusId == null)
			{
				body = editor.Draft.Always ?? new StatusBody();
			}
			else
			{
				ModStatus known = SafeStatuses().FirstOrDefault(s => s.Id == statusId);
				body = editor.Draft.Statuses.FirstOrDefault(c => c.Id == statusId)?.Body ?? known?.Body ?? new StatusBody { Icon = "Fortify" };
				users = known?.UsedBy.Select(AbilityName).ToList() ?? new List<string>();
			}
			StatusCardDialog card = new StatusCardDialog(editor, statusId, body, users, done);
			app?.ShowDialog(card);
			return card;
		}

		/// <summary>Makes a new status of the ability's own and opens its card; once written, the slot it was asked from gives it.</summary>
		public StatusCardDialog NewStatus(LinePart part)
		{
			string key = part?.Key;
			string id = editor.NewStatusId(StudioText.Get("ability_screen.status.new_name"), SafeStatuses().Select(s => s.Id));
			return OpenStatusCard(id, made =>
			{
				LinePart now = key != null ? Current(key) : null;
				if (now?.Slot != null && made != null)
				{
					editor.Apply(now.Slot, new SlotChoice(made, made, false));
				}
			});
		}

		/// <summary>The mod's statuses of its own (AbilityEditor.ModStatuses), none when they can't be read.</summary>
		private List<ModStatus> SafeStatuses()
		{
			try
			{
				return editor.ModStatuses();
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN the mod's statuses couldn't be listed: " + exception.Message);
				return new List<ModStatus>();
			}
		}

		/// <summary>An ability of the mod by its name (this one's as it is now), else its id.</summary>
		private string AbilityName(string id)
		{
			if (id == editor.GameId)
			{
				return NameOrNew();
			}
			return AbilityFiles.Text(modRoot, "SKILL_" + id + "_NAME", StudioText.Current.Code) ?? AbilityFiles.Text(modRoot, "SKILL_" + id + "_NAME", StudioText.English) ?? id;
		}

		/// <summary>How many of the mod's own statuses the status popover shows before they scroll (a mod of many, the Pixel Prototype's, pushed the popover's New status off a 1080 screen).</summary>
		public const int StatusesShown = 3;

		/// <summary>The height a row of the mod's own statuses takes in the status popover, in canvas units.</summary>
		public const float StatusRowHeight = 58f;

		/// <summary>The status slot's own part of its popover: the mod's statuses of its own each once (with who gives each) to pick, scrolling past StatusesShown, the card of the one picked when it is this ability's, and a new one.</summary>
		private void StatusCards(RectTransform panel, LinePart part, AbilityEffect effect)
		{
			List<ModStatus> statuses = SafeStatuses();
			if (statuses.Count > 0)
			{
				Ui.Text(panel, StudioText.Get("ability_screen.status.mods"), 16f, false, "muted");
				Transform holder = panel;
				if (statuses.Count > StatusesShown)
				{
					ScrollRect list = Ui.List(panel, out RectTransform rows, 6f);
					Ui.Size(list, height: StatusesShown * StatusRowHeight);
					list.name = "Mod statuses";
					holder = rows;
				}
				foreach (ModStatus status in statuses)
				{
					string id = status.Id;
					string users = status.UsedBy.Count == 0 ? StudioText.Get("ability_screen.status.used_by_none") : StudioText.Get("ability_screen.status.used_by", ("abilities", StudioText.List(status.UsedBy.Select(AbilityName))));
					ThemedButton chip = SentenceView.WrapChip(holder, StudioText.Get("ability_screen.status.mod_status", ("name", GameNames.Status(id)), ("users", users)), effect?.StatusId == id ? "slotStatus" : "text", () =>
					{
						ClosePopover();
						if (effect?.StatusId != id)
						{
							editor.Apply(part.Slot, new SlotChoice(id, id, false));
						}
					});
					chip.name = "Mod status " + id;
				}
			}
			if (effect?.StatusId != null && editor.Draft.Statuses.Any(c => c.Id == effect.StatusId))
			{
				string id = effect.StatusId;
				SentenceView.WrapChip(panel, StudioText.Get("ability_screen.status.edit", ("name", GameNames.Status(id))), "text", () => OpenStatusCard(id)).name = "Edit status";
			}
			SentenceView.WrapChip(panel, StudioText.Get("ability_screen.status.new"), "text", () => NewStatus(part)).name = "New status";
		}

		/// <summary>The typed boxes of the further kinds' slots (how many times, a condition's health); whether the slot is one of them.</summary>
		private bool TypedKind(RectTransform panel, LinePart part)
		{
			switch (part.Slot.Field)
			{
				case SlotField.Times:
					Typed(panel, "times", editor.Draft.Repeat, NumberRule.Wholes(1, AbilitySentence.MostTimes), value => PickValue(part, (int)value), StudioText.Get("ability_screen.typed.times"));
					return true;
				case SlotField.ConditionValue:
					Typed(panel, "condition health", EffectOf(part)?.If?.Value, NumberRule.Wholes(1, 999), value => PickValue(part, (int)value), StudioText.Get("ability_screen.typed.health"));
					return true;
				default:
					return false;
			}
		}

		/// <summary>An amount's formula of one's own under its other choices: a code box for formulas (B12), checked as the game reads it, its result for the caster on the stage beside it (B1), taken when Enter is pressed or the box is left.</summary>
		private void OwnFormula(RectTransform panel, LinePart part)
		{
			Ui.Text(panel, StudioText.Get("ability_screen.formula.own"), 17f, false, "muted");
			AbilityAmount now = part.Slot.Value is AbilityAmount amount ? amount : AbilityAmount.Flat(1);
			string key = part.Key;
			TextMeshProUGUI result = null;
			CodeBox box = CodeBox.Make(panel, new CodeBoxOptions
			{
				Language = CodeLanguage.Formula,
				Text = now.IsFormula ? now.Text : "",
				TextSize = 17f,
				LeastLines = 1,
				MostHeight = 120f,
				LineNumbers = false,
				Tools = false,
				Bigger = false,
				Hint = StudioText.Get("ability_screen.formula.hint"),
				Apply = text =>
				{
					if (string.IsNullOrWhiteSpace(text))
					{
						return null;
					}
					LinePart current = Current(key);
					string problem = editor.SetFormula(current?.Slot, text);
					if (problem == null)
					{
						ClosePopover();
					}
					return problem;
				},
				Typing = text =>
				{
					if (result != null)
					{
						result.text = FormulaWords(text);
					}
				}
			});
			box.name = "Own formula";
			Ui.Size(box, flexibleWidth: 1f).minWidth = 0f;
			result = Ui.Text(panel, now.IsFormula ? FormulaWords(now.Text) : "", 16f, false, "muted");
			result.name = "Formula result";
		}

		/// <summary>A formula's result for the caster on the stage ("= 9 for Gerald", "depends on the target"), or "" when there is nothing to say.</summary>
		private string FormulaWords(string formula)
		{
			try
			{
				return AdvancedResults.Words(advanced, formula) ?? "";
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN a formula's result couldn't be worked out: " + exception.Message);
				return "";
			}
		}

		/// <summary>The rows "+" offers beyond a following effect's kinds: an "if", one of two at random, several times; for an always-on ability, what it does each turn and when hit.</summary>
		private List<(string, string, bool, Action)> MoreRows()
		{
			List<(string, string, bool, Action)> rows = new List<(string, string, bool, Action)>();
			if (editor.CanAddThen)
			{
				rows.Add((StudioText.Get("ability_screen.add.if"), StudioText.Get("ability_screen.add.if_note"), false, () => editor.AddConditioned(ConditionKind.HasStatus)));
				rows.Add((StudioText.Get("ability_screen.add.one_of"), StudioText.Get("ability_screen.add.one_of_note"), false, () => editor.AddConditioned(ConditionKind.Chance)));
			}
			if (editor.CanRepeat && editor.Draft.Repeat == 1)
			{
				rows.Add((StudioText.Get("ability_screen.add.times"), StudioText.Get("ability_screen.add.times_note"), false, () => editor.SetRepeat(2)));
			}
			if (editor.CanAddAlways(true))
			{
				rows.Add((StudioText.Get("ability_screen.add.each_turn"), null, false, () => editor.AddAlways(true)));
			}
			if (editor.CanAddAlways(false))
			{
				rows.Add((StudioText.Get("ability_screen.add.when_hit"), null, false, () => editor.AddAlways(false)));
			}
			return rows;
		}

		/// <summary>What a further kind's stepped number means, in a line under it, or null for another slot.</summary>
		private string KindMeaning(LinePart part, int value)
		{
			switch (part.Slot?.Field)
			{
				case SlotField.Times:
					return StudioText.Plural("ability_screen.meaning.times", value);
				case SlotField.ConditionValue:
					return StudioText.Plural("ability_screen.meaning.condition_health", value);
				default:
					return null;
			}
		}

		/// <summary>A further kind's slot's popover title, or null for another slot.</summary>
		private static string KindAsk(SlotField field)
		{
			switch (field)
			{
				case SlotField.Unit:
					return StudioText.Get("ability_screen.ask.unit");
				case SlotField.Moves:
					return StudioText.Get("ability_screen.ask.moves");
				case SlotField.Times:
					return StudioText.Get("ability_screen.ask.times");
				case SlotField.Condition:
					return StudioText.Get("ability_screen.ask.condition");
				case SlotField.ConditionStatus:
					return StudioText.Get("ability_screen.ask.condition_status");
				case SlotField.ConditionValue:
					return StudioText.Get("ability_screen.ask.condition_health");
				case SlotField.Body:
					return StudioText.Get("ability_screen.ask.body");
				case SlotField.EachTurn:
					return StudioText.Get("ability_screen.ask.each_turn");
				case SlotField.WhenHit:
					return StudioText.Get("ability_screen.ask.when_hit");
				default:
					return null;
			}
		}
	}
}
