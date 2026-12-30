using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The ability screen's advanced view (the kit's ability inspector and node tree, as one panel): a line saying what it is with Undo, then the ability's outline as a tree (its settings, values, events with their actions and the lists inside them, its modifiers with their events, its AI; each part folded or not, a mark where the game would find a problem, "+ Add an event" and "+ Add an action" at hand) beside the panel of the part picked (AdvancedDetail). Laid out again after every change.</summary>
	public sealed class AdvancedView
	{
		/// <summary>The tree's width, in canvas units.</summary>
		public const float TreeWidth = 320f;

		/// <summary>The least height of the tree and the part's panel (both scroll, so they give way before the heading's buttons do: B8-01, the heading on three lines in a long translation beside a docked card).</summary>
		public const float Least = 180f;

		/// <summary>How far each level of the tree is indented.</summary>
		public const float Indent = 12f;

		private readonly AdvancedSession session;

		private readonly RectTransform layer;

		private RectTransform holder;

		private ScrollRect treeScroll;

		private ScrollRect detailScroll;

		private RectTransform detailPanel;

		private ThemedButton problemsChip;

		private string shownPart;

		private readonly Func<IEnumerable<string>> gameErrors;

		private AdvancedView(AdvancedSession session, RectTransform layer, Func<IEnumerable<string>> gameErrors)
		{
			this.session = session;
			this.layer = layer;
			this.gameErrors = gameErrors;
		}

		/// <summary>Opens an ability of a mod on the ability screen in its advanced view (the shape of AbilityCopy.OpenAdvanced, "Copy a game ability"): the app, the mod's folder, the ability's id, the caster that tries it, and what to call with the saved id when done.</summary>
		public static void OpenAdvanced(StudioApp app, string modFolder, string abilityId, string casterUnitId, Action<string> onSaved)
		{
			AbilitySentenceScreen screen = new AbilitySentenceScreen(modFolder, abilityId, casterUnitId, onSaved) { StartsAdvanced = true };
			app.Show(screen);
		}

		/// <summary>The tree's rows on the screen now, by part key (for tests and pictures).</summary>
		public Dictionary<string, RectTransform> Rows { get; } = new Dictionary<string, RectTransform>();

		/// <summary>The part's panel's content (for tests and pictures).</summary>
		public RectTransform Detail { get; private set; }

		/// <summary>Lays the view out in a parent (the sentence card), its problems chip and Undo in a row at the end of header (under the card's title; Undo left to the screen with undoOutside, beside the views as the sentence view has it), its popovers opening in layer; gameErrors gives what the game's content layer said reading the ability (null: nothing).</summary>
		public static AdvancedView Build(Transform parent, AdvancedSession session, RectTransform layer, Func<IEnumerable<string>> gameErrors = null, Transform header = null, bool undoOutside = false)
		{
			AdvancedView view = new AdvancedView(session, layer, gameErrors);
			view.undoOutside = undoOutside;
			view.holder = (RectTransform)Ui.Column(parent, 8f, null, "Advanced view").transform;
			Ui.Size(view.holder, flexibleHeight: 1f).minHeight = Least;
			if (header != null)
			{
				view.tools = Ui.Row(header, 8f, null, "Advanced tools");
			}
			view.Lay();
			return view;
		}

		private HorizontalLayoutGroup tools;

		private bool undoOutside;

		/// <summary>Lays the view out again (a pick or a fold changes no JSON, so the screen doesn't).</summary>
		public void Relay()
		{
			KeepScroll();
			for (int i = holder.childCount - 1; i >= 0; i--)
			{
				GameObject child = holder.GetChild(i).gameObject;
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
			Lay();
			LayoutRebuilder.ForceRebuildLayoutImmediate(holder);
			Reveal();
		}

		/// <summary>Keeps how far the tree and the panel are scrolled in the session (canvas units from their tops), for the next layout; the panel's only while it still shows the part picked (another part picked opens at its top).</summary>
		public void KeepScroll()
		{
			if (treeScroll != null && treeScroll.content != null)
			{
				session.TreeScroll = treeScroll.content.anchoredPosition.y;
			}
			if (detailScroll != null && detailScroll.content != null && shownPart == session.Selected)
			{
				session.DetailScroll = detailScroll.content.anchoredPosition.y;
			}
		}

		private void Lay()
		{
			Rows.Clear();
			treeRows.Clear();
			EndDrag();
			Transform top = tools != null ? tools.transform : Ui.Row(holder, 10f, null, "Top").transform;
			for (int i = top.childCount - 1; i >= 0; i--)
			{
				GameObject old = top.GetChild(i).gameObject;
				old.SetActive(false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(old);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(old);
				}
			}
			ProblemsChip(top);
			if (!undoOutside)
			{
				ThemedButton undo = AdvancedFields.Small(top, StudioText.Get("ability_advanced.undo"), session.Undo, "text", 17f);
				undo.interactable = session.CanUndo;
				Ui.WhyDisabled(undo, () => StudioText.Sentence(StudioText.Get("ability_screen.why.no_undo")));
			}
			HorizontalLayoutGroup body = Ui.Row(holder, 12f, null, "Body");
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			Ui.Size(body, flexibleHeight: 1f).minHeight = Least;
			Image treeBack = Ui.Image(body.transform, "input", null, "Tree");
			Ui.Size(treeBack, TreeWidth, -1f, 0f, 1f).minWidth = TreeWidth;
			treeScroll = Ui.List(treeBack.transform, out RectTransform rows, 2f);
			Ui.Stretch((RectTransform)treeScroll.transform, 6f, 6f, 4f, 6f);
			Tree(rows);
			RectTransform panel = Ui.Node("Part", body.transform);
			Ui.Size(panel, flexibleWidth: 1f, flexibleHeight: 1f);
			detailPanel = panel;
			shownPart = session.Selected;
			detailScroll = Ui.List(panel, out RectTransform content, 10f);
			Ui.Stretch((RectTransform)detailScroll.transform);
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(4, 18, 2, 12);
			Detail = content;
			AdvancedDetail.Build(content, session, session.Picked, layer, Relay);
			string part = shownPart;
			ScrollPlace.Keep(treeScroll, session.TreeScroll, at => session.TreeScroll = at);
			ScrollPlace.Keep(detailScroll, session.DetailScroll, at =>
			{
				if (part == session.Selected)
				{
					session.DetailScroll = at;
				}
			});
			AdvancedReveal reveal = holder.GetComponent<AdvancedReveal>() ?? holder.gameObject.AddComponent<AdvancedReveal>();
			reveal.Act = Reveal;
			reveal.enabled = true;
		}

		/// <summary>Opens the list of problems, as a click on its chip does (nothing when there are none).</summary>
		public void OpenProblems()
		{
			if (problemsChip != null)
			{
				problemsChip.onClick.Invoke();
			}
		}

		/// <summary>Scrolls the tree just enough to show the part picked (picked from the problems' list, a modifier's giver or after a change).</summary>
		public void Reveal()
		{
			if (treeScroll == null || treeScroll.content == null || treeScroll.viewport == null || !Rows.TryGetValue(session.Selected, out RectTransform row) || row == null)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(treeScroll.content);
			RectTransform content = treeScroll.content;
			float spare = content.rect.height - treeScroll.viewport.rect.height;
			if (spare <= 1f)
			{
				return;
			}
			Vector3[] corners = new Vector3[4];
			row.GetWorldCorners(corners);
			float top = -content.InverseTransformPoint(corners[1]).y;
			float bottom = -content.InverseTransformPoint(corners[0]).y;
			float scrolled = content.anchoredPosition.y;
			if (top < scrolled)
			{
				scrolled = top - 8f;
			}
			else if (bottom > scrolled + treeScroll.viewport.rect.height)
			{
				scrolled = bottom - treeScroll.viewport.rect.height + 8f;
			}
			else
			{
				return;
			}
			scrolled = Mathf.Clamp(scrolled, 0f, spare);
			content.anchoredPosition = new Vector2(content.anchoredPosition.x, scrolled);
			session.TreeScroll = scrolled;
		}

		/// <summary>The chip saying how many problems the game would find (none: a check mark's words; both wrap in a heading narrowed by a long translation, B8-01), opening their list (AdvancedProblemsList): each in words with where it is, a click picking that part; and what the game's content layer said reading it.</summary>
		private void ProblemsChip(Transform parent)
		{
			problemsChip = AdvancedProblemsList.Chip(parent, session, layer, gameErrors, BesideTree, ProblemsWidth, node =>
			{
				session.Pick(node.Kind, node.Path);
				Relay();
			});
		}

		/// <summary>The problems' list as wide as the part's panel it covers (so it never sticks out past the ability's card), within reason.</summary>
		private float ProblemsWidth()
		{
			return detailPanel == null ? 560f : Mathf.Clamp(detailPanel.rect.width, 360f, 560f);
		}

		/// <summary>Where the problems' list opens: under the top of the part's panel, so it covers the panel and never the tree whose parts it names (a mark at the panel's top left, laid out with nothing).</summary>
		private RectTransform BesideTree()
		{
			if (detailPanel == null)
			{
				return null;
			}
			Transform found = detailPanel.Find("Problems anchor");
			if (found != null)
			{
				return (RectTransform)found;
			}
			RectTransform mark = Ui.Node("Problems anchor", detailPanel);
			mark.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			mark.anchorMin = new Vector2(0f, 1f);
			mark.anchorMax = new Vector2(0f, 1f);
			mark.pivot = new Vector2(0f, 0f);
			mark.sizeDelta = new Vector2(10f, 0f);
			mark.anchoredPosition = new Vector2(0f, 6f);
			return mark;
		}

		/// <summary>A row at the top of the tree saying how many parts are switched off (kept in the file, skipped by the game, as in some of the game's own abilities) and naming the first, picking it when clicked; nothing when none is.</summary>
		private void SwitchedOff(RectTransform rows)
		{
			List<OutlineNode> off = AbilityOutline.All(session.Outline).Where(n => n.Off).ToList();
			if (off.Count == 0)
			{
				return;
			}
			OutlineNode first = off[0];
			Image face = Ui.Image(rows, "input", new Color(1f, 1f, 1f, 0f), "Switched off");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			HorizontalLayoutGroup row = face.gameObject.AddComponent<HorizontalLayoutGroup>();
			row.padding = Ui.Pad(8, 8, 3, 5);
			row.childControlWidth = true;
			row.childControlHeight = true;
			row.childForceExpandWidth = true;
			TextMeshProUGUI said = Ui.Text(face.transform, StudioText.Plural("ability_advanced.problems.off", off.Count, ("part", AdvancedWords.Title(first))), 14f, false, "slotStatus");
			said.richText = false;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				session.Pick(first.Kind, first.Path);
				Relay();
			});
		}

		/// <summary>The tree's rows: each part (its children while unfolded), "+ Add an action" under the ability's events and modifiers' events, "+ Add an event" and "+ Add a modifier" where they belong, and "+ Add a named brain" last.</summary>
		private void Tree(RectTransform rows)
		{
			OrderedJson ability = session.Json;
			SwitchedOff(rows);
			foreach (OutlineNode node in session.Outline)
			{
				Node(rows, node, 0);
				if (node.Kind == OutlineKind.Values && !session.Folded.Contains(node.Key))
				{
					foreach ((JsonPath path, string name, string type, OrderedJson value) in AdvancedValues.All(ability))
					{
						Leaf(rows, "%" + name + " = " + AdvancedFields.TextOf(value), 1, node, session.At(path, true).ToList(), value != null && !value.IsNumber ? FormulaWords.Of(AdvancedFields.TextOf(value), session.StatNames) : null);
					}
				}
				OutlineNode next = session.Outline.SkipWhile(n => !ReferenceEquals(n, node)).Skip(1).FirstOrDefault();
				if ((node.Kind == OutlineKind.Event || node.Kind == OutlineKind.Values) && (next == null || next.Kind != OutlineKind.Event))
				{
					List<string> missing = session.Format.AbilityEvents.Where(e => ability[e] == null && !AdvancedFormat.AbilityNeverSent.ContainsKey(e)).ToList();
					if (missing.Count > 0)
					{
						AddRow(rows, StudioText.Get("ability_advanced.tree.add_event"), 0, anchor => AdvancedPickers.Events(layer, anchor, missing, false, name => session.AddEvent(JsonPath.Root, name)));
					}
				}
			}
			AddRow(rows, StudioText.Get("ability_advanced.tree.add_brain"), 0, anchor => session.AddBrain());
		}

		private void Node(RectTransform rows, OutlineNode node, int depth)
		{
			bool folded = session.Folded.Contains(node.Key);
			bool hasChildren = node.Children.Count > 0 || node.Kind == OutlineKind.Values && AdvancedValues.All(session.Json).Count > 0;
			List<AdvancedProblem> problems = session.At(node.Path, node.Kind != OutlineKind.Settings && node.Kind != OutlineKind.Values).ToList();
			if (node.Kind == OutlineKind.Settings)
			{
				problems = session.Problems.Where(p => p.Path.Depth == 1 && !AdvancedFormat.IsEventName(p.Path.LastKey ?? "")).ToList();
			}
			else if (node.Kind == OutlineKind.Values)
			{
				problems = session.At(node.Path, true).ToList();
			}
			bool picked = node.Key == session.Selected;
			Image face = Ui.Image(rows, "input", new Color(1f, 1f, 1f, 0f), "Row " + node.Key);
			if (picked)
			{
				Ui.Picked(face, true, 0.3f, "card" + Ui.PickedSuffix);
			}
			if (picked)
			{
				Image bar = Ui.Fill(face.transform, "accent", 1f, "Picked");
				bar.raycastTarget = false;
				bar.rectTransform.anchorMin = new Vector2(0f, 0f);
				bar.rectTransform.anchorMax = new Vector2(0f, 1f);
				bar.rectTransform.pivot = new Vector2(0f, 0.5f);
				bar.rectTransform.sizeDelta = new Vector2(5f, 0f);
				bar.rectTransform.anchoredPosition = Vector2.zero;
				bar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			}
			Rows[node.Key] = face.rectTransform;
			treeRows.Add(new TreeRow { Rect = face.rectTransform, Node = node, Depth = depth, Key = node.Key });
			if (node.Kind == OutlineKind.Action || node.Kind == OutlineKind.Modifier)
			{
				AdvancedDragRow drag = face.gameObject.AddComponent<AdvancedDragRow>();
				OutlineNode dragged = node;
				drag.Began = data => BeginDrag(dragged, face.rectTransform, data);
				drag.Moved = MoveDrag;
				drag.Ended = data => FinishDrag(data);
			}
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			HorizontalLayoutGroup row = face.gameObject.AddComponent<HorizontalLayoutGroup>();
			row.padding = Ui.Pad(6 + (int)(depth * Indent), 8, 4, 5);
			row.spacing = 6f;
			row.childControlWidth = true;
			row.childControlHeight = true;
			row.childForceExpandWidth = false;
			row.childForceExpandHeight = false;
			row.childAlignment = TextAnchor.UpperLeft;
			RectTransform arrowBox = Ui.Node("Fold", face.transform);
			Ui.Size(arrowBox, 18f, 22f);
			if (hasChildren)
			{
				Image arrow = Ui.Image(arrowBox, "arrow_right", StudioTheme.Current.ColorOf("muted"));
				Ui.Stretch(arrow.rectTransform, 3f, 5f, 3f, 3f);
				arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, folded ? 0f : -90f);
				Button fold = arrowBox.gameObject.AddComponent<Button>();
				Image catcher = arrowBox.gameObject.AddComponent<Image>();
				catcher.color = Color.clear;
				fold.targetGraphic = catcher;
				fold.transition = Selectable.Transition.None;
				string key = node.Key;
				fold.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					session.Fold(key, !folded);
					Relay();
				});
			}
			VerticalLayoutGroup words = Ui.Column(face.transform, 0f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f);
			string color = node.Off ? "muted" : node.Kind == OutlineKind.Action ? "slotAction" : node.Kind == OutlineKind.Modifier ? "slotStatus" : "text";
			TextMeshProUGUI title = Ui.Text(words.transform, AdvancedWords.Title(node), depth == 0 ? 17f : 16f, depth == 0 || node.Kind == OutlineKind.Action, color);
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			title.richText = false;
			string summary = node.Kind == OutlineKind.Action ? AdvancedWords.Summary(node.Path.In(session.Json), node.Spec) : null;
			if (node.Off)
			{
				summary = StudioText.Get("ability_advanced.tree.off");
			}
			else if ((node.Kind == OutlineKind.Event || node.Kind == OutlineKind.List || node.Kind == OutlineKind.Handler) && node.Children.Count == 0)
			{
				summary = StudioText.Get("ability_advanced.tree.empty");
			}
			if (!string.IsNullOrEmpty(summary))
			{
				TextMeshProUGUI small = Ui.Text(words.transform, summary, 13f, false, "muted");
				small.enableWordWrapping = false;
				small.overflowMode = TextOverflowModes.Ellipsis;
				small.richText = false;
			}
			if (problems.Count > 0)
			{
				bool error = problems.Any(p => p.Level == ProblemLevel.Error);
				bool here = node.Kind == OutlineKind.Settings || node.Kind == OutlineKind.Values || problems.Any(p => session.NodeFor(p.Path) == node);
				string markColor = error ? "error" : "slotStatus";
				if (here)
				{
					TextMeshProUGUI mark = Ui.Text(face.transform, StudioText.Get("ability_advanced.tree.problem_mark"), 18f, true, markColor, TextAlignmentOptions.Center);
					mark.enableWordWrapping = false;
					Ui.Size(mark, 16f, 22f, 0f);
				}
				else
				{
					RectTransform holder = Ui.Node("Problem inside", face.transform);
					Ui.Size(holder, 16f, 22f, 0f);
					Image dot = Ui.Fill(holder, markColor, 1f, "Dot");
					dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
					dot.rectTransform.sizeDelta = new Vector2(7f, 7f);
				}
			}
			OutlineKind kind = node.Kind;
			JsonPath path = node.Path;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				session.Pick(kind, path);
				Relay();
			});
			if (folded)
			{
				return;
			}
			foreach (OutlineNode child in node.Children)
			{
				Node(rows, child, depth + 1);
			}
			if (node.Kind == OutlineKind.Event && depth <= 2)
			{
				JsonPath list = node.Path;
				AddRow(rows, StudioText.Get("ability_advanced.tree.add_action"), depth + 1, anchor => AdvancedPickers.Actions(layer, anchor, name => session.AddAction(list, int.MaxValue, name), session.Format, () => CSharpActionDialog.Ask(layer, session, list, int.MaxValue)), list);
			}
			if (node.Kind == OutlineKind.Modifiers)
			{
				AddRow(rows, StudioText.Get("ability_advanced.tree.add_modifier"), depth + 1, anchor => session.AddModifier(), null, true);
			}
			if (node.Kind == OutlineKind.Modifier)
			{
				OrderedJson modifier = node.Path.In(session.Json);
				List<string> missing = session.Format.ModifierEvents.Where(e => modifier?[e] == null && !AdvancedFormat.ModifierNeverSent.ContainsKey(e)).ToList();
				JsonPath owner = node.Path;
				AddRow(rows, StudioText.Get("ability_advanced.tree.add_event"), depth + 1, anchor => AdvancedPickers.Events(layer, anchor, missing, true, name => session.AddEvent(owner, name)), null, false, owner);
			}
		}

		/// <summary>A row of the tree that isn't a part (a value under Values), marked when the game would find a problem in it, picking its owner when clicked.</summary>
		private void Leaf(RectTransform rows, string text, int depth, OutlineNode owner, List<AdvancedProblem> problems = null, string words = null)
		{
			Image face = Ui.Image(rows, "input", new Color(1f, 1f, 1f, 0f), "Leaf");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			HorizontalLayoutGroup row = face.gameObject.AddComponent<HorizontalLayoutGroup>();
			row.padding = Ui.Pad(30 + (int)(depth * Indent), 8, 2, 3);
			row.childControlWidth = true;
			row.childControlHeight = true;
			row.childForceExpandWidth = true;
			Transform lines = face.transform;
			if (words != null)
			{
				VerticalLayoutGroup column = Ui.Column(face.transform, 0f, null, "Lines");
				Ui.Size(column, flexibleWidth: 1f).minWidth = 0f;
				lines = column.transform;
			}
			TextMeshProUGUI said = Ui.Text(lines, text, 14f, false, "slotNumber");
			said.enableWordWrapping = false;
			said.overflowMode = TextOverflowModes.Ellipsis;
			said.richText = false;
			if (words != null)
			{
				TextMeshProUGUI meaning = Ui.Text(lines, words, 13f, false, "muted");
				meaning.enableWordWrapping = false;
				meaning.overflowMode = TextOverflowModes.Ellipsis;
				meaning.richText = false;
				meaning.gameObject.name = "In words";
			}
			if (problems != null && problems.Count > 0)
			{
				row.childForceExpandWidth = false;
				Ui.Size(lines == face.transform ? (Component)said : lines, flexibleWidth: 1f);
				TextMeshProUGUI mark = Ui.Text(face.transform, StudioText.Get("ability_advanced.tree.problem_mark"), 16f, true, problems.Any(p => p.Level == ProblemLevel.Error) ? "error" : "slotStatus", TextAlignmentOptions.Center);
				mark.enableWordWrapping = false;
				Ui.Size(mark, 16f, 20f, 0f);
			}
			OutlineKind kind = owner.Kind;
			JsonPath path = owner.Path;
			button.onClick.AddListener(() =>
			{
				session.Pick(kind, path);
				Relay();
			});
		}

		/// <summary>A row of the tree that adds something (an action, an event, a modifier), clicked is given the row to open its list under; list is the list of actions it adds to (a dragged action let go on it goes last there), modifiers whether it adds a modifier (a dragged modifier goes last), owner the part it adds to when that part's block ends with it (a modifier's events).</summary>
		private void AddRow(RectTransform rows, string text, int depth, Action<RectTransform> clicked, JsonPath list = null, bool modifiers = false, JsonPath owner = null)
		{
			Image face = Ui.Image(rows, "input", new Color(1f, 1f, 1f, 0f), "Add");
			if (list != null || modifiers || owner != null)
			{
				treeRows.Add(new TreeRow { Rect = face.rectTransform, Depth = depth, AddsTo = list, AddsModifier = modifiers, Owner = owner ?? list, Key = owner != null ? "Add:" + owner : AddKey(list, modifiers) });
			}
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			HorizontalLayoutGroup row = face.gameObject.AddComponent<HorizontalLayoutGroup>();
			row.padding = Ui.Pad(30 + (int)(depth * Indent), 8, 3, 4);
			row.childControlWidth = true;
			row.childControlHeight = true;
			row.childForceExpandWidth = true;
			TextMeshProUGUI said = Ui.Text(face.transform, text, 15f, true, "slotNumber");
			said.enableWordWrapping = false;
			RectTransform anchor = face.rectTransform;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				clicked(anchor);
			});
		}

		/// <summary>A row of the tree a drag can go over: its part (null for an add row), its depth, the list an add row adds to or whether it adds a modifier, the part an add row belongs to, and its key (the part's, or AddKey).</summary>
		private sealed class TreeRow
		{
			public RectTransform Rect;

			public OutlineNode Node;

			public int Depth;

			public JsonPath AddsTo;

			public bool AddsModifier;

			public JsonPath Owner;

			public string Key;
		}

		private readonly List<TreeRow> treeRows = new List<TreeRow>();

		/// <summary>The key of an add row in the tree (for tests: DropFor's over): "Add:" and the list it adds to, or "Add:Modifiers".</summary>
		public static string AddKey(JsonPath list, bool modifiers)
		{
			return "Add:" + (modifiers ? AdvancedFormat.ModifiersField : list?.ToString() ?? "");
		}

		private OutlineNode dragged;

		private RectTransform draggedRow;

		private RectTransform dropMark;

		private Image intoTint;

		private RectTransform ghost;

		private TextMeshProUGUI ghostWords;

		private TreeDrop drop;

		/// <summary>How near the tree's top or bottom edge, in canvas units, a held drag scrolls it.</summary>
		public const float ScrollEdge = 36f;

		/// <summary>The drop a drag is over now (null: nowhere), for tests and pictures.</summary>
		public TreeDrop Drop => drop;

		private void BeginDrag(OutlineNode node, RectTransform row, PointerEventData data)
		{
			EndDrag();
			dragged = node;
			draggedRow = row;
			CanvasGroup dim = row.gameObject.GetComponent<CanvasGroup>();
			if (dim == null)
			{
				dim = row.gameObject.AddComponent<CanvasGroup>();
			}
			dim.alpha = 0.45f;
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
				ContentSizeFitter fit = face.gameObject.AddComponent<ContentSizeFitter>();
				fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
				fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
				ghostWords = Ui.Text(face.transform, AdvancedWords.Title(node), 15f, true, node.Kind == OutlineKind.Modifier ? "slotStatus" : "slotAction");
				ghostWords.enableWordWrapping = false;
				ghostWords.richText = false;
				ghostWords.raycastTarget = false;
				ghost.SetAsLastSibling();
			}
			MoveDrag(data);
		}

		private void MoveDrag(PointerEventData data)
		{
			if (dragged == null || treeScroll == null || treeScroll.content == null)
			{
				return;
			}
			Camera camera = data.pressEventCamera;
			if (ghost != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, data.position, camera, out Vector2 inLayer))
			{
				ghost.anchoredPosition = inLayer - layer.rect.min + new Vector2(18f, -14f);
			}
			ScrollNearEdge(data.position, camera);
			drop = null;
			if (RectTransformUtility.ScreenPointToLocalPointInRectangle(treeScroll.content, data.position, camera, out Vector2 local) && Inside(data.position, camera))
			{
				(TreeRow row, float fraction) = RowAt(local.y);
				drop = row != null ? DropFor(dragged, row, fraction) : null;
			}
			ShowDrop();
		}

		/// <summary>Whether a screen point is over the tree's visible part.</summary>
		private bool Inside(Vector2 point, Camera camera)
		{
			return treeScroll.viewport != null && RectTransformUtility.RectangleContainsScreenPoint(treeScroll.viewport, point, camera);
		}

		/// <summary>Scrolls the tree a little while a drag is held near its top or bottom edge.</summary>
		private void ScrollNearEdge(Vector2 point, Camera camera)
		{
			RectTransform viewport = treeScroll.viewport;
			if (viewport == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, point, camera, out Vector2 local))
			{
				return;
			}
			float spare = treeScroll.content.rect.height - viewport.rect.height;
			if (spare <= 1f || local.x < viewport.rect.xMin || local.x > viewport.rect.xMax)
			{
				return;
			}
			float step = 600f * Time.unscaledDeltaTime / spare;
			if (local.y > viewport.rect.yMax - ScrollEdge && local.y < viewport.rect.yMax + ScrollEdge)
			{
				treeScroll.verticalNormalizedPosition = Mathf.Clamp01(treeScroll.verticalNormalizedPosition + step);
			}
			else if (local.y < viewport.rect.yMin + ScrollEdge && local.y > viewport.rect.yMin - ScrollEdge)
			{
				treeScroll.verticalNormalizedPosition = Mathf.Clamp01(treeScroll.verticalNormalizedPosition - step);
			}
		}

		/// <summary>The row of the tree at a height in its content (the nearest one when between two) and how far down it the height is (0 its top, 1 its bottom).</summary>
		private (TreeRow row, float fraction) RowAt(float y)
		{
			TreeRow best = null;
			float bestFraction = 0f;
			float bestDistance = float.MaxValue;
			foreach (TreeRow row in treeRows)
			{
				if (row.Rect == null)
				{
					continue;
				}
				(float top, float bottom) = Span(row.Rect);
				float distance = y > top ? y - top : y < bottom ? bottom - y : 0f;
				if (distance < bestDistance)
				{
					bestDistance = distance;
					best = row;
					bestFraction = top - bottom <= 0f ? 0.5f : Mathf.Clamp01((top - y) / (top - bottom));
				}
			}
			return bestDistance <= 12f ? (best, bestFraction) : (null, 0f);
		}

		/// <summary>A row's top and bottom in the tree's content (local y, up positive).</summary>
		private (float top, float bottom) Span(RectTransform row)
		{
			Vector3[] corners = new Vector3[4];
			row.GetWorldCorners(corners);
			RectTransform content = treeScroll.content;
			return (content.InverseTransformPoint(corners[1]).y, content.InverseTransformPoint(corners[0]).y);
		}

		/// <summary>Where a part dragged over a row of the tree (by key: the part's, or AddKey for an add row) at a height in it (0 its top, 1 its bottom) would go, or null; for tests, as a drag works it out.</summary>
		public TreeDrop DropFor(string draggedKey, string overKey, float fraction)
		{
			OutlineNode node = AbilityOutline.All(session.Outline).FirstOrDefault(n => n.Key == draggedKey);
			TreeRow row = treeRows.FirstOrDefault(r => r.Key == overKey);
			return node == null || row == null ? null : DropFor(node, row, fraction);
		}

		/// <summary>Moves a part (by key) where a drop says, as letting go of a drag does; whether it moved.</summary>
		public bool DropAt(string draggedKey, TreeDrop target)
		{
			OutlineNode node = AbilityOutline.All(session.Outline).FirstOrDefault(n => n.Key == draggedKey);
			return node != null && Apply(node, target);
		}

		/// <summary>Where a dragged part over a row at a height in it goes: a modifier before or after another modifier (or last, on "+ Add a modifier"); an action before or after another action (after its nested actions), into a list (an event's, a list's, an action's own: first, or last when it is folded; on an action holding one list, its middle puts it last in it), last in the list an add row adds to; nowhere inside itself, nor where it already is.</summary>
		private TreeDrop DropFor(OutlineNode node, TreeRow row, float fraction)
		{
			(float top, float bottom) = Span(row.Rect);
			if (node.Kind == OutlineKind.Modifier)
			{
				List<string> ids = (session.Json[AdvancedFormat.ModifiersField]?.Members ?? Array.Empty<KeyValuePair<string, OrderedJson>>()).Select(m => m.Key).ToList();
				int from = ids.IndexOf(node.Name);
				TreeDrop moved = null;
				if (row.AddsModifier)
				{
					moved = new TreeDrop { Modifier = true, Index = ids.Count, Y = top, Indent = Indent * row.Depth, Words = StudioText.Get("ability_advanced.drag.last") };
				}
				else if (row.Node != null && row.Node.Kind == OutlineKind.Modifier && row.Node.Name != node.Name)
				{
					int at = ids.IndexOf(row.Node.Name);
					bool before = fraction < 0.5f;
					moved = new TreeDrop { Modifier = true, Index = before ? at : at + 1, Y = before ? top : BlockBottom(row), Indent = Indent * row.Depth, Words = before ? StudioText.Get("ability_advanced.drag.before", ("part", AdvancedWords.Title(row.Node))) : StudioText.Get("ability_advanced.drag.after", ("part", AdvancedWords.Title(row.Node))) };
				}
				return moved == null || from < 0 || moved.Index == from || moved.Index == from + 1 ? null : moved;
			}
			if (node.Kind != OutlineKind.Action)
			{
				return null;
			}
			JsonPath item = AdvancedEdits.ItemOf(node.Path);
			TreeDrop made = null;
			if (row.AddsTo != null)
			{
				made = new TreeDrop { List = row.AddsTo, Index = Count(row.AddsTo), Y = top, Indent = Indent * row.Depth, Words = StudioText.Get("ability_advanced.drag.last_in", ("part", ListWords(row.AddsTo))) };
			}
			else if (row.Node != null && !row.Node.Path.Within(item))
			{
				OutlineNode over = row.Node;
				bool open = !session.Folded.Contains(over.Key) && over.Children.Count > 0;
				if (over.Kind == OutlineKind.Event || over.Kind == OutlineKind.List || over.Kind == OutlineKind.Handler)
				{
					made = new TreeDrop { List = over.AddsTo, Index = open ? 0 : Count(over.AddsTo), Y = bottom, Indent = Indent * (row.Depth + 1), Into = row.Rect, Words = StudioText.Get("ability_advanced.drag.into", ("part", AdvancedWords.Title(over))) };
				}
				else if (over.Kind == OutlineKind.Action)
				{
					JsonPath overItem = AdvancedEdits.ItemOf(over.Path);
					bool ownList = over.AddsTo != null && over.AddsTo.Parent.Equals(over.Path);
					if (fraction < (ownList ? 0.3f : 0.5f))
					{
						made = new TreeDrop { List = overItem.Parent, Index = overItem.LastIndex, Y = top, Indent = Indent * row.Depth, Words = StudioText.Get("ability_advanced.drag.before", ("part", AdvancedWords.Title(over))) };
					}
					else if (ownList && (fraction < 0.7f || open))
					{
						bool first = fraction >= 0.7f;
						made = new TreeDrop { List = over.AddsTo, Index = first ? 0 : Count(over.AddsTo), Y = first ? bottom : BlockBottom(row), Indent = Indent * (row.Depth + 1), Into = row.Rect, Words = first ? StudioText.Get("ability_advanced.drag.into", ("part", AdvancedWords.Title(over))) : StudioText.Get("ability_advanced.drag.last_in", ("part", AdvancedWords.Title(over))) };
					}
					else
					{
						made = new TreeDrop { List = overItem.Parent, Index = overItem.LastIndex + 1, Y = BlockBottom(row), Indent = Indent * row.Depth, Words = StudioText.Get("ability_advanced.drag.after", ("part", AdvancedWords.Title(over))) };
					}
				}
			}
			if (made == null || made.List == null || made.List.Within(item))
			{
				return null;
			}
			bool same = made.List.Equals(item.Parent);
			return same && (made.Index == item.LastIndex || made.Index == item.LastIndex + 1) ? null : made;
		}

		/// <summary>How many items the list at a path has.</summary>
		private int Count(JsonPath list)
		{
			OrderedJson at = list?.In(session.Json);
			return at != null && at.IsArray ? at.Items.Count : 0;
		}

		/// <summary>A list's words for the drop's line: its part's title (an event's, a list's, the action holding it).</summary>
		private string ListWords(JsonPath list)
		{
			OutlineNode node = AbilityOutline.All(session.Outline).FirstOrDefault(n => n.AddsTo != null && n.AddsTo.Equals(list));
			return node != null ? AdvancedWords.Title(node) : list.LastKey ?? "";
		}

		/// <summary>The bottom of a row's block in the tree's content: of its last row inside its part (its nested actions and lists, a modifier's events and its "+ Add an event", shown).</summary>
		private float BlockBottom(TreeRow row)
		{
			int at = treeRows.IndexOf(row);
			TreeRow last = row;
			for (int i = at + 1; at >= 0 && i < treeRows.Count; i++)
			{
				TreeRow next = treeRows[i];
				bool inside = next.Node != null ? next.Node.Path.Within(row.Node.Path) && !next.Node.Path.Equals(row.Node.Path) : next.Owner != null && next.Owner.Within(row.Node.Path);
				if (!inside)
				{
					break;
				}
				last = next;
			}
			return Span(last.Rect).bottom;
		}

		/// <summary>Shows the drop's mark (a line in the accent colour where it would go, at its indent; the row it goes into tinted) and its words beside the dragged part, or hides them.</summary>
		private void ShowDrop()
		{
			RectTransform content = treeScroll != null ? treeScroll.content : null;
			if (content == null)
			{
				return;
			}
			if (dropMark == null)
			{
				Image line = Ui.Fill(content, "accent", 1f, "Drop mark");
				line.raycastTarget = false;
				dropMark = line.rectTransform;
				dropMark.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
				dropMark.anchorMin = new Vector2(0f, 1f);
				dropMark.anchorMax = new Vector2(1f, 1f);
				dropMark.pivot = new Vector2(0.5f, 0.5f);
				Image end = Ui.Fill(dropMark, "accent", 1f, "End");
				end.raycastTarget = false;
				end.rectTransform.anchorMin = end.rectTransform.anchorMax = new Vector2(0f, 0.5f);
				end.rectTransform.sizeDelta = new Vector2(10f, 10f);
				end.rectTransform.anchoredPosition = new Vector2(0f, 0f);
			}
			Gone(intoTint);
			intoTint = null;
			dropMark.gameObject.SetActive(drop != null);
			if (drop != null)
			{
				float y = drop.Y - content.rect.yMax;
				dropMark.offsetMin = new Vector2(drop.Indent + 6f, y - 2f);
				dropMark.offsetMax = new Vector2(-6f, y + 2f);
				dropMark.SetAsLastSibling();
				if (drop.Into != null)
				{
					intoTint = Ui.Fill(drop.Into, "accent", 0.22f, "Drop into");
					intoTint.raycastTarget = false;
					intoTint.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
					Ui.Stretch(intoTint.rectTransform);
				}
			}
			if (ghostWords != null)
			{
				string title = AdvancedWords.Title(dragged);
				ghostWords.text = drop != null ? StudioText.Get("ability_advanced.drag.ghost", ("part", title), ("where", drop.Words)) : StudioText.Get("ability_advanced.drag.ghost", ("part", title), ("where", dragged.Kind == OutlineKind.Modifier ? StudioText.Get("ability_advanced.drag.nowhere_modifier") : StudioText.Get("ability_advanced.drag.nowhere")));
				ghostWords.color = StudioTheme.Current.ColorOf(drop != null ? (dragged.Kind == OutlineKind.Modifier ? "slotStatus" : "slotAction") : "muted");
			}
		}

		private void FinishDrag(PointerEventData data)
		{
			MoveDrag(data);
			OutlineNode node = dragged;
			TreeDrop target = drop;
			EndDrag();
			if (node != null && target != null && Apply(node, target))
			{
				StudioSound.Play("click");
			}
		}

		/// <summary>Moves a part where a drop says (the session lays the screen out again after it).</summary>
		private bool Apply(OutlineNode node, TreeDrop target)
		{
			if (target == null)
			{
				return false;
			}
			return target.Modifier ? session.MoveModifier(node.Name, target.Index) : session.MoveTo(node.Path, target.List, target.Index);
		}

		/// <summary>Takes a drag's marks away (the dragged row shown again).</summary>
		private void EndDrag()
		{
			CanvasGroup dim = draggedRow != null ? draggedRow.GetComponent<CanvasGroup>() : null;
			if (dim != null)
			{
				dim.alpha = 1f;
			}
			Gone(ghost);
			Gone(dropMark);
			Gone(intoTint);
			ghost = null;
			ghostWords = null;
			dropMark = null;
			intoTint = null;
			dragged = null;
			draggedRow = null;
			drop = null;
		}

		/// <summary>Takes a drag's mark out of the screen (at once outside Play mode).</summary>
		private static void Gone(Component made)
		{
			if (made == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(made.gameObject);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(made.gameObject);
			}
		}

		/// <summary>Copies the action picked to the clipboard (Ctrl+C in the view); whether one was picked.</summary>
		public bool CopyPicked()
		{
			OutlineNode picked = session.Picked;
			if (picked.Kind != OutlineKind.Action)
			{
				return false;
			}
			session.Copy(picked.Path);
			return true;
		}

		/// <summary>Pastes the clipboard's actions after the action picked, or last in the list or event picked (Ctrl+V in the view); whether it did.</summary>
		public bool PastePicked()
		{
			OutlineNode picked = session.Picked;
			if (picked.Kind == OutlineKind.Action)
			{
				JsonPath item = AdvancedEdits.ItemOf(picked.Path);
				return session.Paste(item.Parent, item.LastIndex + 1);
			}
			return picked.AddsTo != null && session.Paste(picked.AddsTo, int.MaxValue);
		}
	}
}
