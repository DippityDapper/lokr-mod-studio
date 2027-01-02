using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.AssetBundles;
using Lokr.Studio.Art;
using UnityEngine;

namespace Lokr.Studio.Adventures
{
	/// <summary>Textures of pictures shown on the adventure and atlas screens, kept while a screen is open: a picture read from the modder's file this session, a mod's image file (read again once it changes), one of the game's images by name (none while PlainPictures is on), each with the part of its texture it is (a game sprite may be packed); Forget lets them go.</summary>
	public static class PictureTextures
	{
		private static readonly Dictionary<ArtImage, Texture2D> read = new Dictionary<ArtImage, Texture2D>();

		private static readonly Dictionary<string, (long stamp, Texture2D texture)> files = new Dictionary<string, (long, Texture2D)>(StringComparer.Ordinal);

		/// <summary>A picture read this session as a texture (made once), drawn sharp when asked.</summary>
		public static Texture2D Of(ArtImage image, string name, bool sharp = false)
		{
			if (image == null)
			{
				return null;
			}
			if (!read.TryGetValue(image, out Texture2D made) || made == null)
			{
				made = Lokr.Studio.HeroPortraitsPanel.Texture(image, name);
				read[image] = made;
			}
			made.filterMode = sharp ? FilterMode.Point : FilterMode.Bilinear;
			return made;
		}

		/// <summary>A mod's image file as a texture (read again once the file changes), or null when it can't be read.</summary>
		public static Texture2D File(string path)
		{
			if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
			{
				return null;
			}
			long stamp = System.IO.File.GetLastWriteTimeUtc(path).Ticks ^ new FileInfo(path).Length;
			if (files.TryGetValue(path, out (long stamp, Texture2D texture) had) && had.stamp == stamp && had.texture != null)
			{
				return had.texture;
			}
			try
			{
				Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = Path.GetFileNameWithoutExtension(path) };
				if (!texture.LoadImage(System.IO.File.ReadAllBytes(path)))
				{
					Gone(texture);
					return null;
				}
				if (had.texture != null)
				{
					Gone(had.texture);
				}
				files[path] = (stamp, texture);
				return texture;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_PICTURES " + path + " couldn't be read: " + exception.Message);
				return null;
			}
		}

		/// <summary>One of the game's images by name, with the part of its texture it is (0 to 1), from the images bundle; null while PlainPictures is on or the bundles can't be read.</summary>
		public static (Texture texture, Rect part) Game(string name)
		{
			if (PlainPictures.On || string.IsNullOrEmpty(name))
			{
				return (null, new Rect(0f, 0f, 1f, 1f));
			}
			try
			{
				GameBundles.Ensure();
			}
			catch (InvalidOperationException exception)
			{
				Debug.LogWarning("STUDIO_PICTURES the game's pictures can't be drawn: " + exception.Message);
				return (null, new Rect(0f, 0f, 1f, 1f));
			}
			Sprite sprite = AssetBundleManager.FindAsset<Sprite>("images", name, out string _);
			if (sprite == null || sprite.texture == null)
			{
				return (null, new Rect(0f, 0f, 1f, 1f));
			}
			Rect inside = sprite.textureRect;
			Texture texture = sprite.texture;
			return (texture, new Rect(inside.x / texture.width, inside.y / texture.height, inside.width / texture.width, inside.height / texture.height));
		}

		/// <summary>Lets go of every texture made here (leaving a screen).</summary>
		public static void Forget()
		{
			foreach (Texture2D texture in read.Values.Concat(files.Values.Select(f => f.texture)).Where(t => t != null).ToList())
			{
				Gone(texture);
			}
			read.Clear();
			files.Clear();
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
