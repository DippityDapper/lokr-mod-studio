using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Achievements;
using Lokr.Studio.Drafts;
using Lokr.Studio.Items;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	public sealed partial class AdventuresPage
	{
		/// <summary>The mod's own items (items/: the game's kind, carried in the map inventory): each with its icon, its price and what using it does, opened on the item screen; New item….</summary>
		private void ItemCards(RectTransform column)
		{
			VerticalLayoutGroup card = Heading(column, "Items", StudioText.Get("adventures.items"), StudioText.Get("adventures.items_text"));
			UiAnchors.Register("adventures.new_item", Ui.Button(card.transform.GetChild(0), StudioText.Get("adventures.new_item"), () => app.ShowDialog(new NewItemDialog(mod.Root)), ButtonKind.Primary)).name = "New item";
			UiAnchors.Register("adventures.change_item", Ui.Button(card.transform.GetChild(0), StudioText.Get("adventures.change_item"), () => ContentPickers.GameItemToChange(app, mod.Root, id => ItemScreen.Change(app, mod.Root, id)), ButtonKind.Plain)).name = "Change a game item";
			List<ModEntry> files = ItemFiles.Items(mod.Root);
			List<string> ids = ItemScreen.KeptOf(mod.Root).Where(d => d.IsNew && !files.Any(f => f.Id == d.Id)).Select(d => d.Id).Concat(files.Select(f => f.Id)).ToList();
			if (ids.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No items";
			}
			bool anchored = false;
			foreach (string id in ids)
			{
				string path = files.FirstOrDefault(f => f.Id == id)?.Path;
				ItemDraft draft = ItemScreen.Kept(mod.Root, id) ?? OpenOrNull(() => ItemDraft.Open(mod.Root, id));
				string use = draft == null ? "" : draft.Use == ItemUse.Key ? StudioText.Get("adventures.item_key") : draft.Use == ItemUse.Game ? StudioText.Get("adventures.item_like", ("item", LootTries.ItemName(mod.Root, draft.Behaviour.Item.Id))) : StudioText.Get("adventures.item_csharp");
				string line = draft == null ? StudioText.Get("adventures.thing_unread") : StudioText.Get("adventures.item_line", ("gold", draft.Price), ("use", use), ("file", path == null ? StudioText.Get("adventures.piece_new") : Relative(path)));
				string name = draft?.Text(draft.NameKey, Texts.TextLanguages.English) ?? (draft?.Changes != null ? LootTries.ItemName(mod.Root, id) : id);
				ThemedButton open = ThingCard(card.transform, "Item " + id, name, ContentPickers.Shown(draft?.Pictures.Shown(draft.Icon)), line, draft != null && draft.Unsaved, () =>
				{
					if (draft != null)
					{
						app.Show(new ItemScreen(draft));
					}
					else
					{
						ItemScreen.Open(app, mod.Root, id);
					}
				});
				open.name = "Open item " + id;
				if (!anchored)
				{
					UiAnchors.Register("adventures.open_item", open);
					anchored = true;
				}
			}
		}

		/// <summary>The mod's own loot tables (loottables/: what a reward draws, or a quest's store step sells): each with how many entries and the quests using it, opened on the loot table screen; New loot table… and New store….</summary>
		private void LootCards(RectTransform column)
		{
			VerticalLayoutGroup card = Heading(column, "Loot tables", StudioText.Get("adventures.loot"), StudioText.Get("adventures.loot_text"));
			UiAnchors.Register("adventures.new_store", Ui.Button(card.transform.GetChild(0), StudioText.Get("adventures.new_store"), () => app.ShowDialog(new NewLootDialog(mod.Root, true)), ButtonKind.Plain)).name = "New store";
			UiAnchors.Register("adventures.new_loot", Ui.Button(card.transform.GetChild(0), StudioText.Get("adventures.new_loot"), () => app.ShowDialog(new NewLootDialog(mod.Root)), ButtonKind.Primary)).name = "New loot table";
			UiAnchors.Register("adventures.change_loot", Ui.Button(card.transform.GetChild(0), StudioText.Get("adventures.change_loot"), () => ContentPickers.GameTableToChange(app, mod.Root, id => LootScreen.Change(app, mod.Root, id)), ButtonKind.Plain)).name = "Change a game loot table";
			List<ModEntry> files = ItemFiles.Tables(mod.Root);
			List<string> ids = LootScreen.KeptOf(mod.Root).Where(d => d.IsNew && !files.Any(f => f.Id == d.Id)).Select(d => d.Id).Concat(files.Select(f => f.Id)).ToList();
			if (ids.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No loot tables";
			}
			bool anchored = false;
			foreach (string id in ids)
			{
				string path = files.FirstOrDefault(f => f.Id == id)?.Path;
				LootDraft draft = LootScreen.Kept(mod.Root, id) ?? OpenOrNull(() => LootDraft.Open(mod.Root, id));
				List<string> quests = ContentPickers.QuestsUsingTable(mod.Root, id);
				string line = draft == null ? StudioText.Get("adventures.thing_unread") : StudioText.Plural("adventures.loot_line", draft.Entries.Count, ("quests", quests.Count == 0 ? StudioText.Get("adventures.loot_no_quests") : StudioText.List(quests)), ("file", path == null ? StudioText.Get("adventures.piece_new") : Relative(path)));
				ThemedButton open = ThingCard(card.transform, "Loot table " + id, id, null, line, draft != null && draft.Unsaved, () =>
				{
					if (draft != null)
					{
						app.Show(new LootScreen(draft));
					}
					else
					{
						LootScreen.Open(app, mod.Root, id);
					}
				});
				open.name = "Open loot table " + id;
				if (!anchored)
				{
					UiAnchors.Register("adventures.open_loot", open);
					anchored = true;
				}
			}
		}

		/// <summary>The mod's own achievements (achievements/: in the game only): each with its icon, its goal and what earns it, opened on the achievement screen; New achievement….</summary>
		private void AchievementCards(RectTransform column)
		{
			VerticalLayoutGroup card = Heading(column, "Achievements", StudioText.Get("adventures.achievements"), StudioText.Get("adventures.achievements_text"));
			UiAnchors.Register("adventures.new_achievement", Ui.Button(card.transform.GetChild(0), StudioText.Get("adventures.new_achievement"), () => app.ShowDialog(new NewAchievementDialog(mod.Root)), ButtonKind.Primary)).name = "New achievement";
			List<ModEntry> files = AchievementFiles.Of(mod.Root);
			List<string> ids = AchievementScreen.KeptOf(mod.Root).Where(d => d.IsNew && !files.Any(f => f.Id == d.Id)).Select(d => d.Id).Concat(files.Select(f => f.Id)).ToList();
			if (ids.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No achievements";
			}
			bool anchored = false;
			foreach (string id in ids)
			{
				string path = files.FirstOrDefault(f => f.Id == id)?.Path;
				AchievementDraft draft = AchievementScreen.Kept(mod.Root, id) ?? OpenOrNull(() => AchievementDraft.Open(mod.Root, id));
				int earns = AchievementUses.Of(mod.Root, id).Count;
				string line = draft == null ? StudioText.Get("adventures.thing_unread") : StudioText.Plural("adventures.achievement_line", draft.Goal, ("earns", StudioText.Plural("adventures.achievement_earns", earns)), ("file", path == null ? StudioText.Get("adventures.piece_new") : Relative(path)));
				string name = draft?.Text(draft.NameKey, Texts.TextLanguages.English) ?? id;
				ThemedButton open = ThingCard(card.transform, "Achievement " + id, name, ContentPickers.Shown(draft?.Pictures.Shown(draft.IconShown)), line, draft != null && draft.Unsaved, () =>
				{
					if (draft != null)
					{
						app.Show(new AchievementScreen(draft));
					}
					else
					{
						AchievementScreen.Open(app, mod.Root, id);
					}
				});
				open.name = "Open achievement " + id;
				if (!anchored)
				{
					UiAnchors.Register("adventures.open_achievement", open);
					anchored = true;
				}
			}
		}
	}
}
