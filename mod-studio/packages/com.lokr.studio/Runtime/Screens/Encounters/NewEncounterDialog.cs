using System;
using System.Linq;
using Lokr.Studio.Encounters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A new fight of the mod's: its name (the id is made from it until typed; what the game wouldn't take said under it, Make it greyed until nothing is) and what it starts from: empty (its own empty place, no units, no music until one is picked), a copy of one of the game's fights (everything it has, on the game's battlefield), or a change to one of the game's (saved as only what differs: no id of its own); made, it opens on the encounter screen, not saved until Save. Given done, it hands the fight made back instead of opening it (the quest screen's + New fight…).</summary>
	public sealed class NewEncounterDialog : StudioPage
	{
		private readonly StudioMod mod;

		private readonly Action<EncounterDraft> done;

		private string name = "";

		private string id = "";

		private bool idTyped;

		private string copyOf;

		private bool changeGame;

		private StudioApp app;

		private TMP_InputField idField;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		/// <summary>The dialog for a mod (changeGame: starting as a change to one of the game's fights; done: what is done with the fight made instead of opening it).</summary>
		public NewEncounterDialog(StudioMod mod, bool changeGame = false, Action<EncounterDraft> done = null)
		{
			this.mod = mod;
			this.changeGame = changeGame;
			this.done = done;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("encounters.new.title");

		/// <summary>The game's fight it copies or changes, or null.</summary>
		public string CopyOf
		{
			get => copyOf;
			set => copyOf = value != null && EncounterFiles.Game.ContainsKey(value) ? value : null;
		}

		/// <summary>Whether it is a change to one of the game's fights (saved as a patch).</summary>
		public bool ChangeGame
		{
			get => changeGame;
			set => changeGame = value;
		}

		/// <summary>The id it makes.</summary>
		public string Id => id;

		private string exampleKey;

		private Examples.ExampleMaking making;

		/// <summary>The fight Example it is (ExampleFights: WavesKey, CampKey, ParleyKey, RoomsKey), or null; its usual name typed when none was, or when the one typed was another Example's.</summary>
		public string ExampleKey
		{
			get => exampleKey;
			set
			{
				string before = exampleKey;
				exampleKey = Examples.ExampleFights.Fights.Any(f => f.Key == value) ? value : null;
				if (exampleKey != null)
				{
					copyOf = null;
					changeGame = false;
					if (string.IsNullOrWhiteSpace(name) || before != null && !idTyped)
					{
						(string usual, string _) = Examples.ExampleFights.FreeFight(mod.Root, Examples.ExampleFights.UsualName(exampleKey));
						Type(usual);
					}
				}
			}
		}

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>Lays out the heading, what it starts from, the name and the id (not for a change to the game's), what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("encounters.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("encounters.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			UiAnchors.Register("encounter.new.empty", WordsUi.Choice(starts.transform, StudioText.Get("encounters.new.empty"), copyOf == null && !changeGame && exampleKey == null, () =>
			{
				copyOf = null;
				changeGame = false;
				exampleKey = null;
				app.ShowDialog(this);
			})).name = "Empty";
			UiAnchors.Register("encounter.new.copy", WordsUi.Choice(starts.transform, StudioText.Get("encounters.new.copy"), copyOf != null && !changeGame, () => PickGame(false))).name = "A copy of a game fight";
			UiAnchors.Register("encounter.new.change", WordsUi.Choice(starts.transform, StudioText.Get("encounters.new.change"), changeGame, () => PickGame(true))).name = "A change to a game fight";
			if (done == null)
			{
				UiAnchors.Register("encounter.new.example", WordsUi.Choice(starts.transform, StudioText.Get("examples.new.example"), exampleKey != null, () =>
				{
					ExampleKey = exampleKey ?? Examples.ExampleFights.WavesKey;
					app.ShowDialog(this);
				})).name = "An Example";
			}
			if (exampleKey != null)
			{
				FlowLayout examples = WordsUi.Chips(panel, "Examples");
				foreach (Examples.StudioExample fight in Examples.ExampleFights.Fights)
				{
					string key = fight.Key;
					WordsUi.Choice(examples.transform, fight.Title, exampleKey == key, () =>
					{
						ExampleKey = key;
						app.ShowDialog(this);
					}).name = "Example " + key;
				}
			}
			WordsUi.Note(panel, exampleKey != null ? ExampleNote(exampleKey) : changeGame ? StudioText.Get("encounters.new.change_note", ("fight", copyOf == null ? "…" : GameNames.Encounter(copyOf))) : copyOf != null ? StudioText.Get("encounters.new.copy_note", ("fight", GameNames.Encounter(copyOf))) : StudioText.Get("encounters.new.empty_note"));
			TMP_InputField nameField = null;
			if (!changeGame)
			{
				WordsUi.Heading(panel, StudioText.Get("encounters.new.name"));
				nameField = UiAnchors.Register("encounter.new.name", Ui.TextField(panel, StudioText.Get("encounters.new.name_hint"), name, typed =>
				{
					name = typed ?? "";
					if (!idTyped && idField != null)
					{
						idField.SetTextWithoutNotify(EncounterFiles.IdFrom(name));
						id = idField.text;
					}
					Check();
				}));
				nameField.name = "Fight name";
				WordsUi.Heading(panel, StudioText.Get("encounters.new.id"));
				idField = Ui.TextField(panel, StudioText.Get("encounters.new.id_hint"), id, typed =>
				{
					id = (typed ?? "").Trim();
					idTyped = id.Length > 0;
					Check();
				});
				idField.name = "Fight id";
				WordsUi.Note(panel, StudioText.Get("encounters.new.id_note"));
			}
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Fight problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("encounter.new.make", Ui.Button(buttons.transform, making != null && !making.Done ? StudioText.Get("examples.making") : StudioText.Get("encounters.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			if (nameField != null)
			{
				Ui.Focus(nameField);
			}
			Check();
		}

		/// <summary>Opens the game's fights to pick the one it copies or changes; picked, the dialog shows again with it.</summary>
		public void PickGameFight()
		{
			PickGame(changeGame);
		}

		private static string ExampleNote(string key)
		{
			switch (key)
			{
				case Examples.ExampleFights.CampKey: return StudioText.Get("encounters.new.example_camp");
				case Examples.ExampleFights.ParleyKey: return StudioText.Get("encounters.new.example_parley");
				case Examples.ExampleFights.RoomsKey: return StudioText.Get("encounters.new.example_rooms");
				default: return StudioText.Get("encounters.new.example_waves");
			}
		}

		private void PickGame(bool change)
		{
			exampleKey = null;
			EncounterPickers.GameFight(app, change ? StudioText.Get("encounters.new.change_pick") : StudioText.Get("encounters.new.copy_pick"), StudioText.Get("encounters.new.pick_text"), picked =>
			{
				CopyOf = picked;
				changeGame = change && copyOf != null;
				app?.ShowDialog(this);
			});
		}

		/// <summary>Sets the name (and the id made from it, unless one was typed), as typing does.</summary>
		public void Type(string typedName, string typedId = null)
		{
			name = typedName ?? "";
			id = typedId ?? EncounterFiles.IdFrom(name);
			idTyped = typedId != null;
			if (making != null && making.Done)
			{
				making = null;
			}
			Check();
		}

		/// <summary>Makes the fight (not saved yet) and opens it on the encounter screen (or hands it to done); why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem();
			if (why != null)
			{
				return why;
			}
			if (exampleKey != null)
			{
				string made = id, key = exampleKey;
				string root = mod.Root;
				return Examples.ExampleDialogs.Make(app, this, ref making, () => Examples.ExampleFights.Fight(root, key, made), () => EncounterScreen.Open(app, root, made, false), "encounter.made", ("encounter", made));
			}
			EncounterDraft draft;
			try
			{
				draft = changeGame ? EncounterScreen.Kept(mod.Root, copyOf, true) ?? EncounterDraft.ChangeGame(mod.Root, copyOf) : copyOf != null ? EncounterDraft.Copy(mod.Root, id, copyOf) : EncounterDraft.Empty(mod.Root, id);
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				return StudioText.Get("encounters.open_failed", ("fight", copyOf ?? id), ("why", exception.Message));
			}
			app?.CloseDialog();
			EncounterScreen screen = new EncounterScreen(draft);
			if (done != null)
			{
				done(draft);
			}
			else
			{
				app?.Show(screen);
			}
			StudioEvents.Raise("encounter.made", ("encounter", draft.Id), ("from", changeGame ? "change" : copyOf != null ? "copy" : "empty"));
			return null;
		}

		private string Problem()
		{
			if (changeGame)
			{
				return copyOf == null ? StudioText.Get("encounters.new.pick_first") : null;
			}
			string key = EncounterFiles.IdProblem(mod.Root, id);
			if (key == null)
			{
				EncounterDraft kept = EncounterScreen.Kept(mod.Root, id, false);
				return kept != null && kept.IsNew ? StudioText.Get("encounters.new.id_taken") : null;
			}
			switch (key)
			{
				case "encounters.new.id_empty": return StudioText.Get("encounters.new.id_empty");
				case "encounters.new.id_letters": return StudioText.Get("encounters.new.id_letters");
				case "encounters.new.id_game": return StudioText.Get("encounters.new.id_game");
				default: return StudioText.Get("encounters.new.id_taken");
			}
		}

		private void Check()
		{
			string why = making != null && making.Done && making.Problem != null ? making.Problem : Problem();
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
