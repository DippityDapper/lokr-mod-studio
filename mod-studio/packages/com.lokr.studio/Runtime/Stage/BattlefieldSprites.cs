using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.AssetBundles;
using SpaceRush;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The fight's sprite sheets (the pictures the game's battlefield props name: NamedSpriteComponent) loaded where no fight scene's SpriteSheetLoader loads them: only the sheets a battlefield's props name (each sheet's TexturePacker list read once to know which sheet holds a picture), each made into a sprite collection by the game's own SpriteSheetLoaderTool at the quality the game draws and added to its SpriteCache, then the props that found no picture set again; a sheet stays loaded for the session, and one whose texture went with its bundle is loaded again.</summary>
	public static class BattlefieldSprites
	{
		/// <summary>The game's bundle of sprite sheets.</summary>
		public const string Bundle = "spritesheets";

		private const string Anchors = "anchorDB";

		private static Dictionary<string, string> sheetOf;

		private static readonly Dictionary<string, tk2dSpriteCollectionData> loaded = new Dictionary<string, tk2dSpriteCollectionData>(StringComparer.Ordinal);

		private static SpriteAnchorDB anchors;

		private static readonly Dictionary<string, int> users = new Dictionary<string, int>(StringComparer.Ordinal);

		/// <summary>The sheets loaded now, by name.</summary>
		public static IReadOnlyCollection<string> Loaded => loaded.Where(l => l.Value != null).Select(l => l.Key).ToList();

		/// <summary>Loads the sheets holding the pictures a built battlefield's props name that the game's sprite cache lacks, and sets those props' pictures again; how many sheets it loaded now. The sheets its props use are counted as used (Release lets them go).</summary>
		public static int Ensure(GameObject battlefield, List<string> used = null)
		{
			if (battlefield == null)
			{
				return 0;
			}
			List<NamedSpriteComponent> named = battlefield.GetComponentsInChildren<NamedSpriteComponent>(true).Where(n => !string.IsNullOrEmpty(n.spriteName)).ToList();
			if (named.Count == 0)
			{
				return 0;
			}
			ForgetStale();
			List<string> missing = named.Select(n => n.spriteName).Distinct().Where(n => !SpriteCache.Instance.TryGetSprite(n, out _)).ToList();
			int made = 0;
			if (missing.Count > 0)
			{
				AssetBundleManager.LoadAssetBundle(Bundle);
				Dictionary<string, string> index = Index();
				foreach (string sheet in missing.Select(n => index.TryGetValue(n, out string s) ? s : null).Where(s => s != null).Distinct().ToList())
				{
					if (Load(sheet))
					{
						made++;
					}
				}
			}
			if (used != null)
			{
				Dictionary<string, string> index = Index();
				foreach (string sheet in named.Select(n => index.TryGetValue(n.spriteName, out string s) ? s : null).Where(s => s != null && loaded.TryGetValue(s, out tk2dSpriteCollectionData c) && c != null).Distinct())
				{
					used.Add(sheet);
					users[sheet] = (users.TryGetValue(sheet, out int count) ? count : 0) + 1;
				}
			}
			foreach (NamedSpriteComponent part in named)
			{
				if (part.sprite == null)
				{
					part.sprite = part.GetComponent<tk2dSprite>();
				}
				if (part.sprite != null && SpriteCache.Instance.TryGetSprite(part.spriteName, out _))
				{
					part.ForceSetSprite();
				}
			}
			return made;
		}

		/// <summary>Lets go of sheets a battlefield used (Ensure's used): a sheet no battlefield on a stage uses any more is taken out of the game's sprite cache and its picture let go, so leaving a battlefield gives its memory back.</summary>
		public static void Release(IEnumerable<string> sheets)
		{
			foreach (string sheet in (sheets ?? Enumerable.Empty<string>()).ToList())
			{
				if (!users.TryGetValue(sheet, out int count))
				{
					continue;
				}
				if (count > 1)
				{
					users[sheet] = count - 1;
					continue;
				}
				users.Remove(sheet);
				if (!loaded.TryGetValue(sheet, out tk2dSpriteCollectionData collection))
				{
					continue;
				}
				loaded.Remove(sheet);
				if (collection == null)
				{
					continue;
				}
				foreach (string sprite in SpriteCache.Instance.sprites.Where(entry => entry.Value.spritesheet == collection).Select(entry => entry.Key).ToList())
				{
					SpriteCache.Instance.sprites.Remove(sprite);
				}
				List<Texture> textures = (collection.textures ?? new Texture[0]).Where(t => t != null).Distinct().ToList();
				foreach (Material material in collection.spriteDefinitions.Select(d => d.material).Concat(collection.materials ?? new Material[0]).Where(m => m != null).Distinct().ToList())
				{
					UnityEngine.Object.DestroyImmediate(material);
				}
				UnityEngine.Object.DestroyImmediate(collection.gameObject);
				foreach (Texture texture in textures)
				{
					Resources.UnloadAsset(texture);
				}
			}
		}

		/// <summary>How many battlefields on a stage use each sheet now.</summary>
		public static IReadOnlyDictionary<string, int> Users => users;

		/// <summary>The sheet holding a picture by name (its file's name in the bundle), or null when no sheet has it.</summary>
		public static string SheetOf(string picture)
		{
			AssetBundleManager.LoadAssetBundle(Bundle);
			return picture != null && Index().TryGetValue(picture, out string sheet) ? sheet : null;
		}

		private static Dictionary<string, string> Index()
		{
			if (sheetOf != null)
			{
				return sheetOf;
			}
			Dictionary<string, string> made = new Dictionary<string, string>(StringComparer.Ordinal);
			AssetBundle bundle = AssetBundleManager.GetBundle(Bundle);
			if (bundle == null)
			{
				return made;
			}
			string suffix = new AssetsConfigurationProvider().GetConfigurationForDevice(0f).scalingVariantSuffix.ToLowerInvariant();
			foreach (string sheet in bundle.GetAllAssetNames().Select(Path.GetFileNameWithoutExtension).Where(s => s.ToLowerInvariant().EndsWith(suffix, StringComparison.Ordinal)).Distinct())
			{
				TextAsset list = AssetBundleManager.LoadAsset<TextAsset>(Bundle, sheet);
				if (list == null)
				{
					continue;
				}
				foreach (string line in list.text.Split('\n'))
				{
					if (line.Length > 2 && line[0] == 'n' && line[1] == ' ')
					{
						string name = Path.GetFileName(line.Substring(2).Trim());
						if (!made.ContainsKey(name))
						{
							made[name] = sheet;
						}
					}
				}
			}
			sheetOf = made;
			return made;
		}

		private static bool Load(string sheet)
		{
			if (loaded.TryGetValue(sheet, out tk2dSpriteCollectionData had) && had != null)
			{
				return false;
			}
			AssetsLocationConfiguration quality = new AssetsConfigurationProvider().GetConfigurationForDevice(0f);
			anchors = anchors != null ? anchors : SpriteAnchorDB.LoadFromResources(Anchors);
			try
			{
				tk2dSpriteCollectionData collection = new SpriteSheetLoaderTool().Load(quality.pixelsPerMeter, quality.rootFolder, sheet, anchors);
				collection.gameObject.hideFlags = HideFlags.HideAndDontSave;
				if (Application.isPlaying)
				{
					UnityEngine.Object.DontDestroyOnLoad(collection.gameObject);
				}
				SpriteCache.Instance.LoadSpriteSheet(collection);
				loaded[sheet] = collection;
				return true;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_BATTLEFIELD the fight's sprite sheet " + sheet + " couldn't be loaded: " + exception.Message);
				loaded[sheet] = null;
				return false;
			}
		}

		/// <summary>Drops the sheets whose texture went with their bundle (the Editor unloads bundles between runs): their pictures out of the cache, to be loaded again.</summary>
		private static void ForgetStale()
		{
			foreach (KeyValuePair<string, tk2dSpriteCollectionData> sheet in loaded.ToList())
			{
				tk2dSpriteCollectionData collection = sheet.Value;
				if (collection != null && collection.textures != null && collection.textures.All(t => t != null))
				{
					continue;
				}
				if (collection != null)
				{
					foreach (string sprite in SpriteCache.Instance.sprites.Where(entry => entry.Value.spritesheet == collection).Select(entry => entry.Key).ToList())
					{
						SpriteCache.Instance.sprites.Remove(sprite);
					}
					UnityEngine.Object.DestroyImmediate(collection.gameObject);
				}
				loaded.Remove(sheet.Key);
			}
			if (AssetBundleManager.GetBundle(Bundle) == null)
			{
				sheetOf = null;
			}
		}
	}
}
