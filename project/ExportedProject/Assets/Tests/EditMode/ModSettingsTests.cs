using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using NUnit.Framework;
using UnityEngine;

public class ModSettingsTests
{
	private static string FixtureRoot => System.IO.Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestFixtures", "Mods");

	private string settings;

	[SetUp]
	public void UseTemporarySettings()
	{
		settings = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lokr-mod-settings-" + System.Guid.NewGuid().ToString("N") + ".json");
		ModSettings.Path = settings;
	}

	[TearDown]
	public void BackToIsolatedSettings()
	{
		File.Delete(settings);
		ModSettings.Path = System.IO.Path.Combine(Application.temporaryCachePath, "test-mod-settings.json");
		GameDiagnostics.UseCoreContent();
	}

	private static ModPack Mod(string id)
	{
		return ContentFileSystem.Mods.Single(m => m.Id == id);
	}

	/// <summary>A mod switched off in the Mods menu is skipped with that reason; switched back on, it loads; a mod disabled in mod.json loads when switched on in the menu; the choices survive a reload of the file.</summary>
	[Test]
	public void MenuChoicesOverrideModJson()
	{
		GameDiagnostics.UseMods(FixtureRoot);
		Assert.IsTrue(Mod("fixture-units").Loaded);
		Assert.AreEqual("disabled in mod.json", Mod("fixture-disabled").skipReason);
		ModSettings.SetEnabled("fixture-units", false);
		ModSettings.SetEnabled("fixture-disabled", true);
		ModSettings.Path = settings;
		ContentFileSystem.Configure(FixtureRoot);
		Assert.AreEqual("switched off in the game's Mods menu", Mod("fixture-units").skipReason);
		Assert.IsTrue(Mod("fixture-disabled").Loaded, "switched on in the menu despite mod.json");
		StringAssert.Contains("\"fixture-units\":false", File.ReadAllText(settings).Replace(" ", ""));
		ModSettings.SetEnabled("fixture-units", true);
		ContentFileSystem.Configure(FixtureRoot);
		Assert.IsTrue(Mod("fixture-units").Loaded);
	}

	/// <summary>Without a settings file, mod.json decides; a broken file is ignored with a warning.</summary>
	[Test]
	public void MissingOrBrokenSettingsLeaveModJsonInCharge()
	{
		Assert.IsNull(ModSettings.Enabled("fixture-units"));
		File.WriteAllText(settings, "not json");
		ModSettings.Path = settings;
		UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
		Assert.IsNull(ModSettings.Enabled("fixture-units"));
	}
}
