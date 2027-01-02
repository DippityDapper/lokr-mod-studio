using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Maps;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>The scenery tutorials' pictures (61's roads and zoom, 64), taken after the map's in Bog Raiders with the game's art kept out (PlainPictures): an Empty map (the game's plain surface) with the tutorials' dirt road tiled along its roads, one road not drawn, the zoom frames dragged in; the tutorials' windmill (our own pixel art, animated) placed with its card, a crow on a path of three points, the windmill's click in words and tried three times on the board, and a spawnable cart on its own screen.</summary>
	public static partial class TutorialCapture
	{
		/// <summary>Takes the scenery tutorials' pictures, each part on its own.</summary>
		private static IEnumerator SceneryPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			yield return Safely(RoadsPictures(app, folder, raiders, failures), "roads and zoom", failures);
			yield return Safely(PiecePictures(app, folder, raiders, failures), "scenery on your map", failures);
		}

		/// <summary>Tutorial 61's roads and zoom: an Empty map, Inkland, with four nodes joined by roads of the tutorials' dirt picture, one road not drawn (picked), then the zoom frames dragged in with the map's section showing how far players zoom.</summary>
		private static IEnumerator RoadsPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			StudioMod mod = StudioMods.Read(raiders.Root);
			NewMapDialog dialog = new NewMapDialog(mod) { FromGame = false };
			app.ShowDialog(dialog);
			dialog.Type("Inkland");
			if (!Step(dialog.Make() == null && app.Page is MapScreen, "Inkland made, empty, on the map screen", failures))
			{
				yield break;
			}
			MapScreen screen = (MapScreen)app.Page;
			MapDraft draft = screen.Draft;
			draft.MoveNode("start", new Vector2(-7f, -2f));
			draft.MoveNode("boss", new Vector2(7f, 1.5f));
			string hill = draft.AddNode(new Vector2(-2f, 2.5f));
			string ford = draft.AddNode(new Vector2(1.5f, -2.5f));
			draft.Connect("start", hill);
			draft.Connect("start", ford);
			draft.Connect(hill, "boss");
			draft.Connect(ford, "boss");
			draft.AddBend(0, new Vector2(-5f, 1.5f));
			draft.AddBend(3, new Vector2(5f, -1.5f));
			string art = TutorialFiles.CopyIntoMod("docs/tutorials/art/scenery", raiders.Root);
			Step(art != null && screen.UseRoadPicture(Path.Combine(art, "dirt.png")), "the dirt road picture", failures);
			draft.SetRoadsNumber("width", 0.5f);
			draft.SetRoadDrawn(1, false);
			screen.PickRoad(1);
			app.Show(screen);
			yield return Settle(0.8f);
			screen.Zoom(0f);
			yield return Settle(1.0f);
			yield return Shot(folder, "t61-roads", failures);
			Rect box = screen.Board.CameraBox();
			draft.SetZoom(new[] { box.height * 0.35f, box.height * 0.8f });
			screen.PickRoad(-1);
			app.Show(screen);
			yield return Settle(0.6f);
			screen.Zoom(0f);
			yield return Settle(0.8f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Zoom"));
			yield return Settle(0.5f);
			yield return Shot(folder, "t61-zoom", failures);
			Step(screen.Save() == null, "Inkland saved", failures);
		}

		/// <summary>Tutorial 64's pictures: the windmill (animated, our own) on Inkland with its card, a crow given a path of three points and picked, the windmill's click set (it bounces, counts mill, at 3 raises millDone) and tried three times, and a spawnable cart with its picture on its own screen.</summary>
		private static IEnumerator PiecePictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			MapScreen screen = MapScreen.Open(app, raiders.Root, "Inkland");
			string art = TutorialFiles.CopyIntoMod("docs/tutorials/art/scenery", raiders.Root);
			if (!Step(screen != null && art != null, "Inkland open with the scenery art", failures))
			{
				yield break;
			}
			yield return Settle(1.0f);
			string mill = screen.AddPicture(Path.Combine(art, "windmill"));
			if (!Step(mill != null, "the windmill added", failures))
			{
				yield break;
			}
			screen.Draft.MovePiece(mill, new Vector2(-3.5f, 0.6f));
			screen.Draft.SetPieceValue(mill, "scale", MapDraft.Value(2.5f));
			screen.PickPiece(mill);
			app.Show(screen);
			yield return Settle(0.8f);
			screen.Board.FitBox(new Rect(-8f, -1.5f, 10f, 5.5f));
			yield return Settle(1.2f);
			yield return Shot(folder, "t64-piece", failures);
			string crow = screen.AddPicture(Path.Combine(art, "crow"));
			if (Step(crow != null, "the crow added", failures))
			{
				screen.Draft.MovePiece(crow, new Vector2(-6f, 3.2f));
				screen.AddPath(crow);
				screen.Draft.BeginDrag();
				screen.Draft.MovePathPointLive(crow, 1, new Vector2(-1f, 4.2f));
				screen.AddPathPoint(crow);
				screen.Draft.BeginDrag();
				screen.Draft.MovePathPointLive(crow, 2, new Vector2(4f, 3.4f));
				screen.Change(crow, p => PieceCard.Inner(p, "path", "loop", new JSONString(ScenePieces.Back)) && PieceCard.Inner(p, "path", "face", new JSONBool(true)) && PieceCard.Inner(p, "path", "speed", MapDraft.Value(2f)), StudioText.Get("piece.said.loop"));
				screen.PickPiece(crow);
			}
			app.Show(screen);
			yield return Settle(0.8f);
			screen.Board.FitBox(new Rect(-8f, -1.5f, 13f, 6.5f));
			yield return Settle(1.5f);
			yield return Shot(folder, "t64-path", failures);
			screen.Change(mill, p => PieceCard.Inner(p, "click", "punch", new JSONBool(true)) && PieceCard.Inner(p, "click", "counter", new JSONString("mill")) && PieceCard.Inner(p, "click", "times", new JSONNumber(3)) && PieceCard.Inner(p, "click/then", "event", new JSONString("millDone")), StudioText.Get("piece.said.click"));
			screen.PickPiece(mill);
			app.Show(screen);
			yield return Settle(0.8f);
			screen.Board.FitBox(new Rect(-8f, -1.5f, 10f, 5.5f));
			yield return Settle(0.5f);
			for (int i = 0; i < 3; i++)
			{
				screen.TryClick(mill);
				yield return Settle(0.2f);
			}
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Click"));
			yield return Settle(0.8f);
			yield return Shot(folder, "t64-click", failures);
			Step(screen.Save() == null, "Inkland saved with its scenery", failures);
			NewPieceDialog piece = new NewPieceDialog(raiders.Root);
			app.ShowDialog(piece);
			piece.Type("MyCart");
			if (!Step(piece.Make() == null && app.Page is PieceScreen, "MyCart made on the piece screen", failures))
			{
				yield break;
			}
			PieceScreen cart = (PieceScreen)app.Page;
			Step(cart.UsePicture("MyCart", Path.Combine(art, "cart.png"), "cart", (p, picture) => PieceCard.Set(p, "picture", new JSONString(picture))) != null, "the cart's picture", failures);
			cart.Draft.Host.SetPieceValue("MyCart", "scale", MapDraft.Value(2f));
			app.Show(cart);
			yield return Settle(0.8f);
			cart.Board.Fit();
			yield return Settle(0.8f);
			yield return Shot(folder, "t64-spawnable", failures);
			Step(cart.Save() == null, "MyCart saved", failures);
		}
	}
}
