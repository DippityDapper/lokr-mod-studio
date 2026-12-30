using System.Security.Cryptography;
using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

/// <summary>Checks our own bundle (lokr-modding, docs/modding/shader-presets.md) holds only our work, so it can ship with the builder: lists every object in it, and fails on anything that is or uses the game's (a reference into another file than Unity's built-in resources, a script, a name the game's files have, a texture, sound, text or mesh whose data a game object of that class has, a shader not named "LoKR Modding/...").</summary>
static class OwnBundleCheck
{
	/// <summary>Unity's built-in resource files, the only files a bundle object may point into.</summary>
	static readonly string[] BuiltIn = { "library/unity default resources", "resources/unity default resources", "resources/unity_builtin_extra", "library/unity editor resources" };

	/// <summary>The names Unity gives the parts it makes for every imported font (its glyphs' texture and material), allowed though the game's fonts have them too: the texture's data is still compared with the game's.</summary>
	static readonly (int classId, string name)[] FontParts = { ((int)AssetClassID.Texture2D, "Font Texture"), ((int)AssetClassID.Material, "Font Material") };

	/// <summary>Classes whose serialized data starts with m_Name (NamedObject's, in a player's files).</summary>
	static readonly HashSet<int> NamedFirst = new() { 21, 27, 28, 43, 48, 49, 74, 83, 84, 89, 90, 91, 93, 117, 128, 134, 142, 150, 156, 187, 213, 221, 240, 241, 243, 244, 272, 273, 319, 329, 687078895 };

	/// <summary>Classes whose data is compared with the game's of the same class by hash.</summary>
	static readonly HashSet<int> Hashed = new() { (int)AssetClassID.Texture2D, (int)AssetClassID.AudioClip, (int)AssetClassID.TextAsset, (int)AssetClassID.Mesh };

	/// <summary>One object of our bundle: where it is, its class, its name, its size and its data hash.</summary>
	sealed record Entry(string file, long pathId, int classId, string name, uint bytes, long dataLength, string hash);

	/// <summary>Runs the check: our bundle, the game's data folder (legends_Data of the Steam game, read only), and an optional listing file; 0 when it holds only our work.</summary>
	public static int Run(string bundlePath, string gameData, string listing)
	{
		var problems = new List<string>();
		var ours = new List<Entry>();
		var manager = new AssetsManager();
		var bundle = manager.LoadBundleFile(bundlePath, true);
		for (int i = 0; i < bundle.file.BlockAndDirInfo.DirectoryInfos.Count; i++)
		{
			if (!bundle.file.IsAssetsFile(i)) continue;
			var inst = manager.LoadAssetsFileFromBundle(bundle, i, false);
			foreach (var external in inst.file.Metadata.Externals)
			{
				string path = external.PathName.ToLowerInvariant();
				if (!BuiltIn.Any(b => path.EndsWith(b, StringComparison.Ordinal)))
					problems.Add($"{inst.name} points into {external.PathName}: only Unity's built-in resources may be referenced (name game assets in data and load them at runtime)");
			}
			foreach (var info in inst.file.AssetInfos)
			{
				string name = Name(inst, info);
				int classId = info.TypeId;
				if (classId == (int)AssetClassID.MonoBehaviour || classId == (int)AssetClassID.MonoScript)
					problems.Add($"{(AssetClassID)classId} {name} @{info.PathId}: no scripts in our bundle (a bundle names scripts by assembly, so it would break when a class moves)");
				if (classId == (int)AssetClassID.Shader)
				{
					string shader = manager.GetBaseField(inst, info)["m_ParsedForm"]["m_Name"].AsString;
					name = shader;
					if (!shader.StartsWith("LoKR Modding/", StringComparison.Ordinal))
						problems.Add($"Shader {shader} @{info.PathId} isn't one of ours (\"LoKR Modding/...\")");
				}
				(long length, string hash) = Hashed.Contains(classId) ? Data(manager, bundle, inst, info) : (0L, null);
				ours.Add(new Entry(inst.name, info.PathId, classId, name, info.ByteSize, length, hash));
			}
		}
		var gameNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		var wanted = ours.Where(o => o.hash != null).Select(o => (o.classId, o.dataLength)).ToHashSet();
		var gameHashes = new Dictionary<(int, string), string>();
		int files = 0, compared = 0;
		foreach (string file in GameFiles(gameData))
		{
			try
			{
				compared += ReadGame(file, gameData, gameNames, wanted, gameHashes);
				files++;
			}
			catch (Exception exception)
			{
				problems.Add($"the game's {Path.GetRelativePath(gameData, file)} couldn't be read ({exception.Message}): nothing was compared with it");
			}
		}
		if (files == 0) problems.Add("no game files under " + gameData + " to compare with");
		foreach (var entry in ours)
		{
			if (!string.IsNullOrEmpty(entry.name) && entry.classId != (int)AssetClassID.AssetBundle && !FontParts.Contains((entry.classId, entry.name)) && gameNames.TryGetValue(entry.name, out string where))
				problems.Add($"{(AssetClassID)entry.classId} \"{entry.name}\" @{entry.pathId} has a name the game's {where} has");
			if (entry.hash != null && gameHashes.TryGetValue((entry.classId, entry.hash), out string same))
				problems.Add($"{(AssetClassID)entry.classId} \"{entry.name}\" @{entry.pathId} has the same data as the game's {same}");
		}
		var lines = ours.OrderBy(o => o.classId).ThenBy(o => o.name, StringComparer.Ordinal).ThenBy(o => o.pathId)
			.Select(o => $"{(AssetClassID)o.classId}\t{(string.IsNullOrEmpty(o.name) ? "-" : o.name)}\t{o.bytes} bytes{(o.hash == null ? "" : $"\tdata {o.dataLength} bytes sha256 {o.hash[..16]}")}\t{o.file}@{o.pathId}").ToList();
		string summary = $"{ours.Count} objects ({string.Join(", ", ours.GroupBy(o => (AssetClassID)o.classId).OrderBy(g => g.Key.ToString()).Select(g => g.Count() + " " + g.Key))}); compared with {gameNames.Count} names in {files} game files and the data of {compared} game objects of the same class and size";
		string report = $"# {Path.GetFileName(bundlePath)}: every object (class, name, size, data hash, file@path id)\n# {summary}\n" + string.Join("\n", lines) + "\n";
		if (listing != null) File.WriteAllText(listing, report); else Console.Write(report);
		foreach (string problem in problems) Console.WriteLine("  refused: " + problem);
		Console.WriteLine((problems.Count == 0 ? "OWN_BUNDLE_CHECK ok: " : $"OWN_BUNDLE_CHECK FAILED ({problems.Count} problems): ") + summary);
		return problems.Count == 0 ? 0 : 1;
	}

	/// <summary>The game's serialized files and bundles under its data folder (our own bundle, manifests and logs left out).</summary>
	static IEnumerable<string> GameFiles(string gameData)
	{
		foreach (string file in Directory.EnumerateFiles(gameData, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
		{
			string name = Path.GetFileName(file);
			if (name == "lokr-modding" || file.Contains(Path.DirectorySeparatorChar + "Managed" + Path.DirectorySeparatorChar) || name.EndsWith(".manifest") || name.EndsWith(".json") || name.EndsWith(".resS") || name.EndsWith(".resource") || name.EndsWith(".dll") || name.EndsWith(".txt") || name.EndsWith(".config") || name.EndsWith(".info")) continue;
			if (IsBundle(file) || IsSerialized(file)) yield return file;
		}
	}

	static bool IsBundle(string file)
	{
		using var stream = File.OpenRead(file);
		var head = new byte[7];
		return stream.Read(head, 0, 7) == 7 && Encoding.ASCII.GetString(head) == "UnityFS";
	}

	static bool IsSerialized(string file)
	{
		string name = Path.GetFileName(file);
		return name.EndsWith(".assets") || name.StartsWith("level") && !name.Contains('.') || name == "globalgamemanagers";
	}

	/// <summary>Adds a game file's object names (and its bundles' container names) to names, and the data hashes of its objects of a class and size one of ours has to hashes; how many objects' data it hashed.</summary>
	static int ReadGame(string file, string gameData, Dictionary<string, string> names, HashSet<(int, long)> wanted, Dictionary<(int, string), string> hashes)
	{
		var manager = new AssetsManager();
		string where = Path.GetRelativePath(gameData, file).Replace('\\', '/');
		int hashed = 0;
		try
		{
			var instances = new List<(AssetsFileInstance inst, BundleFileInstance bundle)>();
			if (IsBundle(file))
			{
				var bundle = manager.LoadBundleFile(file, true);
				for (int i = 0; i < bundle.file.BlockAndDirInfo.DirectoryInfos.Count; i++)
					if (bundle.file.IsAssetsFile(i)) instances.Add((manager.LoadAssetsFileFromBundle(bundle, i, false), bundle));
			}
			else
			{
				instances.Add((manager.LoadAssetsFile(file, false), null));
			}
			foreach (var (inst, bundle) in instances)
			{
				foreach (var info in inst.file.AssetInfos)
				{
					string name = Name(inst, info);
					if (!string.IsNullOrEmpty(name)) names.TryAdd(name, where);
					if (info.TypeId == (int)AssetClassID.AssetBundle && inst.file.Metadata.TypeTreeEnabled)
					{
						foreach (var pair in manager.GetBaseField(inst, info)["m_Container.Array"].Children)
							names.TryAdd(Path.GetFileNameWithoutExtension(pair["first"].AsString), where);
					}
					if (info.TypeId == (int)AssetClassID.Shader && inst.file.Metadata.TypeTreeEnabled)
						names.TryAdd(manager.GetBaseField(inst, info)["m_ParsedForm"]["m_Name"].AsString, where);
					if (Hashed.Contains(info.TypeId) && inst.file.Metadata.TypeTreeEnabled && bundle != null && wanted.Any(w => w.Item1 == info.TypeId))
					{
						int classId = info.TypeId;
						(long length, string hash) = Data(manager, bundle, inst, info, l => wanted.Contains((classId, l)));
						if (hash != null)
						{
							hashes.TryAdd((info.TypeId, hash), where + " " + name);
							hashed++;
						}
					}
				}
			}
		}
		finally
		{
			manager.UnloadAll(true);
		}
		return hashed;
	}

	/// <summary>An object's name read from its first bytes (a named class's m_Name; a GameObject's after its components and layer; a MonoBehaviour's after its object, enabled flag and script), or null.</summary>
	static string Name(AssetsFileInstance inst, AssetFileInfo info)
	{
		var reader = inst.file.Reader;
		long start = info.GetAbsoluteByteOffset(inst.file), end = start + info.ByteSize;
		reader.Position = start;
		if (info.TypeId == (int)AssetClassID.GameObject)
		{
			int components = reader.ReadInt32();
			if (components < 0 || components > 10000) return null;
			reader.Position += components * 12L + 4;
		}
		else if (info.TypeId == (int)AssetClassID.MonoBehaviour)
		{
			reader.Position += 12 + 4 + 12;
		}
		else if (!NamedFirst.Contains(info.TypeId))
		{
			return null;
		}
		if (reader.Position + 4 > end) return null;
		int length = reader.ReadInt32();
		if (length <= 0 || length > 512 || reader.Position + length > end) return null;
		string text = Encoding.UTF8.GetString(reader.ReadBytes(length));
		return text.All(c => !char.IsControl(c)) ? text : null;
	}

	/// <summary>The length and SHA-256 of an object's data in a bundle: a texture's image (inline or streamed), a sound's or a text's bytes, a mesh's vertices and indices; (0, null) when it has none, or when want refuses its length (then nothing is read or hashed).</summary>
	static (long, string) Data(AssetsManager manager, BundleFileInstance bundle, AssetsFileInstance inst, AssetFileInfo info, Func<long, bool> want = null)
	{
		var field = manager.GetBaseField(inst, info);
		Func<byte[]> read = null;
		long length = 0;
		switch ((AssetClassID)info.TypeId)
		{
			case AssetClassID.Texture2D:
				byte[] inline = field["image data"].AsByteArray;
				if (inline != null && inline.Length > 0)
				{
					length = inline.Length;
					read = () => inline;
				}
				else if (!field["m_StreamData"].IsDummy)
				{
					var stream = field["m_StreamData"];
					length = stream["size"].AsUInt;
					read = () => Streamed(bundle, stream["path"].AsString, (long)stream["offset"].AsULong, stream["size"].AsUInt);
				}
				break;
			case AssetClassID.AudioClip:
				var resource = field["m_Resource"];
				length = (long)resource["m_Size"].AsULong;
				read = () => Streamed(bundle, resource["m_Source"].AsString, (long)resource["m_Offset"].AsULong, (uint)resource["m_Size"].AsULong);
				break;
			case AssetClassID.TextAsset:
				byte[] text = Encoding.UTF8.GetBytes(field["m_Script"].AsString ?? "");
				length = text.Length;
				read = () => text;
				break;
			case AssetClassID.Mesh:
				byte[] vertices = field["m_VertexData"]["m_DataSize"].AsByteArray ?? Array.Empty<byte>();
				byte[] indices = field["m_IndexBuffer.Array"].Children.Select(c => (byte)c.AsInt).ToArray();
				byte[] mesh = vertices.Concat(indices).ToArray();
				length = mesh.Length;
				read = () => mesh;
				break;
		}
		if (read == null || length == 0 || want != null && !want(length)) return (length, null);
		byte[] bytes = read();
		if (bytes == null || bytes.Length == 0) return (0, null);
		return (bytes.Length, Convert.ToHexString(SHA256.HashData(bytes)));
	}

	/// <summary>Bytes a streamed object keeps in the bundle's .resS or .resource file ("archive:/CAB-.../CAB-....resS"), or null.</summary>
	static byte[] Streamed(BundleFileInstance bundle, string path, long offset, uint size)
	{
		if (string.IsNullOrEmpty(path) || size == 0) return null;
		int index = bundle.file.GetFileIndex(Path.GetFileName(path));
		if (index < 0) return null;
		bundle.file.GetFileRange(index, out long start, out long length);
		if (offset + size > length) return null;
		var reader = bundle.file.DataReader;
		reader.Position = start + offset;
		return reader.ReadBytes((int)size);
	}
}
