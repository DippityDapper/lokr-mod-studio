using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Choosing the folder the program keeps mods in: the folders it suggests (ModsFolders.Suggestions: the one used last, the games' own, a new one in Documents), or another typed or picked with Browse (FilePicker) below them; the choice is remembered (StudioSettings) and its mods shown. Reached from the mods page (Change folder), Cancel goes back to the mods without changing anything; a folder that can't be used says why under its own card, in the program's words.</summary>
	public sealed class FolderPage : StudioPage
	{
		private readonly string back;

		/// <summary>The folder page; back names the mods folder shown before it (Cancel goes back to its mods), none on the first run.</summary>
		public FolderPage(string back = null)
		{
			this.back = back;
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("folder.title");

		/// <summary>Its lines keep a width they read well at in a large window (StudioApp.ReadingWidth).</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>Lays out the heading (with Cancel when there are mods to go back to), a card for each suggested folder (what it is, its path, whether it's made on use, and Use), and a card for another folder typed or picked; each card says under it why its folder can't be used.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			VerticalLayoutGroup column = Ui.Column(page, 16f);
			Ui.Stretch((RectTransform)column.transform);
			HorizontalLayoutGroup head = Ui.Row(column.transform, 16f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			Ui.Size(Ui.Text(head.transform, StudioText.Get("folder.heading"), 40f, true, "onBackground"), flexibleWidth: 1f);
			string backTo = back;
			if (!string.IsNullOrEmpty(backTo) && Directory.Exists(backTo))
			{
				Ui.Button(head.transform, StudioText.Get("common.cancel"), () => app.Show(new ModsPage(backTo)), ButtonKind.Plain).name = "Cancel";
			}
			Ui.Text(column.transform, StudioText.Get("folder.intro"), Ui.BodySize, false, "onBackgroundMuted");
			ScrollRect list = UiAnchors.Register("folder.choices", Ui.List(column.transform, out RectTransform content));
			list.viewport.pivot = new Vector2(0f, 1f);
			Ui.Size(list, flexibleHeight: 1f);
			foreach (ModsFolderChoice choice in ModsFolders.Suggestions())
			{
				VerticalLayoutGroup card = Ui.Card(content);
				HorizontalLayoutGroup row = Ui.Row(card.transform, 16f);
				VerticalLayoutGroup about = Ui.Column(row.transform, 4f);
				Ui.Size(about, flexibleWidth: 1f);
				Ui.Text(about.transform, StudioText.Sentence(choice.What), Ui.BodySize, false, "text");
				TextLines.Cap(Ui.Text(about.transform, choice.Folder, 20f, false, "muted"), 2);
				if (!choice.Exists)
				{
					Ui.Text(about.transform, StudioText.Get("folder.not_made_yet", ("use", StudioText.Get("common.use"))), 20f, false, "muted");
				}
				TextMeshProUGUI said = Problem(card.transform);
				string folder = choice.Folder;
				Ui.Button(row.transform, StudioText.Get("common.use"), () => Use(app, folder, said), ButtonKind.Primary, 140f);
			}
			VerticalLayoutGroup other = Ui.Card(content, null, 10f);
			other.name = "Another folder";
			Ui.Text(other.transform, StudioText.Get("folder.another"), 22f, true, "text");
			HorizontalLayoutGroup typed = Ui.Row(other.transform, 16f);
			TextMeshProUGUI problem = null;
			string typedFolder = "";
			TMP_InputField field = Ui.TextField(typed.transform, StudioText.Get("folder.path_hint"), "", text =>
			{
				typedFolder = text.Trim();
				if (problem != null)
				{
					problem.gameObject.SetActive(false);
				}
			});
			FilePicker.Browse(typed.transform, app, () => FileUse.ModsFolder(typedFolder.Length > 0 ? typedFolder : StudioSettings.ModsFolder, FilePicker.Documents()), path =>
			{
				if (field != null)
				{
					field.text = path;
					Use(app, path, problem);
				}
			});
			TypedFirst.Needs(Ui.Button(typed.transform, StudioText.Get("common.use"), () => Use(app, typedFolder, problem), ButtonKind.Primary, 140f), field, StudioText.Get("folder.type_first"));
			problem = Problem(other.transform);
		}

		/// <summary>A card's line saying why its folder can't be used, hidden until it is.</summary>
		private static TextMeshProUGUI Problem(Transform card)
		{
			TextMeshProUGUI said = Ui.Text(card, "", 20f, false, "error");
			said.name = "Problem";
			said.gameObject.SetActive(false);
			return said;
		}

		/// <summary>Uses a folder (made when missing) and shows its mods, or says on its card's problem line why it can't.</summary>
		private static void Use(StudioApp app, string folder, TextMeshProUGUI problem)
		{
			folder = FilePaths.Typed(folder);
			string why = string.IsNullOrWhiteSpace(folder) ? StudioText.Get("folder.type_first") : ModsFolders.Problem(folder);
			if (why == null)
			{
				why = Make(folder);
			}
			if (why != null)
			{
				if (problem != null)
				{
					problem.text = StudioText.Sentence(why);
					problem.gameObject.SetActive(true);
				}
				return;
			}
			StudioSettings.ModsFolder = Path.GetFullPath(folder);
			app.Show(new ModsPage(StudioSettings.ModsFolder));
		}

		/// <summary>Makes a folder (and the folders it is in) when it isn't there yet: null when it is there now, else why not in the program's words (the folder it can't make folders in, a file in the way), the system's own words only logged.</summary>
		public static string Make(string folder)
		{
			try
			{
				Directory.CreateDirectory(folder);
				return null;
			}
			catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException || exception is System.Security.SecurityException)
			{
				Debug.LogWarning("STUDIO_FOLDER " + folder + " couldn't be made: " + exception.Message);
				string reached = FilePaths.Full(folder);
				while (reached != null && !Directory.Exists(reached))
				{
					if (File.Exists(reached))
					{
						return StudioText.Get("folder.cant_make_file", ("name", FilePaths.Name(reached)), ("folder", FilePaths.Parent(reached) ?? reached));
					}
					reached = FilePaths.Parent(reached);
				}
				if (reached == null)
				{
					return StudioText.Get("folder.cant_make", ("why", StudioText.Get("folder.why.no_drive")));
				}
				return exception is UnauthorizedAccessException || exception is System.Security.SecurityException ? StudioText.Get("folder.cant_make_in", ("folder", reached)) : StudioText.Get("folder.cant_make", ("why", StudioText.Get("folder.why.not_writable", ("folder", reached))));
			}
		}
	}
}
