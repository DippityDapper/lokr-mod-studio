using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.AssetBundles;
using Lokr.Studio.Adventures;
using UnityEngine;

namespace Lokr.Studio.Quests
{
	/// <summary>A quest being changed as a live source: its unsaved file while it has changes, so a run Try in game starts reads it.</summary>
	public sealed class QuestLiveSource : ILiveSource
	{
		private readonly QuestDraft draft;

		/// <summary>The source of a draft.</summary>
		public QuestLiveSource(QuestDraft draft)
		{
			this.draft = draft;
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>The quest's unsaved file, or null when it has no changes.</summary>
		public LiveFiles Render()
		{
			if (!draft.Unsaved)
			{
				return null;
			}
			string text = draft.FileText();
			return text == null ? LiveFiles.Of(draft.ModRoot, new Dictionary<string, string>(), new[] { draft.FilePath }) : LiveFiles.Of(draft.ModRoot, new Dictionary<string, string> { [draft.FilePath] = text }, new string[0]);
		}
	}

	/// <summary>The game's node markers a quest can show on the map (its "visual": a prefab of the game's scenario bundle, as the map scene makes one, NewMapManagerComponent.CreateNodeVisual), the ones the game's own quests use; each previewed by its picture (the largest sprite of its default state, else of the marker), none while PlainPictures is on.</summary>
	public static class QuestMarkers
	{
		private static List<string> game;

		private static readonly Dictionary<string, (Texture texture, Rect part)> previews = new Dictionary<string, (Texture, Rect)>(StringComparer.Ordinal);

		/// <summary>The markers the game's quests use, the most used first.</summary>
		public static IReadOnlyList<string> Game
		{
			get
			{
				if (game == null)
				{
					game = QuestFiles.Game.Select(q => q.Definition).Where(d => d != null && d.HasKey("visual") && d["visual"].IsString && d["visual"].Value.Length > 0).GroupBy(d => d["visual"].Value).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).ToList();
				}
				return game;
			}
		}

		/// <summary>A marker's picture, with the part of its texture it is (0 to 1); null while PlainPictures is on, or when the game's bundles have no marker of that name.</summary>
		public static (Texture texture, Rect part) Preview(string marker)
		{
			if (PlainPictures.On || string.IsNullOrEmpty(marker))
			{
				return (null, new Rect(0f, 0f, 1f, 1f));
			}
			if (previews.TryGetValue(marker, out (Texture texture, Rect part) kept))
			{
				return kept;
			}
			(Texture, Rect) found = (null, new Rect(0f, 0f, 1f, 1f));
			try
			{
				GameBundles.Ensure();
				AssetBundleManager.LoadAssetBundle("scenario");
				GameObject prefab = AssetBundleManager.LoadAsset<GameObject>("scenario", marker);
				if (prefab != null)
				{
					Transform state = prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "default");
					SpriteRenderer best = (state ?? prefab.transform).GetComponentsInChildren<SpriteRenderer>(true).Concat(prefab.GetComponentsInChildren<SpriteRenderer>(true)).Where(r => r.sprite != null && r.sprite.texture != null).OrderByDescending(r => r.sprite.rect.width * r.sprite.rect.height).FirstOrDefault();
					if (best != null)
					{
						Rect inside = best.sprite.textureRect;
						Texture texture = best.sprite.texture;
						found = (texture, new Rect(inside.x / texture.width, inside.y / texture.height, inside.width / texture.width, inside.height / texture.height));
					}
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_QUEST the marker " + marker + " couldn't be previewed: " + exception.Message);
			}
			previews[marker] = found;
			return found;
		}

		/// <summary>The pictures the game's quests' lines show (their icons), the most used first.</summary>
		public static IReadOnlyList<string> LinePictures => linePictures ?? (linePictures = QuestFiles.Game.Select(q => q.Definition).Where(d => d != null).SelectMany(d => Icons(d)).GroupBy(i => i).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).ToList());

		private static List<string> linePictures;

		private static IEnumerable<string> Icons(Ironhide.IronJSON.JSONNode value)
		{
			if (value.IsObject && value.HasKey("icon") && value["icon"].IsString && value["icon"].Value.Length > 0)
			{
				yield return value["icon"].Value;
			}
			if (value.IsObject || value.IsArray)
			{
				foreach (Ironhide.IronJSON.JSONNode child in value.Children)
				{
					foreach (string icon in Icons(child))
					{
						yield return icon;
					}
				}
			}
		}
	}
}
