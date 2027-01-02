using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Map;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Adventures;
using UnityEngine;

namespace Lokr.Studio.Maps
{
	/// <summary>The pictures a map's scenery and roads are drawn with on the map screen, found as the game finds them (ScenePieces.Pictures and MapRoads.Pictures: the map's own folder first, then the mod's pictures, then for pieces the game's images, none while PlainPictures is on), a picture read this session first; each made once and made again when its file or the picture read changes, the textures it made let go when it is made again or the screen is left (Dispose).</summary>
	public sealed class MapPictures : IDisposable
	{
		private sealed class Made
		{
			public string key;

			public PiecePicture piece;

			public MapRoads.Picture road;

			public readonly List<Texture2D> owned = new List<Texture2D>();
		}

		private readonly MapDraft draft;

		private readonly Dictionary<string, Made> pieces = new Dictionary<string, Made>(StringComparer.OrdinalIgnoreCase);

		private readonly Dictionary<string, Made> roads = new Dictionary<string, Made>(StringComparer.OrdinalIgnoreCase);

		/// <summary>The pictures of a draft.</summary>
		public MapPictures(MapDraft draft)
		{
			this.draft = draft;
		}

		/// <summary>How many textures it holds now (made by it, the game's images aside).</summary>
		public int Textures => pieces.Values.Concat(roads.Values).Sum(m => m.owned.Count);

		/// <summary>A piece's picture by name as the game finds it, or null when there is none.</summary>
		public PiecePicture Piece(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}
			string key = KeyOf(name);
			if (pieces.TryGetValue(name, out Made made) && made.key == key)
			{
				return made.piece;
			}
			Forget(made);
			made = new Made { key = key };
			pieces[name] = made;
			AtlasArt read = draft.PendingPicture(name);
			if (read != null)
			{
				Dictionary<Art.ArtImage, Sprite> sprites = new Dictionary<Art.ArtImage, Sprite>();
				List<Sprite> frames = new List<Sprite>();
				foreach (Art.ArtImage frame in read.Frames)
				{
					if (!sprites.TryGetValue(frame, out Sprite sprite))
					{
						Texture2D texture = HeroPortraitsPanel.Texture(frame, name);
						texture.filterMode = ModPictureFilter.Mode(read.Sharp);
						made.owned.Add(texture);
						sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0f), ScenePieces.PixelsPerUnit, 0u, SpriteMeshType.FullRect);
						sprites[frame] = sprite;
					}
					frames.Add(sprite);
				}
				made.piece = new PiecePicture { name = name, frames = frames.ToArray(), fps = read.Fps };
				return made.piece;
			}
			try
			{
				PiecePicture found = ScenePieces.InFolder(draft.FolderPath, name, Effects.SharpPixels.ModDefault(draft.ModRoot)) ?? ModPicture(name);
				if (found != null)
				{
					made.owned.AddRange(found.frames.Where(f => f != null).Select(f => f.texture).Distinct());
					made.piece = found;
					return found;
				}
			}
			catch (Exception exception) when (exception is FormatException || exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_MAP a picture of the map's couldn't be read: " + exception.Message);
				return null;
			}
			made.piece = PlainPictures.On ? null : ScenePieces.Named(name);
			return made.piece;
		}

		/// <summary>A road picture by name as the game finds it (MapRoads.Pictures: the map's folder, then the mod's pictures), a picture read this session first, or null.</summary>
		public MapRoads.Picture Road(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}
			string key = KeyOf(name);
			if (roads.TryGetValue(name, out Made made) && made.key == key)
			{
				return made.road;
			}
			Forget(made);
			made = new Made { key = key };
			roads[name] = made;
			AtlasArt read = draft.PendingPicture(name);
			try
			{
				if (read != null)
				{
					Dictionary<Art.ArtImage, Texture2D> textures = new Dictionary<Art.ArtImage, Texture2D>();
					List<Texture2D> frames = new List<Texture2D>();
					foreach (Art.ArtImage frame in read.Frames)
					{
						if (!textures.TryGetValue(frame, out Texture2D texture))
						{
							texture = HeroPortraitsPanel.Texture(frame, name);
							texture.wrapModeU = TextureWrapMode.Repeat;
							texture.wrapModeV = TextureWrapMode.Clamp;
							texture.filterMode = ModPictureFilter.Mode(read.Sharp);
							textures[frame] = texture;
							made.owned.Add(texture);
						}
						frames.Add(texture);
					}
					made.road = new MapRoads.Picture { frames = frames.ToArray(), fps = read.Fps };
				}
				else
				{
					made.road = MapRoads.Pictures(draft.FolderPath, draft.ModRoot, Effects.SharpPixels.ModDefault(draft.ModRoot))(name);
					if (made.road != null)
					{
						made.owned.AddRange(made.road.frames.Distinct());
					}
				}
			}
			catch (Exception exception) when (exception is FormatException || exception is IOException || exception is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_MAP a road picture of the map's couldn't be read: " + exception.Message);
				made.road = null;
			}
			return made.road;
		}

		/// <summary>What is wrong with a picture's name as the game would find it for a piece, or null when it is there: read this session, in the map's folder, the mod's, or the game's.</summary>
		public string PieceProblem(string name)
		{
			return Exists(name, true) ? null : StudioText.Get("map.scenery.no_picture", ("name", name));
		}

		/// <summary>Whether a picture of that name is there for a piece (the game's images too) or a road (the map's folder and the mod's only), without reading its pixels.</summary>
		public bool Exists(string name, bool forPiece)
		{
			if (string.IsNullOrEmpty(name))
			{
				return false;
			}
			if (draft.PendingPicture(name) != null || draft.PictureOnDisk(name) != null)
			{
				return true;
			}
			try
			{
				if (ModPictureFrames.Resolve(draft.ModRoot, name) != null)
				{
					return true;
				}
			}
			catch (Exception exception) when (exception is FormatException || exception is IOException || exception is UnauthorizedAccessException)
			{
				return false;
			}
			return forPiece && PictureTextures.Game(name).texture != null;
		}

		/// <summary>Lets every texture it made go.</summary>
		public void Dispose()
		{
			foreach (Made made in pieces.Values.Concat(roads.Values).ToList())
			{
				Forget(made);
			}
			pieces.Clear();
			roads.Clear();
		}

		private PiecePicture ModPicture(string name)
		{
			ModPictureFrames.Picture found = ModPictureFrames.Resolve(draft.ModRoot, name);
			if (found == null)
			{
				return null;
			}
			bool sharp = Effects.SharpPixels.ModDefault(draft.ModRoot);
			if (found.animated && found.folder != null)
			{
				string frames = Path.GetFullPath(found.folder).TrimEnd(Path.DirectorySeparatorChar);
				return ScenePieces.InFolder(Path.GetDirectoryName(frames), Path.GetFileName(frames), sharp);
			}
			return found.files.Count == 0 ? null : ScenePieces.InFolder(Path.GetDirectoryName(found.files[0]), Path.GetFileNameWithoutExtension(found.files[0]), sharp);
		}

		private string KeyOf(string name)
		{
			AtlasArt read = draft.PendingPicture(name);
			if (read != null)
			{
				return "read:" + read.Key;
			}
			string disk = draft.PictureOnDisk(name);
			if (disk != null)
			{
				return "map:" + Stamp(disk);
			}
			string key = "mod:";
			try
			{
				ModPictureFrames.Picture found = ModPictureFrames.Resolve(draft.ModRoot, name);
				if (found != null)
				{
					return key + string.Join("|", found.files.Select(Stamp)) + (found.folder != null ? "|" + Stamp(Path.Combine(found.folder, ModPictureFrames.SettingsFile)) : "");
				}
			}
			catch (Exception exception) when (exception is FormatException || exception is IOException || exception is UnauthorizedAccessException)
			{
				return "broken:" + exception.Message;
			}
			return "game:" + PlainPictures.On;
		}

		private static string Stamp(string path)
		{
			if (Directory.Exists(path))
			{
				return path + "@" + string.Join(",", Directory.GetFiles(path).OrderBy(f => f, StringComparer.Ordinal).Select(f => Path.GetFileName(f) + ":" + File.GetLastWriteTimeUtc(f).Ticks));
			}
			return File.Exists(path) ? path + "@" + File.GetLastWriteTimeUtc(path).Ticks + ":" + new FileInfo(path).Length : path;
		}

		private static void Forget(Made made)
		{
			if (made == null)
			{
				return;
			}
			foreach (Texture2D texture in made.owned.Where(t => t != null).Distinct())
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(texture);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(texture);
				}
			}
			made.owned.Clear();
		}
	}
}
