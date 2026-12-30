using System.Text.Json;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

/// <summary>The index of a bundle's sprites that Unity can't load by their own name: the sprites of a sheet, which the shipped bundles list in their container only under the sheet's name. The game's name fallback in the copy made without Unity reads it (ShippedSpriteSheets), so a sprite asked for by its name is found as in the project's rebuilt bundles.</summary>
static class SpriteSheets
{
	/// <summary>Writes OUT as {"bundle": its name, "sprites": {a sprite's name in lower case: the container name it loads under}} for every Sprite not in the container under its own name; prints how many there are.</summary>
	public static int Write(string bundlePath, string output)
	{
		var manager = new AssetsManager();
		var bundle = manager.LoadBundleFile(bundlePath, true);
		var sprites = new SortedDictionary<string, string>(StringComparer.Ordinal);
		string bundleName = Path.GetFileName(bundlePath);
		int named = 0, again = 0, unlisted = 0;
		for (int i = 0; i < bundle.file.BlockAndDirInfo.DirectoryInfos.Count; i++)
		{
			if (!bundle.file.IsAssetsFile(i)) continue;
			var inst = manager.LoadAssetsFileFromBundle(bundle, i, false);
			var names = new HashSet<string>(StringComparer.Ordinal);
			var containers = new Dictionary<long, string>();
			foreach (var info in inst.file.GetAssetsOfType(AssetClassID.AssetBundle))
			{
				var field = manager.GetBaseField(inst, info);
				bundleName = field["m_Name"].AsString;
				foreach (var entry in field["m_Container.Array"].Children)
				{
					string name = entry["first"].AsString;
					names.Add(name);
					if (entry["second"]["asset"]["m_FileID"].AsInt == 0)
						containers.TryAdd(entry["second"]["asset"]["m_PathID"].AsLong, name);
				}
			}
			foreach (var info in inst.file.GetAssetsOfType(AssetClassID.Sprite))
			{
				string sprite = manager.GetBaseField(inst, info)["m_Name"].AsString.ToLowerInvariant();
				if (names.Contains(sprite)) { named++; continue; }
				if (!containers.TryGetValue(info.PathId, out string container)) { unlisted++; continue; }
				if (!sprites.TryAdd(sprite, container)) again++;
			}
		}
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
		File.WriteAllText(output, JsonSerializer.Serialize(new Dictionary<string, object> { ["bundle"] = bundleName, ["sprites"] = sprites }, new JsonSerializerOptions { WriteIndented = true }) + "\n");
		Console.WriteLine($"sprite-sheets: {bundleName}: {sprites.Count} sprites only in sheets indexed, {named} loadable by their own name, {again} names in more than one sheet (the first kept), {unlisted} in no container");
		return 0;
	}
}
