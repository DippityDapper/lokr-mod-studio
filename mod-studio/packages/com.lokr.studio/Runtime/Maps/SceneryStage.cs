using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Lokr.Studio.Maps
{
	/// <summary>A live stage under a board of our own (PanZoomBoard): a root far from the other stages where the game's own builders put what they make (a map's scenery and roads; a battlefield's pieces), drawn each shown frame by a camera of its own that follows the board's pan and zoom into a picture the size of the board's window, shown on a layer of the board (over its look, under its nodes and handles), its background clear so the look shows through. Its objects play as the game plays them (their own Update: frames, paths, effects) in Play mode; outside it (tests) nothing is drawn unless Render is called.</summary>
	public sealed class SceneryStage : MonoBehaviour
	{
		/// <summary>Where the stage's objects are, far from the stages, the map's look while it is drawn (MapLooks.Away) and the portrait painters.</summary>
		public static readonly Vector3 Away = new Vector3(-20000f, 20000f, 0f);

		/// <summary>The most pixels the stage's picture has along each side (a very large window is drawn a little softer).</summary>
		public const int MostPixels = 2560;

		/// <summary>The board it follows.</summary>
		public PanZoomBoard Board;

		/// <summary>Where the game's builders put what the stage shows: its origin is the board's.</summary>
		public Transform Root;

		/// <summary>The board's canvas units for one of its own.</summary>
		public float PerUnit = 100f;

		private Camera eye;

		private RawImage picture;

		private RenderTexture target;

		private Rect shown;

		/// <summary>The picture the stage is drawn into (null before the first render).</summary>
		public RenderTexture Texture => target;

		/// <summary>The board's area shown now, in its units.</summary>
		public Rect Shown => shown;

		/// <summary>How many times it was drawn.</summary>
		public int Renders { get; private set; }

		/// <summary>Called before each drawing (what shows on the stage readied, as the effects' turn tickers switched off).</summary>
		public System.Action Rendering;

		/// <summary>A stage following a board, its picture shown on a layer of the board's Content (made over the layers before it).</summary>
		public static SceneryStage Make(PanZoomBoard board, RectTransform layer, float perUnit)
		{
			GameObject root = new GameObject("Scenery stage")
			{
				hideFlags = HideFlags.DontSave
			};
			root.transform.position = Away;
			SceneryStage stage = root.AddComponent<SceneryStage>();
			stage.Board = board;
			stage.PerUnit = perUnit;
			GameObject pieces = new GameObject("Stage root");
			pieces.transform.SetParent(root.transform, false);
			stage.Root = pieces.transform;
			GameObject camera = new GameObject("Stage camera");
			camera.transform.SetParent(root.transform, false);
			stage.eye = camera.AddComponent<Camera>();
			stage.eye.enabled = false;
			stage.eye.orthographic = true;
			stage.eye.clearFlags = CameraClearFlags.SolidColor;
			stage.eye.backgroundColor = new Color(0f, 0f, 0f, 0f);
			stage.eye.nearClipPlane = 0.01f;
			stage.eye.farClipPlane = 2000f;
			stage.eye.cullingMask = ~0;
			stage.eye.transparencySortMode = TransparencySortMode.CustomAxis;
			stage.eye.transparencySortAxis = new Vector3(0f, 1f, 0f);
			stage.picture = new GameObject("Stage picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
			stage.picture.raycastTarget = false;
			RectTransform place = stage.picture.rectTransform;
			place.SetParent(layer, false);
			place.anchorMin = place.anchorMax = place.pivot = new Vector2(0.5f, 0.5f);
			stage.picture.enabled = false;
			return stage;
		}

		/// <summary>The board's window as an area of its units (what shows through it now).</summary>
		public Rect WindowArea()
		{
			RectTransform window = (RectTransform)Board.transform;
			Vector3[] corners = new Vector3[4];
			window.GetWorldCorners(corners);
			Vector2 a = (Vector2)Board.Content.InverseTransformPoint(corners[0]) / PerUnit;
			Vector2 b = (Vector2)Board.Content.InverseTransformPoint(corners[2]) / PerUnit;
			return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
		}

		/// <summary>The board's window's size in screen pixels.</summary>
		public Vector2Int WindowPixels()
		{
			RectTransform window = (RectTransform)Board.transform;
			Canvas canvas = window.GetComponentInParent<Canvas>();
			float scale = canvas != null && canvas.rootCanvas != null && canvas.rootCanvas.renderMode != RenderMode.WorldSpace ? canvas.rootCanvas.scaleFactor : 1f;
			Vector2 size = window.rect.size * scale;
			return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(size.x), 16, MostPixels), Mathf.Clamp(Mathf.RoundToInt(size.y), 16, MostPixels));
		}

		/// <summary>Draws the stage now over the board's window as it is panned and zoomed: the picture made (or made again at the window's size), the camera over the same area, the picture shown over it on the board.</summary>
		public void Render()
		{
			if (Board == null || Board.Content == null || eye == null)
			{
				return;
			}
			Vector2Int pixels = WindowPixels();
			if (target == null || target.width != pixels.x || target.height != pixels.y)
			{
				ReleaseTarget();
				target = new RenderTexture(pixels.x, pixels.y, 16, RenderTextureFormat.ARGB32) { name = "Scenery stage" };
				picture.texture = target;
			}
			shown = WindowArea();
			if (shown.width <= 0f || shown.height <= 0f)
			{
				return;
			}
			Rendering?.Invoke();
			eye.targetTexture = target;
			eye.aspect = shown.width / shown.height;
			eye.orthographicSize = shown.height / 2f;
			eye.transform.localPosition = new Vector3(shown.center.x, shown.center.y, -1000f);
			eye.Render();
			eye.targetTexture = null;
			RectTransform place = picture.rectTransform;
			place.sizeDelta = shown.size * PerUnit;
			place.anchoredPosition = shown.center * PerUnit;
			picture.enabled = true;
			Renders++;
		}

		private void LateUpdate()
		{
			if (Application.isPlaying && OnDemandRendering.willCurrentFrameRender && Board != null && Board.isActiveAndEnabled)
			{
				Render();
			}
		}

		private void ReleaseTarget()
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

		/// <summary>Takes the stage away: its objects, its camera and its picture.</summary>
		public void Dispose()
		{
			ReleaseTarget();
			if (picture != null)
			{
				Gone(picture.gameObject);
			}
			Gone(gameObject);
		}

		private void OnDestroy()
		{
			ReleaseTarget();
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
