using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Art;
using UnityEngine;

namespace Lokr.Studio.Maps
{
	/// <summary>One of a mod's maps being changed on the map screen (assets/scenario/&lt;name&gt;/map.json and its art): its map.json (MapSpec) changed in place by each step (nodes placed, moved, renamed and added; roads connected, bent, straightened and turned round; stops; the camera's box; its own art and size; the base; music; a plain surface; zoom; roads drawn; scenery: MapDraft.Scenery.cs), every step one step of Undo; what it means worked out by the game's own code (ModMaps.Build, then MapGraphBuilder.Build: the roads' curves, the stops and their names, the camera's box); Save writes the map.json, the art and the pictures read this session in its folder, whole or not at all, and raises the mod's gameApi when the map names music (3.29) or uses the settings of 3.31.</summary>
	public sealed partial class MapDraft
	{
		/// <summary>The folder, under the mod's assets, a new map's folder goes in (the game's scenario bundle's name).</summary>
		public const string Folder = "scenario";

		/// <summary>The most changes Undo goes back.</summary>
		public const int MostUndo = 100;

		/// <summary>How far, in the map's units, Fit leaves the camera's box beyond the outermost nodes.</summary>
		public const float FitPadding = 1.5f;

		/// <summary>The nearest a stop dragged or typed comes to its road's first node, as a share of the way.</summary>
		public const float FirstStop = 0.05f;

		/// <summary>The nearest a stop dragged or typed comes to its road's last node, as a share of the way (the game's builder fails on a stop at the very end).</summary>
		public const float LastStop = 0.95f;

		/// <summary>The content API a map naming music needs (map.json's "music" is read since 3.29).</summary>
		public const int MusicMajor = 3;

		/// <summary>The minor content API a map naming music needs.</summary>
		public const int MusicMinor = 29;

		/// <summary>What the game's builder made of the map: its graph (nodes, stops and roads as a run walks them), the box its camera keeps inside, and why it couldn't be built.</summary>
		public sealed class Built
		{
			public MapGraph Graph;

			public Rect? CameraBox;

			public string Problem;

			public double Ms;
		}

		private sealed class Kept
		{
			public string map;

			public ArtImage art;

			public string artName;

			public Dictionary<string, Adventures.AtlasArt> pictures;
		}

		private readonly List<Kept> undo = new List<Kept>();

		private readonly List<Kept> redo = new List<Kept>();

		private ArtImage art;

		private string artName;

		private string saved;

		private Built built;

		private string builtKey;

		private Texture2D artTexture;

		private string artKey;

		/// <summary>A draft over a map held in memory in a folder of the mod's (a spawnable piece's, whose board is a map of one piece: PieceDraft), not read from nor saved as a map.json.</summary>
		public static MapDraft InFolder(string modRoot, string id, string folder, MapSpec map, bool isNew)
		{
			return new MapDraft(modRoot, id, folder, map, isNew);
		}

		private MapDraft(string modRoot, string id, string folder, MapSpec map, bool isNew)
		{
			ModRoot = modRoot;
			Id = id;
			FolderPath = folder;
			Map = map;
			IsNew = isNew;
			saved = isNew ? null : State();
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The map's name: its folder's, which adventures name it by (mapPrefab).</summary>
		public string Id { get; }

		/// <summary>The map's folder (its map.json and art).</summary>
		public string FolderPath { get; }

		/// <summary>The map's file.</summary>
		public string FilePath => Path.Combine(FolderPath, ModAssets.MapFile);

		/// <summary>The map as its map.json holds it (changed in place by the draft's steps).</summary>
		public MapSpec Map { get; private set; }

		/// <summary>Whether it was made here and never saved.</summary>
		public bool IsNew { get; private set; }

		/// <summary>Called after every change, Undo and Redo.</summary>
		public event Action Changed;

		/// <summary>Whether Undo has a change to go back.</summary>
		public bool CanUndo => undo.Count > 0;

		/// <summary>Whether Redo has a change undone to do again.</summary>
		public bool CanRedo => redo.Count > 0;

		/// <summary>Whether it differs from what was last saved (one never saved always does).</summary>
		public bool Unsaved => saved == null || saved != State();

		/// <summary>Where a mod's map of a name is (or would be) kept: its existing folder (assets/scenario/&lt;name&gt;/ or maps/&lt;name&gt;/, at the mod's root or in a package), else assets/scenario/&lt;name&gt;/ at its root.</summary>
		public static string FolderOf(string modRoot, string id)
		{
			string file = Adventures.AtlasFiles.Maps(modRoot).FirstOrDefault(f => f.Id == id)?.Path;
			return file != null ? Path.GetDirectoryName(file) : Path.Combine(modRoot, ModFolders.Assets, Folder, id);
		}

		/// <summary>One of the mod's maps read from its map.json; throws FormatException when it isn't a map.json (not JSON, not an object).</summary>
		public static MapDraft Open(string modRoot, string id)
		{
			string folder = FolderOf(modRoot, id);
			MapSpec map = MapSpec.Parse(File.ReadAllText(Path.Combine(folder, ModAssets.MapFile)), out List<string> problems) ?? throw new FormatException(string.Join("; ", problems));
			return new MapDraft(modRoot, id, folder, map, false);
		}

		/// <summary>The camera's box an empty plain map starts with, in the map's units.</summary>
		public static readonly Rect EmptyBox = new Rect(-10f, -6f, 20f, 12f);

		/// <summary>A new map of the mod's own (not written until saved): a copy of a shipped map (its nodes and roads as the game's export writes them, built on that map's look), or, without one, an empty map on a base: a start and a boss node and no roads, on a plain surface of our own with plain roads and the EmptyBox (empty means empty), or on the base's art when onGameArt.</summary>
		public static MapDraft New(string modRoot, string id, string fromGame, string emptyBase = null, bool onGameArt = false)
		{
			MapSpec map = null;
			string exported = string.IsNullOrEmpty(fromGame) ? null : GameMaps.Export(fromGame);
			if (exported != null)
			{
				map = MapSpec.Parse(exported, out List<string> _);
			}
			if (map == null)
			{
				map = new MapSpec { baseMap = string.IsNullOrEmpty(emptyBase) ? ModMaps.DefaultBase : emptyBase };
				map.nodes.Add(new MapSpec.Node { id = "start", position = new Vector2(-6f, 0f) });
				map.nodes.Add(new MapSpec.Node { id = "boss", position = new Vector2(6f, 0f) });
				if (!onGameArt)
				{
					map.plain = new JSONBool(true);
					map.roads = new JSONString(MapRoads.Plain);
					map.bounds = EmptyBox;
				}
			}
			return new MapDraft(modRoot, id, FolderOf(modRoot, id), map, true);
		}

		/// <summary>A draft of a map from its text (tests, or a map read elsewhere); null when it isn't a map.json.</summary>
		public static MapDraft OfText(string modRoot, string id, string text)
		{
			MapSpec map = MapSpec.Parse(text, out List<string> _);
			return map == null ? null : new MapDraft(modRoot, id, FolderOf(modRoot, id), map, false);
		}

		/// <summary>What the game's builder makes of the map as it is now (worked out again only when the map or its art changed): its graph, camera's box and problem.</summary>
		public Built Build()
		{
			string key = GraphText() + "|" + ArtKey();
			if (built != null && builtKey == key)
			{
				return built;
			}
			Stopwatch watch = Stopwatch.StartNew();
			Built made = new Built();
			GameObject map = null;
			try
			{
				GameBundles.Ensure();
				map = ModMaps.Build(JSONNode.Parse(GraphText()), Id, _ => MapLooks.SpriteOf(ArtTexture()));
				MapContentData data = map.GetComponent<MapContentData>();
				made.Graph = MapGraphBuilder.Build(data);
				made.CameraBox = ModMaps.CameraArea(data);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				made.Problem = exception is FormatException ? exception.Message : exception.GetType().Name + ": " + exception.Message;
			}
			finally
			{
				if (map != null)
				{
					UnityEngine.Object.DestroyImmediate(map);
				}
			}
			made.Ms = watch.Elapsed.TotalMilliseconds;
			built = made;
			builtKey = key;
			return made;
		}

		/// <summary>The map's own art as a texture (read this session, else its file in the map's folder), or null when it has none or it can't be read.</summary>
		public Texture2D ArtTexture()
		{
			string key = ArtKey();
			if (artTexture != null && artKey == key)
			{
				return artTexture;
			}
			if (artTexture != null)
			{
				UnityEngine.Object.DestroyImmediate(artTexture);
			}
			artTexture = null;
			artKey = key;
			if (Map.background == null)
			{
				return null;
			}
			if (art != null && artName == Map.background)
			{
				artTexture = HeroPortraitsPanel.Texture(art, artName);
				return artTexture;
			}
			string file = ArtFile(Map.background);
			if (file == null)
			{
				return null;
			}
			Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = Map.background, wrapMode = TextureWrapMode.Clamp };
			if (!texture.LoadImage(File.ReadAllBytes(file)))
			{
				UnityEngine.Object.DestroyImmediate(texture);
				return null;
			}
			artTexture = texture;
			return artTexture;
		}

		/// <summary>The file of an image of the map's folder by name (PNG or JPEG, as the game finds one), or null.</summary>
		public string ArtFile(string name)
		{
			if (string.IsNullOrEmpty(name) || !Directory.Exists(FolderPath))
			{
				return null;
			}
			return Directory.GetFiles(FolderPath).FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p), name, StringComparison.OrdinalIgnoreCase) && Adventures.AtlasFiles.PictureExtensions.Contains(Path.GetExtension(p).ToLowerInvariant()));
		}

		/// <summary>Whether its own art was read this session and isn't saved yet.</summary>
		public bool ArtPending => art != null && artName == Map.background;

		/// <summary>Adds a node at a place (its id the first free of node1, node2, ...); its id.</summary>
		public string AddNode(Vector2 at)
		{
			string id = FreeId("node");
			Remember();
			Map.nodes.Add(new MapSpec.Node { id = id, position = Rounded(at) });
			Done();
			return id;
		}

		/// <summary>Takes a node off the map with every road to or from it; false when it has none of the id.</summary>
		public bool RemoveNode(string id)
		{
			MapSpec.Node node = Map.NodeOf(id);
			if (node == null)
			{
				return false;
			}
			Remember();
			Map.nodes.Remove(node);
			Map.connections.RemoveAll(r => r.from == id || r.to == id);
			Done();
			return true;
		}

		/// <summary>Keeps the map as it is for Undo before a drag (MoveNodeLive, MovePointLive, BoundsLive, MoveStopLive), which then is one step.</summary>
		public void BeginDrag()
		{
			Remember();
		}

		/// <summary>Moves a node to a place while it is dragged, its roads' ends with it (one step of Undo with the BeginDrag before it).</summary>
		public void MoveNodeLive(string id, Vector2 at)
		{
			if (Place(id, at))
			{
				Changed?.Invoke();
			}
		}

		/// <summary>Moves a node to a place, its roads' ends with it (one step of Undo); false when it has none of the id.</summary>
		public bool MoveNode(string id, Vector2 at)
		{
			if (Map.NodeOf(id) == null)
			{
				return false;
			}
			Remember();
			Place(id, at);
			Done();
			return true;
		}

		/// <summary>Gives a node another id, its roads following; the problem in words when the id is empty, has characters a node id can't, or is another node's (null when renamed).</summary>
		public string RenameNode(string id, string to)
		{
			MapSpec.Node node = Map.NodeOf(id);
			to = (to ?? "").Trim();
			if (node == null || to == id)
			{
				return null;
			}
			if (to.Length == 0)
			{
				return StudioText.Get("map.why.id_empty");
			}
			if (to.Any(c => char.IsWhiteSpace(c) || c == '"' || c == '\\'))
			{
				return StudioText.Get("map.why.id_chars");
			}
			if (Map.NodeOf(to) != null)
			{
				return StudioText.Get("map.why.id_taken", ("id", to));
			}
			Remember();
			node.id = to;
			foreach (MapSpec.Road road in Map.connections)
			{
				if (road.from == id)
				{
					road.from = to;
				}
				if (road.to == id)
				{
					road.to = to;
				}
			}
			Done();
			return null;
		}

		/// <summary>Connects two nodes with a straight road (its ends at the two nodes); false when they are the same, either isn't there, or a road joins them already.</summary>
		public bool Connect(string from, string to)
		{
			MapSpec.Node a = Map.NodeOf(from);
			MapSpec.Node b = Map.NodeOf(to);
			if (a == null || b == null || a == b || RoadBetween(from, to) != null)
			{
				return false;
			}
			Remember();
			Map.connections.Add(new MapSpec.Road { from = from, to = to, points = new List<Vector2> { a.position, b.position } });
			Done();
			return true;
		}

		/// <summary>The road joining two nodes either way, or null.</summary>
		public MapSpec.Road RoadBetween(string a, string b)
		{
			return Map.connections.FirstOrDefault(r => r.from == a && r.to == b || r.from == b && r.to == a);
		}

		/// <summary>Takes a road off the map; false when it isn't on it.</summary>
		public bool RemoveRoad(int road)
		{
			if (road < 0 || road >= Map.connections.Count)
			{
				return false;
			}
			Remember();
			Map.connections.RemoveAt(road);
			Done();
			return true;
		}

		/// <summary>Adds a bend to a road at a place, between the two points it lies nearest the line of; the new point's index, or -1.</summary>
		public int AddBend(int road, Vector2 at)
		{
			if (road < 0 || road >= Map.connections.Count)
			{
				return -1;
			}
			MapSpec.Road made = Map.connections[road];
			List<Vector2> points = Ends(made);
			int after = 0;
			float best = float.MaxValue;
			for (int i = 0; i < points.Count - 1; i++)
			{
				float distance = DistanceToSegment(at, points[i], points[i + 1]);
				if (distance < best)
				{
					best = distance;
					after = i;
				}
			}
			Remember();
			made.points = points;
			made.points.Insert(after + 1, Rounded(at));
			Done();
			return after + 1;
		}

		/// <summary>Moves a bend of a road while it is dragged (one step of Undo with the BeginDrag before it); its ends follow their nodes, so only bends move.</summary>
		public void MovePointLive(int road, int point, Vector2 at)
		{
			if (IsBend(road, point))
			{
				Map.connections[road].points[point] = Rounded(at);
				Changed?.Invoke();
			}
		}

		/// <summary>Takes a bend off a road; false when it isn't one.</summary>
		public bool RemoveBend(int road, int point)
		{
			if (!IsBend(road, point))
			{
				return false;
			}
			Remember();
			Map.connections[road].points.RemoveAt(point);
			Done();
			return true;
		}

		/// <summary>Takes every bend off a road, so it runs straight from node to node; false when it has none.</summary>
		public bool Straighten(int road)
		{
			if (road < 0 || road >= Map.connections.Count)
			{
				return false;
			}
			MapSpec.Road made = Map.connections[road];
			List<Vector2> ends = Ends(made);
			List<Vector2> straight = new List<Vector2> { ends[0], ends[ends.Count - 1] };
			if (made.points.SequenceEqual(straight))
			{
				return false;
			}
			Remember();
			made.points = straight;
			Done();
			return true;
		}

		/// <summary>Turns a road round: from and to swapped, its points and stops in the other order (each stop where it was).</summary>
		public bool TurnAround(int road)
		{
			if (road < 0 || road >= Map.connections.Count)
			{
				return false;
			}
			Remember();
			MapSpec.Road made = Map.connections[road];
			string from = made.from;
			made.from = made.to;
			made.to = from;
			made.points.Reverse();
			if (made.intermediates != null)
			{
				made.intermediates = made.intermediates.Select(at => Round(1f - at)).Reverse().ToList();
			}
			Done();
			return true;
		}

		/// <summary>The shares of the way a road's stops are at as the game reads them (none given: one in the middle).</summary>
		public static List<float> StopsOf(MapSpec.Road road)
		{
			return road.intermediates ?? new List<float> { 0.5f };
		}

		/// <summary>Sets a road's stops to a count, spread evenly along it (0: none; 1: the game's one in the middle, written as the game's default when that is what it was).</summary>
		public void SetStopCount(int road, int count)
		{
			if (road < 0 || road >= Map.connections.Count || count < 0)
			{
				return;
			}
			MapSpec.Road made = Map.connections[road];
			List<float> spread = Enumerable.Range(1, count).Select(i => Round(i / (float)(count + 1))).ToList();
			if (StopsOf(made).SequenceEqual(spread))
			{
				return;
			}
			Remember();
			made.intermediates = count == 1 && made.intermediates == null ? null : spread;
			Done();
		}

		/// <summary>Moves one of a road's stops to a share of the way while it is dragged (kept between the stops beside it; one step of Undo with the BeginDrag before it).</summary>
		public void MoveStopLive(int road, int stop, float at)
		{
			if (road < 0 || road >= Map.connections.Count)
			{
				return;
			}
			MapSpec.Road made = Map.connections[road];
			List<float> stops = new List<float>(StopsOf(made));
			if (stop < 0 || stop >= stops.Count)
			{
				return;
			}
			float least = stop == 0 ? FirstStop : stops[stop - 1] + 0.02f;
			float most = stop == stops.Count - 1 ? LastStop : stops[stop + 1] - 0.02f;
			stops[stop] = Round(Mathf.Clamp(at, least, Mathf.Max(least, most)));
			made.intermediates = stops;
			Changed?.Invoke();
		}

		/// <summary>Sets a road's stops to shares of the way, each kept between FirstStop and LastStop, sorted (one step of Undo).</summary>
		public void SetStops(int road, IEnumerable<float> stops)
		{
			if (road < 0 || road >= Map.connections.Count)
			{
				return;
			}
			Remember();
			Map.connections[road].intermediates = stops.Select(s => Round(Mathf.Clamp(s, FirstStop, LastStop))).OrderBy(s => s).ToList();
			Done();
		}

		/// <summary>Sets the box the camera keeps inside (null: the base's, or its own art's).</summary>
		public void SetBounds(Rect? box)
		{
			Remember();
			Map.bounds = Box(box);
			Done();
		}

		/// <summary>Sets the camera's box while a corner is dragged (one step of Undo with the BeginDrag before it).</summary>
		public void BoundsLive(Rect box)
		{
			Map.bounds = Box(box);
			Changed?.Invoke();
		}

		/// <summary>Fits the camera's box round the nodes with room to spare (FitPadding); false without nodes.</summary>
		public bool FitBounds()
		{
			if (Map.nodes.Count == 0)
			{
				return false;
			}
			float minX = Map.nodes.Min(n => n.position.x) - FitPadding;
			float minY = Map.nodes.Min(n => n.position.y) - FitPadding;
			float maxX = Map.nodes.Max(n => n.position.x) + FitPadding;
			float maxY = Map.nodes.Max(n => n.position.y) + FitPadding;
			SetBounds(Rect.MinMaxRect(minX, minY, maxX, maxY));
			return true;
		}

		/// <summary>Builds the map on another of the game's maps (its node and road objects, music, layering and, unless it has its own, its art).</summary>
		public void SetBase(string baseMap)
		{
			if (string.IsNullOrEmpty(baseMap) || baseMap == Map.Base)
			{
				return;
			}
			Remember();
			Map.baseMap = baseMap;
			Done();
		}

		/// <summary>Gives the map its own art (a picture read this session, written as a PNG in its folder on Save) at a pixels per unit (0: as wide as the base's art).</summary>
		public void SetArt(ArtImage image, float pixelsPerUnit)
		{
			if (image == null)
			{
				return;
			}
			Remember();
			artName = AtlasSafe(Id + "_map");
			art = image;
			Map.plain = null;
			Map.background = artName;
			Map.pixelsPerUnit = pixelsPerUnit > 0f ? pixelsPerUnit : (float?)null;
			Done();
		}

		/// <summary>Sets its own art's pixels per unit (0: as wide as the base's art).</summary>
		public void SetPixelsPerUnit(float pixelsPerUnit)
		{
			float? to = pixelsPerUnit > 0f ? pixelsPerUnit : (float?)null;
			if (Map.pixelsPerUnit == to)
			{
				return;
			}
			Remember();
			Map.pixelsPerUnit = to;
			Done();
		}

		/// <summary>Keeps the base's scenery over its own art, or not.</summary>
		public void SetKeepDecorations(bool keep)
		{
			if ((Map.keepDecorations ?? false) == keep)
			{
				return;
			}
			Remember();
			Map.keepDecorations = keep ? true : (bool?)null;
			Done();
		}

		/// <summary>Goes back to the base's art.</summary>
		public void ClearArt()
		{
			if (Map.background == null)
			{
				return;
			}
			Remember();
			Map.background = null;
			Map.pixelsPerUnit = null;
			Map.keepDecorations = null;
			Done();
		}

		/// <summary>Sets the song the map plays in place of its base's (null: the base's).</summary>
		public void SetMusic(string track)
		{
			track = string.IsNullOrWhiteSpace(track) ? null : track.Trim();
			if (Map.music == track)
			{
				return;
			}
			Remember();
			Map.music = track;
			Done();
		}

		/// <summary>Changes the map in place by a step of the holder's (a battlefield's settings kept among the map's others: BattlefieldDraft), one step of Undo unless live (a drag after BeginDrag); change says whether it changed anything; whether it did.</summary>
		public bool ChangeMap(Func<MapSpec, bool> change, bool live = false)
		{
			Kept before = live ? null : Keep();
			if (!change(Map))
			{
				return false;
			}
			if (!live)
			{
				undo.Add(before);
				if (undo.Count > MostUndo)
				{
					undo.RemoveAt(0);
				}
				redo.Clear();
			}
			Done();
			return true;
		}

		/// <summary>Goes back one change.</summary>
		public bool Undo()
		{
			return Step(undo, redo);
		}

		/// <summary>Does the last change undone again.</summary>
		public bool Redo()
		{
			return Step(redo, undo);
		}

		/// <summary>Writes the map into the mod, whole or not at all (ModChange): its map.json and its own art read this session as a PNG in its folder; then its mod's gameApi raised when it names music (NeedsApi). The files written. Throws what ModChange throws.</summary>
		public List<string> Save()
		{
			string file = FilePath;
			string text = Map.Write();
			List<(string path, byte[] bytes)> files = new List<(string, byte[])>();
			if (ArtPending)
			{
				files.Add((Path.Combine(FolderPath, artName + ".png"), ArtPng.Encode(art, System.IO.Compression.CompressionLevel.Optimal)));
			}
			List<string> stale = new List<string>();
			files.AddRange(PictureWrites(stale));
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
			art = null;
			artName = null;
			artKey = null;
			pictures.Clear();
			IsNew = false;
			saved = State();
			NeedsApi(ModRoot, Map);
			NeedsFormatApi(ModRoot, Map);
			StudioEvents.Raise("map.saved", ("map", Id));
			Changed?.Invoke();
			return writes.Concat(stale).ToList();
		}

		/// <summary>Raises a mod's mod.json "gameApi" to 3.29 when the map names music and the mod names an older version or none (an older game reads no "music"); whether it was raised (a mod.json that can't be read or written is left as it is, logged).</summary>
		public static bool NeedsApi(string modRoot, MapSpec map)
		{
			if (map?.music == null)
			{
				return false;
			}
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string _);
			if (manifest == null || !manifest.NeedApi(MusicMajor, MusicMinor))
			{
				return false;
			}
			string why = manifest.Save(modRoot);
			if (why != null)
			{
				UnityEngine.Debug.LogWarning("STUDIO_MAP couldn't raise the gameApi of " + modRoot + ": " + why);
				return false;
			}
			UnityEngine.Debug.Log("STUDIO_MAP " + modRoot + " gameApi raised to " + MusicMajor + "." + MusicMinor + " (a map naming music)");
			return true;
		}

		/// <summary>A place rounded as the atlas rounds one (four decimals).</summary>
		public static Vector2 Rounded(Vector2 at)
		{
			return new Vector2(Round(at.x), Round(at.y));
		}

		/// <summary>The first id of a stem not taken by a node (stem1, stem2, ...).</summary>
		public string FreeId(string stem)
		{
			for (int i = 1; ; i++)
			{
				string id = stem + i;
				if (Map.NodeOf(id) == null)
				{
					return id;
				}
			}
		}

		/// <summary>A road's points with its ends at its nodes (the game draws a road with fewer than two points straight from node to node).</summary>
		public List<Vector2> Ends(MapSpec.Road road)
		{
			List<Vector2> points = new List<Vector2>(road.points);
			MapSpec.Node a = Map.NodeOf(road.from);
			MapSpec.Node b = Map.NodeOf(road.to);
			if (points.Count < 2)
			{
				points = new List<Vector2> { a?.position ?? Vector2.zero, b?.position ?? Vector2.zero };
			}
			return points;
		}

		/// <summary>Whether a point of a road is a bend (not one of its ends).</summary>
		public bool IsBend(int road, int point)
		{
			return road >= 0 && road < Map.connections.Count && point > 0 && point < Map.connections[road].points.Count - 1;
		}

		private bool Place(string id, Vector2 at)
		{
			MapSpec.Node node = Map.NodeOf(id);
			if (node == null)
			{
				return false;
			}
			Vector2 to = Rounded(at);
			node.position = to;
			foreach (MapSpec.Road road in Map.connections)
			{
				if (road.points.Count < 2)
				{
					continue;
				}
				if (road.from == id)
				{
					road.points[0] = to;
				}
				if (road.to == id)
				{
					road.points[road.points.Count - 1] = to;
				}
			}
			return true;
		}

		private static float DistanceToSegment(Vector2 at, Vector2 a, Vector2 b)
		{
			Vector2 along = b - a;
			float t = along.sqrMagnitude <= 0f ? 0f : Mathf.Clamp01(Vector2.Dot(at - a, along) / along.sqrMagnitude);
			return Vector2.Distance(at, a + along * t);
		}

		private static Rect? Box(Rect? box)
		{
			if (!box.HasValue || box.Value.width <= 0f || box.Value.height <= 0f)
			{
				return null;
			}
			return Rect.MinMaxRect(Round(box.Value.xMin), Round(box.Value.yMin), Round(box.Value.xMax), Round(box.Value.yMax));
		}

		private static float Round(float value)
		{
			return (float)Math.Round(value, 4);
		}

		private static string AtlasSafe(string name)
		{
			return Adventures.AtlasDraft.Safe(name);
		}

		private string ArtKey()
		{
			return (Map.background ?? "") + "|" + (art != null && artName == Map.background ? "pending:" + art.GetHashCode() : ArtFile(Map.background) ?? "");
		}

		private string State()
		{
			return Map.Write() + "\n" + (ArtPending ? artName + ":" + art.GetHashCode() : "") + "\n" + PicturesKey();
		}

		private Kept Keep()
		{
			return new Kept { map = Map.Write(), art = art, artName = artName, pictures = new Dictionary<string, Adventures.AtlasArt>(pictures, StringComparer.Ordinal) };
		}

		private void Remember()
		{
			undo.Add(Keep());
			if (undo.Count > MostUndo)
			{
				undo.RemoveAt(0);
			}
			redo.Clear();
		}

		private void Done()
		{
			Changed?.Invoke();
		}

		private bool Step(List<Kept> from, List<Kept> to)
		{
			if (from.Count == 0)
			{
				return false;
			}
			Kept back = from[from.Count - 1];
			from.RemoveAt(from.Count - 1);
			to.Add(Keep());
			Map = MapSpec.Parse(back.map, out List<string> _) ?? Map;
			art = back.art;
			artName = back.artName;
			pictures = back.pictures ?? new Dictionary<string, Adventures.AtlasArt>(StringComparer.Ordinal);
			Changed?.Invoke();
			return true;
		}
	}
}
