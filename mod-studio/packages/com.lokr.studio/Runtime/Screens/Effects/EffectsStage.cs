using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.Model.Game.Units.Projectiles;
using Lokr.Studio.Abilities;
using Lokr.Studio.Effects;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The effects screen's stage: a caster (Gerald, or a unit given) and one of the game's orcs facing each other on the game's hex tiles (a StudioStage, Play mode only), a look played on them as the game plays it: a projectile thrown from the caster's cast point at the orc's chest as the caster throws (a shot's usual animation for it, AbilityAnimations.ForShot; its AbilityAction event, the moment the game fires it), the orc hurt as it lands (how long it flew noted; a high lob framed whole), and a hit effect on it then; an effect on the caster as its cast effect (as its animation's events come; the cast's start, strike and end it doesn't give sent at its start, halfway and end, so an effect's stages still come in order) or on the orc as a hit's. Played again on request (each change).</summary>
	public sealed class EffectsStage
	{
		/// <summary>The stage texture's width, in pixels.</summary>
		public const int Width = 1000;

		/// <summary>The stage texture's height, in pixels.</summary>
		public const int Height = 640;

		/// <summary>Where the caster stands.</summary>
		public static readonly BoardHex CasterHex = new BoardHex(4, 4);

		/// <summary>Where the orc stands.</summary>
		public static readonly BoardHex TargetHex = new BoardHex(7, 4);

		/// <summary>How long the caster waits for its animation's moment to throw before throwing anyway, in seconds.</summary>
		public const float ThrowAfter = 0.6f;

		private Coroutine playing;

		private Rect board;

		private readonly Dictionary<string, Rect> flights = new Dictionary<string, Rect>(StringComparer.OrdinalIgnoreCase);

		private readonly Dictionary<string, Rect?> estimates = new Dictionary<string, Rect?>(StringComparer.OrdinalIgnoreCase);

		private EffectsStage(StudioContent content)
		{
			Content = content;
		}

		/// <summary>The content the stage's units and looks come from.</summary>
		public StudioContent Content { get; }

		/// <summary>The stage, or null outside Play mode.</summary>
		public StudioStage Stage { get; private set; }

		/// <summary>The caster on the stage, or null.</summary>
		public StageActor Caster { get; private set; }

		/// <summary>The orc on the stage, or null.</summary>
		public StageActor Target { get; private set; }

		/// <summary>The projectile flying now (or last thrown), or null.</summary>
		public StageShot Shot { get; private set; }

		/// <summary>The effect showing now (or last shown), or null.</summary>
		public StageLook Look { get; private set; }

		/// <summary>Whether a look is being played now.</summary>
		public bool Playing => playing != null;

		/// <summary>How many times a look was played.</summary>
		public int Plays { get; private set; }

		/// <summary>How long the projectile last thrown took to reach the orc, in seconds of the game's time: -1 before one has, and again from the moment another projectile (or the same one with another flight) is thrown until it lands, so a time is never shown for the wrong flight.</summary>
		public float LastFlight { get; private set; } = -1f;

		private string flownFor;

		/// <summary>How long a projectile took to reach the orc when it was last thrown (LastFlight), or -1 when the last flight measured wasn't this projectile's.</summary>
		public float FlightOf(string projectile)
		{
			return !string.IsNullOrEmpty(projectile) && string.Equals(projectile, flownFor, StringComparison.OrdinalIgnoreCase) ? LastFlight : -1f;
		}

		/// <summary>The layers of the particle effect played hidden while editing (by index; EffectsSession.Hidden), none for other looks.</summary>
		public List<int> HiddenLayers { get; } = new List<int>();

		/// <summary>How many projectiles reached the orc.</summary>
		public int Flights { get; private set; }

		/// <summary>A stage of a content with a caster (a unit id; null or unknown: Gerald) and an orc (Play mode only; outside it, a stage with nothing drawn).</summary>
		public static EffectsStage Load(StudioContent content, string casterId)
		{
			EffectsStage stage = new EffectsStage(content);
			if (!Application.isPlaying)
			{
				return stage;
			}
			stage.Stage = StudioStage.Create(content, Width, Height);
			string caster = casterId != null && content.HasUnit(casterId) ? casterId : AbilityCaster.Gerald;
			if (stage.Stage.TryAdd(caster, CasterHex, false, out StageActor made, out string _))
			{
				stage.Caster = made;
			}
			if (stage.Stage.TryAdd(AbilityBoard.Orc, TargetHex, true, out StageActor orc, out string _))
			{
				stage.Target = orc;
			}
			stage.Stage.FrameHexes(new[] { CasterHex, TargetHex }, 0.3f);
			stage.board = stage.Stage.Framed;
			if (stage.Caster != null && stage.Caster.View != null && stage.Caster.View.AttachPointContainer != null)
			{
				Debug.Log("STUDIO_EFFECTS stage: " + caster + " drawn " + stage.Caster.Drawn().size.y.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " units tall, its attach points' scale " + stage.Caster.View.AttachPointContainer.ReferenceTransform.lossyScale.ToString("F3"));
			}
			return stage;
		}

		/// <summary>The animation the caster throws with: a shot's usual one for it (AbilityAnimations.ForShot: its own ranged attack's, else a cast, else Attack).</summary>
		public string ThrowAnimation => Caster == null ? AbilityAnimations.Attack : AbilityAnimations.ForShot(Content, Caster.Unit, Caster.Animations.Where(a => a.kind != StageAnimationKinds.Missing).Select(a => a.name).ToList());

		/// <summary>The attach points the caster's body has (the usual ones first; the usual ones alone without a stage).</summary>
		public List<string> AttachPoints()
		{
			List<string> points = Caster != null ? StageLooks.AttachPoints(Caster) : new List<string>();
			return points.Count > 0 ? points : StageLooks.Usual.ToList();
		}

		/// <summary>Plays a look on the stage from the start (what was playing stopped): a projectile thrown at the orc, an effect on the caster as it casts (asCast) or on the orc as it is hit; the hit effect, when given, on the orc as a projectile lands.</summary>
		public void Play(string name, LookKind kind, bool asCast, string hitEffect = null)
		{
			if (Stage == null || string.IsNullOrEmpty(name))
			{
				return;
			}
			if (playing != null)
			{
				Stage.StopCoroutine(playing);
				playing = null;
			}
			Stage.StandAll();
			Plays++;
			Rect? flight = kind == LookKind.Projectile ? FlightArea(name, Caster != null ? Caster.Spot + new Vector2(0f, 0.8f) : Vector2.zero, Target != null ? Target.Spot + new Vector2(0f, 0.8f) : Vector2.right) : null;
			if (kind == LookKind.Projectile && (!estimates.TryGetValue(name, out Rect? before) || !Same(before, flight)))
			{
				estimates[name] = flight;
				flights.Remove(name);
				LastFlight = -1f;
			}
			if (kind == LookKind.Projectile && !string.Equals(name, flownFor, StringComparison.OrdinalIgnoreCase))
			{
				LastFlight = -1f;
			}
			if (kind == LookKind.Projectile && flights.TryGetValue(name, out Rect flown))
			{
				flight = flight.HasValue ? Union(flight.Value, flown) : flown;
			}
			Frame(flight);
			playing = Stage.StartCoroutine(kind == LookKind.Projectile ? Throw(name, hitEffect) : Show(name, asCast));
		}

		/// <summary>The part of the drawing's plane a projectile of the content flying from a point to a point covers (its height drawn above its path, as the stage draws it), from the rules' motion of it (the game's, or a mod's as its template's), or null when it has none.</summary>
		public Rect? FlightArea(string projectile, Vector2 from, Vector2 to)
		{
			IProjectileMotion motion;
			try
			{
				using (Content.Use())
				{
					motion = ProjectileMotionTable.Load().CreateMotion(projectile);
				}
				if (motion == null)
				{
					return null;
				}
				motion.Fire(new DummyProjectile(from, to, Vector3.zero, arrived => { }), from, to);
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_EFFECTS no flight for " + projectile + ": " + exception.Message);
				return null;
			}
			Vector2 low = Vector2.Min(from, to);
			Vector2 high = Vector2.Max(from, to);
			const float step = 1f / 60f;
			for (float flown = 0f; flown < StageShot.LongestFlight; flown += step)
			{
				bool reached = motion.Tick(step);
				Vector2 drawn = new Vector2(motion.Position.x, motion.Position.y + motion.Position.z);
				low = Vector2.Min(low, drawn);
				high = Vector2.Max(high, drawn);
				if (reached)
				{
					break;
				}
			}
			return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
		}

		/// <summary>Frames the stage on the caster and the orc, and on a flight's area too when given (a high lob stays in sight, framed from its first throw on as far as it was seen to go), with room round it.</summary>
		private void Frame(Rect? flight)
		{
			if (Stage == null || board.width <= 0f)
			{
				return;
			}
			Rect area = board;
			if (flight.HasValue)
			{
				Rect room = Rect.MinMaxRect(flight.Value.xMin - FlightRoom, flight.Value.yMin - FlightRoom, flight.Value.xMax + FlightRoom, flight.Value.yMax + FlightRoom);
				if (!board.Contains(room.min) || !board.Contains(room.max))
				{
					area = StudioStage.Fit(Union(board, room), 0f, (float)Width / Height);
				}
			}
			Stage.FrameArea(area);
		}

		/// <summary>The room kept round a flight in the frame, in units.</summary>
		public const float FlightRoom = 0.35f;

		/// <summary>The part of the drawing's plane a projectile on the stage draws now (its sprites showing), or null when none shows.</summary>
		private static Rect? DrawnArea(StageShot shot)
		{
			Rect? area = null;
			foreach (SpriteRenderer sprite in shot.GetComponentsInChildren<SpriteRenderer>())
			{
				if (sprite.enabled && sprite.sprite != null)
				{
					Rect drawn = Rect.MinMaxRect(sprite.bounds.min.x, sprite.bounds.min.y, sprite.bounds.max.x, sprite.bounds.max.y);
					area = area.HasValue ? Union(area.Value, drawn) : drawn;
				}
			}
			return area;
		}

		/// <summary>Whether two flight estimates are the same (a projectile's flight unchanged since it was last thrown).</summary>
		private static bool Same(Rect? a, Rect? b)
		{
			return a.HasValue == b.HasValue && (!a.HasValue || (a.Value.min - b.Value.min).magnitude < 0.05f && (a.Value.max - b.Value.max).magnitude < 0.05f);
		}

		private static Rect Union(Rect a, Rect b)
		{
			return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
		}

		private IEnumerator Throw(string projectile, string hitEffect)
		{
			bool action = false;
			Action<string> heard = e => action |= e == "AbilityAction";
			Caster.AnimationEvent += heard;
			Caster.FaceToward(Target.Spot);
			Caster.Play(ThrowAnimation, Target.Spot);
			float waited = 0f;
			while (!action && waited < ThrowAfter)
			{
				waited += Time.deltaTime;
				yield return null;
			}
			Caster.AnimationEvent -= heard;
			Vector2 from = StageLooks.AttachPoint(Caster, "CastPoint") ?? StageLooks.AttachPoint(Caster, "Chest") ?? Caster.Spot + new Vector2(0f, 0.8f);
			Vector2 to = StageLooks.AttachPoint(Target, "Chest") ?? Target.Spot + new Vector2(0f, 0.8f);
			Shot = StageLooks.Throw(Stage, projectile, from, to);
			while (Shot != null && !Shot.Arrived)
			{
				Rect? drawn = DrawnArea(Shot);
				if (drawn.HasValue)
				{
					Rect flown = flights.TryGetValue(projectile, out Rect before) ? Union(before, drawn.Value) : drawn.Value;
					flights[projectile] = flown;
					if (!Stage.Framed.Contains(drawn.Value.min) || !Stage.Framed.Contains(drawn.Value.max))
					{
						Frame(flown);
					}
				}
				yield return null;
			}
			if (Shot != null)
			{
				LastFlight = Shot.Flown;
				flownFor = projectile;
				Flights++;
			}
			if (Target.Has(StageActor.TakeDamage))
			{
				Target.Play(StageActor.TakeDamage);
			}
			if (!string.IsNullOrEmpty(hitEffect))
			{
				Look = StageLooks.Show(Stage, hitEffect, Target, false);
			}
			yield return new WaitForSeconds(0.6f);
			playing = null;
		}

		/// <summary>Whether the effect played last on the caster started at once there, since none of its parts waits for a moment of the cast (StageLook.StartedAtOnce: one put on a place starts on start).</summary>
		public bool StartedAtOnce { get; private set; }

		private IEnumerator Show(string effect, bool asCast)
		{
			StartedAtOnce = false;
			if (asCast)
			{
				Look = StageLooks.Show(Stage, effect, Caster, true);
				Look?.HideLayers(HiddenLayers);
				StartedAtOnce = Look != null && Look.StartedAtOnce;
				Caster.FaceToward(Target.Spot);
				StagePlay play = Caster.Play(Caster.Has("SpellCastA") ? "SpellCastA" : "Attack", Target.Spot);
				if (play.how != StagePlays.Played && Look != null)
				{
					Look.Send("AbilityStart");
					Look.Send("AbilityAction");
				}
				float seconds = Mathf.Max(0.8f, Caster.Duration(play.played ?? "Attack"));
				yield return null;
				Missing("AbilityStart");
				yield return new WaitForSeconds(seconds * 0.5f);
				Missing("AbilityAction");
				yield return new WaitForSeconds(seconds * 0.5f);
				if (play.how != StagePlays.Played)
				{
					Look?.Send("AbilityEnd");
				}
				else
				{
					Missing("AbilityEnd");
				}
			}
			else
			{
				if (Target.Has(StageActor.TakeDamage))
				{
					Target.Play(StageActor.TakeDamage);
				}
				Look = StageLooks.Show(Stage, effect, Target, false);
				Look?.HideLayers(HiddenLayers);
			}
			float shown = 0f;
			while (Look != null && shown < StageLook.Longest)
			{
				shown += Time.deltaTime;
				yield return null;
			}
			playing = null;
		}

		/// <summary>Sends the look playing as a cast effect one of the cast's moments its caster's animation didn't give by now (a body whose animation has no such event, a mod's flipbook without its moments), so its stages still come one after another.</summary>
		private void Missing(string moment)
		{
			if (Look != null && !Look.Sent.Contains(moment))
			{
				Look.Send(moment);
			}
		}

		/// <summary>Takes the stage away.</summary>
		public void Close()
		{
			if (Stage != null)
			{
				Stage.Close();
				Stage = null;
			}
		}
	}
}
