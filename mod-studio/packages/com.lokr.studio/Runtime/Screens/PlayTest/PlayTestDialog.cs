using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Play test: a fight in the running game made the way the modder wants it (the link's playtest): an encounter chosen from a searchable list (the game's and the mods'; an id not in it can be played as typed), a party of up to the game's party size (the game's heroes and the mods' characters, each at a level with its skill picked at each level, the game's default until one is picked), a seed (blank: a new one each time; the one the game used is shown after starting and can be kept), and Play; saved setups beside it, each played again with one click, renamed or deleted. It stays open after starting (the bar says it too), and keeps what was set up when closed, so opening it again goes on from there.</summary>
	public sealed partial class PlayTestDialog : StudioPage
	{
		/// <summary>The dialog's width while setting up, in canvas units (pickers use the app's dialog width).</summary>
		public const float FormWidth = 1500f;

		/// <summary>The least width of each of the two columns (the encounter, the seed and the saved setups; the party), in canvas units: they share the dialog's width equally whatever they hold (a long name or a longer language never moves where one ends and the other starts), and never narrower than this.</summary>
		public const float SideWidth = 540f;

		/// <summary>The height of the saved setups' list before it is fitted to the room the dialog has, in canvas units.</summary>
		public const float SetupsHeight = 200f;

		/// <summary>The least height the saved setups' list keeps when the dialog is short of room (about one setup), in canvas units.</summary>
		public const float LeastSetups = 110f;

		/// <summary>The height the saved setups' list asks for whatever it holds (less when the window is short of room; it scrolls beyond), so saving one never moves the name to save under and Save, in canvas units.</summary>
		public const float MostSetups = 520f;

		/// <summary>How far the dialog's top stays below the window's, in canvas units (pinned, so it doesn't move as its content changes).</summary>
		public const float Top = 8f;

		/// <summary>The room kept under the dialog, in canvas units; past it, the dialog's middle scrolls.</summary>
		public const float BottomRoom = 20f;

		/// <summary>The height of a picker's list, in canvas units.</summary>
		public const float PickerHeight = 430f;

		/// <summary>The most rows a picker shows at once (type to narrow).</summary>
		public const int MostShown = 60;

		/// <summary>About how long the game can take to start a fight, in seconds, as the dialog says while it waits.</summary>
		public const int WaitSeconds = 20;

		private static PlayTestDialog last;

		private PlayTestChoices choices;

		private PlayTestSetup setup;

		private StudioApp app;

		private Mode mode;

		private int member = -1;

		private int pickLevel;

		private string search = "";

		private string selected;

		private string nameTyped = "";

		private string seedTyped = "";

		private bool asking;

		private string said;

		private bool saidProblem;

		private int? usedSeed;

		private string playingChanged;

		private string renaming;

		private string renameTyped = "";

		private string deleting;

		private float setupsAt = 1f;

		private RectTransform loadedRow;

		private ThemedButton go;

		private TextMeshProUGUI answer;

		private ThemedButton save;

		private TextMeshProUGUI saveNote;

		private ThemedButton renameButton;

		private readonly List<ThemedButton> plays = new List<ThemedButton>();

		/// <summary>The dialog over these choices, setting up a copy of a setup (a new one, Fresh, unless given).</summary>
		public PlayTestDialog(PlayTestChoices choices, PlayTestSetup setup = null)
		{
			this.choices = choices ?? new PlayTestChoices(null, null);
			this.setup = setup?.Copy() ?? this.choices.Fresh();
			seedTyped = SeedText(this.setup.Seed);
		}

		private enum Mode
		{
			Form,
			Encounter,
			Member,
			Skill
		}

		/// <summary>The dialog opened last (kept when it closes, so the next Open goes on from it), or null.</summary>
		public static PlayTestDialog Last => last;

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("playtest.title");

		/// <summary>What it plays: the setup being made.</summary>
		public PlayTestSetup Setup => setup;

		/// <summary>The choices it offers.</summary>
		public PlayTestChoices Choices => choices;

		/// <summary>The saved setup last loaded or saved, or null.</summary>
		public string Selected => selected;

		/// <summary>The seed the game said it used for the last play test started here, or null.</summary>
		public int? UsedSeed => usedSeed;

		/// <summary>The answer line's words now.</summary>
		public string Said => answer == null ? "" : answer.text;

		/// <summary>Play, while setting up (null in a picker).</summary>
		public ThemedButton PlayButton => go;

		/// <summary>The saved setups' Play, in the list's order (none in a picker).</summary>
		public IReadOnlyList<ThemedButton> SetupPlayButtons => plays;

		/// <summary>How Open reads the choices for a mods folder (null: none): PlayTestChoices.Load, the game's content and the folder's mods read again (a test gives choices of its own).</summary>
		public static Func<string, PlayTestChoices> ChoicesOf = PlayTestChoices.Load;

		/// <summary>Opens the dialog (the Game drop-down's Play test): the choices read again from the program's mods folder (its characters as they are saved now), going on from the last one opened if any, else a new setup.</summary>
		public static void Open(StudioApp app)
		{
			string folder = StudioSettings.ModsFolder;
			PlayTestChoices read = ChoicesOf(folder != null && Directory.Exists(folder) ? folder : null);
			Show(app, last != null ? last.Over(read) : new PlayTestDialog(read));
		}

		/// <summary>Opens the dialog with these units in its party (a mod page's Fight with it: the character), first and in this order, the rest of the party set up before kept after them up to the party's size (each one new at level 1), the encounter and seed as they were (Open).</summary>
		public static void Open(StudioApp app, IEnumerable<string> party)
		{
			Open(app);
			PlayTestDialog dialog = last;
			if (dialog == null)
			{
				return;
			}
			dialog.setup.Party = PartyFirst(dialog.setup.Party, party, PlayTestChoices.MostInParty);
			dialog.Rebuild();
		}

		/// <summary>A party with these units first, in this order (each as it was in the party, else new at level 1), then the rest of the party as it was, kept to most members (never fewer than the units asked for).</summary>
		public static List<PlayTestMember> PartyFirst(IEnumerable<PlayTestMember> party, IEnumerable<string> first, int most)
		{
			List<PlayTestMember> had = (party ?? Enumerable.Empty<PlayTestMember>()).Where(m => m != null).ToList();
			List<string> wanted = (first ?? Enumerable.Empty<string>()).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
			List<PlayTestMember> members = wanted.Select(id => had.FirstOrDefault(m => m.Unit == id) ?? new PlayTestMember { Unit = id, Level = 1 }).ToList();
			members.AddRange(had.Where(m => !wanted.Contains(m.Unit)));
			return members.Take(Math.Max(wanted.Count, most)).ToList();
		}

		/// <summary>Shows a dialog, kept as the one to go on from.</summary>
		public static void Show(StudioApp app, PlayTestDialog dialog)
		{
			last = dialog;
			dialog.mode = Mode.Form;
			app.ShowDialog(dialog);
		}

		/// <summary>Lays out the setting up (the encounter, the seed and the saved setups beside the party, the answer, Close and Play) or, while one is being chosen, a picker of encounters, units or a level's skills.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			go = null;
			answer = null;
			save = null;
			saveNote = null;
			renameButton = null;
			loadedRow = null;
			plays.Clear();
			if (mode != Mode.Form)
			{
				panel.sizeDelta = new Vector2(StudioApp.DialogWidth, panel.sizeDelta.y);
				BuildPicker(panel);
				return;
			}
			panel.sizeDelta = new Vector2(FormWidth, panel.sizeDelta.y);
			panel.anchorMin = new Vector2(0.5f, 1f);
			panel.anchorMax = new Vector2(0.5f, 1f);
			panel.pivot = new Vector2(0.5f, 1f);
			panel.anchoredPosition = new Vector2(0f, -Top);
			Ui.Text(panel, StudioText.Get("playtest.title"), 32f, true);
			Ui.Text(panel, StudioText.Get("playtest.intro"), 20f, false, "muted");
			ScrollRect middle = Ui.List(panel, out RectTransform middleContent, 0f);
			LeftAligned(middle);
			HorizontalLayoutGroup body = Ui.Row(middleContent, 28f);
			body.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup side = Ui.Column(body.transform, 10f);
			LayoutElement sideSize = Ui.Size(side, SideWidth, flexibleWidth: 1f);
			sideSize.minWidth = SideWidth;
			VerticalLayoutGroup party = Ui.Column(body.transform, 10f);
			LayoutElement partySize = Ui.Size(party, SideWidth, flexibleWidth: 1f);
			partySize.minWidth = SideWidth;
			BuildEncounter(side.transform);
			BuildSeed(side.transform);
			ScrollRect setups = BuildSetups(side.transform);
			BuildParty(party.transform);
			HorizontalLayoutGroup bottom = Ui.Row(panel, 12f);
			answer = Ui.Text(bottom.transform, "", 20f, false, "muted", TextAlignmentOptions.Left);
			Ui.Size(answer, flexibleWidth: 1f);
			Ui.Button(bottom.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 170f);
			here = UiAnchors.Register("playtest.in_studio", Ui.Button(bottom.transform, StudioText.Get("playtest.in_studio"), () => PlayHere(), ButtonKind.Plain, 260f));
			here.name = "Play it in Mod Studio";
			Ui.WhyDisabled(here, PlayWhy);
			go = UiAnchors.Register("playtest.go", Ui.Button(bottom.transform, StudioText.Get("playtest.go"), () => Play(setup), ButtonKind.Go, 200f));
			Ui.WhyDisabled(go, () => WhyOff() ?? PlayWhy());
			Follow(app.Link, go);
			Refresh();
			Fit(panel, middle, middleContent, side, party, setups);
			if (setups != null)
			{
				Canvas.ForceUpdateCanvases();
				setups.verticalNormalizedPosition = setupsAt;
				InView(setups, loadedRow);
				setupsAt = setups.verticalNormalizedPosition;
				setups.onValueChanged.AddListener(at => setupsAt = at.y);
			}
		}

		/// <summary>Plays a setup in the running game (the link's playtest, built by PlayTestChoices.Request, starting quickly when the settings say so): Play's own, or a saved one's (loaded first, so its seed shows); the answer is said here and in the bar, and the seed the game used is shown to keep.</summary>
		public void Play(PlayTestSetup played)
		{
			GameLink link = app?.Link;
			if (link == null || !link.Connected || asking || !CanPlay(played))
			{
				return;
			}
			PlayTestRequest request = choices.Request(played).QuickAsSet();
			asking = true;
			said = null;
			Refresh();
			link.PlayTest(request, Answered);
		}

		/// <summary>The game's answer to the play test asked: started (the seed it used kept to show, the bar saying it) or why not; the dialog laid out again when it is shown.</summary>
		internal void Answered(PlayTestAnswer reply)
		{
			asking = false;
			if (reply.Ok)
			{
				usedSeed = reply.Seed;
				string encounter = EncounterFacts.Name(reply.Encounter ?? setup.Encounter);
				said = usedSeed.HasValue ? StudioText.Get("playtest.started", ("encounter", encounter), ("seed", usedSeed.Value)) : StudioText.Get("playtest.started_no_seed", ("encounter", encounter));
				if (playingChanged != null)
				{
					said = StudioText.Get("playtest.played_changed", ("started", said), ("name", playingChanged), ("save", StudioText.Get("playtest.save")));
				}
				saidProblem = false;
				if (app != null && app.LinkBar != null)
				{
					app.LinkBar.Say(usedSeed.HasValue ? StudioText.Get("playtest.started_bar", ("encounter", encounter), ("seed", usedSeed.Value)) : StudioText.Get("playtest.started_bar_no_seed", ("encounter", encounter)), false);
				}
			}
			else
			{
				said = StudioText.Sentence(StudioText.Get("playtest.cant_start", ("why", reply.Why)));
				saidProblem = true;
			}
			playingChanged = null;
			Rebuild();
		}

		/// <summary>Keeps the seed the game used last as the setup's.</summary>
		public void KeepSeed()
		{
			if (!usedSeed.HasValue)
			{
				return;
			}
			setup.Seed = usedSeed;
			seedTyped = SeedText(usedSeed);
			Rebuild();
		}

		/// <summary>A saved setup's own Play: the setup loaded and played; for the one loaded now, changed since (a pick, a level, the party), what the dialog shows is played as it is, the changes kept and said not saved yet (Save keeps them in the setup), never dropped for the saved one.</summary>
		public void PlaySaved(string name)
		{
			bool loaded = selected != null && string.Equals(selected, PlayTestSetups.Tidy(name), StringComparison.CurrentCultureIgnoreCase);
			if (loaded && Changed(name))
			{
				playingChanged = name;
				Play(setup);
				return;
			}
			Load(name);
			Play(setup);
		}

		/// <summary>Whether the setup shown differs from the saved one of a name (its name aside).</summary>
		public bool Changed(string name)
		{
			PlayTestSetup saved = PlayTestSetups.Find(name);
			if (saved == null)
			{
				return false;
			}
			PlayTestSetup shown = setup.Copy();
			shown.Name = saved.Name;
			if (!SeedReadable())
			{
				return true;
			}
			return shown.ToJson().ToString() != saved.ToJson().ToString();
		}

		/// <summary>Loads a saved setup into the dialog (a copy: it changes only when saved again), its name ready to save under.</summary>
		public void Load(string name)
		{
			PlayTestSetup saved = PlayTestSetups.Find(name);
			if (saved == null)
			{
				return;
			}
			setup = saved;
			selected = saved.Name;
			nameTyped = saved.Name;
			seedTyped = SeedText(saved.Seed);
			renaming = null;
			deleting = null;
			said = null;
			Rebuild();
		}

		/// <summary>Saves the setup under the name typed (over the one of that name, if any), said in the answer line.</summary>
		public void Save()
		{
			string name = PlayTestSetups.Tidy(nameTyped);
			if (name.Length == 0 || !SeedReadable())
			{
				return;
			}
			PlayTestSetup kept = setup.Copy();
			kept.Name = name;
			try
			{
				bool replaced = PlayTestSetups.Save(kept);
				setup.Name = name;
				selected = name;
				nameTyped = name;
				said = replaced ? StudioText.Get("playtest.replaced", ("name", name)) : StudioText.Get("playtest.saved", ("name", name));
				saidProblem = false;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				said = CantSave(exception, StudioText.Get("playtest.not_saved", ("name", name)));
				saidProblem = true;
			}
			Rebuild();
		}

		/// <summary>Gives a saved setup the name typed for it, said in the answer line.</summary>
		public void Rename(string from, string to)
		{
			try
			{
				string problem = PlayTestSetups.Rename(from, to);
				if (problem != null)
				{
					said = StudioText.Sentence(StudioText.Get("playtest.cant_rename", ("why", NameWhy(problem))));
					saidProblem = true;
				}
				else
				{
					string name = PlayTestSetups.Tidy(to);
					if (selected != null && string.Equals(selected, PlayTestSetups.Tidy(from), StringComparison.CurrentCultureIgnoreCase))
					{
						selected = name;
						setup.Name = name;
					}
					if (string.Equals(PlayTestSetups.Tidy(nameTyped), PlayTestSetups.Tidy(from), StringComparison.CurrentCultureIgnoreCase))
					{
						nameTyped = name;
					}
					renaming = null;
					said = StudioText.Get("playtest.renamed", ("name", name));
					saidProblem = false;
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				said = CantSave(exception, StudioText.Get("playtest.not_renamed", ("name", PlayTestSetups.Tidy(from))));
				saidProblem = true;
			}
			Rebuild();
		}

		/// <summary>Deletes a saved setup (the setup in the dialog stays as it is), said in the answer line; refused, the setup is kept and its question closed, the answer line saying why.</summary>
		public void Delete(string name)
		{
			try
			{
				PlayTestSetups.Delete(name);
				if (selected != null && string.Equals(selected, PlayTestSetups.Tidy(name), StringComparison.CurrentCultureIgnoreCase))
				{
					selected = null;
				}
				deleting = null;
				said = StudioText.Get("playtest.deleted", ("name", PlayTestSetups.Tidy(name)));
				saidProblem = false;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				deleting = null;
				said = CantSave(exception, StudioText.Get("playtest.not_deleted", ("name", PlayTestSetups.Tidy(name))));
				saidProblem = true;
			}
			Rebuild();
		}

		/// <summary>Why a setup wasn't saved, renamed or deleted, as the answer line says it: what wasn't done (lead, the setup's name in it; null: that the setups couldn't be saved), then why in Mod Studio's words (ModChange.Said: the file or folder the computer wouldn't let it change, by its whole path, and how to let it), never a temporary name.</summary>
		public static string CantSave(Exception problem, string lead = null)
		{
			return lead == null ? StudioText.Sentence(StudioText.Get("playtest.cant_save", ("why", ModChange.Why(problem, null)))) + (ModChange.Refused(problem) ? " " + StudioText.Sentence(StudioText.Get("mod_change.blocked_hint")) : "") : lead + StudioText.Get("common.full_stop") + " " + ModChange.Said(problem, null);
		}

		/// <summary>The dialog's words as a test or a picture run sets them: the name to save under, the seed typed.</summary>
		internal void Type(string name = null, string seed = null)
		{
			if (name != null)
			{
				nameTyped = name;
			}
			if (seed != null)
			{
				TypeSeed(seed);
			}
			Rebuild();
		}

		/// <summary>Starts renaming or deleting a saved setup, as its buttons do (for tests and picture runs).</summary>
		internal void Ask(string renamed = null, string deleted = null)
		{
			renaming = renamed;
			renameTyped = renamed ?? "";
			deleting = deleted;
			Rebuild();
		}

		/// <summary>Shows a picker as the dialog's buttons open it (for picture runs): encounters, a member's units (index; -1 adds one) or a member's skills at a level, with a search typed.</summary>
		internal void ShowPicker(string kind, int index, int level, string typed)
		{
			mode = kind == "encounter" ? Mode.Encounter : kind == "skill" ? Mode.Skill : Mode.Member;
			member = index;
			pickLevel = level;
			search = typed ?? "";
			Rebuild();
		}

		/// <summary>The same dialog over choices read again, the setup as it was.</summary>
		private PlayTestDialog Over(PlayTestChoices read)
		{
			choices = read;
			return this;
		}

		/// <summary>Lays the dialog out again when it is the one shown.</summary>
		private void Rebuild()
		{
			if (app != null && app.Dialog == this)
			{
				app.ShowDialog(this);
			}
		}

		/// <summary>The encounter's heading and card (its readable name, its id on hover, where it is from and its enemies), a click opening the encounters' picker.</summary>
		private void BuildEncounter(Transform parent)
		{
			Ui.Text(parent, StudioText.Get("playtest.encounter"), 22f, true);
			VerticalLayoutGroup card = Clickable(parent, () => Pick(Mode.Encounter, -1, 0));
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
			VerticalLayoutGroup words = Ui.Column(row.transform, 0f);
			Ui.Size(words, flexibleWidth: 1f);
			CatalogueEncounter known = setup.Encounter == null ? null : choices.Encounter(setup.Encounter);
			string named = setup.Encounter == null ? StudioText.Get("playtest.no_encounter") : EncounterFacts.Name(setup.Encounter);
			TextMeshProUGUI title = OneLine(Ui.Text(words.transform, named, WorkbenchUi.RowSize, true, setup.Encounter == null ? "muted" : "text"));
			string id = setup.Encounter;
			if (id != null && id != named)
			{
				Ui.Tooltip(title, () => title != null && title.isTextTruncated ? StudioText.Get("playtest.encounter_named", ("name", named), ("id", id)) : StudioText.Get("playtest.encounter_id", ("id", id)));
			}
			string where = setup.Encounter == null ? null : known == null ? StudioText.Get("playtest.encounter_missing") : EncounterFacts.Where(known, choices.Content?.Catalogue, choices.ModName);
			if (where != null)
			{
				OneLine(Ui.Text(words.transform, where, 18f, false, known == null ? "error" : "muted"));
			}
			string enemies = known == null ? null : EncounterFacts.Enemies(known.id, choices.Content);
			if (enemies != null)
			{
				Ui.Text(words.transform, StudioText.Get("playtest.encounter_enemies", ("enemies", enemies)), 18f, false, "text");
			}
			WorkbenchUi.Small(row.transform, StudioText.Get("playtest.choose"), () => Pick(Mode.Encounter, -1, 0), ButtonKind.Plain, 90f);
		}

		/// <summary>The height of the seed's note line (as tall as Keep it), kept from the start so the note coming after Play never moves what is under it, in canvas units.</summary>
		public const float SeedNoteHeight = 40f;

		/// <summary>The seed's heading and field (blank: a new one each time), and a line under it kept from the start (SeedNoteHeight): what a seed does, then after a start the seed the game used with Keep it; one line each, ending in "…" when short of room (whole on hover).</summary>
		private void BuildSeed(Transform parent)
		{
			Ui.Text(parent, StudioText.Get("playtest.seed"), 22f, true);
			TMP_InputField field = RunSetupUi.FitHint(Ui.TextField(parent, StudioText.Get("playtest.seed_hint"), seedTyped, null));
			field.characterValidation = TMP_InputField.CharacterValidation.Integer;
			field.onValueChanged.AddListener(text =>
			{
				TypeSeed(text);
				Refresh();
			});
			HorizontalLayoutGroup used = Ui.Row(parent, 10f, null, "Seed note");
			LayoutElement usedSize = Ui.Size(used, height: SeedNoteHeight);
			usedSize.minHeight = SeedNoteHeight;
			bool kept = usedSeed.HasValue && setup.Seed == usedSeed;
			string said = !usedSeed.HasValue ? StudioText.Get("playtest.seed_note") : kept ? StudioText.Get("playtest.seed_kept") : StudioText.Get("playtest.seed_used", ("seed", usedSeed.Value));
			TextMeshProUGUI words = Ui.Text(used.transform, said, 18f, false, "muted", TextAlignmentOptions.MidlineLeft);
			OneLine(words);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			if (usedSeed.HasValue && !kept)
			{
				WorkbenchUi.Small(used.transform, StudioText.Get("playtest.keep_seed"), KeepSeed, ButtonKind.Primary, 90f, SeedNoteHeight);
			}
		}

		/// <summary>The saved setups: a list (each its name, what it plays and Play; the one loaded tinted, with Rename and Delete, or renaming's field, or deleting's question; a note when there are none), its height the same however many there are (Fit); then the name to save under and Save, with a note when a setup other than the one loaded has that name (Save replaces it). Returns the list.</summary>
		private ScrollRect BuildSetups(Transform parent)
		{
			Ui.Text(parent, StudioText.Get("playtest.setups"), 22f, true);
			List<PlayTestSetup> saved = PlayTestSetups.All();
			ScrollRect list = Ui.List(parent, out RectTransform content, 8f);
			LeftAligned(list);
			Ui.Size(list, height: SetupsHeight);
			if (saved.Count == 0)
			{
				Ui.Text(content, StudioText.Get("playtest.setups_none"), 18f, false, "muted");
			}
			foreach (PlayTestSetup one in saved)
			{
				SetupRow(content, one);
			}
			HorizontalLayoutGroup naming = Ui.Row(parent, 10f);
			TMP_InputField name = RunSetupUi.FitHint(Ui.TextField(naming.transform, StudioText.Get("playtest.name_hint"), nameTyped, null));
			save = Ui.Button(naming.transform, StudioText.Get("playtest.save"), Save, ButtonKind.Plain, 110f);
			Ui.WhyDisabled(save, () => !SeedReadable() ? StudioText.Sentence(StudioText.Get("playtest.seed_bad")) : PlayTestSetups.NameProblem(nameTyped) == PlayTestNameProblems.Empty ? StudioText.Sentence(StudioText.Get("playtest.off.name_setup")) : null);
			DialogKeys.OwnReturn(name, () => DialogKeys.Press(save));
			saveNote = Ui.Text(parent, StudioText.Get("playtest.save_over"), 18f, false, "muted");
			name.onValueChanged.AddListener(text =>
			{
				nameTyped = text;
				Refresh();
			});
			return list;
		}

		/// <summary>One saved setup's row in the list: its name, what it plays (left out while it is renamed or its deleting asked, so the row fits the list) and Play, and for the one loaded Rename and Delete, renaming's field or deleting's question.</summary>
		private void SetupRow(RectTransform content, PlayTestSetup one)
		{
			string name = one.Name;
			bool loaded = selected != null && string.Equals(selected, name, StringComparison.CurrentCultureIgnoreCase);
			VerticalLayoutGroup card = Clickable(content, () => Load(name));
			card.spacing = 6f;
			if (loaded)
			{
				Ui.Picked(card.GetComponent<Image>(), true, 0.22f);
				loadedRow = (RectTransform)card.transform;
			}
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
			VerticalLayoutGroup words = Ui.Column(row.transform, 0f);
			Ui.Size(words, flexibleWidth: 1f);
			OneLine(Ui.Text(words.transform, name, WorkbenchUi.RowSize, true));
			bool asked = (renaming != null && string.Equals(renaming, name, StringComparison.CurrentCultureIgnoreCase)) || (deleting != null && string.Equals(deleting, name, StringComparison.CurrentCultureIgnoreCase));
			if (!asked)
			{
				RunSetupUi.AtMost(Ui.Text(words.transform, Summary(one), 17f, false, "muted"), 2);
			}
			plays.Add(Ui.WhyDisabled(WorkbenchUi.Small(row.transform, StudioText.Get("playtest.setup_play"), () => PlaySaved(name), ButtonKind.Go, 80f, 40f), WhyOff));
			if (renaming != null && string.Equals(renaming, name, StringComparison.CurrentCultureIgnoreCase))
			{
				TMP_InputField field = RunSetupUi.FitHint(Ui.TextField(card.transform, StudioText.Get("playtest.name_hint"), renameTyped, null));
				HorizontalLayoutGroup edit = Ui.Row(card.transform, 8f);
				Ui.Space(edit.transform);
				renameButton = WorkbenchUi.Small(edit.transform, StudioText.Get("playtest.rename"), () => Rename(name, renameTyped), ButtonKind.Primary, 80f, 40f);
				Ui.WhyDisabled(renameButton, () =>
				{
					string problem = PlayTestSetups.NameProblem(renameTyped, renaming);
					return problem == null ? null : StudioText.Sentence(NameWhy(problem));
				});
				ThemedButton renameNow = renameButton;
				DialogKeys.OwnReturn(field, () => DialogKeys.Press(renameNow));
				WorkbenchUi.Small(edit.transform, StudioText.Get("common.cancel"), () => Ask(), ButtonKind.Plain, 80f, 40f);
				field.onValueChanged.AddListener(text =>
				{
					renameTyped = text;
					Refresh();
				});
				if (Application.isPlaying)
				{
					field.ActivateInputField();
				}
			}
			else if (deleting != null && string.Equals(deleting, name, StringComparison.CurrentCultureIgnoreCase))
			{
				Ui.Text(card.transform, StudioText.Get("playtest.delete_ask_this"), 18f, true).color = Darker("error", 0.3f);
				HorizontalLayoutGroup ask = Ui.Row(card.transform, 8f);
				Ui.Space(ask.transform);
				WorkbenchUi.Small(ask.transform, StudioText.Get("playtest.delete"), () => Delete(name), ButtonKind.Danger, 80f, 40f);
				WorkbenchUi.Small(ask.transform, StudioText.Get("common.cancel"), () => Ask(), ButtonKind.Plain, 80f, 40f);
			}
			else if (loaded)
			{
				HorizontalLayoutGroup actions = Ui.Row(card.transform, 8f);
				Ui.Space(actions.transform);
				WorkbenchUi.Small(actions.transform, StudioText.Get("playtest.rename"), () => Ask(renamed: name), ButtonKind.Plain, 80f, 40f);
				WorkbenchUi.Small(actions.transform, StudioText.Get("playtest.delete"), () => Ask(deleted: name), ButtonKind.Plain, 80f, 40f);
			}
		}

		/// <summary>The party's heading (how many of the most, on the heading's line, their feet in line), a card per member, a note when there is none, and Add while there is room.</summary>
		private void BuildParty(Transform parent)
		{
			HorizontalLayoutGroup heading = Ui.Row(parent, 10f);
			heading.childAlignment = TextAnchor.LowerLeft;
			TextMeshProUGUI title = Ui.Text(heading.transform, StudioText.Get("playtest.party"), 22f, true, "text", TextAlignmentOptions.BottomLeft);
			Ui.Size(title, flexibleWidth: 1f);
			Ui.Text(heading.transform, StudioText.Get("playtest.party_count", ("count", setup.Party.Count), ("most", PlayTestChoices.MostInParty)), 18f, false, "muted", TextAlignmentOptions.BottomRight).enableWordWrapping = false;
			if (setup.Party.Count == 0)
			{
				VerticalLayoutGroup empty = Ui.Card(parent, null, 6f);
				Ui.Text(empty.transform, StudioText.Get("playtest.party_empty"), 20f, false, "muted");
			}
			for (int i = 0; i < setup.Party.Count; i++)
			{
				MemberCard(parent, i);
			}
			if (setup.Party.Count < PlayTestChoices.MostInParty)
			{
				HorizontalLayoutGroup adding = Ui.Row(parent, 10f);
				WorkbenchUi.Small(adding.transform, StudioText.Get("playtest.add"), () => Pick(Mode.Member, -1, 0), ButtonKind.Plain, 120f, 48f);
			}
		}

		/// <summary>A member's card: its name and where it is from beside its level with − and +; under them its skill at each level up to its level (a click picks another; the only choice at a level is shown as words, not a button), flowing onto more lines when they don't fit beside Change and Remove, or a note when it plays its own skills, with Change and Remove at the row's end (so the name has the first row's room in a longer language).</summary>
		private void MemberCard(Transform parent, int index)
		{
			PlayTestMember one = setup.Party[index];
			PlayTestUnit unit = choices.Unit(one.Unit);
			int level = choices.LevelOf(one);
			string name = unit?.Name ?? one.Unit;
			int most = unit?.Levels ?? PlayTestMember.MostLevel;
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(16, 16, 8, 10), 6f);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
			VerticalLayoutGroup words = Ui.Column(row.transform, 0f);
			Ui.Size(words, flexibleWidth: 1f);
			OneLine(Ui.Text(words.transform, name, 22f, true));
			string where = unit == null ? StudioText.Get("playtest.member_missing") : unit.Mod != null ? StudioText.Get("playtest.member_mod", ("mod", choices.ModName(unit.Mod))) : StudioText.Get("playtest.member_hero");
			RunSetupUi.AtMost(Ui.Text(words.transform, where, 18f, false, unit == null ? "error" : "muted"), 2);
			ThemedButton down = WorkbenchUi.Small(row.transform, StudioText.Get("playtest.level_down"), () => Level(index, -1), ButtonKind.Plain, 44f, 44f);
			down.interactable = level > 1;
			Ui.WhyDisabled(down, () => StudioText.Sentence(most <= 1 ? StudioText.Get("playtest.off.one_level", ("unit", name)) : StudioText.Get("playtest.off.first_level", ("unit", name))));
			TextMeshProUGUI shown = Ui.Text(row.transform, StudioText.Get("playtest.level", ("level", level)), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.Center);
			shown.enableWordWrapping = false;
			Ui.Size(shown).minWidth = shown.preferredWidth + 4f;
			ThemedButton up = WorkbenchUi.Small(row.transform, StudioText.Get("playtest.level_up"), () => Level(index, 1), ButtonKind.Plain, 44f, 44f);
			up.interactable = level < most;
			Ui.WhyDisabled(up, () => StudioText.Sentence(most <= 1 ? StudioText.Get("playtest.off.one_level", ("unit", name)) : StudioText.Get("playtest.off.last_level", ("unit", name), ("level", most))));
			HorizontalLayoutGroup skills = Ui.Row(card.transform, 8f, null, "Skills");
			if (unit != null && !unit.HasPicks)
			{
				TextMeshProUGUI own = Ui.Text(skills.transform, StudioText.Get("playtest.own_skills"), 18f, false, "muted", TextAlignmentOptions.MidlineLeft);
				Ui.Size(own, flexibleWidth: 1f).minWidth = 0f;
			}
			else if (unit != null)
			{
				skills.childAlignment = TextAnchor.UpperLeft;
				FlowLayout chips = SentenceView.Flow(skills.transform, "Skill chips");
				chips.wordGap = 8f;
				chips.Shrinks = true;
				Ui.Size(chips, flexibleWidth: 1f);
				for (int at = 1; at <= level; at++)
				{
					int picking = at;
					string id = choices.PickAt(one, at);
					if (id == null)
					{
						continue;
					}
					PlayTestSkill skill = unit.ChoicesAt(at).FirstOrDefault(s => s.Id == id);
					string text = StudioText.Get("playtest.skill_chip", ("level", at), ("skill", skill?.Name ?? id));
					if (unit.ChoicesAt(at).Count > 1)
					{
						Chip(chips.transform, text, skill, () => Pick(Mode.Skill, index, picking));
					}
					else
					{
						OnlyChoice(chips.transform, text, skill);
					}
				}
			}
			else
			{
				Ui.Space(skills.transform);
			}
			WorkbenchUi.Small(skills.transform, StudioText.Get("playtest.change"), () => Pick(Mode.Member, index, 0), ButtonKind.Plain, 90f, 44f);
			WorkbenchUi.Small(skills.transform, StudioText.Get("playtest.remove"), () => Remove(index), ButtonKind.Plain, 90f, 44f);
		}

		/// <summary>A skill's chip: its icon (its mod's own picture, else the game's when they are loaded) and words, as wide as they need, narrowed (its words ending in "…", whole on hover) only when it alone is wider than its line; a click picks another.</summary>
		private static void Chip(Transform parent, string text, PlayTestSkill icon, Action click)
		{
			ThemedButton chip = WorkbenchUi.Small(parent, text, click, ButtonKind.Plain, 110f, 44f);
			chip.label.overflowMode = TextOverflowModes.Ellipsis;
			chip.label.alignment = TextAlignmentOptions.Left;
			float left = Icon(chip.transform, icon, chip.raise) ? 30f : 0f;
			chip.label.margin = new Vector4(left, 0f, 0f, 0f);
			LayoutElement size = chip.GetComponent<LayoutElement>();
			size.preferredWidth = Mathf.Max(110f, chip.label.GetPreferredValues(text).x + left + 26f);
			size.minWidth = 110f;
			size.flexibleWidth = 0f;
		}

		/// <summary>The only skill a member is offered at a level: its icon and words (a gap between them) without a button's face, since there is nothing else to pick.</summary>
		private static void OnlyChoice(Transform parent, string text, PlayTestSkill icon)
		{
			RectTransform holder = Ui.Node("Only choice", parent);
			bool pictured = Icon(holder, icon, 0f);
			TextMeshProUGUI words = Ui.Text(holder, text, 19f, true, "text", TextAlignmentOptions.Left);
			OneLine(words);
			Ui.Stretch(words.rectTransform, pictured ? 44f : 8f, 0f, 4f, 0f);
			float wide = words.GetPreferredValues(text).x + (pictured ? 44f : 8f) + 8f;
			LayoutElement size = Ui.Size(holder, wide, 44f);
			size.minWidth = Mathf.Min(wide, 110f);
			size.minHeight = 44f;
		}

		/// <summary>A skill's icon at the left of a chip (raised by raise): its mod's own picture, else the game's when they are loaded; whether there was one.</summary>
		private static bool Icon(Transform parent, PlayTestSkill skill, float raise)
		{
			Sprite picture = SkillIcon(skill);
			if (picture == null)
			{
				return false;
			}
			Image image = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			image.transform.SetParent(parent, false);
			image.sprite = picture;
			image.preserveAspect = true;
			image.raycastTarget = false;
			RectTransform rect = image.rectTransform;
			rect.anchorMin = new Vector2(0f, 0.5f);
			rect.anchorMax = new Vector2(0f, 0.5f);
			rect.pivot = new Vector2(0f, 0.5f);
			rect.sizeDelta = new Vector2(28f, 28f);
			rect.anchoredPosition = new Vector2(8f, raise);
			return true;
		}

		/// <summary>A skill's icon: the picture of its mod's own (its mod's folder), else the game's; null for none.</summary>
		public static Sprite SkillIcon(PlayTestSkill skill)
		{
			return skill == null ? null : skill.ModRoot != null ? WorkbenchIcons.Ability(skill.Icon, skill.ModRoot) : WorkbenchIcons.Ability(skill.Icon);
		}

		/// <summary>A picker in place of the setting up: its heading and words, a search box over the list (the first MostShown that match), and Back to the setting up.</summary>
		private void BuildPicker(RectTransform panel)
		{
			PlayTestUnit unit = mode == Mode.Skill && member >= 0 && member < setup.Party.Count ? choices.Unit(setup.Party[member].Unit) : null;
			string title = mode == Mode.Encounter ? StudioText.Get("playtest.pick_encounter") : mode == Mode.Skill ? StudioText.Get("playtest.pick_skill", ("level", pickLevel)) : StudioText.Get("playtest.pick_member");
			string intro = mode == Mode.Encounter ? StudioText.Get("playtest.pick_encounter_intro") : mode == Mode.Skill ? StudioText.Get("playtest.pick_skill_intro", ("unit", unit?.Name ?? ""), ("level", pickLevel)) : StudioText.Get("playtest.pick_member_intro");
			Ui.Text(panel, title, 32f, true);
			Ui.Text(panel, intro, WorkbenchUi.NoteSize, false, "muted");
			TMP_InputField field = Ui.TextField(panel, StudioText.Get("playtest.search"), search, null);
			ScrollRect list = Ui.List(panel, out RectTransform content, 8f);
			LeftAligned(list);
			Ui.Size(list, height: PickerHeight);
			TextMeshProUGUI more = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("playtest.back"), Back, ButtonKind.Plain, 170f);
			FillPicker(content, more);
			field.onValueChanged.AddListener(text =>
			{
				search = text;
				FillPicker(content, more);
			});
			Ui.Focus(field);
		}

		/// <summary>The picker's rows for the search typed.</summary>
		private void FillPicker(RectTransform content, TextMeshProUGUI more)
		{
			for (int i = content.childCount - 1; i >= 0; i--)
			{
				GameObject child = content.GetChild(i).gameObject;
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
			List<PickerItem> items = Items();
			string current = Current();
			List<PickerItem> matching = items.Where(i => i.Matches(search)).ToList();
			List<PickerItem> rows = matching.Take(MostShown).ToList();
			string typed = search.Trim();
			if (mode == Mode.Encounter && typed.Length > 0 && !typed.Any(char.IsWhiteSpace) && !items.Any(i => i.Id == typed))
			{
				rows.Add(new PickerItem { Id = typed, Name = typed, Detail = StudioText.Get("playtest.typed") });
			}
			foreach (PickerItem item in rows)
			{
				PickerRow(content, item, item.Id == current);
			}
			more.text = rows.Count == 0 ? StudioText.Get("playtest.none") : matching.Count > MostShown ? StudioText.Get("playtest.more", ("shown", MostShown), ("count", matching.Count)) : "";
		}

		/// <summary>What the picker offers: the encounters (the mods' first), the units (the mods' characters first) or the member's skills at the level being picked.</summary>
		private List<PickerItem> Items()
		{
			switch (mode)
			{
				case Mode.Encounter:
					return choices.Encounters.Select(e => new { encounter = e, name = EncounterFacts.Name(e.id) }).OrderBy(e => e.encounter.mod == null ? 1 : 0).ThenBy(e => e.name, StringComparer.CurrentCultureIgnoreCase).ThenBy(e => e.encounter.id, StringComparer.Ordinal).Select(e => new PickerItem { Id = e.encounter.id, Name = e.name, Detail = EncounterFacts.Where(e.encounter, choices.Content?.Catalogue, choices.ModName), Also = e.encounter.mod == null ? "" : choices.ModName(e.encounter.mod) }).ToList();
				case Mode.Skill:
					PlayTestUnit unit = member >= 0 && member < setup.Party.Count ? choices.Unit(setup.Party[member].Unit) : null;
					string chosen = member >= 0 && member < setup.Party.Count ? choices.PickAt(setup.Party[member], pickLevel) : null;
					return unit == null ? new List<PickerItem>() : unit.ChoicesAt(pickLevel).Select((s, i) => new PickerItem { Id = s.Id, Name = s.Name, Detail = SkillDetail(s.Id, i == 0, s.Id == chosen), Icon = s.Icon }).ToList();
				default:
					return choices.Units.Select(u => new PickerItem { Id = u.Id, Name = u.Name, Detail = u.Mod != null ? StudioText.Get("playtest.unit_mod", ("id", u.Id), ("mod", choices.ModName(u.Mod))) : StudioText.Get("playtest.unit_hero", ("id", u.Id)), Also = u.Mod == null ? "" : choices.ModName(u.Mod) }).ToList();
			}
		}

		/// <summary>The id the picker's subject has now (tinted in its list), or null.</summary>
		private string Current()
		{
			switch (mode)
			{
				case Mode.Encounter:
					return setup.Encounter;
				case Mode.Skill:
					return member >= 0 && member < setup.Party.Count ? choices.PickAt(setup.Party[member], pickLevel) : null;
				default:
					return member >= 0 && member < setup.Party.Count ? setup.Party[member].Unit : null;
			}
		}

		/// <summary>A picker's row: its icon (skills), name and detail (an encounter's: its readable name, where it comes from, the enemies of its first room, and its id in small), tinted when it is the one now; a click takes it and goes back to the setting up.</summary>
		private void PickerRow(RectTransform content, PickerItem item, bool now)
		{
			VerticalLayoutGroup card = Clickable(content, () => Take(item.Id));
			card.padding = Ui.Pad(14, 14, 8, 10);
			card.spacing = 2f;
			if (now)
			{
				Ui.Picked(card.GetComponent<Image>(), true, 0.22f);
			}
			HorizontalLayoutGroup row = Ui.Row(card.transform, 12f);
			PlayTestUnit picking = mode == Mode.Skill && member >= 0 && member < setup.Party.Count ? choices.Unit(setup.Party[member].Unit) : null;
			PlayTestSkill skill = picking?.ChoicesAt(pickLevel).FirstOrDefault(s => s.Id == item.Id);
			Sprite icon = skill != null ? SkillIcon(skill) : WorkbenchIcons.Ability(item.Icon);
			if (icon != null)
			{
				Image picture = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
				picture.transform.SetParent(row.transform, false);
				picture.sprite = icon;
				picture.preserveAspect = true;
				picture.raycastTarget = false;
				Ui.Size(picture, 40f, 40f).minWidth = 40f;
			}
			VerticalLayoutGroup words = Ui.Column(row.transform, 0f);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			TextLines.Name(Ui.Text(words.transform, item.Name, WorkbenchUi.RowSize, true), 2);
			if (!string.IsNullOrEmpty(item.Detail))
			{
				TextLines.Name(Ui.Text(words.transform, item.Detail, WorkbenchUi.NoteSize, false, "muted"), 2);
			}
			if (mode == Mode.Encounter && item.Id != item.Name)
			{
				string enemies = EncounterFacts.Enemies(item.Id, choices.Content);
				if (enemies != null)
				{
					Ui.Text(words.transform, StudioText.Get("playtest.encounter_enemies", ("enemies", enemies)), WorkbenchUi.NoteSize, false, "text");
				}
				TextLines.Name(Ui.Text(words.transform, item.Id, WorkbenchUi.NoteSize - 3f, false, "muted"), 1);
			}
		}

		/// <summary>Takes what a picker's row offers (the encounter, a member's unit at level 1 or added, a skill at its level) and goes back to the setting up.</summary>
		private void Take(string id)
		{
			switch (mode)
			{
				case Mode.Encounter:
					setup.Encounter = id;
					break;
				case Mode.Skill:
					if (member >= 0 && member < setup.Party.Count)
					{
						setup.Party[member].Pick(pickLevel, id);
					}
					break;
				default:
					PlayTestMember made = new PlayTestMember { Unit = id, Level = 1 };
					if (member >= 0 && member < setup.Party.Count)
					{
						setup.Party[member] = made;
					}
					else if (setup.Party.Count < PlayTestChoices.MostInParty)
					{
						setup.Party.Add(made);
					}
					break;
			}
			said = null;
			Back();
		}

		/// <summary>Opens a picker in place of the setting up.</summary>
		private void Pick(Mode kind, int index, int level)
		{
			mode = kind;
			member = index;
			pickLevel = level;
			search = "";
			Rebuild();
		}

		/// <summary>Back to the setting up from a picker.</summary>
		private void Back()
		{
			mode = Mode.Form;
			Rebuild();
		}

		/// <summary>Moves a member a level up or down, within its unit's levels.</summary>
		private void Level(int index, int by)
		{
			PlayTestMember one = setup.Party[index];
			one.Level = choices.LevelOf(one) + by;
			one.Level = choices.LevelOf(one);
			said = null;
			Rebuild();
		}

		/// <summary>Takes a member out of the party.</summary>
		private void Remove(int index)
		{
			setup.Party.RemoveAt(index);
			said = null;
			Rebuild();
		}

		/// <summary>Takes the seed typed: blank for a new one each time, else the whole number written (kept as typed until it is one).</summary>
		private void TypeSeed(string text)
		{
			seedTyped = text ?? "";
			string trimmed = seedTyped.Trim();
			if (trimmed.Length == 0)
			{
				setup.Seed = null;
			}
			else if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
			{
				setup.Seed = seed;
			}
		}

		/// <summary>Whether the seed typed is blank or a whole number.</summary>
		private bool SeedReadable()
		{
			string trimmed = seedTyped.Trim();
			return trimmed.Length == 0 || int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int _);
		}

		/// <summary>Whether a setup can be played: an encounter, someone in the party, a readable seed.</summary>
		private bool CanPlay(PlayTestSetup played)
		{
			return played != null && !string.IsNullOrWhiteSpace(played.Encounter) && played.Party.Any(m => !string.IsNullOrEmpty(m.Unit)) && (played != setup || SeedReadable());
		}

		/// <summary>Shows what works now and why not: Play and the saved setups' Play while a game is connected and nothing is asked, Save while a name is typed (its note while another setup than the one loaded has that name), Rename while the new name is free, and the answer line (waiting, the last answer, no game, a seed that isn't a number; a start and a problem in the theme's ok and error colours darkened toward its text colour, so they read on the panel).</summary>
		private void Refresh()
		{
			if (answer == null)
			{
				return;
			}
			GameLink link = app?.Link;
			bool connected = link != null && link.Connected;
			bool readable = SeedReadable();
			if (go != null)
			{
				go.interactable = connected && !asking && CanPlay(setup);
				if (here != null)
				{
					here.interactable = CanPlay(setup);
				}
			}
			foreach (ThemedButton play in plays.Where(p => p != null))
			{
				play.interactable = connected && !asking;
			}
			if (save != null)
			{
				string problem = PlayTestSetups.NameProblem(nameTyped);
				save.interactable = problem != PlayTestNameProblems.Empty && readable;
				if (saveNote != null)
				{
					saveNote.gameObject.SetActive(problem == PlayTestNameProblems.Taken && !string.Equals(PlayTestSetups.Tidy(nameTyped), selected, StringComparison.CurrentCultureIgnoreCase));
				}
			}
			if (renameButton != null)
			{
				renameButton.interactable = PlayTestSetups.NameProblem(renameTyped, renaming) == null;
			}
			string text;
			string color = "muted";
			if (asking)
			{
				text = StudioText.Get("playtest.waiting", ("seconds", WaitSeconds));
			}
			else if (!readable)
			{
				text = StudioText.Sentence(StudioText.Get("playtest.seed_bad"));
				color = "error";
			}
			else if (said != null)
			{
				text = said;
				color = saidProblem ? "error" : null;
			}
			else if (!connected)
			{
				text = FightDialog.NoGame(app);
				color = "text";
			}
			else
			{
				text = "";
			}
			answer.text = text;
			answer.color = color == null ? Darker("ok", 0.45f) : color == "error" ? Darker("error", 0.3f) : StudioTheme.Current.ColorOf(color);
		}

		/// <summary>Why Play and the saved setups' Play are off now (no game, the game being asked), as a sentence; null while they work.</summary>
		private string WhyOff()
		{
			GameLink link = app?.Link;
			if (link == null || !link.Connected)
			{
				return FightDialog.NoGame(app);
			}
			return asking ? StudioText.Get("playtest.waiting", ("seconds", WaitSeconds)) : null;
		}

		/// <summary>Why the setup shown can't be played (no encounter, no one in the party, a seed that isn't a number), as a sentence; null when it can.</summary>
		private string PlayWhy()
		{
			if (string.IsNullOrWhiteSpace(setup.Encounter))
			{
				return StudioText.Sentence(StudioText.Get("playtest.off.no_encounter"));
			}
			if (!setup.Party.Any(m => !string.IsNullOrEmpty(m.Unit)))
			{
				return StudioText.Sentence(StudioText.Get("playtest.off.no_party"));
			}
			return SeedReadable() ? null : StudioText.Sentence(StudioText.Get("playtest.seed_bad"));
		}

		/// <summary>Keeps what works current as the link connects and goes, until the dialog's Play is gone.</summary>
		private void Follow(GameLink link, ThemedButton shown)
		{
			if (link == null)
			{
				return;
			}
			Action connection = null;
			connection = () =>
			{
				if (shown == null || shown != go)
				{
					link.ConnectionChanged -= connection;
					return;
				}
				Refresh();
			};
			link.ConnectionChanged += connection;
		}

		/// <summary>A skill's detail in its picker: its id, and whether it is the game's default and the one chosen now.</summary>
		private static string SkillDetail(string id, bool first, bool chosen)
		{
			return first && chosen ? StudioText.Get("playtest.skill_default_chosen", ("id", id)) : first ? StudioText.Get("playtest.skill_default", ("id", id)) : chosen ? StudioText.Get("playtest.skill_chosen", ("id", id)) : id;
		}

		/// <summary>Scrolls a list as little as it takes for a row of it to show whole (its top first when it is taller than the list); nothing for no row.</summary>
		private static void InView(ScrollRect list, RectTransform row)
		{
			if (row == null)
			{
				return;
			}
			Vector3[] shown = new Vector3[4];
			Vector3[] wanted = new Vector3[4];
			list.viewport.GetWorldCorners(shown);
			row.GetWorldCorners(wanted);
			float scale = list.content.lossyScale.y;
			if (scale <= 0f)
			{
				return;
			}
			float below = shown[0].y - wanted[0].y;
			if (below > 0f)
			{
				list.content.anchoredPosition += new Vector2(0f, below / scale);
				row.GetWorldCorners(wanted);
			}
			float above = wanted[1].y - shown[1].y;
			if (above > 0f)
			{
				list.content.anchoredPosition -= new Vector2(0f, above / scale);
			}
		}

		/// <summary>Keeps a list's rows on its left edge when its scrollbar shows (the viewport narrows from its right only).</summary>
		private static void LeftAligned(ScrollRect list)
		{
			list.viewport.pivot = new Vector2(0f, 1f);
		}

		/// <summary>A theme colour darkened toward the theme's text colour by an amount (0 to 1), so a coloured text reads on the dialog's light panel.</summary>
		private static Color Darker(string role, float amount)
		{
			return Color.Lerp(StudioTheme.Current.ColorOf(role), StudioTheme.Current.ColorOf("text"), amount);
		}

		/// <summary>Gives the dialog's middle (the encounter, seed and saved setups beside the party) the height its columns need, or less when the dialog would pass the window's bottom (BottomRoom under it); the saved setups' list takes what the side's column has left of it (MostSetups when there is room, the party's column's height when that is taller, down to LeastSetups when short of room, never depending on how many setups it holds), so neither column ends with a gap under it, the side's last row (the name to save under) never drops off the bottom, and the middle itself scrolls only when even that can't fit.</summary>
		private static void Fit(RectTransform panel, ScrollRect middle, RectTransform content, VerticalLayoutGroup side, VerticalLayoutGroup party, ScrollRect setups)
		{
			LayoutElement middleSize = Ui.Size(middle, height: SetupsHeight);
			LayoutElement listSize = setups == null ? null : setups.GetComponent<LayoutElement>();
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			LayoutRebuilder.ForceRebuildLayoutImmediate(content);
			float listWanted = 0f;
			if (listSize != null)
			{
				listWanted = MostSetups;
				listSize.preferredHeight = listWanted;
				LayoutRebuilder.ForceRebuildLayoutImmediate(content);
			}
			float sideHigh = LayoutUtility.GetPreferredHeight((RectTransform)side.transform);
			float partyHigh = LayoutUtility.GetPreferredHeight((RectTransform)party.transform);
			float wanted = LayoutUtility.GetPreferredHeight(content);
			float edges = wanted - Mathf.Max(sideHigh, partyHigh);
			float others = sideHigh - listWanted;
			middleSize.preferredHeight = wanted;
			RectTransform layer = panel.parent as RectTransform;
			float room = layer == null ? 0f : layer.rect.height - Top - BottomRoom;
			float high = wanted;
			if (room > 0f)
			{
				LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
				float whole = LayoutUtility.GetPreferredHeight(panel);
				if (whole > room)
				{
					high = Mathf.Max(200f, wanted - (whole - room));
				}
			}
			middleSize.preferredHeight = high + 1f;
			if (listSize != null)
			{
				listSize.preferredHeight = Mathf.Max(LeastSetups, Mathf.Max(high - edges, partyHigh) - others);
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
		}

		/// <summary>What a saved setup plays, in a line: its encounter, its party's names and its seed when it keeps one.</summary>
		private string Summary(PlayTestSetup one)
		{
			string party = StudioText.List(one.Party.Select(m => choices.Unit(m.Unit)?.Name ?? m.Unit));
			string seed = one.Seed.HasValue ? StudioText.Get("playtest.setup_seed", ("seed", one.Seed.Value)) : "";
			return StudioText.Get("playtest.setup_summary", ("encounter", one.Encounter == null ? StudioText.Get("playtest.no_encounter") : EncounterFacts.Name(one.Encounter)), ("party", party), ("seed", seed));
		}

		/// <summary>Why a name can't be used, in words (a piece of a sentence).</summary>
		private static string NameWhy(string problem)
		{
			return problem == PlayTestNameProblems.Taken ? StudioText.Get("playtest.name_taken") : StudioText.Get("playtest.name_empty");
		}

		/// <summary>A seed as the field shows it ("" for none).</summary>
		private static string SeedText(int? seed)
		{
			return seed.HasValue ? seed.Value.ToString(CultureInfo.InvariantCulture) : "";
		}

		/// <summary>A card that acts on a click (with the click sound), laying its children out top to bottom.</summary>
		private static VerticalLayoutGroup Clickable(Transform parent, Action click)
		{
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(14, 14, 10, 10), 4f);
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = card.GetComponent<Image>();
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				click?.Invoke();
			});
			return card;
		}

		/// <summary>Keeps a text on one line, ending in "…" when short of room; returns it.</summary>
		private static TextMeshProUGUI OneLine(TextMeshProUGUI text)
		{
			text.enableWordWrapping = false;
			text.overflowMode = TextOverflowModes.Ellipsis;
			return text;
		}
	}
}
