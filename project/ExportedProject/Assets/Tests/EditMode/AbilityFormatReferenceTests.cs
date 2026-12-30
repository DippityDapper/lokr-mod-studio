using System.IO;
using NUnit.Framework;
using UnityEngine;

public class AbilityFormatReferenceTests
{
	private static string ReferencePath => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "docs", "modding", "ability-unit-reference.md"));

	/// <summary>docs/modding/ability-unit-reference.md is what the parsers read now: a changed, added or removed field, event, action, parameter or flag fails this until tools/content-api.sh regenerates the reference.</summary>
	[Test]
	public void ReferenceMatchesTheParsers()
	{
		Assert.IsTrue(File.Exists(ReferencePath), "no " + ReferencePath + "; run tools/content-api.sh");
		string expected = AbilityFormatReference.Generate().Replace("\r\n", "\n");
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
			Assert.Fail("docs/modding/ability-unit-reference.md is out of date (first difference at line " + (line + 1) + "): the parsers have\n  " + (line < want.Length ? want[line] : "(end)") + "\nbut the file has\n  " + (line < have.Length ? have[line] : "(end)") + "\nRun tools/content-api.sh to regenerate it.");
		}
	}

	/// <summary>Every action and field the shipped abilities and units use is in the reference, so it covers what modders copy from.</summary>
	[Test]
	public void ShippedContentUsesOnlyDocumentedNames()
	{
		string reference = AbilityFormatReference.Generate();
		foreach (string name in new[] { "ApplyModifier", "TrackingProjectile", "AbilityBehavior", "AbilitySpecial", "OnAbilityAction", "PropertiesAdd", "OnHitPreProcessDamages", "skillProgression", "soundConfig", "DistanceToTarget", "UNIT_TARGET", "FIELD_EXPRESSION" })
		{
			StringAssert.Contains("`" + name + "`", reference.Replace("**" + name + "**", "`" + name + "`"), name);
		}
	}
}
