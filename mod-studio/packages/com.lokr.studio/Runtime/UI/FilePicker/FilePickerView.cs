using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The program's own file picker, over everything on a canvas of its own: the use's title; back, up and a path bar to type into (a folder with a separator at its end opens, a name finds, Enter opens or picks, Tab completes); the places on the left (FilePlaces); the folder's entries with icons by kind, only those the use takes; a preview of what is selected (a picture and the animations found, for art); the filter in words, hidden files, Cancel and the main button. Keyboard: arrows, Page Up and Down, Enter, Backspace or Alt+Up for up, Alt+Left for back, Ctrl+L for the path bar, Ctrl+H for hidden files, Esc to cancel, typing to find.</summary>
	public sealed class FilePickerView : MonoBehaviour
	{
		/// <summary>The panel's width, in canvas units (wider by half the room a canvas has past Ui.Reference, UiScale.Spare).</summary>
		public const float Width = 1440f;

		/// <summary>The panel's height, in canvas units (taller by the room a canvas has past Ui.Reference, UiScale.Spare).</summary>
		public const float Height = 830f;

		/// <summary>A row's height in the list, in canvas units.</summary>
		public const float RowHeight = 46f;

		/// <summary>The places column's width, in canvas units.</summary>
		public const float PlacesWidth = 280f;

		/// <summary>The preview column's width, in canvas units.</summary>
		public const float PreviewWidth = 390f;

		/// <summary>The side of the preview's picture box, in canvas units.</summary>
		public const float PictureSide = 300f;

		/// <summary>The main button's width, in canvas units: fixed, so the foot doesn't move as its words change (a long name ends in "…").</summary>
		public const float UseWidth = 380f;

		/// <summary>How much narrower than the main button its words must be (its label's margins), in canvas units.</summary>
		public const float UseLabelInset = 32f;

		/// <summary>The height of the title row, where a problem is said (two lines of it), in canvas units.</summary>
		public const float TitleRowHeight = 52f;

		/// <summary>The most lines the preview's name takes under a picture before it ends in "…".</summary>
		public const int NameLinesBesidePicture = 3;

		/// <summary>The most lines the preview's name takes without a picture before it ends in "…".</summary>
		public const int NameLines = 5;

		private FileUse use;

		private Action<string, bool> picked;

		private Action cancelled;

		private FilePreviews previews;

		private TMP_InputField pathBar;

		private ThemedButton backButton;

		private ThemedButton upButton;

		private ThemedButton useButton;

		private TextMeshProUGUI problemText;

		private TextMeshProUGUI footText;

		private Image hiddenBox;

		private RectTransform placesContent;

		private readonly List<(FilePlace place, Image back)> placeRows = new List<(FilePlace, Image)>();

		private ScrollRect listScroll;

		private RectTransform listContent;

		private TextMeshProUGUI emptyText;

		private readonly List<FilePickerRow> rows = new List<FilePickerRow>();

		private RawImage picture;

		private Image kindIcon;

		private AspectRatioFitter pictureFit;

		private Texture2D pictureTexture;

		private TextMeshProUGUI previewName;

		private RectTransform previewLines;

		private string previewFor;

		private FilePreviewData preview;

		private int submittedFrame = -1;

		private bool caretToEnd;

		private int pendingScroll = -1;

		private bool typingNow;

		private bool closed;

		/// <summary>The picker's state.</summary>
		public FilePickerModel Model { get; private set; }

		/// <summary>The use picked for.</summary>
		public FileUse Use => use;

		/// <summary>The path bar.</summary>
		public TMP_InputField PathBar => pathBar;

		/// <summary>The main button.</summary>
		public ThemedButton UseButton => useButton;

		/// <summary>The places shown on the left.</summary>
		public List<FilePlace> Places { get; private set; } = new List<FilePlace>();

		/// <summary>The preview shown (null while reading or for nothing).</summary>
		public FilePreviewData Preview => preview;

		/// <summary>The preview's lines as shown.</summary>
		public IEnumerable<string> PreviewWords => previewLines == null ? Enumerable.Empty<string>() : previewLines.GetComponentsInChildren<TextMeshProUGUI>().Select(t => t.text);

		/// <summary>Opens the picker on a canvas under a parent for a use, at a folder, with these places; picked gets what the main button (or Enter, or a double click) hands back and whether the pick was a folder, cancelled is called on Cancel or Esc.</summary>
		public static FilePickerView Open(Transform parent, FileUse use, string home, string folder, List<FilePlace> places, Action<string, bool> picked, Action cancelled)
		{
			Canvas canvas = Ui.Canvas("File picker", 40);
			canvas.transform.SetParent(parent, false);
			FilePickerView view = canvas.gameObject.AddComponent<FilePickerView>();
			view.use = use;
			view.picked = picked;
			view.cancelled = cancelled;
			view.Places = places ?? new List<FilePlace>();
			view.previews = new FilePreviews(use.Previewer);
			view.Model = new FilePickerModel(use, home, folder, FilePickerSettings.ShowHidden);
			view.Model.FolderChanged += view.FolderChanged;
			view.Build((RectTransform)canvas.transform);
			view.FolderChanged();
			view.Refresh();
			if (view.Model.Selected != null)
			{
				view.ScrollTo(view.Model.Visible.IndexOf(view.Model.Selected));
			}
			return view;
		}

		private void Build(RectTransform root)
		{
			Image dim = Ui.Fill(root, "shade", 0.65f, "Dim");
			OverlayBlock.On(Ui.Stretch(dim.rectTransform));
			Image panel = Ui.Image(root, "panel", null, "Picker");
			RectTransform rect = panel.rectTransform;
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
			Vector2 spare = UiScale.Spare(root.rect.size);
			rect.sizeDelta = new Vector2(Width + spare.x / 2f, Height + spare.y);
			panel.gameObject.AddComponent<DialogPlace>().AcrossOnly = true;
			VerticalLayoutGroup column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
			column.padding = Ui.Pad(30, 30, 22, 26);
			column.spacing = 12f;
			column.childControlWidth = true;
			column.childControlHeight = true;
			column.childForceExpandWidth = true;
			column.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(rect, 20f, null, "Title row");
			top.childAlignment = TextAnchor.MiddleLeft;
			Ui.Size(top, height: TitleRowHeight).minHeight = TitleRowHeight;
			TextMeshProUGUI title = Ui.Text(top.transform, use.Title, 30f, true, "text", TextAlignmentOptions.MidlineLeft);
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(title, flexibleWidth: 0f).minWidth = Mathf.Min(title.preferredWidth, Width / 3f);
			problemText = Ui.Text(top.transform, "", 19f, false, "error", TextAlignmentOptions.MidlineRight);
			problemText.name = "Problem";
			TextLines.Cap(problemText, 2);
			problemText.alignment = TextAlignmentOptions.MidlineRight;
			Ui.Size(problemText, flexibleWidth: 1f).minWidth = 0f;
			HorizontalLayoutGroup bar = Ui.Row(rect, 10f);
			backButton = IconButton(bar.transform, "icon_back", () => { Model.Back(); Refresh(); });
			upButton = IconButton(bar.transform, "icon_up", () => { Model.Up(); Refresh(); });
			Ui.Tooltip(backButton, () => StudioText.Get("picker.back"));
			Ui.WhyDisabled(backButton, () => StudioText.Get("picker.why.no_back"));
			Ui.Tooltip(upButton, () => StudioText.Get("picker.up"));
			Ui.WhyDisabled(upButton, () => StudioText.Get("picker.why.top"));
			pathBar = Ui.TextField(bar.transform, StudioText.Get("picker.path_hint"), FilePaths.Shown(Model.Folder), Typed);
			pathBar.onFocusSelectAll = false;
			pathBar.restoreOriginalTextOnEscape = false;
			FieldTab.OwnTab(pathBar);
			pathBar.onSubmit.AddListener(Submitted);
			HorizontalLayoutGroup middle = Ui.Row(rect, 14f);
			middle.childForceExpandHeight = true;
			middle.childAlignment = TextAnchor.UpperLeft;
			Ui.Size(middle, flexibleHeight: 1f);
			BuildPlaces(middle.transform);
			BuildList(middle.transform);
			BuildPreview(middle.transform);
			HorizontalLayoutGroup foot = Ui.Row(rect, 14f);
			BuildHiddenToggle(foot.transform);
			Ui.Space(foot.transform);
			Ui.Button(foot.transform, StudioText.Get("common.cancel"), Cancel, ButtonKind.Plain, 170f);
			useButton = Ui.Button(foot.transform, StudioText.Get("picker.use"), Choose, ButtonKind.Primary, UseWidth);
			LayoutElement useSize = useButton.GetComponent<LayoutElement>();
			useSize.preferredWidth = UseWidth;
			useSize.minWidth = UseWidth;
			useButton.label.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Tooltip(useButton, () => UseWords() != useButton.label.text ? UseWords() : null);
			Ui.WhyDisabled(useButton, UseWhyOff);
			LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
		}

		private ThemedButton IconButton(Transform parent, string icon, Action click)
		{
			ThemedButton button = Ui.Button(parent, "", click, ButtonKind.Plain, 56f);
			Image picture = Ui.Image(button.transform, icon, StudioTheme.Current.ColorOf("text"), "Icon");
			picture.raycastTarget = false;
			RectTransform at = picture.rectTransform;
			at.anchorMin = at.anchorMax = at.pivot = new Vector2(0.5f, 0.5f);
			at.sizeDelta = new Vector2(26f, 26f);
			at.anchoredPosition = new Vector2(0f, 2f);
			return button;
		}

		private void BuildPlaces(Transform parent)
		{
			RectTransform column = Ui.Node("Places", parent);
			Ui.Size(column, PlacesWidth, flexibleHeight: 1f).minWidth = PlacesWidth;
			ScrollRect list = Ui.List(column, out placesContent, 2f);
			Ui.Stretch((RectTransform)list.transform);
			FilePlaceKind? section = null;
			foreach (FilePlace place in Places)
			{
				FilePlaceKind group = place.Kind == FilePlaceKind.Recent ? FilePlaceKind.Recent : place.Kind == FilePlaceKind.Drive || place.Kind == FilePlaceKind.Computer ? FilePlaceKind.Drive : FilePlaceKind.Home;
				if (section != null && section != group || section == null && group != FilePlaceKind.Home)
				{
					TextMeshProUGUI heading = Ui.Text(placesContent, group == FilePlaceKind.Recent ? StudioText.Get("picker.places.recent") : StudioText.Get("picker.places.drives"), 17f, true, "muted");
					heading.margin = new Vector4(10f, 10f, 0f, 2f);
				}
				section = group;
				placeRows.Add((place, PlaceRow(place)));
			}
		}

		private Image PlaceRow(FilePlace place)
		{
			Image back = Ui.Fill(placesContent, "accent", 0f, "Place");
			Ui.Size(back, height: 42f);
			Image icon = Ui.Image(back.transform, place.Icon, StudioTheme.Current.ColorOf("iconPlace"), "Icon");
			icon.raycastTarget = false;
			RectTransform at = icon.rectTransform;
			at.anchorMin = at.anchorMax = new Vector2(0f, 0.5f);
			at.pivot = new Vector2(0f, 0.5f);
			at.sizeDelta = new Vector2(24f, 24f);
			at.anchoredPosition = new Vector2(12f, 0f);
			TextMeshProUGUI label = Ui.Text(back.transform, PlaceName(place), 20f, false, "text", TextAlignmentOptions.MidlineLeft);
			label.enableWordWrapping = false;
			label.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Stretch(label.rectTransform, 46f, 0f, 8f, 0f);
			Button button = back.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			FilePlace chosen = place;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				GoPlace(chosen);
			});
			return back;
		}

		/// <summary>A place's name in words: its kind's, a recent folder's own name, a drive's label with its root.</summary>
		public static string PlaceName(FilePlace place)
		{
			switch (place.Kind)
			{
				case FilePlaceKind.Home: return StudioText.Get("picker.place.home");
				case FilePlaceKind.Desktop: return StudioText.Get("picker.place.desktop");
				case FilePlaceKind.Documents: return StudioText.Get("picker.place.documents");
				case FilePlaceKind.Downloads: return StudioText.Get("picker.place.downloads");
				case FilePlaceKind.Pictures: return StudioText.Get("picker.place.pictures");
				case FilePlaceKind.ModsFolder: return StudioText.Get("picker.place.mods_folder");
				case FilePlaceKind.Mod: return StudioText.Get("picker.place.mod");
				case FilePlaceKind.Computer: return StudioText.Get("picker.place.computer");
				case FilePlaceKind.Drive: return string.IsNullOrEmpty(place.Label) ? FilePaths.Name(place.Folder) : StudioText.Get("picker.place.drive", ("label", place.Label), ("drive", place.Folder));
				default: return FilePaths.Name(place.Folder);
			}
		}

		private void BuildList(Transform parent)
		{
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(6, 6, 6, 6), 4f);
			Ui.Size(card, flexibleWidth: 1f, flexibleHeight: 1f);
			listScroll = Ui.List(card.transform, out listContent, 0f);
			Ui.Size(listScroll, flexibleHeight: 1f);
			footText = Ui.Text(card.transform, "", 17f, false, "muted");
			footText.margin = new Vector4(12f, 4f, 12f, 2f);
			DestroyImmediate(listContent.GetComponent<ContentSizeFitter>());
			DestroyImmediate(listContent.GetComponent<VerticalLayoutGroup>());
			listScroll.onValueChanged.AddListener(position => Fill());
			emptyText = Ui.Text(listScroll.transform, "", 20f, false, "muted", TextAlignmentOptions.Top);
			Ui.Stretch(emptyText.rectTransform, 20f, 30f, 20f, 20f);
		}

		private void BuildPreview(Transform parent)
		{
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(18, 18, 16, 16), 8f);
			Ui.Size(card, PreviewWidth, flexibleWidth: 0f, flexibleHeight: 1f).minWidth = PreviewWidth;
			Image box = Ui.Fill(card.transform, "shade", 0.08f, "Picture box");
			Ui.Size(box, height: PictureSide);
			box.gameObject.SetActive(use.Pictures);
			kindIcon = Ui.Image(box.transform, "icon_file", null, "Kind icon");
			kindIcon.raycastTarget = false;
			RectTransform at = kindIcon.rectTransform;
			at.anchorMin = at.anchorMax = at.pivot = new Vector2(0.5f, 0.5f);
			at.sizeDelta = new Vector2(80f, 80f);
			kindIcon.gameObject.SetActive(false);
			picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(box.transform, false);
			picture.raycastTarget = false;
			Ui.Stretch(picture.rectTransform, 10f, 10f, 10f, 10f);
			pictureFit = picture.gameObject.AddComponent<AspectRatioFitter>();
			pictureFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
			picture.gameObject.SetActive(false);
			previewName = Ui.Text(card.transform, "", 22f, true);
			previewName.name = "Preview name";
			TextLines.Cap(previewName, use.Pictures ? NameLinesBesidePicture : NameLines);
			previewLines = (RectTransform)Ui.Column(card.transform, 6f, null, "Lines").transform;
		}

		private void BuildHiddenToggle(Transform parent)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f);
			hiddenBox = Ui.Image(row.transform, Model.ShowHidden ? "check_on" : "check_off", null, "Check");
			LayoutElement boxSize = Ui.Size(hiddenBox, 26f, 26f);
			boxSize.minWidth = 26f;
			boxSize.minHeight = 26f;
			TextMeshProUGUI text = Ui.Text(row.transform, StudioText.Get("picker.show_hidden"), 18f, false, "text", TextAlignmentOptions.MidlineLeft);
			text.enableWordWrapping = false;
			Ui.Size(text).minWidth = text.preferredWidth;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("switch");
				ToggleHidden();
			});
		}

		/// <summary>Shows or hides hidden files and folders, remembered for next time.</summary>
		public void ToggleHidden()
		{
			Model.ShowHidden = !Model.ShowHidden;
			FilePickerSettings.ShowHidden = Model.ShowHidden;
			hiddenBox.sprite = StudioTheme.Current.SpriteOf(Model.ShowHidden ? "check_on" : "check_off");
			Refresh();
		}

		/// <summary>Opens a place's folder.</summary>
		public void GoPlace(FilePlace place)
		{
			Model.Go(place.Folder);
			Refresh();
		}

		/// <summary>Opens a folder (as typed or clicked).</summary>
		public void Go(string folder)
		{
			Model.Go(folder);
			Refresh();
		}

		/// <summary>Selects an entry (a click on its row).</summary>
		public void Select(FileEntry entry)
		{
			Model.Select(entry);
			Refresh();
		}

		/// <summary>Opens an entry (a double click, or Enter): a folder is shown, a file the use takes is picked.</summary>
		public void OpenEntry(FileEntry entry)
		{
			string result = Model.Open(entry);
			if (result != null)
			{
				Finish(result, entry.Path, false);
				return;
			}
			Refresh();
		}

		/// <summary>The main button: picks Target when the use takes it and its preview doesn't refuse it.</summary>
		public void Choose()
		{
			string result = Model.Result;
			if (result == null || Refused())
			{
				return;
			}
			Finish(result, Model.Target, Model.TargetIsFolder);
		}

		/// <summary>Closes without a pick, remembering the folder shown for this use.</summary>
		public void Cancel()
		{
			if (closed)
			{
				return;
			}
			FilePickerSettings.Showed(use.Id, Model.Folder);
			Close();
			cancelled?.Invoke();
		}

		private void Finish(string result, string target, bool folder)
		{
			if (closed)
			{
				return;
			}
			Close();
			picked?.Invoke(result, folder || Directory.Exists(result));
		}

		private void Close()
		{
			closed = true;
			previews?.Dispose();
			if (pictureTexture != null)
			{
				DestroyImmediate(pictureTexture);
				pictureTexture = null;
			}
			gameObject.SetActive(false);
			if (Application.isPlaying)
			{
				Destroy(gameObject);
			}
			else
			{
				DestroyImmediate(gameObject);
			}
		}

		private void OnDestroy()
		{
			previews?.Dispose();
			if (pictureTexture != null)
			{
				DestroyImmediate(pictureTexture);
			}
		}

		private void Typed(string text)
		{
			if (pathBar == null)
			{
				return;
			}
			typingNow = true;
			try
			{
				Model.Type(text);
			}
			finally
			{
				typingNow = false;
			}
			Refresh(false);
			if (Model.Selected != null)
			{
				ScrollTo(Model.Visible.IndexOf(Model.Selected));
			}
		}

		/// <summary>Types into the path bar as the modder does (tests, captures).</summary>
		public void Type(string text)
		{
			pathBar.text = text;
		}

		private void Submitted(string text)
		{
			submittedFrame = Time.frameCount;
			Submit(text);
		}

		/// <summary>Enter in the path bar: opens or picks what is typed or selected.</summary>
		public void Submit(string text)
		{
			string before = Model.Folder;
			string result = Model.Submit(text);
			if (result != null)
			{
				bool folder = Directory.Exists(result) || result == Model.NewFolder;
				Finish(result, Model.Target ?? result, folder);
				return;
			}
			Refresh();
			if (Application.isPlaying && !FilePaths.Same(before, Model.Folder))
			{
				FocusPathBar(true);
			}
		}

		private void FolderChanged()
		{
			if (pathBar != null && !typingNow)
			{
				pathBar.SetTextWithoutNotify(FilePaths.Shown(Model.Folder));
				caretToEnd = pathBar.isFocused;
			}
			if (listContent != null)
			{
				listContent.anchoredPosition = Vector2.zero;
			}
		}

		/// <summary>Shows the model as it is now: the path bar (unless typing: pathText false), back and up, the problem, the list and the places' highlight, the main button's words and state, the foot line, the preview.</summary>
		public void Refresh(bool pathText = true)
		{
			if (closed)
			{
				return;
			}
			if (pathText && !pathBar.isFocused)
			{
				pathBar.SetTextWithoutNotify(FilePaths.Shown(Model.Folder));
			}
			SetIcon(backButton, Model.CanGoBack);
			SetIcon(upButton, Model.CanGoUp);
			problemText.text = ProblemWords() ?? "";
			foreach ((FilePlace place, Image back) in placeRows)
			{
				Color tint = StudioTheme.Current.ColorOf("accent");
				tint.a = FilePaths.Same(place.Folder, Model.Folder) ? 0.28f : 0f;
				back.color = tint;
			}
			listContent.sizeDelta = new Vector2(0f, Model.Visible.Count * RowHeight);
			emptyText.text = EmptyWords() ?? "";
			emptyText.gameObject.SetActive(Model.Visible.Count == 0);
			Fill();
			ShowPreview();
			RefreshUseButton();
			footText.text = FootWords();
		}

		private static void SetIcon(ThemedButton button, bool on)
		{
			button.interactable = on;
			Image icon = button.transform.Find("Icon")?.GetComponent<Image>();
			if (icon != null)
			{
				Color tint = StudioTheme.Current.ColorOf(on ? "text" : "disabledText");
				tint.a = on ? 1f : 0.55f;
				icon.color = tint;
			}
		}

		/// <summary>The main button's words, naming what it picks: "Use “walk”" (a PNG frame's folder for art), "Make “My mods” and use it" for a new folder, plain "Use" when it can pick nothing.</summary>
		public string UseWords()
		{
			return UseWords(null, 0f);
		}

		/// <summary>The main button's words with the name in them shortened with "…" (inside its quotes) so the words fit a width in a label's font and size (the whole words when no label is given).</summary>
		public string UseWords(TMP_Text label, float width)
		{
			string result = Model.Result;
			if (result == null)
			{
				return StudioText.Get("picker.use");
			}
			if (Model.NewFolder != null && Model.Selected == null)
			{
				return NameLine.Fit(label, width, FilePaths.Name(Model.NewFolder), shown => StudioText.Get("picker.use_new_folder", ("name", shown)));
			}
			return NameLine.Fit(label, width, FilePaths.Name(result), shown => StudioText.Get("picker.use_named", ("name", shown)));
		}

		/// <summary>Why the main button is off: nothing it can pick is picked (a file, a folder, or either, as the use takes), or the preview's own words on why what is picked can't be used; null while it is on.</summary>
		public string UseWhyOff()
		{
			if (Model.Result == null)
			{
				return use.Kind == FilePickKind.Folder ? StudioText.Get("picker.why.pick_folder") : use.Kind == FilePickKind.File ? StudioText.Get("picker.why.pick_file") : StudioText.Get("picker.why.pick_either");
			}
			if (Refused())
			{
				string said = string.Join(" ", use.Previewer.Words(preview).Where(line => line.color == "error").Select(line => line.text));
				return said.Length > 0 ? said : StudioText.Get("picker.why.cant_use");
			}
			return null;
		}

		private void RefreshUseButton()
		{
			useButton.label.text = UseWords(useButton.label, UseWidth - UseLabelInset);
			useButton.interactable = Model.Result != null && !Refused();
		}

		private bool Refused()
		{
			return use.Previewer != null && preview != null && previewFor == Model.Target && use.Previewer.Refuses(preview);
		}

		private string ProblemWords()
		{
			switch (Model.Problem)
			{
				case FilePickerProblem.CantOpen: return StudioText.Get("picker.problem.cant_open", ("folder", Model.ProblemAbout), ("why", Model.ProblemWhy ?? ""));
				case FilePickerProblem.NotFound: return StudioText.Get("picker.problem.not_found", ("name", Model.ProblemAbout), ("folder", FilePaths.Name(Model.ProblemIn ?? Model.Folder)));
				case FilePickerProblem.NotTaken: return StudioText.Get("picker.problem.not_taken", ("name", Model.ProblemAbout), ("filter", use.FilterWords));
				case FilePickerProblem.NotAPath: return StudioText.Get("picker.problem.not_a_path");
				default: return null;
			}
		}

		private string EmptyWords()
		{
			if (Model.Listing?.Error != null)
			{
				return null;
			}
			if (Model.Filter.Length > 0)
			{
				return Model.NewFolder != null ? StudioText.Get("picker.empty.new_folder", ("name", Model.Filter)) : StudioText.Get("picker.empty.no_match", ("name", Model.Filter));
			}
			return use.TakesFiles ? StudioText.Get("picker.empty.nothing") : StudioText.Get("picker.empty.no_folders");
		}

		private string FootWords()
		{
			List<string> parts = new List<string> { use.FilterWords };
			FileListing listing = Model.Listing;
			if (listing != null && Model.Filter.Length > 0 && Model.NewFolder == null)
			{
				parts.Add(StudioText.Get("picker.foot.filter", ("name", Model.Filter), ("shown", Model.Visible.Count), ("total", listing.Entries.Count)));
			}
			else if (listing != null)
			{
				if (listing.Others > 0)
				{
					parts.Add(use.OthersWords(listing.Others));
				}
				if (listing.Hidden > 0)
				{
					parts.Add(StudioText.Plural("picker.foot.hidden", listing.Hidden));
				}
				if (listing.Cut > 0)
				{
					parts.Add(StudioText.Plural("picker.foot.cut", listing.Cut));
				}
			}
			return string.Join(StudioText.Get("picker.foot.separator"), parts);
		}

		private void Fill()
		{
			if (listContent == null)
			{
				return;
			}
			float top = Mathf.Max(0f, listContent.anchoredPosition.y);
			float shown = ((RectTransform)listScroll.viewport).rect.height;
			if (shown <= 1f)
			{
				shown = Height;
			}
			int first = Mathf.Max(0, Mathf.FloorToInt(top / RowHeight));
			int count = Mathf.Min(Model.Visible.Count - first, Mathf.CeilToInt(shown / RowHeight) + 1);
			while (rows.Count < count)
			{
				rows.Add(FilePickerRow.Make(listContent, this));
			}
			for (int i = 0; i < rows.Count; i++)
			{
				if (i < count)
				{
					int index = first + i;
					FileEntry entry = Model.Visible[index];
					rows[i].Show(entry, index, entry == Model.Selected, Detail(entry));
				}
				else
				{
					rows[i].gameObject.SetActive(false);
				}
			}
		}

		private static string Detail(FileEntry entry)
		{
			if (entry.IsFolder)
			{
				return "";
			}
			if (entry.Size < 1024)
			{
				return StudioText.Get("picker.size.bytes", ("size", entry.Size.ToString(CultureInfo.InvariantCulture)));
			}
			if (entry.Size < 1024 * 1024)
			{
				return StudioText.Get("picker.size.kb", ("size", (entry.Size / 1024).ToString(CultureInfo.InvariantCulture)));
			}
			return StudioText.Get("picker.size.mb", ("size", (entry.Size / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture)));
		}

		/// <summary>Scrolls the list so an entry's row is in view.</summary>
		public void ScrollTo(int index)
		{
			if (index < 0 || listContent == null)
			{
				return;
			}
			float shown = ((RectTransform)listScroll.viewport).rect.height;
			if (shown <= 1f)
			{
				pendingScroll = index;
				return;
			}
			pendingScroll = -1;
			float top = listContent.anchoredPosition.y;
			float rowTop = index * RowHeight;
			if (rowTop < top)
			{
				top = rowTop;
			}
			else if (rowTop + RowHeight > top + shown)
			{
				top = rowTop + RowHeight - shown;
			}
			listContent.anchoredPosition = new Vector2(0f, Mathf.Max(0f, top));
			Fill();
		}

		private void ShowPreview()
		{
			string target = Model.Target;
			if (target == previewFor)
			{
				return;
			}
			previewFor = target;
			preview = null;
			if (target == null)
			{
				ShowPicture(null);
				ShowKind(null);
				previewName.text = "";
				SetLines(new List<(string, string)>());
				return;
			}
			bool folder = Model.TargetIsFolder;
			previewName.text = Model.NewFolder != null && Model.Selected == null ? Model.Filter : FilePaths.Name(target);
			FilePreviewData known = previews.Ask(target, folder);
			if (known != null)
			{
				Apply(known);
				return;
			}
			ShowPicture(null);
			ShowKind(FileKinds.Of(target, folder));
			List<(string, string)> lines = new List<(string, string)> { (FilePreviews.KindWords(FileKinds.Of(target, folder)), "muted") };
			if (use.Previewer != null)
			{
				lines.Add((StudioText.Get("picker.preview.reading"), "muted"));
			}
			SetLines(lines);
		}

		private void Apply(FilePreviewData data)
		{
			preview = data;
			ShowPicture(data.Picture);
			ShowKind(data.Picture == null ? data.Kind : (FileKind?)null);
			SetLines(use.Previewer?.Words(data) ?? new List<(string, string)> { (FilePreviews.KindWords(data.Kind), "muted") });
			RefreshUseButton();
		}

		private void ShowPicture(Lokr.Studio.Art.ArtImage image)
		{
			if (pictureTexture != null)
			{
				DestroyImmediate(pictureTexture);
				pictureTexture = null;
			}
			if (image == null || image.Width <= 0 || image.Height <= 0)
			{
				picture.gameObject.SetActive(false);
				return;
			}
			pictureTexture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false);
			pictureTexture.wrapMode = TextureWrapMode.Clamp;
			pictureTexture.filterMode = Mathf.Max(image.Width, image.Height) <= 160 ? FilterMode.Point : FilterMode.Bilinear;
			pictureTexture.LoadRawTextureData(image.Rgba);
			pictureTexture.Apply(false, true);
			picture.texture = pictureTexture;
			pictureFit.aspectRatio = image.Width / (float)image.Height;
			picture.gameObject.SetActive(true);
		}

		/// <summary>Shows a kind's icon large in the picture box (for what has no picture), or hides it (null).</summary>
		private void ShowKind(FileKind? kind)
		{
			kindIcon.gameObject.SetActive(kind != null);
			if (kind != null)
			{
				kindIcon.sprite = StudioTheme.Current.SpriteOf(FileKinds.Icon(kind.Value));
				Color tint = StudioTheme.Current.ColorOf(FileKinds.Color(kind.Value));
				tint.a = 0.85f;
				kindIcon.color = tint;
			}
		}

		private void SetLines(List<(string text, string color)> lines)
		{
			for (int i = previewLines.childCount - 1; i >= 0; i--)
			{
				GameObject child = previewLines.GetChild(i).gameObject;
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
			foreach ((string text, string color) in lines)
			{
				Ui.Text(previewLines, text, 18f, false, color);
			}
		}

		/// <summary>Hands finished previews to the view (each frame; tests call it after waiting).</summary>
		public void PumpPreviews()
		{
			if (previews == null)
			{
				return;
			}
			foreach (FilePreviewData data in previews.Pump())
			{
				if (!closed && data.Path == previewFor && preview == null)
				{
					Apply(data);
				}
			}
		}

		/// <summary>Waits for the preview being read (tests, captures), at most a time in milliseconds, and shows it.</summary>
		public bool WaitForPreview(int milliseconds)
		{
			bool done = previews == null || previews.Wait(milliseconds);
			PumpPreviews();
			return done;
		}

		private void FocusPathBar(bool caretAtEnd)
		{
			if (EventSystem.current != null)
			{
				EventSystem.current.SetSelectedGameObject(pathBar.gameObject);
			}
			pathBar.ActivateInputField();
			caretToEnd = caretAtEnd;
		}

		private void Update()
		{
			if (closed)
			{
				return;
			}
			PumpPreviews();
			bool typing = pathBar.isFocused;
			bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
			bool control = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
			if (Input.GetKeyDown(KeyCode.Escape))
			{
				Cancel();
				return;
			}
			if (alt && Input.GetKeyDown(KeyCode.LeftArrow))
			{
				Model.Back();
				Refresh();
				return;
			}
			if (alt && Input.GetKeyDown(KeyCode.UpArrow) || !typing && Input.GetKeyDown(KeyCode.Backspace))
			{
				Model.Up();
				Refresh();
				return;
			}
			int move = Input.GetKeyDown(KeyCode.UpArrow) ? -1 : Input.GetKeyDown(KeyCode.DownArrow) ? 1 : 0;
			int page = Mathf.Max(1, Mathf.FloorToInt(((RectTransform)listScroll.viewport).rect.height / RowHeight) - 1);
			move += Input.GetKeyDown(KeyCode.PageUp) ? -page : Input.GetKeyDown(KeyCode.PageDown) ? page : 0;
			if (!typing && Input.GetKeyDown(KeyCode.Home))
			{
				move = -Model.Visible.Count;
			}
			if (!typing && Input.GetKeyDown(KeyCode.End))
			{
				move = Model.Visible.Count;
			}
			if (move != 0)
			{
				Model.Move(move);
				Refresh(false);
				ScrollTo(Model.Visible.IndexOf(Model.Selected));
				caretToEnd = typing;
				return;
			}
			if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && !typing && submittedFrame != Time.frameCount)
			{
				if (Model.Selected != null)
				{
					OpenEntry(Model.Selected);
				}
				else
				{
					Choose();
				}
				return;
			}
			if (control && Input.GetKeyDown(KeyCode.L))
			{
				pathBar.onFocusSelectAll = true;
				FocusPathBar(false);
				return;
			}
			if (control && Input.GetKeyDown(KeyCode.H))
			{
				ToggleHidden();
				return;
			}
			if (typing && Input.GetKeyDown(KeyCode.Tab))
			{
				string completed = Model.Complete();
				if (completed != null)
				{
					pathBar.text = completed;
					caretToEnd = true;
				}
				return;
			}
			if (!typing && !control && !alt)
			{
				string typed = new string(Input.inputString.Where(c => !char.IsControl(c)).ToArray());
				if (typed.Length > 0)
				{
					pathBar.onFocusSelectAll = false;
					pathBar.text = FilePaths.Shown(Model.Folder) + typed;
					FocusPathBar(true);
				}
			}
		}

		private void LateUpdate()
		{
			if (!closed && pendingScroll >= 0)
			{
				ScrollTo(pendingScroll);
			}
			if (closed || !caretToEnd || !pathBar.isFocused)
			{
				return;
			}
			pathBar.MoveTextEnd(false);
			caretToEnd = false;
		}
	}

	/// <summary>A row of the picker's list, reused as the list scrolls: its kind's icon, its name, and its size or (a folder) an arrow; a click selects, a double click or a click on a folder's arrow opens.</summary>
	public sealed class FilePickerRow : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
	{
		private FilePickerView view;

		private Image back;

		private Image icon;

		private TextMeshProUGUI nameText;

		private TextMeshProUGUI detailText;

		private Image opener;

		private bool selected;

		private bool hovered;

		/// <summary>The entry shown.</summary>
		public FileEntry Entry { get; private set; }

		/// <summary>The row's name as shown.</summary>
		public string Shown => nameText.text;

		/// <summary>A row in the list's content, for a view.</summary>
		public static FilePickerRow Make(RectTransform content, FilePickerView view)
		{
			Image back = Ui.Fill(content, "accent", 0f, "Row");
			RectTransform rect = back.rectTransform;
			rect.anchorMin = new Vector2(0f, 1f);
			rect.anchorMax = new Vector2(1f, 1f);
			rect.pivot = new Vector2(0.5f, 1f);
			rect.sizeDelta = new Vector2(0f, FilePickerView.RowHeight);
			FilePickerRow row = back.gameObject.AddComponent<FilePickerRow>();
			row.view = view;
			row.back = back;
			row.icon = Ui.Image(rect, "icon_file", null, "Icon");
			row.icon.raycastTarget = false;
			RectTransform at = row.icon.rectTransform;
			at.anchorMin = at.anchorMax = new Vector2(0f, 0.5f);
			at.pivot = new Vector2(0f, 0.5f);
			at.sizeDelta = new Vector2(28f, 28f);
			at.anchoredPosition = new Vector2(14f, 0f);
			row.nameText = Ui.Text(rect, "", 20f, false, "text", TextAlignmentOptions.MidlineLeft);
			row.nameText.enableWordWrapping = false;
			row.nameText.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Stretch(row.nameText.rectTransform, 56f, 0f, 120f, 0f);
			row.opener = Ui.Image(rect, "arrow_right", StudioTheme.Current.ColorOf("muted"), "Open");
			RectTransform opener = row.opener.rectTransform;
			opener.anchorMin = opener.anchorMax = new Vector2(1f, 0.5f);
			opener.pivot = new Vector2(1f, 0.5f);
			opener.sizeDelta = new Vector2(22f, 22f);
			opener.anchoredPosition = new Vector2(-16f, 0f);
			row.detailText = Ui.Text(rect, "", 17f, false, "muted", TextAlignmentOptions.MidlineRight);
			row.detailText.enableWordWrapping = false;
			RectTransform detail = row.detailText.rectTransform;
			detail.anchorMin = new Vector2(1f, 0f);
			detail.anchorMax = new Vector2(1f, 1f);
			detail.pivot = new Vector2(1f, 0.5f);
			detail.sizeDelta = new Vector2(110f, 0f);
			detail.anchoredPosition = new Vector2(-14f, 0f);
			return row;
		}

		/// <summary>Shows an entry at its place in the list.</summary>
		public void Show(FileEntry entry, int index, bool isSelected, string detail)
		{
			gameObject.SetActive(true);
			Entry = entry;
			selected = isSelected;
			((RectTransform)transform).anchoredPosition = new Vector2(0f, -index * FilePickerView.RowHeight);
			icon.sprite = StudioTheme.Current.SpriteOf(FileKinds.Icon(entry.Kind));
			Color tint = StudioTheme.Current.ColorOf(FileKinds.Color(entry.Kind));
			tint.a = entry.Hidden ? 0.55f : 1f;
			icon.color = tint;
			nameText.text = entry.Name;
			nameText.color = StudioTheme.Current.ColorOf(entry.Hidden ? "muted" : "text");
			detailText.text = detail;
			opener.gameObject.SetActive(entry.IsFolder);
			Tint();
		}

		private void Tint()
		{
			Color color = StudioTheme.Current.ColorOf("accent");
			color.a = selected ? 0.3f : hovered ? 0.1f : 0f;
			back.color = color;
		}

		/// <summary>A click selects the entry, a double click opens it.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (Entry == null || eventData.button != PointerEventData.InputButton.Left)
			{
				return;
			}
			bool onOpener = Entry.IsFolder && RectTransformUtility.RectangleContainsScreenPoint(opener.rectTransform, eventData.position, eventData.pressEventCamera);
			if (eventData.clickCount >= 2 || onOpener)
			{
				view.OpenEntry(Entry);
			}
			else
			{
				view.Select(Entry);
			}
		}

		/// <summary>Hover lightens the row.</summary>
		public void OnPointerEnter(PointerEventData eventData)
		{
			hovered = true;
			Tint();
		}

		/// <summary>Leaving it ends the hover.</summary>
		public void OnPointerExit(PointerEventData eventData)
		{
			hovered = false;
			Tint();
		}
	}
}
