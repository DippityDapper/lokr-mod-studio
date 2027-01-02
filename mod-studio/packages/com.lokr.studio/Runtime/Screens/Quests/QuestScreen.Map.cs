using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Adventures;
using Lokr.Studio.Characters;
using Lokr.Studio.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The quest screen's On the map and Advanced sections: its marker (none, the mod's own or one of the game's, previewed), its node's icon, when it shows (from the start, when the party comes near, or only when a step reveals it), its fights, its tags, how it plays (entered again, uses a day, the party can leave its fight, how many per game and adventure, its marker changed only by steps), each said as C# where a hook decides it; and its JSON as the game reads it.</summary>
	public sealed partial class QuestScreen
	{
		/// <summary>The side of a marker's or a picture's preview, in canvas units.</summary>
		public const float PreviewSide = 96f;

		/// <summary>The width a row's Yes and No choices keep beside its words, in canvas units.</summary>
		public const float ChoicesWidth = 190f;

		private void MapSection()
		{
			MarkerCard();
			IconCard();
			ShowsCard();
			FightsCard();
			TagsCard();
			PlaysCard();
		}

		private void MarkerCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Its marker");
			UiAnchors.Register("quest.marker", card);
			WordsUi.Heading(card.transform, StudioText.Get("quest.map.marker"));
			string marker = draft.Text("visual");
			HorizontalLayoutGroup row = Ui.Row(card.transform, 14f, null, "Marker row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			bool own = marker != null && ContentPickers.OwnMarkers(draft.ModRoot).Contains(marker);
			(Texture texture, Rect part) drawn = own ? ContentPickers.MarkerPicture(draft.ModRoot, marker) : QuestMarkers.Preview(marker);
			if (drawn.texture != null)
			{
				Preview(row.transform, drawn, "Marker preview");
			}
			TextMeshProUGUI words = Ui.Text(row.transform, marker == null ? StudioText.Get("quest.map.marker_none") : own ? StudioText.Get("quest.map.marker_own", ("marker", marker)) : StudioText.Get("quest.map.marker_game", ("marker", marker)), WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			words.name = "Marker words";
			words.richText = false;
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			FlowLayout buttons = WordsUi.Chips(card.transform, "Marker buttons");
			UiAnchors.Register("quest.pick_marker", WorkbenchUi.Small(buttons.transform, StudioText.Get("quest.map.pick_marker"), PickMarker, ButtonKind.Plain, 200f, 40f)).name = "A marker";
			if (marker != null)
			{
				WorkbenchUi.Small(buttons.transform, StudioText.Get("quest.map.no_marker"), () => UseMarker(null), ButtonKind.Plain, 150f, 40f).name = "No marker";
			}
			WordsUi.Note(card.transform, StudioText.Get("quest.map.marker_note"));
		}

		/// <summary>Opens the markers to pick one from (K6's picker: the mod's own, then the game's; None takes it away).</summary>
		public void PickMarker()
		{
			ContentPickers.Marker(app, draft.ModRoot, UseMarker);
		}

		/// <summary>Gives the quest a marker, the mod's own or the game's (null: none), and says so.</summary>
		public void UseMarker(string marker)
		{
			draft.Set("visual", string.IsNullOrEmpty(marker) ? null : new JSONString(marker));
			Say(marker == null ? StudioText.Get("quest.said.no_marker") : ContentPickers.OwnMarkers(draft.ModRoot).Contains(marker) ? StudioText.Get("quest.said.marker_own", ("marker", marker)) : StudioText.Get("quest.said.marker", ("marker", marker)));
			StudioEvents.Raise("quest.changed", ("part", "marker"));
			FillBody();
		}

		private void IconCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Its node's icon");
			WordsUi.Heading(card.transform, StudioText.Get("quest.map.icon"));
			FlowLayout chips = WordsUi.Chips(card.transform, "Node icons");
			string flag = draft.Text("kindFlag");
			foreach (string choice in new string[] { null }.Concat(AdventureWords.Flags))
			{
				string picked = choice;
				WordsUi.Choice(chips.transform, AdventureWords.Flag(choice), flag == choice, () =>
				{
					draft.Set("kindFlag", picked == null ? null : new JSONString(picked));
					StudioEvents.Raise("quest.changed", ("part", "icon"));
					FillBody();
				}).name = "Icon " + (choice ?? "none");
			}
			WordsUi.Note(card.transform, StudioText.Get("quest.map.icon_note"));
		}

		private void ShowsCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "When it shows");
			UiAnchors.Register("quest.shows", card);
			WordsUi.Heading(card.transform, StudioText.Get("quest.map.shows"));
			bool start = draft.Bool("startRevealed") ?? false;
			string hook = draft.HookOf("autoRevealWhenClose");
			bool near = draft.Bool("autoRevealWhenClose") ?? true;
			FlowLayout chips = WordsUi.Chips(card.transform, "Shows");
			WordsUi.Choice(chips.transform, StudioText.Get("quest.map.shows_start"), start, () =>
			{
				draft.Set("startRevealed", new JSONBool(true));
				FillBody();
			}).name = "Shows from the start";
			WordsUi.Choice(chips.transform, StudioText.Get("quest.map.shows_near"), !start && hook == null && near, () =>
			{
				draft.Set("startRevealed", draft.Field("startRevealed") == null ? null : new JSONBool(false));
				draft.Set("autoRevealWhenClose", draft.Field("autoRevealWhenClose") == null ? null : new JSONBool(true));
				FillBody();
			}).name = "Shows when near";
			UiAnchors.Register("quest.shows_steps", WordsUi.Choice(chips.transform, StudioText.Get("quest.map.shows_steps"), !start && hook == null && !near, () =>
			{
				draft.Set("startRevealed", draft.Field("startRevealed") == null ? null : new JSONBool(false));
				draft.Set("autoRevealWhenClose", new JSONBool(false));
				FillBody();
			})).name = "Shows only by steps";
			if (hook != null)
			{
				WordsUi.Note(card.transform, StudioText.Get("quest.map.decided_by", ("hook", hook))).name = "Shows by C#";
			}
			HorizontalLayoutGroup distance = Ui.Row(card.transform, 12f, null, "Distance row");
			distance.childAlignment = TextAnchor.MiddleLeft;
			distance.childForceExpandWidth = false;
			Ui.Text(distance.transform, StudioText.Get("quest.map.distance"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			double reveal = draft.Number("revealDistance") ?? 1.0;
			WordsUi.Stepper(distance.transform, reveal.ToString("0.##", CultureInfo.InvariantCulture), step =>
			{
				draft.Set("revealDistance", new JSONNumber(Math.Max(0.0, Math.Round(reveal + step * 0.5, 2))));
				FillBody();
			}).name = "Reveal distance";
			WordsUi.Note(card.transform, StudioText.Get("quest.map.shows_note"));
		}

		private void FightsCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Its fights");
			UiAnchors.Register("quest.fights", card);
			WordsUi.Heading(card.transform, StudioText.Get("quest.map.fights"));
			List<string> fights = draft.Strings("encounters");
			if (fights.Count == 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("quest.map.no_fights")).name = "No fights";
			}
			StudioContent content = Content;
			for (int i = 0; i < fights.Count; i++)
			{
				FightRow(card.transform, fights, i, content);
			}
			FlowLayout buttons = WordsUi.Chips(card.transform, "Fight buttons");
			UiAnchors.Register("quest.pick_fight", WorkbenchUi.Small(buttons.transform, fights.Count == 0 ? StudioText.Get("quest.map.pick_fight") : StudioText.Get("quest.map.pick_room"), () => EncounterPickers.Fight(app, draft.ModRoot, picked => AddFight(picked)), ButtonKind.Plain, 220f, 40f)).name = "Pick a fight";
			UiAnchors.Register("quest.new_fight", WorkbenchUi.Small(buttons.transform, StudioText.Get("quest.map.new_fight"), NewFight, ButtonKind.Plain, 200f, 40f)).name = "New fight";
			TMP_InputField add = Ui.TextField(card.transform, StudioText.Get("quest.map.fight_hint"), "", null);
			add.name = "Add a fight";
			add.onEndEdit.AddListener(text => AddFight(text));
			UiAnchors.Register("quest.add_fight", add);
			WordsUi.Note(card.transform, StudioText.Get("quest.map.fights_note"));
		}

		private void FightRow(Transform parent, List<string> fights, int index, StudioContent content)
		{
			string fight = fights[index];
			VerticalLayoutGroup box = WordsUi.Card(parent, "Fight " + fight);
			HorizontalLayoutGroup row = Ui.Row(box.transform, 10f, null, "Fight row");
			row.childAlignment = TextAnchor.MiddleLeft;
			VerticalLayoutGroup texts = Ui.Column(row.transform, 2f, null, "Fight words");
			Ui.Size(texts, flexibleWidth: 1f).minWidth = 0f;
			string named = fights.Count > 1 ? StudioText.Get("quest.map.room", ("n", index + 1), ("fight", GameNames.Encounter(fight)), ("id", fight)) : StudioText.Get("quest.map.fight", ("fight", GameNames.Encounter(fight)), ("id", fight));
			TextMeshProUGUI words = Ui.Text(texts.transform, named, WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
			words.richText = false;
			words.name = "Fight name";
			TextMeshProUGUI about = Ui.Text(texts.transform, QuestFightAbout(fight, content) ?? "", WordsUi.NoteSize, false, "muted");
			about.richText = false;
			about.name = "Fight about";
			TextLines.Cap(about, 2);
			Encounters.EncounterDraft own = OwnFight(fight);
			if (own != null)
			{
				WorkbenchUi.Small(row.transform, StudioText.Get("common.open"), () => app?.Show(new EncounterScreen(own)), ButtonKind.Plain, 100f, 38f).name = "Open " + fight;
			}
			if (index > 0)
			{
				WorkbenchUi.Small(row.transform, StudioText.Get("quest.node.up"), () =>
				{
					List<string> moved = draft.Strings("encounters");
					if (index > 0)
					{
						moved.RemoveAt(index);
						moved.Insert(index - 1, fight);
						draft.SetStrings("encounters", moved);
					}
					FillBody();
				}, ButtonKind.Plain, 90f, 38f).name = "Up " + fight;
			}
			WorkbenchUi.Small(row.transform, StudioText.Get("quest.take_out"), () =>
			{
				draft.SetStrings("encounters", draft.Strings("encounters").Where(f => f != fight));
				FillBody();
			}, ButtonKind.Plain, 120f, 38f).name = "Take out " + fight;
		}

		/// <summary>Where a quest's fight comes from and the enemies of its first room, in words: a fight of the mod's own (new and not saved yet, or its file), else as the content knows it (EncounterFacts); null when neither knows it.</summary>
		public string QuestFightAbout(string fight, StudioContent content)
		{
			Encounters.EncounterDraft own = OwnFight(fight);
			if (own != null)
			{
				return own.IsNew ? StudioText.Get("quest.map.fight_own_new") : StudioText.Get("quest.map.fight_own");
			}
			CatalogueEncounter known = content?.Catalogue.Encounters.FirstOrDefault(e => e.id == fight);
			return known == null ? StudioText.Get("quest.map.fight_unknown") : EncounterPickers.About(known, content);
		}

		/// <summary>One of the mod's own fights of an id (kept on the encounter screen, or read from its file), or null.</summary>
		public Encounters.EncounterDraft OwnFight(string fight)
		{
			Encounters.EncounterDraft kept = EncounterScreen.Kept(draft.ModRoot, fight, false);
			if (kept != null)
			{
				return kept;
			}
			if (!Encounters.EncounterFiles.Of(draft.ModRoot).Any(e => !e.ChangesGame && e.Id == fight))
			{
				return null;
			}
			try
			{
				return Encounters.EncounterDraft.Open(draft.ModRoot, fight, false);
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				return null;
			}
		}

		private StudioContent fightsContent;

		private string fightsKey;

		/// <summary>The unsaved files of the mod's fights the quest lists that are open on the encounter screen and not saved (a new one made with + New fight…, its place too), by full path.</summary>
		public Dictionary<string, string> FightEdits()
		{
			Dictionary<string, string> edits = new Dictionary<string, string>(StringComparer.Ordinal);
			List<string> fights = draft.Strings("encounters");
			foreach (Encounters.EncounterDraft fight in EncounterScreen.KeptOf(draft.ModRoot).Where(f => f.Unsaved && fights.Contains(f.Id)))
			{
				foreach (KeyValuePair<string, string> edit in fight.Edits())
				{
					edits[edit.Key] = edit.Value;
				}
			}
			return edits;
		}

		/// <summary>The quest's unsaved file with its unsaved fights' (FightEdits), for its headless plays.</summary>
		public Dictionary<string, string> EditsWithFights()
		{
			Dictionary<string, string> edits = draft.Edits();
			foreach (KeyValuePair<string, string> edit in FightEdits())
			{
				edits[edit.Key] = edit.Value;
			}
			return edits;
		}

		/// <summary>The content the checks read: the program's, or with the quest's unsaved fights laid over it when it lists any (kept while they stay the same).</summary>
		private StudioContent ContentWithFights()
		{
			Dictionary<string, string> edits = FightEdits();
			if (edits.Count == 0)
			{
				return Content;
			}
			string key = string.Join("\n", edits.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Key + "=" + e.Value));
			if (fightsContent == null || fightsKey != key)
			{
				fightsContent = StudioContent.Load(ModsRoot, edits);
				fightsKey = key;
			}
			return fightsContent;
		}

		/// <summary>+ New fight…: a new fight of the mod's own (NewEncounterDialog), added to the quest's fights once made (not saved until the encounter screen saves it).</summary>
		public void NewFight()
		{
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod == null)
			{
				return;
			}
			app?.ShowDialog(new NewEncounterDialog(mod, false, made => AddFight(made.Id)));
		}

		/// <summary>Adds a fight (an encounter's id) to the quest's fights, and says so; whether it was added.</summary>
		public bool AddFight(string encounter)
		{
			string id = (encounter ?? "").Trim();
			if (id.Length == 0 || draft.Strings("encounters").Contains(id))
			{
				return false;
			}
			draft.SetStrings("encounters", draft.Strings("encounters").Concat(new[] { id }));
			Say(StudioText.Get("quest.said.fight", ("fight", id)));
			StudioEvents.Raise("quest.fight_added", ("fight", id));
			FillBody();
			return true;
		}

		private void TagsCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "Tags");
			WordsUi.Heading(card.transform, StudioText.Get("quest.map.tags"));
			TMP_InputField tags = Ui.TextField(card.transform, StudioText.Get("quest.map.tags_hint"), string.Join(", ", draft.Strings("tags")), null);
			tags.name = "Tags";
			tags.onEndEdit.AddListener(text =>
			{
				draft.SetStrings("tags", (text ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries));
				FillBody();
			});
			FlowLayout known = WordsUi.Chips(card.transform, "Tag words");
			foreach (string tag in draft.Strings("tags"))
			{
				Ui.Text(known.transform, TagWords(tag), WordsUi.NoteSize, false, "muted").richText = false;
			}
			WordsUi.Note(card.transform, StudioText.Get("quest.map.tags_note"));
		}

		/// <summary>A tag in words (a category, a difficulty or a terrain of the game's), else the tag itself.</summary>
		public static string TagWords(string tag)
		{
			if (ContentCatalogue.Difficulties.Contains(tag))
			{
				return StudioText.Get("quest.map.tag_difficulty", ("tag", tag), ("words", AdventureWords.Difficulty(tag)));
			}
			if (tag.StartsWith(ContentCatalogue.TerrainPrefix, StringComparison.Ordinal))
			{
				return StudioText.Get("quest.map.tag_terrain", ("tag", tag), ("words", AdventureWords.Terrain(tag)));
			}
			string category = AdventureWords.Category(tag);
			return !string.IsNullOrEmpty(category) && category != tag.ToLowerInvariant() ? StudioText.Get("quest.map.tag_category", ("tag", tag), ("words", category)) : tag;
		}

		private void PlaysCard()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "How it plays");
			UiAnchors.Register("quest.plays", card);
			WordsUi.Heading(card.transform, StudioText.Get("quest.map.plays"));
			BoolRow(card.transform, StudioText.Get("quest.map.reenter"), "canReenter", false);
			BoolRow(card.transform, StudioText.Get("quest.map.day"), "consumesDay", true);
			BoolRow(card.transform, StudioText.Get("quest.map.leave"), "canAbandonCombat", true);
			BoolRow(card.transform, StudioText.Get("quest.map.manual"), "manualVisualState", false);
			CountRow(card.transform, StudioText.Get("quest.map.per_game"), "maxInstancesInGame");
			CountRow(card.transform, StudioText.Get("quest.map.per_adventure"), "maxInstancesInAdventure");
			WordsUi.Note(card.transform, StudioText.Get("quest.map.plays_note"));
		}

		private void BoolRow(Transform parent, string label, string field, bool otherwise)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 12f, null, "Row " + field);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, label, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			string hook = draft.HookOf(field);
			if (hook != null)
			{
				TextMeshProUGUI decided = Ui.Text(row.transform, StudioText.Get("quest.map.decided_by", ("hook", hook)), WordsUi.NoteSize, false, "muted", TextAlignmentOptions.MidlineRight);
				decided.name = "Decided by C#";
				decided.richText = false;
				return;
			}
			bool on = draft.Bool(field) ?? otherwise;
			FlowLayout chips = WordsUi.Chips(row.transform, "Choices");
			Ui.Size(chips, ChoicesWidth).minWidth = ChoicesWidth;
			WordsUi.Choice(chips.transform, StudioText.Get("quest.yes"), on, () =>
			{
				draft.Set(field, new JSONBool(true));
				FillBody();
			}).name = field + " yes";
			WordsUi.Choice(chips.transform, StudioText.Get("quest.no"), !on, () =>
			{
				draft.Set(field, new JSONBool(false));
				FillBody();
			}).name = field + " no";
		}

		private void CountRow(Transform parent, string label, string field)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 12f, null, "Row " + field);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, label, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			int count = (int)(draft.Number(field) ?? 1);
			WordsUi.Stepper(row.transform, count.ToString(CultureInfo.InvariantCulture), step =>
			{
				draft.Set(field, new JSONNumber(Math.Max(0, count + step)));
				FillBody();
			}).name = field;
		}

		private void AdvancedSection()
		{
			VerticalLayoutGroup card = WordsUi.Card(body, "As the game reads it");
			UiAnchors.Register("quest.advanced", card);
			WordsUi.Heading(card.transform, StudioText.Get("quest.advanced.heading"));
			WordsUi.Note(card.transform, StudioText.Get("quest.advanced.note"));
			List<string> kept = draft.Quest.Linq.Select(f => f.Key).Where(k => !ShownFields.Contains(k)).ToList();
			if (kept.Count > 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("quest.advanced.kept", ("fields", StudioText.List(kept)))).name = "Kept fields";
			}
			List<string> others = draft.OtherCinematics;
			if (others.Count > 0)
			{
				WordsUi.Note(card.transform, StudioText.Get("quest.advanced.cinematics", ("cinematics", StudioText.List(others)))).name = "Other cinematics";
			}
			TMP_InputField json = WordsUi.TextBox(card.transform, "", CharacterJson.Write(draft.AsGameReads()), null, 420f);
			json.readOnly = true;
			json.name = "Quest JSON";
			FlowLayout buttons = WordsUi.Chips(card.transform, "Advanced buttons");
			WorkbenchUi.Small(buttons.transform, StudioText.Get("quest.advanced.csharp"), OpenCSharp, ButtonKind.Plain, 200f, 40f).name = "The mod's C#";
		}

		/// <summary>The quest's fields the screen's sections show and change; the others are kept as the file has them.</summary>
		public static readonly string[] ShownFields = { "id", "visual", "kindFlag", "encounters", "tags", "revealDistance", "startRevealed", "autoRevealWhenClose", "canReenter", "consumesDay", "canAbandonCombat", "manualVisualState", "maxInstancesInGame", "maxInstancesInAdventure", "dialogs", "results", "cinematics" };

		/// <summary>A picture drawn in a square of PreviewSide (or most), its shape kept and centred in it (nothing drawn when there is none).</summary>
		public static RawImage Preview(Transform parent, (Texture texture, Rect part) picture, string name, float most = PreviewSide)
		{
			RectTransform holder = Ui.Node(name, parent);
			LayoutElement size = Ui.Size(holder, most, most);
			size.minWidth = most;
			size.minHeight = most;
			float width = picture.texture == null ? most : Mathf.Max(1f, picture.texture.width * picture.part.width);
			float height = picture.texture == null ? most : Mathf.Max(1f, picture.texture.height * picture.part.height);
			float scale = most / Mathf.Max(width, height);
			RectTransform drawn = Ui.Node("Picture", holder);
			drawn.anchorMin = drawn.anchorMax = new Vector2(0.5f, 0.5f);
			drawn.sizeDelta = new Vector2(width * scale, height * scale);
			RawImage image = drawn.gameObject.AddComponent<RawImage>();
			image.raycastTarget = false;
			image.texture = picture.texture;
			image.uvRect = picture.part;
			image.enabled = picture.texture != null;
			return image;
		}
	}
}
