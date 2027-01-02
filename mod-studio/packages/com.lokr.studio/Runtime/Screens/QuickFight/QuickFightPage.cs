using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Sounds;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A quick fight inside the program (milestone 4, "Play it"): the character (at its level, with its picks) and its allies against chosen enemies on a small board, played with the game's own rules (QuickFight) and shown on the stage turn by turn (QuickFightPlayer). Across the top Back, what is fought, Change the fight (QuickFightSetupDialog), Tools (the testing tools' card in place of the turn order list: QuickFightToolsPanel, each tool said in What happened), the seed, Restart (the same seed) and New seed; under it a status line (with Report a bug beside it when the fight couldn't be started or the game's rules failed in it: StudioBugReport, the failure in its What happened); over the stage the turn order as the game's initiative bar (QuickFightTurnBar: portraits, the round's end, hovering for a unit's health, armor, statuses and cooldowns, a click for Its turn now, Play up to it and whether the AI plays it, any unit, an enemy too, played by hand) with the fight box's own sound and zoom beside it; the stage in the middle with the ability cards of the unit played by hand under it on its turn (a card picks the ability and tints its reach; a click on a unit uses it, on an empty hex walks there, and on a hex aims an ability aimed at hexes; hovering shows its area and target), End turn, then the speed controls (pause, one turn, faster) and "The AI plays my side"; on the right the units in turn order with their health, armor and statuses, and "What happened" for every beat, the summary at the end with a banner on the stage. Coming back after editing the character or an ability (or while it shows) applies the change to the fight in place (its units keep their damage and place), or restarts it with the same seed when it can't, saying why.</summary>
	public sealed partial class QuickFightPage : StudioPage
	{
		/// <summary>The right column's width.</summary>
		public const float SideWidth = 440f;

		/// <summary>The status line's height, kept whatever it says (an empty line or a squeezed window never takes its row away).</summary>
		public const float StatusHeight = 34f;

		/// <summary>The speeds offered.</summary>
		public static readonly float[] Speeds = { 1f, 2f, 4f };

		private static float speed = 1f;

		private readonly QuickFightSession session;

		private readonly Action back;

		private readonly List<FeedEntry> feed = new List<FeedEntry>();

		private StudioApp app;

		private RectTransform root;

		private TextMeshProUGUI title;

		private TextMeshProUGUI seedLabel;

		private TextMeshProUGUI status;

		private Image statusChip;

		private HorizontalLayoutGroup statusInside;

		private Image statusIcon;

		private ThemedButton report;

		private string broken;

		private RawImage picture;

		private RectTransform banner;

		private RectTransform cards;

		private QuickFightActionBar actionBar;

		private readonly Dictionary<string, FightPreview> previews = new Dictionary<string, FightPreview>();

		private PreviewWork previewing;

		private FightPreview shownPreview;

		private (float hit, float dodge)? shownChance;

		private RectTransform chips;

		private WalkPath shownPath;

		private List<StudioMod> modsForIcons;

		private RectTransform controls;

		private RectTransform unitsBox;

		private RectTransform summaryBox;

		private RectTransform feedBox;

		private RectTransform sideColumn;

		private ScrollRect feedScroll;

		private RectTransform badges;

		private QuickFightPlayer player;

		private QuickFightNames names;

		private QuickFightTurnBar turnBar;

		private QuickFightToolsPanel tools;

		private LayoutElement happenedSize;

		private int shownRefreshes = -1;

		private int shownRewinds = -1;

		private bool pickingHex;

		private int endArmedAt = -1;

		private int typedUntil = -1;

		private string hexUnit;

		private bool hexAlly;

		private string hexName;

		private RectTransform viewControls;

		private string selected;

		private bool walking;

		private string said;

		private bool sayBad;

		private string hoverKey;

		private int shownStarts = -1;

		private bool endSaid;

		/// <summary>What the status said about the fight's last start (started again, and why), or null when it said nothing (a first open, or the page opened again on a fight kept).</summary>
		public string LastRestartNote { get; private set; }

		private int lastBeat;

		private Vector3 lastMouse;

		private string hoverNote;

		private string hoverHint;

		private string previewNote;

		private string note;

		private int scrolls;

		private int sideFrames;

		private string fullTitle;

		private RectTransform stageHolder;

		private AspectRatioFitter stageFitter;

		private string shortTitle;

		private RectTransform unitsList;

		private RectTransform summaryList;

		private TextMeshProUGUI summaryRounds;

		/// <summary>The end banner's least width, in canvas units.</summary>
		public const float BannerWidth = 600f;

		/// <summary>The end banner's least height, in canvas units.</summary>
		public const float BannerHeight = 176f;

		/// <summary>The least height Turn order's and How it went's lists are squeezed to before they scroll, in canvas units (about six lines).</summary>
		public const float ListLeast = 150f;

		/// <summary>The least height What happened keeps under them, in canvas units.</summary>
		public const float HappenedLeast = 200f;

		private Vector2 feedSizes;

		/// <summary>The frames What happened's height stays the same before it is taken as laid out.</summary>
		private const int StableFrames = 4;

		private string unsavedAbility;

		private Action left;

		/// <summary>The name of the ability given whose unsaved changes the fight plays (the ability screen's, its changes laid over the mod while the page shows), said in What happened as the fight first starts; null when it is as saved.</summary>
		public string UnsavedAbility => unsavedAbility;

		/// <summary>The quick fight of a session; back goes to whoever opened it.</summary>
		public QuickFightPage(QuickFightSession session, Action back)
		{
			this.session = session;
			this.back = back;
		}

		/// <summary>The session shown.</summary>
		public QuickFightSession Session => session;

		/// <summary>The player of the fight on the stage, or null outside Play mode.</summary>
		public QuickFightPlayer Player => player;

		/// <summary>The ability picked on the action bar, or null.</summary>
		public string Selected => selected;

		/// <summary>Whether Walk is picked on the action bar.</summary>
		public bool Walking => walking;

		/// <summary>The action bar under the stage, or null before the page is built.</summary>
		public QuickFightActionBar ActionBar => actionBar;

		/// <summary>The preview the stage shows now for the ability aimed (chips over the units it touches), or null.</summary>
		public FightPreview ShownPreview => shownPreview;

		/// <summary>The walk the stage draws now (its path), or null.</summary>
		public WalkPath ShownPath => shownPath;

		/// <summary>What the feed says, in order.</summary>
		public IReadOnlyList<FeedEntry> Feed => feed;

		/// <summary>What the status line says now.</summary>
		public string Status => status == null ? null : status.text;

		/// <summary>The page's laid-out root (menus open over it), or null before it is built.</summary>
		public RectTransform Root => root;

		/// <summary>The names of the fight's units, abilities and statuses.</summary>
		public QuickFightNames Names => names;

		/// <summary>The turn order bar over the stage, or null before the page is built.</summary>
		public QuickFightTurnBar TurnBar => turnBar;

		/// <summary>The testing tools' card in the side column (D4), or null before the page is built.</summary>
		public QuickFightToolsPanel Tools => tools;

		/// <summary>Whether a click on the stage picks the hex a unit is added on (Pick a hex in the tools).</summary>
		public bool PickingHex => pickingHex;

		/// <summary>The unit whose turn it is as the stage shows it (the one playing, or waiting for the player's order), or -1.</summary>
		public int TurnUnit => Waiting ? session.Fight.Turn.unit : player != null ? player.TurnUnit : -1;

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("quick_fight.title", ("name", session.PlayerName));

		/// <summary>A tutorial's card docks beside the quick fight at once (A4-27: floating, it sat over What happened until a later step docked it).</summary>
		public override bool DocksCard => true;

		/// <summary>Opens the quick fight for a workbench character (its kept fight, else a new one), Back coming back to the page shown now.</summary>
		public static QuickFightPage Open(StudioApp app, WorkbenchSession character, StageSetup stage = null)
		{
			StudioPage from = app.Page;
			QuickFightSession session = QuickFightSession.For(character);
			session.GivenAbility = null;
			session.FromStage(stage);
			QuickFightPage page = new QuickFightPage(session, () => app.Show(from));
			app.Show(page);
			return page;
		}

		/// <summary>Opens the quick fight for a unit of a mods folder with an ability being made given to it, Back coming back to the page shown now.</summary>
		public static QuickFightPage Open(StudioApp app, string modsRoot, string unit, string ability)
		{
			StudioPage from = app.Page;
			QuickFightPage page = new QuickFightPage(QuickFightSession.For(modsRoot, unit, ability), () => app.Show(from));
			app.Show(page);
			return page;
		}

		/// <summary>Opens the quick fight for an ability of a mod (null: none) tried by a caster: the workbench character whose stand-in unit the caster is (its fight kept, the ability given to it at the caster's level), else the caster as the ability screen found it (shown, a game or mod unit); back goes back (the ability screen, opened again); unsaved names the ability when the fight plays its unsaved changes (What happened says so); left is called when the page is left for another page than the one back shows.</summary>
		public static QuickFightPage OpenForAbility(StudioApp app, string modRoot, string caster, string shown, string ability, Action back, StageSetup stage = null, string unsaved = null, Action left = null)
		{
			string modsRoot = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(modRoot).TrimEnd(System.IO.Path.DirectorySeparatorChar));
			WorkbenchSession character = WorkbenchPreview.IsPreview(caster) ? CharacterOf(modRoot, caster) : null;
			QuickFightSession session;
			if (character != null)
			{
				session = QuickFightSession.For(character);
				session.Level = Math.Max(1, Enumerable.Range(0, FightLoadouts.MostLevel).FirstOrDefault(l => WorkbenchPreview.UnitId(l) == caster) + 1);
				session.GivenAbility = ability;
			}
			else
			{
				session = QuickFightSession.For(modsRoot, string.IsNullOrEmpty(shown) ? caster : shown, ability);
			}
			session.FromStage(stage);
			QuickFightPage page = new QuickFightPage(session, back) { unsavedAbility = unsaved, left = left };
			app.Show(page);
			return page;
		}

		/// <summary>The page's pieces went: when another page shows now (Back's, or any other), the opener is told (left; it tells Back's own page from another).</summary>
		private void PiecesGone()
		{
			StopComic();
			if (app != null && app.Page != this)
			{
				left?.Invoke();
			}
		}

		/// <summary>The workbench character of a mod whose stand-in unit (WorkbenchPreview) an id is: the quick fight's last one when it is, else the first open in the mod at that level.</summary>
		private static WorkbenchSession CharacterOf(string modRoot, string preview)
		{
			WorkbenchSession last = QuickFightSession.Last?.Character;
			if (last != null && last.CastUnit == preview && LiveChanges.Key(last.ModRoot) == LiveChanges.Key(modRoot))
			{
				return last;
			}
			return LiveSources.Of(modRoot).OfType<WorkbenchSession>().FirstOrDefault(s => s.CastUnit == preview);
		}

		/// <summary>Lays the page out, reading the content and starting the fight the first time (again when something changed since).</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			broken = null;
			try
			{
				session.Ready();
				if (session.Fight == null)
				{
					session.Start(QuickFightRestarts.First);
				}
				else if (session.Stale)
				{
					session.ApplyChanges();
				}
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_QUICKFIGHT the fight couldn't be started: " + exception);
				said = StudioText.Get("quick_fight.status.broken", ("why", exception.Message));
				sayBad = true;
				broken = said + "\n" + exception.GetType().Name;
			}
			names = new QuickFightNames(session.Content, OwnName);
			root = Ui.Stretch(Ui.Node("Quick fight", page), 24f - StudioApp.PageMargin, -10f, 24f - StudioApp.PageMargin, -18f);
			root.gameObject.AddComponent<QuickFightHook>().Gone = PiecesGone;
			VerticalLayoutGroup column = root.gameObject.AddComponent<VerticalLayoutGroup>();
			column.spacing = 8f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			BuildTop();
			HorizontalLayoutGroup line = Ui.Row(root, 12f, Ui.Pad(4, 0, 0, 0), "Status");
			Ui.Size(line, height: StatusHeight).minHeight = StatusHeight;
			statusChip = Ui.Image(line.transform, "card", null, "Status chip");
			Ui.Size(statusChip, height: 34f, flexibleWidth: 0f);
			statusInside = statusChip.gameObject.AddComponent<HorizontalLayoutGroup>();
			statusInside.spacing = 8f;
			statusInside.childControlWidth = true;
			statusInside.childControlHeight = true;
			statusInside.childForceExpandWidth = false;
			statusInside.childForceExpandHeight = false;
			statusInside.childAlignment = TextAnchor.MiddleLeft;
			statusIcon = Ui.Image(statusChip.transform, "icon_cross", null, "Status icon");
			statusIcon.raycastTarget = false;
			Ui.Size(statusIcon, 20f, 20f);
			status = Ui.Text(statusChip.transform, "", WorkbenchUi.NoteSize, false, "onBackground", TextAlignmentOptions.MidlineLeft);
			status.enableWordWrapping = false;
			status.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(status, flexibleWidth: 1f).minWidth = 0f;
			report = WorkbenchUi.Small(line.transform, StudioText.Get("report.button"), () => StudioBugReport.Open(app, ReportText()), ButtonKind.Plain, 120f, 32f);
			report.name = "Report a bug";
			report.gameObject.SetActive(false);
			ShowStatusAsProblem(false);
			HorizontalLayoutGroup middle = Ui.Row(root, 12f, null, "Middle");
			middle.childForceExpandHeight = true;
			middle.childForceExpandWidth = false;
			middle.childAlignment = TextAnchor.UpperLeft;
			Ui.Size(middle, flexibleHeight: 1f);
			BuildStage(middle.transform);
			BuildSide(middle.transform);
			StartPlayer();
			Refill();
		}

		private string OwnName(string unitId)
		{
			if (session.Character != null && session.Character.Is(unitId))
			{
				return WorkbenchPage.NameOf(session.Character);
			}
			return null;
		}

		private void BuildTop()
		{
			HorizontalLayoutGroup top = Ui.Row(root, 8f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			Ui.Size(top, height: 54f);
			ThemedButton leave = UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, "", () => back?.Invoke(), ButtonKind.Plain, 50f, 50f));
			leave.name = "Back";
			Image arrow = Ui.Image(leave.transform, "arrow_left", StudioTheme.Current.ColorOf("text"), "Arrow");
			arrow.raycastTarget = false;
			Ui.Stretch(arrow.rectTransform, 13f, 12f, 13f, 14f);
			title = Ui.Text(top.transform, "", 24f, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("quick_fight.change", WorkbenchUi.Small(top.transform, StudioText.Get("quick_fight.change"), ChangeFight, ButtonKind.Plain, 120f, 50f)).name = "Change";
			ThemedButton toolsButton = UiAnchors.Register("quick_fight.tools_button", WorkbenchUi.Small(top.transform, StudioText.Get("quick_fight.tools"), () => ToggleTools(), ButtonKind.Plain, 90f, 50f));
			toolsButton.name = "Tools";
			Ui.Tooltip(toolsButton.gameObject, () => StudioText.Get("quick_fight.tools_tip"));
			seedLabel = Ui.Text(top.transform, "", WorkbenchUi.RowSize, false, "onBackgroundMuted", TextAlignmentOptions.Center);
			seedLabel.enableWordWrapping = false;
			Ui.Size(seedLabel).minWidth = 90f;
			UiAnchors.Register("quick_fight.restart", WorkbenchUi.Small(top.transform, StudioText.Get("quick_fight.restart"), Restart, ButtonKind.Primary, 110f, 50f)).name = "Restart";
			WorkbenchUi.Small(top.transform, StudioText.Get("quick_fight.new_seed"), NewSeed, ButtonKind.Plain, 110f, 50f).name = "New seed";
		}

		private void BuildStage(Transform parent)
		{
			VerticalLayoutGroup left = WorkbenchUi.Panel(parent, Ui.Pad(14, 14, 12, 12), 8f, "Fight");
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f);
			HorizontalLayoutGroup over = Ui.Row(left.transform, 12f, null, "Over the stage");
			over.childAlignment = TextAnchor.MiddleLeft;
			over.childControlWidth = true;
			over.childControlHeight = true;
			over.childForceExpandWidth = false;
			over.childForceExpandHeight = false;
			Ui.Size(over, height: QuickFightTurnBar.Height).minHeight = QuickFightTurnBar.Height;
			turnBar = new QuickFightTurnBar(this, over.transform);
			VerticalLayoutGroup view = Ui.Column(over.transform, 6f, null, "View controls");
			view.childAlignment = TextAnchor.MiddleRight;
			view.childControlWidth = true;
			view.childControlHeight = true;
			view.childForceExpandWidth = false;
			view.childForceExpandHeight = false;
			viewControls = UiAnchors.Register("quick_fight.view", (RectTransform)view.transform);
			Ui.Size(view, flexibleWidth: 0f);
			RectTransform holder = UiAnchors.Register("quick_fight.stage", Ui.Node("Stage", left.transform));
			Ui.Size(holder, flexibleWidth: 1f, flexibleHeight: 1f);
			Image backdrop = Ui.Fill(holder, "shade", 0.08f, "Stage backdrop");
			Ui.Stretch(backdrop.rectTransform);
			picture = new GameObject("Stage picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(holder, false);
			Ui.Stretch(picture.rectTransform);
			AspectRatioFitter fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
			fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
			fitter.aspectRatio = (float)QuickFightStage.Width / QuickFightStage.Height;
			stageHolder = holder;
			stageFitter = fitter;
			picture.color = new Color(1f, 1f, 1f, 0f);
			picture.gameObject.AddComponent<StageClicks>().Clicked = Clicked;
			picture.gameObject.AddComponent<QuickFightZoom>().Zoomed = ZoomBy;
			badges = Ui.Stretch(Ui.Node("Badges", picture.transform));
			chips = Ui.Stretch(Ui.Node("Aim chips", picture.transform));
			balloons = Ui.Stretch(Ui.Node("Balloons", picture.transform));
			banner = Ui.Node("Banner", holder);
			banner.anchorMin = new Vector2(0.5f, 0f);
			banner.anchorMax = new Vector2(0.5f, 0f);
			banner.pivot = new Vector2(0.5f, 0f);
			banner.anchoredPosition = new Vector2(0f, 12f);
			banner.sizeDelta = new Vector2(BannerWidth, BannerHeight);
			banner.gameObject.SetActive(false);
			cards = UiAnchors.Register("quick_fight.cards", Ui.Column(left.transform, 6f, null, "Cards").GetComponent<RectTransform>());
			cards.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
			actionBar = new QuickFightActionBar(cards);
			FlowLayout flow = SentenceView.Flow(left.transform, "Controls");
			flow.wordGap = 8f;
			flow.lineGap = 6f;
			controls = UiAnchors.Register("quick_fight.controls", (RectTransform)flow.transform);
		}

		private void BuildSide(Transform parent)
		{
			VerticalLayoutGroup side = Ui.Column(parent, 10f, null, "Side");
			sideColumn = (RectTransform)side.transform;
			Ui.Size(side, SideWidth, flexibleWidth: 0f, flexibleHeight: 1f).minWidth = SideWidth;
			tools = new QuickFightToolsPanel(this, side.transform);
			unitsBox = (RectTransform)UiAnchors.Register("quick_fight.units", Ui.Card(side.transform, Ui.Pad(16, 10, 12, 12), 2f)).transform;
			unitsBox.name = "Units";
			WholeText.On(Ui.Text(unitsBox, StudioText.Get("quick_fight.units.title"), 22f, true, "text"));
			unitsList = SideList(unitsBox, 2f, ListLeast);
			summaryBox = (RectTransform)Ui.Card(side.transform, Ui.Pad(16, 10, 12, 12), 4f).transform;
			summaryBox.name = "Summary";
			WholeText.On(Ui.Text(summaryBox, StudioText.Get("quick_fight.summary.title"), 22f, true, "text"));
			summaryRounds = Ui.Text(summaryBox, "", 17f, false, "muted");
			WholeText.On(summaryRounds);
			summaryList = SideList(summaryBox, 6f, ListLeast);
			summaryBox.gameObject.SetActive(false);
			VerticalLayoutGroup happened = UiAnchors.Register("quick_fight.happened", Ui.Card(side.transform, Ui.Pad(16, 10, 12, 12), 6f));
			happened.name = "What happened";
			happenedSize = Ui.Size(happened, flexibleHeight: 1f);
			happenedSize.minHeight = HappenedLeast;
			happenedSize.preferredHeight = HappenedLeast * 2f;
			WholeText.On(Ui.Text(happened.transform, StudioText.Get("quick_fight.feed.title"), 22f, true, "text"));
			feedScroll = Ui.List(happened.transform, out feedBox, 8f);
			feedBox.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 14, 0, 6);
			Ui.Size(feedScroll, flexibleHeight: 1f, flexibleWidth: 1f);
		}

		/// <summary>A list in a side card that is as tall as its lines and scrolls once the column can't hold them (FitContent, down to least), its lines one under another at their own heights.</summary>
		private static RectTransform SideList(Transform card, float spacing, float least)
		{
			ScrollRect list = Ui.List(card, out RectTransform content, spacing);
			list.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 18, 0, 4);
			FitContent fit = list.gameObject.AddComponent<FitContent>();
			fit.content = content;
			fit.least = least;
			return content;
		}

		/// <summary>Lays the side column out again over the next frames (its lines wrap, and a wrapping text knows its height only once it has its width).</summary>
		private void RelayoutSide()
		{
			sideFrames = StableFrames;
		}

		private void StartPlayer()
		{
			lastMouse = Input.mousePosition;
			player = picture.gameObject.AddComponent<QuickFightPlayer>();
			player.Session = session;
			player.Names = names;
			player.Speed = speed;
			player.BeatStarted = BeatStarted;
			player.Changed = () => FillUnits(player.Now(), player.Playing?.actor ?? -1);
			player.BeatEnded = beat =>
			{
				lastBeat = beat.number;
				FillUnits(beat.units, beat.actor);
				if (QuickFightPlayer.AtOnce(beat))
				{
					SayTool(beat);
					FillCards();
				}
				tools?.Fill(true);
			};
			player.Stopped = Stopped;
			player.Ticked = Tick;
			player.Cued = Cued;
			player.Holding = () => Comic != null;
			if (!Application.isPlaying || session.Content == null)
			{
				player.enabled = false;
				if (shownStarts != session.Starts)
				{
					Restarted();
				}
				return;
			}
			try
			{
				player.Stage = QuickFightStage.For(session.Content, player);
				picture.texture = player.Stage.Texture;
				picture.color = Color.white;
				if (shownStarts == session.Starts && session.Fight != null)
				{
					player.Begin(lastBeat);
				}
				else
				{
					Restarted();
				}
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_QUICKFIGHT the stage couldn't be made: " + exception);
				Say(StudioText.Get("quick_fight.status.no_stage"), true);
				player.enabled = false;
			}
			QuickFightPlayer shown = player;
			picture.gameObject.AddComponent<QuickFightHook>().Gone = () => QuickFightStage.Hide(shown);
		}

		/// <summary>The fight started (again): the stage set up from its start (a fight kept from before and played on, shown again on a page opened anew, as it stands now, What happened told again up to there: D4, so a change applied in place meanwhile isn't watched replayed from the start), the feed begun again, the cards and banner as they stand; the status says why it started again only for a start while the page shows (Restart, a new seed, Change the fight, a change made meanwhile), never on the page's own first start, which reads as a first open does even when the fight kept from before was started afresh.</summary>
		private void Restarted()
		{
			string why = shownStarts < 0 ? QuickFightRestarts.First : session.Started;
			shownStarts = session.Starts;
			shownRefreshes = session.Refreshes;
			shownRewinds = session.Rewinds;
			pickingHex = false;
			endArmedAt = -1;
			previews.Clear();
			StopComic();
			Clear(balloons, "Balloon");
			CuesSaid.Clear();
			names = new QuickFightNames(session.Content, OwnName);
			if (player != null)
			{
				player.Names = names;
			}
			feed.Clear();
			turnBar?.Close();
			endSaid = false;
			selected = null;
			walking = false;
			hoverKey = null;
			QuickFight fight = session.Fight;
			bool kept = why == QuickFightRestarts.First && fight != null && fight.Beats.Count > 1;
			lastBeat = kept ? fight.Beats.Count - 1 : 0;
			ForgetLooks();
			if (player != null && player.Stage != null)
			{
				player.Begin(lastBeat);
			}
			if (why == QuickFightRestarts.Edited)
			{
				AddEntry(new FeedEntry { Fight = true, Heading = StudioText.Get("quick_fight.feed.restarted_edited") });
			}
			if (unsavedAbility != null)
			{
				AddEntry(new FeedEntry { Fight = true, Heading = StudioText.Get("quick_fight.feed.unsaved", ("ability", unsavedAbility)) });
			}
			if (fight != null && fight.Beats.Count > 0)
			{
				foreach (FightBeat beat in fight.Beats.Take(lastBeat + 1))
				{
					AddEntry(QuickFightWords.Entry(beat, names));
				}
			}
			note = null;
			LastRestartNote = null;
			if (why == QuickFightRestarts.Edited)
			{
				note = session.RestartedBecause == FightRefreshes.Board ? StudioText.Get("quick_fight.status.restarted_board") : session.RestartedBecause == FightRefreshes.Party ? StudioText.Get("quick_fight.status.restarted_party") : session.RestartedBecause == FightRefreshes.Over ? StudioText.Get("quick_fight.status.restarted_over") : StudioText.Get("quick_fight.status.restarted_edited");
			}
			else if (why == QuickFightRestarts.Changed)
			{
				note = StudioText.Get("quick_fight.status.restarted_changed", ("seed", session.Seed));
			}
			else if (why == QuickFightRestarts.NewSeed)
			{
				Say(StudioText.Get("quick_fight.status.new_seed", ("seed", session.Seed)), false);
				LastRestartNote = said;
			}
			else if (why == QuickFightRestarts.Again)
			{
				Say(StudioText.Get("quick_fight.status.restarted", ("seed", session.Seed)), false);
				LastRestartNote = said;
			}
			LastRestartNote = LastRestartNote ?? note;
			if (fight != null && fight.State == FightStates.Failed)
			{
				endSaid = true;
				AddEntry(QuickFightWords.End(fight, names));
				Say(StudioText.Get("quick_fight.status.failed"), true);
			}
			if (player == null || !player.isActiveAndEnabled)
			{
				fight?.TakeOutside();
			}
			if (root != null)
			{
				Refill();
			}
		}

		private void Refill()
		{
			fullTitle = StudioText.Get("quick_fight.heading", ("side", StudioText.List(SideNames())), ("enemies", StudioText.List(EnemyNames())));
			shortTitle = StudioText.Get("quick_fight.heading", ("side", session.Allies.Count == 0 ? names.Plain(session.PlayerUnit) : StudioText.Plural("quick_fight.heading_allies", session.Allies.Count, ("name", names.Plain(session.PlayerUnit)))), ("enemies", session.Enemies.Count == 1 ? StudioText.List(EnemyNames()) : StudioText.Plural("quick_fight.heading_enemies", session.Enemies.Count)));
			if (session.OnBattlefield)
			{
				fullTitle = BattlefieldTitle(StudioText.List(SideNames()));
				shortTitle = BattlefieldTitle(session.Allies.Count == 0 ? names.Plain(session.PlayerUnit) : StudioText.Plural("quick_fight.heading_allies", session.Allies.Count, ("name", names.Plain(session.PlayerUnit))));
			}
			FitTitle();
			seedLabel.text = StudioText.Get("quick_fight.seed", ("seed", session.Seed));
			Ui.Size(seedLabel).minWidth = Mathf.Max(90f, seedLabel.GetPreferredValues(seedLabel.text).x + 24f);
			QuickFight fight = session.Fight;
			FightBeat shown = player?.Shown ?? fight?.Beats.FirstOrDefault();
			FillUnits(shown?.units ?? new List<FightUnitState>(), shown?.actor ?? -1);
			FillCards();
			FillControls();
			FillFeed();
			FillSummary();
			FillBanner();
			tools?.Fill(true);
			UpdateStatus();
		}

		/// <summary>Keeps the stage's texture the shape of its panel (as tall as it is made, as wide as the panel's shape asks), and the picture that shape, so the board fills the panel rather than lying between empty bands (also on a page laid out anew whose shared stage already had that size: Change the fight, Restart); the area framed widened or heightened to the new shape round its middle.</summary>
		private void FitStage()
		{
			if (stageHolder == null || stageFitter == null || player == null || player.Stage == null || picture == null)
			{
				return;
			}
			Vector2 room = stageHolder.rect.size;
			if (room.x < 16f || room.y < 16f)
			{
				return;
			}
			int height = QuickFightStage.Height;
			int width = Mathf.Clamp(Mathf.RoundToInt(height * room.x / room.y), 16, 4096);
			bool resized = player.Stage.Resize(width, height);
			float shape = (float)player.Stage.Texture.width / player.Stage.Texture.height;
			if (!resized && picture.texture == player.Stage.Texture && Mathf.Approximately(stageFitter.aspectRatio, shape))
			{
				return;
			}
			picture.texture = player.Stage.Texture;
			stageFitter.aspectRatio = shape;
			player.Reframe();
			UpdateBadges();
		}

		/// <summary>The title as the top row has room for it: everyone by name, else the character with how many allies against how many enemies (all of them are named in Turn order), else that cut with "…".</summary>
		private void FitTitle()
		{
			if (title == null || fullTitle == null)
			{
				return;
			}
			float room = title.rectTransform.rect.width;
			string wanted = room <= 1f || title.GetPreferredValues(fullTitle).x <= room ? fullTitle : shortTitle;
			if (title.text != wanted)
			{
				title.text = wanted;
			}
		}

		private IEnumerable<string> SideNames()
		{
			yield return names.Plain(session.PlayerUnit);
			foreach (QuickFightPick ally in session.Allies)
			{
				yield return names.Plain(ally.Unit);
			}
		}

		private IEnumerable<string> EnemyNames()
		{
			return session.Enemies.GroupBy(e => names.Plain(e.Unit)).Select(g => g.Count() > 1 ? StudioText.Get("quick_fight.many", ("count", g.Count()), ("name", g.Key)) : g.Key);
		}

		/// <summary>Whether the fight waits for the player's order, everything before it played on the stage.</summary>
		public bool Waiting => session.Fight != null && session.Fight.State == FightStates.Waiting && player != null && player.CaughtUp;

		/// <summary>Fills the action bar: on the player's turn the playing unit's abilities (the basic attack picked when nothing is, else the first that can be used; Walk when none can), Walk and End turn; otherwise what is going on, in the same room.</summary>
		private void FillCards()
		{
			if (actionBar == null)
			{
				return;
			}
			QuickFight fight = session.Fight;
			if (!Waiting)
			{
				ClearPreview();
				string text = fight == null ? "" : fight.Over ? StudioText.Get("quick_fight.cards.over") : player != null && player.Paused && player.CaughtUp ? StudioText.Get("quick_fight.cards.paused") : StudioText.Get("quick_fight.cards.watching");
				actionBar.Watching(text);
				return;
			}
			PlayerTurn turn = fight.Turn;
			if (walking && turn.walk.Count == 0)
			{
				walking = false;
			}
			if (selected != null && turn.Ability(selected) == null)
			{
				selected = null;
			}
			if (selected == null && !walking)
			{
				selected = DefaultAbility(turn);
				walking = selected == null && turn.walk.Count > 0;
			}
			actionBar.Fill(this, turn, selected, walking);
			Tint();
		}

		/// <summary>The ability the bar picks when none is: the basic attack when it can be used, else the first that can (the game picks its default skill again after each action).</summary>
		private static string DefaultAbility(PlayerTurn turn)
		{
			return turn.abilities.FirstOrDefault(a => a.basic && a.usable)?.id ?? turn.abilities.FirstOrDefault(a => a.usable)?.id;
		}

		/// <summary>The action bar's tooltip for an ability of the unit whose turn it is (QuickFightWords.AbilityTip): the game's own tooltip text for it (its description with its values filled, its cooldown), else Mod Studio's words for what it is; its key; what it is used on, how far it reaches and what it costs or why it can't be used now. Empty when it isn't the player's turn or the unit has no such ability.</summary>
		public string AbilityTip(string ability)
		{
			PlayerTurn turn = Waiting ? session.Fight.Turn : null;
			PlayerAbility card = turn?.Ability(ability);
			if (card == null)
			{
				return "";
			}
			int index = turn.abilities.IndexOf(card);
			string name = names.Ability(ability);
			CatalogueAbility known = session.Content?.Catalogue.Ability(ability);
			string description = QuickFightWords.Description(card, name, PlainPictures.On && known?.mod == null, known != null ? WorkbenchAbilities.Hint(known.hints) : null);
			return QuickFightWords.AbilityTip(card, name, names.Unit(turn.unit), index < QuickFightActionBar.Keyed ? index + 1 : 0, description);
		}

		/// <summary>An ability's icon as the game's skill bar shows it (its Icon picture; a mod's own picture of that name first when the ability is a mod's), or null when there is none (outside Play, the game's only while its bundles are loaded: WorkbenchIcons).</summary>
		public Sprite AbilityIcon(PlayerAbility card)
		{
			if (card == null || string.IsNullOrEmpty(card.icon))
			{
				return null;
			}
			CatalogueAbility known = session.Content?.Catalogue.Ability(card.id);
			if (known?.mod != null && session.ModsRoot != null)
			{
				modsForIcons = modsForIcons ?? StudioMods.In(session.ModsRoot);
				string root = modsForIcons.FirstOrDefault(m => m.Id == known.mod)?.Root;
				if (root != null)
				{
					return WorkbenchIcons.Ability(card.icon, root);
				}
			}
			return WorkbenchIcons.Ability(card.icon);
		}

		private void FillControls()
		{
			Clear(controls);
			bool paused = player != null && player.Paused;
			bool over = session.Fight == null || session.Fight.Over;
			ThemedButton pause = WorkbenchUi.Small(controls, paused ? StudioText.Get("quick_fight.play") : StudioText.Get("quick_fight.pause"), TogglePause, paused && !over ? ButtonKind.Go : ButtonKind.Plain, 100f, 44f);
			pause.name = "Pause";
			pause.interactable = !over;
			Ui.WhyDisabled(pause, () => StudioText.Sentence(StudioText.Get("quick_fight.why.over")));
			ThemedButton step = WorkbenchUi.Small(controls, StudioText.Get("quick_fight.step"), StepTurn, ButtonKind.Plain, 120f, 44f);
			step.name = "Step";
			step.interactable = !over;
			Ui.WhyDisabled(step, () => StudioText.Sentence(StudioText.Get("quick_fight.why.over")));
			TextMeshProUGUI word = Ui.Text(controls, StudioText.Get("quick_fight.speed"), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineRight);
			word.enableWordWrapping = false;
			Ui.Size(word).minWidth = word.preferredWidth;
			foreach (float each in Speeds)
			{
				float chosen = each;
				WorkbenchUi.Small(controls, StudioText.Get("quick_fight.speed_times", ("times", each.ToString("0.#", CultureInfo.InvariantCulture))), () => SetSpeed(chosen), Mathf.Approximately(speed, each) ? ButtonKind.Primary : ButtonKind.Plain, 54f, 44f).name = "Speed " + each.ToString(CultureInfo.InvariantCulture);
			}
			Toggle(controls, StudioText.Get("quick_fight.ai_plays"), session.AiPlaysPlayer, AiPlays);
			HorizontalLayoutGroup twice = Toggle(controls, StudioText.Get("quick_fight.end_twice"), StudioSettings.FightEndTurnTwice, on =>
			{
				StudioSettings.FightEndTurnTwice = on;
				endArmedAt = -1;
				FillCards();
			});
			twice.name = "End turn asks twice";
			Ui.Tooltip(twice.gameObject, () => StudioText.Get("quick_fight.end_twice_tip"));
			FillView();
		}

		/// <summary>The fight box's own sound (On or Muted, and its volume: FightSounds, apart from the interface's sounds) and the camera's zoom, beside the turn order.</summary>
		private void FillView()
		{
			if (viewControls == null)
			{
				return;
			}
			Clear(viewControls);
			HorizontalLayoutGroup sound = Ui.Row(viewControls, 6f, null, "Fight sound");
			sound.childAlignment = TextAnchor.MiddleRight;
			sound.childForceExpandWidth = false;
			TextMeshProUGUI word = Ui.Text(sound.transform, StudioText.Get("quick_fight.sound"), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineRight);
			word.enableWordWrapping = false;
			Ui.Size(word).minWidth = word.preferredWidth;
			Ui.Tooltip(word.gameObject, () => StudioText.Get("quick_fight.sound_tip"));
			word.raycastTarget = true;
			ThemedButton mute = WordsUi.Choice(sound.transform, FightSounds.Muted ? StudioText.Get("sounds.volume.muted") : StudioText.Get("sounds.volume.on"), !FightSounds.Muted, () =>
			{
				FightSounds.Muted = !FightSounds.Muted;
				FillView();
			});
			mute.name = "Fight sound on";
			float wide = Mathf.Max(mute.label.GetPreferredValues(StudioText.Get("sounds.volume.muted")).x, mute.label.GetPreferredValues(StudioText.Get("sounds.volume.on")).x) + 26f;
			Ui.Size(mute, wide, 40f).minWidth = wide;
			TextMeshProUGUI loud = null;
			loud = WordsUi.Stepper(sound.transform, Percent(FightSounds.Volume), step =>
			{
				FightSounds.Volume = Mathf.Clamp01(FightSounds.Volume + step * 0.1f);
				loud.text = Percent(FightSounds.Volume);
			});
			loud.transform.parent.name = "Fight volume";
			HorizontalLayoutGroup zoom = Ui.Row(viewControls, 6f, null, "Zoom");
			zoom.childAlignment = TextAnchor.MiddleRight;
			zoom.childForceExpandWidth = false;
			TextMeshProUGUI zoomWord = Ui.Text(zoom.transform, StudioText.Get("quick_fight.zoom"), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineRight);
			zoomWord.enableWordWrapping = false;
			Ui.Size(zoomWord).minWidth = zoomWord.preferredWidth;
			Ui.Tooltip(zoomWord.gameObject, () => StudioText.Get("quick_fight.zoom_tip"));
			zoomWord.raycastTarget = true;
			WordsUi.Stepper(zoom.transform, Percent(player != null ? player.Zoom : 1f), step => ZoomBy(step)).transform.parent.name = "Zoom stepper";
		}

		private static string Percent(float share)
		{
			return StudioText.Get("sounds.percent", ("percent", Mathf.RoundToInt(share * 100f)));
		}

		/// <summary>Has the game's AI play the player's side from now on (or gives it back).</summary>
		public void AiPlays(bool on)
		{
			session.AiPlaysPlayer = on;
			session.Fight?.AiPlaysPlayer(on);
			player?.Ordered();
			ClearTints();
			FillCards();
			UpdateStatus();
		}

		/// <summary>A check box with its words, the whole row clicked to change it.</summary>
		internal static HorizontalLayoutGroup Toggle(Transform parent, string label, bool on, Action<bool> changed)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Toggle");
			row.childAlignment = TextAnchor.MiddleLeft;
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Check");
			Ui.Size(box, 26f, 26f);
			TextMeshProUGUI text = Ui.Text(row.transform, label, WorkbenchUi.RowSize, false, "text", TextAlignmentOptions.MidlineLeft);
			text.enableWordWrapping = false;
			Ui.Size(text).minWidth = text.preferredWidth;
			bool state = on;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				state = !state;
				box.sprite = StudioTheme.Current.SpriteOf(state ? "check_on" : "check_off");
				StudioSound.Play("switch");
				changed(state);
			});
			return row;
		}

		/// <summary>The turn order: the units in the order of the beat shown last (from the unit whose turn it is), the rest after, with » on its first standing unit (the player's turn: the unit ordered), so the marker and the list change together; actor marks one only when the beat gives no order; a unit the game leaves out of its turn order (FightUnitState.notInOrder) left out, and the statuses the fight doesn't show (QuickFightNames.Shows).</summary>
		private void FillUnits(IReadOnlyList<FightUnitState> units, int actor)
		{
			if (unitsBox == null)
			{
				return;
			}
			Clear(unitsList);
			unitsBox.gameObject.SetActive(!(tools != null && tools.Open) && !(session.Fight != null && session.Fight.Over && player != null && player.CaughtUp && session.Fight.Summary != null));
			List<FightUnitState> order = new List<FightUnitState>();
			FightBeat shown = player?.Shown;
			if (shown != null)
			{
				order.AddRange(shown.order.Select(i => units.FirstOrDefault(u => u.index == i)).Where(u => u != null));
			}
			FightUnitState first = order.FirstOrDefault(u => !u.dead && !u.gone && !u.notInOrder);
			int active = Waiting ? session.Fight.Turn.unit : first != null ? first.index : actor;
			order.AddRange(units.Where(u => !order.Contains(u)).OrderBy(u => u.dead || u.gone ? 1 : 0).ThenBy(u => u.index));
			foreach (FightUnitState unit in order.Where(u => !u.notInOrder))
			{
				bool down = unit.dead || unit.gone;
				string side = unit.ally ? StudioText.Get("quick_fight.units.yours") : StudioText.Get("quick_fight.units.enemy");
				string what = down ? StudioText.Get("quick_fight.units.down") : StudioText.Get("quick_fight.units.stats", ("health", QuickFightWords.Whole(unit.health)), ("most", QuickFightWords.Whole(unit.healthMax)), ("armour", QuickFightWords.Whole(unit.armor)));
				List<string> seen = unit.statuses.Where(names.Shows).ToList();
				if (!down && seen.Count > 0)
				{
					what = StudioText.Get("quick_fight.units.with", ("stats", what), ("statuses", StudioText.List(seen.Select(names.Status))));
				}
				string line = StudioText.Get("quick_fight.units.line", ("name", names.Unit(unit.index, units)), ("side", side), ("what", what));
				TextMeshProUGUI text = Ui.Text(unitsList, unit.index == active && !down ? StudioText.Get("quick_fight.units.active", ("line", line)) : line, 17f, unit.index == active && !down, down ? "muted" : "text", TextAlignmentOptions.TopLeft);
				text.richText = true;
			}
			RelayoutSide();
			UpdateBadges();
			FightBeat barBeat = shown ?? session.Fight?.Beats.LastOrDefault();
			turnBar?.Fill(shown != null ? units : session.Fight?.Units ?? units, barBeat, player != null && player.Playing != null && player.Playing.actor >= 0 ? player.Playing.actor : active);
		}

		/// <summary>What hovering a unit's portrait in the turn order says (QuickFightWords.PortraitTip): who it is and who plays it, its health and armor, statuses and cooldowns as the stage shows them now.</summary>
		public string PortraitTip(int unit)
		{
			IReadOnlyList<FightUnitState> units = player != null && player.Shown != null ? player.Now() : session.Fight?.Units;
			FightUnitState state = units?.FirstOrDefault(u => u.index == unit);
			return state == null ? "" : QuickFightWords.PortraitTip(state, names, session.Fight != null && session.Fight.ByHand(unit), TurnUnit == unit, units);
		}

		/// <summary>Makes it a unit's turn (an index) straight away, the turns between skipped (QuickFight.JumpTo), the stage playing them at once (QuickFightPlayer.Rush); returns why not (FightJumps, also said in the status line), or null.</summary>
		public string JumpTo(int unit)
		{
			QuickFight fight = session.Fight;
			string refused = fight == null ? FightJumps.Over : fight.JumpTo(unit);
			if (refused != null)
			{
				Say(QuickFightWords.JumpRefusal(refused, names.Unit(unit, fight?.Units)), true);
				return refused;
			}
			Heading(unit, true);
			return null;
		}

		/// <summary>Plays every turn before a unit's (an index) quickly, the AI playing each unit (QuickFight.PlayUpTo; QuickFightPlayer.Hurry); returns why not (FightJumps, also said in the status line), or null.</summary>
		public string PlayUpTo(int unit)
		{
			QuickFight fight = session.Fight;
			string refused = fight == null ? FightJumps.Over : fight.PlayUpTo(unit);
			if (refused != null)
			{
				Say(QuickFightWords.JumpRefusal(refused, names.Unit(unit, fight?.Units)), true);
				return refused;
			}
			Heading(unit, false);
			return null;
		}

		private void Heading(int unit, bool skip)
		{
			said = null;
			note = null;
			hoverKey = null;
			hoverNote = null;
			hoverHint = null;
			selected = null;
			walking = false;
			ClearTints();
			turnBar?.Close();
			if (player != null)
			{
				if (skip)
				{
					player.Rush(unit);
				}
				else
				{
					player.Hurry(unit);
				}
			}
			FillCards();
			FillControls();
			UpdateStatus();
		}

		/// <summary>Has the player play a unit (an index) by hand, an enemy too, or gives it to the AI (QuickFight.PlayByHand), kept for Restart for the units the fight was set up with (QuickFightSession.ByHand).</summary>
		public void PlayByHand(int unit, bool byHand)
		{
			QuickFight fight = session.Fight;
			if (fight == null)
			{
				return;
			}
			fight.PlayByHand(unit, byHand);
			if (unit < fight.Setup.members.Count)
			{
				session.ByHand[unit] = byHand;
			}
			turnBar?.Close();
			player?.Ordered();
			ClearTints();
			selected = null;
			walking = false;
			FillCards();
			FillUnits(player != null && player.Shown != null ? player.Now() : fight.Units, player?.Playing?.actor ?? -1);
			UpdateStatus();
		}

		/// <summary>Zooms the stage's camera in (steps above 0) or out (QuickFightPlayer.ZoomBy); zoomed in, it follows the unit whose turn it is.</summary>
		public void ZoomBy(float steps)
		{
			player?.ZoomBy(steps);
			FillView();
		}

		private void FillFeed()
		{
			Clear(feedBox);
			foreach (FeedEntry entry in feed)
			{
				Entry(entry);
			}
			ScrollDown();
		}

		private void AddEntry(FeedEntry entry)
		{
			if (entry == null)
			{
				return;
			}
			feed.Add(entry);
			if (feedBox != null)
			{
				Entry(entry);
				ScrollDown();
			}
		}

		private void Entry(FeedEntry entry)
		{
			string text = StudioText.Get("quick_fight.feed.entry", ("heading", entry.Heading), ("lines", string.Concat(entry.Lines.Select(l => "\n" + l))));
			TextMeshProUGUI shown = Ui.Text(feedBox, text, 17f, false, entry.Fight ? "muted" : "text", TextAlignmentOptions.TopLeft);
			shown.richText = true;
			if (entry.Why != null)
			{
				HorizontalLayoutGroup row = Ui.Row(feedBox, 8f, null, "Why");
				ThemedButton why = WorkbenchUi.Small(row.transform, StudioText.Get("quick_fight.feed.why"), () => ShowWhy(entry), ButtonKind.Plain, 80f, 34f);
				Ui.Tooltip(why.gameObject, () => StudioText.Get("quick_fight.feed.why_tip"));
				Ui.Space(row.transform);
			}
		}

		/// <summary>Opens the AI's reasoning for an action it chose (an entry's Why?): the board as it decided, what it picked and why, every option it weighed with its score, what it didn't weigh (AiWhyDialog, from Watch it think).</summary>
		public AiWhyDialog ShowWhy(FeedEntry entry)
		{
			if (entry?.Why == null || app == null)
			{
				return null;
			}
			AiWhyDialog dialog = new AiWhyDialog(entry.Why, names, entry.Heading);
			app.ShowDialog(dialog);
			StudioEvents.Raise("quick_fight.why", ("unit", entry.Why.why.unit));
			return dialog;
		}

		/// <summary>Scrolls What happened to its end, now and on each frame after while it is still being laid out (laid out again each frame, the side column too: a wrapping text knows its height only once it has its width, and the summary showing shrinks the list), until neither its height nor its view's changes (Stick).</summary>
		private void ScrollDown()
		{
			scrolls = StableFrames;
			feedSizes = -Vector2.one;
			Stick();
		}

		/// <summary>Holds What happened at its end: a list longer than its view hangs from the view's bottom (so a view that changes size, the window or the summary, still shows the end), a shorter one from its top.</summary>
		private void Stick()
		{
			if (feedScroll == null || feedBox == null)
			{
				return;
			}
			bool longer = feedBox.rect.height > feedScroll.viewport.rect.height;
			float edge = longer ? 0f : 1f;
			feedBox.anchorMin = new Vector2(0f, edge);
			feedBox.anchorMax = new Vector2(1f, edge);
			feedBox.pivot = new Vector2(0.5f, edge);
			feedBox.anchoredPosition = Vector2.zero;
			feedScroll.velocity = Vector2.zero;
		}

		private void FillSummary()
		{
			QuickFight fight = session.Fight;
			bool over = fight != null && fight.Over && fight.Summary != null && player != null && player.CaughtUp;
			summaryBox.gameObject.SetActive(over && !(tools != null && tools.Open));
			Clear(summaryList);
			if (!over)
			{
				return;
			}
			summaryRounds.text = StudioText.Plural("quick_fight.summary.rounds", fight.Summary.rounds);
			foreach (FightTally tally in fight.Summary.units.Where(t => !Hidden(t.unit)).OrderBy(t => t.ally ? 0 : 1).ThenBy(t => t.unit))
			{
				Ui.Text(summaryList, QuickFightWords.Tally(tally, names), 17f, false, "text").richText = true;
			}
			RelayoutSide();
		}

		private void FillBanner()
		{
			Clear(banner);
			QuickFight fight = session.Fight;
			bool over = fight != null && fight.Over && player != null && player.CaughtUp && Application.isPlaying;
			banner.gameObject.SetActive(over);
			if (!over)
			{
				return;
			}
			QuickFightBanner fitted = QuickFightBanner.Fill(banner, QuickFightWords.Banner(fight.State), fight.State == FightStates.Won ? "ok" : fight.State == FightStates.Lost ? "error" : "text", QuickFightWords.Outcome(fight), new (string, Action, ButtonKind, float, string)[]
			{
				(StudioText.Get("quick_fight.restart"), Restart, ButtonKind.Go, 130f, "Again"),
				(StudioText.Get("quick_fight.new_seed"), NewSeed, ButtonKind.Plain, 110f, "Banner new seed"),
				(StudioText.Get("quick_fight.change"), ChangeFight, ButtonKind.Plain, 110f, "Banner change")
			});
			fitted.Least = BannerWidth;
			fitted.LeastHeight = BannerHeight;
			fitted.Fit();
		}

		private void UpdateBadges()
		{
			if (badges == null)
			{
				return;
			}
			Clear(badges);
			if (player == null || player.Stage == null)
			{
				return;
			}
			foreach (KeyValuePair<int, int> number in names.Numbers)
			{
				StageActor actor = player.ActorOf(number.Key);
				if (actor == null || Hidden(number.Key))
				{
					continue;
				}
				Image badge = Ui.Fill(badges, "shade", 0.9f, "Badge " + number.Key.ToString(CultureInfo.InvariantCulture));
				badge.raycastTarget = false;
				badge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
				badge.rectTransform.sizeDelta = new Vector2(32f, 25f);
				TextMeshProUGUI text = Ui.Text(badge.rectTransform, number.Value.ToString(CultureInfo.InvariantCulture), 17f, true, "onBackground", TextAlignmentOptions.Center);
				text.enableWordWrapping = false;
				text.raycastTarget = false;
				Ui.Stretch(text.rectTransform);
				badge.gameObject.AddComponent<QuickFightBadge>().Follow(player.Stage, actor);
			}
		}

		/// <summary>Whether the game leaves a unit (an index) out of its turn order (a bomb a hero throws): How it went and the stage's numbers leave it out too.</summary>
		private bool Hidden(int unit)
		{
			IReadOnlyList<FightUnitState> units = session.Fight?.Units;
			FightUnitState state = units?.FirstOrDefault(u => u.index == unit);
			return state != null && state.notInOrder;
		}

		private void UpdateStatus()
		{
			if (status == null)
			{
				return;
			}
			QuickFight fight = session.Fight;
			string text;
			bool bad = false;
			if (said != null)
			{
				text = said;
				bad = sayBad;
			}
			else if (fight == null)
			{
				text = "";
			}
			else if (fight.Over && (player == null || player.CaughtUp))
			{
				text = QuickFightWords.Outcome(fight);
			}
			else if (player != null && player.HeadingTo >= 0)
			{
				string unit = names.Unit(player.HeadingTo, fight.Units);
				text = player.Rushing ? StudioText.Get("quick_fight.status.skipping", ("unit", unit)) : StudioText.Get("quick_fight.status.playing_up_to", ("unit", unit));
			}
			else if (Waiting && hoverNote != null)
			{
				text = hoverNote;
				bad = true;
			}
			else if (Waiting && hoverHint != null)
			{
				text = hoverHint;
			}
			else if (Waiting && previewNote != null)
			{
				text = previewNote;
			}
			else if (Waiting && note != null)
			{
				text = note;
			}
			else if (Waiting)
			{
				PlayerTurn turn = fight.Turn;
				string unit = names.Unit(turn.unit);
				string walkedUpTo = turn.walkedUpTo >= 0 && turn.walkedUpWith == selected ? names.Unit(turn.walkedUpTo) : null;
				text = walking ? StudioText.Get("quick_fight.status.walk", ("unit", unit), ("round", fight.Round)) : StudioText.Plural("quick_fight.status.your_turn", Mathf.RoundToInt(turn.actions), ("unit", unit), ("round", fight.Round), ("click", QuickFightWords.Invite(turn.Ability(selected), names.Ability(selected), unit, walkedUpTo)));
			}
			else if (player != null && player.Paused && player.CaughtUp)
			{
				text = StudioText.Get("quick_fight.status.paused");
			}
			else
			{
				FightBeat playing = player?.Playing;
				text = playing == null || playing.actor < 0 || playing.kind == FightBeatKinds.Round || playing.kind == FightBeatKinds.Start ? StudioText.Get("quick_fight.status.thinking") : StudioText.Get("quick_fight.status.playing", ("unit", names.Unit(playing.actor, playing.units)), ("round", playing.round));
			}
			status.text = text;
			ShowStatusAsProblem(bad);
			if (report != null)
			{
				report.gameObject.SetActive(ReportText() != null);
			}
		}

		/// <summary>What Report a bug beside the status line puts in What happened, or null when it isn't shown: the fight couldn't be started (the error), or it stopped because the game's rules failed (an exception or an error they logged), with its problems as What happened lists them; a setup's own problems (an unknown unit, a taken hex) are the mod's, not Mod Studio's, and offer none.</summary>
		public string ReportText()
		{
			if (broken != null)
			{
				return broken;
			}
			QuickFight fight = session.Fight;
			if (fight == null || fight.State != FightStates.Failed || !fight.Problems.Any(p => p.code == CastProblems.Exception || p.code == CastProblems.GameError))
			{
				return null;
			}
			FeedEntry end = QuickFightWords.End(fight, names);
			return string.Join("\n", new[] { end.Heading }.Concat(end.Lines));
		}

		/// <summary>Shows the status line as a refusal or problem (dark words on a light chip after a cross, readable on the page's blue) or as plain words on the blue.</summary>
		private void ShowStatusAsProblem(bool bad)
		{
			statusChip.color = bad ? Color.white : Color.clear;
			statusInside.padding = bad ? Ui.Pad(10, 14, 3, 3) : Ui.Pad(0, 0, 0, 0);
			statusIcon.gameObject.SetActive(bad);
			status.color = StudioTheme.Current.ColorOf(bad ? "text" : "onBackground");
		}

		private void Say(string text, bool bad)
		{
			said = text;
			sayBad = bad;
			UpdateStatus();
		}

		private void BeatStarted(FightBeat beat)
		{
			said = null;
			AddEntry(QuickFightWords.Entry(beat, names));
			if (beat.kind != FightBeatKinds.Action && !QuickFightPlayer.AtOnce(beat))
			{
				FillCards();
			}
			UpdateStatus();
		}

		/// <summary>The player has played every beat there is (the fight waits for the player, or is over: its end said once, however often the player stops again, as after The AI plays my side is ticked once more).</summary>
		private void Stopped()
		{
			QuickFight fight = session.Fight;
			if (fight != null && fight.Over)
			{
				if (endSaid)
				{
					Refill();
					return;
				}
				endSaid = true;
				AddEntry(QuickFightWords.End(fight, names));
				Debug.Log("STUDIO_QUICKFIGHT ended " + fight.State + " after " + fight.Round + " rounds, " + fight.Beats.Count + " beats, the rules' steps " + fight.AdvanceMs.ToString("F0", CultureInfo.InvariantCulture) + " ms in all; What happened has " + feed.Count + " entries, the last ones: " + string.Join(" | ", feed.Skip(Math.Max(0, feed.Count - 3)).Select(e => e.Heading)));
			}
			else if (fight != null && fight.OrderDidNothing)
			{
				Say(QuickFightWords.Refusal(FightRefusals.NothingHappened, selected, names), true);
			}
			Refill();
		}

		private void Tick()
		{
			turnBar?.Tick();
			actionBar?.Tick();
			FitTitle();
			FitStage();
			KeepButtonsUnselected();
			if (sideFrames > 0 && sideColumn != null)
			{
				sideFrames--;
				foreach (TextMeshProUGUI text in sideColumn.GetComponentsInChildren<TextMeshProUGUI>())
				{
					text.ForceMeshUpdate();
				}
				LayoutRebuilder.ForceRebuildLayoutImmediate(unitsList);
				LayoutRebuilder.ForceRebuildLayoutImmediate(summaryList);
				LayoutRebuilder.ForceRebuildLayoutImmediate(sideColumn);
			}
			if (scrolls > 0 && feedScroll != null && feedBox != null)
			{
				foreach (TextMeshProUGUI text in feedBox.GetComponentsInChildren<TextMeshProUGUI>())
				{
					text.ForceMeshUpdate();
				}
				LayoutRebuilder.ForceRebuildLayoutImmediate(sideColumn);
				LayoutRebuilder.ForceRebuildLayoutImmediate(feedBox);
				Vector2 sizes = new Vector2(feedBox.rect.height, feedScroll.viewport.rect.height);
				scrolls = sizes == feedSizes ? scrolls - 1 : StableFrames;
				feedSizes = sizes;
				Stick();
			}
			if (session.Starts != shownStarts)
			{
				Restarted();
				return;
			}
			if (session.Rewinds != shownRewinds)
			{
				Rewound();
				return;
			}
			if (tools != null && tools.Stale)
			{
				tools.Fill(true);
			}
			if (session.Refresh())
			{
				if (session.Starts == shownStarts)
				{
					Refreshed();
				}
				return;
			}
			if (session.Refreshes != shownRefreshes && session.Starts == shownStarts)
			{
				Refreshed();
			}
			Keys();
			Hover();
			WorkOnPreview();
		}

		/// <summary>Picks an ability on the cards (again: none), its reach tinted.</summary>
		public void Pick(string ability)
		{
			selected = selected == ability && !walking ? null : ability;
			walking = false;
			hoverKey = null;
			said = null;
			note = null;
			FillCards();
			UpdateStatus();
		}

		/// <summary>Picks the walk card (again: not), the hexes the unit can walk to tinted.</summary>
		public void PickWalk()
		{
			walking = !walking;
			if (walking)
			{
				selected = null;
			}
			hoverKey = null;
			said = null;
			FillCards();
			UpdateStatus();
		}

		/// <summary>Ends the player's unit's turn (the End turn button).</summary>
		public void EndTurn()
		{
			QuickFight fight = session.Fight;
			endArmedAt = -1;
			Ordered(fight == null ? FightRefusals.NotYourTurn : fight.EndTurn(), null);
		}

		/// <summary>End turn pressed (its button, E, Space or Enter): as the game, the first press only asks (the button says so, the status line too) and a second ends the turn, unless Settings' StudioSettings.FightEndTurnTwice is off; anything done between (an order, a tool, Escape) asks again.</summary>
		public void PressEndTurn()
		{
			QuickFight fight = session.Fight;
			if (fight != null && Waiting && StudioSettings.FightEndTurnTwice && !EndArmed)
			{
				endArmedAt = fight.Calls;
				Say(StudioText.Get("quick_fight.status.end_again", ("unit", names.Unit(fight.Turn.unit))), false);
				FillCards();
				return;
			}
			EndTurn();
		}

		/// <summary>Whether End turn was pressed once and waits for the second press (PressEndTurn).</summary>
		public bool EndArmed => endArmedAt >= 0 && Waiting && endArmedAt == session.Fight.Calls;

		/// <summary>Tints the reach of what is picked, as the pointer over a unit (an index, -1: none) or a hex shows it: the hexes the unit can walk to, or the ability's reach (and its area and target round what is pointed at, the target's hex its own colour when it can't be used there); the status line says why it can't be used there, or that a click on a unit a melee ability must walk up to walks up first (also with no stage drawn).</summary>
		public void Tint(int aimUnit = -1, BoardHex? aimHex = null)
		{
			Highlight(aimUnit, aimHex);
			UpdateStatus();
		}

		private void Highlight(int aimUnit, BoardHex? aimHex)
		{
			if (player == null || !Waiting)
			{
				return;
			}
			StudioStage stage = player.Stage;
			QuickFight fight = session.Fight;
			PlayerTurn turn = fight.Turn;
			BoardHex me = fight.Units[turn.unit].hex;
			string user = names.Unit(turn.unit);
			if (walking || selected == null)
			{
				BoardHex? target = aimHex.HasValue && turn.walk.Contains(aimHex.Value) ? aimHex : null;
				WalkPath walk = aimHex.HasValue && aimHex.Value != me && !Taken(aimHex.Value) ? fight.PathTo(aimHex.Value) : null;
				if (stage != null)
				{
					stage.Highlight(turn.walk, null, target, false, me, aimHex.HasValue && target == null ? aimHex : null);
				}
				ShowPath(walk);
				hoverNote = aimHex.HasValue && target == null && aimHex.Value != me ? QuickFightWords.Refusal(FightRefusals.CantWalk, null, names) : null;
				hoverHint = target.HasValue && walk != null && walk.Reaches ? QuickFightWords.PathSentence(walk, user) : null;
				ClearPreview();
				return;
			}
			PlayerReach reach = fight.Reach(selected, aimUnit, aimHex);
			if (reach == null)
			{
				return;
			}
			PlayerAbility card = turn.Ability(selected);
			bool atUnit = card?.atUnit ?? true;
			bool helps = card?.helps ?? false;
			bool fine = reach.aimed && reach.refusal == null;
			bool walkable = aimHex.HasValue && aimUnit < 0 && turn.walk.Contains(aimHex.Value) && atUnit;
			if (stage != null)
			{
				stage.Highlight(reach.range, fine ? reach.area : null, fine ? reach.aim : (BoardHex?)null, helps, me, reach.aimed && !fine ? reach.aim : (BoardHex?)null);
			}
			WalkPath path = walkable ? fight.PathTo(aimHex.Value) : fine && reach.walksFirst && aimUnit >= 0 ? fight.PathToUnit(selected, aimUnit) : null;
			ShowPath(path);
			hoverNote = reach.aimed && !fine && !walkable && (aimUnit >= 0 || !atUnit) ? QuickFightWords.Refusal(reach.refusal, selected, names, aimUnit, card, user) : null;
			hoverHint = fine && reach.walksFirst && aimUnit >= 0 ? QuickFightWords.WalkUpFirst(user, names.Unit(aimUnit), names.Ability(selected)) : walkable && path != null && path.Reaches ? QuickFightWords.PathSentence(path, user) : null;
			if (fine && (aimUnit >= 0 || !atUnit))
			{
				AskPreview(selected, aimUnit, aimUnit >= 0 ? null : aimHex);
			}
			else
			{
				ClearPreview();
			}
		}

		/// <summary>Whether a unit standing (or a rock) takes a hex, so no walk ends on it.</summary>
		private bool Taken(BoardHex hex)
		{
			QuickFight fight = session.Fight;
			return fight != null && (fight.Units.Any(u => !u.dead && !u.gone && u.hex == hex) || (fight.Setup.rocks?.Contains(hex) ?? false));
		}

		/// <summary>Draws a walk's path on the stage as the game draws it (StudioStage.ShowPath), with a chip on the hex it ends on saying the hexes it costs; null: none.</summary>
		private void ShowPath(WalkPath walk)
		{
			shownPath = walk;
			StudioStage stage = player?.Stage;
			Clear(chips, "Path chip");
			if (stage == null)
			{
				return;
			}
			if (walk == null || walk.steps.Count == 0 && walk.beyond.Count == 0)
			{
				stage.ClearPath();
				return;
			}
			stage.ShowPath(walk.from, walk.steps, walk.beyond);
			if (walk.Reaches && walk.Cost > 0)
			{
				Chip("Path chip", QuickFightWords.PathChip(walk), null, walk.End, "onBackground");
			}
		}

		/// <summary>Asks for what the picked ability would do aimed at a unit (an index, -1: none) or a hex (QuickFight.Preview), shown at once when worked out before for the fight as it stands, else worked out a cast a frame (WorkOnPreview); its chance to hit read now.</summary>
		private void AskPreview(string ability, int target, BoardHex? hex)
		{
			QuickFight fight = session.Fight;
			string key = fight.Calls.ToString(CultureInfo.InvariantCulture) + "|" + ability + "|" + target.ToString(CultureInfo.InvariantCulture) + "|" + (hex.HasValue ? hex.Value.ToString() : "");
			if (previewing != null && previewing.key == key)
			{
				return;
			}
			ClearPreview();
			previewing = new PreviewWork { key = key, ability = ability, target = target, hex = hex, calls = fight.Calls, chance = target >= 0 ? fight.HitChance(ability, target) : null };
			if (previews.TryGetValue(key, out FightPreview done))
			{
				previewing.done = true;
				ShowPreview(done, previewing.chance);
			}
		}

		/// <summary>Works out one more cast of the preview asked for (the fight's own rolls first, then every roll at its least, then at its most), shown as soon as the first is in and widened to a range as the others come; dropped when the fight moved on since.</summary>
		private void WorkOnPreview()
		{
			PreviewWork work = previewing;
			QuickFight fight = session.Fight;
			if (work == null || work.done || !Waiting)
			{
				return;
			}
			if (fight.Calls != work.calls)
			{
				ClearPreview();
				return;
			}
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
			List<UnitOutcome> run = fight.PreviewOnce(work.ability, work.target, work.hex, (PreviewRolls)work.runs.Count);
			work.ms += watch.Elapsed.TotalMilliseconds;
			if (run != null)
			{
				work.runs.Add(run);
			}
			work.done = run == null || work.runs.Count >= 3;
			if (work.runs.Count == 0)
			{
				return;
			}
			FightPreview preview = FightPreview.Of(work.ability, work.target, work.hex, work.runs);
			if (work.done)
			{
				previews[work.key] = preview;
				Debug.Log("STUDIO_QUICKFIGHT preview of " + work.ability + " on " + (work.target >= 0 ? work.target.ToString(CultureInfo.InvariantCulture) : work.hex.ToString()) + ": " + work.runs.Count + " casts on copies of the fight in " + work.ms.ToString("F0", CultureInfo.InvariantCulture) + " ms, " + fight.Calls + " calls played again each");
			}
			ShowPreview(preview, work.chance);
		}

		/// <summary>Finishes the preview asked for at once (every cast still to work out) and returns it, or null when none is asked for or it can't be worked out.</summary>
		public FightPreview FinishPreview()
		{
			for (int i = 0; i < 3 && previewing != null && !previewing.done; i++)
			{
				WorkOnPreview();
			}
			return shownPreview;
		}

		/// <summary>Shows a preview: a chip over each unit it touches (its damage or healing, a range when the rolls change it, its armor's part, a defeat, and for the unit aimed at its chance to miss and to be dodged), and the status line's sentence for it.</summary>
		private void ShowPreview(FightPreview preview, (float hit, float dodge)? chance)
		{
			shownPreview = preview;
			shownChance = chance;
			Clear(chips, "Preview chip");
			foreach (UnitPreview unit in preview.units)
			{
				bool aimed = unit.unit == preview.target;
				Chip("Preview chip", QuickFightWords.PreviewChip(unit, aimed ? chance : null, id => names.Shows(id) ? names.Status(id) : null), unit.unit, default, unit.DamageMost > 0.001f ? "error" : "ok");
			}
			previewNote = QuickFightWords.PreviewSentence(preview, names.Ability(preview.ability), names, preview.target >= 0 ? chance : null);
			UpdateStatus();
		}

		/// <summary>Takes the preview away (its chips and its sentence) and stops working one out.</summary>
		private void ClearPreview()
		{
			previewing = null;
			shownPreview = null;
			shownChance = null;
			if (previewNote != null)
			{
				previewNote = null;
				UpdateStatus();
			}
			Clear(chips, "Preview chip");
		}

		/// <summary>Forgets every preview worked out and the walk drawn (the fight started again).</summary>
		private void ForgetLooks()
		{
			previews.Clear();
			ClearPreview();
			shownPath = null;
			player?.Stage?.ClearPath();
			Clear(chips, "Path chip");
			modsForIcons = null;
		}

		/// <summary>A chip on the stage's picture: over a unit (an index; over its bar: QuickFightChip) or on a hex (unit null), its words in a theme colour on the shade.</summary>
		private void Chip(string kind, string words, int? unit, BoardHex hex, string color)
		{
			StudioStage stage = player?.Stage;
			if (chips == null || stage == null)
			{
				return;
			}
			StageActor actor = unit.HasValue ? player.ActorOf(unit.Value) : null;
			if (unit.HasValue && actor == null)
			{
				return;
			}
			Image chip = Ui.Fill(chips, "shade", 0.9f, kind + " " + (unit.HasValue ? unit.Value.ToString(CultureInfo.InvariantCulture) : hex.ToString()));
			chip.raycastTarget = false;
			TextMeshProUGUI text = Ui.Text(chip.rectTransform, words, 18f, true, color, TextAlignmentOptions.Center);
			text.enableWordWrapping = false;
			text.richText = true;
			text.raycastTarget = false;
			Vector2 size = text.GetPreferredValues(words);
			Ui.Stretch(text.rectTransform, 8f, 3f, 8f, 3f);
			chip.rectTransform.sizeDelta = new Vector2(size.x + 16f, size.y + 6f);
			chip.gameObject.AddComponent<QuickFightChip>().Follow(stage, actor, actor != null ? player.BarOf(unit.Value) : null, hex);
		}

		/// <summary>Takes away the chips of a kind (their names start with it).</summary>
		private static void Clear(RectTransform holder, string kind)
		{
			if (holder == null)
			{
				return;
			}
			for (int i = holder.childCount - 1; i >= 0; i--)
			{
				GameObject child = holder.GetChild(i).gameObject;
				if (!child.name.StartsWith(kind, StringComparison.Ordinal))
				{
					continue;
				}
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

		/// <summary>Picks the ability of a key (1 to 5, the game's Skill1 to Skill5: the bar's first five) on the player's turn; one that can't be used now says why in the status line. Returns why not (FightRefusals), or null.</summary>
		public string Key(int number)
		{
			if (!Waiting)
			{
				return FightRefusals.NotYourTurn;
			}
			PlayerTurn turn = session.Fight.Turn;
			if (number < 1 || number > QuickFightActionBar.Keyed || number > turn.abilities.Count)
			{
				return FightRefusals.UnknownAbility;
			}
			PlayerAbility card = turn.abilities[number - 1];
			if (!card.usable)
			{
				Say(QuickFightWords.Refusal(FightRefusals.CannotUse, card.id, names, -1, card, names.Unit(turn.unit)), true);
				return FightRefusals.CannotUse;
			}
			Pick(card.id);
			return null;
		}

		/// <summary>Cancels an aim (Escape or a right click, as in the game): Walk or another ability picked goes back to the basic attack, and the stage's aim, path and preview go until the pointer moves again.</summary>
		public void CancelAim()
		{
			if (!Waiting)
			{
				return;
			}
			endArmedAt = -1;
			walking = false;
			selected = null;
			said = null;
			note = null;
			hoverKey = null;
			hoverNote = null;
			hoverHint = null;
			ClearTints();
			lastMouse = Input.mousePosition;
			FillCards();
			UpdateStatus();
		}

		/// <summary>The keys and the right click on the player's turn, as the game's controls have them: 1 to 5 pick the bar's abilities, E (Space or Enter too) ends the turn, Escape or a right click cancels an aim (or closes a portrait's menu first); none while a dialog or the file picker holds the keys.</summary>
		private void Keys()
		{
			if (app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys || Typing())
			{
				return;
			}
			bool cancel = Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1);
			if (cancel && pickingHex)
			{
				CancelHexPick();
				return;
			}
			if (cancel && turnBar != null && turnBar.MenuOf >= 0)
			{
				turnBar.Close();
				return;
			}
			if (!Waiting)
			{
				return;
			}
			if (cancel)
			{
				CancelAim();
				return;
			}
			for (int i = 0; i < QuickFightActionBar.Keyed; i++)
			{
				if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
				{
					Key(i + 1);
					return;
				}
			}
			if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
			{
				PressEndTurn();
			}
		}

		/// <summary>Whether a field of the page (the tools' health or turns, a picker's search) has the keyboard, or had it last frame (Enter, which takes what is typed, leaves the field before the page reads its keys), so the fight's keys leave what is typed alone.</summary>
		private bool Typing()
		{
			GameObject picked = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField field = picked != null ? picked.GetComponent<TMP_InputField>() : null;
			if (field != null && (field.isFocused || field.wasCanceled))
			{
				typedUntil = Time.frameCount + 1;
				return true;
			}
			return Time.frameCount <= typedUntil;
		}

		/// <summary>Leaves no button of the page selected after a click, so Enter (the event system's Submit) never presses the last one clicked again while it ends the turn.</summary>
		private void KeepButtonsUnselected()
		{
			EventSystem events = EventSystem.current;
			GameObject picked = events != null ? events.currentSelectedGameObject : null;
			if (picked != null && app != null && app.Dialog == null && picked.GetComponent<Button>() != null)
			{
				events.SetSelectedGameObject(null);
			}
		}

		/// <summary>A preview being worked out: what it is of (its key, the fight's calls when asked), the casts made so far, the chance to hit read when asked, the time it took, and whether it is done.</summary>
		private sealed class PreviewWork
		{
			public string key;

			public string ability;

			public int target;

			public BoardHex? hex;

			public int calls;

			public (float hit, float dodge)? chance;

			public readonly List<List<UnitOutcome>> runs = new List<List<UnitOutcome>>();

			public double ms;

			public bool done;
		}

		private void ClearTints()
		{
			player?.Stage?.ClearHighlights();
			ShowPath(null);
			ClearPreview();
		}

		private void Hover()
		{
			if (pickingHex && picture != null && player?.Stage != null)
			{
				HoverHex();
				return;
			}
			if (!Waiting || picture == null || player?.Stage == null)
			{
				return;
			}
			Vector3 mouse = Input.mousePosition;
			if (mouse == lastMouse)
			{
				return;
			}
			lastMouse = mouse;
			Vector2? viewport = StudioStage.ViewportPoint(picture.rectTransform, mouse, null);
			string key = "none";
			int aimUnit = -1;
			BoardHex? aimHex = null;
			if (viewport.HasValue)
			{
				StagePick pick = player.Stage.Pick(viewport.Value);
				int unit = player.UnitOf(pick.actor);
				if (unit >= 0 && !walking)
				{
					aimUnit = unit;
					key = "u" + unit;
				}
				else if (pick.onBoard)
				{
					aimHex = pick.hex;
					key = "h" + pick.hex;
				}
			}
			key += "|" + selected + "|" + walking;
			if (key == hoverKey)
			{
				return;
			}
			hoverKey = key;
			Tint(aimUnit, aimHex);
		}

		/// <summary>While a hex is picked for a unit to add: the hex under the pointer lit (in the error colour when a unit or a rock is on it).</summary>
		private void HoverHex()
		{
			Vector3 mouse = Input.mousePosition;
			if (mouse == lastMouse)
			{
				return;
			}
			lastMouse = mouse;
			Vector2? viewport = StudioStage.ViewportPoint(picture.rectTransform, mouse, null);
			StagePick pick = viewport.HasValue ? player.Stage.Pick(viewport.Value) : default;
			if (!viewport.HasValue || !pick.onBoard)
			{
				player.Stage.ClearHighlights();
				return;
			}
			bool taken = (session.Fight?.Units ?? new List<FightUnitState>()).Any(u => !u.dead && !u.gone && u.hex == pick.hex) || (session.Fight?.Setup.rocks ?? new List<BoardHex>()).Contains(pick.hex);
			player.Stage.Highlight(null, null, taken ? (BoardHex?)null : pick.hex, true, null, taken ? pick.hex : (BoardHex?)null);
		}

		private void Clicked(PointerEventData click)
		{
			if (pickingHex && player?.Stage != null && click.button == PointerEventData.InputButton.Left)
			{
				Vector2? at = StudioStage.ViewportPoint(picture.rectTransform, click.position, click.pressEventCamera);
				StagePick picked = at.HasValue ? player.Stage.Pick(at.Value) : default;
				if (at.HasValue && picked.onBoard)
				{
					pickingHex = false;
					AddUnit(hexUnit, hexAlly, picked.hex, hexName);
				}
				return;
			}
			if (!Waiting || player?.Stage == null || click.button != PointerEventData.InputButton.Left)
			{
				return;
			}
			Vector2? viewport = StudioStage.ViewportPoint(picture.rectTransform, click.position, click.pressEventCamera);
			if (!viewport.HasValue)
			{
				return;
			}
			StagePick pick = player.Stage.Pick(viewport.Value);
			int unit = player.UnitOf(pick.actor);
			if (unit < 0 && pick.onBoard)
			{
				StageActor standing = player.Stage.ActorAt(pick.hex);
				unit = standing != null && !standing.Dead ? player.UnitOf(standing) : -1;
			}
			if (unit >= 0 || pick.onBoard)
			{
				Order(unit, pick.onBoard ? pick.hex : (BoardHex?)null);
			}
		}

		/// <summary>Does what a click on the stage does while the player's turn waits: on a unit (an index, -1: none) uses the picked ability on it (one aimed at hexes at its hex, as the game aims it); on an empty hex the unit can walk to walks there (unless the picked ability is aimed at hexes); on another hex aims an ability aimed at hexes there. Returns why not (FightRefusals, also said in the status line), or null when the order was taken.</summary>
		public string Order(int unit, BoardHex? hex)
		{
			QuickFight fight = session.Fight;
			if (!Waiting)
			{
				return Ordered(FightRefusals.NotYourTurn, null);
			}
			PlayerTurn turn = fight.Turn;
			if (unit >= 0 && !walking && selected != null)
			{
				return Ordered(fight.Use(selected, unit), selected, unit);
			}
			if (!hex.HasValue)
			{
				return Ordered(FightRefusals.WrongTarget, selected);
			}
			if (turn.walk.Contains(hex.Value) && (walking || selected == null || (turn.Ability(selected)?.atUnit ?? true)))
			{
				return Ordered(fight.Walk(hex.Value), null);
			}
			if (!walking && selected != null && !(turn.Ability(selected)?.atUnit ?? true))
			{
				return Ordered(fight.UseAt(selected, hex.Value), selected);
			}
			return Ordered(FightRefusals.CantWalk, null);
		}

		private string Ordered(string refusal, string ability, int target = -1)
		{
			if (refusal != null)
			{
				PlayerTurn turn = session.Fight?.Turn;
				Say(QuickFightWords.Refusal(refusal, ability, names, target, turn?.Ability(ability), turn != null ? names.Unit(turn.unit) : ""), true);
				return refusal;
			}
			said = null;
			note = null;
			hoverKey = null;
			hoverNote = null;
			hoverHint = null;
			ClearTints();
			StudioEvents.Raise("quick_fight.ordered", ("ability", ability ?? ""));
			player?.Ordered();
			player?.Resume();
			FillCards();
			FillControls();
			UpdateStatus();
			return null;
		}

		private void TogglePause()
		{
			if (player == null)
			{
				return;
			}
			if (player.Paused)
			{
				player.Resume();
			}
			else
			{
				player.Paused = true;
			}
			FillControls();
			UpdateStatus();
		}

		private void StepTurn()
		{
			player?.Step();
			FillControls();
			UpdateStatus();
		}

		/// <summary>Plays at another speed (1: the game's).</summary>
		public void SetSpeed(float value)
		{
			speed = value;
			if (player != null)
			{
				player.Speed = value;
			}
			FillControls();
		}

		/// <summary>Starts the fight again with the same seed.</summary>
		public void Restart()
		{
			Start(QuickFightRestarts.Again);
		}

		private void NewSeed()
		{
			int seed = session.Seed;
			System.Random random = new System.Random(seed * 31 + session.Starts);
			while (seed == session.Seed)
			{
				seed = random.Next(1, 100000);
			}
			session.Seed = seed;
			Start(QuickFightRestarts.NewSeed);
		}

		private void Start(string why)
		{
			try
			{
				session.Start(why);
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_QUICKFIGHT the fight couldn't be started: " + exception);
				Say(StudioText.Get("quick_fight.status.broken", ("why", exception.Message)), true);
				return;
			}
			if (player != null)
			{
				player.Resume();
			}
			Restarted();
		}

		/// <summary>Opens the testing tools' card on a unit (an index; -1: the unit whose turn it is), or closes it when open on none given.</summary>
		public void ToggleTools(int unit = -1)
		{
			if (tools == null)
			{
				return;
			}
			turnBar?.Close();
			if (tools.Open && unit < 0)
			{
				CloseTools();
				return;
			}
			tools.Show(true, unit);
			if (happenedSize != null)
			{
				happenedSize.preferredHeight = HappenedLeast;
			}
			FillUnits(player != null && player.Shown != null ? player.Now() : session.Fight?.Units ?? new List<FightUnitState>(), player?.Playing?.actor ?? -1);
			FillSummary();
			RelayoutSide();
		}

		/// <summary>Closes the testing tools' card (a unit's hex being picked forgotten).</summary>
		public void CloseTools()
		{
			CancelHexPick();
			tools?.Show(false);
			if (happenedSize != null)
			{
				happenedSize.preferredHeight = HappenedLeast * 2f;
			}
			FillUnits(player != null && player.Shown != null ? player.Now() : session.Fight?.Units ?? new List<FightUnitState>(), player?.Playing?.actor ?? -1);
			FillSummary();
			RelayoutSide();
		}

		/// <summary>Uses a testing tool (use: a QuickFight's or the session's, giving why not, or null when done) on a unit (its name, a status's id and a level for the refusal's words): refused, why says so in the status line (and is returned in words); done, the previews worked out before forgotten, the fight played on from its tool beat (said in What happened and the status line as the stage plays it; outside Play at once).</summary>
		public string UseTool(Func<string> use, string unit = "", string status = "", int level = 0, bool refill = true)
		{
			string refused = session.Fight == null ? FightToolRefusals.Over : use();
			if (refused != null)
			{
				string words = QuickFightWords.ToolRefusal(refused, unit, string.IsNullOrEmpty(status) ? "" : names.Status(status), level);
				Say(words, true);
				if (refill)
				{
					tools?.Fill();
				}
				return words;
			}
			previews.Clear();
			ClearPreview();
			hoverKey = null;
			ClearTints();
			player?.Ordered();
			if (player == null || !player.isActiveAndEnabled)
			{
				TakeBeatsHere();
			}
			if (refill)
			{
				tools?.Fill();
			}
			else if (tools != null)
			{
				tools.Stale = true;
			}
			FillCards();
			UpdateStatus();
			return null;
		}

		/// <summary>Outside Play (no stage playing them), the beats the tools and live changes closed said in What happened at once, the last tool's in the status line.</summary>
		private void TakeBeatsHere()
		{
			QuickFight fight = session.Fight;
			foreach (FightBeat beat in fight?.TakeOutside() ?? new List<FightBeat>())
			{
				AddEntry(QuickFightWords.Entry(beat, names));
				SayTool(beat);
				lastBeat = beat.number;
			}
			if (fight != null)
			{
				FillUnits(fight.Units, -1);
			}
		}

		/// <summary>Says a tool's beat in the status line ("Tools: Orc Warrior 1's health set to 3"; a live change's: applied in place).</summary>
		private void SayTool(FightBeat beat)
		{
			if (beat.kind == FightBeatKinds.Tool)
			{
				FeedEntry entry = QuickFightWords.Entry(beat, names);
				if (entry != null)
				{
					Say(entry.Heading, false);
				}
			}
			else if (beat.kind == FightBeatKinds.Live)
			{
				Say(StudioText.Get("quick_fight.status.changed_in_place"), false);
			}
		}

		/// <summary>Adds a unit (by id; its name for the words, null: worked out) on the player's side or the enemies', on a hex (null: a free one, QuickFightSession.FreeHex); returns why not in words, or null.</summary>
		public string AddUnit(string unit, bool ally, BoardHex? hex, string name = null)
		{
			pickingHex = false;
			if (string.IsNullOrEmpty(unit))
			{
				tools?.OpenPicker(QuickFightToolsPanel.UnitPicker);
				string pick = StudioText.Get("quick_fight.tools.why.pick_first");
				Say(pick, true);
				return pick;
			}
			BoardHex? at = hex ?? session.FreeHex(ally);
			string shown = name ?? names.Plain(unit);
			if (!at.HasValue)
			{
				string full = StudioText.Get("quick_fight.tools.why.full");
				Say(full, true);
				return full;
			}
			return UseTool(() => session.AddUnit(unit, ally, at.Value), shown);
		}

		/// <summary>Has the next click on the stage pick the hex a unit (by id, its name for the words) is added on (again: no longer); Escape or a right click cancels it.</summary>
		public void PickHex(string unit, bool ally, string name = null)
		{
			if (string.IsNullOrEmpty(unit))
			{
				tools?.OpenPicker(QuickFightToolsPanel.UnitPicker);
				return;
			}
			if (pickingHex)
			{
				CancelHexPick();
				return;
			}
			pickingHex = true;
			hexUnit = unit;
			hexAlly = ally;
			hexName = name;
			Say(StudioText.Get("quick_fight.status.pick_hex", ("unit", name ?? names.Plain(unit))), false);
			tools?.Fill();
		}

		private void CancelHexPick()
		{
			if (!pickingHex)
			{
				return;
			}
			pickingHex = false;
			player?.Stage?.ClearHighlights();
			said = null;
			tools?.Fill();
			UpdateStatus();
		}

		/// <summary>Puts the fight back at the start of the turn playing now (QuickFightSession.RestartTurn) and the stage and What happened with it; returns why not (FightToolRefusals, also said), or null.</summary>
		public string RestartTurn()
		{
			QuickFight fight = session.Fight;
			int whose = fight?.TurnStartUnit ?? -1;
			string name = whose >= 0 ? names.Unit(whose, fight.Units) : "";
			string refused = session.RestartTurn();
			if (refused != null)
			{
				Say(QuickFightWords.ToolRefusal(refused, name), true);
				return refused;
			}
			Rewound();
			return null;
		}

		/// <summary>The fight was put back at its turn's start: the previews, aim and looks forgotten, What happened told again from the fight's beats, the stage set up as its last beat left it, the restart said.</summary>
		private void Rewound()
		{
			shownRewinds = session.Rewinds;
			endArmedAt = -1;
			previews.Clear();
			ClearPreview();
			ForgetLooks();
			selected = null;
			walking = false;
			hoverKey = null;
			pickingHex = false;
			endSaid = false;
			ClearTints();
			turnBar?.Close();
			QuickFight fight = session.Fight;
			feed.Clear();
			foreach (FightBeat beat in fight.Beats)
			{
				FeedEntry entry = QuickFightWords.Entry(beat, names);
				if (entry != null)
				{
					feed.Add(entry);
				}
			}
			lastBeat = Math.Max(0, fight.Beats.Count - 1);
			if (player != null && player.Stage != null)
			{
				player.Begin(lastBeat);
				player.Resume();
			}
			else
			{
				fight.TakeOutside();
			}
			SayTool(fight.Beats[lastBeat]);
			if (root != null)
			{
				Refill();
			}
		}

		/// <summary>A change made in the program was applied to the fight in place (QuickFightSession.Refresh): the names read again from the content, the previews forgotten, the change said (the stage draws the units again as it plays the live beat; outside Play What happened says it at once).</summary>
		private void Refreshed()
		{
			shownRefreshes = session.Refreshes;
			names = new QuickFightNames(session.Content, OwnName);
			if (player != null)
			{
				player.Names = names;
			}
			modsForIcons = null;
			previews.Clear();
			ClearPreview();
			hoverKey = null;
			note = StudioText.Get("quick_fight.status.changed_in_place");
			if (player == null || !player.isActiveAndEnabled)
			{
				TakeBeatsHere();
			}
			if (root != null)
			{
				Refill();
			}
		}

		/// <summary>Opens Change the fight.</summary>
		public void ChangeFight()
		{
			turnBar?.Close();
			app.ShowDialog(new QuickFightSetupDialog(session, names, () =>
			{
				app.CloseDialog();
				session.ByHand.Clear();
				Start(QuickFightRestarts.Changed);
				app.Show(this);
			}));
		}

		private static void Clear(RectTransform rect)
		{
			if (rect == null)
			{
				return;
			}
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

	/// <summary>Keeps a number badge inside the hex an actor stands on (StudioStage.BadgeSpot) on the stage's picture as it walks, hidden while that hex is out of the picture (the camera zoomed in elsewhere).</summary>
	public sealed class QuickFightBadge : MonoBehaviour
	{
		private StudioStage stage;

		private StageActor actor;

		/// <summary>Follows this actor on this stage.</summary>
		public void Follow(StudioStage stage, StageActor actor)
		{
			this.stage = stage;
			this.actor = actor;
			LateUpdate();
		}

		private void LateUpdate()
		{
			if (stage == null || actor == null)
			{
				gameObject.SetActive(false);
				return;
			}
			Vector2 feet = stage.ViewportOf(StudioStage.BadgeSpot(actor.transform.position));
			CanvasGroup shown = GetComponent<CanvasGroup>();
			if (shown == null)
			{
				shown = gameObject.AddComponent<CanvasGroup>();
			}
			shown.alpha = feet.x >= 0f && feet.x <= 1f && feet.y >= 0f && feet.y <= 1f ? 1f : 0f;
			RectTransform rect = (RectTransform)transform;
			rect.anchorMin = feet;
			rect.anchorMax = feet;
			rect.anchoredPosition = Vector2.zero;
		}
	}

	/// <summary>Keeps a chip of the quick fight's aim on the stage's picture as the camera moves: over an actor (just above its bar, or its figure when it has none, so the bar stays seen) or hanging under a hex's middle (the walk's end, its mark left seen); hidden while that point is out of the picture.</summary>
	public sealed class QuickFightChip : MonoBehaviour
	{
		/// <summary>The gap kept over a unit's bar, in units of the drawing's plane.</summary>
		public const float OverBar = 0.08f;

		/// <summary>How far under a hex's middle a chip on it hangs (clear of the game's mark on the hex), in units of the drawing's plane.</summary>
		public const float BelowHex = 0.12f;

		private StudioStage stage;

		private StageActor actor;

		private StageBar bar;

		private BoardHex hex;

		/// <summary>Follows an actor (with its bar, or null) on this stage, or the hex when actor is null.</summary>
		public void Follow(StudioStage stage, StageActor actor, StageBar bar, BoardHex hex)
		{
			this.stage = stage;
			this.actor = actor;
			this.bar = bar;
			this.hex = hex;
			LateUpdate();
		}

		private void LateUpdate()
		{
			if (stage == null)
			{
				gameObject.SetActive(false);
				return;
			}
			Vector2 point;
			RectTransform rect = (RectTransform)transform;
			if (actor != null)
			{
				float top = bar != null && bar.Shown ? bar.Top : actor.Figure().max.y;
				point = stage.ViewportOf(new Vector2(actor.transform.position.x, top + OverBar));
				rect.pivot = new Vector2(0.5f, 0f);
			}
			else
			{
				point = stage.ViewportOf(stage.Center(hex) + new Vector2(0f, -BelowHex));
				rect.pivot = new Vector2(0.5f, 1f);
			}
			CanvasGroup shown = GetComponent<CanvasGroup>();
			if (shown == null)
			{
				shown = gameObject.AddComponent<CanvasGroup>();
				shown.blocksRaycasts = false;
				shown.interactable = false;
			}
			shown.alpha = point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f ? 1f : 0f;
			rect.anchorMin = point;
			rect.anchorMax = point;
			rect.anchoredPosition = Vector2.zero;
		}
	}

	/// <summary>Tells the quick fight page when its pieces go (the page shown changed), so its stage is hidden.</summary>
	public sealed class QuickFightHook : MonoBehaviour
	{
		/// <summary>Called when the pieces go.</summary>
		public Action Gone;

		private void OnDestroy()
		{
			Gone?.Invoke();
		}
	}
}
