using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A Show in game button (the workbench's top row, its answers said in the page's status line until where the game is changes, a refusal in bold after a cross) or a Try in game button with its note under it (the ability sentence screen: why it is off, what it does here, else the game's answer, a long ability name shortened in it so the rest reads; while its test fight waits for the caster's turn, what the game is doing) and, beside it, where its test fight is (the encounter and Hurt party, TryInGameFightDialog): kept to what ShowInGame offers where the game is now, followed from the link; a click does it, the button off while the game is asked; in a test fight whose caster the game said doesn't have the ability, one begun before Where Try in game fights changed, or one it started for another ability, it offers a new test fight, and a new test fight clicked is started even when the game's turn moved on while the ability was being sent; an ability aimed in the game offers Cast until the game's turn or place changes (not when the context names another ability aimed: Cast aims it again before confirming, and the game may name another of the unit's skills that shares its activity); while the game waits for a click (its context says so, or it refused waitsForClick) Close it and show (or try) gives that click first, then asks once, and is off for what still waits after (never a loop); off, saying why, while the game is older than the mod open needs (GameApiCheck).</summary>
	public sealed class ShowInGameButton : MonoBehaviour
	{
		/// <summary>The narrowest the workbench's button gets, in canvas units.</summary>
		public const float Least = 150f;

		/// <summary>The widest the workbench's button gets (a longer label or translation ends in "…"), in canvas units.</summary>
		public const float Most = 420f;

		/// <summary>The least height of Play it beside Try in game, so a long "What happened" under them takes its room from itself.</summary>
		public const float ButtonLeast = 52f;

		/// <summary>Try in game's height: a compact button under Play it, the screen's own action.</summary>
		public const float TryHeight = 46f;

		/// <summary>The note's text size.</summary>
		public const float NoteSize = 16f;

		/// <summary>The lines the note keeps room for, so what follows it doesn't move as it changes.</summary>
		public const int NoteLines = 2;

		/// <summary>The most lines Try in game's note shows (a longer one cut with "…", its whole text on hover), so it never squeezes what is under it.</summary>
		public const int NoteMostLines = 3;

		/// <summary>How long an answer stays said when the game moves on at once (a cast ending the turn), in seconds, so it can be read.</summary>
		public static float HoldSeconds = 4f;

		private float saidAt;

		private StudioApp app;

		private Func<ShowCharacter> character;

		private Func<ShowAbility> ability;

		private Action<Action<string>> ready;

		private TextMeshProUGUI status;

		private Image refusalMark;

		private string said;

		private bool saidProblem;

		private string saidShown;

		private bool asking;

		private string aimedAt;

		private string aimedTurn;

		private string aimedAbility;

		private ShowOffer shownOffer;

		private ShowOffer saidOffer;

		private Action watched;

		private string refusedWaits;

		private string refusedPlace;

		private string failedKey;

		private string clickedKey;

		private string lackingAbility;

		private int lackingFight;

		private ThemedButton encounterButton;

		private string noteWhole;

		private float noteFitWidth = -1f;

		private ShowOffer clicked;

		/// <summary>The button.</summary>
		public ThemedButton Button { get; private set; }

		/// <summary>The answer said now (the game's, or why it couldn't be asked), or null.</summary>
		public string Said => said;

		/// <summary>Whether the answer said is a refusal.</summary>
		public bool SaidProblem => said != null && saidProblem;

		/// <summary>Whether the game is being asked now.</summary>
		public bool IsAsking => asking;

		/// <summary>The note under it (Try in game's), or null.</summary>
		public TextMeshProUGUI Note { get; private set; }

		/// <summary>What the note says, whole (the note itself may show a long ability name shortened), or null before it said anything.</summary>
		public string NoteWhole => noteWhole;

		/// <summary>What it offers now.</summary>
		public ShowOffer Offer { get; private set; }

		/// <summary>Why it can't be used now, or null when it can.</summary>
		public string Reason => Offer != null && !Offer.Enabled && !asking ? Offer.Note : null;

		/// <summary>What it does here, or why it can't be used (null while the game is asked).</summary>
		public string Hint => Offer != null && !asking ? Offer.Note : null;

		/// <summary>The game's context it reads (ShowInGame.ContextOf the app's link unless set: pictures and tests give one).</summary>
		public Func<IGameShowContext> Context { get; set; }

		/// <summary>Whether a game is connected (the app's link unless set).</summary>
		public Func<bool> Connected { get; set; }

		/// <summary>Whether the page already says a reason the button is off in its own words (the workbench's line that Send to game and Show in game need the game), so its hover leaves it out; null: never.</summary>
		public Func<string, bool> SaidBeside { get; set; }

		/// <summary>Called after what it offers was brought up to date (so the page can say its Reason).</summary>
		public Action Changed { get; set; }

		/// <summary>Builds Show in game into the workbench's top row for the character facts gives, its answers said in a status line, as tall as the row's buttons; a refusal's mark sits right before the status line's words (the room the line had to spare goes before the mark, not between the mark and the words).</summary>
		public static ShowInGameButton ForCharacter(Transform row, StudioApp app, Func<ShowCharacter> facts, TextMeshProUGUI status, float height)
		{
			ThemedButton button = WorkbenchUi.Small(row, StudioText.Get("show_in_game.show"), null, ButtonKind.Plain, Least, height);
			button.name = "Show in game";
			ShowInGameButton made = button.gameObject.AddComponent<ShowInGameButton>();
			made.character = facts;
			made.status = status;
			made.refusalMark = Ui.Image(status.transform.parent ?? row, "icon_cross", StudioTheme.Current.ColorOf("onBackground"), "Refusal mark");
			made.refusalMark.raycastTarget = false;
			LayoutElement mark = Ui.Size(made.refusalMark, 16f, 16f);
			mark.minWidth = 16f;
			made.refusalMark.transform.SetSiblingIndex(status.transform.GetSiblingIndex());
			made.refusalMark.gameObject.SetActive(false);
			LayoutElement words = status.GetComponent<LayoutElement>();
			if (words != null && words.flexibleWidth > 0f && status.transform.parent != null && status.transform.parent.GetComponent<HorizontalLayoutGroup>() != null)
			{
				words.flexibleWidth = 0f;
				Ui.Space(status.transform.parent).SetSiblingIndex(made.refusalMark.transform.GetSiblingIndex());
			}
			return made.Begin(app, button, null);
		}

		/// <summary>Builds Try in game, and its note under it, into the ability screen's column for the ability facts gives; ready (may be null) runs before the game is asked, making it read the ability as it is now (the screen's unsaved changes sent live, or saved and read again), then calls back with why it couldn't or null.</summary>
		public static ShowInGameButton ForAbility(Transform column, StudioApp app, Func<ShowAbility> facts, Action<Action<string>> ready)
		{
			VerticalLayoutGroup holder = Ui.Column(column, 4f, null, "Try in game");
			HorizontalLayoutGroup tryRow = Ui.Row(holder.transform, 6f, null, "Try in game row");
			tryRow.childAlignment = TextAnchor.MiddleLeft;
			ThemedButton button = WorkbenchUi.Small(tryRow.transform, StudioText.Get("show_in_game.try"), null, ButtonKind.Plain, 100f, TryHeight);
			button.name = "Try in game";
			TextMeshProUGUI note = Ui.Text(holder.transform, "", NoteSize, false, "muted");
			note.name = "Try in game note";
			Ui.Size(note).minHeight = NoteLines * NoteSize * 1.3f;
			TextLines.Cap(note, NoteMostLines);
			ShowInGameButton made = holder.gameObject.AddComponent<ShowInGameButton>();
			Ui.Tooltip(note, () => made != null && made.noteWhole != null && note != null && note.text != made.noteWhole ? made.noteWhole : null);
			made.ability = facts;
			made.ready = ready;
			made.Note = note;
			made.encounterButton = WorkbenchUi.Small(tryRow.transform, "", made.PickEncounter, ButtonKind.Plain, 70f, TryHeight);
			made.encounterButton.name = "Try in game's fight";
			made.tryRow = (RectTransform)tryRow.transform;
			HorizontalLayoutGroup underRow = Ui.Row(holder.transform, 6f, null, "Try in game's fight row");
			underRow.childAlignment = TextAnchor.MiddleLeft;
			underRow.transform.SetSiblingIndex(tryRow.transform.GetSiblingIndex() + 1);
			made.underRow = (RectTransform)underRow.transform;
			underRow.gameObject.SetActive(false);
			made.encounterButton.label.overflowMode = TextOverflowModes.Ellipsis;
			made.encounterButton.label.fontSize = 16f;
			made.encounterButton.label.enableAutoSizing = true;
			made.encounterButton.label.fontSizeMax = 16f;
			made.encounterButton.label.fontSizeMin = EncounterLeastSize;
			made.ShowFight();
			return made.Begin(app, button, note);
		}

		/// <summary>Try in game's fight as TryInGameFight is now, on the button beside Try in game that opens it (TryInGameFightDialog): the encounter by name, and that the party starts hurt when it does; as wide as the row leaves it, ending in "…"; what Try in game offers brought up to date (a test fight going on may now need a new one).</summary>
		private void ShowFight()
		{
			if (this == null || encounterButton == null)
			{
				return;
			}
			string encounter = GameNames.Encounter(TryInGameFight.Encounter);
			encounterButton.label.text = TryInGameFight.Hurt ? StudioText.Get("show_in_game.try.in_hurt", ("encounter", encounter)) : StudioText.Get("show_in_game.try.in", ("encounter", encounter));
			LayoutElement place = encounterButton.GetComponent<LayoutElement>();
			place.minWidth = 70f;
			place.preferredWidth = encounterButton.label.GetPreferredValues(encounterButton.label.text).x + 26f;
			place.flexibleWidth = FightUnder ? 0f : 1f;
			string first = (encounter ?? "").Split(' ').FirstOrDefault() ?? "";
			encounterLeast = encounterButton.label.GetPreferredValues(StudioText.Get("show_in_game.try.in", ("encounter", first))).x + 26f;
			fightRowWidth = -1f;
			if (Button != null)
			{
				Refresh();
			}
		}

		/// <summary>Hurt party turned on or off for the next quick test fights (as the fight's dialog does).</summary>
		public void ToggleHurt()
		{
			TryInGameFight.Hurt = !TryInGameFight.Hurt;
			ShowFight();
		}

		/// <summary>The button beside Try in game: where it fights (TryInGameFightDialog: the encounter, Hurt party), shown again here once changed.</summary>
		public void PickEncounter()
		{
			app?.ShowDialog(new TryInGameFightDialog(ShowFight));
		}

		/// <summary>Brings the button up to date with where the game is: its label, face (Cast in the go colour) and whether it works, the note; an answer said forgotten once the offer changes, and a pending Cast once the game's place, turn or ability changed.</summary>
		public void Refresh()
		{
			Refresh(false);
		}

		/// <summary>Refresh, keeping the answer said when keep (the offer changed by the answer itself).</summary>
		private void Refresh(bool keep)
		{
			if (this == null || Button == null)
			{
				return;
			}
			IGameShowContext context = (Context ?? (() => ShowInGame.ContextOf(app?.Link)))() ?? ShowContext.None;
			bool connected = (Connected ?? (() => app != null && app.Link != null && app.Link.Connected))();
			if (refusedWaits != null && (context.Place != refusedPlace || context.Waiting != null))
			{
				refusedWaits = null;
			}
			if (failedKey != null && context.Waiting?.Key != failedKey)
			{
				failedKey = null;
			}
			ShowOffer offer;
			if (ability != null)
			{
				ShowAbility facts = ability();
				if (aimedAt != null && (!connected || context.Place != GameState.Fight || context.TurnUnit != aimedTurn || facts.Id != aimedAbility))
				{
					aimedAt = null;
				}
				int fight = app?.Link?.FightNumber ?? 0;
				bool lacking = lackingAbility != null && lackingAbility == facts.Id && lackingFight == fight || ShowInGame.Lacks(context, facts, TryInGameFight.StartedFor(fight, facts.Id));
				offer = ShowInGame.ForAbility(connected, context, facts, aimedAt, refusedWaits, failedKey, lacking, TryInGameFight.ChangedSince(fight), TryInGameFight.StartedForAnother(fight, facts.Id));
			}
			else
			{
				ShowCharacter facts = character();
				bool otherFolder = connected && app?.Link != null && LinkBar.ReadsAnotherFolder(app.Link.State.ModsFolder, facts.ModsRoot ?? StudioSettings.ModsFolder);
				offer = ShowInGame.ForCharacter(connected, otherFolder, context, facts, refusedWaits, failedKey);
			}
			string tooOld = connected ? GameApiCheck.ForMod(app?.Link, (app?.Page as IModPage)?.ModRoot) : null;
			if (tooOld != null)
			{
				offer = ShowInGame.Refused(offer.Label, tooOld);
			}
			if (keep && said != null)
			{
				saidOffer = offer;
			}
			if (!keep && !offer.Same(saidOffer ?? shownOffer) && !asking && said != null && Time.realtimeSinceStartup - saidAt >= HoldSeconds)
			{
				if (status != null && status.text == saidShown)
				{
					status.text = "";
				}
				said = null;
				saidOffer = null;
			}
			shownOffer = offer;
			Offer = offer;
			Button.interactable = offer.Enabled && !asking;
			WorkbenchPage.Face(Button, offer.Kind == ShowOfferKind.Cast ? ButtonKind.Primary : ButtonKind.Plain);
			Relabel(offer.Label);
			if (refusalMark != null)
			{
				refusalMark.gameObject.SetActive(said != null && saidProblem && status != null && status.text == saidShown);
			}
			if (Note != null)
			{
				noteWhole = said ?? offer.Note ?? "";
				FitNote();
				Note.color = StudioTheme.Current.ColorOf(said != null && saidProblem ? "error" : "muted");
			}
			Changed?.Invoke();
		}

		/// <summary>The fewest letters of a name's second word (or of a one-word name) Try in game's note keeps when it shortens the name; a shorter remnant says nothing ("Bottle…" of the mod's Bottle Chomp and Bottle Bash alike), so the name stays whole (FitNote).</summary>
		public const int NoteNameLeast = 4;

		/// <summary>How much of a name Try in game's note keeps at least when it shortens it: its first word and NoteNameLeast letters of the next, or NoteNameLeast letters of a one-word name (all of a shorter one).</summary>
		public static int LeastKept(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return 0;
			}
			int space = name.IndexOf(' ');
			int least = space > 0 ? space + 1 + NoteNameLeast : NoteNameLeast;
			return Mathf.Min(least, name.Length);
		}

		/// <summary>Try in game's note at its width: its whole text when it fits NoteMostLines lines, or when only its end after the names in it is cut (TextLines.Cap: a note that names the ability first, as Close it and try's does); else the names in it (the ability's, the one its test fight was started for) shortened with "…", the longer first and as little as they need, so what the button does still reads; a name that would keep less than LeastKept of it (a long translation, where even a short name doesn't fit) stays whole and the note's end is cut instead; the whole text on hover.</summary>
		private void FitNote()
		{
			if (Note == null)
			{
				return;
			}
			float width = Note.rectTransform.rect.width;
			noteFitWidth = width;
			string text = noteWhole ?? "";
			string other = TryInGameFight.Began?.abilityName;
			List<string> names = new[] { ability?.Invoke()?.Name, other }.Where(n => !string.IsNullOrEmpty(n)).Distinct().OrderByDescending(n => n.Length).ToList();
			if (NamesBeforeTheCut(Note, width, NoteMostLines, text, names))
			{
				Note.text = text;
				return;
			}
			foreach (string name in names)
			{
				string fitted = NameLines.FitLines(Note, width, NoteMostLines, text, name);
				int least = LeastKept(name);
				text = fitted != text && Enumerable.Range(0, least).Any(k => k < name.Length && fitted == text.Replace(name, name.Substring(0, k).TrimEnd() + "…")) ? text : fitted;
			}
			Note.text = text;
		}

		/// <summary>Whether a text too long for some lines of a width keeps every name in it whole when only its end is cut (each name ends within those lines, a "…" after it): a text that names them first.</summary>
		public static bool NamesBeforeTheCut(TMP_Text label, float width, int lines, string text, IEnumerable<string> names)
		{
			List<int> ends = names.Where(n => !string.IsNullOrEmpty(n) && text.Contains(n)).Select(n => text.IndexOf(n, StringComparison.Ordinal) + n.Length).ToList();
			if (label == null || width <= 1f || ends.Count == 0)
			{
				return false;
			}
			string tall = "Ag";
			for (int i = 1; i < lines; i++)
			{
				tall += "\nAg";
			}
			float most = label.GetPreferredValues(tall, width, 0f).y + 0.5f;
			if (label.GetPreferredValues(text, width, 0f).y <= most)
			{
				return false;
			}
			string kept = text.Substring(0, ends.Max()) + " …";
			return label.GetPreferredValues(kept, width, 0f).y <= most;
		}

		/// <summary>Does what it offers: the game asked (after the ready step, for Try in game), the button off until it answers, the answer said.</summary>
		public void Click()
		{
			GameLink link = app?.Link;
			if (Offer == null || !Offer.Enabled || asking || link == null)
			{
				return;
			}
			if (ability != null)
			{
				clicked = Offer;
				Asking();
				if (ready == null)
				{
					TryNow(link);
					return;
				}
				ready(problem =>
				{
					if (this == null)
					{
						return;
					}
					if (problem != null)
					{
						asking = false;
						Say(problem, true);
						return;
					}
					TryNow(link);
				});
				return;
			}
			Asking();
			ShowOffer shown = Offer;
			string place = CurrentPlace();
			string waits = null;
			clickedKey = CurrentContext().Waiting?.Key;
			ShowInGame.DoCharacter(link, shown, character(), (ok, words) =>
			{
				if (this == null)
				{
					return;
				}
				asking = false;
				Clicked(shown, ok, waits, place);
				Say(words, !ok);
			}, layer => waits = layer);
		}

		/// <summary>After an answer: a Close it and show (or try) given once forgets the refusal it answered and, when it didn't do it, keeps what still waits so it isn't offered again for it (never a loop); a plain one refused because the game waits for a click Click through gives offers Close it and show (or try) there.</summary>
		private void Clicked(ShowOffer asked, bool ok, string waits, string place)
		{
			if (asked.CloseFirst)
			{
				refusedWaits = null;
				string still = CurrentContext().Waiting?.Key;
				failedKey = !ok && still != null && still == clickedKey ? still : null;
				if (!ok && waits != null && still != clickedKey && GameClicks.Closable(waits))
				{
					refusedWaits = waits;
					refusedPlace = place;
				}
				return;
			}
			if (!ok && waits != null && GameClicks.Closable(waits))
			{
				refusedWaits = waits;
				refusedPlace = place;
			}
		}

		/// <summary>The game's context as the button reads it now.</summary>
		private IGameShowContext CurrentContext()
		{
			return (Context ?? (() => ShowInGame.ContextOf(app?.Link)))() ?? ShowContext.None;
		}

		/// <summary>Where the game is now, as the button reads it.</summary>
		private string CurrentPlace()
		{
			return CurrentContext().Place;
		}

		/// <summary>How long Try in game waits for the game to be ready again after reading the ability (an apply at the title reloads it), in seconds.</summary>
		public const float ReadyWaitSeconds = 20f;

		/// <summary>Try in game once the game reads the ability as it is now: what it offers there now (the game may have moved on meanwhile) done, the answer said; while the game is busy after reading it (its title reloaded) it waits for it, up to ReadyWaitSeconds, and says why when it never is.</summary>
		private void TryNow(GameLink link)
		{
			asking = false;
			Refresh(true);
			if (link == null)
			{
				return;
			}
			ShowOffer promised = clicked;
			clicked = null;
			if (promised != null && promised.Kind == ShowOfferKind.QuickFight && Offer != null && !Offer.Enabled && Offer.Kind != ShowOfferKind.QuickFight && link.Connected && CurrentContext().Place == GameState.Fight && ability().NotYet == null)
			{
				Offer = promised;
			}
			if (Offer == null || !Offer.Enabled)
			{
				if (isActiveAndEnabled && link.Connected)
				{
					Asking();
					StartCoroutine(TryWhenReady(link));
				}
				else
				{
					Say(Offer?.Note ?? StudioText.Get("show_in_game.not.busy"), true);
				}
				return;
			}
			ShowOffer asked = Offer;
			ShowAbility facts = ability();
			IGameShowContext before = CurrentContext();
			string turn = before.TurnUnit;
			string place = CurrentPlace();
			string waits = null;
			bool lacks = false;
			clickedKey = before.Waiting?.Key;
			Asking();
			ShowInGame.DoAbility(link, asked, facts, (ok, words) =>
			{
				if (this == null)
				{
					return;
				}
				asking = false;
				aimedAt = ok && asked.Kind == ShowOfferKind.Aim ? asked.Target : null;
				aimedTurn = turn;
				aimedAbility = facts.Id;
				if (asked.Kind == ShowOfferKind.QuickFight && ok)
				{
					lackingAbility = null;
				}
				Clicked(asked, ok, waits, place);
				if (lacks)
				{
					said = null;
					Refresh(true);
					return;
				}
				Say(words, !ok);
			}, layer => waits = layer, refusal =>
			{
				if (refusal == ShowRefusal.UnknownAbility && before.TestFight)
				{
					lacks = true;
					lackingAbility = facts.Id;
					lackingFight = link.FightNumber;
				}
			});
		}

		/// <summary>Waits for the game to offer Try in game again (it reloads after reading the ability), then tries; says why when it doesn't in time.</summary>
		private System.Collections.IEnumerator TryWhenReady(GameLink link)
		{
			float until = Time.realtimeSinceStartup + ReadyWaitSeconds;
			while (Time.realtimeSinceStartup < until && link.Connected)
			{
				yield return new WaitForSecondsRealtime(0.25f);
				Refresh(true);
				if (Offer != null && Offer.Enabled)
				{
					asking = false;
					TryNow(link);
					yield break;
				}
				asking = true;
			}
			asking = false;
			Say(Offer?.Note ?? StudioText.Get("show_in_game.not.busy"), true);
		}

		/// <summary>Offers Cast as though the game had just aimed the ability at a unit (its runtime id) on this turn (pictures and tests).</summary>
		public void Aimed(string unit)
		{
			aimedAt = unit;
			aimedTurn = (Context ?? (() => ShowInGame.ContextOf(app?.Link)))()?.TurnUnit;
			aimedAbility = ability?.Invoke().Id;
			said = null;
			Refresh();
		}

		/// <summary>The smallest the words on the button of where Try in game fights get before they are cut with "…" (a little smaller keeps "In Cave Wolves…" whole beside Try in game).</summary>
		public const float EncounterLeastSize = 14f;

		private RectTransform tryRow;

		private RectTransform underRow;

		private float encounterLeast;

		private float fightRowWidth = -1f;

		/// <summary>Whether the button beside Try in game (where it fights) is on a row of its own under it.</summary>
		public bool FightUnder => underRow != null && underRow.gameObject.activeSelf;

		/// <summary>Puts the button of where Try in game fights beside it while it shows at least the encounter's first word there ("In Cave…"; a little cut with "…" is fine), else on a row of its own under it (a long translation of Try in game), where its whole text shows.</summary>
		private void PlaceFight()
		{
			if (tryRow == null || underRow == null || encounterButton == null || Button == null)
			{
				return;
			}
			float width = ((RectTransform)transform).rect.width;
			if (width <= 0f || Mathf.Abs(width - fightRowWidth) < 1f)
			{
				return;
			}
			fightRowWidth = width;
			float tryWidth = LayoutUtility.GetPreferredWidth((RectTransform)Button.transform);
			bool under = tryWidth + 6f + encounterLeast > width + 0.5f;
			if (under == FightUnder)
			{
				return;
			}
			encounterButton.transform.SetParent(under ? underRow : tryRow, false);
			encounterButton.GetComponent<LayoutElement>().flexibleWidth = under ? 0f : 1f;
			underRow.gameObject.SetActive(under);
			LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
		}

		private void Update()
		{
			if (Note != null && noteWhole != null && Mathf.Abs(Note.rectTransform.rect.width - noteFitWidth) > 1f)
			{
				FitNote();
			}
			PlaceFight();
			if (refusalMark != null && refusalMark.gameObject.activeSelf && (status == null || status.text != saidShown))
			{
				refusalMark.gameObject.SetActive(false);
			}
			if (said != null && !asking && saidOffer != null && Offer != null && !Offer.Same(saidOffer) && Time.realtimeSinceStartup - saidAt >= HoldSeconds)
			{
				Refresh();
			}
		}

		private void OnDestroy()
		{
			ShowInGame.Unwatch(app?.Link, watched);
		}

		/// <summary>Takes its button and note (why the button is off said on hover, unless the note under it or the status line beside it says it already), follows the link and shows what it offers now.</summary>
		private ShowInGameButton Begin(StudioApp owner, ThemedButton button, TextMeshProUGUI note)
		{
			app = owner;
			Button = button;
			Note = note;
			button.onClick.AddListener(Click);
			Ui.WhyDisabled(button, () => this != null && !Says(Note, Reason) && !Says(status, Reason) && SaidBeside?.Invoke(Reason) != true ? Reason : null);
			watched = () =>
			{
				if (this == null)
				{
					ShowInGame.Unwatch(owner?.Link, watched);
					return;
				}
				Refresh();
			};
			ShowInGame.Watch(owner?.Link, watched);
			Refresh();
			return this;
		}

		/// <summary>Whether a note showing on screen already says a text (the Try in game note under the button, or the workbench's status line beside it), so the button's hover doesn't say it again over it.</summary>
		private static bool Says(TextMeshProUGUI note, string text)
		{
			return note != null && !string.IsNullOrEmpty(text) && note.gameObject.activeInHierarchy && note.text == text;
		}

		/// <summary>The game is being asked: the button off, said so.</summary>
		private void Asking()
		{
			asking = true;
			Say(StudioText.Get("show_in_game.asking"), false);
		}

		/// <summary>Says an answer, in the note or the status line, until the offer changes.</summary>
		private void Say(string text, bool problem)
		{
			said = text;
			saidProblem = problem;
			saidAt = Time.realtimeSinceStartup;
			saidShown = problem ? Bold(text) : text;
			if (status != null)
			{
				status.text = saidShown;
			}
			Refresh(true);
		}

		/// <summary>A text in bold (TextMeshPro's tag), so a refusal stands out on a line of the window's background, where the theme's error colour can't be read.</summary>
		private static string Bold(string text)
		{
			return string.Format("<b>{0}</b>", text);
		}

		/// <summary>Gives the button its label, as wide as it needs: the workbench's from Least to Most (then ending in "…"); Try in game's whole, the fight's button beside it taking what is left.</summary>
		private void Relabel(string text)
		{
			if (Button.label == null)
			{
				return;
			}
			Button.label.text = text;
			if (Note != null)
			{
				LayoutElement own = Button.GetComponent<LayoutElement>();
				own.preferredWidth = Button.label.GetPreferredValues(text).x + 26f;
				own.minWidth = own.preferredWidth;
				return;
			}
			Button.label.overflowMode = TextOverflowModes.Ellipsis;
			LayoutElement size = Button.GetComponent<LayoutElement>();
			float wide = Mathf.Min(Most, Mathf.Max(Least, Button.label.GetPreferredValues(text).x + 26f));
			size.preferredWidth = wide;
			size.minWidth = wide;
		}
	}
}
