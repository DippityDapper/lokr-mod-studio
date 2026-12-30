using System;
using System.Collections;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Effects;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The effects screen's pictures (-capture DIR -capture-effects ART, ART the folder of the tests' Kenney art, Tests/Editor/Art~/Effects): in a mod of its own with that art in its source folder, the screen with nothing yet, New projectile from art with the bottle's frames read, the bottle flying from Gerald at an orc (held mid-flight for the picture), in slow motion, the game's projectiles to fly like with one that spins and carries the art picked (the list searched for "spin", then "axe": the troll axes offered, spinning and leaving a trail, then "ray": the rays greyed, saying why, and the list staying under its chip after a pick), the bottle flown like the troll axe in slow motion (held three times on its arc, spinning), the pop as a hit effect on the orc and with a glow, a particle effect playing on Gerald (then big glowing particles warned of, fewer, drawn as they are) and a variant of a game effect on the orc, a variant of the mod's own bottle made from its page and flying, then the ability sentence of a bottle toss (its animation a throw or cast) throwing the bottle with the pop on the hit, played (held mid-flight), its look picker open, and saved with the look in its file; last, the bottle deleted (the question naming the bottle toss and the variant, then its folder gone and the bottle toss throwing the simple arrow). Each a STUDIO_CAPTURE picture, a step that doesn't happen a STUDIO_CAPTURE_FAILED; pixels round a projectile in flight counted to prove it is drawn.</summary>
	public static class EffectsCapture
	{
		/// <summary>The command-line option that pictures the effects screen (and only that), naming the folder of its art.</summary>
		public const string Option = "-capture-effects";

		/// <summary>How long a step may take, in seconds.</summary>
		public const float StepSeconds = 60f;

		/// <summary>Pictures the steps in a mod made in the capture's mods folder; failures counts the pictures and steps that failed.</summary>
		public static IEnumerator Run(StudioApp app, string folder, string modsFolder, string art, Action<int> failures)
		{
			StudioMod mod = StudioMods.Create(modsFolder, "bottle-brigade", "Bottle brigade");
			string sourceArt = Path.Combine(mod.Root, "source", "art");
			Copy(Path.Combine(art, "Bottle"), Path.Combine(sourceArt, "Bottle"));
			Copy(Path.Combine(art, "Pop"), Path.Combine(sourceArt, "Pop"));
			EffectsScreen screen = EffectsScreen.Open(app, mod.Root, null);
			bool ok = false;
			yield return Until(() => screen.Content != null && app.Page == screen, r => ok = r);
			if (!Step(ok, "the effects screen read the content", failures))
			{
				yield break;
			}
			yield return StudioCapture.Shot(folder, "e1-effects-empty", r => failures(r ? 0 : 1));
			NewLookDialog dialog = new NewLookDialog(mod.Root, LookKind.Projectile, screen.Content, made => screen.UseSession(made));
			app.ShowDialog(dialog);
			dialog.Read(app, Path.Combine(sourceArt, "Bottle"));
			Step(dialog.Found.Count > 0, "the bottle's frames were read (" + dialog.Found.Count + " animations)", failures);
			yield return StudioCapture.Shot(folder, "e2-new-projectile", r => failures(r ? 0 : 1));
			EffectsSession bottle = dialog.Make(app);
			if (!Step(bottle != null && screen.Session == bottle, "the bottle projectile was made: " + (bottle != null ? string.Join(" | ", bottle.Written.Select(Path.GetFileName)) : "no session"), failures))
			{
				yield break;
			}
			yield return Flying(screen, r => ok = r);
			Step(ok, "the bottle flies from Gerald at the orc", failures);
			yield return Held(folder, "e3-projectile-flying", failures);
			screen.SlowMotion = true;
			yield return Flying(screen, r => ok = r);
			Step(ok && Drawn(screen) > 30, "in slow motion the bottle shows mid-flight (" + Drawn(screen) + " pixels drawn round it)", failures);
			yield return Held(folder, "e3b-projectile-slow", failures);
			LookEntry spinner = GameLooks.Spinners().FirstOrDefault(p => p.Motion == LookMotions.Arc) ?? GameLooks.Spinners().FirstOrDefault() ?? GameLooks.Projectiles().First();
			bottle.Change(d => d.Template = spinner.Name);
			RectTransform template = Chip(app, LookNames.Words(spinner.Name));
			if (template != null)
			{
				template.GetComponent<ThemedButton>()?.onClick.Invoke();
			}
			yield return Flying(screen, r => ok = r);
			Step(ok && screen.OpenPopover != null && spinner.CarriesArt && Drawn(screen) > 10, "the game's projectiles opened to fly like, " + spinner.Name + " picked (spins: " + spinner.Spins + ", carries the art: " + spinner.CarriesArt + ", " + Drawn(screen) + " pixels drawn round it)", failures);
			yield return Held(folder, "e4-flies-like", failures);
			Search(screen, StudioText.Get("effects.picker.spins"));
			yield return null;
			yield return null;
			Step(screen.OpenPopover != null && Texts(screen.OpenPopover.Panel).Count(t => t.Contains(StudioText.Get("effects.picker.spins"))) >= GameLooks.Spinners().Count, "searching \"" + StudioText.Get("effects.picker.spins") + "\" lists the projectiles that spin", failures);
			yield return StudioCapture.Shot(folder, "e4b-flies-like-spin", r => failures(r ? 0 : 1));
			Search(screen, "axe");
			yield return null;
			yield return null;
			string spinsAndTrail = StudioText.Get("effects.picker.spins") + ", " + StudioText.Get("effects.picker.trail");
			Step(screen.OpenPopover != null && Texts(screen.OpenPopover.Panel).Any(t => t.Contains(spinsAndTrail)) && !Texts(screen.OpenPopover.Panel).Any(t => t.Contains(StudioText.Get("effects.template.own_picture"))), "searching \"axe\" offers the troll axes: they spin and leave a trail, carrying the art", failures);
			yield return StudioCapture.Shot(folder, "e4c-flies-like-axe", r => failures(r ? 0 : 1));
			Search(screen, "ray");
			yield return null;
			yield return null;
			Step(screen.OpenPopover != null && Texts(screen.OpenPopover.Panel).Any(t => t.Contains(StudioText.Get("effects.template.own_picture"))), "searching \"ray\" lists the rays greyed, saying they draw a picture of their own where the art flies", failures);
			yield return StudioCapture.Shot(folder, "e4f-flies-like-ray", r => failures(r ? 0 : 1));
			LookEntry other = GameLooks.Projectiles().Select(p => GameLooks.Projectile(p.Name)).FirstOrDefault(p => p.CarriesArt && p.Name != spinner.Name && !p.Spins);
			if (other != null)
			{
				bottle.Change(d => d.Template = other.Name);
				for (int i = 0; i < 4; i++)
				{
					yield return null;
				}
				string chip = screen.OpenPopover?.Anchor != null ? screen.OpenPopover.Anchor.GetComponent<ThemedButton>()?.label?.text : null;
				Step(screen.OpenPopover != null && chip == LookNames.Words(other.Name), "after a pick the list stays open against the new chip (" + chip + "), not the screen's middle", failures);
				yield return StudioCapture.Shot(folder, "e4d-flies-like-after-pick", r => failures(r ? 0 : 1));
			}
			screen.OpenPopover?.Close();
			yield return Axe(screen, bottle, folder, failures);
			bottle.Change(d => d.Template = LookDraft.DefaultTemplate);
			EffectsSession pop = EffectsSession.Make(mod.Root, LookKind.Effect, "Pop", Path.Combine(sourceArt, "Pop"), null, screen.Content, out string why);
			if (!Step(pop != null, "the pop effect was made" + (why != null ? ": " + why : ""), failures))
			{
				yield break;
			}
			screen.UseSession(pop);
			screen.AsCast = false;
			yield return Showing(screen, r => ok = r);
			Step(ok, "the pop shows on the orc as it is hit", failures);
			yield return Held(folder, "e5-effect-on-hit", failures);
			pop.Change(d => d.Shader = new LookShader { Preset = "glow", Values = { ["color"] = "#FFD23F", ["width"] = "8" } });
			yield return Showing(screen, r => ok = r);
			Step(ok, "the pop shows with a gold glow", failures);
			yield return Held(folder, "e6-effect-glow", failures);
			NewParticlesDialog particles = new NewParticlesDialog(mod.Root, screen.Content, made => screen.UseSession(made));
			app.ShowDialog(particles);
			yield return StudioCapture.Shot(folder, "e7-new-particles", r => failures(r ? 0 : 1));
			EffectsSession sparkles = particles.Make(app);
			Step(sparkles != null && File.Exists(ParticleFiles.PathOf(mod.Root, ParticleFiles.ParticlesFolder, sparkles.Name)), "a particle effect was written: " + sparkles?.Name, failures);
			screen.AsCast = true;
			yield return Showing(screen, r => ok = r, 0.6f);
			Step(ok, "the sparkles show on Gerald as he casts", failures);
			yield return Held(folder, "e8-particles", failures);
			sparkles.ChangeParticles(d =>
			{
				d.Color = "#5CD65C";
				d.Burst = 10;
				d.Rate = 0;
				d.Size = new ParticleRange(2, 2);
				d.Speed = new ParticleRange(0.375, 0.75);
				d.Lifetime = new ParticleRange(0.7, 0.7);
				d.Duration = 0.7;
				d.Blend = "additive";
			});
			yield return Showing(screen, r => ok = r, 0.1f);
			Step(ok && sparkles.Particles.Crowd().Hides && Texts(app.transform).Contains(StudioText.Get("effects.particles.fix_smaller")), "ten big glowing particles warn that they hide Gerald, with fixes", failures);
			yield return Held(folder, "e8b-particles-crowd", failures);
			int fewer = sparkles.Particles.Crowd().Fewer;
			sparkles.ChangeParticles(d => d.Burst = Math.Max(1, fewer));
			yield return Showing(screen, r => ok = r, 0.1f);
			Step(ok && !sparkles.Particles.Crowd().Hides, "with " + fewer + " the warning goes and Gerald shows through the glow", failures);
			yield return Held(folder, "e8c-particles-fewer", failures);
			sparkles.ChangeParticles(d =>
			{
				d.Burst = 10;
				d.Blend = "alpha";
			});
			yield return Showing(screen, r => ok = r, 0.1f);
			Step(ok, "the same particles drawn as they are (alpha): " + (sparkles.Particles.Crowd().Hides ? "warned" : "no warning"), failures);
			yield return Held(folder, "e8d-particles-alpha", failures);
			string burst = GameLooks.Effects().FirstOrDefault(e => e.IndexOf("Explosion", StringComparison.OrdinalIgnoreCase) >= 0) ?? GameLooks.Effects().First();
			NewVariantDialog variant = new NewVariantDialog(mod.Root, LookKind.Effect, screen.Content, made => screen.UseSession(made));
			app.ShowDialog(variant);
			yield return StudioCapture.Shot(folder, "e9-new-variant", r => failures(r ? 0 : 1));
			EffectsSession green = variant.Make(app, burst);
			Step(green != null && File.Exists(ParticleFiles.PathOf(mod.Root, ParticleFiles.VariantsFolder, green.Name)), "a variant of " + burst + " was written: " + green?.Name, failures);
			screen.AsCast = false;
			yield return Showing(screen, r => ok = r);
			Step(ok, "the green burst shows on the orc as it is hit", failures);
			yield return Held(folder, "e10-variant", failures);
			screen.UseSession(bottle);
			yield return null;
			Step(Texts(app.transform).Contains(StudioText.Get("effects.variant.offer_button", ("name", bottle.Shown))), "the bottle's page offers Make a variant", failures);
			NewVariantDialog own = new NewVariantDialog(mod.Root, LookKind.Projectile, screen.Content, made => screen.UseSession(made), bottle.Name);
			app.ShowDialog(own);
			yield return StudioCapture.Shot(folder, "e10b-new-variant-of-own", r => failures(r ? 0 : 1));
			EffectsSession blue = own.Make(app, own.Chosen);
			blue?.ChangeVariant(d => d.Hue = -130);
			yield return Flying(screen, r => ok = r);
			Step(blue != null && screen.Session == blue && blue.Kind == LookKind.Projectile && ok && Drawn(screen) > 30, "a variant of the mod's own bottle flies, blue (" + Drawn(screen) + " pixels drawn round it)", failures);
			yield return Held(folder, "e10c-variant-own-flying", failures);
			screen.SlowMotion = false;
			yield return Sentence(app, folder, mod, bottle.Name, pop.Name, failures);
			yield return Deleted(app, folder, mod, bottle.Name, failures);
		}

		/// <summary>Deleting the bottle on the effects screen: the question names the bottle toss that throws it and the blue variant made from it; confirmed, its files are gone, the bottle toss throws the game's simple arrow and the next look opens.</summary>
		private static IEnumerator Deleted(StudioApp app, string folder, StudioMod mod, string projectile, Action<int> failures)
		{
			EffectsScreen screen = EffectsScreen.Open(app, mod.Root, projectile);
			bool ok = false;
			yield return Until(() => screen.Content != null && screen.Session != null && app.Page == screen, r => ok = r);
			if (!Step(ok, "the effects screen opened the bottle again", failures))
			{
				yield break;
			}
			screen.AskDelete();
			ConfirmDialog question = app.Dialog as ConfirmDialog;
			Step(question != null && question.Lines.Count == 2 && question.Lines[0].Contains("Bottle toss"), "Delete asks first, naming the bottle toss and the variant: " + (question != null ? string.Join(" | ", question.Lines) : "no question"), failures);
			yield return StudioCapture.Shot(folder, "e13-delete-question", r => failures(r ? 0 : 1));
			question?.Confirm(app);
			yield return null;
			string toss = AbilityFiles.List(mod.Root).Select(f => f.file).FirstOrDefault();
			string json = toss != null && File.Exists(toss) ? File.ReadAllText(toss) : "";
			Step(!Directory.Exists(LookFiles.FolderOf(mod.Root, projectile)) && json.Contains("\"Model\": \"" + LookDraft.DefaultTemplate + "\"") && screen.Session != null && screen.Session.Name != projectile, "deleted: its folder gone, the bottle toss throws the simple arrow, " + screen.Session?.Name + " open", failures);
			yield return StudioCapture.Shot(folder, "e14-deleted", r => failures(r ? 0 : 1));
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
		}

		/// <summary>How many pixels of the stage's picture round the projectile in flight differ from the board's empty tiles (0 without one).</summary>
		private static int Drawn(EffectsScreen screen)
		{
			StageShot shot = screen.Stage?.Shot;
			StudioStage stage = screen.Stage?.Stage;
			if (shot == null || stage == null || stage.Texture == null || shot.Arrived)
			{
				return 0;
			}
			Bounds bounds = new Bounds(shot.transform.position, Vector3.zero);
			foreach (SpriteRenderer sprite in shot.GetComponentsInChildren<SpriteRenderer>())
			{
				if (sprite.enabled)
				{
					bounds.Encapsulate(sprite.bounds);
				}
			}
			Vector2 low = stage.ViewportOf(bounds.min);
			Vector2 high = stage.ViewportOf(bounds.max);
			RenderTexture texture = stage.Texture;
			int x0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(low.x, high.x) * texture.width), 0, texture.width - 1);
			int y0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(low.y, high.y) * texture.height), 0, texture.height - 1);
			int x1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(low.x, high.x) * texture.width), x0 + 1, texture.width);
			int y1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(low.y, high.y) * texture.height), y0 + 1, texture.height);
			RenderTexture before = RenderTexture.active;
			RenderTexture.active = texture;
			Texture2D read = new Texture2D(x1 - x0, y1 - y0, TextureFormat.RGBA32, false);
			read.ReadPixels(new Rect(x0, y0, x1 - x0, y1 - y0), 0, 0);
			RenderTexture.active = before;
			Color32[] pixels = read.GetPixels32();
			UnityEngine.Object.Destroy(read);
			Color32 back = StudioStage.Background;
			return pixels.Count(p => Mathf.Abs(p.r - back.r) + Mathf.Abs(p.g - back.g) + Mathf.Abs(p.b - back.b) > 90 && !(p.r < 80 && p.g < 90 && p.b < 100));
		}

		/// <summary>Types words into the open popover's search box.</summary>
		private static void Search(EffectsScreen screen, string words)
		{
			TMPro.TMP_InputField field = screen.OpenPopover?.Panel.GetComponentInChildren<TMPro.TMP_InputField>();
			if (field != null)
			{
				field.text = words;
			}
		}

		/// <summary>The texts showing under a part of the screen.</summary>
		private static System.Collections.Generic.List<string> Texts(Transform under)
		{
			return under == null ? new System.Collections.Generic.List<string>() : under.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Select(t => t.text).ToList();
		}

		/// <summary>The ability sentence's look: a bottle toss (a shot) throwing the bottle with the pop on each unit hit, played on the stage (held mid-flight), its look picker open, saved with its look.</summary>
		private static IEnumerator Sentence(StudioApp app, string folder, StudioMod mod, string projectile, string effect, Action<int> failures)
		{
			string saved = null;
			AbilitySentenceScreen screen = AbilitySentenceScreen.Open(app, mod.Root, null, AbilityCaster.Gerald, id => saved = id ?? "");
			bool ok = false;
			yield return Until(() => screen.Editor != null && screen.Live != null && app.Dialog is AbilityKindDialog, r => ok = r);
			if (!Step(ok, "the ability screen read the content", failures))
			{
				yield break;
			}
			app.CloseDialog();
			screen.UseEditor(AbilityEditor.New(mod.Root, AbilityKind.Shoot, StudioText.Get("ability_screen.new.name"), screen.Editor.Caster, null, screen.Live.Content));
			Step(screen.Editor.Draft.Animation != AbilityAnimations.Attack || screen.Editor.Caster.Animations == null || !screen.Editor.Caster.Animations.Any(a => AbilityAnimations.Casts.Contains(a)), "a new shot plays " + screen.Editor.Draft.Animation + ", not Gerald's melee swing", failures);
			screen.Editor.SetName("Bottle toss");
			screen.Replay = false;
			screen.Editor.SetLook(ExtraField.Projectile, projectile);
			screen.Editor.SetLook(ExtraField.HitEffect, effect);
			screen.AimAt(AbilityBoard.EnemyHexes[1]);
			yield return null;
			screen.Play();
			yield return Until(() => screen.Live.Playing != null && screen.Live.Playing.Shots.Count > 0 && screen.Live.Playing.Shots[0] != null && screen.Live.Playing.Shots[0].Progress >= 0.45f, r => ok = r);
			Step(ok, "the bottle toss throws the bottle on the stage (" + string.Join(" | ", (screen.Live.Playing?.Record.looks ?? new System.Collections.Generic.List<LookRecord>()).Select(l => l.ToString())) + ")", failures);
			yield return Held(folder, "e11-sentence-look", failures);
			yield return Settled(screen);
			LinePart chip = screen.Editor.Look().FirstOrDefault(p => p.Extra != null && p.Extra.Field == ExtraField.Projectile);
			if (chip != null)
			{
				screen.OpenSlot(chip, Chip(app, chip.Text));
			}
			Step(screen.OpenPopover != null, "the projectile's picker opened under its chip", failures);
			yield return StudioCapture.Shot(folder, "e12-look-picker", r => failures(r ? 0 : 1));
			screen.OpenPopover?.Close();
			screen.Save();
			screen.Back();
			string file = saved == null ? null : AbilityFiles.FileOf(mod.Root, saved);
			string json = file != null && File.Exists(file) ? File.ReadAllText(file) : "";
			Step(json.Contains("\"Model\": \"" + projectile + "\"") && json.Contains("\"EffectName\": \"" + effect + "\""), "the bottle toss was saved throwing " + projectile + " with " + effect + " on the hit (" + file + ")", failures);
			app.Show(new ModPage(StudioMods.Read(mod.Root)));
		}

		/// <summary>Waits until the effects screen's stage throws a projectile that is about halfway.</summary>
		private static IEnumerator Flying(EffectsScreen screen, Action<bool> result)
		{
			screen.Replay();
			yield return null;
			yield return Until(() => screen.Stage?.Shot != null && !screen.Stage.Shot.Arrived && screen.Stage.Shot.Progress >= 0.45f, result);
		}

		/// <summary>Waits until the effects screen's stage shows an effect a moment (seconds) in.</summary>
		private static IEnumerator Showing(EffectsScreen screen, Action<bool> result, float moment = 0.25f)
		{
			screen.Replay();
			yield return null;
			float since = -1f;
			yield return Until(() =>
			{
				if (screen.Stage?.Look != null && screen.Stage.Look.Showing)
				{
					since = since < 0f ? Time.realtimeSinceStartup : since;
					return Time.realtimeSinceStartup - since > moment;
				}
				return false;
			}, result);
		}

		/// <summary>The bottle flown like the troll champion's axe, in slow motion: held three times on its arc for pictures, its frames drawn once, by the sprite the game stands in for the axe's rig on the part that spins, turned another way at each.</summary>
		private static IEnumerator Axe(EffectsScreen screen, EffectsSession bottle, string folder, Action<int> failures)
		{
			const string axe = "TrollChampionAxeProjectile";
			if (!Step(GameLooks.Projectile(axe)?.CarriesArt == true, "the troll champion's axe carries a mod's art (the game stands a sprite in for its rig)", failures))
			{
				yield break;
			}
			bottle.Change(d => d.Template = axe);
			bool slow = screen.SlowMotion;
			screen.SlowMotion = true;
			bool ok = false;
			System.Collections.Generic.List<float> turns = new System.Collections.Generic.List<float>();
			int frames = 0;
			float[] moments = { 0.3f, 0.5f, 0.7f };
			screen.Replay();
			yield return null;
			for (int i = 0; i < moments.Length; i++)
			{
				float moment = moments[i];
				yield return Until(() => screen.Stage?.Shot != null && !screen.Stage.Shot.Arrived && screen.Stage.Shot.Progress >= moment, r => ok = r);
				if (!ok)
				{
					break;
				}
				SpriteRenderer[] drawing = screen.Stage.Shot.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled && r.sprite != null && r.sprite.name.StartsWith("frame_", StringComparison.Ordinal)).ToArray();
				frames = Math.Max(frames, drawing.Length);
				if (drawing.Length > 0)
				{
					turns.Add(drawing[0].transform.eulerAngles.z);
				}
				Step(drawing.Length == 1 && Drawn(screen) > 10, "the bottle flies like the troll axe, " + Mathf.RoundToInt(moment * 100f) + "% along its arc: " + drawing.Length + " sprite drawing its frames, " + Drawn(screen) + " pixels drawn round it, turned " + (drawing.Length > 0 ? Mathf.RoundToInt(drawing[0].transform.eulerAngles.z) : -1) + "°", failures);
				yield return Held(folder, "e4e-axe-flying-" + (i + 1), failures);
			}
			Step(ok && turns.Count == moments.Length && turns.Distinct().Count() == turns.Count, "the art spins as the axe did: turned " + string.Join(", ", turns.Select(t => Mathf.RoundToInt(t) + "°")) + " at the three pictures", failures);
			screen.SlowMotion = slow;
		}

		/// <summary>Holds the stage still (the game's clock stopped) for a picture, then lets it go on.</summary>
		private static IEnumerator Held(string folder, string name, Action<int> failures)
		{
			float scale = Time.timeScale;
			Time.timeScale = 0f;
			yield return StudioCapture.Shot(folder, name, r => failures(r ? 0 : 1));
			Time.timeScale = scale;
		}

		private static IEnumerator Settled(AbilitySentenceScreen screen)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			while (screen.Playing && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			for (int i = 0; i < 10; i++)
			{
				yield return null;
			}
		}

		private static void Copy(string from, string to)
		{
			Directory.CreateDirectory(to);
			foreach (string file in Directory.GetFiles(from))
			{
				File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
			}
		}

		/// <summary>The button showing a text, on the screen now.</summary>
		private static RectTransform Chip(StudioApp app, string text)
		{
			return app.GetComponentsInChildren<ThemedButton>().Where(b => b.label != null && b.label.text == text).Select(b => (RectTransform)b.transform).FirstOrDefault();
		}

		private static bool Step(bool done, string what, Action<int> failures)
		{
			Debug.Log((done ? "STUDIO_CAPTURE_STEP " : "STUDIO_CAPTURE_FAILED ") + what);
			failures(done ? 0 : 1);
			return done;
		}

		private static IEnumerator Until(Func<bool> condition, Action<bool> result)
		{
			float deadline = Time.realtimeSinceStartup + StepSeconds;
			while (!condition() && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
			result(condition());
		}
	}
}
