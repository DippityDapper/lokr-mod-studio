using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Adventures;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Try in game for one of a mod's adventures (its card's Try in game; the adventure and map screens open it too, a node's right-click at From a node), on the game's test profile (TestControlsDialog: off on the player's own): Play it (a new run on the content as it is now, with a seed or the game's pick, a difficulty and a party of up to three roster heroes or the profile's own), From a node (the same run, the party put on a node of its map once the map waits), Preview a seed (what the running game's content lays on each node for a seed, and why, with no run started) and Check it (the game's own check of the adventure as it has it). The steps are AdventureTry's; each says what it did on the answer's line.</summary>
	public sealed class AdventureTryDialog : TestControlsDialog
	{
		/// <summary>The section starting a run.</summary>
		public const string PlaySection = "play";

		/// <summary>The section starting a run at a node.</summary>
		public const string NodeSection = "node";

		/// <summary>The section laying a seed out.</summary>
		public const string PreviewSection = "preview";

		/// <summary>The section of the game's check.</summary>
		public const string CheckSection = "check";

		/// <summary>The seed field's width, in canvas units.</summary>
		public const float SeedWidth = 200f;

		private readonly string modRoot;

		private readonly string adventure;

		private readonly string name;

		private readonly List<string> party = new List<string>();

		private AdventureTry tryer;

		private string seed = "";

		private string difficulty = Difficulties.Normal;

		private string node;

		private ThemedButton normal;

		private ThemedButton easy;

		private TextMeshProUGUI partyLine;

		private SearchList partyList;

		private RectTransform laid;

		private RectTransform findings;

		private System.Action<string, bool> said;

		private System.Action changed;

		/// <summary>The dialog for an adventure of a mod (its name as players see it, when known), a section shown first (null: Play it) and a node picked for From a node.</summary>
		public AdventureTryDialog(string modRoot, string adventure, string name = null, string section = null, string node = null) : base(section ?? PlaySection, null)
		{
			this.modRoot = modRoot;
			this.adventure = adventure;
			this.name = string.IsNullOrEmpty(name) ? adventure : name;
			this.node = node;
		}

		/// <summary>Opens it over the program.</summary>
		public static AdventureTryDialog Open(StudioApp app, string modRoot, string adventure, string name = null, string section = null)
		{
			AdventureTryDialog dialog = new AdventureTryDialog(modRoot, adventure, name, section);
			app?.ShowDialog(dialog);
			return dialog;
		}

		/// <summary>Opens it at From a node with a node picked: what a map node's right-click on the map or adventure screen asks for.</summary>
		public static AdventureTryDialog OpenAtNode(StudioApp app, string modRoot, string adventure, string node, string name = null)
		{
			AdventureTryDialog dialog = new AdventureTryDialog(modRoot, adventure, name, NodeSection, node);
			app?.ShowDialog(dialog);
			return dialog;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("adventure.try.title", ("adventure", name));

		/// <summary>What the dialog does.</summary>
		protected override string Intro => StudioText.Get("adventure.try.intro");

		/// <summary>The steps it runs.</summary>
		public AdventureTry Try => tryer;

		/// <summary>The node picked for From a node, or null.</summary>
		public string Node => node;

		/// <summary>The heroes picked for the party (none: the profile's own).</summary>
		public IReadOnlyList<string> Party => party;

		/// <summary>The sections: play it, from a node, preview a seed, the game's check.</summary>
		protected override IReadOnlyList<(string id, string title)> Sections => new[]
		{
			(PlaySection, StudioText.Get("adventure.try.section.play")),
			(NodeSection, StudioText.Get("adventure.try.section.node")),
			(PreviewSection, StudioText.Get("adventure.try.section.preview")),
			(CheckSection, StudioText.Get("adventure.try.section.check"))
		};

		/// <summary>Lays the dialog out, following its steps until it is gone.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			tryer = AdventureTry.Of(app, modRoot);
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
		}

		/// <summary>Types a seed, as its field does.</summary>
		public void TypeSeed(string typed)
		{
			seed = typed ?? "";
		}

		/// <summary>Picks the difficulty a run starts at (Difficulties).</summary>
		public void PickDifficulty(string picked)
		{
			difficulty = picked == Difficulties.Easy ? Difficulties.Easy : Difficulties.Normal;
			RunSetupUi.Picked(normal, difficulty == Difficulties.Normal);
			RunSetupUi.Picked(easy, difficulty == Difficulties.Easy);
		}

		/// <summary>Picks a node for From a node.</summary>
		public void PickNode(string picked)
		{
			node = string.IsNullOrWhiteSpace(picked) ? null : picked.Trim();
			Refresh();
		}

		/// <summary>Puts a hero in the party or takes it out (at most RunDialog.PartySize).</summary>
		public void ToggleHero(string hero)
		{
			if (!party.Remove(hero) && party.Count < RunDialog.PartySize)
			{
				party.Add(hero);
			}
			if (partyLine != null)
			{
				partyLine.text = PartyWords();
			}
			partyList?.Fill();
			Refresh();
		}

		/// <summary>Starts the run as set (Play it).</summary>
		public void PlayIt()
		{
			if (!GameLink.TrySeed(seed, out int? number))
			{
				return;
			}
			tryer.Play(adventure, number, difficulty, party, name);
		}

		/// <summary>Starts the run as set at the node picked (From a node).</summary>
		public void PlayFromNode()
		{
			if (node == null || !GameLink.TrySeed(seed, out int? number))
			{
				return;
			}
			tryer.PlayFromNode(adventure, node, number, difficulty, party, name);
		}

		/// <summary>Lays the seed typed out in the game (Preview a seed).</summary>
		public void Preview()
		{
			if (!GameLink.TrySeed(seed, out int? number))
			{
				return;
			}
			tryer.Preview(adventure, number, null, name);
		}

		/// <summary>Lays a section out.</summary>
		protected override void BuildSection(string id, RectTransform column)
		{
			laid = null;
			findings = null;
			partyLine = null;
			partyList = null;
			switch (id)
			{
				case NodeSection:
					FromNode(column);
					break;
				case PreviewSection:
					PreviewIt(column);
					break;
				case CheckSection:
					Checks(column);
					break;
				default:
					Play(column);
					break;
			}
		}

		/// <summary>The layout and the check's findings shown again as they are now.</summary>
		protected override void Follow()
		{
			if (laid != null)
			{
				FillLaid();
			}
			if (findings != null)
			{
				FillFindings();
			}
		}

		private void Play(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("adventure.try.play_text"));
			SeedAndDifficulty(column, StudioText.Get("adventure.try.play_button"), PlayIt, () => true, null);
			HorizontalLayoutGroup head = Ui.Row(column, 12f);
			partyLine = Ui.Text(head.transform, PartyWords(), RunSetupUi.RowSize, true);
			Ui.Size(partyLine, flexibleWidth: 1f);
			partyList = SearchList.Build(column, StudioText.Get("run.search_heroes"), Choices.Heroes, RunSetupUi.Rows(3), (row, item) =>
			{
				string id = item.Id;
				Control(RunSetupUi.Small(row.transform, party.Contains(id) ? StudioText.Get("run.take_out") : StudioText.Get("run.put_in"), () => ToggleHero(id), party.Contains(id) ? ButtonKind.Primary : ButtonKind.Plain, 120f), () => !tryer.Busy && (party.Contains(id) || party.Count < RunDialog.PartySize), () => tryer.Busy ? StudioText.Get("atlas.try.why.busy") : StudioText.Get("run.why.party_picked_full", ("most", RunDialog.PartySize)));
			}).FillHeight(1);
		}

		private void FromNode(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("adventure.try.node_text"));
			TextMeshProUGUI picked = Ui.Text(column, node == null ? StudioText.Get("adventure.try.no_node") : StudioText.Get("adventure.try.node_picked", ("node", GameWords.NodeName(node)), ("id", node)), RunSetupUi.RowSize, true);
			picked.name = "Node picked";
			List<PickerItem> items = Choices.MapNodes(adventure).Select(id => new PickerItem { Id = id, Name = GoToDialog.NodeLabel(id), Detail = id }).ToList();
			SearchList.Build(column, StudioText.Get("goto.node_hint"), items, RunSetupUi.Rows(3), null, item =>
			{
				PickNode(item.Id);
				picked.text = StudioText.Get("adventure.try.node_picked", ("node", GameWords.NodeName(node)), ("id", node));
			}, node).WithTyped(typed => string.IsNullOrWhiteSpace(typed) || items.Any(i => i.Matches(typed)) ? null : new PickerItem { Id = GoToDialog.NodeId(typed), Name = typed, Detail = StudioText.Get("goto.node_typed", ("id", GoToDialog.NodeId(typed))) }).FillHeight(1);
			SeedAndDifficulty(column, StudioText.Get("adventure.try.node_button"), PlayFromNode, () => node != null, () => StudioText.Get("adventure.try.why.pick_node"));
		}

		private void PreviewIt(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("adventure.try.preview_text"));
			HorizontalLayoutGroup row = Ui.Row(column, 10f);
			Label(row.transform, StudioText.Get("goto.seed"));
			RunSetupUi.NumberField(row.transform, StudioText.Get("adventure.try.preview_seed_hint"), seed, SeedWidth, text => seed = text ?? "");
			Ui.Space(row.transform);
			Control(Ui.Button(row.transform, StudioText.Get("adventure.try.preview_button"), Preview, ButtonKind.Go), () => !tryer.Busy && GameLink.TrySeed(seed, out int? _), () => tryer.Busy ? StudioText.Get("atlas.try.why.busy") : StudioText.Get("goto.why.bad_seed")).name = "Lay it out";
			ScrollRect list = Ui.List(column, out RectTransform rows, 6f);
			list.name = "Layout";
			Ui.Size(list, flexibleHeight: 1f, flexibleWidth: 1f).minHeight = RunSetupUi.Rows(2);
			laid = rows;
			FillLaid();
		}

		private void Checks(RectTransform column)
		{
			HorizontalLayoutGroup check = RunSetupUi.CardRow(column, StudioText.Get("adventure.try.check"), StudioText.Get("adventure.try.check_text"), out VerticalLayoutGroup _);
			Control(Ui.Button(check.transform, StudioText.Get("adventure.try.check_button"), () => tryer.Check(adventure, null, name), ButtonKind.Go), () => !tryer.Busy, () => StudioText.Get("atlas.try.why.busy")).name = "Check it in the game";
			ScrollRect list = Ui.List(column, out RectTransform rows, 6f);
			list.name = "Findings";
			Ui.Size(list, flexibleHeight: 1f, flexibleWidth: 1f).minHeight = RunSetupUi.Rows(2);
			findings = rows;
			FillFindings();
		}

		private void SeedAndDifficulty(RectTransform column, string go, System.Action start, System.Func<bool> when, System.Func<string> why)
		{
			HorizontalLayoutGroup row = Ui.Row(column, 10f);
			row.childAlignment = TextAnchor.MiddleLeft;
			Label(row.transform, StudioText.Get("goto.seed"));
			RunSetupUi.NumberField(row.transform, StudioText.Get("goto.seed_hint"), seed, SeedWidth, text => seed = text ?? "");
			Label(row.transform, StudioText.Get("goto.difficulty"));
			normal = Control(RunSetupUi.Small(row.transform, StudioText.Get("goto.difficulty.normal"), () => PickDifficulty(Difficulties.Normal), ButtonKind.Plain, 110f));
			easy = Control(RunSetupUi.Small(row.transform, StudioText.Get("goto.difficulty.easy"), () => PickDifficulty(Difficulties.Easy), ButtonKind.Plain, 110f));
			PickDifficulty(difficulty);
			Ui.Space(row.transform);
			Control(Ui.Button(row.transform, go, start, ButtonKind.Go), () => !tryer.Busy && when() && GameLink.TrySeed(seed, out int? _), () => tryer.Busy ? StudioText.Get("atlas.try.why.busy") : !when() && why != null ? why() : StudioText.Get("goto.why.bad_seed")).name = "Start";
		}

		private void FillLaid()
		{
			RunSetupUi.Clear(laid);
			LayoutAnswer layout = tryer.Layout;
			if (layout == null || layout.Adventure != adventure)
			{
				RunSetupUi.Note(laid, StudioText.Get("adventure.try.not_laid_out"));
				return;
			}
			RunSetupUi.Note(laid, StudioText.Plural("adventure.try.laid_out", layout.Nodes.Count(n => n.Quest != null), ("adventure", name), ("seed", layout.Seed ?? "")));
			foreach (LaidNode each in layout.Nodes)
			{
				TryLines.Laid(laid, each);
			}
		}

		private void FillFindings()
		{
			RunSetupUi.Clear(findings);
			CheckAnswer report = tryer.Checked;
			if (report == null || report.Id != adventure)
			{
				RunSetupUi.Note(findings, StudioText.Get("atlas.try.not_checked"));
				return;
			}
			RunSetupUi.Note(findings, report.Findings.Count == 0 ? StudioText.Get("adventure.try.checked_clean", ("adventure", name)) : StudioText.Get("adventure.try.checked", ("adventure", name), ("errors", report.Errors), ("warnings", report.Warnings)));
			foreach (CheckLine line in report.Findings.OrderBy(f => f.IsError ? 0 : 1))
			{
				TryLines.Finding(findings, line);
			}
		}

		private string PartyWords()
		{
			return party.Count == 0 ? StudioText.Get("adventure.try.party_own") : StudioText.Get("adventure.try.party", ("heroes", StudioText.List(party.Select(h => Choices.HeroName(h)))));
		}

		private static void Label(Transform row, string text)
		{
			TextMeshProUGUI label = Ui.Text(row, text, RunSetupUi.RowSize, true);
			label.enableWordWrapping = false;
			Ui.Size(label).minWidth = label.preferredWidth;
		}
	}
}
