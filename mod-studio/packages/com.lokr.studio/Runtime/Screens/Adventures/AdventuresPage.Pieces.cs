using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Adventures;
using Lokr.Studio.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	public sealed partial class AdventuresPage
	{
		/// <summary>The mod's spawnable pieces (assets/scenario/&lt;Name&gt;/piece.json, which quests and fights spawn by name): each opened on the piece screen, one with changes not saved saying so, and New piece….</summary>
		private void Pieces(RectTransform column)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f);
			card.name = "Pieces";
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, "Pieces heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(top.transform, StudioText.Get("adventures.pieces"), 26f, true);
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("adventures.new_piece", Ui.Button(top.transform, StudioText.Get("adventures.new_piece"), () => app.ShowDialog(new NewPieceDialog(mod.Root)), ButtonKind.Primary)).name = "New piece";
			Ui.Text(card.transform, StudioText.Get("adventures.pieces_text"), WordsUi.TextSize, false, "muted");
			List<ModContentFile> files = PieceFiles.Of(mod.Root);
			List<PieceDraft> unsavedNew = PieceScreen.KeptOf(mod.Root).Where(d => d.IsNew && !files.Any(f => f.Id == d.Id)).ToList();
			if (files.Count == 0 && unsavedNew.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.no_pieces"), WordsUi.TextSize, false, "text").name = "No pieces";
			}
			foreach (string id in unsavedNew.Select(d => d.Id).Concat(files.Select(f => f.Id)))
			{
				string path = files.FirstOrDefault(f => f.Id == id)?.Path;
				PieceDraft keptDraft = PieceScreen.Kept(mod.Root, id);
				VerticalLayoutGroup box = WordsUi.Card(card.transform, "Pieces " + id);
				HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Row");
				row.childAlignment = TextAnchor.MiddleLeft;
				VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				Ui.Text(words.transform, id, WordsUi.TextSize + 2f, true, "text").richText = false;
				string line = path == null ? StudioText.Get("adventures.piece_new") : Relative(path);
				bool unsaved = keptDraft != null && keptDraft.Unsaved;
				TextMeshProUGUI said = Ui.Text(words.transform, unsaved ? StudioText.Get("adventures.unsaved", ("line", line)) : line, WordsUi.NoteSize, false, unsaved ? "error" : "muted");
				said.richText = false;
				said.name = "Piece line";
				Ui.Button(row.transform, StudioText.Get("common.open"), () =>
				{
					if (keptDraft != null)
					{
						app.Show(new PieceScreen(keptDraft));
					}
					else
					{
						PieceScreen.Open(app, mod.Root, id);
					}
				}, ButtonKind.Primary, 150f).name = "Open piece " + id;
			}
		}
	}
}
