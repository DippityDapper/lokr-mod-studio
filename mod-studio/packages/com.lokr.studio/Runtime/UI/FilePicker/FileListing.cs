using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio
{
	/// <summary>What a file or folder is, as the picker shows it (its icon and words).</summary>
	public enum FileKind
	{
		Folder,
		Krita,
		Aseprite,
		Photoshop,
		Png,
		Picture,
		File
	}

	/// <summary>Kinds of files by their extension, and the theme's icon and colour for each.</summary>
	public static class FileKinds
	{
		private static readonly string[] Pictures = { ".jpg", ".jpeg", ".gif", ".bmp", ".tga", ".webp" };

		/// <summary>What a path is: a folder, a Krita file, an Aseprite file, a Photoshop file, a PNG, another picture, or another file.</summary>
		public static FileKind Of(string path, bool folder)
		{
			if (folder)
			{
				return FileKind.Folder;
			}
			string extension = Path.GetExtension(path).ToLowerInvariant();
			if (extension == Lokr.Studio.Art.Krita.KraReader.Extension)
			{
				return FileKind.Krita;
			}
			if (Array.IndexOf(ArtSources.AsepriteExtensions, extension) >= 0)
			{
				return FileKind.Aseprite;
			}
			if (Array.IndexOf(ArtSources.PhotoshopExtensions, extension) >= 0)
			{
				return FileKind.Photoshop;
			}
			if (extension == Lokr.Studio.Art.Png.PngFramesReader.Extension)
			{
				return FileKind.Png;
			}
			return Array.IndexOf(Pictures, extension) >= 0 ? FileKind.Picture : FileKind.File;
		}

		/// <summary>The theme's sprite role of a kind's icon.</summary>
		public static string Icon(FileKind kind)
		{
			switch (kind)
			{
				case FileKind.Folder: return "icon_folder";
				case FileKind.Krita: return "icon_krita";
				case FileKind.Aseprite: return "icon_aseprite";
				case FileKind.Photoshop:
				case FileKind.Png:
				case FileKind.Picture: return "icon_picture";
				default: return "icon_file";
			}
		}

		/// <summary>The theme's colour role of a kind's icon.</summary>
		public static string Color(FileKind kind)
		{
			switch (kind)
			{
				case FileKind.Folder: return "iconFolder";
				case FileKind.Krita: return "iconKrita";
				case FileKind.Aseprite: return "iconAseprite";
				case FileKind.Photoshop:
				case FileKind.Png:
				case FileKind.Picture: return "iconPicture";
				default: return "iconFile";
			}
		}
	}

	/// <summary>Paths as the picker handles them: full, without a separator at the end (but a drive's or the root's), compared as the system does, and typed text (~ for home, relative to the folder shown) made full.</summary>
	public static class FilePaths
	{
		/// <summary>Whether paths ignore case here (Windows).</summary>
		public static bool IgnoreCase = Path.DirectorySeparatorChar == '\\';

		/// <summary>A path made full, without a separator at its end unless it is a root; the path itself when it can't be made full.</summary>
		public static string Full(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return path;
			}
			string full;
			try
			{
				full = Path.GetFullPath(path);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException || exception is System.Security.SecurityException)
			{
				return path;
			}
			string root = Path.GetPathRoot(full);
			while (full.Length > (root?.Length ?? 0) && (full.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) || full.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal)))
			{
				full = full.Substring(0, full.Length - 1);
			}
			return full;
		}

		/// <summary>Whether two paths name the same place.</summary>
		public static bool Same(string a, string b)
		{
			if (a == null || b == null)
			{
				return a == b;
			}
			return string.Equals(Full(a), Full(b), IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
		}

		/// <summary>A folder's path as the path bar shows it: full, with a separator at its end, so what is typed after it names something inside.</summary>
		public static string Shown(string folder)
		{
			string full = Full(folder);
			return full.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ? full : full + Path.DirectorySeparatorChar;
		}

		/// <summary>Typed text made a full path: ~ for the home folder, a relative path inside the folder shown; null when it isn't a path this system can use.</summary>
		public static string Resolve(string typed, string folder, string home)
		{
			if (string.IsNullOrWhiteSpace(typed))
			{
				return null;
			}
			string text = typed.Trim();
			if (text == "~" || text.StartsWith("~/", StringComparison.Ordinal) || text.StartsWith("~\\", StringComparison.Ordinal))
			{
				text = home + text.Substring(1);
			}
			try
			{
				string combined = Path.IsPathRooted(text) ? text : Path.Combine(folder, text);
				string full = Path.GetFullPath(combined);
				bool trailing = text.EndsWith("/", StringComparison.Ordinal) || text.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal);
				return trailing ? Shown(full) : full;
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException || exception is System.Security.SecurityException)
			{
				return null;
			}
		}

		/// <summary>A path typed or pasted into a path field made full: spaces and quotes round it dropped, a file:// address read, ~ for the home folder; a relative path is looked for in the mod's folder (when given), then the home folder, then from the top (its leading / left out), the first that is there taken, else it is taken as inside the home folder (never inside the program's own folder); null when nothing is typed, the text as typed when it can't be a path.</summary>
		public static string Typed(string typed, string modFolder = null, string home = null)
		{
			string text = Unquoted(typed);
			if (text.Length == 0)
			{
				return null;
			}
			try
			{
				return Resolved(text, modFolder, string.IsNullOrEmpty(home) ? FilePicker.Home() : home);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException || exception is System.Security.SecurityException)
			{
				return text;
			}
		}

		/// <summary>Typed's work on text already unquoted (throws as Path.GetFullPath does on text that can't be a path).</summary>
		private static string Resolved(string text, string modFolder, string home)
		{
			if (text.StartsWith("file://", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(text, UriKind.Absolute, out Uri address) && address.IsFile)
			{
				text = address.LocalPath;
			}
			if (text == "~" || text.StartsWith("~/", StringComparison.Ordinal) || text.StartsWith("~\\", StringComparison.Ordinal))
			{
				text = home + text.Substring(1);
			}
			if (Path.IsPathRooted(text))
			{
				return Path.GetFullPath(text);
			}
			List<string> bases = new List<string>();
			if (!string.IsNullOrEmpty(modFolder))
			{
				bases.Add(modFolder);
			}
			bases.Add(home);
			bases.Add(Path.GetPathRoot(Path.GetFullPath(home)));
			foreach (string from in bases)
			{
				string full = Path.GetFullPath(Path.Combine(from, text));
				if (File.Exists(full) || Directory.Exists(full))
				{
					return full;
				}
			}
			return Path.GetFullPath(Path.Combine(home, text));
		}

		/// <summary>Typed text without the spaces and quotes round it (a path copied from a file manager or a terminal), or "".</summary>
		public static string Unquoted(string typed)
		{
			return (typed ?? "").Trim().Trim('"', '\'').Trim();
		}

		/// <summary>A folder's parent, or null at a root.</summary>
		public static string Parent(string folder)
		{
			try
			{
				return Directory.GetParent(Full(folder))?.FullName;
			}
			catch (Exception exception) when (exception is ArgumentException || exception is IOException || exception is System.Security.SecurityException)
			{
				return null;
			}
		}

		/// <summary>A path's last part as the picker names it (a root as itself).</summary>
		public static string Name(string path)
		{
			string full = Full(path);
			string name = Path.GetFileName(full);
			return string.IsNullOrEmpty(name) ? full : name;
		}
	}

	/// <summary>A file or folder in a folder's listing.</summary>
	public sealed class FileEntry
	{
		/// <summary>Its full path.</summary>
		public string Path;

		/// <summary>Its name.</summary>
		public string Name;

		/// <summary>Whether it is a folder.</summary>
		public bool IsFolder;

		/// <summary>What it is.</summary>
		public FileKind Kind;

		/// <summary>Its size in bytes (0 for a folder).</summary>
		public long Size;

		/// <summary>When it was last written, local time.</summary>
		public DateTime Modified;

		/// <summary>Whether the system hides it (a name starting with a dot, or hidden on Windows).</summary>
		public bool Hidden;
	}

	/// <summary>What a folder holds as the picker lists it: its folders, then the files the use takes, each sorted by name as people count (frame2 before frame10); hidden ones left out unless asked for; how many other files and hidden ones were left out; why it couldn't be read.</summary>
	public sealed class FileListing
	{
		/// <summary>The most entries listed (a folder holding more says how many weren't shown).</summary>
		public const int Most = 1000;

		/// <summary>The folder listed.</summary>
		public string Folder;

		/// <summary>What is shown, folders first.</summary>
		public readonly List<FileEntry> Entries = new List<FileEntry>();

		/// <summary>Files the use doesn't take, not shown.</summary>
		public int Others;

		/// <summary>Hidden files and folders, not shown.</summary>
		public int Hidden;

		/// <summary>Entries past Most, not shown.</summary>
		public int Cut;

		/// <summary>Why the folder couldn't be read (the system's words), or null.</summary>
		public string Error;

		/// <summary>Lists a folder for a use: folders always, files only when the use takes files and their extension; hidden ones when showHidden.</summary>
		public static FileListing Read(string folder, FileUse use, bool showHidden)
		{
			FileListing listing = new FileListing { Folder = folder };
			List<FileEntry> folders = new List<FileEntry>();
			List<FileEntry> files = new List<FileEntry>();
			try
			{
				DirectoryInfo info = new DirectoryInfo(folder);
				foreach (FileSystemInfo item in info.EnumerateFileSystemInfos())
				{
					bool isFolder = (item.Attributes & FileAttributes.Directory) != 0;
					bool hidden = IsHidden(item);
					if (hidden && !showHidden)
					{
						listing.Hidden++;
						continue;
					}
					if (!isFolder && (!use.TakesFiles || !use.Matches(item.Name)))
					{
						listing.Others++;
						continue;
					}
					FileEntry entry = new FileEntry { Path = item.FullName, Name = item.Name, IsFolder = isFolder, Kind = FileKinds.Of(item.Name, isFolder), Hidden = hidden };
					try
					{
						entry.Modified = item.LastWriteTime;
						entry.Size = isFolder ? 0 : ((FileInfo)item).Length;
					}
					catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
					{
					}
					(isFolder ? folders : files).Add(entry);
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is System.Security.SecurityException || exception is ArgumentException)
			{
				listing.Error = exception.Message;
			}
			folders.Sort((a, b) => NaturalCompare(a.Name, b.Name));
			files.Sort((a, b) => NaturalCompare(a.Name, b.Name));
			listing.Entries.AddRange(folders.Concat(files).Take(Most));
			listing.Cut = Math.Max(0, folders.Count + files.Count - Most);
			return listing;
		}

		/// <summary>Whether the system hides an entry: a name starting with a dot, or Windows' hidden or system attribute.</summary>
		public static bool IsHidden(FileSystemInfo item)
		{
			if (item.Name.StartsWith(".", StringComparison.Ordinal))
			{
				return true;
			}
			return Path.DirectorySeparatorChar == '\\' && (item.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0;
		}

		/// <summary>Compares names as people count: case ignored, runs of digits by their number (walk2 before walk10), then by the names' own order.</summary>
		public static int NaturalCompare(string a, string b)
		{
			int i = 0;
			int j = 0;
			while (i < a.Length && j < b.Length)
			{
				if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
				{
					int si = i;
					int sj = j;
					while (i < a.Length && char.IsDigit(a[i]))
					{
						i++;
					}
					while (j < b.Length && char.IsDigit(b[j]))
					{
						j++;
					}
					string na = a.Substring(si, i - si).TrimStart('0');
					string nb = b.Substring(sj, j - sj).TrimStart('0');
					if (na.Length != nb.Length)
					{
						return na.Length.CompareTo(nb.Length);
					}
					int digits = string.CompareOrdinal(na, nb);
					if (digits != 0)
					{
						return digits;
					}
					continue;
				}
				int letters = char.ToLowerInvariant(a[i]).CompareTo(char.ToLowerInvariant(b[j]));
				if (letters != 0)
				{
					return letters;
				}
				i++;
				j++;
			}
			int left = (a.Length - i).CompareTo(b.Length - j);
			return left != 0 ? left : string.CompareOrdinal(a, b);
		}
	}
}
