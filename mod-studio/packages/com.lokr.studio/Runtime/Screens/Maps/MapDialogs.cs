using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A pick of one of the game's maps: the adventures' maps by their region, and every other shipped map once More of the game's maps is pressed (each map of the bundle is read to tell, so only when asked).</summary>
	public sealed class GameMapPickerDialog : StudioPage
	{
		private readonly string title;

		private readonly string text;

		private readonly Action<string> picked;

		private bool more;

		/// <summary>The pick with a heading and a line of text, calling picked with the map's name.</summary>
		public GameMapPickerDialog(string title, string text, Action<string> picked)
		{
			this.title = title;
			this.text = text;
			this.picked = picked;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => title;

		/// <summary>The maps listed now.</summary>
		public IReadOnlyList<string> Listed => more ? GameMaps.All : GameMaps.Adventures;

		/// <summary>Lays out the heading, the text, a row per map with Pick, More of the game's maps and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, title, 32f, true);
			Ui.Text(panel, text, WordsUi.TextSize, false, "muted");
			ScrollRect list = Ui.List(panel, out RectTransform column, 8f);
			list.name = "Game maps";
			LayoutElement room = Ui.Size(list, -1f, 520f, 1f);
			room.minHeight = 360f;
			bool anchored = false;
			foreach (string map in Listed)
			{
				string name = map;
				HorizontalLayoutGroup row = Ui.Row(column, 10f, null, "Map " + map);
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI words = Ui.Text(row.transform, MapScreen.MapName(map), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				ThemedButton pick = Ui.Button(row.transform, StudioText.Get("map.pick.pick"), () =>
				{
					app.CloseDialog();
					picked?.Invoke(name);
				}, ButtonKind.Plain, 120f);
				pick.name = "Pick " + map;
				if (!anchored && map == "MapContentZogMapWIP")
				{
					UiAnchors.Register("map.pick.forest", pick);
					anchored = true;
				}
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			if (!more)
			{
				Ui.Button(buttons.transform, StudioText.Get("map.pick.more"), () =>
				{
					more = true;
					app.ShowDialog(this);
				}, ButtonKind.Plain, 260f).name = "More of the game's maps";
			}
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f).name = "Cancel";
		}
	}

	/// <summary>Makes a new map of a mod's own: its name (its folder's, which adventures name it by), then a copy of one of the game's maps (its nodes and roads, on its look), an empty map (a start and a boss node on a plain surface of our own with plain roads: empty means empty), an empty map on a game map's art (the opt-in), or the Example (ExampleAdventures: parchment art of free drawings, a start, a camp and a boss, saved at once), opened on the map screen, not written until saved (the Example written).</summary>
	public sealed class NewMapDialog : StudioPage
	{
		/// <summary>What a map's name may be: a letter, then letters, digits, _ and -.</summary>
		public static readonly Regex NamePattern = new Regex("^[A-Za-z][A-Za-z0-9_-]*$");

		private readonly StudioMod mod;

		private string id = "";

		private bool fromGame = true;

		private bool example;

		private bool onArt;

		private Examples.ExampleMaking making;

		private bool replaces;

		private string gameMap = "MapContentZogMapWIP";

		private StudioApp app;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		/// <summary>The dialog for a mod.</summary>
		public NewMapDialog(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("map.new.title");

		/// <summary>Whether it starts as a copy of a game map (else empty: plain, or on a game map's art).</summary>
		public bool FromGame
		{
			get => fromGame;
			set
			{
				fromGame = value;
				example = example && !value;
				onArt = onArt && !value;
			}
		}

		/// <summary>Whether an empty map starts on a game map's art (else on a plain surface of our own).</summary>
		public bool OnGameArt
		{
			get => onArt;
			set
			{
				onArt = value;
				if (value)
				{
					fromGame = false;
					example = false;
				}
			}
		}

		/// <summary>Whether it is the Example map (ExampleAdventures.Map), its usual name typed when none was.</summary>
		public bool Example
		{
			get => example;
			set
			{
				example = value;
				fromGame = fromGame && !value;
				onArt = onArt && !value;
				if (value && id.Length == 0)
				{
					Type(Examples.ExampleAdventures.FreeMapName(mod.Root));
				}
			}
		}

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>Whether a copy of a game map takes its place (named as the game's).</summary>
		public bool Replaces
		{
			get => replaces;
			set => replaces = value;
		}

		private bool Replacing => replaces && fromGame && !example;

		private string Made => Replacing ? gameMap : id;

		/// <summary>A line said at the top of the dialog (why it opened), or null.</summary>
		public string Note { get; set; }

		/// <summary>The game map it starts from (a copy of it, or its look).</summary>
		public string GameMap
		{
			get => gameMap;
			set => gameMap = value;
		}

		/// <summary>Lays out the heading, the name, the start (a copy of a game map, or empty on its look) with the game map picked, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("map.new.text"), WordsUi.TextSize, false, "muted");
			if (!string.IsNullOrEmpty(Note))
			{
				Ui.Text(panel, Note, WordsUi.TextSize, true, "text").name = "Map note";
			}
			bool named = !Replacing;
			WordsUi.Heading(panel, StudioText.Get("map.new.name"));
			TMP_InputField nameField = UiAnchors.Register("map.new.name", Ui.TextField(panel, StudioText.Get("map.new.name_hint"), id, typed =>
			{
				id = (typed ?? "").Trim();
				ForgetFailed();
				Check();
			}));
			nameField.name = "Map name";
			WordsUi.Note(panel, named ? StudioText.Get("map.new.name_note") : StudioText.Get("map.new.replaces_name", ("map", gameMap)));
			nameField.interactable = named;
			WordsUi.Heading(panel, StudioText.Get("map.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			UiAnchors.Register("map.new.from_game", WordsUi.Choice(starts.transform, StudioText.Get("map.new.from_game"), fromGame, () =>
			{
				FromGame = true;
				app.ShowDialog(this);
			})).name = "A copy of a game map";
			UiAnchors.Register("map.new.empty", WordsUi.Choice(starts.transform, StudioText.Get("map.new.empty"), !fromGame && !example && !onArt, () =>
			{
				fromGame = false;
				example = false;
				onArt = false;
				app.ShowDialog(this);
			})).name = "Empty";
			UiAnchors.Register("map.new.on_art", WordsUi.Choice(starts.transform, StudioText.Get("map.new.on_art"), onArt, () =>
			{
				OnGameArt = true;
				app.ShowDialog(this);
			})).name = "On a game map's art";
			UiAnchors.Register("map.new.example", WordsUi.Choice(starts.transform, StudioText.Get("map.new.example"), example, () =>
			{
				Example = true;
				app.ShowDialog(this);
			})).name = "An Example";
			if (example)
			{
				WordsUi.Note(panel, StudioText.Get("map.new.example_note"));
			}
			else if (fromGame || onArt)
			{
				GameMapRow(panel);
				if (fromGame)
				{
					FlowLayout replacing = WordsUi.Chips(panel, "Replacing");
					UiAnchors.Register("map.new.replaces", WordsUi.Choice(replacing.transform, StudioText.Get("map.new.replaces", ("map", MapScreen.MapName(gameMap))), replaces, () =>
					{
						replaces = !replaces;
						ForgetFailed();
						app.ShowDialog(this);
					})).name = "Replaces the game's map";
					WordsUi.Note(panel, replaces ? StudioText.Get("map.new.replaces_on") : StudioText.Get("map.new.replaces_off"));
				}
			}
			else
			{
				WordsUi.Note(panel, StudioText.Get("map.new.plain_note"));
			}
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Map problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			bool busy = making != null && !making.Done;
			make = UiAnchors.Register("map.new.make", Ui.Button(buttons.transform, busy ? StudioText.Get("examples.making") : StudioText.Get("map.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(nameField);
			Check();
		}

		private void GameMapRow(RectTransform panel)
		{
			HorizontalLayoutGroup game = Ui.Row(panel, 10f, null, "Game map");
			game.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI gameName = Ui.Text(game.transform, MapScreen.MapName(gameMap), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			gameName.name = "Game map name";
			Ui.Size(gameName, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("map.new.pick", Ui.Button(game.transform, StudioText.Get("map.new.pick"), () => app.ShowDialog(new GameMapPickerDialog(StudioText.Get("map.new.pick_title"), StudioText.Get("map.new.pick_text"), chosen =>
			{
				gameMap = chosen;
				app.ShowDialog(this);
			})), ButtonKind.Plain, 150f)).name = "Pick the game map";
			WordsUi.Note(panel, fromGame ? StudioText.Get("map.new.from_game_note") : StudioText.Get("map.new.empty_note"));
		}

		/// <summary>Sets the name, as typing does.</summary>
		public void Type(string typed)
		{
			id = (typed ?? "").Trim();
			ForgetFailed();
			Check();
		}

		private void ForgetFailed()
		{
			if (making != null && making.Done)
			{
				making = null;
			}
		}

		/// <summary>Makes the map (not saved yet; the Example made and saved, a frame at a time in Play) and opens it on the map screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Replacing ? Taken(mod.Root, gameMap) : Problem(mod.Root, id);
			if (why != null)
			{
				return why;
			}
			if (example)
			{
				return MakeExample();
			}
			MapDraft draft = MapDraft.New(mod.Root, Made, fromGame ? gameMap : null, gameMap, onArt);
			app?.CloseDialog();
			app?.Show(new MapScreen(draft));
			StudioEvents.Raise("map.made", ("map", draft.Id), ("from", fromGame ? "game" : onArt ? "game_art" : "empty"));
			return null;
		}

		private string MakeExample()
		{
			if (making != null && !making.Done)
			{
				return StudioText.Get("examples.making");
			}
			string root = mod.Root;
			string made = id;
			making = Examples.ExampleAdventures.Map(root, made);
			app?.ShowDialog(this);
			Examples.ExampleAdventures.Run(app, making, done =>
			{
				if (done.Problem != null)
				{
					app?.ShowDialog(this);
					return;
				}
				app?.CloseDialog();
				MapScreen.Open(app, root, made);
				StudioEvents.Raise("map.made", ("map", made), ("from", "example"));
			});
			return making.Done ? making.Problem : null;
		}

		/// <summary>Why a name can't be a new map's in a mod, in words, or null: none typed, not a letter then letters, digits, _ and -, one of the game's own (a mod's map of that name would take its place for every adventure on it), or a map the mod has.</summary>
		public static string Problem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return StudioText.Get("map.new.name_empty");
			}
			if (!NamePattern.IsMatch(typed))
			{
				return StudioText.Get("map.new.name_letters");
			}
			if (GameMaps.InBundle(typed))
			{
				return StudioText.Get("map.new.name_game");
			}
			return Taken(modRoot, typed);
		}

		/// <summary>Why a mod can't make a map of this name because it has one (saved or open), in words, or null.</summary>
		public static string Taken(string modRoot, string id)
		{
			bool taken = Adventures.AtlasFiles.Maps(modRoot).Any(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase)) || MapScreen.KeptOf(modRoot).Any(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));
			return taken ? StudioText.Get("map.new.name_taken") : null;
		}

		private void Check()
		{
			string why = making != null && making.Done && making.Problem != null ? making.Problem : Replacing ? Taken(mod.Root, gameMap) : Problem(mod.Root, id);
			if (problem != null)
			{
				problem.text = why == null ? "" : StudioText.Sentence(why);
			}
			if (make != null)
			{
				make.interactable = why == null && (making == null || making.Done);
			}
		}
	}
}
