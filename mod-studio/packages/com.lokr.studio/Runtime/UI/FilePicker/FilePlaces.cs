using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Studio
{
	/// <summary>What a place on the picker's left is.</summary>
	public enum FilePlaceKind
	{
		Home,
		Desktop,
		Documents,
		Downloads,
		Pictures,
		ModsFolder,
		Mod,
		Recent,
		Drive,
		Computer
	}

	/// <summary>A place on the picker's left: what it is, its folder, and for a drive its label.</summary>
	public sealed class FilePlace
	{
		/// <summary>What it is.</summary>
		public FilePlaceKind Kind;

		/// <summary>Its folder, a full path.</summary>
		public string Folder;

		/// <summary>A drive's own label (its volume name), or null.</summary>
		public string Label;

		/// <summary>The theme's sprite role of its icon.</summary>
		public string Icon
		{
			get
			{
				switch (Kind)
				{
					case FilePlaceKind.Home: return "icon_home";
					case FilePlaceKind.Desktop: return "icon_desktop";
					case FilePlaceKind.Documents: return "icon_file";
					case FilePlaceKind.Downloads: return "icon_downloads";
					case FilePlaceKind.Pictures: return "icon_picture";
					case FilePlaceKind.ModsFolder: return "icon_mods";
					case FilePlaceKind.Mod: return "icon_folder";
					case FilePlaceKind.Recent: return "icon_recent";
					default: return "icon_drive";
				}
			}
		}
	}

	/// <summary>Where the places come from on a computer, so tests give their own: the home folder, the system, Linux's user-dirs.dirs text, the drives (Windows) or mounted drives (Linux), the mods folder in use, the mod worked on, the folders used lately.</summary>
	public sealed class FilePlacesSetup
	{
		/// <summary>The user's home folder.</summary>
		public string Home;

		/// <summary>Whether the computer runs Windows (its known folders and drives).</summary>
		public bool Windows;

		/// <summary>The text of Linux's ~/.config/user-dirs.dirs (XDG_DESKTOP_DIR="$HOME/Desktop" ...), or null.</summary>
		public string UserDirs;

		/// <summary>Windows' known folders by kind (Desktop, Documents, Pictures, Downloads), when on Windows.</summary>
		public Dictionary<FilePlaceKind, string> Known = new Dictionary<FilePlaceKind, string>();

		/// <summary>Drives: Windows' drive roots with their labels, or the drives mounted on Linux.</summary>
		public List<(string folder, string label)> Drives = new List<(string, string)>();

		/// <summary>The mods folder in use, or null.</summary>
		public string ModsFolder;

		/// <summary>The mod worked on, or null.</summary>
		public string Mod;

		/// <summary>Folders picked from lately, the latest first.</summary>
		public List<string> Recent = new List<string>();
	}

	/// <summary>The places on the picker's left: home, Desktop, Documents, Downloads, Pictures (those there are, each once), the mods folder and the mod worked on, the folders picked from lately (up to RecentMost, not already listed), then the drives (Windows) or the computer's root and its mounted drives (Linux, macOS).</summary>
	public static class FilePlaces
	{
		/// <summary>The most recent folders listed.</summary>
		public const int RecentMost = 5;

		private static readonly (FilePlaceKind kind, string key, string fallback)[] UserFolders =
		{
			(FilePlaceKind.Desktop, "XDG_DESKTOP_DIR", "Desktop"),
			(FilePlaceKind.Documents, "XDG_DOCUMENTS_DIR", "Documents"),
			(FilePlaceKind.Downloads, "XDG_DOWNLOAD_DIR", "Downloads"),
			(FilePlaceKind.Pictures, "XDG_PICTURES_DIR", "Pictures")
		};

		/// <summary>The places for a setup, only folders that are there.</summary>
		public static List<FilePlace> For(FilePlacesSetup setup)
		{
			List<FilePlace> places = new List<FilePlace>();
			Add(places, FilePlaceKind.Home, setup.Home);
			foreach ((FilePlaceKind kind, string key, string fallback) in UserFolders)
			{
				string folder = setup.Windows ? (setup.Known.TryGetValue(kind, out string known) ? known : Path.Combine(setup.Home ?? "", fallback)) : UserDir(setup.UserDirs, key, setup.Home) ?? Path.Combine(setup.Home ?? "", fallback);
				Add(places, kind, folder);
			}
			Add(places, FilePlaceKind.ModsFolder, setup.ModsFolder);
			Add(places, FilePlaceKind.Mod, setup.Mod);
			int recent = 0;
			foreach (string folder in setup.Recent ?? new List<string>())
			{
				if (recent < RecentMost && Add(places, FilePlaceKind.Recent, folder))
				{
					recent++;
				}
			}
			if (!setup.Windows)
			{
				Add(places, FilePlaceKind.Computer, Path.GetPathRoot(setup.Home ?? "/") is string root && root.Length > 0 ? root : "/");
			}
			foreach ((string folder, string label) in setup.Drives)
			{
				if (Add(places, FilePlaceKind.Drive, folder))
				{
					places[places.Count - 1].Label = label;
				}
			}
			return places;
		}

		/// <summary>A folder Linux's user-dirs.dirs names for a key (its $HOME filled in), or null when it names none, names the home folder itself (a desktop's way of saying it has no such folder) or isn't a full path.</summary>
		public static string UserDir(string userDirs, string key, string home)
		{
			if (string.IsNullOrEmpty(userDirs) || string.IsNullOrEmpty(home))
			{
				return null;
			}
			foreach (string raw in userDirs.Split('\n'))
			{
				string line = raw.Trim();
				if (!line.StartsWith(key + "=", StringComparison.Ordinal))
				{
					continue;
				}
				string value = line.Substring(key.Length + 1).Trim().Trim('"').Replace("${HOME}", home).Replace("$HOME", home);
				if (!Path.IsPathRooted(value) || FilePaths.Same(value, home))
				{
					return null;
				}
				return FilePaths.Full(value);
			}
			return null;
		}

		/// <summary>Adds a place when its folder is there and not listed yet; whether it did.</summary>
		private static bool Add(List<FilePlace> places, FilePlaceKind kind, string folder)
		{
			if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
			{
				return false;
			}
			string full = FilePaths.Full(folder);
			if (places.Any(p => FilePaths.Same(p.Folder, full)))
			{
				return false;
			}
			places.Add(new FilePlace { Kind = kind, Folder = full });
			return true;
		}

		/// <summary>The setup of this computer: its home, its known folders (Windows) or user-dirs.dirs (Linux), its drives (Windows' ready drives, Linux's mounted ones under /run/media and /media), the mods folder in use, the mod worked on and the folders picked from lately.</summary>
		public static FilePlacesSetup Here(string mod)
		{
			string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			bool windows = Path.DirectorySeparatorChar == '\\';
			FilePlacesSetup setup = new FilePlacesSetup { Home = home, Windows = windows, ModsFolder = StudioSettings.ModsFolder, Mod = mod, Recent = FilePickerSettings.Recent };
			if (windows)
			{
				setup.Known[FilePlaceKind.Desktop] = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
				setup.Known[FilePlaceKind.Documents] = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
				setup.Known[FilePlaceKind.Pictures] = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
				setup.Known[FilePlaceKind.Downloads] = Path.Combine(home, "Downloads");
				try
				{
					foreach (DriveInfo drive in DriveInfo.GetDrives())
					{
						if (drive.IsReady)
						{
							setup.Drives.Add((drive.RootDirectory.FullName, Label(drive)));
						}
					}
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
				}
			}
			else
			{
				string config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
				string dirs = Path.Combine(string.IsNullOrEmpty(config) ? Path.Combine(home, ".config") : config, "user-dirs.dirs");
				try
				{
					setup.UserDirs = File.Exists(dirs) ? File.ReadAllText(dirs) : null;
				}
				catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
				{
				}
				string user = Environment.UserName;
				foreach (string mounts in new[] { Path.Combine("/run/media", user), Path.Combine("/media", user) })
				{
					foreach (string drive in Subfolders(mounts))
					{
						setup.Drives.Add((drive, null));
					}
				}
			}
			return setup;
		}

		private static string Label(DriveInfo drive)
		{
			try
			{
				return string.IsNullOrWhiteSpace(drive.VolumeLabel) ? null : drive.VolumeLabel;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return null;
			}
		}

		private static IEnumerable<string> Subfolders(string folder)
		{
			try
			{
				return Directory.Exists(folder) ? Directory.GetDirectories(folder).OrderBy(f => f, StringComparer.Ordinal).ToList() : new List<string>();
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				return new List<string>();
			}
		}
	}
}
