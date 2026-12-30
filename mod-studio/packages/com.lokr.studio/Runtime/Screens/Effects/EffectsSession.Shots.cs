using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Effects;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>A projectile's kinds on the effects screen (F6, the game's projectile.json kinds): made of its frames, of one of the mod's particle effects alone, a ray of its art or a lightning of its own colours; its template picked from the game's projectiles making it a ray or a lightning when it is one.</summary>
	public sealed partial class EffectsSession
	{
		/// <summary>Makes the projectile one of a kind, written at once: its frames (a ray's or lightning's settings dropped, its art read again when its frames were taken away), one of the mod's particle effects alone (particles; its frames taken away, its art noted still, the template's own particles left out), a ray (its picture its frames, flown like the game's Arcane Mage ray unless its template is a ray) or a lightning (flown like the game's chain lightning unless its template is one); nothing changed, Refused saying why, when it can't be written; why it can't (in words), or null.</summary>
		public string UseShot(ShotKind kind, string particles = null)
		{
			if (Draft == null || Draft.Kind != LookKind.Projectile)
			{
				return null;
			}
			LookEntry template = GameLooks.Projectile(Draft.Template);
			bool rayTemplate = template != null && template.IsRay;
			bool lightningTemplate = template != null && template.IsLightning;
			if (kind == ShotKind.Particles)
			{
				string picked = particles ?? Draft.Particles.FirstOrDefault() ?? ParticleFiles.List(ModRoot, ParticleFiles.ParticlesFolder).Select(p => p.name).FirstOrDefault();
				if (string.IsNullOrEmpty(picked))
				{
					return StudioText.Get("effects.shot.no_particles");
				}
				List<string> frames = LookFiles.FramesOf(ModRoot, Draft.Name);
				LookDraft copy = Draft.Clone();
				copy.Ray = null;
				copy.Lightning = null;
				copy.Particles = new List<string> { picked };
				copy.ParticlesAlone = true;
				copy.Trail = ModAssets.NoTrail;
				if (rayTemplate || lightningTemplate)
				{
					copy.Template = LookShots.ParticlesTemplate;
				}
				copy.DrawScale = ScaleOf(copy);
				if (!Wrote(() =>
				{
					ModChange.Check(frames.Concat(new[] { FilePath }), null, ModRoot);
					foreach (string frame in frames)
					{
						File.Delete(frame);
					}
					return LookFiles.Save(ModRoot, copy).path;
				}, out string path))
				{
					return Refusal();
				}
				watcher = null;
				art = null;
				Draft = copy;
				Touch(frames.Concat(new[] { path }));
				return null;
			}
			Change(d =>
			{
				d.ParticlesAlone = false;
				if (kind == ShotKind.Ray)
				{
					d.Ray = d.Ray ?? new LookRay();
					d.Lightning = null;
					d.Particles.Clear();
					if (!rayTemplate)
					{
						d.Template = LookShots.RayTemplate;
					}
				}
				else if (kind == ShotKind.Lightning)
				{
					d.Lightning = d.Lightning ?? new LookLightning();
					d.Ray = null;
					d.Particles.Clear();
					if (!lightningTemplate)
					{
						d.Template = LookShots.LightningTemplate;
					}
				}
				else
				{
					d.Ray = null;
					d.Lightning = null;
					if (rayTemplate || lightningTemplate)
					{
						d.Template = LookDraft.DefaultTemplate;
					}
				}
			});
			return LastRefused != null ? Refusal() : kind == ShotKind.Lightning ? null : FramesBack();
		}

		/// <summary>Has the projectile fly like one of the game's projectiles, written at once: a ray makes it a ray of its art, a lightning a lightning, any other its frames again when it was a ray or lightning (its art read again when it has no frames).</summary>
		public string FlyLike(string template)
		{
			if (Draft == null || string.IsNullOrEmpty(template))
			{
				return null;
			}
			LookEntry picked = GameLooks.Projectile(template);
			Change(d =>
			{
				d.Template = template;
				if (picked != null && picked.IsRay)
				{
					d.Ray = d.Ray ?? new LookRay();
					d.Lightning = null;
					d.Particles.Clear();
					d.ParticlesAlone = false;
				}
				else if (picked != null && picked.IsLightning)
				{
					d.Lightning = d.Lightning ?? new LookLightning();
					d.Ray = null;
					d.Particles.Clear();
					d.ParticlesAlone = false;
				}
				else
				{
					d.Ray = null;
					d.Lightning = null;
				}
			});
			return LastRefused != null ? Refusal() : Draft.Shot == ShotKind.Frames || Draft.Shot == ShotKind.Ray ? FramesBack() : null;
		}

		/// <summary>Sets the particle effect a projectile flies (with its frames, or alone; null: none with its frames) or a ray's or lightning's at its start or end (atStart, atEnd), written at once.</summary>
		public void UseShotParticles(string particles, bool atStart = false, bool atEnd = false)
		{
			Change(d =>
			{
				List<string> list = atStart ? d.StartPieces : atEnd ? d.EndPieces : d.Particles;
				if (string.IsNullOrEmpty(particles))
				{
					list.Clear();
				}
				else if (list.Count == 0)
				{
					list.Add(particles);
				}
				else
				{
					list[0] = particles;
				}
			});
		}

		/// <summary>Reads its frames again from the art noted for it when it has none (after it was particles alone), so a projectile made of its frames or a ray has them; why it can't (in words), or null.</summary>
		private string FramesBack()
		{
			if (LookFiles.FramesOf(ModRoot, Draft.Name).Count > 0)
			{
				return null;
			}
			LookSource noted = LookFiles.ReadSource(ModRoot, Draft.Name);
			if (noted == null || !File.Exists(noted.Path) && !Directory.Exists(noted.Path))
			{
				return StudioText.Get("effects.shot.needs_art");
			}
			return UseArt(noted.Path, noted.Animation);
		}

		/// <summary>A projectile whose template is one of the game's rays and that says nothing of a ray (a file written by hand) is one as the game flies it: its frames the ray's picture.</summary>
		private static void RayIfItsTemplateIs(LookDraft draft)
		{
			if (draft.Kind != LookKind.Projectile || draft.Ray != null || draft.Lightning != null)
			{
				return;
			}
			try
			{
				if (GameLooks.Projectile(draft.Template)?.IsRay == true)
				{
					draft.Ray = new LookRay();
				}
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_EFFECTS " + draft.Template + " can't be read: " + exception.Message);
			}
		}

		/// <summary>Why the last change couldn't be written, in words, or null.</summary>
		private string Refusal()
		{
			return LastRefused == null ? null : ModChange.Said(LastRefused, ModRoot);
		}
	}
}
