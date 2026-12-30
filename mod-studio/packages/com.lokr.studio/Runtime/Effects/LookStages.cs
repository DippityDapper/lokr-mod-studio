using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>A look's camera shake (the game's fx.json, particle file and projectile.json "shake"): how hard, as a share of the game's own shake (1: its effects' FXMegaShakeCamera), and how long, in seconds (the game's 0.3).</summary>
	public sealed class LookShake
	{
		/// <summary>The game's own shake's length, in seconds.</summary>
		public const double GameLength = 0.3;

		/// <summary>The most a shake's strength may be (five times the game's).</summary>
		public const double MostStrength = 5;

		/// <summary>How hard, as a share of the game's own shake.</summary>
		public double Strength = 1;

		/// <summary>How long, in seconds.</summary>
		public double Length = GameLength;

		/// <summary>Whether it is the game's own shake (written as true).</summary>
		public bool IsTheGames => Math.Abs(Strength - 1) < 0.0001 && Math.Abs(Length - GameLength) < 0.0001;

		/// <summary>A copy.</summary>
		public LookShake Clone()
		{
			return (LookShake)MemberwiseClone();
		}

		/// <summary>Its strength and length, for comparing and logs.</summary>
		public override string ToString()
		{
			return Strength.ToString("0.##", CultureInfo.InvariantCulture) + "x for " + Length.ToString("0.##", CultureInfo.InvariantCulture) + "s";
		}
	}

	/// <summary>One stage of a sprite effect in stages (the game's fx.json "stages", docs/modding/mod-assets.md): its name (its frames' folder in the look's, assets/scenario/&lt;look&gt;/&lt;name&gt;/), its art (those frames, a particle effect of the mod instead, or nothing for a stage of a sound or shake alone), where on the unit it shows and whether it stays put, the moment it starts (one of its caster's animation's events, AbilityStart, AbilityAction, AbilityEnd or one of its own, also as it is put on or not, and how long after it) and stops (an event, or none: after its own time, or once its frames are over), whether its frames repeat, its size, speed, draw order and shader, its sound, its camera shake and whether the fight waits for it (and how long at most); settings of the stage it doesn't model kept as they are.</summary>
	public sealed class LookStage
	{
		/// <summary>The game's event as an effect is put on a unit or a place (a hit's, a status's; never a cast effect's).</summary>
		public const string PutOn = "start";

		/// <summary>The game's event as an effect put on is taken off.</summary>
		public const string TakenOff = "stop";

		/// <summary>The caster's event as it starts the ability.</summary>
		public const string AbilityStart = "AbilityStart";

		/// <summary>The caster's event as it strikes or throws.</summary>
		public const string AbilityAction = "AbilityAction";

		/// <summary>The caster's event as it finishes the ability.</summary>
		public const string AbilityEnd = "AbilityEnd";

		/// <summary>Its name: its frames' folder in the look's, and what the file calls it.</summary>
		public string Name = "";

		/// <summary>A particle effect of the mod it shows instead of frames, or null for its frames.</summary>
		public string Particles;

		/// <summary>Whether it shows nothing (neither frames nor particles): a stage of its sound or shake alone.</summary>
		public bool ShowsNothing;

		/// <summary>Its attach point on its unit (Chest, Head, CastPoint, ...).</summary>
		public string AttachPoint = LookDraft.DefaultAttachPoint;

		/// <summary>Whether it stays where it started when its unit moves.</summary>
		public bool Detached;

		/// <summary>The event it starts on: as it is put on (start), the caster's AbilityStart, AbilityAction, AbilityEnd or one of the body's own.</summary>
		public string Start = AbilityAction;

		/// <summary>Whether it also starts as it is put on (a unit hit), beside Start (an effect of one part made in stages keeps showing on a hit as it did).</summary>
		public bool AlsoPutOn;

		/// <summary>How long after its start event it shows, in seconds (0: at once).</summary>
		public double Delay;

		/// <summary>The caster's event it stops on, or empty for none (it plays its own time: Duration, else its frames once).</summary>
		public string Stop = AbilityEnd;

		/// <summary>How long it plays, in seconds, or null for as long as its frames take once.</summary>
		public double? Duration;

		/// <summary>Whether its frames repeat until it stops.</summary>
		public bool Loops;

		/// <summary>Frames a second (up to three decimals).</summary>
		public double Fps = LookDraft.DefaultFps;

		/// <summary>How big it is: its frames' longer side as a percentage of a hero's height (up to three decimals).</summary>
		public double SizePercent = LookDraft.EffectSize;

		/// <summary>Its frames' draw order (higher draws over lower), or null for the file's own or the game's usual (20).</summary>
		public int? SortingOrder;

		/// <summary>The shader preset its frames draw with, or null for the effect's own (LookDraft.Shader, every stage's) or none.</summary>
		public LookShader Shader;

		/// <summary>Whether its frames are drawn with sharp pixels (its "filter", SharpPixels), or null to follow its mod's mod.json.</summary>
		public bool? Sharp;

		/// <summary>The sound group it plays as it shows, or null.</summary>
		public string Sound;

		/// <summary>Its camera shake as it shows, or null for none.</summary>
		public LookShake Shake;

		/// <summary>Whether the fight waits for it while it plays.</summary>
		public bool Waits;

		/// <summary>The most seconds the fight waits for it, or null for the game's most (10 s).</summary>
		public double? WaitsFor;

		/// <summary>Settings of the stage it doesn't model, kept as their JSON text.</summary>
		public List<KeyValuePair<string, string>> Kept = new List<KeyValuePair<string, string>>();

		/// <summary>Whether it starts or stops on an event of its own (not AbilityStart, AbilityAction or AbilityEnd).</summary>
		public static bool IsOwn(string moment)
		{
			return !string.IsNullOrEmpty(moment) && moment != AbilityStart && moment != AbilityAction && moment != AbilityEnd && moment != PutOn && moment != TakenOff;
		}

		/// <summary>The pixels per unit its frames are drawn at for its size, its frames' longer side being this many pixels.</summary>
		public double PixelsPerUnit(int longestPixels)
		{
			if (longestPixels <= 0 || SizePercent <= 0)
			{
				return LookDraft.DefaultPixelsPerUnit;
			}
			return LookDraft.RoundPixelsPerUnit(longestPixels / (LookDraft.HeroHeight * SizePercent / 100.0));
		}

		/// <summary>A copy.</summary>
		public LookStage Clone()
		{
			LookStage copy = (LookStage)MemberwiseClone();
			copy.Shake = Shake?.Clone();
			copy.Shader = Shader?.Clone();
			copy.Kept = Kept.ToList();
			return copy;
		}

		/// <summary>Its settings on one line, for comparing and logs.</summary>
		public string Describe()
		{
			return Name + " " + (Particles != null ? "particles " + Particles : ShowsNothing ? "nothing" : "frames") + " at " + AttachPoint + (Detached ? " detached" : "") + " from " + Start + (AlsoPutOn ? "+start" : "") + (Delay > 0 ? "+" + Delay.ToString("0.##", CultureInfo.InvariantCulture) + "s" : "") + " to " + (Stop.Length > 0 ? Stop : Duration.HasValue ? Duration.Value.ToString("0.##", CultureInfo.InvariantCulture) + "s" : "its end") + (Loops ? " loops" : "") + " size " + LookDraft.Number(SizePercent) + "% fps " + LookDraft.Number(Fps) + (SortingOrder.HasValue ? " order " + SortingOrder.Value : "") + (Shader != null ? " shader " + Shader : "") + (Sharp.HasValue ? " filter " + SharpPixels.Word(Sharp.Value) : "") + " sound " + (Sound ?? "none") + (Shake != null ? " shakes " + Shake : "") + (Waits ? " waits" + (WaitsFor.HasValue ? " " + LookDraft.Number(WaitsFor.Value) + "s" : "") : "") + string.Concat(Kept.Select(k => " kept " + k.Key + " " + k.Value));
		}
	}

	/// <summary>A sprite effect's stages as the game's fx.json has them ("stages", each the one-part file's settings plus "name", "frames" and "delay"; ModEffectStages in the game) and in words: read from and written to the file, a stage's moments and the look line that says them ("a charge on its hand until it strikes, then a burst until it finishes").</summary>
	public static class LookStages
	{
		/// <summary>The settings of a stage Mod Studio models; any other is kept as it is.</summary>
		public static readonly IReadOnlyList<string> Modelled = new[] { "name", "frames", "particles", "attachPoint", "detached", "createEvent", "castCreateEvent", "delay", "removeEvent", "duration", "loops", "fps", "pixelsPerUnit", "sortingOrder", "shader", "soundId", "shake", "holdsTurn", SharpPixels.Key };

		private static readonly Regex NameRule = new Regex("^[A-Za-z][A-Za-z0-9_]*$");

		/// <summary>The most stages an effect may have in Mod Studio.</summary>
		public const int Most = 32;

		/// <summary>Whether a name can be a stage's (a letter, then letters, digits and _: its frames' folder).</summary>
		public static bool ValidName(string name)
		{
			return !string.IsNullOrEmpty(name) && NameRule.IsMatch(name);
		}

		/// <summary>A stage's name made from words ("Big burst" to big_burst), else stageN, not one of the effect's others.</summary>
		public static string NameFrom(string words, IEnumerable<LookStage> others)
		{
			HashSet<string> taken = new HashSet<string>(others.Select(s => s.Name), StringComparer.OrdinalIgnoreCase);
			string made = string.Join("_", Regex.Split((words ?? "").ToLowerInvariant(), "[^a-z0-9]+").Where(w => w.Length > 0));
			if (made.Length == 0 || !char.IsLetter(made[0]))
			{
				made = "stage" + (taken.Count + 1).ToString(CultureInfo.InvariantCulture);
			}
			string chosen = made;
			for (int n = 2; taken.Contains(chosen); n++)
			{
				chosen = made + n.ToString(CultureInfo.InvariantCulture);
			}
			return chosen;
		}

		/// <summary>A stage read from its entry in the file, a setting it leaves out read from the file's own (as the game reads it; a stage of frames isn't read as the file's own particles, which the game shows with them and the file keeps; the fight waiting for it its own alone, the file's being the effect's, LookDraft.Waits); place: its number from 1, for a name when it has none; its size read from its frames' longer side (longestOf its folder), a setting it can't read keeping its default and kept as it is.</summary>
		public static LookStage Read(ArtJsonObject entry, ArtJsonObject file, int place, Func<string, int> longestOf)
		{
			LookStage stage = new LookStage();
			object Of(string key) => entry.Keys.Contains(key) ? entry.Values[key] : file.Keys.Contains(key) ? file.Values[key] : null;
			stage.Name = entry.Get("name") is string name && ValidName(name) ? name : entry.Get("frames") is string frames && ValidName(frames) ? frames : "stage" + place.ToString(CultureInfo.InvariantCulture);
			if ((entry.Keys.Contains("particles") || !(entry.Get("frames") is string) ? Of("particles") : null) is string particles && particles.Length > 0)
			{
				stage.Particles = particles;
			}
			stage.ShowsNothing = stage.Particles == null && !(entry.Get("frames") is string);
			if (Of("attachPoint") is string point && point.TrimStart('#').Length > 0)
			{
				stage.AttachPoint = point.TrimStart('#');
			}
			stage.Detached = Of("detached") is bool detached && detached;
			string created = Of("createEvent") as string ?? LookStage.PutOn;
			string cast = Of("castCreateEvent") as string ?? LookStage.AbilityAction;
			List<string> starts = new[] { created, cast }.Where(e => e.Length > 0).Distinct(StringComparer.Ordinal).ToList();
			stage.Start = starts.Count == 0 ? LookStage.AbilityAction : starts.Count == 1 ? starts[0] : starts.First(e => e != LookStage.PutOn || starts.All(o => o == LookStage.PutOn));
			stage.AlsoPutOn = starts.Count > 1 && starts.Contains(LookStage.PutOn) && stage.Start != LookStage.PutOn;
			stage.Delay = Of("delay") is double delay && delay > 0 ? delay : 0;
			stage.Stop = Of("removeEvent") as string ?? LookStage.AbilityEnd;
			stage.Duration = Of("duration") is double duration && duration > 0 ? duration : (double?)null;
			stage.Loops = Of("loops") is bool loops && loops;
			if (Of("fps") is double fps && fps > 0)
			{
				stage.Fps = Math.Round(fps, 3);
			}
			if (Of("sortingOrder") is double order)
			{
				stage.SortingOrder = (int)Math.Round(order);
			}
			if (entry.Get("shader") is ArtJsonObject shader && shader.Get("preset") is string preset && preset != "none")
			{
				stage.Shader = new LookShader { Preset = preset };
				foreach (string key in shader.Keys.Where(k => k != "preset"))
				{
					stage.Shader.Values[key] = shader.Values[key] is double number ? number.ToString("R", CultureInfo.InvariantCulture) : shader.Values[key] as string ?? ArtJson.Write(shader.Values[key]).TrimEnd('\n');
				}
			}
			if (Of("soundId") is string sound && sound.Length > 0)
			{
				stage.Sound = sound;
			}
			stage.Shake = ReadShake(Of("shake"));
			stage.Waits = entry.Get("holdsTurn") is bool waits ? waits : entry.Get("holdsTurn") is double;
			stage.WaitsFor = entry.Get("holdsTurn") is double most && most > 0 ? most : (double?)null;
			if (Of("pixelsPerUnit") is double ppu && ppu > 0)
			{
				stage.SizePercent = LookDraft.SizeOf(ppu, longestOf?.Invoke(stage.Name) ?? 0);
			}
			stage.Sharp = SharpPixels.Read(Of(SharpPixels.Key));
			foreach (string key in entry.Keys.Where(k => !Modelled.Contains(k)))
			{
				stage.Kept.Add(new KeyValuePair<string, string>(key, ArtJson.Write(entry.Values[key]).TrimEnd('\n')));
			}
			return stage;
		}

		/// <summary>A stage's entry in the file, its frames' longer side in pixels giving pixelsPerUnit from its size: it starts on its one event ("createEvent", "castCreateEvent" left empty), or on it and as it is put on (the game's "start" and "castCreateEvent") when it also shows on a hit.</summary>
		public static ArtJsonObject Write(LookStage stage, int longest)
		{
			ArtJsonObject entry = new ArtJsonObject();
			entry.Set("name", stage.Name);
			if (stage.Particles != null)
			{
				entry.Set("particles", stage.Particles);
			}
			else if (!stage.ShowsNothing)
			{
				entry.Set("frames", stage.Name);
			}
			entry.Set("attachPoint", string.IsNullOrEmpty(stage.AttachPoint) ? LookDraft.DefaultAttachPoint : stage.AttachPoint);
			if (stage.Detached)
			{
				entry.Set("detached", true);
			}
			string start = string.IsNullOrEmpty(stage.Start) ? LookStage.AbilityAction : stage.Start;
			if (stage.AlsoPutOn && start != LookStage.PutOn)
			{
				entry.Set("castCreateEvent", start);
			}
			else
			{
				entry.Set("createEvent", start);
				entry.Set("castCreateEvent", "");
			}
			if (stage.Delay > 0)
			{
				entry.Set("delay", Math.Round(stage.Delay, 3));
			}
			entry.Set("removeEvent", stage.Stop ?? "");
			if (stage.Duration.HasValue)
			{
				entry.Set("duration", Math.Round(stage.Duration.Value, 3));
			}
			if (stage.Loops && (!string.IsNullOrEmpty(stage.Stop) || stage.Duration.HasValue))
			{
				entry.Set("loops", true);
			}
			if (stage.Particles == null && !stage.ShowsNothing)
			{
				entry.Set("fps", Math.Round(Math.Max(0.1, stage.Fps), 3));
				entry.Set("pixelsPerUnit", stage.PixelsPerUnit(longest));
				if (stage.SortingOrder.HasValue)
				{
					entry.Set("sortingOrder", (double)stage.SortingOrder.Value);
				}
				if (stage.Shader != null && !string.IsNullOrEmpty(stage.Shader.Preset) && stage.Shader.Preset != "none")
				{
					entry.Set("shader", ShaderJson(stage.Shader));
				}
				if (stage.Sharp.HasValue)
				{
					entry.Set(SharpPixels.Key, SharpPixels.Word(stage.Sharp.Value));
				}
			}
			if (!string.IsNullOrEmpty(stage.Sound))
			{
				entry.Set("soundId", stage.Sound);
			}
			if (stage.Shake != null)
			{
				entry.Set("shake", ShakeJson(stage.Shake));
			}
			if (stage.Waits)
			{
				entry.Set("holdsTurn", stage.WaitsFor.HasValue ? (object)Math.Round(stage.WaitsFor.Value, 3) : true);
			}
			foreach (KeyValuePair<string, string> kept in stage.Kept)
			{
				if (!entry.Keys.Contains(kept.Key))
				{
					try
					{
						entry.Set(kept.Key, ArtJson.Parse(kept.Value));
					}
					catch (ArtJsonException)
					{
					}
				}
			}
			return entry;
		}

		/// <summary>A shake as the file writes it: true for the game's own, else { "strength", "length" } (what isn't the game's).</summary>
		public static object ShakeJson(LookShake shake)
		{
			if (shake.IsTheGames)
			{
				return true;
			}
			ArtJsonObject made = new ArtJsonObject();
			if (Math.Abs(shake.Strength - 1) >= 0.0001)
			{
				made.Set("strength", Math.Round(shake.Strength, 3));
			}
			if (Math.Abs(shake.Length - LookShake.GameLength) >= 0.0001)
			{
				made.Set("length", Math.Round(shake.Length, 3));
			}
			return made;
		}

		/// <summary>A shader preset as a file writes it: { "preset", then its values, numbers as numbers }.</summary>
		public static ArtJsonObject ShaderJson(LookShader shader)
		{
			ArtJsonObject made = new ArtJsonObject();
			made.Set("preset", shader.Preset);
			foreach (KeyValuePair<string, string> value in shader.Values)
			{
				made.Set(value.Key, double.TryParse(value.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? (object)number : value.Value);
			}
			return made;
		}

		/// <summary>A shake from the file's value (true, or { "strength", "length" }), or null for none or one it can't read.</summary>
		public static LookShake ReadShake(object value)
		{
			if (value is bool on)
			{
				return on ? new LookShake() : null;
			}
			if (value is ArtJsonObject shake)
			{
				return new LookShake
				{
					Strength = shake.Get("strength") is double strength && strength > 0 ? strength : 1,
					Length = shake.Get("length") is double length && length > 0 ? length : LookShake.GameLength
				};
			}
			return null;
		}

		/// <summary>A moment as the starts and stops of a stage say it ("as Gerald starts", "as it strikes or throws", "as Gerald finishes", "on its event Charged").</summary>
		public static string MomentWords(string moment, string caster)
		{
			switch (moment)
			{
				case LookStage.AbilityStart:
					return StudioText.Get("effects.stages.moment.start", ("caster", caster));
				case LookStage.AbilityAction:
					return StudioText.Get("effects.stages.moment.action");
				case LookStage.AbilityEnd:
					return StudioText.Get("effects.stages.moment.end", ("caster", caster));
				case LookStage.PutOn:
					return StudioText.Get("effects.stages.moment.put_on");
				case LookStage.TakenOff:
					return StudioText.Get("effects.stages.moment.taken_off");
				default:
					return StudioText.Get("effects.stages.moment.own", ("event", moment));
			}
		}

		/// <summary>When a stage starts, in words ("as Gerald starts", "0.3 s after it strikes").</summary>
		public static string StartWords(LookStage stage, string caster)
		{
			if (stage.Delay > 0)
			{
				return StudioText.Get("effects.stages.after_moment", ("seconds", Seconds(stage.Delay)), ("moment", UntilWords(stage.Start, caster)));
			}
			return MomentWords(stage.Start, caster);
		}

		/// <summary>When a stage stops, in words ("as it strikes or throws", "after 0.5 s", "once its frames are over").</summary>
		public static string StopWords(LookStage stage, string caster)
		{
			if (!string.IsNullOrEmpty(stage.Stop))
			{
				return MomentWords(stage.Stop, caster);
			}
			if (stage.Duration.HasValue)
			{
				return StudioText.Get("effects.stages.stop.after", ("seconds", Seconds(stage.Duration.Value)));
			}
			return stage.Particles != null ? StudioText.Get("effects.stages.stop.particles_over") : StudioText.Get("effects.stages.stop.frames_over");
		}

		/// <summary>An effect's stages as the ability screen's look line says them ("charge on its hand until it strikes, then release until Gerald finishes"): each stage's name, its point where it differs from the stage before's (pointWords: a point in words), its start where it isn't where the stage before stopped (nor the cast's start for the first), and its stop.</summary>
		public static string Line(IReadOnlyList<LookStage> stages, string caster, Func<string, string> pointWords)
		{
			List<string> parts = new List<string>();
			for (int i = 0; i < stages.Count; i++)
			{
				LookStage stage = stages[i];
				LookStage before = i > 0 ? stages[i - 1] : null;
				string text = stage.Name.Replace('_', ' ');
				if (before == null || before.AttachPoint != stage.AttachPoint)
				{
					text = StudioText.Get("effects.stages.line.at", ("stage", text), ("point", pointWords(stage.AttachPoint)));
				}
				bool startSaid = before == null ? stage.Start != LookStage.AbilityStart && stage.Start != LookStage.PutOn || stage.Delay > 0 : stage.Start != before.Stop || stage.Delay > 0;
				if (startSaid)
				{
					text = StudioText.Get("effects.stages.line.from", ("stage", text), ("start", StartWords(stage, caster)));
				}
				text = !string.IsNullOrEmpty(stage.Stop) ? StudioText.Get("effects.stages.line.until", ("stage", text), ("stop", UntilWords(stage.Stop, caster))) : StudioText.Get("effects.stages.line.then_ends", ("stage", text), ("stop", StopWords(stage, caster)));
				parts.Add(i == 0 ? text : StudioText.Get("effects.stages.line.then", ("stage", text)));
			}
			return string.Join(StudioText.Get("common.list_separator"), parts);
		}

		/// <summary>A moment after "until" or "after" ("it strikes", "Gerald finishes", "its event Charged").</summary>
		private static string UntilWords(string moment, string caster)
		{
			switch (moment)
			{
				case LookStage.AbilityStart:
					return StudioText.Get("effects.stages.until.start", ("caster", caster));
				case LookStage.AbilityAction:
					return StudioText.Get("effects.stages.until.action");
				case LookStage.AbilityEnd:
					return StudioText.Get("effects.stages.until.end", ("caster", caster));
				case LookStage.PutOn:
					return StudioText.Get("effects.stages.until.put_on");
				case LookStage.TakenOff:
					return StudioText.Get("effects.stages.until.taken_off");
				default:
					return StudioText.Get("effects.stages.until.own", ("event", moment));
			}
		}

		/// <summary>A shake in words ("the game's shake", "half the game's shake for 0.2 s").</summary>
		public static string ShakeWords(LookShake shake)
		{
			if (shake.IsTheGames)
			{
				return StudioText.Get("effects.shake.games");
			}
			return StudioText.Get("effects.shake.own", ("strength", Math.Round(shake.Strength * 100).ToString(CultureInfo.InvariantCulture)), ("seconds", Seconds(shake.Length)));
		}

		/// <summary>Seconds as the screens say them ("0.7").</summary>
		public static string Seconds(double seconds)
		{
			return seconds.ToString("0.0##", CultureInfo.InvariantCulture);
		}
	}
}
