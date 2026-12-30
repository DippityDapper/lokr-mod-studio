using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class ContentApiVersionTests
{
	/// <summary>Mods naming the current version, its major only, a newer minor, the next and an old major, a garbled version, none, and one whose C# uses an [Obsolete] member (ExportedProject/TestFixtures/ModsApiVersion).</summary>
	private static string FixtureRoot => System.IO.Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestFixtures", "ModsApiVersion");

	[TearDown]
	public void BackToCore()
	{
		GameDiagnostics.UseCoreContent();
	}

	/// <summary>The same major with a minor up to the game's loads; a newer minor, another major or a garbled version doesn't, with the reason; no version loads.</summary>
	[Test]
	public void CompatibilityFollowsMajorAndMinor()
	{
		string current = ContentApiVersion.Major + "." + ContentApiVersion.Minor;
		Assert.AreEqual(current, ContentApiVersion.Current);
		Assert.IsNull(ContentApiVersion.Incompatibility(current));
		Assert.IsNull(ContentApiVersion.Incompatibility(ContentApiVersion.Major.ToString()));
		Assert.IsNull(ContentApiVersion.Incompatibility(null));
		Assert.IsNull(ContentApiVersion.Incompatibility(""));
		StringAssert.Contains("a newer game is needed", ContentApiVersion.Incompatibility(ContentApiVersion.Major + "." + (ContentApiVersion.Minor + 1)));
		StringAssert.Contains("a newer game is needed", ContentApiVersion.Incompatibility((ContentApiVersion.Major + 1) + ".0"));
		StringAssert.Contains("no longer supports", ContentApiVersion.Incompatibility((ContentApiVersion.Major - 1) + ".9"));
		StringAssert.Contains("is not a version like", ContentApiVersion.Incompatibility("1.0.0"));
		StringAssert.Contains("is not a version like", ContentApiVersion.Incompatibility("v1"));
	}

	/// <summary>Mods load or are skipped by their "gameApi", the skip reason saying why; a mod without one loads with a warning.</summary>
	[Test]
	public void ModsAreSkippedByVersion()
	{
		GameDiagnostics.UseMods(FixtureRoot);
		ModPack Mod(string id) => ContentFileSystem.Mods.Single(m => m.Id == id);
		Assert.IsTrue(Mod("api-current").Loaded);
		Assert.IsTrue(Mod("api-major-only").Loaded);
		Assert.IsTrue(Mod("api-none").Loaded);
		Assert.AreEqual("made for content API 3.999; this game has " + ContentApiVersion.Current + " (a newer game is needed)", Mod("api-newer-minor").skipReason);
		StringAssert.Contains("made for content API 999.0", Mod("api-next-major").skipReason);
		StringAssert.Contains("which this game no longer supports", Mod("api-old-major").skipReason);
		StringAssert.Contains("\"gameApi\" \"one\" is not a version", Mod("api-garbled").skipReason);
		CollectionAssert.Contains(ContentFileSystem.Report.warnings, "api-none: mod.json has no \"gameApi\"; add \"gameApi\": \"" + ContentApiVersion.Current + "\" (the content API version it was made for), so a future game can tell whether it still fits");
		Assert.IsFalse(ContentFileSystem.Report.warnings.Any(w => w.StartsWith("api-current:")));
	}

	/// <summary>Mod C# using a member marked [Obsolete] still loads, and the content report warns with the mod, file and member, also when the compiled mod is reused.</summary>
	[Test]
	public void DeprecatedMembersInModCSharpAreReported()
	{
		for (int configuration = 0; configuration < 2; configuration++)
		{
			GameDiagnostics.UseMods(FixtureRoot);
			ModScripts.EnsureLoaded();
			Assert.IsEmpty(ContentFileSystem.Report.errors);
			Assert.IsTrue(ModScripts.Active.Any(a => a.GetType("FixtureMods.UsesDeprecated") != null));
			string warning = ContentFileSystem.Report.warnings.SingleOrDefault(w => w.StartsWith("mod api-deprecated:"));
			Assert.IsNotNull(warning, string.Join("\n", ContentFileSystem.Report.warnings));
			StringAssert.Contains("UsesDeprecated.cs", warning);
			StringAssert.Contains("SpawnUnitData.hasInitiative", warning);
		}
	}

	/// <summary>Content calling a deprecated member gets one warning per configuration, naming what called it and the member; a current member gets none.</summary>
	[Test]
	public void DeprecatedCallsAreNotedOnce()
	{
		GameDiagnostics.UseMods(FixtureRoot);
		int before = ContentFileSystem.Report.warnings.Count;
		LogAssert.Expect(LogType.Warning, "Content: quest JSON calls SpawnUnitData.hasInitiative, deprecated");
		ContentApiVersion.NoteDeprecated(typeof(SpawnUnitData).GetField("hasInitiative"), "quest JSON");
		ContentApiVersion.NoteDeprecated(typeof(SpawnUnitData).GetField("hasInitiative"), "quest JSON");
		ContentApiVersion.NoteDeprecated(typeof(SpawnUnitData).GetField("unitId"), "quest JSON");
		CollectionAssert.AreEqual(new[] { "quest JSON calls SpawnUnitData.hasInitiative, deprecated" }, ContentFileSystem.Report.warnings.Skip(before));
	}

	/// <summary>The generated API reference states the version mods name.</summary>
	[Test]
	public void ReferenceStatesTheVersion()
	{
		StringAssert.Contains("**Content API version " + ContentApiVersion.Current + "**", ContentApiReference.Generate());
	}
}
