using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>A burst of a particle system (emission.bursts): when, how many (a number or a pick between two), how many times and how often it comes again, and how likely it is.</summary>
	public sealed class ParticleBurst
	{
		/// <summary>When it comes, in seconds after the system starts.</summary>
		public double Time;

		/// <summary>How many particles.</summary>
		public ParticleRange Count = new ParticleRange(10, 10);

		/// <summary>How many times it comes (0: again and again).</summary>
		public int Cycles = 1;

		/// <summary>The seconds between its times.</summary>
		public double Interval = 0.01;

		/// <summary>How likely it is to come each time (0 to 1).</summary>
		public double Probability = 1;

		/// <summary>Whether the simple setting "burst" says it all (at once as it starts, once, always).</summary>
		public bool Simple => Time <= 1e-9 && Cycles == 1 && Math.Abs(Probability - 1) < 1e-9;

		/// <summary>A copy.</summary>
		public ParticleBurst Clone()
		{
			return (ParticleBurst)MemberwiseClone();
		}

		/// <summary>The burst as emission.bursts writes it (only what differs from the game's defaults besides its count).</summary>
		public ArtJsonObject Json()
		{
			ArtJsonObject o = new ArtJsonObject();
			if (Time > 1e-9)
			{
				o.Set("time", ParticleValue.Round(Time));
			}
			o.Set("count", Count.Json());
			if (Cycles != 1)
			{
				o.Set("cycles", (double)Cycles);
			}
			if (Cycles != 1 && Math.Abs(Interval - 0.01) > 1e-9)
			{
				o.Set("interval", ParticleValue.Round(Interval));
			}
			if (Math.Abs(Probability - 1) > 1e-9)
			{
				o.Set("probability", ParticleValue.Round(Probability));
			}
			return o;
		}

		/// <summary>A burst from emission.bursts' entry, or null when it isn't one Mod Studio reads.</summary>
		public static ParticleBurst Read(object json)
		{
			if (!(json is ArtJsonObject o) || !o.Keys.All(k => k == "time" || k == "count" || k == "cycles" || k == "interval" || k == "probability") || !ParticleDraft.RangeOf(o.Get("count"), out ParticleRange count))
			{
				return null;
			}
			ParticleBurst burst = new ParticleBurst { Count = count };
			if (o.Get("time") is double time)
			{
				burst.Time = time;
			}
			if (o.Get("cycles") is double cycles)
			{
				burst.Cycles = (int)Math.Round(cycles);
			}
			if (o.Get("interval") is double interval)
			{
				burst.Interval = interval;
			}
			if (o.Get("probability") is double probability)
			{
				burst.Probability = probability;
			}
			return burst;
		}
	}

	/// <summary>A sub-emitter of a particle system (subEmitters): more particles where each of its particles is born or dies, from another of the mod's particle effects (its first layer) or settings of their own, what they take from the particle they come from, and how likely.</summary>
	public sealed class ParticleSubEmitter
	{
		/// <summary>"birth" or "death".</summary>
		public string Type = "death";

		/// <summary>Another of the mod's particle effects by name, or null for settings of its own.</summary>
		public string Particles;

		/// <summary>Its own settings (a layer of its own), when Particles is null.</summary>
		public ParticleLayer System;

		/// <summary>What it takes from the particle it comes from: color, size, rotation, lifetime, duration, everything.</summary>
		public List<string> Inherit = new List<string>();

		/// <summary>How likely it is for each particle (0 to 1).</summary>
		public double Probability = 1;

		/// <summary>A copy.</summary>
		public ParticleSubEmitter Clone()
		{
			return new ParticleSubEmitter { Type = Type, Particles = Particles, System = System?.Clone(), Inherit = Inherit.ToList(), Probability = Probability };
		}

		/// <summary>The sub-emitter as subEmitters writes it.</summary>
		public ArtJsonObject Json()
		{
			ArtJsonObject o = new ArtJsonObject();
			o.Set("type", Type);
			if (Particles != null)
			{
				o.Set("particles", Particles);
			}
			else
			{
				o.Set("system", (System ?? new ParticleLayer()).Settings);
			}
			if (Inherit.Count > 0)
			{
				o.Set("inherit", Inherit.Select(i => (object)i).ToList());
			}
			if (Math.Abs(Probability - 1) > 1e-9)
			{
				o.Set("probability", ParticleValue.Round(Probability));
			}
			return o;
		}

		/// <summary>A sub-emitter from its entry, or null when it isn't one Mod Studio reads.</summary>
		public static ParticleSubEmitter Read(object json)
		{
			if (!(json is ArtJsonObject o) || !o.Keys.All(k => k == "type" || k == "particles" || k == "system" || k == "inherit" || k == "probability"))
			{
				return null;
			}
			ParticleSubEmitter sub = new ParticleSubEmitter();
			if (o.Get("type") is string type)
			{
				sub.Type = type;
			}
			sub.Particles = o.Get("particles") as string;
			if (o.Get("system") is ArtJsonObject system)
			{
				sub.System = new ParticleLayer { Settings = Copy(system) };
			}
			if (sub.Particles == null && sub.System == null)
			{
				return null;
			}
			if (o.Get("inherit") is List<object> inherit)
			{
				sub.Inherit = inherit.OfType<string>().ToList();
			}
			if (o.Get("probability") is double probability)
			{
				sub.Probability = probability;
			}
			return sub;
		}

		private static ArtJsonObject Copy(ArtJsonObject o)
		{
			return (ArtJsonObject)ArtJson.Parse(ArtJson.Write(o));
		}
	}

	/// <summary>One layer of a particle effect: one particle system's settings exactly as its file has them (simple settings and Unity's modules by name, docs/modding/particles.md, in the file's order), read and changed through paths ("main.startLifetime", "sizeOverLifetime.size") whichever way the file writes them: a simple setting standing for a module's ("lifetime" for main.startLifetime, "fade" for colorOverLifetime, "burst" for emission.bursts) is used where the file has it or no module of it, so a simple file stays simple and the game never finds the two set at once. What it doesn't model stays as it is.</summary>
	public sealed class ParticleLayer
	{
		/// <summary>The system's settings as the file has them.</summary>
		public ArtJsonObject Settings = new ArtJsonObject();

		/// <summary>The simple settings and the module setting each stands for (the game's ParticleFormat.SimpleStandsFor, burst and fade aside).</summary>
		public static readonly IReadOnlyDictionary<string, string> SimpleFor = new Dictionary<string, string>
		{
			{ "renderer.texture", "texture" },
			{ "main.startColor", "color" },
			{ "emission.rateOverTime", "rate" },
			{ "main.startLifetime", "lifetime" },
			{ "main.startSpeed", "speed" },
			{ "main.startSize", "size" },
			{ "main.duration", "duration" },
			{ "main.looping", "loop" },
			{ "main.gravityModifier", "gravity" },
			{ "renderer.blend", "blend" },
			{ "renderer.sortingOrder", "sortingOrder" }
		};

		/// <summary>The modules whose being there changes nothing (their settings the game's defaults when left out), so one left empty is taken out; any other is on while it is there.</summary>
		public static readonly string[] Plain = { "main", "emission", "renderer", "shape" };

		/// <summary>The gradient "fade": true stands for: white all along, from opaque to clear.</summary>
		public static ParticleGradient FadeGradient => ParticleGradient.Of(new[] { (0.0, "#FFFFFF"), (1.0, "#FFFFFF") }, new[] { (0.0, 1.0), (1.0, 0.0) });

		/// <summary>A copy.</summary>
		public ParticleLayer Clone()
		{
			return new ParticleLayer { Settings = (ArtJsonObject)ArtJson.Parse(ArtJson.Write(Settings)) };
		}

		/// <summary>Its name (the system's "name"), or null.</summary>
		public string Name
		{
			get => Settings.Get("name") as string;
			set
			{
				if (string.IsNullOrWhiteSpace(value))
				{
					Settings.Remove("name");
				}
				else
				{
					Settings.Set("name", value.Trim());
				}
			}
		}

		/// <summary>The value at a path ("rate", "main.startLifetime", "shape.radius"), from its simple setting or its module, or null when the file sets none.</summary>
		public object Raw(string path)
		{
			if (path == "colorOverLifetime.color" && Settings.Get("fade") is bool fade && fade && !(Settings.Get("colorOverLifetime") is ArtJsonObject))
			{
				return FadeGradient.Json();
			}
			if (SimpleFor.TryGetValue(path, out string simple) && Settings.Keys.Contains(simple))
			{
				return Settings.Get(simple);
			}
			int dot = path.IndexOf('.');
			if (dot < 0)
			{
				return Settings.Get(path);
			}
			return (Settings.Get(path.Substring(0, dot)) as ArtJsonObject)?.Get(path.Substring(dot + 1));
		}

		/// <summary>Sets the value at a path (null takes it out, and a plain module left empty with it: Plain): where the file has it already, else as its simple setting when it has one, else in its module.</summary>
		public void SetRaw(string path, object value)
		{
			int dot = path.IndexOf('.');
			if (dot < 0)
			{
				SetTop(path, value);
				return;
			}
			string module = path.Substring(0, dot);
			string key = path.Substring(dot + 1);
			if (module == "colorOverLifetime" && key == "color" && Settings.Keys.Contains("fade"))
			{
				Settings.Remove("fade");
			}
			ArtJsonObject child = Settings.Get(module) as ArtJsonObject;
			if (SimpleFor.TryGetValue(path, out string simple) && (Settings.Keys.Contains(simple) || child == null || !child.Keys.Contains(key)))
			{
				if (child != null && child.Keys.Contains(key))
				{
					child.Remove(key);
				}
				SetTop(simple, value);
				if (child != null && child.Keys.Count == 0 && Plain.Contains(module))
				{
					Settings.Remove(module);
				}
				return;
			}
			if (value == null)
			{
				if (child != null && child.Keys.Contains(key))
				{
					child.Remove(key);
					if (child.Keys.Count == 0 && Plain.Contains(module))
					{
						Settings.Remove(module);
					}
				}
				return;
			}
			if (child == null)
			{
				child = new ArtJsonObject();
				Settings.Set(module, child);
			}
			child.Set(key, value);
		}

		private void SetTop(string key, object value)
		{
			if (value == null)
			{
				Settings.Remove(key);
			}
			else
			{
				Settings.Set(key, value);
			}
		}

		/// <summary>Whether a module is on: the file sets it (and not "enabled": false), or a simple setting standing for it ("fade" for colorOverLifetime, "burst" for emission).</summary>
		public bool Has(string module)
		{
			if (module == "colorOverLifetime" && Settings.Get("fade") is bool fade && fade)
			{
				return true;
			}
			return Settings.Get(module) is ArtJsonObject o && !(o.Get("enabled") is bool enabled && !enabled) || module == "subEmitters" && Settings.Get(module) is List<object> list && list.Count > 0;
		}

		/// <summary>Turns a module off (taken out of the file, with a simple setting standing for it) or on (an empty one, its settings the game's defaults, unless it is on already).</summary>
		public void SetOn(string module, bool on)
		{
			if (!on)
			{
				Settings.Remove(module);
				if (module == "colorOverLifetime")
				{
					Settings.Remove("fade");
				}
				return;
			}
			if (Has(module))
			{
				return;
			}
			if (Settings.Get(module) is ArtJsonObject off)
			{
				off.Remove("enabled");
				return;
			}
			Settings.Set(module, new ArtJsonObject());
		}

		/// <summary>The value at a path as a value that varies, or null when the file sets none (or one Mod Studio doesn't read).</summary>
		public ParticleValue Value(string path)
		{
			return ParticleValue.Read(Raw(path));
		}

		/// <summary>Sets the value at a path to a value that varies (null takes it out).</summary>
		public void SetValue(string path, ParticleValue value)
		{
			SetRaw(path, value?.Json());
		}

		/// <summary>The colour at a path, or null when the file sets none (or one Mod Studio doesn't read).</summary>
		public ParticleColour Colour(string path)
		{
			return ParticleColour.Read(Raw(path));
		}

		/// <summary>Sets the colour at a path (null takes it out).</summary>
		public void SetColour(string path, ParticleColour colour)
		{
			SetRaw(path, colour?.Json());
		}

		/// <summary>The number at a path, or fallback when the file sets none.</summary>
		public double Number(string path, double fallback)
		{
			return Raw(path) is double number ? number : fallback;
		}

		/// <summary>The switch at a path, or fallback when the file sets none.</summary>
		public bool Flag(string path, bool fallback)
		{
			return Raw(path) is bool flag ? flag : fallback;
		}

		/// <summary>The words at a path, or fallback when the file sets none.</summary>
		public string Text(string path, string fallback)
		{
			return Raw(path) is string text ? text : fallback;
		}

		/// <summary>The vector at a path ([x, y] or [x, y, z]; a number for all of them), or null.</summary>
		public double[] Vector(string path)
		{
			object raw = Raw(path);
			if (raw is double one)
			{
				return new[] { one, one, one };
			}
			if (raw is List<object> list && (list.Count == 2 || list.Count == 3) && list.All(v => v is double))
			{
				return list.Cast<double>().ToArray();
			}
			return null;
		}

		/// <summary>Sets the vector at a path (null takes it out).</summary>
		public void SetVector(string path, double[] vector)
		{
			SetRaw(path, vector?.Select(v => (object)ParticleValue.Round(v)).ToList());
		}

		/// <summary>Its picture (renderer.texture): a path from the particles folder, one of our bundle's pictures by name, or null for the game's soft dot.</summary>
		public string Texture
		{
			get => Text("renderer.texture", null);
			set => SetRaw("renderer.texture", string.IsNullOrEmpty(value) ? null : value);
		}

		/// <summary>The colour each particle starts with, as one colour (the first of a pick, or of a gradient).</summary>
		public string Color
		{
			get
			{
				ParticleColour colour = Colour("main.startColor");
				if (colour == null)
				{
					return "#ffffff";
				}
				if (colour.HasGradient && colour.Gradient != null && colour.Gradient.Colours.Count > 0)
				{
					return colour.Gradient.Colours[0].Colour;
				}
				return colour.First;
			}
			set => SetColour("main.startColor", ParticleColour.Plain(value));
		}

		/// <summary>Whether each particle fades out over its life: "fade", or a colour over its life ending clear.</summary>
		public bool Fade
		{
			get
			{
				if (Settings.Get("fade") is bool fade && fade)
				{
					return true;
				}
				ParticleColour over = Has("colorOverLifetime") ? Colour("colorOverLifetime.color") : null;
				return over != null && over.HasGradient && over.Gradient.AlphasNow().Count > 1 && over.Gradient.AlphasNow().Last().Value < 0.05 && over.Gradient.AlphasNow().First().Value > 0.5;
			}
			set
			{
				if (value == Fade)
				{
					return;
				}
				if (!Has("colorOverLifetime") || !(Colour("colorOverLifetime.color") is ParticleColour over) || !over.HasGradient)
				{
					Settings.Remove("colorOverLifetime");
					if (value)
					{
						Settings.Set("fade", true);
					}
					else
					{
						Settings.Remove("fade");
					}
					return;
				}
				ParticleGradient gradient = over.Gradient.Clone();
				List<ParticleKey> alphas = gradient.AlphasNow().ToList();
				gradient.Alphas = value ? new List<ParticleKey> { new ParticleKey(0, alphas.Count > 0 ? Math.Max(alphas[0].Value, 0.5) : 1), new ParticleKey(1, 0) } : alphas.Select(a => new ParticleKey(a.Time, 1)).ToList();
				SetColour("colorOverLifetime.color", ParticleColour.Over(gradient));
			}
		}

		/// <summary>The bursts it makes (emission.bursts, or the simple "burst": one as it starts).</summary>
		public List<ParticleBurst> Bursts
		{
			get
			{
				if (Settings.Get("burst") is object simple && ParticleDraft.RangeOf(simple, out ParticleRange count))
				{
					return new List<ParticleBurst> { new ParticleBurst { Count = count } };
				}
				if (Raw("emission.bursts") is List<object> list)
				{
					return list.Select(ParticleBurst.Read).Where(b => b != null).ToList();
				}
				return new List<ParticleBurst>();
			}
			set
			{
				List<ParticleBurst> bursts = value ?? new List<ParticleBurst>();
				bool simpleNow = Settings.Keys.Contains("burst");
				bool moduleNow = Raw("emission.bursts") != null;
				Settings.Remove("burst");
				if (moduleNow)
				{
					SetRaw("emission.bursts", null);
				}
				if (bursts.Count == 0)
				{
					return;
				}
				if (bursts.Count == 1 && bursts[0].Simple && (simpleNow || !moduleNow))
				{
					Settings.Set("burst", bursts[0].Count.Json());
					return;
				}
				ArtJsonObject emission = Settings.Get("emission") as ArtJsonObject;
				if (emission == null)
				{
					emission = new ArtJsonObject();
					Settings.Set("emission", emission);
				}
				emission.Set("bursts", bursts.Select(b => (object)b.Json()).ToList());
			}
		}

		/// <summary>Particles all at once as it starts: the first burst's most (0: none).</summary>
		public int Burst
		{
			get
			{
				List<ParticleBurst> bursts = Bursts;
				return bursts.Count == 0 ? 0 : (int)Math.Round(bursts[0].Count.Max);
			}
			set
			{
				List<ParticleBurst> bursts = Bursts;
				if (value <= 0)
				{
					Bursts = bursts.Skip(1).ToList();
					return;
				}
				if (bursts.Count == 0)
				{
					bursts.Add(new ParticleBurst());
				}
				bursts[0].Count = new ParticleRange(value, value);
				Bursts = bursts;
			}
		}

		/// <summary>Particles a second (its most, for one that varies; the game's 20, or 0 with a burst, when unset).</summary>
		public double Rate
		{
			get => Value("emission.rateOverTime")?.Range.Max ?? (Bursts.Count > 0 ? 0 : 20);
			set => SetValue("emission.rateOverTime", ParticleValue.Number(value));
		}

		/// <summary>How long each particle lives, in seconds (the game's 1 when unset).</summary>
		public ParticleRange Lifetime
		{
			get => Value("main.startLifetime")?.Range ?? new ParticleRange(1, 1);
			set => SetValue("main.startLifetime", ParticleValue.Of(value));
		}

		/// <summary>How fast each particle leaves (the game's 1 when unset).</summary>
		public ParticleRange Speed
		{
			get => Value("main.startSpeed")?.Range ?? new ParticleRange(1, 1);
			set => SetValue("main.startSpeed", ParticleValue.Of(value));
		}

		/// <summary>Each particle's size as it starts (the game's 0.3 when unset).</summary>
		public ParticleRange Size
		{
			get => Value("main.startSize")?.Range ?? new ParticleRange(0.3, 0.3);
			set => SetValue("main.startSize", ParticleValue.Of(value));
		}

		/// <summary>The shape particles leave from (the game's circle when unset); a shape without a cone's angle (HasAngle) takes the angle out, so the file holds none the screen doesn't show.</summary>
		public string Shape
		{
			get => Text("shape.type", "circle");
			set
			{
				SetRaw("shape.type", value);
				if (!HasAngle(value))
				{
					SetRaw("shape.angle", null);
				}
			}
		}

		/// <summary>Whether a shape has a cone's angle (a cone, or a cone's volume).</summary>
		public static bool HasAngle(string shape)
		{
			return shape == "cone" || shape == "coneVolume";
		}

		/// <summary>The shape's radius (the game's 0.1 when unset).</summary>
		public double Radius
		{
			get => Number("shape.radius", 0.1);
			set => SetRaw("shape.radius", ParticleValue.Round(value));
		}

		/// <summary>A cone's angle, in degrees (the game's 25 when unset).</summary>
		public double Angle
		{
			get => Number("shape.angle", 25);
			set => SetRaw("shape.angle", ParticleValue.Round(value));
		}

		/// <summary>How long it makes particles, in seconds (the game's 1 when unset).</summary>
		public double Duration
		{
			get => Number("main.duration", 1);
			set => SetRaw("main.duration", ParticleValue.Round(value));
		}

		/// <summary>Whether it makes particles again and again until the effect is taken off.</summary>
		public bool Loop
		{
			get => Flag("main.looping", false);
			set => SetRaw("main.looping", value ? (object)true : null);
		}

		/// <summary>How much gravity pulls its particles down (its most, for one that varies).</summary>
		public double Gravity
		{
			get => Value("main.gravityModifier")?.Range.Max ?? 0;
			set => SetValue("main.gravityModifier", Math.Abs(value) < 1e-9 ? null : ParticleValue.Number(value));
		}

		/// <summary>How its particles are drawn over what is behind (the game's alpha when unset).</summary>
		public string Blend
		{
			get => Text("renderer.blend", "alpha");
			set => SetRaw("renderer.blend", value);
		}

		/// <summary>Its frames' layout in its picture, [columns, rows] (textureSheetAnimation.tiles; [1, 1] when unset), or the count of its own frames' pictures laid side by side ("frames").</summary>
		public (int columns, int rows) Tiles
		{
			get
			{
				List<string> frames = Frames;
				if (frames.Count > 0)
				{
					return (frames.Count, 1);
				}
				double[] tiles = Vector("textureSheetAnimation.tiles");
				return tiles == null ? (1, 1) : ((int)Math.Round(tiles[0]), (int)Math.Round(tiles[1]));
			}
		}

		/// <summary>Its sprite sheet's own frames' pictures (textureSheetAnimation.frames), paths from the particles folder; none when its frames are tiles of one picture.</summary>
		public List<string> Frames => Raw("textureSheetAnimation.frames") is List<object> list ? list.OfType<string>().ToList() : new List<string>();

		/// <summary>How many frames its sprite sheet plays (a single row's for one that plays a row).</summary>
		public int FrameCount
		{
			get
			{
				(int columns, int rows) = Tiles;
				return Text("textureSheetAnimation.animation", "wholeSheet") == "singleRow" ? columns : columns * rows;
			}
		}

		/// <summary>Whether its particles pile up into a solid disc bigger than the unit they show on (ParticleCrowd): how many show at once (a burst, or a rate over a life) and how many of those overlap its middle (their size against how far they spread), added up as its blend draws them: glowing ones turn white where their colour's weakest channel adds past full, big ones drawn as they are turn solid past ParticleDraft.SolidLayers; darkening ones never.</summary>
		public ParticleCrowd Crowd()
		{
			ParticleCrowd crowd = new ParticleCrowd();
			string blend = Blend;
			ParticleRange size = Size;
			crowd.White = blend == "additive";
			if (blend == "multiply" || size.Max < (crowd.White ? ParticleDraft.BigSize : ParticleDraft.HugeSize))
			{
				return crowd;
			}
			ParticleRange life = Lifetime;
			int burst = Burst;
			double atOnce = burst > 0 ? burst : Rate * Math.Min(life.Max, Loop ? life.Max : Math.Max(Duration, 0.01));
			double half = size.Max / 2;
			double spread = Radius + Speed.Max * life.Max * 0.5;
			double overlap = Math.Min(1, Math.Pow(half / Math.Max(half, spread), 2));
			double limit = crowd.White ? 1 / Math.Max(0.05, ParticleDraft.WeakestChannel(Color)) : ParticleDraft.SolidLayers;
			crowd.Hides = atOnce * overlap >= limit;
			if (crowd.Hides)
			{
				int fewer = (int)Math.Floor((limit - 0.01) / Math.Max(0.0001, overlap));
				crowd.Fewer = fewer >= 1 && fewer < Math.Ceiling(atOnce) ? fewer : 0;
				crowd.Smaller = Math.Round((crowd.White ? ParticleDraft.BigSize : ParticleDraft.HugeSize) - 0.1, 2);
			}
			return crowd;
		}

		/// <summary>Its settings on one line, for comparing and logs.</summary>
		public string Describe()
		{
			return ArtJson.Write(Settings).Replace("\n", " ").Replace("  ", " ").Trim();
		}
	}
}
