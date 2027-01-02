using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Encounters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The Adventures page's fights, under its places to fight in the Fights card (AdventuresPage.Fights): a card for each of the mod's fights (its own, and its changes to the game's; new ones and changes not saved yet among them) with its name, id and file and what it has (its place, its units, its events), and Open on the encounter screen, one with changes not saved saying so; New fight… (NewEncounterDialog: empty, a copy of a game fight) and Change a game fight… (the game's fights to pick from, then a change to the one picked, saved as only what differs).</summary>
	public sealed partial class AdventuresPage
	{
		private void EncounterCards(Transform card)
		{
			RectTransform list = Ui.Node("Fight files", card);
			VerticalLayoutGroup column = list.gameObject.AddComponent<VerticalLayoutGroup>();
			column.spacing = 10f;
			column.childForceExpandHeight = false;
			column.childControlHeight = true;
			column.childControlWidth = true;
			UiAnchors.Register("adventures.fights", list);
			HorizontalLayoutGroup top = Ui.Row(list, 12f, null, "Fights heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("encounters.page.heading"), 22f, true);
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("adventures.change_fight", Ui.Button(top.transform, StudioText.Get("encounters.page.change"), () =>
			{
				NewEncounterDialog change = new NewEncounterDialog(mod, true);
				app.ShowDialog(change);
				change.PickGameFight();
			}, ButtonKind.Plain)).name = "Change a game fight";
			UiAnchors.Register("adventures.new_fight", Ui.Button(top.transform, StudioText.Get("encounters.page.new"), () => app.ShowDialog(new NewEncounterDialog(mod)), ButtonKind.Primary)).name = "New fight";
			Ui.Text(list, StudioText.Get("encounters.page.text"), WordsUi.TextSize, false, "muted");
			List<ModEncounter> files = EncounterFiles.Of(mod.Root);
			List<EncounterDraft> unsaved = EncounterScreen.KeptOf(mod.Root).Where(d => (d.IsNew || d.ChangesGame && d.Unsaved) && !files.Any(f => f.Id == d.Id && f.ChangesGame == d.ChangesGame)).ToList();
			if (files.Count == 0 && unsaved.Count == 0)
			{
				Ui.Text(list, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No fights";
			}
			bool anchored = false;
			foreach (EncounterDraft fresh in unsaved)
			{
				EncounterCard(list, fresh.Id, fresh.ChangesGame, fresh, ref anchored);
			}
			foreach (ModEncounter file in files)
			{
				EncounterDraft draft = EncounterScreen.Kept(mod.Root, file.Id, file.ChangesGame);
				if (draft == null)
				{
					try
					{
						draft = EncounterDraft.Open(mod.Root, file.Id, file.ChangesGame);
					}
					catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
					{
						Debug.LogWarning("STUDIO_ENCOUNTER " + file.Path + " couldn't be read for its card: " + exception.Message);
					}
				}
				EncounterCard(list, file.Id, file.ChangesGame, draft, ref anchored);
			}
		}

		private void EncounterCard(Transform parent, string id, bool changesGame, EncounterDraft draft, ref bool anchored)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "Fight " + id + (changesGame ? " (game's)" : ""));
			HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Row");
			row.childAlignment = TextAnchor.MiddleLeft;
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI title = Ui.Text(words.transform, EncounterWords.Readable(id), WordsUi.TextSize + 4f, true, "text");
			title.name = "Fight name";
			title.richText = false;
			TextLines.Cap(title, 2);
			string line;
			if (draft == null)
			{
				line = StudioText.Get("encounters.page.unread", ("id", id));
			}
			else
			{
				string file = Relative(draft.FilePath);
				string has = StudioText.Get("encounters.page.has", ("place", GameNames.Encounter(draft.Battlefield)), ("units", StudioText.Plural("encounters.page.units", draft.List("spawns").Count)), ("events", StudioText.Plural("encounters.page.events", draft.List("events").Count + draft.CinematicNames.Count)));
				line = changesGame ? StudioText.Get("encounters.page.game_line", ("id", id), ("has", has), ("file", file)) : StudioText.Get("encounters.page.line", ("id", id), ("has", has), ("file", file));
			}
			bool unsavedChanges = draft != null && draft.Unsaved;
			TextMeshProUGUI said = Ui.Text(words.transform, unsavedChanges ? StudioText.Get("adventures.unsaved", ("line", line)) : line, WordsUi.NoteSize, false, unsavedChanges ? "error" : "muted");
			said.name = "Fight line";
			said.richText = false;
			TextLines.Cap(said, 2);
			ThemedButton open = Ui.Button(row.transform, StudioText.Get("common.open"), () =>
			{
				if (draft != null)
				{
					app.Show(new EncounterScreen(draft));
				}
				else
				{
					EncounterScreen.Open(app, mod.Root, id, changesGame);
				}
			}, ButtonKind.Primary, 150f);
			open.name = "Open " + id;
			if (!anchored)
			{
				UiAnchors.Register("adventures.open_fight", open);
				anchored = true;
			}
		}
	}
}
