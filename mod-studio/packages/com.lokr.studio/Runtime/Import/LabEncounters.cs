using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.View.Game;
using KVLib;
using Lokr.Studio.Battlefields;
using Lokr.Studio.Characters;
using Lokr.Studio.Encounters;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio.Import
{
	/// <summary>The prototype Lab's encounter projects (the archived kit's importer, ported: LokrEncounterLab/&lt;id&gt;/ with encounter.json, every schema version, its music/ and localizations/), which the Lab played itself, as the game's own, in the files the battlefield and encounter screens open: a battlefield (assets/templates/&lt;id&gt;/board.json as the battlefield screen writes one, on the Lab's arena: its board made of the Lab's walkable hexes, its hero seats, units, decorations and props, a spawn's rules as the game's spawn gates, its painted floor the battlefield's floor tiles, a combatant above level 1 the unit of its level) and an encounter of that name (encounters/&lt;id&gt;.json as the encounter screen reads one: its weighted variants as spawn groups, one taken by weight each fight, its exploration's pockets as enemy groups asleep until woken, its fight-start music its music, its start cinematic as the game's steps, comments in the encounter's lines with the Lab's translations by their keys, its Play camera bounds its camera). A Lab encounter claiming a game room (locked) becomes a battlefield of the room's name in its place, its weighted variants the battlefield's variants. Units of the pack renamed by the import are named as renamed.</summary>
	public static class LabEncounters
	{
		/// <summary>The Lab's arena when a file names none: the fight tester's empty field.</summary>
		public const string DefaultArena = "fighttesterempty";

		/// <summary>The game's battlefield standing in for the Lab's empty field when the game has none of that name (the moddable game's battlefields leave the fight tester's out): a forest field of the same size, its props taken away.</summary>
		public const string StandIn = "combat_skillTestForest1";

		/// <summary>The folder of the Lab's encounter projects, beside its adventure projects.</summary>
		public const string LabFolder = "LokrEncounterLab";

		/// <summary>The hexes the game pads a room's board with, as columns and rows on each side (EncounterSetup.NewBoard).</summary>
		private const int PadColumns = 4, PadRows = 2;

		/// <summary>The party's most members, each needing a hero seat (the Lab left those beyond its seats out of the fight; the game finds each a seat or logs an error).</summary>
		private const int PartySeats = 4;

		private static Dictionary<string, global::Tilemaps.HexaTile> gameTiles;

		/// <summary>Adds an encounter project's piece to a pack: what it becomes, or why it can't be taken.</summary>
		internal static void Add(ImportPack pack, string folder)
		{
			string id = NameOf(Path.GetFileName(folder));
			ImportItem item = OldPacks.Add(pack, ImportKind.Encounter, id, folder, OldPacks.Files(folder, true).ToArray());
			item.Stem = id;
			string why = Problem(folder, out JSONNode lab);
			if (why == null)
			{
				try
				{
					Convert(lab, id, folder, pack, null);
				}
				catch (FormatException exception)
				{
					why = exception.Message;
				}
			}
			if (why != null)
			{
				item.Problem = why;
				item.Ticked = false;
				return;
			}
			item.Encounters.Add(id);
			item.Owns.Add(EncounterFiles.Folder + "/" + id + ".json");
			item.Owns.Add(BoardFile(id));
			item.Say = (into, notes) =>
			{
				Conversion made = Convert(Read(folder), id, folder, into, n => ImportDecide.Renamed(into, n));
				notes.AddRange(made.notes);
				return made.encounter != null ? StudioText.Get("import.becomes.encounter", ("battlefield", made.board), ("encounter", EncounterFiles.Folder + "/" + made.name + ".json")) : StudioText.Get("import.becomes.battlefield", ("battlefield", made.board));
			};
			item.Fill = output =>
			{
				Conversion made = Convert(Read(folder), id, folder, pack, n => ImportDecide.Renamed(pack, n));
				output.Files[made.board] = (Encoding.UTF8.GetBytes(made.boardJson), item);
				if (made.encounter != null)
				{
					output.Files[EncounterFiles.Folder + "/" + made.name + ".json"] = (Encoding.UTF8.GetBytes(CharacterJson.Write(made.encounter)), item);
				}
				foreach (KeyValuePair<string, byte[]> music in made.music)
				{
					output.Files[music.Key] = (music.Value, item);
				}
				foreach ((string language, string key, string text) in made.texts)
				{
					output.AddText(language, key, text, item);
				}
			};
		}

		/// <summary>The name an encounter project's import gives its encounter and battlefield (a Lab adventure's quest names it by its folder): its folder's id made a legal name (lab_ before one that doesn't start with a letter), with _lab after it when the game has a battlefield or encounter of that name.</summary>
		public static string NameOf(string folderId)
		{
			string id = Legal(folderId);
			return BattlefieldTaken(id) ? id + "_lab" : id;
		}

		/// <summary>The board.json of a battlefield an import makes, relative to the mod.</summary>
		public static string BoardFile(string name)
		{
			return "assets/" + BattlefieldFiles.Folder + "/" + name + "/" + ModAssets.BoardFile;
		}

		/// <summary>The Lab encounter project a Lab adventure's quest names (its folder among the Lab's encounter projects beside the adventure's), or null when there's none.</summary>
		public static string ProjectOf(string adventureFolder, string labEncounterId)
		{
			string labs = Path.GetDirectoryName(Path.GetDirectoryName(adventureFolder));
			if (string.IsNullOrEmpty(labs) || string.IsNullOrEmpty(labEncounterId) || labEncounterId.IndexOfAny(new[] { '/', '\\' }) >= 0 || labEncounterId.Contains(".."))
			{
				return null;
			}
			string project = Path.Combine(labs, LabFolder, labEncounterId);
			return Directory.Exists(project) ? project : null;
		}

		/// <summary>Why a Lab encounter project can't be taken, in words (it has no encounter.json, it can't be read, or it converts to nothing the game fights), or null.</summary>
		public static string Why(string folder)
		{
			string why = Problem(folder, out JSONNode lab);
			if (why != null)
			{
				return why;
			}
			try
			{
				Convert(lab, NameOf(Path.GetFileName(folder)), folder, null, null);
				return null;
			}
			catch (FormatException exception)
			{
				return exception.Message;
			}
		}

		/// <summary>The quest context keys a Lab encounter project's spawns are gated on (none when it can't be read).</summary>
		public static List<string> QuestContextKeys(string folder)
		{
			return Problem(folder, out JSONNode lab) == null ? QuestContextKeys(lab) : new List<string>();
		}

		private static string Problem(string folder, out JSONNode lab)
		{
			string file = Path.Combine(folder, "encounter.json");
			lab = null;
			if (!File.Exists(file))
			{
				return StudioText.Get("import.why.lab_no_encounter");
			}
			lab = Read(folder);
			return CharacterJson.Missing(lab) || !lab.IsObject ? StudioText.Get("import.why.lab_encounter_unreadable") : null;
		}

		private static JSONNode Read(string folder)
		{
			try
			{
				return CharacterJson.Read(LabProjects.Expand(OldPacks.ReadText(Path.Combine(folder, "encounter.json")), LabProjects.Aliases(folder)));
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}

		/// <summary>What an encounter project becomes: the battlefield's file and text, the encounter's name and file (null when nothing of it is the Lab's own), the music files, the translated lines, and what isn't kept, in words.</summary>
		private sealed class Conversion
		{
			public string name;

			public string board;

			public string boardJson;

			public JSONObject encounter;

			public readonly Dictionary<string, byte[]> music = new Dictionary<string, byte[]>(StringComparer.Ordinal);

			public readonly List<(string language, string key, string text)> texts = new List<(string, string, string)>();

			public readonly List<string> notes = new List<string>();
		}

		/// <summary>A Lab row (a combatant, a decoration or a prop): its id, where it stands (null: not placed), and its row.</summary>
		private sealed class Row
		{
			public string id;

			public Vector2Int? cell;

			public JSONNode data;
		}

		/// <summary>A Lab encounter's exploration as the game's: its enemy groups, in order, the encounter's wake range (the Lab's default aggro radius), and the rows asleep in them.</summary>
		private sealed class Exploration
		{
			public int range = EnemyGroup.DefaultWakeRange;

			public readonly List<Group> groups = new List<Group>();

			public readonly HashSet<string> asleep = new HashSet<string>(StringComparer.Ordinal);
		}

		/// <summary>One enemy group of the exploration: its name (its pocket's, or the lone unit's row id), its rows, their own wake ranges (a row woken by its own painted trigger 0), its area (room hexes, [q, r] as board.json lists them), and its pocket's music and cinematic cues (null for none).</summary>
		private sealed class Group
		{
			public string name;

			public readonly List<Row> rows = new List<Row>();

			public readonly Dictionary<string, int> ranges = new Dictionary<string, int>(StringComparer.Ordinal);

			public readonly List<Vector2Int> area = new List<Vector2Int>();

			public string music;

			public string cinematic;
		}

		private static Conversion Convert(JSONNode lab, string id, string folder, ImportPack pack, Func<string, string> rename)
		{
			Conversion made = new Conversion { name = id };
			string arenaName = string.IsNullOrEmpty(lab["template"].Value) ? DefaultArena : lab["template"].Value;
			EncounterTemplate template = GameTemplate(arenaName);
			bool standIn = template == null && string.Equals(arenaName, DefaultArena, StringComparison.OrdinalIgnoreCase);
			if (standIn)
			{
				template = GameTemplate(StandIn);
				made.notes.Add(StudioText.Get("import.note.lab_fight_stand_in", ("arena", DefaultArena), ("standIn", StandIn)));
			}
			if (template == null)
			{
				throw new FormatException(StudioText.Get("import.why.lab_fight_arena", ("arena", arenaName)));
			}
			GameObject arena = template.gameObject;
			bool locked = lab["locked"].AsBool && !string.Equals(arenaName, DefaultArena, StringComparison.OrdinalIgnoreCase);
			if (locked)
			{
				made.name = arena.name;
				made.notes.Add(StudioText.Get("import.note.lab_fight_claims_room", ("room", arena.name)));
			}
			made.board = BoardFile(made.name);
			List<Row> combatants = Rows(lab["combatants"]);
			List<Row> decorations = Rows(lab["decorations"]);
			List<Row> props = Rows(lab["props"]);
			if (combatants.Count == 0 && decorations.Count == 0)
			{
				throw new FormatException(StudioText.Get("import.why.lab_fight_nothing"));
			}
			LevelEditorSave.LevelBoardSave own = template.encounterBkgDefinitions.FirstOrDefault(b => b != null)?.boardMetadata;
			int baseWidth = own != null && own.hexWidth > 0 ? own.hexWidth : 16, baseHeight = own != null && own.hexHeight > 0 ? own.hexHeight : 20;
			List<JSONNode> overrideRows = lab["overrides"].Children.Where(o => o.HasKey("col") && o.HasKey("row") && o.HasKey("walkable")).ToList();
			List<Vector2Int> overrides = overrideRows.Select(o => new Vector2Int(o["col"].AsInt, o["row"].AsInt)).ToList();
			IEnumerable<Vector2Int> used = overrides.Concat(combatants.Concat(decorations).Concat(props).Where(r => r.cell.HasValue).Select(r => r.cell.Value));
			int width = Math.Min(64, Math.Max(baseWidth, used.Select(c => c.x - 2 * PadColumns + 1).DefaultIfEmpty(0).Max()));
			int height = Math.Min(64, Math.Max(baseHeight, used.Select(c => c.y - 2 * PadRows + 1).DefaultIfEmpty(0).Max()));
			LevelEditorSave.LevelBoardSave room = new LevelEditorSave.LevelBoardSave { hexWidth = width, hexHeight = height };
			HexBoard hexes = EncounterSetup.NewBoard(new[] { room }, out List<HexCoord> origins);
			HexCoord origin = origins[0];
			Vector2 Center(Vector2Int cell)
			{
				return hexes.GetHexItem(new OffsetCoord(cell.x, cell.y)).data.position;
			}
			Vector2Int Local(Vector2Int cell)
			{
				HexCoord local = HexCoord.Subtract(hexes.HexGrid.OffsetToCube(new OffsetCoord(cell.x, cell.y)), origin);
				return new Vector2Int(local.q, local.r);
			}
			bool Inside(Vector2Int cell)
			{
				return cell.x >= 0 && cell.y >= 0 && cell.x < width + 2 * PadColumns && cell.y < height + 2 * PadRows;
			}
			foreach (Row row in combatants.Concat(decorations).Concat(props).Where(r => r.cell.HasValue && !Inside(r.cell.Value)).ToList())
			{
				made.notes.Add(StudioText.Get("import.note.lab_fight_off_board", ("row", row.id), ("col", row.cell.Value.x), ("line", row.cell.Value.y)));
				row.cell = null;
			}
			Place(combatants.Where(r => !r.cell.HasValue).ToList(), width, height, hexes);
			Place(decorations.Where(r => !r.cell.HasValue).ToList(), width, height, hexes);
			Dictionary<string, Vector2Int> cells = combatants.Concat(decorations).Where(r => r.cell.HasValue).ToDictionary(r => r.id, r => r.cell.Value);
			bool keepArena = !lab.HasKey("walkableDefault") || lab["walkableDefault"].AsBool;
			Dictionary<Vector2Int, bool> opened = new Dictionary<Vector2Int, bool>();
			foreach (JSONNode cell in overrideRows)
			{
				opened[new Vector2Int(cell["col"].AsInt, cell["row"].AsInt)] = cell["walkable"].AsBool;
			}
			HashSet<Vector2Int> arenaBlocked = new HashSet<Vector2Int>(standIn || own == null ? Enumerable.Empty<Vector2Int>() : own.boardState.Where(c => !c.walkable).Select(c => new Vector2Int(c.coord.q, c.coord.r)));
			bool Open(Vector2Int cell)
			{
				bool inRoom = cell.x >= PadColumns && cell.y >= PadRows && cell.x < width + PadColumns && cell.y < height + PadRows;
				return Inside(cell) && (opened.TryGetValue(cell, out bool walkable) ? walkable : keepArena && (standIn ? inRoom : !arenaBlocked.Contains(Local(cell))));
			}
			List<Row> seats = combatants.Where(r => r.data["source"].Value == "spawn" && r.cell.HasValue).ToList();
			if (seats.Count < PartySeats)
			{
				HashSet<Vector2Int> taken = new HashSet<Vector2Int>(cells.Values);
				Vector2Int first = seats.Count > 0 ? seats[0].cell.Value : new Vector2Int((width + 2 * PadColumns) / 2, (height + 2 * PadRows) / 2);
				int added = 0;
				foreach (Vector2Int cell in Around(first, hexes).Where(c => Open(c) && !taken.Contains(c)).Take(PartySeats - seats.Count).ToList())
				{
					JSONObject seat = new JSONObject();
					seat["side"] = "GoodSide";
					seat["source"] = "spawn";
					Row row = new Row { id = "lab_seat_" + (seats.Count + ++added), cell = cell, data = seat };
					combatants.Add(row);
					cells[row.id] = cell;
					taken.Add(cell);
				}
				if (added > 0)
				{
					made.notes.Add(StudioText.Get("import.note.lab_fight_seats", ("seated", seats.Count), ("added", added)));
				}
			}
			BoardSpec spec = new BoardSpec { baseName = arena.name, variants = new List<BoardSpec.Variant>() };
			BoardSpec.Board board = Walkable(lab, standIn ? null : own, overrideRows, cells.Values, width, height, Local, Inside);
			if (board != null)
			{
				spec.boards = new List<BoardSpec.Board> { board };
			}
			spec.floor = Floor(lab, template, standIn, hexes, made.notes);
			Dictionary<string, JSONNode> variants = lab["variants"].Children.Where(v => !string.IsNullOrEmpty(v["id"].Value)).GroupBy(v => v["id"].Value).ToDictionary(g => g.Key, g => g.First());
			foreach (JSONNode group in lab["variantGroups"].Children)
			{
				if (!string.IsNullOrEmpty(group["id"].Value) && !variants.ContainsKey(group["id"].Value))
				{
					JSONObject migrated = new JSONObject();
					migrated["id"] = group["id"].Value;
					migrated["rules"] = new JSONArray();
					variants[group["id"].Value] = migrated;
				}
			}
			foreach (JSONNode variant in variants.Values)
			{
				MigrateFlatRules(variant);
			}
			Dictionary<string, int> weights = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, JSONNode> variant in variants)
			{
				JSONNode weight = variant.Value["rules"].Children.FirstOrDefault(r => r["type"].Value == "weight");
				if (weight != null && weight["weight"].AsInt > 0)
				{
					weights[variant.Key] = weight["weight"].AsInt;
				}
			}
			foreach (Row row in combatants.Where(r => r.data["source"].Value != "spawn"))
			{
				JSONNode weight = row.data["rules"].Children.FirstOrDefault(r => r["type"].Value == "weight");
				if (weight != null && weight["weight"].AsInt > 0)
				{
					weights[row.id] = weight["weight"].AsInt;
				}
			}
			Dictionary<string, string> next = null;
			string RankOf(Row row)
			{
				string unit = row.data["source"].Value == "character" ? LabProjects.Ids(row.data["projectId"].Value) : row.data["unitId"].Value;
				int level = row.data["level"].AsInt;
				if (level <= 1 || string.IsNullOrEmpty(unit))
				{
					return Renamed(unit, rename);
				}
				next = next ?? NextLevels(pack);
				string rank = unit;
				int at = 1;
				for (; at < level && next.TryGetValue(rank, out string higher); at++)
				{
					rank = higher;
				}
				made.notes.Add(at == level ? StudioText.Get("import.note.lab_fight_level", ("row", row.id), ("level", level), ("rank", rank), ("unit", unit)) : StudioText.Get("import.note.lab_fight_level_last", ("row", row.id), ("level", level), ("rank", rank), ("unit", unit), ("levels", at)));
				return Renamed(rank, rename);
			}
			Dictionary<string, string> ranks = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (Row row in combatants.Concat(decorations).Where(r => r.data["source"].Value != "spawn"))
			{
				ranks[row.id] = RankOf(row);
			}
			string OwnerOf(Row row)
			{
				string variant = VariantOf(row.data);
				return weights.ContainsKey(row.id) ? row.id : variant != null && weights.ContainsKey(variant) ? variant : null;
			}
			Exploration explored = Explore(lab, combatants, ranks, OwnerOf, variants, locked, Open, Local, made.notes);
			List<BoardSpec.Prop> baseProps = null;
			List<BoardSpec.Prop> labProps = Props(props, template, Center, made.notes);
			if (labProps.Count > 0 && !standIn)
			{
				try
				{
					baseProps = ModBoards.SpecOf(template, arena.name).variants.FirstOrDefault()?.objects ?? new List<BoardSpec.Prop>();
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					baseProps = new List<BoardSpec.Prop>();
				}
			}
			List<Row> owned = combatants.Concat(decorations).Where(r => r.cell.HasValue && r.data["source"].Value != "spawn" && OwnerOf(r) != null).ToList();
			string notGroups = locked || weights.Count == 0 ? null : NotGroups(owned, weights.Keys, OwnerOf, ranks);
			bool groups = !locked && weights.Count > 0 && notGroups == null;
			if (notGroups != null)
			{
				made.notes.Add(StudioText.Get("import.note.lab_fight_variants_kept", ("why", notGroups)));
			}
			List<string> owners = weights.Count == 0 || groups ? new List<string> { null } : weights.Keys.ToList();
			foreach (string owner in owners)
			{
				BoardSpec.Variant variant = new BoardSpec.Variant { name = owner ?? "lab", objects = standIn ? labProps : labProps.Count > 0 ? baseProps.Concat(labProps).ToList() : null };
				foreach (Row row in combatants.Concat(decorations).Where(r => r.cell.HasValue))
				{
					string rowOwner = row.data["source"].Value == "spawn" ? null : OwnerOf(row);
					if ((rowOwner != null && rowOwner != owner) || explored.asleep.Contains(row.id))
					{
						continue;
					}
					BoardSpec.Spawn spawn = Spawn(row, decorations.Contains(row), ranks.TryGetValue(row.id, out string rank) ? rank : null, variants, Center(row.cell.Value), owner == owners[0] ? made.notes : null);
					if (spawn == null)
					{
						continue;
					}
					(row.data["source"].Value == "spawn" ? variant.heroes : decorations.Contains(row) ? variant.cinematicUnits : variant.enemies).Add(spawn);
				}
				spec.variants.Add(variant);
			}
			made.boardJson = BattlefieldDraft.Write(JSONNode.Parse(ModBoards.Write(spec)));
			JSONObject encounter = new JSONObject();
			encounter["id"] = made.name;
			if (groups)
			{
				JSONArray spawns = new JSONArray();
				foreach (KeyValuePair<string, int> weight in weights)
				{
					JSONObject group = new JSONObject();
					group["group"] = weight.Key;
					group["weight"] = weight.Value;
					JSONArray members = new JSONArray();
					foreach (Row row in owned.Where(r => OwnerOf(r) == weight.Key))
					{
						members.Add(EncounterSpawn(row, decorations.Contains(row), ranks[row.id], Center(row.cell.Value)));
					}
					group["spawns"] = members;
					spawns.Add(group);
				}
				encounter["spawns"] = spawns;
				made.notes.Add(StudioText.Get("import.note.lab_fight_spawn_groups", ("groups", StudioText.List(weights.Keys))));
			}
			else if (weights.Count > 0)
			{
				JSONObject variant = new JSONObject();
				JSONObject byName = new JSONObject();
				foreach (KeyValuePair<string, int> weight in weights)
				{
					byName[weight.Key] = weight.Value;
				}
				variant["weights"] = byName;
				encounter["variant"] = variant;
			}
			Dictionary<string, Dictionary<string, string>> tables = LabAdventures.Tables(folder);
			Cinematic steps = new Cinematic(made, combatants, cells, Center, tables);
			JSONNode music = Music(lab["music"].Value, made, folder, StudioText.Get("import.note.lab_fight_what_music"), false);
			string start = lab["onStartCinematic"].Value;
			JSONNode cinematic = string.IsNullOrEmpty(start) ? null : lab["cinematics"].Children.FirstOrDefault(c => c["id"].Value == start);
			JSONArray opening = cinematic == null ? null : steps.Steps(cinematic["steps"], StudioText.Get("import.note.lab_fight_what_start"));
			if (cinematic == null && !string.IsNullOrEmpty(start))
			{
				made.notes.Add(StudioText.Get("import.note.lab_fight_start_missing", ("cinematic", start)));
			}
			HashSet<string> played = new HashSet<string>(StringComparer.Ordinal) { start ?? "" };
			if (explored.groups.Count > 0)
			{
				encounter["wakeRange"] = explored.range;
				JSONArray groupsJson = new JSONArray();
				foreach (Group group in explored.groups)
				{
					JSONObject item = new JSONObject();
					item["group"] = group.name;
					JSONArray members = new JSONArray();
					foreach (Row row in group.rows)
					{
						JSONObject spawn = EncounterSpawn(row, false, ranks[row.id], Center(row.cell.Value));
						if (group.ranges.TryGetValue(row.id, out int range))
						{
							spawn["wakeRange"] = range;
						}
						members.Add(spawn);
					}
					item["spawns"] = members;
					if (group.area.Count > 0)
					{
						JSONArray area = new JSONArray();
						foreach (Vector2Int hex in group.area.OrderBy(h => h.y).ThenBy(h => h.x))
						{
							area.Add(BattlefieldDraft.HexNode(hex));
						}
						item["area"] = area;
					}
					JSONArray woke = new JSONArray();
					JSONNode cue = Music(group.music, made, folder, StudioText.Get("import.note.lab_fight_what_pocket_music", ("pocket", group.name)), true);
					if (cue != null)
					{
						woke.Add(cue);
					}
					JSONNode scene = string.IsNullOrEmpty(group.cinematic) ? null : lab["cinematics"].Children.FirstOrDefault(c => c["id"].Value == group.cinematic);
					if (scene != null)
					{
						played.Add(group.cinematic);
						foreach (JSONNode step in steps.Woke(scene["steps"], StudioText.Get("import.note.lab_fight_what_pocket_cinematic", ("pocket", group.name), ("cinematic", group.cinematic)), explored.asleep).Children)
						{
							woke.Add(step);
						}
					}
					else if (!string.IsNullOrEmpty(group.cinematic))
					{
						made.notes.Add(StudioText.Get("import.note.lab_fight_pocket_cinematic_missing", ("pocket", group.name), ("cinematic", group.cinematic)));
					}
					if (woke.Count > 0)
					{
						item["woke"] = woke;
					}
					groupsJson.Add(item);
				}
				encounter["enemyGroups"] = groupsJson;
				made.notes.Add(StudioText.Get("import.note.lab_fight_exploration", ("groups", StudioText.List(explored.groups.Select(g => g.name))), ("range", explored.range)));
			}
			if (music != null)
			{
				if (music.HasKey("PlayMusic"))
				{
					encounter["music"] = music["PlayMusic"].Value;
				}
				else
				{
					encounter["init"] = music;
				}
			}
			if (opening != null)
			{
				JSONObject cinematics = new JSONObject();
				cinematics["OnStart"] = opening;
				encounter["cinematics"] = cinematics;
			}
			int others = lab["cinematics"].Children.Count(c => !played.Contains(c["id"].Value));
			if (others > 0)
			{
				made.notes.Add(StudioText.Get("import.note.lab_fight_cinematics_left", ("count", others)));
			}
			JSONObject camera = Camera(lab, locked, made.notes);
			if (camera != null)
			{
				encounter["camera"] = camera;
			}
			if (!locked && encounter.Count > 1)
			{
				made.encounter = encounter;
			}
			else if (locked && encounter.Count > 1)
			{
				made.notes.Add(StudioText.Get("import.note.lab_fight_room_script"));
				made.texts.Clear();
			}
			return made;
		}

		private static string Renamed(string unit, Func<string, string> rename)
		{
			return rename == null || string.IsNullOrEmpty(unit) ? unit : rename(unit);
		}

		private static string Legal(string folderId)
		{
			string id = ImportScan.ModId(LabProjects.Ids(folderId)).Replace('-', '_').Replace('.', '_');
			return id.Length > 0 && char.IsLetter(id[0]) ? id : "lab_" + id;
		}

		/// <summary>Whether the game has a battlefield or encounter of this name (a new one of that name would replace it).</summary>
		private static bool BattlefieldTaken(string name)
		{
			return StageBattlefield.GameBattlefields().Contains(name, StringComparer.OrdinalIgnoreCase) || EncounterFiles.GameEncounter(name) != null;
		}

		/// <summary>One of the game's battlefields by name, or null when it has none of that name.</summary>
		private static EncounterTemplate GameTemplate(string name)
		{
			return StageBattlefield.GameBattlefields().Contains(name, StringComparer.OrdinalIgnoreCase) ? StageBattlefield.GamePrefab(name)?.GetComponent<EncounterTemplate>() : null;
		}

		private static List<Row> Rows(JSONNode list)
		{
			List<Row> rows = new List<Row>();
			HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
			foreach (JSONNode data in list.Children)
			{
				string id = data["id"].Value;
				if (string.IsNullOrEmpty(id) || !ids.Add(id))
				{
					continue;
				}
				rows.Add(new Row { id = id, data = data, cell = data.HasKey("col") && data.HasKey("row") && data["col"].Value.Length > 0 && data["row"].Value.Length > 0 ? new Vector2Int(data["col"].AsInt, data["row"].AsInt) : (Vector2Int?)null });
			}
			return rows;
		}

		/// <summary>The hexes around a hex, nearest first (ring by ring, up to six away), as the board's offset hexes.</summary>
		private static IEnumerable<Vector2Int> Around(Vector2Int from, HexBoard hexes)
		{
			HexCoord centre = hexes.HexGrid.OffsetToCube(new OffsetCoord(from.x, from.y));
			HashSet<HexCoord> seen = new HashSet<HexCoord> { centre };
			List<HexCoord> ring = new List<HexCoord> { centre };
			for (int distance = 1; distance <= 6; distance++)
			{
				List<HexCoord> next = new List<HexCoord>();
				foreach (HexCoord hex in ring)
				{
					for (int direction = 0; direction < 6; direction++)
					{
						HexCoord neighbour = HexCoord.Neighbor(hex, direction);
						if (seen.Add(neighbour))
						{
							next.Add(neighbour);
						}
					}
				}
				foreach (HexCoord hex in next)
				{
					OffsetCoord at = hexes.HexGrid.CubeToOffset(hex);
					yield return new Vector2Int(at.col, at.row);
				}
				ring = next;
			}
		}

		/// <summary>Places rows the Lab left unplaced as its Play did: from the board's middle, two hexes and one more per row before it, toward the left for the good side and the right for the bad side.</summary>
		private static void Place(List<Row> rows, int width, int height, HexBoard hexes)
		{
			HexCoord middle = hexes.HexGrid.OffsetToCube(new OffsetCoord((width + 2 * PadColumns) / 2, (height + 2 * PadRows) / 2));
			foreach (bool good in new[] { true, false })
			{
				int slot = 0;
				foreach (Row row in rows.Where(r => (r.data["side"].Value != "BadSide") == good))
				{
					OffsetCoord at = hexes.HexGrid.CubeToOffset(HexCoord.GetInDirection(middle, good ? 3 : 0, 2 + slot++));
					row.cell = new Vector2Int(at.col, at.row);
				}
			}
		}

		/// <summary>The battlefield's board: null when the Lab kept the arena's as it is (walkableDefault, no overrides); else the hexes the Lab opened or closed: when its file blocks every hex it doesn't open, every hex of the padded board, blocked unless opened; when it keeps the arena's, the arena's own cells (or, for the stand-in of the Lab's empty field, which had none blocked, every room hex open) with its overrides; and every hex a unit stands on open.</summary>
		private static BoardSpec.Board Walkable(JSONNode lab, LevelEditorSave.LevelBoardSave own, List<JSONNode> overrides, IEnumerable<Vector2Int> standing, int width, int height, Func<Vector2Int, Vector2Int> local, Func<Vector2Int, bool> inside)
		{
			bool keepArena = !lab.HasKey("walkableDefault") || lab["walkableDefault"].AsBool;
			if (keepArena && own != null && overrides.Count == 0)
			{
				return null;
			}
			Dictionary<Vector2Int, bool> walkable = new Dictionary<Vector2Int, bool>();
			if (!keepArena)
			{
				for (int row = 0; row < height + 2 * PadRows; row++)
				{
					for (int col = 0; col < width + 2 * PadColumns; col++)
					{
						walkable[local(new Vector2Int(col, row))] = false;
					}
				}
			}
			else if (own != null)
			{
				foreach (LevelEditorSave.LevelBoardSaveItem cell in own.boardState)
				{
					walkable[new Vector2Int(cell.coord.q, cell.coord.r)] = cell.walkable;
				}
			}
			else
			{
				for (int row = PadRows; row < height + PadRows; row++)
				{
					for (int col = PadColumns; col < width + PadColumns; col++)
					{
						walkable[local(new Vector2Int(col, row))] = true;
					}
				}
			}
			foreach (JSONNode cell in overrides)
			{
				Vector2Int at = new Vector2Int(cell["col"].AsInt, cell["row"].AsInt);
				if (inside(at))
				{
					walkable[local(at)] = cell["walkable"].AsBool;
				}
			}
			foreach (Vector2Int at in standing.Where(inside))
			{
				walkable[local(at)] = true;
			}
			BoardSpec.Board board = new BoardSpec.Board { width = width, height = height };
			board.walkable.AddRange(walkable.Where(p => p.Value).Select(p => p.Key).OrderBy(c => c.y).ThenBy(c => c.x));
			board.blocked.AddRange(walkable.Where(p => !p.Value).Select(p => p.Key).OrderBy(c => c.y).ThenBy(c => c.x));
			return board;
		}

		/// <summary>The variant a row belongs to (its variantId, or the older variantGroupId), or null.</summary>
		private static string VariantOf(JSONNode row)
		{
			string variant = row["variantId"].Value;
			return !string.IsNullOrEmpty(variant) ? variant : string.IsNullOrEmpty(row["variantGroupId"].Value) ? null : row["variantGroupId"].Value;
		}

		/// <summary>Makes a variant's leftover v21 flat keys (chance, weight, questContext, darknessMin and Max, notInQuest) its rules, as the Lab did when its rules were empty.</summary>
		private static void MigrateFlatRules(JSONNode variant)
		{
			if (variant["rules"].Count > 0)
			{
				return;
			}
			JSONArray rules = new JSONArray();
			JSONObject Rule(string type)
			{
				JSONObject rule = new JSONObject();
				rule["type"] = type;
				rules.Add(rule);
				return rule;
			}
			if (variant.HasKey("notInQuest") && variant["notInQuest"].AsBool)
			{
				Rule("notInQuest")["notInQuest"] = true;
			}
			if (!string.IsNullOrEmpty(variant["questContext"].Value))
			{
				Rule("questContext")["questContext"] = variant["questContext"].Value;
			}
			if (variant.HasKey("darknessMin") || variant.HasKey("darknessMax"))
			{
				JSONObject darkness = Rule("darkness");
				foreach (string key in new[] { "darknessMin", "darknessMax" }.Where(variant.HasKey))
				{
					darkness[key] = variant[key].AsInt;
				}
			}
			if (variant.HasKey("weight") && variant["weight"].AsInt > 0)
			{
				Rule("weight")["weight"] = variant["weight"].AsInt;
			}
			else if (variant.HasKey("chance"))
			{
				Rule("chance")["chance"] = variant["chance"].AsFloat;
			}
			variant["rules"] = rules;
		}

		/// <summary>A row as a battlefield's spawn: a hero seat (a spawn row), a unit (a combatant, as the unit of its level: the bad side under the AI, the good side the player's) or a cinematic unit (a decoration); its row id and cinematic ids its roles; its rules (its own, then its variant's; any one lets it spawn in the Lab) as the game's spawn gates (all of which must let it spawn) when there is one, a weight leaving it to its variant; null when it never spawns. Notes go to notes when given.</summary>
		private static BoardSpec.Spawn Spawn(Row row, bool decoration, string unit, Dictionary<string, JSONNode> variants, Vector2 at, List<string> notes)
		{
			JSONNode data = row.data;
			string source = decoration ? "unit" : string.IsNullOrEmpty(data["source"].Value) ? "unit" : data["source"].Value;
			if (source != "spawn" && string.IsNullOrEmpty(unit))
			{
				return null;
			}
			List<KeyValuePair<string, string>> config = new List<KeyValuePair<string, string>>();
			void Set(string key, string value)
			{
				config.Add(new KeyValuePair<string, string>(key, value));
			}
			string ids = string.Join("|", new[] { row.id }.Concat(Roles(data)).Distinct());
			if (source == "spawn")
			{
				Set(LevelPieceConfig.IS_HERO_SPAWN, "True");
				if (data["isLegendSpawn"].AsBool)
				{
					Set(LevelPieceConfig.IS_LEGEND_SPAWN, "True");
				}
			}
			else
			{
				Set(LevelPieceConfig.UNIT_ID, unit);
				Set(LevelPieceConfig.UNIT_GROUP, decoration || data["side"].Value == "BadSide" ? "BadSide" : "GoodSide");
				Set("isAI", decoration || data["side"].Value == "BadSide" ? "True" : "False");
				if (decoration)
				{
					Set(LevelPieceConfig.IS_CINEMATIC, "True");
				}
			}
			Set(LevelPieceConfig.CINEMATIC_IDS, ids);
			if (!string.IsNullOrEmpty(data["forcedStates"].Value) && source != "spawn")
			{
				Set(LevelPieceConfig.FORCED_STATES, data["forcedStates"].Value);
			}
			if (data["initiativeModifierCircumstance"].Value.Length > 0)
			{
				Set(LevelPieceConfig.INITIATIVE_MODIFIER_CIRCUMSTANCE, data["initiativeModifierCircumstance"].AsFloat.ToString("R", CultureInfo.InvariantCulture));
			}
			if (source != "spawn")
			{
				List<JSONNode> rules = SpawnRules(data, variants);
				if (rules.Count > 1)
				{
					notes?.Add(StudioText.Get("import.note.lab_fight_rules", ("row", row.id), ("count", rules.Count)));
				}
				else if (rules.Count == 1 && !Gate(rules[0], Set))
				{
					notes?.Add(StudioText.Get("import.note.lab_fight_darkness", ("row", row.id)));
					return null;
				}
			}
			return new BoardSpec.Spawn { unit = source == "spawn" ? null : unit, position = at, flipped = data["flipped"].AsBool, legend = data["isLegendSpawn"].AsBool, config = config };
		}

		/// <summary>A row's cinematic ids (cinematicIds and the older cinematicId, split at |).</summary>
		private static IEnumerable<string> Roles(JSONNode data)
		{
			return (data["cinematicIds"].Value + "|" + data["cinematicId"].Value).Split('|').Select(i => i.Trim()).Where(i => i.Length > 0);
		}

		/// <summary>A row's spawn rules: its own, then its variant's (any one lets it spawn in the Lab); none when one is a weight, which leaves it to its variant's pick.</summary>
		private static List<JSONNode> SpawnRules(JSONNode data, Dictionary<string, JSONNode> variants)
		{
			string variant = VariantOf(data);
			List<JSONNode> rules = data["rules"].Children.Concat(variant != null && variants.TryGetValue(variant, out JSONNode owner) ? owner["rules"].Children : Enumerable.Empty<JSONNode>()).ToList();
			if (rules.Any(r => r["type"].Value == "weight"))
			{
				rules.Clear();
			}
			return rules;
		}

		/// <summary>The Lab's exploration (exploration on: every bad-side combatant parked, in its pocket or a pocket of its own row id, until a party member comes within its aggro radius, the file's default unless it says, or onto a painted trigger of its pocket's or its own, or hits it) as the game's enemy groups (EnemyGroup): each pocket with a unit asleep a group, its units the group's spawns with their own aggro radius as their wakeRange (0 for one woken by its own trigger, whose radius the Lab didn't look at), its pocket's triggers' and its units' own triggers' hexes its area, its music and cinematic (a v24 trigger's moved onto its pocket, as the Lab did) its woke steps; the default aggro radius the encounter's wakeRange. A row that can't sleep in a group fights from the start, said: an enemy group's units are always there and hold only a spawn's fields. A pocket with no unit asleep, a trigger no pocket or unit takes, hexes no one can stand on, an exploration switched off, or one of a locked project (the Lab ignored it in the claimed room's fights) are said, not taken.</summary>
		private static Exploration Explore(JSONNode lab, List<Row> combatants, Dictionary<string, string> ranks, Func<Row, string> ownerOf, Dictionary<string, JSONNode> variants, bool locked, Func<Vector2Int, bool> open, Func<Vector2Int, Vector2Int> local, List<string> notes)
		{
			Exploration made = new Exploration { range = lab["defaultAggroRadius"].AsInt > 0 ? lab["defaultAggroRadius"].AsInt : EnemyGroup.DefaultWakeRange };
			List<Row> enemies = combatants.Where(r => r.data["side"].Value == "BadSide" && r.data["source"].Value != "spawn" && r.cell.HasValue).ToList();
			bool authored = lab["pockets"].Count > 0 || lab["triggers"].Count > 0 || lab["triggerCells"].Count > 0 || enemies.Any(r => r.data["pocket"].Value.Length > 0 || r.data["triggerId"].Value.Length > 0 || r.data["aggroRadius"].AsInt > 0);
			if (!lab["exploration"].AsBool)
			{
				if (authored)
				{
					notes.Add(StudioText.Get("import.note.lab_fight_exploration_off"));
				}
				return made;
			}
			if (locked)
			{
				notes.Add(StudioText.Get("import.note.lab_fight_exploration_room"));
				return made;
			}
			Dictionary<string, List<Vector2Int>> painted = lab["triggerCells"].Children.Where(c => c.HasKey("col") && c.HasKey("row") && c["triggerId"].Value.Length > 0).GroupBy(c => c["triggerId"].Value).ToDictionary(g => g.Key, g => g.Select(c => new Vector2Int(c["col"].AsInt, c["row"].AsInt)).Distinct().ToList(), StringComparer.Ordinal);
			List<JSONNode> triggers = lab["triggers"].Children.Where(t => t["id"].Value.Length > 0).GroupBy(t => t["id"].Value).Select(g => g.First()).ToList();
			Dictionary<string, JSONNode> pockets = lab["pockets"].Children.Where(p => p["id"].Value.Length > 0).GroupBy(p => p["id"].Value).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
			Dictionary<string, Group> byName = new Dictionary<string, Group>(StringComparer.Ordinal);
			HashSet<string> taken = new HashSet<string>(StringComparer.Ordinal);
			HashSet<Vector2Int> dropped = new HashSet<Vector2Int>();
			void Paint(Group group, string trigger)
			{
				taken.Add(trigger);
				foreach (Vector2Int cell in painted[trigger])
				{
					Vector2Int hex = local(cell);
					if (!open(cell))
					{
						dropped.Add(cell);
					}
					else if (!group.area.Contains(hex))
					{
						group.area.Add(hex);
					}
				}
			}
			foreach (Row row in enemies)
			{
				List<JSONNode> rules = SpawnRules(row.data, variants);
				string why = Awake(row, ranks.TryGetValue(row.id, out string unit) ? unit : null, ownerOf(row), rules);
				if (why != null)
				{
					if (why.Length > 0)
					{
						notes.Add(StudioText.Get("import.note.lab_fight_awake", ("row", row.id), ("why", why)));
					}
					continue;
				}
				if (rules.Count > 1)
				{
					notes.Add(StudioText.Get("import.note.lab_fight_rules", ("row", row.id), ("count", rules.Count)));
				}
				string key = row.data["pocket"].Value.Length > 0 ? row.data["pocket"].Value : row.id;
				if (!byName.TryGetValue(key, out Group group))
				{
					group = new Group { name = key };
					byName[key] = group;
				}
				group.rows.Add(row);
				made.asleep.Add(row.id);
				string own = row.data["triggerId"].Value;
				if (own.Length > 0 && painted.ContainsKey(own))
				{
					group.ranges[row.id] = 0;
					Paint(group, own);
				}
				else if (row.data["aggroRadius"].AsInt > 0)
				{
					group.ranges[row.id] = row.data["aggroRadius"].AsInt;
				}
			}
			foreach (JSONNode trigger in triggers.Where(t => painted.ContainsKey(t["id"].Value) && byName.ContainsKey(t["pocketKey"].Value)))
			{
				Paint(byName[trigger["pocketKey"].Value], trigger["id"].Value);
			}
			string Cue(string pocket, string key)
			{
				string own = pockets.TryGetValue(pocket, out JSONNode found) ? found[key].Value : "";
				return own.Length > 0 ? own : triggers.Where(t => t["pocketKey"].Value == pocket).Select(t => t[key].Value).FirstOrDefault(v => v.Length > 0);
			}
			foreach (Group group in pockets.Keys.Where(byName.ContainsKey).Concat(byName.Keys.Where(k => !pockets.ContainsKey(k))).Select(k => byName[k]))
			{
				group.music = Cue(group.name, "music");
				group.cinematic = Cue(group.name, "cinematic");
				made.groups.Add(group);
			}
			foreach (string pocket in pockets.Keys.Concat(triggers.Select(t => t["pocketKey"].Value)).Concat(enemies.Select(r => r.data["pocket"].Value)).Where(p => p.Length > 0 && !byName.ContainsKey(p)).Distinct())
			{
				bool cues = !string.IsNullOrEmpty(Cue(pocket, "music")) || !string.IsNullOrEmpty(Cue(pocket, "cinematic"));
				notes.Add(cues ? StudioText.Get("import.note.lab_fight_pocket_empty_cues", ("pocket", pocket)) : StudioText.Get("import.note.lab_fight_pocket_empty", ("pocket", pocket)));
			}
			foreach (JSONNode trigger in triggers.Where(t => !taken.Contains(t["id"].Value)))
			{
				string pocket = trigger["pocketKey"].Value;
				string why = !painted.ContainsKey(trigger["id"].Value) ? StudioText.Get("import.note.lab_fight_trigger_unpainted") : pocket.Length > 0 ? StudioText.Get("import.note.lab_fight_trigger_pocket", ("pocket", pocket)) : (trigger["music"].Value.Length > 0 || trigger["cinematic"].Value.Length > 0 ? StudioText.Get("import.note.lab_fight_trigger_nothing_cues") : StudioText.Get("import.note.lab_fight_trigger_nothing"));
				notes.Add(StudioText.Get("import.note.lab_fight_trigger", ("trigger", trigger["id"].Value), ("why", why)));
			}
			foreach (string trigger in painted.Keys.Where(k => !taken.Contains(k) && triggers.All(t => t["id"].Value != k)))
			{
				notes.Add(StudioText.Get("import.note.lab_fight_painted_unused", ("trigger", trigger)));
			}
			if (dropped.Count > 0)
			{
				notes.Add(StudioText.Get("import.note.lab_fight_painted_dropped", ("count", dropped.Count)));
			}
			return made;
		}

		/// <summary>Why a bad-side row can't sleep in an enemy group, so fights from the start, in words; empty when the Lab never parked it (no unit, out of the turn order by its own forced states, or never spawning), null when it sleeps.</summary>
		private static string Awake(Row row, string unit, string owner, List<JSONNode> rules)
		{
			string states = row.data["forcedStates"].Value;
			if (string.IsNullOrEmpty(unit) || states.Split('|').Select(s => s.Trim()).Contains("NOT_IN_INITIATIVE_BAR") || (rules.Count == 1 && !Gate(rules[0], (key, value) => { })))
			{
				return "";
			}
			if (owner != null)
			{
				return owner == row.id ? StudioText.Get("import.note.lab_fight_awake_weight") : StudioText.Get("import.note.lab_fight_awake_variant", ("variant", owner));
			}
			bool gated = false;
			if (rules.Count == 1)
			{
				Gate(rules[0], (key, value) => gated = true);
			}
			if (gated)
			{
				return StudioText.Get("import.note.lab_fight_awake_rule", ("rule", rules[0]["type"].Value));
			}
			if (states.Length > 0)
			{
				return StudioText.Get("import.note.lab_fight_awake_forced");
			}
			if (row.data["initiativeModifierCircumstance"].Value.Length > 0)
			{
				return StudioText.Get("import.note.lab_fight_awake_circumstance");
			}
			if (Roles(row.data).Any(i => i != row.id))
			{
				return StudioText.Get("import.note.lab_fight_awake_roles");
			}
			return null;
		}

		/// <summary>Sets a Lab spawn rule as the game's spawn gate (variant-chance, variant-quest-context, notInQuest; a darkness band holding 0 lets it spawn, as the game has no darkness); false when it never spawns.</summary>
		private static bool Gate(JSONNode rule, Action<string, string> set)
		{
			switch (rule["type"].Value)
			{
				case "chance":
					set("variant-chance", rule["chance"].AsFloat.ToString("R", CultureInfo.InvariantCulture));
					return true;
				case "questContext":
					if (!string.IsNullOrEmpty(rule["questContext"].Value))
					{
						set("variant-quest-context", rule["questContext"].Value);
					}
					return true;
				case "notInQuest":
					if (!rule.HasKey("notInQuest") || rule["notInQuest"].AsBool)
					{
						set(LevelPieceConfig.NOT_IN_QUEST, "True");
					}
					return true;
				case "darkness":
					return (!rule.HasKey("darknessMin") || rule["darknessMin"].AsInt <= 0) && (!rule.HasKey("darknessMax") || rule["darknessMax"].AsInt >= 0);
				default:
					return true;
			}
		}

		/// <summary>The quest context keys a Lab encounter's spawns are gated on: its rows' and variants' questContext rules ("key=value"), and the v21 flat questContext of its variants.</summary>
		public static List<string> QuestContextKeys(JSONNode lab)
		{
			IEnumerable<JSONNode> owners = lab["combatants"].Children.Concat(lab["decorations"].Children).Concat(lab["variants"].Children);
			IEnumerable<string> rules = owners.SelectMany(o => o["rules"].Children).Where(r => r["type"].Value == "questContext").Select(r => r["questContext"].Value).Concat(lab["variants"].Children.Select(v => v["questContext"].Value));
			return rules.Where(r => !string.IsNullOrEmpty(r) && r.Contains("=")).Select(r => r.Substring(0, r.IndexOf('=')).Trim()).Where(k => k.Length > 0).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList();
		}

		/// <summary>Each unit's next level (its nextLevelArchetype; a game character's level the one after it), the pack's own units' over the game's.</summary>
		private static Dictionary<string, string> NextLevels(ImportPack pack)
		{
			Dictionary<string, string> next = ImportGame.Game.NextLevels.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
			foreach (KeyValue block in pack == null ? Enumerable.Empty<KeyValue>() : pack.Items.Where(i => i.Kind == ImportKind.Units && i.Tree != null).SelectMany(i => i.Tree.Children))
			{
				string higher = block["nextLevelArchetype"]?.GetString();
				if (!string.IsNullOrEmpty(higher))
				{
					next[block.Key] = higher;
				}
			}
			return next;
		}

		/// <summary>Why the rows of the weighted variants can't be spawn groups of the encounter (an encounter's spawn has one role and no forced states nor initiative circumstance, and a group holds one spawn or more), or null when they can.</summary>
		private static string NotGroups(List<Row> owned, IEnumerable<string> owners, Func<Row, string> ownerOf, Dictionary<string, string> ranks)
		{
			string empty = owners.FirstOrDefault(o => !owned.Any(r => ownerOf(r) == o));
			if (empty != null)
			{
				return StudioText.Get("import.note.lab_fight_why_empty_variant", ("variant", empty));
			}
			foreach (Row row in owned)
			{
				if (string.IsNullOrEmpty(ranks.TryGetValue(row.id, out string unit) ? unit : null))
				{
					return StudioText.Get("import.note.lab_fight_why_no_unit", ("row", row.id));
				}
				if (!string.IsNullOrEmpty(row.data["forcedStates"].Value))
				{
					return StudioText.Get("import.note.lab_fight_why_forced", ("row", row.id));
				}
				if (row.data["initiativeModifierCircumstance"].Value.Length > 0)
				{
					return StudioText.Get("import.note.lab_fight_why_circumstance", ("row", row.id));
				}
				if (Roles(row.data).Any(i => i != row.id))
				{
					return StudioText.Get("import.note.lab_fight_why_roles", ("row", row.id));
				}
			}
			return null;
		}

		/// <summary>A row as an encounter's spawn of a spawn group: its unit (of its level) on its hex's centre, as a point of the room, its row id its role, facing as it did; a decoration out of the fight, a good-side combatant the player's.</summary>
		private static JSONObject EncounterSpawn(Row row, bool decoration, string unit, Vector2 at)
		{
			JSONObject spawn = new JSONObject();
			spawn["unit"] = unit;
			JSONArray position = new JSONArray();
			position.Add(Number(at.x));
			position.Add(Number(at.y));
			spawn["position"] = position;
			if (decoration)
			{
				spawn["decorative"] = true;
			}
			else if (row.data["side"].Value == "GoodSide")
			{
				spawn["side"] = "GoodSide";
				spawn["control"] = "Player";
			}
			spawn["role"] = row.id;
			spawn["flipped"] = row.data["flipped"].AsBool;
			return spawn;
		}

		/// <summary>The game's floor tiles by name (the scenario bundle's HexaTiles), read once a session.</summary>
		private static Dictionary<string, global::Tilemaps.HexaTile> GameTiles()
		{
			if (gameTiles == null)
			{
				gameTiles = new Dictionary<string, global::Tilemaps.HexaTile>(StringComparer.Ordinal);
				foreach (string name in BattlefieldDraft.GameFloorTiles())
				{
					global::Tilemaps.HexaTile tile = CoreAssets.Load<global::Tilemaps.HexaTile>("scenario", name);
					if (tile != null)
					{
						gameTiles[name] = tile;
					}
				}
			}
			return gameTiles;
		}

		/// <summary>The Lab's painted floor (its tiles: a terrain on a hex) as the battlefield's floor (board.json's "floor"), on the arena's: each hex painted on the floor's cells lying in it, with the game's floor tile of its terrain (the one the stage it was taken from, the arena or the stage named, lays; else the game's tile of that terrain set and id; else, as for the Lab's empty field the stand-in replaces, the game's tile of the terrain's name in the Lab's list); null when it painted nothing; what can't be laid said.</summary>
		private static List<BoardSpec.Floor> Floor(JSONNode lab, EncounterTemplate template, bool standIn, HexBoard hexes, List<string> notes)
		{
			if (lab.HasKey("tilesDefault") && !lab["tilesDefault"].AsBool)
			{
				notes.Add(StudioText.Get("import.note.lab_fight_blank_floor"));
			}
			List<JSONNode> tiles = lab["tiles"].Children.Where(t => t.HasKey("col") && t.HasKey("row") && t.HasKey("terrainId")).ToList();
			if (tiles.Count == 0)
			{
				return null;
			}
			UnityEngine.Tilemaps.Tilemap floor = ModBoards.Floor(template.encounterBkgDefinitions.FirstOrDefault(b => b != null));
			if (floor == null)
			{
				notes.Add(StudioText.Get("import.note.lab_fight_no_floor"));
				return null;
			}
			Grid grid = floor.GetComponentsInParent<Grid>(true).FirstOrDefault();
			Vector3 size = grid == null ? Vector3.one : grid.cellSize + grid.cellGap;
			Dictionary<Vector2Int, List<Vector2Int>> inHex = new Dictionary<Vector2Int, List<Vector2Int>>();
			foreach (Vector2Int cell in ModBoards.FloorCells(floor).Keys)
			{
				Vector3 at = template.transform.InverseTransformPoint(floor.transform.TransformPoint(new Vector3((cell.x + floor.tileAnchor.x) * size.x, (cell.y + floor.tileAnchor.y) * size.y, 0f)));
				OffsetCoord hex = hexes.HexGrid.CubeToOffset(hexes.PointToHex(new Point(at.x, at.y)));
				Vector2Int key = new Vector2Int(hex.col, hex.row);
				if (!inHex.TryGetValue(key, out List<Vector2Int> list))
				{
					list = new List<Vector2Int>();
					inHex[key] = list;
				}
				list.Add(cell);
			}
			Dictionary<string, string> names = lab["terrains"].Children.Where(t => t.HasKey("terrainId")).GroupBy(t => t["terrainId"].AsInt + "|" + t["template"].Value).ToDictionary(g => g.Key, g => g.First()["name"].Value);
			Dictionary<string, List<Vector2Int>> parts = new Dictionary<string, List<Vector2Int>>(StringComparer.Ordinal);
			List<string> unknown = new List<string>();
			int off = 0;
			foreach (JSONNode tile in tiles)
			{
				int terrain = tile["terrainId"].AsInt;
				string stage = tile["template"].Value;
				string name = names.TryGetValue(terrain + "|" + stage, out string named) && named.Length > 0 ? named : null;
				string game = FloorTile(terrain, stage, name, floor, standIn);
				if (game == null)
				{
					string said = name != null ? StudioText.Get("import.note.lab_fight_terrain_named", ("id", terrain), ("name", name)) : StudioText.Get("import.note.lab_fight_terrain", ("id", terrain));
					said = string.IsNullOrEmpty(stage) ? said : StudioText.Get("import.note.lab_fight_terrain_of", ("terrain", said), ("stage", stage));
					if (!unknown.Contains(said))
					{
						unknown.Add(said);
					}
					continue;
				}
				if (!inHex.TryGetValue(new Vector2Int(tile["col"].AsInt, tile["row"].AsInt), out List<Vector2Int> cells))
				{
					off++;
					continue;
				}
				if (!parts.TryGetValue(game, out List<Vector2Int> laid))
				{
					laid = new List<Vector2Int>();
					parts[game] = laid;
				}
				laid.AddRange(cells.Where(c => !parts.Values.Any(p => p.Contains(c))));
			}
			if (unknown.Count > 0)
			{
				notes.Add(StudioText.Get("import.note.lab_fight_terrains_left", ("terrains", StudioText.List(unknown))));
			}
			if (off > 0)
			{
				notes.Add(StudioText.Get("import.note.lab_fight_floor_off", ("count", off)));
			}
			List<BoardSpec.Floor> made = parts.Where(p => p.Value.Count > 0).Select(p => new BoardSpec.Floor { tile = p.Key, cells = p.Value.OrderBy(c => c.y).ThenBy(c => c.x).ToList() }).ToList();
			return made.Count > 0 ? made : null;
		}

		/// <summary>The name of the game's floor tile of a Lab terrain (its id in its stage's terrain set; its name in the Lab's list, when it has one): the tile the stage's floor lays (the arena's when no stage is named), else the game's tile of that terrain set and id, else the game's tile of that name; for the stand-in, its name first, as the Lab's empty field's set isn't the stand-in's. Null when the game has none.</summary>
		private static string FloorTile(int terrain, string stage, string name, UnityEngine.Tilemaps.Tilemap arena, bool standIn)
		{
			UnityEngine.Tilemaps.Tilemap source = string.IsNullOrEmpty(stage) ? arena : ModBoards.Floor(GameTemplate(stage)?.encounterBkgDefinitions.FirstOrDefault(b => b != null)) ?? arena;
			List<global::Tilemaps.HexaTile> laid = ModBoards.FloorCells(source).Values.OfType<global::Tilemaps.HexaTile>().Distinct().ToList();
			List<global::Tilemaps.HexaTile> game = GameTiles().Values.ToList();
			string ByName()
			{
				return name == null ? null : game.FirstOrDefault(t => t.terrainData != null && t.terrainData.terrains.Any(r => r.id == t.terrainId && string.Equals(r.name, name, StringComparison.OrdinalIgnoreCase)))?.name;
			}
			string set = laid.Select(t => t.terrainData?.name).FirstOrDefault(n => n != null);
			string BySet()
			{
				return laid.FirstOrDefault(t => t.terrainId == terrain)?.name ?? game.FirstOrDefault(t => t.terrainId == terrain && t.terrainData != null && t.terrainData.name == set)?.name;
			}
			return standIn && string.IsNullOrEmpty(stage) ? ByName() ?? BySet() : BySet() ?? ByName();
		}

		/// <summary>The Lab's props the battlefield can place: those on the board (on a hex, or at a point when not snapped) whose prefab the arena places (the game builds a battlefield's props from its base's); the others said.</summary>
		private static List<BoardSpec.Prop> Props(List<Row> rows, EncounterTemplate template, Func<Vector2Int, Vector2> center, List<string> notes)
		{
			Dictionary<string, string> prefabs = template.encounterDefinitions.Where(d => d != null).SelectMany(d => d.encounterData.encounterObjs).Where(o => o.prefabReference != null).Select(o => o.prefabReference.name).Distinct().ToDictionary(n => n, n => n, StringComparer.OrdinalIgnoreCase);
			List<BoardSpec.Prop> kept = new List<BoardSpec.Prop>();
			List<string> left = new List<string>();
			foreach (Row row in rows)
			{
				if (!prefabs.TryGetValue(row.data["prefabName"].Value, out string prefab))
				{
					left.Add(row.data["prefabName"].Value);
					continue;
				}
				bool snap = !row.data.HasKey("snap") || row.data["snap"].AsBool;
				if (snap ? !row.cell.HasValue : !row.data.HasKey("x") || !row.data.HasKey("y"))
				{
					continue;
				}
				Vector2 at = snap ? center(row.cell.Value) : new Vector2(row.data["x"].AsFloat, row.data["y"].AsFloat);
				kept.Add(new BoardSpec.Prop { prefab = prefab, position = at, flipX = row.data["flipped"].AsBool });
			}
			if (left.Count > 0)
			{
				notes.Add(StudioText.Get("import.note.lab_fight_props_left", ("props", StudioText.List(left.Distinct()))));
			}
			return kept;
		}

		/// <summary>The Lab's Play camera bounds as the encounter's "camera": its box (the Lab's own units, the room's, as its hexes are; inverted sides swapped and a side shorter than the game's shortest grown round its middle, as the Lab did), with Lock zoom its zoom (the Lab's ortho size, else the widest showing only the box on a 16:9 screen, as the Lab fitted it); null without bounds, or for a project claiming a game room (its room's own encounter plays), said.</summary>
		private static JSONObject Camera(JSONNode lab, bool locked, List<string> notes)
		{
			JSONNode own = lab["camera"];
			if (!lab.HasKey("camera") || !own.IsObject || !new[] { "minX", "minY", "maxX", "maxY" }.All(k => own.HasKey(k) && own[k].IsNumber))
			{
				return null;
			}
			if (locked)
			{
				notes.Add(StudioText.Get("import.note.lab_fight_camera_room"));
				return null;
			}
			float minX = Math.Min(own["minX"].AsFloat, own["maxX"].AsFloat), maxX = Math.Max(own["minX"].AsFloat, own["maxX"].AsFloat);
			float minY = Math.Min(own["minY"].AsFloat, own["maxY"].AsFloat), maxY = Math.Max(own["minY"].AsFloat, own["maxY"].AsFloat);
			if (maxX - minX < EncounterCamera.ShortestSide)
			{
				float middle = (minX + maxX) / 2f;
				(minX, maxX) = (middle - EncounterCamera.ShortestSide / 2f, middle + EncounterCamera.ShortestSide / 2f);
			}
			if (maxY - minY < EncounterCamera.ShortestSide)
			{
				float middle = (minY + maxY) / 2f;
				(minY, maxY) = (middle - EncounterCamera.ShortestSide / 2f, middle + EncounterCamera.ShortestSide / 2f);
			}
			JSONObject camera = new JSONObject();
			JSONArray bounds = new JSONArray();
			foreach (float side in new[] { minX, minY, maxX, maxY })
			{
				bounds.Add(Rounded(side));
			}
			camera["bounds"] = bounds;
			float ortho = own.HasKey("orthoSize") && own["orthoSize"].IsNumber ? own["orthoSize"].AsFloat : 0f;
			if (own.HasKey("lockZoom") && own["lockZoom"].AsBool)
			{
				camera["zoom"] = Rounded(ortho >= 0.01f ? ortho : EncounterCamera.Fit(Rect.MinMaxRect(minX, minY, maxX, maxY), EncounterCamera.ReferenceAspect));
				notes.Add(StudioText.Get("import.note.lab_fight_camera_locked", ("zoom", camera["zoom"].Value)));
			}
			else
			{
				if (ortho >= 0.01f)
				{
					notes.Add(StudioText.Get("import.note.lab_fight_camera_zoom", ("zoom", Rounded(ortho).Value)));
				}
				notes.Add(StudioText.Get("import.note.lab_fight_camera"));
			}
			return camera;
		}

		/// <summary>A number of the room's units to a ten-thousandth, as camera bounds are written.</summary>
		private static JSONNode Rounded(float value)
		{
			return new JSONNumber(Math.Round(value, 4));
		}

		/// <summary>A float as a JSON number of its shortest text.</summary>
		private static JSONNode Number(float value)
		{
			return new JSONNumber(double.Parse(value.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture));
		}

		/// <summary>A Lab music cue as the game's call: a WAV of the project's music/ a track of the mod's own (assets/music/&lt;encounter&gt;_&lt;file&gt;.wav, played by PlayMusic), a game music group (DynamicSoundGroupHUDMusic...) made as the game's fights make theirs (in a step list, when the step plays), any other name a game track played by name; null for none ("stop" said, as the game has no step stopping music). What names the cue in notes; step when it goes in a step list (a group's woke steps) rather than the fight's start.</summary>
		private static JSONNode Music(string cue, Conversion made, string folder, string what, bool step)
		{
			if (string.IsNullOrEmpty(cue))
			{
				return null;
			}
			JSONObject call = new JSONObject();
			if (string.Equals(cue, "stop", StringComparison.OrdinalIgnoreCase))
			{
				made.notes.Add(step ? StudioText.Get("import.note.lab_fight_music_stop_step", ("what", what)) : StudioText.Get("import.note.lab_fight_music_stop", ("what", what)));
				return null;
			}
			if (cue.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
			{
				string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
				string file = Path.GetFullPath(Path.Combine(folder, cue.Replace('/', Path.DirectorySeparatorChar)));
				if (!file.StartsWith(root, StringComparison.Ordinal) || !File.Exists(file))
				{
					made.notes.Add(StudioText.Get("import.note.lab_fight_music_gone", ("what", what), ("file", cue)));
					return null;
				}
				string track = made.name + "_" + Path.GetFileNameWithoutExtension(file);
				made.music["assets/music/" + track + ".wav"] = File.ReadAllBytes(file);
				call["PlayMusic"] = track;
				return call;
			}
			if (cue.Contains("HUDMusic"))
			{
				call["InstantiateDynamicSoundGroup"] = cue;
				if (step)
				{
					JSONObject instant = new JSONObject();
					instant["Instant"] = call;
					return instant;
				}
				return call;
			}
			call["PlayMusic"] = cue;
			return call;
		}

		/// <summary>A Lab cinematic's steps as the game's (CinematicHelper calls): moves to the hexes' centres (a relative move from where the unit stands, followed through the cinematic), waits, animations, facing, comments (the encounter's lines, numbered through all its cinematics, their text in the Lab's other languages by the keys the game looks them up by, &lt;encounter&gt;.&lt;n&gt;), the camera, the letterbox bars, the curtain and the HUD, in sequences and parallels; actors by role (hero:N the party's seat N, combatant:&lt;row&gt; and cinematic:&lt;id&gt; the units given those ids). The fight starts once the start cinematic is over; a pocket's cinematic is its group's woke steps, knowing where only the units still asleep stand. A step naming the unit that woke a pocket or the heroes beside it (trigger, nontrigger:N) is left out, as the game's steps can't name them, and so is a move or turn from where a unit isn't known to stand.</summary>
		private sealed class Cinematic
		{
			private readonly Conversion made;

			private readonly Func<Vector2Int, Vector2> center;

			private readonly Dictionary<string, Vector2Int> at = new Dictionary<string, Vector2Int>(StringComparer.Ordinal);

			private Dictionary<string, Vector2Int> settled;

			private readonly Dictionary<string, Dictionary<string, string>> translations;

			private bool screen;

			private int lines;

			private int skipped;

			public Cinematic(Conversion made, List<Row> combatants, Dictionary<string, Vector2Int> cells, Func<Vector2Int, Vector2> center, Dictionary<string, Dictionary<string, string>> translations)
			{
				this.made = made;
				this.center = center;
				this.translations = translations;
				List<Row> seats = combatants.Where(r => r.data["source"].Value == "spawn").ToList();
				Row legend = seats.FirstOrDefault(r => r.data["isLegendSpawn"].AsBool);
				if (legend != null)
				{
					seats.Remove(legend);
					seats.Insert(0, legend);
				}
				for (int i = 0; i < seats.Count; i++)
				{
					if (cells.TryGetValue(seats[i].id, out Vector2Int cell))
					{
						at["party." + (i + 1)] = cell;
					}
				}
				foreach (Row row in combatants.Where(r => cells.ContainsKey(r.id)))
				{
					at[row.id] = cells[row.id];
					foreach (string id in Roles(row.data).Where(i => !at.ContainsKey(i)))
					{
						at[id] = cells[row.id];
					}
				}
			}

			/// <summary>A list of the Lab's steps as the game's, its end putting back the HUD, bars and curtain when it changed them, as the Lab did; what names the cinematic in notes.</summary>
			public JSONArray Steps(JSONNode steps, string what)
			{
				screen = false;
				skipped = 0;
				JSONArray list = List(steps);
				if (screen)
				{
					list.Add(Call("SetIngameHudVisibility", true));
					list.Add(Call("SetCinematicBarsVisibility", false));
					list.Add(Call("SetCurtain", true));
				}
				if (skipped > 0)
				{
					made.notes.Add(StudioText.Get("import.note.lab_fight_steps_left", ("what", what), ("count", skipped)));
				}
				return list;
			}

			/// <summary>A pocket's cinematic as its group's woke steps: of the units' places as the start cinematic left them, only those of the units still asleep (asleep: their row ids) are known, as the party and the units awake move while exploring.</summary>
			public JSONArray Woke(JSONNode steps, string what, ICollection<string> asleep)
			{
				settled = settled ?? new Dictionary<string, Vector2Int>(at, StringComparer.Ordinal);
				at.Clear();
				foreach (KeyValuePair<string, Vector2Int> place in settled.Where(p => asleep.Contains(p.Key)))
				{
					at[place.Key] = place.Value;
				}
				return Steps(steps, what);
			}

			private JSONArray List(JSONNode steps)
			{
				JSONArray list = new JSONArray();
				foreach (JSONNode step in steps.Children)
				{
					JSONNode made1 = Step(step);
					if (made1 != null)
					{
						list.Add(made1);
					}
				}
				return list;
			}

			private JSONNode Step(JSONNode step)
			{
				string actor = step["actor"].Value;
				string role = Role(actor);
				switch (step["kind"].Value)
				{
					case "sequence":
						return Call("Sequence", List(step["children"]));
					case "parallel":
						return Call("Parallel", List(step["children"]));
					case "wait":
						return Call("Sleep", Number(step["seconds"].AsFloat));
					case "startFight":
						return null;
					case "bars":
						screen = true;
						return Call("SetCinematicBarsVisibility", step["visible"].AsBool);
					case "curtain":
						screen = true;
						return Call("SetCurtain", step["visible"].AsBool);
					case "hud":
						screen = true;
						return Call("SetIngameHudVisibility", step["visible"].AsBool);
					case "camera":
						string target = step["cameraTarget"].Value;
						if (target == "GoodSide" || target == "BadSide")
						{
							return Call("CameraFollowGroup", target);
						}
						string looked = Role(target);
						return looked == null ? Skip() : Call("CameraLooksAtPositions", Array(Array(Call("GetUnitPositionFromView", Unit(looked))), Number(0.5f)));
				}
				if (role == null)
				{
					return Skip();
				}
				switch (step["kind"].Value)
				{
					case "move":
						Vector2Int? from = at.TryGetValue(role, out Vector2Int cell) ? cell : (Vector2Int?)null;
						Vector2Int to;
						if (step["absolute"].AsBool)
						{
							to = new Vector2Int(step["col"].AsInt, step["row"].AsInt);
						}
						else if (from.HasValue)
						{
							to = new Vector2Int(from.Value.x + step["dCol"].AsInt, from.Value.y + step["dRow"].AsInt);
						}
						else
						{
							return Skip();
						}
						if (from == to)
						{
							return null;
						}
						at[role] = to;
						Vector2 point = center(to);
						return Call("MoveCinematicUnitF", Array(Unit(role), Call("RoomPosition", Array(Number(point.x), Number(point.y))), step["running"].AsBool));
					case "animate":
						return Call("Instant", Call("PlayInstantAnimation", Array(Unit(role), step["clip"].Value)));
					case "face":
						string face = step["face"].Value;
						if (face != "Left" && face != "Right")
						{
							string other = Role(face);
							if (other == null || !at.ContainsKey(other) || !at.ContainsKey(role))
							{
								return Skip();
							}
							face = center(at[other]).x < center(at[role]).x ? "Left" : "Right";
						}
						return Call("LookAt", Array(Array(Unit(role)), face));
					case "comment":
						lines++;
						string key = made.name.ToLowerInvariant() + "." + lines;
						string commentId = step["commentId"].Value;
						foreach (KeyValuePair<string, Dictionary<string, string>> table in translations)
						{
							if (table.Key != TextLanguages.English && !string.IsNullOrEmpty(commentId) && table.Value.TryGetValue("ENCOUNTER_COMMENT_" + commentId + "_TEXT", out string text) && text.Length > 0)
							{
								made.texts.Add((table.Key, key, text));
							}
						}
						JSONObject line = new JSONObject();
						line["loc"] = "C";
						line["id"] = lines;
						line["en"] = step["text"].Value;
						return Call("ShowComment", Array(role, line, Number(step["seconds"].AsFloat)));
					default:
						return null;
				}
			}

			private JSONNode Skip()
			{
				skipped++;
				return null;
			}

			/// <summary>The role of a Lab actor: hero:N the party's seat N, combatant:&lt;row&gt; the row's id, cinematic:&lt;id&gt; the id; null for the exploration's trigger units or nothing.</summary>
			private static string Role(string actor)
			{
				if (string.IsNullOrEmpty(actor) || actor == "trigger" || actor.StartsWith("nontrigger:", StringComparison.Ordinal))
				{
					return null;
				}
				if (actor.StartsWith("hero:", StringComparison.Ordinal))
				{
					return "party." + actor.Substring("hero:".Length);
				}
				int colon = actor.IndexOf(':');
				return colon >= 0 ? actor.Substring(colon + 1) : actor;
			}

			private static JSONObject Unit(string role)
			{
				return Call("FindCinematicUnit", role);
			}

			private static JSONObject Call(string method, JSONNode arguments)
			{
				JSONObject call = new JSONObject();
				call[method] = arguments;
				return call;
			}

			private static JSONArray Array(params JSONNode[] items)
			{
				JSONArray array = new JSONArray();
				foreach (JSONNode item in items)
				{
					array.Add(item);
				}
				return array;
			}
		}
	}
}
