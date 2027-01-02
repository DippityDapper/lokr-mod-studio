using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Metagame.Map;
using Ironhide.Legends.Model.Metagame.Map.Assigners;
using Lokr.Studio.Art;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The map screen: one of a mod's maps on a board as the game builds it (MapBoard: its look from the game's bundles, its own art or the game's plain surface, its own scenery and the roads the game draws live over it, roads on the game's curve with their stops, arrows the way a party goes forward, nodes with an adventure's quests on them, the camera's box, the zoom frames), with Add a node, Connect, + Picture, + Effect, + Sound, Try clicks, Fit and zoom; beside it the picked piece's card (PieceCard: MapScreen.Scenery.cs), the picked node's settings (its id, its place typed, Connect to another, Take it off, its quests), the picked road's (Straighten, Turn around, Add a bend, its stops: how many and where, each named as the game names it), the map's (the game's map it builds on, its own picture and size, the base's scenery kept, the music, the camera's box with Fit to the nodes, the way a party goes forward, whose quests are drawn), the live run when there is one, then what the game's own checks find. Every change one step of Undo (Ctrl+Z, Ctrl+Y); Save writes map.json and its art in the game's format (MapDraft). Unsaved changes are kept while the program runs.</summary>
	public sealed partial class MapScreen : StudioPage, IModPage
	{
		/// <summary>The side column's width.</summary>
		public const float SideWidth = 470f;

		/// <summary>How much the zoom buttons zoom by.</summary>
		public const float ZoomStep = 1.25f;

		/// <summary>The ways a party can go forward on a map, as an adventure's mapOrientation names them (null: along each road).</summary>
		public static readonly string[] Orientations = { null, "Horizontal", "Vertical" };

		private static readonly Dictionary<string, MapDraft> kept = new Dictionary<string, MapDraft>(StringComparer.Ordinal);

		/// <summary>Where the run going on in the game comes from (Try in game asks the game's map request): given the mod's folder and the map, the run on that map, or null when none is; null until something gives it.</summary>
		public static Func<string, string, MapRun> LiveRun;

		private readonly MapDraft draft;

		private StudioApp app;

		private MapBoard board;

		private RectTransform side;

		private RectTransform checks;

		private TextMeshProUGUI status;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private ThemedButton saveButton;

		private ThemedButton connectButton;

		private List<MapAdventure> adventures = new List<MapAdventure>();

		private string orientation;

		private bool orientationChosen;

		private string shownAdventure;

		private string selectedNode;

		private int selectedRoad = -1;

		private string connectFrom;

		private string said;

		private bool built;

		private MapRun run;

		private QuestLayout.Layout layout;

		private int seed = 1;

		/// <summary>The screen of a map being changed (kept while the program runs).</summary>
		public MapScreen(MapDraft draft)
		{
			this.draft = draft;
			kept[KeyOf(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The map changed here.</summary>
		public MapDraft Draft => draft;

		/// <summary>The board, once laid out.</summary>
		public MapBoard Board => board;

		/// <summary>The node picked, or null.</summary>
		public string SelectedNode => selectedNode;

		/// <summary>The road picked (its index), or -1.</summary>
		public int SelectedRoad => selectedRoad;

		/// <summary>The node a road is being connected from, or null.</summary>
		public string ConnectFrom => connectFrom;

		/// <summary>The mod's adventures on this map.</summary>
		public IReadOnlyList<MapAdventure> Adventures => adventures;

		/// <summary>The way a party goes forward, as the arrows show it.</summary>
		public string Orientation => orientation;

		/// <summary>What the screen said last about a change, or null.</summary>
		public string Said => said;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>What the bar says: the map's name.</summary>
		public override string Title => StudioText.Get("map.title", ("map", draft.Id));

		/// <summary>A tutorial's card docks beside it, as on the other screens with a board.</summary>
		public override bool DocksCard => true;

		/// <summary>The draft kept for one of a mod's maps (changed and not saved, or open before), or null.</summary>
		public static MapDraft Kept(string modRoot, string id)
		{
			return kept.TryGetValue(KeyOf(modRoot, id), out MapDraft found) ? found : null;
		}

		/// <summary>The drafts kept for a mod's maps.</summary>
		public static IEnumerable<MapDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets a kept draft (its changes thrown away, or the mod gone).</summary>
		public static void Forget(string modRoot, string id)
		{
			kept.Remove(KeyOf(modRoot, id));
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
		}

		/// <summary>Opens one of a mod's maps by name (its kept draft, else read from its map.json), as the Adventures page's map cards and an adventure's Open the map do; a file that isn't a map.json, or a map the mod hasn't, is said on the bar instead (null).</summary>
		public static MapScreen Open(StudioApp app, string modRoot, string id)
		{
			MapDraft found = Kept(modRoot, id);
			if (found == null)
			{
				try
				{
					found = MapDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("map.open_failed", ("map", id), ("why", exception.Message)), true);
					return null;
				}
			}
			MapScreen screen = new MapScreen(found);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Opens an adventure's map from the adventure screen (Open the map): the mod's own map of that name on the map screen (its kept draft, else its file); one of the game's maps, which the mod can't change in place, offers New map as a copy of it; a map neither has is said on the bar.</summary>
		public static void OpenForAdventure(StudioApp app, string modRoot, string id)
		{
			MapDraft found = Kept(modRoot, id);
			if (found != null)
			{
				app?.Show(new MapScreen(found));
				return;
			}
			if (Lokr.Studio.Adventures.AtlasFiles.Maps(modRoot).Any(f => f.Id == id))
			{
				Open(app, modRoot, id);
				return;
			}
			StudioMod mod = StudioMods.Read(modRoot);
			if (mod != null && !string.IsNullOrEmpty(id) && GameMaps.InBundle(id))
			{
				app?.ShowDialog(new NewMapDialog(mod) { FromGame = true, GameMap = id, Note = StudioText.Get("map.new.from_adventure", ("map", MapName(id))) });
				return;
			}
			app?.LinkBar?.Say(StudioText.Get("map.open_failed", ("map", id ?? ""), ("why", StudioText.Get("map.no_such_map"))), true);
		}

		/// <summary>Lays out the top row (back, the map's name and file, Undo, Redo, Save), what happened last, the board with its tools, and the side column.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			draft.Changed -= AfterChange;
			draft.Changed += AfterChange;
			ReadAdventures();
			VerticalLayoutGroup root = Ui.Column(page, 10f, null, "Map screen");
			Ui.Stretch((RectTransform)root.transform);
			root.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(root.transform, 12f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, StudioText.Get("map.back"), Back, ButtonKind.Plain, 120f, 44f)).name = "Back to Adventures";
			VerticalLayoutGroup words = Ui.Column(top.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI title = Ui.Text(words.transform, draft.Id, 30f, true, "onBackground");
			title.name = "Map name";
			title.richText = false;
			TextLines.Cap(title, 1);
			TextMeshProUGUI file = Ui.Text(words.transform, StudioText.Get("map.file", ("file", Relative(draft.FilePath))), Ui.BodySize - 2f, false, "onBackgroundMuted");
			file.name = "Map file";
			file.richText = false;
			TextLines.Cap(file, 1);
			if (GameMaps.InBundle(draft.Id))
			{
				TextMeshProUGUI replacing = Ui.Text(words.transform, StudioText.Get("map.replaces", ("map", MapName(draft.Id))), Ui.BodySize - 2f, true, "onBackground");
				replacing.name = "Map replaces";
				TextLines.Cap(replacing, 1);
			}
			undoButton = WorkbenchUi.Small(top.transform, StudioText.Get("map.undo"), Undo, ButtonKind.Plain, 80f, 44f);
			undoButton.name = "Undo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("map.why.no_undo")));
			redoButton = WorkbenchUi.Small(top.transform, StudioText.Get("map.redo"), Redo, ButtonKind.Plain, 80f, 44f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("map.why.no_redo")));
			saveButton = UiAnchors.Register("map.save", WorkbenchUi.Small(top.transform, StudioText.Get("map.save"), () => Save(), ButtonKind.Primary, 120f, 44f));
			saveButton.name = "Save";
			Ui.WhyDisabled(saveButton, () => StudioText.Sentence(StudioText.Get("common.nothing_to_save")));
			status = Ui.Text(root.transform, "", Ui.BodySize - 2f, true, "onBackground");
			status.name = "Map status";
			TextLines.Cap(status, 1);
			HorizontalLayoutGroup main = Ui.Row(root.transform, 14f, null, "Board and side");
			main.childForceExpandHeight = true;
			main.childForceExpandWidth = false;
			Ui.Size(main, flexibleHeight: 1f, flexibleWidth: 1f);
			VerticalLayoutGroup left = Ui.Column(main.transform, 8f, null, "Board column");
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f).minWidth = 0f;
			left.childForceExpandHeight = false;
			Tools(left.transform);
			RectTransform holder = Ui.Node("Board holder", left.transform);
			Ui.Size(holder, flexibleWidth: 1f, flexibleHeight: 1f);
			board = MapBoard.Make(holder, draft);
			board.NodePicked = PickNode;
			board.RoadPicked = PickRoad;
			board.ConnectTo = to => ConnectTo(to);
			board.NodeMenu = id => PlayFromNode(id);
			board.PiecePicked = PickPiece;
			board.PieceClicked = ClickedOnBoard;
			board.TryingClicks = tryingClicks;
			board.Dropped = Dropped;
			FollowRun();
			ShowOnBoard();
			UiAnchors.Register("map.board", (RectTransform)board.transform);
			ScrollRect list = Ui.List(main.transform, out RectTransform column, 12f);
			list.name = "Map side";
			LayoutElement width = Ui.Size(list, SideWidth, flexibleHeight: 1f);
			width.minWidth = SideWidth;
			side = column;
			FillSide();
			RefreshTop();
			root.gameObject.AddComponent<MapKeys>().Screen = this;
			popLayer = Ui.Stretch(Ui.Node("Popovers", page));
			LayoutRebuilder.ForceRebuildLayoutImmediate(page);
			board.Draw();
			board.Fit();
			built = true;
			if (Application.isPlaying)
			{
				app.StartCoroutine(FitOnceLaidOut(page));
			}
		}

		private System.Collections.IEnumerator FitOnceLaidOut(RectTransform page)
		{
			yield return null;
			if (board == null || page == null)
			{
				yield break;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(page);
			board.Fit();
		}

		private void Tools(Transform parent)
		{
			FlowLayout tools = SentenceView.Flow(parent, "Board tools");
			tools.wordGap = 10f;
			tools.lineGap = 8f;
			tools.childAlignment = TextAnchor.MiddleLeft;
			UiAnchors.Register("map.add_node", WorkbenchUi.Small(tools.transform, StudioText.Get("map.add_node"), () => AddNode(), ButtonKind.Primary, 120f, 42f)).name = "Add a node";
			connectButton = UiAnchors.Register("map.connect", WorkbenchUi.Small(tools.transform, StudioText.Get("map.connect"), () => StartConnecting(selectedNode), ButtonKind.Plain, 120f, 42f));
			connectButton.name = "Connect";
			Ui.WhyDisabled(connectButton, () => StudioText.Sentence(StudioText.Get("map.why.connect")));
			SceneryTools(tools.transform);
			UiAnchors.Register("map.fit", WorkbenchUi.Small(tools.transform, StudioText.Get("map.fit"), () => Zoom(0f), ButtonKind.Plain, 70f, 42f)).name = "Fit";
			WorkbenchUi.Small(tools.transform, StudioText.Get("map.zoom_out"), () => Zoom(1f / ZoomStep), ButtonKind.Plain, 42f, 42f).name = "Zoom out";
			WorkbenchUi.Small(tools.transform, StudioText.Get("map.zoom_in"), () => Zoom(ZoomStep), ButtonKind.Plain, 42f, 42f).name = "Zoom in";
			ThemedButton tryIt = UiAnchors.Register("map.try", WorkbenchUi.Small(tools.transform, StudioText.Get("map.try"), () => TryInGame(), ButtonKind.Go, 120f, 42f));
			tryIt.name = "Try in game";
		}

		/// <summary>Try in game for the adventure whose quests the map shows: at From a node with the node picked, else at Play it; with no adventure shown it says to show one. The dialog, or null.</summary>
		public AdventureTryDialog TryInGame()
		{
			if (shownAdventure == null)
			{
				Say(StudioText.Get("map.try.show_one"), true);
				return null;
			}
			return selectedNode != null ? PlayFromNode(selectedNode) : AdventureTryDialog.Open(app, draft.ModRoot, shownAdventure);
		}

		/// <summary>Zooms the board by a factor about its middle (0: Fit, the camera's box whole).</summary>
		public void Zoom(float factor)
		{
			if (board == null)
			{
				return;
			}
			if (factor <= 0f)
			{
				board.Fit();
			}
			else
			{
				board.ZoomBy(factor);
			}
		}

		/// <summary>Try in game from a node (a node's right-click, or its Play from here): the adventure shown played in the running game from that node (AdventureTryDialog at From a node); with no adventure shown, it says to show one first. The dialog, or null.</summary>
		public AdventureTryDialog PlayFromNode(string id)
		{
			if (id == null || draft.Map.NodeOf(id) == null)
			{
				return null;
			}
			if (shownAdventure == null)
			{
				Say(StudioText.Get("map.try.no_adventure", ("node", id)), true);
				return null;
			}
			return AdventureTryDialog.OpenAtNode(app, draft.ModRoot, shownAdventure, id);
		}

		/// <summary>The run going on in the game as the link's map answers it (RunFollow, asked again as the party moves), drawn over this map while it is on it (ShowRun), followed while the screen shows; LiveRun gives it to the screen too.</summary>
		private void FollowRun()
		{
			GameLink link = app?.Link;
			RunFollow follow = RunFollow.Of(link);
			if (follow == null)
			{
				return;
			}
			LiveRun = (root, map) =>
			{
				MapRun now = MapRun.FromLink(RunFollow.Of(link)?.MapJson);
				return now != null && now.Map == map ? now : null;
			};
			Action moved = null;
			moved = () =>
			{
				if (board == null || app == null || app.Page != this)
				{
					follow.Changed -= moved;
					return;
				}
				MapRun now = MapRun.FromLink(follow.MapJson);
				if (now != null && now.Map == draft.Id || run != null)
				{
					ShowRun(now);
				}
			};
			follow.Changed += moved;
		}

		/// <summary>Picks a node (null: nothing), the side column showing it from its top; while connecting, a node clicked is connected to instead.</summary>
		public void PickNode(string id)
		{
			if (connectFrom != null && id != null && id != connectFrom)
			{
				ConnectTo(id);
				return;
			}
			connectFrom = null;
			selectedNode = id != null && draft.Map.NodeOf(id) != null ? id : null;
			selectedRoad = -1;
			selectedPiece = null;
			ShowOnBoard();
			FillSide();
			ScrollSideToTop();
		}

		/// <summary>Picks a road (by index; -1: none), the side column showing it from its top.</summary>
		public void PickRoad(int road)
		{
			connectFrom = null;
			selectedRoad = road >= 0 && road < draft.Map.connections.Count ? road : -1;
			selectedNode = null;
			selectedPiece = null;
			ShowOnBoard();
			FillSide();
			ScrollSideToTop();
		}

		/// <summary>Adds a node at the board's middle (inside the camera's box) and picks it; its id.</summary>
		public string AddNode()
		{
			Rect box = board != null ? board.CameraBox() : draft.Map.bounds ?? new Rect(-10f, -6f, 20f, 12f);
			Vector2 at = board != null ? board.Middle() : box.center;
			at = new Vector2(Mathf.Clamp(at.x, box.xMin + 0.5f, box.xMax - 0.5f), Mathf.Clamp(at.y, box.yMin + 0.5f, box.yMax - 0.5f));
			string id = draft.AddNode(at);
			Say(StudioText.Get("map.said.added", ("node", id)));
			StudioEvents.Raise("map.node_added", ("node", id));
			PickNode(id);
			return id;
		}

		/// <summary>Starts connecting a road from a node: the next node clicked on the board is its other end.</summary>
		public void StartConnecting(string from)
		{
			if (from == null || draft.Map.NodeOf(from) == null)
			{
				return;
			}
			connectFrom = from;
			selectedNode = from;
			Say(StudioText.Get("map.said.connecting", ("node", from)));
			ShowOnBoard();
			RefreshTop();
		}

		/// <summary>Connects the node being connected from to another (a straight road, picked); whether a road was made.</summary>
		public bool ConnectTo(string to)
		{
			string from = connectFrom ?? selectedNode;
			connectFrom = null;
			if (from == null || !draft.Connect(from, to))
			{
				Say(StudioText.Get("map.said.not_connected", ("from", from ?? ""), ("to", to ?? "")));
				ShowOnBoard();
				return false;
			}
			Say(StudioText.Get("map.said.connected", ("from", from), ("to", to)));
			StudioEvents.Raise("map.connected", ("from", from), ("to", to));
			PickRoad(draft.Map.connections.Count - 1);
			return true;
		}

		/// <summary>Goes back one change and says so.</summary>
		public void Undo()
		{
			if (draft.Undo())
			{
				Say(StudioText.Get("map.said.undone"));
				AfterHistory();
			}
		}

		/// <summary>Does the last change undone again and says so.</summary>
		public void Redo()
		{
			if (draft.Redo())
			{
				Say(StudioText.Get("map.said.redone"));
				AfterHistory();
			}
		}

		/// <summary>Saves the map into the mod (MapDraft.Save) and says what it wrote, or why it couldn't; null when saved, else why not.</summary>
		public string Save()
		{
			if (!draft.Unsaved)
			{
				return null;
			}
			try
			{
				WorkbenchSession.FilesWritten(draft.ModRoot, draft.Save());
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				string why = ModChange.Said(failed, draft.ModRoot);
				Say(StudioText.Get("map.said.not_saved", ("why", why)), true);
				return why;
			}
			Say(StudioText.Get("map.said.saved", ("file", Relative(draft.FilePath))));
			return null;
		}

		/// <summary>Back to the mod's Adventures page (unsaved changes kept, the card saying so).</summary>
		public void Back()
		{
			board?.Forget();
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new AdventuresPage(mod));
			}
		}

		/// <summary>Reads the mod's adventures on this map again (their quests and the way they go forward).</summary>
		public void ReadAdventures()
		{
			adventures = MapAdventures.On(draft.ModRoot, draft.Id);
			if (shownAdventure == null || adventures.All(a => a.Id != shownAdventure))
			{
				shownAdventure = adventures.FirstOrDefault()?.Id;
			}
			if (!orientationChosen)
			{
				orientation = adventures.FirstOrDefault(a => a.Id == shownAdventure)?.Orientation;
			}
		}

		/// <summary>Shows the way a party goes forward (null: along each road; Horizontal; Vertical) with the arrows.</summary>
		public void ShowOrientation(string way)
		{
			orientation = way;
			orientationChosen = true;
			ShowOnBoard();
			FillSide();
		}

		/// <summary>Draws one of the adventures on this map's quests on the nodes (null: none).</summary>
		public void ShowAdventure(string id)
		{
			shownAdventure = adventures.Any(a => a.Id == id) ? id : null;
			if (!orientationChosen)
			{
				orientation = adventures.FirstOrDefault(a => a.Id == shownAdventure)?.Orientation;
			}
			ShowOnBoard();
			FillSide();
		}

		/// <summary>The run going on in the game shown over the map, or null.</summary>
		public MapRun Run => run;

		/// <summary>The seed's quests laid out on the map, or null.</summary>
		public QuestLayout.Layout Layout => layout;

		/// <summary>Draws the run going on in the game over the map (the party's node, the nodes visited, the run's quests and why) when it is on this map; null takes it away.</summary>
		public void ShowRun(MapRun shown)
		{
			run = shown != null && shown.Map == draft.Id ? shown : null;
			ShowOnBoard();
			FillSide();
		}

		/// <summary>Lays a seed's quests out on the map for the adventure shown, by the game's own draw (MapAdventures.LayOut), and draws them under the nodes; whether it could (else the screen says why).</summary>
		public bool LayOut(int laidSeed)
		{
			seed = laidSeed;
			MapAdventure adventure = adventures.FirstOrDefault(a => a.Id == shownAdventure);
			QuestLayout.Layout made = MapAdventures.LayOut(draft.ModRoot, adventure, draft.Build().Graph, laidSeed, out string problem);
			if (made == null)
			{
				Say(problem, true);
				return false;
			}
			layout = made;
			Say(StudioText.Get("map.said.laid_out", ("adventure", adventure.Id), ("seed", laidSeed.ToString(CultureInfo.InvariantCulture))));
			StudioEvents.Raise("map.seed_laid_out", ("map", draft.Id));
			ShowOnBoard();
			FillSide();
			return true;
		}

		/// <summary>Draws the assigner's lines under the nodes again in place of a seed's layout.</summary>
		public void ClearLayout()
		{
			layout = null;
			ShowOnBoard();
			FillSide();
		}

		/// <summary>Gives the map its own art from a file of the modder's (PNG, Aseprite, Krita or Photoshop: its first frame, flattened), or says why the file can't be one; whether it was given.</summary>
		public bool UseArt(string path)
		{
			ArtImage image = ArtIcon.FirstFrame(path, out string why);
			string file = Path.GetFileName(path ?? "");
			if (image == null)
			{
				string words = why == "missing" ? StudioText.Get("map.art.missing", ("file", file)) : why == "not_art" ? StudioText.Get("map.art.not_art", ("file", file)) : why == "empty" ? StudioText.Get("map.art.empty", ("file", file)) : StudioText.Get("map.art.unreadable", ("file", file));
				Say(words, true);
				return false;
			}
			draft.SetArt(image, draft.Map.pixelsPerUnit ?? 0f);
			Say(StudioText.Get("map.said.art", ("file", file)));
			StudioEvents.Raise("map.art_given", ("map", draft.Id));
			FillSide();
			return true;
		}

		private void ShowOnBoard()
		{
			if (board == null)
			{
				return;
			}
			board.SelectedNode = selectedNode;
			board.SelectedRoad = selectedRoad;
			board.SelectedPiece = selectedPiece;
			board.ConnectFrom = connectFrom;
			board.Orientation = orientation;
			board.Adventure = adventures.FirstOrDefault(a => a.Id == shownAdventure);
			MapRun live = LiveRun?.Invoke(draft.ModRoot, draft.Id);
			if (live != null && live.Map == draft.Id)
			{
				run = live;
			}
			board.Run = run;
			board.Layout = layout != null && layout.adventure == shownAdventure ? layout : null;
			board.Draw();
			if (connectButton != null)
			{
				connectButton.interactable = selectedNode != null;
			}
		}

		private void Dropped()
		{
			Say(DroppedWords(board != null ? board.Dragged : null));
			FillSide();
		}

		private string DroppedWords(string dragged)
		{
			switch (dragged)
			{
				case MapBoard.DraggedNode:
					return selectedNode != null ? StudioText.Get("map.said.moved", ("node", selectedNode)) : StudioText.Get("map.said.changed");
				case MapBoard.DraggedBend:
					return StudioText.Get("map.said.bend_moved");
				case MapBoard.DraggedStop:
					return StudioText.Get("map.said.stop_moved");
				case MapBoard.DraggedBox:
					return StudioText.Get("map.said.box_moved");
				case MapBoard.DraggedPiece:
					return selectedPiece != null ? StudioText.Get("map.said.piece_moved", ("piece", selectedPiece)) : StudioText.Get("map.said.changed");
				case MapBoard.DraggedPath:
					return StudioText.Get("map.said.path_moved");
				case MapBoard.DraggedZoom:
					return StudioText.Get("map.said.zoom");
				default:
					return StudioText.Get("map.said.changed");
			}
		}

		private void AfterChange()
		{
			if (!built)
			{
				return;
			}
			if (board == null || app != null && app.Page != this)
			{
				draft.Changed -= AfterChange;
				built = false;
				return;
			}
			if (selectedNode != null && draft.Map.NodeOf(selectedNode) == null)
			{
				selectedNode = null;
			}
			if (selectedRoad >= draft.Map.connections.Count)
			{
				selectedRoad = -1;
			}
			if (selectedPiece != null && draft.Map.PieceOf(selectedPiece) == null)
			{
				selectedPiece = null;
			}
			ShowOnBoard();
			RefreshTop();
			if (!board.Moving)
			{
				FillChecks();
			}
		}

		private void AfterHistory()
		{
			FillSide();
		}

		private void RefreshTop()
		{
			if (undoButton == null)
			{
				return;
			}
			undoButton.interactable = draft.CanUndo;
			redoButton.interactable = draft.CanRedo;
			saveButton.interactable = draft.Unsaved;
			if (status != null)
			{
				string state = draft.IsNew ? StudioText.Get("map.status.new") : draft.Unsaved ? StudioText.Get("map.status.unsaved") : StudioText.Get("map.status.saved");
				status.text = said == null ? state : draft.Unsaved ? StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(said)), ("second", StudioText.Sentence(state))) : StudioText.Sentence(said);
			}
		}

		private void Say(string text, bool problem = false)
		{
			said = text;
			RefreshTop();
			if (problem)
			{
				app?.LinkBar?.Say(StudioText.Sentence(text), true);
			}
		}

		private void ScrollSideToTop()
		{
			if (side != null)
			{
				side.anchoredPosition = new Vector2(side.anchoredPosition.x, 0f);
			}
		}

		/// <summary>Lays the side column out again: the picked piece's card, node's or road's settings (first, when one is picked), the map's scenery, the map's settings, the live run, the checks.</summary>
		public void FillSide()
		{
			if (side == null)
			{
				return;
			}
			Clear(side);
			popover?.Close();
			popover = null;
			if (selectedPiece != null && draft.Map.PieceOf(selectedPiece) != null)
			{
				PieceCard.Fill(side, this, selectedPiece);
			}
			else if (selectedNode != null && draft.Map.NodeOf(selectedNode) != null)
			{
				NodeSettings();
			}
			else if (selectedRoad >= 0 && selectedRoad < draft.Map.connections.Count)
			{
				RoadSettings();
			}
			else
			{
				VerticalLayoutGroup none = WordsUi.Card(side, "Picked");
				WordsUi.Heading(none.transform, StudioText.Get("map.section.picked"));
				WordsUi.Note(none.transform, StudioText.Get("map.picked.none"));
			}
			SceneryCard();
			MapSettings();
			RunSettings();
			VerticalLayoutGroup card = WordsUi.Card(side, "Checks");
			UiAnchors.Register("map.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("map.section.checks"));
			checks = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
		}

		private void NodeSettings()
		{
			MapSpec.Node node = draft.Map.NodeOf(selectedNode);
			string id = node.id;
			VerticalLayoutGroup card = WordsUi.Card(side, "Node");
			UiAnchors.Register("map.node", card);
			WordsUi.Heading(card.transform, StudioText.Get("map.node.heading", ("node", id))).name = "Node heading";
			WordsUi.Note(card.transform, StudioText.Get("map.node.id"));
			TMP_InputField idField = Ui.TextField(card.transform, StudioText.Get("map.node.id_hint"), id, null);
			idField.name = "Node id";
			idField.onEndEdit.AddListener(typed => Rename(id, typed));
			UiAnchors.Register("map.node_id", idField);
			WordsUi.Note(card.transform, StudioText.Get("map.node.place"));
			HorizontalLayoutGroup place = Ui.Row(card.transform, 8f, null, "Place");
			place.childAlignment = TextAnchor.MiddleLeft;
			foreach ((string axis, float value) in new[] { ("x", node.position.x), ("y", node.position.y) })
			{
				string which = axis;
				Ui.Text(place.transform, axis, WordsUi.TextSize, true, "text").name = "Axis " + axis;
				TMP_InputField field = Ui.TextField(place.transform, StudioText.Get("map.node.place_hint"), Number(value), null);
				field.name = "Node " + axis;
				Ui.Size(field, 140f, 40f);
				field.onEndEdit.AddListener(text =>
				{
					if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float typed))
					{
						FillSide();
						return;
					}
					MapSpec.Node now = draft.Map.NodeOf(id);
					if (now != null)
					{
						draft.MoveNode(id, which == "x" ? new Vector2(typed, now.position.y) : new Vector2(now.position.x, typed));
						StudioEvents.Raise("map.node_moved", ("node", id));
						FillSide();
					}
				});
				if (which == "x")
				{
					UiAnchors.Register("map.node_x", field);
				}
			}
			FlowLayout buttons = WordsUi.Chips(card.transform, "Node buttons");
			UiAnchors.Register("map.connect_from", WorkbenchUi.Small(buttons.transform, StudioText.Get("map.node.connect"), () => StartConnecting(id), ButtonKind.Plain, 160f, 40f)).name = "Connect to another";
			if (shownAdventure != null)
			{
				UiAnchors.Register("map.play_from", WorkbenchUi.Small(buttons.transform, StudioText.Get("map.try.from_here"), () => PlayFromNode(id), ButtonKind.Go, 200f, 40f)).name = "Play from here in the game";
			}
			WorkbenchUi.Small(buttons.transform, StudioText.Get("map.node.remove"), () =>
			{
				if (draft.RemoveNode(id))
				{
					Say(StudioText.Get("map.said.removed", ("node", id)));
					PickNode(null);
				}
			}, ButtonKind.Danger, 140f, 40f).name = "Take it off";
			List<MapSpec.Road> roads = draft.Map.connections.Where(r => r.from == id || r.to == id).ToList();
			WordsUi.Note(card.transform, roads.Count == 0 ? StudioText.Get("map.node.no_roads") : StudioText.Get("map.node.roads", ("roads", string.Join(", ", roads.Select(r => r.from == id ? r.to : r.from)))));
			MapRun.Node onRun = run?.NodeOf(id);
			if (onRun != null)
			{
				WordsUi.Note(card.transform, StudioText.Get("map.node.run", ("adventure", run.Adventure ?? "")));
				Ui.Text(card.transform, StudioText.Get("map.node.quest_why", ("quest", onRun.Quest ?? ""), ("why", WhyWords(onRun.Why))), WordsUi.TextSize, false, "text").name = "Run quest";
			}
			RoadAssignerLogger.RoadQuestAssignedLog laid = run == null && layout != null && layout.adventure == shownAdventure ? layout.nodes.FirstOrDefault(n => n.nodeId == id) : null;
			if (laid != null)
			{
				WordsUi.Note(card.transform, StudioText.Get("map.node.seed", ("seed", layout.seed.ToString(CultureInfo.InvariantCulture))));
				Ui.Text(card.transform, StudioText.Get("map.node.quest_why", ("quest", laid.questId ?? ""), ("why", WhyWords(laid.why))), WordsUi.TextSize, false, "text").name = "Seed quest";
			}
			MapAdventure adventure = adventures.FirstOrDefault(a => a.Id == shownAdventure);
			if (adventure != null)
			{
				MapNodeQuests quests = adventure.QuestsOf(id);
				WordsUi.Note(card.transform, StudioText.Get("map.node.quests", ("adventure", adventure.Id)));
				string line = quests == null ? StudioText.Get("map.node.quests_none") : quests.Forced != null ? StudioText.Get("map.node.forced", ("quest", quests.Forced)) : quests.Quests.Count > 0 ? StudioText.Get("map.node.picks", ("quests", string.Join(", ", quests.Quests))) : (quests.Default ? StudioText.Get("map.node.default_group", ("group", quests.Group ?? "")) : StudioText.Get("map.node.group", ("group", quests.Group ?? "")));
				Ui.Text(card.transform, line, WordsUi.TextSize, false, "text").name = "Node quests";
				if (id == adventure.Start || id == adventure.Boss)
				{
					WordsUi.Note(card.transform, id == adventure.Start ? StudioText.Get("map.node.is_start", ("adventure", adventure.Id)) : StudioText.Get("map.node.is_boss", ("adventure", adventure.Id)));
				}
			}
		}

		private void RoadSettings()
		{
			int index = selectedRoad;
			MapSpec.Road road = draft.Map.connections[index];
			VerticalLayoutGroup card = WordsUi.Card(side, "Road");
			UiAnchors.Register("map.road", card);
			WordsUi.Heading(card.transform, StudioText.Get("map.road.heading", ("from", road.from), ("to", road.to))).name = "Road heading";
			int bends = Math.Max(0, road.points.Count - 2);
			WordsUi.Note(card.transform, StudioText.Plural("map.road.bends", bends));
			FlowLayout buttons = WordsUi.Chips(card.transform, "Road buttons");
			UiAnchors.Register("map.add_bend", WorkbenchUi.Small(buttons.transform, StudioText.Get("map.road.add_bend"), () => AddBend(index), ButtonKind.Plain, 120f, 40f)).name = "Add a bend";
			UiAnchors.Register("map.straighten", WorkbenchUi.Small(buttons.transform, StudioText.Get("map.road.straighten"), () =>
			{
				if (draft.Straighten(index))
				{
					Say(StudioText.Get("map.said.straightened", ("from", road.from), ("to", road.to)));
					StudioEvents.Raise("map.straightened", ("map", draft.Id));
				}
				FillSide();
			}, ButtonKind.Plain, 120f, 40f)).name = "Straighten";
			UiAnchors.Register("map.turn_around", WorkbenchUi.Small(buttons.transform, StudioText.Get("map.road.turn_around"), () =>
			{
				if (draft.TurnAround(index))
				{
					Say(StudioText.Get("map.said.turned", ("from", draft.Map.connections[index].from), ("to", draft.Map.connections[index].to)));
					StudioEvents.Raise("map.turned_around", ("map", draft.Id));
				}
				FillSide();
			}, ButtonKind.Plain, 120f, 40f)).name = "Turn around";
			WordsUi.Note(card.transform, StudioText.Get("map.road.bend_note"));
			WordsUi.Note(card.transform, StudioText.Get("map.road.stops"));
			List<float> stops = MapDraft.StopsOf(road);
			UiAnchors.Register("map.stop_count", WordsUi.Stepper(card.transform, stops.Count.ToString(CultureInfo.InvariantCulture), step =>
			{
				draft.SetStopCount(index, Math.Max(0, Math.Min(9, MapDraft.StopsOf(draft.Map.connections[index]).Count + step)));
				StudioEvents.Raise("map.stops_changed", ("map", draft.Id));
				FillSide();
			})).name = "Stop count";
			(List<MapNode> chain, List<Vector2> path)? game = MapBoard.OnGraph(draft.Build().Graph, road);
			for (int s = 0; s < stops.Count; s++)
			{
				int stop = s;
				HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Stop " + s);
				row.childAlignment = TextAnchor.MiddleLeft;
				string name = game != null && s + 1 < game.Value.chain.Count - 1 ? game.Value.chain[s + 1].nodeId : "?";
				TextMeshProUGUI named = Ui.Text(row.transform, name, WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
				named.name = "Stop name";
				named.richText = false;
				Ui.Size(named, flexibleWidth: 1f).minWidth = 0f;
				TMP_InputField share = Ui.TextField(row.transform, StudioText.Get("map.road.stop_hint"), Number(stops[s]), null);
				share.name = "Stop share " + s;
				Ui.Size(share, 110f, 40f);
				share.onEndEdit.AddListener(text =>
				{
					if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float typed))
					{
						List<float> now = new List<float>(MapDraft.StopsOf(draft.Map.connections[index]));
						if (stop < now.Count)
						{
							now[stop] = typed;
							draft.SetStops(index, now);
							StudioEvents.Raise("map.stops_changed", ("map", draft.Id));
						}
					}
					FillSide();
				});
			}
			WordsUi.Note(card.transform, StudioText.Get("map.road.stops_note"));
			if (draft.RoadsKind != null)
			{
				bool drawn = road.road ?? true;
				UiAnchors.Register("map.road_drawn", WordsUi.Choice(card.transform, StudioText.Get("map.road.not_drawn"), !drawn, () =>
				{
					draft.SetRoadDrawn(index, !drawn);
					Say(drawn ? StudioText.Get("map.said.road_hidden", ("from", road.from), ("to", road.to)) : StudioText.Get("map.said.road_shown", ("from", road.from), ("to", road.to)));
					StudioEvents.Raise("map.roads_changed", ("map", draft.Id));
					FillSide();
				})).name = "No road drawn";
				WordsUi.Note(card.transform, StudioText.Get("map.road.not_drawn_note"));
			}
			WorkbenchUi.Small(card.transform, StudioText.Get("map.road.remove"), () =>
			{
				string from = road.from;
				string to = road.to;
				if (draft.RemoveRoad(index))
				{
					Say(StudioText.Get("map.said.road_removed", ("from", from), ("to", to)));
					PickRoad(-1);
				}
			}, ButtonKind.Danger, 160f, 40f).name = "Take the road off";
		}

		/// <summary>Adds a bend in the middle of a road's longest stretch and picks the road; the bend's index, or -1.</summary>
		public int AddBend(int road)
		{
			if (road < 0 || road >= draft.Map.connections.Count)
			{
				return -1;
			}
			List<Vector2> points = draft.Ends(draft.Map.connections[road]);
			int longest = 0;
			for (int k = 1; k < points.Count - 1; k++)
			{
				if (Vector2.Distance(points[k], points[k + 1]) > Vector2.Distance(points[longest], points[longest + 1]))
				{
					longest = k;
				}
			}
			Vector2 middle = (points[longest] + points[longest + 1]) / 2f;
			Vector2 way = points[longest + 1] - points[longest];
			Vector2 aside = new Vector2(-way.y, way.x).normalized * Mathf.Min(1.5f, way.magnitude * 0.2f);
			int made = draft.AddBend(road, middle + aside);
			if (made >= 0)
			{
				Say(StudioText.Get("map.said.bend"));
				StudioEvents.Raise("map.bend_added", ("map", draft.Id));
			}
			PickRoad(road);
			return made;
		}

		private void Rename(string id, string typed)
		{
			string why = draft.RenameNode(id, typed);
			if (why != null)
			{
				Say(why, true);
				FillSide();
				return;
			}
			string to = (typed ?? "").Trim();
			if (to.Length > 0 && to != id)
			{
				Say(StudioText.Get("map.said.renamed", ("from", id), ("to", to)));
				StudioEvents.Raise("map.node_renamed", ("node", to));
				selectedNode = to;
				ShowOnBoard();
				FillSide();
			}
		}

		private void MapSettings()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "This map");
			WordsUi.Heading(card.transform, StudioText.Get("map.section.map"));
			WordsUi.Note(card.transform, StudioText.Get("map.base"));
			HorizontalLayoutGroup baseRow = Ui.Row(card.transform, 8f, null, "Base");
			baseRow.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI baseName = Ui.Text(baseRow.transform, MapName(draft.Map.Base), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			baseName.name = "Base name";
			Ui.Size(baseName, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("map.base", WorkbenchUi.Small(baseRow.transform, StudioText.Get("map.base.pick"), () => app?.ShowDialog(new GameMapPickerDialog(StudioText.Get("map.base.pick_title"), StudioText.Get("map.base.pick_text"), picked =>
			{
				draft.SetBase(picked);
				Say(StudioText.Get("map.said.base", ("map", MapName(picked))));
				FillSide();
			})), ButtonKind.Plain, 100f, 40f)).name = "Pick the base";
			WordsUi.Note(card.transform, StudioText.Get("map.base.note"));
			WordsUi.Note(card.transform, StudioText.Get("map.art"));
			string art = draft.Map.IsPlain ? StudioText.Get("map.art.plain") : draft.Map.background == null ? StudioText.Get("map.art.base") : draft.ArtPending ? StudioText.Get("map.art.read", ("name", draft.Map.background)) : StudioText.Get("map.art.own", ("name", draft.Map.background));
			Ui.Text(card.transform, art, WordsUi.TextSize, true, "text").name = "Map art";
			FlowLayout artButtons = WordsUi.Chips(card.transform, "Art buttons");
			UiAnchors.Register("map.art", WorkbenchUi.Small(artButtons.transform, StudioText.Get("map.art.pick"), () => FilePicker.Pick(app, FileUse.ArtPicture(draft.ModRoot, null), path => UseArt(path)), ButtonKind.Plain, 120f, 40f)).name = "Map picture";
			if (!draft.Map.IsPlain)
			{
				UiAnchors.Register("map.art_plain", WorkbenchUi.Small(artButtons.transform, StudioText.Get("map.art.use_plain"), () =>
				{
					draft.SetPlain(true);
					Say(StudioText.Get("map.said.plain"));
					StudioEvents.Raise("map.plain_changed", ("map", draft.Id));
					FillSide();
				}, ButtonKind.Plain, 150f, 40f)).name = "A plain surface";
			}
			if (draft.Map.background != null || draft.Map.IsPlain)
			{
				WorkbenchUi.Small(artButtons.transform, StudioText.Get("map.art.use_base"), () =>
				{
					if (draft.Map.IsPlain)
					{
						draft.SetPlain(false);
					}
					draft.ClearArt();
					FillSide();
				}, ButtonKind.Plain, 120f, 40f).name = "The base's art";
			}
			if (draft.Map.background != null)
			{
				WordsUi.Note(card.transform, StudioText.Get("map.art.size"));
				TMP_InputField size = Ui.TextField(card.transform, StudioText.Get("map.art.size_hint"), draft.Map.pixelsPerUnit.HasValue ? Number(draft.Map.pixelsPerUnit.Value) : "", null);
				size.name = "Pixels per unit";
				size.onEndEdit.AddListener(text =>
				{
					float value = float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float typed) ? typed : 0f;
					draft.SetPixelsPerUnit(value);
					FillSide();
				});
				ThemedButton keep = WordsUi.Choice(card.transform, StudioText.Get("map.art.keep"), draft.Map.keepDecorations ?? false, () =>
				{
					draft.SetKeepDecorations(!(draft.Map.keepDecorations ?? false));
					FillSide();
				});
				keep.name = "Keep the base's scenery";
			}
			WordsUi.Note(card.transform, StudioText.Get("map.music"));
			TMP_InputField music = Ui.TextField(card.transform, StudioText.Get("map.music.hint"), draft.Map.music ?? "", null);
			music.name = "Map music";
			music.onEndEdit.AddListener(text =>
			{
				draft.SetMusic(text);
				FillSide();
			});
			WordsUi.Note(card.transform, StudioText.Get("map.music.note"));
			WordsUi.Note(card.transform, StudioText.Get("map.box"));
			Rect? box = draft.Map.bounds;
			Ui.Text(card.transform, box.HasValue ? StudioText.Get("map.box.own", ("left", Number(box.Value.xMin)), ("right", Number(box.Value.xMax)), ("bottom", Number(box.Value.yMin)), ("top", Number(box.Value.yMax))) : StudioText.Get("map.box.base"), WordsUi.TextSize, true, "text").name = "Camera box";
			FlowLayout boxButtons = WordsUi.Chips(card.transform, "Box buttons");
			UiAnchors.Register("map.fit_box", WorkbenchUi.Small(boxButtons.transform, StudioText.Get("map.box.fit"), () =>
			{
				if (draft.FitBounds())
				{
					Say(StudioText.Get("map.said.box_fit"));
					StudioEvents.Raise("map.box_changed", ("map", draft.Id));
				}
				FillSide();
			}, ButtonKind.Plain, 120f, 40f)).name = "Fit to the nodes";
			if (box.HasValue)
			{
				WorkbenchUi.Small(boxButtons.transform, StudioText.Get("map.box.use_base"), () =>
				{
					draft.SetBounds(null);
					FillSide();
				}, ButtonKind.Plain, 120f, 40f).name = "The base's box";
			}
			WordsUi.Note(card.transform, StudioText.Get("map.box.note"));
			ZoomSettings(card.transform);
			RoadsCard(card.transform);
			WordsUi.Note(card.transform, StudioText.Get("map.forward"));
			FlowLayout ways = WordsUi.Chips(card.transform, "Forward");
			foreach (string way in Orientations)
			{
				string chosen = way;
				ThemedButton chip = WordsUi.Choice(ways.transform, OrientationName(way), orientation == way, () => ShowOrientation(chosen));
				chip.name = "Forward " + (way ?? "along roads");
				if (way == "Horizontal")
				{
					UiAnchors.Register("map.forward", chip);
				}
			}
			WordsUi.Note(card.transform, StudioText.Get("map.forward.note"));
			WordsUi.Note(card.transform, StudioText.Get("map.adventures"));
			if (adventures.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("map.adventures.none"), WordsUi.TextSize, false, "text").name = "No adventures";
			}
			else
			{
				FlowLayout shown = WordsUi.Chips(card.transform, "Adventures shown");
				foreach (MapAdventure adventure in adventures)
				{
					string id = adventure.Id;
					WordsUi.Choice(shown.transform, id, shownAdventure == id, () => ShowAdventure(id)).name = "Show " + id;
				}
				WordsUi.Choice(shown.transform, StudioText.Get("map.adventures.hide"), shownAdventure == null, () => ShowAdventure(null)).name = "Show no quests";
				if (shownAdventure != null)
				{
					WordsUi.Note(card.transform, StudioText.Get("map.seed"));
					HorizontalLayoutGroup seedRow = Ui.Row(card.transform, 8f, null, "Seed");
					seedRow.childAlignment = TextAnchor.MiddleLeft;
					TMP_InputField seedField = Ui.TextField(seedRow.transform, StudioText.Get("map.seed.hint"), seed.ToString(CultureInfo.InvariantCulture), null);
					seedField.name = "Seed field";
					Ui.Size(seedField, 140f, 40f);
					seedField.onEndEdit.AddListener(text =>
					{
						if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed))
						{
							seed = typed;
						}
					});
					UiAnchors.Register("map.lay_out", WorkbenchUi.Small(seedRow.transform, StudioText.Get("map.seed.lay_out"), () => LayOut(seed), ButtonKind.Plain, 110f, 40f)).name = "Lay out";
					if (layout != null)
					{
						WorkbenchUi.Small(seedRow.transform, StudioText.Get("map.seed.clear"), ClearLayout, ButtonKind.Plain, 150f, 40f).name = "The assigner's lines";
					}
					WordsUi.Note(card.transform, layout != null ? StudioText.Get("map.seed.shown", ("seed", layout.seed.ToString(CultureInfo.InvariantCulture))) : StudioText.Get("map.seed.note"));
				}
			}
		}

		private void RunSettings()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Live run");
			WordsUi.Heading(card.transform, StudioText.Get("map.section.run"));
			if (run == null)
			{
				WordsUi.Note(card.transform, StudioText.Get("map.run.later")).name = "No run";
				return;
			}
			Ui.Text(card.transform, StudioText.Get("map.run.at", ("adventure", run.Adventure ?? ""), ("seed", run.Seed.ToString(CultureInfo.InvariantCulture)), ("node", run.Party ?? "")), WordsUi.TextSize, true, "text").name = "Run line";
			WordsUi.Note(card.transform, StudioText.Plural("map.run.visited", run.Nodes.Count(n => n.Visited)));
			WorkbenchUi.Small(card.transform, StudioText.Get("map.run.hide"), () => ShowRun(null), ButtonKind.Plain, 160f, 40f).name = "Hide the run";
		}

		private void FillChecks()
		{
			if (checks == null)
			{
				return;
			}
			Clear(checks);
			List<MapProblem> found = MapChecks.Of(draft, adventures);
			if (found.Count == 0)
			{
				WordsUi.Note(checks, StudioText.Get("map.checks.none")).name = "No problems";
				return;
			}
			foreach (MapProblem problem in found)
			{
				HorizontalLayoutGroup row = Ui.Row(checks, 8f, null, problem.Error ? "Error" : "Warning");
				row.childAlignment = TextAnchor.UpperLeft;
				Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(problem.Error ? "error" : "slotStatus"));
				Ui.Size(mark, 18f, 18f);
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(problem.Text), WordsUi.TextSize, false, "text");
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			}
		}

		/// <summary>Why a node got its quest in words (the game's reasons: forced, group, extra, default, unlisted, other).</summary>
		public static string WhyWords(string why)
		{
			switch (why)
			{
				case "forced": return StudioText.Get("map.why_quest.forced");
				case "group": return StudioText.Get("map.why_quest.group");
				case "extra": return StudioText.Get("map.why_quest.extra");
				case "default": return StudioText.Get("map.why_quest.default");
				case "unlisted": return StudioText.Get("map.why_quest.unlisted");
				default: return StudioText.Get("map.why_quest.other");
			}
		}

		/// <summary>A way forward in words.</summary>
		public static string OrientationName(string way)
		{
			return way == "Horizontal" ? StudioText.Get("map.forward.horizontal") : way == "Vertical" ? StudioText.Get("map.forward.vertical") : StudioText.Get("map.forward.roads");
		}

		/// <summary>A game map's name in words with its prefab's name (the adventures' maps by their region), or the name alone.</summary>
		public static string MapName(string map)
		{
			string words = GameMapWords(map);
			return words == null ? map : StudioText.Get("map.game_named", ("words", words), ("map", map));
		}

		/// <summary>One of the adventures' maps in words (its region), or null for another map.</summary>
		public static string GameMapWords(string map)
		{
			switch (map)
			{
				case "MapTutorial": return StudioText.Get("map.game.tutorial");
				case "MapContentZogMapWIP": return StudioText.Get("map.game.forest");
				case "MapContentMountains": return StudioText.Get("map.game.mountains");
				case "MapContentWasteland": return StudioText.Get("map.game.wasteland");
				case "MapSilveroak": return StudioText.Get("map.game.silveroak");
				case "MapTrollTavern": return StudioText.Get("map.game.troll_tavern");
				default: return null;
			}
		}

		private string Relative(string path)
		{
			string root = Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}

		private static string Number(float value)
		{
			return value.ToString("0.###", CultureInfo.InvariantCulture);
		}

		private static string KeyOf(string modRoot, string id)
		{
			return Path.GetFullPath(modRoot) + "|" + id;
		}

		private static void Clear(RectTransform parent)
		{
			for (int i = parent.childCount - 1; i >= 0; i--)
			{
				GameObject child = parent.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(child);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(child);
				}
			}
		}

		/// <summary>Ctrl+Z undoes, Ctrl+Shift+Z or Ctrl+Y redoes, Ctrl+S saves, Delete takes the picked node or road off, Escape stops connecting, while nothing is typed into and no dialog is open; whether it used the event.</summary>
		public bool Key(Event pressed)
		{
			if (pressed == null || pressed.type != EventType.KeyDown)
			{
				return false;
			}
			if (!Application.isPlaying || app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys)
			{
				return false;
			}
			GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField typing = focused != null ? focused.GetComponent<TMP_InputField>() : null;
			if (typing != null && typing.isFocused)
			{
				return false;
			}
			bool control = pressed.control || pressed.command;
			if (control && (pressed.keyCode == KeyCode.Z || pressed.keyCode == KeyCode.Y))
			{
				if (pressed.keyCode == KeyCode.Y || pressed.shift)
				{
					Redo();
				}
				else
				{
					Undo();
				}
				return true;
			}
			if (control && pressed.keyCode == KeyCode.S)
			{
				Save();
				return true;
			}
			if (!control && pressed.keyCode == KeyCode.Escape && connectFrom != null)
			{
				connectFrom = null;
				ShowOnBoard();
				return true;
			}
			if (!control && pressed.keyCode == KeyCode.Delete && selectedPiece != null)
			{
				Remove(selectedPiece);
				return true;
			}
			if (!control && pressed.keyCode == KeyCode.Delete)
			{
				if (selectedNode != null && draft.RemoveNode(selectedNode))
				{
					Say(StudioText.Get("map.said.removed", ("node", selectedNode)));
					PickNode(null);
					return true;
				}
				if (selectedRoad >= 0 && draft.RemoveRoad(selectedRoad))
				{
					PickRoad(-1);
					return true;
				}
			}
			return false;
		}
	}

	/// <summary>Hands its map screen the key events.</summary>
	public sealed class MapKeys : MonoBehaviour
	{
		/// <summary>The screen it hands them to.</summary>
		public MapScreen Screen;

		private void OnGUI()
		{
			if (Screen != null && Screen.Key(Event.current))
			{
				Event.current.Use();
			}
		}
	}
}
