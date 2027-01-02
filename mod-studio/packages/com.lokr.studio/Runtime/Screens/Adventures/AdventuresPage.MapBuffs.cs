using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.MapBuffs;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The Adventures page's map buffs: a card for each of the mod's map buffs (its own, and its changes to the game's; new ones and changes of the game's not saved yet among them) with its icon as the game draws it, its name, what it changes and its file, and Open on the map buff screen, one with changes not saved saying so; New map buff… (NewMapBuffDialog) and Change a game buff… (GameMapBuffDialog).</summary>
	public sealed partial class AdventuresPage
	{
		/// <summary>The side of a map buff card's icon, in canvas units.</summary>
		public const float BuffIconSide = 48f;

		private void MapBuffs(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f);
			card.name = "Map buffs";
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, "Map buffs heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("adventures.map_buffs"), 26f, true);
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("adventures.change_buff", Ui.Button(top.transform, StudioText.Get("adventures.change_buff"), () => app.ShowDialog(new GameMapBuffDialog(mod)), ButtonKind.Plain)).name = "Change a game buff";
			UiAnchors.Register("adventures.new_buff", Ui.Button(top.transform, StudioText.Get("adventures.new_buff"), () => app.ShowDialog(new NewMapBuffDialog(mod)), ButtonKind.Primary)).name = "New map buff";
			Ui.Text(card.transform, StudioText.Get("adventures.map_buffs_text"), WordsUi.TextSize, false, "muted");
			List<ModMapBuff> files = MapBuffFiles.Of(mod.Root);
			List<MapBuffDraft> unsaved = MapBuffScreen.KeptOf(mod.Root).Where(d => (d.IsNew || d.ChangesGame && d.Unsaved) && !files.Any(f => f.Id == d.Id && f.ChangesGame == d.ChangesGame)).ToList();
			if (files.Count == 0 && unsaved.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No map buffs";
			}
			StudioContent content = WorkbenchSession.ContentOf(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(mod.Root).TrimEnd(System.IO.Path.DirectorySeparatorChar)), null);
			bool anchored = false;
			foreach (MapBuffDraft fresh in unsaved)
			{
				BuffCard(card.transform, fresh.Id, fresh.ChangesGame, fresh, content, ref anchored);
			}
			foreach (ModMapBuff file in files)
			{
				MapBuffDraft draft = MapBuffScreen.Kept(mod.Root, file.Id, file.ChangesGame);
				if (draft == null)
				{
					try
					{
						draft = MapBuffDraft.Open(mod.Root, file.Id, file.ChangesGame);
					}
					catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
					{
						Debug.LogWarning("STUDIO_MAPBUFF " + file.Path + " couldn't be read for its card: " + exception.Message);
					}
				}
				BuffCard(card.transform, file.Id, file.ChangesGame, draft, content, ref anchored);
			}
		}

		private void BuffCard(Transform parent, string id, bool changesGame, MapBuffDraft draft, StudioContent content, ref bool anchored)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "Map buff " + id + (changesGame ? " (game's)" : ""));
			HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Row");
			row.childAlignment = TextAnchor.MiddleLeft;
			RectTransform holder = Ui.Node("Icon", row.transform);
			Ui.Size(holder, BuffIconSide, BuffIconSide).minWidth = BuffIconSide;
			Image picture = holder.gameObject.AddComponent<Image>();
			picture.preserveAspect = true;
			picture.raycastTarget = false;
			picture.sprite = draft == null ? null : MapBuffIcons.Of(content, draft);
			picture.enabled = picture.sprite != null;
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			string key = draft?.NameKey ?? new Ironhide.Legends.Model.Metagame.Heroes.MapHeroModifierDefinition { id = id }.Name;
			string name = draft?.Text(key, Texts.TextLanguages.English) ?? MapBuffIcons.GameText(mod.Root, key) ?? id;
			TextMeshProUGUI title = Ui.Text(words.transform, name, WordsUi.TextSize + 4f, true, "text");
			title.name = "Buff name";
			title.richText = false;
			TextLines.Cap(title, 2);
			string file = draft == null ? "" : Relative(draft.FilePath);
			string line = draft == null ? StudioText.Get("adventures.buff_unread", ("id", id)) : changesGame ? StudioText.Get("adventures.buff_game_line", ("id", id), ("category", MapBuffScreen.CategoryName(draft.Category)), ("level", draft.Level), ("file", file)) : StudioText.Get("adventures.buff_line", ("id", id), ("category", MapBuffScreen.CategoryName(draft.Category)), ("level", draft.Level), ("file", file));
			bool unsavedChanges = draft != null && draft.Unsaved;
			TextMeshProUGUI said = Ui.Text(words.transform, unsavedChanges ? StudioText.Get("adventures.unsaved", ("line", line)) : line, WordsUi.NoteSize, false, unsavedChanges ? "error" : "muted");
			said.name = "Buff line";
			said.richText = false;
			TextLines.Cap(said, 2);
			ThemedButton open = Ui.Button(row.transform, StudioText.Get("common.open"), () =>
			{
				if (draft != null)
				{
					app.Show(new MapBuffScreen(draft));
				}
				else
				{
					MapBuffScreen.Open(app, mod.Root, id, changesGame);
				}
			}, ButtonKind.Primary, 150f);
			open.name = "Open " + id;
			if (!anchored)
			{
				UiAnchors.Register("adventures.open_buff", open);
				anchored = true;
			}
		}
	}
}
