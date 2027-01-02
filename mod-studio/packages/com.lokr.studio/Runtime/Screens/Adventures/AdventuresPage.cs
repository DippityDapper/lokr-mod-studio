using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Adventures;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A mod's adventures (the page from its mod page, beside Abilities, Effects, Languages and Sounds): its atlases (each a card with its name, polaroids and file, Open on the atlas screen; one with changes not saved says so), New atlas… (empty, a copy of the game's atlas, or the Example atlas with its adventures and map) and Change the game's atlas (the game's main atlas changed by patch, as the game's heroes are); then its adventures (AdventureCards: each opened on the adventure screen, New adventure… and Change a game adventure…), its maps (each opened on the map screen, New map… making one), its quests (Quests: each opened on the quest screen, New quest… and Change a game quest…), its fights (Fights: its places to fight, each opened on the battlefield screen, and New place…; then its fights themselves, EncounterCards: each opened on the encounter screen, New fight… and Change a game fight…), its markers and comics (MarkerCards, ComicCards), its items, loot tables and stores, and achievements (ItemCards, LootCards, AchievementCards), and its map buffs (MapBuffs: each opened on the map buff screen, New map buff… and Change a game buff…).</summary>
	public sealed partial class AdventuresPage : StudioPage, IModPage
	{
		private readonly StudioMod mod;

		private StudioApp app;

		/// <summary>The page of a mod's adventures.</summary>
		public AdventuresPage(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("adventures.title", ("mod", mod.Name));

		/// <summary>Its lines keep a width they read well at in a large window.</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => mod.Root;

		/// <summary>Lays out the heading with Back, the atlases with New atlas… and Change the game's atlas, the adventures, the maps, the quests and the map buffs.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			ScrollRect scroll = Ui.List(page, out RectTransform column, 16f);
			scroll.name = "Adventures page";
			Ui.Stretch((RectTransform)scroll.transform);
			HorizontalLayoutGroup head = Ui.Row(column, 14f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			VerticalLayoutGroup words = Ui.Column(head.transform, 4f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			Ui.Text(words.transform, StudioText.Get("adventures.heading", ("mod", mod.Name)), 36f, true, "onBackground");
			Ui.Text(words.transform, StudioText.Get("adventures.text"), Ui.BodySize, false, "onBackgroundMuted");
			UiAnchors.Register("page.back", Ui.Button(head.transform, StudioText.Get("adventures.back"), () => app.Show(new ModPage(StudioMods.Read(mod.Root) ?? mod)), ButtonKind.Plain)).name = "Back to the mod";
			Atlases(column);
			AdventureCards(column);
			Maps(column);
			Quests(column);
			Fights(column);
			MarkerCards(column);
			ComicCards(column);
			ItemCards(column);
			LootCards(column);
			AchievementCards(column);
			MapBuffs(column);
		}

		private void Maps(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f);
			card.name = "Maps";
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, "Maps heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("adventures.maps"), 26f, true);
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("adventures.new_map", Ui.Button(top.transform, StudioText.Get("adventures.new_map"), () => app.ShowDialog(new NewMapDialog(mod)), ButtonKind.Primary)).name = "New map";
			Ui.Text(card.transform, StudioText.Get("adventures.maps_text"), WordsUi.TextSize, false, "muted");
			List<ModContentFile> files = AtlasFiles.Maps(mod.Root);
			List<Lokr.Studio.Maps.MapDraft> unsavedNew = MapScreen.KeptOf(mod.Root).Where(d => d.IsNew && !files.Any(f => f.Id == d.Id)).ToList();
			if (files.Count == 0 && unsavedNew.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No maps";
			}
			bool anchored = false;
			foreach (string id in unsavedNew.Select(d => d.Id).Concat(files.Select(f => f.Id)))
			{
				string path = files.FirstOrDefault(f => f.Id == id)?.Path;
				Lokr.Studio.Maps.MapDraft keptDraft = MapScreen.Kept(mod.Root, id);
				VerticalLayoutGroup box = WordsUi.Card(card.transform, "Maps " + id);
				HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Row");
				row.childAlignment = TextAnchor.MiddleLeft;
				VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				Ui.Text(words.transform, id, WordsUi.TextSize + 2f, true, "text").richText = false;
				string line = path == null ? StudioText.Get("adventures.map_new") : Relative(path);
				bool unsaved = keptDraft != null && keptDraft.Unsaved;
				TextMeshProUGUI said = Ui.Text(words.transform, unsaved ? StudioText.Get("adventures.unsaved", ("line", line)) : line, WordsUi.NoteSize, false, unsaved ? "error" : "muted");
				said.richText = false;
				said.name = "Map line";
				ThemedButton open = Ui.Button(row.transform, StudioText.Get("common.open"), () =>
				{
					if (keptDraft != null)
					{
						app.Show(new MapScreen(keptDraft));
					}
					else
					{
						MapScreen.Open(app, mod.Root, id);
					}
				}, ButtonKind.Primary, 150f);
				open.name = "Open " + id;
				if (!anchored)
				{
					UiAnchors.Register("adventures.open_map", open);
					anchored = true;
				}
			}
			Pieces(column);
		}

		private void Atlases(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f);
			card.name = "Atlases";
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, "Atlases heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("adventures.atlases"), 26f, true);
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("adventures.change_game", Ui.Button(top.transform, StudioText.Get("adventures.change_game"), () => AtlasScreen.Open(app, mod.Root, AtlasConfig.MainId), ButtonKind.Plain)).name = "Change the game's atlas";
			UiAnchors.Register("adventures.new_atlas", Ui.Button(top.transform, StudioText.Get("adventures.new_atlas"), () => app.ShowDialog(new NewAtlasDialog(mod)), ButtonKind.Primary)).name = "New atlas";
			Ui.Text(card.transform, StudioText.Get("adventures.atlases_text"), WordsUi.TextSize, false, "muted");
			List<ModAtlasFile> files = AtlasFiles.Of(mod.Root);
			List<AtlasDraft> unsavedNew = AtlasScreen.KeptOf(mod.Root).Where(d => (d.IsNew || d.ChangesGame && d.Unsaved) && !files.Any(f => f.Id == d.Id && f.ChangesGame == d.ChangesGame)).ToList();
			if (files.Count == 0 && unsavedNew.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.no_atlases"), WordsUi.TextSize, false, "text").name = "No atlases";
			}
			bool anchored = false;
			foreach (AtlasDraft fresh in unsavedNew)
			{
				AtlasCard(card.transform, fresh.Id, fresh.ChangesGame, null, ref anchored);
			}
			foreach (ModAtlasFile file in files)
			{
				AtlasCard(card.transform, file.Id, file.ChangesGame, file.Path, ref anchored);
			}
		}

		private void AtlasCard(Transform parent, string id, bool changesGame, string path, ref bool anchored)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "Atlas " + id + (changesGame ? " (game's)" : ""));
			HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Row");
			row.childAlignment = TextAnchor.MiddleLeft;
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			AtlasDraft keptDraft = AtlasScreen.Kept(mod.Root, id);
			AtlasConfig.Atlas atlas = keptDraft?.Atlas ?? Read(path, id);
			ModTexts texts = ModTexts.Read(mod.Root);
			string name = keptDraft?.Text(AtlasConfig.NameKeyOf(id), TextLanguages.English) ?? texts.Get(AtlasConfig.NameKeyOf(id), TextLanguages.English) ?? (changesGame ? StudioText.Get("adventures.game_atlas") : id);
			TextMeshProUGUI title = Ui.Text(words.transform, name, WordsUi.TextSize + 4f, true, "text");
			title.name = "Atlas name";
			TextLines.Cap(title, 2);
			string file = path == null ? Relative(changesGame ? AtlasFiles.PatchPath(mod.Root) : AtlasFiles.PathOf(mod.Root, id)) : Relative(path);
			string line = atlas == null ? StudioText.Get("adventures.atlas_unread", ("file", file)) : changesGame ? StudioText.Plural("adventures.game_line", atlas.polaroids.Count, ("file", file)) : StudioText.Plural("adventures.atlas_line", atlas.polaroids.Count, ("file", file));
			bool unsaved = keptDraft != null && keptDraft.Unsaved;
			TextMeshProUGUI said = Ui.Text(words.transform, unsaved ? StudioText.Get("adventures.unsaved", ("line", line)) : line, WordsUi.NoteSize, false, unsaved ? "error" : "muted");
			said.name = "Atlas line";
			TextLines.Cap(said, 2);
			ThemedButton open = Ui.Button(row.transform, StudioText.Get("common.open"), () => AtlasScreen.Open(app, mod.Root, id), ButtonKind.Primary, 150f);
			open.name = "Open " + id;
			if (!anchored)
			{
				UiAnchors.Register("adventures.open_atlas", open);
				anchored = true;
			}
		}

		private AtlasConfig.Atlas Read(string path, string id)
		{
			try
			{
				if (id == AtlasConfig.MainId && path != null && path.EndsWith(AtlasDraft.PatchFile, StringComparison.OrdinalIgnoreCase))
				{
					string game = AtlasDraft.GameAtlasText();
					return game == null ? null : AtlasDraft.Read(id, GamePatch.Apply(game, File.ReadAllText(path)), out List<string> _);
				}
				return path == null ? null : AtlasDraft.Read(id, File.ReadAllText(path), out List<string> _);
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				Debug.LogWarning("STUDIO_ATLAS " + path + " couldn't be read for its card: " + exception.Message);
				return null;
			}
		}

		private string Relative(string path)
		{
			string root = Path.GetFullPath(mod.Root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}
	}

	/// <summary>A new atlas of the mod's own: its name (in English), its id (made from the name until typed; what the game wouldn't take said under it, Make it greyed until nothing is), and what it starts from (empty, on the game's table, a copy of the game's atlas, its polaroids and camera's box, or the Example: ExampleAdventures' isles with two adventures of its own, saved at once); made, it opens on the atlas screen, not saved until Save (the Example saved).</summary>
	public sealed class NewAtlasDialog : StudioPage
	{
		private readonly StudioMod mod;

		private string name = "";

		private string id = "";

		private bool idTyped;

		private bool fromGame;

		private bool example;

		private bool replaces;

		private Examples.ExampleMaking making;

		private StudioApp app;

		private TMP_InputField idField;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		/// <summary>The dialog for a mod.</summary>
		public NewAtlasDialog(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("atlas.new.title");

		/// <summary>Whether it starts as a copy of the game's atlas.</summary>
		public bool FromGame
		{
			get => fromGame;
			set
			{
				fromGame = value;
				example = example && !value;
			}
		}

		/// <summary>Whether the new atlas takes the game's atlas's place.</summary>
		public bool Replaces
		{
			get => replaces;
			set => replaces = value;
		}

		/// <summary>Whether it is the Example atlas (ExampleAdventures.Atlas), its usual name typed when none was.</summary>
		public bool Example
		{
			get => example;
			set
			{
				example = value;
				fromGame = fromGame && !value;
				if (value && string.IsNullOrWhiteSpace(name))
				{
					(string freeId, string freeName) = Examples.ExampleAdventures.FreeAtlas(mod.Root, StudioText.Get("examples.atlas.name"));
					Type(freeName, freeId);
					idTyped = false;
				}
			}
		}

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>Lays out the heading, the name, the id, the starting point, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("atlas.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("atlas.new.name"));
			TMP_InputField nameField = UiAnchors.Register("atlas.new.name", Ui.TextField(panel, StudioText.Get("atlas.new.name_hint"), name, typed =>
			{
				name = typed ?? "";
				ForgetFailed();
				if (!idTyped && idField != null)
				{
					idField.SetTextWithoutNotify(AtlasFiles.IdFrom(name));
					id = idField.text;
				}
				Check();
			}));
			nameField.name = "Atlas name";
			WordsUi.Heading(panel, StudioText.Get("atlas.new.id"));
			idField = Ui.TextField(panel, StudioText.Get("atlas.new.id_hint"), id, typed =>
			{
				id = (typed ?? "").Trim();
				idTyped = id.Length > 0;
				ForgetFailed();
				Check();
			});
			idField.name = "Atlas id";
			WordsUi.Note(panel, StudioText.Get("atlas.new.id_note"));
			WordsUi.Heading(panel, StudioText.Get("atlas.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			UiAnchors.Register("atlas.new.empty", WordsUi.Choice(starts.transform, StudioText.Get("atlas.new.empty"), !fromGame && !example, () =>
			{
				fromGame = false;
				example = false;
				app.ShowDialog(this);
			})).name = "Empty";
			UiAnchors.Register("atlas.new.from_game", WordsUi.Choice(starts.transform, StudioText.Get("atlas.new.from_game"), fromGame, () =>
			{
				FromGame = true;
				app.ShowDialog(this);
			})).name = "From the game's";
			UiAnchors.Register("atlas.new.example", WordsUi.Choice(starts.transform, StudioText.Get("atlas.new.example"), example, () =>
			{
				Example = true;
				app.ShowDialog(this);
			})).name = "An Example";
			WordsUi.Note(panel, example ? StudioText.Get("atlas.new.example_note") : fromGame ? StudioText.Get("atlas.new.from_game_note") : StudioText.Get("atlas.new.empty_note"));
			if (!example)
			{
				FlowLayout replacing = WordsUi.Chips(panel, "Replacing");
				UiAnchors.Register("atlas.new.replaces", WordsUi.Choice(replacing.transform, StudioText.Get("atlas.replaces"), replaces, () =>
				{
					replaces = !replaces;
					app.ShowDialog(this);
				})).name = "Replaces the game's atlas";
				WordsUi.Note(panel, replaces ? StudioText.Get("atlas.replaces_on") : StudioText.Get("atlas.replaces_off"));
			}
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Atlas problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			bool busy = making != null && !making.Done;
			make = UiAnchors.Register("atlas.new.make", Ui.Button(buttons.transform, busy ? StudioText.Get("examples.making") : StudioText.Get("atlas.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(nameField);
			Check();
		}

		/// <summary>Sets the name (and the id made from it, unless one was typed), as typing does.</summary>
		public void Type(string typedName, string typedId = null)
		{
			name = typedName ?? "";
			id = typedId ?? AtlasFiles.IdFrom(name);
			idTyped = typedId != null;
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

		/// <summary>Makes the atlas (not saved yet; the Example made and saved, a frame at a time in Play) and opens it on the atlas screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem();
			if (why != null)
			{
				return why;
			}
			if (example)
			{
				return MakeExample();
			}
			AtlasDraft draft = AtlasDraft.New(mod.Root, id, fromGame, name);
			draft.SetReplaces(replaces);
			app?.CloseDialog();
			AtlasScreen screen = new AtlasScreen(draft);
			app?.Show(screen);
			StudioEvents.Raise("atlas.made", ("atlas", id), ("from", fromGame ? "game" : "empty"));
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
			making = Examples.ExampleAdventures.Atlas(root, made, name);
			if (app != null)
			{
				app.ShowDialog(this);
			}
			Examples.ExampleAdventures.Run(app, making, done =>
			{
				if (done.Problem != null)
				{
					if (app != null)
					{
						app.ShowDialog(this);
					}
					return;
				}
				app?.CloseDialog();
				AtlasScreen.Open(app, root, made);
				StudioEvents.Raise("atlas.made", ("atlas", made), ("from", "example"));
			});
			return making.Done ? making.Problem : null;
		}

		private string Problem()
		{
			if (making != null && making.Done && making.Problem != null)
			{
				return making.Problem;
			}
			if (string.IsNullOrWhiteSpace(name))
			{
				return StudioText.Get("atlas.new.name_empty");
			}
			string key = AtlasFiles.IdProblem(mod.Root, id);
			if (key == null)
			{
				return AtlasScreen.Kept(mod.Root, id) != null && AtlasScreen.Kept(mod.Root, id).IsNew ? StudioText.Get("atlas.new.id_taken") : null;
			}
			switch (key)
			{
				case "atlas.new.id_empty": return StudioText.Get("atlas.new.id_empty");
				case "atlas.new.id_letters": return StudioText.Get("atlas.new.id_letters");
				case "atlas.new.id_main": return StudioText.Get("atlas.new.id_main");
				default: return StudioText.Get("atlas.new.id_taken");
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

	/// <summary>A note that a screen is still to come (an adventure's or a map's, until they are made): what it will do, and Close.</summary>
	public sealed class ComingSoonDialog : StudioPage
	{
		private readonly string text;

		/// <summary>The note saying a text.</summary>
		public ComingSoonDialog(string text)
		{
			this.text = text;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("adventures.soon_title");

		/// <summary>The note's text.</summary>
		public string Text => text;

		/// <summary>Lays out the heading, the text and Close.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, text, Ui.BodySize, false, "text");
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Primary, 170f).name = "Close";
		}
	}
}
