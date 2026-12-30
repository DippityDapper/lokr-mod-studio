using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The unit file page's fields view, one card per field of the level shown: each in plain words with its key small beside it and what it does, every value with where an inherited one comes from, its changes made through the session (each one step of Undo): always-on states (on and turned off here), tags, the text fields (attack type, figure on the map, icon, background, unit class), configs, the skill pool, where the stats are typed, and what the game will make of the level.</summary>
	public sealed class UnitFileControls
	{
		private readonly UnitFilePage page;

		private readonly WorkbenchSession session;

		private readonly StudioApp app;

		private readonly int level;

		private readonly CharacterFieldNames names;

		/// <summary>The controls of a level (0 for the first) of the session's character.</summary>
		public UnitFileControls(UnitFilePage page, WorkbenchSession session, StudioApp app, int level, CharacterFieldNames names)
		{
			this.page = page;
			this.session = session;
			this.app = app;
			this.level = level;
			this.names = names ?? new CharacterFieldNames();
		}

		private CharacterDraft Draft => session.Draft;

		private ICharacterSource Game => session.Source;

		/// <summary>The always-on states card: each state on at the level (what it does, where it comes from, Turn off), each one turned off here (Turn on), Add a state.</summary>
		public RectTransform States(Transform column)
		{
			VerticalLayoutGroup card = Card(column, CharacterFields.States, StudioText.Get("unit_fields.card.states_text"));
			List<CharacterFieldSource> chain = CharacterFields.Chain(Draft, level, Game);
			Dictionary<string, int> states = CharacterFields.StatesOf(chain);
			List<string> on = states.Where(s => s.Value > 0).Select(s => s.Key).ToList();
			foreach (string state in on)
			{
				CharacterFieldSource from = chain.FirstOrDefault(c => !CharacterJson.Missing(c.Own) && c.Own[CharacterFields.States].IsObject && c.Own[CharacterFields.States].HasKey(state));
				string name = state;
				Row(card.transform, "State " + state, state, UnitFieldWords.State(state, names), UnitFieldWords.From(from, level, Game), StudioText.Get("unit_fields.turn_off"), () => session.SetState(name, false, level), null);
			}
			foreach (KeyValuePair<string, int> own in CharacterFields.OwnStates(Draft, level).Where(s => s.Value <= 0 && !on.Contains(s.Key)))
			{
				string name = own.Key;
				Row(card.transform, "State off " + own.Key, own.Key, UnitFieldWords.State(own.Key, names), StudioText.Get("unit_fields.from.own"), StudioText.Get("unit_fields.turn_on"), () => session.SetState(name, true, level), null, true);
			}
			if (on.Count == 0 && !CharacterFields.OwnStates(Draft, level).Any())
			{
				AdvancedFields.Note(card.transform, StudioText.Get("unit_fields.none_yet"), UnitFilePage.NoteSize);
			}
			Adder(card.transform, StudioText.Get("unit_fields.card.states_add"), PickState, "Add a state");
			return (RectTransform)card.transform;
		}

		/// <summary>The tags card: each tag the level has (what it does, where it comes from, Take off for its own), Add a tag.</summary>
		public RectTransform Tags(Transform column)
		{
			VerticalLayoutGroup card = Card(column, CharacterFields.Tags, StudioText.Get("unit_fields.card.tags_text"));
			List<(string tag, CharacterFieldSource from)> tags = CharacterFields.TagsOf(CharacterFields.Chain(Draft, level, Game));
			foreach ((string tag, CharacterFieldSource from) in tags)
			{
				string name = tag;
				bool own = from != null && from.Level == level;
				string fromWords = UnitFieldWords.From(from, level, Game);
				Row(card.transform, "Tag " + tag, tag, UnitFieldWords.Tag(tag, names), fromWords, StudioText.Get("unit_fields.take_off"), () => session.RemoveTag(name, level), own ? null : StudioText.Get("unit_fields.why.inherited_tag", ("from", fromWords)));
			}
			if (tags.Count == 0)
			{
				AdvancedFields.Note(card.transform, StudioText.Get("unit_fields.none_yet"), UnitFilePage.NoteSize);
			}
			Adder(card.transform, StudioText.Get("unit_fields.card.tags_add"), PickTag, "Add a tag");
			return (RectTransform)card.transform;
		}

		/// <summary>The text fields' card: for each, its plain name and key, what it does, a field holding the level's own value (what it inherits as the hint), Pick… (the game's values) and Clear.</summary>
		public RectTransform Look(Transform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(16, 16, 12, 14), 6f);
			card.name = "Card look";
			Title(card.transform, StudioText.Get("unit_fields.card.look"), null);
			AdvancedFields.Note(card.transform, StudioText.Get("unit_fields.card.look_text"), UnitFilePage.NoteSize);
			foreach (string key in CharacterFields.TextKeys)
			{
				string field = key;
				VerticalLayoutGroup block = Ui.Column(card.transform, 2f, Ui.Pad(0, 0, 6, 2), "Field " + key);
				AdvancedFields.Label(block.transform, UnitFieldNames.Label(key) ?? key, key);
				AdvancedFields.Note(block.transform, UnitFieldNames.Key(key), UnitFilePage.NoteSize);
				HorizontalLayoutGroup row = Ui.Row(block.transform, 8f, null, "Value");
				row.childAlignment = TextAnchor.MiddleLeft;
				string own = CharacterFields.OwnText(Draft, level, key);
				(string value, CharacterFieldSource from) = CharacterFields.Text(Draft, level, key, Game);
				string hint = value != null && own == null ? StudioText.Get("unit_fields.inherited_hint", ("value", value), ("from", UnitFieldWords.From(from, level, Game))) : StudioText.Get("unit_fields.type_hint");
				TMP_InputField input = AdvancedFields.Field(row.transform, own ?? "", hint, typed => session.SetField(field, typed, level), null, UnitFilePage.RowSize);
				input.name = "Value " + key;
				WorkbenchUi.Small(row.transform, StudioText.Get("unit_fields.pick"), () => PickValue(field), ButtonKind.Plain, 80f, AdvancedFields.FieldHeight).name = "Pick " + key;
				ThemedButton clear = WorkbenchUi.Small(row.transform, StudioText.Get("unit_fields.clear"), () => session.SetField(field, null, level), ButtonKind.Plain, 80f, AdvancedFields.FieldHeight);
				clear.name = "Clear " + key;
				clear.interactable = own != null;
			}
			return (RectTransform)card.transform;
		}

		/// <summary>The configs card: each config the level has (its value in a field, where it comes from, Take off for its own), and a name and a value to add one.</summary>
		public RectTransform Configs(Transform column)
		{
			VerticalLayoutGroup card = Card(column, CharacterFields.Configs, StudioText.Get("unit_fields.card.configs_text"));
			List<(string key, string value, CharacterFieldSource from)> configs = CharacterFields.ConfigList(Draft, level, Game);
			foreach ((string key, string value, CharacterFieldSource from) in configs)
			{
				string name = key;
				bool own = from != null && from.Level == level;
				string fromWords = UnitFieldWords.From(from, level, Game);
				HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Config " + key);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI label = Ui.Text(row.transform, key, UnitFilePage.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
				label.enableWordWrapping = false;
				label.overflowMode = TextOverflowModes.Ellipsis;
				Ui.Size(label, 150f).minWidth = 80f;
				TMP_InputField input = AdvancedFields.Field(row.transform, value, StudioText.Get("unit_fields.card.configs_value"), typed => session.SetConfig(name, typed, level), null, UnitFilePage.RowSize);
				input.name = "Config value " + key;
				TextMeshProUGUI said = Ui.Text(row.transform, fromWords, UnitFilePage.NoteSize, false, "muted", TextAlignmentOptions.MidlineRight);
				said.enableWordWrapping = false;
				Ui.Size(said).minWidth = Mathf.Min(said.preferredWidth, 160f);
				ThemedButton off = WorkbenchUi.Small(row.transform, StudioText.Get("unit_fields.take_off"), () => session.RemoveConfig(name, level), ButtonKind.Plain, 90f, AdvancedFields.FieldHeight);
				off.name = "Take off config " + key;
				off.interactable = own;
				Ui.WhyDisabled(off, () => StudioText.Sentence(StudioText.Get("unit_fields.why.inherited_config", ("from", fromWords))));
			}
			HorizontalLayoutGroup add = Ui.Row(card.transform, 8f, null, "Add a config");
			add.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField newName = AdvancedFields.Field(add.transform, "", StudioText.Get("unit_fields.card.configs_name"), null, null, UnitFilePage.RowSize);
			newName.name = "New config name";
			TMP_InputField newValue = AdvancedFields.Field(add.transform, "", StudioText.Get("unit_fields.card.configs_value"), null, null, UnitFilePage.RowSize);
			newValue.name = "New config value";
			WorkbenchUi.Small(add.transform, StudioText.Get("unit_fields.add"), () => session.SetConfig(newName.text, newValue.text, level), ButtonKind.Plain, 80f, AdvancedFields.FieldHeight).name = "Add config";
			return (RectTransform)card.transform;
		}

		/// <summary>The skill pool card: each ability in it (its name, where it comes from, Take off for its own), Add an ability.</summary>
		public RectTransform Pool(Transform column)
		{
			VerticalLayoutGroup card = Card(column, CharacterFields.SkillPool, StudioText.Get("unit_fields.card.pool_text"));
			List<(string ability, CharacterFieldSource from)> pool = CharacterFields.PoolList(Draft, level, Game);
			foreach ((string ability, CharacterFieldSource from) in pool)
			{
				string id = ability;
				bool own = from != null && from.Level == level;
				string fromWords = UnitFieldWords.From(from, level, Game);
				string name = WorkbenchAbilities.Name(session.Content, ability) ?? ability;
				Row(card.transform, "Pool " + ability, name, name != ability ? ability : null, fromWords, StudioText.Get("unit_fields.take_off"), () => session.RemoveFromPool(id, level), own ? null : StudioText.Get("unit_fields.why.inherited_pool", ("from", fromWords)));
			}
			if (pool.Count == 0)
			{
				AdvancedFields.Note(card.transform, StudioText.Get("unit_fields.none_yet"), UnitFilePage.NoteSize);
			}
			Adder(card.transform, StudioText.Get("unit_fields.card.pool_add"), PickPoolAbility, "Add to the pool");
			return (RectTransform)card.transform;
		}

		/// <summary>The stats card: where they are typed (the workbench's More stats), with the level's own other stats listed (not those it only inherits) and a button there.</summary>
		public RectTransform Stats(Transform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(16, 16, 12, 14), 6f);
			card.name = "Card stats";
			Title(card.transform, StudioText.Get("unit_fields.card.stats"), "stats");
			AdvancedFields.Note(card.transform, StudioText.Get("unit_fields.card.stats_text"), UnitFilePage.NoteSize);
			foreach (string stat in session.OtherStats(level))
			{
				double value = Draft.Levels[level].Get(stat) ?? 0;
				double? inherited = CharacterFields.InheritedStat(Draft, level, stat, Game).value;
				if (!inherited.HasValue || Math.Abs(inherited.Value - value) > 1e-9)
				{
					AdvancedFields.Note(card.transform, StudioText.Get("workbench.stats.short", ("stat", stat), ("value", WorkbenchStatRow.Number(value))), UnitFilePage.NoteSize, "text");
				}
			}
			Adder(card.transform, StudioText.Get("workbench.stats.more_stats"), () =>
			{
				WorkbenchPage.MoreStatsShown = true;
				page.Back();
			}, "Go to More stats");
			return (RectTransform)card.transform;
		}

		/// <summary>What the game will make of the level as saving would write it (CharacterFieldChecks): each problem in words, coloured by how much it matters.</summary>
		public RectTransform Problems(Transform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(16, 16, 12, 14), 6f);
			card.name = "Card problems";
			Title(card.transform, StudioText.Get("unit_fields.card.problems"), null);
			List<CharacterFieldProblem> problems = session.FieldProblems(level);
			if (problems.Count == 0)
			{
				AdvancedFields.Note(card.transform, StudioText.Get("unit_fields.card.problems_none"), UnitFilePage.NoteSize, "ok");
			}
			foreach (CharacterFieldProblem problem in problems)
			{
				string color = problem.Severity == ProblemSeverity.Error ? "error" : problem.Severity == ProblemSeverity.Warning ? "text" : "muted";
				AdvancedFields.Note(card.transform, StudioText.Sentence(CharacterFieldChecks.Words(problem.Code, n => problem[n])), UnitFilePage.NoteSize, color).name = "Problem " + problem.Code;
			}
			return (RectTransform)card.transform;
		}

		private static VerticalLayoutGroup Card(Transform column, string key, string text)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(16, 16, 12, 14), 6f);
			card.name = "Card " + key;
			Title(card.transform, UnitFieldNames.Label(key) ?? key, key);
			AdvancedFields.Note(card.transform, text, UnitFilePage.NoteSize);
			return card;
		}

		/// <summary>A card's title: its plain name as a heading, the file's key small beside it (none when the same).</summary>
		private static void Title(Transform card, string plain, string key)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 10f, null, "Title");
			row.childAlignment = TextAnchor.LowerLeft;
			TextMeshProUGUI title = Ui.Text(row.transform, plain, UnitFilePage.TitleSize, true, "text");
			title.enableWordWrapping = false;
			Ui.Size(title).minWidth = Mathf.Min(title.preferredWidth, 200f);
			if (!string.IsNullOrEmpty(key) && key != plain)
			{
				TextMeshProUGUI small = Ui.Text(row.transform, key, AdvancedFields.GameSize + 1f, false, "muted");
				small.enableWordWrapping = false;
				small.overflowMode = TextOverflowModes.Ellipsis;
				Ui.Size(small, flexibleWidth: 1f).minWidth = 0f;
			}
			else
			{
				Ui.Space(row.transform);
			}
		}

		/// <summary>A card's add button, as wide as its words, at the card's left.</summary>
		private static ThemedButton Adder(Transform card, string text, Action click, string objectName)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 8f, null, objectName + " row");
			ThemedButton button = WorkbenchUi.Small(row.transform, text, click, ButtonKind.Plain, 160f, 38f);
			button.name = objectName;
			Ui.Space(row.transform);
			return button;
		}

		/// <summary>A value's row: its name (bold) and what it is under it, where it comes from, and its button (greyed with why when given one).</summary>
		private static void Row(Transform card, string objectName, string name, string about, string from, string action, Action click, string whyNot, bool off = false)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 8f, Ui.Pad(0, 0, 4, 4), objectName);
			row.childAlignment = TextAnchor.MiddleLeft;
			VerticalLayoutGroup words = Ui.Column(row.transform, 0f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI title = Ui.Text(words.transform, name, UnitFilePage.RowSize, true, off ? "muted" : "text");
			title.enableWordWrapping = false;
			title.overflowMode = TextOverflowModes.Ellipsis;
			if (!string.IsNullOrEmpty(about))
			{
				Ui.Text(words.transform, about, UnitFilePage.NoteSize, false, "muted");
			}
			TextMeshProUGUI said = Ui.Text(row.transform, from, UnitFilePage.NoteSize, false, "muted", TextAlignmentOptions.MidlineRight);
			said.enableWordWrapping = false;
			LayoutElement saidSize = Ui.Size(said);
			saidSize.minWidth = Mathf.Min(said.preferredWidth, 170f);
			saidSize.preferredWidth = said.preferredWidth;
			ThemedButton button = WorkbenchUi.Small(row.transform, action, click, ButtonKind.Plain, 90f, 38f);
			button.name = action == null ? "Action" : objectName + " action";
			button.interactable = whyNot == null;
			if (whyNot != null)
			{
				Ui.WhyDisabled(button, () => StudioText.Sentence(whyNot));
			}
		}

		/// <summary>The states a picker offers: the game's (those a modder gives a unit first, each with what it does) but those the level has on, and a name typed of the modder's own.</summary>
		public static List<PickerItem> StateItems(CharacterFieldNames names, ICollection<string> have)
		{
			return names.Game.StatesOffered().Concat(names.Mod.States.Keys).Distinct().Where(s => !have.Contains(s)).Select(s => new PickerItem { Id = s, Name = s, Detail = UnitFieldWords.State(s, names) }).ToList();
		}

		/// <summary>The tags a picker offers: the game's (those it reads first, each with what it does) but those the level has.</summary>
		public static List<PickerItem> TagItems(CharacterFieldNames names, ICollection<string> have)
		{
			return names.Game.TagsOffered().Concat(names.Mod.Tags.Keys).Distinct().Where(t => !have.Contains(t)).Select(t => new PickerItem { Id = t, Name = t, Detail = UnitFieldWords.Tag(t, names) }).ToList();
		}

		/// <summary>The stats a picker offers: every stat the game's units set, most used first (its plain name and how many set it), but those the level has.</summary>
		public static List<PickerItem> StatItems(CharacterFieldNames names, ICollection<string> have)
		{
			return names.Game.StatsOffered().Concat(names.Mod.Stats.Keys).Distinct().Where(s => !have.Contains(s) && s != CharacterStats.Level).Select(s => new PickerItem { Id = s, Name = s, Detail = UnitFieldWords.Stat(s, names) }).ToList();
		}

		/// <summary>A text field's values a picker offers: those the game's units state, most used first, with how many.</summary>
		public static List<PickerItem> ValueItems(CharacterFieldNames names, string key)
		{
			Dictionary<string, int> counts = names.Game.Texts.TryGetValue(key, out Dictionary<string, int> found) ? found : new Dictionary<string, int>();
			return names.Game.TextsOffered(key).Select(v => new PickerItem { Id = v, Name = v, Detail = StudioText.Plural("unit_fields.picker.count", CharacterVocabulary.Count(counts, v)) }).ToList();
		}

		/// <summary>The picker item standing for a name typed of the modder's own.</summary>
		public static PickerItem Own(string typed)
		{
			return new PickerItem { Id = typed, Name = StudioText.Get("unit_fields.picker.own", ("name", typed)), Detail = StudioText.Get("unit_fields.picker.own_detail") };
		}

		/// <summary>Opens the states picker; the one picked is turned on at the level.</summary>
		public void PickState()
		{
			List<string> on = CharacterFields.StatesOn(Draft, level, Game);
			app?.ShowDialog(new CataloguePicker(StudioText.Get("unit_fields.picker.state_title"), StudioText.Get("unit_fields.picker.state_intro"), StateItems(names, on), item => session.SetState(item.Id, true, level)).OwnTyped(Own));
		}

		/// <summary>Opens the tags picker; the one picked is added at the level.</summary>
		public void PickTag()
		{
			List<string> have = CharacterFields.TagList(Draft, level, Game);
			app?.ShowDialog(new CataloguePicker(StudioText.Get("unit_fields.picker.tag_title"), StudioText.Get("unit_fields.picker.tag_intro"), TagItems(names, have), item => session.AddTag(item.Id, level)).OwnTyped(Own));
		}

		/// <summary>Opens a text field's values picker; the one picked is the level's own value.</summary>
		public void PickValue(string key)
		{
			app?.ShowDialog(new CataloguePicker(StudioText.Get("unit_fields.picker.value_title", ("field", UnitFieldNames.Label(key) ?? key)), StudioText.Get("unit_fields.picker.value_intro"), ValueItems(names, key), item => session.SetField(key, item.Id, level)).OwnTyped(Own));
		}

		/// <summary>Opens the abilities picker for the skill pool; the one picked is added at the level.</summary>
		public void PickPoolAbility()
		{
			List<PickerItem> abilities = session.Content != null ? CataloguePicker.Abilities(session.Content) : new List<PickerItem>();
			app?.ShowDialog(new CataloguePicker(StudioText.Get("unit_fields.picker.pool_title"), null, abilities, item => session.AddToPool(item.Id, level)));
		}
	}
}
