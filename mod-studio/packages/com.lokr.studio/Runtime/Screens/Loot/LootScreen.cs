using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Metagame.Map.Loot;
using Lokr.Studio.Drafts;
using Lokr.Studio.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The loot table screen: one of a mod's own loot tables (what a quest's reward draws, or a quest's store step sells): its entry tree in words (an item, one of, any of, all of, another table; how many, its slots in a one of, its chance in an any of; moved, taken off, entries added inside), Try a draw ×20 by the game's own LootDraw (a seed of its own, the run's randomness untouched; each draw in words and what they gave in all), one draw shown as a store's shelves (each item's icon and the price the game's stores ask, its base cost), who uses it, and what the game's ItemRules find. Every change one step of Undo; Save writes it as the game reads it.</summary>
	public sealed class LootScreen : DraftScreen
	{
		/// <summary>The side of an item's icon on the store's shelves, in canvas units.</summary>
		public const float ShelfIcon = 56f;

		/// <summary>The width of a shelf, in canvas units.</summary>
		public const float ShelfWidth = 170f;

		/// <summary>The width of a draw's line (two to a row in a reading width), in canvas units.</summary>
		public const float DrawWidth = 520f;

		private static readonly Dictionary<string, LootDraft> kept = new Dictionary<string, LootDraft>(StringComparer.Ordinal);

		private readonly LootDraft draft;

		private RectTransform checks;

		private RectTransform tries;

		private int seed = 1;

		/// <summary>The screen of a loot table being changed (kept while the program runs).</summary>
		public LootScreen(LootDraft draft)
		{
			this.draft = draft;
			kept[Key(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The table changed here.</summary>
		public LootDraft Draft => draft;

		/// <summary>The draft.</summary>
		public override JsonDraft Changing => draft;

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("loot.title", ("table", draft.Id));

		/// <summary>The draws Try a draw made last (null before).</summary>
		public List<List<LootTable.LootItem>> Drawn { get; private set; }

		/// <summary>Why the last draw couldn't be made, or null.</summary>
		public string DrawProblem { get; private set; }

		/// <summary>The seed the draws start from.</summary>
		public int Seed => seed;

		/// <summary>What the checks found last.</summary>
		public List<(bool error, string text)> Found { get; private set; } = new List<(bool, string)>();

		/// <summary>The table's id.</summary>
		public override string NameShown()
		{
			return draft.Id;
		}

		/// <summary>The draft kept for one of a mod's loot tables, or null.</summary>
		public static LootDraft Kept(string modRoot, string id)
		{
			return modRoot != null && kept.TryGetValue(Key(modRoot, id), out LootDraft found) ? found : null;
		}

		/// <summary>The drafts kept for a mod's loot tables.</summary>
		public static IEnumerable<LootDraft> KeptOf(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot))
			{
				return new List<LootDraft>();
			}
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
		}

		/// <summary>Opens one of a mod's loot tables (its kept draft, else read from its file); one that can't be read is said on the bar instead (null).</summary>
		public static LootScreen Open(StudioApp app, string modRoot, string id)
		{
			LootDraft found = Kept(modRoot, id);
			if (found == null)
			{
				try
				{
					found = LootDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("loot.open_failed", ("table", id), ("why", exception.Message)), true);
					return null;
				}
			}
			LootScreen screen = new LootScreen(found);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Opens one of the game's loot tables as the mod's change of it (kept, saved or new).</summary>
		public static LootScreen Change(StudioApp app, string modRoot, string id)
		{
			LootScreen screen = new LootScreen(Kept(modRoot, id) ?? LootDraft.Change(modRoot, id));
			app?.Show(screen);
			StudioEvents.Raise("loot.game_change", ("table", id));
			return screen;
		}

		/// <summary>Registers Save for tutorials.</summary>
		protected override void Registered(ThemedButton save)
		{
			UiAnchors.Register("loot.save", save);
		}

		/// <summary>Lays out the entries, Try a draw, the store's shelves, who uses it and the checks.</summary>
		protected override void Cards(RectTransform column)
		{
			VerticalLayoutGroup about = WordsUi.Card(column, "About");
			WordsUi.Heading(about.transform, StudioText.Get("loot.section.table"));
			WordsUi.Note(about.transform, StudioText.Get("loot.about"));
			if (draft.Changes != null)
			{
				WordsUi.Note(about.transform, StudioText.Get("loot.changes_game"));
				FlowLayout back = WordsUi.Chips(about.transform, "Put back row");
				WorkbenchUi.Small(back.transform, StudioText.Get("item.put_back"), () =>
				{
					draft.PutBack();
					FillCards();
				}, ButtonKind.Plain, 220f, 40f).name = "Put the game's back";
			}
			EntriesCard(column);
			VerticalLayoutGroup tryCard = WordsUi.Card(column, "Try a draw");
			UiAnchors.Register("loot.try_card", tryCard);
			WordsUi.Heading(tryCard.transform, StudioText.Get("loot.section.try"));
			WordsUi.Note(tryCard.transform, StudioText.Get("loot.try.note", ("times", LootTries.Times)));
			FlowLayout buttons = WordsUi.Chips(tryCard.transform, "Try buttons");
			UiAnchors.Register("loot.try", WorkbenchUi.Small(buttons.transform, StudioText.Get("loot.try.go"), () => Try(seed), ButtonKind.Go, 220f, 42f)).name = "Try a draw";
			WorkbenchUi.Small(buttons.transform, StudioText.Get("loot.try.again"), () => Try(seed + 1), ButtonKind.Plain, 200f, 42f).name = "Another seed";
			tries = (RectTransform)Ui.Column(tryCard.transform, 4f, null, "Draws").transform;
			FillTries();
			VerticalLayoutGroup uses = WordsUi.Card(column, "Who uses it");
			WordsUi.Heading(uses.transform, StudioText.Get("loot.section.uses"));
			List<string> quests = ContentPickers.QuestsUsingTable(draft.ModRoot, draft.Id);
			Ui.Text(uses.transform, quests.Count == 0 ? StudioText.Get("loot.uses_none", ("table", draft.Id)) : StudioText.Get("loot.uses", ("quests", StudioText.List(quests))), WordsUi.TextSize, false, "text").richText = false;
			WordsUi.Note(uses.transform, StudioText.Get("loot.uses_note", ("table", draft.Id)));
			VerticalLayoutGroup card = WordsUi.Card(column, "Checks");
			UiAnchors.Register("loot.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("loot.section.checks"));
			checks = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
		}

		/// <summary>After a change: the checks (the draws shown are of the table before it).</summary>
		protected override void Refresh()
		{
			FillChecks();
		}

		/// <summary>Draws the table twenty times from a seed by the game's LootDraw and shows them, with one draw as a store's shelves; the draws, or null when the game can't draw it (why in DrawProblem).</summary>
		public List<List<LootTable.LootItem>> Try(int from)
		{
			seed = from;
			try
			{
				Drawn = LootTries.Draws(Content, draft, seed);
				DrawProblem = null;
			}
			catch (FormatException exception)
			{
				Drawn = null;
				DrawProblem = exception.Message;
			}
			FillTries();
			StudioEvents.Raise("loot.tried", ("table", draft.Id));
			return Drawn;
		}

		/// <summary>Adds an entry of a kind into a list (null: the table's top) and says so; its path, or null.</summary>
		public List<int> AddEntry(IList<int> into, string kind)
		{
			List<int> made = draft.Add(into, kind);
			if (made != null)
			{
				Say(StudioText.Get("loot.said.added", ("kind", KindName(kind))));
				StudioEvents.Raise("loot.changed", ("part", "entry"));
				FillCards();
			}
			return made;
		}

		private void EntriesCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "What it draws");
			UiAnchors.Register("loot.entries", card);
			WordsUi.Heading(card.transform, StudioText.Get("loot.section.entries"));
			JSONArray top = draft.Entries;
			if (top.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("loot.no_entries"), WordsUi.TextSize, false, "text").name = "No entries";
			}
			for (int i = 0; i < top.Count; i++)
			{
				Entry(card.transform, new List<int> { i }, 0);
			}
			WordsUi.Note(card.transform, StudioText.Get("loot.add_note"));
			Adds(card.transform, null, true);
		}

		private void Adds(Transform parent, IList<int> into, bool anchor)
		{
			FlowLayout adds = WordsUi.Chips(parent, into == null ? "Add at the top" : "Add inside");
			foreach (string kind in LootKinds.All)
			{
				string chosen = kind;
				ThemedButton add = WorkbenchUi.Small(adds.transform, StudioText.Get("loot.add", ("kind", KindName(kind))), () => AddEntry(into, chosen), ButtonKind.Plain, 150f, 38f);
				add.name = "Add " + kind + (into == null ? "" : " inside " + string.Join(".", into));
				if (anchor && kind == LootKinds.Item)
				{
					UiAnchors.Register("loot.add_item", add);
				}
			}
		}

		private void Entry(Transform parent, List<int> path, int depth)
		{
			JSONNode entry = draft.At(path);
			string kind = LootDraft.Kind(entry);
			string parentKind = draft.ParentKind(path);
			VerticalLayoutGroup box = WordsUi.Card(parent, "Entry " + string.Join(".", path));
			box.padding = new RectOffset(16 + depth * 26, 12, 8, 8);
			TextMeshProUGUI words = Ui.Text(box.transform, LootWords.Of(draft.ModRoot, entry, parentKind), WordsUi.TextSize + 1f, true, "text");
			words.richText = false;
			words.name = "Entry words";
			FlowLayout kinds = WordsUi.Chips(box.transform, "Kinds");
			foreach (string other in LootKinds.All)
			{
				string chosen = other;
				WordsUi.Choice(kinds.transform, KindName(other), kind == other, () =>
				{
					if (draft.SetKind(path, chosen))
					{
						FillCards();
					}
				}).name = "Kind " + other;
			}
			FlowLayout row = WordsUi.Chips(box.transform, "Settings");
			if (kind == LootKinds.Item)
			{
				string id = entry.HasKey("id") ? entry["id"].Value : "";
				WorkbenchUi.Small(row.transform, id.Length == 0 ? StudioText.Get("loot.pick_item") : LootTries.ItemName(draft.ModRoot, id), () => ContentPickers.Item(app, draft.ModRoot, picked =>
				{
					if (picked != null && draft.Set(path, "id", new JSONString(picked)))
					{
						Say(StudioText.Get("loot.said.item", ("item", LootTries.ItemName(draft.ModRoot, picked))));
						StudioEvents.Raise("loot.changed", ("part", "item"));
					}
					FillCards();
				}), ButtonKind.Plain, 200f, 38f).name = "Pick item " + string.Join(".", path);
			}
			if (kind == LootKinds.List)
			{
				string id = entry.HasKey("id") ? entry["id"].Value : "";
				WorkbenchUi.Small(row.transform, id.Length == 0 ? StudioText.Get("loot.pick_table") : id, () => ContentPickers.LootTable(app, draft.ModRoot, picked =>
				{
					if (picked != null && draft.Set(path, "id", new JSONString(picked)))
					{
						Say(StudioText.Get("loot.said.table", ("table", picked)));
					}
					FillCards();
				}), ButtonKind.Plain, 200f, 38f).name = "Pick table " + string.Join(".", path);
			}
			NumberField(row.transform, StudioText.Get("loot.quantity"), entry.HasKey("quantity") && entry["quantity"].IsNumber ? entry["quantity"].AsInt.ToString(CultureInfo.InvariantCulture) : "1", text =>
			{
				if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed) && draft.Set(path, "quantity", new JSONNumber(Math.Max(0, typed))))
				{
					Say(StudioText.Get("loot.said.quantity"));
				}
			}, "Quantity " + string.Join(".", path));
			if (parentKind == LootKinds.OneOf)
			{
				NumberField(row.transform, StudioText.Get("loot.slots"), entry.HasKey("slots") && entry["slots"].IsNumber ? entry["slots"].AsInt.ToString(CultureInfo.InvariantCulture) : "1", text =>
				{
					if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed) && draft.Set(path, "slots", typed == 1 ? null : new JSONNumber(Math.Max(0, typed))))
					{
						Say(StudioText.Get("loot.said.slots"));
					}
				}, "Slots " + string.Join(".", path));
			}
			if (parentKind == LootKinds.AnyOf)
			{
				NumberField(row.transform, StudioText.Get("loot.chance"), entry.HasKey("chance") && entry["chance"].IsNumber ? Math.Round(entry["chance"].AsDouble * 100.0).ToString(CultureInfo.InvariantCulture) : "100", text =>
				{
					if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double typed))
					{
						double chance = Math.Max(0.0, Math.Min(100.0, typed)) / 100.0;
						if (draft.Set(path, "chance", Math.Abs(chance - 1.0) < 0.0000001 ? null : new JSONNumber(Math.Round(chance, 4))))
						{
							Say(StudioText.Get("loot.said.chance"));
						}
					}
				}, "Chance " + string.Join(".", path));
			}
			WorkbenchUi.Small(row.transform, StudioText.Get("loot.up"), () =>
			{
				if (draft.Move(path, -1))
				{
					FillCards();
				}
			}, ButtonKind.Plain, 90f, 36f).name = "Up " + string.Join(".", path);
			WorkbenchUi.Small(row.transform, StudioText.Get("loot.down"), () =>
			{
				if (draft.Move(path, 1))
				{
					FillCards();
				}
			}, ButtonKind.Plain, 90f, 36f).name = "Down " + string.Join(".", path);
			WorkbenchUi.Small(row.transform, StudioText.Get("loot.remove"), () =>
			{
				if (draft.Remove(path))
				{
					Say(StudioText.Get("loot.said.removed"));
					FillCards();
				}
			}, ButtonKind.Plain, 110f, 36f).name = "Remove " + string.Join(".", path);
			if (LootKinds.Holds(kind))
			{
				JSONNode inner = entry.HasKey("items") && entry["items"].IsArray ? entry["items"] : null;
				for (int i = 0; inner != null && i < inner.Count; i++)
				{
					List<int> child = path.ToList();
					child.Add(i);
					Entry(box.transform, child, depth + 1);
				}
				Adds(box.transform, path, false);
			}
		}

		private static void NumberField(Transform parent, string label, string value, Action<string> typed, string name)
		{
			Ui.Text(parent, label, WordsUi.NoteSize + 1f, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			TMP_InputField field = Ui.TextField(parent, "", value, null);
			field.name = name;
			Ui.Size(field, 80f, 38f);
			field.onEndEdit.AddListener(text => typed((text ?? "").Trim()));
		}

		private void FillTries()
		{
			if (tries == null)
			{
				return;
			}
			Clear(tries);
			if (DrawProblem != null)
			{
				Ui.Text(tries, StudioText.Sentence(StudioText.Get("loot.try.cant", ("why", DrawProblem))), WordsUi.TextSize, false, "error").richText = false;
				return;
			}
			if (Drawn == null)
			{
				return;
			}
			Ui.Text(tries, StudioText.Get("loot.try.seed", ("seed", seed)), WordsUi.NoteSize, false, "muted");
			WordsUi.Heading(tries, StudioText.Get("loot.store.heading"));
			WordsUi.Note(tries, StudioText.Get("loot.store.note"));
			FlowLayout shelves = WordsUi.Chips(tries, "Shelves");
			OwnPictures pictures = new OwnPictures(draft.ModRoot, Path.Combine(draft.ModRoot, Art.ArtIcon.Folder, ItemFiles.IconsFolder));
			foreach (LootTable.LootItem item in Drawn[0])
			{
				VerticalLayoutGroup shelf = Ui.Card(shelves.transform, Ui.Pad(8, 8, 8, 8), 4f);
				shelf.name = "Shelf " + item.itemId;
				shelf.childAlignment = TextAnchor.UpperCenter;
				shelf.childForceExpandWidth = false;
				Ui.Size(shelf, ShelfWidth, -1f, 0f);
				string icon = LootTries.Icon(Content, draft.ModRoot, item.itemId);
				ItemDraft own = ItemScreen.Kept(draft.ModRoot, item.itemId);
				ShelfPicture(shelf.transform, (own?.Pictures ?? pictures).Shown(icon));
				TextMeshProUGUI name = Ui.Text(shelf.transform, LootTries.ItemName(draft.ModRoot, item.itemId), WordsUi.NoteSize + 1f, true, "text", TextAlignmentOptions.Center);
				name.richText = false;
				Ui.Size(name, ShelfWidth - 16f);
				int? price = LootTries.Price(Content, draft.ModRoot, item.itemId);
				TextMeshProUGUI cost = Ui.Text(shelf.transform, price.HasValue ? StudioText.Get("loot.store.price", ("count", item.quantity), ("gold", price.Value)) : StudioText.Get("loot.store.not_item", ("count", item.quantity)), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
				cost.richText = false;
				Ui.Size(cost, ShelfWidth - 16f);
			}
			if (Drawn[0].Count == 0)
			{
				WordsUi.Note(shelves.transform, StudioText.Get("loot.store.empty"));
			}
			List<(string item, int draws, int count)> tally = LootTries.Tally(Drawn);
			WordsUi.Heading(tries, StudioText.Get("loot.try.tally"));
			foreach ((string item, int draws, int count) in tally)
			{
				Ui.Text(tries, StudioText.Get("loot.try.tally_line", ("item", LootTries.ItemName(draft.ModRoot, item)), ("draws", draws), ("times", Drawn.Count), ("count", count)), WordsUi.TextSize, false, "text").richText = false;
			}
			WordsUi.Heading(tries, StudioText.Get("loot.try.each"));
			FlowLayout lines = WordsUi.Chips(tries, "Draw lines");
			for (int i = 0; i < Drawn.Count; i++)
			{
				TextMeshProUGUI line = Ui.Text(lines.transform, StudioText.Get("loot.try.line", ("number", i + 1), ("words", LootTries.Words(draft.ModRoot, Drawn[i]))), WordsUi.NoteSize + 1f, false, "text");
				line.richText = false;
				line.name = "Draw " + (i + 1);
				Ui.Size(line, DrawWidth);
			}
		}

		private static void ShelfPicture(Transform parent, Adventures.ShownPicture shown)
		{
			RectTransform holder = Ui.Node("Icon", parent);
			Ui.Size(holder, ShelfIcon, ShelfIcon);
			if (shown == null || shown.First == null)
			{
				return;
			}
			RawImage image = new GameObject("Picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
			RectTransform rect = image.rectTransform;
			rect.SetParent(holder, false);
			rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
			float wide = Mathf.Max(1f, shown.Pixels.x);
			float high = Mathf.Max(1f, shown.Pixels.y);
			float fit = Mathf.Min(ShelfIcon / wide, ShelfIcon / high);
			rect.sizeDelta = new Vector2(wide * fit, high * fit);
			image.texture = shown.First;
			image.uvRect = shown.Part;
			image.raycastTarget = false;
			Adventures.AtlasPictures.Play(image, shown);
		}

		private void FillChecks()
		{
			if (checks == null)
			{
				return;
			}
			Clear(checks);
			Found = LootTries.Problems(Content, draft);
			CheckLines(checks, Found, StudioText.Get("loot.checks.none"));
		}

		/// <summary>A loot entry kind in words.</summary>
		public static string KindName(string kind)
		{
			switch (kind)
			{
				case LootKinds.Item: return StudioText.Get("loot.kind.item");
				case LootKinds.OneOf: return StudioText.Get("loot.kind.one_of");
				case LootKinds.AnyOf: return StudioText.Get("loot.kind.any_of");
				case LootKinds.AllOf: return StudioText.Get("loot.kind.all_of");
				case LootKinds.List: return StudioText.Get("loot.kind.list");
				default: return kind ?? "";
			}
		}

		private static string Key(string modRoot, string id)
		{
			return Path.GetFullPath(modRoot) + "|" + id;
		}
	}

	/// <summary>Loot entries in a modder's words, as the game's parser reads them: an item with how many ("2 × Healing Potion"), its slots in a one of ("3 slots") and its chance in an any of ("a 50% chance"), a one of ("One of these, 1 drawn"), an any of ("Each of these by its chance"), an all of, another table ("What the table lowLoot gives"), and a kind of the mods' as it is.</summary>
	public static class LootWords
	{
		/// <summary>An entry in words (its place in a parent of a kind).</summary>
		public static string Of(string modRoot, JSONNode entry, string parentKind)
		{
			string kind = LootDraft.Kind(entry);
			int quantity = entry != null && entry.HasKey("quantity") && entry["quantity"].IsNumber ? entry["quantity"].AsInt : 1;
			string id = entry != null && entry.HasKey("id") && entry["id"].IsString ? entry["id"].Value : "";
			string said;
			switch (kind)
			{
				case LootKinds.Item: said = id.Length == 0 ? StudioText.Get("loot.words.item_none") : StudioText.Get("loot.words.item", ("count", quantity), ("item", LootTries.ItemName(modRoot, id))); break;
				case LootKinds.List: said = id.Length == 0 ? StudioText.Get("loot.words.list_none") : StudioText.Plural("loot.words.list", quantity, ("table", id)); break;
				case LootKinds.OneOf: said = StudioText.Plural("loot.words.one_of", quantity); break;
				case LootKinds.AnyOf: said = StudioText.Plural("loot.words.any_of", quantity); break;
				case LootKinds.AllOf: said = StudioText.Plural("loot.words.all_of", quantity); break;
				default: said = StudioText.Get("loot.words.other", ("kind", kind ?? "?")); break;
			}
			if (parentKind == LootKinds.OneOf)
			{
				int slots = entry.HasKey("slots") && entry["slots"].IsNumber ? entry["slots"].AsInt : 1;
				said = StudioText.Plural("loot.words.slots", slots, ("words", said));
			}
			if (parentKind == LootKinds.AnyOf)
			{
				double chance = entry.HasKey("chance") && entry["chance"].IsNumber ? entry["chance"].AsDouble : 1.0;
				said = StudioText.Get("loot.words.chance", ("words", said), ("chance", Math.Round(chance * 100.0).ToString(CultureInfo.InvariantCulture)));
			}
			return said;
		}
	}

	/// <summary>Makes a new loot table of a mod's own: its id, and what it starts as: empty (no entries), or a store's shelves (one of, four drawn, nothing in it yet: add the items a store sells). Opened on the loot table screen, not written until saved.</summary>
	public sealed class NewLootDialog : StudioPage
	{
		private readonly string modRoot;

		private string id = "";

		private bool store;

		private StudioApp app;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		/// <summary>The dialog for a mod (a store's shelves to start from when asked).</summary>
		public NewLootDialog(string modRoot, bool store = false)
		{
			this.modRoot = modRoot;
			this.store = store;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("loot.new.title");

		/// <summary>Whether it starts as a store's shelves.</summary>
		public bool Store
		{
			get => store;
			set => store = value;
		}

		private bool example;

		private Examples.ExampleMaking making;

		/// <summary>Whether it is the Example loot table (ExampleThings.Loot: a store's shelves selling the mod's Example item and two of the game's), its usual id typed when none was.</summary>
		public bool Example
		{
			get => example;
			set
			{
				example = value;
				if (value && id.Length == 0)
				{
					Type(Examples.ExampleThings.FreeTable(modRoot, StudioText.Get("examples.loot.name")));
				}
			}
		}

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>Lays out the heading, the id, what it starts as, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("loot.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("loot.new.id"));
			TMP_InputField field = UiAnchors.Register("loot.new.id", Ui.TextField(panel, StudioText.Get("loot.new.id_hint"), id, typed => Type(typed)));
			field.name = "Table id";
			WordsUi.Heading(panel, StudioText.Get("loot.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			WordsUi.Choice(starts.transform, StudioText.Get("loot.new.empty"), !store && !example, () =>
			{
				store = false;
				example = false;
				app.ShowDialog(this);
			}).name = "Empty";
			UiAnchors.Register("loot.new.store", WordsUi.Choice(starts.transform, StudioText.Get("loot.new.store"), store && !example, () =>
			{
				store = true;
				example = false;
				app.ShowDialog(this);
			})).name = "A store's shelves";
			UiAnchors.Register("loot.new.example", WordsUi.Choice(starts.transform, StudioText.Get("examples.new.example"), example, () =>
			{
				Example = true;
				app.ShowDialog(this);
			})).name = "An Example";
			WordsUi.Note(panel, example ? StudioText.Get("loot.new.example_note") : store ? StudioText.Get("loot.new.store_note") : StudioText.Get("loot.new.empty_note"));
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Table problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("loot.new.make", Ui.Button(buttons.transform, making != null && !making.Done ? StudioText.Get("examples.making") : StudioText.Get("loot.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(field);
			Check();
		}

		/// <summary>Sets the id, as typing does.</summary>
		public void Type(string typed)
		{
			id = (typed ?? "").Trim();
			if (making != null && making.Done)
			{
				making = null;
			}
			Check();
		}

		/// <summary>Makes the table (not saved yet; the Example made and saved) and opens it on its screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem();
			if (why != null)
			{
				return why;
			}
			if (example)
			{
				string made = id;
				return Examples.ExampleDialogs.Make(app, this, ref making, () => Examples.ExampleThings.Loot(modRoot, made), () => LootScreen.Open(app, modRoot, made), "loot.made", ("table", made));
			}
			LootDraft draft = LootDraft.New(modRoot, id, store);
			app?.CloseDialog();
			app?.Show(new LootScreen(draft));
			StudioEvents.Raise("loot.made", ("table", id));
			return null;
		}

		private string Problem()
		{
			string key = ItemFiles.TableIdProblem(modRoot, id);
			if (key == null && LootScreen.KeptOf(modRoot).Any(d => d.IsNew && d.Id == id))
			{
				key = "loot.new.id_taken";
			}
			switch (key)
			{
				case null: return null;
				case "loot.new.id_empty": return StudioText.Get("loot.new.id_empty");
				case "loot.new.id_letters": return StudioText.Get("loot.new.id_letters");
				case "loot.new.id_game": return StudioText.Get("loot.new.id_game");
				default: return StudioText.Get("loot.new.id_taken");
			}
		}

		private void Check()
		{
			string why = making != null && making.Done && making.Problem != null ? making.Problem : Problem();
			if (problem != null)
			{
				problem.text = why == null ? "" : StudioText.Sentence(why);
			}
			if (make != null)
			{
				make.interactable = why == null;
			}
		}
	}
}
