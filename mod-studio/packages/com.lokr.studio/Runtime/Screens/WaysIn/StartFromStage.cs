using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The "Start from" gallery's stage: one StudioStage of the game's content with a unit standing on each card's hex (four columns and two rows far enough apart that each card's part of the picture holds its unit alone), each card showing its own part of the stage's picture (cut round its unit once the unit has been drawn); the units stand and attack one after another, the one pointed at at once. Play mode only.</summary>
	public sealed class StartFromStage : MonoBehaviour
	{
		/// <summary>The stage texture's width, in pixels.</summary>
		public const int Width = 1800;

		/// <summary>The stage texture's height, in pixels.</summary>
		public const int Height = 1200;

		/// <summary>A card picture's usual shape, width over height (wider for a unit drawn wider, as far as its neighbours allow).</summary>
		public const float CardAspect = 1.25f;

		/// <summary>The widest a unit's part of the stage gets, in the stage's units (short of its neighbours, three hexes away).</summary>
		public const float MostWidth = 2.0f;

		/// <summary>How long one unit's turn to attack lasts before the next one's, in seconds.</summary>
		public const float Turn = 1.6f;

		/// <summary>The hexes the units stand on, one per card in the cards' order (left to right, top to bottom).</summary>
		public static readonly BoardHex[] Slots =
		{
			new BoardHex(1, 1), new BoardHex(4, 1), new BoardHex(7, 1), new BoardHex(10, 1),
			new BoardHex(1, 7), new BoardHex(4, 7), new BoardHex(7, 7), new BoardHex(10, 7)
		};

		private readonly List<string> units = new List<string>();

		private readonly Dictionary<string, StageActor> actors = new Dictionary<string, StageActor>(StringComparer.Ordinal);

		private readonly Dictionary<string, Rect> uvs = new Dictionary<string, Rect>(StringComparer.Ordinal);

		private readonly Dictionary<string, Rect> areas = new Dictionary<string, Rect>(StringComparer.Ordinal);

		private readonly Dictionary<string, List<RawImage>> pictures = new Dictionary<string, List<RawImage>>(StringComparer.Ordinal);

		private int framesSinceShown;

		private bool framed;

		private float nextTurn;

		private int turn;

		/// <summary>The stage, or null when it couldn't be made.</summary>
		public StudioStage Stage { get; private set; }

		/// <summary>A card's picture frame (every card's is the same size): each unit's part of the stage is cut to its shape, so a picture fills its card (taller over the unit's head when the card is narrower than CardAspect), never reaching past it (the pictures fit inside their frames).</summary>
		public RectTransform CardFrame { get; set; }

		/// <summary>The shape the units' parts are cut to now, width over height (CardFrame's, CardAspect before it is laid out).</summary>
		public float CutShape { get; private set; } = CardAspect;

		/// <summary>The units standing now, in the cards' order.</summary>
		public IReadOnlyList<string> Units => units;

		/// <summary>A stage for the gallery on an object of the page (null outside Play mode, or when the stage can't be made: the cards then show no picture).</summary>
		public static StartFromStage Make(Transform owner, StudioContent content)
		{
			if (!Application.isPlaying || content == null)
			{
				return null;
			}
			StartFromStage made = owner.gameObject.AddComponent<StartFromStage>();
			try
			{
				made.Stage = StudioStage.Create(content, Width, Height);
			}
			catch (Exception exception)
			{
				Debug.LogError("STUDIO_START_FROM the stage couldn't be made: " + exception);
				Destroy(made);
				return null;
			}
			return made;
		}

		/// <summary>Puts these units on the stage (the ones there before taken off), each on its card's hex facing right; their pictures are cut a few frames later, once they are drawn.</summary>
		public void Show(IReadOnlyList<string> shown)
		{
			if (Stage == null)
			{
				return;
			}
			Stage.Clear();
			actors.Clear();
			units.Clear();
			uvs.Clear();
			areas.Clear();
			pictures.Clear();
			for (int i = 0; i < shown.Count && i < Slots.Length; i++)
			{
				units.Add(shown[i]);
				if (Stage.TryAdd(shown[i], Slots[i], false, out StageActor actor, out string problem))
				{
					actors[shown[i]] = actor;
				}
				else
				{
					Debug.LogWarning("STUDIO_START_FROM " + shown[i] + " can't stand on the stage: " + problem);
				}
			}
			framesSinceShown = 0;
			framed = false;
			Cut();
			nextTurn = Time.time + Turn;
			turn = 0;
		}

		/// <summary>Has a picture show a unit's part of the stage (now and each time it is cut again).</summary>
		public void Picture(string unit, RawImage picture)
		{
			if (Stage == null || picture == null)
			{
				return;
			}
			if (!pictures.TryGetValue(unit, out List<RawImage> list))
			{
				list = new List<RawImage>();
				pictures[unit] = list;
			}
			list.RemoveAll(p => p == null);
			list.Add(picture);
			picture.texture = Stage.Texture;
			picture.color = Color.white;
			picture.uvRect = uvs.TryGetValue(unit, out Rect uv) ? uv : new Rect(0f, 0f, 0f, 0f);
			Shape(picture, unit);
		}

		/// <summary>A unit's part of the stage's shape, width over height (CardAspect before it is cut).</summary>
		public float AspectOf(string unit)
		{
			return unit != null && areas.TryGetValue(unit, out Rect area) && area.height > 0f ? area.width / area.height : CardAspect;
		}

		/// <summary>A still picture of a unit's part of the stage as it is drawn now (for showing it once it has left the stage), or null.</summary>
		public Texture2D Still(string unit, int height)
		{
			if (Stage == null || unit == null || !areas.TryGetValue(unit, out Rect area))
			{
				return null;
			}
			return Stage.Picture(area, Mathf.Max(8, Mathf.RoundToInt(height * area.width / area.height)), height);
		}

		/// <summary>Gives a picture its unit's shape (through its aspect ratio fitter, when it has one).</summary>
		private void Shape(RawImage picture, string unit)
		{
			AspectRatioFitter fitter = picture.GetComponent<AspectRatioFitter>();
			if (fitter != null)
			{
				fitter.aspectRatio = AspectOf(unit);
			}
		}

		/// <summary>A unit's actor, or null.</summary>
		public StageActor ActorOf(string unit)
		{
			return unit != null && actors.TryGetValue(unit, out StageActor actor) ? actor : null;
		}

		/// <summary>Has a unit attack now (its attack, else its first cast; nothing when it has neither).</summary>
		public void Attack(string unit)
		{
			StageActor actor = ActorOf(unit);
			if (actor == null)
			{
				return;
			}
			string animation = new[] { "Attack", "SpellCastA", "SpecialAttackA" }.FirstOrDefault(a => actor.Animation(a) != null && actor.Animation(a).kind != StageAnimationKinds.Missing);
			if (animation != null)
			{
				actor.Play(animation);
			}
		}

		private void Update()
		{
			if (Stage == null || units.Count == 0)
			{
				return;
			}
			framesSinceShown++;
			if (!framed && framesSinceShown >= 3)
			{
				framed = true;
				Cut();
			}
			if (CardFrame != null && CardFrame.rect.height > 1f && CardFrame.rect.width > 1f)
			{
				float shape = CardFrame.rect.width / CardFrame.rect.height;
				if (Mathf.Abs(shape - CutShape) > 0.01f * CutShape)
				{
					CutShape = shape;
					Cut();
				}
			}
			if (Time.time >= nextTurn)
			{
				nextTurn = Time.time + Turn;
				Attack(units[turn % units.Count]);
				turn++;
			}
		}

		/// <summary>Cuts each unit's part of the stage (from its hex up past its head, as tall as it is drawn once drawn, a card's shape round it), frames the stage on all of them and gives each picture its part.</summary>
		private void Cut()
		{
			if (Stage == null)
			{
				return;
			}
			Vector2 hex = new Vector2(Mathf.Abs(RulesBoard.HexSize.x), Mathf.Abs(RulesBoard.HexSize.y));
			areas.Clear();
			for (int i = 0; i < units.Count; i++)
			{
				Vector2 spot = Stage.Center(Slots[i]);
				float bottom = spot.y - hex.y * 0.95f;
				float top = spot.y + hex.y * 3.6f;
				float drawnWidth = 0f;
				if (framed && actors.TryGetValue(units[i], out StageActor actor))
				{
					Bounds drawn = actor.Drawn();
					if (drawn.size.y > 0.05f)
					{
						top = Mathf.Clamp(drawn.max.y + hex.y * 0.35f, spot.y + hex.y * 1.5f, spot.y + hex.y * 5.6f);
						drawnWidth = Mathf.Max(Mathf.Abs(drawn.max.x - spot.x), Mathf.Abs(spot.x - drawn.min.x)) * 2f + hex.x * 0.3f;
					}
				}
				float height = top - bottom;
				float width = Mathf.Min(MostWidth, Mathf.Max(height * CutShape, drawnWidth));
				height = Mathf.Max(height, Mathf.Min(width / Mathf.Max(0.1f, CutShape), spot.y + hex.y * 5.6f - bottom));
				areas[units[i]] = new Rect(spot.x - width / 2f, bottom, width, height);
			}
			if (areas.Count == 0)
			{
				return;
			}
			Rect all = areas.Values.First();
			foreach (Rect area in areas.Values)
			{
				all = Rect.MinMaxRect(Mathf.Min(all.xMin, area.xMin), Mathf.Min(all.yMin, area.yMin), Mathf.Max(all.xMax, area.xMax), Mathf.Max(all.yMax, area.yMax));
			}
			Stage.FrameArea(StudioStage.Fit(all, 0.02f, (float)Width / Height));
			foreach (KeyValuePair<string, Rect> area in areas)
			{
				Vector2 min = Stage.ViewportOf(area.Value.min);
				Vector2 max = Stage.ViewportOf(area.Value.max);
				uvs[area.Key] = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
			}
			foreach (KeyValuePair<string, List<RawImage>> shown in pictures)
			{
				foreach (RawImage picture in shown.Value.Where(p => p != null))
				{
					picture.uvRect = uvs.TryGetValue(shown.Key, out Rect uv) ? uv : picture.uvRect;
					Shape(picture, shown.Key);
				}
			}
		}

		private void OnDestroy()
		{
			if (Stage != null)
			{
				Stage.Close();
				Stage = null;
			}
		}
	}
}
