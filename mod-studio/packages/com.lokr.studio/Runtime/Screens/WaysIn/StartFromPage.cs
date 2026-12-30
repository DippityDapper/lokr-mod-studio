using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Which units the gallery shows: all, the game's heroes, its everyday enemies, its bosses, the arena's elites or the tutorial's.</summary>
	public enum StartFilter
	{
		All,
		Heroes,
		Enemies,
		Bosses,
		Elites,
		Tutorial
	}

	/// <summary>"Start from a game hero" (design C), reached from New character: a gallery of the game's heroes and everyday enemies (CharacterStart.Choices), eight at a time, each animating on its own part of a small stage (StartFromStage) with its role and three key numbers, searchable and filtered by heroes or enemies; picking one shows what the new character gets and a name for it, and "Make it mine" puts its copy on the workbench (WorkbenchSession.StartedFrom), which then keeps a list of what's different from it. "Start empty, or from my own art" goes to the plain New character form.</summary>
	public sealed class StartFromPage : StudioPage, IModPage
	{
		/// <summary>How many cards a page of the gallery shows (one per hex of the stage).</summary>
		public const int PerPage = 8;

		/// <summary>The side panel's width.</summary>
		public const float SideWidth = 360f;

		/// <summary>The text size of the cards and the side panel.</summary>
		public const float TextSize = 18f;

		private readonly StudioMod mod;

		private readonly ICharacterSource source;

		private List<StartChoice> all;

		private string search = "";

		private StartFilter filter = StartFilter.All;

		private int pageIndex;

		private StartChoice picked;

		private List<string> pickedAnimations;

		private Texture2D pickedStill;

		private string name;

		private bool named;

		private StudioApp app;

		private RectTransform root;

		private RectTransform grid;

		private RectTransform side;

		private RectTransform tools;

		private TextMeshProUGUI pageWord;

		private ThemedButton previousButton;

		private ThemedButton nextButton;

		private StudioContent content;

		private StartFromStage stage;

		/// <summary>The gallery for a new character in a mod, read from the game through source (null: the program's view of the game).</summary>
		public StartFromPage(StudioMod mod, ICharacterSource source = null)
		{
			this.mod = mod;
			this.source = source ?? ContentCharacterSource.Game;
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("start_from.title");

		/// <summary>The folder of the mod the new character goes in (Report a bug offers its files from here, as from the mod's page).</summary>
		public string ModRoot => mod.Root;

		/// <summary>The units the gallery offers, all of them.</summary>
		public IReadOnlyList<StartChoice> Choices => all ?? (all = CharacterStart.Choices(source));

		/// <summary>The units shown now, after the search and the filter (every page).</summary>
		public List<StartChoice> Shown => Choices.Where(c => Passes(filter, c)).Where(Matches).ToList();

		/// <summary>Whether a filter shows a unit: all of them, or those of its kind.</summary>
		public static bool Passes(StartFilter filter, StartChoice choice)
		{
			switch (filter)
			{
				case StartFilter.Heroes: return choice.Kind == StartKind.Hero;
				case StartFilter.Enemies: return choice.Kind == StartKind.Enemy;
				case StartFilter.Bosses: return choice.Kind == StartKind.Boss;
				case StartFilter.Elites: return choice.Kind == StartKind.Elite;
				case StartFilter.Tutorial: return choice.Kind == StartKind.Tutorial;
				default: return true;
			}
		}

		/// <summary>The unit picked, or null.</summary>
		public StartChoice Picked => picked;

		/// <summary>The name the new character will have.</summary>
		public string NewName => name;

		/// <summary>The stage the cards are drawn on, or null outside Play mode.</summary>
		public StartFromStage Stage => stage;

		/// <summary>In the New character dialog: a card offering to start from a game hero (opening this page) and, under it, the Examples (their page, Back to this gallery), then a line saying the form under it starts empty.</summary>
		public static void Offer(RectTransform panel, StudioApp app, StudioMod mod)
		{
			VerticalLayoutGroup card = Ui.Card(panel, Ui.Pad(18, 18, 12, 14), 6f);
			card.gameObject.name = "Start from a game hero";
			HorizontalLayoutGroup row = Ui.Row(card.transform, 14f);
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, StudioText.Get("start_from.offer_title"), 22f, true, "text");
			Ui.Text(words.transform, StudioText.Get("start_from.offer_text"), TextSize, false, "muted");
			UiAnchors.Register("new_character.start_from", Ui.Button(row.transform, StudioText.Get("start_from.offer_button"), () => app.Show(new StartFromPage(mod)), ButtonKind.Primary, 170f));
			HorizontalLayoutGroup examples = Ui.Row(card.transform, 14f, null, "Examples offer");
			TextMeshProUGUI examplesWords = Ui.Text(examples.transform, StudioText.Get("start_from.offer_examples"), TextSize, false, "muted");
			Ui.Size(examplesWords, flexibleWidth: 1f);
			ThemedButton open = UiAnchors.Register("new_character.examples", Ui.Button(examples.transform, StudioText.Get("examples.offer_button"), () => app.Show(new ExamplesPage(mod)), ButtonKind.Plain, 170f));
			open.name = "Examples";
			Ui.Text(panel, StudioText.Get("start_from.or_empty"), TextSize, false, "muted");
		}

		/// <summary>Lays the page out: the heading and Back, the search, the filter and the page buttons, the cards, and the side panel; its stage draws from the game's content, read with the mods folder's while PlainPictures is on (so the stand-ins the plain pictures draw in place of game bodies are there).</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			root = Ui.Stretch(Ui.Node("Start from", page), 24f - StudioApp.PageMargin, -10f, 24f - StudioApp.PageMargin, -18f);
			if (content == null)
			{
				try
				{
					content = StudioContent.Load(PlainPictures.On && mod != null ? System.IO.Path.GetDirectoryName(mod.Root) : null);
				}
				catch (Exception exception)
				{
					Debug.LogError("STUDIO_START_FROM the game's content couldn't be read: " + exception);
				}
			}
			HorizontalLayoutGroup body = Ui.Row(root, 14f, null, "Body");
			Ui.Stretch((RectTransform)body.transform);
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			VerticalLayoutGroup left = Ui.Column(body.transform, 10f, null, "Gallery");
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f);
			HorizontalLayoutGroup head = Ui.Row(left.transform, 12f, null, "Heading");
			ThemedButton back = UiAnchors.Register("page.back", WorkbenchUi.Small(head.transform, "", Back, ButtonKind.Plain, 50f, 50f));
			back.name = "Back";
			Image arrow = Ui.Image(back.transform, "arrow_left", StudioTheme.Current.ColorOf("text"), "Arrow");
			arrow.raycastTarget = false;
			Ui.Stretch(arrow.rectTransform, 13f, 12f, 13f, 14f);
			VerticalLayoutGroup words = Ui.Column(head.transform, 6f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, StudioText.Get("start_from.heading"), 30f, true, "onBackground");
			Ui.Text(words.transform, StudioText.Get("start_from.subtitle"), TextSize + 1f, false, "onBackgroundMuted");
			FlowLayout flow = SentenceView.Flow(left.transform, "Tools");
			flow.wordGap = 10f;
			flow.lineGap = 8f;
			tools = (RectTransform)flow.transform;
			grid = UiAnchors.Register("start_from.cards", Ui.Node("Cards", left.transform));
			LayoutElement gridSize = Ui.Size(grid, 0f, 0f, 1f, 1f);
			gridSize.minWidth = 0f;
			gridSize.minHeight = 0f;
			StartFromGrid cells = grid.gameObject.AddComponent<StartFromGrid>();
			cells.spacing = new Vector2(12f, 12f);
			cells.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			cells.constraintCount = 4;
			cells.cellSize = new Vector2(280f, 280f);
			side = (RectTransform)UiAnchors.Register("start_from.side", WorkbenchUi.Panel(body.transform, Ui.Pad(18, 18, 14, 16), 8f, "You picked")).transform;
			Ui.Size(side, SideWidth, flexibleWidth: 0f, flexibleHeight: 1f).minWidth = SideWidth;
			if (stage == null || stage.Stage == null)
			{
				stage = StartFromStage.Make(root, content);
			}
			FillTools();
			FillCards();
			FillSide();
		}

		/// <summary>The search box, the filter's three choices, and the pages: Previous, which page of how many, Next (greyed at the first and last page, saying so on hover).</summary>
		private void FillTools()
		{
			Clear(tools);
			TMP_InputField field = Ui.TextField(tools, StudioText.Get("start_from.search"), search, text =>
			{
				search = text;
				pageIndex = 0;
				FillCards();
				FillPages();
			});
			field.name = "Search";
			UiAnchors.Register("start_from.search", field);
			Ui.Focus(field);
			Ui.Size(field, 320f, 48f, 0f).minWidth = 220f;
			foreach (StartFilter shown in (StartFilter[])Enum.GetValues(typeof(StartFilter)))
			{
				StartFilter chosen = shown;
				ThemedButton chip = WorkbenchUi.Small(tools, FilterWord(shown), () => UseFilter(chosen), filter == shown ? ButtonKind.Primary : ButtonKind.Plain, 80f, 44f);
				chip.name = "Filter " + shown;
			}
			pageWord = Ui.Text(tools, "", TextSize, false, "onBackground", TextAlignmentOptions.MidlineLeft);
			pageWord.enableWordWrapping = false;
			previousButton = WorkbenchUi.Small(tools, StudioText.Get("start_from.previous"), () => Turn(-1), ButtonKind.Plain, 90f, 44f);
			previousButton.name = "Previous page";
			Ui.WhyDisabled(previousButton, () => StudioText.Get("start_from.why.first_page"));
			nextButton = WorkbenchUi.Small(tools, StudioText.Get("start_from.next"), () => Turn(1), ButtonKind.Plain, 90f, 44f);
			nextButton.name = "Next page";
			Ui.WhyDisabled(nextButton, () => StudioText.Get("start_from.why.last_page"));
			FillPages();
		}

		private static string FilterWord(StartFilter shown)
		{
			switch (shown)
			{
				case StartFilter.Heroes: return StudioText.Get("start_from.filter.heroes");
				case StartFilter.Enemies: return StudioText.Get("start_from.filter.enemies");
				case StartFilter.Bosses: return StudioText.Get("start_from.filter.bosses");
				case StartFilter.Elites: return StudioText.Get("start_from.filter.elites");
				case StartFilter.Tutorial: return StudioText.Get("start_from.filter.tutorial");
				default: return StudioText.Get("start_from.filter.all");
			}
		}

		/// <summary>Shows only heroes, only enemies or all of them, from the first page.</summary>
		public void UseFilter(StartFilter shown)
		{
			filter = shown;
			pageIndex = 0;
			FillTools();
			FillCards();
		}

		/// <summary>Searches the units by name, id and role, from the first page.</summary>
		public void Search(string typed)
		{
			search = typed ?? "";
			pageIndex = 0;
			FillTools();
			FillCards();
		}

		/// <summary>Goes a page on (1) or back (-1), when there is one.</summary>
		public void Turn(int by)
		{
			int pages = Pages();
			int next = Mathf.Clamp(pageIndex + by, 0, pages - 1);
			if (next == pageIndex)
			{
				return;
			}
			pageIndex = next;
			FillCards();
			FillPages();
		}

		private int Pages()
		{
			return Math.Max(1, (Shown.Count + PerPage - 1) / PerPage);
		}

		private void FillPages()
		{
			if (pageWord != null)
			{
				pageWord.text = StudioText.Get("start_from.page", ("page", pageIndex + 1), ("pages", Pages()));
				Ui.Size(pageWord, pageWord.preferredWidth + 8f, 44f);
			}
			if (previousButton != null)
			{
				previousButton.interactable = pageIndex > 0;
			}
			if (nextButton != null)
			{
				nextButton.interactable = pageIndex < Pages() - 1;
			}
		}

		private bool Matches(StartChoice choice)
		{
			if (string.IsNullOrWhiteSpace(search))
			{
				return true;
			}
			string typed = Squeezed(search);
			return Squeezed(NameOf(choice)).Contains(typed) || Squeezed(choice.UnitId).Contains(typed) || Squeezed(WaysInWords.Role(choice.Role)).Contains(typed) || Squeezed(KindWord(choice.Kind)).Contains(typed);
		}

		private static string Squeezed(string text)
		{
			return new string((text ?? "").Where(c => !char.IsWhiteSpace(c)).Select(char.ToLowerInvariant).ToArray());
		}

		/// <summary>A unit's name as the gallery shows it: the game's words, else its id.</summary>
		public string NameOf(StartChoice choice)
		{
			return choice == null ? "" : CharacterStart.NameOf(source, choice.UnitId);
		}

		/// <summary>A unit's kind in words, as the gallery's search finds it ("boss", "arena elite", "tutorial").</summary>
		public static string KindWord(StartKind kind)
		{
			switch (kind)
			{
				case StartKind.Hero: return StudioText.Get("start_from.kind.hero");
				case StartKind.Boss: return StudioText.Get("start_from.kind.boss");
				case StartKind.Elite: return StudioText.Get("start_from.kind.elite");
				case StartKind.Tutorial: return StudioText.Get("start_from.kind.tutorial");
				default: return StudioText.Get("start_from.kind.enemy");
			}
		}

		/// <summary>The cards of the page shown, their units put on the stage.</summary>
		private void FillCards()
		{
			Clear(grid);
			if (stage != null)
			{
				stage.CardFrame = null;
			}
			List<StartChoice> page = Shown.Skip(pageIndex * PerPage).Take(PerPage).ToList();
			List<string> units = page.Select(c => c.UnitId).ToList();
			if (stage != null && !stage.Units.SequenceEqual(units))
			{
				stage.Show(units);
				if (picked != null && side != null)
				{
					FillSide();
				}
			}
			foreach (StartChoice choice in page)
			{
				Card(choice);
			}
			if (page.Count == 0)
			{
				TextMeshProUGUI none = Ui.Text(grid, StudioText.Get("start_from.none"), 22f, true, "onBackground", TextAlignmentOptions.Top);
				none.name = "Nothing matches";
				Ui.Size(none).ignoreLayout = true;
				Ui.Stretch(none.rectTransform, 20f, 40f, 20f, 0f);
			}
		}

		private void Card(StartChoice choice)
		{
			bool chosen = picked != null && picked.UnitId == choice.UnitId;
			VerticalLayoutGroup card = Ui.Card(grid, Ui.Pad(10, 10, 10, 10), 4f);
			card.gameObject.name = "Card " + choice.UnitId;
			Image back = card.GetComponent<Image>();
			Ui.Picked(back, chosen, 0.35f);
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = back;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				Pick(choice);
			});
			StartFromHover hover = card.gameObject.AddComponent<StartFromHover>();
			hover.Entered = () => stage?.Attack(choice.UnitId);
			RectTransform frame = Ui.Node("Picture frame", card.transform);
			StartFromGrid cells = grid.GetComponent<StartFromGrid>();
			LayoutElement frameSize = Ui.Size(frame, height: 150f + UiScale.Spare(grid).y / Mathf.Max(1, cells != null ? cells.Rows : 2), flexibleWidth: 1f);
			frameSize.minHeight = PictureLeast;
			Image floor = frame.gameObject.AddComponent<Image>();
			floor.color = StudioStage.Background;
			floor.raycastTarget = false;
			RawImage picture = Ui.Node("Picture", frame).gameObject.AddComponent<RawImage>();
			picture.raycastTarget = false;
			picture.color = new Color(1f, 1f, 1f, 0f);
			AspectRatioFitter fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
			fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
			fitter.aspectRatio = StartFromStage.CardAspect;
			picture.rectTransform.pivot = new Vector2(0.5f, 0.5f);
			if (stage != null && stage.CardFrame == null)
			{
				stage.CardFrame = frame;
			}
			stage?.Picture(choice.UnitId, picture);
			if (chosen)
			{
				Image tag = Ui.Fill(frame, "shade", 0.95f, "Picked tag");
				tag.raycastTarget = false;
				RectTransform tagRect = tag.rectTransform;
				tagRect.anchorMin = new Vector2(1f, 1f);
				tagRect.anchorMax = new Vector2(1f, 1f);
				tagRect.pivot = new Vector2(1f, 1f);
				tagRect.anchoredPosition = new Vector2(-6f, -6f);
				HorizontalLayoutGroup inside = tag.gameObject.AddComponent<HorizontalLayoutGroup>();
				inside.padding = Ui.Pad(10, 10, 2, 4);
				inside.childControlWidth = true;
				inside.childControlHeight = true;
				ContentSizeFitter fit = tag.gameObject.AddComponent<ContentSizeFitter>();
				fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
				fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
				TextMeshProUGUI said = Ui.Text(tag.transform, StudioText.Get("start_from.picked_tag"), 16f, true, "onBackground");
				said.enableWordWrapping = false;
			}
			TextMeshProUGUI title = Ui.Text(card.transform, NameOf(choice), 20f, true, "text");
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(title).minHeight = title.preferredHeight;
			TextMeshProUGUI role = Ui.Text(card.transform, WaysInWords.Role(choice.Role), 16f, false, "muted");
			Ui.Size(role).minHeight = TextLines.Cap(role, 2).Most;
			HorizontalLayoutGroup numbers = Ui.Row(card.transform, 6f, null, "Numbers");
			numbers.childForceExpandWidth = true;
			Number(numbers.transform, choice.Health, StudioText.Get("start_from.number.health"));
			if (choice.Ranged)
			{
				Number(numbers.transform, choice.Damage, StudioText.Get("start_from.number.damage"));
				Number(numbers.transform, choice.Range, StudioText.Get("start_from.number.range"));
			}
			else
			{
				Number(numbers.transform, choice.Armor, StudioText.Get("start_from.number.armor"));
				Number(numbers.transform, choice.Damage, StudioText.Get("start_from.number.damage"));
			}
		}

		/// <summary>The least height a card's picture keeps when the cards are short of height (a docked tutorial card wrapping the tools onto two lines): the picture gives up height before the card's name, what it does and its numbers' names, which keep their lines.</summary>
		public const float PictureLeast = 90f;

		/// <summary>One key number of a card: the number large, its stat's name under it.</summary>
		private static void Number(Transform parent, double value, string label)
		{
			VerticalLayoutGroup chip = Ui.Card(parent, Ui.Pad(2, 2, 2, 3), 0f, "input");
			Ui.Size(chip, 0f, -1f, 1f).minWidth = 0f;
			TextMeshProUGUI number = Ui.Text(chip.transform, WorkbenchStatRow.Number(value), 19f, true, "text", TextAlignmentOptions.Center);
			number.enableWordWrapping = false;
			Ui.Size(number).minHeight = number.preferredHeight;
			TextMeshProUGUI word = Ui.Text(chip.transform, label, 13f, false, "muted", TextAlignmentOptions.Center);
			word.enableWordWrapping = false;
			word.overflowMode = TextOverflowModes.Ellipsis;
			word.enableAutoSizing = true;
			word.fontSizeMax = 13f;
			word.fontSizeMin = 10f;
			Ui.Size(word).minHeight = word.preferredHeight;
		}

		/// <summary>Picks a unit to start from: its card marked, the side panel saying what the new character gets and naming it (a name typed before is kept).</summary>
		public void Pick(StartChoice choice)
		{
			picked = choice;
			StageActor actor = stage?.ActorOf(choice.UnitId);
			pickedAnimations = actor != null ? WorkbenchAnimations.MainOrder.Where(n => actor.Animations.Any(a => a.name == n && a.kind != StageAnimationKinds.Missing)).Select(WorkbenchAnimations.Label).ToList() : null;
			if (pickedStill != null)
			{
				UnityEngine.Object.Destroy(pickedStill);
			}
			pickedStill = actor != null ? stage.Still(choice.UnitId, 300) : null;
			if (!named)
			{
				name = StudioText.Get("start_from.default_name", ("unit", NameOf(choice)));
			}
			FillCards();
			FillSide();
		}

		/// <summary>The side panel: before a pick, how the gallery works; after one, the unit drawn large, what the new character gets, its name, Make it mine; and always the way to start empty.</summary>
		private void FillSide()
		{
			Clear(side);
			if (picked == null)
			{
				Ui.Text(side, StudioText.Get("start_from.pick_title"), 24f, true, "text");
				Ui.Text(side, StudioText.Get("start_from.pick_text"), TextSize, false, "muted");
				RectTransform gap = Ui.Node("Gap", side);
				Ui.Size(gap, flexibleHeight: 1f);
				Empty();
				return;
			}
			Ui.Text(side, StudioText.Get("start_from.you_picked"), TextSize - 1f, false, "muted");
			TextMeshProUGUI title = Ui.Text(side, NameOf(picked), 24f, true, "text");
			title.overflowMode = TextOverflowModes.Ellipsis;
			title.maxVisibleLines = 2;
			bool onStage = stage != null && stage.Units.Contains(picked.UnitId);
			RectTransform frame = Ui.Node("Big picture", side);
			LayoutElement frameSize = Ui.Size(frame, height: 150f, flexibleWidth: 1f);
			frameSize.minHeight = 150f;
			frame.gameObject.SetActive(onStage || pickedStill != null);
			Image floor = frame.gameObject.AddComponent<Image>();
			floor.color = StudioStage.Background;
			RawImage picture = Ui.Node("Picture", frame).gameObject.AddComponent<RawImage>();
			picture.color = new Color(1f, 1f, 1f, 0f);
			AspectRatioFitter fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
			fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
			fitter.aspectRatio = StartFromStage.CardAspect;
			picture.rectTransform.pivot = new Vector2(0.5f, 0.5f);
			if (onStage)
			{
				stage.Picture(picked.UnitId, picture);
			}
			else if (pickedStill != null)
			{
				picture.texture = pickedStill;
				picture.color = Color.white;
				picture.uvRect = new Rect(0f, 0f, 1f, 1f);
				fitter.aspectRatio = (float)pickedStill.width / pickedStill.height;
			}
			ScrollRect list = Ui.List(side, out RectTransform content, 6f);
			content.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 22, 0, 6);
			Ui.Size(list, flexibleHeight: 1f);
			Ui.Text(content, StudioText.Get("start_from.you_get"), TextSize + 1f, true, "text");
			foreach (string line in YouGet(picked))
			{
				HorizontalLayoutGroup row = Ui.Row(content, 8f, null, "You get");
				row.childAlignment = TextAnchor.UpperLeft;
				Image tick = Ui.Image(row.transform, "icon_check", StudioTheme.Current.ColorOf("ok"), "Tick");
				Ui.Size(tick, 18f, 18f).minWidth = 18f;
				TextMeshProUGUI said = Ui.Text(row.transform, line, TextSize - 1f, false, "text");
				Ui.Size(said, flexibleWidth: 1f);
			}
			Ui.Text(content, StudioText.Get("start_from.nothing_locked"), TextSize - 2f, false, "muted");
			Ui.Text(side, StudioText.Get("start_from.name"), TextSize, true, "text");
			TMP_InputField field = Ui.TextField(side, StudioText.Get("workbench.new.name_hint"), name, text =>
			{
				name = text;
				named = true;
			});
			field.name = "New name";
			Ui.Size(field, height: 48f, flexibleWidth: 1f);
			ThemedButton make = Ui.Button(side, StudioText.Get("start_from.make"), Make, ButtonKind.Go);
			make.name = "Make it mine";
			field.onValueChanged.AddListener(text => make.interactable = text.Trim().Length > 0);
			make.interactable = !string.IsNullOrWhiteSpace(name);
			Ui.WhyDisabled(make, () => StudioText.Get("start_from.why.no_name"));
			GameContentUi.ChangeTheGames(side, StudioText.Get("game_changes.offer_unit", ("unit", NameOf(picked))), ChangeTheGames);
			Empty();
		}

		/// <summary>The other ways to start: the Examples (a card opening them: ExamplesPage), and the plain New character form (start empty, or from the modder's own art).</summary>
		private void Empty()
		{
			ExamplesPage.Offer(side, app, mod);
			ThemedButton empty = WorkbenchUi.Small(side, StudioText.Get("start_from.empty"), () => app.ShowDialog(new NewCharacterDialog(mod)), ButtonKind.Plain, 120f, 44f);
			empty.name = "Start empty";
			empty.label.fontSize = 17f;
			empty.label.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement size = empty.GetComponent<LayoutElement>();
			size.minWidth = 0f;
			size.preferredWidth = 0f;
			size.flexibleWidth = 1f;
		}

		/// <summary>What a new character started from a unit gets, line by line: its body and animations, its abilities, its stats for each level, and that it plays at once (against whom).</summary>
		public List<string> YouGet(StartChoice choice)
		{
			List<string> lines = new List<string>();
			StageActor actor = stage?.ActorOf(choice.UnitId);
			List<string> animations = actor != null ? WorkbenchAnimations.MainOrder.Where(n => actor.Animations.Any(a => a.name == n && a.kind != StageAnimationKinds.Missing)).Select(WorkbenchAnimations.Label).ToList() : picked == choice ? pickedAnimations : null;
			lines.Add(animations != null && animations.Count > 0 ? StudioText.Get("start_from.get_body_animations", ("animations", StudioText.List(animations))) : StudioText.Get("start_from.get_body"));
			List<string> abilities = new[] { choice.BasicAttack }.Concat(choice.Abilities).Where(a => !string.IsNullOrEmpty(a)).Distinct().ToList();
			List<string> names = abilities.Take(4).Select(a => (content != null ? WorkbenchAbilities.Name(content, a) : null) ?? a).ToList();
			if (abilities.Count > 4)
			{
				names.Add(StudioText.Plural("start_from.more_abilities", abilities.Count - 4));
			}
			lines.Add(StudioText.Plural("start_from.get_abilities", abilities.Count, ("abilities", StudioText.List(names))));
			lines.Add(StudioText.Plural("start_from.get_levels", choice.Levels));
			string against = choice.Hero ? WorkbenchSession.Orc : WorkbenchSession.Gerald;
			lines.Add(StudioText.Get("start_from.get_plays", ("enemy", CharacterStart.NameOf(source, against))));
			return lines;
		}

		/// <summary>Makes the new character from the unit picked, named as typed (not saved yet), and opens it on the workbench.</summary>
		public void Make()
		{
			if (picked == null || string.IsNullOrWhiteSpace(name))
			{
				return;
			}
			WorkbenchSession session = WorkbenchSession.StartedFrom(mod.Root, picked.UnitId, name.Trim(), source);
			if (session == null)
			{
				return;
			}
			app.Show(new WorkbenchPage(session));
		}

		/// <summary>Opens the unit picked itself on the workbench, as the mod's change of the game's own (GameUnitPatches.Start: saved as a patch of only what changes, its id kept).</summary>
		public void ChangeTheGames()
		{
			if (picked == null)
			{
				return;
			}
			string id = GameUnitPatches.Start(mod.Root, source, picked.UnitId);
			WorkbenchSession session = id == null ? null : WorkbenchSession.Of(mod.Root, id, source);
			if (session != null)
			{
				StudioEvents.Raise("character.game_change", ("id", id));
				app.Show(new WorkbenchPage(session));
			}
		}

		/// <summary>Back to the mod's page.</summary>
		public void Back()
		{
			StudioMod read = StudioMods.Read(mod.Root);
			app.Show(read != null ? new ModPage(read) : (StudioPage)new ModsPage(System.IO.Path.GetDirectoryName(mod.Root)));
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

	/// <summary>Calls Entered when the pointer comes over a card (its unit attacks at once).</summary>
	public sealed class StartFromHover : MonoBehaviour, IPointerEnterHandler
	{
		/// <summary>Called when the pointer enters.</summary>
		public Action Entered;

		/// <summary>The pointer came over the card.</summary>
		public void OnPointerEnter(PointerEventData eventData)
		{
			Entered?.Invoke();
		}
	}

	/// <summary>The gallery's grid: its cells sized in each layout pass to fill its room, as many across as its column count and Rows down.</summary>
	public sealed class StartFromGrid : GridLayoutGroup
	{
		/// <summary>How many rows of cells fill its height.</summary>
		public int Rows = 2;

		/// <summary>Sizes the cells to the room it has now, then lays them across.</summary>
		public override void SetLayoutHorizontal()
		{
			Fit();
			base.SetLayoutHorizontal();
		}

		/// <summary>Sizes the cells to the room it has now, then lays them down.</summary>
		public override void SetLayoutVertical()
		{
			Fit();
			base.SetLayoutVertical();
		}

		private void Fit()
		{
			Vector2 size = rectTransform.rect.size;
			if (size.x <= 0f || size.y <= 0f)
			{
				return;
			}
			int columns = Mathf.Max(1, constraintCount);
			m_CellSize = new Vector2(Mathf.Max(120f, Mathf.Floor((size.x - spacing.x * (columns - 1)) / columns)), Mathf.Max(160f, Mathf.Floor((size.y - spacing.y * (Rows - 1)) / Rows)));
		}
	}
}
