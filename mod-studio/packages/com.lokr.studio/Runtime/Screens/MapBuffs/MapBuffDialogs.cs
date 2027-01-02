using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.MapBuffs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A new map buff of the mod's own: its name (in English), its id (made from the name until typed; what the game wouldn't take said under it, Make it greyed until nothing is), and what it starts from (empty, or a copy of one of the game's buffs: its category, level, icon and events); made, it opens on the map buff screen, not saved until Save.</summary>
	public sealed class NewMapBuffDialog : StudioPage
	{
		private readonly StudioMod mod;

		private string name = "";

		private string id = "";

		private bool idTyped;

		private string copyOf;

		private StudioApp app;

		private TMP_InputField idField;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		/// <summary>The dialog for a mod.</summary>
		public NewMapBuffDialog(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("mapbuff.new.title");

		/// <summary>The game's buff it starts as a copy of, or null for an empty one.</summary>
		public string CopyOf
		{
			get => copyOf;
			set => copyOf = MapBuffFiles.GameBuff(value) != null ? value : null;
		}

		/// <summary>Lays out the heading, the name, the id, the starting point, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("mapbuff.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("mapbuff.new.name"));
			TMP_InputField nameField = UiAnchors.Register("mapbuff.new.name", Ui.TextField(panel, StudioText.Get("mapbuff.new.name_hint"), name, typed =>
			{
				name = typed ?? "";
				if (!idTyped && idField != null)
				{
					idField.SetTextWithoutNotify(MapBuffFiles.IdFrom(name));
					id = idField.text;
				}
				Check();
			}));
			nameField.name = "Buff name";
			WordsUi.Heading(panel, StudioText.Get("mapbuff.new.id"));
			idField = Ui.TextField(panel, StudioText.Get("mapbuff.new.id_hint"), id, typed =>
			{
				id = (typed ?? "").Trim();
				idTyped = id.Length > 0;
				Check();
			});
			idField.name = "Buff id";
			WordsUi.Note(panel, StudioText.Get("mapbuff.new.id_note"));
			WordsUi.Heading(panel, StudioText.Get("mapbuff.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			UiAnchors.Register("mapbuff.new.empty", WordsUi.Choice(starts.transform, StudioText.Get("mapbuff.new.empty"), copyOf == null, () =>
			{
				copyOf = null;
				app.ShowDialog(this);
			})).name = "Empty";
			foreach (GameMapBuff buff in MapBuffFiles.Game)
			{
				string chosen = buff.Id;
				string words = MapBuffIcons.GameText(mod.Root, new Ironhide.Legends.Model.Metagame.Heroes.MapHeroModifierDefinition { id = buff.Id }.Name) ?? buff.Id;
				WordsUi.Choice(starts.transform, StudioText.Get("mapbuff.new.copy_of", ("buff", words)), copyOf == chosen, () =>
				{
					copyOf = chosen;
					app.ShowDialog(this);
				}).name = "Copy of " + chosen;
			}
			WordsUi.Note(panel, copyOf == null ? StudioText.Get("mapbuff.new.empty_note", ("category", MapBuffScreen.CategoryName(MapBuffChecks.Categories.FirstOrDefault()))) : StudioText.Get("mapbuff.new.copy_note"));
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Buff problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("mapbuff.new.make", Ui.Button(buttons.transform, StudioText.Get("mapbuff.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(nameField);
			Check();
		}

		/// <summary>Sets the name (and the id made from it, unless one was typed), as typing does.</summary>
		public void Type(string typedName, string typedId = null)
		{
			name = typedName ?? "";
			id = typedId ?? MapBuffFiles.IdFrom(name);
			idTyped = typedId != null;
			Check();
		}

		/// <summary>Makes the buff (not saved yet) and opens it on the map buff screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem();
			if (why != null)
			{
				return why;
			}
			MapBuffDraft draft = MapBuffDraft.New(mod.Root, id, copyOf, name);
			app?.CloseDialog();
			app?.Show(new MapBuffScreen(draft));
			StudioEvents.Raise("mapbuff.made", ("buff", id), ("from", copyOf ?? "empty"));
			return null;
		}

		private string Problem()
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return StudioText.Get("mapbuff.new.name_empty");
			}
			string key = MapBuffFiles.IdProblem(mod.Root, id);
			if (key == null)
			{
				MapBuffDraft kept = MapBuffScreen.Kept(mod.Root, id, false);
				return kept != null && kept.IsNew ? StudioText.Get("mapbuff.new.id_taken") : null;
			}
			switch (key)
			{
				case "mapbuff.new.id_empty": return StudioText.Get("mapbuff.new.id_empty");
				case "mapbuff.new.id_letters": return StudioText.Get("mapbuff.new.id_letters");
				case "mapbuff.new.id_game": return StudioText.Get("mapbuff.new.id_game");
				case "mapbuff.new.id_game_file": return StudioText.Get("mapbuff.new.id_game_file");
				default: return StudioText.Get("mapbuff.new.id_taken");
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
				make.interactable = why == null;
			}
		}
	}

	/// <summary>One of the game's map buffs to change (each with its icon, its name and what it changes), opened on the map buff screen as the mod changes it (saved as a patch of the game's file, only what differs).</summary>
	public sealed class GameMapBuffDialog : StudioPage
	{
		private readonly StudioMod mod;

		/// <summary>The dialog for a mod.</summary>
		public GameMapBuffDialog(StudioMod mod)
		{
			this.mod = mod;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("mapbuff.game.title");

		/// <summary>Lays out the heading, a row for each of the game's buffs with Change it, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("mapbuff.game.text"), WordsUi.TextSize, false, "muted");
			string mods = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(mod.Root).TrimEnd(System.IO.Path.DirectorySeparatorChar));
			StudioContent content = WorkbenchSession.ContentOf(mods, null);
			bool anchored = false;
			foreach (GameMapBuff buff in MapBuffFiles.Game)
			{
				string id = buff.Id;
				MapBuffDraft shown;
				try
				{
					shown = MapBuffScreen.Kept(mod.Root, id, true) ?? MapBuffDraft.Open(mod.Root, id, true);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					Debug.LogWarning("STUDIO_MAPBUFF the game's " + id + " couldn't be read as the mod changes it: " + exception.Message);
					continue;
				}
				HorizontalLayoutGroup row = Ui.Row(panel, 12f, null, "Game buff " + id);
				row.childAlignment = TextAnchor.MiddleLeft;
				RectTransform holder = Ui.Node("Icon", row.transform);
				Ui.Size(holder, 48f, 48f).minWidth = 48f;
				Image picture = holder.gameObject.AddComponent<Image>();
				picture.sprite = MapBuffIcons.Of(content, shown);
				picture.enabled = picture.sprite != null;
				picture.preserveAspect = true;
				VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				Ui.Text(words.transform, MapBuffIcons.GameText(mod.Root, shown.NameKey) ?? id, WordsUi.TextSize + 2f, true, "text").richText = false;
				Ui.Text(words.transform, StudioText.Get("mapbuff.game.line", ("id", id), ("category", MapBuffScreen.CategoryName(shown.Category)), ("level", shown.Level)), WordsUi.NoteSize, false, "muted").richText = false;
				ThemedButton change = Ui.Button(row.transform, StudioText.Get("mapbuff.game.change"), () =>
				{
					app.CloseDialog();
					MapBuffScreen.Open(app, mod.Root, id, true);
				}, ButtonKind.Primary, 150f);
				change.name = "Change " + id;
				if (!anchored)
				{
					UiAnchors.Register("mapbuff.game.change", change);
					anchored = true;
				}
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}
	}

	/// <summary>One of the game's map buff icons (its list the hero bar draws from) or its plain icon, each drawn as the game draws it, the one in use marked; picking one gives it to the buff.</summary>
	public sealed class MapBuffIconDialog : StudioPage
	{
		/// <summary>The size an icon is shown at, in canvas units.</summary>
		public const float IconSize = 72f;

		private readonly StudioContent content;

		private readonly string current;

		private readonly Action<string> picked;

		/// <summary>The dialog offering the game's icons (current marked), calling picked with the one chosen (null: the plain icon).</summary>
		public MapBuffIconDialog(StudioContent content, string current, Action<string> picked)
		{
			this.content = content;
			this.current = current;
			this.picked = picked;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("mapbuff.icons.title");

		/// <summary>The icons offered: the game's buff icons in its list's order.</summary>
		public List<string> Icons => MapBuffIcons.Game();

		/// <summary>Lays out the title, the icons in a grid with their names, the plain icon and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("mapbuff.icons.text"), WordsUi.TextSize, false, "muted");
			GridLayoutGroup grid = Ui.Node("Icons", panel).gameObject.AddComponent<GridLayoutGroup>();
			grid.cellSize = new Vector2(IconSize + 50f, IconSize + 40f);
			grid.spacing = new Vector2(10f, 10f);
			grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			grid.constraintCount = 5;
			List<string> icons = Icons;
			foreach (string icon in icons.Concat(new string[] { null }))
			{
				string chosen = icon;
				Sprite sprite = MapBuffIcons.Named(content, icon);
				Image face = Ui.Image(grid.transform, icon == current ? "input_focused" : "card", null, "Icon " + (icon ?? "plain"));
				ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
				button.targetGraphic = face;
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				Image picture = Ui.Node("Picture", face.transform).gameObject.AddComponent<Image>();
				picture.sprite = sprite;
				picture.enabled = sprite != null;
				picture.preserveAspect = true;
				picture.raycastTarget = false;
				Ui.Stretch(picture.rectTransform, 20f, 6f, 20f, 34f);
				TextMeshProUGUI label = Ui.Text(face.transform, icon ?? StudioText.Get("mapbuff.icons.plain"), WordsUi.NoteSize, false, "text", TextAlignmentOptions.Bottom);
				label.richText = false;
				label.raycastTarget = false;
				Ui.Stretch(label.rectTransform, 4f, 4f, 4f, 4f);
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					app.CloseDialog();
					picked?.Invoke(chosen);
				});
				if (icon == icons.FirstOrDefault())
				{
					UiAnchors.Register("mapbuff.icons.first", button);
				}
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}
	}
}
