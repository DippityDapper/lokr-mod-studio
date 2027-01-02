using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Adventures;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	public sealed partial class MapScreen : IPieceCardHost
	{
		/// <summary>The picture use of a piece of scenery's or a road's picture: a PNG (a still), an Aseprite, Krita or Photoshop file (its first animation), or a folder of PNG frames.</summary>
		public static FileUse ScenePictureUse(string modRoot)
		{
			string source = string.IsNullOrEmpty(modRoot) ? null : Path.Combine(modRoot, Ironhide.Legends.Model.Content.ModFolders.Source);
			return new FileUse
			{
				Id = "scenery-picture",
				Title = StudioText.Get("picker.scenery_picture.title"),
				Kind = FilePickKind.FileOrFolder,
				Extensions = FileUse.ArtExtensions,
				FilterWords = StudioText.Get("picker.filter.art", ("extensions", StudioText.List(FileUse.ArtExtensions))),
				FilterName = StudioText.Get("picker.filter.art_name"),
				Default = source != null && Directory.Exists(source) ? source : null,
				ModFolder = modRoot,
				Previewer = new ArtPreviewer(),
				Pictures = true,
				OthersWords = count => StudioText.Plural("picker.foot.not_art", count)
			};
		}

		private string selectedPiece;

		private RectTransform popLayer;

		private Popover popover;

		private bool tryingClicks;

		/// <summary>The piece of scenery picked, or null.</summary>
		public string SelectedPiece => selectedPiece;

		/// <summary>Whether a click on a piece on the board clicks it as a player would (Try clicks).</summary>
		public bool TryingClicks => tryingClicks;

		/// <summary>The program.</summary>
		public StudioApp App => app;

		/// <summary>Where the pickers open.</summary>
		public RectTransform PopLayer => popLayer;

		/// <summary>A map's pieces have an id, a place and a group.</summary>
		public bool InFile => false;

		/// <summary>A map's pieces take clicks.</summary>
		public bool TakesClicks => true;

		/// <summary>Not on a battlefield.</summary>
		public bool OnBattlefield => false;

		/// <summary>The content effects and sounds are picked from: the mods folder's, as the effects screen reads it.</summary>
		public StudioContent Content => WorkbenchSession.ContentOf(Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar)), null);

		/// <summary>The map's groups.</summary>
		public IList<string> Groups => draft.GroupNames;

		/// <summary>A piece by id.</summary>
		public JSONNode Piece(string id)
		{
			return draft.Map.PieceOf(id);
		}

		/// <summary>Changes a piece, one step of Undo, and says it.</summary>
		public bool Change(string id, Func<JSONNode, bool> change, string said)
		{
			bool changed = draft.ChangePiece(id, change);
			if (changed)
			{
				Say(said);
				StudioEvents.Raise("map.piece_changed", ("piece", id));
			}
			return changed;
		}

		/// <summary>Renames a piece (picked under its new id).</summary>
		public string RenamePiece(string id, string to)
		{
			string why = draft.RenamePiece(id, to);
			string now = (to ?? "").Trim();
			if (why == null && now.Length > 0 && now != id)
			{
				selectedPiece = now;
				Say(StudioText.Get("map.said.piece_renamed", ("from", id), ("to", now)));
				ShowOnBoard();
			}
			return why;
		}

		/// <summary>Takes a piece off and says so.</summary>
		public void Remove(string id)
		{
			if (draft.RemovePiece(id))
			{
				Say(StudioText.Get("map.said.piece_removed", ("piece", id)));
				PickPiece(null);
			}
		}

		/// <summary>Moves a piece so it stands at a place.</summary>
		public void MoveTo(string id, Vector2 at)
		{
			if (draft.MovePiece(id, at))
			{
				StudioEvents.Raise("map.piece_moved", ("piece", id));
			}
		}

		/// <summary>Where a piece stands on the map.</summary>
		public Vector2 PlaceOf(string id)
		{
			return draft.PlaceOf(id);
		}

		/// <summary>Picks a picture of the modder's and gives it to a piece.</summary>
		public void PickPicture(string id, string stem, Func<JSONNode, string, bool> set)
		{
			FilePicker.Pick(app, ScenePictureUse(draft.ModRoot), path => UsePicture(id, path, stem, set));
		}

		/// <summary>Gives a piece's look a picture read from the modder's file (still or animated, written into the map's folder on Save); its name, or null when the file can't be one (said on the bar).</summary>
		public string UsePicture(string id, string path, string stem, Func<JSONNode, string, bool> set)
		{
			AtlasArt art = ReadPicture(path);
			if (art == null)
			{
				return null;
			}
			string name = draft.UsePicture(id, art, stem, set);
			if (name != null)
			{
				Say(StudioText.Get("map.said.piece_picture", ("piece", id), ("file", Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar)))));
				StudioEvents.Raise("map.piece_changed", ("piece", id));
			}
			FillSide();
			return name;
		}

		/// <summary>A picture by name in words.</summary>
		public string PictureWords(string name)
		{
			AtlasArt read = draft.PendingPicture(name);
			if (read != null)
			{
				return read.Animated ? StudioText.Get("piece.picture.read_animated", ("frames", read.Frames.Count.ToString(CultureInfo.InvariantCulture)), ("fps", read.FpsText)) : StudioText.Get("piece.picture.read_still");
			}
			if (draft.PictureOnDisk(name) != null)
			{
				return Directory.Exists(draft.PictureOnDisk(name)) ? StudioText.Get("piece.picture.map_animated") : StudioText.Get("piece.picture.map_still");
			}
			Lokr.Studio.Maps.MapPictures pictures = board?.Scenery?.Pictures;
			return pictures != null && pictures.Exists(name, true) ? StudioText.Get("piece.picture.found") : StudioText.Get("piece.picture.missing");
		}

		/// <summary>Makes a group.</summary>
		public string AddGroup()
		{
			return draft.AddGroup();
		}

		/// <summary>A group's chance.</summary>
		public float GroupChance(string group)
		{
			return draft.GroupChance(group);
		}

		/// <summary>Sets a group's chance.</summary>
		public void SetGroupChance(string group, float chance)
		{
			draft.SetGroupChance(group, chance);
		}

		/// <summary>What the game's checks find in a piece (ModScenery.Problems on the map, its lines about this piece, the "scenery[i] (id): " taken off), and why the board couldn't build it.</summary>
		public List<string> Problems(string id)
		{
			List<string> found = MapChecks.SceneryProblems(draft, board?.Scenery?.Pictures).Where(p => p.Piece == id).Select(p => p.Raw ?? p.Text).ToList();
			string built = board?.Scenery?.ProblemOf(id);
			if (built != null && !found.Any(f => f.Contains(built)))
			{
				found.Add(built);
			}
			return found;
		}

		/// <summary>Clicks a piece on the board as a player would; what it did, said on the bar.</summary>
		public TriedClick TryClick(string id)
		{
			if (board?.Scenery == null)
			{
				return new TriedClick { Refused = StudioText.Get("map.scenery.try_not_built") };
			}
			TriedClick tried = board.Scenery.TryClick(id);
			return tried;
		}

		/// <summary>Gives a piece a path.</summary>
		public bool AddPath(string id)
		{
			bool added = draft.AddPath(id);
			if (added)
			{
				Say(StudioText.Get("map.said.path", ("piece", id)));
			}
			return added;
		}

		/// <summary>Adds a point to a piece's path.</summary>
		public int AddPathPoint(string id)
		{
			return draft.AddPathPoint(id);
		}

		/// <summary>Takes a point off a piece's path.</summary>
		public bool RemovePathPoint(string id, int index)
		{
			return draft.RemovePathPoint(id, index);
		}

		/// <summary>Lays the side out again.</summary>
		public void Refill()
		{
			FillSide();
		}

		/// <summary>Picks a piece of scenery (null: nothing), the side column showing its card from its top.</summary>
		public void PickPiece(string id)
		{
			connectFrom = null;
			selectedPiece = id != null && draft.Map.PieceOf(id) != null ? id : null;
			selectedNode = null;
			selectedRoad = -1;
			ShowOnBoard();
			FillSide();
			ScrollSideToTop();
		}

		/// <summary>A new piece showing a picture of the modder's (still or animated: an Aseprite, Krita or Photoshop file, a PNG or a folder of PNG frames), at the board's middle, picked; its id, or null when the file can't be one (said on the bar).</summary>
		public string AddPicture(string path)
		{
			AtlasArt art = ReadPicture(path);
			if (art == null)
			{
				return null;
			}
			string id = draft.AddPiece(PieceKind.Picture, NewPlace(), Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar)), art);
			Added(id);
			return id;
		}

		/// <summary>A new piece showing an effect (the mod's or the game's) at the board's middle, picked; its id.</summary>
		public string AddEffect(string effect)
		{
			string id = draft.AddPiece(PieceKind.Effect, NewPlace(), effect);
			Added(id);
			return id;
		}

		/// <summary>A new piece that only plays a sound at the board's middle, picked; its id.</summary>
		public string AddSound(string sound)
		{
			string id = draft.AddPiece(PieceKind.Sound, NewPlace(), sound);
			Added(id);
			return id;
		}

		/// <summary>Clicks on pieces click them as a player would (on), or pick them (off).</summary>
		public void TryClicks(bool on)
		{
			tryingClicks = on;
			if (board != null)
			{
				board.TryingClicks = on;
			}
			Say(on ? StudioText.Get("map.said.try_clicks_on") : StudioText.Get("map.said.try_clicks_off"));
			RefreshTop();
			if (tryClicksButton != null)
			{
				WorkbenchPage.Face(tryClicksButton, on ? ButtonKind.Primary : ButtonKind.Plain);
			}
		}

		private ThemedButton tryClicksButton;

		private void SceneryTools(Transform tools)
		{
			UiAnchors.Register("map.add_picture", WorkbenchUi.Small(tools, StudioText.Get("map.add_picture"), () => FilePicker.Pick(app, ScenePictureUse(draft.ModRoot), path => AddPicture(path)), ButtonKind.Plain, 120f, 42f)).name = "Add a picture";
			ThemedButton effect = WorkbenchUi.Small(tools, StudioText.Get("map.add_effect"), null, ButtonKind.Plain, 110f, 42f);
			effect.name = "Add an effect";
			UiAnchors.Register("map.add_effect", effect);
			effect.onClick.AddListener(() => popover = LookPicker.Show(popLayer, (RectTransform)effect.transform, StudioText.Get("piece.ask_effect"), Lokr.Studio.Effects.LookKind.Effect, null, Content, false, false, false, picked =>
			{
				if (!string.IsNullOrEmpty(picked))
				{
					AddEffect(picked);
				}
			}, null));
			ThemedButton sound = WorkbenchUi.Small(tools, StudioText.Get("map.add_sound"), null, ButtonKind.Plain, 110f, 42f);
			sound.name = "Add a sound";
			sound.onClick.AddListener(() => popover = LookPicker.Sounds(popLayer, (RectTransform)sound.transform, null, Content, picked =>
			{
				if (!string.IsNullOrEmpty(picked))
				{
					AddSound(picked);
				}
			}));
			tryClicksButton = UiAnchors.Register("map.try_clicks", WorkbenchUi.Small(tools, StudioText.Get("map.try_clicks"), () => TryClicks(!tryingClicks), tryingClicks ? ButtonKind.Primary : ButtonKind.Plain, 120f, 42f));
			tryClicksButton.name = "Try clicks";
		}

		private void ClickedOnBoard(string id)
		{
			TriedClick tried = TryClick(id);
			Say(PieceCard.TriedWords(tried), tried?.Refused != null);
			StudioEvents.Raise("map.click_tried", ("piece", id));
			if (selectedPiece == id)
			{
				FillSide();
			}
		}

		private Vector2 NewPlace()
		{
			Rect box = board != null ? board.CameraBox() : draft.Map.bounds ?? new Rect(-10f, -6f, 20f, 12f);
			Vector2 at = board != null ? board.Middle() : box.center;
			return new Vector2(Mathf.Clamp(at.x, box.xMin + 0.5f, box.xMax - 0.5f), Mathf.Clamp(at.y, box.yMin + 0.5f, box.yMax - 0.5f));
		}

		private void Added(string id)
		{
			if (id == null)
			{
				return;
			}
			Say(StudioText.Get("map.said.piece_added", ("piece", id)));
			StudioEvents.Raise("map.piece_added", ("piece", id));
			PickPiece(id);
		}

		/// <summary>The modder's art read as a map's picture (AtlasArt.Read: animated when it has frames), drawn sharp when it looks like pixel art or the mod draws all its pictures sharp; null when it can't be one, said on the bar.</summary>
		public AtlasArt ReadPicture(string path)
		{
			AtlasArt art = AtlasArt.Read(path, out string why);
			if (art != null)
			{
				art.Sharp = art.LooksPixelArt || AtlasPictures.ModSharp(draft.ModRoot);
				return art;
			}
			string file = Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar));
			string words = why == "missing" ? StudioText.Get("map.art.missing", ("file", file)) : why == "not_art" ? StudioText.Get("map.art.not_art", ("file", file)) : why == "empty" ? StudioText.Get("map.art.empty", ("file", file)) : StudioText.Get("map.art.unreadable", ("file", file));
			Say(words, true);
			return null;
		}

		/// <summary>The map's scenery in its section: each piece (picked by its name), its groups with their chances, and the mod's spawnable pieces (piece.json) with New piece….</summary>
		private void SceneryCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Scenery");
			UiAnchors.Register("map.scenery", card);
			WordsUi.Heading(card.transform, StudioText.Get("map.section.scenery"));
			List<string> ids = draft.Map.PieceIds;
			WordsUi.Note(card.transform, ids.Count == 0 ? StudioText.Get("map.scenery.none") : StudioText.Get("map.scenery.text"));
			if (ids.Count > 0)
			{
				FlowLayout pieces = WordsUi.Chips(card.transform, "Pieces");
				foreach (string id in ids)
				{
					string picked = id;
					WordsUi.Choice(pieces.transform, id, id == selectedPiece, () => PickPiece(picked)).name = "Pick " + id;
				}
			}
			List<string> groups = draft.GroupNames;
			if (groups.Count > 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("map.scenery.groups"));
				foreach (string group in groups)
				{
					string name = group;
					HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Group " + group);
					row.childAlignment = TextAnchor.MiddleLeft;
					int members = draft.Map.Pieces.Count(p => p.HasKey("group") && p["group"].Value == group);
					TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("map.scenery.group_line", ("group", group), ("percent", Mathf.RoundToInt(draft.GroupChance(group) * 100f).ToString(CultureInfo.InvariantCulture)), ("pieces", StudioText.Plural("map.scenery.group_pieces", members))), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
					words.richText = false;
					Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
					WorkbenchUi.Small(row.transform, StudioText.Get("map.scenery.group_remove"), () =>
					{
						if (draft.RemoveGroup(name))
						{
							Say(StudioText.Get("map.said.group_removed", ("group", name)));
						}
						FillSide();
					}, ButtonKind.Plain, 110f, 40f).name = "Take the group off";
				}
			}
			WordsUi.Note(card.transform, StudioText.Get("map.scenery.note"));
			SpawnablePieces(card.transform);
		}

		private void SpawnablePieces(Transform card)
		{
			WordsUi.Note(card, StudioText.Get("map.pieces"));
			List<string> names = PieceFiles.Of(draft.ModRoot).Select(f => f.Id).ToList();
			if (names.Count > 0)
			{
				FlowLayout list = WordsUi.Chips(card, "Spawnable pieces");
				foreach (string name in names)
				{
					string open = name;
					WordsUi.Choice(list.transform, name, false, () => PieceScreen.Open(app, draft.ModRoot, open)).name = "Open piece " + name;
				}
			}
			FlowLayout make = WordsUi.Chips(card, "Piece buttons");
			UiAnchors.Register("map.new_piece", WorkbenchUi.Small(make.transform, StudioText.Get("map.pieces.new"), () => app?.ShowDialog(new NewPieceDialog(draft.ModRoot)), ButtonKind.Plain, 170f, 40f)).name = "New piece";
		}

		/// <summary>The map's roads as the game draws them, in the map's section: none (the game's maps paint theirs into their art), plain ink, or a picture of your own tiled along each road at a width; a road's own "No road drawn" is on its card.</summary>
		private void RoadsCard(Transform card)
		{
			WordsUi.Note(card, StudioText.Get("map.roads"));
			string kind = draft.RoadsKind;
			FlowLayout ways = WordsUi.Chips(card, "Roads");
			WordsUi.Choice(ways.transform, StudioText.Get("map.roads.none"), kind == null, () =>
			{
				draft.NoRoads();
				SayAnd(StudioText.Get("map.said.roads"), "map.roads_changed");
			}).name = "No roads drawn";
			UiAnchors.Register("map.roads_plain", WordsUi.Choice(ways.transform, StudioText.Get("map.roads.plain"), kind == MapRoads.Plain, () =>
			{
				draft.PlainRoads();
				SayAnd(StudioText.Get("map.said.roads"), "map.roads_changed");
			})).name = "Plain roads";
			UiAnchors.Register("map.roads_picture", WordsUi.Choice(ways.transform, StudioText.Get("map.roads.picture"), kind == "picture", () => FilePicker.Pick(app, ScenePictureUse(draft.ModRoot), path => UseRoadPicture(path)))).name = "Roads of a picture";
			if (kind == "picture")
			{
				Ui.Text(card, StudioText.Get("map.roads.picture_is", ("picture", draft.RoadsPicture ?? ""), ("what", PictureWords(draft.RoadsPicture))), WordsUi.TextSize, true, "text").name = "Roads picture";
			}
			if (kind != null)
			{
				HorizontalLayoutGroup row = Ui.Row(card, 8f, null, "Roads size");
				row.childAlignment = TextAnchor.MiddleLeft;
				JSONNode roads = draft.Map.roads;
				foreach ((string key, string words) in new[] { ("width", StudioText.Get("map.roads.width")), ("tile", StudioText.Get("map.roads.tile")) })
				{
					if (key == "tile" && kind != "picture")
					{
						continue;
					}
					string setting = key;
					Ui.Text(row.transform, words, WordsUi.TextSize, false, "text").name = "Roads " + key + " words";
					TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("map.roads.size_hint"), roads.IsObject && roads.HasKey(key) ? roads[key].Value : "", null);
					field.name = "Roads " + key;
					Ui.Size(field, 130f, 40f);
					field.onEndEdit.AddListener(text =>
					{
						float value = float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float typed) ? typed : 0f;
						if (draft.SetRoadsNumber(setting, value))
						{
							Say(StudioText.Get("map.said.roads"));
						}
						FillSide();
					});
				}
				WordsUi.Note(card, kind == "picture" ? StudioText.Get("map.roads.picture_note", ("width", Number(MapRoads.PictureWidth))) : StudioText.Get("map.roads.plain_note", ("width", Number(MapRoads.PlainWidth))));
			}
		}

		/// <summary>Draws the roads with a picture read from the modder's file (still or animated), tiled along each road; whether it could be read (else said on the bar).</summary>
		public bool UseRoadPicture(string path)
		{
			AtlasArt art = ReadPicture(path);
			if (art == null)
			{
				return false;
			}
			draft.PictureRoads(art);
			SayAnd(StudioText.Get("map.said.roads"), "map.roads_changed");
			return true;
		}

		/// <summary>How near and far players zoom, in the map's section: the two views' heights as the game has them for the box and the screen shape shown (its own, or as the game does), the screen shape the frames are drawn for, As the game does, and what the frames mean.</summary>
		private void ZoomSettings(Transform card)
		{
			WordsUi.Note(card, StudioText.Get("map.zoom"));
			(float nearest, float farthest) = board != null ? board.ZoomHeights() : ModMaps.ZoomRange(draft.Map.bounds ?? draft.Build().CameraBox ?? new Rect(-10f, -6f, 20f, 12f), AtlasBoard.Aspect, draft.Map.Zoom);
			string heights = StudioText.Get("map.zoom.heights", ("far", Number(farthest)), ("near", Number(nearest)));
			Ui.Text(card, draft.Map.zoom != null ? StudioText.Get("map.zoom.own", ("heights", heights)) : StudioText.Get("map.zoom.game", ("heights", heights)), WordsUi.TextSize, true, "text").name = "Zoom";
			WordsUi.Note(card, StudioText.Get("map.zoom.shape"));
			FlowLayout shapes = WordsUi.Chips(card, "Screen shapes");
			foreach ((string name, float aspect) in AtlasBoard.Shapes)
			{
				float shape = aspect;
				WordsUi.Choice(shapes.transform, name, Mathf.Approximately(AtlasBoard.Aspect, aspect), () =>
				{
					AtlasBoard.Aspect = shape;
					ShowOnBoard();
					FillSide();
				}).name = "Shape " + name;
			}
			if (draft.Map.zoom != null)
			{
				FlowLayout zoomButtons = WordsUi.Chips(card, "Zoom buttons");
				UiAnchors.Register("map.zoom_game", WorkbenchUi.Small(zoomButtons.transform, StudioText.Get("map.zoom.as_game"), () =>
				{
					draft.SetZoom(null);
					SayAnd(StudioText.Get("map.said.zoom"), "map.zoom_changed");
				}, ButtonKind.Plain, 150f, 40f)).name = "Zoom as the game does";
			}
			WordsUi.Note(card, StudioText.Get("map.zoom.note", ("shape", AtlasBoard.Shapes.FirstOrDefault(s => Mathf.Approximately(s.aspect, AtlasBoard.Aspect)).name ?? "16:9"))).name = "Zoom note";
		}

		private void SayAnd(string words, string happened)
		{
			Say(words);
			StudioEvents.Raise(happened, ("map", draft.Id));
			FillSide();
		}
	}
}
