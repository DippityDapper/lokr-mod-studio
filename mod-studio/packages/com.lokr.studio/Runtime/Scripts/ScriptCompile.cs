using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Lokr.Studio.Scripts
{
	/// <summary>How bad a compiler message is.</summary>
	public enum ScriptLevel
	{
		Error,
		Warning
	}

	/// <summary>One message of the compiler about a mod's C#: the file (its path from the mod's folder, as the game names it), line and column (from 1), how many letters it is about, its code (CS1002), its words and how bad it is.</summary>
	public sealed class ScriptMessage
	{
		/// <summary>The file, from the mod's folder with / between folders (scripts/DrainLife.cs), or null for a message about no file.</summary>
		public string File;

		/// <summary>Its line, from 1 (0 for none).</summary>
		public int Line;

		/// <summary>Its column, from 1 (0 for none).</summary>
		public int Column;

		/// <summary>How many letters it is about (at least 1 where it has a place).</summary>
		public int Length;

		/// <summary>The compiler's code (CS1002).</summary>
		public string Code;

		/// <summary>The compiler's words.</summary>
		public string Text;

		/// <summary>How bad it is.</summary>
		public ScriptLevel Level;

		/// <summary>As the game's content report writes it: "scripts/Foo.cs(8,11): error CS0103: words".</summary>
		public override string ToString()
		{
			string where = File == null ? "" : File + "(" + Line + "," + Column + "): ";
			return where + (Level == ScriptLevel.Error ? "error " : "warning ") + Code + ": " + Text;
		}
	}

	/// <summary>An ability action a mod's C# declares ([AbilityActionType("Name")] on a class), found in its source whether it compiles or not: its name, its class, the file and the line of the class, and its parameters as its GetParseConfig writes them out.</summary>
	public sealed class ScriptAction
	{
		/// <summary>The action's name in ability files.</summary>
		public string Name;

		/// <summary>The class's name.</summary>
		public string ClassName;

		/// <summary>The file it is in, from the mod's folder.</summary>
		public string File;

		/// <summary>The class's line, from 1.</summary>
		public int Line;

		/// <summary>The line of its Execute method's first statement (where a modder starts writing), from 1; the class's line when it has none.</summary>
		public int BodyLine;

		/// <summary>What it does, as its class's /// summary says (plain words), or null.</summary>
		public string Summary;

		/// <summary>Its parameters as its static GetParseConfig writes them out (each one's kind, default, whether it may be left out and its description, read from the source as the game would get them), or null when it has none that can be read without running it.</summary>
		public Ironhide.Legends.Model.Common.Parsers.ParseConfig Config;
	}

	/// <summary>A mod's C# compiled as the game compiles it (ScriptCompile): its files, the compiler's errors and warnings, the ability actions it declares, how long it took and what its files were when it was compiled.</summary>
	public sealed class ScriptResult
	{
		/// <summary>The mod's folder.</summary>
		public string ModRoot;

		/// <summary>Its C# files, from the mod's folder, in the game's order.</summary>
		public List<string> Files = new List<string>();

		/// <summary>The compiler's errors and warnings, errors first, each file's in line order.</summary>
		public List<ScriptMessage> Messages = new List<ScriptMessage>();

		/// <summary>The ability actions its C# declares.</summary>
		public List<ScriptAction> Actions = new List<ScriptAction>();

		/// <summary>The files' sizes and times when it was compiled (ScriptCompile.Stamp).</summary>
		public string Stamp;

		/// <summary>When it was compiled (UTC).</summary>
		public DateTime At;

		/// <summary>How long the compile took, in milliseconds.</summary>
		public double Ms;

		/// <summary>Why it couldn't be compiled at all (the compiler couldn't be run), or null.</summary>
		public string Failed;

		/// <summary>Whether the mod has C# files.</summary>
		public bool HasScripts => Files.Count > 0;

		/// <summary>Whether it compiles (no errors): the game then loads it.</summary>
		public bool Ok => Failed == null && Errors == 0;

		/// <summary>How many errors.</summary>
		public int Errors => Messages.Count(m => m.Level == ScriptLevel.Error);

		/// <summary>How many warnings.</summary>
		public int Warnings => Messages.Count(m => m.Level == ScriptLevel.Warning);

		/// <summary>The messages about one file (from the mod's folder).</summary>
		public IEnumerable<ScriptMessage> In(string file)
		{
			return Messages.Where(m => string.Equals(m.File, file, StringComparison.Ordinal));
		}

		/// <summary>The action of a name its C# declares, or null.</summary>
		public ScriptAction Action(string name)
		{
			return Actions.FirstOrDefault(a => a.Name == name);
		}
	}

	/// <summary>What a mod's C# is compiled against, gathered on the main thread (the content set in use is the program's): the game's assembly files (every loaded assembly with a file but mods' and the compiler's, as the game's ModScripts takes them) and the images of the mods loaded before it in that content.</summary>
	public sealed class ScriptReferences
	{
		/// <summary>The game's assemblies' files, in name order.</summary>
		public List<string> Files = new List<string>();

		/// <summary>The compiled mods loaded before it, as their images.</summary>
		public List<byte[]> Mods = new List<byte[]>();
	}

	/// <summary>Compiles a mod's C# as the game does when it loads it (the game's ModScripts: every scripts/**/*.cs at the mod's root and in its packages in ordinal order, C# 8, one library, release, against the game's assemblies and the mods loaded before it), with Roslyn, to give the modder every error and warning on its line; nothing is loaded (the content set compiles and loads it itself). Results are kept per mod until its files change (Of); Compile itself is safe on a worker thread.</summary>
	public static class ScriptCompile
	{
		private static readonly Dictionary<string, ScriptResult> Kept = new Dictionary<string, ScriptResult>(StringComparer.Ordinal);

		private static readonly Dictionary<string, MetadataReference> FileReferences = new Dictionary<string, MetadataReference>(StringComparer.Ordinal);

		private static readonly object Lock = new object();

		/// <summary>A mod's C# files (full paths, and from the mod's folder with / between folders), in the order the game compiles them.</summary>
		public static List<(string relative, string full)> Sources(string modRoot)
		{
			List<(string, string)> sources = new List<(string, string)>();
			if (string.IsNullOrEmpty(modRoot) || !Directory.Exists(modRoot))
			{
				return sources;
			}
			string root = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			foreach (string folder in ModFolders.In(root, ModFolders.Scripts))
			{
				foreach (string file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
				{
					sources.Add((file.Substring(root.Length).Replace('\\', '/').TrimStart('/'), file));
				}
			}
			return sources;
		}

		/// <summary>The sizes and last write times of a mod's C# files, to the nanosecond the file system keeps (ArtFileTimes): it changes when a file is saved, added or taken away.</summary>
		public static string Stamp(string modRoot)
		{
			StringBuilder stamp = new StringBuilder();
			foreach ((string relative, string full) in Sources(modRoot))
			{
				ArtFileTimes.Get(full, out long size, out long ticks);
				stamp.Append(relative).Append(':').Append(size).Append(':').Append(ticks).Append('|');
			}
			return stamp.ToString();
		}

		/// <summary>What a mod's C# compiles against in the content set in use (main thread): the game's assemblies, and the mods loaded before it whose C# compiled there.</summary>
		public static ScriptReferences References(string modRoot)
		{
			ScriptReferences references = new ScriptReferences();
			references.Files.AddRange(GameAssemblies().Select(a => a.Location));
			references.Mods.AddRange(EarlierMods(modRoot));
			return references;
		}

		/// <summary>The loaded assemblies mods compile against, as the game's ModScripts takes them: everything with a file, minus mods' and duplicates, by name.</summary>
		public static List<Assembly> GameAssemblies()
		{
			return AppDomain.CurrentDomain.GetAssemblies()
				.Where(a => !a.IsDynamic && !string.IsNullOrEmpty(Location(a)) && !a.GetName().Name.StartsWith(ModScripts.AssemblyPrefix, StringComparison.Ordinal))
				.GroupBy(a => a.GetName().Name)
				.Select(g => g.First())
				.OrderBy(a => a.GetName().Name, StringComparer.Ordinal)
				.ToList();
		}

		private static string Location(Assembly assembly)
		{
			try
			{
				return assembly.Location;
			}
			catch (NotSupportedException)
			{
				return null;
			}
		}

		/// <summary>The images of the compiled mods loaded before a mod in the content set in use (the game keeps them to compile later mods against; read from its ModScripts), or none when they can't be read.</summary>
		private static IEnumerable<byte[]> EarlierMods(string modRoot)
		{
			List<byte[]> images = new List<byte[]>();
			try
			{
				string full = Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
				List<ModPack> loaded = ContentFileSystem.Mods.Where(m => m.Loaded).ToList();
				int at = loaded.FindIndex(m => string.Equals(Path.GetFullPath(m.root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), full, StringComparison.Ordinal));
				if (at <= 0)
				{
					return images;
				}
				HashSet<string> before = new HashSet<string>(loaded.Take(at).Select(m => m.Id), StringComparer.Ordinal);
				List<Assembly> earlier = ModScripts.Active.Where(a => before.Contains(ModScripts.ModOf(a) ?? "")).ToList();
				FieldInfo kept = typeof(ModScripts).GetField("byHash", BindingFlags.NonPublic | BindingFlags.Static);
				if (earlier.Count == 0 || !(kept?.GetValue(null) is IDictionary table))
				{
					return images;
				}
				foreach (object value in table.Values)
				{
					FieldInfo assembly = value.GetType().GetField("assembly");
					FieldInfo image = value.GetType().GetField("image");
					if (assembly?.GetValue(value) is Assembly made && earlier.Contains(made) && image?.GetValue(value) is byte[] bytes)
					{
						images.Add(bytes);
					}
				}
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("STUDIO_SCRIPTS couldn't read the mods loaded before " + modRoot + ": " + exception.Message);
			}
			return images;
		}

		/// <summary>A mod's C# compiled now as the game does (any thread), against these references; the result says what the compiler found and which actions it declares.</summary>
		public static ScriptResult Compile(string modRoot, ScriptReferences references)
		{
			Stopwatch watch = Stopwatch.StartNew();
			ScriptResult result = new ScriptResult { ModRoot = modRoot, At = DateTime.UtcNow, Stamp = Stamp(modRoot) };
			List<(string relative, string full)> sources = Sources(modRoot);
			result.Files.AddRange(sources.Select(s => s.relative));
			if (sources.Count == 0)
			{
				return result;
			}
			try
			{
				CSharpParseOptions parse = new CSharpParseOptions(LanguageVersion.CSharp8);
				List<SyntaxTree> trees = sources.Select(s => CSharpSyntaxTree.ParseText(Read(s.full), parse, s.relative, Encoding.UTF8)).ToList();
				foreach (SyntaxTree tree in trees)
				{
					result.Actions.AddRange(ActionsIn(tree));
				}
				CSharpCompilation compilation = CSharpCompilation.Create(
					ModScripts.AssemblyPrefix + "studio." + Path.GetFileName(modRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
					trees,
					MetadataOf(references),
					new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release, assemblyIdentityComparer: DesktopAssemblyIdentityComparer.Default));
				IEnumerable<Diagnostic> found;
				using (MemoryStream output = new MemoryStream())
				{
					found = compilation.Emit(output).Diagnostics;
				}
				result.Messages.AddRange(found.Where(d => d.Severity == DiagnosticSeverity.Error || d.Severity == DiagnosticSeverity.Warning && !d.IsSuppressed).Select(MessageOf).Distinct(new SameMessage()).OrderBy(m => m.Level).ThenBy(m => m.File ?? "", StringComparer.Ordinal).ThenBy(m => m.Line).ThenBy(m => m.Column));
			}
			catch (Exception exception)
			{
				result.Failed = exception.GetType().Name + ": " + exception.Message;
				UnityEngine.Debug.LogWarning("STUDIO_SCRIPTS couldn't compile " + modRoot + ": " + exception);
			}
			result.Ms = watch.Elapsed.TotalMilliseconds;
			return result;
		}

		/// <summary>A file's text, or "" when it can't be read (being saved: the next look reads it again).</summary>
		private static string Read(string path)
		{
			try
			{
				return File.ReadAllText(path);
			}
			catch (IOException)
			{
				return "";
			}
			catch (UnauthorizedAccessException)
			{
				return "";
			}
		}

		private static List<MetadataReference> MetadataOf(ScriptReferences references)
		{
			List<MetadataReference> made = new List<MetadataReference>();
			lock (Lock)
			{
				foreach (string file in references.Files)
				{
					if (!FileReferences.TryGetValue(file, out MetadataReference reference))
					{
						reference = MetadataReference.CreateFromFile(file);
						FileReferences[file] = reference;
					}
					made.Add(reference);
				}
			}
			made.AddRange(references.Mods.Select(image => (MetadataReference)MetadataReference.CreateFromImage(image)));
			return made;
		}

		private static ScriptMessage MessageOf(Diagnostic diagnostic)
		{
			ScriptMessage message = new ScriptMessage
			{
				Code = diagnostic.Id,
				Text = diagnostic.GetMessage(CultureInfo.InvariantCulture),
				Level = diagnostic.Severity == DiagnosticSeverity.Error ? ScriptLevel.Error : ScriptLevel.Warning
			};
			if (diagnostic.Location.IsInSource)
			{
				FileLinePositionSpan span = diagnostic.Location.GetLineSpan();
				message.File = span.Path;
				message.Line = span.StartLinePosition.Line + 1;
				message.Column = span.StartLinePosition.Character + 1;
				message.Length = Math.Max(1, span.EndLinePosition.Line == span.StartLinePosition.Line ? span.EndLinePosition.Character - span.StartLinePosition.Character : 1);
			}
			return message;
		}

		/// <summary>The ability actions a file declares: classes with [AbilityActionType("Name")] (the attribute by its short or full name, its first argument a string).</summary>
		public static IEnumerable<ScriptAction> ActionsIn(SyntaxTree tree)
		{
			foreach (ClassDeclarationSyntax type in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
			{
				foreach (AttributeSyntax attribute in type.AttributeLists.SelectMany(l => l.Attributes))
				{
					string name = attribute.Name.ToString();
					int dot = name.LastIndexOf('.');
					name = dot >= 0 ? name.Substring(dot + 1) : name;
					if (name != "AbilityActionType" && name != "AbilityActionTypeAttribute")
					{
						continue;
					}
					if (attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
					{
						MethodDeclarationSyntax execute = type.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(m => m.Identifier.Text == "Execute");
						SyntaxNode first = (SyntaxNode)execute?.Body?.Statements.FirstOrDefault() ?? execute;
						int line = type.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
						yield return new ScriptAction
						{
							Name = literal.Token.ValueText,
							ClassName = type.Identifier.Text,
							File = tree.FilePath,
							Line = line,
							BodyLine = first != null ? first.GetLocation().GetLineSpan().StartLinePosition.Line + 1 : line,
							Summary = SummaryOf(type),
							Config = DeclaredConfig(type)
						};
					}
				}
			}
		}

		/// <summary>An action class's parameters as its static GetParseConfig writes them out, read from its source without running it: the ParseConfig it returns, its parameters a Dictionary given with { "Name", new ParseConfig { ... } } or ["Name"] = new ParseConfig { ... }, each with its kind, defaultValue, description and optional when they are written as plain words (a string or true / false) and a GENERIC_OBJECT_EXPRESSION's object named in its extraParams; null when the class has no such method or no parameters can be read.</summary>
		public static Ironhide.Legends.Model.Common.Parsers.ParseConfig DeclaredConfig(ClassDeclarationSyntax type)
		{
			MethodDeclarationSyntax method = type.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(m => m.Identifier.Text == "GetParseConfig" && m.Modifiers.Any(SyntaxKind.StaticKeyword));
			SyntaxNode body = (SyntaxNode)method?.Body ?? method?.ExpressionBody;
			InitializerExpressionSyntax made = body?.DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Where(c => IsParseConfig(c.Type)).Select(c => c.Initializer).FirstOrDefault(i => i != null);
			if (made == null)
			{
				return null;
			}
			Dictionary<string, Ironhide.Legends.Model.Common.Parsers.ParseConfig> parameters = new Dictionary<string, Ironhide.Legends.Model.Common.Parsers.ParseConfig>(StringComparer.Ordinal);
			ExpressionSyntax given = Member(made, "parameters");
			InitializerExpressionSyntax list = (given as ObjectCreationExpressionSyntax)?.Initializer;
			foreach (ExpressionSyntax entry in list?.Expressions ?? new SeparatedSyntaxList<ExpressionSyntax>())
			{
				string name = null;
				ExpressionSyntax value = null;
				if (entry is InitializerExpressionSyntax pair && pair.Expressions.Count == 2)
				{
					name = Words(pair.Expressions[0]);
					value = pair.Expressions[1];
				}
				else if (entry is AssignmentExpressionSyntax assigned && assigned.Left is ImplicitElementAccessSyntax key && key.ArgumentList.Arguments.Count == 1)
				{
					name = Words(key.ArgumentList.Arguments[0].Expression);
					value = assigned.Right;
				}
				InitializerExpressionSyntax settings = value is ObjectCreationExpressionSyntax created && IsParseConfig(created.Type) ? created.Initializer : null;
				if (string.IsNullOrEmpty(name) || settings == null || parameters.ContainsKey(name))
				{
					continue;
				}
				Ironhide.Legends.Model.Common.Parsers.ParseConfig parameter = new Ironhide.Legends.Model.Common.Parsers.ParseConfig
				{
					kind = Words(Member(settings, "kind")),
					defaultValue = Words(Member(settings, "defaultValue")),
					description = Words(Member(settings, "description")),
					optional = Member(settings, "optional") is LiteralExpressionSyntax optional && optional.IsKind(SyntaxKind.TrueLiteralExpression)
				};
				string helper = (Member(settings, "extraParams") as ObjectCreationExpressionSyntax)?.Initializer?.Expressions.Select(Words).FirstOrDefault(w => w != null);
				if (helper != null)
				{
					parameter.extraParams = new List<object> { helper };
				}
				parameters[name] = parameter;
			}
			return parameters.Count == 0 ? null : new Ironhide.Legends.Model.Common.Parsers.ParseConfig { kind = Words(Member(made, "kind")), parameters = parameters, returnExpression = false };
		}

		private static bool IsParseConfig(TypeSyntax type)
		{
			string name = type?.ToString() ?? "";
			return name == "ParseConfig" || name.EndsWith(".ParseConfig", StringComparison.Ordinal);
		}

		/// <summary>The value an object initializer gives a member (name = value), or null.</summary>
		private static ExpressionSyntax Member(InitializerExpressionSyntax initializer, string member)
		{
			return initializer.Expressions.OfType<AssignmentExpressionSyntax>().FirstOrDefault(a => a.Left is IdentifierNameSyntax named && named.Identifier.Text == member)?.Right;
		}

		/// <summary>A string literal's words (or nameof(x)'s name), else null.</summary>
		private static string Words(ExpressionSyntax expression)
		{
			if (expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
			{
				return literal.Token.ValueText;
			}
			if (expression is InvocationExpressionSyntax call && call.Expression.ToString() == "nameof" && call.ArgumentList.Arguments.Count == 1)
			{
				string named = call.ArgumentList.Arguments[0].Expression.ToString();
				int dot = named.LastIndexOf('.');
				return dot >= 0 ? named.Substring(dot + 1) : named;
			}
			return null;
		}

		/// <summary>A declaration's /// summary as plain words (its tags taken out, its spaces and lines made single spaces), or null when it has none.</summary>
		public static string SummaryOf(SyntaxNode declaration)
		{
			string doc = string.Concat(declaration.GetLeadingTrivia().Where(t => t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia)).Select(t => t.ToFullString()));
			Match summary = Regex.Match(Regex.Replace(doc, "^\\s*///", "", RegexOptions.Multiline), "<summary>(.*?)</summary>", RegexOptions.Singleline);
			if (!summary.Success)
			{
				return null;
			}
			string words = Regex.Replace(Regex.Replace(summary.Groups[1].Value, "<[^>]*>", ""), "\\s+", " ").Trim();
			words = words.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
			return words.Length == 0 ? null : words;
		}

		/// <summary>The actions a mod's C# declares, read from its files without compiling (for a mod whose result isn't kept yet).</summary>
		public static List<ScriptAction> Declared(string modRoot)
		{
			CSharpParseOptions parse = new CSharpParseOptions(LanguageVersion.CSharp8);
			return Sources(modRoot).SelectMany(s => ActionsIn(CSharpSyntaxTree.ParseText(Read(s.full), parse, s.relative, Encoding.UTF8))).ToList();
		}

		/// <summary>A mod's C# as last compiled while its files stay the same, else compiled now (main thread: against the content set in use) and kept; null for a mod without C# files.</summary>
		public static ScriptResult Of(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot))
			{
				return null;
			}
			string key = Key(modRoot);
			string stamp = Stamp(modRoot);
			if (stamp.Length == 0)
			{
				return null;
			}
			lock (Lock)
			{
				if (Kept.TryGetValue(key, out ScriptResult kept) && kept.Stamp == stamp)
				{
					return kept;
				}
			}
			ScriptResult result = Compile(modRoot, References(modRoot));
			Keep(result);
			return result;
		}

		/// <summary>The result kept for a mod (whatever its files are now), or null.</summary>
		public static ScriptResult Last(string modRoot)
		{
			lock (Lock)
			{
				return !string.IsNullOrEmpty(modRoot) && Kept.TryGetValue(Key(modRoot), out ScriptResult kept) ? kept : null;
			}
		}

		/// <summary>Keeps a result as its mod's latest (a compile made elsewhere: the watcher's).</summary>
		public static void Keep(ScriptResult result)
		{
			if (result?.ModRoot == null)
			{
				return;
			}
			lock (Lock)
			{
				Kept[Key(result.ModRoot)] = result;
			}
		}

		/// <summary>Forgets a mod's kept result (every mod's when null).</summary>
		public static void Forget(string modRoot = null)
		{
			lock (Lock)
			{
				if (modRoot == null)
				{
					Kept.Clear();
				}
				else
				{
					Kept.Remove(Key(modRoot));
				}
			}
		}

		/// <summary>A mod folder's key: its full path without a separator at the end.</summary>
		public static string Key(string modRoot)
		{
			return Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		}

		/// <summary>Messages alike in file, place, code and words (a compiler may say one twice).</summary>
		private sealed class SameMessage : IEqualityComparer<ScriptMessage>
		{
			public bool Equals(ScriptMessage a, ScriptMessage b)
			{
				return a.File == b.File && a.Line == b.Line && a.Column == b.Column && a.Code == b.Code && a.Text == b.Text;
			}

			public int GetHashCode(ScriptMessage message)
			{
				return (message.File ?? "").GetHashCode() ^ message.Line ^ (message.Code ?? "").GetHashCode();
			}
		}
	}
}
