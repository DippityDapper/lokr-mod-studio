using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A mod's unsaved files as something open in the program would save them: by path in the mod's folder ('/' between folders) with their whole text, and the paths saving would take away.</summary>
	public sealed class LiveFiles
	{
		/// <summary>The folder of what only the program keeps (the game never reads it), left out.</summary>
		public const string ProgramsOwn = "source/";

		/// <summary>The files, by path in the mod's folder, with their whole text.</summary>
		public Dictionary<string, string> Files { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>The paths saving would take away.</summary>
		public HashSet<string> Removed { get; } = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>Whether it holds nothing.</summary>
		public bool Empty => Files.Count == 0 && Removed.Count == 0;

		/// <summary>Files written and taken away (full paths) as paths in a mod's folder; those outside it, or in what only the program keeps, left out.</summary>
		public static LiveFiles Of(string modRoot, IEnumerable<KeyValuePair<string, string>> written, IEnumerable<string> removed)
		{
			LiveFiles files = new LiveFiles();
			foreach (KeyValuePair<string, string> file in written ?? Enumerable.Empty<KeyValuePair<string, string>>())
			{
				string path = InMod(modRoot, file.Key);
				if (path != null)
				{
					files.Files[path] = file.Value ?? "";
					files.Removed.Remove(path);
				}
			}
			foreach (string gone in removed ?? Enumerable.Empty<string>())
			{
				string path = InMod(modRoot, gone);
				if (path != null && !files.Files.ContainsKey(path))
				{
					files.Removed.Add(path);
				}
			}
			return files;
		}

		/// <summary>A full path's path in a mod's folder ('/' between folders), or null when it is outside it or in what only the program keeps.</summary>
		public static string InMod(string modRoot, string fullPath)
		{
			if (string.IsNullOrEmpty(modRoot) || string.IsNullOrEmpty(fullPath))
			{
				return null;
			}
			string path = CharacterFiles.Relative(modRoot, fullPath);
			return path == null || path.Length == 0 || path.StartsWith(ProgramsOwn, StringComparison.OrdinalIgnoreCase) ? null : path;
		}
	}

	/// <summary>Something open in the program whose unsaved changes go live in the running game: a character on the workbench, an ability on the sentence screen.</summary>
	public interface ILiveSource
	{
		/// <summary>The mod folder it is in (full path).</summary>
		string ModRoot { get; }

		/// <summary>Its unsaved files as saving would write them now, without writing them; null or empty when nothing is unsaved.</summary>
		LiveFiles Render();
	}

	/// <summary>Something open whose unsaved changes go live that is some of the game's units or heroes (a character on the workbench), so a save of something else leaves what the game did to it out of that save's news while it is still unsaved.</summary>
	public interface ILiveUnits
	{
		/// <summary>Whether it has changes not saved.</summary>
		bool Unsaved { get; }

		/// <summary>Whether it is this unit or hero id.</summary>
		bool Is(string id);
	}

	/// <summary>The things open in the program whose unsaved changes go live (ILiveSource), and what they say happened to them: changed, saved, art rewritten on disk; LiveChanges listens.</summary>
	public static class LiveSources
	{
		private static readonly List<ILiveSource> All = new List<ILiveSource>();

		/// <summary>Raised when a source of a mod (its folder, full path) is added, taken away or changed.</summary>
		public static event Action<string> Changed;

		/// <summary>Raised when files of a mod were rewritten on disk outside saving (the Art module's frames): the mod's folder and the files' full paths.</summary>
		public static event Action<string, IReadOnlyList<string>> Touched;

		/// <summary>Raised when a source of a mod was saved: the mod's folder and the full paths written or taken away.</summary>
		public static event Action<string, IReadOnlyList<string>> Saved;

		/// <summary>The sources of a mod, in the order they were added.</summary>
		public static IReadOnlyList<ILiveSource> Of(string modRoot)
		{
			string key = LiveChanges.Key(modRoot);
			return All.Where(s => LiveChanges.Key(s.ModRoot) == key).ToList();
		}

		/// <summary>The unsaved files of every open source in a mods folder (full path to text, as saving would write them), for reading the content as it is in the program and the game; a source that can't render passed over.</summary>
		public static Dictionary<string, string> UnsavedIn(string modsFolder)
		{
			Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.Ordinal);
			if (string.IsNullOrEmpty(modsFolder))
			{
				return files;
			}
			string folder = LiveChanges.Key(modsFolder);
			foreach (ILiveSource source in All.ToList())
			{
				string root = LiveChanges.Key(source.ModRoot);
				if (Path.GetDirectoryName(root) != folder)
				{
					continue;
				}
				try
				{
					LiveFiles unsaved = source.Render();
					foreach (KeyValuePair<string, string> file in unsaved?.Files ?? new Dictionary<string, string>())
					{
						files[Path.Combine(root, file.Key)] = file.Value;
					}
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_LIVE couldn't make the unsaved files of " + source + ": " + exception.Message);
				}
			}
			return files;
		}

		/// <summary>Adds a source (once).</summary>
		public static void Add(ILiveSource source)
		{
			if (source == null || All.Contains(source))
			{
				return;
			}
			All.Add(source);
			Changed?.Invoke(LiveChanges.Key(source.ModRoot));
		}

		/// <summary>Takes a source away (its changes no longer go live; what it laid over the game's files goes back to the files on disk).</summary>
		public static void Remove(ILiveSource source)
		{
			if (source != null && All.Remove(source))
			{
				Changed?.Invoke(LiveChanges.Key(source.ModRoot));
			}
		}

		/// <summary>Says a source changed.</summary>
		public static void Change(ILiveSource source)
		{
			if (source != null)
			{
				Changed?.Invoke(LiveChanges.Key(source.ModRoot));
			}
		}

		/// <summary>Says files of a mod were rewritten on disk outside saving (its needs kept after: ModNeeds.AfterChange).</summary>
		public static void Touch(string modRoot, IEnumerable<string> fullPaths)
		{
			List<string> paths = (fullPaths ?? Enumerable.Empty<string>()).Where(p => !string.IsNullOrEmpty(p)).ToList();
			if (paths.Count > 0 && !string.IsNullOrEmpty(modRoot))
			{
				Touched?.Invoke(LiveChanges.Key(modRoot), paths);
				ModNeeds.AfterChange(modRoot, paths);
			}
		}

		/// <summary>Says a source was saved, writing or taking away these files (its needs kept after: ModNeeds.AfterChange).</summary>
		public static void Save(ILiveSource source, IEnumerable<string> fullPaths)
		{
			if (source != null)
			{
				List<string> paths = (fullPaths ?? Enumerable.Empty<string>()).ToList();
				Saved?.Invoke(LiveChanges.Key(source.ModRoot), paths);
				ModNeeds.AfterChange(source.ModRoot, paths);
			}
		}
	}

	/// <summary>How a mod's live changes stand, for the screens to word (LiveNote).</summary>
	public enum LiveState
	{
		NoGame,
		OtherFolder,
		OlderGame,
		Paused,
		Ready,
		Sending,
		Refreshed,
		Failed
	}

	/// <summary>How a mod's live changes stand: the state, what the game refreshed last (and whether a save or a reload caused it), why the last one failed.</summary>
	public sealed class LiveStatus
	{
		/// <summary>The state.</summary>
		public LiveState State;

		/// <summary>What the game refreshed last, or null.</summary>
		public GameRefresh Refresh;

		/// <summary>Whether that refresh followed a save of this mod (its reload).</summary>
		public bool AfterSave;

		/// <summary>Why the last change failed, in words, when it did.</summary>
		public string Why;

		/// <summary>While paused: whether changes wait to be sent.</summary>
		public bool Waiting;
	}

	/// <summary>Unsaved changes, live in the running game (docs/link.md, apply): while a game is connected, each change of something open (LiveSources) goes to the game within a moment, as the files saving would write (laid over the mod's files in the game's memory, which refreshes in place), a burst of changes going as one (DebounceSeconds after the last, at most MostWaitSeconds after the first, never while the game is still answering the last); what was laid over the game's files and no longer differs goes back to the disk's text; files the Art module rewrote on disk go as touched. A save sends reload for its files (dropping what was laid over them); a reload or the game's F5 drops what was laid over the mod, so what is still unsaved goes again. Nothing goes while paused, while no game is connected or when it reads another mods folder. Tick on the main thread each frame.</summary>
	public sealed class LiveChanges : IDisposable
	{
		/// <summary>How long after the last change of a burst it goes, in seconds.</summary>
		public const double DebounceSeconds = 0.25;

		/// <summary>The longest a burst of changes waits after its first, in seconds.</summary>
		public const double MostWaitSeconds = 1.0;

		/// <summary>How long the game is given to answer before the change counts as lost, in seconds.</summary>
		public const double AnswerSeconds = 30.0;

		/// <summary>How many times in ResendWindowSeconds what is unsaved is sent again after the game dropped it without a change in between, before it stops (a loop guard).</summary>
		public const int MostResends = 5;

		/// <summary>The window MostResends counts over, in seconds.</summary>
		public const double ResendWindowSeconds = 10.0;

		/// <summary>How long after a save's reload was answered a refreshed event of a reload is taken as that reload's, in seconds.</summary>
		public const double SameReloadSeconds = 2.0;

		private readonly GameLink link;

		private readonly Dictionary<string, ModLive> mods = new Dictionary<string, ModLive>(StringComparer.Ordinal);

		private bool paused;

		private bool disposed;

		/// <summary>Live changes over a link (null: none, nothing ever goes).</summary>
		public LiveChanges(GameLink link)
		{
			this.link = link;
			LiveSources.Changed += SourceChanged;
			LiveSources.Touched += SourceTouched;
			LiveSources.Saved += SourceSaved;
			if (link != null)
			{
				link.ConnectionChanged += ConnectionChanged;
				link.StateChanged += Raise;
				link.Refreshed += GameRefreshed;
			}
		}

		/// <summary>The time in seconds (Unity's real time unless set; tests set their own).</summary>
		public Func<double> Clock { get; set; } = () => Time.realtimeSinceStartup;

		/// <summary>Whether live changes are paused (nothing goes until resumed, but a save's reload); resuming sends what waits.</summary>
		public bool Paused
		{
			get => paused;
			set
			{
				if (paused == value)
				{
					return;
				}
				paused = value;
				Debug.Log("STUDIO_LIVE " + (paused ? "paused" : "resumed"));
				if (!paused)
				{
					foreach (ModLive mod in mods.Values)
					{
						bool quiet = !mod.waiting && (!mod.dirty || mod.resending);
						mod.waiting = false;
						Mark(mod, false);
						mod.resending = quiet;
					}
				}
				Raise();
			}
		}

		/// <summary>Raised when how any mod's live changes stand may have changed.</summary>
		public event Action Updated;

		/// <summary>How many answers of the game to live changes and saves' reloads came so far (to wait for the next).</summary>
		public int Answers { get; private set; }

		/// <summary>The key a mod folder is known by: its full path without a separator at the end.</summary>
		public static string Key(string modRoot)
		{
			return string.IsNullOrEmpty(modRoot) ? "" : Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		}

		/// <summary>A mod's last answer from the game (what it refreshed, or why a change failed) whatever is going on now, or null.</summary>
		public LiveStatus LastAnswerOf(string modRoot)
		{
			mods.TryGetValue(Key(modRoot), out ModLive mod);
			return mod?.last;
		}

		/// <summary>How a mod's live changes stand now (OlderGame, saying why, while the game is older than the mod needs: GameApiCheck).</summary>
		public LiveStatus StatusOf(string modRoot)
		{
			mods.TryGetValue(Key(modRoot), out ModLive mod);
			if (link == null || !link.Connected)
			{
				return new LiveStatus { State = LiveState.NoGame };
			}
			if (ReadsAnotherFolder(Key(modRoot)))
			{
				return new LiveStatus { State = LiveState.OtherFolder };
			}
			string tooOld = GameApiCheck.ForMod(link, modRoot);
			if (tooOld != null)
			{
				return new LiveStatus { State = LiveState.OlderGame, Why = tooOld };
			}
			if (mod == null)
			{
				return new LiveStatus { State = paused ? LiveState.Paused : LiveState.Ready };
			}
			if (mod.inFlight != 0 && !mod.quietFlight)
			{
				return new LiveStatus { State = LiveState.Sending, AfterSave = mod.reloading };
			}
			if (paused)
			{
				return new LiveStatus { State = LiveState.Paused, Waiting = mod.waiting || (mod.dirty && !mod.resending), Refresh = mod.last?.Refresh, AfterSave = mod.last != null && mod.last.AfterSave };
			}
			if (mod.dirty && !mod.resending)
			{
				return new LiveStatus { State = LiveState.Sending };
			}
			return mod.last ?? new LiveStatus { State = LiveState.Ready };
		}

		/// <summary>Sends what waits once its time has come (call each frame): each mod's changes DebounceSeconds after the last of a burst (at most MostWaitSeconds after its first), never while the game is still answering the last; a change the game hasn't answered in AnswerSeconds counts as lost.</summary>
		public void Tick()
		{
			if (disposed)
			{
				return;
			}
			double now = Clock();
			foreach (ModLive mod in mods.Values.ToList())
			{
				if (mod.inFlight != 0)
				{
					if (now - mod.sentAt > AnswerSeconds)
					{
						Debug.LogWarning("STUDIO_LIVE the game didn't answer in " + AnswerSeconds + " s; what was sent counts as lost");
						mod.inFlight = 0;
						mod.reloading = false;
						mod.sent.Clear();
						mod.last = new LiveStatus { State = LiveState.Failed, Why = StudioText.Get("live.why.no_answer") };
						Settle(mod, null);
						Raise();
					}
					continue;
				}
				if (!mod.dirty)
				{
					continue;
				}
				if (link == null || !link.Connected)
				{
					mod.dirty = false;
					continue;
				}
				if (paused)
				{
					mod.dirty = false;
					mod.waiting = mod.waiting || !mod.resending;
					Raise();
					continue;
				}
				if (ReadsAnotherFolder(mod.root))
				{
					mod.dirty = false;
					Raise();
					continue;
				}
				if (now - mod.lastChange < DebounceSeconds && now - mod.firstChange < MostWaitSeconds)
				{
					continue;
				}
				mod.dirty = false;
				Push(mod, now);
			}
		}

		/// <summary>Asks the game to read a mod's saved files again (reload of the mod with these files, full paths, and every path laid over it so far), dropping what was laid over it; false when no game is connected or it reads another mods folder. Answered, when given, gets the game's answer.</summary>
		public bool Saved(string modRoot, IEnumerable<string> fullPaths, Action<GameReply> answered = null)
		{
			string key = Key(modRoot);
			if (link == null || !link.Connected || ReadsAnotherFolder(key))
			{
				return false;
			}
			ModLive mod = Mod(key);
			List<string> paths = (fullPaths ?? Enumerable.Empty<string>()).Select(p => LiveFiles.InMod(key, p)).Where(p => p != null).Concat(mod.sent.Keys).Concat(mod.touched).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
			mod.sent.Clear();
			mod.touched.Clear();
			mod.dirty = false;
			mod.resending = false;
			mod.reloading = true;
			mod.quietFlight = false;
			mod.resends = 0;
			mod.sentAt = Clock();
			if (answered != null)
			{
				mod.settled.Add(answered);
			}
			Debug.Log("STUDIO_LIVE reload " + Path.GetFileName(key) + " after saving: " + string.Join(", ", paths));
			int id = 0;
			id = link.Reload(Path.GetFileName(key), paths, reply => Reloaded(mod, id, reply));
			mod.inFlight = id;
			Raise();
			return true;
		}

		/// <summary>Calls then with the game's answer once what was last sent for a mod is answered, at once (null) when nothing is waiting.</summary>
		public void WhenSettled(string modRoot, Action<GameReply> then)
		{
			if (then == null)
			{
				return;
			}
			if (mods.TryGetValue(Key(modRoot), out ModLive mod) && mod.inFlight != 0)
			{
				mod.settled.Add(then);
				return;
			}
			then(null);
		}

		/// <summary>Whether a mod's unsaved changes go live in the game now: a game connected that reads the program's mods folder, live changes not paused.</summary>
		public bool IsLive(string modRoot)
		{
			return !disposed && !paused && link != null && link.Connected && !ReadsAnotherFolder(Key(modRoot));
		}

		/// <summary>Sends a mod's unsaved changes at once (not waiting for the burst to end) and calls then with the game's answer once everything sent is answered (null at once when nothing waits); false, then not called, when they don't go live now (IsLive), so the caller saves and reloads instead.</summary>
		public bool SendNow(string modRoot, Action<GameReply> then)
		{
			if (!IsLive(modRoot))
			{
				return false;
			}
			ModLive mod = Mod(modRoot);
			if (mod.inFlight != 0)
			{
				mod.settled.Add(reply =>
				{
					if (!SendNow(modRoot, then))
					{
						then?.Invoke(reply);
					}
				});
				return true;
			}
			if (mod.dirty)
			{
				mod.dirty = false;
				Push(mod, Clock());
			}
			if (mod.inFlight != 0)
			{
				if (then != null)
				{
					mod.settled.Add(then);
				}
			}
			else
			{
				then?.Invoke(null);
			}
			return true;
		}

		/// <summary>Stops listening to the sources and the link.</summary>
		public void Dispose()
		{
			if (disposed)
			{
				return;
			}
			disposed = true;
			LiveSources.Changed -= SourceChanged;
			LiveSources.Touched -= SourceTouched;
			LiveSources.Saved -= SourceSaved;
			if (link != null)
			{
				link.ConnectionChanged -= ConnectionChanged;
				link.StateChanged -= Raise;
				link.Refreshed -= GameRefreshed;
			}
		}

		/// <summary>What all of a mod's sources would save, put together: each path's text (a file two of them write, a JSON object, takes each one's changes to its top-level entries over the disk's), or null for a path to take away.</summary>
		public static Dictionary<string, string> Together(string modRoot, IEnumerable<LiveFiles> renders)
		{
			Dictionary<string, List<string>> texts = new Dictionary<string, List<string>>(StringComparer.Ordinal);
			HashSet<string> removed = new HashSet<string>(StringComparer.Ordinal);
			foreach (LiveFiles render in renders.Where(r => r != null))
			{
				foreach (KeyValuePair<string, string> file in render.Files)
				{
					if (!texts.TryGetValue(file.Key, out List<string> list))
					{
						texts[file.Key] = list = new List<string>();
					}
					list.Add(file.Value);
				}
				removed.UnionWith(render.Removed);
			}
			Dictionary<string, string> together = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (KeyValuePair<string, List<string>> file in texts)
			{
				together[file.Key] = file.Value.Count == 1 ? file.Value[0] : Merged(DiskText(modRoot, file.Key), file.Value);
			}
			foreach (string path in removed.Where(p => !together.ContainsKey(p)))
			{
				together[path] = null;
			}
			return together;
		}

		/// <summary>Several texts of one JSON object file put together over the disk's: each one's added, changed and taken-away top-level entries applied in turn; the last text when any of them isn't a JSON object.</summary>
		private static string Merged(string disk, IReadOnlyList<string> texts)
		{
			JSONNode root = disk == null ? new JSONObject() : CharacterJson.Read(disk);
			if (CharacterJson.Missing(root) || !root.IsObject)
			{
				root = new JSONObject();
			}
			JSONNode merged = root.Clone();
			foreach (string text in texts)
			{
				JSONNode one = CharacterJson.Read(text);
				if (CharacterJson.Missing(one) || !one.IsObject)
				{
					return texts[texts.Count - 1];
				}
				foreach (KeyValuePair<string, JSONNode> entry in one.Linq)
				{
					if (!root.HasKey(entry.Key) || !CharacterJson.Same(root[entry.Key], entry.Value))
					{
						merged[entry.Key] = entry.Value;
					}
				}
				foreach (KeyValuePair<string, JSONNode> entry in root.Linq.ToList())
				{
					if (!one.HasKey(entry.Key))
					{
						merged.Remove(entry.Key);
					}
				}
			}
			return CharacterJson.Write(merged);
		}

		/// <summary>A file's text on disk (a path in the mod's folder), or null when it isn't there or can't be read.</summary>
		private static string DiskText(string modRoot, string path)
		{
			try
			{
				string full = Path.Combine(modRoot, path.Replace('/', Path.DirectorySeparatorChar));
				return File.Exists(full) ? File.ReadAllText(full) : null;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
			{
				return null;
			}
		}

		/// <summary>Sends a mod's changes: what its sources would save now, with what was laid over before and no longer differs back at the disk's text (or gone), only what changed since the last time, and the files touched since.</summary>
		private void Push(ModLive mod, double now)
		{
			List<LiveFiles> renders = new List<LiveFiles>();
			foreach (ILiveSource source in LiveSources.Of(mod.root))
			{
				try
				{
					renders.Add(source.Render());
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_LIVE couldn't make the unsaved files of " + source + ": " + exception);
				}
			}
			Dictionary<string, string> wanted = Together(mod.root, renders);
			foreach (string path in mod.sent.Keys.Where(p => !wanted.ContainsKey(p)).ToList())
			{
				wanted[path] = DiskText(mod.root, path);
			}
			Dictionary<string, string> files = new Dictionary<string, string>(StringComparer.Ordinal);
			List<string> removed = new List<string>();
			foreach (KeyValuePair<string, string> path in wanted)
			{
				bool had = mod.sent.TryGetValue(path.Key, out string before);
				if (path.Value != null && (!had || before != path.Value))
				{
					files[path.Key] = path.Value;
				}
				else if (path.Value == null && (!had || before != null))
				{
					removed.Add(path.Key);
				}
			}
			List<string> touched = mod.touched.Where(t => !files.ContainsKey(t)).ToList();
			mod.touched.Clear();
			if (files.Count == 0 && removed.Count == 0 && touched.Count == 0)
			{
				mod.resending = false;
				Raise();
				return;
			}
			foreach (KeyValuePair<string, string> path in wanted)
			{
				mod.sent[path.Key] = path.Value;
			}
			mod.sentAt = now;
			bool quiet = mod.resending;
			mod.resending = false;
			Debug.Log("STUDIO_LIVE apply " + Path.GetFileName(mod.root) + ": files " + string.Join(", ", files.Keys) + (removed.Count > 0 ? "; removed " + string.Join(", ", removed) : "") + (touched.Count > 0 ? "; touched " + touched.Count : ""));
			int id = 0;
			id = link.Apply(Path.GetFileName(mod.root), files, touched, removed, reply => Applied(mod, id, quiet, reply));
			mod.inFlight = id;
			mod.quietFlight = quiet;
			Raise();
		}

		/// <summary>The game's answer to an apply: refreshed (what it refreshed kept for the screens, unless it only sent again what a reload dropped: quiet, the reload's words stay), or failed (what was laid over counts as unknown, so the next change sends everything again).</summary>
		private void Applied(ModLive mod, int id, bool quiet, GameReply reply)
		{
			if (disposed || (mod.inFlight != id && mod.inFlight != 0))
			{
				return;
			}
			mod.inFlight = 0;
			mod.quietFlight = false;
			Answers++;
			if (reply.Ok)
			{
				if (!quiet || mod.last == null)
				{
					mod.last = new LiveStatus { State = LiveState.Refreshed, Refresh = reply.Refresh };
				}
				StudioEvents.Raise("live.refreshed");
			}
			else
			{
				mod.sent.Clear();
				mod.last = reply.FromGame ? new LiveStatus { State = LiveState.Failed, Why = reply.Why } : null;
				Debug.LogWarning("STUDIO_LIVE the game didn't take the change: " + reply.Why);
			}
			Settle(mod, reply);
			Raise();
		}

		/// <summary>The game's answer to a save's reload: what it refreshed kept for the screens; what is still unsaved goes again.</summary>
		private void Reloaded(ModLive mod, int id, GameReply reply)
		{
			if (disposed || (mod.inFlight != id && mod.inFlight != 0))
			{
				return;
			}
			mod.inFlight = 0;
			mod.reloading = false;
			mod.reloadAnswered = Clock();
			Answers++;
			mod.last = reply.Ok ? new LiveStatus { State = LiveState.Refreshed, Refresh = SavedNews(mod, reply.Refresh), AfterSave = true } : reply.FromGame ? new LiveStatus { State = LiveState.Failed, Why = reply.Why } : null;
			Settle(mod, reply);
			Resend(mod);
			Raise();
		}

		/// <summary>Calls what waited for a mod's last request to be answered.</summary>
		private static void Settle(ModLive mod, GameReply reply)
		{
			List<Action<GameReply>> waiting = mod.settled.ToList();
			mod.settled.Clear();
			foreach (Action<GameReply> then in waiting)
			{
				try
				{
					then(reply);
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		}

		/// <summary>A source changed: its mod's changes go after the burst.</summary>
		private void SourceChanged(string modRoot)
		{
			ModLive mod = Mod(modRoot);
			mod.resends = 0;
			mod.resending = false;
			Mark(mod, true);
		}

		/// <summary>Files rewritten on disk: they go as touched with the mod's next changes.</summary>
		private void SourceTouched(string modRoot, IReadOnlyList<string> fullPaths)
		{
			ModLive mod = Mod(modRoot);
			foreach (string path in fullPaths.Select(p => LiveFiles.InMod(mod.root, p)).Where(p => p != null))
			{
				mod.touched.Add(path);
			}
			mod.resending = false;
			Mark(mod, true);
		}

		/// <summary>A source was saved: the game reads its files again.</summary>
		private void SourceSaved(string modRoot, IReadOnlyList<string> fullPaths)
		{
			Saved(modRoot, fullPaths);
		}

		/// <summary>The game connected or went: what was laid over is forgotten (a game connecting has none; one gone drops it); one connecting gets what is unsaved.</summary>
		private void ConnectionChanged()
		{
			foreach (ModLive mod in mods.Values)
			{
				mod.sent.Clear();
				mod.touched.Clear();
				mod.inFlight = 0;
				mod.quietFlight = false;
				mod.reloading = false;
				mod.last = null;
				mod.dirty = false;
				mod.resending = false;
				mod.waiting = false;
				mod.resends = 0;
				if (link != null && link.Connected)
				{
					Mark(mod, false);
				}
			}
			Raise();
		}

		/// <summary>The game refreshed in place: after a reload or its F5 (not an apply, whose answer says it) what was laid over the mods is dropped, so what is still unsaved goes again, and the screens say what was refreshed; a later refresh (the atlas drawn at rest for a change that waited) becomes the news of the mods whose last answer said it waited, nothing sent again.</summary>
		private void GameRefreshed(GameRefresh refresh)
		{
			if (refresh.Later)
			{
				foreach (ModLive mod in mods.Values.Where(m => m.last != null && m.last.State == LiveState.Refreshed && m.last.Refresh != null && m.last.Refresh.AtRest.Count > 0))
				{
					mod.last = new LiveStatus { State = LiveState.Refreshed, Refresh = refresh, AfterSave = mod.last.AfterSave };
				}
				Raise();
				return;
			}
			if (refresh.Cause == GameRefresh.Apply)
			{
				return;
			}
			foreach (ModLive mod in mods.Values)
			{
				bool answered = refresh.Cause == GameRefresh.Reload && Clock() - mod.reloadAnswered < SameReloadSeconds;
				if (mod.reloading || answered)
				{
					mod.last = new LiveStatus { State = LiveState.Refreshed, Refresh = SavedNews(mod, refresh), AfterSave = true };
					mod.reloadAnswered = double.MinValue / 2;
					continue;
				}
				mod.sent.Clear();
				if (mod.inFlight == 0)
				{
					mod.last = new LiveStatus { State = LiveState.Refreshed, Refresh = refresh };
				}
				Resend(mod);
			}
			Raise();
		}

		/// <summary>What a save's reload refreshed, as that save's news: the units and heroes of the mod's other open things still unsaved (ILiveUnits) left out, as the reload read their files only because they were laid over the game's and they go again at once as they were (A8-05: "Saved: EightWanderer updated on the roster" on another character's workbench, for a new character kept unsaved).</summary>
		private static GameRefresh SavedNews(ModLive mod, GameRefresh refresh)
		{
			List<ILiveUnits> unsaved = LiveSources.Of(mod.root).OfType<ILiveUnits>().Where(u => u.Unsaved).ToList();
			return unsaved.Count == 0 || refresh == null ? refresh : refresh.Without(id => unsaved.Any(u => u.Is(id)));
		}

		/// <summary>After the game dropped what was laid over a mod, sends what is still unsaved again (at most MostResends times in ResendWindowSeconds without a change in between, so a game that keeps dropping it can't make a loop).</summary>
		private void Resend(ModLive mod)
		{
			double now = Clock();
			if (now - mod.resendWindow > ResendWindowSeconds)
			{
				mod.resendWindow = now;
				mod.resends = 0;
			}
			if (++mod.resends > MostResends)
			{
				Debug.LogWarning("STUDIO_LIVE the game dropped what was laid over " + Path.GetFileName(mod.root) + " " + MostResends + " times in " + ResendWindowSeconds + " s; not sending it again until the next change");
				return;
			}
			bool before = mod.dirty;
			Mark(mod, false);
			mod.resending = !before || mod.resending;
		}

		/// <summary>Marks a mod's changes to go after the burst (a change by the modder starts or extends the burst; others go at once).</summary>
		private void Mark(ModLive mod, bool byModder)
		{
			double now = Clock();
			if (!mod.dirty)
			{
				mod.dirty = true;
				mod.firstChange = byModder ? now : now - MostWaitSeconds;
			}
			mod.lastChange = byModder ? now : Math.Min(mod.lastChange, now - DebounceSeconds);
			Raise();
		}

		/// <summary>Whether the connected game reads mods from another folder than the one a mod is in.</summary>
		private bool ReadsAnotherFolder(string modRoot)
		{
			return link != null && link.Connected && LinkBar.ReadsAnotherFolder(link.State.ModsFolder, Path.GetDirectoryName(modRoot));
		}

		/// <summary>A mod's state, made the first time.</summary>
		private ModLive Mod(string modRoot)
		{
			string key = Key(modRoot);
			if (!mods.TryGetValue(key, out ModLive mod))
			{
				mods[key] = mod = new ModLive { root = key, lastChange = double.MinValue / 2, reloadAnswered = double.MinValue / 2 };
			}
			return mod;
		}

		/// <summary>Raises Updated, logging a handler's exception.</summary>
		private void Raise()
		{
			if (disposed || Updated == null)
			{
				return;
			}
			foreach (Delegate handler in Updated.GetInvocationList())
			{
				try
				{
					((Action)handler)();
				}
				catch (Exception exception)
				{
					Debug.LogException(exception);
				}
			}
		}

		/// <summary>A mod's live changes: what was laid over its files in the game (path to text, null for taken away), files touched since, the burst waiting, the request the game is answering, and how it stands.</summary>
		private sealed class ModLive
		{
			/// <summary>The mod's folder (its key).</summary>
			public string root;

			/// <summary>What was laid over its files in the game: path to text, null for a path taken away.</summary>
			public readonly Dictionary<string, string> sent = new Dictionary<string, string>(StringComparer.Ordinal);

			/// <summary>Paths rewritten on disk since the last apply.</summary>
			public readonly HashSet<string> touched = new HashSet<string>(StringComparer.Ordinal);

			/// <summary>Who waits for the request the game is answering.</summary>
			public readonly List<Action<GameReply>> settled = new List<Action<GameReply>>();

			/// <summary>Whether changes wait for their burst to end.</summary>
			public bool dirty;

			/// <summary>Whether changes wait for live changes to resume.</summary>
			public bool waiting;

			/// <summary>Whether what waits is only what a reload dropped, sent again (the screens keep saying what the reload did).</summary>
			public bool resending;

			/// <summary>Whether the request the game is answering is such a sending again.</summary>
			public bool quietFlight;

			/// <summary>When the burst's first change came.</summary>
			public double firstChange;

			/// <summary>When the burst's last change came.</summary>
			public double lastChange;

			/// <summary>The request the game is answering (0: none).</summary>
			public int inFlight;

			/// <summary>Whether that request is a save's reload.</summary>
			public bool reloading;

			/// <summary>When it was sent.</summary>
			public double sentAt;

			/// <summary>When the last save's reload was answered.</summary>
			public double reloadAnswered;

			/// <summary>How it stood after the last answer, or null.</summary>
			public LiveStatus last;

			/// <summary>How many times what is unsaved was sent again after the game dropped it, in this window.</summary>
			public int resends;

			/// <summary>When the window of resends started.</summary>
			public double resendWindow;
		}
	}
}
