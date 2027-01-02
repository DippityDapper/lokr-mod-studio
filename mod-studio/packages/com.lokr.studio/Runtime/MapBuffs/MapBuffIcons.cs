using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.Legends;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Utils;
using UnityEngine;

namespace Lokr.Studio.MapBuffs
{
	/// <summary>Map buff icons as the game finds them: its list of buff icons (MapModifierIcons, a SpriteListAsset in its scenario bundle, the one the hero bar draws from) and its plain icon for a name it lacks; an icon's sprite looked up by the list's own GetSpriteByName in a content (a mod's image of that name first, as in the game), a picture read this session drawn as it will be; a game text of the content.</summary>
	public static class MapBuffIcons
	{
		/// <summary>The game's list of map buff icons in its scenario bundle.</summary>
		public const string ListName = "MapModifierIcons";

		/// <summary>The bundle holding it.</summary>
		public const string ListBundle = "scenario";

		private static SpriteListAsset list;

		private static readonly Dictionary<ArtImageKey, Sprite> drawn = new Dictionary<ArtImageKey, Sprite>();

		private readonly struct ArtImageKey : IEquatable<ArtImageKey>
		{
			private readonly Art.ArtImage image;

			public ArtImageKey(Art.ArtImage image)
			{
				this.image = image;
			}

			public bool Equals(ArtImageKey other)
			{
				return ReferenceEquals(image, other.image);
			}

			public override bool Equals(object other)
			{
				return other is ArtImageKey key && Equals(key);
			}

			public override int GetHashCode()
			{
				return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(image);
			}
		}

		/// <summary>The game's list of buff icons, or null when its bundles can't be loaded.</summary>
		public static SpriteListAsset List()
		{
			if (list != null)
			{
				return list;
			}
			try
			{
				GameBundles.Ensure();
				list = AssetBundleManager.LoadAsset<SpriteListAsset>(ListBundle, ListName);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_MAPBUFF the game's map buff icons couldn't be loaded: " + exception.Message);
				list = null;
			}
			return list;
		}

		/// <summary>The names of the game's buff icons, in its list's order (none when its bundles can't be loaded).</summary>
		public static List<string> Game()
		{
			SpriteListAsset icons = List();
			return icons == null ? new List<string>() : icons.sprites.Where(s => s != null).Select(s => s.name).Distinct().ToList();
		}

		/// <summary>The name of the game's plain icon (drawn for a buff with no icon, or one it can't find), or null.</summary>
		public static string Plain => List()?.defaultSprite?.name;

		/// <summary>Whether the content in use draws an icon of this name (one of the game's buff icons, or a mod's image of the name); true when the game's list can't be loaded, so nothing is said that can't be checked.</summary>
		public static bool Exists(string icon)
		{
			SpriteListAsset icons = List();
			if (icons == null || string.IsNullOrEmpty(icon))
			{
				return true;
			}
			return icons.sprites.Any(s => s != null && s.name == icon) || ModAssets.Has(AssetBundleIds.IMAGES, icon);
		}

		/// <summary>The sprite a buff's icon is drawn with in a content, as the game's hero bar finds it (its picture read this session first), or null when the game's icons can't be loaded.</summary>
		public static Sprite Of(StudioContent content, MapBuffDraft draft)
		{
			Art.ArtImage pending = draft.Pending;
			if (pending != null)
			{
				ArtImageKey key = new ArtImageKey(pending);
				if (!drawn.TryGetValue(key, out Sprite made) || made == null)
				{
					made = IconPictureDialog.SpriteOf(pending);
					drawn[key] = made;
				}
				return made;
			}
			return Named(content, draft.Icon);
		}

		/// <summary>The sprite of an icon name in a content as the game's list finds it (a mod's image of the name first; the plain icon for null or a name it lacks), or null when the game's icons can't be loaded.</summary>
		public static Sprite Named(StudioContent content, string icon)
		{
			SpriteListAsset icons = List();
			if (icons == null)
			{
				return null;
			}
			try
			{
				using (content != null ? content.Use() : ContentSet.Use(StudioContent.Game))
				{
					return icon == null ? icons.defaultSprite : icons.GetSpriteByName(icon);
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_MAPBUFF the icon " + icon + " couldn't be drawn: " + exception.Message);
				return icons.defaultSprite;
			}
		}

		/// <summary>A text of the game's (or a mod's) content in English by key, for a mod's mods folder, or null.</summary>
		public static string GameText(string modRoot, string key)
		{
			if (string.IsNullOrEmpty(modRoot))
			{
				return null;
			}
			string mods = Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar));
			return WorkbenchSession.ContentOf(mods, null)?.Catalogue.Text(key);
		}

		/// <summary>Forgets the pictures drawn this session (a screen left).</summary>
		public static void Forget()
		{
			foreach (Sprite sprite in drawn.Values.Where(s => s != null))
			{
				UnityEngine.Object.DestroyImmediate(sprite.texture);
				UnityEngine.Object.DestroyImmediate(sprite);
			}
			drawn.Clear();
		}
	}
}
