using System;
using System.Collections;
using System.Linq;
using Lokr.Studio.Quests;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Tutorial 68's pictures, taken on Bog Raiders' Lantern Well (tutorial 63's) with the game's art kept out (PlainPictures: the map's still is a plain board): the camera step moved to woods2 at a view height, picked, its still under it; MyCart (tutorial 64's) put on woods2 as cart and hidden after the fight, What happens in words; the map's nodes in the node picker; saved.</summary>
	public static partial class TutorialCapture
	{
		private static IEnumerator MapStepPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			QuestScreen screen = QuestScreen.Open(app, raiders.Root, "LanternWell", false);
			if (!Step(screen != null, "the Lantern Well opened", failures))
			{
				yield break;
			}
			screen.ShowSection("steps");
			int camera = screen.Draft.Steps("onReach").Count;
			Step(screen.AddStep("onReach", "camera") && screen.SetStepNode("onReach", camera, "woods2"), "the camera step to woods2", failures);
			screen.Draft.SetStep("onReach", camera, QuestMapSteps.Camera("woods2", new Ironhide.IronJSON.JSONNumber(QuestMapSteps.FirstHeight), null));
			int spawn = screen.Draft.Steps("onReach").Count;
			Step(screen.AddStep("onReach", "spawn") && screen.SetStepNode("onReach", spawn, "woods2"), "a piece put on woods2", failures);
			screen.Draft.SetStep("onReach", spawn, QuestMapSteps.Spawn("MyCart", "woods2", null, "cart"));
			int hide = screen.Draft.Steps("onWinCombat").Count;
			Step(screen.AddStep("onWinCombat", "scenery"), "a scenery step after the fight", failures);
			screen.Draft.SetStep("onWinCombat", hide, QuestMapSteps.Scenery("cart", "hide", null));
			screen.PickStep("onReach", camera);
			app.Show(screen);
			yield return Settle(0.8f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Step " + spawn));
			yield return Settle(0.5f);
			yield return Shot(folder, "t68-camera", failures);
			screen.PickStep("onWinCombat", hide);
			app.Show(screen);
			yield return Settle(0.6f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Moment onWinCombat"));
			yield return Settle(0.5f);
			yield return Shot(folder, "t68-steps", failures);
			screen.PickStepNode("onReach", camera);
			yield return Settle(0.6f);
			yield return Shot(folder, "t68-pickers", failures);
			app.CloseDialog();
			Step(screen.Save() == null, "Lantern Well saved with its map steps", failures);
			app.Show(new AdventuresPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}
	}
}
