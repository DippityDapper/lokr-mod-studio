using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;

/// <summary>Writes a type-forwarding facade assembly (System.Runtime for Roslyn's System.Runtime.CompilerServices.Unsafe) from the game's own netstandard.dll: its forwards to the core libraries, under the facade's name, version and public key, so nothing is copied from Unity's Mono.</summary>
static class Facade
{
	static readonly string[] Targets = { "mscorlib", "System", "System.Core", "System.ComponentModel.Composition" };

	/// <summary>Writes OUT_DLL named NAME at VERSION with the public key of KEY_FROM's assembly (a game DLL with the token the references ask for), forwarding every type NETSTANDARD forwards to the core libraries.</summary>
	public static int Make(string netstandard, string keyFrom, string outPath, string name, string version)
	{
		byte[] key;
		using (var keyPe = new PEReader(File.OpenRead(keyFrom)))
		{
			var keyMd = keyPe.GetMetadataReader();
			key = keyMd.GetBlobBytes(keyMd.GetAssemblyDefinition().PublicKey);
		}
		using var pe = new PEReader(File.OpenRead(netstandard));
		var md = pe.GetMetadataReader();
		var b = new MetadataBuilder();
		var mvid = new Guid(SHA256.HashData(File.ReadAllBytes(netstandard).Concat(key).Concat(System.Text.Encoding.UTF8.GetBytes(name + version)).ToArray()).AsSpan(0, 16));
		b.AddModule(0, b.GetOrAddString(name + ".dll"), b.GetOrAddGuid(mvid), default, default);
		b.AddAssembly(b.GetOrAddString(name), Version.Parse(version), default, b.GetOrAddBlob(key), AssemblyFlags.PublicKey, AssemblyHashAlgorithm.Sha1);
		b.AddTypeDefinition(default, default, b.GetOrAddString("<Module>"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
		var refs = new Dictionary<AssemblyReferenceHandle, AssemblyReferenceHandle>();
		foreach (var h in md.AssemblyReferences)
		{
			var r = md.GetAssemblyReference(h);
			if (!Targets.Contains(md.GetString(r.Name))) continue;
			refs[h] = b.AddAssemblyReference(b.GetOrAddString(md.GetString(r.Name)), r.Version, r.Culture.IsNil ? default : b.GetOrAddString(md.GetString(r.Culture)),
				r.PublicKeyOrToken.IsNil ? default : b.GetOrAddBlob(md.GetBlobBytes(r.PublicKeyOrToken)), r.Flags, r.HashValue.IsNil ? default : b.GetOrAddBlob(md.GetBlobBytes(r.HashValue)));
		}
		var rows = new Dictionary<ExportedTypeHandle, ExportedTypeHandle>();
		var pending = md.ExportedTypes.ToList();
		int forwarded = 0;
		while (pending.Count > 0)
		{
			var next = new List<ExportedTypeHandle>();
			foreach (var h in pending)
			{
				var e = md.GetExportedType(h);
				EntityHandle implementation;
				if (e.Implementation.Kind == HandleKind.AssemblyReference)
				{
					if (!refs.TryGetValue((AssemblyReferenceHandle)e.Implementation, out var target)) continue;
					implementation = target;
				}
				else if (e.Implementation.Kind == HandleKind.ExportedType)
				{
					var outer = (ExportedTypeHandle)e.Implementation;
					if (!rows.TryGetValue(outer, out var mapped))
					{
						if (pending.Contains(outer) && !next.Contains(h)) next.Add(h);
						continue;
					}
					implementation = mapped;
				}
				else continue;
				rows[h] = b.AddExportedType(e.Attributes, b.GetOrAddString(md.GetString(e.Namespace)), b.GetOrAddString(md.GetString(e.Name)), implementation, 0);
				forwarded++;
			}
			if (next.Count == pending.Count) break;
			pending = next;
		}
		var builder = new ManagedPEBuilder(PEHeaderBuilder.CreateLibraryHeader(), new MetadataRootBuilder(b), new BlobBuilder(),
			deterministicIdProvider: content => new BlobContentId(mvid, 0x5e5e5e5e));
		var blob = new BlobBuilder();
		builder.Serialize(blob);
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
		File.WriteAllBytes(outPath, blob.ToArray());
		Console.WriteLine($"facade: {name} {version} written ({forwarded} types forwarded to {string.Join(", ", Targets)}), {new FileInfo(outPath).Length / 1024} KiB");
		return 0;
	}
}
