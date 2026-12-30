using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Effects;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A particle value over its life drawn as a small graph in the program's look (the AI editor's curve graph's way): its curve (or two, the space between them filled; a number or a pick between two as flat lines), the particle's life left to right, quarter lines, the least and most values written beside; its keys as handles (ParticleKeyHandle) that move as they are dragged and hand the curve over when let go; a double click on the graph adds a key there (up to 16), one on a key takes it out (two stay); a key's slopes, when it gives them, kept as it moves.</summary>
	[RequireComponent(typeof(CanvasRenderer))]
	public sealed class ParticleCurveGraph : MaskableGraphic, IPointerClickHandler
	{
		private const int Samples = 64;

		/// <summary>The value drawn.</summary>
		public ParticleValue Value;

		/// <summary>The least value the graph shows (its bottom).</summary>
		public double Least;

		/// <summary>The most value the graph shows (its top).</summary>
		public double Most = 1;

		/// <summary>The line's colour.</summary>
		public Color Line = Color.black;

		/// <summary>The quarter lines' colour.</summary>
		public Color Grid = new Color(0f, 0f, 0f, 0.15f);

		/// <summary>Called with the value once a key is let go, added or taken out.</summary>
		public Action<ParticleValue> Changed;

		private readonly List<ParticleKeyHandle> handles = new List<ParticleKeyHandle>();

		/// <summary>A graph under a parent, of a size, drawing a value between a least and a most, its keys draggable when changed is given.</summary>
		public static ParticleCurveGraph Make(Transform parent, ParticleValue value, double least, double most, float width, float height, Action<ParticleValue> changed)
		{
			RectTransform frame = Ui.Node("Particle curve", parent);
			Image back = frame.gameObject.AddComponent<Image>();
			back.sprite = StudioTheme.Current.SpriteOf("input");
			back.type = Image.Type.Sliced;
			Ui.Size(frame, width, height).minHeight = height;
			RectTransform plot = Ui.Stretch(Ui.Node("Plot", frame), 46f, 10f, 12f, 22f);
			ParticleCurveGraph graph = plot.gameObject.AddComponent<ParticleCurveGraph>();
			graph.Value = value;
			graph.Least = least;
			graph.Most = most > least ? most : least + 1;
			graph.Line = StudioTheme.Current.ColorOf("accent");
			Color grid = StudioTheme.Current.ColorOf("text");
			grid.a = 0.14f;
			graph.Grid = grid;
			graph.Changed = changed;
			Label(frame, ParticleValue.Show(graph.Most), new Vector2(0f, 1f), new Vector2(4f, -6f));
			Label(frame, ParticleValue.Show(graph.Least), new Vector2(0f, 0f), new Vector2(4f, 18f));
			Label(frame, StudioText.Get("effects.curve.born"), new Vector2(0f, 0f), new Vector2(46f, 2f));
			TextMeshProUGUI dies = Label(frame, StudioText.Get("effects.curve.dies"), new Vector2(1f, 0f), new Vector2(-120f, 2f));
			dies.alignment = TextAlignmentOptions.BottomRight;
			graph.MakeHandles();
			return graph;
		}

		private static TextMeshProUGUI Label(RectTransform frame, string text, Vector2 corner, Vector2 at)
		{
			TextMeshProUGUI label = Ui.Text(frame, text, 12f, false, "muted");
			label.raycastTarget = false;
			RectTransform rect = label.rectTransform;
			rect.anchorMin = rect.anchorMax = corner;
			rect.pivot = new Vector2(0f, 1f);
			rect.sizeDelta = new Vector2(110f, 16f);
			rect.anchoredPosition = at;
			return label;
		}

		/// <summary>Where a point of the graph (time 0 to 1, a value) is in its rectangle's local space.</summary>
		public Vector2 Local(double time, double value)
		{
			Rect rect = rectTransform.rect;
			return new Vector2(rect.xMin + (float)time * rect.width, rect.yMin + (float)((value - Least) / (Most - Least)) * rect.height);
		}

		/// <summary>The time and value under a screen position, kept inside the graph.</summary>
		public (double time, double value) PointAt(Vector2 screen, Camera eventCamera)
		{
			RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, eventCamera, out Vector2 local);
			Rect rect = rectTransform.rect;
			double time = Mathf.Clamp01((local.x - rect.xMin) / Mathf.Max(1f, rect.width));
			double value = Least + Mathf.Clamp01((local.y - rect.yMin) / Mathf.Max(1f, rect.height)) * (Most - Least);
			return (Math.Round(time, 3), Math.Round(value, 3));
		}

		/// <summary>A key being dragged (of the lower curve, or the upper of two) to a point: kept between its neighbours' times, the curve moved live (handed over when let go).</summary>
		public void Drag(int which, bool upper, double time, double value)
		{
			if (Value == null || !Value.Curved)
			{
				return;
			}
			List<ParticleKey> keys = upper ? Value.Upper : Value.Keys;
			if (which < 0 || which >= keys.Count)
			{
				return;
			}
			double least = which > 0 ? keys[which - 1].Time + 0.01 : 0;
			double most = which < keys.Count - 1 ? keys[which + 1].Time - 0.01 : 1;
			keys[which] = keys[which].MovedTo(Math.Max(least, Math.Min(most, time)), value / (Math.Abs(Value.Multiplier) > 1e-9 ? Value.Multiplier : 1));
			SetVerticesDirty();
			PlaceHandles();
		}

		/// <summary>A key let go: the value handed over.</summary>
		public void Release()
		{
			if (Value != null)
			{
				Changed?.Invoke(Value.Clone());
			}
		}

		/// <summary>A double click on the graph adds a key to the curve there (the nearer one of two), up to 16.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (eventData.clickCount < 2 || Value == null || !Value.Curved || Changed == null)
			{
				return;
			}
			(double time, double value) = PointAt(eventData.position, eventData.pressEventCamera);
			bool upper = Value.Kind == ParticleValueKind.BetweenCurves && Math.Abs(ParticleValue.Eval(Value.Upper, time) * Value.Multiplier - value) < Math.Abs(ParticleValue.Eval(Value.Keys, time) * Value.Multiplier - value);
			List<ParticleKey> keys = upper ? Value.Upper : Value.Keys;
			if (keys.Count >= ParticleValue.MostKeys || keys.Any(k => Math.Abs(k.Time - time) < 0.01))
			{
				return;
			}
			keys.Add(new ParticleKey(time, value / (Math.Abs(Value.Multiplier) > 1e-9 ? Value.Multiplier : 1)));
			keys.Sort((a, b) => a.Time.CompareTo(b.Time));
			StudioSound.Play("switch");
			Release();
		}

		/// <summary>Takes a key out (a double click on it), two staying.</summary>
		public void TakeOut(int which, bool upper)
		{
			List<ParticleKey> keys = upper ? Value.Upper : Value.Keys;
			if (Changed == null || keys.Count <= 2 || which < 0 || which >= keys.Count)
			{
				return;
			}
			keys.RemoveAt(which);
			StudioSound.Play("switch");
			Release();
		}

		private void MakeHandles()
		{
			if (Value == null || !Value.Curved || Changed == null)
			{
				return;
			}
			AddHandles(Value.Keys.Count, false);
			if (Value.Kind == ParticleValueKind.BetweenCurves)
			{
				AddHandles(Value.Upper.Count, true);
			}
			PlaceHandles();
		}

		private void AddHandles(int count, bool upper)
		{
			for (int i = 0; i < count; i++)
			{
				Image dot = Ui.Image(transform, "button_primary", null, (upper ? "Upper key " : "Key ") + i);
				dot.preserveAspect = false;
				dot.type = Image.Type.Simple;
				RectTransform rect = dot.rectTransform;
				rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
				rect.sizeDelta = new Vector2(16f, 16f);
				rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
				ParticleKeyHandle handle = dot.gameObject.AddComponent<ParticleKeyHandle>();
				handle.Graph = this;
				handle.Which = i;
				handle.Upper = upper;
				handles.Add(handle);
			}
		}

		private void PlaceHandles()
		{
			if (Value == null)
			{
				return;
			}
			foreach (ParticleKeyHandle handle in handles.Where(h => h != null))
			{
				List<ParticleKey> keys = handle.Upper ? Value.Upper : Value.Keys;
				if (handle.Which < keys.Count)
				{
					((RectTransform)handle.transform).anchoredPosition = Local(keys[handle.Which].Time, keys[handle.Which].Value * Value.Multiplier) - rectTransform.rect.center;
				}
			}
		}

		/// <summary>Places the handles once the graph has its size.</summary>
		protected override void OnRectTransformDimensionsChange()
		{
			base.OnRectTransformDimensionsChange();
			PlaceHandles();
		}

		/// <summary>Draws the quarter lines, the line at 0 when it is inside, the space between two curves or two numbers, and the curve or curves.</summary>
		protected override void OnPopulateMesh(VertexHelper vh)
		{
			vh.Clear();
			Rect rect = rectTransform.rect;
			for (int i = 0; i <= 4; i++)
			{
				float t = i / 4f;
				float width = i == 0 || i == 4 ? 2f : 1f;
				ParticleDraw.Segment(vh, new Vector2(rect.xMin + t * rect.width, rect.yMin), new Vector2(rect.xMin + t * rect.width, rect.yMax), width, Grid);
				ParticleDraw.Segment(vh, new Vector2(rect.xMin, rect.yMin + t * rect.height), new Vector2(rect.xMax, rect.yMin + t * rect.height), width, Grid);
			}
			if (Least < 0 && Most > 0)
			{
				ParticleDraw.Segment(vh, Local(0, 0), Local(1, 0), 2f, Grid);
			}
			if (Value == null)
			{
				return;
			}
			bool two = Value.Kind == ParticleValueKind.Between || Value.Kind == ParticleValueKind.BetweenCurves;
			Color fill = Line;
			fill.a = 0.22f;
			Vector2 lastLow = Vector2.zero;
			Vector2 lastHigh = Vector2.zero;
			for (int i = 0; i <= Samples; i++)
			{
				double time = i / (double)Samples;
				Vector2 low = Local(time, Clamp(Value.At(time)));
				Vector2 high = Local(time, Clamp(Value.At(time, true)));
				if (i > 0)
				{
					if (two)
					{
						ParticleDraw.Quad(vh, lastLow, low, high, lastHigh, fill);
						ParticleDraw.Segment(vh, lastHigh, high, 3f, Line);
					}
					ParticleDraw.Segment(vh, lastLow, low, 3f, Line);
				}
				lastLow = low;
				lastHigh = high;
			}
		}

		private double Clamp(double value)
		{
			return Math.Max(Least, Math.Min(Most, value));
		}
	}

	/// <summary>A key of a particle curve graph: dragged, it moves its key; let go, the graph hands the curve over; double clicked, it is taken out.</summary>
	public sealed class ParticleKeyHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
	{
		/// <summary>The graph it moves.</summary>
		public ParticleCurveGraph Graph;

		/// <summary>Which of its curve's keys it is.</summary>
		public int Which;

		/// <summary>Whether it is a key of the upper curve of two.</summary>
		public bool Upper;

		/// <summary>Starts a drag.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
		}

		/// <summary>Moves its key with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			(double time, double value) = Graph.PointAt(eventData.position, eventData.pressEventCamera);
			Graph.Drag(Which, Upper, time, value);
		}

		/// <summary>Hands the curve over.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			StudioSound.Play("switch");
			Graph.Release();
		}

		/// <summary>A double click takes its key out.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (eventData.clickCount >= 2 && !eventData.dragging)
			{
				Graph.TakeOut(Which, Upper);
			}
		}
	}

	/// <summary>A particle gradient drawn as a bar in the program's look (Unity's gradient editor in words): a checkerboard behind for its clear parts, the gradient over the particle's life left to right, its colour keys as swatches under it and its alpha keys as grey marks over it (ParticleGradientMark); a mark clicked opens its own settings (the screen's popover), dragged moves its key; a double click on the bar adds a colour key there (up to 8).</summary>
	[RequireComponent(typeof(CanvasRenderer))]
	public sealed class ParticleGradientBar : MaskableGraphic, IPointerClickHandler
	{
		private const int Samples = 48;

		/// <summary>The gradient drawn.</summary>
		public ParticleGradient Gradient;

		/// <summary>Called with the gradient once a key is let go or added.</summary>
		public Action<ParticleGradient> Changed;

		/// <summary>Called with a colour key's index and its mark when the mark is clicked.</summary>
		public Action<int, RectTransform> ColourClicked;

		/// <summary>Called with an alpha key's index and its mark when the mark is clicked.</summary>
		public Action<int, RectTransform> AlphaClicked;

		private readonly List<ParticleGradientMark> marks = new List<ParticleGradientMark>();

		/// <summary>A bar under a parent, of a width, drawing a gradient, its marks clicked and dragged when changed is given.</summary>
		public static ParticleGradientBar Make(Transform parent, ParticleGradient gradient, float width, Action<ParticleGradient> changed, Action<int, RectTransform> colourClicked, Action<int, RectTransform> alphaClicked)
		{
			RectTransform frame = Ui.Node("Particle gradient", parent);
			Ui.Size(frame, width, 74f).minHeight = 74f;
			RectTransform bar = Ui.Node("Bar", frame);
			bar.anchorMin = new Vector2(0f, 0f);
			bar.anchorMax = new Vector2(1f, 1f);
			bar.offsetMin = new Vector2(10f, 24f);
			bar.offsetMax = new Vector2(-10f, -24f);
			ParticleGradientBar drawn = bar.gameObject.AddComponent<ParticleGradientBar>();
			drawn.Gradient = gradient;
			drawn.Changed = changed;
			drawn.ColourClicked = colourClicked;
			drawn.AlphaClicked = alphaClicked;
			drawn.MakeMarks();
			return drawn;
		}

		/// <summary>The time (0 to 1) under a screen position.</summary>
		public double TimeAt(Vector2 screen, Camera eventCamera)
		{
			RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, eventCamera, out Vector2 local);
			Rect rect = rectTransform.rect;
			return Math.Round(Mathf.Clamp01((local.x - rect.xMin) / Mathf.Max(1f, rect.width)), 3);
		}

		/// <summary>A mark being dragged to a time: kept between its neighbours', the bar redrawn live.</summary>
		public void Drag(int which, bool alpha, double time)
		{
			if (alpha)
			{
				List<ParticleKey> alphas = Gradient.AlphasNow().ToList();
				double least = which > 0 ? alphas[which - 1].Time + 0.01 : 0;
				double most = which < alphas.Count - 1 ? alphas[which + 1].Time - 0.01 : 1;
				alphas[which] = new ParticleKey(Math.Max(least, Math.Min(most, time)), alphas[which].Value);
				Gradient.Alphas = alphas;
			}
			else
			{
				double least = which > 0 ? Gradient.Colours[which - 1].Time + 0.01 : 0;
				double most = which < Gradient.Colours.Count - 1 ? Gradient.Colours[which + 1].Time - 0.01 : 1;
				Gradient.Colours[which] = new ParticleColourKey(Math.Max(least, Math.Min(most, time)), Gradient.Colours[which].Colour);
			}
			SetVerticesDirty();
			PlaceMarks();
		}

		/// <summary>A mark let go: the gradient handed over.</summary>
		public void Release()
		{
			Changed?.Invoke(Gradient.Clone());
		}

		/// <summary>A double click on the bar adds a colour key there, its colour the gradient's there.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (eventData.clickCount < 2 || Changed == null || Gradient.Colours.Count >= ParticleGradient.MostKeys)
			{
				return;
			}
			double time = TimeAt(eventData.position, eventData.pressEventCamera);
			if (Gradient.Colours.Any(c => Math.Abs(c.Time - time) < 0.01))
			{
				return;
			}
			Gradient.Colours.Add(new ParticleColourKey(time, ParticleColours.Hex(Gradient.At(time))));
			Gradient.Colours.Sort((a, b) => a.Time.CompareTo(b.Time));
			StudioSound.Play("switch");
			Release();
		}

		private void MakeMarks()
		{
			for (int i = 0; i < Gradient.Colours.Count; i++)
			{
				AddMark(i, false);
			}
			List<ParticleKey> alphas = Gradient.AlphasNow();
			for (int i = 0; i < alphas.Count; i++)
			{
				AddMark(i, true);
			}
			PlaceMarks();
		}

		private void AddMark(int which, bool alpha)
		{
			Image face = Ui.Image(transform, "input", null, (alpha ? "Alpha key " : "Colour key ") + which);
			face.type = Image.Type.Sliced;
			RectTransform rect = face.rectTransform;
			rect.anchorMin = rect.anchorMax = new Vector2(0f, alpha ? 1f : 0f);
			rect.pivot = new Vector2(0.5f, alpha ? 0f : 1f);
			rect.sizeDelta = new Vector2(20f, 20f);
			Image fill = Ui.Fill(face.transform, "text", 1f, "Colour");
			fill.raycastTarget = false;
			Ui.Stretch(fill.rectTransform, 4f, 4f, 4f, 4f);
			if (alpha)
			{
				float value = (float)Gradient.AlphasNow()[which].Value;
				fill.color = new Color(value, value, value, 1f);
			}
			else
			{
				fill.color = ParticleColours.Parse(Gradient.Colours[which].Colour, out Color colour) ? new Color(colour.r, colour.g, colour.b, 1f) : Color.white;
			}
			ParticleGradientMark mark = face.gameObject.AddComponent<ParticleGradientMark>();
			mark.Bar = this;
			mark.Which = which;
			mark.Alpha = alpha;
			marks.Add(mark);
		}

		private void PlaceMarks()
		{
			Rect rect = rectTransform.rect;
			List<ParticleKey> alphas = Gradient.AlphasNow();
			foreach (ParticleGradientMark mark in marks.Where(m => m != null))
			{
				double time = mark.Alpha ? (mark.Which < alphas.Count ? alphas[mark.Which].Time : 0) : (mark.Which < Gradient.Colours.Count ? Gradient.Colours[mark.Which].Time : 0);
				RectTransform at = (RectTransform)mark.transform;
				at.anchoredPosition = new Vector2((float)time * rect.width, mark.Alpha ? 2f : -2f);
			}
		}

		/// <summary>Places the marks once the bar has its size.</summary>
		protected override void OnRectTransformDimensionsChange()
		{
			base.OnRectTransformDimensionsChange();
			PlaceMarks();
		}

		/// <summary>Draws the checkerboard and the gradient over it.</summary>
		protected override void OnPopulateMesh(VertexHelper vh)
		{
			vh.Clear();
			Rect rect = rectTransform.rect;
			const float square = 8f;
			for (float x = rect.xMin; x < rect.xMax; x += square)
			{
				for (float y = rect.yMin; y < rect.yMax; y += square)
				{
					bool light = (Mathf.FloorToInt((x - rect.xMin) / square) + Mathf.FloorToInt((y - rect.yMin) / square)) % 2 == 0;
					Color tone = light ? new Color(0.75f, 0.75f, 0.75f, 1f) : new Color(0.45f, 0.45f, 0.45f, 1f);
					float right = Mathf.Min(rect.xMax, x + square);
					float top = Mathf.Min(rect.yMax, y + square);
					ParticleDraw.Quad(vh, new Vector2(x, y), new Vector2(right, y), new Vector2(right, top), new Vector2(x, top), tone);
				}
			}
			if (Gradient == null)
			{
				return;
			}
			for (int i = 0; i < Samples; i++)
			{
				double a = i / (double)Samples;
				double b = (i + 1) / (double)Samples;
				float left = rect.xMin + (float)a * rect.width;
				float right = rect.xMin + (float)b * rect.width;
				Color from = Gradient.At(Gradient.Fixed ? (a + b) / 2 : a);
				Color to = Gradient.Fixed ? from : Gradient.At(b);
				ParticleDraw.Quad(vh, new Vector2(left, rect.yMin), new Vector2(right, rect.yMin), new Vector2(right, rect.yMax), new Vector2(left, rect.yMax), from, to, to, from);
			}
		}
	}

	/// <summary>A key's mark on a particle gradient bar: clicked, it opens its key's settings; dragged, it moves its key's time; let go, the bar hands the gradient over.</summary>
	public sealed class ParticleGradientMark : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
	{
		/// <summary>The bar it is on.</summary>
		public ParticleGradientBar Bar;

		/// <summary>Which of its keys it is.</summary>
		public int Which;

		/// <summary>Whether it is an alpha key's.</summary>
		public bool Alpha;

		private bool dragged;

		/// <summary>Starts a drag.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			dragged = true;
		}

		/// <summary>Moves its key with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Bar.Drag(Which, Alpha, Bar.TimeAt(eventData.position, eventData.pressEventCamera));
		}

		/// <summary>Hands the gradient over.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			StudioSound.Play("switch");
			Bar.Release();
		}

		/// <summary>Opens its key's settings.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (dragged)
			{
				dragged = false;
				return;
			}
			StudioSound.Play("click");
			if (Alpha)
			{
				Bar.AlphaClicked?.Invoke(Which, (RectTransform)transform);
			}
			else
			{
				Bar.ColourClicked?.Invoke(Which, (RectTransform)transform);
			}
		}
	}

	/// <summary>Lines and four-cornered shapes drawn into a UI graphic's mesh.</summary>
	public static class ParticleDraw
	{
		/// <summary>A line of a width from a to b.</summary>
		public static void Segment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
		{
			Vector2 along = b - a;
			if (along.sqrMagnitude < 1e-6f)
			{
				return;
			}
			Vector2 side = new Vector2(-along.y, along.x).normalized * (width / 2f);
			Quad(vh, a - side, a + side, b + side, b - side, color);
		}

		/// <summary>A shape of four corners in one colour.</summary>
		public static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
		{
			Quad(vh, a, b, c, d, color, color, color, color);
		}

		/// <summary>A shape of four corners, each its own colour.</summary>
		public static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
		{
			int start = vh.currentVertCount;
			UIVertex vertex = UIVertex.simpleVert;
			vertex.position = a;
			vertex.color = ca;
			vh.AddVert(vertex);
			vertex.position = b;
			vertex.color = cb;
			vh.AddVert(vertex);
			vertex.position = c;
			vertex.color = cc;
			vh.AddVert(vertex);
			vertex.position = d;
			vertex.color = cd;
			vh.AddVert(vertex);
			vh.AddTriangle(start, start + 1, start + 2);
			vh.AddTriangle(start, start + 2, start + 3);
		}
	}
}
