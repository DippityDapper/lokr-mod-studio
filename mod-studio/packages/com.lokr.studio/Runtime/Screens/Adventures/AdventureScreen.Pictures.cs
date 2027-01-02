using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Adventures;
using Lokr.Studio.Art;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The adventure screen's Pictures card (Where it starts and ends): the brief's picture and the save slot's, each with what it is, the size the game draws it at, a preview in that shape (a brief picture that falls in keeping its own shape, as the game's brief keeps it), and what the game shows without one (the game's order, AdventurePictures); a picture read from a PNG, Aseprite, Krita or Photoshop file (its first frame) and written into the mod on Save.</summary>
	public sealed partial class AdventureScreen
	{
		/// <summary>The widest a picture's preview is drawn on the card.</summary>
		public const float PreviewWidth = 180f;

		/// <summary>The tallest a picture's preview is drawn on the card.</summary>
		public const float PreviewHeight = 110f;

		private void PicturesCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Pictures");
			UiAnchors.Register("adventure.pictures", card);
			WordsUi.Heading(card.transform, StudioText.Get("adventure.pictures"));
			WordsUi.Note(card.transform, StudioText.Get("adventure.pictures.note"));
			foreach (AdventurePicture which in new[] { AdventurePicture.Brief, AdventurePicture.Slot })
			{
				PictureRow(card.transform, which);
			}
		}

		private void PictureRow(Transform parent, AdventurePicture which)
		{
			AdventurePicture picture = which;
			HorizontalLayoutGroup row = Ui.Row(parent, 12f, null, "Picture " + which);
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandWidth = false;
			(int width, int height) size = AdventureDraft.GameSize(which);
			float scale = Mathf.Min(PreviewWidth / size.width, PreviewHeight / size.height);
			Image back = Ui.Fill(row.transform, "shade", 1f, "Preview " + which);
			back.color = StudioStage.Background;
			LayoutElement box = Ui.Size(back, size.width * scale, size.height * scale);
			box.minWidth = size.width * scale;
			box.minHeight = size.height * scale;
			RawImage shown = new GameObject("Picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
			shown.transform.SetParent(back.transform, false);
			Ui.Stretch(shown.rectTransform);
			shown.raycastTarget = false;
			(Texture texture, Rect part, bool own) = PictureShown(which);
			shown.texture = texture;
			shown.uvRect = part;
			shown.color = texture == null ? new Color(1f, 1f, 1f, 0f) : own ? Color.white : new Color(1f, 1f, 1f, 0.55f);
			if (texture != null && !own && which == AdventurePicture.Brief)
			{
				AspectRatioFitter keep = shown.gameObject.AddComponent<AspectRatioFitter>();
				keep.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
				keep.aspectRatio = texture.width * part.width / Mathf.Max(1f, texture.height * part.height);
			}
			VerticalLayoutGroup about = Ui.Column(row.transform, 4f, null, "About");
			Ui.Size(about, flexibleWidth: 1f).minWidth = 0f;
			string label = Label(which);
			string width = size.width.ToString(System.Globalization.CultureInfo.InvariantCulture);
			string height = size.height.ToString(System.Globalization.CultureInfo.InvariantCulture);
			Ui.Text(about.transform, label, WordsUi.TextSize, true, "text").name = "Label";
			WordsUi.Note(about.transform, which == AdventurePicture.Brief ? StudioText.Get("adventure.picture.brief_what", ("width", width), ("height", height)) : StudioText.Get("adventure.picture.slot_what", ("width", width), ("height", height))).name = "What it is";
			TextMeshProUGUI state = Ui.Text(about.transform, PictureWords(which), WordsUi.NoteSize, true, "muted");
			state.name = "Picture state";
			FlowLayout buttons = WordsUi.Chips(about.transform, "Picture buttons");
			ThemedButton pick = WorkbenchUi.Small(buttons.transform, StudioText.Get("adventure.picture.pick"), () => PickAdventurePicture(picture), ButtonKind.Plain, 110f, 40f);
			pick.name = "Pick " + which;
			if (which == AdventurePicture.Brief)
			{
				UiAnchors.Register("adventure.picture.brief", pick);
			}
			else
			{
				UiAnchors.Register("adventure.picture.slot", pick);
			}
			if (draft.HasPicture(which))
			{
				WorkbenchUi.Small(buttons.transform, StudioText.Get("adventure.picture.clear"), () =>
				{
					if (draft.ClearPicture(picture))
					{
						Say(StudioText.Get("adventure.said.picture_cleared", ("picture", label)));
					}
					FillBody();
				}, ButtonKind.Plain, 120f, 40f).name = "Clear " + which;
			}
		}

		/// <summary>What one of the adventure's pictures is now, in words: its own (read this session, or its file in the mod), else what the game shows instead.</summary>
		public string PictureWords(AdventurePicture which)
		{
			string name = draft.PictureName(which);
			if (draft.PendingPicture(name) != null)
			{
				return StudioText.Get("adventure.picture.read", ("name", name));
			}
			string file = draft.PictureFile(which);
			if (file != null)
			{
				return StudioText.Get("adventure.picture.own", ("file", Relative(file)));
			}
			return which == AdventurePicture.Brief ? StudioText.Get("adventure.picture.none_brief", ("shown", FallbackWords(which))) : StudioText.Get("adventure.picture.none_slot", ("shown", FallbackWords(which)));
		}

		/// <summary>The image the game shows for one of the adventure's pictures when it has none of its own (the first of the game's order after its own that is there), or null for none (a plain stand-in).</summary>
		public string Fallback(AdventurePicture which)
		{
			return draft.PictureNames(which, Checks.Atlases).Skip(1).FirstOrDefault(name => Checks.ImageExists(draft, name));
		}

		/// <summary>Gives the adventure one of its pictures from a file of the modder's (PNG, Aseprite, Krita or Photoshop: its first frame, flattened), or says why the file can't be one; whether it was given.</summary>
		public bool UseAdventurePicture(AdventurePicture which, string path)
		{
			ArtImage image = ArtIcon.FirstFrame(path, out string why);
			string file = Path.GetFileName(path ?? "");
			if (image == null)
			{
				string words = why == "missing" ? StudioText.Get("atlas.picture.missing", ("file", file)) : why == "not_art" ? StudioText.Get("atlas.picture.not_art", ("file", file)) : why == "empty" ? StudioText.Get("atlas.picture.empty", ("file", file)) : StudioText.Get("atlas.picture.unreadable", ("file", file));
				Say(words, true);
				return false;
			}
			draft.SetPicture(which, image);
			(int width, int height) size = AdventureDraft.GameSize(which);
			string label = Label(which);
			string width = size.width.ToString(System.Globalization.CultureInfo.InvariantCulture);
			string height = size.height.ToString(System.Globalization.CultureInfo.InvariantCulture);
			bool shape = Mathf.Abs((float)image.Width / image.Height - (float)size.width / size.height) <= 0.02f * size.width / size.height;
			Say(shape ? StudioText.Get("adventure.said.picture", ("picture", label), ("file", file)) : StudioText.Get("adventure.said.picture_stretched", ("picture", label), ("file", file), ("width", width), ("height", height)));
			StudioEvents.Raise("adventure.picture_given", ("adventure", draft.Id), ("picture", which == AdventurePicture.Brief ? "brief" : "slot"));
			FillBody();
			return true;
		}

		/// <summary>One of the adventure's pictures' name in words.</summary>
		public static string Label(AdventurePicture which)
		{
			return which == AdventurePicture.Brief ? StudioText.Get("adventure.picture.brief") : StudioText.Get("adventure.picture.slot");
		}

		private void PickAdventurePicture(AdventurePicture which)
		{
			FilePicker.Pick(app, FileUse.ArtPicture(draft.ModRoot, null), path => UseAdventurePicture(which, path));
		}

		private string FallbackWords(AdventurePicture which)
		{
			string shown = Fallback(which);
			AtlasConfig.Polaroid polaroid = Checks.Atlases?.atlases.SelectMany(a => a.polaroids).FirstOrDefault(p => p.id == draft.Id);
			if (shown == null)
			{
				return StudioText.Get("adventure.picture.shown_plain");
			}
			if (polaroid != null && shown == polaroid.art)
			{
				return StudioText.Get("adventure.picture.shown_polaroid", ("name", shown));
			}
			string prefix = which == AdventurePicture.Brief ? AdventurePictures.BriefPrefix : AdventurePictures.SlotPrefix;
			string look = shown.StartsWith(prefix, System.StringComparison.Ordinal) ? shown.Substring(prefix.Length) : null;
			if (look != null && AtlasConfig.Looks.Contains(look))
			{
				return StudioText.Get("adventure.picture.shown_look", ("look", AtlasScreen.LookName(look)));
			}
			return StudioText.Get("adventure.picture.shown_image", ("name", shown));
		}

		/// <summary>The mod's file of a picture the game shows by name (a still's, an animated picture's first frame, as the game shows one where only one can show), or null.</summary>
		private string FirstFrameFile(string name)
		{
			try
			{
				ModPictureFrames.Picture picture = AtlasConfig.Picture(draft.ModRoot, name);
				return picture != null && picture.files.Count > 0 ? picture.files[0] : null;
			}
			catch (System.Exception exception) when (exception is System.FormatException || exception is IOException || exception is System.UnauthorizedAccessException)
			{
				return AtlasFiles.PictureFile(draft.ModRoot, name);
			}
		}

		private (Texture texture, Rect part, bool own) PictureShown(AdventurePicture which)
		{
			Rect whole = new Rect(0f, 0f, 1f, 1f);
			string name = draft.PictureName(which);
			ArtImage read = draft.PendingPicture(name);
			if (read != null)
			{
				return (PictureTextures.Of(read, name), whole, true);
			}
			string file = draft.PictureFile(which);
			if (file != null)
			{
				return (PictureTextures.File(file), whole, true);
			}
			string shown = Fallback(which);
			if (shown == null)
			{
				return (null, whole, false);
			}
			string modFile = FirstFrameFile(shown);
			if (modFile != null)
			{
				return (PictureTextures.File(modFile), whole, false);
			}
			(Texture texture, Rect part) game = PictureTextures.Game(shown);
			return (game.texture, game.part, false);
		}
	}
}
