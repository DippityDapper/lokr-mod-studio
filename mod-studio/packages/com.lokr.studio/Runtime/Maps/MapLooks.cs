using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ironhide.ExoSkeleton;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Game.Order;
using Ironhide.Legends.View.Map;
using Ironhide.Legends.View.Utils;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lokr.Studio.Maps
{
	/// <summary>A map's look for the map screen, made at run time from the game's bundles (never copied into Mod Studio or a mod): the base map built by the game's own builder (ModMaps.Build, the mod's own art in place of the base's when it has one), its nodes, roads and sounds taken off and every behaviour of the map scene left out but its art's (sprites, the ExoSkeleton figures posed as the game first poses them, particles), drawn once by a camera of its own into a picture over the art's box, then let go, so only the picture stays; a plain map ("plain": true) is the game's own plain surface over its box; while PlainPictures is on, none of the game's art is drawn (the mod's own art or the plain surface alone, else a plain board). The map's own scenery and roads aren't in the picture: the board draws them live (MapScenery).</summary>
	public static class MapLooks
	{
		/// <summary>The layer the look is drawn on, which only its camera sees.</summary>
		public const int Layer = 29;

		/// <summary>The most pixels the picture has along its longer side.</summary>
		public const int MostPixels = 2048;

		/// <summary>How long particles are run before the picture is taken, in seconds, so smoke and sparkles show as they do once the map has been open a while.</summary>
		public const float ParticleSeconds = 2f;

		/// <summary>Where the look is built while it is drawn, far from the stages and the portrait painters.</summary>
		public static readonly Vector3 Away = new Vector3(20000f, -20000f, 0f);

		/// <summary>A map's look: the picture, the box it covers in the map's units, the box the game's camera keeps inside, and what it cost or why it couldn't be made.</summary>
		public sealed class Look
		{
			/// <summary>The picture (null when nothing could be drawn).</summary>
			public Texture2D Picture;

			/// <summary>The box the picture covers, in the map's units.</summary>
			public Rect Area;

			/// <summary>The box the base's camera keeps inside (or its own art's), in the map's units, or null.</summary>
			public Rect? CameraBox;

			/// <summary>Whether the picture is a plain board of our own (PlainPictures, or the game's art couldn't be drawn).</summary>
			public bool Plain;

			/// <summary>Why the game's look couldn't be drawn, or null.</summary>
			public string Problem;

			/// <summary>How long building and drawing it took, in milliseconds.</summary>
			public double Ms;

			/// <summary>The renderers drawn (sprites, figures, particles).</summary>
			public int Renderers;

			/// <summary>Lets the picture go.</summary>
			public void Dispose()
			{
				if (Picture != null)
				{
					Gone(Picture);
				}
				Picture = null;
			}
		}

		/// <summary>The look of a map on a base (a shipped map; null: the game's default), with its own art in place of the base's when given (at a pixels per unit, 0: the base art's width; the base's scenery dropped unless kept), or the game's plain surface over the box (bounds, else the base art's) when plain, drawn at most MostPixels along its longer side (kept readable when asked, for tests); a look that couldn't be drawn from the game is a plain board over the base's camera box (or a square round the origin), its Problem saying why.</summary>
		public static Look Make(string baseName, Texture2D art, float pixelsPerUnit, bool keepDecorations, bool readable = false, bool plain = false, Rect? bounds = null)
		{
			Stopwatch watch = Stopwatch.StartNew();
			Look look = new Look();
			GameObject built = null;
			try
			{
				GameBundles.Ensure();
				built = ModMaps.Build(Spec(baseName, !plain && art != null, pixelsPerUnit, keepDecorations, plain, bounds), "Map look", _ => SpriteOf(art));
				MapContentData data = built.GetComponent<MapContentData>();
				look.CameraBox = ModMaps.CameraArea(data);
				TakeOffMapParts(built);
				foreach (LayerBehaviour layered in built.GetComponentsInChildren<LayerBehaviour>(true))
				{
					layered.ForceUpdate();
				}
				Pose(built);
				Strip(built);
				List<Renderer> drawn = built.GetComponentsInChildren<Renderer>(true).ToList();
				if (PlainPictures.On && !plain)
				{
					foreach (Renderer renderer in drawn.Where(r => !IsOwnArt(r, art)))
					{
						renderer.enabled = false;
					}
					drawn = drawn.Where(r => r.enabled).ToList();
				}
				look.Area = AreaOf(built.transform, drawn.OfType<SpriteRenderer>(), look.CameraBox);
				if (drawn.Count == 0)
				{
					look.Plain = true;
					look.Picture = PlainBoard(look.Area, readable);
				}
				else
				{
					look.Picture = Draw(built, look.Area, readable, out look.Renderers);
				}
			}
			catch (Exception exception) when (exception is FormatException || exception is InvalidOperationException || exception is ArgumentException || exception is NullReferenceException || exception is MissingReferenceException)
			{
				look.Problem = exception.Message;
				look.Plain = true;
				look.Area = look.CameraBox ?? new Rect(-10f, -6f, 20f, 12f);
				look.Picture = PlainBoard(look.Area, readable);
			}
			finally
			{
				if (built != null)
				{
					UnityEngine.Object.DestroyImmediate(built);
				}
			}
			look.Ms = watch.Elapsed.TotalMilliseconds;
			return look;
		}

		/// <summary>The map.json the look is built from: the base, its own art named "art" when it has one, or "plain" with its box, and one node (ModMaps.Build needs one), which is taken off again.</summary>
		private static JSONObject Spec(string baseName, bool ownArt, float pixelsPerUnit, bool keepDecorations, bool plain, Rect? bounds)
		{
			JSONObject spec = new JSONObject();
			spec["base"] = string.IsNullOrEmpty(baseName) ? ModMaps.DefaultBase : baseName;
			if (plain)
			{
				spec["plain"] = true;
				if (bounds.HasValue)
				{
					JSONArray box = new JSONArray();
					box.Add(bounds.Value.xMin);
					box.Add(bounds.Value.yMin);
					box.Add(bounds.Value.xMax);
					box.Add(bounds.Value.yMax);
					spec["bounds"] = box;
				}
			}
			if (ownArt)
			{
				spec["background"] = "art";
				if (pixelsPerUnit > 0f)
				{
					spec["pixelsPerUnit"] = pixelsPerUnit;
				}
				spec["keepDecorations"] = keepDecorations;
			}
			JSONArray nodes = new JSONArray();
			nodes.Add(JSONNode.Parse("{ \"id\": \"look\", \"position\": [0, 0] }"));
			spec["nodes"] = nodes;
			return spec;
		}

		/// <summary>Takes off the map's nodes and roads: the map screen draws its own over the look (its sounds go with the other behaviours).</summary>
		private static void TakeOffMapParts(GameObject built)
		{
			List<GameObject> parts = built.GetComponentsInChildren<MapNodeConnectionComponent>(true).Select(c => c.gameObject).Concat(built.GetComponentsInChildren<MapNodeDataComponent>(true).Select(n => n.gameObject)).Distinct().ToList();
			foreach (GameObject part in parts)
			{
				if (part != null && part != built)
				{
					UnityEngine.Object.DestroyImmediate(part);
				}
			}
		}

		/// <summary>Poses the map's figures as the game first poses them: each figure set to its frame (ExoSkeletonAutoSetAnimationFrame), else playing its first animation from its start (ExoAutoPlayAnimator, ExoSkeletonAnimator's own), so its parts are placed before it is drawn.</summary>
		private static void Pose(GameObject built)
		{
			HashSet<ExoSkeletonData> posed = new HashSet<ExoSkeletonData>();
			foreach (ExoSkeletonAutoSetAnimationFrame frame in built.GetComponentsInChildren<ExoSkeletonAutoSetAnimationFrame>(true))
			{
				if (frame.exoSkeletonData != null && frame.exoSkeletonData.asset != null && Quietly(() => frame.exoSkeletonData.SetAnimFrame(frame.animationId, frame.frame)))
				{
					posed.Add(frame.exoSkeletonData);
				}
			}
			foreach (ExoAutoPlayAnimator auto in built.GetComponentsInChildren<ExoAutoPlayAnimator>(true))
			{
				ExoSkeletonAnimator animator = auto.exoAnimator;
				string first = auto.animationDefs?.FirstOrDefault()?.animations?.FirstOrDefault();
				if (animator != null && animator.data != null && animator.data.asset != null && !posed.Contains(animator.data) && first != null && Quietly(() => animator.Play(first, true, 0f)))
				{
					posed.Add(animator.data);
				}
			}
			foreach (ExoSkeletonAnimator animator in built.GetComponentsInChildren<ExoSkeletonAnimator>(true))
			{
				if (animator.data != null && animator.data.asset != null && animator.data.asset.animations != null && !posed.Contains(animator.data) && animator.animationToUse >= 0 && animator.animationToUse < animator.data.asset.animations.Length && Quietly(() => animator.Play(animator.animationToUse, true, 0f)))
				{
					posed.Add(animator.data);
				}
			}
		}

		/// <summary>Leaves only what draws the art (twice over, as one part can need another): transforms, sprites, meshes and their sorting, the figures' data and renderers, particles; every other behaviour of the map scene goes before anything is switched on, so none of it runs.</summary>
		private static void Strip(GameObject built)
		{
			for (int pass = 0; pass < 2; pass++)
			{
				foreach (Transform part in built.GetComponentsInChildren<Transform>(true).ToList())
				{
					Component[] parts = part.GetComponents<Component>();
					for (int i = parts.Length - 1; i >= 0; i--)
					{
						if (parts[i] != null && !Kept(parts[i]))
						{
							UnityEngine.Object.DestroyImmediate(parts[i]);
						}
					}
				}
			}
			foreach (Transform part in built.GetComponentsInChildren<Transform>(true))
			{
				part.gameObject.layer = Layer;
			}
		}

		private static bool Kept(Component part)
		{
			return part is Transform || part is SpriteRenderer || part is MeshFilter || part is MeshRenderer || part is SortingGroup || part is ExoSkeletonData || part is ExoSkeletonRenderer || part is ParticleSystem || part is ParticleSystemRenderer;
		}

		/// <summary>Whether a renderer draws the mod's own art (the base's art sprite, its picture swapped for the mod's).</summary>
		private static bool IsOwnArt(Renderer renderer, Texture2D art)
		{
			return art != null && renderer is SpriteRenderer sprite && sprite.sprite != null && sprite.sprite.texture == art;
		}

		/// <summary>The box the picture covers, in the map's units: the sprites' boxes and the camera's box together, or a square round the origin when there are none.</summary>
		private static Rect AreaOf(Transform root, IEnumerable<SpriteRenderer> sprites, Rect? cameraBox)
		{
			Rect? area = cameraBox;
			foreach (SpriteRenderer sprite in sprites)
			{
				if (sprite.sprite == null)
				{
					continue;
				}
				Bounds bounds = sprite.bounds;
				Vector3 a = root.InverseTransformPoint(bounds.min);
				Vector3 b = root.InverseTransformPoint(bounds.max);
				Rect box = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
				area = area == null ? box : Rect.MinMaxRect(Mathf.Min(area.Value.xMin, box.xMin), Mathf.Min(area.Value.yMin, box.yMin), Mathf.Max(area.Value.xMax, box.xMax), Mathf.Max(area.Value.yMax, box.yMax));
			}
			return area != null && area.Value.width > 0f && area.Value.height > 0f ? area.Value : new Rect(-10f, -6f, 20f, 12f);
		}

		/// <summary>Draws the look once and takes it away again in the same moment: moved far away under a hidden root, switched on, its figures' meshes made and particles run, drawn by an orthographic camera that sees only its layer into a picture over the area (mipmapped, kept on the graphics card only unless asked).</summary>
		private static Texture2D Draw(GameObject built, Rect area, bool readable, out int renderers)
		{
			GameObject root = new GameObject("Map look")
			{
				hideFlags = HideFlags.HideAndDontSave
			};
			root.SetActive(false);
			root.transform.position = Away;
			built.transform.SetParent(root.transform, false);
			built.transform.localPosition = Vector3.zero;
			built.SetActive(true);
			root.SetActive(true);
			foreach (ExoSkeletonRenderer figure in built.GetComponentsInChildren<ExoSkeletonRenderer>(true))
			{
				Quietly(figure.LateUpdate);
			}
			foreach (ParticleSystem particles in built.GetComponentsInChildren<ParticleSystem>(true).Where(p => p.transform.parent == null || p.transform.parent.GetComponentInParent<ParticleSystem>() == null))
			{
				particles.Simulate(ParticleSeconds, true, true);
			}
			renderers = built.GetComponentsInChildren<Renderer>(false).Count(r => r.enabled);
			float aspect = area.width / area.height;
			int width = aspect >= 1f ? MostPixels : Mathf.Max(16, Mathf.RoundToInt(MostPixels * aspect));
			int height = aspect >= 1f ? Mathf.Max(16, Mathf.RoundToInt(MostPixels / aspect)) : MostPixels;
			RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
			GameObject eye = new GameObject("Map look camera");
			eye.transform.SetParent(root.transform, false);
			Camera camera = eye.AddComponent<Camera>();
			camera.enabled = false;
			camera.orthographic = true;
			camera.clearFlags = CameraClearFlags.SolidColor;
			camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
			camera.cullingMask = 1 << Layer;
			camera.nearClipPlane = 0.01f;
			camera.farClipPlane = 40000f;
			camera.targetTexture = target;
			camera.aspect = aspect;
			camera.orthographicSize = area.height / 2f;
			eye.transform.localPosition = new Vector3(area.center.x, area.center.y, -20000f);
			RenderTexture previous = RenderTexture.active;
			Texture2D picture = new Texture2D(width, height, TextureFormat.RGBA32, true)
			{
				name = "Map look",
				filterMode = FilterMode.Trilinear,
				wrapMode = TextureWrapMode.Clamp
			};
			try
			{
				camera.Render();
				RenderTexture.active = target;
				picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
				picture.Apply(true, !readable);
			}
			finally
			{
				RenderTexture.active = previous;
				camera.targetTexture = null;
				RenderTexture.ReleaseTemporary(target);
				UnityEngine.Object.DestroyImmediate(root);
			}
			return picture;
		}

		/// <summary>A plain board of our own over an area: a light field with a faint line each unit, for pictures without the game's art.</summary>
		public static Texture2D PlainBoard(Rect area, bool readable = false)
		{
			float aspect = area.width / Mathf.Max(0.01f, area.height);
			int width = aspect >= 1f ? 512 : Mathf.Max(16, Mathf.RoundToInt(512 * aspect));
			int height = aspect >= 1f ? Mathf.Max(16, Mathf.RoundToInt(512 / aspect)) : 512;
			Color field = Color.Lerp(StudioTheme.Current.ColorOf("stage"), new Color(0.86f, 0.80f, 0.66f, 1f), 0.7f);
			Color line = Color.Lerp(field, Color.black, 0.12f);
			Color32[] pixels = new Color32[width * height];
			float perUnitX = width / Mathf.Max(0.01f, area.width);
			float perUnitY = height / Mathf.Max(0.01f, area.height);
			for (int y = 0; y < height; y++)
			{
				float unitY = area.yMin + (y + 0.5f) / perUnitY;
				bool rowLine = Mathf.Abs(unitY - Mathf.Round(unitY)) * perUnitY < 0.5f;
				for (int x = 0; x < width; x++)
				{
					float unitX = area.xMin + (x + 0.5f) / perUnitX;
					bool columnLine = Mathf.Abs(unitX - Mathf.Round(unitX)) * perUnitX < 0.5f;
					pixels[y * width + x] = rowLine || columnLine ? line : field;
				}
			}
			Texture2D board = new Texture2D(width, height, TextureFormat.RGBA32, true)
			{
				name = "Plain map board",
				filterMode = FilterMode.Trilinear,
				wrapMode = TextureWrapMode.Clamp
			};
			board.SetPixels32(pixels);
			board.Apply(true, !readable);
			return board;
		}

		/// <summary>A sprite of a whole texture, as the game makes one of a map's own art, or null.</summary>
		public static Sprite SpriteOf(Texture2D texture)
		{
			return texture == null ? null : Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
		}

		private static bool Quietly(Action act)
		{
			try
			{
				act();
				return true;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				UnityEngine.Debug.LogWarning("STUDIO_MAP a part of the map's look couldn't be posed: " + exception.Message);
				return false;
			}
		}

		private static void Gone(UnityEngine.Object thing)
		{
			if (Application.isPlaying)
			{
				UnityEngine.Object.Destroy(thing);
			}
			else
			{
				UnityEngine.Object.DestroyImmediate(thing);
			}
		}
	}
}
