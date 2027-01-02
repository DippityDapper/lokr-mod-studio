using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio
{
	/// <summary>What a use of the file picker may pick: a file, a folder, or either.</summary>
	public enum FilePickKind
	{
		File,
		Folder,
		FileOrFolder
	}

	/// <summary>What one place in the program asks the file picker for: its id (the last folder is remembered per id), its title, files or folders, the extensions it takes, what its filter says, where it starts, the mod worked on, and how a pick is previewed and checked. Texts come from StudioText.</summary>
	public sealed class FileUse
	{
		/// <summary>The art use's id.</summary>
		public const string ArtId = "art";

		/// <summary>The mods folder use's id.</summary>
		public const string ModsFolderId = "mods-folder";

		/// <summary>What the picker remembers its last folder by.</summary>
		public string Id = "";

		/// <summary>The picker's title.</summary>
		public string Title = "";

		/// <summary>Files, folders or either.</summary>
		public FilePickKind Kind = FilePickKind.File;

		/// <summary>The extensions a file may have, lower case with their dot (none: any file).</summary>
		public IReadOnlyList<string> Extensions = new string[0];

		/// <summary>What the filter shows, in words (the picker's foot line).</summary>
		public string FilterWords = "";

		/// <summary>The filter's name in a system file picker.</summary>
		public string FilterName = "";

		/// <summary>A file or folder to start at (a file is selected in its folder), or null.</summary>
		public string Start;

		/// <summary>The folder to start at when nothing was picked for this use before, or null (the home folder).</summary>
		public string Default;

		/// <summary>The mod worked on (a place on the left), or null.</summary>
		public string ModFolder;

		/// <summary>Whether a PNG frame picked stands for its folder (art: frames are read by their folder; a sprite sheet's PNG stands for itself).</summary>
		public bool PngMeansFolder;

		/// <summary>Whether a folder not made yet may be picked (typed into the path bar): it is made on use.</summary>
		public bool AllowNew;

		/// <summary>Reads what the preview shows of a path (null: names and sizes only).</summary>
		public IFilePreviewer Previewer;

		/// <summary>Whether its previews show pictures (art), so the preview keeps room for one.</summary>
		public bool Pictures;

		/// <summary>How the foot line says a number of files this use doesn't take, left out of the list.</summary>
		public Func<int, string> OthersWords = count => StudioText.Plural("picker.foot.files", count);

		/// <summary>Whether a folder may be picked.</summary>
		public bool TakesFolders => Kind != FilePickKind.File;

		/// <summary>Whether a file may be picked.</summary>
		public bool TakesFiles => Kind != FilePickKind.Folder;

		/// <summary>Whether a file's extension is one this use takes (any when it names none).</summary>
		public bool Matches(string path)
		{
			if (Extensions.Count == 0)
			{
				return true;
			}
			string extension = Path.GetExtension(path).ToLowerInvariant();
			return Extensions.Contains(extension);
		}

		/// <summary>What picking this path hands back: a folder or a file the use takes as it is, a PNG frame its folder when PngMeansFolder (a sprite sheet's PNG, a data file beside it naming it, itself: ArtSources.SheetDataFor); null when it can't be picked.</summary>
		public string Result(string path, bool folder)
		{
			if (string.IsNullOrEmpty(path))
			{
				return null;
			}
			if (folder)
			{
				return TakesFolders ? path : null;
			}
			if (!TakesFiles || !Matches(path))
			{
				return null;
			}
			if (PngMeansFolder && TakesFolders && FileKinds.Of(path, false) == FileKind.Png && ArtSources.SheetDataFor(path) == null)
			{
				return Path.GetDirectoryName(path);
			}
			return path;
		}

		/// <summary>The same use picking only folders (a system picker shows files or folders, not both: its Pick a folder).</summary>
		public FileUse FoldersOnly()
		{
			FileUse folders = (FileUse)MemberwiseClone();
			folders.Kind = FilePickKind.Folder;
			return folders;
		}

		/// <summary>Where the picker opens: Start's folder (or Start, a folder), else the folder last used for this id, else Default, else home; each only when it is there.</summary>
		public string StartFolder(string lastUsed, string home)
		{
			foreach (string candidate in new[] { StartAsFolder(), lastUsed, Default, home })
			{
				if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
				{
					return FilePaths.Full(candidate);
				}
			}
			return FilePaths.Full(home);
		}

		/// <summary>The file Start names inside the start folder, to select it, or null.</summary>
		public string StartFile()
		{
			string full = StartFull();
			return full != null && File.Exists(full) ? FilePaths.Full(full) : null;
		}

		private string StartAsFolder()
		{
			string full = StartFull();
			return full == null ? null : Directory.Exists(full) ? full : Path.GetDirectoryName(full);
		}

		/// <summary>Start as a path field takes it (FilePaths.Typed, relative to the mod), or null when it is empty or can't be a path.</summary>
		private string StartFull()
		{
			try
			{
				return FilePaths.Typed(Start, ModFolder);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException || exception is System.Security.SecurityException)
			{
				return null;
			}
		}

		/// <summary>The modder's own art: a Krita, Aseprite or Photoshop file, or a folder of them or of PNG frames (a frame picked stands for its folder), starting at the art used now, else the mod's source folder, previewed with its first frame and animations.</summary>
		public static FileUse Art(string modRoot, string current)
		{
			string source = string.IsNullOrEmpty(modRoot) ? null : Path.Combine(modRoot, Ironhide.Legends.Model.Content.ModFolders.Source);
			return new FileUse
			{
				Id = ArtId,
				Title = StudioText.Get("picker.art.title"),
				Kind = FilePickKind.FileOrFolder,
				Extensions = ArtExtensions,
				FilterWords = StudioText.Get("picker.filter.art", ("extensions", StudioText.List(ArtExtensions))),
				FilterName = StudioText.Get("picker.filter.art_name"),
				Start = string.IsNullOrWhiteSpace(current) ? null : current,
				Default = source != null && Directory.Exists(source) ? source : null,
				ModFolder = modRoot,
				PngMeansFolder = true,
				Previewer = new ArtPreviewer(),
				Pictures = true,
				OthersWords = count => StudioText.Plural("picker.foot.not_art", count)
			};
		}

		/// <summary>The extensions art comes in: Krita's, Aseprite's, Photoshop's and PNG frames.</summary>
		public static readonly IReadOnlyList<string> ArtExtensions = new[] { Lokr.Studio.Art.Krita.KraReader.Extension }.Concat(ArtSources.AsepriteExtensions).Concat(ArtSources.PhotoshopExtensions).Concat(new[] { Lokr.Studio.Art.Png.PngFramesReader.Extension }).ToList();

		/// <summary>The art picture use's id.</summary>
		public const string ArtPictureId = "art-picture";

		/// <summary>One picture of the modder's own art (a hero's portrait): a PNG, or a Krita, Aseprite or Photoshop file (its first frame), never a folder, starting at the one used now, else the mod's source folder, previewed with its first frame.</summary>
		public static FileUse ArtPicture(string modRoot, string current)
		{
			string source = string.IsNullOrEmpty(modRoot) ? null : Path.Combine(modRoot, Ironhide.Legends.Model.Content.ModFolders.Source);
			return new FileUse
			{
				Id = ArtPictureId,
				Title = StudioText.Get("picker.picture.title"),
				Kind = FilePickKind.File,
				Extensions = ArtExtensions,
				FilterWords = StudioText.Get("picker.filter.art_files", ("extensions", StudioText.List(ArtExtensions))),
				FilterName = StudioText.Get("picker.filter.art_name"),
				Start = string.IsNullOrWhiteSpace(current) ? null : current,
				Default = source != null && Directory.Exists(source) ? source : null,
				ModFolder = modRoot,
				Previewer = new ArtPreviewer(),
				Pictures = true,
				OthersWords = count => StudioText.Plural("picker.foot.not_art", count)
			};
		}

		/// <summary>The atlas picture use's id.</summary>
		public const string AtlasPictureId = "atlas-picture";

		/// <summary>A picture for an atlas (a polaroid's, one of its parts), still or animated: a PNG (a still), an Aseprite, Krita or Photoshop file (its first animation), or a folder of PNG frames.</summary>
		public static FileUse AtlasPicture(string modRoot, string current)
		{
			string source = string.IsNullOrEmpty(modRoot) ? null : Path.Combine(modRoot, Ironhide.Legends.Model.Content.ModFolders.Source);
			return new FileUse
			{
				Id = AtlasPictureId,
				Title = StudioText.Get("picker.atlas_picture.title"),
				Kind = FilePickKind.FileOrFolder,
				Extensions = ArtExtensions,
				FilterWords = StudioText.Get("picker.filter.art", ("extensions", StudioText.List(ArtExtensions))),
				FilterName = StudioText.Get("picker.filter.art_name"),
				Start = string.IsNullOrWhiteSpace(current) ? null : current,
				Default = source != null && Directory.Exists(source) ? source : null,
				ModFolder = modRoot,
				Previewer = new ArtPreviewer(),
				Pictures = true,
				OthersWords = count => StudioText.Plural("picker.foot.not_art", count)
			};
		}

		/// <summary>The picture use's id.</summary>
		public const string PictureId = "picture";

		/// <summary>The extensions a picture of the modder's own comes in (a particle effect's): PNG and JPEG.</summary>
		public static readonly IReadOnlyList<string> PictureExtensions = new[] { ".png", ".jpg", ".jpeg" };

		/// <summary>A picture of the modder's own (a PNG or JPEG file, as a particle effect's picture), starting at the one used now, else the mod's source folder.</summary>
		public static FileUse Picture(string modRoot, string current)
		{
			string source = string.IsNullOrEmpty(modRoot) ? null : Path.Combine(modRoot, Ironhide.Legends.Model.Content.ModFolders.Source);
			return new FileUse
			{
				Id = PictureId,
				Title = StudioText.Get("picker.picture.title"),
				Kind = FilePickKind.File,
				Extensions = PictureExtensions,
				FilterWords = StudioText.Get("picker.filter.picture", ("extensions", StudioText.List(PictureExtensions))),
				FilterName = StudioText.Get("picker.filter.picture_name"),
				Start = string.IsNullOrWhiteSpace(current) ? null : current,
				Default = source != null && Directory.Exists(source) ? source : null,
				ModFolder = modRoot,
				OthersWords = count => StudioText.Plural("picker.foot.not_picture", count)
			};
		}

		/// <summary>The sprite sheet use's id.</summary>
		public const string SheetId = "sheet";

		/// <summary>A particle layer's sprite sheet: a PNG or JPEG of frames in rows and columns, or a folder of separate PNG frames, starting at the one used now, else the mod's source folder.</summary>
		public static FileUse Sheet(string modRoot, string current)
		{
			FileUse sheet = Picture(modRoot, current);
			sheet.Id = SheetId;
			sheet.Title = StudioText.Get("picker.sheet.title");
			sheet.Kind = FilePickKind.FileOrFolder;
			return sheet;
		}

		/// <summary>The folder mods are kept in: folders only, one not made yet allowed (typed), starting at the one used now, else Documents, previewed with the mods it holds or why it can't be used.</summary>
		public static FileUse ModsFolder(string current, string documents)
		{
			return new FileUse
			{
				Id = ModsFolderId,
				Title = StudioText.Get("picker.mods.title"),
				Kind = FilePickKind.Folder,
				FilterWords = StudioText.Get("picker.filter.folders"),
				FilterName = StudioText.Get("picker.filter.folders"),
				Start = string.IsNullOrWhiteSpace(current) ? null : current,
				Default = documents,
				AllowNew = true,
				Previewer = new ModsFolderPreviewer()
			};
		}
	}
}
