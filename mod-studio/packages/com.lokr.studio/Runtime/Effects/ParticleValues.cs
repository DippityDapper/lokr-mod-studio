using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Lokr.Studio.Art;
using UnityEngine;

namespace Lokr.Studio.Effects
{
	/// <summary>One key of a particle curve: a time over the particle's life (0 to 1), its value there, and its slopes in and out when it gives them (a smooth curve, as Unity's tangents: the value's change per whole life), else straight lines to its neighbours.</summary>
	public struct ParticleKey
	{
		/// <summary>When, from 0 (as it is made) to 1 (as it dies).</summary>
		public double Time;

		/// <summary>Its value then.</summary>
		public double Value;

		/// <summary>Its slope coming in, or null for a straight line from the key before.</summary>
		public double? In;

		/// <summary>Its slope going out, or null for a straight line to the key after.</summary>
		public double? Out;

		/// <summary>A key of a time and a value, straight to its neighbours.</summary>
		public ParticleKey(double time, double value)
		{
			Time = time;
			Value = value;
			In = null;
			Out = null;
		}

		/// <summary>A key of a time, a value and its slopes in and out.</summary>
		public ParticleKey(double time, double value, double slopeIn, double slopeOut)
		{
			Time = time;
			Value = value;
			In = slopeIn;
			Out = slopeOut;
		}

		/// <summary>Whether it gives its slopes.</summary>
		public bool Sloped => In.HasValue && Out.HasValue;

		/// <summary>The same key moved to a time and a value, its slopes kept.</summary>
		public ParticleKey MovedTo(double time, double value)
		{
			return Sloped ? new ParticleKey(time, value, In.Value, Out.Value) : new ParticleKey(time, value);
		}
	}

	/// <summary>How a particle value varies: one number, a random pick between two, a curve over the particle's life, or a random pick between two curves.</summary>
	public enum ParticleValueKind
	{
		Number,
		Between,
		Curve,
		BetweenCurves
	}

	/// <summary>A value of a particle system that can vary (Unity's MinMaxCurve as the particle files write it, docs/modding/particles.md): a number, [min, max], { "curve": [[time, value], ...], "multiplier": m } with straight lines between at most 8 keys, or { "between": [curve, curve] }.</summary>
	public sealed class ParticleValue
	{
		/// <summary>The most keys a particle curve takes (the game's ParticleFormat.MostCurveKeys).</summary>
		public const int MostKeys = 16;

		/// <summary>How it varies.</summary>
		public ParticleValueKind Kind;

		/// <summary>The number, or the least of a pick between two.</summary>
		public double Min;

		/// <summary>The most of a pick between two (the number again for one number).</summary>
		public double Max;

		/// <summary>The curve's keys (the lower curve of two).</summary>
		public List<ParticleKey> Keys = new List<ParticleKey>();

		/// <summary>The upper curve's keys of a pick between two curves.</summary>
		public List<ParticleKey> Upper = new List<ParticleKey>();

		/// <summary>What a curve's values are multiplied by.</summary>
		public double Multiplier = 1;

		/// <summary>One number.</summary>
		public static ParticleValue Number(double value)
		{
			return new ParticleValue { Kind = ParticleValueKind.Number, Min = value, Max = value };
		}

		/// <summary>A random pick between two numbers (one number when they are the same).</summary>
		public static ParticleValue Between(double least, double most)
		{
			if (Math.Abs(least - most) < 1e-9)
			{
				return Number(least);
			}
			return new ParticleValue { Kind = ParticleValueKind.Between, Min = Math.Min(least, most), Max = Math.Max(least, most) };
		}

		/// <summary>A number or a pick between two from a range.</summary>
		public static ParticleValue Of(ParticleRange range)
		{
			return Between(range.Min, range.Max);
		}

		/// <summary>A curve of keys (sorted by time), times a multiplier.</summary>
		public static ParticleValue Curve(IEnumerable<ParticleKey> keys, double multiplier = 1)
		{
			return new ParticleValue { Kind = ParticleValueKind.Curve, Keys = keys.OrderBy(k => k.Time).ToList(), Multiplier = multiplier };
		}

		/// <summary>A random pick between two curves, times a multiplier.</summary>
		public static ParticleValue Curves(IEnumerable<ParticleKey> lower, IEnumerable<ParticleKey> upper, double multiplier = 1)
		{
			return new ParticleValue { Kind = ParticleValueKind.BetweenCurves, Keys = lower.OrderBy(k => k.Time).ToList(), Upper = upper.OrderBy(k => k.Time).ToList(), Multiplier = multiplier };
		}

		/// <summary>A curve from keys written as pairs of numbers: time, value, time, value, ...</summary>
		public static ParticleValue Curve(params double[] pairs)
		{
			List<ParticleKey> keys = new List<ParticleKey>();
			for (int i = 0; i + 1 < pairs.Length; i += 2)
			{
				keys.Add(new ParticleKey(pairs[i], pairs[i + 1]));
			}
			return Curve(keys);
		}

		/// <summary>Whether it is a curve (or two).</summary>
		public bool Curved => Kind == ParticleValueKind.Curve || Kind == ParticleValueKind.BetweenCurves;

		/// <summary>The least and most it gives over a particle's life, as a range.</summary>
		public ParticleRange Range
		{
			get
			{
				(double least, double most) = Span();
				return new ParticleRange(least, most);
			}
		}

		/// <summary>A copy.</summary>
		public ParticleValue Clone()
		{
			ParticleValue copy = (ParticleValue)MemberwiseClone();
			copy.Keys = Keys.ToList();
			copy.Upper = Upper.ToList();
			return copy;
		}

		/// <summary>The value at a time of the particle's life (the lower or upper of a pick between two).</summary>
		public double At(double time, bool upper = false)
		{
			switch (Kind)
			{
				case ParticleValueKind.Between:
					return upper ? Max : Min;
				case ParticleValueKind.Curve:
					return Eval(Keys, time) * Multiplier;
				case ParticleValueKind.BetweenCurves:
					return Eval(upper ? Upper : Keys, time) * Multiplier;
				default:
					return Min;
			}
		}

		/// <summary>The least and the most it gives over a particle's life.</summary>
		public (double least, double most) Span()
		{
			switch (Kind)
			{
				case ParticleValueKind.Curve:
				case ParticleValueKind.BetweenCurves:
					List<double> values = Keys.Concat(Kind == ParticleValueKind.BetweenCurves ? Upper : new List<ParticleKey>()).Select(k => k.Value * Multiplier).ToList();
					return values.Count == 0 ? (0, 0) : (values.Min(), values.Max());
				default:
					return (Min, Max);
			}
		}

		/// <summary>A curve's value at a time as the game's reader and Unity make it: between two keys a smooth line by their slopes (Unity's tangents, a key without slopes straight to its neighbours: a straight line), the first and last kept before and after them.</summary>
		public static double Eval(List<ParticleKey> keys, double time)
		{
			if (keys == null || keys.Count == 0)
			{
				return 0;
			}
			if (time <= keys[0].Time)
			{
				return keys[0].Value;
			}
			for (int i = 1; i < keys.Count; i++)
			{
				if (time <= keys[i].Time)
				{
					ParticleKey a = keys[i - 1];
					ParticleKey b = keys[i];
					double span = b.Time - a.Time;
					if (span <= 1e-9)
					{
						return b.Value;
					}
					double straight = (b.Value - a.Value) / span;
					double m0 = (a.Sloped ? a.Out.Value : straight) * span;
					double m1 = (b.Sloped ? b.In.Value : straight) * span;
					if (double.IsInfinity(m0) || double.IsInfinity(m1) || double.IsNaN(m0) || double.IsNaN(m1))
					{
						return a.Value;
					}
					double t = (time - a.Time) / span;
					double t2 = t * t;
					double t3 = t2 * t;
					return (2 * t3 - 3 * t2 + 1) * a.Value + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * b.Value + (t3 - t2) * m1;
				}
			}
			return keys[keys.Count - 1].Value;
		}

		/// <summary>A value as a particle file writes it (a double, a [min, max] list, or an object with "curve" or "between"), or null when it isn't one.</summary>
		public static ParticleValue Read(object json)
		{
			if (json is double number)
			{
				return Number(number);
			}
			if (json is List<object> pair && pair.Count == 2 && pair[0] is double least && pair[1] is double most)
			{
				return new ParticleValue { Kind = Math.Abs(least - most) < 1e-12 ? ParticleValueKind.Number : ParticleValueKind.Between, Min = least, Max = most };
			}
			if (json is ArtJsonObject curve && curve.Keys.All(k => k == "curve" || k == "between" || k == "multiplier"))
			{
				double multiplier = curve.Get("multiplier") is double m ? m : 1;
				if (curve.Get("multiplier") != null && !(curve.Get("multiplier") is double))
				{
					return null;
				}
				if (curve.Get("curve") != null && curve.Get("between") == null && KeysOf(curve.Get("curve"), out List<ParticleKey> keys))
				{
					return new ParticleValue { Kind = ParticleValueKind.Curve, Keys = keys, Multiplier = multiplier };
				}
				if (curve.Get("between") is List<object> two && two.Count == 2 && curve.Get("curve") == null && KeysOf(two[0], out List<ParticleKey> lower) && KeysOf(two[1], out List<ParticleKey> upper))
				{
					return new ParticleValue { Kind = ParticleValueKind.BetweenCurves, Keys = lower, Upper = upper, Multiplier = multiplier };
				}
			}
			return null;
		}

		/// <summary>A curve's keys as the file writes them ([[time, value], ...]); false when it isn't that.</summary>
		public static bool KeysOf(object json, out List<ParticleKey> keys)
		{
			keys = new List<ParticleKey>();
			if (!(json is List<object> list) || list.Count == 0)
			{
				return false;
			}
			foreach (object item in list)
			{
				if (!(item is List<object> key) || key.Count != 2 && key.Count != 4 || !key.All(n => n is double))
				{
					return false;
				}
				keys.Add(key.Count == 4 ? new ParticleKey((double)key[0], (double)key[1], (double)key[2], (double)key[3]) : new ParticleKey((double)key[0], (double)key[1]));
			}
			return true;
		}

		/// <summary>The value as the particle file writes it.</summary>
		public object Json()
		{
			switch (Kind)
			{
				case ParticleValueKind.Between:
					return new List<object> { Round(Min), Round(Max) };
				case ParticleValueKind.Curve:
				case ParticleValueKind.BetweenCurves:
					ArtJsonObject curve = new ArtJsonObject();
					if (Kind == ParticleValueKind.Curve)
					{
						curve.Set("curve", KeysJson(Keys));
					}
					else
					{
						curve.Set("between", new List<object> { KeysJson(Keys), KeysJson(Upper) });
					}
					if (Math.Abs(Multiplier - 1) > 1e-9)
					{
						curve.Set("multiplier", Round(Multiplier));
					}
					return curve;
				default:
					return Round(Min);
			}
		}

		private static List<object> KeysJson(List<ParticleKey> keys)
		{
			return keys.Select(k => (object)(k.Sloped ? new List<object> { Round(k.Time), Round(k.Value), Round(k.In.Value), Round(k.Out.Value) } : new List<object> { Round(k.Time), Round(k.Value) })).ToList();
		}

		/// <summary>A number rounded as Mod Studio writes particle values (to 4 decimals).</summary>
		public static double Round(double value)
		{
			return Math.Round(value, 4);
		}

		/// <summary>Whether it gives the same as another (written the same).</summary>
		public bool Same(ParticleValue other)
		{
			return other != null && ArtJson.Write(Json()) == ArtJson.Write(other.Json());
		}

		/// <summary>The value as the file writes it, on one line.</summary>
		public override string ToString()
		{
			return ArtJson.Write(Json()).Replace("\n", " ").Replace("  ", " ").Trim();
		}

		/// <summary>The curve's keys typed as words: "0 1, 0.5 2, 1 0" (time and value, and slopes in and out for a key that gives them; keys parted by commas).</summary>
		public static string KeysText(List<ParticleKey> keys)
		{
			return string.Join(", ", keys.Select(k => Show(k.Time) + " " + Show(k.Value) + (k.Sloped ? " " + Show(k.In.Value) + " " + Show(k.Out.Value) : "")));
		}

		/// <summary>Keys read from words ("0 1, 0.5 2, 1 0"; a key's slopes in and out after its value, "0.5 2 0 0", for a smooth curve): times from 0 to 1 going up, at most 16; null and why not otherwise.</summary>
		public static List<ParticleKey> ReadKeys(string typed, out string problem)
		{
			problem = null;
			List<ParticleKey> keys = new List<ParticleKey>();
			foreach (string part in (typed ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string[] two = part.Trim().Split(new[] { ' ', '\t', ':' }, StringSplitOptions.RemoveEmptyEntries);
				double[] numbers = new double[two.Length];
				if (two.Length != 2 && two.Length != 4 || Enumerable.Range(0, two.Length).Any(n => !double.TryParse(two[n], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[n])))
				{
					problem = StudioText.Get("effects.curve.typed_wrong", ("part", part.Trim()));
					return null;
				}
				double time = numbers[0];
				double value = numbers[1];
				if (time < 0 || time > 1)
				{
					problem = StudioText.Get("effects.curve.time_out", ("time", Show(time)));
					return null;
				}
				if (keys.Count > 0 && time <= keys[keys.Count - 1].Time)
				{
					problem = StudioText.Get("effects.curve.times_up");
					return null;
				}
				keys.Add(two.Length == 4 ? new ParticleKey(time, value, numbers[2], numbers[3]) : new ParticleKey(time, value));
			}
			if (keys.Count == 0)
			{
				problem = StudioText.Get("effects.curve.typed_none");
				return null;
			}
			if (keys.Count > MostKeys)
			{
				problem = StudioText.Get("effects.curve.too_many", ("most", MostKeys));
				return null;
			}
			return keys;
		}

		/// <summary>A number as the screens show it (up to 3 decimals).</summary>
		public static string Show(double value)
		{
			return value.ToString("0.###", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>One colour key of a particle gradient: a time over the particle's life and its colour as the file writes it ("#ffd27a", a name, ...).</summary>
	public struct ParticleColourKey
	{
		/// <summary>When, from 0 to 1.</summary>
		public double Time;

		/// <summary>Its colour.</summary>
		public string Colour;

		/// <summary>A key of a time and a colour.</summary>
		public ParticleColourKey(double time, string colour)
		{
			Time = time;
			Colour = colour;
		}
	}

	/// <summary>A gradient over a particle's life (docs/modding/particles.md: { "gradient": [[time, colour], ...], "alpha": [[time, alpha], ...], "mode": "fixed" }): its colour keys, its alpha keys (none: the colours' own alpha), blended or in steps; up to 8 keys of each.</summary>
	public sealed class ParticleGradient
	{
		/// <summary>The most colour keys, and alpha keys, a gradient takes.</summary>
		public const int MostKeys = 8;

		/// <summary>The colour keys, by time.</summary>
		public List<ParticleColourKey> Colours = new List<ParticleColourKey>();

		/// <summary>The alpha keys (Value from 0 to 1), by time, or null for the colours' own alpha.</summary>
		public List<ParticleKey> Alphas;

		/// <summary>Whether it changes in steps instead of blending.</summary>
		public bool Fixed;

		/// <summary>A gradient of colour keys (pairs of a time and a colour) and, when given, alpha keys (pairs of a time and an alpha).</summary>
		public static ParticleGradient Of(IEnumerable<(double time, string colour)> colours, IEnumerable<(double time, double alpha)> alphas = null)
		{
			return new ParticleGradient
			{
				Colours = colours.Select(c => new ParticleColourKey(c.time, c.colour)).OrderBy(k => k.Time).ToList(),
				Alphas = alphas?.Select(a => new ParticleKey(a.time, a.alpha)).OrderBy(k => k.Time).ToList()
			};
		}

		/// <summary>A copy.</summary>
		public ParticleGradient Clone()
		{
			return new ParticleGradient { Colours = Colours.ToList(), Alphas = Alphas?.ToList(), Fixed = Fixed };
		}

		/// <summary>The alpha keys it has in effect (its own, else its colours' alpha).</summary>
		public List<ParticleKey> AlphasNow()
		{
			if (Alphas != null)
			{
				return Alphas;
			}
			return Colours.Select(c => new ParticleKey(c.Time, ParticleColours.Parse(c.Colour, out Color colour) ? colour.a : 1)).ToList();
		}

		/// <summary>Its colour at a time (its alpha too), as Unity blends a gradient's keys (or steps through them).</summary>
		public Color At(double time)
		{
			Color rgb = Colours.Count == 0 ? Color.white : Blend(Colours.Select(c => (c.Time, ParticleColours.Parse(c.Colour, out Color parsed) ? parsed : Color.white)).ToList(), time);
			List<ParticleKey> alphas = AlphasNow();
			double alpha = alphas.Count == 0 ? 1 : Fixed ? Step(alphas, time) : ParticleValue.Eval(alphas, time);
			rgb.a = (float)alpha;
			return rgb;
		}

		private Color Blend(List<(double time, Color colour)> keys, double time)
		{
			if (time <= keys[0].time)
			{
				return keys[0].colour;
			}
			for (int i = 1; i < keys.Count; i++)
			{
				if (time <= keys[i].time)
				{
					if (Fixed)
					{
						return keys[i].colour;
					}
					double span = keys[i].time - keys[i - 1].time;
					return Color.Lerp(keys[i - 1].colour, keys[i].colour, span <= 1e-9 ? 1f : (float)((time - keys[i - 1].time) / span));
				}
			}
			return keys[keys.Count - 1].colour;
		}

		private static double Step(List<ParticleKey> keys, double time)
		{
			foreach (ParticleKey key in keys)
			{
				if (time <= key.Time)
				{
					return key.Value;
				}
			}
			return keys[keys.Count - 1].Value;
		}

		/// <summary>A gradient as the file writes it, or null when it isn't one.</summary>
		public static ParticleGradient Read(object json)
		{
			if (!(json is ArtJsonObject o) || !o.Keys.All(k => k == "gradient" || k == "alpha" || k == "mode") || !(o.Get("gradient") is List<object> colours) || colours.Count == 0)
			{
				return null;
			}
			ParticleGradient gradient = new ParticleGradient();
			foreach (object item in colours)
			{
				if (!(item is List<object> key) || key.Count != 2 || !(key[0] is double time) || !ParticleColours.Parse(key[1], out Color _))
				{
					return null;
				}
				gradient.Colours.Add(new ParticleColourKey(time, ParticleColours.Text(key[1])));
			}
			if (o.Get("alpha") != null)
			{
				if (!ParticleValue.KeysOf(o.Get("alpha"), out List<ParticleKey> alphas))
				{
					return null;
				}
				gradient.Alphas = alphas;
			}
			if (o.Get("mode") is string mode)
			{
				if (mode != "fixed" && mode != "blend")
				{
					return null;
				}
				gradient.Fixed = mode == "fixed";
			}
			else if (o.Get("mode") != null)
			{
				return null;
			}
			return gradient;
		}

		/// <summary>The gradient as the file writes it.</summary>
		public ArtJsonObject Json()
		{
			ArtJsonObject o = new ArtJsonObject();
			o.Set("gradient", Colours.Select(c => (object)new List<object> { ParticleValue.Round(c.Time), c.Colour }).ToList());
			if (Alphas != null)
			{
				o.Set("alpha", Alphas.Select(a => (object)new List<object> { ParticleValue.Round(a.Time), ParticleValue.Round(a.Value) }).ToList());
			}
			if (Fixed)
			{
				o.Set("mode", "fixed");
			}
			return o;
		}

		/// <summary>The colour keys typed as words: "0 #FFFFFF, 1 #4DA6FF".</summary>
		public string ColoursText()
		{
			return string.Join(", ", Colours.Select(c => ParticleValue.Show(c.Time) + " " + c.Colour));
		}

		/// <summary>Colour keys read from words ("0 #FFFFFF, 1 #4DA6FF"; a colour as #RRGGBB, #RRGGBBAA or a name): times from 0 to 1 going up, at most 8; null and why not otherwise.</summary>
		public static List<ParticleColourKey> ReadColours(string typed, out string problem)
		{
			problem = null;
			List<ParticleColourKey> keys = new List<ParticleColourKey>();
			foreach (string part in (typed ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
			{
				string[] two = part.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
				if (two.Length != 2 || !double.TryParse(two[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double time) || !ParticleColours.Parse(two[1].StartsWith("#", StringComparison.Ordinal) || !IsHex(two[1]) ? two[1] : "#" + two[1], out Color _))
				{
					problem = StudioText.Get("effects.gradient.typed_wrong", ("part", part.Trim()));
					return null;
				}
				if (time < 0 || time > 1)
				{
					problem = StudioText.Get("effects.curve.time_out", ("time", ParticleValue.Show(time)));
					return null;
				}
				if (keys.Count > 0 && time <= keys[keys.Count - 1].Time)
				{
					problem = StudioText.Get("effects.curve.times_up");
					return null;
				}
				string colour = two[1].StartsWith("#", StringComparison.Ordinal) || !IsHex(two[1]) ? two[1] : "#" + two[1];
				keys.Add(new ParticleColourKey(time, colour.StartsWith("#", StringComparison.Ordinal) ? colour.ToUpperInvariant() : colour.ToLowerInvariant()));
			}
			if (keys.Count == 0)
			{
				problem = StudioText.Get("effects.curve.typed_none");
				return null;
			}
			if (keys.Count > MostKeys)
			{
				problem = StudioText.Get("effects.curve.too_many", ("most", MostKeys));
				return null;
			}
			return keys;
		}

		private static bool IsHex(string text)
		{
			return (text.Length == 6 || text.Length == 8) && text.All(Uri.IsHexDigit);
		}
	}

	/// <summary>How a particle colour varies: one colour, a random pick between two, a gradient over the particle's life, a pick between two gradients, or a random colour out of a gradient.</summary>
	public enum ParticleColourKind
	{
		Colour,
		Between,
		Gradient,
		BetweenGradients,
		RandomFromGradient
	}

	/// <summary>A colour of a particle system that can vary (Unity's MinMaxGradient as the particle files write it): a colour, { "between": [colour, colour] }, a gradient, { "between": [gradient, gradient] } or { "random": gradient }.</summary>
	public sealed class ParticleColour
	{
		/// <summary>How it varies.</summary>
		public ParticleColourKind Kind;

		/// <summary>The colour (the first of two).</summary>
		public string First = "#FFFFFF";

		/// <summary>The second colour of a pick between two.</summary>
		public string Second;

		/// <summary>The gradient (the first of two).</summary>
		public ParticleGradient Gradient;

		/// <summary>The second gradient of a pick between two.</summary>
		public ParticleGradient Other;

		/// <summary>One colour.</summary>
		public static ParticleColour Plain(string colour)
		{
			return new ParticleColour { Kind = ParticleColourKind.Colour, First = colour };
		}

		/// <summary>A random pick between two colours.</summary>
		public static ParticleColour Between(string first, string second)
		{
			return new ParticleColour { Kind = ParticleColourKind.Between, First = first, Second = second };
		}

		/// <summary>A gradient over the particle's life.</summary>
		public static ParticleColour Over(ParticleGradient gradient)
		{
			return new ParticleColour { Kind = ParticleColourKind.Gradient, Gradient = gradient };
		}

		/// <summary>A random colour out of a gradient.</summary>
		public static ParticleColour RandomFrom(ParticleGradient gradient)
		{
			return new ParticleColour { Kind = ParticleColourKind.RandomFromGradient, Gradient = gradient };
		}

		/// <summary>A copy.</summary>
		public ParticleColour Clone()
		{
			return new ParticleColour { Kind = Kind, First = First, Second = Second, Gradient = Gradient?.Clone(), Other = Other?.Clone() };
		}

		/// <summary>Whether it has a gradient (one, two, or one picked from).</summary>
		public bool HasGradient => Kind == ParticleColourKind.Gradient || Kind == ParticleColourKind.BetweenGradients || Kind == ParticleColourKind.RandomFromGradient;

		/// <summary>Its colour at a time of the particle's life (the first of two).</summary>
		public Color At(double time)
		{
			if (HasGradient && Gradient != null)
			{
				return Gradient.At(time);
			}
			return ParticleColours.Parse(First, out Color colour) ? colour : Color.white;
		}

		/// <summary>A colour as the file writes it, or null when it isn't one.</summary>
		public static ParticleColour Read(object json)
		{
			if (json is string || json is List<object>)
			{
				return ParticleColours.Parse(json, out Color _) ? Plain(ParticleColours.Text(json)) : null;
			}
			if (!(json is ArtJsonObject o))
			{
				return null;
			}
			if (o.Get("between") is List<object> two && o.Keys.Count == 1 && two.Count == 2)
			{
				if (two[0] is ArtJsonObject && two[1] is ArtJsonObject)
				{
					ParticleGradient a = ParticleGradient.Read(two[0]);
					ParticleGradient b = ParticleGradient.Read(two[1]);
					return a != null && b != null ? new ParticleColour { Kind = ParticleColourKind.BetweenGradients, Gradient = a, Other = b } : null;
				}
				return ParticleColours.Parse(two[0], out Color _) && ParticleColours.Parse(two[1], out Color _) ? Between(ParticleColours.Text(two[0]), ParticleColours.Text(two[1])) : null;
			}
			if (o.Get("random") != null && o.Keys.Count == 1)
			{
				ParticleGradient random = ParticleGradient.Read(o.Get("random"));
				return random != null ? RandomFrom(random) : null;
			}
			ParticleGradient gradient = ParticleGradient.Read(o);
			return gradient != null ? Over(gradient) : null;
		}

		/// <summary>The colour as the file writes it.</summary>
		public object Json()
		{
			switch (Kind)
			{
				case ParticleColourKind.Between:
					ArtJsonObject between = new ArtJsonObject();
					between.Set("between", new List<object> { First, Second });
					return between;
				case ParticleColourKind.Gradient:
					return Gradient.Json();
				case ParticleColourKind.BetweenGradients:
					ArtJsonObject two = new ArtJsonObject();
					two.Set("between", new List<object> { Gradient.Json(), Other.Json() });
					return two;
				case ParticleColourKind.RandomFromGradient:
					ArtJsonObject random = new ArtJsonObject();
					random.Set("random", Gradient.Json());
					return random;
				default:
					return First;
			}
		}

		/// <summary>Whether it gives the same as another (written the same).</summary>
		public bool Same(ParticleColour other)
		{
			return other != null && ArtJson.Write(Json()) == ArtJson.Write(other.Json());
		}
	}

	/// <summary>Colours as the particle files write them: "#rgb", "#rrggbb", "#rrggbbaa", a name ("orange"), or [r, g, b] / [r, g, b, a] from 0 to 1, read as the game's ModSettingsReader reads them.</summary>
	public static class ParticleColours
	{
		/// <summary>A colour from the file's value; false when it isn't one.</summary>
		public static bool Parse(object json, out Color colour)
		{
			colour = Color.white;
			if (json is string text)
			{
				return ColorUtility.TryParseHtmlString(text.Trim(), out colour);
			}
			if (json is List<object> parts && (parts.Count == 3 || parts.Count == 4) && parts.All(p => p is double d && d >= 0 && d <= 1))
			{
				colour = new Color((float)(double)parts[0], (float)(double)parts[1], (float)(double)parts[2], parts.Count > 3 ? (float)(double)parts[3] : 1f);
				return true;
			}
			return false;
		}

		/// <summary>A colour value as text: a string as it is, [r, g, b(, a)] as "#RRGGBB(AA)".</summary>
		public static string Text(object json)
		{
			if (json is string text)
			{
				return text;
			}
			return Parse(json, out Color colour) ? Hex(colour, colour.a < 0.999f) : "#FFFFFF";
		}

		/// <summary>A colour as "#RRGGBB", or "#RRGGBBAA" with its alpha.</summary>
		public static string Hex(Color colour, bool alpha = false)
		{
			return "#" + (alpha ? ColorUtility.ToHtmlStringRGBA(colour) : ColorUtility.ToHtmlStringRGB(colour));
		}
	}
}
