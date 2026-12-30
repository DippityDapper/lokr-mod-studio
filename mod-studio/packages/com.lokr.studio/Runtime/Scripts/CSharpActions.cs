using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Abilities;
using Lokr.Studio.Abilities.Advanced;

namespace Lokr.Studio.Scripts
{
	/// <summary>What adding a C# action did: the action's name, its script, the compile of the mod's C# after it was written, and the code editor it was opened in (in words; null: the computer's own program) or why it couldn't be opened.</summary>
	public sealed class CSharpAdded
	{
		/// <summary>The action's name in ability files.</summary>
		public string Name;

		/// <summary>Its script's full path.</summary>
		public string File;

		/// <summary>The mod's C# compiled with it.</summary>
		public ScriptResult Result;

		/// <summary>The code editor it was opened in, in words (null: the computer's own program for .cs files, or not opened).</summary>
		public string Editor;

		/// <summary>Why it couldn't be opened, or null.</summary>
		public string OpenProblem;
	}

	/// <summary>Adding a C# action of the mod's own to an ability (Advanced's "+ Add an action" picker, Add a C# action…, as the kit's AB22): its script written from the template into the mod's scripts/ (ScriptTemplates.Action) with the project file beside it (ScriptProject), compiled as the game does (ScriptCompile, kept as the mod's latest so the watch doesn't compile it again), the content told its C# changed (the session's ScriptsChanged: the screen's next read takes it, so the action is known with its parameters), the action put in the list with its parameters written (Target, the unit around it or %TARGET; Amount 3) and picked, and the script opened in the modder's code editor at its Execute method.</summary>
	public static class CSharpActions
	{
		/// <summary>The actions an ability's format has already (the game's and the loaded mods'), whose names a new action can't take.</summary>
		public static IEnumerable<string> Taken(AdvancedSession session)
		{
			return session.Format.Actions.Keys.Concat(session.Format.Objects.Keys);
		}

		/// <summary>Adds a new C# action named in words (made a C# name, ScriptTemplates.NameFrom) doing what line says to a list of an ability at a place (past the end: last), and opens its script unless open is false; null with why set when the name can't be used or the script can't be written.</summary>
		public static CSharpAdded Add(AdvancedSession session, JsonPath list, int index, string typedName, string line, bool open, out string why)
		{
			string modRoot = session.Editor.ModRoot;
			why = ScriptTemplates.ActionProblem(typedName, modRoot, Taken(session));
			if (why != null)
			{
				return null;
			}
			string name = ScriptTemplates.NameFrom(typedName);
			string modId = StudioMods.Read(modRoot)?.Id ?? Path.GetFileName(modRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			string file = ScriptTemplates.FileOf(modRoot, name);
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(file));
				File.WriteAllText(file, ScriptTemplates.Action(modId, name, line));
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				why = StudioText.Get("csharp.add.why.cant_write", ("path", file), ("why", exception.Message));
				return null;
			}
			ScriptProject.Write(modRoot, modId);
			ScriptResult result = ScriptCompile.Compile(modRoot, ScriptCompile.References(modRoot));
			ScriptCompile.Keep(result);
			ScriptWatch.For(modRoot).Took(result);
			session.TellScriptsChanged(new[] { file });
			OrderedJson now = session.Json;
			OrderedJson at = list.In(now);
			int place = Math.Max(0, Math.Min(index, at != null && at.IsArray ? at.Items.Count : 0));
			OrderedJson parameters = OrderedJson.Object().Set("Target", session.TargetAround(list) ?? "%TARGET").Set("Amount", 3);
			session.Apply(AdvancedEdits.Insert(now, list, place, OrderedJson.Object().Set(name, parameters)), OutlineKind.Action, list.Index(place).Key(name));
			CSharpAdded added = new CSharpAdded { Name = name, File = file, Result = result };
			if (open)
			{
				int bodyLine = result.Action(name)?.BodyLine ?? 1;
				added.OpenProblem = ScriptEditors.Open(modRoot, modId, file, bodyLine, out added.Editor);
			}
			StudioEvents.Raise("ability.csharp_added", ("action", name));
			return added;
		}
	}
}
