using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Lokr.Installer
{
	/// <summary>One file the installer fetches (fetch.json): where from, its size and SHA-256 (pinned when the installer is built; an entry without them is never fetched), the folder under the installer's tools it is unpacked into and a file that must be there after.</summary>
	[DataContract]
	internal sealed class Fetch
	{
		/// <summary>What it is, for the player (e.g. "Python 3.14.11 (embeddable, python.org)").</summary>
		[DataMember(Name = "about")]
		internal string About;

		/// <summary>The system it is for: windows or linux.</summary>
		[DataMember(Name = "system")]
		internal string System;

		/// <summary>The download's address.</summary>
		[DataMember(Name = "url")]
		internal string Url;

		/// <summary>Its length in bytes.</summary>
		[DataMember(Name = "size")]
		internal long Size;

		/// <summary>Its SHA-256, lowercase hex.</summary>
		[DataMember(Name = "sha256")]
		internal string Sha256;

		/// <summary>The folder under the installer's tools it is unpacked into.</summary>
		[DataMember(Name = "folder")]
		internal string Folder;

		/// <summary>A file (relative to that folder) that is there once it is unpacked.</summary>
		[DataMember(Name = "check")]
		internal string Check;

		/// <summary>Whether it is pinned (size and hash known), so it may be fetched.</summary>
		internal bool Pinned => Size > 0 && !string.IsNullOrEmpty(Sha256) && Sha256.Length == 64;
	}

	/// <summary>The list of what the installer fetches (fetch.json, carried inside it, or a file given for tests).</summary>
	[DataContract]
	internal sealed class FetchList
	{
		/// <summary>Every file, for both systems.</summary>
		[DataMember(Name = "files")]
		internal List<Fetch> Files = new List<Fetch>();

		/// <summary>The list carried inside the installer, or the file given (--fetches, for tests).</summary>
		internal static FetchList Load(string given)
		{
			using (Stream stream = given != null ? File.OpenRead(given) : Assembly.GetExecutingAssembly().GetManifestResourceStream("fetch.json"))
			{
				if (stream == null)
				{
					throw new InvalidOperationException("this installer was built without its list of downloads (fetch.json)");
				}
				return (FetchList)new DataContractJsonSerializer(typeof(FetchList)).ReadObject(stream);
			}
		}

		/// <summary>The entry for a folder on this system, or null.</summary>
		internal Fetch For(string folder)
		{
			string system = Platform.IsWindows ? "windows" : "linux";
			return Files.FirstOrDefault(f => f.Folder == folder && f.System == system);
		}
	}

	/// <summary>Fetching a pinned file into the installer's tools folder: downloaded with its progress shown, checked by length and SHA-256 (refused and deleted otherwise), unpacked (zip, or tar.gz on Linux), and noted so a later run doesn't fetch it again.</summary>
	internal static class Fetcher
	{
		/// <summary>The note beside an unpacked download: the SHA-256 it was unpacked from.</summary>
		private const string Marker = ".lokr-fetched";

		/// <summary>Whether the folder holds this download already (unpacked from the same pinned file).</summary>
		internal static bool Has(Fetch fetch, string tools)
		{
			string folder = Path.Combine(tools, fetch.Folder);
			string marker = Path.Combine(folder, Marker);
			return File.Exists(marker) && File.ReadAllText(marker).Trim() == fetch.Sha256 && File.Exists(Path.Combine(folder, fetch.Check));
		}

		/// <summary>Fetches and unpacks one download into tools/FOLDER unless it is there already; progress (bytes, of bytes) as it downloads.</summary>
		internal static void Get(Fetch fetch, string tools, Action<string> say, Action<long, long> progress)
		{
			if (Has(fetch, tools))
			{
				say(fetch.About + ": already fetched");
				return;
			}
			if (!fetch.Pinned)
			{
				throw new InvalidOperationException("this installer has no pinned size and SHA-256 for " + fetch.About + " (" + fetch.Url + "), so it doesn't fetch it");
			}
			Directory.CreateDirectory(tools);
			string archive = Path.Combine(tools, Path.GetFileName(new Uri(fetch.Url).AbsolutePath));
			say("Fetching " + fetch.About + " (" + Megabytes(fetch.Size) + ") from " + new Uri(fetch.Url).Host + " ...");
			try
			{
				Download(fetch.Url, archive + ".part", fetch.Size, progress);
			}
			catch (Exception error) when (error is HttpRequestException || error is IOException || error is TaskCanceledException || error is AggregateException)
			{
				if (File.Exists(archive + ".part"))
				{
					File.Delete(archive + ".part");
				}
				throw new InvalidOperationException(fetch.About + " couldn't be downloaded from " + new Uri(fetch.Url).Host + " (" + error.GetBaseException().Message + "): check the internet connection, then run the installer again");
			}
			string problem = Problem(archive + ".part", fetch);
			if (problem != null)
			{
				File.Delete(archive + ".part");
				throw new InvalidOperationException("the download of " + fetch.About + " isn't the pinned file (" + problem + "): it was deleted; try again");
			}
			if (File.Exists(archive))
			{
				File.Delete(archive);
			}
			Patient.MoveFile(archive + ".part", archive);
			string folder = Path.Combine(tools, fetch.Folder);
			string fresh = folder + ".new";
			Patient.DeleteFolder(fresh);
			Unpack(archive, fresh);
			if (!File.Exists(Path.Combine(fresh, fetch.Check)))
			{
				Patient.DeleteFolder(fresh);
				throw new InvalidOperationException(fetch.About + " unpacked without its " + fetch.Check);
			}
			Patient.DeleteFolder(folder);
			Patient.MoveFolder(fresh, folder);
			File.WriteAllText(Path.Combine(folder, Marker), fetch.Sha256 + "\n");
			File.Delete(archive);
			say(fetch.About + ": fetched and checked (SHA-256 " + fetch.Sha256.Substring(0, 16) + "...)");
		}

		/// <summary>Why a file isn't the pinned one (its length or SHA-256), or null when it is.</summary>
		internal static string Problem(string path, Fetch fetch)
		{
			long length = new FileInfo(path).Length;
			if (length != fetch.Size)
			{
				return length + " bytes, not " + fetch.Size;
			}
			string digest = Sha256Of(path);
			return digest == fetch.Sha256.ToLowerInvariant() ? null : "SHA-256 " + digest;
		}

		/// <summary>A file's SHA-256, lowercase hex.</summary>
		internal static string Sha256Of(string path)
		{
			using (SHA256 sha = SHA256.Create())
			using (FileStream stream = File.OpenRead(path))
			{
				return string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2")));
			}
		}

		/// <summary>Downloads url to path (HTTPS through the system's certificates), reporting progress every half megabyte.</summary>
		private static void Download(string url, string path, long expected, Action<long, long> progress)
		{
#if NETFRAMEWORK
			ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
#endif
			using (HttpClient client = new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
			{
				client.DefaultRequestHeaders.UserAgent.ParseAdd("lokr-moddable-installer");
				using (HttpResponseMessage response = client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
				{
					response.EnsureSuccessStatusCode();
					long total = response.Content.Headers.ContentLength ?? expected;
					using (Stream source = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
					using (FileStream target = File.Create(path))
					{
						byte[] buffer = new byte[1 << 16];
						long done = 0, shown = 0;
						int read;
						while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
						{
							target.Write(buffer, 0, read);
							done += read;
							if (done - shown >= 1 << 19)
							{
								progress(done, total);
								shown = done;
							}
						}
						progress(done, total);
					}
				}
			}
		}

		/// <summary>Unpacks a zip (or on Linux a .tar.gz, keeping its files' modes) into a folder.</summary>
		internal static void Unpack(string archive, string folder)
		{
			Directory.CreateDirectory(folder);
			if (archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
			{
				ZipFile.ExtractToDirectory(archive, folder);
				return;
			}
#if NETFRAMEWORK
			throw new InvalidOperationException("only zip downloads on Windows: " + archive);
#else
			using (FileStream file = File.OpenRead(archive))
			using (GZipStream gzip = new GZipStream(file, CompressionMode.Decompress))
			{
				System.Formats.Tar.TarFile.ExtractToDirectory(gzip, folder, true);
			}
#endif
		}

		/// <summary>A length in megabytes, for the player.</summary>
		internal static string Megabytes(long bytes)
		{
			return (bytes / 1048576.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
		}
	}
}
