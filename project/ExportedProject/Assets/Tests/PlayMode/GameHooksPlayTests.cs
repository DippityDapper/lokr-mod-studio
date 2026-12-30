using System.Collections;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.View.Hooks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>The extension hooks on the game's real screens in Play mode, with the hooks fixture mod (TestFixtures/ModsHooks): the title screen's menu (MODS first, the fixture's buttons folded under MORE, START and CREDITS moved up), the options window's hook row and Mods tab (a setting changed there saved, Cancel closing the tab first), and the fight's HUD column (whose turn it is, the fixture's lines) and pause row.</summary>
public class GameHooksPlayTests
{
	private static string FixtureRoot => System.IO.Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestFixtures", "ModsHooks");

	private string folder;

	[SetUp]
	public void Fixture()
	{
		folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lokr-hooks-play-" + System.Guid.NewGuid().ToString("N"));
		ModOptions.Folder = folder;
		GameDiagnostics.UseMods(FixtureRoot);
	}

	[UnityTearDown]
	public IEnumerator TearDown()
	{
		yield return FullEncounterPlaythroughTests.UnloadAllScenes();
		GameDiagnostics.UseCoreContent();
		ModOptions.Folder = null;
		if (Directory.Exists(folder))
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	/// <summary>The title screen: MODS and MORE under CREDITS (START moved up two rows), MORE listing the fixture's buttons under its name; the options window's row with MOD SETTINGS and BUG REPORT, its Mods tab listing the game's developer menu key and then the fixture's settings, a toggle there saved in the fixture's settings file, Cancel closing the tab and then the window.</summary>
	[UnityTest]
	public IEnumerator TheTitleScreensMenuAndSettingsUseTheHooks()
	{
		yield return SceneSmokeTests.LoadAndSettle("Assets/krlegendsmainmenu.unity", 30);
		LogAssert.ignoreFailingMessages = true;
		MainMenuHooks menu = MainMenuHooks.Current;
		Assert.IsNotNull(menu, "the title screen's menu is hooked");
		Assert.AreEqual(2, menu.Buttons.Count, string.Join(", ", menu.Labels));
		Assert.IsNotNull(menu.ButtonOf(GameHooks.ModsButtonId));
		Assert.IsNotNull(menu.MoreButton);
		UIMainScreen title = Object.FindObjectOfType<UIMainScreen>();
		Assert.Greater(((RectTransform)title.credits.transform).anchoredPosition.y, ((RectTransform)menu.Buttons[0].transform).anchoredPosition.y, "CREDITS above the hook buttons");
		menu.MoreButton.onClick.Invoke();
		yield return null;
		string more = string.Join(" | ", menu.More.RowTexts);
		StringAssert.Contains("Fixture hooks", more);
		StringAssert.Contains("Hello", more);
		menu.More.Close();
		UIOptions options = Object.FindObjectOfType<UIOptions>();
		OptionsHooks hooks = OptionsHooks.Of(options);
		Assert.IsNotNull(hooks, "the options window is hooked");
		options.OpenWindow();
		yield return null;
		yield return null;
		Assert.AreEqual(PauseWhere.Title, hooks.DrawnFor);
		Assert.IsNotNull(hooks.ButtonOf(GameHooks.ModSettingsButtonId), string.Join(", ", hooks.Labels));
		Assert.IsNotNull(hooks.ButtonOf(GameHooks.BugReportButtonId), string.Join(", ", hooks.Labels));
		Assert.IsNull(hooks.ButtonOf("fixture-hooks.pause"), "the fixture's fight button isn't on the title screen");
		hooks.ButtonOf(GameHooks.ModSettingsButtonId).onClick.Invoke();
		yield return null;
		Assert.IsTrue(hooks.Tab.IsOpen);
		StringAssert.Contains("Developer menu", string.Join(" | ", hooks.Tab.Window.RowTexts), "the game's own key setting first");
		for (int page = 0; page < hooks.Tab.Window.Pages && !hooks.Tab.Window.RowTexts.Any(t => t.StartsWith("Loud messages", System.StringComparison.Ordinal)); page++)
		{
			hooks.Tab.Window.NextPage();
			yield return null;
		}
		Assert.IsFalse(options.container.activeSelf, "the window's page hidden behind the tab");
		Button loud = hooks.Tab.Window.Rows.Select(r => r.GetComponent<Button>()).First(b => b != null && ModUIKit.TextOf(b.gameObject).StartsWith("Loud messages", System.StringComparison.Ordinal));
		loud.onClick.Invoke();
		Assert.IsFalse(ModOptions.On("fixture-hooks.loud"));
		StringAssert.IsMatch("\"loud\"\\s*:\\s*false", File.ReadAllText(ModOptions.FileOf("fixture-hooks")));
		Assert.IsTrue(OptionsHooks.Cancel(options), "Cancel closes the tab");
		Assert.IsFalse(hooks.Tab.IsOpen);
		Assert.IsTrue(options.container.activeSelf);
		Assert.IsFalse(OptionsHooks.Cancel(options), "then the window handles Cancel");
	}

	/// <summary>The fight: its HUD column shows whose turn it is and the fixture's lines, its pause row (the options window opened) has the fixture's fight buttons with BUG REPORT, and the unit details carry the fixture's unit line.</summary>
	[UnityTest]
	public IEnumerator TheFightsHudAndPauseUseTheHooks()
	{
		yield return SceneSmokeTests.LoadAndSettle("Assets/krlegendsfightgameplay02.unity", 120);
		LogAssert.ignoreFailingMessages = true;
		for (int i = 0; i < 30; i++)
		{
			yield return null;
		}
		HudColumn column = Object.FindObjectsOfType<HudColumn>().FirstOrDefault(c => c.Place == HudPlace.Fight);
		Assert.IsNotNull(column, "the fight's HUD is hooked");
		column.Refresh(force: true);
		string texts = string.Join(" | ", column.Texts) + " (registered: " + string.Join(", ", HudWidgets.Of(HudPlace.Fight).Select(w => w.Id)) + "; shown: " + string.Join(", ", column.Shown) + "; mods: " + string.Join(", ", ContentFileSystem.Mods.Where(m => m.Loaded).Select(m => m.Id)) + "; turn: " + Ironhide.Legends.Model.Game.Fight.FightControl.Current?.ActiveUnit?.CodeName + ")";
		Assert.IsTrue(column.Texts.Any(t => t.StartsWith("ROUND ", System.StringComparison.Ordinal)), texts);
		StringAssert.Contains("Power 2 (calm)", texts);
		CollectionAssert.Contains(column.Shown, "fixture-hooks.speed");
		UIOptions options = Object.FindObjectOfType<UIOptions>();
		OptionsHooks hooks = OptionsHooks.Of(options);
		options.OpenWindow(justOpenThisWindow: true);
		yield return null;
		yield return null;
		Assert.AreEqual(PauseWhere.Fight, hooks.DrawnFor);
		Assert.IsNotNull(hooks.MoreButton, string.Join(", ", hooks.Labels));
		hooks.MoreButton.onClick.Invoke();
		yield return null;
		StringAssert.Contains("Fixture settings", string.Join(" | ", hooks.More.RowTexts));
		hooks.More.Close();
		Assert.IsNotNull(hooks.ButtonOf(GameHooks.BugReportButtonId), string.Join(", ", hooks.Labels));
		options.OnCancel();
		Ironhide.Legends.Model.Game.Units.Unit active = Ironhide.Legends.Model.Game.Stage.instance.initiative.ActiveUnit;
		UnitDetailWindow details = Object.FindObjectOfType<UnitDetailWindow>();
		details.ShowUnit(active);
		StringAssert.Contains("Fixture sees " + active.CodeName, UnitTooltipLines.Shown(details));
	}
}
