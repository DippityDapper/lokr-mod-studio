using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Game;
using Lokr.Studio.Battlefields;
using UnityEngine;

namespace Lokr.Studio
{
	/// <summary>Tutorial 69's pictures, taken in Bog Raiders with the game's art kept out (PlainPictures): New place… with its name typed; an Empty place, Stone Hollow, with a row of hexes painted blocked, an enemy added, a named position and the party's places; the tutorials' dusty ground, standing stone and lantern (our own art) on it with the lantern's card; edges of its own with the tutorials' leaves, and the game's checks; saved.</summary>
	public static partial class TutorialCapture
	{
		private static IEnumerator BattlefieldPictures(StudioApp app, string folder, StudioMod raiders, Action<int> failures)
		{
			StudioMod mod = StudioMods.Read(raiders.Root);
			app.Show(new AdventuresPage(mod));
			yield return Settle(0.3f);
			NewBattlefieldDialog dialog = new NewBattlefieldDialog(mod);
			dialog.Type("combat_stoneHollow");
			app.ShowDialog(dialog);
			yield return Settle(0.5f);
			yield return Shot(folder, "t69-new", failures);
			if (!Step(dialog.Make() == null && app.Page is BattlefieldScreen, "Stone Hollow made, Empty, on the battlefield screen", failures))
			{
				yield break;
			}
			BattlefieldScreen screen = (BattlefieldScreen)app.Page;
			BattlefieldBoard board = screen.Board;
			yield return Settle(1.0f);
			if (!Step(board.Built?.Layout != null, "the place built on the board", failures))
			{
				yield break;
			}
			screen.UseTool(BattlefieldBoard.PaintBlocked, null);
			Vector2Int[] wall = { new Vector2Int(4, 2), new Vector2Int(5, 2), new Vector2Int(4, 3), new Vector2Int(3, 4), new Vector2Int(3, 5) };
			board.BeginPaint(wall[0]);
			foreach (Vector2Int hex in wall.Skip(1))
			{
				board.PaintOver(hex);
			}
			board.EndPaint();
			screen.UseTool(BattlefieldBoard.Picking, null);
			int enemy = screen.AddEnemy(PlainPictures.EnemyStandIn ?? "OrcWarrior");
			Step(enemy >= 0, "an enemy added", failures);
			if (enemy >= 0)
			{
				screen.Draft.MoveItem(0, BattlefieldDraft.Enemies, enemy, board.Built.CentreOf(new Vector2Int(6, 3)));
			}
			string gate = screen.AddPosition();
			screen.Draft.RenamePosition(gate, "gate", board.AllPositions().Select(p => p.Key).Where(p => p != gate));
			screen.Draft.SetPosition("gate", board.Built.CentreOf(new Vector2Int(8, 4)));
			screen.Pick(new BattlefieldPick { kind = BattlefieldPick.Hero, index = 0 });
			yield return Settle(0.6f);
			board.Fit();
			yield return Settle(0.8f);
			yield return Shot(folder, "t69-paint", failures);
			string art = TutorialFiles.CopyIntoMod("docs/tutorials/art/battlefields", raiders.Root);
			if (!Step(art != null, "the battlefield art in the mod", failures))
			{
				yield break;
			}
			Step(screen.UseBackground(Path.Combine(art, "dusty-ground.png")) != null, "the dusty ground", failures);
			int stone = screen.AddImageProp(Path.Combine(art, "standing-stone.png"));
			if (Step(stone >= 0, "the standing stone", failures))
			{
				screen.Draft.MoveItem(0, BattlefieldDraft.Objects, stone, board.Built.CentreOf(new Vector2Int(2, 2)));
			}
			string lantern = screen.AddPicture(Path.Combine(art, "lantern"));
			if (Step(lantern != null, "the lantern", failures))
			{
				screen.Draft.Host.MovePiece(lantern, board.Built.CentreOf(new Vector2Int(7, 1)) + new Vector2(0.3f, 0.1f));
				screen.Draft.Host.SetPieceValue(lantern, "scale", Maps.MapDraft.Value(1.5f));
				screen.Pick(new BattlefieldPick { kind = BattlefieldPick.Piece, name = lantern });
			}
			yield return Settle(0.6f);
			board.Fit();
			yield return Settle(1.0f);
			yield return Shot(folder, "t69-own", failures);
			Step(screen.Draft.SetParallax(new JSONObject()), "edges of its own", failures);
			string leaves = screen.UseEdgePicture(BoardScenery.TopFront, 0, Path.Combine(art, "leaves.png"));
			Step(leaves != null, "leaves at the top edge's left end", failures);
			screen.UseEdgePicture(BoardScenery.TopFront, 1, Path.Combine(art, "leaves.png"));
			screen.Draft.ChangeEdge(BoardScenery.TopFront, 1, piece =>
			{
				piece["flip"] = true;
				return true;
			});
			screen.Pick(null);
			yield return Settle(0.6f);
			board.Fit();
			yield return Settle(0.5f);
			UiAnchors.Reveal(app.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Parallax"));
			yield return Settle(0.8f);
			yield return Shot(folder, "t69-edges", failures);
			Step(screen.Save() == null, "Stone Hollow saved", failures);
			screen.Board?.Forget();
			app.Show(new AdventuresPage(StudioMods.Read(raiders.Root)));
			yield return Settle(0.3f);
		}
	}
}
