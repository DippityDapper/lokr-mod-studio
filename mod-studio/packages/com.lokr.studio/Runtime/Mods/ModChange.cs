using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A change to a mod's files made whole or not at all (deleting a character, an ability or a look; saving a character): what it will write and take away is checked first (Blocked: each file it writes can be written or made, each folder it takes something out of lets it), and nothing is changed when anything can't be (ModChangeBlocked); then each file it writes keeps its bytes from before (Keep, Write) and each file or folder it takes away is first moved aside beside itself under a hidden name the game never reads (Delete), so a step failing on the way puts everything back as it was (Undo, ModChangeFailed) and only a change that went through takes what it moved aside away for good (Commit).</summary>
	public sealed class ModChange
	{
		/// <summary>What a name moved aside ends with (no .json, so the game never reads it while it is there).</summary>
		public const string AsideEnd = ".lokr-deleting";

		private readonly List<(string path, byte[] before, string aside)> steps = new List<(string, byte[], string)>();

		private readonly HashSet<string> kept = new HashSet<string>(StringComparer.Ordinal);

		private static readonly UTF8Encoding Plain = new UTF8Encoding(false);

		private readonly bool dry;

		private readonly List<string> writes = new List<string>();

		private readonly List<string> deletes = new List<string>();

		/// <summary>A change that writes and takes away for real.</summary>
		public ModChange()
		{
		}

		/// <summary>A change that, when dry, only notes what it would write and take away (Writes, Deletes), touching nothing.</summary>
		private ModChange(bool dry)
		{
			this.dry = dry;
		}

		/// <summary>The files written (or, dry, that would be), by full path.</summary>
		public IReadOnlyList<string> Writes => writes;

		/// <summary>The files and folders taken away (or, dry, that would be), by full path.</summary>
		public IReadOnlyList<string> Deletes => deletes;

		/// <summary>Runs a change whose files aren't known before it runs: once dry, noting what it would write and take away, then as Run(writes, deletes, ...) with those; run must give the same steps both times (it reads the files as they are, and the dry run changes nothing).</summary>
		public static void Run(string modRoot, Action<ModChange> run)
		{
			ModChange plan = new ModChange(true);
			run(plan);
			Run(plan.writes, plan.deletes, modRoot, run);
		}

		/// <summary>Runs a change: checks the files it writes and the files and folders it takes away first (throwing ModChangeBlocked, nothing changed, when any can't be), then the steps with the change to write and delete through; a step failing puts everything back and throws ModChangeFailed; a change that went through takes away what it moved aside, and the mod's needs are kept (ModNeeds.AfterChange).</summary>
		public static void Run(IEnumerable<string> writes, IEnumerable<string> deletes, string modRoot, Action<ModChange> run)
		{
			List<string> blocked = Blocked(writes, deletes);
			if (blocked.Count > 0)
			{
				throw new ModChangeBlocked(blocked, modRoot);
			}
			ModChange change = new ModChange();
			try
			{
				run(change);
			}
			catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
			{
				List<string> left = change.Undo();
				throw new ModChangeFailed(Why(problem, modRoot), left, modRoot, problem);
			}
			change.Commit();
			ModNeeds.AfterChange(modRoot, change.writes.Concat(change.deletes));
		}

		/// <summary>Throws ModChangeBlocked (nothing changed) when the computer won't let Mod Studio write any of these files or take any of these away (Blocked), files named relative to root.</summary>
		public static void Check(IEnumerable<string> writes, IEnumerable<string> deletes, string root)
		{
			List<string> blocked = Blocked(writes, deletes);
			if (blocked.Count > 0)
			{
				throw new ModChangeBlocked(blocked, root);
			}
		}

		/// <summary>Why a change to files failed, in Mod Studio's words (a piece of a sentence), files named relative to root: refused before anything changed (ModChangeBlocked: which, so nothing was changed), stopped and put back (ModChangeFailed), else the file the computer wouldn't let Mod Studio change, named from its message (a temporary name written through named as its file), else what the computer said.</summary>
		public static string Why(Exception problem, string root)
		{
			switch (problem)
			{
				case null:
					return "";
				case ModChangeBlocked blocked:
					return StudioText.Get("mod_change.blocked", ("files", List(root, blocked.Paths)));
				case ModChangeFailed failed:
					return failed.Message;
				case UnauthorizedAccessException _:
					string path = PathIn(problem.Message);
					return path != null ? StudioText.Get("mod_change.refused", ("files", Named(root, Unwritten(path)))) : StudioText.Get("mod_change.stopped", ("why", problem.Message));
				case IOException _:
					return StudioText.Get("mod_change.stopped", ("why", problem.Message));
				default:
					return problem.Message;
			}
		}

		/// <summary>Why a change to files failed as a sentence (Why), with how to let Mod Studio write there when the computer refused (Refused).</summary>
		public static string Said(Exception problem, string root)
		{
			return StudioText.Sentence(Why(problem, root)) + (Refused(problem) ? " " + StudioText.Sentence(StudioText.Get("mod_change.blocked_hint")) : "");
		}

		/// <summary>Whether a change failed because the computer won't let Mod Studio write there (checked first, or refused on the way), rather than for another reason.</summary>
		public static bool Refused(Exception problem)
		{
			return problem is ModChangeBlocked || problem is UnauthorizedAccessException || (problem is ModChangeFailed failed && failed.InnerException is UnauthorizedAccessException);
		}

		/// <summary>Whether a write or delete failure is one these words are for (IOException, UnauthorizedAccessException), as a catch's filter.</summary>
		public static bool IsFileProblem(Exception problem)
		{
			return problem is IOException || problem is UnauthorizedAccessException;
		}

		/// <summary>The folder a change the computer refused names (Refused: the file or folder it wouldn't let Mod Studio change, a file's folder, a temporary name's file's folder; several: the folder they are all in, where their permissions can be changed together), or its nearest folder that is still there; null for a change that failed for another reason, or names nothing.</summary>
		public static string RefusedFolder(Exception problem)
		{
			if (!Refused(problem))
			{
				return null;
			}
			IEnumerable<string> paths = problem is ModChangeBlocked blocked ? blocked.Paths : new[] { PathIn((problem is ModChangeFailed failed ? failed.InnerException : problem)?.Message) };
			List<string> folders = paths.Where(p => !string.IsNullOrEmpty(p)).Select(Unwritten).Select(p => p.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ? p.TrimEnd(Path.DirectorySeparatorChar) : Path.GetDirectoryName(p)).Where(f => !string.IsNullOrEmpty(f)).ToList();
			if (folders.Count == 0)
			{
				return null;
			}
			string shared = folders[0];
			foreach (string folder in folders.Skip(1))
			{
				while (!string.IsNullOrEmpty(shared) && folder != shared && !folder.StartsWith(shared.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
				{
					shared = Path.GetDirectoryName(shared);
				}
			}
			return Existing(shared);
		}

		/// <summary>The path a system message names in quotes ("Access to the path "..." is denied."), or null.</summary>
		private static string PathIn(string message)
		{
			foreach (string pattern in new[] { "\"([^\"]+)\"", "\u201c([^\u201d]+)\u201d", "'([^']+)' is denied", "'([^']+)'" })
			{
				System.Text.RegularExpressions.Match quoted = System.Text.RegularExpressions.Regex.Match(message ?? "", pattern);
				if (quoted.Success && quoted.Groups[1].Value.IndexOf(Path.DirectorySeparatorChar) >= 0)
				{
					return quoted.Groups[1].Value;
				}
			}
			return null;
		}

		/// <summary>The file a temporary name is written through for (".tmp-123", ".writing", a check file's folder), or the path as it is.</summary>
		private static string Unwritten(string path)
		{
			string name = Path.GetFileName(path);
			System.Text.RegularExpressions.Match temp = System.Text.RegularExpressions.Regex.Match(name, "^(.+?)(\\.tmp-\\d+|\\.writing)$");
			if (temp.Success)
			{
				return Path.Combine(Path.GetDirectoryName(path) ?? "", temp.Groups[1].Value);
			}
			if (name.StartsWith(".lokr-studio-check-", StringComparison.Ordinal))
			{
				return (Path.GetDirectoryName(path) ?? "") + Path.DirectorySeparatorChar;
			}
			return path;
		}

		/// <summary>What of a change can't be done, by full path, before anything is changed: a file to write that can't be (a file the computer won't let be written, or a folder a new one can't be made in), a folder something is taken out of that doesn't let it (and, for a folder taken away, each folder inside it; on Windows a file in it marked read-only); a file in a folder named already is left out, so the words name the folder once.</summary>
		public static List<string> Blocked(IEnumerable<string> writes, IEnumerable<string> deletes)
		{
			List<string> blocked = new List<string>();
			Dictionary<string, bool> folders = new Dictionary<string, bool>(StringComparer.Ordinal);
			bool Creatable(string folder)
			{
				if (!folders.TryGetValue(folder, out bool can))
				{
					can = CanMakeIn(folder);
					folders[folder] = can;
				}
				return can;
			}
			void Block(string path)
			{
				if (!blocked.Contains(path))
				{
					blocked.Add(path);
				}
			}
			foreach (string write in (writes ?? Enumerable.Empty<string>()).Where(w => !string.IsNullOrEmpty(w)).Select(Path.GetFullPath).Distinct())
			{
				if (File.Exists(write))
				{
					if (!CanWrite(write))
					{
						Block(write);
					}
					continue;
				}
				string folder = Existing(Path.GetDirectoryName(write));
				if (folder != null && !Creatable(folder))
				{
					Block(folder + Path.DirectorySeparatorChar);
				}
			}
			bool windows = Path.DirectorySeparatorChar == '\\';
			foreach (string delete in (deletes ?? Enumerable.Empty<string>()).Where(d => !string.IsNullOrEmpty(d)).Select(Path.GetFullPath).Distinct())
			{
				bool folder = Directory.Exists(delete);
				if (!folder && !File.Exists(delete))
				{
					continue;
				}
				string parent = Path.GetDirectoryName(delete.TrimEnd(Path.DirectorySeparatorChar));
				if (parent != null && !Creatable(parent))
				{
					Block(parent + Path.DirectorySeparatorChar);
				}
				if (folder)
				{
					foreach (string inside in new[] { delete }.Concat(Directory.GetDirectories(delete, "*", SearchOption.AllDirectories)))
					{
						if (!Creatable(inside))
						{
							Block(inside + Path.DirectorySeparatorChar);
						}
					}
				}
				if (windows)
				{
					foreach (string file in folder ? Directory.GetFiles(delete, "*", SearchOption.AllDirectories) : new[] { delete })
					{
						if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)
						{
							Block(file);
						}
					}
				}
			}
			List<string> named = blocked.Where(p => p.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)).ToList();
			return blocked.Where(p => !named.Any(f => p.Length > f.Length && p.StartsWith(f, StringComparison.Ordinal) && p.IndexOf(Path.DirectorySeparatorChar, f.Length) < 0)).ToList();
		}

		/// <summary>Remembers a file's bytes (or that it isn't there) before something changes it, so Undo puts it back; once per file.</summary>
		public void Keep(string path)
		{
			string full = Path.GetFullPath(path);
			if (dry)
			{
				return;
			}
			if (kept.Add(full))
			{
				steps.Add((full, File.Exists(full) ? File.ReadAllBytes(full) : null, null));
			}
		}

		/// <summary>Writes a file's text (UTF-8, no byte order mark), its folder made when missing, its bytes from before kept.</summary>
		public void Write(string path, string text)
		{
			writes.Add(Path.GetFullPath(path));
			if (dry)
			{
				return;
			}
			Keep(path);
			string folder = Path.GetDirectoryName(Path.GetFullPath(path));
			if (!string.IsNullOrEmpty(folder))
			{
				Directory.CreateDirectory(folder);
			}
			File.WriteAllText(path, text, Plain);
		}

		/// <summary>Writes a file's bytes, its folder made when missing, its bytes from before kept.</summary>
		public void WriteBytes(string path, byte[] bytes)
		{
			writes.Add(Path.GetFullPath(path));
			if (dry)
			{
				return;
			}
			Keep(path);
			string folder = Path.GetDirectoryName(Path.GetFullPath(path));
			if (!string.IsNullOrEmpty(folder))
			{
				Directory.CreateDirectory(folder);
			}
			File.WriteAllBytes(path, bytes);
		}

		/// <summary>Takes a file or folder away: moved aside beside itself (a hidden name ending in AsideEnd), taken away for good by Commit, put back by Undo; nothing when it isn't there.</summary>
		public void Delete(string path)
		{
			string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
			bool folder = Directory.Exists(full);
			if (!folder && !File.Exists(full))
			{
				return;
			}
			deletes.Add(full);
			if (dry)
			{
				return;
			}
			string aside = Aside(full);
			if (folder)
			{
				Directory.Move(full, aside);
			}
			else
			{
				File.Move(full, aside);
			}
			steps.Add((full, null, aside));
		}

		/// <summary>Takes what was moved aside away for good; what couldn't be is left under its hidden name (the game never reads it) and logged.</summary>
		public void Commit()
		{
			foreach ((string path, byte[] _, string aside) in steps.Where(s => s.aside != null))
			{
				try
				{
					if (Directory.Exists(aside))
					{
						Directory.Delete(aside, true);
					}
					else if (File.Exists(aside))
					{
						File.Delete(aside);
					}
				}
				catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
				{
					Debug.LogWarning("STUDIO_MOD_CHANGE " + path + " taken away, but " + aside + " is left: " + problem.Message);
				}
			}
			steps.Clear();
		}

		/// <summary>Puts every file written and every file or folder moved aside back as it was, the last change first; the full paths that couldn't be put back.</summary>
		public List<string> Undo()
		{
			List<string> left = new List<string>();
			for (int i = steps.Count - 1; i >= 0; i--)
			{
				(string path, byte[] before, string aside) = steps[i];
				try
				{
					if (aside != null)
					{
						if (Directory.Exists(aside))
						{
							Directory.Move(aside, path);
						}
						else if (File.Exists(aside))
						{
							File.Move(aside, path);
						}
					}
					else if (before != null)
					{
						File.WriteAllBytes(path, before);
					}
					else if (File.Exists(path))
					{
						File.Delete(path);
					}
				}
				catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
				{
					Debug.LogWarning("STUDIO_MOD_CHANGE couldn't put " + path + " back: " + problem.Message);
					left.Add(path);
				}
			}
			steps.Clear();
			return left;
		}

		/// <summary>A hidden name beside a path for it while it is moved aside, one not taken.</summary>
		private static string Aside(string full)
		{
			string folder = Path.GetDirectoryName(full) ?? "";
			string name = "." + Path.GetFileName(full) + AsideEnd;
			string aside = Path.Combine(folder, name);
			for (int n = 2; File.Exists(aside) || Directory.Exists(aside); n++)
			{
				aside = Path.Combine(folder, name + n);
			}
			return aside;
		}

		/// <summary>The nearest folder of a path that is there (the path itself when it is), or null.</summary>
		private static string Existing(string folder)
		{
			while (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
			{
				folder = Path.GetDirectoryName(folder);
			}
			return string.IsNullOrEmpty(folder) ? null : folder;
		}

		/// <summary>Whether a file may be written: opened for writing without changing it.</summary>
		public static bool CanWrite(string file)
		{
			try
			{
				using (new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
				{
				}
				return true;
			}
			catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
			{
				return false;
			}
		}

		/// <summary>Whether files may be made in (and so taken out of) a folder: a hidden file made in it and taken away at once.</summary>
		public static bool CanMakeIn(string folder)
		{
			string probe = Path.Combine(folder, ".lokr-studio-check-" + Guid.NewGuid().ToString("N"));
			try
			{
				using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
				{
				}
			}
			catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
			{
				return false;
			}
			try
			{
				File.Delete(probe);
			}
			catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
			{
				Debug.LogWarning("STUDIO_MOD_CHANGE couldn't take its check file away: " + probe + ": " + problem.Message);
				return false;
			}
			return true;
		}

		/// <summary>A full path as the mod's files are named in words: relative to the mod (a folder ending in "/"), else as it is.</summary>
		public static string Named(string modRoot, string path)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(path))
			{
				return path ?? "";
			}
			bool folder = path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal);
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
			if (full + Path.DirectorySeparatorChar == root)
			{
				return StudioText.Get("mod_change.mod_folder");
			}
			if (!full.StartsWith(root, StringComparison.Ordinal))
			{
				return path;
			}
			return full.Substring(root.Length).Replace(Path.DirectorySeparatorChar, '/') + (folder ? "/" : "");
		}

		/// <summary>Paths named in words (Named), at most a few listed, the rest counted.</summary>
		public static string List(string modRoot, IReadOnlyList<string> paths)
		{
			const int listed = 4;
			List<string> named = paths.Take(listed).Select(p => Named(modRoot, p)).ToList();
			string list = StudioText.List(named);
			return paths.Count > listed ? StudioText.Plural("mod_change.more", paths.Count - listed, ("files", list)) : list;
		}
	}

	/// <summary>A change refused before anything was changed: the files and folders the computer won't let Mod Studio change, said in words.</summary>
	public sealed class ModChangeBlocked : IOException
	{
		/// <summary>The files and folders refused, by full path (a folder ending in the separator).</summary>
		public IReadOnlyList<string> Paths { get; }

		/// <summary>A refusal naming those, relative to the mod.</summary>
		public ModChangeBlocked(IReadOnlyList<string> paths, string modRoot) : base(StudioText.Get("mod_change.blocked", ("files", ModChange.List(modRoot, paths))))
		{
			Paths = paths;
		}
	}

	/// <summary>A change that failed on the way: why, and what couldn't be put back as it was (none: everything was), said in words.</summary>
	public sealed class ModChangeFailed : IOException
	{
		/// <summary>Why it stopped, as the computer said it.</summary>
		public string Why { get; }

		/// <summary>The files and folders left changed, by full path.</summary>
		public IReadOnlyList<string> NotPutBack { get; }

		/// <summary>The failure, with what couldn't be put back.</summary>
		public ModChangeFailed(string why, IReadOnlyList<string> notPutBack, string modRoot, Exception inner) : base(notPutBack.Count == 0 ? StudioText.Get("mod_change.put_back", ("why", why)) : StudioText.Get("mod_change.not_put_back", ("why", why), ("files", ModChange.List(modRoot, notPutBack))), inner)
		{
			Why = why;
			NotPutBack = notPutBack;
		}
	}
}
