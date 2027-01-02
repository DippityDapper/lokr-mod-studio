using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Art;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio.Adventures
{
	/// <summary>A picture as the atlas board draws it: its frames' textures (one for a still), the part of each texture it is, its frame rate, whether its pixels are sharp, and its size in pixels.</summary>
	public sealed class ShownPicture
	{
		/// <summary>Its frames' textures in play order.</summary>
		public readonly List<Texture> Frames = new List<Texture>();

		/// <summary>The part of each texture it is (0 to 1; a game sprite may be packed).</summary>
		public Rect Part = new Rect(0f, 0f, 1f, 1f);

		/// <summary>Frames a second.</summary>
		public float Fps = AtlasArt.DefaultFps;

		/// <summary>Whether its pixels are drawn sharp.</summary>
		public bool Sharp;

		/// <summary>Its size in pixels.</summary>
		public Vector2 Pixels;

		/// <summary>Whether it plays.</summary>
		public bool Animated => Frames.Count > 1;

		/// <summary>Its first frame.</summary>
		public Texture First => Frames.Count == 0 ? null : Frames[0];
	}

	/// <summary>The atlas's pictures on the board, drawn by the game's rules: a polaroid's own picture fitted into the game's picture box (AtlasConfig.PictureRect: its shape kept, whatever its pixels, its bottom middle at the scene's feet), an atlas's own part in the game's holder for it (AtlasParts), each still or animated (PicturePlayer plays its frames in a loop), sharp when it is pixel art.</summary>
	public static class AtlasPictures
	{
		/// <summary>A picture by its image name as the board draws it: read this session (its frames), else the mod's (a still's file, an animated picture's frames, as the game finds them), else one of the game's images; null when there is none.</summary>
		public static ShownPicture Of(AtlasDraft draft, string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}
			AtlasArt read = draft.PendingArt(name);
			if (read != null)
			{
				ShownPicture made = new ShownPicture { Fps = read.Fps, Sharp = read.Sharp, Pixels = new Vector2(read.Width, read.Height) };
				Dictionary<ArtImage, Texture> textures = new Dictionary<ArtImage, Texture>();
				foreach (ArtImage frame in read.Frames)
				{
					if (!textures.TryGetValue(frame, out Texture texture))
					{
						texture = PictureTextures.Of(frame, name, read.Sharp);
						textures[frame] = texture;
					}
					made.Frames.Add(texture);
				}
				return made;
			}
			ModPictureFrames.Picture saved = draft.SavedPicture(name);
			if (saved != null)
			{
				ShownPicture made = new ShownPicture { Fps = saved.fps, Sharp = AtlasArt.SaysSharp(saved) ?? ModSharp(draft.ModRoot) };
				foreach (string file in saved.files)
				{
					Texture2D texture = PictureTextures.File(file);
					if (texture == null)
					{
						return null;
					}
					texture.filterMode = made.Sharp ? FilterMode.Point : FilterMode.Bilinear;
					made.Frames.Add(texture);
				}
				made.Pixels = new Vector2(made.First.width, made.First.height);
				return made;
			}
			(Texture game, Rect part) = PictureTextures.Game(name);
			if (game == null)
			{
				return null;
			}
			ShownPicture shown = new ShownPicture { Part = part, Pixels = new Vector2(game.width * part.width, game.height * part.height) };
			shown.Frames.Add(game);
			return shown;
		}

		/// <summary>Draws a polaroid's own picture where its scene stands, as the game draws it (AtlasConfig.PictureRect at scale 1 in the polaroid's own units; the board scales the polaroid): the look's figures hidden, the picture fitted into the game's picture box, its bottom middle at the scene's feet (the look's Content/Exo, else an empty polaroid's SceneFeet); greyed when asked by the game's polaroids' grey material, else tinted grey; animated, its frames played. Drawn under the polaroid's view (parent, in the board's canvas units). Returns the picture.</summary>
		public static RawImage Draw(RectTransform parent, GameObject look, string lookName, ShownPicture shown, bool grey)
		{
			if (shown == null || shown.First == null)
			{
				return null;
			}
			Vector2 feet = AtlasConfig.SceneFeet;
			Transform figure = look == null ? null : look.transform.Find("Content/Exo");
			if (figure != null)
			{
				foreach (string state in Ironhide.Legends.View.Metagame.Atlas.AtlasPictures.FigureStates)
				{
					Transform holder = figure.Find(state);
					if (holder == null)
					{
						continue;
					}
					foreach (Graphic graphic in holder.GetComponentsInChildren<Graphic>(true))
					{
						graphic.enabled = false;
					}
				}
				feet = (Vector2)parent.InverseTransformPoint(figure.position) / AtlasLooks.PerUnit;
			}
			Rect placed = AtlasConfig.PictureRect(shown.Pixels, 1f, feet);
			AdventurePolaroid game = grey ? AtlasLooks.Prefab(lookName ?? AtlasConfig.EmptyLook)?.GetComponent<AdventurePolaroid>() : null;
			Material greyed = game != null ? game.grayScale : null;
			RawImage image = new GameObject("Art", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
			RectTransform rect = image.rectTransform;
			rect.SetParent(parent, false);
			image.texture = shown.First;
			image.uvRect = shown.Part;
			image.raycastTarget = false;
			image.material = greyed;
			image.color = grey && greyed == null ? AtlasLooks.Grey : Color.white;
			rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
			rect.pivot = new Vector2(0.5f, 0f);
			rect.anchoredPosition = new Vector2(placed.center.x, placed.yMin) * AtlasLooks.PerUnit;
			rect.sizeDelta = placed.size * AtlasLooks.PerUnit;
			Play(image, shown);
			return image;
		}

		/// <summary>Plays an animated picture's frames on an image (a still is left as it is).</summary>
		public static PicturePlayer Play(RawImage image, ShownPicture shown)
		{
			if (shown == null || !shown.Animated)
			{
				return null;
			}
			PicturePlayer player = image.gameObject.AddComponent<PicturePlayer>();
			player.Image = image;
			player.Frames = shown.Frames.ToList();
			player.Fps = shown.Fps;
			return player;
		}

		/// <summary>Whether a mod draws its pictures sharp by default (its mod.json "filter": "point", SharpPixels.ModDefault).</summary>
		public static bool ModSharp(string modRoot)
		{
			return Effects.SharpPixels.ModDefault(modRoot);
		}
	}

	/// <summary>Plays an animated picture on the atlas board: its frames shown in turn at its rate, looping (frame 0 until it runs).</summary>
	public sealed class PicturePlayer : MonoBehaviour
	{
		/// <summary>The image its frames are shown on.</summary>
		public RawImage Image;

		/// <summary>Its frames' textures in play order.</summary>
		public List<Texture> Frames = new List<Texture>();

		/// <summary>Frames a second.</summary>
		public float Fps = AtlasArt.DefaultFps;

		private float started = -1f;

		/// <summary>The frame shown (its place in Frames).</summary>
		public int Shown { get; private set; }

		/// <summary>Shows the frame due a time after it started (seconds), as playing would.</summary>
		public void ShowAt(double seconds)
		{
			if (Image == null || Frames.Count == 0)
			{
				return;
			}
			int index = (int)System.Math.Floor(seconds * Fps) % Frames.Count;
			Shown = index < 0 ? index + Frames.Count : index;
			Image.texture = Frames[Shown];
		}

		private void Update()
		{
			if (started < 0f)
			{
				started = Time.unscaledTime;
			}
			ShowAt(Time.unscaledTime - started);
		}
	}
}
