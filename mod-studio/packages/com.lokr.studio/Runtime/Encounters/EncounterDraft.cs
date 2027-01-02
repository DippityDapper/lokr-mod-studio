using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Characters;
using Lokr.Studio.Drafts;
using UnityEngine;

namespace Lokr.Studio.Encounters
{
	/// <summary>An encounter of a mod being changed on the encounter screen, held as the game's file holds it (its JSON tree, every key kept: what the screen doesn't change stays as it is, reads guarded by HasKey so nothing is made by reading): one of the mod's own (encounters/&lt;id&gt;.json), or one of the game's changed by the mod (encounters/&lt;id&gt;.patch.json holding only what differs, GamePatch); a new empty one brings its own empty place (a board.json written beside it on its first Save); its lines' other languages the mod's strings by the keys the game looks them up by (&lt;encounter&gt;.&lt;n&gt; in lower case); every change one step of Undo.</summary>
	public sealed class EncounterDraft : JsonDraft
	{
		/// <summary>The width and height in hexes of an empty fight's own place.</summary>
		public static readonly Vector2Int EmptySize = new Vector2Int(Battlefields.BattlefieldDraft.EmptyWidth, Battlefields.BattlefieldDraft.EmptyHeight);

		/// <summary>The content API minor a fight's music, zoom range or scenery steps need (3.32).</summary>
		public const int FightMinor = 32;

		private readonly string path;

		private EncounterDraft(string modRoot, string id, JSONNode json, JSONNode game, string path, bool isNew) : base(modRoot, id, json, null, isNew)
		{
			GameFile = game;
			this.path = path;
			Opened();
		}

		/// <summary>The game's encounter it changes (its file's tree), or null for one of the mod's own.</summary>
		public JSONNode GameFile { get; }

		/// <summary>Whether it is one of the game's changed by the mod (saved as a patch of the game's file).</summary>
		public bool ChangesGame => GameFile != null;

		private JSONNode newBoard;

		private string newBoardName;

		/// <summary>The board.json of the empty place a new empty fight brings, written on its first Save while the fight is fought on it (null: none, written already, or another place picked since).</summary>
		public JSONNode NewBoard => newBoard != null && Battlefield == newBoardName ? newBoard : null;

		/// <summary>Where the place it brings is written.</summary>
		public string NewBoardPath => NewBoard == null ? null : EncounterFiles.BoardPath(ModRoot, newBoardName);

		/// <summary>The file it is saved into.</summary>
		public override string FilePath => path;

		/// <summary>The battlefield it plays on: its file's, else the one of its name (as the game reads it).</summary>
		public string Battlefield => Json.HasKey("battlefield") && Json["battlefield"].IsString && Json["battlefield"].Value.Length > 0 ? Json["battlefield"].Value : Id;

		/// <summary>A new fight of the mod's own (not written until saved) on an empty place of its own (the battlefield screen's Empty: BattlefieldDraft.EmptySpec, EmptySize hexes every one walkable, the party's four places at its left, nothing else), no units, no music until one is picked.</summary>
		public static EncounterDraft Empty(string modRoot, string id)
		{
			JSONObject json = new JSONObject();
			json["id"] = id;
			json["battlefield"] = id;
			json["music"] = Ironhide.Legends.Model.Content.Encounters.EncounterMusic.None;
			EncounterDraft draft = new EncounterDraft(modRoot, id, json, null, EncounterFiles.PathOf(modRoot, id), true);
			draft.newBoard = Battlefields.BattlefieldDraft.EmptySpec();
			draft.newBoardName = id;
			return draft;
		}

		/// <summary>A new fight of the mod's own on a place there is (a game battlefield or one of the mod's), with nothing of its own yet.</summary>
		public static EncounterDraft On(string modRoot, string id, string battlefield)
		{
			JSONObject json = new JSONObject();
			json["id"] = id;
			json["battlefield"] = string.IsNullOrEmpty(battlefield) ? id : battlefield;
			return new EncounterDraft(modRoot, id, json, null, EncounterFiles.PathOf(modRoot, id), true);
		}

		/// <summary>A new fight of the mod's own copied from one of the game's (everything it has, under the new id, on the game's battlefield); throws FormatException when the game has no such encounter.</summary>
		public static EncounterDraft Copy(string modRoot, string id, string gameId)
		{
			JSONObject json = EncounterFiles.GameEncounter(gameId) ?? throw new FormatException("the game has no encounter " + gameId);
			string battlefield = json.HasKey("battlefield") && json["battlefield"].IsString ? json["battlefield"].Value : gameId;
			JSONObject copy = new JSONObject();
			copy["id"] = id;
			copy["battlefield"] = battlefield;
			foreach (KeyValuePair<string, JSONNode> pair in json.Linq)
			{
				if (pair.Key != "id" && pair.Key != "battlefield")
				{
					copy[pair.Key] = pair.Value.Clone();
				}
			}
			return new EncounterDraft(modRoot, id, copy, null, EncounterFiles.PathOf(modRoot, id), true);
		}

		/// <summary>One of the game's encounters as the mod changes it (its patch merged in when it has one; nothing written until saved); throws FormatException when the game has none or the patch can't be read.</summary>
		public static EncounterDraft ChangeGame(string modRoot, string gameId)
		{
			JSONObject game = EncounterFiles.GameEncounter(gameId) ?? throw new FormatException("the game has no encounter " + gameId);
			string patch = EncounterFiles.PatchPath(modRoot, gameId);
			JSONNode merged = game;
			if (File.Exists(patch))
			{
				JSONNode read = CharacterJson.Read(File.ReadAllText(patch));
				if (CharacterJson.Missing(read) || !read.IsObject)
				{
					throw new FormatException(Path.GetFileName(patch) + " isn't a JSON object");
				}
				merged = GamePatch.Apply(game, read);
			}
			return new EncounterDraft(modRoot, gameId, merged.Clone(), game, patch, false);
		}

		/// <summary>One of the mod's encounters read from its file (changesGame: its patch of the game's); throws FormatException when the file isn't a JSON object.</summary>
		public static EncounterDraft Open(string modRoot, string id, bool changesGame)
		{
			if (changesGame)
			{
				return ChangeGame(modRoot, id);
			}
			string file = EncounterFiles.PathOf(modRoot, id);
			JSONNode read = CharacterJson.Read(File.ReadAllText(file));
			if (CharacterJson.Missing(read) || !read.IsObject)
			{
				throw new FormatException(Path.GetFileName(file) + " isn't a JSON object");
			}
			return new EncounterDraft(modRoot, id, read, null, file, false);
		}

		/// <summary>What its file would hold now: the whole encounter, or the patch of the game's holding only what differs ("{}" when nothing does).</summary>
		public override string FileText()
		{
			if (!ChangesGame)
			{
				return CharacterJson.Write(Json);
			}
			JSONObject patch = GamePatch.Diff(GameFile, Json);
			return GamePatch.Empty(patch) ? "{}\n" : CharacterJson.Write(patch);
		}

		/// <summary>Its file as the game would read it once saved (the game's file with the patch merged in, for a change of one).</summary>
		public JSONNode AsGameReads()
		{
			return ChangesGame ? GamePatch.Apply(GameFile, CharacterJson.Read(FileText())) : Json.Clone();
		}

		/// <summary>Whether the patch of a game encounter holds nothing (it changes nothing; always false for one of the mod's own).</summary>
		public bool PatchEmpty => ChangesGame && GamePatch.Empty(GamePatch.Diff(GameFile, Json));

		/// <summary>The files as the program's content reads them while unsaved (full path to text): the encounter's file, and the place a new empty fight brings.</summary>
		public Dictionary<string, string> Edits()
		{
			Dictionary<string, string> edits = new Dictionary<string, string>(StringComparer.Ordinal) { [Path.GetFullPath(FilePath)] = FileText() };
			if (NewBoard != null)
			{
				edits[NewBoardPath] = CharacterJson.Write(NewBoard);
			}
			return edits;
		}

		/// <summary>None: an encounter names no pictures of its own.</summary>
		public override HashSet<string> PicturesUsed()
		{
			return new HashSet<string>(StringComparer.Ordinal);
		}

		/// <summary>A field of the encounter, or null when it hasn't one (read without making it).</summary>
		public JSONNode Field(string key)
		{
			return Json.HasKey(key) ? Json[key] : null;
		}

		/// <summary>A text field of the encounter, or null.</summary>
		public string Text(string key)
		{
			JSONNode value = Field(key);
			return value != null && value.IsString ? value.Value : null;
		}

		/// <summary>Sets a field of the encounter (null takes it out), one step of Undo; whether it changed.</summary>
		public bool Set(string key, JSONNode value)
		{
			return Change(json =>
			{
				JSONNode had = json.HasKey(key) ? json[key] : null;
				if (value == null ? had == null : had != null && GamePatch.Same(had, value))
				{
					return false;
				}
				if (value == null)
				{
					json.Remove(key);
				}
				else
				{
					json[key] = value.Clone();
				}
				return true;
			});
		}

		/// <summary>A list field (spawns, rules, events, stages, scripts, enemyGroups) as a list: its items when it is one, the one value when it is a single value (rules and scripts may be), else empty; a copy.</summary>
		public List<JSONNode> List(string key)
		{
			JSONNode value = Field(key);
			if (value == null || value.IsNull)
			{
				return new List<JSONNode>();
			}
			return value.IsArray ? value.Children.Select(c => c.Clone()).ToList() : new List<JSONNode> { value.Clone() };
		}

		/// <summary>Sets a list field from items (none takes it out), one step of Undo; whether it changed.</summary>
		public bool SetList(string key, IEnumerable<JSONNode> items)
		{
			List<JSONNode> list = (items ?? Enumerable.Empty<JSONNode>()).Where(i => i != null).ToList();
			if (list.Count == 0)
			{
				return Set(key, null);
			}
			JSONArray array = new JSONArray();
			foreach (JSONNode item in list)
			{
				array.Add(item.Clone());
			}
			return Set(key, array);
		}

		/// <summary>Changes one item of a list field (index past its end adds it; null takes it out), one step of Undo; whether it changed.</summary>
		public bool SetItem(string key, int index, JSONNode item)
		{
			List<JSONNode> list = List(key);
			if (index < 0 || index > list.Count || item == null && index == list.Count)
			{
				return false;
			}
			if (index == list.Count)
			{
				list.Add(item);
			}
			else if (item == null)
			{
				list.RemoveAt(index);
			}
			else
			{
				list[index] = item;
			}
			return SetList(key, list);
		}

		/// <summary>Moves one item of a list field by a number of places (kept inside it), one step of Undo; where it is now.</summary>
		public int MoveItem(string key, int index, int by)
		{
			List<JSONNode> list = List(key);
			int to = Math.Max(0, Math.Min(list.Count - 1, index + by));
			if (index < 0 || index >= list.Count || to == index)
			{
				return index;
			}
			JSONNode moved = list[index];
			list.RemoveAt(index);
			list.Insert(to, moved);
			SetList(key, list);
			return to;
		}

		/// <summary>The names of its cinematics, in its file's order.</summary>
		public List<string> CinematicNames => Field("cinematics") != null && Field("cinematics").IsObject ? Field("cinematics").Linq.Select(p => p.Key).ToList() : new List<string>();

		/// <summary>The names of its dialogs, in its file's order.</summary>
		public List<string> DialogNames => Field("dialogs") != null && Field("dialogs").IsObject ? Field("dialogs").Linq.Select(p => p.Key).ToList() : new List<string>();

		/// <summary>A node of its tree by a path of keys and list places from its root (null when there is none); not a copy.</summary>
		public JSONNode At(StepPath where)
		{
			JSONNode node = Json;
			foreach (object part in where?.Parts ?? new List<object>())
			{
				if (node == null)
				{
					return null;
				}
				if (part is string key)
				{
					node = node.IsObject && node.HasKey(key) ? node[key] : null;
				}
				else if (part is int index)
				{
					node = node.IsArray && index >= 0 && index < node.Count ? node[index] : null;
				}
			}
			return node;
		}

		/// <summary>Sets the node at a path (the lists and objects on the way made; null takes it out of its list or object), one step of Undo; whether it changed.</summary>
		public bool SetAt(StepPath where, JSONNode value)
		{
			if (where == null || where.Parts.Count == 0)
			{
				return false;
			}
			return Change(json =>
			{
				JSONNode parent = json;
				for (int i = 0; i < where.Parts.Count - 1; i++)
				{
					object part = where.Parts[i];
					object next = where.Parts[i + 1];
					JSONNode child;
					if (part is string key)
					{
						if (!parent.IsObject)
						{
							return false;
						}
						if (!parent.HasKey(key) || !(next is int ? parent[key].IsArray : parent[key].IsObject))
						{
							if (value == null)
							{
								return false;
							}
							parent[key] = next is int ? (JSONNode)new JSONArray() : new JSONObject();
						}
						child = parent[key];
					}
					else
					{
						int index = (int)part;
						if (!parent.IsArray || index < 0 || index >= parent.Count)
						{
							return false;
						}
						child = parent[index];
					}
					parent = child;
				}
				object last = where.Parts[where.Parts.Count - 1];
				if (last is string name)
				{
					if (!parent.IsObject)
					{
						return false;
					}
					if (value == null)
					{
						if (!parent.HasKey(name))
						{
							return false;
						}
						parent.Remove(name);
						return true;
					}
					if (parent.HasKey(name) && GamePatch.Same(parent[name], value))
					{
						return false;
					}
					parent[name] = value.Clone();
					return true;
				}
				int at = (int)last;
				if (!parent.IsArray || at < 0 || at > parent.Count || value == null && at == parent.Count)
				{
					return false;
				}
				if (value == null)
				{
					parent.Remove(at);
					return true;
				}
				if (at == parent.Count)
				{
					parent.Add(value.Clone());
					return true;
				}
				if (GamePatch.Same(parent[at], value))
				{
					return false;
				}
				parent[at] = value.Clone();
				return true;
			});
		}

		/// <summary>Inserts a node into the list at a path's parent, at the path's place (its end when past it), one step of Undo; whether it was.</summary>
		public bool InsertAt(StepPath where, JSONNode value)
		{
			if (where == null || where.Parts.Count == 0 || value == null || !(where.Parts[where.Parts.Count - 1] is int at))
			{
				return false;
			}
			StepPath list = where.Parent;
			JSONNode found = At(list);
			List<JSONNode> items = found != null && found.IsArray ? found.Children.Select(c => c.Clone()).ToList() : new List<JSONNode>();
			items.Insert(Math.Max(0, Math.Min(items.Count, at)), value);
			JSONArray array = new JSONArray();
			foreach (JSONNode item in items)
			{
				array.Add(item);
			}
			return SetAt(list, array);
		}

		/// <summary>Moves a node of a list by a number of places (kept inside it), one step of Undo; its path now.</summary>
		public StepPath MoveAt(StepPath where, int by)
		{
			if (where == null || where.Parts.Count == 0 || !(where.Parts[where.Parts.Count - 1] is int index))
			{
				return where;
			}
			StepPath list = where.Parent;
			JSONNode found = At(list);
			if (found == null || !found.IsArray)
			{
				return where;
			}
			List<JSONNode> items = found.Children.Select(c => c.Clone()).ToList();
			int to = Math.Max(0, Math.Min(items.Count - 1, index + by));
			if (to == index)
			{
				return where;
			}
			JSONNode moved = items[index];
			items.RemoveAt(index);
			items.Insert(to, moved);
			JSONArray array = new JSONArray();
			foreach (JSONNode item in items)
			{
				array.Add(item);
			}
			SetAt(list, array);
			return list.Child(to);
		}

		/// <summary>A line's text ({"loc": kind, "id": n, "en": text}) in a language: English from the file, another language the mod's strings by the game's key (&lt;encounter&gt;.&lt;n&gt;), as changed here; a plain string as it is; null when none.</summary>
		public string Line(JSONNode value, string language)
		{
			if (value == null)
			{
				return null;
			}
			if (value.IsString)
			{
				return value.Value;
			}
			if (!value.IsObject || !value.HasKey("loc"))
			{
				return null;
			}
			if (language == null || language == Texts.TextLanguages.English)
			{
				return value.HasKey("en") ? value["en"].Value : null;
			}
			return value.HasKey("id") && value["id"].IsNumber ? Text(LineKey(value["id"].AsInt), language) : null;
		}

		/// <summary>The key the game looks a line of the encounter up by in a mod's strings: its id in lower case, a dot and its number.</summary>
		public string LineKey(int number)
		{
			return Id.ToLowerInvariant() + "." + number;
		}

		/// <summary>A new line of a kind ("C" a comment, "D" a dialog line, "R" a reply, "N" a narrator) with English text, numbered past every number the encounter uses.</summary>
		public JSONObject NewLine(string kind, string english)
		{
			JSONObject line = new JSONObject();
			line["loc"] = kind;
			line["id"] = NextNumber();
			line["en"] = english ?? "";
			return line;
		}

		/// <summary>The next free line number (one past the highest its lines use).</summary>
		public int NextNumber()
		{
			return Numbers(Json).DefaultIfEmpty(0).Max() + 1;
		}

		/// <summary>Whether it holds something of content API 3.32 (its music, a zoom range, a Scenery or SpawnPiece step): saving it raises the mod's gameApi.</summary>
		public static bool NeedsApi32(JSONNode encounter)
		{
			if (encounter == null || !encounter.IsObject)
			{
				return false;
			}
			if (encounter.HasKey("music") || encounter.HasKey("camera") && encounter["camera"].IsObject && encounter["camera"].HasKey("zooms"))
			{
				return true;
			}
			return Calls(encounter).Any(name => name == "Scenery" || name == "SpawnPiece");
		}

		/// <summary>Every method name a tree calls ({"Method": args} anywhere in it).</summary>
		public static IEnumerable<string> Calls(JSONNode node)
		{
			if (node == null)
			{
				yield break;
			}
			if (node.IsObject)
			{
				if (node.Count == 1)
				{
					yield return node.Linq.First().Key;
				}
				foreach (JSONNode child in node.Children)
				{
					foreach (string name in Calls(child))
					{
						yield return name;
					}
				}
			}
			else if (node.IsArray)
			{
				foreach (JSONNode child in node.Children)
				{
					foreach (string name in Calls(child))
					{
						yield return name;
					}
				}
			}
		}

		/// <summary>Writes the place a new empty fight brings (once), raises the mod's gameApi to 3.32 when the encounter needs it, and says it was saved.</summary>
		protected override void AfterSave()
		{
			if (NewBoard != null)
			{
				string board = NewBoardPath;
				string text = Battlefields.BattlefieldDraft.Write(NewBoard);
				if (!File.Exists(board))
				{
					ModChange.Run(new List<string> { board }, new List<string>(), ModRoot, change => change.Write(board, text));
				}
				newBoard = null;
			}
			if (NeedsApi32(Json))
			{
				RaiseApi(ModRoot, FightMinor);
			}
			StudioEvents.Raise("encounter.saved", ("encounter", Id));
		}

		/// <summary>Raises a mod's mod.json "gameApi" to 3.minor (never past the game's) when it names an older one; whether it was raised.</summary>
		public static bool RaiseApi(string modRoot, int minor)
		{
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string _);
			int wanted = Math.Min(minor, ContentApiVersion.Minor);
			if (manifest == null || !manifest.NeedApi(ContentApiVersion.Major, wanted))
			{
				return false;
			}
			string why = manifest.Save(modRoot);
			if (why != null)
			{
				Debug.LogWarning("STUDIO_ENCOUNTER couldn't raise the gameApi of " + modRoot + ": " + why);
				return false;
			}
			return true;
		}

		private static IEnumerable<int> Numbers(JSONNode value)
		{
			if (value == null)
			{
				yield break;
			}
			if (value.IsObject && value.HasKey("loc") && value.HasKey("id") && value["id"].IsNumber)
			{
				yield return value["id"].AsInt;
			}
			if (value.IsObject || value.IsArray)
			{
				foreach (JSONNode child in value.Children)
				{
					foreach (int number in Numbers(child))
					{
						yield return number;
					}
				}
			}
		}
	}

	/// <summary>Where a node is in an encounter's tree: the keys and list places from its root ("events", 0, "steps", 2).</summary>
	public sealed class StepPath
	{
		/// <summary>Its parts, each a key (string) or a list place (int).</summary>
		public readonly List<object> Parts;

		/// <summary>A path of parts.</summary>
		public StepPath(params object[] parts)
		{
			Parts = (parts ?? new object[0]).ToList();
		}

		/// <summary>The path of the node holding it (the root's is empty).</summary>
		public StepPath Parent => new StepPath(Parts.Take(Math.Max(0, Parts.Count - 1)).ToArray());

		/// <summary>The path of a part under it.</summary>
		public StepPath Child(object part)
		{
			return new StepPath(Parts.Concat(new[] { part }).ToArray());
		}

		/// <summary>Its list place at its end, or -1 when it ends with a key.</summary>
		public int Index => Parts.Count > 0 && Parts[Parts.Count - 1] is int at ? at : -1;

		/// <summary>Whether two paths name the same node.</summary>
		public bool Same(StepPath other)
		{
			return other != null && other.Parts.Count == Parts.Count && Parts.Zip(other.Parts, (a, b) => Equals(a, b)).All(s => s);
		}

		/// <summary>The path in words for a log ("events/0/steps/2").</summary>
		public override string ToString()
		{
			return string.Join("/", Parts);
		}
	}
}
