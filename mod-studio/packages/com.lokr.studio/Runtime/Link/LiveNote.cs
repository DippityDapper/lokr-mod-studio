using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>What a refresh of the roster did to a hero, as the screen that knows it says.</summary>
	public enum LiveRosterNews
	{
		Updated,
		Added,
		Removed
	}

	/// <summary>A screen's note on its live changes (LiveChanges), shown only while a game is connected: a small card with a checkbox "Live in the game" (unticked pauses live changes, for every screen) and, beside it or under it (stacked), what the game refreshed last ("Ana refreshed in the fight", "Ana added to the roster"), what shows only next time and why, the game's problems and a change it couldn't take, all in the language in use.</summary>
	public sealed class LiveNote : MonoBehaviour
	{
		/// <summary>The note's text size.</summary>
		public const float TextSize = 18f;

		/// <summary>The checkbox's size, in canvas units.</summary>
		public const float CheckSize = 22f;

		/// <summary>The size a note's words in a row shrink to, from TextSize, when even in brief they are wider than the card (a longer language at 1080), before they end in "…".</summary>
		public const float WordsLeast = 15f;

		/// <summary>The most a note in a row asks for unless the line it shares gives it more (Most): its words end in "…" beyond it, so the line's other texts keep their room.</summary>
		public const float RowWidth = 780f;

		private Func<string> thingOf;

		private Func<string> elsewhereOf;

		private LiveChanges live;

		private GameLink link;

		private string modRoot;

		private Func<string, string> nameOf;

		private Func<string, LiveRosterNews> rosterOf;

		private Image box;

		private TextMeshProUGUI words;

		private LiveStatus before;

		private bool stacked;

		private string whole = "";

		private float fittedWidth = -1f;

		/// <summary>The fewest letters a name is shortened to (then "…") to make room for the rest of the note.</summary>
		public const int ShortestName = 8;

		/// <summary>What the last note built was about (its mod and the thing its screen edits), so a note built again for the same thing (its screen laid out again) leaves out the same earlier answer, and no more.</summary>
		private static string lastThing;

		/// <summary>The mod's answer about another thing when a note was first built for the last thing (null: none), which its notes leave out.</summary>
		private static LiveStatus lastBefore;

		/// <summary>The most lines the stacked note shows (a longer one ends in "…", its whole text kept for a tooltip), so a long name never runs it off the bottom of a narrow column.</summary>
		public const int StackedLines = 3;

		/// <summary>The note's words after the checkbox, whole (on screen a long name in them may be shortened, Short; the whole words then show on hover).</summary>
		public string Shown => words == null ? "" : whole;

		/// <summary>The note's words as they show now (a long name in them maybe shortened, Short; in brief when short of room).</summary>
		public string OnScreen => words == null ? "" : words.text;

		/// <summary>The label showing the note's words.</summary>
		public TextMeshProUGUI WordsLabel => words;

		/// <summary>Whether the note shows (a game is connected).</summary>
		public bool Showing => gameObject.activeSelf;

		/// <summary>Whether its checkbox is ticked (live changes not paused).</summary>
		public bool On => live != null && !live.Paused;

		/// <summary>Builds the note into a parent for a mod's changes (built for another thing than the last note, the mod's last answer, about that other thing, isn't repeated: Since): a card holding the checkbox and the words in a row (RowWidth wide, the words on one line ending in "…" when short of room) or stacked (the words wrapping under the checkbox); nameOf names a unit or hero id for the words (null: the id), rosterOf says what a roster refresh did to a hero (null: updated), thingOf names what the screen edits (a character, an ability) for when the game shows nothing of it, elsewhereOf (may be null) says in words where the game shows another part of it instead (the fight has another level of the character), said in place of "the game isn't showing it".</summary>
		public static LiveNote Build(Transform parent, StudioApp app, string modRoot, Func<string, string> nameOf, Func<string, LiveRosterNews> rosterOf, Func<string> thingOf, bool stacked, Func<string> elsewhereOf = null)
		{
			VerticalLayoutGroup card = Ui.Card(parent, stacked ? Ui.Pad(16, 16, 10, 12) : Ui.Pad(12, 16, 4, 4), 4f);
			card.name = "Live in the game";
			LiveNote note = card.gameObject.AddComponent<LiveNote>();
			note.live = app?.Live;
			note.link = app?.Link;
			note.modRoot = modRoot;
			note.nameOf = nameOf;
			note.rosterOf = rosterOf;
			note.thingOf = thingOf;
			note.elsewhereOf = elsewhereOf;
			note.stacked = stacked;
			Transform line = stacked ? card.transform : Ui.Row(card.transform, 8f, null, "Line").transform;
			if (!stacked)
			{
				LayoutElement cardSize = Ui.Size(card, RowWidth, flexibleWidth: 0f);
				cardSize.minWidth = RowWidth / 2f;
				note.cardSize = cardSize;
				HorizontalLayoutGroup row = line.GetComponent<HorizontalLayoutGroup>();
				row.childAlignment = TextAnchor.MiddleLeft;
				row.childForceExpandWidth = false;
			}
			HorizontalLayoutGroup toggle = Ui.Row(line, 6f, null, "Live toggle");
			toggle.childAlignment = TextAnchor.MiddleLeft;
			toggle.childForceExpandWidth = false;
			note.box = Ui.Image(toggle.transform, "check_on", null, "Check");
			LayoutElement boxSize = Ui.Size(note.box, CheckSize, CheckSize);
			boxSize.minWidth = CheckSize;
			TextMeshProUGUI label = Ui.Text(toggle.transform, StudioText.Get("live.title"), TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			if (stacked)
			{
				Ui.Size(label, flexibleWidth: 1f).minWidth = 0f;
				toggle.childForceExpandWidth = false;
			}
			else
			{
				label.enableWordWrapping = false;
				Ui.Size(label).minWidth = label.preferredWidth;
				note.label = label;
				Ui.Tooltip(toggle, () => note != null && !note.Labelled ? StudioText.Get("live.title") : null);
			}
			Image catcher = toggle.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			Button button = toggle.gameObject.AddComponent<Button>();
			button.transition = Selectable.Transition.None;
			button.targetGraphic = catcher;
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("switch");
				note.Toggle();
			});
			note.words = Ui.Text(line, "", TextSize, false, "muted", stacked ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft);
			if (stacked)
			{
				RunSetupUi.AtMost(note.words, StackedLines);
			}
			else
			{
				note.words.enableWordWrapping = false;
				note.words.overflowMode = TextOverflowModes.Ellipsis;
				note.words.enableAutoSizing = true;
				note.words.fontSizeMax = TextSize;
				note.words.fontSizeMin = WordsLeast;
				LayoutElement wordsSize = Ui.Size(note.words, flexibleWidth: 1f);
				wordsSize.minWidth = 0f;
			}
			TextMeshProUGUI shown = note.words;
			Ui.Tooltip(shown, () => shown != null && shown.text != note.whole ? note.whole : null);
			if (note.live != null)
			{
				string about = LiveChanges.Key(modRoot) + "|" + thingOf?.Invoke();
				if (about != lastThing)
				{
					lastBefore = lastThing != null ? note.live.LastAnswerOf(modRoot) : null;
					lastThing = about;
				}
				note.before = lastBefore;
				note.live.Updated += note.Refresh;
			}
			note.Refresh();
			return note;
		}

		/// <summary>Pauses live changes, or resumes them (for every screen).</summary>
		public void Toggle()
		{
			if (live != null)
			{
				live.Paused = !live.Paused;
			}
		}

		/// <summary>Shows how the mod's live changes stand now (in brief, and then with names shortened, when the whole words don't fit: the whole on hover); hidden while no game is connected.</summary>
		public void Refresh()
		{
			if (this == null)
			{
				if (live != null)
				{
					live.Updated -= Refresh;
				}
				return;
			}
			LiveStatus status = Since(live == null ? new LiveStatus { State = LiveState.NoGame } : live.StatusOf(modRoot), before);
			bool shows = status.State != LiveState.NoGame;
			if (gameObject.activeSelf != shows)
			{
				gameObject.SetActive(shows);
			}
			if (!shows)
			{
				return;
			}
			string modName = System.IO.Path.GetFileName(LiveChanges.Key(modRoot));
			string thing = thingOf?.Invoke();
			string elsewhere = elsewhereOf?.Invoke();
			(string text, string color) = Words(status, nameOf, rosterOf, modName, thing, elsewhere);
			whole = text;
			briefWords = Words(status, nameOf, rosterOf, modName, thing, elsewhere, 0, true).text;
			FitCard();
			fittedWidth = Room();
			bool brief = briefed || fittedWidth > 1f && !Fits(text, fittedWidth);
			int most = Shortened(fittedWidth, cap => Words(status, nameOf, rosterOf, modName, thing, elsewhere, cap, brief).text);
			words.text = most > 0 || brief ? Words(status, nameOf, rosterOf, modName, thing, elsewhere, most, brief).text : text;
			words.color = StudioTheme.Current.ColorOf(color);
			box.sprite = StudioTheme.Current.SpriteOf(live.Paused ? "check_off" : "check_on");
		}

		private LayoutElement cardSize;

		private TextMeshProUGUI label;

		private string briefWords;

		/// <summary>Whether a note in a row shows its label "Live in the game" beside the checkbox: a notes line short of room takes it away before the answer beside it shortens a name or what is saved shortens to its least (NotesShare, C-16), the checkbox then saying it on hover; stacked notes always show it.</summary>
		public bool Labelled
		{
			get => label == null || label.gameObject.activeSelf;
			set
			{
				if (label == null || label.gameObject.activeSelf == value)
				{
					return;
				}
				label.gameObject.SetActive(value);
				fittedWidth = -1f;
				Refresh();
			}
		}

		private bool briefed;

		private float widest = RowWidth;

		/// <summary>The most width a note in a row asks for: RowWidth, or more when the line it shares has the room (NotesShare: what is left beside what is saved and the game's answer), so a long name is shortened only when the line is really full (A8-04).</summary>
		public float Most
		{
			get => widest;
			set
			{
				float wanted = Mathf.Max(RowWidth, value);
				if (stacked || Mathf.Abs(widest - wanted) < 1f)
				{
					return;
				}
				widest = wanted;
				fittedWidth = -1f;
				Refresh();
			}
		}

		/// <summary>Whether a note in a row says its words in brief (LiveNote.Words) because the notes line it shares is short of room for the whole (NotesShare, C-16); it also does when its own width is.</summary>
		public bool Brief
		{
			get => briefed;
			set
			{
				if (stacked || briefed == value)
				{
					return;
				}
				briefed = value;
				fittedWidth = -1f;
				Refresh();
			}
		}

		/// <summary>The width the card wants in a row, with its label or without it, its words whole or in brief: its padding, the checkbox, the label and the words (in brief too when the whole would be wider than Most), in canvas units (Most caps what it asks for).</summary>
		public float Wanted(bool labelled, bool inBrief = false)
		{
			if (stacked || words == null || box == null)
			{
				return 0f;
			}
			HorizontalLayoutGroup row = words.transform.parent.GetComponent<HorizontalLayoutGroup>();
			HorizontalLayoutGroup toggle = box.transform.parent.GetComponent<HorizontalLayoutGroup>();
			VerticalLayoutGroup card = GetComponent<VerticalLayoutGroup>();
			float named = labelled && label != null ? (toggle != null ? toggle.spacing : 0f) + label.preferredWidth : 0f;
			float around = (card != null ? card.padding.horizontal : 0f) + CheckSize + named + (row != null ? row.spacing : 0f) + 4f;
			float wanted = around + words.GetPreferredValues(whole).x;
			if ((inBrief || wanted > widest) && briefWords != null && briefWords != whole)
			{
				wanted = around + words.GetPreferredValues(briefWords).x;
			}
			return wanted;
		}

		/// <summary>In a row, asks for the width its words take (with its label or not, whole or in brief, at most Most; at least half of RowWidth unless its words need less), so the row's other pieces (what is saved, the game's answer) get the room it doesn't need (C4-02, C-16).</summary>
		private void FitCard()
		{
			if (stacked || cardSize == null || words == null || box == null)
			{
				return;
			}
			float width = Mathf.Min(Mathf.Ceil(Wanted(Labelled, briefed)), widest);
			float least = Mathf.Min(RowWidth / 2f, width);
			if (!Mathf.Approximately(cardSize.preferredWidth, width) || !Mathf.Approximately(cardSize.minWidth, least))
			{
				cardSize.preferredWidth = width;
				cardSize.minWidth = least;
			}
		}

		/// <summary>Fits the words again when their width changed (laid out the first time, or the window resized).</summary>
		private void LateUpdate()
		{
			if (words != null && gameObject.activeSelf && Mathf.Abs(Room() - fittedWidth) > 1f)
			{
				Refresh();
			}
		}

		/// <summary>The width the words have: their own once laid out; before, in a row, what the card leaves them; 0 when not known.</summary>
		private float Room()
		{
			float wide = words == null ? 0f : words.rectTransform.rect.width;
			if (wide > 1f || stacked || words == null)
			{
				return wide;
			}
			TextMeshProUGUI named = box == null ? null : box.transform.parent.GetComponentInChildren<TextMeshProUGUI>();
			return widest - 28f - CheckSize - 6f - 8f - (named == null ? 0f : named.preferredWidth);
		}

		/// <summary>The most letters each name in the words keeps (then "…") for the note to read whole in its width: in a row all of it on one line (at WordsLeast at the least, so its words shrink a little before a name is cut: A8-04), stacked within its lines with no name broken across them; 0 when it fits with whole names (or the width isn't known yet).</summary>
		private int Shortened(float width, Func<int, string> wordsWith)
		{
			if (width <= 1f || words == null || Fits(wordsWith(0), width, true))
			{
				return 0;
			}
			int low = ShortestName;
			int high = Mathf.Max(ShortestName, wordsWith(0).Length);
			int best = ShortestName;
			while (low <= high)
			{
				int middle = (low + high) / 2;
				if (Fits(wordsWith(middle), width, true))
				{
					best = middle;
					low = middle + 1;
				}
				else
				{
					high = middle - 1;
				}
			}
			return best;
		}

		/// <summary>Whether words read whole in a width: in a row on one line (at their least size, WordsLeast, when they may shrink to it); stacked within StackedLines lines with no word wider than a line.</summary>
		private bool Fits(string text, float width, bool shrinking = false)
		{
			if (!stacked)
			{
				return words.GetPreferredValues(text).x * (shrinking && words.enableAutoSizing ? WordsLeast / TextSize : 1f) <= width;
			}
			if (text.Split(' ').Any(word => word.Length > 0 && words.GetPreferredValues(word).x > width))
			{
				return false;
			}
			TextLines cap = words.GetComponent<TextLines>();
			return cap == null || words.GetPreferredValues(text, width, 0f).y <= cap.Most;
		}

		/// <summary>A name kept to at most a number of letters, ending in "…" when it had more (0: whole).</summary>
		public static string Short(string name, int most)
		{
			if (most <= 0 || string.IsNullOrEmpty(name) || name.Length <= most)
			{
				return name;
			}
			return name.Substring(0, Mathf.Max(1, most - 1)).TrimEnd() + "…";
		}

		private void OnDestroy()
		{
			if (live != null)
			{
				live.Updated -= Refresh;
			}
		}

		/// <summary>A mod's status as a note built after before (the mod's last answer when the note was made, on another screen, or null) shows it: that answer itself (or a pause still carrying it) is another screen's news, so the note says it is ready (or paused) instead of repeating it.</summary>
		public static LiveStatus Since(LiveStatus status, LiveStatus before)
		{
			if (status == null || before == null)
			{
				return status;
			}
			if (ReferenceEquals(status, before))
			{
				return new LiveStatus { State = LiveState.Ready };
			}
			if (status.State == LiveState.Paused && status.Refresh != null && ReferenceEquals(status.Refresh, before.Refresh))
			{
				return new LiveStatus { State = LiveState.Paused, Waiting = status.Waiting };
			}
			return status;
		}

		/// <summary>A mod's live changes in words (the language in use) and the theme colour to show them in: paused, sending, what the game refreshed (after a save, a reload or its F5 said so; what the screen edits, thing, named when the game shows nothing of it, or where the game shows another part of it instead, elsewhere), what shows next time and why, the game's problems with the mod (its folder's name; the game lists every problem developer mode shows, its own and other mods' left out here), a change it couldn't take; "" for no game. Names longer than shortNames letters are shortened with "…" (0: whole), so the rest of the note has room; in brief (a note short of room for all of it, C-16), only the first thing refreshed is said with how many more ("· and 2 more") and one name with how many others ("Ana and 6 others", the screen's own thing first), the game's problems only counted ("1 problem found", their words on hover), and a note that is only ready says nothing (its label and checkbox say it).</summary>
		public static (string text, string color) Words(LiveStatus status, Func<string, string> nameOf, Func<string, LiveRosterNews> rosterOf, string modName, string thing = null, string elsewhere = null, int shortNames = 0, bool brief = false)
		{
			if (shortNames > 0)
			{
				Func<string, string> named = nameOf;
				nameOf = id => Short(named?.Invoke(id) ?? id, shortNames);
				string shortThing = Short(thing, shortNames);
				if (!string.IsNullOrEmpty(elsewhere) && !string.IsNullOrEmpty(thing))
				{
					elsewhere = elsewhere.Replace(thing, shortThing);
				}
				thing = shortThing;
			}
			switch (status.State)
			{
				case LiveState.NoGame:
					return ("", "muted");
				case LiveState.OtherFolder:
					return (StudioText.Get("live.other_folder"), "error");
				case LiveState.OlderGame:
					return (status.Why ?? "", "error");
				case LiveState.Paused:
					return (status.Waiting ? StudioText.Get("live.paused_waiting") : StudioText.Get("live.paused"), "muted");
				case LiveState.Ready:
					return (brief ? "" : StudioText.Get("live.ready"), "muted");
				case LiveState.Sending:
					return (status.AfterSave ? StudioText.Get("live.saving") : StudioText.Get("live.sending"), "muted");
				case LiveState.Failed:
					return (StudioText.Get("live.failed", ("why", status.Why ?? StudioText.Get("link.why.unsaid"))), "error");
			}
			GameRefresh refresh = status.Refresh ?? GameRefresh.From(null);
			string what = Said(refresh, nameOf, rosterOf, brief, thing);
			if (status.AfterSave)
			{
				what = what == null ? StudioText.Get("live.after_save_plain") : StudioText.Get("live.after_save", ("what", what));
			}
			else if (refresh.Cause == GameRefresh.Reload || refresh.Cause == GameRefresh.Kit)
			{
				what = what == null ? StudioText.Get("live.after_reload_plain") : StudioText.Get("live.after_reload", ("what", what));
			}
			else if (refresh.Cause == GameRefresh.F5)
			{
				what = what == null ? StudioText.Get("live.after_f5_plain") : StudioText.Get("live.after_f5", ("what", what));
			}
			else
			{
				what = what ?? elsewhere ?? (string.IsNullOrWhiteSpace(thing) ? StudioText.Get("live.refreshed.nothing") : StudioText.Get("live.refreshed.nothing_of", ("thing", thing)));
			}
			List<GameProblem> problems = refresh.Problems.Where(p => p.Mod != null && p.Mod == modName).OrderBy(p => p.Warning ? 1 : 0).ToList();
			if (problems.Count == 0)
			{
				return (what, "text");
			}
			string first = problems[0].Source == null ? problems[0].Text : StudioText.Get("live.problem_in", ("problem", problems[0].Text), ("source", problems[0].Source));
			string found = brief ? StudioText.Plural("live.problems_brief", problems.Count) : StudioText.Plural("live.problems", problems.Count, ("problem", first));
			return (StudioText.Get("live.and", ("first", what), ("then", found)), problems.Any(p => !p.Warning) ? "error" : "text");
		}

		/// <summary>What a refresh did, in words: the fight's units, the roster's heroes (added, updated, taken off), the party, the screens redrawn and what shows next time with why, joined (in brief, the first of them with how many more, and one name of each list, first's when it is among them, with how many others); null when it did none of these.</summary>
		public static string Said(GameRefresh refresh, Func<string, string> nameOf, Func<string, LiveRosterNews> rosterOf, bool brief = false, string first = null)
		{
			Func<IEnumerable<string>, string> names = ids => brief ? BriefNames(ids, nameOf, first) : Names(ids, nameOf);
			List<string> said = new List<string>();
			List<IGrouping<LiveRosterNews, string>> roster = refresh.Roster.GroupBy(id => rosterOf?.Invoke(id) ?? LiveRosterNews.Updated).OrderBy(g => g.Key).ToList();
			string fought = refresh.Fight.Count > 0 ? names(refresh.Fight) : null;
			IGrouping<LiveRosterNews, string> same = roster.FirstOrDefault(g => g.Key == LiveRosterNews.Updated && names(g) == fought);
			if (same != null)
			{
				said.Add(StudioText.Get("live.refreshed.fight_roster", ("names", fought)));
				roster.Remove(same);
			}
			else if (fought != null)
			{
				said.Add(StudioText.Get("live.refreshed.fight", ("names", fought)));
			}
			foreach (IGrouping<LiveRosterNews, string> news in roster)
			{
				string named = names(news);
				said.Add(news.Key == LiveRosterNews.Added ? StudioText.Get("live.refreshed.roster_added", ("names", named)) : news.Key == LiveRosterNews.Removed ? StudioText.Get("live.refreshed.roster_removed", ("names", named)) : StudioText.Get("live.refreshed.roster", ("names", named)));
			}
			if (refresh.Party.Count > 0)
			{
				said.Add(StudioText.Get("live.refreshed.party", ("names", names(refresh.Party))));
			}
			if (refresh.Screens.Count > 0)
			{
				said.Add(StudioText.Plural("live.refreshed.screens", refresh.Screens.Count));
			}
			if (refresh.AtRest.Count > 0)
			{
				said.Add(StudioText.Get("live.refreshed.at_rest"));
			}
			foreach (GameNextTime later in refresh.NextTime)
			{
				string why = Why(later);
				string thing = later.What ?? StudioText.Get("live.next_time_something");
				said.Add(why == null ? StudioText.Get("live.next_time_plain", ("what", thing)) : StudioText.Get("live.next_time", ("what", thing), ("why", why)));
			}
			if (said.Count == 0)
			{
				return null;
			}
			if (brief && said.Count > 1)
			{
				return StudioText.Plural("live.more_news", said.Count - 1, ("first", said[0]));
			}
			string joined = said[0];
			for (int i = 1; i < said.Count; i++)
			{
				joined = StudioText.Get("live.and", ("first", joined), ("then", said[i]));
			}
			return joined;
		}

		/// <summary>Why something shows only next time, in words, from the game's code (docs/link.md); null for a code the program doesn't know (its words then say only that it shows next time).</summary>
		public static string Why(GameNextTime later)
		{
			switch (later.Why)
			{
				case "fightStarted":
					return StudioText.Get("live.why.fight_started");
				case "runStarted":
					return StudioText.Get("live.why.run_started");
				case "unitGone":
					return StudioText.Get("live.why.unit_gone");
				case "heroInRun":
					return StudioText.Get("live.why.hero_in_run");
				case null:
					return null;
				default:
					Debug.Log("STUDIO_LIVE the game said something shows next time for a reason the program has no words for: " + later.Why);
					return null;
			}
		}

		/// <summary>Ids as names (nameOf's, else the ids), each once, as a list in the language in use.</summary>
		private static string Names(IEnumerable<string> ids, Func<string, string> nameOf)
		{
			return StudioText.List(ids.Select(id => nameOf?.Invoke(id) ?? id).Where(n => !string.IsNullOrEmpty(n)).Distinct());
		}

		/// <summary>Names in brief: one of them (first, the screen's own, when it is among them), then how many others ("Ana and 6 others").</summary>
		private static string BriefNames(IEnumerable<string> ids, Func<string, string> nameOf, string first)
		{
			List<string> all = ids.Select(id => nameOf?.Invoke(id) ?? id).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
			if (all.Count == 0)
			{
				return "";
			}
			string lead = !string.IsNullOrEmpty(first) && all.Contains(first) ? first : all[0];
			return all.Count == 1 ? lead : StudioText.Plural("live.names_more", all.Count - 1, ("name", lead));
		}

		/// <summary>A unit's name as the content has it (the game's or a mod's text), or null when it doesn't know the unit.</summary>
		public static string NameIn(StudioContent content, string unitId)
		{
			CatalogueUnit unit = content?.Catalogue?.Unit(unitId);
			return unit == null ? null : content.Catalogue.Text(unit.nameKey) ?? unit.id;
		}
	}
}
