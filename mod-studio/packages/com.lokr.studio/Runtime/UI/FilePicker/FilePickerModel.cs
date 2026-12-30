using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lokr.Studio
{
	/// <summary>Why the picker can't do what was asked, for the view to word.</summary>
	public enum FilePickerProblem
	{
		None,
		CantOpen,
		NotFound,
		NotTaken,
		NotAPath
	}

	/// <summary>The file picker's state without its view: the folder shown and its listing (FileListing), the way back, the entries the typed filter leaves, the one selected, what the main button would pick (Target) and hands back (Result), the path bar's typing (a folder ending in a separator opens, a name filters, Enter opens or picks, Tab completes), and why something can't be done.</summary>
	public sealed class FilePickerModel
	{
		private readonly List<string> back = new List<string>();

		private bool showHidden;

		/// <summary>The use picked for.</summary>
		public readonly FileUse Use;

		/// <summary>The user's home folder (~ in the path bar).</summary>
		public readonly string Home;

		/// <summary>The folder shown, a full path.</summary>
		public string Folder { get; private set; }

		/// <summary>What the folder holds, as listed.</summary>
		public FileListing Listing { get; private set; }

		/// <summary>The entries shown: the listing's, those holding the filter when there is one.</summary>
		public List<FileEntry> Visible { get; private set; } = new List<FileEntry>();

		/// <summary>The entry selected, or null.</summary>
		public FileEntry Selected { get; private set; }

		/// <summary>The part of a name typed after the folder's path in the path bar, or empty.</summary>
		public string Filter { get; private set; } = "";

		/// <summary>A folder typed that isn't made yet (when the use allows one), or null.</summary>
		public string NewFolder { get; private set; }

		/// <summary>Why the last thing asked couldn't be done, or None.</summary>
		public FilePickerProblem Problem { get; private set; }

		/// <summary>What the problem is about (a folder, a name, the system's words).</summary>
		public string ProblemAbout { get; private set; }

		/// <summary>The system's words for a folder that can't be opened, or null.</summary>
		public string ProblemWhy { get; private set; }

		/// <summary>The folder a name that isn't there was looked for in (the deepest folder of the path that is there), or null.</summary>
		public string ProblemIn { get; private set; }

		/// <summary>Called when the folder shown changes.</summary>
		public event Action FolderChanged;

		/// <summary>A picker for a use, opening at a folder (the start file selected when it is there), hidden entries shown when asked.</summary>
		public FilePickerModel(FileUse use, string home, string folder, bool showHidden)
		{
			Use = use;
			Home = home;
			this.showHidden = showHidden;
			if (!Open(folder, false))
			{
				Open(home, false);
			}
			string file = use.StartFile();
			if (file != null)
			{
				SelectPath(file);
			}
		}

		/// <summary>Whether hidden files and folders show; changing it lists the folder again.</summary>
		public bool ShowHidden
		{
			get => showHidden;
			set
			{
				showHidden = value;
				string selected = Selected?.Path;
				Relist();
				SelectPath(selected);
			}
		}

		/// <summary>Whether there is a folder to go back to.</summary>
		public bool CanGoBack => back.Count > 0;

		/// <summary>Whether the folder shown has a parent.</summary>
		public bool CanGoUp => FilePaths.Parent(Folder) != null;

		/// <summary>Opens a folder, remembering the one shown to go back to; false (with the problem) when it can't be read.</summary>
		public bool Go(string folder)
		{
			string before = Folder;
			if (!Open(folder, true))
			{
				return false;
			}
			if (before != null && !FilePaths.Same(before, Folder))
			{
				back.Add(before);
			}
			return true;
		}

		/// <summary>Goes back to the folder shown before, selecting the one left; false when there is none.</summary>
		public bool Back()
		{
			while (back.Count > 0)
			{
				string left = Folder;
				string folder = back[back.Count - 1];
				back.RemoveAt(back.Count - 1);
				if (Open(folder, true))
				{
					SelectPath(left);
					return true;
				}
			}
			return false;
		}

		/// <summary>Opens the folder holding the one shown, selecting the one left; false at the top.</summary>
		public bool Up()
		{
			string parent = FilePaths.Parent(Folder);
			if (parent == null)
			{
				return false;
			}
			string left = Folder;
			if (!Go(parent))
			{
				return false;
			}
			SelectPath(left);
			return true;
		}

		/// <summary>Selects an entry (null for none).</summary>
		public void Select(FileEntry entry)
		{
			Selected = entry;
			Problem = FilePickerProblem.None;
		}

		/// <summary>Selects the entry of a path when it is shown; whether it was.</summary>
		public bool SelectPath(string path)
		{
			FileEntry entry = path == null ? null : Visible.FirstOrDefault(e => FilePaths.Same(e.Path, path));
			if (entry != null)
			{
				Select(entry);
			}
			return entry != null;
		}

		/// <summary>Moves the selection by a number of entries (the first or last when none is selected), staying in the list.</summary>
		public void Move(int by)
		{
			if (Visible.Count == 0)
			{
				return;
			}
			int at = Selected == null ? (by > 0 ? -1 : Visible.Count) : Visible.IndexOf(Selected);
			Select(Visible[Math.Max(0, Math.Min(Visible.Count - 1, at + by))]);
		}

		/// <summary>Opens an entry: a folder is shown, a file is picked when the use takes it; returns what is handed back, or null.</summary>
		public string Open(FileEntry entry)
		{
			if (entry == null)
			{
				return null;
			}
			if (entry.IsFolder)
			{
				Go(entry.Path);
				return null;
			}
			Select(entry);
			string result = Use.Result(entry.Path, false);
			if (result == null)
			{
				Fail(FilePickerProblem.NotTaken, entry.Name);
			}
			return result;
		}

		/// <summary>The path bar's text changed: a folder typed with a separator at its end opens; a name after a folder's path opens that folder and filters its entries by the name (the first holding it at its start selected); a folder typed that isn't made yet is remembered when the use allows one.</summary>
		public void Type(string text)
		{
			Problem = FilePickerProblem.None;
			NewFolder = null;
			string full = FilePaths.Resolve(text, Folder, Home);
			if (full == null)
			{
				SetFilter("");
				return;
			}
			bool trailing = full.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal);
			string folder = trailing ? FilePaths.Full(full) : FilePaths.Parent(full);
			string name = trailing ? "" : Path.GetFileName(full);
			if (folder != null && Directory.Exists(folder) && !FilePaths.Same(folder, Folder))
			{
				Go(folder);
			}
			SetFilter(folder != null && FilePaths.Same(folder, Folder) ? name : "");
			if (Use.AllowNew && Use.TakesFolders && name.Length > 0 && Visible.Count == 0 && FilePaths.Same(folder, Folder) && !File.Exists(full) && !Directory.Exists(full))
			{
				NewFolder = FilePaths.Full(full);
			}
		}

		/// <summary>Enter in the path bar: a file typed is picked when the use takes it; another folder typed opens; the selected entry (the filter's first) opens; a new folder typed is picked when the use allows one; else the problem. Returns what is handed back, or null.</summary>
		public string Submit(string text)
		{
			string full = FilePaths.Resolve(text, Folder, Home);
			if (full == null && !string.IsNullOrWhiteSpace(text))
			{
				Fail(FilePickerProblem.NotAPath, text.Trim());
				return null;
			}
			if (full != null)
			{
				string trimmed = FilePaths.Full(full);
				if (File.Exists(trimmed))
				{
					string folder = Path.GetDirectoryName(trimmed);
					if (!FilePaths.Same(folder, Folder))
					{
						Go(folder);
					}
					SetFilter("");
					FileEntry entry = Visible.FirstOrDefault(e => FilePaths.Same(e.Path, trimmed)) ?? new FileEntry { Path = trimmed, Name = Path.GetFileName(trimmed), Kind = FileKinds.Of(trimmed, false) };
					return Open(entry);
				}
				if (Directory.Exists(trimmed) && !FilePaths.Same(trimmed, Folder))
				{
					Go(trimmed);
					SetFilter("");
					return null;
				}
			}
			if (Selected != null)
			{
				return Open(Selected);
			}
			if (NewFolder != null)
			{
				return NewFolder;
			}
			if (full != null && !Directory.Exists(FilePaths.Full(full)))
			{
				FailMissing(full);
			}
			return null;
		}

		/// <summary>Tab in the path bar: the folder's path with the longest start every filtered entry's name shares (a single folder with a separator after it), or null when there is nothing to complete.</summary>
		public string Complete()
		{
			if (Filter.Length == 0 || Visible.Count == 0)
			{
				return null;
			}
			string common = Visible[0].Name;
			foreach (FileEntry entry in Visible.Skip(1))
			{
				int same = 0;
				while (same < common.Length && same < entry.Name.Length && char.ToLowerInvariant(common[same]) == char.ToLowerInvariant(entry.Name[same]))
				{
					same++;
				}
				common = common.Substring(0, same);
			}
			if (common.Length < Filter.Length || !Visible.All(e => e.Name.StartsWith(Filter, StringComparison.OrdinalIgnoreCase)))
			{
				return null;
			}
			string path = Path.Combine(FilePaths.Shown(Folder), common);
			return Visible.Count == 1 && Visible[0].IsFolder ? FilePaths.Shown(path) : path;
		}

		/// <summary>What the main button picks: the selected entry, else a new folder typed, else the folder shown when the use takes folders; null for nothing.</summary>
		public string Target => Selected?.Path ?? NewFolder ?? (Use.TakesFolders && Filter.Length == 0 ? Folder : null);

		/// <summary>Whether Target is a folder.</summary>
		public bool TargetIsFolder => Selected?.IsFolder ?? Target != null;

		/// <summary>What the main button hands back (Use.Result of Target), or null when it can't pick.</summary>
		public string Result => Target == null ? null : Use.Result(Target, TargetIsFolder);

		/// <summary>Lists the folder shown again (after a change on disk), keeping the selection when it is still there.</summary>
		public void Relist()
		{
			string selected = Selected?.Path;
			Listing = FileListing.Read(Folder, Use, showHidden);
			SetFilter(Filter);
			SelectPath(selected);
		}

		private bool Open(string folder, bool sayWhy)
		{
			if (string.IsNullOrWhiteSpace(folder))
			{
				return false;
			}
			string full = FilePaths.Full(folder);
			if (!Directory.Exists(full))
			{
				if (sayWhy)
				{
					FailMissing(full);
				}
				return false;
			}
			FileListing listing = FileListing.Read(full, Use, showHidden);
			if (listing.Error != null && Folder != null)
			{
				Fail(FilePickerProblem.CantOpen, FilePaths.Name(full), listing.Error);
				return false;
			}
			Folder = full;
			Listing = listing;
			Filter = "";
			NewFolder = null;
			Problem = listing.Error != null ? FilePickerProblem.CantOpen : FilePickerProblem.None;
			ProblemAbout = listing.Error != null ? FilePaths.Name(full) : null;
			ProblemWhy = listing.Error;
			Visible = new List<FileEntry>(listing.Entries);
			Selected = null;
			FolderChanged?.Invoke();
			return true;
		}

		private void SetFilter(string filter)
		{
			Filter = filter ?? "";
			Visible = Filter.Length == 0 ? new List<FileEntry>(Listing.Entries) : Listing.Entries.Where(e => e.Name.IndexOf(Filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
			if (Filter.Length == 0)
			{
				if (Selected != null && !Visible.Contains(Selected))
				{
					Selected = null;
				}
				return;
			}
			Selected = Visible.FirstOrDefault(e => e.Name.StartsWith(Filter, StringComparison.OrdinalIgnoreCase)) ?? Visible.FirstOrDefault();
		}

		private void Fail(FilePickerProblem problem, string about, string why = null)
		{
			Problem = problem;
			ProblemAbout = about;
			ProblemWhy = why;
			ProblemIn = null;
		}

		private void FailMissing(string path)
		{
			(string name, string folder) = FirstMissing(path);
			Fail(FilePickerProblem.NotFound, name);
			ProblemIn = folder;
		}

		/// <summary>The first part of a path that isn't there, walking down from its root, and the folder it was looked for in (/does/not/exist: "does" in /); the path's own name and its parent when only its last part is missing.</summary>
		public static (string name, string folder) FirstMissing(string path)
		{
			string missing = FilePaths.Full(path);
			string folder = FilePaths.Parent(missing);
			while (folder != null && !Directory.Exists(folder))
			{
				missing = folder;
				folder = FilePaths.Parent(folder);
			}
			return (FilePaths.Name(missing), folder);
		}
	}
}
