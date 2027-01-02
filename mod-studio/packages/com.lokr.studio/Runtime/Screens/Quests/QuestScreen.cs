using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Metagame;
using Lokr.Studio.Adventures;
using Lokr.Studio.Quests;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The quest screen: one quest of a mod (its own, or one of the game's changed by patch), in a modder's words, in sections: On the map (its marker, its node's icon, when it shows, its fights, tags, whether it can be entered again, uses a day, lets the party leave its fight, how many per game and adventure, whether its marker changes only by steps), Dialogs (a graph of lines and replies, each line's speaker, picture, text and map text, each reply's kind, what it needs or costs, its rewards, the fight it starts, the recruits it lists, where it jumps and the counters it changes), Rewards (its reward lists in words, amounts as numbers or the game's tiers), What happens (the steps of each moment: reached, after a won fight, after leaving the fight, after a lost fight) and Advanced (its JSON as the game reads it); beside them the game's checks (QuestRules and the game's builder, QuestChecks), Play it headless (three seeds by the game's run code, QuestRuns) and Try in game (a new run, the party on a node, the quest's cinematics played there, over the link). Every change one step of Undo (Ctrl+Z, Ctrl+Y); Save writes it as the game reads it (QuestDraft). Unsaved changes are kept while the program runs, so leaving and coming back finds them.</summary>
	public sealed partial class QuestScreen : StudioPage, IModPage
	{
		/// <summary>The sections, in order.</summary>
		public static readonly string[] Sections = { "map", "dialogs", "rewards", "steps", "advanced" };

		/// <summary>The width of the side column (checks, play, try), in canvas units.</summary>
		public const float SideWidth = 430f;

		/// <summary>How long after a change the checks run again, in seconds.</summary>
		public const float CheckAfter = 0.4f;

		private static readonly Dictionary<string, QuestDraft> kept = new Dictionary<string, QuestDraft>(StringComparer.Ordinal);

		private static readonly Dictionary<QuestDraft, QuestLiveSource> live = new Dictionary<QuestDraft, QuestLiveSource>();

		private readonly QuestDraft draft;

		private StudioApp app;

		private RectTransform body;

		private RectTransform side;

		private RectTransform checksBox;

		private RectTransform playBox;

		private RectTransform tryBox;

		private TextMeshProUGUI status;

		private TextMeshProUGUI title;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private ThemedButton saveButton;

		private readonly Dictionary<string, ThemedButton> sectionButtons = new Dictionary<string, ThemedButton>(StringComparer.Ordinal);

		private string section = "map";

		private string said;

		private bool built;

		private bool checksDue;

		private float changedAt;

		private AdventureTry tryer;

		/// <summary>The screen of a quest being changed (kept while the program runs).</summary>
		public QuestScreen(QuestDraft draft)
		{
			this.draft = draft;
			kept[KeyOf(draft.ModRoot, draft.Id, draft.ChangesGame)] = draft;
		}

		/// <summary>The quest changed here.</summary>
		public QuestDraft Draft => draft;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>What the bar says: the quest's name.</summary>
		public override string Title => StudioText.Get("quest.title", ("quest", NameShown()));

		/// <summary>The section shown.</summary>
		public string Section => section;

		/// <summary>What the screen said last about a change, or null.</summary>
		public string Said => said;

		/// <summary>What the game's checks found last.</summary>
		public QuestChecking Checking { get; private set; }

		/// <summary>The headless runs played last (none before Play it headless).</summary>
		public List<HeadlessRun> Runs { get; private set; } = new List<HeadlessRun>();

		/// <summary>Whether Play it headless is playing.</summary>
		public bool Playing { get; private set; }

		/// <summary>The adventure Play it headless and Try in game play the quest in (the first offering it, else the forest).</summary>
		public string Adventure { get; set; }

		/// <summary>The node Try in game puts the party on before playing the quest there (null: where the run starts).</summary>
		public string TryNode { get; set; }

		/// <summary>What Try in game said last, or null.</summary>
		public string Tried { get; private set; }

		/// <summary>The draft kept for one of a mod's quests (changed and not saved, or open before), or null.</summary>
		public static QuestDraft Kept(string modRoot, string id, bool changesGame)
		{
			return kept.TryGetValue(KeyOf(modRoot, id, changesGame), out QuestDraft draft) ? draft : null;
		}

		/// <summary>The drafts kept for a mod's quests.</summary>
		public static IEnumerable<QuestDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
			QuestStepPreview.Forget();
			QuestStepNames.Forget();
			foreach (QuestLiveSource source in live.Values)
			{
				LiveSources.Remove(source);
			}
			live.Clear();
		}

		/// <summary>Opens one of a mod's quests (changesGame: one of the game's, as the mod changes it): its kept draft, else read from its file; a file that can't be read is said on the bar instead.</summary>
		public static QuestScreen Open(StudioApp app, string modRoot, string id, bool changesGame)
		{
			QuestDraft draft = Kept(modRoot, id, changesGame);
			if (draft == null)
			{
				try
				{
					draft = QuestDraft.Open(modRoot, id, changesGame);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("quest.open_failed", ("quest", id), ("why", exception.Message)), true);
					return null;
				}
			}
			QuestScreen screen = new QuestScreen(draft);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Lays out the top row (back, the quest's name and file, Undo, Redo, Save), what happened last, the sections' tabs and the section shown, and the side (checks, Play it headless, Try in game).</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			draft.Changed -= AfterChange;
			draft.Changed += AfterChange;
			WatchInGame();
			if (Adventure == null)
			{
				StudioContent content = Content;
				Adventure = content != null ? QuestRuns.AdventureOf(content, draft.Id) : QuestRuns.DefaultAdventure;
			}
			VerticalLayoutGroup root = Ui.Column(page, 10f, null, "Quest screen");
			Ui.Stretch((RectTransform)root.transform);
			root.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(root.transform, 12f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, StudioText.Get("quest.back"), Back, ButtonKind.Plain, 120f, 44f)).name = "Back to Adventures";
			VerticalLayoutGroup words = Ui.Column(top.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			title = Ui.Text(words.transform, NameShown(), 30f, true, "onBackground");
			title.name = "Quest name";
			title.richText = false;
			TextLines.Cap(title, 1);
			TextMeshProUGUI file = Ui.Text(words.transform, draft.ChangesGame ? StudioText.Get("quest.file_game", ("file", Relative(draft.FilePath))) : StudioText.Get("quest.file_own", ("file", Relative(draft.FilePath))), Ui.BodySize - 2f, false, "onBackgroundMuted");
			file.name = "Quest file";
			file.richText = false;
			TextLines.Cap(file, 1);
			undoButton = WorkbenchUi.Small(top.transform, StudioText.Get("quest.undo"), Undo, ButtonKind.Plain, 80f, 44f);
			undoButton.name = "Undo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("quest.why.no_undo")));
			redoButton = WorkbenchUi.Small(top.transform, StudioText.Get("quest.redo"), Redo, ButtonKind.Plain, 80f, 44f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("quest.why.no_redo")));
			saveButton = UiAnchors.Register("quest.save", WorkbenchUi.Small(top.transform, StudioText.Get("quest.save"), () => Save(), ButtonKind.Primary, 120f, 44f));
			saveButton.name = "Save";
			Ui.WhyDisabled(saveButton, () => StudioText.Sentence(StudioText.Get("common.nothing_to_save")));
			status = Ui.Text(root.transform, "", Ui.BodySize - 2f, true, "onBackground");
			status.name = "Quest status";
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
			list.name = "Quest section";
			Ui.Size(list, flexibleWidth: 1f, flexibleHeight: 1f);
			body = column;
			ScrollRect sideList = Ui.List(main.transform, out RectTransform sideColumn, 12f);
			sideList.name = "Quest side";
			Ui.Size(sideList, SideWidth, flexibleHeight: 1f).minWidth = SideWidth;
			side = sideColumn;
			linked = app?.Link != null && app.Link.Connected;
			FillBody();
			FillSide();
			RefreshTop();
			root.gameObject.AddComponent<QuestKeys>().Screen = this;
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
				ThemedButton button = WorkbenchUi.Small(tabs.transform, SectionName(shown), () => ShowSection(picked), shown == section ? ButtonKind.Primary : ButtonKind.Plain, 130f, 42f);
				button.name = "Section " + shown;
				sectionButtons[shown] = button;
				switch (shown)
				{
					case "map":
						UiAnchors.Register("quest.section.map", button);
						break;
					case "dialogs":
						UiAnchors.Register("quest.section.dialogs", button);
						break;
					case "rewards":
						UiAnchors.Register("quest.section.rewards", button);
						break;
					case "steps":
						UiAnchors.Register("quest.section.steps", button);
						break;
					default:
						UiAnchors.Register("quest.section.advanced", button);
						break;
				}
			}
		}

		/// <summary>A section's name in words.</summary>
		public static string SectionName(string shown)
		{
			switch (shown)
			{
				case "map": return StudioText.Get("quest.section.map");
				case "dialogs": return StudioText.Get("quest.section.dialogs");
				case "rewards": return StudioText.Get("quest.section.rewards");
				case "steps": return StudioText.Get("quest.section.steps");
				default: return StudioText.Get("quest.section.advanced");
			}
		}

		/// <summary>Shows a section (Sections).</summary>
		public void ShowSection(string shown)
		{
			if (!Sections.Contains(shown))
			{
				return;
			}
			section = shown;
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
			StudioEvents.Raise("quest.section_shown", ("section", shown));
		}

		/// <summary>Lays the section shown out again.</summary>
		public void FillBody()
		{
			if (body == null)
			{
				return;
			}
			Clear(body);
			stepNames = null;
			triedLines.Clear();
			tryButtons.Clear();
			switch (section)
			{
				case "map":
					MapSection();
					break;
				case "dialogs":
					DialogsSection();
					break;
				case "rewards":
					RewardsSection();
					break;
				case "steps":
					StepsSection();
					break;
				default:
					AdvancedSection();
					break;
			}
		}

		/// <summary>Lays the side out again: the checks, Play it headless, Try in game.</summary>
		public void FillSide()
		{
			if (side == null)
			{
				return;
			}
			Clear(side);
			VerticalLayoutGroup card = WordsUi.Card(side, "Checks");
			UiAnchors.Register("quest.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("quest.side.checks"));
			WordsUi.Note(card.transform, StudioText.Get("quest.side.checks_note"));
			checksBox = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			CheckNow();
			VerticalLayoutGroup play = WordsUi.Card(side, "Play it headless");
			UiAnchors.Register("quest.play_card", play);
			WordsUi.Heading(play.transform, StudioText.Get("quest.side.play"));
			WordsUi.Note(play.transform, StudioText.Get("quest.side.play_note", ("seeds", QuestRuns.Seeds), ("adventure", Adventure)));
			FlowLayout adventures = WordsUi.Chips(play.transform, "Adventures");
			foreach (string adventure in AdventureChoices())
			{
				string picked = adventure;
				WordsUi.Choice(adventures.transform, adventure, Adventure == adventure, () =>
				{
					Adventure = picked;
					FillSide();
					FillBody();
				}).name = "Adventure " + adventure;
			}
			ThemedButton playButton = UiAnchors.Register("quest.play", WorkbenchUi.Small(Buttons(play.transform, "Play buttons"), StudioText.Get("quest.side.play_button"), () =>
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
			TryCard();
		}

		/// <summary>The adventures offered to play the quest in and name its map steps' places: the mod's own (the one picked first), then the game's four.</summary>
		private IEnumerable<string> AdventureChoices()
		{
			List<string> shown = AdventureFiles.Of(draft.ModRoot).Where(a => !a.ChangesGame).Select(a => a.Id).Distinct().ToList();
			shown.AddRange(new[] { QuestRuns.DefaultAdventure, "mountain", "wasteland", "silveroak" }.Where(a => !shown.Contains(a)));
			if (Adventure != null && !shown.Contains(Adventure))
			{
				shown.Insert(0, Adventure);
			}
			return shown;
		}

		/// <summary>Runs the game's checks on the quest as it is now (QuestChecks, the content the program has read, the draft's JSON) and shows what they found.</summary>
		public QuestChecking CheckNow()
		{
			checksDue = false;
			Checking = QuestChecks.Check(ContentWithFights(), draft);
			FillChecks();
			return Checking;
		}

		private void FillChecks()
		{
			if (checksBox == null || Checking == null)
			{
				return;
			}
			Clear(checksBox);
			if (Checking.Build != null)
			{
				Line(checksBox, true, StudioText.Get("quest.checks.build", ("why", Checking.Build))).name = "Build problem";
			}
			foreach (QuestRules.Problem problem in Checking.Problems)
			{
				Line(checksBox, problem.serious, CheckWords(problem)).name = problem.serious ? "Error " + problem.rule : "Warning " + problem.rule;
			}
			if (Checking.Build == null && Checking.Problems.Count == 0)
			{
				WordsUi.Note(checksBox, StudioText.Get("quest.checks.none")).name = "No problems";
			}
		}

		/// <summary>A problem the rules found, in the screen's words: the game's words after where it is.</summary>
		public static string CheckWords(QuestRules.Problem problem)
		{
			return string.IsNullOrEmpty(problem.where) ? StudioText.Get("quest.checks.line", ("text", problem.text)) : StudioText.Get("quest.checks.line_at", ("where", problem.where), ("text", problem.text));
		}

		private RectTransform Line(Transform parent, bool error, string text)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Line");
			row.childAlignment = TextAnchor.UpperLeft;
			Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(error ? "error" : "slotStatus"));
			Ui.Size(mark, 18f, 18f);
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(text), WordsUi.NoteSize, false, "text");
			words.richText = false;
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			return (RectTransform)row.transform;
		}

		/// <summary>Plays the quest headless for QuestRuns.Seeds seeds now (the content read with its unsaved file), the results kept and shown.</summary>
		public List<HeadlessRun> PlayNow()
		{
			StudioContent content = StudioContent.Load(ModsRoot, EditsWithFights());
			Runs = Enumerable.Range(1, QuestRuns.Seeds).Select(seed => QuestRuns.Play(content, draft.Id, Adventure, seed)).ToList();
			FillRuns();
			StudioEvents.Raise("quest.played", ("quest", draft.Id));
			return Runs;
		}

		/// <summary>Plays the quest headless seed by seed, one a frame, the button greyed while it plays.</summary>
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
			StudioContent content = StudioContent.Load(ModsRoot, EditsWithFights());
			for (int seed = 1; seed <= QuestRuns.Seeds; seed++)
			{
				yield return null;
				Runs.Add(QuestRuns.Play(content, draft.Id, Adventure, seed));
				FillRuns();
			}
			Playing = false;
			FillSide();
			StudioEvents.Raise("quest.played", ("quest", draft.Id));
		}

		private void FillRuns()
		{
			if (playBox == null)
			{
				return;
			}
			Clear(playBox);
			if (Playing && Runs.Count < QuestRuns.Seeds)
			{
				WordsUi.Note(playBox, StudioText.Get("quest.play.playing", ("seed", Runs.Count + 1)));
			}
			foreach (HeadlessRun run in Runs)
			{
				TextMeshProUGUI line = Ui.Text(playBox, StudioText.Sentence(QuestRuns.Words(run)), WordsUi.TextSize, false, QuestRuns.PlayedThrough(run) ? "text" : "error");
				line.name = "Run " + run.seed;
				line.richText = false;
				if (run.errors.Count > 0)
				{
					WordsUi.Note(playBox, StudioText.Plural("adventure.play.errors", run.errors.Count, ("first", run.errors[0])));
				}
			}
		}

		private void TryCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Try in game");
			UiAnchors.Register("quest.try_card", card);
			WordsUi.Heading(card.transform, StudioText.Get("quest.side.try"));
			WordsUi.Note(card.transform, StudioText.Get("quest.side.try_note", ("adventure", Adventure)));
			FlowLayout nodes = WordsUi.Chips(card.transform, "Try nodes");
			WordsUi.Choice(nodes.transform, StudioText.Get("quest.try.at_start"), TryNode == null, () =>
			{
				TryNode = null;
				FillSide();
			}).name = "At the start";
			TMP_InputField node = Ui.TextField(card.transform, StudioText.Get("quest.try.node_hint"), TryNode ?? "", null);
			node.name = "Try node";
			node.onEndEdit.AddListener(text =>
			{
				TryNode = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
			});
			ThemedButton go = UiAnchors.Register("quest.try", WorkbenchUi.Small(Buttons(card.transform, "Try buttons"), StudioText.Get("quest.try.button"), () => TryInGame(), ButtonKind.Go, 200f, 42f));
			go.name = "Try it in the game";
			go.interactable = TryWhyNot() == null;
			Ui.WhyDisabled(go, () => StudioText.Sentence(TryWhyNot() ?? ""));
			tryBox = (RectTransform)Ui.Column(card.transform, 4f, null, "Try lines").transform;
			if (Tried != null)
			{
				Ui.Text(tryBox, Tried, WordsUi.TextSize, false, "text").name = "Tried";
			}
		}

		/// <summary>Why Try in game can't run now, in words, or null: no game linked, an older game that doesn't know adventures, a try going on, or a quest with no onReach (nothing to play).</summary>
		public string TryWhyNot()
		{
			GameLink link = app?.Link;
			if (link == null || !link.Connected)
			{
				return StudioText.Get("atlas.try.no_game");
			}
			if (!link.KnowsAdventures)
			{
				return GameLink.OldGameWhy;
			}
			if (tryer != null && tryer.Busy)
			{
				return StudioText.Get("atlas.try.why.busy");
			}
			return draft.Steps("onReach").Count == 0 && !draft.HasMoment("onReach") ? StudioText.Get("quest.try.why.no_reach") : null;
		}

		/// <summary>Tries the quest in the running game: its unsaved file sent, a new run of the adventure, the party put on the node asked for, then the quest's cinematics played there (AdventureTry.PlayQuest); whether it was asked.</summary>
		public bool TryInGame()
		{
			if (TryWhyNot() != null)
			{
				return false;
			}
			GoLive();
			tryer.PlayQuest(Adventure, TryNode, draft.Id, null);
			StudioEvents.Raise("quest.try", ("quest", draft.Id));
			return true;
		}

		private void WatchInGame()
		{
			if (!live.ContainsKey(draft))
			{
				live[draft] = new QuestLiveSource(draft);
			}
			LiveSources.Add(live[draft]);
			tryer = AdventureTry.Of(app, draft.ModRoot);
			tryer.Said -= TrySaid;
			tryer.Said += TrySaid;
		}

		private void TrySaid(string text, bool problem)
		{
			if (app != null && app.Page != this)
			{
				return;
			}
			Tried = text;
			if (tryBox != null)
			{
				Clear(tryBox);
				Ui.Text(tryBox, text, WordsUi.TextSize, false, problem ? "error" : "text").name = "Tried";
			}
		}

		private void GoLive()
		{
			if (live.TryGetValue(draft, out QuestLiveSource source))
			{
				LiveSources.Change(source);
			}
		}

		/// <summary>Goes back one change and says so.</summary>
		public void Undo()
		{
			if (draft.Undo())
			{
				Say(StudioText.Get("quest.said.undone"));
				FillBody();
			}
		}

		/// <summary>Does the last change undone again and says so.</summary>
		public void Redo()
		{
			if (draft.Redo())
			{
				Say(StudioText.Get("quest.said.redone"));
				FillBody();
			}
		}

		/// <summary>Saves the quest into the mod (QuestDraft.Save), reads the program's content again for what it wrote and says so, or why it couldn't; null when saved, else why not.</summary>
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
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				string why = ModChange.Said(failed, draft.ModRoot);
				Say(StudioText.Get("quest.said.not_saved", ("why", why)), true);
				return why;
			}
			Content?.Reload(written);
			QuestChecks.Forget();
			if (live.TryGetValue(draft, out QuestLiveSource source))
			{
				LiveSources.Save(source, written);
			}
			Say(StudioText.Get("quest.said.saved", ("file", Relative(draft.FilePath))));
			if (title != null)
			{
				title.text = NameShown();
			}
			CheckNow();
			return null;
		}

		/// <summary>Back to the mod's Adventures page (unsaved changes kept, the card saying so).</summary>
		public void Back()
		{
			PictureTextures.Forget();
			QuestStepPreview.Forget();
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new AdventuresPage(mod));
			}
		}

		/// <summary>The mod's page, scrolled to its C# (where a quest's C# steps and hooks are written).</summary>
		public void OpenCSharp()
		{
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new ModPage(mod) { ShowScripts = true });
			}
		}

		/// <summary>The mods folder.</summary>
		public string ModsRoot => Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar));

		/// <summary>The mods folder's content the checks read (the program's, shared with its other screens).</summary>
		public StudioContent Content => WorkbenchSession.ContentOf(ModsRoot, null);

		/// <summary>The quest's name as players see it: its first dialog's first line's speaker (the quest book's heading) in the language written in, else in English, else its id.</summary>
		public string NameShown()
		{
			return NameOf(draft);
		}

		/// <summary>A quest's name as players see it (NameShown).</summary>
		public static string NameOf(QuestDraft draft)
		{
			foreach (string key in draft.DialogKeys)
			{
				if (draft.Nodes(key) != null && draft.Nodes(key).Count > 0)
				{
					NodePlace first = new NodePlace(key, 0);
					string name = draft.Line(first, "narrator", WritingLanguage.Current) ?? draft.Line(first, "narrator", TextLanguages.English);
					if (!string.IsNullOrWhiteSpace(name))
					{
						return name.Trim();
					}
				}
			}
			return draft.Id;
		}

		/// <summary>Runs the checks a moment after the last change and follows the game's link (the screen's keys follower calls it each frame).</summary>
		public void Tick()
		{
			if (checksDue && Time.realtimeSinceStartup - changedAt >= CheckAfter)
			{
				CheckNow();
			}
			FollowLink();
		}

		private void AfterChange()
		{
			if (!built)
			{
				return;
			}
			if (body == null || app != null && app.Page != this)
			{
				draft.Changed -= AfterChange;
				built = false;
				return;
			}
			RefreshTop();
			checksDue = true;
			changedAt = Time.realtimeSinceStartup;
			if (!Application.isPlaying)
			{
				CheckNow();
			}
			GoLive();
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
				string state = draft.IsNew ? StudioText.Get("quest.status.new") : draft.Unsaved ? StudioText.Get("quest.status.unsaved") : StudioText.Get("quest.status.saved");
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

		private static Transform Buttons(Transform parent, string name)
		{
			FlowLayout buttons = WordsUi.Chips(parent, name);
			return buttons.transform;
		}

		private string Relative(string path)
		{
			string root = Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}

		private static string KeyOf(string modRoot, string id, bool changesGame)
		{
			return Path.GetFullPath(modRoot) + "|" + id + (changesGame ? "|game" : "");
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

	/// <summary>Hands its quest screen the key events (Undo and Redo), runs its checks a moment after a change, and lets the map's still go once no quest screen is shown.</summary>
	public sealed class QuestKeys : MonoBehaviour
	{
		/// <summary>The screen it hands them to.</summary>
		public QuestScreen Screen;

		private void OnGUI()
		{
			if (Screen != null && Screen.Key(Event.current))
			{
				Event.current.Use();
			}
		}

		private void Update()
		{
			Screen?.Tick();
		}

		private static int alive;

		private void Awake()
		{
			alive++;
		}

		private void OnDestroy()
		{
			alive = Math.Max(0, alive - 1);
			if (alive == 0)
			{
				QuestStepPreview.Forget();
			}
		}
	}
}
