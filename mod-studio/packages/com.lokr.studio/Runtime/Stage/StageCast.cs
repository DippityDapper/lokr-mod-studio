using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.Legends.Model.Game.Units.Abilities;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Why a cast couldn't be played on the stage, as codes.</summary>
	public static class StageCastProblems
	{
		/// <summary>No actor stands on the caster's hex.</summary>
		public const string NoCaster = "no_caster";

		/// <summary>The record isn't of a cast done (refused, or aimed only): only its reach was shown.</summary>
		public const string NotCast = "not_cast";
	}

	/// <summary>A cast played on the stage from its Rules record: the reach, area and target tinted, the caster turned toward its aim and playing the ability's animation aimed there (its version for the angle to its target when its body has versions by angle, StageActor.Play; standing in when its body lacks it), its look as the fight showed it (its cast effect given to the caster before it plays, its projectiles thrown and hit effects started at their times: StageLooks), a health bar over each unit from the start (StageBar) falling with each hit, each unit's hits shown at their times (TakeDamage, or Death for the killing one, and the damage floated), misses and dodges (Dodge and a word floated), the statuses put on as icons beside the bars at their times, each unit sliding to every hex it was pushed, pulled or moved into at its time; the tints as they were once it is over, the bars at each unit's health after it, the dead left lying (StudioStage.StandAll stands them up and takes the bars away).</summary>
	public sealed class StageCast
	{
		/// <summary>The colour of a number for health lost.</summary>
		public static readonly Color HealthColor = new Color(1f, 0.36f, 0.3f);

		/// <summary>The colour of a number for armor broken only.</summary>
		public static readonly Color ArmorColor = new Color(0.72f, 0.82f, 0.95f);

		/// <summary>The colour of a miss or a dodge.</summary>
		public static readonly Color MissColor = new Color(0.95f, 0.92f, 0.8f);

		/// <summary>The colour of a status without a picture of its own.</summary>
		public static readonly Color StatusColor = new Color(1f, 0.62f, 0.2f);

		/// <summary>The beat that puts a status on a unit.</summary>
		public const string Status = "status";

		/// <summary>The beat that moves a unit into a hex (pushed, pulled or on its own).</summary>
		public const string Move = "move";

		/// <summary>How long a unit takes to slide into the next hex, in game seconds (a knockback's whole slide is about this long).</summary>
		public const float SlideSeconds = 0.15f;

		private readonly Dictionary<BoardHex, StageActor> placed = new Dictionary<BoardHex, StageActor>();

		/// <summary>The game's frames a second, the record's times' unit.</summary>
		public const float FramesPerSecond = 60f;

		private readonly StudioStage stage;

		/// <summary>A cast of this record to be played on this stage.</summary>
		public StageCast(StudioStage stage, CastRecord record)
		{
			this.stage = stage;
			Record = record;
		}

		/// <summary>The record played.</summary>
		public CastRecord Record { get; }

		/// <summary>Whether it is over.</summary>
		public bool Done { get; private set; }

		/// <summary>Why it couldn't be played (StageCastProblems), or null.</summary>
		public string Problem { get; private set; }

		/// <summary>How the caster's animation played.</summary>
		public StagePlay CasterPlay { get; private set; }

		/// <summary>The numbers and words floated, in order.</summary>
		public List<string> Floated { get; } = new List<string>();

		/// <summary>The effects shown (the cast's look: its cast effect, hit effects), in order.</summary>
		public List<StageLook> Looks { get; } = new List<StageLook>();

		/// <summary>The projectiles thrown, in order.</summary>
		public List<StageShot> Shots { get; } = new List<StageShot>();

		/// <summary>The hexes units slid into, in order (as "label:column,row").</summary>
		public List<string> Slid { get; } = new List<string>();

		/// <summary>The time it is held at (seconds after the ability was used): it plays up to there and waits until the time is raised or let go (negative: not held; Step in the flow view).</summary>
		public float Until = -1f;

		/// <summary>How far it has played, in seconds after the ability was used (the cast's own time, at its speed).</summary>
		public float Elapsed { get; private set; }

		private float heldFor;

		/// <summary>Whether it is held now or was held (its own time then lags the clock's).</summary>
		public bool Held => Until >= 0f || heldFor > 0f;

		/// <summary>The cast's own time now (seconds after the ability was used, at its speed), never past Until while it is held; the time spent held is kept, so it goes on from where it waited.</summary>
		private float Clock(float started, float speed)
		{
			float now = (Time.time - started) * speed - heldFor;
			if (Until >= 0f && now > Until)
			{
				heldFor += now - Until;
				now = Until;
			}
			Elapsed = now;
			return now;
		}

		/// <summary>Plays it, a frame at a time (held at Until while that is set).</summary>
		public IEnumerator Run()
		{
			UnitRecord casterRecord = Record.Caster;
			placed.Clear();
			foreach (UnitRecord unit in Record.units)
			{
				StageActor standing = stage.ActorAt(unit.hex);
				if (standing != null)
				{
					placed[unit.hex] = standing;
				}
			}
			StageActor caster = casterRecord == null ? null : ActorOf(casterRecord.hex);
			if (caster == null)
			{
				Problem = StageCastProblems.NoCaster;
				Done = true;
				yield break;
			}
			stage.Highlight(Record);
			if (Record.answer != CastAnswers.Done)
			{
				Problem = StageCastProblems.NotCast;
				Done = true;
				yield break;
			}
			if (Record.aimed && Record.target != caster.Hex)
			{
				caster.FaceToward(stage.Center(Record.target));
			}
			List<LookRecord> looks = (Record.looks ?? new List<LookRecord>()).OrderBy(l => l.frame).ToList();
			List<StageLook> casts = new List<StageLook>();
			foreach (LookRecord look in looks.Where(l => l.kind == LookRecords.Cast && l.hex == caster.Hex && l.frame <= 6).ToList())
			{
				StageLook shown = StageLooks.Show(stage, look.name, caster, true);
				if (shown != null)
				{
					casts.Add(shown);
					Looks.Add(shown);
				}
				looks.Remove(look);
			}
			CasterPlay = caster.Play(Record.animation, Record.aimed ? stage.Center(Record.target) : (Vector2?)null);
			if (CasterPlay.how != StagePlays.Played)
			{
				foreach (StageLook cast in casts)
				{
					cast.Send("AbilityStart");
					cast.Send("AbilityAction");
				}
			}
			Dictionary<UnitRecord, float> health = new Dictionary<UnitRecord, float>();
			foreach (UnitRecord unit in Record.units)
			{
				health[unit] = unit.healthBefore;
				stage.BarOf(ActorOf(unit.hex))?.Set(Fraction(unit, unit.healthBefore), true);
			}
			List<(float at, UnitRecord unit, DamageRecord hit, string what, StatusRecord status, MoveRecord move)> beats = Beats();
			float started = Time.time;
			float speed = Mathf.Max(0.05f, stage.CastSpeed);
			int nextLook = 0;
			foreach ((float at, UnitRecord unit, DamageRecord hit, string what, StatusRecord status, MoveRecord move) in beats)
			{
				while (Clock(started, speed) < at)
				{
					nextLook = ShowLooks(looks, nextLook, Elapsed);
					ShowSummons(Elapsed);
					yield return null;
				}
				nextLook = ShowLooks(looks, nextLook, at);
				ShowSummons(at);
				StageActor actor = ActorOf(unit.hex);
				if (actor == null)
				{
					continue;
				}
				if (what == Move)
				{
					stage.Slide(actor, move.to, SlideSeconds / speed);
					Slid.Add(unit.label + ":" + move.to.column + "," + move.to.row);
					continue;
				}
				if (what == Status)
				{
					stage.BarOf(actor)?.AddStatus(IconOf(status.status), StatusColor);
					continue;
				}
				Show(actor, unit, hit, what);
				if (hit != null)
				{
					health[unit] = Mathf.Max(0f, health[unit] - hit.healthLost);
					stage.BarOf(actor)?.Set(Fraction(unit, health[unit]));
				}
			}
			foreach (UnitRecord unit in Record.units)
			{
				stage.BarOf(ActorOf(unit.hex))?.Set(Fraction(unit, unit.healthAfter));
			}
			float summoned = (Record.summoned ?? new List<SummonRecord>()).Select(m => Mathf.Min(m.goneFrame >= 0 ? m.goneFrame : m.frame, Record.castFrames + 3 * (int)FramesPerSecond) / FramesPerSecond).DefaultIfEmpty(0f).Max();
			float end = Mathf.Max(Mathf.Max(Record.castFrames / FramesPerSecond, beats.Count > 0 ? beats[beats.Count - 1].at : 0f, looks.Count > 0 ? looks[looks.Count - 1].frame / FramesPerSecond : 0f), summoned) + StageNumber.Seconds;
			bool ended = false;
			while (Clock(started, speed) < end)
			{
				nextLook = ShowLooks(looks, nextLook, Elapsed);
				ShowSummons(Elapsed);
				if (!ended && CasterPlay.how != StagePlays.Played && Elapsed >= Record.castFrames / FramesPerSecond)
				{
					ended = true;
					foreach (StageLook cast in casts.Where(c => c != null))
					{
						cast.Send("AbilityEnd");
					}
				}
				yield return null;
			}
			TakeSummonsAway();
			stage.ClearHighlights();
			Done = true;
		}

		/// <summary>Shows the looks due by a time (seconds after the ability was used), from the next one not shown yet; the next one not shown after.</summary>
		private int ShowLooks(List<LookRecord> looks, int next, float now)
		{
			while (next < looks.Count && looks[next].frame / FramesPerSecond <= now)
			{
				LookRecord look = looks[next];
				next++;
				if (look.kind == LookRecords.Projectile)
				{
					StageShot shot = StageLooks.Throw(stage, look.name, look.from, look.to);
					if (shot != null)
					{
						Shots.Add(shot);
					}
					continue;
				}
				StageActor on = look.kind == LookRecords.AtPlace ? null : ActorOf(look.hex);
				StageLook shown = StageLooks.Show(stage, look.name, on, look.kind == LookRecords.Cast && on != null, look.from);
				if (shown != null)
				{
					Looks.Add(shown);
				}
			}
			return next;
		}

		/// <summary>The actor that stood on a hex when the cast began (it may have moved since), or null.</summary>
		private StageActor ActorOf(BoardHex hex)
		{
			return placed.TryGetValue(hex, out StageActor actor) && actor != null ? actor : null;
		}

		private int nextSummon;

		private readonly List<(SummonRecord record, StageActor actor)> summons = new List<(SummonRecord, StageActor)>();

		/// <summary>The units summoned shown, by unit id and hex, in order.</summary>
		public List<string> Summoned { get; } = new List<string>();

		/// <summary>Shows the units summoned by a time (seconds after the ability was used) standing on their hexes, and takes away those gone by then.</summary>
		private void ShowSummons(float now)
		{
			List<SummonRecord> all = Record.summoned ?? new List<SummonRecord>();
			while (nextSummon < all.Count && all[nextSummon].frame / FramesPerSecond <= now)
			{
				SummonRecord summon = all[nextSummon];
				nextSummon++;
				if (stage.ActorAt(summon.hex) == null && stage.TryAdd(summon.unit, summon.hex, false, out StageActor actor, out string _))
				{
					summons.Add((summon, actor));
					Summoned.Add(summon.unit + ":" + summon.hex.column + "," + summon.hex.row);
				}
			}
			foreach ((SummonRecord record, StageActor actor) in summons.Where(s => s.actor != null && s.record.goneFrame >= 0 && s.record.goneFrame / FramesPerSecond <= now).ToList())
			{
				stage.Remove(actor);
				summons.Remove((record, actor));
			}
		}

		/// <summary>Takes away every unit summoned still standing (the stage shows the fight as it was before the cast once it is over).</summary>
		public void TakeSummonsAway()
		{
			foreach ((SummonRecord _, StageActor actor) in summons.Where(s => s.actor != null).ToList())
			{
				stage.Remove(actor);
			}
			summons.Clear();
		}

		/// <summary>The cast's beats in time order: each hit (the last of a unit killed shown as its death), each miss or dodge, each status, each hex a unit moved into.</summary>
		private List<(float at, UnitRecord unit, DamageRecord hit, string what, StatusRecord status, MoveRecord move)> Beats()
		{
			List<(float at, UnitRecord unit, DamageRecord hit, string what, StatusRecord status, MoveRecord move)> beats = new List<(float, UnitRecord, DamageRecord, string, StatusRecord, MoveRecord)>();
			foreach (UnitRecord unit in Record.units)
			{
				for (int i = 0; i < unit.hits.Count; i++)
				{
					bool killing = unit.killed && i == unit.hits.Count - 1;
					beats.Add((unit.hits[i].frame / FramesPerSecond, unit, unit.hits[i], killing ? StageActor.Death : StageActor.TakeDamage, null, null));
				}
				if (unit.killed && unit.hits.Count == 0 && unit.deathFrame >= 0)
				{
					beats.Add((unit.deathFrame / FramesPerSecond, unit, null, StageActor.Death, null, null));
				}
				if ((unit.missed || unit.dodged) && unit.missFrame >= 0)
				{
					beats.Add((unit.missFrame / FramesPerSecond, unit, null, StageActor.Dodge, null, null));
				}
				foreach (StatusRecord status in unit.statuses)
				{
					beats.Add((status.frame / FramesPerSecond + 0.2f, unit, null, Status, status, null));
				}
				foreach (MoveRecord move in unit.moves ?? new List<MoveRecord>())
				{
					beats.Add((Mathf.Max(0f, move.frame / FramesPerSecond - SlideSeconds), unit, null, Move, null, move));
				}
			}
			return beats.OrderBy(b => b.at).ToList();
		}

		private void Show(StageActor actor, UnitRecord unit, DamageRecord hit, string what)
		{
			if (what == StageActor.Dodge)
			{
				if (actor.Has(StageActor.Dodge))
				{
					actor.Play(StageActor.Dodge);
				}
				Float(actor, unit.dodged ? StudioText.Get("stage.number.dodged") : StudioText.Get("stage.number.missed"), MissColor);
				return;
			}
			if (what == StageActor.Death || actor.Has(what))
			{
				actor.Play(what);
			}
			if (hit != null)
			{
				int lost = Mathf.RoundToInt(hit.healthLost + hit.armorBroken);
				Float(actor, (-lost).ToString(CultureInfo.InvariantCulture), hit.healthLost > 0f ? HealthColor : ArmorColor);
			}
		}

		/// <summary>A unit's health as a fraction of its most (its definition's health_max, else its health before the cast).</summary>
		private float Fraction(UnitRecord unit, float health)
		{
			StageActor actor = ActorOf(unit.hex);
			float most = actor != null && actor.Definition != null && actor.Definition.stats != null && actor.Definition.stats.TryGetValue("health_max", out float max) && max > 0f ? max : unit.healthBefore;
			return most > 0f ? health / most : 0f;
		}

		/// <summary>The picture of a status (its modifier's icon, from the game's images bundle as the fight's unit details draw it), or null when it has none or PlainPictures is on.</summary>
		private Sprite IconOf(string modifier)
		{
			if (PlainPictures.On)
			{
				return null;
			}
			try
			{
				string icon;
				using (stage.Content.Use())
				{
					icon = AbilitiesDefinitions.instance.ability_modifiers.TryGetValue(modifier ?? "", out Modifier found) ? found.Icon : null;
				}
				return string.IsNullOrEmpty(icon) ? null : AssetBundleManager.LoadAsset<Sprite>("images", "Asst_EncounterModifierIcons_" + icon);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_STAGE no icon for " + modifier + ": " + exception.Message);
				return null;
			}
		}

		private void Float(StageActor actor, string text, Color color)
		{
			stage.Float(actor, text, color);
			Floated.Add(text);
		}
	}
}
