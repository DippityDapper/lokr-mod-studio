using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ExoSkeleton.Code;
using Ironhide.AssetBundles;
using Ironhide.ExoSkeleton;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Art;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio.Adventures
{
	/// <summary>The game's own art for the atlas screen, read from its bundles at run time (never copied into Mod Studio or the mod): the table (KRRPG_GUI_Atlas07 in the images bundle), each look's polaroid as the game's prefab (AdventurePolaroid_&lt;Look&gt; in the scenario bundle) shown in a state by its own animator ("Locked", "Unlocked") with its figure drawn by the game's ExoSkeleton graphic and none of the atlas scene's behaviours, and pictures by name (the modder's read this session, the mod's files, else the game's images); none of the game's art while PlainPictures is on (the tutorials' pictures: stand-ins are drawn); the atlas scene's measures the board is laid out in.</summary>
	public static class AtlasLooks
	{
		/// <summary>The atlas scene's canvas's scale: the atlas's units for one of its canvas's (CanvasTable in krlegendsatlasscreen); the board is laid out in canvas units.</summary>
		public const float CanvasScale = 0.0064f;

		/// <summary>Canvas units in one of the atlas's units.</summary>
		public const float PerUnit = 1f / CanvasScale;

		/// <summary>The game's table's picture in its images bundle.</summary>
		public const string TableSprite = "KRRPG_GUI_Atlas07";

		/// <summary>The game's table's size in the atlas scene's canvas units (its picture, 4096 by 1765 pixels, drawn at 2048 by 882.5).</summary>
		public static readonly Vector2 TableCanvasSize = new Vector2(2048f, 882.5f);

		/// <summary>The game's table's size in the atlas's units (13.1 by 5.65).</summary>
		public static Vector2 TableSize => TableCanvasSize * CanvasScale;

		/// <summary>A polaroid's size on the table in canvas units (the game's polaroids' own).</summary>
		public static readonly Vector2 PolaroidSize = new Vector2(200f, 300f);

		/// <summary>The game's table's picture's width in pixels.</summary>
		public const float TablePixels = 4096f;

		/// <summary>How sharp the game's table is: its picture's pixels in one of the atlas's units (about 310).</summary>
		public static float TablePixelsPerUnit => TablePixels / TableSize.x;

		/// <summary>A polaroid's width at the game's size in the atlas's units: its picture box's, where the game draws its scene (AtlasConfig.PictureBox).</summary>
		public static float PolaroidWidth => AtlasConfig.PictureBox.x;

		/// <summary>The pixels per unit a mod's own picture is drawn at (a loose image's, as the game loads one).</summary>
		public const float PicturePixelsPerUnit = 100f;

		/// <summary>The animator states of the game's polaroids the screen shows them in.</summary>
		public const string LockedState = "Locked";

		/// <summary>The animator state of an unlocked polaroid.</summary>
		public const string UnlockedState = "Unlocked";

		/// <summary>The holders of a look's figure in each of its states (as AtlasPages draws own art into them).</summary>
		public static readonly string[] FigureStates = { "AdventureLocked", "AdventureUnlocking", "AdventureUnlocked" };

		private static Sprite table;

		private static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);

		private static readonly Dictionary<string, (long stamp, Texture2D texture)> files = new Dictionary<string, (long, Texture2D)>(StringComparer.Ordinal);

		private static readonly Dictionary<ArtImage, Texture2D> pending = new Dictionary<ArtImage, Texture2D>();

		/// <summary>The game's table's picture, from the images bundle (loaded when first asked for), or null when the bundles can't be read.</summary>
		public static Sprite Table()
		{
			if (PlainPictures.On)
			{
				return null;
			}
			if (table == null && Bundles())
			{
				table = AssetBundleManager.FindAsset<Sprite>("images", TableSprite, out string _);
			}
			return table;
		}

		/// <summary>The game's polaroid prefab of a look (none: the one an empty polaroid is made from, AtlasConfig.EmptyLook), from the scenario bundle, or null.</summary>
		public static GameObject Prefab(string look)
		{
			string named = string.IsNullOrEmpty(look) ? AtlasConfig.EmptyLook : look;
			string name = "AdventurePolaroid_" + char.ToUpperInvariant(named[0]) + named.Substring(1);
			if (prefabs.TryGetValue(name, out GameObject found) && found != null)
			{
				return found;
			}
			found = Bundles() ? AssetBundleManager.FindAsset<GameObject>("scenario", name, out string _) : null;
			prefabs[name] = found;
			return found;
		}

		/// <summary>A copy of a look's polaroid (none: the empty polaroid's, its scene still to hide) under a parent, shown in a state (locked, else unlocked) by its own animator (its state played, and its clip for that state sampled, so the state shows outside Play mode too), its figure animated by the game's ExoSkeleton parts; every behaviour of the atlas scene (its button, its polaroid logic, tweens, particles) left out, nothing in it catching clicks. Null when the game's prefab can't be read.</summary>
		public static GameObject Look(Transform parent, string look, bool locked)
		{
			GameObject prefab = PlainPictures.On ? null : Prefab(look);
			if (prefab == null)
			{
				return null;
			}
			GameObject holder = new GameObject("Look holder", typeof(RectTransform));
			holder.SetActive(false);
			holder.transform.SetParent(parent, false);
			GameObject copy = UnityEngine.Object.Instantiate(prefab, holder.transform, false);
			copy.name = "Look " + (string.IsNullOrEmpty(look) ? "empty" : look);
			foreach (ParticleSystem particles in copy.GetComponentsInChildren<ParticleSystem>(true).ToList())
			{
				if (particles != null)
				{
					UnityEngine.Object.DestroyImmediate(particles.gameObject);
				}
			}
			Animator animator = copy.GetComponent<Animator>();
			for (int pass = 0; pass < 2; pass++)
			{
				foreach (Transform part in copy.GetComponentsInChildren<Transform>(true).ToList())
				{
					Component[] parts = part.GetComponents<Component>();
					for (int i = parts.Length - 1; i >= 0; i--)
					{
						if (parts[i] != null && !Kept(parts[i]) && !(parts[i] is Animator && parts[i] == animator))
						{
							UnityEngine.Object.DestroyImmediate(parts[i]);
						}
					}
				}
			}
			foreach (Graphic graphic in copy.GetComponentsInChildren<Graphic>(true))
			{
				graphic.raycastTarget = false;
			}
			copy.transform.SetParent(parent, false);
			UnityEngine.Object.DestroyImmediate(holder);
			RectTransform rect = (RectTransform)copy.transform;
			rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
			rect.anchoredPosition = Vector2.zero;
			copy.SetActive(true);
			if (animator != null && animator.runtimeAnimatorController != null)
			{
				try
				{
					string state = locked ? LockedState : UnlockedState;
					animator.Rebind();
					animator.Play(state, 0, 0f);
					animator.Update(0f);
					AnimationClip clip = animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c != null && c.name.EndsWith(state, StringComparison.Ordinal));
					if (clip != null)
					{
						clip.SampleAnimation(copy, 0f);
					}
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_ATLAS the " + look + " polaroid's state couldn't be shown: " + exception.Message);
				}
				animator.enabled = false;
			}
			return copy;
		}

		/// <summary>The path of a look's animated scene in its prefab (the part a look is; the marker, padlock, signs and sparks are every polaroid's).</summary>
		public const string Scene = "Content/Exo";

		/// <summary>Hides a look's animated scene (its graphics), as the game draws an empty polaroid from a look's prefab: only the parts every polaroid has stay.</summary>
		public static void HideScene(GameObject look)
		{
			Transform scene = look == null ? null : look.transform.Find(Scene);
			if (scene == null)
			{
				return;
			}
			foreach (Graphic graphic in scene.GetComponentsInChildren<Graphic>(true))
			{
				graphic.enabled = false;
			}
		}

		/// <summary>Draws the plain stand-in of an empty polaroid with no picture under a polaroid's view (in the board's canvas units, at scale 1), as the game draws it: the game's stand-in card (AdventurePictures.StandIn) at its size (AtlasPictures.StandInSize), its bottom middle where an empty polaroid's picture stands (AtlasConfig.SceneFeet and PictureOffset), greyed by the game's polaroid's grey material while locked, catching no clicks. Returns it.</summary>
		public static Image StandIn(RectTransform parent, bool locked)
		{
			Image card = new GameObject("Stand-in", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			RectTransform rect = card.rectTransform;
			rect.SetParent(parent, false);
			rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
			rect.pivot = new Vector2(0.5f, 0f);
			rect.sizeDelta = Ironhide.Legends.View.Metagame.Atlas.AtlasPictures.StandInSize * PerUnit;
			rect.anchoredPosition = (AtlasConfig.SceneFeet + AtlasConfig.PictureOffset) * PerUnit;
			card.sprite = AdventurePictures.StandIn();
			card.type = Image.Type.Sliced;
			AdventurePolaroid game = locked && !PlainPictures.On ? Prefab(null)?.GetComponent<AdventurePolaroid>() : null;
			card.material = game != null ? game.grayScale : null;
			card.color = locked && card.material == null ? Grey : Color.white;
			card.raycastTarget = false;
			return card;
		}

		/// <summary>How a locked polaroid's own picture is tinted when the game's grey material can't be found.</summary>
		public static readonly Color Grey = new Color(0.5f, 0.5f, 0.5f, 1f);

		/// <summary>The texture of a picture by its image name and its pixels per unit: the modder's read this session, else the mod's own file, else the game's image (from the images bundle); null when there is none.</summary>
		public static (Texture texture, float pixelsPerUnit) PictureOf(AtlasDraft draft, string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return (null, 0f);
			}
			ArtImage read = draft.Pending(name);
			if (read != null)
			{
				if (!pending.TryGetValue(read, out Texture2D made) || made == null)
				{
					made = HeroPortraitsPanel.Texture(read, name);
					pending[read] = made;
				}
				return (made, PicturePixelsPerUnit);
			}
			string file = draft.PictureFile(name);
			if (file != null)
			{
				Texture2D loaded = FileTexture(file);
				if (loaded != null)
				{
					return (loaded, PicturePixelsPerUnit);
				}
			}
			Sprite game = !PlainPictures.On && Bundles() ? AssetBundleManager.FindAsset<Sprite>("images", name, out string _) : null;
			return game == null ? (null, 0f) : (game.texture, game.pixelsPerUnit);
		}

		/// <summary>Lets go of the textures made for pictures and the table (leaving the atlas screen): what Unity holds for them can go.</summary>
		public static void Forget()
		{
			foreach (Texture2D texture in pending.Values.Concat(files.Values.Select(f => f.texture)).Where(t => t != null))
			{
				Destroy(texture);
			}
			pending.Clear();
			files.Clear();
			PictureTextures.Forget();
			if (table != null && Application.isPlaying)
			{
				Resources.UnloadAsset(table.texture);
			}
			table = null;
		}

		private static Texture2D FileTexture(string path)
		{
			long stamp = File.GetLastWriteTimeUtc(path).Ticks;
			if (files.TryGetValue(path, out (long stamp, Texture2D texture) had) && had.stamp == stamp && had.texture != null)
			{
				return had.texture;
			}
			try
			{
				Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = Path.GetFileNameWithoutExtension(path) };
				if (!texture.LoadImage(File.ReadAllBytes(path)))
				{
					Destroy(texture);
					return null;
				}
				if (had.texture != null)
				{
					Destroy(had.texture);
				}
				files[path] = (stamp, texture);
				return texture;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_ATLAS " + path + " couldn't be read: " + exception.Message);
				return null;
			}
		}

		private static bool Kept(Component part)
		{
			return part is Transform || part is CanvasRenderer || part is Graphic || part is Mask || part is RectMask2D || part is CanvasGroup || part is ExoSkeletonAnimator || part is ExoSkeletonData;
		}

		private static bool Bundles()
		{
			try
			{
				GameBundles.Ensure();
				return true;
			}
			catch (InvalidOperationException exception)
			{
				Debug.LogWarning("STUDIO_ATLAS the game's art can't be drawn: " + exception.Message);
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

		private static void Destroy(UnityEngine.Object thing)
		{
			Gone(thing);
		}
	}
}
