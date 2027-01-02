using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Assigners;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The map screen's board (uGUI, our own canvas, PanZoomBoard): the map laid out in its own units on its look (MapLooks: the base's art and scenery from the game's bundles, or its own art, or the game's plain surface, or a plain board), its own scenery and the roads the game draws live over it (MapScenery: MapBoard.Scenery.cs, with the pieces' handles, a mover's path and the zoom frames), its roads drawn along the curve the game's builder makes (MapGraphBuilder's paths, the way a party walks), their stops where the builder puts them and named as it names them, an arrow on each road the way a party goes forward (MapFlow.IsForward on the orientation shown), the nodes (start and boss marked) with the shown adventure's quests under them (or a seed's laid out by the game's draw), and the camera's box with a handle at each corner. Nodes, bends, stops and corners are dragged (each drag one step of Undo); a click picks a node or road, a double click on the picked road adds a bend there; while connecting, a click on another node connects the two. The run going on in the game is drawn over it when the screen is given one (the party's node, the nodes visited, the run's quests).</summary>
	public sealed partial class MapBoard : PanZoomBoard
	{
		/// <summary>The board's canvas units for one of the map's.</summary>
		public const float PerMapUnit = 100f;

		/// <summary>How near a click must be to a road to pick it, in screen units.</summary>
		public const float RoadReach = 12f;

		/// <summary>A node's dot across, in screen units.</summary>
		public const float NodeSize = 22f;

		/// <summary>How big the roads' drawing is, in canvas units, so the board's mask never culls it whatever is shown (its lines are drawn round its middle, the map's origin).</summary>
		public const float LinesRoom = 1000000f;

		/// <summary>The map drawn.</summary>
		public MapDraft Draft;

		/// <summary>The node picked, or null.</summary>
		public string SelectedNode;

		/// <summary>The road picked (its index in the map's roads), or -1.</summary>
		public int SelectedRoad = -1;

		/// <summary>The node a road is being connected from (the next node clicked is its other end), or null.</summary>
		public string ConnectFrom;

		/// <summary>The way a party goes forward on the map, for the arrows (an adventure's mapOrientation: Horizontal, Vertical, or null for along each road).</summary>
		public string Orientation;

		/// <summary>The adventure whose quests are drawn on the nodes (and whose start and boss are marked), or null.</summary>
		public MapAdventure Adventure;

		/// <summary>The run going on in the game drawn over the map (the party's node, the nodes visited, the run's quests), or null.</summary>
		public MapRun Run;

		/// <summary>A seed's quests laid out on the map by the game's own draw (drawn under the nodes in place of the assigner's lines), or null.</summary>
		public QuestLayout.Layout Layout;

		/// <summary>A node clicked or dragged (null: none).</summary>
		public Action<string> NodePicked;

		/// <summary>A road clicked (its index; -1: none).</summary>
		public Action<int> RoadPicked;

		/// <summary>A node clicked while connecting (the node connected to).</summary>
		public Action<string> ConnectTo;

		/// <summary>A node right-clicked (Play from a node: the map screen's Try in game).</summary>
		public Action<string> NodeMenu;

		/// <summary>A drag of a node, bend, stop or corner ended.</summary>
		public Action Dropped;

		/// <summary>Whether something is being dragged now.</summary>
		public bool Moving;

		/// <summary>What the last drag moved: DraggedNode, DraggedBend, DraggedStop or DraggedBox.</summary>
		public string Dragged;

		/// <summary>The last drag moved a node.</summary>
		public const string DraggedNode = "node";

		/// <summary>The last drag moved a bend.</summary>
		public const string DraggedBend = "bend";

		/// <summary>The last drag moved a stop.</summary>
		public const string DraggedStop = "stop";

		/// <summary>The last drag moved a corner of the camera's box.</summary>
		public const string DraggedBox = "box";

		/// <summary>The last drag moved a piece of scenery.</summary>
		public const string DraggedPiece = "piece";

		/// <summary>The last drag moved a point of a piece's path.</summary>
		public const string DraggedPath = "path";

		/// <summary>The last drag moved a zoom frame's corner.</summary>
		public const string DraggedZoom = "zoom";

		private RectTransform lookLayer;

		private RectTransform boxLayer;

		private MapLines lines;

		private RectTransform stopsLayer;

		private RectTransform nodesLayer;

		private RectTransform handlesLayer;

		private MapLooks.Look look;

		private string lookKey;

		private readonly Dictionary<string, RectTransform> nodeViews = new Dictionary<string, RectTransform>(StringComparer.Ordinal);

		private readonly List<RectTransform> stopViews = new List<RectTransform>();

		private readonly List<RectTransform> bendViews = new List<RectTransform>();

		private readonly Image[] bars = new Image[4];

		private readonly Image[] corners = new Image[4];

		private static Sprite disc;

		/// <summary>The smallest zoom.</summary>
		protected override float LeastZoom => 0.05f;

		/// <summary>The largest zoom.</summary>
		protected override float MostZoom => 4f;

		/// <summary>The board is laid out in the map's units, PerMapUnit canvas units each.</summary>
		protected override float PerUnit => PerMapUnit;

		/// <summary>The map's look now (made again when its base or art changes), or null before the first Draw.</summary>
		public MapLooks.Look Look => look;

		/// <summary>A board in a parent (stretched to it), drawing a draft.</summary>
		public static MapBoard Make(Transform parent, MapDraft draft)
		{
			Image back = Ui.Fill(parent, "stage", 1f, "Map board");
			Ui.Stretch(back.rectTransform);
			back.gameObject.AddComponent<RectMask2D>();
			MapBoard board = back.gameObject.AddComponent<MapBoard>();
			board.Draft = draft;
			board.Content = Ui.Node("Map", back.transform);
			board.Content.anchorMin = board.Content.anchorMax = board.Content.pivot = new Vector2(0.5f, 0.5f);
			board.Content.sizeDelta = Vector2.zero;
			board.lookLayer = Layer(board.Content, "Look");
			board.sceneryLayer = Layer(board.Content, "Scenery");
			board.boxLayer = Layer(board.Content, "Camera box");
			board.framesLayer = Layer(board.Content, "Zoom frames");
			RectTransform linesLayer = Layer(board.Content, "Roads");
			linesLayer.sizeDelta = new Vector2(LinesRoom, LinesRoom);
			board.lines = linesLayer.gameObject.AddComponent<MapLines>();
			board.lines.raycastTarget = false;
			board.stopsLayer = Layer(board.Content, "Stops");
			board.piecesLayer = Layer(board.Content, "Pieces");
			board.nodesLayer = Layer(board.Content, "Nodes");
			board.handlesLayer = Layer(board.Content, "Handles");
			board.zoom = 0.4f;
			board.Content.localScale = new Vector3(board.zoom, board.zoom, 1f);
			board.BackgroundClicked = () =>
			{
				board.NodePicked?.Invoke(null);
			};
			return board;
		}

		/// <summary>Lets the look's picture, the scenery's stage and its pictures go (leaving the screen).</summary>
		public void Forget()
		{
			look?.Dispose();
			look = null;
			lookKey = null;
			ForgetScenery();
		}

		private void OnDestroy()
		{
			Forget();
		}

		/// <summary>The box the camera keeps inside, in the map's units: its own, else the one the game's builder gives it (its base's, or its own art's), else its look's.</summary>
		public Rect CameraBox()
		{
			return Draft.Map.bounds ?? Draft.Build().CameraBox ?? (look != null ? look.Area : new Rect(-10f, -6f, 20f, 12f));
		}

		/// <summary>Zooms and pans so the camera's box shows whole in the window.</summary>
		public void Fit()
		{
			FitBox(CameraBox());
		}

		/// <summary>Draws the map as it is now: its look (made again only when its base or art changed), the camera's box and handles, the roads with their stops and arrows, the picked road's bends, the nodes with their names and quests, and the live run.</summary>
		public void Draw()
		{
			if (Draft == null || Content == null)
			{
				return;
			}
			DrawLook();
			DrawScenery();
			Zoomed();
			DrawNodes();
		}

		/// <summary>Redraws what keeps its size on screen: the box, the roads, stops, bends and arrows.</summary>
		protected override void Zoomed()
		{
			if (Draft == null || lines == null)
			{
				return;
			}
			DrawBox();
			DrawZoomFrames();
			DrawRoads();
			DrawPieces();
			foreach (RectTransform view in nodeViews.Values)
			{
				view.localScale = Vector3.one / Mathf.Max(0.0001f, zoom);
			}
		}

		/// <summary>The view of a node on the board, or null.</summary>
		public RectTransform NodeView(string id)
		{
			return id != null && nodeViews.TryGetValue(id, out RectTransform view) ? view : null;
		}

		/// <summary>The stops' views on the board now, in the roads' order.</summary>
		public IReadOnlyList<RectTransform> StopViews => stopViews;

		/// <summary>The picked road's bends' views on the board now.</summary>
		public IReadOnlyList<RectTransform> BendViews => bendViews;

		/// <summary>A road on the game's graph: its nodes from its from node to its to node (its stops between, named as the game names them) and the path a party walks along it, in the map's units; null when the game's builder made no such road.</summary>
		public static (List<MapNode> chain, List<Vector2> path)? OnGraph(MapGraph graph, MapSpec.Road road)
		{
			MapNode a = graph?.FindNode(road.from);
			MapNode b = graph?.FindNode(road.to);
			if (a == null || b == null)
			{
				return null;
			}
			foreach (MapConnection first in a.Connections)
			{
				List<MapNode> chain = new List<MapNode> { a };
				List<Vector2> path = new List<Vector2>();
				MapConnection at = first;
				MapNode here = a;
				int guard = 0;
				while (at != null && guard++ < 64)
				{
					MapNode next = at.Other(here);
					IEnumerable<Vector3> steps = at.A == here ? at.Path : at.Path.Reverse();
					path.AddRange(steps.Select(p => (Vector2)p).Skip(path.Count == 0 ? 0 : 1));
					chain.Add(next);
					if (!next.isIntermediate)
					{
						break;
					}
					MapConnection previous = at;
					at = next.Connections.FirstOrDefault(c => c != previous);
					here = next;
				}
				if (chain[chain.Count - 1] == b && (chain.Count > 2 || first.Other(a) == b))
				{
					return (chain, path);
				}
			}
			return null;
		}

		/// <summary>The road (its index) nearest a place in the map's units within a reach (in the map's units), or -1.</summary>
		public int RoadNear(Vector2 at, float reach)
		{
			MapGraph graph = Draft.Build().Graph;
			int found = -1;
			float best = reach;
			for (int i = 0; i < Draft.Map.connections.Count; i++)
			{
				List<Vector2> path = PathOf(graph, i);
				for (int k = 0; k < path.Count - 1; k++)
				{
					float distance = Distance(at, path[k], path[k + 1]);
					if (distance < best)
					{
						best = distance;
						found = i;
					}
				}
			}
			return found;
		}

		/// <summary>The path a road is drawn along: the game's (its builder's curve), else straight through its points when the builder couldn't make it.</summary>
		public List<Vector2> PathOf(MapGraph graph, int road)
		{
			MapSpec.Road made = Draft.Map.connections[road];
			(List<MapNode> chain, List<Vector2> path)? game = OnGraph(graph, made);
			return game?.path ?? Draft.Ends(made);
		}

		/// <summary>The share of the way along a road's path a place is nearest (by length along it).</summary>
		public float ShareAlong(int road, Vector2 at)
		{
			List<Vector2> path = PathOf(Draft.Build().Graph, road);
			float total = 0f;
			float best = float.MaxValue;
			float bestAt = 0f;
			for (int k = 0; k < path.Count - 1; k++)
			{
				Vector2 a = path[k];
				Vector2 b = path[k + 1];
				Vector2 along = b - a;
				float length = along.magnitude;
				float t = length <= 0f ? 0f : Mathf.Clamp01(Vector2.Dot(at - a, along) / (length * length));
				float distance = Vector2.Distance(at, a + along * t);
				if (distance < best)
				{
					best = distance;
					bestAt = total + t * length;
				}
				total += length;
			}
			return total <= 0f ? 0.5f : bestAt / total;
		}

		/// <summary>A click picks the road under it (a double click on the picked road adds a bend there), else picks nothing.</summary>
		public override void OnPointerClick(PointerEventData eventData)
		{
			if (eventData.dragging)
			{
				return;
			}
			Vector2 at = BoardPoint(eventData.position, eventData.pressEventCamera);
			int road = RoadNear(at, RoadReach / Mathf.Max(0.0001f, zoom * PerMapUnit));
			if (road >= 0)
			{
				if (eventData.clickCount >= 2 && road == SelectedRoad)
				{
					int point = Draft.AddBend(road, at);
					if (point >= 0)
					{
						StudioEvents.Raise("map.bend_added", ("map", Draft.Id));
					}
				}
				RoadPicked?.Invoke(road);
				return;
			}
			BackgroundClicked?.Invoke();
		}

		/// <summary>Moves a corner of the camera's box to a place while its handle is dragged (the opposite corner kept).</summary>
		public void MoveCorner(int corner, Vector2 at)
		{
			Rect now = CameraBox();
			float xMin = corner % 2 == 0 ? Mathf.Min(at.x, now.xMax - 0.5f) : now.xMin;
			float xMax = corner % 2 == 1 ? Mathf.Max(at.x, now.xMin + 0.5f) : now.xMax;
			float yMin = corner < 2 ? Mathf.Min(at.y, now.yMax - 0.5f) : now.yMin;
			float yMax = corner >= 2 ? Mathf.Max(at.y, now.yMin + 0.5f) : now.yMax;
			Draft.BoundsLive(Rect.MinMaxRect(xMin, yMin, xMax, yMax));
		}

		private void DrawLook()
		{
			Texture2D art = Draft.ArtTexture();
			bool plain = Draft.Map.IsPlain;
			string key = Draft.Map.Base + "|" + (art != null ? art.GetInstanceID().ToString() : "") + "|" + Draft.Map.pixelsPerUnit + "|" + Draft.Map.keepDecorations + "|" + PlainPictures.On + "|" + plain + (plain ? "|" + Draft.Map.bounds : "");
			if (key == lookKey && look != null)
			{
				return;
			}
			if (plain && Moving && look != null)
			{
				return;
			}
			look?.Dispose();
			lookKey = key;
			look = MapLooks.Make(Draft.Map.Base, art, Draft.Map.pixelsPerUnit ?? 0f, Draft.Map.keepDecorations ?? false, false, plain, Draft.Map.bounds);
			Clear(lookLayer);
			RawImage picture = new GameObject(look.Plain ? "Plain board" : "Map look", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
			picture.texture = look.Picture;
			picture.raycastTarget = false;
			RectTransform rect = picture.rectTransform;
			rect.SetParent(lookLayer, false);
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = look.Area.size * PerMapUnit;
			rect.anchoredPosition = look.Area.center * PerMapUnit;
		}

		private void DrawBox()
		{
			boxLayer.gameObject.SetActive(MapParts);
			foreach (Image corner in corners.Where(c => c != null))
			{
				corner.gameObject.SetActive(MapParts);
			}
			if (!MapParts)
			{
				return;
			}
			Rect camera = CameraBox();
			bool own = Draft.Map.bounds.HasValue;
			float thick = Line / Mathf.Max(0.0001f, zoom);
			Color color = StudioTheme.Current.ColorOf(own ? "pulse" : "muted");
			Rect drawn = new Rect(camera.position * PerMapUnit, camera.size * PerMapUnit);
			Vector2[] ends =
			{
				new Vector2(drawn.xMin, drawn.yMin), new Vector2(drawn.xMax, drawn.yMin),
				new Vector2(drawn.xMin, drawn.yMax), new Vector2(drawn.xMax, drawn.yMax),
				new Vector2(drawn.xMin, drawn.yMin), new Vector2(drawn.xMin, drawn.yMax),
				new Vector2(drawn.xMax, drawn.yMin), new Vector2(drawn.xMax, drawn.yMax)
			};
			for (int side = 0; side < 4; side++)
			{
				if (bars[side] == null)
				{
					bars[side] = Bar(boxLayer, ends[2 * side], ends[2 * side + 1], thick, color, "Side " + side);
				}
				else
				{
					Place(bars[side], ends[2 * side], ends[2 * side + 1], thick, color);
				}
			}
			float edge = 18f / Mathf.Max(0.0001f, zoom);
			for (int corner = 0; corner < 4; corner++)
			{
				if (corners[corner] == null)
				{
					Image handle = new GameObject("Box corner " + corner, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
					handle.rectTransform.SetParent(handlesLayer, false);
					handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
					MapBoxHandle drag = handle.gameObject.AddComponent<MapBoxHandle>();
					drag.Board = this;
					drag.Corner = corner;
					corners[corner] = handle;
				}
				corners[corner].color = color;
				corners[corner].rectTransform.sizeDelta = new Vector2(edge, edge);
				corners[corner].rectTransform.anchoredPosition = new Vector2(corner % 2 == 0 ? drawn.xMin : drawn.xMax, corner < 2 ? drawn.yMin : drawn.yMax);
			}
		}

		private void DrawRoads()
		{
			MapGraph graph = Draft.Build().Graph;
			float thick = Line / Mathf.Max(0.0001f, zoom);
			StudioTheme theme = StudioTheme.Current;
			Color road = theme.ColorOf("accent");
			Color picked = theme.ColorOf("pulse");
			Color shade = new Color(0f, 0f, 0f, 0.55f);
			Color arrow = Color.Lerp(theme.ColorOf("accent"), Color.white, 0.5f);
			List<MapLines.Stroke> strokes = new List<MapLines.Stroke>();
			int stops = 0;
			float stopSize = 16f / Mathf.Max(0.0001f, zoom);
			for (int i = 0; i < Draft.Map.connections.Count; i++)
			{
				MapSpec.Road made = Draft.Map.connections[i];
				(List<MapNode> chain, List<Vector2> path)? game = OnGraph(graph, made);
				List<Vector2> path = (game?.path ?? Draft.Ends(made)).Select(p => p * PerMapUnit).ToList();
				bool isPicked = i == SelectedRoad;
				bool drawnByGame = Draft.RoadsKind != null && (made.road ?? true);
				float faint = drawnByGame && !isPicked ? 0.45f : 1f;
				strokes.Add(new MapLines.Stroke { Points = path, Thick = thick * (isPicked ? 4f : 3f), Color = new Color(shade.r, shade.g, shade.b, shade.a * faint) });
				Color line = isPicked ? picked : Draft.RoadsKind != null && made.road == false ? theme.ColorOf("muted") : road;
				strokes.Add(new MapLines.Stroke { Points = path, Thick = thick * (isPicked ? 2.4f : 1.6f), Color = new Color(line.r, line.g, line.b, line.a * faint), Dashed = game == null || Draft.RoadsKind != null && made.road == false });
				bool forward = MapAdventures.Forward(graph, Orientation, made.from, made.to);
				bool back = MapAdventures.Forward(graph, Orientation, made.to, made.from);
				if (forward != back && path.Count >= 2)
				{
					strokes.AddRange(Arrow(path, forward, 14f / Mathf.Max(0.0001f, zoom), thick * 1.6f, arrow));
				}
				if (game == null)
				{
					continue;
				}
				for (int s = 1; s < game.Value.chain.Count - 1; s++)
				{
					MapNode stop = game.Value.chain[s];
					RectTransform view = StopView(stops++);
					view.sizeDelta = new Vector2(stopSize, stopSize);
					view.anchoredPosition = (Vector2)stop.Position * PerMapUnit;
					view.localScale = Vector3.one;
					MapStopDrag drag = view.GetComponent<MapStopDrag>();
					drag.Board = this;
					drag.Road = i;
					drag.Stop = s - 1;
					drag.Id = stop.nodeId;
					view.GetComponent<Image>().color = isPicked ? picked : Color.white;
					TextMeshProUGUI label = view.GetComponentInChildren<TextMeshProUGUI>(true);
					label.text = stop.nodeId;
					label.gameObject.SetActive(isPicked);
					label.rectTransform.localScale = Vector3.one / Mathf.Max(0.0001f, zoom) * 0.5f;
				}
			}
			for (int k = stopViews.Count - 1; k >= stops; k--)
			{
				if (stopViews[k] != null)
				{
					Gone(stopViews[k].gameObject);
				}
				stopViews.RemoveAt(k);
			}
			lines.Strokes = strokes;
			lines.SetVerticesDirty();
			DrawBends();
		}

		private void DrawBends()
		{
			int count = 0;
			float size = 16f / Mathf.Max(0.0001f, zoom);
			if (SelectedRoad >= 0 && SelectedRoad < Draft.Map.connections.Count)
			{
				List<Vector2> points = Draft.Map.connections[SelectedRoad].points;
				for (int p = 1; p < points.Count - 1; p++)
				{
					RectTransform view;
					if (count < bendViews.Count && bendViews[count] != null)
					{
						view = bendViews[count];
					}
					else
					{
						Image handle = new GameObject("Bend", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
						view = handle.rectTransform;
						view.SetParent(handlesLayer, false);
						view.anchorMin = view.anchorMax = view.pivot = new Vector2(0.5f, 0.5f);
						view.localRotation = Quaternion.Euler(0f, 0f, 45f);
						view.gameObject.AddComponent<MapBendDrag>().Board = this;
						if (count < bendViews.Count)
						{
							bendViews[count] = view;
						}
						else
						{
							bendViews.Add(view);
						}
					}
					view.GetComponent<Image>().color = StudioTheme.Current.ColorOf("pulse");
					view.sizeDelta = new Vector2(size, size);
					view.anchoredPosition = points[p] * PerMapUnit;
					MapBendDrag drag = view.GetComponent<MapBendDrag>();
					drag.Road = SelectedRoad;
					drag.Point = p;
					view.name = "Bend " + p;
					count++;
				}
			}
			for (int k = bendViews.Count - 1; k >= count; k--)
			{
				if (bendViews[k] != null)
				{
					Gone(bendViews[k].gameObject);
				}
				bendViews.RemoveAt(k);
			}
		}

		private RectTransform StopView(int index)
		{
			if (index < stopViews.Count && stopViews[index] != null)
			{
				return stopViews[index];
			}
			Image dot = new GameObject("Stop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			dot.sprite = Disc();
			RectTransform view = dot.rectTransform;
			view.SetParent(stopsLayer, false);
			view.anchorMin = view.anchorMax = view.pivot = new Vector2(0.5f, 0.5f);
			view.gameObject.AddComponent<MapStopDrag>();
			TextMeshProUGUI label = Ui.Text(view, "", 30f, true, "onBackground", TextAlignmentOptions.Center);
			label.enableWordWrapping = false;
			label.raycastTarget = false;
			label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
			label.rectTransform.pivot = new Vector2(0.5f, 1f);
			label.rectTransform.sizeDelta = new Vector2(400f, 40f);
			label.rectTransform.anchoredPosition = new Vector2(0f, -4f);
			Outline(label);
			if (index < stopViews.Count)
			{
				stopViews[index] = view;
			}
			else
			{
				stopViews.Add(view);
			}
			return view;
		}

		private void DrawNodes()
		{
			HashSet<string> now = new HashSet<string>(Draft.Map.nodes.Select(n => n.id ?? ""), StringComparer.Ordinal);
			foreach (string gone in nodeViews.Keys.Where(id => !now.Contains(id)).ToList())
			{
				if (nodeViews[gone] != null)
				{
					Gone(nodeViews[gone].gameObject);
				}
				nodeViews.Remove(gone);
			}
			StudioTheme theme = StudioTheme.Current;
			string start = Run?.Start ?? Adventure?.Start;
			string boss = Run?.Boss ?? Adventure?.Boss;
			string at = Run?.Party;
			foreach (MapSpec.Node node in Draft.Map.nodes)
			{
				string id = node.id ?? "";
				if (!nodeViews.TryGetValue(id, out RectTransform view) || view == null)
				{
					view = MakeNode(id);
					nodeViews[id] = view;
				}
				view.anchoredPosition = node.position * PerMapUnit;
				view.localScale = Vector3.one / Mathf.Max(0.0001f, zoom);
				view.SetAsLastSibling();
				Image dot = view.Find("Dot").GetComponent<Image>();
				Color fill = id == start ? theme.ColorOf("ok") : id == boss ? theme.ColorOf("error") : theme.ColorOf("card");
				dot.color = fill;
				view.Find("Picked").gameObject.SetActive(id == SelectedNode || id == ConnectFrom);
				view.Find("Here").gameObject.SetActive(id == at);
				view.Find("Visited").gameObject.SetActive(id != at && Run?.NodeOf(id)?.Visited == true);
				TextMeshProUGUI name = view.Find("Name").GetComponent<TextMeshProUGUI>();
				string named = id == start && id != Ironhide.Legends.Model.Metagame.Adventures.AdventureDefinition.DefaultStartNode ? StudioText.Get("map.board.start", ("id", id)) : id == boss && id != Ironhide.Legends.Model.Metagame.Adventures.AdventureDefinition.DefaultBossNode ? StudioText.Get("map.board.boss", ("id", id)) : id;
				if (name.text != named)
				{
					name.text = named;
				}
				TextMeshProUGUI quests = view.Find("Quests").GetComponent<TextMeshProUGUI>();
				string drawn = QuestsDrawn(id) ?? "";
				if (quests.text != drawn)
				{
					quests.text = drawn;
				}
				quests.gameObject.SetActive(drawn.Length > 0);
			}
		}

		private RectTransform MakeNode(string id)
		{
			RectTransform view = Ui.Node("Node " + id, nodesLayer);
			view.anchorMin = view.anchorMax = view.pivot = new Vector2(0.5f, 0.5f);
			view.sizeDelta = new Vector2(NodeSize + 12f, NodeSize + 12f);
			Image hit = view.gameObject.AddComponent<Image>();
			hit.color = new Color(1f, 1f, 1f, 0f);
			MapNodeDrag drag = view.gameObject.AddComponent<MapNodeDrag>();
			drag.Board = this;
			drag.Id = id;
			Image picked = new GameObject("Picked", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			picked.sprite = Disc();
			picked.color = StudioTheme.Current.ColorOf("pulse");
			picked.raycastTarget = false;
			Centered(picked.rectTransform, view, NodeSize + 14f);
			Image visited = new GameObject("Visited", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			visited.sprite = Disc();
			visited.color = Color.Lerp(StudioTheme.Current.ColorOf("ok"), Color.black, 0.45f);
			visited.raycastTarget = false;
			Centered(visited.rectTransform, view, NodeSize + 12f);
			Image here = new GameObject("Here", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			here.sprite = Disc();
			here.color = StudioTheme.Current.ColorOf("ok");
			here.raycastTarget = false;
			Centered(here.rectTransform, view, NodeSize + 22f);
			Image rim = new GameObject("Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			rim.sprite = Disc();
			rim.color = new Color(0.08f, 0.08f, 0.1f, 1f);
			rim.raycastTarget = false;
			Centered(rim.rectTransform, view, NodeSize + 4f);
			Image dot = new GameObject("Dot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			dot.sprite = Disc();
			dot.raycastTarget = false;
			Centered(dot.rectTransform, view, NodeSize);
			TextMeshProUGUI name = Ui.Text(view, id, 15f, true, "onBackground", TextAlignmentOptions.Center);
			name.name = "Name";
			name.enableWordWrapping = false;
			name.raycastTarget = false;
			name.rectTransform.anchorMin = name.rectTransform.anchorMax = new Vector2(0.5f, 1f);
			name.rectTransform.pivot = new Vector2(0.5f, 0f);
			name.rectTransform.sizeDelta = new Vector2(240f, 24f);
			name.rectTransform.anchoredPosition = new Vector2(0f, 0f);
			Outline(name);
			TextMeshProUGUI quests = Ui.Text(view, "", 13f, false, "onBackground", TextAlignmentOptions.Center);
			quests.name = "Quests";
			quests.enableWordWrapping = false;
			quests.raycastTarget = false;
			quests.rectTransform.anchorMin = quests.rectTransform.anchorMax = new Vector2(0.5f, 0f);
			quests.rectTransform.pivot = new Vector2(0.5f, 1f);
			quests.rectTransform.sizeDelta = new Vector2(260f, 20f);
			quests.rectTransform.anchoredPosition = new Vector2(0f, 0f);
			Outline(quests);
			return view;
		}

		/// <summary>The quest drawn under a node: the run's quest on it while a run is shown, else the seed's laid out, else the shown adventure's assigner's line; null for none.</summary>
		public string QuestsDrawn(string id)
		{
			if (Run != null)
			{
				return Run.NodeOf(id)?.Quest;
			}
			if (Layout != null)
			{
				return Layout.nodes.FirstOrDefault(n => n.nodeId == id)?.questId;
			}
			return Adventure?.QuestsOf(id)?.Short();
		}

		private static void Centered(RectTransform rect, RectTransform parent, float size)
		{
			rect.SetParent(parent, false);
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = new Vector2(size, size);
			rect.anchoredPosition = Vector2.zero;
		}

		private static void Outline(TextMeshProUGUI text)
		{
			text.outlineWidth = 0.25f;
			text.outlineColor = new Color32(0, 0, 0, 230);
		}

		private static IEnumerable<MapLines.Stroke> Arrow(List<Vector2> path, bool forward, float head, float thick, Color color)
		{
			float total = 0f;
			for (int k = 0; k < path.Count - 1; k++)
			{
				total += Vector2.Distance(path[k], path[k + 1]);
			}
			float half = total / 2f;
			for (int k = 0; k < path.Count - 1; k++)
			{
				float length = Vector2.Distance(path[k], path[k + 1]);
				if (half <= length && length > 0f)
				{
					Vector2 at = Vector2.Lerp(path[k], path[k + 1], half / length);
					Vector2 along = (path[k + 1] - path[k]).normalized * (forward ? 1f : -1f);
					Vector2 tip = at + along * head * 0.5f;
					foreach (float turn in new[] { 150f, -150f })
					{
						Vector2 wing = (Vector2)(Quaternion.Euler(0f, 0f, turn) * along) * head;
						yield return new MapLines.Stroke { Points = new List<Vector2> { tip, tip + wing }, Thick = thick, Color = color };
					}
					yield break;
				}
				half -= length;
			}
		}

		private static float Distance(Vector2 at, Vector2 a, Vector2 b)
		{
			Vector2 along = b - a;
			float t = along.sqrMagnitude <= 0f ? 0f : Mathf.Clamp01(Vector2.Dot(at - a, along) / along.sqrMagnitude);
			return Vector2.Distance(at, a + along * t);
		}

		/// <summary>A round dot picture made by the program (white, its edge soft), tinted by each image's colour.</summary>
		public static Sprite Disc()
		{
			if (disc != null)
			{
				return disc;
			}
			const int size = 64;
			Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Map dot", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
			Color32[] pixels = new Color32[size * size];
			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
					float a = Mathf.Clamp01(size / 2f - 1f - d);
					pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply();
			disc = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
			disc.hideFlags = HideFlags.DontSave;
			return disc;
		}

		private static void Gone(GameObject thing)
		{
			thing.SetActive(false);
			if (Application.isPlaying)
			{
				Destroy(thing);
			}
			else
			{
				DestroyImmediate(thing);
			}
		}
	}

	/// <summary>Lines drawn in one mesh on the map board: each stroke a run of points (in the board's canvas units) at a thickness and colour, dashed or whole.</summary>
	[RequireComponent(typeof(CanvasRenderer))]
	public sealed class MapLines : MaskableGraphic
	{
		/// <summary>One run of lines.</summary>
		public sealed class Stroke
		{
			public List<Vector2> Points;

			public float Thick;

			public Color Color;

			public bool Dashed;
		}

		/// <summary>The strokes drawn, the later over the earlier.</summary>
		public List<Stroke> Strokes = new List<Stroke>();

		/// <summary>Builds the mesh: a quad per segment (per dash of a dashed one) and a square at each joint.</summary>
		protected override void OnPopulateMesh(VertexHelper vh)
		{
			vh.Clear();
			foreach (Stroke stroke in Strokes ?? new List<Stroke>())
			{
				if (stroke.Points == null || stroke.Points.Count < 2)
				{
					continue;
				}
				for (int k = 0; k < stroke.Points.Count - 1; k++)
				{
					Vector2 a = stroke.Points[k];
					Vector2 b = stroke.Points[k + 1];
					if (!stroke.Dashed)
					{
						Quad(vh, a, b, stroke.Thick, stroke.Color);
						if (k > 0)
						{
							Quad(vh, a - new Vector2(stroke.Thick / 2f, 0f), a + new Vector2(stroke.Thick / 2f, 0f), stroke.Thick, stroke.Color);
						}
						continue;
					}
					float length = Vector2.Distance(a, b);
					float dash = stroke.Thick * 3f;
					for (float at = 0f; at < length; at += dash * 2f)
					{
						Quad(vh, Vector2.Lerp(a, b, at / length), Vector2.Lerp(a, b, Mathf.Min(length, at + dash) / length), stroke.Thick, stroke.Color);
					}
				}
			}
		}

		private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, float thick, Color color)
		{
			Vector2 way = b - a;
			if (way.sqrMagnitude <= 0f)
			{
				return;
			}
			Vector2 side = new Vector2(-way.y, way.x).normalized * thick / 2f;
			int first = vh.currentVertCount;
			UIVertex vertex = UIVertex.simpleVert;
			vertex.color = color;
			vertex.position = a - side;
			vh.AddVert(vertex);
			vertex.position = a + side;
			vh.AddVert(vertex);
			vertex.position = b + side;
			vh.AddVert(vertex);
			vertex.position = b - side;
			vh.AddVert(vertex);
			vh.AddTriangle(first, first + 1, first + 2);
			vh.AddTriangle(first + 2, first + 3, first);
		}
	}

	/// <summary>A node on the map board: a click picks it (or, while connecting, connects to it); dragged, it moves with its roads' ends (one step of Undo the whole drag).</summary>
	public sealed class MapNodeDrag : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public MapBoard Board;

		/// <summary>Its node's id.</summary>
		public string Id;

		private Vector2 grab;

		private bool dragging;

		/// <summary>Picks it, or connects to it.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (eventData.dragging)
			{
				return;
			}
			if (eventData.button == PointerEventData.InputButton.Right)
			{
				Board.NodeMenu?.Invoke(Id);
				return;
			}
			if (Board.ConnectFrom != null && Board.ConnectFrom != Id)
			{
				Board.ConnectTo?.Invoke(Id);
				return;
			}
			Board.NodePicked?.Invoke(Id);
		}

		/// <summary>Starts moving it (the map kept for Undo).</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			MapSpec.Node node = Board.Draft.Map.NodeOf(Id);
			if (node == null || eventData.button != PointerEventData.InputButton.Left)
			{
				Board.OnBeginDrag(eventData);
				return;
			}
			dragging = true;
			Board.Moving = true;
			grab = Board.BoardPoint(eventData.position, eventData.pressEventCamera) - node.position;
			Board.Draft.BeginDrag();
			Board.NodePicked?.Invoke(Id);
		}

		/// <summary>Moves it with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			if (!dragging)
			{
				Board.OnDrag(eventData);
				return;
			}
			Board.Draft.MoveNodeLive(Id, Board.BoardPoint(eventData.position, eventData.pressEventCamera) - grab);
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			if (!dragging)
			{
				Board.OnEndDrag(eventData);
				return;
			}
			dragging = false;
			Board.Moving = false;
			StudioEvents.Raise("map.node_moved", ("node", Id));
			Board.Dragged = MapBoard.DraggedNode;
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>A bend of the picked road on the map board, dragged to reshape the road (one step of Undo the whole drag).</summary>
	public sealed class MapBendDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public MapBoard Board;

		/// <summary>Its road's index.</summary>
		public int Road;

		/// <summary>Its point's index in the road.</summary>
		public int Point;

		/// <summary>Starts moving it.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			Board.Moving = true;
			Board.Draft.BeginDrag();
		}

		/// <summary>Moves it with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Board.Draft.MovePointLive(Road, Point, Board.BoardPoint(eventData.position, eventData.pressEventCamera));
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.Moving = false;
			StudioEvents.Raise("map.bend_moved", ("map", Board.Draft.Id));
			Board.Dragged = MapBoard.DraggedBend;
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>A stop on a road of the map board, dragged along its road (one step of Undo the whole drag); a click picks its road.</summary>
	public sealed class MapStopDrag : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public MapBoard Board;

		/// <summary>Its road's index.</summary>
		public int Road;

		/// <summary>Which of its road's stops it is.</summary>
		public int Stop;

		/// <summary>Its name as the game names it.</summary>
		public string Id;

		/// <summary>Picks its road.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (!eventData.dragging)
			{
				Board.RoadPicked?.Invoke(Road);
			}
		}

		/// <summary>Starts moving it.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			Board.Moving = true;
			Board.Draft.BeginDrag();
			Board.RoadPicked?.Invoke(Road);
		}

		/// <summary>Moves it along its road with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Board.Draft.MoveStopLive(Road, Stop, Board.ShareAlong(Road, Board.BoardPoint(eventData.position, eventData.pressEventCamera)));
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.Moving = false;
			StudioEvents.Raise("map.stop_moved", ("map", Board.Draft.Id));
			Board.Dragged = MapBoard.DraggedStop;
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>A corner of the camera's box on the map board, dragged to make the box (one step of Undo the whole drag; the base's box becomes the map's own).</summary>
	public sealed class MapBoxHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public MapBoard Board;

		/// <summary>Which corner: 0 bottom left, 1 bottom right, 2 top left, 3 top right.</summary>
		public int Corner;

		/// <summary>Starts moving the corner.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			Board.Moving = true;
			Board.Draft.BeginDrag();
		}

		/// <summary>Moves the corner with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Board.MoveCorner(Corner, Board.BoardPoint(eventData.position, eventData.pressEventCamera));
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.Moving = false;
			StudioEvents.Raise("map.box_changed", ("map", Board.Draft.Id));
			Board.Dragged = MapBoard.DraggedBox;
			Board.Dropped?.Invoke();
		}
	}
}
