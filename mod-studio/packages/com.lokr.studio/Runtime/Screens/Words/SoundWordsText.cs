using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lokr.Studio.Sounds;
using Lokr.Studio.Texts;

namespace Lokr.Studio
{
	/// <summary>The sounds, icons and words panels' codes in the language in use (StudioText, keys under sounds., words. and icons.): the moments a character plays a sound at, an ability's two sounds, the volume sliders, the parts of a text, and the checks' problems (sentence pieces) and fixes.</summary>
	public static class SoundWordsText
	{
		/// <summary>A moment's name ("When hurt").</summary>
		public static string Moment(string key)
		{
			switch (key)
			{
				case "receiveDamage": return StudioText.Get("sounds.moment.hurt");
				case "receiveArmorDamage": return StudioText.Get("sounds.moment.armor");
				case "death": return StudioText.Get("sounds.moment.death");
				case "startTurn": return StudioText.Get("sounds.moment.turn");
				case "walk": return StudioText.Get("sounds.moment.walk");
				case "step": return StudioText.Get("sounds.moment.step");
				case "selectHero": return StudioText.Get("sounds.moment.picked");
				case "promote": return StudioText.Get("sounds.moment.promoted");
				case "victory": return StudioText.Get("sounds.moment.victory");
				case "finalDeath": return StudioText.Get("sounds.moment.final_death");
				case "use": return StudioText.Get("sounds.ability.use");
				case "hit": return StudioText.Get("sounds.ability.hit");
				case "land": return StudioText.Get("sounds.ability.land");
				default: return key;
			}
		}

		/// <summary>What a moment means in the game, in a line.</summary>
		public static string MomentNote(string key)
		{
			switch (key)
			{
				case "receiveDamage": return StudioText.Get("sounds.moment.hurt_note");
				case "receiveArmorDamage": return StudioText.Get("sounds.moment.armor_note");
				case "death": return StudioText.Get("sounds.moment.death_note");
				case "startTurn": return StudioText.Get("sounds.moment.turn_note");
				case "walk": return StudioText.Get("sounds.moment.walk_note");
				case "step": return StudioText.Get("sounds.moment.step_note");
				case "selectHero": return StudioText.Get("sounds.moment.picked_note");
				case "promote": return StudioText.Get("sounds.moment.promoted_note");
				case "victory": return StudioText.Get("sounds.moment.victory_note");
				case "finalDeath": return StudioText.Get("sounds.moment.final_death_note");
				default: return "";
			}
		}

		/// <summary>A language's name as the program shows it: its name in itself when the program's font draws its letters, else the program's own name for it (a mod language's own name either way).</summary>
		public static string Language(string code, string modRoot = null)
		{
			code = TextLanguages.Code(code);
			string native = TextLanguages.NameOf(code, modRoot);
			if (Drawn(native) || !TextLanguages.IsGames(code))
			{
				return native;
			}
			switch (code)
			{
				case "zh-hans": return StudioText.Get("words.language.zh_hans");
				case "zh-hant": return StudioText.Get("words.language.zh_hant");
				case "ja": return StudioText.Get("words.language.ja");
				case "ko": return StudioText.Get("words.language.ko");
				case "ar": return StudioText.Get("words.language.ar");
				default: return code;
			}
		}

		/// <summary>Whether the theme's font (with the fallbacks the program's languages gave it) draws every letter of a text.</summary>
		private static bool Drawn(string text)
		{
			TMPro.TMP_FontAsset font = StudioTheme.Current.Body;
			return font == null || (text ?? "").All(c => char.IsWhiteSpace(c) || font.HasCharacter(c, true, true));
		}

		/// <summary>A volume slider's name.</summary>
		public static string Bus(string bus)
		{
			switch (bus)
			{
				case SoundBuses.Voices: return StudioText.Get("sounds.bus.voices");
				case SoundBuses.Interface: return StudioText.Get("sounds.bus.interface");
				case SoundBuses.Comics: return StudioText.Get("sounds.bus.comics");
				default: return StudioText.Get("sounds.bus.effects");
			}
		}

		/// <summary>A text part's name, as put inside a sentence ("name", "story", "values paragraph").</summary>
		public static string Part(string part)
		{
			switch (part)
			{
				case "name": return StudioText.Get("words.part.name");
				case "story": return StudioText.Get("words.part.story");
				case "description": return StudioText.Get("words.part.description");
				case "epic": return StudioText.Get("words.part.epic");
				case "data": return StudioText.Get("words.part.data");
				case "extra": return StudioText.Get("words.part.extra");
				case "talk": return StudioText.Get("words.part.talk");
				case "text": return StudioText.Get("words.part.text");
				case "join": return StudioText.Get("words.part.join");
				default: return part;
			}
		}

		/// <summary>The most moments a missing sounds note names before "and N more".</summary>
		public const int MomentsNamed = 3;

		/// <summary>A problem in words (a sentence piece: StudioText.Sentence shows one alone).</summary>
		public static string Problem(PanelProblem problem)
		{
			switch (problem.Code)
			{
				case PanelProblems.SoundPlaysNothing:
					return StudioText.Sentence(StudioText.Get("sounds.problem.plays_nothing", ("name", problem["name"]), ("what", Moment(problem["what"]))));
				case PanelProblems.SoundFile:
					return StudioText.Sentence(FileProblem(problem["problem"], problem["file"], problem["why"], problem["seconds"]));
				case PanelProblems.SoundSettings:
					return StudioText.Sentence(StudioText.Get("sounds.problem.settings", ("name", problem["name"])));
				case PanelProblems.SoundMissing:
					List<string> silent = (problem["what"] ?? "").Split('\n').Where(m => m.Length > 0).Select(Moment).ToList();
					string moments = silent.Count <= MomentsNamed ? StudioText.List(silent) : StudioText.Plural("sounds.problem.moments_more", silent.Count - MomentsNamed, ("moments", string.Join(", ", silent.Take(MomentsNamed))));
					if (!string.IsNullOrEmpty(problem["unit"]))
					{
						return StudioText.Sentence(StudioText.Plural("sounds.problem.missing_moments_unit", silent.Count, ("moments", moments), ("unit", problem["unit"])));
					}
					return StudioText.Sentence(problem["kind"] == "enemy" ? StudioText.Plural("sounds.problem.missing_moments_enemies", silent.Count, ("moments", moments)) : StudioText.Plural("sounds.problem.missing_moments_heroes", silent.Count, ("moments", moments)));
				case PanelProblems.SoundUnused:
					return StudioText.Sentence(StudioText.Get("sounds.problem.unused", ("name", problem["name"])));
				case PanelProblems.TextMissing:
					return StudioText.Sentence(StudioText.Get("words.problem.missing", ("language", Language(problem["language"])), ("parts", StudioText.List((problem["parts"] ?? "").Split(',').Where(p => p.Length > 0).Select(Part)))));
				case PanelProblems.PlaceholderLost:
					return StudioText.Sentence(StudioText.Get("words.problem.lost", ("language", Language(problem["language"])), ("part", Part(problem["part"])), ("names", problem["names"])));
				case PanelProblems.PlaceholderUnknown:
					return StudioText.Sentence(StudioText.Get("words.problem.unknown", ("language", Language(problem["language"])), ("part", Part(problem["part"])), ("name", problem["name"])));
				default:
					return problem.Code;
			}
		}

		/// <summary>What is wrong with a sound file, in words (a sentence piece).</summary>
		public static string FileProblem(string code, string file, string why, string seconds)
		{
			switch (code)
			{
				case SoundProblems.Mp3: return StudioText.Get("sounds.problem.mp3", ("file", file));
				case SoundProblems.NotSound: return StudioText.Get("sounds.problem.not_sound", ("file", file));
				case SoundProblems.Empty: return StudioText.Get("sounds.problem.empty", ("file", file));
				case SoundProblems.Long: return StudioText.Get("sounds.problem.long", ("file", file), ("seconds", seconds));
				case SoundProblems.Missing: return StudioText.Get("sounds.problem.missing", ("file", file));
				default: return StudioText.Get("sounds.problem.unreadable", ("file", file), ("why", why));
			}
		}

		/// <summary>A problem's fix as a short command, or null.</summary>
		public static string Fix(PanelProblem problem)
		{
			switch (problem.Fix)
			{
				case PanelProblems.FixPickSound: return StudioText.Get("sounds.fix.pick");
				case PanelProblems.FixUseSound: return string.IsNullOrEmpty(problem.FixValue("unit")) ? StudioText.Get("sounds.fix.use_game") : StudioText.Get("sounds.fix.use", ("unit", problem.FixValue("unit")));
				case PanelProblems.FixRemoveFile: return StudioText.Get("sounds.fix.remove", ("file", Path.GetFileName(problem.FixValue("file") ?? "")));
				case PanelProblems.FixSettings: return StudioText.Get("sounds.fix.settings");
				case PanelProblems.FixWrite: return StudioText.Get("words.fix.write", ("language", Language(problem.FixValue("language"))));
				default: return null;
			}
		}

		/// <summary>A sound file in a line: its name, length, and channels.</summary>
		public static string FileLine(SoundFileInfo info)
		{
			string name = Path.GetFileName(info.Path ?? "");
			if (!info.Plays)
			{
				return StudioText.Sentence(FileProblem(info.Problem, name, info.Why, "0"));
			}
			string seconds = info.Seconds.ToString(info.Seconds < 10 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture);
			return info.Channels > 1 ? StudioText.Get("sounds.file.stereo", ("file", name), ("seconds", seconds)) : StudioText.Get("sounds.file.mono", ("file", name), ("seconds", seconds));
		}

		/// <summary>The problems of a list in words, for a panel's top.</summary>
		public static IEnumerable<string> Problems(IEnumerable<PanelProblem> problems)
		{
			return problems.Select(Problem);
		}
	}
}
