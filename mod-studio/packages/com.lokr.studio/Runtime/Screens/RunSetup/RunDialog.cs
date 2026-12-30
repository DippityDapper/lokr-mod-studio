using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Setting up the test profile's run (run, unlock, snapshot, cinematic, screenshot): its gold, gems, food and fame; the items it carries (taken away, or added from a searchable list); its party heroes' levels and XP; the party itself and recruits; unlocks of heroes, adventures and achievements; snapshots of the run taken and restored; the cutscene playing skipped, or one played; a screenshot of the game. Values come from the game's context as it changes; off on the player's own profile (TestControlsDialog), and the run's controls off while no run goes on.</summary>
	public sealed class RunDialog : TestControlsDialog
	{
		/// <summary>The section of the gold, gems, food and fame.</summary>
		public const string AmountsSection = "amounts";

		/// <summary>The items' section.</summary>
		public const string ItemsSection = "items";

		/// <summary>The party heroes' levels and XP.</summary>
		public const string HeroesSection = "heroes";

		/// <summary>The party and recruits.</summary>
		public const string PartySection = "party";

		/// <summary>The unlocks' section.</summary>
		public const string UnlocksSection = "unlocks";

		/// <summary>The snapshots' section.</summary>
		public const string SnapshotsSection = "snapshots";

		/// <summary>The cutscenes' section.</summary>
		public const string CutscenesSection = "cutscenes";

		/// <summary>The screenshot's section.</summary>
		public const string ScreenshotSection = "screenshot";

		/// <summary>The smallest side of a screenshot the game takes, in pixels.</summary>
		public const int SmallestSide = 64;

		/// <summary>The largest side of a screenshot the game takes, in pixels.</summary>
		public const int LargestSide = 4096;

		/// <summary>The start of an unlock kind's button's object name (then the kind).</summary>
		public const string KindPrefix = "Kind ";

		/// <summary>The width of an amount's field, in canvas units (the largest amount fits).</summary>
		public const float AmountWidth = 200f;

		/// <summary>The width of a hero's XP field, in canvas units.</summary>
		public const float XpWidth = 150f;

		/// <summary>The most heroes a party has (the game's HeroRosterConfig.PartySlots).</summary>
		public const int PartySize = 3;

		private readonly Dictionary<string, string> typedAmounts = new Dictionary<string, string>();

		private readonly Dictionary<string, TextMeshProUGUI> amountsNow = new Dictionary<string, TextMeshProUGUI>();

		private readonly Dictionary<string, string> typedXp = new Dictionary<string, string>();

		private readonly List<string> party = new List<string>();

		private string unlockKind = UnlockKinds.Hero;

		private string snapshotName = "";

		private string cutscene = "";

		private string width = "1600";

		private string height = "900";

		private string shown;

		private RectTransform carried;

		private LayoutElement carriedSize;

		/// <summary>The most kinds of items the carried list shows before it scrolls (it is as tall as they are, under the items to add, which take the rest).</summary>
		public const int CarriedRows = 2;

		/// <summary>The carried list's height while it holds only its note (nothing carried), in canvas units.</summary>
		public const float NoteHeight = 34f;

		private RectTransform heroes;

		private TextMeshProUGUI noRun;

		private TextMeshProUGUI partyLine;

		private TextMeshProUGUI playing;

		private RawImage preview;

		private RectTransform snapshots;

		private TextMeshProUGUI snapshotNote;

		private SearchList unlocks;

		private SearchList partyList;

		private IReadOnlyList<RunSnapshot> kept;

		private bool partyChosen;

		/// <summary>The dialog showing a section first (null: the amounts), the pickers' choices given (null: read from the program's mods folder when first needed).</summary>
		public RunDialog(string section = null, RunChoices choices = null) : base(section, choices)
		{
		}

		/// <summary>Opens the dialog over the program's page.</summary>
		public static void Open(StudioApp app)
		{
			app.ShowDialog(new RunDialog());
		}

		/// <summary>Opens the dialog over the program's page at a section.</summary>
		public static void Open(StudioApp app, string section)
		{
			app.ShowDialog(new RunDialog(section));
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("run.title");

		/// <summary>What the dialog does.</summary>
		protected override string Intro => StudioText.Get("run.intro");

		/// <summary>The heroes picked for the party, in order.</summary>
		public IReadOnlyList<string> Party => party;

		/// <summary>The snapshots the game listed last.</summary>
		public IReadOnlyList<RunSnapshot> Kept => kept ?? new RunSnapshot[0];

		/// <summary>The sections, in order.</summary>
		protected override IReadOnlyList<(string id, string title)> Sections => new[]
		{
			(AmountsSection, StudioText.Get("run.section.amounts")),
			(ItemsSection, StudioText.Get("run.section.items")),
			(HeroesSection, StudioText.Get("run.section.heroes")),
			(PartySection, StudioText.Get("run.section.party")),
			(UnlocksSection, StudioText.Get("run.section.unlocks")),
			(SnapshotsSection, StudioText.Get("run.section.snapshots")),
			(CutscenesSection, StudioText.Get("run.section.cutscenes")),
			(ScreenshotSection, StudioText.Get("run.section.screenshot"))
		};

		/// <summary>Whether a run goes on, as far as the game told (true while its context doesn't say).</summary>
		private bool InRun => !Facts.NoRun;

		/// <summary>Why a control of the run is off while no run goes on.</summary>
		private static string NoRunWhy()
		{
			return StudioText.Get("testing.why.not_in_run");
		}

		private TextMeshProUGUI sizeNote;

		/// <summary>Lays a section out.</summary>
		protected override void BuildSection(string id, RectTransform column)
		{
			shown = null;
			carried = null;
			carriedSize = null;
			heroes = null;
			partyLine = null;
			playing = null;
			snapshots = null;
			unlocks = null;
			partyList = null;
			amountsNow.Clear();
			noRun = null;
			switch (id)
			{
				case ItemsSection:
					Items(column);
					break;
				case HeroesSection:
					Heroes(column);
					break;
				case PartySection:
					PartyAndRecruits(column);
					break;
				case UnlocksSection:
					Unlocks(column);
					break;
				case SnapshotsSection:
					Snapshots(column);
					break;
				case CutscenesSection:
					Cutscenes(column);
					break;
				case ScreenshotSection:
					Screenshot(column);
					break;
				default:
					Amounts(column);
					break;
			}
			Follow();
		}

		/// <summary>Lays the section's values out again as the game's context tells them: the amounts, the items carried, the party's heroes, the party, the unlocks' states, the cutscene playing.</summary>
		protected override void Follow()
		{
			RunSetupContext facts = Facts;
			if (noRun != null)
			{
				noRun.gameObject.SetActive(facts.NoRun);
			}
			foreach (KeyValuePair<string, TextMeshProUGUI> now in amountsNow)
			{
				now.Value.text = facts.Run == null ? (facts.NoRun ? StudioText.Get("run.no_run_amount") : StudioText.Get("run.not_told")) : StudioText.Get("run.now", ("value", facts.Run.Amount(now.Key)));
			}
			if (carried != null)
			{
				FillCarried(facts);
			}
			if (heroes != null)
			{
				FillHeroes(facts);
			}
			if (partyLine != null)
			{
				if (!partyChosen)
				{
					List<string> now = (facts.Run?.Party ?? new RunPartyHero[0]).Select(h => h.Hero).Take(PartySize).ToList();
					if (!now.SequenceEqual(party))
					{
						party.Clear();
						party.AddRange(now);
						partyList?.Fill();
					}
				}
				ShowParty();
			}
			if (unlocks != null && unlockKind == UnlockKinds.Hero)
			{
				string roster = string.Join(",", facts.Roster.Select(h => h.Hero + (h.Unlocked ? "+" : "-")));
				if (roster != shown)
				{
					shown = roster;
					unlocks.Fill();
				}
			}
			if (playing != null)
			{
				playing.text = !facts.Told ? StudioText.Get("run.skip_heading") : facts.Cutscene == null ? StudioText.Get("run.nothing_playing") : StudioText.Get("run.playing", ("name", facts.Cutscene));
			}
			Refresh();
		}

		/// <summary>The gold, gems, food and fame, each its value now and a field with Set.</summary>
		private void Amounts(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("run.amounts_text", ("set", StudioText.Get("run.set"))));
			noRun = Ui.Text(column, StudioText.Get("run.no_run", ("goto", StudioText.Get("goto.title"))), RunSetupUi.NoteSize, false, "error");
			foreach (string change in RunChanges.Amounts)
			{
				VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(16, 12, 6, 8), 2f);
				HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
				VerticalLayoutGroup words = Ui.Column(row.transform, 0f);
				Ui.Size(words, flexibleWidth: 1f);
				Ui.Text(words.transform, AmountName(change), RunSetupUi.RowSize, true);
				amountsNow[change] = Ui.Text(words.transform, "", RunSetupUi.NoteSize - 1f, false, "muted");
				string what = change;
				typedAmounts.TryGetValue(change, out string typed);
				ControlField(RunSetupUi.NumberField(row.transform, StudioText.Get("run.amount_hint"), typed ?? "", AmountWidth, text => typedAmounts[what] = text), () => InRun);
				Control(RunSetupUi.Small(row.transform, StudioText.Get("run.set"), () => SetAmount(what), ButtonKind.Primary, 100f), () => InRun, NoRunWhy);
			}
		}

		/// <summary>Sets one of the run's amounts (RunChanges.SetGold, SetGems, SetFood, SetFame) to the value typed for it.</summary>
		public void SetAmount(string change)
		{
			typedAmounts.TryGetValue(change, out string typed);
			string problem = RunSetupUi.NumberProblem(typed, 0, int.MaxValue, StudioText.Get("run.type_amount", ("what", AmountName(change))));
			int? value = RunSetupUi.Number(typed);
			if (problem != null || value == null)
			{
				Say(StudioText.Sentence(problem ?? StudioText.Get("run.type_amount", ("what", AmountName(change)))), true);
				return;
			}
			Ask(done => Link.SetRunAmount(change, value.Value, done), reply => StudioText.Sentence(StudioText.Get("run.set_done", ("what", AmountName(change)), ("value", value.Value))));
		}

		/// <summary>Types a value for one of the run's amounts, as its field does.</summary>
		public void TypeAmount(string change, string value)
		{
			typedAmounts[change] = value;
		}

		/// <summary>The items carried (each with Remove) and the items to add, searched (each with Add).</summary>
		private void Items(RectTransform column)
		{
			noRun = Ui.Text(column, StudioText.Get("run.no_run", ("goto", StudioText.Get("goto.title"))), RunSetupUi.NoteSize, false, "error");
			Ui.Text(column, StudioText.Get("run.items_carried"), RunSetupUi.RowSize, true);
			ScrollRect list = Ui.List(column, out carried, 6f);
			carriedSize = Ui.Size(list, height: RunSetupUi.Rows(1));
			Ui.Text(column, StudioText.Get("run.items_add"), RunSetupUi.RowSize, true);
			SearchList.Build(column, StudioText.Get("run.search_items"), Choices.Items, RunSetupUi.Rows(2), (row, item) =>
			{
				string id = item.Id;
				Control(RunSetupUi.Small(row.transform, StudioText.Get("run.add"), () => AddItem(id), ButtonKind.Primary, 100f), () => InRun, NoRunWhy);
			}).FillHeight();
		}

		/// <summary>Adds an item to the run.</summary>
		public void AddItem(string item)
		{
			string name = Choices.ItemName(item);
			Ask(done => Link.AddRunItem(item, done), reply => StudioText.Sentence(StudioText.Get("run.item_added", ("item", name))), item);
		}

		/// <summary>Takes an item away from the run.</summary>
		public void RemoveItem(string item)
		{
			string name = Choices.ItemName(item);
			Ask(done => Link.RemoveRunItem(item, done), reply => StudioText.Sentence(StudioText.Get("run.item_removed", ("item", name))), item);
		}

		/// <summary>Lays the items carried out again when they changed: each item once, how many, and Remove.</summary>
		private void FillCarried(RunSetupContext facts)
		{
			IReadOnlyList<string> items = facts.Run?.Items ?? new string[0];
			string now = "items|" + string.Join(",", items);
			if (now == shown)
			{
				return;
			}
			shown = now;
			RunSetupUi.Clear(carried);
			if (items.Count == 0)
			{
				RunSetupUi.Note(carried, StudioText.Get("run.no_items"));
				if (carriedSize != null)
				{
					carriedSize.preferredHeight = NoteHeight;
				}
				return;
			}
			int kinds = items.Distinct().Count();
			if (carriedSize != null)
			{
				carriedSize.preferredHeight = RunSetupUi.Rows(Mathf.Min(kinds, CarriedRows));
			}
			foreach (IGrouping<string, string> item in items.GroupBy(i => i))
			{
				string id = item.Key;
				HorizontalLayoutGroup row = RunSetupUi.CardRow(carried, Choices.ItemName(id), StudioText.Plural("run.carried_count", item.Count()), out VerticalLayoutGroup _);
				Control(RunSetupUi.Small(row.transform, StudioText.Get("run.remove"), () => RemoveItem(id), ButtonKind.Danger, 100f), () => InRun, NoRunWhy);
			}
		}

		/// <summary>The party's heroes, each its level (down and up) and XP to add.</summary>
		private void Heroes(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("run.heroes_text"));
			noRun = Ui.Text(column, StudioText.Get("run.no_run", ("goto", StudioText.Get("goto.title"))), RunSetupUi.NoteSize, false, "error");
			heroes = Ui.Node("Heroes", column);
			VerticalLayoutGroup rows = heroes.gameObject.AddComponent<VerticalLayoutGroup>();
			rows.spacing = 8f;
			rows.childControlWidth = true;
			rows.childControlHeight = true;
			rows.childForceExpandWidth = true;
			rows.childForceExpandHeight = false;
		}

		/// <summary>Lays the party's heroes out again when they changed.</summary>
		private void FillHeroes(RunSetupContext facts)
		{
			IReadOnlyList<RunPartyHero> members = facts.Run?.Party ?? new RunPartyHero[0];
			string now = "heroes|" + string.Join(",", members.Select(h => h.Hero + ":" + h.Level + ":" + h.Xp));
			if (now == shown)
			{
				return;
			}
			shown = now;
			RunSetupUi.Clear(heroes);
			foreach (RunPartyHero member in members)
			{
				string hero = member.Hero;
				int level = member.Level;
				int most = Choices.LevelsOf(hero);
				string detail = StudioText.Get("run.hero_now", ("level", level), ("xp", member.Xp));
				HorizontalLayoutGroup row = RunSetupUi.CardRow(heroes, Choices.HeroName(hero), detail, out VerticalLayoutGroup _);
				string heroName = Choices.HeroName(hero);
				Control(RunSetupUi.Small(row.transform, StudioText.Get("run.level_down"), () => SetLevel(hero, level - 1), ButtonKind.Plain, 44f), () => InRun && level > 1, () => !InRun ? NoRunWhy() : StudioText.Get("run.why.first_level", ("hero", heroName)));
				Control(RunSetupUi.Small(row.transform, StudioText.Get("run.level_up"), () => SetLevel(hero, level + 1), ButtonKind.Plain, 44f), () => InRun && level < most, () => !InRun ? NoRunWhy() : StudioText.Get("run.why.last_level", ("hero", heroName), ("level", most)));
				typedXp.TryGetValue(hero, out string typed);
				ControlField(RunSetupUi.NumberField(row.transform, StudioText.Get("run.xp_hint"), typed ?? "", XpWidth, text => typedXp[hero] = text), () => InRun);
				Control(RunSetupUi.Small(row.transform, StudioText.Get("run.add_xp"), () => AddXp(hero), ButtonKind.Primary, 110f), () => InRun, NoRunWhy);
			}
		}

		/// <summary>Sets a party hero's level in the run.</summary>
		public void SetLevel(string hero, int level)
		{
			string name = Choices.HeroName(hero);
			Ask(done => Link.SetHeroLevel(hero, level, done), reply => StudioText.Sentence(StudioText.Get("run.level_set", ("hero", name), ("level", level))), hero);
		}

		/// <summary>Types XP to give a party hero, as its field does.</summary>
		public void TypeXp(string hero, string xp)
		{
			typedXp[hero] = xp;
		}

		/// <summary>Gives a party hero the XP typed for it.</summary>
		public void AddXp(string hero)
		{
			typedXp.TryGetValue(hero, out string typed);
			int? xp = RunSetupUi.Number(typed);
			string name = Choices.HeroName(hero);
			string problem = RunSetupUi.NumberProblem(typed, 1, int.MaxValue, StudioText.Get("run.type_xp", ("hero", name)));
			if (problem != null || xp == null)
			{
				Say(StudioText.Sentence(problem ?? StudioText.Get("run.type_xp", ("hero", name))), true);
				return;
			}
			Ask(done => Link.AddHeroXp(hero, xp.Value, done), reply => StudioText.Sentence(StudioText.Get("run.xp_added", ("hero", name), ("xp", xp.Value))), hero);
		}

		/// <summary>The party being picked with Set the party, and the roster searched, each hero to put in or take out of it, or recruit.</summary>
		private void PartyAndRecruits(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("run.party_text", ("set", StudioText.Get("run.set_party")), ("recruit", StudioText.Get("run.recruit")), ("most", PartySize)));
			noRun = Ui.Text(column, StudioText.Get("run.no_run", ("goto", StudioText.Get("goto.title"))), RunSetupUi.NoteSize, false, "error");
			HorizontalLayoutGroup head = Ui.Row(column, 10f);
			partyLine = Ui.Text(head.transform, "", RunSetupUi.RowSize, true);
			Ui.Size(partyLine, flexibleWidth: 1f);
			Control(Ui.Button(head.transform, StudioText.Get("run.set_party"), SetParty, ButtonKind.Go), () => InRun && party.Count > 0 && !party.SequenceEqual((Facts.Run?.Party ?? new RunPartyHero[0]).Select(h => h.Hero)), () => !InRun ? NoRunWhy() : party.Count == 0 ? StudioText.Get("run.why.party_empty") : StudioText.Get("run.why.party_same"));
			partyList = SearchList.Build(column, StudioText.Get("run.search_heroes"), Choices.Heroes, RunSetupUi.Rows(3), (row, item) =>
			{
				string id = item.Id;
				string name = item.Name;
				Control(RunSetupUi.Small(row.transform, party.Contains(id) ? StudioText.Get("run.take_out") : StudioText.Get("run.put_in"), () => TogglePartyMember(id), party.Contains(id) ? ButtonKind.Primary : ButtonKind.Plain, 120f), () => InRun && (party.Contains(id) || party.Count < PartySize), () => !InRun ? NoRunWhy() : StudioText.Get("run.why.party_picked_full", ("most", PartySize)));
				Control(RunSetupUi.Small(row.transform, StudioText.Get("run.recruit"), () => Recruit(id), ButtonKind.Plain, 110f), () => InRun && !(Facts.Run?.Party ?? new RunPartyHero[0]).Any(h => h.Hero == id), () => !InRun ? NoRunWhy() : StudioText.Get("run.why.in_party", ("hero", name)));
			}).FillHeight();
		}

		/// <summary>Puts a hero in the party being picked, or takes it out.</summary>
		public void TogglePartyMember(string hero)
		{
			partyChosen = true;
			if (!party.Remove(hero) && party.Count < PartySize)
			{
				party.Add(hero);
			}
			ShowParty();
			partyList?.Fill();
			Refresh();
		}

		/// <summary>Makes the party picked the run's party.</summary>
		public void SetParty()
		{
			List<string> picked = party.ToList();
			string names = StudioText.List(picked.Select(Choices.HeroName));
			Ask(done => Link.SetRunParty(picked, done), reply =>
			{
				partyChosen = false;
				return StudioText.Sentence(StudioText.Get("run.party_set", ("party", names)));
			});
		}

		/// <summary>Adds a hero to the run, as the map's recruit does.</summary>
		public void Recruit(string hero)
		{
			string name = Choices.HeroName(hero);
			Ask(done => Link.RecruitHero(hero, done), reply => StudioText.Sentence(StudioText.Get("run.recruited", ("hero", name))), hero);
		}

		/// <summary>Says the party being picked.</summary>
		private void ShowParty()
		{
			if (partyLine != null)
			{
				bool same = party.SequenceEqual((Facts.Run?.Party ?? new RunPartyHero[0]).Select(h => h.Hero));
				partyLine.text = party.Count == 0 ? StudioText.Get("run.party_none") : same ? StudioText.Get("run.party_now", ("party", StudioText.List(party.Select(Choices.HeroName)))) : StudioText.Get("run.party_picked", ("party", StudioText.List(party.Select(Choices.HeroName))));
			}
		}

		/// <summary>Heroes, adventures or achievements, searched, each with Unlock and Lock (a hero's state as the profile's roster tells).</summary>
		private void Unlocks(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("run.unlocks_text"));
			HorizontalLayoutGroup kinds = Ui.Row(column, 8f);
			foreach ((string kind, string label) in new[] { (UnlockKinds.Hero, StudioText.Get("run.unlock_kind.hero")), (UnlockKinds.Adventure, StudioText.Get("run.unlock_kind.adventure")), (UnlockKinds.Achievement, StudioText.Get("run.unlock_kind.achievement")) })
			{
				string picked = kind;
				ThemedButton tab = RunSetupUi.Small(kinds.transform, label, () => PickUnlockKind(picked), ButtonKind.Plain, 120f);
				tab.gameObject.name = KindPrefix + kind;
				RunSetupUi.Picked(tab, kind == unlockKind);
			}
			List<PickerItem> items = unlockKind == UnlockKinds.Adventure ? Choices.Adventures : unlockKind == UnlockKinds.Achievement ? Choices.Achievements : Choices.Heroes;
			unlocks = SearchList.Build(column, StudioText.Get("run.search"), items, RunSetupUi.Rows(4), (row, item) =>
			{
				string id = item.Id;
				RosterHero known = unlockKind == UnlockKinds.Hero ? Facts.Roster.FirstOrDefault(h => h.Hero == id) : null;
				if (known != null)
				{
					TextMeshProUGUI tag = Ui.Text(row.transform, known.Unlocked ? StudioText.Get("run.unlocked_tag") : StudioText.Get("run.locked_tag"), RunSetupUi.NoteSize - 1f, false, known.Unlocked ? "ok" : "muted", TextAlignmentOptions.MidlineRight);
					tag.enableWordWrapping = false;
					Ui.Size(tag).minWidth = tag.preferredWidth;
				}
				if (known == null || !known.Unlocked)
				{
					Control(RunSetupUi.Small(row.transform, StudioText.Get("run.unlock"), () => Unlock(id, true), ButtonKind.Primary, 100f));
				}
				if (known == null || known.Unlocked)
				{
					Control(RunSetupUi.Small(row.transform, StudioText.Get("run.lock"), () => Unlock(id, false), ButtonKind.Plain, 100f));
				}
			}).FillHeight();
		}

		/// <summary>Shows heroes, adventures or achievements to unlock (UnlockKinds).</summary>
		public void PickUnlockKind(string kind)
		{
			unlockKind = kind;
			ShowSection(UnlocksSection);
		}

		/// <summary>Unlocks (on) or locks one of the kind shown on the test profile.</summary>
		public void Unlock(string id, bool on)
		{
			string kind = unlockKind;
			Ask(done => Link.Unlock(kind, id, on, done), reply => StudioText.Sentence(on ? StudioText.Get("run.unlocked", ("id", id)) : StudioText.Get("run.locked", ("id", id))), id);
		}

		/// <summary>A name with Take (Return in the name presses it; greyed with why for a name it can't have, said under the field as it is typed; a kept snapshot's name said there too, Take then asking before it replaces it), and the snapshots the game keeps, each with Restore (asked of the game when shown).</summary>
		private void Snapshots(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("run.snapshots_text"));
			noRun = Ui.Text(column, StudioText.Get("run.no_run", ("goto", StudioText.Get("goto.title"))), RunSetupUi.NoteSize, false, "error");
			HorizontalLayoutGroup take = Ui.Row(column, 10f);
			TMP_InputField field = RunSetupUi.Field(take.transform, StudioText.Get("run.snapshot_hint"), snapshotName, -1f, text =>
			{
				snapshotName = text;
				ShowSnapshotNote();
				Refresh();
			});
			field.name = "Snapshot name";
			field.onSubmit.AddListener(text =>
			{
				if (CanTake)
				{
					TakeSnapshot();
				}
			});
			Control(Ui.Button(take.transform, StudioText.Get("run.take"), TakeSnapshot, ButtonKind.Go), () => CanTake, TakeWhy);
			snapshotNote = Ui.Text(column, "", RunSetupUi.NoteSize, false, "error");
			snapshotNote.name = "Snapshot name note";
			ShowSnapshotNote();
			Ui.Text(column, StudioText.Get("run.snapshots_kept"), RunSetupUi.RowSize, true);
			ScrollRect list = Ui.List(column, out snapshots, 6f);
			LayoutElement listSize = Ui.Size(list, height: RunSetupUi.Rows(1), flexibleHeight: 1f);
			listSize.minHeight = RunSetupUi.Rows(1);
			FillSnapshots();
			ListSnapshots();
		}

		/// <summary>Types a snapshot's name, as its field does.</summary>
		public void TypeSnapshot(string name)
		{
			snapshotName = name ?? "";
			ShowSnapshotNote();
			Refresh();
		}

		/// <summary>Whether Take works for the name typed (a run going on, a name it can have).</summary>
		private bool CanTake => InRun && snapshotName.Trim().Length > 0 && RunSetupUi.SnapshotNameProblem(snapshotName) == null;

		/// <summary>Why Take is off for the name typed (no run, no name), in words; nothing for a name it can't have, which the line under the name says already.</summary>
		private string TakeWhy()
		{
			if (!InRun)
			{
				return NoRunWhy();
			}
			return snapshotName.Trim().Length == 0 ? StudioText.Get("run.why.name_snapshot") : null;
		}

		/// <summary>What the line under the name says: why a name typed can't be one (too long, a letter it can't have), in the error colour, or that a snapshot of that name is kept (Take replaces it, asked first); nothing otherwise.</summary>
		public string SnapshotNote => snapshotNote != null && snapshotNote.gameObject.activeSelf ? snapshotNote.text : "";

		private void ShowSnapshotNote()
		{
			if (snapshotNote == null)
			{
				return;
			}
			string name = snapshotName.Trim();
			string problem = name.Length == 0 ? null : RunSetupUi.SnapshotNameProblem(name);
			RunSnapshot same = problem == null ? KeptNamed(name) : null;
			snapshotNote.text = problem != null ? StudioText.Sentence(problem) : same != null ? StudioText.Get("run.snapshot_exists", ("name", same.Name), ("take", StudioText.Get("run.take"))) : "";
			snapshotNote.color = StudioTheme.Current.ColorOf(problem != null ? "error" : "muted");
			snapshotNote.gameObject.SetActive(snapshotNote.text.Length > 0);
		}

		/// <summary>The kept snapshot a name would replace, its case ignored on every computer (a name differing only in case is one file where files ignore case, so it is never a second snapshot): the one of that exact name first, else one differing only in case; null when none is kept.</summary>
		public RunSnapshot KeptNamed(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}
			return Kept.FirstOrDefault(k => string.Equals(k.Name, name, StringComparison.Ordinal)) ?? Kept.FirstOrDefault(k => string.Equals(k.Name, name, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Keeps the run as it is now under the name typed, asking first (ConfirmDialog) when a kept snapshot has that name, as Restore does; the list asked for again. While the map waits for a click (a comic), the line says the game takes it once that is clicked through.</summary>
		public void TakeSnapshot()
		{
			TakeSnapshot(false);
		}

		/// <summary>Keeps the run as it is now under the name typed, asking first when it would replace a kept snapshot unless confirmed; a name differing only in case from a kept one replaces it under the kept one's name, so the game's file of it is written over on every computer.</summary>
		public void TakeSnapshot(bool confirmed)
		{
			string name = snapshotName.Trim();
			if (name.Length == 0)
			{
				return;
			}
			string problem = RunSetupUi.SnapshotNameProblem(name);
			if (problem != null)
			{
				Say(StudioText.Sentence(StudioText.Get("testing.cant", ("why", problem))), true);
				return;
			}
			RunSnapshot same = KeptNamed(name);
			string taken = same != null ? same.Name : name;
			if (same != null && !confirmed && Usable)
			{
				StudioApp app = App;
				RunChoices given = Choices;
				string when = same.Taken == null ? null : RunSetupUi.When(same.Taken);
				IReadOnlyList<RunSnapshot> known = Kept;
				app.ShowDialog(new ConfirmDialog(StudioText.Get("run.take_confirm.title", ("name", same.Name)), when == null ? StudioText.Get("run.take_confirm.text", ("name", same.Name)) : StudioText.Get("run.take_confirm.text_when", ("name", same.Name), ("when", when)), StudioText.Get("run.take_confirm.go"), () =>
				{
					RunDialog again = new RunDialog(SnapshotsSection, given) { kept = known };
					again.TypeSnapshot(name);
					app.ShowDialog(again);
					again.TakeSnapshot(true);
				}, cancelled: () =>
				{
					RunDialog again = new RunDialog(SnapshotsSection, given) { kept = known };
					again.TypeSnapshot(name);
					app.ShowDialog(again);
				}));
				return;
			}
			Ask(done => Link.TakeSnapshot(taken, reply =>
			{
				done(reply);
				ListSnapshots();
			}), reply => StudioText.Sentence(StudioText.Get("run.snapshot_taken", ("name", taken))), taken, WaitsOnTheMap());
		}

		/// <summary>What the line says while the game is asked for a snapshot on a map waiting for a click (a comic, a book), which the game carries out only once that is clicked through in the game (or after 20 s; the dialog covers Click through beside the Game button, so it isn't pointed to): null when nothing waits.</summary>
		private string WaitsOnTheMap()
		{
			GameContext context = Link?.Context;
			if (context == null || context.Place != GameState.Map || context.Waiting == null)
			{
				return null;
			}
			return StudioText.Get("run.asking_waits", ("waiting", GameClicks.Words(context, context.Waiting)));
		}

		/// <summary>Puts the run back as a snapshot kept it, asking first (ConfirmDialog: the run going on is replaced) unless confirmed.</summary>
		public void RestoreSnapshot(string name, bool confirmed)
		{
			if (!Usable)
			{
				return;
			}
			if (!confirmed)
			{
				StudioApp app = App;
				RunChoices given = Choices;
				app.ShowDialog(new ConfirmDialog(StudioText.Get("run.restore_confirm.title", ("name", name)), StudioText.Get("run.restore_confirm.text", ("name", name)), StudioText.Get("run.restore_confirm.go"), () =>
				{
					RunDialog again = new RunDialog(SnapshotsSection, given);
					app.ShowDialog(again);
					again.RestoreSnapshot(name, true);
				}, cancelled: () => app.ShowDialog(new RunDialog(SnapshotsSection, given))));
				return;
			}
			Ask(done => Link.RestoreSnapshot(name, done), reply => StudioText.Sentence(StudioText.Get("run.restored", ("name", name))), name, WaitsOnTheMap());
		}

		/// <summary>Asks the game for its snapshots, laying them out when it answers.</summary>
		private void ListSnapshots()
		{
			if (Link == null || !Link.Connected || !Facts.Profile.IsTest)
			{
				return;
			}
			Link.ListSnapshots(answer =>
			{
				if (answer.Ok)
				{
					kept = answer.Snapshots;
					FillSnapshots();
					ShowSnapshotNote();
					Refresh();
				}
			});
		}

		/// <summary>Lays the snapshots out, each its name, when it was taken, and Restore.</summary>
		private void FillSnapshots()
		{
			if (snapshots == null)
			{
				return;
			}
			RunSetupUi.Clear(snapshots);
			if (Kept.Count == 0)
			{
				RunSetupUi.Note(snapshots, StudioText.Get("run.no_snapshots"));
				return;
			}
			foreach (RunSnapshot snapshot in Kept)
			{
				string name = snapshot.Name;
				HorizontalLayoutGroup row = RunSetupUi.CardRow(snapshots, name, snapshot.Taken == null ? null : StudioText.Get("run.snapshot_when", ("when", RunSetupUi.When(snapshot.Taken))), out VerticalLayoutGroup _);
				Control(RunSetupUi.Small(row.transform, StudioText.Get("run.restore"), () => RestoreSnapshot(name, false), ButtonKind.Primary, 110f));
			}
		}

		/// <summary>The cutscene playing with Skip it, and a cutscene's id with Play.</summary>
		private void Cutscenes(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(16, 12, 8, 10), 2f);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f);
			Ui.Size(words, flexibleWidth: 1f);
			playing = Ui.Text(words.transform, "", RunSetupUi.RowSize, true);
			RunSetupUi.Note(words.transform, StudioText.Get("run.skip_text"));
			Control(Ui.Button(row.transform, StudioText.Get("run.skip"), Skip, ButtonKind.Primary), () => !Facts.Told || (Facts.Cutscene != null && Facts.CutsceneSkippable), () => Facts.Cutscene == null ? StudioText.Get("run.nothing_playing") : StudioText.Get("run.why.not_skippable"));
			Ui.Text(column, StudioText.Get("run.play_heading"), RunSetupUi.RowSize, true);
			RunSetupUi.Note(column, StudioText.Get("run.play_text"));
			HorizontalLayoutGroup play = Ui.Row(column, 10f);
			RunSetupUi.Field(play.transform, StudioText.Get("run.cutscene_hint"), cutscene, -1f, text =>
			{
				cutscene = text;
				Refresh();
			});
			Control(Ui.Button(play.transform, StudioText.Get("run.play"), () => Play(cutscene.Trim()), ButtonKind.Go), () => cutscene.Trim().Length > 0 && (Link.State.Place == GameState.Map || Facts.Place == GameState.Map), () => cutscene.Trim().Length == 0 ? StudioText.Get("run.why.type_quest") : StudioText.Get("testing.why.not_on_map"));
		}

		/// <summary>Skips the fight cinematic or comic playing.</summary>
		public void Skip()
		{
			Ask(done => Link.SkipCutscene(done), reply => StudioText.Sentence(reply["skipped"].Value == "comic" ? StudioText.Get("run.skipped_comic") : StudioText.Get("run.skipped")));
		}

		/// <summary>Plays a quest's cutscenes on the map's node the party is on, by the quest's id.</summary>
		public void Play(string id)
		{
			if (!string.IsNullOrEmpty(id))
			{
				Ask(done => Link.PlayCutscene(id, done), reply => StudioText.Sentence(StudioText.Get("run.played", ("id", id))), id);
			}
		}

		/// <summary>The picture's width and height with Take it, and a preview of the file the game wrote (its path said on the answer's line).</summary>
		private void Screenshot(RectTransform column)
		{
			RunSetupUi.Note(column, StudioText.Get("run.screenshot_text"));
			HorizontalLayoutGroup size = Ui.Row(column, 10f);
			Ui.Text(size.transform, StudioText.Get("run.width"), RunSetupUi.RowSize, true);
			RunSetupUi.NumberField(size.transform, StudioText.Get("run.width"), width, 130f, text =>
			{
				width = text;
				SizeProblem();
				Refresh();
			});
			Ui.Text(size.transform, StudioText.Get("run.height"), RunSetupUi.RowSize, true);
			RunSetupUi.NumberField(size.transform, StudioText.Get("run.height"), height, 130f, text =>
			{
				height = text;
				SizeProblem();
				Refresh();
			});
			Ui.Space(size.transform);
			Control(Ui.Button(size.transform, StudioText.Get("run.take_screenshot"), TakeScreenshot, ButtonKind.Go), () => Size(width) != null && Size(height) != null);
			sizeNote = Ui.Text(column, "", RunSetupUi.NoteSize, false, "error");
			Ui.Size(sizeNote).minHeight = sizeNote.GetPreferredValues("Ag").y;
			SizeProblem();
			preview = new GameObject("Preview", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			preview.transform.SetParent(column, false);
			preview.raycastTarget = false;
			Ui.Size(preview, 400f, 225f);
			AspectRatioFitter fit = preview.gameObject.AddComponent<AspectRatioFitter>();
			fit.aspectMode = AspectRatioFitter.AspectMode.None;
			preview.gameObject.SetActive(false);
		}

		/// <summary>Why a screenshot can't be taken at the size typed (a side not a whole number from SmallestSide to LargestSide), or null.</summary>
		private string SizeWhy()
		{
			return Size(width) != null && Size(height) != null ? null : StudioText.Get("testing.why.bad_size", ("least", SmallestSide), ("most", LargestSide));
		}

		/// <summary>Says under the size when it can't be taken (its line kept, so it never moves the preview).</summary>
		private void SizeProblem()
		{
			if (sizeNote != null)
			{
				string why = SizeWhy();
				sizeNote.text = why == null ? "" : StudioText.Sentence(why);
			}
		}

		/// <summary>Asks the game for a picture of its screen at the size typed; the file it wrote said and shown.</summary>
		public void TakeScreenshot()
		{
			int? wide = Size(width);
			int? high = Size(height);
			if (wide == null || high == null)
			{
				return;
			}
			Ask(done => Link.Screenshot(wide.Value, high.Value, answer => done(answer.Reply)), reply =>
			{
				string path = GameState.Text(reply["file"]);
				Show(path);
				return path == null ? StudioText.Sentence(StudioText.Get("run.screenshot_taken")) : StudioText.Sentence(StudioText.Get("run.screenshot_saved", ("file", path)));
			});
		}

		/// <summary>Shows the picture the game wrote, when it can be read here.</summary>
		private void Show(string path)
		{
			if (preview == null)
			{
				return;
			}
			if (path == null || !File.Exists(path))
			{
				preview.gameObject.SetActive(false);
				return;
			}
			Texture2D picture = new Texture2D(2, 2, TextureFormat.RGB24, false);
			if (!picture.LoadImage(File.ReadAllBytes(path)))
			{
				UnityEngine.Object.DestroyImmediate(picture);
				preview.gameObject.SetActive(false);
				return;
			}
			if (preview.texture != null)
			{
				Texture before = preview.texture;
				preview.texture = null;
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(before);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(before);
				}
			}
			preview.texture = picture;
			float aspect = picture.height > 0 ? (float)picture.width / picture.height : 16f / 9f;
			Ui.Size(preview, 225f * aspect, 225f);
			preview.gameObject.SetActive(true);
		}

		/// <summary>A picture's side as typed: a whole number from SmallestSide to LargestSide, else null.</summary>
		public static int? Size(string typed)
		{
			int? value = RunSetupUi.Number(typed);
			return value.HasValue && value.Value >= SmallestSide && value.Value <= LargestSide ? value : null;
		}

		/// <summary>An amount's name (Gold, Gems, Food, Fame).</summary>
		public static string AmountName(string change)
		{
			switch (change)
			{
				case RunChanges.SetGems:
					return StudioText.Get("run.gems");
				case RunChanges.SetFood:
					return StudioText.Get("run.food");
				case RunChanges.SetFame:
					return StudioText.Get("run.fame");
				default:
					return StudioText.Get("run.gold");
			}
		}
	}
}
