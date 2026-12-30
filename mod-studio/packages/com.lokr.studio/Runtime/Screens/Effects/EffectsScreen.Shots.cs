using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Effects;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The effects screen's projectile kinds (F6, the game's projectile.json kinds): what a projectile is made of in words (its frames, one of the mod's particle effects alone, a ray of its art, a lightning of its own colours), each with its own settings: the particle effect flown (with its frames too, or alone), a ray's width, scroll and whether its picture repeats, a lightning's colour, glow, width and jitter, a ray's or lightning's particle effects at its start and its end, and a several-sprite template's copies drawn or not. Every change goes to the session at once, the stage throwing it again from the caster's cast point.</summary>
	public sealed partial class EffectsScreen
	{
		/// <summary>A projectile's settings by what it is made of: its kind's chip, then its art or particle effect, its flight, its kind's own settings, its size and speed where its frames fly.</summary>
		private void ProjectileSettings(LookDraft draft)
		{
			ShotSetting(draft);
			switch (draft.Shot)
			{
				case ShotKind.Particles:
					ShotParticles(draft, false, false);
					FliesLike(draft);
					break;
				case ShotKind.Ray:
					ArtSetting();
					FliesLike(draft);
					RaySettings(draft);
					SharpSetting(draft);
					SpeedSetting(draft);
					Pieces(draft);
					break;
				case ShotKind.Lightning:
					FliesLike(draft);
					LightningSettings(draft);
					Pieces(draft);
					break;
				default:
					ArtSetting();
					FliesLike(draft);
					CopiesSetting(draft);
					SizeSetting(draft);
					SpeedSetting(draft);
					ShotParticles(draft, false, false);
					break;
			}
		}

		/// <summary>What the projectile is made of: a chip of the four kinds, each saying what it does, and what the one picked does.</summary>
		private void ShotSetting(LookDraft draft)
		{
			Heading(StudioText.Get("effects.settings.made_of"));
			ShotKind now = draft.Shot;
			ChoiceChip(LookShots.KindWords(now), anchor => Choices(anchor, StudioText.Get("effects.ask.made_of"), new[] { ShotKind.Frames, ShotKind.Particles, ShotKind.Ray, ShotKind.Lightning }.Select(k => (LookShots.KindWords(k), LookShots.KindAbout(k), k == now, (Action)(() => Said(session.UseShot(k)))))));
			Note(LookShots.KindAbout(now));
			if (shotProblem != null)
			{
				Note(shotProblem, "error");
			}
		}

		private string shotProblem;

		/// <summary>A projectile's particle effect of the mod's: flown alone or with its frames (with None for frames), or a ray's or lightning's at its start or end; a chip of the mod's particle effects, or a note saying to make one when it has none.</summary>
		private void ShotParticles(LookDraft draft, bool atStart, bool atEnd)
		{
			List<string> particles = ParticleFiles.List(session.ModRoot, ParticleFiles.ParticlesFolder).Select(p => p.name).ToList();
			List<string> list = atStart ? draft.StartPieces : atEnd ? draft.EndPieces : draft.Particles;
			string current = list.FirstOrDefault();
			bool alone = !atStart && !atEnd && draft.Shot == ShotKind.Particles;
			Heading(atStart ? StudioText.Get("effects.settings.at_start") : atEnd ? StudioText.Get("effects.settings.at_end") : alone ? StudioText.Get("effects.settings.particles") : StudioText.Get("effects.settings.particles_with"));
			if (particles.Count == 0)
			{
				Note(StudioText.Get("effects.shot.no_particles"));
				return;
			}
			List<(string label, string note, bool current, Action pick)> rows = new List<(string, string, bool, Action)>();
			if (!alone)
			{
				rows.Add((StudioText.Get("effects.shot.particles_none"), null, current == null, () => session.UseShotParticles(null, atStart, atEnd)));
			}
			rows.AddRange(particles.Select(p => (LookFiles.Shown(session.ModRoot, p), (string)null, p == current, (Action)(() => session.UseShotParticles(p, atStart, atEnd)))));
			ChoiceChip(current != null ? LookFiles.Shown(session.ModRoot, current) : StudioText.Get("effects.shot.particles_none"), anchor => Choices(anchor, StudioText.Get("effects.ask.particles"), rows));
			if (list.Count > 1)
			{
				Note(StudioText.Plural("effects.shot.particles_more", list.Count - 1));
			}
			Note(atStart ? StudioText.Get("effects.shot.at_start_about") : atEnd ? StudioText.Get("effects.shot.at_end_about") : alone ? StudioText.Get("effects.shot.alone_about") : StudioText.Get("effects.shot.with_about"));
		}

		/// <summary>A ray's or lightning's particle effects at its start and its end.</summary>
		private void Pieces(LookDraft draft)
		{
			ShotParticles(draft, true, false);
			ShotParticles(draft, false, true);
		}

		/// <summary>A ray's width (as a share of a hero's height, the template ray's when not set), how fast its picture moves along it, and whether its picture repeats along it or stretches once from the caster to the target.</summary>
		private void RaySettings(LookDraft draft)
		{
			LookRay ray = draft.Ray ?? new LookRay();
			Heading(StudioText.Get("effects.settings.ray_width"));
			double width = ray.Width ?? TemplateRayWidth(draft.Template);
			Stepper(StudioText.Get("effects.size.value", ("percent", LookShots.Percent(width))), ray.Width.HasValue ? StudioText.Get("effects.ray.width_meaning") : StudioText.Get("effects.ray.width_template"), step => session.Change(d => d.Ray = WithRay(d.Ray, r => r.Width = StepIn(LookShots.Widths, r.Width ?? width, step))), step => step < 0 ? width > LookShots.Widths[0] + 0.001 : width < LookShots.Widths[LookShots.Widths.Length - 1] - 0.001);
			TypeNumber("ray width", LookShots.Percent(width), EffectsTyped.RayWidth, value => session.Change(d => d.Ray = WithRay(d.Ray, r => r.Width = value / 100.0 * LookDraft.HeroHeight)));
			Heading(StudioText.Get("effects.settings.ray_scroll"));
			Stepper(Math.Abs(ray.Scroll) < 0.001 ? StudioText.Get("effects.ray.still") : StudioText.Get("effects.ray.scroll", ("lengths", Seconds(ray.Scroll))), Math.Abs(ray.Scroll) < 0.001 ? StudioText.Get("effects.ray.still_meaning") : ray.Scroll < 0 ? StudioText.Get("effects.ray.scroll_back") : StudioText.Get("effects.ray.scroll_meaning"), step => session.Change(d => d.Ray = WithRay(d.Ray, r => r.Scroll = StepScroll(r.Scroll, step))), step => step < 0 ? ray.Scroll > LookShots.Scrolls[0] + 0.001 : ray.Scroll < LookShots.Scrolls[LookShots.Scrolls.Length - 1] - 0.001);
			TypeNumber("ray scroll", ray.Scroll, EffectsTyped.RayScroll, value => session.Change(d => d.Ray = WithRay(d.Ray, r => r.Scroll = value)));
			Toggle(StudioText.Get("effects.ray.repeats"), ray.Repeats, on => session.Change(d => d.Ray = WithRay(d.Ray, r => r.Repeats = on)));
			Note(ray.Repeats ? StudioText.Get("effects.ray.repeats_on") : StudioText.Get("effects.ray.repeats_off"));
		}

		/// <summary>A lightning's colour and its glow's (the template's until one is picked), its width and how far it zigzags.</summary>
		private void LightningSettings(LookDraft draft)
		{
			LookLightning bolt = draft.Lightning ?? new LookLightning();
			Heading(StudioText.Get("effects.settings.bolt_colour"));
			ColourSetting("bolt colour", bolt.Color, picked => session.Change(d => d.Lightning = WithBolt(d.Lightning, b => b.Color = picked)));
			Note(bolt.Color == null ? StudioText.Get("effects.bolt.colour_template") : StudioText.Get("effects.bolt.colour_meaning"));
			Heading(StudioText.Get("effects.settings.bolt_glow"));
			ColourSetting("bolt glow", bolt.Glow, picked => session.Change(d => d.Lightning = WithBolt(d.Lightning, b => b.Glow = picked)));
			Note(bolt.Glow == null ? StudioText.Get("effects.bolt.glow_template") : StudioText.Get("effects.bolt.glow_meaning"));
			Heading(StudioText.Get("effects.settings.bolt_width"));
			double width = bolt.Width ?? 0.06;
			Stepper(bolt.Width.HasValue ? StudioText.Get("effects.size.value", ("percent", LookShots.Percent(width))) : StudioText.Get("effects.bolt.template"), StudioText.Get("effects.bolt.width_meaning"), step => session.Change(d => d.Lightning = WithBolt(d.Lightning, b => b.Width = StepIn(LookShots.BoltWidths, b.Width ?? width, step))), step => step < 0 ? width > LookShots.BoltWidths[0] + 0.001 : width < LookShots.BoltWidths[LookShots.BoltWidths.Length - 1] - 0.001);
			TypeNumber("bolt width", bolt.Width.HasValue ? LookShots.Percent(width) : (double?)null, EffectsTyped.BoltWidth, value => session.Change(d => d.Lightning = WithBolt(d.Lightning, b => b.Width = value / 100.0 * LookDraft.HeroHeight)));
			Heading(StudioText.Get("effects.settings.bolt_jitter"));
			double jitter = bolt.Jitter ?? 0.15;
			Stepper(bolt.Jitter.HasValue ? StudioText.Get("effects.bolt.jitter", ("percent", (int)Math.Round(jitter * 100))) : StudioText.Get("effects.bolt.template"), StudioText.Get("effects.bolt.jitter_meaning"), step => session.Change(d => d.Lightning = WithBolt(d.Lightning, b => b.Jitter = StepJitter(b.Jitter ?? jitter, step))), step => step < 0 ? jitter > 0.001 : jitter < 0.999);
			TypeNumber("bolt jitter", bolt.Jitter.HasValue ? Math.Round(jitter * 100) : (double?)null, EffectsTyped.BoltJitter, value => session.Change(d => d.Lightning = WithBolt(d.Lightning, b => b.Jitter = value / 100.0)));
		}

		/// <summary>Whether the art is drawn on each of a several-sprite template's copies of its picture or on its first alone (shown only for such a template).</summary>
		private void CopiesSetting(LookDraft draft)
		{
			LookEntry template = GameLooks.Projectile(draft.Template);
			if (template == null || template.Copies < 2)
			{
				return;
			}
			Toggle(StudioText.Get("effects.copies.toggle", ("count", template.Copies)), draft.DrawCopies, on => session.Change(d => d.DrawCopies = on));
			Note(draft.DrawCopies ? StudioText.Get("effects.copies.on", ("count", template.Copies)) : StudioText.Get("effects.copies.off", ("count", template.Copies)));
		}

		/// <summary>A projectile's or effect's size as a share of a hero's height.</summary>
		private void SizeSetting(LookDraft draft)
		{
			Heading(StudioText.Get("effects.settings.size"));
			Stepper(StudioText.Get("effects.size.value", ("percent", LookDraft.Number(draft.SizePercent))), StudioText.Get("effects.size.meaning"), step => session.Change(d => d.SizePercent = StepSize(d.SizePercent, step)), step => step < 0 ? draft.SizePercent > 10 : draft.SizePercent < 400);
			TypeNumber("size", draft.SizePercent, EffectsTyped.SizePercent, value => session.Change(d => d.SizePercent = value));
			SharpSetting(draft);
		}

		/// <summary>How fast its frames play.</summary>
		private void SpeedSetting(LookDraft draft)
		{
			Heading(StudioText.Get("effects.settings.speed"));
			Stepper(SpeedWords(draft.Fps), StudioText.Plural("effects.speed.meaning", session.FrameCount, ("seconds", Seconds(session.FramesSeconds))), step => session.Change(d => d.Fps = StepFps(d.Fps, step)), step => step < 0 ? draft.Fps > 1 : draft.Fps < 60);
			TypeNumber("speed", draft.Fps, EffectsTyped.Fps, value => session.Change(d => d.Fps = value));
		}

		/// <summary>A speed in words ("14.286 frames a second").</summary>
		public static string SpeedWords(double fps)
		{
			return StudioText.Plural("effects.speed.value", Math.Abs(fps - 1) < 1e-9 ? 1 : 2, ("fps", LookDraft.Number(fps)));
		}

		/// <summary>A size a step bigger or smaller: whole steps of 10% below 100%, 20% from it, between 10% and 400% (a size between steps goes to the next).</summary>
		public static double StepSize(double now, int step)
		{
			double whole = step > 0 ? Math.Floor(now + 1e-6) : Math.Ceiling(now - 1e-6);
			double by = whole + (step > 0 ? 0 : -1) >= 100 ? 20 : 10;
			double stepped = Math.Abs(whole - now) > 1e-6 ? whole : whole + step * by;
			return Math.Max(10, Math.Min(400, stepped));
		}

		/// <summary>A speed a step faster or slower: by 1 below 12 frames a second, 2 to 24, 4 above, between 1 and 60 (a speed between steps goes to the next whole one).</summary>
		public static double StepFps(double now, int step)
		{
			double whole = step > 0 ? Math.Floor(now + 1e-6) : Math.Ceiling(now - 1e-6);
			double from = whole + (step > 0 ? 0 : -1);
			double by = from >= 24 ? 4 : from >= 12 ? 2 : 1;
			double stepped = Math.Abs(whole - now) > 1e-6 ? whole : whole + step * by;
			return Math.Max(1, Math.Min(60, stepped));
		}

		/// <summary>The width of one of the game's rays' lines, in the game's units (0.4 when it can't be read).</summary>
		public static double TemplateRayWidth(string template)
		{
			try
			{
				GameObject prefab = Ironhide.Legends.Model.Content.CoreAssets.Load<GameObject>("scenario", template);
				Ironhide.Legends.View.Game.Projectiles.ProjectileRayMovementComponent ray = prefab != null ? prefab.GetComponent<Ironhide.Legends.View.Game.Projectiles.ProjectileRayMovementComponent>() : null;
				return ray != null && ray.lineRenderer != null ? Math.Round(ray.lineRenderer.widthMultiplier * ray.lineRenderer.widthCurve.Evaluate(0f), 3) : 0.4;
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_EFFECTS no ray width for " + template + ": " + exception.Message);
				return 0.4;
			}
		}

		/// <summary>A ray's scroll a step faster or slower.</summary>
		public static double StepScroll(double now, int step)
		{
			if (step > 0)
			{
				double up = LookShots.Scrolls.Where(v => v > now + 0.001).DefaultIfEmpty(LookShots.Scrolls[LookShots.Scrolls.Length - 1]).First();
				return up;
			}
			return LookShots.Scrolls.Where(v => v < now - 0.001).DefaultIfEmpty(LookShots.Scrolls[0]).Last();
		}

		/// <summary>A lightning's jitter a step more or less.</summary>
		public static double StepJitter(double now, int step)
		{
			if (step > 0)
			{
				return LookShots.Jitters.Where(v => v > now + 0.001).DefaultIfEmpty(LookShots.Jitters[LookShots.Jitters.Length - 1]).First();
			}
			return LookShots.Jitters.Where(v => v < now - 0.001).DefaultIfEmpty(LookShots.Jitters[0]).Last();
		}

		private static LookRay WithRay(LookRay ray, Action<LookRay> change)
		{
			LookRay copy = ray?.Clone() ?? new LookRay();
			change(copy);
			return copy;
		}

		private static LookLightning WithBolt(LookLightning bolt, Action<LookLightning> change)
		{
			LookLightning copy = bolt?.Clone() ?? new LookLightning();
			change(copy);
			return copy;
		}

		/// <summary>Shows why a change of the projectile's kind or template couldn't be made in full (under its kind, until the next change), or takes the last why away.</summary>
		private void Said(string why)
		{
			shotProblem = why;
			if (why != null)
			{
				Debug.LogWarning("STUDIO_EFFECTS " + why);
			}
			FillSettings();
		}
	}
}
