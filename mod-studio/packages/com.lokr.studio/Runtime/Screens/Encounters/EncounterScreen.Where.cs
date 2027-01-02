using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content.Encounters;
using Ironhide.Legends.Model.Game.Encounters;
using Lokr.Studio.Encounters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The encounter screen's Where and Camera and music sections: the place the fight is fought on (picked from the mod's places and the game's battlefields, said with what it has), its version (one of the place's variants, or picked by chance), the rooms that follow it ("Then the party goes on to…", its stages, in order), walking the party in as a later room begins; its music (a song of the game's or the mod's, heard with ▶; silence; the game's own) and its camera (a box, fitted to the place or its walkable hexes, a locked zoom or a range, and the walkable hexes the box leaves out said as the game's camera check says them).</summary>
	public sealed partial class EncounterScreen
	{
		/// <summary>The step a later room's opening plays first to walk the party in (quest-json.md, Fights over several rooms).</summary>
		public static JSONObject WalkIn()
		{
			return FightSteps.Call("MoveTeamToTarget", FightSteps.Call("GetHeroTeam"), FightSteps.Call("GetHeroTeamSpawnPositions"), true);
		}

		/// <summary>The game's default opening (its default script's OnStart: the curtain rising, the fight starting), read from the game's content, or null.</summary>
		public static JSONNode DefaultOpening()
		{
			try
			{
				using (Ironhide.Legends.Model.Content.ContentSet.Use(StudioContent.Game))
				{
					JSONNode script = EncounterJsonLoader.Read(EncounterJsonLoader.DefaultScript);
					JSONNode cinematics = script != null && script.HasKey("cinematics") ? script["cinematics"] : null;
					return cinematics != null && cinematics.HasKey("OnStart") && cinematics["OnStart"].IsArray ? cinematics["OnStart"].Clone() : null;
				}
			}
			catch (FormatException exception)
			{
				Debug.LogWarning("STUDIO_ENCOUNTER the game's default opening can't be read: " + exception.Message);
				return null;
			}
		}

		/// <summary>Whether the fight's opening starts by walking the party in.</summary>
		public bool WalksIn
		{
			get
			{
				JSONNode start = draft.At(new StepPath("cinematics", "OnStart", 0));
				return start != null && GamePatch.Same(start, WalkIn());
			}
		}

		private void WhereSection()
		{
			EncounterPlace place = Place;
			VerticalLayoutGroup card = WordsUi.Card(body, "The place");
			UiAnchors.Register("encounter.place", card);
			WordsUi.Heading(card.transform, StudioText.Get("encounters.where.heading"));
			WordsUi.Note(card.transform, StudioText.Get("encounters.where.note"));
			TextMeshProUGUI name = Ui.Text(card.transform, StudioText.Get("encounters.where.place", ("place", GameNames.Encounter(draft.Battlefield)), ("id", draft.Battlefield)), WordsUi.TextSize + 2f, true, "text");
			name.name = "Place name";
			name.richText = false;
			WordsUi.Note(card.transform, PlaceWords(place)).name = "Place words";
			FlowLayout buttons = WordsUi.Chips(card.transform, "Place buttons");
			UiAnchors.Register("encounter.pick_place", WorkbenchUi.Small(buttons.transform, StudioText.Get("encounters.where.pick"), () => EncounterPickers.Place(app, draft.ModRoot, draft.Battlefield, picked => SetPlace(picked)), ButtonKind.Plain, 200f, 40f)).name = "Pick a place";
			PreviewCard(card.transform, place);
			VariantCard(place);
			RoomsCard();
		}

		/// <summary>What a place has, in words: where it comes from, its board's size, how many it seats, the units it places itself, its named positions.</summary>
		public string PlaceWords(EncounterPlace place)
		{
			if (!place.Found)
			{
				return StudioText.Get("encounters.where.unread", ("why", place.Problem ?? ""));
			}
			string from = draft.NewBoard != null ? StudioText.Get("encounters.where.from_new") : place.Own ? StudioText.Get("encounters.where.from_mod") : StudioText.Get("encounters.where.from_game");
			int units = place.Units.Count(u => !u.Hero);
			string size = place.Layout == null ? "" : StudioText.Get("encounters.where.size", ("width", place.Layout.width), ("height", place.Layout.height), ("walkable", place.Layout.hexes.Count(h => h.walkable)));
			return StudioText.Get("encounters.where.words", ("from", from), ("size", size), ("seats", place.Seats), ("units", StudioText.Plural("encounters.where.units", units)), ("positions", StudioText.Plural("encounters.where.positions_count", place.Positions.Count)));
		}

		/// <summary>Plays the fight on another place (null or its own name: the place of its name), one step of Undo; whether it changed.</summary>
		public bool SetPlace(string battlefield)
		{
			if (string.IsNullOrEmpty(battlefield))
			{
				return false;
			}
			bool changed = draft.Set("battlefield", new JSONString(battlefield));
			if (changed)
			{
				Say(StudioText.Get("encounters.said.place", ("place", GameNames.Encounter(battlefield))));
				StudioEvents.Raise("encounter.place_picked", ("place", battlefield));
				FillBody();
				FillSide();
			}
			return changed;
		}

		private void VariantCard(EncounterPlace place)
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Version");
			WordsUi.Heading(card.transform, StudioText.Get("encounters.where.version"));
			JSONNode variant = draft.Field("variant");
			if (variant != null && variant.IsObject)
			{
				JSONNode weights = variant.HasKey("weights") ? variant["weights"] : null;
				string words = weights != null && weights.IsObject ? StudioText.List(weights.Linq.Select(w => StudioText.Get("encounters.where.weight", ("version", w.Key), ("weight", FightWords.Shown(w.Value.AsDouble))))) : variant.ToString();
				WordsUi.Note(card.transform, StudioText.Get("encounters.where.by_weights", ("weights", words))).name = "Version weights";
			}
			if (place.Variants.Count <= 1 && (variant == null || !variant.IsObject))
			{
				WordsUi.Note(card.transform, place.Variants.Count == 1 ? StudioText.Get("encounters.where.one_version", ("version", place.Variants[0])) : StudioText.Get("encounters.where.no_versions")).name = "One version";
				return;
			}
			FlowLayout chips = WordsUi.Chips(card.transform, "Versions");
			WordsUi.Choice(chips.transform, StudioText.Get("encounters.where.by_chance"), variant == null, () =>
			{
				draft.Set("variant", null);
				FillBody();
			}).name = "By chance";
			foreach (string name in place.Variants)
			{
				string picked = name;
				WordsUi.Choice(chips.transform, name, variant != null && variant.IsString && variant.Value == name, () =>
				{
					draft.Set("variant", new JSONString(picked));
					FillBody();
				}).name = "Version " + name;
			}
		}

		private void RoomsCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Rooms");
			UiAnchors.Register("encounter.rooms", card);
			WordsUi.Heading(card.transform, StudioText.Get("encounters.where.rooms"));
			WordsUi.Note(card.transform, StudioText.Get("encounters.where.rooms_note"));
			List<JSONNode> stages = draft.List("stages");
			if (stages.Count == 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("encounters.where.no_rooms")).name = "No rooms";
			}
			for (int i = 0; i < stages.Count; i++)
			{
				int at = i;
				string id = stages[i].Value;
				HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Room " + id);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("encounters.where.room", ("n", i + 2), ("fight", GameNames.Encounter(id)), ("id", id)), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.node.up"), () =>
				{
					draft.MoveItem("stages", at, -1);
					FillBody();
				}, ButtonKind.Plain, 90f, 38f).name = "Room up " + i;
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
				{
					draft.SetItem("stages", at, null);
					FillBody();
				}, ButtonKind.Plain, 120f, 38f).name = "Take out room " + i;
			}
			FlowLayout buttons = WordsUi.Chips(card.transform, "Room buttons");
			UiAnchors.Register("encounter.add_room", WorkbenchUi.Small(buttons.transform, StudioText.Get("encounters.where.add_room"), () => EncounterPickers.Fight(app, draft.ModRoot, picked => AddRoom(picked), StudioText.Get("encounters.pick.room_title")), ButtonKind.Plain, 220f, 40f)).name = "Add a room";
			HorizontalLayoutGroup walk = Ui.Row(card.transform, 10f, null, "Walk in");
			walk.childAlignment = TextAnchor.MiddleLeft;
			bool walks = WalksIn;
			ThemedButton walkButton = WordsUi.Choice(walk.transform, StudioText.Get("encounters.where.walk_in"), walks, () => SetWalkIn(!walks));
			walkButton.name = "Walk the party in";
			UiAnchors.Register("encounter.walk_in", walkButton);
			TextMeshProUGUI walkNote = WordsUi.Note(walk.transform, StudioText.Get("encounters.where.walk_note"));
			Ui.Size(walkNote, flexibleWidth: 1f).minWidth = 0f;
		}

		/// <summary>Adds a room after the fight (its stages), one step of Undo; whether it was added.</summary>
		public bool AddRoom(string encounter)
		{
			if (string.IsNullOrEmpty(encounter) || encounter == draft.Id || draft.List("stages").Any(s => s.Value == encounter))
			{
				return false;
			}
			List<JSONNode> stages = draft.List("stages");
			stages.Add(new JSONString(encounter));
			if (!draft.SetList("stages", stages))
			{
				return false;
			}
			Say(StudioText.Get("encounters.said.room", ("fight", GameNames.Encounter(encounter))));
			FillBody();
			return true;
		}

		/// <summary>Walks the party in as the fight begins (the walk step first in its opening, the game's default opening after it when the fight had none of its own) or stops doing so (back to the game's default opening when that is all that is left), one step of Undo; whether it changed.</summary>
		public bool SetWalkIn(bool on)
		{
			if (on == WalksIn)
			{
				return false;
			}
			JSONNode opening = draft.At(new StepPath("cinematics", "OnStart"));
			JSONNode games = DefaultOpening();
			bool changed;
			if (on)
			{
				JSONArray steps = new JSONArray();
				steps.Add(WalkIn());
				foreach (JSONNode step in (opening != null && opening.IsArray ? opening : games ?? new JSONArray()).Children)
				{
					steps.Add(step.Clone());
				}
				changed = draft.SetAt(new StepPath("cinematics", "OnStart"), steps);
			}
			else
			{
				JSONArray rest = new JSONArray();
				foreach (JSONNode step in opening.Children.Skip(1))
				{
					rest.Add(step.Clone());
				}
				changed = games != null && GamePatch.Same(rest, games) ? draft.SetAt(new StepPath("cinematics", "OnStart"), null) : draft.SetAt(new StepPath("cinematics", "OnStart"), rest);
				if (draft.CinematicNames.Count == 0 && draft.Field("cinematics") != null)
				{
					draft.Set("cinematics", null);
				}
			}
			if (changed)
			{
				StudioEvents.Raise("encounter.walk_in", ("on", on ? "yes" : "no"));
				Say(on ? StudioText.Get("encounters.said.walk_in") : StudioText.Get("encounters.said.no_walk_in"));
				FillBody();
			}
			return changed;
		}

		private void CameraSection()
		{
			MusicCard();
			CameraCard();
		}

		private void MusicCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Music");
			UiAnchors.Register("encounter.music", card);
			WordsUi.Heading(card.transform, StudioText.Get("encounters.music.heading"));
			WordsUi.Note(card.transform, FightWords.MusicWords(draft.Json)).name = "Music words";
			FlowLayout buttons = WordsUi.Chips(card.transform, "Music buttons");
			UiAnchors.Register("encounter.pick_music", WorkbenchUi.Small(buttons.transform, StudioText.Get("encounters.music.pick"), () => app?.ShowDialog(new FightMusicDialog(draft.ModRoot, draft.Text(EncounterMusic.Field), picked => SetMusic(picked))), ButtonKind.Plain, 200f, 40f)).name = "Pick the music";
			WorkbenchUi.Small(buttons.transform, StudioText.Get("encounters.music.silence"), () => SetMusic(EncounterMusic.None), ButtonKind.Plain, 150f, 40f).name = "Silence";
			WorkbenchUi.Small(buttons.transform, StudioText.Get("encounters.music.games_own"), () => SetMusic(null), ButtonKind.Plain, 200f, 40f).name = "The game's own";
			WordsUi.Note(card.transform, StudioText.Get("encounters.music.note"));
		}

		/// <summary>Sets the music the fight starts with (EncounterMusic.None: silence; null: the game's own), one step of Undo; whether it changed.</summary>
		public bool SetMusic(string track)
		{
			bool changed = draft.Set(EncounterMusic.Field, string.IsNullOrEmpty(track) ? null : new JSONString(track));
			if (changed)
			{
				Say(StudioText.Get("encounters.said.music", ("music", FightWords.MusicWords(draft.Json))));
				FillBody();
			}
			return changed;
		}

		private void CameraCard()
		{
			EncounterPlace place = Place;
			VerticalLayoutGroup card = WordsUi.Card(body, "Camera");
			UiAnchors.Register("encounter.camera", card);
			WordsUi.Heading(card.transform, StudioText.Get("encounters.camera.heading"));
			WordsUi.Note(card.transform, FightWords.CameraWords(draft.Json)).name = "Camera words";
			FlowLayout fits = WordsUi.Chips(card.transform, "Camera fits");
			UiAnchors.Register("encounter.fit_place", WorkbenchUi.Small(fits.transform, StudioText.Get("encounters.camera.fit_place"), () => FitCamera(false), ButtonKind.Plain, 200f, 40f)).name = "Fit to the place";
			WorkbenchUi.Small(fits.transform, StudioText.Get("encounters.camera.fit_walkable"), () => FitCamera(true), ButtonKind.Plain, 260f, 40f).name = "Fit to the walkable hexes";
			WorkbenchUi.Small(fits.transform, StudioText.Get("encounters.camera.no_box"), () => SetCameraPart("bounds", null), ButtonKind.Plain, 150f, 40f).name = "No box";
			double[] bounds = FightWords.Bounds(draft.Json);
			if (bounds != null)
			{
				string[] sides = { "left", "bottom", "right", "top" };
				for (int i = 0; i < 4; i++)
				{
					int side = i;
					HorizontalLayoutGroup row = Ui.Row(card.transform, 12f, null, "Box " + sides[i]);
					row.childAlignment = TextAnchor.MiddleLeft;
					row.childForceExpandWidth = false;
					Ui.Text(row.transform, FightWords.BoxSideName(sides[i]), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
					WordsUi.Stepper(row.transform, FightWords.Shown(bounds[i]), step =>
					{
						double[] now = FightWords.Bounds(draft.Json) ?? bounds;
						now[side] = Math.Round(now[side] + step * 0.5, 2);
						SetBounds(now);
					}).name = "Box number " + sides[i];
				}
			}
			JSONNode camera = draft.Field("camera");
			double? zoom = FightWords.Number(camera, "zoom");
			bool range = camera != null && camera.IsObject && camera.HasKey("zooms");
			FlowLayout zooms = WordsUi.Chips(card.transform, "Zoom choices");
			WordsUi.Choice(zooms.transform, StudioText.Get("encounters.camera.zoom_game"), !zoom.HasValue && !range, () =>
			{
				SetCameraPart("zoom", null);
				SetCameraPart("zooms", null);
			}).name = "The game's zoom";
			WordsUi.Choice(zooms.transform, StudioText.Get("encounters.camera.zoom_lock"), zoom.HasValue, () => SetCameraPart("zoom", FightSteps.NumberNode(2.5))).name = "A locked zoom";
			WordsUi.Choice(zooms.transform, StudioText.Get("encounters.camera.zoom_range"), range, () =>
			{
				JSONArray pair = new JSONArray();
				pair.Add(2.2);
				pair.Add(3.1);
				SetCameraPart("zooms", pair);
			}).name = "A zoom range";
			if (zoom.HasValue)
			{
				NumberRow(card.transform, StudioText.Get("encounters.camera.zoom_at"), zoom.Value, 0.1, v => SetCameraPart("zoom", FightSteps.NumberNode(Math.Max(0.5, v))), "Zoom number");
			}
			if (range && camera["zooms"].IsArray && camera["zooms"].Count == 2)
			{
				double near = camera["zooms"][0].AsDouble;
				double wide = camera["zooms"][1].AsDouble;
				NumberRow(card.transform, StudioText.Get("encounters.camera.zoom_near"), near, 0.1, v => SetZooms(Math.Max(0.5, v), wide), "Zoom near");
				NumberRow(card.transform, StudioText.Get("encounters.camera.zoom_wide"), wide, 0.1, v => SetZooms(near, Math.Max(near, v)), "Zoom wide");
			}
			string unseen = Unseen(place);
			if (unseen != null)
			{
				WordsUi.Note(card.transform, StudioText.Get("encounters.camera.unseen", ("what", unseen))).name = "Unseen";
			}
			WordsUi.Note(card.transform, StudioText.Get("encounters.camera.note"));
		}

		private void NumberRow(Transform parent, string label, double value, double by, Action<double> set, string name)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 12f, null, name);
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Ui.Text(row.transform, label, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			WordsUi.Stepper(row.transform, FightWords.Shown(value), step => set(Math.Round(value + step * by, 2))).name = name;
		}

		/// <summary>What the camera's box leaves out of the place's walkable hexes (the game's EncounterCamera.Unseen), or null.</summary>
		public string Unseen(EncounterPlace place)
		{
			JSONNode camera = draft.Field("camera");
			if (camera == null || !place.Found)
			{
				return null;
			}
			try
			{
				EncounterCamera read = EncounterCamera.Parse(camera);
				return read == null || !read.HasBounds ? null : read.Unseen(place.WalkableCentres);
			}
			catch (Exception exception) when (exception is FormatException || exception is ArgumentException)
			{
				return null;
			}
		}

		/// <summary>Fits the camera's box to the place (its camera's box as the fight measures it) or to its walkable hexes (with half a hex around), one step of Undo; whether it changed.</summary>
		public bool FitCamera(bool walkable)
		{
			EncounterPlace place = Place;
			if (!place.Found || place.Layout == null)
			{
				Say(StudioText.Get("encounters.said.no_fit"), true);
				return false;
			}
			Rect box;
			if (walkable)
			{
				List<Vector2> centres = place.WalkableCentres;
				if (centres.Count == 0)
				{
					return false;
				}
				box = Rect.MinMaxRect(centres.Min(c => c.x) - 0.6f, centres.Min(c => c.y) - 0.5f, centres.Max(c => c.x) + 0.6f, centres.Max(c => c.y) + 0.5f);
			}
			else
			{
				box = place.Layout.camera.width > 0f ? place.Layout.camera : new Rect(place.Layout.art.min, place.Layout.art.size);
			}
			bool changed = SetBounds(new double[] { box.xMin, box.yMin, box.xMax, box.yMax });
			if (changed)
			{
				Say(walkable ? StudioText.Get("encounters.said.fit_walkable") : StudioText.Get("encounters.said.fit_place"));
			}
			return changed;
		}

		private bool SetBounds(double[] bounds)
		{
			JSONArray box = new JSONArray();
			foreach (double value in bounds)
			{
				box.Add(Math.Round(value, 2));
			}
			return SetCameraPart("bounds", box);
		}

		private bool SetZooms(double near, double wide)
		{
			JSONArray pair = new JSONArray();
			pair.Add(Math.Round(near, 2));
			pair.Add(Math.Round(wide, 2));
			return SetCameraPart("zooms", pair);
		}

		/// <summary>Sets a part of the camera (bounds, zoom, zooms; null takes it out, and the camera with its last part), one step of Undo; whether it changed.</summary>
		public bool SetCameraPart(string part, JSONNode value)
		{
			JSONNode had = draft.Field("camera");
			JSONObject camera = had != null && had.IsObject ? (JSONObject)had.Clone() : new JSONObject();
			if (value == null)
			{
				camera.Remove(part);
			}
			else
			{
				camera[part] = value.Clone();
			}
			if (part == "zoom" && value != null)
			{
				camera.Remove("zooms");
			}
			if (part == "zooms" && value != null)
			{
				camera.Remove("zoom");
			}
			bool changed = draft.Set("camera", camera.Count == 0 ? null : camera);
			if (changed)
			{
				FillBody();
			}
			return changed;
		}
	}
}
