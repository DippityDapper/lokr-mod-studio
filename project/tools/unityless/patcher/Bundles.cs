using AssetsTools.NET;
using AssetsTools.NET.Extra;

/// <summary>Reads a player's asset bundles without Unity (they carry type trees, so no class database is needed).</summary>
static class Bundles
{
	/// <summary>Prints each file of a bundle (type trees or not) and the bundle's container names, optionally only those containing a filter.</summary>
	public static int Names(string bundlePath, string filter)
	{
		var manager = new AssetsManager();
		var bundle = manager.LoadBundleFile(bundlePath, true);
		for (int i = 0; i < bundle.file.BlockAndDirInfo.DirectoryInfos.Count; i++)
		{
			var dir = bundle.file.BlockAndDirInfo.DirectoryInfos[i];
			if (!bundle.file.IsAssetsFile(i)) { Console.WriteLine($"  {dir.Name} (not a serialized file, {dir.DecompressedSize} bytes)"); continue; }
			var inst = manager.LoadAssetsFileFromBundle(bundle, i, false);
			Console.WriteLine($"  {dir.Name}: {inst.file.AssetInfos.Count} objects, type trees {inst.file.Metadata.TypeTreeEnabled}, {inst.file.Metadata.ScriptTypes.Count} script types");
			foreach (var info in inst.file.GetAssetsOfType(AssetClassID.AssetBundle))
			{
				var field = manager.GetBaseField(inst, info);
				var names = field["m_Container.Array"].Children.Select(c => c["first"].AsString).ToList();
				var scenes = field["m_IsStreamedSceneAssetBundle"].AsBool;
				Console.WriteLine($"    AssetBundle {field["m_Name"].AsString}: {names.Count} names, scene bundle {scenes}");
				foreach (string n in names.Where(n => filter == null || n.Contains(filter, StringComparison.OrdinalIgnoreCase)).Take(40))
					Console.WriteLine("      " + n);
			}
		}
		return 0;
	}

	/// <summary>Prints the GameObjects of a bundle whose name contains a filter, with each component (file index, path id, type, script).</summary>
	public static int Find(string bundlePath, string name)
	{
		var manager = new AssetsManager();
		var bundle = manager.LoadBundleFile(bundlePath, true);
		for (int i = 0; i < bundle.file.BlockAndDirInfo.DirectoryInfos.Count; i++)
		{
			if (!bundle.file.IsAssetsFile(i)) continue;
			var inst = manager.LoadAssetsFileFromBundle(bundle, i, false);
			foreach (var info in inst.file.GetAssetsOfType(AssetClassID.GameObject))
			{
				var go = manager.GetBaseField(inst, info);
				string goName = go["m_Name"].AsString;
				if (!goName.Contains(name, StringComparison.OrdinalIgnoreCase)) continue;
				var parts = new List<string>();
				foreach (var c in go["m_Component.Array"].Children)
				{
					long id = c["component.m_PathID"].AsLong;
					var ci = inst.file.GetAssetInfo(id);
					if (ci == null) continue;
					string t = ((AssetClassID)ci.TypeId).ToString();
					if (ci.TypeId == (int)AssetClassID.MonoBehaviour)
					{
						var mb = manager.GetBaseField(inst, ci);
						var script = manager.GetExtAsset(inst, mb["m_Script"]);
						if (script.baseField != null) t = script.baseField["m_ClassName"].AsString;
					}
					parts.Add($"{t}@{id}");
				}
				Console.WriteLine($"  [{i}] {goName} @{info.PathId}: {string.Join(", ", parts)}");
			}
		}
		return 0;
	}

	/// <summary>Sets fields of one object in a bundle (path=value pairs: numbers, true/false or text) and writes the bundle, uncompressed, to OUT.</summary>
	public static int Set(string bundlePath, string outPath, int fileIndex, long pathId, string[] assignments)
	{
		var manager = new AssetsManager();
		var bundle = manager.LoadBundleFile(bundlePath, true);
		var inst = manager.LoadAssetsFileFromBundle(bundle, fileIndex, false);
		var info = inst.file.GetAssetInfo(pathId);
		var field = manager.GetBaseField(inst, info);
		foreach (string assignment in assignments)
		{
			int eq = assignment.IndexOf('=');
			string path = assignment.Substring(0, eq), value = assignment.Substring(eq + 1);
			var f = field[path];
			if (f.IsDummy) throw new Exception("no field " + path);
			Console.WriteLine($"  {path}: {f.AsString ?? f.Value?.ToString()} -> {value}");
			switch (f.Value.ValueType)
			{
				case AssetValueType.Float: f.AsFloat = float.Parse(value, System.Globalization.CultureInfo.InvariantCulture); break;
				case AssetValueType.Double: f.AsDouble = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture); break;
				case AssetValueType.Bool: f.AsBool = bool.Parse(value); break;
				case AssetValueType.String: f.AsString = value; break;
				case AssetValueType.Int64: f.AsLong = long.Parse(value); break;
				default: f.AsInt = int.Parse(value); break;
			}
		}
		info.SetNewData(field);
		bundle.file.BlockAndDirInfo.DirectoryInfos[fileIndex].SetNewData(inst.file);
		using (var fs = File.Create(outPath))
		using (var w = new AssetsFileWriter(fs))
			bundle.file.Write(w);
		Console.WriteLine($"bundle-set: wrote {outPath} ({new FileInfo(outPath).Length / 1024} KiB, uncompressed)");
		return 0;
	}
}
