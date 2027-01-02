using System;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Maps;
using Lokr.Studio.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>What a map step acts on, on a small still of the quest's adventure's map (the map screen's look, MapLooks: made once a map and kept until the quest screen is left): its node ringed (a camera step's view framed when it names a height), or its piece's place (the map's own scenery, or where a spawn step of the quest puts it), the map's other nodes as dots, the place's name beside; a step that names no place shows the whole map with a line saying so.</summary>
	public static class QuestStepPreview
	{
		/// <summary>The still's width, in canvas units.</summary>
		public const float Width = 520f;

		/// <summary>The still's height, in canvas units.</summary>
		public const float Height = 260f;

		/// <summary>How much of the map the still shows from top to bottom around a place, in map units.</summary>
		public const float ViewHeight = 12f;

		/// <summary>The aspect of the game's camera a camera step's view is framed in.</summary>
		public const float CameraAspect = 16f / 9f;

		private static MapLooks.Look look;

		private static string lookKey;

		/// <summary>What a step acts on: its place on the map (null: none it names), the place's name and, for a camera step naming a view height, that height.</summary>
		public sealed class Target
		{
			public Vector2? Place;

			public string Name;

			public float? ViewHeight;

			public bool Piece;
		}

		/// <summary>The look shown now (null before one is made).</summary>
		public static MapLooks.Look Look => look;

		/// <summary>What a step acts on, on the map the names were read from: a camera's, spawn's or effect's node, a scenery step's piece; an empty target for a step naming none (or a place the map hasn't).</summary>
		public static Target TargetOf(QuestStepNames names, JSONNode step)
		{
			Target target = new Target();
			if (names == null || step == null)
			{
				return target;
			}
			switch (QuestMapSteps.GameKind(step))
			{
				case "camera":
				case "spawn":
				case "effect":
					target.Name = QuestMapSteps.NodeOf(step);
					target.Place = names.PlaceOf(target.Name);
					if (target.Place.HasValue && QuestMapSteps.GameKind(step) != "camera")
					{
						target.Place += QuestMapSteps.OffsetOf(step) ?? Vector2.zero;
					}
					JSONNode zoom = QuestMapSteps.ZoomOf(step);
					if (zoom != null && zoom.IsNumber)
					{
						target.ViewHeight = zoom.AsFloat;
					}
					break;
				case "scenery":
					target.Name = QuestMapSteps.Text(step, "scenery");
					target.Place = names.PiecePlace(target.Name);
					target.Piece = true;
					break;
			}
			return target;
		}

		/// <summary>The map's look (made again only when its base or art changed), or null when the names have no map.</summary>
		public static MapLooks.Look LookOf(MapDraft map)
		{
			if (map == null)
			{
				return null;
			}
			Texture2D art = map.ArtTexture();
			string key = map.Id + "|" + map.Map.Base + "|" + (art != null ? art.GetInstanceID().ToString() : "") + "|" + map.Map.pixelsPerUnit + "|" + map.Map.keepDecorations + "|" + PlainPictures.On + "|" + map.Map.IsPlain + "|" + map.Map.bounds;
			if (key == lookKey && look != null)
			{
				return look;
			}
			look?.Dispose();
			lookKey = key;
			look = MapLooks.Make(map.Map.Base, art, map.Map.pixelsPerUnit ?? 0f, map.Map.keepDecorations ?? false, false, map.Map.IsPlain, map.Map.bounds);
			return look;
		}

		/// <summary>Lets the look's picture go (leaving the quest screen, tests).</summary>
		public static void Forget()
		{
			look?.Dispose();
			look = null;
			lookKey = null;
		}

		/// <summary>The part of a map's area the still shows: ViewHeight map units high (more for a camera's view) around a place, in the still's shape, kept inside the area; the whole area in that shape without a place.</summary>
		public static Rect Window(Rect area, Vector2? place, float? viewHeight)
		{
			float aspect = Width / Height;
			if (!place.HasValue)
			{
				float height = Mathf.Max(area.height, area.width / aspect);
				return new Rect(area.center.x - height * aspect / 2f, area.center.y - height / 2f, height * aspect, height);
			}
			float shown = Mathf.Min(Mathf.Max(ViewHeight, (viewHeight ?? 0f) * 1.3f), Mathf.Max(area.height, area.width / aspect));
			Vector2 size = new Vector2(shown * aspect, shown);
			Vector2 min = place.Value - size / 2f;
			min.x = size.x >= area.width ? area.center.x - size.x / 2f : Mathf.Clamp(min.x, area.xMin, area.xMax - size.x);
			min.y = size.y >= area.height ? area.center.y - size.y / 2f : Mathf.Clamp(min.y, area.yMin, area.yMax - size.y);
			return new Rect(min, size);
		}

		/// <summary>Draws the still for a step in a parent: the map's part around what it acts on, its nodes as dots, the target ringed and named ("Target"), a camera's view framed ("Camera view"); a line instead when the names have no map.</summary>
		public static RectTransform Draw(Transform parent, QuestStepNames names, JSONNode step)
		{
			Target target = TargetOf(names, step);
			MapLooks.Look shown = LookOf(names?.Draft);
			if (shown == null)
			{
				WordsUi.Note(parent, names?.Map == null ? StudioText.Get("quest.preview.no_map", ("adventure", names?.Adventure ?? "")) : StudioText.Get("quest.preview.unread", ("map", names.Map))).name = "No map still";
				return null;
			}
			HorizontalLayoutGroup row = Ui.Row(parent, 0f, null, "Map still row");
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandWidth = false;
			row.childForceExpandHeight = false;
			RectTransform holder = Ui.Node("Map still", row.transform);
			LayoutElement size = Ui.Size(holder, Width, Height);
			size.minWidth = Width;
			size.minHeight = Height;
			size.flexibleWidth = 0f;
			RectMask2D mask = holder.gameObject.AddComponent<RectMask2D>();
			mask.enabled = true;
			Rect window = Window(shown.Area, target.Place, target.ViewHeight);
			RawImage picture = new GameObject("Map look", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
			picture.rectTransform.SetParent(holder, false);
			Ui.Stretch(picture.rectTransform);
			picture.texture = shown.Picture;
			picture.raycastTarget = false;
			Rect area = shown.Area;
			picture.uvRect = new Rect((window.x - area.x) / area.width, (window.y - area.y) / area.height, window.width / area.width, window.height / area.height);
			foreach (MapSpec.Node node in names.Draft.Map.nodes)
			{
				if (window.Contains(node.position) && node.id != target.Name)
				{
					Dot(holder, window, node.position, 10f, new Color(0.08f, 0.08f, 0.1f, 0.9f), "Node " + node.id);
					Dot(holder, window, node.position, 6f, Color.white, "Dot " + node.id);
				}
			}
			if (target.ViewHeight.HasValue && target.Place.HasValue)
			{
				Vector2 half = new Vector2(target.ViewHeight.Value * CameraAspect, target.ViewHeight.Value) / 2f;
				RectTransform frame = Ui.Node("Camera view", holder);
				frame.anchorMin = InStill(window, target.Place.Value - half);
				frame.anchorMax = InStill(window, target.Place.Value + half);
				frame.offsetMin = frame.offsetMax = Vector2.zero;
				Color color = StudioTheme.Current.ColorOf("pulse");
				foreach ((Vector2 min, Vector2 max) in new[] { (Vector2.zero, new Vector2(1f, 0f)), (new Vector2(0f, 1f), Vector2.one), (Vector2.zero, new Vector2(0f, 1f)), (new Vector2(1f, 0f), Vector2.one) })
				{
					Image bar = new GameObject("Edge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
					bar.rectTransform.SetParent(frame, false);
					bar.rectTransform.anchorMin = min;
					bar.rectTransform.anchorMax = max;
					bar.rectTransform.sizeDelta = new Vector2(3f, 3f);
					bar.color = color;
					bar.raycastTarget = false;
				}
			}
			if (target.Place.HasValue)
			{
				Dot(holder, window, target.Place.Value, 34f, StudioTheme.Current.ColorOf("pulse"), "Target");
				Dot(holder, window, target.Place.Value, 18f, new Color(0.08f, 0.08f, 0.1f, 1f), "Target rim");
				Dot(holder, window, target.Place.Value, target.Piece ? 10f : 14f, Color.white, "Target dot");
				TextMeshProUGUI name = Ui.Text(holder, target.Name ?? "", WordsUi.NoteSize, true, "onBackground", TextAlignmentOptions.Center);
				name.name = "Target name";
				name.richText = false;
				name.enableWordWrapping = false;
				name.raycastTarget = false;
				Place(name.rectTransform, window, target.Place.Value, new Vector2(260f, 24f));
				name.rectTransform.anchoredPosition += new Vector2(0f, 26f);
			}
			return holder;
		}

		/// <summary>Where a map place is in the still, as its anchors (0 to 1 across and up).</summary>
		public static Vector2 InStill(Rect window, Vector2 place)
		{
			return new Vector2((place.x - window.x) / window.width, (place.y - window.y) / window.height);
		}

		private static void Dot(RectTransform holder, Rect window, Vector2 place, float side, Color color, string name)
		{
			Image dot = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			dot.rectTransform.SetParent(holder, false);
			dot.sprite = MapBoard.Disc();
			dot.color = color;
			dot.raycastTarget = false;
			Place(dot.rectTransform, window, place, new Vector2(side, side));
		}

		private static void Place(RectTransform rect, Rect window, Vector2 place, Vector2 size)
		{
			Vector2 at = InStill(window, place);
			rect.anchorMin = rect.anchorMax = at;
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = size;
			rect.anchoredPosition = Vector2.zero;
		}
	}
}
