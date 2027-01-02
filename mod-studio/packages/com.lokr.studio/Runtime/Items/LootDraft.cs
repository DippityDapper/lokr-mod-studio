using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Metagame;
using Ironhide.Legends.Model.Metagame.Map.Loot;
using Lokr.Studio.Characters;
using Lokr.Studio.Drafts;

namespace Lokr.Studio.Items
{
	/// <summary>The kinds of loot entry the game's parser reads (LootTableParser): an item (or a unit in a recruit table), another table (itemList), one of (oneOf: one drawn by its slots), any of (anyOf: each by its chance), all of (allOf).</summary>
	public static class LootKinds
	{
		public const string Item = "item";

		public const string List = "itemList";

		public const string OneOf = "oneOf";

		public const string AnyOf = "anyOf";

		public const string AllOf = "allOf";

		/// <summary>The kinds in the order the screen offers them.</summary>
		public static readonly string[] All = { Item, OneOf, AnyOf, AllOf, List };

		/// <summary>Whether a kind holds entries of its own.</summary>
		public static bool Holds(string kind)
		{
			return kind == OneOf || kind == AnyOf || kind == AllOf;
		}
	}

	/// <summary>One of a mod's own loot tables being changed on its screen, held as the game's loot tables file holds it ({"id", "items": [entries]}, read by the game's LootTableParser; saved into the mod's file holding it, else loottables/&lt;id&gt;.json, its other tables kept): an entry tree (an item, one of, any of, all of, another table) each with how many, its slots in a one of and its chance in an any of, said in words; drawn by the game's own LootDraw (Try a draw ×20, as a store's shelves), checked by the game's ItemRules. A path names an entry: its places in the lists from the table's top (items[2].items[0] is [2, 0]).</summary>
	public sealed class LootDraft : JsonDraft
	{
		private LootDraft(string modRoot, string id, JSONNode table, bool isNew) : base(modRoot, id, table, new OwnPictures(modRoot, null), isNew)
		{
			Opened();
		}

		/// <summary>The file it is saved into: the mod's file holding it, else loottables/&lt;id&gt;.json.</summary>
		public override string FilePath => ItemFiles.TablePath(ModRoot, Id);

		/// <summary>The name its file goes by in the game's folder load.</summary>
		public string FileName => Path.GetFileNameWithoutExtension(FilePath);

		/// <summary>The game's table this one changes (saved as a patch of only what differs), or null for one of the mod's own.</summary>
		public JSONNode Changes => ItemFiles.IsPatch(FilePath) ? ItemFiles.GameTable(Id) : null;

		/// <summary>One of the game's loot tables (or stores' shelves) changed by the mod: as the mod has it already, else the game's (not written until saved).</summary>
		public static LootDraft Change(string modRoot, string id)
		{
			JSONNode theirs = ItemFiles.GameTable(id) ?? throw new FormatException("the game has no loot table " + id);
			return ItemFiles.Tables(modRoot).Any(t => t.Id == id) ? Open(modRoot, id) : new LootDraft(modRoot, id, theirs.Clone(), true);
		}

		/// <summary>Puts a changed game table back as the game has it, one step of Undo; whether anything changed.</summary>
		public bool PutBack()
		{
			JSONNode theirs = Changes;
			return theirs != null && !GamePatch.Same(theirs, Json) && Change(json =>
			{
				json["items"] = theirs["items"].Clone();
				return true;
			});
		}

		/// <summary>Its top entries.</summary>
		public JSONArray Entries => Json.HasKey("items") && Json["items"].IsArray ? (JSONArray)Json["items"] : new JSONArray();

		/// <summary>One of the mod's own loot tables read from its file; throws FormatException when it isn't there.</summary>
		public static LootDraft Open(string modRoot, string id)
		{
			string path = ItemFiles.TablePath(modRoot, id);
			JSONNode root = CharacterJson.Read(File.ReadAllText(path)) ?? throw new FormatException(Path.GetFileName(path) + " isn't JSON");
			JSONNode table = root.IsArray ? root.Children.FirstOrDefault(t => t.IsObject && t.HasKey("id") && t["id"].IsString && t["id"].Value == id) : null;
			if (table == null)
			{
				throw new FormatException(Path.GetFileName(path) + " has no loot table " + id);
			}
			return new LootDraft(modRoot, id, ItemFiles.IsPatch(path) && ItemFiles.GameTable(id) != null ? GamePatch.Apply(ItemFiles.GameTable(id), table) : table.Clone(), false);
		}

		/// <summary>A new loot table of the mod's own (not written until saved): empty (no entries: empty means empty), or a store's shelves (one of, four drawn, nothing in it yet).</summary>
		public static LootDraft New(string modRoot, string id, bool store = false)
		{
			JSONObject table = new JSONObject();
			table["id"] = id;
			JSONArray items = new JSONArray();
			if (store)
			{
				items.Add(Made(LootKinds.OneOf, null, 4));
			}
			table["items"] = items;
			return new LootDraft(modRoot, id, table, true);
		}

		/// <summary>Its file's text: the mod's file with its table in (the file's other tables kept, its own in its place).</summary>
		public override string FileText()
		{
			JSONNode root = File.Exists(FilePath) ? ItemFiles.ReadFile(FilePath) : null;
			JSONArray file = new JSONArray();
			bool placed = false;
			JSONNode written = Json;
			if (Changes is JSONNode theirs)
			{
				JSONObject patch = new JSONObject();
				patch["id"] = Id;
				foreach (KeyValuePair<string, JSONNode> pair in GamePatch.Diff(theirs, Json).Linq)
				{
					patch[pair.Key] = pair.Value;
				}
				written = patch;
			}
			if (root != null && root.IsArray)
			{
				foreach (JSONNode table in root.Children)
				{
					if (table.IsObject && table.HasKey("id") && table["id"].IsString && table["id"].Value == Id)
					{
						if (!placed)
						{
							file.Add(written.Clone());
							placed = true;
						}
						continue;
					}
					file.Add(table.Clone());
				}
			}
			if (!placed)
			{
				file.Add(written.Clone());
			}
			return CharacterJson.Write(file);
		}

		/// <summary>The entry at a path, or null.</summary>
		public JSONNode At(IList<int> path)
		{
			return At(Json, path);
		}

		/// <summary>Adds an entry of a kind (an item named so, or another table) into the list a path names (null or empty: the table's top; an entry holding entries: its own), one step of Undo; its path, or null.</summary>
		public List<int> Add(IList<int> into, string kind, string id = null)
		{
			JSONArray list = ListAt(Json, into);
			if (list == null || !LootKinds.All.Contains(kind))
			{
				return null;
			}
			int at = list.Count;
			if (!Change(json =>
			{
				ListAt(json, into).Add(Made(kind, id, 1));
				return true;
			}))
			{
				return null;
			}
			List<int> made = (into ?? new int[0]).ToList();
			made.Add(at);
			return made;
		}

		/// <summary>Takes an entry off, one step of Undo.</summary>
		public bool Remove(IList<int> path)
		{
			if (path == null || path.Count == 0 || At(path) == null)
			{
				return false;
			}
			return Change(json =>
			{
				ListAt(json, path.Take(path.Count - 1).ToList()).Remove(path[path.Count - 1]);
				return true;
			});
		}

		/// <summary>Moves an entry up (-1) or down (1) in its list, one step of Undo.</summary>
		public bool Move(IList<int> path, int by)
		{
			if (path == null || path.Count == 0)
			{
				return false;
			}
			JSONArray list = ListAt(Json, path.Take(path.Count - 1).ToList());
			int from = path[path.Count - 1];
			int to = from + by;
			if (list == null || from < 0 || from >= list.Count || to < 0 || to >= list.Count)
			{
				return false;
			}
			return Change(json =>
			{
				JSONArray held = ListAt(json, path.Take(path.Count - 1).ToList());
				List<JSONNode> items = held.Children.ToList();
				JSONNode moved = items[from];
				items.RemoveAt(from);
				items.Insert(to, moved);
				while (held.Count > 0)
				{
					held.Remove(0);
				}
				foreach (JSONNode item in items)
				{
					held.Add(item);
				}
				return true;
			});
		}

		/// <summary>Sets one of an entry's settings (id, quantity, slots, chance; null takes it off), one step of Undo.</summary>
		public bool Set(IList<int> path, string key, JSONNode value)
		{
			JSONNode entry = At(path);
			if (entry == null)
			{
				return false;
			}
			if (value == null ? !entry.HasKey(key) : entry.HasKey(key) && entry[key].ToString() == value.ToString())
			{
				return false;
			}
			return Change(json =>
			{
				JSONNode held = At(json, path);
				if (value == null)
				{
					held.Remove(key);
				}
				else
				{
					held[key] = value.Clone();
				}
				return true;
			});
		}

		/// <summary>Changes an entry to another kind (an item, one of...), its id and entries kept where the kind has them, one step of Undo.</summary>
		public bool SetKind(IList<int> path, string kind)
		{
			JSONNode entry = At(path);
			if (entry == null || !LootKinds.All.Contains(kind) || Kind(entry) == kind)
			{
				return false;
			}
			return Change(json =>
			{
				JSONNode held = At(json, path);
				held["type"] = kind;
				if (LootKinds.Holds(kind))
				{
					held.Remove("id");
					if (!held.HasKey("items") || !held["items"].IsArray)
					{
						held["items"] = new JSONArray();
					}
				}
				else
				{
					held.Remove("items");
					if (!held.HasKey("id"))
					{
						held["id"] = "";
					}
				}
				return true;
			});
		}

		/// <summary>An entry's kind (its "type"), or null.</summary>
		public static string Kind(JSONNode entry)
		{
			return entry != null && entry.IsObject && entry.HasKey("type") && entry["type"].IsString ? entry["type"].Value : null;
		}

		/// <summary>The kind of the list holding an entry at a path (null at the table's top).</summary>
		public string ParentKind(IList<int> path)
		{
			return path == null || path.Count < 2 ? null : Kind(At(path.Take(path.Count - 1).ToList()));
		}

		/// <summary>A loot table has no pictures of its own.</summary>
		public override HashSet<string> PicturesUsed()
		{
			return new HashSet<string>(StringComparer.Ordinal);
		}

		/// <summary>Says it was saved.</summary>
		protected override void AfterSave()
		{
			StudioEvents.Raise("loot.saved", ("table", Id));
		}

		private static JSONObject Made(string kind, string id, int quantity)
		{
			JSONObject entry = new JSONObject();
			entry["type"] = kind;
			if (LootKinds.Holds(kind))
			{
				entry["quantity"] = quantity;
				entry["items"] = new JSONArray();
			}
			else
			{
				entry["id"] = id ?? "";
				entry["quantity"] = quantity;
			}
			return entry;
		}

		private static JSONNode At(JSONNode table, IList<int> path)
		{
			if (path == null || path.Count == 0)
			{
				return null;
			}
			JSONNode list = table.HasKey("items") ? table["items"] : null;
			JSONNode entry = null;
			foreach (int place in path)
			{
				if (list == null || !list.IsArray || place < 0 || place >= list.Count)
				{
					return null;
				}
				entry = list[place];
				list = entry.IsObject && entry.HasKey("items") ? entry["items"] : null;
			}
			return entry;
		}

		private static JSONArray ListAt(JSONNode table, IList<int> path)
		{
			if (path == null || path.Count == 0)
			{
				if (!table.HasKey("items") || !table["items"].IsArray)
				{
					table["items"] = new JSONArray();
				}
				return (JSONArray)table["items"];
			}
			JSONNode entry = At(table, path);
			if (entry == null || !LootKinds.Holds(Kind(entry)))
			{
				return null;
			}
			if (!entry.HasKey("items") || !entry["items"].IsArray)
			{
				entry["items"] = new JSONArray();
			}
			return (JSONArray)entry["items"];
		}
	}

	/// <summary>A loot table drawn and checked by the game's own code, never a copy of it: LootDraw (its parser and generators, a seeded randomness of its own, the run's untouched) with the tables it includes read from the content (this one as it is now), and ItemRules.CheckLootTable on the content's facts; what it draws said in words with each item's name, and as a store's shelves, each item at its base cost (as the game's stores price their items, StoreContentFromLootTable).</summary>
	public static class LootTries
	{
		/// <summary>How many draws Try a draw makes.</summary>
		public const int Times = 20;

		/// <summary>Draws of a table one after another with one randomness of a seed (LootDraw.Draws), each its items and how many; throws FormatException in the checks' words when it can't be drawn.</summary>
		public static List<List<LootTable.LootItem>> Draws(StudioContent content, LootDraft draft, int seed, int times = Times)
		{
			using (ItemChecks.Use(content))
			{
				ItemRules.Facts facts = ItemRules.GameFacts(readUnits: false);
				return LootDraw.Draws(draft.Json, seed, times, id => id == draft.Id ? draft.Json : facts.table(id));
			}
		}

		/// <summary>What the game's rules find in a table (ItemRules.CheckLootTable on the content's facts, this table counted as there), errors first.</summary>
		public static List<(bool error, string text)> Problems(StudioContent content, LootDraft draft)
		{
			using (ItemChecks.Use(content))
			{
				ItemRules.Facts facts = ItemChecks.Facts(null);
				Func<string, JSONNode> tables = facts.table;
				facts.table = id => id == draft.Id ? draft.Json : tables(id);
				Func<string, bool> items = facts.itemExists;
				facts.itemExists = id => items(id) || ItemScreen.KeptOf(draft.ModRoot).Any(d => d.Id == id);
				facts.unitExists = content != null ? content.HasUnit : (Func<string, bool>)null;
				List<(bool, string)> found = ItemRules.CheckLootTable(draft.Json, facts).OrderBy(p => p.serious ? 0 : 1).Select(p => (p.serious, string.IsNullOrEmpty(p.where) ? p.text : Where(p.where, draft.Id) + p.text)).ToList();
				if (ItemFiles.GameTable(draft.Id) != null)
				{
					found.Insert(0, (true, StudioText.Get("loot.check.game_id", ("table", draft.Id))));
				}
				return found;
			}
		}

		/// <summary>An item's name as the game's text (or the mod's) says it, else its id.</summary>
		public static string ItemName(string modRoot, string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return "";
			}
			ItemDraft kept = ItemScreen.Kept(modRoot, id);
			return kept?.Text("ITEM_" + id + "_NAME", Texts.TextLanguages.English) ?? Texts.ModTexts.Read(modRoot).Get("ITEM_" + id + "_NAME", Texts.TextLanguages.English) ?? MapBuffs.MapBuffIcons.GameText(modRoot, "ITEM_" + id + "_NAME") ?? id;
		}

		/// <summary>A draw in words: each item drawn with how many ("2 × Healing Potion"), or that it drew nothing.</summary>
		public static string Words(string modRoot, List<LootTable.LootItem> drawn)
		{
			if (drawn == null || drawn.Count == 0)
			{
				return StudioText.Get("loot.try.nothing");
			}
			return StudioText.List(drawn.Select(i => StudioText.Get("loot.try.item", ("count", i.quantity), ("item", ItemName(modRoot, i.itemId)))).ToList());
		}

		/// <summary>What draws gave in all: each item, how many draws gave it and how many in all, the most often first.</summary>
		public static List<(string item, int draws, int count)> Tally(List<List<LootTable.LootItem>> draws)
		{
			return draws.SelectMany((d, i) => d.Select(item => (i, item))).GroupBy(p => p.item.itemId).Select(g => (g.Key, g.Select(p => p.i).Distinct().Count(), g.Sum(p => p.item.quantity))).OrderByDescending(t => t.Item2).ThenBy(t => t.Key, StringComparer.Ordinal).ToList();
		}

		/// <summary>An item's base cost as the content's items have it (the draft's own while it is being changed), the price the game's stores ask; null when it isn't an item.</summary>
		public static int? Price(StudioContent content, string modRoot, string id)
		{
			ItemDraft kept = ItemScreen.Kept(modRoot, id);
			if (kept != null)
			{
				return kept.Price;
			}
			using (ItemChecks.Use(content))
			{
				foreach ((string file, JSONNode json, string problem) in ItemRules.ItemFiles().Where(f => f.json != null && f.json.IsObject))
				{
					if (json.HasKey(id) && json[id].IsObject)
					{
						return json[id].HasKey("baseCost") && json[id]["baseCost"].IsNumber ? json[id]["baseCost"].AsInt : 0;
					}
				}
			}
			return null;
		}

		/// <summary>An item's icon's picture name as the content's items have it, or null.</summary>
		public static string Icon(StudioContent content, string modRoot, string id)
		{
			ItemDraft kept = ItemScreen.Kept(modRoot, id);
			if (kept != null)
			{
				return kept.Icon;
			}
			using (ItemChecks.Use(content))
			{
				foreach ((string file, JSONNode json, string problem) in ItemRules.ItemFiles().Where(f => f.json != null && f.json.IsObject))
				{
					if (json.HasKey(id) && json[id].IsObject && json[id].HasKey("icon") && json[id]["icon"].IsString)
					{
						return json[id]["icon"].Value;
					}
				}
			}
			return null;
		}

		/// <summary>The content's items (the game's and the mods'), ids in file order, the mod's own first.</summary>
		public static List<string> ItemIds(StudioContent content, string modRoot)
		{
			List<string> ids = ItemFiles.Items(modRoot).Select(i => i.Id).Concat(ItemScreen.KeptOf(modRoot).Where(d => d.IsNew).Select(d => d.Id)).ToList();
			using (ItemChecks.Use(content))
			{
				foreach ((string file, JSONNode json, string problem) in ItemRules.ItemFiles().Where(f => f.json != null && f.json.IsObject))
				{
					ids.AddRange(json.Linq.Select(p => p.Key).Where(k => k != "$comment"));
				}
			}
			return ids.Distinct().ToList();
		}

		/// <summary>The content's loot tables (the mod's own first, then the game's and other mods'), ids.</summary>
		public static List<string> TableIds(StudioContent content, string modRoot)
		{
			List<string> ids = ItemFiles.Tables(modRoot).Select(t => t.Id).Concat(LootScreen.KeptOf(modRoot).Where(d => d.IsNew).Select(d => d.Id)).ToList();
			using (ItemChecks.Use(content))
			{
				ids.AddRange(ItemRules.TablesById(ItemRules.LootFiles()).Keys);
			}
			return ids.Distinct().ToList();
		}

		private static string Where(string where, string id)
		{
			string prefix = "table " + id;
			string place = where.StartsWith(prefix, StringComparison.Ordinal) ? where.Substring(prefix.Length).Trim() : where;
			if (place.Length == 0)
			{
				return "";
			}
			System.Text.RegularExpressions.MatchCollection found = System.Text.RegularExpressions.Regex.Matches(place, "items\\[(\\d+)\\]");
			if (found.Count > 0)
			{
				place = StudioText.Get("loot.check.entry", ("place", string.Join(".", found.Cast<System.Text.RegularExpressions.Match>().Select(m => (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) + 1).ToString(CultureInfo.InvariantCulture)))));
			}
			return place + ": ";
		}
	}
}
