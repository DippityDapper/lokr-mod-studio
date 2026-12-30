using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.ExoSkeleton;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.View.Game.Units;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Lokr.Studio
{
	/// <summary>Draws a hero's body for its portraits with the game's own unit view (as the stage makes one: its Model's view, the mod's rig or flipbook swapped in), held in a scene of its own far from the stage and from every other painter's body (Apart), its animators off so nothing moves it: a pose is set frame by frame on its rig (ExoSkeletonData) and drawn by a camera that sees only the rig's layer, twice (on black and on white) so its edges keep their true clearness, at twice the size and shrunk. The part a place shows starts at the place's frame round the rig's origin, raised to the head when the body stands on its origin (a flipbook's stand-in Portrait, or a pose picked from its animations).</summary>
	public sealed class HeroPortraitPainter : IPortraitPainter
	{
		/// <summary>The layer the rig is drawn on, which only the painter's camera sees.</summary>
		public const int Layer = 30;

		/// <summary>The share of a standing body's height a small portrait raised to its head shows (head and chest of most bodies, a big-headed one's whole head), whatever the body's size.</summary>
		public const double HeadShare = 0.6;

		/// <summary>Where the painter's scene keeps the body, far from the stage's board.</summary>
		public static readonly Vector3 Away = new Vector3(-20000f, 20000f, 0f);

		/// <summary>How far apart painters keep their bodies, so one painter's camera never draws another's body still there (saving draws while the hero section's painter lives; a painter let go goes at the frame's end).</summary>
		public const float Apart = 100f;

		private static int made;

		private readonly Dictionary<(string, int), PortraitArea?> bounds = new Dictionary<(string, int), PortraitArea?>();

		private readonly Dictionary<string, int> animations = new Dictionary<string, int>(StringComparer.Ordinal);

		private Scene scene;

		private GameObject root;

		private Camera camera;

		private ExoSkeletonData data;

		private ExoSkeletonRenderer[] renderers = new ExoSkeletonRenderer[0];

		private Transform rig;

		private HeroPortraitPainter()
		{
		}

		/// <summary>Whether it can draw the body.</summary>
		public bool CanDraw => data != null && data.asset != null && rig != null && animations.Count > 0;

		/// <summary>The body's animations, each with its frame count.</summary>
		public IReadOnlyDictionary<string, int> Animations => animations;

		/// <summary>Why it can't draw, as a code (no_unit, no_model, no_rig), or null.</summary>
		public string Problem { get; private set; }

		/// <summary>A painter of a unit of the content (a hero's preview unit, with its unsaved body; a game body drawn as its stand-in while PlainPictures is on); one that can't draw says why in Problem. Needs the game's bundles (loaded when they aren't) and Play (a player).</summary>
		public static HeroPortraitPainter Of(StudioContent content, string unitId)
		{
			HeroPortraitPainter painter = new HeroPortraitPainter();
			if (content == null)
			{
				painter.Problem = "no_unit";
				return painter;
			}
			GameBundles.Ensure();
			painter.scene = SceneManager.CreateScene("Hero portraits " + Guid.NewGuid().ToString("N"));
			painter.root = new GameObject("Hero portraits");
			SceneManager.MoveGameObjectToScene(painter.root, painter.scene);
			painter.root.transform.position = Away + new Vector3(0f, Apart * (made++ % 1000), 0f);
			using (content.Use())
			{
				if (!UnityDefinitionsParser.instance.Definitions.TryGetValue(unitId ?? "", out UnitDefinition definition))
				{
					painter.Problem = "no_unit";
					return painter;
				}
				definition = PlainPictures.Drawn(definition);
				GameObject prefab = string.IsNullOrEmpty(definition.kind) ? null : UnitViewManager.FindPrefab(definition.kind);
				if (prefab == null)
				{
					painter.Problem = "no_model";
					return painter;
				}
				GameObject view = Object.Instantiate(prefab, painter.root.transform, false);
				view.name = "Portrait body " + unitId;
				foreach (MonoBehaviour behaviour in view.GetComponentsInChildren<MonoBehaviour>(true).Where(b => !(b is ExoSkeletonData) && !(b is ExoSkeletonRenderer)))
				{
					behaviour.enabled = false;
				}
				UnitViewManager.UseModRig(view, definition.metaExo);
				painter.renderers = view.GetComponentsInChildren<ExoSkeletonRenderer>(true);
			}
			ExoSkeletonRenderer main = painter.renderers.FirstOrDefault(r => r.exoSkeletonData != null && r.exoSkeletonData.asset != null);
			if (main == null)
			{
				painter.Problem = "no_rig";
				return painter;
			}
			painter.data = main.exoSkeletonData;
			painter.rig = main.transform;
			foreach (ExoSkeletonRenderer renderer in painter.renderers)
			{
				renderer.gameObject.layer = Layer;
			}
			foreach (Ironhide.ExoSkeleton.Animation animation in painter.data.asset.animations ?? new Ironhide.ExoSkeleton.Animation[0])
			{
				if (animation != null && !string.IsNullOrEmpty(animation.name) && animation.frames != null && animation.frames.Length > 0 && !painter.animations.ContainsKey(animation.name))
				{
					painter.animations[animation.name] = animation.frames.Length;
				}
			}
			GameObject eye = new GameObject("Portrait camera");
			eye.transform.SetParent(painter.root.transform, false);
			painter.camera = eye.AddComponent<Camera>();
			painter.camera.enabled = false;
			painter.camera.orthographic = true;
			painter.camera.clearFlags = CameraClearFlags.SolidColor;
			painter.camera.cullingMask = 1 << Layer;
			painter.camera.nearClipPlane = 0.01f;
			painter.camera.farClipPlane = 20000f;
			return painter;
		}

		/// <summary>The animation and frame a place is drawn from: the look's pose when the body has it (the map figure always stands), else the game's pick.</summary>
		public (string animation, int frame) PoseOf(PortraitPlace place, CharacterPortraitLook look)
		{
			if (place != PortraitPlace.MapFigure && look != null && !string.IsNullOrEmpty(look.Pose) && animations.TryGetValue(look.Pose, out int frames))
			{
				return (look.Pose, Math.Max(0, Math.Min(frames - 1, look.Frame)));
			}
			return (GamePose(place) ?? animations.Keys.FirstOrDefault(), 0);
		}

		/// <summary>Leaves animations out of those it draws from (the program's own fight portrait poses, drawn from the body: drawing them again from themselves would draw what the last save placed, placed again).</summary>
		public void Leave(IEnumerable<string> names)
		{
			foreach (string name in names ?? Enumerable.Empty<string>())
			{
				animations.Remove(name);
			}
		}

		/// <summary>The first of the place's poses the body has, or null.</summary>
		public string GamePose(PortraitPlace place)
		{
			return CharacterPortraits.Poses(place).FirstOrDefault(animations.ContainsKey);
		}

		/// <summary>The part of the body a place shows before it is moved or zoomed: its frame round the origin, or, when the body in that pose stands on the origin and rises above the frame, a frame of its shape the place's share of the body tall (CharacterPortraits.HeadShare; half the frame at the least) from its head down; the map figure: the whole body on its feet.</summary>
		public PortraitArea Start(PortraitPlace place, CharacterPortraitLook look)
		{
			(string animation, int frame) = PoseOf(place, look);
			PortraitArea? found = animation == null ? null : Bounds(animation, frame);
			if (place == PortraitPlace.MapFigure)
			{
				PortraitArea body = found ?? CharacterPortraits.HeroBar;
				return new PortraitArea { X = body.X - body.Width * 0.03, Y = body.Y, Width = body.Width * 1.06, Height = body.Height * 1.03 };
			}
			PortraitArea frameArea = CharacterPortraits.Frame(place);
			if (found == null)
			{
				return frameArea;
			}
			PortraitArea shown = found.Value;
			if (shown.Y > frameArea.Y && shown.Top > frameArea.Top)
			{
				double height = Math.Max(frameArea.Height * 0.5, shown.Height * CharacterPortraits.HeadShare(place));
				double width = height * frameArea.Width / frameArea.Height;
				double top = shown.Top + (FilledToTheTop(animation, frame, shown) ? 0 : height * 0.06);
				return PortraitArea.Around(shown.CenterX, top - height / 2, width, height);
			}
			return frameArea;
		}

		private readonly Dictionary<(string, int), bool> filledTops = new Dictionary<(string, int), bool>();

		/// <summary>Whether the body in a pose fills its top edge (a photo, a picture with its own background), so a portrait raised to its head starts at that edge rather than leaving a strip of the place's colour over it.</summary>
		private bool FilledToTheTop(string animation, int frame, PortraitArea body)
		{
			if (filledTops.TryGetValue((animation, frame), out bool known))
			{
				return known;
			}
			ArtImage strip = Draw(animation, frame, new PortraitArea { X = body.X, Y = body.Top - body.Height * 0.02, Width = body.Width, Height = body.Height * 0.02 }, 64, 4);
			int filled = 0, all = 0;
			for (int at = 3; strip != null && at < strip.Rgba.Length; at += 4)
			{
				all++;
				filled += strip.Rgba[at] > 200 ? 1 : 0;
			}
			bool full = all > 0 && filled >= all * 0.9;
			filledTops[(animation, frame)] = full;
			return full;
		}

		/// <summary>An area of the body in a pose drawn into a picture of this size, clear around it (drawn on black and on white at twice the size, its clearness taken from the difference, then shrunk); null when it can't draw.</summary>
		public ArtImage Draw(string animation, int frame, PortraitArea area, int width, int height)
		{
			if (!CanDraw || animation == null || !animations.ContainsKey(animation) || width <= 0 || height <= 0 || area.Width <= 0 || area.Height <= 0)
			{
				return null;
			}
			try
			{
				return Drawn(animation, frame, area, width, height);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_HERO the body couldn't be drawn in " + animation + ": " + exception.Message);
				return null;
			}
		}

		private ArtImage Drawn(string animation, int frame, PortraitArea area, int width, int height)
		{
			Pose(animation, frame);
			Vector3 low = rig.TransformPoint(new Vector3((float)area.X, (float)area.Y, 0f));
			Vector3 high = rig.TransformPoint(new Vector3((float)area.Right, (float)area.Top, 0f));
			float worldHeight = Mathf.Abs(high.y - low.y);
			int big = Math.Max(width, height) > 1200 ? 1 : 2;
			int w = width * big, h = height * big;
			camera.transform.position = new Vector3((low.x + high.x) / 2f, (low.y + high.y) / 2f, rig.position.z - 5000f);
			camera.transform.rotation = Quaternion.identity;
			camera.orthographicSize = worldHeight / 2f;
			camera.aspect = w / (float)h;
			byte[] black = Render(w, h, Color.black);
			byte[] white = Render(w, h, Color.white);
			ArtImage drawn = new ArtImage(w, h);
			for (int row = 0; row < h; row++)
			{
				int from = (h - 1 - row) * w * 4;
				int to = row * w * 4;
				for (int column = 0; column < w; column++)
				{
					int b = from + column * 4, o = to + column * 4;
					double alpha = 1.0 - ((white[b] - black[b]) + (white[b + 1] - black[b + 1]) + (white[b + 2] - black[b + 2])) / (3.0 * 255.0);
					if (alpha <= 1.0 / 255.0)
					{
						continue;
					}
					alpha = Math.Min(1.0, alpha);
					drawn.Rgba[o] = (byte)Math.Min(255, Math.Round(black[b] / alpha));
					drawn.Rgba[o + 1] = (byte)Math.Min(255, Math.Round(black[b + 1] / alpha));
					drawn.Rgba[o + 2] = (byte)Math.Min(255, Math.Round(black[b + 2] / alpha));
					drawn.Rgba[o + 3] = (byte)Math.Round(alpha * 255);
				}
			}
			return big == 1 ? drawn : ArtPortraits.Sample(drawn, 0, 0, w, h, width, height);
		}

		/// <summary>The body's drawn extent in a pose (rig units round its origin), or null when it draws nothing.</summary>
		public PortraitArea? Bounds(string animation, int frame)
		{
			if (!CanDraw || animation == null || !animations.ContainsKey(animation))
			{
				return null;
			}
			if (bounds.TryGetValue((animation, frame), out PortraitArea? known))
			{
				return known;
			}
			try
			{
				Pose(animation, frame);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_HERO the body's " + animation + " couldn't be posed: " + exception.Message);
				bounds[(animation, frame)] = null;
				return null;
			}
			float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
			foreach (ExoSkeletonRenderer renderer in renderers)
			{
				MeshFilter filter = renderer.GetComponent<MeshFilter>();
				ExoSkeletonData drawn = renderer.exoSkeletonData;
				if (filter == null || filter.sharedMesh == null || drawn == null || drawn.renderOrder == null)
				{
					continue;
				}
				Vector3[] vertices = filter.sharedMesh.vertices;
				int used = Math.Min(vertices.Length, drawn.renderOrder.Length * 4);
				for (int i = 0; i < used; i++)
				{
					Vector3 point = rig.InverseTransformPoint(renderer.transform.TransformPoint(vertices[i]));
					minX = Math.Min(minX, point.x);
					minY = Math.Min(minY, point.y);
					maxX = Math.Max(maxX, point.x);
					maxY = Math.Max(maxY, point.y);
				}
			}
			PortraitArea? found = minX > maxX ? (PortraitArea?)null : PortraitArea.Between(minX, minY, maxX, maxY);
			bounds[(animation, frame)] = found;
			return found;
		}

		/// <summary>Takes the painter's scene and body away.</summary>
		public void Dispose()
		{
			if (root != null)
			{
				Gone(root);
				root = null;
			}
			if (scene.IsValid() && scene.isLoaded)
			{
				SceneManager.UnloadSceneAsync(scene);
			}
			data = null;
			rig = null;
		}

		private void Pose(string animation, int frame)
		{
			data.SetAnimFrame(animation, frame);
			foreach (ExoSkeletonRenderer renderer in renderers)
			{
				if (renderer.exoSkeletonData != null && renderer.exoSkeletonData != data && renderer.exoSkeletonData.asset != null && renderer.exoSkeletonData.FindAnimationIndex(animation) >= 0)
				{
					renderer.exoSkeletonData.SetAnimFrame(animation, frame);
				}
				renderer.LateUpdate();
			}
		}

		private byte[] Render(int width, int height, Color background)
		{
			RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
			RenderTexture previous = RenderTexture.active;
			Texture2D read = new Texture2D(width, height, TextureFormat.RGBA32, false);
			try
			{
				camera.backgroundColor = background;
				camera.targetTexture = target;
				camera.Render();
				RenderTexture.active = target;
				read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
				read.Apply(false);
				return read.GetRawTextureData();
			}
			finally
			{
				camera.targetTexture = null;
				RenderTexture.active = previous;
				RenderTexture.ReleaseTemporary(target);
				Gone(read);
			}
		}

		private static void Gone(Object thing)
		{
			if (Application.isPlaying)
			{
				Object.Destroy(thing);
			}
			else
			{
				Object.DestroyImmediate(thing);
			}
		}
	}
}
