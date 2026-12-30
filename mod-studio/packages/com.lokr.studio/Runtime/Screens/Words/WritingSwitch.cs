using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>The "Writing in: English ▾" switch on each screen with a mod's text (the workbench, a hero's page, the ability screen, the Translations page), apart from the program's own language: it names the language written now (WritingLanguage) and opens WritingInDialog to pick another; every screen follows at once (WritingFollower).</summary>
	public static class WritingSwitch
	{
		/// <summary>The switch in a row or column, for a mod (its languages offered), its label following the language written, wrapping onto two lines past within (a narrow column; 0: never); the tutorials' words.writing_in.</summary>
		public static ThemedButton Build(Transform parent, StudioApp app, string modRoot, float height = 40f, float within = 0f)
		{
			ThemedButton button = WorkbenchUi.Small(parent, Label(modRoot), () => app?.ShowDialog(new WritingInDialog(modRoot)), ButtonKind.Plain, 120f, height);
			button.name = "Writing in";
			button.label.overflowMode = TextOverflowModes.Ellipsis;
			HeroWords.Caret(button);
			UiAnchors.Register("words.writing_in", button);
			Ui.Tooltip(button.gameObject, () => StudioText.Get("writing.switch_tip"));
			LayoutElement size = button.GetComponent<LayoutElement>();
			float sides = button.label.rectTransform.offsetMin.x - button.label.rectTransform.offsetMax.x;
			void Fit()
			{
				button.label.enableWordWrapping = false;
				float wide = Mathf.Max(120f, button.label.GetPreferredValues(button.label.text).x + sides + 4f);
				size.preferredWidth = wide;
				size.minWidth = wide;
				size.preferredHeight = height;
				size.minHeight = height;
				if (within > 0f)
				{
					WorkbenchUi.WrapWithin(button, within);
				}
			}
			Fit();
			WritingFollower.On(button.gameObject, () =>
			{
				button.label.text = Label(modRoot);
				Fit();
			});
			return button;
		}

		/// <summary>What the switch says: the language written now, by its name.</summary>
		public static string Label(string modRoot)
		{
			return StudioText.Get("writing.switch", ("language", SoundWordsText.Language(WritingLanguage.Current, modRoot)));
		}

		/// <summary>The line at the top of a panel or section with a mod's text, saying the language it is written in and where to change it.</summary>
		public static TextMeshProUGUI Note(Transform parent, string modRoot, float size = WordsUi.NoteSize)
		{
			TextMeshProUGUI said = Ui.Text(parent, StudioText.Get("writing.note", ("language", SoundWordsText.Language(WritingLanguage.Current, modRoot))), size, false, "muted");
			said.name = "Writing in note";
			said.enableWordWrapping = true;
			return said;
		}
	}

	/// <summary>Calls back whenever the language written changes (WritingLanguage.Changed), for as long as the object it is on lives: a screen laying its texts out again in it.</summary>
	public sealed class WritingFollower : MonoBehaviour
	{
		/// <summary>What it calls.</summary>
		public Action Changed;

		/// <summary>Makes an object follow the language written (an earlier follower on it replaced); returns the follower.</summary>
		public static WritingFollower On(GameObject owner, Action changed)
		{
			WritingFollower follower = owner.GetComponent<WritingFollower>() ?? owner.AddComponent<WritingFollower>();
			follower.Changed = changed;
			WritingLanguage.Changed -= follower.Follow;
			WritingLanguage.Changed += follower.Follow;
			return follower;
		}

		private void Follow()
		{
			if (this == null)
			{
				WritingLanguage.Changed -= Follow;
				return;
			}
			Changed?.Invoke();
		}

		private void OnDestroy()
		{
			WritingLanguage.Changed -= Follow;
		}
	}

	/// <summary>Picking the language a mod's text is written in (or, from the Translations page, a language to add): English and the game's other fifteen, each named in itself with how much of the mod's English it has once the mod has text in it, the languages the mod adds itself with + A new language…, and any code typed (one the game doesn't have becomes a new language of the mod's); a click picks it and closes.</summary>
	public sealed class WritingInDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly Action<string> picked;

		private readonly bool adding;

		/// <summary>The dialog for a mod: picking writes in the language (picked, when given, called with it instead); adding lists only languages the mod has no text in yet.</summary>
		public WritingInDialog(string modRoot, Action<string> picked = null, bool adding = false)
		{
			this.modRoot = modRoot;
			this.picked = picked;
			this.adding = adding;
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => adding ? StudioText.Get("writing.add_title") : StudioText.Get("writing.title");

		/// <summary>The game's languages offered, by code (adding: those the mod has no text in yet).</summary>
		public List<string> Games => TextLanguages.Game.Where(c => !adding || !WritingLanguage.OfMod(modRoot).Contains(c)).ToList();

		/// <summary>The languages the mod adds itself, by code (adding: those it has no text in yet).</summary>
		public List<string> Owns => TextLanguages.ModOwn(modRoot).Select(l => TextLanguages.Code(l.code)).Where(c => !adding || !ModTexts.Read(modRoot).Languages.Contains(c)).Distinct().ToList();

		/// <summary>Lays out the heading, the game's languages, the mod's own with + A new language…, the code typed and Cancel.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, adding ? StudioText.Get("writing.add_text") : StudioText.Get("writing.text"), WordsUi.TextSize, false, "muted");
			ModTexts texts = ModTexts.Read(modRoot);
			WordsUi.Heading(panel, StudioText.Get("writing.games"));
			FlowLayout games = WordsUi.Chips(panel, "Game languages");
			foreach (string code in Games)
			{
				Chip(games.transform, app, texts, code);
			}
			WordsUi.Heading(panel, StudioText.Get("writing.owns"));
			FlowLayout owns = WordsUi.Chips(panel, "Own languages");
			foreach (string code in Owns)
			{
				Chip(owns.transform, app, texts, code);
			}
			UiAnchors.Register("words.new_language", SentenceView.Chip(owns.transform, StudioText.Get("writing.new_language"), "slotNumber", () => app.ShowDialog(new NewLanguageDialog(modRoot, null, Use)), 18f)).name = "New language";
			WordsUi.Note(panel, StudioText.Get("writing.owns_note"));
			TypedBox.Text(panel, "language", StudioText.Get("writing.typed"), "", typed => Typed(app, typed), 160f, WordsUi.NoteSize, StudioText.Get("hero.text.own_language_hint"));
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
		}

		/// <summary>Picks a language typed by its code: one of the game's or the mod's own is picked; another opens A new language with it as the id (the game reads a language's text only once the mod adds it); null when done, else why not.</summary>
		public string Typed(StudioApp app, string typed)
		{
			string code = OwnValues.Language(typed, out string problem);
			if (code == null)
			{
				return problem;
			}
			if (TextLanguages.IsGames(code) || TextLanguages.ModOwn(modRoot).Any(l => TextLanguages.Code(l.code) == code))
			{
				app?.CloseDialog();
				Use(code);
				return null;
			}
			app?.ShowDialog(new NewLanguageDialog(modRoot, new ModLanguageDraft { Id = code }, Use));
			return null;
		}

		private void Chip(Transform row, StudioApp app, ModTexts texts, string code)
		{
			string shown = SoundWordsText.Language(code, modRoot);
			if (code != TextLanguages.English && texts.Languages.Contains(code))
			{
				(int done, int of) = WritingLanguage.Progress(texts, code);
				shown = StudioText.Get("writing.with_progress", ("name", shown), ("done", done), ("all", of));
			}
			string chosen = code;
			WordsUi.Choice(row, shown, !adding && code == WritingLanguage.Current, () =>
			{
				app.CloseDialog();
				Use(chosen);
			}).name = "Language " + code;
		}

		private void Use(string code)
		{
			if (picked != null)
			{
				picked(code);
				return;
			}
			WritingLanguage.Set(code);
		}
	}
}
