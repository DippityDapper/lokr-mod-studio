using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The mods in the folder the program keeps them in (StudioMods.In): a card for each with its name, id, version, characters and any problem, and Open; New mod, Import older mods (ImportPage) and Change folder above them, and under those the line telling of a newer release when there is one (UpdateNoticeCard); under them what to do next (open a mod, the tutorials, the folder on the computer), so a short list doesn't leave an empty page.</summary>
	public sealed class ModsPage : StudioPage
	{
		private readonly string folder;

		/// <summary>The page of the mods in a folder.</summary>
		public ModsPage(string folder)
		{
			this.folder = folder;
		}

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("mods.title");

		/// <summary>Its lines keep a width they read well at in a large window (StudioApp.ReadingWidth).</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>Lays out the heading with the folder and its buttons, then the mods as cards, or a card saying there are none yet.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			VerticalLayoutGroup column = Ui.Column(page, 18f);
			Ui.Stretch((RectTransform)column.transform);
			HorizontalLayoutGroup head = Ui.Row(column.transform, 16f);
			head.childAlignment = TextAnchor.UpperLeft;
			VerticalLayoutGroup words = Ui.Column(head.transform, 4f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, StudioText.Get("mods.heading"), 40f, true, "onBackground");
			TextMeshProUGUI where = Ui.Text(words.transform, folder, Ui.BodySize, false, "onBackgroundMuted");
			TextLines.Cap(where, 2);
			UiAnchors.Register("mods.folder", where);
			UiAnchors.Register("mods.change_folder", Ui.Button(head.transform, StudioText.Get("mods.change_folder"), () => app.Show(new FolderPage(folder)), ButtonKind.Plain));
			UiAnchors.Register("mods.import", Ui.Button(head.transform, StudioText.Get("import.button"), () => app.Show(new ImportPage(folder)), ButtonKind.Plain)).name = "Import older mods";
			UiAnchors.Register("mods.new_mod", Ui.Button(head.transform, StudioText.Get("mods.new_mod"), () => app.ShowDialog(new NewModDialog(folder)), ButtonKind.Primary));
			UpdateNoticeCard.Add(column.transform);
			List<StudioMod> mods = StudioMods.In(folder);
			if (mods.Count == 0)
			{
				VerticalLayoutGroup empty = Ui.Card(column.transform, null, 10f);
				Ui.Text(empty.transform, StudioText.Get("mods.none_heading"), 28f, true);
				Ui.Text(empty.transform, StudioText.Get("mods.none_text"), Ui.BodySize, false, "muted");
				HorizontalLayoutGroup act = Ui.Row(empty.transform, 12f);
				Ui.Button(act.transform, StudioText.Get("mods.new_mod"), () => app.ShowDialog(new NewModDialog(folder)), ButtonKind.Primary);
				Ui.Button(act.transform, StudioText.Get("import.button"), () => app.Show(new ImportPage(folder)), ButtonKind.Plain).name = "Import older mods";
				Ui.Space(act.transform);
				return;
			}
			ScrollRect list = UiAnchors.Register("mods.list", Ui.List(column.transform, out RectTransform content));
			list.viewport.pivot = new Vector2(0f, 1f);
			Ui.Size(list, flexibleHeight: 1f);
			foreach (StudioMod mod in mods)
			{
				VerticalLayoutGroup card = Ui.Card(content);
				HorizontalLayoutGroup row = Ui.Row(card.transform, 16f);
				VerticalLayoutGroup about = Ui.Column(row.transform, 4f);
				Ui.Size(about, flexibleWidth: 1f);
				TextMeshProUGUI name = Ui.Text(about.transform, mod.Name, 26f, true);
				name.name = "Mod name";
				TextLines.Cap(name, 2);
				TextLines.Cap(Ui.Text(about.transform, StudioText.Get("mods.details", ("id", mod.Id), ("version", StudioText.Get("common.version", ("version", mod.Version))), ("characters", Characters(mod.Characters.Count))), Ui.BodySize, false, "muted"), 2);
				if (mod.Problem != null)
				{
					Ui.Text(about.transform, StudioText.Sentence(mod.Problem), Ui.BodySize, false, "error");
				}
				StudioMod opened = mod;
				UiAnchors.Register("mods.open", Ui.Button(row.transform, StudioText.Get("common.open"), () => app.Show(new ModPage(opened)), ButtonKind.Primary, 150f));
			}
			Next(content, app);
		}

		/// <summary>Under the mods, what to do next: open one, the tutorials, and the folder on the computer.</summary>
		private void Next(RectTransform content, StudioApp app)
		{
			VerticalLayoutGroup card = Ui.Card(content, null, 10f);
			card.gameObject.name = "What next";
			Ui.Text(card.transform, StudioText.Get("mods.next.heading"), 26f, true);
			Ui.Text(card.transform, StudioText.Get("mods.next.open"), Ui.BodySize, false, "muted");
			HorizontalLayoutGroup tutorials = Ui.Row(card.transform, 16f, null, "Next tutorials");
			Ui.Size(Ui.Text(tutorials.transform, StudioText.Get("mods.next.tutorials"), Ui.BodySize, false, "muted", TextAlignmentOptions.MidlineLeft), flexibleWidth: 1f);
			Ui.Button(tutorials.transform, StudioText.Get("tutorials.button"), () => app.ShowDialog(new TutorialsDialog()), ButtonKind.Plain, 220f);
			HorizontalLayoutGroup shown = Ui.Row(card.transform, 16f, null, "Next folder");
			Ui.Size(Ui.Text(shown.transform, StudioText.Get("mods.next.folder"), Ui.BodySize, false, "muted", TextAlignmentOptions.MidlineLeft), flexibleWidth: 1f);
			Ui.Button(shown.transform, StudioText.Get("workbench.art.show_folder"), () => Lokr.Studio.Art.ArtPrograms.Reveal(folder), ButtonKind.Plain, 220f).name = "Show mods folder";
		}

		/// <summary>How many characters, in words in the language in use.</summary>
		public static string Characters(int count)
		{
			return StudioText.Plural("mods.characters", count);
		}
	}
}
