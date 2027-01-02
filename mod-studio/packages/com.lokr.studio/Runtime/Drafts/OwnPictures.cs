using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Adventures;
using Lokr.Studio.Art;
using UnityEngine;
using GamePictures = Ironhide.Legends.View.Map.MapPictures;

namespace Lokr.Studio.Drafts
{
	/// <summary>The pictures a draft names (a marker's states, a comic's pages and panels, an item's or an achievement's icon), by name as the game finds them: one read this session from the modder's art (J15's reader: Aseprite, Krita, Photoshop, PNG frames), written on Save into the draft's folder as the game reads pictures (a still's name.png, an animated one's name/ of frames 0.png… with its flipbook.json); else one in that folder, else the mod's (art/, assets/images/: ModPictureFrames), else one of the game's images. Shown in Mod Studio (ShownPicture, its frames played) and given to the game's own builders (the game's MapPictures.Frames, read by its MapPictures.Own: standing on the bottom middle, 100 pixels a map unit).</summary>
	public sealed class OwnPictures
	{
		private Dictionary<string, AtlasArt> read = new Dictionary<string, AtlasArt>(StringComparer.Ordinal);

		private readonly Dictionary<string, (string key, GamePictures.Frames frames)> built = new Dictionary<string, (string, GamePictures.Frames)>(StringComparer.OrdinalIgnoreCase);

		private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();

		/// <summary>The pictures of a mod's draft written into a folder of it (the draft's own scenario folder, or where the mod's icons go).</summary>
		public OwnPictures(string modRoot, string folder)
		{
			ModRoot = modRoot;
			Folder = folder;
		}

		/// <summary>The mod's folder.</summary>
		public string ModRoot { get; }

		/// <summary>The folder pictures read this session are written into (and looked for in first).</summary>
		public string Folder { get; }

		/// <summary>Whether pictures are drawn sharp unless their own settings say otherwise (the draft's "filter", else the mod's default).</summary>
		public bool Sharp { get; set; }

		/// <summary>The names of the pictures read this session.</summary>
		public IEnumerable<string> PendingNames => read.Keys.ToList();

		/// <summary>What the pictures read this session are, as one text (their names and frames), so a draft's state tells two apart.</summary>
		public string Key => string.Join(";", read.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value.Key));

		/// <summary>A picture read this session by name, or null.</summary>
		public AtlasArt Pending(string name)
		{
			return name != null && read.TryGetValue(name, out AtlasArt art) ? art : null;
		}

		/// <summary>Holds a picture read this session under a name (written on Save).</summary>
		public void Set(string name, AtlasArt art)
		{
			if (!string.IsNullOrEmpty(name) && art != null)
			{
				read[name] = art;
			}
		}

		/// <summary>Lets go of a picture read this session.</summary>
		public void Remove(string name)
		{
			if (name != null)
			{
				read.Remove(name);
			}
		}

		/// <summary>The pictures read this session, as a copy (an Undo step keeps it).</summary>
		public Dictionary<string, AtlasArt> Copy()
		{
			return new Dictionary<string, AtlasArt>(read, StringComparer.Ordinal);
		}

		/// <summary>Takes back the pictures an Undo step kept.</summary>
		public void Restore(Dictionary<string, AtlasArt> kept)
		{
			read = kept != null ? new Dictionary<string, AtlasArt>(kept, StringComparer.Ordinal) : new Dictionary<string, AtlasArt>(StringComparer.Ordinal);
		}

		/// <summary>Forgets the pictures read this session (written by a Save).</summary>
		public void Clear()
		{
			read.Clear();
		}

		/// <summary>A picture of the draft's folder by name as the game finds one there (its name.png, or its name/ folder of frames), or null.</summary>
		public string OnDisk(string name)
		{
			if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(Folder) || !Directory.Exists(Folder))
			{
				return null;
			}
			string frames = Directory.GetDirectories(Folder).FirstOrDefault(d => string.Equals(Path.GetFileName(d), name, StringComparison.OrdinalIgnoreCase) && ModPictureFrames.IsAnimated(d));
			return frames ?? Directory.GetFiles(Folder).OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), name, StringComparison.OrdinalIgnoreCase) && ModPictureFrames.StillExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));
		}

		/// <summary>Where a picture of this name comes from, as a code: "read" (this session), "folder" (the draft's folder), "mod" (the mod's pictures), "game" (the game's images) or null (none).</summary>
		public string Source(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}
			if (Pending(name) != null)
			{
				return "read";
			}
			if (OnDisk(name) != null)
			{
				return "folder";
			}
			if (ModPicture(name) != null)
			{
				return "mod";
			}
			return PictureTextures.Game(name).texture != null ? "game" : null;
		}

		/// <summary>Whether a picture of this name is there as the game finds one (read this session, the draft's folder, the mod's, the game's).</summary>
		public bool Exists(string name)
		{
			return Source(name) != null;
		}

		/// <summary>What is wrong with a picture of this name that is animated on disk (its frames broken), or null.</summary>
		public string Problem(string name)
		{
			if (string.IsNullOrEmpty(name) || Pending(name) != null)
			{
				return null;
			}
			string disk = OnDisk(name);
			if (disk != null && Directory.Exists(disk))
			{
				return ModPictureFrames.Problem(disk);
			}
			return string.IsNullOrEmpty(ModRoot) ? null : ModPictureFrames.Problem(ModRoot, name);
		}

		/// <summary>A picture by name as Mod Studio draws it in its screens (its frames played where it is animated), or null when there is none.</summary>
		public ShownPicture Shown(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}
			AtlasArt art = Pending(name);
			if (art != null)
			{
				ShownPicture made = new ShownPicture { Fps = art.Fps, Sharp = art.Sharp, Pixels = new Vector2(art.Width, art.Height) };
				foreach (ArtImage frame in art.Frames)
				{
					made.Frames.Add(PictureTextures.Of(frame, name, art.Sharp));
				}
				return made;
			}
			ModPictureFrames.Picture files = null;
			try
			{
				string disk = OnDisk(name);
				files = disk == null ? ModPicture(name) : Directory.Exists(disk) ? ModPictureFrames.Read(disk) : new ModPictureFrames.Picture { name = name, files = new List<string> { disk } };
			}
			catch (Exception exception) when (exception is FormatException || exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
			if (files != null)
			{
				ShownPicture made = new ShownPicture { Fps = files.fps, Sharp = files.sharp ?? Sharp };
				foreach (string file in files.files)
				{
					Texture2D texture = PictureTextures.File(file);
					if (texture == null)
					{
						return null;
					}
					texture.filterMode = made.Sharp ? FilterMode.Point : FilterMode.Bilinear;
					made.Frames.Add(texture);
				}
				made.Pixels = made.First != null ? new Vector2(made.First.width, made.First.height) : Vector2.zero;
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

		/// <summary>A picture by name as the game's own builders take it (a marker's state, a comic's page): one read this session made into sprites standing on their bottom middle, else found by the game's MapPictures.Own in the draft's folder, then the mod's picture's folder, then the game's images; null when there is none. Made once until its source changes; Forget lets them go.</summary>
		public GamePictures.Frames Frames(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return null;
			}
			string key = KeyOf(name);
			if (built.TryGetValue(name, out (string key, GamePictures.Frames frames) had) && had.key == key)
			{
				return had.frames;
			}
			GamePictures.Frames made = null;
			AtlasArt art = Pending(name);
			try
			{
				if (art != null)
				{
					made = new GamePictures.Frames { fps = art.Fps };
					Dictionary<ArtImage, Sprite> sprites = new Dictionary<ArtImage, Sprite>();
					List<Sprite> frames = new List<Sprite>();
					foreach (ArtImage frame in art.Frames)
					{
						if (!sprites.TryGetValue(frame, out Sprite sprite))
						{
							Texture2D texture = PictureTextures.Of(frame, name, art.Sharp);
							sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0f), GamePictures.PixelsPerUnit, 0u, SpriteMeshType.FullRect);
							sprite.name = name;
							owned.Add(sprite);
							sprites[frame] = sprite;
						}
						frames.Add(sprite);
					}
					made.frames = frames.ToArray();
				}
				else if (OnDisk(name) != null)
				{
					made = Own(Folder, name, true);
				}
				else
				{
					ModPictureFrames.Picture mod = ModPicture(name);
					if (mod != null)
					{
						string at = mod.animated ? Path.GetDirectoryName(Path.GetFullPath(mod.folder).TrimEnd(Path.DirectorySeparatorChar)) : Path.GetDirectoryName(mod.files[0]);
						made = Own(at, name, true);
					}
					else if (!PlainPictures.On)
					{
						GameBundles.Ensure();
						made = GamePictures.Named(name);
					}
				}
			}
			catch (Exception exception) when (exception is FormatException || exception is IOException || exception is UnauthorizedAccessException || exception is InvalidOperationException)
			{
				Debug.LogWarning("STUDIO_PICTURES " + name + " couldn't be read: " + exception.Message);
				made = null;
			}
			built[name] = (key, made);
			return made;
		}

		/// <summary>The files the pictures read this session and named by the draft are written as in its folder (AtlasArt.Files), what those names had there before in stale (not written again: a still's PNG and settings file, a folder's old frames).</summary>
		public List<(string path, byte[] bytes)> Files(ICollection<string> used, List<string> stale)
		{
			List<(string path, byte[] bytes)> writes = new List<(string, byte[])>();
			bool modSharp = Effects.SharpPixels.ModDefault(ModRoot);
			foreach (KeyValuePair<string, AtlasArt> picture in read.Where(p => used == null || used.Contains(p.Key)))
			{
				List<(string path, byte[] bytes)> files = picture.Value.Files(Folder, picture.Key, modSharp).Select(f => (Path.GetFullPath(f.path), f.bytes)).ToList();
				HashSet<string> written = new HashSet<string>(files.Select(f => f.path), StringComparer.Ordinal);
				string had = OnDisk(picture.Key);
				if (had != null && Directory.Exists(had))
				{
					if (picture.Value.Animated)
					{
						stale.AddRange(Directory.GetFiles(had).Select(Path.GetFullPath).Where(f => !written.Contains(f)));
					}
					else
					{
						stale.AddRange(Directory.GetFiles(had).Select(Path.GetFullPath));
					}
				}
				else if (had != null)
				{
					stale.AddRange(new[] { had, Path.ChangeExtension(had, ".json") }.Where(File.Exists).Select(Path.GetFullPath).Where(f => !written.Contains(f)));
				}
				writes.AddRange(files);
			}
			return writes;
		}

		/// <summary>A name for a new picture from a stem (kept to letters, digits, _ and -) that no picture of the draft's folder, none read this session and none of the names given has.</summary>
		public string FreeName(string stem, ICollection<string> taken)
		{
			string bare = new string(Path.GetFileNameWithoutExtension((stem ?? "").TrimEnd(Path.DirectorySeparatorChar, '/')).Where(c => char.IsLetterOrDigit(c) && c < 128 || c == '_' || c == '-').ToArray());
			if (bare.Length == 0 || !char.IsLetter(bare[0]))
			{
				bare = "picture";
			}
			if (bare.Length > 32)
			{
				bare = bare.Substring(0, 32);
			}
			for (int i = 0; ; i++)
			{
				string name = bare + (i == 0 ? "" : i.ToString(System.Globalization.CultureInfo.InvariantCulture));
				if ((taken == null || !taken.Contains(name)) && Pending(name) == null && OnDisk(name) == null)
				{
					return name;
				}
			}
		}

		/// <summary>Lets go of the sprites and textures made for the game's builders.</summary>
		public void Forget()
		{
			foreach (UnityEngine.Object made in owned.Where(o => o != null).Distinct())
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(made);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(made);
				}
			}
			owned.Clear();
			built.Clear();
		}

		private GamePictures.Frames Own(string folder, string name, bool keep)
		{
			ModAssets.FolderAsset asset = new ModAssets.FolderAsset { path = folder, name = Path.GetFileName(folder ?? ""), sharp = Sharp };
			GamePictures.Frames frames = GamePictures.Own(asset, name);
			if (keep && frames != null)
			{
				foreach (Sprite sprite in frames.frames.Where(s => s != null))
				{
					owned.Add(sprite);
					if (sprite.texture != null)
					{
						owned.Add(sprite.texture);
					}
				}
			}
			return frames;
		}

		private ModPictureFrames.Picture ModPicture(string name)
		{
			if (string.IsNullOrEmpty(ModRoot))
			{
				return null;
			}
			try
			{
				return ModPictureFrames.Resolve(ModRoot, name);
			}
			catch (Exception exception) when (exception is FormatException || exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}

		private string KeyOf(string name)
		{
			AtlasArt art = Pending(name);
			if (art != null)
			{
				return "read:" + art.Key;
			}
			string disk = OnDisk(name);
			if (disk != null)
			{
				return "folder:" + Stamp(disk) + Sharp;
			}
			ModPictureFrames.Picture mod = ModPicture(name);
			return mod != null ? "mod:" + string.Join("|", mod.files.Select(Stamp)) + Sharp : "game:" + PlainPictures.On;
		}

		private static string Stamp(string path)
		{
			if (Directory.Exists(path))
			{
				return path + "@" + string.Join(",", Directory.GetFiles(path).OrderBy(f => f, StringComparer.Ordinal).Select(f => Path.GetFileName(f) + ":" + File.GetLastWriteTimeUtc(f).Ticks));
			}
			return File.Exists(path) ? path + "@" + File.GetLastWriteTimeUtc(path).Ticks + ":" + new FileInfo(path).Length : path;
		}
	}
}
