using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The animation details' filmstrip under the stage: a line for each event the fight listens for (starts, hits, ends; on an animation the game loops only those it fires) and any other the animation fires, with a marker over each frame it fires on (dragged along its line to another frame, or a click on the line moving the nearest marker there or putting the event there, × taking it out), and the frames as pictures with their numbers (a click shows that frame; a body without pictures shows a row of numbered cells), the frame showing lit. Laid out by its width each frame: every frame fits, the frames sharing the whole width (the lines reach the panel's right edge however few the frames); numbers are shown every few frames when they are narrow, and never past the strip's right end.</summary>
	public sealed class AnimationTimeline : MonoBehaviour
	{
		/// <summary>The width of the lines' names, in canvas units.</summary>
		public const float LabelWidth = 150f;

		/// <summary>The height of an event's line.</summary>
		public const float LaneHeight = 30f;

		/// <summary>The narrowest a frame's cell gets (an animation of hundreds of frames beside a docked tutorial card still fits the panel: its numbers are shown every 50 or 100 frames then).</summary>
		public const float CellLeast = 1f;

		/// <summary>The height of the frames' row with pictures.</summary>
		public const float StripHeight = 86f;

		/// <summary>The height of the frames' row without pictures (a game body's).</summary>
		public const float NumbersHeight = 30f;

		/// <summary>The room kept between two frame numbers along the strip, in canvas units: numbers are shown every few frames, as few as keep them this far apart (the widest number's width measured).</summary>
		public const float NumberGap = 8f;

		/// <summary>The events every animation's lines show, the fight's three.</summary>
		public static readonly string[] Core = { FlipbookDetails.Start, FlipbookDetails.Action, FlipbookDetails.End };

		/// <summary>The animation shown.</summary>
		public AnimationTrack Track;

		/// <summary>The frame showing now.</summary>
		public int Current;

		/// <summary>Called with a frame clicked.</summary>
		public Action<int> FrameClicked;

		/// <summary>Called with an event, the frame one of its markers was dragged from (-1: a click on its line, for the nearest marker or a new one; -2: a click with Shift held, for another marker) and the frame it was dropped on.</summary>
		public Action<string, int, int> EventMoved;

		/// <summary>Called with an event taken out.</summary>
		public Action<string> EventRemoved;

		/// <summary>The pictures shown in the frames, by file (made by the page, which owns them).</summary>
		public Func<string, Texture> Picture;

		private readonly List<(string ev, RectTransform lane, List<(RectTransform marker, int frame)> markers)> lanes = new List<(string, RectTransform, List<(RectTransform, int)>)>();

		private readonly List<(RectTransform cell, Image back, RawImage picture, TextMeshProUGUI number)> cells = new List<(RectTransform, Image, RawImage, TextMeshProUGUI)>();

		private float laidOutFor = -1f;

		private int litFrame = -1;

		/// <summary>The marker being dragged, or null.</summary>
		internal RectTransform Dragging;

		/// <summary>The width a frame's cell has now.</summary>
		public float CellWidth { get; private set; }

		/// <summary>The lines' event names, in order shown.</summary>
		public IEnumerable<string> Lines => lanes.Select(l => l.ev);

		/// <summary>The events a track's lines show: the fight's three (on an animation the game loops, only those it fires), then any other it fires.</summary>
		public static List<string> LinesOf(AnimationTrack track)
		{
			List<string> fired = track.AllEvents();
			List<string> shown = Core.Where(e => !track.Loops || fired.Contains(e)).ToList();
			shown.AddRange(fired.Where(e => !Core.Contains(e)));
			return shown;
		}

		/// <summary>Lays a timeline for a track out in a rectangle (its height StripHeight and a line per event; its width the rectangle's).</summary>
		public static AnimationTimeline Build(RectTransform parent, AnimationTrack track, int current)
		{
			RectTransform root = Ui.Node("Timeline", parent);
			AnimationTimeline timeline = root.gameObject.AddComponent<AnimationTimeline>();
			timeline.Track = track;
			timeline.Current = current;
			List<string> shown = LinesOf(track);
			Ui.Size(root, height: HeightOf(track), flexibleWidth: 1f).minHeight = HeightOf(track);
			foreach (string ev in shown)
			{
				timeline.Lane(ev);
			}
			for (int f = 0; f < track.Frames; f++)
			{
				timeline.Cell(f);
			}
			return timeline;
		}

		/// <summary>The height a timeline of a track takes.</summary>
		public static float HeightOf(AnimationTrack track)
		{
			return LinesOf(track).Count * LaneHeight + RowHeight(track) + 4f;
		}

		/// <summary>The height of a track's frames' row: with pictures, or numbers only.</summary>
		private static float RowHeight(AnimationTrack track)
		{
			return track.Files.Count > 0 ? StripHeight : NumbersHeight;
		}

		private void Lane(string ev)
		{
			RectTransform lane = Ui.Node("Line " + ev, transform);
			Top(lane);
			Image catcher = lane.gameObject.AddComponent<Image>();
			catcher.color = new Color(1f, 1f, 1f, 0.001f);
			TimelineLane click = lane.gameObject.AddComponent<TimelineLane>();
			click.Timeline = this;
			click.Event = ev;
			string meaning = FlipbookWords.EventMeaning(ev);
			TextMeshProUGUI name = Ui.Text(lane, FlipbookWords.Event(ev), WorkbenchUi.NoteSize, true, "text", TextAlignmentOptions.MidlineLeft);
			name.enableWordWrapping = false;
			name.overflowMode = TextOverflowModes.Ellipsis;
			RectTransform nameRect = name.rectTransform;
			nameRect.anchorMin = new Vector2(0f, 0f);
			nameRect.anchorMax = new Vector2(0f, 1f);
			nameRect.pivot = new Vector2(0f, 0.5f);
			nameRect.sizeDelta = new Vector2(LabelWidth - (Removable(ev) ? 34f : 8f), 0f);
			nameRect.anchoredPosition = new Vector2(4f, 0f);
			if (Removable(ev))
			{
				ThemedButton remove = WorkbenchUi.Small(lane, StudioText.Get("anim_details.timeline.remove"), () => EventRemoved?.Invoke(ev), ButtonKind.Plain, 26f, 26f);
				remove.name = "Remove " + ev;
				RectTransform r = (RectTransform)remove.transform;
				r.anchorMin = new Vector2(0f, 0.5f);
				r.anchorMax = new Vector2(0f, 0.5f);
				r.pivot = new Vector2(0f, 0.5f);
				r.sizeDelta = new Vector2(26f, 26f);
				r.anchoredPosition = new Vector2(LabelWidth - 30f, 0f);
				remove.GetComponent<LayoutElement>().ignoreLayout = true;
			}
			Image track = Ui.Fill(lane, "text", 0.12f, "Track");
			RectTransform trackRect = track.rectTransform;
			trackRect.anchorMin = new Vector2(0f, 0.5f);
			trackRect.anchorMax = new Vector2(1f, 0.5f);
			trackRect.pivot = new Vector2(0f, 0.5f);
			trackRect.offsetMin = new Vector2(LabelWidth, -2f);
			trackRect.offsetMax = new Vector2(0f, 2f);
			track.raycastTarget = false;
			List<(RectTransform marker, int frame)> markers = new List<(RectTransform, int)>();
			for (int f = 0; f < Track.Events.Count; f++)
			{
				if (!Track.Events[f].Contains(ev))
				{
					continue;
				}
				Image face = Ui.Fill(lane, ColourOf(ev), 1f, markers.Count == 0 ? "Marker " + ev : "Marker " + ev + " " + f);
				RectTransform marker = face.rectTransform;
				marker.anchorMin = new Vector2(0f, 0.5f);
				marker.anchorMax = new Vector2(0f, 0.5f);
				marker.pivot = new Vector2(0.5f, 0.5f);
				marker.sizeDelta = new Vector2(18f, 24f);
				if (Track.Editable)
				{
					TimelineMarker drag = face.gameObject.AddComponent<TimelineMarker>();
					drag.Timeline = this;
					drag.Event = ev;
					drag.From = f;
				}
				else
				{
					face.raycastTarget = false;
				}
				markers.Add((marker, f));
			}
			if (meaning != null)
			{
				lane.gameObject.AddComponent<TimelineHint>().Text = meaning;
			}
			lanes.Add((ev, lane, markers));
		}

		private void Cell(int frame)
		{
			Image back = Ui.Fill(transform, "card", 1f, "Frame " + frame);
			RectTransform cell = back.rectTransform;
			Top(cell);
			Button button = back.gameObject.AddComponent<Button>();
			button.targetGraphic = back;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() => FrameClicked?.Invoke(frame));
			RawImage picture = null;
			if (Track.Files.Count > frame)
			{
				RectTransform holder = Ui.Stretch(Ui.Node("Picture holder", cell), 3f, 3f, 3f, 20f);
				picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
				picture.transform.SetParent(holder, false);
				picture.raycastTarget = false;
				Ui.Stretch(picture.rectTransform);
				AspectRatioFitter fit = picture.gameObject.AddComponent<AspectRatioFitter>();
				fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
			}
			TextMeshProUGUI number = Ui.Text(cell, (frame + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), 15f, false, "muted", TextAlignmentOptions.Bottom);
			number.enableWordWrapping = false;
			Ui.Stretch(number.rectTransform, 0f, 0f, 0f, 2f);
			cells.Add((cell, back, picture, number));
		}

		/// <summary>Whether an event can be taken out: one the animation fires, unless it is one of the fight's three in an animation the game doesn't loop (the fight waits for them there, so they are only moved).</summary>
		public bool Removable(string ev)
		{
			return Track.Editable && Track.FrameOf(ev) >= 0 && (Track.Loops || !Core.Contains(ev));
		}

		/// <summary>Anchors a piece to the timeline's top left, to be placed by hand.</summary>
		private static void Top(RectTransform rect)
		{
			rect.anchorMin = new Vector2(0f, 1f);
			rect.anchorMax = new Vector2(0f, 1f);
			rect.pivot = new Vector2(0f, 1f);
		}

		/// <summary>The theme colour of an event's marker.</summary>
		public static string ColourOf(string ev)
		{
			switch (ev)
			{
				case FlipbookDetails.Start: return "ok";
				case FlipbookDetails.Action: return "error";
				case FlipbookDetails.End: return "slotNumber";
				default: return "slotStatus";
			}
		}

		/// <summary>The frame under a point of a line (in its rectangle), kept within the animation.</summary>
		public int FrameAt(RectTransform lane, Vector2 screen, Camera camera)
		{
			RectTransformUtility.ScreenPointToLocalPointInRectangle(lane, screen, camera, out Vector2 local);
			float x = local.x - lane.rect.xMin - LabelWidth;
			return Mathf.Clamp(Mathf.FloorToInt(x / Mathf.Max(1f, CellWidth)), 0, Mathf.Max(0, Track.Frames - 1));
		}

		/// <summary>The middle of a frame's cell across the timeline, from its left.</summary>
		public float CentreOf(int frame)
		{
			return LabelWidth + (frame + 0.5f) * CellWidth;
		}

		/// <summary>Lights the frame showing (at once, without waiting for the next layout).</summary>
		public void Show(int frame)
		{
			Current = frame;
			Light();
		}

		private void Light()
		{
			if (litFrame == Current)
			{
				return;
			}
			litFrame = Current;
			Color picked = StudioTheme.Current.ColorOf("picked");
			Color card = StudioTheme.Current.ColorOf("card");
			for (int f = 0; f < cells.Count; f++)
			{
				cells[f].back.color = f == Current ? picked : card;
				cells[f].number.color = StudioTheme.Current.ColorOf(f == Current ? "text" : "muted");
			}
		}

		private void LateUpdate()
		{
			float width = ((RectTransform)transform).rect.width;
			if (Mathf.Abs(width - laidOutFor) > 0.5f)
			{
				laidOutFor = width;
				Place(width);
			}
			Light();
		}

		/// <summary>Places the lines and frames for a width.</summary>
		private void Place(float width)
		{
			int frames = Mathf.Max(1, Track.Frames);
			CellWidth = Mathf.Max((width - LabelWidth) / frames, CellLeast);
			float y = 0f;
			foreach ((string ev, RectTransform lane, List<(RectTransform marker, int frame)> markers) in lanes)
			{
				lane.sizeDelta = new Vector2(Mathf.Min(width, LabelWidth + CellWidth * frames), LaneHeight);
				lane.anchoredPosition = new Vector2(0f, -y);
				foreach ((RectTransform marker, int frame) in markers)
				{
					if (marker != Dragging)
					{
						marker.anchoredPosition = new Vector2(CentreOf(frame), 0f);
						marker.sizeDelta = new Vector2(Mathf.Clamp(CellWidth - 2f, 6f, 18f), 24f);
					}
				}
				y += LaneHeight;
			}
			y += 4f;
			float numberWide = cells.Count > 0 ? cells[0].number.GetPreferredValues(frames.ToString(System.Globalization.CultureInfo.InvariantCulture)).x + NumberGap : 30f;
			int step = new[] { 1, 5, 10, 20, 50, 100, 200 }.First(n => n * CellWidth >= numberWide || n == 200);
			float gap = CellWidth >= 8f ? 3f : CellWidth >= 5f ? 1f : 0f;
			for (int f = 0; f < cells.Count; f++)
			{
				RectTransform cell = cells[f].cell;
				cell.sizeDelta = new Vector2(Mathf.Max(1f, CellWidth - gap), RowHeight(Track));
				cell.anchoredPosition = new Vector2(LabelWidth + f * CellWidth, -y);
				bool numbered = (step == 1 || (f + 1) % step == 0 || f == 0) && (f == 0 || LabelWidth + f * CellWidth + (CellWidth + (step == 1 ? 0f : numberWide)) / 2f <= width + 0.5f);
				cells[f].number.gameObject.SetActive(numbered);
				cells[f].number.rectTransform.sizeDelta = new Vector2(step == 1 ? 0f : numberWide, 0f);
				if (numbered && step > 1)
				{
					cell.SetAsLastSibling();
				}
				RawImage picture = cells[f].picture;
				if (picture != null)
				{
					Texture texture = Track.Files.Count > f ? Picture?.Invoke(Track.Files[f]) : null;
					picture.texture = texture;
					picture.gameObject.SetActive(texture != null && CellWidth >= 24f);
					if (texture != null)
					{
						picture.GetComponent<AspectRatioFitter>().aspectRatio = (float)texture.width / Mathf.Max(1, texture.height);
					}
				}
			}
		}

		/// <summary>Moves a dragged marker along its line to a point.</summary>
		internal void Drag(RectTransform marker, string ev, Vector2 screen, Camera camera)
		{
			RectTransform lane = lanes.First(l => l.ev == ev).lane;
			int frame = FrameAt(lane, screen, camera);
			marker.anchoredPosition = new Vector2(CentreOf(frame), 0f);
		}

		/// <summary>Ends a drag: the marker's frame of the event moved onto the frame under the point.</summary>
		internal void Drop(string ev, int from, Vector2 screen, Camera camera)
		{
			RectTransform lane = lanes.First(l => l.ev == ev).lane;
			int frame = FrameAt(lane, screen, camera);
			Dragging = null;
			laidOutFor = -1f;
			if (frame != from)
			{
				EventMoved?.Invoke(ev, from, frame);
			}
		}

		/// <summary>A click on a line: the event put on the frame under it (another marker when add).</summary>
		internal void Put(string ev, RectTransform lane, Vector2 screen, Camera camera, bool add)
		{
			if (!Track.Editable)
			{
				return;
			}
			RectTransformUtility.ScreenPointToLocalPointInRectangle(lane, screen, camera, out Vector2 local);
			if (local.x - lane.rect.xMin < LabelWidth)
			{
				return;
			}
			int frame = FrameAt(lane, screen, camera);
			if (!(frame < Track.Events.Count && Track.Events[frame].Contains(ev)))
			{
				EventMoved?.Invoke(ev, add ? -2 : -1, frame);
			}
		}
	}

	/// <summary>An event's marker on the timeline, dragged along its line.</summary>
	public sealed class TimelineMarker : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>Its timeline.</summary>
		public AnimationTimeline Timeline;

		/// <summary>Its event.</summary>
		public string Event;

		/// <summary>The frame it marks.</summary>
		public int From;

		/// <summary>Starts dragging it.</summary>
		public void OnBeginDrag(PointerEventData data)
		{
			Timeline.Dragging = (RectTransform)transform;
			transform.localScale = Vector3.one * 1.2f;
		}

		/// <summary>Follows the pointer along its line, from frame to frame.</summary>
		public void OnDrag(PointerEventData data)
		{
			Timeline.Drag((RectTransform)transform, Event, data.position, data.pressEventCamera);
		}

		/// <summary>Puts the event on the frame it was dropped over.</summary>
		public void OnEndDrag(PointerEventData data)
		{
			transform.localScale = Vector3.one;
			StudioSound.Play("click");
			Timeline.Drop(Event, From, data.position, data.pressEventCamera);
		}
	}

	/// <summary>An event's line on the timeline: a click puts the event on the frame under it.</summary>
	public sealed class TimelineLane : MonoBehaviour, IPointerClickHandler
	{
		/// <summary>Its timeline.</summary>
		public AnimationTimeline Timeline;

		/// <summary>Its event.</summary>
		public string Event;

		/// <summary>Puts the event on the frame clicked (another marker with Shift held).</summary>
		public void OnPointerClick(PointerEventData data)
		{
			Timeline.Put(Event, (RectTransform)transform, data.position, data.pressEventCamera, Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
		}
	}

	/// <summary>What a piece means, said under the timeline while the pointer is over it (AnimationDetailsPage shows it).</summary>
	public sealed class TimelineHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
	{
		/// <summary>The words.</summary>
		public string Text;

		/// <summary>The hint under the pointer now, or null.</summary>
		public static string Shown { get; private set; }

		/// <summary>Shows its words.</summary>
		public void OnPointerEnter(PointerEventData data)
		{
			Shown = Text;
		}

		/// <summary>Takes its words away.</summary>
		public void OnPointerExit(PointerEventData data)
		{
			if (Shown == Text)
			{
				Shown = null;
			}
		}

		private void OnDisable()
		{
			if (Shown == Text)
			{
				Shown = null;
			}
		}
	}
}
