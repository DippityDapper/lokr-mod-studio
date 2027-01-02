using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units.Abilities;
using Lokr.Studio.Sounds;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The program's one quick fight stage (StudioStage), made the first time a quick fight shows and kept (hidden while none shows), made again for another content; its effects play their own sounds (StudioStage.EffectSounds).</summary>
	public static class QuickFightStage
	{
		/// <summary>The stage's texture width.</summary>
		public const int Width = 1280;

		/// <summary>The stage's texture height.</summary>
		public const int Height = 680;

		private static StudioStage stage;

		private static object owner;

		/// <summary>The stage drawing this content, shown, for an owner (the page showing it now).</summary>
		public static StudioStage For(StudioContent content, object owner)
		{
			QuickFightStage.owner = owner;
			if (stage != null && stage.Content != content)
			{
				stage.Close();
				stage = null;
			}
			if (stage == null)
			{
				stage = StudioStage.Create(content, Width, Height);
				stage.EffectSounds = true;
			}
			stage.gameObject.SetActive(true);
			return stage;
		}

		/// <summary>Hides the stage until it is shown again, unless another owner has taken it since.</summary>
		public static void Hide(object owner)
		{
			if (stage != null && ReferenceEquals(QuickFightStage.owner, owner))
			{
				stage.StopAllCoroutines();
				stage.gameObject.SetActive(false);
			}
		}
	}

	/// <summary>Plays a quick fight on the stage beat by beat as the rules made it (QuickFight.Advance, a beat ahead at a time): each unit standing on its hex with its bar as the game draws it over a unit (health pips in its side's colour, armor over them, its statuses' icons over both: StageBar.MakeForFight), walking hex by hex along its steps (its walk animation, turned the way it goes, the hex of the unit whose turn it is lit under it), playing the ability it used turned toward its aim (its target's hex and its own tinted), its looks as the fight showed them (shots from their user's cast point, cast and hit effects), each hit's reaction and number, misses and dodges, healing, statuses on and off, deaths (the body taken away after) and units joining, and the sounds the fight asked for (FightSounds: the abilities' and the units' own, at the fight box's own volume), at the times the rules gave them (faster or slower: Speed); at each beat's end every unit is put as the rules left it. The camera shows the whole fighting ground, or zoomed in (Zoom) follows the unit whose turn it is and what it aims at. Pause stops between beats, Step plays one unit's turn; Rush plays every beat at once up to a unit's turn (the fight's JumpTo), Hurry plays them fast (PlayUpTo); it stops by itself when the player must give an order or the fight is over.</summary>
	public sealed partial class QuickFightPlayer : MonoBehaviour
	{
		/// <summary>The colour of healing.</summary>
		public static readonly Color HealColor = new Color(0.45f, 0.95f, 0.5f);

		/// <summary>The colour of a status put on.</summary>
		public static readonly Color StatusColor = new Color(1f, 0.85f, 0.35f);

		/// <summary>The shortest a unit's turn shows, in game seconds.</summary>
		public const float TurnSeconds = 0.45f;

		/// <summary>How long a step between two hexes takes when the rules give no time for it, in game seconds.</summary>
		public const float StepSeconds = 0.28f;

		/// <summary>How long a beat lingers after its last event, in game seconds.</summary>
		public const float Tail = 0.5f;

		/// <summary>The longest a beat lingers with nothing happening, in game seconds (the rest is skipped).</summary>
		public const float LongestQuiet = 1.2f;

		/// <summary>How long a fallen unit's body stays, in seconds.</summary>
		public const float BodySeconds = 1.4f;

		/// <summary>How long a fallen unit whose body has no death animation (it would only stand) stays, in seconds.</summary>
		public const float NoDeathSeconds = 0.35f;

		/// <summary>How much faster the turns play while playing up to a unit's turn (Hurry).</summary>
		public const float HurryTimes = 6f;

		/// <summary>The most beats Rush plays in one frame.</summary>
		public const int MostRushed = 48;

		/// <summary>The closest the camera zooms in (times the whole fighting ground).</summary>
		public const float MostZoom = 3f;

		/// <summary>How much one zoom step zooms.</summary>
		public const float ZoomStep = 1.25f;

		/// <summary>How fast the camera catches up with what it follows (a share a second, as 1 - e^-rate).</summary>
		public const float FollowRate = 4f;

		private readonly Dictionary<int, float> armourMost = new Dictionary<int, float>();

		private readonly HashSet<int> allies = new HashSet<int>();

		/// <summary>The next of the beat's sounds to play.</summary>
		private int nextSound;

		/// <summary>The unit whose turn Rush plays up to at once, or -1.</summary>
		private int rushTo = -1;

		/// <summary>The unit whose turn Hurry plays up to fast, or -1.</summary>
		private int hurryTo = -1;

		/// <summary>Whether the beat finishing now finishes at once (Rush): no animations, numbers, looks or sounds.</summary>
		private bool quietly;

		/// <summary>The whole fighting ground as framed (Frame), which the zoomed camera stays inside.</summary>
		private Rect ground;

		/// <summary>Where the zoomed camera looks now.</summary>
		private Vector2 lookAt;

		private bool looked;

		/// <summary>The hex the acting unit aims at in the beat playing, or null.</summary>
		private BoardHex? aimed;

		private readonly Dictionary<int, StageActor> actors = new Dictionary<int, StageActor>();

		private List<FightUnitState> framedOn;

		private readonly Dictionary<int, Bar> bars = new Dictionary<int, Bar>();

		private readonly Dictionary<int, float> health = new Dictionary<int, float>();

		private readonly Dictionary<int, float> healthMax = new Dictionary<int, float>();

		private readonly Dictionary<int, float> armours = new Dictionary<int, float>();

		private readonly HashSet<int> down = new HashSet<int>();

		private readonly HashSet<int> unstandable = new HashSet<int>();

		private readonly HashSet<int> quiet = new HashSet<int>();

		private readonly Dictionary<int, List<string>> statuses = new Dictionary<int, List<string>>();

		private readonly Dictionary<int, List<(float at, Vector2 to)>> walks = new Dictionary<int, List<(float at, Vector2 to)>>();

		private readonly Dictionary<int, Vector2> walkFrom = new Dictionary<int, Vector2>();

		private readonly Dictionary<int, float> walkStart = new Dictionary<int, float>();

		private readonly List<(StageActor actor, float at)> bodies = new List<(StageActor actor, float at)>();

		private readonly Queue<FightBeat> queue = new Queue<FightBeat>();

		private FightBeat beat;

		private float time;

		private float duration;

		private int next;

		/// <summary>The next of the beat's looks to show.</summary>
		private int nextLook;

		/// <summary>The cast effects shown in the beat, each with its unit, and whether that unit's animation stood in (so it is sent its events by hand, as StageCast does).</summary>
		private readonly List<(int unit, StageLook look, bool stoodIn)> casts = new List<(int unit, StageLook look, bool stoodIn)>();

		private bool stepping;

		private bool steppedOne;

		private bool idleSaid;

		/// <summary>The session whose fight plays.</summary>
		public QuickFightSession Session;

		/// <summary>The stage it plays on.</summary>
		public StudioStage Stage;

		/// <summary>The names of the fight's units, abilities and statuses.</summary>
		public QuickFightNames Names;

		/// <summary>How fast it plays (1: the game's speed).</summary>
		public float Speed = 1f;

		/// <summary>How close the camera is: 1 the whole fighting ground, up to MostZoom (following the unit whose turn it is).</summary>
		public float Zoom { get; private set; } = 1f;

		/// <summary>The unit (an index) whose turn it plays up to now (Rush or Hurry), or -1.</summary>
		public int HeadingTo => rushTo >= 0 ? rushTo : hurryTo;

		/// <summary>Whether it plays every beat at once up to a unit's turn now (Rush).</summary>
		public bool Rushing => rushTo >= 0;

		/// <summary>How fast it plays now: Speed, faster while hurrying up to a unit's turn.</summary>
		public float PlaysAt => Mathf.Max(0.05f, Speed) * (hurryTo >= 0 ? HurryTimes : 1f);

		/// <summary>Whether it stops between beats.</summary>
		public bool Paused;

		/// <summary>Called as a beat starts to play.</summary>
		public Action<FightBeat> BeatStarted;

		/// <summary>Called when a beat has played.</summary>
		public Action<FightBeat> BeatEnded;

		/// <summary>Called once each time it has nothing more to play: the player must give an order, or the fight is over.</summary>
		public Action Stopped;

		/// <summary>Called when a unit's health, armor or statuses changed on the stage in the middle of a beat.</summary>
		public Action Changed;

		/// <summary>Called each frame, after playing.</summary>
		public Action Ticked;

		/// <summary>The beat playing, or null.</summary>
		public FightBeat Playing => beat;

		/// <summary>How far into the beat playing it is, in game seconds.</summary>
		public float BeatTime => time;

		/// <summary>The last beat played whole, or null.</summary>
		public FightBeat Shown { get; private set; }

		/// <summary>How many beats it has played.</summary>
		public int Played { get; private set; }

		/// <summary>Whether it has caught up with the fight (nothing playing or waiting to play).</summary>
		public bool CaughtUp => beat == null && queue.Count == 0;

		/// <summary>The fight playing.</summary>
		public QuickFight Fight => Session?.Fight;

		/// <summary>A unit's actor, or null.</summary>
		public StageActor ActorOf(int unit)
		{
			return actors.TryGetValue(unit, out StageActor actor) ? actor : null;
		}

		/// <summary>A unit's bar on the stage, or null.</summary>
		public StageBar BarOf(int unit)
		{
			return bars.TryGetValue(unit, out Bar bar) ? bar.Drawn : null;
		}

		/// <summary>The unit an actor stands for, or -1.</summary>
		public int UnitOf(StageActor actor)
		{
			return actor == null ? -1 : actors.Where(a => a.Value == actor).Select(a => a.Key).DefaultIfEmpty(-1).First();
		}

		/// <summary>Sets the stage up for the fight as it stood after one of its beats (0: its start): every unit standing on its hex facing the other side with its bar, the camera on the fighting ground; every beat after it to play.</summary>
		public void Begin(int from = 0)
		{
			Stage.StopAllCoroutines();
			ShowPlace();
			Stage.Clear();
			Stage.ClearLooks();
			Stage.ClearHighlights();
			foreach (Bar bar in bars.Values)
			{
				bar.Remove();
			}
			bars.Clear();
			actors.Clear();
			health.Clear();
			healthMax.Clear();
			armours.Clear();
			armourMost.Clear();
			allies.Clear();
			floated.Clear();
			rushTo = -1;
			hurryTo = -1;
			quietly = false;
			looked = false;
			aimed = null;
			FightSounds.StopAll();
			down.Clear();
			unstandable.Clear();
			quiet.Clear();
			statuses.Clear();
			walks.Clear();
			bodies.Clear();
			queue.Clear();
			beat = null;
			Shown = null;
			Played = 0;
			idleSaid = false;
			stepping = false;
			QuickFight fight = Fight;
			fight?.TakeOutside();
			Stage.ShowRocks(fight?.Setup.rocks);
			UseModSounds();
			if (fight == null || fight.Beats.Count == 0)
			{
				Frame(null);
				return;
			}
			from = Mathf.Clamp(from, 0, fight.Beats.Count - 1);
			FightBeat start = fight.Beats[from];
			Names?.Learn(start.units);
			foreach (FightUnitState unit in start.units)
			{
				Add(unit);
			}
			foreach (FightBeat later in fight.Beats.Skip(from + 1))
			{
				queue.Enqueue(later);
			}
			Shown = start;
			Played = from;
			Frame(fight.Beats[0].units);
			seeThroughAgain = 0f;
		}

		/// <summary>The fight's mods are where its sounds of their own are found (FightSounds).</summary>
		private void UseModSounds()
		{
			List<string> roots = new List<string>();
			StudioContent content = Session?.Content;
			if (content != null)
			{
				try
				{
					using (content.Use())
					{
						roots.AddRange(ContentFileSystem.Mods.Where(m => m.Loaded).Select(m => m.root));
					}
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_QUICKFIGHT the fight's mods couldn't be listed for their sounds: " + exception.Message);
				}
			}
			FightSounds.UseMods(roots);
		}

		/// <summary>Plays every beat at once (no animations, numbers, looks or sounds; each unit put as the beat left it) until a unit's (an index) turn starts on the stage, the player must give an order, the fight is over or no longer heads there (QuickFight.JumpTo's skipped turns); stops being paused.</summary>
		public void Rush(int unit)
		{
			rushTo = unit;
			hurryTo = -1;
			Resume();
		}

		/// <summary>Plays the turns fast (HurryTimes) until a unit's (an index) turn starts on the stage, the player must give an order or the fight is over (QuickFight.PlayUpTo); stops being paused.</summary>
		public void Hurry(int unit)
		{
			hurryTo = unit;
			rushTo = -1;
			Resume();
		}

		/// <summary>Zooms the camera in (steps above 0) or out, between the whole fighting ground and MostZoom.</summary>
		public void ZoomBy(float steps)
		{
			SetZoom(Zoom * Mathf.Pow(ZoomStep, steps));
		}

		/// <summary>Sets how close the camera is (1: the whole fighting ground), at once toward what it follows.</summary>
		public void SetZoom(float zoom)
		{
			float was = Zoom;
			Zoom = Mathf.Clamp(zoom, 1f, MostZoom);
			if (Mathf.Abs(Zoom - 1f) < 0.02f)
			{
				Zoom = 1f;
			}
			if (was <= 1f && Zoom > 1f)
			{
				looked = false;
			}
			Follow(true);
		}

		/// <summary>Plays on after a pause or an order (and stops being paused).</summary>
		public void Resume()
		{
			Paused = false;
			stepping = false;
			idleSaid = false;
		}

		/// <summary>Plays the next unit's turn, then pauses.</summary>
		public void Step()
		{
			Paused = true;
			stepping = true;
			steppedOne = false;
			idleSaid = false;
		}

		/// <summary>Has the player's order played: plays on from the beats it gives.</summary>
		public void Ordered()
		{
			idleSaid = false;
		}

		/// <summary>Frames the stage again on what it was framed on (the board's middle and the units where the fight began), at the texture's shape now: after the stage's texture changed shape, so the area shown never grows turn after turn.</summary>
		public void Reframe()
		{
			if (Stage != null)
			{
				Frame(framedOn);
			}
		}

		/// <summary>Frames the stage again, on where the fight began and where the units stand now, when a unit standing (its figure and the room for its bar over it) has walked out of what the stage shows; the frame left as it is otherwise, so it never moves for nothing.</summary>
		private void KeepInSight(IEnumerable<FightUnitState> units)
		{
			if (Stage == null || units == null)
			{
				return;
			}
			Rect shown = ground.width > 0f ? ground : Stage.Framed;
			bool outside = false;
			foreach (FightUnitState unit in units.Where(u => !u.dead && !u.gone))
			{
				StageActor actor = ActorOf(unit.index);
				if (actor == null)
				{
					continue;
				}
				Bounds figure = actor.Figure();
				float top = figure.max.y + StageBar.Height + figure.size.y * 0.15f;
				if (top > shown.yMax || figure.min.y < shown.yMin || figure.min.x < shown.xMin || figure.max.x > shown.xMax)
				{
					outside = true;
					break;
				}
			}
			if (outside)
			{
				Frame((framedOn ?? new List<FightUnitState>()).Concat(units.Where(u => !u.dead && !u.gone)).ToList());
			}
		}

		private void Frame(IEnumerable<FightUnitState> units)
		{
			framedOn = units?.ToList();
			List<BoardHex> hexes = GroundHexes();
			if (units != null)
			{
				hexes.AddRange(units.Select(u => u.hex).Where(Stage.Contains));
			}
			Stage.FrameGround(hexes, 0.02f, 0.7f, 0.15f);
			ground = Stage.Framed;
			Follow(true);
		}

		/// <summary>Points the camera: the whole fighting ground, or zoomed in on the unit whose turn it is (between it and what it aims at while it acts), kept inside the ground, catching up smoothly unless at once.</summary>
		private void Follow(bool instant)
		{
			if (Stage == null || ground.width <= 0f || ground.height <= 0f)
			{
				return;
			}
			Rect frame = ground;
			if (Zoom > 1f)
			{
				Vector2 size = ground.size / Zoom;
				Vector2 want = Focus();
				Vector2 center = instant || !looked ? want : Vector2.Lerp(lookAt, want, 1f - Mathf.Exp(-Time.unscaledDeltaTime * FollowRate));
				lookAt = center;
				looked = true;
				float? head = Headroom();
				if (head.HasValue)
				{
					center.y = Mathf.Max(center.y, head.Value - size.y / 2f);
				}
				center.x = Mathf.Clamp(center.x, ground.xMin + size.x / 2f, ground.xMax - size.x / 2f);
				center.y = Mathf.Clamp(center.y, ground.yMin + size.y / 2f, ground.yMax - size.y / 2f);
				frame = new Rect(center - size / 2f, size);
				if ((want - lookAt).sqrMagnitude > 0.0004f)
				{
					StudioFrames.Wake(0.3f);
				}
			}
			frame = SceneFrame(frame, instant);
			if (frame != Stage.Framed)
			{
				Stage.FrameArea(frame);
			}
		}

		/// <summary>How high the zoomed camera must show over the unit whose turn it is: its bar, its statuses' icons and a number floating from them (so a number pushed inside the picture never lands on the bar), or null without one.</summary>
		private float? Headroom()
		{
			StageActor actor = ActorOf(TurnUnit);
			if (actor == null)
			{
				return null;
			}
			Bounds figure = actor.Figure();
			float top = bars.TryGetValue(TurnUnit, out Bar bar) && bar.Top.HasValue ? bar.Top.Value : figure.max.y + StageBar.Height;
			return top + Mathf.Max(0.3f, figure.size.y * 0.22f) * 1.6f;
		}

		/// <summary>What the zoomed camera looks at: the unit whose turn it is (its figure's middle), halfway to the hex it aims at while it acts; the ground's middle when there is none.</summary>
		private Vector2 Focus()
		{
			StageActor actor = ActorOf(TurnUnit);
			if (actor == null)
			{
				return ground.center;
			}
			Bounds figure = actor.Figure();
			Vector2 at = new Vector2(actor.transform.position.x, (actor.transform.position.y + figure.center.y) / 2f);
			if (beat != null && aimed.HasValue && Stage.Contains(aimed.Value))
			{
				at = (at + Stage.Center(aimed.Value)) / 2f;
			}
			return at;
		}

		private void Add(FightUnitState unit)
		{
			if (unit.dead || unit.gone || !Stage.Contains(unit.hex) || unstandable.Contains(unit.index))
			{
				return;
			}
			StageActor there = Stage.ActorAt(unit.hex);
			if (there != null && there.Dead)
			{
				Stage.Remove(there);
			}
			if (!Stage.TryAdd(unit.unit, unit.hex, !unit.ally, out StageActor actor, out string problem))
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT can't stand " + unit.label + " on the stage: " + problem);
				if (problem != StageProblems.Taken)
				{
					unstandable.Add(unit.index);
				}
				return;
			}
			actors[unit.index] = actor;
			healthMax[unit.index] = Mathf.Max(1f, unit.healthMax);
			health[unit.index] = unit.health;
			armours[unit.index] = unit.armor;
			armourMost[unit.index] = Mathf.Max(0f, unit.armorMax);
			if (unit.ally)
			{
				allies.Add(unit.index);
			}
			statuses[unit.index] = unit.statuses.ToList();
			if (unit.hidesDamage)
			{
				quiet.Add(unit.index);
			}
			if (!unit.noBar)
			{
				bars[unit.index] = MakeBar(unit.index, actor);
			}
		}

		private void Update()
		{
			for (int i = bodies.Count - 1; i >= 0; i--)
			{
				if (Time.time >= bodies[i].at)
				{
					if (bodies[i].actor != null)
					{
						Stage.Remove(bodies[i].actor);
					}
					bodies.RemoveAt(i);
				}
			}
			if (Stage != null && Fight != null)
			{
				Stage.CastSpeed = PlaysAt;
				Play();
				Follow(false);
			}
			QuickFightPortraits.Tick();
			foreach (KeyValuePair<int, Bar> bar in bars)
			{
				bar.Value.Follow();
			}
			if (Time.unscaledTime >= seeThroughAgain)
			{
				seeThroughAgain = Time.unscaledTime + SeeThroughSeconds;
				SeeThrough();
			}
			Ticked?.Invoke();
		}

		/// <summary>How often which units are drawn see-through is worked out again, in seconds (units walk).</summary>
		public const float SeeThroughSeconds = 0.2f;

		private float seeThroughAgain;

		/// <summary>The unit whose turn it is: the one acting in the beat playing, else the one waiting for the player's order, else -1.</summary>
		public int TurnUnit => beat != null ? beat.actor : Fight?.Turn != null ? Fight.Turn.unit : Shown != null ? Shown.actor : -1;

		/// <summary>Draws see-through each unit whose figure covers the body of a unit standing behind it, as the stages do (StudioStage.SeeThrough), the unit whose turn it is whole, so a wide figure in front never hides a unit; its bar fades with it.</summary>
		public void SeeThrough()
		{
			if (Stage == null)
			{
				return;
			}
			StudioStage.SeeThrough(actors.Values.Where(a => a != null), ActorOf(TurnUnit));
		}

		private void Play()
		{
			foreach (FightBeat made in Fight.TakeOutside())
			{
				queue.Enqueue(made);
			}
			if (rushTo >= 0)
			{
				RushOn();
				return;
			}
			if (beat != null)
			{
				StudioFrames.Wake(0.5f);
				if (Holding == null || !Holding())
				{
					time += Time.deltaTime * PlaysAt;
				}
				Run();
				if (time >= duration)
				{
					Finish();
				}
				return;
			}
			if (hurryTo >= 0 && queue.Count == 0 && Fight.HeadingTo < 0 && Fight.State != FightStates.Playing)
			{
				hurryTo = -1;
			}
			if (queue.Count == 0 && Fight.State == FightStates.Playing && (!Paused || stepping))
			{
				foreach (FightBeat made in Fight.Advance(1))
				{
					queue.Enqueue(made);
				}
			}
			while (queue.Count > 0 && Paused && !stepping && AtOnce(queue.Peek()))
			{
				Begin(queue.Dequeue());
				Finish();
			}
			if (queue.Count > 0 && (!Paused || stepping))
			{
				FightBeat upcoming = queue.Peek();
				if (stepping && steppedOne && upcoming.kind == FightBeatKinds.Turn)
				{
					stepping = false;
					return;
				}
				Begin(queue.Dequeue());
				if (AtOnce(upcoming))
				{
					Finish();
				}
				return;
			}
			if (queue.Count == 0 && (Fight.State == FightStates.Waiting || Fight.Over) && !idleSaid)
			{
				idleSaid = true;
				stepping = false;
				Stopped?.Invoke();
			}
		}

		/// <summary>Plays beats at once while rushing up to a unit's turn (MostRushed a frame): the one playing finished, each next one begun and finished at once, the fight advanced for more, until that unit's turn beat is next (it then plays as any beat), or the fight waits, is over or no longer heads there.</summary>
		private void RushOn()
		{
			StudioFrames.Wake(0.5f);
			for (int i = 0; i < MostRushed && rushTo >= 0; i++)
			{
				if (beat != null)
				{
					quietly = true;
					Finish();
					quietly = false;
					continue;
				}
				if (queue.Count == 0)
				{
					if (Fight.State == FightStates.Playing)
					{
						foreach (FightBeat made in Fight.Advance(1))
						{
							queue.Enqueue(made);
						}
					}
					if (queue.Count == 0)
					{
						rushTo = -1;
						break;
					}
				}
				FightBeat upcoming = queue.Peek();
				if (upcoming.kind == FightBeatKinds.Turn && upcoming.actor == rushTo)
				{
					rushTo = -1;
					break;
				}
				Begin(queue.Dequeue());
				quietly = true;
				Finish();
				quietly = false;
				if (queue.Count == 0 && Fight.HeadingTo < 0 && Fight.State != FightStates.Playing)
				{
					rushTo = -1;
				}
			}
		}

		private void Begin(FightBeat next)
		{
			beat = next;
			idleSaid = false;
			time = 0f;
			this.next = 0;
			nextLook = 0;
			nextSound = 0;
			nextCue = 0;
			aimed = null;
			if (hurryTo >= 0 && next.kind == FightBeatKinds.Turn && next.actor == hurryTo)
			{
				hurryTo = -1;
			}
			casts.Clear();
			steppedOne = true;
			walks.Clear();
			walkFrom.Clear();
			walkStart.Clear();
			Names?.Learn(next.units);
			float last = 0f;
			foreach (IGrouping<int, FightEvent> steps in next.events.Where(e => e.kind == FightEventKinds.Step && e.hasHex && Stage.Contains(e.hex)).GroupBy(e => e.unit))
			{
				List<(float at, Vector2 to)> path = steps.Select(e => (Seconds(e.frame), Stage.Center(e.hex))).ToList();
				walks[steps.Key] = path;
				StageActor actor = ActorOf(steps.Key);
				walkFrom[steps.Key] = actor != null ? (Vector2)actor.transform.position : path[0].to;
				float gap = path.Count > 1 ? path[1].at - path[0].at : StepSeconds;
				walkStart[steps.Key] = Mathf.Max(0f, path[0].at - Mathf.Clamp(gap, 0.1f, 0.6f));
			}
			if (next.events.Count > 0)
			{
				last = Seconds(next.events.Max(e => e.frame));
			}
			if (next.looks != null && next.looks.Count > 0)
			{
				last = Mathf.Max(last, Seconds(next.looks.Max(l => l.frame)));
			}
			float frames = Seconds(next.frames);
			duration = Mathf.Min(frames, last + LongestQuiet);
			if (next.events.Count > 0)
			{
				duration = Mathf.Max(duration, last + Tail);
			}
			if (next.kind == FightBeatKinds.Turn || next.kind == FightBeatKinds.Round)
			{
				duration = Mathf.Max(duration, TurnSeconds);
			}
			duration = Mathf.Max(duration, CuesEnd(next));
			StageActor acting = ActorOf(next.actor);
			if (acting != null)
			{
				Stage.Highlight(null, null, null, false, acting.Hex, null);
			}
			else
			{
				Stage.ClearHighlights();
			}
			BeatStarted?.Invoke(next);
		}

		/// <summary>Whether a beat plays at once, paused or not (a tool's or a live change's: nothing to watch but the units as it left them).</summary>
		public static bool AtOnce(FightBeat beat)
		{
			return beat != null && (beat.kind == FightBeatKinds.Tool || beat.kind == FightBeatKinds.Live);
		}

		private static float Seconds(int frames)
		{
			return frames / StageCast.FramesPerSecond;
		}

		/// <summary>Shows one of the beat's looks as the ability stage does (StageCast): a projectile thrown from the fight's start to its aim (their heights kept, so it leaves its user's cast point) at the fight's speed, an effect on its unit (a cast effect taking the unit's animation events) or, without one on the stage, at its place.</summary>
		private void ShowLook(LookRecord look)
		{
			if (look.kind == LookRecords.Projectile)
			{
				Stage.CastSpeed = PlaysAt;
				StageLooks.Throw(Stage, look.name, look.from, look.to);
				return;
			}
			int unit = string.IsNullOrEmpty(look.unit) ? -1 : beat.units.Where(u => u.label == look.unit).Select(u => u.index).DefaultIfEmpty(-1).First();
			StageActor on = look.kind == LookRecords.AtPlace ? null : ActorOf(unit);
			bool asCast = look.kind == LookRecords.Cast && on != null;
			StageLook shown = StageLooks.Show(Stage, look.name, on, asCast, look.from);
			if (shown != null && asCast)
			{
				casts.Add((unit, shown, false));
			}
		}

		private void Run()
		{
			RunCues(false);
			while (beat.looks != null && nextLook < beat.looks.Count && Seconds(beat.looks[nextLook].frame) <= time)
			{
				ShowLook(beat.looks[nextLook]);
				nextLook++;
			}
			while (beat.sounds != null && nextSound < beat.sounds.Count && Seconds(beat.sounds[nextSound].frame) <= time)
			{
				Sound(beat.sounds[nextSound]);
				nextSound++;
			}
			while (next < beat.events.Count && Seconds(beat.events[next].frame) <= time)
			{
				Show(beat.events[next]);
				next++;
			}
			foreach (KeyValuePair<int, List<(float at, Vector2 to)>> walk in walks)
			{
				StageActor actor = ActorOf(walk.Key);
				if (actor == null)
				{
					continue;
				}
				Vector2 from = walkFrom[walk.Key];
				float start = walkStart[walk.Key];
				Vector2 at = from;
				foreach ((float when, Vector2 to) in walk.Value)
				{
					if (time >= when)
					{
						from = to;
						start = when;
						at = to;
						continue;
					}
					float t = Mathf.InverseLerp(start, when, time);
					at = Vector2.Lerp(from, to, t);
					if (Mathf.Abs(to.x - from.x) > 0.01f)
					{
						actor.Face(to.x < from.x);
					}
					break;
				}
				actor.transform.position = new Vector3(at.x, at.y, actor.transform.position.z);
			}
		}

		/// <summary>Plays a sound the fight asked for, or stops it (FightSounds).</summary>
		private void Sound(SoundRecord sound)
		{
			if (sound.stop)
			{
				FightSounds.Stop(sound.name);
			}
			else
			{
				FightSounds.Play(sound.name);
			}
		}

		private void Show(FightEvent e)
		{
			StageActor actor = ActorOf(e.unit);
			switch (e.kind)
			{
				case FightEventKinds.Step:
					if (actor != null && actor.Playing != Walk(actor))
					{
						actor.Play(Walk(actor));
					}
					if (e.unit == beat.actor && e.hasHex && Stage.Contains(e.hex))
					{
						Stage.Highlight(null, null, null, false, e.hex, null);
					}
					break;
				case FightEventKinds.Used:
					if (e.hasHex && Stage.Contains(e.hex))
					{
						aimed = e.hex;
					}
					if (actor != null)
					{
						if (e.hasHex && e.hex != actor.Hex && Stage.Contains(e.hex))
						{
							actor.FaceToward(Stage.Center(e.hex));
						}
						StagePlay play = actor.Play(AnimationOf(e.ability), e.hasHex && Stage.Contains(e.hex) ? Stage.Center(e.hex) : (Vector2?)null);
						if (play.how != StagePlays.Played)
						{
							for (int i = 0; i < casts.Count; i++)
							{
								if (casts[i].unit == e.unit && casts[i].look != null && !casts[i].stoodIn)
								{
									casts[i] = (casts[i].unit, casts[i].look, true);
									casts[i].look.Send("AbilityStart");
									casts[i].look.Send("AbilityAction");
								}
							}
						}
					}
					Stage.Highlight(null, null, e.hasHex && Stage.Contains(e.hex) ? e.hex : (BoardHex?)null, false, actor != null ? actor.Hex : (BoardHex?)null, null);
					break;
				case FightEventKinds.Damage:
					if (actor != null)
					{
						bool dies = beat.events.Any(x => x.kind == FightEventKinds.Died && x.unit == e.unit && x.frame <= e.frame + 2);
						if (!dies && actor.Has(StageActor.TakeDamage))
						{
							actor.Play(StageActor.TakeDamage);
						}
						int armour = Mathf.RoundToInt(e.armorBroken);
						int health = Mathf.RoundToInt(e.healthLost);
						if (armour > 0 && !quiet.Contains(e.unit))
						{
							Float(actor, (-armour).ToString(CultureInfo.InvariantCulture), StageCast.ArmorColor, health > 0 ? -1 : 0);
						}
						if ((health > 0 || armour == 0) && !quiet.Contains(e.unit))
						{
							Float(actor, (-health).ToString(CultureInfo.InvariantCulture), StageCast.HealthColor, armour > 0 ? 1 : 0);
						}
					}
					SetHealth(e.unit, Health(e.unit) - e.healthLost);
					SetArmour(e.unit, Mathf.Max(0f, (armours.TryGetValue(e.unit, out float had) ? had : 0f) - e.armorBroken));
					Changed?.Invoke();
					break;
				case FightEventKinds.Healed:
					if (actor != null)
					{
						Float(actor, "+" + Mathf.RoundToInt(e.amount).ToString(CultureInfo.InvariantCulture), HealColor, 0);
					}
					SetHealth(e.unit, Health(e.unit) + e.amount);
					Changed?.Invoke();
					break;
				case FightEventKinds.Missed:
				case FightEventKinds.Dodged:
					if (actor != null)
					{
						if (actor.Has(StageActor.Dodge))
						{
							actor.Play(StageActor.Dodge);
						}
						Float(actor, e.kind == FightEventKinds.Dodged ? StudioText.Get("stage.number.dodged") : StudioText.Get("stage.number.missed"), StageCast.MissColor, 0);
					}
					break;
				case FightEventKinds.StatusOn:
					if (statuses.TryGetValue(e.unit, out List<string> on) && !on.Contains(e.status))
					{
						on.Add(e.status);
						Rebar(e.unit);
						if (actor != null && (Names == null || Names.Shows(e.status)))
						{
							Float(actor, Names?.Status(e.status) ?? e.status, StatusColor, 0);
						}
						Changed?.Invoke();
					}
					break;
				case FightEventKinds.StatusOff:
					if (statuses.TryGetValue(e.unit, out List<string> off) && off.Remove(e.status))
					{
						Rebar(e.unit);
						Changed?.Invoke();
					}
					break;
				case FightEventKinds.Died:
					if (actor != null)
					{
						actor.Play(StageActor.Death);
					}
					down.Add(e.unit);
					RemoveBar(e.unit);
					Changed?.Invoke();
					break;
				case FightEventKinds.Joined:
				{
					FightUnitState state = beat.Unit(e.unit);
					if (state != null && actor == null)
					{
						FightUnitState joined = state.Copy();
						joined.hex = e.hasHex ? e.hex : state.hex;
						joined.dead = false;
						joined.gone = false;
						Add(joined);
					}
					break;
				}
				case FightEventKinds.Left:
					if (actor != null && !actor.Dead)
					{
						Stage.Remove(actor);
						actors.Remove(e.unit);
						RemoveBar(e.unit);
					}
					break;
			}
		}

		private void Finish()
		{
			RunCues(true);
			while (next < beat.events.Count)
			{
				if (!quietly)
				{
					Show(beat.events[next]);
				}
				next++;
			}
			while (beat.sounds != null && nextSound < beat.sounds.Count)
			{
				if (beat.sounds[nextSound].stop)
				{
					Sound(beat.sounds[nextSound]);
				}
				nextSound++;
			}
			foreach ((int unit, StageLook look, bool stoodIn) cast in casts.Where(c => c.stoodIn && c.look != null))
			{
				cast.look.Send("AbilityEnd");
			}
			casts.Clear();
			foreach (FightUnitState unit in beat.units)
			{
				StageActor actor = ActorOf(unit.index);
				if (actor != null && !actor.Dead && !unit.dead && !unit.gone && (actor.Unit != unit.unit || actor.ContentVersion != Stage.Content.Version))
				{
					Stage.Remove(actor);
					actors.Remove(unit.index);
					RemoveBar(unit.index);
					unstandable.Remove(unit.index);
					actor = null;
				}
				if (actor == null)
				{
					if (!unit.dead && !unit.gone)
					{
						Add(unit);
					}
					continue;
				}
				if (unit.gone && !actor.Dead)
				{
					Stage.Remove(actor);
					actors.Remove(unit.index);
					RemoveBar(unit.index);
					continue;
				}
				if (Stage.Contains(unit.hex) && (actor.Hex != unit.hex || walks.ContainsKey(unit.index)))
				{
					actor.MoveTo(unit.hex, Stage.Center(unit.hex));
				}
				if (walks.ContainsKey(unit.index) && actor.Playing == Walk(actor))
				{
					actor.Play(StageActor.Idle);
				}
				if (unit.dead)
				{
					if (!actor.Dead)
					{
						actor.Play(StageActor.Death);
					}
					RemoveBar(unit.index);
					actors.Remove(unit.index);
					bodies.Add((actor, Time.time + (actor.Has(StageActor.Death) ? BodySeconds : NoDeathSeconds)));
					continue;
				}
				healthMax[unit.index] = Mathf.Max(1f, unit.healthMax);
				SetHealth(unit.index, unit.health);
				SetArmour(unit.index, unit.armor);
				if (!statuses.TryGetValue(unit.index, out List<string> had) || !had.SequenceEqual(unit.statuses))
				{
					statuses[unit.index] = unit.statuses.ToList();
					Rebar(unit.index);
				}
			}
			FightBeat done = beat;
			beat = null;
			Shown = done;
			Played++;
			Stage.ClearHighlights();
			KeepInSight(done.units);
			BeatEnded?.Invoke(done);
		}

		private static string Walk(StageActor actor)
		{
			return actor.Has("Run") ? "Run" : "Walk";
		}

		/// <summary>The units as the stage shows them now: as the last beat played left them, with the health, armor, statuses and defeats of the beat playing so far.</summary>
		public List<FightUnitState> Now()
		{
			List<FightUnitState> now = (Shown?.units ?? new List<FightUnitState>()).Select(u => u.Copy()).ToList();
			if (beat == null)
			{
				return now;
			}
			foreach (FightUnitState unit in now)
			{
				if (health.TryGetValue(unit.index, out float h))
				{
					unit.health = h;
				}
				if (armours.TryGetValue(unit.index, out float a))
				{
					unit.armor = a;
				}
				if (statuses.TryGetValue(unit.index, out List<string> on))
				{
					unit.statuses = on.ToList();
				}
				unit.dead |= down.Contains(unit.index);
			}
			return now;
		}

		/// <summary>How long after a number or word floats from a unit another one floating from it starts a line higher, in seconds.</summary>
		public const float FloatStack = 0.45f;

		private readonly Dictionary<StageActor, (float at, int line)> floated = new Dictionary<StageActor, (float at, int line)>();

		/// <summary>Floats a number or word up from just above an actor's health bar (its words' bottom clear of the bar and its icons: StageNumber.ClearOf), nudged left (-1) or right (1) when two float together (armor and health), a line higher when another floated from it a moment before (a status's name over its hit's number), and over any still showing it would lie on where that one has risen to, or, with no room for it inside the stage, waiting until there is, as the game shows a unit's popups one after another (StudioStage.Unstack), so none covers another.</summary>
		private void Float(StageActor actor, string text, Color color, int side)
		{
			Bounds drawn = actor.Drawn();
			float height = Mathf.Max(0.3f, drawn.size.y * 0.22f);
			float from = drawn.max.y + StageBar.Height + 0.08f;
			float? barTop = bars.Values.FirstOrDefault(b => b.Over(actor))?.Top;
			if (barTop.HasValue)
			{
				from = Mathf.Max(from, StageNumber.ClearOf(barTop.Value, height));
			}
			int line = 0;
			if (floated.TryGetValue(actor, out (float at, int line) last) && Time.time - last.at < FloatStack / PlaysAt)
			{
				line = side != 0 && last.line == 0 ? 0 : last.line + 1;
			}
			floated[actor] = (Time.time, line);
			Vector2 at = new Vector2(actor.transform.position.x + side * height * 0.55f, from + line * height * 1.15f);
			StageNumber made = StageNumber.Make(Stage.transform, text, color, at, height);
			made.Over = actor;
			Stage.Unstack(made);
		}

		private string AnimationOf(string ability)
		{
			CatalogueAbility found = Session?.Content?.Catalogue.Ability(ability);
			return string.IsNullOrEmpty(found?.animation) ? "Attack" : found.animation;
		}

		private float Health(int unit)
		{
			return health.TryGetValue(unit, out float now) ? now : 0f;
		}

		private void SetHealth(int unit, float value)
		{
			float most = healthMax.TryGetValue(unit, out float max) ? max : Mathf.Max(1f, value);
			health[unit] = Mathf.Clamp(value, 0f, most);
			if (bars.TryGetValue(unit, out Bar bar))
			{
				bar.Set(health[unit] / most);
			}
		}

		private void SetArmour(int unit, float value)
		{
			armours[unit] = value;
			if (bars.TryGetValue(unit, out Bar bar))
			{
				float most = armourMost.TryGetValue(unit, out float max) ? max : 0f;
				bar.SetArmor(most > 0f ? value / most : 0f);
			}
		}

		private void Rebar(int unit)
		{
			StageActor actor = ActorOf(unit);
			if (actor == null || !bars.ContainsKey(unit))
			{
				return;
			}
			bars[unit].Remove();
			bars[unit] = MakeBar(unit, actor);
		}

		/// <summary>A unit's bar over its actor as the game draws one, showing its health, armor and statuses now.</summary>
		private Bar MakeBar(int unit, StageActor actor)
		{
			float most = healthMax.TryGetValue(unit, out float max) ? max : 1f;
			float armourMax = armourMost.TryGetValue(unit, out float armour) ? armour : 0f;
			Bar made = Bar.Make(Stage, actor, allies.Contains(unit), most, armourMax, Health(unit) / most, statuses.TryGetValue(unit, out List<string> list) ? list : new List<string>(), IconOf);
			made.SetArmor(armourMax > 0f ? (armours.TryGetValue(unit, out float now) ? now : 0f) / armourMax : 0f);
			return made;
		}

		private void RemoveBar(int unit)
		{
			if (bars.TryGetValue(unit, out Bar bar))
			{
				bar.Remove();
				bars.Remove(unit);
			}
		}

		/// <summary>The picture of a status (its modifier's icon from the game's images bundle, as the fight's unit details draw it), or null.</summary>
		private Sprite IconOf(string modifier)
		{
			try
			{
				string icon;
				using (Stage.Content.Use())
				{
					icon = AbilitiesDefinitions.instance.ability_modifiers.TryGetValue(modifier ?? "", out Modifier found) ? found.Icon : null;
				}
				return string.IsNullOrEmpty(icon) ? null : AssetBundleManager.LoadAsset<Sprite>("images", "Asst_EncounterModifierIcons_" + icon);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_QUICKFIGHT no icon for " + modifier + ": " + exception.Message);
				return null;
			}
		}

		private void OnDisable()
		{
			foreach (Bar bar in bars.Values)
			{
				bar.Remove();
			}
			bars.Clear();
			FightSounds.StopAll();
		}

		/// <summary>A unit's health bar on the stage (StageBar) with its statuses' icons, kept over its actor as it walks.</summary>
		private sealed class Bar
		{
			private StageBar bar;

			private StageActor actor;

			private int settling = Settle;

			/// <summary>How many of its first frames a bar is placed again over its actor's figure (StageBar.Place) and its height over the actor measured again: an actor made this frame draws its body only on the next ones, and a height measured before that put the bar across its face.</summary>
			private const int Settle = 3;

			/// <summary>A bar over an actor as the game draws one (its side's colour, a pip a point of its most health and armor) showing a health fraction and these statuses.</summary>
			public static Bar Make(StudioStage stage, StageActor actor, bool ally, float most, float armourMost, float fraction, IEnumerable<string> statuses, Func<string, Sprite> icon)
			{
				Bar made = new Bar { actor = actor, bar = StageBar.MakeForFight(stage.transform, actor, ally, most, armourMost) };
				made.bar.Set(fraction, true);
				foreach (Sprite picture in statuses.Select(icon).Where(p => p != null))
				{
					made.bar.AddStatus(picture, StageCast.StatusColor);
				}
				return made;
			}

			/// <summary>Whether it is the bar over an actor.</summary>
			public bool Over(StageActor of)
			{
				return of != null && actor == of;
			}

			/// <summary>The highest point it draws, or will once its actor shows (StageBar.Top), or null when it is gone.</summary>
			public float? Top => bar != null ? bar.Top : (float?)null;

			/// <summary>Slides the bar to a health fraction.</summary>
			public void Set(float fraction)
			{
				if (bar != null)
				{
					bar.Set(fraction);
				}
			}

			/// <summary>Shows an armor fraction.</summary>
			public void SetArmor(float fraction)
			{
				if (bar != null)
				{
					bar.SetArmor(fraction);
				}
			}

			/// <summary>The bar drawn, or null when it is gone.</summary>
			public StageBar Drawn => bar;

			/// <summary>Keeps the bar over its actor where it was last placed, at its own depth (StageBar.Over: in its first frames placed again over its figure; StageBar places itself again when the actor's standing figure is learned anew).</summary>
			public void Follow()
			{
				if (bar == null || actor == null)
				{
					return;
				}
				if (settling > 0)
				{
					settling--;
					bar.Place();
				}
				bar.transform.position = bar.Over(actor.transform.position);
			}

			/// <summary>Takes the bar away.</summary>
			public void Remove()
			{
				if (bar != null)
				{
					UnityEngine.Object.Destroy(bar.gameObject);
					bar = null;
				}
			}
		}
	}
}
