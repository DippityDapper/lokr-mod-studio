using System.Collections.Generic;
using System.Linq;

namespace Lokr.Studio.Effects
{
	/// <summary>What a particle setting holds, so the effects screen knows its control: a value that varies (a number, a pick between two or a curve), a colour that varies, a number, a whole number, a switch, one of a few choices, a vector, a name typed.</summary>
	public enum ParticleSettingKind
	{
		Value,
		Colour,
		Number,
		Whole,
		Flag,
		Choice,
		Vector,
		Name
	}

	/// <summary>One setting of a particle system the effects screen has a control for: its path in the file ("main.startRotation"), its kind, the game's default (as its reader sets it, ParticleFormat), the least and most it takes, and its choices; its words are ParticleWords.Setting's.</summary>
	public sealed class ParticleSetting
	{
		/// <summary>Its path: module.key (or a system's own key).</summary>
		public string Path;

		/// <summary>What it holds.</summary>
		public ParticleSettingKind Kind;

		/// <summary>The game's value when the file sets none (a double, bool or string), or null.</summary>
		public object Default;

		/// <summary>The least it takes.</summary>
		public double Least = -100000;

		/// <summary>The most it takes.</summary>
		public double Most = 100000;

		/// <summary>Whether a Value takes only a number or a pick between two (no curve: the game's reader reads it once).</summary>
		public bool Constant;

		/// <summary>The choices a Choice takes, as the file writes them.</summary>
		public string[] Choices = new string[0];

		/// <summary>Its module ("main"), or "" for a system's own key.</summary>
		public string Module => Path.Contains(".") ? Path.Substring(0, Path.IndexOf('.')) : "";

		/// <summary>Its key in its module.</summary>
		public string Key => Path.Contains(".") ? Path.Substring(Path.IndexOf('.') + 1) : Path;
	}

	/// <summary>The particle systems' settings the effects screen has a control for, module by module, as the game's particle reader takes them (docs/modding/particles.md, "Unity's modules"; ParticleFormat): every one is a row of its module's part on the screen, so a layer can be made all from the screen. Bursts, sub-emitters and a sprite sheet's own frames are lists with controls of their own (ParticleBurst, ParticleSubEmitter, EffectsSession.UseFrames).</summary>
	public static class ParticleModules
	{
		/// <summary>The modules in the order the screen shows them, with their words keys ("effects.module.&lt;module&gt;.title" and ".about").</summary>
		public static readonly string[] Order = { "main", "emission", "shape", "colorOverLifetime", "sizeOverLifetime", "rotationOverLifetime", "limitVelocityOverLifetime", "velocityOverLifetime", "forceOverLifetime", "noise", "textureSheetAnimation", "trails", "subEmitters", "renderer", "colorBySpeed", "sizeBySpeed", "rotationBySpeed", "inheritVelocity" };

		private static ParticleSetting Value(string path, double least = -100000, double most = 100000, object fallback = null)
		{
			return new ParticleSetting { Path = path, Kind = ParticleSettingKind.Value, Least = least, Most = most, Default = fallback };
		}

		private static ParticleSetting Number(string path, double least, double most, object fallback)
		{
			return new ParticleSetting { Path = path, Kind = ParticleSettingKind.Number, Least = least, Most = most, Default = fallback };
		}

		private static ParticleSetting Whole(string path, double least, double most, object fallback)
		{
			return new ParticleSetting { Path = path, Kind = ParticleSettingKind.Whole, Least = least, Most = most, Default = fallback };
		}

		private static ParticleSetting Flag(string path, bool fallback)
		{
			return new ParticleSetting { Path = path, Kind = ParticleSettingKind.Flag, Default = fallback };
		}

		private static ParticleSetting Choice(string path, params string[] choices)
		{
			return new ParticleSetting { Path = path, Kind = ParticleSettingKind.Choice, Choices = choices, Default = choices[0] };
		}

		private static ParticleSetting Colour(string path)
		{
			return new ParticleSetting { Path = path, Kind = ParticleSettingKind.Colour, Default = "#FFFFFF" };
		}

		private static ParticleSetting Vector(string path)
		{
			return new ParticleSetting { Path = path, Kind = ParticleSettingKind.Vector };
		}

		private static ParticleSetting Name(string path)
		{
			return new ParticleSetting { Path = path, Kind = ParticleSettingKind.Name };
		}

		/// <summary>Every setting with a control, in the screen's order.</summary>
		public static readonly IReadOnlyList<ParticleSetting> All = new List<ParticleSetting>
		{
			Vector("position"),
			Number("rotation", -360, 360, 0.0),
			Vector("scale"),
			Number("main.duration", 0.05, 100000, 1.0),
			Flag("main.looping", false),
			Flag("main.prewarm", false),
			new ParticleSetting { Path = "main.startDelay", Kind = ParticleSettingKind.Value, Least = 0, Most = 100000, Default = 0.0, Constant = true },
			Value("main.startLifetime", 0.001, 100000, 1.0),
			Value("main.startSpeed", -100000, 100000, 1.0),
			Value("main.startSize", 0, 100000, 0.3),
			Value("main.startSizeX", 0, 100000, 0.3),
			Value("main.startSizeY", 0, 100000, 0.3),
			Value("main.startSizeZ", 0, 100000, 0.3),
			Value("main.startRotation", -100000, 100000, 0.0),
			Number("main.flipRotation", 0, 1, 0.0),
			Colour("main.startColor"),
			Value("main.gravityModifier", -100000, 100000, 0.0),
			Choice("main.simulationSpace", "local", "world"),
			Number("main.simulationSpeed", 0, 100, 1.0),
			Choice("main.scalingMode", "hierarchy", "local", "shape"),
			Whole("main.maxParticles", 0, 10000, 1000.0),
			Flag("emission.enabled", true),
			Value("emission.rateOverTime", 0, 100000, 20.0),
			Value("emission.rateOverDistance", 0, 100000, 0.0),
			Flag("shape.enabled", true),
			Choice("shape.type", "circle", "cone", "coneVolume", "sphere", "hemisphere", "box", "boxShell", "boxEdge", "edge", "donut", "rectangle"),
			Number("shape.radius", 0.0001, 100000, 0.1),
			Number("shape.radiusThickness", 0, 1, 1.0),
			Number("shape.angle", 0, 90, 25.0),
			Number("shape.arc", 0, 360, 360.0),
			Choice("shape.arcMode", "random", "loop", "pingPong", "burstSpread"),
			Number("shape.arcSpread", 0, 1, 0.0),
			Value("shape.arcSpeed", -100000, 100000, 1.0),
			Number("shape.length", 0, 100000, 5.0),
			Vector("shape.boxThickness"),
			Number("shape.donutRadius", 0.0001, 100000, 0.2),
			Vector("shape.position"),
			Vector("shape.rotation"),
			Vector("shape.scale"),
			Flag("shape.alignToDirection", false),
			Number("shape.randomDirection", 0, 1, 0.0),
			Number("shape.sphericalDirection", 0, 1, 0.0),
			Number("shape.randomPosition", 0, 100000, 0.0),
			Flag("colorOverLifetime.enabled", true),
			Colour("colorOverLifetime.color"),
			Flag("sizeOverLifetime.enabled", true),
			Value("sizeOverLifetime.size", 0, 100000, 1.0),
			Value("sizeOverLifetime.x", 0, 100000, 1.0),
			Value("sizeOverLifetime.y", 0, 100000, 1.0),
			Value("sizeOverLifetime.z", 0, 100000, 1.0),
			Flag("rotationOverLifetime.enabled", true),
			Value("rotationOverLifetime.angularVelocity", -100000, 100000, 45.0),
			Flag("limitVelocityOverLifetime.enabled", true),
			Value("limitVelocityOverLifetime.limit", 0, 100000, 1.0),
			Value("limitVelocityOverLifetime.x", 0, 100000, 1.0),
			Value("limitVelocityOverLifetime.y", 0, 100000, 1.0),
			Value("limitVelocityOverLifetime.z", 0, 100000, 1.0),
			Number("limitVelocityOverLifetime.dampen", 0, 1, 0.0),
			Value("limitVelocityOverLifetime.drag", 0, 100000, 0.0),
			Flag("limitVelocityOverLifetime.multiplyDragByParticleSize", true),
			Flag("limitVelocityOverLifetime.multiplyDragByParticleVelocity", true),
			Choice("limitVelocityOverLifetime.space", "local", "world"),
			Flag("velocityOverLifetime.enabled", true),
			Value("velocityOverLifetime.x", -100000, 100000, 0.0),
			Value("velocityOverLifetime.y", -100000, 100000, 0.0),
			Value("velocityOverLifetime.z", -100000, 100000, 0.0),
			Choice("velocityOverLifetime.space", "local", "world"),
			Value("velocityOverLifetime.orbitalX", -100000, 100000, 0.0),
			Value("velocityOverLifetime.orbitalY", -100000, 100000, 0.0),
			Value("velocityOverLifetime.orbitalZ", -100000, 100000, 0.0),
			Vector("velocityOverLifetime.orbitalOffset"),
			Value("velocityOverLifetime.radial", -100000, 100000, 0.0),
			Value("velocityOverLifetime.speedModifier", -100000, 100000, 1.0),
			Flag("forceOverLifetime.enabled", true),
			Value("forceOverLifetime.x", -100000, 100000, 0.0),
			Value("forceOverLifetime.y", -100000, 100000, 0.0),
			Value("forceOverLifetime.z", -100000, 100000, 0.0),
			Choice("forceOverLifetime.space", "local", "world"),
			Flag("forceOverLifetime.randomized", false),
			Flag("noise.enabled", true),
			Value("noise.strength", -100000, 100000, 1.0),
			Number("noise.frequency", 0.0001, 100000, 0.5),
			Value("noise.scrollSpeed", -100000, 100000, 0.0),
			Flag("noise.damping", true),
			Whole("noise.octaves", 1, 4, 1.0),
			Number("noise.octaveMultiplier", 0, 1, 0.5),
			Number("noise.octaveScale", 1, 4, 2.0),
			Choice("noise.quality", "high", "medium", "low"),
			Value("noise.positionAmount", -100000, 100000, 1.0),
			Value("noise.rotationAmount", -100000, 100000, 0.0),
			Value("noise.sizeAmount", -100000, 100000, 0.0),
			Flag("textureSheetAnimation.enabled", true),
			Vector("textureSheetAnimation.tiles"),
			Choice("textureSheetAnimation.animation", "wholeSheet", "singleRow"),
			Whole("textureSheetAnimation.row", 0, 63, 0.0),
			Flag("textureSheetAnimation.randomRow", false),
			Value("textureSheetAnimation.frameOverTime", 0, 4096, null),
			new ParticleSetting { Path = "textureSheetAnimation.startFrame", Kind = ParticleSettingKind.Value, Least = 0, Most = 4096, Default = 0.0, Constant = true },
			Whole("textureSheetAnimation.cycles", 1, 1000, 1.0),
			Number("textureSheetAnimation.fps", 0.01, 1000, 12.0),
			Flag("trails.enabled", true),
			Choice("trails.mode", "particles", "ribbon"),
			Number("trails.ratio", 0, 1, 1.0),
			Value("trails.lifetime", 0, 1, 1.0),
			Number("trails.minVertexDistance", 0, 100000, 0.05),
			Flag("trails.worldSpace", false),
			Flag("trails.dieWithParticles", true),
			Choice("trails.textureMode", "stretch", "tile", "distributePerSegment", "repeatPerSegment"),
			Flag("trails.sizeAffectsWidth", true),
			Flag("trails.sizeAffectsLifetime", false),
			Flag("trails.inheritParticleColor", true),
			Colour("trails.colorOverLifetime"),
			Value("trails.widthOverTrail", 0, 100000, 1.0),
			Colour("trails.colorOverTrail"),
			Whole("trails.ribbonCount", 1, 100, 1.0),
			Name("trails.texture"),
			Choice("trails.blend", "alpha", "additive", "multiply", "premultiplied"),
			Name("renderer.texture"),
			Choice("renderer.blend", "alpha", "additive", "multiply", "premultiplied"),
			Name("renderer.shader"),
			Choice("renderer.mode", "billboard", "stretched", "horizontal", "vertical"),
			Number("renderer.lengthScale", -100000, 100000, 2.0),
			Number("renderer.velocityScale", -100000, 100000, 0.0),
			Number("renderer.cameraVelocityScale", -100000, 100000, 0.0),
			Whole("renderer.sortingOrder", -32768, 32767, 20.0),
			Name("renderer.sortingLayer"),
			Choice("renderer.sortMode", "none", "distance", "oldestFirst", "youngestFirst"),
			Number("renderer.minParticleSize", 0, 1, 0.0),
			Number("renderer.maxParticleSize", 0, 10, 0.5),
			Vector("renderer.pivot"),
			Vector("renderer.flip"),
			Choice("renderer.alignment", "view", "world", "local", "facing", "velocity"),
			Flag("colorBySpeed.enabled", true),
			Colour("colorBySpeed.color"),
			Vector("colorBySpeed.range"),
			Flag("sizeBySpeed.enabled", true),
			Value("sizeBySpeed.size", 0, 100000, 1.0),
			Value("sizeBySpeed.x", 0, 100000, 1.0),
			Value("sizeBySpeed.y", 0, 100000, 1.0),
			Value("sizeBySpeed.z", 0, 100000, 1.0),
			Vector("sizeBySpeed.range"),
			Flag("rotationBySpeed.enabled", true),
			Value("rotationBySpeed.angularVelocity", -100000, 100000, 45.0),
			Vector("rotationBySpeed.range"),
			Flag("inheritVelocity.enabled", true),
			Choice("inheritVelocity.mode", "initial", "current"),
			Value("inheritVelocity.curve", -100000, 100000, 0.0)
		};

		/// <summary>A setting with a control by its path, or null.</summary>
		public static ParticleSetting Of(string path)
		{
			return All.FirstOrDefault(s => s.Path == path);
		}

		/// <summary>The settings of a module with a control (a system's own for "").</summary>
		public static List<ParticleSetting> Of(string module, bool withEnabled)
		{
			return All.Where(s => s.Module == module && (withEnabled || s.Key != "enabled")).ToList();
		}
	}
}
