using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Ai;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The board a decision was made on, drawn small: the hexes round where everyone stands (more columns either side when the frame is wide, so the board fills it; odd rows shifted right, as the fight's), each unit's hex in its side's colour (the thinker brighter) with its number on it, its health as a bar under the number, the hex the picked option aims at (or moves to) ringed.</summary>
	[RequireComponent(typeof(CanvasRenderer))]
	public sealed class AiBoardGraphic : MaskableGraphic
	{
		private readonly List<(BoardHex hex, Color fill)> filled = new List<(BoardHex, Color)>();

		private readonly List<(BoardHex hex, float share)> bars = new List<(BoardHex, float)>();

		private BoardHex? ringed;

		private BoardHex? mover;

		private int firstColumn;

		private int lastColumn;

		private int shownFirst;

		private int shownLast;

		private int firstRow;

		private int lastRow;

		/// <summary>How opaque the hexes of units other than the one thinking are drawn (and their legend's swatches).</summary>
		public const float OthersAlpha = 0.85f;

		private Color empty = new Color(0f, 0f, 0f, 0.08f);

		private Color ring = Color.yellow;

		private readonly List<TextMeshProUGUI> numbers = new List<TextMeshProUGUI>();

		/// <summary>A board under a parent, of a height, as wide as its layout makes it.</summary>
		public static AiBoardGraphic Make(Transform parent, float height)
		{
			RectTransform frame = Ui.Node("Board", parent);
			Image back = frame.gameObject.AddComponent<Image>();
			back.sprite = StudioTheme.Current.SpriteOf("input");
			back.type = Image.Type.Sliced;
			Ui.Size(frame, height: height, flexibleWidth: 1f).minHeight = height;
			RectTransform plot = Ui.Stretch(Ui.Node("Hexes", frame), 10f, 8f, 10f, 8f);
			AiBoardGraphic board = plot.gameObject.AddComponent<AiBoardGraphic>();
			board.raycastTarget = false;
			Color line = StudioTheme.Current.ColorOf("text");
			line.a = 0.08f;
			board.empty = line;
			board.ring = StudioTheme.Current.ColorOf("target");
			return board;
		}

		/// <summary>Shows where units stand: each with its number (1 up, in order), the thinker's side and its enemies in their colours, the hex to ring (null: none) and a line to it from the one deciding (from).</summary>
		public void Show(IReadOnlyList<AiUnitAt> units, BoardHex? ring, BoardHex? from = null)
		{
			mover = from;
			filled.Clear();
			bars.Clear();
			ringed = ring;
			List<BoardHex> hexes = units.Where(u => !u.dead && RulesBoard.Contains(u.hex)).Select(u => u.hex).ToList();
			if (ring.HasValue && RulesBoard.Contains(ring.Value))
			{
				hexes.Add(ring.Value);
			}
			shownFirst = hexes.Count == 0 ? 0 : Mathf.Max(0, hexes.Min(h => h.column) - 1);
			shownLast = hexes.Count == 0 ? RulesBoard.Width - 1 : Mathf.Min(RulesBoard.Width - 1, hexes.Max(h => h.column) + 1);
			firstColumn = shownFirst;
			lastColumn = shownLast;
			firstRow = hexes.Count == 0 ? 0 : Mathf.Max(0, hexes.Min(h => h.row) - 1);
			lastRow = hexes.Count == 0 ? RulesBoard.Height - 1 : Mathf.Min(RulesBoard.Height - 1, hexes.Max(h => h.row) + 1);
			foreach (TextMeshProUGUI number in numbers)
			{
				if (number != null && Application.isPlaying)
				{
					Destroy(number.gameObject);
				}
				else if (number != null)
				{
					DestroyImmediate(number.gameObject);
				}
			}
			numbers.Clear();
			for (int i = 0; i < units.Count; i++)
			{
				AiUnitAt unit = units[i];
				if (unit.dead || !RulesBoard.Contains(unit.hex))
				{
					continue;
				}
				Color fill = StudioTheme.Current.ColorOf(unit.thinkerSide ? "error" : "accent");
				fill.a = unit.thinker ? 1f : OthersAlpha;
				filled.Add((unit.hex, fill));
				bars.Add((unit.hex, unit.healthMax > 0f ? Mathf.Clamp01(unit.health / unit.healthMax) : 1f));
				TextMeshProUGUI number = Ui.Text(transform, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), 15f, true, Ui.TextOn(fill), TextAlignmentOptions.Center);
				number.enableWordWrapping = false;
				number.rectTransform.anchorMin = number.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
				number.rectTransform.sizeDelta = new Vector2(30f, 20f);
				numbers.Add(number);
			}
			SetVerticesDirty();
			PlaceNumbers();
		}

		/// <summary>Widens the columns shown round where everyone stands until the hexes, as tall as the rows let them be, fill the board's width (as far as the board goes), so the board fills its frame.</summary>
		private void Widen(Rect rect)
		{
			firstColumn = shownFirst;
			lastColumn = shownLast;
			int rows = lastRow - firstRow + 1;
			if (rows <= 0 || rect.width <= 0f || rect.height <= 0f)
			{
				return;
			}
			float width = rect.height / (0.75f * (rows - 1) + 1f) / 0.9f;
			int fit = Mathf.Min(RulesBoard.Width, Mathf.FloorToInt(rect.width / width - 0.5f));
			while (lastColumn - firstColumn + 1 < fit)
			{
				bool left = firstColumn > 0 && (lastColumn >= RulesBoard.Width - 1 || (lastColumn - shownLast) >= (shownFirst - firstColumn));
				if (left)
				{
					firstColumn--;
				}
				else if (lastColumn < RulesBoard.Width - 1)
				{
					lastColumn++;
				}
				else
				{
					break;
				}
			}
		}

		/// <summary>The number shown on each unit's hex, in the order of the legend.</summary>
		private void PlaceNumbers()
		{
			Rect rect = rectTransform.rect;
			Widen(rect);
			for (int i = 0; i < numbers.Count && i < filled.Count; i++)
			{
				numbers[i].rectTransform.anchoredPosition = Centre(filled[i].hex, rect) - rect.center + new Vector2(0f, Size(rect).y * 0.12f);
			}
		}

		/// <summary>Places the numbers once the board has its size.</summary>
		protected override void OnRectTransformDimensionsChange()
		{
			base.OnRectTransformDimensionsChange();
			PlaceNumbers();
		}

		/// <summary>A hex's width and height on the board's rectangle (the hexes as large as fit, a little flattened).</summary>
		private Vector2 Size(Rect rect)
		{
			int columns = lastColumn - firstColumn + 1;
			int rows = lastRow - firstRow + 1;
			float width = rect.width / (columns + 0.5f);
			float height = rect.height / (0.75f * (rows - 1) + 1f);
			float squash = 0.9f;
			if (height > width * squash)
			{
				height = width * squash;
			}
			else
			{
				width = height / squash;
			}
			return new Vector2(width, height);
		}

		private Vector2 Centre(BoardHex hex, Rect rect)
		{
			Vector2 size = Size(rect);
			int columns = lastColumn - firstColumn + 1;
			int rows = lastRow - firstRow + 1;
			float totalWidth = size.x * (columns + 0.5f);
			float totalHeight = size.y * (0.75f * (rows - 1) + 1f);
			float left = rect.center.x - totalWidth / 2f + size.x / 2f;
			float top = rect.center.y + totalHeight / 2f - size.y / 2f;
			float x = left + (hex.column - firstColumn) * size.x + ((hex.row & 1) == 1 ? size.x / 2f : 0f);
			float y = top - (hex.row - firstRow) * size.y * 0.75f;
			return new Vector2(x, y);
		}

		/// <summary>Draws the hexes, the units' fills and health, and the ring.</summary>
		protected override void OnPopulateMesh(VertexHelper vh)
		{
			vh.Clear();
			Rect rect = rectTransform.rect;
			Widen(rect);
			if (lastColumn < firstColumn || lastRow < firstRow)
			{
				return;
			}
			Vector2 size = Size(rect);
			for (int row = firstRow; row <= lastRow; row++)
			{
				for (int column = firstColumn; column <= lastColumn; column++)
				{
					Hexagon(vh, Centre(new BoardHex(column, row), rect), size * 0.94f, empty);
				}
			}
			foreach ((BoardHex hex, Color fill) in filled)
			{
				Hexagon(vh, Centre(hex, rect), size * 0.86f, fill);
			}
			Color back = new Color(0f, 0f, 0f, 0.45f);
			Color health = StudioTheme.Current.ColorOf("ok");
			foreach ((BoardHex hex, float share) in bars)
			{
				Vector2 centre = Centre(hex, rect) + new Vector2(0f, -size.y * 0.22f);
				float width = size.x * 0.56f;
				Box(vh, centre - new Vector2(width / 2f, 3f), new Vector2(width, 6f), back);
				Box(vh, centre - new Vector2(width / 2f, 3f), new Vector2(width * share, 6f), health);
			}
			if (ringed.HasValue)
			{
				Vector2 centre = Centre(ringed.Value, rect);
				Outline(vh, centre, size * 1.0f, 4f, ring);
				if (mover.HasValue && mover.Value != ringed.Value && RulesBoard.Contains(mover.Value))
				{
					Vector2 start = Centre(mover.Value, rect);
					Vector2 towards = (centre - start).normalized;
					Line(vh, start + towards * size.y * 0.42f, centre - towards * size.y * 0.5f, 3f, ring);
				}
			}
		}

		private static Vector2 Corner(Vector2 centre, Vector2 size, int i)
		{
			float angle = Mathf.Deg2Rad * (60f * i + 30f);
			return centre + new Vector2(Mathf.Cos(angle) * size.x / 2f / 0.8660254f, Mathf.Sin(angle) * size.y / 2f);
		}

		private static void Hexagon(VertexHelper vh, Vector2 centre, Vector2 size, Color color)
		{
			int start = vh.currentVertCount;
			UIVertex vertex = UIVertex.simpleVert;
			vertex.color = color;
			vertex.position = centre;
			vh.AddVert(vertex);
			for (int i = 0; i < 6; i++)
			{
				vertex.position = Corner(centre, size, i);
				vh.AddVert(vertex);
			}
			for (int i = 0; i < 6; i++)
			{
				vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 6);
			}
		}

		private static void Outline(VertexHelper vh, Vector2 centre, Vector2 size, float width, Color color)
		{
			for (int i = 0; i < 6; i++)
			{
				Vector2 a = Corner(centre, size, i);
				Vector2 b = Corner(centre, size, (i + 1) % 6);
				Vector2 along = b - a;
				Vector2 side = new Vector2(-along.y, along.x).normalized * (width / 2f);
				int start = vh.currentVertCount;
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
				vh.AddTriangle(start, start + 1, start + 2);
				vh.AddTriangle(start, start + 2, start + 3);
			}
		}

		private static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
		{
			Vector2 along = b - a;
			if (along.sqrMagnitude < 1f)
			{
				return;
			}
			Vector2 side = new Vector2(-along.y, along.x).normalized * (width / 2f);
			int start = vh.currentVertCount;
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
			vh.AddTriangle(start, start + 1, start + 2);
			vh.AddTriangle(start, start + 2, start + 3);
		}

		private static void Box(VertexHelper vh, Vector2 corner, Vector2 size, Color color)
		{
			int start = vh.currentVertCount;
			UIVertex vertex = UIVertex.simpleVert;
			vertex.color = color;
			vertex.position = corner;
			vh.AddVert(vertex);
			vertex.position = corner + new Vector2(0f, size.y);
			vh.AddVert(vertex);
			vertex.position = corner + size;
			vh.AddVert(vertex);
			vertex.position = corner + new Vector2(size.x, 0f);
			vh.AddVert(vertex);
			vh.AddTriangle(start, start + 1, start + 2);
			vh.AddTriangle(start, start + 2, start + 3);
		}
	}
}
