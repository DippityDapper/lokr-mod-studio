using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Lokr.Studio.Drafts
{
	/// <summary>A small live stage for what the game's own builders make of a draft (a marker built by ModMarkers.Build): a root far from the other stages, drawn each shown frame by a camera of its own into a picture shown in a box of the screen, framed on what it holds (its sprites' bounds, a little room around, at least Least map units high) with the node's place marked at its origin (a soft dot under it). Its objects play as the game plays them (their own Update) in Play mode; outside it (tests) it draws only when Render is called.</summary>
	public sealed class PreviewStage : MonoBehaviour
	{
		/// <summary>Where the stage's objects are, away from the other stages and the map's look.</summary>
		public static readonly Vector3 Away = new Vector3(20000f, 20000f, 0f);

		/// <summary>The least height it shows, in map units.</summary>
		public const float Least = 1.2f;

		/// <summary>Where the game's builders put what the stage shows: the node stands at its origin.</summary>
		public Transform Root;

		private Camera eye;

		private RawImage picture;

		private RenderTexture target;

		private SpriteRenderer dot;

		/// <summary>The picture the stage is drawn into (null before the first render).</summary>
		public RenderTexture Texture => target;

		/// <summary>The area it showed last, in map units from the node.</summary>
		public Rect Shown { get; private set; }

		/// <summary>How many times it was drawn.</summary>
		public int Renders { get; private set; }

		/// <summary>A stage drawn into a box of the screen (its picture stretched over it, its shape kept).</summary>
		public static PreviewStage Make(RectTransform box, string name)
		{
			GameObject root = new GameObject(name)
			{
				hideFlags = HideFlags.DontSave
			};
			root.transform.position = Away;
			PreviewStage stage = root.AddComponent<PreviewStage>();
			GameObject held = new GameObject("Stage root");
			held.transform.SetParent(root.transform, false);
			stage.Root = held.transform;
			GameObject node = new GameObject("Node");
			node.transform.SetParent(root.transform, false);
			SpriteRenderer dot = node.AddComponent<SpriteRenderer>();
			dot.sprite = NodeDot();
			dot.sortingOrder = -1000;
			stage.dot = dot;
			GameObject camera = new GameObject("Stage camera");
			camera.transform.SetParent(root.transform, false);
			stage.eye = camera.AddComponent<Camera>();
			stage.eye.enabled = false;
			stage.eye.orthographic = true;
			stage.eye.clearFlags = CameraClearFlags.SolidColor;
			stage.eye.backgroundColor = new Color(0f, 0f, 0f, 0f);
			stage.eye.nearClipPlane = 0.01f;
			stage.eye.farClipPlane = 2000f;
			stage.eye.transparencySortMode = TransparencySortMode.CustomAxis;
			stage.eye.transparencySortAxis = new Vector3(0f, 1f, 0f);
			stage.picture = new GameObject("Stage picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
			stage.picture.raycastTarget = false;
			RectTransform place = stage.picture.rectTransform;
			place.SetParent(box, false);
			place.anchorMin = Vector2.zero;
			place.anchorMax = Vector2.one;
			place.offsetMin = place.offsetMax = Vector2.zero;
			stage.picture.enabled = false;
			return stage;
		}

		/// <summary>The area the stage frames: its sprites' bounds from the node (the node itself always in it), with room around, at least Least high, shaped as its box.</summary>
		public Rect Framing()
		{
			RectTransform box = picture != null ? (RectTransform)picture.transform.parent : null;
			float aspect = box != null && box.rect.height > 0f ? box.rect.width / box.rect.height : 1f;
			Bounds bounds = new Bounds(Root.position, Vector3.zero);
			foreach (SpriteRenderer drawn in Root.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.sprite != null))
			{
				Bounds own = drawn.sprite.bounds;
				Vector3 min = drawn.transform.TransformPoint(own.min);
				Vector3 max = drawn.transform.TransformPoint(own.max);
				bounds.Encapsulate(min);
				bounds.Encapsulate(max);
			}
			Vector2 centre = (Vector2)(bounds.center - Root.position);
			float height = Mathf.Max(Least, bounds.size.y * 1.25f, bounds.size.x * 1.25f / Mathf.Max(0.1f, aspect));
			return new Rect(centre.x - height * aspect / 2f, centre.y - height / 2f, height * aspect, height);
		}

		/// <summary>Draws the stage now into its box's picture (made again at the box's size in pixels).</summary>
		public void Render()
		{
			if (eye == null || picture == null)
			{
				return;
			}
			RectTransform box = (RectTransform)picture.transform.parent;
			Canvas canvas = box.GetComponentInParent<Canvas>();
			float scale = canvas != null && canvas.rootCanvas != null && canvas.rootCanvas.renderMode != RenderMode.WorldSpace ? canvas.rootCanvas.scaleFactor : 1f;
			int width = Mathf.Clamp(Mathf.RoundToInt(box.rect.width * scale), 16, 2048);
			int height = Mathf.Clamp(Mathf.RoundToInt(box.rect.height * scale), 16, 2048);
			if (target == null || target.width != width || target.height != height)
			{
				Release();
				target = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32) { name = "Preview stage" };
				picture.texture = target;
			}
			Rect shown = Framing();
			Shown = shown;
			eye.targetTexture = target;
			eye.aspect = shown.width / Mathf.Max(0.01f, shown.height);
			eye.orthographicSize = shown.height / 2f;
			eye.transform.localPosition = new Vector3(shown.center.x, shown.center.y, -1000f);
			eye.Render();
			eye.targetTexture = null;
			picture.enabled = true;
			Renders++;
		}

		/// <summary>Takes away what the stage holds (before the builders put something new there).</summary>
		public void Clear()
		{
			for (int i = Root.childCount - 1; i >= 0; i--)
			{
				Gone(Root.GetChild(i).gameObject);
			}
		}

		/// <summary>Takes the stage away: its objects, its camera and its picture.</summary>
		public void Dispose()
		{
			Release();
			if (dot != null && dot.sprite != null)
			{
				Gone(dot.sprite.texture);
				Gone(dot.sprite);
			}
			if (picture != null)
			{
				Gone(picture.gameObject);
			}
			Gone(gameObject);
		}

		private static Sprite NodeDot()
		{
			const int wide = 32;
			const int high = 14;
			Texture2D texture = new Texture2D(wide, high, TextureFormat.RGBA32, false) { name = "Node dot", hideFlags = HideFlags.DontSave };
			for (int y = 0; y < high; y++)
			{
				for (int x = 0; x < wide; x++)
				{
					float dx = (x + 0.5f - wide / 2f) / (wide / 2f);
					float dy = (y + 0.5f - high / 2f) / (high / 2f);
					texture.SetPixel(x, y, dx * dx + dy * dy <= 1f ? new Color(0f, 0f, 0f, 0.35f) : new Color(0f, 0f, 0f, 0f));
				}
			}
			texture.Apply();
			Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, wide, high), new Vector2(0.5f, 0.5f), 64f);
			sprite.hideFlags = HideFlags.DontSave;
			return sprite;
		}

		private void LateUpdate()
		{
			if (Application.isPlaying && OnDemandRendering.willCurrentFrameRender && picture != null && picture.isActiveAndEnabled)
			{
				Render();
			}
			else if (picture == null)
			{
				Dispose();
			}
		}

		private void OnDestroy()
		{
			Release();
		}

		private void Release()
		{
			if (target == null)
			{
				return;
			}
			if (eye != null)
			{
				eye.targetTexture = null;
			}
			target.Release();
			Gone(target);
			target = null;
		}

		private static void Gone(Object thing)
		{
			if (thing == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				Destroy(thing);
			}
			else
			{
				DestroyImmediate(thing);
			}
		}
	}
}
