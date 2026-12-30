using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>What a mod's projectile is made of (the game's projectile.json kinds, docs/modding/mod-assets.md, content API 3.22): the modder's frames flown on the template's picture (with particle effects of theirs flying with them, or not), one of their particle effects flown alone, a ray of their picture from the caster to the target, or a lightning bolt of their colours.</summary>
	public enum ShotKind
	{
		Frames,
		Particles,
		Ray,
		Lightning
	}

	/// <summary>A projectile's ray (projectile.json "ray"): its picture stretched from where it starts to its target or repeating along it, its width (null: the template ray's) and how fast the picture moves along it.</summary>
	public sealed class LookRay
	{
		/// <summary>Its width in the game's units (a hero is one tall), or null for the template ray's.</summary>
		public double? Width;

		/// <summary>How many times its picture's length the picture moves along it a second, toward the target (backward below 0).</summary>
		public double Scroll;

		/// <summary>Whether its picture repeats along it instead of stretching once from start to target.</summary>
		public bool Repeats;

		/// <summary>A copy.</summary>
		public LookRay Clone()
		{
			return (LookRay)MemberwiseClone();
		}

		/// <summary>Its settings, for comparing and logs.</summary>
		public override string ToString()
		{
			return "width " + (Width.HasValue ? Width.Value.ToString("0.###", CultureInfo.InvariantCulture) : "template's") + " scroll " + Scroll.ToString("0.##", CultureInfo.InvariantCulture) + (Repeats ? " repeats" : " stretched");
		}
	}

	/// <summary>A projectile's lightning bolt (projectile.json "lightning", the game's LightningBoltPrefabScript settings): its colour and its glow's ("#RRGGBB"), its width and how far it zigzags; each null keeps the template's.</summary>
	public sealed class LookLightning
	{
		/// <summary>The bolt's colour, or null.</summary>
		public string Color;

		/// <summary>Its glow's colour, or null.</summary>
		public string Glow;

		/// <summary>The bolt's width in the game's units, or null.</summary>
		public double? Width;

		/// <summary>How far it zigzags from a straight line, as a share of its length (0 to 1), or null.</summary>
		public double? Jitter;

		/// <summary>A copy.</summary>
		public LookLightning Clone()
		{
			return (LookLightning)MemberwiseClone();
		}

		/// <summary>Its settings, for comparing and logs.</summary>
		public override string ToString()
		{
			return "colour " + (Color ?? "template's") + " glow " + (Glow ?? "template's") + " width " + (Width.HasValue ? Width.Value.ToString("0.###", CultureInfo.InvariantCulture) : "template's") + " jitter " + (Jitter.HasValue ? Jitter.Value.ToString("0.##", CultureInfo.InvariantCulture) : "template's");
		}
	}

	/// <summary>Reading and writing a projectile's kinds in its projectile.json (the game's ModProjectileKinds), and their words.</summary>
	public static class LookShots
	{
		/// <summary>The game's ray a new ray flies like.</summary>
		public const string RayTemplate = "ArcaneMageRayProjectile";

		/// <summary>The game's lightning a new lightning flies like.</summary>
		public const string LightningTemplate = "ChainLightningProjectile";

		/// <summary>The game's projectile a new projectile of particles alone flies like (a straight bolt).</summary>
		public const string ParticlesTemplate = "MagicBoltProjectile";

		/// <summary>The settings of a projectile.json the kinds model.</summary>
		public static readonly IReadOnlyList<string> Modelled = new[] { "particles", "ray", "lightning", "start", "end", "copies" };

		/// <summary>A ray's widths in steps, in the game's units.</summary>
		public static readonly double[] Widths = { 0.05, 0.1, 0.15, 0.2, 0.3, 0.4, 0.5, 0.75, 1, 1.5, 2 };

		/// <summary>A ray's scrolls in steps, in its picture's lengths a second.</summary>
		public static readonly double[] Scrolls = { -5, -2, -1, -0.5, 0, 0.5, 1, 2, 3, 5, 10 };

		/// <summary>A lightning's widths in steps, in the game's units.</summary>
		public static readonly double[] BoltWidths = { 0.02, 0.04, 0.06, 0.08, 0.1, 0.15, 0.2, 0.3 };

		/// <summary>A lightning's jitters in steps.</summary>
		public static readonly double[] Jitters = { 0, 0.05, 0.1, 0.15, 0.2, 0.3, 0.4, 0.5, 0.75, 1 };

		/// <summary>Fills a projectile's kinds from its file's setting of this key; false when it isn't one the kinds model (or can't be read as one: kept as it is).</summary>
		public static bool Read(LookDraft draft, string key, object value)
		{
			switch (key)
			{
				case "particles" when Names(value) is List<string> particles:
					draft.Particles = particles;
					return true;
				case "start" when Names(value) is List<string> start:
					draft.StartPieces = start;
					return true;
				case "end" when Names(value) is List<string> end:
					draft.EndPieces = end;
					return true;
				case "copies" when value is string copies && (copies == "drawn" || copies == "hidden"):
					draft.DrawCopies = copies == "drawn";
					return true;
				case "ray" when value is ArtJsonObject ray && ray.Keys.All(k => k == "width" || k == "scroll" || k == "repeats"):
					draft.Ray = new LookRay
					{
						Width = ray.Get("width") is double rayWidth && rayWidth > 0 ? rayWidth : (double?)null,
						Scroll = ray.Get("scroll") is double scroll ? scroll : 0,
						Repeats = ray.Get("repeats") is bool repeats && repeats
					};
					return true;
				case "lightning" when value is ArtJsonObject bolt && bolt.Keys.All(k => k == "color" || k == "glowColor" || k == "width" || k == "jitter"):
					draft.Lightning = new LookLightning
					{
						Color = bolt.Get("color") as string,
						Glow = bolt.Get("glowColor") as string,
						Width = bolt.Get("width") is double boltWidth && boltWidth > 0 ? boltWidth : (double?)null,
						Jitter = bolt.Get("jitter") is double jitter ? jitter : (double?)null
					};
					return true;
				default:
					return false;
			}
		}

		/// <summary>A name or a list of names, or null when it is neither.</summary>
		private static List<string> Names(object value)
		{
			if (value is string one)
			{
				return new List<string> { one };
			}
			return value is List<object> many && many.All(v => v is string) ? many.Cast<string>().ToList() : null;
		}

		/// <summary>Writes a projectile's kinds into its file's settings: a ray's or lightning's own settings (only what isn't the template's) and its particle effects at its start and end, the particle effects flown with its frames or alone, and the template's copies drawn too.</summary>
		public static void Write(LookDraft draft, ArtJsonObject root)
		{
			ShotKind kind = draft.Shot;
			if (kind == ShotKind.Ray)
			{
				ArtJsonObject ray = new ArtJsonObject();
				LookRay own = draft.Ray ?? new LookRay();
				if (own.Width.HasValue)
				{
					ray.Set("width", Math.Round(own.Width.Value, 3));
				}
				if (Math.Abs(own.Scroll) > 0.0001)
				{
					ray.Set("scroll", Math.Round(own.Scroll, 2));
				}
				if (own.Repeats)
				{
					ray.Set("repeats", true);
				}
				root.Set("ray", ray);
			}
			else if (kind == ShotKind.Lightning)
			{
				ArtJsonObject bolt = new ArtJsonObject();
				LookLightning own = draft.Lightning ?? new LookLightning();
				if (!string.IsNullOrEmpty(own.Color))
				{
					bolt.Set("color", own.Color);
				}
				if (!string.IsNullOrEmpty(own.Glow))
				{
					bolt.Set("glowColor", own.Glow);
				}
				if (own.Width.HasValue)
				{
					bolt.Set("width", Math.Round(own.Width.Value, 3));
				}
				if (own.Jitter.HasValue)
				{
					bolt.Set("jitter", Math.Round(own.Jitter.Value, 3));
				}
				root.Set("lightning", bolt);
			}
			else if (draft.Particles.Count > 0)
			{
				root.Set("particles", Names(draft.Particles));
			}
			if (kind == ShotKind.Ray || kind == ShotKind.Lightning)
			{
				if (draft.StartPieces.Count > 0)
				{
					root.Set("start", Names(draft.StartPieces));
				}
				if (draft.EndPieces.Count > 0)
				{
					root.Set("end", Names(draft.EndPieces));
				}
			}
			if (kind == ShotKind.Frames && draft.DrawCopies)
			{
				root.Set("copies", "drawn");
			}
		}

		/// <summary>A list of names as the file writes it: one name alone, else the list.</summary>
		private static object Names(List<string> names)
		{
			return names.Count == 1 ? (object)names[0] : names.Cast<object>().ToList();
		}

		/// <summary>What a projectile is made of, in words.</summary>
		public static string KindWords(ShotKind kind)
		{
			switch (kind)
			{
				case ShotKind.Particles:
					return StudioText.Get("effects.shot.particles");
				case ShotKind.Ray:
					return StudioText.Get("effects.shot.ray");
				case ShotKind.Lightning:
					return StudioText.Get("effects.shot.lightning");
				default:
					return StudioText.Get("effects.shot.frames");
			}
		}

		/// <summary>What a kind of projectile does, in words.</summary>
		public static string KindAbout(ShotKind kind)
		{
			switch (kind)
			{
				case ShotKind.Particles:
					return StudioText.Get("effects.shot.particles_about");
				case ShotKind.Ray:
					return StudioText.Get("effects.shot.ray_about");
				case ShotKind.Lightning:
					return StudioText.Get("effects.shot.lightning_about");
				default:
					return StudioText.Get("effects.shot.frames_about");
			}
		}

		/// <summary>A width in the game's units as a whole percentage of a hero's height.</summary>
		public static int Percent(double units)
		{
			return (int)Math.Round(units / LookDraft.HeroHeight * 100);
		}
	}
}
