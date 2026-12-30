using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A dialog of controls that change the game's test profile (Go to, Run): its heading with Close, a line on what it does, a notice while the controls are off (no game, the profile not told yet, the player's own profile, with Test profiles… to switch, or a test fight, with Leave the test fight), its sections down the left with the one shown beside them (one at a time, so the dialog keeps one height), and a line for the game's last answer (its line kept while it says nothing, so an answer coming never moves the dialog). Every control is registered (Control) and works only while a game is connected on a test profile, nothing is being asked, and its own condition holds; the dialog follows the link and lays its values out again as the game's context changes.</summary>
	public abstract class TestControlsDialog : StudioPage
	{
		/// <summary>The dialog's width, in canvas units.</summary>
		public const float Width = 1180f;

		/// <summary>The height of the sections and the section shown, in canvas units, when the window has room for it (else less, down to LeastBodyHeight, so the dialog stays inside the window).</summary>
		public const float BodyHeight = 510f;

		/// <summary>The least height of the sections and the section shown, in canvas units.</summary>
		public const float LeastBodyHeight = 300f;

		/// <summary>The least height a section's button is squeezed to when the body is short of room (its words still on their lines), in canvas units.</summary>
		public const float LeastTabHeight = 36f;

		/// <summary>How visible the section shown stays while a notice says its controls are off (its controls greyed too), so it reads as out of reach without its disabled buttons fading away.</summary>
		public const float OffAlpha = 0.7f;

		/// <summary>The rows a list filling the section shown keeps room for at least, the dialog getting wider for them when its height is short (BodyRoom).</summary>
		public const int ListRows = 3;

		/// <summary>How much wider the dialog gets at a time while a list filling its section is short of ListRows rows, in canvas units.</summary>
		public const float WidenStep = 60f;

		/// <summary>The width of the sections' column, in canvas units (a longer section name goes on two lines, smaller, to fit).</summary>
		public const float SidebarWidth = 260f;

		/// <summary>The start of a section button's object name (then the section's id).</summary>
		public const string SectionPrefix = "Section ";

		private readonly List<(ThemedButton button, Func<bool> when)> controls = new List<(ThemedButton, Func<bool>)>();

		private readonly List<(TMP_InputField field, Func<bool> when)> fields = new List<(TMP_InputField, Func<bool>)>();

		private readonly Dictionary<string, ThemedButton> tabs = new Dictionary<string, ThemedButton>();

		private RunChoices choices;

		private RectTransform content;

		private VerticalLayoutGroup notice;

		private TextMeshProUGUI noticeTitle;

		private TextMeshProUGUI noticeText;

		private ThemedButton noticeButton;

		private ThemedButton leaveButton;

		private bool leaving;

		private TextMeshProUGUI answer;

		private bool asking;

		private bool askedProfile;

		private CanvasGroup dim;

		private Action follow;

		/// <summary>A dialog showing a section first (null: its first).</summary>
		protected TestControlsDialog(string section, RunChoices choices)
		{
			Section = section;
			this.choices = choices;
		}

		/// <summary>The section shown.</summary>
		public string Section { get; private set; }

		/// <summary>The program.</summary>
		protected StudioApp App { get; private set; }

		/// <summary>The link to the game.</summary>
		protected GameLink Link { get; private set; }

		/// <summary>What the test controls read of the game now.</summary>
		protected RunSetupContext Facts => Link == null ? RunSetupContext.None : Link.RunSetup;

		/// <summary>The choices the pickers offer (read when first asked for, RunChoices.For the program's mods folder, unless given).</summary>
		protected RunChoices Choices => choices ?? (choices = RunChoices.For(StudioSettings.ModsFolder));

		/// <summary>Whether the controls work now: a game connected, on a test profile, not in a test fight, nothing being asked.</summary>
		public bool Usable => Link != null && Link.Connected && Facts.Profile.IsTest && !InTestFight && !asking;

		/// <summary>Whether the controls' fields take typing: as Usable, also while the game is asked.</summary>
		private bool Typable => Link != null && Link.Connected && Facts.Profile.IsTest && !InTestFight;

		/// <summary>Whether the game is in a test fight, where the run can't be changed (its saves are off).</summary>
		private bool InTestFight => Link != null && Link.InTestFight;

		/// <summary>The notice's title while the controls are off, or null when it is hidden.</summary>
		public string Notice => notice != null && notice.gameObject.activeSelf ? noticeTitle.text : null;

		/// <summary>The line of the game's last answer.</summary>
		public string Answer => answer == null ? "" : answer.text;

		/// <summary>The sections, in order: each its id and its title.</summary>
		protected abstract IReadOnlyList<(string id, string title)> Sections { get; }

		/// <summary>What the dialog does, under its heading.</summary>
		protected abstract string Intro { get; }

		/// <summary>Lays a section out in the content's column.</summary>
		protected abstract void BuildSection(string id, RectTransform column);

		/// <summary>Lays the section shown out again with the game's values (called as the context changes); by default nothing.</summary>
		protected virtual void Follow()
		{
		}

		/// <summary>Lays out the heading with Close, the intro, the notice, the sections and the one shown, and the answer's line; then follows the link, asking the game which profile it is on when it hasn't said.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			App = app;
			Link = app.Link;
			panel.sizeDelta = new Vector2(Width, panel.sizeDelta.y);
			HorizontalLayoutGroup head = Ui.Row(panel, 12f);
			TextMeshProUGUI heading = Ui.Text(head.transform, Title, 34f, true);
			Ui.Size(heading, flexibleWidth: 1f);
			Ui.Button(head.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 150f);
			RunSetupUi.Note(panel, Intro);
			notice = Ui.Card(panel, Ui.Pad(18, 14, 10, 12), 2f);
			HorizontalLayoutGroup noticeRow = Ui.Row(notice.transform, 14f);
			VerticalLayoutGroup noticeWords = Ui.Column(noticeRow.transform, 2f);
			Ui.Size(noticeWords, flexibleWidth: 1f);
			noticeTitle = Ui.Text(noticeWords.transform, "", RunSetupUi.RowSize + 2f, true, "error");
			noticeText = Ui.Text(noticeWords.transform, "", RunSetupUi.NoteSize, false, "muted");
			leaveButton = Ui.Button(noticeRow.transform, StudioText.Get("game.leave.button"), LeaveFight, ButtonKind.Go);
			leaveButton.name = "Leave the test fight";
			noticeButton = Ui.Button(noticeRow.transform, StudioText.Get("testing.open_profiles"), () => ProfilesDialog.Open(app), ButtonKind.Primary);
			HorizontalLayoutGroup body = Ui.Row(panel, 20f);
			body.childAlignment = TextAnchor.UpperLeft;
			body.childForceExpandHeight = true;
			LayoutElement bodySize = Ui.Size(body, height: BodyHeight);
			bodySize.minHeight = LeastBodyHeight;
			BodyRoom room = panel.gameObject.AddComponent<BodyRoom>();
			room.Body = bodySize;
			VerticalLayoutGroup sidebar = Ui.Column(body.transform, 8f);
			room.Sidebar = (RectTransform)sidebar.transform;
			LayoutElement side = Ui.Size(sidebar, SidebarWidth, -1f, 0f, -1f);
			side.minWidth = SidebarWidth;
			foreach ((string id, string title) in Sections)
			{
				string shown = id;
				ThemedButton tab = WorkbenchUi.Small(sidebar.transform, title, () => ShowSection(shown), ButtonKind.Plain, 0f, 48f);
				tab.gameObject.name = SectionPrefix + id;
				LayoutElement size = tab.GetComponent<LayoutElement>();
				size.minWidth = 0f;
				size.preferredWidth = SidebarWidth;
				tab.label.enableWordWrapping = true;
				tab.label.lineSpacing = -10f;
				float words = tab.label.GetPreferredValues(title, SidebarWidth - 26f, 0f).y;
				size.preferredHeight = Mathf.Max(48f, words + 16f);
				size.minHeight = Mathf.Max(LeastTabHeight, words + 6f);
				tabs[id] = tab;
			}
			VerticalLayoutGroup column = Ui.Column(body.transform, 10f);
			Ui.Size(column, flexibleWidth: 1f, flexibleHeight: 1f).minWidth = Width - SidebarWidth - 110f;
			content = (RectTransform)column.transform;
			room.Content = content;
			dim = column.gameObject.AddComponent<CanvasGroup>();
			answer = Ui.Text(panel, "", RunSetupUi.NoteSize, false, "muted");
			Ui.Size(answer).minHeight = answer.GetPreferredValues("Ag").y;
			ShowSection(Section ?? Sections[0].id);
			Watch();
			Refresh();
		}

		/// <summary>Shows a section in place of the one shown (its controls only registered now).</summary>
		public void ShowSection(string id)
		{
			if (content == null || !tabs.ContainsKey(id))
			{
				return;
			}
			Section = id;
			if (!asking)
			{
				Say("", false);
			}
			RunSetupUi.Clear(content);
			controls.Clear();
			fields.Clear();
			foreach (KeyValuePair<string, ThemedButton> tab in tabs)
			{
				RunSetupUi.Picked(tab.Value, tab.Key == id);
			}
			BuildSection(id, content);
			Refresh();
		}

		/// <summary>Registers a control: it works while the dialog's controls do and, when given, when holds; greyed, it says why on hover (no game, the player's own profile, a test fight, the game being asked, else why's words for when not holding); returns it.</summary>
		protected ThemedButton Control(ThemedButton button, Func<bool> when = null, Func<string> why = null)
		{
			controls.Add((button, when));
			button.interactable = Usable && (when == null || when());
			Ui.WhyDisabled(button, () => WhyOff() ?? (when != null && !when() && why != null ? StudioText.Sentence(why()) : null));
			return button;
		}

		/// <summary>Why every control is off now (no game, the profile not told yet, the player's own profile, a test fight, the game being asked), as a sentence; null while they work.</summary>
		public string WhyOff()
		{
			if (Link == null || !Link.Connected)
			{
				return FightDialog.NoGame(App);
			}
			if (!Facts.Profile.Known)
			{
				return StudioText.Get("testing.asking_profile");
			}
			if (!Facts.Profile.IsTest)
			{
				return StudioText.Sentence(StudioText.Get("testing.why.not_test_profile"));
			}
			if (InTestFight)
			{
				return StudioText.Sentence(StudioText.Get("testing.why.in_test_fight"));
			}
			return asking ? StudioText.Get("testing.asking") : null;
		}

		/// <summary>Registers a field that goes with a control: it takes typing only while the control it goes with could work (a game connected on a test profile, not in a test fight, and, when given, when holds; still while the game is asked, so what is typed stays), greyed otherwise, so it never looks usable when its Set can't be; returns it.</summary>
		protected TMP_InputField ControlField(TMP_InputField field, Func<bool> when = null)
		{
			fields.Add((field, when));
			field.interactable = Typable && (when == null || when());
			return field;
		}

		/// <summary>Asks the game for something (send sends it with the callback it is given): the controls are off and the answer's line says so until it answers (waiting's words when given: why the game may take a while); then the line says done's words for it (when it did) or why not, and the section follows the game again.</summary>
		protected void Ask(Func<Action<GameReply>, int> send, Func<GameReply, string> done, string thing = null, string waiting = null)
		{
			if (!Usable)
			{
				return;
			}
			asking = true;
			Say(waiting ?? StudioText.Get("testing.asking"), false);
			Refresh();
			send(reply =>
			{
				if (answer == null)
				{
					return;
				}
				asking = false;
				if (reply.Ok)
				{
					string said = done(reply);
					if (SavedLater(reply))
					{
						said = StudioText.Get("testing.saved_later", ("done", said));
					}
					Say(said, false);
				}
				else
				{
					Say(RunSetupUi.Cant(reply, thing), true);
				}
				Refresh();
				Follow();
			});
		}

		/// <summary>Whether an answer says the game couldn't save the change yet (saved: false, a window open), which its next save picks up.</summary>
		public static bool SavedLater(GameReply reply)
		{
			return reply != null && reply.Json.HasKey("saved") && !reply["saved"].AsBool;
		}

		/// <summary>Shows a text on the answer's line, in the error colour when it is a problem.</summary>
		protected void Say(string text, bool problem)
		{
			if (answer == null)
			{
				return;
			}
			answer.text = text ?? "";
			answer.color = StudioTheme.Current.ColorOf(problem ? "error" : "muted");
		}

		/// <summary>Shows the dialog as the link is now: the notice (no game, the profile not told yet, the player's own profile, a test fight, else hidden; the section shown faded and out of reach meanwhile) and which controls work.</summary>
		public void Refresh()
		{
			if (answer == null)
			{
				return;
			}
			bool connected = Link != null && Link.Connected;
			ActiveProfile profile = Facts.Profile;
			string title = null;
			string text = null;
			if (!connected)
			{
				title = StudioText.Get("testing.no_game");
				text = FightDialog.NoGame(App);
			}
			else if (!profile.Known)
			{
				title = StudioText.Get("testing.only_test_profile");
				text = StudioText.Get("testing.asking_profile");
			}
			else if (!profile.IsTest)
			{
				title = StudioText.Get("testing.only_test_profile");
				text = StudioText.Get("testing.only_test_profile_text", ("profiles", StudioText.Get("testing.open_profiles")));
			}
			else if (InTestFight)
			{
				title = StudioText.Get("testing.in_test_fight");
				text = StudioText.Get("testing.in_test_fight_text");
			}
			notice.gameObject.SetActive(title != null);
			dim.alpha = title != null ? OffAlpha : 1f;
			dim.interactable = title == null;
			noticeTitle.text = title ?? "";
			noticeText.text = text ?? "";
			noticeButton.gameObject.SetActive(connected && !profile.IsTest);
			leaveButton.gameObject.SetActive(connected && InTestFight);
			leaveButton.interactable = !leaving;
			controls.RemoveAll(c => c.button == null);
			foreach ((ThemedButton button, Func<bool> when) in controls)
			{
				button.interactable = Usable && (when == null || when());
			}
			fields.RemoveAll(f => f.field == null);
			foreach ((TMP_InputField field, Func<bool> when) in fields)
			{
				field.interactable = Typable && (when == null || when());
			}
		}

		/// <summary>Leave the test fight, on the notice during one: the game asked to leave it (back to its title screen, the run read again), its answer on the answer's line; the dialog follows the game from there.</summary>
		private void LeaveFight()
		{
			if (Link == null || leaving)
			{
				return;
			}
			leaving = true;
			Say(StudioText.Get("game.leave.asking"), false);
			Refresh();
			Link.Leave(reply =>
			{
				if (answer == null)
				{
					return;
				}
				leaving = false;
				Say(GameLink.LeftWords(reply), !reply.Ok);
				Refresh();
			});
		}

		/// <summary>Keeps the dialog's body (the sections and the section shown) BodyHeight tall when the window has room (taller by the room the canvas has past Ui.Reference, UiScale.Spare), else as tall as keeps the dialog inside the room under the strip (DialogPlace's), down to LeastBodyHeight, the sections' column squeezed to its least or the section shown at its least, whichever is tallest: each time the canvases are drawn, the section's lists that fill their column (SearchList.FillHeight) taking what the body gives.</summary>
		private sealed class BodyRoom : MonoBehaviour
		{
			/// <summary>The body's size.</summary>
			public LayoutElement Body;

			/// <summary>The sections' column, which the body never gets shorter than (its buttons squeezed to their least).</summary>
			public RectTransform Sidebar;

			/// <summary>The section shown, which the body never gets shorter than either (its texts whole, its lists at their least), so nothing in it is drawn over what follows.</summary>
			public RectTransform Content;

			private void OnEnable()
			{
				Canvas.willRenderCanvases -= Fit;
				Canvas.willRenderCanvases += Fit;
			}

			private void OnDisable()
			{
				Canvas.willRenderCanvases -= Fit;
			}

			/// <summary>The body's height for the room the window has now.</summary>
			private void Fit()
			{
				if (this == null || Body == null)
				{
					Canvas.willRenderCanvases -= Fit;
					return;
				}
				RectTransform dialog = (RectTransform)transform;
				RectTransform window = dialog.parent as RectTransform;
				if (window == null || dialog.rect.height <= 0f)
				{
					return;
				}
				float room = window.rect.height - (StudioApp.BarHeight + LinkBar.StripHeight + DialogPlace.Margin) - DialogPlace.Margin;
				float rest = dialog.rect.height - ((RectTransform)Body.transform).rect.height;
				float least = Mathf.Max(LeastBodyHeight, Mathf.Max(Sidebar == null ? 0f : LayoutUtility.GetMinHeight(Sidebar), Content == null ? 0f : LayoutUtility.GetMinHeight(Content)));
				float high = Mathf.Clamp(room - rest, least, Mathf.Max(least, BodyHeight + UiScale.Spare(window.rect.size).y));
				if (Mathf.Abs(high - Body.preferredHeight) > 1f)
				{
					Body.preferredHeight = high;
					LayoutRebuilder.MarkLayoutForRebuild(dialog);
					return;
				}
				Widen(dialog, window);
			}

			private Vector2 widenedFor;

			/// <summary>While a list filling the section shown (SearchList.FillHeight) has room for fewer than ListRows rows at the body's height (a banner and a long language's wrapped lines taking the dialog's height), the dialog gets wider, a step at a time up to the window's width, so its wrapped lines take fewer lines and give the list their height; never narrower again while it shows at this window size (at another, it starts again from Width).</summary>
			private void Widen(RectTransform dialog, RectTransform window)
			{
				if (Content == null || dialog.rect.width <= 0f)
				{
					return;
				}
				if (widenedFor != window.rect.size)
				{
					bool resized = widenedFor != Vector2.zero;
					widenedFor = window.rect.size;
					if (resized && !Mathf.Approximately(dialog.sizeDelta.x, Width))
					{
						dialog.sizeDelta = new Vector2(Width, dialog.sizeDelta.y);
						LayoutRebuilder.MarkLayoutForRebuild(dialog);
						return;
					}
				}
				bool cramped = Content.GetComponentsInChildren<ScrollRect>().Any(list =>
				{
					LayoutElement size = list.GetComponent<LayoutElement>();
					float tall = ((RectTransform)list.transform).rect.height;
					return size != null && size.flexibleHeight > 0f && tall > 1f && tall < RunSetupUi.Rows(ListRows) - 1f;
				});
				StudioApp app = GetComponentInParent<StudioApp>();
				float most = window.rect.width - 2f * DialogPlace.Margin - (app != null ? app.DialogClear : 0f);
				if (!cramped || dialog.sizeDelta.x >= most - 0.5f)
				{
					return;
				}
				dialog.sizeDelta = new Vector2(Mathf.Min(most, dialog.sizeDelta.x + WidenStep), dialog.sizeDelta.y);
				LayoutRebuilder.MarkLayoutForRebuild(dialog);
			}
		}

		/// <summary>Follows the link's connection, state and test facts until the dialog is gone; asks the game which profile it is on once, when connected and it hasn't said.</summary>
		private void Watch()
		{
			if (Link == null)
			{
				return;
			}
			follow = () =>
			{
				if (answer == null)
				{
					Link.ConnectionChanged -= follow;
					Link.StateChanged -= follow;
					Link.RunSetupChanged -= follow;
					return;
				}
				AskProfile();
				Refresh();
				Follow();
			};
			Link.ConnectionChanged += follow;
			Link.StateChanged += follow;
			Link.RunSetupChanged += follow;
			AskProfile();
		}

		/// <summary>Asks the game for its profiles once a connection, when it is connected and hasn't said which profile it is on.</summary>
		private void AskProfile()
		{
			if (Link == null || !Link.Connected)
			{
				askedProfile = false;
				return;
			}
			if (askedProfile || Facts.Profile.Known)
			{
				return;
			}
			askedProfile = true;
			Link.ListProfiles(reply =>
			{
				if (answer != null && !reply.Ok && reply.FromGame)
				{
					Say(RunSetupUi.Cant(reply.Reply), true);
				}
			});
		}
	}
}
