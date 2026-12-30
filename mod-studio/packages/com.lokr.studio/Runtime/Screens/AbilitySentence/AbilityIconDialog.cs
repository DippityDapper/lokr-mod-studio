using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Which of the game's pictures an icon field names: a skill's (skill_icon_: an ability's icon, a message raised over a unit, a status's refusal popup) or a status's (Asst_EncounterModifierIcons_: a modifier's Icon, beside a unit's health and in its details, which never draws a skill icon).</summary>
	public enum IconSet
	{
		Skill,
		Status
	}

	/// <summary>Picking an icon from the game's (a skill's: the ones its abilities use; a status's: the ones its statuses show; drawn from its images bundle) and the mod's own pictures, or none: a search box narrowing the grid at once by name (the one picked marked, the grid brought to it as it opens); My own picture... makes one from the modder's art (IconPictureDialog, a skill's or a status's); Cancel goes back to what opened it (cancelled) when given.</summary>
	public sealed class AbilityIconDialog : StudioPage
	{
		/// <summary>The size an icon is shown at, in canvas units.</summary>
		public const float IconSize = 72f;

		/// <summary>The prefix of a status icon's image name, before the modifier's Icon field (as the fight's unit details find it: UnitDetailModifier).</summary>
		public const string StatusPrefix = "Asst_EncounterModifierIcons_";

		private readonly IReadOnlyList<string> icons;

		private readonly string current;

		private readonly Action<string> picked;

		private readonly string modRoot;

		private readonly string abilityId;

		private readonly List<string> gameIcons;

		private readonly IconSet set;

		private readonly Action cancelled;

		private string search = "";

		private readonly Dictionary<string, GameObject> cells = new Dictionary<string, GameObject>(StringComparer.Ordinal);

		private TMPro.TextMeshProUGUI noneFound;

		/// <summary>The dialog offering these icons of a set (the current one marked) and, for an ability or status of a mod (modRoot, abilityId given: the ability's or the status's id), the mod's own pictures of the set and My own picture..., calling picked with the one chosen (null: none), cancelled after Cancel when given.</summary>
		public AbilityIconDialog(IEnumerable<string> icons, string current, Action<string> picked, string modRoot = null, string abilityId = null, IconSet set = IconSet.Skill, Action cancelled = null)
		{
			this.modRoot = modRoot;
			this.abilityId = abilityId;
			this.set = set;
			this.cancelled = cancelled;
			gameIcons = (icons ?? Enumerable.Empty<string>()).Distinct(StringComparer.Ordinal).ToList();
			List<string> own = OwnIcons(modRoot, set);
			this.icons = own.Concat(gameIcons.Where(i => !own.Contains(i, StringComparer.OrdinalIgnoreCase))).ToList();
			this.current = current;
			this.picked = picked;
		}

		/// <summary>The icons offered, the mod's own first.</summary>
		public IReadOnlyList<string> Icons => icons;

		/// <summary>The icons shown now (those matching the words searched for), in the grid's order.</summary>
		public List<string> Shown => icons.Where(i => cells.TryGetValue(i, out GameObject cell) && cell != null && cell.activeSelf).ToList();

		/// <summary>The words searched for.</summary>
		public string Search => search;

		/// <summary>The game's status icons the picker offers: those its statuses show (their modifiers' Icon), that its images draw when they are loaded, by name.</summary>
		public static List<string> GameStatusIcons()
		{
			return Abilities.Advanced.GameAbilityUsage.Game.ValuesOf(Abilities.Advanced.GameAbilityUsage.ModifierKey, "Icon", int.MaxValue).Where(i => !GameBundles.Loaded || LoadStatus(i) != null).OrderBy(i => i, StringComparer.Ordinal).ToList();
		}

		/// <summary>Whether an icon's name holds every word searched for (SearchWords: case, spaces and _ aside; nothing searched: all).</summary>
		public static bool Matches(string icon, string search)
		{
			return SearchWords.Matches(search, icon);
		}

		/// <summary>Narrows the grid to the icons whose names hold the words (the one picked stays marked).</summary>
		public void Narrow(string words)
		{
			search = words ?? "";
			int shown = 0;
			foreach (KeyValuePair<string, GameObject> cell in cells)
			{
				bool on = Matches(cell.Key, search);
				if (cell.Value != null)
				{
					cell.Value.SetActive(on);
				}
				shown += on ? 1 : 0;
			}
			if (noneFound != null)
			{
				noneFound.text = shown == 0 ? StudioText.Get("ability_screen.icon.none_found", ("search", search.Trim())) : "";
				noneFound.gameObject.SetActive(shown == 0);
			}
		}

		/// <summary>The set they are of.</summary>
		public IconSet Set => set;

		/// <summary>The start of the image name an icon field of a set names (skill_icon_, Asst_EncounterModifierIcons_).</summary>
		public static string PrefixOf(IconSet set)
		{
			return set == IconSet.Status ? StatusPrefix : Art.ArtIcon.Prefix;
		}

		/// <summary>The icons a mod has pictures of its own for (art/**/skill_icon_*.png or under assets/images/), by icon name.</summary>
		public static List<string> OwnIcons(string modRoot)
		{
			return OwnIcons(modRoot, IconSet.Skill);
		}

		/// <summary>The icons of a set a mod has pictures of its own for (art/** or under assets/images/, named with the set's prefix), by icon name.</summary>
		public static List<string> OwnIcons(string modRoot, IconSet set)
		{
			if (string.IsNullOrEmpty(modRoot) || !System.IO.Directory.Exists(modRoot))
			{
				return new List<string>();
			}
			IEnumerable<string> folders = Ironhide.Legends.Model.Content.ModFolders.In(modRoot, Art.ArtIcon.Folder).Concat(Ironhide.Legends.Model.Content.ModFolders.In(modRoot, Ironhide.Legends.Model.Content.ModFolders.Assets).Select(a => System.IO.Path.Combine(a, "images")).Where(System.IO.Directory.Exists));
			string prefix = PrefixOf(set);
			return folders.SelectMany(f => System.IO.Directory.GetFiles(f, "*.png", System.IO.SearchOption.AllDirectories)).Select(System.IO.Path.GetFileNameWithoutExtension).Where(n => n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Select(n => n.Substring(prefix.Length)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.Ordinal).ToList();
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => set == IconSet.Status ? StudioText.Get("ability_screen.icon.status_title") : StudioText.Get("ability_screen.icon.title");

		/// <summary>Lays out the title, the search box (the keyboard in it; Return picks the one icon left), the icons in a scrolling grid brought to the one picked, My own picture..., No icon and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			cells.Clear();
			Ui.Text(panel, Title, 34f, true);
			Ui.Text(panel, set == IconSet.Status ? StudioText.Plural("ability_screen.icon.status_text", gameIcons.Count) : StudioText.Plural("ability_screen.icon.text", gameIcons.Count), 20f, false, "muted");
			TMPro.TMP_InputField searchField = UiAnchors.Register("icons.search", Ui.TextField(panel, StudioText.Get("ability_screen.icon.search"), search, Narrow));
			searchField.name = "Icon search";
			DialogKeys.OwnReturn(searchField, () =>
			{
				List<string> only = Shown;
				if (only.Count == 1)
				{
					app.CloseDialog();
					picked?.Invoke(only[0]);
				}
			});
			ScrollRect list = Ui.List(panel, out RectTransform content);
			Ui.Size(list, height: 460f);
			noneFound = Ui.Text(content, "", 18f, false, "muted");
			GridLayoutGroup grid = Ui.Node("Icons", content).gameObject.AddComponent<GridLayoutGroup>();
			grid.cellSize = new Vector2(IconSize + 12f, IconSize + 12f);
			grid.spacing = new Vector2(8f, 8f);
			grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			grid.constraintCount = 7;
			foreach (string icon in icons)
			{
				Sprite sprite = Load(icon, modRoot, set);
				if (sprite == null)
				{
					continue;
				}
				string chosen = icon;
				Image face = Ui.Image(grid.transform, icon == current ? "input_focused" : "card", null, "Icon " + icon);
				cells[icon] = face.gameObject;
				ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
				button.targetGraphic = face;
				button.navigation = new Navigation { mode = Navigation.Mode.None };
				Image picture = Ui.Node("Picture", face.transform).gameObject.AddComponent<Image>();
				picture.sprite = sprite;
				picture.preserveAspect = true;
				picture.raycastTarget = false;
				Ui.Stretch(picture.rectTransform, 6f, 6f, 6f, 6f);
				button.onClick.AddListener(() =>
				{
					StudioSound.Play("click");
					app.CloseDialog();
					picked?.Invoke(chosen);
				});
			}
			Narrow(search);
			RectTransform marked = current != null && cells.TryGetValue(current, out GameObject now) && now != null ? (RectTransform)now.transform : null;
			ScrollPlace.Keep(list, 0f, null, marked);
			if (modRoot != null)
			{
				HorizontalLayoutGroup own = Ui.Row(panel, 12f);
				Ui.Button(own.transform, StudioText.Get("icons.own.open"), () => app.ShowDialog(new IconPictureDialog(modRoot, IconPictureDialog.IconFor(abilityId, gameIcons), icon => picked?.Invoke(icon), set, () => app.ShowDialog(this))), ButtonKind.Primary).name = "My own picture";
				Ui.Space(own.transform);
			}
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Button(buttons.transform, StudioText.Get("ability_screen.icon.none"), () =>
			{
				app.CloseDialog();
				picked?.Invoke(null);
			}, ButtonKind.Plain);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), () =>
			{
				app.CloseDialog();
				cancelled?.Invoke();
			}, ButtonKind.Plain, 170f);
			Ui.Focus(searchField);
		}

		/// <summary>A skill icon's picture: the mod's own picture of it when it has one (read from its file), else as Load(icon) draws it.</summary>
		public static Sprite Load(string icon, string modRoot)
		{
			return IconPictureDialog.OwnPicture(modRoot, icon) ?? Load(icon);
		}

		/// <summary>An icon's picture of a set: the mod's own picture of it when it has one, else the game's (a status's as the fight's unit details draw it), or null.</summary>
		public static Sprite Load(string icon, string modRoot, IconSet set)
		{
			if (set == IconSet.Skill)
			{
				return Load(icon, modRoot);
			}
			return IconPictureDialog.OwnPicture(modRoot, icon, StatusPrefix) ?? LoadStatus(icon);
		}

		/// <summary>A status icon's picture from the game's images bundle (a mod's when it brings one; a placeholder while PlainPictures is on), or null when it can't be drawn.</summary>
		public static Sprite LoadStatus(string icon)
		{
			if (PlainPictures.On)
			{
				return string.IsNullOrEmpty(icon) ? null : PlainPictures.Icon(icon);
			}
			if (string.IsNullOrEmpty(icon) || !GameBundles.Loaded)
			{
				return null;
			}
			try
			{
				return Ironhide.AssetBundles.AssetBundleManager.FindAsset<Sprite>("images", StatusPrefix + icon, out string _);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN status icon " + icon + " can't be drawn: " + exception.Message);
				return null;
			}
		}

		/// <summary>A skill icon's picture from the game's images bundle (a mod's when it brings one; a placeholder while PlainPictures is on), or null when it can't be drawn (the bundles not loaded, or no picture of that name: Find).</summary>
		public static Sprite Load(string icon)
		{
			if (PlainPictures.On)
			{
				return string.IsNullOrEmpty(icon) ? null : PlainPictures.Icon(icon);
			}
			if (string.IsNullOrEmpty(icon) || !GameBundles.Loaded)
			{
				return null;
			}
			try
			{
				return Find(icon);
			}
			catch (Exception exception)
			{
				Debug.LogWarning("STUDIO_ABILITY_SCREEN icon " + icon + " can't be drawn: " + exception.Message);
				return null;
			}
		}

		/// <summary>A skill icon's picture from where the game's fight bar loads it (DataHelper.LoadSkillIcon: a mod's, then the images bundle's), or null when there is none, without the error the game's loader logs for an icon its bundle doesn't hold (the game's own mine names BearTrap, which isn't there).</summary>
		public static Sprite Find(string icon)
		{
			return string.IsNullOrEmpty(icon) ? null : Ironhide.AssetBundles.AssetBundleManager.FindAsset<Sprite>("images", Art.ArtIcon.Prefix + icon, out string _);
		}
	}
}
