using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Shows the tutorial running (Tutorials) over the whole program, on a canvas of its own above the window and its dialogs, without ever blocking it: the part of the screen the step points at framed and pulsing with the rest dimmed softly (not inside an open dialog or the Game panel, which dim the page themselves; not at all while it is on the page behind an open dialog, which the card then says; neither catches clicks), and the step's card where it keeps clear of that part and of an open dialog (a lower corner first, then beside the part, the upper corners over the toolbars last; narrower when it must be; or where the modder dragged it, for that step), or, on a page where every such place would cover some of its controls or words (the workbench, the ability screen, a long list of mods), in a column of its own at the window's right edge that the page makes room for (Dock; under the page's head when it has one, StudioPage.DockHead, the page folding a column the step doesn't need while it is short of room, StudioPage.Docked), and beside an open dialog or the Game panel it would cover (in that column, the dialog moving left of it, DialogPlace; folded to its small button beside one too wide for that) (its tutorial and place, title, text scrolling when the column is short, Back, Show me, Next or Skip this step, Hide, Close; a line when the part isn't on screen, saying what the framed way there does; a tick for the step just done, faded after a moment but kept for the step, so nothing on the card moves; a card of its own once finished, offering the next tutorial, its buttons wrapping within it), or a small button in the corner while it is hidden (under the dimming of an open dialog or the Game panel, as the page is). It tells the engine which steps are done already (DoneAlready), scrolls a step's part into view when its lists hide it, turns the running game's news into events too (game.connected, fight.started, fight.ended, game.reloaded, live.refreshed) and, outside picture runs, goes on with the tutorial left running last time.</summary>
	public sealed class TutorialOverlay : MonoBehaviour
	{
		/// <summary>The overlay canvas's order, above the window's.</summary>
		public const int Order = 50;

		/// <summary>The card's width, in canvas units.</summary>
		public const float CardWidth = 520f;

		/// <summary>The card's width when no place for a wide one keeps clear of what the step points at, in canvas units.</summary>
		public const float NarrowWidth = 380f;

		/// <summary>The space between the card and the part it keeps clear of, in canvas units.</summary>
		public const float Gap = 18f;

		/// <summary>The space between the card and the window's edges, in canvas units.</summary>
		public const float Margin = 24f;

		/// <summary>How much more covering an open dialog, popover, panel or a part a step keeps clear costs than the plain page (the framed part costs a thousand).</summary>
		public const float PanelWeight = 10f;

		/// <summary>How much more covering a control of the page (a button, a field, a scroll bar) the card doesn't point at counts than covering the page's other parts; far less than a panel.</summary>
		public const float ControlWeight = 1f;

		/// <summary>How far the frame stands off the part it points at, in canvas units.</summary>
		public const float FramePad = 6f;

		/// <summary>The frame's thickness, in canvas units.</summary>
		public const float FrameWidth = 4f;

		/// <summary>How dark the dimming is.</summary>
		public const float DimAlpha = 0.32f;

		/// <summary>How long the tick for a step just done shows at full strength, in seconds.</summary>
		public const float DoneSeconds = 4f;

		/// <summary>How strongly the tick for a step just done shows after DoneSeconds: faded, never folded away, so nothing on the card moves under the pointer.</summary>
		public const float DoneFaded = 0.45f;

		private StudioApp app;

		private GameLink link;

		private RectTransform root;

		private readonly Image[] dims = new Image[4];

		private readonly Image[] edges = new Image[4];

		private RectTransform card;

		private RectTransform pill;

		private TextMeshProUGUI away;

		private RectTransform doneLine;

		private float cardWidth = CardWidth;

		private string builtFor;

		private Vector2? spot;

		private Vector2 spotArea;

		private StudioPage spotPage;

		private bool dirty = true;

		private string copyMod;

		private string copied;

		private string copyRefused;

		private string cantShowFor;

		/// <summary>The part the card pointed at when Show me couldn't do anything (cantShowFor), so the line saying so goes once it points elsewhere (the modder found the way).</summary>
		private string cantShowPointed;

		private bool pulseAway;

		private Vector2? placedByHand;

		private bool docked;

		private readonly HashSet<string> dockedPages = new HashSet<string>();

		private int dockFrame = -1;

		private float dockChecked = -100f;

		/// <summary>The card, or null while none shows.</summary>
		public RectTransform Card => card != null && card.gameObject.activeSelf ? card : null;

		/// <summary>The small button shown while the tutorial is hidden, or null.</summary>
		public RectTransform Pill => pill != null && pill.gameObject.activeSelf ? pill : null;

		/// <summary>The frame's pieces and the dimming (none catches clicks).</summary>
		public IEnumerable<Image> Marks => dims.Concat(edges);

		/// <summary>Whether the frame shows (the step's part is on screen).</summary>
		public bool Framing => edges[0] != null && edges[0].gameObject.activeSelf;

		/// <summary>Whether the card has a column of its own at the window's right edge, the page laid out narrower beside it (Dock).</summary>
		public bool Docked => docked;

		/// <summary>The line saying the step's part isn't on screen, or null while it is.</summary>
		public string Away => away != null && away.gameObject.activeSelf ? away.text : null;

		/// <summary>Puts the overlay on a program (its window built), listening to the tutorials, the language and the app's game link.</summary>
		public static TutorialOverlay Attach(StudioApp app)
		{
			Canvas canvas = Ui.Canvas("Tutorial", Order);
			canvas.transform.SetParent(app.transform, false);
			TutorialOverlay overlay = canvas.gameObject.AddComponent<TutorialOverlay>();
			overlay.app = app;
			overlay.root = Ui.Stretch(Ui.Node("Overlay", canvas.transform));
			for (int i = 0; i < 4; i++)
			{
				overlay.dims[i] = Mark(overlay.root, "shade", DimAlpha, "Dim");
			}
			Color outline = StudioTheme.Current.ColorOf("shade");
			outline.a = 0.85f;
			for (int i = 0; i < 4; i++)
			{
				overlay.edges[i] = Mark(overlay.root, "pulse", 1f, "Frame");
				Outline dark = overlay.edges[i].gameObject.AddComponent<Outline>();
				dark.effectColor = outline;
				dark.effectDistance = new Vector2(2f, -2f);
			}
			Tutorials.Listen();
			Tutorials.AlreadyDone = overlay.DoneAlready;
			Tutorials.Changed += overlay.Dirty;
			StudioText.Changed += overlay.Dirty;
			Canvas.willRenderCanvases += overlay.Placed;
			overlay.Follow(app.Link);
			overlay.Refresh();
			return overlay;
		}

		/// <summary>The bar's Tutorials button, opening the Tutorials menu (registered as bar.tutorials).</summary>
		public static ThemedButton BarButton(Transform bar, StudioApp app)
		{
			ThemedButton button = UiAnchors.Register("bar.tutorials", Ui.Button(bar, StudioText.Get("tutorials.button"), () => app.ShowDialog(new TutorialsDialog()), ButtonKind.Plain, 120f));
			RectTransform rect = (RectTransform)button.transform;
			rect.sizeDelta = new Vector2(rect.sizeDelta.x, LinkBar.ButtonHeight);
			LayoutElement size = button.GetComponent<LayoutElement>();
			size.preferredHeight = LinkBar.ButtonHeight;
			return button;
		}

		private static Image Mark(RectTransform parent, string color, float alpha, string name)
		{
			Image mark = Ui.Fill(parent, color, alpha, name);
			mark.raycastTarget = false;
			RectTransform rect = mark.rectTransform;
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.zero;
			rect.pivot = Vector2.zero;
			mark.gameObject.SetActive(false);
			return mark;
		}

		private void Start()
		{
			if (StudioCapture.Folder(Environment.GetCommandLineArgs()) == null)
			{
				Tutorials.Resume();
			}
		}

		private void LateUpdate()
		{
			Refresh();
		}

		private void OnDestroy()
		{
			if (docked)
			{
				app?.KeepRightClear(0f);
			}
			app?.KeepDialogsClear(0f);
			if (app != null && app.LinkBar != null)
			{
				app.LinkBar.KeepRightClear(0f);
			}
			if (Tutorials.AlreadyDone == (Func<TutorialStep, bool>)DoneAlready)
			{
				Tutorials.AlreadyDone = null;
			}
			Tutorials.Changed -= Dirty;
			StudioText.Changed -= Dirty;
			Canvas.willRenderCanvases -= Placed;
			Follow(null);
		}

		/// <summary>Just before the canvases draw, once they are laid out (each frame, and when a picture of the screen lays them out at its own size): the frame, the dimming and the card placed for where the step's part is then, the frame's and the dimming's shapes made at once so they draw where they were placed.</summary>
		private void Placed()
		{
			if (this == null)
			{
				Canvas.willRenderCanvases -= Placed;
				return;
			}
			if (root == null || dirty)
			{
				return;
			}
			Place();
			foreach (Image mark in Marks)
			{
				if (mark.gameObject.activeInHierarchy)
				{
					mark.Rebuild(CanvasUpdate.PreRender);
				}
			}
		}

		private void Dirty()
		{
			if (this == null)
			{
				Tutorials.Changed -= Dirty;
				StudioText.Changed -= Dirty;
				Canvas.willRenderCanvases -= Placed;
				return;
			}
			dirty = true;
		}

		/// <summary>Lays the card out again when the tutorial or the language changed, then places the frame, the dimming and the card for where the step's part is now.</summary>
		public void Refresh()
		{
			if (root == null)
			{
				return;
			}
			if (!dirty && card != null && Tutorials.Running != null && !Tutorials.Finished && Tutorials.Step?.Copy != null && OpenMod() != copyMod)
			{
				dirty = true;
			}
			if (dirty)
			{
				dirty = false;
				Build();
			}
			Revealed();
			Place();
		}

		/// <summary>The folder of the mod open on the page shown (IModPage), or null.</summary>
		private string OpenMod()
		{
			return (app?.Page as IModPage)?.ModRoot;
		}

		/// <summary>A step's example art (TutorialStep.Copy, a folder or a file): where it is on this computer, Copy it into the open mod's source folder (or why it can't yet) and Show the folder it is in; once copied, where it went.</summary>
		private void CopyArt(VerticalLayoutGroup column, TutorialStep step)
		{
			string found = TutorialFiles.FindArt(step.Copy);
			copyMod = OpenMod();
			TextMeshProUGUI where = Ui.Text(column.transform, found != null ? StudioText.Get("tutorials.card.art_at", ("folder", found)) : StudioText.Get("tutorials.card.art_missing", ("folder", step.Copy)), 17f, false, found != null ? "muted" : "error");
			where.gameObject.name = "Art folder";
			if (found == null)
			{
				return;
			}
			string target = copyMod != null ? TutorialFiles.CopyTarget(step.Copy, copyMod) : null;
			bool there = target != null && TutorialFiles.InMod(step.Copy, copyMod);
			if (copied != null && copied == target || there)
			{
				Ui.Text(column.transform, StudioText.Get("tutorials.card.art_copied", ("folder", target)), 17f, false, "ok").gameObject.name = "Art copied";
			}
			else if (copyRefused != null)
			{
				Ui.Text(column.transform, copyRefused, 17f, false, "error").gameObject.name = "Art not copied";
			}
			else if (copyMod == null)
			{
				Ui.Text(column.transform, StudioText.Get("tutorials.card.art_open_mod"), 17f, false, "slotAction").gameObject.name = "Art needs a mod";
			}
			HorizontalLayoutGroup row = Ui.Row(column.transform, 8f, null, "Art buttons");
			float inner = cardWidth - 48f;
			ThemedButton copy = null;
			if (copyMod != null && !there)
			{
				string mod = copyMod;
				string folder = step.Copy;
				string name = StudioMods.Read(mod).Name;
				copy = WorkbenchUi.Small(row.transform, StudioText.Get("tutorials.card.art_copy", ("mod", name)), () =>
				{
					try
					{
						copied = TutorialFiles.CopyIntoMod(folder, mod);
						copyRefused = null;
					}
					catch (System.Exception failed) when (ModChange.IsFileProblem(failed))
					{
						copyRefused = StudioText.Sentence(StudioText.Get("tutorials.card.art_not_copied")) + " " + ModChange.Said(failed, mod);
						Dirty();
						return;
					}
					StudioEvents.Raise("tutorial.art_copied", ("folder", System.IO.Path.GetFileName(folder)));
					Dirty();
				}, ButtonKind.Primary, 120f, 42f);
				copy.name = "Copy the art";
				string whole = copy.label.text;
				copy.label.text = NameLine.Fit(copy.label, inner - 26f, name, fitted => StudioText.Get("tutorials.card.art_copy", ("mod", fitted)));
				if (copy.label.text != whole)
				{
					Ui.Tooltip(copy, () => whole);
					LayoutElement size = copy.GetComponent<LayoutElement>();
					size.preferredWidth = size.minWidth = Mathf.Min(inner, copy.label.preferredWidth + 26f);
				}
			}
			string shown = there ? target : found;
			if (System.IO.File.Exists(shown))
			{
				shown = System.IO.Path.GetDirectoryName(shown);
			}
			ThemedButton show = WorkbenchUi.Small(row.transform, StudioText.Get("tutorials.card.art_show"), () => TutorialFiles.ShowFolder(shown), ButtonKind.Plain, 120f, 42f);
			show.name = "Show the folder";
			Ui.Space(row.transform);
			if (copy != null && WidthOf(row) > inner)
			{
				HorizontalLayoutGroup under = Ui.Row(column.transform, 8f, null, "Art buttons under");
				show.transform.SetParent(under.transform, false);
				Ui.Space(under.transform);
			}
		}

		/// <summary>Makes the card (or the small button) for the tutorial's state.</summary>
		private void Build()
		{
			if (card != null)
			{
				Gone(card.gameObject);
				card = null;
			}
			if (pill != null)
			{
				Gone(pill.gameObject);
				pill = null;
			}
			away = null;
			doneLine = null;
			if (builtFor == null || cantShowFor != (Tutorials.Running == null ? null : Tutorials.Running.Id + "/" + Tutorials.StepIndex))
			{
				cantShowFor = null;
			}
			Tutorial running = Tutorials.Running;
			if (running == null)
			{
				placedByHand = null;
				builtFor = null;
				return;
			}
			string step = running.Id + "/" + Tutorials.StepIndex;
			if (step != builtFor)
			{
				builtFor = step;
				placedByHand = null;
				spot = null;
				cardWidth = InColumn ? DockWidth : CardWidth;
			}
			if (Tutorials.Hidden || foldedForDialog)
			{
				BuildPill(running);
				return;
			}
			VerticalLayoutGroup column = Ui.Card(root, Ui.Pad(24, 24, 16, 20), 8f, "panel");
			card = (RectTransform)column.transform;
			card.name = "Tutorial card";
			card.anchorMin = Vector2.zero;
			card.anchorMax = Vector2.zero;
			card.pivot = Vector2.zero;
			card.sizeDelta = new Vector2(cardWidth, 200f);
			ContentSizeFitter fit = card.gameObject.AddComponent<ContentSizeFitter>();
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			TutorialCardDrag drag = card.gameObject.AddComponent<TutorialCardDrag>();
			drag.Moved = by => placedByHand = (placedByHand ?? card.anchoredPosition) + by;
			if (Tutorials.Finished)
			{
				BuildFinished(column, running);
			}
			else
			{
				BuildStep(column, running, Tutorials.Step);
			}
			foreach (ThemedButton button in card.GetComponentsInChildren<ThemedButton>(true))
			{
				WorkbenchUi.WrapWithin(button, cardWidth - 48f);
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(card);
			ScrollWhenTall(column);
		}

		/// <summary>The card's least room between its head and its buttons when its words scroll, in canvas units.</summary>
		public const float LeastScroll = 120f;

		/// <summary>In the column, a card taller than the column has room for (columnRoom, a short window, a long step) keeps its head and its buttons and scrolls what is between them, so it never reaches over the page's head or past the window.</summary>
		private void ScrollWhenTall(VerticalLayoutGroup column)
		{
			scrolling = false;
			Rect area = root.rect;
			columnRoom = InColumn ? ColumnTop(area, Blocker()) - Margin : -1f;
			float tall = LayoutUtility.GetPreferredHeight(card);
			if (columnRoom <= 0f || tall <= columnRoom + 1f)
			{
				return;
			}
			List<Transform> parts = card.Cast<Transform>().ToList();
			Transform head = parts.FirstOrDefault(p => p.name == "Head");
			List<Transform> ends = parts.Where(p => p.name == "Buttons" || p.name == "More buttons").ToList();
			List<Transform> middle = parts.Where(p => p != head && !ends.Contains(p)).ToList();
			if (middle.Count == 0)
			{
				return;
			}
			float middleTall = middle.Where(p => p.gameObject.activeSelf).Sum(p => LayoutUtility.GetPreferredHeight((RectTransform)p)) + column.spacing * Mathf.Max(0, middle.Count(p => p.gameObject.activeSelf) - 1);
			ScrollRect scroll = Ui.List(card, out RectTransform content, column.spacing);
			scroll.name = "Card words";
			scroll.horizontal = false;
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 22, 0, 4);
			scroll.transform.SetSiblingIndex(middle[0].GetSiblingIndex());
			foreach (Transform part in middle)
			{
				part.SetParent(content, false);
			}
			float given = Mathf.Max(LeastScroll, middleTall - (tall - columnRoom));
			LayoutElement room = Ui.Size(scroll, height: given);
			room.minHeight = given;
			scrolling = true;
			LayoutRebuilder.ForceRebuildLayoutImmediate(card);
		}

		private void BuildStep(VerticalLayoutGroup column, Tutorial running, TutorialStep step)
		{
			HorizontalLayoutGroup head = Ui.Row(column.transform, 8f, null, "Head");
			TextMeshProUGUI where = Ui.Text(head.transform, NameLines.LastWords(StudioText.Get("tutorials.card.place", ("tutorial", Tutorials.Words(running.Title)), ("step", Tutorials.StepIndex + 1), ("count", running.Steps.Count))), 17f, false, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(where, flexibleWidth: 1f);
			WorkbenchUi.Small(head.transform, StudioText.Get("tutorials.card.hide"), () => Tutorials.Hide(true), ButtonKind.Plain, 64f, 38f);
			WorkbenchUi.Small(head.transform, StudioText.Get("common.close"), Tutorials.Close, ButtonKind.Plain, 64f, 38f);
			if (where.preferredWidth > cardWidth - 48f - WidthOf(head))
			{
				where.transform.SetParent(column.transform, false);
				where.transform.SetSiblingIndex(head.transform.GetSiblingIndex() + 1);
				Ui.Space(head.transform).SetAsFirstSibling();
			}
			if (Tutorials.JustDone != null)
			{
				HorizontalLayoutGroup done = Ui.Row(column.transform, 8f, null, "Done");
				doneLine = (RectTransform)done.transform;
				Image tick = Ui.Image(done.transform, "icon_check", StudioTheme.Current.ColorOf("ok"), "Tick");
				tick.raycastTarget = false;
				Ui.Size(tick, 22f, 22f);
				TextMeshProUGUI said = Ui.Text(done.transform, StudioText.Get("tutorials.card.done", ("step", Tutorials.Words(Tutorials.JustDone.Title))), 18f, true, "ok", TextAlignmentOptions.MidlineLeft);
				Ui.Size(said, flexibleWidth: 1f);
			}
			Ui.Text(column.transform, Tutorials.Words(step.Title, step.Words), 25f, true, "text");
			TextMeshProUGUI text = Ui.Text(column.transform, Tutorials.Words(step.Text, step.Words), 20f, false, "text");
			text.richText = true;
			List<Tutorial> needed = Tutorials.StepIndex == 0 ? Tutorials.NeedsLeft(running) : new List<Tutorial>();
			if (needed.Count > 0)
			{
				Ui.Text(column.transform, StudioText.Get("tutorials.card.needs", ("tutorials", Tutorials.TitlesOf(needed))), 18f, false, "slotAction").richText = true;
				Tutorial before = needed[0];
				HorizontalLayoutGroup first = Ui.Row(column.transform, 8f, null, "Needs");
				WorkbenchUi.Small(first.transform, StudioText.Get("tutorials.menu.start_needed", ("tutorial", Tutorials.Words(before.Title))), () => Tutorials.Start(before), ButtonKind.Plain, 160f, 40f).name = "Start the one before";
				Ui.Space(first.transform);
			}
			if (step.Copy != null)
			{
				CopyArt(column, step);
			}
			away = Ui.Text(column.transform, "", 18f, false, "slotAction");
			away.richText = true;
			string problem = Tutorials.Problem;
			if (problem != null)
			{
				away.text = StudioText.Get("tutorials.card.art_unusable", ("why", problem));
			}
			away.gameObject.SetActive(problem != null);
			if (step.ByEvent)
			{
				Ui.Text(column.transform, StudioText.Get("tutorials.card.ticks"), 17f, false, "muted");
			}
			HorizontalLayoutGroup buttons = Ui.Row(column.transform, 8f, Ui.Pad(0, 0, 6, 0), "Buttons");
			ThemedButton back = WorkbenchUi.Small(buttons.transform, StudioText.Get("tutorials.card.back"), Tutorials.Back, ButtonKind.Plain, 80f, 46f);
			back.interactable = Tutorials.StepIndex > 0;
			if (step.ShowMe && step.Anchor != null)
			{
				string typed = step.Type == null ? null : Tutorials.Words(step.Type);
				TutorialStep shown = step;
				WorkbenchUi.Small(buttons.transform, StudioText.Get("tutorials.card.show_me"), () => ShowMe(shown, typed), ButtonKind.Plain, 100f, 46f).name = "Show me";
			}
			Ui.Space(buttons.transform);
			bool last = Tutorials.StepIndex == running.Steps.Count - 1;
			string next = step.ByEvent ? StudioText.Get("tutorials.card.skip") : last ? StudioText.Get("tutorials.card.finish") : StudioText.Get("tutorials.card.next");
			ThemedButton onward = WorkbenchUi.Small(buttons.transform, next, Tutorials.Next, step.ByEvent ? ButtonKind.Plain : ButtonKind.Primary, 100f, 46f);
			onward.name = "Next";
			Fit(column, buttons, onward);
		}

		/// <summary>The width a row's pieces need at least, with its spacing, in canvas units.</summary>
		private static float WidthOf(HorizontalLayoutGroup row)
		{
			return row.transform.Cast<Transform>().Select(b => b.GetComponent<LayoutElement>()).Where(e => e != null).Sum(e => Mathf.Max(e.minWidth, 0f)) + row.spacing * (row.transform.childCount - 1);
		}

		/// <summary>Moves a row's last button to a row of its own under it (at its right end; one as wide as the card, its words wrapping, lines up with the row's left edge) when the row is wider than the card, and then, while a row is still wider than the card (a long language's Back and Show me), its last button to the start of the row under it, row by row.</summary>
		private void Fit(VerticalLayoutGroup column, HorizontalLayoutGroup row, ThemedButton last)
		{
			float room = cardWidth - 48f;
			if (WidthOf(row) <= room)
			{
				return;
			}
			HorizontalLayoutGroup under = MoreButtons(column);
			last.transform.SetParent(under.transform, false);
			HorizontalLayoutGroup over = row;
			while (over != null)
			{
				List<ThemedButton> buttons = over.transform.Cast<Transform>().Select(t => t.GetComponent<ThemedButton>()).Where(b => b != null).ToList();
				if (WidthOf(over) <= room || buttons.Count < 2)
				{
					over = over == row ? under : NextRow(column, over);
					continue;
				}
				HorizontalLayoutGroup next = NextRow(column, over) ?? MoreButtons(column);
				buttons[buttons.Count - 1].transform.SetParent(next.transform, false);
				buttons[buttons.Count - 1].transform.SetAsFirstSibling();
			}
		}

		/// <summary>A row of the card's buttons under the others, its buttons at its right end.</summary>
		private static HorizontalLayoutGroup MoreButtons(VerticalLayoutGroup column)
		{
			HorizontalLayoutGroup more = Ui.Row(column.transform, 8f, null, "More buttons");
			more.childAlignment = TextAnchor.MiddleRight;
			return more;
		}

		/// <summary>The row of the card's buttons under a row of them, or null.</summary>
		private static HorizontalLayoutGroup NextRow(VerticalLayoutGroup column, HorizontalLayoutGroup row)
		{
			int at = row.transform.GetSiblingIndex();
			return column.transform.Cast<Transform>().Where(t => t.GetSiblingIndex() > at && t.name == "More buttons").Select(t => t.GetComponent<HorizontalLayoutGroup>()).FirstOrDefault();
		}

		private void BuildFinished(VerticalLayoutGroup column, Tutorial running)
		{
			HorizontalLayoutGroup head = Ui.Row(column.transform, 10f, null, "Head");
			Image tick = Ui.Image(head.transform, "icon_check", StudioTheme.Current.ColorOf("ok"), "Tick");
			tick.raycastTarget = false;
			Ui.Size(tick, 30f, 30f);
			TextMeshProUGUI title = Ui.Text(head.transform, StudioText.Get("tutorials.card.finished", ("tutorial", Tutorials.Words(running.Title))), 25f, true, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(title, flexibleWidth: 1f);
			Tutorial next = running.Next == null ? null : TutorialLibrary.Find(running.Next);
			bool offered = next != null && !TutorialProgress.Of(next.Id).Finished;
			Ui.Text(column.transform, offered ? StudioText.Get("tutorials.card.finished_next", ("tutorial", "<b>" + Tutorials.Words(next.Title) + "</b>")) : StudioText.Get("tutorials.card.finished_text", ("tutorials", StudioText.Get("tutorials.button"))), 20f, false, "text").richText = true;
			HorizontalLayoutGroup buttons = Ui.Row(column.transform, 8f, Ui.Pad(0, 0, 6, 0), "Buttons");
			WorkbenchUi.Small(buttons.transform, StudioText.Get("tutorials.button"), () =>
			{
				Tutorials.Close();
				app?.ShowDialog(new TutorialsDialog());
			}, ButtonKind.Plain, 120f, 46f);
			Ui.Space(buttons.transform);
			ThemedButton close = WorkbenchUi.Small(buttons.transform, StudioText.Get("common.close"), Tutorials.Close, offered ? ButtonKind.Plain : ButtonKind.Primary, 100f, 46f);
			if (!offered)
			{
				close.name = "Next";
				return;
			}
			ThemedButton start = WorkbenchUi.Small(buttons.transform, StudioText.Get("tutorials.card.start_next", ("tutorial", Tutorials.Words(next.Title))), () =>
			{
				if (app != null && app.Dialog is TutorialsDialog)
				{
					app.CloseDialog();
				}
				Tutorials.Start(next);
			}, ButtonKind.Primary, 120f, 46f);
			start.name = "Next";
			Fit(column, buttons, start);
		}

		private void BuildPill(Tutorial running)
		{
			string words = Tutorials.Finished ? StudioText.Get("tutorials.pill.finished") : StudioText.Get("tutorials.pill", ("step", Tutorials.StepIndex + 1), ("count", running.Steps.Count));
			ThemedButton button = Ui.Button(foldedForDialog ? root : UnderDialogs(), words, () =>
			{
				if (foldedForDialog)
				{
					ShowOverDialog();
				}
				else
				{
					Tutorials.Hide(false);
				}
			}, ButtonKind.Primary, 160f);
			button.name = "Tutorial pill";
			pill = (RectTransform)button.transform;
			pill.anchorMin = Vector2.zero;
			pill.anchorMax = Vector2.zero;
			pill.pivot = new Vector2(1f, 0f);
			LayoutElement size = button.GetComponent<LayoutElement>();
			pill.sizeDelta = new Vector2(size.preferredWidth, PillHeight);
		}

		/// <summary>Where the small button of a card the modder hid goes: a layer of the program's window just under its Game panel's layer and its dialogs (made the first time, again after the window is built anew), so the dimming of an open dialog or of the Game panel covers it as it covers the page; the overlay when the window has no such layers. The small button of a card folded beside a dialog stays on the overlay, over the dialog.</summary>
		private RectTransform UnderDialogs()
		{
			Transform window = app == null ? null : app.transform.Find("Window");
			Transform above = window == null ? null : window.Find("Game panel layer") ?? window.Find("Dialogs");
			if (above == null)
			{
				return root;
			}
			RectTransform layer = window.Find(PillLayer) as RectTransform;
			if (layer == null)
			{
				layer = Ui.Stretch(Ui.Node(PillLayer, window));
			}
			if (layer.GetSiblingIndex() != above.GetSiblingIndex() - 1)
			{
				layer.SetSiblingIndex(above.GetSiblingIndex());
			}
			return layer;
		}

		/// <summary>The name of the window's layer the hidden card's small button goes in (UnderDialogs).</summary>
		public const string PillLayer = "Tutorial pill";

		/// <summary>The gap the game link's strip keeps between its words and the small button at its right end (LinkBar.KeepRightClear), in canvas units.</summary>
		public const float PillGap = 12f;

		/// <summary>The small button's height: it fits in the game link's strip.</summary>
		public const float PillHeight = 34f;

		/// <summary>Where the small button goes (its lower right corner): at the right end of the game link's strip under the bar, which no page puts anything in and whose words keep clear of it (LinkBar.KeepRightClear), so it never covers what a step asks for.</summary>
		public static Vector2 PillSpot(Rect area)
		{
			return new Vector2(area.width - Margin, area.height - StudioApp.BarHeight - LinkBar.StripHeight + (LinkBar.StripHeight - PillHeight) / 2f);
		}

		/// <summary>Show me: does the step on its part, scrolled into view first (when its part isn't on screen, on the first of its where_anchors that is and can be done: the way there, such as the page's Back), or, when nothing can be done from here, flashes the card's line saying where the part is (or says it can't be done yet, kept until the step changes or the card points at another part, so the card's buttons don't move back under the pointer).</summary>
		private void ShowMe(TutorialStep step, string typed)
		{
			bool done = false;
			RectTransform dialog = PanelShown("Window/Dialogs/Dialog");
			string inDialog = dialog != null && UiAnchors.Find(step.Anchor) != null && !UiAnchors.Find(step.Anchor).IsChildOf(dialog) ? InDialog(step, dialog) : null;
			if (inDialog != null)
			{
				done = UiAnchors.ShowMe(inDialog);
			}
			else if (UiAnchors.Find(step.Anchor) != null)
			{
				UiAnchors.Reveal(UiAnchors.Find(step.Anchor));
				done = UiAnchors.ShowMe(step.Anchor, typed);
			}
			else
			{
				foreach (string other in step.WhereAnchors.Where(a => IsWayThere(step, a)))
				{
					UiAnchors.Reveal(UiAnchors.Find(other));
					if (UiAnchors.ShowMe(other))
					{
						done = true;
						break;
					}
				}
			}
			if (!done)
			{
				cantShowFor = builtFor;
				cantShowPointed = PointedId(step);
				pulseAway = true;
			}
		}

		/// <summary>The first of a step's where_anchors inside an open dialog its own part is behind (the dialog its part opened, where the step goes on, such as the kinds New ability asks for), or null.</summary>
		private static string InDialog(TutorialStep step, RectTransform dialog)
		{
			return step.WhereAnchors.FirstOrDefault(id => UiAnchors.Find(id) != null && UiAnchors.Find(id).IsChildOf(dialog));
		}

		/// <summary>The part a step's card points at now: its anchor while on screen, else the first of its where_anchors on screen (the way there), else null.</summary>
		public static RectTransform Pointed(TutorialStep step)
		{
			string id = PointedId(step);
			return id == null ? null : UiAnchors.Find(id);
		}

		/// <summary>The anchor id of the part a step's card points at now (Pointed), or null.</summary>
		public static string PointedId(TutorialStep step)
		{
			if (step == null)
			{
				return null;
			}
			if (step.Anchor != null && UiAnchors.Find(step.Anchor) != null)
			{
				return step.Anchor;
			}
			return step.WhereAnchors.FirstOrDefault(id => IsWayThere(step, id));
		}

		/// <summary>Whether one of a step's where_anchors is a way to its part now: on screen, and for the page's Back only while the page shown isn't the step's own (OnItsPage), so a part its own page hides for now (no size for art that can't be used) never sends the modder back from it.</summary>
		private static bool IsWayThere(TutorialStep step, string id)
		{
			return UiAnchors.Find(id) != null && (id != "page.back" || !OnItsPage(step));
		}

		/// <summary>Whether the page a step's part is on shows: another part named with the same first word as its anchor (workbench., ability., timing.) is on screen.</summary>
		public static bool OnItsPage(TutorialStep step)
		{
			int dot = step?.Anchor == null ? -1 : step.Anchor.IndexOf('.');
			if (dot <= 0)
			{
				return false;
			}
			string prefix = step.Anchor.Substring(0, dot + 1);
			return UiAnchors.Shown.Any(id => id != step.Anchor && id.StartsWith(prefix, StringComparison.Ordinal));
		}

		/// <summary>The words a where_anchor has of its own on the card, saying what the framed way there does wherever the step is (the step's where says how to reach its part from the Mods page): the page's Back, the ability screen's Sentence, a hero's way to its page; null for the others.</summary>
		public static string WayWords(string anchor)
		{
			switch (anchor)
			{
				case "page.back":
					return StudioText.Get("tutorials.card.go_back");
				case "ability.view.sentence":
					return StudioText.Get("tutorials.card.to_sentence");
				case "words.hero_page":
					return StudioText.Get("tutorials.card.hero_page");
				default:
					return null;
			}
		}

		/// <summary>What the card says while the step's part isn't on screen: the framed way there's own words (WayWords), else the step's where, else the usual words.</summary>
		private static string MissingWords(TutorialStep step)
		{
			string way = WayWords(PointedId(step));
			return way ?? (step.Where != null ? Tutorials.Words(step.Where, step.Words) : StudioText.Get("tutorials.card.not_here"));
		}

		/// <summary>For each step, each part of each page laid out (when its part, or the way to it the card frames, first shows, known by its anchor id and the page's layout it is in), whenever the list it is in is still where it was left (looked at, or scrolled to it; a panel filled again keeps its place): that part to be scrolled into view when the lists it is in hide most of it, so a page still laying itself out, or a panel filled again, can't hide it, while a list the modder scrolled stays where they put it (a page laid out anew is looked at afresh); and when it isn't on screen but its way there is the ability screen's Sentence (the view the step explains), that view to be opened once (not after its own part was shown: own); done by Refresh, outside the canvases' drawing (Revealed).</summary>
		private void RevealOnce(TutorialStep step, RectTransform main, string mainId, Rect area, bool own)
		{
			if (step == null || builtFor == null)
			{
				return;
			}
			if (main != null)
			{
				string key = (mainId ?? "") + "@" + LaidOutIn(main).ToString(System.Globalization.CultureInfo.InvariantCulture);
				if (revealSeenFor != builtFor || revealSeenId != key)
				{
					revealSeenFor = builtFor;
					revealSeenId = key;
					revealSeenFrame = Time.frameCount;
					revealTried = Rect.zero;
				}
				if (Application.isPlaying && Time.frameCount < revealSeenFrame + RevealFrames)
				{
					return;
				}
				Vector2 scrolled = ScrolledTo(main);
				if (revealedFor == builtFor && revealedId == key && scrolled != revealedScroll)
				{
					return;
				}
				revealedFor = builtFor;
				revealedId = key;
				revealedScroll = scrolled;
				if (own)
				{
					sentenceFor = builtFor;
				}
				Vector3[] corners = new Vector3[4];
				main.GetWorldCorners(corners);
				Vector2 low = root.InverseTransformPoint(corners[0]);
				Vector2 high = root.InverseTransformPoint(corners[2]);
				Rect whole = Rect.MinMaxRect(Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y), Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
				Rect shown = BoxOf(main, area);
				if (whole.width * whole.height > 1f && shown.width * shown.height < whole.width * whole.height * 0.5f && !SamePlace(whole, revealTried))
				{
					revealTried = whole;
					revealing = main;
				}
				return;
			}
			if (sentenceFor != builtFor && PointedId(step) == "ability.view.sentence" && app != null && app.Dialog == null)
			{
				sentenceFor = builtFor;
				openSentence = true;
			}
		}

		private RectTransform revealing;

		private bool openSentence;

		private string revealSeenFor;

		private string revealSeenId;

		/// <summary>Which layout of the window a part is in: the top piece it is under in the window's page area, dialogs' layer or another layer of a root canvas (a page laid out again makes a new one; a panel filled again inside it doesn't).</summary>
		private static int LaidOutIn(Transform part)
		{
			Transform at = part;
			while (at.parent != null && at.parent.parent != null)
			{
				Canvas canvas = at.parent.parent.GetComponent<Canvas>();
				if (canvas != null && canvas.isRootCanvas)
				{
					break;
				}
				at = at.parent;
			}
			return at.GetInstanceID();
		}

		private int revealSeenFrame;

		/// <summary>How many frames after a step's part first shows RevealOnce waits before it looks whether its lists hide it (laid out by then: a panel just opened places its parts a frame later).</summary>
		public const int RevealFrames = 2;

		/// <summary>Does what RevealOnce asked: the step's part scrolled into view, the ability screen's sentence opened.</summary>
		private void Revealed()
		{
			RectTransform part = revealing;
			revealing = null;
			if (part != null)
			{
				UiAnchors.Reveal(part);
				revealedScroll = ScrolledTo(part);
			}
			if (openSentence)
			{
				openSentence = false;
				UiAnchors.ShowMe("ability.view.sentence");
			}
		}

		/// <summary>The dialog the card stands beside, in its column, while it is open (it moves left of the column, DialogPlace), or null: the card would have covered some of it floating.</summary>
		private RectTransform dialogDockedFor;

		/// <summary>Whether the card is folded to its small button while a dialog too wide to stand beside it is open (not saved: it comes back when the dialog closes).</summary>
		private bool foldedForDialog;

		/// <summary>The dialog the modder opened the folded card over anyway (its small button), or null.</summary>
		private RectTransform overDialog;

		private string revealedFor;

		/// <summary>The anchor id and layout of the part RevealOnce last looked at for the step (revealedFor): the way there and then the part itself, each looked at afresh on each page layout.</summary>
		private string revealedId;

		/// <summary>Where the list the part RevealOnce last looked at is in was left (as it was looked at, or once scrolled to it): while it stays there the part is looked at again (a page still laying itself out, a panel filled again), once the modder scrolls it the part is left alone.</summary>
		private Vector2 revealedScroll;

		/// <summary>Where the part was the last time RevealOnce asked for it to be scrolled into view: a part still there, hidden, couldn't be shown more (taller than its list), so it isn't asked again until it moves.</summary>
		private Rect revealTried;

		/// <summary>Whether two places of a part on the overlay are the same, to a canvas unit.</summary>
		private static bool SamePlace(Rect a, Rect b)
		{
			return Mathf.Abs(a.xMin - b.xMin) < 1f && Mathf.Abs(a.yMin - b.yMin) < 1f && Mathf.Abs(a.width - b.width) < 1f && Mathf.Abs(a.height - b.height) < 1f;
		}

		/// <summary>Where the nearest list a part is in is scrolled to (its content's place), or zero for a part in no list.</summary>
		private static Vector2 ScrolledTo(RectTransform part)
		{
			for (Transform up = part == null ? null : part.parent; up != null; up = up.parent)
			{
				ScrollRect list = up.GetComponent<ScrollRect>();
				if (list != null && list.content != null && part.IsChildOf(list.content))
				{
					Vector2 at = list.content.anchoredPosition;
					return new Vector2(Mathf.Round(at.x), Mathf.Round(at.y));
				}
			}
			return Vector2.zero;
		}

		/// <summary>The step the Sentence view was opened for, or whose part was shown already (it isn't opened for it again).</summary>
		private string sentenceFor;

		private float columnRoom = -1f;

		private bool scrolling;

		/// <summary>Whether the card stands in the column at the window's right edge: docked beside the page, or beside a dialog.</summary>
		public bool InColumn => docked || dialogDockedFor != null;

		/// <summary>Whether the card is folded to its small button while a dialog too wide to stand beside it is open.</summary>
		public bool FoldedForDialog => foldedForDialog;

		/// <summary>The space between a page's head (StudioPage.DockHead) and the card docked under it, in canvas units.</summary>
		public const float HeadGap = 8f;

		/// <summary>The top of the column at the window's right edge (on the overlay, from its bottom): under the game link's strip, or under the page's head (StudioPage.DockHead) while docked beside a page with one and no dialog is open.</summary>
		private float ColumnTop(Rect area, RectTransform dialog)
		{
			float top = area.height - StudioApp.BarHeight - LinkBar.StripHeight - Margin;
			RectTransform head = docked && dialog == null && app != null && app.Page != null ? app.Page.DockHead : null;
			if (head != null && head.gameObject.activeInHierarchy)
			{
				top = Mathf.Min(top, Bounds(head, area, 0f).yMin - HeadGap);
			}
			return top;
		}

		/// <summary>The open dialog, else the open Game panel, else null: what the card stands beside in its column when it would cover it.</summary>
		private RectTransform Blocker()
		{
			RectTransform dialog = PanelShown("Window/Dialogs/Dialog");
			return dialog != null ? dialog : app != null && app.GamePanelLayer != null ? Shown(app.GamePanelLayer.Find("Game panel room/Game panel")) : null;
		}

		/// <summary>Opens the card over a dialog (or the Game panel) too wide to stand beside it, from its small button (the modder asked; it folds again over the next such dialog).</summary>
		private void ShowOverDialog()
		{
			overDialog = Blocker();
			foldedForDialog = false;
			dirty = true;
		}

		/// <summary>Places the frame and the dimming around the step's part (when it is on screen and not under an open dialog it isn't in, nor under a file picker, the program's own or the note waiting for the system's, else says so on the card), the card where it keeps clear (Spot; in the column beside the page or beside a dialog it would cover, folded to its small button beside a dialog too wide for that), the tick of the step just done while it is new, and the small button.</summary>
		private void Place()
		{
			Rect area = root.rect;
			TutorialStep step = Tutorials.Hidden ? null : Tutorials.Step;
			RectTransform main = step?.Anchor == null ? null : UiAnchors.Find(step.Anchor);
			RectTransform target = step?.Anchor == null ? null : Pointed(step);
			RectTransform dialog = PanelShown("Window/Dialogs/Dialog");
			RectTransform gamePanel = app != null && app.GamePanelLayer != null ? Shown(app.GamePanelLayer.Find("Game panel room/Game panel")) : null;
			string inDialog = target != null && dialog != null && !target.IsChildOf(dialog) ? InDialog(step, dialog) : null;
			if (inDialog != null)
			{
				target = UiAnchors.Find(inDialog);
				main = target;
			}
			bool behind = target != null && dialog != null && !target.IsChildOf(dialog);
			RectTransform wayShown = behind ? null : target;
			if (behind)
			{
				target = null;
			}
			Rect? box = target == null ? (Rect?)null : BoxOf(target, area);
			if (box.HasValue && (box.Value.width < 1f || box.Value.height < 1f || Sliver(box.Value, Bounds(target, area, FramePad))))
			{
				box = null;
				target = null;
			}
			RectTransform over = new[] { UiAnchors.Find("popover"), UiAnchors.Find("workbench.problems_list"), gamePanel }.FirstOrDefault(p => p != null && (target == null || !target.IsChildOf(p)));
			if (box.HasValue && ((over != null && Bounds(over, area, 0f).Overlaps(box.Value)) || FilePicker.Showing))
			{
				box = null;
			}
			bool inPanel = target != null && ((dialog != null && target.IsChildOf(dialog)) || (gamePanel != null && target.IsChildOf(gamePanel)));
			for (int i = 0; i < 4; i++)
			{
				dims[i].gameObject.SetActive(box.HasValue && !inPanel);
				edges[i].gameObject.SetActive(box.HasValue);
			}
			if (box.HasValue)
			{
				Rect r = box.Value;
				Set(dims[0], 0f, 0f, area.width, r.yMin);
				Set(dims[1], 0f, r.yMax, area.width, area.height - r.yMax);
				Set(dims[2], 0f, r.yMin, r.xMin, r.height);
				Set(dims[3], r.xMax, r.yMin, area.width - r.xMax, r.height);
				Set(edges[0], r.xMin - FrameWidth, r.yMin - FrameWidth, r.width + 2f * FrameWidth, FrameWidth);
				Set(edges[1], r.xMin - FrameWidth, r.yMax, r.width + 2f * FrameWidth, FrameWidth);
				Set(edges[2], r.xMin - FrameWidth, r.yMin, FrameWidth, r.height);
				Set(edges[3], r.xMax, r.yMin, FrameWidth, r.height);
				float glow = 0.75f + 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.realtimeSinceStartup * 4f));
				foreach (Image edge in edges)
				{
					Color color = edge.color;
					color.a = glow;
					edge.color = color;
				}
			}
			if (away != null && step != null)
			{
				bool missing = step.Anchor != null && main == null;
				bool cantShow = cantShowFor != null && cantShowFor == builtFor && cantShowPointed == PointedId(step);
				string problem = Tutorials.Problem;
				string said = problem != null ? StudioText.Get("tutorials.card.art_unusable", ("why", problem)) : behind ? StudioText.Get("tutorials.card.behind_dialog") : missing ? MissingWords(step) : cantShow ? StudioText.Get("tutorials.card.cant_show") : "";
				if (away.text != said)
				{
					away.text = said;
				}
				if (away.gameObject.activeSelf != (said.Length > 0))
				{
					away.gameObject.SetActive(said.Length > 0);
				}
				if (pulseAway && away.gameObject.activeSelf)
				{
					pulseAway = false;
					WorkbenchUi.Pulse(away);
				}
			}
			RevealOnce(step, main ?? (PointedId(step) == "ability.view.sentence" ? null : wayShown), main != null ? inDialog ?? step.Anchor : PointedId(step), area, main != null);
			if (doneLine != null && doneLine.gameObject.activeSelf && Time.realtimeSinceStartup - Tutorials.JustDoneAt > DoneSeconds && Application.isPlaying)
			{
				CanvasGroup fade = doneLine.GetComponent<CanvasGroup>() ?? doneLine.gameObject.AddComponent<CanvasGroup>();
				fade.alpha = DoneFaded;
			}
			RectTransform blocker = dialog != null ? dialog : gamePanel;
			if (blocker == null)
			{
				if (dialogDockedFor != null && !docked)
				{
					cardWidth = CardWidth;
					spot = null;
					dirty = true;
				}
				dialogDockedFor = null;
				overDialog = null;
				if (foldedForDialog)
				{
					foldedForDialog = false;
					dirty = true;
				}
			}
			else if (dialogDockedFor != null && dialogDockedFor != blocker)
			{
				dialogDockedFor = null;
				if (!docked)
				{
					cardWidth = CardWidth;
					spot = null;
					dirty = true;
				}
			}
			if (card != null)
			{
				Vector2 size = new Vector2(card.rect.width > 1f ? card.rect.width : cardWidth, Mathf.Max(card.rect.height, 120f));
				bool remembered = app != null && app.Page != null && (app.Page.DocksCard || dockedPages.Contains(PageKey(app.Page)));
				if (app != null && app.Page != spotPage)
				{
					spotPage = app.Page;
					spot = null;
					dockFrame = Time.frameCount;
					coveredChecks = 0;
				}
				bool looking = dockFrame >= 0;
				Dock(remembered);
				if (docked)
				{
					app?.KeepRightClear(DockRoom, step?.Anchor);
					dockFrame = -1;
				}
				if (placedByHand.HasValue)
				{
					placedByHand = new Vector2(Mathf.Clamp(placedByHand.Value.x, 0f, Mathf.Max(0f, area.width - size.x)), Mathf.Clamp(placedByHand.Value.y, 0f, Mathf.Max(0f, area.height - size.y)));
					card.anchoredPosition = placedByHand.Value;
				}
				else
				{
					RectTransform popover = UiAnchors.Find("popover");
					List<RectTransform> kept = new List<RectTransform> { popover, UiAnchors.Find("panel.docked"), UiAnchors.Find("workbench.problems_list") };
					kept.AddRange(step == null ? Enumerable.Empty<RectTransform>() : step.Clear.Select(UiAnchors.Find));
					List<Rect> panels = kept.Where(p => p != null && (target == null || p != target)).Select(p => Bounds(p, area, 0f)).ToList();
					List<Rect> withDialog = blocker != null ? panels.Concat(new[] { Bounds(blocker, area, 0f) }).ToList() : panels;
					RectTransform pointed = target;
					float top = ColumnTop(area, blocker);
					Vector2 column = DockSpot(area, size, top);
					if (InColumn && Covered(column, size, box, panels) <= 0f)
					{
						card.anchoredPosition = column;
					}
					else
					{
						card.anchoredPosition = Spot(area, size, box, withDialog, () => Content(pointed, area));
						if (blocker != null && dialogDockedFor == null && Overlap(new Rect(card.anchoredPosition, size), Bounds(blocker, area, 0f)) > 0f)
						{
							dialogDockedFor = blocker;
							cardWidth = DockWidth;
							spot = null;
							dirty = true;
							card.anchoredPosition = DockSpot(area, size, top);
						}
					}
					if (!docked && dialog == null && gamePanel == null && popover == null && DockCheckDue())
					{
						List<Rect> content = Content(pointed, area);
						bool coveringHere = Covered(card.anchoredPosition, size, box, panels, content) > 0f;
						coveredChecks = coveringHere ? coveredChecks + 1 : 0;
						Vector2 best = Choose(area, size, box, panels, false, out bool _, content);
						if (coveringHere && (Covered(best, size, box, panels, content) > 0f || coveredChecks >= CoveredChecks) && spotPage != null)
						{
							dockedPages.Add(PageKey(spotPage));
							Dock(true);
						}
					}
					float room = top - Margin;
					if (InColumn && !dirty && (Mathf.Abs(room - columnRoom) > 1f && (scrolling || size.y > room + 1f) || !scrolling && size.y > room + 1f))
					{
						dirty = true;
					}
				}
				if (blocker != null && InColumn && overDialog != blocker && !DialogPlace.FitsBeside(LayoutUtility.GetMinWidth(blocker), area.width, DockRoom))
				{
					foldedForDialog = true;
					dirty = true;
				}
				Veil(Application.isPlaying && Hides(looking, placedByHand.HasValue, blocker != null || UiAnchors.Find("popover") != null, dirty, dockFrame >= 0, InColumn));
			}
			else if (!foldedForDialog)
			{
				Dock(false);
			}
			app?.KeepDialogsClear(InColumn && !foldedForDialog ? DockRoom : 0f);
			if (pill != null)
			{
				pill.anchoredPosition = PillSpot(pill.parent is RectTransform under && under != root ? under.rect : area);
			}
			app?.LinkBar?.KeepRightClear(pill != null && pill.gameObject.activeSelf ? Margin + pill.rect.width + PillGap : 0f);
		}

		/// <summary>Where a part of the screen is on the overlay (its lower left corner at the overlay's), framed with FramePad around it and cut to what the lists it scrolls in show of it (empty when scrolled out of sight).</summary>
		private Rect BoxOf(RectTransform target, Rect area)
		{
			Rect box = Bounds(target, area, FramePad);
			for (Transform parent = target.parent; parent != null; parent = parent.parent)
			{
				if (parent.GetComponent<RectMask2D>() != null || parent.GetComponent<Mask>() != null)
				{
					Rect shown = Bounds((RectTransform)parent, area, FramePad);
					box = Rect.MinMaxRect(Mathf.Max(box.xMin, shown.xMin), Mathf.Max(box.yMin, shown.yMin), Mathf.Min(box.xMax, shown.xMax), Mathf.Min(box.yMax, shown.yMax));
				}
			}
			return Rect.MinMaxRect(box.xMin, box.yMin, Mathf.Max(box.xMin, box.xMax), Mathf.Max(box.yMin, box.yMax));
		}

		/// <summary>The most a part scrolled mostly out of its list may show, in canvas units, and still not be framed: a frame round a sliver of a button reads as an empty bar.</summary>
		public const float SliverMost = 40f;

		/// <summary>Whether what a list shows of a part (shown) is a sliver of the whole part (whole, both framed with FramePad): under half of it and at most SliverMost across that way, so the frame is left off until the part is scrolled back into view.</summary>
		public static bool Sliver(Rect shown, Rect whole)
		{
			bool thin = shown.height < whole.height * 0.5f && shown.height <= SliverMost;
			bool narrow = shown.width < whole.width * 0.5f && shown.width <= SliverMost;
			return thin || narrow;
		}

		/// <summary>A rectangle's bounds on the overlay, grown by pad and kept inside the overlay.</summary>
		private Rect Bounds(RectTransform rect, Rect area, float pad)
		{
			Vector3[] corners = new Vector3[4];
			rect.GetWorldCorners(corners);
			Vector2 low = new Vector2(float.MaxValue, float.MaxValue);
			Vector2 high = new Vector2(float.MinValue, float.MinValue);
			foreach (Vector3 point in corners)
			{
				Vector2 local = (Vector2)root.InverseTransformPoint(point) - area.min;
				low = Vector2.Min(low, local);
				high = Vector2.Max(high, local);
			}
			low = Vector2.Max(low - Vector2.one * pad, Vector2.zero);
			high = Vector2.Min(high + Vector2.one * pad, area.size);
			return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
		}

		private static void Set(Image mark, float x, float y, float width, float height)
		{
			RectTransform rect = mark.rectTransform;
			rect.anchoredPosition = new Vector2(x, y);
			rect.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
		}

		/// <summary>Where the page's controls show on the overlay (buttons, fields, scroll bars, and what takes clicks of its own such as a stage, up to a quarter of the overlay), cut to what their lists show of them, the framed part's own left out.</summary>
		private List<Rect> Controls(RectTransform target, Rect area)
		{
			List<Rect> found = new List<Rect>();
			Transform page = app == null ? null : app.transform.Find("Window/Page");
			if (page == null)
			{
				return found;
			}
			foreach (MonoBehaviour control in page.GetComponentsInChildren<MonoBehaviour>())
			{
				bool takesClicks = control is Selectable || (control is IPointerClickHandler || control is IPointerDownHandler) && !(control is ClickRescue);
				if (!takesClicks || !control.isActiveAndEnabled || !(control.transform is RectTransform rect) || target != null && control.transform.IsChildOf(target))
				{
					continue;
				}
				Rect box = BoxOf(rect, area);
				if (box.width >= 1f && box.height >= 1f && box.width * box.height <= area.width * area.height / 4f)
				{
					found.Add(box);
				}
			}
			return found;
		}

		/// <summary>The words the page shows on the overlay (each label's text as drawn, cut to what its lists show of it), the framed part's own left out: a card over them would cut their lines.</summary>
		private List<Rect> Words(RectTransform target, Rect area)
		{
			List<Rect> found = new List<Rect>();
			Transform page = app == null ? null : app.transform.Find("Window/Page");
			if (page == null)
			{
				return found;
			}
			foreach (TMP_Text label in page.GetComponentsInChildren<TMP_Text>())
			{
				if (!label.isActiveAndEnabled || string.IsNullOrWhiteSpace(label.text) || label.color.a < 0.05f || target != null && label.transform.IsChildOf(target))
				{
					continue;
				}
				Bounds drawn = label.textBounds;
				if (drawn.size.x <= 0f || drawn.size.y <= 0f)
				{
					continue;
				}
				Vector2 low = (Vector2)root.InverseTransformPoint(label.transform.TransformPoint(drawn.min)) - area.min;
				Vector2 high = (Vector2)root.InverseTransformPoint(label.transform.TransformPoint(drawn.max)) - area.min;
				Rect words = Rect.MinMaxRect(Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y), Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
				Rect shown = BoxOf(label.rectTransform, area);
				Rect cut = Rect.MinMaxRect(Mathf.Max(words.xMin, shown.xMin), Mathf.Max(words.yMin, shown.yMin), Mathf.Min(words.xMax, shown.xMax), Mathf.Min(words.yMax, shown.yMax));
				if (cut.width >= 1f && cut.height >= 1f)
				{
					found.Add(cut);
				}
			}
			return found;
		}

		/// <summary>The page's controls and words where they show on the overlay (Controls, Words): what a floating card keeps off.</summary>
		private List<Rect> Content(RectTransform target, Rect area)
		{
			List<Rect> content = Controls(target, area);
			content.AddRange(Words(target, area));
			return content;
		}

		/// <summary>Keeps the card out of sight (drawn clear, letting clicks through) while the page just shown is still to be looked at for whether the card docks (DockCheckDue's first look, two frames after it was shown, once it is laid out) and in the frame it docks (laid out again in the column the next), so it never stands over the page's controls before it docks (A8-02: under load it stood over the mod page's character list for 1–3 s, catching a click meant for the list).</summary>
		private void Veil(bool hidden)
		{
			if (card == null)
			{
				return;
			}
			CanvasGroup group = card.GetComponent<CanvasGroup>();
			if (group == null)
			{
				if (!hidden)
				{
					return;
				}
				group = card.gameObject.AddComponent<CanvasGroup>();
			}
			group.alpha = hidden ? 0f : 1f;
			group.blocksRaycasts = !hidden;
			group.interactable = !hidden;
		}

		/// <summary>Whether the card is kept out of sight (Veil) on a page shown since the last look at its dock (looking): not when the modder placed it by hand or a dialog, the Game panel or a popover is open (it is placed by them); while the look is still to come (waiting) unless it is in the column already; and in the frame it is laid out again (dirty: docked by the look, it stands in the column the next frame).</summary>
		public static bool Hides(bool looking, bool byHand, bool blocked, bool dirty, bool waiting, bool inColumn)
		{
			return looking && !byHand && !blocked && (dirty || waiting && !inColumn);
		}

		/// <summary>Whether the card is kept out of sight for now (Veil).</summary>
		public bool Veiled => card != null && card.GetComponent<CanvasGroup>() is CanvasGroup group && group.alpha < 0.5f;

		/// <summary>How many looks in a row (DockCheckDue) find the floating card over some of the page's controls or words before it docks even when another place seemed free (the place it floats at is chosen to cover least, so a card still over them has nowhere better).</summary>
		public const int CoveredChecks = 2;

		private int coveredChecks;

		/// <summary>How a page is known among the pages that needed the card docked: its kind.</summary>
		private static string PageKey(StudioPage page)
		{
			return page.GetType().Name;
		}

		/// <summary>Whether to look again at whether the page leaves the card a free place: two frames after a page is shown (laid out by then; never before), then every RecheckSeconds.</summary>
		private bool DockCheckDue()
		{
			if (dockFrame >= 0 && Time.frameCount <= dockFrame + 1 && Application.isPlaying)
			{
				return false;
			}
			float now = Time.realtimeSinceStartup;
			bool soon = dockFrame >= 0;
			if (!soon && now - dockChecked < RecheckSeconds)
			{
				return false;
			}
			dockFrame = -1;
			dockChecked = now;
			return true;
		}

		/// <summary>The card's width while docked, in canvas units: a little narrower than a floating narrow card, as the page gives up that much of its width.</summary>
		public const float DockWidth = 340f;

		/// <summary>The width of the column a docked card takes at the window's right edge, its margins and a frame beside it counted, in canvas units.</summary>
		public const float DockRoom = Margin + DockWidth + Gap + FramePad + FrameWidth;

		/// <summary>Where a docked card goes (its lower left corner): at the top of the column at the window's right edge, level with the page's top, DockWidth wide.</summary>
		public static Vector2 DockSpot(Rect area, Vector2 size)
		{
			return DockSpot(area, size, area.height - StudioApp.BarHeight - LinkBar.StripHeight - Margin);
		}

		/// <summary>Where a docked card goes (its lower left corner) in the column at the window's right edge whose top is at top (on the overlay, from its bottom), DockWidth wide.</summary>
		public static Vector2 DockSpot(Rect area, Vector2 size, float top)
		{
			return new Vector2(area.width - Margin - DockWidth, Mathf.Max(Margin, top - size.y));
		}

		/// <summary>Docks the card (on) or lets it float again: while a tutorial's card shows on a page where every place it could float covers some of the page's controls or words (the workbench, a long list of mods), it takes a column of its own at the window's right edge and the page is laid out narrower beside it (StudioApp.KeepRightClear), so it covers nothing and what the step points at stays in sight; a page that needed it once keeps it while the card shows (no page jumping between steps), and gets its whole width back while the card is hidden or gone.</summary>
		private void Dock(bool on)
		{
			if (docked == on)
			{
				return;
			}
			docked = on;
			app?.KeepRightClear(on ? DockRoom : 0f, on ? Tutorials.Step?.Anchor : null);
			cardWidth = on || dialogDockedFor != null ? DockWidth : CardWidth;
			spot = null;
			dirty = true;
		}

		/// <summary>How often the card's place is looked at again against the page's controls while it stays clear of the framed part and the panels, in seconds: a page laid out after the card was placed (its lists filled a frame later, a page shown after another) can have put a control under it.</summary>
		public const float RecheckSeconds = 0.5f;

		private float spotChecked = -100f;

		private int spotFrame = -1;

		/// <summary>Where the card goes (its lower left corner): where it was while it stays clear, the page and the window's size are the same (and, looked at again two frames after it was placed, once the page is laid out, then every RecheckSeconds, no place covers less of the page's controls), else as Choose says, keeping off the page's controls too (laid out again narrower when Choose says so).</summary>
		private Vector2 Spot(Rect area, Vector2 size, Rect? frame, List<Rect> panels, Func<List<Rect>> controls)
		{
			if (spot.HasValue && spotArea == area.size && Covered(spot.Value, size, frame, panels) <= 0f && Inside(area, spot.Value, size))
			{
				float now = Time.realtimeSinceStartup;
				bool soon = spotFrame >= 0 && Time.frameCount > spotFrame + 1;
				if (controls == null || !soon && now - spotChecked < RecheckSeconds)
				{
					return spot.Value;
				}
				spotFrame = -1;
				spotChecked = now;
				List<Rect> found = controls();
				float covered = Covered(spot.Value, size, frame, panels, found);
				if (covered > 0f)
				{
					Vector2 better = Choose(area, size, frame, panels, false, out bool _, found);
					if (Covered(better, size, frame, panels, found) < covered)
					{
						spot = better;
					}
				}
				return spot.Value;
			}
			spotArea = area.size;
			spotChecked = Time.realtimeSinceStartup;
			spotFrame = Time.frameCount;
			Vector2 best = Choose(area, size, frame, panels, cardWidth > NarrowWidth, out bool narrower, controls?.Invoke());
			if (narrower)
			{
				cardWidth = NarrowWidth;
				dirty = true;
			}
			spot = best;
			return best;
		}

		/// <summary>The place of Spots for a card of a size clear of the framed part (most), of the panels (an open dialog, the Game panel, a popover, a docked panel, the parts the step keeps clear) and of the page's controls (least), else covering least of them, the first in Spots' order among equals; narrower says whether a card NarrowWidth wide (when it may be) would cover less of the framed part and the panels, or, where it covers none of them but some of the page's controls, much less of those (NarrowShare).</summary>
		public static Vector2 Choose(Rect area, Vector2 size, Rect? frame, List<Rect> panels, bool mayNarrow, out bool narrower, List<Rect> controls = null)
		{
			Vector2 best = Spots(area, size, frame, panels).OrderBy(at => Covered(at, size, frame, panels, controls)).First();
			float covered = Covered(best, size, frame, panels);
			float coveredAll = Covered(best, size, frame, panels, controls);
			narrower = false;
			if (mayNarrow && coveredAll > 0f)
			{
				Vector2 narrow = new Vector2(NarrowWidth, size.y * 1.3f);
				List<Vector2> places = Spots(area, narrow, frame, panels);
				narrower = covered > 0f ? places.Min(at => Covered(at, narrow, frame, panels)) < covered : places.Min(at => Covered(at, narrow, frame, panels, controls)) < coveredAll * NarrowShare;
			}
			return best;
		}

		/// <summary>How much less of the page's controls a narrower card must cover than a wide one (as a share of what the wide one covers) for the card to be laid out narrower.</summary>
		public const float NarrowShare = 0.6f;

		/// <summary>A control up to this many canvas units square counts whole when the card covers any of it (a button cut through its words is as unusable as one covered), a bigger one (a stage, a list) by how much of it is covered.</summary>
		public const float WholeControl = 40000f;

		/// <summary>How much a card at a place covers: of the framed part (grown by 12, weighing a thousand times more), of the panels (PanelWeight times more) and of the page's controls (ControlWeight times more; a small one whole when touched at all, WholeControl).</summary>
		public static float Covered(Vector2 at, Vector2 size, Rect? frame, List<Rect> panels, List<Rect> controls = null)
		{
			Rect placed = new Rect(at, size);
			float score = frame.HasValue ? Overlap(placed, Grown(frame.Value, 12f)) * 1000f : 0f;
			score += (panels ?? new List<Rect>()).Sum(p => Overlap(placed, p)) * PanelWeight;
			return score + (controls ?? new List<Rect>()).Sum(c => Overlap(placed, c) > 0f && c.width * c.height <= WholeControl ? c.width * c.height : Overlap(placed, c)) * ControlWeight;
		}

		/// <summary>The places the card can go, in the order it prefers them: the lower right and lower left corners, above and below the framed part, beside it, beside and under each panel kept clear (an open dialog, a popover), along the bottom and a quarter, half and three quarters up each side (to keep off the page's controls), then the upper corners (over the pages' toolbars) last; each within the overlay, under the bar and the game link's strip.</summary>
		public static List<Vector2> Spots(Rect area, Vector2 size, Rect? frame, List<Rect> panels = null)
		{
			float top = area.height - StudioApp.BarHeight - LinkBar.StripHeight - Margin - size.y;
			List<Vector2> spots = new List<Vector2> { new Vector2(area.width - Margin - size.x, Margin), new Vector2(Margin, Margin) };
			if (frame.HasValue)
			{
				Rect f = frame.Value;
				float x = Mathf.Clamp(f.center.x - size.x / 2f, Margin, Mathf.Max(Margin, area.width - Margin - size.x));
				float y = Mathf.Clamp(f.center.y - size.y / 2f, Margin, Mathf.Max(Margin, top));
				spots.Add(new Vector2(x, f.yMax + Gap));
				spots.Add(new Vector2(x, f.yMin - Gap - size.y));
				spots.Add(new Vector2(f.xMin - Gap - size.x, y));
				spots.Add(new Vector2(f.xMax + Gap, y));
			}
			foreach (Rect p in panels ?? new List<Rect>())
			{
				float y = Mathf.Clamp(p.center.y - size.y / 2f, Margin, Mathf.Max(Margin, top));
				spots.Add(new Vector2(p.xMax + Gap, Margin));
				spots.Add(new Vector2(p.xMin - Gap - size.x, Margin));
				spots.Add(new Vector2(p.xMax + Gap, y));
				spots.Add(new Vector2(p.xMin - Gap - size.x, y));
				spots.Add(new Vector2(Mathf.Clamp(p.center.x - size.x / 2f, Margin, Mathf.Max(Margin, area.width - Margin - size.x)), p.yMin - Gap - size.y));
			}
			for (int quarter = 1; quarter <= 3; quarter++)
			{
				spots.Add(new Vector2(Mathf.Clamp(area.width * quarter / 4f - size.x / 2f, Margin, Mathf.Max(Margin, area.width - Margin - size.x)), Margin));
			}
			for (int third = 1; third <= 3; third++)
			{
				float up = Mathf.Clamp(Margin + (top - Margin) * third / 4f, Margin, Mathf.Max(Margin, top));
				spots.Add(new Vector2(area.width - Margin - size.x, up));
				spots.Add(new Vector2(Margin, up));
			}
			spots.Add(new Vector2(area.width - Margin - size.x, top));
			spots.Add(new Vector2(Margin, top));
			List<Vector2> inside = spots.Where(at => Inside(area, at, size)).ToList();
			return inside.Count > 0 ? inside : new List<Vector2> { new Vector2(Mathf.Max(0f, area.width - Margin - size.x), Margin) };
		}

		/// <summary>Whether a card at a place is within the overlay and under the bar and the game link's strip.</summary>
		private static bool Inside(Rect area, Vector2 at, Vector2 size)
		{
			return at.x >= 0f && at.y >= 0f && at.x + size.x <= area.width && at.y + size.y <= area.height - StudioApp.BarHeight - LinkBar.StripHeight;
		}

		private static float Overlap(Rect a, Rect b)
		{
			float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
			float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
			return w <= 0f || h <= 0f ? 0f : w * h;
		}

		private static Rect Grown(Rect r, float by)
		{
			return new Rect(r.x - by, r.y - by, r.width + 2f * by, r.height + 2f * by);
		}

		/// <summary>A panel of the program's window by its path under the program, while it shows, else null.</summary>
		private RectTransform PanelShown(string path)
		{
			return app == null ? null : Shown(app.transform.Find(path));
		}

		private static RectTransform Shown(Transform piece)
		{
			return piece != null && piece.gameObject.activeInHierarchy ? piece as RectTransform : null;
		}

		/// <summary>Whether what a step done by an event asks for is true already (Tutorials.AlreadyDone): the game connected (game.connected), the page or the dialog it opens shown (page.shown, dialog.shown), a test fight going on (fight.started), a character open on the workbench or its page (character.created: the steps after it work on the character open), Guide me on for the character on the workbench (guide.started), Timing and points open on a body of the kind named (timing.opened), the ability screen showing its advanced view (ability.advanced_shown), the character or ability shown saved with nothing left to save (character.saved, ability.saved); other events are things done, never true beforehand.</summary>
		public bool DoneAlready(TutorialStep step)
		{
			if (step == null || app == null)
			{
				return false;
			}
			switch (step.DoneEvent)
			{
				case "game.connected":
					return app.Link != null && app.Link.Connected;
				case "page.shown":
					return OnlyDetail(step, "page", out string page) && app.Page != null && app.Page.GetType().Name == page;
				case "dialog.shown":
					return OnlyDetail(step, "dialog", out string dialog) && app.Dialog != null && app.Dialog.GetType().Name == dialog;
				case "fight.started":
					return step.DoneWith.Count == 0 && app.Link != null && app.Link.InTestFight && !app.Link.TestFightOver;
				case "character.created":
					return step.DoneWith.Count == 0 && ((app.Page as WorkbenchPage)?.Session ?? (app.Page as HeroPage)?.Session) != null;
				case "timing.opened":
					return OnlyDetail(step, "body", out string body) && app.Page is AnimationDetailsPage details && details.Editing.Editable == (body == AnimationDetailsPage.OwnBody);
				case "guide.started":
					return step.DoneWith.Count == 0 && (app.Page as WorkbenchPage)?.Session?.Guiding == true;
				case "character.saved":
					WorkbenchSession session = (app.Page as WorkbenchPage)?.Session ?? (app.Page as HeroPage)?.Session;
					return step.DoneWith.Count == 0 && session != null && session.Draft.Saved && !session.Unsaved;
				case "ability.advanced_shown":
					AbilitySentenceScreen shown = app.Page as AbilitySentenceScreen;
					return step.DoneWith.Count == 0 && shown != null && shown.AdvancedShown && !shown.FlowShown;
				case "ability.saved":
					AbilityEditor editor = (app.Page as AbilitySentenceScreen)?.Editor;
					return step.DoneWith.Count == 0 && editor != null && !editor.IsNew && !editor.Dirty;
				default:
					return false;
			}
		}

		/// <summary>Whether a step's event must have exactly one detail, of this name (its value given).</summary>
		private static bool OnlyDetail(TutorialStep step, string name, out string value)
		{
			value = null;
			return step.DoneWith.Count == 1 && step.DoneWith.TryGetValue(name, out value);
		}

		/// <summary>Follows a game link's news as events (and stops following the last one).</summary>
		private void Follow(GameLink next)
		{
			if (link != null)
			{
				link.ConnectionChanged -= Connected;
				link.FightStarted -= FightStarted;
				link.FightEnded -= FightEnded;
				link.Reloaded -= Reloaded;
				link.Refreshed -= Refreshed;
			}
			link = next;
			if (link != null)
			{
				link.ConnectionChanged += Connected;
				link.FightStarted += FightStarted;
				link.FightEnded += FightEnded;
				link.Reloaded += Reloaded;
				link.Refreshed += Refreshed;
			}
		}

		private void Connected()
		{
			if (link != null && link.Connected)
			{
				StudioEvents.Raise("game.connected");
			}
		}

		private static void FightStarted(JSONNode message)
		{
			StudioEvents.Raise("fight.started");
		}

		private static void FightEnded(JSONNode message)
		{
			StudioEvents.Raise("fight.ended");
		}

		private static void Reloaded(JSONNode message)
		{
			StudioEvents.Raise("game.reloaded");
		}

		private static void Refreshed(GameRefresh refresh)
		{
			StudioEvents.Raise("live.refreshed");
		}

		private static void Gone(GameObject piece)
		{
			piece.SetActive(false);
			if (Application.isPlaying)
			{
				Destroy(piece);
			}
			else
			{
				DestroyImmediate(piece);
			}
		}
	}

	/// <summary>Lets the modder drag the tutorial's card out of the way: the distance dragged, in the overlay's units, goes to Moved (the overlay keeps the card there until the step changes).</summary>
	public sealed class TutorialCardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
	{
		/// <summary>Called with each distance dragged.</summary>
		public Action<Vector2> Moved;

		/// <summary>Takes the drag (so a button under the pointer isn't clicked as well).</summary>
		public void OnBeginDrag(PointerEventData data)
		{
		}

		/// <summary>Moves the card by the distance dragged.</summary>
		public void OnDrag(PointerEventData data)
		{
			Canvas canvas = GetComponentInParent<Canvas>();
			float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
			Moved?.Invoke(data.delta / scale);
		}
	}
}
