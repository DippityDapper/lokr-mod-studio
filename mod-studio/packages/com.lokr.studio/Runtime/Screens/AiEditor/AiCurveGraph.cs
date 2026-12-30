using System;
using System.Collections.Generic;
using Lokr.Studio.Ai;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A consideration's curve as a small graph you drag (the kit's AICurveGUI in the program): what it measures across (0 to 1), the part of the score it gives up (0 to 1), drawn as the game evaluates it (AiCurve), with quarter lines, the measure of the last decision marked, and its handles (AiCurveHandle) that move the curve as they are dragged and hand the curve over when let go.</summary>
	[RequireComponent(typeof(CanvasRenderer))]
	public sealed class AiCurveGraph : MaskableGraphic
	{
		private const int Samples = 64;

		/// <summary>The curve drawn.</summary>
		public AiCurve Curve;

		/// <summary>A measure to mark (the last decision's), or NaN for none.</summary>
		public float Measured = float.NaN;

		/// <summary>The line's colour.</summary>
		public Color Line = Color.black;

		/// <summary>The quarter lines' colour.</summary>
		public Color Grid = new Color(0f, 0f, 0f, 0.15f);

		/// <summary>The measure mark's colour.</summary>
		public Color Mark = new Color(0.9f, 0.5f, 0.1f, 0.9f);

		/// <summary>Called with the curve once a handle is let go.</summary>
		public Action<AiCurve> Changed;

		private readonly List<AiCurveHandle> handles = new List<AiCurveHandle>();

		/// <summary>A graph under a parent, of a size, drawing a curve, its handles draggable when changed is given.</summary>
		public static AiCurveGraph Make(Transform parent, AiCurve curve, float width, float height, Action<AiCurve> changed)
		{
			RectTransform frame = Ui.Node("Curve graph", parent);
			Image back = frame.gameObject.AddComponent<Image>();
			back.sprite = StudioTheme.Current.SpriteOf("input");
			back.type = Image.Type.Sliced;
			Ui.Size(frame, width, height).minHeight = height;
			RectTransform plot = Ui.Stretch(Ui.Node("Plot", frame), 12f, 10f, 12f, 10f);
			AiCurveGraph graph = plot.gameObject.AddComponent<AiCurveGraph>();
			graph.raycastTarget = false;
			graph.Curve = curve;
			graph.Line = StudioTheme.Current.ColorOf("accent");
			Color grid = StudioTheme.Current.ColorOf("text");
			grid.a = 0.14f;
			graph.Grid = grid;
			graph.Mark = StudioTheme.Current.ColorOf("area");
			graph.Changed = changed;
			graph.MakeHandles();
			return graph;
		}

		/// <summary>Shows another curve (its handles moved to it).</summary>
		public void Show(AiCurve curve)
		{
			Curve = curve;
			SetVerticesDirty();
			PlaceHandles();
		}

		/// <summary>Where a point of the graph (0 to 1 each way) is in its rectangle's local space.</summary>
		public Vector2 Local(Vector2 point)
		{
			Rect rect = rectTransform.rect;
			return new Vector2(rect.xMin + point.x * rect.width, rect.yMin + point.y * rect.height);
		}

		/// <summary>The graph's point (0 to 1 each way) under a screen position.</summary>
		public Vector2 PointAt(Vector2 screen, Camera eventCamera)
		{
			RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, eventCamera, out Vector2 local);
			Rect rect = rectTransform.rect;
			return new Vector2(Mathf.Clamp01((local.x - rect.xMin) / Mathf.Max(1f, rect.width)), Mathf.Clamp01((local.y - rect.yMin) / Mathf.Max(1f, rect.height)));
		}

		/// <summary>A handle being dragged to a point: the curve moved live (handed over when let go).</summary>
		public void Drag(int which, Vector2 to, Vector2 fixedEnd)
		{
			if (Curve == null)
			{
				return;
			}
			Curve = Curve.Move(which, to, fixedEnd);
			SetVerticesDirty();
			PlaceHandles(which);
		}

		/// <summary>A handle let go: the curve handed over.</summary>
		public void Release()
		{
			if (Curve != null)
			{
				Changed?.Invoke(Curve);
			}
		}

		private void MakeHandles()
		{
			if (Curve == null || Changed == null || !Curve.Draggable)
			{
				return;
			}
			for (int i = 0; i < Curve.Handles().Count; i++)
			{
				Image dot = Ui.Image(transform, "button_primary", null, "Handle " + i);
				dot.preserveAspect = false;
				dot.type = Image.Type.Simple;
				RectTransform rect = dot.rectTransform;
				rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
				rect.sizeDelta = new Vector2(18f, 18f);
				rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
				AiCurveHandle handle = dot.gameObject.AddComponent<AiCurveHandle>();
				handle.Graph = this;
				handle.Which = i;
				handles.Add(handle);
			}
			PlaceHandles();
		}

		private void PlaceHandles(int dragging = -1)
		{
			if (Curve == null)
			{
				return;
			}
			List<Vector2> points = Curve.Handles();
			for (int i = 0; i < handles.Count; i++)
			{
				if (handles[i] == null)
				{
					continue;
				}
				handles[i].gameObject.SetActive(i < points.Count);
				if (i < points.Count && i != dragging)
				{
					((RectTransform)handles[i].transform).anchoredPosition = Local(points[i]) - rectTransform.rect.center;
				}
			}
		}

		/// <summary>Places the handles once the graph has its size.</summary>
		protected override void OnRectTransformDimensionsChange()
		{
			base.OnRectTransformDimensionsChange();
			PlaceHandles();
		}

		/// <summary>Draws the quarter lines, the measure's mark and the curve.</summary>
		protected override void OnPopulateMesh(VertexHelper vh)
		{
			vh.Clear();
			Rect rect = rectTransform.rect;
			for (int i = 0; i <= 4; i++)
			{
				float t = i / 4f;
				float width = i == 0 || i == 4 ? 2f : 1f;
				Segment(vh, new Vector2(rect.xMin + t * rect.width, rect.yMin), new Vector2(rect.xMin + t * rect.width, rect.yMax), width, Grid);
				Segment(vh, new Vector2(rect.xMin, rect.yMin + t * rect.height), new Vector2(rect.xMax, rect.yMin + t * rect.height), width, Grid);
			}
			if (Curve == null)
			{
				return;
			}
			if (!float.IsNaN(Measured))
			{
				float x = rect.xMin + Mathf.Clamp01(Measured) * rect.width;
				Segment(vh, new Vector2(x, rect.yMin), new Vector2(x, rect.yMax), 3f, Mark);
			}
			Vector2 last = Vector2.zero;
			for (int i = 0; i <= Samples; i++)
			{
				float x = i / (float)Samples;
				Vector2 point = new Vector2(rect.xMin + x * rect.width, rect.yMin + Curve.Eval(x) * rect.height);
				if (i > 0)
				{
					Segment(vh, last, point, 3f, Line);
				}
				last = point;
			}
		}

		private static void Segment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
		{
			Vector2 along = b - a;
			if (along.sqrMagnitude < 1e-6f)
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
	}

	/// <summary>A handle of a curve graph: dragged, it moves the curve (the other end of a straight one staying where it was); let go, the graph hands the curve over.</summary>
	public sealed class AiCurveHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The graph it moves.</summary>
		public AiCurveGraph Graph;

		/// <summary>Which of the curve's handles it is.</summary>
		public int Which;

		private Vector2 fixedEnd;

		/// <summary>Notes the end that stays.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			fixedEnd = Graph.Curve != null ? Graph.Curve.Other(Which) : Vector2.zero;
		}

		/// <summary>Moves the curve with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Vector2 to = Graph.PointAt(eventData.position, eventData.pressEventCamera);
			Graph.Drag(Which, to, fixedEnd);
			((RectTransform)transform).anchoredPosition = Graph.Local(to) - Graph.rectTransform.rect.center;
		}

		/// <summary>Hands the curve over.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			StudioSound.Play("switch");
			Graph.Release();
		}
	}
}
