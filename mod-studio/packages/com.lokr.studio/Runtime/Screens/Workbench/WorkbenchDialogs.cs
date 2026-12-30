using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;
using Lokr.Studio.Art.Repaint;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Making a new character in a mod: its name and whether it is a hero or an enemy (all the rest starts like a game unit's and is changed on the workbench); Make opens it on the workbench, not saved yet.</summary>
	public sealed class NewCharacterDialog : StudioPage
	{
		private readonly StudioMod mod;

		private string name;

		private CharacterKind kind = CharacterKind.Hero;

		/// <summary>The dialog for a new character in a mod, its name field filled with name.</summary>
		public NewCharacterDialog(StudioMod mod, string name = "")
		{
			this.mod = mod;
			this.name = name ?? "";
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("workbench.new.title");

		/// <summary>Lays out the name field, Hero and Enemy, what it starts as, and Cancel and Make (saying on hover, while greyed, that it needs a name).</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("workbench.new.title"), 36f, true);
			StartFromPage.Offer(panel, app, mod);
			Ui.Text(panel, StudioText.Get("workbench.new.name"), 22f, true, "text");
			TMP_InputField field = UiAnchors.Register("new_character.name", Ui.TextField(panel, StudioText.Get("workbench.new.name_hint"), name, text => name = text));
			Ui.Text(panel, StudioText.Get("workbench.new.kind"), 22f, true, "text");
			HorizontalLayoutGroup kinds = UiAnchors.Register("new_character.kind", Ui.Row(panel, 10f));
			ThemedButton hero = null;
			ThemedButton enemy = null;
			TextMeshProUGUI starts = null;
			hero = Ui.Button(kinds.transform, CharacterWords.Kind(CharacterKind.Hero), () => Pick(CharacterKind.Hero), ButtonKind.Primary);
			enemy = Ui.Button(kinds.transform, CharacterWords.Kind(CharacterKind.Enemy), () => Pick(CharacterKind.Enemy), ButtonKind.Plain);
			Ui.Space(kinds.transform);
			starts = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			ThemedButton make = UiAnchors.Register("new_character.make", Ui.Button(buttons.transform, StudioText.Get("workbench.new.make"), () => Make(app), ButtonKind.Primary, 200f));
			field.onValueChanged.AddListener(text => make.interactable = text.Trim().Length > 0);
			make.interactable = name.Trim().Length > 0;
			Ui.WhyDisabled(make, () => StudioText.Get("workbench.new.why.no_name"));
			Pick(kind);
			if (Application.isPlaying)
			{
				field.ActivateInputField();
			}
			void Pick(CharacterKind picked)
			{
				kind = picked;
				WorkbenchPage.Face(hero, kind == CharacterKind.Hero ? ButtonKind.Primary : ButtonKind.Plain);
				WorkbenchPage.Face(enemy, kind == CharacterKind.Enemy ? ButtonKind.Primary : ButtonKind.Plain);
				starts.text = kind == CharacterKind.Hero ? StudioText.Get("workbench.new.starts_hero") : StudioText.Get("workbench.new.starts_enemy");
			}
		}

		/// <summary>Makes the character (not saved yet) and opens it on the workbench.</summary>
		private void Make(StudioApp app)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return;
			}
			WorkbenchSession session = WorkbenchSession.New(mod.Root, name.Trim(), kind, ContentCharacterSource.Game);
			app.Show(new WorkbenchPage(session));
		}
	}

	/// <summary>Leaving a character with changes not saved: Save and go back, go back keeping the changes for later (until the program closes; the mod page marks it), or stay.</summary>
	public sealed class LeaveDialog : StudioPage
	{
		private readonly WorkbenchSession session;

		private readonly Action leave;

		/// <summary>The dialog for leaving a session, leave called when it goes.</summary>
		public LeaveDialog(WorkbenchSession session, Action leave)
		{
			this.session = session;
			this.leave = leave;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("workbench.leave.title");

		/// <summary>Lays out what it asks (two lines at most, a long name shortened, never broken inside a word) and Save and go back, Keep for later and Stay under one another at the right, one width (with why saving failed, if it does). Save and go back says Saving… with the three greyed at once, the save (about a second) running once that is drawn (StudioFrames.AfterDrawn; it only saves when the dialog was closed meanwhile).</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("workbench.leave.title"), 32f, true);
			string name = WorkbenchPage.NameOf(session);
			NameLines.On(Ui.Text(panel, "", Ui.BodySize, false, "text"), 2).Show(StudioText.Get("workbench.leave.text", ("name", name)), name);
			TextMeshProUGUI problem = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			HorizontalLayoutGroup first = Ui.Row(panel, 12f);
			Ui.Space(first.transform);
			HorizontalLayoutGroup second = Ui.Row(panel, 12f);
			Ui.Space(second.transform);
			HorizontalLayoutGroup third = Ui.Row(panel, 12f);
			Ui.Space(third.transform);
			ThemedButton stay = Ui.Button(third.transform, StudioText.Get("workbench.leave.stay"), app.CloseDialog, ButtonKind.Plain, 260f);
			ThemedButton keep = Ui.Button(second.transform, StudioText.Get("workbench.leave.keep"), () =>
			{
				app.CloseDialog();
				leave?.Invoke();
			}, ButtonKind.Plain, 260f);
			ThemedButton save = null;
			save = Ui.Button(first.transform, StudioText.Get("workbench.leave.save"), () =>
			{
				string label = save.label.text;
				save.label.text = StudioText.Get("workbench.saving");
				save.interactable = false;
				keep.interactable = false;
				stay.interactable = false;
				StudioFrames.AfterDrawn(app, () =>
				{
					bool open = app.Dialog == this;
					string why = session.Save();
					if (!open)
					{
						return;
					}
					if (why != null)
					{
						if (save != null)
						{
							save.label.text = label;
							save.interactable = true;
							keep.interactable = true;
							stay.interactable = true;
							problem.text = StudioText.Get("workbench.save.failed", ("why", why));
						}
						return;
					}
					app.CloseDialog();
					leave?.Invoke();
				});
			}, ButtonKind.Primary, 260f);
			OneWidth(save, keep, stay);
		}

		/// <summary>Gives buttons stacked under one another one width, the widest's, so their left edges line up.</summary>
		public static void OneWidth(params ThemedButton[] buttons)
		{
			float widest = 0f;
			foreach (ThemedButton button in buttons)
			{
				widest = Mathf.Max(widest, LayoutUtility.GetPreferredWidth((RectTransform)button.transform));
			}
			foreach (ThemedButton button in buttons)
			{
				LayoutElement size = button.GetComponent<LayoutElement>();
				size.preferredWidth = widest;
				size.minWidth = widest;
			}
		}
	}

	/// <summary>Where the body comes from: a game unit's body (a picker of the game's and mods' units), a game unit's body repainted part by part (a picker, then the paint file's format), or the modder's own art (a Krita or Aseprite file, or a folder of them or of PNG frames, kept live).</summary>
	public sealed class BodyDialog : StudioPage
	{
		private readonly Action game;

		private readonly Action repaint;

		private readonly Action own;

		/// <summary>The dialog, game called for a game unit's body, repaint for one repainted, own for the modder's art.</summary>
		public BodyDialog(Action game, Action repaint, Action own)
		{
			this.game = game;
			this.repaint = repaint;
			this.own = own;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("workbench.body.title");

		/// <summary>Lays out the three choices as cards, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("workbench.body.title"), 32f, true);
			UiAnchors.Register("body.game", Choice(panel, app, StudioText.Get("workbench.body.choose_game"), StudioText.Get("workbench.body.choose_game_text"), game));
			UiAnchors.Register("body.repaint", Choice(panel, app, StudioText.Get("workbench.body.choose_repaint"), StudioText.Get("workbench.body.choose_repaint_text"), repaint));
			UiAnchors.Register("body.own", Choice(panel, app, StudioText.Get("workbench.body.choose_own"), StudioText.Get("workbench.body.choose_own_text"), own));
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		/// <summary>A choice as a card: its title and a line saying what it does; a click closes the dialog and calls chosen; the card, for a tutorial to point at.</summary>
		public static VerticalLayoutGroup Choice(RectTransform panel, StudioApp app, string title, string text, Action chosen)
		{
			VerticalLayoutGroup card = Ui.Card(panel, Ui.Pad(20, 20, 14, 16), 4f);
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = card.GetComponent<Image>();
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				app.CloseDialog();
				chosen?.Invoke();
			});
			Ui.Text(card.transform, title, 24f, true);
			Ui.Text(card.transform, text, WorkbenchUi.NoteSize, false, "muted");
			return card;
		}
	}

	/// <summary>Repainting a game unit's body: the art program to paint in (Aseprite or Krita), as cards, after a word on what happens (one layered file made in the mod's source folder from the player's own game, a layer per part in the unit's standing pose, read back each time it is saved) and on sharing (the file holds the game's art, the mod only the parts painted); the choice makes the file and starts reading it, or says why it can't.</summary>
	public sealed class RepaintDialog : StudioPage
	{
		private readonly WorkbenchSession session;

		private readonly string unitName;

		private readonly string model;

		private readonly string metaExo;

		private readonly Action used;

		/// <summary>The dialog for repainting a game unit's body (its name, Model and MetaExo) in a session, used called once the file is made.</summary>
		public RepaintDialog(WorkbenchSession session, string unitName, string model, string metaExo, Action used)
		{
			this.session = session;
			this.unitName = unitName;
			this.model = model;
			this.metaExo = metaExo;
			this.used = used;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("workbench.repaint.title");

		/// <summary>Lays out what happens, the sharing note, the two programs as cards, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("workbench.repaint.title"), 32f, true);
			Ui.Text(panel, StudioText.Get("workbench.repaint.text", ("unit", unitName ?? model ?? ""), ("folder", WorkbenchSession.RepaintFolder)), WorkbenchUi.NoteSize, false, "text");
			Ui.Text(panel, StudioText.Get("workbench.repaint.sharing"), WorkbenchUi.NoteSize, false, "muted");
			TextMeshProUGUI problem = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			Program(panel, app, problem, StudioText.Get("workbench.repaint.aseprite"), StudioText.Get("workbench.repaint.aseprite_text"), RepaintFormat.Aseprite);
			Program(panel, app, problem, StudioText.Get("workbench.repaint.krita"), StudioText.Get("workbench.repaint.krita_text"), RepaintFormat.Krita);
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		private void Program(RectTransform panel, StudioApp app, TextMeshProUGUI problem, string title, string text, RepaintFormat format)
		{
			VerticalLayoutGroup card = Ui.Card(panel, Ui.Pad(20, 20, 14, 16), 4f);
			if (format == RepaintFormat.Aseprite)
			{
				UiAnchors.Register("repaint.aseprite", card);
			}
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = card.GetComponent<Image>();
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				string why = session.UseRepaint(model, metaExo, format);
				if (why != null)
				{
					problem.text = StudioText.Sentence(why);
					return;
				}
				app.CloseDialog();
				used?.Invoke();
			});
			Ui.Text(card.transform, title, 24f, true);
			Ui.Text(card.transform, text, WorkbenchUi.NoteSize, false, "muted");
		}
	}

	/// <summary>Picking the modder's own art: a Krita, Aseprite or Photoshop file, or a folder of them or of PNG frames, typed or pasted, picked with Browse (FilePicker, with previews), or one of the art files and folders found in the mod's source folder; Use (and a pick) reads it (and keeps reading it as it is saved) or says why it can't.</summary>
	public sealed class ArtSourceDialog : StudioPage
	{
		private readonly WorkbenchSession session;

		private readonly Action used;

		private string typed;

		/// <summary>The dialog for a session's art, used called once it is read.</summary>
		public ArtSourceDialog(WorkbenchSession session, Action used)
		{
			this.session = session;
			this.used = used;
			typed = session.ArtSource ?? "";
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("workbench.art.title");

		/// <summary>The narrowest the path field gets beside Browse and Use; when the buttons' words (a long translation) leave it less, they go on the line under it.</summary>
		public const float FieldLeast = 380f;

		/// <summary>Lays out the explanation, the path field with Browse and Use, the folders found, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			UiAnchors.Register("art.source", panel);
			Ui.Text(panel, StudioText.Get("workbench.art.title"), 32f, true);
			Ui.Text(panel, StudioText.Get("workbench.art.text"), WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(panel, 12f);
			TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("workbench.art.hint"), typed, text => typed = text);
			TextMeshProUGUI problem = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			FilePicker.Browse(row.transform, app, () => FileUse.Art(session.ModRoot, string.IsNullOrWhiteSpace(typed) ? session.ArtSource : typed), path =>
			{
				if (field != null)
				{
					field.text = path;
					Use(app, path, problem);
				}
			});
			TypedFirst.Needs(Ui.Button(row.transform, StudioText.Get("common.use"), () => Use(app, typed, problem), ButtonKind.Primary, 140f), field, StudioText.Sentence(StudioText.Get("workbench.art.type_first")));
			float beside = row.GetComponentsInChildren<ThemedButton>().Sum(b => b.GetComponent<LayoutElement>().preferredWidth + row.spacing);
			if (FieldLeast + beside > StudioApp.DialogWidth - 72f)
			{
				HorizontalLayoutGroup under = Ui.Row(panel, 12f, null, "Art buttons");
				under.transform.SetSiblingIndex(row.transform.GetSiblingIndex() + 1);
				Ui.Space(under.transform);
				foreach (ThemedButton button in row.GetComponentsInChildren<ThemedButton>())
				{
					button.transform.SetParent(under.transform, false);
				}
			}
			Ui.Size(field, height: 56f, flexibleWidth: 1f).minWidth = FieldLeast;
			List<string> found = Found(session.ModRoot);
			if (found.Count > 0)
			{
				Ui.Text(panel, StudioText.Get("workbench.art.found"), 22f, true, "text");
				foreach (string folder in found.Take(4))
				{
					HorizontalLayoutGroup suggestion = Ui.Row(panel, 12f);
					TextMeshProUGUI path = Ui.Text(suggestion.transform, folder, WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
					Ui.Size(path, flexibleWidth: 1f);
					string chosen = folder;
					Ui.Button(suggestion.transform, StudioText.Get("common.use"), () => Use(app, chosen, problem), ButtonKind.Plain, 120f);
				}
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		private void Use(StudioApp app, string path, TextMeshProUGUI problem)
		{
			string why = session.UseArt(FilePaths.Typed(path, session.ModRoot) ?? "");
			if (why != null)
			{
				problem.text = StudioText.Sentence(why);
				return;
			}
			app.CloseDialog();
			used?.Invoke();
		}

		/// <summary>Art folders, Krita, Aseprite and Photoshop files in the mod's source folder (where the game never reads), nearest first; the Examples' copies (source/examples: each Example's art, which its own things read) left out, as they aren't one art and are in use.</summary>
		public static List<string> Found(string modRoot)
		{
			string source = Path.Combine(modRoot, ModFolders.Source);
			List<string> found = new List<string>();
			if (!Directory.Exists(source))
			{
				return found;
			}
			string examples = Path.GetFullPath(Path.GetDirectoryName(Examples.ExampleArt.Target(modRoot, "x"))).TrimEnd(Path.DirectorySeparatorChar);
			try
			{
				foreach (string path in Directory.GetFileSystemEntries(source, "*", SearchOption.AllDirectories).OrderBy(p => p.Count(c => c == Path.DirectorySeparatorChar)).ThenBy(p => p, StringComparer.Ordinal))
				{
					string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
					if (full == examples || full.StartsWith(examples + Path.DirectorySeparatorChar, StringComparison.Ordinal))
					{
						continue;
					}
					bool program = File.Exists(path) && ArtSources.IsProgramFile(path) && ArtSources.IsArt(path) && !File.Exists(RepaintLayout.PathFor(path));
					bool folder = Directory.Exists(path) && ArtSources.Files(path).Any(f => !File.Exists(RepaintLayout.PathFor(f))) && !path.Contains(Path.DirectorySeparatorChar + "studio" + Path.DirectorySeparatorChar);
					if ((program || folder) && !found.Any(f => path.StartsWith(f + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
					{
						found.Add(path);
					}
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
			}
			return found;
		}
	}

	/// <summary>Said when an art file's program isn't on this computer (ArtPrograms.MissingProgram: Aseprite not installed, and the computer's own choice for the file a web browser): what was looked for, then Show the folder (where the file is, to open it another way) and Close.</summary>
	public sealed class ProgramMissingDialog : StudioPage
	{
		private readonly string program;

		private readonly string file;

		/// <summary>The dialog for a program not found to open a file.</summary>
		public ProgramMissingDialog(string program, string file)
		{
			this.program = program;
			this.file = file;
		}

		/// <summary>What the dialog says.</summary>
		public override string Title => StudioText.Get("workbench.art.program_missing.title", ("program", program));

		/// <summary>Lays out the title, what was looked for, then Show the folder and Close.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("workbench.art.program_missing.text", ("program", program), ("file", Path.GetFileName(file ?? ""))), Ui.BodySize, false, "text");
			Ui.Text(panel, file ?? "", WorkbenchUi.NoteSize, false, "muted").gameObject.name = "Art path";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Button(buttons.transform, StudioText.Get("workbench.art.show_folder"), () =>
			{
				string why = Lokr.Studio.Art.ArtPrograms.Reveal(file);
				if (why == null)
				{
					app.CloseDialog();
				}
			}, ButtonKind.Primary, 220f).name = "Show the folder";
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 150f);
		}
	}
}
