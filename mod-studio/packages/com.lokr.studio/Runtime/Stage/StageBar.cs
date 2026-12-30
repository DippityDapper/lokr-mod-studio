using System.Collections.Generic;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A health bar over an actor on the stage, as a cast played back shows it: a dark frame with a fill that slides to the health left (green, then yellow, then red as it falls), and the icons of the statuses put on it in a row beside it, following its actor wherever it is drawn (dragged, slid); drawn in front of every unit and tile, under the floating numbers. The fight box's bars look as the game's over a unit (MakeForFight, NewHealthBarOverUnit): a point of health a pip in its side's colour, its armor's points in a row of their own over them, its statuses' icons in a row over both, so nothing over its head covers another.</summary>
	public sealed class StageBar : MonoBehaviour
	{
		/// <summary>The bar's width, in units of the drawing's plane.</summary>
		public const float Width = 0.42f;

		/// <summary>The bar's height, in units of the drawing's plane.</summary>
		public const float Height = 0.055f;

		/// <summary>A status icon's size, in units of the drawing's plane.</summary>
		public const float IconSize = 0.15f;

		/// <summary>How fast the fill slides, in bars a second.</summary>
		public const float Speed = 1.5f;

		/// <summary>The most points drawn as pips in the fight box's bars (more are one fill).</summary>
		public const int MostPips = 16;

		/// <summary>The fight box's armor row's height, in units of the drawing's plane.</summary>
		public const float ArmorHeight = 0.04f;

		/// <summary>The gap between the fight box's rows (and between pips), in units of the drawing's plane.</summary>
		public const float Gap = 0.012f;

		/// <summary>The fight box's health colour for the player's side (the game's ally green).</summary>
		public static readonly Color AllyColor = new Color(0.36f, 0.82f, 0.36f);

		/// <summary>The fight box's health colour for enemies (the game's enemy red).</summary>
		public static readonly Color EnemyColor = new Color(0.9f, 0.3f, 0.26f);

		/// <summary>The fight box's armor colour (the game's armor grey-blue).</summary>
		public static readonly Color ArmorColor = new Color(0.62f, 0.74f, 0.9f);

		private static readonly Color Lost = new Color(0.22f, 0.08f, 0.08f, 1f);

		private readonly List<SpriteRenderer> healthPips = new List<SpriteRenderer>();

		private readonly List<SpriteRenderer> armorPips = new List<SpriteRenderer>();

		private bool fight;

		private Color side = AllyColor;

		private int healthPoints;

		private int armorPoints;

		private float armorShown;

		private SpriteRenderer armorFill;

		/// <summary>The armor it shows, from 0 to 1 (the fight box's bars).</summary>
		public float ArmorFraction => armorShown;

		/// <summary>Whether it looks as the game's bar over a unit (MakeForFight).</summary>
		public bool GameLook => fight;

		private static Sprite white;

		private readonly List<SpriteRenderer> icons = new List<SpriteRenderer>();

		private SpriteRenderer fill;

		private float shown = 1f;

		private float wanted = 1f;

		private StageActor owner;

		private int settling;

		private int placedOn = -1;

		private float opacity = 1f;

		private readonly Dictionary<SpriteRenderer, float> baseAlpha = new Dictionary<SpriteRenderer, float>();

		/// <summary>How opaque it is drawn: as its actor (StageActor.Opacity), so the bar of a unit drawn see-through over another fades with it.</summary>
		public float Opacity => opacity;

		/// <summary>Where it was put last over its actor, across the drawing's plane from where the actor is drawn (x and y; z 0: a bar following a walking actor keeps it, at its own Depth).</summary>
		public Vector3 Lift { get; private set; }

		/// <summary>How far from the camera's plane it is drawn, whatever its actor's (the game's views move their units' depth with where they stand, NewLayerManager: some 120 units a unit of height, so a bar following that went behind the camera after a walk to a lower row): in front of every unit and tile.</summary>
		public const float Depth = 0.45f;

		/// <summary>Where it goes over its actor drawn at a point: Lift across the plane, at Depth.</summary>
		public Vector3 Over(Vector3 actorAt)
		{
			return new Vector3(actorAt.x + Lift.x, actorAt.y + Lift.y, Depth);
		}

		/// <summary>The health it shows, from 0 to 1 (where its fill is sliding to).</summary>
		public float Fraction => wanted;

		/// <summary>How many status icons it shows.</summary>
		public int Statuses => icons.Count;

		/// <summary>Whether it is drawn: not until its stage's picture shows its actor (StageActor.InPicture: a unit made again on a switch draws a moment after its bar would), so no bar shows over an empty hex.</summary>
		public bool Shown => shownNow;

		private bool shownNow = true;

		/// <summary>The highest point it draws on the drawing's plane (its frame's top, or a status icon's), so what floats over its actor can start clear of it.</summary>
		public float Top
		{
			get
			{
				if (fight)
				{
					return transform.position.y + IconsAt + (icons.Count > 0 ? IconSize : 0f);
				}
				float frame = Height + 0.012f;
				float icon = icons.Count > 0 ? Height / 2f + IconSize / 2f : 0f;
				return transform.position.y + Mathf.Max(frame, icon);
			}
		}

		/// <summary>The most a bar drawn over its actor reaches over its bottom (StageBar.Make's: its frame, or a status icon's beside it), whether it shows statuses yet or not.</summary>
		public static float MostOverBottom => Mathf.Max(Height + 0.012f, Height / 2f + IconSize / 2f);

		/// <summary>The highest point a bar over an actor (StageBar.Make's, placed as Place places it) draws or would draw with statuses beside it, on the drawing's plane, whether the actor has one now or not: what is laid over its head (a name) starts there, so it stays put as a cast's bar and its statuses come and go.</summary>
		public static float RoomOver(StageActor actor)
		{
			return actor.BarBottom() + MostOverBottom;
		}

		/// <summary>What it draws on the drawing's plane: its frame and its statuses' icons.</summary>
		public Rect Area
		{
			get
			{
				Vector3 at = transform.position;
				float right = fight ? Width + Gap : icons.Count > 0 ? Mathf.Max(Width + 0.012f, Width + 0.03f + icons.Count * (IconSize + 0.02f) - 0.02f) : Width + 0.012f;
				float bottom = fight ? -Gap : Mathf.Min(-0.012f, icons.Count > 0 ? Height / 2f - IconSize / 2f : 0f);
				float left = fight ? -Gap : -0.012f;
				return Rect.MinMaxRect(at.x + left, at.y + bottom, at.x + Mathf.Max(right, fight ? icons.Count * (IconSize + 0.02f) : 0f), Top);
			}
		}

		/// <summary>The fight box's bars: how high over the bar's bottom its rows end (the health row, the armor row over it when it has armor), where its icons' row starts.</summary>
		private float RowsTop => Height + (armorPoints > 0 ? Gap + ArmorHeight : 0f) + Gap;

		private float IconsAt => RowsTop + 0.02f;

		/// <summary>Makes a bar over an actor as the game draws its own over a unit: a pip for each point of health (most, rounded) in its side's colour (allies green, enemies red), lost ones dark, a row of armor pips over it when it has armor (armorMost), its statuses' icons in a row over both; placed and drawn as Make's.</summary>
		public static StageBar MakeForFight(Transform parent, StageActor actor, bool ally, float most, float armorMost)
		{
			GameObject made = new GameObject("Stage bar " + actor.Unit);
			made.transform.SetParent(parent, false);
			StageBar bar = made.AddComponent<StageBar>();
			bar.owner = actor;
			bar.fight = true;
			bar.side = ally ? AllyColor : EnemyColor;
			bar.healthPoints = Mathf.Max(1, Mathf.RoundToInt(most));
			bar.armorPoints = Mathf.Max(0, Mathf.RoundToInt(armorMost));
			bar.settling = actor.MadeOnFrame >= Time.frameCount - 1 ? 2 : 0;
			bar.Place();
			float rows = Height + (bar.armorPoints > 0 ? Gap + ArmorHeight : 0f);
			Piece(made.transform, "Frame", new Color(0.08f, 0.07f, 0.07f, 0.9f), new Vector2(-Gap, -Gap), new Vector2(Width + Gap * 2f, rows + Gap * 2f), short.MaxValue - 3, true);
			bar.Row(bar.healthPips, bar.healthPoints, 0f, Height, out bar.fill);
			if (bar.armorPoints > 0)
			{
				bar.Row(bar.armorPips, bar.armorPoints, Height + Gap, ArmorHeight, out bar.armorFill);
			}
			bar.armorShown = 1f;
			bar.Show(actor.InPicture);
			bar.Apply();
			return bar;
		}

		/// <summary>One of the fight box's rows from a height over the bar's bottom: a pip for each point (MostPips at most), else one fill over a dark back.</summary>
		private void Row(List<SpriteRenderer> pips, int points, float y, float height, out SpriteRenderer single)
		{
			single = null;
			if (points > MostPips)
			{
				Piece(transform, "Lost", Lost, new Vector2(0f, y), new Vector2(Width, height), short.MaxValue - 2, true);
				single = Piece(transform, "Fill", side, new Vector2(0f, y), new Vector2(Width, height), short.MaxValue - 1, true);
				return;
			}
			float each = (Width - Gap * (points - 1)) / points;
			for (int i = 0; i < points; i++)
			{
				pips.Add(Piece(transform, "Pip " + i, side, new Vector2(i * (each + Gap), y), new Vector2(each, height), short.MaxValue - 1, true));
			}
		}

		/// <summary>Shows an armor from 0 to 1 (the fight box's bars), at once.</summary>
		public void SetArmor(float fraction)
		{
			armorShown = Mathf.Clamp01(fraction);
			if (fight)
			{
				Apply();
			}
		}

		/// <summary>Makes a bar over an actor (above its figure as it stands; for an actor made this frame or the last, placed again over the next two, once its first picture is drawn, and again whenever its standing figure is learned anew; drawn only once its stage's picture shows its actor), under a parent.</summary>
		public static StageBar Make(Transform parent, StageActor actor)
		{
			GameObject made = new GameObject("Stage bar " + actor.Unit);
			made.transform.SetParent(parent, false);
			StageBar bar = made.AddComponent<StageBar>();
			bar.owner = actor;
			bar.settling = actor.MadeOnFrame >= Time.frameCount - 1 ? 2 : 0;
			bar.Place();
			Piece(made.transform, "Frame", new Color(0.08f, 0.07f, 0.07f, 0.9f), new Vector2(-0.012f, 0f), new Vector2(Width + 0.024f, Height + 0.024f), short.MaxValue - 3);
			Piece(made.transform, "Hurt", new Color(0.35f, 0.08f, 0.08f, 1f), Vector2.zero, new Vector2(Width, Height), short.MaxValue - 2);
			bar.fill = Piece(made.transform, "Fill", ColorAt(1f), Vector2.zero, new Vector2(Width, Height), short.MaxValue - 1);
			bar.Show(actor.InPicture);
			return bar;
		}

		/// <summary>Draws it or not (every piece and icon), only when that changes.</summary>
		private void Show(bool shown)
		{
			if (shown == shownNow)
			{
				return;
			}
			shownNow = shown;
			foreach (SpriteRenderer piece in GetComponentsInChildren<SpriteRenderer>(true))
			{
				piece.enabled = shown;
			}
		}

		/// <summary>Shows a health from 0 to 1, sliding there (at once when instant).</summary>
		public void Set(float fraction, bool instant = false)
		{
			wanted = Mathf.Clamp01(fraction);
			if (instant)
			{
				shown = wanted;
				Apply();
			}
		}

		/// <summary>Adds a status's icon beside the bar (a square of a colour when the status has no picture); the fight box's bars put it in the row over them.</summary>
		public void AddStatus(Sprite icon, Color fallback)
		{
			Vector2 at = fight ? new Vector2(icons.Count * (IconSize + 0.02f), IconsAt) : new Vector2(Width + 0.03f + icons.Count * (IconSize + 0.02f), -IconSize / 2f + Height / 2f);
			SpriteRenderer made = icon != null ? Picture(transform, icon, at) : Piece(transform, "Status", fallback, at, new Vector2(IconSize, IconSize), short.MaxValue - 1);
			made.enabled = shownNow;
			icons.Add(made);
			if (opacity < 1f)
			{
				Fade();
			}
		}

		/// <summary>Puts it over its actor again (the fight box's bars where the game hangs its own: StageActor.GameBarBottom): where the game puts its own, else above its figure (StageActor.BarBottom: as it stands, so a pose, an attack's wide frame or an effect drawn on it doesn't lift the bar), across where it is drawn.</summary>
		public void Place()
		{
			if (owner == null)
			{
				return;
			}
			float bottom = fight ? owner.GameBarBottom() : owner.BarBottom();
			placedOn = owner.StandingSeen;
			transform.position = new Vector3(owner.transform.position.x - Width / 2f, bottom, Depth);
			Lift = new Vector3(-Width / 2f, bottom - owner.transform.position.y, 0f);
		}

		private void LateUpdate()
		{
			if (!shownNow && owner != null && owner.InPicture)
			{
				Show(true);
			}
			if (settling > 0)
			{
				settling--;
				Place();
			}
			else if (owner != null && owner.StandingSeen != placedOn)
			{
				Place();
			}
			else if (owner != null && transform.position != Over(owner.transform.position))
			{
				transform.position = Over(owner.transform.position);
			}
			if (owner != null && !Mathf.Approximately(owner.Opacity, opacity))
			{
				opacity = owner.Opacity;
				Fade();
			}
		}

		/// <summary>Draws every piece at its own opacity times the actor's.</summary>
		private void Fade()
		{
			foreach (SpriteRenderer piece in GetComponentsInChildren<SpriteRenderer>(true))
			{
				if (fight && (piece == fill || piece == armorFill || healthPips.Contains(piece) || armorPips.Contains(piece)))
				{
					continue;
				}
				if (!baseAlpha.TryGetValue(piece, out float alpha))
				{
					alpha = piece == fill ? 1f : piece.color.a;
					baseAlpha[piece] = alpha;
				}
				Color color = piece.color;
				color.a = alpha * opacity;
				piece.color = color;
			}
			if (fight)
			{
				Apply();
			}
		}

		private void Update()
		{
			if (Mathf.Approximately(shown, wanted))
			{
				return;
			}
			shown = Mathf.MoveTowards(shown, wanted, Speed * Time.deltaTime);
			Apply();
		}

		private void Apply()
		{
			if (fight)
			{
				Points(healthPips, fill, healthPoints, shown, side, Height);
				Points(armorPips, armorFill, armorPoints, armorShown, ArmorColor, ArmorHeight);
				return;
			}
			if (fill == null)
			{
				return;
			}
			fill.transform.localScale = new Vector3(Width * shown, Height, 1f);
			Color color = ColorAt(shown);
			color.a *= opacity;
			fill.color = color;
		}

		/// <summary>Colours a row of the fight box's bars to a fraction of its points (a point still had in its colour, a lost one dark), or slides its one fill.</summary>
		private void Points(List<SpriteRenderer> pips, SpriteRenderer single, int points, float fraction, Color color, float height)
		{
			if (single != null)
			{
				single.transform.localScale = new Vector3(Width * fraction, height, 1f);
				Color tint = color;
				tint.a *= opacity;
				single.color = tint;
				return;
			}
			int had = Mathf.Clamp(Mathf.RoundToInt(fraction * points), 0, points);
			if (fraction > 0.001f && had == 0)
			{
				had = 1;
			}
			for (int i = 0; i < pips.Count; i++)
			{
				Color tint = i < had ? color : Lost;
				tint.a *= opacity;
				pips[i].color = tint;
			}
		}

		/// <summary>The fill's colour at a health: green over half, yellow over a quarter, red below.</summary>
		public static Color ColorAt(float fraction)
		{
			return fraction > 0.5f ? new Color(0.32f, 0.8f, 0.34f) : fraction > 0.25f ? new Color(0.95f, 0.8f, 0.25f) : new Color(0.92f, 0.28f, 0.22f);
		}

		private static SpriteRenderer Piece(Transform parent, string name, Color color, Vector2 at, Vector2 size, int order, bool fromBottom = false)
		{
			GameObject made = new GameObject(name);
			made.transform.SetParent(parent, false);
			made.transform.localPosition = new Vector3(at.x, fromBottom ? at.y : at.y - (size.y - Height) / 2f, -0.001f * (order - short.MaxValue + 4));
			made.transform.localScale = new Vector3(size.x, size.y, 1f);
			SpriteRenderer renderer = made.AddComponent<SpriteRenderer>();
			renderer.sprite = White();
			renderer.color = color;
			renderer.sortingOrder = order;
			return renderer;
		}

		private static SpriteRenderer Picture(Transform parent, Sprite icon, Vector2 at)
		{
			GameObject made = new GameObject("Status " + icon.name);
			made.transform.SetParent(parent, false);
			float scale = IconSize / Mathf.Max(0.0001f, Mathf.Max(icon.bounds.size.x, icon.bounds.size.y));
			made.transform.localScale = new Vector3(scale, scale, 1f);
			made.transform.localPosition = new Vector3(at.x + IconSize / 2f - icon.bounds.center.x * scale, at.y + IconSize / 2f - icon.bounds.center.y * scale, -0.004f);
			SpriteRenderer renderer = made.AddComponent<SpriteRenderer>();
			renderer.sprite = icon;
			renderer.sortingOrder = short.MaxValue - 1;
			return renderer;
		}

		/// <summary>A sprite one unit square, all white, its pivot at its bottom left.</summary>
		private static Sprite White()
		{
			if (white == null)
			{
				Texture2D texture = Texture2D.whiteTexture;
				white = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0f, 0f), texture.width);
				white.name = "Stage bar white";
			}
			return white;
		}
	}
}
