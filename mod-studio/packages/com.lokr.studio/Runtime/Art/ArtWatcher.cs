using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Lokr.Studio.Art
{
	/// <summary>One import the watcher ran after the art changed: the report, the files that changed, and how long each step took from the save.</summary>
	public sealed class ArtUpdate
	{
		/// <summary>What the import did.</summary>
		public ArtImportReport Report;
		/// <summary>The source files that changed (saved, added or removed).</summary>
		public readonly List<string> Files = new List<string>();
		/// <summary>When the newest of them was saved (UTC, as the file system says; when it was seen for files removed).</summary>
		public DateTime SavedUtc;
		/// <summary>When the watcher first saw the change (UTC).</summary>
		public DateTime SeenUtc;
		/// <summary>When the import started, the files having settled (UTC).</summary>
		public DateTime StartedUtc;
		/// <summary>When the unit was written (UTC).</summary>
		public DateTime DoneUtc;
		/// <summary>How many reads failed first (a file still being saved).</summary>
		public int Retries;

		/// <summary>Milliseconds from the save to the unit written.</summary>
		public double SaveToWrittenMs { get { return (DoneUtc - SavedUtc).TotalMilliseconds; } }
		/// <summary>Milliseconds from the save to the watcher seeing it.</summary>
		public double SeenAfterSaveMs { get { return (SeenUtc - SavedUtc).TotalMilliseconds; } }
		/// <summary>Milliseconds the files took to settle (and retries waited).</summary>
		public double SettledMs { get { return (StartedUtc - SeenUtc).TotalMilliseconds; } }
		/// <summary>Whether the unit's files changed, so the stage should load it again.</summary>
		public bool UnitChanged { get { return Report != null && Report.Changed; } }
	}

	/// <summary>Watches an art source (a unit's, or an effect's or projectile's: any IArtImporter) by polling its files' sizes and times (FileSystemWatcher is unreliable on Mono and some file systems): call Poll from the program's update loop. Once the files stop changing (StableMs, every file of the source together, so a folder of PNG frames written at once is one change) it imports again (on a worker thread unless Background is off), trying again on a file that can't be read yet (a half-written file) every RetryMs up to MaxRetries, and raises Updated from Poll with what changed and how long it took. Art program backups (file.kra~) and hidden files are ignored.</summary>
	public sealed class ArtWatcher
	{
		/// <summary>The importer run on each change.</summary>
		public readonly IArtImporter Importer;
		/// <summary>How often Poll looks at the files, in milliseconds (it does nothing between).</summary>
		public int PollMs = 50;
		/// <summary>How long the files must stay the same before importing, in milliseconds.</summary>
		public int StableMs = 150;
		/// <summary>How long to wait before reading again a file that couldn't be read, in milliseconds.</summary>
		public int RetryMs = 150;
		/// <summary>Reads again this many times before the import goes ahead with the file noted as unreadable.</summary>
		public int MaxRetries = 20;
		/// <summary>Import on a worker thread (Poll stays quick); off, Poll imports itself.</summary>
		public bool Background = true;
		/// <summary>Raised from Poll after each import that followed a change.</summary>
		public event Action<ArtUpdate> Updated;

		/// <summary>The files as last seen: size and last write time.</summary>
		Dictionary<string, long[]> stamps = new Dictionary<string, long[]>(StringComparer.Ordinal);
		/// <summary>Files changed since the last import began.</summary>
		readonly HashSet<string> pending = new HashSet<string>(StringComparer.Ordinal);
		/// <summary>When the pending change was first seen.</summary>
		DateTime pendingSeen;
		/// <summary>Time since a file last looked different.</summary>
		readonly Stopwatch quiet = new Stopwatch();
		/// <summary>Time since Poll last looked.</summary>
		readonly Stopwatch sinceLook = new Stopwatch();
		/// <summary>Failed reads of the pending change.</summary>
		int retries;
		/// <summary>An import running on the worker, or null.</summary>
		Thread worker;
		/// <summary>Imports finished on the worker (a null report: a file couldn't be read yet), waiting for Poll.</summary>
		readonly Queue<KeyValuePair<ArtUpdate, ArtImportReport>> done = new Queue<KeyValuePair<ArtUpdate, ArtImportReport>>();
		/// <summary>An exception the worker met, raised again from Poll.</summary>
		Exception failure;
		/// <summary>Whether the unit is to be written again from the last reading (its settings changed), once no import runs.</summary>
		bool rewrite;

		/// <summary>A watcher running an importer.</summary>
		public ArtWatcher(IArtImporter importer)
		{
			Importer = importer;
		}

		/// <summary>Whether an import is running.</summary>
		public bool Busy { get { return worker != null; } }

		/// <summary>Imports once now (on the calling thread) and starts watching from the files as they are.</summary>
		public ArtImportReport Start()
		{
			Watch();
			return Importer.Import();
		}

		/// <summary>Starts watching from the files as they are and imports once on the worker thread (on Poll's when Background is off), so a big file doesn't hold up the program: Poll raises that import as an update with no files.</summary>
		public void Begin()
		{
			Watch();
			DateTime now = DateTime.UtcNow;
			Run(new ArtUpdate { SavedUtc = now, SeenUtc = now, StartedUtc = now }, () => Importer.Import());
		}

		/// <summary>Writes the unit again from the art as last read (after its settings changed, such as its detail), from the next Poll once no import runs (on the worker thread unless Background is off), raised as an update with no files.</summary>
		public void Rewrite()
		{
			rewrite = true;
		}

		/// <summary>Starts watching from the files as they are without importing (what they make was just written, or is already up to date).</summary>
		public void Resume()
		{
			Watch();
		}

		/// <summary>Takes the files as they are as unchanged.</summary>
		void Watch()
		{
			stamps = ArtSources.Stamps(Importer.Source);
			pending.Clear();
			retries = 0;
			sinceLook.Reset();
			sinceLook.Start();
		}

		/// <summary>Looks at the files (at most every PollMs), starts an import once a change has settled, and raises Updated for imports that finished; call it from the program's update loop.</summary>
		public void Poll()
		{
			RaiseFinished();
			if (sinceLook.IsRunning && sinceLook.ElapsedMilliseconds < PollMs)
				return;
			sinceLook.Reset();
			sinceLook.Start();
			Look();
			if (rewrite && worker == null && pending.Count == 0)
			{
				rewrite = false;
				DateTime now = DateTime.UtcNow;
				Run(new ArtUpdate { SavedUtc = now, SeenUtc = now, StartedUtc = now }, () => Importer.Import(new List<string>(), true));
				return;
			}
			if (pending.Count == 0 || worker != null)
				return;
			if (quiet.ElapsedMilliseconds < (retries > 0 ? RetryMs : StableMs))
				return;
			List<string> files = new List<string>(pending);
			files.Sort(StringComparer.Ordinal);
			pending.Clear();
			ArtUpdate update = new ArtUpdate { SeenUtc = pendingSeen, StartedUtc = DateTime.UtcNow, Retries = retries };
			update.Files.AddRange(files);
			update.SavedUtc = SavedTime(files, pendingSeen);
			bool lastTry = retries >= MaxRetries;
			Run(update, () => Importer.Import(files, lastTry));
		}

		/// <summary>Runs an import on the worker thread (on this one when Background is off), keeping its result for Poll.</summary>
		void Run(ArtUpdate update, Func<ArtImportReport> import)
		{
			if (!Background)
			{
				Finish(update, import());
				RaiseFinished();
				return;
			}
			Thread t = new Thread(() =>
			{
				try
				{
					Finish(update, import());
				}
				catch (Exception e)
				{
					lock (done)
						failure = e;
				}
			});
			t.IsBackground = true;
			t.Name = "Art import";
			worker = t;
			t.Start();
		}

		/// <summary>Waits for a running import to end (for tests and for quitting).</summary>
		public void Wait()
		{
			Thread t = worker;
			if (t != null)
				t.Join();
			RaiseFinished();
		}

		/// <summary>Stops watching (its art is no longer used): waits for a running import to end and drops every import ended and change seen, raising nothing.</summary>
		public void Stop()
		{
			Thread t = worker;
			if (t != null)
				t.Join();
			lock (done)
			{
				done.Clear();
				failure = null;
			}
			worker = null;
			rewrite = false;
			pending.Clear();
		}

		/// <summary>Compares the files with how they were last seen, adding those saved, added or removed to the pending change.</summary>
		void Look()
		{
			Dictionary<string, long[]> now = ArtSources.Stamps(Importer.Source);
			bool changed = false;
			foreach (KeyValuePair<string, long[]> kv in now)
			{
				long[] before;
				if (!stamps.TryGetValue(kv.Key, out before) || before[0] != kv.Value[0] || before[1] != kv.Value[1])
				{
					Pend(kv.Key);
					changed = true;
				}
			}
			foreach (string f in stamps.Keys)
				if (!now.ContainsKey(f))
				{
					Pend(f);
					changed = true;
				}
			stamps = now;
			if (changed)
			{
				quiet.Reset();
				quiet.Start();
			}
		}

		/// <summary>Adds a file to the pending change, noting when the change began.</summary>
		void Pend(string file)
		{
			if (pending.Count == 0)
				pendingSeen = DateTime.UtcNow;
			pending.Add(file);
		}

		/// <summary>Keeps an ended import for Poll (from the worker thread, or Poll's own).</summary>
		void Finish(ArtUpdate update, ArtImportReport report)
		{
			update.DoneUtc = DateTime.UtcNow;
			lock (done)
				done.Enqueue(new KeyValuePair<ArtUpdate, ArtImportReport>(update, report));
		}

		/// <summary>Handles ended imports on Poll's thread: one that couldn't read a file yet puts its files back to wait RetryMs; the others raise Updated; an exception the worker met is thrown again.</summary>
		void RaiseFinished()
		{
			while (true)
			{
				KeyValuePair<ArtUpdate, ArtImportReport> item;
				Exception e;
				bool any;
				lock (done)
				{
					e = failure;
					failure = null;
					any = done.Count > 0;
					item = any ? done.Dequeue() : default(KeyValuePair<ArtUpdate, ArtImportReport>);
				}
				if (e != null)
				{
					worker = null;
					throw new InvalidOperationException("The art import failed", e);
				}
				if (!any)
					return;
				worker = null;
				ArtUpdate u = item.Key;
				if (item.Value == null)
				{
					retries++;
					foreach (string f in u.Files)
					{
						if (pending.Count == 0)
							pendingSeen = u.SeenUtc;
						pending.Add(f);
					}
					quiet.Reset();
					quiet.Start();
					continue;
				}
				retries = 0;
				u.Report = item.Value;
				Action<ArtUpdate> handler = Updated;
				if (handler != null)
					handler(u);
			}
		}

		/// <summary>When the newest of the changed files still there was saved, or a fallback when none is.</summary>
		static DateTime SavedTime(List<string> files, DateTime fallback)
		{
			DateTime newest = DateTime.MinValue;
			foreach (string f in files)
			{
				DateTime w = ArtFileTimes.LastWriteUtc(f);
				if (w > newest)
					newest = w;
			}
			return newest == DateTime.MinValue ? fallback : newest;
		}
	}
}
