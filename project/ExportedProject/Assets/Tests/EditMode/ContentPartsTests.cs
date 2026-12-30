using System.Linq;
using NUnit.Framework;

/// <summary>ContentParts (workstream V1): what makes up a unit, an ability and an encounter, checked against parts found by hand, and the sharing report kept as a golden.</summary>
public class ContentPartsTests
{
	private static ContentParts.Index index;

	[OneTimeSetUp]
	public void Build()
	{
		GameDiagnostics.UseCoreContent();
		index = ContentParts.Build();
	}

	private static string[] Names(ContentParts.Result result, string group)
	{
		return result.Group(group).Select(p => p.name).ToArray();
	}

	/// <summary>The Orc Shaman, traced by hand on 2026-10-27: five abilities in four folders, its name, and its prefab, map figure, rig, timeline, portrait, sounds, effects and projectile.</summary>
	[Test]
	public void AUnitsPartsAreAllFound()
	{
		ContentParts.Result shaman = ContentParts.Of(index, "unit", "OrcShaman");
		StringAssert.EndsWith("packages/shared/orcs/units/EnemiesDefinitions_Orcs.json", shaman.source);
		CollectionAssert.IsSubsetOf(new[] { "shaman_magic_bolt", "orc_healing", "get_in_range_ai", "walk_to_closest_ranged_ai", "attach_effect_on_death_trait" }, Names(shaman, "ability"));
		CollectionAssert.Contains(Names(shaman, "text"), "UNIT_ORC_SHAMAN_NAME_0001");
		CollectionAssert.Contains(Names(shaman, "text"), "SKILL_shaman_magic_bolt_NAME");
		CollectionAssert.IsSubsetOf(new[] { "OrcShaman.prefab", "OrcShaman_0.prefab", "OrcShaman.json", "ExoSkeletonOrcShamanDataAsset", "Portrait_Initiative_OrcShaman.png", "DynamicSoundGroupOrcShamanSounds.prefab", "krl_va_combatOrcShaman_death.wav", "OrcShamanMagicBoltCastFXMega.prefab", "OrcShamanMagicBoltProjectile.prefab" }, Names(shaman, "asset"));
		CollectionAssert.Contains(shaman.usedBy, "encounter combat_krumColiseum");
		StringAssert.Contains("asset (", shaman.ToText());
	}

	/// <summary>An ability naming a shared modifier library lists the library but doesn't take on its parts: fireball has its own effects, not every status effect the library defines.</summary>
	[Test]
	public void SharedLibrariesAreListedNotFollowed()
	{
		ContentParts.Result fireball = ContentParts.Of(index, "ability", "fireball");
		CollectionAssert.IsSubsetOf(new[] { "FireballCastFXMega.prefab", "FireballProjectile.prefab" }, Names(fireball, "asset"));
		CollectionAssert.DoesNotContain(Names(fireball, "asset"), "IceLanceStatusFXMega.prefab");
		CollectionAssert.Contains(Names(fireball, "ability"), "generic_modifiers");
		CollectionAssert.Contains(fireball.usedBy, "unit MinionArcaneMage");
	}

	/// <summary>An encounter's units, battlefield, dialogue lines and the quest that starts it.</summary>
	[Test]
	public void AnEncountersPartsAreAllFound()
	{
		ContentParts.Result coliseum = ContentParts.Of(index, "encounter", "combat_krumColiseum");
		CollectionAssert.IsSubsetOf(new[] { "unit OrcShaman", "unit OrcChampion", "template combat_krumColiseum" }, Names(coliseum, "uses"));
		CollectionAssert.Contains(Names(coliseum, "text"), "combat_krumcoliseum.1");
		CollectionAssert.Contains(Names(coliseum, "asset"), "combat_krumColiseum.prefab");
		CollectionAssert.AreEqual(new[] { "quest KrumThrone" }, coliseum.usedBy);
	}

	/// <summary>Placement decides a unit's regions: the trolls are the mountain's alone, the orc family is placed across regions (a library, not a region's).</summary>
	[Test]
	public void RegionsComeFromPlacement()
	{
		CollectionAssert.AreEquivalent(new[] { "mountain" }, ContentParts.RegionsUsing(index, index.Find("unit", "TrollWarrior")).ToArray());
		Assert.Greater(index.usage.nodes.Where(n => n.kind == "unit" && n.source.EndsWith("EnemiesDefinitions_Orcs.json")).SelectMany(n => ContentParts.RegionsUsing(index, n)).Distinct().Count(), 2, "the orc family is placed in several regions");
		CollectionAssert.AreEquivalent(new[] { "forest" }, ContentParts.RegionsUsing(index, index.Find("encounter", "combat_initiate")).ToArray());
	}

	/// <summary>The sharing report V2 decides from; kept as a golden so a content change shows in it.</summary>
	[Test]
	public void TheSharingReportIsKept()
	{
		Goldens.Check("content", "sharing", ContentParts.Sharing(index));
	}
}
