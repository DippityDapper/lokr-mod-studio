using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Lokr.Studio
{
	/// <summary>What the art demo measured, written as JSON for the script that drove it.</summary>
	[Serializable]
	public sealed class ArtDemoSummary
	{
		/// <summary>The source read.</summary>
		public string source;
		/// <summary>The unit's folder written.</summary>
		public string folder;
		/// <summary>Milliseconds the first import spent reading and drawing.</summary>
		public double readMs;
		/// <summary>Milliseconds the first import spent writing.</summary>
		public double writeMs;
		/// <summary>Files the first import wrote.</summary>
		public int written;
		/// <summary>The animations the first import found.</summary>
		public List<string> animations = new List<string>();
		/// <summary>Every note of every import, as log lines.</summary>
		public List<string> notes = new List<string>();
		/// <summary>Milliseconds the game's flipbook loader took on the first import's unit.</summary>
		public double gameLoadMs;
		/// <summary>What the game's loader made of it: parts, animations including stand-ins.</summary>
		public string gameLoad;
		/// <summary>Each update after a change.</summary>
		public List<ArtDemoUpdate> updates = new List<ArtDemoUpdate>();
		/// <summary>Frames the player ran while watching.</summary>
		public int frames;
		/// <summary>The longest time between two frames while watching, in milliseconds (Poll runs once a frame).</summary>
		public double longestFrameMs;
		/// <summary>Problems that fail the demo.</summary>
		public List<string> failures = new List<string>();
	}

	/// <summary>One update the art demo saw.</summary>
	[Serializable]
	public sealed class ArtDemoUpdate
	{
		/// <summary>The files that changed.</summary>
		public string files;
		/// <summary>The animations read again.</summary>
		public string reread;
		/// <summary>Milliseconds from the save to the unit written.</summary>
		public double saveToWrittenMs;
		/// <summary>Milliseconds from the save to the watcher seeing it.</summary>
		public double seenMs;
		/// <summary>Milliseconds the files took to settle (and retries waited).</summary>
		public double settledMs;
		/// <summary>Milliseconds reading and drawing.</summary>
		public double readMs;
		/// <summary>Milliseconds writing.</summary>
		public double writeMs;
		/// <summary>Reads that failed first.</summary>
		public int retries;
		/// <summary>Files written.</summary>
		public int written;
		/// <summary>Files left as they were.</summary>
		public int unchanged;
		/// <summary>Files and folders taken out.</summary>
		public int removed;
		/// <summary>Milliseconds the game's loader took on the unit written (0 when nothing changed).</summary>
		public double gameLoadMs;
	}

	/// <summary>In a player started with -art-demo SOURCE MODFOLDER [-art-unit NAME] [-art-demo-for SECONDS] [-art-demo-updates N] [-art-demo-report FILE]: in place of the program's screens, imports the art (a .kra file, a folder of them or of PNG frames) into the mod folder as a flipbook unit, builds it with the game's own flipbook loader (ModFlipbooks), then watches the source and does both again on each save, logging ART_DEMO lines with the timings and each note in codes and in words; quits after the seconds (60 by default) or updates asked for, writing the summary as JSON (exit 1 when something failed).</summary>
	public sealed class ArtDemo : MonoBehaviour
	{
		/// <summary>The command-line flag naming the source and the mod folder.</summary>
		public const string Flag = "-art-demo";

		private string source;

		private string modFolder;

		private string unit;

		private float seconds = 60f;

		private int wanted = -1;

		private string reportFile;

		private ArtWatcher watcher;

		private readonly Stopwatch life = new Stopwatch();

		private readonly ArtDemoSummary summary = new ArtDemoSummary();

		private bool finished;

		private double lastFrameMs = -1;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void FromCommandLine()
		{
			string[] args = Environment.GetCommandLineArgs();
			int at = Array.IndexOf(args, Flag);
			if (Application.isEditor || at < 0 || at + 2 >= args.Length || FindObjectOfType<ArtDemo>() != null)
			{
				return;
			}
			ArtDemo demo = new GameObject("Art demo").AddComponent<ArtDemo>();
			DontDestroyOnLoad(demo.gameObject);
			demo.source = Path.GetFullPath(args[at + 1]);
			demo.modFolder = Path.GetFullPath(args[at + 2]);
			demo.unit = After(args, "-art-unit");
			string forSeconds = After(args, "-art-demo-for");
			if (forSeconds != null)
			{
				demo.seconds = float.Parse(forSeconds, System.Globalization.CultureInfo.InvariantCulture);
			}
			string updates = After(args, "-art-demo-updates");
			if (updates != null)
			{
				demo.wanted = int.Parse(updates, System.Globalization.CultureInfo.InvariantCulture);
			}
			string report = After(args, "-art-demo-report");
			demo.reportFile = report != null ? Path.GetFullPath(report) : null;
		}

		private static string After(string[] args, string flag)
		{
			int at = Array.IndexOf(args, flag);
			return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
		}

		private void Awake()
		{
			Application.targetFrameRate = 60;
			RemoveProgram();
		}

		/// <summary>Takes the program's own window away (its object may be made before or after the demo's).</summary>
		private static void RemoveProgram()
		{
			foreach (StudioApp app in FindObjectsOfType<StudioApp>())
			{
				DestroyImmediate(app.gameObject);
			}
		}

		private IEnumerator Start()
		{
			RemoveProgram();
			yield return null;
			life.Start();
			try
			{
				ArtImporter importer = new ArtImporter(source, modFolder, unit);
				watcher = new ArtWatcher(importer);
				watcher.Updated += OnUpdated;
				ArtImportReport first = watcher.Start();
				summary.source = source;
				summary.folder = first.Folder;
				summary.readMs = first.ReadMs;
				summary.writeMs = first.WriteMs;
				summary.written = first.Written.Count;
				foreach (ArtAnimationInfo a in first.Animations)
				{
					summary.animations.Add(a.Name + " " + a.Frames + "f " + a.Fps + "fps" + (a.Scene != null ? " scene" : "") + (a.Alias ? " alias:" + a.ArtistName : ""));
				}
				Debug.Log("ART_DEMO import " + source + " -> " + first.Folder + ": read " + first.ReadMs.ToString("F1") + " ms, written " + first.WriteMs.ToString("F1") + " ms, " + first.Written.Count + " files written, " + first.Unchanged + " unchanged, " + first.Animations.Count + " animations (" + string.Join(", ", summary.animations) + "), frames " + first.FrameWidth + "x" + first.FrameHeight + ", fps " + first.Fps + ", pivot " + first.PivotX.ToString("F4") + "," + first.PivotY.ToString("F4") + ", filter " + first.Filter);
				Notes(first);
				summary.gameLoad = GameLoad(first, out summary.gameLoadMs);
				Debug.Log("ART_DEMO watching " + source + " (poll " + watcher.PollMs + " ms, stable " + watcher.StableMs + " ms)");
			}
			catch (Exception e)
			{
				summary.failures.Add("start: " + e);
				Debug.LogError("ART_DEMO failed " + e);
				Finish();
			}
		}

		private void Update()
		{
			if (finished || watcher == null)
			{
				return;
			}
			double now = life.Elapsed.TotalMilliseconds;
			if (lastFrameMs >= 0)
			{
				summary.longestFrameMs = Math.Max(summary.longestFrameMs, now - lastFrameMs);
			}
			lastFrameMs = now;
			summary.frames++;
			try
			{
				watcher.Poll();
			}
			catch (Exception e)
			{
				summary.failures.Add("poll: " + e);
				Debug.LogError("ART_DEMO failed " + e);
				Finish();
				return;
			}
			if (life.Elapsed.TotalSeconds >= seconds || (wanted >= 0 && summary.updates.Count >= wanted))
			{
				Finish();
			}
		}

		private void OnUpdated(ArtUpdate u)
		{
			ArtImportReport r = u.Report;
			ArtDemoUpdate d = new ArtDemoUpdate
			{
				files = string.Join(", ", u.Files.ConvertAll(Path.GetFileName).ToArray()),
				reread = string.Join(", ", r.Reread.ToArray()),
				saveToWrittenMs = u.SaveToWrittenMs,
				seenMs = u.SeenAfterSaveMs,
				settledMs = u.SettledMs,
				readMs = r.ReadMs,
				writeMs = r.WriteMs,
				retries = u.Retries,
				written = r.Written.Count,
				unchanged = r.Unchanged,
				removed = r.Removed.Count
			};
			Debug.Log("ART_DEMO update " + (summary.updates.Count + 1) + " at " + u.DoneUtc.ToLocalTime().ToString("HH:mm:ss.fff") + ": " + d.files + " -> written " + d.saveToWrittenMs.ToString("F0") + " ms after the save (seen " + d.seenMs.ToString("F0") + " ms after it, settled " + d.settledMs.ToString("F0") + " ms, read " + d.readMs.ToString("F1") + " ms, written " + d.writeMs.ToString("F1") + " ms, retries " + d.retries + "), read again: " + d.reread + "; " + d.written + " files written, " + d.unchanged + " unchanged, " + d.removed + " removed");
			Notes(r);
			if (r.Changed)
			{
				GameLoad(r, out d.gameLoadMs);
			}
			summary.updates.Add(d);
		}

		/// <summary>Logs each note in codes and in the language in use.</summary>
		private void Notes(ArtImportReport r)
		{
			foreach (ArtNote n in r.Notes.All)
			{
				string line = n + " | " + StudioText.Sentence(ArtWords.Text(n));
				summary.notes.Add(line);
				Debug.Log("ART_DEMO note " + line);
			}
		}

		/// <summary>Builds the written unit with the game's own flipbook loader, as the game and the stage load it; returns what it made, or why it refused (a failure unless the import already said the game can't use it).</summary>
		private string GameLoad(ArtImportReport r, out double ms)
		{
			Stopwatch sw = Stopwatch.StartNew();
			try
			{
				ModFlipbooks.Built built = ModFlipbooks.Build(r.Folder, r.Unit);
				ms = sw.Elapsed.TotalMilliseconds;
				string said = built.sprites.Count + " parts in a " + built.atlas.width + "x" + built.atlas.height + " atlas, " + built.fellBack.Count + " stand-ins (" + string.Join(", ", built.fellBack.ConvertAll(f => f.missing + "<-" + f.plays).ToArray()) + ")";
				Debug.Log("ART_DEMO game loader " + ms.ToString("F1") + " ms: " + said);
				foreach (Sprite s in built.sprites)
				{
					Destroy(s);
				}
				Destroy(built.atlas);
				return said;
			}
			catch (FormatException e)
			{
				ms = sw.Elapsed.TotalMilliseconds;
				Debug.Log("ART_DEMO game loader refused: " + e.Message);
				if (!r.HasErrors)
				{
					summary.failures.Add("the game's loader refused a unit the import found no error in: " + e.Message);
				}
				return "refused: " + e.Message;
			}
		}

		private void Finish()
		{
			if (finished)
			{
				return;
			}
			finished = true;
			try
			{
				watcher?.Wait();
			}
			catch (Exception e)
			{
				summary.failures.Add("wait: " + e);
			}
			if (wanted >= 0 && summary.updates.Count < wanted)
			{
				summary.failures.Add("saw " + summary.updates.Count + " updates of the " + wanted + " expected");
			}
			if (reportFile != null)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(reportFile));
				File.WriteAllText(reportFile, JsonUtility.ToJson(summary, true));
			}
			Debug.Log("ART_DEMO done: " + summary.updates.Count + " updates, " + summary.failures.Count + " failures, " + summary.frames + " frames in " + life.Elapsed.TotalSeconds.ToString("F1") + " s (longest " + summary.longestFrameMs.ToString("F0") + " ms)" + (reportFile != null ? ", summary " + reportFile : ""));
			foreach (string f in summary.failures)
			{
				Debug.Log("ART_DEMO failure " + f);
			}
			Application.Quit(summary.failures.Count > 0 ? 1 : 0);
		}
	}
}
