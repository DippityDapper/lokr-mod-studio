using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Content.Quests;
using Lokr.Studio.Adventures;
using Lokr.Studio.Items;
using Lokr.Studio.Maps;
using UnityEngine;

namespace Lokr.Studio.Quests
{
	/// <summary>The map steps of quest JSON (content API 3.31, the game's quest-json.md "Map steps": camera, scenery, spawn, effect, sound, shake, wait, comic) and the achievement helper step, in a modder's words: each made, read and said; the old helper forms of wait, shake and comic still read; what is wrong with one is the game's own words (JsonContext.StepProblem).</summary>
	public static class QuestMapSteps
	{
		/// <summary>The seconds a camera step takes unless it says (the game's).</summary>
		public const float CameraTime = JsonContext.CameraTime;

		/// <summary>The view height a camera step's "A view height" starts at, in map units.</summary>
		public const double FirstHeight = 6.0;

		/// <summary>How high the camera's view can be on a map, in its units, nearest and farthest, as the game keeps it (ModMaps.ZoomRange over the map's box at a wide screen: its own "zoom", else the game's, the farthest its box allows and the nearest half that); null when the map can't be built.</summary>
		public static float[] ViewRange(MapDraft map)
		{
			if (map == null)
			{
				return null;
			}
			Rect? box = map.Map.bounds ?? map.Build().CameraBox;
			if (box == null)
			{
				return null;
			}
			(float nearest, float farthest) = Ironhide.Legends.View.Map.ModMaps.ZoomRange(box.Value, AtlasBoard.Aspect, map.Map.Zoom);
			return new[] { nearest, farthest };
		}

		/// <summary>The view height a camera step's "A view height" starts at on a map: the nearest its range allows, rounded up to a half (so the step shows a change), else FirstHeight.</summary>
		public static double StartHeight(float[] range)
		{
			return range == null || range.Length != 2 ? FirstHeight : Math.Ceiling(range[0] * 2.0) / 2.0;
		}

		/// <summary>What a scenery step does to its piece, in the game's words (show, hide, play, state).</summary>
		public static IReadOnlyList<string> SceneryActions => JsonContext.SceneryActions;

		/// <summary>The kind the game reads a step as (the first of its keys in the game's order, JsonContext.StepKinds), or null.</summary>
		public static string GameKind(JSONNode step)
		{
			return step != null && step.IsObject ? JsonContext.StepKinds.FirstOrDefault(step.HasKey) : null;
		}

		/// <summary>What is wrong with a step's JSON in the game's words (JsonContext.StepProblem), or null when the game reads it.</summary>
		public static string Problem(JSONNode step)
		{
			return JsonContext.StepProblem(step);
		}

		/// <summary>Whether the game plays a step on the running map on its own (Try this step in the game): one of its map steps or a helper step.</summary>
		public static bool PlaysAlone(JSONNode step)
		{
			string kind = GameKind(step);
			return kind != null && (JsonContext.MapStepKinds.Contains(kind) || kind == "helper");
		}

		/// <summary>Whether a quest holds a step of content API 3.31 (a map step, or the achievement step, whose helper takes functions): saving it raises the mod's gameApi.</summary>
		public static bool NeedsApi31(JSONNode quest)
		{
			JSONNode cinematics = quest != null && quest.IsObject && quest.HasKey("cinematics") ? quest["cinematics"] : null;
			if (cinematics == null || !cinematics.IsObject)
			{
				return false;
			}
			return cinematics.Children.Where(c => c.IsArray).SelectMany(c => c.Children).Any(step => JsonContext.MapStepKinds.Contains(GameKind(step)) || QuestSteps.IsHelper(step, AchievementHelper));
		}

		/// <summary>A camera step: to a node (null: where the camera is), a zoom (a view height in map units, "in", "out", or null: kept) over seconds (null: the game's CameraTime).</summary>
		public static JSONObject Camera(string node, JSONNode zoom, double? time)
		{
			JSONObject camera = new JSONObject();
			if (!string.IsNullOrEmpty(node))
			{
				camera["node"] = node;
			}
			if (zoom != null)
			{
				camera["zoom"] = zoom.Clone();
			}
			if (time.HasValue)
			{
				camera["time"] = Math.Round(time.Value, 2);
			}
			JSONObject step = new JSONObject();
			step["camera"] = camera;
			return step;
		}

		/// <summary>A scenery step: a piece (by id) shown, hidden, played from its start or switched to one of its looks (state).</summary>
		public static JSONObject Scenery(string piece, string action, string state)
		{
			JSONObject step = new JSONObject();
			step["scenery"] = piece ?? "";
			step["do"] = action ?? "show";
			if (action == "state")
			{
				step["state"] = string.IsNullOrEmpty(state) ? "default" : state;
			}
			return step;
		}

		/// <summary>A spawn step: a piece.json folder's or a picture's name put on a node (null: the quest's), moved by an offset in map units, its id for later scenery steps (null: its name).</summary>
		public static JSONObject Spawn(string name, string node, Vector2? offset, string id)
		{
			JSONObject step = new JSONObject();
			step["spawn"] = name ?? "";
			Place(step, node, offset);
			if (!string.IsNullOrEmpty(id) && id != name)
			{
				step["id"] = id;
			}
			return step;
		}

		/// <summary>An effect step: an effect played on a node (null: the quest's), moved by an offset in map units.</summary>
		public static JSONObject Effect(string name, string node, Vector2? offset)
		{
			JSONObject step = new JSONObject();
			step["effect"] = name ?? "";
			Place(step, node, offset);
			return step;
		}

		/// <summary>A step of one name (sound, comic).</summary>
		public static JSONObject Named(string kind, string name)
		{
			JSONObject step = new JSONObject();
			step[kind] = name ?? "";
			return step;
		}

		/// <summary>A step of seconds (wait, shake), in the new form.</summary>
		public static JSONObject Seconds(string kind, double seconds)
		{
			JSONObject step = new JSONObject();
			step[kind] = Math.Max(0.0, Math.Round(seconds, 2));
			return step;
		}

		/// <summary>The achievement step (the game's AchievementIncrement helper): adds an amount to an achievement's progress, by its id.</summary>
		public static JSONObject Achievement(string id, int amount)
		{
			return QuestSteps.Helper(AchievementHelper, id ?? "", Math.Max(1, amount));
		}

		/// <summary>The helper method the achievement step names.</summary>
		public const string AchievementHelper = "AchievementIncrement";

		/// <summary>The old helper methods of the wait, shake and comic steps (read, never written).</summary>
		public static readonly Dictionary<string, string> OldHelpers = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["wait"] = "Sleep",
			["shake"] = "ShakeCamera",
			["comic"] = "ShowComic"
		};

		/// <summary>Whether a step is of a kind written in the new form ({"wait": 1}) or the old helper form ({"helper": "Sleep", "args": [1]}).</summary>
		public static bool IsEither(JSONNode step, string kind)
		{
			return GameKind(step) == kind || OldHelpers.TryGetValue(kind, out string helper) && QuestSteps.IsHelper(step, helper);
		}

		/// <summary>A wait's or shake's seconds, in either form, or null.</summary>
		public static double? SecondsOf(JSONNode step, string kind)
		{
			JSONNode value = GameKind(step) == kind ? step[kind] : QuestSteps.Arg(step, 0);
			return value != null && value.IsNumber ? value.AsDouble : (double?)null;
		}

		/// <summary>A comic's, sound's or other named step's name, in either form, or null.</summary>
		public static string NameOf(JSONNode step, string kind)
		{
			JSONNode value = GameKind(step) == kind ? step[kind] : QuestSteps.Arg(step, 0);
			return value != null && value.IsString ? value.Value : null;
		}

		/// <summary>The node a camera, spawn or effect step names, or null (the camera's place, or the quest's node).</summary>
		public static string NodeOf(JSONNode step)
		{
			JSONNode holder = GameKind(step) == "camera" ? step["camera"] : step;
			return holder != null && holder.IsObject && holder.HasKey("node") && holder["node"].IsString ? holder["node"].Value : null;
		}

		/// <summary>A spawn's or effect's offset in map units, or null.</summary>
		public static Vector2? OffsetOf(JSONNode step)
		{
			if (step == null || !step.IsObject || !step.HasKey("offset") || !step["offset"].IsArray || step["offset"].Count < 2)
			{
				return null;
			}
			return new Vector2(step["offset"][0].AsFloat, step["offset"][1].AsFloat);
		}

		/// <summary>A camera step's zoom as written (a number, "in" or "out"), or null.</summary>
		public static JSONNode ZoomOf(JSONNode step)
		{
			JSONNode camera = GameKind(step) == "camera" ? step["camera"] : null;
			return camera != null && camera.IsObject && camera.HasKey("zoom") ? camera["zoom"] : null;
		}

		/// <summary>A camera step's seconds, or null when it takes the game's CameraTime.</summary>
		public static double? TimeOf(JSONNode step)
		{
			JSONNode camera = GameKind(step) == "camera" ? step["camera"] : null;
			return camera != null && camera.IsObject && camera.HasKey("time") && camera["time"].IsNumber ? camera["time"].AsDouble : (double?)null;
		}

		/// <summary>A text field of a step (scenery's piece and do, a spawn's id...), or null.</summary>
		public static string Text(JSONNode step, string key)
		{
			return step != null && step.IsObject && step.HasKey(key) && step[key].IsString ? step[key].Value : null;
		}

		/// <summary>The piece a spawn step names it by (its id, else its name), or null.</summary>
		public static string SpawnedId(JSONNode step)
		{
			return GameKind(step) != "spawn" ? null : Text(step, "id") ?? Text(step, "spawn");
		}

		/// <summary>A camera step in words: where it goes, how near and how long.</summary>
		public static string CameraWords(JSONNode step)
		{
			string node = NodeOf(step);
			string seconds = Seconds(TimeOf(step) ?? CameraTime);
			string zoom = ZoomWords(ZoomOf(step));
			if (node != null && zoom != null)
			{
				return StudioText.Get("quest.step.camera.words", ("node", node), ("zoom", zoom), ("seconds", seconds));
			}
			if (node != null)
			{
				return StudioText.Get("quest.step.camera.words_node", ("node", node), ("seconds", seconds));
			}
			return StudioText.Get("quest.step.camera.words_zoom", ("zoom", zoom ?? StudioText.Get("quest.step.camera.zoom_kept")), ("seconds", seconds));
		}

		/// <summary>A camera step's zoom in words (closer, farther, a view so many map units high), or null when it keeps its zoom.</summary>
		public static string ZoomWords(JSONNode zoom)
		{
			if (zoom == null)
			{
				return null;
			}
			if (zoom.IsNumber)
			{
				return StudioText.Get("quest.step.camera.zoom_height", ("height", Seconds(zoom.AsDouble)));
			}
			return zoom.Value == "in" ? StudioText.Get("quest.step.camera.zoom_in") : zoom.Value == "out" ? StudioText.Get("quest.step.camera.zoom_out") : zoom.Value;
		}

		/// <summary>A scenery step in words: show, hide, play or switch the piece to a look.</summary>
		public static string SceneryWords(JSONNode step)
		{
			string piece = Text(step, "scenery") ?? "";
			switch (Text(step, "do"))
			{
				case "hide": return StudioText.Get("quest.step.scenery.words_hide", ("piece", piece));
				case "play": return StudioText.Get("quest.step.scenery.words_play", ("piece", piece));
				case "state": return StudioText.Get("quest.step.scenery.words_state", ("piece", piece), ("state", Text(step, "state") ?? ""));
				default: return StudioText.Get("quest.step.scenery.words_show", ("piece", piece));
			}
		}

		/// <summary>A scenery step's action in words, as its chips say it.</summary>
		public static string ActionName(string action)
		{
			switch (action)
			{
				case "hide": return StudioText.Get("quest.step.scenery.hide");
				case "play": return StudioText.Get("quest.step.scenery.play");
				case "state": return StudioText.Get("quest.step.scenery.state");
				default: return StudioText.Get("quest.step.scenery.show");
			}
		}

		/// <summary>A spawn step in words: what is put where, moved how far, under what id.</summary>
		public static string SpawnWords(JSONNode step)
		{
			string name = Text(step, "spawn") ?? "";
			string node = NodeOf(step);
			string words = node == null ? StudioText.Get("quest.step.spawn.words_here", ("name", name)) : StudioText.Get("quest.step.spawn.words", ("name", name), ("node", node));
			words = WithOffset(words, OffsetOf(step));
			string id = Text(step, "id");
			return id != null && id != name ? StudioText.Get("quest.step.spawn.called", ("words", words), ("id", id)) : words;
		}

		/// <summary>An effect step in words: what plays where, moved how far.</summary>
		public static string EffectWords(JSONNode step)
		{
			string name = Text(step, "effect") ?? "";
			string node = NodeOf(step);
			string words = node == null ? StudioText.Get("quest.step.effect.words_here", ("name", name)) : StudioText.Get("quest.step.effect.words", ("name", name), ("node", node));
			return WithOffset(words, OffsetOf(step));
		}

		/// <summary>The achievement step in words.</summary>
		public static string AchievementWords(JSONNode step)
		{
			JSONNode amount = QuestSteps.Arg(step, 1);
			return StudioText.Get("quest.step.achievement.words", ("achievement", QuestSteps.Arg(step, 0)?.Value ?? ""), ("amount", amount != null && amount.IsNumber ? amount.AsInt : 1));
		}

		/// <summary>A number of seconds or map units as the words show it.</summary>
		public static string Seconds(double value)
		{
			return value.ToString("0.##", CultureInfo.InvariantCulture);
		}

		private static string WithOffset(string words, Vector2? offset)
		{
			return offset == null || offset.Value == Vector2.zero ? words : StudioText.Get("quest.step.at_offset", ("words", words), ("x", Seconds(offset.Value.x)), ("y", Seconds(offset.Value.y)));
		}

		private static void Place(JSONObject step, string node, Vector2? offset)
		{
			if (!string.IsNullOrEmpty(node))
			{
				step["node"] = node;
			}
			if (offset.HasValue && offset.Value != Vector2.zero)
			{
				JSONArray at = new JSONArray();
				at.Add(Math.Round(offset.Value.x, 2));
				at.Add(Math.Round(offset.Value.y, 2));
				step["offset"] = at;
			}
		}
	}

	/// <summary>What a quest's map steps can name, for their pickers and the map's preview: the map its adventure is on (its nodes and their places, its scenery pieces with their looks and places; a mod's own map as the mod has it, else the game's as the game's export writes it), the pieces the quest's own spawn steps put on it, and the mod's spawnable pieces and pictures.</summary>
	public sealed class QuestStepNames
	{
		private static readonly Dictionary<string, MapDraft> maps = new Dictionary<string, MapDraft>(StringComparer.Ordinal);

		/// <summary>The adventure whose map it is.</summary>
		public string Adventure;

		/// <summary>The map's id, or null when the adventure names none.</summary>
		public string Map;

		/// <summary>The map as read (a mod's own, or the game's export), or null.</summary>
		public MapDraft Draft;

		/// <summary>The map's nodes, in its order.</summary>
		public List<string> Nodes = new List<string>();

		/// <summary>The map's scenery pieces, by id.</summary>
		public List<string> Pieces = new List<string>();

		/// <summary>The spawn steps of the quest: each piece's id with the step.</summary>
		public List<KeyValuePair<string, JSONNode>> Spawned = new List<KeyValuePair<string, JSONNode>>();

		private List<string> spawnable;

		private List<string> pictures;

		/// <summary>The mod's spawnable pieces (piece.json folders), by name (read when first asked).</summary>
		public List<string> SpawnablePieces => spawnable ?? (spawnable = ModRoot == null ? new List<string>() : PieceFiles.Of(ModRoot).Select(p => p.Id).ToList());

		/// <summary>The mod's pictures (art/ and assets/images/: stills and animated folders), by name (read when first asked).</summary>
		public List<string> Pictures => pictures ?? (pictures = ModRoot == null ? new List<string>() : PicturesOf(ModRoot));

		/// <summary>The mod's folder.</summary>
		public string ModRoot;

		/// <summary>Every piece a scenery step can name: the map's, then those the quest's spawn steps put on it.</summary>
		public List<string> SceneryIds => Pieces.Concat(Spawned.Select(s => s.Key)).Distinct().ToList();

		/// <summary>What a quest's map steps can name on an adventure's map (the map read once a session; the mod's map read again when it changed on disk).</summary>
		public static QuestStepNames For(QuestDraft draft, string adventure)
		{
			QuestStepNames names = new QuestStepNames { Adventure = adventure, ModRoot = draft?.ModRoot };
			names.Map = MapOf(draft?.ModRoot, adventure);
			names.Draft = names.Map == null ? null : Read(draft?.ModRoot, names.Map);
			if (names.Draft != null)
			{
				names.Nodes = names.Draft.Map.nodes.Select(n => n.id).Where(n => !string.IsNullOrEmpty(n)).ToList();
				names.Pieces = names.Draft.Map.PieceIds;
			}
			if (draft != null)
			{
				foreach (string moment in QuestDraft.Moments)
				{
					foreach (JSONNode step in draft.Steps(moment).Children)
					{
						string id = QuestMapSteps.SpawnedId(step);
						if (!string.IsNullOrEmpty(id) && !names.Spawned.Any(s => s.Key == id))
						{
							names.Spawned.Add(new KeyValuePair<string, JSONNode>(id, step));
						}
					}
				}
			}
			return names;
		}

		/// <summary>The map an adventure is on: the mod's adventure's (or its change to one of the game's), else the game's; null when it names none.</summary>
		public static string MapOf(string modRoot, string adventure)
		{
			if (string.IsNullOrEmpty(adventure))
			{
				return null;
			}
			if (!string.IsNullOrEmpty(modRoot) && AdventureFiles.Of(modRoot).Any(a => a.Id == adventure))
			{
				try
				{
					string map = AdventureDraft.Open(modRoot, adventure).Map;
					if (!string.IsNullOrEmpty(map))
					{
						return map;
					}
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					Debug.LogWarning("STUDIO_QUEST couldn't read the adventure " + adventure + ": " + exception.Message);
				}
			}
			return GameAdventures.MapOf(adventure);
		}

		/// <summary>A map as a quest's steps see it: the mod's own (its map.json), else the game's export of it; null when neither is there.</summary>
		public static MapDraft Read(string modRoot, string map)
		{
			if (!string.IsNullOrEmpty(modRoot) && AtlasFiles.Maps(modRoot).Any(m => m.Id == map))
			{
				string file = Path.Combine(MapDraft.FolderOf(modRoot, map), ModAssets.MapFile);
				string key = modRoot + "|" + map + "|" + (File.Exists(file) ? File.GetLastWriteTimeUtc(file).Ticks : 0);
				if (!maps.TryGetValue(key, out MapDraft own))
				{
					try
					{
						own = MapDraft.Open(modRoot, map);
					}
					catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
					{
						own = null;
					}
					maps[key] = own;
				}
				return own;
			}
			string gameKey = "game|" + map;
			if (!maps.TryGetValue(gameKey, out MapDraft game))
			{
				string exported = null;
				try
				{
					exported = GameMaps.Export(map);
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_QUEST couldn't read the game's map " + map + ": " + exception.Message);
				}
				game = exported == null ? null : MapDraft.OfText(modRoot ?? "", map, exported);
				maps[gameKey] = game;
			}
			return game;
		}

		/// <summary>Forgets the maps read (tests).</summary>
		public static void Forget()
		{
			maps.Clear();
		}

		/// <summary>A node's place on the map, or null.</summary>
		public Vector2? PlaceOf(string node)
		{
			MapSpec.Node found = node == null ? null : Draft?.Map.NodeOf(node);
			return found == null ? (Vector2?)null : found.position;
		}

		/// <summary>A scenery piece's place: the map's piece's position, else where the quest's spawn step of that id puts it (its node and offset); null when neither says.</summary>
		public Vector2? PiecePlace(string id)
		{
			JSONNode piece = Draft?.Map.PieceOf(id);
			if (piece != null && piece.HasKey("position") && piece["position"].IsArray && piece["position"].Count >= 2)
			{
				return new Vector2(piece["position"][0].AsFloat, piece["position"][1].AsFloat);
			}
			JSONNode spawn = Spawned.FirstOrDefault(s => s.Key == id).Value;
			Vector2? node = spawn == null ? null : PlaceOf(QuestMapSteps.NodeOf(spawn));
			return node == null ? (Vector2?)null : node.Value + (QuestMapSteps.OffsetOf(spawn) ?? Vector2.zero);
		}

		/// <summary>The looks a scenery piece has, "default" (its own picture) first: the map's piece's states, else those of the piece.json a spawn step put there; none for a picture.</summary>
		public List<string> StatesOf(string id)
		{
			JSONNode piece = Draft?.Map.PieceOf(id);
			if (piece == null)
			{
				JSONNode spawn = Spawned.FirstOrDefault(s => s.Key == id).Value;
				string name = QuestMapSteps.Text(spawn, "spawn");
				string file = name == null || ModRoot == null ? null : PieceFiles.Of(ModRoot).FirstOrDefault(p => p.Id == name)?.Path;
				piece = file == null ? null : ItemFiles.ReadFile(file);
			}
			List<string> states = new List<string> { "default" };
			if (piece != null && piece.IsObject && piece.HasKey("states") && piece["states"].IsObject)
			{
				states.AddRange(piece["states"].Linq.Select(s => s.Key).Where(s => s != "default"));
			}
			return states;
		}

		/// <summary>The mod's pictures by name (art/ and assets/images/, as the game finds pictures: ModPictureFrames.Folders): its animated pictures' folders and its still images outside them, each name once.</summary>
		public static List<string> PicturesOf(string modRoot)
		{
			List<string> found = new List<string>();
			foreach (string root in ModPictureFrames.Folders(modRoot))
			{
				foreach (string folder in Directory.GetDirectories(root, "*", SearchOption.AllDirectories).OrderBy(d => d, StringComparer.Ordinal))
				{
					if (ModPictureFrames.IsAnimated(folder) && !Inside(root, folder, true))
					{
						found.Add(Path.GetFileName(folder));
					}
				}
				foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
				{
					if (ModPictureFrames.StillExtensions.Contains(Path.GetExtension(file).ToLowerInvariant()) && !Inside(root, Path.GetDirectoryName(file), false))
					{
						found.Add(Path.GetFileNameWithoutExtension(file));
					}
				}
			}
			return found.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
		}

		private static bool Inside(string root, string folder, bool above)
		{
			string parent = above ? Path.GetDirectoryName(folder) : folder;
			string top = root.TrimEnd(Path.DirectorySeparatorChar);
			while (parent != null && parent.Length > top.Length)
			{
				if (ModPictureFrames.IsAnimated(parent) || ModFlipbooks.IsFlipbook(parent))
				{
					return true;
				}
				parent = Path.GetDirectoryName(parent);
			}
			return false;
		}
	}
}
