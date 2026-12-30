using System;
using System.Collections.Generic;
using System.Globalization;
using Ironhide.Legends.Controller.Game.AI;
using UnityEngine;

namespace Lokr.Studio.Ai
{
	/// <summary>The common shapes a curve is set to by name, as the kit offers them (AICurveGUI.Shapes).</summary>
	public enum AiShape
	{
		Rises,
		Falls,
		FallsALittle,
		RisesALittle,
		OnlyWhenYes,
		OnlyWhenNo,
		OnlyAboveHalf,
		OnlyBelowHalf,
		SCurve,
		AlwaysOne
	}

	/// <summary>A consideration's response curve as the game reads its text ("Type|m|k|b|c": Linear, Quadratic, Logistic, Logit or Sin, then four numbers) and evaluates it (the game's own ResponseCurve, its measure and its result clamped to 0..1 as the game clamps them), written as the kit writes it (invariant, at most four decimals); its handles and what dragging one does, as the kit's curve graph has them (AICurveGUI): a straight one's two ends, a Quadratic's start and bend, a Logistic's middle and steepness.</summary>
	public sealed class AiCurve
	{
		/// <summary>The curve types the game reads, in its order.</summary>
		public static readonly IReadOnlyList<ResponseCurveType> Types = new[] { ResponseCurveType.Linear, ResponseCurveType.Quadratic, ResponseCurveType.Logistic, ResponseCurveType.Logit, ResponseCurveType.Sin };

		/// <summary>Its type.</summary>
		public ResponseCurveType Type;

		/// <summary>Its slope or scale (m).</summary>
		public float M;

		/// <summary>Its exponent or height (k).</summary>
		public float K;

		/// <summary>Its lift (b).</summary>
		public float B;

		/// <summary>Its shift along the measure (c).</summary>
		public float C;

		/// <summary>A curve of a type and four numbers.</summary>
		public AiCurve(ResponseCurveType type, float m, float k, float b, float c)
		{
			Type = type;
			M = m;
			K = k;
			B = b;
			C = c;
		}

		/// <summary>The curve a text is, as the game's parser reads it (five parts split by |: a type the game has, then four numbers), or null when the game can't read it.</summary>
		public static AiCurve Parse(string text)
		{
			string[] parts = (text ?? "").Split('|');
			if (parts.Length != 5 || !Enum.TryParse(parts[0], false, out ResponseCurveType type) || !Enum.IsDefined(typeof(ResponseCurveType), type))
			{
				return null;
			}
			float[] numbers = new float[4];
			for (int i = 0; i < 4; i++)
			{
				if (!float.TryParse(parts[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]))
				{
					return null;
				}
			}
			return new AiCurve(type, numbers[0], numbers[1], numbers[2], numbers[3]);
		}

		/// <summary>The curve of one of the common shapes.</summary>
		public static AiCurve Of(AiShape shape)
		{
			return Parse(ShapeText(shape));
		}

		/// <summary>A common shape's curve as the game writes it.</summary>
		public static string ShapeText(AiShape shape)
		{
			switch (shape)
			{
				case AiShape.Rises:
				case AiShape.OnlyWhenYes:
					return "Linear|1|1|0|0";
				case AiShape.Falls:
				case AiShape.OnlyWhenNo:
					return "Linear|-1|1|1|0";
				case AiShape.FallsALittle:
					return "Linear|-0.5|1|1|0";
				case AiShape.RisesALittle:
					return "Linear|0.5|1|0.5|0";
				case AiShape.OnlyAboveHalf:
					return "Linear|1000|1|0|0.5";
				case AiShape.OnlyBelowHalf:
					return "Linear|-1000|1|1|0.5";
				case AiShape.SCurve:
					return "Logistic|0.01|1|0|0.5";
				default:
					return "Linear|0|1|1|0";
			}
		}

		/// <summary>The common shape this curve is exactly (the first of the shapes written the same), or null.</summary>
		public AiShape? Shape
		{
			get
			{
				string text = ToString();
				foreach (AiShape shape in (AiShape[])Enum.GetValues(typeof(AiShape)))
				{
					if (ShapeText(shape) == text)
					{
						return shape;
					}
				}
				return null;
			}
		}

		/// <summary>What a consideration's measure (0 to 1) becomes, as the game makes it: clamped, through the game's own curve, clamped again (not a number: 0).</summary>
		public float Eval(float x)
		{
			float y = new ResponseCurve(Type, new[] { M, K, B, C }).Eval(Mathf.Clamp01(x));
			return float.IsNaN(y) || float.IsInfinity(y) ? 0f : Mathf.Clamp01(y);
		}

		/// <summary>A copy.</summary>
		public AiCurve Copy()
		{
			return new AiCurve(Type, M, K, B, C);
		}

		/// <summary>The curve with another type, its numbers made to suit it (a Logistic's an S round the middle, a Quadratic's a bend from the start, a Logit's and a Sin's the game's neutral ones).</summary>
		public AiCurve WithType(ResponseCurveType type)
		{
			if (type == Type)
			{
				return Copy();
			}
			switch (type)
			{
				case ResponseCurveType.Linear:
					return Parse("Linear|1|1|0|0");
				case ResponseCurveType.Quadratic:
					return Parse("Quadratic|1|2|0|0");
				case ResponseCurveType.Logistic:
					return Parse("Logistic|0.01|1|0|0.5");
				case ResponseCurveType.Logit:
					return Parse("Logit|1|2.718|0.5|0");
				default:
					return Parse("Sin|0.5|1|0|0");
			}
		}

		/// <summary>The curve as the game writes it ("Linear|-0.5|1|1|0").</summary>
		public override string ToString()
		{
			return Type + "|" + Number(M) + "|" + Number(K) + "|" + Number(B) + "|" + Number(C);
		}

		/// <summary>A number as the kit writes it into a brain: invariant, at most four decimals.</summary>
		public static string Number(float value)
		{
			return value.ToString("0.####", CultureInfo.InvariantCulture);
		}

		/// <summary>Whether it is a straight line (Linear, or Quadratic with k 1), dragged by its two ends.</summary>
		public bool Straight => Type == ResponseCurveType.Linear || (Type == ResponseCurveType.Quadratic && Mathf.Approximately(K, 1f));

		/// <summary>Whether it has handles to drag (Logit and Sin, which no game brain uses, take their numbers only).</summary>
		public bool Draggable => Straight || Type == ResponseCurveType.Quadratic || Type == ResponseCurveType.Logistic;

		/// <summary>Its handles, each a point (measure across, result up, 0 to 1): a straight one's ends of the slope it shows (a gate's at its threshold), a Quadratic's start and bend, a Logistic's middle and steepness; none for Logit and Sin.</summary>
		public List<Vector2> Handles()
		{
			List<Vector2> points = new List<Vector2>();
			if (Straight)
			{
				float y0 = M * (0f - C) + B;
				float y1 = M * (1f - C) + B;
				Vector2 a = new Vector2(0f, y0);
				Vector2 b = new Vector2(1f, y1);
				if (Mathf.Abs(M) > 1e-6f)
				{
					a = Clip(a, b);
					b = Clip(b, a);
				}
				points.Add(new Vector2(a.x, Mathf.Clamp01(a.y)));
				points.Add(new Vector2(b.x, Mathf.Clamp01(b.y)));
				if (Vector2.Distance(points[0], points[1]) < 0.02f)
				{
					points[1] = new Vector2(Mathf.Min(1f, points[0].x + 0.02f), points[1].y);
				}
			}
			else if (Type == ResponseCurveType.Quadratic)
			{
				float start = Mathf.Clamp01(C);
				points.Add(new Vector2(start, Mathf.Clamp01(Eval(start))));
				float bend = BendX();
				points.Add(new Vector2(bend, Eval(bend)));
			}
			else if (Type == ResponseCurveType.Logistic)
			{
				float middle = Mathf.Clamp01(C);
				points.Add(new Vector2(middle, Mathf.Clamp01(B + K / 2f)));
				float steep = SteepX();
				points.Add(new Vector2(steep, Eval(steep)));
			}
			return points;
		}

		/// <summary>The curve with a handle dragged to a point, as the kit's graph moves it: a straight one runs through the point and its other end (fixedEnd), a Quadratic's start moves its start, its bend its slope, a Logistic's middle moves sideways, its steepness changes how sharp it is; numbers rounded as the kit rounds them.</summary>
		public AiCurve Move(int which, Vector2 to, Vector2 fixedEnd)
		{
			AiCurve moved = Copy();
			to = new Vector2(Mathf.Clamp01(to.x), Mathf.Clamp01(to.y));
			if (Straight)
			{
				float dx = fixedEnd.x - to.x;
				if (Mathf.Abs(dx) < 0.005f)
				{
					dx = which == 0 ? 0.005f : -0.005f;
					to.x = fixedEnd.x - dx;
				}
				moved.M = Round((fixedEnd.y - to.y) / dx, 3);
				moved.B = Round(to.y - moved.M * to.x, 3);
				moved.C = 0f;
				moved.K = 1f;
				return moved;
			}
			if (Type == ResponseCurveType.Quadratic)
			{
				if (which == 0)
				{
					moved.C = Round(to.x, 2);
					moved.B = Round(to.y, 2);
				}
				else
				{
					float run = Mathf.Pow(BendX() - C, K);
					if (!float.IsNaN(run) && !float.IsInfinity(run) && Mathf.Abs(run) > 1e-4f)
					{
						moved.M = Round((to.y - B) / run, 3);
					}
				}
				return moved;
			}
			if (Type == ResponseCurveType.Logistic)
			{
				if (which == 0)
				{
					moved.C = Round(to.x, 2);
				}
				else if (K != 0f)
				{
					float dx = SteepX() - C;
					float share = (to.y - B) / K;
					share = dx > 0f ? Mathf.Clamp(share, 0.505f, 0.995f) : Mathf.Clamp(share, 0.005f, 0.495f);
					float t = 1f / share - 1f;
					float m = Mathf.Exp(Mathf.Log(t) / -dx) / 2718f;
					moved.M = float.IsNaN(m) || float.IsInfinity(m) ? M : float.Parse(m.ToString("G4", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
				}
			}
			return moved;
		}

		/// <summary>The other handle of a straight curve's pair (the end that stays while one is dragged), or the first handle.</summary>
		public Vector2 Other(int which)
		{
			List<Vector2> handles = Handles();
			if (handles.Count < 2)
			{
				return Vector2.zero;
			}
			return handles[which == 0 ? 1 : 0];
		}

		private float SteepX()
		{
			return C <= 0.85f ? Mathf.Clamp01(C) + 0.15f : C - 0.15f;
		}

		private float BendX()
		{
			return C <= 0.5f ? Mathf.Clamp01(C + 0.5f) : Mathf.Clamp01(C - 0.5f);
		}

		private static Vector2 Clip(Vector2 from, Vector2 toward)
		{
			float m = (toward.y - from.y) / (toward.x - from.x);
			Vector2 point = from;
			if (point.y < 0f)
			{
				point = new Vector2(from.x + (0f - from.y) / m, 0f);
			}
			else if (point.y > 1f)
			{
				point = new Vector2(from.x + (1f - from.y) / m, 1f);
			}
			return new Vector2(Mathf.Clamp01(point.x), point.y);
		}

		private static float Round(float value, int digits)
		{
			return (float)Math.Round(value, digits);
		}
	}
}
