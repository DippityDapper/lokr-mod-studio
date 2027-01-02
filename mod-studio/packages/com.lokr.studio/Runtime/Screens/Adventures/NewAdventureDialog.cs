using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.Model.Metagame.Adventures;
using Ironhide.Legends.Model.Metagame.Map;
using Lokr.Studio.Adventures;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>How a new adventure starts.</summary>
	public enum NewAdventureStart
	{
		/// <summary>Empty, on a map picked: its start and its boss.</summary>
		Empty,

		/// <summary>A copy of one of the game's adventures (its groups, nodes and settings), under an id of its own.</summary>
		FromGame,

		/// <summary>One of the game's adventures changed by the mod (saved as patches).</summary>
		ChangeGame,

		/// <summary>The Example adventure (ExampleAdventures.Adventure): on the mod's Example map, game quests, KrumThrone at the boss; saved at once.</summary>
		Example
	}

	/// <summary>A new adventure: what it starts from (Empty on a map picked, with its start and boss nodes picked from the map's nodes as the game builds it; a copy of a game adventure; a game adventure changed by patch; or the Example, ExampleAdventures', saved at once), its name in English and its id (made from the name until typed; what the game wouldn't take said under it, Make it greyed until nothing is); made, it opens on the adventure screen, not saved until Save (the Example saved).</summary>
	public sealed class NewAdventureDialog : StudioPage
	{
		/// <summary>The most height its body (what it starts from, its map or game adventure, its name and id) asks for (less when it holds less); the body scrolls, and the dialog gives height up from it to fit the window (DialogPlace), whatever maps the game and the mod have.</summary>
		public const float BodyHeight = 600f;

		private readonly StudioMod mod;

		private string name = "";

		private string id = "";

		private bool idTyped;

		private StudioApp app;

		private TMP_InputField idField;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		private MapGraph graph;

		private string graphOf;

		private Examples.ExampleMaking making;

		/// <summary>Whether a copy of a game adventure takes its place (under the game's own id).</summary>
		public bool Replaces { get; set; }

		private bool Replacing => Replaces && Start == NewAdventureStart.FromGame;

		/// <summary>The dialog for a mod, starting from one way.</summary>
		public NewAdventureDialog(StudioMod mod, NewAdventureStart start = NewAdventureStart.Empty)
		{
			this.mod = mod;
			Start = start;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("adventure.new.title");

		/// <summary>What the adventure starts from.</summary>
		public NewAdventureStart Start { get; set; }

		/// <summary>The map an empty adventure is on (the game's forest map until picked).</summary>
		public string Map { get; set; }

		/// <summary>The node an empty adventure's runs start on (null: the map's start, else its first node).</summary>
		public string StartNode { get; set; }

		/// <summary>The node of an empty adventure's boss (null: the map's boss, else its last node).</summary>
		public string BossNode { get; set; }

		/// <summary>The game's adventure copied or changed (the forest until picked).</summary>
		public string GameAdventure { get; set; } = "forest";

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>Lays out the heading, then in a body that scrolls the starting point and what it needs, the name and the id, then what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("adventure.new.text"), WordsUi.TextSize, false, "muted");
			RectTransform outer = panel;
			ScrollRect body = Ui.List(outer, out panel, 12f);
			body.name = "New adventure body";
			Ui.Size(body, height: BodyHeight, flexibleWidth: 1f);
			WordsUi.Heading(panel, StudioText.Get("adventure.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			UiAnchors.Register("adventure.new.empty", WordsUi.Choice(starts.transform, StudioText.Get("adventure.new.empty"), Start == NewAdventureStart.Empty, () => Pick(NewAdventureStart.Empty))).name = "Empty";
			UiAnchors.Register("adventure.new.from_game", WordsUi.Choice(starts.transform, StudioText.Get("adventure.new.from_game"), Start == NewAdventureStart.FromGame, () => Pick(NewAdventureStart.FromGame))).name = "From a game adventure";
			UiAnchors.Register("adventure.new.change_game", WordsUi.Choice(starts.transform, StudioText.Get("adventure.new.change_game"), Start == NewAdventureStart.ChangeGame, () => Pick(NewAdventureStart.ChangeGame))).name = "Change a game adventure";
			UiAnchors.Register("adventure.new.example", WordsUi.Choice(starts.transform, StudioText.Get("adventure.new.example"), Start == NewAdventureStart.Example, () => Pick(NewAdventureStart.Example))).name = "An Example";
			WordsUi.Note(panel, Start == NewAdventureStart.Empty ? StudioText.Get("adventure.new.empty_note") : Start == NewAdventureStart.FromGame ? StudioText.Get("adventure.new.from_game_note") : Start == NewAdventureStart.Example ? StudioText.Get("adventure.new.example_note") : StudioText.Get("adventure.new.change_game_note"));
			if (Start == NewAdventureStart.Empty)
			{
				EmptyChoices(panel);
			}
			else if (Start != NewAdventureStart.Example)
			{
				GameChoices(panel);
			}
			if (Start == NewAdventureStart.FromGame)
			{
				string game = AdventureScreen.GameName(mod.Root, GameAdventure);
				FlowLayout replacing = WordsUi.Chips(panel, "Replacing");
				UiAnchors.Register("adventure.new.replaces", WordsUi.Choice(replacing.transform, StudioText.Get("adventure.new.replaces", ("adventure", game)), Replaces, () =>
				{
					Replaces = !Replaces;
					ForgetFailed();
					app?.ShowDialog(this);
				})).name = "Replaces the game's adventure";
				WordsUi.Note(panel, Replaces ? StudioText.Get("adventure.new.replaces_on", ("adventure", game)) : StudioText.Get("adventure.new.replaces_off", ("adventure", game)));
			}
			idField = null;
			if (Start != NewAdventureStart.ChangeGame && !Replacing)
			{
				WordsUi.Heading(panel, StudioText.Get("adventure.new.name"));
				TMP_InputField nameField = UiAnchors.Register("adventure.new.name", Ui.TextField(panel, StudioText.Get("adventure.new.name_hint"), name, typed =>
				{
					name = typed ?? "";
					ForgetFailed();
					if (!idTyped && idField != null)
					{
						idField.SetTextWithoutNotify(AdventureFiles.IdFrom(name));
						id = idField.text;
					}
					Check();
				}));
				nameField.name = "Adventure name";
				WordsUi.Heading(panel, StudioText.Get("adventure.new.id"));
				idField = Ui.TextField(panel, StudioText.Get("adventure.new.id_hint"), id, typed =>
				{
					id = (typed ?? "").Trim();
					idTyped = id.Length > 0;
					ForgetFailed();
					Check();
				});
				idField.name = "Adventure id";
				WordsUi.Note(panel, StudioText.Get("adventure.new.id_note"));
				Ui.Focus(nameField);
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(outer);
			Ui.Size(body, height: Mathf.Min(BodyHeight, LayoutUtility.GetPreferredHeight(panel)), flexibleWidth: 1f);
			problem = Ui.Text(outer, "", WordsUi.TextSize, false, "error");
			problem.name = "Adventure problem";
			HorizontalLayoutGroup buttons = Ui.Row(outer, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			bool busy = making != null && !making.Done;
			make = UiAnchors.Register("adventure.new.make", Ui.Button(buttons.transform, busy ? StudioText.Get("examples.making") : StudioText.Get("adventure.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Check();
		}

		private void Pick(NewAdventureStart start)
		{
			Start = start;
			ForgetFailed();
			if (start == NewAdventureStart.Example && string.IsNullOrWhiteSpace(name))
			{
				Type(Examples.ExampleAdventures.FreeAdventure(mod.Root, StudioText.Get("examples.adventure.name")).name);
			}
			app?.ShowDialog(this);
		}

		private void ForgetFailed()
		{
			if (making != null && making.Done)
			{
				making = null;
			}
		}

		private void EmptyChoices(RectTransform panel)
		{
			string map = MapShown();
			WordsUi.Heading(panel, StudioText.Get("adventure.new.map"));
			FlowLayout maps = WordsUi.Chips(panel, "Maps");
			foreach (string choice in MapChoices())
			{
				string picked = choice;
				WordsUi.Choice(maps.transform, choice, choice == map, () =>
				{
					Map = picked;
					StartNode = null;
					BossNode = null;
					app?.ShowDialog(this);
				}).name = "Map " + choice;
			}
			MapGraph nodes = GraphOf(map);
			if (nodes == null)
			{
				WordsUi.Note(panel, StudioText.Get("adventure.new.map_unread", ("map", map)));
				return;
			}
			HorizontalLayoutGroup row = Ui.Row(panel, 10f, null, "Start and boss");
			row.childAlignment = TextAnchor.MiddleLeft;
			Ui.Text(row.transform, StudioText.Get("adventure.new.start_node", ("node", StartShown())), WordsUi.TextSize, false, "text").name = "Start node";
			WorkbenchUi.Small(row.transform, StudioText.Get("adventure.pick"), () => PickNode(true), ButtonKind.Plain, 90f, 40f).name = "Pick start";
			Ui.Text(row.transform, StudioText.Get("adventure.new.boss_node", ("node", BossShown())), WordsUi.TextSize, false, "text").name = "Boss node";
			WorkbenchUi.Small(row.transform, StudioText.Get("adventure.pick"), () => PickNode(false), ButtonKind.Plain, 90f, 40f).name = "Pick boss";
		}

		private void GameChoices(RectTransform panel)
		{
			WordsUi.Heading(panel, StudioText.Get("adventure.new.game_adventure"));
			FlowLayout adventures = WordsUi.Chips(panel, "Game adventures");
			foreach (string choice in GameAdventures.WithAssigners)
			{
				string picked = choice;
				WordsUi.Choice(adventures.transform, AdventureScreen.GameName(mod.Root, choice), choice == GameAdventure, () =>
				{
					GameAdventure = picked;
					app?.ShowDialog(this);
				}).name = "Game adventure " + choice;
			}
		}

		private void PickNode(bool start)
		{
			List<PickerItem> items = GameAdventures.NodesOf(GraphOf(MapShown()), true).Select(n => new PickerItem { Id = n, Name = n, Detail = "" }).ToList();
			CataloguePicker picker = new CataloguePicker(start ? StudioText.Get("adventure.new.pick_start") : StudioText.Get("adventure.new.pick_boss"), StudioText.Get("adventure.new.pick_node_text", ("map", MapShown())), items, picked =>
			{
				if (start)
				{
					StartNode = picked.Id;
				}
				else
				{
					BossNode = picked.Id;
				}
				app?.ShowDialog(this);
			});
			picker.Cancelled = () => app?.ShowDialog(this);
			app?.ShowDialog(picker);
		}

		/// <summary>The maps an empty adventure can be on: the game's (GameAdventures.Maps) and the mod's own.</summary>
		public List<string> MapChoices()
		{
			return GameAdventures.Maps().Concat(AtlasFiles.Maps(mod.Root).Select(m => m.Id)).Distinct().ToList();
		}

		/// <summary>The map an empty adventure is on: the one picked, else the map of the game's forest.</summary>
		public string MapShown()
		{
			return Map ?? GameAdventures.MapOf("forest") ?? MapChoices().FirstOrDefault();
		}

		/// <summary>The start node an empty adventure gets: the one picked, else the map's start, else its first node.</summary>
		public string StartShown()
		{
			List<string> nodes = GameAdventures.NodesOf(GraphOf(MapShown()), false);
			return StartNode ?? (nodes.Contains(AdventureDefinition.DefaultStartNode) ? AdventureDefinition.DefaultStartNode : nodes.FirstOrDefault());
		}

		/// <summary>The boss node an empty adventure gets: the one picked, else the map's boss, else its last node.</summary>
		public string BossShown()
		{
			List<string> nodes = GameAdventures.NodesOf(GraphOf(MapShown()), false);
			return BossNode ?? (nodes.Contains(AdventureDefinition.DefaultBossNode) ? AdventureDefinition.DefaultBossNode : nodes.LastOrDefault());
		}

		/// <summary>Sets the name (and the id made from it, unless one was typed), as typing does.</summary>
		public void Type(string typedName, string typedId = null)
		{
			name = typedName ?? "";
			id = typedId ?? AdventureFiles.IdFrom(name);
			idTyped = typedId != null;
			ForgetFailed();
			Check();
		}

		/// <summary>Makes the adventure (not saved yet; the Example made and saved, a frame at a time in Play) and opens it on the adventure screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem();
			if (why != null)
			{
				return why;
			}
			if (Start == NewAdventureStart.Example)
			{
				return MakeExample();
			}
			AdventureDraft draft;
			try
			{
				switch (Start)
				{
					case NewAdventureStart.FromGame:
						draft = Replacing ? AdventureDraft.Replacing(mod.Root, GameAdventure) : AdventureDraft.FromGame(mod.Root, id, GameAdventure, name);
						break;
					case NewAdventureStart.ChangeGame:
						draft = AdventureScreen.Kept(mod.Root, GameAdventure) ?? AdventureDraft.ChangeGame(mod.Root, GameAdventure);
						break;
					default:
						draft = AdventureDraft.Empty(mod.Root, id, MapShown(), StartShown(), BossShown(), null, name);
						break;
				}
			}
			catch (FormatException exception)
			{
				return exception.Message;
			}
			app?.CloseDialog();
			app?.Show(new AdventureScreen(draft));
			StudioEvents.Raise("adventure.made", ("adventure", draft.Id), ("from", Start == NewAdventureStart.FromGame ? "game" : Start == NewAdventureStart.ChangeGame ? "patch" : "empty"));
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
			making = Examples.ExampleAdventures.Adventure(root, made, name);
			app?.ShowDialog(this);
			Examples.ExampleAdventures.Run(app, making, done =>
			{
				if (done.Problem != null)
				{
					app?.ShowDialog(this);
					return;
				}
				app?.CloseDialog();
				AdventureScreen.Open(app, root, made);
				StudioEvents.Raise("adventure.made", ("adventure", made), ("from", "example"));
			});
			return making.Done ? making.Problem : null;
		}

		private MapGraph GraphOf(string map)
		{
			if (graphOf != map)
			{
				graph = map == null ? null : GameAdventures.Graph(WorkbenchSession.ContentOf(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(mod.Root).TrimEnd(System.IO.Path.DirectorySeparatorChar)), null), map, out string _);
				graphOf = map;
			}
			return graph;
		}

		private string Problem()
		{
			if (making != null && making.Done && making.Problem != null)
			{
				return making.Problem;
			}
			if (Start == NewAdventureStart.ChangeGame)
			{
				return GameAdventures.AssignerText(GameAdventure) == null ? StudioText.Get("adventure.new.no_assigner", ("adventure", GameAdventure)) : null;
			}
			if (Replacing)
			{
				if (GameAdventures.AssignerText(GameAdventure) == null)
				{
					return StudioText.Get("adventure.new.no_assigner", ("adventure", GameAdventure));
				}
				bool has = AdventureFiles.Of(mod.Root).Any(a => a.Id == GameAdventure) || AdventureScreen.Kept(mod.Root, GameAdventure) != null;
				return has ? StudioText.Get("adventure.new.replaces_taken") : null;
			}
			if (string.IsNullOrWhiteSpace(name))
			{
				return StudioText.Get("adventure.new.name_empty");
			}
			if (Start == NewAdventureStart.Empty && (StartShown() == null || BossShown() == null))
			{
				return StudioText.Get("adventure.new.no_nodes", ("map", MapShown() ?? ""));
			}
			string key = AdventureFiles.IdProblem(mod.Root, id);
			if (key == null)
			{
				return AdventureScreen.Kept(mod.Root, id) != null ? StudioText.Get("adventure.new.id_taken") : null;
			}
			switch (key)
			{
				case "adventure.new.id_empty": return StudioText.Get("adventure.new.id_empty");
				case "adventure.new.id_letters": return StudioText.Get("adventure.new.id_letters");
				case "adventure.new.id_game": return StudioText.Get("adventure.new.id_game");
				default: return StudioText.Get("adventure.new.id_taken");
			}
		}

		private void Check()
		{
			string why = Problem();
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
