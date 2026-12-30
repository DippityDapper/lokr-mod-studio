using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ironhide.AssetBundles;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Simulation;
using Ironhide.Legends.View.Game.FX;
using Ironhide.Legends.View.Game.Projectiles;
using UnityEngine;

namespace Lokr.Studio.Effects
{
	/// <summary>How a projectile flies, as codes the screens word: in an arc (the game's parabola), straight at its target (timed), swerving onto it (force).</summary>
	public static class LookMotions
	{
		/// <summary>In an arc.</summary>
		public const string Arc = "arc";

		/// <summary>Straight at its target.</summary>
		public const string Straight = "straight";

		/// <summary>Swerving onto its target.</summary>
		public const string Swerve = "swerve";
	}

	/// <summary>How the game draws a mod's art on one of its projectiles flown as a template (as its loader, ModEffects.DrawnWith, draws it): on the picture that flies, as it should (Carries; a game that stands a sprite in for a rig, as the reconstruction's since 2026-12-24, carries it on the troll axes too, spinning, their shadow and trail kept); nowhere, only the template's own particles or ray showing (None); on its shadow, flat on the ground under the flight (Shadow: an older game); on several sprites at once (Many); or beside a picture of the template's own that it draws as it is where the art flies, a rig, a mesh or a ray (OwnPicture).</summary>
	public enum TemplateArt
	{
		Carries,
		None,
		Shadow,
		Many,
		OwnPicture
	}

	/// <summary>One of the looks an ability can use, as a picker lists it: its name, whether it is an effect or a projectile, the mod it comes from (null: the game's), and for one of the game's projectiles how it flies (LookMotions), whether it spins and whether it leaves a trail (read from its prefab when first asked).</summary>
	public sealed class LookEntry
	{
		/// <summary>Its name, as abilities use it.</summary>
		public string Name;

		/// <summary>An effect or a projectile.</summary>
		public LookKind Kind;

		/// <summary>How a mod's is made: frames, a particle file or a variant (the game's own are prefabs: Sprite).</summary>
		public LookForm Form;

		/// <summary>The mod it comes from (its id), or null for the game's own.</summary>
		public string Mod;

		/// <summary>The mod's name as its mod.json gives it, or null for the game's own.</summary>
		public string ModName;

		/// <summary>The mod's folder, or null for the game's own.</summary>
		public string Root;

		/// <summary>For a projectile, how it flies (LookMotions), or null.</summary>
		public string Motion;

		/// <summary>For a projectile, whether it spins as it flies.</summary>
		public bool Spins;

		/// <summary>For a projectile, whether it leaves a trail.</summary>
		public bool Trail;

		/// <summary>For one of the game's projectiles, the scale its prefab draws its turning image's sprite at (a mod's copy of it keeps it), 1 when it has none.</summary>
		public double SpriteScale = 1;

		/// <summary>For one of the game's projectiles, how the game draws a mod's art flown like it (TemplateArt).</summary>
		public TemplateArt Art = TemplateArt.Carries;

		/// <summary>For one of the game's projectiles, whether it is a ray (its line from where it starts to its target): a mod's art flown like it is the ray's picture (F6).</summary>
		public bool IsRay;

		/// <summary>For one of the game's projectiles, whether it is a lightning bolt: a mod's lightning flown like it has its own colours (F6).</summary>
		public bool IsLightning;

		/// <summary>For one of the game's projectiles, how many copies of its picture it draws where it flies (its sprites there; the game draws a mod's art on the first alone unless asked for each).</summary>
		public int Copies = 1;

		/// <summary>Whether a mod's art flown like it shows as it should: on the picture that flies, once, with nothing of the template's own drawn over it; or as a ray's picture, or a lightning of its own colours (the game's projectile kinds, F6).</summary>
		public bool CarriesArt => Art == TemplateArt.Carries || IsRay || IsLightning;
	}

	/// <summary>The game's own sprite effects and projectiles: its effects (the scenario bundle's FXMegaList, as the game preloads them) and its projectiles (every kind its motion table has, the templates mods' projectiles fly like), each projectile's motion, spin and trail read from its prefab once; and the looks of a content's mods: their sprite effects and projectiles (ModAssets' fx.json and projectile.json folders), particle effects (particles/) and variants of effects and projectiles (variants/), the last mod in load order winning.</summary>
	public static class GameLooks
	{
		private static List<string> effects;

		private static List<LookEntry> projectiles;

		private static readonly Dictionary<string, (bool spins, bool trail, double scale, TemplateArt art, bool ray, bool lightning, int copies)> traits = new Dictionary<string, (bool, bool, double, TemplateArt, bool, bool, int)>(StringComparer.OrdinalIgnoreCase);

		/// <summary>The game's sprite effects by name (its scenario bundle loaded when it isn't).</summary>
		public static IReadOnlyList<string> Effects()
		{
			if (effects == null)
			{
				GameBundles.Ensure();
				TextAsset list = AssetBundleManager.FindAsset<TextAsset>("scenario", "FXMegaList", out string _);
				effects = list == null ? new List<string>() : Regex.Split(list.text, "\\r?\\n|\\r").Select(l => l.Trim()).Where(l => l.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
			}
			return effects;
		}

		/// <summary>The game's projectiles, each with how it flies (its motion table entry), by name.</summary>
		public static IReadOnlyList<LookEntry> Projectiles()
		{
			if (projectiles == null)
			{
				projectiles = ProjectileMotionTable.Load().entries.Where(e => !string.IsNullOrEmpty(e.kind)).GroupBy(e => e.kind, StringComparer.OrdinalIgnoreCase).Select(g => new LookEntry { Name = g.First().kind, Kind = LookKind.Projectile, Motion = MotionOf(g.First().motionType) }).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
			}
			return projectiles;
		}

		/// <summary>Whether the game has a projectile of this name (a template a mod's projectile can fly like).</summary>
		public static bool IsGameProjectile(string name)
		{
			return Projectiles().Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>How a motion table entry's type flies (LookMotions), or null for one it doesn't know.</summary>
		public static string MotionOf(string motionType)
		{
			switch (motionType)
			{
				case ProjectileMotionEntry.ParabolaType:
					return LookMotions.Arc;
				case ProjectileMotionEntry.TimedType:
					return LookMotions.Straight;
				case ProjectileMotionEntry.ForceType:
					return LookMotions.Swerve;
				default:
					return null;
			}
		}

		/// <summary>One of the game's projectiles with its spin, its trail, and how a mod's art flown like it is drawn and at what scale (Drawn) read from its prefab (once; the game's bundles loaded when they aren't), or null when the game has none of that name.</summary>
		public static LookEntry Projectile(string name)
		{
			LookEntry entry = Projectiles().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
			if (entry == null)
			{
				return null;
			}
			if (!traits.TryGetValue(entry.Name, out (bool spins, bool trail, double scale, TemplateArt art, bool ray, bool lightning, int copies) read))
			{
				read = (false, false, 1, TemplateArt.Carries, false, false, 1);
				try
				{
					GameBundles.Ensure();
					GameObject prefab = CoreAssets.Load<GameObject>("scenario", entry.Name);
					if (prefab != null)
					{
						read.spins = prefab.GetComponentsInChildren<ProjectileRotatorComponent>(true).Any(r => Mathf.Abs(r.rateOfRotation) > 0.01f);
						read.trail = prefab.GetComponentsInChildren<ParticleSystem>(true).Length > 0 || prefab.GetComponentsInChildren<TrailRenderer>(true).Length > 0;
						(read.art, read.scale) = Drawn(prefab);
						read.ray = prefab.GetComponent<ProjectileRayMovementComponent>() != null;
						read.lightning = prefab.GetComponent<LightningMovementComponent>() != null;
						read.copies = Math.Max(1, CopiesOf(prefab));
					}
				}
				catch (Exception exception) when (!(exception is OutOfMemoryException))
				{
					Debug.LogWarning("STUDIO_LOOKS " + entry.Name + " can't be read: " + exception.Message);
				}
				traits[entry.Name] = read;
			}
			entry.Spins = read.spins;
			entry.Trail = read.trail;
			entry.SpriteScale = read.scale;
			entry.Art = read.art;
			entry.IsRay = read.ray;
			entry.IsLightning = read.lightning;
			entry.Copies = read.copies;
			return entry;
		}

		/// <summary>How many copies of its picture a projectile prefab draws where it flies: its sprites switched on under its flying part (its ProjectileViewComponent.projectileTransform, the whole prefab without one).</summary>
		public static int CopiesOf(GameObject prefab)
		{
			ProjectileViewComponent view = prefab.GetComponent<ProjectileViewComponent>();
			Transform flying = view != null && view.projectileTransform != null ? view.projectileTransform : prefab.transform;
			return flying.GetComponentsInChildren<SpriteRenderer>(true).Count(r => r.enabled && Awake(r.transform, prefab.transform));
		}

		/// <summary>How the game draws a mod's art on a projectile prefab flown as its template (TemplateArt).</summary>
		public static TemplateArt ArtOn(GameObject prefab)
		{
			return Drawn(prefab).art;
		}

		/// <summary>A frame of no one's art, for asking the game's loader where it draws a mod's frames.</summary>
		private static Sprite probe;

		/// <summary>How the game draws a mod's art on a projectile prefab flown as its template, asked of its own loader (ModEffects.DrawnWith, a copy drawing a probe frame under a parent switched off, so nothing of it wakes, then destroyed; what the copy shows: renderers switched on, on parts switched on, its particles and trails aside), and the scale it draws the frames at (the lossy scale of what draws them, 1 when none does): a picture of the template's own (a rig, a mesh, a ray or a sprite) still drawn where the art flies (OwnPicture), else the art on no sprite at all (None), on a sprite outside the part that rises and falls, its shadow (Shadow), on several (Many), or on the one picture that flies (Carries: on its sprite, or on the sprite the game stands in for its rig).</summary>
		public static (TemplateArt art, double scale) Drawn(GameObject prefab)
		{
			if (prefab == null)
			{
				return (TemplateArt.None, 1);
			}
			if (probe == null)
			{
				Texture2D texture = new Texture2D(4, 4) { name = "Studio probe frame", hideFlags = HideFlags.HideAndDontSave };
				probe = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 100f);
				probe.name = "Studio probe frame";
				probe.hideFlags = HideFlags.HideAndDontSave;
			}
			GameObject asleep = new GameObject("Studio template probe") { hideFlags = HideFlags.HideAndDontSave };
			asleep.SetActive(false);
			try
			{
				GameObject copy = ModEffects.DrawnWith(prefab, new[] { probe }, 1f, asleep.transform);
				ProjectileViewComponent view = copy.GetComponent<ProjectileViewComponent>();
				Transform flying = view != null && view.projectileTransform != null ? view.projectileTransform : copy.transform;
				List<Renderer> shown = copy.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && Awake(r.transform, copy.transform) && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)).ToList();
				List<SpriteRenderer> frames = shown.OfType<SpriteRenderer>().Where(r => r.sprite == probe).ToList();
				Vector3 lossy = frames.Count > 0 ? frames[0].transform.lossyScale : Vector3.one;
				double drawn = Math.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y));
				double scale = drawn > 0.0001 ? drawn : 1;
				if (shown.Any(r => r.transform.IsChildOf(flying) && !frames.Contains(r)))
				{
					return (TemplateArt.OwnPicture, scale);
				}
				if (frames.Count == 0)
				{
					return (TemplateArt.None, scale);
				}
				if (frames.Any(r => !r.transform.IsChildOf(flying)))
				{
					return (TemplateArt.Shadow, scale);
				}
				return (frames.Count > 1 ? TemplateArt.Many : TemplateArt.Carries, scale);
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(asleep);
			}
		}

		/// <summary>Whether a part of a copy is switched on along with every part above it up to the copy (what the copy shows once it is).</summary>
		private static bool Awake(Transform part, Transform copy)
		{
			for (Transform at = part; at != null; at = at.parent)
			{
				if (!at.gameObject.activeSelf)
				{
					return false;
				}
				if (at == copy)
				{
					return true;
				}
			}
			return true;
		}

		/// <summary>The game's projectiles a mod's art can fly like and spins as it flies (each read once), by name.</summary>
		public static List<LookEntry> Spinners()
		{
			return Projectiles().Select(p => Projectile(p.Name)).Where(p => p != null && p.Spins && p.CarriesArt).ToList();
		}

		/// <summary>The looks the mods of the content in use bring (every fx.json and projectile.json folder ModAssets indexes; the last mod in load order wins), by name.</summary>
		public static List<LookEntry> ModLooks()
		{
			List<LookEntry> found = new List<LookEntry>();
			foreach ((string asset, string modId, string file) in ModAssets.All())
			{
				if (!asset.StartsWith("scenario/", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				string settings = System.IO.Path.GetFileName(file);
				LookKind? kind = string.Equals(settings, ModAssets.FxFile, StringComparison.OrdinalIgnoreCase) ? LookKind.Effect : string.Equals(settings, ModAssets.ProjectileFile, StringComparison.OrdinalIgnoreCase) ? LookKind.Projectile : (LookKind?)null;
				if (kind == null)
				{
					continue;
				}
				string name = asset.Substring("scenario/".Length);
				found.RemoveAll(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
				ModPack pack = ContentFileSystem.Mods.FirstOrDefault(m => m.Id == modId);
				found.Add(new LookEntry { Name = name, Kind = kind.Value, Mod = modId, ModName = pack?.manifest?.name ?? modId, Root = pack?.root });
			}
			foreach (ModPack mod in ContentFileSystem.Mods.Where(m => m.Loaded && !string.IsNullOrEmpty(m.root)))
			{
				foreach ((string name, string _) in ParticleFiles.List(mod.root, ParticleFiles.ParticlesFolder))
				{
					if (!found.Any(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)))
					{
						found.Add(new LookEntry { Name = name, Kind = LookKind.Effect, Form = LookForm.Particles, Mod = mod.Id, ModName = mod.manifest?.name ?? mod.Id, Root = mod.root });
					}
				}
				foreach ((string name, string _) in ParticleFiles.List(mod.root, ParticleFiles.VariantsFolder))
				{
					VariantDraft variant = ParticleFiles.LoadVariant(mod.root, name);
					LookKind? kind = VariantKind(variant);
					if (kind.HasValue && !found.Any(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)))
					{
						found.Add(new LookEntry { Name = name, Kind = kind.Value, Form = LookForm.Variant, Mod = mod.Id, ModName = mod.manifest?.name ?? mod.Id, Root = mod.root });
					}
				}
			}
			return found.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
		}

		private static readonly Dictionary<string, (string name, LookKind kind)> bundled = new Dictionary<string, (string, LookKind)>(StringComparer.OrdinalIgnoreCase);

		/// <summary>The looks in the mods' asset bundles for the platform Mod Studio runs on (ModBundles: the prefabs of their scenario bundles, the last mod in load order winning), by name as the prefab has it: one with a projectile view a projectile, any other an effect (each read once per bundle file); the game plays them by name as its own (ModEffectNames, AssetBundleManager). The game's own bundles are opened first (GameBundles.Ensure): a mod's asset is read beside the game's of its name.</summary>
		public static List<LookEntry> BundleLooks()
		{
			try
			{
				GameBundles.Ensure();
			}
			catch (InvalidOperationException exception)
			{
				Debug.LogWarning("STUDIO_LOOKS the game's bundles aren't there to read a mod's bundles beside: " + exception.Message);
			}
			List<LookEntry> found = BundleLooksOnce(out bool stale);
			if (stale)
			{
				ModBundles.Reset();
				found = BundleLooksOnce(out bool _);
			}
			return found;
		}

		/// <summary>The bundles' looks as BundleLooks gives them; stale when a bundle the mods' index holds was unloaded meanwhile (its assets can't be read: the index is made again and read once more).</summary>
		private static List<LookEntry> BundleLooksOnce(out bool stale)
		{
			stale = false;
			List<LookEntry> found = new List<LookEntry>();
			foreach ((string asset, string modId, string file) in ModBundles.All())
			{
				if (!asset.StartsWith("scenario/", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				string key = modId + "/" + file + "/" + asset;
				if (!bundled.TryGetValue(key, out (string name, LookKind kind) read))
				{
					string lower = asset.Substring("scenario/".Length);
					GameObject prefab = null;
					try
					{
						prefab = ModBundles.Load<GameObject>("scenario", lower);
					}
					catch (Exception exception) when (!(exception is OutOfMemoryException))
					{
						Debug.LogWarning("STUDIO_LOOKS a mod's bundle asset couldn't be read: " + asset + ": " + exception.Message);
						stale = true;
					}
					if (prefab == null)
					{
						continue;
					}
					read = (prefab.name, prefab.GetComponentInChildren<Ironhide.Legends.View.Game.Projectiles.ProjectileViewComponent>(true) != null ? LookKind.Projectile : LookKind.Effect);
					bundled[key] = read;
				}
				found.RemoveAll(l => string.Equals(l.Name, read.name, StringComparison.OrdinalIgnoreCase));
				ModPack pack = ContentFileSystem.Mods.FirstOrDefault(m => m.Id == modId);
				found.Add(new LookEntry { Name = read.name, Kind = read.kind, Form = LookForm.Bundle, Mod = modId, ModName = pack?.manifest?.name ?? modId, Root = pack?.root });
			}
			return found.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>Why mods' bundles of the content in use can't be loaded in Mod Studio, one line each (the mod's name and why): bundles built only for other platforms than the one Mod Studio runs on, or a bundle the game couldn't open (its report's problem).</summary>
		public static List<string> BundleNotes()
		{
			List<string> notes = new List<string>();
			string platform = ModBundles.Platform;
			foreach (ModPack mod in ContentFileSystem.Mods.Where(m => m.Loaded && !string.IsNullOrEmpty(m.root)))
			{
				List<string> platforms = ModFolders.In(mod.root, ModBundles.Folder).SelectMany(f => System.IO.Directory.GetDirectories(f).Select(System.IO.Path.GetFileName)).Distinct(StringComparer.Ordinal).ToList();
				string name = mod.manifest?.name ?? mod.Id;
				if (platforms.Count > 0 && !platforms.Contains(platform))
				{
					notes.Add(StudioText.Get("effects.picker.bundle_platform", ("mod", name), ("platforms", StudioText.List(platforms)), ("platform", platform)));
					continue;
				}
				foreach (string problem in ContentFileSystem.Report.errors.Concat(ContentFileSystem.Report.warnings).Where(p => p.StartsWith(mod.Id + ":", StringComparison.Ordinal) && (p.IndexOf(ModBundles.Folder + "/", StringComparison.OrdinalIgnoreCase) >= 0 || p.IndexOf("asset bundle", StringComparison.OrdinalIgnoreCase) >= 0)).Distinct())
				{
					notes.Add(StudioText.Get("effects.picker.bundle_problem", ("mod", name), ("problem", problem.Substring(mod.Id.Length + 1).Trim())));
				}
			}
			return notes;
		}

		/// <summary>Has the game build a content's mods' looks again when next asked for (after their files changed): the mods' assets forgotten in that content (ModAssets.Reset), so the game's ModEffects, which keeps what it built until the mods' assets change, builds them from the files as they are now.</summary>
		public static void Forget(StudioContent content)
		{
			if (content == null)
			{
				return;
			}
			using (content.Use())
			{
				ModAssets.Reset();
			}
		}

		/// <summary>Whether a variant is of an effect or a projectile (its kind, else its base: one of the game's projectiles is a projectile), or null for a unit's.</summary>
		public static LookKind? VariantKind(VariantDraft variant)
		{
			if (variant == null || variant.Kind == "unit")
			{
				return null;
			}
			if (variant.Kind == "projectile" || variant.Kind == null && IsGameProjectile(variant.Base))
			{
				return LookKind.Projectile;
			}
			return LookKind.Effect;
		}

		/// <summary>Whether the game Mod Studio runs on plays mods' particle files (its ModParticleEffects), so the stage can show them; files are written either way, in the format the game reads.</summary>
		public static bool GameReadsParticles => Type.GetType("Ironhide.Legends.View.Game.FX.ModParticleEffects, Ironhide.Legends.FightView") != null;

		/// <summary>Whether the game Mod Studio runs on reads mods' variants (its ModVariants), so the stage can show them.</summary>
		public static bool GameReadsVariants => Type.GetType("Ironhide.Legends.Model.Content.ModVariants, Ironhide.Legends.Rules") != null;

		/// <summary>Whether the game Mod Studio runs on reads our bundle's particle pictures by name in a particle file (its ParticleFormat.BundlePictures, content API 3.22), so a layer can be given one.</summary>
		public static bool GameReadsBundlePictures => Type.GetType("Ironhide.Legends.View.Game.FX.ParticleFormat, Ironhide.Legends.FightView")?.GetField("BundlePictures") != null;
	}
}
