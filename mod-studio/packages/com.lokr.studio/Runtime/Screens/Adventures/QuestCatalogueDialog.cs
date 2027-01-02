using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Adventures;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>What the quest catalogue shows: the words searched for (each in a quest's id, its first dialog's title or its first line) and a node flag, a difficulty, a terrain and a region to keep to (null: any; NoFlag for quests with none, ModsRegion for the mods' quests).</summary>
	public sealed class QuestFilter
	{
		/// <summary>The flag filter's value for quests with no flag.</summary>
		public const string NoFlag = "none";

		/// <summary>The region filter's value for the mods' quests.</summary>
		public const string ModsRegion = "mods";

		public string Search = "";

		public string Flag;

		public string Difficulty;

		public string Terrain;

		public string Region;

		/// <summary>Whether a quest is one the filter shows.</summary>
		public bool Shows(CatalogueQuest quest)
		{
			if (Flag != null && (Flag == NoFlag ? !string.IsNullOrEmpty(quest.kindFlag) : quest.kindFlag != Flag))
			{
				return false;
			}
			if (Difficulty != null && quest.difficulty != Difficulty)
			{
				return false;
			}
			if (Terrain != null && !quest.terrains.Contains(Terrain))
			{
				return false;
			}
			if (Region != null && (Region == ModsRegion ? quest.mod == null : quest.region != Region))
			{
				return false;
			}
			string[] words = (Search ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
			string all = (quest.id + " " + quest.title + " " + quest.line).ToLowerInvariant();
			return words.All(w => all.Contains(w.ToLowerInvariant()));
		}

		/// <summary>The quests of a catalogue the filter shows, in the catalogue's order.</summary>
		public List<CatalogueQuest> Of(ContentCatalogue catalogue)
		{
			return (catalogue?.Quests ?? new List<CatalogueQuest>()).Where(Shows).ToList();
		}
	}

	/// <summary>The quest catalogue: the game's and the mods' map quests, searched by words of their id, title and first line and kept to a node flag, a difficulty, a terrain and a region, each said in words (its title, its id, what it is, its first line); Add puts one in (the dialog staying open to add more, each added marked) or Use picks one and closes.</summary>
	public sealed class QuestCatalogueDialog : StudioPage
	{
		/// <summary>The most quests the list shows at once (type or filter to narrow).</summary>
		public const int MostShown = 60;

		private readonly ContentCatalogue catalogue;

		private readonly string heading;

		private readonly string text;

		private readonly Action<string> picked;

		private readonly bool many;

		private readonly HashSet<string> added = new HashSet<string>(StringComparer.Ordinal);

		private RectTransform rows;

		private TextMeshProUGUI more;

		private StudioApp app;

		private bool filtersOpen;

		/// <summary>The catalogue of a content: its heading and what it is for, the quests it has already (marked as added), picked given each id chosen; many keeps it open to add several.</summary>
		public QuestCatalogueDialog(ContentCatalogue catalogue, string heading, string text, IEnumerable<string> had, Action<string> picked, bool many)
		{
			this.catalogue = catalogue;
			this.heading = heading;
			this.text = text;
			this.picked = picked;
			this.many = many;
			added.UnionWith(had ?? Enumerable.Empty<string>());
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => heading;

		/// <summary>What it shows.</summary>
		public QuestFilter Filter { get; } = new QuestFilter();

		/// <summary>The quests it shows now, by id.</summary>
		public List<string> Shown => Filter.Of(catalogue).Select(q => q.id).ToList();

		/// <summary>Lays out the heading, the search box, the filters, the list and Close.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, heading, 32f, true);
			Ui.Text(panel, text, WordsUi.TextSize, false, "muted");
			TMP_InputField field = UiAnchors.Register("quests.search", Ui.TextField(panel, StudioText.Get("quests.search_hint"), Filter.Search, typed =>
			{
				Filter.Search = typed ?? "";
				Fill();
			}));
			field.name = "Search";
			List<CatalogueQuest> all = catalogue?.Quests ?? new List<CatalogueQuest>();
			HorizontalLayoutGroup filtersRow = Ui.Row(panel, 10f, null, "Filters row");
			filtersRow.childAlignment = TextAnchor.MiddleLeft;
			UiAnchors.Register("quests.filters", WorkbenchUi.Small(filtersRow.transform, filtersOpen ? StudioText.Get("quests.filters_hide") : StudioText.Get("quests.filters_show"), () =>
			{
				filtersOpen = !filtersOpen;
				app?.ShowDialog(this);
			}, ButtonKind.Plain, 140f, 38f)).name = "Filters";
			TextMeshProUGUI keeping = Ui.Text(filtersRow.transform, FilterWords(), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.MidlineLeft);
			keeping.name = "Filter words";
			Ui.Size(keeping, flexibleWidth: 1f).minWidth = 0f;
			if (!filtersOpen)
			{
				ListAndClose(panel, field);
				return;
			}
			Filters(panel, StudioText.Get("quests.filter.flag"), "Flag", AdventureWords.Flags.Select(f => (f, AdventureWords.Flag(f))).Concat(new[] { (QuestFilter.NoFlag, AdventureWords.Flag(null)) }), () => Filter.Flag, v => Filter.Flag = v);
			Filters(panel, StudioText.Get("quests.filter.difficulty"), "Difficulty", ContentCatalogue.Difficulties.Select(d => (d, AdventureWords.Difficulty(d))), () => Filter.Difficulty, v => Filter.Difficulty = v);
			Filters(panel, StudioText.Get("quests.filter.terrain"), "Terrain", all.SelectMany(q => q.terrains).Distinct().OrderBy(t => t, StringComparer.Ordinal).Select(t => (t, AdventureWords.Terrain(t))), () => Filter.Terrain, v => Filter.Terrain = v);
			List<(string, string)> regions = all.Where(q => q.region != null).Select(q => q.region).Distinct().OrderBy(r => r == ContentCatalogue.GeneralRegion ? 1 : 0).ThenBy(r => r, StringComparer.Ordinal).Select(r => (r, AdventureWords.RegionName(r))).ToList();
			if (all.Any(q => q.mod != null))
			{
				regions.Add((QuestFilter.ModsRegion, StudioText.Get("quests.region.mods")));
			}
			Filters(panel, StudioText.Get("quests.filter.region"), "Region", regions, () => Filter.Region, v => Filter.Region = v);
			ListAndClose(panel, field);
		}

		/// <summary>The filters kept to, in words (or that every quest shows).</summary>
		public string FilterWords()
		{
			List<string> on = new List<string>();
			if (Filter.Flag != null)
			{
				on.Add(Filter.Flag == QuestFilter.NoFlag ? AdventureWords.Flag(null) : AdventureWords.Flag(Filter.Flag));
			}
			if (Filter.Difficulty != null)
			{
				on.Add(AdventureWords.Difficulty(Filter.Difficulty));
			}
			if (Filter.Terrain != null)
			{
				on.Add(AdventureWords.Terrain(Filter.Terrain));
			}
			if (Filter.Region != null)
			{
				on.Add(Filter.Region == QuestFilter.ModsRegion ? StudioText.Get("quests.region.mods") : AdventureWords.RegionName(Filter.Region));
			}
			return on.Count == 0 ? StudioText.Get("quests.filters_none") : StudioText.Get("quests.filters_on", ("filters", string.Join(StudioText.Get("common.list_separator"), on)));
		}

		private void ListAndClose(RectTransform panel, TMP_InputField field)
		{
			ScrollRect list = UiAnchors.Register("quests.list", Ui.List(panel, out RectTransform content, 6f));
			Ui.Size(list, height: 380f);
			rows = content;
			more = Ui.Text(panel, "", WordsUi.NoteSize, false, "muted");
			more.name = "More";
			Fill();
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			UiAnchors.Register("quests.close", Ui.Button(buttons.transform, many ? StudioText.Get("common.close") : StudioText.Get("common.cancel"), app.CloseDialog, many ? ButtonKind.Primary : ButtonKind.Plain, 170f)).name = "Close";
			Ui.Focus(field);
		}

		private void Filters(RectTransform panel, string label, string name, IEnumerable<(string value, string words)> choices, Func<string> now, Action<string> set)
		{
			FlowLayout row = WordsUi.Chips(panel, name + " filter");
			TextMeshProUGUI said = Ui.Text(row.transform, label, WordsUi.NoteSize, true, "muted", TextAlignmentOptions.MidlineLeft);
			said.enableWordWrapping = false;
			Ui.Size(said, said.GetPreferredValues(said.text).x + 4f, 40f);
			List<(string value, string words)> all = new List<(string, string)> { (null, StudioText.Get("quests.filter.any")) };
			all.AddRange(choices);
			foreach ((string value, string words) in all)
			{
				string picked = value;
				WorkbenchUi.Small(row.transform, words, () =>
				{
					set(picked);
					app?.ShowDialog(this);
				}, now() == picked ? ButtonKind.Primary : ButtonKind.Plain, 60f, 38f).name = name + " " + (picked ?? "any");
			}
		}

		/// <summary>Puts a quest in (Add) or picks it (Use) as its button does; false when it was added already.</summary>
		public bool Pick(string id)
		{
			if (string.IsNullOrEmpty(id) || many && added.Contains(id))
			{
				return false;
			}
			added.Add(id);
			if (!many)
			{
				app?.CloseDialog();
			}
			picked?.Invoke(id);
			if (many)
			{
				Fill();
			}
			StudioEvents.Raise("quests.picked", ("quest", id));
			return true;
		}

		private void Fill()
		{
			if (rows == null)
			{
				return;
			}
			RunSetupUi.Clear(rows);
			List<CatalogueQuest> matching = Filter.Of(catalogue);
			bool anchored = false;
			foreach (CatalogueQuest quest in matching.Take(MostShown))
			{
				HorizontalLayoutGroup row = RunSetupUi.CardRow(rows, AdventureWords.Name(quest), AdventureWords.Detail(quest, catalogue), out VerticalLayoutGroup card);
				card.name = "Quest " + quest.id;
				if (!string.IsNullOrEmpty(quest.line))
				{
					RunSetupUi.AtMost(Ui.Text(card.transform, quest.line, WordsUi.NoteSize, false, "muted"), 1).name = "First line";
				}
				string id = quest.id;
				bool has = many && added.Contains(id);
				ThemedButton button = RunSetupUi.Small(row.transform, has ? StudioText.Get("quests.added") : many ? StudioText.Get("quests.add") : StudioText.Get("common.use"), () => Pick(id), has ? ButtonKind.Plain : ButtonKind.Primary, 100f);
				button.name = "Pick " + id;
				button.interactable = !has;
				if (!anchored)
				{
					UiAnchors.Register("quests.pick", button);
					anchored = true;
				}
			}
			if (more != null)
			{
				more.text = matching.Count == 0 ? StudioText.Get("quests.none") : matching.Count > MostShown ? StudioText.Get("quests.more", ("shown", MostShown), ("count", matching.Count)) : StudioText.Plural("quests.count", matching.Count);
			}
		}
	}
}
