using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.ExoSkeleton;
using Ironhide.Legends.Controller.Game.Activities;
using Ironhide.Legends.Model.Game.Units.Projectiles;
using Ironhide.Legends.View.Game.FX;
using Ironhide.Legends.View.Game.Projectiles;
using Ironhide.Legends.View.Game.Scene;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A projectile flying on the stage: the game's own view of it (the game's or a mod's prefab, its motion, spin and trail) fired as the fight fires it (with a projectile that only travels, from the fight's start to its aim, their heights kept, so it is drawn where the game draws it) and flown on the stage's clock at its cast speed, hidden on arriving as the fight hides it, taken away once its trail has played out.</summary>
	public sealed class StageShot : MonoBehaviour
	{
		/// <summary>How long a shot that never arrives flies at most, in seconds.</summary>
		public const float LongestFlight = 6f;

		/// <summary>How long it stays after arriving, its trail playing out, in seconds.</summary>
		public const float AfterArriving = 1.5f;

		private ProjectileViewComponent view;

		private ProjectileMovement movement;

		private ProjectileVisibilityControl visibility;

		private StudioStage stage;

		private float flown;

		private float arrivedAt = -1f;

		/// <summary>The projectile's name.</summary>
		public string Kind { get; private set; }

		/// <summary>Where it was fired from, on the drawing's plane (its height drawn: Drawn).</summary>
		public Vector2 From { get; private set; }

		/// <summary>Where it was fired at, on the drawing's plane (its height drawn: Drawn).</summary>
		public Vector2 To { get; private set; }

		/// <summary>Whether it has arrived (hidden, its trail playing out).</summary>
		public bool Arrived => arrivedAt >= 0f;

		/// <summary>Seconds it has flown, on the stage's clock.</summary>
		public float Flown => flown;

		/// <summary>How far along its way it is, from 0 to 1 by distance.</summary>
		public float Progress
		{
			get
			{
				if (Arrived)
				{
					return 1f;
				}
				float whole = (To - From).magnitude;
				return whole <= 0.0001f ? 1f : Mathf.Clamp01((Drawn(movement.Position) - From).magnitude / whole);
			}
		}

		/// <summary>Where its movement has it now (its height in z, drawn at x, y + z).</summary>
		public Vector3 Position => movement.Position;

		/// <summary>Where a point of a flight is drawn: its height above the board (z) added to y, as the game's projectile view draws it (ProjectileViewComponent.UpdateTransforms).</summary>
		public static Vector2 Drawn(Vector3 at)
		{
			return new Vector2(at.x, at.y + at.z);
		}

		/// <summary>Takes up a freshly made projectile and fires it from a point to a point (on the board, and how high above it in z, as the fight gives them).</summary>
		internal void Fire(StudioStage on, string kind, Vector3 from, Vector3 to)
		{
			stage = on;
			Kind = kind;
			From = Drawn(from);
			To = Drawn(to);
			view = GetComponent<ProjectileViewComponent>();
			movement = GetComponent<ProjectileMovement>();
			visibility = GetComponent<ProjectileVisibilityControl>();
			Component followed = InterfaceDataRepository.instance.projectileToFollow;
			view.SetProjectile(new DummyProjectile(from, to, Vector3.zero, arrived => { }));
			InterfaceDataRepository.instance.projectileToFollow = followed;
			view.enabled = false;
		}

		/// <summary>Flies it on by one frame of the stage's clock, as its view's Update would.</summary>
		private void Update()
		{
			StudioFrames.Wake(0.5f);
			float seconds = Time.deltaTime * Mathf.Max(0.05f, stage != null ? stage.CastSpeed : 1f);
			if (!Arrived)
			{
				flown += seconds;
				bool reached = movement.Tick(seconds);
				view.UpdateTransforms(movement.Position, movement.Direction.normalized);
				if (reached || flown >= LongestFlight)
				{
					arrivedAt = flown;
					visibility?.MakeInvisible();
				}
				return;
			}
			flown += seconds;
			if (flown - arrivedAt >= AfterArriving)
			{
				Destroy(gameObject);
			}
		}
	}

	/// <summary>An effect playing on the stage: the game's own effect (an FXMega, the game's or a mod's built from its frames) on a unit's attach points or at a place, its sounds played as the game plays them (each part's sound group as it is made and stopped as it is removed, a cast effect's as its unit's sounds say, a mod's stage shown later as it shows) on a stage that plays them (StudioStage.EffectSounds: the quick fight's, through FightSounds), silent on the others; as a cast effect it takes its unit's animation events as they come (AbilityStart, AbilityAction, AbilityEnd: its stages one after another, ended with the ability as in the fight), unless none of its parts waits for one (an effect put on a place, starting on start), else it starts at once as a hit's does; taken away once none of its parts shows (a cast effect's once it is finished too, so a stage waiting for a later moment still shows), or when its time is up.</summary>
	public sealed class StageLook : MonoBehaviour
	{
		/// <summary>How long an effect stays at most, in seconds (one that loops waits for an event that may never come).</summary>
		public const float Longest = 8f;

		private FXMegaComponent mega;

		private StageActor actor;

		private float shown;

		private bool started;

		private bool everShown;

		private readonly Dictionary<FXMegaComponentAction, string> sounds = new Dictionary<FXMegaComponentAction, string>();

		private readonly HashSet<FXMegaComponentAction> soundsAwaitingRemove = new HashSet<FXMegaComponentAction>();

		private readonly Dictionary<FXComponentDelayed, (FXMegaComponentAction action, string sound, bool played)> delayedSounds = new Dictionary<FXComponentDelayed, (FXMegaComponentAction, string, bool)>();

		/// <summary>The effect's name.</summary>
		public string Effect { get; private set; }

		/// <summary>The unit it is on, or null at a place.</summary>
		public StageActor On => actor;

		/// <summary>The events it was sent, in order.</summary>
		public List<string> Sent { get; } = new List<string>();

		/// <summary>The stage it plays on (its camera shaken when a part shakes), or null.</summary>
		public StudioStage Stage { get; internal set; }

		private readonly HashSet<int> hiddenLayers = new HashSet<int>();

		/// <summary>Hides layers of a particle effect while editing (by their index: the systems of its parts, in order), in the parts it has and those to come; the effect's file keeps them.</summary>
		public void HideLayers(IEnumerable<int> layers)
		{
			hiddenLayers.Clear();
			hiddenLayers.UnionWith(layers ?? Enumerable.Empty<int>());
			foreach (FXMegaComponentAction action in mega != null ? mega.actions ?? new List<FXMegaComponentAction>() : new List<FXMegaComponentAction>())
			{
				foreach (FXComponent part in action.fxInstances.Where(p => p != null))
				{
					Hide(part.gameObject);
				}
			}
		}

		/// <summary>Switches off the drawing of a particle part's hidden layers (its systems at those places, with their sub-emitters).</summary>
		private void Hide(GameObject part)
		{
			if (hiddenLayers.Count == 0 || part.GetComponent<FXComponentParticles>() == null)
			{
				return;
			}
			int index = 0;
			foreach (Transform child in part.transform)
			{
				if (child.GetComponent<ParticleSystem>() == null)
				{
					continue;
				}
				foreach (Renderer drawn in child.GetComponentsInChildren<Renderer>(true))
				{
					drawn.enabled = !hiddenLayers.Contains(index);
				}
				index++;
			}
		}

		/// <summary>The camera shake a part (or the effect itself) asks for as it shows: a mod's FXShakeCamera (its strength and length) or the game's FXMegaShakeCamera (the game's shake), played on the stage.</summary>
		private void ShakeFor(GameObject shown)
		{
			if (Stage == null || shown == null)
			{
				return;
			}
			FXShakeCamera own = shown.GetComponentsInChildren<FXShakeCamera>(true).FirstOrDefault();
			if (own != null)
			{
				Stage.Shake(own.strength, own.length);
			}
			else if (shown.GetComponentsInChildren<FXMegaShakeCamera>(true).Length > 0)
			{
				Stage.Shake(1f, (float)Lokr.Studio.Effects.LookShake.GameLength);
			}
		}

		/// <summary>Whether any of its parts shows now.</summary>
		public bool Showing => mega != null && mega.HasFXRunning();

		/// <summary>Takes up a freshly made effect: given to a unit as its cast effect (waiting for its events), started at once on a unit, or at a place.</summary>
		internal void Begin(string effect, StageActor on, bool asCast, Vector2 at)
		{
			Effect = effect;
			actor = on;
			mega = GetComponent<FXMegaComponent>();
			SoundConfig own = asCast && on != null ? on.Definition?.soundConfig : null;
			foreach (FXMegaComponentAction action in mega.actions ?? new List<FXMegaComponentAction>())
			{
				string group = action.SoundGroup;
				string sound = group.Length == 0 ? null : own != null ? own.ClipFor(group, group) : group;
				if (!string.IsNullOrWhiteSpace(sound))
				{
					sounds[action] = sound.Trim();
				}
				action.soundId = null;
			}
			if (Stage != null && GetComponent<FXMegaShakeCamera>() != null)
			{
				Stage.Shake(1f, (float)Lokr.Studio.Effects.LookShake.GameLength);
			}
			FXMegaController controller = GetComponent<FXMegaController>();
			AttachPointContainer container = on != null ? on.View.AttachPointContainer : GetComponent<AttachPointContainer>();
			if (on == null)
			{
				transform.position = new Vector3(at.x, at.y, transform.position.z);
			}
			if (asCast && on != null)
			{
				transform.SetParent(on.transform, false);
				mega.attachPointContainer = container;
				mega.Configure();
				on.AnimationEvent += Send;
				started = true;
				if (!WaitsForCast(mega))
				{
					StartedAtOnce = true;
					Send("start");
					return;
				}
				cast = true;
				return;
			}
			if (on != null && container != null)
			{
				transform.SetParent(container.ReferenceTransform, false);
			}
			if (controller != null)
			{
				controller.StartFX(container);
				SoundsOn("start");
			}
			else
			{
				mega.attachPointContainer = container;
				mega.Configure();
				Send("start");
			}
			started = true;
			NoTurnTicksInParts();
		}

		/// <summary>Whether it was asked to play as a cast effect but none of its parts waits for a moment of the cast (each starts on start: an effect made to be put on a unit or a place, which the fight starts as it is put there), so it started at once on its unit.</summary>
		public bool StartedAtOnce { get; private set; }

		/// <summary>Whether an effect has a part that starts on a moment of a cast (an animation event: AbilityStart, AbilityAction, one of a body's own), not only on start or stop: one that has none never shows as an ability's cast effect, and is put on a unit or place instead.</summary>
		public static bool WaitsForCast(FXMegaComponent effect)
		{
			return effect != null && (effect.actions ?? new List<FXMegaComponentAction>()).Any(a => a != null && !string.IsNullOrEmpty(a.createEventId) && a.createEventId != "start" && a.createEventId != "stop");
		}

		/// <summary>Sends it one of its unit's animation events (as the fight does), or start or stop; a cast effect's AbilityEnd ends it with the ability as the fight's does (FXMegaComponent.EndWithAbility: its parts still waiting for a remove event stop).</summary>
		public void Send(string eventId)
		{
			if (mega == null)
			{
				return;
			}
			Sent.Add(eventId);
			bool live = !mega.IsFinished;
			mega.HandleEvent(eventId);
			if (live)
			{
				SoundsOn(eventId);
			}
			if (cast && eventId == "AbilityEnd")
			{
				mega.EndWithAbility();
				foreach (FXMegaComponentAction waiting in soundsAwaitingRemove.ToList())
				{
					StopSounds(waiting);
				}
			}
			NoTurnTicksInParts();
		}

		/// <summary>Plays the sounds of the actions an event makes and stops those of the actions it removes, as the game's actions do (FXMegaComponentAction.HandleEvent), on a stage that plays effects' sounds.</summary>
		private void SoundsOn(string eventId)
		{
			if (Stage == null || !Stage.EffectSounds || mega == null)
			{
				return;
			}
			foreach (FXMegaComponentAction action in mega.actions ?? new List<FXMegaComponentAction>())
			{
				if (action == null)
				{
					continue;
				}
				if (eventId == action.createEventId)
				{
					if (sounds.TryGetValue(action, out string sound))
					{
						Lokr.Studio.Sounds.FightSounds.Play(sound);
						if (!string.IsNullOrEmpty(action.removeEventId))
						{
							soundsAwaitingRemove.Add(action);
						}
					}
				}
				else if (eventId == action.removeEventId)
				{
					StopSounds(action);
				}
			}
		}

		/// <summary>Stops an action's sound and the sounds of its parts shown later that played, as its parts are removed.</summary>
		private void StopSounds(FXMegaComponentAction action)
		{
			soundsAwaitingRemove.Remove(action);
			if (Stage == null || !Stage.EffectSounds)
			{
				return;
			}
			if (sounds.TryGetValue(action, out string sound))
			{
				Lokr.Studio.Sounds.FightSounds.Stop(sound);
			}
			foreach (KeyValuePair<FXComponentDelayed, (FXMegaComponentAction action, string sound, bool played)> delayed in delayedSounds.Where(d => d.Value.action == action && d.Value.played).ToList())
			{
				Lokr.Studio.Sounds.FightSounds.Stop(delayed.Value.sound);
			}
		}

		/// <summary>Plays the sound of each of a mod's stages shown later (FXComponentDelayed) once it shows, as the game's does.</summary>
		private void DelayedSounds()
		{
			if (delayedSounds.Count == 0 || Stage == null || !Stage.EffectSounds)
			{
				return;
			}
			foreach (KeyValuePair<FXComponentDelayed, (FXMegaComponentAction action, string sound, bool played)> delayed in delayedSounds.Where(d => !d.Value.played && d.Key != null && !d.Key.Waiting && d.Key.Showing).ToList())
			{
				Lokr.Studio.Sounds.FightSounds.Play(delayed.Value.sound);
				delayedSounds[delayed.Key] = (delayed.Value.action, delayed.Value.sound, true);
			}
		}

		private bool cast;

		private readonly HashSet<FXComponent> partsSeen = new HashSet<FXComponent>();

		/// <summary>Turns off the game's turn tickers in the parts its actions made since it last looked (StageLooks.NoTurnTicks: a hit's GenericHitFX, made on its unit as the effect starts, asked the game for a stage of its own each frame), and takes the sound of a mod's stage shown later off it (FXComponentDelayed plays its own through the game's MasterAudio) to play it on a stage that plays effects' sounds.</summary>
		private void NoTurnTicksInParts()
		{
			if (mega == null)
			{
				return;
			}
			foreach (FXMegaComponentAction action in mega.actions ?? new List<FXMegaComponentAction>())
			{
				foreach (FXComponent part in action.fxInstances)
				{
					if (part != null && partsSeen.Add(part))
					{
						StageLooks.NoTurnTicks(part.gameObject);
						Hide(part.gameObject);
						ShakeFor(part.gameObject);
						if (part is FXComponentDelayed delayed)
						{
							string sound = (delayed.soundId ?? "").Trim();
							if (sound.Length > 0)
							{
								delayedSounds[delayed] = (action, sound, false);
							}
							delayed.soundId = null;
						}
					}
				}
			}
		}

		private void LateUpdate()
		{
			NoTurnTicksInParts();
			DelayedSounds();
		}

		/// <summary>Takes it away now, its parts with it.</summary>
		public void Stop()
		{
			if (mega != null)
			{
				foreach (FXMegaComponentAction action in mega.actions ?? new List<FXMegaComponentAction>())
				{
					foreach (FXComponent part in action.fxInstances.Where(p => p != null))
					{
						Destroy(part.gameObject);
					}
				}
			}
			Destroy(gameObject);
		}

		private void Update()
		{
			if (!started)
			{
				return;
			}
			StudioFrames.Wake(0.5f);
			shown += Time.deltaTime;
			bool showing = Showing;
			everShown |= showing;
			if (mega == null || shown >= Longest || everShown && !showing && (!cast || mega.IsFinished) || mega.IsFinished && !showing && shown > 0.25f)
			{
				Stop();
			}
		}

		private void OnDestroy()
		{
			if (actor != null)
			{
				actor.AnimationEvent -= Send;
			}
		}
	}

	/// <summary>Effects and projectiles shown on a stage as the fight shows them, from the stage's content (a mod's built from its files, ModEffects, else the game's from its bundles): a projectile thrown from a point to a point (StageShot), an effect on a unit as its cast effect or started at once, or at a place (StageLook); the attach points a unit's body has and where they are now.</summary>
	public static class StageLooks
	{
		/// <summary>The attach points every body is asked for, listed first when a body has them.</summary>
		public static readonly string[] Usual = { "Chest", "Head", "CastPoint", "Origin" };

		/// <summary>Throws a projectile of the content (the game's or a mod's) from a point to a point on the stage (on the board, and how high above it in z, as the fight's projectile has them: drawn at x, y + z; a point on the drawing's plane has z 0); null (logged) when the content has no projectile of that name.</summary>
		public static StageShot Throw(StudioStage stage, string kind, Vector3 from, Vector3 to)
		{
			if (stage == null || string.IsNullOrEmpty(kind) || !PlainPictures.Shows(kind))
			{
				return null;
			}
			try
			{
				GameObject prefab;
				using (stage.Content.Use())
				{
					prefab = DataHelper.LoadProjectile(kind);
				}
				if (prefab == null || prefab.GetComponent<ProjectileViewComponent>() == null || prefab.GetComponent<ProjectileMovement>() == null)
				{
					Debug.LogWarning("STUDIO_STAGE no projectile " + kind);
					return null;
				}
				GameObject made = UnityEngine.Object.Instantiate(prefab, stage.transform);
				NoTurnTicks(made);
				FXShakeCamera shake = made.GetComponentsInChildren<FXShakeCamera>(true).FirstOrDefault();
				if (shake != null)
				{
					stage.Shake(shake.strength, shake.length);
				}
				else if (made.GetComponentsInChildren<FXMegaShakeCamera>(true).Length > 0)
				{
					stage.Shake(1f, (float)Lokr.Studio.Effects.LookShake.GameLength);
				}
				made.name = "Shot " + kind;
				StageShot shot = made.AddComponent<StageShot>();
				shot.Fire(stage, kind, from, to);
				return shot;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_STAGE projectile " + kind + " can't fly here: " + exception.Message);
				return null;
			}
		}

		/// <summary>Shows an effect of the content on a unit (as its cast effect: played as its animation's events come; else started at once) or, without one, at a place; null (logged) when the content has no effect of that name.</summary>
		public static StageLook Show(StudioStage stage, string effect, StageActor on, bool asCast, Vector2 at = default(Vector2))
		{
			if (stage == null || string.IsNullOrEmpty(effect) || !PlainPictures.Shows(effect))
			{
				return null;
			}
			try
			{
				GameObject prefab;
				using (stage.Content.Use())
				{
					prefab = DataHelper.LoadFXMega(effect);
				}
				if (prefab == null || prefab.GetComponent<FXMegaComponent>() == null)
				{
					Debug.LogWarning("STUDIO_STAGE no effect " + effect);
					return null;
				}
				GameObject made = UnityEngine.Object.Instantiate(prefab, stage.transform);
				NoTurnTicks(made);
				made.name = "Look " + effect;
				StageLook look = made.AddComponent<StageLook>();
				look.Stage = stage;
				look.Begin(effect, on, asCast, at);
				return look;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_STAGE effect " + effect + " can't show here: " + exception.Message);
				return null;
			}
		}

		/// <summary>Turns off the game's turn tickers in something made from the game's prefabs (an effect, its parts, a projectile, a unit view: TurnActionTickerComponent tells the fight's turn controller each frame that an effect still plays, through the game's Stage.instance, which outside a fight makes a stage of its own that stays behind); a stage has no fight to tell.</summary>
		public static void NoTurnTicks(GameObject made)
		{
			foreach (TurnActionTickerComponent ticker in made.GetComponentsInChildren<TurnActionTickerComponent>(true))
			{
				ticker.enabled = false;
			}
		}

		/// <summary>The attach points a unit's body has (the usual ones first), by name.</summary>
		public static List<string> AttachPoints(StageActor actor)
		{
			ExoSkeletonData data = actor != null ? actor.GetComponentInChildren<ExoSkeletonData>(true) : null;
			IEnumerable<string> names = data != null && data.attachPoints != null ? data.attachPoints.Select(p => p.name).Where(n => !string.IsNullOrEmpty(n)) : Enumerable.Empty<string>();
			List<string> all = names.Distinct().ToList();
			return Usual.Where(all.Contains).Concat(all.Where(n => !Usual.Contains(n)).OrderBy(n => n, StringComparer.Ordinal)).ToList();
		}

		/// <summary>Where a unit's attach point is now on the drawing's plane (its first, when it has several), or null when its body has none of that name.</summary>
		public static Vector2? AttachPoint(StageActor actor, string name)
		{
			AttachPointContainer container = actor != null && actor.View != null ? actor.View.AttachPointContainer : null;
			if (container == null || container.ReferenceTransform == null)
			{
				return null;
			}
			List<Vector2> points = new List<Vector2>();
			container.GetAttachPoints(name, points);
			return points.Count == 0 ? (Vector2?)null : (Vector2)container.ReferenceTransform.TransformPoint(points[0]);
		}
	}
}
