using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>One thing a picker offers: its id, its name (the game's or the mod's words, else its id), a detail line and an icon (or null).</summary>
	public sealed class PickerItem
	{
		public string Id;

		public string Name;

		public string Detail;

		public string Icon;

		/// <summary>The folder of the mod whose own picture its icon may be (an ability of a mod: its art/ pictures), or null for the game's icons only.</summary>
		public string IconMod;

		/// <summary>Other names it is found by (the units sharing a body it stands for).</summary>
		public string Also = "";

		/// <summary>The heading over the first of a run of items of its group (null: none).</summary>
		public string Group;

		/// <summary>The unit whose portrait its row shows in a picker with portraits (CataloguePicker.WithPortraits; null: its initials).</summary>
		public string Portrait;

		/// <summary>Whether a search matches it: its name, id or other names hold the words typed, case and spaces aside.</summary>
		public bool Matches(string search)
		{
			if (string.IsNullOrWhiteSpace(search))
			{
				return true;
			}
			string typed = Squeezed(search);
			return Squeezed(Name).Contains(typed) || Squeezed(Id).Contains(typed) || Squeezed(Also).Contains(typed);
		}

		private static string Squeezed(string text)
		{
			return new string((text ?? "").Where(c => !char.IsWhiteSpace(c)).Select(char.ToLowerInvariant).ToArray());
		}
	}

	/// <summary>Picking a game or mod unit or ability from the content's catalogue: a search box over a list (the first MostShown that match, heroes and the game's enemies first for units), each row its icon (or its unit's portrait: WithPortraits), name and detail, under its group's heading when the items have groups; a click picks it and closes.</summary>
	public sealed class CataloguePicker : StudioPage
	{
		/// <summary>The most rows the list shows at once (type to narrow).</summary>
		public const int MostShown = 60;

		private readonly string title;

		private readonly string intro;

		private readonly List<PickerItem> items;

		private readonly Action<PickerItem> picked;

		private string search = "";

		/// <summary>Called by Cancel in place of closing (to go back to the dialog that opened the picker, as it was), or null: Cancel closes.</summary>
		public Action Cancelled;

		private string extraLabel;

		private Action extra;

		/// <summary>Adds a button of its own beside Cancel (taking out what the picker would change), closing the picker and calling click; returns the picker.</summary>
		public CataloguePicker Extra(string label, Action click)
		{
			extraLabel = label;
			extra = click;
			return this;
		}

		/// <summary>A picker of these items, calling picked with the one clicked.</summary>
		public CataloguePicker(string title, string intro, List<PickerItem> items, Action<PickerItem> picked)
		{
			this.title = title;
			this.intro = intro;
			this.items = items ?? new List<PickerItem>();
			this.picked = picked;
		}

		private List<PickerItem> leftOut;

		private Func<string, PickerItem> own;

		/// <summary>Offers what is typed into the search box as an item of its own (made by made: a state, tag or stat name of the modder's), after the items it matches, while no item has that id; returns the picker.</summary>
		public CataloguePicker OwnTyped(Func<string, PickerItem> made)
		{
			own = made;
			return this;
		}

		/// <summary>The item of its own a search offers (OwnTyped), or null.</summary>
		public PickerItem OwnFor(string typed)
		{
			string name = (typed ?? "").Trim();
			return own != null && name.Length > 0 && !items.Any(i => string.Equals(i.Id, name, StringComparison.Ordinal)) ? own(name) : null;
		}

		private Func<PickerItem, string> leftOutNote;

		private StudioContent portraits;

		/// <summary>Shows each row's unit portrait (PickerItem.Portrait) as drawn in a content, its initials until then (PickerPortraits); returns the picker.</summary>
		public CataloguePicker WithPortraits(StudioContent content)
		{
			portraits = content;
			return this;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => title;

		/// <summary>The items offered.</summary>
		public IReadOnlyList<PickerItem> Items => items;

		/// <summary>Items left out of the list on purpose, and what to say when a search finds only one of them (why it isn't offered, where it goes instead); returns the picker.</summary>
		public CataloguePicker LeavingOut(List<PickerItem> items, Func<PickerItem, string> note)
		{
			leftOut = items;
			leftOutNote = note;
			return this;
		}

		/// <summary>What the list says under it for a search (nothing matches, a left-out item's note, how many more), as laid out last.</summary>
		public string Said(string typed)
		{
			search = typed ?? "";
			List<PickerItem> matching = items.Where(i => i.Matches(search)).ToList();
			PickerItem left = matching.Count == 0 && leftOut != null && !string.IsNullOrWhiteSpace(search) ? leftOut.FirstOrDefault(i => i.Matches(search)) : null;
			return left != null ? leftOutNote(left) : matching.Count == 0 ? StudioText.Get("workbench.picker.none") : "";
		}

		/// <summary>Lays out the heading, the search box, the list, its own button when it has one (Extra) and Cancel (back to the dialog that opened it when Cancelled says so).</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, title, 32f, true);
			if (!string.IsNullOrEmpty(intro))
			{
				Ui.Text(panel, intro, WorkbenchUi.NoteSize, false, "muted");
			}
			TMP_InputField field = Ui.TextField(panel, StudioText.Get("workbench.picker.search"), search, null);
			ScrollRect list = UiAnchors.Register("picker.list", Ui.List(panel, out RectTransform content, 8f));
			Ui.Size(list, height: 430f);
			TextMeshProUGUI more = Ui.Text(panel, "", WorkbenchUi.NoteSize, false, "muted");
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			if (extra != null)
			{
				Ui.Button(buttons.transform, extraLabel, () =>
				{
					app.CloseDialog();
					extra();
				}, ButtonKind.Danger, 170f).name = "Picker extra";
			}
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), () =>
			{
				if (Cancelled != null)
				{
					Cancelled();
				}
				else
				{
					app.CloseDialog();
				}
			}, ButtonKind.Plain, 170f).name = "Cancel";
			Fill(app, content, more);
			field.onValueChanged.AddListener(text =>
			{
				search = text;
				Fill(app, content, more);
			});
			Ui.Focus(field);
		}

		private void Fill(StudioApp app, RectTransform content, TextMeshProUGUI more)
		{
			for (int i = content.childCount - 1; i >= 0; i--)
			{
				GameObject child = content.GetChild(i).gameObject;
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
			List<PickerItem> matching = items.Where(i => i.Matches(search)).ToList();
			PickerItem typed = OwnFor(search);
			PickerPortraits drawing = null;
			if (portraits != null)
			{
				drawing = content.GetComponent<PickerPortraits>() ?? content.gameObject.AddComponent<PickerPortraits>();
				drawing.Content = portraits;
			}
			string group = null;
			foreach (PickerItem item in matching.Take(MostShown))
			{
				if (!string.IsNullOrEmpty(item.Group) && item.Group != group)
				{
					Ui.Text(content, item.Group, WorkbenchUi.NoteSize, true, "muted").name = "Group " + item.Group;
				}
				group = item.Group;
				Row(app, content, item, drawing);
			}
			if (typed != null)
			{
				Row(app, content, typed);
			}
			PickerItem left = matching.Count == 0 && leftOut != null && !string.IsNullOrWhiteSpace(search) ? leftOut.FirstOrDefault(i => i.Matches(search)) : null;
			more.text = left != null ? leftOutNote(left) : matching.Count == 0 && typed == null ? StudioText.Get("workbench.picker.none") : matching.Count > MostShown ? StudioText.Get("workbench.picker.more", ("shown", MostShown), ("count", matching.Count)) : "";
		}

		private void Row(StudioApp app, RectTransform content, PickerItem item, PickerPortraits drawing = null)
		{
			VerticalLayoutGroup card = Ui.Card(content, Ui.Pad(14, 14, 8, 10), 2f);
			Button button = card.gameObject.AddComponent<Button>();
			button.targetGraphic = card.GetComponent<Image>();
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			button.onClick.AddListener(() =>
			{
				StudioSound.Play("click");
				app.CloseDialog();
				picked?.Invoke(item);
			});
			HorizontalLayoutGroup row = Ui.Row(card.transform, 12f);
			Sprite icon = drawing != null ? null : item.IconMod != null ? WorkbenchIcons.Ability(item.Icon, item.IconMod) : WorkbenchIcons.Ability(item.Icon);
			if (drawing != null)
			{
				row.childAlignment = TextAnchor.MiddleLeft;
				drawing.Add(row.transform, item.Portrait, item.Name);
			}
			else if (icon != null)
			{
				Image picture = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
				picture.transform.SetParent(row.transform, false);
				picture.sprite = icon;
				picture.preserveAspect = true;
				picture.raycastTarget = false;
				Ui.Size(picture, 40f, 40f).minWidth = 40f;
			}
			VerticalLayoutGroup words = Ui.Column(row.transform, 0f);
			Ui.Size(words, flexibleWidth: 1f);
			Ui.Text(words.transform, item.Name, WorkbenchUi.RowSize, true);
			if (!string.IsNullOrEmpty(item.Detail))
			{
				Ui.Text(words.transform, item.Detail, WorkbenchUi.NoteSize, false, "muted");
			}
		}

		/// <summary>The units a body or an opponent is picked from: those with a view the stage can draw (not the workbench's preview; only the game's when gameOnly), the game's heroes first, then its enemies, a mod's, the rest, by name, each with where it comes from and its level (UnitDetail; units reading the same told apart: TellApart); when bodies are picked each body once (the first in that order stands for the others, found by their names too).</summary>
		public static List<PickerItem> Units(StudioContent content, ICharacterSource source, bool bodies, bool gameOnly = false)
		{
			ContentCatalogue catalogue = content.Catalogue;
			HashSet<string> heroes = new HashSet<string>(catalogue.Heroes.Select(u => u.id));
			HashSet<string> enemies = new HashSet<string>(source?.Enemies ?? new List<string>());
			List<(int order, CatalogueUnit unit, string name)> all = new List<(int, CatalogueUnit, string)>();
			foreach (CatalogueUnit unit in catalogue.Units)
			{
				if (string.IsNullOrEmpty(unit.model) || WorkbenchPreview.IsPreview(unit.id) || unit.id == "Base" || unit.id == "Hero" || gameOnly && unit.mod != null)
				{
					continue;
				}
				int order = heroes.Contains(unit.id) ? 0 : enemies.Contains(unit.id) ? 1 : unit.mod != null ? 2 : 3;
				all.Add((order, unit, catalogue.Text(unit.nameKey) ?? EncounterWords.Readable(unit.id)));
			}
			List<PickerItem> made = new List<PickerItem>();
			Dictionary<string, PickerItem> byBody = new Dictionary<string, PickerItem>(StringComparer.Ordinal);
			foreach ((int order, CatalogueUnit unit, string name) in all.OrderBy(a => a.order).ThenBy(a => a.name, StringComparer.CurrentCultureIgnoreCase))
			{
				string body = unit.model + "|" + (unit.rig ?? "");
				if (bodies && byBody.TryGetValue(body, out PickerItem standing))
				{
					standing.Also += " " + unit.id + " " + name;
					continue;
				}
				PickerItem item = new PickerItem { Id = unit.id, Name = name, Detail = UnitDetail(catalogue, unit, !bodies) };
				made.Add(item);
				byBody[body] = item;
			}
			return TellApart(made, catalogue);
		}

		/// <summary>Where a unit comes from in a unit picker's words, the same in every picker: "a hero of the game", "a unit of the game" or "from {mod}" (the mod's name, as Play test says it), after its level in its line ("level 2 · a hero of the game") when its line has more than one and withLevel; never its id (a search still finds it by its id).</summary>
		public static string UnitDetail(ContentCatalogue catalogue, CatalogueUnit unit, bool withLevel = true)
		{
			CatalogueUnit first = catalogue?.Unit(unit.firstLevel ?? unit.id) ?? unit;
			bool hero = unit.hero || first.hero || (catalogue?.Heroes.Any(h => h.id == first.id) ?? false);
			string source = unit.mod != null ? StudioText.Get("unit_picker.from_mod", ("mod", catalogue?.ModName(unit.mod) ?? unit.mod)) : hero ? StudioText.Get("unit_picker.game_hero") : StudioText.Get("unit_picker.game_unit");
			int levels = Math.Max(unit.levels, first.levels);
			if (!withLevel || levels <= 1 && unit.nextLevel == null && (unit.firstLevel == null || unit.firstLevel == unit.id))
			{
				return source;
			}
			return StudioText.Get("unit_picker.level", ("level", Math.Max(1, ShowInGame.LineLevel(catalogue, unit.id))), ("source", source));
		}

		/// <summary>Picker items of units, those that would read the same (name and where they come from) told apart by their ids made into words after where they come from.</summary>
		public static List<PickerItem> TellApart(List<PickerItem> items, ContentCatalogue catalogue)
		{
			foreach (IGrouping<string, PickerItem> same in items.GroupBy(i => i.Name + "\n" + i.Detail).Where(g => g.Count() > 1))
			{
				foreach (PickerItem item in same)
				{
					item.Detail = StudioText.Get("unit_picker.told_apart", ("detail", item.Detail), ("words", EncounterWords.Readable(item.Id)));
				}
			}
			return items;
		}

		/// <summary>Abilities that are cast (not always on): what a basic attack or a level's choice can be.</summary>
		public static bool CastOnly(CatalogueAbility ability)
		{
			return ability != null && !(ability.hints?.Contains(AbilityHints.Trait) ?? false);
		}

		/// <summary>Abilities that are always on (traits): what a hero always has.</summary>
		public static bool AlwaysOnOnly(CatalogueAbility ability)
		{
			return ability != null && (ability.hints?.Contains(AbilityHints.Trait) ?? false);
		}

		/// <summary>The game's and the mods' abilities as picker items (the AI's move skills left out), offered only those offered says (null: all): the mod's first, then those with a name; one without a name by its id made readable (WorkbenchAbilities.Readable), its id on the line under it.</summary>
		public static List<PickerItem> Abilities(StudioContent content, Func<CatalogueAbility, bool> offered = null)
		{
			ContentCatalogue catalogue = content.Catalogue;
			List<(int order, PickerItem item)> made = new List<(int, PickerItem)>();
			foreach (CatalogueAbility ability in catalogue.Abilities)
			{
				if (CharacterMoves.IsMove(ability.id) || (offered != null && !offered(ability)))
				{
					continue;
				}
				string name = catalogue.Text(ability.nameKey) ?? WorkbenchAbilities.Readable(ability.id);
				string hint = WorkbenchAbilities.Hint(ability.hints);
				string detail = ability.mod != null ? StudioText.Get("workbench.picker.ability_from_mod", ("id", ability.id), ("mod", catalogue.ModName(ability.mod))) : hint == null ? ability.id : StudioText.Get("workbench.picker.ability", ("id", ability.id), ("hint", hint));
				made.Add((ability.mod != null ? 0 : catalogue.Text(ability.nameKey) != null ? 1 : 2, new PickerItem { Id = ability.id, Name = name, Detail = detail, Icon = ability.icon, IconMod = catalogue.ModRoot(ability.mod) }));
			}
			return made.OrderBy(m => m.order).ThenBy(m => m.item.Name, StringComparer.CurrentCultureIgnoreCase).Select(m => m.item).ToList();
		}
	}

	/// <summary>Which abilities a slot can hold, as the game puts them there: a basic attack or a level's choice is cast (never always on), what a hero always has is always on (a trait), an enemy's abilities are either.</summary>
	public static class AbilityOffers
	{
		/// <summary>The filter for a slot of the abilities strip (null: every ability).</summary>
		public static Func<CatalogueAbility, bool> For(WorkbenchSlotKind kind, CharacterKind character)
		{
			switch (kind)
			{
				case WorkbenchSlotKind.Basic:
				case WorkbenchSlotKind.Pick:
					return CataloguePicker.CastOnly;
				case WorkbenchSlotKind.Trait:
					return character == CharacterKind.Hero ? CataloguePicker.AlwaysOnOnly : (Func<CatalogueAbility, bool>)null;
				default:
					return null;
			}
		}
	}

	/// <summary>The game's skill icons by their Icon name, as its fight's bar loads them (AbilityIconDialog.Find: none, and no error logged, for one its bundle doesn't hold), remembered while the bundles they came from stay loaded (GameBundles.Opened).</summary>
	public static class WorkbenchIcons
	{
		private static readonly Dictionary<string, Sprite> Known = new Dictionary<string, Sprite>(StringComparer.Ordinal);

		/// <summary>A skill icon of a mod's or the game's: the mod's own picture of that name when it has one, else the game's (Ability(icon)).</summary>
		public static Sprite Ability(string icon, string modRoot)
		{
			return IconPictureDialog.OwnPicture(modRoot, icon) ?? Ability(icon);
		}

		private static bool bundlesFailed;

		private static int knownFrom;

		/// <summary>A skill icon (a placeholder while PlainPictures is on), or null when there's none; the game's bundles are loaded first when they aren't yet (a workbench opened before its stage draws, as a reopened character with its own art is), or null when they can't be.</summary>
		public static Sprite Ability(string icon)
		{
			if (PlainPictures.On)
			{
				return string.IsNullOrEmpty(icon) ? null : PlainPictures.Icon(icon);
			}
			if (string.IsNullOrEmpty(icon) || !Bundles())
			{
				return null;
			}
			if (knownFrom != GameBundles.Opened)
			{
				Known.Clear();
				knownFrom = GameBundles.Opened;
			}
			if (!Known.TryGetValue(icon, out Sprite sprite))
			{
				try
				{
					sprite = AbilityIconDialog.Find(icon);
				}
				catch (Exception exception)
				{
					Debug.LogWarning("STUDIO_WORKBENCH no icon " + icon + ": " + exception.Message);
				}
				Known[icon] = sprite;
			}
			return sprite;
		}

		/// <summary>Whether the game's bundles are loaded, loading them once when they aren't (in Play mode: the program).</summary>
		private static bool Bundles()
		{
			if (GameBundles.Loaded || bundlesFailed || !Application.isPlaying)
			{
				return GameBundles.Loaded;
			}
			try
			{
				GameBundles.Ensure();
			}
			catch (InvalidOperationException exception)
			{
				bundlesFailed = true;
				Debug.LogWarning("STUDIO_WORKBENCH no icons: " + exception.Message);
			}
			return GameBundles.Loaded;
		}
	}
}
