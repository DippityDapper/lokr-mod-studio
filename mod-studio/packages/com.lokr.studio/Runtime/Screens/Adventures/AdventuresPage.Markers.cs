using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Adventures;
using Lokr.Studio.Comics;
using Lokr.Studio.Drafts;
using Lokr.Studio.Markers;
using Lokr.Studio.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	public sealed partial class AdventuresPage
	{
		/// <summary>The side of a marker's or a comic's picture on its card, in canvas units.</summary>
		public const float ThingPictureSide = 56f;

		/// <summary>The mod's node markers (assets/scenario/&lt;Name&gt;/marker.json, which a quest's "visual" names): each with its default state's picture and its states, opened on the marker screen, one with changes not saved saying so; New marker….</summary>
		private void MarkerCards(RectTransform column)
		{
			VerticalLayoutGroup card = Heading(column, "Markers", StudioText.Get("adventures.markers"), StudioText.Get("adventures.markers_text"));
			UiAnchors.Register("adventures.new_marker", Ui.Button(card.transform.GetChild(0), StudioText.Get("adventures.new_marker"), () => app.ShowDialog(new NewMarkerDialog(mod.Root)), ButtonKind.Primary)).name = "New marker";
			List<ModContentFile> files = ScenarioFiles.Of(mod.Root, ModMarkers.File);
			List<string> ids = MarkerScreen.KeptOf(mod.Root).Where(d => d.IsNew && !files.Any(f => f.Id == d.Id)).Select(d => d.Id).Concat(files.Select(f => f.Id)).ToList();
			if (ids.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No markers";
			}
			bool anchored = false;
			foreach (string id in ids)
			{
				string path = files.FirstOrDefault(f => f.Id == id)?.Path;
				MarkerDraft draft = MarkerScreen.Kept(mod.Root, id) ?? OpenOrNull(() => MarkerDraft.Open(mod.Root, id));
				string line = draft == null ? StudioText.Get("adventures.thing_unread") : StudioText.Get("adventures.marker_line", ("states", StudioText.List(draft.States.Select(s => MarkerScreen.StateName(s.name)).ToList())), ("file", path == null ? StudioText.Get("adventures.piece_new") : Relative(path)));
				ThemedButton open = ThingCard(card.transform, "Marker " + id, id, ContentPickers.MarkerPicture(mod.Root, id), line, draft != null && draft.Unsaved, () =>
				{
					if (draft != null)
					{
						app.Show(new MarkerScreen(draft));
					}
					else
					{
						MarkerScreen.Open(app, mod.Root, id);
					}
				});
				open.name = "Open marker " + id;
				if (!anchored)
				{
					UiAnchors.Register("adventures.open_marker", open);
					anchored = true;
				}
			}
		}

		/// <summary>The mod's comics (assets/scenario/&lt;Name&gt;/comic.json, which a quest's comic step shows): each with its first page and how many pages, opened on the comic screen; New comic….</summary>
		private void ComicCards(RectTransform column)
		{
			VerticalLayoutGroup card = Heading(column, "Comics", StudioText.Get("adventures.comics"), StudioText.Get("adventures.comics_text"));
			UiAnchors.Register("adventures.new_comic", Ui.Button(card.transform.GetChild(0), StudioText.Get("adventures.new_comic"), () => app.ShowDialog(new NewComicDialog(mod.Root)), ButtonKind.Primary)).name = "New comic";
			List<ModContentFile> files = ScenarioFiles.Of(mod.Root, ModComics.File);
			List<string> ids = ComicScreen.KeptOf(mod.Root).Where(d => d.IsNew && !files.Any(f => f.Id == d.Id)).Select(d => d.Id).Concat(files.Select(f => f.Id)).ToList();
			if (ids.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("adventures.none"), WordsUi.TextSize, false, "text").name = "No comics";
			}
			bool anchored = false;
			foreach (string id in ids)
			{
				string path = files.FirstOrDefault(f => f.Id == id)?.Path;
				ComicDraft draft = ComicScreen.Kept(mod.Root, id) ?? OpenOrNull(() => ComicDraft.Open(mod.Root, id));
				string line = draft == null ? StudioText.Get("adventures.thing_unread") : StudioText.Plural("adventures.comic_line", draft.Pages.Count, ("file", path == null ? StudioText.Get("adventures.piece_new") : Relative(path)));
				ThemedButton open = ThingCard(card.transform, "Comic " + id, id, ContentPickers.ComicPicture(mod.Root, id), line, draft != null && draft.Unsaved, () =>
				{
					if (draft != null)
					{
						app.Show(new ComicScreen(draft));
					}
					else
					{
						ComicScreen.Open(app, mod.Root, id);
					}
				});
				open.name = "Open comic " + id;
				if (!anchored)
				{
					UiAnchors.Register("adventures.open_comic", open);
					anchored = true;
				}
			}
		}

		private VerticalLayoutGroup Heading(RectTransform column, string name, string heading, string text)
		{
			VerticalLayoutGroup card = Ui.Card(column, Ui.Pad(22, 22, 16, 18), 10f);
			card.name = name;
			HorizontalLayoutGroup top = Ui.Row(card.transform, 12f, null, name + " heading");
			top.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI said = Ui.Text(top.transform, heading, 26f, true);
			Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
			Ui.Text(card.transform, text, WordsUi.TextSize, false, "muted");
			return card;
		}

		private ThemedButton ThingCard(Transform parent, string name, string title, (Texture texture, Rect part)? picture, string line, bool unsaved, Action open)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, name);
			HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Row");
			row.childAlignment = TextAnchor.MiddleLeft;
			if (picture.HasValue)
			{
				QuestScreen.Preview(row.transform, picture.Value, "Picture", ThingPictureSide);
			}
			VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI heading = Ui.Text(words.transform, title, WordsUi.TextSize + 2f, true, "text");
			heading.richText = false;
			TextLines.Cap(heading, 2);
			TextMeshProUGUI said = Ui.Text(words.transform, unsaved ? StudioText.Get("adventures.unsaved", ("line", line)) : line, WordsUi.NoteSize, false, unsaved ? "error" : "muted");
			said.richText = false;
			TextLines.Cap(said, 2);
			return Ui.Button(row.transform, StudioText.Get("common.open"), open, ButtonKind.Primary, 150f);
		}

		private static T OpenOrNull<T>(Func<T> open) where T : class
		{
			try
			{
				return open();
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				Debug.LogWarning("STUDIO_ADVENTURES a card's file couldn't be read: " + exception.Message);
				return null;
			}
		}
	}

	/// <summary>Makes a new comic of a mod's own: its name (its folder's, which a quest's comic step names; a letter, then letters, digits, _ and -; not a folder the mod's scenario has), opened with no pages on the comic screen, not written until saved.</summary>
	public sealed class NewComicDialog : StudioPage
	{
		private readonly string modRoot;

		private string id = "";

		private TextMeshProUGUI problem;

		private ThemedButton make;

		private StudioApp app;

		private bool example;

		private Examples.ExampleMaking making;

		/// <summary>The dialog for a mod.</summary>
		public NewComicDialog(string modRoot)
		{
			this.modRoot = modRoot;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("comic.new.title");

		/// <summary>Whether it is the Example comic (ExampleThings.Comic: two pages, two panels over the second), its usual name typed when none was.</summary>
		public bool Example
		{
			get => example;
			set
			{
				example = value;
				if (value && id.Length == 0)
				{
					Type(Examples.ExampleThings.FreeScenarioName(modRoot, StudioText.Get("examples.comic.name")));
				}
			}
		}

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>Lays out the heading, the name, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("comic.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("map.new.name"));
			TMP_InputField nameField = UiAnchors.Register("comic.new.name", Ui.TextField(panel, StudioText.Get("comic.new.name_hint"), id, typed => Type(typed)));
			nameField.name = "Comic name";
			NewMarkerDialog.ReplaceRow(panel, app, this, ContentPickers.GameComics(), id, picked => { example = false; Type(picked); }, "comic");
			WordsUi.Heading(panel, StudioText.Get("examples.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			WordsUi.Choice(starts.transform, StudioText.Get("examples.new.empty"), !example, () =>
			{
				example = false;
				app.ShowDialog(this);
			}).name = "Empty";
			UiAnchors.Register("comic.new.example", WordsUi.Choice(starts.transform, StudioText.Get("examples.new.example"), example, () =>
			{
				Example = true;
				app.ShowDialog(this);
			})).name = "An Example";
			WordsUi.Note(panel, example ? StudioText.Get("comic.new.example_note") : StudioText.Get("comic.new.empty_note"));
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Comic problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("comic.new.make", Ui.Button(buttons.transform, making != null && !making.Done ? StudioText.Get("examples.making") : StudioText.Get("map.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(nameField);
			Check();
		}

		/// <summary>Sets the name, as typing does.</summary>
		public void Type(string typed)
		{
			id = (typed ?? "").Trim();
			if (making != null && making.Done)
			{
				making = null;
			}
			Check();
		}

		/// <summary>Makes the comic (not saved yet; the Example made and saved) and opens it on the comic screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = NewMarkerDialog.Problem(modRoot, id);
			if (why != null)
			{
				return why;
			}
			if (example)
			{
				string made = id;
				return Examples.ExampleDialogs.Make(app, this, ref making, () => Examples.ExampleThings.Comic(modRoot, made), () => ComicScreen.Open(app, modRoot, made), "comic.made", ("comic", made));
			}
			ComicDraft draft = ComicDraft.New(modRoot, id);
			app?.CloseDialog();
			app?.Show(new ComicScreen(draft));
			StudioEvents.Raise("comic.made", ("comic", id));
			return null;
		}

		private void Check()
		{
			string why = making != null && making.Done && making.Problem != null ? making.Problem : NewMarkerDialog.Problem(modRoot, id);
			if (problem != null)
			{
				problem.text = why == null ? "" : StudioText.Sentence(why);
			}
			if (make != null)
			{
				make.interactable = why == null;
			}
		}
	}
}
