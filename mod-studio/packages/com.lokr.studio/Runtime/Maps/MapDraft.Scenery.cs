using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Map;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Adventures;
using UnityEngine;

namespace Lokr.Studio.Maps
{
	/// <summary>What a new piece of scenery shows: a picture (still or animated), an effect (the mod's or the game's) or only a sound.</summary>
	public enum PieceKind
	{
		Picture,
		Effect,
		Sound
	}

	public sealed partial class MapDraft
	{
		/// <summary>The content API minor of the map settings Mod Studio writes since Part K ("plain", "zoom", "roads", a road's "road", "scenery", "groups"; 3.31).</summary>
		public const int SceneryMinor = 31;

		/// <summary>How far a new path's second point is from its first, in the map's units.</summary>
		public const float PathStep = 3f;

		private Dictionary<string, AtlasArt> pictures = new Dictionary<string, AtlasArt>(StringComparer.Ordinal);

		private int picturesVersion;

		/// <summary>A picture read this session for the map's scenery or roads (written into its folder on Save), by its name, or null.</summary>
		public AtlasArt PendingPicture(string name)
		{
			return name != null && pictures.TryGetValue(name, out AtlasArt art) ? art : null;
		}

		/// <summary>The names of the pictures read this session.</summary>
		public IEnumerable<string> PendingPictures => pictures.Keys;

		/// <summary>Changes each time a picture read this session is added or changed (the board's previews are made again).</summary>
		public int PicturesVersion => picturesVersion;

		/// <summary>The map.json the game's builder makes the map's graph from: the map without its scenery, groups and roads, which no node, stop or road of a run depends on (they are checked on their own: MapChecks).</summary>
		public string GraphText()
		{
			JSONNode scenery = Map.scenery;
			JSONNode groups = Map.groups;
			JSONNode roads = Map.roads;
			Map.scenery = null;
			Map.groups = null;
			Map.roads = null;
			try
			{
				return Map.Write();
			}
			finally
			{
				Map.scenery = scenery;
				Map.groups = groups;
				Map.roads = roads;
			}
		}

		/// <summary>The map's roads drawn by the game's own road renderer (MapRoads.Build, inside ModMaps.Build: each road's strip along the game's curve, plain ink or its picture tiled), its holder moved under a parent (the map's units at the parent's origin) and the rest of what was built let go; null when the map draws no roads or they can't be drawn (problem: the game's builder's words).</summary>
		public Transform BuildRoads(Transform parent, Func<string, MapRoads.Picture> roadPictures, out string problem)
		{
			problem = null;
			if (Map.roads == null)
			{
				return null;
			}
			MapSpec spec = Map.Copy();
			spec.scenery = null;
			spec.groups = null;
			GameObject map = null;
			try
			{
				GameBundles.Ensure();
				map = ModMaps.Build(spec.Json(), Id, _ => MapLooks.SpriteOf(ArtTexture()), null, roadPictures, null);
				Transform holder = map.transform.Find(MapRoads.Holder);
				if (holder == null)
				{
					return null;
				}
				holder.SetParent(parent, false);
				holder.localPosition = Vector3.zero;
				holder.localRotation = Quaternion.identity;
				holder.localScale = Vector3.one;
				return holder;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				problem = exception is FormatException ? exception.Message : exception.GetType().Name + ": " + exception.Message;
				return null;
			}
			finally
			{
				if (map != null)
				{
					UnityEngine.Object.DestroyImmediate(map);
				}
			}
		}

		/// <summary>Draws the map on a plain surface of our own (on: "plain": true, its own art and the base's scenery gone, the camera's box kept as it is now so the surface covers what was shown), or on the base's art again (off).</summary>
		public void SetPlain(bool on)
		{
			if (Map.IsPlain == on)
			{
				return;
			}
			Rect? box = on && !Map.bounds.HasValue ? Build().CameraBox : Map.bounds;
			Remember();
			if (on)
			{
				Map.plain = new JSONBool(true);
				Map.background = null;
				Map.pixelsPerUnit = null;
				Map.keepDecorations = null;
				Map.bounds = box.HasValue ? Rect.MinMaxRect(Round(box.Value.xMin), Round(box.Value.yMin), Round(box.Value.xMax), Round(box.Value.yMax)) : EmptyBox;
			}
			else
			{
				Map.plain = null;
			}
			Done();
		}

		/// <summary>Sets how near and far the camera zooms ([nearest, farthest], the heights of its view in the map's units; null: as the game's maps do), one step of Undo.</summary>
		public void SetZoom(float[] zoom)
		{
			if (Same(Map.Zoom, zoom))
			{
				return;
			}
			Remember();
			Map.zoom = ZoomNode(zoom);
			Done();
		}

		/// <summary>Sets the zoom while a frame's corner is dragged (one step of Undo with the BeginDrag before it).</summary>
		public void ZoomLive(float[] zoom)
		{
			Map.zoom = ZoomNode(zoom);
			Changed?.Invoke();
		}

		/// <summary>How the game draws the map's roads: null (none, as the game's maps paint theirs), "plain" ink, or a picture.</summary>
		public string RoadsKind => Map.roads == null ? null : Map.roads.IsString ? Map.roads.Value : Map.roads.IsObject && Map.roads.HasKey("picture") ? "picture" : Map.roads.IsObject ? MapRoads.Plain : "other";

		/// <summary>The picture the roads are drawn with, or null.</summary>
		public string RoadsPicture => Map.roads != null && Map.roads.IsObject && Map.roads.HasKey("picture") && Map.roads["picture"].IsString ? Map.roads["picture"].Value : null;

		/// <summary>Draws no roads (the game's maps paint theirs into their art).</summary>
		public void NoRoads()
		{
			if (Map.roads == null)
			{
				return;
			}
			Remember();
			Map.roads = null;
			Done();
		}

		/// <summary>Draws the roads as our own ink line ("roads": "plain"; a width kept when one was set).</summary>
		public void PlainRoads()
		{
			if (RoadsKind == MapRoads.Plain)
			{
				return;
			}
			Remember();
			Map.roads = new JSONString(MapRoads.Plain);
			Done();
		}

		/// <summary>Draws the roads with a picture of the modder's (still or animated: written into the map's folder on Save), tiled along each road, its width and tile kept when set; its name.</summary>
		public string PictureRoads(AtlasArt art)
		{
			if (art == null || art.Frames.Count == 0)
			{
				return null;
			}
			Remember();
			string name = Adventures.AtlasDraft.Safe(Id + "_road");
			SetPicture(name, art);
			JSONObject roads = Map.roads != null && Map.roads.IsObject ? (JSONObject)Map.roads.Clone() : new JSONObject();
			roads["picture"] = name;
			Map.roads = roads;
			Done();
			return name;
		}

		/// <summary>Sets a setting of the roads' picture ("width" or "tile", map units; 0 or less takes it off: the game's default), one step of Undo; false when the roads aren't drawn with a setting object.</summary>
		public bool SetRoadsNumber(string key, float value)
		{
			if (key != "width" && key != "tile" || Map.roads == null)
			{
				return false;
			}
			JSONObject roads = Map.roads.IsObject ? (JSONObject)Map.roads.Clone() : new JSONObject();
			if (value > 0f)
			{
				roads[key] = Math.Round((double)value, 4);
			}
			else
			{
				roads.Remove(key);
			}
			Remember();
			Map.roads = roads.Count == 0 ? (JSONNode)new JSONString(MapRoads.Plain) : roads;
			Done();
			return true;
		}

		/// <summary>Draws one road or not ("road": false on it: none drawn there, the party still walks it), one step of Undo.</summary>
		public void SetRoadDrawn(int road, bool drawn)
		{
			if (road < 0 || road >= Map.connections.Count || (Map.connections[road].road ?? true) == drawn)
			{
				return;
			}
			Remember();
			Map.connections[road].road = drawn ? (bool?)null : false;
			Done();
		}

		/// <summary>A new piece of scenery at a place: a picture of the modder's (art: written into the map's folder on Save, its name from the file), an effect by name, or only a sound by name; its id (the first free of the name's stem), or null when there is nothing to show.</summary>
		public string AddPiece(PieceKind kind, Vector2 at, string name, AtlasArt art = null)
		{
			if (kind == PieceKind.Picture && art == null && string.IsNullOrEmpty(name) || kind != PieceKind.Picture && string.IsNullOrWhiteSpace(name))
			{
				return null;
			}
			string stem = PieceStem(name, kind);
			string id = FreePieceId(stem);
			Remember();
			JSONObject piece = new JSONObject();
			piece["id"] = id;
			if (kind == PieceKind.Picture)
			{
				string picture = art != null ? FreePictureName(stem) : name;
				if (art != null)
				{
					SetPicture(picture, art);
				}
				piece["picture"] = picture;
			}
			else if (kind == PieceKind.Effect)
			{
				piece["effect"] = name.Trim();
			}
			else
			{
				piece["sound"] = name.Trim();
			}
			piece["position"] = Point(at);
			if (Map.scenery == null || !Map.scenery.IsArray)
			{
				Map.scenery = new JSONArray();
			}
			Map.scenery.Add(piece);
			Done();
			return id;
		}

		/// <summary>Takes a piece of scenery off the map; false when it has none of that id.</summary>
		public bool RemovePiece(string id)
		{
			JSONNode piece = Map.PieceOf(id);
			if (piece == null)
			{
				return false;
			}
			Remember();
			Map.scenery.Remove(piece);
			if (Map.scenery.Count == 0)
			{
				Map.scenery = null;
			}
			Done();
			return true;
		}

		/// <summary>Where a piece stands on the map, in its units: its position (the origin without one) and, on a path, its path's first point from there (where the game starts it).</summary>
		public Vector2 PlaceOf(string id)
		{
			JSONNode piece = Map.PieceOf(id);
			if (piece == null)
			{
				return Vector2.zero;
			}
			List<Vector2> path = ScenePieces.PathPoints(piece.HasKey("path") ? piece["path"] : null);
			return PositionOf(piece) + (path.Count > 0 ? path[0] : Vector2.zero);
		}

		/// <summary>A piece's position, the origin when it has none (ScenePieces.Build's).</summary>
		public static Vector2 PositionOf(JSONNode piece)
		{
			return piece != null && piece.HasKey("position") && ScenePieces.IsPoint(piece["position"]) ? new Vector2(piece["position"][0].AsFloat, piece["position"][1].AsFloat) : Vector2.zero;
		}

		/// <summary>Moves a piece so it stands at a place (its position moved, its path with it) while it is dragged (one step of Undo with the BeginDrag before it).</summary>
		public void MovePieceLive(string id, Vector2 at)
		{
			if (Place(Map.PieceOf(id), at))
			{
				Changed?.Invoke();
			}
		}

		/// <summary>Moves a piece so it stands at a place (its path with it), one step of Undo; false when it has none of that id.</summary>
		public bool MovePiece(string id, Vector2 at)
		{
			JSONNode piece = Map.PieceOf(id);
			if (piece == null)
			{
				return false;
			}
			Remember();
			Place(piece, at);
			Done();
			return true;
		}

		private bool Place(JSONNode piece, Vector2 at)
		{
			if (piece == null)
			{
				return false;
			}
			List<Vector2> path = ScenePieces.PathPoints(piece.HasKey("path") ? piece["path"] : null);
			Vector2 position = Rounded(at - (path.Count > 0 ? path[0] : Vector2.zero));
			JSONArray point = Point(position);
			if (piece.HasKey("position") && piece["position"].IsArray && piece["position"].Count == 3)
			{
				point.Add(piece["position"][2]);
			}
			piece["position"] = point;
			return true;
		}

		/// <summary>Gives a piece another id; the problem in words when the id is empty, has characters an id can't, or is another piece's (null when renamed).</summary>
		public string RenamePiece(string id, string to)
		{
			JSONNode piece = Map.PieceOf(id);
			to = (to ?? "").Trim();
			if (piece == null || to == id)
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
			if (Map.PieceOf(to) != null)
			{
				return StudioText.Get("map.why.piece_taken", ("id", to));
			}
			Remember();
			piece["id"] = to;
			Done();
			return null;
		}

		/// <summary>Changes a piece's settings in place, one step of Undo (change gets the piece's JSON object and says whether it changed anything); false when it has none of that id or nothing changed.</summary>
		public bool ChangePiece(string id, Func<JSONNode, bool> change)
		{
			JSONNode piece = Map.PieceOf(id);
			if (piece == null || change == null)
			{
				return false;
			}
			string before = piece.ToString();
			Kept kept = Keep();
			if (!change(piece) || piece.ToString() == before)
			{
				return false;
			}
			undo.Add(kept);
			if (undo.Count > MostUndo)
			{
				undo.RemoveAt(0);
			}
			redo.Clear();
			Done();
			return true;
		}

		/// <summary>Sets one of a piece's settings (null takes it off), one step of Undo.</summary>
		public bool SetPieceValue(string id, string key, JSONNode value)
		{
			return ChangePiece(id, piece => SetOrRemove(piece, key, value));
		}

		/// <summary>Sets a setting of an object inside a piece ("path", "click", "sound"; "click/then" for the click's then), made when missing, and taken off when it ends empty (null takes the setting off), one step of Undo.</summary>
		public bool SetPieceInner(string id, string inner, string key, JSONNode value)
		{
			return ChangePiece(id, piece =>
			{
				string[] way = inner.Split('/');
				JSONNode at = piece;
				List<(JSONNode parent, string key)> chain = new List<(JSONNode, string)>();
				foreach (string step in way)
				{
					if (!at.HasKey(step) || !at[step].IsObject)
					{
						if (value == null)
						{
							return false;
						}
						JSONNode made = new JSONObject();
						if (at.HasKey(step) && at[step].IsString && step == "sound")
						{
							made["name"] = at[step].Value;
						}
						at[step] = made;
					}
					chain.Add((at, step));
					at = at[step];
				}
				SetOrRemove(at, key, value);
				for (int i = chain.Count - 1; i >= 0; i--)
				{
					(JSONNode parent, string name) = chain[i];
					if (parent[name].Count == 0)
					{
						parent.Remove(name);
					}
				}
				return true;
			});
		}

		/// <summary>Gives a piece a path: two points from its place along the map, PathStep apart (a piece on a path stands at its first point); false when it has one.</summary>
		public bool AddPath(string id)
		{
			JSONNode piece = Map.PieceOf(id);
			if (piece == null || piece.HasKey("path"))
			{
				return false;
			}
			return ChangePiece(id, p =>
			{
				JSONObject path = new JSONObject();
				JSONArray points = new JSONArray();
				points.Add(Point(Vector2.zero));
				points.Add(Point(new Vector2(PathStep, 0f)));
				path["points"] = points;
				p["path"] = path;
				if (!p.HasKey("position"))
				{
					p["position"] = Point(Vector2.zero);
				}
				return true;
			});
		}

		/// <summary>Adds a point at the end of a piece's path, PathStep beyond its last the way the path goes; the new point's index, or -1.</summary>
		public int AddPathPoint(string id)
		{
			JSONNode piece = Map.PieceOf(id);
			List<Vector2> points = ScenePieces.PathPoints(piece != null && piece.HasKey("path") ? piece["path"] : null);
			if (points.Count == 0)
			{
				return -1;
			}
			Vector2 way = points.Count > 1 ? (points[points.Count - 1] - points[points.Count - 2]).normalized : Vector2.right;
			Vector2 next = points[points.Count - 1] + (way == Vector2.zero ? Vector2.right : way) * PathStep;
			ChangePiece(id, p =>
			{
				p["path"]["points"].Add(Point(Rounded(next)));
				return true;
			});
			return points.Count;
		}

		/// <summary>Takes a point off a piece's path (it keeps two at least); false when it can't.</summary>
		public bool RemovePathPoint(string id, int index)
		{
			JSONNode piece = Map.PieceOf(id);
			List<Vector2> points = ScenePieces.PathPoints(piece != null && piece.HasKey("path") ? piece["path"] : null);
			if (points.Count <= 2 || index < 0 || index >= points.Count)
			{
				return false;
			}
			return ChangePiece(id, p =>
			{
				p["path"]["points"].Remove(index);
				return true;
			});
		}

		/// <summary>Moves a point of a piece's path to a map place while it is dragged (kept from the piece's position; one step of Undo with the BeginDrag before it).</summary>
		public void MovePathPointLive(string id, int index, Vector2 at)
		{
			JSONNode piece = Map.PieceOf(id);
			List<Vector2> points = ScenePieces.PathPoints(piece != null && piece.HasKey("path") ? piece["path"] : null);
			if (index < 0 || index >= points.Count)
			{
				return;
			}
			piece["path"]["points"][index] = Point(Rounded(at - PositionOf(piece)));
			Changed?.Invoke();
		}

		/// <summary>A piece's path's points on the map, in its units (from its position), or none.</summary>
		public List<Vector2> PathOnMap(string id)
		{
			JSONNode piece = Map.PieceOf(id);
			Vector2 position = PositionOf(piece);
			return ScenePieces.PathPoints(piece != null && piece.HasKey("path") ? piece["path"] : null).Select(p => p + position).ToList();
		}

		/// <summary>The map's groups' names.</summary>
		public List<string> GroupNames => Map.groups != null && Map.groups.IsObject ? Map.groups.Linq.Select(g => g.Key).ToList() : new List<string>();

		/// <summary>A group's chance that one of its pieces shows each time the map loads, as the game reads it (ScenePieces.GroupChance).</summary>
		public float GroupChance(string name)
		{
			return Map.groups != null && Map.groups.IsObject && Map.groups.HasKey(name) ? ScenePieces.GroupChance(Map.groups[name]) : 1f;
		}

		/// <summary>Adds a group (its chance 1: one of its pieces always shows) under the first free name of a stem; its name.</summary>
		public string AddGroup(string stem = "group")
		{
			List<string> names = GroupNames;
			string name = Enumerable.Range(1, 1000).Select(i => stem + i).First(n => !names.Contains(n));
			Remember();
			JSONObject groups = Map.groups != null && Map.groups.IsObject ? (JSONObject)Map.groups : new JSONObject();
			groups[name] = new JSONObject();
			Map.groups = groups;
			Done();
			return name;
		}

		/// <summary>Sets a group's chance (0 to 1; 1 is written as the game's default, none), one step of Undo.</summary>
		public void SetGroupChance(string name, float chance)
		{
			if (Map.groups == null || !Map.groups.IsObject || !Map.groups.HasKey(name))
			{
				return;
			}
			chance = Mathf.Clamp01(chance);
			if (Mathf.Approximately(GroupChance(name), chance))
			{
				return;
			}
			Remember();
			JSONNode group = Map.groups[name].IsObject ? Map.groups[name] : new JSONObject();
			SetOrRemove(group, "chance", chance >= 1f ? null : new JSONNumber(Math.Round((double)chance, 4)));
			Map.groups[name] = group;
			Done();
		}

		/// <summary>Takes a group off the map, its pieces no longer in a group; false when there is none of that name.</summary>
		public bool RemoveGroup(string name)
		{
			if (Map.groups == null || !Map.groups.IsObject || !Map.groups.HasKey(name))
			{
				return false;
			}
			Remember();
			Map.groups.Remove(name);
			if (Map.groups.Count == 0)
			{
				Map.groups = null;
			}
			foreach (JSONNode piece in Map.Pieces.Where(p => p.HasKey("group") && p["group"].Value == name))
			{
				piece.Remove("group");
			}
			Done();
			return true;
		}

		/// <summary>Gives a piece's look (its own picture, a state's, a picture its click plays) a picture of the modder's (written into the map's folder on Save), one step of Undo; change sets the name on the piece; the picture's name.</summary>
		public string UsePicture(string id, AtlasArt art, string stem, Func<JSONNode, string, bool> change)
		{
			if (art == null || art.Frames.Count == 0 || Map.PieceOf(id) == null)
			{
				return null;
			}
			string name = FreePictureName(PieceStem(stem, PieceKind.Picture));
			Kept kept = Keep();
			SetPicture(name, art);
			if (!ChangePiece(id, piece => change(piece, name)))
			{
				pictures.Remove(name);
				return null;
			}
			undo[undo.Count - 1] = kept;
			return name;
		}

		/// <summary>The picture names what holds the draft uses besides its pieces and roads (a battlefield's background, props and edges: BattlefieldDraft), so they are written on Save and no new picture takes their name; null: none.</summary>
		public Func<IEnumerable<string>> OtherPictures;

		/// <summary>A picture of the modder's read this session (written into the draft's folder on Save) for a use of the holder's (change puts its name in the map: a battlefield's background, prop or edge), one step of Undo; its name, or null when nothing changed.</summary>
		public string AddPicture(AtlasArt art, string stem, Func<MapSpec, string, bool> change)
		{
			if (art == null || art.Frames.Count == 0)
			{
				return null;
			}
			string name = FreePictureName(PieceStem(stem, PieceKind.Picture));
			Kept kept = Keep();
			SetPicture(name, art);
			if (!change(Map, name))
			{
				pictures.Remove(name);
				picturesVersion++;
				return null;
			}
			undo.Add(kept);
			if (undo.Count > MostUndo)
			{
				undo.RemoveAt(0);
			}
			redo.Clear();
			Done();
			return name;
		}

		/// <summary>Plays one of the map's pictures read this session at another rate (frames a second), or draws it sharp or blended, one step of Undo; false when it isn't one read this session or nothing changed.</summary>
		public bool ChangePicture(string name, float? fps, bool? sharp)
		{
			AtlasArt art = PendingPicture(name);
			if (art == null)
			{
				return false;
			}
			AtlasArt changed = art;
			if (fps.HasValue && art.Animated && !Mathf.Approximately(art.Fps, fps.Value) && fps.Value > 0f)
			{
				changed = changed.At(fps.Value);
			}
			if (sharp.HasValue && art.Sharp != sharp.Value)
			{
				changed = changed.Drawn(sharp.Value);
			}
			if (changed == art)
			{
				return false;
			}
			Remember();
			SetPicture(name, changed);
			Done();
			return true;
		}

		/// <summary>The picture names the map uses (its pieces' pictures, their states', the pictures their clicks play, the roads' picture).</summary>
		public HashSet<string> PicturesUsed()
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			foreach (JSONNode piece in Map.Pieces)
			{
				AddName(used, piece, "picture");
				if (piece.HasKey("states") && piece["states"].IsObject)
				{
					foreach (KeyValuePair<string, JSONNode> state in piece["states"].Linq)
					{
						if (state.Value.IsString)
						{
							used.Add(state.Value.Value);
						}
					}
				}
				if (piece.HasKey("click") && piece["click"].IsObject)
				{
					AddName(used, piece["click"], "play");
					if (piece["click"].HasKey("then") && piece["click"]["then"].IsObject)
					{
						AddName(used, piece["click"]["then"], "play");
					}
				}
			}
			if (RoadsPicture != null)
			{
				used.Add(RoadsPicture);
			}
			foreach (string other in OtherPictures?.Invoke() ?? Enumerable.Empty<string>())
			{
				if (!string.IsNullOrEmpty(other))
				{
					used.Add(other);
				}
			}
			return used;
		}

		/// <summary>Whether the map uses a setting of content API 3.31 (a plain surface, a zoom, roads drawn, a road not drawn, scenery or groups).</summary>
		public static bool UsesSceneryFormat(MapSpec map)
		{
			return map != null && (map.plain != null || map.zoom != null || map.roads != null || map.scenery != null || map.groups != null || map.connections.Any(r => r.road.HasValue));
		}

		/// <summary>Raises a mod's mod.json "gameApi" to 3.31 (SceneryMinor, never past the game's) when the map uses its settings (UsesSceneryFormat) and the mod names an older version: an older game would refuse the map's settings; whether it was raised (a mod.json that can't be read or written is left as it is, logged).</summary>
		public static bool NeedsFormatApi(string modRoot, MapSpec map)
		{
			if (!UsesSceneryFormat(map))
			{
				return false;
			}
			ModManifestDraft manifest = ModManifestDraft.Read(modRoot, out string _);
			int minor = Math.Min(SceneryMinor, ContentApiVersion.Minor);
			if (manifest == null || !manifest.NeedApi(ContentApiVersion.Major, minor))
			{
				return false;
			}
			string why = manifest.Save(modRoot);
			if (why != null)
			{
				UnityEngine.Debug.LogWarning("STUDIO_MAP couldn't raise the gameApi of " + modRoot + ": " + why);
				return false;
			}
			UnityEngine.Debug.Log("STUDIO_MAP " + modRoot + " gameApi raised to " + ContentApiVersion.Major + "." + minor + " (a map's scenery, roads, plain surface or zoom)");
			return true;
		}

		/// <summary>The first id of a stem not taken by a piece (stem1, stem2, ...).</summary>
		public string FreePieceId(string stem)
		{
			HashSet<string> taken = new HashSet<string>(Map.PieceIds, StringComparer.Ordinal);
			for (int i = 1; ; i++)
			{
				string id = stem + i;
				if (!taken.Contains(id))
				{
					return id;
				}
			}
		}

		/// <summary>The stem a new piece's id and picture take: the name given (a file's, without its extension), kept to letters, digits, _ and -, else the kind's.</summary>
		public static string PieceStem(string name, PieceKind kind)
		{
			string bare = Path.GetFileNameWithoutExtension(name ?? "");
			string kept = new string(bare.Where(c => char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-').ToArray());
			if (kept.Length == 0 || !char.IsLetter(kept[0]))
			{
				return kind == PieceKind.Effect ? "effect" : kind == PieceKind.Sound ? "sound" : "picture";
			}
			return kept.Length > 24 ? kept.Substring(0, 24) : kept;
		}

		private string FreePictureName(string stem)
		{
			HashSet<string> used = PicturesUsed();
			for (int i = 0; ; i++)
			{
				string name = Adventures.AtlasDraft.Safe(Id + "_" + stem + (i == 0 ? "" : i.ToString(CultureInfo.InvariantCulture)));
				if (!used.Contains(name) && !pictures.ContainsKey(name) && PictureOnDisk(name) == null)
				{
					return name;
				}
			}
		}

		/// <summary>A picture of the map's folder by name as the game finds one there (its name.png, or its name/ folder of frames), or null.</summary>
		public string PictureOnDisk(string name)
		{
			if (string.IsNullOrEmpty(name) || !Directory.Exists(FolderPath))
			{
				return null;
			}
			string frames = Directory.GetDirectories(FolderPath).FirstOrDefault(d => string.Equals(Path.GetFileName(d), name, StringComparison.OrdinalIgnoreCase) && ModPictureFrames.IsAnimated(d));
			return frames ?? Directory.GetFiles(FolderPath).FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), name, StringComparison.OrdinalIgnoreCase) && ModPictureFrames.StillExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));
		}

		private void SetPicture(string name, AtlasArt art)
		{
			pictures[name] = art;
			picturesVersion++;
		}

		private string PicturesKey()
		{
			return string.Join(";", pictures.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value.Key));
		}

		/// <summary>The files the pictures read this session and used by the map are written as, in the map's folder (AtlasArt.Files: a still's name.png, an animated picture's name/ of frames); stale gets what that name was before and isn't written again (a still's PNG and settings file, a folder of frames).</summary>
		private List<(string path, byte[] bytes)> PictureWrites(List<string> stale)
		{
			List<(string path, byte[] bytes)> writes = new List<(string, byte[])>();
			HashSet<string> used = PicturesUsed();
			bool modSharp = Effects.SharpPixels.ModDefault(ModRoot);
			foreach (KeyValuePair<string, AtlasArt> picture in pictures.Where(p => used.Contains(p.Key)))
			{
				List<(string path, byte[] bytes)> files = picture.Value.Files(FolderPath, picture.Key, modSharp).Select(f => (Path.GetFullPath(f.path), f.bytes)).ToList();
				HashSet<string> written = new HashSet<string>(files.Select(f => f.path), StringComparer.Ordinal);
				string had = PictureOnDisk(picture.Key);
				if (had != null && Directory.Exists(had))
				{
					if (picture.Value.Animated)
					{
						stale.AddRange(Directory.GetFiles(had).Select(Path.GetFullPath).Where(f => !written.Contains(f)));
					}
					else
					{
						stale.Add(Path.GetFullPath(had));
					}
				}
				else if (had != null)
				{
					stale.AddRange(new[] { had, Path.ChangeExtension(had, ".json") }.Where(File.Exists).Select(Path.GetFullPath).Where(f => !written.Contains(f)));
				}
				writes.AddRange(files);
			}
			return writes;
		}

		/// <summary>The files the pictures read this session and used are written as (in the draft's folder), what they replace in stale; for a spawnable piece's Save (PieceDraft).</summary>
		public List<(string path, byte[] bytes)> PictureFiles(List<string> stale)
		{
			return PictureWrites(stale);
		}

		/// <summary>Takes what is now as saved: the pictures read this session written (PieceDraft's Save), Unsaved false until the next change.</summary>
		public void MarkSaved()
		{
			pictures.Clear();
			picturesVersion++;
			IsNew = false;
			saved = State();
			Changed?.Invoke();
		}

		private static void AddName(HashSet<string> used, JSONNode node, string key)
		{
			if (node.HasKey(key) && node[key].IsString && !string.IsNullOrEmpty(node[key].Value))
			{
				used.Add(node[key].Value);
			}
		}

		private static bool SetOrRemove(JSONNode node, string key, JSONNode value)
		{
			if (value == null)
			{
				if (!node.HasKey(key))
				{
					return false;
				}
				node.Remove(key);
				return true;
			}
			node[key] = value;
			return true;
		}

		/// <summary>A place as the file writes it ([x, y], four decimals).</summary>
		public static JSONArray Point(Vector2 at)
		{
			JSONArray point = new JSONArray();
			point.Add(new JSONNumber(Math.Round((double)at.x, 4)));
			point.Add(new JSONNumber(Math.Round((double)at.y, 4)));
			return point;
		}

		/// <summary>A number as the file writes it (four decimals).</summary>
		public static JSONNumber Value(float value)
		{
			return new JSONNumber(Math.Round((double)value, 4));
		}

		private static JSONNode ZoomNode(float[] zoom)
		{
			if (zoom == null || zoom.Length != 2)
			{
				return null;
			}
			JSONArray made = new JSONArray();
			made.Add(Value(zoom[0]));
			made.Add(Value(zoom[1]));
			return made;
		}

		private static bool Same(float[] a, float[] b)
		{
			return a == null && b == null || a != null && b != null && a.Length == b.Length && a.Zip(b, (x, y) => Mathf.Abs(x - y) < 0.00005f).All(s => s);
		}
	}
}
