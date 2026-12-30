using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The game's test profiles (GAME-LINK-PROTOCOL phase 2), kept apart from the player's own profile and its three save slots: which profile the game is on, Back to your own profile, a fresh throwaway (confirmed when one is there to wipe), the saved ones (Use, Copy under a new name, Delete confirmed; the one in use not deletable) and a new one made and used by name; each switch said on the answer's line, the list asked of the game again after each change; during a test fight each switch leaves it first (its buttons say so) and the card of the profile in use offers Leave the test fight, saying a test fight is going on under its title in place of what the profile is (that on its title's hover), beside Leave the test fight, so the saved profiles keep their room; a throwaway's note that can't sit beside its title keeps to one line.</summary>
	public sealed class ProfilesDialog : StudioPage
	{
		/// <summary>The dialog's width, in canvas units (as wide as the other test controls, so its notes take fewer lines and the list more room).</summary>
		public const float Width = TestControlsDialog.Width;

		/// <summary>The space between the dialog's parts, in canvas units (closer than other dialogs', so the saved profiles keep three rows during a test fight in longer languages).</summary>
		public const float Spacing = 8f;

		/// <summary>The most lines the intro takes (a longer one ends in "…", whole on hover); the dialog widens for a longer language to keep it to one line fewer (Wide), so the third is only taken beside a docked tutorial card.</summary>
		public const int IntroLines = 3;

		/// <summary>The height of From your save… beside the saved profiles' heading (about the heading's own, so the row grows no taller), in canvas units.</summary>
		public const float HeadingButtonHeight = 36f;

		/// <summary>The saved profiles' list's height with none or one saved, in canvas units; with more it is as tall as they are, giving height up for the dialog to fit the window (DialogPlace).</summary>
		public const float ListHeight = RunSetupUi.RowPitch;

		private StudioApp app;

		private GameLink link;

		private ProfilesAnswer listed;

		private bool asking;

		private bool listing;

		private string typed = "";

		private string said;

		private bool saidProblem;

		private TextMeshProUGUI inUseTitle;

		private string inUseMarked = "";

		private string inUseName;

		private string inUseWhole = "";

		private TextMeshProUGUI inUseLabel;

		private RectTransform inUseLine;

		private TextMeshProUGUI inUseText;

		private string inUseAbout;

		private TextMeshProUGUI answer;

		private TextMeshProUGUI nameNote;

		private TextMeshProUGUI empty;

		private ThemedButton back;

		private ThemedButton leave;

		private readonly List<(ThemedButton button, string name)> useButtons = new List<(ThemedButton, string)>();

		private readonly Dictionary<ThemedButton, (float least, float padding)> madeWidths = new Dictionary<ThemedButton, (float, float)>();

		private ThemedButton fresh;

		private ThemedButton make;

		private ThemedButton fromSave;

		private RectTransform listContent;

		private LayoutElement listSize;

		private readonly List<(ThemedButton button, Func<bool> when)> rowButtons = new List<(ThemedButton, Func<bool>)>();

		private Action follow;

		/// <summary>The dialog, its answer's line saying a text (a problem in the error colour) until the game answers something else.</summary>
		public ProfilesDialog(string said = null, bool problem = false)
		{
			this.said = said;
			saidProblem = problem;
		}

		/// <summary>Opens the dialog over the program's page.</summary>
		public static void Open(StudioApp app)
		{
			app.ShowDialog(new ProfilesDialog());
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("profiles.title");

		/// <summary>The test profiles the game listed last (none before it answered).</summary>
		public IReadOnlyList<TestProfile> Listed => listed?.Profiles ?? new TestProfile[0];

		/// <summary>The line of the game's last answer.</summary>
		public string Answer => answer == null ? "" : answer.text;

		/// <summary>The title of the card saying which profile the game is on.</summary>
		public string InUse => inUseTitle == null ? "" : inUseWhole;

		/// <summary>Lays out the heading with Close, the intro, the profile in use (with Back to your own profile on a test one), the throwaway, the saved profiles' list (its heading with From your save… at its right end, its note between them) and the new one's name with Make and use, and the answer's line (it and the name's note keep a line each, so a message coming never moves the field and its buttons), the dialog wider for a longer language so the intro, the throwaway's note and the saved profiles' note read whole (Wide); then asks the game for its profiles and follows the link.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			link = app.Link;
			panel.sizeDelta = new Vector2(Width, panel.sizeDelta.y);
			VerticalLayoutGroup column = panel.GetComponent<VerticalLayoutGroup>();
			if (column != null)
			{
				column.spacing = Spacing;
				column.padding = Ui.Pad(column.padding.left, column.padding.right, 20, 20);
			}
			HorizontalLayoutGroup head = Ui.Row(panel, 12f);
			TextMeshProUGUI heading = Ui.Text(head.transform, StudioText.Get("profiles.title"), 34f, true);
			Ui.Size(heading, flexibleWidth: 1f);
			Ui.Button(head.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 150f);
			TextMeshProUGUI intro = RunSetupUi.AtMost(RunSetupUi.Note(panel, StudioText.Get("profiles.intro", ("goto", StudioText.Get("goto.title")), ("run", StudioText.Get("run.title")))), IntroLines);
			VerticalLayoutGroup inUse = Ui.Card(panel, Ui.Pad(18, 14, 8, 10), 2f);
			HorizontalLayoutGroup inUseRow = Ui.Row(inUse.transform, 14f);
			VerticalLayoutGroup inUseWords = Ui.Column(inUseRow.transform, 2f);
			Ui.Size(inUseWords, flexibleWidth: 1f);
			HorizontalLayoutGroup titleLine = Ui.Row(inUseWords.transform, 12f, null, "In use line");
			titleLine.childAlignment = TextAnchor.LowerLeft;
			inUseLine = (RectTransform)titleLine.transform;
			inUseLabel = Ui.Text(inUseLine, StudioText.Get("profiles.in_use"), RunSetupUi.NoteSize - 1f, false, "muted");
			inUseLabel.enableWordWrapping = false;
			Ui.Size(inUseLabel).minWidth = inUseLabel.preferredWidth;
			inUseTitle = RunSetupUi.OneLine(Ui.Text(inUseLine, "", RunSetupUi.HeadingSize, true));
			Ui.Size(inUseTitle, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI title = inUseTitle;
			Ui.Tooltip(title, () => title == null ? null : InUseHover(title.text != inUseWhole));
			inUseText = RunSetupUi.AtMost(Ui.Text(inUseWords.transform, "", RunSetupUi.NoteSize, false, "muted"), 2);
			back = Ui.Button(inUseRow.transform, StudioText.Get("profiles.back"), BackToOwn, ButtonKind.Plain);
			leave = Ui.Button(inUseRow.transform, StudioText.Get("game.leave.button"), LeaveFight, ButtonKind.Go);
			leave.name = "Leave the test fight";
			VerticalLayoutGroup throwaway = Ui.Card(panel, Ui.Pad(18, 14, 8, 10), 2f);
			HorizontalLayoutGroup throwawayRow = Ui.Row(throwaway.transform, 14f);
			VerticalLayoutGroup throwawayWords = Ui.Column(throwawayRow.transform, 2f);
			Ui.Size(throwawayWords, flexibleWidth: 1f);
			TextMeshProUGUI throwawayTitle = Ui.Text(throwawayWords.transform, StudioText.Get("profiles.throwaway"), RunSetupUi.RowSize + 2f, true);
			TextMeshProUGUI throwawayText = RunSetupUi.Note(throwawayWords.transform, StudioText.Get("profiles.throwaway_text"));
			fresh = UiAnchors.Register("profiles.throwaway", Ui.Button(throwawayRow.transform, StudioText.Get("profiles.use_throwaway"), () => UseFresh(false), ButtonKind.Primary));
			float freshWide = Mathf.Max(fresh.label.GetPreferredValues(StudioText.Get("profiles.use_throwaway")).x, fresh.label.GetPreferredValues(StudioText.Get("profiles.leave_throwaway")).x) + 56f;
			HorizontalLayoutGroup savedHead = Ui.Row(panel, 16f, null, "Saved heading");
			TextMeshProUGUI savedTitle = Ui.Text(savedHead.transform, StudioText.Get("profiles.saved"), RunSetupUi.HeadingSize, true, "text", TextAlignmentOptions.MidlineLeft);
			savedTitle.enableWordWrapping = false;
			Ui.Size(savedTitle).minWidth = savedTitle.preferredWidth;
			TextMeshProUGUI savedText = Ui.Text(savedHead.transform, StudioText.Get("profiles.saved_text"), RunSetupUi.NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			fromSave = WorkbenchUi.Small(savedHead.transform, StudioText.Get("profiles.from_save"), CopyOwnSave, ButtonKind.Plain, 150f, HeadingButtonHeight);
			float fromWide = fromSave.GetComponent<LayoutElement>().preferredWidth;
			float wide = Wide(panel, Mathf.Max(LinesWidth(intro, IntroLines - 1), throwawayText.GetPreferredValues(throwawayText.text).x + 32f + 14f + freshWide, savedTitle.preferredWidth + savedText.GetPreferredValues(savedText.text).x + fromWide + 32f) + 72f + 4f);
			panel.sizeDelta = new Vector2(wide, panel.sizeDelta.y);
			if (!OnOneLine(throwawayWords, throwawayTitle, throwawayText, wide - 72f - 32f - 14f - freshWide))
			{
				RunSetupUi.AtMost(throwawayText, 2);
			}
			RunSetupUi.AtMost(savedText, 2);
			Ui.Size(savedText, flexibleWidth: 1f).minWidth = 0f;
			ScrollRect list = Ui.List(panel, out listContent, 6f);
			listSize = Ui.Size(list, height: ListHeight);
			empty = Ui.Text(listContent, StudioText.Get("profiles.none_saved"), RunSetupUi.NoteSize, false, "muted");
			HorizontalLayoutGroup newRow = Ui.Row(panel, 12f);
			RunSetupUi.Field(newRow.transform, StudioText.Get("profiles.name_hint"), typed, -1f, text =>
			{
				typed = text;
				Refresh();
			});
			make = Ui.Button(newRow.transform, StudioText.Get("profiles.make"), MakeAndUse, ButtonKind.Go);
			Ui.WhyDisabled(make, () =>
			{
				string why = WhyOff() ?? MakeWhy();
				return why != null && nameNote != null && nameNote.gameObject.activeInHierarchy && nameNote.text == why ? null : why;
			});
			foreach (ThemedButton button in new[] { fromSave, fresh, back, leave })
			{
				Ui.WhyDisabled(button, WhyOff);
			}
			VerticalLayoutGroup saying = Ui.Column(panel, 0f, null, "Said");
			nameNote = RunSetupUi.Note(saying.transform, "");
			answer = Ui.Text(saying.transform, "", RunSetupUi.NoteSize, false, "muted");
			Ui.Size(saying).minHeight = answer.GetPreferredValues("Ag").y;
			RunSetupUi.AtMost(nameNote, 2);
			RunSetupUi.AtMost(answer, 3);
			if (said != null)
			{
				Say(said, saidProblem);
			}
			Watch();
			List();
			Refresh();
		}

		/// <summary>Uses a fresh throwaway: asks first (ConfirmDialog) when there is one to wipe (the game lists one or is on it), unless confirmed.</summary>
		public void UseFresh(bool confirmed)
		{
			if (!CanAsk())
			{
				return;
			}
			bool something = Listed.Any(p => p.Throwaway) || link.RunSetup.Profile.Kind == ProfileKinds.Throwaway;
			if (something && !confirmed)
			{
				StudioApp at = app;
				at.ShowDialog(new ConfirmDialog(StudioText.Get("profiles.wipe.title"), StudioText.Get("profiles.wipe.text"), StudioText.Get("profiles.wipe.go"), () => Again(at).UseFresh(true), cancelled: () => Again(at)));
				return;
			}
			Switch(done => link.UseThrowawayProfile(done));
		}

		/// <summary>Uses a saved test profile by name (the game makes it when it is new).</summary>
		public void UseSaved(string name)
		{
			if (CanAsk() && !string.IsNullOrWhiteSpace(name))
			{
				Switch(done => link.UseSavedProfile(name.Trim(), done));
			}
		}

		/// <summary>Uses the saved test profile the name field names, made when new.</summary>
		public void MakeAndUse()
		{
			if (RunSetupUi.NameProblem(typed, null) == null)
			{
				UseSaved(typed);
			}
		}

		/// <summary>Goes back to the player's own profile.</summary>
		public void BackToOwn()
		{
			if (CanAsk())
			{
				Switch(done => link.UseGameProfile(done));
			}
		}

		/// <summary>Deletes a saved test profile: asks first (ConfirmDialog) unless confirmed; never the one in use.</summary>
		public void Delete(string name, bool confirmed)
		{
			if (!CanAsk() || link.RunSetup.Profile.IsSaved(name))
			{
				return;
			}
			if (!confirmed)
			{
				StudioApp at = app;
				at.ShowDialog(new ConfirmDialog(StudioText.Get("profiles.delete.title", ("name", name)), StudioText.Get("profiles.delete.text", ("name", name)), StudioText.Get("profiles.delete.go"), () => Again(at).Delete(name, true), cancelled: () => Again(at)).NameInTitle(StudioText.Get("profiles.delete.title", ("name", NameLine.Marker)), name));
				return;
			}
			Change(done => link.DeleteProfile(name, done), StudioText.Get("profiles.deleted", ("name", name)), name);
		}

		/// <summary>Opens the copy of a saved test profile under a new name (ProfileCopyDialog).</summary>
		public void Copy(string from)
		{
			if (CanAsk())
			{
				app.ShowDialog(new ProfileCopyDialog(from, Listed.Select(p => p.Name).ToList()));
			}
		}

		/// <summary>Opens a new saved test profile made from one of the player's own save slots, only read (ProfileCopyDialog).</summary>
		public void CopyOwnSave()
		{
			if (CanAsk())
			{
				app.ShowDialog(new ProfileCopyDialog(ProfileKinds.Game, Listed.Select(p => p.Name).ToList()));
			}
		}

		/// <summary>Copies a saved test profile (or, from game, one of the player's save slots: 1 to 3) under a new name, the name checked first.</summary>
		public void CopyAs(string from, string name, int slot = 0)
		{
			string trimmed = (name ?? "").Trim();
			if (CanAsk() && RunSetupUi.NameProblem(trimmed, Listed.Select(p => p.Name)) == null)
			{
				string what = from == ProfileKinds.Game ? StudioText.Get("profiles.copy.own_slot", ("slot", slot)) : from;
				Change(done => link.CopyProfile(from, trimmed, done, slot), StudioText.Get("profiles.copied", ("from", what), ("name", trimmed)), trimmed);
			}
		}

		/// <summary>This dialog shown again (after a confirm or the copy's dialog), saying what this one said.</summary>
		private ProfilesDialog Again(StudioApp at)
		{
			ProfilesDialog again = new ProfilesDialog(answer != null && answer.text.Length > 0 ? answer.text : said, saidProblem) { listed = listed, typed = typed };
			at.ShowDialog(again);
			return again;
		}

		/// <summary>Whether a request can go now: a game connected and nothing being asked.</summary>
		private bool CanAsk()
		{
			return link != null && link.Connected && !asking && answer != null;
		}

		/// <summary>Switches the game's profile (send sends the switch), leaving a test fight going on first (the game switches only once it is left): the line says so until the game answers, then which profile it is on, or why not; the list asked for again.</summary>
		private void Switch(Func<Action<GameReply>, int> send)
		{
			asking = true;
			bool leavesFirst = link.InTestFight;
			Say(leavesFirst ? StudioText.Get("game.leave.asking") : StudioText.Get("profiles.switching"), false);
			Refresh();
			link.LeavingFirst(() =>
			{
				if (answer == null)
				{
					return;
				}
				if (leavesFirst)
				{
					Say(StudioText.Get("profiles.switching"), false);
				}
				send(reply =>
				{
					if (answer == null)
					{
						return;
					}
					asking = false;
					Say(reply.Ok ? StudioText.Sentence(StudioText.Get("profiles.now_on", ("profile", Phrase(link.RunSetup.Profile)))) : RunSetupUi.Cant(reply, null, typed.Trim()), !reply.Ok);
					List();
					Refresh();
				});
			}, refused =>
			{
				if (answer == null)
				{
					return;
				}
				asking = false;
				Say(GameLink.LeftWords(refused), true);
				Refresh();
			});
		}

		/// <summary>Leave the test fight, on the card of the profile in use during one: the game asked to leave it (back to its title screen), its answer on the answer's line.</summary>
		public void LeaveFight()
		{
			if (!CanAsk())
			{
				return;
			}
			asking = true;
			Say(StudioText.Get("game.leave.asking"), false);
			Refresh();
			link.Leave(reply =>
			{
				if (answer == null)
				{
					return;
				}
				asking = false;
				Say(GameLink.LeftWords(reply), !reply.Ok);
				Refresh();
			});
		}

		/// <summary>Changes the profiles kept (send sends it): the line says done's words when the game did it, or why not; the list asked for again.</summary>
		private void Change(Func<Action<GameReply>, int> send, string done, string name)
		{
			asking = true;
			Say(StudioText.Get("testing.asking"), false);
			Refresh();
			send(reply =>
			{
				if (answer == null)
				{
					return;
				}
				asking = false;
				Say(reply.Ok ? StudioText.Sentence(done) : RunSetupUi.Cant(reply, name, name), !reply.Ok);
				List();
				Refresh();
			});
		}

		/// <summary>Asks the game for its test profiles, laying the list out again when it answers.</summary>
		private void List()
		{
			if (link == null || !link.Connected || listing)
			{
				return;
			}
			listing = true;
			link.ListProfiles(reply =>
			{
				listing = false;
				if (answer == null)
				{
					return;
				}
				if (reply.Ok)
				{
					listed = reply;
				}
				else if (reply.FromGame)
				{
					Say(StudioText.Sentence(StudioText.Get("profiles.cant_list", ("why", RunSetupUi.Why(reply.Reply)))), true);
				}
				Fill();
				Refresh();
			});
		}

		/// <summary>Lays the saved profiles out: each its name and when it was last used, with Use (In use for the one the game is on), Copy and Delete (not for the one in use).</summary>
		private void Fill()
		{
			if (listContent == null)
			{
				return;
			}
			RunSetupUi.Clear(listContent);
			rowButtons.Clear();
			useButtons.Clear();
			List<TestProfile> saved = Listed.Where(p => !p.Throwaway).ToList();
			if (listSize != null)
			{
				listSize.preferredHeight = RunSetupUi.Rows(Mathf.Max(1, saved.Count));
			}
			if (saved.Count == 0)
			{
				empty = Ui.Text(listContent, StudioText.Get("profiles.none_saved"), RunSetupUi.NoteSize, false, "muted");
				return;
			}
			empty = null;
			foreach (TestProfile profile in saved)
			{
				string name = profile.Name;
				string when = profile.LastUsed == null ? StudioText.Get("profiles.never_used") : StudioText.Get("profiles.last_used", ("when", RunSetupUi.When(profile.LastUsed)));
				HorizontalLayoutGroup row = RunSetupUi.CardRow(listContent, name, when, out VerticalLayoutGroup _);
				bool inUse = link.RunSetup.Profile.IsSaved(name);
				ThemedButton use = RunSetupUi.Small(row.transform, inUse ? StudioText.Get("profiles.in_use_tag") : StudioText.Get("common.use"), () => UseSaved(name), ButtonKind.Primary, 110f);
				rowButtons.Add((use, () => !link.RunSetup.Profile.IsSaved(name)));
				useButtons.Add((use, name));
				Ui.WhyDisabled(use, () => WhyOff() ?? (link.RunSetup.Profile.IsSaved(name) ? StudioText.Sentence(StudioText.Get("profiles.why.using", ("name", name))) : null));
				ThemedButton copy = RunSetupUi.Small(row.transform, StudioText.Get("profiles.copy"), () => Copy(name), ButtonKind.Plain, 110f);
				rowButtons.Add((copy, null));
				Ui.WhyDisabled(copy, WhyOff);
				ThemedButton delete = RunSetupUi.Small(row.transform, StudioText.Get("profiles.delete"), () => Delete(name, false), ButtonKind.Danger, 110f);
				rowButtons.Add((delete, () => !link.RunSetup.Profile.IsSaved(name)));
				Ui.WhyDisabled(delete, () => WhyOff() ?? (link.RunSetup.Profile.IsSaved(name) ? StudioText.Sentence(StudioText.Get("testing.why.in_use", ("name", name))) : null));
			}
		}

		/// <summary>Shows the dialog as the link is now: which profile the game is on and what that means, Back to your own profile on a test one, and which buttons work (nothing while no game is connected or the game is asked; a new name checked as it is typed).</summary>
		private void Refresh()
		{
			if (answer == null)
			{
				return;
			}
			bool connected = link != null && link.Connected;
			ActiveProfile profile = connected ? link.RunSetup.Profile : ActiveProfile.Unknown;
			if (!connected)
			{
				InUseTitle(StudioText.Get("testing.no_game"), null);
				inUseText.text = FightDialog.NoGame(app);
			}
			else if (!profile.Known)
			{
				InUseTitle(StudioText.Get("profiles.unknown"), null);
				inUseText.text = StudioText.Get("testing.asking_profile");
			}
			else
			{
				if (profile.Kind == ProfileKinds.Game || profile.Kind == ProfileKinds.Throwaway)
				{
					InUseTitle(Heading(profile), null);
				}
				else
				{
					InUseTitle(StudioText.Get("profiles.kind.saved", ("name", NameLine.Marker)), profile.Name ?? "");
				}
				inUseText.text = profile.Kind == ProfileKinds.Game ? StudioText.Get("profiles.kind.game_text", ("goto", StudioText.Get("goto.title")), ("run", StudioText.Get("run.title"))) : profile.Kind == ProfileKinds.Throwaway ? StudioText.Get("profiles.kind.throwaway_text") : StudioText.Get("profiles.kind.saved_text");
			}
			bool can = connected && !asking;
			bool fight = connected && link.InTestFight;
			inUseAbout = fight ? inUseText.text : null;
			if (fight)
			{
				inUseText.text = StudioText.Get("profiles.in_test_fight");
			}
			inUseText.color = StudioTheme.Current.ColorOf(fight ? "text" : "muted");
			back.gameObject.SetActive(profile.IsTest && !fight);
			back.interactable = can;
			leave.gameObject.SetActive(fight);
			PlaceInUseTitle(profile.IsTest && !fight ? back : fight ? leave : null);
			leave.interactable = can;
			fresh.interactable = can;
			Relabel(fresh, fight ? StudioText.Get("profiles.leave_throwaway") : StudioText.Get("profiles.use_throwaway"));
			Relabel(make, fight ? StudioText.Get("profiles.leave_make") : StudioText.Get("profiles.make"));
			useButtons.RemoveAll(b => b.button == null);
			foreach ((ThemedButton button, string name) in useButtons)
			{
				Relabel(button, link.RunSetup.Profile.IsSaved(name) ? StudioText.Get("profiles.in_use_tag") : fight ? StudioText.Get("profiles.leave_use") : StudioText.Get("common.use"));
			}
			fromSave.interactable = can;
			string problem = typed.Trim().Length == 0 ? null : RunSetupUi.NameProblem(typed, null);
			bool exists = Listed.Any(p => !p.Throwaway && string.Equals(p.Name, typed.Trim(), StringComparison.OrdinalIgnoreCase));
			bool inUseTyped = connected && link.RunSetup.Profile.IsSaved(typed.Trim());
			make.interactable = can && typed.Trim().Length > 0 && problem == null && !inUseTyped;
			nameNote.text = problem != null ? StudioText.Sentence(problem) : inUseTyped ? StudioText.Sentence(StudioText.Get("profiles.why.using", ("name", typed.Trim()))) : exists ? StudioText.Get("profiles.name_exists", ("make", StudioText.Get("profiles.make"))) : "";
			nameNote.color = StudioTheme.Current.ColorOf(problem != null ? "error" : "muted");
			nameNote.gameObject.SetActive(nameNote.text.Length > 0);
			answer.gameObject.SetActive(nameNote.text.Length == 0 || (saidProblem && answer.text.Length > 0));
			rowButtons.RemoveAll(b => b.button == null);
			foreach ((ThemedButton button, Func<bool> when) in rowButtons)
			{
				button.interactable = can && (when == null || when());
			}
		}

		/// <summary>What the in-use card's title says on hover: its whole words when shortened, and during a test fight what the profile is (its note's words, which the fight's note takes the place of), on a line of its own; null for nothing.</summary>
		private string InUseHover(bool shortened)
		{
			string whole = shortened ? inUseWhole : null;
			if (string.IsNullOrEmpty(inUseAbout))
			{
				return whole;
			}
			return whole == null ? inUseAbout : string.Join(System.Environment.NewLine, whole, inUseAbout);
		}

		/// <summary>The fewest letters of the profile's name the in-use title keeps beside "In use now" (else the label goes above it).</summary>
		public const int LeastInUseName = 12;

		/// <summary>Keeps the in-use card's title to show: marked holds NameLine.Marker where the name goes (none: no name).</summary>
		private void InUseTitle(string marked, string name)
		{
			inUseMarked = marked ?? "";
			inUseName = name;
			inUseWhole = name == null ? inUseMarked : inUseMarked.Replace(NameLine.Marker, name);
		}

		/// <summary>Lays the in-use card's title out beside the card's button (button: the one shown, or null): "In use now" on the title's line when they fit with at least LeastInUseName letters of the name, else on a line of its own above the title, so a long profile name keeps its room; the name shortened with "…" so the rest of the title stays whole (NameLine.Fit, the whole title on hover).</summary>
		private void PlaceInUseTitle(ThemedButton button)
		{
			if (inUseLabel == null || inUseLine == null || inUseTitle == null)
			{
				return;
			}
			LayoutElement buttonSize = button == null ? null : button.GetComponent<LayoutElement>();
			float room = Width - 72f - 32f - (button == null ? 0f : 14f + (buttonSize != null ? buttonSize.preferredWidth : 0f));
			string name = inUseName ?? "";
			string least = name.Length <= LeastInUseName ? name : name.Substring(0, LeastInUseName) + "…";
			float label = inUseLabel.preferredWidth + 12f;
			bool beside = label + inUseTitle.GetPreferredValues(inUseName == null ? inUseMarked : inUseMarked.Replace(NameLine.Marker, least)).x <= room;
			Transform parent = beside ? inUseLine : inUseLine.parent;
			if (inUseLabel.transform.parent != parent)
			{
				inUseLabel.transform.SetParent(parent, false);
				inUseLabel.transform.SetSiblingIndex(0);
			}
			string marked = inUseMarked;
			inUseTitle.text = inUseName == null ? inUseMarked : NameLine.Fit(inUseTitle, room - (beside ? label : 0f) - 2f, inUseName, shown => marked.Replace(NameLine.Marker, shown));
		}

		/// <summary>Why the dialog's buttons are off now (no game, the game being asked), as a sentence; null while they work.</summary>
		private string WhyOff()
		{
			if (link == null || !link.Connected)
			{
				return FightDialog.NoGame(app);
			}
			return asking ? StudioText.Get("testing.asking") : null;
		}

		/// <summary>Why Make and use is off for the name typed (none typed, a name it can't have, the profile in use), as a sentence; null when it isn't.</summary>
		private string MakeWhy()
		{
			string name = typed.Trim();
			if (name.Length == 0)
			{
				return StudioText.Sentence(StudioText.Get("profiles.why.type_name"));
			}
			string problem = RunSetupUi.NameProblem(typed, null);
			if (problem != null)
			{
				return StudioText.Sentence(problem);
			}
			return link != null && link.RunSetup.Profile.IsSaved(name) ? StudioText.Sentence(StudioText.Get("profiles.why.using", ("name", name))) : null;
		}

		/// <summary>Puts a card's title and its note on one line (the note after the title, a gap between) when both fit in a width, else leaves them one under the other; whether it did.</summary>
		/// <summary>The dialog's width for a width its words want: Width at least, wider for a longer language up to the window's width (never less than Ui.Reference's, the least window a UI size is offered for; not laid out yet, it reads smaller), less DialogPlace.Margin each side, in canvas units; DialogPlace narrows it again beside a docked tutorial card (its notes and its intro then take a line more).</summary>
		private static float Wide(RectTransform panel, float wanted)
		{
			RectTransform window = panel.parent as RectTransform;
			float room = Mathf.Max(window != null ? window.rect.width : 0f, Ui.Reference.x) - 2f * DialogPlace.Margin;
			return Mathf.Max(Width, Mathf.Min(Mathf.Ceil(wanted), room));
		}

		/// <summary>The least width a text reads whole in, on at most a number of lines, in canvas units.</summary>
		private static float LinesWidth(TMP_Text text, int lines)
		{
			float one = text.GetPreferredValues(text.text).x;
			bool wrapping = text.enableWordWrapping;
			text.enableWordWrapping = true;
			string sample = "Ag";
			for (int i = 1; i < lines; i++)
			{
				sample += "\nAg";
			}
			float tall = text.GetPreferredValues(sample).y + 1f;
			float low = Mathf.Ceil(one / Mathf.Max(1, lines));
			float high = one;
			while (high - low > 4f)
			{
				float middle = Mathf.Ceil((low + high) / 2f);
				if (text.GetPreferredValues(text.text, middle, 0f).y <= tall)
				{
					high = middle;
				}
				else
				{
					low = middle;
				}
			}
			text.enableWordWrapping = wrapping;
			return high + 4f;
		}

		private static bool OnOneLine(VerticalLayoutGroup words, TextMeshProUGUI title, TextMeshProUGUI note, float width)
		{
			if (title.GetPreferredValues(title.text).x + 16f + note.GetPreferredValues(note.text).x > width)
			{
				return false;
			}
			HorizontalLayoutGroup line = Ui.Row(words.transform, 16f, null, "Title and note");
			line.childAlignment = TextAnchor.LowerLeft;
			title.transform.SetParent(line.transform, false);
			note.transform.SetParent(line.transform, false);
			title.enableWordWrapping = false;
			Ui.Size(title).minWidth = title.preferredWidth;
			Ui.Size(note, flexibleWidth: 1f);
			return true;
		}

		/// <summary>Gives a button another label, as wide as it needs (never narrower than it was made, its own padding kept), so a longer label fits and a shorter one gives the room back.</summary>
		private void Relabel(ThemedButton button, string text)
		{
			if (button == null || button.label == null || button.label.text == text)
			{
				return;
			}
			LayoutElement size = button.GetComponent<LayoutElement>();
			if (size != null && !madeWidths.ContainsKey(button))
			{
				madeWidths[button] = (size.minWidth, Mathf.Max(26f, size.minWidth - button.label.GetPreferredValues(button.label.text).x));
			}
			button.label.text = text;
			if (size == null)
			{
				return;
			}
			(float least, float padding) made = madeWidths[button];
			float wide = Mathf.Max(made.least, button.label.GetPreferredValues(text).x + made.padding);
			size.preferredWidth = wide;
			size.minWidth = wide;
		}

		/// <summary>Shows a text on the answer's line, in the error colour when it is a problem.</summary>
		private void Say(string text, bool problem)
		{
			said = text;
			saidProblem = problem;
			answer.text = text ?? "";
			answer.color = StudioTheme.Current.ColorOf(problem ? "error" : "text");
		}

		/// <summary>Follows the link until the dialog is gone: connected again, the list asked for; the profile changed, shown.</summary>
		private void Watch()
		{
			if (link == null)
			{
				return;
			}
			follow = () =>
			{
				if (answer == null)
				{
					link.ConnectionChanged -= follow;
					link.RunSetupChanged -= follow;
					link.StateChanged -= follow;
					return;
				}
				if (link.Connected && listed == null)
				{
					List();
				}
				Refresh();
			};
			link.ConnectionChanged += follow;
			link.RunSetupChanged += follow;
			link.StateChanged += follow;
		}

		/// <summary>A profile as a heading: your own profile, the throwaway test profile, the saved test profile's name.</summary>
		public static string Heading(ActiveProfile profile)
		{
			switch (profile.Kind)
			{
				case ProfileKinds.Game:
					return StudioText.Get("profiles.kind.game");
				case ProfileKinds.Throwaway:
					return StudioText.Get("profiles.kind.throwaway");
				default:
					return StudioText.Get("profiles.kind.saved", ("name", profile.Name ?? ""));
			}
		}

		/// <summary>A profile as words inside a sentence: your own profile, the throwaway test profile, the saved test profile and its name.</summary>
		public static string Phrase(ActiveProfile profile)
		{
			switch (profile.Kind)
			{
				case ProfileKinds.Game:
					return StudioText.Get("profiles.phrase.game");
				case ProfileKinds.Throwaway:
					return StudioText.Get("profiles.phrase.throwaway");
				default:
					return StudioText.Get("profiles.phrase.saved", ("name", profile.Name ?? ""));
			}
		}
	}

	/// <summary>Copying a saved test profile under a new name, or making one from one of the player's own save slots (from: game; the slot picked, the save only read): the name (checked against the profiles there are as it is typed), Cancel and Copy it, both back to the profiles.</summary>
	public sealed class ProfileCopyDialog : StudioPage
	{
		/// <summary>The player's save slots.</summary>
		public const int Slots = 3;

		private readonly string from;

		private readonly IReadOnlyList<string> taken;

		private string name;

		private int slot = 1;

		/// <summary>The copy of a profile (from: its name, or ProfileKinds.Game for one of the player's slots), names taken already given.</summary>
		public ProfileCopyDialog(string from, IReadOnlyList<string> taken)
		{
			this.from = from;
			this.taken = taken ?? new string[0];
			name = OwnSave ? RunSetupUi.FitName(StudioText.Get("profiles.copy.own_suggested")) : Suggested(from, this.taken);
		}

		/// <summary>The most copies' numbers tried for a free name.</summary>
		public const int MostCopies = 99;

		/// <summary>The name a copy of a profile is offered ("Bog tests copy", then "Bog tests copy 2", "Bog tests copy 3" while those are taken; a copy of a copy numbered from its source's name, not given another "copy"), the source's name shortened as much as the name's most letters need for the whole suggestion (its "copy" and number kept whole) to fit, and never the source's own name or another taken one.</summary>
		public static string Suggested(string from, IReadOnlyList<string> taken)
		{
			string source = Uncopied(from ?? "", out int copied);
			IReadOnlyList<string> names = taken ?? new string[0];
			for (int number = copied + 1; number <= MostCopies; number++)
			{
				for (int keep = source.Length; keep > 0; keep--)
				{
					string start = source.Substring(0, keep).TrimEnd();
					string whole = Tidy(number == 1 ? StudioText.Get("profiles.copy.suggested", ("name", start)) : StudioText.Get("profiles.copy.suggested_n", ("name", start), ("n", number)));
					if (whole.Length > RunSetupUi.LongestName)
					{
						continue;
					}
					if (!names.Any(t => string.Equals(t, whole, StringComparison.OrdinalIgnoreCase)))
					{
						return whole;
					}
					break;
				}
			}
			return RunSetupUi.FitName(StudioText.Get("profiles.copy.suggested", ("name", source)));
		}

		/// <summary>A profile's name without the "copy" (and number) a copy's suggested name ends in, as the language words it ("Bog tests copy 2" is "Bog tests"); the name as it is when it doesn't end so.</summary>
		public static string Uncopied(string name)
		{
			return Uncopied(name, out int _);
		}

		/// <summary>Uncopied, and which copy the name says it is (1 for "copy", n for "copy n", 0 for none).</summary>
		public static string Uncopied(string name, out int copy)
		{
			copy = 0;
			const char Name = '\u0001';
			const char Number = '\u0002';
			foreach (string template in new[] { StudioText.Get("profiles.copy.suggested_n", ("name", Name.ToString()), ("n", Number.ToString())), StudioText.Get("profiles.copy.suggested", ("name", Name.ToString())) })
			{
				string expression = "^" + string.Concat(Tidy(template, Name.ToString() + Number).Select(c => c == Name ? "(?<name>.+)" : c == Number ? "(?<n>[0-9]{1,4})" : System.Text.RegularExpressions.Regex.Escape(c.ToString()))) + "$";
				System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(name ?? "", expression, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
				if (match.Success && match.Groups["name"].Value.Trim().Length > 0)
				{
					copy = match.Groups["n"].Success ? int.Parse(match.Groups["n"].Value, System.Globalization.CultureInfo.InvariantCulture) : 1;
					return match.Groups["name"].Value.Trim();
				}
			}
			return name ?? "";
		}

		/// <summary>A name with only the letters, digits, spaces, - and _ a test profile's name may have (and the characters keep names), spaces run together (RunSetupUi.FitName without its cut).</summary>
		private static string Tidy(string name, string keep = "")
		{
			string kept = new string((name ?? "").Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || keep.IndexOf(c) >= 0).ToArray());
			return System.Text.RegularExpressions.Regex.Replace(kept, " +", " ").Trim();
		}

		/// <summary>Whether it copies one of the player's own slots.</summary>
		private bool OwnSave => from == ProfileKinds.Game;

		/// <summary>What the dialog is.</summary>
		public override string Title => OwnSave ? StudioText.Get("profiles.copy.own_title") : StudioText.Get("profiles.copy.title", ("name", from));

		/// <summary>Lays out the title, what a copy is, the slot (from the player's own), the name with its check, and Cancel and Copy it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			if (OwnSave)
			{
				RunSetupUi.OneLine(Ui.Text(panel, Title, 32f, true));
			}
			else
			{
				ConfirmDialog.OneLineTitle(panel, StudioText.Get("profiles.copy.title", ("name", NameLine.Marker)), from, Title);
			}
			Ui.Text(panel, OwnSave ? StudioText.Get("profiles.copy.own_text") : StudioText.Get("profiles.copy.text", ("name", from)), Ui.BodySize, false, "text");
			List<ThemedButton> slots = new List<ThemedButton>();
			if (OwnSave)
			{
				HorizontalLayoutGroup row = Ui.Row(panel, 10f);
				for (int i = 1; i <= Slots; i++)
				{
					int picked = i;
					slots.Add(Ui.Button(row.transform, StudioText.Get("profiles.copy.slot", ("slot", i)), () => Pick(picked), ButtonKind.Plain));
				}
				Pick(slot);
			}
			TMP_InputField field = RunSetupUi.Field(panel, StudioText.Get("profiles.copy.hint"), name, -1f, null);
			TextMeshProUGUI note = Ui.Text(panel, "", RunSetupUi.NoteSize, false, "error");
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), () => app.ShowDialog(new ProfilesDialog()), ButtonKind.Plain, 170f);
			ThemedButton copy = Ui.Button(buttons.transform, StudioText.Get("profiles.copy.go"), () =>
			{
				ProfilesDialog profiles = new ProfilesDialog();
				app.ShowDialog(profiles);
				profiles.CopyAs(from, name, OwnSave ? slot : 0);
			}, ButtonKind.Go, 200f);
			Ui.WhyDisabled(copy, () =>
			{
				string problem = RunSetupUi.NameProblem(name, taken);
				return problem == null ? null : StudioText.Sentence(problem);
			});
			field.onValueChanged.AddListener(text =>
			{
				name = text;
				Check();
			});
			Check();
			if (Application.isPlaying)
			{
				field.ActivateInputField();
			}
			void Check()
			{
				string problem = RunSetupUi.NameProblem(name, taken);
				copy.interactable = problem == null;
				note.text = problem == null ? "" : StudioText.Sentence(problem);
			}
			void Pick(int picked)
			{
				slot = picked;
				for (int i = 0; i < slots.Count; i++)
				{
					RunSetupUi.Picked(slots[i], i + 1 == slot);
				}
			}
		}
	}
}
