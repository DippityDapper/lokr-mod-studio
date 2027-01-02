using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Moving the game around on its test profile (goto): the title screen or the atlas; a new run of an adventure picked from a searchable list, with a seed (or the game's pick) and a difficulty; a jump to a node of the run's map (its ways on, by the names the Game bar gives nodes, or any node of the map, searched by those names or by id) while the map waits for the player. Off on the player's own profile (TestControlsDialog).</summary>
	public sealed class GoToDialog : TestControlsDialog
	{
		/// <summary>The section of the title screen and the atlas.</summary>
		public const string ScreensSection = "screens";

		/// <summary>The section starting an adventure.</summary>
		public const string AdventureSection = "adventure";

		/// <summary>The section jumping to a map node.</summary>
		public const string NodeSection = "node";

		/// <summary>The most ways on shown in a row.</summary>
		public const int WaysPerRow = 4;

		/// <summary>The seed field's width, in canvas units: room for the largest seed (its hint shrinks to fit in a longer language), narrow enough that Difficulty and Start it go beside it in Go to beside a docked card at 1080.</summary>
		public const float SeedWidth = 200f;

		private string adventure;

		private string seed = "";

		private string difficulty = Difficulties.Normal;

		private SearchList adventures;

		private ThemedButton normal;

		private ThemedButton easy;

		private RectTransform ways;

		private TextMeshProUGUI where;

		private string waysShown;

		private TMP_InputField seedField;

		private SearchList nodes;

		private string nodesShown;

		private string nodeSearch = "";

		/// <summary>The dialog showing a section first (null: the map node's on a map, else the adventure's), the pickers' choices given (null: read from the program's mods folder when first needed).</summary>
		public GoToDialog(string section = null, RunChoices choices = null) : base(section, choices)
		{
		}

		/// <summary>Opens the dialog over the program's page, at the map node's section when the game is on a map.</summary>
		public static void Open(StudioApp app)
		{
			bool map = app.Link != null && (app.Link.State.Place == GameState.Map || app.Link.RunSetup.Place == GameState.Map);
			app.ShowDialog(new GoToDialog(map ? NodeSection : AdventureSection));
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("goto.title");

		/// <summary>What the dialog does.</summary>
		protected override string Intro => StudioText.Get("goto.intro");

		/// <summary>The adventure picked, or null.</summary>
		public string Adventure => adventure;

		/// <summary>The sections: the adventure's, the map node's, the title screen and atlas.</summary>
		protected override IReadOnlyList<(string id, string title)> Sections => new[]
		{
			(AdventureSection, StudioText.Get("goto.section.adventure")),
			(NodeSection, StudioText.Get("goto.section.node")),
			(ScreensSection, StudioText.Get("goto.section.screens"))
		};

		/// <summary>Whether the run's map waits for the player (the game's state says so; its context's place when the state doesn't tell).</summary>
		private bool OnMap => Link != null && (Link.State.Place == GameState.Map ? Link.State.Waiting : Facts.Place == GameState.Map);

		/// <summary>Lays a section out.</summary>
		protected override void BuildSection(string id, RectTransform column)
		{
			switch (id)
			{
				case ScreensSection:
					Screens(column);
					break;
				case NodeSection:
					Node(column);
					break;
				default:
					Adventures(column);
					break;
			}
		}

		/// <summary>Picks the difficulty a new run starts at (Difficulties).</summary>
		public void PickDifficulty(string picked)
		{
			difficulty = picked == Difficulties.Easy ? Difficulties.Easy : Difficulties.Normal;
			RunSetupUi.Picked(normal, difficulty == Difficulties.Normal);
			RunSetupUi.Picked(easy, difficulty == Difficulties.Easy);
		}

		/// <summary>Picks an adventure by id, as a click on its card does.</summary>
		public void PickAdventure(string id)
		{
			adventures?.Pick(id);
		}

		/// <summary>The ways on from the node the run is on, laid out again when they changed, and the map's nodes when the run is another adventure's.</summary>
		protected override void Follow()
		{
			if (Section == NodeSection && ways != null)
			{
				if (NodesKey() != nodesShown)
				{
					ShowSection(NodeSection);
					return;
				}
				FillWays();
			}
		}

		/// <summary>The title screen and the atlas, each with Go.</summary>
		private void Screens(RectTransform column)
		{
			HorizontalLayoutGroup title = RunSetupUi.CardRow(column, StudioText.Get("goto.title_screen"), StudioText.Get("goto.title_screen_text"), out VerticalLayoutGroup _);
			Control(Ui.Button(title.transform, StudioText.Get("goto.go"), () => Ask(done => Link.GoToTitle(done), reply => StudioText.Sentence(StudioText.Get("goto.went_title"))), ButtonKind.Go));
			HorizontalLayoutGroup atlas = RunSetupUi.CardRow(column, StudioText.Get("goto.atlas"), StudioText.Get("goto.atlas_text"), out VerticalLayoutGroup _);
			Control(Ui.Button(atlas.transform, StudioText.Get("goto.go"), () => Ask(done => Link.GoToAtlas(done), reply => StudioText.Sentence(StudioText.Get("goto.went_atlas"))), ButtonKind.Go));
			Ui.Text(column, StudioText.Get("goto.atlas_page"), RunSetupUi.RowSize, true);
			SearchList.Build(column, StudioText.Get("goto.atlas_page_hint"), AtlasItems(), RunSetupUi.Rows(2), (row, item) =>
			{
				string id = item.Id;
				string name = item.Name;
				Control(RunSetupUi.Small(row.transform, StudioText.Get("goto.show_page"), () => ShowPage(id, name), ButtonKind.Go, 100f), () => Link != null && Link.KnowsAdventures, () => GameLink.OldGameWhy).name = "Show " + id;
			}).FillHeight(1);
		}

		/// <summary>The atlases Go to offers a page of: the game's shown pages when it is at its atlas, else the game's own and every atlas of the program's mods, each by its name with its id.</summary>
		private List<PickerItem> AtlasItems()
		{
			List<string> ids = new List<string>(Link?.Context.Atlas?.Pages ?? new string[0]);
			if (ids.Count == 0)
			{
				ids.Add(Ironhide.Legends.Model.Metagame.Adventures.AtlasConfig.MainId);
				foreach (StudioMod mod in StudioMods.In(StudioSettings.ModsFolder))
				{
					ids.AddRange(Lokr.Studio.Adventures.AtlasFiles.Of(mod.Root).Where(f => !f.ChangesGame).Select(f => f.Id));
				}
			}
			return ids.Distinct().Select(id => new PickerItem { Id = id, Name = GameNames.Atlas(id), Detail = id }).ToList();
		}

		/// <summary>Shows an atlas's page in the game (the game taken to its atlas first when it is elsewhere).</summary>
		public void ShowPage(string atlas, string name = null)
		{
			string shown = name ?? GameNames.Atlas(atlas);
			Ask(done => { Link.ShowAtlasPage(atlas, Lokr.Studio.Adventures.AtlasTry.WaitSeconds, answer => done(answer.Reply)); return 0; }, reply => StudioText.Sentence(StudioText.Get("goto.shown_page", ("atlas", shown))), shown);
		}

		/// <summary>The adventures' intro (all its lines, never drawn over the search), search and list (taking the height the section has left, down to one row when a banner takes the dialog's room; the dialog widening for three, TestControlsDialog.ListRows), the seed (with the run's own when there is one: beside it, or under it at the right end when a longer language's words don't fit, never shrunk), the difficulty and Start it (beside the seed when the dialog is wide enough for both, giving the list that line's height, else under it).</summary>
		private void Adventures(RectTransform column)
		{
			WholeText.On(RunSetupUi.Note(column, StudioText.Get("goto.adventure_text", ("snapshots", StudioText.Get("run.section.snapshots")), ("run", StudioText.Get("run.title")))));
			adventures = SearchList.Build(column, StudioText.Get("goto.search_adventures"), Choices.Adventures, RunSetupUi.Rows(3), null, item =>
			{
				adventure = item.Id;
				Refresh();
			}, adventure).FillHeight(1);
			SideOrUnder seedAndStart = SideOrUnder.Make(column, 24f, 10f, "Seed and start");
			seedAndStart.childAlignment = TextAnchor.MiddleLeft;
			seedAndStart.otherFills = true;
			SideOrUnder seedLine = SideOrUnder.Make(seedAndStart.transform, 10f, 8f, "Seed line");
			seedLine.childAlignment = TextAnchor.MiddleLeft;
			seedLine.underRight = true;
			HorizontalLayoutGroup row = Ui.Row(seedLine.transform, 10f);
			Label(row.transform, StudioText.Get("goto.seed"));
			seedField = RunSetupUi.NumberField(row.transform, StudioText.Get("goto.seed_hint"), seed, SeedWidth, text =>
			{
				seed = text;
				Refresh();
			});
			string runSeed = Facts.Run?.Seed;
			if (runSeed != null)
			{
				ThemedButton useRunSeed = Control(RunSetupUi.Small(seedLine.transform, StudioText.Get("goto.run_seed", ("seed", runSeed)), UseRunSeed, ButtonKind.Plain, 90f));
				useRunSeed.name = "Use the run's seed";
			}
			HorizontalLayoutGroup start = Ui.Row(seedAndStart.transform, 10f);
			Label(start.transform, StudioText.Get("goto.difficulty"));
			normal = Control(RunSetupUi.Small(start.transform, StudioText.Get("goto.difficulty.normal"), () => PickDifficulty(Difficulties.Normal), ButtonKind.Plain, 110f));
			easy = Control(RunSetupUi.Small(start.transform, StudioText.Get("goto.difficulty.easy"), () => PickDifficulty(Difficulties.Easy), ButtonKind.Plain, 110f));
			PickDifficulty(difficulty);
			Ui.Space(start.transform);
			Control(Ui.Button(start.transform, StudioText.Get("goto.start"), StartIt, ButtonKind.Go), () => adventure != null && GameLink.TrySeed(seed, out int? _), () => adventure == null ? StudioText.Get("goto.why.pick_adventure") : StudioText.Get("goto.why.bad_seed"));
		}

		/// <summary>Puts the run's own seed in the seed field.</summary>
		private void UseRunSeed()
		{
			string runSeed = Facts.Run?.Seed;
			if (runSeed != null && seedField != null)
			{
				seedField.text = runSeed;
			}
		}

		/// <summary>A row's label in bold, on one line, never squeezed narrower than its words.</summary>
		private static void Label(Transform row, string text)
		{
			TextMeshProUGUI label = Ui.Text(row, text, RunSetupUi.RowSize, true);
			label.enableWordWrapping = false;
			Ui.Size(label).minWidth = label.preferredWidth;
		}

		/// <summary>Starts a new run of the adventure picked, with the seed typed (or the game's pick) at the difficulty picked.</summary>
		public void StartIt()
		{
			if (adventure == null || !GameLink.TrySeed(seed, out int? number))
			{
				return;
			}
			string picked = adventure;
			string name = Choices.AdventureName(picked);
			string level = difficulty == Difficulties.Easy ? StudioText.Get("goto.difficulty.easy") : StudioText.Get("goto.difficulty.normal");
			Ask(done => Link.StartAdventure(picked, number, difficulty, done), reply =>
			{
				string used = GameState.Text(reply["seed"]) ?? (number.HasValue ? number.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
				return StudioText.Sentence(used == null ? StudioText.Get("goto.started", ("adventure", name), ("difficulty", level)) : StudioText.Get("goto.started_seed", ("adventure", name), ("difficulty", level), ("seed", used)));
			}, picked);
		}

		/// <summary>Where the run is on its map, its ways on as buttons, and any node of the map (its adventure's, by name or id, searched; a name or id typed that isn't listed jumped to as typed) with Jump; off unless the map waits for the player.</summary>
		private void Node(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("goto.node_text"));
			where = Ui.Text(column, "", RunSetupUi.RowSize, true);
			ways = Ui.Node("Ways", column);
			VerticalLayoutGroup rows = ways.gameObject.AddComponent<VerticalLayoutGroup>();
			rows.spacing = 8f;
			rows.childControlWidth = true;
			rows.childControlHeight = true;
			rows.childForceExpandWidth = true;
			rows.childForceExpandHeight = false;
			waysShown = null;
			Ui.Text(column, StudioText.Get("goto.any_node"), RunSetupUi.RowSize, true);
			nodesShown = NodesKey();
			nodes = SearchList.Build(column, StudioText.Get("goto.node_hint"), NodeItems(), RunSetupUi.Rows(3), (row, item) =>
			{
				string id = item.Id;
				Control(RunSetupUi.Small(row.transform, StudioText.Get("goto.jump"), () => JumpTo(id), ButtonKind.Go, 100f), () => OnMap, () => StudioText.Get("goto.node_only_map")).name = "Jump " + id;
			}).WithTyped(Typed).FillHeight();
			if (nodeSearch.Length > 0)
			{
				nodes.Field.text = nodeSearch;
			}
			nodes.Field.onValueChanged.AddListener(text => nodeSearch = text ?? "");
			DialogKeys.OwnReturn(nodes.Field, JumpToTyped);
			FillWays();
		}

		/// <summary>The map's nodes as the list offers them: the run's adventure's (its content's), then the node the run is on and its ways on when the content doesn't name them; each its name (GameWords.NodeName) and id.</summary>
		private List<PickerItem> NodeItems()
		{
			List<string> ids = Choices.MapNodes(Facts.Run?.Adventure).ToList();
			RunSetupContext facts = Facts;
			foreach (string known in new[] { facts.Node }.Concat(facts.Ways))
			{
				if (!string.IsNullOrEmpty(known) && !ids.Contains(known))
				{
					ids.Add(known);
				}
			}
			return ids.Where(id => !Between(id)).Concat(ids.Where(Between)).Select(id => new PickerItem { Id = id, Name = NodeLabel(id), Detail = id }).ToList();
		}

		/// <summary>Whether a node is one on a path between two others (its id the two joined by "-").</summary>
		private static bool Between(string id)
		{
			string[] ends = (id ?? "").Split('-');
			return ends.Length == 2 && ends[0].Length > 0 && ends[1].Length > 0;
		}

		/// <summary>A node as the list names it: its name ("Woods 2"), or for one on a path the two it is between, as the Game bar says it ("Between Woods 1 and Woods 2").</summary>
		public static string NodeLabel(string id)
		{
			if (!Between(id))
			{
				return GameWords.NodeName(id);
			}
			string words = GameWords.Node(id);
			return words.Length == 0 ? id : char.ToUpper(words[0]) + words.Substring(1);
		}

		/// <summary>What the map's nodes listed depend on: the run's adventure, the node it is on and its ways on that the content doesn't name.</summary>
		private string NodesKey()
		{
			RunSetupContext facts = Facts;
			IReadOnlyList<string> named = Choices.MapNodes(facts.Run?.Adventure);
			return (facts.Run?.Adventure ?? "") + "|" + string.Join(",", new[] { facts.Node }.Concat(facts.Ways).Where(n => !string.IsNullOrEmpty(n) && !named.Contains(n)));
		}

		/// <summary>The row for a name or id typed that names none of the map's nodes listed: jumped to as typed (a name made an id: "Woods 9" is woods9); null when nothing is typed or it matches a node listed.</summary>
		private PickerItem Typed(string search)
		{
			string typed = (search ?? "").Trim();
			if (typed.Length == 0 || NodeItems().Any(i => i.Matches(typed)))
			{
				return null;
			}
			string id = NodeId(typed);
			return new PickerItem { Id = id, Name = typed, Detail = StudioText.Get("goto.node_typed", ("id", id)) };
		}

		/// <summary>Return in the nodes' search: jumps to the node typed (its name or id), or to the only one shown.</summary>
		private void JumpToTyped()
		{
			if (nodes == null || !OnMap)
			{
				return;
			}
			string typed = nodeSearch.Trim();
			string exact = Resolve(typed, false);
			if (exact != null)
			{
				JumpTo(exact);
			}
			else if (nodes.Shown.Count == 1)
			{
				JumpTo(nodes.Shown[0].Id);
			}
		}

		/// <summary>A map node's id from what names it: a node listed by its id or its name (case and spaces aside), else (unless strict) a name made an id (NodeId); null for nothing typed, or none when strict.</summary>
		public string Resolve(string typed, bool asTyped = true)
		{
			string trimmed = (typed ?? "").Trim();
			if (trimmed.Length == 0)
			{
				return null;
			}
			string squeezed = Squeezed(trimmed);
			PickerItem listed = NodeItems().FirstOrDefault(i => i.Id == trimmed) ?? NodeItems().FirstOrDefault(i => Squeezed(i.Id) == squeezed || Squeezed(i.Name) == squeezed);
			return listed != null ? listed.Id : asTyped ? NodeId(trimmed) : null;
		}

		/// <summary>A node's name as its id: its words joined, the first in lower case ("Woods 2" is woods2, "Pre Store 1" is preStore1); a text without spaces as it is.</summary>
		public static string NodeId(string name)
		{
			string trimmed = (name ?? "").Trim();
			string[] words = trimmed.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
			if (words.Length <= 1)
			{
				return trimmed;
			}
			string joined = string.Concat(words);
			return char.ToLowerInvariant(joined[0]) + joined.Substring(1);
		}

		private static string Squeezed(string text)
		{
			return new string((text ?? "").Where(c => !char.IsWhiteSpace(c)).Select(char.ToLowerInvariant).ToArray());
		}

		/// <summary>Jumps the run to a node of its map, by its id or its name.</summary>
		public void JumpTo(string target)
		{
			string id = Resolve(target);
			if (string.IsNullOrEmpty(id) || !OnMap)
			{
				return;
			}
			Ask(done => Link.JumpToNode(id, done), reply => StudioText.Sentence(StudioText.Get("goto.jumped", ("node", GameWords.NodeName(id)))), GameWords.NodeName(id));
		}

		/// <summary>Lays the node the run is on and its ways on out again, when they changed.</summary>
		private void FillWays()
		{
			RunSetupContext facts = Facts;
			bool map = OnMap;
			string shown = map + "|" + facts.Node + "|" + string.Join(",", facts.Ways);
			if (shown == waysShown)
			{
				return;
			}
			waysShown = shown;
			where.text = !map ? StudioText.Get("goto.node_only_map") : facts.Node == null ? StudioText.Get("goto.ways") : StudioText.Get("goto.at_node", ("where", GameWords.Node(facts.Node)));
			where.color = StudioTheme.Current.ColorOf(map ? "text" : "muted");
			RunSetupUi.Clear(ways);
			if (!map)
			{
				return;
			}
			if (facts.Ways.Count == 0)
			{
				RunSetupUi.Note(ways, StudioText.Get("goto.no_ways"));
				return;
			}
			HorizontalLayoutGroup row = null;
			for (int i = 0; i < facts.Ways.Count; i++)
			{
				if (i % WaysPerRow == 0)
				{
					row = Ui.Row(ways, 8f);
				}
				string way = facts.Ways[i];
				Control(RunSetupUi.Small(row.transform, GameWords.NodeName(way), () => JumpTo(way), ButtonKind.Primary, 120f), () => OnMap).name = "Node " + way;
			}
		}
	}
}
