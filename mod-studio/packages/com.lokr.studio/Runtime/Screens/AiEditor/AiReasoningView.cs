using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Ai;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>"Watch it think" (the kit's AI reasoning window in the program; also, made from a record alone, a quick fight's Why?): the little fight the AI thinks in (who faces whom), Think again and Let the AI play 3 rounds, think again after every change (a checkbox), the board each decision was made on (everyone's hex and health, the picked aim ringed) with its legend, a tab for each decision, what it picked and why, and every option it weighed with its score as a bar, how the score was made and each part of it, then what it didn't weigh and why, and why it weighed no walk.</summary>
	public sealed class AiReasoningView
	{
		private readonly Func<bool, AiThinking> think;

		private readonly Func<string, string> unitName;

		private readonly Func<string, string> abilityName;

		private readonly string setup;

		private RectTransform root;

		private RectTransform details;

		private AiBoardGraphic board;

		private RectTransform legend;

		private RectTransform tabs;

		private RectTransform stepper;

		private int shown;

		/// <summary>A view thinking with think (given whether to play the whole fight), naming units and abilities as the screens do, saying the fight's setup in a line.</summary>
		public AiReasoningView(Func<bool, AiThinking> think, Func<string, string> unitName, Func<string, string> abilityName, string setup)
		{
			this.think = think;
			this.unitName = unitName;
			this.abilityName = abilityName;
			this.setup = setup;
		}

		/// <summary>A view of reasoning already made (a quick fight's AI turn: its decision as the game made it), with no Think again, no Let the AI play and no tabs: the board, what it picked and why, every option, what it didn't weigh.</summary>
		public static AiReasoningView Of(AiThinking made, Func<string, string> unitName, Func<string, string> abilityName, string setup)
		{
			return new AiReasoningView(_ => made, unitName, abilityName, setup) { recorded = true };
		}

		private bool recorded;

		/// <summary>The last thinking shown, or null before any.</summary>
		public AiThinking Last { get; private set; }

		/// <summary>Whether it thinks again after every change.</summary>
		public bool AfterChange { get; set; } = true;

		/// <summary>Whether the last thinking was a whole fight played.</summary>
		public bool Played { get; private set; }

		/// <summary>The decision shown (0 the first).</summary>
		public int Shown => shown;

		/// <summary>Lays the view out under a parent (a column), thinking once when it hasn't yet.</summary>
		public void Build(Transform parent)
		{
			VerticalLayoutGroup column = Ui.Column(parent, 8f, null, recorded ? "Why" : "Watch it think");
			root = (RectTransform)column.transform;
			Ui.Size(column, flexibleHeight: 1f, flexibleWidth: 1f).minWidth = 0f;
			if (!recorded)
			{
				WholeText.On(Ui.Text(root, StudioText.Get("ai.watch.title"), 24f, true, "text"));
			}
			if (!string.IsNullOrEmpty(setup))
			{
				WholeText.On(Ui.Text(root, setup, 16f, false, "muted"));
			}
			if (!recorded)
			{
				FlowLayout buttons = SentenceView.Flow(root, "Buttons");
				buttons.wordGap = 8f;
				buttons.lineGap = 6f;
				WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.watch.again"), () => Think(false), ButtonKind.Go, 120f, 42f);
				WorkbenchUi.Small(buttons.transform, StudioText.Get("ai.watch.play"), () => Think(true), ButtonKind.Plain, 120f, 42f);
				AiUi.Check(root, StudioText.Get("ai.watch.after_change"), AfterChange, on => AfterChange = on);
			}
			board = AiBoardGraphic.Make(root, recorded ? 190f : 150f);
			legend = (RectTransform)SentenceView.Flow(root, "Legend").transform;
			tabs = (RectTransform)SentenceView.Flow(root, "Decisions").transform;
			stepper = (RectTransform)Ui.Column(root, 0f, null, "Stepper holder").transform;
			ScrollRect list = Ui.List(root, out RectTransform content, 6f);
			Ui.Size(list, flexibleHeight: 1f).minHeight = 160f;
			details = content;
			AiUi.RoomForBar(details);
			if (Last == null)
			{
				Think(false);
			}
			else
			{
				Fill();
			}
		}

		/// <summary>Thinks again after a change, when it is to.</summary>
		public void Changed()
		{
			if (AfterChange)
			{
				Think(Played);
			}
		}

		/// <summary>Thinks (one turn, or the whole fight played) and shows it, its first decision of the thinker's first.</summary>
		public void Think(bool wholeFight)
		{
			Played = wholeFight;
			Last = think(wholeFight);
			shown = Last == null ? 0 : Mathf.Max(0, Last.decisions.FindIndex(d => d.thinker));
			Fill();
		}

		/// <summary>Shows another of the decisions.</summary>
		public void Show(int decision)
		{
			shown = decision;
			Fill();
		}

		private void Fill()
		{
			if (root == null)
			{
				return;
			}
			Clear(details);
			Clear(legend);
			Clear(tabs);
			Clear(stepper);
			AiThinking thought = Last;
			if (thought == null)
			{
				return;
			}
			if (thought.answer != AiAnswers.Done || thought.decisions.Count == 0)
			{
				string why = AiWords.WhyNoTurn(thought);
				Ui.Text(details, why, 17f, false, "error");
				board.Show(thought.start, null);
				Legend(thought.start);
				return;
			}
			shown = Mathf.Clamp(shown, 0, thought.decisions.Count - 1);
			bool single = recorded && thought.decisions.Count == 1;
			if (!single && thought.decisions.Count > MostTabs)
			{
				Stepper(thought);
			}
			else if (!single)
			{
				for (int i = 0; i < thought.decisions.Count; i++)
				{
					int at = i;
					WorkbenchUi.Small(tabs, Label(thought.decisions[i], i), () => Show(at), at == shown ? ButtonKind.Primary : ButtonKind.Plain, 90f, 38f);
				}
			}
			AiDecision decision = thought.decisions[shown];
			AiOption picked = decision.Picked;
			board.Show(decision.board, picked != null && picked.atHex ? (BoardHex?)picked.hex : picked?.target != null ? decision.Unit(picked.target)?.hex : null, decision.at);
			Legend(decision.board);
			if (picked != null)
			{
				Ui.Text(details, StudioText.Get("ai.watch.picked", ("what", AiWords.Option(picked, unitName, abilityName))), 19f, true, "text");
			}
			Ui.Text(details, AiWords.Why(decision, unitName, abilityName), 16f, false, "muted");
			float best = Mathf.Max(0.001f, decision.options.Max(o => o.score));
			foreach (AiOption option in decision.options)
			{
				Option(option, best);
			}
			if (decision.skipped.Count > 0)
			{
				Ui.Text(details, StudioText.Get("ai.watch.skipped"), 17f, true, "text");
				foreach (AiSkipped skipped in decision.skipped)
				{
					Ui.Text(details, AiWords.Skip(skipped, abilityName(skipped.ability)), 16f, false, skipped.reason == AiSkipReason.NoAi ? "error" : "muted");
				}
			}
			if (!decision.walkWeighed)
			{
				Ui.Text(details, AiWords.NoWalk(decision.noWalk), 16f, false, "muted");
			}
			if (Played && thought.ended && shown == thought.decisions.Count - 1)
			{
				Ui.Text(details, StudioText.Get("ai.watch.ended"), 17f, true, "text");
			}
		}

		/// <summary>The widest a unit's name gets in the board's legend, in canvas units (a longer one is shortened in its middle, so an entry never runs past the column).</summary>
		public const float LegendNameMost = 300f;

		/// <summary>The most decisions shown as tabs; more get a stepper.</summary>
		public const int MostTabs = 4;

		/// <summary>A decision's name: its round and unit in a fight played, else its action.</summary>
		private string Label(AiDecision decision, int index)
		{
			return Played ? StudioText.Get("ai.watch.round_tab", ("round", decision.round), ("unit", unitName(decision.unit))) : StudioText.Get("ai.watch.tab", ("number", index + 1));
		}

		/// <summary>The decision shown between the one before and the one after, with which of how many it is.</summary>
		private void Stepper(AiThinking thought)
		{
			HorizontalLayoutGroup row = Ui.Row(stepper, 8f, null, "Stepper");
			RectTransform before = SentenceView.IconChip(row.transform, "arrow_left", () => Show(Mathf.Max(0, shown - 1)));
			Ui.Size(before, 40f, 40f);
			TextMeshProUGUI which = Ui.Text(row.transform, StudioText.Get("ai.watch.step", ("what", Label(thought.decisions[shown], shown)), ("number", shown + 1), ("count", thought.decisions.Count)), 17f, true, "text", TextAlignmentOptions.Center);
			Ui.Size(which, flexibleWidth: 1f);
			RectTransform after = SentenceView.IconChip(row.transform, "arrow_right", () => Show(Mathf.Min(thought.decisions.Count - 1, shown + 1)));
			Ui.Size(after, 40f, 40f);
		}

		private void Option(AiOption option, float best)
		{
			VerticalLayoutGroup card = Ui.Card(details, Ui.Pad(12, 12, 8, 10), 3f, option.picked ? "input_focused" : "input");
			HorizontalLayoutGroup head = Ui.Row(card.transform, 8f);
			if (option.picked)
			{
				Image mark = Ui.Image(head.transform, "icon_check", StudioTheme.Current.ColorOf("accent"), "Picked");
				Ui.Size(mark, 20f, 20f);
			}
			TextMeshProUGUI what = Ui.Text(head.transform, AiWords.Option(option, unitName, abilityName), 17f, option.picked, "text");
			Ui.Size(what, flexibleWidth: 1f);
			TextMeshProUGUI score = Ui.Text(head.transform, StudioText.Get("ai.watch.score", ("score", AiWords.Number(option.score))), 16f, true, option.score > 0.001f ? "text" : "muted", TextAlignmentOptions.Right);
			score.enableWordWrapping = false;
			Ui.Size(score).minWidth = score.preferredWidth;
			RectTransform track = Ui.Node("Bar", card.transform);
			Ui.Size(track, height: 6f, flexibleWidth: 1f);
			Image fill = Ui.Fill(track, option.picked ? "accent" : "muted", option.picked ? 1f : 0.5f, "Fill");
			RectTransform rect = fill.rectTransform;
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = new Vector2(Mathf.Clamp01(option.score / best), 1f);
			rect.offsetMin = rect.offsetMax = Vector2.zero;
			string how = AiWords.How(option);
			if (!string.IsNullOrEmpty(how))
			{
				Ui.Text(card.transform, how, 15f, false, option.noAi ? "error" : "muted");
			}
			if (option.kind == AiOptionKind.Use || option.kind == AiOptionKind.Move)
			{
				foreach (AiPart part in option.parts)
				{
					Ui.Text(card.transform, AiWords.Part(part), 15f, false, "muted");
				}
			}
		}

		private void Legend(IReadOnlyList<AiUnitAt> units)
		{
			for (int i = 0; i < units.Count; i++)
			{
				AiUnitAt unit = units[i];
				HorizontalLayoutGroup entry = Ui.Row(legend, 5f);
				Image swatch = Ui.Fill(entry.transform, unit.thinkerSide ? "error" : "accent", unit.thinker ? 1f : AiBoardGraphic.OthersAlpha, "Swatch");
				Ui.Size(swatch, 14f, 14f);
				TextMeshProUGUI number = Ui.Text(entry.transform, (i + 1).ToString(CultureInfo.InvariantCulture), 15f, true, "text", TextAlignmentOptions.MidlineLeft);
				number.enableWordWrapping = false;
				TextMeshProUGUI text = Ui.Text(entry.transform, "", 15f, false, "muted", TextAlignmentOptions.MidlineLeft);
				text.enableWordWrapping = false;
				string name = WorkbenchUi.ShortName(text, unitName(unit.label), LegendNameMost);
				text.text = unit.dead ? StudioText.Get("ai.watch.down", ("name", name)) : StudioText.Get("ai.watch.health", ("name", name), ("health", AiWords.Number(Mathf.Round(unit.health))), ("most", AiWords.Number(Mathf.Round(unit.healthMax))));
			}
		}

		private static void Clear(RectTransform rect)
		{
			AiUi.Clear(rect);
		}
	}
}
