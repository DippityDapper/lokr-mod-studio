using System;
using System.Collections;
using System.IO;
using System.Linq;
using Lokr.Studio.Adventures;
using Lokr.Studio.Examples;
using Lokr.Studio.Maps;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The adventures tutorials' pictures (59 to 61), taken last in Bog Raiders with the game's art kept out (PlainPictures: the game's table, polaroids and map art are stand-ins or a plain board; the Examples' own art is drawn): New atlas with The Isles typed, its board with the forest and the mountain (Proto Blade's picture on it, unlocked by the forest) and shown locked, and the Example atlas; New adventure as a copy of the forest, its group from the game's quests, a seed previewed and the headless runs, and the Example adventure; New map as a copy of the forest map, a node added and a road with a bend and stops, and the Example map on its parchment.</summary>
	public static partial class TutorialCapture
	{
		/// <summary>Takes the adventures tutorials' pictures, each part on its own.</summary>
		private static IEnumerator AdventurePictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			yield return Safely(AtlasPictures(app, folder, raiders, failures), "an atlas of your own", failures);
			yield return Safely(AdventureScreenPictures(app, folder, raiders, failures), "an adventure of your own", failures);
			yield return Safely(MapPictures(app, folder, raiders, failures), "a map of your own", failures);
			yield return Safely(SceneryPictures(app, folder, raiders, failures), "roads, zoom and scenery", failures);
			app.CloseDialog();
			app.Show(new ModPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}

		/// <summary>Tutorial 59's pictures: New atlas with The Isles typed (Empty), the plain surface with the forest's and the mountain's polaroids placed, empty, the forest then showing the game's forest look and the mountain picked with Proto Blade's picture, a third bigger and unlocked by the forest (the arrow drawn), the zoom frames set inside the camera's box, the same shown as a new player sees it (locked), the atlas's own padlock and marker from the tutorials' art (the parts card), and the Example atlas made from New atlas's An Example.</summary>
		private static IEnumerator AtlasPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			StudioMod mod = StudioMods.Read(raiders.Root);
			app.Show(new AdventuresPage(mod));
			yield return Settle(0.5f);
			NewAtlasDialog dialog = new NewAtlasDialog(mod);
			app.ShowDialog(dialog);
			dialog.Type("The Isles");
			app.ShowDialog(dialog);
			yield return Settle(0.4f);
			yield return Shot(folder, "t59-new", failures);
			if (!Step(dialog.Make() == null && app.Page is AtlasScreen, "The Isles made on the atlas screen", failures))
			{
				yield break;
			}
			AtlasScreen screen = (AtlasScreen)app.Page;
			Step(screen.Add("forest") && screen.Add("mountain"), "the forest's and the mountain's polaroids added", failures);
			screen.Draft.Move("forest", new Vector2(-2.4f, 0.3f));
			screen.Draft.Move("mountain", new Vector2(2.1f, -0.8f));
			screen.Pick("mountain");
			app.Show(screen);
			yield return Settle(0.5f);
			screen.Zoom(0f);
			yield return Settle(0.8f);
			yield return Shot(folder, "t59-empty", failures);
			screen.Draft.SetLook("forest", "forest");
			string blade = Path.Combine(raiders.Root, "source", BladeFile);
			Step(screen.UsePicture("mountain", PolaroidPicture.Art, blade), "Proto Blade drawn on the mountain's polaroid", failures);
			Step(screen.SizePolaroid("mountain", "1.3"), "the mountain a third bigger", failures);
			screen.UnlockedBy("mountain", "forest");
			screen.Draft.FitBounds();
			screen.Pick("mountain");
			app.Show(screen);
			yield return Settle(0.5f);
			screen.Zoom(0f);
			yield return Settle(0.8f);
			yield return Shot(folder, "t59-board", failures);
			screen.Draft.SetZoom(new[] { 2f, 4f });
			screen.Pick(null);
			app.Show(screen);
			yield return Settle(0.5f);
			screen.Zoom(0f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Zoom note"));
			yield return Settle(0.8f);
			yield return Shot(folder, "t59-zoom", failures);
			screen.Pick("mountain");
			screen.ShowAs(AtlasShown.Locked);
			yield return Settle(0.8f);
			yield return Shot(folder, "t59-locked", failures);
			string parts = TutorialFiles.CopyIntoMod("docs/tutorials/art/atlas-parts", raiders.Root);
			Step(parts != null && screen.UsePart(AtlasPart.Padlock, Path.Combine(parts, "padlock")) && screen.UsePart(AtlasPart.Marker, Path.Combine(parts, "marker.png")), "a padlock and a marker of the atlas's own", failures);
			screen.Draft.SetSparks(false);
			screen.FillSide();
			app.Show(screen);
			yield return Settle(0.5f);
			screen.Zoom(0f);
			yield return Settle(0.8f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Parts"));
			yield return Settle(0.5f);
			yield return Shot(folder, "t59-parts", failures);
			screen.ShowAs(AtlasShown.Unlocked);
			Step(screen.Save() == null, "The Isles saved", failures);
			NewAtlasDialog example = new NewAtlasDialog(StudioMods.Read(raiders.Root));
			app.ShowDialog(example);
			example.Example = true;
			app.ShowDialog(example);
			yield return Settle(0.4f);
			yield return Shot(folder, "t59-example-new", failures);
			example.Make();
			yield return Until(() => example.Making != null && example.Making.Done, 120f);
			yield return Until(() => app.Page is AtlasScreen shown && shown.Draft.Id != "the-isles", 10f);
			if (!Step(example.Making?.Problem == null && app.Page is AtlasScreen, "the Example atlas made (" + example.Making?.Problem + ")", failures))
			{
				yield break;
			}
			((AtlasScreen)app.Page).Pick(((AtlasScreen)app.Page).Draft.Atlas.polaroids.Last().id);
			app.Show(app.Page);
			yield return Settle(1.2f);
			yield return Shot(folder, "t59-example", failures);
		}

		/// <summary>Tutorial 60's pictures: New adventure as a copy of the forest named The Long Road, its brief and save-slot pictures from the tutorials' art, its quest groups with woods-picks made from three of the game's fights, a seed previewed by the game's draw, its three headless runs, and the Example adventure's nodes (made with New adventure's An Example, on the Example map the atlas made).</summary>
		private static IEnumerator AdventureScreenPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			StudioMod mod = StudioMods.Read(raiders.Root);
			app.Show(new AdventuresPage(mod));
			yield return Settle(0.5f);
			NewAdventureDialog dialog = new NewAdventureDialog(mod, NewAdventureStart.FromGame);
			app.ShowDialog(dialog);
			dialog.Type("The Long Road");
			app.ShowDialog(dialog);
			yield return Settle(0.4f);
			yield return Shot(folder, "t60-new", failures);
			if (!Step(dialog.Make() == null && app.Page is AdventureScreen, "The Long Road made on the adventure screen", failures))
			{
				yield break;
			}
			AdventureScreen screen = (AdventureScreen)app.Page;
			string pictures = TutorialFiles.CopyIntoMod("docs/tutorials/art/adventure-pictures", raiders.Root);
			Step(pictures != null && screen.UseAdventurePicture(AdventurePicture.Brief, Path.Combine(pictures, "hills-brief.png")) && screen.UseAdventurePicture(AdventurePicture.Slot, Path.Combine(pictures, "hills-slot.png")), "The Long Road's brief and save-slot pictures", failures);
			screen.ShowSection("entry");
			app.Show(screen);
			yield return Settle(0.5f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Pictures"));
			yield return Settle(0.5f);
			yield return Shot(folder, "t60-pictures", failures);
			Step(screen.MakeGroup("woods-picks"), "the group woods-picks made", failures);
			foreach (string quest in ExampleAdventures.CampQuests.Take(3))
			{
				screen.AddToGroup("woods-picks", quest);
			}
			Step(screen.Draft.SetNodeGroup(screen.Draft.Nodes.First(n => screen.Draft.Node(n).Forced == null), "woods-picks"), "a node drawing from woods-picks", failures);
			screen.PickGroup("woods-picks");
			screen.ShowSection("groups");
			app.Show(screen);
			yield return Settle(0.8f);
			yield return Shot(folder, "t60-groups", failures);
			screen.PickNode(screen.Draft.BossNode);
			screen.ShowSection("nodes");
			SeedLayout layout = screen.Preview(7);
			Step(layout != null && layout.Problem == null, "seed 7 previewed", failures);
			app.Show(screen);
			yield return Settle(0.8f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Preview lines"));
			yield return Settle(0.5f);
			yield return Shot(folder, "t60-preview", failures);
			yield return screen.PlayHeadless();
			app.Show(screen);
			yield return Settle(0.8f);
			Step(screen.Runs.Count == AdventureRuns.Seeds && screen.Runs.All(r => r.crash == null), "three headless runs", failures);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Run " + AdventureRuns.Seeds));
			yield return Settle(0.5f);
			yield return Shot(folder, "t60-headless", failures);
			Step(screen.Save() == null, "The Long Road saved", failures);
			NewAdventureDialog example = new NewAdventureDialog(StudioMods.Read(raiders.Root), NewAdventureStart.Example);
			app.ShowDialog(example);
			example.Type(ExampleAdventures.FreeAdventure(raiders.Root, StudioText.Get("examples.adventure.name")).name);
			app.ShowDialog(example);
			yield return Settle(0.4f);
			yield return Shot(folder, "t60-example-new", failures);
			example.Make();
			yield return Until(() => example.Making != null && example.Making.Done, 120f);
			yield return Until(() => app.Page is AdventureScreen shown && shown.Draft.Id != "theLongRoad", 10f);
			if (!Step(example.Making?.Problem == null && app.Page is AdventureScreen, "the Example adventure made (" + example.Making?.Problem + ")", failures))
			{
				yield break;
			}
			AdventureScreen made = (AdventureScreen)app.Page;
			made.PickNode(ExampleAdventures.CampNode);
			made.ShowSection("nodes");
			app.Show(made);
			yield return Settle(0.8f);
			yield return Shot(folder, "t60-example", failures);
		}

		/// <summary>Tutorial 61's pictures: New map as a copy of the forest map named MyForest, node1 added and picked on its board (a plain board: the game's art kept out), node1 connected to a node near it by a road with a bend and two stops, and the Example map (the Example atlas's, on its parchment) with its camp picked.</summary>
		private static IEnumerator MapPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			StudioMod mod = StudioMods.Read(raiders.Root);
			app.Show(new AdventuresPage(mod));
			yield return Settle(0.5f);
			NewMapDialog dialog = new NewMapDialog(mod);
			app.ShowDialog(dialog);
			dialog.Type("MyForest");
			app.ShowDialog(dialog);
			yield return Settle(0.4f);
			yield return Shot(folder, "t61-new", failures);
			if (!Step(dialog.Make() == null && app.Page is MapScreen, "MyForest made on the map screen", failures))
			{
				yield break;
			}
			MapScreen screen = (MapScreen)app.Page;
			yield return Settle(1.0f);
			string node = screen.AddNode();
			screen.Draft.MoveNode(node, new Vector2(-9.5f, 1.2f));
			screen.PickNode(node);
			app.Show(screen);
			yield return Settle(1.0f);
			yield return Shot(folder, "t61-board", failures);
			string near = screen.Draft.Map.nodes.Where(n => n.id != node).OrderBy(n => Vector2.Distance(n.position, new Vector2(-9.5f, 1.2f))).First().id;
			screen.StartConnecting(node);
			Step(screen.ConnectTo(near), "node1 connected to " + near, failures);
			int road = screen.Draft.Map.connections.FindIndex(r => r.from == node && r.to == near || r.from == near && r.to == node);
			if (Step(road >= 0, "the new road", failures))
			{
				screen.AddBend(road);
				screen.Draft.SetStopCount(road, 2);
				screen.PickRoad(road);
			}
			app.Show(screen);
			yield return Settle(0.6f);
			screen.Zoom(0f);
			yield return Settle(0.8f);
			yield return Shot(folder, "t61-road", failures);
			Step(screen.Save() == null, "MyForest saved", failures);
			NewMapDialog example = new NewMapDialog(StudioMods.Read(raiders.Root));
			app.ShowDialog(example);
			example.Example = true;
			app.ShowDialog(example);
			yield return Settle(0.4f);
			yield return Shot(folder, "t61-example-new", failures);
			string kept = ExampleRecords.Kept(raiders.Root, ExampleAdventures.MapKey, ExampleKind.Map);
			if (!Step(kept != null, "the Example map the atlas made", failures))
			{
				yield break;
			}
			app.CloseDialog();
			MapScreen shown = MapScreen.Open(app, raiders.Root, kept);
			yield return Settle(1.5f);
			shown?.PickNode(ExampleAdventures.CampNode);
			if (shown != null)
			{
				app.Show(shown);
			}
			yield return Settle(1.5f);
			yield return Shot(folder, "t61-example", failures);
		}
	}
}
