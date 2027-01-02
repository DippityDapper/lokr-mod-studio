using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Lokr.Studio.Drafts;
using Lokr.Studio.Items;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The item screen: one of a mod's own items (the game's kind: a map-inventory item), in words: its icon beside its name and description (Writing in), its icon (empty until picked: a picture of the modder's, still or animated, or the game's icon of one of its items), its price, what using it does (nothing, a key item; one of the game's behaviours with its numbers; C# of the mod's own), whether it is used when picked up and on a hero, who uses it (the mod's loot tables and quests), and what the game's ItemRules find. Every change one step of Undo; Save writes it as the game reads it.</summary>
	public sealed class ItemScreen : DraftScreen
	{
		/// <summary>The side of the item's icon beside its name, in canvas units.</summary>
		public const float IconSide = 96f;

		private static readonly Dictionary<string, ItemDraft> kept = new Dictionary<string, ItemDraft>(StringComparer.Ordinal);

		private readonly ItemDraft draft;

		private RectTransform checks;

		/// <summary>The screen of an item being changed (kept while the program runs).</summary>
		public ItemScreen(ItemDraft draft)
		{
			this.draft = draft;
			kept[Key(draft.ModRoot, draft.Id)] = draft;
		}

		/// <summary>The item changed here.</summary>
		public ItemDraft Draft => draft;

		/// <summary>The draft.</summary>
		public override JsonDraft Changing => draft;

		/// <summary>What the bar says.</summary>
		public override string Title => StudioText.Get("item.title", ("item", NameShown()));

		/// <summary>What the checks found last.</summary>
		public List<(bool error, string text)> Found { get; private set; } = new List<(bool, string)>();

		/// <summary>Its name in the language written in, else in English, else its id.</summary>
		public override string NameShown()
		{
			return draft.Text(draft.NameKey, WritingLanguage.Current) ?? draft.Text(draft.NameKey, TextLanguages.English) ?? (draft.Changes != null ? LootTries.ItemName(draft.ModRoot, draft.Id) : draft.Id);
		}

		/// <summary>The draft kept for one of a mod's items, or null.</summary>
		public static ItemDraft Kept(string modRoot, string id)
		{
			return modRoot != null && kept.TryGetValue(Key(modRoot, id), out ItemDraft found) ? found : null;
		}

		/// <summary>The drafts kept for a mod's items.</summary>
		public static IEnumerable<ItemDraft> KeptOf(string modRoot)
		{
			if (string.IsNullOrEmpty(modRoot))
			{
				return new List<ItemDraft>();
			}
			string prefix = Path.GetFullPath(modRoot) + "|";
			return kept.Where(k => k.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(k => k.Value).ToList();
		}

		/// <summary>Forgets every kept draft (tests).</summary>
		public static void ForgetAll()
		{
			kept.Clear();
		}

		/// <summary>Opens one of a mod's items (its kept draft, else read from its file); one that can't be read is said on the bar instead (null).</summary>
		public static ItemScreen Open(StudioApp app, string modRoot, string id)
		{
			ItemDraft found = Kept(modRoot, id);
			if (found == null)
			{
				try
				{
					found = ItemDraft.Open(modRoot, id);
				}
				catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
				{
					app?.LinkBar?.Say(StudioText.Get("item.open_failed", ("item", id), ("why", exception.Message)), true);
					return null;
				}
			}
			ItemScreen screen = new ItemScreen(found);
			app?.Show(screen);
			return screen;
		}

		/// <summary>Opens one of the game's items as the mod's change of it (kept, saved or new).</summary>
		public static ItemScreen Change(StudioApp app, string modRoot, string id)
		{
			ItemScreen screen = new ItemScreen(Kept(modRoot, id) ?? ItemDraft.Change(modRoot, id));
			app?.Show(screen);
			StudioEvents.Raise("item.game_change", ("item", id));
			return screen;
		}

		/// <summary>Registers Save for tutorials.</summary>
		protected override void Registered(ThemedButton save)
		{
			UiAnchors.Register("item.save", save);
		}

		/// <summary>Lays out the item, its icon, its price, what using it does, when it is used, who uses it and the checks.</summary>
		protected override void Cards(RectTransform column)
		{
			NameCard(column);
			IconCard(column);
			PriceCard(column);
			UseCard(column);
			WhenCard(column);
			VerticalLayoutGroup uses = WordsUi.Card(column, "Who uses it");
			WordsUi.Heading(uses.transform, StudioText.Get("item.section.uses"));
			List<string> tables = ItemFiles.Tables(draft.ModRoot).Where(t => Names(t.Id)).Select(t => t.Id).ToList();
			List<string> quests = ContentPickers.QuestsUsingItem(draft.ModRoot, draft.Id);
			Ui.Text(uses.transform, tables.Count == 0 ? StudioText.Get("item.uses.no_tables") : StudioText.Get("item.uses.tables", ("tables", StudioText.List(tables))), WordsUi.TextSize, false, "text").richText = false;
			Ui.Text(uses.transform, quests.Count == 0 ? StudioText.Get("item.uses.no_quests") : StudioText.Get("item.uses.quests", ("quests", StudioText.List(quests))), WordsUi.TextSize, false, "text").richText = false;
			VerticalLayoutGroup card = WordsUi.Card(column, "Checks");
			UiAnchors.Register("item.checks", card);
			WordsUi.Heading(card.transform, StudioText.Get("item.section.checks"));
			checks = (RectTransform)Ui.Column(card.transform, 6f, null, "Check lines").transform;
			FillChecks();
		}

		/// <summary>After a change: the checks.</summary>
		protected override void Refresh()
		{
			FillChecks();
		}

		/// <summary>Gives it an icon of its own from a picture of the modder's file and says so; whether it was given.</summary>
		public bool UseIcon(string path)
		{
			bool given = false;
			UsePicturePath(path, (art, file) =>
			{
				given = draft.UseIconPicture(art) != null;
				if (given)
				{
					Say(StudioText.Get("item.said.icon", ("file", file)));
					StudioEvents.Raise("item.changed", ("part", "icon"));
				}
			});
			FillCards();
			return given;
		}

		/// <summary>Gives it the icon of one of the game's items and says so.</summary>
		public void UseGameIcon(string gameItem)
		{
			string icon = ItemFiles.GameItemOf(gameItem)?.Icon;
			if (icon != null && draft.SetIcon(icon))
			{
				Say(StudioText.Get("item.said.game_icon", ("item", LootTries.ItemName(draft.ModRoot, gameItem))));
				StudioEvents.Raise("item.changed", ("part", "icon"));
			}
			FillCards();
		}

		/// <summary>Makes it work as one of the game's items does and says so.</summary>
		public void UseBehaviour(ItemBehaviour behaviour)
		{
			if (draft.SetBehaviour(behaviour))
			{
				Say(StudioText.Get("item.said.behaviour", ("item", LootTries.ItemName(draft.ModRoot, behaviour.Item.Id))));
				StudioEvents.Raise("item.changed", ("part", "use"));
			}
			FillCards();
		}

		private void NameCard(RectTransform column)
		{
			string language = WritingLanguage.Current;
			VerticalLayoutGroup card = WordsUi.Card(column, "This item");
			HorizontalLayoutGroup head = Ui.Row(card.transform, 10f, null, "Heading");
			head.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI heading = WordsUi.Heading(head.transform, StudioText.Get("item.section.item"));
			Ui.Size(heading, flexibleWidth: 1f).minWidth = 0f;
			WritingSwitch.Build(head.transform, app, draft.ModRoot, 38f, 220f);
			WritingFollower.On(card.gameObject, FillCards);
			if (draft.Changes != null)
			{
				WordsUi.Note(card.transform, StudioText.Get("item.changes_game", ("file", draft.Changes.File)));
				FlowLayout back = WordsUi.Chips(card.transform, "Put back row");
				WorkbenchUi.Small(back.transform, StudioText.Get("item.put_back"), () =>
				{
					draft.PutBack();
					FillCards();
				}, ButtonKind.Plain, 220f, 40f).name = "Put the game's back";
			}
			HorizontalLayoutGroup row = Ui.Row(card.transform, 18f, null, "Icon and name");
			row.childAlignment = TextAnchor.UpperLeft;
			row.childForceExpandWidth = false;
			Picture(row.transform, draft.Icon, IconSide, "Icon");
			VerticalLayoutGroup texts = Ui.Column(row.transform, 6f, null, "Texts");
			Ui.Size(texts, flexibleWidth: 1f).minWidth = 0f;
			WordsUi.Note(texts.transform, StudioText.Get("item.name"));
			TMP_InputField name = UiAnchors.Register("item.name", Ui.TextField(texts.transform, StudioText.Get("item.name_hint"), Words(draft.NameKey, language), text => draft.SetText(draft.NameKey, language, text)));
			name.name = "Item name field";
			WordsUi.Note(texts.transform, StudioText.Get("item.description"));
			TMP_InputField description = UiAnchors.Register("item.description", WordsUi.TextBox(texts.transform, StudioText.Get("item.description_hint"), Words(draft.DescriptionKey, language), text => draft.SetText(draft.DescriptionKey, language, text)));
			description.name = "Item description field";
			WordsUi.Note(texts.transform, StudioText.Get("item.texts_note", ("name", draft.NameKey), ("description", draft.DescriptionKey)));
		}

		private string Words(string key, string language)
		{
			return draft.Text(key, language) ?? (draft.Changes != null && language == TextLanguages.English ? MapBuffs.MapBuffIcons.GameText(draft.ModRoot, key) : null);
		}

		private void IconCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Its icon");
			WordsUi.Heading(card.transform, StudioText.Get("item.section.icon"));
			TextMeshProUGUI said = Ui.Text(card.transform, draft.Icon == null ? StudioText.Get("item.icon.none") : PictureWords(draft.Icon), WordsUi.TextSize, true, "text");
			said.name = "Icon words";
			said.richText = false;
			FlowLayout buttons = WordsUi.Chips(card.transform, "Icon buttons");
			UiAnchors.Register("item.own_icon", WorkbenchUi.Small(buttons.transform, StudioText.Get("item.icon.own"), () => PickPicture((art, file) =>
			{
				if (draft.UseIconPicture(art) != null)
				{
					Say(StudioText.Get("item.said.icon", ("file", file)));
					StudioEvents.Raise("item.changed", ("part", "icon"));
				}
				FillCards();
			}), ButtonKind.Plain, 180f, 40f)).name = "My own picture";
			UiAnchors.Register("item.game_icon", WorkbenchUi.Small(buttons.transform, StudioText.Get("item.icon.game"), PickGameIcon, ButtonKind.Plain, 220f, 40f)).name = "The game's icon of";
			if (draft.Icon != null)
			{
				WorkbenchUi.Small(buttons.transform, StudioText.Get("item.icon.remove"), () =>
				{
					draft.SetIcon(null);
					FillCards();
				}, ButtonKind.Plain, 130f, 40f).name = "No icon";
			}
			WordsUi.Note(card.transform, StudioText.Get("item.icon_note", ("name", draft.OwnIconName)));
		}

		private void PriceCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "Its price");
			WordsUi.Heading(card.transform, StudioText.Get("item.section.price"));
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f, null, "Price row");
			row.childAlignment = TextAnchor.MiddleLeft;
			row.childForceExpandWidth = false;
			TMP_InputField gold = UiAnchors.Register("item.price", Ui.TextField(row.transform, "", draft.Price.ToString(CultureInfo.InvariantCulture), null));
			gold.name = "Price";
			Ui.Size(gold, 120f, 40f);
			gold.onEndEdit.AddListener(text =>
			{
				if (int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed) && draft.SetPrice(typed))
				{
					Say(StudioText.Get("item.said.price", ("gold", Math.Max(0, typed))));
					StudioEvents.Raise("item.changed", ("part", "price"));
				}
			});
			Ui.Text(row.transform, StudioText.Get("item.gold"), WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft).enableWordWrapping = false;
			WordsUi.Note(card.transform, StudioText.Get("item.price_note"));
		}

		private void UseCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "What using it does");
			UiAnchors.Register("item.use", card);
			WordsUi.Heading(card.transform, StudioText.Get("item.section.use"));
			FlowLayout kinds = WordsUi.Chips(card.transform, "Use kinds");
			WordsUi.Choice(kinds.transform, StudioText.Get("item.use.key"), draft.Use == ItemUse.Key, () =>
			{
				draft.SetKeyItem();
				Say(StudioText.Get("item.said.key"));
				FillCards();
			}).name = "A key item";
			UiAnchors.Register("item.use.game", WordsUi.Choice(kinds.transform, StudioText.Get("item.use.game"), draft.Use == ItemUse.Game, () =>
			{
				if (draft.Use != ItemUse.Game)
				{
					UseBehaviour(ItemBehaviour.All.First());
				}
			})).name = "Works like a game item";
			WordsUi.Choice(kinds.transform, StudioText.Get("item.use.csharp"), draft.Use == ItemUse.CSharp, () =>
			{
				draft.SetCSharp(null, null);
				FillCards();
			}).name = "C# of your own";
			switch (draft.Use)
			{
				case ItemUse.Key:
					WordsUi.Note(card.transform, StudioText.Get("item.use.key_note"));
					break;
				case ItemUse.Game:
					WordsUi.Note(card.transform, StudioText.Get("item.use.game_note"));
					FlowLayout behaviours = WordsUi.Chips(card.transform, "Behaviours");
					foreach (ItemBehaviour behaviour in ItemBehaviour.All)
					{
						ItemBehaviour chosen = behaviour;
						WordsUi.Choice(behaviours.transform, LootTries.ItemName(draft.ModRoot, behaviour.Item.Id), draft.Behaviour?.Item.Id == behaviour.Item.Id, () => UseBehaviour(chosen)).name = "Like " + behaviour.Item.Id;
					}
					string description = MapBuffs.MapBuffIcons.GameText(draft.ModRoot, "ITEM_" + draft.Behaviour?.Item.Id + "_DESCRIPTION");
					if (description != null)
					{
						TextMeshProUGUI game = Ui.Text(card.transform, StudioText.Get("item.use.game_says", ("words", GameWords(description))), WordsUi.TextSize, false, "text");
						game.name = "The game's words";
						game.richText = false;
					}
					Numbers(card.transform);
					break;
				default:
					WordsUi.Note(card.transform, StudioText.Get("item.use.csharp_note"));
					HookRow(card.transform, StudioText.Get("item.use.hook"), draft.UseHook, typed => draft.SetCSharp(typed, draft.CanUseHook));
					HookRow(card.transform, StudioText.Get("item.use.can_hook"), draft.CanUseHook, typed => draft.SetCSharp(draft.UseHook, typed));
					FlowLayout csharp = WordsUi.Chips(card.transform, "C# row");
					WorkbenchUi.Small(csharp.transform, StudioText.Get("item.use.open_csharp"), OpenCSharp, ButtonKind.Plain, 200f, 40f).name = "The mod's C#";
					Numbers(card.transform);
					break;
			}
		}

		private void Numbers(Transform card)
		{
			List<(string name, double? number, string config)> numbers = draft.Parameters;
			if (numbers.Count == 0)
			{
				return;
			}
			WordsUi.Note(card, StudioText.Get("item.numbers"));
			foreach ((string name, double? number, string config) in numbers)
			{
				HorizontalLayoutGroup row = Ui.Row(card, 10f, null, "Number " + name);
				row.childAlignment = TextAnchor.MiddleLeft;
				row.childForceExpandWidth = false;
				TextMeshProUGUI label = Ui.Text(row.transform, name, WordsUi.TextSize, true, "text", TextAlignmentOptions.MidlineLeft);
				Ui.Size(label, 220f, 40f);
				string named = name;
				if (config != null)
				{
					Ui.Text(row.transform, StudioText.Get("item.number.config", ("path", config)), WordsUi.TextSize, false, "muted", TextAlignmentOptions.MidlineLeft).richText = false;
					WorkbenchUi.Small(row.transform, StudioText.Get("item.number.own"), () =>
					{
						draft.SetParameter(named, 1);
						FillCards();
					}, ButtonKind.Plain, 150f, 38f).name = "Own number " + name;
					continue;
				}
				TMP_InputField field = Ui.TextField(row.transform, "", number.HasValue ? number.Value.ToString("0.###", CultureInfo.InvariantCulture) : "", null);
				field.name = "Number field " + name;
				Ui.Size(field, 120f, 40f);
				field.onEndEdit.AddListener(text =>
				{
					if (double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double typed) && draft.SetParameter(named, typed))
					{
						Say(StudioText.Get("item.said.number", ("name", named)));
						StudioEvents.Raise("item.changed", ("part", "number"));
					}
				});
			}
		}

		/// <summary>The game's words for one of its items as a line of the screen: its markup taken out, its numbers ({health}) this item's own.</summary>
		public string GameWords(string words)
		{
			string plain = System.Text.RegularExpressions.Regex.Replace(words ?? "", "<[^>]+>", "");
			plain = System.Text.RegularExpressions.Regex.Replace(plain, "\\s*\\n\\s*", " ").Trim();
			foreach ((string name, double? number, string config) in draft.Parameters.Where(p => p.number.HasValue))
			{
				plain = plain.Replace("{" + name + "}", number.Value.ToString("0.###", CultureInfo.InvariantCulture));
			}
			return plain;
		}

		private void HookRow(Transform card, string label, string hook, Action<string> set)
		{
			HorizontalLayoutGroup row = Ui.Row(card, 10f, null, label);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI words = Ui.Text(row.transform, label, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(words, 260f, 40f);
			TMP_InputField field = Ui.TextField(row.transform, StudioText.Get("item.use.hook_hint"), hook ?? "", null);
			field.name = label;
			Ui.Size(field, flexibleWidth: 1f).minWidth = 0f;
			field.onEndEdit.AddListener(typed =>
			{
				set(typed);
				FillCards();
			});
		}

		private void WhenCard(RectTransform column)
		{
			VerticalLayoutGroup card = WordsUi.Card(column, "When it's used");
			WordsUi.Heading(card.transform, StudioText.Get("item.section.when"));
			YesNo(card.transform, StudioText.Get("item.when.picked_up"), draft.UsedWhenPickedUp, on => draft.SetUsedWhenPickedUp(on), "Picked up");
			YesNo(card.transform, StudioText.Get("item.when.on_hero"), draft.UsedOnHero, on => draft.SetUsedOnHero(on), "On a hero");
			WordsUi.Note(card.transform, StudioText.Get("item.when_note"));
		}

		private void YesNo(Transform parent, string words, bool on, Action<bool> set, string name)
		{
			HorizontalLayoutGroup row = Ui.Row(parent, 10f, null, name);
			row.childAlignment = TextAnchor.MiddleLeft;
			TextMeshProUGUI said = Ui.Text(row.transform, words, WordsUi.TextSize, false, "text", TextAlignmentOptions.MidlineLeft);
			Ui.Size(said, flexibleWidth: 1f).minWidth = 0f;
			FlowLayout chips = WordsUi.Chips(row.transform, "Yes or no");
			Ui.Size(chips, 190f);
			WordsUi.Choice(chips.transform, StudioText.Get("item.yes"), on, () =>
			{
				set(true);
				FillCards();
			}).name = name + " yes";
			WordsUi.Choice(chips.transform, StudioText.Get("item.no"), !on, () =>
			{
				set(false);
				FillCards();
			}).name = name + " no";
		}

		private void PickGameIcon()
		{
			List<PickChoice> choices = ItemFiles.Game.Where(i => i.Icon != null).Select(i => new PickChoice { Id = i.Id, Words = LootTries.ItemName(draft.ModRoot, i.Id), Note = i.Icon, Picture = () => Adventures.PictureTextures.Game(i.Icon) }).ToList();
			app?.ShowDialog(new ContentPickDialog(StudioText.Get("item.icon.game_title"), StudioText.Get("item.icon.game_text"), choices, picked =>
			{
				if (picked != null)
				{
					UseGameIcon(picked);
				}
			}, null));
		}

		private void OpenCSharp()
		{
			StudioMod mod = StudioMods.Read(draft.ModRoot);
			if (mod != null)
			{
				app?.Show(new ModPage(mod) { ShowScripts = true });
			}
		}

		private bool Names(string table)
		{
			try
			{
				return LootDraft.Open(draft.ModRoot, table).Json.ToString().Contains("\"id\":\"" + draft.Id + "\"");
			}
			catch (Exception exception) when (exception is FormatException || ModChange.IsFileProblem(exception))
			{
				return false;
			}
		}

		private void FillChecks()
		{
			if (checks == null)
			{
				return;
			}
			Clear(checks);
			Found = ItemChecks.Problems(Content, draft);
			CheckLines(checks, Found, StudioText.Get("item.checks.none"));
		}

		private static string Key(string modRoot, string id)
		{
			return Path.GetFullPath(modRoot) + "|" + id;
		}
	}

	/// <summary>Makes a new item of a mod's own: its name (in English; its id made from it until typed), and what it starts as: a key item (nothing happens when it is used: it answers dialogs asking for it) or working like one of the game's items (its behaviour, numbers and price); its icon is empty until one is picked. Opened on the item screen, not written until saved.</summary>
	public sealed class NewItemDialog : StudioPage
	{
		private readonly string modRoot;

		private string name = "";

		private string id = "";

		private bool idTyped;

		private string worksLike;

		private StudioApp app;

		private TMP_InputField idField;

		private TextMeshProUGUI problem;

		private ThemedButton make;

		private bool example;

		private Examples.ExampleMaking making;

		/// <summary>The dialog for a mod.</summary>
		public NewItemDialog(string modRoot)
		{
			this.modRoot = modRoot;
		}

		/// <summary>Whether it is the Example item (ExampleThings.Item: lantern oil, an animated icon, working like the game's potion), its usual name typed when none was.</summary>
		public bool Example
		{
			get => example;
			set
			{
				example = value;
				if (value && string.IsNullOrWhiteSpace(name))
				{
					(string usual, string _) = Examples.ExampleThings.FreeItem(modRoot, StudioText.Get("examples.item.name"));
					Type(usual);
				}
			}
		}

		/// <summary>The Example being made or made last, or null.</summary>
		public Examples.ExampleMaking Making => making;

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("item.new.title");

		/// <summary>The game's item it starts working like, or null for a key item.</summary>
		public string WorksLike
		{
			get => worksLike;
			set => worksLike = value;
		}

		/// <summary>Lays out the heading, the name, the id, what it starts as, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("item.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("item.new.name"));
			TMP_InputField nameField = UiAnchors.Register("item.new.name", Ui.TextField(panel, StudioText.Get("item.new.name_hint"), name, typed =>
			{
				name = typed ?? "";
				if (!idTyped && idField != null)
				{
					idField.SetTextWithoutNotify(ItemFiles.IdFrom(name, "myItem"));
					id = idField.text;
				}
				Check();
			}));
			nameField.name = "Item name";
			WordsUi.Heading(panel, StudioText.Get("item.new.id"));
			idField = Ui.TextField(panel, StudioText.Get("item.new.id_hint"), id, typed =>
			{
				id = (typed ?? "").Trim();
				idTyped = id.Length > 0;
				Check();
			});
			idField.name = "Item id";
			WordsUi.Heading(panel, StudioText.Get("item.new.start"));
			FlowLayout starts = WordsUi.Chips(panel, "Starts");
			UiAnchors.Register("item.new.key", WordsUi.Choice(starts.transform, StudioText.Get("item.new.key"), worksLike == null && !example, () =>
			{
				worksLike = null;
				example = false;
				app.ShowDialog(this);
			})).name = "A key item";
			foreach (ItemBehaviour behaviour in ItemBehaviour.All)
			{
				string like = behaviour.Item.Id;
				WordsUi.Choice(starts.transform, StudioText.Get("item.new.like", ("item", LootTries.ItemName(modRoot, like))), worksLike == like && !example, () =>
				{
					worksLike = like;
					example = false;
					app.ShowDialog(this);
				}).name = "Like " + like;
			}
			UiAnchors.Register("item.new.example", WordsUi.Choice(starts.transform, StudioText.Get("examples.new.example"), example, () =>
			{
				Example = true;
				app.ShowDialog(this);
			})).name = "An Example";
			WordsUi.Note(panel, example ? StudioText.Get("item.new.example_note") : StudioText.Get("item.new.icon_note"));
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Item problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = UiAnchors.Register("item.new.make", Ui.Button(buttons.transform, making != null && !making.Done ? StudioText.Get("examples.making") : StudioText.Get("item.new.make"), () => Make(), ButtonKind.Primary, 170f));
			make.name = "Make it";
			Ui.Focus(nameField);
			Check();
		}

		/// <summary>Sets the name (and the id made from it, unless one is given), as typing does.</summary>
		public void Type(string typedName, string typedId = null)
		{
			name = typedName ?? "";
			id = typedId ?? ItemFiles.IdFrom(name, "myItem");
			idTyped = typedId != null;
			if (making != null && making.Done)
			{
				making = null;
			}
			Check();
		}

		/// <summary>Makes the item (not saved yet) and opens it on the item screen; why it can't, or null.</summary>
		public string Make()
		{
			string why = Problem();
			if (why != null)
			{
				return why;
			}
			if (example)
			{
				string made = id, typed = name;
				return Examples.ExampleDialogs.Make(app, this, ref making, () => Examples.ExampleThings.Item(modRoot, typed, made), () => ItemScreen.Open(app, modRoot, made), "item.made", ("item", made));
			}
			ItemDraft draft = ItemDraft.New(modRoot, id, worksLike, name);
			app?.CloseDialog();
			app?.Show(new ItemScreen(draft));
			StudioEvents.Raise("item.made", ("item", id));
			return null;
		}

		private string Problem()
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return StudioText.Get("item.new.name_empty");
			}
			string key = ItemFiles.ItemIdProblem(modRoot, id);
			if (key == null && ItemScreen.KeptOf(modRoot).Any(d => d.IsNew && d.Id == id))
			{
				key = "item.new.id_taken";
			}
			switch (key)
			{
				case null: return null;
				case "item.new.id_empty": return StudioText.Get("item.new.id_empty");
				case "item.new.id_letters": return StudioText.Get("item.new.id_letters");
				case "item.new.id_game": return StudioText.Get("item.new.id_game");
				default: return StudioText.Get("item.new.id_taken");
			}
		}

		private void Check()
		{
			string why = making != null && making.Done && making.Problem != null ? making.Problem : Problem();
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
