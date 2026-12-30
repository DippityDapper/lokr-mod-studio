using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Art;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The workbench body column's art controls (B4, WorkbenchSession.Art): Moves like (the game view own art is drawn in, picked from the game's heroes and enemies, with what it changes), the pixel-art switch (with a hint when the art looks like pixel art), clean edges, and Frames… (how sheets and loose pictures are cut into animations: ArtFramesDialog).</summary>
	public sealed partial class WorkbenchPage
	{
		/// <summary>Under its own art's size and detail: Moves like, the pixel-art switch and its hint, and clean edges.</summary>
		private void ArtControls(RectTransform content)
		{
			if (session.CanMoveLike)
			{
				MovesLikeRow(content);
			}
			UiAnchors.Register("workbench.art.pixel_art", WorkbenchUi.Check(content, StudioText.Get("workbench.art.pixel_art"), session.PixelArt, on =>
			{
				if (session.SetPixelArt(on))
				{
					ShowCaption(on ? StudioText.Get("workbench.caption.pixel_art_on") : StudioText.Get("workbench.caption.pixel_art_off"));
				}
			}, "Pixel art"));
			if (session.LooksPixelArt)
			{
				Ui.Text(content, StudioText.Get("workbench.art.looks_pixel_art"), WorkbenchUi.NoteSize, false, "muted").gameObject.name = "Looks like pixel art";
			}
			UiAnchors.Register("workbench.art.clean_edges", WorkbenchUi.Check(content, StudioText.Get("workbench.art.clean_edges"), session.CleanEdges, on =>
			{
				if (session.SetCleanEdges(on))
				{
					ShowCaption(on ? StudioText.Get("workbench.caption.clean_edges_on") : StudioText.Get("workbench.caption.clean_edges_off"));
				}
			}, "Clean edges"));
			Ui.Text(content, StudioText.Get("workbench.art.clean_edges_hint"), 16f, false, "muted").gameObject.name = "Clean edges hint";
		}

		/// <summary>Frames… (ArtFramesDialog) when its own art holds pictures a sheet or poses can be read from, shown whether or not the art could be used (it is often the fix), with how the art is read now, or that its pictures look like a pack of named poses.</summary>
		private void ArtFramesRow(RectTransform content)
		{
			if (!ArtFramesDialog.Offers(session))
			{
				return;
			}
			if (ArtFramesDialog.LooksLikePoses(session))
			{
				Ui.Text(content, StudioText.Get("workbench.art.looks_like_poses"), WorkbenchUi.NoteSize, false, "text").gameObject.name = "Looks like poses";
			}
			else if (ArtFramesDialog.LooksLikeSheet(session))
			{
				Ui.Text(content, StudioText.Get("workbench.art.looks_like_sheet"), WorkbenchUi.NoteSize, false, "text").gameObject.name = "Looks like a sheet";
			}
			ThemedButton frames = UiAnchors.Register("workbench.art.frames", WorkbenchUi.Small(content, StudioText.Get("workbench.art.frames"), () => app.ShowDialog(new ArtFramesDialog(session, ShowCaption)), ButtonKind.Plain, 120f, 36f));
			frames.name = "Frames from the art";
			WorkbenchUi.WrapWithin(frames, BodyRoom);
			string how = ArtFramesDialog.HowRead(session);
			if (how != null)
			{
				Ui.Text(content, how, 16f, false, "muted").gameObject.name = "How the art is read";
			}
		}

		/// <summary>Moves like: the game unit whose view own art is drawn in (a click picks another of the game's heroes and enemies), what that decides, and a warning when that view plays animations own art can't have.</summary>
		private void MovesLikeRow(RectTransform content)
		{
			HorizontalLayoutGroup row = Ui.Row(content, 8f, null, "Moves like");
			TextMeshProUGUI word = Ui.Text(row.transform, StudioText.Get("workbench.moves_like.label"), WorkbenchUi.RowSize, true, "text", TextAlignmentOptions.MidlineLeft);
			word.enableWordWrapping = false;
			Ui.Size(word).minWidth = word.preferredWidth;
			ThemedButton pick = UiAnchors.Register("workbench.moves_like", WorkbenchUi.Small(row.transform, MovesLikeName() ?? StudioText.Get("workbench.moves_like.unknown"), PickMovesLike, ButtonKind.Plain, 120f, 40f));
			pick.name = "Pick moves like";
			Ui.Space(row.transform);
			float beside = BodyRoom - word.preferredWidth - row.spacing;
			if (beside < DetailLeast)
			{
				HorizontalLayoutGroup under = Ui.Row(content, 8f, null, "Moves like choice");
				pick.transform.SetParent(under.transform, false);
				Ui.Space(under.transform);
				beside = BodyRoom;
			}
			WorkbenchUi.WrapWithin(pick, beside);
			Ui.Text(content, StudioText.Get("workbench.moves_like.means"), 16f, false, "muted").gameObject.name = "Moves like means";
			if (!session.MovesLikeFits)
			{
				Ui.Text(content, StudioText.Get("workbench.moves_like.misfit"), WorkbenchUi.NoteSize, false, "error").gameObject.name = "Moves like misfit";
			}
		}

		/// <summary>The name of the game unit whose view own art is drawn in (a hero first), or null when no game unit has it.</summary>
		private string MovesLikeName()
		{
			string model = session.MovesLikeView;
			if (string.IsNullOrEmpty(model) || session.Content == null)
			{
				return null;
			}
			CatalogueUnit unit = session.Content.Catalogue.Units.Where(u => u.model == model && u.mod == null && !WorkbenchPreview.IsPreview(u.id)).OrderBy(u => u.hero ? 0 : 1).ThenBy(u => u.id, StringComparer.Ordinal).FirstOrDefault();
			return unit == null ? null : session.Content.Catalogue.Text(unit.nameKey) ?? unit.id;
		}

		/// <summary>Picks the game unit own art moves like, from the game's heroes and enemies (each body once), saying what was picked and when its view doesn't fit own art.</summary>
		private void PickMovesLike()
		{
			if (session.Content == null)
			{
				return;
			}
			app.ShowDialog(new CataloguePicker(StudioText.Get("workbench.moves_like.title"), StudioText.Get("workbench.moves_like.intro"), CataloguePicker.Units(session.Content, session.Source, true, true), item =>
			{
				string why = session.SetMovesLike(item.Id);
				if (why != null)
				{
					ShowCaption(StudioText.Sentence(why));
					return;
				}
				ShowCaption(session.MovesLikeFits ? StudioText.Get("workbench.caption.moves_like", ("unit", item.Name)) : StudioText.Get("workbench.caption.moves_like_misfit", ("unit", item.Name)));
			}));
		}
	}
}
