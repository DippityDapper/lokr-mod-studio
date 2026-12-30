using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.ExoSkeleton;
using Ironhide.Legends.View.Game.FX;
using Ironhide.Legends.View.Game.Units;
using Lokr.Studio.Art;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The animation details' stage (on the workbench's stage view, WorkbenchStageView): the character's body playing one of its animations by its own name (its animator driven directly, looping, or held on a frame and stepped), the opponent hurt each time the animation fires its hit, a spark where the character's cast point and the opponent's chest are as it lands (where the game's effects and shots start and land); the attach points as markers over the character, dragged into place (Moved says where, as a point of the stage's plane); the frames before and after the one held ghosted behind it (onion skin: copies of the body's renderer on those frames, orange before, teal after). Nothing is driven while a cast plays.</summary>
	public sealed class AnimationDetailsStage : MonoBehaviour
	{
		/// <summary>The colour the frame before is ghosted in.</summary>
		public static readonly Color Before = new Color(1f, 0.6f, 0.1f, 0.45f);

		/// <summary>The colour the frame after is ghosted in.</summary>
		public static readonly Color After = new Color(0.1f, 0.85f, 0.9f, 0.4f);

		/// <summary>How long a spark shows, in seconds.</summary>
		public const float SparkSeconds = 0.45f;

		/// <summary>The workbench's stage view it drives.</summary>
		public WorkbenchStageView View;

		/// <summary>The layer over the stage's picture the markers and sparks are on.</summary>
		public RectTransform Overlay;

		/// <summary>The body's animation shown.</summary>
		public string Sequence;

		/// <summary>Whether it plays (else it holds Frame).</summary>
		public bool Playing { get; private set; }

		/// <summary>The frame shown (while held), or the frame playing.</summary>
		public int Frame { get; private set; }

		/// <summary>How many frames the animation has as the body plays it.</summary>
		public int Frames { get; private set; }

		/// <summary>The frames the timeline counts (a flipbook's own, which the game may play doubled: a one-frame attack plays twice).</summary>
		public int TrackFrames;

		/// <summary>Whether the frames before and after are ghosted.</summary>
		public bool OnionSkin;

		/// <summary>Whether the attach points are shown.</summary>
		public bool ShowPoints = true;

		/// <summary>Whether the markers can be dragged.</summary>
		public bool PointsMovable;

		/// <summary>Called with an attach point dropped and where (a point of the stage's plane), and the reference it is placed against.</summary>
		public Action<string, Vector2, Transform> Moved;

		/// <summary>Called when the animation fires its hit (as it plays, or stepped onto).</summary>
		public Action Hit;

		/// <summary>Called each frame (the page's own work: changes waiting, the frame's number).</summary>
		public Action Tick;

		/// <summary>How many hits it fired since shown (for checks).</summary>
		public int Hits { get; private set; }

		private StageActor driven;

		private ExoSkeletonAnimator animator;

		private readonly Dictionary<string, PointMarker> markers = new Dictionary<string, PointMarker>();

		private readonly List<(RectTransform spark, float born)> sparks = new List<(RectTransform, float)>();

		private (GameObject before, GameObject after) ghosts;

		private int ghostedFrame = -1;

		private string ghostedSequence;

		private static Sprite ring;

		/// <summary>The character's animator, or null.</summary>
		public ExoSkeletonAnimator Animator => animator;

		/// <summary>Whether a frame before or after is ghosted now.</summary>
		public bool Ghosted => ghosts.before != null && (ghosts.before.activeSelf || ghosts.after.activeSelf);

		/// <summary>The markers shown, by point.</summary>
		public IReadOnlyDictionary<string, PointMarker> Markers => markers;

		/// <summary>Plays the animation from a frame, looping.</summary>
		public void Play(int from = 0)
		{
			if (!Ready())
			{
				return;
			}
			int index = animator.FindAnimationIndex(Sequence);
			if (index < 0)
			{
				return;
			}
			Playing = true;
			Frames = animator.data.asset.animations[index].frames.Length;
			float start = Frames > 0 ? Mathf.Clamp01((Mathf.Clamp(from, 0, Frames - 1) + 0.5f) / Frames) : 0f;
			animator.Play(index, true, from <= 0 ? 0f : start);
			HideGhosts();
		}

		/// <summary>Holds a frame (the animation stopped there); fires the hit when that frame has it and hit is asked.</summary>
		public void Hold(int frame, bool hit = false)
		{
			if (!Ready())
			{
				return;
			}
			int index = animator.FindAnimationIndex(Sequence);
			if (index < 0)
			{
				return;
			}
			Playing = false;
			Frames = animator.data.asset.animations[index].frames.Length;
			int shown = Mathf.Clamp(frame, 0, Mathf.Max(0, Frames - 1));
			animator.Stop();
			animator.data.SetAnimFrame(Sequence, shown);
			Frame = Mathf.Clamp(frame, 0, Mathf.Max(0, (TrackFrames > 0 ? TrackFrames : Frames) - 1));
			if (hit && animator.data.asset.animations[index].frames[shown].events.Contains(FlipbookDetails.Action))
			{
				Landed();
			}
			ghostedFrame = -1;
		}

		/// <summary>Whether the character stands with its body ready, taking up a new actor (after the stage drew it again).</summary>
		private bool Ready()
		{
			StageActor actor = View != null ? View.Character : null;
			if (actor == null)
			{
				animator = null;
				driven = null;
				return false;
			}
			if (actor != driven)
			{
				if (animator != null)
				{
					animator.animationEvent -= Passed;
				}
				driven = actor;
				animator = actor.GetComponentInChildren<ExoSkeletonAnimator>(true);
				if (animator != null)
				{
					animator.autoPlay = false;
					animator.animationEvent += Passed;
				}
				DropGhosts();
			}
			return animator != null && animator.data != null && animator.data.asset != null;
		}

		/// <summary>Takes up the character again after the stage drew it again, playing or holding as before.</summary>
		public void Again()
		{
			driven = null;
			if (Playing)
			{
				Play(Frame);
			}
			else
			{
				Hold(Frame);
			}
		}

		private void Passed(string ev)
		{
			if (ev == FlipbookDetails.Action && Playing && View != null && !View.Casting)
			{
				Landed();
			}
		}

		/// <summary>The hit lands: the opponent hurt, sparks at the character's cast point and the opponent's chest.</summary>
		private void Landed()
		{
			Hits++;
			StageActor opponent = View.Opponent;
			opponent?.Play(StageActor.TakeDamage);
			Vector2? cast = PointOf(View.Character, "CastPoint");
			if (cast.HasValue)
			{
				Spark(cast.Value, "accent");
			}
			Vector2? chest = opponent == null ? null : PointOf(opponent, "Chest");
			if (chest.HasValue)
			{
				Spark(chest.Value, "error");
			}
			Hit?.Invoke();
		}

		/// <summary>Where an actor's attach point is now on the stage's plane, or null when its body has none of that name.</summary>
		public static Vector2? PointOf(StageActor actor, string point)
		{
			AttachPointContainer container = actor == null ? null : actor.GetComponent<UnitViewComponent>()?.AttachPointContainer;
			if (container == null || container.ReferenceTransform == null)
			{
				return null;
			}
			List<Vector2> found = new List<Vector2>();
			try
			{
				container.GetAttachPoints(point, found);
			}
			catch (NullReferenceException)
			{
				return null;
			}
			if (found.Count == 0)
			{
				return null;
			}
			return container.ReferenceTransform.TransformPoint(found[0]);
		}

		/// <summary>The transform an actor's attach points are placed against, or null.</summary>
		public static Transform ReferenceOf(StageActor actor)
		{
			return actor == null ? null : actor.GetComponent<UnitViewComponent>()?.AttachPointContainer?.ReferenceTransform;
		}

		/// <summary>The names of the attach points the character's body has on the pose shown.</summary>
		public List<string> PointNames()
		{
			Ready();
			return animator == null || animator.data == null || animator.data.attachPoints == null ? new List<string>() : animator.data.attachPoints.Select(p => p.name).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
		}

		/// <summary>Where a point of the stage's plane is on the overlay (its middle at 0, 0).</summary>
		public Vector2 OnOverlay(Vector2 point)
		{
			Vector2 v = View.Stage.ViewportOf(point);
			Rect rect = View.Picture.rectTransform.rect;
			return new Vector2(rect.xMin + v.x * rect.width, rect.yMin + v.y * rect.height);
		}

		/// <summary>The point of the stage's plane under a screen point, or null off the picture.</summary>
		public Vector2? OnStage(Vector2 screen, Camera camera)
		{
			Vector2? viewport = StudioStage.ViewportPoint(View.Picture.rectTransform, screen, camera);
			return viewport.HasValue ? View.Stage.Pick(viewport.Value).point : (Vector2?)null;
		}

		private void Spark(Vector2 at, string colour)
		{
			if (Overlay == null)
			{
				return;
			}
			Image spark = new GameObject("Spark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			spark.transform.SetParent(Overlay, false);
			spark.sprite = Ring();
			spark.raycastTarget = false;
			spark.color = StudioTheme.Current.ColorOf(colour);
			RectTransform rect = spark.rectTransform;
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = new Vector2(24f, 24f);
			rect.anchoredPosition = OnOverlay(at);
			sparks.Add((rect, Time.time));
		}

		/// <summary>A ring picture made by the program (none of the theme's pictures is a ring).</summary>
		public static Sprite Ring()
		{
			if (ring != null)
			{
				return ring;
			}
			const int size = 64;
			Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Studio ring", hideFlags = HideFlags.DontSave };
			Color32[] pixels = new Color32[size * size];
			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
					float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.78f) / 0.16f) + (d < 0.3f ? Mathf.Clamp01((0.3f - d) / 0.06f) : 0f);
					pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply();
			ring = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
			ring.hideFlags = HideFlags.DontSave;
			return ring;
		}

		private void Update()
		{
			Tick?.Invoke();
			if (View == null || View.Stage == null)
			{
				return;
			}
			bool ready = Ready();
			if (ready && !View.Casting && Playing && animator.IsPlaying)
			{
				int at = Mathf.RoundToInt(animator.GetProgress() * Frames);
				Frame = Mathf.Clamp(at, 0, Mathf.Max(0, (TrackFrames > 0 ? TrackFrames : Frames) - 1));
			}
			else if (ready && !View.Casting && Playing && !animator.IsPlaying)
			{
				Play(0);
			}
			for (int i = sparks.Count - 1; i >= 0; i--)
			{
				float age = (Time.time - sparks[i].born) / SparkSeconds;
				if (age >= 1f || sparks[i].spark == null)
				{
					if (sparks[i].spark != null)
					{
						Destroy(sparks[i].spark.gameObject);
					}
					sparks.RemoveAt(i);
					continue;
				}
				sparks[i].spark.sizeDelta = Vector2.one * Mathf.Lerp(24f, 90f, age);
				Image image = sparks[i].spark.GetComponent<Image>();
				Color c = image.color;
				c.a = 1f - age;
				image.color = c;
			}
			UpdateMarkers(ready);
			UpdateGhosts(ready);
		}

		private void UpdateMarkers(bool ready)
		{
			List<string> names = ready && ShowPoints && !View.Casting ? PointNames() : new List<string>();
			foreach (string gone in markers.Keys.Where(k => !names.Contains(k)).ToList())
			{
				Destroy(markers[gone].gameObject);
				markers.Remove(gone);
			}
			List<(PointMarker marker, Vector2 at)> shown = new List<(PointMarker, Vector2)>();
			foreach (string name in FlipbookDetails.MainPoints.Where(names.Contains).Concat(names.Where(n => !FlipbookDetails.MainPoints.Contains(n))))
			{
				if (!markers.TryGetValue(name, out PointMarker marker) || marker == null)
				{
					marker = PointMarker.Make(Overlay, this, name);
					markers[name] = marker;
				}
				marker.Movable = PointsMovable;
				if (marker.Dragging)
				{
					shown.Add((marker, ((RectTransform)marker.transform).anchoredPosition));
					continue;
				}
				Vector2? at = PointOf(View.Character, name);
				marker.gameObject.SetActive(at.HasValue);
				if (at.HasValue)
				{
					Vector2 there = OnOverlay(at.Value);
					((RectTransform)marker.transform).anchoredPosition = there;
					shown.Add((marker, there));
				}
			}
			Rect? opponent = OnOverlay(View.Opponent);
			Label(shown, OnOverlay(View.Character), opponent.HasValue ? new[] { opponent.Value } : new Rect[0], View.Picture.rectTransform.rect);
		}

		/// <summary>Where an actor's art is drawn on the overlay now, or null without it.</summary>
		private Rect? OnOverlay(StageActor actor)
		{
			if (View == null || View.Stage == null || actor == null)
			{
				return null;
			}
			Bounds drawn = actor.Drawn();
			Vector2 low = OnOverlay(drawn.min);
			Vector2 high = OnOverlay(drawn.max);
			return Rect.MinMaxRect(Mathf.Min(low.x, high.x), Mathf.Min(low.y, high.y), Mathf.Max(low.x, high.x), Mathf.Max(low.y, high.y));
		}

		/// <summary>The room a name keeps from the art when it is put beside it, on the overlay.</summary>
		public const float ArtGap = 6f;

		/// <summary>Puts each marker's name inside the stage (bounds; a name never sits on the stage's edge) where it covers no ring, no name placed before it, no other unit (others) and none of the character's art (right, left, above, then below its ring; else level with its ring just past the art's right or left edge, a line leading to it; else where it covers no ring, name or other unit; right when every place is taken), moved inside the stage when it would stick out.</summary>
		private static void Label(List<(PointMarker marker, Vector2 at)> shown, Rect? art, IEnumerable<Rect> others, Rect bounds)
		{
			List<Rect> taken = shown.Select(s => new Rect(s.at - Vector2.one * 13f, Vector2.one * 26f)).Concat(others).ToList();
			foreach ((PointMarker marker, Vector2 at) in shown)
			{
				Vector2 size = marker.LabelSize;
				List<Rect> places = Enumerable.Range(0, 4).Select(side => PointMarker.LabelRect(at, size, side)).ToList();
				if (art.HasValue)
				{
					places.Add(new Rect(art.Value.xMax + ArtGap, at.y - size.y / 2f, size.x, size.y));
					places.Add(new Rect(art.Value.xMin - ArtGap - size.x, at.y - size.y / 2f, size.x, size.y));
				}
				Rect chosen = places.FirstOrDefault(r => Inside(bounds, r) && !taken.Any(t => t.Overlaps(r)) && (!art.HasValue || !art.Value.Overlaps(r)));
				if (chosen.width <= 0f)
				{
					chosen = places.FirstOrDefault(r => Inside(bounds, r) && !taken.Any(t => t.Overlaps(r)));
				}
				if (chosen.width <= 0f)
				{
					chosen = places.FirstOrDefault(r => !taken.Any(t => t.Overlaps(r)));
				}
				if (chosen.width <= 0f)
				{
					chosen = places[0];
				}
				chosen = Within(bounds, chosen);
				marker.LabelAt(at, chosen);
				taken.Add(chosen);
			}
		}

		/// <summary>The room kept between a point's name and the stage's edge.</summary>
		public const float EdgeGap = 4f;

		/// <summary>Whether a name's place lies inside the stage, clear of its edge.</summary>
		private static bool Inside(Rect bounds, Rect place)
		{
			return bounds.width <= 0f || place.xMin >= bounds.xMin + EdgeGap && place.xMax <= bounds.xMax - EdgeGap && place.yMin >= bounds.yMin + EdgeGap && place.yMax <= bounds.yMax - EdgeGap;
		}

		/// <summary>A name's place moved inside the stage, clear of its edge, as far as it fits.</summary>
		public static Rect Within(Rect bounds, Rect place)
		{
			if (bounds.width <= 0f)
			{
				return place;
			}
			float x = Mathf.Clamp(place.x, bounds.xMin + EdgeGap, Mathf.Max(bounds.xMin + EdgeGap, bounds.xMax - EdgeGap - place.width));
			float y = Mathf.Clamp(place.y, bounds.yMin + EdgeGap, Mathf.Max(bounds.yMin + EdgeGap, bounds.yMax - EdgeGap - place.height));
			return new Rect(x, y, place.width, place.height);
		}

		private void UpdateGhosts(bool ready)
		{
			if (!ready || !OnionSkin || Playing || View.Casting || Frames < 2)
			{
				HideGhosts();
				return;
			}
			if (ghostedFrame == Frame && ghostedSequence == Sequence && ghosts.before != null)
			{
				return;
			}
			ExoSkeletonRenderer body = driven.GetComponentsInChildren<ExoSkeletonRenderer>(true).FirstOrDefault(r => r.exoSkeletonData == animator.data);
			if (body == null)
			{
				return;
			}
			if (ghosts.before == null)
			{
				ghosts = (Ghost(body, Before, "Onion before"), Ghost(body, After, "Onion after"));
			}
			int index = animator.FindAnimationIndex(Sequence);
			int frames = index < 0 ? 0 : animator.data.asset.animations[index].frames.Length;
			Pose(ghosts.before, Frame - 1, frames);
			Pose(ghosts.after, Frame + 1, frames);
			ghostedFrame = Frame;
			ghostedSequence = Sequence;
		}

		/// <summary>Shows a ghost on a frame (none past the animation's ends).</summary>
		private void Pose(GameObject ghost, int frame, int frames)
		{
			bool shown = frame >= 0 && frame < frames;
			ghost.SetActive(shown);
			if (shown)
			{
				ghost.GetComponent<ExoSkeletonData>().SetAnimFrame(Sequence, frame);
			}
		}

		/// <summary>A copy of the body's renderer drawing its own pose of the same rig, in a colour, behind the body.</summary>
		private static GameObject Ghost(ExoSkeletonRenderer body, Color colour, string name)
		{
			GameObject made = new GameObject(name);
			made.SetActive(false);
			made.transform.SetParent(body.transform.parent, false);
			made.transform.localPosition = body.transform.localPosition + new Vector3(0f, 0f, 0.05f);
			made.transform.localRotation = body.transform.localRotation;
			made.transform.localScale = body.transform.localScale;
			made.AddComponent<MeshFilter>();
			MeshRenderer renderer = made.AddComponent<MeshRenderer>();
			MeshRenderer original = body.GetComponent<MeshRenderer>();
			renderer.sharedMaterial = original.sharedMaterial;
			renderer.sortingLayerID = original.sortingLayerID;
			renderer.sortingOrder = original.sortingOrder - 1;
			ExoSkeletonData data = made.AddComponent<ExoSkeletonData>();
			data.partScale = body.exoSkeletonData.partScale;
			data.asset = body.exoSkeletonData.asset;
			ExoSkeletonRenderer drawn = made.AddComponent<ExoSkeletonRenderer>();
			drawn.exoSkeletonData = data;
			drawn.zScale = body.zScale;
			drawn.color = colour;
			made.SetActive(true);
			return made;
		}

		private void HideGhosts()
		{
			ghosts.before?.SetActive(false);
			ghosts.after?.SetActive(false);
			ghostedFrame = -1;
		}

		private void DropGhosts()
		{
			if (ghosts.before != null)
			{
				Destroy(ghosts.before);
			}
			if (ghosts.after != null)
			{
				Destroy(ghosts.after);
			}
			ghosts = (null, null);
			ghostedFrame = -1;
		}

		private void OnDestroy()
		{
			if (animator != null)
			{
				animator.animationEvent -= Passed;
			}
			DropGhosts();
		}
	}

	/// <summary>An attach point's marker over the stage: a ring with its name beside it, dragged to move the point (when its body is the mod's own).</summary>
	public sealed class PointMarker : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The point's name.</summary>
		public string Point;

		/// <summary>Whether it can be dragged.</summary>
		public bool Movable;

		/// <summary>Whether it is being dragged.</summary>
		public bool Dragging { get; private set; }

		private AnimationDetailsStage stage;

		/// <summary>A marker for a point on the overlay.</summary>
		public static PointMarker Make(RectTransform overlay, AnimationDetailsStage stage, string point)
		{
			Image ring = new GameObject("Point " + point, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			ring.transform.SetParent(overlay, false);
			ring.sprite = AnimationDetailsStage.Ring();
			ring.color = StudioTheme.Current.ColorOf(point == "Base" ? "ok" : point == "Head" ? "target" : point == "Chest" ? "error" : point == "CastPoint" ? "accent" : "pulse");
			RectTransform rect = ring.rectTransform;
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = new Vector2(26f, 26f);
			Image back = Ui.Image(rect, "card", new Color(1f, 1f, 1f, 0.85f), "Name");
			back.raycastTarget = false;
			RectTransform backRect = back.rectTransform;
			backRect.anchorMin = backRect.anchorMax = new Vector2(1f, 0.5f);
			backRect.pivot = new Vector2(0f, 0.5f);
			backRect.anchoredPosition = new Vector2(4f, 0f);
			TextMeshProUGUI label = Ui.Text(back.transform, FlipbookWords.Point(point), 14f, true, "text", TextAlignmentOptions.Midline);
			label.enableWordWrapping = false;
			Ui.Stretch(label.rectTransform, 6f, 1f, 6f, 2f);
			backRect.sizeDelta = new Vector2(label.preferredWidth + 12f, 22f);
			PointMarker marker = ring.gameObject.AddComponent<PointMarker>();
			marker.Point = point;
			marker.stage = stage;
			marker.nameTag = backRect;
			return marker;
		}

		private RectTransform nameTag;

		/// <summary>Its name's size on the overlay.</summary>
		public Vector2 LabelSize => nameTag == null ? Vector2.zero : nameTag.sizeDelta;

		/// <summary>Where a name of a size goes beside a ring at a point: right (0), left (1), above (2) or below (3).</summary>
		public static Rect LabelRect(Vector2 at, Vector2 size, int side)
		{
			switch (side)
			{
				case 1: return new Rect(at.x - 17f - size.x, at.y - size.y / 2f, size.x, size.y);
				case 2: return new Rect(at.x - size.x / 2f, at.y + 15f, size.x, size.y);
				case 3: return new Rect(at.x - size.x / 2f, at.y - 15f - size.y, size.x, size.y);
				default: return new Rect(at.x + 17f, at.y - size.y / 2f, size.x, size.y);
			}
		}

		/// <summary>Puts its name in a place on the overlay (LabelRect's, or beside the art), its ring at a point.</summary>
		public void LabelAt(Vector2 ring, Rect place)
		{
			if (nameTag == null)
			{
				return;
			}
			nameTag.anchorMin = nameTag.anchorMax = new Vector2(0.5f, 0.5f);
			nameTag.pivot = new Vector2(0.5f, 0.5f);
			nameTag.anchoredPosition = place.center - ring;
			Vector2 near = new Vector2(Mathf.Clamp(0f, place.xMin - ring.x, place.xMax - ring.x), Mathf.Clamp(0f, place.yMin - ring.y, place.yMax - ring.y));
			float length = near.magnitude - 13f;
			if (leader == null)
			{
				Image line = Ui.Fill(transform, "text", 1f, "Leader");
				line.color = GetComponent<Image>().color;
				line.raycastTarget = false;
				leader = line.rectTransform;
				leader.anchorMin = leader.anchorMax = new Vector2(0.5f, 0.5f);
				leader.pivot = new Vector2(0f, 0.5f);
				leader.SetAsFirstSibling();
			}
			leader.gameObject.SetActive(length > LeaderLeast);
			if (length > LeaderLeast)
			{
				Vector2 way = near.normalized;
				leader.anchoredPosition = way * 13f;
				leader.sizeDelta = new Vector2(length, 2f);
				leader.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
			}
		}

		/// <summary>The shortest gap between a ring and its name that gets a line leading to the name, on the overlay.</summary>
		public const float LeaderLeast = 12f;

		private RectTransform leader;

		/// <summary>Starts moving the point.</summary>
		public void OnBeginDrag(PointerEventData data)
		{
			Dragging = Movable;
			if (Dragging)
			{
				transform.localScale = Vector3.one * 1.25f;
			}
		}

		/// <summary>Follows the pointer.</summary>
		public void OnDrag(PointerEventData data)
		{
			if (!Dragging)
			{
				return;
			}
			RectTransform parent = (RectTransform)transform.parent;
			if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, data.position, data.pressEventCamera, out Vector2 local))
			{
				((RectTransform)transform).anchoredPosition = local;
			}
		}

		/// <summary>Puts the point where it was dropped.</summary>
		public void OnEndDrag(PointerEventData data)
		{
			if (!Dragging)
			{
				return;
			}
			Dragging = false;
			transform.localScale = Vector3.one;
			Vector2? at = stage.OnStage(data.position, data.pressEventCamera);
			if (at.HasValue)
			{
				StudioSound.Play("click");
				stage.Moved?.Invoke(Point, at.Value, AnimationDetailsStage.ReferenceOf(stage.View.Character));
			}
		}
	}
}
