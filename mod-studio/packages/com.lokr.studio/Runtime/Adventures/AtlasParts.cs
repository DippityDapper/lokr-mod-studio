using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using GameAtlas = Ironhide.Legends.View.Metagame.Atlas.AtlasPictures;

namespace Lokr.Studio.Adventures
{
	/// <summary>The parts every polaroid has, as the atlas board draws them: the game's holder of each in a look's prefab (the game's atlas's paths), an atlas's own picture of one drawn in its holder as the game puts it there (the holder's own picture hidden, its children kept; fitted inside the holder keeping its shape), still or animated; the padlock over a locked polaroid whose look's scene isn't drawn, as the game draws it (the game's, the atlas's own, or none); a polaroid shown in a run plays the game's InARun state.</summary>
	public static class AtlasParts
	{
		/// <summary>The animator state of a polaroid whose run is in progress (its Continue sign shown).</summary>
		public const string InARunState = "InARun";

		/// <summary>The parts, in the order the atlas screen lists them.</summary>
		public static readonly AtlasPart[] All = { AtlasPart.Marker, AtlasPart.MarkerHover, AtlasPart.Padlock, AtlasPart.Continue };

		/// <summary>The path of a part's holder in a look's prefab, as the game's atlas finds it (Ironhide.Legends.View.Metagame.Atlas.AtlasPictures).</summary>
		public static string HolderPath(AtlasPart part)
		{
			switch (part)
			{
				case AtlasPart.MarkerHover: return GameAtlas.MarkerHoverPath;
				case AtlasPart.Padlock: return GameAtlas.PadlockPath;
				case AtlasPart.Continue: return GameAtlas.ContinuePath;
				default: return GameAtlas.MarkerPath;
			}
		}

		/// <summary>What the atlas's parts are now as one text (their pictures' names and what was read of them this session, the sparks), so the board draws its polaroids again when one changes.</summary>
		public static string Key(AtlasDraft draft)
		{
			return string.Join(",", All.Select(part => draft.PartOf(part) + "=" + (draft.PendingArt(draft.PartOf(part))?.Key ?? ""))) + "|" + draft.Sparks + "|" + draft.NoPadlock;
		}

		/// <summary>Draws the padlock a locked polaroid shows on its picture where its look's scene isn't drawn, as the game does (the game's AtlasPictures.LockedPadlock on the polaroid's look: a box where and as big as the game's dropping padlock, AtlasPictures.PadlockBox, holding the game's padlock; the atlas's own picture fitted into it in place of the game's when it has one), moved to the top of the polaroid's view so it is drawn over the picture, keeping its place; none when the atlas has none or the look can't be read (PlainPictures). Returns the box, or null.</summary>
		public static RectTransform DrawPadlock(RectTransform view, GameObject look, AtlasDraft draft)
		{
			if (view == null || look == null || draft == null || draft.NoPadlock)
			{
				return null;
			}
			RectTransform padlock = GameAtlas.LockedPadlock(look.transform);
			if (padlock == null)
			{
				return null;
			}
			padlock.SetParent(view, true);
			padlock.SetAsLastSibling();
			string name = draft.PartOf(AtlasPart.Padlock);
			ShownPicture own = name == null ? null : AtlasPictures.Of(draft, name);
			if (own != null && own.First != null)
			{
				Transform game = padlock.Find(GameAtlas.GamePadlockName);
				if (game != null)
				{
					game.gameObject.SetActive(false);
				}
				Put(padlock, own);
			}
			return padlock;
		}

		/// <summary>Draws the atlas's own parts on a polaroid's look (made by AtlasLooks.Look) in the state the board shows: in a run, the game's InARun state played first; each part with a picture of the atlas's own drawn in its holder. Nothing for a polaroid drawn without the game's prefab.</summary>
		public static void Draw(GameObject look, AtlasDraft draft, AtlasShown shown)
		{
			if (look == null || draft == null)
			{
				return;
			}
			if (shown == AtlasShown.InARun)
			{
				Sample(look, InARunState);
			}
			foreach (AtlasPart part in All)
			{
				string name = draft.PartOf(part);
				if (name == null)
				{
					continue;
				}
				Transform holder = look.transform.Find(HolderPath(part));
				if (holder == null)
				{
					continue;
				}
				Put((RectTransform)holder, AtlasPictures.Of(draft, name));
			}
		}

		/// <summary>Draws a picture in a part's holder in place of the game's: the holder's own picture hidden (its children kept), the picture fitted inside the holder's rectangle keeping its shape, centred, played when animated. Returns the picture, or null.</summary>
		public static RawImage Put(RectTransform holder, ShownPicture picture)
		{
			if (holder == null || picture == null || picture.First == null)
			{
				return null;
			}
			Graphic own = holder.GetComponent<Graphic>();
			if (own != null)
			{
				own.enabled = false;
			}
			RawImage image = new GameObject("Own part", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
			RectTransform rect = image.rectTransform;
			rect.SetParent(holder, false);
			rect.SetAsFirstSibling();
			image.texture = picture.First;
			image.uvRect = picture.Part;
			image.raycastTarget = false;
			rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
			rect.anchoredPosition = Vector2.zero;
			rect.sizeDelta = Fit(holder.rect.size, picture.Pixels);
			AtlasPictures.Play(image, picture);
			return image;
		}

		/// <summary>A picture's size fitted inside a box keeping its shape (zero for a picture of no size).</summary>
		public static Vector2 Fit(Vector2 box, Vector2 pixels)
		{
			if (pixels.x <= 0f || pixels.y <= 0f || box.x <= 0f || box.y <= 0f)
			{
				return Vector2.zero;
			}
			return pixels * Mathf.Min(box.x / pixels.x, box.y / pixels.y);
		}

		/// <summary>Shows a look in one of its animator's states (the state played and its clip sampled, as AtlasLooks.Look does), the animator left off.</summary>
		public static void Sample(GameObject look, string state)
		{
			Animator animator = look.GetComponent<Animator>();
			if (animator == null || animator.runtimeAnimatorController == null)
			{
				return;
			}
			try
			{
				animator.enabled = true;
				animator.Rebind();
				animator.Play(state, 0, 0f);
				animator.Update(0f);
				AnimationClip clip = animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c != null && c.name.EndsWith(state, StringComparison.Ordinal));
				if (clip != null)
				{
					clip.SampleAnimation(look, 0f);
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_ATLAS the polaroid's " + state + " state couldn't be shown: " + exception.Message);
			}
			animator.enabled = false;
		}
	}
}
