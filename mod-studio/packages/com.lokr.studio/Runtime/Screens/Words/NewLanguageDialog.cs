using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Texts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lokr.Studio
{
	/// <summary>A language of the mod's own, made or changed as the game reads it (ModLanguageFiles: languages/&lt;id&gt;.json): its id (a new one's typed, kept for one made), its name in itself as the game's options list it, the game's language whose font it borrows (the letters that font lacks in its name named under it), and the devices it is the default for; what the game would refuse said under it, Make it greyed until nothing is; made, it is written in at once.</summary>
	public sealed class NewLanguageDialog : StudioPage
	{
		private readonly string modRoot;

		private readonly bool made;

		private readonly Action<string> done;

		private readonly ModLanguageDraft language;

		private StudioApp app;

		private TextMeshProUGUI problem;

		private TextMeshProUGUI letters;

		private ThemedButton make;

		private RectTransform bases;

		/// <summary>The dialog for a mod: a new language (language null, or a draft with only its id typed), or one of its own to change; done given its id once written.</summary>
		public NewLanguageDialog(string modRoot, ModLanguageDraft language, Action<string> done)
		{
			this.modRoot = modRoot;
			this.done = done;
			made = language == null || language.Path == null;
			this.language = language ?? new ModLanguageDraft();
		}

		/// <summary>What the dialog is.</summary>
		public override string Title => made ? StudioText.Get("language.new.title") : StudioText.Get("language.edit.title", ("name", language.Name));

		/// <summary>The language as typed so far.</summary>
		public ModLanguageDraft Language => language;

		/// <summary>Lays out the heading, its id, name, font, devices, what's wrong, and Cancel and Make it.</summary>
		public override void Build(RectTransform panel, StudioApp app)
		{
			this.app = app;
			Ui.Text(panel, Title, 32f, true);
			Ui.Text(panel, StudioText.Get("language.new.text"), WordsUi.TextSize, false, "muted");
			WordsUi.Heading(panel, StudioText.Get("language.new.id"));
			if (made)
			{
				TMP_InputField id = Ui.TextField(panel, StudioText.Get("language.new.id_hint"), language.Id, text =>
				{
					language.Id = (text ?? "").Trim().ToLowerInvariant();
					Check();
				});
				id.name = "Language id";
			}
			else
			{
				Ui.Text(panel, language.Id, WordsUi.TextSize, true, "text");
			}
			WordsUi.Note(panel, StudioText.Get("language.new.id_note"));
			WordsUi.Heading(panel, StudioText.Get("language.new.name"));
			TMP_InputField name = Ui.TextField(panel, StudioText.Get("language.new.name_hint"), language.Name, text =>
			{
				language.Name = text ?? "";
				Check();
			});
			name.name = "Language name";
			letters = Ui.Text(panel, "", WordsUi.NoteSize, false, "slotStatus");
			letters.name = "Letters the font lacks";
			WordsUi.Heading(panel, StudioText.Get("language.new.base"));
			FlowLayout row = WordsUi.Chips(panel, "Base languages");
			bases = (RectTransform)row.transform;
			Bases();
			WordsUi.Note(panel, StudioText.Get("language.new.base_note"));
			WordsUi.Heading(panel, StudioText.Get("language.new.cultures"));
			TMP_InputField cultures = Ui.TextField(panel, StudioText.Get("language.new.cultures_hint"), string.Join(", ", language.Cultures), text =>
			{
				language.Cultures = ModLanguageFiles.Cultures(text);
				Check();
			});
			cultures.name = "Language cultures";
			WordsUi.Note(panel, StudioText.Get("language.new.cultures_note"));
			problem = Ui.Text(panel, "", WordsUi.TextSize, false, "error");
			problem.name = "Language problem";
			HorizontalLayoutGroup buttons = Ui.Row(panel, 12f);
			Ui.Space(buttons.transform);
			Ui.Button(buttons.transform, StudioText.Get("common.cancel"), app.CloseDialog, ButtonKind.Plain, 170f);
			make = Ui.Button(buttons.transform, made ? StudioText.Get("language.new.make") : StudioText.Get("language.edit.save"), () => Make(), ButtonKind.Primary, 170f);
			make.name = "Make it";
			Check();
		}

		/// <summary>Writes the language and writes in it; why it couldn't (the game's refusal or the computer's, in words), or null when written.</summary>
		public string Make()
		{
			string why = Why(ModLanguageFiles.Problem(language, modRoot, made));
			if (why != null)
			{
				return why;
			}
			try
			{
				ModLanguageFiles.Write(modRoot, language, made);
			}
			catch (Exception failed) when (ModChange.IsFileProblem(failed))
			{
				why = ModChange.Said(failed, modRoot);
				if (problem != null)
				{
					problem.text = why;
				}
				return why;
			}
			app?.CloseDialog();
			if (done != null)
			{
				done(language.Id);
			}
			else
			{
				WritingLanguage.Set(language.Id);
			}
			return null;
		}

		/// <summary>A problem's code (ModLanguageFiles.Problem) in words, or null.</summary>
		public string Why(string code)
		{
			switch (code)
			{
				case null: return null;
				case ModLanguageFiles.IdEmpty: return StudioText.Sentence(StudioText.Get("language.problem.id_empty"));
				case ModLanguageFiles.IdLetters: return StudioText.Sentence(StudioText.Get("language.problem.id_letters", ("id", language.Id)));
				case ModLanguageFiles.IdGames: return StudioText.Sentence(StudioText.Get("language.problem.id_games", ("id", language.Id), ("name", SoundWordsText.Language(language.Id))));
				case ModLanguageFiles.IdTaken: return StudioText.Sentence(StudioText.Get("language.problem.id_taken", ("id", language.Id)));
				case ModLanguageFiles.NameEmpty: return StudioText.Sentence(StudioText.Get("language.problem.name_empty"));
				case ModLanguageFiles.BaseUnknown: return StudioText.Sentence(StudioText.Get("language.problem.base_unknown", ("base", language.Base)));
				default: return StudioText.Sentence(StudioText.Get("language.problem.culture_letters"));
			}
		}

		private void Bases()
		{
			foreach (Transform child in bases.Cast<Transform>().ToList())
			{
				child.gameObject.SetActive(false);
				HeroWords.Gone(child.gameObject);
			}
			foreach (string code in TextLanguages.Game)
			{
				string chosen = code;
				WordsUi.Choice(bases, SoundWordsText.Language(code), TextLanguages.Code(language.Base) == code, () =>
				{
					language.Base = chosen;
					Bases();
					Check();
				}).name = "Base " + code;
			}
		}

		private void Check()
		{
			if (problem == null)
			{
				return;
			}
			string why = Why(ModLanguageFiles.Problem(language, modRoot, made));
			problem.text = why ?? "";
			problem.gameObject.SetActive(why != null);
			make.interactable = why == null;
			make.label.color = make.interactable ? make.labelColor : make.disabledLabelColor;
			List<char> lacks = FontLetters.Lacks(modRoot, language.Base, language.Name);
			letters.text = lacks.Count == 0 ? "" : StudioText.Get("language.new.name_lacks", ("font", SoundWordsText.Language(language.Base)), ("letters", FontLetters.Named(lacks)));
			letters.gameObject.SetActive(lacks.Count > 0);
		}
	}
}
