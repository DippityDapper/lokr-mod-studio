using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Text;

/// <summary>The builder's C# compiler without the .NET SDK (tools/unityless/compile.py --csc): csc's command line (response files, -out, -r, -define, -langversion, -nowarn, -debug, -deterministic, ...) read by Roslyn's own parser and compiled with the Roslyn the moddable game compiles mods' C# with (Assets/Plugins/Roslyn), run on the .NET runtime alone.</summary>
static class Program
{
	/// <summary>Compiles as csc does with these arguments; exit 0 when it compiled, 1 on errors (a failure of its own too, said as an error line).</summary>
	static int Main(string[] args)
	{
		try
		{
			return Compile(args);
		}
		catch (Exception error)
		{
			Console.WriteLine("lokr-csc: error LOKRCSC1: " + error.Message);
			return 1;
		}
	}

	/// <summary>Parses csc's command line, compiles and writes the assembly and its PDB; 0 when it compiled.</summary>
	static int Compile(string[] args)
	{
		var parsed = CSharpCommandLineParser.Default.Parse(args, Directory.GetCurrentDirectory(), null);
		var errors = parsed.Errors.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
		foreach (var d in parsed.Errors) Console.WriteLine(d.ToString());
		if (errors.Count > 0) return 1;
		if (parsed.DisplayLogo) Console.WriteLine("lokr-csc (Roslyn " + typeof(CSharpCompilation).Assembly.GetName().Version + ")");
		var trees = new List<SyntaxTree>();
		foreach (var file in parsed.SourceFiles)
		{
			using var stream = File.OpenRead(file.Path);
			var text = SourceText.From(stream, null, parsed.ChecksumAlgorithm, throwIfBinaryDetected: true);
			trees.Add(CSharpSyntaxTree.ParseText(text, parsed.ParseOptions, file.Path));
		}
		var references = parsed.MetadataReferences.Select(r => (MetadataReference)MetadataReference.CreateFromFile(r.Reference, r.Properties)).ToList();
		string name = Path.GetFileNameWithoutExtension(parsed.OutputFileName ?? parsed.CompilationName ?? "out");
		var options = parsed.CompilationOptions.WithAssemblyIdentityComparer(DesktopAssemblyIdentityComparer.Default);
		var compilation = CSharpCompilation.Create(parsed.CompilationName ?? name, trees, references, options);
		string output = Path.Combine(parsed.OutputDirectory, parsed.OutputFileName);
		string pdb = parsed.PdbPath ?? Path.ChangeExtension(output, ".pdb");
		bool withPdb = parsed.EmitPdb;
		var emitOptions = parsed.EmitOptions;
		if (withPdb) emitOptions = emitOptions.WithPdbFilePath(pdb);
		EmitResult result;
		using (var pe = new MemoryStream())
		using (var pdbStream = withPdb ? new MemoryStream() : null)
		{
			result = compilation.Emit(pe, pdbStream, options: emitOptions);
			if (result.Success)
			{
				File.WriteAllBytes(output, pe.ToArray());
				if (withPdb) File.WriteAllBytes(pdb, pdbStream.ToArray());
			}
		}
		foreach (var d in result.Diagnostics.Where(d => d.Severity != DiagnosticSeverity.Hidden))
			Console.WriteLine(d.ToString());
		return result.Success ? 0 : 1;
	}
}
