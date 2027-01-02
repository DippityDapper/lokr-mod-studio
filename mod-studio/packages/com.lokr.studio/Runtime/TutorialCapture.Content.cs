using System;
using System.Collections;
using System.IO;
using System.Linq;
using Lokr.Studio.Items;
using Lokr.Studio.Texts;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The markers, comics, items, loot and achievements tutorials' pictures (66 and 67), taken after the quests' in Bog Raiders with the game's art kept out (PlainPictures): the tutorials' camp (our own pixel art) as a marker whose solved state plays its fire, a two-page comic with two panels and the comic played by the game's comic player; lantern oil with its animated icon working like the game's potion, a camp's store tried twenty times, and the miller achievement with its icon and goal.</summary>
	public static partial class TutorialCapture
	{
		/// <summary>Takes the markers, comics, items, loot and achievements pictures, each part on its own.</summary>
		private static IEnumerator ContentPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			yield return Safely(MarkerComicPictures(app, folder, raiders, failures), "markers and comics", failures);
			yield return Safely(ItemLootPictures(app, folder, raiders, failures), "items, loot and achievements", failures);
		}

		/// <summary>Tutorial 66's pictures: MyCamp with its default and solved states pictured, shown switching to solved; MyIntro's two pages and panels; the comic played over the window at its second page.</summary>
		private static IEnumerator MarkerComicPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			string art = TutorialFiles.CopyIntoMod("docs/tutorials/art/markers-and-comics", raiders.Root);
			NewMarkerDialog dialog = new NewMarkerDialog(raiders.Root);
			app.ShowDialog(dialog);
			dialog.Type("MyCamp");
			if (!Step(art != null && dialog.Make() == null && app.Page is MarkerScreen, "MyCamp made on the marker screen", failures))
			{
				yield break;
			}
			MarkerScreen marker = (MarkerScreen)app.Page;
			Step(marker.UseStatePicture("default", "picture", Path.Combine(art, "camp.png")) != null, "the camp's picture", failures);
			marker.AddState("solved");
			Step(marker.UseStatePicture("solved", "into", Path.Combine(art, "camp-burning")) != null, "the camp burning", failures);
			Step(marker.UseStatePicture("solved", "picture", Path.Combine(art, "camp-ashes.png")) != null, "its ashes", failures);
			marker.Draft.SetScale(2f);
			app.Show(marker);
			yield return Settle(0.8f);
			marker.Show("solved");
			marker.FillCards();
			yield return Settle(0.4f);
			yield return Shot(folder, "t66-marker", failures);
			Step(marker.Save() == null, "MyCamp saved", failures);
			NewComicDialog comicDialog = new NewComicDialog(raiders.Root);
			app.ShowDialog(comicDialog);
			comicDialog.Type("MyIntro");
			if (!Step(comicDialog.Make() == null && app.Page is ComicScreen, "MyIntro made on the comic screen", failures))
			{
				yield break;
			}
			ComicScreen comic = (ComicScreen)app.Page;
			Step(comic.AddPage(Path.Combine(art, "page1.png")) != null, "page 1", failures);
			Step(comic.AddPage(Path.Combine(art, "page2.png")) != null, "page 2", failures);
			Step(comic.AddPanel(1, Path.Combine(art, "page2-left.png")) != null, "its left panel", failures);
			Step(comic.AddPanel(1, Path.Combine(art, "page2-right")) != null, "its right panel", failures);
			app.Show(comic);
			yield return Settle(1.0f);
			yield return Shot(folder, "t66-comic", failures);
			Ironhide.Legends.View.Map.ModComicController playing = comic.Play();
			if (Step(playing != null, "the comic playing", failures))
			{
				for (int tap = 0; tap < 4; tap++)
				{
					yield return Settle(0.6f);
					if (playing != null && !playing.Completed && playing.Step < 3)
					{
						playing.OnTouchDown();
					}
				}
				yield return Settle(0.8f);
				yield return Shot(folder, "t66-play", failures);
				comic.StopPlaying();
			}
			Step(comic.Save() == null, "MyIntro saved", failures);
		}

		/// <summary>Tutorial 67's pictures: Lantern oil with its animated icon, working like the game's potion; campStore's shelves tried twenty times; the miller with its icon and goal.</summary>
		private static IEnumerator ItemLootPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			string art = TutorialFiles.CopyIntoMod("docs/tutorials/art/items", raiders.Root);
			NewItemDialog dialog = new NewItemDialog(raiders.Root);
			app.ShowDialog(dialog);
			dialog.Type(StudioText.Get("item.name_hint"));
			if (!Step(art != null && dialog.Make() == null && app.Page is ItemScreen, "Lantern oil made on the item screen", failures))
			{
				yield break;
			}
			ItemScreen item = (ItemScreen)app.Page;
			Step(item.UseIcon(Path.Combine(art, "oil")), "the oil's animated icon", failures);
			item.UseBehaviour(ItemBehaviour.All.First(b => b.Item.Id == "healthPotion"));
			item.Draft.SetParameter("health", 2);
			item.Draft.SetPrice(30);
			item.Draft.SetText(item.Draft.DescriptionKey, TextLanguages.English, StudioText.Get("item.description_hint"));
			item.FillCards();
			yield return Settle(1.0f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "What using it does"));
			yield return Settle(0.6f);
			yield return Shot(folder, "t67-item", failures);
			Step(item.Save() == null, "Lantern oil saved", failures);
			NewLootDialog store = new NewLootDialog(raiders.Root, true);
			app.ShowDialog(store);
			store.Type("campStore");
			if (!Step(store.Make() == null && app.Page is LootScreen, "campStore made on the loot table screen", failures))
			{
				yield break;
			}
			LootScreen loot = (LootScreen)app.Page;
			foreach ((string id, int slots) in new[] { (item.Draft.Id, 1), ("healthPotion", 3), ("torch", 1) })
			{
				System.Collections.Generic.List<int> made = loot.AddEntry(new[] { 0 }, LootKinds.Item);
				loot.Draft.Set(made, "id", new Ironhide.IronJSON.JSONString(id));
				if (slots != 1)
				{
					loot.Draft.Set(made, "slots", new Ironhide.IronJSON.JSONNumber(slots));
				}
			}
			loot.FillCards();
			Step(loot.Try(3) != null, "the store tried twenty times", failures);
			yield return Settle(1.0f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Shelves"));
			yield return Settle(0.6f);
			yield return Shot(folder, "t67-loot", failures);
			Step(loot.Save() == null, "campStore saved", failures);
			NewAchievementDialog achievement = new NewAchievementDialog(raiders.Root);
			app.ShowDialog(achievement);
			achievement.Type(StudioText.Get("achievement.name_hint"));
			if (!Step(achievement.Make() == null && app.Page is AchievementScreen, "the miller made on the achievement screen", failures))
			{
				yield break;
			}
			AchievementScreen miller = (AchievementScreen)app.Page;
			Step(miller.UseIcon(Path.Combine(art, "star")), "the star's animated icon", failures);
			miller.Draft.SetGoal(5);
			miller.Draft.SetText(miller.Draft.DescriptionKey, TextLanguages.English, StudioText.Get("achievement.description_hint"));
			miller.FillCards();
			yield return Settle(1.0f);
			yield return Shot(folder, "t67-achievement", failures);
			Step(miller.Save() == null, "the miller saved", failures);
		}
	}
}
