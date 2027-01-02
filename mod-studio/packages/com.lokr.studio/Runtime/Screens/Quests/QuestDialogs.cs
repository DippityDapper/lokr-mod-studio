using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A new quest of the mod's: its name (the id is made from it until typed; what the game wouldn't take said under it, Make it greyed until nothing is) and what it starts from: empty (no marker, no fight, an onReach with no steps), a copy of one of the game's quests (picked from the quest catalogue), or a change to one of the game's (saved as only what differs: no id of its own); made, it opens on the quest screen, not saved until Save.</summary>
	public sealed class NewQuestDialog : StudioPage
	{
		private readonly StudioMod mod;

		private string name = "";

		private string id = "";

		private bool idTyped;

		private string copyOf;

		private bool changeGame;

		private StudioApp app;

		private TMP_InputField idField;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		/// <summary>The dialog for a mod (changeGame: starting as a change to one of the game's quests).</summary>
		public NewQuestDialog(StudioMod mod, bool changeGame = false)
		{
			this.mod = mod;
			this.changeGame = changeGame;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("quest.new.title");

		/// <summary>The game's quest it starts as a copy of, or changes (ChangeGame), or null.</summary>
		public string CopyOf
		{
			get => copyOf;
			set => copyOf = QuestFiles.GameQuestOf(value) != null ? value : null;
		}

		/// <summary>Whether it is a change to one of the game's quests (saved as a patch) rather than a quest of the mod's own.</summary>
		public bool ChangeGame
		{
			get => changeGame;
			set => changeGame = value;
		}

		private bool example;

		private Examples.ExampleMaking making;

		/// <summary>Whether it is the Example quest (ExampleQuests.Quest: a dialog, rewards, map steps and a store, at the mod's Example adventure's camp), its usual name typed when none was.</summary>
		public bool Example
		{
			get => example;
			set
			{
				example = value;
				if (value)
				{
					copyOf = null;
					changeGame = false;
					if (string.IsNullOrWhiteSpace(name))
					{
						(string usual, string _) = Examples.ExampleQuests.FreeQuest(mod.Root, StudioText.Get("examples.quest.name"));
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
			Ui.Text(panel, StudioText.Get("quest.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("quest.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			UiAnchors.Register("quest.new.empty", WordsUi.Choice(starts.transform, StudioText.Get("quest.new.empty"), copyOf == null && !changeGame && !example, () =>
			{
				copyOf = null;
				changeGame = false;
				example = false;
				app.ShowDialog(this);
			})).name = "Empty";
			UiAnchors.Register("quest.new.copy", WordsUi.Choice(starts.transform, StudioText.Get("quest.new.copy"), copyOf != null && !changeGame, () => PickGame(false))).name = "A copy of a game quest";
			UiAnchors.Register("quest.new.change", WordsUi.Choice(starts.transform, StudioText.Get("quest.new.change"), changeGame, () => PickGame(true))).name = "A change to a game quest";
			UiAnchors.Register("quest.new.example", WordsUi.Choice(starts.transform, StudioText.Get("examples.new.example"), example, () =>
			{
				Example = true;
				app.ShowDialog(this);
			})).name = "An Example";
			WordsUi.Note(panel, example ? StudioText.Get("quest.new.example_note") : changeGame ? StudioText.Get("quest.new.change_note", ("quest", copyOf ?? "…")) : copyOf != null ? StudioText.Get("quest.new.copy_note", ("quest", copyOf)) : StudioText.Get("quest.new.empty_note"));
			TMP_InputField nameField = null;
			if (!changeGame)
			{
				WordsUi.Heading(panel, StudioText.Get("quest.new.name"));
				nameField = UiAnchors.Register("quest.new.name", Ui.TextField(panel, StudioText.Get("quest.new.name_hint"), name, typed =>
				{
					name = typed ?? "";
					if (!idTyped && idField != null)
					{
						idField.SetTextWithoutNotify(QuestFiles.IdFrom(name));
						id = idField.text;
					}
					Check();
				}));
				nameField.name = "Quest name";
				WordsUi.Heading(panel, StudioText.Get("quest.new.id"));
				idField = Ui.TextField(panel, StudioText.Get("quest.new.id_hint"), id, typed =>
				{
					id = (typed ?? "").Trim();
					idTyped = id.Length > 0;
					Check();
				});
				idField.name = "Quest id";
				WordsUi.Note(panel, StudioText.Get("quest.new.id_note"));
			}
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Quest problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("quest.new.make", Ui.Button(buttons.transform, making != null && !making.Done ? StudioText.Get("examples.making") : StudioText.Get("quest.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			if (nameField != null)
			{
				Ui.Focus(nameField);
			}
			Check();
		}

		/// <summary>Opens the quest catalogue to pick the game's quest it changes (ChangeGame) or copies; picked, the dialog shows again with it.</summary>
		public void PickGameQuest()
		{
			PickGame(changeGame);
		}

		private void PickGame(bool change)
		{
			example = false;
			StudioContent content = WorkbenchSession.ContentOf(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(mod.Root).TrimEnd(System.IO.Path.DirectorySeparatorChar)), null);
			app?.ShowDialog(new QuestCatalogueDialog(content?.Catalogue, change ? StudioText.Get("quest.new.change_pick") : StudioText.Get("quest.new.copy_pick"), StudioText.Get("quest.new.pick_text"), null, picked =>
			{
				CopyOf = picked;
				changeGame = change && copyOf != null;
				app?.ShowDialog(this);
			}, false));
		}

		/// <summary>Sets the name (and the id made from it, unless one was typed), as typing does.</summary>
		public void Type(string typedName, string typedId = null)
		{
			name = typedName ?? "";
			id = typedId ?? QuestFiles.IdFrom(name);
			idTyped = typedId != null;
			if (making != null && making.Done)
			{
				making = null;
			}
			Check();
		}

		/// <summary>Makes the quest (not saved yet) and opens it on the quest screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem();
			if (why != null)
			{
				return why;
			}
			if (example)
			{
				string made = id, typed = name;
				string root = mod.Root;
				return Examples.ExampleDialogs.Make(app, this, ref making, () => Examples.ExampleQuests.Quest(root, typed, made), () => OpenExample(root, made), "quest.made", ("quest", made));
			}
			QuestDraft draft;
			try
			{
				draft = changeGame ? QuestScreen.Kept(mod.Root, copyOf, true) ?? QuestDraft.ChangeGame(mod.Root, copyOf) : QuestDraft.New(mod.Root, id, copyOf);
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				return StudioText.Get("quest.open_failed", ("quest", copyOf ?? id), ("why", exception.Message));
			}
			app?.CloseDialog();
			app?.Show(new QuestScreen(draft));
			StudioEvents.Raise("quest.made", ("quest", draft.Id), ("from", changeGame ? "change" : copyOf != null ? "copy" : "empty"));
			return null;
		}

		private void OpenExample(string root, string made)
		{
			QuestScreen opened = QuestScreen.Open(null, root, made, false);
			if (opened != null)
			{
				opened.Adventure = making?.Adventure;
				app?.Show(opened);
			}
		}

		private string Problem()
		{
			if (changeGame)
			{
				return copyOf == null ? StudioText.Get("quest.new.pick_first") : null;
			}
			string key = QuestFiles.IdProblem(mod.Root, id);
			if (key == null)
			{
				QuestDraft kept = QuestScreen.Kept(mod.Root, id, false);
				return kept != null && kept.IsNew ? StudioText.Get("quest.new.id_taken") : null;
			}
			switch (key)
			{
				case "quest.new.id_empty": return StudioText.Get("quest.new.id_empty");
				case "quest.new.id_letters": return StudioText.Get("quest.new.id_letters");
				case "quest.new.id_game": return StudioText.Get("quest.new.id_game");
				case "quest.new.id_game_file": return StudioText.Get("quest.new.id_game_file");
				default: return StudioText.Get("quest.new.id_taken");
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

	/// <summary>A list to pick one of the game's things from by name (its markers, its quests' line pictures), each with its picture where it has one, searched by words of its name; Use picks it and closes.</summary>
	public sealed class QuestPickDialog : StudioPage
	{
		/// <summary>The most the list shows at once (type to narrow).</summary>
		public const int MostShown = 40;

		private readonly string heading;

		private readonly string text;

		private readonly List<string> names;

		private readonly Func<string, (Texture texture, Rect part)> picture;

		private readonly Action<string> picked;

		private RectTransform rows;

		private StudioApp app;

		/// <summary>The dialog: its heading, what it is for, the names to pick from, each one's picture, and what is done with the one picked.</summary>
		public QuestPickDialog(string heading, string text, List<string> names, Func<string, (Texture texture, Rect part)> picture, Action<string> picked)
		{
			this.heading = heading;
			this.text = text;
			this.names = names ?? new List<string>();
			this.picture = picture;
			this.picked = picked;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => heading;

		/// <summary>The words searched for.</summary>
		public string Search { get; private set; } = "";

		/// <summary>The names it shows now.</summary>
		public List<string> Shown => names.Where(n => (Search ?? "").Split(' ').Where(w => w.Length > 0).All(w => n.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)).Take(MostShown).ToList();

		/// <summary>Lays out the heading, the search box, the list and Close.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, heading, 32f, true);
			Ui.Text(panel, text, WordsUi.TextSize, false, "muted");
			TMP_InputField field = Ui.TextField(panel, StudioText.Get("quest.pick.search_hint"), Search, typed =>
			{
				Search = typed ?? "";
				Fill();
			});
			field.name = "Search";
			ScrollRect list = Ui.List(panel, out RectTransform column, 8f);
			Ui.Size(list, -1f, 420f, flexibleWidth: 1f);
			rows = column;
			Fill();
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 170f).name = "Close";
			Ui.Focus(field);
		}

		/// <summary>Picks a name and closes.</summary>
		public void Use(string name)
		{
			app?.CloseDialog();
			picked?.Invoke(name);
		}

		private void Fill()
		{
			if (rows == null)
			{
				return;
			}
			for (int i = rows.childCount - 1; i >= 0; i--)
			{
				GameObject child = rows.GetChild(i).gameObject;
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
			foreach (string name in Shown)
			{
				string use = name;
				HorizontalLayoutGroup row = Ui.Row(rows, 12f, null, "Pick " + name);
				row.childAlignment = TextAnchor.MiddleLeft;
				QuestScreen.Preview(row.transform, picture == null ? (null, new Rect(0f, 0f, 1f, 1f)) : picture(name), "Picture", 56f);
				TextMeshProUGUI words = Ui.Text(row.transform, name, WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				Ui.Button(row.transform, StudioText.Get("common.use"), () => Use(use), ButtonKind.Primary, 120f).name = "Use " + name;
			}
		}
	}
}
