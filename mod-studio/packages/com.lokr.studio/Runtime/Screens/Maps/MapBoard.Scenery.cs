using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Map;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	public sealed partial class MapBoard
	{
		/// <summary>How far past the camera's box a zoom frame's corner snaps onto its edge, in screen units (Ctrl or Alt places it freely: AtlasBoard.PlacesFreely).</summary>
		public const float SnapPixels = 10f;

		/// <summary>A piece's handle across when it shows no picture (an effect, a sound, one that couldn't be built), in the map's units.</summary>
		public const float PieceBox = 1f;

		/// <summary>The zoom from which every piece's name shows under it (below it only the picked piece's and those the game can't build, so a whole map stays legible).</summary>
		public const float NamesFrom = 1.2f;

		/// <summary>The piece of scenery picked (its id), or null.</summary>
		public string SelectedPiece;

		/// <summary>A piece clicked or dragged (its id; null: none).</summary>
		public Action<string> PiecePicked;

		/// <summary>A piece clicked while Try clicks is on (its id): clicked as a player would.</summary>
		public Action<string> PieceClicked;

		/// <summary>Whether a click on a piece clicks it as a player would (Try clicks) rather than picking it.</summary>
		public bool TryingClicks;

		/// <summary>Whether the map's own parts are drawn: the camera's box and the zoom frames (not on a spawnable piece's board).</summary>
		public bool MapParts = true;

		private RectTransform sceneryLayer;

		private RectTransform framesLayer;

		private RectTransform piecesLayer;

		private MapScenery scenery;

		private MapLines pathLines;

		private readonly Dictionary<string, RectTransform> pieceViews = new Dictionary<string, RectTransform>(StringComparer.Ordinal);

		private readonly List<RectTransform> pathViews = new List<RectTransform>();

		private readonly Image[] frameBars = new Image[8];

		private readonly Image[] frameCorners = new Image[2];

		private readonly RectTransform[] frameLabels = new RectTransform[2];

		/// <summary>The map's own scenery and roads on the board's live stage (made at the first Draw), or null.</summary>
		public MapScenery Scenery => scenery;

		/// <summary>A piece's handle on the board (its picture's area, or a box round its place), or null.</summary>
		public RectTransform PieceViewOf(string id)
		{
			return id != null && pieceViews.TryGetValue(id, out RectTransform view) ? view : null;
		}

		/// <summary>The picked piece's path points' handles on the board now.</summary>
		public IReadOnlyList<RectTransform> PathViews => pathViews;

		/// <summary>The handle at a zoom frame's top right corner (farthest, else nearest).</summary>
		public Image ZoomCorner(bool farthest)
		{
			return frameCorners[farthest ? 0 : 1];
		}

		private void DrawScenery()
		{
			if (scenery == null)
			{
				scenery = MapScenery.Make(this, sceneryLayer, Draft, PerMapUnit);
			}
			scenery.Refresh();
			if (!Application.isPlaying)
			{
				return;
			}
			StudioFrames.Wake(0.2f);
		}

		private void ForgetScenery()
		{
			scenery?.Dispose();
			scenery = null;
		}

		/// <summary>The area a piece covers on the map, in its units: its picture's as the game draws it (its renderer's box), else a box over its place.</summary>
		public Rect PieceArea(string id)
		{
			ScenePiece view = scenery?.PieceView(id);
			Vector2 place = Draft.PlaceOf(id);
			if (view != null && view.spriteRenderer != null && view.spriteRenderer.sprite != null)
			{
				Transform root = scenery.Stage.Root;
				Bounds bounds = view.spriteRenderer.bounds;
				Vector2 a = root.InverseTransformPoint(bounds.min);
				Vector2 b = root.InverseTransformPoint(bounds.max);
				Vector2 start = place - (Vector2)root.InverseTransformPoint(view.look.position);
				Rect drawn = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
				drawn.position += start;
				if (drawn.width > 0.01f && drawn.height > 0.01f)
				{
					return drawn;
				}
			}
			return new Rect(place.x - PieceBox / 2f, place.y, PieceBox, PieceBox);
		}

		private void DrawPieces()
		{
			if (Draft == null || piecesLayer == null)
			{
				return;
			}
			List<string> ids = Draft.Map.PieceIds;
			HashSet<string> now = new HashSet<string>(ids, StringComparer.Ordinal);
			foreach (string gone in pieceViews.Keys.Where(id => !now.Contains(id)).ToList())
			{
				if (pieceViews[gone] != null)
				{
					Gone(pieceViews[gone].gameObject);
				}
				pieceViews.Remove(gone);
			}
			StudioTheme theme = StudioTheme.Current;
			float thick = Line * 0.7f / Mathf.Max(0.0001f, zoom);
			foreach (string id in ids)
			{
				if (!pieceViews.TryGetValue(id, out RectTransform view) || view == null)
				{
					view = MakePieceView(id);
					pieceViews[id] = view;
				}
				JSONNode piece = Draft.Map.PieceOf(id);
				Rect area = PieceArea(id);
				view.sizeDelta = area.size * PerMapUnit;
				view.anchoredPosition = area.center * PerMapUnit;
				bool picked = id == SelectedPiece;
				string problem = scenery?.ProblemOf(id);
				bool quiet = piece.HasKey("hidden") && piece["hidden"].IsBoolean && piece["hidden"].AsBool || piece.HasKey("chance") || piece.HasKey("group");
				Color color = problem != null ? theme.ColorOf("error") : picked ? theme.ColorOf("pulse") : theme.ColorOf("muted");
				color.a = picked || problem != null ? 1f : quiet ? 0.8f : 0.45f;
				Vector2 size = view.sizeDelta;
				Vector2[] ends =
				{
					new Vector2(-size.x / 2f, -size.y / 2f), new Vector2(size.x / 2f, -size.y / 2f),
					new Vector2(-size.x / 2f, size.y / 2f), new Vector2(size.x / 2f, size.y / 2f),
					new Vector2(-size.x / 2f, -size.y / 2f), new Vector2(-size.x / 2f, size.y / 2f),
					new Vector2(size.x / 2f, -size.y / 2f), new Vector2(size.x / 2f, size.y / 2f)
				};
				for (int side = 0; side < 4; side++)
				{
					Place(view.Find("Side " + side).GetComponent<Image>(), ends[2 * side], ends[2 * side + 1], picked ? thick * 1.6f : thick, color);
				}
				TextMeshProUGUI label = view.Find("Name").GetComponent<TextMeshProUGUI>();
				string words = PieceLabel(id, piece, problem);
				if (label.text != words)
				{
					label.text = words;
				}
				label.color = problem != null ? theme.ColorOf("error") : theme.ColorOf("onBackground");
				label.gameObject.SetActive(picked || problem != null || zoom >= NamesFrom && (quiet || !piece.HasKey("picture")));
				label.rectTransform.localScale = Vector3.one / Mathf.Max(0.0001f, zoom);
				label.rectTransform.anchoredPosition = new Vector2(0f, -size.y / 2f);
				view.SetAsLastSibling();
			}
			DrawPath();
		}

		/// <summary>What a piece's handle says under it: its id, what shows it when it has no picture (an effect, a sound), how it shows (hidden at first, by chance, one of a group) and why it couldn't be built.</summary>
		public string PieceLabel(string id, JSONNode piece, string problem)
		{
			List<string> parts = new List<string> { id };
			if (!piece.HasKey("picture"))
			{
				parts.Add(piece.HasKey("effect") ? StudioText.Get("map.scenery.label_effect", ("effect", piece["effect"].Value)) : StudioText.Get("map.scenery.label_sound"));
			}
			if (piece.HasKey("hidden") && piece["hidden"].IsBoolean && piece["hidden"].AsBool)
			{
				parts.Add(StudioText.Get("map.scenery.label_hidden"));
			}
			if (piece.HasKey("group") && piece["group"].IsString)
			{
				parts.Add(StudioText.Get("map.scenery.label_group", ("group", piece["group"].Value)));
			}
			else if (piece.HasKey("chance") && piece["chance"].IsNumber)
			{
				parts.Add(StudioText.Get("map.scenery.label_chance", ("percent", Mathf.RoundToInt(piece["chance"].AsFloat * 100f).ToString(System.Globalization.CultureInfo.InvariantCulture))));
			}
			if (problem != null)
			{
				parts.Add(StudioText.Get("map.scenery.label_problem"));
			}
			return string.Join(" · ", parts);
		}

		private RectTransform MakePieceView(string id)
		{
			RectTransform view = Ui.Node("Piece " + id, piecesLayer);
			view.anchorMin = view.anchorMax = view.pivot = new Vector2(0.5f, 0.5f);
			Image hit = view.gameObject.AddComponent<Image>();
			hit.color = new Color(1f, 1f, 1f, 0f);
			MapPieceDrag drag = view.gameObject.AddComponent<MapPieceDrag>();
			drag.Board = this;
			drag.Id = id;
			for (int side = 0; side < 4; side++)
			{
				Bar(view, Vector2.zero, Vector2.right, 1f, Color.clear, "Side " + side);
			}
			TextMeshProUGUI name = Ui.Text(view, id, 14f, true, "onBackground", TextAlignmentOptions.Top);
			name.name = "Name";
			name.enableWordWrapping = false;
			name.raycastTarget = false;
			name.richText = false;
			name.rectTransform.anchorMin = name.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
			name.rectTransform.pivot = new Vector2(0.5f, 1f);
			name.rectTransform.sizeDelta = new Vector2(360f, 22f);
			Outline(name);
			return view;
		}

		private void DrawPath()
		{
			if (pathLines == null)
			{
				RectTransform layer = Layer(Content, "Path");
				layer.SetSiblingIndex(handlesLayer.GetSiblingIndex());
				layer.sizeDelta = new Vector2(LinesRoom, LinesRoom);
				pathLines = layer.gameObject.AddComponent<MapLines>();
				pathLines.raycastTarget = false;
			}
			List<MapLines.Stroke> strokes = new List<MapLines.Stroke>();
			int count = 0;
			JSONNode piece = Draft.Map.PieceOf(SelectedPiece);
			List<Vector2> points = SelectedPiece != null ? Draft.PathOnMap(SelectedPiece) : new List<Vector2>();
			if (piece != null && points.Count > 0)
			{
				float curvature = piece["path"].HasKey("curvature") && piece["path"]["curvature"].IsNumber ? piece["path"]["curvature"].AsFloat : ScenePieces.DefaultCurvature;
				List<Vector2> curve = MapRoads.Curve(points, curvature).Select(p => p * PerMapUnit).ToList();
				float thick = Line / Mathf.Max(0.0001f, zoom);
				Color color = StudioTheme.Current.ColorOf("target");
				strokes.Add(new MapLines.Stroke { Points = curve, Thick = thick * 3f, Color = new Color(0f, 0f, 0f, 0.5f) });
				strokes.Add(new MapLines.Stroke { Points = curve, Thick = thick * 1.4f, Color = color, Dashed = true });
				float size = 16f / Mathf.Max(0.0001f, zoom);
				for (int p = 0; p < points.Count; p++)
				{
					RectTransform view;
					if (count < pathViews.Count && pathViews[count] != null)
					{
						view = pathViews[count];
					}
					else
					{
						Image handle = new GameObject("Path point", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
						view = handle.rectTransform;
						view.SetParent(handlesLayer, false);
						view.anchorMin = view.anchorMax = view.pivot = new Vector2(0.5f, 0.5f);
						view.localRotation = Quaternion.Euler(0f, 0f, 45f);
						view.gameObject.AddComponent<MapPathDrag>().Board = this;
						if (count < pathViews.Count)
						{
							pathViews[count] = view;
						}
						else
						{
							pathViews.Add(view);
						}
					}
					view.GetComponent<Image>().color = p == 0 ? StudioTheme.Current.ColorOf("ok") : color;
					view.sizeDelta = new Vector2(size, size);
					view.anchoredPosition = points[p] * PerMapUnit;
					MapPathDrag drag = view.GetComponent<MapPathDrag>();
					drag.Id = SelectedPiece;
					drag.Point = p;
					view.name = "Path point " + p;
					count++;
				}
			}
			for (int k = pathViews.Count - 1; k >= count; k--)
			{
				if (pathViews[k] != null)
				{
					Gone(pathViews[k].gameObject);
				}
				pathViews.RemoveAt(k);
			}
			pathLines.Strokes = strokes;
			pathLines.SetVerticesDirty();
		}

		/// <summary>The view's heights at the nearest and farthest zoom, in the map's units, as the game has them for the camera's box and the screen shape shown (ModMaps.ZoomRange).</summary>
		public (float nearest, float farthest) ZoomHeights()
		{
			return ModMaps.ZoomRange(CameraBox(), AtlasBoard.Aspect, Draft.Map.Zoom);
		}

		/// <summary>A zoom frame in the map's units: what players see zoomed all the way out (farthest) or in, in the screen shape shown, round the camera's box's middle.</summary>
		public Rect ZoomFrame(bool farthest)
		{
			(float nearest, float far) = ZoomHeights();
			float height = farthest ? far : nearest;
			Vector2 size = new Vector2(height * AtlasBoard.Aspect, height);
			return new Rect(CameraBox().center - size / 2f, size);
		}

		/// <summary>The map units one screen pixel covers at the zoom now.</summary>
		public float UnitsPerPixel()
		{
			float scale = Content != null ? Mathf.Abs(Content.lossyScale.x) : zoom;
			return 1f / Mathf.Max(0.0001f, scale * PerUnit);
		}

		/// <summary>A value moved onto the nearest of some edges within SnapPixels of it on screen; as it is while Ctrl or Alt is held (AtlasBoard.PlacesFreely).</summary>
		public float Snap(float value, params float[] edges)
		{
			if (AtlasBoard.PlacesFreely())
			{
				return value;
			}
			float reach = SnapPixels * UnitsPerPixel();
			float snapped = value;
			foreach (float edge in edges)
			{
				float off = Mathf.Abs(edge - value);
				if (off <= reach)
				{
					reach = off;
					snapped = edge;
				}
			}
			return snapped;
		}

		/// <summary>Sets the farthest or nearest zoom from its frame's top right corner dragged to a map place, the frame kept round the box's middle in the screen's shape, its corner snapping to the box's edges (MapDraft.ZoomLive): the farthest at most what the box allows (ModMaps.ZoomRange); the nearest dragged past the farthest takes it along, the farthest dragged inside the nearest the same.</summary>
		public void SizeZoom(bool farthest, Vector2 at)
		{
			Rect camera = CameraBox();
			float aspect = AtlasBoard.Aspect;
			Vector2 from = at - camera.center;
			float half = Mathf.Max(0.05f, Vector2.Dot(new Vector2(Mathf.Abs(from.x), Mathf.Abs(from.y)), new Vector2(aspect, 1f)) / (aspect * aspect + 1f));
			float onTop = Snap(half, camera.height / 2f);
			half = !Mathf.Approximately(onTop, half) ? onTop : Snap(half * aspect, camera.width / 2f) / aspect;
			(float nearest, float far) = ZoomHeights();
			float most = ModMaps.ZoomRange(camera, aspect, null).farthest;
			float height = Mathf.Min(2f * half, most);
			Draft.ZoomLive(farthest ? new[] { Mathf.Min(nearest, height), height } : new[] { height, Mathf.Max(far, height) });
		}

		private void DrawZoomFrames()
		{
			if (framesLayer == null || handlesLayer == null)
			{
				return;
			}
			framesLayer.gameObject.SetActive(MapParts);
			foreach (Image corner in frameCorners.Where(c => c != null))
			{
				corner.gameObject.SetActive(MapParts);
			}
			if (!MapParts)
			{
				return;
			}
			float thick = Line / Mathf.Max(0.0001f, zoom);
			float edge = 18f / Mathf.Max(0.0001f, zoom);
			for (int which = 0; which < 2; which++)
			{
				bool farthest = which == 0;
				Rect shown = ZoomFrame(farthest);
				Rect drawn = new Rect(shown.position * PerMapUnit, shown.size * PerMapUnit);
				Color color = StudioTheme.Current.ColorOf(farthest ? "target" : "slotLook");
				color.a = Draft.Map.zoom != null ? 1f : 0.7f;
				Vector2[] ends =
				{
					new Vector2(drawn.xMin, drawn.yMin), new Vector2(drawn.xMax, drawn.yMin),
					new Vector2(drawn.xMin, drawn.yMax), new Vector2(drawn.xMax, drawn.yMax),
					new Vector2(drawn.xMin, drawn.yMin), new Vector2(drawn.xMin, drawn.yMax),
					new Vector2(drawn.xMax, drawn.yMin), new Vector2(drawn.xMax, drawn.yMax)
				};
				for (int side = 0; side < 4; side++)
				{
					int i = which * 4 + side;
					if (frameBars[i] == null)
					{
						frameBars[i] = Bar(framesLayer, ends[2 * side], ends[2 * side + 1], thick, color, (farthest ? "Farthest" : "Nearest") + " side " + side);
					}
					else
					{
						Place(frameBars[i], ends[2 * side], ends[2 * side + 1], thick, color);
					}
				}
				if (frameLabels[which] == null)
				{
					frameLabels[which] = FrameLabel(farthest ? StudioText.Get("map.zoom.board_farthest") : StudioText.Get("map.zoom.board_nearest"), farthest ? "Farthest label" : "Nearest label");
				}
				frameLabels[which].GetComponentInChildren<TextMeshProUGUI>().color = color;
				frameLabels[which].localScale = new Vector3(1f / Mathf.Max(0.0001f, zoom), 1f / Mathf.Max(0.0001f, zoom), 1f);
				frameLabels[which].anchoredPosition = new Vector2(drawn.xMin + 2f * thick, drawn.yMax - 2f * thick);
				if (frameCorners[which] == null)
				{
					Image handle = new GameObject(farthest ? "Farthest corner" : "Nearest corner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
					handle.rectTransform.SetParent(handlesLayer, false);
					handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
					MapZoomHandle drag = handle.gameObject.AddComponent<MapZoomHandle>();
					drag.Board = this;
					drag.Farthest = farthest;
					frameCorners[which] = handle;
				}
				frameCorners[which].color = color;
				frameCorners[which].rectTransform.sizeDelta = new Vector2(edge, edge);
				frameCorners[which].rectTransform.anchoredPosition = drawn.max - new Vector2(edge, edge);
			}
		}

		private RectTransform FrameLabel(string words, string name)
		{
			HorizontalLayoutGroup label = Ui.Row(framesLayer, 0f, Ui.Pad(6, 6, 2, 3), name);
			Image shade = label.gameObject.AddComponent<Image>();
			shade.color = new Color(0f, 0f, 0f, 0.65f);
			shade.raycastTarget = false;
			ContentSizeFitter fit = label.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			RectTransform place = (RectTransform)label.transform;
			place.anchorMin = place.anchorMax = new Vector2(0.5f, 0.5f);
			place.pivot = new Vector2(0f, 1f);
			TextMeshProUGUI text = Ui.Text(label.transform, words, 18f, true, "onBackground", TextAlignmentOptions.TopLeft);
			text.enableWordWrapping = false;
			text.raycastTarget = false;
			return place;
		}
	}

	/// <summary>A piece of scenery on the map board: a click picks it (or, while Try clicks is on, clicks it as a player would); dragged, it moves (its path with it), one step of Undo the whole drag.</summary>
	public sealed class MapPieceDrag : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public MapBoard Board;

		/// <summary>Its piece's id.</summary>
		public string Id;

		private Vector2 grab;

		private bool dragging;

		/// <summary>Picks it, or clicks it.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (eventData.dragging)
			{
				return;
			}
			if (Board.TryingClicks && eventData.button == PointerEventData.InputButton.Left)
			{
				Board.PieceClicked?.Invoke(Id);
				return;
			}
			Board.PiecePicked?.Invoke(Id);
		}

		/// <summary>Starts moving it (the map kept for Undo).</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			if (Board.Draft.Map.PieceOf(Id) == null || eventData.button != PointerEventData.InputButton.Left)
			{
				Board.OnBeginDrag(eventData);
				return;
			}
			dragging = true;
			Board.Moving = true;
			grab = Board.BoardPoint(eventData.position, eventData.pressEventCamera) - Board.Draft.PlaceOf(Id);
			Board.Draft.BeginDrag();
			Board.PiecePicked?.Invoke(Id);
		}

		/// <summary>Moves it with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			if (!dragging)
			{
				Board.OnDrag(eventData);
				return;
			}
			Board.Draft.MovePieceLive(Id, Board.BoardPoint(eventData.position, eventData.pressEventCamera) - grab);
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
			StudioEvents.Raise("map.piece_moved", ("piece", Id));
			Board.Dragged = MapBoard.DraggedPiece;
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>A point of the picked piece's path on the map board, dragged to reshape the path (one step of Undo the whole drag).</summary>
	public sealed class MapPathDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public MapBoard Board;

		/// <summary>Its piece's id.</summary>
		public string Id;

		/// <summary>Its point's index in the path.</summary>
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
			Board.Draft.MovePathPointLive(Id, Point, Board.BoardPoint(eventData.position, eventData.pressEventCamera));
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.Moving = false;
			StudioEvents.Raise("map.path_moved", ("piece", Id));
			Board.Dragged = MapBoard.DraggedPath;
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>The top right corner of a zoom frame on the map board, dragged to set how far out (farthest) or how close players zoom (one step of Undo the whole drag).</summary>
	public sealed class MapZoomHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public MapBoard Board;

		/// <summary>Whether it is the farthest view's frame (else the nearest's).</summary>
		public bool Farthest;

		private Vector2 grab;

		/// <summary>Starts moving the corner (the map kept for Undo), where it was grabbed kept (the handle sits just inside the frame's corner).</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			Board.Moving = true;
			Board.Draft.BeginDrag();
			grab = Board.BoardPoint(eventData.position, eventData.pressEventCamera) - Board.ZoomFrame(Farthest).max;
		}

		/// <summary>Moves the corner with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Board.SizeZoom(Farthest, Board.BoardPoint(eventData.position, eventData.pressEventCamera) - grab);
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.Moving = false;
			StudioEvents.Raise("map.zoom_changed", ("map", Board.Draft.Id));
			Board.Dragged = MapBoard.DraggedZoom;
			Board.Dropped?.Invoke();
		}
	}
}
