using System;
using System.Collections.Generic;
using System.IO;
using Lokr.Studio.Art.Aseprite;
using Lokr.Studio.Art.Krita;
using Lokr.Studio.Art.Photoshop;
using Lokr.Studio.Art.Png;
using Lokr.Studio.Art.Sheets;

namespace Lokr.Studio.Art
{
	/// <summary>One piece of a source read at once: a .kra file, an Aseprite file, a Photoshop file, a folder of PNG frames, or loose PNG frames sharing a name. A new art program is a new part (and its files recognised in ArtSources.Find).</summary>
	public abstract class ArtPart
	{
		/// <summary>What tells it apart from the source's other parts (its file or folder, and a frame name for loose frames).</summary>
		public string Key = "";
		/// <summary>The files it reads, in order.</summary>
		public readonly List<string> Files = new List<string>();
		/// <summary>Whether it reads every animation it may hold, those left out unless set to play as something too (a Photoshop file's groups not named after an animation: ArtAnimationRoles), as a unit's importer does; off, only those its names make animations.</summary>
		public bool AllAnimations;
		/// <summary>The choices it is read with, as one text (a sheet's cut and animations typed, a pack of poses'), so a reading kept is read again once they change.</summary>
		public string Settings = "";

		/// <summary>Reads its animations, adding what it met to notes; throws ArtReadException when a file can't be read (a file still being saved reads as broken).</summary>
		public abstract List<ArtAnimation> Read(ArtNotes notes);
	}

	/// <summary>A .kra file: one animation, or one per storyboard scene (KraReader).</summary>
	public sealed class KritaPart : ArtPart
	{
		/// <summary>Reads the file's animations.</summary>
		public override List<ArtAnimation> Read(ArtNotes notes)
		{
			return KraReader.Read(Files[0], notes);
		}
	}

	/// <summary>PNG frames of one animation: a folder of them (named after the folder) or loose frames sharing a name (PngFramesReader).</summary>
	public sealed class PngPart : ArtPart
	{
		/// <summary>The animation's name as the artist gave it (the folder's or the frames' shared name).</summary>
		public string ArtistName = "";
		/// <summary>The folder or first file notes name it by.</summary>
		public string Source = "";

		/// <summary>Reads the frames in play order.</summary>
		public override List<ArtAnimation> Read(ArtNotes notes)
		{
			List<PngFrameFile> frames = new List<PngFrameFile>();
			foreach (string f in Files)
				frames.Add(PngFramesReader.Frame(f));
			string name = Path.GetFileName(Source.TrimEnd(Path.DirectorySeparatorChar));
			List<PngFrameFile> ordered = PngFramesReader.Order(frames, ArtAnimationNames.GameName(ArtistName), name, notes);
			return new List<ArtAnimation> { PngFramesReader.Read(Source, ArtistName, ordered, notes) };
		}
	}

	/// <summary>An Aseprite file (.aseprite, .ase): one animation per tag, or one named after the file (AseReader).</summary>
	public sealed class AsepritePart : ArtPart
	{
		/// <summary>Reads the file's animations.</summary>
		public override List<ArtAnimation> Read(ArtNotes notes)
		{
			return AseReader.Read(Files[0], notes);
		}
	}

	/// <summary>A Photoshop file (.psd, .psb): one animation per group named after one, or a still named after the file (PsdReader).</summary>
	public sealed class PhotoshopPart : ArtPart
	{
		/// <summary>Reads the file's animations.</summary>
		public override List<ArtAnimation> Read(ArtNotes notes)
		{
			return PsdReader.Read(Files[0], notes, AllAnimations);
		}
	}

	/// <summary>A sprite sheet: a sheet's data file (Aseprite's, TexturePacker's) and its picture, or a plain PNG cut by a grid (SheetReader).</summary>
	public sealed class SheetPart : ArtPart
	{
		/// <summary>How it is cut and its animations typed, or null.</summary>
		public SheetChoice Choice;

		/// <summary>Reads the sheet's animations.</summary>
		public override List<ArtAnimation> Read(ArtNotes notes)
		{
			return SheetReader.Read(Files[0], Choice, notes);
		}
	}

	/// <summary>A folder's loose PNG files read as a pack of named poses (PngFramesReader.ReadPoses).</summary>
	public sealed class PosePart : ArtPart
	{
		/// <summary>The folder.</summary>
		public string Source = "";
		/// <summary>The animations typed from the poses, or none.</summary>
		public ArtPicks Picks = new ArtPicks();

		/// <summary>Reads the poses' animations.</summary>
		public override List<ArtAnimation> Read(ArtNotes notes)
		{
			return PngFramesReader.ReadPoses(Source, Files, Picks, notes);
		}
	}

	/// <summary>What a source (a file, or a folder of them) is made of: .kra files (one per animation, or storyboard scenes), folders of PNG frames (one per animation, the flipbook layout), loose numbered PNG frames (grouped by the name before their number), Aseprite files (one animation per tag, or one per file), Photoshop files (one animation per group named after one, or a still).</summary>
	public static class ArtSources
	{
		/// <summary>Aseprite's file extensions.</summary>
		public static readonly string[] AsepriteExtensions = AseReader.Extensions;
		/// <summary>Photoshop's file extensions.</summary>
		public static readonly string[] PhotoshopExtensions = PsdReader.Extensions;

		/// <summary>Whether a file is an art program's own (a .kra, Aseprite or Photoshop file), whose source the program keeps and watches, rather than PNG frames.</summary>
		public static bool IsProgramFile(string path)
		{
			string ext = Path.GetExtension(path).ToLowerInvariant();
			return ext == KraReader.Extension || Array.IndexOf(AsepriteExtensions, ext) >= 0 || Array.IndexOf(PhotoshopExtensions, ext) >= 0;
		}

		/// <summary>Whether a file is one a source is made of (not hidden, not an art program's backup or temporary file).</summary>
		public static bool IsArt(string path)
		{
			string name = Path.GetFileName(path);
			if (name.Length == 0 || name.StartsWith(".", StringComparison.Ordinal) || name.EndsWith("~", StringComparison.Ordinal))
				return false;
			string ext = Path.GetExtension(name).ToLowerInvariant();
			if (ext == SheetReader.DataExtension)
				return IsSheetData(path);
			return ext == KraReader.Extension || ext == PngFramesReader.Extension || Array.IndexOf(AsepriteExtensions, ext) >= 0 || Array.IndexOf(PhotoshopExtensions, ext) >= 0;
		}

		/// <summary>Whether a .json file is a sprite sheet's data, by its name: a PNG of its name beside it (hero.json and hero.png, as Aseprite and TexturePacker export them).</summary>
		public static bool IsSheetData(string path)
		{
			string png = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? "", Path.GetFileNameWithoutExtension(path) + PngFramesReader.Extension);
			return File.Exists(png);
		}

		/// <summary>The sheet data file beside a PNG (hero.json beside hero.png) that names it as its picture, or null.</summary>
		public static string SheetDataFor(string png)
		{
			string json = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(png)) ?? "", Path.GetFileNameWithoutExtension(png) + SheetReader.DataExtension);
			string image = File.Exists(json) ? SheetReader.ImageOf(json) : null;
			return image != null && string.Equals(Path.GetFullPath(image), Path.GetFullPath(png), StringComparison.Ordinal) ? json : null;
		}

		/// <summary>The files a source is made of now: the file itself, or a folder's art files and those in its folders one level down, in name order.</summary>
		public static List<string> Files(string source)
		{
			List<string> found = new List<string>();
			if (File.Exists(source))
			{
				string ext = Path.GetExtension(source).ToLowerInvariant();
				if (ext == SheetReader.DataExtension)
				{
					string image = SheetReader.ImageOf(source);
					if (image != null)
					{
						found.Add(Path.GetFullPath(source));
						if (File.Exists(image))
							found.Add(image);
					}
					return found;
				}
				if (IsArt(source))
					found.Add(Path.GetFullPath(source));
				string data = ext == PngFramesReader.Extension ? SheetDataFor(source) : null;
				if (data != null)
					found.Add(Path.GetFullPath(data));
				return found;
			}
			if (!Directory.Exists(source))
				return found;
			try
			{
				foreach (string f in Directory.GetFiles(source))
					if (IsArt(f))
						found.Add(Path.GetFullPath(f));
				foreach (string d in Directory.GetDirectories(source))
				{
					if (Path.GetFileName(d).StartsWith(".", StringComparison.Ordinal))
						continue;
					foreach (string f in Directory.GetFiles(d))
						if (IsArt(f) && Path.GetExtension(f).ToLowerInvariant() == PngFramesReader.Extension)
							found.Add(Path.GetFullPath(f));
				}
			}
			catch (IOException)
			{
			}
			catch (UnauthorizedAccessException)
			{
			}
			found.Sort(StringComparer.Ordinal);
			return found;
		}

		/// <summary>The parts a source is made of now, in order: .kra, Aseprite and Photoshop files, sprite sheets (a data file and its picture, or a PNG the choices cut by a grid), then PNG folders and loose PNG frames by name (loose frames that are only numbers are an animation named after the folder), or the loose PNG files as one pack of named poses when the choices say so.</summary>
		public static List<ArtPart> Find(string source, ArtReadChoices read = null)
		{
			List<ArtPart> parts = new List<ArtPart>();
			string root = Directory.Exists(source) ? Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar) : null;
			Dictionary<string, PngPart> png = new Dictionary<string, PngPart>(StringComparer.Ordinal);
			List<string> files = Files(source);
			HashSet<string> sheetImages = new HashSet<string>(StringComparer.Ordinal);
			foreach (string f in files)
				if (Path.GetExtension(f).ToLowerInvariant() == SheetReader.DataExtension)
				{
					string image = SheetReader.ImageOf(f);
					if (image != null)
						sheetImages.Add(Path.GetFullPath(image));
				}
			PosePart poses = null;
			foreach (string f in files)
			{
				string ext = Path.GetExtension(f).ToLowerInvariant();
				if (ext == SheetReader.DataExtension)
				{
					string image = SheetReader.ImageOf(f);
					if (image == null)
						continue;
					SheetChoice choice = read?.Sheet(f);
					SheetPart sheet = new SheetPart { Key = f, Choice = choice, Settings = choice?.Text ?? "" };
					sheet.Files.Add(f);
					if (File.Exists(image))
						sheet.Files.Add(Path.GetFullPath(image));
					parts.Add(sheet);
					continue;
				}
				if (ext == PngFramesReader.Extension && sheetImages.Contains(f))
					continue;
				if (ext == PngFramesReader.Extension && (root == null || Path.GetDirectoryName(f) == root) && read?.Sheet(f)?.Grid != null)
				{
					SheetChoice choice = read.Sheet(f);
					SheetPart sheet = new SheetPart { Key = f, Choice = choice, Settings = choice.Text };
					sheet.Files.Add(f);
					parts.Add(sheet);
					continue;
				}
				if (ext == PngFramesReader.Extension && root != null && Path.GetDirectoryName(f) == root && read != null && read.Poses)
				{
					if (poses == null)
					{
						poses = new PosePart { Key = root + "|poses", Source = root, Picks = read.PosePicks, Settings = read.PosesText };
						parts.Add(poses);
					}
					poses.Files.Add(f);
					continue;
				}
				if (ext == KraReader.Extension)
				{
					KritaPart k = new KritaPart { Key = f };
					k.Files.Add(f);
					parts.Add(k);
					continue;
				}
				if (Array.IndexOf(AsepriteExtensions, ext) >= 0)
				{
					AsepritePart a = new AsepritePart { Key = f };
					a.Files.Add(f);
					parts.Add(a);
					continue;
				}
				if (Array.IndexOf(PhotoshopExtensions, ext) >= 0)
				{
					PhotoshopPart p = new PhotoshopPart { Key = f };
					p.Files.Add(f);
					parts.Add(p);
					continue;
				}
				string dir = Path.GetDirectoryName(f);
				string key, artist, from;
				if (root != null && dir != root)
				{
					key = dir;
					artist = Path.GetFileName(dir);
					from = dir;
				}
				else
				{
					PngFrameFile frame = PngFramesReader.Frame(f);
					string group = frame.Prefix.ToLowerInvariant();
					key = f.Substring(0, f.Length - Path.GetFileName(f).Length) + "|" + group;
					artist = frame.Prefix.Length > 0 ? frame.Prefix : Path.GetFileName(dir);
					from = frame.Prefix.Length > 0 ? f : dir;
				}
				PngPart part;
				if (!png.TryGetValue(key, out part))
				{
					part = new PngPart { Key = key, ArtistName = artist, Source = from };
					png[key] = part;
				}
				part.Files.Add(f);
			}
			List<string> keys = new List<string>(png.Keys);
			keys.Sort(StringComparer.Ordinal);
			foreach (string k in keys)
				parts.Add(png[k]);
			return parts;
		}

		/// <summary>The files a source is made of now, each with its size and last write time (to the nanosecond where the system keeps it: ArtFileTimes), to tell when one changes.</summary>
		public static Dictionary<string, long[]> Stamps(string source)
		{
			Dictionary<string, long[]> stamps = new Dictionary<string, long[]>(StringComparer.Ordinal);
			foreach (string f in Files(source))
			{
				long size, ticks;
				if (ArtFileTimes.Get(f, out size, out ticks))
					stamps[f] = new[] { size, ticks };
			}
			return stamps;
		}
	}
}
