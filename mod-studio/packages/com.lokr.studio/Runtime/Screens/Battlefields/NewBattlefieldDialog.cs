using System;
using System.Linq;
using System.Text.RegularExpressions;
using Lokr.Studio.Battlefields;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Makes a new battlefield of a mod's own (a place to fight): its name (its folder's, which encounters and quests name it by), then Empty (plain ground of its own, 12 by 8 hexes, every hex walkable, the party's four places and nothing else: empty means empty), a copy of a game battlefield (the game's export of it, its art read from the player's copy of the game) or on a game battlefield's art (its look kept, its board copied to paint on, the fight yours), opened on the battlefield screen, not written until saved.</summary>
	public sealed class NewBattlefieldDialog : StudioPage
	{
		/// <summary>What a battlefield's name may be: a letter, then letters, digits, _ and -.</summary>
		public static readonly Regex NamePattern = new Regex("^[A-Za-z][A-Za-z0-9_-]*$");

		private readonly StudioMod mod;

		private string id = "";

		private NewBattlefield start = NewBattlefield.Empty;

		private string game = "combat_swampInvaders";

		private StudioApp app;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		private bool replaces;

		/// <summary>The dialog for a mod.</summary>
		public NewBattlefieldDialog(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("battlefield.new.title");

		/// <summary>How the battlefield starts.</summary>
		public NewBattlefield Start
		{
			get => start;
			set => start = value;
		}

		private bool example;

		private Examples.ExampleMaking making;

		/// <summary>Whether it is the Example place (ExampleFights.Place: Stone Hollow, drawn for Mod Studio), its usual name typed when none was.</summary>
		public bool Example
		{
			get => example;
			set
			{
				example = value;
				if (value && id.Length == 0)
				{
					Type(Examples.ExampleFights.FreePlace(mod.Root, StudioText.Get("examples.place.name")));
				}
			}
		}

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>The game battlefield it starts from (a copy of it, or its art).</summary>
		public string GameBattlefield
		{
			get => game;
			set => game = value;
		}

		/// <summary>Whether a battlefield made from a game one takes its place (named as the game's).</summary>
		public bool Replaces
		{
			get => replaces;
			set => replaces = value;
		}

		private bool Replacing => replaces && start != NewBattlefield.Empty && !example;

		private string Made => Replacing ? game : id;

		/// <summary>Lays out the heading, the name, the start (Empty, a copy of a game battlefield, or on its art) with the game battlefield picked, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("battlefield.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("battlefield.new.name"));
			TMP_InputField nameField = UiAnchors.Register("battlefield.new.name", Ui.TextField(panel, StudioText.Get("battlefield.new.name_hint"), id, typed =>
			{
				id = (typed ?? "").Trim();
				Check();
			}));
			nameField.name = "Battlefield name";
			WordsUi.Note(panel, Replacing ? StudioText.Get("battlefield.new.replaces_name", ("place", game)) : StudioText.Get("battlefield.new.name_note"));
			nameField.interactable = !Replacing;
			WordsUi.Heading(panel, StudioText.Get("battlefield.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			UiAnchors.Register("battlefield.new.empty", WordsUi.Choice(starts.transform, StudioText.Get("battlefield.new.empty"), start == NewBattlefield.Empty && !example, () => Choose(NewBattlefield.Empty))).name = "Empty";
			UiAnchors.Register("battlefield.new.copy", WordsUi.Choice(starts.transform, StudioText.Get("battlefield.new.copy"), start == NewBattlefield.Copy && !example, () => Choose(NewBattlefield.Copy))).name = "A copy of a game battlefield";
			UiAnchors.Register("battlefield.new.on_art", WordsUi.Choice(starts.transform, StudioText.Get("battlefield.new.on_art"), start == NewBattlefield.OnGameArt && !example, () => Choose(NewBattlefield.OnGameArt))).name = "On a game battlefield's art";
			UiAnchors.Register("battlefield.new.example", WordsUi.Choice(starts.transform, StudioText.Get("examples.new.example"), example, () =>
			{
				Example = true;
				app.ShowDialog(this);
			})).name = "An Example";
			if (example)
			{
				WordsUi.Note(panel, StudioText.Get("battlefield.new.example_note"));
			}
			else if (start == NewBattlefield.Empty)
			{
				WordsUi.Note(panel, StudioText.Get("battlefield.new.empty_note"));
			}
			else
			{
				HorizontalLayoutGroup row = Ui.Row(panel, 10f, null, "Game battlefield");
				row.childAlignment = TextAnchor.MiddleLeft;
				TextMeshProUGUI gameName = Ui.Text(row.transform, game, WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
				gameName.name = "Game battlefield name";
				gameName.richText = false;
				Ui.Size(gameName, flexibleWidth: 1f).minWidth = 0f;
				UiAnchors.Register("battlefield.new.pick", Ui.Button(row.transform, StudioText.Get("battlefield.new.pick"), () => GameBattlefieldPicker.Show(app, StudioText.Get("battlefield.pick_game.title"), StudioText.Get("battlefield.pick_game.text"), chosen =>
				{
					game = chosen;
					app.ShowDialog(this);
				}), ButtonKind.Plain, 150f)).name = "Pick the game battlefield";
				WordsUi.Note(panel, start == NewBattlefield.Copy ? StudioText.Get("battlefield.new.copy_note") : StudioText.Get("battlefield.new.on_art_note"));
				FlowLayout replacing = WordsUi.Chips(panel, "Replacing");
				UiAnchors.Register("battlefield.new.replaces", WordsUi.Choice(replacing.transform, StudioText.Get("battlefield.new.replaces", ("place", game)), replaces, () =>
				{
					replaces = !replaces;
					app.ShowDialog(this);
				})).name = "Replaces the game's battlefield";
				WordsUi.Note(panel, replaces ? StudioText.Get("battlefield.new.replaces_on") : StudioText.Get("battlefield.new.replaces_off"));
			}
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Battlefield problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("battlefield.new.make", Ui.Button(buttons.transform, making != null && !making.Done ? StudioText.Get("examples.making") : StudioText.Get("battlefield.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(nameField);
			Check();
		}

		private void Choose(NewBattlefield how)
		{
			start = how;
			example = false;
			app?.ShowDialog(this);
		}

		/// <summary>Sets the name, as typing does.</summary>
		public void Type(string typed)
		{
			id = (typed ?? "").Trim();
			if (making != null && making.Done)
			{
				making = null;
			}
			Check();
		}

		/// <summary>Makes the battlefield (not saved yet) and opens it on the battlefield screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Replacing ? Taken(mod.Root, game) : Problem(mod.Root, id);
			if (why != null)
			{
				return why;
			}
			if (example)
			{
				string made = id;
				string root = mod.Root;
				return Examples.ExampleDialogs.Make(app, this, ref making, () => Examples.ExampleFights.Place(root, made), () => BattlefieldScreen.Open(app, root, made), "battlefield.made", ("battlefield", made));
			}
			BattlefieldDraft draft;
			try
			{
				draft = BattlefieldDraft.New(mod.Root, Made, start, game);
			}
			catch (ArgumentException exception)
			{
				if (problem != null)
				{
					problem.text = StudioText.Sentence(exception.Message);
				}
				return exception.Message;
			}
			app?.CloseDialog();
			app?.Show(new BattlefieldScreen(draft));
			StudioEvents.Raise("battlefield.made", ("battlefield", draft.Id), ("from", start == NewBattlefield.Empty ? "empty" : start == NewBattlefield.Copy ? "game" : "game_art"));
			return null;
		}

		/// <summary>Why a name can't be a new battlefield's in a mod, in words, or null: none typed, not a letter then letters, digits, _ and -, one of the game's own (a mod's battlefield of that name would take its place for every fight on it), or one the mod has (a folder of its templates of that name).</summary>
		public static string Problem(string modRoot, string id)
		{
			string typed = (id ?? "").Trim();
			if (typed.Length == 0)
			{
				return StudioText.Get("battlefield.new.name_empty");
			}
			if (!NamePattern.IsMatch(typed))
			{
				return StudioText.Get("battlefield.new.name_letters");
			}
			if (StageBattlefield.GameBattlefields().Any(n => string.Equals(n, typed, StringComparison.OrdinalIgnoreCase)))
			{
				return StudioText.Get("battlefield.new.name_game");
			}
			return Taken(modRoot, typed);
		}

		/// <summary>Why a mod can't make a battlefield of this name because it has one (saved or open), in words, or null.</summary>
		public static string Taken(string modRoot, string id)
		{
			bool taken = BattlefieldFiles.Taken(modRoot, id) || BattlefieldScreen.KeptOf(modRoot).Any(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));
			return taken ? StudioText.Get("battlefield.new.name_taken") : null;
		}

		private void Check()
		{
			string why = making != null && making.Done && making.Problem != null ? making.Problem : Replacing ? Taken(mod.Root, game) : Problem(mod.Root, id);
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
