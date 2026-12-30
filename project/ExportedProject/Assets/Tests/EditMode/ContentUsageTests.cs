using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class ContentUsageTests
{
	private static string FixtureRoot => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestFixtures", "ModsUsage");

	private static ContentUsage.Report report;

	[OneTimeSetUp]
	public void BuildWithTheFixtureMod()
	{
		GameDiagnostics.UseMods(FixtureRoot);
		report = ContentUsage.Build();
	}

	[OneTimeTearDown]
	public void BackToCore()
	{
		GameDiagnostics.UseCoreContent();
	}

	private static bool Reached(string kind, string id)
	{
		ContentUsage.Node node = report.Find(kind, id);
		Assert.IsNotNull(node, kind + " " + id + " exists");
		return report.reachedVia.ContainsKey(node);
	}

	/// <summary>A mod's quest nothing offers is listed as unreached, and so is the unit only it names (through the unit's UniqueId), with the quest as what still refers to it; a unit named only in a comment has no referrer.</summary>
	[Test]
	public void DanglingModContentIsListed()
	{
		Assert.IsFalse(Reached("quest", "FixtureDanglingQuest"));
		Assert.IsFalse(Reached("unit", "FixtureDanglingUnit"));
		CollectionAssert.Contains(report.referencedBy[report.Find("unit", "FixtureDanglingUnit")].Select(n => n.id).ToList(), "FixtureDanglingQuest");
		Assert.IsFalse(Reached("unit", "FixtureCommentedUnit"));
		Assert.IsFalse(report.referencedBy.TryGetValue(report.Find("unit", "FixtureCommentedUnit"), out var referrers) && referrers.Count > 0, "comments don't count");
		StringAssert.Contains("UNREACHED quest FixtureDanglingQuest (mod fixture-dangling: balance/quests/fixture/FixtureDangling.json)", report.ToText());
	}

	/// <summary>What players reach is reached: the tutorial and forest quests, Gerald, a quest's encounter and its template, and the content the game names by building ids (the silveroak boss's "SBFAspectMagicLvl" + level, "adventure-recruit-" + adventure), and Bombardier's mine unit behind the shipped mine.txt's stray quote.</summary>
	[Test]
	public void PlayableContentIsReached()
	{
		Assert.IsTrue(Reached("quest", "IntroTutorial"));
		Assert.IsTrue(Reached("quest", "ZogCamp1"));
		Assert.IsTrue(Reached("unit", "RLHumanGeraldLightSeekerLvl1"));
		Assert.IsTrue(Reached("encounter", "combat_swampInvaders"));
		Assert.IsTrue(Reached("template", "combat_swampInvaders"));
		Assert.IsTrue(Reached("unit", "SBFAspectMagicLvl2"));
		Assert.IsTrue(Reached("loottable", "adventure-recruit-metagame-2"));
		Assert.IsTrue(Reached("unit", "BombardierMine"));
		StringAssert.Contains("PREFIX adventure-recruit-", report.ToText());
	}

	/// <summary>Comments go, strings stay (a "//" inside a string is text), and a string without its closing quote ends at its line.</summary>
	[Test]
	public void CommentsAndStrayQuotes()
	{
		Assert.AreEqual("a \n\"x//y\"  d \"open\n\"b\"", ContentUsage.StripComments("a // gone\n\"x//y\" /* gone */ d \"open\n\"b\""));
	}
}
