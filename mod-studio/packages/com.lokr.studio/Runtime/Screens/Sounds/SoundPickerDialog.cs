using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Sounds;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>Picking a sound by name: a search box over the mod's own sounds and the game's (the first MostShown that hold every word typed), each in words (AbilityEditor.SoundWords), the game's under their family's name ("Combat generic": "Arrow release"), each row with ▶ to hear it and Use; No sound and Cancel below.</summary>
	public sealed class SoundPickerDialog : StudioPage
	{
		/// <summary>The most game sounds listed at once (type to narrow).</summary>
		public const int MostShown = 60;

		private readonly string modRoot;

		private readonly string what;

		private readonly string current;

		private readonly Action<string> picked;

		private readonly bool gameOnly;

		private string search;

		private RectTransform rows;

		private StudioApp app;

		/// <summary>The picker for a use (a moment's name, "As it strikes"), the sound named now marked, picked given the name chosen (null: no sound); search starts with what is typed there; gameOnly lists only the game's sounds, each played as the game's own, with no No sound (a game sound to replace).</summary>
		public SoundPickerDialog(string modRoot, string what, string current, Action<string> picked, string search = null, bool gameOnly = false)
		{
			this.gameOnly = gameOnly;
			this.modRoot = modRoot;
			this.what = what;
			this.current = current;
			this.picked = picked;
			this.search = search ?? "";
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => StudioText.Get("sounds.picker.title");

		/// <summary>The names shown now: the mod's own matching the search, then the game's.</summary>
		public List<string> Shown => Own().Concat(Game()).ToList();

		/// <summary>Lays out the heading, the search box, the list (the tutorials' sounds.pick), No sound and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, StudioText.Get("sounds.picker.title"), 32f, true);
			Ui.Text(panel, StudioText.Get("sounds.picker.text", ("what", what)), WordsUi.TextSize, false, "muted");
			TMP_InputField field = Ui.TextField(panel, StudioText.Get("sounds.picker.hint"), search, text =>
			{
				search = text;
				Fill();
			});
			field.name = "Search";
			ScrollRect list = UiAnchors.Register("sounds.pick", Ui.List(panel, out RectTransform content, 6f));
			Ui.Size(list, height: 430f);
			rows = content;
			Fill();
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			if (!gameOnly)
			{
				Ui.Button(buttons.transform, StudioText.Get("sounds.picker.none"), () =>
				{
					app.CloseDialog();
					picked?.Invoke(null);
				}, ButtonKind.Plain);
			}
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			Ui.Focus(field);
		}

		private IEnumerable<string> Own()
		{
			if (gameOnly)
			{
				return Enumerable.Empty<string>();
			}
			return GameSounds.Search(ModSoundGroups.In(modRoot).Select(g => g.Name), search, MostShown);
		}

		private IEnumerable<string> Game()
		{
			return GameSounds.Search(GameSounds.Names, search, MostShown);
		}

		private void Fill()
		{
			if (rows == null)
			{
				return;
			}
			for (int i = rows.childCount - 1; i >= 0; i--)
			{
				GameObject child = rows.GetChild(i).gameObject;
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
			List<string> own = Own().ToList();
			if (own.Count > 0)
			{
				WordsUi.Heading(rows, StudioText.Get("sounds.picker.own"));
				foreach (string name in own)
				{
					Row(name, AbilityEditor.SoundWords(name), true);
				}
			}
			List<string> game = Game().ToList();
			WordsUi.Heading(rows, StudioText.Get("sounds.picker.game"));
			if (game.Count == 0)
			{
				WordsUi.Note(rows, StudioText.Get("sounds.picker.nothing"));
			}
			string family = null;
			foreach (string name in game)
			{
				(string group, string rest) = AbilityEditor.SoundParts(name);
				if (group != family)
				{
					family = group;
					Ui.Text(rows, group, WordsUi.TextSize - 2f, true, "muted").gameObject.name = "Family " + group;
				}
				Row(name, rest ?? group, false);
			}
			if (game.Count >= MostShown)
			{
				WordsUi.Note(rows, StudioText.Plural("sounds.picker.more", MostShown));
			}
		}

		private void Row(string name, string shown, bool own)
		{
			HorizontalLayoutGroup row = Ui.Row(rows, 8f, null, "Sound " + name);
			row.childAlignment = TextAnchor.MiddleLeft;
			WordsUi.Play(row.transform, () => SoundPlayer.Play(gameOnly ? null : modRoot, name));
			TextMeshProUGUI label = Ui.Text(row.transform, shown, WordsUi.TextSize, string.Equals(name, current, StringComparison.OrdinalIgnoreCase), own ? "accent" : "text", TextAlignmentOptions.MidlineLeft);
			label.overflowMode = TextOverflowModes.Ellipsis;
			label.enableWordWrapping = false;
			Ui.Size(label, flexibleWidth: 1f).minWidth = 0f;
			string chosen = name;
			WorkbenchUi.Small(row.transform, StudioText.Get("common.use"), () =>
			{
				app?.CloseDialog();
				picked?.Invoke(chosen);
			}, ButtonKind.Plain, 80f, 40f);
		}
	}
}
