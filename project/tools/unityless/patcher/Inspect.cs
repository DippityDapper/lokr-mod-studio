using AssetsTools.NET;
using AssetsTools.NET.Extra;

/// <summary>One serialized file of a player's data, from a bundle (scene bundles hold one per scene) or loose (level0, sharedassets0.assets).</summary>
class DataFile
{
	public AssetsManager Manager;
	public BundleFileInstance Bundle;
	public int Index;
	public AssetsFileInstance Inst;
	public string Label;
	public string BundleName;
	Dictionary<long, string> paths;

	/// <summary>Every serialized file of a bundle or a loose file, loaded through one manager (so references between a bundle's files resolve).</summary>
	public static List<DataFile> Open(AssetsManager manager, string path)
	{
		var found = new List<DataFile>();
		var head = new byte[8];
		using (var fs = File.OpenRead(path)) fs.Read(head, 0, 8);
		if (System.Text.Encoding.ASCII.GetString(head, 0, 7) == "UnityFS")
		{
			var bundle = manager.LoadBundleFile(path, true);
			for (int i = 0; i < bundle.file.BlockAndDirInfo.DirectoryInfos.Count; i++)
			{
				if (!bundle.file.IsAssetsFile(i)) continue;
				var inst = manager.LoadAssetsFileFromBundle(bundle, i, false);
				found.Add(new DataFile { Manager = manager, Bundle = bundle, Index = i, Inst = inst, Label = Path.GetFileName(path) + ":" + bundle.file.BlockAndDirInfo.DirectoryInfos[i].Name, BundleName = Path.GetFileName(path) });
			}
			var scenes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			foreach (var f in found.Where(f => f.Inst.file.Metadata.TypeTreeEnabled))
				foreach (var info in f.Inst.file.GetAssetsOfType(AssetClassID.AssetBundle))
				{
					var hashes = manager.GetBaseField(f.Inst, info)["m_SceneHashes.Array"];
					if (hashes.IsDummy) continue;
					foreach (var pair in hashes.Children) scenes[pair["second"].AsString] = pair["first"].AsString;
				}
			foreach (var f in found)
				f.Scene = scenes.GetValueOrDefault(bundle.file.BlockAndDirInfo.DirectoryInfos[f.Index].Name);
		}
		else
		{
			var inst = manager.LoadAssetsFile(path, false);
			found.Add(new DataFile { Manager = manager, Inst = inst, Index = -1, Label = Path.GetFileName(path) });
		}
		return found;
	}

	/// <summary>The scene a scene bundle's file holds (its AssetBundle's m_SceneHashes name the file of each scene), or null.</summary>
	public string Scene;

	/// <summary>The object's fields, or null when the file has no type trees.</summary>
	public AssetTypeValueField Fields(AssetFileInfo info) => Inst.file.Metadata.TypeTreeEnabled ? Manager.GetBaseField(Inst, info) : null;

	/// <summary>The class name of a MonoBehaviour's script (through its type tree's script index), or null.</summary>
	public string ScriptClass(AssetFileInfo info)
	{
		var meta = Inst.file.Metadata;
		int index = info.TypeIdOrIndex >= 0 && info.TypeIdOrIndex < meta.TypeTreeTypes.Count ? meta.TypeTreeTypes[info.TypeIdOrIndex].ScriptTypeIndex : -1;
		if (index < 0 || index >= meta.ScriptTypes.Count) return null;
		var pptr = meta.ScriptTypes[index];
		var owner = Resolve(pptr.FileId);
		if (owner == null) return null;
		return Scripts.Of(owner).TryGetValue(pptr.PathId, out var s) ? s.FullName : null;
	}

	/// <summary>The file a reference's file id names: this one (0), or an external this file names (the bundle's other files, or loose files beside it).</summary>
	public AssetsFileInstance Resolve(int fileId)
	{
		if (fileId == 0) return Inst;
		if (fileId - 1 >= Inst.file.Metadata.Externals.Count) return null;
		string external = Inst.file.Metadata.Externals[fileId - 1].PathName;
		string name = external.Substring(external.LastIndexOf('/') + 1);
		if (Bundle != null)
			for (int i = 0; i < Bundle.file.BlockAndDirInfo.DirectoryInfos.Count; i++)
				if (Bundle.file.BlockAndDirInfo.DirectoryInfos[i].Name.Equals(name, StringComparison.OrdinalIgnoreCase) && Bundle.file.IsAssetsFile(i))
					return Manager.LoadAssetsFileFromBundle(Bundle, i, false);
		foreach (var loaded in Manager.Files)
			if (Path.GetFileName(loaded.path).Equals(name, StringComparison.OrdinalIgnoreCase)) return loaded;
		return null;
	}

	/// <summary>A component's GameObject path id, or 0.</summary>
	public long GameObjectOf(AssetTypeValueField component) => component["m_GameObject.m_PathID"].IsDummy ? 0 : component["m_GameObject.m_PathID"].AsLong;

	/// <summary>A GameObject's path from its root (names joined by /; a name shared by earlier siblings gets [n]).</summary>
	public string PathOf(long gameObject)
	{
		Index_();
		return paths.TryGetValue(gameObject, out var p) ? p : null;
	}

	/// <summary>Every GameObject by its path from its root.</summary>
	public Dictionary<string, long> GameObjectsByPath()
	{
		Index_();
		var byPath = new Dictionary<string, long>(StringComparer.Ordinal);
		foreach (var kv in paths) byPath.TryAdd(kv.Value, kv.Key);
		return byPath;
	}

	void Index_()
	{
		if (paths != null) return;
		paths = new Dictionary<long, string>();
		var goName = new Dictionary<long, string>();
		var goTransform = new Dictionary<long, long>();
		var transformGo = new Dictionary<long, long>();
		var children = new Dictionary<long, List<long>>();
		var father = new Dictionary<long, long>();
		foreach (var info in Inst.file.AssetInfos)
		{
			if (info.TypeId == (int)AssetClassID.GameObject)
				goName[info.PathId] = Manager.GetBaseField(Inst, info)["m_Name"].AsString;
			else if (info.TypeId == (int)AssetClassID.Transform || info.TypeId == (int)AssetClassID.RectTransform)
			{
				var t = Manager.GetBaseField(Inst, info);
				transformGo[info.PathId] = t["m_GameObject.m_PathID"].AsLong;
				goTransform[t["m_GameObject.m_PathID"].AsLong] = info.PathId;
				father[info.PathId] = t["m_Father.m_PathID"].AsLong;
				children[info.PathId] = t["m_Children.Array"].Children.Select(c => c["m_PathID"].AsLong).ToList();
			}
		}
		void Walk(long transform, string path)
		{
			if (!transformGo.TryGetValue(transform, out long go)) return;
			paths[go] = path;
			var seen = new Dictionary<string, int>();
			foreach (long child in children.GetValueOrDefault(transform, new List<long>()))
			{
				if (!transformGo.TryGetValue(child, out long cgo)) continue;
				string cn = goName.GetValueOrDefault(cgo, "?");
				int k = seen.GetValueOrDefault(cn);
				seen[cn] = k + 1;
				Walk(child, path + "/" + cn + (k == 0 ? "" : "[" + k + "]"));
			}
		}
		var rootSeen = new Dictionary<string, int>();
		foreach (var kv in father.Where(f => f.Value == 0).OrderBy(f => f.Key))
		{
			if (!transformGo.TryGetValue(kv.Key, out long go)) continue;
			string n = goName.GetValueOrDefault(go, "?");
			int k = rootSeen.GetValueOrDefault(n);
			rootSeen[n] = k + 1;
			Walk(kv.Key, n + (k == 0 ? "" : "[" + k + "]"));
		}
	}
}

/// <summary>MonoScripts of a file by path id (class, namespace, assembly), read by hand so type-tree-less files work too.</summary>
static class Scripts
{
	static readonly Dictionary<AssetsFileInstance, Dictionary<long, Program.Script>> cache = new();

	public static Dictionary<long, Program.Script> Of(AssetsFileInstance file)
	{
		if (!cache.TryGetValue(file, out var s)) cache[file] = s = Program.MonoScripts(file);
		return s;
	}
}

/// <summary>Looking into a player's data: an object's fields, and objects found by class and name.</summary>
static class Inspect
{
	/// <summary>Prints an object's fields (arrays cut at 12 items, depth at 8).</summary>
	public static int Dump(string path, long pathId, int fileIndex)
	{
		var manager = new AssetsManager();
		foreach (var f in DataFile.Open(manager, path))
		{
			if (fileIndex >= 0 && f.Index != fileIndex) continue;
			var info = f.Inst.file.GetAssetInfo(pathId);
			if (info == null) continue;
			var field = f.Fields(info);
			Console.WriteLine($"{f.Label} @{pathId} {(AssetClassID)info.TypeId}{(info.TypeId == 114 ? " " + f.ScriptClass(info) : "")}");
			if (field == null) { Console.WriteLine("  (no type trees)"); return 0; }
			Print(field, "  ", 0);
			return 0;
		}
		Console.WriteLine("no object " + pathId);
		return 1;
	}

	static void Print(AssetTypeValueField field, string indent, int depth)
	{
		foreach (var c in field.Children)
		{
			if (c.Value != null && c.Value.ValueType != AssetValueType.Array && c.Value.ValueType != AssetValueType.ByteArray)
			{
				string v = c.Value.ValueType == AssetValueType.String ? "\"" + Short(c.AsString) + "\"" : c.Value.AsObject?.ToString();
				Console.WriteLine($"{indent}{c.FieldName}: {v}");
				continue;
			}
			if (c.Value != null && c.Value.ValueType == AssetValueType.ByteArray) { Console.WriteLine($"{indent}{c.FieldName}: ({c.AsByteArray.Length} bytes)"); continue; }
			if (c.TemplateField.IsArray || c.FieldName == "Array")
			{
				Console.WriteLine($"{indent}{c.FieldName}: [{c.Children.Count}]");
				if (depth < 8) foreach (var item in c.Children.Take(12)) { Console.WriteLine($"{indent}  -"); Print(item, indent + "    ", depth + 1); }
				continue;
			}
			Console.WriteLine($"{indent}{c.FieldName}:");
			if (depth < 8) Print(c, indent + "  ", depth + 1);
		}
	}

	static string Short(string s) => s == null ? "" : s.Length > 80 ? s.Substring(0, 80) + "…" : s.Replace("\n", "\\n");

	/// <summary>Lists objects of a class (a Unity class name, or a MonoBehaviour script's class) whose name, or whose GameObject's path, contains a filter.</summary>
	public static int Objects(string path, string cls, string filter)
	{
		var manager = new AssetsManager();
		int n = 0;
		foreach (var f in DataFile.Open(manager, path))
		{
			if (!f.Inst.file.Metadata.TypeTreeEnabled) continue;
			foreach (var info in f.Inst.file.AssetInfos)
			{
				string type = ((AssetClassID)info.TypeId).ToString();
				string script = info.TypeId == 114 ? f.ScriptClass(info) : null;
				bool match = type.Equals(cls, StringComparison.OrdinalIgnoreCase) || (script != null && (script.Equals(cls, StringComparison.OrdinalIgnoreCase) || script.EndsWith("." + cls, StringComparison.OrdinalIgnoreCase)));
				if (!match) continue;
				var field = f.Fields(info);
				string name = field["m_Name"].IsDummy ? "" : field["m_Name"].AsString;
				long go = f.GameObjectOf(field);
				string where = go != 0 ? f.PathOf(go) : (info.TypeId == 1 ? f.PathOf(info.PathId) : null);
				string shown = where ?? name;
				if (filter != null && !(shown ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase) && !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
				Console.WriteLine($"  [{f.Index}] @{info.PathId} {script ?? type} {shown}");
				if (++n >= 200) return 0;
			}
		}
		return 0;
	}
}
