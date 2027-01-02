using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The Game panel, dropped from the Game button over the screen (nothing moved aside; a click beside it or Escape folds it): where the game is in plain words with "Edit this" next to what Mod Studio can open (GameEditing), Commands (the game's commands, CommandsDialog), Play test (PlayTestOpening), in a fight its controls, units and spawn (GamePanel.Fight), and the fight's actions as they happen. It follows the link live: laid out again only when what it shows changes shape, otherwise its words are updated in place, so a click is never lost to a redraw.</summary>
	public sealed partial class GamePanel : MonoBehaviour
	{
		/// <summary>The panel's width (narrower when the window is), in canvas units.</summary>
		public const float Width = 900f;

		/// <summary>The width of the feed's column beside the rest in a fight, in canvas units.</summary>
		public const float FeedWidth = 400f;

		/// <summary>The space between the panel's columns, in canvas units.</summary>
		public const float ColumnGap = 22f;

		/// <summary>The space left of the panel, as the strip's, in canvas units.</summary>
		public const float Left = 48f;

		/// <summary>The space between the strip and the panel, in canvas units.</summary>
		public const float Gap = 4f;

		/// <summary>The gap between the panel's rows, in canvas units (close enough that a fight's controls, its units' heading and Add a unit show without scrolling at 1080).</summary>
		public const float RowGap = 8f;

		/// <summary>The space kept under the panel, in canvas units.</summary>
		public const float Bottom = 24f;

		/// <summary>The panel's padding, in canvas units.</summary>
		public const int Padding = 22;

		/// <summary>The size of the panel's lines.</summary>
		public const float LineSize = 20f;

		/// <summary>The size a fight's line (kept to one line, SlotHeight) shrinks to before it ends in "…" (a longer language beside a docked tutorial card), whole on hover.</summary>
		public const float LineLeast = 15f;

		/// <summary>The size of its notes.</summary>
		public const float NoteSize = 18f;

		/// <summary>The size of its section headings.</summary>
		public const float HeadingSize = 22f;

		/// <summary>How much the screen under the panel is dimmed (as a dialog dims it), so what shows beside the panel reads as out of reach.</summary>
		public const float Dim = 0.6f;

		private readonly List<Action<Frame>> binders = new List<Action<Frame>>();

		private StudioApp app;

		private GameLink link;

		private GameEditing editing;

		private RectTransform layer;

		private RectTransform catcher;

		private GamePanelFrame frame;

		private RectTransform panel;

		private RectTransform content;

		private RectTransform body;

		private RectTransform feedColumn;

		private LayoutElement scrollSize;

		private RectTransform feedContent;

		private ScrollRect feedScroll;

		private bool feedToEnd;

		private RectTransform revealing;

		private RectTransform revealingWith;

		private string shape;

		private float fittedHeight = -1f;

		private float fittedWidth = -1f;

		private float scrollTarget = -1f;

		private string endedEncounter;

		private string endedResult;

		/// <summary>Whether More (test profiles, Go to, Run, snapshots) is unfolded, kept while the program runs.</summary>
		private static bool moreOpen;

		/// <summary>Whether the panel is dropped.</summary>
		public bool IsOpen => panel != null;

		/// <summary>The panel's pieces (null while folded).</summary>
		public RectTransform Panel => panel;

		/// <summary>Scrolls the panel's pieces to their top (0) or their end (1), and keeps them there each time the canvases are drawn (laid out again for another size, as a capture's picture is) until the panel is laid out anew.</summary>
		public void ScrollTo(float where)
		{
			scrollTarget = Mathf.Clamp01(where);
			Canvas.willRenderCanvases -= KeepScrolled;
			Canvas.willRenderCanvases += KeepScrolled;
			KeepScrolled();
		}

		/// <summary>Puts the panel's list where ScrollTo asked, or stops when it was laid out anew or folded.</summary>
		private void KeepScrolled()
		{
			ScrollRect scroll = this == null || content == null || scrollTarget < 0f ? null : content.GetComponentInParent<ScrollRect>();
			if (scroll == null)
			{
				Canvas.willRenderCanvases -= KeepScrolled;
				return;
			}
			scroll.verticalNormalizedPosition = 1f - scrollTarget;
		}

		/// <summary>The panel of an app (on its panel layer), or null before its window is built.</summary>
		public static GamePanel Of(StudioApp app)
		{
			RectTransform on = app == null ? null : app.GamePanelLayer;
			if (on == null)
			{
				return null;
			}
			GamePanel made = on.GetComponent<GamePanel>();
			if (made == null)
			{
				made = on.gameObject.AddComponent<GamePanel>();
				made.app = app;
				made.layer = on;
			}
			return made;
		}

		/// <summary>Whether an app's panel is dropped (never making one).</summary>
		public static bool IsOpenIn(StudioApp app)
		{
			if (app == null || app.GamePanelLayer == null)
			{
				return false;
			}
			GamePanel panel = app.GamePanelLayer.GetComponent<GamePanel>();
			return panel != null && panel.IsOpen;
		}

		/// <summary>Drops the panel of an app, or folds it when dropped.</summary>
		public static void Toggle(StudioApp app)
		{
			GamePanel panel = Of(app);
			if (panel == null)
			{
				return;
			}
			if (panel.IsOpen)
			{
				panel.Close();
			}
			else
			{
				panel.Open();
			}
		}

		/// <summary>Drops the panel over the screen, laid out for where the game is, and follows the link until folded.</summary>
		public void Open()
		{
			if (IsOpen || layer == null)
			{
				return;
			}
			link = app.Link;
			editing = new GameEditing(StudioSettings.ModsFolder);
			GameNames.Forget();
			catcher = OverlayBlock.On(Ui.Stretch(Ui.Node("Game panel catcher", layer)));
			Image dim = catcher.gameObject.AddComponent<Image>();
			Color shade = StudioTheme.Current.ColorOf("shade");
			shade.a = Dim;
			dim.color = shade;
			catcher.gameObject.AddComponent<Button>().onClick.AddListener(Close);
			RectTransform room = Ui.Stretch(Ui.Node("Game panel room", layer), Left, StudioApp.BarHeight + LinkBar.StripHeight + Gap, Left, Bottom);
			frame = room.gameObject.AddComponent<GamePanelFrame>();
			Image back = Ui.Image(room, "panel", null, "Game panel");
			Shadow shadow = back.gameObject.AddComponent<Shadow>();
			shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
			shadow.effectDistance = new Vector2(5f, -7f);
			panel = back.rectTransform;
			panel.anchorMin = new Vector2(0f, 1f);
			panel.anchorMax = new Vector2(0f, 1f);
			panel.pivot = new Vector2(0f, 1f);
			panel.anchoredPosition = Vector2.zero;
			panel.sizeDelta = new Vector2(Width, 200f);
			frame.Panel = panel;
			VerticalLayoutGroup column = back.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(Padding, Padding - 8, Padding - 6, Padding);
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			HorizontalLayoutGroup row = Ui.Row(panel, ColumnGap, null, "Columns");
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandHeight = true;
			body = (RectTransform)row.transform;
			ScrollRect scroll = Ui.List(body, out content, RowGap);
			Stencil(scroll);
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 8, 0, 4);
			scrollSize = Ui.Size(scroll, height: 200f, flexibleWidth: 1f);
			shape = null;
			fittedHeight = -1f;
			fittedWidth = -1f;
			Watch(true);
			ForgetEarlierFights();
			SayEnd();
			Refresh();
			app.LinkBar?.Refresh();
		}

		/// <summary>Folds the panel (what was typed and opened in it kept for the next time).</summary>
		public void Close()
		{
			Watch(false);
			scrollTarget = -1f;
			Canvas.willRenderCanvases -= KeepScrolled;
			if (panel == null)
			{
				return;
			}
			foreach (RectTransform gone in new[] { catcher, frame == null ? null : (RectTransform)frame.transform })
			{
				if (gone == null)
				{
					continue;
				}
				gone.gameObject.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(gone.gameObject);
				}
				else
				{
					DestroyImmediate(gone.gameObject);
				}
			}
			catcher = null;
			frame = null;
			panel = null;
			content = null;
			body = null;
			feedColumn = null;
			feedContent = null;
			feedScroll = null;
			binders.Clear();
			shape = null;
			picking = null;
			pickedBack = null;
			pickedFrom = -1f;
			statusItems = null;
			unitItems = null;
			if (app != null)
			{
				app.LinkBar?.Refresh();
			}
		}

		/// <summary>Shows the link as it is now: laid out again when what it shows changed shape, else its words updated in place.</summary>
		public void Refresh()
		{
			if (!IsOpen)
			{
				return;
			}
			Frame frame = Frame.Of(link, editing);
			string now = Shape(frame);
			if (now != shape)
			{
				shape = now;
				Build(frame);
			}
			else
			{
				foreach (Action<Frame> bind in binders.ToList())
				{
					bind(frame);
				}
			}
		}

		private void Update()
		{
			if (IsOpen && Application.isPlaying && Input.GetKeyDown(KeyCode.Escape) && app != null && app.Dialog == null)
			{
				Close();
			}
		}

		private void LateUpdate()
		{
			Fit(false);
			if (feedToEnd && feedScroll != null)
			{
				feedScroll.verticalNormalizedPosition = 0f;
				feedToEnd = false;
			}
			if (revealing != null)
			{
				Reveal(revealing, revealingWith);
				revealing = null;
				revealingWith = null;
			}
		}

		/// <summary>Scrolls the panel's list so a piece of it shows whole when it fits (its bottom, then its top), as a picker opened near the panel's bottom needs; with (may be null) a piece above it shown with it (the row that opened the picker), its top first when both don't fit.</summary>
		public void Reveal(RectTransform piece, RectTransform with = null)
		{
			ScrollRect scroll = content == null || piece == null ? null : content.GetComponentInParent<ScrollRect>();
			if (scroll == null || scroll.viewport == null)
			{
				return;
			}
			Canvas.ForceUpdateCanvases();
			RectTransform view = scroll.viewport;
			Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(view, piece);
			if (with != null)
			{
				bounds.Encapsulate(RectTransformUtility.CalculateRelativeRectTransformBounds(view, with));
			}
			float shift = 0f;
			if (bounds.min.y < view.rect.yMin)
			{
				shift = view.rect.yMin - bounds.min.y;
			}
			if (bounds.max.y + shift > view.rect.yMax)
			{
				shift = view.rect.yMax - bounds.max.y;
			}
			if (Mathf.Abs(shift) > 0.5f)
			{
				scroll.content.anchoredPosition += new Vector2(0f, shift);
			}
		}

		private void OnDestroy()
		{
			Watch(false);
		}

		/// <summary>Starts or stops following the link's events.</summary>
		private void Watch(bool on)
		{
			if (link == null)
			{
				return;
			}
			link.ConnectionChanged -= Changed;
			link.StateChanged -= Changed;
			link.ContextChanged -= Changed;
			link.ActionHappened -= Happened;
			link.FightEnded -= FightOver;
			link.FightStarted -= FightBegun;
			link.TestFightChosen -= Chosen;
			link.RunStarted -= RunHappened;
			link.NodeReached -= RunHappened;
			link.RunEnded -= RunHappened;
			if (on)
			{
				link.RunStarted += RunHappened;
				link.NodeReached += RunHappened;
				link.RunEnded += RunHappened;
				link.FightStarted += FightBegun;
				link.ConnectionChanged += Changed;
				link.StateChanged += Changed;
				link.ContextChanged += Changed;
				link.ActionHappened += Happened;
				link.FightEnded += FightOver;
				link.TestFightChosen += Chosen;
			}
		}

		/// <summary>The link changed: shown as it is now.</summary>
		private void Changed()
		{
			if (this == null)
			{
				return;
			}
			Refresh();
		}

		/// <summary>A fight's end decided: kept to say how on the screen after it, and said under the fight's controls in place of the last control's answer.</summary>
		private void FightOver(Ironhide.IronJSON.JSONNode message)
		{
			if (this == null)
			{
				return;
			}
			endedEncounter = GameState.Text(message["encounter"]);
			endedResult = GameState.Text(message["result"]);
			SayEnd();
			Refresh();
		}

		/// <summary>The game's end panel over the test fight was pressed (Restart, Exit): said on the strip, and in the panel under where the game is (GameChoice).</summary>
		private void Chosen(TestFightChoice choice)
		{
			if (this == null)
			{
				return;
			}
			app?.LinkBar?.Say(choice.Words(), false);
			Refresh();
		}

		/// <summary>What the player last pressed on the game's end panel, while it is news: a Restart until the fight after the one started again begins, an Exit while the game goes to or stays where it went (the atlas or the title; until the next fight); else null.</summary>
		public TestFightChoice GameChoice
		{
			get
			{
				TestFightChoice choice = link?.LastTestFightChoice;
				if (choice == null || link == null || !link.Connected)
				{
					return null;
				}
				int since = link.FightNumber - choice.Fight;
				if (choice.Choice == TestFightChoice.Restart)
				{
					return since <= 1 ? choice : null;
				}
				string place = link.Context.Place;
				bool there = place == (choice.To == TestFightChoice.ToAtlas ? GameState.Atlas : GameState.Title) || place == GameState.Busy || place == GameState.Fight;
				return since == 0 && there ? choice : null;
			}
		}

		/// <summary>A fight started: the last fight's answer (a control done or refused) let go, so it isn't read as this one's.</summary>
		private void FightBegun(Ironhide.IronJSON.JSONNode message)
		{
			if (this == null)
			{
				return;
			}
			ForgetAnswer();
			Refresh();
		}

		/// <summary>An action happened: the feed shown again.</summary>
		private void Happened(GameAction action)
		{
			if (this == null || !IsOpen)
			{
				return;
			}
			Frame frame = Frame.Of(link, editing);
			if (Shape(frame) != shape)
			{
				Refresh();
				return;
			}
			FillFeed(frame);
		}

		/// <summary>What the panel shows, in a word for each piece that changes its layout (not its words): the link's status, the place, the lines and which can be opened, the fight's units, the unit opened and its statuses, whether Play test is there, whether the feed has actions.</summary>
		private string Shape(Frame frame)
		{
			List<string> parts = new List<string> { link == null ? "none" : link.Status.ToString(), frame.Context.Place ?? "", PlayTestOpening.Open == null ? "no-playtest" : "playtest" };
			parts.AddRange(frame.Lines.Select(l => l.Waiting != null ? "waiting:" + GameClicks.Key(l.Waiting) + ":" + (GameClicks.NeedsReply(l.Waiting) ? l.Waiting.Answers + ":" + string.Join("/", BookReply.Of(l.Waiting).Select(r => r.Label + (r.Available ? "" : "-"))) : GameClicks.CanClickThrough(l.Waiting) ? (GameClicks.MayClickFor(link) ? "click" : "own") : "") : l.Members.Count > 0 ? "members:" + string.Join(",", l.Members.Where(m => editing.CharacterOf(m.unit).mod != null).Select(m => m.unit)) : editing.CanOpen(l) ? "edit:" + l.Slot : "line:" + l.Slot));
			if (ShowsFight(frame))
			{
				parts.Add("fight:" + frame.Context.Fight.Rooms);
				foreach (FightUnit unit in frame.Context.Fight.Units)
				{
					parts.Add("unit:" + unit.Unit + ":" + (editing.CharacterOf(unit.Def).mod != null ? "edit" : ""));
					if (unit.Unit == expanded)
					{
						parts.Add("open:" + string.Join(",", unit.Statuses.Select(s => s.Id)));
					}
				}
			}
			parts.Add(ShowsFeed(frame) ? "feed:" + (frame.Actions.Count > 0) : "");
			parts.Add("run:" + RunShape(frame));
			parts.Add(moreOpen ? "more" : "less");
			parts.Add(frame.InTestFight ? "test" : "");
			TestFightChoice chose = GameChoice;
			parts.Add(chose != null ? "chose:" + chose.Choice : "");
			parts.Add("pick:" + (picking ?? ""));
			return string.Join("|", parts);
		}

		/// <summary>Lays the panel out for a frame of the link: where the game is, Play test, the fight's controls when in one, the feed; scrolled as it was (or, after a picker folded, as it was before the picker opened, the row that opened it in view).</summary>
		private void Build(Frame frame)
		{
			float scrolled = content != null && content.parent != null ? content.anchoredPosition.y : 0f;
			scrollTarget = -1f;
			binders.Clear();
			for (int i = content.childCount - 1; i >= 0; i--)
			{
				GameObject child = content.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(child);
				}
				else
				{
					DestroyImmediate(child);
				}
			}
			if (feedColumn != null)
			{
				feedColumn.gameObject.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(feedColumn.gameObject);
				}
				else
				{
					DestroyImmediate(feedColumn.gameObject);
				}
			}
			feedColumn = null;
			feedContent = null;
			feedScroll = null;
			pickerOpener.Clear();
			BuildWhere(frame);
			BuildGameChoice();
			BuildRun(frame);
			if (frame.InTestFight)
			{
				BuildLeave(frame);
			}
			if (ShowsFight(frame))
			{
				BuildFight(frame);
			}
			BuildMore();
			if (ShowsFeed(frame))
			{
				BuildFeed(frame);
			}
			Fit(true);
			if (pickedBack != null)
			{
				scrolled = pickedFrom >= 0f ? pickedFrom : scrolled;
				pickerOpener.TryGetValue(pickedBack, out RectTransform opener);
				revealing = opener;
				pickedBack = null;
				pickedFrom = -1f;
			}
			content.anchoredPosition = new Vector2(content.anchoredPosition.x, scrolled);
		}

		/// <summary>Where the game is: the heading with Play test (or that it is coming), then what the link says (no game: how to start one; else the lines, each with Edit this when Mod Studio can open what it names).</summary>
		private void BuildWhere(Frame frame)
		{
			HorizontalLayoutGroup head = Ui.Row(content, 12f, null, "Where");
			TextMeshProUGUI heading = Ui.Text(head.transform, StudioText.Get("game.where.title"), HeadingSize, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(heading, flexibleWidth: 1f);
			ThemedButton commands = WorkbenchUi.Small(head.transform, StudioText.Get("game.commands.button"), OpenCommands, ButtonKind.Plain, 120f, 46f);
			commands.name = "Commands";
			UiAnchors.Register("game.commands", commands, OpenCommands);
			if (PlayTestOpening.Open != null)
			{
				UiAnchors.Register("game.play_test", WorkbenchUi.Small(head.transform, StudioText.Get("game.playtest.button"), PlayTest, ButtonKind.Go, 120f, 46f));
			}
			else
			{
				TextMeshProUGUI coming = Ui.Text(head.transform, StudioText.Get("game.playtest.coming"), NoteSize, false, "muted", TextAlignmentOptions.MidlineRight);
				coming.enableWordWrapping = false;
			}
			if (link == null || !link.Connected)
			{
				TextMeshProUGUI none = Ui.Text(content, "", LineSize, false, "text");
				binders.Add(f => none.text = GameWords.Button(link, app.LinkBar != null && app.LinkBar.Starting));
				Ui.Text(content, FightDialog.NoGame(app), NoteSize, false, "muted");
				binders[binders.Count - 1](frame);
				return;
			}
			if (frame.Lines.Count == 0)
			{
				TextMeshProUGUI only = Ui.Text(content, "", LineSize, false, "text");
				binders.Add(f => only.text = GameWords.Where(f.Context, endedEncounter, endedResult));
				binders[binders.Count - 1](frame);
				return;
			}
			bool fight = ShowsFight(frame);
			List<GameLine> shown = Rows(frame, out int slots);
			for (int i = 0; i < shown.Count; i++)
			{
				int index = i;
				HorizontalLayoutGroup row = Ui.Row(content, 12f, null, "Line");
				GameLine line = shown[i];
				TextMeshProUGUI words = Ui.Text(row.transform, "", LineSize, false, "text", TextAlignmentOptions.Left);
				LayoutElement wordsSize = Ui.Size(words, flexibleWidth: 1f);
				wordsSize.minHeight = LineHeight(words);
				if (fight && (line?.Slot != null || (i >= slots && i < slots + FightSlots)))
				{
					words.enableWordWrapping = false;
					words.overflowMode = TextOverflowModes.Ellipsis;
					words.enableAutoSizing = true;
					words.fontSizeMax = LineSize;
					words.fontSizeMin = LineLeast;
					wordsSize.minWidth = 0f;
					LayoutElement rowSize = Ui.Size(row, height: SlotHeight);
					rowSize.minHeight = SlotHeight;
				}
				binders.Add(f =>
				{
					List<GameLine> now = Rows(f);
					if (index < now.Count)
					{
						words.text = now[index]?.Text ?? "";
					}
				});
				if (line == null)
				{
					continue;
				}
				if (line.Waiting != null)
				{
					BuildWaiting(row.transform, line.Waiting, fight ? Controls : Clicks);
				}
				else if (line.Members.Count > 0)
				{
					foreach ((string unit, string name) in line.Members.Where(m => editing.CharacterOf(m.unit).mod != null))
					{
						string member = unit;
						EditButton(row.transform, name, () => EditUnit(member));
					}
				}
				else if (editing.CanOpen(line))
				{
					ThemedButton edit = EditButton(row.transform, line.Name, () => Edit(index));
					binders.Add(f =>
					{
						List<GameLine> now = Rows(f);
						if (index < now.Count && now[index] != null)
						{
							EditLabel(edit, now[index].Name);
						}
					});
				}
			}
			foreach (Action<Frame> bind in binders)
			{
				bind(frame);
			}
			if (!fight)
			{
				AnswerLine(content, Clicks);
				binders[binders.Count - 1](frame);
			}
		}

		/// <summary>The height of one line of a label's text whatever its letters (a line without letters reaching under it, such as "Gerald: level 1", is as tall as "Ranger: level 1"), so the lines of where the game is stand evenly apart (centred by the font's lines, not by their letters' own, TextAlignmentOptions.Left).</summary>
		public static float LineHeight(TMP_Text label)
		{
			return Mathf.Ceil(label.GetPreferredValues("Ágjy").y);
		}

		/// <summary>The height a fight's line keeps whether it shows or not (as tall as an Edit button beside it), in canvas units, so lines coming and going with the game never move the controls under them.</summary>
		public const float SlotHeight = 36f;

		/// <summary>The widest an Edit button beside a line gets (a longer name ends in "…"), in canvas units.</summary>
		public const float MostEditWidth = 300f;

		/// <summary>The lines as the panel shows them: in a fight, a row kept for each of its lines that come and go (whose turn it is, or what waits for a click, or the result; the ability aimed; the details open, or else what waits for a click beside a turn, or else what the game has open), empty (null) while it doesn't show, right after the fight's own line, and the profile's line left out (the Game button says it), so the fight's controls and Add a unit keep their room; elsewhere the lines as they are.</summary>
		private static List<GameLine> Rows(Frame frame)
		{
			return Rows(frame, out int _);
		}

		/// <summary>How many rows a fight keeps for its lines that come and go.</summary>
		public const int FightSlots = 3;

		/// <summary>Rows, with where the rows kept for a fight's lines that come and go start (-1 outside a fight).</summary>
		private static List<GameLine> Rows(Frame frame, out int slots)
		{
			slots = -1;
			if (!ShowsFight(frame))
			{
				return frame.Lines;
			}
			List<GameLine> lines = frame.Lines;
			GameLine turn = lines.FirstOrDefault(l => l.Slot == GameLine.TurnSlot) ?? lines.FirstOrDefault(l => l.Slot == GameLine.ResultSlot);
			GameLine waiting = lines.FirstOrDefault(l => l.Waiting != null);
			GameLine first = turn ?? waiting;
			GameLine aim = lines.FirstOrDefault(l => l.Slot == GameLine.AimSlot);
			GameLine details = lines.FirstOrDefault(l => l.Slot == GameLine.DetailsSlot) ?? (first != waiting ? waiting : null) ?? lines.FirstOrDefault(l => l.Slot == GameLine.LayerSlot);
			List<GameLine> rows = lines.Where(l => l != first && l != aim && l != details && l.Slot != GameLine.ResultSlot && l.Slot != GameLine.TurnSlot && l.Slot != GameLine.ProfileSlot).ToList();
			int at = rows.FindIndex(l => l.Slot == GameLine.FightSlot) + 1;
			rows.InsertRange(at, new[] { first, aim, details });
			slots = at;
			return rows;
		}

		/// <summary>An Edit button beside a line for what it names (Edit and its name, or Edit this), never wider than MostEditWidth: a longer name ends in "…" (its whole label kept, for a tooltip).</summary>
		private static ThemedButton EditButton(Transform row, string name, Action click)
		{
			ThemedButton button = WorkbenchUi.Small(row, "", click, ButtonKind.Primary, 110f, SlotHeight);
			button.label.overflowMode = TextOverflowModes.Ellipsis;
			EditLabel(button, name);
			return button;
		}

		/// <summary>Gives an Edit button the label for a name (Edit and the name, or Edit this), as wide as it needs up to MostEditWidth.</summary>
		private static void EditLabel(ThemedButton button, string name)
		{
			string text = name != null ? StudioText.Get("game.edit_named", ("name", name)) : StudioText.Get("game.edit_this");
			if (button == null || button.label.text == text)
			{
				return;
			}
			button.label.text = text;
			LayoutElement size = button.GetComponent<LayoutElement>();
			float wide = Mathf.Clamp(button.label.GetPreferredValues(text).x + 26f, 110f, MostEditWidth);
			size.preferredWidth = wide;
			size.minWidth = wide;
		}

		/// <summary>Where the answers to Click through and a book's replies show: under where the game is.</summary>
		private const string Clicks = "clicks";

		/// <summary>Beside the line saying what waits for the player's click, Click through (cinematic skip; greyed on the player's own profile, saying why on hover, and outside a fight in a line under it too, never in a fight, whose controls keep their place); under it, for a book asking to choose, its replies by number, top first (answer); the game's answer said under the lines.</summary>
		private void BuildWaiting(Transform row, GameLayer waiting, string area)
		{
			if (GameClicks.NeedsReply(waiting))
			{
				BuildReplies(waiting, area);
				return;
			}
			if (GameClicks.CanClickThrough(waiting))
			{
				string label = StudioText.Get("game.wait.click_through");
				ThemedButton through = WorkbenchUi.Small(row, label, null, ButtonKind.Go, 130f, SlotHeight);
				through.onClick.AddListener(() =>
				{
					string result = link?.Context.Fight?.Result;
					Ask(label, done => link.ClickThrough(r => done(GameControlReply.Of(r))), area, null, r => GameClicks.Clicked(r.Reply, result));
				});
				through.name = "Click through";
				if (!GameClicks.MayClickFor(link))
				{
					through.interactable = false;
					string own = StudioText.Get("game.wait.own_profile", ("click", label));
					Ui.WhyDisabled(through, () => own);
					if (area != Controls)
					{
						TextMeshProUGUI why = Ui.Text(content, own, NoteSize, false, "muted");
						why.margin = new Vector4(0f, 0f, 0f, 6f);
					}
				}
			}
		}

		/// <summary>The widest a reply's button gets (a longer reply ends in "…"), in canvas units.</summary>
		public const float MostReplyWidth = 760f;

		/// <summary>A book's replies, top first, each a button picking it (answer): its words when the game tells them, greyed with why when it can't be picked now; "Reply 1"... by number for an older game that tells only how many.</summary>
		private void BuildReplies(GameLayer waiting, string area)
		{
			IReadOnlyList<BookReply> replies = BookReply.Of(waiting);
			Ui.Text(content, (replies.Any(r => r.Told) ? StudioText.Get("game.wait.replies_words_note") : StudioText.Get("game.wait.replies_note")), NoteSize, false, "muted");
			VerticalLayoutGroup column = Ui.Column(content, 6f, null, "Replies");
			foreach (BookReply each in replies)
			{
				BookReply reply = each;
				HorizontalLayoutGroup row = Ui.Row(column.transform, 10f, null, "Reply");
				row.childAlignment = TextAnchor.MiddleLeft;
				ThemedButton button = WorkbenchUi.Small(row.transform, reply.Label, () => Ask(reply.Label, done => link.Reply(reply.Index, r => done(GameControlReply.Of(r))), area, null, r => reply.Answered), ButtonKind.Primary, 90f, 40f);
				button.name = "Reply " + (reply.Index + 1);
				button.label.overflowMode = TextOverflowModes.Ellipsis;
				LayoutElement size = button.GetComponent<LayoutElement>();
				size.preferredWidth = Mathf.Min(MostReplyWidth, size.preferredWidth);
				size.minWidth = Mathf.Min(size.minWidth, size.preferredWidth);
				if (!reply.Available)
				{
					button.interactable = false;
					TextMeshProUGUI why = Ui.Text(row.transform, StudioText.Get("game.wait.reply_unavailable"), NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
					Ui.Size(why, flexibleWidth: 1f);
				}
				else
				{
					Ui.Space(row.transform);
				}
			}
		}

		/// <summary>What the player pressed on the game's end panel (GameChoice), in words under where the game is: the test fight restarted in the game with its seed, or left for its atlas or title screen.</summary>
		private void BuildGameChoice()
		{
			TestFightChoice choice = GameChoice;
			if (choice == null)
			{
				return;
			}
			TextMeshProUGUI said = Ui.Text(content, choice.Words(), NoteSize, false, "muted", TextAlignmentOptions.Left);
			said.name = "Game's choice";
		}

		/// <summary>Where leave's answer shows: under Leave the test fight.</summary>
		private const string Leaving = "leave";

		/// <summary>The most lines the note beside Leave the test fight takes (enough for its words whole beside the button in a narrow panel and a long translation; a longer one ends in "…", whole on hover).</summary>
		public const int LeaveNoteLines = 6;

		/// <summary>Leave the test fight, in a test fight going on or over (its result shown, or the screen after it): what leaving does, or once the fight is over that it is what is left to do (as tall as the taller of the two, so the fight ending never moves what is under it), beside the button (in the go colour once nothing else waits for a click); the game's answer under it, and on the strip too (the panel is laid out for the title once the game left).</summary>
		private void BuildLeave(Frame frame)
		{
			HorizontalLayoutGroup row = Ui.Row(content, 12f, Ui.Pad(0, 0, 4, 0), "Leave");
			TextMeshProUGUI note = Ui.Text(row.transform, "", NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(note, flexibleWidth: 1f);
			TallestText tallest = note.gameObject.AddComponent<TallestText>();
			tallest.Texts = new[] { StudioText.Get("game.leave.note"), StudioText.Get("game.leave.note_over"), StudioText.Get("game.leave.note_panel") };
			tallest.Lines = LeaveNoteLines;
			note.overflowMode = TextOverflowModes.Ellipsis;
			string label = StudioText.Get("game.leave.button");
			ThemedButton leave = WorkbenchUi.Small(row.transform, label, LeaveFight, ButtonKind.Primary, 170f, 44f);
			leave.name = "Leave the test fight";
			UiAnchors.Register("game.leave", leave);
			binders.Add(f =>
			{
				note.text = !f.TestFightOver ? StudioText.Get("game.leave.note") : f.TestFightEndShows ? StudioText.Get("game.leave.note_panel") : StudioText.Get("game.leave.note_over");
				WorkbenchPage.Face(leave, f.TestFightOver && f.Context.Waiting == null ? ButtonKind.Go : ButtonKind.Primary);
			});
			binders[binders.Count - 1](frame);
			AnswerLine(content, Leaving, null, false);
			binders[binders.Count - 1](frame);
		}

		/// <summary>Keeps a text as tall as the tallest of the texts it can show at its width (at most Lines lines), so changing between them never moves what is under it.</summary>
		private sealed class TallestText : UIBehaviour, ILayoutElement
		{
			/// <summary>The texts it can show.</summary>
			public string[] Texts = new string[0];

			/// <summary>The most lines it takes.</summary>
			public int Lines = 99;

			/// <summary>The smallest width: left to the text.</summary>
			public float minWidth => -1f;

			/// <summary>The preferred width: left to the text.</summary>
			public float preferredWidth => -1f;

			/// <summary>The flexible width: left to the text.</summary>
			public float flexibleWidth => -1f;

			/// <summary>The smallest height: the tallest of the texts at its width, at most Lines lines.</summary>
			public float minHeight
			{
				get
				{
					TMP_Text label = GetComponent<TMP_Text>();
					float width = ((RectTransform)transform).rect.width;
					if (label == null || width <= 1f)
					{
						return -1f;
					}
					float tallest = Texts.Select(t => label.GetPreferredValues(t ?? "", width, 0f).y).DefaultIfEmpty(-1f).Max();
					if (Lines >= 99)
					{
						return tallest;
					}
					string most = "Ag";
					for (int i = 1; i < Lines; i++)
					{
						most += "\nAg";
					}
					return Mathf.Min(tallest, label.GetPreferredValues(most, width, 0f).y + 1f);
				}
			}

			/// <summary>The preferred height: the same, so a text longer than its lines ends in "…" instead of growing.</summary>
			public float preferredHeight => minHeight;

			/// <summary>The flexible height: left to the text.</summary>
			public float flexibleHeight => -1f;

			/// <summary>Above the text's own.</summary>
			public int layoutPriority => 2;

			/// <summary>Nothing to work out across.</summary>
			public void CalculateLayoutInputHorizontal()
			{
			}

			/// <summary>Nothing to work out ahead.</summary>
			public void CalculateLayoutInputVertical()
			{
			}
		}

		/// <summary>Leave the test fight: the game asked to leave it, its answer said under the button and on the strip.</summary>
		private void LeaveFight()
		{
			StudioApp on = app;
			string label = StudioText.Get("game.leave.button");
			Ask(label, done => link.Leave(reply =>
			{
				on?.LinkBar?.Say(GameLink.LeftWords(reply), !reply.Ok);
				done(GameControlReply.Of(reply));
			}), Leaving, null, r => StudioText.Get("game.leave.done"));
		}

		/// <summary>What happened, in a column of its own beside the rest: the fight's last actions in words, newest at the bottom (or that none came yet), as tall as the panel.</summary>
		private void BuildFeed(Frame frame)
		{
			VerticalLayoutGroup column = Ui.Column(body, 8f, null, "What happened");
			feedColumn = (RectTransform)column.transform;
			Ui.Size(column, FeedWidth, -1f, 0f, 1f).minWidth = FeedWidth * 0.75f;
			Ui.Text(feedColumn, StudioText.Get("game.feed.title"), HeadingSize, true, "text");
			if (frame.Actions.Count == 0)
			{
				Ui.Text(feedColumn, StudioText.Get("game.feed.empty"), NoteSize, false, "muted");
				return;
			}
			feedScroll = Ui.List(feedColumn, out feedContent, 2f);
			feedContent.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 8, 0, 4);
			Stencil(feedScroll);
			Ui.Size(feedScroll, -1f, 120f, 1f, 1f).minHeight = 120f;
			FillFeed(frame);
		}

		/// <summary>How many of the fight's last actions the feed shows.</summary>
		public const int FeedShown = 40;

		/// <summary>Fills the feed with the last FeedShown actions in words (FeedLines: each turn's start in bold over its actions, each round's larger), and scrolls it to the newest.</summary>
		private void FillFeed(Frame frame)
		{
			if (feedContent == null)
			{
				return;
			}
			for (int i = feedContent.childCount - 1; i >= 0; i--)
			{
				GameObject child = feedContent.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					Destroy(child);
				}
				else
				{
					DestroyImmediate(child);
				}
			}
			foreach (FeedLine line in FeedLines(frame.Actions, frame.Context, frame.Names, frame.SwapEndedTurnOf))
			{
				TextMeshProUGUI said = Ui.Text(feedContent, line.Words, line.Round ? NoteSize + 1f : NoteSize, line.Round || line.Turn, "text");
				if (line.Turn)
				{
					said.margin = new Vector4(0f, 6f, 0f, 0f);
				}
			}
			feedToEnd = true;
		}

		/// <summary>A line of the feed: its words, and whether it starts a round (larger, bold) or a turn (bold).</summary>
		public struct FeedLine
		{
			/// <summary>Its words.</summary>
			public string Words;

			/// <summary>Whether it starts a round.</summary>
			public bool Round;

			/// <summary>Whether it starts a unit's turn.</summary>
			public bool Turn;
		}

		/// <summary>The feed's lines for the fight's actions (the last FeedShown of them, turn ends left out), in words: each turn's start over its actions, each round's start. A swap that ended the turn of the unit it took out (endedTurn: Mod Studio asked it on that unit's turn, and the game ends the turn first, so the swap's lines come only after the next turn's start) is filed under that unit's turn, after a line saying its turn ended for the swap.</summary>
		public static List<FeedLine> FeedLines(IReadOnlyList<GameAction> actions, GameContext context, IReadOnlyDictionary<string, string> names, Func<string, bool> endedTurn = null)
		{
			List<GameAction> shown = (actions ?? new GameAction[0]).Where(a => a.Kind != GameActionKinds.TurnEnded).ToList();
			int skip = Math.Max(0, shown.Count - FeedShown);
			List<FeedLine> lines = new List<FeedLine>();
			string turnUnit = null;
			for (int index = 0; index < shown.Count; index++)
			{
				GameAction action = shown[index];
				if (action.Kind == GameActionKinds.TurnStarted)
				{
					int run = SwapRun(shown, index + 1);
					string swapped = run > 0 ? shown[index + 1].Unit : null;
					if (run > 0 && swapped != null && swapped == turnUnit && endedTurn != null && endedTurn(swapped))
					{
						if (index >= skip)
						{
							lines.Add(new FeedLine { Words = StudioText.Get("game.action.swap_ended_turn", ("unit", GameWords.UnitName(context, swapped, names))) });
						}
						for (int i = index + 1; i <= index + run; i++)
						{
							AddLine(lines, shown[i], context, turnUnit, names, i >= skip);
						}
						turnUnit = action.Unit;
						AddLine(lines, action, context, turnUnit, names, index >= skip);
						index += run;
						continue;
					}
					turnUnit = action.Unit;
				}
				AddLine(lines, action, context, turnUnit, names, index >= skip);
			}
			return lines;
		}

		/// <summary>Adds an action's line (when it has words and is among those shown).</summary>
		private static void AddLine(List<FeedLine> lines, GameAction action, GameContext context, string turnUnit, IReadOnlyDictionary<string, string> names, bool shown)
		{
			if (!shown)
			{
				return;
			}
			string words = GameWords.Action(action, context, turnUnit, names);
			if (words != null)
			{
				lines.Add(new FeedLine { Words = words, Round = action.Kind == GameActionKinds.RoundStarted, Turn = action.Kind == GameActionKinds.TurnStarted });
			}
		}

		/// <summary>How many actions from a place make one swap (a unit leaving, another joining and taking its place, then the statuses carried over to the new one), or 0 when no swap starts there.</summary>
		private static int SwapRun(List<GameAction> actions, int from)
		{
			if (from + 2 >= actions.Count || actions[from].Kind != GameActionKinds.Removed)
			{
				return 0;
			}
			string left = actions[from].Unit;
			GameAction joined = actions[from + 1];
			GameAction took = actions[from + 2];
			if (joined.Kind != GameActionKinds.Added || took.Kind != GameActionKinds.Replaced || took.Unit != joined.Unit || took.Was != left)
			{
				return 0;
			}
			int run = 3;
			while (from + run < actions.Count && (actions[from + run].Kind == GameActionKinds.StatusOn || actions[from + run].Kind == GameActionKinds.StatusOff) && (actions[from + run].Target ?? actions[from + run].Unit) == joined.Unit)
			{
				run++;
			}
			return run;
		}

		/// <summary>Clips a list by its viewport's shape when drawn (a stencil Mask) instead of by rectangles worked out beforehand (RectMask2D), so what shows is right even when the panel is laid out again for another size just before it is drawn (a capture's picture).</summary>
		private static void Stencil(ScrollRect scroll)
		{
			RectMask2D rect = scroll.viewport.GetComponent<RectMask2D>();
			if (rect != null)
			{
				DestroyImmediate(rect);
			}
			scroll.viewport.GetComponent<Image>().color = Color.white;
			scroll.viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
		}

		/// <summary>More, folded under its own button: the test controls' dialogs (test profiles, Go to, Meet in a tavern, Run and its snapshots), each opened in place of the panel; the tutorials' "game.more" is the button while folded, Test profiles once open.</summary>
		private void BuildMore()
		{
			Divider();
			FlowLayout row = SentenceView.Flow(content, "More");
			row.wordGap = 10f;
			row.lineGap = 8f;
			ThemedButton fold = WorkbenchUi.Small(row.transform, moreOpen ? StudioText.Get("game.more.fold") : StudioText.Get("game.more.open"), () =>
			{
				moreOpen = !moreOpen;
				Refresh();
			}, ButtonKind.Plain, 110f, 40f);
			fold.name = "More";
			if (!moreOpen)
			{
				UiAnchors.Register("game.more", fold, () =>
				{
					moreOpen = true;
					Refresh();
				});
				return;
			}
			ThemedButton profiles = More(row, StudioText.Get("profiles.title"), ProfilesDialog.Open);
			UiAnchors.Register("game.more", profiles, () =>
			{
				StudioApp opener = app;
				Close();
				ProfilesDialog.Open(opener);
			});
			More(row, StudioText.Get("goto.title"), GoToDialog.Open);
			UiAnchors.Register("game.tavern", More(row, StudioText.Get("tavern.more"), opener => TavernDialog.Open(opener, TavernDialog.HeroOpen(opener))));
			More(row, StudioText.Get("run.title"), RunDialog.Open);
			More(row, StudioText.Get("run.section.snapshots"), opener => RunDialog.Open(opener, RunDialog.SnapshotsSection));
		}

		/// <summary>One of More's buttons: the panel folds and the dialog opens.</summary>
		private ThemedButton More(FlowLayout row, string label, Action<StudioApp> open)
		{
			ThemedButton button = WorkbenchUi.Small(row.transform, label, () =>
			{
				StudioApp opener = app;
				Close();
				open(opener);
			}, ButtonKind.Plain, 110f, 40f);
			button.name = "More " + label;
			return button;
		}

		/// <summary>A thin line between the panel's sections.</summary>
		private void Divider()
		{
			Image line = Ui.Fill(content, "muted", 0.25f, "Divider");
			Ui.Size(line, height: 2f).minHeight = 2f;
		}

		/// <summary>Commands: the panel folds and the game's commands open (CommandsDialog: listed by section, run with their values).</summary>
		private void OpenCommands()
		{
			StudioApp opener = app;
			Close();
			CommandsDialog.Open(opener);
		}

		/// <summary>Play test: the panel folds and the Play test dialog opens.</summary>
		private void PlayTest()
		{
			Action<StudioApp> open = PlayTestOpening.Open;
			StudioApp opener = app;
			Close();
			open?.Invoke(opener);
		}

		/// <summary>Edit this on a line (by its row, Rows): the panel folds and what it names opens.</summary>
		private void Edit(int index)
		{
			List<GameLine> rows = Rows(Frame.Of(link, editing));
			GameLine line = index < rows.Count ? rows[index] : null;
			if (line == null)
			{
				return;
			}
			GameEditing opener = editing;
			StudioApp on = app;
			Close();
			opener.Open(on, line);
		}

		/// <summary>Keeps the panel's frame told what the panel wants: its list as tall as its pieces (the frame keeps the panel inside the window, the list scrolling beyond), as wide as Width or, with the feed's column, as the room (so nothing of the screen shows beside it but its margins); at once when asked, else when the pieces' size changed.</summary>
		private void Fit(bool now)
		{
			if (panel == null || content == null || frame == null)
			{
				return;
			}
			if (now)
			{
				LayoutRebuilder.ForceRebuildLayoutImmediate(content);
			}
			float want = LayoutUtility.GetPreferredHeight(content);
			float wide = feedColumn != null ? float.MaxValue : Width;
			if (!now && Mathf.Approximately(want, fittedHeight) && Mathf.Approximately(wide, fittedWidth))
			{
				return;
			}
			fittedHeight = want;
			fittedWidth = wide;
			scrollSize.preferredHeight = Mathf.Max(want, feedColumn != null ? 320f : 0f);
			scrollSize.minHeight = feedColumn != null ? 320f : Mathf.Min(want, 120f);
			frame.Width = wide;
			frame.Again();
		}

		/// <summary>Whether the fight's controls show: in a fight the link tells about.</summary>
		private static bool ShowsFight(Frame frame)
		{
			return frame.Connected && frame.Context.Place == GameState.Fight && frame.Context.Fight != null && !frame.Context.FromOldState;
		}

		/// <summary>Whether the feed shows: in a fight or on the screen after one, for a game that sends context.</summary>
		private static bool ShowsFeed(Frame frame)
		{
			return frame.Connected && frame.SendsContext && (frame.Context.Place == GameState.Fight || frame.Context.Place == GameState.AfterFight);
		}

		/// <summary>The link as the panel shows it at one moment: connected or not, its context and the lines worded from it, the fight's actions.</summary>
		private sealed class Frame
		{
			/// <summary>Whether a game is connected.</summary>
			public bool Connected;

			/// <summary>Whether the game sends context events.</summary>
			public bool SendsContext;

			/// <summary>Where the game is.</summary>
			public GameContext Context = GameContext.None;

			/// <summary>Where the game is, in lines.</summary>
			public List<GameLine> Lines = new List<GameLine>();

			/// <summary>The fight's actions so far.</summary>
			public IReadOnlyList<GameAction> Actions = new GameAction[0];

			/// <summary>The run's events the game told (protocol 5), the oldest first.</summary>
			public IReadOnlyList<RunEvent> RunEvents = new RunEvent[0];

			/// <summary>Whether the game is in a test fight (going on, or over and still shown), which Leave the test fight ends.</summary>
			public bool InTestFight;

			/// <summary>Whether the game shows its own end panel over the test fight (Restart, Exit).</summary>
			public bool TestFightEndShows;

			/// <summary>The fight's units by name as the context last showed each, kept for those gone from it (GameLink.UnitNames).</summary>
			public IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>();

			/// <summary>Whether that test fight's end is decided.</summary>
			public bool TestFightOver;

			/// <summary>Whether a swap Mod Studio asked ended a unit's turn (its runtime id) to take it out (GameLink.SwapEndedTurnOf).</summary>
			public Func<string, bool> SwapEndedTurnOf = unit => false;

			/// <summary>The link as it is now.</summary>
			public static Frame Of(GameLink link, GameEditing editing)
			{
				if (link == null || !link.Connected)
				{
					return new Frame();
				}
				GameContext context = link.Context;
				return new Frame { Connected = true, SendsContext = link.SendsContext, Context = context, Lines = GameWords.Lines(context), Actions = link.Actions, RunEvents = link.RunEvents, Names = link.UnitNames, InTestFight = link.InTestFight, TestFightOver = link.TestFightOver, TestFightEndShows = link.TestFightEndShows, SwapEndedTurnOf = link.SwapEndedTurnOf };
			}
		}
	}
}
