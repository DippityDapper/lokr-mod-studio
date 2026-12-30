using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>Imports one animation of an art source into a mod's sprite effect or projectile as the game's frames (assets/scenario/&lt;name&gt;/frame_000.png ...): the source read as the workbench reads a body (ArtSources: an Aseprite file or one of its tags, a Krita file or one of its storyboard scenes, a Photoshop file or one of its groups, a folder of PNG frames), the animation picked by the artist's name for it (else the first), every frame cut to one box centred where the canvas's centre is (the game draws a look round its middle), shrunk to its detail (Detail: by default a projectile's longer side at most MostProjectile pixels, an effect's MostEffect; high twice that; as drawn up to MostDrawn) as a body is (ArtScale: by area, pixel art by whole steps so its pixels stay sharp), held frames written again so one frame rate plays them, only files whose bytes changed rewritten and frames it no longer has taken out. Kept live by an ArtWatcher.</summary>
	public sealed class LookArt : IArtImporter
	{
		/// <summary>The most pixels a projectile's frame is on its longer side.</summary>
		public const int MostProjectile = 128;

		/// <summary>The most pixels an effect's frame is on its longer side.</summary>
		public const int MostEffect = 256;

		/// <summary>The most pixels a projectile's frame is on its longer side at high detail.</summary>
		public const int HighProjectile = 256;

		/// <summary>The most pixels an effect's frame is on its longer side at high detail.</summary>
		public const int HighEffect = 512;

		/// <summary>The most pixels a frame is on its longer side as drawn (each frame is a picture of its own in the game: 4 MB at this size).</summary>
		public const int MostDrawn = 1024;

		/// <summary>The least detail a modder can type, in pixels.</summary>
		public const int LeastDetail = 32;

		/// <summary>A frame's file name before its number.</summary>
		public const string FramePrefix = "frame_";

		/// <summary>An importer of a source's animation (picked by the artist's name for it; null: the first) into a mod's look of a kind and name (into one of a staged effect's stages' folder, by its name, given one).</summary>
		public LookArt(string source, string modFolder, string name, LookKind kind, string animation = null, string stage = null)
		{
			Source = Path.GetFullPath(source);
			ModFolder = Path.GetFullPath(modFolder);
			Name = name;
			Kind = kind;
			Animation = animation;
			Stage = stage;
		}

		/// <summary>The staged effect's stage its frames are for, by name, or null for the look's own frames.</summary>
		public string Stage { get; }

		/// <summary>The source read (a file or a folder), as a full path.</summary>
		public string Source { get; }

		/// <summary>The mod folder written into.</summary>
		public string ModFolder { get; }

		/// <summary>The look's name (its folder in the mod's assets/scenario).</summary>
		public string Name { get; }

		/// <summary>An effect or a projectile, which sets how big its frames may be.</summary>
		public LookKind Kind { get; }

		/// <summary>The animation picked, by the artist's name for it (a tag, a scene, a folder), or null for the first.</summary>
		public string Animation { get; set; }

		/// <summary>The look's folder written into (its stage's, for a stage).</summary>
		public string Folder => Stage == null ? LookFiles.FolderOf(ModFolder, Name) : LookFiles.StageFolder(ModFolder, Name, Stage);

		/// <summary>Its frames' detail: the most pixels they are on their longer side (0: as drawn, up to MostDrawn), or null for its kind's standard (Standard).</summary>
		public int? Detail { get; set; }

		/// <summary>The standard detail of its kind, in pixels: a projectile's MostProjectile, an effect's MostEffect.</summary>
		public int Standard => StandardOf(Kind);

		/// <summary>The high detail of its kind, in pixels: twice the standard.</summary>
		public int High => HighOf(Kind);

		/// <summary>The standard detail of a kind of look, in pixels.</summary>
		public static int StandardOf(LookKind kind)
		{
			return kind == LookKind.Projectile ? MostProjectile : MostEffect;
		}

		/// <summary>The high detail of a kind of look, in pixels.</summary>
		public static int HighOf(LookKind kind)
		{
			return kind == LookKind.Projectile ? HighProjectile : HighEffect;
		}

		/// <summary>The most pixels frames of a kind are on their longer side at a detail (null: the standard; 0: as drawn, up to MostDrawn).</summary>
		public static int MostOf(LookKind kind, int? detail)
		{
			return detail is int d ? d <= 0 ? MostDrawn : Math.Max(LeastDetail, Math.Min(d, MostDrawn)) : StandardOf(kind);
		}

		/// <summary>The most pixels its frames are on their longer side.</summary>
		public int Most => MostOf(Kind, Detail);

		/// <summary>The art's own size of the last import's frames (the box cut from the canvas), before shrinking.</summary>
		public ArtRect ArtBox { get; private set; }

		/// <summary>The animation the last import used, or null.</summary>
		public ArtAnimation Used { get; private set; }

		/// <summary>The animations a source holds now, by the artist's names for them, in the order it gives them (empty when it holds none or can't be read).</summary>
		public static List<ArtAnimationInfo> AnimationsIn(string source)
		{
			ArtNotes notes = new ArtNotes();
			List<ArtAnimationInfo> found = new List<ArtAnimationInfo>();
			foreach (ArtPart part in ArtSources.Find(source))
			{
				try
				{
					foreach (ArtAnimation a in part.Read(notes))
					{
						found.Add(new ArtAnimationInfo { Name = a.Name, ArtistName = Artist(a), File = a.SourceName, Scene = a.Scene, Frames = a.Frames.Count, DistinctFrames = a.DistinctFrames, Fps = a.Fps });
					}
				}
				catch (ArtReadException)
				{
				}
			}
			return found;
		}

		/// <summary>The name an artist knows an animation by: its tag, its scene, else the name it was read with.</summary>
		public static string Artist(ArtAnimation animation)
		{
			return animation.Tag ?? animation.Scene ?? (string.IsNullOrEmpty(animation.ArtistName) ? animation.Name : animation.ArtistName);
		}

		/// <summary>Reads the whole source again and writes the look's frames.</summary>
		public ArtImportReport Import()
		{
			return Import(null, true);
		}

		/// <summary>Reads the source again and writes the look's frames; when a file can't be read and this isn't the last try, returns null having written nothing (a file still being saved: try again soon), else notes it.</summary>
		public ArtImportReport Import(ICollection<string> changed, bool lastTry)
		{
			Stopwatch watch = Stopwatch.StartNew();
			ArtImportReport report = new ArtImportReport { Source = Source, Unit = Name, Folder = Folder };
			if (!File.Exists(Source) && !Directory.Exists(Source))
			{
				report.Notes.Add(ArtCode.SourceMissing, Path.GetFileName(Source), "");
				return report;
			}
			List<ArtAnimation> all = new List<ArtAnimation>();
			foreach (ArtPart part in ArtSources.Find(Source))
			{
				try
				{
					all.AddRange(part.Read(report.Notes));
				}
				catch (ArtReadException exception)
				{
					if (!lastTry)
					{
						return null;
					}
					report.Notes.Add(exception.Note);
					report.Unreadable.AddRange(part.Files);
				}
			}
			foreach (ArtAnimation a in all)
			{
				report.Animations.Add(new ArtAnimationInfo { Name = a.Name, ArtistName = Artist(a), File = a.SourceName, Scene = a.Scene, Frames = a.Frames.Count, DistinctFrames = a.DistinctFrames, Fps = a.Fps });
			}
			ArtAnimation used = all.FirstOrDefault(a => Animation != null && string.Equals(Artist(a), Animation, StringComparison.OrdinalIgnoreCase)) ?? all.FirstOrDefault();
			Used = used;
			report.ReadMs = watch.Elapsed.TotalMilliseconds;
			if (used == null || used.Frames.Count == 0)
			{
				if (report.Unreadable.Count == 0)
				{
					report.Notes.Add(ArtCode.NoArt, Path.GetFileName(Source), "");
				}
				return report;
			}
			Write(used, report);
			report.WriteMs = watch.Elapsed.TotalMilliseconds - report.ReadMs;
			return report;
		}

		/// <summary>Writes an animation's frames into the look's folder: cut to the box round the canvas's centre holding every frame's pixels, shrunk to Most (by area, pixel art by whole steps), numbered from frame_000; other pictures in the folder taken out.</summary>
		private void Write(ArtAnimation animation, ArtImportReport report)
		{
			ArtRect box = Centred(animation);
			if (box.IsEmpty)
			{
				box = new ArtRect(0, 0, animation.CanvasWidth, animation.CanvasHeight);
				report.Notes.Add(ArtCode.AllEmpty, animation.SourceName, "");
			}
			ArtBox = box;
			int longest = Math.Max(box.Width, box.Height);
			int step = 0;
			int width = box.Width;
			int height = box.Height;
			if (longest > Most)
			{
				if (IsPixelArt(animation, box))
				{
					step = (longest + Most - 1) / Most;
					width = (box.Width + step - 1) / step;
					height = (box.Height + step - 1) / step;
				}
				else
				{
					double scale = (double)Most / longest;
					width = Math.Max(1, (int)Math.Round(box.Width * scale));
					height = Math.Max(1, (int)Math.Round(box.Height * scale));
				}
			}
			report.Scale = (double)height / box.Height;
			report.DrawnWidth = box.Width;
			report.DrawnHeight = box.Height;
			report.Box = box;
			report.FrameWidth = width;
			report.FrameHeight = height;
			report.Fps = animation.Fps > 0 ? animation.Fps : LookDraft.DefaultFps;
			Directory.CreateDirectory(Folder);
			Dictionary<ArtImage, ArtImage> shrunken = new Dictionary<ArtImage, ArtImage>();
			Dictionary<ArtImage, byte[]> encoded = new Dictionary<ArtImage, byte[]>();
			HashSet<string> wanted = new HashSet<string>(StringComparer.Ordinal);
			for (int i = 0; i < animation.Frames.Count; i++)
			{
				ArtImage frame = animation.Frames[i];
				if (!shrunken.TryGetValue(frame, out ArtImage shrunk))
				{
					shrunk = width == box.Width && height == box.Height ? frame.Crop(box) : step > 0 ? ArtScale.Steps(frame, box, step, width, height) : ArtScale.Area(frame, box, width, height);
					shrunken[frame] = shrunk;
				}
				string path = Path.Combine(Folder, FrameFile(i));
				wanted.Add(path);
				if (FlipbookWriter.WriteIfSeenChanged(path, shrunk, () =>
				{
					if (!encoded.TryGetValue(frame, out byte[] png))
					{
						png = ArtPng.Encode(shrunk, CompressionLevel.Optimal);
						encoded[frame] = png;
					}
					return png;
				}))
				{
					report.Written.Add(path);
				}
				else
				{
					report.Unchanged++;
				}
			}
			foreach (string stale in Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).Where(LookFiles.IsFrame).Where(p => !wanted.Contains(Path.GetFullPath(p))).ToList())
			{
				File.Delete(stale);
				report.Removed.Add(stale);
			}
			report.Wrote = true;
		}

		/// <summary>A frame's file name by its place (frame_000.png), so the game's name order is the play order.</summary>
		public static string FrameFile(int index)
		{
			return FramePrefix + index.ToString("000", System.Globalization.CultureInfo.InvariantCulture) + ".png";
		}

		/// <summary>The smallest box centred on the canvas's centre holding every frame's pixels (empty when every frame is).</summary>
		public static ArtRect Centred(ArtAnimation animation)
		{
			ArtRect bounds = animation.Bounds;
			if (bounds.IsEmpty)
			{
				return bounds;
			}
			double cx = animation.CanvasWidth / 2.0;
			double cy = animation.CanvasHeight / 2.0;
			int halfWidth = (int)Math.Ceiling(Math.Max(cx - bounds.X, bounds.X + bounds.Width - cx));
			int halfHeight = (int)Math.Ceiling(Math.Max(cy - bounds.Y, bounds.Y + bounds.Height - cy));
			int x = (int)Math.Floor(cx) - halfWidth;
			int y = (int)Math.Floor(cy) - halfHeight;
			return new ArtRect(x, y, halfWidth * 2, halfHeight * 2);
		}

		/// <summary>Whether an animation's frames are pixel art, as a body's are read (FlipbookWriter): a box no bigger than FlipbookWriter.PixelArtMost a side and every pixel fully transparent or fully opaque.</summary>
		public static bool IsPixelArt(ArtAnimation animation, ArtRect box)
		{
			return box.Width <= FlipbookWriter.PixelArtMost && box.Height <= FlipbookWriter.PixelArtMost && animation.Frames.Distinct().All(FlipbookWriter.HardEdged);
		}
	}
}
