using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Ironhide.IronJSON;
using Ironhide.Legends.Model.Content;
using Lokr.Studio.Abilities;
using Lokr.Studio.Characters;
using Lokr.Studio.Sounds;
using Lokr.Studio.Texts;

namespace Lokr.Studio
{
	/// <summary>The ability editor's sounds and words (the panels' side of it): its two sounds, its text in every language (name, description and the tooltip's paragraphs; unsaved changes kept here and saved with it into the mod's tables), whether its description is the modder's own words or written for it from the sentence in the program's language (kept in the mod's notes, source/studio/abilities/&lt;id&gt;.json, which the game never reads), and the sounds and words checks as the screen's problems.</summary>
	public sealed partial class AbilityEditor
	{
		/// <summary>The folder of what only the program keeps about an ability (the game never reads source/).</summary>
		public const string NotesFolder = ModFolders.Source + "/studio/abilities";

		private readonly Dictionary<(AbilityTextPart part, string language), string> textEdits = new Dictionary<(AbilityTextPart, string), string>();

		private bool? ownWords;

		private ModTexts saved;

		private string carried;

		/// <summary>The language a mod's text is written in when the program writes it (its name, its description written for it): the program's language when the game has it, else English (the test language, a translator's own file).</summary>
		public static string ProgramLanguage => TextLanguages.IsGames(StudioText.Current.Code) ? TextLanguages.Code(StudioText.Current.Code) : TextLanguages.English;

		/// <summary>The id saving it now gives (a new one's made from its name, not one of the mod's or the game's), for the names of its own sounds and icon.</summary>
		public string IdWhenSaved => SavedId();

		/// <summary>Whether its description is the modder's own words (always for an advanced one) rather than written for it from the sentence in the program's language: as chosen, else as its notes say (written for it when they say nothing).</summary>
		public bool OwnWords
		{
			get
			{
				if (Advanced)
				{
					return true;
				}
				if (!ownWords.HasValue)
				{
					ownWords = NotesSayOwnWords(ModRoot, Draft.Id);
				}
				return ownWords.Value;
			}
		}

		/// <summary>Makes its description the modder's own words (starting from what was written for it, in the program's language) or written for it again.</summary>
		public void SetOwnWords(bool own)
		{
			if (Advanced || own == OwnWords)
			{
				return;
			}
			if (own && !textEdits.ContainsKey((AbilityTextPart.Description, ProgramLanguage)))
			{
				textEdits[(AbilityTextPart.Description, ProgramLanguage)] = StudioText.Sentence(AbilityDescription.ForGame(Draft, Caster.Name));
			}
			ownWords = own;
			Dirty = true;
			otherChanges = true;
			Changed?.Invoke();
		}

		/// <summary>Keeps its description when a sentence ability turns advanced (an advanced one's description is its modder's own words, and the sentence no longer writes it): the one written for it from the sentence, in the program's language, unless its words are its own already or have a change; back to a sentence, that kept text is let go again when untouched, so the sentence writes it.</summary>
		private void CarryWords(AbilityDraft before, AbilityDraft after)
		{
			(AbilityTextPart, string) key = (AbilityTextPart.Description, ProgramLanguage);
			if (!before.IsAdvanced && after.IsAdvanced && !OwnWords && !textEdits.ContainsKey(key))
			{
				carried = StudioText.Sentence(AbilityDescription.ForGame(before, Caster.Name));
				textEdits[key] = carried;
			}
			else if (before.IsAdvanced && !after.IsAdvanced && carried != null)
			{
				if (textEdits.TryGetValue(key, out string kept) && kept == carried)
				{
					textEdits.Remove(key);
				}
				carried = null;
			}
		}

		/// <summary>Its text of a part in a language: an unsaved change, its name in the program's language, its description written for it there, else what the mod's tables hold (null: none).</summary>
		public string TextOf(AbilityTextPart part, string language)
		{
			string code = TextLanguages.Code(language);
			if (textEdits.TryGetValue((part, code), out string edited))
			{
				return edited;
			}
			if (part == AbilityTextPart.Name && code == ProgramLanguage)
			{
				return string.IsNullOrWhiteSpace(Name) ? null : Name;
			}
			if (part == AbilityTextPart.Description && code == ProgramLanguage && !OwnWords)
			{
				return StudioText.Sentence(AbilityDescription.ForGame(Draft, Caster.Name));
			}
			saved = saved ?? ModTexts.Read(ModRoot);
			return saved.Get(TooltipText.Key(Draft, part), code);
		}

		/// <summary>Sets its text of a part in a language (blank takes it out when saved); its name in the program's language is its name, its description written for it there isn't changed here.</summary>
		public void SetText(AbilityTextPart part, string language, string text)
		{
			string code = TextLanguages.Code(language);
			if (part == AbilityTextPart.Name && code == ProgramLanguage)
			{
				SetName(text);
				return;
			}
			if (part == AbilityTextPart.Description && code == ProgramLanguage && !OwnWords)
			{
				return;
			}
			if (TextOf(part, code) == text)
			{
				return;
			}
			textEdits[(part, code)] = text ?? "";
			Dirty = true;
			otherChanges = true;
			Changed?.Invoke();
		}

		/// <summary>The languages its words are written in: English, the program's, the mod's and those it has unsaved text in (the game's or the mod's own languages only), English first.</summary>
		public IReadOnlyList<string> WordsLanguages
		{
			get
			{
				saved = saved ?? ModTexts.Read(ModRoot);
				IEnumerable<string> all = new[] { TextLanguages.English, ProgramLanguage }.Concat(saved.Languages).Concat(textEdits.Keys.Select(k => k.language));
				HashSet<string> own = new HashSet<string>(TextLanguages.ModOwn(ModRoot).Select(l => l.code));
				return all.Select(TextLanguages.Code).Where(l => TextLanguages.IsGames(l) || own.Contains(l)).Distinct().OrderBy(l => l == TextLanguages.English ? 0 : 1).ThenBy(l => l, System.StringComparer.Ordinal).ToList();
			}
		}

		/// <summary>Adds a language its words can be written in (an empty table for it in the mod, written when saved).</summary>
		public void AddLanguage(string language)
		{
			string code = TextLanguages.Code(language);
			if (!textEdits.Keys.Any(k => k.language == code))
			{
				textEdits[(AbilityTextPart.Name, code)] = TextOf(AbilityTextPart.Name, code) ?? "";
				Dirty = true;
				otherChanges = true;
				Changed?.Invoke();
			}
		}

		/// <summary>Gives it sounds as it is used and as it strikes (null: none).</summary>
		public void SetSounds(string use, string hit)
		{
			ReadOnly();
			use = string.IsNullOrWhiteSpace(use) ? null : use.Trim();
			hit = string.IsNullOrWhiteSpace(hit) ? null : hit.Trim();
			if (use == Draft.UseSound && hit == Draft.HitSound)
			{
				return;
			}
			AbilityDraft copy = Draft.Clone();
			copy.UseSound = use;
			copy.HitSound = hit;
			Change(copy);
		}

		/// <summary>The values its description can name, each with what it is for its caster.</summary>
		public List<(string name, string value)> Values => TooltipText.Values(Draft, Caster.Damage);

		/// <summary>Its description in the program's language as its own words with the caster's numbers in it (its English when it has none there), for the card.</summary>
		private string OwnDescription
		{
			get
			{
				string text = TextOf(AbilityTextPart.Description, ProgramLanguage) ?? TextOf(AbilityTextPart.Description, TextLanguages.English);
				if (string.IsNullOrEmpty(text))
				{
					return null;
				}
				Dictionary<string, string> values = Values.Where(v => v.value != null).ToDictionary(v => v.name, v => v.value);
				return TooltipText.Fill(text, values);
			}
		}

		/// <summary>The sounds and words checks as the screen's problems, each fixed in its panel.</summary>
		private IEnumerable<ScreenProblem> SoundWordsProblems()
		{
			foreach (PanelProblem problem in PanelChecks())
			{
				yield return new ScreenProblem { Text = SoundWordsText.Problem(problem), Fix = SoundWordsText.Fix(problem), Error = problem.Error, Panel = problem };
			}
		}

		/// <summary>Its sounds and words problems: its sounds', then its text's in every language it is written in (missing text, lost or unknown placeholders).</summary>
		public List<PanelProblem> PanelChecks()
		{
			List<PanelProblem> problems = SoundChecks.Of(ModRoot, Draft);
			List<(string part, string key)> parts = new[] { AbilityTextPart.Name, AbilityTextPart.Description, AbilityTextPart.Epic, AbilityTextPart.Data, AbilityTextPart.Extra }.Select(p => (TextChecks.PartCode(p), p.ToString())).ToList();
			HashSet<string> values = new HashSet<string>(Values.Select(v => v.name));
			problems.AddRange(TextChecks.Of(WordsLanguages, parts, (key, language) => TextOf((AbilityTextPart)System.Enum.Parse(typeof(AbilityTextPart), key), language), values));
			return problems;
		}

		/// <summary>The text tables saving it in a language with these texts of its own would change, its other text changes laid over them: each table by full path with its whole text, not written.</summary>
		private Dictionary<string, string> TextFiles(AbilityDraft draft, string language, IReadOnlyDictionary<string, string> texts)
		{
			return Texted(draft, language, texts).Changes();
		}

		/// <summary>Saves its texts in a language with its other text changes into the mod's tables, and its notes; the tables written.</summary>
		private List<string> SaveTexts(string language, IReadOnlyDictionary<string, string> texts)
		{
			ModTexts tables = Texted(Draft, language, texts);
			List<string> written = tables.Save();
			WriteNotes(Draft.Id);
			textEdits.Clear();
			saved = null;
			return written;
		}

		/// <summary>The mod's tables as they are on disk with these texts in a language and its other text changes laid over them.</summary>
		private ModTexts Texted(AbilityDraft draft, string language, IReadOnlyDictionary<string, string> texts)
		{
			ModTexts tables = ModTexts.Read(ModRoot);
			foreach (KeyValuePair<string, string> text in texts)
			{
				tables.Set(text.Key, language, text.Value);
			}
			foreach (KeyValuePair<(AbilityTextPart part, string language), string> edit in textEdits)
			{
				if (edit.Key.part == AbilityTextPart.Name && edit.Key.language == TextLanguages.Code(language) && texts.ContainsKey(draft.NameKey))
				{
					continue;
				}
				tables.Set(TooltipText.Key(draft, edit.Key.part), edit.Key.language, edit.Value);
				if (string.IsNullOrEmpty(edit.Value))
				{
					tables.AddLanguage(edit.Key.language);
				}
			}
			return tables;
		}

		/// <summary>Whether an ability's notes say its description is its modder's own words.</summary>
		public static bool NotesSayOwnWords(string modRoot, string id)
		{
			string path = NotesPath(modRoot, id);
			JSONNode notes = File.Exists(path) ? CharacterJson.Read(File.ReadAllText(path, Encoding.UTF8)) : null;
			return !CharacterJson.Missing(notes) && notes.IsObject && notes.HasKey("ownWords") && notes["ownWords"].AsBool;
		}

		/// <summary>An ability's notes file.</summary>
		public static string NotesPath(string modRoot, string id)
		{
			return Path.Combine(modRoot ?? "", NotesFolder.Replace('/', Path.DirectorySeparatorChar), (id ?? "") + ".json");
		}

		/// <summary>The notes file saving it under an id writes or takes away (its own words noted, or a note there to change), or null when there is none to touch: checked with its other files before a save.</summary>
		private string NotesChanging(string id)
		{
			string path = NotesPath(ModRoot, id);
			return (OwnWords && !Advanced) || Draft.SharedBrain != null || File.Exists(path) ? path : null;
		}

		/// <summary>Keeps in its notes whether its description is its modder's own words and which of the mod's named brains its AI is a copy of (ModBrains), leaving what else they hold (where a copy came from: AbilityCopy) as it is; the file taken out only when nothing is left in it.</summary>
		private void WriteNotes(string id)
		{
			string path = NotesPath(ModRoot, id);
			JSONNode read = File.Exists(path) ? CharacterJson.Read(File.ReadAllText(path, Encoding.UTF8)) : null;
			JSONObject notes = !CharacterJson.Missing(read) && read.IsObject ? (JSONObject)read : new JSONObject();
			if (OwnWords && !Advanced)
			{
				notes["ownWords"] = true;
			}
			else if (notes.HasKey("ownWords"))
			{
				notes.Remove("ownWords");
			}
			if (Draft.SharedBrain != null)
			{
				notes[Lokr.Studio.Ai.ModBrains.NoteKey] = Draft.SharedBrain;
			}
			else if (notes.HasKey(Lokr.Studio.Ai.ModBrains.NoteKey))
			{
				notes.Remove(Lokr.Studio.Ai.ModBrains.NoteKey);
			}
			if (notes.Count == 0)
			{
				if (File.Exists(path))
				{
					File.Delete(path);
				}
				return;
			}
			string text = CharacterJson.Write(notes);
			if (!File.Exists(path) || File.ReadAllText(path, Encoding.UTF8) != text)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, text, new UTF8Encoding(false));
			}
		}
	}
}
