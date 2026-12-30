using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The pieces of the screens for the game's own content a mod changes: the way in beside "Make it mine" and "Make a copy" (Change the game's own, with what it means), how saving writes a changed one (only what changes, or the whole under its id) in the workbench's list of what's different, and the mod page's list of the game's heroes, enemies and abilities the mod changes, each with Open and Undo all changes.</summary>
	public static class GameContentUi
	{
		/// <summary>The text size of the mod page's list.</summary>
		public const float TextSize = 18f;

		/// <summary>A card offering to change the game's own instead of making a copy: what it means in words, and the button doing it.</summary>
		public static ThemedButton ChangeTheGames(Transform parent, string text, Action change)
		{
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(14, 14, 10, 12), 6f, "input");
			card.gameObject.name = "Change the game's own";
			Ui.Text(card.transform, text, 16f, false, "muted");
			ThemedButton button = WorkbenchUi.Small(card.transform, StudioText.Get("game_changes.change"), change, ButtonKind.Plain, 120f, 42f);
			button.name = "Change the game's own button";
			UiAnchors.Register("game_changes.change", button);
			return button;
		}

		/// <summary>In the workbench's list of what's different from the game's own: how saving writes it, only what changed (a patch of the game's file) or the whole unit under its id, each choice saying what it means, and which file it is.</summary>
		public static void SaveChoice(Transform parent, WorkbenchSession session, Action changed)
		{
			if (!session.ChangesGame)
			{
				return;
			}
			bool whole = session.SavedWhole;
			VerticalLayoutGroup card = Ui.Card(parent, Ui.Pad(14, 14, 8, 10), 6f, "input");
			card.gameObject.name = "How saving writes it";
			Ui.Text(card.transform, StudioText.Get("game_changes.save_title"), TextSize, true, "text");
			HorizontalLayoutGroup row = Ui.Row(card.transform, 8f, null, "Save choices");
			ThemedButton changes = WorkbenchUi.Small(row.transform, StudioText.Get("game_changes.save_changes"), () =>
			{
				session.SaveWhole(false);
				changed?.Invoke();
			}, whole ? ButtonKind.Plain : ButtonKind.Primary, 120f, 38f);
			changes.name = "Save only changes";
			ThemedButton all = WorkbenchUi.Small(row.transform, StudioText.Get("game_changes.save_whole"), () =>
			{
				session.SaveWhole(true);
				changed?.Invoke();
			}, whole ? ButtonKind.Primary : ButtonKind.Plain, 120f, 38f);
			all.name = "Save whole";
			Ui.Space(row.transform);
			string file = session.GameFileShown ?? "";
			Ui.Text(card.transform, whole ? StudioText.Get("game_changes.save_whole_text", ("unit", session.GameName), ("file", file)) : StudioText.Get("game_changes.save_changes_text", ("unit", session.GameName), ("file", file)), 16f, false, "muted");
		}

		/// <summary>The mod page's list of the game's own heroes, enemies and abilities the mod changes (none: nothing laid out): a heading with what it means, then a card each with its name, kind, how many of the game's values it changes (or that it replaces it whole) and its patch file, Open (the workbench or the ability screen) and Undo all changes (asked first).</summary>
		public static void ModPageList(RectTransform column, StudioApp app, StudioMod mod)
		{
			List<GameChange> changes;
			try
			{
				changes = GameChanges.Of(mod.Root, ContentCharacterSource.Game);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_MOD the game's content " + mod.Id + " changes couldn't be read: " + exception.Message);
				return;
			}
			if (changes.Count == 0)
			{
				return;
			}
			VerticalLayoutGroup words = Ui.Column(column, 2f, null, "Game's own heading");
			Ui.Text(words.transform, StudioText.Get("game_changes.heading"), 30f, true, "onBackground");
			Ui.Text(words.transform, StudioText.Get("game_changes.heading_text"), Ui.BodySize, false, "onBackgroundMuted");
			bool anchored = false;
			foreach (GameChange change in changes)
			{
				VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(16, 22, 10, 10), 4f);
				card.gameObject.name = "Game change " + change.Id;
				SideOrUnder split = SideOrUnder.Make(card.transform, 16f, 8f, "Name and buttons");
				split.childAlignment = TextAnchor.MiddleLeft;
				split.leadWidth = 420f;
				split.underRight = true;
				VerticalLayoutGroup about = Ui.Column(split.transform, 2f, null, "About");
				TextMeshProUGUI title = Ui.Text(about.transform, change.Name, 24f, true, "text");
				title.name = "Game change name";
				TextLines.Cap(title, 2);
				TextMeshProUGUI line = Ui.Text(about.transform, Line(change), Ui.BodySize - 2f, false, "muted");
				line.name = "Game change line";
				TextLines.Cap(line, 2);
				FlowLayout buttons = SentenceView.Flow(split.transform, "Buttons");
				buttons.OneLine = true;
				buttons.wordGap = 12f;
				buttons.childAlignment = TextAnchor.MiddleRight;
				GameChange undone = change;
				ThemedButton undo = Ui.Button(buttons.transform, StudioText.Get("game_changes.undo_all"), () => AskUndo(app, mod, undone), ButtonKind.Plain);
				undo.name = "Undo all changes " + change.Id;
				ThemedButton open = Ui.Button(buttons.transform, StudioText.Get("common.open"), () => Open(app, mod, undone), ButtonKind.Primary, 150f);
				open.name = "Open " + change.Id;
				if (!anchored)
				{
					UiAnchors.Register("mod.game_change.open", open);
					UiAnchors.Register("mod.game_change.undo", undo);
					anchored = true;
				}
			}
		}

		/// <summary>The line under a change's name: its kind, how many of the game's values it changes (or that it replaces it whole, or nothing yet), and its file.</summary>
		public static string Line(GameChange change)
		{
			string kind = change.Kind == GameChangeKind.Ability ? StudioText.Get("game_changes.kind.ability") : change.Kind == GameChangeKind.Hero ? StudioText.Get("game_changes.kind.hero") : StudioText.Get("game_changes.kind.enemy");
			string how = change.Whole ? StudioText.Get("game_changes.whole") : change.Count == 0 ? StudioText.Get("game_changes.nothing_yet") : StudioText.Plural("game_changes.count", change.Count);
			return StudioText.Get("game_changes.line", ("kind", kind), ("how", how), ("file", change.File ?? ""));
		}

		/// <summary>Opens a change: a hero or enemy on the workbench, an ability on the ability screen.</summary>
		public static void Open(StudioApp app, StudioMod mod, GameChange change)
		{
			if (change.Kind == GameChangeKind.Ability)
			{
				AbilitySentenceScreen.Open(app, mod.Root, change.Id, null, id => ModPage.Saved(app, mod.Root, id));
				return;
			}
			WorkbenchSession session = WorkbenchSession.Of(mod.Root, change.Id, ContentCharacterSource.Game);
			if (session != null)
			{
				app.Show(new WorkbenchPage(session));
			}
		}

		/// <summary>A character card's small Duplicate, beside its name (the name's text moved into a row with it, so the card keeps its height and its buttons their row).</summary>
		public static ThemedButton DuplicateBeside(RectTransform about, Action duplicate)
		{
			TextMeshProUGUI name = about.GetComponentsInChildren<TextMeshProUGUI>().LastOrDefault(t => t.name == "Character name");
			HorizontalLayoutGroup row = Ui.Row(about, 10f, null, "Name row");
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandHeight = false;
			if (name != null)
			{
				row.transform.SetSiblingIndex(name.transform.GetSiblingIndex());
				name.transform.SetParent(row.transform, false);
				LayoutElement size = Ui.Size(name, flexibleWidth: 1f);
				size.minWidth = 0f;
			}
			ThemedButton button = WorkbenchUi.Small(row.transform, StudioText.Get("character.duplicate.button"), duplicate, ButtonKind.Plain, 100f, 34f);
			button.label.fontSize = 17f;
			return button;
		}

		/// <summary>Duplicates a character of the mod (CharacterDuplicate: a separate copy with a new id and name, its art and files duplicated, saved at once; unsaved changes of the original left out, as saving them is the workbench's) and shows the mod's page again, the bar naming the copy; a failure says what was kept and why.</summary>
		public static void Duplicate(StudioApp app, StudioMod mod, string characterId)
		{
			string copy;
			try
			{
				copy = CharacterDuplicate.Make(mod.Root, characterId, ContentCharacterSource.Game);
			}
			catch (Exception exception) when (ModChange.IsFileProblem(exception))
			{
				app.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("character.duplicate.failed", ("name", NameLine.Marker)), characterId, null, exception, mod.Root));
				return;
			}
			if (copy == null)
			{
				return;
			}
			StudioEvents.Raise("character.duplicated", ("id", copy));
			app.Show(new ModPage(StudioMods.Read(mod.Root) ?? mod));
			app.LinkBar?.Say(StudioText.Get("character.duplicate.done", ("name", CharacterFiles.Load(mod.Root, copy, ContentCharacterSource.Game)?.Name.InEnglish ?? copy)), false);
		}

		/// <summary>Asks before taking the mod's changes to one of the game's away (saying what goes and that the game's own comes back), then does it and shows the mod's page again; a failure says what was kept and why.</summary>
		public static void AskUndo(StudioApp app, StudioMod mod, GameChange change)
		{
			List<string> lines = new List<string> { StudioText.Get("game_changes.undo_file", ("file", change.File ?? "")) };
			if (change.Kind != GameChangeKind.Ability && WorkbenchSession.Opened(mod.Root, change.Id) is WorkbenchSession open && open.Unsaved)
			{
				lines.Add(StudioText.Get("game_changes.undo_unsaved"));
			}
			ConfirmDialog ask = new ConfirmDialog(StudioText.Get("game_changes.undo_title", ("name", change.Name)), StudioText.Get("game_changes.undo_text", ("name", change.Name)), StudioText.Get("game_changes.undo_go"), () => Undo(app, mod, change), lines);
			app.ShowDialog(ask.NameInTitle(StudioText.Get("game_changes.undo_title", ("name", NameLine.Marker)), change.Name));
		}

		private static void Undo(StudioApp app, StudioMod mod, GameChange change)
		{
			try
			{
				GameChanges.UndoAll(mod.Root, change, ContentCharacterSource.Game);
			}
			catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
			{
				app.ShowDialog(DeleteDialogs.ChangeFailed(StudioText.Get("game_changes.undo_failed", ("name", NameLine.Marker)), change.Name, null, exception, mod.Root));
				return;
			}
			StudioEvents.Raise("mod.game_change_undone", ("id", change.Id));
			app.Show(new ModPage(StudioMods.Read(mod.Root) ?? mod));
			app.LinkBar?.Say(StudioText.Get("game_changes.undone", ("name", change.Name)), false);
		}
	}
}
