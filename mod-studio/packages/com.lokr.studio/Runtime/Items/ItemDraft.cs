using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using Lokr.Studio.Drafts;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Items
{
	/// <summary>What using an item does, as the game's items say it: nothing (a key item: no hooks, it only answers dialogs that ask for it), one of the game's behaviours (the hooks of one of its items, with the item's own numbers), or C# hooks of the mod's own.</summary>
	public enum ItemUse
	{
		Key,
		Game,
		CSharp
	}

	/// <summary>One of the game's item behaviours: one of its items that does something when used (a mapUseHandler), with that item's hooks, whether it is used on a hero and its numbers (its parameters), read from the game's items file.</summary>
	public sealed class ItemBehaviour
	{
		/// <summary>The game's item it is.</summary>
		public GameItem Item;

		/// <summary>Its use hook.</summary>
		public string Use => Item.Hook("mapUseHandler");

		/// <summary>Its hook saying whether it can be used on a hero, or null.</summary>
		public string CanUse => Item.Hook("mapCanUseOnTarget");

		/// <summary>Whether the game's item is used on a hero.</summary>
		public bool OnHero => Item.Entry.HasKey("targetUnit") && Item.Entry["targetUnit"].IsBoolean && Item.Entry["targetUnit"].AsBool;

		/// <summary>The game's item's numbers, or null.</summary>
		public JSONNode Parameters => Item.Entry.HasKey("parameters") && Item.Entry["parameters"].IsObject ? Item.Entry["parameters"] : null;

		/// <summary>The game's behaviours: each of its items with a use hook, in its file's order (the game has 14).</summary>
		public static List<ItemBehaviour> All => ItemFiles.Game.Where(i => i.Hook("mapUseHandler") != null).Select(i => new ItemBehaviour { Item = i }).ToList();

		/// <summary>The game's behaviour with these hooks, or null.</summary>
		public static ItemBehaviour Of(string use, string canUse)
		{
			return use == null ? null : All.FirstOrDefault(b => b.Use == use && b.CanUse == canUse);
		}
	}

	/// <summary>One of a mod's own items being changed on its screen, held as the game's items file holds it ({id: {icon, baseCost, autoConsume, targetUnit, parameters, mapUseHandler, mapCanUseOnTarget}}, read by the game's ItemParser; saved into the mod's file holding it, else items/&lt;id&gt;.json, its other items kept): its name and description in each language (ITEM_&lt;id&gt;_NAME and _DESCRIPTION), its icon (empty until one is picked: a picture of the modder's, still or animated, written into art/items/ on Save, or the game's icon of one of its items), its price, what using it does (ItemUse) with its numbers, whether it is used when picked up and whether it is used on a hero. Checked by the game's ItemRules with the content's other items and loot tables (ItemChecks).</summary>
	public sealed class ItemDraft : JsonDraft
	{
		private ItemDraft(string modRoot, string id, JSONNode entry, bool isNew) : base(modRoot, id, entry, new OwnPictures(modRoot, Path.Combine(modRoot, ArtIcon.Folder, ItemFiles.IconsFolder)), isNew)
		{
			Pictures.Sharp = Effects.SharpPixels.ModDefault(modRoot);
			Opened();
		}

		/// <summary>The file it is saved into: the mod's file holding it, else items/&lt;id&gt;.json.</summary>
		public override string FilePath => ItemFiles.ItemPath(ModRoot, Id);

		/// <summary>The name its file goes by in the game's folder load.</summary>
		public string FileName => Path.GetFileNameWithoutExtension(FilePath);

		/// <summary>The game's item this one changes (saved as a patch of only what differs), or null for one of the mod's own.</summary>
		public GameItem Changes => ItemFiles.IsPatch(FilePath) ? ItemFiles.GameItemOf(Id) : null;

		/// <summary>One of the game's items changed by the mod: as the mod has it already, else the game's (not written until saved).</summary>
		public static ItemDraft Change(string modRoot, string id)
		{
			GameItem theirs = ItemFiles.GameItemOf(id) ?? throw new FormatException("the game has no item " + id);
			return ItemFiles.Items(modRoot).Any(i => i.Id == id) ? Open(modRoot, id) : new ItemDraft(modRoot, id, theirs.Entry.Clone(), true);
		}

		/// <summary>Puts a changed game item's settings back as the game has them, one step of Undo; whether anything changed.</summary>
		public bool PutBack()
		{
			GameItem theirs = Changes;
			return theirs != null && !GamePatch.Same(theirs.Entry, Json) && Change(json =>
			{
				foreach (string key in json.Linq.Select(p => p.Key).ToList())
				{
					json.Remove(key);
				}
				foreach (KeyValuePair<string, JSONNode> pair in theirs.Entry.Linq)
				{
					json[pair.Key] = pair.Value.Clone();
				}
				return true;
			});
		}

		/// <summary>The text key of its name, as the game names it.</summary>
		public string NameKey => "ITEM_" + Id + "_NAME";

		/// <summary>The text key of its description, as the game names it.</summary>
		public string DescriptionKey => "ITEM_" + Id + "_DESCRIPTION";

		/// <summary>Its icon's picture name, or null.</summary>
		public string Icon => Json.HasKey("icon") && Json["icon"].IsString && Json["icon"].Value.Length > 0 ? Json["icon"].Value : null;

		/// <summary>The picture name its own icon goes by.</summary>
		public string OwnIconName => ItemFiles.OwnIconName(Id);

		/// <summary>Its price in gold (baseCost; 0 when it has none).</summary>
		public int Price => Json.HasKey("baseCost") && Json["baseCost"].IsNumber ? Json["baseCost"].AsInt : 0;

		/// <summary>Whether it is used as it is picked up (autoConsume).</summary>
		public bool UsedWhenPickedUp => Json.HasKey("autoConsume") && Json["autoConsume"].IsBoolean && Json["autoConsume"].AsBool;

		/// <summary>Whether it is used on a hero (targetUnit).</summary>
		public bool UsedOnHero => Json.HasKey("targetUnit") && Json["targetUnit"].IsBoolean && Json["targetUnit"].AsBool;

		/// <summary>Its use hook, or null.</summary>
		public string UseHook => Hook("mapUseHandler");

		/// <summary>Its hook saying whether it can be used on a hero, or null.</summary>
		public string CanUseHook => Hook("mapCanUseOnTarget");

		/// <summary>What using it does.</summary>
		public ItemUse Use => UseHook == null && CanUseHook == null ? ItemUse.Key : ItemBehaviour.Of(UseHook, CanUseHook) != null ? ItemUse.Game : ItemUse.CSharp;

		/// <summary>The game's behaviour it has, or null.</summary>
		public ItemBehaviour Behaviour => ItemBehaviour.Of(UseHook, CanUseHook);

		/// <summary>Its numbers (parameters) by name: a number, or the balance config's path it reads ({"config": path}).</summary>
		public List<(string name, double? number, string config)> Parameters
		{
			get
			{
				if (!Json.HasKey("parameters") || !Json["parameters"].IsObject)
				{
					return new List<(string, double?, string)>();
				}
				return Json["parameters"].Linq.Select(p => (p.Key, p.Value.IsNumber ? p.Value.AsDouble : (double?)null, p.Value.IsObject && p.Value.HasKey("config") ? p.Value["config"].Value : null)).ToList();
			}
		}

		/// <summary>One of the mod's own items read from its file; throws FormatException when it isn't there as an object.</summary>
		public static ItemDraft Open(string modRoot, string id)
		{
			string path = ItemFiles.ItemPath(modRoot, id);
			JSONNode root = CharacterJson.Read(File.ReadAllText(path)) ?? throw new FormatException(Path.GetFileName(path) + " isn't JSON");
			if (ItemFiles.IsPatch(path) && ItemFiles.GameItemOf(id) != null && root.IsObject && root.HasKey(id) && root[id].IsObject)
			{
				return new ItemDraft(modRoot, id, GamePatch.Apply(ItemFiles.GameItemOf(id).Entry, root[id]), false);
			}
			if (!root.IsObject || !root.HasKey(id) || !root[id].IsObject)
			{
				throw new FormatException(Path.GetFileName(path) + " has no item " + id);
			}
			return new ItemDraft(modRoot, id, root[id].Clone(), false);
		}

		/// <summary>A new item of the mod's own (not written until saved): a key item with no icon (empty means empty), or working like one of the game's (its hooks, numbers, price and whether it is used on a hero; its icon still empty until picked), its English name given.</summary>
		public static ItemDraft New(string modRoot, string id, string worksLike = null, string name = null)
		{
			JSONObject entry = new JSONObject();
			GameItem like = ItemFiles.GameItemOf(worksLike);
			if (like != null)
			{
				foreach (string key in new[] { "baseCost", "targetUnit", "autoConsume", "parameters", "mapUseHandler", "mapCanUseOnTarget" }.Where(k => like.Entry.HasKey(k)))
				{
					entry[key] = like.Entry[key].Clone();
				}
			}
			ItemDraft draft = new ItemDraft(modRoot, id, entry, true);
			if (!string.IsNullOrWhiteSpace(name))
			{
				draft.SetText(draft.NameKey, TextLanguages.English, name.Trim());
			}
			return draft;
		}

		/// <summary>Its file's text: the mod's file with its entry in (the file's other items kept).</summary>
		public override string FileText()
		{
			JSONNode root = File.Exists(FilePath) ? ItemFiles.ReadFile(FilePath) : null;
			JSONObject file = root != null && root.IsObject ? (JSONObject)root.Clone() : new JSONObject();
			GameItem theirs = Changes;
			file[Id] = theirs != null ? GamePatch.Diff(theirs.Entry, Json) : Json.Clone();
			return CharacterJson.Write(file);
		}

		/// <summary>Gives it an icon by name (one of the game's pictures, or the mod's; null: none), one step of Undo.</summary>
		public bool SetIcon(string icon)
		{
			string now = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
			return Icon != now && Change(json =>
			{
				if (now == null)
				{
					json.Remove("icon");
				}
				else
				{
					json["icon"] = now;
				}
				return true;
			});
		}

		/// <summary>Gives it an icon of its own from the modder's art (still or animated; written as art/items/item_&lt;id&gt; on Save), one step of Undo; its name, or null.</summary>
		public string UseIconPicture(Adventures.AtlasArt art)
		{
			return UsePictureNamed(art, OwnIconName, (json, name) =>
			{
				json["icon"] = name;
				return true;
			});
		}

		/// <summary>Sets its price in gold (0 or more), one step of Undo.</summary>
		public bool SetPrice(int gold)
		{
			int now = Math.Max(0, gold);
			return (!Json.HasKey("baseCost") || Price != now) && Change(json =>
			{
				json["baseCost"] = now;
				return true;
			});
		}

		/// <summary>Sets whether it is used as it is picked up (false takes the setting off), one step of Undo.</summary>
		public bool SetUsedWhenPickedUp(bool on)
		{
			return UsedWhenPickedUp != on && Change(json => Switch(json, "autoConsume", on));
		}

		/// <summary>Sets whether it is used on a hero (false takes the setting off), one step of Undo.</summary>
		public bool SetUsedOnHero(bool on)
		{
			return UsedOnHero != on && Change(json => Switch(json, "targetUnit", on));
		}

		/// <summary>Makes it a key item: no hooks, no numbers, never used when picked up (it only answers dialogs asking for it), one step of Undo.</summary>
		public bool SetKeyItem()
		{
			return Change(json =>
			{
				bool had = false;
				foreach (string key in new[] { "mapUseHandler", "mapCanUseOnTarget", "parameters", "autoConsume", "targetUnit" })
				{
					had |= json.HasKey(key);
					json.Remove(key);
				}
				return had;
			});
		}

		/// <summary>Makes it work as one of the game's items does: that item's hooks, whether it is used on a hero, and its numbers (kept where this item has numbers of the same names), one step of Undo.</summary>
		public bool SetBehaviour(ItemBehaviour behaviour)
		{
			if (behaviour == null)
			{
				return false;
			}
			return Change(json =>
			{
				json.Remove("mapCanUseOnTarget");
				json["mapUseHandler"] = behaviour.Item.Entry["mapUseHandler"].Clone();
				if (behaviour.CanUse != null)
				{
					json["mapCanUseOnTarget"] = behaviour.Item.Entry["mapCanUseOnTarget"].Clone();
				}
				Switch(json, "targetUnit", behaviour.OnHero);
				JSONNode had = json.HasKey("parameters") && json["parameters"].IsObject ? json["parameters"] : null;
				json.Remove("parameters");
				if (behaviour.Parameters != null)
				{
					JSONObject numbers = new JSONObject();
					foreach (KeyValuePair<string, JSONNode> parameter in behaviour.Parameters.Linq)
					{
						numbers[parameter.Key] = had != null && had.HasKey(parameter.Key) ? had[parameter.Key].Clone() : parameter.Value.Clone();
					}
					json["parameters"] = numbers;
				}
				return true;
			});
		}

		/// <summary>Makes it run C# hooks of the mod's own ("Class.Method" of a [ContentHooks] class; the second null: none), one step of Undo.</summary>
		public bool SetCSharp(string use, string canUse)
		{
			string useNow = string.IsNullOrWhiteSpace(use) ? null : use.Trim();
			string canNow = string.IsNullOrWhiteSpace(canUse) ? null : canUse.Trim();
			return Change(json =>
			{
				SetHook(json, "mapUseHandler", useNow ?? UseHook ?? "MyItems.UseIt");
				SetHook(json, "mapCanUseOnTarget", canNow);
				return true;
			});
		}

		/// <summary>Sets one of its numbers (a parameter its hooks read), one step of Undo.</summary>
		public bool SetParameter(string name, double value)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return false;
			}
			return Change(json =>
			{
				if (!json.HasKey("parameters") || !json["parameters"].IsObject)
				{
					json["parameters"] = new JSONObject();
				}
				json["parameters"][name.Trim()] = new JSONNumber(value);
				return true;
			});
		}

		/// <summary>Takes one of its numbers off, one step of Undo.</summary>
		public bool RemoveParameter(string name)
		{
			return Json.HasKey("parameters") && Json["parameters"].IsObject && Json["parameters"].HasKey(name) && Change(json =>
			{
				json["parameters"].Remove(name);
				if (json["parameters"].Count == 0)
				{
					json.Remove("parameters");
				}
				return true;
			});
		}

		/// <summary>The picture names it uses (its icon).</summary>
		public override HashSet<string> PicturesUsed()
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			if (Icon != null)
			{
				used.Add(Icon);
			}
			return used;
		}

		/// <summary>Raises the mod's gameApi to 3.31 when its icon is animated and says it was saved.</summary>
		protected override void AfterSave()
		{
			string disk = Icon != null ? Pictures.OnDisk(Icon) : null;
			if (disk != null && Directory.Exists(disk))
			{
				NeedsApi31(ModRoot);
			}
			StudioEvents.Raise("item.saved", ("item", Id));
		}

		private string Hook(string key)
		{
			return Json.HasKey(key) && Json[key].IsObject && Json[key].HasKey("hook") && Json[key]["hook"].IsString ? Json[key]["hook"].Value : null;
		}

		private static void SetHook(JSONNode json, string key, string hook)
		{
			if (hook == null)
			{
				json.Remove(key);
				return;
			}
			JSONObject value = new JSONObject();
			value["hook"] = hook;
			json[key] = value;
		}

		private static bool Switch(JSONNode json, string key, bool on)
		{
			bool had = json.HasKey(key);
			if (on)
			{
				json[key] = new JSONBool(true);
				return true;
			}
			json.Remove(key);
			return had;
		}
	}

	/// <summary>An item checked by the game's own rules, never a copy of them (ItemRules.CheckFiles: the content's items and loot tables as the game loads them, the draft's file in its place as Save would write it), its pictures found as the game finds them (and those read this session), the hooks in the game's and the mods' C#; only what is about this item (and its file) is kept.</summary>
	public static class ItemChecks
	{
		/// <summary>What the game's rules find in an item, errors first (in the game's words).</summary>
		public static List<(bool error, string text)> Problems(StudioContent content, ItemDraft draft)
		{
			using (Use(content))
			{
				ItemRules.Facts facts = Facts(draft.Pictures);
				List<(string file, JSONNode json, string problem)> items = ItemRules.ItemFiles();
				string text = draft.FileText();
				GameItem theirs = draft.Changes;
				string name = theirs?.File ?? draft.FileName;
				int at = items.FindIndex(f => string.Equals(f.file, name, StringComparison.Ordinal));
				JSONNode held = CharacterJson.Read(text);
				if (theirs != null && at >= 0 && items[at].json != null)
				{
					held = items[at].json.Clone();
					held[draft.Id] = draft.Json.Clone();
				}
				(string, JSONNode, string) mine = (name, held, null);
				if (at >= 0)
				{
					items[at] = mine;
				}
				else
				{
					items.Add(mine);
				}
				List<ItemRules.Problem> found = ItemRules.CheckFiles(items, ItemRules.LootFiles(), facts);
				return found.Where(p => p.where == "item " + draft.Id || theirs == null && p.where == draft.FileName).OrderBy(p => p.serious ? 0 : 1).Select(p => (p.serious, p.text)).ToList();
			}
		}

		/// <summary>The game's facts on the content in use (its hooks, items, tables, entry types; units left unread), with the pictures read this session and in a draft's folder counted as there.</summary>
		public static ItemRules.Facts Facts(OwnPictures pictures)
		{
			ItemRules.Facts facts = ItemRules.GameFacts(readUnits: false);
			Func<string, bool> exists = facts.pictureExists;
			Func<string, string> problem = facts.pictureProblem;
			facts.pictureExists = name => pictures != null && pictures.Exists(name) || exists != null && exists(name);
			facts.pictureProblem = name => pictures != null && pictures.Pending(name) != null ? null : pictures?.Problem(name) ?? problem?.Invoke(name);
			return facts;
		}

		/// <summary>Makes a content the one the game's code reads until disposed (null: the game's content alone).</summary>
		public static IDisposable Use(StudioContent content)
		{
			return content != null ? content.Use() : ContentSet.Use(StudioContent.Game);
		}
	}
}
