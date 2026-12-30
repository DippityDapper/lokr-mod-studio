using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The effects screen: a mod's looks listed beside (sprite effects and projectiles made from art, particle effects, variants of the game's effects and projectiles), with New projectile and New effect from art (NewLookDialog), New particle effect (NewParticlesDialog) and New variant of a game effect or projectile (NewVariantDialog); the one open played on a stage as the game plays it (EffectsStage: a projectile thrown from Gerald at an orc, an effect on Gerald as he casts or on the orc as it is hit), again after every change; its settings in plain words (EffectsScreen.Settings: a projectile's flight, an effect's place, time and sound, size, speed and shader; a particle effect's picture, colour, amount, life, speed, size and shape; a variant's base, colours, size and speed), each written into the mod at once in the game's own format, its art kept live. Opened from the mod page, or from the ability screen's look chips (then Use in the ability).</summary>
	public sealed partial class EffectsScreen : StudioPage, IModPage
	{
		/// <summary>How far the screen reaches past the page's usual margins on each side, in canvas units.</summary>
		public const float Wider = 110f;

		/// <summary>The side list's width.</summary>
		public const float ListWidth = 280f;

		/// <summary>The settings column's width.</summary>
		public const float SettingsWidth = 400f;

		/// <summary>The least height the stage's card keeps.</summary>
		public const float StageLeast = 380f;

		private readonly string modRoot;

		private readonly string startName;

		private readonly LookKind? startNew;

		private readonly LookForm startForm;

		private bool asked;

		private readonly string casterId;

		private readonly IReadOnlyDictionary<string, string> casterFiles;

		private readonly string casterName;

		private readonly Action<string> onDone;

		private readonly string usingIn;

		private StudioApp app;

		private StudioContent content;

		private EffectsStage stage;

		private EffectsSession session;

		private bool loading;

		private string loadProblem;

		private bool asCast = true;

		private RectTransform root;

		private RectTransform popLayer;

		private RectTransform listBox;

		private RectTransform settingsBox;

		private RectTransform captionBox;

		private Popover popover;

		private int replayIn = -1;

		private int chips;

		private bool slowMotion;

		private float flightShown = -1f;

		private int flightsSeen;

		private int popoverChip = -1;

		private int relayouts;

		private readonly KeptScrolls scrolls = new KeptScrolls();

		private string listShowing;

		private string settingsOf;

		private RectTransform openItem;

		private string listSearch = "";

		private readonly List<(GameObject item, string[] words)> listItems = new List<(GameObject, string[])>();

		private TextMeshProUGUI listNone;

		/// <summary>The words the list of looks is narrowed by.</summary>
		public string ListSearch => listSearch;

		/// <summary>The looks the list shows now (those the search finds), by name as the list shows them.</summary>
		public List<string> ListShown => listItems.Where(i => i.item != null && i.item.activeSelf).Select(i => i.words[0]).ToList();

		/// <summary>The name the list of looks is kept by while the screen is laid out again (KeptScrolls).</summary>
		public const string ListScroll = "list";

		/// <summary>The name the settings column is kept by while the screen is laid out again for the same look.</summary>
		public const string SettingsScroll = "settings";

		/// <summary>The screen for a mod's looks: the one of this name open (null: the first; none: the list alone), or a new one of a kind asked for at once (startNew, made from art, as a particle effect or as a variant: startForm); the stage's caster a unit id (null: Gerald), read from its unsaved files when given (casterFiles: a workbench character's stand-in unit) and called by its name (casterName) when given; onDone is given the open look's name by Use (usingIn: the ability's name it is used in) or null by Back; without onDone, Back goes to the mod's page.</summary>
		public EffectsScreen(string modFolder, string name, string casterUnitId = null, Action<string> onDone = null, LookKind? startNew = null, string usingIn = null, LookForm startForm = LookForm.Sprite, IReadOnlyDictionary<string, string> casterFiles = null, string casterName = null)
		{
			this.casterFiles = casterFiles;
			this.casterName = casterName;
			this.startForm = startForm;
			modRoot = Path.GetFullPath(modFolder);
			startName = name;
			casterId = casterUnitId;
			this.onDone = onDone;
			this.startNew = startNew;
			this.usingIn = usingIn;
		}

		/// <summary>Opens the screen in place of the page shown.</summary>
		public static EffectsScreen Open(StudioApp app, string modFolder, string name, string casterUnitId = null, Action<string> onDone = null, LookKind? startNew = null, string usingIn = null, LookForm startForm = LookForm.Sprite, IReadOnlyDictionary<string, string> casterFiles = null, string casterName = null)
		{
			EffectsScreen screen = new EffectsScreen(modFolder, name, casterUnitId, onDone, startNew, usingIn, startForm, casterFiles, casterName);
			app.Show(screen);
			return screen;
		}

		/// <summary>What the bar says.</summary>
		public override string Title => session != null ? StudioText.Get("effects.title_open", ("name", session.Shown)) : StudioText.Get("effects.title");

		/// <summary>The look open now, or null.</summary>
		public EffectsSession Session => session;

		/// <summary>The stage (its Stage null outside Play mode), or null before the content is read.</summary>
		public EffectsStage Stage => stage;

		/// <summary>The content the screen reads, or null before it is read.</summary>
		public StudioContent Content => content;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => modRoot;

		/// <summary>The popover open now, or null.</summary>
		public Popover OpenPopover => popover != null && popover.Open ? popover : null;

		/// <summary>Whether an effect is shown on the caster as it casts (else on the orc as it is hit).</summary>
		public bool AsCast
		{
			get => asCast;
			set
			{
				asCast = value;
				if (app != null && app.Page == this)
				{
					app.Show(this);
				}
				Replay();
			}
		}

		/// <summary>How much slower than the game the stage plays in slow motion (Time.timeScale while it is on, the screen shown).</summary>
		public const float SlowScale = 0.25f;

		/// <summary>Whether the stage plays in slow motion (a quarter of the game's speed), so a projectile that crosses the board in a tenth of a second can be watched; the game's speed comes back when it is turned off or the screen is left.</summary>
		public bool SlowMotion
		{
			get => slowMotion;
			set
			{
				slowMotion = value;
				Time.timeScale = slowMotion ? SlowScale : 1f;
				if (app != null && app.Page == this)
				{
					app.Show(this);
				}
				Replay();
			}
		}

		/// <summary>Lays the screen out: while the content is read, a line saying so (read on the next frame in Play mode, at once outside it); then the list, the stage and the settings.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			root = Ui.Stretch(Ui.Node("Effects", page), -Wider, 0f, -Wider, 0f);
			AbilityScreenDriver driver = root.gameObject.AddComponent<AbilityScreenDriver>();
			driver.Gone = Gone;
			driver.Ticked = Tick;
			if (content == null)
			{
				VerticalLayoutGroup wait = Ui.Column(root, 12f);
				Ui.Stretch((RectTransform)wait.transform);
				Ui.Text(wait.transform, loadProblem ?? StudioText.Get("effects.loading"), 28f, true, loadProblem != null ? "error" : "onBackground");
				if (loadProblem != null)
				{
					Ui.Button(wait.transform, StudioText.Get("ability_screen.back"), Back, ButtonKind.Plain);
					return;
				}
				if (!Application.isPlaying)
				{
					Setup();
					RunSetupUi.Clear(root);
				}
				else
				{
					if (!loading)
					{
						loading = true;
						driver.StartCoroutine(LoadThenShow());
					}
					return;
				}
			}
			Lay();
			if (startNew.HasValue && !asked && session == null && Application.isPlaying && app.Dialog == null)
			{
				asked = true;
				switch (startForm)
				{
					case LookForm.Particles:
						AskParticles();
						break;
					case LookForm.Variant:
						AskVariant(startNew.Value);
						break;
					default:
						AskNew(startNew.Value);
						break;
				}
			}
		}

		private IEnumerator LoadThenShow()
		{
			yield return null;
			try
			{
				Setup();
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_EFFECTS the content couldn't be read: " + exception);
				loadProblem = StudioText.Get("ability_screen.stage.broken", ("why", exception.Message));
			}
			loading = false;
			if (app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>Reads the content (the mods folder holding the mod, with the caster's unsaved files), makes the stage and opens the look asked for (else the mod's first).</summary>
		public void Setup()
		{
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
			content = StudioContent.Load(Path.GetDirectoryName(modRoot), casterFiles);
			stage = EffectsStage.Load(content, casterId);
			string first = startName ?? (startNew.HasValue ? null : Looks().Select(l => l.name).FirstOrDefault());
			if (first != null)
			{
				UseSession(EffectsSession.Open(modRoot, first, content), false);
			}
			Debug.Log("STUDIO_EFFECTS ready in " + watch.Elapsed.TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture) + " ms: " + (session?.Name ?? "no look") + (stage.Stage != null ? ", on the stage" : ""));
		}

		/// <summary>The mod's looks in the list's order: sprite effects and projectiles, then particle effects, then variants (a name once).</summary>
		public List<(string name, LookKind kind, LookForm form)> Looks()
		{
			List<(string, LookKind, LookForm)> looks = LookFiles.List(modRoot).Select(l => (l.name, l.kind, LookForm.Sprite)).ToList();
			foreach ((string name, string _) in ParticleFiles.List(modRoot, ParticleFiles.ParticlesFolder))
			{
				if (!looks.Any(l => string.Equals(l.Item1, name, StringComparison.OrdinalIgnoreCase)))
				{
					looks.Add((name, LookKind.Effect, LookForm.Particles));
				}
			}
			foreach ((string name, string _) in ParticleFiles.List(modRoot, ParticleFiles.VariantsFolder))
			{
				LookKind? kind = GameLooks.VariantKind(ParticleFiles.LoadVariant(modRoot, name));
				if (kind.HasValue && !looks.Any(l => string.Equals(l.Item1, name, StringComparison.OrdinalIgnoreCase)))
				{
					looks.Add((name, kind.Value, LookForm.Variant));
				}
			}
			return looks;
		}

		/// <summary>Opens another look (null: none), played on the stage, the screen laid out again when shown.</summary>
		public void UseSession(EffectsSession next, bool show = true)
		{
			if (session != null)
			{
				session.Changed -= SessionChanged;
				session.Refused -= SessionRefused;
			}
			session = next;
			if (session != null)
			{
				session.Changed += SessionChanged;
				session.Refused += SessionRefused;
				asCast = true;
			}
			ClosePopover();
			Replay();
			if (show && app != null && app.Page == this)
			{
				app.Show(this);
			}
		}

		/// <summary>Opens New effect or New projectile from art; the look made opens here.</summary>
		public void AskNew(LookKind kind)
		{
			app?.ShowDialog(new NewLookDialog(modRoot, kind, content, made => UseSession(made)));
		}

		/// <summary>Opens New particle effect; the one made opens here.</summary>
		public void AskParticles()
		{
			app?.ShowDialog(new NewParticlesDialog(modRoot, content, made => UseSession(made)));
		}

		/// <summary>Opens New variant of one of the game's effects or projectiles (of a base given already, from a look's own Make a variant); the one made opens here.</summary>
		public void AskVariant(LookKind kind, string baseName = null)
		{
			ClosePopover();
			app?.ShowDialog(new NewVariantDialog(modRoot, kind, content, made => UseSession(made), baseName));
		}

		private void Lay()
		{
			HorizontalLayoutGroup body = Ui.Row(root, 14f);
			Ui.Stretch((RectTransform)body.transform);
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			VerticalLayoutGroup side = Ui.Column(body.transform, 10f, null, "Side");
			Ui.Size(side, ListWidth, flexibleWidth: 0f).minWidth = ListWidth;
			sidePanel = (RectTransform)side.transform;
			sideStrip = null;
			sideFolded = false;
			UiAnchors.Register("page.back", Ui.Button(side.transform, StudioText.Get("ability_screen.back"), Back, ButtonKind.Plain));
			TMP_InputField search = UiAnchors.Register("effects.list.search", RunSetupUi.FitHint(Ui.TextField(side.transform, StudioText.Get("effects.list.search"), listSearch, NarrowList)));
			search.name = "Look search";
			LayoutElement searchSize = search.GetComponent<LayoutElement>();
			searchSize.minHeight = searchSize.preferredHeight;
			ScrollRect listScroll = Ui.List(side.transform, out RectTransform listColumn, 8f);
			Ui.Size(listScroll, flexibleHeight: 1f);
			listBox = (RectTransform)Ui.Card(listColumn, Ui.Pad(14, 14, 14, 14), 8f).transform;
			FillList();
			VerticalLayoutGroup middle = Ui.Column(body.transform, 12f, null, "Middle");
			Ui.Size(middle, flexibleWidth: 1f);
			LayStage(middle.transform);
			VerticalLayoutGroup right = Ui.Column(body.transform, 12f, null, "Right");
			Ui.Size(right, SettingsWidth, flexibleWidth: 0f).minWidth = SettingsWidth;
			if (onDone != null && session != null)
			{
				UiAnchors.Register("effects.use", Ui.Button(right.transform, usingIn != null ? StudioText.Get("effects.use_in", ("ability", usingIn)) : StudioText.Get("effects.use"), Use, ButtonKind.Primary));
			}
			ScrollRect scroll = Ui.List(right.transform, out RectTransform column, 12f);
			Ui.Size(scroll, flexibleHeight: 1f);
			settingsBox = (RectTransform)UiAnchors.Register("effects.settings", Ui.Card(column, Ui.Pad(18, 18, 14, 18), 10f)).transform;
			FillSettings();
			popLayer = Ui.Stretch(Ui.Node("Popovers", root));
			FoldSide();
			Relayout();
			KeepScrolls(listScroll, scroll);
		}

		/// <summary>Puts the list of looks where it was scrolled to (the look open brought into sight when it is another than last time) and the settings column where it was for the same look (else at its top).</summary>
		private void KeepScrolls(ScrollRect listScroll, ScrollRect settingsScroll)
		{
			string open = session?.Name;
			bool another = !string.Equals(open, listShowing, StringComparison.OrdinalIgnoreCase);
			scrolls.Keep(ListScroll, listScroll, another ? openItem : null);
			listShowing = open;
			if (!string.Equals(open, settingsOf, StringComparison.OrdinalIgnoreCase))
			{
				scrolls.Forget(SettingsScroll);
				settingsOf = open;
			}
			scrolls.Keep(SettingsScroll, settingsScroll);
		}

		private void Relayout()
		{
			if (root == null)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(root);
			relayouts = 3;
		}

		private void Tick()
		{
			session?.Poll();
			if (stage != null && stage.Flights != flightsSeen && !stage.Playing)
			{
				flightsSeen = stage.Flights;
				FillCaption();
			}
			if (replayIn > 0)
			{
				replayIn--;
			}
			else if (replayIn == 0)
			{
				replayIn = -1;
				Replay();
			}
			if (relayouts > 0 && root != null)
			{
				relayouts--;
				foreach (LayoutGroup group in root.GetComponentsInChildren<LayoutGroup>())
				{
					LayoutRebuilder.MarkLayoutForRebuild((RectTransform)group.transform);
				}
			}
		}

		/// <summary>The list: the mod's looks (the one open marked, each with what it is; those the search above it finds), then the ways to make a new one.</summary>
		private void FillList()
		{
			RunSetupUi.Clear(listBox);
			openItem = null;
			listItems.Clear();
			Ui.Text(listBox, StudioText.Get("effects.list.title"), 20f, true, "text");
			List<(string name, LookKind kind, LookForm form)> looks = Looks();
			if (looks.Count == 0)
			{
				Ui.Text(listBox, StudioText.Get("effects.list.none"), 17f, false, "muted");
			}
			foreach ((string name, LookKind kind, LookForm form) in looks)
			{
				bool open = session != null && string.Equals(session.Name, name, StringComparison.OrdinalIgnoreCase);
				string opened = name;
				string shown = LookFiles.Shown(modRoot, name);
				string what = KindWords(kind, form);
				RectTransform item = ListItem(shown, what, open, () => UseSession(EffectsSession.Open(modRoot, opened, content)));
				openItem = open ? item : openItem;
				listItems.Add((item.gameObject, new[] { shown, name, what }));
			}
			listNone = Ui.Text(listBox, "", 17f, false, "muted");
			listNone.name = "No look found";
			NarrowList(listSearch);
			Ui.Text(listBox, StudioText.Get("effects.list.new"), 17f, true, "text");
			List<ThemedButton> made = new List<ThemedButton>
			{
				UiAnchors.Register("effects.new_projectile", NewButton(StudioText.Get("effects.list.new_projectile"), () => AskNew(LookKind.Projectile))),
				UiAnchors.Register("effects.new_effect", NewButton(StudioText.Get("effects.list.new_effect"), () => AskNew(LookKind.Effect))),
				UiAnchors.Register("effects.new_particles", NewButton(StudioText.Get("effects.picker.new_particles"), AskParticles)),
				NewButton(StudioText.Get("effects.picker.new_variant_effect"), () => AskVariant(LookKind.Effect)),
				NewButton(StudioText.Get("effects.picker.new_variant_projectile"), () => AskVariant(LookKind.Projectile))
			};
			OneSize(made);
			Ui.Text(listBox, StudioText.Get("effects.list.variant_note"), 15f, false, "muted");
		}

		/// <summary>Narrows the list of looks to those whose name (as shown or in the files) or kind holds every word typed, at once, without laying the screen out again (the one open stays open, and marked when it is shown).</summary>
		public void NarrowList(string words)
		{
			listSearch = words ?? "";
			int shown = 0;
			foreach ((GameObject item, string[] texts) in listItems)
			{
				bool on = SearchWords.Matches(listSearch, texts);
				if (item != null)
				{
					item.SetActive(on);
				}
				shown += on ? 1 : 0;
			}
			if (listNone != null)
			{
				listNone.text = shown == 0 && listItems.Count > 0 ? StudioText.Get("effects.list.none_found", ("search", listSearch.Trim())) : "";
				listNone.gameObject.SetActive(listNone.text.Length > 0);
			}
		}

		/// <summary>The size of the words on the list's Make a new one buttons.</summary>
		public const float NewButtonSize = 17f;

		/// <summary>How much narrower than the list a Make a new one button's words are: the card's and the button's padding, the list's scroll bar and the text's own margins, in canvas units (as laid out at 1920x1080).</summary>
		public const float NewButtonInset = 84f;

		/// <summary>The smallest the words on the list's Make a new one buttons get to keep each on one line.</summary>
		public const float NewButtonLeast = 13f;

		/// <summary>Sets the words of the Make a new one buttons one size for all, the largest from NewButtonSize down to NewButtonLeast at which every one keeps to one line in the list's width; when none does (a long translation), NewButtonSize, each wrapping alike.</summary>
		private static void OneSize(List<ThemedButton> buttons)
		{
			float room = ListWidth - NewButtonInset;
			for (float size = NewButtonSize; size >= NewButtonLeast; size -= 0.5f)
			{
				if (buttons.All(b => b.label.GetPreferredValues(b.label.text.Replace('\u00a0', ' '), 0f, 0f).x * size / b.label.fontSize <= room))
				{
					buttons.ForEach(b => b.label.fontSize = size);
					return;
				}
			}
		}

		/// <summary>One of the list's Make a new one buttons: as wide as the list, its words from its left edge, a short last word kept with the one before it, so the buttons line up and wrap alike.</summary>
		private ThemedButton NewButton(string text, Action click)
		{
			ThemedButton button = SentenceView.WrapChip(listBox, NameLines.LastWords(text), "text", click, NewButtonSize, true);
			button.label.alignment = TextAlignmentOptions.Left;
			button.name = "New: " + text;
			return button;
		}

		/// <summary>What a look is, in words ("Projectile from art", "Particle effect", "Variant of a game effect").</summary>
		public static string KindWords(LookKind kind, LookForm form)
		{
			switch (form)
			{
				case LookForm.Particles:
					return StudioText.Get("effects.kind.particles");
				case LookForm.Variant:
					return (kind == LookKind.Projectile ? StudioText.Get("effects.kind.variant_projectile") : StudioText.Get("effects.kind.variant_effect"));
				default:
					return (kind == LookKind.Projectile ? StudioText.Get("effects.kind.projectile") : StudioText.Get("effects.kind.effect"));
			}
		}

		private RectTransform ListItem(string name, string note, bool open, Action click)
		{
			Image face = Ui.Image(listBox, open ? "button_primary" : "button", null, "Look");
			ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
			button.targetGraphic = face;
			button.normalSprite = face.sprite;
			button.pressedSprite = StudioTheme.Current.SpriteOf(open ? "button_primary_pressed" : "button_pressed");
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
			words.padding = Ui.Pad(12, 12, 7, 12);
			words.childControlWidth = true;
			words.childControlHeight = true;
			words.childForceExpandWidth = true;
			words.childForceExpandHeight = false;
			Ui.Text(face.transform, name, 19f, true, open ? "onBackground" : "text");
			Ui.Text(face.transform, note, 15f, false, open ? "onBackground" : "muted");
			if (!open)
			{
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					click();
				});
			}
			return face.rectTransform;
		}

		/// <summary>The stage's card: the stage's picture, Play again, for an effect whether it shows on the caster as it casts or on the orc as it is hit, and a line saying what is shown (or why the game can't show it yet).</summary>
		private void LayStage(Transform parent)
		{
			VerticalLayoutGroup card = UiAnchors.Register("effects.stage", Ui.Card(parent, Ui.Pad(16, 16, 14, 14), 10f));
			Ui.Size(card, flexibleHeight: 1f).minHeight = StageLeast;
			RectTransform frame = Ui.Node("Stage frame", card.transform);
			Ui.Size(frame, flexibleWidth: 1f, flexibleHeight: 1f);
			Image backdrop = frame.gameObject.AddComponent<Image>();
			backdrop.color = StudioStage.Background;
			frame.gameObject.AddComponent<RectMask2D>();
			RawImage picture = Ui.Node("Stage", frame).gameObject.AddComponent<RawImage>();
			picture.texture = stage?.Stage != null ? stage.Stage.Texture : null;
			picture.color = stage?.Stage != null ? Color.white : StudioStage.Background;
			AspectRatioFitter fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
			fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
			fitter.aspectRatio = (float)EffectsStage.Width / EffectsStage.Height;
			if (stage?.Stage == null)
			{
				TextMeshProUGUI none = Ui.Text(frame, StudioText.Get("ability_screen.stage.none"), 20f, false, "onBackgroundMuted", TextAlignmentOptions.Center);
				Ui.Stretch(none.rectTransform, 20f, 20f, 20f, 20f);
			}
			FlowLayout controls = SentenceView.Flow(card.transform, "Stage controls");
			controls.wordGap = 10f;
			ThemedButton again = Ui.Button(controls.transform, StudioText.Get("effects.stage.play"), Replay, ButtonKind.Go);
			again.interactable = session != null;
			Ui.WhyDisabled(again, () => StudioText.Sentence(StudioText.Get("effects.why.nothing_open")));
			if (session != null && session.Kind == LookKind.Effect)
			{
				SentenceView.Chip(controls.transform, StudioText.Get("effects.stage.on_caster", ("caster", CasterName())), asCast ? "slotNumber" : "text", () => AsCast = true, 19f);
				SentenceView.Chip(controls.transform, StudioText.Get("effects.stage.on_hit"), asCast ? "text" : "slotNumber", () => AsCast = false, 19f);
			}
			SentenceView.Chip(controls.transform, slowMotion ? StudioText.Get("effects.stage.slow_on") : StudioText.Get("effects.stage.slow_off"), slowMotion ? "slotNumber" : "text", () => SlowMotion = !slowMotion, 19f);
			captionBox = (RectTransform)Ui.Column(card.transform, 2f, null, "Caption").transform;
			FillCaption();
		}

		/// <summary>What the stage shows, in words; for a projectile how long its own last flight took (EffectsStage.FlightOf; "Timing its flight…" until it has landed, the line's room kept so nothing moves); for a particle effect or variant the game Mod Studio runs on can't play yet, that it can't (its files are right and the game plays them once it can).</summary>
		private void FillCaption()
		{
			if (captionBox == null)
			{
				return;
			}
			RunSetupUi.Clear(captionBox);
			string caption;
			if (session == null)
			{
				caption = StudioText.Get("effects.stage.nothing");
			}
			else if (session.Kind == LookKind.Projectile)
			{
				caption = StudioText.Get("effects.stage.throws", ("caster", CasterName()), ("projectile", session.Shown));
			}
			else
			{
				caption = !asCast ? StudioText.Get("effects.stage.shows_hit", ("effect", session.Shown)) : stage != null && stage.StartedAtOnce ? StudioText.Get("effects.stage.shows_at_once", ("caster", CasterName()), ("effect", session.Shown)) : StudioText.Get("effects.stage.shows_cast", ("caster", CasterName()), ("effect", session.Shown));
			}
			Ui.Text(captionBox, caption, 18f, false, "text");
			flightShown = stage != null && session != null ? stage.FlightOf(session.Name) : -1f;
			if (session != null && session.Kind == LookKind.Projectile && stage?.Stage != null)
			{
				string flight = flightShown < 0f ? StudioText.Get("effects.stage.flight_timing") : slowMotion ? StudioText.Get("effects.stage.flight_slow", ("seconds", Seconds(flightShown))) : StudioText.Get("effects.stage.flight", ("seconds", Seconds(flightShown)));
				Ui.Text(captionBox, flight, 16f, false, "muted").name = "Flight time";
			}
			if (session != null && !CanShow(session.Form))
			{
				Ui.Text(captionBox, (session.Form == LookForm.Particles ? StudioText.Get("effects.stage.no_particles") : StudioText.Get("effects.stage.no_variants")), 16f, false, "muted");
			}
		}

		/// <summary>Whether the game Mod Studio runs on can show a look made this way on the stage.</summary>
		public static bool CanShow(LookForm form)
		{
			return form == LookForm.Sprite || form == LookForm.Particles && GameLooks.GameReadsParticles || form == LookForm.Variant && GameLooks.GameReadsVariants;
		}

		private string CasterName()
		{
			string id = stage?.Caster != null ? stage.Caster.Unit : casterId ?? AbilityCaster.Gerald;
			if (id == casterId && !string.IsNullOrWhiteSpace(casterName))
			{
				return casterName;
			}
			string name = null;
			if (content != null)
			{
				CatalogueUnit unit = content.Catalogue.Unit(id);
				name = unit != null ? content.Catalogue.Text(unit.nameKey) : null;
			}
			return string.IsNullOrWhiteSpace(name) ? StudioText.Get("effects.stage.caster") : name;
		}

		private void SessionChanged()
		{
			Changed(false);
		}

		/// <summary>A change couldn't be written: the look stays as it was, and a dialog says so and why (the files the computer wouldn't let Mod Studio change, and how to let it).</summary>
		private void SessionRefused(Exception problem)
		{
			ClosePopover();
			if (app != null && app.Page == this && session != null)
			{
				app.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("effects.change_failed_title", ("name", NameLine.Marker)), session.Shown, null, problem, modRoot));
			}
		}

		/// <summary>The look changed: the list, the settings and the caption laid out again and the stage played again on the next frames (a file write and the content's read go first).</summary>
		private void Changed(bool now)
		{
			if (settingsBox == null)
			{
				return;
			}
			FillSettings();
			FillList();
			FillCaption();
			OpenPopover?.Refresh?.Invoke();
			Relayout();
			replayIn = now ? 0 : 1;
		}

		/// <summary>Plays the look open on the stage again from the start.</summary>
		public void Replay()
		{
			if (stage == null || session == null)
			{
				return;
			}
			stage.HiddenLayers.Clear();
			if (session.Form == LookForm.Particles)
			{
				stage.HiddenLayers.AddRange(session.Hidden);
			}
			stage.Play(session.Name, session.Kind, asCast);
			FillCaption();
		}

		private void ClosePopover()
		{
			popover?.Close();
			popover = null;
			popoverChip = -1;
		}

		/// <summary>Use: hands the look open to whoever opened the screen.</summary>
		public void Use()
		{
			ClosePopover();
			onDone?.Invoke(session?.Name);
		}

		/// <summary>Back: to whoever opened the screen (given nothing), else the mod's page.</summary>
		public void Back()
		{
			ClosePopover();
			if (onDone != null)
			{
				onDone(null);
				return;
			}
			StudioMod mod = StudioMods.Read(modRoot);
			if (mod != null && app != null)
			{
				app.Show(new ModPage(mod));
			}
		}

		/// <summary>The layout went: when the screen was left, the stage goes too.</summary>
		private void Gone()
		{
			if (app == null || app.Page != this)
			{
				if (slowMotion)
				{
					slowMotion = false;
					Time.timeScale = 1f;
				}
				stage?.Close();
				if (session != null)
				{
					session.Changed -= SessionChanged;
					session.Refused -= SessionRefused;
				}
			}
		}
	}
}
