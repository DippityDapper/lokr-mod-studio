using System.IO;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Scripts;

namespace Lokr.Studio
{
	public sealed partial class AbilitySentenceScreen
	{
		private ScriptWatch scriptWatch;

		/// <summary>Each frame: watches the mod's C# (ScriptWatch); compiled again after a save, the content is read again with it (the stage then casts with the mod's new C#), the advanced view made again with its format (an action's new parameters shown as fields) and its problems, and the ability played again when Play after every change is on. now compiles at once (tests, outside Play mode).</summary>
		public void PollScripts(bool now = false)
		{
			if (editor == null || modRoot == null)
			{
				return;
			}
			if (scriptWatch == null || scriptWatch.ModRoot != ScriptCompile.Key(modRoot))
			{
				if (scriptWatch != null)
				{
					scriptWatch.Compiled -= ScriptsCompiled;
				}
				scriptWatch = ScriptWatch.For(modRoot);
				scriptWatch.Compiled += ScriptsCompiled;
			}
			if (now)
			{
				scriptWatch.Now();
				return;
			}
			scriptWatch.Poll();
		}

		/// <summary>The mod's C# compiled again after a change: read into the content with the ability's next read (one read), the outline and problems made again with the content's format after it, and the screen laid out and played again as after any change.</summary>
		private void ScriptsCompiled(ScriptResult result)
		{
			if (app == null || app.Page != this)
			{
				scriptWatch.Compiled -= ScriptsCompiled;
				scriptWatch = null;
				return;
			}
			if (live == null || editor == null)
			{
				return;
			}
			live.Changed(new[] { Path.Combine(modRoot, ModFolders.Scripts, "changed.cs") });
			Recast(replay);
			advanced?.Reread();
			if (sentenceBox != null)
			{
				FillSentence(null);
				FillChecks();
				FillReadout();
				Refresh();
				Relayout();
			}
			StudioEvents.Raise("ability.csharp_compiled", ("errors", result.Errors), ("warnings", result.Warnings));
		}
	}
}
