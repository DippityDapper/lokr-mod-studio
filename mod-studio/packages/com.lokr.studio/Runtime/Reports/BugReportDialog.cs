using System;
using System.Collections.Generic;
using Ironhide.Legends.Services.UserReports;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The Report a bug dialog (StudioBugReport does the work), in the theme, as the game's dialog: its title and what it is for; then, in a list that scrolls only when the window is too short for it (DialogPlace; its scrollbar in the panel's margin, so nothing moves when it shows, its words fading out at an edge with more beyond it: ListEdgeFade), a What happened? box (needed to send, at most BugReportUpload.MaxDescription characters; growing with its text from three lines to eight, then scrolling inside, the list growing with it, and in a window too short for the whole dialog scrolling to keep the box in view: MostFor) and a Contact field (optional, at most MaxContact); What goes with it, ticks two by two in rows (the summary and Mod Studio's logs always, not changeable; the game link's log, the mods list and a picture of Mod Studio ticked; the open mod's own files not, and not tickable with no mod open; a greyed tick says why on hover); where Send puts the report and where it is saved; under the list a status line (a line kept for it from the start, so the dialog doesn't move when it first says something); and the buttons the state gives (Close, Look at it first, Save only and Send while editing; only Cancel while sending; Close, Copy id and Show the folder once sent). While a report is made, sent or shown sent, its words and ticks stay to read, muted, but can't be changed.</summary>
	public sealed class BugReportDialog : StudioPage
	{
		/// <summary>The dialog's width, in canvas units (wider than other dialogs, for its row of three buttons beside Close in longer languages).</summary>
		public const float Width = 1100f;

		/// <summary>The What happened? box's least height (three lines), in canvas units.</summary>
		public const float BoxHeight = 110f;

		/// <summary>The What happened? box's most height (eight lines), when the window has room for it: it grows with its text into the room the dialog has under the game link's strip (MostFor), then scrolls inside, the list under the title growing with it (FieldHeight), in canvas units.</summary>
		public const float BoxMost = 260f;

		/// <summary>The size of the dialog's smaller words (the parts, where it goes, the status line).</summary>
		public const float SmallSize = 20f;

		/// <summary>The most lines a row of what goes with it takes (a longer one ends in "…", whole on hover).</summary>
		public const int TickLines = 2;

		/// <summary>The size of its headings (What happened?, Contact, What goes with it).</summary>
		public const float HeadingSize = 22f;

		/// <summary>An invisible break chance put after each slash and backslash of the status line, so a path wraps between folders.</summary>
		public const string PathBreak = "\u200B";

		/// <summary>How far right of the list's words its scrollbar sits, in the panel's margin, so the words never move or wrap anew when it shows, in canvas units.</summary>
		public const float ScrollbarOut = 26f;

		/// <summary>The room kept above and below the list's words, about as deep as the fades over its edges while it scrolls (ListEdgeFade), so nothing fades when it doesn't, in canvas units.</summary>
		public const int EdgeFade = 12;

		private string shown = "";

		private StudioApp app;

		private RectTransform root;

		private TMP_InputField description;

		private TMP_InputField contact;

		private TextMeshProUGUI status;

		private RectTransform buttons;

		private readonly List<(Button button, Image box, TextMeshProUGUI label, Func<bool> usable)> ticks = new List<(Button, Image, TextMeshProUGUI, Func<bool>)>();

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("report.title");

		/// <summary>The What happened? box, once laid out.</summary>
		public TMP_InputField DescriptionBox => description;

		/// <summary>The Contact field, once laid out.</summary>
		public TMP_InputField ContactField => contact;

		/// <summary>What the status line shows, as plain text (without its colours and path breaks).</summary>
		public string StatusShown => status == null ? "" : shown;

		/// <summary>The labels of the buttons the state gives, left to right (Close in the title row not among them).</summary>
		public IReadOnlyList<string> ButtonTexts
		{
			get
			{
				List<string> texts = new List<string>();
				if (buttons != null)
				{
					foreach (ThemedButton button in buttons.GetComponentsInChildren<ThemedButton>())
					{
						texts.Add(button.label != null ? button.label.text : "");
					}
				}
				return texts;
			}
		}

		/// <summary>The rows of what goes with it, the fixed one first: their words, whether they are ticked and whether they can be changed now.</summary>
		public IReadOnlyList<(string text, bool on, bool usable)> Parts
		{
			get
			{
				List<(string, bool, bool)> parts = new List<(string, bool, bool)>();
				foreach ((Button button, Image box, TextMeshProUGUI label, Func<bool> usable) in ticks)
				{
					parts.Add((label.text, box.sprite == StudioTheme.Current.SpriteOf("check_on"), button != null && button.interactable));
				}
				return parts;
			}
		}

		/// <summary>Clicks the row of what goes with it at this place (0 is the fixed summary and logs), as the modder would.</summary>
		public void Click(int part)
		{
			if (part >= 0 && part < ticks.Count && ticks[part].button != null && ticks[part].button.interactable)
			{
				ticks[part].button.onClick.Invoke();
			}
		}

		/// <summary>Lays the dialog out from the report's state (StudioBugReport), and follows it from then on.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			root = panel;
			ticks.Clear();
			StudioBugReport.Changed -= Refresh;
			StudioBugReport.Changed += Refresh;
			panel.sizeDelta = new Vector2(Width, panel.sizeDelta.y);
			VerticalLayoutGroup column = panel.GetComponent<VerticalLayoutGroup>();
			if (column != null)
			{
				column.spacing = 10f;
			}
			StudioReportChoice draft = StudioBugReport.Draft;
			Ui.Text(panel, StudioText.Get("report.title"), 32f, true, "text");
			Ui.Text(panel, StudioText.Get("report.intro"), SmallSize, false, "muted");
			ScrollRect body = Ui.List(panel, out RectTransform middle, 6f);
			body.name = "Report";
			body.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			((RectTransform)body.verticalScrollbar.transform).anchoredPosition = new Vector2(ScrollbarOut, 0f);
			middle.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 0, EdgeFade - 4, EdgeFade);
			ListEdgeFade.Add(body, "panel", EdgeFade + 6f);
			TextMeshProUGUI boxHeading = Ui.Text(middle, StudioText.Get("report.what_happened"), HeadingSize, true, "text");
			description = WordsUi.TextBox(middle, StudioText.Get("report.what_happened_hint"), draft.description, text =>
			{
				StudioBugReport.Draft.description = text ?? "";
			}, BoxHeight);
			description.name = "What happened";
			description.characterLimit = BugReportUpload.MaxDescription;
			((TextMeshProUGUI)description.textComponent).fontSize = SmallSize + 2f;
			((TextMeshProUGUI)description.placeholder).fontSize = SmallSize + 2f;
			description.pointSize = SmallSize + 2f;
			Ui.Size(description, height: BoxHeight, flexibleWidth: 1f).minHeight = BoxHeight;
			FieldHeight box = FieldHeight.Keep(description, BoxHeight, BoxMost);
			HorizontalLayoutGroup contactRow = Ui.Row(middle, 14f, Ui.Pad(0, 0, 8, 0), "Contact row");
			TextMeshProUGUI contactLabel = Ui.Text(contactRow.transform, StudioText.Get("report.contact"), HeadingSize, true, "text", TextAlignmentOptions.MidlineLeft);
			contactLabel.enableWordWrapping = false;
			Ui.Size(contactLabel).minWidth = contactLabel.preferredWidth;
			contact = Ui.TextField(contactRow.transform, StudioText.Get("report.contact_hint"), draft.contact, text =>
			{
				StudioBugReport.Draft.contact = text ?? "";
			});
			contact.name = "Contact";
			contact.characterLimit = BugReportUpload.MaxContact;
			Ui.Text(middle, StudioText.Get("report.what_goes"), HeadingSize, true, "text");
			Transform first = PartsRow(middle);
			Transform second = PartsRow(middle);
			Transform third = PartsRow(middle);
			Tick(first, StudioText.Get("report.part.summary"), () => true, null, () => false, "Summary and logs");
			Tick(second, StudioText.Get("report.part.link_log"), () => StudioBugReport.Draft.linkLog, on => StudioBugReport.Draft.linkLog = on, () => true, "Game link's log");
			Tick(third, StudioText.Get("report.part.mods"), () => StudioBugReport.Draft.modList, on => StudioBugReport.Draft.modList = on, () => true, "Mods list");
			Tick(first, StudioText.Get("report.part.screenshot"), () => StudioBugReport.Draft.screenshot, on => StudioBugReport.Draft.screenshot = on, () => true, "Picture");
			StudioReportPlace place = StudioBugReport.Place;
			string modFiles = place.HasMod ? StudioText.Get("report.part.mod_files", ("mod", string.IsNullOrEmpty(place.modName) ? place.modId : place.modName)) : StudioText.Get("report.part.no_mod");
			Tick(second, modFiles, () => StudioBugReport.Draft.modFiles, on => StudioBugReport.Draft.modFiles = on, () => StudioBugReport.Place.HasMod, "Mod's own files", () => StudioText.Get("report.why.no_mod"));
			Half(Ui.Node("Room", third));
			Ui.Text(middle, StudioText.Get("report.where", ("host", StudioReport.Host), ("folder", Breakable(BugReport.HideHome(StudioReport.Folder)))), SmallSize - 1f, false, "muted").name = "Where it goes";
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			LayoutRebuilder.ForceRebuildLayoutImmediate(middle);
			LayoutElement bodySize = Ui.Size(body, height: LayoutUtility.GetPreferredHeight(middle));
			float applied = box.preferredHeight;
			float around = bodySize.preferredHeight - applied;
			float above = boxHeading.preferredHeight + middle.GetComponent<VerticalLayoutGroup>().padding.top + 6f + 2f * FieldHeight.FollowMargin;
			box.Resized = high =>
			{
				float most = MostFor(panel, bodySize, around, above);
				if (Mathf.Abs(most - box.most) > 0.5f)
				{
					box.most = most;
					high = box.preferredHeight;
				}
				if (Mathf.Abs(high - applied) > 0.5f)
				{
					applied = high;
					bodySize.preferredHeight = around + high;
				}
			};
			status = Ui.Text(panel, "", SmallSize, false, "text");
			status.name = "Status";
			status.richText = true;
			Ui.Size(status).minHeight = Mathf.Ceil(status.GetPreferredValues("X").y);
			HorizontalLayoutGroup row = Ui.Row(panel, 12f, null, "Buttons");
			buttons = (RectTransform)row.transform;
			Refresh();
			box.most = MostFor(panel, bodySize, around, above);
			if (StudioBugReport.State == StudioBugReport.Phase.Editing && string.IsNullOrEmpty(draft.description))
			{
				Ui.Focus(description);
			}
		}

		/// <summary>The most the What happened? box grows to in this window: as tall as the dialog can grow and still fit the room DialogPlace keeps it in (under the game link's strip), so the box scrolls inside before the dialog's list has to; when even three lines don't let the dialog fit (a longer language), as tall as the list's view once it gives height up, less above (the box's heading and the room the list keeps around a field it follows: FieldHeight), so the box grows there too and the list scrolls to keep it in view; between BoxHeight and BoxMost. list is the list's size, around its height without the box. Worked out again as the box grows (the window's room as it is then: the canvas is scaled for the report's picture in the frame the dialog opens).</summary>
		public static float MostFor(RectTransform panel, LayoutElement list, float around, float above = 0f)
		{
			RectTransform layer = panel.parent as RectTransform;
			if (layer == null || layer.rect.height <= 0f || list == null)
			{
				return BoxMost;
			}
			DialogPlace place = panel.GetComponent<DialogPlace>();
			float room = layer.rect.height - (place != null ? place.Top : DialogPlace.Margin) - DialogPlace.Margin;
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			float rest = LayoutUtility.GetPreferredHeight(panel) - list.preferredHeight;
			float fits = room - rest - around;
			if (fits >= BoxHeight)
			{
				return Mathf.Min(fits, BoxMost);
			}
			return Mathf.Clamp(Mathf.Max(DialogPlace.LeastList, room - rest) - above, BoxHeight, BoxMost);
		}

		/// <summary>Shows the report's state as it is now: the status line (warm for a problem, hidden while empty), the buttons the state gives, and whether the words and ticks can be changed.</summary>
		public void Refresh()
		{
			if (root == null || status == null)
			{
				StudioBugReport.Changed -= Refresh;
				return;
			}
			StudioBugReport.Phase state = StudioBugReport.State;
			bool editing = state == StudioBugReport.Phase.Editing;
			shown = StudioBugReport.Status ?? "";
			status.text = Rendered();
			status.color = StudioTheme.Current.ColorOf("text");
			if (description != null)
			{
				description.interactable = editing;
				description.textComponent.color = StudioTheme.Current.ColorOf(editing ? "text" : "muted");
				if (description.text != (StudioBugReport.Draft.description ?? "") && !description.isFocused)
				{
					description.text = StudioBugReport.Draft.description ?? "";
				}
			}
			if (contact != null)
			{
				contact.interactable = editing;
				contact.textComponent.color = StudioTheme.Current.ColorOf(editing ? "text" : "muted");
			}
			foreach ((Button button, Image box, TextMeshProUGUI label, Func<bool> usable) in ticks)
			{
				bool can = editing && usable();
				if (button != null)
				{
					button.interactable = can;
				}
				label.color = StudioTheme.Current.ColorOf(can ? "text" : "muted");
				box.color = new Color(1f, 1f, 1f, can ? 1f : 0.55f);
			}
			ShowButtons(state);
		}

		/// <summary>The status line in the theme's colours: how it went (warm for a problem; the id bold once sent), where the report is saved (muted), and a note on what was left out (warm); every part shown as it is (no rich text of its own), paths breakable between folders.</summary>
		private string Rendered()
		{
			string main = StudioBugReport.StatusMain ?? "";
			string id = StudioBugReport.State == StudioBugReport.Phase.Sent ? StudioBugReport.SentId : null;
			int at = string.IsNullOrEmpty(id) ? -1 : main.IndexOf(id, StringComparison.Ordinal);
			string first = at < 0 ? Plain(main) : Plain(main.Substring(0, at)) + "<b>" + Plain(id) + "</b>" + Plain(main.Substring(at + id.Length));
			List<string> lines = new List<string>();
			if (main.Length > 0)
			{
				lines.Add(Coloured(first, StudioBugReport.StatusIsProblem ? "error" : "text"));
			}
			if (!string.IsNullOrEmpty(StudioBugReport.StatusSaved))
			{
				lines.Add(Coloured(Plain(StudioBugReport.StatusSaved), "muted"));
			}
			if (!string.IsNullOrEmpty(StudioBugReport.StatusNote))
			{
				lines.Add(Coloured(Plain(StudioBugReport.StatusNote), "error"));
			}
			return string.Join("\n", lines);
		}

		/// <summary>Words shown as they are, never read as rich text, a path in them breakable between folders.</summary>
		private static string Plain(string words)
		{
			return string.IsNullOrEmpty(words) ? "" : "<noparse>" + Breakable(words.Replace("</noparse>", "")) + "</noparse>";
		}

		/// <summary>Rich text in a theme colour.</summary>
		private static string Coloured(string text, string color)
		{
			return "<color=#" + ColorUtility.ToHtmlStringRGB(StudioTheme.Current.ColorOf(color)) + ">" + text + "</color>";
		}

		/// <summary>The buttons a state gives, right-aligned: Close, Look at it first, Save only and Send (the main one) while editing; nothing while the report is made; Cancel while it is sent; Close, Copy id and Show the folder once sent.</summary>
		private void ShowButtons(StudioBugReport.Phase state)
		{
			for (int i = buttons.childCount - 1; i >= 0; i--)
			{
				GameObject child = buttons.GetChild(i).gameObject;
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
			Ui.Space(buttons);
			switch (state)
			{
				case StudioBugReport.Phase.Editing:
					Ui.Button(buttons, StudioText.Get("common.close"), () => app?.CloseDialog(), ButtonKind.Plain, 150f);
					Ui.Button(buttons, StudioText.Get("report.look_first"), () => StudioBugReport.LookFirst(app), ButtonKind.Plain, 170f);
					Ui.Button(buttons, StudioText.Get("report.save_only"), () => StudioBugReport.SaveOnly(app), ButtonKind.Plain, 170f);
					Ui.Button(buttons, StudioText.Get("report.send"), () => StudioBugReport.Send(app), ButtonKind.Primary, 170f);
					break;
				case StudioBugReport.Phase.Sending:
					Ui.Button(buttons, StudioText.Get("common.cancel"), StudioBugReport.CancelSending, ButtonKind.Plain, 170f);
					break;
				case StudioBugReport.Phase.Sent:
					Ui.Button(buttons, StudioText.Get("common.close"), () => app?.CloseDialog(), ButtonKind.Plain, 150f);
					Ui.Button(buttons, StudioText.Get("report.copy_id"), StudioBugReport.CopyId, ButtonKind.Plain, 170f);
					Ui.Button(buttons, StudioText.Get("report.show_folder"), StudioBugReport.ShowFolder, ButtonKind.Plain, 170f);
					break;
			}
			if (state == StudioBugReport.Phase.Making)
			{
				Ui.Size(Ui.Node("Room", buttons), 1f, 56f);
			}
		}

		/// <summary>A row of the parts' grid under the list: two cells side by side, each half its width, their tops in line.</summary>
		private static Transform PartsRow(RectTransform list)
		{
			HorizontalLayoutGroup row = Ui.Row(list, 24f, null, "What goes");
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandWidth = true;
			return row.transform;
		}

		/// <summary>Makes a cell of the parts' grid take half its row whatever its words' length, so the cells of every row line up.</summary>
		private static void Half(Component cell)
		{
			LayoutElement size = Ui.Size(cell, flexibleWidth: 1f);
			size.preferredWidth = 0f;
			size.minWidth = 0f;
		}

		/// <summary>A row of what goes with it: the theme's check box, ticked as on says, and its words (wrapping); a click while it can be changed flips it through changed; while it can't, hovering it says why (the report is made or sent, or what unusable says when usable says no). Its words keep to two lines, ending in "…" (the whole on hover), so a long mod name doesn't push the dialog taller.</summary>
		private void Tick(Transform parent, string text, Func<bool> on, Action<bool> changed, Func<bool> usable, string name, Func<string> unusable = null)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 10f, null, name);
			row.childAlignment = TextAnchor.UpperLeft;
			Half(row);
			Image box = Ui.Image(row.transform, on() ? "check_on" : "check_off", null, "Check");
			Ui.Size(box, 28f, 28f).minWidth = 28f;
			TextMeshProUGUI label = Ui.Text(row.transform, text, SmallSize, false, "text", TextAlignmentOptions.MidlineLeft);
			TextLines.Cap(label, TickLines);
			label.alignment = TextAlignmentOptions.MidlineLeft;
			Ui.Size(label, flexibleWidth: 1f);
			Button button = null;
			if (changed != null)
			{
				button = row.gameObject.AddComponent<Button>();
				button.transition = Selectable.Transition.None;
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				Image catcher = row.gameObject.AddComponent<Image>();
				catcher.color = Color.clear;
				button.targetGraphic = catcher;
				Ui.WhyDisabled(button, () => StudioBugReport.State != StudioBugReport.Phase.Editing ? StudioText.Get("report.why.not_editing") : unusable != null && !usable() ? unusable() : null);
				button.onClick.AddListener(() =>
				{
					if (StudioBugReport.State != StudioBugReport.Phase.Editing || !usable())
					{
						return;
					}
					bool now = !on();
					changed(now);
					box.sprite = StudioTheme.Current.SpriteOf(now ? "check_on" : "check_off");
					StudioSound.Play("switch");
					StudioBugReport.Edited();
				});
			}
			ticks.Add((button, box, label, usable));
		}

		/// <summary>A text with an invisible break chance after each slash and backslash, so a path wraps between folders.</summary>
		public static string Breakable(string text)
		{
			return (text ?? "").Replace("/", "/" + PathBreak).Replace("\\", "\\" + PathBreak);
		}
	}
}
