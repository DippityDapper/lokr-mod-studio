using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Encounters;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The encounter screen: one fight of a mod (its own, or one of the game's changed by patch), in a modder's words, in sections: Where (the place it is fought on, its version, the rooms that follow, walking the party in), Who's here (its spawns: who, where, which side, who plays it, its name for steps, when it arrives, one of a group by weight, its kit changed; its sleeping groups; the units the place puts there itself), How it ends (its rules), What happens (its events and cinematics, each a list of steps in words with a typed field for every argument, and Try this step in the game), Dialogs (K3's graph of lines and replies, lines said over units), Camera and music, and Advanced (its C# scripts and its JSON as the game reads it); beside them the game's checks (EncounterJsonLoader.Check at once, FightContentCheck.CheckDraft in full), Play it headless (three seeds by the game's fight code, EncounterRuns) and Try in game (saved, then a test fight of it in the running game). Every change one step of Undo; Save writes it as the game reads it (EncounterDraft). Unsaved changes are kept while the program runs.</summary>
	public sealed partial class EncounterScreen : StudioPage, IModPage
	{
		/// <summary>The sections, in order.</summary>
		public static readonly string[] Sections = { "where", "units", "ends", "steps", "dialogs", "camera", "advanced" };

		/// <summary>The width of the side column (checks, play, try), in canvas units.</summary>
		public const float SideWidth = 430f;

		/// <summary>How long after a change the quick checks run again, in seconds.</summary>
		public const float CheckAfter = 0.4f;

		private static readonly Dictionary<string, EncounterDraft> kept = new Dictionary<string, EncounterDraft>(StringComparer.Ordinal);

		private readonly EncounterDraft draft;

		private StudioApp app;

		private RectTransform body;

		private RectTransform side;

		private RectTransform checksBox;

		private RectTransform fullBox;

		private RectTransform playBox;

		private RectTransform tryBox;

		private TextMeshProUGUI status;

		private TextMeshProUGUI title;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private ThemedButton saveButton;

		private ThemedButton tryButton;

		private readonly Dictionary<string, ThemedButton> sectionButtons = new Dictionary<string, ThemedButton>(StringComparer.Ordinal);

		private string section = "where";

		private string said;

		private bool built;

		private bool checksDue;

		private float changedAt;

		private bool linked;

		/// <summary>The screen of a fight being changed (kept while the program runs).</summary>
		public EncounterScreen(EncounterDraft draft)
		{
			this.draft = draft;
			kept[KeyOf(draft.ModRoot, draft.Id, draft.ChangesGame)] = draft;
		}

		/// <summary>The fight changed here.</summary>
		public EncounterDraft Draft => draft;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>What the bar says: the fight's name.</summary>
		public override string Title => StudioText.Get("encounters.title", ("fight", NameShown()));

		/// <summary>The section shown.</summary>
		public string Section => section;

		/// <summary>What the screen said last about a change, or null.</summary>
		public string Said => said;

		/// <summary>What the game's loader found last (EncounterJsonLoader.Check), each with where it is.</summary>
		public List<string> Problems { get; private set; } = new List<string>();

		/// <summary>What the game's full check found last (CheckDraft), or null before Check it fully.</summary>
		public CheckReport Full { get; private set; }

		/// <summary>The headless fights played last (none before Play it headless).</summary>
		public List<FightRun> Runs { get; private set; } = new List<FightRun>();

		/// <summary>Whether Play it headless is playing.</summary>
		public bool Playing { get; private set; }

		/// <summary>What Try in game said last, or null.</summary>
		public string Tried { get; private set; }

		/// <summary>The draft kept for one of a mod's fights (changed and not saved, or open before), or null.</summary>
		public static EncounterDraft Kept(string modRoot, string id, bool changesGame)
		{
			return kept.TryGetValue(KeyOf(modRoot, id, changesGame), out EncounterDraft found) ? found : null;
		}

		/// <summary>The drafts kept for a mod's fights.</summary>
		public static IEnumerable<EncounterDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets the draft kept for one of a mod's fights, so the screen reads its file again (after an import wrote it).</summary>
		public static void Forget(string modRoot, string id, bool changesGame)
		{
			kept.Remove(KeyOf(modRoot, id, changesGame));
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
			EncounterPlace.Forget();
		}

		/// <summary>Opens one of a mod's fights (changesGame: one of the game's, as the mod changes it): its kept draft, else read from its file; a file that can't be read is said on the bar instead.</summary>
		public static EncounterScreen Open(StudioApp app, string modRoot, string id, bool changesGame)
		{
			EncounterDraft found = Kept(modRoot, id, changesGame);
			if (found == null)
			{
				try
				{
					found = EncounterDraft.Open(modRoot, id, changesGame);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("encounters.open_failed", ("fight", id), ("why", exception.Message)), true);
					return null;
				}
			}
			EncounterScreen screen = new EncounterScreen(found);
			app?.Show(screen);
			return screen;
		}

		/// <summary>A fight's name as the screen shows it (its id made readable).</summary>
		public static string NameOf(EncounterDraft shown)
		{
			return EncounterWords.Readable(shown.Id);
		}

		/// <summary>The fight's name as the screen shows it.</summary>
		public string NameShown()
		{
			return NameOf(draft);
		}

		/// <summary>Lays out the top row (back, the fight's name and file, Undo, Redo, Save), what happened last, the sections' tabs and the section shown, and the side (checks, Play it headless, Try in game).</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			draft.Changed -= AfterChange;
			draft.Changed += AfterChange;
			VerticalLayoutGroup root = Ui.Column(page, 10f, null, "Encounter screen");
			Ui.Stretch((RectTransform)root.transform);
			root.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(root.transform, 12f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, StudioText.Get("encounters.back"), Back, ButtonKind.Plain, 120f, 44f)).name = "Back to Adventures";
			VerticalLayoutGroup words = Ui.Column(top.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			title = Ui.Text(words.transform, NameShown(), 30f, true, "onBackground");
			title.name = "Fight name";
			title.richText = false;
			TextLines.Cap(title, 1);
			TextMeshProUGUI file = Ui.Text(words.transform, draft.ChangesGame ? StudioText.Get("encounters.file_game", ("id", draft.Id), ("file", Relative(draft.FilePath))) : StudioText.Get("encounters.file_own", ("id", draft.Id), ("file", Relative(draft.FilePath))), Ui.BodySize - 2f, false, "onBackgroundMuted");
			file.name = "Fight file";
			file.richText = false;
			TextLines.Cap(file, 1);
			undoButton = WorkbenchUi.Small(top.transform, StudioText.Get("quest.undo"), Undo, ButtonKind.Plain, 80f, 44f);
			undoButton.name = "Undo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("quest.why.no_undo")));
			redoButton = WorkbenchUi.Small(top.transform, StudioText.Get("quest.redo"), Redo, ButtonKind.Plain, 80f, 44f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("quest.why.no_redo")));
			saveButton = UiAnchors.Register("encounter.save", WorkbenchUi.Small(top.transform, StudioText.Get("quest.save"), () => Save(), ButtonKind.Primary, 120f, 44f));
			saveButton.name = "Save";
			Ui.WhyDisabled(saveButton, () => StudioText.Sentence(StudioText.Get("common.nothing_to_save")));
			status = Ui.Text(root.transform, "", Ui.BodySize - 2f, true, "onBackground");
			status.name = "Fight status";
			TextLines.Cap(status, 1);
			HorizontalLayoutGroup main = Ui.Row(root.transform, 14f, null, "Sections and side");
			main.childForceExpandHeight = true;
			main.childForceExpandWidth = false;
			Ui.Size(main, flexibleHeight: 1f, flexibleWidth: 1f);
			VerticalLayoutGroup left = Ui.Column(main.transform, 8f, null, "Section column");
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f).minWidth = 0f;
			left.childForceExpandHeight = false;
			Tabs(left.transform);
			ScrollRect list = Ui.List(left.transform, out RectTransform column, 12f);
			list.name = "Fight section";
			Ui.Size(list, flexibleWidth: 1f, flexibleHeight: 1f);
			body = column;
			ScrollRect sideList = Ui.List(main.transform, out RectTransform sideColumn, 12f);
			sideList.name = "Fight side";
			Ui.Size(sideList, SideWidth, flexibleHeight: 1f).minWidth = SideWidth;
			side = sideColumn;
			linked = app?.Link != null && app.Link.Connected;
			FillBody();
			FillSide();
			RefreshTop();
			root.gameObject.AddComponent<EncounterKeys>().Screen = this;
			built = true;
			StudioEvents.Raise("encounter.opened", ("encounter", draft.Id));
		}

		private void Tabs(Transform parent)
		{
			FlowLayout tabs = SentenceView.Flow(parent, "Sections");
			tabs.wordGap = 10f;
			tabs.lineGap = 8f;
			tabs.childAlignment = TextAnchor.MiddleLeft;
			sectionButtons.Clear();
			foreach (string shown in Sections)
			{
				string picked = shown;
				ThemedButton button = WorkbenchUi.Small(tabs.transform, SectionName(shown), () => ShowSection(picked), shown == section ? ButtonKind.Primary : ButtonKind.Plain, 130f, 42f);
				button.name = "Section " + shown;
				sectionButtons[shown] = button;
				Anchor(shown, button);
			}
		}

		/// <summary>Registers a section's tab under its anchor (encounter.section.&lt;section&gt;).</summary>
		private static void Anchor(string shown, ThemedButton button)
		{
			switch (shown)
			{
				case "where":
					UiAnchors.Register("encounter.section.where", button);
					break;
				case "units":
					UiAnchors.Register("encounter.section.units", button);
					break;
				case "ends":
					UiAnchors.Register("encounter.section.ends", button);
					break;
				case "steps":
					UiAnchors.Register("encounter.section.steps", button);
					break;
				case "dialogs":
					UiAnchors.Register("encounter.section.dialogs", button);
					break;
				case "camera":
					UiAnchors.Register("encounter.section.camera", button);
					break;
				default:
					UiAnchors.Register("encounter.section.advanced", button);
					break;
			}
		}

		/// <summary>A section's name in words.</summary>
		public static string SectionName(string shown)
		{
			switch (shown)
			{
				case "where": return StudioText.Get("encounters.section.where");
				case "units": return StudioText.Get("encounters.section.units");
				case "ends": return StudioText.Get("encounters.section.ends");
				case "steps": return StudioText.Get("encounters.section.steps");
				case "dialogs": return StudioText.Get("encounters.section.dialogs");
				case "camera": return StudioText.Get("encounters.section.camera");
				default: return StudioText.Get("encounters.section.advanced");
			}
		}

		/// <summary>Shows a section (Sections).</summary>
		public void ShowSection(string shown)
		{
			if (!Sections.Contains(shown))
			{
				return;
			}
			section = shown;
			foreach (KeyValuePair<string, ThemedButton> button in sectionButtons)
			{
				if (button.Value != null)
				{
					WorkbenchPage.Face(button.Value, button.Key == section ? ButtonKind.Primary : ButtonKind.Plain);
				}
			}
			FillBody();
			if (body != null)
			{
				body.anchoredPosition = new Vector2(body.anchoredPosition.x, 0f);
			}
			StudioEvents.Raise("encounter.section_shown", ("section", shown));
		}

		/// <summary>Lays the section shown out again.</summary>
		public void FillBody()
		{
			if (body == null)
			{
				return;
			}
			Clear(body);
			switch (section)
			{
				case "where":
					WhereSection();
					break;
				case "units":
					UnitsSection();
					break;
				case "ends":
					EndsSection();
					break;
				case "steps":
					StepsSection();
					break;
				case "dialogs":
					DialogsSection();
					break;
				case "camera":
					CameraSection();
					break;
				default:
					AdvancedSection();
					break;
			}
		}

		/// <summary>Lays the side out again: the checks, Play it headless, Try in game.</summary>
		public void FillSide()
		{
			if (side == null)
			{
				return;
			}
			Clear(side);
			VerticalLayoutGroup card = WordsUi.Card(side, "Checks");
			UiAnchors.Register("encounter.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("encounters.side.checks"));
			WordsUi.Note(card.transform, StudioText.Get("encounters.side.checks_note"));
			checksBox = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			CheckNow();
			ThemedButton full = UiAnchors.Register("encounter.check_fully", WorkbenchUi.Small(Buttons(card.transform, "Check buttons"), StudioText.Get("encounters.side.check_fully"), () => CheckFully(), ButtonKind.Plain, 200f, 42f));
			full.name = "Check it fully";
			fullBox = (RectTransform)Ui.Column(card.transform, 4f, null, "Full check lines").transform;
			FillFull();
			VerticalLayoutGroup play = WordsUi.Card(side, "Play it headless");
			UiAnchors.Register("encounter.play_card", play);
			WordsUi.Heading(play.transform, StudioText.Get("encounters.side.play"));
			WordsUi.Note(play.transform, StudioText.Get("encounters.side.play_note", ("seeds", EncounterRuns.Seeds), ("party", StudioText.List(PartyNames()))));
			ThemedButton playButton = UiAnchors.Register("encounter.play", WorkbenchUi.Small(Buttons(play.transform, "Play buttons"), StudioText.Get("encounters.side.play_button"), () =>
			{
				if (Application.isPlaying && app != null)
				{
					app.StartCoroutine(PlayHeadless());
				}
				else
				{
					PlayNow();
				}
			}, ButtonKind.Primary, 200f, 42f));
			playButton.name = "Play it headless";
			playButton.interactable = !Playing;
			playBox = (RectTransform)Ui.Column(play.transform, 4f, null, "Run lines").transform;
			FillRuns();
			TryCard();
		}

		/// <summary>The party a headless fight and Try in game play it with, by the names the content gives them.</summary>
		public List<string> PartyNames()
		{
			StudioContent content = Content;
			return Party().Select(id => content?.Catalogue.Text(content.Catalogue.Unit(id)?.nameKey) ?? GameNames.Unit(id, null) ?? id).ToList();
		}

		/// <summary>The party a headless fight and Try in game play it with (the game's check party, as many as its place seats).</summary>
		public List<string> Party()
		{
			EncounterPlace place = Place;
			return FightContentCheck.EncounterParty.Take(Math.Max(1, place.Found && place.Seats > 0 ? place.Seats : 3)).ToList();
		}

		/// <summary>Runs the game loader's check on the fight as it is now and shows what it found.</summary>
		public List<string> CheckNow()
		{
			checksDue = false;
			Problems = EncounterRuns.QuickProblems(draft);
			FillChecks();
			return Problems;
		}

		/// <summary>Runs the game's full check on the fight as it is now (its place built and fought once under the AI) and shows what it found.</summary>
		public CheckReport CheckFully()
		{
			Full = EncounterRuns.FullCheck(draft);
			FillFull();
			StudioEvents.Raise("encounter.checked", ("encounter", draft.Id), ("errors", Full.HasErrors ? "yes" : "no"));
			return Full;
		}

		private void FillChecks()
		{
			if (checksBox == null)
			{
				return;
			}
			Clear(checksBox);
			foreach (string problem in Problems)
			{
				Line(checksBox, true, problem).name = "Problem";
			}
			if (Problems.Count == 0)
			{
				WordsUi.Note(checksBox, StudioText.Get("encounters.checks.none")).name = "No problems";
			}
		}

		private void FillFull()
		{
			if (fullBox == null || Full == null)
			{
				return;
			}
			Clear(fullBox);
			foreach (CheckFinding finding in Full.findings)
			{
				bool bad = finding.severity == CheckSeverity.Error;
				bool warn = finding.severity == CheckSeverity.Warning;
				RectTransform line = Line(fullBox, bad, bad ? StudioText.Get("encounters.checks.error", ("text", finding.message)) : warn ? StudioText.Get("encounters.checks.warning", ("text", finding.message)) : StudioText.Get("encounters.checks.info", ("text", finding.message)));
				line.name = bad ? "Error " + finding.check : warn ? "Warning " + finding.check : "Info " + finding.check;
				if (!bad && !warn)
				{
					Image mark = line.GetComponentInChildren<Image>();
					if (mark != null)
					{
						mark.sprite = StudioTheme.Current.SpriteOf("icon_check");
						mark.color = StudioTheme.Current.ColorOf("muted");
					}
				}
			}
		}

		private RectTransform Line(Transform parent, bool error, string text)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, "Line");
			row.childAlignment = TextAnchor.UpperLeft;
			Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(error ? "error" : "slotStatus"));
			Ui.Size(mark, 18f, 18f);
			TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(text), WordsUi.NoteSize, false, "text");
			words.richText = false;
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			return (RectTransform)row.transform;
		}

		/// <summary>Plays the fight headless for EncounterRuns.Seeds seeds now (the content read with its unsaved files), the results kept and shown.</summary>
		public List<FightRun> PlayNow()
		{
			StudioContent content = ContentWithDraft();
			List<string> party = Party();
			Runs = Enumerable.Range(1, EncounterRuns.Seeds).Select(seed => EncounterRuns.Play(content, draft.Id, seed, party)).ToList();
			FillRuns();
			StudioEvents.Raise("encounter.played", ("encounter", draft.Id));
			return Runs;
		}

		/// <summary>Plays the fight headless seed by seed, one a frame, the button greyed while it plays.</summary>
		public IEnumerator PlayHeadless()
		{
			if (Playing)
			{
				yield break;
			}
			Playing = true;
			Runs = new List<FightRun>();
			FillSide();
			yield return null;
			StudioContent content = ContentWithDraft();
			List<string> party = Party();
			for (int seed = 1; seed <= EncounterRuns.Seeds; seed++)
			{
				yield return null;
				Runs.Add(EncounterRuns.Play(content, draft.Id, seed, party));
				FillRuns();
			}
			Playing = false;
			FillSide();
			StudioEvents.Raise("encounter.played", ("encounter", draft.Id));
		}

		private void FillRuns()
		{
			if (playBox == null)
			{
				return;
			}
			Clear(playBox);
			if (Playing && Runs.Count < EncounterRuns.Seeds)
			{
				WordsUi.Note(playBox, StudioText.Get("encounters.play.playing", ("seed", Runs.Count + 1)));
			}
			foreach (FightRun run in Runs)
			{
				TextMeshProUGUI line = Ui.Text(playBox, StudioText.Sentence(EncounterRuns.Words(run)), WordsUi.TextSize, false, EncounterRuns.PlayedThrough(run) ? "text" : "error");
				line.name = "Run " + run.seed;
				line.richText = false;
				if (run.played.Count > 0)
				{
					WordsUi.Note(playBox, StudioText.Get("encounters.play.handlers", ("handlers", StudioText.List(run.played)))).name = "Played " + run.seed;
				}
				if (run.errors.Count > 0)
				{
					WordsUi.Note(playBox, StudioText.Plural("adventure.play.errors", run.errors.Count, ("first", run.errors[0])));
				}
				if (run.stall != null)
				{
					WordsUi.Note(playBox, StudioText.Get("encounters.play.stopped", ("where", run.stall.Split('\n')[0])));
				}
			}
		}

		private void TryCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Try in game");
			UiAnchors.Register("encounter.try_card", card);
			WordsUi.Heading(card.transform, StudioText.Get("encounters.side.try"));
			WordsUi.Note(card.transform, StudioText.Get("encounters.side.try_note"));
			Transform tryRow = Buttons(card.transform, "Try buttons");
			tryButton = UiAnchors.Register("encounter.try", WorkbenchUi.Small(tryRow, StudioText.Get("encounters.try.button"), () => TryInGame(), ButtonKind.Go, 200f, 42f));
			TryHereButton(tryRow);
			tryButton.name = "Try it in the game";
			tryButton.interactable = TryWhyNot() == null;
			Ui.WhyDisabled(tryButton, () => StudioText.Sentence(TryWhyNot() ?? ""));
			tryBox = (RectTransform)Ui.Column(card.transform, 4f, null, "Try lines").transform;
			if (Tried != null)
			{
				Ui.Text(tryBox, Tried, WordsUi.TextSize, false, "text").name = "Tried";
			}
		}

		/// <summary>Why Try in game can't run now, in words, or null: no game linked, or a fight the game's loader wouldn't load.</summary>
		public string TryWhyNot()
		{
			GameLink link = app?.Link;
			if (link == null || !link.Connected)
			{
				return StudioText.Get("atlas.try.no_game");
			}
			return Problems.Count > 0 ? StudioText.Get("encounters.try.why.problems") : null;
		}

		/// <summary>Tries the fight in the running game: saved first (the game reads fights from its files), then a test fight of it (playtest) with the party a headless fight plays; whether it was asked.</summary>
		public bool TryInGame()
		{
			if (TryWhyNot() != null)
			{
				return false;
			}
			if (draft.Unsaved && Save() != null)
			{
				return false;
			}
			PlayTestRequest request = new PlayTestRequest { Encounter = draft.Id };
			foreach (string member in Party())
			{
				request.Party.Add(new PlayTestMember { Unit = member });
			}
			TrySay(StudioText.Get("encounters.try.asked", ("fight", NameShown())), false);
			app.Link.PlayTest(request, answer =>
			{
				TrySay(answer.Ok ? StudioText.Get("encounters.try.started", ("fight", NameShown()), ("seed", answer.Seed?.ToString() ?? "")) : StudioText.Get("encounters.try.refused", ("why", answer.Why ?? "")), !answer.Ok);
			});
			StudioEvents.Raise("encounter.try", ("encounter", draft.Id));
			return true;
		}

		private void TrySay(string text, bool problem)
		{
			Tried = text;
			if (tryBox != null)
			{
				Clear(tryBox);
				Ui.Text(tryBox, text, WordsUi.TextSize, false, problem ? "error" : "text").name = "Tried";
			}
		}

		/// <summary>Goes back one change and says so.</summary>
		public void Undo()
		{
			if (draft.Undo())
			{
				Say(StudioText.Get("quest.said.undone"));
				FillBody();
			}
		}

		/// <summary>Does the last change undone again and says so.</summary>
		public void Redo()
		{
			if (draft.Redo())
			{
				Say(StudioText.Get("quest.said.redone"));
				FillBody();
			}
		}

		/// <summary>Saves the fight into the mod (EncounterDraft.Save), reads the program's content again for what it wrote and says so, or why it couldn't; null when saved, else why not.</summary>
		public string Save()
		{
			if (!draft.Unsaved)
			{
				return null;
			}
			List<string> written;
			try
			{
				written = draft.Save();
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				string why = ModChange.Said(failed, draft.ModRoot);
				Say(StudioText.Get("encounters.said.not_saved", ("why", why)), true);
				return why;
			}
			Content?.Reload(written.Concat(new[] { EncounterFiles.BoardPath(draft.ModRoot, draft.Battlefield) }).ToList());
			EncounterPlace.Forget();
			Say(StudioText.Get("encounters.said.saved", ("file", Relative(draft.FilePath))));
			CheckNow();
			return null;
		}

		/// <summary>Back to the mod's Adventures page (unsaved changes kept, the card saying so).</summary>
		public void Back()
		{
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new AdventuresPage(mod));
			}
		}

		/// <summary>The mod's page, scrolled to its C# (where a fight's C# scripts, steps and hooks are written).</summary>
		public void OpenCSharp()
		{
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new ModPage(mod) { ShowScripts = true });
			}
		}

		/// <summary>The mods folder.</summary>
		public string ModsRoot => Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar));

		/// <summary>The mods folder's content (the program's, shared with its other screens).</summary>
		public StudioContent Content => WorkbenchSession.ContentOf(ModsRoot, null);

		/// <summary>The mods folder's content with the fight's unsaved files laid over it.</summary>
		public StudioContent ContentWithDraft()
		{
			return StudioContent.Load(ModsRoot, draft.Edits());
		}

		/// <summary>The place the fight is fought on, as the content with its unsaved files builds it.</summary>
		public EncounterPlace Place => EncounterPlace.Of(PlaceContent(), draft.Battlefield);

		private StudioContent placeContent;

		private string placeEdits;

		private StudioContent PlaceContent()
		{
			string edits = draft.NewBoard == null ? "" : Characters.CharacterJson.Write(draft.NewBoard);
			if (placeContent == null || placeEdits != edits)
			{
				placeContent = draft.NewBoard == null ? Content : ContentWithDraft();
				placeEdits = edits;
			}
			return placeContent;
		}

		/// <summary>Runs the quick checks a moment after the last change and follows the game's link (the screen's keys follower calls it each frame).</summary>
		public void Tick()
		{
			if (checksDue && Time.realtimeSinceStartup - changedAt >= CheckAfter)
			{
				CheckNow();
				if (tryButton != null)
				{
					tryButton.interactable = TryWhyNot() == null;
				}
			}
			bool now = app?.Link != null && app.Link.Connected;
			if (now != linked)
			{
				linked = now;
				if (tryButton != null)
				{
					tryButton.interactable = TryWhyNot() == null;
				}
				RefreshTryStep();
			}
		}

		private void AfterChange()
		{
			if (!built)
			{
				return;
			}
			if (body == null || app != null && app.Page != this)
			{
				draft.Changed -= AfterChange;
				built = false;
				return;
			}
			RefreshTop();
			checksDue = true;
			changedAt = Time.realtimeSinceStartup;
			if (!Application.isPlaying)
			{
				CheckNow();
			}
		}

		private void RefreshTop()
		{
			if (undoButton == null)
			{
				return;
			}
			undoButton.interactable = draft.CanUndo;
			redoButton.interactable = draft.CanRedo;
			saveButton.interactable = draft.Unsaved;
			if (status != null)
			{
				string state = draft.IsNew ? StudioText.Get("encounters.status.new") : draft.Unsaved ? StudioText.Get("encounters.status.unsaved") : StudioText.Get("encounters.status.saved");
				status.text = said == null ? state : draft.Unsaved ? StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(said)), ("second", StudioText.Sentence(state))) : StudioText.Sentence(said);
			}
		}

		/// <summary>Says what a change did on the status line (a problem on the link bar too).</summary>
		public void Say(string text, bool problem = false)
		{
			said = text;
			RefreshTop();
			if (problem)
			{
				app?.LinkBar?.Say(StudioText.Sentence(text), true);
			}
		}

		private static Transform Buttons(Transform parent, string name)
		{
			FlowLayout buttons = WordsUi.Chips(parent, name);
			return buttons.transform;
		}

		private string Relative(string path)
		{
			string root = Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}

		private static string KeyOf(string modRoot, string id, bool changesGame)
		{
			return Path.GetFullPath(modRoot) + "|" + id + (changesGame ? "|game" : "");
		}

		/// <summary>Takes every child out of a holder.</summary>
		public static void Clear(RectTransform parent)
		{
			for (int i = parent.childCount - 1; i >= 0; i--)
			{
				GameObject child = parent.GetChild(i).gameObject;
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

		/// <summary>Ctrl+Z undoes, Ctrl+Shift+Z or Ctrl+Y redoes, while nothing is typed into and no dialog is open; whether it used the event.</summary>
		public bool Key(Event pressed)
		{
			if (pressed == null || pressed.type != EventType.KeyDown || !(pressed.control || pressed.command) || (pressed.keyCode != KeyCode.Z && pressed.keyCode != KeyCode.Y))
			{
				return false;
			}
			if (!Application.isPlaying || app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys)
			{
				return false;
			}
			GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField typing = focused != null ? focused.GetComponent<TMP_InputField>() : null;
			if (typing != null && typing.isFocused)
			{
				return false;
			}
			if (pressed.keyCode == KeyCode.Y || pressed.shift)
			{
				Redo();
			}
			else
			{
				Undo();
			}
			return true;
		}
	}

	/// <summary>Hands its encounter screen the key events (Undo and Redo) and runs its checks a moment after a change.</summary>
	public sealed class EncounterKeys : MonoBehaviour
	{
		/// <summary>The screen it hands them to.</summary>
		public EncounterScreen Screen;

		private void OnGUI()
		{
			if (Screen != null && Screen.Key(Event.current))
			{
				Event.current.Use();
			}
		}

		private void Update()
		{
			Screen?.Tick();
		}
	}
}
