using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The Game panel's fight controls (shown only in a fight): the fight's (restart it or its room, win, lose, beat the enemies, next room, heal everyone, refill, unlimited actions, the AI playing the player's side, pause, step a turn, speed), each unit with its health, armor, actions and statuses and, opened, its own (defeat or revive, health, who plays it, statuses, Edit this), and adding a unit; what the game answered said under the controls.</summary>
	public sealed partial class GamePanel
	{
		/// <summary>The speeds the speed control steps through.</summary>
		public static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f, 4f };

		/// <summary>The turns a status is put on for unless changed.</summary>
		public const int DefaultStatusTurns = 2;

		/// <summary>The fewest turns a status is put on for.</summary>
		public const int LeastStatusTurns = 1;

		/// <summary>The most turns a status is put on for with the stepper (past it: for good).</summary>
		public const int MostStatusTurns = 9;

		/// <summary>The most turns a status is put on for when typed.</summary>
		public const int MostTypedTurns = 999;

		/// <summary>The turns that put a status on for good (the game's modifier never runs out at −1).</summary>
		public const int ForGood = -1;

		private readonly Dictionary<string, RectTransform> pickerOpener = new Dictionary<string, RectTransform>();

		private readonly List<LayoutElement> groupLabels = new List<LayoutElement>();

		private float pickedFrom = -1f;

		private string pickedBack;

		private string expanded;

		private string spawnDef = "";

		private string spawnSide = FightSides.Enemy;

		private string statusId = "";

		private int statusTurns = DefaultStatusTurns;

		private string answer;

		private bool answerProblem;

		private bool answerUnmarked;

		private string answerArea;

		private bool asking;

		private int answerFight;

		private string picking;

		private string statusName;

		private string spawnName;

		private List<PickerItem> statusItems;

		private List<PickerItem> unitItems;

		/// <summary>The picker open in the panel: a status for the opened unit.</summary>
		private const string StatusPicker = "status";

		/// <summary>The picker open in the panel: a unit to add.</summary>
		private const string UnitPicker = "unit";

		/// <summary>The height of a picker's list in the panel (five rows), in canvas units.</summary>
		public const float PickerHeight = 5 * RunSetupUi.RowPitch;

		/// <summary>The picker open in the panel (status or unit), or null.</summary>
		public string Picking => picking;

		/// <summary>What the game answered to the last control, in words ("" before the first).</summary>
		public string Answer => answer ?? "";

		/// <summary>Whether the last answer was a refusal.</summary>
		public bool AnswerProblem => answerProblem;

		/// <summary>The unit (runtime id) whose own controls are open, or null.</summary>
		public string Expanded => expanded;

		/// <summary>Lets go of the last control's answer (a new fight began), unless the game is still being asked.</summary>
		private void ForgetAnswer()
		{
			if (asking)
			{
				return;
			}
			answer = null;
			answerProblem = false;
			answerUnmarked = false;
			answerArea = null;
			expanded = null;
		}

		/// <summary>Lets go of an answer given in an earlier fight (one started since, while the panel was folded too), so it never comes back in this one.</summary>
		private void ForgetEarlierFights()
		{
			if (link != null && answer != null && answerFight != link.FightNumber)
			{
				ForgetAnswer();
			}
		}

		/// <summary>Whether the fight going on has its end decided, as its fightEnded told (the link's LastEnd for this fight).</summary>
		private bool Ended => link?.LastEnd != null && link.LastEnd.Fight == link.FightNumber;

		/// <summary>The fight's result said under its controls, from its fightEnded (won, lost, left, stopped), in place of the last control's answer ("Win: done"); nothing while a control is asked or before the end.</summary>
		private void SayEnd()
		{
			if (asking || !Ended)
			{
				return;
			}
			answer = EndWords(link.LastEnd.Result);
			answerProblem = false;
			answerUnmarked = link.LastEnd.Result != "victory";
			answerArea = Controls;
			answerFight = link.FightNumber;
			RefreshWords();
		}

		/// <summary>A fight's result as said under its controls.</summary>
		private static string EndWords(string result)
		{
			switch (result)
			{
				case "victory":
					return StudioText.Get("game.controls.ended_won");
				case "defeat":
					return StudioText.Get("game.controls.ended_lost");
				case "leftToMap":
					return StudioText.Get("game.controls.ended_left");
				default:
					return StudioText.Get("game.controls.ended_stopped");
			}
		}

		/// <summary>Opens a unit's own controls (null: none), closing another's; opened again, it closes.</summary>
		public void Expand(string unit)
		{
			expanded = expanded == unit ? null : unit;
			if (picking == StatusPicker)
			{
				picking = null;
			}
			if (answerArea != null && answerArea.StartsWith("unit:"))
			{
				answer = null;
			}
			statusId = "";
			statusName = null;
			statusTurns = DefaultStatusTurns;
			Refresh();
		}

		/// <summary>The fight's controls in three labelled rows (the fight: restart, next room, win, lose, beat the enemies; help: heal, refill, unlimited actions, the AI playing; time: pause, step, speed), a warning while the game's own options menu holds the fight, what the game answered under them, its units and adding a unit.</summary>
		private void BuildFight(Frame frame)
		{
			Divider();
			Ui.Text(content, StudioText.Get("game.controls.title"), HeadingSize, true, "text");
			FightContext fight = frame.Context.Fight;
			groupLabels.Clear();
			FlowLayout whole = Group(StudioText.Get("game.controls.group_fight"));
			Press(whole, StudioText.Get("game.controls.win"), FightControls.Win, true);
			Press(whole, StudioText.Get("game.controls.lose"), FightControls.Lose, true);
			Press(whole, StudioText.Get("game.controls.beat_enemies"), FightControls.BeatEnemies, true);
			Press(whole, StudioText.Get("game.controls.restart_fight"), FightControls.RestartFight);
			if (fight.Rooms > 1)
			{
				Press(whole, StudioText.Get("game.controls.restart_room"), FightControls.RestartRoom);
				Press(whole, StudioText.Get("game.controls.next_room"), FightControls.NextRoom);
			}
			FlowLayout help = Group(StudioText.Get("game.controls.group_help"));
			Press(help, StudioText.Get("game.controls.heal_all"), FightControls.HealAll, true);
			Press(help, StudioText.Get("game.controls.refill"), FightControls.Refill, true);
			Switch(help, StudioText.Get("game.controls.unlimited"), FightControls.Unlimited, f => f.Context.Fight?.Unlimited ?? false);
			Switch(help, StudioText.Get("game.controls.ai_plays"), FightControls.AiPlaysPlayer, f => f.Context.Fight?.AiPlaysPlayer ?? false);
			FlowLayout time = Group(StudioText.Get("game.controls.group_time"));
			ThemedButton pause = WorkbenchUi.Small(time.transform, StudioText.Get("game.controls.pause"), null, ButtonKind.Plain, 110f, 44f);
			pause.onClick.AddListener(() =>
			{
				bool paused = link?.Context.Fight?.Paused ?? false;
				string what = paused ? StudioText.Get("game.controls.go_on") : StudioText.Get("game.controls.pause");
				Ask(what, done => link.FightControl(FightControls.Pause, !paused, done), Controls);
			});
			binders.Add(f =>
			{
				bool paused = f.Context.Fight?.Paused ?? false;
				Relabel(pause, paused ? StudioText.Get("game.controls.go_on") : StudioText.Get("game.controls.pause"), 110f);
				WorkbenchPage.Face(pause, paused ? ButtonKind.Primary : ButtonKind.Plain);
			});
			Press(time, StudioText.Get("game.controls.step"), FightControls.Step, true);
			HorizontalLayoutGroup speedBox = Ui.Row(time.transform, 6f, null, "Speed");
			Label(speedBox.transform, StudioText.Get("game.controls.speed"));
			ThemedButton slower = WorkbenchUi.Small(speedBox.transform, StudioText.Get("game.controls.slower"), () => StepSpeed(-1), ButtonKind.Plain, 44f, 44f);
			TextMeshProUGUI speed = Ui.Text(speedBox.transform, "", LineSize, true, "text", TextAlignmentOptions.Center);
			speed.enableWordWrapping = false;
			FixedWidth(speed, Speeds.Select(GameWords.Speed));
			ThemedButton faster = WorkbenchUi.Small(speedBox.transform, StudioText.Get("game.controls.faster"), () => StepSpeed(1), ButtonKind.Plain, 44f, 44f);
			binders.Add(f =>
			{
				float now = f.Context.Fight?.Speed ?? 1f;
				speed.text = GameWords.Speed(now);
				slower.interactable = now > Speeds[0] + 0.001f;
				faster.interactable = now < Speeds[Speeds.Length - 1] - 0.001f;
			});
			float labels = groupLabels.Max(l => l.preferredWidth);
			foreach (LayoutElement label in groupLabels)
			{
				label.preferredWidth = labels;
				label.minWidth = labels;
			}
			AnswerLine(content, Controls, f => f.Context.Has(GameLayerKinds.Options) ? StudioText.Get("game.controls.options_open") : null);
			Divider();
			TextMeshProUGUI units = Ui.Text(content, "", HeadingSize, true, "text");
			binders.Add(f => units.text = StudioText.Plural("game.units.title", f.Context.Fight?.Units.Count ?? 0));
			BuildSpawn();
			foreach (FightUnit unit in fight.Units)
			{
				BuildUnit(unit);
			}
			foreach (Action<Frame> bind in binders.ToList())
			{
				bind(frame);
			}
		}

		/// <summary>Whether the fight proper goes on (after its opening, before its end decided), as the game needs for its controls that act on the fight (win, lose, beat the enemies, heal, refill, step, a unit's own, adding a unit); a game that doesn't say whether it has begun counts as going on until it is over.</summary>
		private bool GoingOn(Frame frame)
		{
			FightContext fight = frame.Context.Fight;
			return fight != null && fight.Fighting != false && !fight.Over && !Ended;
		}

		/// <summary>Keeps a control that acts on the fight off while it isn't going on (GoingOn), saying why on hover.</summary>
		private void OffUnlessGoingOn(ThemedButton button)
		{
			binders.Add(f => button.interactable = GoingOn(f));
			Ui.WhyDisabled(button, () => StudioText.Sentence(StudioText.Get("game.why.fight_not_going_on")));
		}

		/// <summary>Gives a value's text the width of the widest of the values it can show, so the buttons beside it never move as it changes.</summary>
		private static void FixedWidth(TextMeshProUGUI text, IEnumerable<string> values)
		{
			float wide = values.Select(v => text.GetPreferredValues(v).x).DefaultIfEmpty(0f).Max() + 10f;
			LayoutElement size = Ui.Size(text, Mathf.Max(56f, wide), 44f);
			size.minWidth = size.preferredWidth;
		}

		/// <summary>Where control answers show: under the fight's controls.</summary>
		private const string Controls = "controls";

		/// <summary>Where spawn answers show: under Add a unit.</summary>
		private const string Spawning = "spawn";

		/// <summary>How strongly a unit's card is tinted by its side's colour.</summary>
		public const float SideTint = 0.12f;

		/// <summary>A unit's card, tinted by its side (the player's blue, the enemy's red, a neutral one grey, a layer of the theme's swatch over the card): its name (numbered when others share it) with Controls and Edit this, then its side, who plays it, its numbers and statuses; opened, its own controls.</summary>
		private void BuildUnit(FightUnit shown)
		{
			string id = shown.Unit;
			VerticalLayoutGroup box = Ui.Column(content, 4f, Ui.Pad(12, 8, 8, 8), "Unit");
			Image back = box.gameObject.AddComponent<Image>();
			back.sprite = StudioTheme.Current.SpriteOf("card");
			back.type = Image.Type.Sliced;
			Color tint = StudioTheme.Current.ColorOf(shown.Ally ? "accent" : shown.Side == FightSides.Neutral ? "reach" : "area");
			tint.a = SideTint;
			Image side = Ui.Image(box.transform, StudioTheme.Current.HasSprite("swatch") ? "swatch" : "card", tint, "Side");
			side.raycastTarget = false;
			side.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			Ui.Stretch(side.rectTransform);
			side.transform.SetAsFirstSibling();
			HorizontalLayoutGroup head = Ui.Row(box.transform, 10f);
			TextMeshProUGUI name = Ui.Text(head.transform, "", LineSize, true, "text", TextAlignmentOptions.MidlineLeft);
			name.overflowMode = TextOverflowModes.Ellipsis;
			name.enableWordWrapping = false;
			Ui.Size(name, flexibleWidth: 1f);
			ThemedButton toggle = WorkbenchUi.Small(head.transform, StudioText.Get("game.unit.controls"), () => Expand(id), ButtonKind.Plain, 110f, 40f);
			if (expanded == id)
			{
				toggle.normalSprite = StudioTheme.Current.SpriteOf("button_pressed");
				toggle.image.sprite = toggle.normalSprite;
				toggle.raise = 0f;
				toggle.label.rectTransform.anchoredPosition = Vector2.zero;
			}
			if (editing.CharacterOf(shown.Def).mod != null)
			{
				string def = shown.Def;
				WorkbenchUi.Small(head.transform, StudioText.Get("game.edit_this"), () => EditUnit(def), ButtonKind.Primary, 110f, 40f);
			}
			TextMeshProUGUI numbers = Ui.Text(box.transform, "", NoteSize, false, "text");
			binders.Add(f =>
			{
				FightUnit unit = f.Context.Fight?.Unit(id);
				if (unit == null)
				{
					return;
				}
				name.text = GameWords.UnitName(f.Context, id);
				string statuses = GameWords.Statuses(unit);
				string stats = statuses.Length == 0 ? GameWords.Stats(unit) : StudioText.Get("game.unit.stats_statuses", ("stats", GameWords.Stats(unit)), ("statuses", statuses));
				numbers.text = StudioText.Get("game.unit.card", ("who", GameWords.SideAndControl(unit)), ("stats", stats));
			});
			if (expanded == id)
			{
				BuildUnitControls(box.transform, shown);
			}
		}

		/// <summary>An opened unit's own controls, a labelled row each: defeat or revive with its health down, up and full, and its exact health typed; who plays it; its level (B10: one button a level of its chain, changed in place in the running fight, as the game's live refresh changes a unit; only for a unit with more than one, as a game of protocol 3 tells); a status put on (picked by name from the game's and the mods' statuses, for some turns stepped or typed, or for good); its statuses to take off; what the game answered.</summary>
		private void BuildUnitControls(Transform box, FightUnit shown)
		{
			string id = shown.Unit;
			string area = "unit:" + id;
			HorizontalLayoutGroup life = Ui.Row(box, 8f, Ui.Pad(0, 0, 4, 0), "Health");
			Label(life.transform, StudioText.Get("game.unit.health_label"), UnitLabelWidth);
			ThemedButton less = WorkbenchUi.Small(life.transform, StudioText.Get("game.unit.less"), () => StepHealth(id, -1), ButtonKind.Plain, 44f, 44f);
			ThemedButton more = WorkbenchUi.Small(life.transform, StudioText.Get("game.unit.more"), () => StepHealth(id, 1), ButtonKind.Plain, 44f, 44f);
			ThemedButton full = WorkbenchUi.Small(life.transform, StudioText.Get("game.unit.full"), () => StepHealth(id, 0), ButtonKind.Plain, 70f, 44f);
			ThemedButton down = WorkbenchUi.Small(life.transform, StudioText.Get("game.unit.kill"), null, ButtonKind.Plain, 100f, 44f);
			down.onClick.AddListener(() =>
			{
				FightUnit unit = Current(id);
				if (unit == null)
				{
					return;
				}
				string name = GameWords.UnitName(link.Context, id);
				if (unit.Defeated)
				{
					Ask(StudioText.Get("game.unit.revived", ("unit", name)), done => link.ReviveUnit(id, done), area, id);
				}
				else
				{
					Ask(StudioText.Get("game.unit.killed", ("unit", name)), done => link.KillUnit(id, done), area, id);
				}
			});
			binders.Add(f =>
			{
				FightUnit unit = f.Context.Fight?.Unit(id);
				Relabel(down, unit != null && unit.Defeated ? StudioText.Get("game.unit.revive") : StudioText.Get("game.unit.kill"), 100f);
				bool going = GoingOn(f) && unit != null;
				bool alive = going && !unit.Defeated;
				less.interactable = alive && unit.Health > 1;
				more.interactable = alive && unit.Health < unit.HealthMax;
				full.interactable = alive && unit.Health < unit.HealthMax;
				down.interactable = going;
			});
			foreach (ThemedButton each in new[] { less, more, full, down })
			{
				Ui.WhyDisabled(each, () => GoingOn(Frame.Of(link, editing)) ? null : StudioText.Sentence(StudioText.Get("game.why.fight_not_going_on")));
			}
			HorizontalLayoutGroup exact = Ui.Row(box, 8f, null, "Exact health");
			exact.childAlignment = TextAnchor.UpperLeft;
			Label(exact.transform, "", UnitLabelWidth);
			NumberRule healthRule = HealthRule(shown.HealthMax);
			TypedLive typedHealth = TypedLive.Number(exact.transform, "Health", StudioText.Get("typed.own"), healthRule, () => Current(id)?.Health, value => SetHealth(id, (int)Math.Round(value)), 80f, NoteSize);
			TextMeshProUGUI ofMost = Ui.Text(exact.transform, "", NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			ofMost.enableWordWrapping = false;
			Ui.Size(ofMost, -1f, 44f);
			Ui.Space(exact.transform);
			binders.Add(f =>
			{
				FightUnit unit = f.Context.Fight?.Unit(id);
				healthRule.Most = Math.Max(1, unit?.HealthMax ?? 1);
				typedHealth.Field.interactable = GoingOn(f) && unit != null && !unit.Defeated;
				ofMost.text = StudioText.Get("game.unit.health_of", ("most", unit?.HealthMax ?? 0));
				typedHealth.Refresh();
			});
			HorizontalLayoutGroup played = Ui.Row(box, 8f, null, "Played by");
			Label(played.transform, StudioText.Get("game.unit.played_by"), UnitLabelWidth);
			foreach (string control in new[] { FightSides.Player, FightSides.Ai, FightSides.Passive })
			{
				string who = control;
				string label = who == FightSides.Player ? StudioText.Get("game.unit.pick_player") : who == FightSides.Ai ? StudioText.Get("game.unit.pick_ai") : StudioText.Get("game.unit.pick_passive");
				ThemedButton pick = WorkbenchUi.Small(played.transform, label, () =>
				{
					if (Current(id) != null)
					{
						Ask(StudioText.Get("game.unit.played", ("unit", GameWords.UnitName(link.Context, id)), ("control", GameWords.Controller(who))), done => link.SetUnitControl(id, who, done), area, id);
					}
				}, ButtonKind.Plain, 60f, 44f);
				binders.Add(f => WorkbenchPage.Face(pick, f.Context.Fight?.Unit(id)?.Control == who ? ButtonKind.Primary : ButtonKind.Plain));
			}
			if (shown.Levels > 1)
			{
				HorizontalLayoutGroup levels = Ui.Row(box, 8f, null, "Level");
				Label(levels.transform, StudioText.Get("game.unit.level_label"), UnitLabelWidth);
				for (int level = 1; level <= shown.Levels; level++)
				{
					int to = level;
					ThemedButton pick = WorkbenchUi.Small(levels.transform, StudioText.Get("game.unit.level", ("level", to)), () =>
					{
						FightUnit unit = Current(id);
						if (unit != null && unit.Level != to)
						{
							Ask(StudioText.Get("game.unit.leveled", ("unit", GameWords.UnitName(link.Context, id)), ("level", to)), done => link.SetUnitLevel(id, to, done), area, id);
						}
					}, ButtonKind.Plain, 60f, 44f);
					pick.name = "Level " + to;
					binders.Add(f =>
					{
						FightUnit unit = f.Context.Fight?.Unit(id);
						WorkbenchPage.Face(pick, unit?.Level == to ? ButtonKind.Primary : ButtonKind.Plain);
						pick.interactable = GoingOn(f) && unit != null && !unit.Defeated;
					});
					Ui.WhyDisabled(pick, () => GoingOn(Frame.Of(link, editing)) ? null : StudioText.Sentence(StudioText.Get("game.why.fight_not_going_on")));
				}
				TextMeshProUGUI levelNote = Ui.Text(levels.transform, StudioText.Get("game.unit.level_note"), NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
				LayoutElement levelNoteSize = Ui.Size(levelNote, flexibleWidth: 1f);
				levelNoteSize.minWidth = 0f;
			}
			HorizontalLayoutGroup status = Ui.Row(box, 8f, null, "Status");
			pickerOpener[StatusPicker] = (RectTransform)status.transform;
			Label(status.transform, StudioText.Get("game.unit.status_label"), UnitLabelWidth);
			Choice(status.transform, statusId.Length == 0 ? StudioText.Get("game.pick.status_button") : statusName ?? GameNames.Status(statusId), StatusPicker, "Pick a status");
			ThemedButton fewer = WorkbenchUi.Small(status.transform, StudioText.Get("game.unit.less"), () => StepTurns(-1), ButtonKind.Plain, 44f, 44f);
			TextMeshProUGUI turns = Ui.Text(status.transform, "", NoteSize, false, "text", TextAlignmentOptions.Center);
			turns.enableWordWrapping = false;
			FixedWidth(turns, Enumerable.Range(LeastStatusTurns, MostStatusTurns - LeastStatusTurns + 1).Select(n => StudioText.Plural("game.unit.turns", n)).Concat(new[] { StudioText.Get("game.unit.for_good") }));
			ThemedButton longer = WorkbenchUi.Small(status.transform, StudioText.Get("game.unit.more"), () => StepTurns(1), ButtonKind.Plain, 44f, 44f);
			binders.Add(f =>
			{
				turns.text = TurnsWords(statusTurns);
				fewer.interactable = CanStepTurns(statusTurns, -1);
				longer.interactable = CanStepTurns(statusTurns, 1);
			});
			ThemedButton put = WorkbenchUi.Small(status.transform, StudioText.Get("game.unit.add_status"), () =>
			{
				string chosen = statusId.Trim();
				if (chosen.Length == 0)
				{
					Pick(StatusPicker);
					return;
				}
				if (Current(id) == null)
				{
					return;
				}
				Ask(StudioText.Get("game.unit.status_put", ("status", GameNames.Status(chosen)), ("unit", GameWords.UnitName(link.Context, id))), done => link.AddUnitStatus(id, chosen, statusTurns, done), area, id);
			}, ButtonKind.Primary, 80f, 44f);
			OffUnlessGoingOn(put);
			HorizontalLayoutGroup typedRow = Ui.Row(box, 8f, null, "Status turns");
			typedRow.childAlignment = TextAnchor.UpperLeft;
			Label(typedRow.transform, "", UnitLabelWidth);
			TypedLive typedTurns = TypedLive.Number(typedRow.transform, "Status turns", StudioText.Get("typed.own"), TurnsRule(), () => statusTurns, value =>
			{
				statusTurns = (int)Math.Round(value);
				RefreshWords();
				return null;
			}, 130f, NoteSize, null, true);
			Ui.Space(typedRow.transform);
			binders.Add(f => typedTurns.Refresh());
			if (picking == StatusPicker)
			{
				BuildPicker(box, StudioText.Get("game.pick.status_search"), statusItems ?? (statusItems = GamePicks.Statuses(StudioSettings.ModsFolder)), statusId, picked =>
				{
					statusId = picked.Id;
					statusName = picked.Name;
					Pick(null);
				});
			}
			if (shown.Statuses.Count > 0)
			{
				HorizontalLayoutGroup on = Ui.Row(box, 8f, null, "Statuses");
				Label(on.transform, StudioText.Get("game.unit.take_off"), UnitLabelWidth);
				FlowLayout chips = SentenceView.Flow(on.transform, "Chips");
				chips.wordGap = 8f;
				chips.lineGap = 6f;
				Ui.Size(chips, flexibleWidth: 1f);
				foreach (FightStatus each in shown.Statuses)
				{
					string off = each.Id;
					ThemedButton chip = WorkbenchUi.Small(chips.transform, StudioText.Get("game.unit.status_chip", ("status", GameWords.Status(each))), () =>
					{
						if (Current(id) != null)
						{
							Ask(StudioText.Get("game.unit.status_taken", ("status", GameNames.Status(off)), ("unit", GameWords.UnitName(link.Context, id))), done => link.RemoveUnitStatus(id, off, done), area, id);
						}
					}, ButtonKind.Plain, 60f, 40f);
					OffUnlessGoingOn(chip);
				}
			}
			AnswerLine(box, area);
		}

		/// <summary>Adding a unit: the unit picked (by name, from a list of the mods' and the game's units), the side it fights on, Add, and what the game answered under them.</summary>
		private void BuildSpawn()
		{
			HorizontalLayoutGroup row = Ui.Row(content, 8f, Ui.Pad(0, 0, 6, 0), "Spawn");
			pickerOpener[UnitPicker] = (RectTransform)row.transform;
			Label(row.transform, StudioText.Get("game.spawn.title"));
			Choice(row.transform, spawnDef.Length == 0 ? StudioText.Get("game.pick.unit_button") : spawnName ?? GameNames.Unit(spawnDef, null) ?? spawnDef, UnitPicker, "Pick a unit");
			foreach (string side in new[] { FightSides.Player, FightSides.Enemy })
			{
				string chosen = side;
				ThemedButton pick = WorkbenchUi.Small(row.transform, side == FightSides.Player ? StudioText.Get("game.spawn.ally") : StudioText.Get("game.spawn.enemy"), () =>
				{
					spawnSide = chosen;
					RefreshWords();
				}, ButtonKind.Plain, 60f, 44f);
				binders.Add(f => WorkbenchPage.Face(pick, spawnSide == chosen ? ButtonKind.Primary : ButtonKind.Plain));
			}
			ThemedButton add = WorkbenchUi.Small(row.transform, StudioText.Get("game.spawn.add"), Spawn, ButtonKind.Go, 80f, 44f);
			binders.Add(f => add.interactable = GoingOn(f) && f.InTestFight);
			Ui.WhyDisabled(add, () => StudioText.Sentence(link != null && !link.InTestFight ? StudioText.Get("game.why.not_test_fight") : StudioText.Get("game.why.fight_not_going_on")));
			if (picking == UnitPicker)
			{
				BuildPicker(content, StudioText.Get("game.pick.unit_search"), unitItems ?? (unitItems = GamePicks.Units(StudioSettings.ModsFolder)), spawnDef, picked =>
				{
					spawnDef = picked.Id;
					spawnName = picked.Name;
					Pick(null);
				});
			}
			AnswerLine(content, Spawning);
		}

		/// <summary>A button in a row of controls saying what is picked (or that nothing is yet), opening its picker under the row (picker: StatusPicker or UnitPicker), or folding it when open.</summary>
		private void Choice(Transform row, string label, string picker, string name)
		{
			ThemedButton choose = WorkbenchUi.Small(row, label, () => Pick(picking == picker ? null : picker), picking == picker ? ButtonKind.Primary : ButtonKind.Plain, 180f, 44f);
			choose.name = name;
			choose.label.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement size = choose.GetComponent<LayoutElement>();
			size.minWidth = 140f;
			size.preferredWidth = Mathf.Max(180f, Mathf.Min(size.preferredWidth, 320f));
			size.flexibleWidth = 1f;
		}

		/// <summary>Opens a picker in the panel (StatusPicker or UnitPicker; null: none), folding another; the list's place is kept when the first one opens and given back when the last one folds (picked or closed), with the row that opened it scrolled into view, so the unit being changed stays where it was.</summary>
		public void Pick(string picker)
		{
			if (picker != null && picking == null)
			{
				pickedFrom = content != null ? content.anchoredPosition.y : -1f;
			}
			else if (picker == null && picking != null)
			{
				pickedBack = picking;
			}
			picking = picker;
			Refresh();
		}

		/// <summary>A picker in the panel under the row that opened it, scrolled into view (Reveal): a search box over a list up to five rows tall, as tall as what matches (the first SearchList.MostShown that match a name, id or mod typed; clipped as the panel's lists are, by a stencil), the one picked now tinted, a click taking one; Close the list folds it.</summary>
		private void BuildPicker(Transform parent, string hint, IReadOnlyList<PickerItem> items, string chosen, Action<PickerItem> take)
		{
			VerticalLayoutGroup box = Ui.Column(parent, 6f, Ui.Pad(0, 0, 2, 4), "Picker");
			SearchList list = SearchList.Build(box.transform, hint, items, PickerHeight, null, take, string.IsNullOrEmpty(chosen) ? null : chosen).ShrinkToRows();
			ScrollRect scroll = box.GetComponentInChildren<ScrollRect>();
			if (scroll != null)
			{
				Stencil(scroll);
			}
			WorkbenchUi.Small(box.transform, StudioText.Get("game.pick.cancel"), () => Pick(null), ButtonKind.Plain, 120f, 40f).name = "Close the list";
			revealing = (RectTransform)box.transform;
			pickerOpener.TryGetValue(picking ?? "", out revealingWith);
			if (Application.isPlaying)
			{
				list.Field.ActivateInputField();
			}
		}

		/// <summary>The line saying what the game answered to the last control asked in an area (shown only for that area): a mark (a tick, or a cross while refused; none for a fight that ended otherwise than won, which no tick should cheer, but a muted cross for one lost) and the words, in the text's colour so they read well. Its line is kept while it says nothing (unless not reserve), so an answer coming never moves what is under it; warning (may be null) says something of the game's own in its place while it has words (the options menu holding the fight), in bold in the error colour.</summary>
		private void AnswerLine(Transform parent, string area, Func<Frame, string> warning = null, bool reserve = true)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, Ui.Pad(2, 0, 2, 2), "Answer");
			LayoutElement rowSize = Ui.Size(row, height: AnswerHeight);
			rowSize.minHeight = AnswerHeight;
			Image mark = Ui.Image(row.transform, "icon_check", null, "Mark");
			LayoutElement markSize = Ui.Size(mark, 18f, 18f);
			markSize.minWidth = 18f;
			TextMeshProUGUI said = Ui.Text(row.transform, "", NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(said, flexibleWidth: 1f);
			binders.Add(f =>
			{
				string warned = warning?.Invoke(f);
				if (warned != null)
				{
					said.text = warned;
					said.fontStyle = FontStyles.Bold;
					said.color = StudioTheme.Current.ColorOf("error");
					mark.gameObject.SetActive(false);
					return;
				}
				said.fontStyle = FontStyles.Normal;
				said.color = StudioTheme.Current.ColorOf("text");
				bool shows = !string.IsNullOrEmpty(answer) && answerArea == area;
				if (!reserve)
				{
					row.gameObject.SetActive(shows);
				}
				said.text = shows ? answer : "";
				bool lost = answerUnmarked && answerArea == Controls && link?.LastEnd?.Result == "defeat";
				mark.gameObject.SetActive(shows && (!answerUnmarked || lost));
				if (!shows)
				{
					return;
				}
				mark.sprite = StudioTheme.Current.SpriteOf(answerProblem || lost ? "icon_cross" : "icon_check");
				mark.color = StudioTheme.Current.ColorOf(answerProblem ? "error" : asking || lost ? "muted" : "ok");
			});
		}

		/// <summary>The height an answer's line keeps while it says nothing (one line), in canvas units.</summary>
		public const float AnswerHeight = 26f;

		/// <summary>Add: asks the game for a unit of the picked id (none picked: the picker opens) on the chosen side (played by the player on theirs, by the AI on the enemy's), next to the unit whose turn it is.</summary>
		private void Spawn()
		{
			string def = spawnDef.Trim();
			if (def.Length == 0)
			{
				Pick(UnitPicker);
				return;
			}
			if (link == null)
			{
				return;
			}
			string side = spawnSide;
			string name = GameNames.Unit(def, null) ?? def;
			Ask(StudioText.Get("game.spawn.added", ("unit", name)), done => link.Spawn(def, side, side == FightSides.Player ? FightSides.Player : FightSides.Ai, null, done), Spawning);
		}

		/// <summary>A fight control's button: asks the game, its answer said under the controls; one that acts on the fight (needsGoingOn) is off while the fight hasn't begun or is over.</summary>
		private void Press(FlowLayout row, string label, string what, bool needsGoingOn = false)
		{
			ThemedButton button = WorkbenchUi.Small(row.transform, label, () => Ask(label, done => link.FightControl(what, done), Controls), ButtonKind.Plain, 80f, 44f);
			if (needsGoingOn)
			{
				OffUnlessGoingOn(button);
			}
		}

		/// <summary>A labelled row of the fight's controls: its label (as wide as the widest of the rows' labels once all are made, so their buttons line up), then a flowing row of buttons (returned) wrapping beside it.</summary>
		private FlowLayout Group(string label)
		{
			HorizontalLayoutGroup row = Ui.Row(content, 12f, null, "Group");
			row.childAlignment = TextAnchor.UpperLeft;
			TextMeshProUGUI name = Ui.Text(row.transform, label, NoteSize, true, "muted", TextAlignmentOptions.MidlineLeft);
			name.enableWordWrapping = false;
			LayoutElement nameSize = Ui.Size(name, Mathf.Max(GroupLabelWidth, name.preferredWidth + 4f), 44f);
			nameSize.minWidth = nameSize.preferredWidth;
			groupLabels.Add(nameSize);
			FlowLayout flow = SentenceView.Flow(row.transform, "Controls");
			flow.wordGap = 8f;
			flow.lineGap = 8f;
			Ui.Size(flow, flexibleWidth: 1f);
			return flow;
		}

		/// <summary>The narrowest the fight controls' row labels are, so the rows line up, in canvas units.</summary>
		public const float GroupLabelWidth = 64f;

		/// <summary>A fight control turned on or off: its label with on or off, its face primary while on.</summary>
		private void Switch(FlowLayout row, string label, string what, Func<Frame, bool> on)
		{
			ThemedButton button = WorkbenchUi.Small(row.transform, StudioText.Get("game.controls.switch_off", ("what", label)), null, ButtonKind.Plain, 80f, 44f);
			bool now = false;
			button.onClick.AddListener(() => Ask(now ? StudioText.Get("game.controls.switched_off", ("what", label)) : StudioText.Get("game.controls.switched_on", ("what", label)), done => link.FightControl(what, !now, done), Controls));
			binders.Add(f =>
			{
				now = on(f);
				Relabel(button, now ? StudioText.Get("game.controls.switch_on", ("what", label)) : StudioText.Get("game.controls.switch_off", ("what", label)), 80f);
				WorkbenchPage.Face(button, now ? ButtonKind.Primary : ButtonKind.Plain);
			});
		}

		/// <summary>Sends a control (send asks the link, with the callback for its answer; area: where its answer shows; unit: the runtime id of the unit it is about, if any; said: its own words when done, else "done"), saying it is asked, then what the game answered (done, or why not in words; a fight control without words of its own done once the fight's end is decided: the result).</summary>
		private void Ask(string what, Func<Action<GameControlReply>, int> send, string area, string unit = null, Func<GameControlReply, string> said = null)
		{
			if (link == null)
			{
				return;
			}
			answer = StudioText.Get("game.controls.asking", ("what", what));
			answerProblem = false;
			answerUnmarked = false;
			answerArea = area;
			answerFight = link.FightNumber;
			asking = true;
			RefreshWords();
			send(reply =>
			{
				if (this == null)
				{
					return;
				}
				asking = false;
				answerFight = link.FightNumber;
				if (reply.Ok && area == Controls && Ended && said == null)
				{
					SayEnd();
					return;
				}
				answerProblem = !reply.Ok;
				answer = reply.Ok ? said?.Invoke(reply) ?? StudioText.Get("game.controls.done", ("what", what)) : StudioText.Get("game.controls.refused", ("what", what), ("why", GameReasons.Words(reply.Reply, id => GameWords.UnitName(link.Context, id), unit)));
				RefreshWords();
			});
		}

		/// <summary>The panel's words updated in place (after an answer).</summary>
		private void RefreshWords()
		{
			if (!IsOpen)
			{
				return;
			}
			Frame frame = Frame.Of(link, editing);
			foreach (Action<Frame> bind in binders.ToList())
			{
				bind(frame);
			}
		}

		/// <summary>The speed one step slower (-1) or faster (1) than the game's now.</summary>
		private void StepSpeed(int step)
		{
			float now = link?.Context.Fight?.Speed ?? 1f;
			int at = Array.FindIndex(Speeds, s => s >= now - 0.001f);
			at = at < 0 ? Speeds.Length - 1 : at;
			if (Speeds[at] > now + 0.001f && step > 0)
			{
				at--;
			}
			int next = Mathf.Clamp(at + step, 0, Speeds.Length - 1);
			float speed = Speeds[next];
			Ask(StudioText.Get("game.controls.speed_to", ("speed", GameWords.Speed(speed))), done => link.FightSpeed(speed, done), Controls);
		}

		/// <summary>A unit's health a tenth of its most down (-1) or up (1), or to full (0).</summary>
		private void StepHealth(string id, int step)
		{
			FightUnit unit = Current(id);
			if (unit == null)
			{
				return;
			}
			int most = Math.Max(1, unit.HealthMax);
			int tenth = Math.Max(1, (int)Math.Round(most / 10.0));
			int health = step == 0 ? most : Mathf.Clamp(unit.Health + step * tenth, 1, most);
			Ask(StudioText.Get("game.unit.health_to", ("unit", GameWords.UnitName(link.Context, id)), ("health", health)), done => link.SetUnitHealth(id, health, done), "unit:" + id, id);
		}

		/// <summary>The status's turns one fewer or one more (StepTurns(turns, step)).</summary>
		private void StepTurns(int step)
		{
			statusTurns = StepTurns(statusTurns, step);
			RefreshWords();
		}

		/// <summary>Turns one step fewer or more: 1 to 9, then for good past the most (from any typed number at or over it); one fewer than for good is the most.</summary>
		public static int StepTurns(int turns, int step)
		{
			if (turns == ForGood)
			{
				return step < 0 ? MostStatusTurns : ForGood;
			}
			if (step > 0 && turns >= MostStatusTurns)
			{
				return ForGood;
			}
			return Math.Max(LeastStatusTurns, turns + step);
		}

		/// <summary>Whether turns can step that way (StepTurns).</summary>
		public static bool CanStepTurns(int turns, int step)
		{
			return step < 0 ? turns == ForGood || turns > LeastStatusTurns : turns != ForGood;
		}

		/// <summary>A status's turns in words: "2 turns", or "for good".</summary>
		public static string TurnsWords(int turns)
		{
			return turns == ForGood ? StudioText.Get("game.unit.for_good") : StudioText.Plural("game.unit.turns", turns);
		}

		/// <summary>The turns a status can be typed for: 1 to MostTypedTurns, or −1 (or its words) for good.</summary>
		public static NumberRule TurnsRule()
		{
			return NumberRule.Wholes(LeastStatusTurns, MostTypedTurns).With(ForGood, StudioText.Get("game.unit.for_good"));
		}

		/// <summary>The health a unit can be given typed: 1 to its most (0 is Defeat's).</summary>
		public static NumberRule HealthRule(int most)
		{
			return NumberRule.Wholes(1, Math.Max(1, most));
		}

		/// <summary>Asks the game to set a unit's health to a typed number; null when asked, else why not (no fight going on, the unit gone or defeated).</summary>
		private string SetHealth(string id, int health)
		{
			FightUnit unit = Current(id);
			if (!GoingOn(Frame.Of(link, editing)) || unit == null)
			{
				return StudioText.Sentence(StudioText.Get("game.why.fight_not_going_on"));
			}
			if (unit.Defeated)
			{
				return StudioText.Sentence(StudioText.Get("game.unit.why_defeated", ("unit", GameWords.UnitName(link.Context, id))));
			}
			Ask(StudioText.Get("game.unit.health_to", ("unit", GameWords.UnitName(link.Context, id)), ("health", health)), done => link.SetUnitHealth(id, health, done), "unit:" + id, id);
			return null;
		}

		/// <summary>Edit this on a unit: the panel folds and its character opens on the workbench.</summary>
		private void EditUnit(string def)
		{
			GameEditing opener = editing;
			StudioApp on = app;
			Close();
			opener.OpenCharacter(on, def);
		}

		/// <summary>The fight's unit as the link tells it now, or null.</summary>
		private FightUnit Current(string id)
		{
			return link?.Context.Fight?.Unit(id);
		}

		/// <summary>A flowing row of buttons in the panel.</summary>
		private FlowLayout Flow()
		{
			FlowLayout flow = SentenceView.Flow(content, "Controls");
			flow.wordGap = 8f;
			flow.lineGap = 8f;
			return flow;
		}

		/// <summary>A label in a row of controls, as tall as its buttons, at least that wide (so a card's rows line up).</summary>
		private static void Label(Transform row, string text, float least = 0f)
		{
			TextMeshProUGUI label = Ui.Text(row, text, NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			label.enableWordWrapping = false;
			LayoutElement size = Ui.Size(label, Mathf.Max(least, label.preferredWidth + 4f), 44f);
			size.minWidth = size.preferredWidth;
		}

		/// <summary>The narrowest the labels of a unit's own controls are, so its rows line up, in canvas units.</summary>
		public const float UnitLabelWidth = 96f;

		/// <summary>Gives a compact button another label, as wide as it needs (at least width).</summary>
		private static void Relabel(ThemedButton button, string text, float width)
		{
			if (button.label.text == text)
			{
				return;
			}
			button.label.text = text;
			float wide = Mathf.Max(width, button.label.preferredWidth + 26f);
			LayoutElement size = button.GetComponent<LayoutElement>();
			size.preferredWidth = wide;
			size.minWidth = wide;
		}
	}
}
