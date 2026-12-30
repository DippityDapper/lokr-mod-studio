using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;

namespace Lokr.Installer
{
	/// <summary>What the installer carries (payload.zip, built by build.sh): the builder as the lokr-modding release has it (builder/, recipe/, project/, mod-studio/; a local test build has the reconstruction's sources in project/ instead of the recipe, and LOCAL-ONLY), and its two .NET tools prebuilt (tools/patcher, tools/csc with the Roslyn DLLs). Unpacked into the workspace's installer/payload when it differs from what is there.</summary>
	internal static class Payload
	{
		/// <summary>The note in the unpacked folder: the SHA-256 of the payload it came from.</summary>
		private const string Marker = ".lokr-payload";

		/// <summary>Opens the carried payload's stream (null when the installer was built without one); tests give their own.</summary>
		internal static Func<Stream> Open = () => Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip");

		/// <summary>Whether this installer carries a payload.</summary>
		internal static bool Carried
		{
			get
			{
				using (Stream stream = Open())
				{
					return stream != null;
				}
			}
		}

		/// <summary>The carried payload's SHA-256.</summary>
		internal static string Hash()
		{
			using (Stream stream = Open() ?? throw new InvalidOperationException("this installer was built without the builder (payload.zip)"))
			using (SHA256 sha = SHA256.Create())
			{
				return string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2")));
			}
		}

		/// <summary>A text file in the carried payload, or null.</summary>
		internal static string Text(string name)
		{
			using (Stream stream = Open())
			{
				if (stream == null)
				{
					return null;
				}
				using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read))
				{
					ZipArchiveEntry entry = zip.GetEntry(name);
					if (entry == null)
					{
						return null;
					}
					using (StreamReader reader = new StreamReader(entry.Open()))
					{
						return reader.ReadToEnd();
					}
				}
			}
		}

		/// <summary>Unpacks the payload into folder unless the same one is there; whether it unpacked.</summary>
		internal static bool Unpack(string folder, string hash)
		{
			string marker = Path.Combine(folder, Marker);
			if (File.Exists(marker) && File.ReadAllText(marker).Trim() == hash)
			{
				return false;
			}
			string fresh = folder + ".new";
			Patient.DeleteFolder(fresh);
			Directory.CreateDirectory(fresh);
			using (Stream stream = Open())
			using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read))
			{
				string root = Path.GetFullPath(fresh) + Path.DirectorySeparatorChar;
				foreach (ZipArchiveEntry entry in zip.Entries)
				{
					string path = Path.GetFullPath(Path.Combine(fresh, entry.FullName));
					if (!path.StartsWith(root, StringComparison.Ordinal))
					{
						throw new InvalidOperationException("the payload has a file outside its folder: " + entry.FullName);
					}
					if (entry.FullName.EndsWith("/"))
					{
						Directory.CreateDirectory(path);
						continue;
					}
					Directory.CreateDirectory(Path.GetDirectoryName(path));
					entry.ExtractToFile(path, true);
				}
			}
			Patient.DeleteFolder(folder);
			Patient.MoveFolder(fresh, folder);
			File.WriteAllText(marker, hash + "\n");
			return true;
		}
	}
}
