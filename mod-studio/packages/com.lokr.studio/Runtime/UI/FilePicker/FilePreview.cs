using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Lokr.Studio.Art;
using Lokr.Studio.Art.Aseprite;
using Lokr.Studio.Art.Krita;
using Lokr.Studio.Art.Photoshop;
using Lokr.Studio.Art.Png;

namespace Lokr.Studio
{
	/// <summary>An animation a preview found: the game's name for it, the artist's, whether the game plays it, and its frames.</summary>
	public sealed class FilePreviewAnimation
	{
		/// <summary>The name the game plays it by.</summary>
		public string Name = "";

		/// <summary>The name the artist gave it.</summary>
		public string ArtistName = "";

		/// <summary>Whether the game's unit views play it.</summary>
		public bool Played;

		/// <summary>How many frames it has.</summary>
		public int Frames;
	}

	/// <summary>What a preview read of a path, as data (the view words it): a picture (the first frame of the standing animation, else the first, cropped to what is drawn and flipped for a texture), the canvas size, the animations found, a PNG frame's folder, whether a folder holds no art, why it couldn't be read; for a mods folder the mods it holds, whether it is made yet and why it can't be used.</summary>
	public sealed class FilePreviewData
	{
		/// <summary>The path read.</summary>
		public string Path;

		/// <summary>Whether it is a folder.</summary>
		public bool IsFolder;

		/// <summary>What it is.</summary>
		public FileKind Kind;

		/// <summary>The picture shown, rows bottom to top (as a texture takes them), or null.</summary>
		public ArtImage Picture;

		/// <summary>The width of the canvas the picture came from, in pixels (0: none).</summary>
		public int CanvasWidth;

		/// <summary>The height of the canvas the picture came from, in pixels.</summary>
		public int CanvasHeight;

		/// <summary>The animations found, in the source's order.</summary>
		public readonly List<FilePreviewAnimation> Animations = new List<FilePreviewAnimation>();

		/// <summary>Krita, Aseprite and Photoshop files in a folder not read for the preview (past FilePreviews.ProgramFilesRead).</summary>
		public int Unread;

		/// <summary>For a PNG frame: the folder its art is read from, or null.</summary>
		public string FolderOf;

		/// <summary>For a PNG frame: the folder holding its folder when that one has more animations (to pick for all of them), or null.</summary>
		public string Wider;

		/// <summary>Whether a folder (or a frame's folder) holds no art at all.</summary>
		public bool NoArt;

		/// <summary>Why it couldn't be read, as the art module says it, or null.</summary>
		public ArtNote Problem;

		/// <summary>Why it couldn't be read, in the system's words, or null.</summary>
		public string Error;

		/// <summary>For a mods folder: the names of the mods it holds.</summary>
		public readonly List<string> Mods = new List<string>();

		/// <summary>For a mods folder: whether it isn't made yet (it is made on use).</summary>
		public bool NotMadeYet;

		/// <summary>For a mods folder: why it can't hold mods, in words, or null.</summary>
		public string Refusal;
	}

	/// <summary>How one use of the picker previews what is selected: reads it (off the main thread when Threaded), words it, and says whether it can't be picked.</summary>
	public interface IFilePreviewer
	{
		/// <summary>Whether Read may run off the main thread (it touches no Unity API and no StudioText).</summary>
		bool Threaded { get; }

		/// <summary>Reads what the preview shows of a path.</summary>
		FilePreviewData Read(string path, bool folder);

		/// <summary>The preview's lines in words, each with a theme colour role; on the main thread.</summary>
		List<(string text, string color)> Words(FilePreviewData data);

		/// <summary>Whether what was read can't be picked (the main button is then off).</summary>
		bool Refuses(FilePreviewData data);
	}

	/// <summary>Previews of art: a Krita, Aseprite or Photoshop file read as the workbench reads it (its first standing frame and its animations), a sprite sheet's PNG (its data file beside it) read as the sheet, another PNG picture with the animations of the folder it stands for, a folder's animations (its PNG frames by name, its Krita, Aseprite and Photoshop files read, up to FilePreviews.ProgramFilesRead of them).</summary>
	public sealed class ArtPreviewer : IFilePreviewer
	{
		/// <summary>Art is read off the main thread.</summary>
		public bool Threaded => true;

		/// <summary>Reads a file or folder of art; a read that fails is noted, never thrown.</summary>
		public FilePreviewData Read(string path, bool folder)
		{
			FilePreviewData data = new FilePreviewData { Path = path, IsFolder = folder, Kind = FileKinds.Of(path, folder) };
			try
			{
				if (folder)
				{
					Folder(data, path, true);
				}
				else if (data.Kind == FileKind.Krita || data.Kind == FileKind.Aseprite || data.Kind == FileKind.Photoshop)
				{
					ArtNotes notes = new ArtNotes();
					List<ArtAnimation> animations = data.Kind == FileKind.Krita ? KraReader.Read(path, notes) : data.Kind == FileKind.Aseprite ? AseReader.Read(path, notes) : PsdReader.Read(path, notes);
					Add(data, animations);
				}
				else if (data.Kind == FileKind.Png && ArtSources.SheetDataFor(path) != null)
				{
					Add(data, ArtSources.Find(path).SelectMany(part => part.Read(new ArtNotes())).ToList());
				}
				else if (data.Kind == FileKind.Png)
				{
					ArtImage image = ArtPng.Load(path);
					data.CanvasWidth = image.Width;
					data.CanvasHeight = image.Height;
					data.Picture = FilePreviews.Thumbnail(image);
					string parent = System.IO.Path.GetDirectoryName(path);
					data.FolderOf = parent;
					FilePreviewData around = new FilePreviewData();
					Folder(around, parent, false);
					data.Animations.AddRange(around.Animations);
					data.Unread = around.Unread;
					string above = System.IO.Path.GetDirectoryName(parent);
					if (!string.IsNullOrEmpty(above))
					{
						FilePreviewData wider = new FilePreviewData();
						Folder(wider, above, false);
						if (wider.Animations.Count > around.Animations.Count)
						{
							data.Wider = above;
						}
					}
				}
			}
			catch (ArtReadException exception)
			{
				data.Problem = exception.Note;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is InvalidDataException || exception is ArgumentException || exception is IndexOutOfRangeException || exception is OverflowException || exception is FormatException || exception is NotSupportedException)
			{
				data.Error = exception.Message;
			}
			List<FilePreviewAnimation> ordered = data.Animations.Select((a, at) => (a, at)).OrderBy(p => Rank(p.a)).ThenBy(p => p.at).Select(p => p.a).ToList();
			data.Animations.Clear();
			data.Animations.AddRange(ordered);
			return data;
		}

		/// <summary>Where an animation comes in the preview: the game's in the order it lists them (standing first), then the others.</summary>
		private static int Rank(FilePreviewAnimation animation)
		{
			int at = animation.Played ? Array.IndexOf(ArtAnimationNames.Played, animation.Name) : -1;
			return at < 0 ? ArtAnimationNames.Played.Length : at;
		}

		/// <summary>A folder's animations as the art source reads it: PNG parts by name and frame count, Krita, Aseprite and Photoshop files read when readFiles (the first few), the picture from the standing animation, else the first.</summary>
		private static void Folder(FilePreviewData data, string folder, bool readFiles)
		{
			List<ArtPart> parts = ArtSources.Find(folder);
			data.NoArt = parts.Count == 0;
			ArtImage standing = null;
			ArtImage first = null;
			int read = 0;
			foreach (ArtPart part in parts)
			{
				if (part is PngPart png)
				{
					string name = ArtAnimationNames.GameName(png.ArtistName, out bool played, out bool _);
					data.Animations.Add(new FilePreviewAnimation { Name = name, ArtistName = png.ArtistName, Played = played, Frames = png.Files.Count });
					if ((standing == null && name == "Stand") || first == null)
					{
						string firstFile = png.Files.OrderBy(f => System.IO.Path.GetFileName(f), Comparer<string>.Create(FileListing.NaturalCompare)).First();
						ArtImage image = SafeLoad(firstFile);
						if (image != null)
						{
							if (name == "Stand")
							{
								standing = image;
							}
							first = first ?? image;
						}
					}
					continue;
				}
				if (!readFiles || read >= FilePreviews.ProgramFilesRead)
				{
					data.Unread++;
					continue;
				}
				read++;
				try
				{
					List<ArtAnimation> animations = part.Read(new ArtNotes());
					foreach (ArtAnimation animation in animations)
					{
						data.Animations.Add(new FilePreviewAnimation { Name = animation.Name, ArtistName = animation.ArtistName, Played = animation.Played, Frames = animation.Frames.Count });
						if (animation.Frames.Count > 0)
						{
							if (standing == null && animation.Name == "Stand")
							{
								standing = animation.Frames[0];
							}
							first = first ?? animation.Frames[0];
						}
					}
				}
				catch (ArtReadException exception)
				{
					data.Problem = data.Problem ?? exception.Note;
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is InvalidDataException || exception is ArgumentException || exception is IndexOutOfRangeException || exception is OverflowException || exception is FormatException)
				{
					data.Error = data.Error ?? exception.Message;
				}
			}
			ArtImage shown = standing ?? first;
			if (shown != null)
			{
				data.CanvasWidth = shown.Width;
				data.CanvasHeight = shown.Height;
				data.Picture = FilePreviews.Thumbnail(shown);
			}
		}

		private static ArtImage SafeLoad(string file)
		{
			try
			{
				return ArtPng.Load(file);
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is InvalidDataException || exception is ArgumentException || exception is IndexOutOfRangeException || exception is ArtReadException)
			{
				return null;
			}
		}

		/// <summary>An art file's animations and its picture (the standing animation's first frame, else the first one's).</summary>
		private static void Add(FilePreviewData data, List<ArtAnimation> animations)
		{
			foreach (ArtAnimation animation in animations)
			{
				data.Animations.Add(new FilePreviewAnimation { Name = animation.Name, ArtistName = animation.ArtistName, Played = animation.Played, Frames = animation.Frames.Count });
			}
			ArtAnimation shown = animations.FirstOrDefault(a => a.Name == "Stand" && a.Frames.Count > 0) ?? animations.FirstOrDefault(a => a.Frames.Count > 0);
			if (shown != null)
			{
				data.CanvasWidth = shown.CanvasWidth > 0 ? shown.CanvasWidth : shown.Frames[0].Width;
				data.CanvasHeight = shown.CanvasHeight > 0 ? shown.CanvasHeight : shown.Frames[0].Height;
				data.Picture = FilePreviews.Thumbnail(shown.Frames[0]);
			}
			data.NoArt = animations.Count == 0;
		}

		/// <summary>The preview in words: what it is and its size, its animations (the game's in everyday words, others by the artist's name), a PNG frame's folder, no art, or why it couldn't be read.</summary>
		public List<(string text, string color)> Words(FilePreviewData data)
		{
			List<(string, string)> lines = new List<(string, string)>();
			lines.Add((data.IsFolder && data.Animations.Count > 0 ? StudioText.Plural("picker.kind.art_folder", data.Animations.Count) : FilePreviews.KindWords(data.Kind), "muted"));
			if (data.CanvasWidth > 0)
			{
				lines.Add((StudioText.Get("picker.preview.pixels", ("width", data.CanvasWidth), ("height", data.CanvasHeight)), "muted"));
			}
			if (data.FolderOf != null)
			{
				lines.Add((StudioText.Get("picker.preview.png_folder", ("folder", FilePaths.Name(data.FolderOf))), "text"));
			}
			if (data.Wider != null)
			{
				lines.Add((StudioText.Get("picker.preview.wider", ("folder", FilePaths.Name(data.Wider))), "text"));
			}
			List<FilePreviewAnimation> played = data.Animations.Where(a => a.Played).ToList();
			List<FilePreviewAnimation> others = data.Animations.Where(a => !a.Played).ToList();
			if (played.Count > 0)
			{
				lines.Add((StudioText.Get("picker.preview.animations", ("animations", StudioText.List(played.Select(a => ArtWords.Animation(a.Name)).Distinct()))), "text"));
			}
			if (others.Count > 0)
			{
				lines.Add((StudioText.Get("picker.preview.not_played", ("names", StudioText.List(others.Select(a => a.ArtistName).Distinct()))), "muted"));
			}
			if (data.Unread > 0)
			{
				lines.Add((StudioText.Plural("picker.preview.unread", data.Unread), "muted"));
			}
			if (data.IsFolder && data.NoArt && data.Problem == null && data.Error == null)
			{
				lines.Add((StudioText.Sentence(StudioText.Get("picker.preview.no_art")), "error"));
			}
			if (data.Problem != null)
			{
				lines.Add((StudioText.Sentence(ArtWords.Text(data.Problem)), "error"));
			}
			if (data.Error != null)
			{
				lines.Add((StudioText.Get("picker.preview.cant_read", ("why", data.Error)), "error"));
			}
			return lines;
		}

		/// <summary>A folder holding no art can't be picked as art.</summary>
		public bool Refuses(FilePreviewData data)
		{
			return data.IsFolder && data.NoArt;
		}
	}

	/// <summary>Previews of a mods folder: the mods it holds, that it isn't made yet, or why it can't hold mods (ModsFolders.Problem); read on the main thread (the program's places are Unity's).</summary>
	public sealed class ModsFolderPreviewer : IFilePreviewer
	{
		/// <summary>Read on the main thread.</summary>
		public bool Threaded => false;

		/// <summary>Reads what a folder holds as a mods folder.</summary>
		public FilePreviewData Read(string path, bool folder)
		{
			FilePreviewData data = new FilePreviewData { Path = path, IsFolder = true, Kind = FileKind.Folder };
			data.Refusal = ModsFolders.Problem(path);
			data.NotMadeYet = !Directory.Exists(path);
			if (!data.NotMadeYet && data.Refusal == null)
			{
				try
				{
					data.Mods.AddRange(StudioMods.In(path).Select(m => m.Name));
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
					data.Error = exception.Message;
				}
			}
			return data;
		}

		/// <summary>The mods it holds, none yet, not made yet, or why it can't be used.</summary>
		public List<(string text, string color)> Words(FilePreviewData data)
		{
			List<(string, string)> lines = new List<(string, string)>();
			if (data.Refusal != null)
			{
				lines.Add((StudioText.Get("picker.preview.not_mods_folder", ("why", data.Refusal)), "error"));
				return lines;
			}
			if (data.NotMadeYet)
			{
				lines.Add((StudioText.Get("picker.preview.not_made_yet"), "text"));
				return lines;
			}
			if (data.Error != null)
			{
				lines.Add((StudioText.Get("picker.preview.cant_read", ("why", data.Error)), "error"));
				return lines;
			}
			lines.Add((data.Mods.Count == 0 ? StudioText.Get("picker.preview.no_mods") : StudioText.Plural("picker.preview.mods", data.Mods.Count, ("names", StudioText.List(data.Mods.Take(6)))), "text"));
			return lines;
		}

		/// <summary>A folder that can't hold mods can't be picked.</summary>
		public bool Refuses(FilePreviewData data)
		{
			return data.Refusal != null;
		}
	}

	/// <summary>Reads previews one at a time on a thread of its own (the latest asked for first; one asked for meanwhile replaces one not started), keeping the latest few by path and write time; Pump hands finished ones to the main thread. Previewers that aren't Threaded are read at once when asked.</summary>
	public sealed class FilePreviews : IDisposable
	{
		/// <summary>The most Krita, Aseprite and Photoshop files a folder's preview reads.</summary>
		public const int ProgramFilesRead = 6;

		/// <summary>The longest side of a preview's picture, in pixels (larger pictures are scaled down).</summary>
		public const int ThumbnailSide = 384;

		/// <summary>How many previews are kept.</summary>
		public const int Kept = 24;

		private readonly IFilePreviewer previewer;

		private readonly object gate = new object();

		private readonly Dictionary<string, FilePreviewData> cache = new Dictionary<string, FilePreviewData>();

		private readonly List<string> order = new List<string>();

		private readonly List<FilePreviewData> finished = new List<FilePreviewData>();

		private (string path, bool folder, string key)? waiting;

		private Thread worker;

		private bool disposed;

		/// <summary>Previews with a previewer.</summary>
		public FilePreviews(IFilePreviewer previewer)
		{
			this.previewer = previewer;
		}

		/// <summary>The preview of a path when it is known now (kept, or read at once), else null with its reading started (Pump gives it later).</summary>
		public FilePreviewData Ask(string path, bool folder)
		{
			if (previewer == null || string.IsNullOrEmpty(path))
			{
				return null;
			}
			string key = Key(path, folder);
			lock (gate)
			{
				if (cache.TryGetValue(key, out FilePreviewData known))
				{
					return known;
				}
			}
			if (!previewer.Threaded)
			{
				FilePreviewData data = previewer.Read(path, folder);
				Keep(key, data);
				return data;
			}
			lock (gate)
			{
				waiting = (path, folder, key);
				if (worker == null)
				{
					worker = new Thread(Work) { IsBackground = true, Name = "File picker previews" };
					worker.Start();
				}
				else
				{
					Monitor.PulseAll(gate);
				}
			}
			return null;
		}

		/// <summary>Previews finished since the last Pump.</summary>
		public List<FilePreviewData> Pump()
		{
			lock (gate)
			{
				List<FilePreviewData> done = new List<FilePreviewData>(finished);
				finished.Clear();
				return done;
			}
		}

		/// <summary>Waits until no preview is being read or waiting (tests), at most a time in milliseconds; whether it finished.</summary>
		public bool Wait(int milliseconds)
		{
			DateTime until = DateTime.UtcNow.AddMilliseconds(milliseconds);
			while (DateTime.UtcNow < until)
			{
				lock (gate)
				{
					if (waiting == null && !reading)
					{
						return true;
					}
				}
				Thread.Sleep(10);
			}
			return false;
		}

		private bool reading;

		private void Work()
		{
			while (true)
			{
				(string path, bool folder, string key) job;
				lock (gate)
				{
					while (waiting == null && !disposed)
					{
						Monitor.Wait(gate);
					}
					if (disposed)
					{
						return;
					}
					job = waiting.Value;
					waiting = null;
					reading = true;
				}
				FilePreviewData data;
				try
				{
					data = previewer.Read(job.path, job.folder);
				}
				catch (Exception exception)
				{
					data = new FilePreviewData { Path = job.path, IsFolder = job.folder, Kind = FileKinds.Of(job.path, job.folder), Error = exception.Message };
				}
				Keep(job.key, data);
				lock (gate)
				{
					finished.Add(data);
					reading = false;
				}
			}
		}

		private void Keep(string key, FilePreviewData data)
		{
			lock (gate)
			{
				cache[key] = data;
				order.Remove(key);
				order.Add(key);
				while (order.Count > Kept)
				{
					cache.Remove(order[0]);
					order.RemoveAt(0);
				}
			}
		}

		/// <summary>Stops the thread (a preview being read is let go).</summary>
		public void Dispose()
		{
			lock (gate)
			{
				disposed = true;
				Monitor.PulseAll(gate);
			}
		}

		/// <summary>What tells previews apart: the path, folder or not, and its last write time.</summary>
		private static string Key(string path, bool folder)
		{
			long ticks = 0;
			try
			{
				ticks = folder ? Directory.GetLastWriteTimeUtc(path).Ticks : File.GetLastWriteTimeUtc(path).Ticks;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException)
			{
			}
			return (folder ? "d|" : "f|") + path + "|" + ticks;
		}

		/// <summary>A picture made ready to show: cropped to what is drawn (with a little room), scaled down to ThumbnailSide by whole steps when larger, its rows turned bottom to top for a texture.</summary>
		public static ArtImage Thumbnail(ArtImage image)
		{
			ArtRect bounds = image.OpaqueBounds();
			if (bounds.IsEmpty)
			{
				bounds = new ArtRect(0, 0, image.Width, image.Height);
			}
			int room = Math.Max(2, Math.Max(bounds.Width, bounds.Height) / 16);
			ArtRect crop = new ArtRect(bounds.X - room, bounds.Y - room, bounds.Width + room * 2, bounds.Height + room * 2).Intersect(new ArtRect(0, 0, image.Width, image.Height));
			ArtImage cropped = image.Crop(crop);
			int step = Math.Max(1, (int)Math.Ceiling(Math.Max(cropped.Width, cropped.Height) / (double)ThumbnailSide));
			int width = Math.Max(1, cropped.Width / step);
			int height = Math.Max(1, cropped.Height / step);
			ArtImage shown = new ArtImage(width, height);
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int r = 0, g = 0, b = 0, a = 0, n = 0;
					for (int sy = y * step; sy < Math.Min(cropped.Height, (y + 1) * step); sy++)
					{
						for (int sx = x * step; sx < Math.Min(cropped.Width, (x + 1) * step); sx++)
						{
							int at = (sy * cropped.Width + sx) * 4;
							int alpha = cropped.Rgba[at + 3];
							r += cropped.Rgba[at] * alpha;
							g += cropped.Rgba[at + 1] * alpha;
							b += cropped.Rgba[at + 2] * alpha;
							a += alpha;
							n++;
						}
					}
					int to = ((height - 1 - y) * width + x) * 4;
					if (a > 0)
					{
						shown.Rgba[to] = (byte)(r / a);
						shown.Rgba[to + 1] = (byte)(g / a);
						shown.Rgba[to + 2] = (byte)(b / a);
					}
					shown.Rgba[to + 3] = (byte)(a / Math.Max(1, n));
				}
			}
			return shown;
		}

		/// <summary>What a kind of file is, in words.</summary>
		public static string KindWords(FileKind kind)
		{
			switch (kind)
			{
				case FileKind.Folder: return StudioText.Get("picker.kind.folder");
				case FileKind.Krita: return StudioText.Get("picker.kind.krita");
				case FileKind.Aseprite: return StudioText.Get("picker.kind.aseprite");
				case FileKind.Photoshop: return StudioText.Get("picker.kind.photoshop");
				case FileKind.Png: return StudioText.Get("picker.kind.png");
				case FileKind.Picture: return StudioText.Get("picker.kind.picture");
				default: return StudioText.Get("picker.kind.file");
			}
		}
	}
}
