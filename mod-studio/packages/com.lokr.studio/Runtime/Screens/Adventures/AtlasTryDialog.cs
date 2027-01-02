using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Adventures;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Try in game for an atlas being changed (the atlas screen's Try in game), on the game's test profile (TestControlsDialog: off on the player's own): Show it (its page in the game, the game taken to its atlas first; polaroids dropped on the board go live meanwhile, and what the game did with them is said), Wins and unlocks (Win its adventures to see what they unlock, win or unwin one polaroid's, Replay unlocks) and Check it (the game's own check of the atlas as it has it, each finding). The steps are AtlasTry's; each says what it did on the answer's line, and on the atlas screen.</summary>
	public sealed class AtlasTryDialog : TestControlsDialog
	{
		/// <summary>The section showing the atlas.</summary>
		public const string ShowSectionId = "show";

		/// <summary>The section of wins and unlocks.</summary>
		public const string WinsSection = "wins";

		/// <summary>The section of the game's check.</summary>
		public const string CheckSection = "check";

		private readonly AtlasDraft draft;

		private readonly AtlasScreen screen;

		private AtlasTry tryer;

		private TextMeshProUGUI liveLine;

		private RectTransform findings;

		private System.Action<string, bool> said;

		private System.Action changed;

		/// <summary>The dialog for an atlas being changed (its screen, when it has one, told what it says), a section shown first (null: Show it).</summary>
		public AtlasTryDialog(AtlasDraft draft, AtlasScreen screen = null, string section = null) : base(section ?? ShowSectionId, null)
		{
			this.draft = draft;
			this.screen = screen;
		}

		/// <summary>Opens it over the program for an atlas being changed.</summary>
		public static AtlasTryDialog Open(StudioApp app, AtlasDraft draft, AtlasScreen screen = null, string section = null)
		{
			AtlasTryDialog dialog = new AtlasTryDialog(draft, screen, section);
			app?.ShowDialog(dialog);
			return dialog;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("atlas.try.title", ("atlas", AtlasTry.Of(null, draft).AtlasName()));

		/// <summary>What the dialog does.</summary>
		protected override string Intro => StudioText.Get("atlas.try.intro");

		/// <summary>The steps it runs.</summary>
		public AtlasTry Try => tryer;

		/// <summary>The sections: show it, wins and unlocks, the game's check.</summary>
		protected override IReadOnlyList<(string id, string title)> Sections => new[]
		{
			(ShowSectionId, StudioText.Get("atlas.try.section.show")),
			(WinsSection, StudioText.Get("atlas.try.section.wins")),
			(CheckSection, StudioText.Get("atlas.try.section.check"))
		};

		/// <summary>Lays the dialog out, following its steps until it is gone.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			tryer = AtlasTry.Of(app, draft);
			base.Build(panel, app);
			said = (text, problem) =>
			{
				if (panel == null)
				{
					tryer.Said -= said;
					return;
				}
				Say(text, problem);
			};
			changed = () =>
			{
				if (panel == null)
				{
					tryer.Changed -= changed;
					return;
				}
				Refresh();
				Follow();
			};
			tryer.Said += said;
			tryer.Changed += changed;
			if (tryer.Last != null)
			{
				Say(tryer.Last, tryer.LastProblem);
			}
		}

		/// <summary>Lays a section out.</summary>
		protected override void BuildSection(string id, RectTransform column)
		{
			liveLine = null;
			findings = null;
			switch (id)
			{
				case WinsSection:
					Wins(column);
					break;
				case CheckSection:
					Checks(column);
					break;
				default:
					Show(column);
					break;
			}
		}

		/// <summary>The live line and the check's findings shown again as they are now.</summary>
		protected override void Follow()
		{
			if (liveLine != null)
			{
				liveLine.text = LiveWords();
			}
			if (findings != null)
			{
				FillFindings();
			}
		}

		private void Show(RectTransform column)
		{
			HorizontalLayoutGroup show = RunSetupUi.CardRow(column, StudioText.Get("atlas.try.show"), StudioText.Get("atlas.try.show_text"), out VerticalLayoutGroup _);
			Control(Ui.Button(show.transform, StudioText.Get("atlas.try.show_button"), () => tryer.Show(), ButtonKind.Go), () => !tryer.Busy, () => StudioText.Get("atlas.try.why.busy")).name = "Show it in the game";
			RunSetupUi.Heading(column, StudioText.Get("atlas.try.live"));
			RunSetupUi.Note(column, StudioText.Get("atlas.try.live_text"));
			liveLine = Ui.Text(column, LiveWords(), RunSetupUi.RowSize, true, "text");
			liveLine.name = "Live line";
		}

		private void Wins(RectTransform column)
		{
			HorizontalLayoutGroup all = RunSetupUi.CardRow(column, StudioText.Get("atlas.try.win_all"), StudioText.Get("atlas.try.win_all_text"), out VerticalLayoutGroup _);
			Control(Ui.Button(all.transform, StudioText.Get("atlas.try.win_all_button"), () => tryer.WinAll(), ButtonKind.Go), () => !tryer.Busy && draft.Atlas.polaroids.Count > 0, () => tryer.Busy ? StudioText.Get("atlas.try.why.busy") : StudioText.Get("atlas.try.no_polaroids")).name = "Win its adventures";
			HorizontalLayoutGroup replay = RunSetupUi.CardRow(column, StudioText.Get("atlas.try.replay"), StudioText.Get("atlas.try.replay_text"), out VerticalLayoutGroup _);
			Control(Ui.Button(replay.transform, StudioText.Get("atlas.try.replay_button"), () => tryer.ReplayUnlocks(), ButtonKind.Go), () => !tryer.Busy && draft.Atlas.polaroids.Count > 0, () => tryer.Busy ? StudioText.Get("atlas.try.why.busy") : StudioText.Get("atlas.try.no_polaroids")).name = "Replay unlocks";
			RunSetupUi.Heading(column, StudioText.Get("atlas.try.one"));
			ScrollRect list = Ui.List(column, out RectTransform rows, 8f);
			list.name = "Polaroids";
			Ui.Size(list, flexibleHeight: 1f, flexibleWidth: 1f).minHeight = RunSetupUi.Rows(2);
			foreach (string id in AtlasTry.WinOrder(draft.Atlas))
			{
				string adventure = id;
				AtlasConfig.Polaroid polaroid = draft.Polaroid(id);
				string name = screen?.AdventureName(id) ?? id;
				HorizontalLayoutGroup row = RunSetupUi.CardRow(rows, name, polaroid?.unlockedBy == null ? StudioText.Get("atlas.try.one_open") : StudioText.Get("atlas.try.one_gated", ("by", screen?.AdventureName(polaroid.unlockedBy) ?? polaroid.unlockedBy)), out VerticalLayoutGroup _);
				row.name = "Polaroid " + id;
				Control(RunSetupUi.Small(row.transform, StudioText.Get("atlas.try.win_one"), () => tryer.Win(adventure, true), ButtonKind.Primary, 110f), () => !tryer.Busy, () => StudioText.Get("atlas.try.why.busy")).name = "Win " + id;
				Control(RunSetupUi.Small(row.transform, StudioText.Get("atlas.try.unwin_one"), () => tryer.Win(adventure, false), ButtonKind.Plain, 110f), () => !tryer.Busy, () => StudioText.Get("atlas.try.why.busy")).name = "Not won " + id;
			}
		}

		private void Checks(RectTransform column)
		{
			HorizontalLayoutGroup check = RunSetupUi.CardRow(column, StudioText.Get("atlas.try.check"), StudioText.Get("atlas.try.check_text"), out VerticalLayoutGroup _);
			Control(Ui.Button(check.transform, StudioText.Get("atlas.try.check_button"), () => tryer.Check(), ButtonKind.Go), () => !tryer.Busy, () => StudioText.Get("atlas.try.why.busy")).name = "Check it in the game";
			ScrollRect list = Ui.List(column, out RectTransform rows, 6f);
			list.name = "Findings";
			Ui.Size(list, flexibleHeight: 1f, flexibleWidth: 1f).minHeight = RunSetupUi.Rows(2);
			findings = rows;
			FillFindings();
		}

		private void FillFindings()
		{
			RunSetupUi.Clear(findings);
			CheckAnswer report = tryer.Checked;
			if (report == null)
			{
				RunSetupUi.Note(findings, StudioText.Get("atlas.try.not_checked"));
				return;
			}
			RunSetupUi.Note(findings, report.Findings.Count == 0 ? StudioText.Get("atlas.try.checked_clean") : StudioText.Get("atlas.try.checked", ("errors", report.Errors), ("warnings", report.Warnings)));
			foreach (CheckLine line in report.Findings.OrderBy(f => f.IsError ? 0 : 1))
			{
				TryLines.Finding(findings, line);
			}
		}

		private string LiveWords()
		{
			LiveChanges live = App?.Live;
			if (live == null || Link == null || !Link.Connected)
			{
				return StudioText.Get("atlas.try.live_no_game");
			}
			LiveStatus status = live.StatusOf(draft.ModRoot);
			string text = LiveNote.Words(status, id => id, id => LiveRosterNews.Updated, System.IO.Path.GetFileName(LiveChanges.Key(draft.ModRoot)), tryer.AtlasName()).text;
			return text.Length == 0 ? StudioText.Get("live.ready") : text;
		}
	}

	/// <summary>Lines the Try in game dialogs share: a finding of the game's check (its mark, error or warning, and the game's words) and a node of a seed's layout (its name, its quest and why).</summary>
	public static class TryLines
	{
		/// <summary>A finding of the game's check as a row: a cross in the error colour or the warning's, then its words.</summary>
		public static HorizontalLayoutGroup Finding(Transform parent, CheckLine line)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, line.IsError ? "Error" : "Warning");
			row.childAlignment = TextAnchor.UpperLeft;
			Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(line.IsError ? "error" : "slotStatus"));
			Ui.Size(mark, 18f, 18f);
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(line.Message), RunSetupUi.NoteSize, false, "text");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			return row;
		}

		/// <summary>A node of a seed's layout as a row: the node's name and id, its quest (or none), and why it got it in words.</summary>
		public static HorizontalLayoutGroup Laid(Transform parent, LaidNode node)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 12f, null, "Node " + node.Node);
			row.childAlignment = TextAnchor.UpperLeft;
			TextMeshProUGUI name = Ui.Text(row.transform, StudioText.Get("adventure.try.node_name", ("name", GameWords.NodeName(node.Node)), ("node", node.Node ?? "")), RunSetupUi.NoteSize, true, "text");
			Ui.Size(name, 240f).minWidth = 240f;
			TextMeshProUGUI quest = Ui.Text(row.transform, node.Quest == null ? StudioText.Get("adventure.try.no_quest") : StudioText.Get("adventure.try.quest_why", ("quest", node.Quest), ("why", Why(node))), RunSetupUi.NoteSize, false, "text");
			Ui.Size(quest, flexibleWidth: 1f).minWidth = 0f;
			return row;
		}

		/// <summary>Why a node got its quest, in words (the game's draw: forced, its group, its own extra quests, the adventure's default and because, not named, another way).</summary>
		public static string Why(LaidNode node)
		{
			switch (node.Why)
			{
				case "forced":
					return StudioText.Get("adventure.try.why.forced");
				case "group":
					return StudioText.Get("adventure.try.why.group", ("group", node.Group ?? ""));
				case "extra":
					return StudioText.Get("adventure.try.why.extra");
				case "default":
					switch (node.Because)
					{
						case "empty":
							return StudioText.Get("adventure.try.why.default_empty");
						case "used":
							return StudioText.Get("adventure.try.why.default_used");
						case "limit":
							return StudioText.Get("adventure.try.why.default_limit");
						case "kind":
							return StudioText.Get("adventure.try.why.default_kind", ("kind", node.Kind ?? ""));
						default:
							return StudioText.Get("adventure.try.why.default");
					}
				case "unlisted":
					return StudioText.Get("adventure.try.why.unlisted");
				default:
					return StudioText.Get("adventure.try.why.other");
			}
		}
	}
}
