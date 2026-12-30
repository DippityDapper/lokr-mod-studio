using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio.Scripts
{
	/// <summary>The checks of an ability's own C# actions (actions its mod's C# declares, [AbilityActionType]): the mod's C# not compiling (the game then leaves all of it out, so the action isn't there: said in place of "the game has no action", whose closest-name fix would rename it to one of the game's), and the compiler's warnings in the action's file; each placed at the action, so it shows on its card in Advanced, in the ability's checks and on its block in the flow view.</summary>
	public static class ScriptChecks
	{
		/// <summary>The mod's C# doesn't compile, so the game leaves the action out (values: action, file, errors, first: the first error in words, line).</summary>
		public const string DoesntCompile = "csharp_doesnt_compile";

		/// <summary>The action's file compiles with warnings (values: action, file, warnings, first, line).</summary>
		public const string Warnings = "csharp_warnings";

		/// <summary>The problems of an ability's JSON with its mod's C# actions' checked: the advanced checks given, without "the game has no action" for an action its mod's C# declares but doesn't compile, and with this module's problems; as given when the mod has no C#.</summary>
		public static List<AdvancedProblem> With(List<AdvancedProblem> problems, OrderedJson ability, AdvancedFormat format, string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot) || ScriptCompile.Sources(modRoot).Count == 0)
			{
				return problems;
			}
			List<AdvancedProblem> own = Of(ability, format, ScriptCompile.Of(modRoot));
			if (own.Count == 0)
			{
				return problems;
			}
			HashSet<string> placed = new HashSet<string>(own.Where(p => p.Code == DoesntCompile).Select(p => p.Path.ToString()), StringComparer.Ordinal);
			return problems.Where(p => p.Code != AdvancedChecks.UnknownAction || !placed.Contains(p.Path.ToString())).Concat(own).ToList();
		}

		/// <summary>This module's problems of an ability against its mod's C# as last compiled.</summary>
		public static List<AdvancedProblem> Of(OrderedJson ability, AdvancedFormat format, ScriptResult result)
		{
			List<AdvancedProblem> problems = new List<AdvancedProblem>();
			if (result == null || !result.HasScripts)
			{
				return problems;
			}
			Finder finder = new Finder();
			AdvancedWalk.Walk(ability, finder, format);
			foreach ((JsonPath path, string name) in finder.Found)
			{
				ScriptAction declared = result.Action(name);
				if (declared == null)
				{
					continue;
				}
				ScriptMessage first = result.Messages.FirstOrDefault(m => m.Level == ScriptLevel.Error && m.File == declared.File) ?? result.Messages.FirstOrDefault(m => m.Level == ScriptLevel.Error);
				if (!result.Ok)
				{
					problems.Add(new AdvancedProblem
					{
						Code = DoesntCompile,
						Level = ProblemLevel.Error,
						Path = path,
						Values = { ("action", name), ("file", declared.File), ("errors", result.Failed != null ? "1" : result.Errors.ToString()), ("first", first != null ? first.Text : result.Failed ?? ""), ("where", first?.File ?? ""), ("line", first != null ? first.Line.ToString() : "") }
					});
					continue;
				}
				List<ScriptMessage> warnings = result.In(declared.File).Where(m => m.Level == ScriptLevel.Warning).ToList();
				if (warnings.Count > 0)
				{
					problems.Add(new AdvancedProblem
					{
						Code = Warnings,
						Level = ProblemLevel.Warning,
						Path = path,
						Values = { ("action", name), ("file", declared.File), ("warnings", warnings.Count.ToString()), ("first", warnings[0].Text), ("where", warnings[0].File ?? ""), ("line", warnings[0].Line.ToString()) }
					});
				}
			}
			return problems;
		}

		/// <summary>A problem of this module in words, or null for another's.</summary>
		public static string Words(AdvancedProblem problem)
		{
			string where = problem.Value("line").Length > 0 ? StudioText.Get("csharp.check.where", ("file", problem.Value("where")), ("line", problem.Value("line"))) : problem.Value("where");
			switch (problem.Code)
			{
				case DoesntCompile:
					int errors = int.TryParse(problem.Value("errors"), out int count) ? count : 1;
					return StudioText.Plural("csharp.check.doesnt_compile", errors, ("action", problem.Value("action")), ("where", where), ("first", problem.Value("first")));
				case Warnings:
					int warnings = int.TryParse(problem.Value("warnings"), out int many) ? many : 1;
					return StudioText.Plural("csharp.check.warnings", warnings, ("action", problem.Value("action")), ("where", where), ("first", problem.Value("first")));
				default:
					return null;
			}
		}

		/// <summary>Finds every action that is switched on, with where it is.</summary>
		private sealed class Finder : IAbilityVisitor
		{
			public readonly List<(JsonPath, string)> Found = new List<(JsonPath, string)>();

			public void Action(JsonPath path, string name, ActionSpec spec, OrderedJson parameters, WalkScope scope)
			{
				if (!name.StartsWith(AdvancedFormat.Off, StringComparison.Ordinal))
				{
					Found.Add((path, name));
				}
			}

			public void Expression(JsonPath path, string text, ParamSpec spec, string action, WalkScope scope)
			{
			}
		}
	}
}
