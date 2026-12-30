using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

/// <summary>Makes a player's Resources text the reconstruction's: TextAssets written into resources.assets and the ResourceManager's container (globalgamemanagers) pointed at them, without Unity or a class database.</summary>
static class TextAssets
{
	const int TextAssetId = 49, ResourceManagerId = 147;

	/// <summary>One m_Container entry: a lower-case Resources path and the object it names.</summary>
	record Entry(string Path, int FileId, long PathId);

	/// <summary>The ResourceManager's container and dependency bytes, read by hand (2020.3 layout: vector of (string, PPtr), then m_DependentAssets).</summary>
	static (List<Entry> container, byte[] dependencies) ReadResourceManager(AssetsFile file, AssetFileInfo info)
	{
		var r = file.Reader;
		long start = info.GetAbsoluteByteOffset(file);
		r.Position = start;
		int n = r.ReadInt32();
		var container = new List<Entry>(n);
		for (int i = 0; i < n; i++)
		{
			string path = r.ReadCountStringInt32(); r.Align();
			container.Add(new Entry(path, r.ReadInt32(), r.ReadInt64()));
		}
		byte[] rest = r.ReadBytes((int)(start + info.ByteSize - r.Position));
		return (container, rest);
	}

	static byte[] WriteResourceManager(List<Entry> container, byte[] dependencies)
	{
		using var ms = new MemoryStream();
		using var w = new AssetsFileWriter(ms);
		w.Write(container.Count);
		foreach (var e in container)
		{
			w.WriteCountStringInt32(e.Path); w.Align();
			w.Write(e.FileId); w.Write(e.PathId);
		}
		w.Write(dependencies);
		return ms.ToArray();
	}

	/// <summary>A TextAsset's bytes: m_Name, then m_Script, each a length-prefixed, 4-aligned string.</summary>
	static byte[] TextAssetBytes(string name, byte[] script)
	{
		using var ms = new MemoryStream();
		using var w = new AssetsFileWriter(ms);
		w.WriteCountStringInt32(name); w.Align();
		w.Write(script.Length); w.Write(script); w.Align();
		return ms.ToArray();
	}

	static string TextAssetName(AssetsFile file, AssetFileInfo info)
	{
		var r = file.Reader;
		r.Position = info.GetAbsoluteByteOffset(file);
		return r.ReadCountStringInt32();
	}

	/// <summary>A file's Resources paths: from the Resources root, and from every nested folder named resources under it (Unity registers both).</summary>
	static List<string> ResourcesKeys(string root, string file)
	{
		var parts = Path.ChangeExtension(Path.GetRelativePath(root, file), null).Replace('\\', '/').ToLowerInvariant().Split('/');
		var found = new List<string> { string.Join("/", parts) };
		for (int i = 0; i < parts.Length - 1; i++)
			if (parts[i] == "resources") found.Add(string.Join("/", parts.Skip(i + 1)));
		return found;
	}

	/// <summary>Prints the ResourceManager's container, by kind and folder.</summary>
	public static int Dump(string dataDir, string filter = null)
	{
		var manager = new AssetsManager();
		var ggm = manager.LoadAssetsFile(Path.Combine(dataDir, "globalgamemanagers"), false);
		var info = ggm.file.GetAssetsOfType(ResourceManagerId).Single();
		var (container, deps) = ReadResourceManager(ggm.file, info);
		Console.WriteLine($"ResourceManager: {container.Count} entries, {deps.Length} dependency bytes, sorted {container.Select(e => e.Path).SequenceEqual(container.Select(e => e.Path).OrderBy(p => p, StringComparer.Ordinal))}");
		var externals = ggm.file.Metadata.Externals.Select(e => e.PathName).ToList();
		Console.WriteLine("externals: " + string.Join(", ", externals));
		var files = new Dictionary<int, AssetsFileInstance>();
		var kinds = new Dictionary<string, int>();
		foreach (var e in container)
		{
			string kind = "?";
			if (e.FileId > 0)
			{
				if (!files.TryGetValue(e.FileId, out var f))
				{
					string p = Path.Combine(dataDir, Path.GetFileName(externals[e.FileId - 1]));
					files[e.FileId] = f = File.Exists(p) ? manager.LoadAssetsFile(p, false) : null;
				}
				var target = f?.file.GetAssetInfo(e.PathId);
				kind = target == null ? "missing" : ((AssetClassID)target.TypeId).ToString();
			}
			if (filter != null && e.Path.Contains(filter)) Console.WriteLine($"  {e.Path} -> {kind} {e.FileId}:{e.PathId}");
			string folder = e.Path.Contains('/') ? e.Path.Substring(0, e.Path.IndexOf('/')) : "(top)";
			kinds[kind + " " + folder] = kinds.GetValueOrDefault(kind + " " + folder) + 1;
		}
		foreach (var k in kinds.OrderByDescending(k => k.Value)) Console.WriteLine($"  {k.Value,5} {k.Key}");
		return 0;
	}

	/// <summary>Writes OUT_DIR/resources.assets and OUT_DIR/globalgamemanagers from DATA_DIR's: every .json/.txt/.bytes under RESOURCES_DIR becomes the TextAsset at its Resources path (replacing the shipped one there, else added), and container entries of shipped TextAssets the reconstruction no longer has are dropped.</summary>
	public static int Add(string dataDir, string outDir, string resourcesDir)
	{
		var manager = new AssetsManager();
		var ggm = manager.LoadAssetsFile(Path.Combine(dataDir, "globalgamemanagers"), false);
		var res = manager.LoadAssetsFile(Path.Combine(dataDir, "resources.assets"), false);
		var rmInfo = ggm.file.GetAssetsOfType(ResourceManagerId).Single();
		var (container, deps) = ReadResourceManager(ggm.file, rmInfo);
		int resFileId = ggm.file.Metadata.Externals.FindIndex(e => Path.GetFileName(e.PathName) == "resources.assets") + 1;
		if (resFileId == 0) throw new Exception("globalgamemanagers doesn't reference resources.assets");

		var check = res.file.GetAssetsOfType(TextAssetId).First();
		{
			var r = res.file.Reader;
			long start = check.GetAbsoluteByteOffset(res.file);
			r.Position = start;
			r.ReadCountStringInt32(); r.Align();
			int len = r.ReadInt32(); r.Position += len; r.Align();
			if (r.Position - start != check.ByteSize) throw new Exception($"TextAsset layout isn't name+script ({r.Position - start} of {check.ByteSize} bytes)");
		}

		var texts = Directory.GetFiles(resourcesDir, "*", SearchOption.AllDirectories)
			.Where(p => p.EndsWith(".json") || p.EndsWith(".txt") || p.EndsWith(".bytes"))
			.Select(p => (keys: ResourcesKeys(resourcesDir, p), path: p))
			.ToList();
		var keys = texts.SelectMany(t => t.keys).ToHashSet();
		var yamlTexts = Directory.GetFiles(resourcesDir, "*.asset", SearchOption.AllDirectories)
			.Where(p => File.ReadLines(p).Take(4).Any(l => l.StartsWith("--- !u!49 ")))
			.SelectMany(p => ResourcesKeys(resourcesDir, p))
			.ToHashSet();

		bool IsShippedText(Entry e) => e.FileId == resFileId && res.file.GetAssetInfo(e.PathId) is { } i && i.TypeId == TextAssetId;
		var kept = new List<Entry>();
		var shippedText = new Dictionary<string, Entry>();
		int dropped = 0;
		var droppedSample = new List<string>();
		foreach (var e in container)
		{
			if (!IsShippedText(e) || yamlTexts.Contains(e.Path) && !keys.Contains(e.Path)) { kept.Add(e); continue; }
			if (keys.Contains(e.Path) && !shippedText.ContainsKey(e.Path)) { shippedText[e.Path] = e; continue; }
			dropped++;
			if (droppedSample.Count < 6) droppedSample.Add(e.Path);
		}

		long nextPathId = res.file.AssetInfos.Max(a => a.PathId) + 1;
		int replaced = 0, added = 0;
		long bytes = 0;
		var replacedIds = new HashSet<long>();
		foreach (var (fileKeys, path) in texts)
		{
			byte[] data = TextAssetBytes(Path.GetFileNameWithoutExtension(path), File.ReadAllBytes(path));
			bytes += data.Length;
			long pathId;
			Entry shipped = fileKeys.Select(k => shippedText.GetValueOrDefault(k)).FirstOrDefault(e => e != null && !replacedIds.Contains(e.PathId));
			if (shipped != null)
			{
				pathId = shipped.PathId;
				res.file.GetAssetInfo(pathId).SetNewData(data);
				replacedIds.Add(pathId);
				replaced++;
			}
			else
			{
				pathId = nextPathId++;
				var info = AssetFileInfo.Create(res.file, pathId, TextAssetId, ushort.MaxValue, null, false);
				if (info == null) throw new Exception("resources.assets has no TextAsset type to add one by");
				info.SetNewData(data);
				res.file.Metadata.AddAssetInfo(info);
				added++;
			}
			foreach (string key in fileKeys) kept.Add(new Entry(key, resFileId, pathId));
		}
		kept.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
		rmInfo.SetNewData(WriteResourceManager(kept, deps));

		Directory.CreateDirectory(outDir);
		foreach (var (inst, name) in new[] { (res, "resources.assets"), (ggm, "globalgamemanagers") })
		{
			string tmp = Path.Combine(outDir, name + ".unityless-tmp");
			using (var fs = File.Create(tmp))
			using (var w = new AssetsFileWriter(fs))
				inst.file.Write(w);
			File.Move(tmp, Path.Combine(outDir, name), true);
		}
		Console.WriteLine($"add-text: {texts.Count} text files ({bytes / 1024} KiB): {replaced} replaced shipped TextAssets, {added} added; {dropped} shipped TextAsset entries dropped (e.g. {string.Join(", ", droppedSample)}); container {container.Count} -> {kept.Count}");
		return 0;
	}
}
