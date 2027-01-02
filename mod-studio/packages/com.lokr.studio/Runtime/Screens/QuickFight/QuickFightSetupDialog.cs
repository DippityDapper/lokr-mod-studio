using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Changing a quick fight: who the player plays (the character, a game hero or a mod's character), its level and its level picks, its allies (game heroes and mod characters), the enemies (game enemies, mod units, or a game encounter's first room), each ally and enemy of more than one level with the level it fights at typed beside its chip, the seed and whether the AI plays the player's side; Fight applies the changes and starts the fight again, Cancel leaves it as it was. Units are picked from the content's catalogue (CataloguePicker), whose Cancel comes back here with the changes kept.</summary>
	public sealed class QuickFightSetupDialog : StudioPage
	{
		/// <summary>The most allies beside the character.</summary>
		public const int MostAllies = 4;

		/// <summary>The widest a unit's chip gets (a longer name ends in "…"), so two fit a row and none runs past the dialog.</summary>
		public const float ChipMost = 380f;

		private readonly QuickFightSession session;

		private readonly QuickFightNames names;

		private readonly Action fight;

		private string player;

		private int level;

		private readonly Dictionary<int, string> picks;

		private readonly List<QuickFightPick> allies;

		private readonly List<QuickFightPick> enemies;

		private string encounter;

		private string battlefield;

		private int seats;

		private int seed;

		private bool aiPlays;

		private string note;

		private StudioApp app;

		private readonly KeptScrolls scrolls = new KeptScrolls();

		/// <summary>The name the fight's list (picks, allies, enemies, encounter) is kept by while the dialog is laid out again (KeptScrolls).</summary>
		public const string FightScroll = "fight";

		/// <summary>The dialog for a session, its names given; fight is called once the changes are applied.</summary>
		public QuickFightSetupDialog(QuickFightSession session, QuickFightNames names, Action fight)
		{
			this.session = session;
			this.names = names;
			this.fight = fight;
			player = session.ChosenUnit;
			level = session.Level;
			picks = new Dictionary<int, string>(session.Picks);
			allies = session.Allies.Select(Copy).ToList();
			enemies = session.Enemies.Select(Copy).ToList();
			encounter = session.Encounter;
			battlefield = session.OnEncounter;
			seats = battlefield == null ? 0 : session.Seats(battlefield);
			seed = session.Seed;
			aiPlays = session.AiPlaysPlayer;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("quick_fight.setup.title");

		/// <summary>The allies as the dialog holds them.</summary>
		public IReadOnlyList<QuickFightPick> Allies => allies;

		/// <summary>The enemies as the dialog holds them.</summary>
		public IReadOnlyList<QuickFightPick> Enemies => enemies;

		/// <summary>The unit the player plays as the dialog holds it (null: the session's character).</summary>
		public string Player => player;

		/// <summary>The unit the player plays as the dialog holds it, the character's own when none other is picked.</summary>
		private string PlayerUnit => player ?? session.OwnUnit;

		/// <summary>A copy of a pick the dialog can change, keeping the hex the stage put it on (so Fight with only the seed changed leaves every unit where it stood).</summary>
		private static QuickFightPick Copy(QuickFightPick pick)
		{
			return new QuickFightPick { Unit = pick.Unit, Level = pick.Level, Picks = new Dictionary<int, string>(pick.Picks), Hex = pick.Hex };
		}

		/// <summary>Lays the dialog out.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 30f, true);
			Heading(panel, StudioText.Get("quick_fight.setup.side"));
			HorizontalLayoutGroup me = Ui.Row(panel, 8f, null, "Character");
			me.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI name = Ui.Text(me.transform, names.Plain(PlayerUnit), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
			name.enableWordWrapping = false;
			name.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(name).minWidth = 0f;
			WorkbenchUi.Small(me.transform, StudioText.Get("quick_fight.setup.change_side"), ChangeSide, ButtonKind.Plain, 100f, 40f).name = "Change side";
			Ui.Space(me.transform);
			int levels = session.LevelsOf(player);
			if (levels > 1)
			{
				TextMeshProUGUI word = Ui.Text(me.transform, StudioText.Get("quick_fight.setup.level"), WorkbenchUi.RowSize, false, "text", TextAlignmentOptions.MidlineRight);
				word.enableWordWrapping = false;
				Ui.Size(word).minWidth = word.preferredWidth;
				for (int i = 1; i <= levels; i++)
				{
					int chosen = i;
					WorkbenchUi.Small(me.transform, i.ToString(CultureInfo.InvariantCulture), () => { level = chosen; Again(); }, i == level ? ButtonKind.Primary : ButtonKind.Plain, 44f, 40f).name = "Level " + i.ToString(CultureInfo.InvariantCulture);
				}
			}
			ScrollRect middleList = Ui.List(panel, out RectTransform middle, 12f);
			middleList.name = "Fight list";
			scrolls.Keep(FightScroll, middleList);
			middleList.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
			middle.GetComponent<VerticalLayoutGroup>().padding = Ui.Pad(0, 22, 0, 4);
			Picks(middle);
			Where(middle);
			Ui.Text(middle, battlefield == null ? StudioText.Get("quick_fight.setup.allies") : StudioText.Get("quick_fight.setup.party"), WorkbenchUi.NoteSize, false, "muted");
			FlowLayout allyChips = SentenceView.Flow(middle, "Allies");
			TextMeshProUGUI allyLevels = LevelsProblem(middle, "Ally levels problem");
			foreach (QuickFightPick ally in allies.ToList())
			{
				Member(allyChips.transform, ally, () => { allies.Remove(ally); Again(); }, allyLevels);
			}
			ThemedButton addAlly = WorkbenchUi.Small(allyChips.transform, StudioText.Get("quick_fight.setup.add_ally"), AddAlly, ButtonKind.Plain, 120f, 40f);
			addAlly.name = "Add ally";
			addAlly.interactable = allies.Count < MostAlliesHere;
			Ui.WhyDisabled(addAlly, () => StudioText.Sentence(battlefield == null ? StudioText.Get("quick_fight.setup.why_most_allies", ("most", MostAllies)) : StudioText.Plural("quick_fight.setup.why_seats", seats, ("fight", GameNames.Encounter(battlefield)))));
			if (battlefield == null)
			{
				EnemiesRow(middle);
			}
			Seed(middle);
			if (!string.IsNullOrEmpty(note))
			{
				Ui.Text(panel, note, WorkbenchUi.NoteSize, false, "error");
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f, null, "Buttons");
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 150f);
			ThemedButton go = Ui.Button(buttons.transform, StudioText.Get("quick_fight.setup.fight"), Apply, ButtonKind.Go, 150f);
			go.name = "Fight";
			go.interactable = battlefield != null || enemies.Count > 0;
			Ui.WhyDisabled(go, () => StudioText.Sentence(StudioText.Get("quick_fight.setup.why_no_enemy")));
			LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
			LayoutRebuilder.ForceRebuildLayoutImmediate(middle);
			LayoutElement middleSize = Ui.Size(middleList);
			middleSize.preferredHeight = LayoutUtility.GetPreferredHeight(middle);
			middleSize.minHeight = Mathf.Min(DialogPlace.LeastList, middleSize.preferredHeight);
		}

		/// <summary>The most allies the fight takes now: the quick fight's most, or on a battlefield its seats after the player's.</summary>
		private int MostAlliesHere => battlefield == null ? MostAllies : Math.Max(0, Math.Min(MostAllies, seats - 1));

		/// <summary>Where the fight is: the quick fight's board with its enemies, or a fight's battlefield (its own enemies, rules and cutscenes, L5), with the buttons to pick one, change it or go back to the board.</summary>
		private void Where(Transform middle)
		{
			Heading(middle, StudioText.Get("quick_fight.setup.where"));
			HorizontalLayoutGroup row = Ui.Row(middle, 8f, null, "Where");
			UiAnchors.Register("quick_fight.setup.where", (RectTransform)row.transform);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI said = Ui.Text(row.transform, battlefield == null ? StudioText.Get("quick_fight.setup.on_board") : StudioText.Get("quick_fight.setup.battlefield_is", ("fight", GameNames.Encounter(battlefield))), WorkbenchUi.RowSize, false, "text", TextAlignmentOptions.MidlineLeft);
			said.enableWordWrapping = true;
			Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
			if (battlefield == null)
			{
				WorkbenchUi.Small(row.transform, StudioText.Get("quick_fight.setup.on_battlefield"), PickBattlefield, ButtonKind.Plain, 220f, 40f).name = "On a battlefield";
				return;
			}
			WorkbenchUi.Small(row.transform, StudioText.Get("quick_fight.setup.change_battlefield"), PickBattlefield, ButtonKind.Plain, 110f, 40f).name = "Change battlefield";
			WorkbenchUi.Small(row.transform, StudioText.Get("quick_fight.setup.back_to_board"), () => { battlefield = null; Again(); }, ButtonKind.Plain, 180f, 40f).name = "Back to the board";
			Ui.Text(middle, StudioText.Plural("quick_fight.setup.battlefield_note", seats), WorkbenchUi.NoteSize, false, "muted");
		}

		/// <summary>Opens the fights to play one on its battlefield (the content's encounters, each with where it comes from and its first room's enemies).</summary>
		private void PickBattlefield()
		{
			StudioContent content = session.Content;
			List<PickerItem> items = content.Catalogue.Encounters.Select(e => new PickerItem { Id = e.id, Name = GameNames.Encounter(e.id), Detail = EncounterPickers.About(e, content), Also = e.id }).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
			app.ShowDialog(new CataloguePicker(StudioText.Get("quick_fight.setup.battlefield_title"), StudioText.Get("quick_fight.setup.battlefield_intro"), items, item =>
			{
				battlefield = item.Id;
				seats = session.Seats(item.Id);
				while (allies.Count > MostAlliesHere)
				{
					allies.RemoveAt(allies.Count - 1);
				}
				Again();
			}) { Cancelled = Again });
		}

		/// <summary>The enemies on the quick fight's board: their chips, + Enemy and From an encounter.</summary>
		private void EnemiesRow(Transform middle)
		{
			Heading(middle, StudioText.Get("quick_fight.setup.enemies"));
			FlowLayout enemyChips = SentenceView.Flow(middle, "Enemies");
			TextMeshProUGUI enemyLevels = LevelsProblem(middle, "Enemy levels problem");
			foreach (QuickFightPick enemy in enemies.ToList())
			{
				Member(enemyChips.transform, enemy, () => { enemies.Remove(enemy); encounter = null; Again(); }, enemyLevels);
			}
			ThemedButton addEnemy = WorkbenchUi.Small(enemyChips.transform, StudioText.Get("quick_fight.setup.add_enemy"), AddEnemy, ButtonKind.Plain, 120f, 40f);
			addEnemy.name = "Add enemy";
			addEnemy.interactable = enemies.Count < QuickFightSession.EnemyHexes.Length;
			Ui.WhyDisabled(addEnemy, () => StudioText.Sentence(StudioText.Get("quick_fight.setup.why_most_enemies", ("most", QuickFightSession.EnemyHexes.Length))));
			WorkbenchUi.Small(enemyChips.transform, StudioText.Get("quick_fight.setup.from_encounter"), FromEncounter, ButtonKind.Plain, 120f, 40f).name = "From encounter";
			if (!string.IsNullOrEmpty(encounter))
			{
				Ui.Text(middle, StudioText.Get("quick_fight.setup.room_note", ("encounter", GameNames.Encounter(encounter))), WorkbenchUi.NoteSize, false, "muted");
			}
		}

		/// <summary>The seed and whether the AI plays the player's side.</summary>
		private void Seed(Transform middle)
		{
			HorizontalLayoutGroup seedRow = Ui.Row(middle, 8f, null, "Seed");
			seedRow.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI seedWord = Ui.Text(seedRow.transform, StudioText.Get("quick_fight.setup.seed"), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
			seedWord.enableWordWrapping = false;
			Ui.Size(seedWord).minWidth = seedWord.preferredWidth;
			TMP_InputField field = Ui.TextField(seedRow.transform, StudioText.Get("quick_fight.setup.seed_hint"), seed.ToString(CultureInfo.InvariantCulture), text =>
			{
				if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed))
				{
					seed = typed;
				}
			});
			field.contentType = TMP_InputField.ContentType.IntegerNumber;
			Ui.Size(field, 160f, 50f, 0f).minWidth = 160f;
			Ui.Space(seedRow.transform);
			HorizontalLayoutGroup toggle = Ui.Row(middle, 8f, null, "AI plays");
			toggle.childAlignment = TextAnchor.MiddleLeft;
			Image box = Ui.Image(toggle.transform, aiPlays ? "check_on" : "check_off", null, "Check");
			Ui.Size(box, 26f, 26f);
			TextMeshProUGUI said = Ui.Text(toggle.transform, StudioText.Get("quick_fight.ai_plays"), WorkbenchUi.RowSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(said, flexibleWidth: 1f);
			Button flip = toggle.gameObject.AddComponent<Button>();
			flip.transition = Selectable.Transition.None;
			Image catcher = toggle.gameObject.AddComponent<Image>();
			catcher.color = Color.clear;
			flip.targetGraphic = catcher;
			flip.onClick.AddListener(() =>
			{
				aiPlays = !aiPlays;
				box.sprite = StudioTheme.Current.SpriteOf(aiPlays ? "check_on" : "check_off");
				StudioSound.Play("switch");
			});
		}

		private static void Heading(Transform parent, string text)
		{
			Ui.Text(parent, text, 22f, true, "text");
		}

		private void Picks(Transform panel)
		{
			Dictionary<int, List<string>> choices = session.Choices(PlayerUnit);
			foreach (KeyValuePair<int, List<string>> at in choices.Where(c => c.Key <= level).OrderBy(c => c.Key))
			{
				FlowLayout row = SentenceView.Flow(panel, "Picks " + at.Key.ToString(CultureInfo.InvariantCulture));
				TextMeshProUGUI word = Ui.Text(row.transform, StudioText.Get("quick_fight.setup.pick", ("level", at.Key)), WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
				word.enableWordWrapping = false;
				string picked = picks.TryGetValue(at.Key, out string asked) && at.Value.Contains(asked) ? asked : at.Value[0];
				foreach (string option in at.Value)
				{
					string chosen = option;
					int pickLevel = at.Key;
					WorkbenchUi.Small(row.transform, names.Ability(option), () => { picks[pickLevel] = chosen; Again(); }, option == picked ? ButtonKind.Primary : ButtonKind.Plain, 80f, 38f).name = "Pick " + option;
				}
			}
		}

		/// <summary>The line under a side's chips saying why a typed level wasn't taken (hidden while there is nothing to say).</summary>
		private static TextMeshProUGUI LevelsProblem(Transform parent, string name)
		{
			TextMeshProUGUI problem = Ui.Text(parent, "", WorkbenchUi.NoteSize, false, "error");
			problem.name = name;
			problem.gameObject.SetActive(false);
			return problem;
		}

		/// <summary>An ally's or enemy's chip, and for a unit with more than one level the level it fights at, typed (1 to its levels; taken as it is typed, refused with the reason in the side's problem line).</summary>
		private void Member(Transform parent, QuickFightPick pick, Action remove, TextMeshProUGUI problem)
		{
			int levels = session.LevelsOf(pick.Unit);
			if (levels <= 1)
			{
				Chip(parent, pick, remove);
				return;
			}
			HorizontalLayoutGroup group = Ui.Row(parent, 6f, null, "Member " + pick.Unit);
			group.childAlignment = TextAnchor.MiddleLeft;
			Chip(group.transform, pick, remove);
			pick.Level = Mathf.Clamp(pick.Level, 1, levels);
			LevelBox(group.transform, pick, levels, problem);
		}

		/// <summary>The typed level of an ally or enemy (QuickFightPick.Level), from 1 to its levels.</summary>
		public static TypedLive LevelBox(Transform parent, QuickFightPick pick, int levels, TextMeshProUGUI problem = null)
		{
			return TypedLive.Number(parent, "Level " + pick.Unit, StudioText.Get("quick_fight.setup.member_level"), LevelRule(levels), () => pick.Level, value =>
			{
				pick.Level = (int)Math.Round(value);
				return null;
			}, 52f, 18f, problem, true);
		}

		/// <summary>The levels a unit of so many levels can be typed at: 1 to its levels.</summary>
		public static NumberRule LevelRule(int levels)
		{
			return NumberRule.Wholes(1, Math.Max(1, levels));
		}

		/// <summary>A unit's chip (its name and ×, a click takes it off): a long name shortened with "…" so the chip, × and all, stays inside the dialog (at most ChipMost wide), the whole name on hover.</summary>
		private void Chip(Transform parent, QuickFightPick pick, Action remove)
		{
			string whole = names.Plain(pick.Unit);
			ThemedButton chip = WorkbenchUi.Small(parent, StudioText.Get("quick_fight.setup.chip", ("name", whole)), remove, ButtonKind.Plain, 80f, 40f);
			chip.name = "Chip " + pick.Unit;
			chip.label.enableWordWrapping = false;
			string shown = NameLine.Fit(chip.label, ChipMost - 26f, whole, n => StudioText.Get("quick_fight.setup.chip", ("name", n)));
			if (shown == chip.label.text)
			{
				return;
			}
			chip.label.text = shown;
			LayoutElement size = chip.GetComponent<LayoutElement>();
			size.preferredWidth = Mathf.Min(ChipMost, chip.label.GetPreferredValues(shown).x + 26f);
			size.minWidth = size.preferredWidth;
			Ui.Tooltip(chip, whole);
		}

		private void Again()
		{
			note = null;
			app.ShowDialog(this);
		}

		private void ChangeSide()
		{
			string intro = StudioText.Get("quick_fight.setup.player_intro");
			if (!string.IsNullOrEmpty(session.GivenAbility))
			{
				intro = StudioText.Get("quick_fight.setup.player_intro_given", ("intro", intro), ("ability", names.Ability(session.GivenAbility)));
			}
			app.ShowDialog(new CataloguePicker(StudioText.Get("quick_fight.setup.player_title"), intro, Units(u => u.hero || u.mod != null), item => Play(item.Id)) { Cancelled = Again });
		}

		/// <summary>Has the player play a unit (the character's own unit plays the character again, following its level), at level 1 with the first picks, and shows the dialog again, as picking it does.</summary>
		public void Play(string unit)
		{
			string chosen = string.IsNullOrEmpty(unit) || session.IsOwn(unit) ? null : unit;
			if (chosen != player)
			{
				player = chosen;
				level = 1;
				picks.Clear();
			}
			Again();
		}

		private void AddAlly()
		{
			app.ShowDialog(new CataloguePicker(StudioText.Get("quick_fight.setup.ally_title"), StudioText.Get("quick_fight.setup.ally_intro"), Units(u => u.hero), item => Add(item.Id, false)) { Cancelled = Again });
		}

		private void AddEnemy()
		{
			app.ShowDialog(new CataloguePicker(StudioText.Get("quick_fight.setup.enemy_title"), StudioText.Get("quick_fight.setup.enemy_intro"), Units(u => true), item => Add(item.Id, true)) { Cancelled = Again });
		}

		/// <summary>Adds a unit as an enemy (or an ally) and shows the dialog again, as picking it does.</summary>
		public void Add(string unit, bool enemy)
		{
			if (enemy)
			{
				enemies.Add(QuickFightPick.Of(unit));
				encounter = null;
			}
			else
			{
				allies.Add(QuickFightPick.Of(unit));
			}
			Again();
		}

		private void FromEncounter()
		{
			List<PickerItem> items = session.Content.Catalogue.Encounters.Select(e => new PickerItem { Id = e.id, Name = GameNames.Encounter(e.id), Detail = e.mod == null ? StudioText.Get("quick_fight.setup.game_encounter") : StudioText.Get("quick_fight.setup.mod_encounter", ("mod", session.Content.Catalogue.ModName(e.mod))) }).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
			app.ShowDialog(new CataloguePicker(StudioText.Get("quick_fight.setup.encounter_title"), StudioText.Get("quick_fight.setup.encounter_intro"), items, item =>
			{
				List<string> found;
				using (session.Content.Use())
				{
					found = FightLoadouts.RoomEnemies(item.Id);
				}
				if (found.Count == 0)
				{
					note = StudioText.Get("quick_fight.setup.no_room", ("encounter", item.Name));
					app.ShowDialog(this);
					return;
				}
				enemies.Clear();
				enemies.AddRange(found.Take(QuickFightSession.EnemyHexes.Length).Select(e => QuickFightPick.Of(e)));
				encounter = item.Id;
				Again();
			}) { Cancelled = Again });
		}

		/// <summary>The units offered that pass which (heroes for allies; heroes and the mods' characters for the player's own; any for enemies), at their first level: the mods' first, then the game's enemies, then its heroes, each drawable (it has a body), the workbench's previews and the base units left out.</summary>
		private List<PickerItem> Units(Func<CatalogueUnit, bool> which)
		{
			ContentCatalogue catalogue = session.Content.Catalogue;
			IEnumerable<CatalogueUnit> units = catalogue.Units.Where(u => !WorkbenchPreview.IsPreview(u.id) && u.id != "Base" && u.id != "Hero" && u.id != "TURNMARKER" && !string.IsNullOrEmpty(u.model) && (string.IsNullOrEmpty(u.firstLevel) || u.firstLevel == u.id)).Where(which);
			return CataloguePicker.TellApart(units.Select(u => new { unit = u, name = names.Plain(u.id) })
				.OrderBy(u => u.unit.mod == null ? 1 : 0)
				.ThenBy(u => u.unit.hero ? 1 : 0)
				.ThenBy(u => u.name, StringComparer.CurrentCultureIgnoreCase)
				.Select(u => new PickerItem { Id = u.unit.id, Name = u.name, Detail = CataloguePicker.UnitDetail(catalogue, u.unit, false), Also = u.unit.id })
				.ToList(), catalogue);
		}

		private void Apply()
		{
			session.ChosenUnit = player;
			session.Level = level;
			session.Picks.Clear();
			foreach (KeyValuePair<int, string> pick in picks)
			{
				session.Picks[pick.Key] = pick.Value;
			}
			session.Allies.Clear();
			session.Allies.AddRange(allies);
			session.Enemies.Clear();
			session.Enemies.AddRange(enemies);
			session.Encounter = encounter;
			if (session.OnEncounter != battlefield)
			{
				session.Rooms.Clear();
				session.Scripts.Clear();
				session.Unsaved.Clear();
				session.WalkAround = false;
			}
			session.OnEncounter = battlefield;
			session.Seed = seed;
			session.AiPlaysPlayer = aiPlays;
			fight?.Invoke();
		}
	}
}
