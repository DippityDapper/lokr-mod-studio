#pragma warning disable SYSLIB0050
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.Json;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

/// <summary>The no-Unity builder's data tool (tools/lokr-game.py): reads and patches a Unity 2020.3 player's data and runs the game's own converters, without Unity.</summary>
static class Program
{
	/// <summary>Runs one command.</summary>
	static int Main(string[] args)
	{
		if (args.Length == 0)
		{
			Console.WriteLine("commands: rioloads SHIPPED.json OUT.json DLL... | scripts DATA_DIR FILE... | layouts SHIPPED_MANAGED OURS_DIR DATA_DIR FILE... | add-text DATA_DIR OUT_DIR RESOURCES_DIR | resources DATA_DIR"
				+ " | kv BUILD_DIR MANAGED RESOURCES OUT [--localization] [--keep-first] | identity DATA_DIR PRODUCT [COMPANY] | marker BUILD_DIR MANAGED DATA_DIR PLATFORM | facade NETSTANDARD KEY_FROM OUT.dll NAME VERSION"
				+ " | apply-patches LIST.json GAME_DATA COPY_DATA | check-patches LIST.json GAME_DATA | types DLL | events GAME_DATA OURS_DIR | fields GAME_DATA OURS_DIR"
				+ " | bundle BUNDLE [FILTER] | bundle-find BUNDLE NAME | bundle-set BUNDLE OUT FILE PATHID PATH=VALUE... | objects BUNDLE CLASS [FILTER] | dump BUNDLE PATHID [FILE]"
				+ " | own-bundle-check BUNDLE GAME_DATA_DIR [LISTING] | sprite-sheets BUNDLE OUT.json");
			return 2;
		}
		switch (args[0])
		{
			case "rioloads": return RuntimeInitializeLoads(args[1], args[2], args.Skip(3).ToArray());
			case "scripts": return Scripts(args[1], args.Skip(2).ToArray());
			case "layouts": return Layouts(args[1], args[2], args[3], args.Skip(4).ToArray());
			case "add-text": return TextAssets.Add(args[1], args[2], args[3]);
			case "bundle-find": return Bundles.Find(args[1], args[2]);
			case "bundle-set": return Bundles.Set(args[1], args[2], int.Parse(args[3]), long.Parse(args[4]), args.Skip(5).ToArray());
			case "bundle": return Bundles.Names(args[1], args.Length > 2 ? args[2] : null);
			case "resources": return TextAssets.Dump(args[1], args.Length > 2 ? args[2] : null);
			case "kv": return Kv.Convert(args[1], args[2], args[3], args[4], args.Contains("--localization"), args.Contains("--keep-first"));
			case "identity": return Identity.Set(args[1], args[2], args.Length > 3 ? args[3] : null);
			case "marker": return Kv.Marker(args[1], args[2], args[3], args[4]);
			case "facade": return Facade.Make(args[1], args[2], args[3], args[4], args[5]);
			case "apply-patches": return Patches.Apply(args[1], args[2], args[3], false);
			case "check-patches": return Patches.Apply(args[1], args[2], args[2], true);
			case "types": return PublicTypes(args[1]);
			case "events": return Checks.Events(args[1], args[2]);
			case "fields": return Checks.Fields(args[1], args[2], args.Length > 3 ? args[3] : null);
			case "dump": return Inspect.Dump(args[1], long.Parse(args[2]), args.Length > 3 ? int.Parse(args[3]) : -1);
			case "objects": return Inspect.Objects(args[1], args[2], args.Length > 3 ? args[3] : null);
			case "own-bundle-check": return OwnBundleCheck.Run(args[1], args[2], args.Length > 3 ? args[3] : null);
			case "sprite-sheets": return SpriteSheets.Write(args[1], args[2]);
		}
		Console.WriteLine("unknown command " + args[0]);
		return 2;
	}

	/// <summary>Writes RuntimeInitializeOnLoads.json: the shipped entries of other assemblies plus every marked method of ours.</summary>
	static int RuntimeInitializeLoads(string shipped, string output, string[] dlls)
	{
		var ours = dlls.Select(d => Path.GetFileNameWithoutExtension(d)).ToHashSet();
		using var doc = JsonDocument.Parse(File.ReadAllText(shipped));
		var entries = new List<Dictionary<string, object>>();
		foreach (var e in doc.RootElement.GetProperty("root").EnumerateArray())
		{
			if (ours.Contains(e.GetProperty("assemblyName").GetString())) continue;
			entries.Add(JsonSerializer.Deserialize<Dictionary<string, object>>(e.GetRawText()));
		}
		int added = 0;
		foreach (string dll in dlls)
		{
			using var pe = new PEReader(File.OpenRead(dll));
			var md = pe.GetMetadataReader();
			string assembly = md.GetString(md.GetAssemblyDefinition().Name);
			foreach (var th in md.TypeDefinitions)
			{
				var type = md.GetTypeDefinition(th);
				foreach (var mh in type.GetMethods())
				{
					var method = md.GetMethodDefinition(mh);
					foreach (var ah in method.GetCustomAttributes())
					{
						var attribute = md.GetCustomAttribute(ah);
						if (AttributeName(md, attribute) != "RuntimeInitializeOnLoadMethodAttribute") continue;
						var blob = md.GetBlobBytes(attribute.Value);
						int loadType = blob.Length >= 6 ? BitConverter.ToInt32(blob, 2) : 0;
						string ns = md.GetString(type.Namespace), name = md.GetString(type.Name);
						if (type.GetDeclaringType() is { IsNil: false } outer)
						{
							var o = md.GetTypeDefinition(outer);
							ns = md.GetString(o.Namespace);
							name = md.GetString(o.Name) + "/" + name;
						}
						entries.Add(new Dictionary<string, object> { ["assemblyName"] = assembly, ["nameSpace"] = ns, ["className"] = name,
							["methodName"] = md.GetString(method.Name), ["loadTypes"] = loadType, ["isUnityClass"] = false });
						added++;
					}
				}
			}
		}
		File.WriteAllText(output, JsonSerializer.Serialize(new Dictionary<string, object> { ["root"] = entries }));
		Console.WriteLine($"rioloads: {entries.Count - added} kept, {added} of ours");
		return 0;
	}

	/// <summary>Prints every public top-level type of an assembly as Namespace.Name (generic ones with `arity), one per line.</summary>
	static int PublicTypes(string dll)
	{
		using var pe = new PEReader(File.OpenRead(dll));
		var md = pe.GetMetadataReader();
		foreach (var h in md.TypeDefinitions)
		{
			var t = md.GetTypeDefinition(h);
			if ((t.Attributes & TypeAttributes.VisibilityMask) != TypeAttributes.Public) continue;
			string ns = md.GetString(t.Namespace), name = md.GetString(t.Name);
			Console.WriteLine(ns.Length == 0 ? name : ns + "." + name);
		}
		return 0;
	}

	/// <summary>The type name of a custom attribute's constructor.</summary>
	static string AttributeName(MetadataReader md, CustomAttribute attribute)
	{
		if (attribute.Constructor.Kind == HandleKind.MemberReference)
		{
			var parent = md.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
			if (parent.Kind == HandleKind.TypeReference) return md.GetString(md.GetTypeReference((TypeReferenceHandle)parent).Name);
		}
		else if (attribute.Constructor.Kind == HandleKind.MethodDefinition)
		{
			var t = md.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType();
			return md.GetString(md.GetTypeDefinition(t).Name);
		}
		return "";
	}

	/// <summary>A MonoScript's class, namespace and assembly.</summary>
	public record Script(string Class, string Namespace, string Assembly)
	{
		public string FullName => string.IsNullOrEmpty(Namespace) ? Class : Namespace + "." + Class;
	}

	/// <summary>Reads every MonoScript of a loaded file by path id.</summary>
	public static Dictionary<long, Script> MonoScripts(AssetsFileInstance file)
	{
		var found = new Dictionary<long, Script>();
		foreach (var info in file.file.GetAssetsOfType(AssetClassID.MonoScript))
		{
			var r = file.file.Reader;
			r.Position = info.GetAbsoluteByteOffset(file.file);
			r.ReadCountStringInt32(); r.Align();
			r.ReadInt32();
			r.ReadBytes(16);
			string cls = r.ReadCountStringInt32(); r.Align();
			string ns = r.ReadCountStringInt32(); r.Align();
			string asm = r.ReadCountStringInt32(); r.Align();
			found[info.PathId] = new Script(cls, ns, asm);
		}
		return found;
	}

	/// <summary>Counts the MonoBehaviours of each script in player data files (no type trees), resolved through globalgamemanagers.assets.</summary>
	static Dictionary<Script, int> ScriptUse(string dataDir, string[] files, AssetsManager manager, bool print)
	{
		var scriptFiles = new Dictionary<string, Dictionary<long, Script>>(StringComparer.OrdinalIgnoreCase);
		Dictionary<long, Script> ScriptsOf(string name)
		{
			if (!scriptFiles.TryGetValue(name, out var s))
				scriptFiles[name] = s = MonoScripts(manager.LoadAssetsFile(Path.Combine(dataDir, name), false));
			return s;
		}
		var total = new Dictionary<Script, int>();
		foreach (string name in files)
		{
			var inst = manager.LoadAssetsFile(Path.Combine(dataDir, name), false);
			var meta = inst.file.Metadata;
			var counts = new Dictionary<Script, int>();
			int behaviours = 0, unresolved = 0;
			foreach (var info in inst.file.AssetInfos)
			{
				if (info.TypeId != (int)AssetClassID.MonoBehaviour) continue;
				behaviours++;
				int index = info.TypeIdOrIndex >= 0 && info.TypeIdOrIndex < meta.TypeTreeTypes.Count ? meta.TypeTreeTypes[info.TypeIdOrIndex].ScriptTypeIndex : -1;
				if (index < 0 || index >= meta.ScriptTypes.Count) { unresolved++; continue; }
				var pptr = meta.ScriptTypes[index];
				string owner = pptr.FileId == 0 ? name : Path.GetFileName(meta.Externals[pptr.FileId - 1].PathName);
				if (!File.Exists(Path.Combine(dataDir, owner)) || !ScriptsOf(owner).TryGetValue(pptr.PathId, out var script)) { unresolved++; continue; }
				counts[script] = counts.GetValueOrDefault(script) + 1;
				total[script] = total.GetValueOrDefault(script) + 1;
			}
			if (print)
			{
				Console.WriteLine($"{name}: {inst.file.AssetInfos.Count} objects, {behaviours} MonoBehaviours, {counts.Count} scripts, {unresolved} unresolved, type trees {meta.TypeTreeEnabled}");
				foreach (var g in counts.GroupBy(c => c.Key.Assembly).OrderByDescending(g => g.Sum(x => x.Value)))
					Console.WriteLine($"  {g.Key}: {g.Count()} scripts, {g.Sum(x => x.Value)} objects");
			}
		}
		return total;
	}

	/// <summary>Prints which scripts the player's data files use, by assembly.</summary>
	static int Scripts(string dataDir, string[] files)
	{
		var manager = new AssetsManager();
		var total = ScriptUse(dataDir, files, manager, true);
		foreach (var s in total.OrderBy(s => s.Key.Assembly).ThenBy(s => s.Key.FullName))
			Console.WriteLine($"    {s.Key.Assembly} {s.Key.FullName} x{s.Value}");
		return 0;
	}

	/// <summary>Compares the serialized field layout of every script the given files use, shipped DLLs against ours.</summary>
	static int Layouts(string shippedManaged, string oursDir, string dataDir, string[] files)
	{
		var manager = new AssetsManager();
		var used = ScriptUse(dataDir, files, manager, false);
		var shipped = new Layouts(new[] { shippedManaged });
		var ours = new Layouts(new[] { oursDir, shippedManaged });
		int same = 0, differ = 0, missing = 0;
		foreach (var s in used.Keys.OrderBy(s => s.FullName))
		{
			string asm = Path.GetFileNameWithoutExtension(s.Assembly);
			if (!asm.StartsWith("Ironhide.Legends")) continue;
			var a = shipped.Describe(asm, s.FullName);
			var b = ours.Describe(asm, s.FullName);
			if (b == null) { missing++; Console.WriteLine($"MISSING {s.FullName} (x{used[s]})"); continue; }
			if (a == b) { same++; continue; }
			differ++;
			Console.WriteLine($"DIFFERS {s.FullName} (x{used[s]})");
			var al = a.Split('\n'); var bl = b.Split('\n');
			foreach (var l in al.Except(bl)) Console.WriteLine("   - " + l);
			foreach (var l in bl.Except(al)) Console.WriteLine("   + " + l);
		}
		Console.WriteLine($"layouts: {same} same, {differ} differ, {missing} missing (game scripts in {string.Join(", ", files)})");
		return 0;
	}
}

/// <summary>Unity's serialized field layout of a type, read from DLL metadata (approximate: public or [SerializeField] instance fields, base classes first).</summary>
class Layouts
{
	readonly Dictionary<string, (MetadataReader md, PEReader pe)> assemblies = new();
	readonly string[] dirs;

	/// <summary>Whether base classes in any assembly (UnityEngine.UI's too) are walked, not only the game's.</summary>
	public bool WalkAllBases { get; set; }

	public Layouts(string[] dirs) { this.dirs = dirs; }

	MetadataReader Load(string name)
	{
		if (assemblies.TryGetValue(name, out var a)) return a.md;
		foreach (string dir in dirs)
		{
			string path = Path.Combine(dir, name + ".dll");
			if (!File.Exists(path)) continue;
			var pe = new PEReader(File.OpenRead(path));
			assemblies[name] = (pe.GetMetadataReader(), pe);
			return assemblies[name].md;
		}
		assemblies[name] = (null, null);
		return null;
	}

	static string FullName(MetadataReader md, TypeDefinition t)
	{
		string name = md.GetString(t.Name);
		if (t.GetDeclaringType() is { IsNil: false } outer) return FullName(md, md.GetTypeDefinition(outer)) + "+" + name;
		string ns = md.GetString(t.Namespace);
		return ns.Length == 0 ? name : ns + "." + name;
	}

	(MetadataReader, TypeDefinitionHandle)? Find(string assembly, string fullName)
	{
		var md = Load(assembly);
		if (md == null) return null;
		foreach (var h in md.TypeDefinitions)
			if (FullName(md, md.GetTypeDefinition(h)) == fullName) return (md, h);
		foreach (var h in md.ExportedTypes)
		{
			var e = md.GetExportedType(h);
			string n = md.GetString(e.Namespace).Length == 0 ? md.GetString(e.Name) : md.GetString(e.Namespace) + "." + md.GetString(e.Name);
			if (n == fullName && e.Implementation.Kind == HandleKind.AssemblyReference)
				return Find(md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)e.Implementation).Name), fullName);
		}
		return null;
	}

	/// <summary>The layout as text lines, or null when the type isn't there.</summary>
	public string Describe(string assembly, string fullName)
	{
		var lines = new List<string>();
		if (!Walk(assembly, fullName, "", lines, 0)) return null;
		return string.Join("\n", lines);
	}

	bool Walk(string assembly, string fullName, string prefix, List<string> lines, int depth)
	{
		var found = Find(assembly, fullName);
		if (found == null) return false;
		var (md, h) = found.Value;
		var t = md.GetTypeDefinition(h);
		if (!t.BaseType.IsNil && depth < 8)
		{
			var (basAsm, baseName) = TypeRef(md, t.BaseType);
			if (basAsm != null && (basAsm.StartsWith("Ironhide.Legends") || basAsm == "Assembly-CSharp" || (WalkAllBases && Load(basAsm) != null)))
				Walk(basAsm, baseName, prefix, lines, depth + 1);
		}
		var provider = new NameProvider(md);
		foreach (var fh in t.GetFields())
		{
			var f = md.GetFieldDefinition(fh);
			var attrs = f.Attributes;
			if ((attrs & FieldAttributes.Static) != 0 || (attrs & FieldAttributes.Literal) != 0 || (attrs & FieldAttributes.InitOnly) != 0) continue;
			bool isPublic = (attrs & FieldAttributes.FieldAccessMask) == FieldAttributes.Public;
			bool serializeField = false, nonSerialized = (attrs & FieldAttributes.NotSerialized) != 0;
			foreach (var ah in f.GetCustomAttributes())
			{
				var a = md.GetCustomAttribute(ah);
				string an = AttrName(md, a);
				if (an == "SerializeField" || an == "SerializeReference" || an == "OdinSerializeAttribute") serializeField = true;
			}
			if (!(isPublic || serializeField) || nonSerialized) continue;
			string type = f.DecodeSignature(provider, null);
			if (type.StartsWith("System.Nullable`1<")) continue;
			lines.Add($"{prefix}{md.GetString(f.Name)}: {type}");
			if (depth < 6 && provider.LastGameType is { } g && !type.StartsWith("UnityEngine"))
			{
				provider.LastGameType = null;
				var gm = Find(g.asm, g.name);
				if (gm != null)
				{
					var gt = gm.Value.Item1.GetTypeDefinition(gm.Value.Item2);
					bool serializable = (gt.Attributes & TypeAttributes.Serializable) != 0;
					if (serializable) Walk(g.asm, g.name, prefix + md.GetString(f.Name) + ".", lines, depth + 1);
				}
			}
		}
		return true;
	}

	static string AttrName(MetadataReader md, CustomAttribute a)
	{
		if (a.Constructor.Kind == HandleKind.MemberReference)
		{
			var parent = md.GetMemberReference((MemberReferenceHandle)a.Constructor).Parent;
			if (parent.Kind == HandleKind.TypeReference) return md.GetString(md.GetTypeReference((TypeReferenceHandle)parent).Name).Replace("Attribute", "");
		}
		else if (a.Constructor.Kind == HandleKind.MethodDefinition)
			return md.GetString(md.GetTypeDefinition(md.GetMethodDefinition((MethodDefinitionHandle)a.Constructor).GetDeclaringType()).Name).Replace("Attribute", "");
		return "";
	}

	public static (string asm, string name) TypeRef(MetadataReader md, EntityHandle h)
	{
		if (h.Kind == HandleKind.TypeDefinition)
			return (md.GetString(md.GetAssemblyDefinition().Name), FullName(md, md.GetTypeDefinition((TypeDefinitionHandle)h)));
		if (h.Kind == HandleKind.TypeReference)
		{
			var r = md.GetTypeReference((TypeReferenceHandle)h);
			string name = md.GetString(r.Namespace).Length == 0 ? md.GetString(r.Name) : md.GetString(r.Namespace) + "." + md.GetString(r.Name);
			if (r.ResolutionScope.Kind == HandleKind.AssemblyReference)
				return (md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)r.ResolutionScope).Name), name);
			if (r.ResolutionScope.Kind == HandleKind.TypeReference)
			{
				var outer = TypeRef(md, (TypeReferenceHandle)r.ResolutionScope);
				return (outer.asm, outer.name + "+" + md.GetString(r.Name));
			}
			return (md.GetString(md.GetAssemblyDefinition().Name), name);
		}
		return (null, "?");
	}

	/// <summary>Type names for method signatures.</summary>
	public class SimpleNames : ISignatureTypeProvider<string, object>
	{
		readonly MetadataReader md;
		public SimpleNames(MetadataReader md) { this.md = md; }
		public string GetArrayType(string e, ArrayShape s) => e + "[,]";
		public string GetByReferenceType(string e) => e + "&";
		public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
		public string GetGenericInstantiation(string g, ImmutableArray<string> a) => g + "<" + string.Join(",", a) + ">";
		public string GetGenericMethodParameter(object c, int i) => "!!" + i;
		public string GetGenericTypeParameter(object c, int i) => "!" + i;
		public string GetModifiedType(string m, string u, bool r) => u;
		public string GetPinnedType(string e) => e;
		public string GetPointerType(string e) => e + "*";
		public string GetPrimitiveType(PrimitiveTypeCode t) => t.ToString();
		public string GetSZArrayType(string e) => e + "[]";
		public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) => TypeRef(md, h).name;
		public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k) => TypeRef(md, h).name;
		public string GetTypeFromSpecification(MetadataReader r, object c, TypeSpecificationHandle h, byte k) => "spec";
	}

	/// <summary>Type names for field signatures; remembers the last game-assembly type seen so its fields can be walked.</summary>
	class NameProvider : ISignatureTypeProvider<string, object>
	{
		readonly MetadataReader md;
		public (string asm, string name)? LastGameType;
		public NameProvider(MetadataReader md) { this.md = md; }
		string Note(EntityHandle h)
		{
			var (asm, name) = TypeRef(md, h);
			if (asm != null && (asm.StartsWith("Ironhide.Legends") || asm == "Assembly-CSharp")) LastGameType = (asm, name);
			return name;
		}
		public string GetArrayType(string e, ArrayShape s) => e + "[,]";
		public string GetByReferenceType(string e) => e + "&";
		public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
		public string GetGenericInstantiation(string g, ImmutableArray<string> a) => g + "<" + string.Join(",", a) + ">";
		public string GetGenericMethodParameter(object c, int i) => "!!" + i;
		public string GetGenericTypeParameter(object c, int i) => "!" + i;
		public string GetModifiedType(string m, string u, bool r) => u;
		public string GetPinnedType(string e) => e;
		public string GetPointerType(string e) => e + "*";
		public string GetPrimitiveType(PrimitiveTypeCode t) => t.ToString();
		public string GetSZArrayType(string e) => e + "[]";
		public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) => Note(h);
		public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k) => Note(h);
		public string GetTypeFromSpecification(MetadataReader r, object c, TypeSpecificationHandle h, byte k) => "spec";
	}
}
