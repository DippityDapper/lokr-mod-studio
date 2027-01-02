using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Scenery;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>What a piece card edits and asks (a map's piece on the map screen, a spawnable piece.json on the piece screen, a battlefield's piece later): the piece's settings as a JSON tree changed one step of Undo at a time, the pictures read from the modder's art, the groups, the game's checks for it, and a click tried.</summary>
	public interface IPieceCardHost
	{
		/// <summary>The mod's folder.</summary>
		string ModRoot { get; }

		/// <summary>The program (dialogs, pickers).</summary>
		StudioApp App { get; }

		/// <summary>Where the card's pickers open over the screen.</summary>
		RectTransform PopLayer { get; }

		/// <summary>Whether the piece is a piece.json (no id, place or group of its own).</summary>
		bool InFile { get; }

		/// <summary>Whether "When clicked…" is offered (a map's pieces take clicks).</summary>
		bool TakesClicks { get; }

		/// <summary>Whether the piece is on a battlefield (a fight's steps show, hide and switch it, in the place's units), else on a map or in its own file.</summary>
		bool OnBattlefield { get; }

		/// <summary>A piece's settings by id as they are now, or null.</summary>
		JSONNode Piece(string id);

		/// <summary>Changes a piece's settings (change says whether it changed anything), one step of Undo, then says it on the screen; whether it changed.</summary>
		bool Change(string id, Func<JSONNode, bool> change, string said);

		/// <summary>Gives the piece another id; why not in words, or null.</summary>
		string RenamePiece(string id, string to);

		/// <summary>Takes the piece off.</summary>
		void Remove(string id);

		/// <summary>Moves the piece so it stands at a place (its path with it).</summary>
		void MoveTo(string id, Vector2 at);

		/// <summary>Where the piece stands, in its board's units.</summary>
		Vector2 PlaceOf(string id);

		/// <summary>Picks a picture of the modder's (still or animated) and gives it to the piece through set (the piece and the picture's name), one step of Undo.</summary>
		void PickPicture(string id, string stem, Func<JSONNode, string, bool> set);

		/// <summary>A picture by name in words: still or animated (its frames and rate), read this session or the mod's, or the game's.</summary>
		string PictureWords(string name);

		/// <summary>The groups a piece can be one of (null: groups aren't offered).</summary>
		IList<string> Groups { get; }

		/// <summary>Makes a group; its name.</summary>
		string AddGroup();

		/// <summary>A group's chance that one of its pieces shows, 0 to 1.</summary>
		float GroupChance(string group);

		/// <summary>Sets a group's chance, 0 to 1.</summary>
		void SetGroupChance(string group, float chance);

		/// <summary>What the game's checks find in the piece, in its words.</summary>
		List<string> Problems(string id);

		/// <summary>Clicks the piece as a player would; what it did.</summary>
		TriedClick TryClick(string id);

		/// <summary>Adds or takes off a path (its handles on the board).</summary>
		bool AddPath(string id);

		/// <summary>Adds a point at the end of its path.</summary>
		int AddPathPoint(string id);

		/// <summary>Takes the last point off its path.</summary>
		bool RemovePathPoint(string id, int index);

		/// <summary>The content the effects and sounds are picked from.</summary>
		StudioContent Content { get; }

		/// <summary>Lays the screen's side out again.</summary>
		void Refill();
	}

	/// <summary>A piece of scenery's card in words (K5; battlefields reuse it): what it shows (a picture of your own, still or animated, an effect, or only a sound), where it stands, its size, flip and depth; "Moves along a path…" (points dragged on the board, speed, what it does at the end, turning the way it moves); "Plays…" (on and on, or every N to M seconds); its sound; "Shown sometimes…" (its chance); "One of a group…"; "Starts hidden"; "Looks a quest can switch to…" (its states); "When clicked…" (a sound, a punch, a picture played or a look switched to, a counter that at N gives an achievement or raises an event) with Try a click; and what the game's checks find in it. Every change is made through its host, one step of Undo.</summary>
	public static class PieceCard
	{
		/// <summary>Lays the card of a piece out in a column.</summary>
		public static void Fill(Transform parent, IPieceCardHost host, string id)
		{
			JSONNode piece = host.Piece(id);
			if (piece == null)
			{
				return;
			}
			Shows(parent, host, id, piece);
			Path(parent, host, id, piece);
			Plays(parent, host, id, piece);
			Sound(parent, host, id, piece);
			Sometimes(parent, host, id, piece);
			Looks(parent, host, id, piece);
			if (host.TakesClicks)
			{
				Clicks(parent, host, id, piece);
			}
			Checks(parent, host, id);
		}

		private static void Shows(Transform parent, IPieceCardHost host, string id, JSONNode piece)
		{
			VerticalLayoutGroup card = WordsUi.Card(parent, "Piece");
			UiAnchors.Register("map.piece", card);
			WordsUi.Heading(card.transform, host.InFile ? StudioText.Get("piece.heading_file", ("piece", id)) : StudioText.Get("piece.heading", ("piece", id))).name = "Piece heading";
			if (!host.InFile)
			{
				WordsUi.Note(card.transform, host.OnBattlefield ? StudioText.Get("piece.id_battlefield") : StudioText.Get("piece.id"));
				TMP_InputField idField = Ui.TextField(card.transform, StudioText.Get("piece.id_hint"), id, null);
				idField.name = "Piece id";
				idField.onEndEdit.AddListener(typed =>
				{
					string why = host.RenamePiece(id, typed);
					if (why != null)
					{
						host.App?.LinkBar?.Say(StudioText.Sentence(why), true);
					}
					host.Refill();
				});
			}
			WordsUi.Note(card.transform, StudioText.Get("piece.shows"));
			string shows = piece.HasKey("picture") ? StudioText.Get("piece.shows_picture", ("picture", piece["picture"].Value), ("what", host.PictureWords(piece["picture"].Value))) : piece.HasKey("effect") ? StudioText.Get("piece.shows_effect", ("effect", piece["effect"].Value)) : StudioText.Get("piece.shows_sound");
			TextMeshProUGUI said = Ui.Text(card.transform, shows, WordsUi.TextSize, true, "text");
			said.name = "Piece shows";
			said.richText = false;
			FlowLayout kinds = WordsUi.Chips(card.transform, "Shows buttons");
			UiAnchors.Register("map.piece_picture", WorkbenchUi.Small(kinds.transform, StudioText.Get("piece.pick_picture"), () => host.PickPicture(id, piece.HasKey("picture") ? piece["picture"].Value : id, (p, name) =>
			{
				p.Remove("effect");
				p["picture"] = name;
				return true;
			}), ButtonKind.Plain, 130f, 40f)).name = "Its picture";
			ThemedButton effect = WorkbenchUi.Small(kinds.transform, StudioText.Get("piece.pick_effect"), null, ButtonKind.Plain, 130f, 40f);
			effect.name = "Its effect";
			effect.onClick.AddListener(() => LookPicker.Show(host.PopLayer, (RectTransform)effect.transform, StudioText.Get("piece.ask_effect"), Lokr.Studio.Effects.LookKind.Effect, piece.HasKey("effect") ? piece["effect"].Value : null, host.Content, false, false, false, picked =>
			{
				if (!string.IsNullOrEmpty(picked))
				{
					host.Change(id, p =>
					{
						p.Remove("picture");
						p.Remove("states");
						p["effect"] = picked;
						return true;
					}, StudioText.Get("piece.said.effect", ("effect", picked)));
					host.Refill();
				}
			}, null));
			if (piece.HasKey("picture") || piece.HasKey("effect"))
			{
				WorkbenchUi.Small(kinds.transform, StudioText.Get("piece.only_sound"), () =>
				{
					host.Change(id, p =>
					{
						p.Remove("picture");
						p.Remove("effect");
						p.Remove("states");
						p.Remove("click");
						if (!p.HasKey("sound"))
						{
							p["sound"] = "";
						}
						return true;
					}, StudioText.Get("piece.said.only_sound"));
					host.Refill();
				}, ButtonKind.Plain, 130f, 40f).name = "Only a sound";
			}
			if (!host.InFile)
			{
				WordsUi.Note(card.transform, host.OnBattlefield ? StudioText.Get("piece.place_battlefield") : StudioText.Get("piece.place"));
				Vector2 place = host.PlaceOf(id);
				HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Place");
				row.childAlignment = TextAnchor.MiddleLeft;
				foreach ((string axis, float value) in new[] { ("x", place.x), ("y", place.y) })
				{
					string which = axis;
					Ui.Text(row.transform, axis, WordsUi.TextSize, true, "text").name = "Axis " + axis;
					TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("map.node.place_hint"), Number(value), null);
					field.name = "Piece " + axis;
					Ui.Size(field, 140f, 40f);
					field.onEndEdit.AddListener(text =>
					{
						if (Parse(text, out float typed))
						{
							Vector2 now = host.PlaceOf(id);
							host.MoveTo(id, which == "x" ? new Vector2(typed, now.y) : new Vector2(now.x, typed));
						}
						host.Refill();
					});
				}
			}
			WordsUi.Note(card.transform, StudioText.Get("piece.size"));
			HorizontalLayoutGroup size = Ui.Row(card.transform, 8f, null, "Size");
			size.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField scale = Ui.TextField(size.transform, StudioText.Get("piece.scale_hint"), piece.HasKey("scale") ? piece["scale"].Value : "1", null);
			scale.name = "Piece scale";
			Ui.Size(scale, 110f, 40f);
			scale.onEndEdit.AddListener(text =>
			{
				if (Parse(text, out float typed) && typed > 0f)
				{
					host.Change(id, p => Set(p, "scale", Mathf.Approximately(typed, 1f) ? null : MapDraft.Value(typed)), StudioText.Get("piece.said.scale"));
				}
				host.Refill();
			});
			bool flip = piece.HasKey("flip") && piece["flip"].IsBoolean && piece["flip"].AsBool;
			WordsUi.Choice(size.transform, StudioText.Get("piece.flip"), flip, () =>
			{
				host.Change(id, p => Set(p, "flip", flip ? null : new JSONBool(true)), StudioText.Get("piece.said.flip"));
				host.Refill();
			}).name = "Flip";
			WordsUi.Note(card.transform, StudioText.Get("piece.depth"));
			int depth = piece.HasKey("depth") && piece["depth"].IsNumber ? Mathf.RoundToInt(piece["depth"].AsFloat) : 0;
			WordsUi.Stepper(card.transform, depth == 0 ? StudioText.Get("piece.depth_height") : depth > 0 ? StudioText.Get("piece.depth_over", ("depth", depth.ToString(CultureInfo.InvariantCulture))) : StudioText.Get("piece.depth_under", ("depth", (-depth).ToString(CultureInfo.InvariantCulture))), step =>
			{
				int to = depth + step;
				host.Change(id, p => Set(p, "depth", to == 0 ? null : new JSONNumber(to)), StudioText.Get("piece.said.depth"));
				host.Refill();
			}).transform.parent.name = "Depth";
			if (!host.InFile)
			{
				FlowLayout remove = WordsUi.Chips(card.transform, "Remove");
				WorkbenchUi.Small(remove.transform, StudioText.Get("piece.remove"), () => host.Remove(id), ButtonKind.Danger, 160f, 40f).name = "Take the piece off";
			}
		}

		private static void Path(Transform parent, IPieceCardHost host, string id, JSONNode piece)
		{
			VerticalLayoutGroup card = WordsUi.Card(parent, "Path");
			WordsUi.Heading(card.transform, StudioText.Get("piece.path"));
			if (!piece.HasKey("path") || !piece["path"].IsObject)
			{
				WordsUi.Note(card.transform, StudioText.Get("piece.path.none"));
				FlowLayout give = WordsUi.Chips(card.transform, "Path buttons");
				UiAnchors.Register("map.piece_path", WorkbenchUi.Small(give.transform, StudioText.Get("piece.path.add"), () =>
				{
					if (host.AddPath(id))
					{
						StudioEvents.Raise("map.path_added", ("piece", id));
					}
					host.Refill();
				}, ButtonKind.Plain, 170f, 40f)).name = "Give it a path";
				return;
			}
			JSONNode path = piece["path"];
			int points = ScenePieces.PathPoints(path).Count;
			WordsUi.Note(card.transform, StudioText.Plural("piece.path.points", points));
			FlowLayout buttons = WordsUi.Chips(card.transform, "Path buttons");
			WorkbenchUi.Small(buttons.transform, StudioText.Get("piece.path.add_point"), () =>
			{
				host.AddPathPoint(id);
				host.Refill();
			}, ButtonKind.Plain, 130f, 40f).name = "Add a point";
			if (points > 2)
			{
				WorkbenchUi.Small(buttons.transform, StudioText.Get("piece.path.remove_point"), () =>
				{
					host.RemovePathPoint(id, points - 1);
					host.Refill();
				}, ButtonKind.Plain, 150f, 40f).name = "Take the last point off";
			}
			WorkbenchUi.Small(buttons.transform, StudioText.Get("piece.path.remove"), () =>
			{
				host.Change(id, p => Set(p, "path", null), StudioText.Get("piece.said.no_path"));
				host.Refill();
			}, ButtonKind.Plain, 110f, 40f).name = "No path";
			WordsUi.Note(card.transform, host.OnBattlefield ? StudioText.Get("piece.path.speed_battlefield") : StudioText.Get("piece.path.speed"));
			TMP_InputField speed = Ui.TextField(card.transform, StudioText.Get("piece.path.speed_hint"), path.HasKey("speed") ? path["speed"].Value : "1", null);
			speed.name = "Path speed";
			Ui.Size(speed, 140f, 40f);
			speed.onEndEdit.AddListener(text =>
			{
				if (Parse(text, out float typed) && typed > 0f)
				{
					host.Change(id, p => Set(p["path"], "speed", Mathf.Approximately(typed, 1f) ? null : MapDraft.Value(typed)), StudioText.Get("piece.said.speed"));
				}
				host.Refill();
			});
			WordsUi.Note(card.transform, StudioText.Get("piece.path.end"));
			string loop = path.HasKey("loop") && path["loop"].IsString ? path["loop"].Value : ScenePieces.Restart;
			FlowLayout loops = WordsUi.Chips(card.transform, "Path end");
			foreach ((string value, string words) in new[] { (ScenePieces.Restart, StudioText.Get("piece.path.restart")), (ScenePieces.Back, StudioText.Get("piece.path.back")), (ScenePieces.Once, StudioText.Get("piece.path.once")) })
			{
				string chosen = value;
				WordsUi.Choice(loops.transform, words, loop == value, () =>
				{
					host.Change(id, p => Set(p["path"], "loop", chosen == ScenePieces.Restart ? null : new JSONString(chosen)), StudioText.Get("piece.said.loop"));
					host.Refill();
				}).name = "Path " + value;
			}
			bool face = path.HasKey("face") && path["face"].IsBoolean && path["face"].AsBool;
			WordsUi.Choice(card.transform, StudioText.Get("piece.path.face"), face, () =>
			{
				host.Change(id, p => Set(p["path"], "face", face ? null : new JSONBool(true)), StudioText.Get("piece.said.face"));
				host.Refill();
			}).name = "Turns the way it moves";
			WordsUi.Note(card.transform, StudioText.Get("piece.path.note"));
		}

		private static void Plays(Transform parent, IPieceCardHost host, string id, JSONNode piece)
		{
			if (!piece.HasKey("picture") && !piece.HasKey("effect"))
			{
				return;
			}
			VerticalLayoutGroup card = WordsUi.Card(parent, "Plays");
			WordsUi.Heading(card.transform, StudioText.Get("piece.plays"));
			Vector2? every = piece.HasKey("every") ? ScenePieces.Every(piece["every"]) : null;
			FlowLayout ways = WordsUi.Chips(card.transform, "Plays ways");
			WordsUi.Choice(ways.transform, StudioText.Get("piece.plays.always"), every == null, () =>
			{
				host.Change(id, p => Set(p, "every", null), StudioText.Get("piece.said.plays"));
				host.Refill();
			}).name = "On and on";
			WordsUi.Choice(ways.transform, StudioText.Get("piece.plays.every"), every != null, () =>
			{
				if (every == null)
				{
					host.Change(id, p => Set(p, "every", Range(new Vector2(5f, 10f))), StudioText.Get("piece.said.plays"));
				}
				host.Refill();
			}).name = "Every few seconds";
			if (every != null)
			{
				Seconds(card.transform, every.Value, range => host.Change(id, p => Set(p, "every", Range(range)), StudioText.Get("piece.said.plays")), host, "Plays every");
			}
			WordsUi.Note(card.transform, StudioText.Get("piece.plays.note"));
		}

		private static void Sound(Transform parent, IPieceCardHost host, string id, JSONNode piece)
		{
			VerticalLayoutGroup card = WordsUi.Card(parent, "Sound");
			WordsUi.Heading(card.transform, StudioText.Get("piece.sound"));
			JSONNode sound = piece.HasKey("sound") ? piece["sound"] : null;
			string name = sound == null ? "" : sound.IsString ? sound.Value : sound.IsObject && sound.HasKey("name") ? sound["name"].Value : "";
			Vector2? every = sound != null && sound.IsObject && sound.HasKey("every") ? ScenePieces.Every(sound["every"]) : null;
			ThemedButton pick = WorkbenchUi.Small(card.transform, string.IsNullOrEmpty(name) ? StudioText.Get("piece.sound.none") : name, null, ButtonKind.Plain, 300f, 40f);
			pick.name = "Piece sound";
			pick.onClick.AddListener(() => LookPicker.Sounds(host.PopLayer, (RectTransform)pick.transform, name, host.Content, picked =>
			{
				host.Change(id, p =>
				{
					if (string.IsNullOrEmpty(picked))
					{
						return Set(p, "sound", null);
					}
					if (p.HasKey("sound") && p["sound"].IsObject)
					{
						p["sound"]["name"] = picked;
						return true;
					}
					return Set(p, "sound", new JSONString(picked));
				}, StudioText.Get("piece.said.sound"));
				host.Refill();
			}));
			if (string.IsNullOrEmpty(name) && sound == null)
			{
				WordsUi.Note(card.transform, StudioText.Get("piece.sound.note"));
				return;
			}
			FlowLayout ways = WordsUi.Chips(card.transform, "Sound ways");
			WordsUi.Choice(ways.transform, StudioText.Get("piece.sound.with_it"), every == null, () =>
			{
				host.Change(id, p => Set(p, "sound", new JSONString(name)), StudioText.Get("piece.said.sound"));
				host.Refill();
			}).name = "Sound as it plays";
			WordsUi.Choice(ways.transform, StudioText.Get("piece.sound.every"), every != null, () =>
			{
				if (every == null)
				{
					host.Change(id, p =>
					{
						JSONObject timed = new JSONObject();
						timed["name"] = name;
						timed["every"] = Range(new Vector2(4f, 9f));
						p["sound"] = timed;
						return true;
					}, StudioText.Get("piece.said.sound"));
				}
				host.Refill();
			}).name = "Sound every few seconds";
			if (every != null)
			{
				Seconds(card.transform, every.Value, range => host.Change(id, p =>
				{
					p["sound"]["every"] = Range(range);
					return true;
				}, StudioText.Get("piece.said.sound")), host, "Sound every");
			}
		}

		private static void Sometimes(Transform parent, IPieceCardHost host, string id, JSONNode piece)
		{
			VerticalLayoutGroup card = WordsUi.Card(parent, "Shown");
			WordsUi.Heading(card.transform, StudioText.Get("piece.shown"));
			bool hidden = piece.HasKey("hidden") && piece["hidden"].IsBoolean && piece["hidden"].AsBool;
			UiAnchors.Register("map.piece_hidden", WordsUi.Choice(card.transform, host.OnBattlefield ? StudioText.Get("piece.hidden_battlefield") : StudioText.Get("piece.hidden"), hidden, () =>
			{
				host.Change(id, p => Set(p, "hidden", hidden ? null : new JSONBool(true)), StudioText.Get("piece.said.hidden"));
				host.Refill();
			})).name = "Starts hidden";
			string group = piece.HasKey("group") && piece["group"].IsString ? piece["group"].Value : null;
			if (group == null)
			{
				WordsUi.Note(card.transform, host.OnBattlefield ? StudioText.Get("piece.chance_battlefield") : StudioText.Get("piece.chance"));
				float chance = piece.HasKey("chance") && piece["chance"].IsNumber ? Mathf.Clamp01(piece["chance"].AsFloat) : 1f;
				Percent(card.transform, chance, typed => host.Change(id, p => Set(p, "chance", typed >= 1f ? null : MapDraft.Value(typed)), StudioText.Get("piece.said.chance")), host, "Chance");
			}
			if (host.InFile || host.Groups == null)
			{
				return;
			}
			WordsUi.Note(card.transform, StudioText.Get("piece.group"));
			FlowLayout groups = WordsUi.Chips(card.transform, "Groups");
			WordsUi.Choice(groups.transform, StudioText.Get("piece.group.none"), group == null, () =>
			{
				host.Change(id, p => Set(p, "group", null), StudioText.Get("piece.said.group"));
				host.Refill();
			}).name = "No group";
			foreach (string name in host.Groups)
			{
				string chosen = name;
				WordsUi.Choice(groups.transform, name, group == name, () =>
				{
					host.Change(id, p =>
					{
						p.Remove("chance");
						p["group"] = chosen;
						return true;
					}, StudioText.Get("piece.said.group"));
					host.Refill();
				}).name = "Group " + name;
			}
			UiAnchors.Register("map.piece_group", WordsUi.Choice(groups.transform, StudioText.Get("piece.group.new"), false, () =>
			{
				string made = host.AddGroup();
				host.Change(id, p =>
				{
					p.Remove("chance");
					p["group"] = made;
					return true;
				}, StudioText.Get("piece.said.group"));
				host.Refill();
			})).name = "New group";
			if (group != null)
			{
				WordsUi.Note(card.transform, StudioText.Get("piece.group.chance", ("group", group)));
				Percent(card.transform, host.GroupChance(group), typed =>
				{
					host.SetGroupChance(group, typed);
					return true;
				}, host, "Group chance");
				WordsUi.Note(card.transform, host.OnBattlefield ? StudioText.Get("piece.group.note_battlefield") : StudioText.Get("piece.group.note"));
			}
		}

		private static void Looks(Transform parent, IPieceCardHost host, string id, JSONNode piece)
		{
			if (!piece.HasKey("picture"))
			{
				return;
			}
			VerticalLayoutGroup card = WordsUi.Card(parent, "Looks");
			WordsUi.Heading(card.transform, host.OnBattlefield ? StudioText.Get("piece.looks_battlefield") : StudioText.Get("piece.looks"));
			WordsUi.Note(card.transform, host.OnBattlefield ? StudioText.Get("piece.looks.note_battlefield") : StudioText.Get("piece.looks.note"));
			List<KeyValuePair<string, JSONNode>> states = piece.HasKey("states") && piece["states"].IsObject ? piece["states"].Linq.ToList() : new List<KeyValuePair<string, JSONNode>>();
			foreach (KeyValuePair<string, JSONNode> state in states)
			{
				string name = state.Key;
				HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Look " + name);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Get("piece.looks.state", ("state", name), ("picture", state.Value.Value)), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				WorkbenchUi.Small(row.transform, StudioText.Get("piece.looks.picture"), () => host.PickPicture(id, id + "_" + name, (p, picture) =>
				{
					p["states"][name] = picture;
					return true;
				}), ButtonKind.Plain, 110f, 40f).name = "Look picture";
				WorkbenchUi.Small(row.transform, StudioText.Get("piece.looks.remove"), () =>
				{
					host.Change(id, p =>
					{
						p["states"].Remove(name);
						if (p["states"].Count == 0)
						{
							p.Remove("states");
						}
						return true;
					}, StudioText.Get("piece.said.looks"));
					host.Refill();
				}, ButtonKind.Plain, 44f, 40f).name = "Take the look off";
			}
			FlowLayout add = WordsUi.Chips(card.transform, "Look buttons");
			UiAnchors.Register("map.piece_look", WorkbenchUi.Small(add.transform, StudioText.Get("piece.looks.add"), () =>
			{
				string name = Enumerable.Range(1, 100).Select(i => "look" + i).First(n => !states.Any(s => s.Key == n));
				host.PickPicture(id, id + "_" + name, (p, picture) =>
				{
					if (!p.HasKey("states") || !p["states"].IsObject)
					{
						p["states"] = new JSONObject();
					}
					p["states"][name] = picture;
					return true;
				});
			}, ButtonKind.Plain, 150f, 40f)).name = "Add a look";
		}

		private static void Clicks(Transform parent, IPieceCardHost host, string id, JSONNode piece)
		{
			VerticalLayoutGroup card = WordsUi.Card(parent, "Click");
			UiAnchors.Register("map.piece_click", card);
			WordsUi.Heading(card.transform, StudioText.Get("piece.click"));
			if (!piece.HasKey("picture") && !piece.HasKey("effect"))
			{
				WordsUi.Note(card.transform, StudioText.Get("piece.click.needs_look"));
				return;
			}
			JSONNode click = piece.HasKey("click") && piece["click"].IsObject ? piece["click"] : new JSONObject();
			WordsUi.Note(card.transform, StudioText.Get("piece.click.note"));
			Action(card.transform, host, id, piece, "click", click);
			WordsUi.Note(card.transform, StudioText.Get("piece.click.counter"));
			HorizontalLayoutGroup counted = Ui.Row(card.transform, 8f, null, "Counter");
			counted.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField counter = Ui.TextField(counted.transform, StudioText.Get("piece.click.counter_hint"), click.HasKey("counter") ? click["counter"].Value : "", null);
			counter.name = "Click counter";
			Ui.Size(counter, 200f, 40f);
			counter.onEndEdit.AddListener(text =>
			{
				string typed = (text ?? "").Trim();
				host.Change(id, p => Inner(p, "click", "counter", typed.Length == 0 ? null : new JSONString(typed), typed.Length == 0 ? new[] { "times", "then" } : null), StudioText.Get("piece.said.click"));
				host.Refill();
			});
			if (click.HasKey("counter"))
			{
				int times = click.HasKey("times") && click["times"].IsNumber ? Mathf.Max(1, Mathf.RoundToInt(click["times"].AsFloat)) : 1;
				WordsUi.Stepper(counted.transform, StudioText.Plural("piece.click.times", times), step =>
				{
					int to = Mathf.Max(1, times + step);
					host.Change(id, p => Inner(p, "click", "times", to == 1 ? null : new JSONNumber(to)), StudioText.Get("piece.said.click"));
					host.Refill();
				}).transform.parent.name = "Times";
				WordsUi.Note(card.transform, StudioText.Get("piece.click.then", ("times", times.ToString(CultureInfo.InvariantCulture))));
				JSONNode then = click.HasKey("then") && click["then"].IsObject ? click["then"] : new JSONObject();
				Action(card.transform, host, id, piece, "click/then", then);
			}
			HorizontalLayoutGroup tryRow = Ui.Row(card.transform, 8f, null, "Try a click row");
			tryRow.childAlignment = TextAnchor.MiddleLeft;
			UiAnchors.Register("map.try_click", WorkbenchUi.Small(tryRow.transform, StudioText.Get("piece.click.try"), () =>
			{
				TriedClick tried = host.TryClick(id);
				host.App?.LinkBar?.Say(StudioText.Sentence(TriedWords(tried)), tried.Refused != null);
				StudioEvents.Raise("map.click_tried", ("piece", id));
				host.Refill();
			}, ButtonKind.Go, 150f, 40f)).name = "Try a click";
		}

		/// <summary>What a click did in words: refused and why, or the clicks so far, the counter's count of its times, what then happened (an achievement, events) and the sounds.</summary>
		public static string TriedWords(TriedClick tried)
		{
			if (tried == null)
			{
				return StudioText.Get("piece.click.try_none");
			}
			if (tried.Refused != null)
			{
				return tried.Refused;
			}
			List<string> parts = new List<string> { StudioText.Plural("piece.click.tried", tried.Clicks) };
			if (tried.Counter != null)
			{
				parts.Add(StudioText.Get("piece.click.tried_count", ("counter", tried.Counter), ("count", tried.Count.ToString(CultureInfo.InvariantCulture)), ("times", tried.Times.ToString(CultureInfo.InvariantCulture))));
			}
			if (tried.Then)
			{
				parts.Add(StudioText.Get("piece.click.tried_then"));
			}
			if (!string.IsNullOrEmpty(tried.Achievement) && (tried.Then || tried.Counter == null))
			{
				parts.Add(StudioText.Get("piece.click.tried_achievement", ("achievement", tried.Achievement)));
			}
			if (tried.Events.Count > 0)
			{
				parts.Add(StudioText.Get("piece.click.tried_events", ("events", string.Join(", ", tried.Events))));
			}
			if (tried.Sounds.Count > 0)
			{
				parts.Add(StudioText.Get("piece.click.tried_sounds", ("sounds", string.Join(", ", tried.Sounds))));
			}
			return string.Join("; ", parts);
		}

		private static void Action(Transform parent, IPieceCardHost host, string id, JSONNode piece, string inner, JSONNode action)
		{
			bool then = inner != "click";
			string anchor = then ? "Then " : "Click ";
			bool punch = action.HasKey("punch") && action["punch"].IsBoolean && action["punch"].AsBool;
			FlowLayout chips = WordsUi.Chips(parent, anchor + "chips");
			WordsUi.Choice(chips.transform, StudioText.Get("piece.click.punch"), punch, () =>
			{
				host.Change(id, p => Inner(p, inner, "punch", punch ? null : new JSONBool(true)), StudioText.Get("piece.said.click"));
				host.Refill();
			}).name = anchor + "punch";
			string sound = action.HasKey("sound") && action["sound"].IsString ? action["sound"].Value : null;
			ThemedButton soundChip = WordsUi.Choice(chips.transform, sound == null ? StudioText.Get("piece.click.sound") : StudioText.Get("piece.click.sound_named", ("sound", sound)), sound != null, null);
			soundChip.name = anchor + "sound";
			soundChip.onClick.AddListener(() => LookPicker.Sounds(host.PopLayer, (RectTransform)soundChip.transform, sound, host.Content, picked =>
			{
				host.Change(id, p => Inner(p, inner, "sound", string.IsNullOrEmpty(picked) ? null : new JSONString(picked)), StudioText.Get("piece.said.click"));
				host.Refill();
			}));
			List<string> states = piece.HasKey("states") && piece["states"].IsObject ? piece["states"].Linq.Select(s => s.Key).ToList() : new List<string>();
			string play = action.HasKey("play") && action["play"].IsString ? action["play"].Value : null;
			string state = action.HasKey("state") && action["state"].IsString ? action["state"].Value : null;
			WordsUi.Note(parent, then ? StudioText.Get("piece.click.then_looks") : StudioText.Get("piece.click.looks"));
			FlowLayout looks = WordsUi.Chips(parent, anchor + "looks");
			WordsUi.Choice(looks.transform, StudioText.Get("piece.click.look_none"), play == null && state == null, () =>
			{
				host.Change(id, p => Inner(p, inner, "play", null, new[] { "state" }), StudioText.Get("piece.said.click"));
				host.Refill();
			}).name = anchor + "no look";
			WordsUi.Choice(looks.transform, play != null ? StudioText.Get("piece.click.plays_named", ("picture", play)) : StudioText.Get("piece.click.plays"), play != null, () => host.PickPicture(id, id + (then ? "_then" : "_click"), (p, picture) => Inner(p, inner, "play", new JSONString(picture), new[] { "state" }))).name = anchor + "plays";
			foreach (string name in states)
			{
				string chosen = name;
				WordsUi.Choice(looks.transform, StudioText.Get("piece.click.switches", ("state", name)), state == name, () =>
				{
					host.Change(id, p => Inner(p, inner, "state", new JSONString(chosen), new[] { "play" }), StudioText.Get("piece.said.click"));
					host.Refill();
				}).name = anchor + "state " + name;
			}
			foreach ((string key, string words, string hint) in new[] { ("achievement", StudioText.Get("piece.click.achievement"), StudioText.Get("piece.click.achievement_hint")), ("event", StudioText.Get("piece.click.event"), StudioText.Get("piece.click.event_hint")) })
			{
				string setting = key;
				WordsUi.Note(parent, words);
				TMP_InputField field = Ui.TextField(parent, hint, action.HasKey(key) ? action[key].Value : "", null);
				field.name = anchor + key;
				field.onEndEdit.AddListener(text =>
				{
					string typed = (text ?? "").Trim();
					host.Change(id, p => Inner(p, inner, setting, typed.Length == 0 ? null : new JSONString(typed)), StudioText.Get("piece.said.click"));
					host.Refill();
				});
			}
		}

		private static void Checks(Transform parent, IPieceCardHost host, string id)
		{
			VerticalLayoutGroup card = WordsUi.Card(parent, "Piece checks");
			WordsUi.Heading(card.transform, StudioText.Get("piece.checks"));
			List<string> problems = host.Problems(id);
			if (problems.Count == 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("piece.checks.none")).name = "No piece problems";
				return;
			}
			foreach (string problem in problems)
			{
				HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Piece problem");
				row.childAlignment = TextAnchor.UpperLeft;
				Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf("error"));
				Ui.Size(mark, 18f, 18f);
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(problem), WordsUi.TextSize, false, "text");
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			}
		}

		private static void Seconds(Transform parent, Vector2 range, Func<Vector2, bool> set, IPieceCardHost host, string name)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, name);
			row.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField least = Ui.TextField(row.transform, StudioText.Get("piece.seconds_hint"), Number(range.x), null);
			least.name = name + " least";
			Ui.Size(least, 90f, 40f);
			Ui.Text(row.transform, StudioText.Get("piece.seconds_to"), WordsUi.TextSize, false, "text").name = "To";
			TMP_InputField most = Ui.TextField(row.transform, StudioText.Get("piece.seconds_hint"), Number(range.y), null);
			most.name = name + " most";
			Ui.Size(most, 90f, 40f);
			Ui.Text(row.transform, StudioText.Get("piece.seconds"), WordsUi.TextSize, false, "text").name = "Seconds";
			least.onEndEdit.AddListener(text =>
			{
				if (Parse(text, out float typed) && typed >= 0f)
				{
					set(new Vector2(typed, Mathf.Max(typed, range.y)));
				}
				host.Refill();
			});
			most.onEndEdit.AddListener(text =>
			{
				if (Parse(text, out float typed) && typed >= 0f)
				{
					set(new Vector2(Mathf.Min(range.x, typed), typed));
				}
				host.Refill();
			});
		}

		private static void Percent(Transform parent, float chance, Func<float, bool> set, IPieceCardHost host, string name)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 8f, null, name);
			row.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("piece.percent_hint"), Mathf.RoundToInt(chance * 100f).ToString(CultureInfo.InvariantCulture), null);
			field.name = name + " percent";
			Ui.Size(field, 90f, 40f);
			Ui.Text(row.transform, StudioText.Get("piece.percent"), WordsUi.TextSize, false, "text").name = "Percent";
			field.onEndEdit.AddListener(text =>
			{
				if (Parse(text, out float typed))
				{
					set(Mathf.Clamp01(typed / 100f));
				}
				host.Refill();
			});
		}

		/// <summary>Sets or takes off (null) a setting of a piece's inner object ("click" or "click/then"), made when missing; other keys taken off with it when given; the inner objects taken off when they end empty.</summary>
		public static bool Inner(JSONNode piece, string inner, string key, JSONNode value, IEnumerable<string> alsoRemove = null)
		{
			List<(JSONNode parent, string name)> chain = new List<(JSONNode, string)>();
			JSONNode at = piece;
			foreach (string step in inner.Split('/'))
			{
				if (!at.HasKey(step) || !at[step].IsObject)
				{
					if (value == null)
					{
						return false;
					}
					at[step] = new JSONObject();
				}
				chain.Add((at, step));
				at = at[step];
			}
			Set(at, key, value);
			foreach (string other in alsoRemove ?? Enumerable.Empty<string>())
			{
				at.Remove(other);
			}
			for (int i = chain.Count - 1; i >= 0; i--)
			{
				(JSONNode parent, string name) = chain[i];
				if (parent[name].Count == 0)
				{
					parent.Remove(name);
				}
			}
			return true;
		}

		/// <summary>Sets a setting, or takes it off (null); always true.</summary>
		public static bool Set(JSONNode node, string key, JSONNode value)
		{
			if (value == null)
			{
				node.Remove(key);
			}
			else
			{
				node[key] = value;
			}
			return true;
		}

		private static JSONNode Range(Vector2 range)
		{
			if (Mathf.Approximately(range.x, range.y))
			{
				return MapDraft.Value(range.x);
			}
			JSONArray made = new JSONArray();
			made.Add(MapDraft.Value(range.x));
			made.Add(MapDraft.Value(range.y));
			return made;
		}

		private static bool Parse(string text, out float value)
		{
			return float.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
		}

		private static string Number(float value)
		{
			return value.ToString("0.###", CultureInfo.InvariantCulture);
		}
	}
}
