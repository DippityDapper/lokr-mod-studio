using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Adventures;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The piece screen: one of a mod's spawnable pieces (piece.json, which quests and fights spawn by name) on a board of its own, drawn live by the game's builder at the board's middle on a plain surface (the map screen's board and stage, its path handles), with its card in words beside it (PieceCard, without an id, a place or a group, which a spawn gives it) and what the game's rules for a piece.json find; every change one step of Undo (Ctrl+Z, Ctrl+Y), Save (Ctrl+S) writes piece.json and its pictures in its folder. Unsaved changes are kept while the program runs.</summary>
	public sealed class PieceScreen : StudioPage, IModPage, IPieceCardHost
	{
		private static readonly Dictionary<string, PieceDraft> kept = new Dictionary<string, PieceDraft>(StringComparer.Ordinal);

		private readonly PieceDraft draft;

		private StudioApp app;

		private MapBoard board;

		private RectTransform side;

		private RectTransform popLayer;

		private TextMeshProUGUI status;

		private ThemedButton saveButton;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private string said;

		private bool built;

		/// <summary>The screen of a piece being changed (kept while the program runs).</summary>
		public PieceScreen(PieceDraft draft)
		{
			this.draft = draft;
			kept[Key(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The piece changed here.</summary>
		public PieceDraft Draft => draft;

		/// <summary>The board, once laid out.</summary>
		public MapBoard Board => board;

		/// <summary>What the screen said last, or null.</summary>
		public string Said => said;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>What the bar says: the piece's name.</summary>
		public override string Title => StudioText.Get("piece.title", ("piece", draft.Id));

		/// <summary>A tutorial's card docks beside it.</summary>
		public override bool DocksCard => true;

		/// <summary>The program.</summary>
		public StudioApp App => app;

		/// <summary>Where the pickers open.</summary>
		public RectTransform PopLayer => popLayer;

		/// <summary>A piece.json has no id, place or group of its own.</summary>
		public bool InFile => true;

		/// <summary>A spawned piece takes clicks on a map.</summary>
		public bool TakesClicks => true;

		/// <summary>Not on a battlefield.</summary>
		public bool OnBattlefield => false;

		/// <summary>The content effects and sounds are picked from.</summary>
		public StudioContent Content => WorkbenchSession.ContentOf(Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar)), null);

		/// <summary>A piece.json has no groups.</summary>
		public IList<string> Groups => null;

		/// <summary>The draft kept for one of a mod's pieces, or null.</summary>
		public static PieceDraft Kept(string modRoot, string id)
		{
			return kept.TryGetValue(Key(modRoot, id), out PieceDraft found) ? found : null;
		}

		/// <summary>The drafts kept for a mod's pieces.</summary>
		public static IEnumerable<PieceDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
		}

		/// <summary>Opens one of a mod's pieces by name (its kept draft, else read from its piece.json); one that can't be read is said on the bar instead (null).</summary>
		public static PieceScreen Open(StudioApp app, string modRoot, string id)
		{
			PieceDraft found = Kept(modRoot, id);
			if (found == null)
			{
				try
				{
					found = PieceDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("piece.open_failed", ("piece", id), ("why", exception.Message)), true);
					return null;
				}
			}
			PieceScreen screen = new PieceScreen(found);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Lays out the top row (back, the piece's name and file, Undo, Redo, Save), what happened last, the board with its tools, and the side column.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			draft.Host.Changed -= AfterChange;
			draft.Host.Changed += AfterChange;
			VerticalLayoutGroup root = Ui.Column(page, 10f, null, "Piece screen");
			Ui.Stretch((RectTransform)root.transform);
			root.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(root.transform, 12f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, StudioText.Get("map.back"), Back, ButtonKind.Plain, 120f, 44f)).name = "Back to Adventures";
			VerticalLayoutGroup words = Ui.Column(top.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI title = Ui.Text(words.transform, draft.Id, 30f, true, "onBackground");
			title.name = "Piece name";
			title.richText = false;
			TextMeshProUGUI file = Ui.Text(words.transform, StudioText.Get("map.file", ("file", Relative(draft.FilePath))), Ui.BodySize - 2f, false, "onBackgroundMuted");
			file.name = "Piece file";
			file.richText = false;
			undoButton = WorkbenchUi.Small(top.transform, StudioText.Get("map.undo"), Undo, ButtonKind.Plain, 80f, 44f);
			undoButton.name = "Undo";
			redoButton = WorkbenchUi.Small(top.transform, StudioText.Get("map.redo"), Redo, ButtonKind.Plain, 80f, 44f);
			redoButton.name = "Redo";
			saveButton = UiAnchors.Register("piece.save", WorkbenchUi.Small(top.transform, StudioText.Get("map.save"), () => Save(), ButtonKind.Primary, 120f, 44f));
			saveButton.name = "Save";
			status = Ui.Text(root.transform, "", Ui.BodySize - 2f, true, "onBackground");
			status.name = "Piece status";
			HorizontalLayoutGroup main = Ui.Row(root.transform, 14f, null, "Board and side");
			main.childForceExpandHeight = true;
			main.childForceExpandWidth = false;
			Ui.Size(main, flexibleHeight: 1f, flexibleWidth: 1f);
			VerticalLayoutGroup left = Ui.Column(main.transform, 8f, null, "Board column");
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f).minWidth = 0f;
			left.childForceExpandHeight = false;
			FlowLayout tools = SentenceView.Flow(left.transform, "Board tools");
			tools.wordGap = 10f;
			tools.childAlignment = TextAnchor.MiddleLeft;
			WorkbenchUi.Small(tools.transform, StudioText.Get("map.fit"), () => board?.Fit(), ButtonKind.Plain, 70f, 42f).name = "Fit";
			WorkbenchUi.Small(tools.transform, StudioText.Get("map.zoom_out"), () => board?.ZoomBy(1f / MapScreen.ZoomStep), ButtonKind.Plain, 42f, 42f).name = "Zoom out";
			WorkbenchUi.Small(tools.transform, StudioText.Get("map.zoom_in"), () => board?.ZoomBy(MapScreen.ZoomStep), ButtonKind.Plain, 42f, 42f).name = "Zoom in";
			RectTransform holder = Ui.Node("Board holder", left.transform);
			Ui.Size(holder, flexibleWidth: 1f, flexibleHeight: 1f);
			board = MapBoard.Make(holder, draft.Host);
			board.MapParts = false;
			board.SelectedPiece = draft.Id;
			board.PiecePicked = _ => FillSide();
			board.Dropped = () =>
			{
				Say(StudioText.Get("map.said.changed"));
				FillSide();
			};
			ScrollRect list = Ui.List(main.transform, out RectTransform column, 12f);
			list.name = "Piece side";
			Ui.Size(list, MapScreen.SideWidth, flexibleHeight: 1f).minWidth = MapScreen.SideWidth;
			side = column;
			popLayer = Ui.Stretch(Ui.Node("Popovers", page));
			FillSide();
			RefreshTop();
			root.gameObject.AddComponent<PieceKeys>().Screen = this;
			LayoutRebuilder.ForceRebuildLayoutImmediate(page);
			board.Draw();
			board.Fit();
			built = true;
		}

		/// <summary>Goes back one change.</summary>
		public void Undo()
		{
			if (draft.Host.Undo())
			{
				Say(StudioText.Get("map.said.undone"));
				FillSide();
			}
			RefreshTop();
		}

		/// <summary>Does the last change undone again.</summary>
		public void Redo()
		{
			if (draft.Host.Redo())
			{
				Say(StudioText.Get("map.said.redone"));
				FillSide();
			}
			RefreshTop();
		}

		/// <summary>Saves the piece (PieceDraft.Save) and says what it wrote, or why it couldn't; null when saved, else why not.</summary>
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

		/// <summary>Back to the mod's Adventures page (unsaved changes kept).</summary>
		public void Back()
		{
			board?.Forget();
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new AdventuresPage(mod));
			}
		}

		/// <summary>The piece.</summary>
		public JSONNode Piece(string id)
		{
			return draft.Host.Map.PieceOf(id);
		}

		/// <summary>Changes the piece, one step of Undo, and says it.</summary>
		public bool Change(string id, Func<JSONNode, bool> change, string words)
		{
			bool changed = draft.Host.ChangePiece(id, change);
			if (changed)
			{
				Say(words);
				StudioEvents.Raise("piece.changed", ("piece", id));
			}
			return changed;
		}

		/// <summary>A piece.json is named by its folder.</summary>
		public string RenamePiece(string id, string to)
		{
			return null;
		}

		/// <summary>A piece.json's screen doesn't take its piece off.</summary>
		public void Remove(string id)
		{
		}

		/// <summary>A piece.json has no place of its own.</summary>
		public void MoveTo(string id, Vector2 at)
		{
		}

		/// <summary>Where the piece stands on its board.</summary>
		public Vector2 PlaceOf(string id)
		{
			return draft.Host.PlaceOf(id);
		}

		/// <summary>Picks a picture of the modder's and gives it to the piece.</summary>
		public void PickPicture(string id, string stem, Func<JSONNode, string, bool> set)
		{
			FilePicker.Pick(app, MapScreen.ScenePictureUse(draft.ModRoot), path => UsePicture(id, path, stem, set));
		}

		/// <summary>Gives the piece's look a picture read from the modder's file; its name, or null.</summary>
		public string UsePicture(string id, string path, string stem, Func<JSONNode, string, bool> set)
		{
			AtlasArt art = AtlasArt.Read(path, out string why);
			if (art == null)
			{
				Say(StudioText.Get("map.art.unreadable", ("file", Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar)))), true);
				return null;
			}
			art.Sharp = art.LooksPixelArt || AtlasPictures.ModSharp(draft.ModRoot);
			string name = draft.Host.UsePicture(id, art, stem, set);
			if (name != null)
			{
				Say(StudioText.Get("piece.said.picture", ("piece", id), ("file", Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar)))));
			}
			FillSide();
			return name;
		}

		/// <summary>A picture by name in words.</summary>
		public string PictureWords(string name)
		{
			AtlasArt read = draft.Host.PendingPicture(name);
			if (read != null)
			{
				return read.Animated ? StudioText.Get("piece.picture.own_animated", ("frames", read.Frames.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("fps", read.FpsText)) : StudioText.Get("piece.picture.own_still");
			}
			return draft.Host.PictureOnDisk(name) != null ? StudioText.Get("piece.picture.in_folder") : board?.Scenery?.Pictures != null && board.Scenery.Pictures.Exists(name, true) ? StudioText.Get("piece.picture.found") : StudioText.Get("piece.picture.missing");
		}

		/// <summary>A piece.json has no groups.</summary>
		public string AddGroup()
		{
			return null;
		}

		/// <summary>A piece.json has no groups.</summary>
		public float GroupChance(string group)
		{
			return 1f;
		}

		/// <summary>A piece.json has no groups.</summary>
		public void SetGroupChance(string group, float chance)
		{
		}

		/// <summary>What the game's rules for a piece.json find in it, and why the board couldn't build it.</summary>
		public List<string> Problems(string id)
		{
			List<string> found = draft.Problems();
			string built = board?.Scenery?.ProblemOf(id);
			if (built != null && !found.Any(f => f.Contains(built)))
			{
				found.Add(built);
			}
			return found;
		}

		/// <summary>Clicks the piece as a player would.</summary>
		public TriedClick TryClick(string id)
		{
			return board?.Scenery != null ? board.Scenery.TryClick(id) : new TriedClick { Refused = StudioText.Get("map.scenery.try_not_built") };
		}

		/// <summary>Gives the piece a path.</summary>
		public bool AddPath(string id)
		{
			return draft.Host.AddPath(id);
		}

		/// <summary>Adds a point to the piece's path.</summary>
		public int AddPathPoint(string id)
		{
			return draft.Host.AddPathPoint(id);
		}

		/// <summary>Takes a point off the piece's path.</summary>
		public bool RemovePathPoint(string id, int index)
		{
			return draft.Host.RemovePathPoint(id, index);
		}

		/// <summary>Lays the side out again.</summary>
		public void Refill()
		{
			FillSide();
		}

		/// <summary>Lays the side column out again: the piece's card.</summary>
		public void FillSide()
		{
			if (side == null)
			{
				return;
			}
			PanZoomBoard.Clear(side);
			VerticalLayoutGroup about = WordsUi.Card(side, "About");
			WordsUi.Note(about.transform, StudioText.Get("piece.about"));
			PieceCard.Fill(side, this, draft.Id);
		}

		private void AfterChange()
		{
			if (!built)
			{
				return;
			}
			if (board == null || app != null && app.Page != this)
			{
				draft.Host.Changed -= AfterChange;
				built = false;
				return;
			}
			board.SelectedPiece = draft.Id;
			board.Draw();
			RefreshTop();
		}

		private void RefreshTop()
		{
			if (saveButton == null)
			{
				return;
			}
			saveButton.interactable = draft.Unsaved;
			undoButton.interactable = draft.Host.CanUndo;
			redoButton.interactable = draft.Host.CanRedo;
			string state = draft.IsNew ? StudioText.Get("map.status.new") : draft.Unsaved ? StudioText.Get("map.status.unsaved") : StudioText.Get("map.status.saved");
			status.text = said == null ? state : StudioText.Sentence(said);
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

		private string Relative(string path)
		{
			string root = Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}

		private static string Key(string modRoot, string id)
		{
			return Path.GetFullPath(modRoot) + "|" + id;
		}

		/// <summary>Ctrl+Z undoes, Ctrl+Shift+Z or Ctrl+Y redoes, Ctrl+S saves, while nothing is typed into and no dialog is open; whether it used the event.</summary>
		public bool Key(Event pressed)
		{
			if (pressed == null || pressed.type != EventType.KeyDown || !Application.isPlaying || app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys)
			{
				return false;
			}
			GameObject focused = UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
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
			return false;
		}
	}

	/// <summary>Hands its piece screen the key events.</summary>
	public sealed class PieceKeys : MonoBehaviour
	{
		/// <summary>The screen it hands them to.</summary>
		public PieceScreen Screen;

		private void OnGUI()
		{
			if (Screen != null && Screen.Key(Event.current))
			{
				Event.current.Use();
			}
		}
	}

	/// <summary>Makes a new spawnable piece of a mod's own: its name (its folder's, which quests and fights spawn it by; a letter, then letters, digits, _ and -; not a folder the mod's scenario has), opened empty on the piece screen, not written until saved.</summary>
	public sealed class NewPieceDialog : StudioPage
	{
		private readonly string modRoot;

		private string id = "";

		private TextMeshProUGUI problem;

		private ThemedButton make;

		private StudioApp app;

		/// <summary>The dialog for a mod.</summary>
		public NewPieceDialog(string modRoot)
		{
			this.modRoot = modRoot;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("piece.new.title");

		/// <summary>Lays out the heading, the name, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("piece.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("map.new.name"));
			TMP_InputField nameField = UiAnchors.Register("piece.new.name", Ui.TextField(panel, StudioText.Get("piece.new.name_hint"), id, typed => Type(typed)));
			nameField.name = "Piece name";
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Piece problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("piece.new.make", Ui.Button(buttons.transform, StudioText.Get("map.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(nameField);
			Check();
		}

		/// <summary>Sets the name, as typing does.</summary>
		public void Type(string typed)
		{
			id = (typed ?? "").Trim();
			Check();
		}

		/// <summary>Makes the piece (not saved yet) and opens it on the piece screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem(modRoot, id);
			if (why != null)
			{
				return why;
			}
			PieceDraft draft = PieceDraft.New(modRoot, id);
			app?.CloseDialog();
			app?.Show(new PieceScreen(draft));
			StudioEvents.Raise("piece.made", ("piece", id));
			return null;
		}

		/// <summary>Why a name can't be a new piece's in a mod, in words, or null: none typed, not a letter then letters, digits, _ and -, a folder of the mod's scenario already (a map's, a piece's...), or a piece being made.</summary>
		public static string Problem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return StudioText.Get("scenario.new.name_empty");
			}
			if (!NewMapDialog.NamePattern.IsMatch(typed))
			{
				return StudioText.Get("scenario.new.name_letters");
			}
			bool taken = PieceFiles.Taken(modRoot, typed) || PieceScreen.KeptOf(modRoot).Any(d => string.Equals(d.Id, typed, StringComparison.OrdinalIgnoreCase)) || MapScreen.KeptOf(modRoot).Any(d => string.Equals(d.Id, typed, StringComparison.OrdinalIgnoreCase));
			return taken ? StudioText.Get("piece.new.name_taken") : null;
		}

		private void Check()
		{
			string why = Problem(modRoot, id);
			if (problem != null)
			{
				problem.text = why == null ? "" : StudioText.Sentence(why);
			}
			if (make != null)
			{
				make.interactable = why == null;
			}
		}
	}
}
