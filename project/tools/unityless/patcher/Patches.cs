using System.Globalization;
using System.Text.Json;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

/// <summary>The builder's field patches (tools/unityless/patches/README.md): objects of the shipped bundles found by GameObject path and component class (or an asset by class and name), checked against the values the patch expects, then given the patch's values or references, in the moddable copy only.</summary>
static class Patches
{
	/// <summary>One patch of a patch list.</summary>
	sealed class Patch
	{
		public string Id, Why, Bundle, Scene, Object, Component, AssetClass, AssetName;
		public int? Index;
		public JsonElement Expect, Set;
	}

	/// <summary>Applies a patch list to a game copy's data folder (or with check, only finds and checks every patch against the game's data, writing nothing); exit 1 when a patch can't be applied.</summary>
	public static int Apply(string listPath, string gameData, string copyData, bool check)
	{
		var patches = Read(listPath);
		if (!check && Path.GetFullPath(copyData).Replace('\\', '/').Contains("/steamapps/common/"))
		{
			Console.WriteLine("refusing to patch a Steam library folder: patch a copy");
			return 1;
		}
		int applied = 0, failed = 0;
		foreach (var group in patches.GroupBy(p => p.Bundle))
		{
			string source = Path.Combine(check ? gameData : copyData, "StreamingAssets", "AssetBundles", "Windows", group.Key);
			if (!File.Exists(source)) { Console.WriteLine($"FAIL bundle {group.Key}: not in {Path.GetDirectoryName(source)}"); failed += group.Count(); continue; }
			var manager = new AssetsManager();
			var files = DataFile.Open(manager, source);
			var changed = new HashSet<DataFile>();
			foreach (var patch in group)
			{
				try
				{
					var (file, info, field) = Find(files, patch);
					CheckExpected(file, field, patch);
					if (!check)
					{
						SetValues(file, field, patch);
						info.SetNewData(field);
						changed.Add(file);
					}
					applied++;
					Console.WriteLine($"{(check ? "ok" : "applied")} {patch.Id}: {group.Key} {patch.Object ?? patch.AssetClass + " " + patch.AssetName}{(patch.Component != null ? " " + patch.Component : "")}");
				}
				catch (Exception e)
				{
					failed++;
					Console.WriteLine($"FAIL {patch.Id}: {e.Message}");
				}
			}
			if (check || changed.Count == 0) continue;
			var bundle = files[0].Bundle;
			foreach (var file in changed)
				bundle.file.BlockAndDirInfo.DirectoryInfos[file.Index].SetNewData(file.Inst.file);
			string temp = source + ".patching";
			using (var fs = File.Create(temp))
			using (var w = new AssetsFileWriter(fs))
				bundle.file.Write(w);
			manager.UnloadAll(true);
			File.Move(temp, source, true);
			Console.WriteLine($"wrote {group.Key} ({new FileInfo(source).Length / 1024} KiB, uncompressed)");
		}
		Console.WriteLine($"patches: {applied} {(check ? "found and as expected" : "applied")}, {failed} failed");
		return failed == 0 ? 0 : 1;
	}

	static List<Patch> Read(string listPath)
	{
		using var doc = JsonDocument.Parse(File.ReadAllText(listPath), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
		var root = doc.RootElement;
		if (root.GetProperty("format").GetInt32() != 1) throw new Exception("patch list format " + root.GetProperty("format") + " (this patcher reads 1)");
		var list = new List<Patch>();
		foreach (var p in root.GetProperty("patches").EnumerateArray())
		{
			string S(string name) => p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
			var patch = new Patch
			{
				Id = S("id") ?? throw new Exception("a patch without an id"),
				Why = S("why"),
				Bundle = S("bundle") ?? throw new Exception(S("id") + ": no bundle"),
				Scene = S("scene"),
				Object = S("object"),
				Component = S("component"),
				Index = p.TryGetProperty("index", out var i) ? i.GetInt32() : null,
				Expect = p.TryGetProperty("expect", out var e) ? e.Clone() : default,
				Set = p.TryGetProperty("set", out var s) ? s.Clone() : throw new Exception(S("id") + ": nothing to set"),
			};
			if (p.TryGetProperty("asset", out var a))
			{
				patch.AssetClass = a.GetProperty("class").GetString();
				patch.AssetName = a.GetProperty("name").GetString();
			}
			if ((patch.Object == null) == (patch.AssetClass == null)) throw new Exception(patch.Id + ": give either \"object\" (with \"component\") or \"asset\"");
			list.Add(patch);
		}
		return list;
	}

	/// <summary>Whether an object's class (a Unity class, or a MonoBehaviour's script, by full or short name) is the one named.</summary>
	static bool IsClass(DataFile file, AssetFileInfo info, string cls)
	{
		if (((AssetClassID)info.TypeId).ToString().Equals(cls, StringComparison.OrdinalIgnoreCase)) return true;
		if (info.TypeId != (int)AssetClassID.MonoBehaviour) return false;
		string script = file.ScriptClass(info);
		return script != null && (script.Equals(cls, StringComparison.Ordinal) || script.EndsWith("." + cls, StringComparison.Ordinal));
	}

	static (DataFile, AssetFileInfo, AssetTypeValueField) Find(List<DataFile> files, Patch patch)
	{
		var candidates = files.Where(f => f.Inst.file.Metadata.TypeTreeEnabled && (patch.Scene == null || string.Equals(f.Scene, patch.Scene, StringComparison.OrdinalIgnoreCase))).ToList();
		if (patch.Scene != null && candidates.Count == 0) throw new Exception($"no scene {patch.Scene} in {patch.Bundle}");
		var found = new List<(DataFile, AssetFileInfo)>();
		foreach (var f in candidates)
		{
			if (patch.AssetClass != null)
			{
				foreach (var info in f.Inst.file.AssetInfos)
					if (IsClass(f, info, patch.AssetClass) && f.Manager.GetBaseField(f.Inst, info)["m_Name"].AsString == patch.AssetName)
						found.Add((f, info));
				continue;
			}
			if (!f.GameObjectsByPath().TryGetValue(patch.Object, out long go)) continue;
			var goInfo = f.Inst.file.GetAssetInfo(go);
			if (patch.Component == null) { found.Add((f, goInfo)); continue; }
			foreach (var c in f.Manager.GetBaseField(f.Inst, goInfo)["m_Component.Array"].Children)
			{
				var ci = f.Inst.file.GetAssetInfo(c["component.m_PathID"].AsLong);
				if (ci != null && IsClass(f, ci, patch.Component)) found.Add((f, ci));
			}
		}
		string what = patch.Object != null ? $"{patch.Object}{(patch.Component != null ? " " + patch.Component : "")}" : $"{patch.AssetClass} {patch.AssetName}";
		if (found.Count == 0) throw new Exception($"no {what} in {patch.Bundle}{(patch.Scene != null ? " scene " + patch.Scene : "")}");
		if (patch.Index == null && found.Count > 1) throw new Exception($"{what}: {found.Count} found, give \"index\"");
		int index = patch.Index ?? 0;
		if (index < 0 || index >= found.Count) throw new Exception($"{what}: index {index}, but {found.Count} found");
		var (file, chosen) = found[index];
		return (file, chosen, file.Manager.GetBaseField(file.Inst, chosen));
	}

	static void CheckExpected(DataFile file, AssetTypeValueField field, Patch patch)
	{
		if (patch.Expect.ValueKind != JsonValueKind.Object) return;
		foreach (var e in patch.Expect.EnumerateObject())
		{
			var f = Field(field, e.Name);
			string actual = Describe(file, f), expected = Describe(e.Value);
			if (actual != expected) throw new Exception($"{e.Name} is {actual}, the patch expects {expected} (the game changed: check the patch)");
		}
	}

	static AssetTypeValueField Field(AssetTypeValueField field, string path)
	{
		var f = field[path];
		if (f == null || f.IsDummy) throw new Exception("no field " + path);
		return f;
	}

	/// <summary>A field's value as text for comparing: a number, true/false, a string in quotes, or a reference as class:name.</summary>
	static string Describe(DataFile file, AssetTypeValueField f)
	{
		if (!f["m_PathID"].IsDummy && !f["m_FileID"].IsDummy)
		{
			long id = f["m_PathID"].AsLong;
			if (id == 0) return "null";
			var inst = file.Resolve(f["m_FileID"].AsInt);
			var info = inst?.file.GetAssetInfo(id);
			if (info == null) return "missing";
			var target = file.Manager.GetBaseField(inst, info);
			return ((AssetClassID)info.TypeId) + ":" + (target["m_Name"].IsDummy ? "" : target["m_Name"].AsString);
		}
		if (f.Value == null) throw new Exception(f.FieldName + " is not a value or a reference");
		return f.Value.ValueType switch
		{
			AssetValueType.Bool => f.AsBool ? "true" : "false",
			AssetValueType.String => "\"" + f.AsString + "\"",
			AssetValueType.Float => f.AsFloat.ToString("R", CultureInfo.InvariantCulture),
			AssetValueType.Double => f.AsDouble.ToString("R", CultureInfo.InvariantCulture),
			_ => f.Value.AsObject.ToString(),
		};
	}

	static string Describe(JsonElement e) => e.ValueKind switch
	{
		JsonValueKind.True => "true",
		JsonValueKind.False => "false",
		JsonValueKind.String => "\"" + e.GetString() + "\"",
		JsonValueKind.Null => "null",
		JsonValueKind.Number => e.TryGetInt64(out long l) ? l.ToString(CultureInfo.InvariantCulture) : e.GetDouble().ToString("R", CultureInfo.InvariantCulture),
		JsonValueKind.Object => e.GetProperty("class").GetString() + ":" + e.GetProperty("name").GetString(),
		_ => e.ToString(),
	};

	static void SetValues(DataFile file, AssetTypeValueField field, Patch patch)
	{
		foreach (var s in patch.Set.EnumerateObject())
		{
			var f = Field(field, s.Name);
			if (s.Value.ValueKind == JsonValueKind.Object || s.Value.ValueKind == JsonValueKind.Null)
			{
				SetReference(file, f, s.Value, s.Name);
				continue;
			}
			if (f.Value == null) throw new Exception(s.Name + " is not a value");
			switch (f.Value.ValueType)
			{
				case AssetValueType.Bool: f.AsBool = s.Value.GetBoolean(); break;
				case AssetValueType.String: f.AsString = s.Value.GetString(); break;
				case AssetValueType.Float: f.AsFloat = (float)s.Value.GetDouble(); break;
				case AssetValueType.Double: f.AsDouble = s.Value.GetDouble(); break;
				case AssetValueType.Int64: f.AsLong = s.Value.GetInt64(); break;
				case AssetValueType.UInt64: f.AsULong = s.Value.GetUInt64(); break;
				case AssetValueType.UInt32: f.AsUInt = s.Value.GetUInt32(); break;
				default: f.AsInt = s.Value.GetInt32(); break;
			}
		}
	}

	/// <summary>Points a reference field at an object of the same bundle by class and name (in this file, or a bundle file it already names), or at nothing for null.</summary>
	static void SetReference(DataFile file, AssetTypeValueField f, JsonElement value, string name)
	{
		if (f["m_PathID"].IsDummy) throw new Exception(name + " is not a reference");
		if (value.ValueKind == JsonValueKind.Null) { f["m_FileID"].AsInt = 0; f["m_PathID"].AsLong = 0; return; }
		string cls = value.GetProperty("class").GetString(), target = value.GetProperty("name").GetString();
		var externals = file.Inst.file.Metadata.Externals;
		for (int fileId = 0; fileId <= externals.Count; fileId++)
		{
			var inst = file.Resolve(fileId);
			if (inst == null || !inst.file.Metadata.TypeTreeEnabled) continue;
			var probe = new DataFile { Manager = file.Manager, Bundle = file.Bundle, Inst = inst, Index = file.Index };
			foreach (var info in inst.file.AssetInfos)
			{
				if (!IsClass(probe, info, cls)) continue;
				var t = file.Manager.GetBaseField(inst, info);
				if (t["m_Name"].IsDummy || t["m_Name"].AsString != target) continue;
				f["m_FileID"].AsInt = fileId;
				f["m_PathID"].AsLong = info.PathId;
				return;
			}
		}
		throw new Exception($"{name}: no {cls} {target} in this file or the files it names");
	}
}
