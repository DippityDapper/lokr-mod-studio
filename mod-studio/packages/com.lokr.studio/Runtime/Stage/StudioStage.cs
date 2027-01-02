using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Ironhide.AssetBundles;
using Ironhide.Battlechest.Client.View;
using Ironhide.Battlechest.Common.Game.Gameboard;
using Ironhide.Battlechest.Common.Hexes;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Game;
using Ironhide.Legends.Model.Game.Encounters;
using Ironhide.Legends.Model.Game.Units;
using Ironhide.Legends.View.Game.Order;
using Ironhide.Legends.View.Game.Units;
using UnityEngine;
using UnityEngine.SceneManagement;
using Path = System.IO.Path;

namespace Lokr.Studio
{
	/// <summary>Why the stage couldn't add a unit, as codes.</summary>
	public static class StageProblems
	{
		/// <summary>The content has no unit of that id.</summary>
		public const string UnknownUnit = "unknown_unit";

		/// <summary>The unit's Model has no view in the game's units bundle.</summary>
		public const string NoModel = "no_model";

		/// <summary>The hex is off the board.</summary>
		public const string OffTheBoard = "off_the_board";

		/// <summary>Another actor stands on the hex.</summary>
		public const string Taken = "taken";

		/// <summary>The unit's view broke while it was being set up (nothing of it is left on the stage).</summary>
		public const string BrokenView = "broken_view";
	}

	/// <summary>How a hex of the stage is tinted, as codes.</summary>
	public static class StageTints
	{
		/// <summary>An ordinary tile.</summary>
		public const string Plain = "plain";

		/// <summary>In reach: where an ability can be aimed.</summary>
		public const string Range = "range";

		/// <summary>In the ability's area round its aim.</summary>
		public const string Area = "area";

		/// <summary>What the ability is aimed at.</summary>
		public const string Target = "target";

		/// <summary>Where the caster stands.</summary>
		public const string Caster = "caster";

		/// <summary>What the ability was aimed at but can't reach (out of reach, or not one it can be used on).</summary>
		public const string Unreachable = "unreachable";

		/// <summary>Where a unit picked up on the stage would go (a free hex under the pointer).</summary>
		public const string MoveTo = "move_to";

		/// <summary>Where a unit picked up on the stage can't go (another unit, a rock).</summary>
		public const string NoMove = "no_move";

		/// <summary>A hex a walk steps through (the game's walk tube joining the hexes before and after it).</summary>
		public const string Path = "path";

		/// <summary>The hex a walk ends on (the game's walk-to mark).</summary>
		public const string PathEnd = "path_end";

		/// <summary>A hex of a walk past what the unit's walk left reaches (the game's out-of-reach walk).</summary>
		public const string PathBeyond = "path_beyond";
	}

	/// <summary>What is under a point of the stage: the hex there (none off the board) and the actor drawn there, the front-most one, or null.</summary>
	public struct StagePick
	{
		public bool onBoard;

		public BoardHex hex;

		public StageActor actor;

		/// <summary>The rock drawn there or on the hex there, or null.</summary>
		public StageRock rock;

		/// <summary>The point on the drawing's plane.</summary>
		public Vector2 point;
	}

	/// <summary>The workbench's stage: a scene of its own made at runtime (the program's camera never draws it; its own draws it into a texture the program shows, on each frame that is shown: StudioFrames), the game's hex tiles laid out as the rules' board (RulesBoard), and game or mod units as their real views with no Unit behind them (StageActor), added and taken off by unit id, placed on hexes, facing either way, playing animations by name; hexes tinted for an ability's reach and area and its target, the hex and actor under a point picked, numbers floated over actors, and a cast played from its Rules record (StageCast). While PlainPictures is on, the board is plain hexes of the program's own and a unit with a game body is drawn as its stand-in. Traps kept solved: no Unit on a view, the animator stopped before another animation, tiles set by ForceState, a far plane past the views' layered depths.</summary>
	public sealed class StudioStage : MonoBehaviour
	{
		/// <summary>The colour behind the stage: the theme's stage colour.</summary>
		public static Color Background => StudioTheme.Current.ColorOf("stage");

		/// <summary>The tile's look for each tint.</summary>
		private static readonly Dictionary<string, HexGridItemComponentState> Looks = new Dictionary<string, HexGridItemComponentState>
		{
			{ StageTints.Plain, HexGridItemComponentState.LONG_WALK },
			{ StageTints.Range, HexGridItemComponentState.HEX_RANGE },
			{ StageTints.Area, HexGridItemComponentState.AREA_DAMAGE },
			{ StageTints.Target, HexGridItemComponentState.SELECTED_TARGET },
			{ StageTints.Caster, HexGridItemComponentState.ACTIVE_UNIT },
			{ StageTints.Unreachable, HexGridItemComponentState.INVALID_TARGET },
			{ StageTints.MoveTo, HexGridItemComponentState.SHORT_WALK_TO },
			{ StageTints.NoMove, HexGridItemComponentState.INVALID_WALK_TARGET }
		};

		/// <summary>The tile's look for each tint of an ability that helps.</summary>
		private static readonly Dictionary<string, HexGridItemComponentState> HelpLooks = new Dictionary<string, HexGridItemComponentState>
		{
			{ StageTints.Plain, HexGridItemComponentState.LONG_WALK },
			{ StageTints.Range, HexGridItemComponentState.HEX_RANGE },
			{ StageTints.Area, HexGridItemComponentState.ALLY },
			{ StageTints.Target, HexGridItemComponentState.SELECTED_ALLY },
			{ StageTints.Caster, HexGridItemComponentState.ACTIVE_UNIT },
			{ StageTints.Unreachable, HexGridItemComponentState.INVALID_TARGET },
			{ StageTints.MoveTo, HexGridItemComponentState.SHORT_WALK_TO },
			{ StageTints.NoMove, HexGridItemComponentState.INVALID_WALK_TARGET }
		};

		private readonly Dictionary<BoardHex, string> baseTints = new Dictionary<BoardHex, string>();

		private readonly Dictionary<BoardHex, string> marks = new Dictionary<BoardHex, string>();

		private readonly Dictionary<BoardHex, (string tint, HexGridItemComponentState look)> path = new Dictionary<BoardHex, (string, HexGridItemComponentState)>();

		private bool baseHelps;

		private readonly Dictionary<StageActor, StageBar> bars = new Dictionary<StageActor, StageBar>();

		private readonly List<StageActor> actors = new List<StageActor>();

		private readonly Dictionary<StageActor, BoardHex> homes = new Dictionary<StageActor, BoardHex>();

		private readonly Dictionary<StageActor, Coroutine> slides = new Dictionary<StageActor, Coroutine>();

		private readonly Dictionary<BoardHex, HexGridItemComponent> tiles = new Dictionary<BoardHex, HexGridItemComponent>();

		private readonly Dictionary<BoardHex, SpriteRenderer> plainTiles = new Dictionary<BoardHex, SpriteRenderer>();

		private readonly Dictionary<BoardHex, string> tints = new Dictionary<BoardHex, string>();

		private readonly Stopwatch renderClock = new Stopwatch();

		private Camera view;

		private Rect framed;

		private int tileLayer;

		private int tileOrder;

		private readonly Dictionary<BoardHex, StageRock> rocks = new Dictionary<BoardHex, StageRock>();

		private StageRing pickedRing;

		private StageRing pointerRing;

		private GameObject tilePrefab;

		private Vector2Int battlefieldOrigin;

		/// <summary>The first column of the board's hexes the stage shows: 0 on the rules' board, the battlefield's first on a battlefield's (the fight's board has room round it).</summary>
		public int FirstColumn { get; private set; }

		/// <summary>The first row of the board's hexes the stage shows.</summary>
		public int FirstRow { get; private set; }

		/// <summary>How many columns of hexes the stage shows: the rules' board's, or the battlefield's.</summary>
		public int Columns { get; private set; } = RulesBoard.Width;

		/// <summary>How many rows of hexes the stage shows.</summary>
		public int Rows { get; private set; } = RulesBoard.Height;

		/// <summary>The battlefield shown under the units in place of the plain board (ShowBattlefield), or null.</summary>
		public StageBattlefield Battlefield { get; private set; }

		/// <summary>Whether a hex is one the stage shows (on the rules' board, or on the battlefield's).</summary>
		public bool Contains(BoardHex hex)
		{
			return hex.column >= FirstColumn && hex.row >= FirstRow && hex.column < FirstColumn + Columns && hex.row < FirstRow + Rows;
		}

		/// <summary>Builds a battlefield live under the units in place of the plain board, as the fight lays it out (L3; the fight box plays on it, L5): the battlefield by the game's builder in the stage's scene (StageBattlefield, drawn by the stage's camera), the board made as the fight makes one for it (EncounterSetup.NewBoard: the battlefield's hexes with room round them), the game's tiles laid on its walkable hexes, the actors taken off; the rules' board again with null. The battlefield shown, or null.</summary>
		public StageBattlefield ShowBattlefield(Func<Transform, StageBattlefield> build)
		{
			Clear();
			ClearRocks();
			foreach (HexGridItemComponent tile in tiles.Values.Where(t => t != null))
			{
				Gone(tile.gameObject);
			}
			foreach (SpriteRenderer tile in plainTiles.Values.Where(t => t != null))
			{
				Gone(tile.gameObject);
			}
			tiles.Clear();
			plainTiles.Clear();
			tints.Clear();
			baseTints.Clear();
			marks.Clear();
			path.Clear();
			Battlefield?.Dispose();
			Battlefield = null;
			LevelEditorSave.LevelBoardSave save = null;
			if (build != null)
			{
				Battlefield = build(transform);
				EncounterBkgDefinition background = Battlefield?.Template?.encounterBkgDefinitions.FirstOrDefault(b => b != null);
				save = Battlefield?.Layout != null ? background?.boardMetadata : null;
			}
			if (save == null)
			{
				Board = RulesBoard.Make();
				FirstColumn = FirstRow = 0;
				Columns = RulesBoard.Width;
				Rows = RulesBoard.Height;
				battlefieldOrigin = Vector2Int.zero;
				LayTiles(Hexes());
				return Battlefield;
			}
			Board = EncounterSetup.NewBoard(new[] { save }, out List<HexCoord> origins);
			OffsetCoord first = Board.HexGrid.CubeToOffset(origins[0]);
			FirstColumn = first.col;
			FirstRow = first.row;
			Columns = save.hexWidth;
			Rows = save.hexHeight;
			battlefieldOrigin = new Vector2Int(origins[0].q, origins[0].r);
			LayTiles(Battlefield.Layout.hexes.Where(h => h.walkable).Select(h => HexOf(h.hex)));
			return Battlefield;
		}

		/// <summary>The stage's hex of one of its battlefield's hexes ([q, r] from the battlefield's origin, as board.json and BoardLayout give them).</summary>
		public BoardHex HexOf(Vector2Int hex)
		{
			OffsetCoord offset = Board.HexGrid.CubeToOffset(new HexCoord(battlefieldOrigin.x + hex.x, battlefieldOrigin.y + hex.y, -battlefieldOrigin.x - hex.x - battlefieldOrigin.y - hex.y));
			return new BoardHex(offset.col, offset.row);
		}

		/// <summary>The battlefield's hex ([q, r] from its origin) of one of the stage's hexes.</summary>
		public Vector2Int BattlefieldHexOf(BoardHex hex)
		{
			HexCoord cube = Board.HexGrid.OffsetToCube(new OffsetCoord(hex.column, hex.row));
			return new Vector2Int(cube.q - battlefieldOrigin.x, cube.r - battlefieldOrigin.y);
		}

		/// <summary>Whether units can stand on a hex: on the stage, and walkable on its battlefield when it shows one.</summary>
		public bool Walkable(BoardHex hex)
		{
			if (!Contains(hex))
			{
				return false;
			}
			return Battlefield?.Layout == null || Battlefield.Layout.Find(BattlefieldHexOf(hex))?.walkable != false;
		}

		private void ClearRocks()
		{
			foreach (StageRock rock in rocks.Values.Where(r => r != null))
			{
				Gone(rock.gameObject);
			}
			rocks.Clear();
		}

		private static void Gone(UnityEngine.Object thing)
		{
			if (thing == null)
			{
				return;
			}
			if (Application.isPlaying)
			{
				Destroy(thing);
			}
			else
			{
				DestroyImmediate(thing);
			}
		}

		/// <summary>The content the stage's units come from.</summary>
		public StudioContent Content { get; private set; }

		/// <summary>The texture the stage is drawn into each frame.</summary>
		public RenderTexture Texture { get; private set; }

		/// <summary>The scene the stage lives in, made at runtime.</summary>
		public Scene Scene { get; private set; }

		/// <summary>The board the tiles are laid out on (the rules' board).</summary>
		public HexBoard Board { get; private set; }

		/// <summary>The units standing on the stage.</summary>
		public IReadOnlyList<StageActor> Actors => actors;

		/// <summary>How long drawing the stage took last frame, in milliseconds.</summary>
		public double LastRenderMs { get; private set; }

		/// <summary>The area of the drawing's plane the camera shows.</summary>
		public Rect Framed => framed;

		/// <summary>How fast a cast plays (1: the game's speed).</summary>
		public float CastSpeed = 1f;

		/// <summary>Whether the effects shown on it play their own sounds as the game's do (each part's sound group as it is made, a mod's stage shown later as it shows) through the fight box's sounds (FightSounds): the quick fight's stage; the other stages are silent.</summary>
		public bool EffectSounds;

		/// <summary>A stage drawn into a texture of this size, in a scene of its own, with the rules' board of tiles, its units from this content (the game's bundles are loaded when they aren't).</summary>
		public static StudioStage Create(StudioContent content, int width, int height)
		{
			GameBundles.Ensure();
			Scene scene = SceneManager.CreateScene("Studio stage " + Guid.NewGuid().ToString("N"));
			GameObject root = new GameObject("Studio stage");
			SceneManager.MoveGameObjectToScene(root, scene);
			StudioStage stage = root.AddComponent<StudioStage>();
			stage.Content = content ?? throw new ArgumentNullException(nameof(content));
			stage.Scene = scene;
			stage.Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
			{
				name = "Studio stage"
			};
			GameObject eye = new GameObject("Stage camera");
			eye.transform.SetParent(root.transform, false);
			stage.view = eye.AddComponent<Camera>();
			stage.view.enabled = false;
			stage.view.orthographic = true;
			stage.view.clearFlags = CameraClearFlags.SolidColor;
			stage.view.backgroundColor = Background;
			stage.view.nearClipPlane = 0.01f;
			stage.view.farClipPlane = 10000f;
			stage.view.cullingMask = ~(1 << StageBattlefield.Layer);
			stage.view.targetTexture = stage.Texture;
			stage.MakeBoard();
			stage.FrameAll();
			return stage;
		}

		private void MakeBoard()
		{
			Board = RulesBoard.Make();
			GameObject prefab = AssetBundleManager.LoadAsset<GameObject>("scenario", "Hexagon");
			if (prefab == null || prefab.GetComponent<HexGridItemComponent>() == null)
			{
				throw new InvalidOperationException("the scenario bundle has no Hexagon tile");
			}
			tilePrefab = prefab;
			Renderer tileLook = prefab.GetComponentInChildren<Renderer>(true);
			tileLayer = tileLook != null ? tileLook.sortingLayerID : 0;
			tileOrder = tileLook != null ? tileLook.sortingOrder : 0;
			pickedRing = StageRing.Make(transform, tileLayer, tileOrder);
			pointerRing = StageRing.Make(transform, tileLayer, tileOrder);
			LayTiles(Hexes());
		}

		/// <summary>The hexes of the board the stage lays tiles on, row by row: the rules' board's, or a battlefield's (ShowBattlefield).</summary>
		public IEnumerable<BoardHex> Hexes()
		{
			for (int row = FirstRow; row < FirstRow + Rows; row++)
			{
				for (int column = FirstColumn; column < FirstColumn + Columns; column++)
				{
					yield return new BoardHex(column, row);
				}
			}
		}

		/// <summary>Lays the game's hex tiles (or, while PlainPictures is on, plain hexes of the program's own) on these hexes, plain.</summary>
		private void LayTiles(IEnumerable<BoardHex> hexes)
		{
			if (PlainPictures.On)
			{
				MakePlainBoard(tilePrefab.GetComponentInChildren<Renderer>(true), hexes);
				return;
			}
			foreach (BoardHex hex in hexes)
			{
				GameObject made = Instantiate(tilePrefab, transform);
				made.name = "Hex " + hex;
				HexGridItemComponent tile = made.GetComponent<HexGridItemComponent>();
				tile.ForceState(Looks[StageTints.Plain]);
				tile.SetStatus(true);
				made.transform.position = NewLayerManager.GetLayeredPosition(Layer.LayerName.GRID, Center(hex), 0f);
				tiles[hex] = tile;
				tints[hex] = StageTints.Plain;
			}
		}

		/// <summary>The board as plain hexes of the program's own (PlainPictures), drawn where the game's tiles are, sized to the hexes' spacing on the drawing's plane, in the tiles' sorting layer and order (taken from the tile's renderer, which is never drawn).</summary>
		private void MakePlainBoard(Renderer like, IEnumerable<BoardHex> hexes)
		{
			float across = Mathf.Abs(Center(new BoardHex(1, 0)).x - Center(new BoardHex(0, 0)).x);
			float down = Mathf.Abs(Center(new BoardHex(0, 1)).y - Center(new BoardHex(0, 0)).y);
			Vector3 scale = new Vector3(across / PlainPictures.HexSize.x, down / 0.75f / PlainPictures.HexSize.y, 1f);
			foreach (BoardHex hex in hexes)
			{
				GameObject made = new GameObject("Plain hex " + hex);
				made.transform.SetParent(transform, false);
				SpriteRenderer tile = made.AddComponent<SpriteRenderer>();
				tile.sprite = PlainPictures.Hex();
				tile.color = PlainPictures.TintColor(StageTints.Plain, false);
				if (like != null)
				{
					tile.sortingLayerID = like.sortingLayerID;
					tile.sortingOrder = like.sortingOrder;
				}
				made.transform.position = NewLayerManager.GetLayeredPosition(Layer.LayerName.GRID, Center(hex), 0f);
				made.transform.localScale = scale;
				plainTiles[hex] = tile;
				tints[hex] = StageTints.Plain;
			}
		}

		/// <summary>The centre of a hex on the drawing's plane.</summary>
		public Vector2 Center(BoardHex hex)
		{
			return Board.GetHexItem(new OffsetCoord(hex.column, hex.row)).data.position;
		}

		/// <summary>Adds a unit of the content by id on a hex, facing right or left, standing, whether the stage shows now or is hidden (its view is made awake, then put on the stage); false with a problem code (StageProblems) when it can't, nothing of it left behind.</summary>
		public bool TryAdd(string unitId, BoardHex hex, bool facingLeft, out StageActor actor, out string problem)
		{
			actor = null;
			if (!Contains(hex))
			{
				problem = StageProblems.OffTheBoard;
				return false;
			}
			if (ActorAt(hex) != null)
			{
				problem = StageProblems.Taken;
				return false;
			}
			using (Content.Use())
			{
				if (!UnityDefinitionsParser.instance.Definitions.TryGetValue(unitId ?? "", out UnitDefinition definition))
				{
					problem = StageProblems.UnknownUnit;
					return false;
				}
				UnitDefinition drawn = definition;
				string body = BodyOf(definition, out ICollection<string> flipbookOwn);
				if (PlainPictures.On && body == UnitBodies.GameRig && UnityDefinitionsParser.instance.Definitions.TryGetValue(PlainPictures.StandInFor(definition) ?? "", out UnitDefinition standIn))
				{
					drawn = standIn;
					body = BodyOf(standIn, out flipbookOwn);
				}
				GameObject prefab = string.IsNullOrEmpty(drawn.kind) ? null : UnitViewManager.FindPrefab(drawn.kind);
				if (prefab == null)
				{
					problem = StageProblems.NoModel;
					return false;
				}
				GameObject made = Instantiate(prefab);
				StageLooks.NoTurnTicks(made);
				made.name = "Actor " + unitId;
				try
				{
					UnitViewManager.UseModRig(made, drawn.metaExo);
					DrawShader(made, drawn);
					actor = made.AddComponent<StageActor>();
					actor.Setup(unitId, definition, Content.Version, hex, Center(hex), facingLeft, body, flipbookOwn);
					made.transform.SetParent(transform, true);
					actor.Kind = drawn.kind;
					if (standings.TryGetValue(StandingKey(unitId, body, drawn.kind), out Rect standing))
					{
						actor.KnowStanding(standing);
					}
				}
				catch (Exception exception)
				{
					UnityEngine.Debug.LogWarning("STUDIO_STAGE " + unitId + " (" + drawn.kind + ", " + body + ") can't be set up: " + exception);
					DestroyImmediate(made);
					actor = null;
					problem = StageProblems.BrokenView;
					return false;
				}
			}
			actors.Add(actor);
			problem = null;
			return true;
		}

		/// <summary>Draws a unit's shader preset on its view as the fight does (ShaderPresets, from the game's own bundle); a preset that can't be drawn here is noted and the view drawn as the game's.</summary>
		private static void DrawShader(GameObject view, UnitDefinition definition)
		{
			if (definition?.ShaderPreset == null)
			{
				return;
			}
			try
			{
				Ironhide.Legends.View.Game.ShaderPresets.ApplyToUnitView(view, definition.ShaderPreset);
			}
			catch (Exception exception)
			{
				UnityEngine.Debug.LogWarning("STUDIO_STAGE the shader preset of " + definition.kind + " can't be drawn: " + exception.Message);
			}
		}

		/// <summary>Adds a unit of the content by id on a hex, facing right or left, standing; throws ArgumentException with the problem's code when it can't.</summary>
		public StageActor Add(string unitId, BoardHex hex, bool facingLeft)
		{
			if (!TryAdd(unitId, hex, facingLeft, out StageActor actor, out string problem))
			{
				throw new ArgumentException(problem + ": " + unitId + " at " + hex);
			}
			return actor;
		}

		private readonly Dictionary<string, Rect> standings = new Dictionary<string, Rect>(StringComparer.Ordinal);

		/// <summary>What the standing figures an actor taken off left are kept under: its unit, its body and its view.</summary>
		private static string StandingKey(string unitId, string body, string kind)
		{
			return unitId + "|" + body + "|" + kind;
		}

		/// <summary>Takes an actor off the stage (its standing figure kept for an actor of the same unit and body made again: StageActor.KnowStanding).</summary>
		public void Remove(StageActor actor)
		{
			if (actor != null)
			{
				StopSlide(actor);
				homes.Remove(actor);
				if (actor.KnowsStanding)
				{
					standings[StandingKey(actor.Unit, actor.Body, actor.Kind)] = actor.Standing;
				}
			}
			if (actor != null && bars.TryGetValue(actor, out StageBar bar))
			{
				bars.Remove(actor);
				if (bar != null)
				{
					Destroy(bar.gameObject);
				}
			}
			if (actor != null && actors.Remove(actor))
			{
				Destroy(actor.gameObject);
			}
		}

		/// <summary>The health bar over an actor, made when it has none (a cast played back shows them; StandAll and the next Play take them away).</summary>
		public StageBar BarOf(StageActor actor)
		{
			if (actor == null)
			{
				return null;
			}
			if (bars.TryGetValue(actor, out StageBar bar) && bar != null)
			{
				return bar;
			}
			bar = StageBar.Make(transform, actor);
			bars[actor] = bar;
			return bar;
		}

		/// <summary>The health bars shown now, by actor.</summary>
		public IReadOnlyDictionary<StageActor, StageBar> Bars => bars;

		/// <summary>Takes every health bar away.</summary>
		public void ClearBars()
		{
			foreach (StageBar bar in bars.Values)
			{
				if (bar != null)
				{
					Destroy(bar.gameObject);
				}
			}
			bars.Clear();
		}

		/// <summary>Takes away the numbers and words still floating (StageNumber), so a cast cut short leaves none over the next one.</summary>
		public void ClearNumbers()
		{
			foreach (StageNumber number in GetComponentsInChildren<StageNumber>(true))
			{
				Destroy(number.gameObject);
			}
		}

		/// <summary>Takes away the effects and projectiles still showing (StageLooks).</summary>
		public void ClearLooks()
		{
			foreach (StageLook look in GetComponentsInChildren<StageLook>(true))
			{
				look.Stop();
			}
			foreach (StageShot shot in GetComponentsInChildren<StageShot>(true))
			{
				Destroy(shot.gameObject);
			}
		}

		/// <summary>Takes every actor off the stage.</summary>
		public void Clear()
		{
			foreach (StageActor actor in actors.ToList())
			{
				Remove(actor);
			}
		}

		/// <summary>Makes an actor again from the content as read now (its definition, rig or flipbook read again after a reload), on the same hex, facing the same way, standing; null when the content no longer has it.</summary>
		public StageActor Refresh(StageActor actor)
		{
			string unit = actor.Unit;
			BoardHex hex = homes.TryGetValue(actor, out BoardHex home) ? home : actor.Hex;
			bool left = actor.FacingLeft;
			int index = actors.IndexOf(actor);
			Remove(actor);
			if (!TryAdd(unit, hex, left, out StageActor again, out string _))
			{
				return null;
			}
			if (index >= 0 && index < actors.Count)
			{
				actors.Remove(again);
				actors.Insert(index, again);
			}
			return again;
		}

		/// <summary>Makes again every actor made from an older read of the content (after StudioContent.Reload); returns how many.</summary>
		public int RefreshStale()
		{
			List<StageActor> stale = actors.Where(a => a.ContentVersion != Content.Version).ToList();
			foreach (StageActor actor in stale)
			{
				Refresh(actor);
			}
			return stale.Count;
		}

		/// <summary>Moves an actor to another hex, its health bar with it; false when it is off the board or taken.</summary>
		public bool Move(StageActor actor, BoardHex hex)
		{
			if (!Contains(hex) || (ActorAt(hex) != null && ActorAt(hex) != actor))
			{
				return false;
			}
			actor.MoveTo(hex, Center(hex));
			if (bars.TryGetValue(actor, out StageBar bar) && bar != null)
			{
				bar.Place();
			}
			return true;
		}

		/// <summary>The actor standing on a hex, or null.</summary>
		public StageActor ActorAt(BoardHex hex)
		{
			return actors.FirstOrDefault(a => a.Hex == hex);
		}

		/// <summary>The first actor of a unit id, or null.</summary>
		public StageActor Actor(string unitId)
		{
			return actors.FirstOrDefault(a => a.Unit == unitId);
		}

		/// <summary>Stands every actor up again (the dead too) on the hex it stood on before a cast moved it, facing as they were, the health bars and effects a cast left taken away.</summary>
		public void StandAll()
		{
			ClearBars();
			ClearLooks();
			foreach (KeyValuePair<StageActor, BoardHex> home in homes.ToList())
			{
				StopSlide(home.Key);
				if (home.Key != null)
				{
					home.Key.MoveTo(home.Value, Center(home.Value));
				}
			}
			homes.Clear();
			foreach (StageActor actor in actors)
			{
				actor.Play(StageActor.Idle);
			}
		}

		/// <summary>Slides an actor to another hex over some seconds (a push, a pull or a walk played back), its health bar with it; the hex it stood on before a cast first moved it is kept, so StandAll puts it back.</summary>
		public void Slide(StageActor actor, BoardHex hex, float seconds)
		{
			if (actor == null)
			{
				return;
			}
			if (!homes.ContainsKey(actor))
			{
				homes[actor] = actor.Hex;
			}
			StopSlide(actor);
			slides[actor] = StartCoroutine(Sliding(actor, hex, Mathf.Max(0.01f, seconds)));
		}

		/// <summary>Whether a cast moved an actor off the hex it stood on (StandAll puts it back), and that hex.</summary>
		public bool MovedFrom(StageActor actor, out BoardHex home)
		{
			return homes.TryGetValue(actor, out home);
		}

		private IEnumerator Sliding(StageActor actor, BoardHex hex, float seconds)
		{
			Vector2 from = actor.Spot;
			Vector2 to = Center(hex);
			float started = Time.time;
			while (actor != null && Time.time - started < seconds)
			{
				actor.MoveTo(hex, Vector2.Lerp(from, to, (Time.time - started) / seconds));
				PlaceBar(actor);
				yield return null;
			}
			if (actor != null)
			{
				actor.MoveTo(hex, to);
				PlaceBar(actor);
				slides.Remove(actor);
			}
		}

		private void StopSlide(StageActor actor)
		{
			if (slides.TryGetValue(actor, out Coroutine running))
			{
				if (running != null)
				{
					StopCoroutine(running);
				}
				slides.Remove(actor);
			}
		}

		private void PlaceBar(StageActor actor)
		{
			if (bars.TryGetValue(actor, out StageBar bar) && bar != null)
			{
				bar.Place();
			}
		}

		/// <summary>Tints hexes for an ability: its reach, its area over it, its target and its caster's hex over those (the helping looks for one that helps); every other hex plain (the board's dim look, so the tints stand out).</summary>
		public void Highlight(IEnumerable<BoardHex> range, IEnumerable<BoardHex> area, BoardHex? target, bool helps = false, BoardHex? caster = null)
		{
			Highlight(range, area, target, helps, caster, null);
		}

		/// <summary>Tints hexes for an ability as Highlight does, and the hex it was aimed at but can't reach in its own look (unreachable, over the reach), the game's tile tinted the theme's error colour so it reads as out of reach, never as one more lit hex; the marks set (SetMarks) are drawn over these.</summary>
		public void Highlight(IEnumerable<BoardHex> range, IEnumerable<BoardHex> area, BoardHex? target, bool helps, BoardHex? caster, BoardHex? unreachable)
		{
			Dictionary<BoardHex, string> wanted = tints.Keys.ToDictionary(h => h, h => StageTints.Plain);
			foreach (BoardHex hex in range ?? Enumerable.Empty<BoardHex>())
			{
				if (wanted.ContainsKey(hex))
				{
					wanted[hex] = StageTints.Range;
				}
			}
			foreach (BoardHex hex in area ?? Enumerable.Empty<BoardHex>())
			{
				if (wanted.ContainsKey(hex))
				{
					wanted[hex] = StageTints.Area;
				}
			}
			if (target.HasValue && wanted.ContainsKey(target.Value))
			{
				wanted[target.Value] = StageTints.Target;
			}
			if (unreachable.HasValue && wanted.ContainsKey(unreachable.Value))
			{
				wanted[unreachable.Value] = StageTints.Unreachable;
			}
			if (caster.HasValue && wanted.ContainsKey(caster.Value))
			{
				wanted[caster.Value] = StageTints.Caster;
			}
			baseTints.Clear();
			foreach (KeyValuePair<BoardHex, string> tint in wanted)
			{
				baseTints[tint.Key] = tint.Value;
			}
			baseHelps = helps;
			ApplyTints();
		}

		/// <summary>Marks drawn over the tints (a hex a unit picked up would go to, or can't; StageTints.MoveTo and NoMove), until set again (none: an empty set or null).</summary>
		public void SetMarks(IDictionary<BoardHex, string> wanted)
		{
			Dictionary<BoardHex, string> next = (wanted ?? new Dictionary<BoardHex, string>()).Where(m => tints.ContainsKey(m.Key)).ToDictionary(m => m.Key, m => m.Value);
			if (next.Count == marks.Count && next.All(m => marks.TryGetValue(m.Key, out string had) && had == m.Value))
			{
				return;
			}
			marks.Clear();
			foreach (KeyValuePair<BoardHex, string> mark in next)
			{
				marks[mark.Key] = mark.Value;
			}
			ApplyTints();
		}

		/// <summary>The marks drawn over the tints now.</summary>
		public IReadOnlyDictionary<BoardHex, string> Marks => marks;

		/// <summary>Draws a walk on the board as the game draws one while it is aimed (TargetInteractionViewHex: each hex stepped a tube joining the hexes before and after it, the hex it ends on the walk-to mark, the hexes past the walk left in the out-of-reach look), over the tints and under the marks, its start left to the caster's tint; until drawn again or cleared (null or an empty walk: none).</summary>
		public void ShowPath(BoardHex from, IList<BoardHex> steps, IList<BoardHex> beyond = null)
		{
			Dictionary<BoardHex, (string, HexGridItemComponentState)> next = new Dictionary<BoardHex, (string, HexGridItemComponentState)>();
			List<BoardHex> walked = new List<BoardHex> { from };
			walked.AddRange(steps ?? new List<BoardHex>());
			List<BoardHex> past = (beyond ?? new List<BoardHex>()).ToList();
			if (past.Count > 0)
			{
				List<BoardHex> line = new List<BoardHex> { walked[walked.Count - 1] };
				line.AddRange(past);
				for (int i = 1; i < line.Count; i++)
				{
					next[line[i]] = (StageTints.PathBeyond, WalkLook(line, i, true, Center));
				}
			}
			for (int i = 1; i < walked.Count; i++)
			{
				HexGridItemComponentState look = i == walked.Count - 1 ? HexGridItemComponentState.SHORT_WALK_TO : WalkLook(walked, i, false, Center);
				next[walked[i]] = (i == walked.Count - 1 ? StageTints.PathEnd : StageTints.Path, look);
			}
			next.Remove(from);
			if (next.Count == path.Count && next.All(p => path.TryGetValue(p.Key, out (string tint, HexGridItemComponentState look) had) && had.Equals(p.Value)))
			{
				return;
			}
			path.Clear();
			foreach (KeyValuePair<BoardHex, (string, HexGridItemComponentState)> step in next.Where(p => tints.ContainsKey(p.Key)))
			{
				path[step.Key] = step.Value;
			}
			ApplyTints();
		}

		/// <summary>Takes the walk drawn (ShowPath) off the board.</summary>
		public void ClearPath()
		{
			if (path.Count == 0)
			{
				return;
			}
			path.Clear();
			ApplyTints();
		}

		/// <summary>The walk drawn now (ShowPath): each hex's tint (StageTints.Path, PathEnd, PathBeyond).</summary>
		public IReadOnlyDictionary<BoardHex, string> PathShown => path.ToDictionary(p => p.Key, p => p.Value.tint);

		/// <summary>The game's tile look for a hex of a walk (a line of hexes, laid out where center puts each) joining the hexes before and after it: a straight or bent walk tube named by the sides it joins (the game's WALK_ looks: left, upper left, upper right, right, lower right, lower left as bits), the walk-to mark when it joins fewer or a bend the game has no tube for; the out-of-reach ones when invalid.</summary>
		public static HexGridItemComponentState WalkLook(IList<BoardHex> line, int at, bool invalid, Func<BoardHex, Vector2> center)
		{
			int sides = 0;
			if (at > 0)
			{
				sides |= Side(line[at], line[at - 1], center);
			}
			if (at < line.Count - 1)
			{
				sides |= Side(line[at], line[at + 1], center);
			}
			string name = (invalid ? "INVALID_WALK_" : "WALK_") + Convert.ToString(sides, 2).PadLeft(6, '0');
			if (sides != 0 && (sides & (sides - 1)) != 0 && Enum.TryParse(name, out HexGridItemComponentState look))
			{
				return look;
			}
			return invalid ? HexGridItemComponentState.INVALID_WALK_TARGET : HexGridItemComponentState.SHORT_WALK_TO;
		}

		/// <summary>The side of a hex a neighbour is on, as the game's walk tubes name it: 1 upper left, 2 upper right (the row before), 4 right, 32 left (the same row), 8 lower right, 16 lower left (the row after); 0 for a hex that isn't next to it.</summary>
		private static int Side(BoardHex at, BoardHex next, Func<BoardHex, Vector2> center)
		{
			if (Math.Abs(next.row - at.row) > 1 || Math.Abs(next.column - at.column) > 1 || next == at)
			{
				return 0;
			}
			if (next.row == at.row)
			{
				return next.column > at.column ? 4 : 32;
			}
			bool left = center(next).x < center(at).x;
			return next.row < at.row ? (left ? 1 : 2) : (left ? 16 : 8);
		}

		private void ApplyTints()
		{
			Dictionary<string, HexGridItemComponentState> looks = baseHelps ? HelpLooks : Looks;
			foreach (BoardHex hex in tints.Keys.ToList())
			{
				string under = baseTints.TryGetValue(hex, out string tinted) ? tinted : StageTints.Plain;
				bool walked = path.TryGetValue(hex, out (string tint, HexGridItemComponentState look) step) && under != StageTints.Caster;
				string tint = marks.TryGetValue(hex, out string mark) ? mark : walked ? step.tint : under;
				if (plainTiles.TryGetValue(hex, out SpriteRenderer plain))
				{
					plain.color = PlainPictures.TintColor(tint, baseHelps);
				}
				else
				{
					tiles[hex].ForceState(walked && tint == step.tint ? step.look : looks[tint]);
					if (tint == StageTints.Unreachable || tint == StageTints.NoMove)
					{
						tiles[hex].SetColor(StudioTheme.Current.ColorOf("error"));
					}
				}
				tints[hex] = tint;
			}
		}

		/// <summary>Tints a cast's reach, area, target and caster from its record.</summary>
		public void Highlight(CastRecord record)
		{
			UnitRecord caster = record.Caster;
			Highlight(record.range, record.area, record.aimed ? record.target : (BoardHex?)null, record.positive, caster != null ? caster.hex : (BoardHex?)null);
		}

		/// <summary>Makes every hex plain again.</summary>
		public void ClearHighlights()
		{
			Highlight(null, null, null);
		}

		/// <summary>How a hex is tinted now (StageTints).</summary>
		public string TintOf(BoardHex hex)
		{
			return tints.TryGetValue(hex, out string tint) ? tint : StageTints.Plain;
		}

		/// <summary>The hex and the actor under a point of the stage's texture, given from 0 to 1 across and up it (as a click on the picture showing it: ViewportPoint): of those drawn there, one whose standing figure is under it first, then the front-most, then of those as far in front (side by side on a row) the one whose figure's middle is nearest, so a point on an orc's body beside Bravebark's wide figure picks the orc (B8-05).</summary>
		public StagePick Pick(Vector2 viewport)
		{
			Vector2 point = view.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, 10f));
			StagePick pick = new StagePick { point = point };
			HexGridItem<GameHexGridItemData> hex = Board.PointToHexItem(point);
			if (hex != null)
			{
				pick.onBoard = true;
				pick.hex = new BoardHex(hex.offsetCoord.col, hex.offsetCoord.row);
			}
			pick.actor = actors.Where(a => Contains(a.Drawn(), point)).OrderBy(a => Contains(a.Figure(), point) ? 0 : 1).ThenBy(a => Mathf.Round(a.transform.position.z * 1000f)).ThenBy(a => Mathf.Abs(a.Figure().center.x - point.x)).FirstOrDefault();
			pick.rock = rocks.Values.FirstOrDefault(r => r != null && Contains(r.Drawn(), point)) ?? (pick.onBoard && rocks.TryGetValue(pick.hex, out StageRock on) ? on : null);
			return pick;
		}

		/// <summary>The rocks standing on the stage, by hex.</summary>
		public IReadOnlyDictionary<BoardHex, StageRock> Rocks => rocks;

		/// <summary>Puts rocks on these hexes and takes the others away (StageRock).</summary>
		public void ShowRocks(IEnumerable<BoardHex> hexes)
		{
			HashSet<BoardHex> wanted = new HashSet<BoardHex>((hexes ?? Enumerable.Empty<BoardHex>()).Where(Contains));
			foreach (BoardHex gone in rocks.Keys.Where(h => !wanted.Contains(h)).ToList())
			{
				if (rocks[gone] != null)
				{
					Destroy(rocks[gone].gameObject);
				}
				rocks.Remove(gone);
			}
			foreach (BoardHex hex in wanted)
			{
				if (!rocks.ContainsKey(hex))
				{
					rocks[hex] = StageRock.Make(transform, hex, Center(hex), tileLayer, tileOrder);
				}
				else
				{
					rocks[hex].Place(hex, Center(hex));
				}
			}
		}

		/// <summary>Rings a unit picked to move (pulsing, in the theme's accent) and the one the pointer is over (fainter); null: no ring.</summary>
		public void Ring(StageActor picked, StageActor pointer)
		{
			Color accent = Color.Lerp(StudioTheme.Current.ColorOf("accent"), Color.white, 0.25f);
			pickedRing?.Show(picked, accent, true);
			Color faint = Color.Lerp(accent, Color.white, 0.4f);
			faint.a = 0.55f;
			pointerRing?.Show(pointer != null && pointer != picked ? pointer : null, faint, false);
		}

		private readonly List<StageRing> sideRings = new List<StageRing>();

		/// <summary>A faint ring round each of these units' feet in its side's colour (the caster's side the theme's ok green, the other its area red), so sides tell apart at a glance; the others' rings taken away.</summary>
		public void SideRings(IEnumerable<(StageActor actor, bool ally)> units)
		{
			List<(StageActor actor, bool ally)> wanted = (units ?? Enumerable.Empty<(StageActor, bool)>()).Where(u => u.actor != null).ToList();
			while (sideRings.Count < wanted.Count)
			{
				sideRings.Add(StageRing.Make(transform, tileLayer, tileOrder, true));
			}
			for (int i = 0; i < sideRings.Count; i++)
			{
				if (i >= wanted.Count)
				{
					sideRings[i].Show(null, Color.clear, false);
					continue;
				}
				Color color = StudioTheme.Current.ColorOf(wanted[i].ally ? "ok" : "area");
				color.a = 0.7f;
				sideRings[i].Show(wanted[i].actor, color, false);
			}
		}

		/// <summary>The units ringed in their side's colour, with whether each is on the caster's side.</summary>
		public IEnumerable<(StageActor actor, Color color)> SideRinged => sideRings.Where(r => r.gameObject.activeSelf && r.Over != null).Select(r => (r.Over, r.Color));

		/// <summary>The unit ringed as picked, or null.</summary>
		public StageActor Ringed => pickedRing != null && pickedRing.gameObject.activeSelf ? pickedRing.Over : null;

		/// <summary>The unit ringed as the pointer's, or null.</summary>
		public StageActor PointerRinged => pointerRing != null && pointerRing.gameObject.activeSelf ? pointerRing.Over : null;

		/// <summary>Where a unit's number badge goes for a unit standing at a point (its hex's middle): inside its own hex, low on its left, so a unit standing on the hex below doesn't seem to wear it (world units; the badge is centred there).</summary>
		public static Vector2 BadgeSpot(Vector2 standing)
		{
			return standing + new Vector2(-0.3f * Mathf.Abs(RulesBoard.HexSize.x), -0.2f * Mathf.Abs(RulesBoard.HexSize.y));
		}

		/// <summary>Where a point of the drawing's plane falls on the stage's texture, from 0 to 1 across and up it.</summary>
		public Vector2 ViewportOf(Vector2 point)
		{
			return view.WorldToViewportPoint(new Vector3(point.x, point.y, 0f));
		}

		/// <summary>A screen point (a click) on a picture showing the stage's texture whole (its rect), as 0 to 1 across and up the texture, or null when it falls outside it.</summary>
		public static Vector2? ViewportPoint(RectTransform picture, Vector2 screenPoint, Camera eventCamera)
		{
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(picture, screenPoint, eventCamera, out Vector2 local))
			{
				return null;
			}
			Rect rect = picture.rect;
			Vector2 viewport = new Vector2((local.x - rect.xMin) / rect.width, (local.y - rect.yMin) / rect.height);
			return viewport.x < 0f || viewport.y < 0f || viewport.x > 1f || viewport.y > 1f ? (Vector2?)null : viewport;
		}

		private static bool Contains(Bounds bounds, Vector2 point)
		{
			return point.x >= bounds.min.x && point.x <= bounds.max.x && point.y >= bounds.min.y && point.y <= bounds.max.y;
		}

		/// <summary>What a screen lays over an actor's head on the stage's picture (the encounter view's name over a unit picked or pointed at), as the highest point it covers on the drawing's plane, or null when nothing is over that actor; words floated over the actor start clear of it.</summary>
		public Func<StageActor, float?> Overhead;

		/// <summary>The highest point on the drawing's plane of what the stage draws over an actor's head: its health bar with its statuses when it has one, else where such a bar would reach (StageBar.RoomOver, which also leaves room for statuses' icons), so what is laid over it (a name) starts clear of the bar whenever one shows, and stays put while bars and statuses come and go.</summary>
		public float HeadTop(StageActor actor)
		{
			float top = StageBar.RoomOver(actor);
			return bars.TryGetValue(actor, out StageBar bar) && bar != null ? Mathf.Max(top, bar.Top) : top;
		}

		/// <summary>How tall the words floated over an actor are (Float), in units of the drawing's plane: a share of its figure's height, never under 0.3.</summary>
		public float FloatHeight(StageActor actor)
		{
			return Mathf.Max(0.3f, actor.Figure().size.y * 0.22f);
		}

		/// <summary>Whether words floated over an actor clear of a line of the drawing's plane (what is laid over its head) start whole inside what the stage shows, under its top margin (StageNumber's), so nothing laid there would hide them.</summary>
		public bool WordsFitOver(StageActor actor, float line)
		{
			float height = FloatHeight(actor);
			return StageNumber.ClearOf(line, height) + StageNumber.TopAbove(height) <= Framed.yMax - Framed.height * StageNumber.MarginShare;
		}

		/// <summary>The point of the drawing's plane at a point of the stage's texture, from 0 to 1 across and up it (ViewportOf's inverse).</summary>
		public Vector2 PointOf(Vector2 viewport)
		{
			return view.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, 10f));
		}

		/// <summary>Floats a number or a word up from over an actor's figure (StageActor.Figure), fading (StageNumber), starting clear of its health bar when it has one, drawn yet or not (StageNumber.ClearOf: its words' bottom over the bar's top and its icons; a hit in the first frames after a switch comes before the bar shows), and of what a screen lays over its head (Overhead: a name over it); one that would lie over another still showing (a hit's number and its stun at once, or a word over the unit beside it) starts a line above it, or waits for room when there is none inside the stage (Unstack), so words never lie on each other.</summary>
		public StageNumber Float(StageActor actor, string text, Color color)
		{
			Bounds drawn = actor.Figure();
			float height = FloatHeight(actor);
			float from = drawn.max.y - drawn.size.y * 0.1f;
			if (bars.TryGetValue(actor, out StageBar bar) && bar != null)
			{
				from = Mathf.Max(from, StageNumber.ClearOf(bar.Top, height));
			}
			float? over = Overhead?.Invoke(actor);
			if (over.HasValue)
			{
				from = Mathf.Max(from, StageNumber.ClearOf(over.Value, height));
			}
			StageNumber made = StageNumber.Make(transform, text, color, new Vector2(actor.Spot.x, from), height);
			made.Over = actor;
			Unstack(made);
			return made;
		}

		/// <summary>Lifts a number just floated on the stage a line above each one still showing it would lie on (lowest first: a hit's number and its stun at once, a status's word a moment after its hit's number, a word over the unit beside it); when there is no room for it inside the stage over them (it is kept inside, so it would lie on one), it waits hidden until there is (StageNumber.Waiting), as the game shows a unit's popups one after another, so words never lie on each other. Whether it shows now.</summary>
		public bool Unstack(StageNumber made)
		{
			List<StageNumber> others = GetComponentsInChildren<StageNumber>().Where(n => n != made && n.Showing).OrderBy(n => n.transform.position.y).ToList();
			foreach (StageNumber other in others)
			{
				if (Lies(made, other))
				{
					made.Lift(other.transform.position.y + other.LineHeight - made.transform.position.y);
				}
			}
			if (others.Any(other => Lies(made, other)))
			{
				made.Wait();
				return false;
			}
			return true;
		}

		/// <summary>Whether a number's words lie on another's where each is now: across each other, and within each other's line.</summary>
		public static bool Lies(StageNumber made, StageNumber other)
		{
			Vector3 at = made.transform.position;
			Vector3 there = other.transform.position;
			bool across = Mathf.Abs(there.x - at.x) < made.Width / 2f + other.Width / 2f;
			bool down = there.y + other.LineHeight > at.y + 0.001f && there.y < at.y + made.LineHeight - 0.001f;
			return across && down;
		}

		/// <summary>Plays a cast from its Rules record (StageCast; the bars, looks and numbers of one before taken away): its reach and area tinted, the caster's animation (standing in when its body lacks it), each hit's reaction and number at the hit's time, misses and deaths; the tints and poses as they were after; held at until (seconds after the ability was used) when given, Step's way.</summary>
		public StageCast Play(CastRecord record, float until = -1f)
		{
			ClearBars();
			ClearLooks();
			ClearNumbers();
			StageCast cast = new StageCast(this, record) { Until = until };
			StartCoroutine(cast.Run());
			return cast;
		}

		/// <summary>What the actors and the hexes they stand on draw, together.</summary>
		public Bounds ActorsBounds(float hexMargin = 1.2f)
		{
			if (actors.Count == 0)
			{
				return Contents();
			}
			Vector2 hex = new Vector2(Mathf.Abs(RulesBoard.HexSize.x), Mathf.Abs(RulesBoard.HexSize.y) * hexMargin);
			Bounds bounds = actors[0].Drawn();
			foreach (StageActor actor in actors)
			{
				bounds.Encapsulate(actor.Drawn());
				bounds.Encapsulate(actor.Spot - hex);
				bounds.Encapsulate(actor.Spot + hex);
			}
			return bounds;
		}

		/// <summary>What the tiles and actors draw, together.</summary>
		public Bounds Contents()
		{
			Renderer[] drawn = tiles.Values.Select(t => t.gameObject).Concat(plainTiles.Values.Select(t => t.gameObject)).Concat(actors.Select(a => a.gameObject)).SelectMany(o => o.GetComponentsInChildren<Renderer>()).Where(r => r.enabled && r.bounds.size.sqrMagnitude > 0f).ToArray();
			if (drawn.Length == 0)
			{
				return new Bounds(Vector3.zero, Vector3.one);
			}
			Bounds bounds = drawn[0].bounds;
			foreach (Renderer renderer in drawn.Skip(1))
			{
				bounds.Encapsulate(renderer.bounds);
			}
			return bounds;
		}

		/// <summary>Frames the camera on the actors and the hexes round them, with a margin, keeping the texture's shape.</summary>
		public void FrameActors(float margin = 0.1f)
		{
			Bounds bounds = ActorsBounds();
			FrameArea(Fit(new Rect(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y), margin, (float)Texture.width / Texture.height));
		}

		/// <summary>Frames the camera on some hexes (an ability's reach, a caster and its target) and what the actors standing on them draw, with a margin, keeping the texture's shape; below is how far under a hex's centre the frame reaches (in hex heights), headroom how much of an actor's height is kept clear over its head (for the numbers floating up).</summary>
		public void FrameHexes(IEnumerable<BoardHex> hexes, float margin = 0.06f, float below = 1.2f, float headroom = 0.45f)
		{
			List<BoardHex> shown = (hexes ?? Enumerable.Empty<BoardHex>()).Where(Contains).Distinct().ToList();
			if (shown.Count == 0)
			{
				FrameActors(margin);
				return;
			}
			Vector2 half = new Vector2(Mathf.Abs(RulesBoard.HexSize.x), Mathf.Abs(RulesBoard.HexSize.y) * 1.2f);
			Vector2 low = new Vector2(half.x, Mathf.Abs(RulesBoard.HexSize.y) * below);
			Bounds bounds = new Bounds(Center(shown[0]), Vector3.zero);
			foreach (BoardHex hex in shown)
			{
				bounds.Encapsulate(Center(hex) - low);
				bounds.Encapsulate(Center(hex) + half);
				StageActor actor = ActorAt(hex);
				if (actor != null)
				{
					Bounds drawn = actor.Drawn();
					bounds.Encapsulate(drawn);
					bounds.Encapsulate(new Vector3(drawn.center.x, drawn.max.y + drawn.size.y * headroom, 0f));
				}
			}
			FrameArea(Fit(new Rect(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y), margin, (float)Texture.width / Texture.height));
		}

		/// <summary>Frames the camera on a fight's ground (some hexes, a margin, room under them and over the units' heads, as FrameHexes) at the texture's shape, each unit counted by its figure (StageActor.Figure: an effect or an attack's wide frame left out); where that frame would be wider than the board (a wide panel: empty bands beside the board), it is cut to the board's width and the ground's rows give way at its top and bottom, the units always kept in sight (each unit's hex, its figure and the room over its head).</summary>
		public void FrameGround(IEnumerable<BoardHex> ground, float margin = 0.02f, float below = 0.7f, float headroom = 0.15f)
		{
			List<BoardHex> shown = (ground ?? Enumerable.Empty<BoardHex>()).Where(Contains).Distinct().ToList();
			if (shown.Count == 0)
			{
				FrameActors(margin);
				return;
			}
			float aspect = (float)Texture.width / Texture.height;
			Vector2 half = new Vector2(Mathf.Abs(RulesBoard.HexSize.x), Mathf.Abs(RulesBoard.HexSize.y) * 1.2f);
			Vector2 low = new Vector2(half.x, Mathf.Abs(RulesBoard.HexSize.y) * below);
			Bounds all = new Bounds(Center(shown[0]), Vector3.zero);
			Bounds units = new Bounds();
			bool anyUnit = false;
			foreach (BoardHex hex in shown)
			{
				all.Encapsulate(Center(hex) - low);
				all.Encapsulate(Center(hex) + half);
				StageActor actor = ActorAt(hex);
				if (actor == null)
				{
					continue;
				}
				Bounds figure = actor.Figure();
				Bounds unit = new Bounds(Center(hex), Vector3.zero);
				unit.Encapsulate(Center(hex) - low);
				unit.Encapsulate(Center(hex) + half);
				unit.Encapsulate(figure);
				unit.Encapsulate(new Vector3(figure.center.x, figure.max.y + figure.size.y * headroom, 0f));
				all.Encapsulate(unit);
				units = anyUnit ? Encapsulated(units, unit) : unit;
				anyUnit = true;
			}
			Rect frame = Fit(new Rect(all.min.x, all.min.y, all.size.x, all.size.y), margin, aspect);
			Rect board = BoardBounds;
			if (frame.width > board.width && anyUnit)
			{
				Rect kept = Fit(new Rect(units.min.x, units.min.y, units.size.x, units.size.y), margin, aspect);
				float width = Mathf.Max(board.width, kept.width);
				float height = width / aspect;
				float x = width <= board.width ? Mathf.Clamp(frame.center.x, board.xMin + width / 2f, board.xMax - width / 2f) : kept.center.x;
				float y = Mathf.Clamp(frame.center.y, units.max.y - height / 2f, units.min.y + height / 2f);
				frame = new Rect(x - width / 2f, y - height / 2f, width, height);
			}
			FrameArea(frame);
		}

		private static Bounds Encapsulated(Bounds bounds, Bounds more)
		{
			bounds.Encapsulate(more);
			return bounds;
		}

		/// <summary>How opaque a unit is drawn while its figure covers the body of another unit standing behind it (Covers: a wide figure such as Bravebark beside its neighbours, a tall one in front of a small one), so both can be seen.</summary>
		public const float SeeThroughAlpha = 0.5f;

		/// <summary>How far up a unit's figure the point lies that a unit standing in front must cover to be drawn see-through (a share of the figure's height): over its feet, which any unit in front may cover, low enough that a figure reaching up to the middle surely covers it (no flicker as the units breathe).</summary>
		public const float HiddenAt = 0.35f;

		/// <summary>Whether an actor's figure covers the body (HiddenAt up its figure) of another of some actors standing behind it (on a higher row, drawn under it).</summary>
		public static bool Covers(StageActor front, IEnumerable<StageActor> others)
		{
			if (front == null || others == null)
			{
				return false;
			}
			Bounds figure = front.Figure();
			float y = front.transform.position.y;
			foreach (StageActor other in others)
			{
				if (other == null || other == front || other.transform.position.y <= y + 0.01f)
				{
					continue;
				}
				Bounds behind = other.Figure();
				Vector2 body = new Vector2(other.transform.position.x, behind.min.y + behind.size.y * HiddenAt);
				if (body.x >= figure.min.x && body.x <= figure.max.x && body.y >= figure.min.y && body.y <= figure.max.y)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>Draws see-through (SeeThroughAlpha) each of some actors whose figure covers the body of another of them standing behind it (Covers), the others whole; one kept whole always (the caster, the unit whose turn it is).</summary>
		public static void SeeThrough(IEnumerable<StageActor> actors, StageActor whole)
		{
			List<StageActor> list = (actors ?? Enumerable.Empty<StageActor>()).Where(a => a != null).ToList();
			foreach (StageActor actor in list)
			{
				actor.SeeThrough(actor != whole && !actor.Dead && Covers(actor, list) ? SeeThroughAlpha : 1f);
			}
		}

		/// <summary>Frames the camera on everything the stage draws, with a margin, keeping the texture's shape.</summary>
		public void FrameAll(float margin = 0.05f)
		{
			Bounds bounds = Contents();
			FrameArea(Fit(new Rect(bounds.min.x, bounds.min.y, bounds.size.x, bounds.size.y), margin, (float)Texture.width / Texture.height));
		}

		/// <summary>The part of the drawing's plane the tiles cover whole, edge to edge: from the outermost rows' and columns' hex centres inward, so a frame inside it shows no ragged board edge and nothing beyond the board.</summary>
		public Rect BoardArea
		{
			get
			{
				float left = float.MinValue;
				float right = float.MaxValue;
				for (int row = FirstRow; row < FirstRow + Rows; row++)
				{
					left = Mathf.Max(left, Center(new BoardHex(FirstColumn, row)).x);
					right = Mathf.Min(right, Center(new BoardHex(FirstColumn + Columns - 1, row)).x);
				}
				float top = Mathf.Min(Center(new BoardHex(FirstColumn, FirstRow)).y, Center(new BoardHex(FirstColumn, FirstRow + Rows - 1)).y);
				float bottom = top;
				for (int row = FirstRow; row < FirstRow + Rows; row++)
				{
					top = Mathf.Max(top, Center(new BoardHex(FirstColumn, row)).y);
					bottom = Mathf.Min(bottom, Center(new BoardHex(FirstColumn, row)).y);
				}
				return new Rect(left, bottom, right - left, top - bottom);
			}
		}

		/// <summary>Frames the camera inside the board (BoardArea), as tall as the board's rows allow (or as wide as its columns, for a texture wider than the board), centred on some hexes and what the actors standing on them draw as far as the board lets it, keeping the texture's shape; larger when they don't all fit in that (each by its figure: StageActor.Figure), so no unit is cut at the edge.</summary>
		public void FrameInsideBoard(IEnumerable<BoardHex> hexes)
		{
			Rect inner = BoardArea;
			float aspect = (float)Texture.width / Texture.height;
			List<BoardHex> shown = (hexes ?? Enumerable.Empty<BoardHex>()).Where(Contains).Distinct().ToList();
			Vector2 centre = inner.center;
			Bounds bounds = new Bounds(centre, Vector3.zero);
			if (shown.Count > 0)
			{
				bounds = new Bounds(Center(shown[0]), Vector3.zero);
				foreach (BoardHex hex in shown)
				{
					bounds.Encapsulate(Center(hex));
					StageActor actor = ActorAt(hex);
					if (actor != null)
					{
						bounds.Encapsulate(actor.Figure());
					}
				}
				centre = bounds.center;
			}
			float height = inner.height;
			float width = height * aspect;
			if (width > inner.width)
			{
				width = inner.width;
				height = width / aspect;
			}
			float margin = RulesBoard.Pitch.x * 0.3f;
			if (shown.Count > 0 && (bounds.size.x + margin * 2f > width || bounds.size.y * (1f + EncounterHeadroom) + margin > height))
			{
				width = Mathf.Max(width, bounds.size.x + margin * 2f, (bounds.size.y * (1f + EncounterHeadroom) + margin) * aspect);
				height = width / aspect;
				centre.y += bounds.size.y * EncounterHeadroom / 2f;
			}
			float x = width <= inner.width ? Mathf.Clamp(centre.x, inner.xMin + width / 2f, inner.xMax - width / 2f) : centre.x;
			float y = height <= inner.height ? Mathf.Clamp(centre.y, inner.yMin + height / 2f, inner.yMax - height / 2f) : centre.y;
			if (shown.Count > 0)
			{
				x = Mathf.Clamp(x, bounds.max.x + margin - width / 2f, bounds.min.x - margin + width / 2f);
				y = Mathf.Clamp(y, bounds.max.y + bounds.size.y * EncounterHeadroom - height / 2f, bounds.min.y + height / 2f);
			}
			FrameArea(new Rect(x - width / 2f, y - height / 2f, width, height));
		}

		/// <summary>What the board's tiles cover on the drawing's plane, edge to edge (whole hexes, from the outermost tiles' edges).</summary>
		public Rect BoardBounds
		{
			get
			{
				float halfWidth = RulesBoard.Pitch.x / 2f;
				float halfHeight = RulesBoard.HexHeight / 2f;
				float left = float.MaxValue;
				float right = float.MinValue;
				float top = float.MinValue;
				float bottom = float.MaxValue;
				for (int row = FirstRow; row < FirstRow + Rows; row++)
				{
					foreach (int column in new[] { FirstColumn, FirstColumn + Columns - 1 })
					{
						Vector2 centre = Center(new BoardHex(column, row));
						left = Mathf.Min(left, centre.x - halfWidth);
						right = Mathf.Max(right, centre.x + halfWidth);
						top = Mathf.Max(top, centre.y + halfHeight);
						bottom = Mathf.Min(bottom, centre.y - halfHeight);
					}
				}
				return new Rect(left, bottom, right - left, top - bottom);
			}
		}

		/// <summary>How much of a unit's height an encounter frame keeps clear over the heads of those on its top hexes (the numbers float up there).</summary>
		public const float EncounterHeadroom = 0.12f;

		/// <summary>Frames the camera for an encounter (EncounterFrame's frame for these hexes, sizes and margins; fill: the board covering the whole texture while the units allow it).</summary>
		public void FrameEncounter(IEnumerable<BoardHex> hexes, float hexPixels, float topPixels = 0f, float bottomPixels = 0f, bool keep = true, bool fill = false)
		{
			FrameArea(EncounterFrame(hexes, hexPixels, topPixels, bottomPixels, keep ? framed : (Rect?)null, fill));
		}

		/// <summary>The frame of an encounter: the hexes given (a hex on each side, their lower edge) and what the actors on them draw (with EncounterHeadroom over their heads) kept in sight between strips of the texture kept clear at its top and bottom (for what is laid over the picture), at a hex hexPixels wide on the texture when they fit at that size (EncounterStageView.HexPixels grows with the window's scale, so a larger window shows the same board larger, and a larger picture at the same scale more of it); smaller when they don't fit; never wider than the whole board (a texture larger than the board at that size shows the whole board as large as fits); inside the board where it can be. A frame kept from before (kept) is given back as it is when it is still that size, shows them all and lies where a new frame may (no band of nothing over the board that units no longer need, as after a unit's first frames drew it smaller than it was framed), so moving a unit inside it doesn't move the camera. With fill, the frame is never larger than the board covers at the texture's shape, unless the units need more, and the board's top rows may lie under the strip kept clear at the top (only the units are kept out of it), each unit counted by its figure (StageActor.Figure: an effect or a wide attack frame drawn on it left out) and never cut at the board's side edge, so the board fills the texture rather than lying in a band with empty room above and below it.</summary>
		public Rect EncounterFrame(IEnumerable<BoardHex> hexes, float hexPixels, float topPixels, float bottomPixels, Rect? kept, bool fill = false)
		{
			float hexWidth = RulesBoard.Pitch.x;
			float hexHeight = RulesBoard.HexHeight;
			Rect board = BoardBounds;
			List<BoardHex> shown = (hexes ?? Enumerable.Empty<BoardHex>()).Where(Contains).Distinct().ToList();
			Rect must = new Rect(board.center, Vector2.zero);
			bool first = true;
			foreach (BoardHex hex in shown)
			{
				Vector2 centre = Center(hex);
				Rect around = Rect.MinMaxRect(centre.x - hexWidth * 0.75f, centre.y - hexHeight * 0.58f, centre.x + hexWidth * 0.75f, centre.y + hexHeight * 0.6f);
				StageActor actor = ActorAt(hex);
				if (actor != null)
				{
					Bounds drawn = fill ? actor.Figure() : actor.Drawn();
					around = Rect.MinMaxRect(Mathf.Min(around.xMin, drawn.min.x), around.yMin, Mathf.Max(around.xMax, drawn.max.x), Mathf.Max(around.yMax, drawn.max.y + drawn.size.y * EncounterHeadroom));
				}
				must = first ? around : Rect.MinMaxRect(Mathf.Min(must.xMin, around.xMin), Mathf.Min(must.yMin, around.yMin), Mathf.Max(must.xMax, around.xMax), Mathf.Max(must.yMax, around.yMax));
				first = false;
			}
			return EncounterFrameFor(must, shown.Count > 0, board, Texture.width, Texture.height, hexPixels, topPixels, bottomPixels, kept, fill);
		}

		/// <summary>EncounterFrame's frame from what it must show (must: the hexes and figures, with the room over their heads; any: whether there are any), the board's bounds and the texture's size; with fill, the whole board shown when the units need that much still keeps every figure whole past the board's side edge (a big body on its last column, B8-04).</summary>
		public static Rect EncounterFrameFor(Rect must, bool any, Rect board, float textureWidth, float textureHeight, float hexPixels, float topPixels, float bottomPixels, Rect? kept, bool fill)
		{
			float aspect = textureWidth / Mathf.Max(1f, textureHeight);
			float hexWidth = RulesBoard.Pitch.x;
			float clear = Mathf.Clamp01((topPixels + bottomPixels) / Mathf.Max(1f, textureHeight));
			float usable = Mathf.Max(0.3f, 1f - clear);
			float topShare = topPixels / Mathf.Max(1f, textureHeight);
			float bottomShare = bottomPixels / Mathf.Max(1f, textureHeight);
			float need = Mathf.Max(must.width, must.height / usable * aspect);
			float width = Mathf.Max(textureWidth / Mathf.Max(8f, hexPixels) * hexWidth, need);
			if (fill)
			{
				float filled = Mathf.Max(board.height, (must.yMax - board.yMin) / Mathf.Max(0.3f, 1f - topShare));
				width = Mathf.Max(need, Mathf.Min(width, Mathf.Min(board.width, filled * aspect)));
			}
			float wholeTop = fill ? Mathf.Max(board.yMax, must.yMax + topShare * board.height) : Mathf.Max(board.yMax, must.yMax) + topShare * board.height;
			Rect whole = Fit(Rect.MinMaxRect(fill ? Mathf.Min(board.xMin, must.xMin) : board.xMin, board.yMin - Mathf.Max(0f, bottomShare) * board.height, fill ? Mathf.Max(board.xMax, must.xMax) : board.xMax, wholeTop), 0.01f, aspect);
			if (width >= whole.width)
			{
				return whole;
			}
			float height = width / aspect;
			float roomTop = fill ? Mathf.Max(board.yMax, must.yMax + height * topShare) : Mathf.Max(board.yMax, must.yMax) + height * topShare;
			Rect room = Rect.MinMaxRect(fill ? Mathf.Min(board.xMin, must.xMin) : board.xMin, board.yMin - height * bottomShare, fill ? Mathf.Max(board.xMax, must.xMax) : board.xMax, roomTop);
			if (kept.HasValue && Mathf.Abs(kept.Value.width - width) <= width * 0.01f && kept.Value.height > 0f && Within(kept.Value, room, height * 0.01f))
			{
				Rect inner = Rect.MinMaxRect(kept.Value.xMin, kept.Value.yMin + kept.Value.height * bottomShare, kept.Value.xMax, kept.Value.yMax - kept.Value.height * topShare);
				if (!any || inner.Contains(must.min) && inner.Contains(must.max))
				{
					return kept.Value;
				}
			}
			float x = must.center.x;
			float y = (must.yMin + must.yMax) / 2f + (topShare - bottomShare) * height / 2f;
			x = width <= room.width ? Mathf.Clamp(x, room.xMin + width / 2f, room.xMax - width / 2f) : room.center.x;
			y = height <= room.height ? Mathf.Clamp(y, room.yMin + height / 2f, room.yMax - height / 2f) : room.center.y;
			return new Rect(x - width / 2f, y - height / 2f, width, height);
		}

		/// <summary>Whether a frame lies where a new one may, up to a slack: inside the room along each way it is no larger than the room, centred on it along a way it is larger.</summary>
		private static bool Within(Rect frame, Rect room, float slack)
		{
			bool across = frame.width > room.width ? Mathf.Abs(frame.center.x - room.center.x) <= slack : frame.xMin >= room.xMin - slack && frame.xMax <= room.xMax + slack;
			bool up = frame.height > room.height ? Mathf.Abs(frame.center.y - room.center.y) <= slack : frame.yMin >= room.yMin - slack && frame.yMax <= room.yMax + slack;
			return across && up;
		}

		/// <summary>Frames the camera on an area of the drawing's plane (its height shown whole, the texture's shape kept).</summary>
		public void FrameArea(Rect area)
		{
			framed = area;
			view.aspect = (float)Texture.width / Texture.height;
			view.orthographicSize = area.height / 2f;
			view.transform.position = new Vector3(area.center.x, area.center.y, -10f);
		}

		private float shakeLeft;

		private float shakeLength;

		private float shakeStrength;

		private readonly System.Random shakeDice = new System.Random(7);

		/// <summary>How many shakes the stage has played.</summary>
		public int Shakes { get; private set; }

		/// <summary>The fight's camera's half height the game's shake is sized for, in units (its 1 unit sideways shows that much smaller on a stage framed closer).</summary>
		public const float FightHalfHeight = 5f;

		/// <summary>Shakes the stage's camera as the game shakes the fight's (CameraBase.ShakeCamera: about 1 unit sideways and 0.2 up, here as much of the stage's framing as of the fight's), this hard (a share of the game's) for this long, fading out; never over a shake already going.</summary>
		public void Shake(float strength, float length)
		{
			if (shakeLeft > 0f || strength <= 0f || length <= 0f)
			{
				return;
			}
			shakeStrength = strength;
			shakeLength = length;
			shakeLeft = length;
			Shakes++;
			StudioFrames.Wake(length + 0.1f);
		}

		/// <summary>Where a shake puts the camera this frame (nothing once it is over).</summary>
		private Vector3 ShakeNow()
		{
			if (shakeLeft <= 0f)
			{
				return Vector3.zero;
			}
			shakeLeft -= Time.unscaledDeltaTime;
			float fade = Mathf.Clamp01(shakeLeft / shakeLength);
			float scale = shakeStrength * fade * view.orthographicSize / FightHalfHeight;
			return new Vector3(((float)shakeDice.NextDouble() * 2f - 1f) * scale, ((float)shakeDice.NextDouble() * 2f - 1f) * 0.2f * scale, 0f);
		}

		/// <summary>An area grown by a margin (a fraction of its size) and widened or heightened to a shape (width over height), round its centre.</summary>
		public static Rect Fit(Rect area, float margin, float aspect)
		{
			float width = area.width * (1f + margin * 2f);
			float height = area.height * (1f + margin * 2f);
			if (width / height < aspect)
			{
				width = height * aspect;
			}
			else
			{
				height = width / aspect;
			}
			return new Rect(area.center.x - width / 2f, area.center.y - height / 2f, width, height);
		}

		private void LateUpdate()
		{
			if (!UnityEngine.Rendering.OnDemandRendering.willCurrentFrameRender)
			{
				return;
			}
			renderClock.Restart();
			foreach (StageActor actor in actors)
			{
				if (actor != null)
				{
					actor.Rendering();
				}
			}
			view.targetTexture = Texture;
			Vector3 shaken = ShakeNow();
			view.transform.position += shaken;
			view.Render();
			view.transform.position -= shaken;
			renderClock.Stop();
			LastRenderMs = renderClock.Elapsed.TotalMilliseconds;
		}

		/// <summary>An area of the drawing's plane drawn now into an image of this size, the stage's own framing left as it was.</summary>
		public Texture2D Picture(Rect area, int width, int height)
		{
			Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
			DrawInto(image, area, 0, 0, width, height);
			image.Apply();
			return image;
		}

		/// <summary>Draws an area of the drawing's plane now into a part of an image (from x, y, of this size; Apply not called), the stage's own framing left as it was.</summary>
		public void DrawInto(Texture2D image, Rect area, int x, int y, int width, int height)
		{
			Rect kept = framed;
			RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
			RenderTexture previous = RenderTexture.active;
			try
			{
				view.targetTexture = target;
				view.aspect = (float)width / height;
				view.orthographicSize = area.height / 2f;
				view.transform.position = new Vector3(area.center.x, area.center.y, -10f);
				view.Render();
				RenderTexture.active = target;
				image.ReadPixels(new Rect(0, 0, width, height), x, y);
			}
			finally
			{
				RenderTexture.active = previous;
				view.targetTexture = Texture;
				RenderTexture.ReleaseTemporary(target);
				FrameArea(kept);
			}
		}

		/// <summary>Draws into a texture of another size from now on (at least 16 pixels each way; the old texture released), keeping the area framed at the new shape round its centre; false when it already had that size.</summary>
		public bool Resize(int width, int height)
		{
			width = Mathf.Max(16, width);
			height = Mathf.Max(16, height);
			if (Texture != null && Texture.width == width && Texture.height == height)
			{
				return false;
			}
			RenderTexture old = Texture;
			Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
			{
				name = "Studio stage"
			};
			view.targetTexture = Texture;
			if (old != null)
			{
				old.Release();
				Destroy(old);
			}
			if (framed.width > 0f && framed.height > 0f)
			{
				FrameArea(Fit(framed, 0f, (float)width / height));
			}
			return true;
		}

		/// <summary>Takes the stage away: its scene and texture.</summary>
		public void Close()
		{
			Scene scene = Scene;
			Destroy(gameObject);
			if (scene.IsValid() && scene.isLoaded)
			{
				SceneManager.UnloadSceneAsync(scene);
			}
		}

		private void OnDestroy()
		{
			Battlefield?.Dispose();
			Battlefield = null;
			if (Texture != null)
			{
				Texture.Release();
			}
		}

		/// <summary>Where a unit's body comes from (UnitBodies), and for a mod's flipbook its own animations (the folder's; the rest are stand-ins), read in the content in use.</summary>
		private string BodyOf(UnitDefinition definition, out ICollection<string> flipbookOwn)
		{
			flipbookOwn = null;
			if (string.IsNullOrEmpty(definition.metaExo) || !ModAssets.Has("units", definition.metaExo))
			{
				return UnitBodies.GameRig;
			}
			foreach ((string asset, string modId, string file) in ModAssets.All())
			{
				if (asset != "units/" + definition.metaExo)
				{
					continue;
				}
				if (!file.EndsWith("/", StringComparison.Ordinal))
				{
					return UnitBodies.OfModFile(file);
				}
				ModPack mod = ContentFileSystem.Mods.FirstOrDefault(m => m.Id == modId);
				string folder = mod == null ? null : Path.Combine(mod.root, file.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar));
				try
				{
					flipbookOwn = folder == null ? null : new HashSet<string>(ModFlipbooks.Read(folder).animations.Select(a => a.name));
				}
				catch (FormatException exception)
				{
					UnityEngine.Debug.LogWarning("STUDIO_STAGE flipbook " + folder + " can't be read: " + exception.Message);
				}
				return UnitBodies.ModFlipbook;
			}
			return UnitBodies.ModRig;
		}
	}
}
