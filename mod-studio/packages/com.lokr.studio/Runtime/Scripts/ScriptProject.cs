using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using Ironhide.Legends.Model.Content;

namespace Lokr.Studio.Scripts
{
	/// <summary>The project file written beside a mod's C# (scripts/&lt;mod id&gt;.csproj) so the modder's code editor knows the game's code (completion, errors as they type), as the kit had through Unity: an SDK project of C# 8 compiling the mod's scripts (its root's and its packages') against the assemblies the game compiles mods against (ScriptCompile.References: the game's in the program's own copy), its build files kept in source/studio/csharp (which the game never reads, so nothing the editor makes is compiled into the mod). Written again whenever a script is opened, so it follows the program.</summary>
	public static class ScriptProject
	{
		/// <summary>Where the editor's build files go, from the scripts folder.</summary>
		public const string BuildFolder = "../" + ModFolders.Source + "/studio/csharp/";

		/// <summary>A mod's project file: scripts/&lt;its id&gt;.csproj.</summary>
		public static string FileOf(string modRoot, string modId)
		{
			return Path.Combine(modRoot, ModFolders.Scripts, (string.IsNullOrEmpty(modId) ? Path.GetFileName(modRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) : modId) + ".csproj");
		}

		/// <summary>The project file's text for a mod's id and the assembly files it compiles against.</summary>
		public static string Text(string modId, IEnumerable<string> references)
		{
			List<string> files = references.Where(f => !string.IsNullOrEmpty(f)).Distinct(StringComparer.Ordinal).ToList();
			string framework = files.FirstOrDefault(f => Path.GetFileName(f).Equals("mscorlib.dll", StringComparison.OrdinalIgnoreCase));
			StringBuilder text = new StringBuilder();
			text.Append("<Project>\n");
			text.Append("  <!-- Written by LoKR Mod Studio so your code editor knows the game's code. Mod Studio writes it again when it opens a script, and the game never reads it: the game compiles every .cs file in scripts/ itself. -->\n");
			text.Append("  <PropertyGroup>\n");
			text.Append("    <BaseIntermediateOutputPath>").Append(BuildFolder).Append("obj/</BaseIntermediateOutputPath>\n");
			text.Append("  </PropertyGroup>\n");
			text.Append("  <Import Project=\"Sdk.props\" Sdk=\"Microsoft.NET.Sdk\" />\n");
			text.Append("  <PropertyGroup>\n");
			text.Append("    <TargetFramework>net471</TargetFramework>\n");
			text.Append("    <LangVersion>8.0</LangVersion>\n");
			text.Append("    <AssemblyName>").Append(Escape(ModScripts.AssemblyPrefix + modId)).Append("</AssemblyName>\n");
			text.Append("    <OutputPath>").Append(BuildFolder).Append("bin/</OutputPath>\n");
			text.Append("    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>\n");
			text.Append("    <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>\n");
			text.Append("    <NoStdLib>true</NoStdLib>\n");
			text.Append("    <AutomaticallyUseReferenceAssemblyPackages>false</AutomaticallyUseReferenceAssemblyPackages>\n");
			if (framework != null)
			{
				text.Append("    <FrameworkPathOverride>").Append(Escape(Path.GetDirectoryName(framework))).Append("</FrameworkPathOverride>\n");
			}
			text.Append("    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>\n");
			text.Append("    <GenerateTargetFrameworkAttribute>false</GenerateTargetFrameworkAttribute>\n");
			text.Append("    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>\n");
			text.Append("  </PropertyGroup>\n");
			text.Append("  <ItemGroup>\n");
			text.Append("    <Compile Include=\"**/*.cs\" />\n");
			text.Append("    <Compile Include=\"../packages/*/scripts/**/*.cs\" />\n");
			text.Append("  </ItemGroup>\n");
			text.Append("  <ItemGroup>\n");
			foreach (string file in files)
			{
				text.Append("    <Reference Include=\"").Append(Escape(Path.GetFileNameWithoutExtension(file))).Append("\"><HintPath>").Append(Escape(file)).Append("</HintPath><Private>false</Private></Reference>\n");
			}
			text.Append("  </ItemGroup>\n");
			text.Append("  <Import Project=\"Sdk.targets\" Sdk=\"Microsoft.NET.Sdk\" />\n");
			text.Append("</Project>\n");
			return text.ToString();
		}

		/// <summary>Writes a mod's project file (main thread: the references are the content set in use's), unless it holds that already; returns its path, or null when it couldn't be written.</summary>
		public static string Write(string modRoot, string modId)
		{
			string path = FileOf(modRoot, modId);
			try
			{
				string text = Text(modId, ScriptCompile.References(modRoot).Files);
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				if (!File.Exists(path) || File.ReadAllText(path) != text)
				{
					File.WriteAllText(path, text);
				}
				return path;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
				UnityEngine.Debug.LogWarning("STUDIO_SCRIPTS couldn't write " + path + ": " + exception.Message);
				return null;
			}
		}

		/// <summary>The assembly files a project file names (its HintPaths), in its order.</summary>
		public static List<string> HintPaths(string projectText)
		{
			return Regex.Matches(projectText ?? "", "<HintPath>([^<]*)</HintPath>").Cast<Match>().Select(m => Unescape(m.Groups[1].Value)).ToList();
		}

		private static string Escape(string text)
		{
			return SecurityElement.Escape(text ?? "");
		}

		private static string Unescape(string text)
		{
			return text.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
		}
	}
}
