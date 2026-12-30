using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>One block on the flow view's canvas: its block of the model, its head (the part clicked and dragged), its marks (ran, how many times, a problem), its value chips, and its looks when picked, running or never run.</summary>
	public sealed class FlowBlockView
	{
		/// <summary>Its block of the model.</summary>
		public FlowBlock Block;

		/// <summary>The whole block (its head, arms and foot).</summary>
		public RectTransform Root;

		/// <summary>Its head, the part clicked.</summary>
		public Image Head;

		/// <summary>The head's fade (never run in a cast: dimmed).</summary>
		public CanvasGroup Fade;

		/// <summary>The mark shown once it ran.</summary>
		public Image Ran;

		/// <summary>How many times it ran, when more than once.</summary>
		public TextMeshProUGUI Count;

		/// <summary>The head's outline while it runs.</summary>
		public Outline Running;

		/// <summary>The head's outline while it is picked.</summary>
		public Outline Picked;

		/// <summary>Its value chips, by parameter name.</summary>
		public Dictionary<string, ThemedButton> Chips = new Dictionary<string, ThemedButton>(StringComparer.Ordinal);

		/// <summary>Its fold button (a C-shaped block's), or null.</summary>
		public ThemedButton Fold;
	}

	/// <summary>The ability screen's flow view, a third way to build an ability beside the sentence and Advanced (B14), made from the same model as Advanced (AdvancedSession, the ability's JSON) so every edit writes the same ability file and shows in the other views at once; laid out automatically, nothing extra saved. A row of tools (Play, Step, zoom, Show all, its settings, the problems chip, what is lit); the palette of blocks (FlowPaletteView) beside the canvas (FlowCanvas): a lane per event with its hat (folded or not), actions stacked in order, the lists an action holds as C-shaped blocks nested as deep as it goes (folded or not), tags where the flow jumps to another lane, "+ When…" adding a lane; blocks dragged in from the palette or moved by drag (a drop mark where they go; a C-shaped block carries its inner stack; dragged off the canvas, deleted), their key values as chips changed in place (FlowChips), copied and pasted (Ctrl+C, Ctrl+V, right-click), and Advanced's own panel of the part picked beside them (AdvancedDetail). Play casts on the stage with the cast's actions traced (FlowTrace) and lights each block as it runs; Step moves the stage one block at a time. Docs: mod-studio/docs/advanced-abilities.md (the flow view).</summary>
	public sealed class FlowView
	{
		/// <summary>The width of the part's panel beside the canvas, in canvas units.</summary>
		public const float PanelWidth = 440f;

		/// <summary>The width of a lane with no nesting, in canvas units.</summary>
		public const float LaneWidth = 280f;

		/// <summary>How much wider a lane gets for each level of nesting (a C-shaped block's arm).</summary>
		public const float Indent = 20f;

		/// <summary>The width of a C-shaped block's arm on its left.</summary>
		public const float Spine = 12f;

		/// <summary>The room kept above a block the canvas pans to (its lane's hat, or the block before it, in sight), in canvas units.</summary>
		public const float BlockRoom = 80f;

		/// <summary>The least height of the canvas and the panel.</summary>
		public const float Least = 180f;

		/// <summary>How near the canvas's edge, in canvas units, a held drag pans it.</summary>
		public const float PanEdge = 40f;

		/// <summary>How far above or below a stack a drop still goes into it, in the lanes' units.</summary>
		public const float DropReach = 14f;

		private readonly AbilitySentenceScreen screen;

		private readonly AdvancedSession session;

		private readonly FlowState state;

		private readonly RectTransform layer;

		private RectTransform holder;

		private FlowCanvas canvas;

		private RectTransform detailPanel;

		private RectTransform detailHolder;

		private ScrollRect detailScroll;

		private string shownPart;

		private TextMeshProUGUI said;

		private TextMeshProUGUI zoomWords;

		private string litSignature;

		private readonly Dictionary<string, Image> hatFaces = new Dictionary<string, Image>(StringComparer.Ordinal);

		private readonly Dictionary<string, Image> armFaces = new Dictionary<string, Image>(StringComparer.Ordinal);

		private readonly List<GameObject> inHeader = new List<GameObject>();

		private Transform header;

		private FlowView(AdvancedSession session, AbilitySentenceScreen screen, FlowState state, RectTransform layer)
		{
			this.session = session;
			this.screen = screen;
			this.state = state;
			this.layer = layer;
		}

		/// <summary>The lanes shown (the model).</summary>
		public List<FlowLane> Lanes { get; private set; } = new List<FlowLane>();

		/// <summary>The blocks on the canvas, by block key (the action's path as text).</summary>
		public Dictionary<string, FlowBlockView> Blocks { get; } = new Dictionary<string, FlowBlockView>(StringComparer.Ordinal);

		/// <summary>Each lane's hat, by lane key.</summary>
		public Dictionary<string, RectTransform> Hats { get; } = new Dictionary<string, RectTransform>(StringComparer.Ordinal);

		/// <summary>Each lane's fold button, by lane key.</summary>
		public Dictionary<string, ThemedButton> LaneFolds { get; } = new Dictionary<string, ThemedButton>(StringComparer.Ordinal);

		/// <summary>The jump tags on the blocks, by block key and then lane key (for tests and the hands).</summary>
		public Dictionary<string, ThemedButton> Jumps { get; } = new Dictionary<string, ThemedButton>(StringComparer.Ordinal);

		/// <summary>The "+ When…" buttons, by the path of what they add an event to (the ability's: Root's).</summary>
		public Dictionary<string, ThemedButton> Whens { get; } = new Dictionary<string, ThemedButton>(StringComparer.Ordinal);

		/// <summary>The stacks blocks can be dropped into, in the order they are laid out.</summary>
		public List<FlowStack> Stacks { get; } = new List<FlowStack>();

		/// <summary>The palette.</summary>
		public FlowPaletteView Palette { get; private set; }

		/// <summary>The part's panel's content (for tests and pictures), or null while the panel is closed.</summary>
		public RectTransform Detail { get; private set; }

		/// <summary>The canvas.</summary>
		public FlowCanvas Canvas => canvas;

		/// <summary>The format of the ability's actions (the session's: the game's and its mods' C# ones).</summary>
		public AdvancedFormat Format => session.Format;

		/// <summary>What is lit now (as last shown).</summary>
		public FlowLit Lit { get; private set; } = new FlowLit();

		/// <summary>The line saying what is lit (for tests and pictures).</summary>
		public string Said => said != null ? said.text : "";

		/// <summary>Whether the part's panel is shown.</summary>
		public bool PanelShown => detailPanel != null && detailPanel.gameObject.activeSelf;

		/// <summary>Lays the view out in a parent (the screen's sentence card) for the screen's ability, its state kept by the screen, its popovers opening in layer, its tools under the card's title in header (null: over the canvas).</summary>
		public static FlowView Build(Transform parent, AbilitySentenceScreen screen, FlowState state, RectTransform layer, Transform header = null)
		{
			return Build(parent, screen.Advanced, screen, state, layer, header);
		}

		/// <summary>Lays the view out in a parent for an ability's advanced session, on a screen (null: none, so nothing plays), its state kept by whoever shows it, its popovers opening in layer, its tools in header (null: over the canvas).</summary>
		public static FlowView Build(Transform parent, AdvancedSession session, AbilitySentenceScreen screen, FlowState state, RectTransform layer, Transform header = null)
		{
			FlowView view = new FlowView(session, screen, state, layer) { header = header };
			state.For(session.Editor?.Draft?.Id);
			view.holder = (RectTransform)Ui.Column(parent, 6f, null, "Flow view").transform;
			Ui.Size(view.holder, flexibleHeight: 1f).minHeight = Least;
			view.Lay();
			return view;
		}

		private void Lay()
		{
			Blocks.Clear();
			Hats.Clear();
			LaneFolds.Clear();
			Jumps.Clear();
			Whens.Clear();
			Stacks.Clear();
			hatFaces.Clear();
			armFaces.Clear();
			litSignature = null;
			EndDragMarks();
			Lanes = FlowModel.Of(session.Outline, session.Json, session.StatNames, formula => AdvancedResults.Words(session, formula));
			Tools(header ?? holder);
			HorizontalLayoutGroup body = Ui.Row(holder, 10f, null, "Body");
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			Ui.Size(body, flexibleHeight: 1f).minHeight = Least;
			Palette = FlowPaletteView.Build(body.transform, this, state);
			CanvasArea(body.transform);
			Panel(body.transform);
			FlowDriver driver = holder.gameObject.AddComponent<FlowDriver>();
			driver.Ticked = Tick;
			driver.Laid = () =>
			{
				canvas?.Restore();
				Reveal();
				ShowZoom();
			};
			LayoutRebuilder.ForceRebuildLayoutImmediate(holder);
			canvas.Restore();
			Light();
		}

		/// <summary>Lays the view out again: all of it (a fold, the palette folded; no JSON changed, so the screen doesn't), or only the part's panel and the picked marks (a pick: Relay()).</summary>
		public void Relay(bool all)
		{
			if (!all)
			{
				Relay();
				return;
			}
			if (detailScroll != null && detailScroll.content != null && shownPart == session.Selected)
			{
				session.DetailScroll = detailScroll.content.anchoredPosition.y;
			}
			foreach (GameObject made in inHeader.Where(m => m != null))
			{
				Gone(made);
			}
			inHeader.Clear();
			for (int i = holder.childCount - 1; i >= 0; i--)
			{
				Gone(holder.GetChild(i).gameObject);
			}
			FlowDriver old = holder.GetComponent<FlowDriver>();
			if (old != null)
			{
				UnityEngine.Object.DestroyImmediate(old);
			}
			Lay();
			Reveal();
		}

		/// <summary>The row of tools (under the card's title, or over the canvas), wrapping when short of room: Play, Step, zoom out, the zoom, zoom in, Show all, its settings, the problems chip and what is lit (beside the chip when the row wraps, not on a line of its own, so the canvas keeps its height).</summary>
		private void Tools(Transform parent)
		{
			FlowLayout row = SentenceView.Flow(parent, "Flow tools");
			row.wordGap = 8f;
			row.lineGap = 6f;
			inHeader.Add(row.gameObject);
			ThemedButton play = AdvancedFields.Small(row.transform, StudioText.Get("ability_flow.play"), Play, "ok", 16f);
			play.name = "Play";
			play.interactable = screen != null;
			Ui.Tooltip(play, StudioText.Get("ability_flow.play_tip"));
			ThemedButton step = AdvancedFields.Small(row.transform, StudioText.Get("ability_flow.step"), Step, "text", 16f);
			step.name = "Step";
			step.interactable = screen != null;
			Ui.Tooltip(step, StudioText.Get("ability_flow.step_tip"));
			UiAnchors.Register("ability.flow.step", (RectTransform)step.transform);
			ThemedButton smaller = AdvancedFields.Small(row.transform, StudioText.Get("ability_flow.zoom_out"), () => canvas.ZoomTo(state.Zoom / 1.2f), "text", 16f);
			smaller.name = "Zoom out";
			Ui.Tooltip(smaller, StudioText.Get("ability_flow.zoom_out_tip"));
			zoomWords = Ui.Text(row.transform, "", 14f, false, "muted", TextAlignmentOptions.Center);
			zoomWords.enableWordWrapping = false;
			LayoutElement zoomSize = Ui.Size(zoomWords, 52f, 30f);
			zoomSize.minWidth = 52f;
			ThemedButton bigger = AdvancedFields.Small(row.transform, StudioText.Get("ability_flow.zoom_in"), () => canvas.ZoomTo(state.Zoom * 1.2f), "text", 16f);
			bigger.name = "Zoom in";
			Ui.Tooltip(bigger, StudioText.Get("ability_flow.zoom_in_tip"));
			ThemedButton all = AdvancedFields.Small(row.transform, StudioText.Get("ability_flow.fit"), () => canvas.Fit(), "text", 16f);
			all.name = "Show all";
			Ui.Tooltip(all, StudioText.Get("ability_flow.fit_tip"));
			ThemedButton settings = AdvancedFields.Small(row.transform, StudioText.Get("ability_flow.settings"), () => Pick(OutlineKind.Settings, JsonPath.Root), "text", 16f);
			settings.name = "Its settings";
			Ui.Tooltip(settings, StudioText.Get("ability_flow.settings_tip"));
			AdvancedProblemsList.Chip(row.transform, session, layer, () => screen?.Live?.Content.Errors.Where(e => e.Contains(session.Editor.Draft.Id)), () => (RectTransform)canvas.transform, () => 520f, ShowPart);
			said = Ui.Text(row.transform, "", 15f, false, "muted", TextAlignmentOptions.MidlineLeft);
			said.name = "What is lit";
			said.richText = false;
			said.enableWordWrapping = false;
		}

		/// <summary>The canvas: a window (the stage's dark colour) onto the lanes laid side by side, each owner's lanes followed by its "+ When…".</summary>
		private void CanvasArea(Transform parent)
		{
			Image window = Ui.Fill(parent, "stage", 1f, "Flow canvas");
			Ui.Size(window, flexibleWidth: 1f, flexibleHeight: 1f).minWidth = LaneWidth * 0.6f;
			window.gameObject.AddComponent<RectMask2D>();
			UiAnchors.Register("ability.flow.canvas", window.rectTransform);
			RectTransform content = Ui.Node("Lanes", window.transform);
			content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
			content.pivot = new Vector2(0f, 1f);
			HorizontalLayoutGroup lanes = content.gameObject.AddComponent<HorizontalLayoutGroup>();
			lanes.spacing = 28f;
			lanes.padding = Ui.Pad(0, 0, 0, 24);
			lanes.childControlWidth = true;
			lanes.childControlHeight = true;
			lanes.childForceExpandWidth = false;
			lanes.childForceExpandHeight = false;
			lanes.childAlignment = TextAnchor.UpperLeft;
			ContentSizeFitter fit = content.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			canvas = window.gameObject.AddComponent<FlowCanvas>();
			canvas.Content = content;
			canvas.State = state;
			canvas.Zoomed = ShowZoom;
			if (Lanes.Count == 0)
			{
				TextMeshProUGUI none = Ui.Text(content, StudioText.Get("ability_flow.no_events"), 16f, false, "onBackgroundMuted");
				Ui.Size(none, LaneWidth);
			}
			foreach (FlowLane lane in Lanes.Where(l => l.Modifier == null))
			{
				Lane(content, lane);
			}
			When(content, JsonPath.Root, null);
			OrderedJson modifiers = session.Json[AdvancedFormat.ModifiersField];
			foreach (string id in (modifiers != null && modifiers.IsObject ? modifiers.Members : Array.Empty<KeyValuePair<string, OrderedJson>>()).Where(m => m.Value.IsObject).Select(m => m.Key))
			{
				foreach (FlowLane lane in Lanes.Where(l => l.Modifier == id))
				{
					Lane(content, lane);
				}
				When(content, JsonPath.Root.Key(AdvancedFormat.ModifiersField).Key(id), id);
			}
		}

		/// <summary>The "+ When…" of an owner (the ability, or one of its own modifiers) after its lanes: the events it can still have (the game's never-sent ones left out) in a menu, the one picked added as a lane of its own and shown; nothing when it has them all.</summary>
		private void When(Transform parent, JsonPath owner, string modifier)
		{
			OrderedJson at = owner.In(session.Json);
			IEnumerable<string> events = modifier == null ? session.Format.AbilityEvents.Where(e => !AdvancedFormat.AbilityNeverSent.ContainsKey(e)) : session.Format.ModifierEvents.Where(e => !AdvancedFormat.ModifierNeverSent.ContainsKey(e));
			List<string> missing = events.Where(e => at == null || at[e] == null && at[AdvancedFormat.Off + e] == null).ToList();
			if (missing.Count == 0)
			{
				return;
			}
			VerticalLayoutGroup column = Ui.Column(parent, 6f, null, "When " + (modifier ?? "ability"));
			LayoutElement size = Ui.Size(column, LaneWidth * 0.7f);
			size.minWidth = LaneWidth * 0.7f;
			Image face = Ui.Image(column.transform, Swatch, new Color(1f, 1f, 1f, 0.08f), "Add a lane");
			VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
			words.padding = Ui.Pad(14, 12, 10, 12);
			words.childControlWidth = true;
			words.childControlHeight = true;
			words.childForceExpandWidth = true;
			words.childForceExpandHeight = false;
			Line(face.transform, modifier == null ? StudioText.Get("ability_flow.when") : StudioText.Get("ability_flow.when_status", ("status", FlowWords.Status(modifier))), 16f, true, "onBackground");
			Line(face.transform, StudioText.Get("ability_flow.when_tip"), 13f, false, "onBackgroundMuted");
			RectTransform anchor = face.rectTransform;
			ThemedButton button = Button(face, () => AdvancedPickers.Events(layer, anchor, missing, modifier != null, name => AddLane(owner, name)));
			button.name = "When " + (modifier ?? "ability");
			Whens[owner.ToString()] = button;
			if (modifier == null)
			{
				UiAnchors.Register("ability.flow.when", anchor);
			}
		}

		/// <summary>Adds an event to an owner (the ability, or a modifier of its own) as a lane, shown after the view is laid out again.</summary>
		public void AddLane(JsonPath owner, string name)
		{
			state.Reveal = owner.Key(name).ToString();
			session.AddEvent(owner, name);
			StudioEvents.Raise("ability.flow_lane_added", ("event", name));
		}

		/// <summary>One lane: its hat (the event in words, when it runs, the modifier it is of, the blocks jumping to it, its fold), then its blocks in order (or, folded, how many it holds).</summary>
		private void Lane(Transform parent, FlowLane lane)
		{
			bool folded = state.Folded.Contains(lane.Key);
			VerticalLayoutGroup column = Ui.Column(parent, 6f, null, "Lane " + lane.Event);
			float width = LaneWidth + Indent * (folded ? 0 : FlowModel.DepthOf(lane));
			LayoutElement size = Ui.Size(column, width);
			size.minWidth = width;
			string color = lane.Modifier != null ? "slotStatus" : "accent";
			Image hat = Ui.Image(column.transform, Swatch, FlowWords.Face(lane.Off ? "muted" : color, 0.32f), "Hat " + lane.Event);
			VerticalLayoutGroup words = hat.gameObject.AddComponent<VerticalLayoutGroup>();
			words.padding = Ui.Pad(14, 40, 10, 10);
			words.spacing = 2f;
			words.childControlWidth = true;
			words.childControlHeight = true;
			words.childForceExpandWidth = true;
			words.childForceExpandHeight = false;
			Image stripe = Ui.Fill(hat.transform, lane.Off ? "muted" : color, 1f, "Stripe");
			Edge(stripe.rectTransform, true);
			if (lane.Modifier != null)
			{
				Line(hat.transform, StudioText.Get("ability_flow.hat.status", ("status", FlowWords.Status(lane.Modifier))), 13f, true, "slotStatus");
			}
			Line(hat.transform, lane.Title, 17f, true, "text");
			if (!string.IsNullOrEmpty(lane.Text))
			{
				Line(hat.transform, lane.Text, 13f, false, "text");
			}
			if (lane.Off)
			{
				Line(hat.transform, StudioText.Get("ability_flow.hat.off"), 13f, false, "text");
			}
			if (folded)
			{
				Line(hat.transform, StudioText.Plural("ability_flow.folded", FlowModel.All(lane.Blocks).Count()), 13f, true, "text");
			}
			foreach (FlowBlock from in lane.From)
			{
				string key = from.Key;
				Tag(hat.transform, StudioText.Get("ability_flow.hat.from", ("block", from.Title)), color, true, () => ShowBlock(key));
			}
			OutlineNode node = lane.Node;
			Button(hat, () => Mark(OutlineKind.Event, node.Path));
			Menu(hat.gameObject, () => LaneMenu(lane, hat.rectTransform));
			string laneKey = lane.Key;
			LaneFolds[lane.Key] = FoldButton(hat.transform, folded, () => ToggleFold(laneKey));
			Hats[lane.Key] = hat.rectTransform;
			hatFaces[lane.Node.Key] = hat;
			FlowStack stack = new FlowStack { List = lane.List, Area = (RectTransform)column.transform, Top = hat.rectTransform, Depth = 0, Folded = folded, Count = lane.Blocks.Count, Words = lane.Title };
			Stacks.Add(stack);
			if (folded)
			{
				return;
			}
			if (lane.Blocks.Count == 0)
			{
				Empty(column.transform, () => Mark(OutlineKind.Event, node.Path));
			}
			foreach (FlowBlock block in lane.Blocks)
			{
				stack.Blocks.Add(Block(column.transform, block));
			}
		}

		/// <summary>One block: its head (stripe, name, own line, value chips, jump tags, marks; dragged to move it, right-clicked for its menu), and for one holding lists each arm (its words when it has several, a spine on the left, its blocks: a stack of its own) and a foot closing the C; folded, a line saying how many blocks it holds; returns its root.</summary>
		private RectTransform Block(Transform parent, FlowBlock block)
		{
			string color = block.Off ? "muted" : FlowWords.ColorOf(block.Group);
			Color face = FlowWords.Face(color, block.Off ? 0.1f : 0.22f);
			Color arm = FlowWords.Face(color, 0.5f);
			bool folded = block.Arms.Count > 0 && state.Folded.Contains(block.Key);
			VerticalLayoutGroup root = Ui.Column(parent, 0f, null, "Block " + block.Title);
			Image head = Ui.Image(root.transform, Swatch, face, "Head");
			HorizontalLayoutGroup row = head.gameObject.AddComponent<HorizontalLayoutGroup>();
			row.padding = Ui.Pad(14, 8, 6, 8);
			row.spacing = 6f;
			row.childControlWidth = true;
			row.childControlHeight = true;
			row.childForceExpandWidth = false;
			row.childForceExpandHeight = false;
			row.childAlignment = TextAnchor.UpperLeft;
			Image stripe = Ui.Fill(head.transform, color, 1f, "Stripe");
			Edge(stripe.rectTransform, false);
			VerticalLayoutGroup words = Ui.Column(head.transform, 3f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			Line(words.transform, block.Title, 16f, true, "text");
			if (block.Off)
			{
				Line(words.transform, StudioText.Get("ability_advanced.tree.off"), 13f, false, "text");
			}
			if (!string.IsNullOrEmpty(block.Head))
			{
				Line(words.transform, block.Head, 14f, false, "text");
			}
			FlowBlockView view = new FlowBlockView { Block = block, Root = (RectTransform)root.transform, Head = head };
			if (block.Chips.Count > 0)
			{
				FlowLayout chips = SentenceView.Flow(words.transform, "Chips");
				chips.wordGap = 4f;
				chips.lineGap = 4f;
				foreach (FlowValue value in block.Chips)
				{
					view.Chips[value.Name] = ValueChip(chips.transform, value, block, color);
				}
			}
			if (folded)
			{
				Line(words.transform, StudioText.Plural("ability_flow.inside", block.Inside), 13f, true, "text");
			}
			foreach (FlowJump jump in block.Jumps)
			{
				string lane = jump.Lane;
				ThemedButton tag = Tag(words.transform, jump.Words, Lanes.FirstOrDefault(l => l.Key == lane)?.Modifier != null ? "slotStatus" : "accent", false, () => ShowLane(lane));
				Jumps[block.Key + ">" + lane] = tag;
			}
			VerticalLayoutGroup marks = Ui.Column(head.transform, 2f, null, "Marks");
			marks.childAlignment = TextAnchor.UpperCenter;
			marks.childForceExpandWidth = false;
			Ui.Size(marks, 22f).minWidth = 22f;
			if (block.Arms.Count > 0)
			{
				string key = block.Key;
				view.Fold = FoldButton(marks.transform, folded, () => ToggleFold(key), true);
			}
			List<AdvancedProblem> problems = session.At(block.Node.Path, true).Where(p => session.NodeFor(p.Path) == block.Node).ToList();
			if (problems.Count > 0)
			{
				bool error = problems.Any(p => p.Level == ProblemLevel.Error);
				TextMeshProUGUI problem = Ui.Text(marks.transform, StudioText.Get("ability_advanced.tree.problem_mark"), 16f, true, error ? "error" : "slotStatus", TextAlignmentOptions.Center);
				problem.name = "Problem";
				problem.enableWordWrapping = false;
				Ui.Tooltip(problem, AdvancedWords.Problem(problems[0]));
			}
			Image ran = Ui.Image(marks.transform, "icon_check", StudioTheme.Current.ColorOf("ok"), "Ran");
			Ui.Size(ran, 18f, 18f);
			ran.raycastTarget = false;
			ran.gameObject.SetActive(false);
			TextMeshProUGUI count = Ui.Text(marks.transform, "", 13f, true, "ok", TextAlignmentOptions.Center);
			count.name = "Times";
			count.enableWordWrapping = false;
			count.gameObject.SetActive(false);
			Outline running = head.gameObject.AddComponent<Outline>();
			running.effectColor = StudioTheme.Current.ColorOf("pulse");
			running.effectDistance = new Vector2(3f, -3f);
			running.enabled = false;
			Outline picked = head.gameObject.AddComponent<Outline>();
			picked.effectColor = StudioTheme.Current.ColorOf("accent");
			picked.effectDistance = new Vector2(2f, -2f);
			picked.enabled = false;
			CanvasGroup fade = head.gameObject.AddComponent<CanvasGroup>();
			OutlineNode node = block.Node;
			Button(head, () => Pick(OutlineKind.Action, node.Path));
			Menu(head.gameObject, () => BlockMenu(block, head.rectTransform));
			FlowDragSource drag = head.gameObject.AddComponent<FlowDragSource>();
			drag.Began = data => BeginDrag(FlowDragged.Of(block), data);
			drag.Moved = MoveDrag;
			drag.Ended = EndDrag;
			drag.Pans = canvas;
			view.Fade = fade;
			view.Ran = ran;
			view.Count = count;
			view.Running = running;
			view.Picked = picked;
			Blocks[block.Key] = view;
			if (block.Arms.Count == 0)
			{
				return view.Root;
			}
			if (!folded)
			{
				foreach (FlowArm held in block.Arms)
				{
					OutlineNode armNode = held.Node;
					if (held.Title != null)
					{
						Image bar = Ui.Image(root.transform, Swatch, face, "Arm " + held.Title);
						HorizontalLayoutGroup inside = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
						inside.padding = Ui.Pad(14, 8, 3, 5);
						inside.childControlWidth = true;
						inside.childControlHeight = true;
						inside.childForceExpandWidth = true;
						inside.childForceExpandHeight = false;
						Image barStripe = Ui.Fill(bar.transform, color, 1f, "Stripe");
						Edge(barStripe.rectTransform, false);
						Line(bar.transform, held.Title, 14f, true, "text");
						Button(bar, () => Mark(armNode.Kind, armNode.Path));
						FlowArm menuArm = held;
						Menu(bar.gameObject, () => ArmMenu(menuArm, bar.rectTransform));
						armFaces[armNode.Key] = bar;
					}
					HorizontalLayoutGroup armRow = Ui.Row(root.transform, 0f, null, "Arm");
					armRow.childAlignment = TextAnchor.UpperLeft;
					armRow.childForceExpandHeight = true;
					Image spine = Ui.Image(armRow.transform, Swatch, arm, "Spine");
					LayoutElement spineSize = Ui.Size(spine, Spine, -1f, 0f, 1f);
					spineSize.minWidth = Spine;
					spineSize.minHeight = 18f;
					spine.raycastTarget = false;
					VerticalLayoutGroup stack = Ui.Column(armRow.transform, 4f, Ui.Pad(6, 0, 4, 4), "Stack");
					Ui.Size(stack, flexibleWidth: 1f);
					FlowStack inner = new FlowStack { List = held.List, Area = (RectTransform)stack.transform, Top = (RectTransform)stack.transform, Depth = block.Depth + 1, Count = held.Blocks.Count, Words = held.Title ?? block.Title };
					Stacks.Add(inner);
					if (held.Blocks.Count == 0)
					{
						Empty(stack.transform, () => Mark(armNode.Kind, armNode.Path));
					}
					foreach (FlowBlock innerBlock in held.Blocks)
					{
						inner.Blocks.Add(Block(stack.transform, innerBlock));
					}
				}
			}
			Image foot = Ui.Image(root.transform, Swatch, arm, "Foot");
			Ui.Size(foot, -1f, 12f).minHeight = 12f;
			foot.raycastTarget = false;
			return view.Root;
		}

		/// <summary>A value chip on a block ("Damage: 4 (= 4 for Gerald)"), wrapping on the block, opening what changes it (FlowChips) when clicked; its tooltip says so.</summary>
		private ThemedButton ValueChip(Transform parent, FlowValue value, FlowBlock block, string color)
		{
			Image face = Ui.Image(parent, Swatch, FlowWords.Face(color, 0.5f), "Chip " + value.Name);
			VerticalLayoutGroup inside = face.gameObject.AddComponent<VerticalLayoutGroup>();
			inside.padding = Ui.Pad(8, 8, 2, 4);
			inside.childControlWidth = true;
			inside.childControlHeight = true;
			inside.childForceExpandWidth = true;
			inside.childForceExpandHeight = false;
			TextMeshProUGUI words = Line(face.transform, value.Words, 13f, false, "text");
			RectTransform anchor = face.rectTransform;
			string action = block.Node.Name;
			JsonPath path = block.Node.Path;
			ThemedButton button = Button(face, () => FlowChips.Open(session, layer, anchor, value, action, () => Pick(OutlineKind.Action, path)));
			Ui.Tooltip(face, StudioText.Get("ability_flow.chip.tip"));
			LayoutElement size = face.gameObject.AddComponent<LayoutElement>();
			size.preferredWidth = Mathf.Min(LaneWidth - 80f, words.GetPreferredValues(value.Words).x + 18f);
			return button;
		}

		/// <summary>A fold button (an arrow: down while open, right while folded), in a hat's top right corner (out of its layout) or in a block's marks.</summary>
		private ThemedButton FoldButton(Transform parent, bool folded, Action toggle, bool inLayout = false)
		{
			Image face = Ui.Image(parent, Swatch, new Color(1f, 1f, 1f, 0.12f), "Fold");
			RectTransform rect = face.rectTransform;
			if (inLayout)
			{
				Ui.Size(face, 22f, 22f).minWidth = 22f;
			}
			else
			{
				face.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
				rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
				rect.pivot = new Vector2(1f, 1f);
				rect.sizeDelta = new Vector2(26f, 26f);
				rect.anchoredPosition = new Vector2(-8f, -8f);
			}
			Image arrow = Ui.Image(face.transform, "arrow_right", StudioTheme.Current.ColorOf("text"), "Arrow");
			arrow.raycastTarget = false;
			Ui.Stretch(arrow.rectTransform, 5f, 5f, 5f, 5f);
			arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, folded ? 0f : -90f);
			ThemedButton button = Button(face, toggle);
			Ui.Tooltip(face, folded ? StudioText.Get("ability_flow.unfold_tip") : StudioText.Get("ability_flow.fold_tip"));
			return button;
		}

		/// <summary>Folds a lane or a C-shaped block (by key) or opens it again, the view laid out again.</summary>
		public void ToggleFold(string key)
		{
			if (!state.Folded.Remove(key))
			{
				state.Folded.Add(key);
			}
			state.Reveal = key;
			Relay(true);
		}

		/// <summary>The sprite blocks are drawn with: the theme's swatch (a white rounded face, tinted), else its card.</summary>
		public static string Swatch => StudioTheme.Current.HasSprite("swatch") ? "swatch" : "card";

		/// <summary>A stripe along a face's left edge (wider on a hat), out of its layout.</summary>
		private static void Edge(RectTransform stripe, bool wide)
		{
			stripe.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			stripe.anchorMin = new Vector2(0f, 0f);
			stripe.anchorMax = new Vector2(0f, 1f);
			stripe.pivot = new Vector2(0f, 0.5f);
			stripe.sizeDelta = new Vector2(wide ? 7f : 5f, -8f);
			stripe.anchoredPosition = new Vector2(3f, 0f);
			stripe.GetComponent<Image>().raycastTarget = false;
		}

		/// <summary>A line of words on a face, wrapping, never taking clicks.</summary>
		private static TextMeshProUGUI Line(Transform parent, string text, float size, bool heading, string color)
		{
			TextMeshProUGUI line = Ui.Text(parent, text ?? "", size, heading, color);
			line.richText = false;
			line.enableWordWrapping = true;
			line.raycastTarget = false;
			return line;
		}

		/// <summary>An empty list's row ("nothing yet: drag a block here"), picking its list when clicked.</summary>
		private void Empty(Transform parent, Action pick)
		{
			Image face = Ui.Image(parent, Swatch, new Color(1f, 1f, 1f, 0.06f), "Empty");
			HorizontalLayoutGroup inside = face.gameObject.AddComponent<HorizontalLayoutGroup>();
			inside.padding = Ui.Pad(12, 8, 4, 6);
			inside.childControlWidth = true;
			inside.childControlHeight = true;
			inside.childForceExpandWidth = true;
			inside.childForceExpandHeight = false;
			Line(face.transform, StudioText.Get("ability_flow.empty"), 13f, false, "onBackgroundMuted");
			Button(face, pick);
		}

		/// <summary>A jump's tag on a block (to a lane below: the arrow down) or on a hat (from a block: the arrow up), going there when clicked: its words in a column (so they wrap as a block's lines do), the arrow at its left out of the layout.</summary>
		private ThemedButton Tag(Transform parent, string words, string color, bool up, Action go)
		{
			Image face = Ui.Image(parent, Swatch, FlowWords.Face(color, 0.55f), "Jump");
			VerticalLayoutGroup inside = face.gameObject.AddComponent<VerticalLayoutGroup>();
			inside.padding = Ui.Pad(26, 10, 3, 4);
			inside.childControlWidth = true;
			inside.childControlHeight = true;
			inside.childForceExpandWidth = true;
			inside.childForceExpandHeight = false;
			Image arrow = Ui.Image(face.transform, "arrow_right", StudioTheme.Current.ColorOf("text"), "Arrow");
			arrow.raycastTarget = false;
			arrow.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			RectTransform place = arrow.rectTransform;
			place.anchorMin = place.anchorMax = new Vector2(0f, 0.5f);
			place.pivot = new Vector2(0.5f, 0.5f);
			place.sizeDelta = new Vector2(14f, 14f);
			place.anchoredPosition = new Vector2(14f, 0f);
			place.localEulerAngles = new Vector3(0f, 0f, up ? 90f : -90f);
			Line(face.transform, words, 13f, true, "text");
			return Button(face, go);
		}

		/// <summary>Makes a face a button (tinted on hover and press, the theme's click sound), calling click.</summary>
		private static ThemedButton Button(Image face, Action click)
		{
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			ColorBlock colors = button.colors;
			colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
			colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
			colors.fadeDuration = 0.05f;
			button.colors = colors;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				click?.Invoke();
			});
			return button;
		}

		/// <summary>Gives a piece a menu opened by a right click.</summary>
		private static void Menu(GameObject piece, Action open)
		{
			FlowRightClick right = piece.AddComponent<FlowRightClick>();
			right.Clicked = open;
		}

		/// <summary>A block's menu: Copy, Paste after, Duplicate, Switch off or on, Fold or Unfold (a C-shaped block), Delete.</summary>
		private void BlockMenu(FlowBlock block, RectTransform anchor)
		{
			JsonPath path = block.Node.Path;
			JsonPath item = block.Item;
			session.Pick(OutlineKind.Action, path);
			ShowPicked();
			List<(string, string, bool, Action)> rows = new List<(string, string, bool, Action)>
			{
				(StudioText.Get("ability_advanced.detail.copy"), null, false, () => session.Copy(path))
			};
			if (session.CanPaste)
			{
				rows.Add((StudioText.Get("ability_advanced.detail.paste_after"), null, false, () => Pasted(session.Paste(item.Parent, item.LastIndex + 1))));
			}
			rows.Add((StudioText.Get("ability_advanced.detail.duplicate"), null, false, () => session.Duplicate(path)));
			rows.Add((block.Off ? StudioText.Get("ability_advanced.detail.switch_on") : StudioText.Get("ability_advanced.detail.switch_off"), null, false, () => session.Switch(path, block.Off)));
			if (block.Arms.Count > 0)
			{
				string key = block.Key;
				rows.Add((state.Folded.Contains(key) ? StudioText.Get("ability_flow.menu.unfold") : StudioText.Get("ability_flow.menu.fold"), null, false, () => ToggleFold(key)));
			}
			rows.Add((StudioText.Get("ability_advanced.detail.delete"), null, false, () => Delete(path)));
			AdvancedPickers.Placed(Popover.Show(layer, anchor, block.Title, (pop, panel) => Popover.Choices(pop, panel, rows), 300f));
		}

		/// <summary>A lane's menu: Copy its blocks, Paste here, Fold or Unfold, Remove the lane (with its blocks).</summary>
		private void LaneMenu(FlowLane lane, RectTransform anchor)
		{
			JsonPath list = lane.List;
			session.Pick(OutlineKind.Event, list);
			ShowPicked();
			List<(string, string, bool, Action)> rows = new List<(string, string, bool, Action)>();
			if (lane.Blocks.Count > 0)
			{
				rows.Add((StudioText.Get("ability_flow.menu.copy_stack"), null, false, () => CopyStack(list)));
			}
			if (session.CanPaste)
			{
				rows.Add((StudioText.Get("ability_advanced.detail.paste_here"), null, false, () => Pasted(session.Paste(list, int.MaxValue))));
			}
			string key = lane.Key;
			rows.Add((state.Folded.Contains(key) ? StudioText.Get("ability_flow.menu.unfold") : StudioText.Get("ability_flow.menu.fold"), null, false, () => ToggleFold(key)));
			rows.Add((StudioText.Get("ability_flow.menu.remove_lane"), null, false, () => session.RemoveEvent(list)));
			AdvancedPickers.Placed(Popover.Show(layer, anchor, lane.Title, (pop, panel) => Popover.Choices(pop, panel, rows), 300f));
		}

		/// <summary>An arm's menu: Copy its blocks, Paste here.</summary>
		private void ArmMenu(FlowArm arm, RectTransform anchor)
		{
			JsonPath list = arm.List;
			session.Pick(arm.Node.Kind, arm.Node.Path);
			ShowPicked();
			List<(string, string, bool, Action)> rows = new List<(string, string, bool, Action)>();
			if (arm.Blocks.Count > 0)
			{
				rows.Add((StudioText.Get("ability_flow.menu.copy_stack"), null, false, () => CopyStack(list)));
			}
			if (session.CanPaste)
			{
				rows.Add((StudioText.Get("ability_advanced.detail.paste_here"), null, false, () => Pasted(session.Paste(list, int.MaxValue))));
			}
			if (rows.Count > 0)
			{
				AdvancedPickers.Placed(Popover.Show(layer, anchor, arm.Title, (pop, panel) => Popover.Choices(pop, panel, rows), 300f));
			}
		}

		/// <summary>Advanced's own panel of the part picked, beside the canvas (editing works there as in Advanced), with its Close; shown once a part is picked in the view.</summary>
		private void Panel(Transform parent)
		{
			Image back = Ui.Image(parent, "input", null, "Part");
			detailPanel = back.rectTransform;
			LayoutElement size = Ui.Size(back, PanelWidth, -1f, 0f, 1f);
			size.minWidth = PanelWidth;
			VerticalLayoutGroup column = back.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(8, 4, 6, 4);
			column.spacing = 2f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(back.transform, 6f, null, "Panel head");
			top.childAlignment = TextAnchor.MiddleRight;
			RectTransform room = Ui.Node("Room", top.transform);
			Ui.Size(room, flexibleWidth: 1f);
			ThemedButton close = AdvancedFields.Small(top.transform, StudioText.Get("ability_flow.panel.close"), ClosePanel, "text", 15f);
			close.name = "Close the panel";
			Ui.Tooltip(close, StudioText.Get("ability_flow.panel.close_tip"));
			detailHolder = Ui.Node("Detail", back.transform);
			Ui.Size(detailHolder, flexibleWidth: 1f, flexibleHeight: 1f);
			back.gameObject.SetActive(state.PanelOpen);
			Detail = null;
			if (state.PanelOpen)
			{
				FillPanel();
			}
		}

		private void FillPanel()
		{
			for (int i = detailHolder.childCount - 1; i >= 0; i--)
			{
				Gone(detailHolder.GetChild(i).gameObject);
			}
			shownPart = session.Selected;
			detailScroll = Ui.List(detailHolder, out RectTransform content, 10f);
			Ui.Stretch((RectTransform)detailScroll.transform);
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(4, 14, 2, 12);
			Detail = content;
			AdvancedDetail.Build(content, session, session.Picked, layer, Relay);
			string part = shownPart;
			ScrollPlace.Keep(detailScroll, session.DetailScroll, at =>
			{
				if (part == session.Selected)
				{
					session.DetailScroll = at;
				}
			});
		}

		/// <summary>Closes the part's panel, giving its room to the canvas (the palette opened again when it had folded for the panel).</summary>
		public void ClosePanel()
		{
			state.PanelOpen = false;
			if (detailPanel != null)
			{
				detailPanel.gameObject.SetActive(false);
				Detail = null;
				if (state.PaletteSqueezed)
				{
					Palette?.Squeeze(false);
				}
				Reflow();
			}
		}

		/// <summary>The least width of the canvas beside the open panel before the palette folds for it, in canvas units.</summary>
		public const float CanvasLeast = LaneWidth * 1.6f;

		/// <summary>Shows the part picked again (a pick changes no JSON, so the screen doesn't lay itself out): the panel opened and made again, the picked marks moved.</summary>
		public void Relay()
		{
			if (detailScroll != null && detailScroll.content != null && shownPart == session.Selected)
			{
				session.DetailScroll = detailScroll.content.anchoredPosition.y;
			}
			bool opening = !detailPanel.gameObject.activeSelf;
			state.PanelOpen = true;
			detailPanel.gameObject.SetActive(true);
			FillPanel();
			LayoutRebuilder.ForceRebuildLayoutImmediate(opening ? holder : detailPanel);
			if (opening)
			{
				if (Palette != null && !Palette.Folded && ((RectTransform)canvas.transform).rect.width < CanvasLeast)
				{
					Palette.Squeeze(true);
					LayoutRebuilder.ForceRebuildLayoutImmediate(holder);
				}
				canvas.Restore();
			}
			ShowPicked();
		}

		/// <summary>Picks a part (a block, a lane's event, an arm's list, the settings) and shows its panel.</summary>
		public void Pick(OutlineKind kind, JsonPath path)
		{
			session.Pick(kind, path);
			Relay();
		}

		/// <summary>Picks a lane's event or an arm's list (where a click's block goes, what Ctrl+C and Ctrl+V take): marked, its panel shown only when the panel is open already.</summary>
		public void Mark(OutlineKind kind, JsonPath path)
		{
			session.Pick(kind, path);
			if (PanelShown)
			{
				Relay();
				return;
			}
			ShowPicked();
		}

		/// <summary>Lays the view's body out again after a piece changed its size (the palette folded), the lanes kept where they were panned.</summary>
		public void Reflow()
		{
			LayoutRebuilder.ForceRebuildLayoutImmediate(holder);
			canvas?.Restore();
		}

		/// <summary>Picks a part of a problem's list: a block shown on the canvas too.</summary>
		private void ShowPart(OutlineNode node)
		{
			Pick(node.Kind, node.Path);
			if (node.Kind == OutlineKind.Action)
			{
				ShowBlock(node.Path.ToString());
			}
			else if (Hats.ContainsKey(node.Path.ToString()))
			{
				ShowLane(node.Path.ToString());
			}
		}

		/// <summary>Picks the block of a key (the action's path as text), as a click on it does; whether there is one.</summary>
		public bool Select(string key)
		{
			if (!Blocks.TryGetValue(key, out FlowBlockView view))
			{
				return false;
			}
			Pick(OutlineKind.Action, view.Block.Node.Path);
			return true;
		}

		/// <summary>Marks the part picked: its block's outline, its hat or arm tinted.</summary>
		private void ShowPicked()
		{
			foreach (FlowBlockView view in Blocks.Values)
			{
				view.Picked.enabled = view.Block.Node.Key == session.Selected && !view.Running.enabled;
			}
			foreach (KeyValuePair<string, Image> face in hatFaces.Concat(armFaces))
			{
				Outline mark = face.Value.GetComponent<Outline>();
				if (mark == null)
				{
					mark = face.Value.gameObject.AddComponent<Outline>();
					mark.effectColor = StudioTheme.Current.ColorOf("accent");
					mark.effectDistance = new Vector2(2f, -2f);
				}
				mark.enabled = face.Key == session.Selected;
			}
		}

		/// <summary>Pans the canvas to a lane's hat (opening it first when it is folded).</summary>
		public void ShowLane(string key)
		{
			if (state.Folded.Contains(key))
			{
				state.Folded.Remove(key);
				state.Reveal = key;
				Relay(true);
				return;
			}
			if (Hats.TryGetValue(key, out RectTransform hat))
			{
				canvas.Show(hat);
			}
		}

		/// <summary>Pans the canvas to a block.</summary>
		public void ShowBlock(string key)
		{
			if (Blocks.TryGetValue(key, out FlowBlockView view))
			{
				canvas.Show(view.Head.rectTransform, BlockRoom);
			}
		}

		/// <summary>Brings the lane or block the state asks for into sight (once, after a layout), if it is on the canvas.</summary>
		private void Reveal()
		{
			string key = state.Reveal;
			if (key == null || canvas == null)
			{
				return;
			}
			if (Hats.TryGetValue(key, out RectTransform hat))
			{
				state.Reveal = null;
				canvas.Show(hat);
			}
			else if (Blocks.TryGetValue(key, out FlowBlockView view))
			{
				state.Reveal = null;
				canvas.Show(view.Head.rectTransform, BlockRoom);
			}
		}

		/// <summary>Adds a block from the palette (an action's game name, or FlowPaletteView.CSharpKey) where a click puts it: after the block picked, last in the lane or arm picked, else last in the first lane (an ability with none gets "When it strikes" first).</summary>
		public void AddFromPalette(string action)
		{
			(JsonPath list, int index) = PlaceForNew();
			if (list == null)
			{
				session.AddEvent(JsonPath.Root, "OnAbilityAction");
				list = JsonPath.Root.Key("OnAbilityAction");
				index = 0;
			}
			Add(action, list, index);
		}

		/// <summary>Where a block added by a click goes: after the block picked, last in the lane or arm picked, else last in the first lane; null when there is no lane.</summary>
		public (JsonPath list, int index) PlaceForNew()
		{
			OutlineNode picked = session.Picked;
			if (picked.Kind == OutlineKind.Action && Blocks.ContainsKey(picked.Path.ToString()))
			{
				JsonPath item = AdvancedEdits.ItemOf(picked.Path);
				return (item.Parent, item.LastIndex + 1);
			}
			if ((picked.Kind == OutlineKind.Event || picked.Kind == OutlineKind.List || picked.Kind == OutlineKind.Handler) && picked.AddsTo != null && Stacks.Any(s => s.List.Equals(picked.AddsTo)))
			{
				return (picked.AddsTo, int.MaxValue);
			}
			FlowLane first = Lanes.FirstOrDefault(l => l.Modifier == null) ?? Lanes.FirstOrDefault();
			return first == null ? (null, 0) : (first.List, int.MaxValue);
		}

		/// <summary>Adds a block of an action (or asks a C# action's name first) into a list at a place, shown after the view is laid out again.</summary>
		private void Add(string action, JsonPath list, int index)
		{
			if (action == FlowPaletteView.CSharpKey)
			{
				CSharpActionDialog.Ask(layer, session, list, index);
				return;
			}
			OrderedJson at = list.In(session.Json);
			int place = Math.Max(0, Math.Min(index, at != null && at.IsArray ? at.Items.Count : 0));
			state.Reveal = list.Index(place).Key(action).ToString();
			session.AddAction(list, index, action);
			StudioEvents.Raise("ability.flow_added", ("action", action));
		}

		/// <summary>Deletes a block (its action, with the blocks inside it; Undo takes it back).</summary>
		public void Delete(JsonPath action)
		{
			session.Delete(action);
			StudioEvents.Raise("ability.flow_deleted");
		}

		/// <summary>Copies the blocks of a stack (a lane's or an arm's list) to the clipboard, to paste as they are; whether it held any.</summary>
		public bool CopyStack(JsonPath list)
		{
			OrderedJson items = list?.In(session.Json);
			if (items == null || !items.IsArray || items.Items.Count == 0)
			{
				return false;
			}
			AdvancedClipboard.Copy(items.Detached());
			return true;
		}

		/// <summary>Copies what is picked (Ctrl+C in the view): a block (with the blocks inside it), or a lane's or arm's whole stack; whether something was.</summary>
		public bool CopyPicked()
		{
			OutlineNode picked = session.Picked;
			if (picked.Kind == OutlineKind.Action)
			{
				session.Copy(picked.Path);
				return true;
			}
			return (picked.Kind == OutlineKind.Event || picked.Kind == OutlineKind.List || picked.Kind == OutlineKind.Handler) && CopyStack(picked.AddsTo);
		}

		/// <summary>Pastes the clipboard's blocks after the block picked, or last in the lane or arm picked (Ctrl+V in the view); whether it did.</summary>
		public bool PastePicked()
		{
			OutlineNode picked = session.Picked;
			if (picked.Kind == OutlineKind.Action)
			{
				JsonPath item = AdvancedEdits.ItemOf(picked.Path);
				return Pasted(session.Paste(item.Parent, item.LastIndex + 1));
			}
			return picked.AddsTo != null && picked.Kind != OutlineKind.Settings && Pasted(session.Paste(picked.AddsTo, int.MaxValue));
		}

		/// <summary>Deletes the block picked (the Delete key); whether one was.</summary>
		public bool DeletePicked()
		{
			OutlineNode picked = session.Picked;
			if (picked.Kind != OutlineKind.Action || !Blocks.ContainsKey(picked.Path.ToString()))
			{
				return false;
			}
			Delete(picked.Path);
			return true;
		}

		/// <summary>Raises a paste for the tutorials when one happened; whether it did.</summary>
		private static bool Pasted(bool done)
		{
			if (done)
			{
				StudioEvents.Raise("ability.flow_pasted");
			}
			return done;
		}

		private FlowDragged dragged;

		private RectTransform draggedRoot;

		private RectTransform dropMark;

		private RectTransform ghost;

		private TextMeshProUGUI ghostWords;

		private FlowDrop drop;

		/// <summary>What is dragged now, or null.</summary>
		public FlowDragged Dragged => dragged;

		/// <summary>Where the drag now would put it (null: nowhere), for tests and pictures.</summary>
		public FlowDrop Drop => drop;

		/// <summary>Starts dragging a block (from the palette or the canvas): the block dimmed, a ghost beside the pointer saying where it would go.</summary>
		public void BeginDrag(FlowDragged what, PointerEventData data)
		{
			EndDragMarks();
			dragged = what;
			if (!what.IsNew && Blocks.TryGetValue(what.Action.ToString(), out FlowBlockView view))
			{
				draggedRoot = view.Root;
				CanvasGroup dim = draggedRoot.GetComponent<CanvasGroup>();
				if (dim == null)
				{
					dim = draggedRoot.gameObject.AddComponent<CanvasGroup>();
				}
				dim.alpha = 0.45f;
			}
			if (layer != null)
			{
				Image face = Ui.Image(layer, "card", null, "Dragged");
				face.raycastTarget = false;
				ghost = face.rectTransform;
				ghost.anchorMin = ghost.anchorMax = new Vector2(0f, 0f);
				ghost.pivot = new Vector2(0f, 1f);
				HorizontalLayoutGroup inside = face.gameObject.AddComponent<HorizontalLayoutGroup>();
				inside.padding = Ui.Pad(10, 10, 5, 7);
				inside.childControlWidth = true;
				inside.childControlHeight = true;
				inside.childForceExpandHeight = false;
				ContentSizeFitter fit = face.gameObject.AddComponent<ContentSizeFitter>();
				fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
				fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
				ghostWords = Ui.Text(face.transform, what.Words, 15f, true, "slotAction");
				ghostWords.enableWordWrapping = false;
				ghostWords.richText = false;
				ghostWords.raycastTarget = false;
				ghost.SetAsLastSibling();
			}
			if (data != null)
			{
				MoveDrag(data, false);
			}
		}

		/// <summary>Follows the pointer while dragging: the ghost moved, the canvas panned near its edges, the drop worked out and marked.</summary>
		public void MoveDrag(PointerEventData data)
		{
			MoveDrag(data, true);
		}

		/// <summary>Follows the pointer (panning near the canvas's edges only once the drag is under way, not as it starts on a block near one).</summary>
		private void MoveDrag(PointerEventData data, bool pan)
		{
			if (dragged == null)
			{
				return;
			}
			Camera camera = data.pressEventCamera ?? data.enterEventCamera;
			if (ghost != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, data.position, camera, out Vector2 inLayer))
			{
				ghost.anchoredPosition = inLayer - layer.rect.min + new Vector2(18f, -14f);
			}
			if (pan)
			{
				PanNearEdge(data.position, camera);
			}
			drop = DropAt(data.position, camera);
			ShowDrop();
		}

		/// <summary>Puts what is dragged where it was let go (a new block added, a block moved or deleted), or nowhere.</summary>
		public void EndDrag(PointerEventData data)
		{
			if (dragged == null)
			{
				return;
			}
			if (data != null)
			{
				drop = DropAt(data.position, data.pressEventCamera ?? data.enterEventCamera);
			}
			FlowDragged what = dragged;
			FlowDrop target = drop;
			EndDragMarks();
			if (target != null && Apply(what, target))
			{
				StudioSound.Play("click");
			}
		}

		/// <summary>Puts a dragged block where a drop says: a new one added there (a C# one asks its name first), one of the canvas moved there (with what it carries inside) or deleted; whether something changed.</summary>
		public bool Apply(FlowDragged what, FlowDrop target)
		{
			if (what == null || target == null)
			{
				return false;
			}
			if (what.IsNew)
			{
				if (target.Deletes || target.List == null)
				{
					return false;
				}
				Add(what.NewAction, target.List, target.Index);
				return true;
			}
			if (target.Deletes)
			{
				Delete(what.Action);
				return true;
			}
			JsonPath item = AdvancedEdits.ItemOf(what.Action);
			OrderedJson list = target.List.In(session.Json);
			int count = list != null && list.IsArray ? list.Items.Count : 0;
			int after = target.List.Equals(item.Parent) && target.Index > item.LastIndex ? target.Index - 1 : Math.Min(target.Index, count);
			state.Reveal = target.List.Index(after).Key(what.Action.LastKey).ToString();
			bool moved = session.MoveTo(what.Action, target.List, target.Index);
			if (moved)
			{
				StudioEvents.Raise("ability.flow_moved");
			}
			return moved;
		}

		/// <summary>Where what is dragged would go with the pointer at a screen point: off the canvas, a block of the canvas is deleted (a new one goes nowhere); on it, into the deepest stack under the pointer (never one inside the block dragged), before the first block whose head's middle is below the pointer, or last; nowhere when it would stay where it is.</summary>
		public FlowDrop DropAt(Vector2 screenPoint, Camera camera)
		{
			if (dragged == null || canvas == null)
			{
				return null;
			}
			RectTransform window = (RectTransform)canvas.transform;
			if (!RectTransformUtility.RectangleContainsScreenPoint(window, screenPoint, camera))
			{
				return dragged.IsNew ? null : new FlowDrop { Deletes = true, Words = StudioText.Get("ability_flow.drag.delete") };
			}
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas.Content, screenPoint, camera, out Vector2 local))
			{
				return null;
			}
			return DropAtLocal(local);
		}

		/// <summary>Where what is dragged would go with the pointer at a point of the lanes (their local units), as DropAt works it out on the canvas.</summary>
		public FlowDrop DropAtLocal(Vector2 local)
		{
			JsonPath item = dragged.IsNew ? null : AdvancedEdits.ItemOf(dragged.Action);
			float contentBottom = canvas.Content.rect.yMin;
			FlowStack best = null;
			foreach (FlowStack stack in Stacks)
			{
				if (stack.Area == null || item != null && stack.List.Within(item))
				{
					continue;
				}
				Rect area = Bounds(stack.Area);
				float bottom = stack.Depth == 0 ? contentBottom - 40f : area.yMin - DropReach;
				if (local.x < area.xMin || local.x > area.xMax || local.y > area.yMax + DropReach || local.y < bottom)
				{
					continue;
				}
				if (best == null || stack.Depth > best.Depth)
				{
					best = stack;
				}
			}
			if (best == null)
			{
				return null;
			}
			int index = best.Folded ? best.Count : best.Blocks.Count(b => Middle(Head(b)) > local.y);
			if (item != null && best.List.Equals(item.Parent) && (index == item.LastIndex || index == item.LastIndex + 1))
			{
				return null;
			}
			Rect stackArea = Bounds(best.Area);
			float y;
			if (best.Folded || best.Blocks.Count == 0)
			{
				Rect top = Bounds(best.Top);
				y = best.Top == best.Area ? top.yMax - 4f : top.yMin - 3f;
			}
			else if (index < best.Blocks.Count)
			{
				y = Bounds(best.Blocks[index]).yMax + 3f;
			}
			else
			{
				y = Bounds(best.Blocks[best.Blocks.Count - 1]).yMin - 3f;
			}
			string words;
			if (best.Folded || best.Blocks.Count == 0 || index >= best.Blocks.Count)
			{
				words = best.Blocks.Count == 0 && !best.Folded ? StudioText.Get("ability_advanced.drag.into", ("part", best.Words)) : StudioText.Get("ability_advanced.drag.last_in", ("part", best.Words));
			}
			else
			{
				words = StudioText.Get("ability_advanced.drag.before", ("part", BlockTitle(best.Blocks[index])));
			}
			return new FlowDrop { List = best.List, Index = index, Mark = new Rect(stackArea.xMin, y, stackArea.width, 0f), Words = words };
		}

		/// <summary>A piece's rectangle in the lanes' local units.</summary>
		private Rect Bounds(RectTransform piece)
		{
			Vector3[] corners = new Vector3[4];
			piece.GetWorldCorners(corners);
			Vector2 min = canvas.Content.InverseTransformPoint(corners[0]);
			Vector2 max = canvas.Content.InverseTransformPoint(corners[2]);
			return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
		}

		/// <summary>A block root's head (its first child), which a drop's place is measured against.</summary>
		private static RectTransform Head(RectTransform root)
		{
			return root.childCount > 0 ? (RectTransform)root.GetChild(0) : root;
		}

		/// <summary>The middle height of a piece in the lanes' units.</summary>
		private float Middle(RectTransform piece)
		{
			Rect bounds = Bounds(piece);
			return (bounds.yMin + bounds.yMax) / 2f;
		}

		/// <summary>The title of the block a root is.</summary>
		private string BlockTitle(RectTransform root)
		{
			return Blocks.Values.FirstOrDefault(b => b.Root == root)?.Block.Title ?? "";
		}

		/// <summary>Pans the canvas a little while a drag is held near its edges.</summary>
		private void PanNearEdge(Vector2 point, Camera camera)
		{
			RectTransform window = (RectTransform)canvas.transform;
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(window, point, camera, out Vector2 local) || !window.rect.Contains(local))
			{
				return;
			}
			float step = 500f * Mathf.Min(Time.unscaledDeltaTime, 0.05f);
			Vector2 by = Vector2.zero;
			if (local.x < window.rect.xMin + PanEdge)
			{
				by.x = step;
			}
			else if (local.x > window.rect.xMax - PanEdge)
			{
				by.x = -step;
			}
			if (local.y > window.rect.yMax - PanEdge)
			{
				by.y = -step;
			}
			else if (local.y < window.rect.yMin + PanEdge)
			{
				by.y = step;
			}
			if (by != Vector2.zero)
			{
				canvas.Move(by);
			}
		}

		/// <summary>Shows the drop's mark (a line in the accent colour where it would go on the canvas) and its words on the ghost, the palette tinted when letting go deletes; or hides them.</summary>
		private void ShowDrop()
		{
			Palette?.ShowDelete(drop != null && drop.Deletes);
			if (canvas == null)
			{
				return;
			}
			bool marked = drop != null && !drop.Deletes && drop.List != null;
			if (marked && dropMark == null)
			{
				Image line = Ui.Fill(canvas.Content, "accent", 1f, "Drop mark");
				line.raycastTarget = false;
				dropMark = line.rectTransform;
				dropMark.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
				dropMark.anchorMin = dropMark.anchorMax = new Vector2(0f, 1f);
				dropMark.pivot = new Vector2(0f, 0.5f);
			}
			if (dropMark != null)
			{
				dropMark.gameObject.SetActive(marked);
				if (marked)
				{
					Rect content = canvas.Content.rect;
					dropMark.anchoredPosition = new Vector2(drop.Mark.xMin - content.xMin, drop.Mark.yMin - content.yMax);
					dropMark.sizeDelta = new Vector2(drop.Mark.width, 5f);
					dropMark.SetAsLastSibling();
				}
			}
			if (ghostWords != null)
			{
				string part = dragged.Inside > 0 ? StudioText.Plural("ability_flow.drag.inside", dragged.Inside, ("part", dragged.Words)) : dragged.Words;
				string where = drop != null ? drop.Words : StudioText.Get("ability_flow.drag.nowhere");
				ghostWords.text = StudioText.Get("ability_advanced.drag.ghost", ("part", part), ("where", where));
				ghostWords.color = StudioTheme.Current.ColorOf(drop == null ? "muted" : drop.Deletes ? "error" : "slotAction");
			}
		}

		/// <summary>Takes a drag's marks away (the dragged block shown again, the palette's tint hidden).</summary>
		private void EndDragMarks()
		{
			if (draggedRoot != null)
			{
				CanvasGroup dim = draggedRoot.GetComponent<CanvasGroup>();
				if (dim != null)
				{
					dim.alpha = 1f;
				}
			}
			if (ghost != null)
			{
				Gone(ghost.gameObject);
			}
			if (dropMark != null)
			{
				Gone(dropMark.gameObject);
			}
			Palette?.ShowDelete(false);
			ghost = null;
			ghostWords = null;
			dropMark = null;
			draggedRoot = null;
			dragged = null;
			drop = null;
		}

		/// <summary>Takes a piece out of the screen (at once outside Play mode).</summary>
		private static void Gone(GameObject made)
		{
			if (made == null)
			{
				return;
			}
			made.SetActive(false);
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(made);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(made);
			}
		}

		/// <summary>Casts on the stage and lights each block as it runs (the screen's own Play, traced while the flow view is shown).</summary>
		public void Play()
		{
			if (screen == null)
			{
				return;
			}
			state.StepAt = -1;
			state.HoldFrame = -1;
			screen.Play();
			Light();
		}

		/// <summary>Goes one block further in the cast, the stage moved on to that block's frame and held there, the block lit and panned to: the first Step (or one after the ability changed, or after Play) casts afresh, held at the first block; past the last it starts again; a block of the turns after the cast lets the stage play to its end.</summary>
		public void Step()
		{
			if (screen == null)
			{
				return;
			}
			int count = state.All.Count;
			if (!state.IsOf(session.Editor.Draft) || state.StepAt < 0 || state.StepAt + 1 >= count)
			{
				screen.Play(true);
			}
			else
			{
				state.StepAt++;
				state.HoldFrame = state.HoldFor(state.StepAt);
				screen.HoldAt(state.HoldFrame);
			}
			Light();
			if (state.StepAt >= 0)
			{
				ShowBlock(state.All[state.StepAt].Path);
			}
			StudioEvents.Raise("ability.flow_stepped");
		}

		private void Tick()
		{
			Light();
		}

		/// <summary>Shows what is lit now (FlowState.Lit): blocks that ran marked (how many times), those running outlined, those that never ran dimmed while a cast is shown; the line saying so.</summary>
		public void Light()
		{
			AbilityDraft draft = session.Editor?.Draft;
			FlowLit lit = state.Lit(screen?.Live, draft, Application.isPlaying ? Time.time : 0f);
			Lit = lit;
			string signature = lit.Signature;
			if (signature == litSignature)
			{
				return;
			}
			litSignature = signature;
			foreach (FlowBlockView view in Blocks.Values)
			{
				int times = lit.Ran.TryGetValue(view.Block.Key, out int ran) ? ran : 0;
				bool running = lit.Running.Contains(view.Block.Key);
				view.Fade.alpha = lit.Traced && times == 0 ? 0.45f : 1f;
				view.Ran.gameObject.SetActive(times > 0);
				view.Count.gameObject.SetActive(times > 1);
				view.Count.text = times > 1 ? StudioText.Get("ability_flow.block.times", ("count", times.ToString(CultureInfo.InvariantCulture))) : "";
				view.Running.enabled = running;
			}
			ShowPicked();
			if (said != null)
			{
				said.text = Words(lit);
			}
		}

		/// <summary>The line saying what is lit: how to light it, the step shown, how far the cast has played, or what ran.</summary>
		private string Words(FlowLit lit)
		{
			if (!lit.Traced)
			{
				return StudioText.Get("ability_flow.said.none");
			}
			List<FlowStep> all = state.All;
			if (all.Count == 0)
			{
				return StudioText.Get("ability_flow.said.nothing");
			}
			if (state.StepAt >= 0)
			{
				FlowStep step = all[Math.Min(state.StepAt, all.Count - 1)];
				string block = Blocks.TryGetValue(step.Path, out FlowBlockView view) ? view.Block.Title : step.Path;
				return step.After
					? StudioText.Get("ability_flow.said.step_after", ("step", (state.StepAt + 1).ToString(CultureInfo.InvariantCulture)), ("steps", all.Count.ToString(CultureInfo.InvariantCulture)), ("block", block))
					: StudioText.Get("ability_flow.said.step", ("step", (state.StepAt + 1).ToString(CultureInfo.InvariantCulture)), ("steps", all.Count.ToString(CultureInfo.InvariantCulture)), ("block", block), ("seconds", Seconds(step.Frame)));
			}
			if (lit.Playing)
			{
				return StudioText.Plural("ability_flow.said.playing", lit.Lit);
			}
			int lastFrame = state.Steps.Count > 0 ? state.Steps.Max(s => s.Frame) : 0;
			string done = lastFrame <= 0 ? StudioText.Plural("ability_flow.said.done_at_once", state.Steps.Count) : StudioText.Plural("ability_flow.said.done", state.Steps.Count, ("seconds", Seconds(lastFrame)));
			return state.After.Count > 0 ? StudioText.Plural("ability_flow.said.done_after", state.After.Count, ("done", done)) : done;
		}

		/// <summary>Game frames as seconds ("0.4").</summary>
		private static string Seconds(int frame)
		{
			return (Math.Max(0, frame) / StageCast.FramesPerSecond).ToString("0.0#", CultureInfo.InvariantCulture);
		}

		/// <summary>The zoom shown between its buttons ("100%").</summary>
		private void ShowZoom()
		{
			if (zoomWords != null)
			{
				zoomWords.text = StudioText.Get("ability_flow.zoom", ("percent", Mathf.RoundToInt(state.Zoom * 100f).ToString(CultureInfo.InvariantCulture)));
			}
		}
	}
}
