using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Xunit;

namespace Lokr.Installer.Tests
{
	/// <summary>A folder for one test, deleted after.</summary>
	public sealed class Scratch : IDisposable
	{
		public string Root { get; } = Directory.CreateTempSubdirectory("lokr-installer-test.").FullName;

		public string At(string relative)
		{
			return Path.Combine(Root, relative);
		}

		public string Write(string relative, string text)
		{
			string path = At(relative);
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, text);
			return path;
		}

		public void Dispose()
		{
			Directory.Delete(Root, true);
		}
	}

	/// <summary>An HTTP server on 127.0.0.1 serving files from memory, counting requests.</summary>
	public sealed class LocalServer : IDisposable
	{
		private readonly HttpListener listener = new HttpListener();

		private readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();

		public int Requests;

		public string Address { get; }

		public LocalServer()
		{
			TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
			probe.Start();
			int port = ((IPEndPoint)probe.LocalEndpoint).Port;
			probe.Stop();
			Address = "http://127.0.0.1:" + port + "/";
			listener.Prefixes.Add(Address);
			listener.Start();
			new Thread(Serve) { IsBackground = true }.Start();
		}

		public string Add(string name, byte[] data)
		{
			files[name] = data;
			return Address + name;
		}

		private void Serve()
		{
			while (listener.IsListening)
			{
				HttpListenerContext context;
				try
				{
					context = listener.GetContext();
				}
				catch (Exception)
				{
					return;
				}
				Interlocked.Increment(ref Requests);
				string name = context.Request.Url.AbsolutePath.TrimStart('/');
				if (files.TryGetValue(name, out byte[] data))
				{
					context.Response.ContentLength64 = data.Length;
					context.Response.OutputStream.Write(data, 0, data.Length);
				}
				else
				{
					context.Response.StatusCode = 404;
				}
				context.Response.Close();
			}
		}

		public void Dispose()
		{
			listener.Stop();
			listener.Close();
		}
	}

	public class FetchTests
	{
		private static byte[] Zip(params (string name, string text)[] entries)
		{
			using (MemoryStream memory = new MemoryStream())
			{
				using (ZipArchive zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
				{
					foreach ((string name, string text) in entries)
					{
						using (StreamWriter writer = new StreamWriter(zip.CreateEntry(name).Open()))
						{
							writer.Write(text);
						}
					}
				}
				return memory.ToArray();
			}
		}

		private static string Hex(byte[] data)
		{
			return Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
		}

		private static Fetch Pinned(string url, byte[] data, string folder, string check)
		{
			return new Fetch { About = folder, System = "linux", Url = url, Size = data.Length, Sha256 = Hex(data), Folder = folder, Check = check };
		}

		[Fact]
		public void PinnedDownloadIsCheckedUnpackedAndNotFetchedAgain()
		{
			using (Scratch scratch = new Scratch())
			using (LocalServer server = new LocalServer())
			{
				byte[] zip = Zip(("python.exe", "py"), ("lib/os.py", "os"));
				Fetch fetch = Pinned(server.Add("python-embed.zip", zip), zip, "python", "python.exe");
				List<string> said = new List<string>();
				List<long> progress = new List<long>();
				Fetcher.Get(fetch, scratch.At("tools"), said.Add, (done, total) => progress.Add(done));
				Assert.Equal("py", File.ReadAllText(scratch.At("tools/python/python.exe")));
				Assert.Equal("os", File.ReadAllText(scratch.At("tools/python/lib/os.py")));
				Assert.Equal(zip.Length, progress.Last());
				Assert.False(File.Exists(scratch.At("tools/python-embed.zip")));
				Assert.True(Fetcher.Has(fetch, scratch.At("tools")));
				Fetcher.Get(fetch, scratch.At("tools"), said.Add, (done, total) => { });
				Assert.Equal(1, server.Requests);
				Assert.Contains(said, l => l.Contains("already fetched"));
			}
		}

		[Fact]
		public void WrongFileIsRefusedAndDeleted()
		{
			using (Scratch scratch = new Scratch())
			using (LocalServer server = new LocalServer())
			{
				byte[] zip = Zip(("python.exe", "py"));
				byte[] other = Zip(("python.exe", "something else"));
				Fetch fetch = Pinned(server.Add("python-embed.zip", other), zip, "python", "python.exe");
				fetch.Size = other.Length;
				InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Fetcher.Get(fetch, scratch.At("tools"), l => { }, (d, t) => { }));
				Assert.Contains("isn't the pinned file", error.Message);
				Assert.Empty(Directory.GetFileSystemEntries(scratch.At("tools")));
				fetch.Size = zip.Length;
				error = Assert.Throws<InvalidOperationException>(() => Fetcher.Get(fetch, scratch.At("tools"), l => { }, (d, t) => { }));
				Assert.Contains("bytes, not", error.Message);
			}
		}

		[Fact]
		public void UnreachableServerIsSaidPlainly()
		{
			using (Scratch scratch = new Scratch())
			{
				int port;
				using (LocalServer server = new LocalServer())
				{
					port = new Uri(server.Address).Port;
				}
				byte[] zip = Zip(("python.exe", "py"));
				Fetch fetch = Pinned("http://127.0.0.1:" + port + "/python-embed.zip", zip, "python", "python.exe");
				InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Fetcher.Get(fetch, scratch.At("tools"), l => { }, (d, t) => { }));
				Assert.Contains("couldn't be downloaded from 127.0.0.1", error.Message);
				Assert.Contains("check the internet connection", error.Message);
				Assert.Empty(Directory.GetFileSystemEntries(scratch.At("tools")));
			}
		}

		[Fact]
		public void UnpinnedEntryIsNeverFetched()
		{
			using (Scratch scratch = new Scratch())
			using (LocalServer server = new LocalServer())
			{
				Fetch fetch = new Fetch { About = "Python", System = "linux", Url = server.Add("p.zip", Zip(("python.exe", "py"))), Folder = "python", Check = "python.exe" };
				InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Fetcher.Get(fetch, scratch.At("tools"), l => { }, (d, t) => { }));
				Assert.Contains("no pinned size and SHA-256", error.Message);
				Assert.Equal(0, server.Requests);
			}
		}

		[Fact]
		public void TarGzKeepsTheProgramsMode()
		{
			if (Platform.IsWindows)
			{
				return;
			}
			using (Scratch scratch = new Scratch())
			using (LocalServer server = new LocalServer())
			{
				string source = scratch.Write("src/dotnet", "#!/bin/sh\necho hi\n");
				File.SetUnixFileMode(source, (UnixFileMode)Convert.ToInt32("755", 8));
				scratch.Write("src/shared/Microsoft.NETCore.App/10.0.16/x.dll", "x");
				string archive = scratch.At("runtime.tar.gz");
				using (FileStream file = File.Create(archive))
				using (GZipStream gzip = new GZipStream(file, CompressionLevel.Fastest))
				{
					System.Formats.Tar.TarFile.CreateFromDirectory(scratch.At("src"), gzip, false);
				}
				byte[] data = File.ReadAllBytes(archive);
				Fetcher.Get(Pinned(server.Add("dotnet-runtime.tar.gz", data), data, "dotnet", "dotnet"), scratch.At("tools"), l => { }, (d, t) => { });
				Assert.True(File.GetUnixFileMode(scratch.At("tools/dotnet/dotnet")).HasFlag(UnixFileMode.UserExecute));
				Assert.True(File.Exists(scratch.At("tools/dotnet/shared/Microsoft.NETCore.App/10.0.16/x.dll")));
			}
		}

		[Fact]
		public void ListPicksThisSystemsEntryAndTheCarriedListIsUnpinnedOnlyWhereKnown()
		{
			using (Scratch scratch = new Scratch())
			{
				string path = scratch.Write("fetch.json", "{\"files\": [{\"about\": \"w\", \"system\": \"windows\", \"folder\": \"dotnet\", \"url\": \"https://x/w.zip\", \"size\": 1, \"sha256\": \"" + new string('a', 64) + "\", \"check\": \"dotnet.exe\"},"
					+ " {\"about\": \"l\", \"system\": \"linux\", \"folder\": \"dotnet\", \"url\": \"https://x/l.tar.gz\", \"size\": 2, \"sha256\": \"\", \"check\": \"dotnet\"}]}");
				FetchList list = FetchList.Load(path);
				Fetch dotnet = list.For("dotnet");
				Assert.Equal(Platform.IsWindows ? "w" : "l", dotnet.About);
				Assert.Equal(Platform.IsWindows, dotnet.Pinned);
				Assert.Null(list.For("python"));
				FetchList carried = FetchList.Load(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "fetch.json"));
				Assert.Equal(new[] { "windows python", "windows dotnet", "linux dotnet" }, carried.Files.Select(f => f.System + " " + f.Folder));
				Assert.All(carried.Files, f => Assert.StartsWith("https://", f.Url));
			}
		}
	}

	public class PayloadTests
	{
		private static byte[] Zip(params (string name, string text)[] entries)
		{
			using (MemoryStream memory = new MemoryStream())
			{
				using (ZipArchive zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
				{
					foreach ((string name, string text) in entries)
					{
						using (StreamWriter writer = new StreamWriter(zip.CreateEntry(name).Open()))
						{
							writer.Write(text);
						}
					}
				}
				return memory.ToArray();
			}
		}

		[Fact]
		public void UnpackedOnceThenAgainWhenItChanges()
		{
			Func<Stream> carried = Payload.Open;
			try
			{
				using (Scratch scratch = new Scratch())
				{
					byte[] first = Zip(("builder/lokr-game.py", "one"), ("version.txt", "game abc"));
					Payload.Open = () => new MemoryStream(first);
					string folder = scratch.At("installer/payload");
					Assert.True(Payload.Unpack(folder, Payload.Hash()));
					Assert.Equal("one", File.ReadAllText(Path.Combine(folder, "builder/lokr-game.py")));
					Assert.Equal("game abc", Payload.Text("version.txt"));
					Assert.False(Payload.Unpack(folder, Payload.Hash()));
					File.WriteAllText(Path.Combine(folder, "stale.txt"), "old");
					byte[] second = Zip(("builder/lokr-game.py", "two"));
					Payload.Open = () => new MemoryStream(second);
					Assert.True(Payload.Unpack(folder, Payload.Hash()));
					Assert.Equal("two", File.ReadAllText(Path.Combine(folder, "builder/lokr-game.py")));
					Assert.False(File.Exists(Path.Combine(folder, "stale.txt")));
					byte[] escaping = Zip(("../outside.txt", "no"));
					Payload.Open = () => new MemoryStream(escaping);
					Assert.Throws<InvalidOperationException>(() => Payload.Unpack(folder, Payload.Hash()));
					Assert.False(File.Exists(scratch.At("installer/outside.txt")));
				}
			}
			finally
			{
				Payload.Open = carried;
			}
		}
	}

	public class PatientTests
	{
		[Fact]
		public void AHeldFileIsTriedAgainUntilItIsLetGo()
		{
			int waitWas = Patient.FirstWait;
			Patient.FirstWait = 1;
			try
			{
				int calls = 0;
				Patient.Do(() =>
				{
					if (++calls < 3)
					{
						throw new UnauthorizedAccessException("held");
					}
				});
				Assert.Equal(3, calls);
				calls = 0;
				Patient.Do(() =>
				{
					if (++calls < 2)
					{
						throw new IOException("in use");
					}
				});
				Assert.Equal(2, calls);
				calls = 0;
				UnauthorizedAccessException last = Assert.Throws<UnauthorizedAccessException>(() => Patient.Do(() =>
				{
					calls++;
					throw new UnauthorizedAccessException("still held " + calls);
				}));
				Assert.Equal(Patient.Tries, calls);
				Assert.Equal("still held " + Patient.Tries, last.Message);
				calls = 0;
				Assert.Throws<DirectoryNotFoundException>(() => Patient.Do(() =>
				{
					calls++;
					throw new DirectoryNotFoundException("gone");
				}));
				Assert.Equal(1, calls);
			}
			finally
			{
				Patient.FirstWait = waitWas;
			}
		}

		[Fact]
		public void FoldersMoveAndDeleteAsBefore()
		{
			using (Scratch scratch = new Scratch())
			{
				string from = scratch.At("payload.new");
				Directory.CreateDirectory(from);
				File.WriteAllText(Path.Combine(from, "f.txt"), "x");
				string to = scratch.At("payload");
				Patient.DeleteFolder(to);
				Patient.MoveFolder(from, to);
				Assert.Equal("x", File.ReadAllText(Path.Combine(to, "f.txt")));
				Assert.False(Directory.Exists(from));
				Patient.DeleteFolder(to);
				Assert.False(Directory.Exists(to));
			}
		}
	}

	public class RecordTests
	{
		[Fact]
		public void RecordRoundTripsAndTheNoteNamesTheWorkspace()
		{
			using (Scratch scratch = new Scratch())
			{
				string previous = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
				Environment.SetEnvironmentVariable("XDG_DATA_HOME", scratch.At("share"));
				try
				{
					string workspace = scratch.At("LoKR Moddable");
					Directory.CreateDirectory(workspace);
					Assert.Null(Record.Read(workspace));
					Assert.False(Setup.Installed(workspace));
					new Record { Version = "game abc", Installed = "2026-12-27 09:00:00", Game = "/g", Steam = "/s", Play = "on dev", Tools = { "python", "dotnet", "dotnet" }, AppsEntry = true }.Write(workspace);
					Record read = Record.Read(workspace);
					Assert.Equal(("game abc", "/g", "/s", "on dev", true), (read.Version, read.Game, read.Steam, read.Play, read.AppsEntry));
					Assert.Equal(new[] { "python", "dotnet" }, read.Tools);
					Assert.True(Setup.Installed(workspace));
					if (!Platform.IsWindows)
					{
						Assert.Equal(Path.Combine(Platform.Home, "LoKR Moddable"), Setup.DefaultWorkspace());
						Record.Note(workspace);
						Assert.Equal(workspace, Setup.DefaultWorkspace());
						Record.Forget();
						Assert.False(Directory.Exists(scratch.At("share/lokr-modding")));
						Assert.True(Directory.Exists(scratch.At("share")));
					}
				}
				finally
				{
					Environment.SetEnvironmentVariable("XDG_DATA_HOME", previous);
				}
			}
		}
	}

	public class SteamTests
	{
		[Fact]
		public void GameFoundThroughLibraryFoldersWithItsSteamAndPrefix()
		{
			if (Platform.IsWindows)
			{
				return;
			}
			using (Scratch scratch = new Scratch())
			{
				string steam = scratch.At("steam"), library = scratch.At("lib");
				scratch.Write("steam/steamapps/libraryfolders.vdf", "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + steam + "\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" + library + "\"\n\t}\n}\n");
				Assert.Null(SteamGame.Find(steam));
				scratch.Write("lib/steamapps/appmanifest_1904860.acf", "\"AppState\"\n{\n\t\"appid\"\t\t\"1904860\"\n\t\"installdir\"\t\t\"LoKR Folder\"\n}\n");
				scratch.Write("lib/steamapps/common/LoKR Folder/legends.exe", "exe");
				Directory.CreateDirectory(scratch.At("lib/steamapps/common/LoKR Folder/legends_Data"));
				SteamGame game = SteamGame.Find(steam);
				Assert.Equal(scratch.At("lib/steamapps/common/LoKR Folder"), game.Folder);
				Assert.Equal(steam, game.Steam);
				Assert.Null(game.Prefix);
				scratch.Write("lib/steamapps/compatdata/1904860/pfx/user.reg", "WINE REGISTRY Version 2\n");
				Assert.Equal(scratch.At("lib/steamapps/compatdata/1904860/pfx"), SteamGame.Find(steam).Prefix);
				SteamGame given = SteamGame.At(scratch.At("lib/steamapps/common/LoKR Folder"), steam);
				Assert.Equal((game.Folder, steam, game.Library), (given.Folder, given.Steam, given.Library));
			}
		}

		[Fact]
		public void SteamProcessNamesFromTheEnvironment()
		{
			string previous = Environment.GetEnvironmentVariable("LOKR_STEAM_PROCESS_NAMES");
			try
			{
				Environment.SetEnvironmentVariable("LOKR_STEAM_PROCESS_NAMES", "lokr-no-such-steam, other");
				Assert.Equal(new[] { "lokr-no-such-steam", "other" }, SteamGame.ProcessNames());
				Assert.False(SteamGame.Running());
			}
			finally
			{
				Environment.SetEnvironmentVariable("LOKR_STEAM_PROCESS_NAMES", previous);
			}
		}

		[Fact]
		public void ProgramsRunningFromAFolderAreSeen()
		{
			if (Platform.IsWindows)
			{
				return;
			}
			using (Scratch scratch = new Scratch())
			{
				string game = scratch.At("LoKR Moddable/game");
				Directory.CreateDirectory(game);
				File.Copy("/bin/sleep", Path.Combine(game, "legends.exe"));
				File.SetUnixFileMode(Path.Combine(game, "legends.exe"), (UnixFileMode)Convert.ToInt32("755", 8));
				Assert.False(Platform.RunsFrom(game, "legends.exe"));
				using (Process sleeping = Process.Start(Path.Combine(game, "legends.exe"), "30"))
				{
					try
					{
						Thread.Sleep(200);
						Assert.True(Platform.RunsFrom(game, "legends.exe", "lokr-mod-studio.exe"));
						Assert.False(Platform.RunsFrom(scratch.At("elsewhere"), "legends.exe"));
					}
					finally
					{
						sleeping.Kill();
					}
				}
			}
		}

		[Fact]
		public void OwnFolderRemovedOnlyOnceTheInstallerHasExited()
		{
			string workspace = Path.Combine(Path.GetTempPath(), "O'Neil", "LoKR Moddable");
			string arguments = Platform.DeleteAfterExitArguments(Path.Combine(workspace, "installer"), 4242);
			Assert.Contains("Wait-Process -Id 4242 ", arguments);
			Assert.True(arguments.IndexOf("Wait-Process", StringComparison.Ordinal) < arguments.IndexOf("Remove-Item", StringComparison.Ordinal));
			Assert.Contains("Remove-Item -LiteralPath '" + Path.Combine(workspace, "installer").Replace("'", "''") + "' -Recurse -Force", arguments);
			Assert.Contains("Get-ChildItem -Force -LiteralPath '" + workspace.Replace("'", "''") + "'", arguments);
		}
	}

	public class BuilderTests
	{
		[Theory]
		[InlineData("plain", "plain")]
		[InlineData("with space", "\"with space\"")]
		[InlineData("C:\\a b\\", "\"C:\\a b\\\\\"")]
		[InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
		[InlineData("", "\"\"")]
		public void ArgumentsQuotedForTheCommandLine(string argument, string quoted)
		{
			Assert.Equal(quoted, Builder.QuoteArgument(argument));
		}

		[Fact]
		public void BuildArgumentsCarryTheToolsAndForALocalBuildTheSources()
		{
			using (Scratch scratch = new Scratch())
			{
				string payload = scratch.At("payload");
				Builder builder = new Builder("python3", payload, null, l => { });
				List<string> args = builder.BuildArguments("/w", "/g", "/s", true, false);
				Assert.Equal(new[] { Path.Combine(payload, "builder", "lokr-game.py"), "--out", "/w", "--game", "/g", "--tools", Path.Combine(payload, "tools"), "--roslyn-from", Path.Combine(payload, "tools", "csc"), "--steam", "/s", "--sources", Path.Combine(payload, "project"), "--dev", "--no-shortcuts" }, args);
				scratch.Write("payload/recipe/reconstruction.recipe.gz", "r");
				Assert.DoesNotContain("--sources", builder.BuildArguments("/w", "/g", "/s", false, true));
				Assert.DoesNotContain("--dev", builder.BuildArguments("/w", "/g", null, false, true));
				Assert.DoesNotContain("--steam", builder.BuildArguments("/w", "/g", null, false, true));
			}
		}

		[Fact]
		public void BuildStepsReadFromTheBuildersLinesWithTheRuntimeOnItsPath()
		{
			if (Platform.IsWindows)
			{
				return;
			}
			using (Scratch scratch = new Scratch())
			{
				string python = scratch.Write("python", "#!/bin/sh\necho \"args: $*\"\necho \"STEPS check copy launch\"\necho \"== check\"\necho \"root=$DOTNET_ROOT path=${PATH%%:*}\"\necho \"== copy\"\necho oops >&2\necho \"== launch\"\nexit 7\n");
				File.SetUnixFileMode(python, (UnixFileMode)Convert.ToInt32("755", 8));
				List<string> log = new List<string>();
				List<(string, int, int)> steps = new List<(string, int, int)>();
				Directory.CreateDirectory(scratch.At("payload"));
				Builder builder = new Builder(python, scratch.At("payload"), "/rt/dotnet", log.Add);
				Assert.Equal(7, builder.Build("/w s", "/g", null, true, true, (name, index, count) => steps.Add((name, index, count))));
				Assert.Equal(new[] { ("check", 0, 3), ("copy", 1, 3), ("launch", 2, 3) }, steps);
				Assert.Contains("root=/rt/dotnet path=/rt/dotnet", log);
				Assert.Contains("oops", log);
				Assert.Contains(log, l => l.StartsWith("args: ") && l.Contains("--out /w s --game /g"));
				Assert.All(Builder.StepTitles.Keys, k => Assert.False(string.IsNullOrEmpty(Builder.StepTitles[k])));
			}
		}

		[Fact]
		public void StepTitlesCoverEveryStepOfTheBuilder()
		{
			string root = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..");
			string script = new[] { Path.Combine(root, "tools", "lokr-game.py"), Path.Combine(root, "builder", "lokr-game.py") }.First(File.Exists);
			string line = File.ReadAllLines(script).First(l => l.StartsWith("STEPS = ["));
			string more = File.ReadAllLines(script).SkipWhile(l => !l.StartsWith("STEPS = [")).Skip(1).First();
			string[] steps = (line + more).Split('"').Where((part, i) => i % 2 == 1).ToArray();
			Assert.Equal(steps.OrderBy(s => s), Builder.StepTitles.Keys.OrderBy(s => s));
		}
	}

	public class SteamSavesTests
	{
		private static string Save(long timestamp, string name)
		{
			return "{\n    \"heroRosterData\": {\n        \"data\": [ { \"id\": \"" + name + "\", \"timestamp\": 99999999999 } ]\n    },\n    \"saveGuid\": \"" + Guid.NewGuid() + "\",\n    \"timestamp\": " + timestamp + "\n}";
		}

		private static Dictionary<string, string> Snapshot(string folder)
		{
			using (SHA256 sha = SHA256.Create())
			{
				return Directory.GetFiles(folder, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToDictionary(f => f, f => Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(f))) + " " + File.GetLastWriteTimeUtc(f).Ticks);
			}
		}

		[Fact]
		public void HeaderReadsOnlyTheTopLevelTimestamp()
		{
			Assert.True(SteamSaves.Header(Save(1790466645, "a"), out long timestamp, out bool deleted));
			Assert.Equal(1790466645, timestamp);
			Assert.False(deleted);
			Assert.True(SteamSaves.Header("{ \"deleted\": true, \"timestamp\": 1700000000 }", out timestamp, out deleted));
			Assert.True(deleted);
			Assert.False(SteamSaves.Header("{ \"settings\": { \"timestamp\": 5 } }", out _, out _));
			Assert.False(SteamSaves.Header("not json", out _, out _));
		}

		[Fact]
		public void FirstInstallBringsTheNewestSlotsOnceAndLeavesSteamUnchanged()
		{
			using (Scratch scratch = new Scratch())
			{
				string steamFolder = scratch.At("pfx/IronhideGameStudio/Legends");
				string copy = scratch.At("pfx/IronhideGameStudio/Legends Moddable");
				string steam = scratch.At("Steam");
				string older = Save(1000, "older"), newer = Save(3000, "newer"), two = Save(2000, "two"), three = Save(1500, "three");
				scratch.Write("pfx/IronhideGameStudio/Legends/slot_1_steam.json", older);
				scratch.Write("Steam/userdata/42/1904860/remote/slot_1", newer);
				scratch.Write("Steam/userdata/42/1904860/remote/slot_1_etag", "3000_x");
				scratch.Write("pfx/IronhideGameStudio/Legends/slot_2_steam.json", two);
				scratch.Write("Steam/userdata/42/1904860/remote/slot_2", "{ \"deleted\": true, \"timestamp\": 2500 }");
				scratch.Write("pfx/IronhideGameStudio/Legends/slot_3_cloud_steam.json", three);
				scratch.Write("pfx/IronhideGameStudio/Legends/slot_99_steam.json", two);
				scratch.Write("pfx/IronhideGameStudio/Legends/settings_steam.json", "{}");
				Dictionary<string, string> before = Snapshot(scratch.Root);
				List<string> clouds = SteamSaves.CloudFolders(steam);
				Assert.Equal(new[] { Path.Combine(steam, "userdata", "42", "1904860", "remote") }, clouds);

				Assert.Equal(new[] { 1, 3 }, SteamSaves.BringOnce(steamFolder, clouds, copy));
				Assert.Equal(newer, File.ReadAllText(SteamSaves.SlotFile(copy, 1)));
				Assert.False(File.Exists(SteamSaves.SlotFile(copy, 2)));
				Assert.Equal(three, File.ReadAllText(SteamSaves.SlotFile(copy, 3)));
				Assert.False(File.Exists(Path.Combine(copy, "slot_99_steam.json")));
				Assert.False(File.Exists(Path.Combine(copy, "settings_steam.json")));
				Dictionary<string, string> after = Snapshot(scratch.Root);
				Assert.Equal(before, after.Where(f => before.ContainsKey(f.Key)).ToDictionary(f => f.Key, f => f.Value));
				Assert.All(after.Keys.Except(before.Keys), f => Assert.StartsWith(copy, f));

				File.WriteAllText(SteamSaves.SlotFile(copy, 1), "played in the modded game");
				scratch.Write("Steam/userdata/42/1904860/remote/slot_1", Save(9000, "later"));
				Assert.Empty(SteamSaves.BringOnce(steamFolder, clouds, copy));
				Assert.Equal("played in the modded game", File.ReadAllText(SteamSaves.SlotFile(copy, 1)));
			}
		}

		[Fact]
		public void NothingFoundBringsNothing()
		{
			using (Scratch scratch = new Scratch())
			{
				string copy = scratch.At("Legends Moddable");
				Assert.Empty(SteamSaves.BringOnce(scratch.At("Legends"), SteamSaves.CloudFolders(scratch.At("Steam")), copy));
				Assert.False(Directory.Exists(copy));
			}
		}
	}
}
