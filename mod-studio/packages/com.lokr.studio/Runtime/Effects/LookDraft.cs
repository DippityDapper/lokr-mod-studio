using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>What a mod's look is: a sprite effect shown on a unit (assets/scenario/&lt;name&gt;/fx.json) or a projectile an ability throws (projectile.json).</summary>
	public enum LookKind
	{
		Effect,
		Projectile
	}

	/// <summary>When a sprite effect used as an ability's cast effect shows on its caster: as the caster begins (AbilityStart), or as it strikes or throws (AbilityAction, the game's default). On a unit hit it shows as the hit lands either way.</summary>
	public enum LookTiming
	{
		AtAction,
		AtStart
	}

	/// <summary>A shader a look draws with (docs/modding/shader-presets.md): a preset's name, "bundle" with the name of a shader or material in the mod's own bundles (Bundle, BundleShaders), or "blocks" with the game's building-block shader's blocks (Blocks, BlockShaders), and the values set, each a number or a colour as "#RRGGBB" or "#RRGGBBAA" text; the rest are the preset's defaults (a bundle's: its material's or shader's own).</summary>
	public sealed class LookShader
	{
		/// <summary>The preset's name (glow, outline, dissolve, tint, flash, warp), "bundle" (ShaderPresetSpec.BundleKey) for one of the mod's bundles, or "blocks" (ShaderPresetSpec.BlocksKey) for the building-block shader.</summary>
		public string Preset = "glow";

		/// <summary>For "bundle": the shader's or material's name in the mod's bundles, or null while none is picked (nothing is written then).</summary>
		public string Bundle;

		/// <summary>The values set, by the preset's names for them ("color", "width", ...) or a bundle shader's property names ("_Color").</summary>
		public SortedDictionary<string, string> Values = new SortedDictionary<string, string>(StringComparer.Ordinal);

		/// <summary>For "blocks": the building-block shader's blocks, in order (BlockShaders).</summary>
		public List<LookBlock> Blocks = new List<LookBlock>();

		/// <summary>Whether it is a shader of the mod's own bundles.</summary>
		public bool IsBundle => Preset == ShaderPresetSpec.BundleKey;

		/// <summary>Whether it is the game's building-block shader.</summary>
		public bool IsBlocks => Preset == ShaderPresetSpec.BlocksKey;

		/// <summary>A building-block shader of these blocks.</summary>
		public static LookShader OfBlocks(IEnumerable<LookBlock> blocks)
		{
			return new LookShader { Preset = ShaderPresetSpec.BlocksKey, Blocks = blocks.Select(b => b.Clone()).ToList() };
		}

		/// <summary>Whether a file writes it: a preset but none, a bundle's with its name picked, or the building-block shader (with or without blocks yet).</summary>
		public bool Written => !string.IsNullOrEmpty(Preset) && Preset != ShaderPresetSpec.NoneName && (!IsBundle || !string.IsNullOrEmpty(Bundle));

		/// <summary>Its settings as the game's ShaderPresetSpec.Parse reads them: "preset" or "bundle" first, then the values.</summary>
		public IEnumerable<KeyValuePair<string, string>> Settings()
		{
			return new[] { IsBundle ? new KeyValuePair<string, string>(ShaderPresetSpec.BundleKey, Bundle ?? "") : new KeyValuePair<string, string>(ShaderPresetSpec.PresetKey, Preset) }.Concat(Values);
		}

		/// <summary>A copy.</summary>
		public LookShader Clone()
		{
			return new LookShader { Preset = Preset, Bundle = Bundle, Values = new SortedDictionary<string, string>(Values, StringComparer.Ordinal), Blocks = Blocks.Select(b => b.Clone()).ToList() };
		}

		/// <summary>The preset (a bundle's with its name) and its values as one line, for comparing and logs.</summary>
		public override string ToString()
		{
			return Preset + (IsBundle ? " " + Bundle : "") + string.Concat(Values.Select(v => " " + v.Key + "=" + v.Value)) + (IsBlocks ? " [" + string.Join("; ", Blocks.Select(b => b.ToString())) + "]" : "");
		}

		/// <summary>A shader from a file's "shader" object: a preset ("none" is null), a bundle's, with its other settings as text, or the building-block shader with its blocks; null for one that is none of them.</summary>
		public static LookShader Read(ArtJsonObject shader)
		{
			LookShader made;
			List<LookBlock> blocks = BlockShaders.Read(shader);
			if (blocks != null)
			{
				return new LookShader { Preset = ShaderPresetSpec.BlocksKey, Blocks = blocks };
			}
			if (shader?.Get(ShaderPresetSpec.BundleKey) is string bundle)
			{
				made = new LookShader { Preset = ShaderPresetSpec.BundleKey, Bundle = bundle };
			}
			else if (shader?.Get(ShaderPresetSpec.PresetKey) is string preset && preset != ShaderPresetSpec.NoneName)
			{
				made = new LookShader { Preset = preset };
			}
			else
			{
				return null;
			}
			foreach (string key in shader.Keys.Where(k => k != ShaderPresetSpec.BundleKey && k != ShaderPresetSpec.PresetKey))
			{
				object value = shader.Values[key];
				made.Values[key] = value is double number ? number.ToString("R", CultureInfo.InvariantCulture) : value as string ?? ArtJson.Write(value).TrimEnd('\n');
			}
			return made;
		}
	}

	/// <summary>A mod's sprite effect or projectile as Mod Studio edits it: its name (its folder in assets/scenario, the name abilities use), its kind, how big it is as a share of a hero's height, how fast its frames play, the shader preset it draws with; for an effect where on the unit it shows, whether it stays where it started, when it shows, whether it repeats until its caster finishes and how long it lasts, its sound, its camera shake and whether the fight waits for it, or its stages (LookStage: each its own art, place, moments and sound); for a projectile the game's projectile it flies like (its template), its shake and what it is made of (ShotKind: its frames, with particle effects or not, particle effects alone, a ray or a lightning, LookShots). Settings of the file it doesn't model (sortingOrder, finishEvent, ...) are kept as they are.</summary>
	public sealed class LookDraft
	{
		/// <summary>A hero's height on the battlefield, in the game's units (Gerald's on the stage, 100 pixels of a picture at its usual pixels per unit).</summary>
		public const double HeroHeight = 1.0;

		/// <summary>A new projectile's size, as a percentage of a hero's height.</summary>
		public const int ProjectileSize = 40;

		/// <summary>A new effect's size, as a percentage of a hero's height.</summary>
		public const int EffectSize = 100;

		/// <summary>The frame rate the game plays a look's frames at when its file says none.</summary>
		public const int DefaultFps = 12;

		/// <summary>The game's pixels per unit when a look's file says none.</summary>
		public const double DefaultPixelsPerUnit = 100;

		/// <summary>The attach point an effect shows at when its file says none.</summary>
		public const string DefaultAttachPoint = "Chest";

		/// <summary>The game's projectile a new projectile flies like.</summary>
		public const string DefaultTemplate = "SimpleArrowProjectile";

		/// <summary>Its name: its folder in assets/scenario and the name abilities use for it.</summary>
		public string Name = "";

		/// <summary>An effect or a projectile.</summary>
		public LookKind Kind;

		/// <summary>How big it is: its frames' longer side as a percentage of a hero's height (up to three decimals).</summary>
		public double SizePercent = EffectSize;

		/// <summary>Frames a second its frames play at (up to three decimals: a frame's time in milliseconds gives fractions).</summary>
		public double Fps = DefaultFps;

		/// <summary>The shader preset it draws with, or null for the game's own look.</summary>
		public LookShader Shader;

		/// <summary>Whether its frames are drawn with sharp pixels (its file's "filter": true "point", false "smooth", SharpPixels), or null to follow its mod's mod.json.</summary>
		public bool? Sharp;

		/// <summary>An effect's attach point on its unit (Chest, Head, CastPoint, ...).</summary>
		public string AttachPoint = DefaultAttachPoint;

		/// <summary>Whether an effect stays where it started when its unit moves.</summary>
		public bool Detached;

		/// <summary>When an effect used as a cast effect shows on its caster.</summary>
		public LookTiming Timing = LookTiming.AtAction;

		/// <summary>Whether an effect's frames repeat until its caster finishes the ability (the game's loops).</summary>
		public bool Loops;

		/// <summary>How long an effect lasts, in seconds, or null for as long as its frames take.</summary>
		public double? Duration;

		/// <summary>The sound group an effect plays as it shows (the game's or a mod's), or null.</summary>
		public string Sound;

		/// <summary>The game's projectile a projectile flies like (its motion, trail and spin).</summary>
		public string Template = DefaultTemplate;

		/// <summary>What becomes of a projectile's template's particles (the game's projectile.json "trail", ModAssets.ProjectileTrails): own (the default: those drawing a picture of the template, the troll axe's ghost axes, draw this one's first frame), template (all kept as the game's projectile has them) or none.</summary>
		public string Trail = ModAssets.OwnTrail;

		/// <summary>How much bigger than its pixels per unit say the game draws its frames (a projectile's template's own sprite scale, which its copy keeps; 1 for an effect); not saved, it comes from the template.</summary>
		public double DrawScale = 1;

		/// <summary>An effect's stages (fx.json "stages"), each a part of its own art, place, sound and moments, in the order they are in the file; empty for an effect of one part (its frames in the look's own folder, the settings above).</summary>
		public List<LookStage> Stages = new List<LookStage>();

		/// <summary>An effect of one part's camera shake as it shows (fx.json "shake"), or null for none; a staged effect's stages have their own.</summary>
		public LookShake Shake;

		/// <summary>Whether the fight waits for an effect while it plays (fx.json "holdsTurn": a staged effect's every stage).</summary>
		public bool Waits;

		/// <summary>The most seconds the fight waits for it (fx.json "holdsTurn" as a number), or null for the game's most (10 s).</summary>
		public double? WaitsFor;

		/// <summary>The game's event an effect is done on when its file says none (fx.json "finishEvent").</summary>
		public const string DefaultFinishEvent = "AbilityEnd";

		/// <summary>The event the game counts an effect done on (fx.json "finishEvent"): as its caster finishes the ability (AbilityEnd, the game's), as it is taken off a unit (stop: a status's), or one of its caster's own; after it, the effect reacts to no other event.</summary>
		public string FinishEvent = DefaultFinishEvent;

		/// <summary>A projectile's particle effects of the mod (particles/&lt;name&gt;.json) flown with its frames, or alone (ParticlesAlone).</summary>
		public List<string> Particles = new List<string>();

		/// <summary>Whether a projectile is its particle effects alone, with no frames of its own.</summary>
		public bool ParticlesAlone;

		/// <summary>A projectile's ray (its picture from the caster to the target), or null when it isn't one.</summary>
		public LookRay Ray;

		/// <summary>A projectile's lightning bolt, or null when it isn't one.</summary>
		public LookLightning Lightning;

		/// <summary>A ray's or lightning's particle effects of the mod at the point it starts from.</summary>
		public List<string> StartPieces = new List<string>();

		/// <summary>A ray's or lightning's particle effects of the mod at its target.</summary>
		public List<string> EndPieces = new List<string>();

		/// <summary>Whether a projectile's frames are drawn on each of its template's copies of its picture, not on its first alone (projectile.json "copies").</summary>
		public bool DrawCopies;

		/// <summary>What a projectile is made of (an effect's: its frames).</summary>
		public ShotKind Shot => Kind != LookKind.Projectile ? ShotKind.Frames : Ray != null ? ShotKind.Ray : Lightning != null ? ShotKind.Lightning : ParticlesAlone && Particles.Count > 0 ? ShotKind.Particles : ShotKind.Frames;

		/// <summary>Whether it is an effect in stages.</summary>
		public bool Staged => Kind == LookKind.Effect && Stages.Count > 0;

		/// <summary>One of its stages by name (any case), or null.</summary>
		public LookStage Stage(string name)
		{
			return Stages.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
		}

		/// <summary>Settings of its file it doesn't model, kept as their JSON text (sortingOrder, createEvent, finishEvent, ...).</summary>
		public List<KeyValuePair<string, string>> Kept = new List<KeyValuePair<string, string>>();

		/// <summary>The draw order the game gives an effect's frames when its file sets none (fx.json "sortingOrder").</summary>
		public const int DefaultSortingOrder = 20;

		/// <summary>An effect's draw order (fx.json "sortingOrder", kept as it is in Kept: higher draws over lower), or null when its file sets none (the game's DefaultSortingOrder).</summary>
		public int? SortingOrder
		{
			get => KeptSettings.Get(Kept, "sortingOrder") is double order ? (int)Math.Round(order) : (int?)null;
			set => KeptSettings.Set(Kept, "sortingOrder", value.HasValue ? (object)(double)value.Value : null);
		}

		/// <summary>The events an effect can show on by the game's names: as its caster starts the ability (AbilityStart) or as it strikes or throws (AbilityAction).</summary>
		public static readonly IReadOnlyList<string> AbilityEvents = new[] { "AbilityStart", "AbilityAction" };

		/// <summary>An event of the modder's own an effect used as a cast effect shows on (fx.json "castCreateEvent" naming one of its caster's animation's own events, kept in Kept), or null when it shows by Timing; setting the game's AbilityStart or AbilityAction sets Timing instead.</summary>
		public string StartEvent
		{
			get => KeptSettings.Get(Kept, "castCreateEvent") is string own && own.Length > 0 && !AbilityEvents.Contains(own) ? own : null;
			set
			{
				string name = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
				Timing = name == "AbilityStart" ? LookTiming.AtStart : LookTiming.AtAction;
				KeptSettings.Set(Kept, "castCreateEvent", name == null || AbilityEvents.Contains(name) ? null : name);
			}
		}

		/// <summary>A new effect or projectile of a name with its usual settings.</summary>
		public static LookDraft New(LookKind kind, string name)
		{
			return new LookDraft { Kind = kind, Name = name ?? "", SizePercent = kind == LookKind.Projectile ? ProjectileSize : EffectSize };
		}

		/// <summary>The file its settings are in: fx.json or projectile.json.</summary>
		public string SettingsFile => SettingsFileOf(Kind);

		/// <summary>The settings file of a kind of look.</summary>
		public static string SettingsFileOf(LookKind kind)
		{
			return kind == LookKind.Projectile ? "projectile.json" : "fx.json";
		}

		/// <summary>The pixels per unit its frames are drawn at for its size, its frames' longer side being this many pixels (100, the game's usual, without frames).</summary>
		public double PixelsPerUnit(int longestPixels)
		{
			if (longestPixels <= 0 || SizePercent <= 0)
			{
				return DefaultPixelsPerUnit;
			}
			return RoundPixelsPerUnit(longestPixels * (DrawScale > 0 ? DrawScale : 1) / (HeroHeight * SizePercent / 100.0));
		}

		/// <summary>A pixels per unit as a look's file writes it: to six significant digits, three decimals at least, so a size typed to three decimals reads back as typed for small frames too (a 66 pixel frame at 170%, 38.8235, not 38.824, read back as 169.998%).</summary>
		public static double RoundPixelsPerUnit(double pixelsPerUnit)
		{
			int whole = pixelsPerUnit >= 1 ? (int)Math.Floor(Math.Log10(pixelsPerUnit)) + 1 : 1;
			return Math.Round(pixelsPerUnit, Math.Min(10, Math.Max(3, 6 - whole)));
		}

		/// <summary>The size a pixels per unit gives frames whose longer side is this many pixels (drawn this much bigger, DrawScale), as a percentage of a hero's height to three decimals.</summary>
		public static double SizeOf(double pixelsPerUnit, int longestPixels, double drawScale = 1)
		{
			if (pixelsPerUnit <= 0 || longestPixels <= 0)
			{
				return EffectSize;
			}
			return Math.Max(0.001, Math.Round(longestPixels * (drawScale > 0 ? drawScale : 1) / pixelsPerUnit / HeroHeight * 100.0, 3));
		}

		/// <summary>A size or speed as the screens and logs say it: up to its decimals, no trailing zeros.</summary>
		public static string Number(double value, int decimals = 3)
		{
			return Math.Round(value, decimals).ToString("0." + new string('#', decimals), CultureInfo.InvariantCulture);
		}

		/// <summary>A copy.</summary>
		public LookDraft Clone()
		{
			LookDraft copy = (LookDraft)MemberwiseClone();
			copy.Shader = Shader?.Clone();
			copy.Kept = Kept.ToList();
			copy.Stages = Stages.Select(s => s.Clone()).ToList();
			copy.Shake = Shake?.Clone();
			copy.Particles = Particles.ToList();
			copy.StartPieces = StartPieces.ToList();
			copy.EndPieces = EndPieces.ToList();
			copy.Ray = Ray?.Clone();
			copy.Lightning = Lightning?.Clone();
			return copy;
		}

		/// <summary>Its settings as text, one per line, for comparing and logs.</summary>
		public string Describe()
		{
			List<string> lines = new List<string> { Kind + " " + Name + " size " + Number(SizePercent) + "% fps " + Number(Fps) + " shader " + (Shader?.ToString() ?? "none") + (Sharp.HasValue ? " filter " + SharpPixels.Word(Sharp.Value) : "") };
			lines.Add(Kind == LookKind.Projectile ? "flies like " + Template + " trail " + Trail + " made of " + Shot + (Ray != null ? " ray " + Ray : "") + (Lightning != null ? " lightning " + Lightning : "") + (Particles.Count > 0 ? " particles " + string.Join(",", Particles) : "") + (StartPieces.Count > 0 ? " start " + string.Join(",", StartPieces) : "") + (EndPieces.Count > 0 ? " end " + string.Join(",", EndPieces) : "") + (DrawCopies ? " copies drawn" : "") : Staged ? "in " + Stages.Count + " stages" : "at " + AttachPoint + (Detached ? " detached" : "") + " " + Timing + (Loops ? " loops" : "") + " for " + (Duration.HasValue ? Duration.Value.ToString("0.##", CultureInfo.InvariantCulture) + "s" : "its frames") + " sound " + (Sound ?? "none"));
			lines.AddRange(Stages.Select(st => "stage " + st.Describe()));
			if (Shake != null || Waits)
			{
				lines.Add((Shake != null ? "shakes " + Shake + " " : "") + (Waits ? "waits" + (WaitsFor.HasValue ? " " + Number(WaitsFor.Value) + "s" : "") : ""));
			}
			if (FinishEvent != DefaultFinishEvent)
			{
				lines.Add("done on " + FinishEvent);
			}
			lines.AddRange(Kept.Select(k => "kept " + k.Key + " " + k.Value));
			return string.Join("\n", lines);
		}
	}
}
