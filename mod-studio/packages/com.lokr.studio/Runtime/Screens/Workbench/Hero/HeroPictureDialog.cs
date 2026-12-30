using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Art;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Picking a picture for one of a hero's places: a PNG, or an Aseprite, Krita or Photoshop file (its first frame), typed or pasted, picked with Browse, or one of the pictures found in the mod's source folder; Use reads it (saying why when it can't) and frames it into the place, written into the mod at the place's size when saved.</summary>
	public sealed class HeroPictureDialog : StudioPage
	{
		private readonly WorkbenchSession session;

		private readonly PortraitPlace place;

		private readonly Action<string> used;

		private string typed;

		/// <summary>The dialog for a place, used called with the file picked.</summary>
		public HeroPictureDialog(WorkbenchSession session, PortraitPlace place, Action<string> used)
		{
			this.session = session;
			this.place = place;
			this.used = used;
			PortraitSlot? slot = CharacterPortraits.Slot(place);
			typed = slot.HasValue && session.Draft.Portraits.TryGetValue(slot.Value, out string picture) ? CharacterPortraits.Full(session.Draft, picture) : "";
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("hero.picture.title", ("place", HeroWords.Place(place)));

		/// <summary>Lays out the explanation, the path field with Browse and Use, the pictures found, and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, StudioText.Get("hero.picture.title", ("place", HeroWords.Place(place))), 32f, true);
			Ui.Text(panel, StudioText.Get("hero.picture.text", ("size", HeroWords.Size(place))), WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup row = Ui.Row(panel, 12f);
			TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("hero.picture.hint"), typed, text => typed = text);
			TextMeshProUGUI problem = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "error");
			FilePicker.Browse(row.transform, app, () => FileUse.ArtPicture(session.ModRoot, typed), path =>
			{
				if (field != null)
				{
					field.text = path;
					Use(app, path, problem);
				}
			});
			TypedFirst.Needs(Ui.Button(row.transform, StudioText.Get("common.use"), () => Use(app, typed, problem), ButtonKind.Primary, 140f), field, StudioText.Sentence(StudioText.Get("hero.picture.type_first")));
			List<string> found = Found(session.ModRoot);
			if (found.Count > 0)
			{
				Ui.Text(panel, StudioText.Get("hero.picture.found"), 22f, true, "text");
				foreach (string path in found.Take(5))
				{
					HorizontalLayoutGroup suggestion = Ui.Row(panel, 12f);
					TextMeshProUGUI name = Ui.Text(suggestion.transform, CharacterFiles.Relative(session.ModRoot, path) ?? path, WorkbenchUi.NoteSize, false, "text", TextAlignmentOptions.MidlineLeft);
					name.overflowMode = TextOverflowModes.Ellipsis;
					name.enableWordWrapping = false;
					Ui.Size(name, flexibleWidth: 1f).minWidth = 0f;
					string chosen = path;
					Ui.Button(suggestion.transform, StudioText.Get("common.use"), () => Use(app, chosen, problem), ButtonKind.Plain, 120f);
				}
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		/// <summary>Reads the file typed and frames it into the place, or says why it can't.</summary>
		private void Use(StudioApp app, string path, TextMeshProUGUI problem)
		{
			string why = Problem(path, session.ModRoot);
			if (why != null)
			{
				problem.text = StudioText.Sentence(why);
				return;
			}
			app.CloseDialog();
			used?.Invoke(FilePaths.Typed(path, session.ModRoot));
		}

		/// <summary>Why a path can't be a place's picture (nothing typed, not there, not a picture the program reads), or null.</summary>
		public static string Problem(string path, string modRoot = null)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return StudioText.Get("hero.picture.type_first");
			}
			string full;
			try
			{
				full = FilePaths.Typed(path, modRoot);
			}
			catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException || exception is PathTooLongException)
			{
				return exception.Message;
			}
			if (!File.Exists(full))
			{
				return StudioText.Get("hero.picture.not_found", ("path", full));
			}
			return ArtPortraits.Load(full, out string _) == null ? StudioText.Get("hero.picture.not_a_picture", ("path", full)) : null;
		}

		/// <summary>Pictures in the mod's source folder (where the game never reads): PNG, Aseprite, Krita and Photoshop files, nearest first.</summary>
		public static List<string> Found(string modRoot)
		{
			string source = Path.Combine(modRoot, ModFolders.Source);
			List<string> found = new List<string>();
			if (!Directory.Exists(source))
			{
				return found;
			}
			try
			{
				foreach (string path in Directory.GetFiles(source, "*", SearchOption.AllDirectories).Where(ArtSources.IsArt).Where(p => !p.Contains(Path.DirectorySeparatorChar + "studio" + Path.DirectorySeparatorChar)).OrderBy(p => p.Count(c => c == Path.DirectorySeparatorChar)).ThenBy(p => p, StringComparer.Ordinal))
				{
					found.Add(path);
				}
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
			{
			}
			return found;
		}
	}
}
