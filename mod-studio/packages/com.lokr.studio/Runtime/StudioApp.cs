using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The program: started in its own scene (Studio), it builds the window from the theme in the language in use (StudioText; a bar with the program's name, the page's title, the game link's status and the Settings button (the language among them), the page below it, dialogs over it; all laid out again when the language changes), opens the first page (the mods in the folder used last, else in a moddable copy of the game its Mods folder, else the choice of folder), starts telling of a newer release (UpdateNotice), links to the running game (Link, pumped each frame, with unsaved changes live in it: Live) and, with -capture DIR, takes a picture of each screen and quits (StudioCapture; the link isn't started then, so the bar says no game runs).</summary>
	public sealed class StudioApp : MonoBehaviour
	{
		/// <summary>The program's scene, the one its player starts in.</summary>
		public const string SceneName = "Studio";

		/// <summary>The program's name, as the bar, its hello to the game and its object give it; a product name, never translated.</summary>
		public const string ProgramName = "LoKR Mod Studio";

		/// <summary>The bar's height, in canvas units.</summary>
		public const float BarHeight = 76f;

		/// <summary>The space above the page's content, under the bar and the game link's strip, in canvas units.</summary>
		public const float PageTop = BarHeight + LinkBar.StripHeight + 24f;

		/// <summary>The page's margin on the left and right, in canvas units, keeping lines short enough to read across.</summary>
		public const float PageMargin = 150f;

		/// <summary>A dialog's width, in canvas units.</summary>
		public const float DialogWidth = 760f;

		/// <summary>The widest a page of lines to read gets (StudioPage.MostWidth), in canvas units: a little more than the page's width at Ui.Reference (1300), so a 1920x1080 window shows it as it always has and a larger canvas centres it.</summary>
		public const float ReadingWidth = 1400f;

		private RectTransform window;

		private RectTransform pageArea;

		private float rightClear;

		private RectTransform dialogLayer;

		private TextMeshProUGUI pageTitle;

		/// <summary>The page shown, or null before the first.</summary>
		public StudioPage Page { get; private set; }

		/// <summary>The dialog shown over the page, or null.</summary>
		public StudioPage Dialog { get; private set; }

		/// <summary>The link to the running game: made by BuildWindow on the port the command line names (-studio-port, else the default), or given before it (tests); started in Play mode by Start, stopped when the program goes.</summary>
		public GameLink Link { get; set; }

		/// <summary>Unsaved changes going live in the running game over Link (made by BuildWindow, ticked each frame).</summary>
		public LiveChanges Live { get; private set; }

		/// <summary>Talks to the game over another link from now on, its live changes too (Live made again over it); the window is laid out again so the bar follows it (captures with a stand-in game).</summary>
		public void UseLink(GameLink link)
		{
			Live?.Dispose();
			Link = link;
			Live = new LiveChanges(link);
			StudioText.Use(StudioText.Current.Code);
		}

		/// <summary>The link's status in the bar, made by BuildWindow.</summary>
		public LinkBar LinkBar { get; private set; }

		/// <summary>The bar's Settings button (a gear, when the theme has one), opening the settings (the language among them), made by BuildWindow.</summary>
		public ThemedButton SettingsButton { get; private set; }

		/// <summary>The layer the Game panel drops onto (over the page, under the dialogs), made by BuildWindow.</summary>
		public RectTransform GamePanelLayer { get; private set; }

		/// <summary>The layer dialogs are shown on (over the page and the Game panel), made by BuildWindow; hidden for a moment while Report a bug takes its picture of Mod Studio.</summary>
		public RectTransform DialogLayer => dialogLayer;

		/// <summary>Starts the program when its scene is the first loaded (the program's player), and never in the game's.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void StartInItsScene()
		{
			if (SceneManager.GetActiveScene().name == SceneName && FindObjectOfType<StudioApp>() == null)
			{
				new GameObject(ProgramName).AddComponent<StudioApp>();
			}
		}

		private void Awake()
		{
			gameObject.AddComponent<StudioFrames>();
			gameObject.AddComponent<ClickRescue>();
			gameObject.AddComponent<FocusClick>();
			FileDrop.Start(gameObject);
			Application.runInBackground = true;
			AbilityEditing.Open = request => AbilitySentenceScreen.Open(this, request.ModFolder, request.AbilityId, request.CasterUnit, request.Done);
			PlayTestOpening.Open = PlayTestDialog.Open;
			BuildWindow();
		}

		/// <summary>Builds the window once (Awake does, tests call it outside Play mode): a camera clearing to the theme's background, an event system (made unless one is there; its input StudioInput, through which FocusClick gives back the click that brings the window forward), the language's fonts given to the theme (StudioFonts), TMP's "…" closed up after a space (TidyEllipsis), the canvas (BuildCanvas) and the tooltip's (StudioTooltip), all under the program's object; from then on a change of language lays it out again, and a change to a mod's needs is said in the bar (ModNeeds.Said).</summary>
		public void BuildWindow()
		{
			if (pageArea != null)
			{
				return;
			}
			StudioTheme theme = StudioTheme.Current;
			StudioFonts.Apply(theme, StudioText.Current, StudioText.Available);
			TidyEllipsis.Hook();
			Camera view = new GameObject("Camera").AddComponent<Camera>();
			view.transform.SetParent(transform, false);
			view.clearFlags = CameraClearFlags.SolidColor;
			view.backgroundColor = theme.ColorOf("background");
			view.cullingMask = 0;
			view.orthographic = true;
			view.gameObject.AddComponent<AudioListener>();
			EventSystem events = EventSystem.current;
			if (events == null)
			{
				events = new GameObject("Event system", typeof(EventSystem), typeof(StandaloneInputModule)).GetComponent<EventSystem>();
				events.transform.SetParent(transform, false);
			}
			StudioInput input = StudioInput.On(events.gameObject);
			FocusClick focus = GetComponent<FocusClick>();
			if (focus != null)
			{
				focus.Use(input);
			}
			if (Link == null)
			{
				Link = new GameLink(GameLink.PortFrom(Environment.GetCommandLineArgs()));
			}
			Live = new LiveChanges(Link);
			BuildCanvas();
			TutorialOverlay.Attach(this);
			StudioTooltip.Attach(transform);
			StudioText.Changed += Relanguage;
			ModNeeds.Said += SayNeeds;
		}

		/// <summary>Says a change to a mod's needs (ModNeeds) in the bar.</summary>
		private void SayNeeds(string modRoot, string line)
		{
			if (this == null)
			{
				ModNeeds.Said -= SayNeeds;
				return;
			}
			LinkBar?.Say(line, false);
		}

		/// <summary>Builds the canvas in the language in use: the bar (the program's name, which is never translated, the page's title shortened with "…" when the bar is short of room, the game link's buttons, the Settings button), the game link's strip under it (the Game button), the page's area, the Game panel's layer and the dialogs' layer.</summary>
		private void BuildCanvas()
		{
			window = (RectTransform)Ui.Canvas("Window", 0).transform;
			window.SetParent(transform, false);
			Ui.Stretch(Ui.Fill(window, "background", 1f, "Background").rectTransform);
			Image bar = Ui.Fill(window, "shade", 0.35f, "Bar");
			RectTransform barRect = bar.rectTransform;
			barRect.anchorMin = new Vector2(0f, 1f);
			barRect.anchorMax = new Vector2(1f, 1f);
			barRect.pivot = new Vector2(0.5f, 1f);
			barRect.sizeDelta = new Vector2(0f, BarHeight);
			barRect.anchoredPosition = Vector2.zero;
			HorizontalLayoutGroup row = Ui.Row(barRect, 18f, Ui.Pad(48, 48, 0, 0));
			Ui.Stretch((RectTransform)row.transform);
			row.childControlHeight = false;
			TextMeshProUGUI name = Ui.Text(row.transform, ProgramName, 30f, true, "onBackground", TextAlignmentOptions.MidlineLeft);
			name.enableWordWrapping = false;
			Ui.Size(name).minWidth = name.preferredWidth;
			pageTitle = Ui.Text(row.transform, "", 24f, true, "onBackgroundMuted", TextAlignmentOptions.MidlineLeft);
			pageTitle.enableWordWrapping = false;
			pageTitle.overflowMode = TextOverflowModes.Ellipsis;
			pageTitle.enableAutoSizing = true;
			pageTitle.fontSizeMax = 24f;
			pageTitle.fontSizeMin = TitleLeast;
			Ui.Space(row.transform);
			Image strip = Ui.Fill(window, "shade", 0.18f, "Game link strip");
			RectTransform stripRect = strip.rectTransform;
			stripRect.anchorMin = new Vector2(0f, 1f);
			stripRect.anchorMax = new Vector2(1f, 1f);
			stripRect.pivot = new Vector2(0.5f, 1f);
			stripRect.sizeDelta = new Vector2(0f, LinkBar.StripHeight);
			stripRect.anchoredPosition = new Vector2(0f, -BarHeight);
			RectTransform stripRow = Ui.Stretch(Ui.Node("Strip row", stripRect), 48f, 0f, 48f, 0f);
			LinkBar = LinkBar.Build(row.transform, stripRow, this);
			TutorialOverlay.BarButton(row.transform, this);
			SettingsButton = UiAnchors.Register("bar.settings", Ui.Button(row.transform, StudioText.Get("settings.button"), () => ShowDialog(new SettingsDialog()), ButtonKind.Plain, 120f));
			Ui.ButtonIcon(SettingsButton, "icon_settings");
			RectTransform settingsRect = (RectTransform)SettingsButton.transform;
			settingsRect.sizeDelta = new Vector2(settingsRect.sizeDelta.x, LinkBar.ButtonHeight);
			pageArea = Ui.Stretch(Ui.Node("Page", window), PageMargin, PageTop, PageMargin, 32f);
			PlacePageArea();
			GamePanelLayer = Ui.Stretch(Ui.Node("Game panel layer", window));
			dialogLayer = Ui.Stretch(Ui.Node("Dialogs", window));
		}

		private void Start()
		{
			string capture = StudioCapture.Folder(Environment.GetCommandLineArgs());
			if (capture != null)
			{
				StartCoroutine(StudioCapture.Run(this, capture));
				return;
			}
			Link.Start();
			UpdateNotice.Begin(this);
			string folder = StudioSettings.ModsFolder;
			if (folder == null)
			{
				folder = ModsFolders.CopyMods();
				if (folder != null)
				{
					StudioSettings.ModsFolder = folder;
				}
			}
			Show(folder != null && Directory.Exists(folder) ? new ModsPage(folder) : (StudioPage)new FolderPage());
		}

		private void Update()
		{
			Link?.Pump();
			Live?.Tick();
			bool closedPopover = !FilePicker.HoldsKeys && Input.GetKeyDown(KeyCode.Escape) && Popover.CloseTop();
			if (Dialog != null && !FilePicker.HoldsKeys && !closedPopover)
			{
				DialogKeys.Keys(dialogLayer, CloseDialog);
			}
			DialogKeys.Remember();
			if (Input.GetKeyDown(KeyCode.Tab) && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt))
			{
				FieldTab.FromSelection(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
			}
		}

		private void OnDestroy()
		{
			StudioText.Changed -= Relanguage;
			ModNeeds.Said -= SayNeeds;
			Live?.Dispose();
			Link?.Stop();
		}

		/// <summary>The language changed: its fonts given to the theme, and the canvas built again with the page and any dialog shown laid out anew in it.</summary>
		private void Relanguage()
		{
			if (this == null || window == null)
			{
				StudioText.Changed -= Relanguage;
				return;
			}
			StudioFonts.Apply(StudioTheme.Current, StudioText.Current, StudioText.Available);
			StudioPage page = Page;
			StudioPage dialog = Dialog;
			GameObject old = window.gameObject;
			old.SetActive(false);
			if (Application.isPlaying)
			{
				Destroy(old);
			}
			else
			{
				DestroyImmediate(old);
			}
			Dialog = null;
			BuildCanvas();
			if (page != null)
			{
				Show(page);
			}
			if (dialog != null)
			{
				ShowDialog(dialog);
			}
		}

		/// <summary>Shows a page in place of the one shown, closing any dialog; a page with a MostWidth is laid out in a rectangle no wider than it, centred (WidthCap).</summary>
		public void Show(StudioPage page)
		{
			CloseDialog();
			Clear(pageArea);
			Page = page;
			pageTitle.text = page.Title;
			page.Build(page.MostWidth > 0f ? WidthCap.Make(pageArea, page.MostWidth, "Reading width") : pageArea, this);
			pageKeepsClear = rightClear > 0f && page.Docked(rightClear, dockPointed);
			PlacePageArea();
			LinkBar?.Refresh();
			StudioEvents.Raise("page.shown", ("page", page.GetType().Name));
		}

		private float dialogClear;

		private string dockPointed;

		private bool pageKeepsClear;

		/// <summary>The width of the column at the window's right edge the page keeps clear of (the tutorial's card docked there), in canvas units; 0 while there is none.</summary>
		public float RightClear => rightClear;

		/// <summary>The anchor id of the part the docked card's step points at (StudioPage.Docked), or null.</summary>
		public string DockPointed => dockPointed;

		/// <summary>The size the page's title in the bar shrinks to beside the bar's buttons (a longer language) before it ends in "…".</summary>
		public const float TitleLeast = 17f;

		/// <summary>The width of the column at the window's right edge a dialog keeps clear of (the tutorial's card docked beside it, DialogPlace), in canvas units; 0 while there is none.</summary>
		public float DialogClear => dialogClear;

		/// <summary>Keeps the page clear of a column this many canvas units wide at the window's right edge (0: none), its step pointing at the part of an anchor id: the page is told (StudioPage.Docked) and may keep it clear itself under a head of its own, else its area ends before the column, by as much more as the page reaches past its area (the workbench uses the window's width).</summary>
		public void KeepRightClear(float units, string pointed = null)
		{
			units = Mathf.Max(0f, units);
			pointed = units > 0f ? pointed : null;
			if (Mathf.Approximately(units, rightClear) && pointed == dockPointed)
			{
				return;
			}
			rightClear = units;
			dockPointed = pointed;
			pageKeepsClear = Page != null && Page.Docked(units, pointed) && units > 0f;
			PlacePageArea();
		}

		/// <summary>Keeps dialogs clear of a column this many canvas units wide at the window's right edge (0: none): each moves left of it, narrower when it must and can (DialogPlace).</summary>
		public void KeepDialogsClear(float units)
		{
			dialogClear = Mathf.Max(0f, units);
		}

		/// <summary>Sets the page's area's right edge: PageMargin in from the window's, or, unless the page keeps the column clear itself (StudioPage.Docked), far enough in that the page shown (as far as it reaches past its area) ends before the column kept clear.</summary>
		private void PlacePageArea()
		{
			if (pageArea == null)
			{
				return;
			}
			if (pageKeepsClear)
			{
				pageArea.offsetMax = new Vector2(-PageMargin, pageArea.offsetMax.y);
				return;
			}
			float reach = 0f;
			foreach (RectTransform child in pageArea)
			{
				if (child.gameObject.activeSelf && Mathf.Approximately(child.anchorMax.x, 1f))
				{
					reach = Mathf.Max(reach, child.offsetMax.x);
				}
			}
			float right = rightClear > 0f ? Mathf.Max(PageMargin, rightClear + reach) : PageMargin;
			pageArea.offsetMax = new Vector2(-right, pageArea.offsetMax.y);
		}

		/// <summary>Says the page's title in the bar again (after it changed, a rename).</summary>
		public void RefreshTitle()
		{
			if (Page != null && pageTitle != null)
			{
				pageTitle.text = Page.Title;
			}
		}

		/// <summary>Shows a dialog over the page, the page dimmed and out of reach until it closes, from the dialog's first frame (OverlayBlock; a click on the dimmed page, Esc or its Cancel closes it; Return presses its main button, DialogKeys): a panel of DialogWidth whose height fits what the dialog lays out in it (top to bottom), kept under the game link's strip when it fits (DialogPlace).</summary>
		public void ShowDialog(StudioPage dialog)
		{
			GamePanel.Of(this)?.Close();
			CloseDialog();
			Dialog = dialog;
			Image dim = Ui.Fill(dialogLayer, "shade", 0.6f, "Dim");
			OverlayBlock.On(Ui.Stretch(dim.rectTransform));
			dim.gameObject.AddComponent<Button>().onClick.AddListener(CloseDialog);
			Image panel = Ui.Image(dialogLayer, "panel", null, "Dialog");
			RectTransform rect = panel.rectTransform;
			rect.anchorMin = new Vector2(0.5f, 0.5f);
			rect.anchorMax = new Vector2(0.5f, 0.5f);
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = new Vector2(DialogWidth, 400f);
			VerticalLayoutGroup column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(36, 36, 30, 36);
			column.spacing = 12f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			ContentSizeFitter fit = panel.gameObject.AddComponent<ContentSizeFitter>();
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			panel.gameObject.AddComponent<DialogPlace>();
			dialog.Build(rect, this);
			StudioEvents.Raise("dialog.shown", ("dialog", dialog.GetType().Name));
		}

		/// <summary>Closes the dialog shown, if any.</summary>
		public void CloseDialog()
		{
			Clear(dialogLayer);
			Dialog = null;
		}

		/// <summary>Takes everything under a rectangle away (hidden now, destroyed at the frame's end; at once outside Play mode).</summary>
		private static void Clear(RectTransform rect)
		{
			for (int i = rect.childCount - 1; i >= 0; i--)
			{
				GameObject child = rect.GetChild(i).gameObject;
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
		}
	}
}
