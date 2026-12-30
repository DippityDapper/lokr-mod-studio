using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Where Try in game fights (TryInGameFight, kept while the program runs): the encounter its quick test fight is fought in, by readable name with where it comes from and its enemies, Change… picking another of the game's and the program's mods' encounters (CataloguePicker, then back here), and Hurt party (the party set to half health once the fight begins, so a heal shows what it does); Close goes back to the ability screen. changed is told after each change.</summary>
	public sealed class TryInGameFightDialog : StudioPage
	{
		private readonly Action changed;

		/// <summary>The dialog, changed (may be null) told after each change.</summary>
		public TryInGameFightDialog(Action changed)
		{
			this.changed = changed;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("show_in_game.try.pick_title");

		/// <summary>Lays out the title, what it is, the encounter's card with Change…, Hurt party's card with its switch, and Close.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("show_in_game.try.fight_intro"), Ui.BodySize, false, "muted");
			VerticalLayoutGroup encounter = Ui.Card(panel, Ui.Pad(18, 14, 10, 12), 2f);
			HorizontalLayoutGroup encounterRow = Ui.Row(encounter.transform, 14f);
			VerticalLayoutGroup encounterWords = Ui.Column(encounterRow.transform, 2f);
			Ui.Size(encounterWords, flexibleWidth: 1f);
			Ui.Text(encounterWords.transform, GameNames.Encounter(TryInGameFight.Encounter), RunSetupUi.RowSize + 2f, true);
			string about = About(TryInGameFight.Encounter);
			if (about != null)
			{
				Ui.Text(encounterWords.transform, about, RunSetupUi.NoteSize, false, "muted");
			}
			Ui.Button(encounterRow.transform, StudioText.Get("show_in_game.try.change"), () => PickEncounter(app), ButtonKind.Plain).name = "Change Try in game's encounter";
			VerticalLayoutGroup hurt = Ui.Card(panel, Ui.Pad(18, 14, 10, 12), 2f);
			HorizontalLayoutGroup hurtRow = Ui.Row(hurt.transform, 14f);
			VerticalLayoutGroup hurtWords = Ui.Column(hurtRow.transform, 2f);
			Ui.Size(hurtWords, flexibleWidth: 1f);
			Ui.Text(hurtWords.transform, StudioText.Get("show_in_game.try.hurt_title"), RunSetupUi.RowSize + 2f, true);
			Ui.Text(hurtWords.transform, StudioText.Get("show_in_game.try.hurt_text"), RunSetupUi.NoteSize, false, "muted");
			ThemedButton toggle = Ui.Button(hurtRow.transform, TryInGameFight.Hurt ? StudioText.Get("show_in_game.try.hurt_on") : StudioText.Get("show_in_game.try.hurt_off"), () =>
			{
				TryInGameFight.Hurt = !TryInGameFight.Hurt;
				changed?.Invoke();
				app.ShowDialog(new TryInGameFightDialog(changed));
			}, TryInGameFight.Hurt ? ButtonKind.Primary : ButtonKind.Plain);
			toggle.name = "Hurt party";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		/// <summary>What the card says under an encounter's name: where it comes from and the enemies of its first room ("In Krum'Thak's Dominion · Wulf ×5, Warg ×2"), as the game's content knows them; null when it knows neither (a mod's encounter).</summary>
		public static string About(string encounter)
		{
			try
			{
				StudioContent game = StudioContent.Load(null);
				CatalogueEncounter known = game.Catalogue.Encounters.FirstOrDefault(e => e.id == encounter);
				string where = known == null ? null : EncounterFacts.Where(known, game.Catalogue, null);
				string enemies = known == null ? null : EncounterFacts.Enemies(encounter, game);
				return where == null ? null : enemies == null ? where : StudioText.Get("show_in_game.try.encounter_about", ("where", where), ("enemies", enemies));
			}
			catch (Exception exception) when (!(exception is OutOfMemoryException))
			{
				Debug.LogWarning("STUDIO_TRY_IN_GAME the encounter couldn't be described: " + exception.Message);
				return null;
			}
		}

		/// <summary>Change…: the encounters to fight in (the game's and the program's mods', by readable name and where they come from, the one now first), the one picked kept, and this dialog shown again.</summary>
		private void PickEncounter(StudioApp app)
		{
			string folder = StudioSettings.ModsFolder;
			StudioContent content = StudioContent.Load(folder != null && System.IO.Directory.Exists(folder) ? folder : null);
			List<PickerItem> items = content.Catalogue.Encounters
				.Select(e => new PickerItem { Id = e.id, Name = GameNames.Encounter(e.id), Detail = EncounterFacts.Where(e, content.Catalogue, null), Also = e.mod ?? "" })
				.OrderBy(i => i.Id == TryInGameFight.Encounter ? 0 : 1).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
			Action again = changed;
			app.ShowDialog(new CataloguePicker(StudioText.Get("show_in_game.try.pick_title"), StudioText.Get("show_in_game.try.pick_intro"), items, item =>
			{
				TryInGameFight.Encounter = item.Id;
				again?.Invoke();
				app.ShowDialog(new TryInGameFightDialog(again));
			}));
		}
	}
}
