using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Game;
using Lokr.Studio.Adventures;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	public sealed partial class BattlefieldScreen : IPieceCardHost
	{
		private RectTransform popLayer;

		private Popover popover;

		/// <summary>The program.</summary>
		public StudioApp App => app;

		/// <summary>Where the pickers open.</summary>
		public RectTransform PopLayer => popLayer;

		/// <summary>A battlefield's pieces have an id, a place and a group.</summary>
		public bool InFile => false;

		/// <summary>A battlefield's pieces take no clicks (a click in a fight picks a hex).</summary>
		public bool TakesClicks => false;

		/// <summary>A battlefield's pieces are a fight's.</summary>
		public bool OnBattlefield => true;

		/// <summary>The content effects, sounds and units are picked from: the mods folder's.</summary>
		public StudioContent Content => WorkbenchSession.ContentOf(Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar)), null);

		/// <summary>The battlefield's groups.</summary>
		public IList<string> Groups => draft.Host.GroupNames;

		/// <summary>The piece of scenery picked, or null.</summary>
		public string SelectedPiece => selected?.kind == BattlefieldPick.Piece ? selected.name : null;

		/// <summary>A piece by id.</summary>
		public JSONNode Piece(string id)
		{
			return draft.Host.Map.PieceOf(id);
		}

		/// <summary>Changes a piece, one step of Undo, and says it.</summary>
		public bool Change(string id, Func<JSONNode, bool> change, string saidNow)
		{
			bool changed = draft.Host.ChangePiece(id, change);
			if (changed)
			{
				Say(saidNow);
				StudioEvents.Raise("battlefield.piece_changed", ("piece", id));
			}
			return changed;
		}

		/// <summary>Renames a piece (picked under its new id).</summary>
		public string RenamePiece(string id, string to)
		{
			string why = draft.Host.RenamePiece(id, to);
			string now = (to ?? "").Trim();
			if (why == null && now.Length > 0 && now != id)
			{
				selected = new BattlefieldPick { kind = BattlefieldPick.Piece, name = now };
				Say(StudioText.Get("map.said.piece_renamed", ("from", id), ("to", now)));
				ShowOnBoard();
			}
			return why;
		}

		/// <summary>Takes a piece off and says so.</summary>
		public void Remove(string id)
		{
			if (draft.Host.RemovePiece(id))
			{
				Say(StudioText.Get("map.said.piece_removed", ("piece", id)));
				Pick(null);
			}
		}

		/// <summary>Moves a piece so it stands at a place.</summary>
		public void MoveTo(string id, Vector2 at)
		{
			if (draft.Host.MovePiece(id, at))
			{
				StudioEvents.Raise("battlefield.piece_moved", ("piece", id));
			}
		}

		/// <summary>Where a piece stands on the battlefield.</summary>
		public Vector2 PlaceOf(string id)
		{
			return draft.Host.PlaceOf(id);
		}

		/// <summary>Picks a picture of the modder's and gives it to a piece.</summary>
		public void PickPicture(string id, string stem, Func<JSONNode, string, bool> set)
		{
			FilePicker.Pick(app, MapScreen.ScenePictureUse(draft.ModRoot), path => UsePicture(id, path, stem, set));
		}

		/// <summary>Gives a piece's look a picture read from the modder's file (written into the battlefield's folder on Save); its name, or null.</summary>
		public string UsePicture(string id, string path, string stem, Func<JSONNode, string, bool> set)
		{
			AtlasArt art = ReadPicture(path);
			if (art == null)
			{
				return null;
			}
			string name = draft.Host.UsePicture(id, art, stem, set);
			if (name != null)
			{
				Say(StudioText.Get("map.said.piece_picture", ("piece", id), ("file", Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar)))));
			}
			FillSide();
			return name;
		}

		/// <summary>A picture by name in words: read this session (written into the place's folder on Save), in the place's folder, the mod's or the game's, or missing.</summary>
		public string PictureWords(string name)
		{
			AtlasArt read = draft.Host.PendingPicture(name);
			if (read != null)
			{
				return read.Animated ? StudioText.Get("battlefield.picture.read_animated", ("frames", read.Frames.Count.ToString(CultureInfo.InvariantCulture)), ("fps", read.FpsText)) : StudioText.Get("battlefield.picture.read_still");
			}
			string onDisk = draft.Host.PictureOnDisk(name);
			if (onDisk != null)
			{
				return Directory.Exists(onDisk) ? StudioText.Get("battlefield.picture.folder_animated") : StudioText.Get("battlefield.picture.folder_still");
			}
			return draft.Pictures.Exists(name, true) ? StudioText.Get("piece.picture.found") : StudioText.Get("piece.picture.missing");
		}

		/// <summary>Makes a group.</summary>
		public string AddGroup()
		{
			return draft.Host.AddGroup();
		}

		/// <summary>A group's chance.</summary>
		public float GroupChance(string group)
		{
			return draft.Host.GroupChance(group);
		}

		/// <summary>Sets a group's chance.</summary>
		public void SetGroupChance(string group, float chance)
		{
			draft.Host.SetGroupChance(group, chance);
		}

		/// <summary>What the game's checks find in a piece: the battlefield's scenery checks (BoardScenery.Problems on the battlefield) about this piece, "scenery[i] (id): " taken off.</summary>
		public List<string> Problems(string id)
		{
			JSONNode spec = draft.Spec();
			Func<string, string> onDisk = BoardScenery.PictureProblem(draft.FolderPath, draft.ModRoot);
			string mark = "(" + id + "): ";
			return BoardScenery.Problems(spec, name => draft.Host.PendingPicture(name) != null ? null : onDisk(name)).Where(p => p.Contains(mark)).Select(p => p.Substring(p.IndexOf(mark, StringComparison.Ordinal) + mark.Length)).ToList();
		}

		/// <summary>A battlefield's pieces take no clicks.</summary>
		public TriedClick TryClick(string id)
		{
			return new TriedClick { Refused = StudioText.Get("battlefield.no_clicks") };
		}

		/// <summary>Gives a piece a path.</summary>
		public bool AddPath(string id)
		{
			bool added = draft.Host.AddPath(id);
			if (added)
			{
				Say(StudioText.Get("map.said.path", ("piece", id)));
			}
			return added;
		}

		/// <summary>Adds a point to a piece's path.</summary>
		public int AddPathPoint(string id)
		{
			return draft.Host.AddPathPoint(id);
		}

		/// <summary>Takes a point off a piece's path.</summary>
		public bool RemovePathPoint(string id, int index)
		{
			return draft.Host.RemovePathPoint(id, index);
		}

		/// <summary>Lays the side out again.</summary>
		public void Refill()
		{
			FillSide();
		}

		/// <summary>A new piece showing a picture of the modder's (still or animated) at the board's middle, picked; its id, or null when the file can't be one (said on the bar).</summary>
		public string AddPicture(string path)
		{
			AtlasArt art = ReadPicture(path);
			if (art == null)
			{
				return null;
			}
			string id = draft.Host.AddPiece(PieceKind.Picture, NewPlace(), Path.GetFileName((path ?? "").TrimEnd(Path.DirectorySeparatorChar)), art);
			Added(id);
			return id;
		}

		/// <summary>A new piece showing an effect (the mod's or the game's) at the board's middle, picked; its id.</summary>
		public string AddEffect(string effect)
		{
			string id = draft.Host.AddPiece(PieceKind.Effect, NewPlace(), effect);
			Added(id);
			return id;
		}

		/// <summary>A new piece that only plays a sound at the board's middle, picked; its id.</summary>
		public string AddSound(string sound)
		{
			string id = draft.Host.AddPiece(PieceKind.Sound, NewPlace(), sound);
			Added(id);
			return id;
		}

		/// <summary>Where a piece is drawn (BoardScenery.Layers: on the ground, among the units, over everything), one step of Undo.</summary>
		public bool SetLayer(string id, string layer)
		{
			string now = Piece(id)?.HasKey("layer") == true ? Piece(id)["layer"].Value : BoardScenery.Units;
			if (now == layer)
			{
				return false;
			}
			return Change(id, piece =>
			{
				if (layer == BoardScenery.Units)
				{
					piece.Remove("layer");
				}
				else
				{
					piece["layer"] = layer;
				}
				return true;
			}, StudioText.Get("battlefield.said.layer", ("piece", id), ("layer", LayerWords(layer))));
		}

		/// <summary>A piece's layer in words.</summary>
		public static string LayerWords(string layer)
		{
			return layer == BoardScenery.Ground ? StudioText.Get("battlefield.layer.ground") : layer == BoardScenery.Front ? StudioText.Get("battlefield.layer.front") : StudioText.Get("battlefield.layer.units");
		}

		private void SceneryTools(Transform tools)
		{
			UiAnchors.Register("battlefield.add_picture", WorkbenchUi.Small(tools, StudioText.Get("battlefield.add_picture"), () => FilePicker.Pick(app, MapScreen.ScenePictureUse(draft.ModRoot), path => AddPicture(path)), ButtonKind.Plain, 120f, 42f)).name = "Add a picture";
			ThemedButton effect = WorkbenchUi.Small(tools, StudioText.Get("battlefield.add_effect"), null, ButtonKind.Plain, 110f, 42f);
			effect.name = "Add an effect";
			UiAnchors.Register("battlefield.add_effect", effect);
			effect.onClick.AddListener(() => popover = LookPicker.Show(popLayer, (RectTransform)effect.transform, StudioText.Get("piece.ask_effect"), Lokr.Studio.Effects.LookKind.Effect, null, Content, false, false, false, picked =>
			{
				if (!string.IsNullOrEmpty(picked))
				{
					AddEffect(picked);
				}
			}, null));
			ThemedButton sound = WorkbenchUi.Small(tools, StudioText.Get("battlefield.add_sound"), null, ButtonKind.Plain, 110f, 42f);
			sound.name = "Add a sound";
			sound.onClick.AddListener(() => popover = LookPicker.Sounds(popLayer, (RectTransform)sound.transform, null, Content, picked =>
			{
				if (!string.IsNullOrEmpty(picked))
				{
					AddSound(picked);
				}
			}));
		}

		private Vector2 NewPlace()
		{
			return board != null ? board.Middle() : Vector2.zero;
		}

		private void Added(string id)
		{
			if (id == null)
			{
				return;
			}
			Say(StudioText.Get("map.said.piece_added", ("piece", id)));
			StudioEvents.Raise("battlefield.piece_added", ("piece", id));
			Pick(new BattlefieldPick { kind = BattlefieldPick.Piece, name = id });
		}

		/// <summary>The modder's art read as a battlefield's picture (AtlasArt.Read: animated when it has frames), drawn sharp when it looks like pixel art or the mod draws all its pictures sharp; null when it can't be one, said on the bar.</summary>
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
	}
}
