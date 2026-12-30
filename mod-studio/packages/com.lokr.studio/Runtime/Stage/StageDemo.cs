using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.Legends;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using Path = System.IO.Path;

namespace Lokr.Studio
{
	/// <summary>The stage's demo, started in the program's player with -stage-demo in place of the program's screens: the game's Gerald and an orc warrior face each other on the stage, Gerald's attack is aimed (its reach and target tinted) and cast for real through Rules, casts run again while the stage animates to prove both keep working, the cast is played on the stage, and one unit is reloaded after an edit (a small mod the demo writes in a folder of its own); STAGE_DEMO log lines give the timings, and with -stage-capture DIR it saves pictures and quits (exit 1 when a check failed); otherwise the stage fills the window (a click picks a hex and an actor, Space casts again).</summary>
	public sealed class StageDemo : MonoBehaviour
	{
		/// <summary>The command-line option starting the demo.</summary>
		public const string Option = "-stage-demo";

		/// <summary>The command-line option naming the folder the pictures go in (not -capture, which the program's own capture takes).</summary>
		public const string CaptureOption = "-stage-capture";

		/// <summary>The base game's melee hero, at level 1.</summary>
		public const string Gerald = "RLHumanGeraldLightSeekerLvl1";

		/// <summary>The base game's common orc enemy.</summary>
		public const string Orc = "OrcWarrior";

		/// <summary>The demo mod's own unit, an orc warrior of its own stats.</summary>
		public const string Brute = "StudioDemoBrute";

		/// <summary>Gerald's hex.</summary>
		public static readonly BoardHex GeraldHex = new BoardHex(5, 4);

		/// <summary>The orc's hex, next to Gerald's.</summary>
		public static readonly BoardHex OrcHex = new BoardHex(6, 4);

		/// <summary>The demo mod's unit's hex.</summary>
		public static readonly BoardHex BruteHex = new BoardHex(7, 3);

		/// <summary>The rate time steps at while pictures are taken.</summary>
		public const int CaptureRate = 30;

		/// <summary>Casts run while the stage animates, one a frame.</summary>
		public const int SafetyCasts = 45;

		private StudioStage stage;

		private StudioContent content;

		private CastRecord cast;

		private string modsRoot;

		private string capture;

		private int failures;

		private bool interactive;

		private RawImage picture;

		private object eventsAtStart;

		private CastRecord aimed;

		private int listenersAtStart;

		/// <summary>Starts the demo instead of the program's screens when the command line asks for it.</summary>
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void StartWhenAsked()
		{
			if (Environment.GetCommandLineArgs().Contains(Option) && FindObjectOfType<StageDemo>() == null)
			{
				new GameObject("Stage demo").AddComponent<StageDemo>();
			}
		}

		/// <summary>Gerald's default attack on the orc next to him, as the demo asks the rules for it.</summary>
		public static CastRequest GeraldSwings()
		{
			return new CastRequest { name = "gerald_default_attack", caster = Gerald, casterHex = GeraldHex, others = { new BoardUnit { unit = Orc, hex = OrcHex } } };
		}

		private void Awake()
		{
			RemoveProgram();
		}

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
			capture = ValueAfter(Environment.GetCommandLineArgs(), CaptureOption);
			float started = Time.realtimeSinceStartup;
			Log("STAGE_DEMO_BEGIN player up after " + Seconds(started) + ", " + Memory());
			Stopwatch watch = Stopwatch.StartNew();
			GameBundles.Ensure();
			double bundles = watch.Elapsed.TotalMilliseconds;
			modsRoot = Path.Combine(Application.temporaryCachePath, "stage-demo-mods");
			WriteDemoMod(modsRoot, 6);
			watch.Restart();
			content = StudioContent.Load(modsRoot);
			double read = watch.Elapsed.TotalMilliseconds;
			Log("STAGE_DEMO_CONTENT " + content.Times + (content.Errors.Count > 0 ? "; errors: " + string.Join(" | ", content.Errors) : ""));
			watch.Restart();
			stage = StudioStage.Create(content, 1600, 900);
			StageActor gerald = stage.Add(Gerald, GeraldHex, false);
			StageActor orc = stage.Add(Orc, OrcHex, true);
			double made = watch.Elapsed.TotalMilliseconds;
			eventsAtStart = FightGlobals.CurrentEvents;
			listenersAtStart = Events.instance.GetListeners<UnitAttackPostDamage>().Count;
			yield return null;
			stage.FrameHexes(new[] { GeraldHex, OrcHex, BruteHex });
			yield return new WaitForEndOfFrame();
			float shown = Time.realtimeSinceStartup;
			Log("STAGE_DEMO_SHOWN " + Seconds(shown) + " from the player's start, " + Ms((shown - started) * 1000f) + " from the demo's (bundles " + Ms(bundles) + ", content " + Ms(read) + ", stage and 2 units " + Ms(made) + "); " + Memory());
			foreach (StageActor actor in stage.Actors)
			{
				Log("STAGE_DEMO_ANIMATIONS " + actor.Unit + " (" + actor.Body + ", rig " + (actor.Rig != null ? actor.Rig.name : "none") + "): " + string.Join(" ", actor.Animations.Select(a => a.name + (a.kind == StageAnimationKinds.Own ? "" : "=" + a.kind + (a.plays != null && a.plays != a.name ? ":" + a.plays : "")))));
			}
			CastRecord aim = RulesCaster.Cast(content, GeraldSwings().AimOnly());
			Check(aim.answer == CastAnswers.Aimed, "aimed", aim.answer);
			stage.Highlight(aim);
			Frame(aim);
			aimed = aim;
			Log("STAGE_DEMO_AIM " + aim.answer + " reach " + aim.reach + ", range " + string.Join(" ", aim.range) + ", target " + aim.target + ", " + Ms(aim.ms));
			if (capture != null)
			{
				Directory.CreateDirectory(capture);
				Time.captureFramerate = CaptureRate;
				yield return Wait(CaptureRate / 2);
				yield return new WaitForEndOfFrame();
				Save("1-reach", stage.Picture(stage.Framed, 1600, 900));
			}
			watch.Restart();
			cast = RulesCaster.Cast(content, GeraldSwings());
			double cold = watch.Elapsed.TotalMilliseconds;
			watch.Restart();
			for (int i = 0; i < 10; i++)
			{
				RulesCaster.Cast(content, GeraldSwings());
			}
			double warm = watch.Elapsed.TotalMilliseconds / 10;
			UnitRecord hurt = cast.At(OrcHex);
			Check(cast.answer == CastAnswers.Done && hurt != null && (hurt.hits.Count > 0 || hurt.missed || hurt.dodged), "cast", JsonUtility.ToJson(cast));
			Log("STAGE_DEMO_CAST " + cast.answer + " first " + Ms(cold) + ", warm " + Ms(warm) + " (x10); " + JsonUtility.ToJson(cast));
			yield return Safety(gerald, orc);
			yield return PlayCast();
			yield return Reload();
			Log("STAGE_DEMO_DONE " + (failures == 0 ? "ok" : failures + " failed") + "; " + Memory());
			if (capture != null)
			{
				Time.captureFramerate = 0;
				Directory.Delete(modsRoot, true);
				Application.Quit(failures > 0 ? 1 : 0);
				yield break;
			}
			ShowInWindow();
			interactive = true;
		}

		private void Frame(CastRecord aim)
		{
			stage.FrameHexes(aim.range.Concat(new[] { GeraldHex, OrcHex, BruteHex }));
		}

		/// <summary>Casts again every frame while Gerald attacks over and over and the orc stands (Unity's random numbers drawn from between casts, as views draw them): every record must be the first's, the stage's views must keep the game's events object they subscribed to when the stage was made (through every cast so far), keep animating, and nothing may be logged as an error.</summary>
		private IEnumerator Safety(StageActor gerald, StageActor orc)
		{
			int errors = 0;
			Application.LogCallback count = (message, stack, type) =>
			{
				if (type == LogType.Error || type == LogType.Exception)
				{
					errors++;
				}
			};
			object events = eventsAtStart;
			int listeners = listenersAtStart;
			string signature = cast.Signature();
			HashSet<string> poses = new HashSet<string>();
			int same = 0;
			Application.logMessageReceived += count;
			Time.captureFramerate = CaptureRate;
			for (int i = 0; i < SafetyCasts; i++)
			{
				if (i % 15 == 0)
				{
					gerald.Play("Attack");
				}
				UnityEngine.Random.Range(0, 100);
				if (RulesCaster.Cast(content, GeraldSwings()).Signature() == signature)
				{
					same++;
				}
				yield return null;
				poses.Add(gerald.Pose + "|" + orc.Pose);
			}
			Application.logMessageReceived -= count;
			Time.captureFramerate = capture != null ? CaptureRate : 0;
			bool kept = ReferenceEquals(FightGlobals.CurrentEvents, events) && Events.instance.GetListeners<UnitAttackPostDamage>().Count == listeners;
			Check(same == SafetyCasts, "safety records", same + "/" + SafetyCasts);
			Check(kept, "safety events", listeners + " listeners before");
			Check(poses.Count > SafetyCasts / 3, "safety animating", poses.Count + " poses");
			Check(errors == 0, "safety errors", errors.ToString(CultureInfo.InvariantCulture));
			Log("STAGE_DEMO_SAFE " + SafetyCasts + " casts while the stage animated: " + same + " records the same, the views' events object kept " + kept + " (" + listeners + " damage listeners), " + poses.Count + " poses seen, " + errors + " errors");
			gerald.Play(StageActor.Idle);
			yield return null;
		}

		/// <summary>Plays the cast on the stage, pictured across it.</summary>
		private IEnumerator PlayCast()
		{
			StageCast played = stage.Play(cast);
			float seconds = Mathf.Max(cast.castFrames / StageCast.FramesPerSecond, 0.5f) + StageNumber.Seconds;
			int frames = Mathf.RoundToInt(seconds * CaptureRate);
			int shots = 0;
			for (int frame = 0; !played.Done && frame < frames * 3; frame++)
			{
				if (capture != null && shots < 8 && frame % Mathf.Max(1, frames / 8) == 0)
				{
					yield return new WaitForEndOfFrame();
					Save("2-cast-" + shots, stage.Picture(stage.Framed, 1600, 900));
					shots++;
				}
				yield return null;
			}
			Check(played.Done && played.Problem == null, "played", played.Problem ?? (played.Done ? "" : "not done"));
			if (capture != null)
			{
				yield return Wait(2);
				yield return new WaitForEndOfFrame();
				Save("2-cast-done", stage.Picture(stage.Framed, 1600, 900));
			}
			Log("STAGE_DEMO_PLAYED caster " + played.CasterPlay?.how + " " + played.CasterPlay?.played + ", floated " + string.Join(" ", played.Floated));
			stage.StandAll();
			stage.ClearHighlights();
		}

		/// <summary>The demo mod's unit changed (its health, as an unsaved edit) and read again the cheap way (its units only), then everything read again for comparison, the unit shown on the stage after.</summary>
		private IEnumerator Reload()
		{
			string file = UnitFile(modsRoot);
			Dictionary<string, string> edits = new Dictionary<string, string> { [file] = BruteJson(11) };
			StudioReload unit = content.Reload(new[] { file }, edits);
			int health = Mathf.RoundToInt(content.Unit(Brute).stats["health_max"]);
			Check(unit.keptAbilities && !unit.keptUnits && health == 11, "reload unit", health.ToString(CultureInfo.InvariantCulture));
			Stopwatch watch = Stopwatch.StartNew();
			StageActor brute = stage.Add(Brute, BruteHex, true);
			double shown = watch.Elapsed.TotalMilliseconds;
			Log("STAGE_DEMO_RELOAD_UNIT " + unit.times + " (abilities kept " + unit.keptAbilities + "), health now " + health + ", shown on the stage in " + Ms(shown));
			StudioReload art = content.Reload(new[] { Path.Combine(modsRoot, "stage-demo", "assets", "images", "x.png") });
			Log("STAGE_DEMO_RELOAD_ART " + art.times + " (units kept " + art.keptUnits + ", abilities kept " + art.keptAbilities + ")");
			StudioReload all = content.ReloadAll();
			Log("STAGE_DEMO_RELOAD_ALL " + all.times);
			Check(art.keptUnits && art.keptAbilities && !all.keptUnits && !all.keptAbilities, "reload kinds", "");
			int stale = stage.RefreshStale();
			Log("STAGE_DEMO_REFRESHED " + stale + " actors made again from the new read");
			if (capture != null)
			{
				Frame(aimed);
				yield return Wait(CaptureRate / 2);
				yield return new WaitForEndOfFrame();
				Save("3-after-reload", stage.Picture(stage.Framed, 1600, 900));
			}
			yield return null;
			Check(stage.Actor(Brute) != null && stage.Actor(Brute).ContentVersion == content.Version, "refreshed", "");
		}

		/// <summary>Writes the demo's mod (its mod.json and its unit, an orc warrior of its own health) into a mods folder, made afresh.</summary>
		private static void WriteDemoMod(string root, int health)
		{
			if (Directory.Exists(root))
			{
				Directory.Delete(root, true);
			}
			string folder = Path.Combine(root, "stage-demo");
			Directory.CreateDirectory(Path.Combine(folder, "units"));
			File.WriteAllText(Path.Combine(folder, "mod.json"), "{\"id\": \"stage-demo\", \"name\": \"Stage demo\", \"version\": \"0.0.1\", \"gameApi\": \"" + ContentApiVersion.Current + "\"}");
			File.WriteAllText(UnitFile(root), BruteJson(health));
		}

		private static string UnitFile(string root)
		{
			return Path.Combine(root, "stage-demo", "units", Brute + ".json");
		}

		private static string BruteJson(int health)
		{
			return "{ \"units\": { \"" + Brute + "\": { \"InheritsFrom\": \"" + Orc + "\", \"UniqueId\": \"" + Brute + "\", \"stats\": { \"health_max\": " + health + " } } } }";
		}

		private void ShowInWindow()
		{
			Canvas canvas = new GameObject("Stage window", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
			canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			picture = new GameObject("Stage", typeof(RawImage)).GetComponent<RawImage>();
			picture.transform.SetParent(canvas.transform, false);
			picture.texture = stage.Texture;
			RectTransform rect = picture.rectTransform;
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;
			AspectRatioFitter fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
			fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
			fitter.aspectRatio = (float)stage.Texture.width / stage.Texture.height;
			Camera blank = new GameObject("Window camera").AddComponent<Camera>();
			blank.cullingMask = 0;
			blank.clearFlags = CameraClearFlags.SolidColor;
			blank.backgroundColor = Color.black;
		}

		private void Update()
		{
			if (!interactive)
			{
				return;
			}
			if (Input.GetMouseButtonDown(0))
			{
				Vector2? viewport = StudioStage.ViewportPoint(picture.rectTransform, Input.mousePosition, null);
				if (viewport.HasValue)
				{
					StagePick pick = stage.Pick(viewport.Value);
					Log("STAGE_DEMO_PICK " + (pick.onBoard ? pick.hex.ToString() : "off the board") + ", " + (pick.actor != null ? pick.actor.Unit : "no actor"));
				}
			}
			if (Input.GetKeyDown(KeyCode.Space))
			{
				stage.StandAll();
				stage.Play(RulesCaster.Cast(content, GeraldSwings()));
			}
		}

		private void Check(bool ok, string what, string detail)
		{
			if (!ok)
			{
				failures++;
				Debug.LogError("STAGE_DEMO_FAILED " + what + " " + detail);
			}
		}

		private IEnumerator Wait(int frames)
		{
			for (int i = 0; i < frames; i++)
			{
				yield return null;
			}
		}

		private void Save(string name, Texture2D image)
		{
			string path = Path.Combine(capture, name + ".png");
			File.WriteAllBytes(path, image.EncodeToPNG());
			Destroy(image);
			Log("STAGE_DEMO_CAPTURE " + path);
		}

		private void OnDestroy()
		{
			if (modsRoot != null && Directory.Exists(modsRoot) && capture == null)
			{
				Directory.Delete(modsRoot, true);
			}
		}

		private static string Memory()
		{
			string rss = "?";
			try
			{
				string line = File.ReadAllLines("/proc/self/status").FirstOrDefault(l => l.StartsWith("VmRSS:", StringComparison.Ordinal));
				string digits = line == null ? "" : new string(line.Where(char.IsDigit).ToArray());
				rss = long.TryParse(digits, out long kb) ? (kb / 1024).ToString(CultureInfo.InvariantCulture) : "?";
			}
			catch (IOException)
			{
			}
			return "RSS " + rss + " MB, Unity allocated " + Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024) + " MB";
		}

		private static string Seconds(float seconds)
		{
			return seconds.ToString("F2", CultureInfo.InvariantCulture) + " s";
		}

		private static string Ms(double ms)
		{
			return ms.ToString("F1", CultureInfo.InvariantCulture) + " ms";
		}

		private static string ValueAfter(IReadOnlyList<string> args, string option)
		{
			for (int i = 0; i + 1 < args.Count; i++)
			{
				if (args[i] == option)
				{
					return Path.GetFullPath(args[i + 1]);
				}
			}
			return null;
		}

		private static void Log(string line)
		{
			Debug.Log(line);
		}
	}
}
