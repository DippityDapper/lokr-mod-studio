using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Effects;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Picking a sprite effect or a projectile in a popover under a chip: a search box over the looks of a kind (the mods' first, their bundles' among them, then the game's, then why a mod's bundles can't be loaded here, which can't be picked; for a projectile's template the game's alone, those the game can't draw a mod's art on last, greyed, saying why), each row its name in words and where it comes from (a game projectile's flight: in an arc, straight, swerving; spins; leaves a trail, found by those words too), "+ New from art..." and None when asked for; a click picks it (and closes, unless the popover stays open so each pick is seen on the stage at once).</summary>
	public static class LookPicker
	{
		/// <summary>The popover's width.</summary>
		public const float Width = 440f;

		/// <summary>The looks of a kind a content has, as picker rows: the mods' (named by their mod; B10: with the effects and projectiles in their asset bundles, "from its bundle", unless for a projectile's template) then, unless onlyGame's are wanted, the game's; for the game's projectiles, how each flies, whether it spins and leaves a trail (found by those words too: "spin", "trail"), and for a projectile's template (forTemplate) the ones the game can't draw a mod's art on last, saying why (CarriesArt says they can't be picked).</summary>
		public static List<PickerItem> Items(StudioContent content, LookKind kind, bool onlyGame, bool forTemplate = false)
		{
			List<PickerItem> items = new List<PickerItem>();
			List<PickerItem> unloadable = new List<PickerItem>();
			if (!onlyGame && content != null)
			{
				using (content.Use())
				{
					foreach (LookEntry mod in GameLooks.ModLooks().Where(l => l.Kind == kind))
					{
						string detail = mod.Form == LookForm.Variant ? StudioText.Get("effects.picker.mods_variant", ("mod", mod.ModName)) : StudioText.Get("effects.picker.mods", ("mod", mod.ModName));
						items.Add(new PickerItem { Id = mod.Name, Name = LookFiles.Shown(mod.Root, mod.Name), Detail = detail, Also = mod.Name + " " + detail });
					}
					if (!forTemplate)
					{
						foreach (LookEntry bundle in GameLooks.BundleLooks().Where(l => l.Kind == kind && !items.Any(i => string.Equals(i.Id, l.Name, StringComparison.OrdinalIgnoreCase))))
						{
							string detail = StudioText.Get("effects.picker.bundle", ("mod", bundle.ModName));
							items.Add(new PickerItem { Id = bundle.Name, Name = LookNames.Words(bundle.Name), Detail = detail, Also = bundle.Name + " " + detail });
						}
						foreach (string note in GameLooks.BundleNotes())
						{
							unloadable.Add(new PickerItem { Id = "", Name = StudioText.Get("effects.picker.bundle_cant"), Detail = note, Also = note });
						}
					}
				}
			}
			List<PickerItem> cannot = new List<PickerItem>();
			IEnumerable<string> game = kind == LookKind.Projectile ? GameLooks.Projectiles().Select(p => p.Name) : GameLooks.Effects();
			foreach (string name in game)
			{
				if (items.Any(i => string.Equals(i.Id, name, StringComparison.OrdinalIgnoreCase)))
				{
					continue;
				}
				if (kind != LookKind.Projectile)
				{
					items.Add(new PickerItem { Id = name, Name = LookNames.Words(name), Detail = StudioText.Get("effects.picker.game"), Also = name });
					continue;
				}
				LookEntry projectile = GameLooks.Projectile(name);
				string flight = Flight(projectile);
				if (forTemplate && !projectile.CarriesArt)
				{
					string why = ArtWords(projectile.Art);
					cannot.Add(new PickerItem { Id = name, Name = LookNames.Words(name), Detail = StudioText.Get("effects.picker.cannot", ("flight", flight), ("why", why)), Also = name + " " + flight + " " + why });
					continue;
				}
				items.Add(new PickerItem { Id = name, Name = LookNames.Words(name), Detail = flight, Also = name + " " + flight });
			}
			items.AddRange(cannot);
			items.AddRange(unloadable);
			return items;
		}

		/// <summary>Whether a template list's row can be picked: one of the game's projectiles the game draws a mod's art on as it should (or not one of the game's).</summary>
		public static bool CarriesArt(PickerItem item)
		{
			return item != null && (GameLooks.Projectile(item.Id)?.CarriesArt ?? true);
		}

		/// <summary>Whether a row is a look that can be picked (not a line saying why a mod's bundles can't be loaded here).</summary>
		public static bool Pickable(PickerItem item)
		{
			return item != null && !string.IsNullOrEmpty(item.Id);
		}

		/// <summary>How one of the game's projectiles flies, in words: its flight, whether it spins, whether it leaves a trail and draws its picture several times ("Flies in an arc, spins, leaves a trail"); a ray or a lightning said as one (a mod's art flown like it is a ray of that art, a lightning of its own colours).</summary>
		public static string Flight(LookEntry projectile)
		{
			if (projectile.IsRay)
			{
				return StudioText.Get("effects.picker.ray");
			}
			if (projectile.IsLightning)
			{
				return StudioText.Get("effects.picker.lightning");
			}
			string motion = projectile.Motion == LookMotions.Arc ? StudioText.Get("effects.motion.arc") : projectile.Motion == LookMotions.Swerve ? StudioText.Get("effects.motion.swerve") : StudioText.Get("effects.motion.straight");
			List<string> parts = new List<string> { StudioText.Get("effects.picker.game_flight", ("flight", motion)) };
			if (projectile.Spins)
			{
				parts.Add(StudioText.Get("effects.picker.spins"));
			}
			if (projectile.Trail)
			{
				parts.Add(StudioText.Get("effects.picker.trail"));
			}
			if (projectile.Copies > 1)
			{
				parts.Add(StudioText.Get("effects.picker.copies", ("count", projectile.Copies)));
			}
			return StudioText.List(parts);
		}

		/// <summary>Why a mod's art doesn't show as it should flown like one of the game's projectiles, in words (empty when it does).</summary>
		public static string ArtWords(TemplateArt art)
		{
			switch (art)
			{
				case TemplateArt.OwnPicture:
					return StudioText.Get("effects.template.own_picture");
				case TemplateArt.Shadow:
					return StudioText.Get("effects.template.shadow");
				case TemplateArt.None:
					return StudioText.Get("effects.template.none");
				case TemplateArt.Many:
					return StudioText.Get("effects.template.many");
				default:
					return "";
			}
		}

		/// <summary>Opens the picker under a chip: its title, the looks of a kind (the game's alone for onlyGame), the one now marked; None when allowNone, and buttons for what else can be done (extras: "+ New from art...", "+ New particle effect", ...); picked is given the name (null: none); it closes on a pick unless keepOpen.</summary>
		public static Popover Show(RectTransform layer, RectTransform chip, string title, LookKind kind, string current, StudioContent content, bool onlyGame, bool allowNone, bool keepOpen, Action<string> picked, IReadOnlyList<(string label, Action act)> extras, bool forTemplate = false)
		{
			List<PickerItem> items = Items(content, kind, onlyGame, forTemplate);
			return Popover.Show(layer, chip, title, (pop, panel) =>
			{
				if (extras != null && extras.Count > 0 || allowNone)
				{
					FlowLayout buttons = SentenceView.Flow(panel, "Picker buttons");
					foreach ((string label, Action act) in extras ?? new (string, Action)[0])
					{
						Action chosen = act;
						SentenceView.Chip(buttons.transform, label, "slotNumber", () =>
						{
							pop.Close();
							chosen();
						}, 18f);
					}
					if (allowNone)
					{
						SentenceView.Chip(buttons.transform, StudioText.Get("ability_screen.look.none"), string.IsNullOrEmpty(current) ? "slotNumber" : "text", () =>
						{
							pop.Close();
							picked(null);
						}, 19f);
					}
				}
				Rows(panel, items, current, item =>
				{
					if (!keepOpen)
					{
						pop.Close();
					}
					picked(item.Id);
				}, forTemplate ? CarriesArt : (Func<PickerItem, bool>)Pickable);
			}, Width);
		}

		/// <summary>The most rows a popover's list shows at once (type to narrow).</summary>
		public const int MostRows = 6;

		/// <summary>A search box over choices in a popover, without scrolling: the first MostRows that match the words typed, each a row of its name and detail (the one now marked), picked by a click (a row canPick refuses greyed, with no click); a line says how many more match.</summary>
		public static void Rows(RectTransform panel, IReadOnlyList<PickerItem> items, string current, Action<PickerItem> picked, Func<PickerItem, bool> canPick = null)
		{
			RectTransform rows = null;
			TMPro.TextMeshProUGUI more = null;
			Action<string> fill = null;
			fill = typed =>
			{
				RunSetupUi.Clear(rows);
				List<PickerItem> matching = items.Where(i => i.Matches(typed)).ToList();
				List<PickerItem> shown = matching.Take(MostRows).ToList();
				PickerItem now = items.FirstOrDefault(i => i.Id == current);
				if (now != null && string.IsNullOrWhiteSpace(typed) && !shown.Contains(now))
				{
					shown.Insert(0, now);
					shown.RemoveAt(shown.Count - 1);
				}
				foreach (PickerItem item in shown)
				{
					bool chosen = item.Id == current;
					if (canPick != null && !canPick(item))
					{
						Image off = Ui.Image(rows, "panel", null, "Choice off");
						VerticalLayoutGroup offWords = off.gameObject.AddComponent<VerticalLayoutGroup>();
						offWords.padding = Ui.Pad(14, 14, 6, 8);
						offWords.childControlWidth = true;
						offWords.childControlHeight = true;
						offWords.childForceExpandWidth = true;
						offWords.childForceExpandHeight = false;
						Ui.Text(off.transform, item.Name, 19f, true, chosen ? "slotNumber" : "muted");
						Ui.Text(off.transform, item.Detail, 15f, false, "muted").overflowMode = TMPro.TextOverflowModes.Overflow;
						continue;
					}
					Image face = Ui.Image(rows, chosen ? "input_focused" : "input", null, "Choice");
					ThemedButton button = face.gameObject.AddComponent<ThemedButton>();
					button.targetGraphic = face;
					button.navigation = new Navigation { mode = Navigation.Mode.None };
					VerticalLayoutGroup words = face.gameObject.AddComponent<VerticalLayoutGroup>();
					words.padding = Ui.Pad(14, 14, 6, 8);
					words.childControlWidth = true;
					words.childControlHeight = true;
					words.childForceExpandWidth = true;
					words.childForceExpandHeight = false;
					Ui.Text(face.transform, item.Name, 19f, true, chosen ? "slotNumber" : "text");
					if (!string.IsNullOrEmpty(item.Detail))
					{
						Ui.Text(face.transform, item.Detail, 15f, false, "muted");
					}
					PickerItem pick = item;
					button.onClick.AddListener(() =>
					{
						StudioSound.Play("click");
						current = pick.Id;
						picked(pick);
						if (rows != null && rows.gameObject.activeInHierarchy)
						{
							fill(typed);
						}
					});
				}
				more.text = matching.Count == 0 ? StudioText.Get("workbench.picker.none") : matching.Count > MostRows ? StudioText.Get("workbench.picker.more", ("shown", MostRows), ("count", matching.Count)) : "";
				more.gameObject.SetActive(more.text.Length > 0);
			};
			Ui.Focus(Ui.TextField(panel, StudioText.Get("effects.picker.search"), "", text => fill(text)));
			rows = (RectTransform)Ui.Column(panel, 4f, null, "Rows").transform;
			more = Ui.Text(panel, "", 15f, false, "muted");
			fill("");
		}

		/// <summary>Opens a picker of sound groups (the game's and the mods') under a chip, None first; picked is given the group (null: none).</summary>
		public static Popover Sounds(RectTransform layer, RectTransform chip, string current, StudioContent content, Action<string> picked)
		{
			List<PickerItem> items = new List<PickerItem>();
			if (content != null)
			{
				using (content.Use())
				{
					foreach (string group in Ironhide.Legends.View.Audio.GameSoundGroups.All.Keys.Concat(Ironhide.Legends.Model.Content.ModAssets.SoundGroups().Select(g => g.group)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(g => g, StringComparer.OrdinalIgnoreCase))
					{
						items.Add(new PickerItem { Id = group, Name = group, Detail = "" });
					}
				}
			}
			return Popover.Show(layer, chip, StudioText.Get("effects.ask.sound"), (pop, panel) =>
			{
				Ui.Text(panel, StudioText.Get("effects.sound.text"), 17f, false, "muted");
				FlowLayout buttons = SentenceView.Flow(panel, "Picker buttons");
				SentenceView.Chip(buttons.transform, StudioText.Get("effects.sound.none"), string.IsNullOrEmpty(current) ? "slotNumber" : "text", () =>
				{
					pop.Close();
					picked(null);
				}, 19f);
				Rows(panel, items, current, item =>
				{
					pop.Close();
					picked(item.Id);
				});
			}, Width);
		}
	}
}
