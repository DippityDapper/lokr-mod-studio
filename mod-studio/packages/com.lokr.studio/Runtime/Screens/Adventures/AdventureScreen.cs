using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Adventures;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The adventure screen: one adventure of a mod (or one of the game's, changed by patch) in sections: Where it starts and ends (its name and brief with Writing in, its brief's and save slot's pictures, its unlock: after the tutorial, after an adventure, an achievement or open, its victory achievements, the credits, the map's zoom, the start and boss nodes picked from its map's nodes), The run (its map, the map's orientation, food, gold, items, emergent events' group and chance, global quests, limits, the default quest), Quest groups (made from the quest catalogue, each quest said in words), Nodes (each node's group, extra quests and forced quest; the map's nodes and stops it lacks offered), Advanced (map generation as JSON with a plain line, both files as JSON); beside them Open the map (the map screen), what the game's own checks find, a seed's quests previewed by the game's own draw and the adventure played headless by the game's own run code. Every change one step of Undo (Ctrl+Z, Ctrl+Y); Save writes both files as the game reads them (AdventureDraft). Unsaved changes are kept while the program runs.</summary>
	public sealed partial class AdventureScreen : StudioPage, IModPage
	{
		/// <summary>The side column's width.</summary>
		public const float SideWidth = 470f;

		/// <summary>The sections, in their order.</summary>
		public static readonly string[] Sections = { "entry", "run", "groups", "nodes", "advanced" };

		/// <summary>Opens the adventure's map on the map screen (MapScreen.OpenForAdventure: the mod's own map, or New map from a game map's copy); null says the map screen is coming.</summary>
		public static Action<StudioApp, string, string> OpenMap = MapScreen.OpenForAdventure;

		private static readonly Dictionary<string, AdventureDraft> kept = new Dictionary<string, AdventureDraft>(StringComparer.Ordinal);

		private readonly AdventureDraft draft;

		private StudioApp app;

		private RectTransform body;

		private RectTransform side;

		private RectTransform checksBox;

		private RectTransform previewBox;

		private RectTransform playBox;

		private TextMeshProUGUI status;

		private TextMeshProUGUI title;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private ThemedButton saveButton;

		private readonly Dictionary<string, ThemedButton> sectionButtons = new Dictionary<string, ThemedButton>(StringComparer.Ordinal);

		private string section = Sections[0];

		private string pickedGroup;

		private string pickedNode;

		private string said;

		private bool built;

		private AdventureChecks checks;

		private RunChoices choices;

		private List<AdventureRules.Problem> problems = new List<AdventureRules.Problem>();

		/// <summary>The screen of an adventure being changed (kept while the program runs).</summary>
		public AdventureScreen(AdventureDraft draft)
		{
			this.draft = draft;
			kept[KeyOf(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The adventure changed here.</summary>
		public AdventureDraft Draft => draft;

		/// <summary>The section shown.</summary>
		public string Section => section;

		/// <summary>The quest group picked in Quest groups, or null.</summary>
		public string PickedGroup => pickedGroup;

		/// <summary>The node picked in Nodes, or null.</summary>
		public string PickedNode => pickedNode;

		/// <summary>What the screen said last about a change, or null.</summary>
		public string Said => said;

		/// <summary>What the game's checks found last.</summary>
		public IReadOnlyList<AdventureRules.Problem> Problems => problems;

		/// <summary>The headless runs played last (none before Play it headless).</summary>
		public List<HeadlessRun> Runs { get; private set; } = new List<HeadlessRun>();

		/// <summary>Whether Play it headless is playing.</summary>
		public bool Playing { get; private set; }

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>The mods folder it is in.</summary>
		public string ModsRoot => Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar));

		/// <summary>What the bar says: the adventure's name.</summary>
		public override string Title => StudioText.Get("adventure.title", ("adventure", NameShown()));

		/// <summary>A tutorial's card docks beside it, as on the other screens with a side column.</summary>
		public override bool DocksCard => true;

		/// <summary>The content the screen reads the game's and the mods' quests, maps and atlases from.</summary>
		public StudioContent Content => WorkbenchSession.ContentOf(ModsRoot, null);

		/// <summary>The game's checks on the content (read once while the screen is open).</summary>
		public AdventureChecks Checks => checks ?? (checks = AdventureChecks.Of(Content));

		/// <summary>The content's quest catalogue.</summary>
		public ContentCatalogue Catalogue => Content?.Catalogue;

		/// <summary>The items, achievements and adventures offered by the pickers.</summary>
		public RunChoices Choices => choices ?? (choices = RunChoices.From(Catalogue));

		/// <summary>The draft kept for one of a mod's adventures, or null.</summary>
		public static AdventureDraft Kept(string modRoot, string id)
		{
			return kept.TryGetValue(KeyOf(modRoot, id), out AdventureDraft draft) ? draft : null;
		}

		/// <summary>Forgets the draft kept for one of a mod's adventures (its files read again when it opens next).</summary>
		public static void Forget(string modRoot, string id)
		{
			kept.Remove(KeyOf(modRoot, id));
		}

		/// <summary>The drafts kept for a mod's adventures.</summary>
		public static IEnumerable<AdventureDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			ForgetLive();
			kept.Clear();
		}

		/// <summary>Opens one of a mod's adventures (its own, or a game adventure as it changes it): its kept draft, else read from its files; files the game can't read are said on the bar instead.</summary>
		public static AdventureScreen Open(StudioApp app, string modRoot, string id)
		{
			AdventureDraft draft = Kept(modRoot, id);
			if (draft == null)
			{
				try
				{
					draft = AdventureDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("adventure.open_failed", ("adventure", id), ("why", exception.Message)), true);
					return null;
				}
			}
			AdventureScreen screen = new AdventureScreen(draft);
			app?.Show(screen);
			return screen;
		}

		/// <summary>A game adventure's name in the game's words (its brief's title), else its id.</summary>
		public static string GameName(string modRoot, string id)
		{
			string mods = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			return WorkbenchSession.ContentOf(mods, null)?.Catalogue.Text(AtlasDraft.BriefTitleKey(id)) ?? id;
		}

		/// <summary>Lays out the top row (back, the adventure's name and files, Undo, Redo, Save), what happened last, the sections' buttons and the section, and the side column.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			draft.Changed -= AfterChange;
			draft.Changed += AfterChange;
			WatchInGame();
			VerticalLayoutGroup root = Ui.Column(page, 10f, null, "Adventure screen");
			Ui.Stretch((RectTransform)root.transform);
			root.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(root.transform, 12f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, StudioText.Get("adventure.back"), Back, ButtonKind.Plain, 120f, 44f)).name = "Back to Adventures";
			VerticalLayoutGroup words = Ui.Column(top.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			title = Ui.Text(words.transform, NameShown(), 30f, true, "onBackground");
			title.name = "Adventure name";
			TextLines.Cap(title, 1);
			TextMeshProUGUI file = Ui.Text(words.transform, draft.ChangesGame ? StudioText.Get("adventure.file_game", ("entry", Relative(draft.EntryPath)), ("assigner", Relative(draft.AssignerPath))) : StudioText.Get("adventure.file_own", ("entry", Relative(draft.EntryPath)), ("assigner", Relative(draft.AssignerPath))), Ui.BodySize - 2f, false, "onBackgroundMuted");
			file.name = "Adventure files";
			TextLines.Cap(file, 1);
			if (!draft.ChangesGame && GameAdventures.Ids.Contains(draft.Id))
			{
				TextMeshProUGUI replacing = Ui.Text(words.transform, StudioText.Get("adventure.replaces", ("adventure", GameName(draft.ModRoot, draft.Id))), Ui.BodySize - 2f, true, "onBackground");
				replacing.name = "Adventure replaces";
				TextLines.Cap(replacing, 1);
			}
			undoButton = WorkbenchUi.Small(top.transform, StudioText.Get("adventure.undo"), Undo, ButtonKind.Plain, 80f, 44f);
			undoButton.name = "Undo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("adventure.why.no_undo")));
			redoButton = WorkbenchUi.Small(top.transform, StudioText.Get("adventure.redo"), Redo, ButtonKind.Plain, 80f, 44f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("adventure.why.no_redo")));
			saveButton = UiAnchors.Register("adventure.save", WorkbenchUi.Small(top.transform, StudioText.Get("adventure.save"), () => Save(), ButtonKind.Primary, 120f, 44f));
			saveButton.name = "Save";
			Ui.WhyDisabled(saveButton, () => StudioText.Sentence(StudioText.Get("common.nothing_to_save")));
			status = Ui.Text(root.transform, "", Ui.BodySize - 2f, true, "onBackground");
			status.name = "Adventure status";
			TextLines.Cap(status, 1);
			HorizontalLayoutGroup main = Ui.Row(root.transform, 14f, null, "Sections and side");
			main.childForceExpandHeight = true;
			main.childForceExpandWidth = false;
			Ui.Size(main, flexibleHeight: 1f, flexibleWidth: 1f);
			VerticalLayoutGroup left = Ui.Column(main.transform, 8f, null, "Section column");
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f).minWidth = 0f;
			left.childForceExpandHeight = false;
			Tabs(left.transform);
			ScrollRect list = Ui.List(left.transform, out RectTransform column, 12f);
			list.name = "Adventure section";
			Ui.Size(list, flexibleWidth: 1f, flexibleHeight: 1f);
			body = column;
			ScrollRect sideList = Ui.List(main.transform, out RectTransform sideColumn, 12f);
			sideList.name = "Adventure side";
			LayoutElement width = Ui.Size(sideList, SideWidth, flexibleHeight: 1f);
			width.minWidth = SideWidth;
			side = sideColumn;
			FillBody();
			FillSide();
			RefreshTop();
			root.gameObject.AddComponent<AdventureKeys>().Screen = this;
			built = true;
		}

		private void Tabs(Transform parent)
		{
			FlowLayout tabs = SentenceView.Flow(parent, "Sections");
			tabs.wordGap = 10f;
			tabs.lineGap = 8f;
			tabs.childAlignment = TextAnchor.MiddleLeft;
			sectionButtons.Clear();
			foreach (string shown in Sections)
			{
				string picked = shown;
				ThemedButton button = WorkbenchUi.Small(tabs.transform, SectionName(shown), () => ShowSection(picked), shown == section ? ButtonKind.Primary : ButtonKind.Plain, 120f, 42f);
				button.name = "Section " + shown;
				sectionButtons[shown] = button;
				switch (shown)
				{
					case "entry":
						UiAnchors.Register("adventure.section.entry", button);
						break;
					case "run":
						UiAnchors.Register("adventure.section.run", button);
						break;
					case "groups":
						UiAnchors.Register("adventure.section.groups", button);
						break;
					case "nodes":
						UiAnchors.Register("adventure.section.nodes", button);
						break;
					default:
						UiAnchors.Register("adventure.section.advanced", button);
						break;
				}
			}
		}

		/// <summary>A section's name.</summary>
		public static string SectionName(string section)
		{
			switch (section)
			{
				case "entry": return StudioText.Get("adventure.section.entry");
				case "run": return StudioText.Get("adventure.section.run");
				case "groups": return StudioText.Get("adventure.section.groups");
				case "nodes": return StudioText.Get("adventure.section.nodes");
				default: return StudioText.Get("adventure.section.advanced");
			}
		}

		/// <summary>Shows a section (one of Sections).</summary>
		public void ShowSection(string shown)
		{
			section = Sections.Contains(shown) ? shown : Sections[0];
			foreach (KeyValuePair<string, ThemedButton> button in sectionButtons)
			{
				if (button.Value != null)
				{
					WorkbenchPage.Face(button.Value, button.Key == section ? ButtonKind.Primary : ButtonKind.Plain);
				}
			}
			FillBody();
			if (body != null)
			{
				body.anchoredPosition = new Vector2(body.anchoredPosition.x, 0f);
			}
			StudioEvents.Raise("adventure.section_shown", ("section", section));
		}

		/// <summary>Lays the section out again.</summary>
		public void FillBody()
		{
			if (body == null)
			{
				return;
			}
			Clear(body);
			switch (section)
			{
				case "run":
					RunSection();
					break;
				case "groups":
					GroupsSection();
					break;
				case "nodes":
					NodesSection();
					break;
				case "advanced":
					AdvancedSection();
					break;
				default:
					EntrySection();
					break;
			}
		}

		private void EntrySection()
		{
			string language = WritingLanguage.Current;
			VerticalLayoutGroup card = WordsUi.Card(body, "Name and brief");
			HorizontalLayoutGroup head = Ui.Row(card.transform, 10f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = WordsUi.Heading(head.transform, StudioText.Get("adventure.entry.brief"));
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			WritingSwitch.Build(head.transform, app, draft.ModRoot, 38f, 220f);
			WritingFollower.On(card.gameObject, FillBody);
			WordsUi.Note(card.transform, StudioText.Get("adventure.entry.brief_note"));
			TMP_InputField name = Ui.TextField(card.transform, GameText(draft.NameKey) ?? StudioText.Get("adventure.entry.name_hint"), draft.Text(draft.NameKey, language), text =>
			{
				draft.SetText(draft.NameKey, language, text);
				if (title != null)
				{
					title.text = NameShown();
				}
			});
			name.name = "Adventure name field";
			UiAnchors.Register("adventure.name", name);
			TMP_InputField description = WordsUi.TextBox(card.transform, GameText(draft.DescriptionKey) ?? StudioText.Get("adventure.entry.description_hint"), draft.Text(draft.DescriptionKey, language), text => draft.SetText(draft.DescriptionKey, language, text));
			description.name = "Adventure description";
			if (draft.IsTutorial)
			{
				WordsUi.Note(card.transform, StudioText.Get("adventure.entry.tutorial"));
			}
			PicturesCard();
			VerticalLayoutGroup unlock = WordsUi.Card(body, "Unlock");
			UiAnchors.Register("adventure.unlock", unlock);
			WordsUi.Heading(unlock.transform, StudioText.Get("adventure.entry.unlock"));
			Ui.Text(unlock.transform, UnlockWords(), WordsUi.TextSize, true, "text").name = "Unlock words";
			FlowLayout ways = WordsUi.Chips(unlock.transform, "Unlock ways");
			string now = draft.UnlockAchievement;
			WordsUi.Choice(ways.transform, StudioText.Get("adventure.unlock.after_tutorial"), now == AfterTutorial, () => SetUnlock(AfterTutorial)).name = "After the tutorial";
			UiAnchors.Register("adventure.unlock.after", WordsUi.Choice(ways.transform, StudioText.Get("adventure.unlock.after_adventure"), now != null && now != AfterTutorial && AdventureWonBy(now) != null, PickUnlockAdventure)).name = "After an adventure";
			WordsUi.Choice(ways.transform, StudioText.Get("adventure.unlock.achievement"), now != null && now != AfterTutorial && AdventureWonBy(now) == null, () => PickAchievement(StudioText.Get("adventure.unlock.pick_achievement"), SetUnlock)).name = "An achievement";
			WordsUi.Choice(ways.transform, StudioText.Get("adventure.unlock.open"), now == null, () => SetUnlock(null)).name = "Open from the start";
			WordsUi.Note(unlock.transform, StudioText.Get("adventure.unlock.atlas_note"));
			VerticalLayoutGroup won = WordsUi.Card(body, "Won");
			WordsUi.Heading(won.transform, StudioText.Get("adventure.entry.won"));
			List<string> victory = draft.VictoryAchievements;
			if (victory.Count == 0)
			{
				WordsUi.Note(won.transform, StudioText.Get("adventure.won.none"));
			}
			foreach (string achievement in victory)
			{
				string gone = achievement;
				HorizontalLayoutGroup row = RunSetupUi.CardRow(won.transform, RunChoices.NameIn(Choices.Achievements, achievement), achievement, out VerticalLayoutGroup _);
				RunSetupUi.Small(row.transform, StudioText.Get("adventure.remove"), () =>
				{
					draft.SetVictoryAchievements(draft.VictoryAchievements.Where(a => a != gone));
					FillBody();
				}, ButtonKind.Plain, 100f).name = "Remove " + achievement;
			}
			WorkbenchUi.Small(Buttons(won.transform, "Won buttons"), StudioText.Get("adventure.won.add"), () => PickAchievement(StudioText.Get("adventure.won.pick"), picked =>
			{
				draft.SetVictoryAchievements(draft.VictoryAchievements.Concat(new[] { picked }));
				FillBody();
			}), ButtonKind.Plain, 200f, 40f).name = "Add a victory achievement";
			WorkbenchUi.Check(won.transform, StudioText.Get("adventure.won.credits"), draft.CreditsOnWin, on =>
			{
				draft.SetCreditsOnWin(on);
				FillBody();
			}, "Credits on win");
			VerticalLayoutGroup map = WordsUi.Card(body, "Start and boss");
			UiAnchors.Register("adventure.start_boss", map);
			WordsUi.Heading(map.transform, StudioText.Get("adventure.entry.nodes"));
			WordsUi.Note(map.transform, StudioText.Get("adventure.entry.nodes_note", ("map", draft.Map ?? "")));
			NodeRow(map.transform, StudioText.Get("adventure.entry.start", ("node", draft.StartNode)), () => PickMapNode(StudioText.Get("adventure.entry.pick_start"), false, n =>
			{
				draft.SetStartNode(n);
				FillBody();
			}), "Pick start");
			NodeRow(map.transform, StudioText.Get("adventure.entry.boss", ("node", draft.BossNode)), () => PickMapNode(StudioText.Get("adventure.entry.pick_boss"), false, n =>
			{
				draft.SetBossNode(n);
				FillBody();
			}), "Pick boss");
			AdventureNode boss = draft.Node(draft.BossNode);
			WordsUi.Note(map.transform, boss?.Forced != null ? StudioText.Get("adventure.entry.boss_quest", ("quest", AdventureWords.Named(boss.Forced, Catalogue))) : StudioText.Get("adventure.entry.boss_no_quest"));
			WordsUi.Note(map.transform, StudioText.Get("adventure.entry.zoom"));
			HorizontalLayoutGroup zoomRow = Ui.Row(map.transform, 8f, null, "Zoom row");
			zoomRow.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField zoom = RunSetupUi.Field(zoomRow.transform, StudioText.Get("adventure.entry.zoom_hint"), draft.MapZoom > 0d ? AdventureWords.Number(draft.MapZoom) : "", 160f);
			Ui.Space(zoomRow.transform);
			zoom.name = "Map zoom";
			zoom.onEndEdit.AddListener(text =>
			{
				draft.SetMapZoom(string.IsNullOrWhiteSpace(text) ? 0d : ReadNumber(text) ?? draft.MapZoom);
			});
		}

		/// <summary>A row of buttons that keep their own size, wrapping when short of room.</summary>
		private static Transform Buttons(Transform parent, string name)
		{
			return WordsUi.Chips(parent, name).transform;
		}

		private ThemedButton NodeRow(Transform parent, string words, Action pick, string name)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, name);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI shown = Ui.Text(row.transform, words, WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(shown, flexibleWidth: 1f).minWidth = 0f;
			ThemedButton button = WorkbenchUi.Small(row.transform, StudioText.Get("adventure.pick"), pick, ButtonKind.Plain, 90f, 40f);
			button.name = name;
			return button;
		}

		private void RunSection()
		{
			VerticalLayoutGroup map = WordsUi.Card(body, "Map");
			WordsUi.Heading(map.transform, StudioText.Get("adventure.run.map"));
			HorizontalLayoutGroup row = Ui.Row(map.transform, 8f, null, "Map row");
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI on = Ui.Text(row.transform, StudioText.Get("adventure.run.map_is", ("map", draft.Map ?? "")), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			on.name = "Map words";
			Ui.Size(on, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("adventure.map", WorkbenchUi.Small(row.transform, StudioText.Get("adventure.pick"), PickMap, ButtonKind.Plain, 90f, 40f)).name = "Pick a map";
			WordsUi.Note(map.transform, StudioText.Get("adventure.run.orientation"));
			FlowLayout ways = WordsUi.Chips(map.transform, "Orientations");
			foreach (string orientation in AdventureDraft.Orientations)
			{
				string picked = orientation;
				bool isIt = orientation == "Custom" ? !AdventureDraft.Orientations.Take(2).Contains(draft.Orientation) : draft.Orientation == orientation;
				WordsUi.Choice(ways.transform, Orientation(orientation), isIt, () =>
				{
					draft.SetOrientation(picked);
					FillBody();
				}).name = "Orientation " + orientation;
			}
			WordsUi.Note(map.transform, AdventureWords.Orientation(draft.Orientation));
			VerticalLayoutGroup guild = WordsUi.Card(body, "Start of a run");
			UiAnchors.Register("adventure.guild", guild);
			WordsUi.Heading(guild.transform, StudioText.Get("adventure.run.start"));
			HorizontalLayoutGroup amounts = Ui.Row(guild.transform, 10f, null, "Food and gold");
			amounts.childAlignment = TextAnchor.MiddleLeft;
			Ui.Text(amounts.transform, StudioText.Get("adventure.run.food"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			TMP_InputField food = RunSetupUi.NumberField(amounts.transform, StudioText.Get("adventure.run.amount_hint"), draft.Food.ToString(CultureInfo.InvariantCulture), 110f);
			food.name = "Food";
			food.onEndEdit.AddListener(text => draft.SetFood(RunSetupUi.Number(text) ?? draft.Food));
			Ui.Text(amounts.transform, StudioText.Get("adventure.run.gold"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			TMP_InputField gold = RunSetupUi.NumberField(amounts.transform, StudioText.Get("adventure.run.amount_hint"), draft.Gold.ToString(CultureInfo.InvariantCulture), 110f);
			gold.name = "Gold";
			gold.onEndEdit.AddListener(text => draft.SetGold(RunSetupUi.Number(text) ?? draft.Gold));
			WordsUi.Note(guild.transform, StudioText.Get("adventure.run.items"));
			List<string> items = draft.Items;
			if (items.Count == 0)
			{
				WordsUi.Note(guild.transform, StudioText.Get("adventure.run.no_items"));
			}
			for (int i = 0; i < items.Count; i++)
			{
				int at = i;
				HorizontalLayoutGroup itemRow = RunSetupUi.CardRow(guild.transform, Choices.ItemName(items[i]), items[i], out VerticalLayoutGroup _);
				RunSetupUi.Small(itemRow.transform, StudioText.Get("adventure.remove"), () =>
				{
					List<string> now = draft.Items;
					now.RemoveAt(at);
					draft.SetItems(now);
					FillBody();
				}, ButtonKind.Plain, 100f).name = "Remove item " + items[i];
			}
			UiAnchors.Register("adventure.items", WorkbenchUi.Small(Buttons(guild.transform, "Item buttons"), StudioText.Get("adventure.run.add_item"), PickItem, ButtonKind.Plain, 160f, 40f)).name = "Add an item";
			VerticalLayoutGroup emergent = WordsUi.Card(body, "Emergent events");
			WordsUi.Heading(emergent.transform, StudioText.Get("adventure.run.emergent"));
			WordsUi.Note(emergent.transform, StudioText.Get("adventure.run.emergent_note"));
			GroupChips(emergent.transform, draft.EmergentGroup, false, picked =>
			{
				draft.SetEmergentGroup(picked);
				FillBody();
			}, "Emergent group");
			HorizontalLayoutGroup chance = Ui.Row(emergent.transform, 10f, null, "Chance");
			chance.childAlignment = TextAnchor.MiddleLeft;
			Ui.Text(chance.transform, StudioText.Get("adventure.run.chance"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			TMP_InputField percent = RunSetupUi.Field(chance.transform, StudioText.Get("adventure.run.chance_hint"), AdventureWords.Number(Math.Round(draft.EmergentChance * 100d, 2)), 110f);
			percent.name = "Emergent chance";
			percent.onEndEdit.AddListener(text =>
			{
				double? typed = ReadNumber(text);
				if (typed.HasValue)
				{
					draft.SetEmergentChance(typed.Value / 100d);
				}
				FillBody();
			});
			VerticalLayoutGroup globals = WordsUi.Card(body, "Global quests");
			WordsUi.Heading(globals.transform, StudioText.Get("adventure.run.globals"));
			WordsUi.Note(globals.transform, StudioText.Get("adventure.run.globals_note"));
			QuestRows(globals.transform, draft.GlobalQuests, gone =>
			{
				draft.SetGlobalQuests(draft.GlobalQuests.Where(q => q != gone));
				FillBody();
			});
			WorkbenchUi.Small(Buttons(globals.transform, "Global buttons"), StudioText.Get("adventure.run.add_global"), () => PickQuests(StudioText.Get("adventure.run.globals"), StudioText.Get("adventure.run.globals_pick"), draft.GlobalQuests, picked =>
			{
				draft.SetGlobalQuests(draft.GlobalQuests.Concat(new[] { picked }));
				FillBody();
			}, true), ButtonKind.Plain, 200f, 40f).name = "Add a global quest";
			VerticalLayoutGroup limits = WordsUi.Card(body, "Limits");
			WordsUi.Heading(limits.transform, StudioText.Get("adventure.run.limits"));
			WordsUi.Note(limits.transform, StudioText.Get("adventure.run.limits_note"));
			List<(string tag, int max)> now = draft.Limits;
			for (int i = 0; i < now.Count; i++)
			{
				int at = i;
				HorizontalLayoutGroup limitRow = Ui.Row(limits.transform, 8f, null, "Limit " + now[i].tag);
				limitRow.childAlignment = TextAnchor.MiddleLeft;
				TMP_InputField tag = RunSetupUi.Field(limitRow.transform, StudioText.Get("adventure.run.limit_tag"), now[i].tag, -1f);
				tag.name = "Limit tag";
				tag.onEndEdit.AddListener(text =>
				{
					List<(string tag, int max)> changed = draft.Limits;
					changed[at] = (text, changed[at].max);
					draft.SetLimits(changed);
				});
				Ui.Text(limitRow.transform, StudioText.Get("adventure.run.limit_most"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
				TMP_InputField most = RunSetupUi.NumberField(limitRow.transform, StudioText.Get("adventure.run.amount_hint"), now[i].max.ToString(CultureInfo.InvariantCulture), 90f);
				most.name = "Limit most";
				most.onEndEdit.AddListener(text =>
				{
					List<(string tag, int max)> changed = draft.Limits;
					changed[at] = (changed[at].tag, RunSetupUi.Number(text) ?? changed[at].max);
					draft.SetLimits(changed);
				});
				RunSetupUi.Small(limitRow.transform, StudioText.Get("adventure.remove"), () =>
				{
					List<(string tag, int max)> changed = draft.Limits;
					changed.RemoveAt(at);
					draft.SetLimits(changed);
					FillBody();
				}, ButtonKind.Plain, 100f).name = "Remove limit";
			}
			WorkbenchUi.Small(Buttons(limits.transform, "Limit buttons"), StudioText.Get("adventure.run.add_limit"), () =>
			{
				draft.SetLimits(draft.Limits.Concat(new[] { ("BLOCKER", 3) }));
				FillBody();
			}, ButtonKind.Plain, 160f, 40f).name = "Add a limit";
			VerticalLayoutGroup fallback = WordsUi.Card(body, "Default quest");
			WordsUi.Heading(fallback.transform, StudioText.Get("adventure.run.default_quest"));
			WordsUi.Note(fallback.transform, StudioText.Get("adventure.run.default_quest_note"));
			NodeRow(fallback.transform, draft.DefaultQuest == null ? StudioText.Get("adventure.run.no_default") : AdventureWords.Named(draft.DefaultQuest, Catalogue), () => PickQuests(StudioText.Get("adventure.run.default_quest"), StudioText.Get("adventure.run.default_pick"), new[] { draft.DefaultQuest }, picked =>
			{
				draft.SetDefaultQuest(picked);
				FillBody();
			}, false), "Pick the default quest");
		}

		/// <summary>An orientation's name.</summary>
		public static string Orientation(string orientation)
		{
			switch (orientation)
			{
				case "Horizontal": return StudioText.Get("adventure.orientation.horizontal");
				case "Vertical": return StudioText.Get("adventure.orientation.vertical");
				default: return StudioText.Get("adventure.orientation.custom");
			}
		}

		private void QuestRows(Transform parent, List<string> quests, Action<string> remove)
		{
			if (quests.Count == 0)
			{
				WordsUi.Note(parent, StudioText.Get("adventure.no_quests"));
			}
			foreach (string quest in quests)
			{
				string gone = quest;
				CatalogueQuest known = Catalogue?.Quest(quest.Split('|')[0].Trim());
				HorizontalLayoutGroup row = RunSetupUi.CardRow(parent, AdventureWords.Named(quest, Catalogue), known == null ? StudioText.Get("adventure.quest_unknown", ("quest", quest)) : AdventureWords.Detail(known, Catalogue), out VerticalLayoutGroup card);
				card.name = "Quest " + quest;
				RunSetupUi.Small(row.transform, StudioText.Get("adventure.remove"), () => remove(gone), ButtonKind.Plain, 100f).name = "Remove " + quest;
			}
		}

		private void GroupChips(Transform parent, string now, bool defaultChoice, Action<string> picked, string name)
		{
			FlowLayout chips = WordsUi.Chips(parent, name);
			if (defaultChoice)
			{
				WordsUi.Choice(chips.transform, StudioText.Get("adventure.nodes.default_group", ("group", draft.DefaultGroup ?? "")), now == null, () => picked(null)).name = name + " default";
			}
			foreach (string group in draft.Groups)
			{
				string chosen = group;
				WordsUi.Choice(chips.transform, group, group == now, () => picked(chosen)).name = name + " " + group;
			}
			if (!defaultChoice)
			{
				WordsUi.Choice(chips.transform, StudioText.Get("adventure.run.no_group"), now == null, () => picked(null)).name = name + " none";
			}
		}

		/// <summary>Opens the quest catalogue for picking quests (many: Add several, the dialog staying open), given each id picked.</summary>
		public QuestCatalogueDialog PickQuests(string heading, string text, IEnumerable<string> had, Action<string> picked, bool many)
		{
			QuestCatalogueDialog dialog = new QuestCatalogueDialog(Catalogue, heading, text, (had ?? Enumerable.Empty<string>()).Where(q => q != null).Select(q => q.Split('|')[0].Trim()), picked, many);
			app?.ShowDialog(dialog);
			return dialog;
		}

		private void PickAchievement(string heading, Action<string> picked)
		{
			app?.ShowDialog(new CataloguePicker(heading, StudioText.Get("adventure.achievement_text"), Choices.Achievements.ToList(), item => picked(item.Id)));
		}

		private void PickUnlockAdventure()
		{
			app?.ShowDialog(new AdventurePickerDialog(draft.ModRoot, StudioText.Get("adventure.unlock.pick_adventure"), StudioText.Get("adventure.unlock.pick_adventure_text"), new[] { draft.Id }, picked => UnlockAfter(picked), true));
		}

		/// <summary>Unlocks the adventure once another is won: its first victory achievement; says so when that adventure completes none.</summary>
		public bool UnlockAfter(string adventure)
		{
			string achievement = VictoryOf(adventure).FirstOrDefault();
			if (achievement == null)
			{
				Say(StudioText.Get("adventure.said.no_victory", ("adventure", GameName(draft.ModRoot, adventure))), true);
				return false;
			}
			SetUnlock(achievement);
			return true;
		}

		private void SetUnlock(string achievement)
		{
			draft.SetUnlock(achievement);
			StudioEvents.Raise("adventure.unlock_set", ("adventure", draft.Id));
			FillBody();
		}

		private void PickItem()
		{
			app?.ShowDialog(new CataloguePicker(StudioText.Get("adventure.run.add_item"), StudioText.Get("adventure.run.items_text"), Choices.Items.ToList(), item =>
			{
				draft.SetItems(draft.Items.Concat(new[] { item.Id }));
				FillBody();
			}));
		}

		/// <summary>The maps a run can be on: the game's and the mod's own.</summary>
		public List<string> MapChoices()
		{
			return GameAdventures.Maps().Concat(AtlasFiles.Maps(draft.ModRoot).Select(m => m.Id)).Distinct().ToList();
		}

		private void PickMap()
		{
			List<string> own = AtlasFiles.Maps(draft.ModRoot).Select(m => m.Id).ToList();
			List<PickerItem> items = MapChoices().Select(m => new PickerItem { Id = m, Name = m, Detail = own.Contains(m) ? StudioText.Get("adventure.run.map_own") : StudioText.Get("adventure.run.map_game") }).ToList();
			app?.ShowDialog(new CataloguePicker(StudioText.Get("adventure.run.pick_map"), StudioText.Get("adventure.run.pick_map_text"), items, item =>
			{
				draft.SetMap(item.Id);
				Say(StudioText.Get("adventure.said.map", ("map", item.Id)));
				FillBody();
				FillChecks();
			}));
		}

		/// <summary>The ids of the adventure's map's nodes (and its stops), as the game builds it.</summary>
		public List<string> MapNodes(bool stops)
		{
			return GameAdventures.NodesOf(Checks.Map(draft.Map, out string _), stops);
		}

		private void PickMapNode(string heading, bool stops, Action<string> picked, IEnumerable<string> leaveOut = null)
		{
			HashSet<string> left = new HashSet<string>(leaveOut ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
			List<PickerItem> items = MapNodes(stops).Where(n => !left.Contains(n)).Select(n => new PickerItem { Id = n, Name = n, Detail = NodeDetail(n) }).ToList();
			app?.ShowDialog(new CataloguePicker(heading, StudioText.Get("adventure.nodes.pick_text", ("map", draft.Map ?? "")), items, item => picked(item.Id)));
		}

		private string NodeDetail(string node)
		{
			return draft.Nodes.Contains(node) ? NodeWords(node) : StudioText.Get("adventure.nodes.not_named");
		}

		/// <summary>The achievements winning an adventure completes (the mod's own as it is here, else as the content has it).</summary>
		public List<string> VictoryOf(string adventure)
		{
			if (adventure == draft.Id)
			{
				return draft.VictoryAchievements;
			}
			AdventureDraft other = Kept(draft.ModRoot, adventure);
			if (other != null)
			{
				return other.VictoryAchievements;
			}
			using (Content.Use())
			{
				try
				{
					return AdventureDefinitionConfig.Parse(ContentLists.Adventures()).Find(adventure)?.victoryAchievements?.ToList() ?? new List<string>();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_ADVENTURE couldn't read the adventures: " + exception.Message);
					return new List<string>();
				}
			}
		}

		/// <summary>The adventure whose win completes an achievement (by the content's adventures), or null.</summary>
		public string AdventureWonBy(string achievement)
		{
			if (string.IsNullOrEmpty(achievement))
			{
				return null;
			}
			using (Content.Use())
			{
				try
				{
					return AdventureDefinitionConfig.Parse(ContentLists.Adventures()).adventures.FirstOrDefault(a => a.id != draft.Id && a.victoryAchievements != null && a.victoryAchievements.Contains(achievement))?.id;
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_ADVENTURE couldn't read the adventures: " + exception.Message);
					return null;
				}
			}
		}

		/// <summary>How the adventure unlocks, in words.</summary>
		public string UnlockWords()
		{
			string achievement = draft.UnlockAchievement;
			if (achievement == null)
			{
				return StudioText.Get("adventure.unlock.words_open");
			}
			if (achievement == AfterTutorial)
			{
				return StudioText.Get("adventure.unlock.words_tutorial");
			}
			string after = AdventureWonBy(achievement);
			return after != null ? StudioText.Get("adventure.unlock.words_adventure", ("adventure", GameName(draft.ModRoot, after)), ("achievement", achievement)) : StudioText.Get("adventure.unlock.words_achievement", ("achievement", RunChoices.NameIn(Choices.Achievements, achievement)), ("id", achievement));
		}

		/// <summary>The achievement the tutorial's win completes, which the game's adventures after it unlock by.</summary>
		public const string AfterTutorial = "after_tutorial";

		/// <summary>Goes back one change and says so.</summary>
		public void Undo()
		{
			if (draft.Undo())
			{
				Say(StudioText.Get("adventure.said.undone"));
				AfterHistory();
			}
		}

		/// <summary>Does the last change undone again and says so.</summary>
		public void Redo()
		{
			if (draft.Redo())
			{
				Say(StudioText.Get("adventure.said.redone"));
				AfterHistory();
			}
		}

		/// <summary>Saves the adventure into the mod (AdventureDraft.Save) and says what it wrote (Where it starts and ends laid out again, its pictures now the mod's files), or why it couldn't; null when saved, else why not.</summary>
		public string Save()
		{
			if (!draft.Unsaved)
			{
				return null;
			}
			List<string> written;
			try
			{
				written = draft.Save();
				WorkbenchSession.FilesWritten(draft.ModRoot, written);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				string why = ModChange.Said(failed, draft.ModRoot);
				Say(StudioText.Get("adventure.said.not_saved", ("why", why)), true);
				return why;
			}
			SavedInGame(written);
			if (section == Sections[0] && built)
			{
				FillBody();
			}
			Say(StudioText.Get("adventure.said.saved", ("entry", Relative(draft.EntryPath)), ("assigner", Relative(draft.AssignerPath))));
			if (title != null)
			{
				title.text = NameShown();
			}
			return null;
		}

		/// <summary>Back to the mod's Adventures page (unsaved changes kept, the card saying so).</summary>
		public void Back()
		{
			PictureTextures.Forget();
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new AdventuresPage(mod));
			}
		}

		private void AfterChange()
		{
			if (!built)
			{
				return;
			}
			if (app != null && app.Page != this)
			{
				draft.Changed -= AfterChange;
				built = false;
				return;
			}
			RefreshTop();
			FillChecks();
			GoLive();
		}

		private void AfterHistory()
		{
			FillBody();
			if (title != null)
			{
				title.text = NameShown();
			}
		}

		private void RefreshTop()
		{
			if (undoButton == null)
			{
				return;
			}
			undoButton.interactable = draft.CanUndo;
			redoButton.interactable = draft.CanRedo;
			saveButton.interactable = draft.Unsaved;
			if (status != null)
			{
				string state = draft.IsNew ? StudioText.Get("adventure.status.new") : draft.Unsaved ? StudioText.Get("adventure.status.unsaved") : StudioText.Get("adventure.status.saved");
				status.text = said == null ? state : draft.Unsaved ? StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(said)), ("second", StudioText.Sentence(state))) : StudioText.Sentence(said);
			}
		}

		private void Say(string text, bool problem = false)
		{
			said = text;
			RefreshTop();
			if (problem)
			{
				app?.LinkBar?.Say(StudioText.Sentence(text), true);
			}
		}

		/// <summary>Lays the side column out again: Open the map, In the game (Try in game: play it, from a node, the game's check), the checks, Play it headless and Preview a seed (in Mod Studio and in the game; its long list last).</summary>
		public void FillSide()
		{
			if (side == null)
			{
				return;
			}
			Clear(side);
			VerticalLayoutGroup map = WordsUi.Card(side, "Its map");
			WordsUi.Heading(map.transform, StudioText.Get("adventure.side.map", ("map", draft.Map ?? "")));
			WordsUi.Note(map.transform, StudioText.Get("adventure.side.map_note"));
			ThemedButton open = UiAnchors.Register("adventure.open_map", WorkbenchUi.Small(Buttons(map.transform, "Map buttons"), StudioText.Get("adventure.side.open_map"), () =>
			{
				if (OpenMap != null)
				{
					OpenMap(app, draft.ModRoot, draft.Map);
				}
				else
				{
					app?.ShowDialog(new ComingSoonDialog(StudioText.Get("adventure.side.map_coming")));
				}
			}, ButtonKind.Plain, 160f, 40f));
			open.name = "Open the map";
			InGameCard();
			VerticalLayoutGroup card = WordsUi.Card(side, "Checks");
			UiAnchors.Register("adventure.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("adventure.side.checks"));
			checksBox = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
			WordsUi.Note(card.transform, StudioText.Get("adventure.checks.whole_note"));
			UiAnchors.Register("adventure.check_whole", WorkbenchUi.Small(Buttons(card.transform, "Check buttons"), StudioText.Get("adventure.checks.whole"), () => CheckWhole(), ButtonKind.Plain, 200f, 40f)).name = "The game's whole check";
			wholeBox = (RectTransform)Ui.Column(card.transform, 4f, null, "Whole check lines").transform;
			FillWhole();
			VerticalLayoutGroup play = WordsUi.Card(side, "Play it headless");
			UiAnchors.Register("adventure.play_card", play);
			WordsUi.Heading(play.transform, StudioText.Get("adventure.side.play"));
			WordsUi.Note(play.transform, StudioText.Get("adventure.side.play_note", ("seeds", AdventureRuns.Seeds), ("fights", AdventureRuns.MostFights)));
			ThemedButton playButton = UiAnchors.Register("adventure.play", WorkbenchUi.Small(Buttons(play.transform, "Play buttons"), StudioText.Get("adventure.side.play_button"), () =>
			{
				if (Application.isPlaying && app != null)
				{
					app.StartCoroutine(PlayHeadless());
				}
				else
				{
					PlayNow();
				}
			}, ButtonKind.Primary, 200f, 42f));
			playButton.name = "Play it headless";
			playButton.interactable = !Playing;
			playBox = (RectTransform)Ui.Column(play.transform, 4f, null, "Run lines").transform;
			FillRuns();
			PreviewCard();
		}

		/// <summary>The game's whole check found last (none before The game's whole check).</summary>
		public List<CheckFinding> Whole { get; private set; }

		private RectTransform wholeBox;

		/// <summary>Runs the game's whole check on the adventure as it is now (AdventureChecks.Full, the content read with its unsaved files) and shows what it found.</summary>
		public List<CheckFinding> CheckWhole()
		{
			Whole = AdventureChecks.Full(StudioContent.Load(ModsRoot, draft.Edits()), draft.Id);
			FillWhole();
			StudioEvents.Raise("adventure.checked", ("adventure", draft.Id));
			return Whole;
		}

		private void FillWhole()
		{
			if (wholeBox == null || Whole == null)
			{
				return;
			}
			Clear(wholeBox);
			foreach (CheckFinding finding in Whole)
			{
				string color = finding.severity == CheckSeverity.Error ? "error" : finding.severity == CheckSeverity.Warning ? "slotStatus" : "muted";
				Ui.Text(wholeBox, StudioText.Sentence(finding.message), WordsUi.NoteSize, false, color).name = "Whole " + finding.severity;
			}
		}

		private void FillChecks()
		{
			problems = Checks.Check(draft);
			if (checksBox == null)
			{
				return;
			}
			Clear(checksBox);
			if (problems.Count == 0)
			{
				WordsUi.Note(checksBox, StudioText.Get("adventure.checks.none")).name = "No problems";
				return;
			}
			foreach (AdventureRules.Problem problem in problems)
			{
				HorizontalLayoutGroup row = Ui.Row(checksBox, 8f, null, problem.serious ? "Error" : "Warning");
				row.childAlignment = TextAnchor.UpperLeft;
				Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(problem.serious ? "error" : "slotStatus"));
				Ui.Size(mark, 18f, 18f);
				string where = problem.file.StartsWith(AdventureRules.AssignerFile(""), StringComparison.Ordinal) ? StudioText.Get("adventure.checks.in_assigner", ("text", problem.text)) : StudioText.Get("adventure.checks.in_entry", ("text", problem.text));
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(where), WordsUi.TextSize, false, "text");
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			}
		}

		/// <summary>Plays the adventure headless for AdventureRuns.Seeds seeds now (the content read with its unsaved files), the results kept and shown.</summary>
		public List<HeadlessRun> PlayNow()
		{
			StudioContent content = StudioContent.Load(ModsRoot, draft.Edits());
			Runs = Enumerable.Range(1, AdventureRuns.Seeds).Select(seed => AdventureRuns.Play(content, draft.Id, seed)).ToList();
			FillRuns();
			StudioEvents.Raise("adventure.played", ("adventure", draft.Id));
			return Runs;
		}

		/// <summary>Plays the adventure headless seed by seed, one a frame, the button greyed while it plays.</summary>
		public IEnumerator PlayHeadless()
		{
			if (Playing)
			{
				yield break;
			}
			Playing = true;
			Runs = new List<HeadlessRun>();
			FillSide();
			yield return null;
			StudioContent content = StudioContent.Load(ModsRoot, draft.Edits());
			for (int seed = 1; seed <= AdventureRuns.Seeds; seed++)
			{
				yield return null;
				Runs.Add(AdventureRuns.Play(content, draft.Id, seed));
				FillRuns();
			}
			Playing = false;
			FillSide();
			StudioEvents.Raise("adventure.played", ("adventure", draft.Id));
		}

		private void FillRuns()
		{
			if (playBox == null)
			{
				return;
			}
			Clear(playBox);
			if (Playing && Runs.Count < AdventureRuns.Seeds)
			{
				WordsUi.Note(playBox, StudioText.Get("adventure.play.playing", ("seed", Runs.Count + 1)));
			}
			foreach (HeadlessRun run in Runs)
			{
				bool bad = run.crash != null || run.end == "Stall";
				Ui.Text(playBox, StudioText.Sentence(AdventureWords.Run(run)), WordsUi.TextSize, false, bad ? "error" : "text").name = "Run " + run.seed;
				if (run.errors.Count > 0)
				{
					WordsUi.Note(playBox, StudioText.Plural("adventure.play.errors", run.errors.Count, ("first", run.errors[0])));
				}
			}
		}

		/// <summary>An adventure's name as players see it: its brief's title as the mod has it, else the game's text, else its id.</summary>
		public string NameShown()
		{
			return draft.Text(draft.NameKey, WritingLanguage.Current) ?? draft.Text(draft.NameKey, TextLanguages.English) ?? GameText(draft.NameKey) ?? draft.Id;
		}

		/// <summary>A text of the game's (or a mod's) content, or null.</summary>
		public string GameText(string key)
		{
			return Catalogue?.Text(key);
		}

		private static double? ReadNumber(string text)
		{
			return double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : (double?)null;
		}

		private string Relative(string path)
		{
			string root = Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}

		private static string KeyOf(string modRoot, string id)
		{
			return Path.GetFullPath(modRoot) + "|" + id;
		}

		private static void Clear(RectTransform parent)
		{
			for (int i = parent.childCount - 1; i >= 0; i--)
			{
				GameObject child = parent.GetChild(i).gameObject;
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

		/// <summary>Ctrl+Z undoes, Ctrl+Shift+Z or Ctrl+Y redoes, while nothing is typed into and no dialog is open; whether it used the event.</summary>
		public bool Key(Event pressed)
		{
			if (pressed == null || pressed.type != EventType.KeyDown || !(pressed.control || pressed.command) || (pressed.keyCode != KeyCode.Z && pressed.keyCode != KeyCode.Y))
			{
				return false;
			}
			if (!Application.isPlaying || app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys)
			{
				return false;
			}
			GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField typing = focused != null ? focused.GetComponent<TMP_InputField>() : null;
			if (typing != null && typing.isFocused)
			{
				return false;
			}
			if (pressed.keyCode == KeyCode.Y || pressed.shift)
			{
				Redo();
			}
			else
			{
				Undo();
			}
			return true;
		}
	}

	/// <summary>Hands its adventure screen the key events (Undo and Redo).</summary>
	public sealed class AdventureKeys : MonoBehaviour
	{
		/// <summary>The screen it hands them to.</summary>
		public AdventureScreen Screen;

		private void OnGUI()
		{
			if (Screen != null && Screen.Key(Event.current))
			{
				Event.current.Use();
			}
		}
	}
}
