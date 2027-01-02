using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Game;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Adventures;
using Lokr.Studio.Maps;
using UnityEngine;

namespace Lokr.Studio.Battlefields
{
	/// <summary>Where a mod's battlefields are, as the game finds them: a folder assets/templates/&lt;name&gt;/ with a board.json (ModAssets.BoardFile), at the mod's root or in a package; the folder's name is the battlefield's (the encounter id a quest names).</summary>
	public static class BattlefieldFiles
	{
		/// <summary>The folder, under the mod's assets, a battlefield's folder goes in (the game's templates bundle's name).</summary>
		public const string Folder = "templates";

		/// <summary>The mod's battlefields, by name, in name order.</summary>
		public static List<ModContentFile> Of(string modRoot)
		{
			List<ModContentFile> found = new List<ModContentFile>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return found;
			}
			foreach (string folder in ModFolders.In(modRoot, Path.Combine(ModFolders.Assets, Folder)))
			{
				foreach (string file in Directory.GetFiles(folder, ModAssets.BoardFile, SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
				{
					string id = Path.GetFileName(Path.GetDirectoryName(file));
					if (!found.Any(f => f.Id == id))
					{
						found.Add(new ModContentFile { Id = id, Path = Path.GetFullPath(file) });
					}
				}
			}
			return found.OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
		}

		/// <summary>The folder of one of the mod's battlefields: the one it has, else assets/templates/&lt;name&gt;/ at its root.</summary>
		public static string FolderOf(string modRoot, string id)
		{
			string file = Of(modRoot).FirstOrDefault(f => f.Id == id)?.Path;
			return file != null ? Path.GetDirectoryName(file) : Path.Combine(modRoot, ModFolders.Assets, Folder, id);
		}

		/// <summary>Whether a name is taken by a folder of the mod's templates (one folder is one battlefield).</summary>
		public static bool Taken(string modRoot, string id)
		{
			return !string.IsNullOrEmpty(modRoot) && ModFolders.In(modRoot, Path.Combine(ModFolders.Assets, Folder)).Any(folder => Directory.GetDirectories(folder).Any(d => string.Equals(Path.GetFileName(d), id, StringComparison.OrdinalIgnoreCase)));
		}
	}

	/// <summary>How a new battlefield starts.</summary>
	public enum NewBattlefield
	{
		/// <summary>Plain ground of its own, 12 by 8 hexes, every hex walkable, the party's four places and nothing else on it.</summary>
		Empty,

		/// <summary>A copy of a game battlefield: the game's own export of it, its art read from the player's copy of the game.</summary>
		Copy,

		/// <summary>On a game battlefield's art: its look (art, props, size, named positions) kept, its board copied to paint on, its party's places kept, the fight yours.</summary>
		OnGameArt
	}

	/// <summary>One of a mod's battlefields being changed on the battlefield screen (assets/templates/&lt;name&gt;/board.json and its pictures), held as a JSON tree so every setting the screen doesn't know is kept (reads guarded with HasKey: IronJSON makes a key it is asked for); its scenery and groups held as a map's pieces in memory (Host, MapDraft.InFolder: the map screen's steps, pictures and Undo), the rest of board.json kept among that map's others, so every change of either is one step of the same Undo. What it means is the game's own: its stage is built by ModBoards.Build, its checks are ModBoards.Check. Save writes board.json and the pictures read this session into its folder, whole or not at all, and raises the mod's gameApi to 3.32 when it uses scenery or parallax.</summary>
	public sealed class BattlefieldDraft
	{
		/// <summary>The key of the host map's others that holds board.json's settings but its scenery and groups.</summary>
		public const string Key = "battlefield";

		/// <summary>The content API a battlefield's scenery and parallax need (board.json's "scenery", "groups" and "parallax", 3.32).</summary>
		public const int SceneryMinor = 32;

		/// <summary>An Empty battlefield's width in hexes.</summary>
		public const int EmptyWidth = 12;

		/// <summary>An Empty battlefield's height in hexes.</summary>
		public const int EmptyHeight = 8;

		/// <summary>The hero spawns' kind in a variant.</summary>
		public const string Heroes = "heroes";

		/// <summary>The enemy spawns' kind in a variant.</summary>
		public const string Enemies = "enemies";

		/// <summary>The props' list in a variant.</summary>
		public const string Objects = "objects";

		/// <summary>The settings board.json writes first, in the game's order (ModBoards.Keys).</summary>
		public static IReadOnlyList<string> Order => ModBoards.Keys;

		private string restText;

		private JSONNode rest;

		private MapPictures pictures;

		private BattlefieldDraft(MapDraft host, string id)
		{
			Host = host;
			Id = id;
			Host.OtherPictures = OtherPicturesUsed;
		}

		/// <summary>The map its scenery and groups are held on (its folder the battlefield's, so pictures are found there first, as the game finds them), which keeps the rest of board.json among its others.</summary>
		public MapDraft Host { get; }

		/// <summary>Its name: its folder's, which quests and encounters name it by.</summary>
		public string Id { get; }

		/// <summary>The mod's folder.</summary>
		public string ModRoot => Host.ModRoot;

		/// <summary>Its folder (board.json and its pictures).</summary>
		public string FolderPath => Host.FolderPath;

		/// <summary>Its file.</summary>
		public string FilePath => Path.Combine(FolderPath, ModAssets.BoardFile);

		/// <summary>Whether it was made here and never saved.</summary>
		public bool IsNew => Host.IsNew;

		/// <summary>Whether it differs from what was last saved.</summary>
		public bool Unsaved => Host.Unsaved;

		/// <summary>Whether Undo has a change to go back.</summary>
		public bool CanUndo => Host.CanUndo;

		/// <summary>Whether Redo has a change undone to do again.</summary>
		public bool CanRedo => Host.CanRedo;

		/// <summary>Called after every change, Undo and Redo.</summary>
		public event Action Changed
		{
			add => Host.Changed += value;
			remove => Host.Changed -= value;
		}

		/// <summary>The pictures its stage is drawn with (a picture read this session first, then as the game finds them), made when first asked for; Forget lets them go.</summary>
		public MapPictures Pictures => pictures ?? (pictures = new MapPictures(Host));

		/// <summary>Lets the pictures made for its stage go (leaving the screen).</summary>
		public void Forget()
		{
			pictures?.Dispose();
			pictures = null;
		}

		/// <summary>board.json's settings but its scenery and groups, as they are now (a tree kept by the draft: change it only through Change).</summary>
		public JSONNode Rest
		{
			get
			{
				string text = Host.Map.others.FirstOrDefault(o => o.Key == Key).Value ?? "{}";
				if (rest == null || text != restText)
				{
					rest = JSONNode.Parse(text);
					if (rest == null || !rest.IsObject)
					{
						rest = new JSONObject();
					}
					restText = text;
				}
				return rest;
			}
		}

		/// <summary>One of the mod's battlefields read from its board.json (comments allowed); throws FormatException when it isn't a JSON object.</summary>
		public static BattlefieldDraft Open(string modRoot, string id)
		{
			string folder = BattlefieldFiles.FolderOf(modRoot, id);
			return Held(modRoot, id, folder, File.ReadAllText(Path.Combine(folder, ModAssets.BoardFile)), false);
		}

		/// <summary>A draft of a battlefield from its text in a mod's folder (a new one, not written until saved, or one read elsewhere); throws FormatException when it isn't a JSON object.</summary>
		public static BattlefieldDraft FromText(string modRoot, string id, string text, bool isNew)
		{
			return Held(modRoot, id, BattlefieldFiles.FolderOf(modRoot, id), text, isNew);
		}

		/// <summary>A new battlefield of the mod's own (not written until saved): Empty, a copy of a game battlefield, or on a game battlefield's art (game names it); throws ArgumentException for a game battlefield the game hasn't.</summary>
		public static BattlefieldDraft New(string modRoot, string id, NewBattlefield kind, string game = null)
		{
			return FromText(modRoot, id, NewText(kind, game), true);
		}

		/// <summary>A new battlefield's board.json text (NewBattlefield).</summary>
		public static string NewText(NewBattlefield kind, string game = null)
		{
			if (kind == NewBattlefield.Empty)
			{
				return Write(EmptySpec());
			}
			GameObject prefab = StageBattlefield.GamePrefab(game);
			if (prefab == null)
			{
				throw new ArgumentException(StudioText.Get("battlefield.stage.no_game", ("battlefield", game ?? "")));
			}
			game = prefab.name;
			EncounterTemplate template = prefab.GetComponent<EncounterTemplate>();
			JSONNode copy = JSONNode.Parse(ModBoards.Write(ModBoards.SpecOf(template, game)));
			if (kind == NewBattlefield.Copy)
			{
				return Write(copy);
			}
			JSONObject spec = new JSONObject();
			spec["base"] = game;
			if (copy.HasKey("boards"))
			{
				spec["boards"] = copy["boards"].Clone();
			}
			JSONObject variant = new JSONObject();
			variant["name"] = "main";
			JSONNode first = copy.HasKey("variants") && copy["variants"].IsArray && copy["variants"].Count > 0 ? copy["variants"][0] : null;
			variant[Heroes] = first != null && first.HasKey(Heroes) ? first[Heroes].Clone() : new JSONArray();
			variant[Enemies] = new JSONArray();
			JSONArray variants = new JSONArray();
			variants.Add(variant);
			spec["variants"] = variants;
			return Write(spec);
		}

		/// <summary>An Empty battlefield: plain ground of its own (no base), EmptyWidth by EmptyHeight hexes all walkable, the camera's start in its middle, and one variant with the party's four places (the legend's first) on its left, as the game's battlefields place theirs, and nothing else.</summary>
		public static JSONNode EmptySpec()
		{
			JSONObject spec = new JSONObject();
			spec["base"] = "";
			JSONObject board = new JSONObject();
			board["width"] = EmptyWidth;
			board["height"] = EmptyHeight;
			JSONArray boards = new JSONArray();
			boards.Add(board);
			spec["boards"] = boards;
			GameObject built = ModBoards.Build(spec, "empty");
			try
			{
				BoardLayout layout = BoardLayout.Of(built.GetComponent<EncounterTemplate>());
				Vector2 middle = layout.CentreOf(new Vector2Int(EmptyWidth / 2 - EmptyHeight / 4, EmptyHeight / 2));
				JSONObject positions = new JSONObject();
				positions["startCameraPos"] = MapDraft.Point(middle);
				spec["positions"] = positions;
				JSONArray heroes = new JSONArray();
				Vector2Int[] places = { new Vector2Int(1, 3), new Vector2Int(0, 3), new Vector2Int(0, 4), new Vector2Int(-1, 4) };
				for (int i = 0; i < places.Length; i++)
				{
					JSONObject hero = new JSONObject();
					hero["position"] = MapDraft.Point(layout.CentreOf(places[i]));
					if (i == 0)
					{
						hero["legend"] = true;
					}
					heroes.Add(hero);
				}
				JSONObject variant = new JSONObject();
				variant["name"] = "main";
				variant[Heroes] = heroes;
				variant[Enemies] = new JSONArray();
				JSONArray variants = new JSONArray();
				variants.Add(variant);
				spec["variants"] = variants;
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(built);
			}
			return spec;
		}

		private static BattlefieldDraft Held(string modRoot, string id, string folder, string text, bool isNew)
		{
			JSONNode read = JSONNode.Parse(JsonText.StripComments(text ?? ""));
			if (read == null || !read.IsObject)
			{
				throw new FormatException(StudioText.Get("battlefield.not_object"));
			}
			JSONNode others = read.Clone();
			others.Remove("scenery");
			others.Remove("groups");
			MapSpec map = new MapSpec
			{
				plain = new JSONBool(true),
				scenery = read.HasKey("scenery") && !read["scenery"].IsNull ? read["scenery"].Clone() : null,
				groups = read.HasKey("groups") && !read["groups"].IsNull ? read["groups"].Clone() : null
			};
			map.others.Add(new KeyValuePair<string, string>(Key, others.ToString()));
			return new BattlefieldDraft(MapDraft.InFolder(modRoot, id, folder, map, isNew), id);
		}

		/// <summary>The whole board.json as it is now: its settings in the game's order, its scenery and groups among them, then the settings the game doesn't read, as they were.</summary>
		public JSONNode Spec()
		{
			JSONNode all = Rest.Clone();
			if (Host.Map.scenery != null)
			{
				all["scenery"] = Host.Map.scenery.Clone();
			}
			if (Host.Map.groups != null)
			{
				all["groups"] = Host.Map.groups.Clone();
			}
			JSONObject ordered = new JSONObject();
			foreach (string key in Order.Where(all.HasKey))
			{
				ordered[key] = all[key];
			}
			foreach (KeyValuePair<string, JSONNode> other in all.Linq.Where(p => !Order.Contains(p.Key)))
			{
				ordered[other.Key] = other.Value;
			}
			return ordered;
		}

		/// <summary>board.json's text as it is now (Write).</summary>
		public string Text()
		{
			return Write(Spec());
		}

		/// <summary>A board.json's text: each setting on a line of its own in the game's order, then the others as they were; lists of boards, floor parts, things and pieces one item a line, each variant's spawns and props one a line, as the game's export writes them.</summary>
		public static string Write(JSONNode spec)
		{
			List<string> parts = new List<string>();
			List<KeyValuePair<string, JSONNode>> pairs = spec.Linq.ToList();
			foreach (KeyValuePair<string, JSONNode> pair in pairs.Where(p => Order.Contains(p.Key)).OrderBy(p => Order.ToList().IndexOf(p.Key)).Concat(pairs.Where(p => !Order.Contains(p.Key))))
			{
				string key = "\t" + JsonText.Quote(pair.Key) + ": ";
				JSONNode value = pair.Value;
				if (pair.Key == "variants" && value.IsArray && value.Count > 0)
				{
					parts.Add(key + "[\n" + string.Join(",\n", value.Children.Select(VariantText)) + "\n\t]");
				}
				else if (value.IsArray && value.Count > 0 && value.Children.Any(c => c.IsObject || c.IsArray))
				{
					parts.Add(key + "[\n" + string.Join(",\n", value.Children.Select(c => "\t\t" + MapSpec.Inline(c))) + "\n\t]");
				}
				else if (pair.Key == "parallax" && value.IsObject && value.Count > 0)
				{
					parts.Add(key + "{\n" + string.Join(",\n", value.Linq.Select(e => "\t\t" + JsonText.Quote(e.Key) + ": " + MapSpec.Inline(e.Value))) + "\n\t}");
				}
				else
				{
					parts.Add(key + MapSpec.Inline(value));
				}
			}
			return "{\n" + string.Join(",\n", parts) + "\n}\n";
		}

		private static string VariantText(JSONNode variant)
		{
			if (variant == null || !variant.IsObject)
			{
				return "\t\t" + MapSpec.Inline(variant);
			}
			List<string> lines = new List<string>();
			foreach (KeyValuePair<string, JSONNode> pair in variant.Linq)
			{
				string key = "\t\t\t" + JsonText.Quote(pair.Key) + ": ";
				if (pair.Value.IsArray && pair.Value.Count > 0)
				{
					lines.Add(key + "[\n" + string.Join(",\n", pair.Value.Children.Select(c => "\t\t\t\t" + MapSpec.Inline(c))) + "\n\t\t\t]");
				}
				else
				{
					lines.Add(key + MapSpec.Inline(pair.Value));
				}
			}
			return "\t\t{\n" + string.Join(",\n", lines) + "\n\t\t}";
		}

		/// <summary>Changes board.json's settings (but its scenery and groups: the host's steps) in place, one step of Undo unless live (a drag after BeginDrag); change gets the tree and says whether it changed anything; whether it did.</summary>
		public bool Change(Func<JSONNode, bool> change, bool live = false)
		{
			return Host.ChangeMap(map =>
			{
				JSONNode tree = Rest.Clone();
				if (!change(tree))
				{
					return false;
				}
				string text = tree.ToString();
				int at = map.others.FindIndex(o => o.Key == Key);
				KeyValuePair<string, string> kept = new KeyValuePair<string, string>(Key, text);
				if (at < 0)
				{
					map.others.Add(kept);
				}
				else
				{
					map.others[at] = kept;
				}
				return true;
			}, live);
		}

		/// <summary>Keeps the battlefield as it is for Undo before a drag (the live changes after it are one step).</summary>
		public void BeginDrag()
		{
			Host.BeginDrag();
		}

		/// <summary>Goes back one change.</summary>
		public bool Undo()
		{
			return Host.Undo();
		}

		/// <summary>Does the last change undone again.</summary>
		public bool Redo()
		{
			return Host.Redo();
		}

		/// <summary>Whether it builds on a game battlefield ("base"), else it is a battlefield of its own.</summary>
		public bool HasBase => Rest.HasKey("base") && Rest["base"].IsString && !string.IsNullOrEmpty(Rest["base"].Value);

		/// <summary>The game battlefield it builds on, or null.</summary>
		public string Base => HasBase ? Rest["base"].Value : null;

		/// <summary>Its background picture's name ("background"), or null.</summary>
		public string Background => Rest.HasKey("background") && Rest["background"].IsString ? Rest["background"].Value : null;

		/// <summary>Its first board ("boards"[0]), or null when it keeps its base's.</summary>
		public JSONNode Board => Rest.HasKey("boards") && Rest["boards"].IsArray && Rest["boards"].Count > 0 && Rest["boards"][0].IsObject ? Rest["boards"][0] : null;

		/// <summary>Whether a hex is listed walkable (true) or blocked (false) on its first board, or null when it isn't listed (the board's default).</summary>
		public bool? Listed(Vector2Int hex)
		{
			JSONNode board = Board;
			if (board == null)
			{
				return null;
			}
			if (Has(board, "blocked", hex))
			{
				return false;
			}
			if (Has(board, "walkable", hex))
			{
				return true;
			}
			return null;
		}

		private static bool Has(JSONNode board, string list, Vector2Int hex)
		{
			return board.HasKey(list) && board[list].IsArray && board[list].Children.Any(c => IsHex(c, hex));
		}

		private static bool IsHex(JSONNode node, Vector2Int hex)
		{
			return node != null && node.IsArray && node.Count == 2 && node[0].AsInt == hex.x && node[1].AsInt == hex.y;
		}

		/// <summary>Marks a hex of its first board walkable or blocked (a battlefield on a base gets its base's board first, then the change), one step of Undo unless live; false when it was so already or it has no board.</summary>
		public bool SetHex(Vector2Int hex, bool walkable, BoardLayout layout, bool live = false)
		{
			if (Listed(hex) == walkable)
			{
				return false;
			}
			return Change(tree =>
			{
				JSONNode board = BoardOf(tree, layout);
				if (board == null)
				{
					return false;
				}
				string into = walkable ? "walkable" : "blocked";
				string from = walkable ? "blocked" : "walkable";
				RemoveHex(board, from, hex);
				if (!board.HasKey(into) || !board[into].IsArray)
				{
					board[into] = new JSONArray();
				}
				board[into].Add(HexNode(hex));
				return true;
			}, live);
		}

		/// <summary>The tree's first board, made from the layout's (its size, every hex listed as the game has it) when the battlefield keeps its base's, or null without either.</summary>
		private static JSONNode BoardOf(JSONNode tree, BoardLayout layout)
		{
			if (tree.HasKey("boards") && tree["boards"].IsArray && tree["boards"].Count > 0 && tree["boards"][0].IsObject)
			{
				return tree["boards"][0];
			}
			if (layout == null)
			{
				return null;
			}
			JSONObject board = new JSONObject();
			board["width"] = layout.width;
			board["height"] = layout.height;
			JSONArray walkable = new JSONArray();
			JSONArray blocked = new JSONArray();
			foreach (BoardLayout.Hex hex in layout.hexes.Where(h => h.listed))
			{
				(hex.walkable ? walkable : blocked).Add(HexNode(hex.hex));
			}
			board["walkable"] = walkable;
			board["blocked"] = blocked;
			if (layout.tags.Count > 0)
			{
				JSONObject tags = new JSONObject();
				foreach (KeyValuePair<string, List<Vector2Int>> tag in layout.tags)
				{
					JSONArray hexes = new JSONArray();
					foreach (Vector2Int hex in tag.Value)
					{
						hexes.Add(HexNode(hex));
					}
					tags[tag.Key] = hexes;
				}
				board["tags"] = tags;
			}
			JSONArray boards = new JSONArray();
			boards.Add(board);
			tree["boards"] = boards;
			return board;
		}

		private static void RemoveHex(JSONNode board, string list, Vector2Int hex)
		{
			if (!board.HasKey(list) || !board[list].IsArray)
			{
				return;
			}
			foreach (JSONNode found in board[list].Children.Where(c => IsHex(c, hex)).ToList())
			{
				board[list].Remove(found);
			}
		}

		/// <summary>A hex as board.json writes it ([q, r]).</summary>
		public static JSONArray HexNode(Vector2Int hex)
		{
			JSONArray node = new JSONArray();
			node.Add(hex.x);
			node.Add(hex.y);
			return node;
		}

		/// <summary>Its first board's tags (named sets of hexes for the encounter's scripts), in order.</summary>
		public List<string> Tags()
		{
			JSONNode board = Board;
			return board != null && board.HasKey("tags") && board["tags"].IsObject ? board["tags"].Linq.Select(p => p.Key).ToList() : new List<string>();
		}

		/// <summary>The hexes a tag names.</summary>
		public List<Vector2Int> Tagged(string tag)
		{
			JSONNode board = Board;
			if (board == null || !board.HasKey("tags") || !board["tags"].IsObject || !board["tags"].HasKey(tag) || !board["tags"][tag].IsArray)
			{
				return new List<Vector2Int>();
			}
			return board["tags"][tag].Children.Where(c => c.IsArray && c.Count == 2).Select(c => new Vector2Int(c[0].AsInt, c[1].AsInt)).ToList();
		}

		/// <summary>Adds a tag under the first free name of a stem (no hexes yet), one step of Undo; its name.</summary>
		public string AddTag(BoardLayout layout, string stem = "tag")
		{
			List<string> taken = Tags();
			string name = Enumerable.Range(1, 999).Select(i => stem + i).First(n => !taken.Contains(n));
			Change(tree =>
			{
				JSONNode board = BoardOf(tree, layout);
				if (board == null)
				{
					return false;
				}
				if (!board.HasKey("tags") || !board["tags"].IsObject)
				{
					board["tags"] = new JSONObject();
				}
				board["tags"][name] = new JSONArray();
				return true;
			});
			return name;
		}

		/// <summary>Puts a hex in a tag or takes it out, one step of Undo unless live; whether it changed.</summary>
		public bool TagHex(string tag, Vector2Int hex, bool on, BoardLayout layout, bool live = false)
		{
			if (Tagged(tag).Contains(hex) == on)
			{
				return false;
			}
			return Change(tree =>
			{
				JSONNode board = BoardOf(tree, layout);
				if (board == null)
				{
					return false;
				}
				if (!board.HasKey("tags") || !board["tags"].IsObject)
				{
					board["tags"] = new JSONObject();
				}
				if (!board["tags"].HasKey(tag) || !board["tags"][tag].IsArray)
				{
					board["tags"][tag] = new JSONArray();
				}
				if (on)
				{
					board["tags"][tag].Add(HexNode(hex));
				}
				else
				{
					RemoveHex(board["tags"], tag, hex);
				}
				return true;
			}, live);
		}

		/// <summary>Gives a tag another name; why not in words, or null.</summary>
		public string RenameTag(string tag, string to)
		{
			to = (to ?? "").Trim();
			if (to == tag)
			{
				return null;
			}
			string why = NameProblem(to, Tags());
			if (why != null)
			{
				return why;
			}
			Change(tree =>
			{
				JSONNode tags = tree["boards"][0]["tags"];
				JSONObject renamed = new JSONObject();
				foreach (KeyValuePair<string, JSONNode> pair in tags.Linq.ToList())
				{
					renamed[pair.Key == tag ? to : pair.Key] = pair.Value;
				}
				tree["boards"][0]["tags"] = renamed;
				return true;
			});
			return null;
		}

		/// <summary>Takes a tag off, one step of Undo.</summary>
		public bool RemoveTag(string tag)
		{
			if (!Tags().Contains(tag))
			{
				return false;
			}
			return Change(tree =>
			{
				JSONNode board = tree["boards"][0];
				board["tags"].Remove(tag);
				if (board["tags"].Count == 0)
				{
					board.Remove("tags");
				}
				return true;
			});
		}

		/// <summary>Why a name can't be a tag's or a named position's (empty, a character other than letters, digits, _ and -, or taken), or null.</summary>
		public static string NameProblem(string name, IEnumerable<string> taken)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return StudioText.Get("battlefield.name.empty");
			}
			if (name.Any(c => !(char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-')))
			{
				return StudioText.Get("battlefield.name.characters", ("name", name));
			}
			if (taken.Contains(name))
			{
				return StudioText.Get("battlefield.name.taken", ("name", name));
			}
			return null;
		}

		/// <summary>The game's floor tiles a floor cell is laid with, by name (the scenario bundle's Game/Map/Tiles, as its manifest names them), sorted.</summary>
		public static List<string> GameFloorTiles()
		{
			GameBundles.Ensure();
			return StageBattlefield.ManifestAssets("scenario").Where(a => a.StartsWith("Assets/Game/Map/Tiles/", StringComparison.OrdinalIgnoreCase) && a.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)).Select(a => Path.GetFileNameWithoutExtension(a)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		/// <summary>The tile or image its floor lays on a cell ("floor"), or null when the cell keeps the base's (or, of its own, is bare).</summary>
		public string FloorOn(Vector2Int cell)
		{
			if (!Rest.HasKey("floor") || !Rest["floor"].IsArray)
			{
				return null;
			}
			foreach (JSONNode part in Rest["floor"].Children.Where(p => p.IsObject && p.HasKey("cells") && p["cells"].IsArray))
			{
				if (part["cells"].Children.Any(c => IsHex(c, cell)))
				{
					return part.HasKey("tile") && part["tile"].IsString ? part["tile"].Value : part.HasKey("image") && part["image"].IsString ? part["image"].Value : null;
				}
			}
			return null;
		}

		/// <summary>Lays one of the game's floor tiles on every cell of the floor (the cells given: the floor's own), in place of the tiles laid before (pictures laid on cells kept), one step of Undo; whether it changed. A battlefield of its own has nothing on its floor at first, so a tile laid on some cells meets bare ones and draws its edges; filling it first gives the other tiles a ground to meet.</summary>
		public bool FillFloor(IEnumerable<Vector2Int> cells, string tile)
		{
			List<Vector2Int> all = (cells ?? Enumerable.Empty<Vector2Int>()).Distinct().ToList();
			if (string.IsNullOrEmpty(tile) || all.Count == 0)
			{
				return false;
			}
			return Change(tree =>
			{
				JSONArray floor = new JSONArray();
				HashSet<Vector2Int> pictured = new HashSet<Vector2Int>();
				if (tree.HasKey("floor") && tree["floor"].IsArray)
				{
					foreach (JSONNode part in tree["floor"].Children.Where(p => p.IsObject && p.HasKey("image")))
					{
						floor.Add(part.Clone());
						if (part.HasKey("cells") && part["cells"].IsArray)
						{
							pictured.UnionWith(part["cells"].Children.Where(c => c.IsArray && c.Count == 2).Select(c => new Vector2Int(c[0].AsInt, c[1].AsInt)));
						}
					}
				}
				JSONObject filled = new JSONObject();
				filled["tile"] = tile;
				JSONArray laid = new JSONArray();
				foreach (Vector2Int cell in all.Where(c => !pictured.Contains(c)).OrderBy(c => c.x).ThenByDescending(c => c.y))
				{
					laid.Add(HexNode(cell));
				}
				filled["cells"] = laid;
				floor.Add(filled);
				tree["floor"] = floor;
				return true;
			});
		}

		/// <summary>Lays one of the game's floor tiles on a floor cell (null takes what its floor lays there off: the base's tile again), its part made when the floor has none of that tile, one step of Undo unless live; whether it changed.</summary>
		public bool PaintFloor(Vector2Int cell, string tile, bool live = false)
		{
			if (FloorOn(cell) == tile)
			{
				return false;
			}
			return Change(tree =>
			{
				if (!tree.HasKey("floor") || !tree["floor"].IsArray)
				{
					tree["floor"] = new JSONArray();
				}
				JSONNode floor = tree["floor"];
				foreach (JSONNode part in floor.Children.Where(p => p.IsObject && p.HasKey("cells") && p["cells"].IsArray).ToList())
				{
					foreach (JSONNode found in part["cells"].Children.Where(c => IsHex(c, cell)).ToList())
					{
						part["cells"].Remove(found);
					}
					if (part["cells"].Count == 0)
					{
						floor.Remove(part);
					}
				}
				if (tile != null)
				{
					JSONNode into = floor.Children.FirstOrDefault(p => p.IsObject && p.HasKey("tile") && p["tile"].IsString && p["tile"].Value == tile && !p.HasKey("image"));
					if (into == null)
					{
						into = new JSONObject();
						into["tile"] = tile;
						into["cells"] = new JSONArray();
						floor.Add(into);
					}
					into["cells"].Add(HexNode(cell));
				}
				if (floor.Count == 0)
				{
					tree.Remove("floor");
				}
				return true;
			}, live);
		}

		/// <summary>Its named positions ("positions": the cinematic positions its encounter's steps and scripts name), in order; a battlefield on a base has its base's too (those it doesn't give stay where they are).</summary>
		public List<KeyValuePair<string, Vector2>> Positions()
		{
			return Rest.HasKey("positions") && Rest["positions"].IsObject ? Rest["positions"].Linq.Where(p => Point(p.Value).HasValue).Select(p => new KeyValuePair<string, Vector2>(p.Key, Point(p.Value).Value)).ToList() : new List<KeyValuePair<string, Vector2>>();
		}

		/// <summary>Adds a named position at a place under the first free name of a stem, one step of Undo; its name.</summary>
		public string AddPosition(Vector2 at, IEnumerable<string> taken, string stem = "place")
		{
			HashSet<string> names = new HashSet<string>(Positions().Select(p => p.Key).Concat(taken ?? Enumerable.Empty<string>()), StringComparer.Ordinal);
			string name = Enumerable.Range(1, 999).Select(i => stem + i).First(n => !names.Contains(n));
			SetPosition(name, at);
			return name;
		}

		/// <summary>Sets a named position's place (made when missing; a base's moved), one step of Undo unless live.</summary>
		public bool SetPosition(string name, Vector2 at, bool live = false)
		{
			return Change(tree =>
			{
				if (!tree.HasKey("positions") || !tree["positions"].IsObject)
				{
					tree["positions"] = new JSONObject();
				}
				tree["positions"][name] = MapDraft.Point(at);
				return true;
			}, live);
		}

		/// <summary>Gives a named position another name; why not in words, or null.</summary>
		public string RenamePosition(string name, string to, IEnumerable<string> taken)
		{
			to = (to ?? "").Trim();
			if (to == name)
			{
				return null;
			}
			string why = NameProblem(to, Positions().Select(p => p.Key).Concat(taken ?? Enumerable.Empty<string>()));
			if (why != null)
			{
				return why;
			}
			Change(tree =>
			{
				JSONObject renamed = new JSONObject();
				foreach (KeyValuePair<string, JSONNode> pair in tree["positions"].Linq.ToList())
				{
					renamed[pair.Key == name ? to : pair.Key] = pair.Value;
				}
				tree["positions"] = renamed;
				return true;
			});
			return null;
		}

		/// <summary>Takes a named position off (a base's goes back to where the base has it), one step of Undo.</summary>
		public bool RemovePosition(string name)
		{
			if (!Positions().Any(p => p.Key == name))
			{
				return false;
			}
			return Change(tree =>
			{
				tree["positions"].Remove(name);
				if (tree["positions"].Count == 0)
				{
					tree.Remove("positions");
				}
				return true;
			});
		}

		/// <summary>Its variants' names as the file gives them ("variants"), none when it keeps its base's.</summary>
		public List<string> Variants()
		{
			if (!Rest.HasKey("variants") || !Rest["variants"].IsArray)
			{
				return new List<string>();
			}
			return Rest["variants"].Children.Select((v, i) => v.IsObject && v.HasKey("name") && v["name"].IsString ? v["name"].Value : "variant" + (i + 1)).ToList();
		}

		/// <summary>A variant of the file by index, or null.</summary>
		public JSONNode Variant(int index)
		{
			return Rest.HasKey("variants") && Rest["variants"].IsArray && index >= 0 && index < Rest["variants"].Count && Rest["variants"][index].IsObject ? Rest["variants"][index] : null;
		}

		/// <summary>Makes the file's variants the game's (its base's, as its export writes them) when it keeps its base's, so they can be changed; whether it did (one step of Undo).</summary>
		public bool OwnVariants()
		{
			if (Rest.HasKey("variants") || !HasBase)
			{
				return false;
			}
			GameObject prefab = StageBattlefield.GamePrefab(Base);
			if (prefab == null)
			{
				return false;
			}
			JSONNode copy = JSONNode.Parse(ModBoards.Write(ModBoards.SpecOf(prefab.GetComponent<EncounterTemplate>(), Base)));
			if (!copy.HasKey("variants"))
			{
				return false;
			}
			return Change(tree =>
			{
				tree["variants"] = copy["variants"].Clone();
				return true;
			});
		}

		/// <summary>Adds a variant (the one shown copied, or an empty one with no spawns: its props the base's), one step of Undo; its index.</summary>
		public int AddVariant(int copyOf)
		{
			List<string> names = Variants();
			string name = Enumerable.Range(1, 999).Select(i => "variant" + i).First(n => !names.Contains(n));
			int index = names.Count;
			Change(tree =>
			{
				if (!tree.HasKey("variants") || !tree["variants"].IsArray)
				{
					tree["variants"] = new JSONArray();
				}
				JSONNode made = copyOf >= 0 && copyOf < tree["variants"].Count ? tree["variants"][copyOf].Clone() : new JSONObject();
				made["name"] = name;
				if (!made.HasKey(Heroes))
				{
					made[Heroes] = new JSONArray();
				}
				if (!made.HasKey(Enemies))
				{
					made[Enemies] = new JSONArray();
				}
				tree["variants"].Add(made);
				return true;
			});
			return index;
		}

		/// <summary>Gives a variant another name; why not in words, or null.</summary>
		public string RenameVariant(int index, string to)
		{
			to = (to ?? "").Trim();
			List<string> names = Variants();
			if (index < 0 || index >= names.Count || to == names[index])
			{
				return null;
			}
			string why = NameProblem(to, names);
			if (why != null)
			{
				return why;
			}
			Change(tree =>
			{
				tree["variants"][index]["name"] = to;
				return true;
			});
			return null;
		}

		/// <summary>Takes a variant off (one stays), one step of Undo.</summary>
		public bool RemoveVariant(int index)
		{
			if (Variants().Count < 2 || Variant(index) == null)
			{
				return false;
			}
			return Change(tree =>
			{
				tree["variants"].Remove(index);
				return true;
			});
		}

		/// <summary>A variant's list of a kind (Heroes, Enemies, Objects), none when it has none.</summary>
		public List<JSONNode> Items(int variant, string kind)
		{
			JSONNode shown = Variant(variant);
			return shown != null && shown.HasKey(kind) && shown[kind].IsArray ? shown[kind].Children.ToList() : new List<JSONNode>();
		}

		/// <summary>Whether a variant keeps its base's props (it gives no "objects").</summary>
		public bool KeepsBaseProps(int variant)
		{
			JSONNode shown = Variant(variant);
			return shown != null && HasBase && !shown.HasKey(Objects);
		}

		/// <summary>Makes a variant's props its own (its base's, as the game's export writes them, else none) so they can be changed; whether it did (one step of Undo).</summary>
		public bool OwnProps(int variant)
		{
			JSONNode shown = Variant(variant);
			if (shown == null || shown.HasKey(Objects))
			{
				return false;
			}
			JSONNode props = new JSONArray();
			if (HasBase)
			{
				GameObject prefab = StageBattlefield.GamePrefab(Base);
				if (prefab != null)
				{
					JSONNode copy = JSONNode.Parse(ModBoards.Write(ModBoards.SpecOf(prefab.GetComponent<EncounterTemplate>(), Base)));
					JSONNode first = copy.HasKey("variants") && copy["variants"].IsArray && copy["variants"].Count > 0 ? copy["variants"][0] : null;
					if (first != null && first.HasKey(Objects))
					{
						props = first[Objects].Clone();
					}
				}
			}
			return Change(tree =>
			{
				tree["variants"][variant][Objects] = props;
				return true;
			});
		}

		/// <summary>Adds an item to a variant's list of a kind (a hero's place, an enemy, a prop), one step of Undo; its index, or -1.</summary>
		public int AddItem(int variant, string kind, JSONNode item)
		{
			if (Variant(variant) == null)
			{
				return -1;
			}
			int index = Items(variant, kind).Count;
			bool done = Change(tree =>
			{
				JSONNode shown = tree["variants"][variant];
				if (!shown.HasKey(kind) || !shown[kind].IsArray)
				{
					shown[kind] = new JSONArray();
				}
				shown[kind].Add(item);
				return true;
			});
			return done ? index : -1;
		}

		/// <summary>Changes an item of a variant's list in place (change says whether it changed), one step of Undo unless live; whether it did.</summary>
		public bool ChangeItem(int variant, string kind, int index, Func<JSONNode, bool> change, bool live = false)
		{
			if (index < 0 || index >= Items(variant, kind).Count)
			{
				return false;
			}
			return Change(tree => change(tree["variants"][variant][kind][index]), live);
		}

		/// <summary>Takes an item off a variant's list, one step of Undo.</summary>
		public bool RemoveItem(int variant, string kind, int index)
		{
			if (index < 0 || index >= Items(variant, kind).Count)
			{
				return false;
			}
			return Change(tree =>
			{
				tree["variants"][variant][kind].Remove(index);
				return true;
			});
		}

		/// <summary>An item's place in the battlefield's units (its "position"), or null.</summary>
		public static Vector2? Point(JSONNode node)
		{
			if (node != null && node.IsObject)
			{
				node = node.HasKey("position") ? node["position"] : null;
			}
			if (node == null || !node.IsArray || node.Count != 2 || !node[0].IsNumber || !node[1].IsNumber)
			{
				return null;
			}
			return new Vector2(node[0].AsFloat, node[1].AsFloat);
		}

		/// <summary>Moves an item of a variant to a place, one step of Undo unless live.</summary>
		public bool MoveItem(int variant, string kind, int index, Vector2 at, bool live = false)
		{
			return ChangeItem(variant, kind, index, item =>
			{
				item["position"] = MapDraft.Point(at);
				return true;
			}, live);
		}

		/// <summary>Builds it on a game battlefield's art (its size, props and named positions), keeping its own board, spawns and scenery; none (null) makes it a battlefield of its own, its size its board's. One step of Undo.</summary>
		public bool SetBase(string game, BoardLayout layout)
		{
			if ((game ?? "") == (Base ?? ""))
			{
				return false;
			}
			return Change(tree =>
			{
				BoardOf(tree, layout);
				tree["base"] = game ?? "";
				return true;
			});
		}

		/// <summary>Gives it a picture of the modder's as its ground ("background": in place of the base's art, over the same area; a battlefield of its own, over its board), read this session and written into its folder on Save, one step of Undo; its name, or null.</summary>
		public string SetBackground(AtlasArt art, string stem)
		{
			return Host.AddPicture(art, stem, (map, name) => SetRest(map, tree =>
			{
				tree["background"] = name;
				return true;
			}));
		}

		/// <summary>Takes its own ground picture off (the base's art again, or the plain ground), one step of Undo.</summary>
		public bool ClearBackground()
		{
			if (Background == null)
			{
				return false;
			}
			return Change(tree =>
			{
				tree.Remove("background");
				tree.Remove("pixelsPerUnit");
				return true;
			});
		}

		/// <summary>Adds a prop drawn from a picture of the modder's (read this session, written into its folder on Save) at a place in a variant, one step of Undo; the picture's name, or null.</summary>
		public string AddImageProp(int variant, AtlasArt art, string stem, Vector2 at)
		{
			if (Variant(variant) == null)
			{
				return null;
			}
			return Host.AddPicture(art, stem, (map, name) => SetRest(map, tree =>
			{
				JSONNode shown = tree["variants"][variant];
				if (!shown.HasKey(Objects) || !shown[Objects].IsArray)
				{
					shown[Objects] = new JSONArray();
				}
				JSONObject prop = new JSONObject();
				prop["image"] = name;
				prop["position"] = MapDraft.Point(at);
				shown[Objects].Add(prop);
				return true;
			}));
		}

		/// <summary>Its parallax as the file gives it: "none", an object of edges, or null (its base's, or none for one of its own).</summary>
		public JSONNode Parallax => Rest.HasKey("parallax") && !Rest["parallax"].IsNull ? Rest["parallax"] : null;

		/// <summary>A piece of a parallax edge by slot (0 at the left end, 1 at the right), or null.</summary>
		public JSONNode EdgePiece(string edge, int slot)
		{
			JSONNode parallax = Parallax;
			return parallax != null && parallax.IsObject && parallax.HasKey(edge) && parallax[edge].IsArray && slot < parallax[edge].Count && parallax[edge][slot] != null && parallax[edge][slot].IsObject ? parallax[edge][slot] : null;
		}

		/// <summary>Sets the parallax: "none" (none at all), null (its base's, or none), or its own edges (an empty object to start from), one step of Undo.</summary>
		public bool SetParallax(JSONNode parallax)
		{
			return Change(tree =>
			{
				if (parallax == null)
				{
					if (!tree.HasKey("parallax"))
					{
						return false;
					}
					tree.Remove("parallax");
					return true;
				}
				tree["parallax"] = parallax;
				return true;
			});
		}

		/// <summary>Puts a picture of the modder's (read this session, written into its folder on Save) on a parallax edge's slot, its parallax made its own when it wasn't, one step of Undo; the picture's name, or null.</summary>
		public string SetEdgePicture(string edge, int slot, AtlasArt art, string stem)
		{
			return Host.AddPicture(art, stem, (map, name) => SetRest(map, tree =>
			{
				JSONObject piece = new JSONObject();
				piece["picture"] = name;
				PutEdge(tree, edge, slot, piece);
				return true;
			}));
		}

		/// <summary>Changes a parallax edge's piece in place (change says whether it changed), one step of Undo; whether it did.</summary>
		public bool ChangeEdge(string edge, int slot, Func<JSONNode, bool> change)
		{
			if (EdgePiece(edge, slot) == null)
			{
				return false;
			}
			return Change(tree => change(tree["parallax"][edge][slot]));
		}

		/// <summary>Takes a parallax edge's piece off (the edge's list kept as short as it can be), one step of Undo.</summary>
		public bool RemoveEdge(string edge, int slot)
		{
			if (EdgePiece(edge, slot) == null)
			{
				return false;
			}
			return Change(tree =>
			{
				JSONNode list = tree["parallax"][edge];
				list[slot] = JSONNull.CreateOrGet();
				while (list.Count > 0 && (list[list.Count - 1] == null || list[list.Count - 1].IsNull))
				{
					list.Remove(list.Count - 1);
				}
				if (list.Count == 0)
				{
					tree["parallax"].Remove(edge);
				}
				return true;
			});
		}

		private static void PutEdge(JSONNode tree, string edge, int slot, JSONNode piece)
		{
			if (!tree.HasKey("parallax") || !tree["parallax"].IsObject)
			{
				tree["parallax"] = new JSONObject();
			}
			JSONNode parallax = tree["parallax"];
			if (!parallax.HasKey(edge) || !parallax[edge].IsArray)
			{
				parallax[edge] = new JSONArray();
			}
			JSONNode list = parallax[edge];
			while (list.Count <= slot)
			{
				list.Add(JSONNull.CreateOrGet());
			}
			list[slot] = piece;
		}

		/// <summary>Changes the rest of board.json held in a map (inside one of the host's steps).</summary>
		private static bool SetRest(MapSpec map, Func<JSONNode, bool> change)
		{
			int at = map.others.FindIndex(o => o.Key == Key);
			JSONNode tree = JSONNode.Parse(at < 0 ? "{}" : map.others[at].Value) ?? new JSONObject();
			if (!change(tree))
			{
				return false;
			}
			KeyValuePair<string, string> kept = new KeyValuePair<string, string>(Key, tree.ToString());
			if (at < 0)
			{
				map.others.Add(kept);
			}
			else
			{
				map.others[at] = kept;
			}
			return true;
		}

		/// <summary>The picture names board.json uses besides its pieces (its background, its props' and things' looks' images, its parallax edges' pictures).</summary>
		private IEnumerable<string> OtherPicturesUsed()
		{
			JSONNode tree = Rest;
			List<string> names = new List<string>();
			if (Background != null)
			{
				names.Add(Background);
			}
			if (tree.HasKey("variants") && tree["variants"].IsArray)
			{
				foreach (JSONNode variant in tree["variants"].Children.Where(v => v.IsObject && v.HasKey(Objects) && v[Objects].IsArray))
				{
					names.AddRange(variant[Objects].Children.Where(p => p.IsObject && p.HasKey("image") && p["image"].IsString).Select(p => p["image"].Value));
				}
			}
			if (tree.HasKey("things") && tree["things"].IsArray)
			{
				foreach (JSONNode thing in tree["things"].Children.Where(t => t.IsObject && t.HasKey("looks") && t["looks"].IsArray))
				{
					names.AddRange(thing["looks"].Children.Where(l => l.IsObject && l.HasKey("image") && l["image"].IsString).Select(l => l["image"].Value));
				}
			}
			JSONNode parallax = Parallax;
			if (parallax != null && parallax.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> edge in parallax.Linq.Where(e => e.Value.IsArray))
				{
					names.AddRange(edge.Value.Children.Where(p => p != null && p.IsObject && p.HasKey("picture") && p["picture"].IsString).Select(p => p["picture"].Value));
				}
			}
			return names;
		}

		/// <summary>Whether it uses a setting of content API 3.32 (scenery, groups or parallax).</summary>
		public bool UsesSceneryFormat()
		{
			return Host.Map.scenery != null || Host.Map.groups != null || Parallax != null;
		}

		/// <summary>What the game's own checks find in it (ModBoards.Check in a content set that loads the mods, so its effects are found), its pictures read this session found as saved ones would be; none when it builds as the game builds it.</summary>
		public List<string> Problems()
		{
			JSONNode spec = Spec();
			string modsRoot = Path.GetDirectoryName(Path.GetFullPath(ModRoot).TrimEnd(Path.DirectorySeparatorChar));
			StudioContent content = WorkbenchSession.ContentOf(modsRoot, null);
			using (content != null ? content.Use() : null)
			{
				if (!Host.PendingPictures.Any())
				{
					return ModBoards.Check(spec, ModRoot, FolderPath);
				}
				return CheckWithPending(spec);
			}
		}

		/// <summary>ModBoards.Check's two steps (its settings' problems, then what the builder refuses) with the pictures read this session found as the saved ones will be.</summary>
		private List<string> CheckWithPending(JSONNode spec)
		{
			Func<string, string> onDisk = BoardScenery.PictureProblem(FolderPath, ModRoot);
			List<string> problems = ModBoards.Problems(spec, name => Host.PendingPicture(name) != null ? null : onDisk(name));
			GameObject built = null;
			try
			{
				built = ModBoards.Build(spec, "check", name => Pictures.Piece(name), problem =>
				{
					if (!problems.Any(p => problem.EndsWith(p, StringComparison.Ordinal)))
					{
						problems.Add(problem);
					}
				});
			}
			catch (FormatException exception)
			{
				problems.Add(exception.Message);
			}
			finally
			{
				if (built != null)
				{
					UnityEngine.Object.DestroyImmediate(built);
				}
			}
			return problems;
		}

		/// <summary>Writes board.json and the pictures read this session into its folder, whole or not at all (ModChange), and raises the mod's gameApi to 3.32 when it uses scenery or parallax; the files written. Throws what ModChange throws.</summary>
		public List<string> Save()
		{
			string file = FilePath;
			string text = Text();
			List<string> stale = new List<string>();
			List<(string path, byte[] bytes)> files = Host.PictureFiles(stale);
			List<string> writes = files.Select(f => f.path).Concat(new[] { file }).ToList();
			ModChange.Run(writes, stale, ModRoot, change =>
			{
				foreach (string gone in stale)
				{
					change.Delete(gone);
				}
				change.Write(file, text);
				foreach ((string path, byte[] bytes) in files)
				{
					change.WriteBytes(path, bytes);
				}
			});
			Host.MarkSaved();
			NeedsFormatApi();
			StudioEvents.Raise("battlefield.saved", ("battlefield", Id));
			return writes.Concat(stale).ToList();
		}

		/// <summary>Raises the mod's mod.json "gameApi" to 3.32 (never past the game's) when it uses scenery or parallax and the mod names an older version; whether it was raised.</summary>
		public bool NeedsFormatApi()
		{
			if (!UsesSceneryFormat())
			{
				return false;
			}
			ModManifestDraft manifest = ModManifestDraft.Read(ModRoot, out string _);
			int minor = Math.Min(SceneryMinor, ContentApiVersion.Minor);
			if (manifest == null || !manifest.NeedApi(ContentApiVersion.Major, minor))
			{
				return false;
			}
			string why = manifest.Save(ModRoot);
			if (why != null)
			{
				Debug.LogWarning("STUDIO_BATTLEFIELD couldn't raise the gameApi of " + ModRoot + ": " + why);
				return false;
			}
			return true;
		}

		/// <summary>A number as board.json writes it.</summary>
		public static string Number(float value)
		{
			return Math.Round((double)value, 4).ToString(CultureInfo.InvariantCulture);
		}
	}
}
