using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

/// <summary>Types and their members read from DLL metadata (our assemblies first, then the shipped ones), for checking the shipped data against our code.</summary>
class TypeIndex
{
	readonly string[] dirs;
	readonly Dictionary<string, MetadataReader> assemblies = new(StringComparer.OrdinalIgnoreCase);
	readonly Dictionary<string, (MetadataReader md, TypeDefinitionHandle h)?> byName = new();

	public TypeIndex(params string[] dirs) { this.dirs = dirs; }

	MetadataReader Load(string name)
	{
		if (assemblies.TryGetValue(name, out var md)) return md;
		foreach (string dir in dirs)
		{
			string path = Path.Combine(dir, name + ".dll");
			if (!File.Exists(path)) continue;
			var pe = new PEReader(File.OpenRead(path));
			return assemblies[name] = pe.GetMetadataReader();
		}
		return assemblies[name] = null;
	}

	static string FullName(MetadataReader md, TypeDefinition t)
	{
		string name = md.GetString(t.Name);
		if (t.GetDeclaringType() is { IsNil: false } outer) return FullName(md, md.GetTypeDefinition(outer)) + "+" + name;
		string ns = md.GetString(t.Namespace);
		return ns.Length == 0 ? name : ns + "." + name;
	}

	/// <summary>A type by assembly and full name (nested types joined by +), following type forwards; null when missing.</summary>
	public (MetadataReader md, TypeDefinitionHandle h)? Find(string assembly, string fullName)
	{
		string key = assembly + "|" + fullName;
		if (byName.TryGetValue(key, out var cached)) return cached;
		var md = Load(assembly);
		(MetadataReader, TypeDefinitionHandle)? found = null;
		if (md != null)
		{
			foreach (var h in md.TypeDefinitions)
				if (FullName(md, md.GetTypeDefinition(h)) == fullName) { found = (md, h); break; }
			if (found == null)
				foreach (var h in md.ExportedTypes)
				{
					var e = md.GetExportedType(h);
					string n = md.GetString(e.Namespace).Length == 0 ? md.GetString(e.Name) : md.GetString(e.Namespace) + "." + md.GetString(e.Name);
					if (n == fullName && e.Implementation.Kind == HandleKind.AssemblyReference)
					{ found = Find(md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)e.Implementation).Name), fullName); break; }
				}
		}
		byName[key] = found;
		return found;
	}

	/// <summary>A type found by full name in any of the given assemblies.</summary>
	public (MetadataReader md, TypeDefinitionHandle h)? FindAnywhere(string fullName, IEnumerable<string> assembliesToTry)
	{
		foreach (string a in assembliesToTry)
			if (Find(a, fullName) is { } f) return f;
		return null;
	}

	/// <summary>The parameter counts of every method (and property setter) with this name on the type or its bases.</summary>
	public List<(int count, string firstParam)> Methods((MetadataReader md, TypeDefinitionHandle h) type, string name)
	{
		var found = new List<(int, string)>();
		var current = type;
		for (int depth = 0; depth < 12; depth++)
		{
			var (md, h) = current;
			var t = md.GetTypeDefinition(h);
			foreach (var mh in t.GetMethods())
			{
				var m = md.GetMethodDefinition(mh);
				if (md.GetString(m.Name) != name) continue;
				var sig = m.DecodeSignature(new Layouts.SimpleNames(md), null);
				found.Add((sig.ParameterTypes.Length, sig.ParameterTypes.Length > 0 ? sig.ParameterTypes[0] : null));
			}
			if (t.BaseType.IsNil) break;
			var (asm, baseName) = Layouts.TypeRef(md, t.BaseType);
			if (asm == null) break;
			var next = Find(asm, baseName);
			if (next == null) break;
			current = next.Value;
		}
		return found;
	}
}

/// <summary>Checks of the shipped data against our code: the persistent calls (UnityEvents) the shipped bundles make, and the serialized fields their scripts have.</summary>
static class Checks
{
	static IEnumerable<string> BundleFiles(string dataDir)
	{
		string dir = Path.Combine(dataDir, "StreamingAssets", "AssetBundles", "Windows");
		return Directory.GetFiles(dir).Where(f => !f.EndsWith(".manifest") && !f.EndsWith(".json") && Path.GetFileName(f) != "Windows").OrderBy(f => f);
	}

	/// <summary>Every UnityEvent persistent call in the shipped bundles whose target method or type our code (with Unity's) lacks while the shipped DLLs have it: our code broke a call the shipped data makes. Calls the shipped game itself can't make are counted apart. Exit 1 when our code broke any.</summary>
	public static int Events(string dataDir, string oursDir)
	{
		string managed = Path.Combine(dataDir, "Managed");
		var ours = new TypeIndex(oursDir, managed);
		var shipped = new TypeIndex(managed);
		var assemblyNames = Directory.GetFiles(managed, "*.dll").Select(Path.GetFileNameWithoutExtension).ToList();
		var broken = new SortedDictionary<string, List<string>>();
		var alreadyBroken = new SortedDictionary<string, List<string>>();
		int calls = 0, resolved = 0;
		foreach (string bundle in BundleFiles(dataDir))
		{
			var manager = new AssetsManager();
			foreach (var f in DataFile.Open(manager, bundle))
			{
				if (!f.Inst.file.Metadata.TypeTreeEnabled) continue;
				foreach (var info in f.Inst.file.GetAssetsOfType(AssetClassID.MonoBehaviour))
				{
					var field = f.Fields(info);
					foreach (var call in PersistentCalls(field))
					{
						calls++;
						string method = call["m_MethodName"].AsString;
						if (string.IsNullOrEmpty(method)) continue;
						int mode = call["m_Mode"].AsInt;
						string typeName = call["m_TargetAssemblyTypeName"].IsDummy ? "" : call["m_TargetAssemblyTypeName"].AsString;
						string cls = typeName, asm = null;
						int comma = typeName.IndexOf(',');
						if (comma > 0) { cls = typeName.Substring(0, comma).Trim(); asm = typeName.Substring(comma + 1).Trim(); }
						if (string.IsNullOrEmpty(cls)) cls = TargetClass(f, call["m_Target"]);
						if (string.IsNullOrEmpty(cls)) continue;
						string problemOurs = CallProblem(ours, assemblyNames, cls, asm, method, mode);
						if (problemOurs == null) { resolved++; continue; }
						string where = $"{Path.GetFileName(bundle)} {f.PathOf(f.GameObjectOf(field)) ?? "@" + info.PathId}";
						Add(CallProblem(shipped, assemblyNames, cls, asm, method, mode) == null ? broken : alreadyBroken, problemOurs, where);
					}
				}
			}
		}
		Console.WriteLine($"events: {calls} persistent calls, {resolved} resolve in our code; {broken.Count} methods or types our code broke, {alreadyBroken.Count} the shipped game already misses");
		foreach (var kv in broken)
			Console.WriteLine($"BROKEN {kv.Key}: {kv.Value.Count} uses, e.g. {string.Join("; ", kv.Value.Take(3))}");
		foreach (var kv in alreadyBroken)
			Console.WriteLine($"  shipped misses {kv.Key}: {kv.Value.Count} uses, e.g. {string.Join("; ", kv.Value.Take(2))}");
		return broken.Count == 0 ? 0 : 1;
	}

	/// <summary>Why a call can't be made with these assemblies (its type or a method of its name and argument count missing), or null when it can.</summary>
	static string CallProblem(TypeIndex types, List<string> assemblyNames, string cls, string asm, string method, int mode)
	{
		var type = asm != null ? types.Find(asm, cls) ?? types.FindAnywhere(cls, assemblyNames) : types.FindAnywhere(cls, assemblyNames);
		if (type == null) return $"type {cls} ({asm}) for {method}";
		var overloads = types.Methods(type.Value, method).Concat(types.Methods(type.Value, "set_" + method)).ToList();
		bool ok = mode switch
		{
			1 => overloads.Any(o => o.count == 0),
			0 => overloads.Count > 0,
			_ => overloads.Any(o => o.count == 1),
		};
		return ok ? null : $"{cls}.{method} (mode {mode})";
	}

	/// <summary>The class of a call's target object: its script's for a MonoBehaviour, else UnityEngine's class of that name; null when the target is missing.</summary>
	static string TargetClass(DataFile f, AssetTypeValueField target)
	{
		int fileId = target["m_FileID"].AsInt;
		long pathId = target["m_PathID"].AsLong;
		if (pathId == 0) return null;
		var inst = f.Resolve(fileId);
		var info = inst?.file.GetAssetInfo(pathId);
		if (info == null) return null;
		if (info.TypeId == (int)AssetClassID.MonoBehaviour)
			return new DataFile { Manager = f.Manager, Bundle = f.Bundle, Inst = inst, Index = f.Index }.ScriptClass(info);
		return "UnityEngine." + (AssetClassID)info.TypeId;
	}

	static void Add(SortedDictionary<string, List<string>> map, string key, string where)
	{
		if (!map.TryGetValue(key, out var list)) map[key] = list = new List<string>();
		list.Add(where);
	}

	static IEnumerable<AssetTypeValueField> PersistentCalls(AssetTypeValueField field)
	{
		var stack = new Stack<AssetTypeValueField>();
		stack.Push(field);
		while (stack.Count > 0)
		{
			var f = stack.Pop();
			if (f.FieldName == "m_PersistentCalls")
			{
				foreach (var c in f["m_Calls.Array"].Children) yield return c;
				continue;
			}
			if (f.Children == null) continue;
			foreach (var c in f.Children)
				if (c.Children != null && c.Children.Count > 0 && c.TypeName != "string") stack.Push(c);
		}
	}

	static readonly HashSet<string> NativeFields = new() { "m_GameObject", "m_Enabled", "m_Script", "m_Name", "m_EditorHideFlags", "m_EditorClassIdentifier", "m_ObjectHideFlags", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset" };

	/// <summary>For every script the shipped bundles serialize (their type trees), the top-level fields our code no longer has (the copy drops their data) and those only our code has (the copy reads their defaults), each counted only where the shipped DLL agreed with the data (so this tool's approximations of Unity's rules cancel out); a script our code lacks is listed too.</summary>
	public static int Fields(string dataDir, string oursDir, string filter)
	{
		string managed = Path.Combine(dataDir, "Managed");
		var ours = new Layouts(new[] { oursDir, managed }) { WalkAllBases = true };
		var shipped = new Layouts(new[] { managed }) { WalkAllBases = true };
		var seen = new HashSet<string>();
		int same = 0, differ = 0, missingType = 0;
		foreach (string bundle in BundleFiles(dataDir))
		{
			var manager = new AssetsManager();
			foreach (var f in DataFile.Open(manager, bundle))
			{
				var meta = f.Inst.file.Metadata;
				if (!meta.TypeTreeEnabled) continue;
				foreach (var tt in meta.TypeTreeTypes)
				{
					if (tt.ScriptTypeIndex < 0 || tt.ScriptTypeIndex >= meta.ScriptTypes.Count) continue;
					var pptr = meta.ScriptTypes[tt.ScriptTypeIndex];
					var owner = f.Resolve(pptr.FileId);
					if (owner == null || !Scripts.Of(owner).TryGetValue(pptr.PathId, out var script)) continue;
					string asm = Path.GetFileNameWithoutExtension(script.Assembly);
					if (!asm.StartsWith("Ironhide.Legends") || (filter != null && !script.FullName.Contains(filter))) continue;
					if (!seen.Add(script.FullName)) continue;
					var template = new AssetTypeTemplateField();
					template.FromTypeTree(tt);
					var data = template.Children.Select(c => c.Name).Where(n => !NativeFields.Contains(n)).ToList();
					var ourFields = TopFields(ours.Describe(asm, script.FullName));
					if (ourFields == null) { missingType++; Console.WriteLine($"NO TYPE {script.FullName} ({Path.GetFileName(bundle)})"); continue; }
					var shippedFields = TopFields(shipped.Describe(asm, script.FullName)) ?? data;
					var dropped = data.Where(n => shippedFields.Contains(n) && !ourFields.Contains(n)).ToList();
					var added = ourFields.Where(n => !data.Contains(n) && !shippedFields.Contains(n)).ToList();
					if (dropped.Count == 0 && added.Count == 0) { same++; continue; }
					differ++;
					Console.WriteLine($"DIFFERS {script.FullName} ({Path.GetFileName(bundle)}): data our code drops [{string.Join(", ", dropped)}], fields the copy reads as defaults [{string.Join(", ", added)}]");
				}
			}
		}
		Console.WriteLine($"fields: {same} scripts as the shipped code reads them, {differ} differ, {missingType} missing in our code");
		return missingType == 0 ? 0 : 1;
	}

	static List<string> TopFields(string layout) => layout?.Split('\n').Where(l => l.Length > 0 && !l.Split(':')[0].Contains('.')).Select(l => l.Split(':')[0]).ToList();
}
