using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Adventures;
using Lokr.Studio.Battlefields;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	public sealed partial class AdventuresPage
	{
		/// <summary>The mod's fights (Part L): its places to fight (battlefields, assets/templates/&lt;name&gt;/board.json): each opened on the battlefield screen, one with changes not saved saying so, and New place… (Empty, a copy of a game battlefield, or on a game battlefield's art).</summary>
		private void Fights(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f);
			card.name = "Fights";
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, "Fights heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("adventures.fights"), 26f, true);
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			Ui.Text(card.transform, StudioText.Get("adventures.fights_text"), WordsUi.TextSize, false, "muted");
			HorizontalLayoutGroup places = Ui.Row(card.transform, 12f, null, "Places heading");
			places.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI placesHeading = Ui.Text(places.transform, StudioText.Get("adventures.places"), 22f, true);
			Ui.Size(placesHeading, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("adventures.new_place", Ui.Button(places.transform, StudioText.Get("adventures.new_place"), () => app.ShowDialog(new NewBattlefieldDialog(mod)), ButtonKind.Primary)).name = "New place";
			Ui.Text(card.transform, StudioText.Get("adventures.places_text"), WordsUi.TextSize, false, "muted");
			List<ModContentFile> files = BattlefieldFiles.Of(mod.Root);
			List<BattlefieldDraft> unsavedNew = BattlefieldScreen.KeptOf(mod.Root).Where(d => d.IsNew && !files.Any(f => f.Id == d.Id)).ToList();
			if (files.Count == 0 && unsavedNew.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.no_places"), WordsUi.TextSize, false, "text").name = "No places";
			}
			bool anchored = false;
			foreach (string id in unsavedNew.Select(d => d.Id).Concat(files.Select(f => f.Id)))
			{
				string path = files.FirstOrDefault(f => f.Id == id)?.Path;
				BattlefieldDraft keptDraft = BattlefieldScreen.Kept(mod.Root, id);
				VerticalLayoutGroup box = WordsUi.Card(card.transform, "Places " + id);
				HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Row");
				row.childAlignment = TextAnchor.MiddleLeft;
				VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				Ui.Text(words.transform, id, WordsUi.TextSize + 2f, true, "text").richText = false;
				string line = path == null ? StudioText.Get("adventures.place_new") : Relative(path);
				bool unsaved = keptDraft != null && keptDraft.Unsaved;
				TextMeshProUGUI said = Ui.Text(words.transform, unsaved ? StudioText.Get("adventures.unsaved", ("line", line)) : line, WordsUi.NoteSize, false, unsaved ? "error" : "muted");
				said.richText = false;
				said.name = "Place line";
				ThemedButton open = Ui.Button(row.transform, StudioText.Get("common.open"), () =>
				{
					if (keptDraft != null)
					{
						app.Show(new BattlefieldScreen(keptDraft));
					}
					else
					{
						BattlefieldScreen.Open(app, mod.Root, id);
					}
				}, ButtonKind.Primary, 150f);
				open.name = "Open place " + id;
				if (!anchored)
				{
					UiAnchors.Register("adventures.open_place", open);
					anchored = true;
				}
			}
			EncounterCards(card.transform);
		}
	}
}
