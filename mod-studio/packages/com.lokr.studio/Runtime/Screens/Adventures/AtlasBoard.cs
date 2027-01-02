using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Adventures;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The atlas screen's board (uGUI, our own canvas): the atlas laid out in the atlas scene's canvas units around its middle (AtlasLooks), on the plain surface, a copy of the game's table or the atlas's own art (sized by dragging its corner); its polaroids at their sizes, each the game's polaroid prefab in the state shown (locked, unlocked, won) with its look's scene, or empty (the scene hidden, the shared parts kept) with its own pictures or the plain stand-in, the padlock over it while locked where its look's scene isn't drawn (as the game draws it: the game's, the atlas's own or none), named under it and dragged into place, the picked one sized by its corner (one step of Undo a drag); Unlocked by drawn as arrows from the polaroid to win to the one it unlocks; the camera's box with a handle at each corner, and inside it two screen-shaped frames, the farthest and nearest view (AtlasConfig.ZoomRange, for the screen shape shown), each with a corner to drag; corners snap to the art's edges and the frames to the box, placed freely with Ctrl held (or Alt, which some window managers keep for moving windows). Dragging the board pans it, the wheel zooms about the pointer; Fit shows the camera's box whole.</summary>
	public sealed class AtlasBoard : PanZoomBoard
	{
		/// <summary>The smallest zoom.</summary>
		public const float Least = 0.05f;

		/// <summary>The largest zoom.</summary>
		public const float Most = 1.5f;

		/// <summary>How near, in screen pixels, a dragged corner snaps to an edge it comes close to.</summary>
		public const float SnapPixels = 10f;

		/// <summary>Whether corners dragged now are placed freely, not snapped (Ctrl or Alt held); tests set it.</summary>
		public static Func<bool> PlacesFreely = () => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

		/// <summary>The screen shapes the zoom frames are drawn for (their name and width over height): 16:9, the usual, 16:10 and 21:9.</summary>
		public static readonly IReadOnlyList<(string name, float aspect)> Shapes = new[] { ("16:9", 16f / 9f), ("16:10", 16f / 10f), ("21:9", 21f / 9f) };

		/// <summary>The screen shape the zoom frames are drawn for now, its width over its height (kept while the program runs).</summary>
		public static float Aspect = 16f / 9f;

		/// <summary>The atlas drawn.</summary>
		public AtlasDraft Draft;

		/// <summary>How the polaroids are shown.</summary>
		public AtlasShown Shown;

		/// <summary>The polaroid picked (its adventure), or null.</summary>
		public string Selected;

		/// <summary>A polaroid clicked or dragged (its adventure; null: the board's background clicked).</summary>
		public Action<string> Picked;

		/// <summary>A drag of a polaroid or of the box's corner ended.</summary>
		public Action Dropped;

		/// <summary>Whether a polaroid or a corner of the box is being dragged now.</summary>
		public bool Moving;

		/// <summary>What the last drag moved: polaroid, box, art, zoom or size.</summary>
		public string Dragged;

		/// <summary>The names under the polaroids: an adventure's id to its name.</summary>
		public Func<string, string> NameOf = id => id;

		private RectTransform art;

		private RectTransform box;

		private RectTransform arrows;

		private RectTransform polaroids;

		private RectTransform handles;

		private RectTransform frames;

		private readonly Dictionary<string, (RectTransform view, string key)> views = new Dictionary<string, (RectTransform, string)>(StringComparer.Ordinal);

		private string artKey;

		/// <summary>The smallest zoom.</summary>
		protected override float LeastZoom => Least;

		/// <summary>The largest zoom.</summary>
		protected override float MostZoom => Most;

		/// <summary>The board is laid out in the atlas scene's canvas units.</summary>
		protected override float PerUnit => AtlasLooks.PerUnit;

		/// <summary>A board in a parent (stretched to it), drawing a draft.</summary>
		public static AtlasBoard Make(Transform parent, AtlasDraft draft)
		{
			Image back = Ui.Fill(parent, "stage", 1f, "Atlas board");
			Ui.Stretch(back.rectTransform);
			back.gameObject.AddComponent<RectMask2D>();
			AtlasBoard board = back.gameObject.AddComponent<AtlasBoard>();
			board.Draft = draft;
			board.Content = Ui.Node("Atlas", back.transform);
			board.Content.anchorMin = board.Content.anchorMax = board.Content.pivot = new Vector2(0.5f, 0.5f);
			board.Content.sizeDelta = Vector2.zero;
			board.art = Layer(board.Content, "Art");
			board.box = Layer(board.Content, "Camera box");
			board.arrows = Layer(board.Content, "Unlocks");
			board.polaroids = Layer(board.Content, "Polaroids");
			board.frames = Layer(board.Content, "Zoom frames");
			board.handles = Layer(board.Content, "Box handles");
			board.Content.localScale = new Vector3(board.zoom, board.zoom, 1f);
			board.BackgroundClicked = () => board.Picked?.Invoke(null);
			return board;
		}

		/// <summary>The box of the atlas's art in its units: the game's table, the plain surface (the table's size), or its own art at its pixels per unit (0: as wide as the table), round its middle.</summary>
		public Rect ArtBox()
		{
			Vector2 size = Draft.ChangesGame || Draft.Atlas.OnGameTable ? AtlasLooks.TableSize : AtlasConfig.PlainSize;
			Texture texture = OwnArt();
			if (texture != null)
			{
				float width = Draft.Atlas.pixelsPerUnit > 0f ? texture.width / Draft.Atlas.pixelsPerUnit : AtlasLooks.TableSize.x;
				size = new Vector2(width, width * texture.height / texture.width);
			}
			return new Rect(-size / 2f, size);
		}

		/// <summary>What the atlas is drawn on: its own art, the game's table (the game's atlas, or game:table) or the plain surface.</summary>
		public AtlasGround Ground => Draft.ChangesGame || Draft.Atlas.OnGameTable ? AtlasGround.Table : Draft.Atlas.OnPlainSurface ? AtlasGround.Plain : AtlasGround.Own;

		/// <summary>The box the camera keeps inside: its own, else its art's.</summary>
		public Rect CameraBox()
		{
			return Draft.Atlas.Box ?? ArtBox();
		}

		/// <summary>The atlas's own art's picture (not the game's table or the plain surface), or null.</summary>
		public Texture OwnArt()
		{
			if (Draft.ChangesGame || !OwnArtNamed())
			{
				return null;
			}
			(Texture texture, float _) = AtlasLooks.PictureOf(Draft, Draft.Atlas.background);
			return texture != null && texture.width > 0 && texture.height > 0 ? texture : null;
		}

		/// <summary>The atlas units one screen pixel covers at the zoom now.</summary>
		public float UnitsPerPixel()
		{
			float scale = Content != null ? Mathf.Abs(Content.lossyScale.x) : zoom;
			return 1f / Mathf.Max(0.0001f, scale * PerUnit);
		}

		/// <summary>A value moved onto the nearest of some edges within SnapPixels of it on screen; as it is while PlacesFreely (Ctrl or Alt held).</summary>
		public float Snap(float value, params float[] edges)
		{
			if (PlacesFreely())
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

		/// <summary>Sizes the atlas's own art by its top right corner dragged to an atlas place, the art kept round its middle in its shape: its pixels per unit (polaroids keep their size).</summary>
		public void SizeArt(Vector2 at)
		{
			Texture texture = OwnArt();
			if (texture == null)
			{
				return;
			}
			float aspect = texture.width / (float)texture.height;
			float halfHeight = Mathf.Max(0.05f, Vector2.Dot(at, new Vector2(aspect, 1f)) / (aspect * aspect + 1f));
			Draft.PixelsPerUnitLive(Mathf.Clamp(texture.width / (2f * halfHeight * aspect), MostArtPixelsPerUnit.x, MostArtPixelsPerUnit.y));
		}

		/// <summary>The fewest and most pixels per unit dragging the art's corner gives.</summary>
		public static readonly Vector2 MostArtPixelsPerUnit = new Vector2(1f, 20000f);

		private bool OwnArtNamed()
		{
			return !Draft.Atlas.OnPlainSurface && !Draft.Atlas.background.StartsWith(AtlasConfig.GamePrefix, StringComparison.Ordinal);
		}

		/// <summary>Draws the atlas as it is now: its art (made again only when it changed), the box and its handles, each polaroid (made again only when its look, pictures or state changed, else only moved), the arrows and the picked polaroid's frame.</summary>
		public void Draw()
		{
			if (Draft == null || Content == null)
			{
				return;
			}
			DrawArt();
			DrawBox();
			DrawArtCorner();
			DrawZoomFrames();
			HashSet<string> now = new HashSet<string>(Draft.Atlas.polaroids.Select(p => p.id), StringComparer.Ordinal);
			foreach (string gone in views.Keys.Where(id => !now.Contains(id)).ToList())
			{
				if (views[gone].view != null)
				{
					Destroy(views[gone].view.gameObject);
				}
				views.Remove(gone);
			}
			foreach (AtlasConfig.Polaroid polaroid in Draft.Atlas.polaroids)
			{
				string key = polaroid.look + "|" + polaroid.art + "|" + polaroid.lockedArt + "|" + polaroid.beatenArt + "|" + Shown + "|" + PendingKey(polaroid) + "|" + (polaroid.unlockedBy != null && Draft.Polaroid(polaroid.unlockedBy) == null ? polaroid.unlockedBy : "");
				if (!views.TryGetValue(polaroid.id, out (RectTransform view, string key) had) || had.view == null || had.key != key)
				{
					if (had.view != null)
					{
						Destroy(had.view.gameObject);
					}
					had = (MakePolaroid(polaroid), key);
					views[polaroid.id] = had;
				}
				had.view.anchoredPosition = polaroid.position * AtlasLooks.PerUnit;
				float size = AtlasConfig.ClampScale(polaroid.scale);
				had.view.localScale = new Vector3(size, size, 1f);
				Transform named = had.view.Find("Label");
				if (named != null)
				{
					named.localScale = new Vector3(1f / size, 1f / size, 1f);
				}
				had.view.SetSiblingIndex(Draft.Atlas.polaroids.IndexOf(polaroid));
				Transform frame = had.view.Find("Picked");
				if (frame != null)
				{
					frame.gameObject.SetActive(polaroid.id == Selected);
				}
				TextMeshProUGUI label = had.view.Find("Label/Name")?.GetComponent<TextMeshProUGUI>();
				string words = NameOf(polaroid.id);
				if (label != null && label.text != words)
				{
					label.text = words;
				}
			}
			DrawArrows();
			DrawSizeCorner();
		}

		/// <summary>The view of a polaroid on the board, or null.</summary>
		public RectTransform ViewOf(string id)
		{
			return id != null && views.TryGetValue(id, out (RectTransform view, string key) had) ? had.view : null;
		}

		/// <summary>Zooms and pans so the camera's box and the art show whole in the window (the art's corner to size it in sight).</summary>
		public void Fit()
		{
			Rect camera = CameraBox();
			Rect art = ArtBox();
			FitBox(Rect.MinMaxRect(Mathf.Min(camera.xMin, art.xMin), Mathf.Min(camera.yMin, art.yMin), Mathf.Max(camera.xMax, art.xMax), Mathf.Max(camera.yMax, art.yMax)));
		}

		/// <summary>The atlas's place (in its units) under a screen point.</summary>
		public Vector2 AtlasPoint(Vector2 screen, Camera camera)
		{
			return BoardPoint(screen, camera);
		}

		/// <summary>Redraws the box, the frames, the handles and the arrows, which keep their size on screen.</summary>
		protected override void Zoomed()
		{
			DrawBox();
			DrawArtCorner();
			DrawZoomFrames();
			DrawArrows();
			DrawSizeCorner();
		}

		private void DrawArt()
		{
			string key = Draft.ChangesGame ? "table" : (Draft.Atlas.background ?? "plain") + "|" + Draft.Atlas.pixelsPerUnit + "|" + (Draft.Pending(Draft.Atlas.background)?.GetHashCode() ?? 0);
			if (key == artKey && art.childCount > 0)
			{
				return;
			}
			artKey = key;
			Clear(art);
			Rect shown = ArtBox();
			Texture texture = OwnArt();
			RectTransform made;
			if (texture != null)
			{
				RawImage own = new GameObject("Own art", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
				own.texture = texture;
				own.raycastTarget = false;
				made = own.rectTransform;
			}
			else if (Ground == AtlasGround.Plain)
			{
				Image plain = new GameObject("Plain surface", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
				plain.color = AtlasConfig.PlainColor;
				plain.raycastTarget = false;
				made = plain.rectTransform;
			}
			else
			{
				Sprite table = AtlasLooks.Table();
				Image image = new GameObject(table != null ? "The game's table" : "Table stand-in", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
				image.sprite = table;
				image.color = table != null ? Color.white : StudioTheme.Current.ColorOf("card");
				image.raycastTarget = false;
				made = image.rectTransform;
			}
			made.SetParent(art, false);
			made.anchorMin = made.anchorMax = made.pivot = new Vector2(0.5f, 0.5f);
			made.sizeDelta = shown.size * AtlasLooks.PerUnit;
			made.anchoredPosition = shown.center * AtlasLooks.PerUnit;
		}

		private void DrawBox()
		{
			if (box == null)
			{
				return;
			}
			Rect camera = CameraBox();
			bool own = Draft.Atlas.Box.HasValue;
			float thick = Line / Mathf.Max(0.0001f, zoom);
			Color color = StudioTheme.Current.ColorOf(own ? "pulse" : "muted");
			Rect drawn = new Rect(camera.position * AtlasLooks.PerUnit, camera.size * AtlasLooks.PerUnit);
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
					bars[side] = Bar(box, ends[2 * side], ends[2 * side + 1], thick, color, "Side " + side);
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
					handle.rectTransform.SetParent(handles, false);
					handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
					AtlasBoxHandle drag = handle.gameObject.AddComponent<AtlasBoxHandle>();
					drag.Board = this;
					drag.Corner = corner;
					corners[corner] = handle;
				}
				corners[corner].color = color;
				corners[corner].rectTransform.sizeDelta = new Vector2(edge, edge);
				corners[corner].rectTransform.anchoredPosition = new Vector2(corner % 2 == 0 ? drawn.xMin : drawn.xMax, corner < 2 ? drawn.yMin : drawn.yMax);
			}
		}

		private readonly Image[] bars = new Image[4];

		private Image artCorner;

		/// <summary>The handle just inside the top right corner of the atlas's own art (inside, so it shows when the art fills the board and leaves the box's corner free; none on the game's table or the plain surface), dragged to size it.</summary>
		public Image ArtCorner => artCorner;

		private void DrawArtCorner()
		{
			if (handles == null)
			{
				return;
			}
			bool shown = OwnArt() != null;
			if (artCorner == null)
			{
				if (!shown)
				{
					return;
				}
				artCorner = new GameObject("Art corner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
				artCorner.rectTransform.SetParent(handles, false);
				artCorner.rectTransform.anchorMin = artCorner.rectTransform.anchorMax = artCorner.rectTransform.pivot = new Vector2(0.5f, 0.5f);
				artCorner.gameObject.AddComponent<AtlasArtHandle>().Board = this;
			}
			artCorner.gameObject.SetActive(shown);
			if (!shown)
			{
				return;
			}
			Rect drawn = ArtBox();
			float edge = 22f / Mathf.Max(0.0001f, zoom);
			artCorner.color = StudioTheme.Current.ColorOf("ok");
			artCorner.rectTransform.sizeDelta = new Vector2(edge, edge);
			artCorner.rectTransform.anchoredPosition = drawn.max * AtlasLooks.PerUnit - new Vector2(edge, edge) * 1.3f;
			artCorner.rectTransform.SetAsLastSibling();
		}

		private readonly Image[] corners = new Image[4];

		/// <summary>Moves a corner of the camera's box to an atlas place while its handle is dragged (the opposite corner kept).</summary>
		public void MoveCorner(int corner, Vector2 at)
		{
			Rect art = ArtBox();
			at = new Vector2(Snap(at.x, art.xMin, art.xMax), Snap(at.y, art.yMin, art.yMax));
			Rect now = CameraBox();
			float xMin = corner % 2 == 0 ? Mathf.Min(at.x, now.xMax - 0.5f) : now.xMin;
			float xMax = corner % 2 == 1 ? Mathf.Max(at.x, now.xMin + 0.5f) : now.xMax;
			float yMin = corner < 2 ? Mathf.Min(at.y, now.yMax - 0.5f) : now.yMin;
			float yMax = corner >= 2 ? Mathf.Max(at.y, now.yMin + 0.5f) : now.yMax;
			Draft.BoundsLive(Rect.MinMaxRect(xMin, yMin, xMax, yMax));
		}

		private readonly Image[] frameBars = new Image[8];

		private readonly Image[] frameCorners = new Image[2];

		private readonly RectTransform[] frameLabels = new RectTransform[2];

		/// <summary>The view's heights at the nearest and farthest zoom, in the atlas's units, as the game has them for the camera's box and the screen shape shown (AtlasConfig.ZoomRange).</summary>
		public (float nearest, float farthest) ZoomHeights()
		{
			return AtlasConfig.ZoomRange(CameraBox(), Aspect, Draft.Atlas.zoom);
		}

		/// <summary>A zoom frame in the atlas's units: what players see zoomed all the way out (farthest) or in, in the screen shape shown, centred on the camera's box's middle.</summary>
		public Rect ZoomFrame(bool farthest)
		{
			(float nearest, float far) = ZoomHeights();
			float height = farthest ? far : nearest;
			Vector2 size = new Vector2(height * Aspect, height);
			return new Rect(CameraBox().center - size / 2f, size);
		}

		/// <summary>The handle just inside a zoom frame's top right corner (inside, so the box's own corner stays free to drag).</summary>
		public Image ZoomCorner(bool farthest)
		{
			return frameCorners[farthest ? 0 : 1];
		}

		/// <summary>Sets the farthest or nearest zoom from its frame's top right corner dragged to an atlas place, the frame kept round the box's middle in the screen's shape, its corner snapping to the box's edges (AtlasDraft.ZoomLive): the farthest at most what the box allows (AtlasConfig.ZoomRange); the nearest dragged past the farthest takes it along, the farthest dragged inside the nearest the same.</summary>
		public void SizeZoom(bool farthest, Vector2 at)
		{
			Rect camera = CameraBox();
			Vector2 from = at - camera.center;
			float half = Mathf.Max(0.05f, Vector2.Dot(new Vector2(Mathf.Abs(from.x), Mathf.Abs(from.y)), new Vector2(Aspect, 1f)) / (Aspect * Aspect + 1f));
			float onTop = Snap(half, camera.height / 2f);
			half = !Mathf.Approximately(onTop, half) ? onTop : Snap(half * Aspect, camera.width / 2f) / Aspect;
			(float nearest, float far) = ZoomHeights();
			float most = AtlasConfig.ZoomRange(camera, Aspect, null).farthest;
			float height = Mathf.Min(2f * half, most);
			Draft.ZoomLive(farthest ? new[] { Mathf.Min(nearest, height), height } : new[] { height, Mathf.Max(far, height) });
		}

		private void DrawZoomFrames()
		{
			if (frames == null || handles == null)
			{
				return;
			}
			float thick = Line / Mathf.Max(0.0001f, zoom);
			float edge = 18f / Mathf.Max(0.0001f, zoom);
			for (int which = 0; which < 2; which++)
			{
				bool farthest = which == 0;
				Rect shown = ZoomFrame(farthest);
				Rect drawn = new Rect(shown.position * AtlasLooks.PerUnit, shown.size * AtlasLooks.PerUnit);
				Color color = StudioTheme.Current.ColorOf(farthest ? "target" : "slotLook");
				color.a = Draft.Atlas.zoom != null ? 1f : 0.7f;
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
						frameBars[i] = Bar(frames, ends[2 * side], ends[2 * side + 1], thick, color, (farthest ? "Farthest" : "Nearest") + " side " + side);
					}
					else
					{
						Place(frameBars[i], ends[2 * side], ends[2 * side + 1], thick, color);
					}
				}
				if (frameLabels[which] == null)
				{
					frameLabels[which] = FrameLabel(farthest ? StudioText.Get("atlas.zoom.board_farthest") : StudioText.Get("atlas.zoom.board_nearest"), farthest ? "Farthest label" : "Nearest label");
				}
				frameLabels[which].GetComponentInChildren<TextMeshProUGUI>().color = color;
				frameLabels[which].localScale = new Vector3(1f / Mathf.Max(0.0001f, zoom), 1f / Mathf.Max(0.0001f, zoom), 1f);
				frameLabels[which].anchoredPosition = new Vector2(drawn.xMin + 2f * thick, drawn.yMax - 2f * thick);
				if (frameCorners[which] == null)
				{
					Image handle = new GameObject(farthest ? "Farthest corner" : "Nearest corner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
					handle.rectTransform.SetParent(handles, false);
					handle.rectTransform.anchorMin = handle.rectTransform.anchorMax = handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
					AtlasZoomHandle drag = handle.gameObject.AddComponent<AtlasZoomHandle>();
					drag.Board = this;
					drag.Farthest = farthest;
					frameCorners[which] = handle;
				}
				frameCorners[which].color = color;
				frameCorners[which].rectTransform.sizeDelta = new Vector2(edge, edge);
				frameCorners[which].rectTransform.anchoredPosition = drawn.max - new Vector2(edge, edge);
			}
		}

		/// <summary>A zoom frame's name on the board: its words on a dark shade (legible on any art), catching no clicks, its top left at its place.</summary>
		private RectTransform FrameLabel(string words, string name)
		{
			HorizontalLayoutGroup label = Ui.Row(frames, 0f, Ui.Pad(6, 6, 2, 3), name);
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

		private Image sizeCorner;

		private readonly Image[] sizeBars = new Image[4];

		/// <summary>The handle at the picked polaroid's top right corner (its picture box's, at its size), dragged to size it; null or hidden with none picked.</summary>
		public Image SizeCorner => sizeCorner;

		/// <summary>The box a polaroid's pictures are fitted into at its size, in the atlas's units: the game's AtlasConfig.PictureBox where the game draws an empty polaroid's picture (AtlasConfig.PictureRect), from the polaroid's place.</summary>
		public static Rect PictureArea(AtlasConfig.Polaroid polaroid)
		{
			Rect area = AtlasConfig.PictureRect(AtlasConfig.PictureBox, polaroid.scale);
			return new Rect(polaroid.position + area.position, area.size);
		}

		/// <summary>Sizes a polaroid by its picture box's top right corner dragged to an atlas place, its shape kept (AtlasDraft.ScaleLive): its scale from how far the corner is from the polaroid's place.</summary>
		public void SizePolaroid(string id, Vector2 at)
		{
			AtlasConfig.Polaroid polaroid = Draft.Polaroid(id);
			if (polaroid == null)
			{
				return;
			}
			Vector2 corner = AtlasConfig.PictureRect(AtlasConfig.PictureBox, 1f).max;
			Draft.ScaleLive(id, Vector2.Dot(at - polaroid.position, corner) / Mathf.Max(0.0001f, corner.sqrMagnitude));
		}

		private void DrawSizeCorner()
		{
			if (handles == null)
			{
				return;
			}
			AtlasConfig.Polaroid polaroid = Selected == null ? null : Draft.Polaroid(Selected);
			if (polaroid == null)
			{
				if (sizeCorner != null)
				{
					sizeCorner.gameObject.SetActive(false);
					foreach (Image bar in sizeBars.Where(b => b != null))
					{
						bar.gameObject.SetActive(false);
					}
				}
				return;
			}
			Rect area = PictureArea(polaroid);
			Rect drawn = new Rect(area.position * AtlasLooks.PerUnit, area.size * AtlasLooks.PerUnit);
			float thick = Line * 0.6f / Mathf.Max(0.0001f, zoom);
			Color color = StudioTheme.Current.ColorOf("accent");
			color.a = 0.8f;
			Vector2[] ends =
			{
				new Vector2(drawn.xMin, drawn.yMin), new Vector2(drawn.xMax, drawn.yMin),
				new Vector2(drawn.xMin, drawn.yMax), new Vector2(drawn.xMax, drawn.yMax),
				new Vector2(drawn.xMin, drawn.yMin), new Vector2(drawn.xMin, drawn.yMax),
				new Vector2(drawn.xMax, drawn.yMin), new Vector2(drawn.xMax, drawn.yMax)
			};
			for (int side = 0; side < 4; side++)
			{
				if (sizeBars[side] == null)
				{
					sizeBars[side] = Bar(frames, ends[2 * side], ends[2 * side + 1], thick, color, "Picked size side " + side);
				}
				else
				{
					Place(sizeBars[side], ends[2 * side], ends[2 * side + 1], thick, color);
				}
				sizeBars[side].gameObject.SetActive(true);
			}
			if (sizeCorner == null)
			{
				sizeCorner = new GameObject("Size corner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
				sizeCorner.rectTransform.SetParent(handles, false);
				sizeCorner.rectTransform.anchorMin = sizeCorner.rectTransform.anchorMax = sizeCorner.rectTransform.pivot = new Vector2(0.5f, 0.5f);
				sizeCorner.gameObject.AddComponent<AtlasPolaroidSizeHandle>().Board = this;
			}
			sizeCorner.gameObject.SetActive(true);
			sizeCorner.GetComponent<AtlasPolaroidSizeHandle>().Id = polaroid.id;
			float edge = 20f / Mathf.Max(0.0001f, zoom);
			sizeCorner.color = StudioTheme.Current.ColorOf("accent");
			sizeCorner.rectTransform.sizeDelta = new Vector2(edge, edge);
			sizeCorner.rectTransform.anchoredPosition = drawn.max;
			sizeCorner.rectTransform.SetAsLastSibling();
		}

		private void DrawArrows()
		{
			if (arrows == null)
			{
				return;
			}
			Clear(arrows);
			float thick = Line / Mathf.Max(0.0001f, zoom);
			Color color = StudioTheme.Current.ColorOf("accent");
			foreach (AtlasConfig.Polaroid polaroid in Draft.Atlas.polaroids.Where(p => p.unlockedBy != null))
			{
				AtlasConfig.Polaroid from = Draft.Polaroid(polaroid.unlockedBy);
				if (from == null)
				{
					continue;
				}
				Vector2 start = from.position * AtlasLooks.PerUnit;
				Vector2 end = polaroid.position * AtlasLooks.PerUnit;
				Vector2 way = end - start;
				float length = way.magnitude;
				if (length < 1f)
				{
					continue;
				}
				Vector2 along = way / length;
				float edge = Mathf.Min(AtlasLooks.PolaroidSize.x * 0.6f * Mathf.Max(AtlasConfig.ClampScale(from.scale), AtlasConfig.ClampScale(polaroid.scale)), length * 0.3f);
				Vector2 a = start + along * edge;
				Vector2 b = end - along * edge;
				Bar(arrows, a, b, thick * 2f, color, "Unlocks " + polaroid.id);
				float head = Mathf.Min(18f / Mathf.Max(0.0001f, zoom), length * 0.25f);
				foreach (float turn in new[] { 150f, -150f })
				{
					Vector2 wing = (Vector2)(Quaternion.Euler(0f, 0f, turn) * along) * head;
					Bar(arrows, b, b + wing, thick * 2f, color, "Head");
				}
			}
		}

		private RectTransform MakePolaroid(AtlasConfig.Polaroid polaroid)
		{
			RectTransform view = Ui.Node("Polaroid " + polaroid.id, polaroids);
			view.anchorMin = view.anchorMax = view.pivot = new Vector2(0.5f, 0.5f);
			view.sizeDelta = AtlasLooks.PolaroidSize;
			Image hit = view.gameObject.AddComponent<Image>();
			hit.color = new Color(1f, 1f, 1f, 0f);
			AtlasPolaroidDrag drag = view.gameObject.AddComponent<AtlasPolaroidDrag>();
			drag.Board = this;
			drag.Id = polaroid.id;
			Image frame = Ui.Fill(view, "accent", 0.3f, "Picked");
			frame.raycastTarget = false;
			Rect area = AtlasConfig.PictureRect(AtlasConfig.PictureBox, 1f);
			RectTransform framed = frame.rectTransform;
			framed.anchorMin = framed.anchorMax = new Vector2(0.5f, 0.5f);
			framed.pivot = Vector2.zero;
			framed.sizeDelta = area.size * AtlasLooks.PerUnit + new Vector2(24f, 24f);
			framed.anchoredPosition = area.position * AtlasLooks.PerUnit - new Vector2(12f, 12f);
			GameObject look = AtlasLooks.Look(view, polaroid.look, Shown == AtlasShown.Locked);
			if (polaroid.Empty)
			{
				AtlasLooks.HideScene(look);
			}
			else if (look == null)
			{
				Image stand = Ui.Fill(view, "card", 1f, "Look stand-in");
				Ui.Stretch(stand.rectTransform);
				stand.raycastTarget = false;
			}
			(string picture, bool grey) = PictureShown(polaroid);
			RawImage drawn = null;
			if (picture != null)
			{
				drawn = AtlasPictures.Draw(view, look, polaroid.look, AtlasPictures.Of(Draft, picture), grey);
			}
			if (polaroid.Empty && drawn == null)
			{
				AtlasLooks.StandIn(view, Shown == AtlasShown.Locked);
			}
			AtlasParts.Draw(look, Draft, Shown);
			if (Shown == AtlasShown.Locked && (polaroid.Empty || drawn != null))
			{
				AtlasParts.DrawPadlock(view, look, Draft);
			}
			VerticalLayoutGroup label = Ui.Column(view, 0f, Ui.Pad(10, 10, 4, 6), "Label");
			Image shade = label.gameObject.AddComponent<Image>();
			shade.color = new Color(0f, 0f, 0f, 0.7f);
			shade.raycastTarget = false;
			label.childAlignment = TextAnchor.UpperCenter;
			ContentSizeFitter fit = label.gameObject.AddComponent<ContentSizeFitter>();
			fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
			fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			RectTransform place = (RectTransform)label.transform;
			place.anchorMin = place.anchorMax = new Vector2(0.5f, 0f);
			place.pivot = new Vector2(0.5f, 1f);
			place.anchoredPosition = new Vector2(0f, -8f);
			TextMeshProUGUI name = Ui.Text(label.transform, NameOf(polaroid.id), 34f, true, "onBackground", TextAlignmentOptions.Center);
			name.name = "Name";
			name.enableWordWrapping = false;
			name.raycastTarget = false;
			if (polaroid.unlockedBy != null && Draft.Polaroid(polaroid.unlockedBy) == null)
			{
				TextMeshProUGUI after = Ui.Text(label.transform, StudioText.Get("atlas.board.after", ("adventure", NameOf(polaroid.unlockedBy))), 26f, false, "onBackgroundMuted", TextAlignmentOptions.Center);
				after.enableWordWrapping = false;
				after.raycastTarget = false;
			}
			return view;
		}

		/// <summary>The picture a polaroid shows in the state the board shows (its image name), and whether it is greyed: locked, its locked picture, else its picture in grey; won, its won picture, else its picture; unlocked, its picture (its won picture when it has only that). Null when it has none of its own (its look's figure).</summary>
		public (string picture, bool grey) PictureShown(AtlasConfig.Polaroid polaroid)
		{
			string open = Shown == AtlasShown.Won && polaroid.beatenArt != null ? polaroid.beatenArt : polaroid.art ?? polaroid.beatenArt;
			if (Shown == AtlasShown.Locked)
			{
				return polaroid.lockedArt != null ? (polaroid.lockedArt, false) : (open, open != null);
			}
			return (open ?? polaroid.lockedArt, false);
		}

		private string PendingKey(AtlasConfig.Polaroid polaroid)
		{
			return string.Join(",", new[] { polaroid.art, polaroid.lockedArt, polaroid.beatenArt }.Select(n => Draft.PendingArt(n)?.Key ?? "")) + "|" + AtlasParts.Key(Draft);
		}
	}

	/// <summary>A polaroid on the atlas board: a click picks it; dragged, it moves (one step of Undo the whole drag).</summary>
	public sealed class AtlasPolaroidDrag : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public AtlasBoard Board;

		/// <summary>The adventure it starts.</summary>
		public string Id;

		private Vector2 grab;

		private bool dragging;

		/// <summary>Picks it.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (!eventData.dragging)
			{
				Board.Picked?.Invoke(Id);
			}
		}

		/// <summary>Starts moving it (the atlas kept for Undo).</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			AtlasConfig.Polaroid polaroid = Board.Draft.Polaroid(Id);
			if (polaroid == null || eventData.button != PointerEventData.InputButton.Left)
			{
				Board.OnBeginDrag(eventData);
				return;
			}
			dragging = true;
			Board.Moving = true;
			Board.Dragged = "polaroid";
			grab = Board.AtlasPoint(eventData.position, eventData.pressEventCamera) - polaroid.position;
			Board.Draft.BeginDrag();
			Board.Picked?.Invoke(Id);
		}

		/// <summary>Moves it with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			if (!dragging)
			{
				Board.OnDrag(eventData);
				return;
			}
			Board.Draft.MoveLive(Id, Board.AtlasPoint(eventData.position, eventData.pressEventCamera) - grab);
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
			StudioEvents.Raise("atlas.polaroid_moved", ("adventure", Id));
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>A corner of the camera's box on the atlas board, dragged to make the box (one step of Undo the whole drag; the art's box becomes the atlas's own).</summary>
	public sealed class AtlasBoxHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public AtlasBoard Board;

		/// <summary>Which corner: 0 bottom left, 1 bottom right, 2 top left, 3 top right.</summary>
		public int Corner;

		/// <summary>Starts moving the corner (the atlas kept for Undo).</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			Board.Moving = true;
			Board.Dragged = "box";
			Board.Draft.BeginDrag();
		}

		/// <summary>Moves the corner with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Board.MoveCorner(Corner, Board.AtlasPoint(eventData.position, eventData.pressEventCamera));
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.Moving = false;
			StudioEvents.Raise("atlas.box_changed", ("atlas", Board.Draft.Id));
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>The top right corner of the atlas's own art on the atlas board, dragged to size the art (its pixels per unit; one step of Undo the whole drag).</summary>
	public sealed class AtlasArtHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public AtlasBoard Board;

		private Vector2 grab;

		/// <summary>Starts sizing the art (the atlas kept for Undo), where it was grabbed kept (the handle sits just inside the art's corner).</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			Board.Moving = true;
			Board.Dragged = "art";
			Board.Draft.BeginDrag();
			grab = Board.AtlasPoint(eventData.position, eventData.pressEventCamera) - Board.ArtBox().max;
		}

		/// <summary>Sizes the art with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Board.SizeArt(Board.AtlasPoint(eventData.position, eventData.pressEventCamera) - grab);
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.Moving = false;
			StudioEvents.Raise("atlas.art_sized", ("atlas", Board.Draft.Id));
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>The top right corner of a zoom frame on the atlas board, dragged to set how far out (farthest) or how close players zoom (one step of Undo the whole drag).</summary>
	public sealed class AtlasZoomHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public AtlasBoard Board;

		/// <summary>Whether it is the farthest view's frame (else the nearest's).</summary>
		public bool Farthest;

		private Vector2 grab;

		/// <summary>Starts moving the corner (the atlas kept for Undo), where it was grabbed kept (the handle sits just inside the frame's corner).</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			Board.Moving = true;
			Board.Dragged = "zoom";
			Board.Draft.BeginDrag();
			grab = Board.AtlasPoint(eventData.position, eventData.pressEventCamera) - Board.ZoomFrame(Farthest).max;
		}

		/// <summary>Moves the corner with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Board.SizeZoom(Farthest, Board.AtlasPoint(eventData.position, eventData.pressEventCamera) - grab);
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.Moving = false;
			StudioEvents.Raise("atlas.zoom_changed", ("atlas", Board.Draft.Id));
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>The picked polaroid's corner on the atlas board, dragged to size it, its shape kept (one step of Undo the whole drag).</summary>
	public sealed class AtlasPolaroidSizeHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it is on.</summary>
		public AtlasBoard Board;

		/// <summary>The polaroid it sizes (its adventure).</summary>
		public string Id;

		/// <summary>Starts sizing it (the atlas kept for Undo).</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			Board.Moving = true;
			Board.Dragged = "size";
			Board.Draft.BeginDrag();
		}

		/// <summary>Sizes it with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Board.SizePolaroid(Id, Board.AtlasPoint(eventData.position, eventData.pressEventCamera));
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.Moving = false;
			StudioEvents.Raise("atlas.polaroid_sized", ("adventure", Id));
			Board.Dropped?.Invoke();
		}
	}

	/// <summary>What an atlas is drawn on: its own art, the game's table or the plain surface.</summary>
	public enum AtlasGround
	{
		Own,
		Table,
		Plain
	}
}
