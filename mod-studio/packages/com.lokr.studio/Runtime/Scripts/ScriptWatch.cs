using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Lokr.Studio.Scripts
{
	/// <summary>Watches a mod's C# files as the program watches art (ArtWatcher): Poll, called each frame by the screens showing the mod's C#, looks at the files' sizes and times every PollMs; once they have changed and then stayed the same for StableMs (a save in two writes is one change) it compiles them as the game does (ScriptCompile) on a worker thread, the references gathered first on the main thread, and raises Compiled from Poll with the result (kept as the mod's latest: ScriptCompile.Keep). One watch per mod folder (For), shared by every screen.</summary>
	public sealed class ScriptWatch
	{
		private static readonly Dictionary<string, ScriptWatch> Watches = new Dictionary<string, ScriptWatch>(StringComparer.Ordinal);

		/// <summary>How often Poll looks at the files, in milliseconds.</summary>
		public int PollMs = 250;

		/// <summary>How long the files must stay the same before they are compiled, in milliseconds.</summary>
		public int StableMs = 300;

		private readonly Stopwatch sinceLook = new Stopwatch();

		private readonly Stopwatch quiet = new Stopwatch();

		private string seen;

		private string pending;

		private Thread worker;

		private ScriptResult done;

		private ScriptWatch(string modRoot)
		{
			ModRoot = modRoot;
			seen = ScriptCompile.Stamp(modRoot);
			sinceLook.Start();
		}

		/// <summary>The mod folder watched.</summary>
		public string ModRoot { get; }

		/// <summary>Raised from Poll after each compile that followed a change, with its result.</summary>
		public event Action<ScriptResult> Compiled;

		/// <summary>Whether a compile is running, or a change is waiting to settle.</summary>
		public bool Busy => worker != null || pending != null;

		/// <summary>The watch of a mod folder (made the first time, taking its files as they are as seen).</summary>
		public static ScriptWatch For(string modRoot)
		{
			string key = ScriptCompile.Key(modRoot);
			lock (Watches)
			{
				if (!Watches.TryGetValue(key, out ScriptWatch watch))
				{
					watch = new ScriptWatch(key);
					Watches[key] = watch;
				}
				return watch;
			}
		}

		/// <summary>Forgets every watch (tests).</summary>
		public static void ForgetAll()
		{
			lock (Watches)
			{
				Watches.Clear();
			}
		}

		/// <summary>Looks at the files (at most every PollMs) and compiles them once a change has settled; raises Compiled when a compile is done. Main thread.</summary>
		public void Poll()
		{
			ScriptResult finished = null;
			lock (this)
			{
				if (done != null)
				{
					finished = done;
					done = null;
					worker = null;
				}
			}
			if (finished != null)
			{
				ScriptCompile.Keep(finished);
				seen = finished.Stamp;
				UnityEngine.Debug.Log("STUDIO_SCRIPTS compiled " + ModRoot + " in " + finished.Ms.ToString("F0") + " ms: " + finished.Errors + " errors, " + finished.Warnings + " warnings");
				Compiled?.Invoke(finished);
			}
			if (worker != null || sinceLook.ElapsedMilliseconds < PollMs)
			{
				return;
			}
			sinceLook.Restart();
			string stamp = ScriptCompile.Stamp(ModRoot);
			if (stamp == seen)
			{
				pending = null;
				return;
			}
			if (stamp != pending)
			{
				pending = stamp;
				quiet.Restart();
				return;
			}
			if (quiet.ElapsedMilliseconds >= StableMs)
			{
				pending = null;
				Begin();
			}
		}

		/// <summary>Compiles the files as they are now on the main thread, keeps the result and raises Compiled (a screen that can't wait: a new action just written).</summary>
		public ScriptResult Now()
		{
			ScriptResult result = ScriptCompile.Compile(ModRoot, ScriptCompile.References(ModRoot));
			ScriptCompile.Keep(result);
			seen = result.Stamp;
			pending = null;
			Compiled?.Invoke(result);
			return result;
		}

		/// <summary>Takes a compile made elsewhere (main thread, the files as it read them) as the latest: its files count as seen, so they aren't compiled again.</summary>
		public void Took(ScriptResult result)
		{
			if (result == null)
			{
				return;
			}
			ScriptCompile.Keep(result);
			seen = result.Stamp;
			pending = null;
		}

		private void Begin()
		{
			ScriptReferences references = ScriptCompile.References(ModRoot);
			string root = ModRoot;
			Thread thread = new Thread(() =>
			{
				ScriptResult result = ScriptCompile.Compile(root, references);
				lock (this)
				{
					done = result;
				}
			}) { IsBackground = true, Name = "Mod Studio C# compile" };
			worker = thread;
			thread.Start();
		}
	}
}
