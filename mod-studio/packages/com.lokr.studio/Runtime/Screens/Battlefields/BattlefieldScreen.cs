using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Adventures;
using Lokr.Studio.Battlefields;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The battlefield screen (L3): one of a mod's battlefields drawn live on its board by the game's own builder (BattlefieldBoard: the real battlefield, its hexes as the fight lays them out, the variant's props, the scenery's pieces, the party's places and the enemies, the named positions), with tools to pick and drag, paint hexes walkable, blocked or into a tag, add the party's places, enemies, named positions, the game's props and props of your own pictures, and scenery pieces (+ Picture, + Effect, + Sound), Fit and zoom; beside it the picked thing's card (a piece's by K5's PieceCard with where it is drawn; a spawn's, a prop's, a position's), the battlefield's settings (its ground: plain, your picture or a game battlefield's art; its variants; its tags; its parallax edges), its scenery, and what the game's own checks find (ModBoards.Check). Every change one step of Undo (Ctrl+Z, Ctrl+Y); Save writes board.json and its pictures in the game's format (BattlefieldDraft). Unsaved changes are kept while the program runs.</summary>
	public sealed partial class BattlefieldScreen : StudioPage, IModPage
	{
		/// <summary>The side column's width.</summary>
		public const float SideWidth = 470f;

		/// <summary>How much the zoom buttons zoom by.</summary>
		public const float ZoomStep = 1.25f;

		private static readonly Dictionary<string, BattlefieldDraft> kept = new Dictionary<string, BattlefieldDraft>(StringComparer.Ordinal);

		private readonly BattlefieldDraft draft;

		private StudioApp app;

		private BattlefieldBoard board;

		private RectTransform side;

		private RectTransform checks;

		private TextMeshProUGUI status;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private ThemedButton saveButton;

		private readonly Dictionary<string, ThemedButton> toolButtons = new Dictionary<string, ThemedButton>(StringComparer.Ordinal);

		private BattlefieldPick selected;

		private string said;

		private bool built;

		private int variant;

		private string tool = BattlefieldBoard.Picking;

		private string tag;

		private bool showProps;

		private string floorTile;

		private ThemedButton propsButton;

		/// <summary>The screen of a battlefield being changed (kept while the program runs).</summary>
		public BattlefieldScreen(BattlefieldDraft draft)
		{
			this.draft = draft;
			kept[KeyOf(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The battlefield changed here.</summary>
		public BattlefieldDraft Draft => draft;

		/// <summary>The board, once laid out.</summary>
		public BattlefieldBoard Board => board;

		/// <summary>What is picked, or null.</summary>
		public BattlefieldPick Selected => selected;

		/// <summary>The variant shown (its index among the file's).</summary>
		public int VariantShown => variant;

		/// <summary>The tool on (BattlefieldBoard.Picking, PaintWalkable, PaintBlocked, PaintTag).</summary>
		public string Tool => tool;

		/// <summary>What the screen said last about a change, or null.</summary>
		public string Said => said;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>What the bar says: the battlefield's name.</summary>
		public override string Title => StudioText.Get("battlefield.title", ("battlefield", draft.Id));

		/// <summary>A tutorial's card docks beside it, as on the other screens with a board.</summary>
		public override bool DocksCard => true;

		/// <summary>The draft kept for one of a mod's battlefields (changed and not saved, or open before), or null.</summary>
		public static BattlefieldDraft Kept(string modRoot, string id)
		{
			return kept.TryGetValue(KeyOf(modRoot, id), out BattlefieldDraft found) ? found : null;
		}

		/// <summary>The drafts kept for a mod's battlefields.</summary>
		public static IEnumerable<BattlefieldDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets a kept draft.</summary>
		public static void Forget(string modRoot, string id)
		{
			kept.Remove(KeyOf(modRoot, id));
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
		}

		/// <summary>Opens one of a mod's battlefields by name (its kept draft, else read from its board.json); one that can't be read is said on the bar instead (null).</summary>
		public static BattlefieldScreen Open(StudioApp app, string modRoot, string id)
		{
			BattlefieldDraft found = Kept(modRoot, id);
			if (found == null)
			{
				try
				{
					found = BattlefieldDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("battlefield.open_failed", ("battlefield", id), ("why", exception.Message)), true);
					return null;
				}
			}
			BattlefieldScreen screen = new BattlefieldScreen(found);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Lays out the top row (back, the battlefield's name and file, Undo, Redo, Save), what happened last, the board with its tools, and the side column.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			draft.Changed -= AfterChange;
			draft.Changed += AfterChange;
			VerticalLayoutGroup root = Ui.Column(page, 10f, null, "Battlefield screen");
			Ui.Stretch((RectTransform)root.transform);
			root.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(root.transform, 12f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, StudioText.Get("battlefield.back"), Back, ButtonKind.Plain, 120f, 44f)).name = "Back to Adventures";
			VerticalLayoutGroup words = Ui.Column(top.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI title = Ui.Text(words.transform, draft.Id, 30f, true, "onBackground");
			title.name = "Battlefield name";
			title.richText = false;
			TextLines.Cap(title, 1);
			TextMeshProUGUI file = Ui.Text(words.transform, StudioText.Get("battlefield.file", ("file", Relative(draft.FilePath))), Ui.BodySize - 2f, false, "onBackgroundMuted");
			file.name = "Battlefield file";
			file.richText = false;
			TextLines.Cap(file, 1);
			undoButton = WorkbenchUi.Small(top.transform, StudioText.Get("battlefield.undo"), Undo, ButtonKind.Plain, 80f, 44f);
			undoButton.name = "Undo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("battlefield.why.no_undo")));
			redoButton = WorkbenchUi.Small(top.transform, StudioText.Get("battlefield.redo"), Redo, ButtonKind.Plain, 80f, 44f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("battlefield.why.no_redo")));
			saveButton = UiAnchors.Register("battlefield.save", WorkbenchUi.Small(top.transform, StudioText.Get("battlefield.save"), () => Save(), ButtonKind.Primary, 120f, 44f));
			saveButton.name = "Save";
			Ui.WhyDisabled(saveButton, () => StudioText.Sentence(StudioText.Get("common.nothing_to_save")));
			status = Ui.Text(root.transform, "", Ui.BodySize - 2f, true, "onBackground");
			status.name = "Battlefield status";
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
			board = BattlefieldBoard.Make(holder, draft);
			board.Variant = variant;
			board.Tool = tool;
			board.Tag = tag;
			board.ShowProps = showProps;
			board.FloorTile = floorTile;
			board.Picked = Pick;
			board.Done = kind => AfterStroke(kind);
			UiAnchors.Register("battlefield.board", (RectTransform)board.transform);
			ScrollRect list = Ui.List(main.transform, out RectTransform column, 12f);
			list.name = "Battlefield side";
			LayoutElement width = Ui.Size(list, SideWidth, flexibleHeight: 1f);
			width.minWidth = SideWidth;
			side = column;
			popLayer = Ui.Stretch(Ui.Node("Popovers", page));
			root.gameObject.AddComponent<BattlefieldKeys>().Screen = this;
			LayoutRebuilder.ForceRebuildLayoutImmediate(page);
			board.Draw();
			board.Fit();
			FillSide();
			RefreshTop();
			RefreshTools();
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
			toolButtons[BattlefieldBoard.Picking] = UiAnchors.Register("battlefield.tool.pick", ToolButton(tools.transform, BattlefieldBoard.Picking, StudioText.Get("battlefield.tool.pick"), "Pick"));
			toolButtons[BattlefieldBoard.PaintWalkable] = UiAnchors.Register("battlefield.tool.walkable", ToolButton(tools.transform, BattlefieldBoard.PaintWalkable, StudioText.Get("battlefield.tool.walkable"), "Paint walkable"));
			toolButtons[BattlefieldBoard.PaintBlocked] = UiAnchors.Register("battlefield.tool.blocked", ToolButton(tools.transform, BattlefieldBoard.PaintBlocked, StudioText.Get("battlefield.tool.blocked"), "Paint blocked"));
			UiAnchors.Register("battlefield.add_hero", WorkbenchUi.Small(tools.transform, StudioText.Get("battlefield.add_hero"), () => AddHero(), ButtonKind.Plain, 120f, 42f)).name = "Add a party place";
			UiAnchors.Register("battlefield.add_enemy", WorkbenchUi.Small(tools.transform, StudioText.Get("battlefield.add_enemy"), () => PickEnemy(), ButtonKind.Plain, 120f, 42f)).name = "Add an enemy";
			UiAnchors.Register("battlefield.add_position", WorkbenchUi.Small(tools.transform, StudioText.Get("battlefield.add_position"), () => AddPosition(), ButtonKind.Plain, 120f, 42f)).name = "Add a position";
			propsButton = UiAnchors.Register("battlefield.props", WorkbenchUi.Small(tools.transform, StudioText.Get("battlefield.props"), () => ShowProps(!showProps), showProps ? ButtonKind.Primary : ButtonKind.Plain, 130f, 42f));
			propsButton.name = "Move props";
			UiAnchors.Register("battlefield.add_prop", WorkbenchUi.Small(tools.transform, StudioText.Get("battlefield.add_prop"), () => PickProp(), ButtonKind.Plain, 120f, 42f)).name = "Add a game prop";
			UiAnchors.Register("battlefield.add_image_prop", WorkbenchUi.Small(tools.transform, StudioText.Get("battlefield.add_image_prop"), () => FilePicker.Pick(app, MapScreen.ScenePictureUse(draft.ModRoot), path => AddImageProp(path)), ButtonKind.Plain, 150f, 42f)).name = "Add a prop of a picture";
			SceneryTools(tools.transform);
			UiAnchors.Register("battlefield.fit", WorkbenchUi.Small(tools.transform, StudioText.Get("battlefield.fit"), () => Zoom(0f), ButtonKind.Plain, 70f, 42f)).name = "Fit";
			WorkbenchUi.Small(tools.transform, StudioText.Get("battlefield.zoom_out"), () => Zoom(1f / ZoomStep), ButtonKind.Plain, 42f, 42f).name = "Zoom out";
			WorkbenchUi.Small(tools.transform, StudioText.Get("battlefield.zoom_in"), () => Zoom(ZoomStep), ButtonKind.Plain, 42f, 42f).name = "Zoom in";
		}

		private ThemedButton ToolButton(Transform parent, string which, string words, string name)
		{
			ThemedButton button = WorkbenchUi.Small(parent, words, () => UseTool(which, null), ButtonKind.Plain, 130f, 42f);
			button.name = name;
			return button;
		}

		private void RefreshTools()
		{
			foreach (KeyValuePair<string, ThemedButton> button in toolButtons)
			{
				if (button.Value != null)
				{
					WorkbenchPage.Face(button.Value, button.Key == tool ? ButtonKind.Primary : ButtonKind.Plain);
				}
			}
		}

		/// <summary>Picks a tool: picking and dragging, or painting hexes walkable, blocked or into a tag (named).</summary>
		public void UseTool(string which, string tagPainted)
		{
			tool = which ?? BattlefieldBoard.Picking;
			tag = tool == BattlefieldBoard.PaintTag ? tagPainted ?? tag ?? draft.Tags().FirstOrDefault() : tag;
			if (tool == BattlefieldBoard.PaintTag && tag == null)
			{
				tool = BattlefieldBoard.Picking;
			}
			if (board != null)
			{
				board.Tool = tool;
				board.Tag = tag;
				board.FloorTile = floorTile;
				board.Draw();
			}
			RefreshTools();
			Say(tool == BattlefieldBoard.PaintWalkable ? StudioText.Get("battlefield.said.tool.walkable") : tool == BattlefieldBoard.PaintBlocked ? StudioText.Get("battlefield.said.tool.blocked") : tool == BattlefieldBoard.PaintTag ? StudioText.Get("battlefield.said.tool.tag", ("tag", tag ?? "")) : tool == BattlefieldBoard.PaintFloor ? (floorTile == null ? StudioText.Get("battlefield.said.tool.floor_off") : StudioText.Get("battlefield.said.tool.floor", ("tile", floorTile))) : StudioText.Get("battlefield.said.tool.pick"));
			if (built)
			{
				FillSide();
			}
		}

		/// <summary>Whether the props are handles on the board (picked and dragged), else drawn only.</summary>
		public bool PropsShown => showProps;

		/// <summary>Makes the variant's props handles on the board to pick and drag (on), or drawn only (off: a game battlefield's dozens of props would cover it).</summary>
		public void ShowProps(bool on)
		{
			showProps = on;
			if (board != null)
			{
				board.ShowProps = on;
				board.Draw();
			}
			if (propsButton != null)
			{
				WorkbenchPage.Face(propsButton, on ? ButtonKind.Primary : ButtonKind.Plain);
			}
			Say(on ? StudioText.Get("battlefield.said.props_on") : StudioText.Get("battlefield.said.props_off"));
		}

		/// <summary>The game's floor tile the floor tool lays (null: it takes the floor's own tiles off).</summary>
		public string FloorTile => floorTile;

		/// <summary>Lays one of the game's floor tiles with the floor tool from now on (null: takes the floor's own tiles off), the tool on.</summary>
		public void UseFloorTile(string tile)
		{
			floorTile = tile;
			UseTool(BattlefieldBoard.PaintFloor, null);
		}

		/// <summary>Zooms the board by a factor about its middle (0: Fit, the battlefield whole).</summary>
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

		/// <summary>Picks something on the board (null: nothing), the side column showing it from its top.</summary>
		public void Pick(BattlefieldPick pick)
		{
			selected = pick;
			ShowOnBoard();
			FillSide();
			ScrollSideToTop();
		}

		/// <summary>Shows another of its variants (its spawns and props).</summary>
		public void ShowVariant(int index)
		{
			variant = Mathf.Clamp(index, 0, Mathf.Max(0, draft.Variants().Count - 1));
			selected = selected != null && selected.List == null ? selected : null;
			if (board != null)
			{
				board.Variant = variant;
			}
			ShowOnBoard();
			FillSide();
		}

		/// <summary>Adds one of the party's places on the board's middle (snapped to a hex), picked; its index, or -1.</summary>
		public int AddHero()
		{
			if (!OwnVariants())
			{
				return -1;
			}
			JSONObject hero = new JSONObject();
			hero["position"] = Maps.MapDraft.Point(FreeHexCentre());
			if (draft.Items(variant, BattlefieldDraft.Heroes).Count == 0)
			{
				hero["legend"] = true;
			}
			int index = draft.AddItem(variant, BattlefieldDraft.Heroes, hero);
			if (index >= 0)
			{
				Say(StudioText.Get("battlefield.said.hero_added", ("number", (index + 1).ToString(CultureInfo.InvariantCulture))));
				StudioEvents.Raise("battlefield.hero_added", ("battlefield", draft.Id));
				Pick(new BattlefieldPick { kind = BattlefieldPick.Hero, index = index });
			}
			return index;
		}

		/// <summary>Opens the picker of units to add an enemy.</summary>
		public void PickEnemy()
		{
			StudioContent content = Content;
			if (app == null || content == null)
			{
				return;
			}
			app.ShowDialog(new CataloguePicker(StudioText.Get("battlefield.pick_enemy.title"), StudioText.Get("battlefield.pick_enemy.text"), CataloguePicker.Units(content, null, false), item => AddEnemy(item.Id)).WithPortraits(content));
		}

		/// <summary>Adds an enemy of a unit on the board's middle (snapped to a free hex), facing left, picked; its index, or -1.</summary>
		public int AddEnemy(string unit)
		{
			if (string.IsNullOrWhiteSpace(unit) || !OwnVariants())
			{
				return -1;
			}
			JSONObject enemy = new JSONObject();
			enemy["unit"] = unit.Trim();
			enemy["position"] = Maps.MapDraft.Point(FreeHexCentre());
			enemy["flipped"] = true;
			int index = draft.AddItem(variant, BattlefieldDraft.Enemies, enemy);
			if (index >= 0)
			{
				Say(StudioText.Get("battlefield.said.enemy_added", ("unit", unit)));
				StudioEvents.Raise("battlefield.enemy_added", ("battlefield", draft.Id), ("unit", unit));
				Pick(new BattlefieldPick { kind = BattlefieldPick.Enemy, index = index });
			}
			return index;
		}

		/// <summary>Adds a named position on the board's middle, picked; its name.</summary>
		public string AddPosition()
		{
			string name = draft.AddPosition(board != null ? board.Middle() : Vector2.zero, board?.AllPositions().Select(p => p.Key));
			Say(StudioText.Get("battlefield.said.position_added", ("position", name)));
			StudioEvents.Raise("battlefield.position_added", ("battlefield", draft.Id));
			Pick(new BattlefieldPick { kind = BattlefieldPick.Position, name = name });
			return name;
		}

		/// <summary>Opens the game's scenery to add one as a prop.</summary>
		public void PickProp()
		{
			app?.ShowDialog(new CataloguePicker(StudioText.Get("battlefield.pick_prop.title"), StudioText.Get("battlefield.pick_prop.text"), GameProps(), item => AddProp(item.Id)));
		}

		/// <summary>The game's scenery a prop may name (the scenario bundle's Game/Scenery prefabs), each under its region.</summary>
		public static List<PickerItem> GameProps()
		{
			GameBundles.Ensure();
			List<string> paths = StageBattlefield.ManifestAssets("scenario").Where(a => a.StartsWith("Assets/Game/Scenery/", StringComparison.OrdinalIgnoreCase) && a.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && a.IndexOf("/Parallax/", StringComparison.OrdinalIgnoreCase) < 0).ToList();
			if (paths.Count == 0)
			{
				AssetBundle bundle = Ironhide.AssetBundles.AssetBundleManager.GetBundle("scenario");
				paths = bundle == null ? new List<string>() : bundle.GetAllAssetNames().Where(a => a.IndexOf("scenery/", StringComparison.OrdinalIgnoreCase) >= 0 && a.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && a.IndexOf("/parallax/", StringComparison.OrdinalIgnoreCase) < 0).ToList();
			}
			return paths.Select(a =>
			{
				string[] parts = a.Split('/');
				string region = parts.Length > 4 ? parts[parts.Length - 2] : "";
				string name = Path.GetFileNameWithoutExtension(a);
				return new PickerItem { Id = name, Name = name, Detail = region, Group = region };
			}).OrderBy(p => p.Group, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
		}

		/// <summary>Adds one of the game's scenery prefabs as a prop of the variant shown on the board's middle, picked; its index, or -1.</summary>
		public int AddProp(string prefab)
		{
			if (string.IsNullOrWhiteSpace(prefab) || !OwnProps())
			{
				return -1;
			}
			GameObject found = Ironhide.Legends.Model.Content.CoreAssets.Load<GameObject>("scenario", prefab.Trim());
			JSONObject prop = new JSONObject();
			prop["prefab"] = found != null ? found.name : prefab.Trim();
			prop["position"] = Maps.MapDraft.Point(board != null ? board.Middle() : Vector2.zero);
			int index = draft.AddItem(variant, BattlefieldDraft.Objects, prop);
			if (index >= 0)
			{
				Say(StudioText.Get("battlefield.said.prop_added", ("prop", prop["prefab"].Value)));
				StudioEvents.Raise("battlefield.prop_added", ("battlefield", draft.Id), ("from", "game"));
				Pick(new BattlefieldPick { kind = BattlefieldPick.Prop, index = index });
			}
			return index;
		}

		/// <summary>Adds a prop drawn from a picture of the modder's (still or animated) on the board's middle, picked; its index, or -1 when the file can't be one (said on the bar).</summary>
		public int AddImageProp(string path)
		{
			AtlasArt art = ReadPicture(path);
			if (art == null || !OwnProps())
			{
				return -1;
			}
			string name = draft.AddImageProp(variant, art, Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar)), board != null ? board.Middle() : Vector2.zero);
			if (name == null)
			{
				return -1;
			}
			int index = draft.Items(variant, BattlefieldDraft.Objects).Count - 1;
			Say(StudioText.Get("battlefield.said.prop_added", ("prop", name)));
			StudioEvents.Raise("battlefield.prop_added", ("battlefield", draft.Id), ("from", "picture"));
			Pick(new BattlefieldPick { kind = BattlefieldPick.Prop, index = index });
			return index;
		}

		/// <summary>Makes the variants the file's own when it keeps its base's (so they can be changed), saying so; whether it has variants to change.</summary>
		private bool OwnVariants()
		{
			if (draft.Variants().Count > 0)
			{
				return true;
			}
			if (draft.OwnVariants())
			{
				Say(StudioText.Get("battlefield.said.own_variants"));
				return true;
			}
			return false;
		}

		/// <summary>Makes the shown variant's props its own when it keeps its base's (so they can be changed), saying so; whether it has props to change.</summary>
		private bool OwnProps()
		{
			if (!OwnVariants())
			{
				return false;
			}
			if (draft.KeepsBaseProps(variant) && draft.OwnProps(variant))
			{
				Say(StudioText.Get("battlefield.said.own_props"));
			}
			else if (draft.Variant(variant) != null && !draft.Variant(variant).HasKey(BattlefieldDraft.Objects))
			{
				draft.OwnProps(variant);
			}
			return true;
		}

		/// <summary>The centre of a walkable hex no spawn stands on, nearest the board's middle (the middle itself when it has no board).</summary>
		private Vector2 FreeHexCentre()
		{
			Vector2 middle = board != null ? board.Middle() : Vector2.zero;
			Ironhide.Legends.View.Game.BoardLayout layout = board?.Built?.Layout;
			if (layout == null)
			{
				return middle;
			}
			HashSet<Vector2Int> taken = new HashSet<Vector2Int>(draft.Items(variant, BattlefieldDraft.Heroes).Concat(draft.Items(variant, BattlefieldDraft.Enemies)).Select(s => BattlefieldDraft.Point(s)).Where(p => p.HasValue).Select(p => layout.HexAt(p.Value)).Where(h => h.HasValue).Select(h => h.Value));
			Ironhide.Legends.View.Game.BoardLayout.Hex best = layout.hexes.Where(h => board.Walkable(h.hex) && !taken.Contains(h.hex)).OrderBy(h => (h.centre - middle).sqrMagnitude).FirstOrDefault();
			return best != null ? best.centre : middle;
		}

		/// <summary>Goes back one change and says so.</summary>
		public void Undo()
		{
			if (draft.Undo())
			{
				Say(StudioText.Get("battlefield.said.undone"));
				AfterHistory();
			}
		}

		/// <summary>Does the last change undone again and says so.</summary>
		public void Redo()
		{
			if (draft.Redo())
			{
				Say(StudioText.Get("battlefield.said.redone"));
				AfterHistory();
			}
		}

		/// <summary>Saves the battlefield into the mod (BattlefieldDraft.Save) and says what it wrote, or why it couldn't; null when saved, else why not.</summary>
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
				Say(StudioText.Get("battlefield.said.not_saved", ("why", why)), true);
				return why;
			}
			Say(StudioText.Get("battlefield.said.saved", ("file", Relative(draft.FilePath))));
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
			if (variant >= Mathf.Max(1, draft.Variants().Count))
			{
				variant = 0;
				board.Variant = 0;
			}
			if (selected != null && !Exists(selected))
			{
				selected = null;
			}
			ShowOnBoard();
			if (!board.Painting && !board.Flooring && !Dragging)
			{
				FillSide();
			}
			RefreshTop();
		}

		private bool Dragging => board != null && board.Dragging;

		private void AfterHistory()
		{
			AfterChange();
			FillSide();
		}

		private void AfterStroke(string kind)
		{
			FillSide();
			RefreshTop();
			if (kind == BattlefieldBoard.PaintWalkable || kind == BattlefieldBoard.PaintBlocked || kind == BattlefieldBoard.PaintTag || kind == BattlefieldBoard.PaintFloor)
			{
				StudioEvents.Raise("battlefield.painted", ("battlefield", draft.Id), ("tool", kind));
			}
			else
			{
				StudioEvents.Raise("battlefield.moved", ("battlefield", draft.Id), ("what", kind));
			}
		}

		private bool Exists(BattlefieldPick pick)
		{
			switch (pick.kind)
			{
				case BattlefieldPick.Piece:
					return draft.Host.Map.PieceOf(pick.name) != null;
				case BattlefieldPick.Position:
					return board?.AllPositions().Any(p => p.Key == pick.name) ?? draft.Positions().Any(p => p.Key == pick.name);
				default:
					return pick.index >= 0 && pick.index < draft.Items(variant, pick.List).Count;
			}
		}

		private void ShowOnBoard()
		{
			if (board == null)
			{
				return;
			}
			board.Selected = selected;
			board.Variant = variant;
			board.Draw();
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
				string state = draft.IsNew ? StudioText.Get("battlefield.status.new") : draft.Unsaved ? StudioText.Get("battlefield.status.unsaved") : StudioText.Get("battlefield.status.saved");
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

		private string Relative(string path)
		{
			string root = Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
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

		/// <summary>Ctrl+Z undoes, Ctrl+Shift+Z or Ctrl+Y redoes, Ctrl+S saves, Delete takes the picked thing off, Escape goes back to picking, while nothing is typed into and no dialog is open; whether it used the event.</summary>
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
			if (!control && pressed.keyCode == KeyCode.Escape && tool != BattlefieldBoard.Picking)
			{
				UseTool(BattlefieldBoard.Picking, null);
				return true;
			}
			if (!control && pressed.keyCode == KeyCode.Delete && selected != null)
			{
				RemovePicked();
				return true;
			}
			return false;
		}
	}

	/// <summary>Hands its battlefield screen the key events.</summary>
	public sealed class BattlefieldKeys : MonoBehaviour
	{
		/// <summary>The screen it hands them to.</summary>
		public BattlefieldScreen Screen;

		private void OnGUI()
		{
			if (Screen != null && Screen.Key(Event.current))
			{
				Event.current.Use();
			}
		}
	}
}
