using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Ironhide.Legends.View.Map;
using Lokr.Studio.Achievements;
using Lokr.Studio.Adventures;
using Lokr.Studio.Comics;
using Lokr.Studio.Drafts;
using Lokr.Studio.Items;
using Lokr.Studio.Markers;
using Lokr.Studio.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>One thing a picker offers: its id (what the file names), its words, whether it is the mod's own, a line about it, and its picture (or none).</summary>
	public sealed class PickChoice
	{
		public string Id;

		public string Words;

		public bool Own;

		public string Note;

		public Func<(Texture texture, Rect part)> Picture;
	}

	/// <summary>The pickers other screens open to name a mod's markers, comics, stores, loot tables, items and achievements (K7's quest screen: its marker, a comic step, a store step; a scenery click's achievement), each a small method: the mod's own first (made on their screens here), then the game's, each with its picture, searched by words; what is picked is handed to the caller as its id. Also what names them: the quests that show a marker or a comic, or sell a table.</summary>
	public static class ContentPickers
	{
		/// <summary>Opens the markers to pick one for a quest's "visual": the mod's own (their default state's picture) and the game's (previewed), or none (null).</summary>
		public static void Marker(StudioApp app, string modRoot, Action<string> picked)
		{
			List<PickChoice> choices = OwnMarkers(modRoot).Select(id => new PickChoice { Id = id, Words = id, Own = true, Note = StudioText.Get("pick.own_marker"), Picture = () => MarkerPicture(modRoot, id) }).ToList();
			choices.AddRange(QuestMarkers.Game.Where(g => !choices.Any(c => c.Id == g)).Select(g => new PickChoice { Id = g, Words = g, Note = StudioText.Get("pick.game_marker"), Picture = () => QuestMarkers.Preview(g) }));
			app?.ShowDialog(new ContentPickDialog(StudioText.Get("pick.marker.title"), StudioText.Get("pick.marker.text"), choices, picked, StudioText.Get("pick.marker.none")));
		}

		/// <summary>Opens the comics to pick one for a quest's comic step: the mod's own (their first page's picture) and the game's (those its quests show).</summary>
		public static void Comic(StudioApp app, string modRoot, Action<string> picked)
		{
			List<PickChoice> choices = OwnComics(modRoot).Select(id => new PickChoice { Id = id, Words = id, Own = true, Note = ComicNote(modRoot, id), Picture = () => ComicPicture(modRoot, id) }).ToList();
			choices.AddRange(GameComics().Where(g => !choices.Any(c => c.Id == g)).Select(g => new PickChoice { Id = g, Words = g, Note = StudioText.Get("pick.game_comic") }));
			app?.ShowDialog(new ContentPickDialog(StudioText.Get("pick.comic.title"), StudioText.Get("pick.comic.text"), choices, picked, null));
		}

		/// <summary>Opens the loot tables to pick what a quest's store step sells (ShowStoreOfTable): the mod's own first, then the game's and other mods', each with what one draw of it sells.</summary>
		public static void Store(StudioApp app, string modRoot, Action<string> picked)
		{
			app?.ShowDialog(new ContentPickDialog(StudioText.Get("pick.store.title"), StudioText.Get("pick.store.text"), Tables(modRoot, true), picked, null));
		}

		/// <summary>Opens the loot tables to pick one a reward draws from.</summary>
		public static void LootTable(StudioApp app, string modRoot, Action<string> picked)
		{
			app?.ShowDialog(new ContentPickDialog(StudioText.Get("pick.loot.title"), StudioText.Get("pick.loot.text"), Tables(modRoot, false), picked, null));
		}

		/// <summary>Opens the items to pick one (a reward, a reply needing it, a loot entry): the mod's own first, then the game's, each with its icon.</summary>
		public static void Item(StudioApp app, string modRoot, Action<string> picked)
		{
			StudioContent content = ContentOf(modRoot);
			OwnPictures pictures = new OwnPictures(modRoot, Path.Combine(modRoot, Art.ArtIcon.Folder, ItemFiles.IconsFolder));
			HashSet<string> own = new HashSet<string>(ItemFiles.Items(modRoot).Select(i => i.Id).Concat(ItemScreen.KeptOf(modRoot).Select(d => d.Id)), StringComparer.Ordinal);
			List<PickChoice> choices = LootTries.ItemIds(content, modRoot).Select(id => new PickChoice
			{
				Id = id,
				Words = LootTries.ItemName(modRoot, id),
				Own = own.Contains(id),
				Note = id,
				Picture = () => Shown(pictures.Shown(LootTries.Icon(content, modRoot, id)))
			}).OrderBy(c => c.Own ? 0 : 1).ToList();
			app?.ShowDialog(new ContentPickDialog(StudioText.Get("pick.item.title"), StudioText.Get("pick.item.text"), choices, picked, null));
		}

		/// <summary>Opens the achievements to pick one a scenery click or a quest step gives: the mod's own (with their icons) and the game's.</summary>
		public static void Achievement(StudioApp app, string modRoot, Action<string> picked)
		{
			OwnPictures pictures = new OwnPictures(modRoot, Path.Combine(modRoot, Art.ArtIcon.Folder, AchievementFiles.IconsFolder));
			List<PickChoice> choices = OwnAchievements(modRoot).Select(id =>
			{
				AchievementDraft kept = AchievementScreen.Kept(modRoot, id);
				string icon = kept?.IconShown ?? Icon(modRoot, id);
				return new PickChoice { Id = id, Words = kept?.Text("ACHIEVEMENT_" + id + "_NAME", Texts.TextLanguages.English) ?? Texts.ModTexts.Read(modRoot).Get("ACHIEVEMENT_" + id + "_NAME", Texts.TextLanguages.English) ?? id, Own = true, Note = id, Picture = () => Shown((kept?.Pictures ?? pictures).Shown(icon)) };
			}).ToList();
			choices.AddRange(AchievementFiles.GameIds(ContentOf(modRoot)).OrderBy(g => g, StringComparer.Ordinal).Select(g => new PickChoice { Id = g, Words = MapBuffs.MapBuffIcons.GameText(modRoot, "ACHIEVEMENT_" + g + "_NAME") ?? g, Note = StudioText.Get("pick.game_achievement", ("id", g)) }));
			app?.ShowDialog(new ContentPickDialog(StudioText.Get("pick.achievement.title"), StudioText.Get("pick.achievement.text"), choices, picked, null));
		}

		/// <summary>Opens the game's items to pick one the mod changes.</summary>
		public static void GameItemToChange(StudioApp app, string modRoot, Action<string> picked)
		{
			StudioContent content = ContentOf(modRoot);
			OwnPictures pictures = new OwnPictures(modRoot, Path.Combine(modRoot, Art.ArtIcon.Folder, ItemFiles.IconsFolder));
			List<PickChoice> choices = ItemFiles.Game.Select(item => new PickChoice { Id = item.Id, Words = LootTries.ItemName(modRoot, item.Id), Note = item.Id, Picture = () => Shown(pictures.Shown(LootTries.Icon(content, modRoot, item.Id))) }).ToList();
			app?.ShowDialog(new ContentPickDialog(StudioText.Get("pick.change_item.title"), StudioText.Get("pick.change_item.text"), choices, picked, null));
		}

		/// <summary>Opens the game's loot tables (stores' shelves among them) to pick one the mod changes.</summary>
		public static void GameTableToChange(StudioApp app, string modRoot, Action<string> picked)
		{
			List<PickChoice> choices = ItemFiles.GameTables.Select(t => t.table["id"].Value).Distinct().Select(id => new PickChoice { Id = id, Words = id, Note = StudioText.Get("pick.loot.note") }).ToList();
			app?.ShowDialog(new ContentPickDialog(StudioText.Get("pick.change_loot.title"), StudioText.Get("pick.change_loot.text"), choices, picked, null));
		}

		/// <summary>The mod's own markers (saved, and new ones not saved yet), by name.</summary>
		public static List<string> OwnMarkers(string modRoot)
		{
			return ScenarioFiles.Of(modRoot, ModMarkers.File).Select(f => f.Id).Concat(MarkerScreen.KeptOf(modRoot).Where(d => d.IsNew).Select(d => d.Id)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		/// <summary>The mod's own comics (saved, and new ones not saved yet), by name.</summary>
		public static List<string> OwnComics(string modRoot)
		{
			return ScenarioFiles.Of(modRoot, ModComics.File).Select(f => f.Id).Concat(ComicScreen.KeptOf(modRoot).Where(d => d.IsNew).Select(d => d.Id)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		/// <summary>The mod's own achievements (saved, and new ones not saved yet), by id.</summary>
		public static List<string> OwnAchievements(string modRoot)
		{
			return AchievementFiles.Of(modRoot).Select(f => f.Id).Concat(AchievementScreen.KeptOf(modRoot).Where(d => d.IsNew).Select(d => d.Id)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		/// <summary>The states a marker has, for a quest's marker step: a mod's own marker's (its marker.json, as the game reads it), else the game's states its quests set.</summary>
		public static List<string> MarkerStates(string modRoot, string marker)
		{
			MarkerDraft kept = MarkerScreen.Kept(modRoot, marker);
			if (kept != null)
			{
				return kept.States.Select(s => s.name).ToList();
			}
			if (OwnMarkers(modRoot).Contains(marker))
			{
				try
				{
					return MarkerDraft.Open(modRoot, marker).States.Select(s => s.name).ToList();
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					return ModMarkers.GameStates.ToList();
				}
			}
			return QuestSteps.MarkerStates.ToList();
		}

		/// <summary>A mod's own marker's picture as a picker shows it (its default state's, else its first state's, still or the first frame), or none.</summary>
		public static (Texture texture, Rect part) MarkerPicture(string modRoot, string marker)
		{
			MarkerDraft draft = MarkerScreen.Kept(modRoot, marker) ?? Read(() => MarkerDraft.Open(modRoot, marker));
			ModMarkers.State state = draft?.States.FirstOrDefault(s => s.name == "default" && (s.picture ?? s.into) != null) ?? draft?.States.FirstOrDefault(s => (s.picture ?? s.into) != null);
			return state == null ? (null, new Rect(0f, 0f, 1f, 1f)) : Shown(draft.Pictures.Shown(state.picture ?? state.into));
		}

		/// <summary>A mod's own comic's first page's picture, or none.</summary>
		public static (Texture texture, Rect part) ComicPicture(string modRoot, string comic)
		{
			ComicDraft draft = ComicScreen.Kept(modRoot, comic) ?? Read(() => ComicDraft.Open(modRoot, comic));
			ModComics.Page first = draft?.Pages.FirstOrDefault();
			string name = first?.picture ?? first?.panels.FirstOrDefault();
			return name == null ? (null, new Rect(0f, 0f, 1f, 1f)) : Shown(draft.Pictures.Shown(name));
		}

		/// <summary>The comics the game's own quests show (their ShowComic steps), by name.</summary>
		public static List<string> GameComics()
		{
			return QuestFiles.Game.Select(q => q.Definition).Where(d => d != null).SelectMany(Helpers).Where(s => s["helper"].Value == "ShowComic" && s.HasKey("args") && s["args"].IsArray && s["args"].Count > 0).Select(s => s["args"][0].Value).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		/// <summary>The mod's quests (by id) whose JSON a test passes.</summary>
		public static List<string> QuestsNaming(string modRoot, Func<JSONNode, bool> names)
		{
			List<string> found = new List<string>();
			foreach (ModQuest quest in QuestFiles.Of(modRoot).Where(q => !q.ChangesGame).GroupBy(q => q.Path).Select(g => g.First()))
			{
				JSONNode file = ItemFiles.ReadFile(quest.Path);
				if (file == null)
				{
					continue;
				}
				foreach (JSONNode each in file.IsArray ? file.Children : new[] { file })
				{
					if (each.IsObject && names(each))
					{
						found.Add(each.HasKey("id") ? each["id"].Value : Path.GetFileNameWithoutExtension(quest.Path));
					}
				}
			}
			return found.Distinct().ToList();
		}

		/// <summary>The mod's quests showing a comic (a {"comic": name} step or the ShowComic helper naming it).</summary>
		public static List<string> QuestsShowingComic(string modRoot, string comic)
		{
			return QuestsNaming(modRoot, q => Nodes(q).Any(n => n.IsObject && (n.HasKey("comic") && n["comic"].IsString && n["comic"].Value == comic || n.HasKey("helper") && n["helper"].Value == "ShowComic" && n.HasKey("args") && n["args"].IsArray && n["args"].Count > 0 && n["args"][0].Value == comic)));
		}

		/// <summary>The mod's quests selling a loot table in a store (the ShowStoreOfTable helper naming it) or drawing a reward from it.</summary>
		public static List<string> QuestsUsingTable(string modRoot, string table)
		{
			return QuestsNaming(modRoot, q => Nodes(q).Any(n => n.IsObject && (n.HasKey("helper") && n["helper"].Value == "ShowStoreOfTable" && n.HasKey("args") && n["args"].IsArray && n["args"].Count > 0 && n["args"][0].Value == table || n.HasKey("type") && n["type"].Value == "itemList" && n.HasKey("id") && n["id"].Value == table)));
		}

		/// <summary>The mod's quests naming an item (a reward's or a reply's itemId or item).</summary>
		public static List<string> QuestsUsingItem(string modRoot, string item)
		{
			return QuestsNaming(modRoot, q => Nodes(q).Any(n => n.IsObject && (n.HasKey("itemId") && n["itemId"].Value == item || n.HasKey("item") && n["item"].IsString && n["item"].Value == item)));
		}

		/// <summary>A picture read for a picker: its first frame's texture and part.</summary>
		public static (Texture texture, Rect part) Shown(ShownPicture shown)
		{
			return shown == null || shown.First == null ? (null, new Rect(0f, 0f, 1f, 1f)) : (shown.First, shown.Part);
		}

		private static List<PickChoice> Tables(string modRoot, bool store)
		{
			StudioContent content = ContentOf(modRoot);
			HashSet<string> own = new HashSet<string>(ItemFiles.Tables(modRoot).Select(t => t.Id).Concat(LootScreen.KeptOf(modRoot).Select(d => d.Id)), StringComparer.Ordinal);
			return LootTries.TableIds(content, modRoot).Select(id => new PickChoice { Id = id, Words = id, Own = own.Contains(id), Note = store ? StudioText.Get("pick.store.note") : StudioText.Get("pick.loot.note") }).OrderBy(c => c.Own ? 0 : 1).ToList();
		}

		private static string ComicNote(string modRoot, string comic)
		{
			ComicDraft draft = ComicScreen.Kept(modRoot, comic) ?? Read(() => ComicDraft.Open(modRoot, comic));
			return draft == null ? StudioText.Get("pick.own_comic") : StudioText.Plural("pick.comic_pages", draft.Pages.Count);
		}

		private static string Icon(string modRoot, string id)
		{
			try
			{
				AchievementDraft draft = AchievementDraft.Open(modRoot, id);
				return draft.IconShown;
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				return null;
			}
		}

		private static T Read<T>(Func<T> open) where T : class
		{
			try
			{
				return open();
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				return null;
			}
		}

		private static StudioContent ContentOf(string modRoot)
		{
			return string.IsNullOrEmpty(modRoot) ? null : WorkbenchSession.ContentOf(Path.GetDirectoryName(Path.GetFullPath(modRoot).TrimEnd(Path.DirectorySeparatorChar)), null);
		}

		private static IEnumerable<JSONNode> Helpers(JSONNode node)
		{
			return Nodes(node).Where(n => n.IsObject && n.HasKey("helper") && n["helper"].IsString);
		}

		private static IEnumerable<JSONNode> Nodes(JSONNode node)
		{
			if (node == null)
			{
				yield break;
			}
			yield return node;
			if (node.IsObject || node.IsArray)
			{
				foreach (JSONNode child in node.Children)
				{
					foreach (JSONNode inner in Nodes(child))
					{
						yield return inner;
					}
				}
			}
		}
	}

	/// <summary>A list to pick one of a mod's or the game's things from (markers, comics, stores, loot tables, items, achievements): the mod's own first under Yours, then the game's, each with its picture where it has one and a line about it, searched by words of its name or id; Use picks it and closes; None (when offered) picks nothing (null).</summary>
	public sealed class ContentPickDialog : StudioPage
	{
		/// <summary>The most the list shows at once (type to narrow).</summary>
		public const int MostShown = 40;

		private readonly string heading;

		private readonly string text;

		private readonly List<PickChoice> choices;

		private readonly Action<string> picked;

		private readonly string none;

		private RectTransform rows;

		private StudioApp app;

		/// <summary>The dialog: its heading, what it is for, the choices, what is done with the one picked, and the words of None (null: not offered).</summary>
		public ContentPickDialog(string heading, string text, List<PickChoice> choices, Action<string> picked, string none)
		{
			this.heading = heading;
			this.text = text;
			this.choices = choices ?? new List<PickChoice>();
			this.picked = picked;
			this.none = none;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => heading;

		/// <summary>The words searched for.</summary>
		public string Search { get; private set; } = "";

		/// <summary>Every choice it has.</summary>
		public IReadOnlyList<PickChoice> Choices => choices;

		/// <summary>The choices it shows now.</summary>
		public List<PickChoice> Shown => choices.Where(c => (Search ?? "").Split(' ').Where(w => w.Length > 0).All(w => (c.Words ?? "").IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0 || (c.Id ?? "").IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)).Take(MostShown).ToList();

		/// <summary>Lays out the heading, the search box, the list, and None and Close.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, heading, 32f, true);
			Ui.Text(panel, text, WordsUi.TextSize, false, "muted");
			TMP_InputField field = Ui.TextField(panel, StudioText.Get("quest.pick.search_hint"), Search, typed =>
			{
				Search = typed ?? "";
				Fill();
			});
			field.name = "Search";
			ScrollRect list = Ui.List(panel, out RectTransform column, 8f);
			Ui.Size(list, -1f, 420f, flexibleWidth: 1f);
			rows = column;
			Fill();
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			if (none != null)
			{
				Ui.Button(buttons.transform, none, () => Use(null), ButtonKind.Plain, 200f).name = "None";
			}
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.close"), app.CloseDialog, ButtonKind.Plain, 170f).name = "Close";
			Ui.Focus(field);
		}

		/// <summary>Picks a choice by id (null: none) and closes.</summary>
		public void Use(string id)
		{
			app?.CloseDialog();
			picked?.Invoke(id);
		}

		private void Fill()
		{
			if (rows == null)
			{
				return;
			}
			DraftScreen.Clear(rows);
			List<PickChoice> shown = Shown;
			bool ownHeading = false;
			bool gameHeading = false;
			foreach (PickChoice choice in shown)
			{
				if (choice.Own && !ownHeading)
				{
					WordsUi.Heading(rows, StudioText.Get("pick.yours"));
					ownHeading = true;
				}
				if (!choice.Own && !gameHeading)
				{
					WordsUi.Heading(rows, StudioText.Get("pick.games"));
					gameHeading = true;
				}
				string use = choice.Id;
				HorizontalLayoutGroup row = Ui.Row(rows, 12f, null, "Pick " + choice.Id);
				row.childAlignment = TextAnchor.MiddleLeft;
				QuestScreen.Preview(row.transform, choice.Picture == null ? (null, new Rect(0f, 0f, 1f, 1f)) : choice.Picture(), "Picture", 56f);
				VerticalLayoutGroup words = Ui.Column(row.transform, 2f, null, "Words");
				Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
				TextMeshProUGUI name = Ui.Text(words.transform, choice.Words ?? choice.Id, WordsUi.TextSize, true, "text");
				name.richText = false;
				if (!string.IsNullOrEmpty(choice.Note))
				{
					TextMeshProUGUI note = Ui.Text(words.transform, choice.Note, WordsUi.NoteSize, false, "muted");
					note.richText = false;
				}
				Ui.Button(row.transform, StudioText.Get("common.use"), () => Use(use), ButtonKind.Primary, 120f).name = "Use " + choice.Id;
			}
			if (shown.Count == 0)
			{
				WordsUi.Note(rows, StudioText.Get("pick.nothing"));
			}
		}
	}
}
