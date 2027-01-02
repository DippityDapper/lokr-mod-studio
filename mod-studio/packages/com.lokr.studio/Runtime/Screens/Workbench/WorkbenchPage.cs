using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Characters;
using Lokr.Studio.Checks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The character workbench (design B): one screen where every change shows on the stage. Across the top the name (the id stays once saved), Hero or Enemy, the level shown, the problems pill (a short list, each with its fix), Save and Send to game; under it what is saved, the game's answers, Show in game (ShowInGameButton) and, while a game is connected, the note saying what the game refreshed of each change sent to it at once (LiveChanges, LiveNote), with its checkbox to pause; in the middle the stage (set up like a fight's start, WorkbenchPage.Stage: the character animating beside the units it is tried against, moved, added and taken off on it, a size guide, Bigger stage), with its body and animations on the left (a game unit's body or the modder's own art, kept live; each animation played on a click) and its stats on the right (steppers, bars beside Gerald and an average hero, what each means in a fight, each change shown on the stage); along the bottom its abilities as cards (a click shows the reach and plays the cast with what happened; Change, Edit, + New ability). Sections fold to their heading's line; unsaved changes stay with the character (WorkbenchSession) when switching screens and are asked about when leaving. Starting from a game unit's changes pill and Guide me are its ways-in part (WorkbenchPage.WaysIn).</summary>
	public sealed partial class WorkbenchPage : StudioPage, IModPage
	{
		/// <summary>The body panel's width.</summary>
		public const float LeftWidth = 290f;

		/// <summary>The stats panel's width (room for a meaning on one line).</summary>
		public const float RightWidth = 360f;

		/// <summary>The abilities strip's height when open (its cards one row, scrolling sideways when there are more than it shows).</summary>
		public const float StripHeight = 168f;

		private static bool bodyFolded;

		private static bool statsFolded;

		private static bool abilitiesFolded;

		private static bool moreStats;

		private static bool moreAnimations;

		private readonly WorkbenchSession session;

		private StudioApp app;

		private RectTransform root;

		private RectTransform top;

		private RectTransform left;

		private RectTransform right;

		private RectTransform bottom;

		private RectTransform problemsBox;

		private TextMeshProUGUI statusLeft;

		private RectTransform statusRow;

		private TextMeshProUGUI statusRight;

		private TextMeshProUGUI stageSubtitle;

		private TextMeshProUGUI caption;

		private ThemedButton guideButton;

		private ThemedButton againstButton;

		private WorkbenchStageView view;

		private WorkbenchOpponent opponent;

		private bool readied;

		private bool problemsOpen;

		private string selectedAnimation;

		private readonly Dictionary<string, Graphic> statRows = new Dictionary<string, Graphic>();

		/// <summary>The workbench for a character.</summary>
		public WorkbenchPage(WorkbenchSession session)
		{
			this.session = session;
		}

		/// <summary>The character on the workbench.</summary>
		public WorkbenchSession Session => session;

		/// <summary>The height of the status line under the top bar (its buttons and what is saved). The status line is two rows of fixed height: its buttons (Guide me, what's different, the hero's page; Undo, Redo, Show in game, Sounds, Words; giving way with "…" when a translation is long) with what is saved between them (the character's name or id shortened in its middle to the room left, NameInSentence, so "is saved" always shows), then its notes (the game's answers and why a button can't be used, the live note while a game is connected), each one line ending in "…".</summary>
		public const float StatusHeight = 38f;

		/// <summary>The height of the line of notes under it (the game's answers, why a button can't be used, the live note), one line whatever it says, so an answer coming or going never moves the panels under it (a longer one ends in "…").</summary>
		public const float NotesHeight = 34f;

		/// <summary>The top bar's height.</summary>
		public const float TopHeight = 48f;

		/// <summary>The narrowest a status line's button gets when the line is short of room (a long translation), its label then ending in "…", so every button stays in the window.</summary>
		public const float StatusButtonLeast = 76f;

		/// <summary>The gap between the workbench's rows.</summary>
		public const float RowGap = 6f;

		private RectTransform middle;

		private LiveNote liveNote;

		/// <summary>The note on its live changes in the running game (shown while one is connected).</summary>
		public LiveNote LiveInGame => liveNote;

		/// <summary>The stage view, or null outside Play mode.</summary>
		public WorkbenchStageView View => view;

		/// <summary>What the bar says: the character's name.</summary>
		public override string Title => StudioText.Get("workbench.title", ("name", NameOf(session)));

		/// <summary>The character's mod's folder.</summary>
		public string ModRoot => session.ModRoot;

		/// <summary>A character's name as the workbench shows it: its English name, else its id.</summary>
		public static string NameOf(WorkbenchSession session)
		{
			string name = session.Draft.Name.InEnglish;
			return string.IsNullOrWhiteSpace(name) ? session.Draft.Id : name;
		}

		/// <summary>A unit or hero id of a mod as the live notes name it: the character open on the workbench this session that it is (its name there, saved or not: A8-05, a new character kept unsaved was named by its id), else its name in the content, else the game's name for the unit or the roster's hero; null when none knows it.</summary>
		public static string LiveName(string modRoot, StudioContent content, string id)
		{
			WorkbenchSession open = string.IsNullOrEmpty(modRoot) ? null : WorkbenchSession.Having(modRoot, id);
			return open != null ? NameOf(open) : LiveNote.NameIn(content, id) ?? GameNames.Unit(id, null) ?? GameNames.HeroById(id);
		}

		/// <summary>Gives a button another kind's face (a toggle's on and off).</summary>
		public static void Face(ThemedButton button, ButtonKind kind)
		{
			if (button == null)
			{
				return;
			}
			string role = kind == ButtonKind.Primary ? "button_primary" : kind == ButtonKind.Danger ? "button_danger" : kind == ButtonKind.Go ? "button_go" : "button";
			button.normalSprite = StudioTheme.Current.SpriteOf(role);
			button.pressedSprite = StudioTheme.Current.SpriteOf(role + "_pressed");
			button.labelColor = StudioTheme.Current.ColorOf(kind == ButtonKind.Plain ? "text" : "onBackground");
			button.image.sprite = button.interactable ? button.normalSprite : button.disabledSprite;
			if (button.interactable)
			{
				button.label.color = button.labelColor;
			}
		}

		/// <summary>Lays the workbench out over the page and its margins (it needs the window's width), reading the content and making the stage the first time.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			pagePanel = page;
			rolePopLayer = null;
			root = Ui.Stretch(Ui.Node("Workbench", page), 24f - StudioApp.PageMargin, -10f, 24f - StudioApp.PageMargin, -18f);
			root.gameObject.AddComponent<DockRecheck>().Changed = () =>
			{
				if (dockClear > 0f)
				{
					DockLayout();
				}
			};
			VerticalLayoutGroup column = root.gameObject.AddComponent<VerticalLayoutGroup>();
			column.spacing = RowGap;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			WorkbenchHook hook = root.gameObject.AddComponent<WorkbenchHook>();
			root.gameObject.AddComponent<WorkbenchKeys>().Page = this;
			RectTransform built = root;
			session.Changed -= OnChanged;
			session.Changed += OnChanged;
			session.GameChecked -= OnGameChecked;
			session.GameChecked += OnGameChecked;
			session.RecheckGame();
			Action followed = () =>
			{
				if (root != null)
				{
					UpdateTop();
					UpdateStatus();
				}
			};
			hook.Gone = () =>
			{
				if (app.Link != null)
				{
					app.Link.ConnectionChanged -= followed;
					app.Link.StateChanged -= followed;
					app.Link.ContextChanged -= followed;
				}
				if (root == built)
				{
					session.Changed -= OnChanged;
					session.GameChecked -= OnGameChecked;
				}
			};
			if (!readied)
			{
				readied = true;
				try
				{
					session.Ready();
				}
				catch (Exception exception)
				{
					Debug.LogError("STUDIO_WORKBENCH the content couldn't be read: " + exception);
				}
			}
			opponent = WorkbenchOpponent.Of(session.Content, session.Source, session.Opponent);
			top = Ui.Row(root, 10f, null, "Top").GetComponent<RectTransform>();
			Ui.Size(top, height: TopHeight);
			VerticalLayoutGroup statusLines = Ui.Column(root, 0f, null, "Status lines");
			statusRow = (RectTransform)statusLines.transform;
			HorizontalLayoutGroup status = Ui.Row(statusLines.transform, 12f, Ui.Pad(4, 0, 0, 0), "Status");
			LayoutElement statusSize = Ui.Size(status, height: StatusHeight);
			statusSize.minHeight = StatusHeight;
			heroSectionButton = UiAnchors.Register("workbench.hero", WorkbenchUi.Small(status.transform, StudioText.Get("workbench.hero_section"), () => app.Show(new HeroPage(session)), ButtonKind.Plain, 120f, 34f));
			heroSectionButton.name = "Hero section";
			statusLeft = Ui.Text(status.transform, "", WorkbenchUi.NoteSize, false, "onBackgroundMuted", TextAlignmentOptions.MidlineLeft);
			statusLeft.gameObject.name = "Saved state";
			statusLeft.enableWordWrapping = false;
			statusLeft.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(statusLeft, 0f, flexibleWidth: 1f).minWidth = 0f;
			ThemedButton writingIn = WritingSwitch.Build(status.transform, app, session.ModRoot, StatusHeight - 2f);
			HistoryButtons(status.transform);
			HorizontalLayoutGroup notes = Ui.Row(statusLines.transform, 12f, Ui.Pad(4, 0, 0, 0), "Status notes");
			LayoutElement notesSize = Ui.Size(notes, height: NotesHeight);
			notesSize.minHeight = NotesHeight;
			statusRight = Ui.Text(notes.transform, "", WorkbenchUi.NoteSize, false, "onBackground", TextAlignmentOptions.MidlineRight);
			statusRight.gameObject.name = "Answer";
			statusRight.enableWordWrapping = false;
			statusRight.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(statusRight, flexibleWidth: 1f).minWidth = 0f;
			showInGame = ShowInGameButton.ForCharacter(status.transform, app, () => ShowInGame.Of(session), statusRight, StatusHeight - 2f);
			showInGame.Changed = UpdateStatus;
			showInGame.SaidBeside = reason => (app.Link == null || !app.Link.Connected) && statusRight.text == SendProblem();
			ThemedButton sounds = UiAnchors.Register("workbench.sounds", WorkbenchUi.Small(status.transform, StudioText.Get("sounds.open"), () => OpenSounds(), ButtonKind.Plain, 84f, StatusHeight - 2f));
			sounds.name = "Sounds";
			ThemedButton words = UiAnchors.Register("workbench.words", WorkbenchUi.Small(status.transform, StudioText.Get("words.open"), () => OpenWords(null), ButtonKind.Plain, 84f, StatusHeight - 2f));
			words.name = "Words";
			WorkbenchUi.Yielding(status.transform, StatusButtonLeast);
			liveNote = LiveNote.Build(notes.transform, app, session.ModRoot, id => session.Is(id) ? NameOf(session) : LiveName(session.ModRoot, session.Content, id), id => (session.Is(id) ? session : WorkbenchSession.Having(session.ModRoot, id))?.RosterNews() ?? LiveRosterNews.Updated, () => NameOf(session), false, OtherLevelInFight);
			HorizontalLayoutGroup middle = Ui.Row(root, 12f, null, "Middle");
			middle.childForceExpandHeight = true;
			middle.childAlignment = TextAnchor.UpperLeft;
			Ui.Size(middle, flexibleHeight: 1f);
			this.middle = (RectTransform)middle.transform;
			left = Ui.Node("Left", middle.transform);
			Ui.Size(left, LeftWidth, flexibleHeight: 1f).minWidth = LeftWidth;
			BuildCentre(middle.transform);
			right = Ui.Node("Right", middle.transform);
			Ui.Size(right, RightWidth, flexibleHeight: 1f).minWidth = RightWidth;
			ShowColumns();
			bottom = Ui.Node("Bottom", root);
			problemsBox = Ui.Node("Problems", root);
			problemsBox.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			FillTop();
			FillBody();
			FillStats();
			FillAbilities();
			FillProblems();
			UpdateStatus();
			if (app.Link != null)
			{
				app.Link.ConnectionChanged += followed;
				app.Link.StateChanged += followed;
				app.Link.ContextChanged += followed;
			}
			StartStage();
			BuildWaysIn(status.transform);
			PlaceSavedState(status, notes);
			HeadingWrap.On(status, new Component[] { writingIn, undoButton, redoButton, showInGame.Button, sounds, words }, StatusHeight, null);
		}

		/// <summary>The least room what is saved keeps at the notes line's left beside a long answer, in canvas units.</summary>
		public const float SavedStateLeast = 220f;

		/// <summary>The most room what is saved takes before a long answer beside it gets the rest, in canvas units (a longer sentence shortens the name in its middle).</summary>
		public const float SavedStateMost = 560f;

		/// <summary>Puts what is saved at the notes line's left, a line of its own under the buttons (AR-04: between the buttons it had too little room for ordinary names), the buttons' line keeping a gap in its place so Undo to Words stay at its right end; the game's answers and the live note share the notes line with it, at its right, each with the width its words need while the line has it, and giving way in turn when it hasn't (NotesShare).</summary>
		private void PlaceSavedState(HorizontalLayoutGroup status, HorizontalLayoutGroup notes)
		{
			int at = statusLeft.transform.GetSiblingIndex();
			statusLeft.transform.SetParent(notes.transform, false);
			statusLeft.transform.SetSiblingIndex(0);
			statusLeft.alignment = TextAlignmentOptions.MidlineLeft;
			LayoutElement size = statusLeft.GetComponent<LayoutElement>();
			size.flexibleWidth = 1f;
			size.minWidth = SavedStateLeast;
			Ui.Space(status.transform).SetSiblingIndex(at);
			NotesShare share = notes.gameObject.AddComponent<NotesShare>();
			share.Saved = statusLeft;
			share.Answer = statusRight;
			share.Within = root;
			share.AnswerName = () => NameOf(session);
			share.Note = liveNote;
			UpdateStatus();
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

		private ThemedButton heroButton;

		private ThemedButton enemyButton;

		private ThemedButton pillButton;

		private string pillWhole;

		private ThemedButton saveButton;

		private ThemedButton sendButton;

		/// <summary>Whether Save was clicked and its save is still to run (on the frame after its words are drawn, StudioFrames.AfterDrawn): Save says Saving… and is greyed.</summary>
		private bool saving;

		/// <summary>When Send to game was clicked while it still works on it (saving, then waiting for the game's answer), else a negative number: Send is greyed meanwhile, for at most SendingSeconds.</summary>
		private float sendingSince = -1f;

		/// <summary>The longest Send to game stays greyed waiting for the game's answer, in seconds (a game that never answers doesn't keep it off).</summary>
		public const float SendingSeconds = 10f;

		/// <summary>How long after a click that sent a second click on Send to game is the same double click and sends nothing, in seconds (the game may have answered the first already).</summary>
		public const float DoubleClickSeconds = 0.5f;

		/// <summary>When the last click on Send to game that sent came (Time.realtimeSinceStartup), else a negative number.</summary>
		private float sendClickedAt = -10f;

		private ShowInGameButton showInGame;

		private ThemedButton heroSectionButton;

		private readonly List<ThemedButton> levelButtons = new List<ThemedButton>();

		private void FillTop()
		{
			Clear(top);
			levelButtons.Clear();
			HorizontalLayoutGroup row = top.GetComponent<HorizontalLayoutGroup>();
			row.childAlignment = TextAnchor.MiddleLeft;
			row.spacing = 8f;
			ThemedButton back = UiAnchors.Register("page.back", WorkbenchUi.Small(top, "", Leave, ButtonKind.Plain, TopHeight - 2f, TopHeight - 2f));
			back.name = "Back";
			Image arrow = Ui.Image(back.transform, "arrow_left", StudioTheme.Current.ColorOf("text"), "Arrow");
			arrow.raycastTarget = false;
			Ui.Stretch(arrow.rectTransform, 13f, 12f, 13f, 14f);
			TMP_InputField name = Ui.TextField(top, StudioText.Get("workbench.name_hint"), session.Draft.Name.InEnglish ?? "", null);
			name.name = "Name";
			Ui.Size(name, 280f, TopHeight - 2f, 1f).minWidth = 200f;
			name.onEndEdit.AddListener(text => session.Rename(text.Trim()));
			heroButton = WorkbenchUi.Small(top, CharacterWords.Kind(CharacterKind.Hero), () => session.SetKind(CharacterKind.Hero), ButtonKind.Plain, 84f, TopHeight - 2f);
			enemyButton = WorkbenchUi.Small(top, CharacterWords.Kind(CharacterKind.Enemy), () => session.SetKind(CharacterKind.Enemy), ButtonKind.Plain, 84f, TopHeight - 2f);
			TextMeshProUGUI levelWord = Ui.Text(top, StudioText.Get("workbench.level"), WorkbenchUi.RowSize, true, "onBackground", TextAlignmentOptions.MidlineRight);
			levelWord.enableWordWrapping = false;
			Ui.Size(levelWord).minWidth = levelWord.preferredWidth;
			for (int i = 0; i < CharacterIds.MaxLevels; i++)
			{
				int level = i;
				ThemedButton button = WorkbenchUi.Small(top, (i + 1).ToString(CultureInfo.InvariantCulture), () => session.ShowLevel(level), ButtonKind.Plain, 46f, TopHeight - 2f);
				button.name = "Level " + (i + 1).ToString(CultureInfo.InvariantCulture);
				levelButtons.Add(button);
			}
			Ui.Space(top);
			pillButton = WorkbenchUi.Small(top, "", ToggleProblems, ButtonKind.Plain, 120f, TopHeight - 2f);
			pillButton.name = "Problems pill";
			UiAnchors.Register("workbench.problems", pillButton);
			Ui.Tooltip(pillButton, () => pillButton != null && pillButton.label.text != pillWhole ? pillWhole : null);
			saveButton = WorkbenchUi.Small(top, StudioText.Get("workbench.save"), Save, ButtonKind.Primary, 110f, TopHeight - 2f);
			saveButton.name = "Save";
			UiAnchors.Register("workbench.save", saveButton);
			Ui.WhyDisabled(saveButton, () => StudioText.Get("common.nothing_to_save"));
			sendButton = WorkbenchUi.Small(top, StudioText.Get("workbench.send"), SendClicked, ButtonKind.Go, 150f, TopHeight - 2f);
			sendButton.name = "Send";
			UiAnchors.Register("workbench.send", sendButton);
			Ui.WhyDisabled(sendButton, SendWhy);
			UpdateTop();
		}

		/// <summary>Brings the top bar up to date without laying it out again: Hero or Enemy, the level shown (levels an enemy hasn't yet muted), the problems pill, Save (Saved when nothing changed) and Send to game.</summary>
		private void UpdateTop()
		{
			if (heroButton == null)
			{
				return;
			}
			bool hero = session.Draft.Kind == CharacterKind.Hero;
			heroSectionButton.gameObject.SetActive(hero);
			Face(heroButton, hero ? ButtonKind.Primary : ButtonKind.Plain);
			Face(enemyButton, hero ? ButtonKind.Plain : ButtonKind.Primary);
			for (int i = 0; i < levelButtons.Count; i++)
			{
				Face(levelButtons[i], i == session.Level ? ButtonKind.Primary : ButtonKind.Plain);
				if (i >= session.Draft.Levels.Count)
				{
					levelButtons[i].labelColor = StudioTheme.Current.ColorOf("muted");
					levelButtons[i].label.color = levelButtons[i].labelColor;
				}
			}
			List<CharacterProblem> problems = WorkbenchWords.Listed(session.Problems(), session.Draft.Body);
			pillWhole = WorkbenchWords.Pill(problems);
			Relabel(pillButton, pillButton.label.GetPreferredValues(pillWhole).x + 26f > PillMost ? WorkbenchWords.PillShort(problems) : pillWhole, 120f, PillMost);
			bool errors = problems.Any(p => p.Severity == ProblemSeverity.Error);
			bool warnings = problems.Any(p => p.Severity == ProblemSeverity.Warning);
			pillButton.labelColor = StudioTheme.Current.ColorOf(errors ? "error" : warnings ? "text" : "ok");
			pillButton.label.color = pillButton.labelColor;
			saveButton.interactable = session.Unsaved && !saving;
			Relabel(saveButton, saving ? StudioText.Get("workbench.saving") : session.Unsaved ? StudioText.Get("workbench.save") : StudioText.Get("workbench.saved"), SaveWidth(saveButton));
			Face(saveButton, session.Unsaved || saving ? ButtonKind.Primary : ButtonKind.Plain);
			sendButton.interactable = SendProblem() == null && !Sending;
			showInGame?.Refresh();
			UpdateHistory();
		}

		/// <summary>The widest the opponent's button gets (a longer name is shortened inside its words, AgainstLabel, whole on hover; the heading's last buttons go to a line of their own when the row is short, HeadingWrap).</summary>
		public const float AgainstMost = 360f;

		/// <summary>Gives the opponent's button its words, the opponent's name shortened in them (not their end) when they would be wider than AgainstMost, the whole name then on hover.</summary>
		private void AgainstLabel()
		{
			string name = opponent?.Name ?? session.Opponent;
			string whole = StudioText.Get("workbench.stage.against", ("unit", name));
			string shown = NameLine.Fit(againstButton.label, AgainstMost - 26f, name, n => StudioText.Get("workbench.stage.against", ("unit", n)));
			Relabel(againstButton, shown, 120f, AgainstMost);
			againstWhole = shown != whole ? whole : null;
		}

		private string againstWhole;

		/// <summary>The widest the problems pill gets: a longer translation says it in short (WorkbenchWords.PillShort, whole on hover), and only then ends in "…".</summary>
		public const float PillMost = 230f;

		/// <summary>Gives a compact button another label, as wide as it needs (at least width, at most most, its label then ending in "…").</summary>
		/// <summary>The width a Save button keeps whatever it says (Save, Saving…, Saved: the widest of the three, at least 110), so the row beside it never moves as it changes.</summary>
		public static float SaveWidth(ThemedButton button)
		{
			if (button == null || button.label == null)
			{
				return 110f;
			}
			float widest = new[] { StudioText.Get("workbench.save"), StudioText.Get("workbench.saving"), StudioText.Get("workbench.saved") }.Max(text => button.label.GetPreferredValues(text).x);
			return Mathf.Max(110f, widest + 26f);
		}

		private static void Relabel(ThemedButton button, string text, float width, float most = float.MaxValue)
		{
			button.label.text = text;
			button.label.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement size = button.GetComponent<LayoutElement>();
			float wide = Mathf.Min(most, Mathf.Max(width, button.label.preferredWidth + 26f));
			size.preferredWidth = wide;
			size.minWidth = wide;
		}

		private void BuildCentre(Transform parent)
		{
			VerticalLayoutGroup panel = WorkbenchUi.Panel(parent, Ui.Pad(12, 12, 8, 8), 6f, "Centre");
			Ui.Size(panel, flexibleWidth: 1f, flexibleHeight: 1f);
			HorizontalLayoutGroup head = Ui.Row(panel.transform, 10f, null, "Stage heading");
			stageHead = (RectTransform)head.transform;
			Ui.Size(head, height: HeadingHeight).minHeight = HeadingHeight;
			stageSubtitle = Ui.Text(head.transform, "", 22f, true, "text", TextAlignmentOptions.MidlineLeft);
			stageSubtitle.gameObject.name = "Stage heading words";
			stageSubtitle.enableWordWrapping = false;
			stageSubtitle.overflowMode = TextOverflowModes.Ellipsis;
			stageSubtitle.enableAutoSizing = true;
			stageSubtitle.fontSizeMax = 22f;
			stageSubtitle.fontSizeMin = HeadingLeastSize;
			Ui.Size(stageSubtitle, 0f, flexibleWidth: 1f).minWidth = 0f;
			againstButton = WorkbenchUi.Small(head.transform, "", PickOpponent, ButtonKind.Plain, 120f, HeadingHeight);
			AgainstLabel();
			Ui.Tooltip(againstButton, () => againstWhole);
			guideButton = WorkbenchUi.Small(head.transform, StudioText.Get("workbench.stage.size_guide"), ToggleGuide, session.SizeGuide ? ButtonKind.Primary : ButtonKind.Plain, 110f, HeadingHeight);
			ThemedButton tryButton = WorkbenchUi.Small(head.transform, StudioText.Get("workbench.stage.try"), () => TryIt(null), ButtonKind.Go, 100f, HeadingHeight);
			ThemedButton quick = UiAnchors.Register("workbench.quick_fight", WorkbenchUi.Small(head.transform, StudioText.Get("quick_fight.open"), () => QuickFightPage.Open(app, session, session.Setup), ButtonKind.Plain, 110f, HeadingHeight));
			quick.name = "Quick fight";
			foreach (ThemedButton button in new[] { againstButton, guideButton, tryButton, quick })
			{
				Yielding(button);
			}
			HeadingWrap.On(head, new Component[] { againstButton, guideButton, tryButton, quick }, HeadingHeight, null, stageSubtitle);
			RectTransform holder = UiAnchors.Register("workbench.stage", Ui.Node("Stage", panel.transform));
			Ui.Size(holder, flexibleWidth: 1f, flexibleHeight: 1f);
			Image backdrop = Ui.Fill(holder, "shade", 0.08f, "Stage backdrop");
			Ui.Stretch(backdrop.rectTransform);
			RawImage picture = new GameObject("Stage picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(holder, false);
			Ui.Stretch(picture.rectTransform);
			picture.color = new Color(1f, 1f, 1f, 0f);
			view = picture.gameObject.AddComponent<WorkbenchStageView>();
			view.Session = session;
			view.Picture = picture;
			BuildEncounter(picture);
			view.GuideName = Chip(picture.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, "Guide name");
			((RectTransform)view.GuideName.transform.parent).pivot = new Vector2(0.5f, 0f);
			view.GuideName.text = StudioText.Get("workbench.stage.guide");
			view.GuideName.transform.parent.gameObject.SetActive(false);
			view.Moved = Moved;
			view.RoomGiven = () =>
			{
				if (root != null)
				{
					ShowAim();
				}
			};
			view.Redrawn = () =>
			{
				if (root != null)
				{
					session.Recheck();
					FillBody();
					FillAbilities();
					UpdateTop();
					if (problemsOpen)
					{
						FillProblems();
					}
					view.StartCoroutine(AfterAFrame());
				}
			};
			VerticalLayoutGroup under = Ui.Column(panel.transform, 2f, null, "Under the stage");
			LayoutElement underSize = Ui.Size(under, height: UnderHeight);
			underSize.minHeight = UnderHeight;
			caption = Ui.Text(under.transform, "", CaptionSize, false, "text", TextAlignmentOptions.TopLeft);
			caption.overflowMode = TextOverflowModes.Ellipsis;
			caption.maxVisibleLines = CaptionLines;
			caption.lineSpacing = -8f;
			caption.richText = true;
			LayoutElement captionSize = Ui.Size(caption, height: CaptionHeight);
			captionSize.minHeight = CaptionHeight;
			captionSize.minWidth = 0f;
			CaptionRoom room = caption.gameObject.AddComponent<CaptionRoom>();
			room.Under = underSize;
			room.Hint = () => StudioText.Get("workbench.caption.hint");
			HorizontalLayoutGroup foot = Ui.Row(under.transform, 12f, null, "Under the caption");
			LayoutElement footSize = Ui.Size(foot, height: FootHeight);
			footSize.minHeight = FootHeight;
			pickedButtons = Ui.Row(foot.transform, 6f, null, "Picked ability").GetComponent<RectTransform>();
			view.Chip = PlayingLine(foot.transform);
			ShowCaption(StudioText.Get("workbench.caption.hint"));
			FillSubtitle();
			FillPicked();
		}

		/// <summary>What plays on the stage now, said at the right end of the line under the caption (beside the picked ability's buttons), so it covers nothing of the stage; hidden (its row) while nothing is said.</summary>
		private static TextMeshProUGUI PlayingLine(Transform parent)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 6f, null, "Playing");
			row.childAlignment = TextAnchor.MiddleRight;
			Ui.Size(row, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI text = Ui.Text(row.transform, "", WorkbenchUi.NoteSize, true, "muted", TextAlignmentOptions.MidlineRight);
			text.enableWordWrapping = false;
			text.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(text, flexibleWidth: 1f).minWidth = 0f;
			return text;
		}

		/// <summary>The narrowest a stage heading's (or the picked ability's) button gets when its line is short of room (a long translation): the buttons give way, their labels ending in "…", rather than pushing the stats off the window.</summary>
		public const float HeadingButtonLeast = 80f;

		/// <summary>Lets a stage heading's button give way down to HeadingButtonLeast, its label ending in "…" (as wide as its label otherwise).</summary>
		private static void Yielding(ThemedButton button)
		{
			LayoutElement size = button.GetComponent<LayoutElement>();
			size.minWidth = Mathf.Min(size.preferredWidth, HeadingButtonLeast);
			button.label.overflowMode = TextOverflowModes.Ellipsis;
		}

		/// <summary>The height of the stage heading's buttons.</summary>
		public const float HeadingHeight = 40f;

		/// <summary>The least width the stage heading's words are shown at when cut short (narrower, in a long translation, they hide: the top bar says Hero or Enemy and the level too).</summary>
		public const float HeadingLeast = 120f;

		/// <summary>The smallest text size the stage heading's words shrink to before its last buttons go to a line of their own (HeadingWrap), so they read whole.</summary>
		public const float HeadingLeastSize = 16f;

		/// <summary>The text size of the caption under the stage.</summary>
		public const float CaptionSize = 15f;

		/// <summary>The most lines of what happened and the caption under the stage (a longer one ends in "…").</summary>
		public const int CaptionLines = 2;

		/// <summary>The caption's height: CaptionLines lines of CaptionSize.</summary>
		public const float CaptionHeight = 40f;

		/// <summary>The height of the line under the caption (the picked ability's buttons, as tall as their labels' line needs, and what plays).</summary>
		public const float FootHeight = 36f;

		/// <summary>The height under the stage (the caption, then the picked ability's buttons and what plays), fixed so the stage never changes size.</summary>
		public const float UnderHeight = CaptionHeight + 2f + FootHeight;

		private RectTransform pickedButtons;

		private string captionText;

		/// <summary>Shows under the stage, on up to two lines, what happened last (when anything did) and the caption after it.</summary>
		private void RefreshUnder()
		{
			if (caption == null)
			{
				return;
			}
			caption.text = string.IsNullOrEmpty(session.Happened) ? captionText ?? "" : StudioText.Get("workbench.under.happened", ("what", session.Happened), ("caption", captionText ?? ""));
		}

		/// <summary>Forgets what happened last (something else is shown now).</summary>
		private void Forget()
		{
			session.Happened = null;
			RefreshUnder();
		}

		private static TextMeshProUGUI Chip(RectTransform parent, Vector2 anchor, Vector2 position, string name)
		{
			Image back = Ui.Image(parent, "card", null, name);
			RectTransform rect = back.rectTransform;
			rect.anchorMin = anchor;
			rect.anchorMax = anchor;
			rect.pivot = anchor;
			rect.anchoredPosition = position;
			HorizontalLayoutGroup row = back.gameObject.AddComponent<HorizontalLayoutGroup>();
			row.padding = Ui.Pad(14, 14, 6, 8);
			row.childControlWidth = true;
			row.childControlHeight = true;
			ContentSizeFitter fit = back.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			TextMeshProUGUI text = Ui.Text(back.transform, "", WorkbenchUi.NoteSize, true, "text", TextAlignmentOptions.MidlineLeft);
			text.enableWordWrapping = false;
			return text;
		}

		private void FillSubtitle()
		{
			if (stageSubtitle == null)
			{
				return;
			}
			stageSubtitle.text = StudioText.Get("workbench.stage.subtitle", ("kind", CharacterWords.Kind(session.Draft.Kind)), ("level", session.Level + 1));
			Ui.Size(stageSubtitle, 0f, flexibleWidth: 1f).minWidth = 0f;
			HideWhenNarrow.On(stageSubtitle, HeadingLeast);
		}

		private ScrollRect bodyList;

		/// <summary>The least room Detail's button keeps beside its word; with less (a long translation), it goes on a line of its own under it.</summary>
		public const float DetailLeast = 110f;

		/// <summary>The width the body column's rows have inside its panel, beside its scroll bar.</summary>
		public const float BodyRoom = LeftWidth - 58f;

		private float bodyScroll;

		/// <summary>The body panel: its heading, then everything else in one scrolling column, so a short panel scrolls rather than squeezing a part of it: the body and Change, why its own art saved couldn't be read in or its fight portraits fitted (ArtProblem, whole; folded, its short words), its own art's line, size and detail (a repaint: its file and what is painted, no detail, which only its own art has), Timing and points, why the game can't load it, its own art's animations with what each plays as (YourAnimations: before why the game can't load it when it can't, so a missing Idle is set at once), and the game's animations (each played on a click, each from the art's animation that plays as it; the column keeps its place).</summary>
		private void FillBody()
		{
			KeptField typing = FieldTab.Keep(left);
			FillBodyNow();
			FieldTab.Restore(left, typing);
		}

		/// <summary>Lays the body panel out (FillBody's work, the field being typed in kept around it).</summary>
		private void FillBodyNow()
		{
			if (bodyList != null && bodyList.content != null)
			{
				bodyScroll = bodyList.content.anchoredPosition.y;
			}
			bodyList = null;
			pickedCard = null;
			Clear(left);
			string bodyWords = WorkbenchWords.Body(session.Draft.Body, BodyName(), session.ArtSource);
			Action toggle = ToggleBody;
			SideWidths();
			if (BodyShownFolded)
			{
				List<string> lines = new List<string> { bodyWords };
				if (session.ArtProblemShort != null)
				{
					lines.Add(session.ArtProblemShort);
				}
				if (session.Watcher != null && !session.Repainting && session.SizeShown.HasValue)
				{
					lines.Add(StudioText.Get("workbench.art.size") + " " + StudioText.Get("workbench.art.size_value", ("percent", session.SizeShown.Value)));
				}
				if (session.Draft.Body.Kind != BodyKind.Game && session.Draft.Body.Animations != null)
				{
					lines.Add(StudioText.Plural("workbench.body.folded_animations", session.Draft.Body.Animations.Count));
				}
				UiAnchors.Register("workbench.body.folded", WorkbenchUi.FoldedStrip(left, StudioText.Get("workbench.body.heading"), lines, toggle)).name = "Body folded";
				return;
			}
			VerticalLayoutGroup panel = WorkbenchUi.Panel(left, Ui.Pad(16, 12, 12, 14), 8f, "Body");
			Ui.Stretch(panel.GetComponent<RectTransform>());
			WorkbenchUi.Heading(panel.transform, StudioText.Get("workbench.body.heading"), bodyWords, false, toggle);
			bool artFailed = session.Watcher != null && !session.Repainting && session.ArtReport != null && session.ArtReport.HasErrors;
			ScrollRect list = Ui.List(panel.transform, out RectTransform content, 8f);
			UiAnchors.Register("workbench.animations", list, () => content.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name.StartsWith("Animation ", StringComparison.Ordinal))?.onClick.Invoke());
			Ui.Size(list, flexibleHeight: 1f);
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 4, 0, 6);
			bodyList = list;
			if (LookShown)
			{
				BodyLook(content);
			}
			HorizontalLayoutGroup source = Ui.Row(content, 10f, null, "Source");
			TextMeshProUGUI said = Ui.Text(source.transform, bodyWords, WorkbenchUi.RowSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(said, flexibleWidth: 1f);
			ThemedButton change = UiAnchors.Register("workbench.body.change", WorkbenchUi.Small(source.transform, StudioText.Get("workbench.body.change"), ChangeBody, ButtonKind.Plain, 90f, 42f));
			string artName = ArtName();
			float beside = BodyRoom - change.GetComponent<LayoutElement>().preferredWidth - 10f;
			bool changeBelow = said.preferredWidth > beside * 2f || artName != null && said.GetPreferredValues(artName).x > beside;
			if (changeBelow)
			{
				HorizontalLayoutGroup below = Ui.Row(content, 8f, null, "Change row");
				change.transform.SetParent(below.transform, false);
				Ui.Space(below.transform);
			}
			if (artName != null && bodyWords.Contains(artName))
			{
				said.text = bodyWords.Replace(artName, Ui.WholeName(said, artName, changeBelow ? BodyRoom : beside));
			}
			else if (!string.IsNullOrEmpty(session.Draft.Body.Folder) && bodyWords.Contains(session.Draft.Body.Folder))
			{
				said.text = bodyWords.Replace(session.Draft.Body.Folder, Ui.WholeName(said, session.Draft.Body.Folder, changeBelow ? BodyRoom : beside));
			}
			if (!LookShown)
			{
				BodyLook(content);
			}
			if (session.ArtProblem != null)
			{
				Ui.Text(content, BugReportDialog.Breakable(session.ArtProblem), WorkbenchUi.NoteSize, false, "error").gameObject.name = "Art not read in";
			}
			if (session.Watcher != null && session.Repainting)
			{
				ArtLineText(content, session.ArtReport != null && session.ArtReport.HasErrors ? "error" : "muted");
			}
			else if (session.Watcher != null && !artFailed)
			{
				ArtLineText(content, "muted");
				int? percent = session.SizeShown;
				HorizontalLayoutGroup size = Ui.Row(content, 8f, null, "Size");
				TextMeshProUGUI sizeWord = Ui.Text(size.transform, StudioText.Get("workbench.art.size"), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
				sizeWord.enableWordWrapping = false;
				Ui.Size(sizeWord).minWidth = sizeWord.preferredWidth;
				TextMeshProUGUI shown = Ui.Text(size.transform, percent.HasValue ? StudioText.Get("workbench.art.size_value", ("percent", percent.Value)) : StudioText.Get("workbench.art.size_unknown"), WorkbenchUi.RowSize, false, "text", TextAlignmentOptions.MidlineLeft);
				shown.gameObject.name = "Size value";
				Ui.Size(shown, flexibleWidth: 1f);
				HorizontalLayoutGroup steps = UiAnchors.Register("workbench.art.size", Ui.Row(content, 8f, null, "Size steps"));
				Stepper(steps.transform, StudioText.Get("workbench.stats.less"), () => Resize(-0.1f), "Smaller");
				Stepper(steps.transform, StudioText.Get("workbench.stats.more"), () => Resize(0.1f), "Bigger");
				ThemedButton fit = WorkbenchUi.Small(steps.transform, StudioText.Get("workbench.art.fit"), () => FitToHero(), ButtonKind.Plain, 80f, 40f);
				fit.name = "Hero size";
				WorkbenchUi.WrapWithin(fit, BodyRoom - 2f * 40f - 2f * steps.spacing);
				Ui.Space(steps.transform);
				SizeTyped(content);
				DetailRow(content);
				ArtControls(content);
			}
			if (session.HasRoles)
			{
				ArtFramesRow(content);
			}
			if (session.Draft.Body.Kind != BodyKind.None && !session.Repainting)
			{
				ThemedButton timing = UiAnchors.Register("workbench.timing", WorkbenchUi.Small(content, StudioText.Get("anim_details.open"), () => app.Show(new AnimationDetailsPage(session, selectedAnimation)), ButtonKind.Plain, 120f, 36f));
				timing.name = "Timing and points";
				WorkbenchUi.WrapWithin(timing, BodyRoom);
			}
			List<string> notLoaded = session.BodyErrors();
			if (artFailed)
			{
				ArtLineText(content, "error").gameObject.name = "Art problem";
			}
			rolePlans.Clear();
			roleGone.Clear();
			bool rolesFirst = session.HasRoles && (artFailed || notLoaded.Count > 0);
			if (rolesFirst)
			{
				YourAnimations(content);
			}
			foreach (string why in notLoaded)
			{
				Ui.Text(content, StudioText.Sentence(StudioText.Get("workbench.body.not_loaded", ("why", why))), WorkbenchUi.RowSize, false, "error").gameObject.name = "Body not loaded";
				Ui.Text(content, StudioText.Get("characters.fix.fix_art"), WorkbenchUi.NoteSize, false, "muted");
			}
			if (session.CanUndo && (notLoaded.Count > 0 || artFailed))
			{
				Ui.Text(content, StudioText.Get("workbench.body.undo_hint"), WorkbenchUi.NoteSize, true, "text").gameObject.name = "Undo hint";
			}
			if (session.Watcher != null)
			{
				ArtFile(content);
			}
			if (session.HasRoles && !rolesFirst)
			{
				YourAnimations(content);
			}
			GameAnimationsHeading(content);
			if (!session.Repainting)
			{
				Ui.Text(content, StudioText.Get("workbench.animation.click"), WorkbenchUi.NoteSize, false, "muted");
			}
			bool ownArt = session.Draft.Body.Kind != BodyKind.Game && session.Draft.Body.Kind != BodyKind.None;
			if (view == null || view.Stage == null || view.Character == null || (ownArt && view.Character.Rig == null))
			{
				if (notLoaded.Count == 0)
				{
					Ui.Text(content, view == null || view.Stage == null ? StudioText.Get("workbench.stage.none") : StudioText.Get("workbench.animation.no_body"), WorkbenchUi.RowSize, false, "muted");
				}
				ArtWarnings(content);
				KeepBodyScroll(content);
				return;
			}
			ICollection<string> own = session.Draft.Body.Kind == BodyKind.Game ? null : session.Draft.Body.Animations;
			List<WorkbenchAnimationRow> rows = WorkbenchAnimations.Rows(view.Character.Animations, own);
			foreach (WorkbenchAnimationRow row in rows.Where(r => r.Main))
			{
				AnimationRow(content, row);
			}
			List<WorkbenchAnimationRow> rest = rows.Where(r => !r.Main).ToList();
			if (rest.Count > 0)
			{
				ThemedButton more = WorkbenchUi.Small(content, moreAnimations ? StudioText.Get("workbench.animation.fewer") : StudioText.Plural("workbench.animation.more", rest.Count), () =>
				{
					moreAnimations = !moreAnimations;
					FillBody();
				}, ButtonKind.Plain, 120f, 40f);
				more.name = "More animations";
				WorkbenchUi.WrapWithin(more, BodyRoom);
				if (moreAnimations)
				{
					foreach (WorkbenchAnimationRow row in rest)
					{
						AnimationRow(content, row);
					}
				}
			}
			ArtWarnings(content);
			KeepBodyScroll(content);
			ShowPickedCard((RectTransform)panel.transform);
		}

		/// <summary>Scrolls the body column to its animations (the first one at its top, as far as it scrolls), laid out at once: Guide me's animations step.</summary>
		public void ShowAnimations()
		{
			if (bodyList == null || bodyList.content == null || BodyShownFolded)
			{
				return;
			}
			RectTransform first = bodyList.content.Cast<RectTransform>().FirstOrDefault(c => c.name.StartsWith("Animation ", StringComparison.Ordinal));
			if (first == null)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)bodyList.transform.parent);
			Vector3[] corners = new Vector3[4];
			first.GetWorldCorners(corners);
			float top = -bodyList.content.InverseTransformPoint(corners[1]).y;
			float most = Mathf.Max(0f, bodyList.content.rect.height - bodyList.viewport.rect.height);
			bodyScroll = Mathf.Clamp(top - 4f, 0f, most);
			bodyList.content.anchoredPosition = new Vector2(bodyList.content.anchoredPosition.x, bodyScroll);
		}

		/// <summary>Scrolls the body column laid out again back to where it was (the list keeps it within its content).</summary>
		private void KeepBodyScroll(RectTransform content)
		{
			if (bodyScroll <= 0f)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(content);
			content.anchoredPosition = new Vector2(content.anchoredPosition.x, bodyScroll);
		}

		/// <summary>Its own art's size typed as a percent of a game hero's height, under its steps (OwnValues.Size; out of range said under it).</summary>
		private void SizeTyped(RectTransform content)
		{
			double? now = session.SizePercent;
			OwnValues.NumberBox(content, "size", StudioText.Get("workbench.art.size_typed"), now.HasValue ? Math.Round(now.Value, 1) : (double?)null, OwnValues.Size, percent =>
			{
				string why = session.TypeSizePercent(percent);
				if (why == null)
				{
					SaySize();
				}
				return why;
			}, 110f, WorkbenchUi.NoteSize, StudioText.Get("workbench.art.size_hint"));
		}

		/// <summary>Its own art's detail typed as the tallest its figure is written, in pixels (or as drawn), under the detail's button (OwnValues.Detail).</summary>
		private void DetailTyped(RectTransform content)
		{
			OwnValues.NumberBox(content, "detail", StudioText.Get("workbench.art.detail_typed"), session.ArtDetail, OwnValues.Detail, pixels => session.SetArtDetail((int)Math.Round(pixels)), 130f, WorkbenchUi.NoteSize, StudioText.Get("workbench.art.detail_hint"));
		}

		/// <summary>Its own art's detail, beside its size: the detail in words (a click picks the next), and how much its frames were scaled and why.</summary>
		private void DetailRow(RectTransform content)
		{
			HorizontalLayoutGroup detail = Ui.Row(content, 8f, null, "Detail");
			TextMeshProUGUI detailWord = Ui.Text(detail.transform, StudioText.Get("workbench.art.detail"), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
			detailWord.enableWordWrapping = false;
			Ui.Size(detailWord).minWidth = detailWord.preferredWidth;
			ThemedButton change = WorkbenchUi.Small(detail.transform, DetailWords(session.ArtDetail), () => session.NextArtDetail(), ButtonKind.Plain, 140f, 40f);
			change.name = "Change detail";
			Ui.Space(detail.transform);
			float beside = BodyRoom - detailWord.preferredWidth - detail.spacing;
			if (beside < DetailLeast)
			{
				HorizontalLayoutGroup under = Ui.Row(content, 8f, null, "Detail choice");
				change.transform.SetParent(under.transform, false);
				Ui.Space(under.transform);
				beside = BodyRoom;
			}
			WorkbenchUi.WrapWithin(change, beside);
			DetailTyped(content);
			Art.ArtNote scaled = session.ArtReport?.Notes.All.FirstOrDefault(n => n.Code == Art.ArtCode.ScaledToFit || n.Code == Art.ArtCode.ScaledForDetail);
			if (scaled != null)
			{
				Ui.Text(content, StudioText.Sentence(ArtWords.Text(scaled)), WorkbenchUi.NoteSize, false, "muted").gameObject.name = "Art scaled";
			}
		}

		/// <summary>Under its animations, its own art's first warnings.</summary>
		private void ArtWarnings(RectTransform content)
		{
			if (session.Watcher == null)
			{
				return;
			}
			foreach (string warning in ArtWarnings())
			{
				Ui.Text(content, warning, WorkbenchUi.NoteSize, false, "muted");
			}
		}

		private string BodyName()
		{
			if (session.Draft.Body.Kind != BodyKind.Game && session.Draft.Body.Kind != BodyKind.Repaint || session.Content == null)
			{
				return null;
			}
			List<CatalogueUnit> units = session.Content.Catalogue.Units.Where(u => u.model == session.Draft.Body.Model && !WorkbenchPreview.IsPreview(u.id)).OrderBy(u => u.mod == null ? 0 : 1).ThenBy(u => u.rig == session.Draft.Body.MetaExo ? 0 : 1).ThenBy(u => u.hero ? 0 : 1).ToList();
			CatalogueUnit unit = units.FirstOrDefault(u => u.rig == session.Draft.Body.MetaExo) ?? units.FirstOrDefault();
			return unit == null ? null : session.Content.Catalogue.Text(unit.nameKey) ?? unit.id;
		}

		/// <summary>Its own art's file or folder name (what the body's words and its art's line name), or null without art watched.</summary>
		private string ArtName()
		{
			string source = session.ArtSource;
			return string.IsNullOrEmpty(source) ? null : System.IO.Path.GetFileName(source.TrimEnd('/', '\\'));
		}

		/// <summary>Its own art's line (ArtLine) as a text in the body column, the art's name kept whole within the column.</summary>
		private TextMeshProUGUI ArtLineText(RectTransform content, string colour)
		{
			string line = ArtLine();
			TextMeshProUGUI text = Ui.Text(content, line, WorkbenchUi.NoteSize, false, colour);
			string name = ArtName();
			if (name != null && line.Contains(name))
			{
				text.text = line.Replace(name, Ui.WholeName(text, name, BodyRoom));
			}
			return text;
		}

		private string ArtLine()
		{
			if (session.ArtReport == null)
			{
				return StudioText.Get("workbench.art.reading");
			}
			int problems = session.ArtReport.Notes.All.Count(n => n.Severity != Art.ArtSeverity.Info);
			string first = session.ArtReport.Notes.All.Where(n => n.Severity == Art.ArtSeverity.Error).Select(ArtWords.Text).FirstOrDefault();
			if (first != null)
			{
				return StudioText.Sentence(first);
			}
			if (session.Repainting)
			{
				return StudioText.Plural("workbench.repaint.painted", session.ArtReport.Repainted.Count);
			}
			string watching = StudioText.Get("workbench.art.watching", ("source", System.IO.Path.GetFileName(session.ArtSource ?? "")), ("pixels", session.StandPixels > 0 ? session.StandPixels : session.ArtReport.FrameHeight));
			if (session.ArtUpdate != null && session.ArtUpdate.Files.Count > 0)
			{
				watching = StudioText.Get("workbench.art.updated", ("seconds", (session.ArtUpdate.SaveToWrittenMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)));
			}
			Art.ArtNote scaled = session.ArtReport.Notes.All.FirstOrDefault(n => n.Code == Art.ArtCode.ScaledToFit || n.Code == Art.ArtCode.ScaledForDetail);
			if (scaled != null)
			{
				watching += " " + StudioText.Get("workbench.art.scaled", ("percent", scaled.Value("percent")));
			}
			return problems > 0 ? watching + " " + StudioText.Plural("workbench.art.notes", problems) : watching;
		}

		/// <summary>Its own art's file or folder in full, then Open in its program and Show the folder (ArtPrograms), saying why when they can't: the first lines of the body panel's list.</summary>
		private void ArtFile(Transform panel)
		{
			string source = session.ArtSource ?? "";
			TextMeshProUGUI path = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "text");
			path.enableWordWrapping = false;
			path.text = Ui.WholeName(path, source, BodyRoom);
			path.gameObject.name = "Art path";
			HorizontalLayoutGroup row = Ui.Row(panel, 8f, null, "Art file");
			string program = Art.ArtPrograms.NameOf(source);
			ThemedButton open = WorkbenchUi.Small(row.transform, program != null && !System.IO.Directory.Exists(source) ? StudioText.Get("workbench.art.open_in", ("program", program)) : StudioText.Get("workbench.art.open"), OpenArtProgram, ButtonKind.Plain, 90f, 36f);
			open.name = "Open art";
			ThemedButton reveal = WorkbenchUi.Small(row.transform, StudioText.Get("workbench.art.show_folder"), () => OpenArt(Art.ArtPrograms.Reveal(source)), ButtonKind.Plain, 90f, 36f);
			reveal.name = "Show art folder";
			Ui.Space(row.transform);
			if (open.GetComponent<LayoutElement>().preferredWidth + 8f + reveal.GetComponent<LayoutElement>().preferredWidth > BodyRoom)
			{
				HorizontalLayoutGroup second = Ui.Row(panel, 8f, null, "Art folder");
				reveal.transform.SetParent(second.transform, false);
				Ui.Space(second.transform);
			}
			foreach (ThemedButton button in new[] { open, reveal })
			{
				LayoutElement size = button.GetComponent<LayoutElement>();
				size.preferredWidth = Mathf.Min(size.preferredWidth, BodyRoom);
				size.minWidth = Mathf.Min(size.minWidth, BodyRoom);
				button.label.overflowMode = TextOverflowModes.Ellipsis;
			}
			Art.ArtProgramStart starting = Art.ArtPrograms.Starting;
			if (starting != null && starting.File == source)
			{
				TextMeshProUGUI note = Ui.Text(panel, ArtProgramNote.Words(starting), WorkbenchUi.NoteSize, false, "muted");
				note.gameObject.name = "Art program starting";
				note.gameObject.AddComponent<ArtProgramNote>().Watched = starting;
			}
		}

		/// <summary>Opens its own art in its program (ArtPrograms.Open; one not on this computer said in a dialog), saying so under the stage, and lays the body panel again.</summary>
		public void OpenArtProgram()
		{
			string source = session.ArtSource ?? "";
			string why = Art.ArtPrograms.Open(source, out string missing);
			if (missing != null)
			{
				app.ShowDialog(new ProgramMissingDialog(missing, source));
			}
			OpenArt(why);
			FillBody();
		}

		private void OpenArt(string why)
		{
			ShowCaption(why == null ? Art.ArtPrograms.Starting != null ? StudioText.Get("workbench.caption.art_starting", ("program", Art.ArtPrograms.Starting.Program)) : StudioText.Get("workbench.caption.art_opened") : StudioText.Get("workbench.caption.art_not_opened", ("why", why)));
		}

		/// <summary>The most warnings about its own art the body panel lists (the rest counted in the art's line).</summary>
		public const int WarningsShown = 3;

		/// <summary>Its own art's warnings as sentences, the first few (no errors: the art's line says the first).</summary>
		private IEnumerable<string> ArtWarnings()
		{
			if (session.ArtReport == null || session.ArtReport.HasErrors)
			{
				return Enumerable.Empty<string>();
			}
			return session.ArtReport.Notes.All.Where(n => n.Severity == Art.ArtSeverity.Warning).Take(WarningsShown).Select(n => StudioText.Sentence(ArtWords.Text(n)));
		}

		/// <summary>The detail its own art is written with, in words (a click on it picks the next).</summary>
		private static string DetailWords(int detail)
		{
			if (detail <= 0)
			{
				return StudioText.Get("workbench.art.detail_full");
			}
			if (detail == Art.FlipbookWriter.HighDetail)
			{
				return StudioText.Get("workbench.art.detail_high");
			}
			return detail == Art.FlipbookWriter.DefaultDetail ? StudioText.Get("workbench.art.detail_standard") : StudioText.Get("workbench.art.detail_pixels", ("pixels", detail));
		}

		private void AnimationRow(RectTransform content, WorkbenchAnimationRow row)
		{
			VerticalLayoutGroup card = Ui.Card(content, Ui.Pad(14, 14, 6, 8), 0f);
			Image back = card.GetComponent<Image>();
			Ui.Picked(back, row.Name == selectedAnimation, 0.22f);
			if (row.Lacking && row.Name != selectedAnimation)
			{
				back.color = new Color(1f, 0.95f, 0.85f);
			}
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = back;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			string name = row.Name;
			string label = row.Label;
			button.onClick.AddListener(() => PlayAnimation(name, label));
			card.gameObject.name = "Animation " + row.Name;
			Ui.Text(card.transform, row.Label, WorkbenchUi.RowSize, true, "text");
			Ui.Text(card.transform, row.Note, WorkbenchUi.NoteSize, false, row.Kind == StageAnimationKinds.Missing ? "error" : "muted");
			if (session.HasRoles && rolePlans.Count > 0 && row.Sequence != null)
			{
				FromRow(card.transform, row);
			}
			if (row.Name == selectedAnimation)
			{
				pickedCard = (RectTransform)card.transform;
			}
			if (row.Name == selectedAnimation && !row.Lacking)
			{
				ThemedButton details = WorkbenchUi.Small(card.transform, StudioText.Get("anim_details.open"), () => app.Show(new AnimationDetailsPage(session, name)), ButtonKind.Plain, 120f, 36f);
				details.name = "Animation details";
				WorkbenchUi.WrapWithin(details, BodyRoom - 28f);
			}
		}

		private bool showPicked;

		private RectTransform pickedCard;

		/// <summary>Scrolls the body column, laid out at once, just enough to show the picked animation's card whole, the first time it is laid out after it was picked (the column then keeps that place).</summary>
		private void ShowPickedCard(RectTransform panel)
		{
			if (!showPicked || pickedCard == null || bodyList == null || bodyList.content == null)
			{
				return;
			}
			showPicked = false;
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			float y = ScrollWhenLaidOut.Showing(bodyList, pickedCard);
			bodyList.content.anchoredPosition = new Vector2(bodyList.content.anchoredPosition.x, y);
			bodyScroll = y;
		}

		/// <summary>Plays an animation of the character's on the stage and says what played, the body column scrolled to show its card whole (with its Timing and points).</summary>
		public void PlayAnimation(string name, string label)
		{
			selectedAnimation = name;
			showPicked = true;
			StudioEvents.Raise("animation.played", ("animation", name));
			Forget();
			string instead = InsteadOf(name);
			StagePlay play = view?.PlayAnimation(name, instead != null ? WorkbenchAnimations.BodyLabel(instead) : label);
			if (play != null)
			{
				string caption = play.how == StagePlays.Missing ? StudioText.Get("workbench.caption.missing", ("animation", label)) : instead != null ? StudioText.Get("workbench.caption.fallback", ("animation", label), ("instead", WorkbenchAnimations.BodyLabel(instead))) : play.how == StagePlays.Played ? StudioText.Get("workbench.caption.animation", ("animation", label)) : StudioText.Get("workbench.caption.stood_in", ("animation", label));
				ShowCaption(caption);
			}
			FillBody();
		}

		/// <summary>What the body plays for an animation of the character's it lacks (a stand-in: own art without it, a mod rig's alias), by its body's name (WorkbenchAnimations.Instead), or null when it has it.</summary>
		private string InsteadOf(string name)
		{
			StageAnimation animation = view?.Character?.Animation(name);
			if (animation == null || animation.kind != StageAnimationKinds.Fallback)
			{
				return null;
			}
			ICollection<string> own = session.Draft.Body.Kind == BodyKind.Game ? null : session.Draft.Body.Animations;
			return WorkbenchAnimations.Instead(animation.plays ?? animation.name, own) ?? "Stand";
		}

		/// <summary>Whether the stats panel was last laid out folded to its heading's line for the guide's own controls.</summary>
		private bool statsLaidForGuide;

		private void FillStats()
		{
			ScrollRect had = right != null ? right.GetComponentInChildren<ScrollRect>() : null;
			if (had != null && !statsScrollSet)
			{
				statsScroll = had.verticalNormalizedPosition;
			}
			statsScrollSet = false;
			Clear(right);
			statRows.Clear();
			bool roomForGuide = StatsShownFolded && WorkbenchWaysIn.StepHasControls(session);
			statsLaidForGuide = roomForGuide;
			SideWidths();
			List<WorkbenchStatRow> rows = WorkbenchStats.Rows(session, opponent);
			Action toggle = ToggleStats;
			if (StatsShownFolded && !roomForGuide)
			{
				UiAnchors.Register("workbench.stats", WorkbenchUi.FoldedStrip(right, StudioText.Get("workbench.stats.heading"), rows.Select(r => StudioText.Get("workbench.stats.short", ("stat", r.Name), ("value", r.Shown))), toggle)).name = "Stats folded";
				return;
			}
			VerticalLayoutGroup panel = UiAnchors.Register("workbench.stats", WorkbenchUi.Panel(right, Ui.Pad(16, 16, 12, 14), 6f, "Stats"), () => StepStat(CharacterStats.Health, 1));
			RectTransform rect = Ui.Stretch(panel.GetComponent<RectTransform>());
			if (roomForGuide)
			{
				ContentSizeFitter fit = panel.gameObject.AddComponent<ContentSizeFitter>();
				fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
				rect.anchorMin = new Vector2(0f, 1f);
				rect.pivot = new Vector2(0.5f, 1f);
			}
			string summary = StudioText.List(rows.Take(3).Select(r => StudioText.Get("workbench.stats.short", ("stat", r.Name), ("value", r.Shown))));
			WorkbenchUi.Heading(panel.transform, StudioText.Get("workbench.stats.heading"), summary, StatsShownFolded, toggle);
			if (StatsShownFolded)
			{
				return;
			}
			Ui.Text(panel.transform, StudioText.Get("workbench.stats.level", ("level", session.Level + 1)), WorkbenchUi.NoteSize, true, "accent");
			FlowLayout legend = SentenceView.Flow(panel.transform, "Legend");
			legend.wordGap = 14f;
			legend.lineGap = 2f;
			WorkbenchUi.Key(legend.transform, "text", StudioText.Get("workbench.stats.gerald"));
			WorkbenchUi.Key(legend.transform, "ok", StudioText.Get("workbench.stats.average"));
			ScrollRect list = Ui.List(panel.transform, out RectTransform content, 6f);
			Ui.Size(list, flexibleHeight: 1f);
			if (!moreStats)
			{
				foreach (WorkbenchStatRow row in rows)
				{
					VerticalLayoutGroup block = Ui.Column(content, 2f, Ui.Pad(6, 6, 3, 4), "Stat " + row.Stat);
					Image flash = block.gameObject.AddComponent<Image>();
					flash.color = new Color(1f, 1f, 1f, 0f);
					statRows[row.Stat] = flash;
					HorizontalLayoutGroup line = Ui.Row(block.transform, 8f);
					TextMeshProUGUI name = Ui.Text(line.transform, row.Name, WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
					name.enableWordWrapping = false;
					name.overflowMode = TextOverflowModes.Ellipsis;
					name.enableAutoSizing = true;
					name.fontSizeMax = WorkbenchUi.RowSize;
					name.fontSizeMin = StatNameLeast;
					Ui.Size(name, flexibleWidth: 1f).minWidth = 0f;
					string stat = row.Stat;
					StatField(line.transform, stat, row.Value, MainFieldWidth, 20f);
					Stepper(line.transform, StudioText.Get("workbench.stats.less"), () => StepStat(stat, -1), "Less " + stat);
					Stepper(line.transform, StudioText.Get("workbench.stats.more"), () => StepStat(stat, 1), "More " + stat);
					WorkbenchUi.Bar(block.transform, row.Value, row.Most, new[] { (row.Gerald, "text"), (row.Average, "ok") });
					if (row.Meaning != null)
					{
						Ui.Text(block.transform, row.Meaning, WorkbenchUi.NoteSize, false, "muted");
					}
				}
			}
			else
			{
				foreach (WorkbenchStatRow row in WorkbenchStats.More(session))
				{
					HorizontalLayoutGroup line = Ui.Row(content, 8f, Ui.Pad(6, 6, 0, 0), "Stat " + row.Stat);
					line.childAlignment = TextAnchor.MiddleLeft;
					TextMeshProUGUI name = Ui.Text(line.transform, row.Name, WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
					name.lineSpacing = -12f;
					TextLines.Cap(name, MoreStatLines);
					Ui.Size(name, flexibleWidth: 1f).minWidth = 0f;
					statRows[row.Stat] = name;
					string stat = row.Stat;
					StatField(line.transform, stat, row.Value, MoreFieldWidth, WorkbenchUi.NoteSize);
					Stepper(line.transform, StudioText.Get("workbench.stats.less"), () => StepStat(stat, -1), "Less " + stat);
					Stepper(line.transform, StudioText.Get("workbench.stats.more"), () => StepStat(stat, 1), "More " + stat);
				}
				Ui.Text(content, StudioText.Get("workbench.stats.more_text"), WorkbenchUi.NoteSize, false, "muted");
				OtherStatRows(content);
			}
			StatsFoot(panel.transform);
			LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
			list.verticalNormalizedPosition = statsScroll;
		}

		private float statsScroll = 1f;

		/// <summary>Whether statsScroll was set for the next lay-out (a step of a main stat, More or Fewer stats); else the list keeps where it was scrolled to.</summary>
		private bool statsScrollSet;

		/// <summary>The most lines a stat's name takes in More stats (a longer one ends in "…", its whole name on hover).</summary>
		public const int MoreStatLines = 2;

		/// <summary>The size a stat's name shrinks to beside its value and steppers before it ends in "…" (a longer language: "[Ĥéáļţĥ ļöŕéɱ]"), from WorkbenchUi.RowSize.</summary>
		public const float StatNameLeast = 14f;

		/// <summary>Gives the side columns their widths: a folded one (not holding the guide's own controls) a narrow strip, so the stage beside it takes the rest of the row.</summary>
		private void SideWidths()
		{
			ColumnWidth(left, BodyShownFolded ? WorkbenchUi.FoldedWidth : LookShown ? RecolourWidth : LeftWidth);
			ColumnWidth(right, StatsShownFolded && !statsLaidForGuide ? WorkbenchUi.FoldedWidth : RightWidth);
		}

		private static void ColumnWidth(RectTransform column, float width)
		{
			LayoutElement size = column != null ? column.GetComponent<LayoutElement>() : null;
			if (size == null)
			{
				return;
			}
			size.preferredWidth = width;
			size.minWidth = width;
		}

		/// <summary>A stat's step button, its sign large enough to see.</summary>
		private static void Stepper(Transform parent, string sign, Action click, string name)
		{
			ThemedButton button = WorkbenchUi.Small(parent, sign, click, ButtonKind.Plain, 40f, 40f);
			button.label.fontSize = 26f;
			button.name = name;
		}

		/// <summary>Changes a stat at the level shown by a step and shows what it did: the row flashes, the stage floats the new health or armor or a hit on the opponent, or tints the walk or strike reach, and the caption says what it means beside Gerald and an average hero.</summary>
		public void StepStat(string stat, int steps)
		{
			if (!moreStats && (stat == CharacterStats.Move || stat == CharacterStats.Range))
			{
				statsScroll = 0f;
				statsScrollSet = true;
			}
			else if (!moreStats && (stat == CharacterStats.Health || stat == CharacterStats.Armor))
			{
				statsScroll = 1f;
				statsScrollSet = true;
			}
			session.Happened = null;
			session.Step(stat, steps);
			ShowStat(stat);
		}

		/// <summary>Shows what a stat's change at the level shown did: the row flashes, the stage floats the new health or armor or a hit on the opponent, or tints the walk or strike reach, and the caption says what it means beside Gerald and an average hero.</summary>
		private void ShowStat(string stat)
		{
			if (statRows.TryGetValue(stat, out Graphic row))
			{
				WorkbenchUi.Pulse(row);
			}
			WorkbenchStatRow shown = WorkbenchStats.Rows(session, opponent).FirstOrDefault(r => r.Stat == stat);
			double value = session.Stat(stat);
			string number = WorkbenchStatRow.Number(value);
			if (view != null)
			{
				switch (stat)
				{
					case CharacterStats.Health:
						view.Float(false, StudioText.Get("workbench.float.health", ("value", number)), StudioTheme.Current.ColorOf("ok"));
						break;
					case CharacterStats.Armor:
						view.Float(false, StudioText.Get("workbench.float.armor", ("value", number)), StageCast.ArmorColor);
						break;
					case CharacterStats.Damage:
						view.Float(true, StudioText.Get("workbench.float.hit", ("value", WorkbenchStatRow.Number(CharacterMeaning.AttackDamage(session.Shown)))), StageCast.HealthColor);
						break;
					case CharacterStats.Move:
						view.TintReach(CharacterMeaning.WalkReach(value));
						break;
					case CharacterStats.Range:
						view.TintReach(CharacterMeaning.StrikeReach(session.Stat(CharacterStats.Move), value));
						break;
				}
			}
			if (shown != null)
			{
				string compare = shown.Gerald.HasValue && shown.Average.HasValue ? StudioText.Get("workbench.caption.compare", ("gerald", WorkbenchStatRow.Number(shown.Gerald.Value)), ("average", WorkbenchStatRow.Number(shown.Average.Value))) : "";
				ShowCaption(StudioText.Get("workbench.caption.stat", ("stat", shown.Name), ("value", number), ("level", session.Level + 1), ("meaning", shown.Meaning ?? ""), ("compare", compare)));
			}
		}

		private void FillAbilities()
		{
			if (cardScroll != null && cardScroll.content != null)
			{
				cardsAt = cardScroll.content.anchoredPosition.x;
			}
			cardScroll = null;
			Clear(bottom);
			VerticalLayoutGroup panel = WorkbenchUi.Panel(bottom, Ui.Pad(14, 14, 8, 8), 6f, "Abilities");
			Ui.Stretch(panel.GetComponent<RectTransform>());
			KeepBesideCard();
			Ui.Size(bottom, height: abilitiesFolded || WideStage ? 60f : StripHeight);
			List<WorkbenchSlotGroup> groups = WorkbenchAbilities.Groups(session.Draft);
			if (abilitiesFolded || WideStage)
			{
				string basic = WorkbenchAbilities.Name(session.Content, session.Draft.BasicAttack) ?? StudioText.Get("workbench.abilities.empty");
				WorkbenchUi.Heading(panel.transform, StudioText.Get("workbench.abilities.heading"), StudioText.Get("workbench.abilities.summary", ("basic", basic), ("count", groups.Skip(1).Sum(g => g.Slots.Count(s => s.Ability != null)))), true, ToggleAbilities);
				return;
			}
			HorizontalLayoutGroup row = UiAnchors.Register("workbench.abilities", Ui.Row(panel.transform, 10f, null, "Cards"), () => groups.Take(1).SelectMany(g => g.Slots.Take(1)).ToList().ForEach(ClickCard));
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandHeight = true;
			Ui.Size(row, flexibleHeight: 1f);
			VerticalLayoutGroup about = Ui.Column(row.transform, 6f, null, "About the abilities");
			TextMeshProUGUI heading = Ui.Text(about.transform, StudioText.Get("workbench.abilities.heading"), 22f, true, "text");
			heading.enableWordWrapping = false;
			heading.overflowMode = TextOverflowModes.Ellipsis;
			WorkbenchUi.Small(about.transform, StudioText.Get("workbench.hide"), ToggleAbilities, ButtonKind.Plain, 64f, 34f);
			AiCharacterButton.Add(about.transform, app, session);
			AlwaysHasButton.Add(about.transform, app, session);
			float aboutWide = Mathf.Clamp(about.GetComponentsInChildren<ThemedButton>().Select(b => b.GetComponent<LayoutElement>().preferredWidth).Concat(new[] { heading.preferredWidth }).Max(), AboutLeast, AboutMost);
			Ui.Size(about, aboutWide, flexibleWidth: 0f).minWidth = aboutWide;
			foreach (ThemedButton button in about.GetComponentsInChildren<ThemedButton>())
			{
				LayoutElement size = button.GetComponent<LayoutElement>();
				size.minWidth = Mathf.Min(size.minWidth, aboutWide);
				size.preferredWidth = Mathf.Min(size.preferredWidth, aboutWide);
				button.label.enableWordWrapping = false;
				button.label.overflowMode = TextOverflowModes.Ellipsis;
			}
			ScrollRect scroll = CardScroll(row.transform, out RectTransform strip);
			GroupTitles titles = scroll.gameObject.AddComponent<GroupTitles>();
			titles.List = scroll;
			foreach (WorkbenchSlotGroup group in groups)
			{
				VerticalLayoutGroup column = Ui.Column(strip, 3f, null, "Group");
				column.childForceExpandWidth = false;
				RectTransform holder = Ui.Node("Group title", column.transform);
				TextMeshProUGUI title = Ui.Text(holder, group.Title, WorkbenchUi.NoteSize - 2f, true, "muted");
				title.name = "Group title words";
				title.enableWordWrapping = false;
				title.overflowMode = TextOverflowModes.Ellipsis;
				float titleWide = Mathf.Ceil(Mathf.Min(title.preferredWidth, GroupTitleMost));
				LayoutElement titleSize = Ui.Size(holder, titleWide, title.preferredHeight);
				titleSize.minHeight = title.preferredHeight;
				titleSize.minWidth = titleWide;
				RectTransform words = title.rectTransform;
				words.anchorMin = new Vector2(0f, 0f);
				words.anchorMax = new Vector2(0f, 1f);
				words.pivot = new Vector2(0f, 0.5f);
				words.sizeDelta = new Vector2(titleWide, 0f);
				words.anchoredPosition = Vector2.zero;
				titles.Add((RectTransform)column.transform, words);
				HorizontalLayoutGroup cards = Ui.Row(column.transform, 8f);
				cards.childAlignment = TextAnchor.UpperLeft;
				cards.childForceExpandHeight = true;
				Ui.Size(cards, flexibleHeight: 1f);
				foreach (WorkbenchSlot slot in group.Slots)
				{
					Card(cards.transform, slot);
				}
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(strip);
			LayoutElement listSize = scroll.GetComponent<LayoutElement>();
			listSize.preferredWidth = LayoutUtility.GetPreferredWidth(strip);
			listSize.flexibleWidth = 0f;
			strip.anchoredPosition = new Vector2(cardsAt, strip.anchoredPosition.y);
			cardScroll = scroll;
			NewAbilityCard(row.transform);
			Ui.Space(row.transform);
		}

		private ScrollRect cardScroll;

		private float cardsAt;

		/// <summary>The abilities strip's cards (and their groups' titles), which scroll sideways (the wheel, a drag or the bar under them) when there are more than its width shows, so + New ability, kept beside them, never leaves the window.</summary>
		public ScrollRect Cards => cardScroll;

		/// <summary>The narrowest the abilities strip's first column (its heading, Hide, How it fights or Always has) gets, in canvas units.</summary>
		public const float AboutLeast = 128f;

		/// <summary>The widest it gets (its buttons' labels then end in "…").</summary>
		public const float AboutMost = 190f;

		/// <summary>The widest a group's title over its cards gets (a longer one ends in "…").</summary>
		public const float GroupTitleMost = 280f;

		/// <summary>The height of the bar the cards scroll with, under them, shown only while they don't all fit.</summary>
		public const float CardBarHeight = 10f;

		/// <summary>A list scrolling sideways in a row, as wide as its content (sized after it is filled) or as the row leaves it: its content (strip) lays the groups out left to right, each as wide as it needs; the bar under it shows only while they don't fit, and the wheel scrolls it too, a card a click (down: on to the right, as a page scrolls on down; CardWheel).</summary>
		private static ScrollRect CardScroll(Transform row, out RectTransform strip)
		{
			RectTransform holder = Ui.Node("Card list", row);
			Ui.Size(holder, 0f, flexibleHeight: 1f).minWidth = 0f;
			ScrollRect scroll = holder.gameObject.AddComponent<ScrollRect>();
			RectTransform viewport = Ui.Stretch(Ui.Node("Viewport", holder));
			Image catcher = viewport.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			viewport.gameObject.AddComponent<RectMask2D>();
			strip = Ui.Node("Content", viewport);
			strip.anchorMin = new Vector2(0f, 0f);
			strip.anchorMax = new Vector2(0f, 1f);
			strip.pivot = new Vector2(0f, 0.5f);
			strip.sizeDelta = Vector2.zero;
			HorizontalLayoutGroup groups = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
			groups.spacing = 12f;
			groups.childControlWidth = true;
			groups.childControlHeight = true;
			groups.childForceExpandWidth = false;
			groups.childForceExpandHeight = true;
			groups.childAlignment = TextAnchor.UpperLeft;
			ContentSizeFitter fit = strip.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			RectTransform bar = Ui.Node("Scrollbar", holder);
			bar.anchorMin = new Vector2(0f, 0f);
			bar.anchorMax = new Vector2(1f, 0f);
			bar.pivot = new Vector2(0.5f, 0f);
			bar.sizeDelta = new Vector2(0f, CardBarHeight);
			bar.anchoredPosition = Vector2.zero;
			Image track = bar.gameObject.AddComponent<Image>();
			track.sprite = StudioTheme.Current.SpriteOf("scroll_track");
			track.type = Image.Type.Sliced;
			track.pixelsPerUnitMultiplier = 2f;
			RectTransform slide = Ui.Stretch(Ui.Node("Sliding area", bar));
			RectTransform handle = Ui.Node("Handle", slide);
			handle.offsetMin = Vector2.zero;
			handle.offsetMax = Vector2.zero;
			Image knob = handle.gameObject.AddComponent<Image>();
			knob.sprite = StudioTheme.Current.SpriteOf("scroll_handle");
			knob.type = Image.Type.Sliced;
			knob.pixelsPerUnitMultiplier = 2f;
			Scrollbar scrollbar = bar.gameObject.AddComponent<Scrollbar>();
			scrollbar.handleRect = handle;
			scrollbar.targetGraphic = knob;
			scrollbar.direction = Scrollbar.Direction.LeftToRight;
			scroll.viewport = viewport;
			scroll.content = strip;
			scroll.horizontal = true;
			scroll.vertical = false;
			scroll.movementType = ScrollRect.MovementType.Clamped;
			scroll.scrollSensitivity = 0f;
			holder.gameObject.AddComponent<CardWheel>().Step = CardWidth + 8f;
			scroll.horizontalScrollbar = scrollbar;
			scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
			scroll.horizontalScrollbarSpacing = 4f;
			return scroll;
		}

		private void ToggleAbilities()
		{
			abilitiesFolded = !abilitiesFolded;
			FillAbilities();
		}

		/// <summary>An ability card's width, in canvas units.</summary>
		public const float CardWidth = 136f;

		/// <summary>The text size of a card's name.</summary>
		public const float CardNameSize = 17f;

		/// <summary>The text size of a card's line under its name (what it is, or what is wrong with it, beside its icon).</summary>
		public const float CardHintSize = 16f;

		private void Card(Transform parent, WorkbenchSlot slot)
		{
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(10, 10, 6, 6), 2f);
			card.gameObject.name = "Card " + slot.Kind + " " + slot.Level + " " + slot.Index;
			LayoutElement cardSize = Ui.Size(card, CardWidth, flexibleWidth: 0f);
			cardSize.minWidth = CardWidth;
			Image back = card.GetComponent<Image>();
			bool picked = slot.Ability != null && slot.Ability == session.Picked && slot.Kind != WorkbenchSlotKind.Moves;
			Ui.Picked(back, picked);
			if (!picked && slot.Ability == null && slot.Kind != WorkbenchSlotKind.Moves)
			{
				back.color = new Color(1f, 1f, 1f, 0.55f);
			}
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = back;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				ClickCard(slot);
			});
			if (slot.Kind == WorkbenchSlotKind.Moves)
			{
				TextMeshProUGUI way = Ui.Text(card.transform, CharacterWords.Moves(session.Draft.Moves), CardNameSize, true, "text");
				way.gameObject.name = "Card name";
				float wayWide = MovesWidth(way);
				cardSize.preferredWidth = wayWide;
				cardSize.minWidth = wayWide;
				TextLines.Cap(way, MovesLines);
				Ui.Size(way).minHeight = Mathf.Min(way.GetPreferredValues(way.text, wayWide - 20f, 0f).y, CardLines(CardNameSize, MovesLines));
				TextMeshProUGUI change = Ui.Text(card.transform, StudioText.Get("workbench.abilities.click_to_change"), CardHintSize, false, "muted");
				change.gameObject.name = "Card hint";
				change.enableWordWrapping = false;
				change.overflowMode = TextOverflowModes.Ellipsis;
				Ui.Size(change).minHeight = CardLines(CardHintSize, 1);
				return;
			}
			if (slot.Ability == null)
			{
				Ui.Text(card.transform, StudioText.Get("workbench.abilities.pick"), CardNameSize, true, "accent");
				Ui.Text(card.transform, StudioText.Get("workbench.abilities.empty"), CardHintSize, false, "muted");
				return;
			}
			CatalogueAbility known = session.Content?.Catalogue.Ability(slot.Ability);
			TextMeshProUGUI name = Ui.Text(card.transform, WorkbenchAbilities.Name(session.Content, slot.Ability), CardNameSize, true, "text");
			name.gameObject.name = "Card name";
			name.overflowMode = TextOverflowModes.Ellipsis;
			name.maxVisibleLines = 2;
			LayoutElement nameSize = Ui.Size(name);
			nameSize.minHeight = CardLines(CardNameSize, 2);
			nameSize.preferredHeight = nameSize.minHeight;
			HorizontalLayoutGroup foot = Ui.Row(card.transform, 6f, null, "Card foot");
			foot.childAlignment = TextAnchor.UpperLeft;
			bool cast = slot.Kind == WorkbenchSlotKind.Basic || slot.Kind == WorkbenchSlotKind.Pick;
			string lacking = session.AnimationProblems(slot.Ability).Select(p => p["animation"]).FirstOrDefault();
			bool wrong = known == null || (cast && session.AlwaysOn(slot.Ability)) || (slot.Kind == WorkbenchSlotKind.Pick && slot.Index >= CharacterDraft.MostPicksAt(slot.Level)) || lacking != null;
			List<CharacterProblem> needs = wrong ? new List<CharacterProblem>() : session.BodyProblems(slot.Ability);
			bool warned = needs.Count > 0;
			Sprite icon = wrong || warned ? null : WorkbenchIcons.Ability(known?.icon, session.ModRoot);
			if (warned)
			{
				Image mark = Ui.Image(foot.transform, "icon_cross", StudioTheme.Current.ColorOf("slotStatus"), "Card mark");
				mark.raycastTarget = false;
				LayoutElement size = Ui.Size(mark, CardMarkSize, CardMarkSize);
				size.minWidth = CardMarkSize;
				size.minHeight = CardMarkSize;
			}
			if (icon != null)
			{
				Image picture = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
				picture.transform.SetParent(foot.transform, false);
				picture.sprite = icon;
				picture.preserveAspect = true;
				picture.raycastTarget = false;
				LayoutElement size = Ui.Size(picture, CardIconSize, CardIconSize);
				size.minWidth = CardIconSize;
				size.minHeight = CardIconSize;
			}
			string hint = known == null ? StudioText.Get("workbench.abilities.unknown") : cast && session.AlwaysOn(slot.Ability) ? StudioText.Get("workbench.hint.not_a_choice") : slot.Kind == WorkbenchSlotKind.Pick && slot.Index >= CharacterDraft.MostPicksAt(slot.Level) ? StudioText.Get("workbench.hint.too_many") : lacking != null ? StudioText.Get("workbench.hint.no_animation_short", ("animation", WorkbenchAnimations.Label(lacking))) : warned ? BodyNeedChecks.Short(needs[0]) : WorkbenchAbilities.Hint(known.hints);
			if (hint != null)
			{
				TextMeshProUGUI said = Ui.Text(foot.transform, hint, wrong || warned ? CardHintSize - 1f : CardHintSize, false, wrong ? "error" : warned ? "text" : "muted", TextAlignmentOptions.TopLeft);
				said.gameObject.name = wrong ? "Card problem" : warned ? "Card warning" : "Card hint";
				said.enableWordWrapping = true;
				said.maxVisibleLines = 2;
				said.overflowMode = TextOverflowModes.Ellipsis;
				float room = CardWidth - 20f - (icon != null ? CardIconSize + 6f : warned ? CardMarkSize + 6f : 0f);
				LayoutElement saidSize = Ui.Size(said, flexibleWidth: 1f);
				saidSize.minWidth = 0f;
				saidSize.minHeight = Mathf.Min(said.GetPreferredValues(hint, room, 0f).y, CardLines(said.fontSize, 2));
				if (wrong)
				{
					CharacterProblem missing = lacking != null ? session.AnimationProblems(slot.Ability).FirstOrDefault() : null;
					string whole = missing != null ? StudioText.Sentence(CharacterWords.Problem(missing)) : hint;
					Ui.Tooltip(card, () => whole);
				}
				else if (warned)
				{
					string whole = string.Join("\n", needs.Select(n => StudioText.Sentence(CharacterWords.Problem(n))));
					Ui.Tooltip(card, () => whole);
				}
			}
		}

		/// <summary>The most lines an enemy's way of moving takes on its card (the card's height holds them above Click to change).</summary>
		public const int MovesLines = 3;

		/// <summary>The widest an enemy's way-of-moving card gets for its words to read whole in MovesLines lines, in canvas units.</summary>
		public const float MovesMost = 2f * CardWidth + 8f;

		/// <summary>The width of an enemy's way-of-moving card: CardWidth, or wider (in steps, up to MovesMost) while its words need more than MovesLines lines there (a long translation).</summary>
		public static float MovesWidth(TMP_Text way)
		{
			float wide = CardWidth;
			while (wide < MovesMost && way.GetPreferredValues(way.text, wide - 20f, 0f).y > CardLines(way.fontSize, MovesLines) + 1f)
			{
				wide = Mathf.Min(MovesMost, wide + 24f);
			}
			return wide;
		}

		/// <summary>The size of the ability's icon on its card, beside the line under its name (a card saying what is wrong gives that line the icon's room).</summary>
		public const float CardIconSize = 20f;

		/// <summary>The size of the mark on an ability's card whose body lacks something it needs (BodyNeedChecks), in the icon's place before the warning's short words.</summary>
		public const float CardMarkSize = 16f;

		/// <summary>The height of some lines of a card's text of a size (the body font's line height), in canvas units.</summary>
		public static float CardLines(float size, int lines)
		{
			return Mathf.Ceil(size * 1.36f * lines);
		}

		private void NewAbilityCard(Transform parent)
		{
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(10, 10, 6, 6), 2f);
			card.gameObject.name = "New ability";
			Ui.Size(card, CardWidth, flexibleWidth: 0f).minWidth = CardWidth;
			Image back = card.GetComponent<Image>();
			back.color = new Color(1f, 1f, 1f, 0.7f);
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = back;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				EditAbility(null, null);
			});
			Ui.Text(card.transform, StudioText.Get("workbench.abilities.new"), CardNameSize, true, "accent");
			Ui.Text(card.transform, StudioText.Get("workbench.abilities.new_text"), CardHintSize, false, "muted");
		}

		/// <summary>A card clicked: an ability's shows its reach and plays its cast; an empty slot opens the picker; an enemy's way of moving changes.</summary>
		public void ClickCard(WorkbenchSlot slot)
		{
			if (slot.Kind == WorkbenchSlotKind.Moves)
			{
				session.NextMoveWay();
				ShowCaption(StudioText.Get("workbench.caption.moves", ("way", CharacterWords.Moves(session.Draft.Moves))));
				return;
			}
			if (slot.Ability == null)
			{
				PickAbility(slot);
				return;
			}
			session.Picked = slot.Ability;
			pickedSlot = slot;
			FillAbilities();
			FillPicked();
			TryIt(slot.Ability);
		}

		private WorkbenchSlot pickedSlot;

		/// <summary>The narrowest the picked ability's name before its buttons gets when the line is short of room (a longer name ends in "…"; its buttons give way too, as the stage heading's).</summary>
		public const float PickedNameLeast = 120f;

		/// <summary>Under the caption, the clicked ability's name and what can be done to it: Change, Edit, Take out (not the basic attack) and Close.</summary>
		private void FillPicked()
		{
			if (pickedButtons == null)
			{
				return;
			}
			Clear(pickedButtons);
			if (session.Picked == null)
			{
				return;
			}
			WorkbenchSlot slot = pickedSlot;
			TextMeshProUGUI picked = Ui.Text(pickedButtons, StudioText.Get("workbench.under.picked", ("ability", WorkbenchAbilities.Name(session.Content, session.Picked) ?? "")), WorkbenchUi.NoteSize, true, "text", TextAlignmentOptions.MidlineLeft);
			picked.gameObject.name = "Picked name";
			picked.enableWordWrapping = false;
			picked.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(picked).minWidth = Mathf.Min(picked.preferredWidth, PickedNameLeast);
			WorkbenchUi.Small(pickedButtons, StudioText.Get("workbench.abilities.change"), () =>
			{
				if (slot != null)
				{
					ChangeAbility(slot);
				}
			}, ButtonKind.Plain, 70f, FootHeight - 2f);
			WorkbenchUi.Small(pickedButtons, StudioText.Get("workbench.abilities.edit"), () => EditAbility(session.Picked, slot), ButtonKind.Plain, 60f, FootHeight - 2f);
			if (slot != null && slot.Kind != WorkbenchSlotKind.Basic)
			{
				WorkbenchUi.Small(pickedButtons, StudioText.Get("workbench.abilities.take_out"), () =>
				{
					if (slot.Kind == WorkbenchSlotKind.Pick)
					{
						session.SetPick(slot.Level, slot.Index, null);
					}
					else
					{
						session.SetTrait(slot.Index, null);
					}
					Unpick();
				}, ButtonKind.Plain, 70f, FootHeight - 2f);
			}
			WorkbenchUi.Small(pickedButtons, StudioText.Get("common.close"), () =>
			{
				Unpick();
				FillAbilities();
			}, ButtonKind.Plain, 60f, FootHeight - 2f);
			foreach (ThemedButton button in pickedButtons.GetComponentsInChildren<ThemedButton>())
			{
				Yielding(button);
			}
		}

		/// <summary>No ability picked any more: its reach and the hero beside the character go.</summary>
		private void Unpick()
		{
			session.Picked = null;
			pickedSlot = null;
			view?.ClearReach();
			view?.RemoveAlly();
			FillPicked();
		}

		/// <summary>Plays an ability (null: the basic attack) at the opponent on the stage, its reach and area tinted, the numbers floating, and what happened said at the end (an ability that can't reach says how far it is).</summary>
		public void TryIt(string abilityId)
		{
			if (session.Content == null)
			{
				return;
			}
			StudioEvents.Raise("ability.tried", ("ability", abilityId ?? session.Draft.BasicAttack ?? ""));
			string name = WorkbenchAbilities.Name(session.Content, abilityId ?? session.Draft.BasicAttack) ?? "";
			if (session.AlwaysOn(abilityId ?? session.Draft.BasicAttack))
			{
				view?.ClearReach();
				view?.RemoveAlly();
				session.Happened = StudioText.Get("workbench.happened.always_on", ("ability", name));
				ShowCaption("");
				return;
			}
			CastRecord record = session.Cast(abilityId, false, PickedTarget());
			if (record.answer != CastAnswers.Done || view == null || view.Character == null)
			{
				ShowCaption(StudioText.Get("workbench.caption.not_tried", ("ability", name)));
				if (view != null && record.range.Count > 0)
				{
					view.ShowReach(record);
				}
				captionText = abilityId != null && session.AimsAtHex(abilityId) ? StudioText.Get("workbench.caption.aim_hex", ("ability", name)) : StudioText.Get("workbench.caption.not_cast", ("ability", name));
				Happened(record, abilityId);
				return;
			}
			session.Happened = null;
			bool ally = session.CastsWithAlly(abilityId, record);
			ShowCaption(StudioText.Get("workbench.caption.casting", ("ability", name), ("enemy", TargetName(abilityId, record))));
			if (ally)
			{
				view.AddAlly();
			}
			else
			{
				view.RemoveAlly();
			}
			view.Play(record, cast =>
			{
				if (root == null)
				{
					return;
				}
				Happened(record, abilityId);
				ShowCaption(session.Setup.Others.Count() > 1 ? "" : StudioText.Get("workbench.caption.tried", ("ability", name)));
				if (cast.CasterPlay != null && cast.CasterPlay.how != StagePlays.Played)
				{
					ShowCaption(StudioText.Get("workbench.caption.cast_stood_in", ("ability", name), ("animation", WorkbenchAnimations.Label(record.animation ?? ""))));
				}
				if (abilityId != null && session.Picked == abilityId)
				{
					ShowAim();
				}
			});
		}

		private void Happened(CastRecord record, string abilityId = null)
		{
			bool onItself = record.answer == CastAnswers.InvalidTarget && session.OnItself(abilityId ?? session.Draft.BasicAttack);
			string target = TargetName(abilityId, record);
			if (!onItself && session.HexAimed(abilityId, PickedTarget()) && (record.answer == CastAnswers.Done || record.answer == CastAnswers.OutOfRange))
			{
				string all = record.answer == CastAnswers.Done ? EveryoneHappened(record) : WorkbenchWords.HexOutOfReach(record);
				session.Happened = string.IsNullOrEmpty(all) ? StudioText.Get("workbench.happened.nothing") : all;
				RefreshUnder();
				return;
			}
			session.Happened = onItself ? StudioText.Get("workbench.happened.self") : WorkbenchWords.WithStep(record, session.Setup.Caster.hex, NameOf(session), target, session.Setup.Others.Count() > 1 && record.answer == CastAnswers.Done ? EveryoneHappened(record) : WorkbenchWords.Happened(record, target));
			RefreshUnder();
		}

		/// <summary>The game's name of the hero standing beside the character for an ability that helps.</summary>
		private string AllyName => WorkbenchOpponent.OfSource(session.Source, WorkbenchSession.Gerald)?.Name ?? WorkbenchSession.Gerald;

		/// <summary>The picker for a slot holding an ability, with Take out beside Cancel (not for the basic attack, which is never empty): a problem's "Change or take out" fix.</summary>
		private void ChangeOrTakeOut(WorkbenchSlot slot)
		{
			CataloguePicker picker = AbilityPicker(slot);
			if (picker == null)
			{
				return;
			}
			if (slot.Ability != null && slot.Kind != WorkbenchSlotKind.Basic && slot.Kind != WorkbenchSlotKind.Moves)
			{
				picker.Extra(StudioText.Get("workbench.abilities.take_out"), () =>
				{
					if (slot.Kind == WorkbenchSlotKind.Pick)
					{
						session.SetPick(slot.Level, slot.Index, null);
					}
					else
					{
						session.SetTrait(slot.Index, null);
					}
					if (session.Picked == slot.Ability)
					{
						Unpick();
					}
				});
			}
			app.ShowDialog(picker);
		}

		private void PickAbility(WorkbenchSlot slot)
		{
			CataloguePicker picker = AbilityPicker(slot);
			if (picker != null)
			{
				app.ShowDialog(picker);
			}
		}

		/// <summary>The picker that fills an ability slot (only what the game can put there: AbilityOffers; a search finding a left-out ability says where it goes), putting the one picked in and trying it; null without the content.</summary>
		public CataloguePicker AbilityPicker(WorkbenchSlot slot)
		{
			if (session.Content == null)
			{
				return null;
			}
			string title = slot.Kind == WorkbenchSlotKind.Basic ? StudioText.Get("workbench.picker.basic_title") : slot.Kind == WorkbenchSlotKind.Pick ? StudioText.Get("workbench.picker.pick_title", ("level", slot.Level + 1)) : StudioText.Get("workbench.picker.ability_title");
			string intro = slot.Kind == WorkbenchSlotKind.Basic || slot.Kind == WorkbenchSlotKind.Pick ? StudioText.Get("workbench.picker.cast_intro") : StudioText.Get("workbench.picker.ability_intro");
			CataloguePicker picker = new CataloguePicker(title, intro, CataloguePicker.Abilities(session.Content, AbilityOffers.For(slot.Kind, session.Draft.Kind)), item =>
			{
				switch (slot.Kind)
				{
					case WorkbenchSlotKind.Basic:
						session.SetBasicAttack(item.Id);
						break;
					case WorkbenchSlotKind.Pick:
						session.SetPick(slot.Level, slot.Index, item.Id);
						break;
					default:
						session.SetTrait(slot.Index, item.Id);
						break;
				}
				session.Picked = item.Id;
				pickedSlot = new WorkbenchSlot { Kind = slot.Kind, Level = slot.Level, Index = slot.Kind == WorkbenchSlotKind.Pick ? Math.Min(slot.Index, session.Draft.Picks[slot.Level].Count - 1) : slot.Index, Ability = item.Id };
				FillAbilities();
				FillPicked();
				TryIt(item.Id);
			});
			if (slot.Kind == WorkbenchSlotKind.Basic || slot.Kind == WorkbenchSlotKind.Pick)
			{
				string where = session.Draft.Kind == CharacterKind.Hero ? StudioText.Get("workbench.picker.left_out_hero") : StudioText.Get("workbench.picker.left_out_enemy");
				picker.LeavingOut(CataloguePicker.Abilities(session.Content, CataloguePicker.AlwaysOnOnly), left => StudioText.Get("workbench.picker.left_out", ("ability", left.Name), ("where", where)));
			}
			return picker;
		}

		/// <summary>Opens the ability editor (through AbilityEditing) for an ability (null: a new one) and comes back to the workbench when it's done, the content read again (other abilities may have been saved there); only the ability it was opened for counts: a new one saved goes into the slot, or into the first free pick (the AI's abilities for an enemy), one saved under another id takes its place; other abilities made or copied there never go into a slot. One of the game's own abilities, or another mod's, can't be changed in the mod: Edit asks first to make a copy of it (AbilityCopy.OfGame, AbilityCopy.OfMod). While there's no editor, says it's coming.</summary>
		public void EditAbility(string abilityId, WorkbenchSlot slot)
		{
			if (!AbilityEditing.Available)
			{
				ShowCaption(StudioText.Get("workbench.abilities.editor_coming"));
				SayRight(StudioText.Get("workbench.abilities.editor_coming"));
				return;
			}
			if (abilityId != null && GameOnly(abilityId))
			{
				AskCopyOfGameAbility(abilityId, slot);
				return;
			}
			StudioMod from = abilityId == null ? null : OtherModOf(abilityId);
			if (from != null)
			{
				AskCopyOfModAbility(abilityId, from, slot);
				return;
			}
			AbilityEditing.Open(new AbilityEditRequest
			{
				ModFolder = session.ModRoot,
				AbilityId = abilityId,
				CasterUnit = session.CastUnit,
				Done = saved =>
				{
					session.Ready();
					app.Show(new WorkbenchPage(session));
					if (string.IsNullOrEmpty(saved))
					{
						return;
					}
					if (abilityId != null && saved != abilityId)
					{
						session.Replace(abilityId, saved);
					}
					else if (abilityId == null)
					{
						if (session.Draft.Kind == CharacterKind.Hero)
						{
							int level = session.FreePickLevel();
							if (level < 0 || !session.SetPick(level, session.Draft.Picks[level].Count, saved))
							{
								session.Touch(WorkbenchChange.Abilities);
								(app.Page as WorkbenchPage)?.ShowCaption(StudioText.Get("workbench.abilities.no_free_choice", ("ability", WorkbenchAbilities.Name(session.Content, saved))));
							}
						}
						else
						{
							session.SetTrait(session.Draft.Traits.Count, saved);
						}
					}
					else
					{
						session.Touch(WorkbenchChange.Abilities);
					}
				}
			});
		}

		/// <summary>Whether an ability is only the game's (not one of the mod's own files), so the mod can't change it.</summary>
		private bool GameOnly(string abilityId)
		{
			return AbilityFiles.Load(session.ModRoot, abilityId) == null && session.Content?.Catalogue.Abilities.Any(a => a.id == abilityId && a.mod == null) == true;
		}

		/// <summary>The other mod of the folder an ability comes from when it isn't one of this mod's own (so this mod can't change it), else null.</summary>
		private StudioMod OtherModOf(string abilityId)
		{
			if (AbilityFiles.Load(session.ModRoot, abilityId) != null)
			{
				return null;
			}
			string modId = session.Content?.Catalogue.Abilities.FirstOrDefault(a => a.id == abilityId)?.mod;
			List<StudioMod> others = OtherMods.Of(session.ModRoot);
			return others.FirstOrDefault(m => m.Id == modId && OtherMods.AbilityIdsIn(m.Root).Contains(abilityId)) ?? others.FirstOrDefault(m => OtherMods.AbilityIdsIn(m.Root).Contains(abilityId));
		}

		/// <summary>Edit on another mod's ability: asks first (this mod can't change it, so Make a copy writes "&lt;name&gt; copy" into it with its icon's picture, AbilityCopy.OfMod), then puts the copy in the ability's slot (everywhere it is when no slot is known), says so with Undo to put the other mod's back, and opens the copy on the ability screen; once nothing else uses the other mod, saving takes it out of the mods this one needs (ModNeeds).</summary>
		private void AskCopyOfModAbility(string abilityId, StudioMod from, WorkbenchSlot slot)
		{
			string name = AbilityFiles.NameOf(from.Root, abilityId, StudioText.Current.Code);
			string character = NameOf(session);
			app.ShowDialog(new ConfirmDialog(StudioText.Get("workbench.abilities.copy_mod.title", ("ability", name)), StudioText.Get("workbench.abilities.copy_mod.text", ("ability", name), ("from", from.Name), ("mod", StudioMods.Read(session.ModRoot).Name), ("character", character)), StudioText.Get("workbench.abilities.copy_mod.go"), () =>
			{
				string copied;
				try
				{
					copied = AbilityCopy.OfMod(session.ModRoot, session.Content, from.Root, abilityId, session.CastUnit);
				}
				catch (Exception failed) when (failed is ModChangeBlocked || failed is ModChangeFailed || ModChange.IsFileProblem(failed))
				{
					app.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("copy_ability.failed_title", ("name", NameLine.Marker)), name, null, failed, session.ModRoot));
					return;
				}
				if (copied == null)
				{
					ShowCaption(StudioText.Get("workbench.abilities.copy_mod.failed", ("ability", name), ("from", from.Name)));
					return;
				}
				session.Ready();
				if (slot != null)
				{
					PutInSlot(slot, copied);
				}
				else
				{
					session.Replace(abilityId, copied);
					session.Picked = copied;
				}
				session.Happened = StudioText.Get("workbench.abilities.copy_mod.done", ("copy", WorkbenchAbilities.Name(session.Content, copied) ?? copied), ("ability", name), ("from", from.Name));
				EditAbility(copied, slot == null ? null : new WorkbenchSlot { Kind = slot.Kind, Level = slot.Level, Index = slot.Index, Ability = copied });
			}) { GoKind = ButtonKind.Primary });
		}

		/// <summary>Edit on one of the game's own abilities: asks first (it can't be changed in the mod, so Make a copy writes "&lt;name&gt; copy" into it, AbilityCopy), then puts the copy in the ability's slot (everywhere it is when no slot is known), says so with Undo to put the game's back, and opens the copy on the ability screen.</summary>
		private void AskCopyOfGameAbility(string abilityId, WorkbenchSlot slot)
		{
			string name = WorkbenchAbilities.Name(session.Content, abilityId) ?? abilityId;
			string character = NameOf(session);
			app.ShowDialog(new ConfirmDialog(StudioText.Get("workbench.abilities.copy_game.title", ("ability", name)), StudioText.Get("workbench.abilities.copy_game.text", ("ability", name), ("mod", StudioMods.Read(session.ModRoot).Name), ("character", character)), StudioText.Get("workbench.abilities.copy_game.go"), () =>
			{
				string copied;
				try
				{
					copied = AbilityCopy.OfGame(session.ModRoot, session.Content, abilityId, session.CastUnit);
				}
				catch (Exception failed) when (ModChange.IsFileProblem(failed))
				{
					app.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("copy_ability.failed_title", ("name", NameLine.Marker)), name, null, failed, session.ModRoot));
					return;
				}
				if (copied == null)
				{
					ShowCaption(StudioText.Get("workbench.abilities.copy_game.failed", ("ability", name)));
					return;
				}
				session.Ready();
				if (slot != null)
				{
					PutInSlot(slot, copied);
				}
				else
				{
					session.Replace(abilityId, copied);
					session.Picked = copied;
				}
				session.Happened = StudioText.Get("workbench.abilities.copy_game.done", ("copy", WorkbenchAbilities.Name(session.Content, copied) ?? copied), ("ability", name));
				EditAbility(copied, slot == null ? null : new WorkbenchSlot { Kind = slot.Kind, Level = slot.Level, Index = slot.Index, Ability = copied });
			}) { GoKind = ButtonKind.Primary });
		}

		private void FillProblems()
		{
			Clear(problemsBox);
			problemsBox.gameObject.SetActive(problemsOpen);
			if (!problemsOpen)
			{
				return;
			}
			problemsBox.anchorMin = new Vector2(1f, 1f);
			problemsBox.anchorMax = new Vector2(1f, 1f);
			problemsBox.pivot = new Vector2(1f, 1f);
			problemsBox.anchoredPosition = new Vector2(-Mathf.Max(ProblemsRight, DockPad), -ProblemsTop);
			problemsBox.sizeDelta = Vector2.zero;
			Image back = UiAnchors.Register("workbench.problems_list", Ui.Image(problemsBox, "panel", null, "Problems list"));
			RectTransform rect = back.rectTransform;
			rect.anchorMin = new Vector2(1f, 1f);
			rect.anchorMax = new Vector2(1f, 1f);
			rect.pivot = new Vector2(1f, 1f);
			rect.anchoredPosition = Vector2.zero;
			rect.sizeDelta = new Vector2(620f, 100f);
			VerticalLayoutGroup column = back.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(18, 18, 14, 18);
			column.spacing = 8f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			ContentSizeFitter fit = back.gameObject.AddComponent<ContentSizeFitter>();
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			List<CharacterProblem> problems = WorkbenchWords.Listed(session.Problems(), session.Draft.Body);
			HorizontalLayoutGroup head = Ui.Row(back.transform, 10f);
			TextMeshProUGUI title = Ui.Text(head.transform, WorkbenchWords.Pill(problems), 24f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(title, flexibleWidth: 1f);
			WorkbenchUi.Small(head.transform, StudioText.Get("common.close"), () =>
			{
				problemsOpen = false;
				FillProblems();
			}, ButtonKind.Plain, 70f, 38f);
			TextMeshProUGUI state = Ui.Text(back.transform, StudioText.Sentence(GameCheckWords.State(session.GameChecks, session.GameChecks.Findings.Where(f => problems.Any(p => p.Code == GameCheckWords.Prefix + f.Code)))), WorkbenchUi.NoteSize, false, "muted");
			state.gameObject.name = "Game checks state";
			problemsScroll = Ui.List(back.transform, out RectTransform rows, 8f);
			problemsScroll.name = "Problems rows";
			problemsList = rows;
			foreach (CharacterProblem problem in problems.Where(p => p.Severity != ProblemSeverity.Note))
			{
				ProblemRow(problem);
			}
			List<CharacterProblem> notes = problems.Where(p => p.Severity == ProblemSeverity.Note).ToList();
			if (notes.Count > 0)
			{
				Ui.Text(rows, StudioText.Get("workbench.problems.notes"), WorkbenchUi.RowSize, true, "muted");
				foreach (CharacterProblem note in notes.Take(4))
				{
					ProblemRow(note);
				}
			}
			if (problems.Count == 0)
			{
				Ui.Text(rows, StudioText.Get("workbench.problems.none_text"), WorkbenchUi.RowSize, false, "muted");
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
			LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
			float wanted = LayoutUtility.GetPreferredHeight(rows);
			float room = root.rect.height - ProblemsTop - LayoutUtility.GetPreferredHeight((RectTransform)head.transform) - column.padding.vertical - column.spacing - ProblemsMargin;
			Ui.Size(problemsScroll, height: room > 0f ? Mathf.Min(wanted, Mathf.Max(ProblemsLeast, room)) : wanted);
		}

		/// <summary>How far under the workbench's top the problems list opens (under the top bar and its pill), in canvas units.</summary>
		public const float ProblemsTop = TopHeight + 12f;

		/// <summary>The room kept between the problems list and the window's bottom; a list taller than the room scrolls.</summary>
		public const float ProblemsMargin = 12f;

		/// <summary>The least height the problems' rows keep when the window is short.</summary>
		public const float ProblemsLeast = 160f;

		private ScrollRect problemsScroll;

		/// <summary>The problems list's rows (they scroll when there are more than the window holds), or null while it is closed.</summary>
		public ScrollRect ProblemsRows => problemsOpen ? problemsScroll : null;

		private RectTransform problemsList;

		private void ProblemRow(CharacterProblem problem)
		{
			VerticalLayoutGroup card = Ui.Card(problemsList, Ui.Pad(14, 14, 8, 10), 4f);
			card.GetComponent<Image>().color = problem.Severity == ProblemSeverity.Error ? new Color(1f, 0.93f, 0.93f) : problem.Severity == ProblemSeverity.Warning ? new Color(1f, 0.97f, 0.88f) : Color.white;
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
			TextMeshProUGUI text = Ui.Text(row.transform, StudioText.Sentence(CharacterWords.Problem(problem)), WorkbenchUi.RowSize, false, problem.Severity == ProblemSeverity.Error ? "error" : "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(text, flexibleWidth: 1f);
			string more = CharacterWords.More(problem);
			if (more != null)
			{
				Ui.Text(card.transform, StudioText.Sentence(more), WorkbenchUi.NoteSize, false, "muted").gameObject.name = "Problem more words";
			}
			if (WorkbenchSession.HasFix(problem))
			{
				FixButton(row.transform, problem, problem.Fix, ButtonKind.Primary);
			}
			List<string> moreFixes = problem.MoreFixes.Where(f => f != problem.Fix && WorkbenchSession.HasFix(f)).ToList();
			if (moreFixes.Count > 0)
			{
				FlowLayout others = SentenceView.Flow(card.transform, "Problem more fixes");
				others.wordGap = 8f;
				others.lineGap = 6f;
				foreach (string other in moreFixes)
				{
					FixButton(others.transform, problem, other, ButtonKind.Plain);
				}
			}
		}

		/// <summary>A button carrying out one of a problem's fixes (its Fix or one of its MoreFixes), its words wrapping at most 260 wide.</summary>
		private void FixButton(Transform parent, CharacterProblem problem, string code, ButtonKind kind)
		{
			ThemedButton fix = WorkbenchUi.Small(parent, CharacterWords.Fix(problem, code), () => Fix(problem, code), kind, 90f, 40f);
			fix.name = "Fix " + code;
			LayoutElement size = fix.GetComponent<LayoutElement>();
			float wide = Mathf.Min(size.preferredWidth, 260f);
			size.preferredWidth = wide;
			size.minWidth = wide;
			fix.label.enableWordWrapping = true;
			fix.label.fontSize = 17f;
			size.preferredHeight = Mathf.Max(40f, fix.label.GetPreferredValues(fix.label.text, wide - 20f, 0f).y + 16f);
			size.minHeight = size.preferredHeight;
		}

		/// <summary>Carries out a problem's fix as its button in the problems list does (the import's report opens the workbench with one).</summary>
		public void FixProblem(CharacterProblem problem)
		{
			Fix(problem);
		}

		private void Fix(CharacterProblem problem)
		{
			Fix(problem, problem.Fix);
		}

		/// <summary>Carries out one of a problem's fixes (by its code): the session's own, or the picker, field or page the workbench opens for it.</summary>
		public void Fix(CharacterProblem problem, string code)
		{
			WorkbenchFix fix = session.Fix(problem, code);
			string Value(string name) => problem.FixValues.TryGetValue(name, out string value) ? value : null;
			switch (fix)
			{
				case WorkbenchFix.PlaysAs:
					problemsOpen = false;
					FillProblems();
					ShowPlaysAs(Value("asked"));
					break;
				case WorkbenchFix.DrawArt:
					problemsOpen = false;
					FillProblems();
					OpenArtProgram();
					break;
				case WorkbenchFix.AddPoint:
					problemsOpen = false;
					FillProblems();
					AnimationDetailsPage points = new AnimationDetailsPage(session, Value("animation") ?? "Stand");
					app.Show(points);
					points.AddPoint(Value("point"));
					break;
				case WorkbenchFix.AddMoment:
					problemsOpen = false;
					FillProblems();
					AnimationDetailsPage timing = new AnimationDetailsPage(session, Value("animation") ?? "Stand");
					app.Show(timing);
					timing.AddMoment(Value("moment"));
					break;
				case WorkbenchFix.EditAbility:
					problemsOpen = false;
					FillProblems();
					EditAbility(Value("ability"), SlotFor(problem));
					break;
				case WorkbenchFix.PickBody:
					problemsOpen = false;
					FillProblems();
					ChangeBody();
					break;
				case WorkbenchFix.PickBasicAttack:
					problemsOpen = false;
					FillProblems();
					PickAbility(new WorkbenchSlot { Kind = WorkbenchSlotKind.Basic, Ability = session.Draft.BasicAttack });
					break;
				case WorkbenchFix.PickAbility:
					problemsOpen = false;
					FillProblems();
					PickAbility(SlotFor(problem));
					break;
				case WorkbenchFix.Name:
					problemsOpen = false;
					FillProblems();
					TMP_InputField field = top.GetComponentInChildren<TMP_InputField>();
					if (field != null && Application.isPlaying)
					{
						field.ActivateInputField();
					}
					break;
				case WorkbenchFix.Ai:
					problemsOpen = false;
					FillProblems();
					app.ShowDialog(new CharacterAiDialog(session));
					break;
				case WorkbenchFix.UnitFile:
					problemsOpen = false;
					FillProblems();
					OpenUnitFile(true);
					break;
				case WorkbenchFix.Timing:
					problemsOpen = false;
					FillProblems();
					app.Show(new AnimationDetailsPage(session, "Stand"));
					break;
				case WorkbenchFix.ChangeAbility:
					problemsOpen = false;
					FillProblems();
					string changed = problem.FixValues.TryGetValue("ability", out string named) ? named : null;
					if (session.Draft.Kind == CharacterKind.Hero && session.Draft.Traits.Contains(changed))
					{
						app.ShowDialog(new AlwaysHasDialog(session));
					}
					else
					{
						ChangeOrTakeOut(SlotFor(problem));
					}
					break;
				default:
					if (fix != WorkbenchFix.Done && CharacterPanelChecks.Owns(problem))
					{
						problemsOpen = false;
						FillProblems();
						if (problem.Fix == PanelProblems.FixWrite && session.Draft.Kind == CharacterKind.Hero)
						{
							app.Show(new HeroPage(session));
						}
						else if (problem.Fix == PanelProblems.FixWrite)
						{
							OpenWords(problem.FixValues.TryGetValue("language", out string language) ? language : null);
						}
						else
						{
							OpenSounds();
						}
						break;
					}
					FillProblems();
					break;
			}
		}

		/// <summary>Where a panel opened over the stats lies: the row of the body, the stage and the stats (its right end, the stats column's width), so the top bar, the status line and the abilities strip stay in view; null before the page is laid out.</summary>
		public RectTransform PanelArea => middle;

		/// <summary>Opens the Sounds panel over the stats, beside the stage (CharacterSoundsPanel).</summary>
		public DockedPanel OpenSounds()
		{
			DockedPanel panel = root == null ? null : CharacterSoundsPanel.Open(this, root, app);
			KeepBesideCard();
			return panel;
		}

		/// <summary>Opens the Words panel over the stats (CharacterWordsPanel), writing in a language (null: as last time).</summary>
		public DockedPanel OpenWords(string language)
		{
			DockedPanel panel = root == null ? null : CharacterWordsPanel.Open(this, root, app, language);
			KeepBesideCard();
			return panel;
		}

		/// <summary>The slot a problem's ability fix fills: the one holding the ability named, else the first free pick at the level named.</summary>
		private WorkbenchSlot SlotFor(CharacterProblem problem)
		{
			string ability = problem.FixValues.TryGetValue("ability", out string named) ? named : null;
			foreach (WorkbenchSlotGroup group in WorkbenchAbilities.Groups(session.Draft))
			{
				WorkbenchSlot holding = group.Slots.FirstOrDefault(s => ability != null && s.Ability == ability);
				if (holding != null)
				{
					return holding;
				}
			}
			int level = problem.FixValues.TryGetValue("level", out string place) && int.TryParse(place, NumberStyles.Integer, CultureInfo.InvariantCulture, out int at) ? Math.Max(0, Math.Min(2, at - 1)) : 0;
			return new WorkbenchSlot { Kind = session.Draft.Kind == CharacterKind.Hero ? WorkbenchSlotKind.Pick : WorkbenchSlotKind.Trait, Level = level, Index = session.Draft.Kind == CharacterKind.Hero ? session.Draft.Picks[level].Count : session.Draft.Traits.Count };
		}

		/// <summary>The background checks ended: the pill and the problems list show what they found.</summary>
		private void OnGameChecked()
		{
			if (root == null)
			{
				return;
			}
			UpdateTop();
			if (problemsOpen)
			{
				FillProblems();
			}
		}

		private void OnChanged(WorkbenchChange change)
		{
			if (root == null)
			{
				return;
			}
			ClearAnswer();
			switch (change)
			{
				case WorkbenchChange.Name:
					FillSubtitle();
					break;
				case WorkbenchChange.Kind:
					string against = opponent?.Unit;
					RefreshOpponent();
					FillSubtitle();
					FillStats();
					FillAbilities();
					view?.RedrawOpponent();
					view?.RedrawCharacter();
					if (opponent?.Unit != against)
					{
						Forget();
						ShowCaption(StudioText.Get("workbench.caption.hint"));
					}
					break;
				case WorkbenchChange.Level:
					FillSubtitle();
					FillStats();
					break;
				case WorkbenchChange.Stats:
					FillSubtitle();
					FillStats();
					break;
				case WorkbenchChange.Body:
				case WorkbenchChange.Art:
					if (change == WorkbenchChange.Art && session.ArtProblem != null)
					{
						SayRight(session.ArtProblemShort ?? session.ArtProblem);
					}
					if (change == WorkbenchChange.Body)
					{
						Forget();
						if (bodyList != null && bodyList.content != null)
						{
							bodyList.content.anchoredPosition = Vector2.zero;
						}
						if (session.Watcher != null && session.ArtReport == null)
						{
							ShowCaption(StudioText.Get("workbench.caption.art"));
						}
					}
					view?.RedrawCharacter();
					FillBody();
					break;
				case WorkbenchChange.Abilities:
					FillAbilities();
					FillStats();
					FillPicked();
					break;
				case WorkbenchChange.Opponent:
					RefreshOpponent();
					view?.RedrawOpponent();
					FillStats();
					Forget();
					ShowCaption(StudioText.Get("workbench.caption.hint"));
					break;
				case WorkbenchChange.Saved:
					FillSubtitle();
					FillAbilities();
					view?.RedrawCharacter();
					break;
				case WorkbenchChange.Fields:
					FillStats();
					view?.RedrawCharacter();
					break;
			}
			UpdateTop();
			if (problemsOpen)
			{
				FillProblems();
			}
			UpdateStatus();
		}

		/// <summary>A frame after the character was drawn again (its size known): its own art fitted when far off a hero's size, and the body panel's size shown.</summary>
		private System.Collections.IEnumerator AfterAFrame()
		{
			yield return null;
			if (root != null)
			{
				FitIfFarOff();
				FillBody();
			}
		}

		private void RefreshOpponent()
		{
			opponent = WorkbenchOpponent.Of(session.Content, session.Source, session.Opponent);
			if (againstButton != null)
			{
				AgainstLabel();
				Yielding(againstButton);
			}
		}

		private void UpdateStatus()
		{
			if (statusLeft == null)
			{
				return;
			}
			Func<string, string> sentence;
			string named;
			if (!session.Draft.Saved)
			{
				sentence = id => StudioText.Get("workbench.status.new", ("id", id));
				named = session.Draft.Id;
			}
			else
			{
				bool unsaved = session.Unsaved;
				sentence = name => unsaved ? StudioText.Get("workbench.status.changed", ("name", name)) : StudioText.Get("workbench.status.saved", ("name", name));
				named = NameOf(session);
			}
			LayoutElement savedSize = statusLeft.GetComponent<LayoutElement>();
			if (savedSize != null && statusLeft.transform.parent != null && statusLeft.transform.parent.name == "Status notes")
			{
				float whole = statusLeft.GetPreferredValues(sentence(named ?? "")).x + 4f;
				NotesShare share = statusLeft.transform.parent.GetComponent<NotesShare>();
				if (share != null)
				{
					share.SavedFloor = statusLeft.GetPreferredValues(sentence("")).x + NameInSentence.Least + 8f;
				}
				if (share != null && !Mathf.Approximately(share.SavedWhole, whole))
				{
					share.SavedWhole = whole;
					savedSize.preferredWidth = whole;
					savedSize.minWidth = Mathf.Max(SavedStateLeast, Mathf.Min(whole, SavedStateMost));
					LayOutStatus();
				}
			}
			NameInSentence.Say(statusLeft, sentence, named);
			string problem = SendProblem() ?? (liveNote != null && liveNote.Showing && showInGame?.Offer?.CloseFirst != true ? showInGame?.Reason : showInGame?.Hint);
			string place = GamePlace();
			string shown = statusRight.text;
			if (!string.IsNullOrEmpty(shown) && shown != lastSendProblem && shown != answerShown)
			{
				answerShown = shown;
				answerPlace = place;
			}
			bool stale = !string.IsNullOrEmpty(shown) && shown == answerShown && answerPlace != place && showInGame?.IsAsking != true;
			if (string.IsNullOrEmpty(shown) || shown == lastSendProblem || stale)
			{
				statusRight.text = problem ?? "";
				answerShown = null;
			}
			lastSendProblem = problem;
			if (app != null && app.Page == this)
			{
				app.RefreshTitle();
			}
		}

		/// <summary>Lays the status lines out again at once (what is saved got a width for its new words; the whole workbench first when the lines haven't been laid out yet), so what is saved is fitted to the room it really has, not the room its last words had.</summary>
		private void LayOutStatus()
		{
			if (statusRow == null || root == null)
			{
				return;
			}
			if (Mathf.Abs(statusRow.rect.width - root.rect.width) > 1f)
			{
				LayoutRebuilder.ForceRebuildLayoutImmediate(root);
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(statusRow);
		}

		private string lastSendProblem;

		private string answerShown;

		private string answerPlace;

		/// <summary>Says an answer on the status line's right (a save, Send to game's), kept until the character changes or the game's place does (UpdateStatus).</summary>
		public void SayRight(string text)
		{
			if (statusRight == null)
			{
				return;
			}
			statusRight.text = text ?? "";
			answerShown = string.IsNullOrEmpty(text) ? null : text;
			answerPlace = GamePlace();
		}

		/// <summary>Where the game is now (its context's place), or null with no game; while it is busy (changing screens, reading the mods again) the place it was in before. An answer on the status line's right is let go once this changes, so the line follows the game, but not for the busy moment the game's own reload makes (F12-01: the answer to a Send came while the game was busy and was let go as it came back to the same place).</summary>
		private string GamePlace()
		{
			GameLink link = app?.Link;
			string place = link != null && link.Connected ? link.Context.Place : null;
			if (place != GameState.Busy)
			{
				settledPlace = place;
			}
			return settledPlace;
		}

		private string settledPlace;

		/// <summary>Where the fight going on has another level of the character than the one shown (and not that one), in words for the live note ("Sent, but the fight has Bog Troll at level 1"), else null.</summary>
		private string OtherLevelInFight()
		{
			GameLink link = app?.Link;
			FightContext fight = link != null && link.Connected ? link.Context.Fight : null;
			if (fight == null)
			{
				return null;
			}
			List<string> levels = session.Draft.LevelIds.ToList();
			string shown = session.Shown.UnitId;
			if (fight.Units.Any(u => u.Def == shown))
			{
				return null;
			}
			int level = fight.Units.Select(u => levels.IndexOf(u.Def)).Where(i => i >= 0).DefaultIfEmpty(-1).Min();
			return level < 0 ? null : StudioText.Get("live.refreshed.other_level", ("thing", NameOf(session)), ("level", level + 1));
		}

		/// <summary>Takes an answer (a save that failed, the game's reply, Show in game's) off the status line's right once the character changes again, so the line never says something that is no longer true; why Send to game can't be used comes back in its place.</summary>
		private void ClearAnswer()
		{
			if (statusRight != null && statusRight.text != lastSendProblem)
			{
				statusRight.text = "";
			}
		}

		/// <summary>How far under the page's top edge the status line (with its notes) ends, in canvas units (as laid out; before that the top bar and the status line's fixed height).</summary>
		public float StatusBottom
		{
			get
			{
				if (statusRow == null || root == null || statusRow.rect.height <= 0f)
				{
					return TopHeight + RowGap + StatusHeight + NotesHeight;
				}
				Vector3[] corners = new Vector3[4];
				statusRow.GetWorldCorners(corners);
				return root.rect.yMax - root.InverseTransformPoint(corners[0]).y;
			}
		}


		private void ShowCaption(string text)
		{
			captionText = text;
			artCaption = text == StudioText.Get("workbench.caption.art");
			RefreshUnder();
		}

		private void Moved(BoardHex hex)
		{
			ShowAim();
		}

		/// <summary>Shows or hides the size guide (a game unit behind the character) and says what it is.</summary>
		public void ToggleGuide()
		{
			session.SizeGuide = !session.SizeGuide;
			Face(guideButton, session.SizeGuide ? ButtonKind.Primary : ButtonKind.Plain);
			view?.RedrawGuide();
			if (session.SizeGuide)
			{
				ShowCaption(StudioText.Get("workbench.caption.guide", ("unit", view != null && view.GuideUnit == WorkbenchSession.Gerald ? StudioText.Get("workbench.stage.guide") : StudioText.Get("workbench.stage.guide_enemy"))));
			}
			if (view != null)
			{
				view.GuideName.text = view.GuideUnit == WorkbenchSession.Gerald ? StudioText.Get("workbench.stage.guide") : StudioText.Get("workbench.stage.guide_enemy");
			}
		}

		/// <summary>Opens or closes the problems list under the pill.</summary>
		public void ToggleProblems()
		{
			problemsOpen = !problemsOpen;
			FillProblems();
		}

		/// <summary>Whether the problems list is open.</summary>
		public bool ProblemsOpen => problemsOpen;

		/// <summary>Shows the stats kept under "More stats" in place of the main ones, or the main ones again.</summary>
		public void ToggleMoreStats()
		{
			moreStats = !moreStats;
			statsScroll = 1f;
			statsScrollSet = true;
			FillStats();
		}

		/// <summary>Folds every section to its heading's line, or opens them all again.</summary>
		public void FoldAll(bool folded)
		{
			bodyFolded = folded;
			statsFolded = folded;
			abilitiesFolded = folded;
			FillBody();
			FillStats();
			FillAbilities();
		}

		private void ChangeBody()
		{
			app.ShowDialog(new BodyDialog(() =>
			{
				if (session.Content == null)
				{
					return;
				}
				app.ShowDialog(new CataloguePicker(StudioText.Get("workbench.picker.body_title"), StudioText.Get("workbench.picker.body_intro"), CataloguePicker.Units(session.Content, session.Source, true), item =>
				{
					CatalogueUnit unit = session.Content.Catalogue.Unit(item.Id);
					if (unit != null)
					{
						session.UseGameBody(unit.model, unit.rig);
						ShowCaption(StudioText.Get("workbench.caption.body", ("unit", item.Name)));
					}
				}));
			}, RepaintBody, () => app.ShowDialog(new ArtSourceDialog(session, () =>
			{
				ShowCaption(StudioText.Get("workbench.caption.art"));
			}))));
		}

		/// <summary>Repainting a game unit's body: a picker of the game's units (those the game draws with its own rig), then the paint file's format (RepaintDialog).</summary>
		public void RepaintBody()
		{
			if (session.Content == null)
			{
				return;
			}
			List<PickerItem> units = CataloguePicker.Units(session.Content, session.Source, true, true);
			app.ShowDialog(new CataloguePicker(StudioText.Get("workbench.picker.repaint_title"), StudioText.Get("workbench.picker.repaint_intro"), units, item =>
			{
				CatalogueUnit unit = session.Content.Catalogue.Unit(item.Id);
				if (unit != null)
				{
					app.ShowDialog(new RepaintDialog(session, item.Name, unit.model, unit.rig, () => ShowCaption(StudioText.Get("workbench.caption.repaint", ("unit", item.Name), ("file", System.IO.Path.GetFileName(session.ArtSource ?? ""))))));
				}
			}));
		}

		private bool artCaption;

		/// <summary>After the character's own art was read for the first time with no size of its own (or when asked): sized to a game hero's height (Size 100%), and said; the "reading your art" caption then says it was read.</summary>
		public void FitIfFarOff(bool asked = false)
		{
			if (session.ArtReport == null || session.Watcher == null)
			{
				return;
			}
			bool fitted = asked ? session.SetSizePercent(100) : session.SizeIfWanted();
			if (fitted)
			{
				ShowCaption(StudioText.Get("workbench.caption.fitted", ("pixels", session.StandPixels)));
				sizeSaid = captionText;
				artCaption = true;
			}
			else if (artCaption)
			{
				ShowCaption(session.ArtReport.HasErrors || session.BodyErrors().Count > 0 ? StudioText.Get("workbench.caption.art_problem") : captionText == StudioText.Get("workbench.caption.art") ? StudioText.Plural("workbench.caption.art_read", session.ArtReport.Animations.Count) : captionText);
				artCaption = true;
			}
		}

		private void Resize(float by)
		{
			if (!session.StepSize(by > 0 ? 1 : -1))
			{
				SaidWriteProblem(StudioText.Get("workbench.size.not_changed"));
				return;
			}
			SaySize();
		}

		/// <summary>Says on the right why a change written at once wasn't made (the computer wouldn't let it be written), when that is why.</summary>
		private void SaidWriteProblem(string what)
		{
			if (session.WriteProblem != null)
			{
				SayRight(StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(what)), ("second", session.WriteProblem)));
			}
		}

		/// <summary>Sizes the character's own art to a game hero's height (Size 100%).</summary>
		public void FitToHero()
		{
			if (!session.SetSizePercent(100))
			{
				SaidWriteProblem(StudioText.Get("workbench.size.not_changed"));
				return;
			}
			SaySize();
		}

		/// <summary>The caption last shown saying the art's size, or null.</summary>
		private string sizeSaid;

		/// <summary>After a change of size, while the caption still says the art's size: says the size it is now (as tall as a game hero at 100%, else its share of one).</summary>
		private void SaySize()
		{
			if (sizeSaid == null || captionText != sizeSaid || !session.SizeShown.HasValue)
			{
				return;
			}
			int percent = session.SizeShown.Value;
			ShowCaption(percent == 100 ? StudioText.Get("workbench.caption.fitted", ("pixels", session.StandPixels)) : StudioText.Get("workbench.caption.resized", ("size", StudioText.Get("workbench.art.size_value", ("percent", percent))), ("fit", StudioText.Get("workbench.art.fit"))));
			sizeSaid = captionText;
		}

		private void PickOpponent()
		{
			if (session.Content == null)
			{
				return;
			}
			app.ShowDialog(new CataloguePicker(StudioText.Get("workbench.picker.opponent_title"), StudioText.Get("workbench.picker.opponent_intro"), CataloguePicker.Units(session.Content, session.Source, false), item => session.UseOpponent(item.Id)));
		}

		/// <summary>Saves the character; the status line's left says it is saved, its right why it couldn't be. Save says Saving… and is greyed at once, the save (which reads the mod again, about a second) running once that is drawn (StudioFrames.AfterDrawn; at once outside Play mode).</summary>
		public void Save()
		{
			if (saving)
			{
				return;
			}
			saving = true;
			UpdateTop();
			StudioFrames.AfterDrawn(app, () =>
			{
				saving = false;
				string why = session.Save();
				if (root == null)
				{
					return;
				}
				SayRight(why != null ? StudioText.Get("workbench.save.failed", ("why", why)) : "");
				UpdateTop();
				UpdateStatus();
			});
		}

		/// <summary>Whether Send to game is still working on its last click (saving, or waiting for the game's answer, for at most SendingSeconds).</summary>
		public bool Sending => sendingSince >= 0f && Time.realtimeSinceStartup - sendingSince < SendingSeconds;

		/// <summary>Send to game has finished with its click (answered, refused, or it couldn't save): it works again.</summary>
		private void Sent()
		{
			sendingSince = -1f;
			if (root != null)
			{
				UpdateTop();
			}
		}

		/// <summary>Why Send to game is greyed, for its hover (no game, another mods folder, or still sending its last click): left out while the status line beside it already says it in the same words (C4-03, as Show in game's C3-06), so the hover never repeats the line under it.</summary>
		private string SendWhy()
		{
			string problem = SendProblem() ?? (Sending ? StudioText.Get("workbench.send.sending") : null);
			return problem != null && statusRight != null && statusRight.text == problem ? null : problem;
		}

		/// <summary>Why Send to game can't be used now (no game connected, it reads another mods folder, or it is older than the mod needs: GameApiCheck), or null.</summary>
		public string SendProblem()
		{
			GameLink link = app?.Link;
			if (link == null || !link.Connected)
			{
				return StudioText.Get("workbench.send.no_game");
			}
			if (LinkBar.ReadsAnotherFolder(link.State.ModsFolder, session.ModsRoot))
			{
				return StudioText.Get("workbench.send.other_folder");
			}
			return GameApiCheck.ForMod(link, session.ModRoot);
		}

		/// <summary>Send to game: saves (the running game reading its files again), or asks the game to read the mod again when nothing changed, and in a test fight puts the character in (the level shown) unless it is there already (SendSwap: refreshed where it stands; else in place of its other level, else of the party's first member); the answer is said. "Sending it to the game…" shows at once and Send is greyed until the game answers (Sending); unsaved changes are saved once that is drawn (StudioFrames.AfterDrawn: the save reads the mod again, about a second; at once outside Play mode).</summary>
		public void Send()
		{
			if (Sending)
			{
				return;
			}
			string problem = SendProblem();
			if (problem != null)
			{
				SayRight(problem);
				return;
			}
			GameLink link = app.Link;
			string unit = session.Shown.UnitId;
			Action<GameReply> reloaded = null;
			reloaded = reply =>
			{
				if (root == null)
				{
					Sent();
					return;
				}
				if (reply == null)
				{
					link.Reload(reloaded);
					return;
				}
				if (!reply.Ok)
				{
					Sent();
					SayRight(StudioText.Get("workbench.send.failed", ("why", reply.Why)));
					return;
				}
				if (!link.State.CanSwap)
				{
					Sent();
					SayRight(StudioText.Get("workbench.send.reloaded"));
					return;
				}
				string name = NameOf(session);
				SendSwap plan = SendSwap.Plan(link.Context.Fight, session.Draft.LevelIds.ToList(), unit);
				if (plan.InFight != null)
				{
					Sent();
					SayRight(StudioText.Get("workbench.send.in_fight"));
					return;
				}
				string turn = link.Context.Chosen?.TurnUnit;
				link.Swap(unit, null, swapped =>
				{
					Sent();
					if (root != null)
					{
						SayRight(swapped.Ok ? plan.Said(swapped.Json, name, turn, session.Content) : StudioText.Get("workbench.send.failed", ("why", swapped.Why)));
					}
				}, plan.Out?.Unit);
			};
			sendingSince = Time.realtimeSinceStartup;
			SayRight(StudioText.Get("workbench.send.sending"));
			UpdateTop();
			if (app != null && Application.isPlaying)
			{
				app.StartCoroutine(SendingOver(sendingSince));
			}
			if (session.Unsaved)
			{
				StudioFrames.AfterDrawn(app, () =>
				{
					if (root == null)
					{
						Sent();
						return;
					}
					string why = session.Save();
					if (why != null)
					{
						Sent();
						SayRight(StudioText.Get("workbench.save.failed", ("why", why)));
						return;
					}
					SayRight(StudioText.Get("workbench.send.sending"));
					if (app.Live != null)
					{
						app.Live.WhenSettled(session.ModRoot, reloaded);
					}
					else
					{
						link.Reload(reloaded);
					}
				});
				return;
			}
			if (app.Live == null || !app.Live.Saved(session.ModRoot, null, reloaded))
			{
				link.Reload(reloaded);
			}
		}

		/// <summary>A click on Send to game: sends (Send), but not when it comes within DoubleClickSeconds of the click that last sent, the second click of a double click (F12-02: with nothing unsaved the game answers the first in a quarter of a second, before the second comes).</summary>
		public void SendClicked()
		{
			float now = Time.realtimeSinceStartup;
			if (sendClickedAt >= 0f && now - sendClickedAt < DoubleClickSeconds || Sending)
			{
				return;
			}
			sendClickedAt = now;
			Send();
		}

		/// <summary>Lets Send to game work again once SendingSeconds have passed since the click it began at, if the game hasn't answered it by then.</summary>
		private System.Collections.IEnumerator SendingOver(float since)
		{
			yield return new WaitForSecondsRealtime(SendingSeconds + 0.1f);
			if (Mathf.Approximately(sendingSince, since))
			{
				Sent();
			}
		}

		/// <summary>Back to the mod's page: straight away when nothing is unsaved, else asked (save, keep for later, stay).</summary>
		public void Leave()
		{
			StudioMod mod = StudioMods.Read(session.ModRoot);
			Action back = () =>
			{
				if (!session.Unsaved)
				{
					session.Forget();
				}
				if (mod != null)
				{
					app.Show(new ModPage(mod));
				}
				else
				{
					app.Show(new ModsPage(session.ModsRoot));
				}
			};
			if (session.Unsaved)
			{
				app.ShowDialog(new LeaveDialog(session, back));
				return;
			}
			back();
		}

		private void StartStage()
		{
			if (!Application.isPlaying || session.Content == null)
			{
				return;
			}
			try
			{
				view.Stage = WorkbenchStage.For(session.Content, view);
				view.Picture.texture = view.Stage.Texture;
				view.Picture.color = Color.white;
				view.Show();
				view.StartCoroutine(view.MeasureHero());
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_WORKBENCH the stage couldn't be made: " + exception);
				ShowCaption(StudioText.Get("workbench.stage.failed"));
				ReportOffer(pickedButtons != null ? pickedButtons.parent : null, app, StudioText.Get("workbench.stage.failed_report", ("name", NameOf(session)), ("why", exception.Message)));
			}
		}

		/// <summary>Offers Report a bug at the start of a row (a workbench failure of its own: the stage that couldn't be shown), with what happened written in for the report (StudioBugReport.Open); returns the button, or null without a row.</summary>
		public static ThemedButton ReportOffer(Transform row, StudioApp app, string happened)
		{
			if (row == null || app == null)
			{
				return null;
			}
			ThemedButton report = WorkbenchUi.Small(row, StudioText.Get("report.button"), () => StudioBugReport.Open(app, happened), ButtonKind.Plain, 120f, 32f);
			report.name = "Report a bug";
			report.transform.SetAsFirstSibling();
			return report;
		}
	}

	/// <summary>Shares the notes line between what is saved (at its left), the game's answer and the live note (at its right), giving way in that order when the line is short of room (C-16): the live note may take what the line leaves beside the others' whole words (NoteMost, at least its RowWidth, A8-04); what is saved shortens the character's name in its middle down to SavedStateMost; then the live note's label "Live in the game" goes (when the line is still short, or its words need more than that), and then the note says its words in brief; then the answer shortens the name in its words (the answer shows in a label of its own over the answer's, fitted with NameInSentence; the answer's own text stays whole, for what reads it and for the hover), down to the name's first ShortestName letters; then what is saved again, down to SavedStateLeast or its sentence with the name at its shortest (SavedFloor); only then does the live note give way below its own width. Said again when the answer's words, what is saved, the live note or the line's width change.</summary>
	public sealed class NotesShare : MonoBehaviour
	{
		/// <summary>The fewest letters of the character's name the answer keeps before the live note gives way.</summary>
		public const int ShortestName = 8;

		/// <summary>What is saved, at the line's left.</summary>
		public TextMeshProUGUI Saved;

		/// <summary>The game's answer, at the line's right.</summary>
		public TextMeshProUGUI Answer;

		/// <summary>The rectangle whose width the line has at most (the workbench's): the line's own width can't be taken alone, as least widths too large for the room make the line wider than it, and measured wider the pieces would keep them so.</summary>
		public RectTransform Within;

		/// <summary>The width what is saved needs for its whole sentence, in canvas units (0: as much as it gets).</summary>
		public float SavedWhole;

		/// <summary>The width what is saved needs with the name at its shortest (NameInSentence.Least), in canvas units: it never gives way below this, nor below SavedStateLeast.</summary>
		public float SavedFloor;

		/// <summary>The name the answers call the character by, shortened in them first (null: answers are cut at their end).</summary>
		public Func<string> AnswerName;

		/// <summary>The live note at the line's right (null: none): its label gives way before what is saved does.</summary>
		public LiveNote Note;

		private TextMeshProUGUI answerShown;

		private string shownFrom;

		private string fitText;

		private float fitWidth = -1f;

		private float fitWhole = -1f;

		private float fitOthers = -1f;

		private void LateUpdate()
		{
			if (Saved == null || Answer == null)
			{
				return;
			}
			Mirror();
			RectTransform rect = (RectTransform)transform;
			LayoutElement savedSize = Saved.GetComponent<LayoutElement>();
			LayoutElement answerSize = Answer.GetComponent<LayoutElement>();
			(float othersLeast, float othersMore, int shown) = Others(rect);
			bool noting = Note != null && Note.gameObject.activeSelf;
			float lineWidth = Within != null ? Mathf.Min(rect.rect.width, Within.rect.width) : rect.rect.width;
			if (savedSize == null || answerSize == null)
			{
				return;
			}
			HorizontalLayoutGroup row = GetComponent<HorizontalLayoutGroup>();
			float width = lineWidth - (row != null ? row.padding.horizontal : 0f) - (row != null ? row.spacing : 0f) * Mathf.Max(0, shown + 1);
			string text = Answer.text ?? "";
			float answerWhole = text.Length == 0 ? 0f : Answer.GetPreferredValues(text).x + 2f;
			float savedWhole = SavedWhole > 0f ? SavedWhole : Saved.GetPreferredValues(Saved.text).x + 4f;
			float noteMost = NoteMost(width, savedWhole, answerWhole, othersLeast + othersMore);
			if (noting)
			{
				Note.Most = noteMost;
			}
			float noteWhole = noting ? Note.Wanted(true) : 0f;
			if (Answer.text == fitText && Mathf.Abs(lineWidth - fitWidth) < 1f && Mathf.Approximately(SavedWhole, fitWhole) && Mathf.Abs(othersLeast + othersMore + noteWhole - fitOthers) < 1f)
			{
				return;
			}
			fitText = Answer.text;
			fitWidth = lineWidth;
			fitWhole = SavedWhole;
			fitOthers = othersLeast + othersMore + noteWhole;
			float answer = answerWhole;
			float shortest = text.Length == 0 ? 0f : Mathf.Min(answer, Answer.GetPreferredValues(Shortest(text)).x + 2f);
			float saved = savedWhole;
			bool bare = Share(width, ref saved, Mathf.Max(WorkbenchPage.SavedStateLeast, SavedFloor), ref answer, shortest, othersLeast + othersMore, noteWhole, noting ? Note.Wanted(false) : 0f, noting ? Note.Wanted(false, true) : 0f, out bool brief, noteMost);
			if (Note != null)
			{
				Note.Labelled = !bare;
				Note.Brief = brief;
			}
			bool changed = Set(answerSize, answer, answer);
			changed |= Set(savedSize, saved, saved);
			if (changed)
			{
				LayoutRebuilder.MarkLayoutForRebuild(rect);
			}
		}

		/// <summary>Shares a line's width (past its gaps) between what is saved (its whole width, its least), the answer (its whole width, its width with the name shortened) and the live note (its whole width with its label and without; 0: none), others taking what they ask: what is saved gives way down to SavedStateMost, then the live note's label (when the line is still short, or the note needs more than RowWidth), then the answer down to its shortened width, then what is saved down to its least; sets the widths given and says whether the label goes.</summary>
		public static bool Share(float width, ref float saved, float savedLeast, ref float answer, float shortest, float others, float noteWhole, float noteBare)
		{
			return Share(width, ref saved, savedLeast, ref answer, shortest, others, noteWhole, noteBare, noteBare, out bool _);
		}

		/// <summary>The most width the live note may ask for in a line (LiveNote.Most): what the line leaves beside what is saved (its whole up to SavedStateMost), the game's answer (whole) and the others, never less than LiveNote.RowWidth; so a note gives way (its label, then in brief, then a name shortened) only when the line is really full (A8-04: at 1440 half the line stood empty beside a note whose name was cut).</summary>
		public static float NoteMost(float width, float saved, float answer, float others)
		{
			return Mathf.Max(LiveNote.RowWidth, width - Mathf.Min(saved, WorkbenchPage.SavedStateMost) - answer - others);
		}

		/// <summary>Share, with the live note's width in brief (noteBrief, without its label): when the line is still short once the label has gone, the note says its words in brief (brief) before the answer shortens the name in it; still short once what is saved is at its least (savedLeast: its sentence with the name at its shortest), the answer ends in "…" down to AnswerLeast, then what is saved down to SavedStateLeast. noteMost is the most the note may take (NoteMost; LiveNote.RowWidth unless the line has more).</summary>
		public static bool Share(float width, ref float saved, float savedLeast, ref float answer, float shortest, float others, float noteWhole, float noteBare, float noteBrief, out bool brief, float noteMost = LiveNote.RowWidth)
		{
			noteMost = Mathf.Max(LiveNote.RowWidth, noteMost);
			float note = Mathf.Min(noteWhole, noteMost);
			float over = saved + answer + others + note - width;
			Give(ref saved, Mathf.Min(saved, WorkbenchPage.SavedStateMost), ref over);
			bool bare = noteWhole > 0f && (over > 0.5f || noteWhole > noteMost);
			brief = false;
			if (bare)
			{
				float without = Mathf.Min(noteBare, noteMost);
				over -= note - without;
				brief = over > 0.5f && noteBrief < without;
				if (brief)
				{
					over -= without - Mathf.Min(noteBrief, noteMost);
				}
			}
			Give(ref answer, shortest, ref over);
			Give(ref saved, Mathf.Min(saved, savedLeast), ref over);
			Give(ref answer, Mathf.Min(answer, AnswerLeast), ref over);
			Give(ref saved, Mathf.Min(saved, WorkbenchPage.SavedStateLeast), ref over);
			return bare;
		}

		/// <summary>The least width the answer keeps when even with its name shortened and what is saved at its least the line is short of room, in canvas units: it then ends in "…" (its whole words on hover), so the line is never wider than the window (A5-07: in qps at 1080 a new character's long "Not saved yet" and Show in game's hint ran the notes line, and with it the buttons' line above, off the window).</summary>
		public const float AnswerLeast = 120f;

		/// <summary>Takes what the line is over by from a piece's width, down to a least.</summary>
		private static void Give(ref float piece, float least, ref float over)
		{
			float given = Mathf.Clamp(over, 0f, Mathf.Max(0f, piece - least));
			piece -= given;
			over -= given;
		}

		/// <summary>Gives the answer its least and preferred widths; whether either changed.</summary>
		private static bool Set(LayoutElement size, float least, float wanted)
		{
			bool changed = !Mathf.Approximately(size.minWidth, least) || !Mathf.Approximately(size.preferredWidth, wanted);
			size.minWidth = least;
			size.preferredWidth = wanted;
			return changed;
		}

		/// <summary>An answer with the character's name shortened to its first ShortestName letters (as it is without a name to shorten).</summary>
		private string Shortest(string text)
		{
			string name = AnswerName?.Invoke();
			if (string.IsNullOrEmpty(name) || name.Length <= ShortestName || !text.Contains(name))
			{
				return text;
			}
			return text.Replace(name, name.Substring(0, ShortestName) + "…");
		}

		/// <summary>Shows the answer in a label of its own over the answer's (which then draws nothing), its words fitted to the room by shortening the character's name in them (NameInSentence); nothing without AnswerName.</summary>
		private void Mirror()
		{
			if (AnswerName == null)
			{
				return;
			}
			if (answerShown == null)
			{
				answerShown = Ui.Text(Answer.transform, "", Answer.fontSize, false, "onBackground", Answer.alignment);
				answerShown.name = "Answer shown";
				answerShown.enableWordWrapping = false;
				answerShown.overflowMode = TextOverflowModes.Ellipsis;
				answerShown.raycastTarget = false;
				LayoutElement ignored = answerShown.GetComponent<LayoutElement>() ?? answerShown.gameObject.AddComponent<LayoutElement>();
				ignored.ignoreLayout = true;
				Ui.Stretch(answerShown.rectTransform);
			}
			answerShown.font = Answer.font;
			answerShown.fontSize = Answer.fontSize;
			answerShown.color = Answer.color;
			answerShown.alignment = Answer.alignment;
			Answer.canvasRenderer.SetAlpha(0f);
			string text = Answer.text ?? "";
			if (text == shownFrom)
			{
				return;
			}
			shownFrom = text;
			string name = AnswerName.Invoke() ?? "";
			if (name.Length > 0 && text.Contains(name))
			{
				NameInSentence.Say(answerShown, n => text.Replace(name, n), name);
			}
			else
			{
				NameInSentence.Say(answerShown, n => text, "");
			}
		}

		/// <summary>The line's other pieces (the refusal mark, the gap before it; the live note too when Note isn't set): their least widths, how much more they want, and how many show (with what is saved, the answer and the live note).</summary>
		private (float least, float more, int shown) Others(RectTransform rect)
		{
			float least = 0f;
			float more = 0f;
			int shown = 0;
			foreach (RectTransform child in rect)
			{
				if (!child.gameObject.activeSelf)
				{
					continue;
				}
				shown++;
				if (child == Answer.rectTransform || child == Saved.rectTransform || Note != null && child == Note.transform)
				{
					continue;
				}
				float min = LayoutUtility.GetMinWidth(child);
				least += min;
				more += Mathf.Max(0f, LayoutUtility.GetPreferredWidth(child) - min);
			}
			return (least, more, Mathf.Max(0, shown - 2));
		}
	}

	/// <summary>Gives the caption under a stage (the workbench's, Timing and points') the lines its usual hint needs at its width, Usual or up to Most (CaptionMostLines unless the page gives more) when the stage is narrow (beside a docked tutorial card), the line under the stage (when given) growing with it; so the stage changes size only when its width does, never with what the caption says (a longer one still ends in "…", whole on hover).</summary>
	public sealed class CaptionRoom : UnityEngine.EventSystems.UIBehaviour
	{
		/// <summary>The most lines the caption takes.</summary>
		public const int CaptionMostLines = 3;

		/// <summary>The line under the stage, its height following the caption's (null: none).</summary>
		public LayoutElement Under;

		/// <summary>The lines the caption takes at least.</summary>
		public int Usual = WorkbenchPage.CaptionLines;

		/// <summary>The most lines the caption takes for its hint (CaptionMostLines unless the page gives it more: a page whose stage has height to spare).</summary>
		public int Most = CaptionMostLines;

		/// <summary>The height of one of the caption's lines, in canvas units.</summary>
		public float LineHeight = WorkbenchPage.CaptionHeight / WorkbenchPage.CaptionLines;

		/// <summary>The height of the line under the stage with the caption at its Usual lines, in canvas units.</summary>
		public float UnderHeight = WorkbenchPage.UnderHeight;

		/// <summary>The hint the caption's lines are measured for.</summary>
		public Func<string> Hint;

		private float fittedFor = -1f;

		protected override void OnRectTransformDimensionsChange()
		{
			Fit();
		}

		/// <summary>Sizes the caption (and the line under the stage) for the hint at the caption's width now.</summary>
		public void Fit()
		{
			TMP_Text caption = GetComponent<TMP_Text>();
			LayoutElement size = GetComponent<LayoutElement>();
			float width = ((RectTransform)transform).rect.width;
			if (caption == null || size == null || Hint == null || width < 1f || Mathf.Abs(width - fittedFor) < 0.5f)
			{
				return;
			}
			fittedFor = width;
			int lines = Mathf.Clamp(Mathf.CeilToInt(caption.GetPreferredValues(Hint(), width, 0f).y / Mathf.Max(1f, caption.GetPreferredValues("Ag").y) - 0.05f), Usual, Mathf.Max(Usual, Most));
			float tall = LineHeight * lines;
			if (Mathf.Approximately(size.minHeight, tall) && caption.maxVisibleLines == lines)
			{
				return;
			}
			caption.maxVisibleLines = lines;
			size.minHeight = tall;
			size.preferredHeight = tall;
			if (Under != null)
			{
				Under.minHeight = UnderHeight + tall - LineHeight * Usual;
				Under.preferredHeight = Under.minHeight;
			}
			LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform.parent);
		}
	}

	/// <summary>Keeps each group's title over the abilities strip's cards in sight as they scroll sideways (A-15's list), lined up with its group's first card: over the part of its group that shows (at the list's left edge while the group's start is scrolled past it), hidden while it would be cut at the left edge (its group scrolling away); a group cut by the list's right edge keeps its title at its start, shortened with "…" to the room left (the whole on hover), and hides it when less than LeastShown is left.</summary>
	public sealed class GroupTitles : MonoBehaviour
	{
		/// <summary>The list the groups scroll in.</summary>
		public ScrollRect List;

		/// <summary>The gap kept between two titles, in canvas units.</summary>
		public const float Gap = 12f;

		/// <summary>The narrowest a title is shortened to at the list's right edge, in canvas units (a few letters and "…"); with less room left it is hidden.</summary>
		public const float LeastShown = 56f;

		private readonly List<(RectTransform group, RectTransform title, float whole)> titles = new List<(RectTransform group, RectTransform title, float whole)>();

		private readonly Vector3[] corners = new Vector3[4];

		/// <summary>A group (its column in the list) and its title's words (in a holder at the column's top left, as wide as the words).</summary>
		public void Add(RectTransform group, RectTransform title)
		{
			titles.Add((group, title, title != null ? title.sizeDelta.x : 0f));
		}

		/// <summary>Where each title's left edge goes, in the list's viewport (from its left edge), for groups spanning these ranges there, titles of these widths and a viewport this wide; NaN for a title hidden.</summary>
		public static float[] Places(IList<Vector2> groups, IList<float> widths, float view)
		{
			return Places(groups, widths, view, out float[] _);
		}

		/// <summary>Where each title's left edge goes, in the list's viewport (from its left edge), and how wide it is shown (its own width, or the room left before the viewport's right edge when its group runs past it), for groups spanning these ranges there, titles of these widths and a viewport this wide; NaN for a title hidden.</summary>
		public static float[] Places(IList<Vector2> groups, IList<float> widths, float view, out float[] shown)
		{
			float[] places = new float[groups.Count];
			shown = new float[groups.Count];
			float before = float.MinValue;
			for (int i = 0; i < groups.Count; i++)
			{
				float left = groups[i].x;
				float right = groups[i].y;
				float wide = widths[i];
				places[i] = float.NaN;
				shown[i] = wide;
				if (right <= 0.5f || left >= view - 0.5f)
				{
					continue;
				}
				float at = Mathf.Max(left, 0f);
				if (left < 0f && at + wide > right)
				{
					at = right - wide;
					if (at < -0.5f)
					{
						continue;
					}
				}
				if (at < before + Gap - 0.5f)
				{
					continue;
				}
				if (at + wide > view)
				{
					float room = view - at;
					if (room < LeastShown)
					{
						continue;
					}
					shown[i] = room;
				}
				places[i] = at;
				before = at + shown[i];
			}
			return places;
		}

		private readonly List<Vector2> groups = new List<Vector2>();

		private readonly List<float> widths = new List<float>();

		private void LateUpdate()
		{
			if (List == null || List.viewport == null || titles.Count == 0)
			{
				return;
			}
			RectTransform view = List.viewport;
			groups.Clear();
			widths.Clear();
			foreach ((RectTransform group, RectTransform title, float whole) in titles)
			{
				if (group == null || title == null)
				{
					groups.Add(new Vector2(-1f, -1f));
					widths.Add(0f);
					continue;
				}
				group.GetWorldCorners(corners);
				groups.Add(new Vector2(view.InverseTransformPoint(corners[0]).x - view.rect.xMin, view.InverseTransformPoint(corners[2]).x - view.rect.xMin));
				widths.Add(whole);
			}
			float[] places = Places(groups, widths, view.rect.width, out float[] shown);
			for (int i = 0; i < titles.Count; i++)
			{
				RectTransform title = titles[i].title;
				if (title == null)
				{
					continue;
				}
				bool visible = !float.IsNaN(places[i]);
				TMPro.TMP_Text words = title.GetComponent<TMPro.TMP_Text>();
				if (words != null && words.enabled != visible)
				{
					words.enabled = visible;
				}
				if (visible)
				{
					float x = places[i] - groups[i].x;
					if (Mathf.Abs(title.anchoredPosition.x - x) > 0.1f)
					{
						title.anchoredPosition = new Vector2(x, title.anchoredPosition.y);
					}
					float w = Mathf.Floor(shown[i]);
					if (Mathf.Abs(title.sizeDelta.x - w) > 0.1f)
					{
						title.sizeDelta = new Vector2(w, title.sizeDelta.y);
					}
				}
			}
		}
	}

	/// <summary>Scrolls a sideways list (the workbench's ability cards) a card's width at each click of the wheel, whatever the wheel's own step is (on Linux a click moved the cards only a seventh of a card): down or right on to the right, up or left back.</summary>
	public sealed class CardWheel : MonoBehaviour, UnityEngine.EventSystems.IScrollHandler
	{
		/// <summary>How far a click moves the cards, in canvas units.</summary>
		public float Step = 144f;

		/// <summary>Moves the list a step in the wheel's direction, kept inside its ends.</summary>
		public void OnScroll(UnityEngine.EventSystems.PointerEventData data)
		{
			ScrollRect list = GetComponent<ScrollRect>();
			Vector2 wheel = data.scrollDelta;
			float turn = Mathf.Abs(wheel.y) >= Mathf.Abs(wheel.x) ? wheel.y : -wheel.x;
			if (list == null || list.content == null || list.viewport == null || Mathf.Approximately(turn, 0f))
			{
				return;
			}
			float most = Mathf.Max(0f, list.content.rect.width - list.viewport.rect.width);
			Vector2 at = list.content.anchoredPosition;
			at.x = Mathf.Clamp(at.x + Mathf.Sign(turn) * Step, -most, 0f);
			list.StopMovement();
			list.content.anchoredPosition = at;
		}
	}

	/// <summary>Tells the workbench page when its pieces go (the page shown changed), so it stops listening.</summary>
	/// <summary>The body panel's line about the art program opening its file (ArtProgramStart), its words looked at again once a second until it is open or closed: starting and for how long (a big file takes a minute or two), open, already open and handed the file, or closed without opening it.</summary>
	public sealed class ArtProgramNote : MonoBehaviour
	{
		/// <summary>The program watched.</summary>
		public Art.ArtProgramStart Watched;

		private float next;

		/// <summary>A watched program's line in words.</summary>
		public static string Words(Art.ArtProgramStart start)
		{
			if (start.ClosedAfter.HasValue)
			{
				return start.ExitCode == 0 ? StudioText.Get("workbench.art.handed_on", ("program", start.Program)) : StudioText.Get("workbench.art.closed", ("program", start.Program), ("code", start.ExitCode));
			}
			return start.Open ? StudioText.Get("workbench.art.started", ("program", start.Program)) : StudioText.Get("workbench.art.starting", ("program", start.Program), ("seconds", start.Seconds));
		}

		private void Update()
		{
			if (Watched == null || Time.unscaledTime < next)
			{
				return;
			}
			next = Time.unscaledTime + 1f;
			bool before = Watched.Open || Watched.ClosedAfter.HasValue;
			Watched.Look();
			TextMeshProUGUI text = GetComponent<TextMeshProUGUI>();
			string words = Words(Watched);
			if (text != null && text.text != words)
			{
				text.text = words;
			}
			if (before)
			{
				enabled = false;
			}
		}
	}

	public sealed class WorkbenchHook : MonoBehaviour
	{
		/// <summary>Called when the pieces go.</summary>
		public Action Gone;

		private void OnDestroy()
		{
			Gone?.Invoke();
		}
	}
}
