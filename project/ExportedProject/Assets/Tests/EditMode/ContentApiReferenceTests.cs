using System.IO;
using NUnit.Framework;
using UnityEngine;

public class ContentApiReferenceTests
{
	private static string ReferencePath => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "docs", "modding", "content-api.md"));

	/// <summary>Generated with mods (tools/content-api.sh --mods), the references list what the mods registered: the content API reference a section of the fixture mod's registrations, the ability and unit reference its expression function and AI consideration among the game's.</summary>
	[Test]
	public void WithModsTheReferencesListTheirRegistrations()
	{
		UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
		try
		{
			GameDiagnostics.UseMods(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestFixtures", "ModsExtend"));
			Ironhide.Legends.Model.Content.ModScripts.EnsureLoaded();
			string registered = ContentApiReference.ModRegistrations();
			StringAssert.StartsWith("\n## Registered by the mods\n\n", registered);
			StringAssert.Contains("- fixture-extend: expression function fixtureTwice (FixtureTwiceExpression)\n", registered);
			StringAssert.Contains("- fixture-extend: loot entry type fixtureDouble (FixtureExtensions.Double)\n", registered);
			string abilities = AbilityFormatReference.Generate();
			StringAssert.Contains("fixtureTwice", abilities);
			StringAssert.Contains("FixtureAlways", abilities);
		}
		finally
		{
			GameDiagnostics.UseCoreContent();
		}
		Assert.AreEqual("", ContentApiReference.ModRegistrations(), "the base game's content registers nothing");
	}

	/// <summary>docs/modding/content-api.md is what the content API is now: a changed, added or removed public member (or summary) of a documented class fails this until tools/content-api.sh regenerates the reference.</summary>
	[Test]
	public void ReferenceMatchesTheApi()
	{
		Assert.IsTrue(File.Exists(ReferencePath), "no " + ReferencePath + "; run tools/content-api.sh");
		string expected = ContentApiReference.Generate().Replace("\r\n", "\n");
		string actual = File.ReadAllText(ReferencePath).Replace("\r\n", "\n");
		if (expected != actual)
		{
			string[] want = expected.Split('\n');
			string[] have = actual.Split('\n');
			int line = 0;
			while (line < want.Length && line < have.Length && want[line] == have[line])
			{
				line++;
			}
			Assert.Fail("docs/modding/content-api.md is out of date (first difference at line " + (line + 1) + "): the API has\n  " + (line < want.Length ? want[line] : "(end)") + "\nbut the file has\n  " + (line < have.Length ? have[line] : "(end)") + "\nRun tools/content-api.sh to regenerate it.");
		}
	}

	/// <summary>Type names read as C#: built-ins, generics, nullables, arrays and nested types.</summary>
	[Test]
	public void TypeNamesReadAsCSharp()
	{
		Assert.AreEqual("Dictionary<string, object>", ContentApiReference.TypeName(typeof(System.Collections.Generic.Dictionary<string, object>)));
		Assert.AreEqual("Func<int>", ContentApiReference.TypeName(typeof(System.Func<int>)));
		Assert.AreEqual("float?", ContentApiReference.TypeName(typeof(float?)));
		Assert.AreEqual("string[]", ContentApiReference.TypeName(typeof(string[])));
		Assert.AreEqual("DialogHelperLoader.Helper", ContentApiReference.TypeName(typeof(Ironhide.Legends.Model.Metagame.Dialogs.DialogHelperLoader.Helper)));
	}
}
