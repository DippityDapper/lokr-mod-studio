using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Comics;
using Lokr.Studio.Drafts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The comic screen: one of a mod's comics (comic.json, shown by a quest's comic step): its pages in order, each a picture (still or animated) and the panels drawn over it one tap at a time, pages and panels dragged to order; the game's comic music on or off; Play it, the comic built by the game's own ModComics.Build and played over the whole window by the game's own ModComicController (a tap, Enter or Esc goes on, as in the game); the quests that show it; what the game's rules find. Every change one step of Undo; Save writes comic.json and its pictures into its folder.</summary>
	public sealed class ComicScreen : DraftScreen
	{
		/// <summary>The side of a page's picture in its card, in canvas units.</summary>
		public const float PageSide = 132f;

		/// <summary>The side of a panel's picture, in canvas units.</summary>
		public const float PanelSide = 84f;

		private static readonly Dictionary<string, ComicDraft> kept = new Dictionary<string, ComicDraft>(StringComparer.Ordinal);

		private readonly ComicDraft draft;

		private RectTransform checks;

		private ModComicController playing;

		/// <summary>The screen of a comic being changed (kept while the program runs).</summary>
		public ComicScreen(ComicDraft draft)
		{
			this.draft = draft;
			kept[Key(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The comic changed here.</summary>
		public ComicDraft Draft => draft;

		/// <summary>The draft.</summary>
		public override JsonDraft Changing => draft;

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("comic.title", ("comic", draft.Id));

		/// <summary>The comic playing now (the game's controller), or null.</summary>
		public ModComicController Playing => playing != null && !playing.Completed ? playing : null;

		/// <summary>Whether the last comic played was read to its end (its completion callback called).</summary>
		public bool PlayedToTheEnd { get; private set; }

		/// <summary>The comic's name.</summary>
		public override string NameShown()
		{
			return draft.Id;
		}

		/// <summary>The draft kept for one of a mod's comics, or null.</summary>
		public static ComicDraft Kept(string modRoot, string id)
		{
			return kept.TryGetValue(Key(modRoot, id), out ComicDraft found) ? found : null;
		}

		/// <summary>The drafts kept for a mod's comics.</summary>
		public static IEnumerable<ComicDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
		}

		/// <summary>Opens one of a mod's comics by name (its kept draft, else read from its comic.json); one that can't be read is said on the bar instead (null).</summary>
		public static ComicScreen Open(StudioApp app, string modRoot, string id)
		{
			ComicDraft found = Kept(modRoot, id);
			if (found == null)
			{
				try
				{
					found = ComicDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("comic.open_failed", ("comic", id), ("why", exception.Message)), true);
					return null;
				}
			}
			ComicScreen screen = new ComicScreen(found);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Registers Save for tutorials.</summary>
		protected override void Registered(ThemedButton save)
		{
			UiAnchors.Register("comic.save", save);
		}

		/// <summary>Lays out the pages, the music, Play it, the quests that show it and the checks.</summary>
		protected override void Cards(RectTransform column)
		{
			PagesCard(column);
			MusicCard(column);
			PlayCard(column);
			VerticalLayoutGroup uses = WordsUi.Card(column, "Which quests show it");
			WordsUi.Heading(uses.transform, StudioText.Get("comic.section.uses"));
			List<string> quests = ContentPickers.QuestsShowingComic(draft.ModRoot, draft.Id);
			TextMeshProUGUI line = Ui.Text(uses.transform, quests.Count == 0 ? StudioText.Get("comic.uses_none", ("comic", draft.Id)) : StudioText.Get("comic.uses", ("quests", StudioText.List(quests))), WordsUi.TextSize, false, "text");
			line.richText = false;
			VerticalLayoutGroup card = WordsUi.Card(column, "Checks");
			UiAnchors.Register("comic.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("comic.section.checks"));
			checks = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
		}

		/// <summary>After a change: the checks.</summary>
		protected override void Refresh()
		{
			FillChecks();
		}

		/// <summary>Adds a page from a picture of the modder's file and says so; its picture's name, or null.</summary>
		public string AddPage(string path)
		{
			string name = null;
			UsePicturePath(path, (art, file) => name = AddPage(art, file));
			return name;
		}

		/// <summary>Adds a panel over a page from a picture of the modder's file and says so; its name, or null.</summary>
		public string AddPanel(int page, string path)
		{
			string name = null;
			UsePicturePath(path, (art, file) =>
			{
				name = draft.AddPanel(page, art, file);
				if (name != null)
				{
					Say(StudioText.Get("comic.said.panel", ("page", page + 1), ("file", file)));
					StudioEvents.Raise("comic.changed", ("part", "panel"));
				}
				FillCards();
			});
			return name;
		}

		/// <summary>Moves a page (dragged) and says so; whether it moved.</summary>
		public bool MovePage(int from, int to)
		{
			if (!draft.MovePage(from, to))
			{
				return false;
			}
			Say(StudioText.Get("comic.said.page_moved", ("from", from + 1), ("to", to + 1)));
			StudioEvents.Raise("comic.changed", ("part", "order"));
			FillCards();
			return true;
		}

		/// <summary>Moves a panel among its page's (dragged) and says so; whether it moved.</summary>
		public bool MovePanel(int page, int from, int to)
		{
			if (!draft.MovePanel(page, from, to))
			{
				return false;
			}
			Say(StudioText.Get("comic.said.panel_moved", ("page", page + 1)));
			StudioEvents.Raise("comic.changed", ("part", "order"));
			FillCards();
			return true;
		}

		/// <summary>Plays the comic over the whole window as the game shows it: built by the game's ModComics.Build, played by its ModComicController (music left off: Mod Studio has no game music); the controller, or null when the comic can't be built.</summary>
		public ModComicController Play()
		{
			StopPlaying();
			if (ModComics.Check(draft.Json).Count > 0 || draft.Pages.Count == 0)
			{
				Say(StudioText.Get("comic.play.cant"), true);
				return null;
			}
			PlayedToTheEnd = false;
			GameObject holder = new GameObject("Comic preview holder");
			holder.SetActive(false);
			List<string> warnings = new List<string>();
			ModComicController controller = draft.Build(holder.transform, warnings);
			controller.playMusic = false;
			controller.SetOnComicCompletedCallback(() =>
			{
				PlayedToTheEnd = true;
				Say(StudioText.Get("comic.said.played", ("comic", draft.Id)));
				StudioEvents.Raise("comic.played", ("comic", draft.Id));
			});
			controller.gameObject.AddComponent<ComicWords>().ModRoot = draft.ModRoot;
			controller.transform.SetParent(null, false);
			UnityEngine.Object.DestroyImmediate(holder);
			playing = controller;
			StudioEvents.Raise("comic.play", ("comic", draft.Id));
			return controller;
		}

		/// <summary>Stops a comic playing (taken away at once).</summary>
		public void StopPlaying()
		{
			if (playing != null)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(playing.gameObject);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(playing.gameObject);
				}
			}
			playing = null;
		}

		/// <summary>Leaves the screen: a comic playing stopped.</summary>
		public override void Back()
		{
			StopPlaying();
			base.Back();
		}

		private string AddPage(Adventures.AtlasArt art, string file)
		{
			string name = draft.AddPage(art, file);
			if (name != null)
			{
				Say(StudioText.Get("comic.said.page", ("file", file)));
				StudioEvents.Raise("comic.changed", ("part", "page"));
			}
			FillCards();
			return name;
		}

		private void PagesCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Pages");
			UiAnchors.Register("comic.pages", card);
			WordsUi.Heading(card.transform, StudioText.Get("comic.section.pages"));
			WordsUi.Note(card.transform, StudioText.Get("comic.pages_note"));
			List<ModComics.Page> pages = draft.Pages;
			if (pages.Count == 0)
			{
				Ui.Text(card.transform, StudioText.Get("comic.no_pages"), WordsUi.TextSize, false, "text").name = "No pages";
			}
			VerticalLayoutGroup list = Ui.Column(card.transform, 10f, null, "Page list");
			List<RectTransform> boxes = new List<RectTransform>();
			for (int i = 0; i < pages.Count; i++)
			{
				boxes.Add(PageBox(list.transform, i, pages[i]));
			}
			for (int i = 0; i < boxes.Count; i++)
			{
				OrderDrag drag = boxes[i].gameObject.AddComponent<OrderDrag>();
				drag.Index = i;
				drag.Siblings = boxes;
				drag.Vertical = true;
				drag.Moved = (from, to) => MovePage(from, to);
			}
			UiAnchors.Register("comic.add_page", WorkbenchUi.Small(WordsUi.Chips(card.transform, "Add a page row").transform, StudioText.Get("comic.add_page"), () => PickPicture((art, file) => AddPage(art, file)), ButtonKind.Primary, 200f, 42f)).name = "Add a page";
		}

		private RectTransform PageBox(Transform parent, int index, ModComics.Page page)
		{
			VerticalLayoutGroup box = WordsUi.Card(parent, "Page " + (index + 1));
			HorizontalLayoutGroup head = Ui.Row(box.transform, 10f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = Ui.Text(head.transform, StudioText.Plural("comic.page", page.Steps, ("page", index + 1)), WordsUi.TextSize + 2f, true, "text");
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			Ui.Text(head.transform, StudioText.Get("comic.drag"), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.MidlineRight).enableWordWrapping = false;
			int at = index;
			WorkbenchUi.Small(head.transform, StudioText.Get("comic.remove_page"), () =>
			{
				if (draft.RemovePage(at))
				{
					Say(StudioText.Get("comic.said.page_removed", ("page", at + 1)));
					FillCards();
				}
			}, ButtonKind.Plain, 130f, 38f).name = "Remove page " + (index + 1);
			HorizontalLayoutGroup row = Ui.Row(box.transform, 12f, null, "Picture row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Picture(row.transform, page.picture, PageSide, "Page picture");
			VerticalLayoutGroup words = Ui.Column(row.transform, 4f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			TextMeshProUGUI said = Ui.Text(words.transform, page.picture == null ? StudioText.Get("comic.page_no_picture") : PictureWords(page.picture), WordsUi.TextSize, false, "text");
			said.richText = false;
			WorkbenchUi.Small(WordsUi.Chips(words.transform, "Picture buttons").transform, page.picture == null ? StudioText.Get("comic.give_picture") : StudioText.Get("comic.change_picture"), () => PickPicture((art, file) =>
			{
				if (draft.SetPagePicture(at, art, file) != null)
				{
					Say(StudioText.Get("comic.said.page_picture", ("page", at + 1), ("file", file)));
				}
				FillCards();
			}), ButtonKind.Plain, 180f, 38f).name = "Page picture " + (index + 1);
			WordsUi.Note(box.transform, page.panels.Count == 0 ? StudioText.Get("comic.panels_none") : StudioText.Get("comic.panels_note"));
			HorizontalLayoutGroup panels = Ui.Row(box.transform, 10f, null, "Panels");
			panels.childAlignment = TextAnchor.MiddleLeft;
			panels.childForceExpandWidth = false;
			List<RectTransform> held = new List<RectTransform>();
			for (int p = 0; p < page.panels.Count; p++)
			{
				VerticalLayoutGroup panel = Ui.Column(panels.transform, 4f, null, "Panel " + (p + 1));
				panel.childAlignment = TextAnchor.UpperCenter;
				panel.childForceExpandWidth = false;
				Picture(panel.transform, page.panels[p], PanelSide, "Panel picture");
				int number = p;
				WorkbenchUi.Small(panel.transform, StudioText.Get("comic.remove_panel"), () =>
				{
					if (draft.RemovePanel(at, number))
					{
						Say(StudioText.Get("comic.said.panel_removed", ("page", at + 1)));
						FillCards();
					}
				}, ButtonKind.Plain, PanelSide, 34f).name = "Remove panel " + (p + 1);
				held.Add((RectTransform)panel.transform);
			}
			for (int p = 0; p < held.Count; p++)
			{
				OrderDrag drag = held[p].gameObject.AddComponent<OrderDrag>();
				drag.Index = p;
				drag.Siblings = held;
				drag.Vertical = false;
				drag.Moved = (from, to) => MovePanel(at, from, to);
			}
			ThemedButton add = WorkbenchUi.Small(panels.transform, StudioText.Get("comic.add_panel"), () => PickPicture((art, file) =>
			{
				if (draft.AddPanel(at, art, file) != null)
				{
					Say(StudioText.Get("comic.said.panel", ("page", at + 1), ("file", file)));
					StudioEvents.Raise("comic.changed", ("part", "panel"));
				}
				FillCards();
			}), ButtonKind.Plain, 150f, 40f);
			add.name = "Add a panel " + (index + 1);
			if (index == 0)
			{
				UiAnchors.Register("comic.add_panel", add);
			}
			return (RectTransform)box.transform;
		}

		private void MusicCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Music");
			WordsUi.Heading(card.transform, StudioText.Get("comic.section.music"));
			FlowLayout chips = WordsUi.Chips(card.transform, "Music chips");
			UiAnchors.Register("comic.music", WordsUi.Choice(chips.transform, StudioText.Get("comic.music_on"), draft.Music, () =>
			{
				draft.SetMusic(true);
				Say(StudioText.Get("comic.said.music_on"));
				FillCards();
			})).name = "Music on";
			WordsUi.Choice(chips.transform, StudioText.Get("comic.music_off"), !draft.Music, () =>
			{
				draft.SetMusic(false);
				Say(StudioText.Get("comic.said.music_off"));
				FillCards();
			}).name = "Music off";
			WordsUi.Note(card.transform, StudioText.Get("comic.music_note"));
		}

		private void PlayCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Play it");
			WordsUi.Heading(card.transform, StudioText.Get("comic.section.play"));
			WordsUi.Note(card.transform, StudioText.Get("comic.play_note", ("taps", draft.Steps)));
			ThemedButton play = UiAnchors.Register("comic.play", WorkbenchUi.Small(WordsUi.Chips(card.transform, "Play row").transform, StudioText.Get("comic.play"), () => Play(), ButtonKind.Go, 200f, 44f));
			play.name = "Play the comic";
			play.interactable = draft.Pages.Count > 0;
		}

		private void FillChecks()
		{
			if (checks == null)
			{
				return;
			}
			Clear(checks);
			CheckLines(checks, draft.Problems(), StudioText.Get("comic.checks.none"));
		}

		private static string Key(string modRoot, string id)
		{
			return Path.GetFullPath(modRoot) + "|" + id;
		}
	}

	/// <summary>The game's words under a comic played in Mod Studio (its next and continue keys) in the game's English, where the game's localization isn't running.</summary>
	public sealed class ComicWords : MonoBehaviour
	{
		/// <summary>The mod whose content's text is read.</summary>
		public string ModRoot;

		private void LateUpdate()
		{
			foreach (TextMeshProUGUI label in GetComponentsInChildren<TextMeshProUGUI>())
			{
				if (label.text == ModComicController.NextPageKey || label.text == ModComicController.ContinueKey)
				{
					label.text = MapBuffs.MapBuffIcons.GameText(ModRoot, label.text) ?? label.text;
				}
			}
		}
	}

	/// <summary>A box of a list dragged to another place among its siblings (a comic's pages up and down, a page's panels left and right): it lifts while dragged, and let go it says where it goes (Moved, from and to counted as before the move); a click without a drag stays a click.</summary>
	public sealed class OrderDrag : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		/// <summary>Its place in the list.</summary>
		public int Index;

		/// <summary>The boxes of the list, in order.</summary>
		public List<RectTransform> Siblings = new List<RectTransform>();

		/// <summary>Whether the list runs down (else across).</summary>
		public bool Vertical = true;

		/// <summary>Called when it is let go at another place.</summary>
		public Action<int, int> Moved;

		private CanvasGroup lifted;

		/// <summary>A drag starts only past the event system's threshold.</summary>
		public void OnInitializePotentialDrag(PointerEventData eventData)
		{
			eventData.useDragThreshold = true;
		}

		/// <summary>Lifts it.</summary>
		public void OnBeginDrag(PointerEventData eventData)
		{
			eventData.eligibleForClick = false;
			lifted = gameObject.GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
			lifted.alpha = 0.6f;
		}

		/// <summary>Follows the pointer (nothing moves until it is let go).</summary>
		public void OnDrag(PointerEventData eventData)
		{
		}

		/// <summary>Puts it where it was let go.</summary>
		public void OnEndDrag(PointerEventData eventData)
		{
			if (lifted != null)
			{
				lifted.alpha = 1f;
			}
			int to = PlaceAt(eventData.position, eventData.pressEventCamera);
			if (to != Index)
			{
				Moved?.Invoke(Index, to);
			}
		}

		/// <summary>The place in the list a screen point falls at (by the boxes' middles).</summary>
		public int PlaceAt(Vector2 screen, Camera eye)
		{
			int before = 0;
			for (int i = 0; i < Siblings.Count; i++)
			{
				if (i == Index || Siblings[i] == null)
				{
					continue;
				}
				Vector2 at = RectTransformUtility.WorldToScreenPoint(eye, Siblings[i].TransformPoint(Siblings[i].rect.center));
				if (Vertical ? screen.y < at.y : screen.x > at.x)
				{
					before++;
				}
			}
			return before;
		}
	}
}
