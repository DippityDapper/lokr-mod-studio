using System;
using System.Collections.Generic;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.Model.Game.Units.Projectiles;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>What kind of look a cast showed, as codes: an effect following its unit (the ability's cast effect), an effect started on a unit (a hit's or an AttachEffect's), an effect at a place, a projectile thrown.</summary>
	public static class LookRecords
	{
		/// <summary>An effect given to its unit, which plays it as its animation's events come (the ability's cast effect, or an AttachEffect marked dependant).</summary>
		public const string Cast = "cast";

		/// <summary>An effect started at once on a unit (a hit's EffectName, an AttachEffect's).</summary>
		public const string OnUnit = "unit";

		/// <summary>An effect started at once at a place.</summary>
		public const string AtPlace = "place";

		/// <summary>A projectile thrown.</summary>
		public const string Projectile = "projectile";
	}

	/// <summary>One look a cast showed, as the fight asked for it: its kind (LookRecords), its effect's or projectile's name, the unit it is on (its record label and hex; for a projectile its target's, empty at a place), when (game frames after the ability was used), and for a projectile or a place where it starts and ends: on the board (x, y) and, for a projectile, how high above it (z, which the game's projectile view adds to y: a shot from unitPosition(%SOURCE, #CastPoint) starts at the cast point's height); a projectile ends where the game's view aims it (its target's attach point, else its target position, or where it lands when it misses).</summary>
	[Serializable]
	public sealed class LookRecord
	{
		public string kind;

		public string name;

		public string unit;

		public BoardHex hex;

		public int frame;

		public Vector3 from;

		public Vector3 to;

		public bool missed;

		/// <summary>The look as one line, for logs and tests.</summary>
		public override string ToString()
		{
			return kind + " " + name + " @" + frame + (string.IsNullOrEmpty(unit) ? "" : " on " + unit);
		}
	}

	/// <summary>One sound a fight asked for (IStagePresenter.PlaySound: an ability's PlaySound, a unit's moment from its soundConfig: its turn starting, a hit, its death, its walk's footsteps): its name (a sound group, the game's or a mod's), when (game frames from the beat's start), and whether it was asked to stop (a walk's footsteps fading out as the walk ends).</summary>
	[Serializable]
	public sealed class SoundRecord
	{
		public string name;

		public int frame;

		public bool stop;

		/// <summary>The sound as one line, for logs and tests.</summary>
		public override string ToString()
		{
			return (stop ? "stop " : "") + name + " @" + frame;
		}
	}

	/// <summary>The headless fight's presentation with an effect spawner that only records (a cast's looks, LookRecord), so the program's stage can play a cast's effects and projectiles as the fight asked for them; everything else is the headless presenter's, and effects still count as not shown (IStagePresenter.ShowsEffects), so nothing the fight decides changes. Projectiles are recorded from the fight's EntityAddedEvent while watching.</summary>
	public sealed class LookRecorder : IStagePresenter, IEffects
	{
		private readonly IStagePresenter inner;

		private readonly List<LookRecord> looks;

		private readonly Func<bool> watching;

		private readonly Func<int> now;

		private readonly Func<Unit, (string label, BoardHex hex)?> unitOf;

		private readonly List<SoundRecord> sounds;

		/// <summary>A recorder over the fight's presenter, adding to a cast's looks while watching says so, at the frame now gives, naming units as unitOf does (null: not one the record knows); given a list of sounds, it also records the sounds the fight asks for there (the fight then counts as playing audio, so its units' moments ask for theirs: nothing the fight decides changes, the sounds' names are only looked up), else it plays none.</summary>
		public LookRecorder(IStagePresenter inner, List<LookRecord> looks, Func<bool> watching, Func<int> now, Func<Unit, (string label, BoardHex hex)?> unitOf, List<SoundRecord> sounds = null)
		{
			this.inner = inner;
			this.looks = looks;
			this.watching = watching;
			this.now = now;
			this.unitOf = unitOf;
			this.sounds = sounds;
		}

		/// <summary>Records a projectile the fight added (the event's entity), while watching: from its start to where the game's projectile view aims it (ProjectileViewComponent.SetProjectile), heights kept.</summary>
		public void Added(EntityAddedEvent added)
		{
			if (!watching() || !(added.entity is Projectile projectile) || added.entity is DummyProjectile)
			{
				return;
			}
			Vector3 to = projectile.target == null || projectile.targetAttach == null || projectile.missed ? projectile.targetPosition : (Vector3)(projectile.target.position + projectile.target.GetAttachPoint(projectile.targetAttach));
			(string label, BoardHex hex)? target = projectile.target != null ? unitOf(projectile.target) : null;
			looks.Add(new LookRecord { kind = LookRecords.Projectile, name = projectile.kind, unit = target?.label ?? "", hex = target?.hex ?? default(BoardHex), frame = now(), from = projectile.startPosition, to = to, missed = projectile.missed });
		}

		private void Record(string kind, string name, Unit unit, Vector2 at)
		{
			if (!watching() || string.IsNullOrEmpty(name))
			{
				return;
			}
			(string label, BoardHex hex)? on = unit != null ? unitOf(unit) : null;
			looks.Add(new LookRecord { kind = kind, name = name, unit = on?.label ?? "", hex = on?.hex ?? default(BoardHex), frame = now(), from = at, to = at });
		}

		/// <summary>The recording spawner.</summary>
		public IEffects Fx => this;

		void IEffects.AddToUnit(string fxName, Unit unit, string tag)
		{
			Record(LookRecords.Cast, fxName, unit, unit != null ? (Vector2)unit.position : Vector2.zero);
		}

		IEffect IEffects.AddIndependentToUnit(string fxName, Unit unit, IReadOnlyList<KeyValuePair<string, string>> attachPointRenames)
		{
			Record(LookRecords.OnUnit, fxName, unit, unit != null ? (Vector2)unit.position : Vector2.zero);
			return null;
		}

		IEffect IEffects.AddIndependentToPosition(string fxName, Vector3 position, bool flipped)
		{
			Record(LookRecords.AtPlace, fxName, null, position);
			return null;
		}

		void IEffects.AddSimpleToUnit(string fxName, Unit unit)
		{
			Record(LookRecords.OnUnit, fxName, unit, unit != null ? (Vector2)unit.position : Vector2.zero);
		}

		void IEffects.AddSimpleToPoint(string fxName, Vector3 position)
		{
			Record(LookRecords.AtPlace, fxName, null, position);
		}

		/// <summary>Records the sound while watching, when it records sounds (a sound whose stop is recorded too), else the headless presenter's.</summary>
		public ISound PlaySound(string soundName)
		{
			if (sounds == null || string.IsNullOrWhiteSpace(soundName))
			{
				return inner.PlaySound(soundName);
			}
			Heard(soundName.Trim(), false);
			return new HeardSound(this, soundName.Trim());
		}

		/// <summary>Records the sound's stop, when it records sounds; the headless presenter's too.</summary>
		public void StopAllOfSound(string soundName)
		{
			if (sounds != null && !string.IsNullOrWhiteSpace(soundName))
			{
				Heard(soundName.Trim(), true);
			}
			inner.StopAllOfSound(soundName);
		}

		private void Heard(string name, bool stop)
		{
			if (watching())
			{
				sounds.Add(new SoundRecord { name = name, frame = now(), stop = stop });
			}
		}

		/// <summary>A recorded sound, whose fading out is recorded as its stop.</summary>
		private sealed class HeardSound : ISound
		{
			private readonly LookRecorder recorder;

			private readonly string name;

			private bool stopped;

			public HeardSound(LookRecorder recorder, string name)
			{
				this.recorder = recorder;
				this.name = name;
			}

			public void FadeOutAndStop(float seconds)
			{
				if (!stopped)
				{
					stopped = true;
					recorder.Heard(name, true);
				}
			}
		}

		/// <summary>The headless presenter's.</summary>
		public ITurnDriver SceneTurnDriver => inner.SceneTurnDriver;

		/// <summary>The headless presenter's: effects count as not shown, as in any headless fight.</summary>
		public bool ShowsEffects => inner.ShowsEffects;

		/// <summary>Whether it records sounds, else the headless presenter's (none).</summary>
		public bool PlaysAudio => sounds != null || inner.PlaysAudio;

		/// <summary>The headless presenter's.</summary>
		public bool IsHudBusy => inner.IsHudBusy;

		/// <summary>The headless presenter's.</summary>
		public void PrepareStepDust() => inner.PrepareStepDust();

		/// <summary>The headless presenter's.</summary>
		public void ShowStepDust(Vector2 position, Vector2 direction) => inner.ShowStepDust(position, direction);

		/// <summary>The headless presenter's.</summary>
		public void LoadUnitSounds(Unit unit) => inner.LoadUnitSounds(unit);

		/// <summary>The headless presenter's.</summary>
		public void HidePowerBarButtons() => inner.HidePowerBarButtons();

		/// <summary>The headless presenter's.</summary>
		public void InitiativeBarEndTurn() => inner.InitiativeBarEndTurn();

		/// <summary>The headless presenter's.</summary>
		public void FadePropsHidingUnits() => inner.FadePropsHidingUnits();

		/// <summary>The headless presenter's.</summary>
		public void RaiseEpicPopup(Unit unit) => inner.RaiseEpicPopup(unit);

		/// <summary>The headless presenter's.</summary>
		public void SetCameraTakenOver(bool takenOver) => inner.SetCameraTakenOver(takenOver);

		/// <summary>The headless presenter's.</summary>
		public void HideHudForAbility() => inner.HideHudForAbility();

		/// <summary>The headless presenter's.</summary>
		public Vector3 CameraFocus => inner.CameraFocus;

		/// <summary>The headless presenter's.</summary>
		public void ShowTargetingError(Vector2 position, bool withSound) => inner.ShowTargetingError(position, withSound);

		/// <summary>The headless presenter's.</summary>
		public void StartLogicTick(float time, TurnActionController.TickInfoType tickType, Vector3 position) => inner.StartLogicTick(time, tickType, position);
	}
}
