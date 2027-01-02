using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Quests;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Tutorial 63's pictures, taken in Bog Raiders with the game's art kept out (PlainPictures: no game marker or picture drawn; the tutorials' own art is): New quest with Lantern Well typed (Empty), On the map with its fight and node icon, the dialog's graph with the first line picked (its picture from the tutorials' art), the success reward list at the game's tiers, What happens after the fight, and the checks with three headless runs; saved.</summary>
	public static partial class TutorialCapture
	{
		private static IEnumerator QuestPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			StudioMod mod = StudioMods.Read(raiders.Root);
			app.Show(new AdventuresPage(mod));
			yield return Settle(0.5f);
			NewQuestDialog dialog = new NewQuestDialog(mod);
			app.ShowDialog(dialog);
			dialog.Type("Lantern Well");
			app.ShowDialog(dialog);
			yield return Settle(0.4f);
			yield return Shot(folder, "t63-new", failures);
			if (!Step(dialog.Make() == null && app.Page is QuestScreen, "Lantern Well made on the quest screen", failures))
			{
				yield break;
			}
			QuestScreen screen = (QuestScreen)app.Page;
			QuestDraft draft = screen.Draft;
			Step(screen.AddFight("combat_orcFollowedAmbush"), "its fight", failures);
			draft.Set("kindFlag", new JSONString("Enigma"));
			draft.SetStrings("tags", new[] { "COMBAT", "EASY", "TERRAIN_WOODS" });
			screen.ShowSection("map");
			app.Show(screen);
			yield return Settle(0.6f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Its fights"));
			yield return Settle(0.5f);
			yield return Shot(folder, "t63-map", failures);
			screen.ShowSection("dialogs");
			string key = screen.AddDialog();
			NodePlace line = new NodePlace(key, 0);
			draft.SetLine(line, "narrator", TextLanguages.English, "The lantern well");
			draft.SetLine(line, "text", TextLanguages.English, "A well glows in the dark. Old marks are cut into its stones.");
			string pictures = TutorialFiles.CopyIntoMod("docs/tutorials/art/adventure-pictures", raiders.Root);
			Step(pictures != null && screen.UsePicture(line, Path.Combine(pictures, "hills-brief.png")), "the line's picture", failures);
			NodePlace climb = screen.AddNode(key, line, QuestLines.Reply);
			draft.SetLine(climb, "text", TextLanguages.English, "Climb down.");
			screen.SetFight(climb, true);
			NodePlace dice = screen.AddNode(key, line, QuestLines.Dice);
			draft.SetLine(dice, "text", TextLanguages.English, "Read the old marks.");
			draft.SetLine(dice.Child(0), "text", TextLanguages.English, "The marks point to a hidden ledge.");
			draft.SetLine(dice.Child(1), "text", TextLanguages.English, "The marks mean nothing to you.");
			screen.Pick(line);
			app.Show(screen);
			yield return Settle(0.8f);
			yield return Shot(folder, "t63-dialogs", failures);
			string list = draft.AddResults();
			Step(screen.AddReward(list, QuestRewards.Gold) && screen.AddReward(list, QuestRewards.Xp), "gold and XP", failures);
			screen.ShowSection("rewards");
			app.Show(screen);
			yield return Settle(0.6f);
			yield return Shot(folder, "t63-rewards", failures);
			Step(screen.AddStep("onWinCombat", "rewards") && screen.AddStep("onWinCombat", "marker"), "the steps after the fight", failures);
			screen.ShowSection("steps");
			app.Show(screen);
			yield return Settle(0.6f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Moment onWinCombat"));
			yield return Settle(0.5f);
			yield return Shot(folder, "t63-steps", failures);
			yield return screen.PlayHeadless();
			app.Show(screen);
			yield return Settle(0.8f);
			Step(screen.Runs.Count == QuestRuns.Seeds && screen.Runs.All(r => r.crash == null), "three headless runs", failures);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Run " + QuestRuns.Seeds));
			yield return Settle(0.5f);
			yield return Shot(folder, "t63-play", failures);
			Step(screen.Save() == null, "Lantern Well saved", failures);
			app.Show(new AdventuresPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}
	}
}
