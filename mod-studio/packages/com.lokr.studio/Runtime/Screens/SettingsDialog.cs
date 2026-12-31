using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The program's settings, opened from the bar's language button: Report a bug first (what it is for, and its button opening the Report a bug dialog, StudioBugReport), then the language of its screens (each language by its own name, Use switching to it at once and remembering it, StudioSettings.Language; a language this computer has no font for says so; the test language listed only while it is in use), then the UI size (UiScale: Auto or a size of one's own, used at once and remembered, StudioSettings.UiSize), then whether the interface makes its sounds (StudioSettings.UiSounds), then whether the system's own file picker is used (FilePicker), then whether test fights start quickly (StudioSettings.QuickTestFights), then whether it tells of a newer release (StudioSettings.UpdateNotices), then what the program is and whose work its look is (the theme's credit). Laid out again (a language or UI size picked), it keeps the place its list was scrolled to.</summary>
	public sealed class SettingsDialog : StudioPage
	{
		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("settings.title");

		/// <summary>The least height the sections' list keeps when the window is short, in canvas units.</summary>
		public const float LeastBody = 200f;

		/// <summary>The narrowest a UI size's button gets, in canvas units.</summary>
		public const float SizeButtonWidth = 96f;

		private float scrolled;

		private static string refused;

		/// <summary>The dialog, saying nothing yet of a setting refused.</summary>
		public SettingsDialog()
		{
			refused = null;
		}

		/// <summary>Whether a setting may be changed now: the settings can be saved (StudioSettings.CantSave); when they can't, nothing is changed and the dialog, laid out again, says why under its title.</summary>
		private static bool Changeable(StudioApp app)
		{
			refused = StudioSettings.CantSave();
			if (refused == null)
			{
				return true;
			}
			if (app != null && app.Dialog is SettingsDialog shown)
			{
				app.ShowDialog(shown);
			}
			return false;
		}

		/// <summary>Lays out the heading; under it, scrolling when the window is too short for them all (Fit, then scrolled to where it was when the dialog was last laid out), the Report a bug section, the Language section with a card for each language (its own name, the file it was read from when it isn't built in, a missing font said, and Use or In use, those buttons all as wide as the widest), the UI size section, the Sounds, Files, Test fights and Updates sections and the About section; then Close.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("settings.title"), 36f, true);
			string why = refused ?? StudioSettings.Problem ?? StageSetups.Problem ?? TutorialProgress.Problem;
			if (why != null)
			{
				Ui.Text(panel, StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(StudioText.Get("settings.cant_save"))), ("second", why)), 20f, false, "error").name = "Settings not saved";
			}
			ScrollRect body = Ui.List(panel, out RectTransform sections, 10f);
			body.name = "Sections";
			Sections(sections, app);
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 170f);
			Fit(panel, body, sections);
			ScrollPlace.Keep(body, scrolled, at => scrolled = at);
		}

		/// <summary>Gives the sections' list the height they need, or less when the dialog would be taller than the window (with DialogPlace.Margin above and below), never under LeastBody: the list scrolls then, its words kept clear of its scrollbar.</summary>
		private static void Fit(RectTransform panel, ScrollRect body, RectTransform sections)
		{
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			LayoutRebuilder.ForceRebuildLayoutImmediate(sections);
			float wanted = LayoutUtility.GetPreferredHeight(sections);
			LayoutElement size = Ui.Size(body, height: wanted);
			RectTransform layer = panel.parent as RectTransform;
			float room = layer == null ? 0f : layer.rect.height - 2f * DialogPlace.Margin;
			if (room <= 0f)
			{
				return;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			float whole = LayoutUtility.GetPreferredHeight(panel);
			if (whole > room)
			{
				size.preferredHeight = Mathf.Max(LeastBody, wanted - (whole - room));
				sections.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 24, 0, 6);
			}
		}

		/// <summary>The sections the dialog's list holds: Report a bug, Language, UI size, Sounds, Files, Test fights, Updates and About.</summary>
		private static void Sections(RectTransform panel, StudioApp app)
		{
			Report(panel, app);
			Ui.Text(panel, StudioText.Get("settings.language"), 24f, true, "text");
			Ui.Text(panel, StudioText.Get("settings.language_text", ("folder", StudioText.FolderName)), 20f, false, "muted");
			StudioLanguage current = StudioText.Current;
			List<LayoutElement> uses = new List<LayoutElement>();
			foreach (StudioLanguage language in StudioText.Available.Where(l => l.Code != StudioText.Pseudo || l == current))
			{
				VerticalLayoutGroup card = Ui.Card(panel, Ui.Pad(20, 18, 10, 12), 4f);
				HorizontalLayoutGroup row = Ui.Row(card.transform, 16f);
				VerticalLayoutGroup words = Ui.Column(row.transform, 2f);
				Ui.Size(words, flexibleWidth: 1f);
				Ui.Text(words.transform, language.Name, Ui.BodySize, true);
				if (language.Source != null && System.IO.File.Exists(language.Source))
				{
					Ui.Text(words.transform, StudioText.Get("settings.language_file", ("file", System.IO.Path.GetFileName(language.Source))), 18f, false, "muted");
				}
				if (!StudioFonts.Has(language))
				{
					Ui.Text(words.transform, StudioText.Get("settings.no_font", ("fonts", StudioText.List(language.BodyFonts))), 18f, false, "error");
				}
				bool used = language == current;
				string code = language.Code;
				ThemedButton use = Ui.Button(row.transform, used ? StudioText.Get("settings.in_use") : StudioText.Get("common.use"), () =>
				{
					if (Changeable(app))
					{
						Pick(code);
					}
				}, used ? ButtonKind.Plain : ButtonKind.Primary, 140f);
				use.interactable = !used;
				Ui.WhyDisabled(use, () => StudioText.Get("settings.why.in_use"));
				uses.Add(use.GetComponent<LayoutElement>());
			}
			float widest = uses.Max(size => size.preferredWidth);
			foreach (LayoutElement size in uses)
			{
				size.preferredWidth = widest;
				size.minWidth = widest;
			}
			UiSize(panel, app);
			Sounds(panel, app);
			Files(panel, app);
			TestFights(panel, app);
			Updates(panel, app);
			Ui.Text(panel, StudioText.Get("settings.about"), 24f, true, "text");
			Ui.Text(panel, StudioText.Get("settings.version", ("version", Application.version)), 20f, false, "muted");
			Ui.Text(panel, StudioTheme.Current.Credit, 20f, false, "muted");
		}

		/// <summary>The Report a bug section: what it is for (Mod Studio's own problems, sent to the report server), and Report a bug… opening its dialog in place of the settings.</summary>
		private static void Report(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("settings.report"), 24f, true, "text");
			Ui.Text(panel, StudioText.Get("settings.report_text"), 20f, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(panel, 12f, null, "Report a bug");
			Ui.Button(row.transform, StudioText.Get("report.button"), () => StudioBugReport.Open(app), ButtonKind.Plain, 200f).name = "Report a bug button";
			Ui.Space(row.transform);
		}

		/// <summary>The UI size section: what it is; a button for Auto (saying the size it draws this window at) and one for each size of one's own (UiScale.Sizes), the one in use picked (blue), those too large for the window greyed and saying why (UiScale.Fits: they would leave the screens less room than Ui.Reference's), a click using that size at once and remembering it (UiScale.Use); then the size this window is drawn at, or when the size picked is too large for it, that it is drawn at the largest that fits.</summary>
		private static void UiSize(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("settings.ui_size"), 24f, true, "text");
			Ui.Text(panel, StudioText.Get("settings.ui_size_text"), 20f, false, "muted");
			Vector2 window = UiScale.Screen;
			float setting = UiScale.Setting;
			FlowLayout row = SentenceView.Flow(panel, "UI sizes");
			row.wordGap = 10f;
			row.lineGap = 10f;
			SizeButton(row.transform, StudioText.Get("settings.ui_size.auto", ("percent", UiScale.Percent(UiScale.Factor(UiScale.Auto, window)))), UiScale.Auto, setting, window, app).name = "UI size Auto";
			foreach (float size in UiScale.Sizes)
			{
				SizeButton(row.transform, StudioText.Get("settings.ui_size.percent", ("percent", Mathf.RoundToInt(size * 100f))), size, setting, window, app).name = "UI size " + Mathf.RoundToInt(size * 100f);
			}
			int percent = UiScale.Percent(UiScale.Factor(setting, window));
			string now = UiScale.Fits(setting, window)
				? StudioText.Get("settings.ui_size.now", ("width", (int)window.x), ("height", (int)window.y), ("percent", percent))
				: StudioText.Get("settings.ui_size.shrunk", ("size", Mathf.RoundToInt(setting * 100f)), ("width", (int)window.x), ("height", (int)window.y), ("percent", percent), ("least_width", UiScale.LeastWindow(setting).x), ("least_height", UiScale.LeastWindow(setting).y));
			Ui.Text(panel, now, 20f, false, "muted").name = "UI size now";
		}

		/// <summary>A UI size's button: picked (blue) when it is the one in use, greyed when it is too large for the window (and saying why: TooLarge), else using that size at once when clicked.</summary>
		private static ThemedButton SizeButton(Transform row, string text, float size, float setting, Vector2 window, StudioApp app)
		{
			bool used = Mathf.Approximately(size, setting);
			bool fits = UiScale.Fits(size, window);
			ThemedButton button = Ui.Button(row, text, () =>
			{
				if (!Mathf.Approximately(size, UiScale.Setting) && Changeable(app))
				{
					UiScale.Use(size);
				}
			}, used ? ButtonKind.Primary : ButtonKind.Plain, SizeButtonWidth);
			button.interactable = used || fits;
			Ui.WhyDisabled(button, () => TooLarge(size, window));
			if (used && !fits)
			{
				Ui.Tooltip(button, () => TooLarge(size, window));
			}
			return button;
		}

		/// <summary>Why a size can't be used at a window: the window it needs.</summary>
		private static string TooLarge(float size, Vector2 window)
		{
			Vector2Int least = UiScale.LeastWindow(size);
			return StudioText.Get("settings.why.ui_size_too_large", ("width", (int)window.x), ("height", (int)window.y), ("size", Mathf.RoundToInt(size * 100f)), ("least_width", least.x), ("least_height", least.y));
		}

		/// <summary>The Files section: Use the system's file picker (a checkbox, remembered: FilePickerSettings.UseSystemPicker), saying which one this computer has, or that it has none and the program's own is used.</summary>
		private static void Files(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("settings.files"), 24f, true, "text");
			NativePickerTool tool = NativeFilePicker.Available;
			Check(panel, StudioText.Get("settings.files.system"), tool != NativePickerTool.None && FilePickerSettings.UseSystemPicker, tool != NativePickerTool.None, on => FilePickerSettings.UseSystemPicker = on, "System picker", app);
			string found = tool == NativePickerTool.Kdialog ? StudioText.Get("settings.files.kdialog") : tool == NativePickerTool.Zenity ? StudioText.Get("settings.files.zenity") : StudioText.Get("settings.files.windows");
			Ui.Text(panel, tool == NativePickerTool.None ? StudioText.Get("settings.files.none") : StudioText.Get("settings.files.found", ("picker", found)), 20f, false, "muted");
		}

		/// <summary>The Sounds section: Interface sounds (a checkbox, on until turned off, remembered: StudioSettings.UiSounds), and what it covers (the sounds a modder plays on purpose, such as a character's, still play).</summary>
		private static void Sounds(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("settings.sounds"), 24f, true, "text");
			Check(panel, StudioText.Get("settings.sounds.ui"), StudioSettings.UiSounds, true, on => StudioSettings.UiSounds = on, "Interface sounds", app);
			Ui.Text(panel, StudioText.Get("settings.sounds.ui_text"), 20f, false, "muted");
		}

		/// <summary>The Test fights section: Start test fights quickly (a checkbox, on until turned off, remembered: StudioSettings.QuickTestFights), and what it does.</summary>
		private static void TestFights(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("settings.test_fights"), 24f, true, "text");
			Check(panel, StudioText.Get("settings.test_fights.quick"), StudioSettings.QuickTestFights, true, on => StudioSettings.QuickTestFights = on, "Quick test fights", app);
			Ui.Text(panel, StudioText.Get("settings.test_fights.quick_text"), 20f, false, "muted");
		}

		/// <summary>The Updates section: Tell me when a newer release is out (a checkbox, on until turned off, remembered: StudioSettings.UpdateNotices, UpdateNotice.Use), and what it does and sends.</summary>
		private static void Updates(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("settings.updates"), 24f, true, "text");
			Check(panel, StudioText.Get("settings.updates.check"), StudioSettings.UpdateNotices, true, on => UpdateNotice.Use(on, app), "Update notices", app);
			Ui.Text(panel, StudioText.Get("settings.updates.text"), 20f, false, "muted");
		}

		/// <summary>A checkbox row of the theme's pictures with its label, calling changed with its new state when clicked (nothing changed, and the dialog saying why, when the settings can't be saved: Changeable); one that can't be used is drawn faded and takes no clicks.</summary>
		private static void Check(RectTransform panel, string text, bool on, bool usable, System.Action<bool> changed, string name, StudioApp app)
		{
			HorizontalLayoutGroup row = Ui.Row(panel, 10f, null, name);
			Image box = Ui.Image(row.transform, on ? "check_on" : "check_off", null, "Check");
			Ui.Size(box, 30f, 30f);
			TextMeshProUGUI label = Ui.Text(row.transform, text, 22f, false, usable ? "text" : "disabledText", TextAlignmentOptions.MidlineLeft);
			Ui.Size(label, flexibleWidth: 1f);
			if (!usable)
			{
				box.color = new Color(1f, 1f, 1f, 0.5f);
				return;
			}
			bool state = on;
			Button button = row.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			Image catcher = row.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				if (!Changeable(app))
				{
					return;
				}
				state = !state;
				changed(state);
				box.sprite = StudioTheme.Current.SpriteOf(state ? "check_on" : "check_off");
				StudioSound.Play("switch");
			});
		}

		/// <summary>Uses a language from now on and remembers it; the screens are laid out again in it (StudioText.Changed).</summary>
		public static void Pick(string code)
		{
			StudioSettings.Language = code;
			StudioText.Use(code);
		}
	}
}
