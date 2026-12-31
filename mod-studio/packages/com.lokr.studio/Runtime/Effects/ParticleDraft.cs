using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>How a mod's look is made: frames (a sprite effect or projectile, assets/scenario/&lt;name&gt;/), a particle effect from a file (particles/&lt;name&gt;.json) or a variant of a game asset (variants/&lt;name&gt;.json).</summary>
	public enum LookForm
	{
		Sprite,
		Particles,
		Variant,
		Bundle
	}

	/// <summary>A number that may be a random pick between two (the particle files' [min, max]).</summary>
	public struct ParticleRange
	{
		/// <summary>The least it is.</summary>
		public double Min;

		/// <summary>The most it is (equal to Min: always that number).</summary>
		public double Max;

		/// <summary>A range from min to max.</summary>
		public ParticleRange(double min, double max)
		{
			Min = Math.Min(min, max);
			Max = Math.Max(min, max);
		}

		/// <summary>Whether it is one number.</summary>
		public bool Single => Math.Abs(Max - Min) < 1e-9;

		/// <summary>The range made bigger or smaller by a factor.</summary>
		public ParticleRange Times(double factor)
		{
			return new ParticleRange(Math.Round(Min * factor, 3), Math.Round(Max * factor, 3));
		}

		/// <summary>The range as the file writes it: a number, or [min, max].</summary>
		public object Json()
		{
			return Single ? (object)Min : new List<object> { Min, Max };
		}

		/// <summary>"0.4" or "0.4 to 0.8", for the screens and logs.</summary>
		public override string ToString()
		{
			return Single ? Min.ToString("0.##", CultureInfo.InvariantCulture) : Min.ToString("0.##", CultureInfo.InvariantCulture) + "–" + Max.ToString("0.##", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>Whether a particle effect's particles pile up into a solid disc that hides the unit (and the numbers over it) for a moment, white for glowing ones; and the fixes: how many at once stay clear of that (0: none does), or the size that does.</summary>
	public struct ParticleCrowd
	{
		/// <summary>Whether they hide the unit.</summary>
		public bool Hides;

		/// <summary>Whether the disc is white (glowing particles adding up).</summary>
		public bool White;

		/// <summary>How many at once stay clear of it, or 0 when fewer don't help.</summary>
		public int Fewer;

		/// <summary>A size, in units, that stays clear of it.</summary>
		public double Smaller;
	}

	/// <summary>A mod's particle effect as Mod Studio edits it (docs/modding/particles.md): where on a unit it shows, whether it stays put, its sound, the effect's settings it has no control of (kept as their JSON text, in the file's order), and its layers (ParticleLayer: one particle system each, every setting the game reads kept as the file has it). A file of one system writes it at the top ("The simple file"), one of several (or that had "systems") writes "systems". The basic settings (picture, colour, how many, life, speed, size, shape, time, gravity, blend) read and set the first layer's.</summary>
	public sealed class ParticleDraft
	{
		/// <summary>The shapes particles can leave from that the basic editor offers first (Unity's shape module types).</summary>
		public static readonly string[] Shapes = { "circle", "cone", "sphere", "box", "edge" };

		/// <summary>Every shape the game reads (docs/modding/particles.md, "shape").</summary>
		public static readonly string[] AllShapes = { "circle", "cone", "coneVolume", "sphere", "hemisphere", "box", "boxShell", "boxEdge", "edge", "donut", "rectangle" };

		/// <summary>How particles can be drawn over what is behind them.</summary>
		public static readonly string[] Blends = { "alpha", "additive", "multiply", "premultiplied" };

		/// <summary>The most layers an effect may have in Mod Studio.</summary>
		public const int MostLayers = 12;

		/// <summary>Its name: its file's name, the name abilities use for it.</summary>
		public string Name = "";

		/// <summary>The unit's attach point it shows at.</summary>
		public string AttachPoint = LookDraft.DefaultAttachPoint;

		/// <summary>Whether it stays where it started when its unit moves.</summary>
		public bool Detached;

		/// <summary>A sound group it plays as it starts, or null.</summary>
		public string Sound;

		/// <summary>Its layers, drawn in order (one at least).</summary>
		public List<ParticleLayer> Layers = new List<ParticleLayer> { new ParticleLayer() };

		/// <summary>Whether its file writes "systems" even with one layer (as it was read).</summary>
		public bool Systems;

		/// <summary>Whether its file's "systems" isn't a list of layers Mod Studio reads (then kept as it is, its layers not edited here).</summary>
		public bool LayersKept;

		/// <summary>The effect's settings it doesn't model, kept as their JSON text in the file's order.</summary>
		public List<KeyValuePair<string, string>> Kept = new List<KeyValuePair<string, string>>();

		/// <summary>Whether it is written as layers ("systems").</summary>
		public bool Layered => Systems || Layers.Count > 1 || LayersKept;

		/// <summary>Its first layer, the one the basic settings read and set.</summary>
		public ParticleLayer First => Layers[0];

		/// <summary>Unity's particle modules a system may set by name (docs/modding/particles.md).</summary>
		public static readonly string[] Modules = { "main", "emission", "shape", "velocityOverLifetime", "limitVelocityOverLifetime", "inheritVelocity", "forceOverLifetime", "colorOverLifetime", "colorBySpeed", "sizeOverLifetime", "sizeBySpeed", "rotationOverLifetime", "rotationBySpeed", "noise", "textureSheetAnimation", "trails", "renderer", "subEmitters" };

		/// <summary>The effect's own settings (the game's ParticleFormat.EffectKeys): how the game plays it, not its particles.</summary>
		public static readonly string[] EffectKeys = { "attachPoint", "detached", "createEvent", "castCreateEvent", "removeEvent", "finishEvent", "soundId", "scale", "shake", "holdsTurn", "systems" };

		/// <summary>The first layer's picture, a path from the particles folder (null: the game's soft white dot).</summary>
		public string Texture
		{
			get => First.Texture;
			set => First.Texture = value;
		}

		/// <summary>The colour the first layer's particles start with.</summary>
		public string Color
		{
			get => First.Color;
			set => First.Color = value;
		}

		/// <summary>Whether the first layer's particles fade out over their life.</summary>
		public bool Fade
		{
			get => First.Fade;
			set => First.Fade = value;
		}

		/// <summary>The first layer's particles a second.</summary>
		public double Rate
		{
			get => First.Rate;
			set => First.Rate = value;
		}

		/// <summary>The first layer's particles all at once as it starts (0: none).</summary>
		public int Burst
		{
			get => First.Burst;
			set => First.Burst = value;
		}

		/// <summary>How long each of the first layer's particles lives.</summary>
		public ParticleRange Lifetime
		{
			get => First.Lifetime;
			set => First.Lifetime = value;
		}

		/// <summary>How fast the first layer's particles leave.</summary>
		public ParticleRange Speed
		{
			get => First.Speed;
			set => First.Speed = value;
		}

		/// <summary>The first layer's particles' size.</summary>
		public ParticleRange Size
		{
			get => First.Size;
			set => First.Size = value;
		}

		/// <summary>The shape the first layer's particles leave from.</summary>
		public string Shape
		{
			get => First.Shape;
			set => First.Shape = value;
		}

		/// <summary>The first layer's shape's radius.</summary>
		public double Radius
		{
			get => First.Radius;
			set => First.Radius = value;
		}

		/// <summary>The first layer's cone's angle.</summary>
		public double Angle
		{
			get => First.Angle;
			set => First.Angle = value;
		}

		/// <summary>How long the first layer makes particles.</summary>
		public double Duration
		{
			get => First.Duration;
			set => First.Duration = value;
		}

		/// <summary>Whether the first layer makes particles again and again.</summary>
		public bool Loop
		{
			get => First.Loop;
			set => First.Loop = value;
		}

		/// <summary>How much gravity pulls the first layer's particles down.</summary>
		public double Gravity
		{
			get => First.Gravity;
			set => First.Gravity = value;
		}

		/// <summary>How the first layer's particles are drawn.</summary>
		public string Blend
		{
			get => First.Blend;
			set => First.Blend = value;
		}

		/// <summary>A new particle effect of a name from one of the starting points (Starts), its layers ParticlePresets'.</summary>
		public static ParticleDraft New(string name, string start)
		{
			ParticleDraft draft = new ParticleDraft { Name = name ?? "" };
			if (start == "layered")
			{
				draft.Layers = new List<ParticleLayer> { ParticlePresets.Layer("glow"), ParticlePresets.Layer("sparks"), ParticlePresets.Layer("smoke") };
				return draft;
			}
			draft.Layers = new List<ParticleLayer> { ParticlePresets.Start(start) };
			return draft;
		}

		/// <summary>Particles at least this big (in units, about a hero's height being 1) can hide the unit they show on when enough glowing ones pile up.</summary>
		public const double BigSize = 0.6;

		/// <summary>Drawn as they are (not glowing), particles at least this big hide the unit when enough pile up.</summary>
		public const double HugeSize = 1;

		/// <summary>How many layers of particles drawn as they are make a solid disc.</summary>
		public const double SolidLayers = 6;

		/// <summary>Whether a layer's particles pile up into a solid disc that hides the unit (ParticleCrowd; the first layer that does, else the first's): ParticleLayer.Crowd.</summary>
		public ParticleCrowd Crowd()
		{
			if (LayersKept)
			{
				return new ParticleCrowd();
			}
			foreach (ParticleLayer layer in Layers)
			{
				ParticleCrowd crowd = layer.Crowd();
				if (crowd.Hides)
				{
					return crowd;
				}
			}
			return First.Crowd();
		}

		/// <summary>The weakest of a colour's red, green and blue, from 0 to 1 ("#5CD65C": 0.36); 1 for one that can't be read.</summary>
		public static double WeakestChannel(string color)
		{
			string hex = (color ?? "").TrimStart('#');
			if (hex.Length < 6 || !int.TryParse(hex.Substring(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
			{
				return 1;
			}
			return Math.Min((rgb >> 16) & 255, Math.Min((rgb >> 8) & 255, rgb & 255)) / 255.0;
		}

		/// <summary>The starting points a new particle effect is made from (the last of several layers: a glow with sparks and smoke).</summary>
		public static readonly string[] Starts = { "sparkles", "embers", "smoke", "burst", "glow", "layered" };

		/// <summary>A copy.</summary>
		public ParticleDraft Clone()
		{
			ParticleDraft copy = (ParticleDraft)MemberwiseClone();
			copy.Kept = Kept.ToList();
			copy.Layers = Layers.Select(l => l.Clone()).ToList();
			return copy;
		}

		/// <summary>The file's text: where it shows, its sound, then (one layer) the layer's settings at the top, then the settings kept, then (several) "systems", as the game reads it.</summary>
		public string Text()
		{
			ArtJsonObject root = new ArtJsonObject();
			if (AttachPoint != LookDraft.DefaultAttachPoint && !string.IsNullOrEmpty(AttachPoint))
			{
				root.Set("attachPoint", AttachPoint);
			}
			if (Detached)
			{
				root.Set("detached", true);
			}
			if (!string.IsNullOrEmpty(Sound))
			{
				root.Set("soundId", Sound);
			}
			if (!Layered)
			{
				foreach (string key in First.Settings.Keys)
				{
					root.Set(key, First.Settings.Values[key]);
				}
			}
			foreach (KeyValuePair<string, string> kept in Kept)
			{
				if (root.Keys.Contains(kept.Key) || kept.Key == "systems" && !LayersKept)
				{
					continue;
				}
				try
				{
					root.Set(kept.Key, ArtJson.Parse(kept.Value));
				}
				catch (ArtJsonException)
				{
				}
			}
			if (Layered && !LayersKept)
			{
				root.Set("systems", Layers.Select(l => (object)l.Settings).ToList());
			}
			return ArtJson.Write(root);
		}

		/// <summary>A draft read from a file's settings: its effect settings, its layers ("systems", or the file's own system settings), what else it has kept as it is.</summary>
		public static ParticleDraft Read(string name, ArtJsonObject settings)
		{
			ParticleDraft draft = new ParticleDraft { Name = name, Layers = new List<ParticleLayer>() };
			bool layered = settings.Get("systems") != null;
			ParticleLayer flat = new ParticleLayer();
			foreach (string key in settings.Keys)
			{
				object value = settings.Values[key];
				switch (key)
				{
					case "attachPoint" when value is string point:
						draft.AttachPoint = point.TrimStart('#');
						continue;
					case "detached" when value is bool detached:
						draft.Detached = detached;
						continue;
					case "soundId" when value is string sound:
						draft.Sound = sound.Length == 0 ? null : sound;
						continue;
					case "systems" when value is List<object> systems && systems.Count > 0 && systems.All(s => s is ArtJsonObject):
						draft.Systems = true;
						draft.Layers = systems.Select(s => new ParticleLayer { Settings = (ArtJsonObject)ArtJson.Parse(ArtJson.Write(s)) }).ToList();
						continue;
					case "systems":
						draft.LayersKept = true;
						break;
				}
				if (layered || EffectKeys.Contains(key))
				{
					draft.Kept.Add(new KeyValuePair<string, string>(key, ArtJson.Write(value).TrimEnd('\n')));
				}
				else
				{
					flat.Settings.Set(key, value);
				}
			}
			if (draft.Layers.Count == 0)
			{
				draft.Layers.Add(flat);
			}
			return draft;
		}

		/// <summary>A number or [min, max] as a range; false for anything else (a curve), which is kept as it is.</summary>
		public static bool RangeOf(object value, out ParticleRange range)
		{
			range = default(ParticleRange);
			if (value is double number)
			{
				range = new ParticleRange(number, number);
				return true;
			}
			if (value is List<object> pair && pair.Count == 2 && pair[0] is double min && pair[1] is double max)
			{
				range = new ParticleRange(min, max);
				return true;
			}
			return false;
		}

		/// <summary>Its settings as text, a line per layer, for comparing and logs.</summary>
		public string Describe()
		{
			return "particles " + Name + " at " + AttachPoint + (Detached ? " detached" : "") + (Sound != null ? " sound " + Sound : "") + (Layered ? " layered" : "") + string.Concat(Layers.Select((l, i) => "\nlayer " + (i + 1) + ": " + l.Describe())) + string.Concat(Kept.Select(k => "\nkept " + k.Key));
		}
	}

	/// <summary>A variant of a game asset as Mod Studio edits it (docs/modding/variants.md): the effect or projectile it copies (its base: the game's or a mod's), what kind that is, and its changes: hue (degrees round the colour wheel), saturation and brightness, a tint, its size and its speed, and the sound it plays; the rest of its file (textures, sounds by name, particle multipliers, hidden parts, an attach point) kept as it is.</summary>
	public sealed class VariantDraft
	{
		/// <summary>Its name: its file's name, the name abilities use for it.</summary>
		public string Name = "";

		/// <summary>The asset it copies.</summary>
		public string Base = "";

		/// <summary>The base's kind ("effect", "projectile", "unit"), or null to have the game find it.</summary>
		public string Kind;

		/// <summary>The least turn Hue holds, in degrees; the most is 179 (a turn of 180° is the same as one of −180°).</summary>
		public const int LeastHue = -180;

		private int hue;

		/// <summary>Degrees to turn every colour by (95 turns the game's orange fire green), always from −180 up to but not 180: a turn set outside that goes round the colour wheel into it (200 is −160).</summary>
		public int Hue
		{
			get => hue;
			set => hue = RoundHue(value);
		}

		/// <summary>A turn of the colour wheel in degrees as the same turn from −180 up to but not 180.</summary>
		public static int RoundHue(int degrees)
		{
			return ((degrees - LeastHue) % 360 + 360) % 360 + LeastHue;
		}

		/// <summary>How strong its colours are (1 as they are, 0 grey).</summary>
		public double Saturation = 1;

		/// <summary>How bright it is (1 as it is, 0 black).</summary>
		public double Brightness = 1;

		/// <summary>A colour multiplying everything it draws, or null.</summary>
		public string Tint;

		/// <summary>Its size (1 as the base); its width alone when ScaleY is set.</summary>
		public double Scale = 1;

		/// <summary>Its height apart from its width (the file's "scale": [x, y]), or null when it keeps its shape (Scale both ways).</summary>
		public double? ScaleY;

		/// <summary>Sets its width and height (the same: one number, its shape kept; else stretched).</summary>
		public void SetScale(double width, double height)
		{
			Scale = width;
			ScaleY = Math.Abs(width - height) < 1e-6 ? (double?)null : height;
		}

		/// <summary>How fast it plays (1 as the base); a unit's variant has none.</summary>
		public double Speed = 1;

		/// <summary>A sound group in place of every sound it plays, or null.</summary>
		public string Sound;

		/// <summary>Settings it doesn't model, kept as their JSON text in the file's order.</summary>
		public List<KeyValuePair<string, string>> Kept = new List<KeyValuePair<string, string>>();

		/// <summary>A copy.</summary>
		public VariantDraft Clone()
		{
			VariantDraft copy = (VariantDraft)MemberwiseClone();
			copy.Kept = Kept.ToList();
			return copy;
		}

		/// <summary>The file's text: base and kind first, then only the changes made, then what is kept.</summary>
		public string Text()
		{
			ArtJsonObject root = new ArtJsonObject();
			root.Set("base", Base ?? "");
			if (!string.IsNullOrEmpty(Kind))
			{
				root.Set("kind", Kind);
			}
			if (Hue != 0)
			{
				root.Set("hue", (double)Hue);
			}
			if (Math.Abs(Saturation - 1) > 1e-6)
			{
				root.Set("saturation", Math.Round(Saturation, 2));
			}
			if (Math.Abs(Brightness - 1) > 1e-6)
			{
				root.Set("brightness", Math.Round(Brightness, 2));
			}
			if (!string.IsNullOrEmpty(Tint))
			{
				root.Set("tint", Tint);
			}
			if (ScaleY.HasValue && Math.Abs(ScaleY.Value - Scale) > 1e-6)
			{
				root.Set("scale", new List<object> { Math.Round(Scale, 2), Math.Round(ScaleY.Value, 2), 1.0 });
			}
			else if (Math.Abs(Scale - 1) > 1e-6)
			{
				root.Set("scale", Math.Round(Scale, 2));
			}
			if (Math.Abs(Speed - 1) > 1e-6 && Kind != "unit")
			{
				root.Set("speed", Math.Round(Speed, 2));
			}
			if (!string.IsNullOrEmpty(Sound))
			{
				root.Set("sound", Sound);
			}
			foreach (KeyValuePair<string, string> kept in Kept)
			{
				if (root.Keys.Contains(kept.Key))
				{
					continue;
				}
				try
				{
					root.Set(kept.Key, ArtJson.Parse(kept.Value));
				}
				catch (ArtJsonException)
				{
				}
			}
			return ArtJson.Write(root);
		}

		/// <summary>A draft read from a file's settings (a value it can't read is kept as it is).</summary>
		public static VariantDraft Read(string name, ArtJsonObject settings)
		{
			VariantDraft draft = new VariantDraft { Name = name };
			foreach (string key in settings.Keys)
			{
				object value = settings.Values[key];
				bool used = true;
				switch (key)
				{
					case "base" when value is string based:
						draft.Base = based;
						break;
					case "kind" when value is string kind:
						draft.Kind = kind;
						break;
					case "hue" when value is double hue:
						draft.Hue = (int)Math.Round(hue);
						break;
					case "saturation" when value is double saturation:
						draft.Saturation = saturation;
						break;
					case "brightness" when value is double brightness:
						draft.Brightness = brightness;
						break;
					case "tint" when value is string tint:
						draft.Tint = tint;
						break;
					case "scale" when value is double scale:
						draft.Scale = scale;
						break;
					case "scale" when value is List<object> sides && (sides.Count == 2 || sides.Count == 3 && sides[2] is double depth && (depth == 1 || depth == 0)) && sides[0] is double width && sides[1] is double height:
						draft.SetScale(width, height);
						break;
					case "speed" when value is double speed:
						draft.Speed = speed;
						break;
					case "sound" when value is string sound:
						draft.Sound = sound.Length == 0 ? null : sound;
						break;
					default:
						used = false;
						break;
				}
				if (!used)
				{
					draft.Kept.Add(new KeyValuePair<string, string>(key, ArtJson.Write(value).TrimEnd('\n')));
				}
			}
			return draft;
		}

		/// <summary>Its settings as text, for comparing and logs.</summary>
		public string Describe()
		{
			return "variant " + Name + " of " + Base + (Kind != null ? " (" + Kind + ")" : "") + " hue " + Hue + " saturation " + Saturation.ToString(CultureInfo.InvariantCulture) + " brightness " + Brightness.ToString(CultureInfo.InvariantCulture) + " tint " + (Tint ?? "none") + " scale " + Scale.ToString(CultureInfo.InvariantCulture) + (ScaleY.HasValue ? " by " + ScaleY.Value.ToString(CultureInfo.InvariantCulture) : "") + " speed " + Speed.ToString(CultureInfo.InvariantCulture) + " sound " + (Sound ?? "none") + string.Concat(Kept.Select(k => "\nkept " + k.Key));
		}
	}

	/// <summary>A mod's particle effects (particles/&lt;name&gt;.json, any folder under it, only the file name counts) and variants (variants/&lt;name&gt;.json) as files, exactly as the game reads them (docs/modding/particles.md, variants.md); written only when their text changed. The game plays them once its version reads these folders (GameLooks.GameReadsParticles).</summary>
	public static class ParticleFiles
	{
		/// <summary>The folder of a mod's particle effects.</summary>
		public const string ParticlesFolder = "particles";

		/// <summary>The folder of a mod's variants.</summary>
		public const string VariantsFolder = "variants";

		/// <summary>A mod's files of one of the two folders, by name (the first by path when two have one name), with their full paths.</summary>
		public static List<(string name, string path)> List(string modRoot, string folder)
		{
			string root = Path.Combine(Path.GetFullPath(modRoot), folder);
			List<(string, string)> found = new List<(string, string)>();
			if (!Directory.Exists(root))
			{
				return found;
			}
			foreach (string file in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
			{
				string name = Path.GetFileNameWithoutExtension(file);
				if (!found.Any(f => string.Equals(f.Item1, name, StringComparison.OrdinalIgnoreCase)))
				{
					found.Add((name, file));
				}
			}
			return found.OrderBy(f => f.Item1, StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>Where a mod's particle effect or variant of a name is (the file it has, else a new one at the folder's top).</summary>
		public static string PathOf(string modRoot, string folder, string name)
		{
			(string name, string path) found = List(modRoot, folder).FirstOrDefault(f => string.Equals(f.name, name, StringComparison.OrdinalIgnoreCase));
			return found.path ?? Path.Combine(Path.GetFullPath(modRoot), folder, name + ".json");
		}

		/// <summary>A mod's particle effect read from its file, or null when it has none of that name.</summary>
		public static ParticleDraft LoadParticles(string modRoot, string name)
		{
			ArtJsonObject settings = Settings(modRoot, ParticlesFolder, name, out string found);
			return settings == null ? null : ParticleDraft.Read(found, settings);
		}

		/// <summary>A mod's variant read from its file, or null when it has none of that name.</summary>
		public static VariantDraft LoadVariant(string modRoot, string name)
		{
			ArtJsonObject settings = Settings(modRoot, VariantsFolder, name, out string found);
			return settings == null ? null : VariantDraft.Read(found, settings);
		}

		private static ArtJsonObject Settings(string modRoot, string folder, string name, out string found)
		{
			(string name, string path) file = List(modRoot, folder).FirstOrDefault(f => string.Equals(f.name, name, StringComparison.OrdinalIgnoreCase));
			found = file.name;
			if (file.path == null)
			{
				return null;
			}
			try
			{
				return ArtJson.Parse(File.ReadAllText(file.path)) as ArtJsonObject ?? new ArtJsonObject();
			}
			catch (Exception exception) when (exception is IOException || exception is FormatException)
			{
				return new ArtJsonObject();
			}
		}

		/// <summary>Writes a particle effect's file (only when its text changed), its mod's gameApi raised when it says Sharp pixels (SharpPixels.NeedsApi), draws a shader of its bundles (BundleShaders.NeedsApi) or the building-block shader (BlockShaders.NeedsApi); its full path and whether it was written.</summary>
		public static (string path, bool written) Save(string modRoot, ParticleDraft draft)
		{
			string text = draft.Text();
			(string, bool) saved = Write(PathOf(modRoot, ParticlesFolder, Named(draft.Name)), text);
			if (SharpPixels.In(text))
			{
				SharpPixels.NeedsApi(modRoot);
			}
			if (BundleShaders.In(text))
			{
				BundleShaders.NeedsApi(modRoot);
			}
			if (BlockShaders.In(text))
			{
				BlockShaders.NeedsApi(modRoot);
			}
			return saved;
		}

		/// <summary>Writes a variant's file (only when its text changed); its full path and whether it was written.</summary>
		public static (string path, bool written) Save(string modRoot, VariantDraft draft)
		{
			return Write(PathOf(modRoot, VariantsFolder, Named(draft.Name)), draft.Text());
		}

		private static string Named(string name)
		{
			if (!LookFiles.ValidName(name))
			{
				throw new ArgumentException("a look's name is a letter, then letters, digits and _: \"" + name + "\"");
			}
			return name;
		}

		private static (string, bool) Write(string path, string text)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			return (path, FlipbookWriter.WriteIfChanged(path, Encoding.UTF8.GetBytes(text)));
		}

		/// <summary>Copies a picture into a mod's particles folder for a particle effect (named after it, kept when the same bytes are there, next to its file: under); the path the file names it by.</summary>
		public static string CopyTexture(string modRoot, string particleName, string picture, string under = "")
		{
			return CopyPicture(modRoot, particleName + "_texture", picture, under);
		}

		/// <summary>The folder a mod's particle effect's file is in, from the particles folder ("" at its top, else "arcanist/", '/' between folders): the game finds the file's pictures from there.</summary>
		public static string Under(string modRoot, string name)
		{
			string root = Path.Combine(Path.GetFullPath(modRoot), ParticlesFolder);
			string folder = Path.GetDirectoryName(Path.GetFullPath(PathOf(modRoot, ParticlesFolder, name)));
			return folder.Length > root.Length && folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? folder.Substring(root.Length + 1).Replace(Path.DirectorySeparatorChar, '/') + "/" : "";
		}

		/// <summary>Copies a picture into a mod's particles folder under a name (its extension kept for a JPEG, else .png; kept when the same bytes are there); the path the file names it by.</summary>
		public static string CopyPicture(string modRoot, string name, string picture, string under = "")
		{
			string ext = Path.GetExtension(picture).ToLowerInvariant();
			string relative = name + (ext == ".jpg" || ext == ".jpeg" ? ext : ".png");
			string target = Path.Combine(Path.GetFullPath(modRoot), ParticlesFolder, (under + relative).Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(Path.GetDirectoryName(target));
			FlipbookWriter.WriteIfChanged(target, File.ReadAllBytes(picture));
			return relative;
		}

		/// <summary>Copies pictures into a folder of a mod's particles folder (next to the effect's file: under) as frame_000.png onwards (the folder's other frames taken away); the paths the file names them by, in order.</summary>
		public static List<string> CopyFrames(string modRoot, string folder, IReadOnlyList<string> pictures, string under = "")
		{
			string target = Path.Combine(Path.GetFullPath(modRoot), ParticlesFolder, (under + folder).Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(target);
			List<string> relative = new List<string>();
			for (int i = 0; i < pictures.Count; i++)
			{
				string name = LookArt.FrameFile(i);
				FlipbookWriter.WriteIfChanged(Path.Combine(target, name), File.ReadAllBytes(pictures[i]));
				relative.Add(folder + "/" + name);
			}
			foreach (string old in Directory.GetFiles(target, "frame_*.png").Where(f => !relative.Contains(folder + "/" + Path.GetFileName(f))))
			{
				File.Delete(old);
			}
			return relative;
		}

		/// <summary>Our own bundle's particle pictures (the game's OwnBundle, Kenney's CC0 particle art), named in a particle file as they are when the game reads them by name (GameLooks.GameReadsBundlePictures).</summary>
		public static readonly string[] BundlePictures = { "fx-soft-light", "fx-star", "fx-spark", "fx-ring" };

		/// <summary>Every picture a particle effect's layers name (their pictures, sprite sheets' frames, trails' pictures, sub-emitters' own), as paths from the particles folder (a file in one of its folders, under, names them from there); our bundle's pictures left out.</summary>
		public static List<string> PicturesOf(ParticleDraft draft, string under = "")
		{
			List<string> pictures = new List<string>();
			void Add(ParticleLayer layer)
			{
				pictures.Add(layer.Texture);
				pictures.AddRange(layer.Frames);
				pictures.Add(layer.Text("trails.texture", null));
				if (layer.Raw("subEmitters") is List<object> subs)
				{
					foreach (ParticleSubEmitter sub in subs.Select(ParticleSubEmitter.Read).Where(s => s?.System != null))
					{
						Add(sub.System);
					}
				}
			}
			foreach (ParticleLayer layer in draft?.Layers ?? new List<ParticleLayer>())
			{
				Add(layer);
			}
			return pictures.Where(p => !string.IsNullOrEmpty(p) && !BundlePictures.Contains(p)).Select(p => under + p).Distinct().ToList();
		}

		/// <summary>The pictures in a mod's particles folder a particle effect can use, as paths from it, or for a file in one of its folders (under) those in that folder, as paths from there (the game finds a file's pictures from its own folder).</summary>
		public static List<string> Textures(string modRoot, string under = "")
		{
			string root = Path.Combine(Path.GetFullPath(modRoot), ParticlesFolder, under.Replace('/', Path.DirectorySeparatorChar)).TrimEnd(Path.DirectorySeparatorChar);
			if (!Directory.Exists(root))
			{
				return new List<string>();
			}
			return Directory.GetFiles(root, "*", SearchOption.AllDirectories).Where(LookFiles.IsFrame).Select(p => p.Substring(root.Length + 1).Replace(Path.DirectorySeparatorChar, '/')).OrderBy(p => p, StringComparer.Ordinal).ToList();
		}
	}
}
