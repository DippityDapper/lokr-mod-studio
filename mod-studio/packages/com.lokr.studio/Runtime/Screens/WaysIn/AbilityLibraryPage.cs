using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Art;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>"Copy a game ability" (design C), from the ability screen's New and a workbench card's Change: the library of the game's abilities and the mod's (AbilityLibrary), grouped by what each does and searchable, each with its icon and plain description; the one picked shown with what it does and how it looks, and played on a loop on a small stage (the caster and three of the game's orcs, AbilityLiveStage) with what it did; "Make a copy" makes a mod ability from it (AbilityCopy: written at once, named "&lt;name&gt; copy") and hands its id on, and from a card "Use it as it is" puts the ability itself in the slot.</summary>
	public sealed class AbilityLibraryPage : StudioPage
	{
		/// <summary>How far the page reaches past the page's usual margins on each side, in canvas units.</summary>
		public const float Wider = 110f;

		/// <summary>The list column's width.</summary>
		public const float ListWidth = 440f;

		/// <summary>The preview column's width.</summary>
		public const float PreviewWidth = 470f;

		/// <summary>The most lines the preview's title takes ("Preview:" and a two-word name beside Plays on a loop in the narrow column beside a docked card at 133%, A4-29).</summary>
		public const int PreviewTitleLines = 3;

		/// <summary>The least width the preview's title keeps beside "Plays on a loop", in canvas units: with less, the note goes under the title, which then has the card's width (in qps at 1080 beside the docked card the title was cut to "Preview: Abominab…").</summary>
		public const float PreviewTitleLeast = 220f;

		/// <summary>The group chips' text size, small enough that they take two lines in English.</summary>
		public const float ChipSize = 15f;

		private TMPro.TextMeshProUGUI listHelp;

		/// <summary>The smallest the group chips' words get when they would take more than GroupRows rows.</summary>
		public const float ChipLeast = 12f;

		/// <summary>The rows the group chips keep to while their words can get smaller.</summary>
		public const int GroupRows = 2;

		/// <summary>The gap between the group chips, across and down.</summary>
		public const float GroupGap = 4f;

		/// <summary>The most entries the list shows at once (type to narrow).</summary>
		public const int MostShown = 300;

		/// <summary>How long the preview waits after a cast before playing it again, in seconds.</summary>
		public const float LoopPause = 0.9f;

		private readonly string modRoot;

		private readonly string casterUnit;

		private readonly Action cancel;

		private readonly Action<string> use;

		private readonly Action<string> copied;

		private StudioApp app;

		private RectTransform root;

		private RectTransform listContent;

		private RectTransform details;

		private RectTransform previewFrame;

		private AspectRatioFitter previewFitter;

		private RectTransform readout;

		private RectTransform groups;

		private RawImage picture;

		private TextMeshProUGUI previewTitle;

		private List<LibraryEntry> entries;

		private LibraryEntry picked;

		private string pickedId;

		private string search = "";

		private LibraryGroup? group;

		private bool ownOnly;

		private AbilityLiveStage live;

		private AbilityCaster caster;

		private bool loading;

		private string problem;

		private CastRecord lastCast;

		private ScrollRect listScroll;

		private int scrollToPicked;

		private bool playing;

		private float nextPlay = -1f;

		private readonly Dictionary<LibraryEntry, string> descriptions = new Dictionary<LibraryEntry, string>();

		private readonly Dictionary<LibraryEntry, string> twins = new Dictionary<LibraryEntry, string>();

		private Dictionary<string, int> nameCounts;

		private readonly List<(Image back, LibraryEntry entry)> rows = new List<(Image back, LibraryEntry entry)>();

		private float searchDue = -1f;

		/// <summary>How long after the last letter typed in the search box the list is filtered, in seconds: each letter shows in the box at once, and a word typed quickly lists once rather than once a letter.</summary>
		public const float SearchPause = 0.25f;

		/// <summary>A list filled more slowly than this many milliseconds is logged (STUDIO_LIBRARY).</summary>
		public const double SlowFill = 150.0;

		/// <summary>The library for a mod's abilities, tried by a caster (a unit id; null or unknown: Gerald), the ability first shown (null: the first), cancel called by Back, use (null: not offered) with an ability to use as it is, copied with the copy's id once made.</summary>
		public AbilityLibraryPage(string modFolder, string casterUnitId, string showFirst, Action cancel, Action<string> use, Action<string> copied)
		{
			modRoot = modFolder;
			casterUnit = casterUnitId;
			pickedId = showFirst;
			this.cancel = cancel;
			this.use = use;
			this.copied = copied;
		}

		/// <summary>What the bar says: copying an ability, or (from a slot's Change, where the one picked can be used as it is) choosing one.</summary>
		public override string Title => use != null ? StudioText.Get("copy_ability.title_change") : StudioText.Get("copy_ability.title");

		/// <summary>A tutorial's card docks beside the library at once (A4-27: floating, it sat over the preview's "What it does on this board").</summary>
		public override bool DocksCard => true;

		/// <summary>The library's entries (null until read).</summary>
		public IReadOnlyList<LibraryEntry> Entries => entries;

		/// <summary>The entries the list shows now, after the search and the group chosen.</summary>
		public List<LibraryEntry> Listed
		{
			get
			{
				string typed = LibraryEntry.Squeezed(search);
				return (entries ?? new List<LibraryEntry>()).Where(e => (!ownOnly || e.Own) && (!group.HasValue || e.Group == group.Value) && (typed.Length == 0 || SearchText(e).Contains(typed))).ToList();
			}
		}

		/// <summary>What the search looks in for an entry (LibraryEntry.SearchText with its description here), made once each time the library is read, so each letter typed only compares.</summary>
		private string SearchText(LibraryEntry entry)
		{
			if (!searchTexts.TryGetValue(entry, out string text))
			{
				text = entry.SearchText(Description(entry));
				searchTexts[entry] = text;
			}
			return text;
		}

		private readonly Dictionary<LibraryEntry, string> searchTexts = new Dictionary<LibraryEntry, string>();

		/// <summary>The entry picked, or null.</summary>
		public LibraryEntry Picked => picked;

		/// <summary>The preview's stage (null until read, or outside Play mode its stage is).</summary>
		public AbilityLiveStage Live => live;

		/// <summary>The preview's last cast, or null.</summary>
		public CastRecord LastCast => lastCast;

		/// <summary>Lays the page out (while the library and the stage are read, a line saying so: on the next frame in Play mode, at once outside it).</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			root = Ui.Stretch(Ui.Node("Ability library", page), -Wider, 0f, -Wider, 0f);
			AbilityScreenDriver driver = root.gameObject.AddComponent<AbilityScreenDriver>();
			driver.Gone = Gone;
			driver.Ticked = Tick;
			if (entries == null)
			{
				if (Application.isPlaying)
				{
					VerticalLayoutGroup wait = Ui.Column(root, 12f);
					Ui.Stretch((RectTransform)wait.transform);
					Ui.Text(wait.transform, problem ?? StudioText.Get("copy_ability.loading"), 28f, true, problem != null ? "error" : "onBackground");
					if (problem != null)
					{
						Ui.Button(wait.transform, StudioText.Get("copy_ability.back"), Back, ButtonKind.Plain);
						return;
					}
					if (!loading)
					{
						loading = true;
						driver.StartCoroutine(LoadThenShow());
					}
					return;
				}
				Load();
			}
			Lay();
		}

		private IEnumerator LoadThenShow()
		{
			yield return null;
			try
			{
				Load();
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_LIBRARY the abilities couldn't be read: " + exception);
				problem = StudioText.Get("copy_ability.broken", ("why", exception.Message));
			}
			loading = false;
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>Reads the content (the mod's folder over the game's, with a workbench character's unsaved unit when the caster is its stand-in), the library and the caster (that character by its name), and sets the preview's little fight up (drawn on a stage in Play mode).</summary>
		public void Load()
		{
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
			WorkbenchSession character = AbilitySentenceScreen.CharacterOf(modRoot, casterUnit);
			live = AbilityLiveStage.Load(modRoot, null, character?.Edits());
			caster = live.CasterFor(casterUnit ?? AbilityCaster.Gerald);
			if (character != null && caster.UnitId == casterUnit)
			{
				caster.Name = WorkbenchPage.NameOf(character);
			}
			live.MakeBoard(caster);
			live.Show(caster);
			entries = AbilityLibrary.Of(live.Content, modRoot);
			descriptions.Clear();
			searchTexts.Clear();
			twins.Clear();
			nameCounts = entries.GroupBy(e => e.Name ?? "", StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
			picked = entries.FirstOrDefault(e => e.Id == pickedId) ?? entries.FirstOrDefault(e => !e.Own) ?? entries.FirstOrDefault();
			pickedId = picked?.Id;
			Debug.Log("STUDIO_LIBRARY ready in " + watch.Elapsed.TotalMilliseconds.ToString("F0") + " ms: " + entries.Count + " abilities, " + entries.Count(e => e.Advanced) + " beyond the sentence");
			Preview();
		}

		/// <summary>An entry's description with the caster's name and numbers (worked out once each time the library is read: the search and the list ask for it often).</summary>
		public string Description(LibraryEntry entry)
		{
			if (entry == null)
			{
				return "";
			}
			if (!descriptions.TryGetValue(entry, out string said))
			{
				said = AbilityLibrary.Description(entry, caster?.Name, caster?.Damage);
				descriptions[entry] = said;
			}
			return said;
		}

		/// <summary>The least width the details keep beside a docked tutorial card, in canvas units; narrower, the list and the preview give way.</summary>
		public const float DetailsLeast = 480f;

		/// <summary>The least width the list and the preview give way to beside a docked tutorial card, in canvas units.</summary>
		public const float SideLeast = 300f;

		private RectTransform libraryColumn;

		private RectTransform previewColumn;

		private float dockUnits;

		/// <summary>A tutorial's card docked beside the page (or no longer): the list and the preview narrower while the details would otherwise be squeezed (FitBesideCard); the page's area ends before the column as usual.</summary>
		public override bool Docked(float units, string pointed)
		{
			dockUnits = units;
			FitBesideCard();
			return false;
		}

		/// <summary>Gives the list and the preview their widths: as designed, or, beside a docked card that would leave the details narrower than DetailsLeast, alike narrower (down to SideLeast) so the details keep that.</summary>
		private void FitBesideCard()
		{
			if (libraryColumn == null || previewColumn == null || root == null)
			{
				return;
			}
			float list = ListWidth;
			float preview = PreviewWidth;
			if (dockUnits > 0f)
			{
				Canvas canvas = root.GetComponentInParent<Canvas>();
				Canvas top = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
				float window = top != null ? ((RectTransform)top.transform).rect.width : Ui.Reference.x;
				float width = window - StudioApp.PageMargin - Mathf.Max(StudioApp.PageMargin, dockUnits + Wider) + 2f * Wider;
				float lacking = DetailsLeast - (width - list - preview - 2f * 14f);
				if (lacking > 0f)
				{
					list = Mathf.Max(SideLeast, list - lacking / 2f);
					preview = Mathf.Max(SideLeast, preview - lacking / 2f);
				}
			}
			foreach ((RectTransform column, float wide) in new[] { (libraryColumn, list), (previewColumn, preview) })
			{
				LayoutElement size = column.GetComponent<LayoutElement>();
				if (size != null && !Mathf.Approximately(size.preferredWidth, wide))
				{
					size.preferredWidth = size.minWidth = wide;
					LayoutRebuilder.MarkLayoutForRebuild(root);
				}
			}
		}

		private void Lay()
		{
			HorizontalLayoutGroup body = Ui.Row(root, 14f);
			Ui.Stretch((RectTransform)body.transform);
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			VerticalLayoutGroup side = Ui.Column(body.transform, 8f, null, "Library");
			Ui.Size(side, ListWidth, flexibleWidth: 0f).minWidth = ListWidth;
			libraryColumn = (RectTransform)side.transform;
			UiAnchors.Register("page.back", Ui.Button(side.transform, StudioText.Get("copy_ability.back"), Back, ButtonKind.Plain));
			VerticalLayoutGroup card = Ui.Card(side.transform, Ui.Pad(14, 14, 12, 12), 8f);
			Ui.Size(card, flexibleHeight: 1f);
			Ui.Text(card.transform, StudioText.Get("copy_ability.list_title"), 22f, true, "text");
			listHelp = Ui.Text(card.transform, StudioText.Get("copy_ability.list_text"), 16f, false, "muted");
			TextLines.Cap(listHelp, 2);
			TMP_InputField field = Ui.TextField(card.transform, StudioText.Get("copy_ability.search"), search, text =>
			{
				search = text;
				if (!Application.isPlaying)
				{
					FillList();
					ToTop();
					return;
				}
				searchDue = Time.realtimeSinceStartup + SearchPause;
				StudioFrames.Wake();
			});
			field.name = "Search";
			UiAnchors.Register("library.search", field);
			Ui.Focus(field);
			Ui.Size(field, height: 48f, flexibleWidth: 1f);
			FlowLayout chips = SentenceView.Flow(card.transform, "Groups");
			chips.wordGap = GroupGap;
			chips.lineGap = GroupGap;
			groups = (RectTransform)chips.transform;
			FillGroups();
			ScrollRect list = UiAnchors.Register("library.list", Ui.List(card.transform, out listContent, 6f));
			Ui.Size(list, flexibleHeight: 1f);
			listScroll = list;
			FillList();
			VerticalLayoutGroup middle = Ui.Column(body.transform, 12f, null, "Details");
			Ui.Size(middle, flexibleWidth: 1f);
			details = (RectTransform)UiAnchors.Register("library.details", Ui.Card(middle.transform, Ui.Pad(22, 22, 16, 18), 8f)).transform;
			Ui.Size(details, flexibleHeight: 1f);
			FillDetails();
			VerticalLayoutGroup right = Ui.Column(body.transform, 12f, null, "Preview");
			Ui.Size(right, PreviewWidth, flexibleWidth: 0f).minWidth = PreviewWidth;
			previewColumn = (RectTransform)right.transform;
			FitBesideCard();
			VerticalLayoutGroup stageCard = UiAnchors.Register("library.preview", Ui.Card(right.transform, Ui.Pad(16, 16, 12, 14), 6f));
			SideOrUnder head = SideOrUnder.Make(stageCard.transform, 10f, 4f, "Preview head");
			head.leadWidth = PreviewTitleLeast;
			head.underRight = true;
			VerticalLayoutGroup words = Ui.Column(head.transform, 0f);
			Ui.Size(words, flexibleWidth: 1f);
			previewTitle = Ui.Text(words.transform, "", 20f, true, "text");
			TextLines.Name(previewTitle, PreviewTitleLines);
			Ui.Text(words.transform, StudioText.Get("copy_ability.preview_legend"), 16f, false, "muted");
			TextMeshProUGUI loop = Ui.Text(head.transform, StudioText.Get("copy_ability.loops"), 16f, true, "accent", TextAlignmentOptions.MidlineRight);
			loop.enableWordWrapping = false;
			Ui.Size(loop).minWidth = loop.preferredWidth;
			RectTransform frame = Ui.Node("Stage frame", stageCard.transform);
			LayoutElement frameSize = Ui.Size(frame, height: 300f, flexibleWidth: 1f);
			frameSize.minHeight = 300f;
			Image backdrop = frame.gameObject.AddComponent<Image>();
			backdrop.color = StudioStage.Background;
			frame.gameObject.AddComponent<RectMask2D>();
			picture = Ui.Node("Stage", frame).gameObject.AddComponent<RawImage>();
			picture.texture = live?.Stage != null ? live.Stage.Texture : null;
			picture.color = live?.Stage != null ? Color.white : StudioStage.Background;
			AspectRatioFitter fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
			fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
			fitter.aspectRatio = (float)AbilityLiveStage.Width / AbilityLiveStage.Height;
			previewFrame = frame;
			previewFitter = fitter;
			if (live?.Stage == null)
			{
				TextMeshProUGUI none = Ui.Text(frame, StudioText.Get("ability_screen.stage.none"), 18f, false, "onBackgroundMuted", TextAlignmentOptions.Center);
				Ui.Stretch(none.rectTransform, 20f, 20f, 20f, 20f);
			}
			Ui.Text(stageCard.transform, StudioText.Get("copy_ability.preview_caster", ("caster", caster?.Name ?? "")), 16f, false, "muted");
			readout = (RectTransform)Ui.Card(right.transform, Ui.Pad(16, 16, 12, 14), 4f, "input").transform;
			Ui.Size(readout, flexibleHeight: 1f);
			FillPreviewWords();
			popLayer = Ui.Stretch(Ui.Node("Popovers", root));
			scrollToPicked = 3;
		}

		/// <summary>Scrolls the list so the ability picked shows (near its top).</summary>
		private void ScrollToPicked()
		{
			if (listScroll == null || listContent == null || picked == null)
			{
				return;
			}
			BuildThrough(picked);
			LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
			Transform found = listContent.Find("Ability " + picked.Id);
			RectTransform row = found as RectTransform;
			float spare = listContent.rect.height - listScroll.viewport.rect.height;
			if (row == null || spare <= 0f)
			{
				return;
			}
			float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y);
			listScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((top - 30f) / spare);
		}

		/// <summary>The group chips: all, this mod's own (when it has any), and each group the library has; their words set a little smaller (down to ChipLeast) when that keeps them to GroupRows rows; when even the smallest takes more rows (a long translation), one chip naming the group shown instead, opening the groups as choices (GroupMenu), so the list keeps its room.</summary>
		private void FillGroups()
		{
			float room = ListWidth - 28f;
			HelpLines(2);
			for (float size = ChipSize; size >= ChipLeast; size -= 1f)
			{
				if (Rows(GroupChips(size), room, GroupGap) <= GroupRows)
				{
					return;
				}
			}
			GroupMenu();
		}

		/// <summary>Whether the groups show as one chip opening them as choices (their chips wouldn't keep to GroupRows rows).</summary>
		public bool GroupsAsMenu { get; private set; }

		/// <summary>The groups as one chip naming the group shown ("Show: All"), opening every group as a choice (the one shown marked).</summary>
		private void GroupMenu()
		{
			Clear(groups);
			GroupsAsMenu = true;
			string all = StudioText.Get("copy_ability.group.all");
			string own = StudioText.Get("copy_ability.group.own");
			string current = ownOnly ? own : group.HasValue ? WaysInWords.Group(group.Value) : all;
			ThemedButton chip = SentenceView.WrapChip(groups, StudioText.Get("copy_ability.group.showing", ("group", current)), "slotNumber", null, ChipSize + 2f, true);
			chip.name = "Groups";
			RectTransform anchor = (RectTransform)chip.transform;
			chip.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				groupMenu?.Close();
				List<(string label, string note, bool current, Action pick)> rows = new List<(string, string, bool, Action)> { (all, null, !group.HasValue && !ownOnly, () => UseGroup(null, false)) };
				if (entries.Any(e => e.Own))
				{
					rows.Add((own, null, ownOnly, () => UseGroup(null, true)));
				}
				foreach (LibraryGroup shown in entries.Select(e => e.Group).Distinct().OrderBy(g => g))
				{
					LibraryGroup chosen = shown;
					rows.Add((WaysInWords.Group(shown), null, group == shown && !ownOnly, () => UseGroup(chosen, false)));
				}
				groupMenu = Popover.Show(popLayer, anchor, StudioText.Get("copy_ability.group.pick"), (pop, panel) => Popover.Choices(pop, panel, rows, 520f), ListWidth - 28f);
			});
		}

		private RectTransform popLayer;

		private Popover groupMenu;

		/// <summary>Keeps the list's help text to some lines (one when the group chips take a row more, so the list keeps its room), its whole text on hover.</summary>
		private void HelpLines(int lines)
		{
			if (listHelp != null)
			{
				TextLines.Cap(listHelp, lines);
			}
		}

		/// <summary>Lays the group chips out at a size (the ones there taken away first); their widths.</summary>
		private List<float> GroupChips(float size)
		{
			Clear(groups);
			GroupsAsMenu = false;
			List<float> widths = new List<float> { Chip(StudioText.Get("copy_ability.group.all"), !group.HasValue && !ownOnly, () => UseGroup(null, false), size) };
			if (entries.Any(e => e.Own))
			{
				widths.Add(Chip(StudioText.Get("copy_ability.group.own"), ownOnly, () => UseGroup(null, true), size));
			}
			foreach (LibraryGroup shown in entries.Select(e => e.Group).Distinct().OrderBy(g => g))
			{
				LibraryGroup chosen = shown;
				widths.Add(Chip(WaysInWords.Group(shown), group == shown && !ownOnly, () => UseGroup(chosen, false), size));
			}
			return widths;
		}

		/// <summary>How many rows pieces of these widths take flowing in a width with a gap between them.</summary>
		public static int Rows(IEnumerable<float> widths, float room, float gap)
		{
			int rows = 0;
			float used = 0f;
			foreach (float width in widths)
			{
				if (rows == 0 || used + gap + width > room + 0.5f)
				{
					rows++;
					used = width;
				}
				else
				{
					used += gap + width;
				}
			}
			return rows;
		}

		private float Chip(string text, bool on, Action click, float size)
		{
			ThemedButton chip = SentenceView.Chip(groups, text, on ? "slotNumber" : "text", click, size);
			chip.name = "Group " + text;
			if (on)
			{
				WorkbenchPage.Face(chip, ButtonKind.Primary);
			}
			return chip.GetComponent<LayoutElement>().preferredWidth;
		}

		/// <summary>Lists only one group's abilities (null: all), or only the mod's own.</summary>
		public void UseGroup(LibraryGroup? shown, bool own)
		{
			group = shown;
			ownOnly = own;
			FillGroups();
			FillList();
			ToTop();
		}

		/// <summary>Shows the list from its top (a new filter or search lists other abilities, so the place scrolled to means nothing now).</summary>
		private void ToTop()
		{
			if (listScroll == null || listContent == null)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(listContent);
			listScroll.verticalNormalizedPosition = 1f;
			listScroll.velocity = Vector2.zero;
		}

		/// <summary>Searches the library by name, id and description (at once; typing in the search box lists a moment after the last letter, SearchPause).</summary>
		public void Search(string typed)
		{
			search = typed ?? "";
			searchDue = -1f;
			FillList();
			ToTop();
		}

		/// <summary>The list: the entries shown, under their group's heading (the mod's own first, under its own), each its icon, name and description; the one picked marked; in Play mode its first FirstRows rows at once and the rest a few a frame (BuildRows); a slow filling logged (STUDIO_LIBRARY).</summary>
		private void FillList()
		{
			if (listContent == null)
			{
				return;
			}
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
			ClearList();
			rows.Clear();
			unbuilt.Clear();
			double cleared = watch.Elapsed.TotalMilliseconds;
			List<LibraryEntry> shown = Listed;
			double listed = watch.Elapsed.TotalMilliseconds - cleared;
			listHeading = null;
			listCount = shown.Count;
			foreach (LibraryEntry entry in shown.Take(MostShown))
			{
				unbuilt.Enqueue(entry);
			}
			if (shown.Count == 0)
			{
				Ui.Text(listContent, StudioText.Get("copy_ability.none"), 18f, false, "muted");
			}
			BuildRows(Application.isPlaying ? FirstRows : int.MaxValue, Application.isPlaying ? FillBudget - watch.Elapsed.TotalMilliseconds : double.MaxValue);
			if (watch.Elapsed.TotalMilliseconds > SlowFill)
			{
				Debug.Log("STUDIO_LIBRARY list of " + Math.Min(shown.Count, MostShown) + " filled in " + watch.Elapsed.TotalMilliseconds.ToString("F0") + " ms (old rows taken down in " + cleared.ToString("F0") + " ms, searched in " + listed.ToString("F0") + " ms, " + unbuilt.Count + " rows left for the next frames)");
			}
		}

		/// <summary>The time the frame a list is filled in spends on building its first rows, in milliseconds (at least one row is built): the rest come in the next frames, so a letter typed meanwhile shows at once whatever the list does (A8-06).</summary>
		public const double FillBudget = 25.0;

		/// <summary>The time each later frame spends on the list's rows still to build, in milliseconds (at least one row a frame).</summary>
		public const double FrameBudget = 10.0;

		/// <summary>Takes the list's rows down: in Play mode all at once, its content put out of sight whole and a fresh one of the same make put in its place (one by one, a list of many rows held the frame for 100–240 ms under load, a letter typed meanwhile waiting for it: A8-06); in edit mode one by one.</summary>
		private void ClearList()
		{
			if (!Application.isPlaying || listScroll == null || listContent == null || listContent.childCount == 0)
			{
				Clear(listContent);
				return;
			}
			RectTransform old = listContent;
			RectTransform fresh = Ui.Node(old.name, old.parent);
			fresh.SetSiblingIndex(old.GetSiblingIndex());
			fresh.anchorMin = old.anchorMin;
			fresh.anchorMax = old.anchorMax;
			fresh.pivot = old.pivot;
			fresh.sizeDelta = new Vector2(old.sizeDelta.x, 0f);
			fresh.anchoredPosition = Vector2.zero;
			VerticalLayoutGroup was = old.GetComponent<VerticalLayoutGroup>();
			VerticalLayoutGroup column = fresh.gameObject.AddComponent<VerticalLayoutGroup>();
			column.spacing = was.spacing;
			column.padding = new RectOffset(was.padding.left, was.padding.right, was.padding.top, was.padding.bottom);
			column.childAlignment = was.childAlignment;
			column.childControlWidth = was.childControlWidth;
			column.childControlHeight = was.childControlHeight;
			column.childForceExpandWidth = was.childForceExpandWidth;
			column.childForceExpandHeight = was.childForceExpandHeight;
			ContentSizeFitter fit = fresh.gameObject.AddComponent<ContentSizeFitter>();
			ContentSizeFitter fitWas = old.GetComponent<ContentSizeFitter>();
			fit.horizontalFit = fitWas != null ? fitWas.horizontalFit : ContentSizeFitter.FitMode.Unconstrained;
			fit.verticalFit = fitWas != null ? fitWas.verticalFit : ContentSizeFitter.FitMode.PreferredSize;
			listScroll.content = fresh;
			listContent = fresh;
			old.gameObject.SetActive(false);
			UnityEngine.Object.Destroy(old.gameObject);
		}

		/// <summary>The rows the list builds at once when it is filled in Play mode (more than its viewport shows); the rest come RowsPerFrame a frame (BuildRows), so typing in the search box or picking a group never holds the program for the whole list.</summary>
		public const int FirstRows = 24;

		/// <summary>The rows the list builds each frame after its first ones, until it is whole.</summary>
		public const int RowsPerFrame = 12;

		private readonly Queue<LibraryEntry> unbuilt = new Queue<LibraryEntry>();

		private string listHeading;

		private int listCount;

		/// <summary>Builds up to count of the list's rows not built yet (each under its group's heading; at least one, then no more once budget milliseconds are spent), then, once the list is whole, the line saying how many more a search would show.</summary>
		private void BuildRows(int count, double budget = double.MaxValue)
		{
			if (listContent == null)
			{
				unbuilt.Clear();
				return;
			}
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
			for (int i = 0; i < count && unbuilt.Count > 0 && (i == 0 || watch.Elapsed.TotalMilliseconds < budget); i++)
			{
				LibraryEntry entry = unbuilt.Dequeue();
				string under = entry.Own ? StudioText.Get("copy_ability.group.own") : WaysInWords.Group(entry.Group);
				if (under != listHeading)
				{
					listHeading = under;
					TextMeshProUGUI title = Ui.Text(listContent, under, 17f, true, "muted");
					title.enableWordWrapping = false;
				}
				Row(entry);
				if (unbuilt.Count == 0 && listCount > MostShown)
				{
					Ui.Text(listContent, StudioText.Get("copy_ability.more", ("shown", MostShown), ("count", listCount)), 16f, false, "muted");
				}
			}
		}

		/// <summary>Builds the list's rows up to the one of an entry, when it is still to come.</summary>
		private void BuildThrough(LibraryEntry entry)
		{
			if (entry != null && unbuilt.Contains(entry))
			{
				while (unbuilt.Count > 0 && rows.All(r => r.entry != entry))
				{
					BuildRows(1);
				}
			}
		}

		private void Row(LibraryEntry entry)
		{
			bool on = picked != null && picked.Id == entry.Id && picked.Own == entry.Own;
			VerticalLayoutGroup card = Ui.Card(listContent, Ui.Pad(10, 10, 7, 9), 2f);
			card.gameObject.name = "Ability " + entry.Id;
			Image back = card.GetComponent<Image>();
			Ui.Picked(back, on);
			rows.Add((back, entry));
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = back;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				Pick(entry);
			});
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
			row.childAlignment = TextAnchor.UpperLeft;
			Sprite icon = entry.Own ? WorkbenchIcons.Ability(entry.Icon, modRoot) : WorkbenchIcons.Ability(entry.Icon);
			if (icon != null)
			{
				Image shown = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
				shown.transform.SetParent(row.transform, false);
				shown.sprite = icon;
				shown.preserveAspect = true;
				shown.raycastTarget = false;
				Ui.Size(shown, 34f, 34f).minWidth = 34f;
			}
			VerticalLayoutGroup words = Ui.Column(row.transform, 0f);
			Ui.Size(words, flexibleWidth: 1f);
			TextMeshProUGUI name = Ui.Text(words.transform, entry.Name, 18f, true, "text");
			name.enableWordWrapping = false;
			name.overflowMode = TextOverflowModes.Ellipsis;
			bool twin = nameCounts != null ? nameCounts.TryGetValue(entry.Name ?? "", out int named) && named > 1 : entries.Count(e => e.Name == entry.Name) > 1;
			if (entry.Advanced || twin)
			{
				string tag = entry.Advanced && twin ? StudioText.Get("copy_ability.tag_both", ("used", Twin(entry))) : entry.Advanced ? StudioText.Get("copy_ability.advanced_tag") : Twin(entry);
				TextMeshProUGUI tagged = Ui.Text(words.transform, tag, 14f, true, entry.Advanced ? "slotLook" : "muted");
				tagged.enableWordWrapping = false;
				tagged.overflowMode = TextOverflowModes.Ellipsis;
				tagged.richText = false;
			}
			TextMeshProUGUI said = Ui.Text(words.transform, Description(entry), 15f, false, "muted");
			said.overflowMode = TextOverflowModes.Ellipsis;
			said.richText = false;
			LayoutElement saidSize = Ui.Size(said, height: 38f);
			saidSize.minHeight = 38f;
		}

		/// <summary>What tells an ability from another of the same name on its card: the mod's own is the mod's; the game's says who has it ("Used by Gerald", "Used by Gerald and 3 more", "No unit has it"), by the content's names, heroes first.</summary>
		private string Twin(LibraryEntry entry)
		{
			if (twins.TryGetValue(entry, out string said))
			{
				return said;
			}
			said = TwinWords(entry);
			twins[entry] = said;
			return said;
		}

		/// <summary>What tells an ability from another of the same name, worked out (Twin keeps it).</summary>
		private string TwinWords(LibraryEntry entry)
		{
			if (entry.Own)
			{
				return StudioText.Get("copy_ability.group.own");
			}
			ContentCatalogue catalogue = live?.Content?.Catalogue;
			List<string> users = catalogue == null ? new List<string>() : catalogue.Units
				.Where(u => u.mod == null && (u.defaultAbility == entry.Id || u.abilities.Contains(entry.Id)))
				.OrderBy(u => u.hero ? 0 : 1).ThenBy(u => u.level).ThenBy(u => u.id, StringComparer.Ordinal)
				.Select(u => catalogue.Text(u.nameKey) ?? GameNames.Unit(u.id, null) ?? u.id).Distinct().ToList();
			if (users.Count == 0)
			{
				return StudioText.Get("copy_ability.used_by_none");
			}
			return users.Count == 1 ? StudioText.Get("copy_ability.used_by_one", ("unit", users[0])) : StudioText.Plural("copy_ability.used_by_more", users.Count - 1, ("unit", users[0]));
		}

		/// <summary>Marks the row of the ability picked in the list as it stands (the list isn't filled again for a pick).</summary>
		private void MarkPicked()
		{
			foreach ((Image back, LibraryEntry entry) in rows)
			{
				if (back != null)
				{
					Ui.Picked(back, picked != null && picked.Id == entry.Id && picked.Own == entry.Own);
				}
			}
		}

		/// <summary>Picks an ability: its details shown, and played on the preview's stage on a loop.</summary>
		public void Pick(LibraryEntry entry)
		{
			if (entry == null)
			{
				return;
			}
			picked = entry;
			pickedId = entry.Id;
			MarkPicked();
			FillDetails();
			Preview();
			FillPreviewWords();
		}

		/// <summary>The details: where it comes from, its name and description, what it does and how it looks (as the sentence reads it; for one beyond the sentence, a note that the copy opens in the advanced view), in a list that scrolls when a long description doesn't leave them room (nothing drawn over anything), then Make a copy and, from a card, Use it as it is, always in sight under it.</summary>
		private void FillDetails()
		{
			if (details == null)
			{
				return;
			}
			Clear(details);
			if (picked == null)
			{
				Ui.Text(details, StudioText.Get("copy_ability.none"), 22f, true, "text");
				return;
			}
			AbilityDraft draft = picked.Draft;
			ScrollRect scroll = Ui.List(details, out RectTransform content, 8f);
			scroll.name = "Details list";
			scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 22, 0, 6);
			Ui.Size(scroll, flexibleHeight: 1f);
			ListViewportFit.Watch(scroll);
			HorizontalLayoutGroup tag = Ui.Row(content, 10f, null, "From");
			string kind = picked.Advanced ? StudioText.Get("copy_ability.advanced_tag") : AbilityWords.KindLabel(draft.Kind);
			ThemedButton kindChip = SentenceView.Chip(tag.transform, kind, "slotAction", null, 17f);
			kindChip.interactable = false;
			TextMeshProUGUI from = Ui.Text(tag.transform, picked.Own ? StudioText.Get("copy_ability.from_mod") : StudioText.Get("copy_ability.from_game"), 17f, false, "muted", TextAlignmentOptions.MidlineLeft);
			Ui.Size(from, flexibleWidth: 1f);
			TextMeshProUGUI title = Ui.Text(content, picked.Name, 34f, true, "text");
			TextLines.Name(title, 2);
			TextMeshProUGUI description = Ui.Text(content, Description(picked), 20f, false, "text");
			description.richText = false;
			VerticalLayoutGroup what = Ui.Card(content, Ui.Pad(16, 16, 10, 12), 4f, "input");
			Ui.Text(what.transform, StudioText.Get("copy_ability.what_it_does"), 19f, true, "text");
			if (picked.Advanced)
			{
				Ui.Text(what.transform, StudioText.Get("copy_ability.beyond"), 17f, false, "muted");
				Line(what.transform, StudioText.Get("copy_ability.row.cooldown"), AbilityEditor.CooldownWords(draft.Cooldown));
				Line(what.transform, StudioText.Get("copy_ability.row.cost"), AbilityEditor.CostWords(draft.ApCost));
			}
			else
			{
				foreach ((string label, string value) in Rows(draft))
				{
					Line(what.transform, label, value);
				}
			}
			VerticalLayoutGroup looks = Ui.Card(content, Ui.Pad(16, 16, 10, 12), 4f, "input");
			Ui.Text(looks.transform, StudioText.Get("copy_ability.how_it_looks"), 19f, true, "text");
			Line(looks.transform, StudioText.Get("copy_ability.row.animation"), ArtWords.Animation(string.IsNullOrEmpty(draft.Animation) ? "Attack" : draft.Animation));
			Line(looks.transform, StudioText.Get("copy_ability.row.cast_effect"), Plain(draft.CastEffect));
			Line(looks.transform, StudioText.Get("copy_ability.row.hit_effect"), Plain(draft.HitEffect));
			if (!string.IsNullOrEmpty(draft.Projectile))
			{
				Line(looks.transform, StudioText.Get("copy_ability.row.projectile"), Plain(draft.Projectile));
			}
			string noted;
			if (picked.Own)
			{
				noted = !picked.Advanced ? StudioText.Get("copy_ability.make_note_own", ("name", picked.Name)) : StudioText.Get("copy_ability.make_note_advanced_own", ("name", picked.Name));
			}
			else
			{
				noted = !picked.Advanced ? StudioText.Get("copy_ability.make_note", ("name", picked.Name)) : StudioText.Get("copy_ability.make_note_advanced", ("name", picked.Name));
			}
			Ui.Text(content, noted, 16f, false, "muted");
			HorizontalLayoutGroup buttons = Ui.Row(details, 14f, null, "Buttons");
			buttons.childAlignment = TextAnchor.MiddleLeft;
			ThemedButton make = Ui.Button(buttons.transform, StudioText.Get("copy_ability.make"), Copy, ButtonKind.Go, 200f);
			make.name = "Make a copy";
			if (use != null)
			{
				Ui.Button(buttons.transform, StudioText.Get("copy_ability.use"), () => use(picked.Id), ButtonKind.Plain).name = "Use it";
			}
			Ui.Space(buttons.transform);
			if (!picked.Own && modRoot != null)
			{
				HorizontalLayoutGroup more = Ui.Row(details, 12f, null, "More ways");
				more.childAlignment = TextAnchor.MiddleLeft;
				ThemedButton variant = WorkbenchUi.Small(more.transform, StudioText.Get("copy_ability.variant"), Variant, ButtonKind.Plain, 150f, 42f);
				variant.name = "Make a variant";
				UiAnchors.Register("copy_ability.variant", variant);
				ThemedButton change = WorkbenchUi.Small(more.transform, StudioText.Get("game_changes.change"), ChangeTheGames, ButtonKind.Plain, 150f, 42f);
				change.name = "Change the game's own button";
				UiAnchors.Register("game_changes.change", change);
				Ui.Space(more.transform);
				Ui.Text(details, StudioText.Get("copy_ability.more_ways_note", ("name", picked.Name)), 15f, false, "muted").name = "More ways note";
			}
		}

		/// <summary>Makes a variant of the ability picked (AbilityCopy.Variant: a mod ability inheriting it, its values its own only where set) and hands its id on as Make a copy does.</summary>
		public void Variant()
		{
			if (picked == null || picked.Own)
			{
				return;
			}
			HashSet<string> gameAbilities = new HashSet<string>(live.Content.Catalogue.Abilities.Where(a => a.mod == null).Select(a => a.id));
			string id;
			try
			{
				id = AbilityCopy.Variant(modRoot, picked.Id, picked.Name, picked.GameDescription ?? live.Content.Catalogue.Text(picked.Draft.DescriptionKey), caster, gameAbilities.Contains, StudioText.Current.Code);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				app?.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("copy_ability.failed_title", ("name", NameLine.Marker)), picked.Name, null, failed, modRoot));
				return;
			}
			Debug.Log("STUDIO_LIBRARY made " + id + " a variant of " + picked.Id + " in " + modRoot);
			StudioEvents.Raise("ability.variant", ("id", id));
			LiveSources.Touch(modRoot, new[] { AbilityFiles.FileOf(modRoot, id) });
			copied?.Invoke(id);
		}

		/// <summary>Opens the game ability picked itself as the mod's change of the game's own (GameAbilityPatches.Start: saved as a patch of only what changes, its id kept), handing its id on as Make a copy does.</summary>
		public void ChangeTheGames()
		{
			if (picked == null || picked.Own)
			{
				return;
			}
			string id;
			try
			{
				id = GameAbilityPatches.Start(modRoot, picked.Id);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				app?.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("copy_ability.failed_title", ("name", NameLine.Marker)), picked.Name, null, failed, modRoot));
				return;
			}
			if (id == null)
			{
				return;
			}
			Debug.Log("STUDIO_LIBRARY changing the game's " + id + " in " + modRoot);
			StudioEvents.Raise("ability.game_change", ("id", id));
			LiveSources.Touch(modRoot, new[] { GameAbilityPatches.PatchPath(modRoot, GameAbilityPatches.GameFileOf(id)) });
			copied?.Invoke(id);
		}

		private string Plain(string value)
		{
			return string.IsNullOrEmpty(value) ? StudioText.Get("differences.none") : Lokr.Studio.Effects.LookNames.Words(value);
		}

		/// <summary>What an ability the sentence says does, row by row: its kind and who it's for, each effect's amount, damage type or status and turns, its reach and area, ready again after, its cost.</summary>
		private List<(string label, string value)> Rows(AbilityDraft draft)
		{
			List<(string, string)> rows = new List<(string, string)>
			{
				(StudioText.Get("copy_ability.row.kind"), AbilityWords.KindLabel(draft.Kind)),
				(StudioText.Get("copy_ability.row.target"), AbilityWords.Target(draft.Target))
			};
			foreach (AbilityEffect effect in draft.Effects)
			{
				switch (effect.What)
				{
					case EffectKind.Damage:
						rows.Add((StudioText.Get("copy_ability.row.damage"), Amount(effect.Amount) + StudioText.Get("common.list_separator") + AbilityWords.Type(effect.Type)));
						break;
					case EffectKind.Heal:
						rows.Add((StudioText.Get("copy_ability.row.heal"), Amount(effect.Amount)));
						break;
					case EffectKind.Status:
						rows.Add((StudioText.Get("copy_ability.row.status"), StudioText.Get("copy_ability.status_value", ("status", AbilityWords.Status(effect)), ("turns", AbilityWords.Turns(effect.Turns)))));
						break;
					default:
						rows.Add((StudioText.Get("copy_ability.row.moves"), AbilityWords.Distance(effect.What, effect.Distance)));
						break;
				}
			}
			rows.Add((StudioText.Get("copy_ability.row.reach"), AbilityWords.Reach(draft.Reach)));
			if (draft.Area.Shape != AreaShape.None)
			{
				rows.Add((StudioText.Get("copy_ability.row.area"), AbilityWords.Area(draft.Area)));
			}
			rows.Add((StudioText.Get("copy_ability.row.cooldown"), AbilityEditor.CooldownWords(draft.Cooldown)));
			rows.Add((StudioText.Get("copy_ability.row.cost"), AbilityEditor.CostWords(draft.ApCost)));
			return rows;
		}

		private string Amount(AbilityAmount amount)
		{
			return caster?.Damage.HasValue == true ? AbilityWords.Known(amount, caster.Damage.Value) : AbilityWords.Formula(amount);
		}

		/// <summary>The width of a details row's label, the same on every row so the values line up.</summary>
		public const float LabelWidth = 190f;

		private static void Line(Transform parent, string label, string value)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 12f, null, "Line");
			row.childAlignment = TextAnchor.UpperLeft;
			TextMeshProUGUI name = Ui.Text(row.transform, label, 17f, true, "text");
			LayoutElement nameSize = Ui.Size(name, LabelWidth, flexibleWidth: 0f);
			nameSize.minWidth = LabelWidth;
			TextMeshProUGUI said = Ui.Text(row.transform, value, 17f, false, "text");
			said.richText = false;
			TextLines.Name(said, 3);
			LayoutElement saidSize = Ui.Size(said, flexibleWidth: 1f);
			saidSize.minWidth = 0f;
			saidSize.preferredWidth = 0f;
		}

		/// <summary>Plays the ability picked on the preview's stage (its aim the usual one for it), what it did kept for the words under it; again after a pause each time it ends.</summary>
		private void Preview()
		{
			if (live == null || picked == null)
			{
				return;
			}
			AbilityDraft draft = picked.Draft;
			live.Stage?.StopAllCoroutines();
			live.Stage?.StandAll();
			playing = false;
			if (live.Board.Fit(draft))
			{
				live.Sync();
				live.Frame();
			}
			live.Board.AimDefault(draft);
			live.Aim(picked.Id);
			lastCast = live.Cast(picked.Id);
			nextPlay = -1f;
			PlayOnce();
		}

		private void PlayOnce()
		{
			if (live?.Stage == null || lastCast == null || lastCast.answer != CastAnswers.Done)
			{
				return;
			}
			playing = true;
			live.Stage.StartCoroutine(live.Play(lastCast, () =>
			{
				playing = false;
				nextPlay = Time.time + LoopPause;
			}));
		}

		private void Tick()
		{
			if (searchDue > 0f && Time.realtimeSinceStartup >= searchDue)
			{
				searchDue = -1f;
				FillList();
				ToTop();
			}
			else if (unbuilt.Count > 0)
			{
				BuildRows(RowsPerFrame, FrameBudget);
			}
			FitPreview();
			if (scrollToPicked > 0 && --scrollToPicked == 0)
			{
				ScrollToPicked();
			}
			if (!playing && nextPlay > 0f && Time.time >= nextPlay && picked != null && live?.Stage != null)
			{
				nextPlay = -1f;
				PlayOnce();
			}
		}

		/// <summary>Keeps the preview stage's texture the shape of its frame (as tall as it is made, as wide as the frame's shape asks), framed on its units again when that changes, so no unit at the picture's edge is cut off by the frame.</summary>
		private void FitPreview()
		{
			if (previewFrame == null || previewFitter == null || live?.Stage == null || picture == null)
			{
				return;
			}
			Vector2 room = previewFrame.rect.size;
			if (room.x < 16f || room.y < 16f)
			{
				return;
			}
			int height = AbilityLiveStage.Height;
			int width = Mathf.Clamp(Mathf.RoundToInt(height * room.x / room.y), 16, 4096);
			if (!live.Stage.Resize(width, height))
			{
				return;
			}
			picture.texture = live.Stage.Texture;
			previewFitter.aspectRatio = (float)width / height;
			live.Frame(false);
		}

		/// <summary>The preview's title and what the last cast did on the board, in words.</summary>
		private void FillPreviewWords()
		{
			if (previewTitle != null)
			{
				previewTitle.text = picked == null ? "" : StudioText.Get("copy_ability.preview_title", ("name", picked.Name));
			}
			if (readout == null)
			{
				return;
			}
			Clear(readout);
			Ui.Text(readout, StudioText.Get("copy_ability.on_this_board"), 19f, true, "text");
			if (lastCast == null)
			{
				return;
			}
			foreach (ReadoutLine line in CastWords.Lines(lastCast, live.Board.NameOf, caster?.Name ?? "", CastWords.StatusWords))
			{
				TextMeshProUGUI text = Ui.Text(readout, line.Who == null ? line.What : StudioText.Get("ability_screen.readout.line", ("who", line.Who), ("what", line.What)), 16f, false, line.Bad ? "error" : "text");
				text.richText = true;
			}
		}

		/// <summary>Makes a copy of the ability picked in the mod (written at once) and hands its id on: a copy beyond the sentence opens in the advanced view when there is one.</summary>
		public void Copy()
		{
			if (picked == null)
			{
				return;
			}
			HashSet<string> gameAbilities = new HashSet<string>(live.Content.Catalogue.Abilities.Where(a => a.mod == null).Select(a => a.id));
			string id;
			try
			{
				id = AbilityCopy.Make(modRoot, picked.Draft, picked.Name, picked.Own ? picked.Mod ?? "mod" : null, picked.Advanced ? picked.GameDescription : null, caster, gameAbilities.Contains, StudioText.Current.Code);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				app?.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("copy_ability.failed_title", ("name", NameLine.Marker)), picked.Name, null, failed, modRoot));
				return;
			}
			Debug.Log("STUDIO_LIBRARY copied " + picked.Id + " as " + id + " into " + modRoot);
			StudioEvents.Raise("ability.copied", ("id", id));
			LiveSources.Touch(modRoot, new[] { AbilityFiles.FileOf(modRoot, id) });
			copied?.Invoke(id);
		}

		/// <summary>Back to whoever opened the library.</summary>
		public void Back()
		{
			cancel?.Invoke();
		}

		private void Gone()
		{
			if (app == null || app.Page != this)
			{
				live?.Close();
			}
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
}
