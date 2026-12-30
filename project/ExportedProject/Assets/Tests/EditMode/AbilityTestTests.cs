using NUnit.Framework;
using UnityEngine.TestTools;

public class AbilityTestTests
{
	[SetUp]
	public void Fresh()
	{
		LogAssert.ignoreFailingMessages = true;
		GameDiagnostics.UseCoreContent();
	}

	/// <summary>An ability used by a caster on a target reports what it did: it was used, the damage (health lost and armour broken), health before and after, no errors.</summary>
	[Test]
	public void AnAbilityShowsWhatItDoes()
	{
		LogAssert.ignoreFailingMessages = true;
		AbilityTest.Result strike = AbilityTest.Of("heavy_strike").By("OrcChampion").On("OrcWarrior").Run();
		AbilityTest.Result swing = AbilityTest.Of("gerald_swing").By("RLHumanGeraldLightSeekerLvl1").On("OrcWarrior").Run();
		foreach (AbilityTest.Result result in new[] { strike, swing })
		{
			Assert.AreEqual(1, result.Used.Count, string.Join("\n", result.Events));
			Assert.Greater(result.Damage("OrcWarrior") + result.ArmorBroken("OrcWarrior") + result.Misses.Count, 0f, result.Used[0] + "\n" + string.Join("\n", result.Events) + "\n" + result.CombatLog);
			Assert.AreEqual(result.HealthBefore("OrcWarrior") - result.Damage("OrcWarrior"), result.HealthAfter("OrcWarrior"));
			Assert.IsEmpty(result.Errors, string.Join("\n", result.Errors));
		}
	}

	/// <summary>An ability at range that poisons: the modifier is put on the target, and rounds played after show it at work.</summary>
	[Test]
	public void EffectsOverTurnsShow()
	{
		LogAssert.ignoreFailingMessages = true;
		AbilityTest.Result arrow = AbilityTest.Of("ranger_poison_arrow").By("MinionRanger").On("OrcWarrior").AtDistance(3).ThenRounds(2).Run();
		CollectionAssert.Contains(arrow.Used, "MinionRanger: ranger_poison_arrow", string.Join("\n", arrow.Events));
		Assert.IsTrue(arrow.Got("OrcWarrior", "modifier_new_poison"), string.Join("\n", arrow.Events));
		Assert.Greater(arrow.Damage("OrcWarrior"), 0f, string.Join("\n", arrow.Events));
		Assert.IsEmpty(arrow.Errors, string.Join("\n", arrow.Errors));
	}

	/// <summary>A modifier alone, for some turns: put on the target with its turns; this one takes itself off when its unit's turn starts. An ability whose animation its caster's view hasn't goes on, the caster standing in its place.</summary>
	[Test]
	public void AModifierAlone()
	{
		LogAssert.ignoreFailingMessages = true;
		AbilityTest.Result armour = AbilityTest.OfModifier("mighty_endturn_trait_modifier_active").On("OrcWarrior").For(2).ThenRounds(1).Run();
		Assert.IsTrue(armour.Got("OrcWarrior", "mighty_endturn_trait_modifier_active"));
		Assert.AreEqual(2, armour.ModifiersAdded[0].Turns);
		Assert.IsTrue(System.Linq.Enumerable.Any(armour.ModifiersRemoved, change => change.Modifier == "mighty_endturn_trait_modifier_active"), string.Join("\n", armour.Events));
		AbilityTest.Result borrowed = AbilityTest.Of("heavy_strike").By("RLHumanGeraldLightSeekerLvl1").On("OrcWarrior").Run();
		Assert.AreEqual(1, borrowed.Used.Count, string.Join("\n", borrowed.Events));
		Assert.Greater(borrowed.Damage("OrcWarrior") + borrowed.ArmorBroken("OrcWarrior") + borrowed.Misses.Count, 0f, "an ability whose animation the caster's view hasn't (heavy_strike's SpecialAttack, Gerald's) goes on, the caster standing in its place (AB11q): " + string.Join("\n", borrowed.Events));
		Assert.IsFalse(System.Linq.Enumerable.Any(borrowed.Errors, e => e.Contains("doesn't exist")), "warned of, not an error: " + string.Join("\n", borrowed.Errors));
		Assert.Throws<System.ArgumentException>(() => AbilityTest.Of("no_such_ability").Run());
		Assert.Throws<System.ArgumentException>(() => AbilityTest.OfModifier("no_such_modifier").Run());
		Assert.Throws<System.ArgumentException>(() => AbilityTest.Of("heavy_strike").On("Nobody").Run());
	}
}
