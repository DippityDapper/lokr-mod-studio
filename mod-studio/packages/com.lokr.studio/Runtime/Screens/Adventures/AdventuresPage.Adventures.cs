using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Adventures;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The Adventures page's adventures: a card for each of the mod's adventures (its own, and its changes to the game's; new ones not saved yet among them) with its name, its files and Open on the adventure screen, one with changes not saved saying so; New adventure… (NewAdventureDialog) and Change a game adventure….</summary>
	public sealed partial class AdventuresPage
	{
		private void AdventureCards(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f);
			card.name = "Adventures";
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, "Adventures heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("adventures.adventures"), 26f, true);
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("adventures.change_adventure", Ui.Button(top.transform, StudioText.Get("adventures.change_adventure"), () => app.ShowDialog(new NewAdventureDialog(mod, NewAdventureStart.ChangeGame)), ButtonKind.Plain)).name = "Change a game adventure";
			UiAnchors.Register("adventures.new_adventure", Ui.Button(top.transform, StudioText.Get("adventures.new_adventure"), () => app.ShowDialog(new NewAdventureDialog(mod)), ButtonKind.Primary)).name = "New adventure";
			Ui.Text(card.transform, StudioText.Get("adventures.adventures_text"), WordsUi.TextSize, false, "muted");
			List<ModAdventureFiles> files = AdventureFiles.Of(mod.Root);
			List<AdventureDraft> unsaved = AdventureScreen.KeptOf(mod.Root).Where(d => !files.Any(f => f.Id == d.Id && f.ChangesGame == d.ChangesGame)).ToList();
			if (files.Count == 0 && unsaved.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No adventures";
			}
			bool anchored = false;
			foreach (AdventureDraft fresh in unsaved)
			{
				AdventureCard(card.transform, fresh.Id, fresh.ChangesGame, fresh, ref anchored);
			}
			foreach (ModAdventureFiles file in files)
			{
				AdventureCard(card.transform, file.Id, file.ChangesGame, AdventureScreen.Kept(mod.Root, file.Id), ref anchored);
			}
		}

		private void AdventureCard(Transform parent, string id, bool changesGame, AdventureDraft keptDraft, ref bool anchored)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "Adventures " + id + (changesGame ? " (game's)" : ""));
			HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Row");
			row.childAlignment = TextAnchor.MiddleLeft;
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			string name = keptDraft?.Text(AtlasDraft.BriefTitleKey(id), Texts.TextLanguages.English) ?? Texts.ModTexts.Read(mod.Root).Get(AtlasDraft.BriefTitleKey(id), Texts.TextLanguages.English) ?? AdventureScreen.GameName(mod.Root, id);
			TextMeshProUGUI title = Ui.Text(words.transform, name, WordsUi.TextSize + 4f, true, "text");
			title.name = "Adventure name";
			TextLines.Cap(title, 2);
			string entry = Relative(AdventureFiles.EntryPath(mod.Root, id, changesGame));
			string assigner = Relative(AdventureFiles.AssignerPath(mod.Root, id, changesGame));
			string line = changesGame ? StudioText.Get("adventures.adventure_game_line", ("id", id), ("entry", entry), ("assigner", assigner)) : StudioText.Get("adventures.adventure_line", ("id", id), ("entry", entry), ("assigner", assigner));
			bool unsavedChanges = keptDraft != null && keptDraft.Unsaved;
			TextMeshProUGUI said = Ui.Text(words.transform, unsavedChanges ? StudioText.Get("adventures.unsaved", ("line", line)) : line, WordsUi.NoteSize, false, unsavedChanges ? "error" : "muted");
			said.name = "Adventure line";
			said.richText = false;
			TextLines.Cap(said, 2);
			ThemedButton open = Ui.Button(row.transform, StudioText.Get("common.open"), () => AdventureScreen.Open(app, mod.Root, id), ButtonKind.Primary, 150f);
			open.name = "Open " + id;
			if (!anchored)
			{
				UiAnchors.Register("adventures.open_adventure", open);
				anchored = true;
			}
		}
	}
}
