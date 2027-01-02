using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The Adventures page's quests: a card for each of the mod's quests (its own, and its changes to the game's; new ones and changes of the game's not saved yet among them) with its name (its first line's speaker), its id and file, and Open on the quest screen, one with changes not saved saying so; New quest… (NewQuestDialog: empty, a copy of a game quest) and Change a game quest… (the game's quests to pick from, then a change to the one picked, saved as only what differs).</summary>
	public sealed partial class AdventuresPage
	{
		private void Quests(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f);
			card.name = "Quests";
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, "Quests heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("adventures.quests"), 26f, true);
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("adventures.change_quest", Ui.Button(top.transform, StudioText.Get("adventures.change_quest"), () =>
			{
				NewQuestDialog change = new NewQuestDialog(mod, true);
				app.ShowDialog(change);
				change.PickGameQuest();
			}, ButtonKind.Plain)).name = "Change a game quest";
			UiAnchors.Register("adventures.new_quest", Ui.Button(top.transform, StudioText.Get("adventures.new_quest"), () => app.ShowDialog(new NewQuestDialog(mod)), ButtonKind.Primary)).name = "New quest";
			Ui.Text(card.transform, StudioText.Get("adventures.quests_text"), WordsUi.TextSize, false, "muted");
			List<ModQuest> files = QuestFiles.Of(mod.Root);
			List<QuestDraft> unsaved = QuestScreen.KeptOf(mod.Root).Where(d => (d.IsNew || d.ChangesGame && d.Unsaved) && !files.Any(f => f.Id == d.Id && f.ChangesGame == d.ChangesGame)).ToList();
			if (files.Count == 0 && unsaved.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No quests";
			}
			bool anchored = false;
			foreach (QuestDraft fresh in unsaved)
			{
				QuestCard(card.transform, fresh.Id, fresh.ChangesGame, fresh, ref anchored);
			}
			foreach (ModQuest file in files)
			{
				QuestDraft draft = QuestScreen.Kept(mod.Root, file.Id, file.ChangesGame);
				if (draft == null)
				{
					try
					{
						draft = QuestDraft.Open(mod.Root, file.Id, file.ChangesGame);
					}
					catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
					{
						Debug.LogWarning("STUDIO_QUEST " + file.Path + " couldn't be read for its card: " + exception.Message);
					}
				}
				QuestCard(card.transform, file.Id, file.ChangesGame, draft, ref anchored);
			}
		}

		private void QuestCard(Transform parent, string id, bool changesGame, QuestDraft draft, ref bool anchored)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "Quest " + id + (changesGame ? " (game's)" : ""));
			HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Row");
			row.childAlignment = TextAnchor.MiddleLeft;
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			string name = draft == null ? id : QuestScreen.NameOf(draft);
			TextMeshProUGUI title = Ui.Text(words.transform, name, WordsUi.TextSize + 4f, true, "text");
			title.name = "Quest name";
			title.richText = false;
			TextLines.Cap(title, 2);
			string file = draft == null ? "" : Relative(draft.FilePath);
			string line = draft == null ? StudioText.Get("adventures.quest_unread", ("id", id)) : changesGame ? StudioText.Get("adventures.quest_game_line", ("id", id), ("file", file)) : StudioText.Get("adventures.quest_line", ("id", id), ("file", file));
			bool unsavedChanges = draft != null && draft.Unsaved;
			TextMeshProUGUI said = Ui.Text(words.transform, unsavedChanges ? StudioText.Get("adventures.unsaved", ("line", line)) : line, WordsUi.NoteSize, false, unsavedChanges ? "error" : "muted");
			said.name = "Quest line";
			said.richText = false;
			TextLines.Cap(said, 2);
			ThemedButton open = Ui.Button(row.transform, StudioText.Get("common.open"), () =>
			{
				if (draft != null)
				{
					app.Show(new QuestScreen(draft));
				}
				else
				{
					QuestScreen.Open(app, mod.Root, id, changesGame);
				}
			}, ButtonKind.Primary, 150f);
			open.name = "Open " + id;
			if (!anchored)
			{
				UiAnchors.Register("adventures.open_quest", open);
				anchored = true;
			}
		}
	}
}
