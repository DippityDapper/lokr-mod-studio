using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Common.Parsers;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game.Units.Abilities;
using KVLib;
using Lokr.Studio.Abilities;
using UnityEngine;

namespace Lokr.Studio.Ai
{
	/// <summary>A parameter of a consideration type as the game's parser reads it: its name, whether the parser needs it (no default and not optional), its default and its kind.</summary>
	public sealed class AiParameter
	{
		/// <summary>Its name in Params.</summary>
		public string Name;

		/// <summary>Whether the game needs it (without it the ability doesn't load).</summary>
		public bool Required;

		/// <summary>The value the game uses when it is left out, or null.</summary>
		public string Default;

		/// <summary>The parser's kind of value (GENERIC_EXPRESSION, a flags type, ...).</summary>
		public string Kind;
	}

	/// <summary>A problem a brain has, as a code (AiProblems) with the consideration it is about (null: the brain) and a value (a type, a curve, a parameter, the game's own message).</summary>
	public sealed class AiProblem
	{
		/// <summary>What the problem is (AiProblems' codes).</summary>
		public string Code;

		/// <summary>The consideration it is about (its name), or null for the whole brain.</summary>
		public string Consideration;

		/// <summary>Its value: the type, curve or parameter, or the game's message.</summary>
		public string Value;

		/// <summary>Whether it keeps the ability from loading in the game, or breaks the enemy's turn (else the AI only never picks it).</summary>
		public bool Breaks;

		/// <summary>The problem as the log says it.</summary>
		public override string ToString()
		{
			return Code + (Consideration != null ? " in " + Consideration : "") + (Value != null ? ": " + Value : "");
		}
	}

	/// <summary>The problem codes a brain's checks give.</summary>
	public static class AiProblems
	{
		/// <summary>Not a brain the game reads (not an object).</summary>
		public const string NotABrain = "not_a_brain";

		/// <summary>No Weight that is a number: the ability doesn't load.</summary>
		public const string NoWeight = "no_weight";

		/// <summary>A consideration type the game doesn't know: the ability doesn't load.</summary>
		public const string UnknownType = "unknown_type";

		/// <summary>A curve the game can't read: the ability doesn't load.</summary>
		public const string BadCurve = "bad_curve";

		/// <summary>A parameter the type needs left out: the ability doesn't load.</summary>
		public const string MissingParam = "missing_param";

		/// <summary>The game's parser refused it for another reason (its message as the value).</summary>
		public const string Unreadable = "unreadable";

		/// <summary>No consideration switched on: its score isn't a number, so it is never picked.</summary>
		public const string NoConsiderations = "no_considerations";

		/// <summary>A weight of 0: it always scores 0, never picked on its own (fine for a skill a script casts).</summary>
		public const string ZeroWeight = "zero_weight";

		/// <summary>A part looking at its target on an ability aimed at a hex: the game's AI weighs hexes with no unit as their target, its consideration throws, and the enemy loses its turn.</summary>
		public const string NeedsTarget = "needs_target";
	}

	/// <summary>The consideration types the game's parser knows (its own fourteen and any a loaded mod's C# registers, [AIConsiderationType]) with their parameters as it reads them, each type's usual curve and parameters for a new consideration (those the game's brains use most), and the problems the game's parser finds reading a brain.</summary>
	public static class AiTypes
	{
		/// <summary>The game's own types, in the order offered (the most useful first).</summary>
		public static readonly IReadOnlyList<string> GameOrder = new[] { "DistanceToTarget", "HealthMissingRelativeToValue", "UnitsAffected", "TargetHasModifier", "UnitStat", "UnitStateOn", "UnitsSurrounding", "PathDistance", "NumberOfFreeHexesAroundHex", "InfluenceMap", "CurrentHealth", "UnitID", "Random", "DistanceToCamera" };

		private static AbilityParser parser;

		/// <summary>The game's parser, made once (making it takes a moment); Forget makes it again (a mod's C# added a type).</summary>
		private static AbilityParser Parser => parser ?? (parser = new AbilityParser());

		/// <summary>Forgets the parser made, so a mod's C# types show next time.</summary>
		public static void Forget()
		{
			parser = null;
		}

		/// <summary>The types the parser knows: the game's in GameOrder, then a mod's, by name.</summary>
		public static IReadOnlyList<string> All
		{
			get
			{
				Dictionary<string, ParseConfig> sources = Parser.aiConsiderationSources;
				return GameOrder.Where(sources.ContainsKey).Concat(sources.Keys.Where(k => !GameOrder.Contains(k)).OrderBy(k => k, StringComparer.Ordinal)).ToList();
			}
		}

		/// <summary>Whether the parser knows a type.</summary>
		public static bool Known(string type)
		{
			return type != null && Parser.aiConsiderationSources.ContainsKey(type);
		}

		/// <summary>Whether a type is one of the game's own (else a mod's C#).</summary>
		public static bool OfTheGame(string type)
		{
			return GameOrder.Contains(type);
		}

		/// <summary>A type's parameters as the parser reads them, in its order; none for a type it doesn't know.</summary>
		public static List<AiParameter> ParametersOf(string type)
		{
			if (type == null || !Parser.aiConsiderationSources.TryGetValue(type, out ParseConfig config) || config.parameters == null)
			{
				return new List<AiParameter>();
			}
			return config.parameters.Select(p => new AiParameter { Name = p.Key, Required = !p.Value.optional && p.Value.defaultValue == null, Default = p.Value.defaultValue, Kind = p.Value.kind }).ToList();
		}

		/// <summary>The curve a new consideration of a type starts with (the shape the game's brains give it most).</summary>
		public static string UsualCurve(string type)
		{
			switch (type)
			{
				case "DistanceToTarget":
				case "PathDistance":
				case "DistanceToCamera":
					return "Linear|-0.1|1|1|0";
				case "TargetHasModifier":
				case "UnitStateOn":
					return "Linear|-1|1|1|0";
				case "Random":
					return "Linear|0.01|1|0.99|0";
				default:
					return "Linear|1|1|0|0";
			}
		}

		/// <summary>The parameters a new consideration of a type starts with: those the game needs, each given what the game's brains give it most (a modifier's name: the ability's own, when it has one).</summary>
		public static List<(string name, OrderedJson value)> UsualParams(string type, string modifier = null)
		{
			List<(string, OrderedJson)> given = new List<(string, OrderedJson)>();
			switch (type)
			{
				case "DistanceToTarget":
				case "PathDistance":
				case "DistanceToCamera":
					given.Add(("MaxRange", AiBrain.Number(10)));
					break;
				case "UnitsAffected":
					given.Add(("TeamFilter", OrderedJson.String("TEAM_ENEMY")));
					given.Add(("Max", AiBrain.Number(4)));
					break;
				case "UnitsSurrounding":
					given.Add(("TeamFilter", OrderedJson.String("TEAM_ENEMY")));
					given.Add(("Max", AiBrain.Number(3)));
					given.Add(("Range", AiBrain.Number(1)));
					break;
				case "TargetHasModifier":
					given.Add(("ModifierName", OrderedJson.String(string.IsNullOrEmpty(modifier) ? "its_modifier" : modifier)));
					break;
				case "UnitStat":
					given.Add(("Stat", OrderedJson.String("#health")));
					given.Add(("Min", AiBrain.Number(0)));
					given.Add(("Max", AiBrain.Number(20)));
					break;
				case "UnitStateOn":
					given.Add(("State", OrderedJson.String("#STUNNED")));
					break;
				case "NumberOfFreeHexesAroundHex":
					given.Add(("Max", AiBrain.Number(6)));
					break;
				case "InfluenceMap":
					given.Add(("MapId", OrderedJson.String("#Desire")));
					given.Add(("Max", AiBrain.Number(5)));
					break;
				case "CurrentHealth":
					given.Add(("Health", AiBrain.Number(1)));
					break;
				case "UnitID":
					given.Add(("ID", AiBrain.Number(0)));
					break;
			}
			foreach (AiParameter needed in ParametersOf(type).Where(p => p.Required && given.All(g => g.Item1 != p.Name)))
			{
				given.Add((needed.Name, AiBrain.Number(1)));
			}
			return given;
		}

		/// <summary>A new consideration of a type: its usual curve and parameters.</summary>
		public static OrderedJson NewConsideration(string type, string modifier = null)
		{
			return AiBrain.Consideration(type, UsualCurve(type), UsualParams(type, modifier).ToArray());
		}

		/// <summary>The consideration types that read their target unit (unless told to look at the AI's own unit), which an ability aimed at a hex hasn't (the game's own code throws on it).</summary>
		public static readonly IReadOnlyCollection<string> ReadTarget = new HashSet<string> { "TargetHasModifier", "HealthMissingRelativeToValue", "UnitStateOn", "UnitStat", "CurrentHealth", "UnitID" };

		/// <summary>Whether a consideration reads its target unit (a type of ReadTarget not set to look at its own unit).</summary>
		public static bool LooksAtTarget(AiConsideration consideration)
		{
			return consideration != null && ReadTarget.Contains(consideration.Type) && (consideration.Param("Owner") ?? "0").Trim() != "1";
		}

		/// <summary>The problems a brain has, those keeping the ability from loading first: not a brain, no weight, an unknown type, a curve the game can't read, a needed parameter left out, anything else the game's parser refuses; for an ability aimed at a hex (atHex), each part looking at its target, which breaks the enemy's turn; then none switched on (never picked) and a weight of 0 (never picked on its own).</summary>
		public static List<AiProblem> Problems(AiBrain brain, bool atHex = false)
		{
			List<AiProblem> found = new List<AiProblem>();
			if (brain == null)
			{
				found.Add(new AiProblem { Code = AiProblems.NotABrain, Breaks = true });
				return found;
			}
			if (brain.Weight == null)
			{
				found.Add(new AiProblem { Code = AiProblems.NoWeight, Breaks = true });
			}
			foreach (AiConsideration consideration in brain.Used)
			{
				if (!Known(consideration.Type))
				{
					found.Add(new AiProblem { Code = AiProblems.UnknownType, Consideration = consideration.Name, Value = consideration.Type ?? "", Breaks = true });
					continue;
				}
				if (consideration.Curve == null)
				{
					found.Add(new AiProblem { Code = AiProblems.BadCurve, Consideration = consideration.Name, Value = consideration.CurveText ?? "", Breaks = true });
				}
				foreach (AiParameter needed in ParametersOf(consideration.Type).Where(p => p.Required && consideration.Params?[p.Name] == null))
				{
					found.Add(new AiProblem { Code = AiProblems.MissingParam, Consideration = consideration.Name, Value = needed.Name, Breaks = true });
				}
			}
			if (found.Count == 0)
			{
				string refused = Refusal(brain);
				if (refused != null)
				{
					found.Add(new AiProblem { Code = AiProblems.Unreadable, Value = refused, Breaks = true });
				}
			}
			if (atHex)
			{
				foreach (AiConsideration consideration in brain.Used.Where(LooksAtTarget))
				{
					found.Add(new AiProblem { Code = AiProblems.NeedsTarget, Consideration = consideration.Name, Value = consideration.Type, Breaks = true });
				}
			}
			if (brain.Used.Count == 0)
			{
				found.Add(new AiProblem { Code = AiProblems.NoConsiderations });
			}
			else if (brain.Weight is double weight && weight <= 0)
			{
				found.Add(new AiProblem { Code = AiProblems.ZeroWeight });
			}
			return found;
		}

		/// <summary>Whether the game reads a brain (no problem keeping its ability from loading).</summary>
		public static bool Readable(AiBrain brain)
		{
			return Problems(brain).All(p => !p.Breaks);
		}

		/// <summary>The game's parser's message reading a brain, or null when it reads it.</summary>
		private static string Refusal(AiBrain brain)
		{
			ILogHandler console = Debug.unityLogger.logHandler;
			Debug.unityLogger.logHandler = new Quiet();
			try
			{
				KeyValue[] read = KeyValuesJson.Read("{\"AIConfigB\": " + brain.Json + "}");
				KeyValue kv = read.FirstOrDefault(r => r.Key == "AIConfigB") ?? read.FirstOrDefault()?["AIConfigB"];
				if (kv == null)
				{
					return "not an object";
				}
				Parser.ParseBrain(kv);
				return null;
			}
			catch (Exception exception)
			{
				return (exception.InnerException ?? exception).Message;
			}
			finally
			{
				Debug.unityLogger.logHandler = console;
			}
		}

		/// <summary>A log handler that keeps nothing (the parser's own complaints while a brain is tried).</summary>
		private sealed class Quiet : ILogHandler
		{
			public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
			{
			}

			public void LogException(Exception exception, UnityEngine.Object context)
			{
			}
		}
	}
}
