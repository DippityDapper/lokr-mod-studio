using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;
using Lokr.Studio.Scripts;

namespace Lokr.Studio
{
	public sealed partial class AbilityEditor
	{
		/// <summary>The checks of its own C# actions (ScriptChecks: the mod's C# not compiling, the action's file's warnings) as the screen's checks word them, worst first; none for an ability without C# actions of its mod.</summary>
		public List<ScreenProblem> ScriptProblems()
		{
			List<ScreenProblem> problems = new List<ScreenProblem>();
			if (!Draft.IsAdvanced || ScriptCompile.Sources(ModRoot).Count == 0)
			{
				return problems;
			}
			OrderedJson json = AbilityJson.Write(Draft);
			foreach (AdvancedProblem problem in ScriptChecks.Of(json, AdvancedFormat.Current, ScriptCompile.Of(ModRoot)))
			{
				problems.Add(new ScreenProblem { Text = StudioText.Sentence(ScriptChecks.Words(problem)), Error = problem.Level == ProblemLevel.Error });
			}
			return problems.OrderBy(p => p.Error ? 0 : 1).ToList();
		}
	}
}
