using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

/// <summary>Gives a game copy its own name, so Unity keeps its saves, settings and log apart from the original game's: the product name (and the company, when given) in globalgamemanagers' PlayerSettings and in app.info (Unity's persistent data folder and registry key are company/product, its window's title the product).</summary>
static class Identity
{
	const int PlayerSettingsId = 129;

	/// <summary>A length-prefixed, 4-aligned string as Unity serializes it.</summary>
	static byte[] Aligned(string text)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(text);
		var out_ = new byte[4 + (bytes.Length + 3) / 4 * 4];
		BitConverter.GetBytes(bytes.Length).CopyTo(out_, 0);
		bytes.CopyTo(out_, 4);
		return out_;
	}

	static int IndexOf(byte[] data, byte[] part)
	{
		for (int i = 0; i + part.Length <= data.Length; i += 4)
			if (data.AsSpan(i, part.Length).SequenceEqual(part)) return i;
		return -1;
	}

	/// <summary>Renames the product of the player data folder DATA_DIR (in place) to PRODUCT, and its company to COMPANY when given, else keeping it (app.info's first line; PlayerSettings' product is the string after the company there, whatever app.info says); prints the old and new names.</summary>
	public static int Set(string dataDir, string product, string newCompany = null)
	{
		string appInfo = Path.Combine(dataDir, "app.info");
		string[] names = File.ReadAllText(appInfo).Split('\n');
		string company = names[0].Trim(), old = names.Length > 1 ? names[1].Trim() : "";
		newCompany = string.IsNullOrEmpty(newCompany) ? company : newCompany;
		string path = Path.Combine(dataDir, "globalgamemanagers");
		var manager = new AssetsManager();
		var ggm = manager.LoadAssetsFile(path, false);
		var info = ggm.file.GetAssetsOfType(PlayerSettingsId).Single();
		var r = ggm.file.Reader;
		r.Position = info.GetAbsoluteByteOffset(ggm.file);
		byte[] data = r.ReadBytes((int)info.ByteSize);
		byte[] companyBytes = Aligned(company);
		int at = IndexOf(data, companyBytes);
		if (at < 0) throw new Exception($"PlayerSettings doesn't hold the company app.info names ({company})");
		int productAt = at + companyBytes.Length;
		int length = BitConverter.ToInt32(data, productAt);
		if (length < 0 || productAt + 4 + length > data.Length) throw new Exception("PlayerSettings' product name can't be read");
		string current = Encoding.UTF8.GetString(data, productAt + 4, length);
		int end = productAt + 4 + (length + 3) / 4 * 4;
		if (current == product && old == product && newCompany == company)
		{
			Console.WriteLine($"identity: already {company}/{product}");
			manager.UnloadAll(true);
			return 0;
		}
		byte[] changed = data.Take(at).Concat(Aligned(newCompany)).Concat(Aligned(product)).Concat(data.Skip(end)).ToArray();
		old = current;
		info.SetNewData(changed);
		string tmp = path + ".unityless-tmp";
		using (var fs = File.Create(tmp))
		using (var w = new AssetsFileWriter(fs))
			ggm.file.Write(w);
		manager.UnloadAll(true);
		File.Move(tmp, path, true);
		File.Delete(appInfo);
		File.WriteAllText(appInfo, newCompany + "\n" + product);
		Console.WriteLine($"identity: {company}/{old} -> {newCompany}/{product} (PlayerSettings, app.info)");
		return 0;
	}
}
