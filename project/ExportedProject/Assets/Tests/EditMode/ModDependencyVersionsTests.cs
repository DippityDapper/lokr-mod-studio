using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using NUnit.Framework;
using UnityEngine;
using Path = System.IO.Path;

/// <summary>Mod dependencies with versions: a dependency in mod.json is an id or {"id", "version": a range}; versions compare number by number (ModVersions), and a mod whose dependency is outside its range is skipped with the reason, as one whose dependency is missing, and so are the mods depending on it (TestFixtures/ModsVersions).</summary>
public class ModDependencyVersionsTests
{
	private static string FixtureRoot => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestFixtures", "ModsVersions");

	[TearDown]
	public void BackToCore()
	{
		GameDiagnostics.UseCoreContent();
	}

	/// <summary>Whether a version fits a range, and why not: any version for "*" or nothing, every comparison holding, missing numbers counting as 0, what follows "-" left out.</summary>
	[TestCase("", "1.0", null)]
	[TestCase("*", "0.0.1", null)]
	[TestCase(">=1.2", "1.4.0", null)]
	[TestCase(">=1.2 <2", "1.10", null)]
	[TestCase(">=1.2, <2", "2.0", "is 2.0")]
	[TestCase(">=2", "1.4.0", "is 1.4.0")]
	[TestCase("<1.4", "1.4.0", "is 1.4.0")]
	[TestCase("1.4", "1.4.0", null)]
	[TestCase("=1.4.1", "1.4.0", "is 1.4.0")]
	[TestCase(">1.0", "1.0-beta", "is 1.0-beta")]
	[TestCase(">=1.0", "1.2-beta", null)]
	[TestCase(">=1.0", "", "names no version")]
	[TestCase(">=1.0", "one", "has a version that isn't one: \"one\"")]
	public void AVersionFitsARangeOrSaysWhyNot(string range, string version, string misfit)
	{
		Assert.IsTrue(ModVersions.IsRange(range));
		Assert.AreEqual(misfit, ModVersions.Misfit(range, version));
	}

	/// <summary>Ranges that can't be read are refused.</summary>
	[TestCase(">=one")]
	[TestCase(">=1..2")]
	[TestCase("1.x")]
	public void ARangeThatIsntOneIsRefused(string range)
	{
		Assert.IsFalse(ModVersions.IsRange(range));
	}

	/// <summary>Dependencies with versions decide what loads: within the range (or a bare id, or an exact version) loads; too new or too old a dependency, or a range that isn't one, skips the mod with the reason; a mod needing a skipped one is skipped too.</summary>
	[Test]
	public void DependencyVersionsDecideWhatLoads()
	{
		GameDiagnostics.UseMods(FixtureRoot);
		ContentReport report = ContentFileSystem.Report;
		CollectionAssert.AreEquivalent(new[] { "base-mod", "fits", "plain", "exact" }, report.mods.Where(m => m.Loaded).Select(m => m.Id), report.ToText());
		Assert.AreEqual("base-mod", report.mods.First().Id, "the dependency loads first");
		Assert.AreEqual("needs base-mod >=2, which is 1.4.0", Reason(report, "needs-newer"));
		Assert.AreEqual("needs base-mod <1.4, which is 1.4.0", Reason(report, "needs-older"));
		Assert.AreEqual("its dependency base-mod names a version range that isn't one: \">=one\"", Reason(report, "bad-range"));
		Assert.AreEqual("needs needs-newer, which is missing or not loaded", Reason(report, "cascade"));
		CollectionAssert.AreEqual(new[] { "base-mod" }, report.mods.First(m => m.Id == "fits").manifest.dependencies);
		Assert.AreEqual(">=1.2 <2", report.mods.First(m => m.Id == "fits").manifest.dependencyVersions["base-mod"]);
	}

	private static string Reason(ContentReport report, string id)
	{
		return report.mods.First(m => m.Id == id).skipReason;
	}
}
