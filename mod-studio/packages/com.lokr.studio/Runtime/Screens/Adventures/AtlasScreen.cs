using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.Legends.Model.Metagame.Adventures;
using Lokr.Studio.Adventures;
using Lokr.Studio.Art;
using Lokr.Studio.Sounds;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The atlas screen: one atlas of a mod (or the game's own atlas, changed by patch) on a board as the game draws it (AtlasBoard: the plain surface, the game's table or the atlas's own art sized by its corner, the polaroids at their sizes, empty or showing a look's scene, with their own pictures, dragged into place and sized by their corner, Unlocked by as arrows, the camera's box and the zoom frames with their corners dragged, snapping), with Add a polaroid (a game or mod adventure, empty), Fit, zoom, Show as (unlocked, locked, won, in a run) and Try in game; beside it the atlas's settings (its name with Writing in, its order, its art and size with what that makes, its music: a game song played with ▶ or a file of the mod's own, its camera's box with Fit to polaroids, how far players zoom for a screen shape) and the picked polaroid's (its size, Use the game's polaroid of…, its own pictures, still or animated, from PNG, Aseprite, Krita or Photoshop files or PNG frames, with their frame rate and Sharp pixels, Unlocked by, its brief's title and description, Take it off), the polaroids' parts (the atlas's own marker, padlock and Continue sign, the sparks), then what the game's own checks find. Every change one step of Undo (Ctrl+Z, Ctrl+Y); Save writes it as the game reads it (AtlasDraft). Unsaved changes are kept while the program runs, so leaving and coming back finds them.</summary>
	public sealed partial class AtlasScreen : StudioPage, IModPage
	{
		/// <summary>The side column's width.</summary>
		public const float SideWidth = 470f;

		/// <summary>How much the zoom buttons zoom by.</summary>
		public const float ZoomStep = 1.25f;

		private static readonly Dictionary<string, AtlasDraft> kept = new Dictionary<string, AtlasDraft>(StringComparer.Ordinal);

		private static readonly Dictionary<AtlasDraft, AtlasLiveSource> live = new Dictionary<AtlasDraft, AtlasLiveSource>();

		private readonly AtlasDraft draft;

		private StudioApp app;

		private AtlasBoard board;

		private RectTransform side;

		private RectTransform checks;

		private TextMeshProUGUI status;

		private TextMeshProUGUI title;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private ThemedButton saveButton;

		private readonly Dictionary<AtlasShown, ThemedButton> shownButtons = new Dictionary<AtlasShown, ThemedButton>();

		private AtlasShown shown;

		private string selected;

		private string said;

		private bool built;

		private AtlasTry tryer;

		/// <summary>The screen of an atlas being changed (kept while the program runs).</summary>
		public AtlasScreen(AtlasDraft draft)
		{
			this.draft = draft;
			kept[KeyOf(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The atlas changed here.</summary>
		public AtlasDraft Draft => draft;

		/// <summary>The board, once laid out.</summary>
		public AtlasBoard Board => board;

		/// <summary>The polaroid picked (its adventure), or null.</summary>
		public string Selected => selected;

		/// <summary>How the board shows the polaroids.</summary>
		public AtlasShown Shown => shown;

		/// <summary>What the screen said last about a change, or null.</summary>
		public string Said => said;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>What the bar says: the atlas's name.</summary>
		public override string Title => StudioText.Get("atlas.title", ("atlas", NameShown()));

		/// <summary>A tutorial's card docks beside it, as on the other screens with a board.</summary>
		public override bool DocksCard => true;

		/// <summary>The draft kept for one of a mod's atlases (changed and not saved, or open before), or null.</summary>
		public static AtlasDraft Kept(string modRoot, string id)
		{
			return kept.TryGetValue(KeyOf(modRoot, id), out AtlasDraft draft) ? draft : null;
		}

		/// <summary>The drafts kept for a mod's atlases.</summary>
		public static IEnumerable<AtlasDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets a kept draft (its changes thrown away, or the mod gone), its changes no longer live in the game.</summary>
		public static void Forget(string modRoot, string id)
		{
			if (kept.TryGetValue(KeyOf(modRoot, id), out AtlasDraft draft) && live.TryGetValue(draft, out AtlasLiveSource source))
			{
				LiveSources.Remove(source);
				live.Remove(draft);
			}
			kept.Remove(KeyOf(modRoot, id));
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			foreach (AtlasLiveSource source in live.Values)
			{
				LiveSources.Remove(source);
			}
			live.Clear();
			kept.Clear();
		}

		/// <summary>The live source of a draft (its unsaved files going into a running game; one per draft, kept as the draft is), or null for none yet.</summary>
		public static AtlasLiveSource LiveOf(AtlasDraft draft)
		{
			return draft != null && live.TryGetValue(draft, out AtlasLiveSource source) ? source : null;
		}

		/// <summary>The steps of Try in game for this atlas (AtlasTry), once laid out.</summary>
		public AtlasTry Try => tryer;

		/// <summary>Opens one of a mod's atlases (main: the game's, as the mod changes it): its kept draft, else read from its file; a file the game can't read is said on the bar instead.</summary>
		public static AtlasScreen Open(StudioApp app, string modRoot, string id)
		{
			AtlasDraft draft = Kept(modRoot, id);
			if (draft == null)
			{
				try
				{
					draft = AtlasDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("atlas.open_failed", ("atlas", id), ("why", exception.Message)), true);
					return null;
				}
			}
			AtlasScreen screen = new AtlasScreen(draft);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Lays out the top row (back, the atlas's name and file, Undo, Redo, Save), what happened last, the board with its tools, and the side column.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			draft.Changed -= AfterChange;
			draft.Changed += AfterChange;
			if (!live.ContainsKey(draft))
			{
				live[draft] = new AtlasLiveSource(draft, () => board != null && board.Moving);
			}
			LiveSources.Add(live[draft]);
			tryer = AtlasTry.Of(app, draft);
			tryer.Said -= TrySaid;
			tryer.Said += TrySaid;
			VerticalLayoutGroup root = Ui.Column(page, 10f, null, "Atlas screen");
			Ui.Stretch((RectTransform)root.transform);
			root.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(root.transform, 12f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, StudioText.Get("atlas.back"), Back, ButtonKind.Plain, 120f, 44f)).name = "Back to Adventures";
			VerticalLayoutGroup words = Ui.Column(top.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			title = Ui.Text(words.transform, NameShown(), 30f, true, "onBackground");
			title.name = "Atlas name";
			TextLines.Cap(title, 1);
			TextMeshProUGUI file = Ui.Text(words.transform, draft.ChangesGame ? StudioText.Get("atlas.file_game", ("file", Relative(draft.FilePath))) : StudioText.Get("atlas.file_own", ("file", Relative(draft.FilePath))), Ui.BodySize - 2f, false, "onBackgroundMuted");
			file.name = "Atlas file";
			TextLines.Cap(file, 1);
			undoButton = WorkbenchUi.Small(top.transform, StudioText.Get("atlas.undo"), Undo, ButtonKind.Plain, 80f, 44f);
			undoButton.name = "Undo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("atlas.why.no_undo")));
			redoButton = WorkbenchUi.Small(top.transform, StudioText.Get("atlas.redo"), Redo, ButtonKind.Plain, 80f, 44f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("atlas.why.no_redo")));
			saveButton = UiAnchors.Register("atlas.save", WorkbenchUi.Small(top.transform, StudioText.Get("atlas.save"), () => Save(), ButtonKind.Primary, 120f, 44f));
			saveButton.name = "Save";
			Ui.WhyDisabled(saveButton, () => StudioText.Sentence(StudioText.Get("common.nothing_to_save")));
			status = Ui.Text(root.transform, "", Ui.BodySize - 2f, true, "onBackground");
			status.name = "Atlas status";
			TextLines.Cap(status, 1);
			HorizontalLayoutGroup main = Ui.Row(root.transform, 14f, null, "Board and side");
			main.childForceExpandHeight = true;
			main.childForceExpandWidth = false;
			Ui.Size(main, flexibleHeight: 1f, flexibleWidth: 1f);
			VerticalLayoutGroup left = Ui.Column(main.transform, 8f, null, "Board column");
			Ui.Size(left, flexibleWidth: 1f, flexibleHeight: 1f).minWidth = 0f;
			left.childForceExpandHeight = false;
			Tools(left.transform);
			if (app != null)
			{
				LiveNote.Build(left.transform, app, draft.ModRoot, id => id, id => LiveRosterNews.Updated, () => tryer.AtlasName(), false).name = "Live note";
			}
			RectTransform holder = Ui.Node("Board holder", left.transform);
			Ui.Size(holder, flexibleWidth: 1f, flexibleHeight: 1f);
			board = AtlasBoard.Make(holder, draft);
			board.Shown = shown;
			board.Selected = selected;
			board.NameOf = AdventureName;
			board.Picked = Pick;
			board.Dropped = Dropped;
			UiAnchors.Register("atlas.board", (RectTransform)board.transform);
			ScrollRect list = Ui.List(main.transform, out RectTransform column, 12f);
			list.name = "Atlas side";
			LayoutElement width = Ui.Size(list, SideWidth, flexibleHeight: 1f);
			width.minWidth = SideWidth;
			side = column;
			FillSide();
			RefreshTop();
			root.gameObject.AddComponent<AtlasKeys>().Screen = this;
			LayoutRebuilder.ForceRebuildLayoutImmediate(page);
			board.Draw();
			board.Fit();
			built = true;
			if (Application.isPlaying)
			{
				app.StartCoroutine(FitOnceLaidOut(page));
			}
		}

		/// <summary>Fits the board again once the window has laid the screen out (its first frame), so it opens showing the camera's box whole.</summary>
		private System.Collections.IEnumerator FitOnceLaidOut(RectTransform page)
		{
			yield return null;
			if (board == null || page == null)
			{
				yield break;
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(page);
			board.Fit();
		}

		private void Tools(Transform parent)
		{
			FlowLayout tools = SentenceView.Flow(parent, "Board tools");
			tools.wordGap = 10f;
			tools.lineGap = 8f;
			tools.childAlignment = TextAnchor.MiddleLeft;
			UiAnchors.Register("atlas.add_polaroid", WorkbenchUi.Small(tools.transform, StudioText.Get("atlas.add_polaroid"), AddPolaroid, ButtonKind.Primary, 120f, 42f)).name = "Add a polaroid";
			UiAnchors.Register("atlas.fit", WorkbenchUi.Small(tools.transform, StudioText.Get("atlas.fit"), () => Zoom(0f), ButtonKind.Plain, 70f, 42f)).name = "Fit";
			WorkbenchUi.Small(tools.transform, StudioText.Get("atlas.zoom_out"), () => Zoom(1f / ZoomStep), ButtonKind.Plain, 42f, 42f).name = "Zoom out";
			WorkbenchUi.Small(tools.transform, StudioText.Get("atlas.zoom_in"), () => Zoom(ZoomStep), ButtonKind.Plain, 42f, 42f).name = "Zoom in";
			TextMeshProUGUI showAs = Ui.Text(tools.transform, StudioText.Get("atlas.show_as"), Ui.BodySize - 2f, false, "onBackgroundMuted", TextAlignmentOptions.MidlineLeft);
			showAs.enableWordWrapping = false;
			Ui.Size(showAs, showAs.GetPreferredValues(showAs.text).x + 4f, 42f);
			shownButtons.Clear();
			foreach ((AtlasShown state, string key) in new[] { (AtlasShown.Unlocked, StudioText.Get("atlas.shown.unlocked")), (AtlasShown.Locked, StudioText.Get("atlas.shown.locked")), (AtlasShown.Won, StudioText.Get("atlas.shown.won")), (AtlasShown.InARun, StudioText.Get("atlas.shown.in_a_run")) })
			{
				AtlasShown showing = state;
				ThemedButton choice = WorkbenchUi.Small(tools.transform, key, () => ShowAs(showing), state == shown ? ButtonKind.Primary : ButtonKind.Plain, 80f, 42f);
				choice.name = "Show as " + state;
				shownButtons[state] = choice;
				if (state == AtlasShown.Locked)
				{
					UiAnchors.Register("atlas.show_as", choice);
				}
			}
			ThemedButton tryIt = UiAnchors.Register("atlas.try", WorkbenchUi.Small(tools.transform, StudioText.Get("atlas.try"), () => TryInGame(), ButtonKind.Go, 120f, 42f));
			tryIt.name = "Try in game";
		}

		/// <summary>Opens Try in game for this atlas (AtlasTryDialog: show it in the game, win its adventures, replay unlocks, the game's check).</summary>
		public AtlasTryDialog TryInGame()
		{
			return AtlasTryDialog.Open(app, draft, this);
		}

		/// <summary>Asks the game for its check of the atlas as it has it (the unsaved changes sent first), its findings shown under the checks once it answers.</summary>
		public void CheckInGame()
		{
			tryer?.Check(answer => FillChecks());
		}

		/// <summary>Zooms the board by a factor about its middle (0: Fit, the camera's box whole).</summary>
		public void Zoom(float factor)
		{
			if (board == null)
			{
				return;
			}
			if (factor <= 0f)
			{
				board.Fit();
			}
			else
			{
				board.ZoomBy(factor);
			}
		}

		/// <summary>Shows the polaroids as unlocked, locked or won (the board drawn again).</summary>
		public void ShowAs(AtlasShown state)
		{
			shown = state;
			foreach (KeyValuePair<AtlasShown, ThemedButton> choice in shownButtons)
			{
				if (choice.Value != null)
				{
					WorkbenchPage.Face(choice.Value, choice.Key == state ? ButtonKind.Primary : ButtonKind.Plain);
				}
			}
			if (board != null)
			{
				board.Shown = state;
				board.Draw();
			}
			StudioEvents.Raise("atlas.shown_as", ("state", state.ToString()));
		}

		/// <summary>Picks a polaroid (null: none), the side column showing it from its top.</summary>
		public void Pick(string id)
		{
			selected = id != null && draft.Polaroid(id) != null ? id : null;
			if (board != null)
			{
				board.Selected = selected;
				board.Draw();
			}
			FillSide();
			if (side != null)
			{
				side.anchoredPosition = new Vector2(side.anchoredPosition.x, 0f);
			}
		}

		/// <summary>Opens the adventures to add a polaroid of (each a game's or a mod's, those on this atlas already left out); the one picked is put at the board's middle and picked.</summary>
		public void AddPolaroid()
		{
			app?.ShowDialog(new AdventurePickerDialog(draft.ModRoot, StudioText.Get("atlas.pick.add_title"), StudioText.Get("atlas.pick.add_text"), draft.Atlas.polaroids.Select(p => p.id).ToList(), picked => Add(picked)));
		}

		/// <summary>Adds an empty polaroid of an adventure at the board's middle (beside a polaroid already there; inside the camera's box): no look until one is picked, drawn with the plain stand-in until it has a picture; whether it was added.</summary>
		public bool Add(string adventure)
		{
			Rect box = board != null ? board.CameraBox() : draft.Atlas.Box ?? new Rect(-AtlasLooks.TableSize / 2f, AtlasLooks.TableSize);
			Vector2 at = board != null ? board.Middle() : box.center;
			for (int tries = 0; tries < 8 && draft.Atlas.polaroids.Any(p => Mathf.Abs(p.position.x - at.x) < AtlasConfig.PictureBox.x && Mathf.Abs(p.position.y - at.y) < AtlasConfig.PictureBox.y); tries++)
			{
				at += new Vector2(AtlasConfig.PictureBox.x * 1.15f, 0f);
			}
			at = new Vector2(Mathf.Clamp(at.x, box.xMin + 0.5f, box.xMax - 0.5f), Mathf.Clamp(at.y, box.yMin + 0.5f, box.yMax - 0.5f));
			if (!draft.Add(adventure, at))
			{
				Say(StudioText.Get("atlas.said.on_it", ("adventure", AdventureName(adventure))));
				return false;
			}
			Say(StudioText.Get("atlas.said.added", ("adventure", AdventureName(adventure))));
			StudioEvents.Raise("atlas.polaroid_added", ("adventure", adventure));
			Pick(adventure);
			return true;
		}

		/// <summary>Goes back one change and says so.</summary>
		public void Undo()
		{
			if (draft.Undo())
			{
				Say(StudioText.Get("atlas.said.undone"));
				AfterHistory();
			}
		}

		/// <summary>Does the last change undone again and says so.</summary>
		public void Redo()
		{
			if (draft.Redo())
			{
				Say(StudioText.Get("atlas.said.redone"));
				AfterHistory();
			}
		}

		/// <summary>Saves the atlas into the mod (AtlasDraft.Save) and says what it wrote, or why it couldn't; null when saved, else why not.</summary>
		public string Save()
		{
			if (!draft.Unsaved)
			{
				return null;
			}
			List<string> written;
			try
			{
				written = draft.Save();
				WorkbenchSession.FilesWritten(draft.ModRoot, written);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				string why = ModChange.Said(failed, draft.ModRoot);
				Say(StudioText.Get("atlas.said.not_saved", ("why", why)), true);
				return why;
			}
			if (live.TryGetValue(draft, out AtlasLiveSource source))
			{
				LiveSources.Save(source, written);
			}
			Say(StudioText.Get("atlas.said.saved", ("file", Relative(draft.FilePath))));
			if (title != null)
			{
				title.text = NameShown();
			}
			FillSide();
			return null;
		}

		/// <summary>Back to the mod's Adventures page (unsaved changes kept, the card saying so).</summary>
		public void Back()
		{
			AtlasLooks.Forget();
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new AdventuresPage(mod));
			}
		}

		private void Dropped()
		{
			Say(DropSaid());
			FillSide();
			GoLive();
		}

		/// <summary>What the screen says once a drag on the board ends, by what it moved.</summary>
		private string DropSaid()
		{
			AtlasConfig.Polaroid picked = selected == null ? null : draft.Polaroid(selected);
			switch (board != null ? board.Dragged : null)
			{
				case "box":
					return StudioText.Get("atlas.said.box");
				case "art":
					return StudioText.Get("atlas.said.art_sized", ("size", Number(draft.Atlas.pixelsPerUnit)));
				case "zoom":
					(float nearest, float farthest) = board.ZoomHeights();
					return StudioText.Get("atlas.said.zoom", ("heights", StudioText.Get("atlas.zoom.heights", ("far", Number(farthest)), ("near", Number(nearest)))));
				case "size" when picked != null:
					return StudioText.Get("atlas.said.sized", ("adventure", AdventureName(picked.id)), ("size", Number(picked.scale)));
				default:
					return StudioText.Get("atlas.said.moved", ("adventure", selected == null ? draft.Id : AdventureName(selected)));
			}
		}

		private void GoLive()
		{
			if (live.TryGetValue(draft, out AtlasLiveSource source))
			{
				LiveSources.Change(source);
			}
		}

		private void TrySaid(string text, bool problem)
		{
			if (app != null && app.Page != this)
			{
				return;
			}
			Say(text, problem);
		}

		private void AfterChange()
		{
			if (!built)
			{
				return;
			}
			if (board == null || app != null && app.Page != this)
			{
				draft.Changed -= AfterChange;
				built = false;
				return;
			}
			if (selected != null && draft.Polaroid(selected) == null)
			{
				selected = null;
				if (board != null)
				{
					board.Selected = null;
				}
			}
			board.Draw();
			RefreshTop();
			if (!board.Moving)
			{
				FillChecks();
				GoLive();
			}
		}

		private void AfterHistory()
		{
			FillSide();
			if (title != null)
			{
				title.text = NameShown();
			}
		}

		private void RefreshTop()
		{
			if (undoButton == null)
			{
				return;
			}
			undoButton.interactable = draft.CanUndo;
			redoButton.interactable = draft.CanRedo;
			saveButton.interactable = draft.Unsaved;
			if (status != null)
			{
				string state = draft.IsNew ? StudioText.Get("atlas.status.new") : draft.Unsaved ? StudioText.Get("atlas.status.unsaved") : StudioText.Get("atlas.status.saved");
				status.text = said == null ? state : draft.Unsaved ? StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(said)), ("second", StudioText.Sentence(state))) : StudioText.Sentence(said);
			}
		}

		private void Say(string text, bool problem = false)
		{
			said = text;
			RefreshTop();
			if (problem)
			{
				app?.LinkBar?.Say(StudioText.Sentence(text), true);
			}
		}

		/// <summary>Lays the side column out again: the picked polaroid's settings (first, when one is picked), the atlas's, the checks.</summary>
		public void FillSide()
		{
			if (side == null)
			{
				return;
			}
			Clear(side);
			if (selected != null && draft.Polaroid(selected) != null)
			{
				PolaroidSettings();
				AtlasSettings();
			}
			else
			{
				AtlasSettings();
				PolaroidSettings();
			}
			PartsSettings();
			VerticalLayoutGroup card = WordsUi.Card(side, "Checks");
			UiAnchors.Register("atlas.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("atlas.section.checks"));
			checks = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
		}

		private void AtlasSettings()
		{
			string language = WritingLanguage.Current;
			VerticalLayoutGroup card = WordsUi.Card(side, "This atlas");
			HorizontalLayoutGroup head = Ui.Row(card.transform, 10f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = WordsUi.Heading(head.transform, StudioText.Get("atlas.section.atlas"));
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			WritingSwitch.Build(head.transform, app, draft.ModRoot, 38f, 220f);
			WritingFollower.On(card.gameObject, FillSide);
			WordsUi.Note(card.transform, StudioText.Get("atlas.name"));
			string gameName = GameText(draft.NameKey);
			TMP_InputField name = Ui.TextField(card.transform, gameName ?? StudioText.Get("atlas.name_hint"), draft.Text(draft.NameKey, language), text =>
			{
				draft.SetText(draft.NameKey, language, text);
				if (title != null)
				{
					title.text = NameShown();
				}
			});
			name.name = "Atlas name field";
			UiAnchors.Register("atlas.name", name);
			if (!draft.ChangesGame)
			{
				FlowLayout replacing = WordsUi.Chips(card.transform, "Replacing");
				UiAnchors.Register("atlas.replaces", WordsUi.Choice(replacing.transform, StudioText.Get("atlas.replaces"), draft.Replaces, () =>
				{
					draft.SetReplaces(!draft.Replaces);
					FillSide();
				})).name = "Replaces the game's atlas";
				WordsUi.Note(card.transform, draft.Replaces ? StudioText.Get("atlas.replaces_on") : StudioText.Get("atlas.replaces_off"));
				if (!draft.Replaces)
				{
					WordsUi.Note(card.transform, StudioText.Get("atlas.order"));
					WordsUi.Stepper(card.transform, draft.Atlas.order.ToString(CultureInfo.InvariantCulture), step =>
					{
						draft.SetOrder(draft.Atlas.order + step);
						FillSide();
					}).name = "Atlas order";
					WordsUi.Note(card.transform, StudioText.Get("atlas.order_note"));
				}
				ArtSettings(card.transform);
			}
			else
			{
				WordsUi.Note(card.transform, StudioText.Get("atlas.art.main_note"));
			}
			WordsUi.Note(card.transform, StudioText.Get("atlas.music"));
			HorizontalLayoutGroup playing = Ui.Row(card.transform, 8f, null, "Music now");
			playing.childAlignment = TextAnchor.MiddleLeft;
			WordsUi.Play(playing.transform, () => PlayMusic(draft.Atlas.music ?? Ironhide.Legends.View.Metagame.Atlas.AtlasPages.OwnMusic));
			TextMeshProUGUI track = Ui.Text(playing.transform, draft.Atlas.music == null ? StudioText.Get("atlas.music.own_song") : StudioText.Get("atlas.music.plays", ("track", draft.Atlas.music)), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			track.name = "Atlas music";
			Ui.Size(track, flexibleWidth: 1f).minWidth = 0f;
			FlowLayout music = WordsUi.Chips(card.transform, "Music buttons");
			UiAnchors.Register("atlas.music", WorkbenchUi.Small(music.transform, StudioText.Get("atlas.music.pick"), PickMusic, ButtonKind.Plain, 110f, 40f)).name = "Pick a song";
			WorkbenchUi.Small(music.transform, StudioText.Get("atlas.music.file"), PickMusicFile, ButtonKind.Plain, 110f, 40f).name = "Own music file";
			if (draft.Atlas.music != null)
			{
				WorkbenchUi.Small(music.transform, StudioText.Get("atlas.music.default"), () =>
				{
					draft.SetMusic(null);
					FillSide();
				}, ButtonKind.Plain, 110f, 40f).name = "The atlas's own song";
			}
			WordsUi.Note(card.transform, StudioText.Get("atlas.box"));
			Rect? box = draft.Atlas.Box;
			Ui.Text(card.transform, box.HasValue ? StudioText.Get("atlas.box.own", ("left", Number(box.Value.xMin)), ("right", Number(box.Value.xMax)), ("bottom", Number(box.Value.yMin)), ("top", Number(box.Value.yMax))) : StudioText.Get("atlas.box.art"), WordsUi.TextSize, true, "text").name = "Camera box";
			FlowLayout boxButtons = WordsUi.Chips(card.transform, "Box buttons");
			UiAnchors.Register("atlas.fit_box", WorkbenchUi.Small(boxButtons.transform, StudioText.Get("atlas.box.fit"), () =>
			{
				if (draft.FitBounds())
				{
					StudioEvents.Raise("atlas.box_changed", ("atlas", draft.Id));
				}
				FillSide();
			}, ButtonKind.Plain, 110f, 40f)).name = "Fit to polaroids";
			if (box.HasValue)
			{
				WorkbenchUi.Small(boxButtons.transform, StudioText.Get("atlas.box.use_art"), () =>
				{
					draft.SetBounds(null);
					FillSide();
				}, ButtonKind.Plain, 110f, 40f).name = "The art's box";
			}
			WordsUi.Note(card.transform, StudioText.Get("atlas.box.note"));
			ZoomSettings(card.transform);
		}

		/// <summary>How far players zoom, in the atlas's section: the two views' heights as the game has them for the box and the screen shape shown (its own, or as the game does), the screen shape the frames are drawn for (16:9, 16:10, 21:9), As the game does, and what the frames mean.</summary>
		private void ZoomSettings(Transform card)
		{
			WordsUi.Note(card, StudioText.Get("atlas.zoom"));
			(float nearest, float farthest) = board != null ? board.ZoomHeights() : AtlasConfig.ZoomRange(draft.Atlas.Box ?? new Rect(-AtlasLooks.TableSize / 2f, AtlasLooks.TableSize), AtlasBoard.Aspect, draft.Atlas.zoom);
			string heights = StudioText.Get("atlas.zoom.heights", ("far", Number(farthest)), ("near", Number(nearest)));
			Ui.Text(card, draft.Atlas.zoom != null ? StudioText.Get("atlas.zoom.own", ("heights", heights)) : StudioText.Get("atlas.zoom.game", ("heights", heights)), WordsUi.TextSize, true, "text").name = "Zoom";
			WordsUi.Note(card, StudioText.Get("atlas.zoom.shape"));
			FlowLayout shapes = WordsUi.Chips(card, "Screen shapes");
			foreach ((string name, float aspect) in AtlasBoard.Shapes)
			{
				float shape = aspect;
				WordsUi.Choice(shapes.transform, name, Mathf.Approximately(AtlasBoard.Aspect, aspect), () => DrawFor(shape)).name = "Shape " + name;
			}
			if (draft.Atlas.zoom != null)
			{
				FlowLayout zoomButtons = WordsUi.Chips(card, "Zoom buttons");
				UiAnchors.Register("atlas.zoom_game", WorkbenchUi.Small(zoomButtons.transform, StudioText.Get("atlas.zoom.as_game"), () =>
				{
					draft.SetZoom(null);
					StudioEvents.Raise("atlas.zoom_changed", ("atlas", draft.Id));
					FillSide();
				}, ButtonKind.Plain, 150f, 40f)).name = "Zoom as the game does";
			}
			WordsUi.Note(card, StudioText.Get("atlas.zoom.note", ("shape", AtlasBoard.Shapes.FirstOrDefault(s => Mathf.Approximately(s.aspect, AtlasBoard.Aspect)).name ?? "16:9"))).name = "Zoom note";
		}

		/// <summary>Draws the zoom frames for a screen shape (its width over its height), kept while the program runs.</summary>
		public void DrawFor(float aspect)
		{
			AtlasBoard.Aspect = aspect;
			if (board != null)
			{
				board.Draw();
			}
			FillSide();
		}

		/// <summary>The atlas's art in its section: what it is drawn on (a plain surface, a copy of the game's table, or a picture of its own), Picture… (what size of picture matches the game's table said), The game's table, A plain surface; for art of its own How big (its pixels per unit, also set by dragging its corner on the board) and what that makes: its pixels, its size in the atlas's units, about how many polaroids across and how sharp beside the game's table.</summary>
		private void ArtSettings(Transform card)
		{
			WordsUi.Note(card, StudioText.Get("atlas.art"));
			bool table = draft.Atlas.OnGameTable;
			bool plain = draft.Atlas.OnPlainSurface;
			Ui.Text(card, plain ? StudioText.Get("atlas.art.plain") : table ? StudioText.Get("atlas.art.table") : StudioText.Get("atlas.art.own", ("name", draft.Atlas.background)), WordsUi.TextSize, true, "text").name = "Atlas art";
			FlowLayout artButtons = WordsUi.Chips(card, "Art buttons");
			UiAnchors.Register("atlas.art_pick", WorkbenchUi.Small(artButtons.transform, StudioText.Get("atlas.art.pick"), PickArt, ButtonKind.Plain, 110f, 40f)).name = "Atlas picture";
			if (!table)
			{
				WorkbenchUi.Small(artButtons.transform, StudioText.Get("atlas.art.use_table"), () =>
				{
					draft.UseTable();
					FillSide();
				}, ButtonKind.Plain, 110f, 40f).name = "The game's table";
			}
			if (!plain)
			{
				WorkbenchUi.Small(artButtons.transform, StudioText.Get("atlas.art.use_plain"), () =>
				{
					draft.ClearArt();
					FillSide();
				}, ButtonKind.Plain, 110f, 40f).name = "A plain surface";
			}
			WordsUi.Note(card, ArtTarget()).name = "Art target";
			if (plain || table)
			{
				return;
			}
			WordsUi.Note(card, StudioText.Get("atlas.art.size"));
			TMP_InputField size = Ui.TextField(card, StudioText.Get("atlas.art.size_hint"), draft.Atlas.pixelsPerUnit.ToString("0.##", CultureInfo.InvariantCulture), null);
			size.name = "Pixels per unit";
			size.onEndEdit.AddListener(text =>
			{
				if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
				{
					draft.SetPixelsPerUnit(value);
					FillSide();
				}
			});
			Texture own = board != null ? board.OwnArt() : null;
			if (own != null)
			{
				WordsUi.Note(card, ArtReadout(own.width, own.height, draft.Atlas.pixelsPerUnit)).name = "Art readout";
			}
		}

		/// <summary>What a picture of so many pixels at a size (pixels per unit; 0: as wide as the game's table) makes on the atlas, in words: its pixels, its size in the atlas's units, about how many polaroids across, how sharp beside the game's table.</summary>
		public static string ArtReadout(int width, int height, float pixelsPerUnit)
		{
			float perUnit = pixelsPerUnit > 0f ? pixelsPerUnit : width / AtlasLooks.TableSize.x;
			float across = width / perUnit;
			float up = height / perUnit;
			int polaroids = Mathf.RoundToInt(across / AtlasLooks.PolaroidWidth);
			float sharp = perUnit / AtlasLooks.TablePixelsPerUnit;
			string table = TableSharpness();
			string sharpness = sharp >= 0.85f ? StudioText.Get("atlas.art.sharp.same", ("table", table)) : sharp >= 0.55f ? StudioText.Get("atlas.art.sharp.softer", ("table", table)) : sharp >= 0.3f ? StudioText.Get("atlas.art.sharp.half", ("table", table)) : StudioText.Get("atlas.art.sharp.blurry", ("table", table));
			string wide = polaroids < 1 ? StudioText.Get("atlas.art.across_less") : StudioText.Plural("atlas.art.across", polaroids);
			return StudioText.Get("atlas.art.readout", ("width", width.ToString(CultureInfo.InvariantCulture)), ("height", height.ToString(CultureInfo.InvariantCulture)), ("across", Number(across)), ("up", Number(up)), ("polaroids", wide), ("sharp", sharpness));
		}

		/// <summary>The size of picture that matches the game's table (its size and sharpness), in words: what Picture… asks for.</summary>
		public static string ArtTarget()
		{
			(string width, string height) = TablePixels();
			return StudioText.Get("atlas.art.target", ("width", width), ("height", height), ("table", TableSharpness()));
		}

		private static (string width, string height) TablePixels()
		{
			Vector2 pixels = AtlasLooks.TableSize * AtlasLooks.TablePixelsPerUnit;
			return (Mathf.RoundToInt(pixels.x).ToString(CultureInfo.InvariantCulture), Mathf.RoundToInt(pixels.y).ToString(CultureInfo.InvariantCulture));
		}

		private static string TableSharpness()
		{
			return (Mathf.RoundToInt(AtlasLooks.TablePixelsPerUnit / 10f) * 10).ToString(CultureInfo.InvariantCulture);
		}

		/// <summary>A polaroid's size in its section: a number box (1 the game's), The game's size, and that its corner on the board sizes it too.</summary>
		private void SizeSettings(Transform card, AtlasConfig.Polaroid polaroid)
		{
			string id = polaroid.id;
			WordsUi.Note(card, StudioText.Get("atlas.size"));
			HorizontalLayoutGroup row = Ui.Row(card, 8f, null, "Size");
			row.childAlignment = TextAnchor.MiddleLeft;
			TMP_InputField size = Ui.TextField(row.transform, StudioText.Get("atlas.size_hint"), polaroid.scale.ToString("0.##", CultureInfo.InvariantCulture), null);
			size.name = "Polaroid size";
			Ui.Size(size, 120f).minWidth = 120f;
			UiAnchors.Register("atlas.size", size);
			size.onEndEdit.AddListener(text => SizePolaroid(id, text));
			if (!Mathf.Approximately(polaroid.scale, 1f))
			{
				WorkbenchUi.Small(row.transform, StudioText.Get("atlas.size.game"), () =>
				{
					draft.SetScale(id, 1f);
					FillSide();
				}, ButtonKind.Plain, 150f, 40f).name = "The game's size";
			}
			WordsUi.Note(card, StudioText.Get("atlas.size.note", ("least", Number(AtlasConfig.MinScale)), ("most", Number(AtlasConfig.MaxScale))));
		}

		/// <summary>Sizes a polaroid from a number typed (1 the game's; kept between AtlasConfig.MinScale and MaxScale), saying so; whether it was a number.</summary>
		public bool SizePolaroid(string id, string typed)
		{
			if (!float.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || draft.Polaroid(id) == null)
			{
				return false;
			}
			draft.SetScale(id, value);
			Say(StudioText.Get("atlas.said.sized", ("adventure", AdventureName(id)), ("size", Number(draft.Polaroid(id).scale))));
			StudioEvents.Raise("atlas.polaroid_sized", ("adventure", id));
			FillSide();
			return true;
		}

		private void PolaroidSettings()
		{
			VerticalLayoutGroup card = WordsUi.Card(side, "Polaroid");
			UiAnchors.Register("atlas.polaroid", card);
			AtlasConfig.Polaroid polaroid = selected == null ? null : draft.Polaroid(selected);
			if (polaroid == null)
			{
				WordsUi.Heading(card.transform, StudioText.Get("atlas.section.polaroid"));
				WordsUi.Note(card.transform, StudioText.Get("atlas.polaroid.none"));
				return;
			}
			string id = polaroid.id;
			string language = WritingLanguage.Current;
			WordsUi.Heading(card.transform, AdventureName(id)).name = "Polaroid name";
			WordsUi.Note(card.transform, StudioText.Get("atlas.polaroid.id", ("id", id), ("x", Number(polaroid.position.x)), ("y", Number(polaroid.position.y))));
			SizeSettings(card.transform, polaroid);
			WordsUi.Note(card.transform, StudioText.Get("atlas.look"));
			FlowLayout looks = WordsUi.Chips(card.transform, "Looks");
			bool anchored = false;
			foreach (string look in new string[] { null }.Concat(AtlasConfig.Looks))
			{
				string chosen = look;
				ThemedButton chip = WordsUi.Choice(looks.transform, LookName(look), polaroid.look == look, () =>
				{
					draft.SetLook(id, chosen);
					StudioEvents.Raise("atlas.look_changed", ("adventure", id));
					FillSide();
				});
				chip.name = "Look " + (look ?? "none");
				if (!anchored && polaroid.look != look && look != null)
				{
					UiAnchors.Register("atlas.look", chip);
					anchored = true;
				}
			}
			WordsUi.Note(card.transform, StudioText.Get("atlas.look_note")).name = "Look note";
			WordsUi.Note(card.transform, StudioText.Get("atlas.pictures"));
			PolaroidPictureRows(card.transform, polaroid);
			WordsUi.Note(card.transform, StudioText.Get("atlas.unlocked_by"));
			HorizontalLayoutGroup unlock = Ui.Row(card.transform, 8f, null, "Unlocked by");
			unlock.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI gate = Ui.Text(unlock.transform, polaroid.unlockedBy == null ? StudioText.Get("atlas.unlocked_by.none") : StudioText.Get("atlas.unlocked_by.winning", ("adventure", AdventureName(polaroid.unlockedBy))), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			gate.name = "Unlocked by words";
			Ui.Size(gate, flexibleWidth: 1f).minWidth = 0f;
			UiAnchors.Register("atlas.unlocked_by", WorkbenchUi.Small(unlock.transform, StudioText.Get("atlas.unlocked_by.pick"), () => PickUnlock(id), ButtonKind.Plain, 90f, 40f)).name = "Pick unlocked by";
			if (polaroid.unlockedBy != null)
			{
				WorkbenchUi.Small(unlock.transform, StudioText.Get("atlas.unlocked_by.clear"), () =>
				{
					draft.SetUnlockedBy(id, null);
					FillSide();
				}, ButtonKind.Plain, 90f, 40f).name = "Unlocked by nothing";
			}
			HorizontalLayoutGroup briefHead = Ui.Row(card.transform, 10f, null, "Brief heading");
			briefHead.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI briefWords = WordsUi.Note(briefHead.transform, StudioText.Get("atlas.brief"));
			Ui.Size(briefWords, flexibleWidth: 1f).minWidth = 0f;
			WritingSwitch.Note(card.transform, draft.ModRoot);
			string titleKey = AtlasDraft.BriefTitleKey(id);
			string textKey = AtlasDraft.BriefTextKey(id);
			TMP_InputField briefTitle = Ui.TextField(card.transform, GameText(titleKey) ?? StudioText.Get("atlas.brief.title_hint"), draft.Text(titleKey, language), text =>
			{
				draft.SetText(titleKey, language, text);
				if (board != null)
				{
					board.Draw();
				}
			});
			briefTitle.name = "Brief title";
			UiAnchors.Register("atlas.brief_title", briefTitle);
			TMP_InputField briefText = WordsUi.TextBox(card.transform, GameText(textKey) ?? StudioText.Get("atlas.brief.text_hint"), draft.Text(textKey, language), text => draft.SetText(textKey, language, text));
			briefText.name = "Brief description";
			ThemedButton remove = WorkbenchUi.Small(card.transform, StudioText.Get("atlas.polaroid.remove"), () =>
			{
				string name = AdventureName(id);
				if (draft.Remove(id))
				{
					Say(StudioText.Get("atlas.said.removed", ("adventure", name)));
					Pick(null);
				}
			}, ButtonKind.Danger, 160f, 40f);
			remove.name = "Take it off";
		}

		private void FillChecks()
		{
			if (checks == null)
			{
				return;
			}
			Clear(checks);
			List<AtlasProblem> found = AtlasChecks.Of(draft);
			InGameChecks();
			if (found.Count == 0)
			{
				WordsUi.Note(checks, StudioText.Get("atlas.checks.none")).name = "No problems";
				return;
			}
			foreach (AtlasProblem problem in found)
			{
				HorizontalLayoutGroup row = Ui.Row(checks, 8f, null, problem.Error ? "Error" : "Warning");
				row.childAlignment = TextAnchor.UpperLeft;
				Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(problem.Error ? "error" : "slotStatus"));
				Ui.Size(mark, 18f, 18f);
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(problem.Text), WordsUi.TextSize, false, "text");
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				if (problem.Polaroid != null && draft.Polaroid(problem.Polaroid) != null)
				{
					string about = problem.Polaroid;
					WorkbenchUi.Small(row.transform, StudioText.Get("atlas.checks.show"), () => Pick(about), ButtonKind.Plain, 70f, 34f).name = "Show " + about;
				}
			}
		}

		/// <summary>The checks card's line for the game's own check (Check in the game, while a game of protocol 5 is connected), with what it found last for this atlas.</summary>
		private void InGameChecks()
		{
			HorizontalLayoutGroup row = Ui.Row(checks, 8f, null, "In the game");
			row.childAlignment = TextAnchor.MiddleLeft;
			CheckAnswer report = tryer?.Checked;
			bool mine = report != null && report.Id == draft.Id;
			TextMeshProUGUI words = Ui.Text(row.transform, !mine ? StudioText.Get("atlas.checks.game_none") : report.Findings.Count == 0 ? StudioText.Get("atlas.try.checked_clean") : StudioText.Get("atlas.try.checked", ("errors", report.Errors), ("warnings", report.Warnings)), WordsUi.NoteSize, false, "muted");
			words.name = "Game check";
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			GameLink link = app?.Link;
			ThemedButton ask = UiAnchors.Register("atlas.check_in_game", WorkbenchUi.Small(row.transform, StudioText.Get("atlas.checks.in_game"), CheckInGame, ButtonKind.Plain, 150f, 34f));
			ask.name = "Check in the game";
			ask.interactable = link != null && link.KnowsAdventures && (tryer == null || !tryer.Busy);
			Ui.WhyDisabled(ask, () => link == null || !link.Connected ? StudioText.Sentence(StudioText.Get("atlas.try.no_game")) : !link.KnowsAdventures ? GameLink.OldGameWhy : StudioText.Sentence(StudioText.Get("atlas.try.why.busy")));
			if (!mine)
			{
				return;
			}
			foreach (CheckLine line in report.Findings.OrderBy(f => f.IsError ? 0 : 1))
			{
				TryLines.Finding(checks, line);
			}
		}

		private void PickArt()
		{
			FileUse use = FileUse.ArtPicture(draft.ModRoot, null);
			(string width, string height) = TablePixels();
			use.Title = StudioText.Get("atlas.art.picker_title", ("width", width), ("height", height));
			FilePicker.Pick(app, use, path =>
			{
				ArtImage image = Read(path);
				if (image != null)
				{
					draft.SetArt(image, draft.Atlas.pixelsPerUnit);
					Say(StudioText.Get("atlas.said.art", ("file", Path.GetFileName(path))));
					FillSide();
				}
			});
		}

		/// <summary>Gives a polaroid one of its pictures from the modder's art (a PNG, an Aseprite, Krita or Photoshop file, a folder of PNG frames: animated when it has frames, ReadArt), or says why it can't be one; whether it was given.</summary>
		public bool UsePicture(string id, PolaroidPicture which, string path)
		{
			AtlasArt art = ReadArt(path);
			if (art == null)
			{
				return false;
			}
			draft.SetPicture(id, which, art);
			Say(art.Animated ? StudioText.Get("atlas.said.picture_animated", ("adventure", AdventureName(id)), ("file", Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar))), ("frames", art.Frames.Count.ToString(CultureInfo.InvariantCulture)), ("fps", art.FpsText)) : StudioText.Get("atlas.said.picture", ("adventure", AdventureName(id)), ("file", Path.GetFileName(path))));
			StudioEvents.Raise("atlas.picture_given", ("adventure", id));
			FillSide();
			return true;
		}

		private void PickUnlock(string id)
		{
			app?.ShowDialog(new AdventurePickerDialog(draft.ModRoot, StudioText.Get("atlas.pick.unlock_title"), StudioText.Get("atlas.pick.unlock_text", ("adventure", AdventureName(id))), new List<string> { id }, picked => UnlockedBy(id, picked), true));
		}

		/// <summary>Makes a polaroid unlock once another adventure is won (null: with its adventure only), saying so.</summary>
		public void UnlockedBy(string id, string adventure)
		{
			draft.SetUnlockedBy(id, adventure);
			if (adventure != null)
			{
				Say(StudioText.Get("atlas.said.unlocked_by", ("adventure", AdventureName(id)), ("by", AdventureName(adventure))));
				StudioEvents.Raise("atlas.unlocked_by", ("adventure", id));
			}
			FillSide();
		}

		private void PickMusic()
		{
			app?.ShowDialog(new MusicPickerDialog(draft, picked =>
			{
				draft.SetMusic(picked);
				Say(picked == null ? StudioText.Get("atlas.said.own_song") : StudioText.Get("atlas.said.music", ("track", picked)));
				StudioEvents.Raise("atlas.music_set", ("atlas", draft.Id));
				FillSide();
			}));
		}

		private void PickMusicFile()
		{
			FilePicker.Pick(app, SoundFileDialog.Use(draft.ModRoot, null), path =>
			{
				if (draft.SetOwnMusic(path))
				{
					Say(StudioText.Get("atlas.said.music_file", ("file", Path.GetFileName(path))));
					StudioEvents.Raise("atlas.music_set", ("atlas", draft.Id));
				}
				else
				{
					Say(StudioText.Get("atlas.said.not_music", ("file", Path.GetFileName(path ?? ""))), true);
				}
				FillSide();
			});
		}

		/// <summary>Plays a track as the atlas would: a file of the mod's own, else the game's song of that name.</summary>
		public bool PlayMusic(string track)
		{
			string file = draft.MusicFile(track);
			if (file != null)
			{
				return SoundPlayer.PlayFile(file, track);
			}
			return SoundPlayer.PlayClip(Ironhide.Legends.View.Audio.ModMusic.GameSongClip(track), track);
		}

		private ArtImage Read(string path)
		{
			ArtImage image = ArtIcon.FirstFrame(path, out string why);
			if (image != null)
			{
				return image;
			}
			string file = Path.GetFileName(path ?? "");
			string words = why == "missing" ? StudioText.Get("atlas.picture.missing", ("file", file)) : why == "not_art" ? StudioText.Get("atlas.picture.not_art", ("file", file)) : why == "empty" ? StudioText.Get("atlas.picture.empty", ("file", file)) : StudioText.Get("atlas.picture.unreadable", ("file", file));
			Say(words, true);
			return null;
		}

		/// <summary>An adventure's name as players see it: its brief's title as the mod has it in English, else the game's (or a mod's) text, else its id.</summary>
		public string AdventureName(string id)
		{
			if (string.IsNullOrEmpty(id))
			{
				return "";
			}
			return draft.Text(AtlasDraft.BriefTitleKey(id), WritingLanguage.Current) ?? draft.Text(AtlasDraft.BriefTitleKey(id), TextLanguages.English) ?? GameText(AtlasDraft.BriefTitleKey(id)) ?? id;
		}

		private string NameShown()
		{
			return draft.Text(draft.NameKey, WritingLanguage.Current) ?? draft.Text(draft.NameKey, TextLanguages.English) ?? GameText(draft.NameKey) ?? draft.Id;
		}

		/// <summary>A text of the game's (or a mod's) content, or null.</summary>
		public string GameText(string key)
		{
			string mods = Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar));
			return WorkbenchSession.ContentOf(mods, null)?.Catalogue.Text(key);
		}

		/// <summary>A look's name in words.</summary>
		public static string LookName(string look)
		{
			switch (look)
			{
				case "tutorial": return StudioText.Get("atlas.look.tutorial");
				case "forest": return StudioText.Get("atlas.look.forest");
				case "mountain": return StudioText.Get("atlas.look.mountain");
				case "wasteland": return StudioText.Get("atlas.look.wasteland");
				case "silveroak": return StudioText.Get("atlas.look.silveroak");
				default: return StudioText.Get("atlas.look.none");
			}
		}

		private string Relative(string path)
		{
			string root = Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}

		private static string Number(float value)
		{
			return value.ToString("0.##", CultureInfo.InvariantCulture);
		}

		private static string KeyOf(string modRoot, string id)
		{
			return Path.GetFullPath(modRoot) + "|" + id;
		}

		private static void Clear(RectTransform parent)
		{
			for (int i = parent.childCount - 1; i >= 0; i--)
			{
				GameObject child = parent.GetChild(i).gameObject;
				child.SetActive(false);
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(child);
				}
				else
				{
					UnityEngine.Object.DestroyImmediate(child);
				}
			}
		}

		/// <summary>Ctrl+Z undoes, Ctrl+Shift+Z or Ctrl+Y redoes, while nothing is typed into and no dialog is open; whether it used the event.</summary>
		public bool Key(Event pressed)
		{
			if (pressed == null || pressed.type != EventType.KeyDown || !(pressed.control || pressed.command) || (pressed.keyCode != KeyCode.Z && pressed.keyCode != KeyCode.Y))
			{
				return false;
			}
			if (!Application.isPlaying || app == null || app.Page != this || app.Dialog != null || FilePicker.HoldsKeys)
			{
				return false;
			}
			GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
			TMP_InputField typing = focused != null ? focused.GetComponent<TMP_InputField>() : null;
			if (typing != null && typing.isFocused)
			{
				return false;
			}
			if (pressed.keyCode == KeyCode.Y || pressed.shift)
			{
				Redo();
			}
			else
			{
				Undo();
			}
			return true;
		}
	}

	/// <summary>Hands its atlas screen the key events (Undo and Redo).</summary>
	public sealed class AtlasKeys : MonoBehaviour
	{
		/// <summary>The screen it hands them to.</summary>
		public AtlasScreen Screen;

		private void OnGUI()
		{
			if (Screen != null && Screen.Key(Event.current))
			{
				Event.current.Use();
			}
		}
	}
}
