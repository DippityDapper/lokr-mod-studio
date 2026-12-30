using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art;

namespace Lokr.Studio.Effects
{
	/// <summary>Where a particle effect and its layers start from, in Mod Studio's own numbers (no game content): the starting points of a new effect (sparkles, embers, smoke, a burst, a glow: one layer of simple settings), the layers + Add a layer offers (sparks, a smoke puff, a magic burst, a glow, a trail, a ring: each with its changes over its life), and the shapes of a curve and the gradients the curve and gradient boxes offer in words ("grows then shrinks", "white to blue").</summary>
	public static class ParticlePresets
	{
		/// <summary>The layers + Add a layer offers.</summary>
		public static readonly string[] Layers = { "sparks", "smoke", "burst", "glow", "trail", "ring" };

		/// <summary>The shapes a curve can start from (a value over a particle's life).</summary>
		public static readonly string[] CurveShapes = { "up", "down", "up_down", "pop", "pulse" };

		/// <summary>The gradients a colour over a particle's life can start from.</summary>
		public static readonly string[] Gradients = { "fades", "fades_in_out", "white_blue", "fire", "smoke", "flash", "rainbow" };

		/// <summary>One of a new effect's starting points (ParticleDraft.Starts but "layered"): one layer of the simple settings.</summary>
		public static ParticleLayer Start(string start)
		{
			switch (start)
			{
				case "embers":
					return Basic("#ff9040", 30, 0, new ParticleRange(0.6, 1.2), new ParticleRange(1.5, 3), new ParticleRange(0.12, 0.3), 0.8, -0.15, "additive", "cone", 35);
				case "smoke":
					return Basic("#9a9a9a", 0, 14, new ParticleRange(0.8, 1.4), new ParticleRange(0.2, 0.6), new ParticleRange(0.5, 0.9), 1, -0.05, "alpha", "circle", 25);
				case "burst":
					return Basic("#ffe08a", 40, 0, new ParticleRange(0.3, 0.6), new ParticleRange(2, 4), new ParticleRange(0.1, 0.25), 0.5, 0, "additive", "sphere", 25);
				case "glow":
					return Basic("#7fd0ff", 1, 0, new ParticleRange(0.7, 0.7), new ParticleRange(0, 0), new ParticleRange(2, 2), 0.7, 0, "additive", "circle", 25);
				default:
					return Basic("#ffe08a", 0, 40, new ParticleRange(0.4, 0.8), new ParticleRange(0.6, 1.6), new ParticleRange(0.15, 0.35), 1, 0, "additive", "circle", 25);
			}
		}

		/// <summary>A layer of the simple settings, written in the simple file's order (colour, burst, rate, life, speed, size, time, gravity, blend, fade, shape).</summary>
		private static ParticleLayer Basic(string colour, int burst, double rate, ParticleRange life, ParticleRange speed, ParticleRange size, double duration, double gravity, string blend, string shape, double angle)
		{
			ParticleLayer layer = new ParticleLayer();
			layer.Color = colour;
			if (burst > 0)
			{
				layer.Burst = burst;
			}
			layer.Rate = rate;
			layer.Lifetime = life;
			layer.Speed = speed;
			layer.Size = size;
			layer.Duration = duration;
			layer.Gravity = gravity;
			layer.Blend = blend;
			layer.Fade = true;
			layer.Shape = shape;
			layer.Radius = 0.2;
			if (shape == "cone")
			{
				layer.Angle = angle;
			}
			return layer;
		}

		/// <summary>One of the layers + Add a layer offers, named in words.</summary>
		public static ParticleLayer Layer(string preset)
		{
			ParticleLayer layer = new ParticleLayer { Name = ParticleWords.LayerPreset(preset) };
			switch (preset)
			{
				case "sparks":
					layer.Color = "#FFE08A";
					layer.Burst = 24;
					layer.Rate = 0;
					layer.Lifetime = new ParticleRange(0.3, 0.6);
					layer.Speed = new ParticleRange(3, 6);
					layer.Size = new ParticleRange(0.05, 0.12);
					layer.Duration = 0.5;
					layer.Gravity = 0.6;
					layer.Blend = "additive";
					layer.Shape = "cone";
					layer.Angle = 30;
					layer.Radius = 0.1;
					layer.SetColour("colorOverLifetime.color", ParticleColour.Over(Gradient("fire")));
					layer.SetRaw("limitVelocityOverLifetime.limit", 2.0);
					layer.SetRaw("limitVelocityOverLifetime.dampen", 0.2);
					layer.SetRaw("renderer.mode", "stretched");
					layer.SetRaw("renderer.velocityScale", 0.05);
					break;
				case "smoke":
					layer.Color = "#8C8C8C";
					layer.Burst = 8;
					layer.Rate = 0;
					layer.Lifetime = new ParticleRange(0.8, 1.4);
					layer.Speed = new ParticleRange(0.3, 0.8);
					layer.Size = new ParticleRange(0.4, 0.7);
					layer.Duration = 0.6;
					layer.Gravity = -0.05;
					layer.Blend = "alpha";
					layer.Shape = "sphere";
					layer.Radius = 0.15;
					layer.SetValue("main.startRotation", ParticleValue.Between(0, 360));
					layer.SetValue("sizeOverLifetime.size", ParticleValue.Curve(0, 0.6, 1, 1.4));
					layer.SetColour("colorOverLifetime.color", ParticleColour.Over(Gradient("smoke")));
					layer.SetValue("rotationOverLifetime.angularVelocity", ParticleValue.Between(-30, 30));
					break;
				case "burst":
					layer.Color = "#FFFFFF";
					layer.Burst = 30;
					layer.Rate = 0;
					layer.Lifetime = new ParticleRange(0.4, 0.8);
					layer.Speed = new ParticleRange(2, 4);
					layer.Size = new ParticleRange(0.1, 0.25);
					layer.Duration = 0.5;
					layer.Blend = "additive";
					layer.Shape = "sphere";
					layer.Radius = 0.1;
					layer.SetValue("sizeOverLifetime.size", Curve("down"));
					layer.SetColour("colorOverLifetime.color", ParticleColour.Over(ParticleGradient.Of(new[] { (0.0, "#FFFFFF"), (0.4, "#B266FF"), (1.0, "#4DA6FF") }, new[] { (0.0, 1.0), (0.7, 1.0), (1.0, 0.0) })));
					layer.SetRaw("limitVelocityOverLifetime.limit", 0.5);
					layer.SetRaw("limitVelocityOverLifetime.dampen", 0.3);
					break;
				case "glow":
					layer.Color = "#7FD0FF";
					layer.Burst = 1;
					layer.Rate = 0;
					layer.Lifetime = new ParticleRange(0.7, 0.7);
					layer.Speed = new ParticleRange(0, 0);
					layer.Size = new ParticleRange(1.2, 1.2);
					layer.Duration = 0.7;
					layer.Blend = "additive";
					layer.SetValue("sizeOverLifetime.size", ParticleValue.Curve(0, 0.4, 0.3, 1, 1, 0.8));
					layer.SetColour("colorOverLifetime.color", ParticleColour.Over(Gradient("fades_in_out")));
					break;
				case "trail":
					layer.Color = "#FFD23F";
					layer.Rate = 12;
					layer.Lifetime = new ParticleRange(0.5, 0.8);
					layer.Speed = new ParticleRange(0.8, 1.5);
					layer.Size = new ParticleRange(0.08, 0.12);
					layer.Duration = 0.8;
					layer.Blend = "additive";
					layer.Fade = true;
					layer.Shape = "cone";
					layer.Angle = 20;
					layer.Radius = 0.1;
					layer.SetRaw("trails.lifetime", 0.4);
					layer.SetValue("trails.widthOverTrail", Curve("down"));
					break;
				case "ring":
					layer.Color = "#7FD0FF";
					layer.Burst = 36;
					layer.Rate = 0;
					layer.Lifetime = new ParticleRange(0.5, 0.5);
					layer.Speed = new ParticleRange(1.5, 1.5);
					layer.Size = new ParticleRange(0.12, 0.12);
					layer.Duration = 0.5;
					layer.Blend = "additive";
					layer.Fade = true;
					layer.Shape = "circle";
					layer.Radius = 0.3;
					layer.SetRaw("shape.radiusThickness", 0.0);
					layer.SetRaw("shape.arcMode", "burstSpread");
					layer.SetValue("sizeOverLifetime.size", Curve("down"));
					break;
			}
			return layer;
		}

		/// <summary>A curve of one of the shapes (CurveShapes), from 0 to 1.</summary>
		public static ParticleValue Curve(string shape)
		{
			switch (shape)
			{
				case "up":
					return ParticleValue.Curve(0, 0.3, 1, 1);
				case "down":
					return ParticleValue.Curve(0, 1, 1, 0);
				case "up_down":
					return ParticleValue.Curve(0, 0, 0.3, 1, 1, 0);
				case "pop":
					return ParticleValue.Curve(0, 0, 0.15, 1, 1, 1);
				case "pulse":
					return ParticleValue.Curve(0, 1, 0.25, 0.6, 0.5, 1, 0.75, 0.6, 1, 1);
				default:
					return ParticleValue.Curve(0, 1, 1, 1);
			}
		}

		/// <summary>The shape of CurveShapes a curve is (its keys the same, the multiplier aside), or null.</summary>
		public static string ShapeOf(ParticleValue value)
		{
			if (value == null || value.Kind != ParticleValueKind.Curve)
			{
				return null;
			}
			return CurveShapes.FirstOrDefault(s => ParticleValue.Curve(Curve(s).Keys, value.Multiplier).Same(value));
		}

		/// <summary>One of the gradients (Gradients) a colour over a particle's life starts from.</summary>
		public static ParticleGradient Gradient(string name)
		{
			switch (name)
			{
				case "fades_in_out":
					return ParticleGradient.Of(new[] { (0.0, "#FFFFFF"), (1.0, "#FFFFFF") }, new[] { (0.0, 0.0), (0.2, 1.0), (1.0, 0.0) });
				case "white_blue":
					return ParticleGradient.Of(new[] { (0.0, "#FFFFFF"), (1.0, "#4DA6FF") }, new[] { (0.0, 1.0), (0.8, 1.0), (1.0, 0.0) });
				case "fire":
					return ParticleGradient.Of(new[] { (0.0, "#FFF6B0"), (0.3, "#FFB347"), (0.7, "#FF4D4D"), (1.0, "#5A1E1E") }, new[] { (0.0, 1.0), (0.8, 0.9), (1.0, 0.0) });
				case "smoke":
					return ParticleGradient.Of(new[] { (0.0, "#FFFFFF"), (1.0, "#5A5A5A") }, new[] { (0.0, 0.0), (0.2, 0.8), (1.0, 0.0) });
				case "flash":
					return ParticleGradient.Of(new[] { (0.0, "#FFFFFF"), (1.0, "#FFFFFF") }, new[] { (0.0, 1.0), (0.1, 1.0), (0.3, 0.3), (1.0, 0.0) });
				case "rainbow":
					return ParticleGradient.Of(new[] { (0.0, "#FF4D4D"), (0.25, "#FFD23F"), (0.5, "#5CD65C"), (0.75, "#4DA6FF"), (1.0, "#B266FF") }, new[] { (0.0, 1.0), (1.0, 0.0) });
				default:
					return ParticleLayer.FadeGradient;
			}
		}

		/// <summary>The gradient of Gradients a gradient is (written the same), or null.</summary>
		public static string GradientOf(ParticleGradient gradient)
		{
			if (gradient == null)
			{
				return null;
			}
			string written = ArtJson.Write(gradient.Json());
			return Gradients.FirstOrDefault(g => ArtJson.Write(Gradient(g).Json()) == written);
		}

		/// <summary>A copy of a layer named as another of the effect's (its name and "copy"), for + Add a layer's "A copy of ...".</summary>
		public static ParticleLayer CopyOf(ParticleLayer layer, IEnumerable<string> names)
		{
			ParticleLayer copy = layer.Clone();
			string baseName = (layer.Name ?? StudioText.Get("effects.layers.unnamed")) + " " + StudioText.Get("effects.layers.copy_word");
			string name = baseName;
			List<string> taken = names.Where(n => n != null).ToList();
			for (int i = 2; taken.Contains(name, StringComparer.OrdinalIgnoreCase); i++)
			{
				name = baseName + " " + i;
			}
			copy.Name = name;
			return copy;
		}
	}
}
