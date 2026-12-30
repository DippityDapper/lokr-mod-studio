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
	/// <summary>The kinds of block the flow view's palette groups its blocks by: hits and healing, statuses, moving, shots, flow (for each, if, several times, wait first), looks and sounds, summons, C# (Add a C# action… and the mods' own), and the rest.</summary>
	public enum PaletteKind
	{
		Hits,
		Statuses,
		Moving,
		Shots,
		Flow,
		Looks,
		Summons,
		CSharp,
		More
	}

	/// <summary>One group of the palette: its kind, its words and its actions in order.</summary>
	public sealed class PaletteGroup
	{
		/// <summary>Its kind.</summary>
		public PaletteKind Kind;

		/// <summary>Its heading.</summary>
		public string Title;

		/// <summary>Its actions, in the order shown.</summary>
		public List<ActionSpec> Actions = new List<ActionSpec>();
	}

	/// <summary>The flow view's palette of blocks: every action the ability's format knows (the game's, and the C# actions of the mods loaded with it) grouped by kind in plain words (Advanced's names), searched by plain name, game name or what it does; the flow group's for each, if, several times and wait first, C# with Add a C# action… first.</summary>
	public static class FlowPalette
	{
		/// <summary>The blocks shown first in the flow group, in this order.</summary>
		public static readonly IReadOnlyList<string> FlowFirst = new[] { "ActOnTargets", "Conditional", "Times", "Delay", "EachInList", "ActOnHexas" };

		/// <summary>The shots' actions.</summary>
		public static readonly IReadOnlyCollection<string> ShotActions = new HashSet<string> { "TrackingProjectile", "KeepProjectileGoing" };

		/// <summary>The summons' actions.</summary>
		public static readonly IReadOnlyCollection<string> SummonActions = new HashSet<string> { "SpawnUnit", "DestroyGO" };

		/// <summary>The kind a block is in.</summary>
		public static PaletteKind KindOf(ActionSpec spec)
		{
			if (ShotActions.Contains(spec.Name))
			{
				return PaletteKind.Shots;
			}
			if (SummonActions.Contains(spec.Name))
			{
				return PaletteKind.Summons;
			}
			switch (spec.Group)
			{
				case ActionGroup.Damage:
					return PaletteKind.Hits;
				case ActionGroup.Statuses:
					return PaletteKind.Statuses;
				case ActionGroup.Movement:
					return PaletteKind.Moving;
				case ActionGroup.Targets:
				case ActionGroup.Flow:
					return PaletteKind.Flow;
				case ActionGroup.Look:
					return PaletteKind.Looks;
				case ActionGroup.Mods:
					return PaletteKind.CSharp;
				default:
					return PaletteKind.More;
			}
		}

		/// <summary>A kind's heading in words.</summary>
		public static string Title(PaletteKind kind)
		{
			switch (kind)
			{
				case PaletteKind.Hits:
					return StudioText.Get("ability_flow.palette.group.hits");
				case PaletteKind.Statuses:
					return StudioText.Get("ability_flow.palette.group.statuses");
				case PaletteKind.Moving:
					return StudioText.Get("ability_flow.palette.group.moving");
				case PaletteKind.Shots:
					return StudioText.Get("ability_flow.palette.group.shots");
				case PaletteKind.Flow:
					return StudioText.Get("ability_flow.palette.group.flow");
				case PaletteKind.Looks:
					return StudioText.Get("ability_flow.palette.group.looks");
				case PaletteKind.Summons:
					return StudioText.Get("ability_flow.palette.group.summons");
				case PaletteKind.CSharp:
					return StudioText.Get("ability_flow.palette.group.csharp");
				default:
					return StudioText.Get("ability_flow.palette.group.more");
			}
		}

		/// <summary>The palette's groups for a search (empty: everything) of a format's actions (the content set in use's when null): each kind in order with its matching actions (the flow group's first ones first, the rest by plain name); the C# group is always there (it holds Add a C# action…), the others only with an action.</summary>
		public static List<PaletteGroup> Groups(string search, AdvancedFormat format = null)
		{
			format = format ?? AdvancedFormat.Current;
			string wanted = (search ?? "").Trim().ToLowerInvariant();
			List<PaletteGroup> groups = new List<PaletteGroup>();
			foreach (PaletteKind kind in Enum.GetValues(typeof(PaletteKind)))
			{
				List<ActionSpec> actions = format.Actions.Values.Where(a => KindOf(a) == kind && Matches(a, wanted)).ToList();
				actions = actions.OrderBy(a => kind == PaletteKind.Flow && FlowFirst.Contains(a.Name) ? FlowFirst.ToList().IndexOf(a.Name) : FlowFirst.Count).ThenBy(a => AdvancedWords.Action(a.Name), StringComparer.CurrentCulture).ToList();
				bool csharp = kind == PaletteKind.CSharp && (wanted.Length == 0 || StudioText.Get("csharp.add.row").ToLowerInvariant().Contains(wanted) || "c#".Contains(wanted));
				if (actions.Count > 0 || csharp)
				{
					groups.Add(new PaletteGroup { Kind = kind, Title = Title(kind), Actions = actions });
				}
			}
			return groups;
		}

		/// <summary>Whether an action matches a search (lower case; empty: all): its plain name, its game name or what it does.</summary>
		public static bool Matches(ActionSpec spec, string wanted)
		{
			return wanted.Length == 0 || spec.Name.ToLowerInvariant().Contains(wanted) || AdvancedWords.Action(spec.Name).ToLowerInvariant().Contains(wanted) || (AdvancedNames.ActionText(spec.Name) ?? "").ToLowerInvariant().Contains(wanted);
		}
	}

	/// <summary>The palette on the flow view's left (folded to a strip by its «, or by itself while the part's panel is open in a narrow window): a search, then each group of blocks under its heading (a click folds it), a short hint under them (how blocks go in, move and go), each block in its group's colour with its plain name; a block dragged onto the canvas goes where it is let go (FlowView's drop), a click adds it after the block picked (or last in the lane or arm picked, else the first lane); Add a C# action… asks its name first (CSharpActionDialog). While a block of the canvas is dragged over it, it says letting go deletes it. Folded to a narrow strip, it gives the canvas its room.</summary>
	public sealed class FlowPaletteView
	{
		/// <summary>The palette's width, in canvas units.</summary>
		public const float Width = 236f;

		/// <summary>Its width folded.</summary>
		public const float FoldedWidth = 44f;

		private readonly FlowView view;

		private readonly FlowState state;

		private RectTransform list;

		private ScrollRect scroll;

		private Image deleteTint;

		private TextMeshProUGUI deleteWords;

		/// <summary>Its whole area.</summary>
		public RectTransform Root { get; private set; }

		/// <summary>Its blocks by game name (C# for Add a C# action…), for tests and the hands.</summary>
		public Dictionary<string, RectTransform> Items { get; } = new Dictionary<string, RectTransform>(StringComparer.Ordinal);

		/// <summary>The search field.</summary>
		public TMP_InputField Search { get; private set; }

		/// <summary>The groups shown now, in order.</summary>
		public List<PaletteGroup> Shown { get; private set; } = new List<PaletteGroup>();

		/// <summary>The key of Add a C# action… among the items.</summary>
		public const string CSharpKey = "C#";

		private FlowPaletteView(FlowView view, FlowState state)
		{
			this.view = view;
			this.state = state;
		}

		/// <summary>Lays the palette out in a parent (the flow view's body) for a view, its search and folds kept in the view's state: open (its heading, search, groups and hint) or folded to a strip with its » (both made, one shown).</summary>
		public static FlowPaletteView Build(Transform parent, FlowView view, FlowState state)
		{
			FlowPaletteView palette = new FlowPaletteView(view, state);
			Image back = Ui.Image(parent, "input", null, "Palette");
			palette.Root = back.rectTransform;
			palette.size = Ui.Size(back, Width, -1f, 0f, 1f);
			UiAnchors.Register("ability.flow.palette", palette.Root);
			VerticalLayoutGroup column = back.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(8, 8, 8, 8);
			column.spacing = 6f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			ThemedButton open = AdvancedFields.Small(back.transform, StudioText.Get("ability_flow.palette.open"), () => palette.Fold(false), "slotNumber", 15f);
			open.name = "Show the blocks";
			Ui.Tooltip(open, StudioText.Get("ability_flow.palette.open_tip"));
			palette.strip = open.gameObject;
			HorizontalLayoutGroup head = Ui.Row(back.transform, 6f, null, "Palette head");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI title = Ui.Text(head.transform, StudioText.Get("ability_flow.palette.title"), 17f, true, "text");
			Ui.Size(title, flexibleWidth: 1f).minWidth = 0f;
			ThemedButton fold = AdvancedFields.Small(head.transform, StudioText.Get("ability_flow.palette.fold"), () => palette.Fold(true), "text", 15f);
			fold.name = "Hide the blocks";
			Ui.Tooltip(fold, StudioText.Get("ability_flow.palette.fold_tip"));
			palette.Search = AdvancedFields.Field(back.transform, state.PaletteSearch ?? "", StudioText.Get("ability_flow.palette.search"), null, text =>
			{
				state.PaletteSearch = text;
				palette.Fill();
			}, 15f);
			palette.Search.name = "Palette search";
			palette.scroll = Ui.List(back.transform, out palette.list, 3f);
			Ui.Size(palette.scroll, flexibleHeight: 1f).minHeight = 60f;
			TextMeshProUGUI hint = Ui.Text(back.transform, StudioText.Get("ability_flow.move_hint"), 12f, false, "muted");
			hint.name = "Palette hint";
			palette.opened = new[] { head.gameObject, palette.Search.gameObject, palette.scroll.gameObject, hint.gameObject };
			palette.Fill();
			palette.scroll.verticalNormalizedPosition = state.PaletteScroll;
			palette.scroll.onValueChanged.AddListener(at => state.PaletteScroll = at.y);
			palette.Tint(back.transform);
			palette.Show();
			return palette;
		}

		private LayoutElement size;

		private GameObject strip;

		private GameObject[] opened = new GameObject[0];

		/// <summary>Whether it shows folded now (folded by the modder, or squeezed while the part's panel is open in a narrow window).</summary>
		public bool Folded => state.PaletteFolded || state.PaletteSqueezed;

		/// <summary>Shows it open or folded, as the state says.</summary>
		private void Show()
		{
			bool folded = Folded;
			float width = folded ? FoldedWidth : Width;
			size.preferredWidth = width;
			size.minWidth = width;
			strip.SetActive(folded);
			foreach (GameObject piece in opened)
			{
				piece.SetActive(!folded);
			}
		}

		/// <summary>Folds the palette to a narrow strip or opens it again (by the modder: its « and »), the canvas given the room.</summary>
		public void Fold(bool folded)
		{
			state.PaletteFolded = folded;
			state.PaletteSqueezed = false;
			Show();
			view.Reflow();
		}

		/// <summary>Folds it while the part's panel is open in a window too narrow for both beside the canvas, or opens it again as the panel closes (unless the modder folded it).</summary>
		public void Squeeze(bool on)
		{
			state.PaletteSqueezed = on;
			Show();
		}

		/// <summary>The tint and words shown over it while a block of the canvas is dragged off (letting go deletes it), hidden until then.</summary>
		private void Tint(Transform back)
		{
			deleteTint = Ui.Fill(back, "error", 0.8f, "Delete tint");
			deleteTint.raycastTarget = false;
			deleteTint.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			Ui.Stretch(deleteTint.rectTransform);
			deleteWords = Ui.Text(deleteTint.transform, StudioText.Get("ability_flow.drag.delete_here"), 16f, true, "text", TextAlignmentOptions.Center);
			deleteWords.raycastTarget = false;
			Ui.Stretch(deleteWords.rectTransform, 8f, 8f, 8f, 8f);
			deleteTint.gameObject.SetActive(false);
		}

		/// <summary>Shows or hides the delete tint.</summary>
		public void ShowDelete(bool on)
		{
			if (deleteTint != null)
			{
				deleteTint.gameObject.SetActive(on);
				deleteTint.transform.SetAsLastSibling();
			}
		}

		/// <summary>Fills the list for the search typed.</summary>
		private void Fill()
		{
			if (list == null)
			{
				return;
			}
			for (int i = list.childCount - 1; i >= 0; i--)
			{
				GameObject child = list.GetChild(i).gameObject;
				child.SetActive(false);
				UnityEngine.Object.DestroyImmediate(child);
			}
			Items.Clear();
			Shown = FlowPalette.Groups(state.PaletteSearch, view.Format);
			bool searching = !string.IsNullOrWhiteSpace(state.PaletteSearch);
			foreach (PaletteGroup group in Shown)
			{
				bool folded = !searching && state.PaletteGroupsFolded.Contains(group.Kind);
				Heading(group, folded);
				if (folded)
				{
					continue;
				}
				if (group.Kind == PaletteKind.CSharp)
				{
					Item(FlowWords.PaletteColor(group.Kind), CSharpKey, StudioText.Get("csharp.add.row"), StudioText.Get("csharp.add.row_text"));
				}
				foreach (ActionSpec spec in group.Actions)
				{
					Item(FlowWords.ColorOf(spec.Group), spec.Name, AdvancedWords.Action(spec.Name), AdvancedNames.ActionText(spec.Name));
				}
			}
			if (Shown.Count == 0)
			{
				AdvancedFields.Note(list, StudioText.Get("ability_advanced.picker.none", ("search", state.PaletteSearch)), 14f);
			}
		}

		/// <summary>A group's heading: its words and a folding arrow, a click folds or opens it.</summary>
		private void Heading(PaletteGroup group, bool folded)
		{
			Image face = Ui.Image(list, FlowView.Swatch, new Color(1f, 1f, 1f, 0f), "Group " + group.Kind);
			HorizontalLayoutGroup row = face.gameObject.AddComponent<HorizontalLayoutGroup>();
			row.padding = Ui.Pad(2, 4, 6, 2);
			row.spacing = 4f;
			row.childControlWidth = true;
			row.childControlHeight = true;
			row.childForceExpandWidth = false;
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandHeight = false;
			Image arrow = Ui.Image(face.transform, "arrow_right", StudioTheme.Current.ColorOf("muted"), "Arrow");
			arrow.raycastTarget = false;
			Ui.Size(arrow, 12f, 12f).minWidth = 12f;
			arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, folded ? 0f : -90f);
			TextMeshProUGUI words = Ui.Text(face.transform, group.Title, 14f, true, FlowWords.PaletteColor(group.Kind));
			words.raycastTarget = false;
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			PaletteKind kind = group.Kind;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				if (!state.PaletteGroupsFolded.Remove(kind))
				{
					state.PaletteGroupsFolded.Add(kind);
				}
				Fill();
			});
		}

		/// <summary>A block of the palette: a face in its colour (its block's on the canvas) with its plain name, what it does as its tooltip; dragged, it goes where it is let go on the canvas; clicked, it is added at the place picked.</summary>
		private void Item(string color, string name, string words, string text)
		{
			Image face = Ui.Image(list, FlowView.Swatch, FlowWords.Face(color, 0.3f), "Palette " + name);
			HorizontalLayoutGroup row = face.gameObject.AddComponent<HorizontalLayoutGroup>();
			row.padding = Ui.Pad(12, 8, 5, 6);
			row.childControlWidth = true;
			row.childControlHeight = true;
			row.childForceExpandWidth = true;
			row.childForceExpandHeight = false;
			Image stripe = Ui.Fill(face.transform, color, 1f, "Stripe");
			stripe.raycastTarget = false;
			stripe.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
			stripe.rectTransform.anchorMin = new Vector2(0f, 0f);
			stripe.rectTransform.anchorMax = new Vector2(0f, 1f);
			stripe.rectTransform.pivot = new Vector2(0f, 0.5f);
			stripe.rectTransform.sizeDelta = new Vector2(5f, -6f);
			stripe.rectTransform.anchoredPosition = new Vector2(3f, 0f);
			TextMeshProUGUI label = Ui.Text(face.transform, words, 14f, name == FlowPaletteView.CSharpKey, "text");
			label.raycastTarget = false;
			label.richText = false;
			if (!string.IsNullOrEmpty(text))
			{
				Ui.Tooltip(face, text);
			}
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				view.AddFromPalette(name);
			});
			FlowDragSource drag = face.gameObject.AddComponent<FlowDragSource>();
			drag.Began = data => view.BeginDrag(FlowDragged.New(name, words), data);
			drag.Moved = view.MoveDrag;
			drag.Ended = view.EndDrag;
			Items[name] = face.rectTransform;
		}
	}
}
