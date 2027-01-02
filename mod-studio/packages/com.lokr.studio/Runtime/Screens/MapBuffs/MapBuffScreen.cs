using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Metagame.Heroes;
using Ironhide.Legends.View.Hooks;
using Lokr.Studio.Art;
using Lokr.Studio.MapBuffs;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The map buff screen: one map buff of a mod (its own, or one of the game's changed by patch), in one column: its icon as the hero bar draws it beside its name and description (with Writing in), what it changes (one of the game's categories or one of its own, its level, whether it is visible), its icon (one of the game's buff icons, a picture of the modder's own from PNG, Aseprite, Krita or Photoshop files, or the game's plain icon), its events (C# hooks, shown as they are, with the way to the mod's C#), who uses it (the quests that give it or move its category, the ability modifiers that play it in a fight), Try it in the game (the developer menu's Give a map modifier, run over the link on the hero it acts on) and what the game's own reading code finds. Every change one step of Undo (Ctrl+Z, Ctrl+Y); Save writes it as the game reads it (MapBuffDraft). Unsaved changes are kept while the program runs, so leaving and coming back finds them.</summary>
	public sealed class MapBuffScreen : StudioPage, IModPage
	{
		/// <summary>The steps Give it starts with (the developer menu's own default).</summary>
		public const int DefaultSteps = 5;

		/// <summary>The most steps Give it gives (the developer menu's own most).</summary>
		public const int MostSteps = 99;

		/// <summary>The most quest names a line of who uses it shows before saying how many more.</summary>
		public const int MostNamed = 8;

		private static readonly Dictionary<string, MapBuffDraft> kept = new Dictionary<string, MapBuffDraft>(StringComparer.Ordinal);

		private readonly MapBuffDraft draft;

		private StudioApp app;

		private RectTransform cards;

		private RectTransform checks;

		private RectTransform uses;

		private TextMeshProUGUI status;

		private TextMeshProUGUI title;

		private TextMeshProUGUI tried;

		private Image iconBig;

		private Image iconSmall;

		private Image iconCard;

		private ThemedButton undoButton;

		private ThemedButton redoButton;

		private ThemedButton saveButton;

		private ThemedButton giveButton;

		private string said;

		private bool built;

		private int steps = DefaultSteps;

		/// <summary>The screen of a map buff being changed (kept while the program runs).</summary>
		public MapBuffScreen(MapBuffDraft draft)
		{
			this.draft = draft;
			kept[KeyOf(draft.ModRoot, draft.Id, draft.ChangesGame)] = draft;
		}

		/// <summary>The buff changed here.</summary>
		public MapBuffDraft Draft => draft;

		/// <summary>The mod's folder.</summary>
		public string ModRoot => draft.ModRoot;

		/// <summary>What the bar says: the buff's name.</summary>
		public override string Title => StudioText.Get("mapbuff.title", ("buff", NameShown()));

		/// <summary>Its lines keep a width they read well at in a large window.</summary>
		public override float MostWidth => StudioApp.ReadingWidth;

		/// <summary>What the screen said last about a change, or null.</summary>
		public string Said => said;

		/// <summary>What the game's reading code found last.</summary>
		public MapBuffReading Reading { get; private set; }

		/// <summary>Who uses it, as found last.</summary>
		public MapBuffUses Uses { get; private set; }

		/// <summary>What Try it said last (the game's result's words, or why not), or null.</summary>
		public string Tried { get; private set; }

		/// <summary>The steps Give it gives.</summary>
		public int Steps => steps;

		/// <summary>The draft kept for one of a mod's buffs (changed and not saved, or open before), or null.</summary>
		public static MapBuffDraft Kept(string modRoot, string id, bool changesGame)
		{
			return kept.TryGetValue(KeyOf(modRoot, id, changesGame), out MapBuffDraft draft) ? draft : null;
		}

		/// <summary>The drafts kept for a mod's buffs.</summary>
		public static IEnumerable<MapBuffDraft> KeptOf(string modRoot)
		{
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
		}

		/// <summary>Opens one of a mod's buffs (changesGame: one of the game's, as the mod changes it): its kept draft, else read from its file; a file that can't be read is said on the bar instead.</summary>
		public static MapBuffScreen Open(StudioApp app, string modRoot, string id, bool changesGame)
		{
			MapBuffDraft draft = Kept(modRoot, id, changesGame);
			if (draft == null)
			{
				try
				{
					draft = MapBuffDraft.Open(modRoot, id, changesGame);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("mapbuff.open_failed", ("buff", id), ("why", exception.Message)), true);
					return null;
				}
			}
			MapBuffScreen screen = new MapBuffScreen(draft);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Lays out the top row (back, the buff's name and file, Undo, Redo, Save), what happened last, and the cards in one scrolling column.</summary>
		public override void Build(RectTransform page, StudioApp app)
		{
			this.app = app;
			draft.Changed -= AfterChange;
			draft.Changed += AfterChange;
			VerticalLayoutGroup root = Ui.Column(page, 10f, null, "Map buff screen");
			Ui.Stretch((RectTransform)root.transform);
			root.childForceExpandHeight = false;
			HorizontalLayoutGroup top = Ui.Row(root.transform, 12f, null, "Top");
			top.childAlignment = TextAnchor.MiddleLeft;
			top.childForceExpandWidth = false;
			UiAnchors.Register("page.back", WorkbenchUi.Small(top.transform, StudioText.Get("mapbuff.back"), Back, ButtonKind.Plain, 120f, 44f)).name = "Back to Adventures";
			VerticalLayoutGroup words = Ui.Column(top.transform, 2f, null, "Words");
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			title = Ui.Text(words.transform, NameShown(), 30f, true, "onBackground");
			title.name = "Buff name";
			TextLines.Cap(title, 1);
			TextMeshProUGUI file = Ui.Text(words.transform, draft.ChangesGame ? StudioText.Get("mapbuff.file_game", ("file", Relative(draft.FilePath))) : StudioText.Get("mapbuff.file_own", ("file", Relative(draft.FilePath))), Ui.BodySize - 2f, false, "onBackgroundMuted");
			file.name = "Buff file";
			file.richText = false;
			TextLines.Cap(file, 1);
			undoButton = WorkbenchUi.Small(top.transform, StudioText.Get("mapbuff.undo"), Undo, ButtonKind.Plain, 80f, 44f);
			undoButton.name = "Undo";
			Ui.WhyDisabled(undoButton, () => StudioText.Sentence(StudioText.Get("mapbuff.why.no_undo")));
			redoButton = WorkbenchUi.Small(top.transform, StudioText.Get("mapbuff.redo"), Redo, ButtonKind.Plain, 80f, 44f);
			redoButton.name = "Redo";
			Ui.WhyDisabled(redoButton, () => StudioText.Sentence(StudioText.Get("mapbuff.why.no_redo")));
			saveButton = UiAnchors.Register("mapbuff.save", WorkbenchUi.Small(top.transform, StudioText.Get("mapbuff.save"), () => Save(), ButtonKind.Primary, 120f, 44f));
			saveButton.name = "Save";
			Ui.WhyDisabled(saveButton, () => StudioText.Sentence(StudioText.Get("common.nothing_to_save")));
			status = Ui.Text(root.transform, "", Ui.BodySize - 2f, true, "onBackground");
			status.name = "Buff status";
			TextLines.Cap(status, 1);
			ScrollRect list = Ui.List(root.transform, out RectTransform column, 14f);
			list.name = "Map buff cards";
			Ui.Size(list, flexibleWidth: 1f, flexibleHeight: 1f);
			cards = column;
			FillCards();
			RefreshTop();
			root.gameObject.AddComponent<MapBuffKeys>().Screen = this;
			built = true;
		}

		/// <summary>Lays the cards out again: this buff, what it changes, its icon, its events, who uses it, Try it in the game, the checks.</summary>
		public void FillCards()
		{
			if (cards == null)
			{
				return;
			}
			Clear(cards);
			NameCard();
			ChangesCard();
			IconCard();
			EventsCard();
			VerticalLayoutGroup who = WordsUi.Card(cards, "Who uses it");
			UiAnchors.Register("mapbuff.uses", who);
			WordsUi.Heading(who.transform, StudioText.Get("mapbuff.section.uses"));
			uses = (RectTransform)Ui.Column(who.transform, 6f, null, "Use lines").transform;
			TryCard();
			VerticalLayoutGroup card = WordsUi.Card(cards, "Checks");
			UiAnchors.Register("mapbuff.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("mapbuff.section.checks"));
			checks = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
		}

		private void NameCard()
		{
			string language = WritingLanguage.Current;
			VerticalLayoutGroup card = WordsUi.Card(cards, "This buff");
			HorizontalLayoutGroup head = Ui.Row(card.transform, 10f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = WordsUi.Heading(head.transform, StudioText.Get("mapbuff.section.buff"));
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			WritingSwitch.Build(head.transform, app, draft.ModRoot, 38f, 220f);
			WritingFollower.On(card.gameObject, FillCards);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 18f, null, "Icon and name");
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandWidth = false;
			VerticalLayoutGroup pictures = Ui.Column(row.transform, 4f, null, "As the hero bar shows it");
			pictures.childAlignment = TextAnchor.UpperCenter;
			pictures.childForceExpandWidth = false;
			iconBig = IconImage(pictures.transform, MapBuffDraft.IconSide, "Icon");
			Ui.Text(pictures.transform, StudioText.Get("mapbuff.icon.big"), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
			iconSmall = IconImage(pictures.transform, MapBuffDraft.IconSide / 2f, "Small icon");
			Ui.Text(pictures.transform, StudioText.Get("mapbuff.icon.small"), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.Center);
			VerticalLayoutGroup texts = Ui.Column(row.transform, 6f, null, "Texts");
			Ui.Size(texts, flexibleWidth: 1f).minWidth = 0f;
			WordsUi.Note(texts.transform, StudioText.Get("mapbuff.name"));
			TMP_InputField name = Ui.TextField(texts.transform, GameText(draft.NameKey) ?? StudioText.Get("mapbuff.name_hint"), draft.Text(draft.NameKey, language), text =>
			{
				draft.SetText(draft.NameKey, language, text);
				if (title != null)
				{
					title.text = NameShown();
				}
			});
			name.name = "Buff name field";
			UiAnchors.Register("mapbuff.name", name);
			WordsUi.Note(texts.transform, StudioText.Get("mapbuff.description"));
			TMP_InputField description = WordsUi.TextBox(texts.transform, GameText(draft.DescriptionKey) ?? StudioText.Get("mapbuff.description_hint"), draft.Text(draft.DescriptionKey, language), text => draft.SetText(draft.DescriptionKey, language, text));
			description.name = "Buff description field";
			UiAnchors.Register("mapbuff.description", description);
			WordsUi.Note(texts.transform, StudioText.Get("mapbuff.texts_note", ("name", draft.NameKey), ("description", draft.DescriptionKey)));
			DrawIcon();
		}

		private void ChangesCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(cards, "What it changes");
			WordsUi.Heading(card.transform, StudioText.Get("mapbuff.section.changes"));
			WordsUi.Note(card.transform, StudioText.Get("mapbuff.category"));
			FlowLayout chips = WordsUi.Chips(card.transform, "Categories");
			IReadOnlyList<string> categories = MapBuffChecks.Categories;
			bool own = !string.IsNullOrEmpty(draft.Category) && !categories.Contains(draft.Category);
			bool anchored = false;
			foreach (string category in categories)
			{
				string chosen = category;
				ThemedButton chip = WordsUi.Choice(chips.transform, CategoryName(category), draft.Category == category, () =>
				{
					draft.SetCategory(chosen);
					Say(StudioText.Get("mapbuff.said.category", ("category", CategoryName(chosen))));
					StudioEvents.Raise("mapbuff.changed", ("part", "category"));
					FillCards();
				});
				chip.name = "Category " + category;
				if (!anchored && draft.Category != category)
				{
					UiAnchors.Register("mapbuff.category", chip);
					anchored = true;
				}
			}
			ThemedButton ownChip = WordsUi.Choice(chips.transform, StudioText.Get("mapbuff.category.own"), own, () =>
			{
				draft.SetCategory(draft.Id + "Mod");
				StudioEvents.Raise("mapbuff.changed", ("part", "category"));
				FillCards();
			});
			ownChip.name = "Category of its own";
			if (own)
			{
				TMP_InputField typed = Ui.TextField(card.transform, StudioText.Get("mapbuff.category.own_hint"), draft.Category, null);
				typed.name = "Own category";
				typed.onEndEdit.AddListener(text =>
				{
					draft.SetCategory(string.IsNullOrWhiteSpace(text) ? draft.Category : text.Trim());
					FillCards();
				});
				WordsUi.Note(card.transform, StudioText.Get("mapbuff.category.own_note", ("categories", StudioText.List(categories.ToList()))));
			}
			WordsUi.Note(card.transform, StudioText.Get("mapbuff.level"));
			HorizontalLayoutGroup levels = Ui.Row(card.transform, 12f, null, "Level row");
			levels.childAlignment = TextAnchor.MiddleLeft;
			levels.childForceExpandWidth = false;
			TextMeshProUGUI shown = WordsUi.Stepper(levels.transform, draft.Level.ToString(CultureInfo.InvariantCulture), step =>
			{
				draft.SetLevel(draft.Level + step);
				StudioEvents.Raise("mapbuff.changed", ("part", "level"));
				FillCards();
			});
			shown.name = "Level";
			UiAnchors.Register("mapbuff.level", (RectTransform)shown.transform.parent);
			TextMeshProUGUI meaning = Ui.Text(levels.transform, draft.Level < 0 ? StudioText.Get("mapbuff.level.worse") : draft.Level > 0 ? StudioText.Get("mapbuff.level.better") : StudioText.Get("mapbuff.level.none"), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			meaning.name = "Level words";
			Ui.Size(meaning, flexibleWidth: 1f).minWidth = 0f;
			WordsUi.Note(card.transform, StudioText.Get("mapbuff.level_note"));
			WordsUi.Note(card.transform, StudioText.Get("mapbuff.visible"));
			FlowLayout visible = WordsUi.Chips(card.transform, "Visible");
			WordsUi.Choice(visible.transform, StudioText.Get("mapbuff.visible.on"), draft.Visible, () =>
			{
				draft.SetVisible(true);
				FillCards();
			}).name = "Visible";
			WordsUi.Choice(visible.transform, StudioText.Get("mapbuff.visible.off"), !draft.Visible, () =>
			{
				draft.SetVisible(false);
				FillCards();
			}).name = "Not visible";
			WordsUi.Note(card.transform, StudioText.Get("mapbuff.visible_note"));
		}

		private void IconCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(cards, "Its icon");
			WordsUi.Heading(card.transform, StudioText.Get("mapbuff.section.icon"));
			string icon = draft.Icon;
			HorizontalLayoutGroup shown = Ui.Row(card.transform, 14f, null, "Icon row");
			shown.childAlignment = TextAnchor.MiddleLeft;
			shown.childForceExpandWidth = false;
			iconCard = IconImage(shown.transform, MapBuffDraft.IconSide, "Icon in its card");
			string words = draft.Pending != null ? StudioText.Get("mapbuff.icon.read") : icon == null ? StudioText.Get("mapbuff.icon.plain") : MapBuffIcons.Game().Contains(icon) ? StudioText.Get("mapbuff.icon.games", ("icon", icon)) : StudioText.Get("mapbuff.icon.own", ("icon", icon));
			TextMeshProUGUI said = Ui.Text(shown.transform, words, WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			said.name = "Icon words";
			Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
			said.richText = false;
			FlowLayout buttons = WordsUi.Chips(card.transform, "Icon buttons");
			UiAnchors.Register("mapbuff.game_icon", WorkbenchUi.Small(buttons.transform, StudioText.Get("mapbuff.icon.pick_game"), PickGameIcon, ButtonKind.Plain, 150f, 40f)).name = "The game's icons";
			UiAnchors.Register("mapbuff.own_icon", WorkbenchUi.Small(buttons.transform, StudioText.Get("mapbuff.icon.pick_own"), PickPicture, ButtonKind.Plain, 150f, 40f)).name = "My own picture";
			if (icon != null)
			{
				WorkbenchUi.Small(buttons.transform, StudioText.Get("mapbuff.icon.use_plain"), () =>
				{
					draft.SetIcon(null);
					Say(StudioText.Get("mapbuff.said.plain"));
					FillCards();
				}, ButtonKind.Plain, 150f, 40f).name = "The plain icon";
			}
			WordsUi.Note(card.transform, StudioText.Get("mapbuff.icon_note", ("size", MapBuffDraft.IconSide), ("name", draft.OwnIconName)));
		}

		private void EventsCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(cards, "Events");
			WordsUi.Heading(card.transform, StudioText.Get("mapbuff.section.events"));
			List<(string name, string hook)> events = draft.Events;
			if (events.Count == 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("mapbuff.events.none", ("events", StudioText.List(MapHeroModifierDefinition.MapModifierEvents.allEvents)))).name = "No events";
			}
			foreach ((string name, string hook) in events)
			{
				TextMeshProUGUI line = Ui.Text(card.transform, StudioText.Get("mapbuff.events.line", ("event", name), ("hook", hook)), WordsUi.TextSize, false, "text");
				line.name = "Event " + name;
				line.richText = false;
			}
			WordsUi.Note(card.transform, StudioText.Get("mapbuff.events.note"));
			FlowLayout csharp = WordsUi.Chips(card.transform, "C# row");
			UiAnchors.Register("mapbuff.csharp", WorkbenchUi.Small(csharp.transform, StudioText.Get("mapbuff.events.csharp"), OpenCSharp, ButtonKind.Plain, 200f, 40f)).name = "The mod's C#";
		}

		private void TryCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(cards, "Try it");
			UiAnchors.Register("mapbuff.try", card);
			WordsUi.Heading(card.transform, StudioText.Get("mapbuff.section.try"));
			WordsUi.Note(card.transform, StudioText.Get("mapbuff.try.text"));
			HorizontalLayoutGroup row = Ui.Row(card.transform, 12f, null, "Give row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			Ui.Text(row.transform, StudioText.Get("mapbuff.try.steps"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			WordsUi.Stepper(row.transform, steps.ToString(CultureInfo.InvariantCulture), step =>
			{
				steps = Mathf.Clamp(steps + step, 1, MostSteps);
				FillCards();
			}).name = "Steps";
			giveButton = UiAnchors.Register("mapbuff.give", WorkbenchUi.Small(row.transform, StudioText.Get("mapbuff.try.give"), () => Give(), ButtonKind.Go, 170f, 42f));
			giveButton.name = "Give it";
			giveButton.gameObject.AddComponent<MapBuffGiveFollow>().Screen = this;
			Ui.WhyDisabled(giveButton, () => StudioText.Sentence(GiveWhyNot() ?? ""));
			tried = Ui.Text(card.transform, Tried ?? "", WordsUi.TextSize, false, "text");
			tried.name = "Tried";
			tried.richText = false;
			RefreshGive();
		}

		/// <summary>Why Give it can't run now, in words, or null: no game linked, or the buff never saved (the game reads the saved files).</summary>
		public string GiveWhyNot()
		{
			GameLink link = app?.Link;
			if (link == null || !link.Connected)
			{
				return GameLink.NotRunningWhy;
			}
			return draft.IsNew ? StudioText.Get("mapbuff.try.why_new") : null;
		}

		/// <summary>Gives the buff to the hero the game's developer menu acts on for the steps set (its Give a map modifier, BuiltInCommands.MapModifier, run over the link) and says the game's answer; whether it was asked.</summary>
		public bool Give()
		{
			if (GiveWhyNot() != null)
			{
				return false;
			}
			Dictionary<string, JSONNode> values = new Dictionary<string, JSONNode>(StringComparer.Ordinal) { ["modifier"] = draft.Id, ["steps"] = steps };
			Tried = StudioText.Get("mapbuff.try.giving");
			RefreshTried();
			string name = NameShown();
			app.Link.RunCommand(BuiltInCommands.MapModifier, values, reply =>
			{
				if (reply.Ok)
				{
					Tried = StudioText.Sentence(StudioText.Get("mapbuff.try.given", ("result", reply["result"].Value)));
				}
				else
				{
					string why = reply.Why ?? "";
					Tried = StudioText.Sentence(why.IndexOf("no map modifier", StringComparison.OrdinalIgnoreCase) >= 0 ? StudioText.Get("mapbuff.try.not_read", ("buff", name)) : StudioText.Get("mapbuff.try.refused", ("why", why)));
				}
				RefreshTried();
				StudioEvents.Raise("mapbuff.tried", ("buff", draft.Id), ("ok", reply.Ok ? "yes" : "no"));
			});
			StudioEvents.Raise("mapbuff.give", ("buff", draft.Id));
			return true;
		}

		/// <summary>Goes back one change and says so.</summary>
		public void Undo()
		{
			if (draft.Undo())
			{
				Say(StudioText.Get("mapbuff.said.undone"));
				FillCards();
			}
		}

		/// <summary>Does the last change undone again and says so.</summary>
		public void Redo()
		{
			if (draft.Redo())
			{
				Say(StudioText.Get("mapbuff.said.redone"));
				FillCards();
			}
		}

		/// <summary>Saves the buff into the mod (MapBuffDraft.Save), reads the program's content again for what it wrote and says so, or why it couldn't; null when saved, else why not.</summary>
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
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				string why = ModChange.Said(failed, draft.ModRoot);
				Say(StudioText.Get("mapbuff.said.not_saved", ("why", why)), true);
				return why;
			}
			Content?.Reload(written);
			Say(StudioText.Get("mapbuff.said.saved", ("file", Relative(draft.FilePath))));
			if (title != null)
			{
				title.text = NameShown();
			}
			FillCards();
			return null;
		}

		/// <summary>Gives it one of the game's buff icons (or the plain one, null) and says so.</summary>
		public void UseGameIcon(string icon)
		{
			draft.SetIcon(icon);
			Say(icon == null ? StudioText.Get("mapbuff.said.plain") : StudioText.Get("mapbuff.said.icon", ("icon", icon)));
			StudioEvents.Raise("mapbuff.changed", ("part", "icon"));
			FillCards();
		}

		/// <summary>Gives it an icon of its own from a file of the modder's (PNG, Aseprite, Krita or Photoshop: its first frame, flattened and made the game's icon size), or says why the file can't be one; whether it was given.</summary>
		public bool UsePicture(string path)
		{
			ArtImage image = ArtIcon.FirstFrame(path, out string why);
			string file = Path.GetFileName(path ?? "");
			if (image == null)
			{
				string words = why == "missing" ? StudioText.Get("mapbuff.picture.missing", ("file", file)) : why == "not_art" ? StudioText.Get("mapbuff.picture.not_art", ("file", file)) : why == "empty" ? StudioText.Get("mapbuff.picture.empty", ("file", file)) : StudioText.Get("mapbuff.picture.unreadable", ("file", file));
				Say(words, true);
				return false;
			}
			draft.SetPicture(image);
			Say(StudioText.Get("mapbuff.said.picture", ("file", file)));
			StudioEvents.Raise("mapbuff.picture_given", ("buff", draft.Id));
			FillCards();
			return true;
		}

		/// <summary>Back to the mod's Adventures page (unsaved changes kept, the card saying so).</summary>
		public void Back()
		{
			MapBuffIcons.Forget();
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new AdventuresPage(mod));
			}
		}

		/// <summary>The mod's page, scrolled to its C# (where a buff's event hooks are written).</summary>
		public void OpenCSharp()
		{
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new ModPage(mod) { ShowScripts = true });
			}
		}

		/// <summary>The mods folder's content the checks read (the program's, shared with its other screens).</summary>
		public StudioContent Content => WorkbenchSession.ContentOf(Path.GetDirectoryName(Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar)), null);

		/// <summary>A text of the game's (or a mod's) content, or null.</summary>
		public string GameText(string key)
		{
			return MapBuffIcons.GameText(draft.ModRoot, key);
		}

		/// <summary>A category's name in words (the game's two in words, another as it is).</summary>
		public static string CategoryName(string category)
		{
			switch (category)
			{
				case "energyMod": return StudioText.Get("mapbuff.category.energy");
				case "luckMod": return StudioText.Get("mapbuff.category.luck");
				default: return category ?? "";
			}
		}

		/// <summary>The keys the screen takes (Undo, Redo) while no text has the keyboard; whether it took this one.</summary>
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

		private void PickGameIcon()
		{
			app?.ShowDialog(new MapBuffIconDialog(Content, draft.Icon, UseGameIcon));
		}

		private void PickPicture()
		{
			FilePicker.Pick(app, FileUse.ArtPicture(draft.ModRoot, null), path => UsePicture(path));
		}

		private void AfterChange()
		{
			if (!built)
			{
				return;
			}
			if (cards == null || app != null && app.Page != this)
			{
				draft.Changed -= AfterChange;
				built = false;
				return;
			}
			RefreshTop();
			FillChecks();
		}

		private void FillChecks()
		{
			StudioContent content = Content;
			Reading = MapBuffChecks.Read(content, draft);
			Uses = MapBuffChecks.Uses(content, Reading);
			DrawIcon();
			FillUses();
			if (checks == null)
			{
				return;
			}
			Clear(checks);
			List<MapBuffProblem> found = Reading.Problems;
			if (found.Count(p => !p.Note) == 0)
			{
				WordsUi.Note(checks, StudioText.Get("mapbuff.checks.none")).name = "No problems";
			}
			foreach (MapBuffProblem problem in found)
			{
				HorizontalLayoutGroup row = Ui.Row(checks, 8f, null, problem.Error ? "Error" : problem.Note ? "Note" : "Warning");
				row.childAlignment = TextAnchor.UpperLeft;
				if (problem.Note)
				{
					Ui.Size(Ui.Node("No mark", row.transform), 18f, 18f);
				}
				else
				{
					Image mark = Ui.Image(row.transform, "icon_cross", StudioTheme.Current.ColorOf(problem.Error ? "error" : "slotStatus"));
					Ui.Size(mark, 18f, 18f);
				}
				TextMeshProUGUI words = Ui.Text(row.transform, StudioText.Sentence(problem.Text), WordsUi.TextSize, false, problem.Note ? "muted" : "text");
				words.richText = false;
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			}
		}

		private void FillUses()
		{
			if (uses == null || Uses == null)
			{
				return;
			}
			Clear(uses);
			UseLine(Uses.GivenBy, "Given by", StudioText.Get("mapbuff.uses.given_none"), names => StudioText.Plural("mapbuff.uses.given", Uses.GivenBy.Count, ("quests", names)));
			if (Uses.MovedBy.Count > 0)
			{
				UseLine(Uses.MovedBy, "Moved by", null, names => StudioText.Plural("mapbuff.uses.moved", Uses.MovedBy.Count, ("category", CategoryName(draft.Category)), ("quests", names)));
			}
			string fights = Uses.Fights.Count == 0 ? StudioText.Get("mapbuff.uses.fight_none", ("id", draft.Id)) : StudioText.Plural("mapbuff.uses.fight", Uses.Fights.Count, ("modifiers", StudioText.List(Uses.Fights)));
			TextMeshProUGUI fight = Ui.Text(uses, StudioText.Sentence(fights), WordsUi.TextSize, false, "text");
			fight.name = "In a fight";
			fight.richText = false;
			WordsUi.Note(uses, StudioText.Get("mapbuff.uses.note", ("id", draft.Id)));
		}

		private void UseLine(List<string> quests, string name, string none, Func<string, string> words)
		{
			string text;
			if (quests.Count == 0)
			{
				text = none;
			}
			else
			{
				List<string> shown = quests.Take(MostNamed).ToList();
				string names = quests.Count > MostNamed ? StudioText.Get("mapbuff.uses.and_more", ("names", StudioText.List(shown)), ("count", quests.Count - MostNamed)) : StudioText.List(shown);
				text = words(names);
			}
			TextMeshProUGUI line = Ui.Text(uses, StudioText.Sentence(text), WordsUi.TextSize, false, "text");
			line.name = name;
			line.richText = false;
		}

		private void DrawIcon()
		{
			Sprite sprite = MapBuffIcons.Of(Content, draft);
			foreach (Image image in new[] { iconBig, iconSmall, iconCard })
			{
				if (image != null)
				{
					image.sprite = sprite;
					image.enabled = sprite != null;
				}
			}
		}

		private static Image IconImage(Transform parent, float side, string name)
		{
			RectTransform holder = Ui.Node(name, parent);
			Ui.Size(holder, side, side).minWidth = side;
			Image picture = holder.gameObject.AddComponent<Image>();
			picture.preserveAspect = true;
			picture.raycastTarget = false;
			return picture;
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
				string state = draft.IsNew ? StudioText.Get("mapbuff.status.new") : draft.Unsaved ? StudioText.Get("mapbuff.status.unsaved") : StudioText.Get("mapbuff.status.saved");
				status.text = said == null ? state : draft.Unsaved ? StudioText.Get("common.two_sentences", ("first", StudioText.Sentence(said)), ("second", StudioText.Sentence(state))) : StudioText.Sentence(said);
			}
			RefreshGive();
		}

		private void RefreshGive()
		{
			if (giveButton != null)
			{
				giveButton.interactable = GiveWhyNot() == null;
			}
		}

		private void RefreshTried()
		{
			if (tried != null)
			{
				tried.text = Tried ?? "";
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

		private string NameShown()
		{
			return draft.Text(draft.NameKey, WritingLanguage.Current) ?? draft.Text(draft.NameKey, TextLanguages.English) ?? GameText(draft.NameKey) ?? draft.Id;
		}

		private string Relative(string path)
		{
			string root = Path.GetFullPath(draft.ModRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
			string full = Path.GetFullPath(path);
			return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : full;
		}

		private static void Clear(RectTransform holder)
		{
			for (int i = holder.childCount - 1; i >= 0; i--)
			{
				GameObject child = holder.GetChild(i).gameObject;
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

		private static string KeyOf(string modRoot, string id, bool changesGame)
		{
			return Path.GetFullPath(modRoot) + "|" + (changesGame ? "game:" : "") + id;
		}
	}

	/// <summary>Keeps Give it greyed or not as the game connects and goes (GiveWhyNot), each frame.</summary>
	public sealed class MapBuffGiveFollow : MonoBehaviour
	{
		/// <summary>The screen whose Give it it follows.</summary>
		public MapBuffScreen Screen;

		/// <summary>Greys Give it or not by whether it can run now.</summary>
		public void Follow()
		{
			ThemedButton button = GetComponent<ThemedButton>();
			if (Screen != null && button != null)
			{
				button.interactable = Screen.GiveWhyNot() == null;
			}
		}

		private void Update()
		{
			Follow();
		}
	}

	/// <summary>Hands its map buff screen the key events (Undo and Redo).</summary>
	public sealed class MapBuffKeys : MonoBehaviour
	{
		/// <summary>The screen it hands them to.</summary>
		public MapBuffScreen Screen;

		private void OnGUI()
		{
			if (Screen != null && Screen.Key(Event.current))
			{
				Event.current.Use();
			}
		}
	}
}
