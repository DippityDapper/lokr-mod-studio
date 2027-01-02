using System;
using System.Collections;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Encounters;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Tutorials 70 and 71's pictures, taken on Bog Raiders with the game's art kept out (PlainPictures: the place a plain board of its hexes): Bog Ambush made empty, its place and what it has; an orc chief picked and put on a hex, a wave, a held helper and a sleeping camp; its events and steps in words with the line picked; then The Lantern Well's fights, Bog Ambush and a second room, each with where it comes from.</summary>
	public static partial class TutorialCapture
	{
		private static IEnumerator FightPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			NewEncounterDialog dialog = new NewEncounterDialog(StudioMods.Read(raiders.Root));
			app.ShowDialog(dialog);
			dialog.Type("Bog Ambush");
			if (!Step(dialog.Make() == null && app.Page is EncounterScreen, "Bog Ambush made", failures))
			{
				app.CloseDialog();
				yield break;
			}
			EncounterScreen screen = (EncounterScreen)app.Page;
			yield return Settle(0.8f);
			yield return Shot(folder, "t70-where", failures);
			screen.ShowSection("units");
			Step(screen.AddSpawn("OrcWarrior"), "the orc chief added", failures);
			EncounterPlace place = screen.Place;
			Ironhide.Legends.View.Game.BoardLayout.Hex right = place.Layout?.hexes.Where(h => h.walkable && h.hex.y == 4).OrderByDescending(h => h.centre.x).Skip(2).FirstOrDefault();
			if (right != null)
			{
				Step(screen.ClickPlace(right.centre), "the chief put on a hex", failures);
			}
			screen.Draft.SetAt(new StepPath("spawns", 0, "role"), new JSONString("chief"));
			Step(screen.AddSpawn("Goblin"), "a goblin added", failures);
			screen.Draft.SetAt(new StepPath("spawns", 1), FightWords.WithArrival(screen.Draft.List("spawns")[1], "round"));
			Step(screen.AddSpawn("OrcShaman"), "a shaman added", failures);
			screen.Draft.SetAt(new StepPath("spawns", 2), FightWords.With(FightWords.WithArrival(screen.Draft.List("spawns")[2], "held"), "role", new JSONString("helper")));
			Step(screen.AddEnemyGroup(), "a sleeping camp added", failures);
			screen.Draft.SetAt(new StepPath("enemyGroups", 0, "spawns", 0), FightWords.Spawn("Goblin", FightWords.Point(6.6f, -0.83f)));
			screen.ShowSection("ends");
			Step(screen.AddRule("defeat"), "the chief beaten wins", failures);
			screen.ShowSection("units");
			app.Show(screen);
			screen.ShowSection("units");
			yield return Settle(0.8f);
			yield return Shot(folder, "t70-units", failures);
			screen.ShowSection("steps");
			Step(screen.AddEvent("roundStart") && screen.AddStep(new StepPath("events", 0, "steps"), "say"), "a line as it begins", failures);
			Step(screen.AddEvent("healthBelow") && screen.AddStep(new StepPath("events", 1, "steps"), "bring") && screen.AddStep(new StepPath("events", 1, "steps"), "shake"), "the helper brought in when the chief is hurt", failures);
			screen.PickStep(new StepPath("events", 0, "steps", 0));
			yield return Settle(0.8f);
			yield return Shot(folder, "t70-steps", failures);
			Step(screen.Save() == null, "Bog Ambush saved", failures);
			QuestScreen quest = QuestScreen.Open(app, raiders.Root, "LanternWell", false);
			if (!Step(quest != null, "the Lantern Well opened", failures))
			{
				yield break;
			}
			quest.ShowSection("map");
			foreach (string had in quest.Draft.Strings("encounters").ToList())
			{
				quest.Draft.SetStrings("encounters", quest.Draft.Strings("encounters").Where(f => f != had));
			}
			Step(quest.AddFight(screen.Draft.Id), "Bog Ambush the quest's fight", failures);
			EncounterDraft depths = EncounterDraft.Empty(raiders.Root, "combat_bogDepths");
			new EncounterScreen(depths);
			Step(quest.AddFight(depths.Id), "a second room", failures);
			app.Show(quest);
			quest.ShowSection("map");
			yield return Settle(0.8f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Its fights"));
			yield return Settle(0.5f);
			yield return Shot(folder, "t71-fights", failures);
			EncounterScreen.ForgetAll();
			app.Show(new AdventuresPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}
	}
}
