using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Game;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Battlefields;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>What is picked on the battlefield board: a hero's place, an enemy or a prop of the variant shown (by index), a piece of scenery or a named position (by name).</summary>
	public sealed class BattlefieldPick
	{
		public const string Hero = "hero";

		public const string Enemy = "enemy";

		public const string Prop = "prop";

		public const string Piece = "piece";

		public const string Position = "position";

		public string kind;

		public int index = -1;

		public string name;

		/// <summary>Whether it is the same as another.</summary>
		public bool Same(BattlefieldPick other)
		{
			return other != null && other.kind == kind && other.index == index && other.name == name;
		}

		/// <summary>The list of a variant a spawn or prop is in (BattlefieldDraft.Heroes, Enemies, Objects), or null.</summary>
		public string List => kind == Hero ? BattlefieldDraft.Heroes : kind == Enemy ? BattlefieldDraft.Enemies : kind == Prop ? BattlefieldDraft.Objects : null;
	}

	/// <summary>The battlefield screen's board (L3): the battlefield drawn live under it by the game's builder on a stage that follows its pan and zoom (StageBattlefield on a SceneryStage, built again only when what it looks like changed), and over it the board's hexes as the game lays them out (walkable clear, blocked marked, the painted tag's hexes ringed), the variant's props, the scenery's pieces, the party's places (the legend's starred) and the enemies, and the named positions, each a handle: a click picks it, a drag moves it (spawns snap to a hex's centre), one step of Undo a drag. With a painting tool on, a click or a stroke over hexes paints them walkable, blocked, or into a tag (one step of Undo a stroke) and the background doesn't pan.</summary>
	public sealed class BattlefieldBoard : PanZoomBoard
	{
		/// <summary>The board's canvas units for one of the battlefield's.</summary>
		public const float PerBattlefieldUnit = 100f;

		/// <summary>The tool: picking and dragging.</summary>
		public const string Picking = "pick";

		/// <summary>The tool: painting hexes walkable.</summary>
		public const string PaintWalkable = "walkable";

		/// <summary>The tool: painting hexes blocked.</summary>
		public const string PaintBlocked = "blocked";

		/// <summary>The tool: painting hexes into a tag (or out of it where they are in it).</summary>
		public const string PaintTag = "tag";

		/// <summary>The tool: laying the game's floor tiles on the floor's cells (FloorTile; none: taking them off).</summary>
		public const string PaintFloor = "floor";

		/// <summary>A handle's size across when it shows no picture (a spawn, a position, an effect or a sound), in the battlefield's units.</summary>
		public const float HandleSize = 0.42f;

		private static Sprite hexRing;

		private static Sprite hexFill;

		private RectTransform stageLayer;

		private RectTransform hexLayer;

		private RectTransform propLayer;

		private RectTransform pieceLayer;

		private RectTransform spawnLayer;

		private RectTransform positionLayer;

		private SceneryStage stage;

		private StageBattlefield built;

		private string builtKey;

		private bool dragging;

		private bool painting;

		private bool paintTo;

		private readonly Dictionary<Vector2Int, Image> hexViews = new Dictionary<Vector2Int, Image>();

		private readonly Dictionary<string, (BattlefieldPick pick, RectTransform view)> handles = new Dictionary<string, (BattlefieldPick, RectTransform)>(StringComparer.Ordinal);

		private HashSet<string> drawn = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>The battlefield drawn.</summary>
		public BattlefieldDraft Draft;

		/// <summary>The variant shown (its index in the file's variants; 0 when it keeps its base's).</summary>
		public int Variant;

		/// <summary>The tool on (Picking, PaintWalkable, PaintBlocked, PaintTag).</summary>
		public string Tool = Picking;

		/// <summary>The tag PaintTag paints.</summary>
		public string Tag;

		/// <summary>The game's floor tile PaintFloor lays (null: it takes the floor's own tiles off).</summary>
		public string FloorTile;

		private RectTransform floorLayer;

		private Image floorCatcher;

		private readonly List<Image> floorMarks = new List<Image>();

		private readonly HashSet<Vector2Int> floorStroke = new HashSet<Vector2Int>();

		/// <summary>Whether the variant's props are handles on the board (picked and dragged); off, they are drawn only (a game battlefield's dozens of props would cover it).</summary>
		public bool ShowProps;

		/// <summary>The zoom from which every spawn's and position's name shows beside it (below it only the picked one's, so a busy battlefield stays legible).</summary>
		public const float NamesFrom = 1.1f;

		/// <summary>What is picked, or null.</summary>
		public BattlefieldPick Selected;

		/// <summary>Something clicked on the board (null: its background).</summary>
		public Action<BattlefieldPick> Picked;

		/// <summary>After a drag or a stroke ended (the screen says it and lays its side out again).</summary>
		public Action<string> Done;

		/// <summary>The board's canvas units for one of its own.</summary>
		protected override float PerUnit => PerBattlefieldUnit;

		/// <summary>The largest zoom.</summary>
		protected override float MostZoom => 3f;

		/// <summary>The battlefield as built on the stage now (null before the first Draw).</summary>
		public StageBattlefield Built => built;

		/// <summary>The live stage it is drawn on.</summary>
		public SceneryStage Stage => stage;

		/// <summary>How many times the battlefield was built on the stage.</summary>
		public int Builds { get; private set; }

		/// <summary>The hexes' views on the board by [q, r].</summary>
		public IReadOnlyDictionary<Vector2Int, Image> HexViews => hexViews;

		/// <summary>The handle of a picked thing on the board, or null.</summary>
		public RectTransform HandleOf(BattlefieldPick pick)
		{
			return pick != null && handles.TryGetValue(KeyOf(pick), out (BattlefieldPick pick, RectTransform view) found) ? found.view : null;
		}

		/// <summary>A board for a battlefield under a parent (the battlefield built at the first Draw).</summary>
		public static BattlefieldBoard Make(Transform parent, BattlefieldDraft draft)
		{
			Image back = Ui.Fill(parent, "stage", 1f, "Battlefield board");
			Ui.Stretch(back.rectTransform);
			back.gameObject.AddComponent<RectMask2D>();
			BattlefieldBoard board = back.gameObject.AddComponent<BattlefieldBoard>();
			board.Draft = draft;
			board.Content = Ui.Node("Battlefield", back.transform);
			board.Content.anchorMin = board.Content.anchorMax = board.Content.pivot = new Vector2(0.5f, 0.5f);
			board.Content.sizeDelta = Vector2.zero;
			board.stageLayer = Layer(board.Content, "Stage");
			board.hexLayer = Layer(board.Content, "Hexes");
			board.propLayer = Layer(board.Content, "Props");
			board.pieceLayer = Layer(board.Content, "Pieces");
			board.floorLayer = Layer(board.Content, "Floor");
			board.positionLayer = Layer(board.Content, "Positions");
			board.spawnLayer = Layer(board.Content, "Spawns");
			board.zoom = 0.5f;
			board.Content.localScale = new Vector3(board.zoom, board.zoom, 1f);
			board.BackgroundClicked = () => board.Picked?.Invoke(null);
			return board;
		}

		/// <summary>Lets the stage, the battlefield on it and its pictures go (leaving the screen).</summary>
		public void Forget()
		{
			built?.Dispose();
			built = null;
			builtKey = null;
			stage?.Dispose();
			stage = null;
			Draft?.Forget();
		}

		private void OnDestroy()
		{
			Forget();
		}

		/// <summary>What the battlefield looks like, for telling when it must be built again: its settings as shown but its hexes, named positions and spawns (the board draws those), its pictures read this session, the variant shown.</summary>
		public string LookKey()
		{
			JSONNode spec = StageBattlefield.Shown(Draft.Spec());
			if (spec.HasKey("boards") && spec["boards"].IsArray)
			{
				foreach (JSONNode board in spec["boards"].Children.Where(b => b.IsObject))
				{
					board.Remove("walkable");
					board.Remove("blocked");
					board.Remove("tags");
				}
			}
			spec.Remove("positions");
			if (spec.HasKey("variants") && spec["variants"].IsArray)
			{
				foreach (JSONNode variant in spec["variants"].Children.Where(v => v.IsObject))
				{
					variant.Remove(BattlefieldDraft.Heroes);
					variant.Remove(BattlefieldDraft.Enemies);
					variant.Remove("cinematicUnits");
				}
			}
			return spec.ToString() + "|" + Draft.Host.PicturesVersion + "|" + Variant + "|" + PlainPictures.On;
		}

		/// <summary>Draws the battlefield as it is now: built again on the stage when its look changed (not while something is dragged: the dragged thing is moved on the stage), then its hexes, props, pieces, spawns and positions over it.</summary>
		public void Draw()
		{
			if (Draft == null || Content == null)
			{
				return;
			}
			if (stage == null)
			{
				stage = SceneryStage.Make(this, stageLayer, PerBattlefieldUnit);
				stage.transform.position = Vector3.zero;
				Camera eye = stage.GetComponentInChildren<Camera>(true);
				StageBattlefield.Aim(eye, StageBattlefield.Layer, new Color(0f, 0f, 0f, 0f));
				stage.Rendering = () => built?.KeepOnLayer();
			}
			string key = LookKey();
			if (!dragging && !flooring && (built == null || key != builtKey))
			{
				Rebuild(key);
			}
			DrawFloorCatcher();
			DrawHexes();
			DrawHandles();
			if (Application.isPlaying)
			{
				StudioFrames.Wake(0.2f);
			}
		}

		private void Rebuild(string key)
		{
			built?.Dispose();
			string modsRoot = Path.GetDirectoryName(Path.GetFullPath(Draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar));
			StudioContent content = WorkbenchSession.ContentOf(modsRoot, null);
			string variant = Draft.Variants().ElementAtOrDefault(Variant);
			using (content != null ? content.Use() : null)
			{
				JSONNode shown = StageBattlefield.Shown(Draft.Spec());
				if (PlainPictures.On)
				{
					shown = StageBattlefield.Plain(shown, name => Draft.Host.PendingPicture(name) != null || Draft.Host.PictureOnDisk(name) != null);
				}
				built = StageBattlefield.FromSpec(shown, Draft.Id, Draft.FolderPath, Draft.ModRoot, Effects.SharpPixels.ModDefault(Draft.ModRoot), stage.Root, variant, StageBattlefield.Layer, name => name == StageBattlefield.PlainGround ? StageBattlefield.PlainGroundPicture() : Draft.Pictures.Piece(name));
			}
			builtKey = key;
			Builds++;
		}

		/// <summary>The area the camera keeps inside in the fight, as the game measures it, or the battlefield's whole area when it has none.</summary>
		public Rect CameraBox()
		{
			return built?.Layout != null && built.Layout.camera.width > 0f ? built.Layout.camera : Area();
		}

		/// <summary>The area the battlefield draws.</summary>
		public Rect Area()
		{
			return built != null ? built.Area() : new Rect(0f, -5f, 12f, 5f);
		}

		/// <summary>Zooms and pans so the battlefield shows whole.</summary>
		public void Fit()
		{
			FitBox(Area());
		}

		/// <summary>The hex under a place of the battlefield, or null off the board.</summary>
		public Vector2Int? HexAt(Vector2 at)
		{
			return built?.HexAt(at);
		}

		/// <summary>Whether a hex is walkable as the file says it now (listed, else the board's default as the game built it).</summary>
		public bool Walkable(Vector2Int hex)
		{
			bool? listed = Draft.Listed(hex);
			if (listed.HasValue)
			{
				return listed.Value;
			}
			return built?.Layout?.Find(hex)?.walkable ?? true;
		}

		private void DrawHexes()
		{
			BoardLayout layout = built?.Layout;
			if (layout == null)
			{
				Clear(hexLayer);
				hexViews.Clear();
				return;
			}
			HashSet<Vector2Int> now = new HashSet<Vector2Int>(layout.hexes.Select(h => h.hex));
			foreach (Vector2Int gone in hexViews.Keys.Where(h => !now.Contains(h)).ToList())
			{
				if (hexViews[gone] != null)
				{
					Gone(hexViews[gone].gameObject);
				}
				hexViews.Remove(gone);
			}
			Vector2 size = HexSizeOn(layout);
			StudioTheme theme = StudioTheme.Current;
			HashSet<Vector2Int> tagged = Tool == PaintTag && Tag != null ? new HashSet<Vector2Int>(Draft.Tagged(Tag)) : new HashSet<Vector2Int>();
			bool paintingTool = Tool != Picking && Tool != PaintFloor;
			foreach (BoardLayout.Hex hex in layout.hexes)
			{
				if (!hexViews.TryGetValue(hex.hex, out Image view) || view == null)
				{
					view = MakeHex(hex.hex);
					hexViews[hex.hex] = view;
				}
				bool walkable = Walkable(hex.hex);
				bool inTag = tagged.Contains(hex.hex);
				view.sprite = walkable && !inTag ? HexRing() : HexFill();
				Color color = inTag ? theme.ColorOf("accent") : walkable ? Color.white : theme.ColorOf("error");
				color.a = inTag ? 0.55f : walkable ? (paintingTool ? 0.45f : 0.16f) : paintingTool ? 0.45f : 0.22f;
				view.color = color;
				view.rectTransform.sizeDelta = size * PerBattlefieldUnit;
				view.rectTransform.anchoredPosition = hex.centre * PerBattlefieldUnit;
				view.raycastTarget = paintingTool;
			}
		}

		/// <summary>A hex's size on the battlefield as the game lays its board out: as wide as a row's step, as tall as a pointy-topped hex of its rows.</summary>
		public static Vector2 HexSizeOn(BoardLayout layout)
		{
			float across = (layout.CentreOf(new Vector2Int(1, 0)) - layout.CentreOf(Vector2Int.zero)).magnitude;
			float down = Mathf.Abs(layout.CentreOf(new Vector2Int(0, 1)).y - layout.CentreOf(Vector2Int.zero).y);
			return new Vector2(across, down / 0.75f);
		}

		private Image MakeHex(Vector2Int hex)
		{
			Image view = new GameObject("Hex " + hex.x + "," + hex.y, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			view.rectTransform.SetParent(hexLayer, false);
			view.rectTransform.anchorMin = view.rectTransform.anchorMax = view.rectTransform.pivot = new Vector2(0.5f, 0.5f);
			view.gameObject.AddComponent<BattlefieldHexCell>().Set(this, hex);
			return view;
		}

		/// <summary>Starts a stroke of the painting tool on a hex (the battlefield kept for Undo; a tag's hex already in it is taken out by the stroke).</summary>
		public void BeginPaint(Vector2Int hex)
		{
			if (Tool == Picking || built?.Layout == null)
			{
				return;
			}
			painting = true;
			paintTo = Tool != PaintTag || !Draft.Tagged(Tag).Contains(hex);
			Draft.BeginDrag();
			PaintOver(hex);
		}

		/// <summary>Paints a hex the stroke goes over (one step of Undo the whole stroke).</summary>
		public void PaintOver(Vector2Int hex)
		{
			if (!painting)
			{
				return;
			}
			bool changed = Tool == PaintWalkable ? Draft.SetHex(hex, true, built.Layout, true) : Tool == PaintBlocked ? Draft.SetHex(hex, false, built.Layout, true) : Tool == PaintTag && Tag != null && Draft.TagHex(Tag, hex, paintTo, built.Layout, true);
			if (changed)
			{
				DrawHexes();
			}
		}

		/// <summary>Ends a stroke.</summary>
		public void EndPaint()
		{
			if (!painting)
			{
				return;
			}
			painting = false;
			Done?.Invoke(Tool);
		}

		/// <summary>Whether a stroke is going on.</summary>
		public bool Painting => painting;

		/// <summary>Whether a handle is being dragged.</summary>
		public bool Dragging => dragging;

		private bool flooring;

		/// <summary>Whether a floor stroke is going on.</summary>
		public bool Flooring => flooring;

		/// <summary>The floor cell under a place of the battlefield ([x, y] of its floor's tilemap, as board.json's "floor" names cells), or null when it has no floor.</summary>
		public Vector2Int? FloorCellAt(Vector2 at)
		{
			UnityEngine.Tilemaps.Tilemap floor = FloorMap();
			if (floor == null)
			{
				return null;
			}
			Vector3Int cell = floor.WorldToCell(built.Root.transform.TransformPoint(new Vector3(at.x, at.y, 0f)));
			return new Vector2Int(cell.x, cell.y);
		}

		/// <summary>The floor's own cells ([x, y] of its tilemap, those holding a tile as built: a battlefield of its own's whole grid, a base's floor), none without a floor.</summary>
		public List<Vector2Int> FloorCells()
		{
			UnityEngine.Tilemaps.Tilemap floor = FloorMap();
			return floor == null ? new List<Vector2Int>() : ModBoards.FloorCells(floor).Keys.ToList();
		}

		/// <summary>The area of a floor cell on the battlefield.</summary>
		public Rect FloorCellArea(Vector2Int cell)
		{
			UnityEngine.Tilemaps.Tilemap floor = FloorMap();
			if (floor == null)
			{
				return new Rect();
			}
			Vector3 corner = built.Root.transform.InverseTransformPoint(floor.CellToWorld(new Vector3Int(cell.x, cell.y, 0)));
			Vector3 size = floor.layoutGrid != null ? Vector3.Scale(floor.layoutGrid.cellSize, floor.transform.lossyScale) : new Vector3(ModBoards.FloorCell.x, ModBoards.FloorCell.y, 0f);
			return new Rect(corner.x, corner.y, size.x, size.y);
		}

		private UnityEngine.Tilemaps.Tilemap FloorMap()
		{
			EncounterBkgDefinition background = built?.Template?.encounterBkgDefinitions.FirstOrDefault(b => b != null);
			return background == null ? null : ModBoards.Floor(background);
		}

		/// <summary>Starts a floor stroke on the cell under a place (the battlefield kept for Undo; the stage built again when it ends).</summary>
		public void BeginFloor(Vector2 at)
		{
			Vector2Int? cell = FloorCellAt(at);
			if (Tool != PaintFloor || cell == null)
			{
				return;
			}
			flooring = true;
			floorStroke.Clear();
			Draft.BeginDrag();
			FloorOver(at);
		}

		/// <summary>Lays the tile on the cell under a place the stroke goes over, marking it until the stroke ends.</summary>
		public void FloorOver(Vector2 at)
		{
			Vector2Int? cell = FloorCellAt(at);
			if (!flooring || cell == null || !floorStroke.Add(cell.Value))
			{
				return;
			}
			Draft.PaintFloor(cell.Value, FloorTile, true);
			Rect area = FloorCellArea(cell.Value);
			Image mark = new GameObject("Floor cell", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
			mark.rectTransform.SetParent(floorLayer, false);
			mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = mark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
			mark.rectTransform.sizeDelta = area.size * PerBattlefieldUnit;
			mark.rectTransform.anchoredPosition = area.center * PerBattlefieldUnit;
			Color color = StudioTheme.Current.ColorOf(FloorTile == null ? "error" : "accent");
			color.a = 0.45f;
			mark.color = color;
			mark.raycastTarget = false;
			floorMarks.Add(mark);
		}

		/// <summary>Ends a floor stroke: the stage built again with the tiles laid.</summary>
		public void EndFloor()
		{
			if (!flooring)
			{
				return;
			}
			flooring = false;
			foreach (Image mark in floorMarks.Where(m => m != null))
			{
				Gone(mark.gameObject);
			}
			floorMarks.Clear();
			Draw();
			Done?.Invoke(PaintFloor);
		}

		private void DrawFloorCatcher()
		{
			if (floorCatcher == null)
			{
				floorCatcher = new GameObject("Floor catcher", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
				floorCatcher.rectTransform.SetParent(floorLayer, false);
				floorCatcher.rectTransform.anchorMin = floorCatcher.rectTransform.anchorMax = floorCatcher.rectTransform.pivot = new Vector2(0.5f, 0.5f);
				floorCatcher.color = new Color(0f, 0f, 0f, 0.001f);
				floorCatcher.gameObject.AddComponent<BattlefieldFloorCatcher>().Board = this;
			}
			Rect area = Area();
			floorCatcher.rectTransform.sizeDelta = area.size * PerBattlefieldUnit;
			floorCatcher.rectTransform.anchoredPosition = area.center * PerBattlefieldUnit;
			floorCatcher.gameObject.SetActive(Tool == PaintFloor);
			floorCatcher.transform.SetAsFirstSibling();
		}

		/// <summary>Paints one hex as a click of the tool does (one step of Undo).</summary>
		public void PaintHex(Vector2Int hex)
		{
			BeginPaint(hex);
			EndPaint();
		}

		private void DrawHandles()
		{
			drawn = new HashSet<string>(StringComparer.Ordinal);
			if (built != null)
			{
				StudioTheme theme = StudioTheme.Current;
				List<JSONNode> props = ShowProps || Selected?.kind == BattlefieldPick.Prop ? Draft.Items(Variant, BattlefieldDraft.Objects) : new List<JSONNode>();
				for (int i = 0; i < props.Count; i++)
				{
					if (!ShowProps && Selected?.index != i)
					{
						continue;
					}
					Rect area = PropArea(i, props[i]);
					AddHandle(new BattlefieldPick { kind = BattlefieldPick.Prop, index = i }, propLayer, area, PropLabel(props[i]), theme.ColorOf("muted"));
				}
				foreach (string id in Draft.Host.Map.PieceIds)
				{
					Rect area = PieceArea(id);
					AddHandle(new BattlefieldPick { kind = BattlefieldPick.Piece, name = id }, pieceLayer, area, id, theme.ColorOf("pulse"));
				}
				foreach (KeyValuePair<string, Vector2> position in AllPositions())
				{
					AddHandle(new BattlefieldPick { kind = BattlefieldPick.Position, name = position.Key }, positionLayer, Around(position.Value, 0.6f), position.Key, theme.ColorOf("slotLook"), true, true);
				}
				List<JSONNode> heroes = Draft.Items(Variant, BattlefieldDraft.Heroes);
				for (int i = 0; i < heroes.Count; i++)
				{
					Vector2 at = BattlefieldDraft.Point(heroes[i]) ?? Vector2.zero;
					bool legend = heroes[i].HasKey("legend") && heroes[i]["legend"].IsBoolean && heroes[i]["legend"].AsBool;
					AddHandle(new BattlefieldPick { kind = BattlefieldPick.Hero, index = i }, spawnLayer, Around(at), (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), theme.ColorOf(legend ? "target" : "ok"), true);
				}
				List<JSONNode> enemies = Draft.Items(Variant, BattlefieldDraft.Enemies);
				for (int i = 0; i < enemies.Count; i++)
				{
					Vector2 at = BattlefieldDraft.Point(enemies[i]) ?? Vector2.zero;
					string unit = enemies[i].HasKey("unit") && enemies[i]["unit"].IsString ? enemies[i]["unit"].Value : "?";
					AddHandle(new BattlefieldPick { kind = BattlefieldPick.Enemy, index = i }, spawnLayer, Around(at), unit, theme.ColorOf("area"), true, true);
				}
			}
			foreach (string gone in handles.Keys.Where(k => !drawn.Contains(k)).ToList())
			{
				if (handles[gone].view != null)
				{
					Gone(handles[gone].view.gameObject);
				}
				handles.Remove(gone);
			}
		}

		/// <summary>Where a picked thing stands on the battlefield (a spawn's, a prop's or a position's place; a piece's start).</summary>
		public Vector2 PlaceOf(BattlefieldPick pick)
		{
			if (pick == null)
			{
				return Vector2.zero;
			}
			if (pick.kind == BattlefieldPick.Piece)
			{
				return Draft.Host.PlaceOf(pick.name);
			}
			if (pick.kind == BattlefieldPick.Position)
			{
				return AllPositions().FirstOrDefault(p => p.Key == pick.name).Value;
			}
			List<JSONNode> items = Draft.Items(Variant, pick.List);
			return pick.index >= 0 && pick.index < items.Count ? BattlefieldDraft.Point(items[pick.index]) ?? Vector2.zero : Vector2.zero;
		}

		private static string KeyOf(BattlefieldPick pick)
		{
			return pick.kind + "|" + pick.index + "|" + pick.name;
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

		/// <summary>The named positions drawn: the file's, and its base's it doesn't move.</summary>
		public List<KeyValuePair<string, Vector2>> AllPositions()
		{
			List<KeyValuePair<string, Vector2>> own = Draft.Positions();
			List<KeyValuePair<string, Vector2>> all = new List<KeyValuePair<string, Vector2>>(own);
			if (built?.Layout != null)
			{
				all.AddRange(built.Layout.positions.Where(p => !own.Any(o => o.Key == p.Key)));
			}
			return all;
		}

		private static Rect Around(Vector2 at, float share = 1f)
		{
			float size = HandleSize * share;
			return new Rect(at.x - size / 2f, at.y - size / 2f, size, size);
		}

		/// <summary>The area a prop covers on the battlefield: its renderers' as built, else a box round its place.</summary>
		public Rect PropArea(int index, JSONNode prop)
		{
			GameObject placed = built != null && index < built.Props.Count ? built.Props[index] : null;
			Rect? drawn = placed != null ? Drawn(placed) : null;
			return drawn ?? Around(BattlefieldDraft.Point(prop) ?? Vector2.zero);
		}

		/// <summary>The area a piece covers on the battlefield: its picture's as built, else a box round its place.</summary>
		public Rect PieceArea(string id)
		{
			ScenePiece piece = built?.Piece(id);
			Rect? drawn = piece != null ? Drawn(piece.gameObject) : null;
			return drawn ?? Around(Draft.Host.PlaceOf(id));
		}

		private Rect? Drawn(GameObject placed)
		{
			Rect? area = null;
			Transform root = built.Root.transform;
			foreach (Renderer renderer in placed.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !(r is ParticleSystemRenderer)))
			{
				Bounds bounds = renderer.bounds;
				if (bounds.size.x <= 0.01f || bounds.size.y <= 0.01f)
				{
					continue;
				}
				Vector2 a = root.InverseTransformPoint(bounds.min);
				Vector2 b = root.InverseTransformPoint(bounds.max);
				Rect box = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
				area = area == null ? box : StageBattlefield.Union(area.Value, box);
			}
			return area;
		}

		private static string PropLabel(JSONNode prop)
		{
			return prop.HasKey("prefab") && prop["prefab"].IsString ? prop["prefab"].Value : prop.HasKey("image") && prop["image"].IsString ? prop["image"].Value : "?";
		}

		private void AddHandle(BattlefieldPick pick, RectTransform layer, Rect area, string label, Color color, bool round = false, bool nameUnder = false)
		{
			string key = KeyOf(pick);
			drawn.Add(key);
			bool picked = pick.Same(Selected);
			if (!handles.TryGetValue(key, out (BattlefieldPick pick, RectTransform view) had) || had.view == null)
			{
				RectTransform made = Ui.Node(pick.kind + " " + (pick.name ?? pick.index.ToString()), layer);
				made.anchorMin = made.anchorMax = made.pivot = new Vector2(0.5f, 0.5f);
				made.gameObject.AddComponent<Image>();
				made.gameObject.AddComponent<BattlefieldHandle>();
				had = (pick, made);
			}
			RectTransform view = had.view;
			view.GetComponent<BattlefieldHandle>().Set(this, pick);
			handles[key] = (pick, view);
			for (int i = view.childCount - 1; i >= 0; i--)
			{
				Gone(view.GetChild(i).gameObject);
			}
			view.sizeDelta = area.size * PerBattlefieldUnit;
			view.anchoredPosition = area.center * PerBattlefieldUnit;
			view.SetAsLastSibling();
			Image face = view.GetComponent<Image>();
			face.sprite = round ? Dot() : null;
			Color fill = color;
			fill.a = round ? (picked ? 0.95f : 0.8f) : picked ? 0.18f : 0.001f;
			face.color = fill;
			face.raycastTarget = Tool == Picking;
			float thick = Line * (picked ? 1.4f : 0.8f) / Mathf.Max(0.0001f, zoom);
			if (!round || picked)
			{
				Color edge = picked ? StudioTheme.Current.ColorOf("pulse") : color;
				edge.a = picked ? 1f : 0.5f;
				Vector2 half = view.sizeDelta / 2f;
				Bar(view, new Vector2(-half.x, -half.y), new Vector2(half.x, -half.y), thick, edge, "Side 0");
				Bar(view, new Vector2(-half.x, half.y), new Vector2(half.x, half.y), thick, edge, "Side 1");
				Bar(view, new Vector2(-half.x, -half.y), new Vector2(-half.x, half.y), thick, edge, "Side 2");
				Bar(view, new Vector2(half.x, -half.y), new Vector2(half.x, half.y), thick, edge, "Side 3");
			}
			if (round && !nameUnder || picked || nameUnder && zoom >= NamesFrom)
			{
				bool inside = round && !nameUnder;
				TextMeshProUGUI words = Ui.Text(view, label, 18f, true, inside ? "background" : "onBackground", inside ? TextAlignmentOptions.Center : TextAlignmentOptions.Top);
				words.name = "Name";
				words.richText = false;
				words.raycastTarget = false;
				RectTransform place = words.rectTransform;
				place.anchorMin = place.anchorMax = new Vector2(0.5f, inside ? 0.5f : 0f);
				place.pivot = new Vector2(0.5f, inside ? 0.5f : 1f);
				place.sizeDelta = new Vector2(inside ? 220f : 360f, 30f);
				place.anchoredPosition = Vector2.zero;
				place.localScale = Vector3.one / Mathf.Max(0.0001f, zoom * (inside ? 1.6f : 1f));
				words.enableWordWrapping = false;
				words.overflowMode = TextOverflowModes.Overflow;
			}
		}

		/// <summary>Redraws what keeps its size on screen when the zoom changes.</summary>
		protected override void Zoomed()
		{
			if (Draft != null && built != null)
			{
				DrawHandles();
			}
		}

		/// <summary>A handle was clicked: picks it.</summary>
		public void Click(BattlefieldPick pick)
		{
			Picked?.Invoke(pick);
		}

		/// <summary>Starts dragging a handle (the battlefield kept for Undo; the stage isn't built again until it is put down).</summary>
		public void BeginMove(BattlefieldPick pick)
		{
			dragging = true;
			Draft.BeginDrag();
		}

		/// <summary>Moves a dragged thing so it stands at a place of the battlefield: a spawn onto the nearest hex's centre (unless snap is off), the others where they are put; what it stands for moved on the stage too.</summary>
		public void Move(BattlefieldPick pick, Vector2 at, bool snap)
		{
			switch (pick.kind)
			{
				case BattlefieldPick.Hero:
				case BattlefieldPick.Enemy:
				{
					Vector2Int? hex = snap ? HexAt(at) : null;
					Vector2 to = hex.HasValue ? built.CentreOf(hex.Value) : at;
					Draft.MoveItem(Variant, pick.List, pick.index, to, true);
					break;
				}
				case BattlefieldPick.Prop:
				{
					Draft.MoveItem(Variant, BattlefieldDraft.Objects, pick.index, at, true);
					GameObject placed = built != null && pick.index < built.Props.Count ? built.Props[pick.index] : null;
					if (placed != null)
					{
						placed.transform.localPosition = new Vector3(at.x, at.y, placed.transform.localPosition.z);
					}
					break;
				}
				case BattlefieldPick.Piece:
				{
					Draft.Host.MovePieceLive(pick.name, at);
					ScenePiece piece = built?.Piece(pick.name);
					if (piece != null)
					{
						piece.transform.localPosition = new Vector3(at.x, at.y, piece.transform.localPosition.z);
					}
					break;
				}
				case BattlefieldPick.Position:
					Draft.SetPosition(pick.name, at, true);
					break;
			}
			DrawHandles();
		}

		/// <summary>Puts a dragged handle down (the stage built again when its look changed).</summary>
		public void EndMove(BattlefieldPick pick)
		{
			dragging = false;
			Draw();
			Done?.Invoke(pick.kind);
		}

		private static Sprite HexRing()
		{
			return hexRing != null ? hexRing : hexRing = HexSprite(true);
		}

		private static Sprite HexFill()
		{
			return hexFill != null ? hexFill : hexFill = HexSprite(false);
		}

		private static Sprite dot;

		private static Sprite Dot()
		{
			if (dot != null)
			{
				return dot;
			}
			const int size = 64;
			Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Battlefield dot", wrapMode = TextureWrapMode.Clamp };
			Color32[] pixels = new Color32[size * size];
			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					float d = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude;
					float alpha = Mathf.Clamp01(size / 2f - 1f - d);
					byte shade = (byte)(d > size / 2f - 5f ? 255 : 235);
					pixels[y * size + x] = new Color32(shade, shade, shade, (byte)Mathf.RoundToInt(alpha * 255f));
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply(false, true);
			dot = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
			return dot;
		}

		/// <summary>A pointy-topped hexagon picture, white: its outline only (ring) or filled.</summary>
		private static Sprite HexSprite(bool ring)
		{
			const int width = 110;
			const int height = 127;
			Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = ring ? "Battlefield hex ring" : "Battlefield hex", wrapMode = TextureWrapMode.Clamp };
			Color32[] pixels = new Color32[width * height];
			float halfWidth = width / 2f - 1.5f;
			float halfHeight = height / 2f - 1.5f;
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					float px = Mathf.Abs(x + 0.5f - width / 2f);
					float py = Mathf.Abs(y + 0.5f - height / 2f);
					float side = halfWidth - px;
					float slope = halfHeight / 2f / halfWidth;
					float slanted = (halfHeight - py - slope * px) / Mathf.Sqrt(1f + slope * slope);
					float inside = Mathf.Min(side, slanted);
					float alpha = ring ? Mathf.Clamp01(inside + 0.5f) * Mathf.Clamp01(4.5f - inside) : Mathf.Clamp01(inside + 0.5f);
					pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply(false, true);
			return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
		}
	}

	/// <summary>A hex of the battlefield board while a painting tool is on: pressed, it starts a stroke; the pointer dragged on, each hex it goes over is painted (the board doesn't pan); let go, the stroke ends.</summary>
	public sealed class BattlefieldHexCell : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		private BattlefieldBoard board;

		/// <summary>Its hex.</summary>
		public Vector2Int Hex { get; private set; }

		/// <summary>Sets its board and hex.</summary>
		public void Set(BattlefieldBoard on, Vector2Int hex)
		{
			board = on;
			Hex = hex;
		}

		/// <summary>Starts a stroke.</summary>
		public void OnPointerDown(PointerEventData eventData)
		{
			if (eventData.button == PointerEventData.InputButton.Left)
			{
				board.BeginPaint(Hex);
			}
		}

		/// <summary>Keeps the drag from panning the board.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
		}

		/// <summary>Paints the hex under the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Vector2Int? under = board.HexAt(board.BoardPoint(eventData.position, eventData.pressEventCamera));
			if (under.HasValue)
			{
				board.PaintOver(under.Value);
			}
		}

		/// <summary>Ends the stroke.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			board.EndPaint();
		}

		/// <summary>Ends the stroke.</summary>
		public void OnPointerUp(PointerEventData eventData)
		{
			board.EndPaint();
		}
	}

	/// <summary>A handle on the battlefield board (a spawn, a prop, a piece, a named position): a click picks it, a drag moves it (spawns snap to hexes unless Ctrl or Alt is held), one step of Undo the whole drag.</summary>
	public sealed class BattlefieldHandle : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		private BattlefieldBoard board;

		private BattlefieldPick pick;

		private Vector2 grabbed;

		/// <summary>What it stands for.</summary>
		public BattlefieldPick Pick => pick;

		/// <summary>Sets its board and what it stands for.</summary>
		public void Set(BattlefieldBoard on, BattlefieldPick what)
		{
			board = on;
			pick = what;
		}

		/// <summary>Picks it.</summary>
		public void OnPointerClick(PointerEventData eventData)
		{
			if (!eventData.dragging)
			{
				board.Click(pick);
			}
		}

		/// <summary>Starts moving it (where it was grabbed kept from where it stands).</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			grabbed = board.BoardPoint(eventData.position, eventData.pressEventCamera) - board.PlaceOf(pick);
			board.Click(pick);
			board.BeginMove(pick);
		}

		/// <summary>Moves it with the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			board.Move(pick, board.BoardPoint(eventData.position, eventData.pressEventCamera) - grabbed, !AtlasBoard.PlacesFreely());
		}

		/// <summary>Puts it down.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			board.EndMove(pick);
		}
	}

	/// <summary>The battlefield board's floor while the floor tool is on: pressed, it starts a floor stroke on the cell under the pointer; dragged, each cell it goes over gets the tile (the board doesn't pan); let go, the stroke ends.</summary>
	public sealed class BattlefieldFloorCatcher : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>The board it paints on.</summary>
		public BattlefieldBoard Board;

		/// <summary>Starts a stroke.</summary>
		public void OnPointerDown(PointerEventData eventData)
		{
			if (eventData.button == PointerEventData.InputButton.Left)
			{
				Board.BeginFloor(Board.BoardPoint(eventData.position, eventData.pressEventCamera));
			}
		}

		/// <summary>Keeps the drag from panning the board.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
		}

		/// <summary>Lays the tile on the cell under the pointer.</summary>
		public void OnDrag(PointerEventData eventData)
		{
			Board.FloorOver(Board.BoardPoint(eventData.position, eventData.pressEventCamera));
		}

		/// <summary>Ends the stroke.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			Board.EndFloor();
		}

		/// <summary>Ends the stroke.</summary>
		public void OnPointerUp(PointerEventData eventData)
		{
			Board.EndFloor();
		}
	}
}
