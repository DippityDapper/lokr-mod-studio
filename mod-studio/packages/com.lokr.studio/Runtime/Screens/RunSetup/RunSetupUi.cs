using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The pieces the test controls (profiles, Go to, Run) share: their headings, notes and card rows, number fields, a selected card's tint, the words for why the game didn't do something (the game's reason codes worded in the language in use), and the check of a test profile's name.</summary>
	public static class RunSetupUi
	{
		/// <summary>The text size of a section's heading.</summary>
		public const float HeadingSize = 24f;

		/// <summary>The text size of a row's name.</summary>
		public const float RowSize = 20f;

		/// <summary>The text size of notes and details.</summary>
		public const float NoteSize = 19f;

		/// <summary>The most letters a test profile's name has.</summary>
		public const int LongestName = 40;

		/// <summary>A section's heading.</summary>
		public static TextMeshProUGUI Heading(Transform parent, string text)
		{
			return Ui.Text(parent, text, HeadingSize, true, "text");
		}

		/// <summary>A note in the muted colour.</summary>
		public static TextMeshProUGUI Note(Transform parent, string text)
		{
			return Ui.Text(parent, text, NoteSize, false, "muted");
		}

		/// <summary>A compact card with its name (and a detail under it, when given) on the left, each on one line ending in "…" when short of room (the whole text kept, for a tooltip), so every card is one RowPitch tall; returns the row to put its buttons in, after the words.</summary>
		public static HorizontalLayoutGroup CardRow(Transform parent, string name, string detail, out VerticalLayoutGroup card)
		{
			card = Ui.Card(parent, Ui.Pad(16, 12, 8, 10), 2f);
			HorizontalLayoutGroup row = Ui.Row(card.transform, 10f);
			VerticalLayoutGroup words = Ui.Column(row.transform, 0f);
			Ui.Size(words, flexibleWidth: 1f).minWidth = 0f;
			OneLine(Ui.Text(words.transform, name, RowSize, true));
			if (!string.IsNullOrEmpty(detail))
			{
				OneLine(Ui.Text(words.transform, detail, NoteSize - 1f, false, "muted"));
			}
			return row;
		}

		/// <summary>Keeps a wrapping text to at most a number of lines, its last ending in "…" when it has more (the whole text kept, for the tooltip), as tall as the lines it shows (TextLines); returns it.</summary>
		public static TextMeshProUGUI AtMost(TextMeshProUGUI text, int lines)
		{
			TextLines.Cap(text, lines);
			return text;
		}

		/// <summary>Keeps a text on one line, ending in "…" when short of room (its whole text kept, for a tooltip); returns it.</summary>
		public static TextMeshProUGUI OneLine(TextMeshProUGUI text)
		{
			text.enableWordWrapping = false;
			text.overflowMode = TextOverflowModes.Ellipsis;
			Ui.Size(text).minWidth = 0f;
			return text;
		}

		/// <summary>A compact button of a row (WorkbenchUi.Small, 44 high).</summary>
		public static ThemedButton Small(Transform parent, string text, Action click, ButtonKind kind = ButtonKind.Plain, float width = 90f)
		{
			return WorkbenchUi.Small(parent, text, click, kind, width, 44f);
		}

		/// <summary>A field for a whole number, of a width kept whatever is typed (a long number scrolls inside it), with a hint (from StudioText, shrunk to fit: FitHint) while empty.</summary>
		public static TMP_InputField NumberField(Transform parent, string hint, string value, float width, Action<string> changed = null)
		{
			TMP_InputField field = Ui.TextField(parent, hint, value, changed);
			field.contentType = TMP_InputField.ContentType.IntegerNumber;
			Keep(field, width);
			FitHint(field);
			return field;
		}

		/// <summary>A field for text of a width kept whatever is typed (flexible when width is negative), with a hint (from StudioText, shrunk to fit: FitHint) while empty.</summary>
		public static TMP_InputField Field(Transform parent, string hint, string value, float width, Action<string> changed = null)
		{
			TMP_InputField field = Ui.TextField(parent, hint, value, changed);
			if (width > 0f)
			{
				Keep(field, width);
			}
			else
			{
				LayoutElement size = Ui.Size(field, 100f, 56f, 1f);
				size.minWidth = 0f;
				size.layoutPriority = 2;
			}
			FitHint(field);
			return field;
		}

		/// <summary>Keeps a field at a width: its own size given before the field's (TMP_InputField asks for its text's width, so a long number widened it and moved the row's other pieces).</summary>
		private static void Keep(TMP_InputField field, float width)
		{
			LayoutElement size = Ui.Size(field, width, 56f);
			size.minWidth = width;
			size.layoutPriority = 2;
		}

		/// <summary>The smallest a field's hint is shrunk to before it ends in "…", in canvas units.</summary>
		public const float LeastHintSize = 15f;

		/// <summary>Lets a field's hint shrink to fit the field (down to LeastHintSize) before it ends in "…", so a longer language's hint still reads whole; returns the field.</summary>
		public static TMP_InputField FitHint(TMP_InputField field)
		{
			if (field != null && field.placeholder is TMP_Text hint)
			{
				hint.fontSizeMax = hint.fontSize;
				hint.fontSizeMin = LeastHintSize;
				hint.enableAutoSizing = true;
			}
			return field;
		}

		/// <summary>What is wrong with a whole number typed for a field taking least to most, in words (a piece of a sentence), or null when it is one: empty (empty's words), not a whole number or out of range (the range said).</summary>
		public static string NumberProblem(string typed, int least, int most, string empty)
		{
			string trimmed = (typed ?? "").Trim();
			if (trimmed.Length == 0)
			{
				return empty;
			}
			int? value = Number(trimmed);
			return value == null || value.Value < least || value.Value > most ? StudioText.Get("run.number_range", ("least", least.ToString("N0", System.Globalization.CultureInfo.CurrentCulture)), ("most", most.ToString("N0", System.Globalization.CultureInfo.CurrentCulture))) : null;
		}

		/// <summary>The height a compact card of a name and a detail takes in a list, with the list's spacing, in canvas units (lists are sized to whole rows).</summary>
		public const float RowPitch = 76f;

		/// <summary>The height of a list showing a number of whole compact cards, in canvas units (the list's own room under its last card included, so that many never scroll).</summary>
		public static float Rows(int rows)
		{
			return rows * RowPitch;
		}

		/// <summary>How much of the theme's accent tints a picked choice's face.</summary>
		public const float PickedTint = 0.3f;

		/// <summary>Shows a choice button (a section, a kind, a difficulty, a slot) as picked, sunken, its face tinted with the theme's accent and its label in the theme's deep blue, never underlined like a link, or as not picked, a plain button; never in an action's colours.</summary>
		public static void Picked(ThemedButton button, bool picked)
		{
			if (button == null)
			{
				return;
			}
			StudioTheme theme = StudioTheme.Current;
			WorkbenchPage.Face(button, ButtonKind.Plain);
			if (picked)
			{
				button.normalSprite = theme.SpriteOf("button_pressed");
				button.labelColor = theme.ColorOf("slotNumber");
				if (button.interactable)
				{
					button.image.sprite = button.normalSprite;
					button.label.color = button.labelColor;
				}
			}
			button.image.color = picked ? Color.Lerp(Color.white, theme.ColorOf("accent"), PickedTint) : Color.white;
			button.label.fontStyle = TMPro.FontStyles.Normal;
		}

		/// <summary>A suggested name made fit for a test profile: only the letters, digits, spaces, - and _ it has, spaces run together, at most LongestName.</summary>
		public static string FitName(string suggested)
		{
			string kept = new string((suggested ?? "").Where(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_').ToArray());
			kept = System.Text.RegularExpressions.Regex.Replace(kept, " +", " ").Trim();
			return kept.Length > LongestName ? kept.Substring(0, LongestName).Trim() : kept;
		}

		/// <summary>Shows a card as chosen (or back to plain): Ui.Picked.</summary>
		public static void Chosen(Component card, bool chosen)
		{
			Image back = card == null ? null : card.GetComponent<Image>();
			if (back != null)
			{
				Ui.Picked(back, chosen);
			}
		}

		/// <summary>A whole number as typed, or null when it isn't one.</summary>
		public static int? Number(string typed)
		{
			return int.TryParse((typed ?? "").Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int value) ? value : (int?)null;
		}

		/// <summary>Why the game didn't do what was asked, in words in the language in use: its reason codes for the test controls (read by GameRefusal) worded here with their values (thing names what was asked for when the game gave none), anything else as GameRefusal.Fallback says it (the game's English words, an older game's words, or the link's own).</summary>
		public static string Why(GameReply reply, string thing = null, string name = null)
		{
			if (reply == null)
			{
				return StudioText.Get("link.why.unsaid");
			}
			GameRefusal refusal = GameRefusal.Of(reply);
			return refusal == null ? null : Known(refusal, thing, name) ?? refusal.Words();
		}

		/// <summary>A test control's refusal in words when its code is one of the test controls' (thing and name filling in what the game didn't name), else null.</summary>
		public static string Known(GameRefusal refusal, string thing, string name)
		{
			if (refusal == null || !refusal.FromGame || refusal.Code == null)
			{
				return null;
			}
			string Value(string key, string fallback) => refusal.Value(key, fallback) ?? "";
			switch (refusal.Code)
			{
				case "notTestProfile":
					return StudioText.Get("testing.why.not_test_profile");
				case "inTestFight":
					return StudioText.Get("testing.why.in_test_fight");
				case "busy":
					return StudioText.Get("testing.why.busy");
				case "inFight":
					return StudioText.Get("testing.why.in_fight");
				case "mapBusy":
					return StudioText.Get("testing.why.map_busy");
				case "notOnMap":
					return StudioText.Get("testing.why.not_on_map");
				case "noRun":
				case "notInRun":
					return StudioText.Get("testing.why.not_in_run");
				case "nothingToSkip":
				case "noCinematic":
					return StudioText.Get("testing.why.no_cutscene");
				case "nothingSaved":
					return StudioText.Get("testing.why.nothing_saved");
				case "inventoryFull":
					return StudioText.Get("testing.why.inventory_full");
				case "partyFull":
					return StudioText.Get("testing.why.party_full");
				case "badParty":
					return StudioText.Get("testing.why.bad_party", ("most", RunDialog.PartySize));
				case "notInParty":
					return StudioText.Get("testing.why.not_in_party", ("hero", Value("hero", thing)));
				case "badLevel":
				case "unknownPick":
					return StudioText.Get("testing.why.bad_level", ("level", Value("level", thing)));
				case "badValue":
					return StudioText.Get("testing.why.bad_value");
				case "badSize":
					return StudioText.Get("testing.why.bad_size", ("least", RunDialog.SmallestSide), ("most", RunDialog.LargestSide));
				case "badName":
					return Value("name", name ?? thing).Trim().Length > LongestName ? StudioText.Get("testing.name.long", ("most", LongestName)) : StudioText.Get("testing.why.bad_name");
				case "profileExists":
				case "exists":
					return StudioText.Get("testing.why.exists", ("name", Value("name", name ?? thing)));
				case "profileInUse":
				case "inUse":
					return StudioText.Get("testing.why.in_use", ("name", Value("name", name ?? thing)));
				case "cantWrite":
					return CantWrite(refusal);
				case "unknownProfile":
				case "unknownSnapshot":
					return StudioText.Get("testing.why.unknown", ("thing", Value("name", thing)));
				case "unknownAdventure":
					return StudioText.Get("testing.why.unknown", ("thing", Value("adventure", thing)));
				case "unknownHero":
					return StudioText.Get("testing.why.unknown", ("thing", Value("hero", thing)));
				case "unknownItem":
					return StudioText.Get("testing.why.unknown", ("thing", Value("item", thing)));
				case "unknownNode":
					return StudioText.Get("testing.why.unknown", ("thing", Value("node", thing)));
				case "unknownAchievement":
					return StudioText.Get("testing.why.unknown", ("thing", Value("achievement", thing)));
				case "unknownQuest":
					return StudioText.Get("testing.why.unknown", ("thing", Value("quest", thing)));
				case "unknownDifficulty":
					return StudioText.Get("testing.why.unknown", ("thing", Value("difficulty", thing)));
				case "unknownAtlas":
					return StudioText.Get("testing.why.unknown_atlas", ("atlas", thing ?? Value("atlas", "")), ("pages", StudioText.List(GameState.Strings(refusal.ValueNode("pages")))));
				case "unknownMap":
					return StudioText.Get("testing.why.unknown_map", ("map", Value("map", thing)));
				case "noProfile":
					return StudioText.Get("testing.why.no_profile");
				case "badSeed":
					return StudioText.Get("testing.why.bad_seed", ("seed", Value("seed", "")));
				case "unknown":
					return thing == null ? StudioText.Get("testing.why.unknown_thing") : StudioText.Get("testing.why.unknown", ("thing", thing));
				case "unknownDo":
				case "unknownWhere":
				case "unknownWhat":
				case "unknownKind":
					return StudioText.Get("testing.why.older_game");
				default:
					return null;
			}
		}

		/// <summary>The game's cantWrite refusal in words: the folders the computer won't let it change, each named from its StudioProfiles/ folder on ("in its data folder"; a folder elsewhere by its whole path), nothing changed, and how to let it.</summary>
		private static string CantWrite(GameRefusal refusal)
		{
			JSONNode listed = refusal.ValueNode("folders");
			List<string> folders = listed != null && listed.IsArray ? listed.Children.Select(f => f.Value).ToList() : new List<string> { refusal.Value("folder", "") };
			List<string> named = folders.Select(f =>
			{
				string path = (f ?? "").Replace('\\', '/');
				int at = path.LastIndexOf("/" + ProfilesFolder + "/", StringComparison.Ordinal);
				return at < 0 ? null : path.Substring(at + 1);
			}).ToList();
			return named.All(n => n != null) ? StudioText.Get("testing.why.cant_write", ("folders", StudioText.List(named))) : StudioText.Get("testing.why.cant_write_path", ("folders", StudioText.List(folders)));
		}

		/// <summary>The folder of the game's data its test profiles are kept in.</summary>
		public const string ProfilesFolder = "StudioProfiles";

		/// <summary>The sentence a refused request shows: can't, and why.</summary>
		public static string Cant(GameReply reply, string thing = null, string name = null)
		{
			return StudioText.Sentence(StudioText.Get("testing.cant", ("why", Why(reply, thing, name))));
		}

		/// <summary>What is wrong with a name for a new test profile, in words (a piece of a sentence), or null when it can be one (the game's rule: letters, digits, spaces, - and _, at most LongestName, not throwaway nor game), or a name taken already (case aside).</summary>
		public static string NameProblem(string name, IEnumerable<string> taken)
		{
			string trimmed = (name ?? "").Trim();
			if (trimmed.Length == 0)
			{
				return StudioText.Get("testing.name.empty");
			}
			if (trimmed.Length > LongestName)
			{
				return StudioText.Get("testing.name.long", ("most", LongestName));
			}
			if (trimmed.Any(c => !(char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_')))
			{
				return StudioText.Get("testing.why.bad_name");
			}
			if (string.Equals(trimmed, ProfileKinds.Throwaway, StringComparison.OrdinalIgnoreCase) || string.Equals(trimmed, ProfileKinds.Game, StringComparison.OrdinalIgnoreCase))
			{
				return StudioText.Get("testing.name.reserved", ("name", trimmed));
			}
			if ((taken ?? Enumerable.Empty<string>()).Any(t => string.Equals(t, trimmed, StringComparison.OrdinalIgnoreCase)))
			{
				return StudioText.Get("testing.why.exists", ("name", trimmed));
			}
			return null;
		}

		/// <summary>What is wrong with a name for a snapshot, in words (a piece of a sentence), or null when it can be one (the game's rule for names: letters, digits, spaces, - and _, at most LongestName).</summary>
		public static string SnapshotNameProblem(string name)
		{
			string trimmed = (name ?? "").Trim();
			if (trimmed.Length == 0)
			{
				return StudioText.Get("testing.name.empty");
			}
			if (trimmed.Length > LongestName)
			{
				return StudioText.Get("testing.name.long", ("most", LongestName));
			}
			if (trimmed.Any(c => !(char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_')))
			{
				return StudioText.Get("run.snapshot_bad_name");
			}
			return null;
		}

		/// <summary>A time the game wrote (ISO 8601), as this computer's local date and time, or as written when it isn't one.</summary>
		public static string When(string written)
		{
			if (string.IsNullOrEmpty(written))
			{
				return written;
			}
			return DateTime.TryParse(written, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime time) ? (time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) : written;
		}

		/// <summary>Takes everything under a rectangle away (hidden now, destroyed at the frame's end; at once outside Play mode).</summary>
		public static void Clear(Transform rect)
		{
			for (int i = rect.childCount - 1; i >= 0; i--)
			{
				GameObject child = rect.GetChild(i).gameObject;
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
	}

	/// <summary>The choices the test controls offer, as picker items (PickerItem: its id, its name in the game's words, a detail): the adventures, items, roster heroes and achievements of the game's content with a mods folder's; For reads them once per mods folder a session.</summary>
	public sealed class RunChoices
	{
		private static string cachedFolder;

		private static RunChoices cached;

		/// <summary>The adventures, in the game's order.</summary>
		public List<PickerItem> Adventures { get; } = new List<PickerItem>();

		/// <summary>The items, by name.</summary>
		public List<PickerItem> Items { get; } = new List<PickerItem>();

		/// <summary>The roster's heroes, the legends then the companions.</summary>
		public List<PickerItem> Heroes { get; } = new List<PickerItem>();

		/// <summary>How many levels each hero's line has, by roster id (3 when the content doesn't tell).</summary>
		public Dictionary<string, int> Levels { get; } = new Dictionary<string, int>();

		/// <summary>The achievements, in the game's order.</summary>
		public List<PickerItem> Achievements { get; } = new List<PickerItem>();

		/// <summary>The map nodes of each adventure read so far (its quest assigner's), by adventure id.</summary>
		public Dictionary<string, List<string>> Maps { get; } = new Dictionary<string, List<string>>(StringComparer.Ordinal);

		private ContentCatalogue catalogue;

		/// <summary>The map nodes an adventure's run can be jumped to, as its content names them (read when first asked for); none when not known.</summary>
		public IReadOnlyList<string> MapNodes(string adventure)
		{
			if (string.IsNullOrEmpty(adventure))
			{
				return new string[0];
			}
			if (!Maps.TryGetValue(adventure, out List<string> nodes))
			{
				nodes = catalogue?.MapNodes(adventure) ?? new List<string>();
				Maps[adventure] = nodes;
			}
			return nodes;
		}

		/// <summary>The choices of a mods folder's content (null or a folder that isn't there: the game's alone), read the first time a session and kept.</summary>
		public static RunChoices For(string modsFolder)
		{
			string folder = !string.IsNullOrEmpty(modsFolder) && Directory.Exists(modsFolder) ? Path.GetFullPath(modsFolder) : null;
			if (cached == null || cachedFolder != folder)
			{
				cached = From(StudioContent.Load(folder).Catalogue);
				cachedFolder = folder;
			}
			return cached;
		}

		/// <summary>The choices a catalogue gives, named in the game's words (its id when it has none).</summary>
		public static RunChoices From(ContentCatalogue catalogue)
		{
			RunChoices made = new RunChoices { catalogue = catalogue };
			foreach (CatalogueAdventure adventure in catalogue.Adventures)
			{
				made.Adventures.Add(new PickerItem { Id = adventure.id, Name = catalogue.Text(adventure.nameKey) ?? adventure.id, Detail = Detail(adventure.id, catalogue.ModName(adventure.mod), adventure.tutorial ? StudioText.Get("testing.detail.tutorial") : null) });
			}
			foreach (CatalogueItem item in catalogue.Items)
			{
				made.Items.Add(new PickerItem { Id = item.id, Name = catalogue.Text(item.nameKey) ?? item.id, Detail = Detail(item.id, catalogue.ModName(item.mod), item.cost > 0 ? StudioText.Get("testing.detail.cost", ("cost", item.cost)) : null), Icon = item.icon });
			}
			made.Items.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
			foreach (CatalogueHero hero in catalogue.Roster)
			{
				made.Heroes.Add(new PickerItem { Id = hero.id, Name = catalogue.Text(hero.nameKey) ?? hero.id, Detail = Detail(hero.id, catalogue.ModName(hero.mod), hero.legend ? StudioText.Get("testing.detail.legend") : StudioText.Get("testing.detail.companion")), Also = hero.unit ?? "" });
				int levels = hero.unit == null ? 0 : catalogue.Unit(hero.unit)?.levels ?? 0;
				made.Levels[hero.id] = levels > 0 ? levels : DefaultLevels;
			}
			foreach (CatalogueAchievement achievement in catalogue.Achievements)
			{
				made.Achievements.Add(new PickerItem { Id = achievement.id, Name = catalogue.Text(achievement.nameKey) ?? achievement.id, Detail = achievement.id });
			}
			return made;
		}

		/// <summary>How many levels a hero's line has when the content doesn't tell.</summary>
		public const int DefaultLevels = 3;

		/// <summary>How many levels a hero's line has (DefaultLevels when not known).</summary>
		public int LevelsOf(string hero)
		{
			return hero != null && Levels.TryGetValue(hero, out int levels) ? levels : DefaultLevels;
		}

		/// <summary>A hero's name, else its id.</summary>
		public string HeroName(string id)
		{
			return NameIn(Heroes, id);
		}

		/// <summary>An item's name, else its id.</summary>
		public string ItemName(string id)
		{
			return NameIn(Items, id);
		}

		/// <summary>An adventure's name, else its id.</summary>
		public string AdventureName(string id)
		{
			return NameIn(Adventures, id);
		}

		/// <summary>The name of an id among items, else the id.</summary>
		public static string NameIn(IEnumerable<PickerItem> items, string id)
		{
			return items?.FirstOrDefault(i => i.Id == id)?.Name ?? id;
		}

		/// <summary>A choice's detail: its id, the mod it comes from (its name) and what else is said of it.</summary>
		private static string Detail(string id, string mod, string about)
		{
			string from = mod == null ? id : StudioText.Get("testing.detail.from_mod", ("id", id), ("mod", mod));
			return about == null ? from : StudioText.Get("testing.detail.and", ("detail", from), ("more", about));
		}
	}
}
