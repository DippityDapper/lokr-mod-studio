using System;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Path = System.IO.Path;

/// <summary>The game's own log (GameLog), started at a folder of the test's own: its header, what Unity logs, the marks the game notes, the mods as configured, and how many logs it keeps.</summary>
public class GameLogTests
{
	private string folder;

	/// <summary>Mods with versions to configure (the string table fixtures).</summary>
	private static string FixtureRoot => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestFixtures", "ModsStrings");

	[SetUp]
	public void Folder()
	{
		folder = Path.Combine(Application.temporaryCachePath, "GameLogTests", Guid.NewGuid().ToString("N"));
	}

	[TearDown]
	public void Clean()
	{
		GameLog.Stop();
		GameLog.DisableDebug();
		GameDiagnostics.UseCoreContent();
		if (Directory.Exists(folder))
		{
			Directory.Delete(folder, true);
		}
	}

	/// <summary>A session's log opens with the game, content API and Unity versions and the platform, then holds what Unity logs (an error with its stack), the marks the game notes, and the mods with their versions when they are configured; stopped, it says so and takes nothing more.</summary>
	[Test]
	public void ASessionsLogHoldsWhatABugReportNeeds()
	{
		LogAssert.ignoreFailingMessages = true;
		string path = GameLog.Start(folder);
		Assert.IsNotNull(path);
		Assert.AreEqual(path, GameLog.Path);
		Assert.IsTrue(GameLog.Running);
		StringAssert.StartsWith(Path.Combine(folder, "game-"), path);
		Debug.Log("GameLogTests: hello");
		Debug.LogError("GameLogTests: broken");
		GameLog.Note("fight", "started: test");
		GameDiagnostics.UseMods(FixtureRoot);
		ModPack mod = ContentFileSystem.Report.mods.First(m => m.Loaded);
		GameLog.Stop();
		Assert.IsFalse(GameLog.Running);
		Assert.IsNull(GameLog.Path);
		Debug.Log("GameLogTests: after");
		string text = File.ReadAllText(path);
		StringAssert.StartsWith("LoKR game log, ", text);
		StringAssert.Contains("content API " + ContentApiVersion.Current + ", Unity " + Application.unityVersion, text);
		StringAssert.Contains("platform: " + Application.platform, text);
		StringAssert.Contains(" info [game] GameLogTests: hello", text);
		StringAssert.Contains(" ERROR [game] GameLogTests: broken\n    ", text);
		StringAssert.Contains("GameLogTests", text.Substring(text.IndexOf(" ERROR [game] GameLogTests: broken", StringComparison.Ordinal) + 37), "the error's stack follows it");
		StringAssert.Contains(" == fight: started: test", text);
		StringAssert.Contains(" == mods: ", text);
		StringAssert.Contains(mod.Id + " " + mod.manifest.version, text);
		StringAssert.Contains(" == log: ended", text);
		StringAssert.DoesNotContain("GameLogTests: after", text);
		GameLog.Note("fight", "not written");
		StringAssert.DoesNotContain("not written", File.ReadAllText(path), "a mark while stopped is dropped");
	}

	/// <summary>Lines are written under their category at their level: the game's API names one, the game's existing messages get theirs from how they start (Content: is content), anything else is game (a bracketed start that isn't a category name included); debug lines show only for the categories turned on.</summary>
	[Test]
	public void LinesHaveACategoryAndALevel()
	{
		LogAssert.ignoreFailingMessages = true;
		string path = GameLog.Start(folder);
		GameLog.Info("fight", "a fight line");
		GameLog.Warning("ai", "an ai warning");
		GameLog.Debug("fight", "hidden detail");
		GameLog.EnableDebug("fight");
		Assert.IsTrue(GameLog.DebugOn("fight"));
		Assert.IsFalse(GameLog.DebugOn("ai"));
		GameLog.Debug("fight", "shown detail");
		GameLog.Debug("ai", "ai detail stays out");
		Debug.Log("Content: from the content layer");
		Debug.Log("[Error] Bracketed, not a category");
		GameLog.Stop();
		string text = File.ReadAllText(path);
		StringAssert.Contains(" info [fight] a fight line", text);
		StringAssert.Contains(" warning [ai] an ai warning", text);
		StringAssert.Contains(" debug [fight] shown detail", text);
		StringAssert.DoesNotContain("hidden detail", text);
		StringAssert.DoesNotContain("ai detail stays out", text);
		StringAssert.Contains(" info [content] Content: from the content layer", text);
		StringAssert.Contains(" info [game] [Error] Bracketed, not a category", text);
	}

	/// <summary>A mod's C# writes through ModLog under its own name ([mod:fixture-log], TestFixtures/ModsLog), and its debug lines show once the mods' debug lines are on.</summary>
	[Test]
	public void AModsLinesNameTheMod()
	{
		LogAssert.ignoreFailingMessages = true;
		string path = GameLog.Start(folder);
		GameLog.EnableDebug(GameLog.ModsCategory);
		GameDiagnostics.UseMods(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestFixtures", "ModsLog"));
		ModScripts.EnsureLoaded();
		GameLog.Stop();
		string text = File.ReadAllText(path);
		StringAssert.Contains(" info [mod:fixture-log] hello from the fixture", text);
		StringAssert.Contains(" debug [mod:fixture-log] detail from the fixture", text);
		Assert.IsTrue(GameLog.DebugOn("mod:fixture-log"), "mods turns on every mod's debug lines");
	}

	/// <summary>A fight played to its end notes its start (the encounter, the party, how many it faces) and its end (the encounter and who won).</summary>
	[Test]
	public void AFightNotesItsStartAndEnd()
	{
		LogAssert.ignoreFailingMessages = true;
		string path = GameLog.Start(folder);
		EncounterTest.Result fought = EncounterTest.Of("combat_swampInvaders").Run();
		GameLog.Stop();
		Assert.IsTrue(string.IsNullOrEmpty(fought.Stall), fought.Stall);
		string text = File.ReadAllText(path);
		StringAssert.Contains(" == fight: started: combat_swampInvaders, party ", text);
		StringAssert.Contains(" == fight: ended: combat_swampInvaders, ", text);
	}

	/// <summary>Only the last Kept logs stay: starting a session removes the oldest past that, and a second start in the same second gets its own file.</summary>
	[Test]
	public void OnlyTheLastLogsAreKept()
	{
		Directory.CreateDirectory(folder);
		for (int i = 0; i < GameLog.Kept + 3; i++)
		{
			File.WriteAllText(Path.Combine(folder, "game-20260101-0000" + i.ToString("00") + ".log"), "old");
		}
		string first = GameLog.Start(folder);
		string second = GameLog.Start(folder);
		GameLog.Stop();
		Assert.AreNotEqual(first, second);
		string[] logs = Directory.GetFiles(folder, "game-*.log");
		Assert.AreEqual(GameLog.Kept, logs.Length, string.Join("\n", logs));
		CollectionAssert.Contains(logs, first);
		CollectionAssert.Contains(logs, second);
		Assert.IsTrue(File.Exists(Path.Combine(folder, "game-20260101-0000" + (GameLog.Kept + 2).ToString("00") + ".log")), "the newest old log stays");
		Assert.IsFalse(File.Exists(Path.Combine(folder, "game-20260101-000000.log")), "the oldest goes");
	}

	/// <summary>A folder the log can't write to leaves the game without a log, with a warning, instead of failing.</summary>
	[Test]
	public void AnUnwritableFolderMeansNoLog()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(folder));
		File.WriteAllText(folder, "a file where the folder should be");
		LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("^GameLog: no log file in "));
		Assert.IsNull(GameLog.Start(folder));
		Assert.IsFalse(GameLog.Running);
		File.Delete(folder);
	}
}
