using Ironhide.Legends.View.Game.Order;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A ring round a unit's feet on the stage (the program's own picture, drawn in code): the unit picked to move (thick, pulsing gently), a fainter one under a unit the pointer is over, or a thin one in its side's colour (faint); it follows its unit, over the tiles. A side ring is drawn under the units (just in front of the tiles' layered depth, behind every unit's: at a fixed depth near 0 it was drawn over every unit, a mod's flipbook body among them); the picked unit's and the pointer's stay over them (that depth), so the unit held shows even behind a wide figure.</summary>
	public sealed class StageRing : MonoBehaviour
	{
		/// <summary>The ring's width over a hex's.</summary>
		public const float Across = 0.78f;

		private static Sprite ring;

		private static Sprite thin;

		private bool faint;

		private SpriteRenderer drawn;

		private StageActor over;

		private bool pulsing;

		/// <summary>The unit it is round.</summary>
		public StageActor Over => over;

		/// <summary>Whether it is the picked unit's ring (pulsing), not the pointer's.</summary>
		public bool Picked => pulsing;

		/// <summary>Its colour.</summary>
		public Color Color => drawn != null ? drawn.color : Color.clear;

		/// <summary>Makes a ring under a parent, in the tiles' sorting layer and order (in front of them by its depth), hidden until put round a unit.</summary>
		public static StageRing Make(Transform parent, int sortingLayer, int sortingOrder, bool faint = false)
		{
			GameObject made = new GameObject(faint ? "Side ring" : "Stage ring");
			made.transform.SetParent(parent, false);
			StageRing stageRing = made.AddComponent<StageRing>();
			stageRing.faint = faint;
			stageRing.drawn = made.AddComponent<SpriteRenderer>();
			stageRing.drawn.sprite = faint ? Thin() : Sprite();
			stageRing.drawn.sortingLayerID = sortingLayer;
			stageRing.drawn.sortingOrder = sortingOrder;
			made.SetActive(false);
			return stageRing;
		}

		/// <summary>Puts it round a unit in a colour, pulsing when it marks the picked unit; none: hides it.</summary>
		public void Show(StageActor actor, Color color, bool picked)
		{
			over = actor;
			pulsing = picked;
			gameObject.SetActive(actor != null);
			if (actor == null)
			{
				return;
			}
			drawn.color = color;
			Place();
		}

		private void Place()
		{
			float width = RulesBoard.Pitch.x * (faint ? Across * 0.92f : Across);
			float scale = width / (drawn.sprite.rect.width / drawn.sprite.pixelsPerUnit);
			float pulse = pulsing ? 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 5f) : 1f;
			transform.localScale = new Vector3(scale * pulse, scale * pulse, 1f);
			Vector3 spot = over.transform.position;
			Vector2 at = new Vector2(spot.x, spot.y - RulesBoard.HexHeight * 0.06f);
			transform.position = new Vector3(at.x, at.y, faint ? Ground(at) - 0.5f : 0.9f);
		}

		/// <summary>The depth of the board's tiles at a point of the drawing's plane (the game's layered depth: its tiles' layer lies behind every unit's), which a ring is drawn just in front of, so every unit, its own and those in front of it, is drawn over it.</summary>
		public static float Ground(Vector2 point)
		{
			return NewLayerManager.GetLayeredPosition(Layer.LayerName.GRID, new Vector3(point.x, point.y, 0f), 0f).z;
		}

		private void LateUpdate()
		{
			if (over == null)
			{
				gameObject.SetActive(false);
				return;
			}
			Place();
		}

		/// <summary>The ring's picture: a flat ellipse's thick outline, soft at its edges, white (tinted by its renderer).</summary>
		public static Sprite Sprite()
		{
			if (ring == null)
			{
				ring = Ellipse("Stage ring", 0.84f, 0.15f);
			}
			return ring;
		}

		/// <summary>A side ring's picture: a thinner outline of the same ellipse.</summary>
		public static Sprite Thin()
		{
			if (thin == null)
			{
				thin = Ellipse("Side ring", 0.88f, 0.07f);
			}
			return thin;
		}

		private static Sprite Ellipse(string name, float radius, float band)
		{
			const int width = 128;
			const int height = 72;
			Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
			Color32[] pixels = new Color32[width * height];
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					float dx = (x + 0.5f - width / 2f) / (width / 2f);
					float dy = (y + 0.5f - height / 2f) / (height / 2f);
					float distance = Mathf.Sqrt(dx * dx + dy * dy);
					float inside = 1f - Mathf.Clamp01(Mathf.Abs(distance - radius) / band);
					float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inside * 1.6f));
					pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply();
			Sprite made = UnityEngine.Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
			made.name = name;
			return made;
		}
	}

	/// <summary>A rock taking a hex of the stage (the program's own picture, drawn in code: a grey stone with a shadow), where the rules block the hex too: no one stands, walks or is pushed onto it, and it stops shots and lines.</summary>
	public sealed class StageRock : MonoBehaviour
	{
		private static Sprite stone;

		/// <summary>The hex it takes.</summary>
		public BoardHex Hex { get; private set; }

		/// <summary>Makes a rock on a hex of a stage, under a parent, drawn in the tiles' sorting layer and order, at the depth a unit standing there would have (the game's layered depth), so it is drawn over the tiles and the units behind it and under the units in front of it.</summary>
		public static StageRock Make(Transform parent, BoardHex hex, Vector2 spot, int sortingLayer, int sortingOrder)
		{
			GameObject made = new GameObject("Stage rock " + hex);
			made.transform.SetParent(parent, false);
			StageRock rock = made.AddComponent<StageRock>();
			SpriteRenderer drawn = made.AddComponent<SpriteRenderer>();
			drawn.sprite = Sprite();
			drawn.sortingLayerID = sortingLayer;
			drawn.sortingOrder = sortingOrder;
			float width = RulesBoard.Pitch.x * 1.05f;
			float scale = width / (drawn.sprite.rect.width / drawn.sprite.pixelsPerUnit);
			made.transform.localScale = new Vector3(scale, scale, 1f);
			rock.Place(hex, spot);
			return rock;
		}

		/// <summary>Puts it on a hex (its centre given), or at a point while it is dragged.</summary>
		public void Place(BoardHex hex, Vector2 spot)
		{
			Hex = hex;
			DrawAt(spot);
		}

		/// <summary>Draws it at a point of the drawing's plane (while dragged), its hex kept.</summary>
		public void DrawAt(Vector2 point)
		{
			transform.position = new Vector3(point.x, point.y - RulesBoard.HexHeight * 0.12f, NewLayerManager.GetLayeredPosition(Layer.LayerName.Entities, new Vector3(point.x, point.y, 0f), 0f).z);
		}

		/// <summary>What it draws.</summary>
		public Bounds Drawn()
		{
			SpriteRenderer drawn = GetComponent<SpriteRenderer>();
			return drawn != null ? drawn.bounds : new Bounds(transform.position, Vector3.one * 0.3f);
		}

		/// <summary>The rock's picture: a rounded grey stone lit from the upper left, with a darker rim and a soft shadow under it.</summary>
		public static Sprite Sprite()
		{
			if (stone != null)
			{
				return stone;
			}
			const int width = 112;
			const int height = 96;
			Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Stage rock", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
			Color32[] pixels = new Color32[width * height];
			Color light = new Color(0.62f, 0.60f, 0.58f);
			Color dark = new Color(0.22f, 0.22f, 0.24f);
			Color rim = new Color(0.08f, 0.08f, 0.09f);
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					float u = (x + 0.5f) / width * 2f - 1f;
					float v = (y + 0.5f) / height * 2f - 1f;
					float shadow = Mathf.Sqrt(u * u / 0.95f + (v + 0.62f) * (v + 0.62f) / 0.06f);
					Color color = new Color(0f, 0f, 0f, shadow < 1f ? 0.6f * (1f - shadow) : 0f);
					float angle = Mathf.Atan2(v + 0.1f, u);
					float edge = 0.8f + 0.07f * Mathf.Sin(angle * 3f + 0.6f) + 0.05f * Mathf.Sin(angle * 5f + 1.7f);
					float su = u / 0.86f;
					float sv = (v + 0.1f) / 0.74f;
					float radius = Mathf.Sqrt(su * su + sv * sv) / edge;
					if (radius < 1f)
					{
						float lit = Mathf.Clamp01(0.55f - su * 0.35f + sv * 0.45f + (1f - radius) * 0.25f);
						Color body = Color.Lerp(dark, light, lit);
						float crack = Mathf.Abs(su * 0.7f + sv * 0.4f - 0.15f + 0.05f * Mathf.Sin(sv * 9f));
						if (crack < 0.025f && radius < 0.8f)
						{
							body = Color.Lerp(body, rim, 0.6f);
						}
						if (radius > 0.9f)
						{
							body = Color.Lerp(body, rim, (radius - 0.9f) / 0.1f);
						}
						color = new Color(body.r, body.g, body.b, Mathf.Clamp01((1f - radius) * 40f));
					}
					pixels[y * width + x] = color;
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply();
			stone = UnityEngine.Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.3f), 100f);
			stone.name = "Stage rock";
			return stone;
		}
	}
}
