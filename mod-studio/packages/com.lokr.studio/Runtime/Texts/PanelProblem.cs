using System;
using System.Collections.Generic;

namespace Lokr.Studio
{
	/// <summary>The codes of what the sounds, icons and words checks find (PanelProblem.Code) and of their fixes (PanelProblem.Fix).</summary>
	public static class PanelProblems
	{
		/// <summary>A sound is named that neither the game nor a mod in the folder has, so nothing plays (values: what, name).</summary>
		public const string SoundPlaysNothing = "sound_plays_nothing";

		/// <summary>A file of the mod's own sound is one the game can't read, or is long (values: name, file, problem, why).</summary>
		public const string SoundFile = "sound_file";

		/// <summary>The settings file of the mod's own sound can't be read by the game (values: name).</summary>
		public const string SoundSettings = "sound_settings";

		/// <summary>Text the mod has in English but not in another of its languages (values: language, parts).</summary>
		public const string TextMissing = "text_missing";

		/// <summary>A translation lost placeholders its English has, so the game shows no number there (values: language, part, names).</summary>
		public const string PlaceholderLost = "placeholder_lost";

		/// <summary>A text names a value the ability hasn't, so the game shows it as written (values: language, part, name).</summary>
		public const string PlaceholderUnknown = "placeholder_unknown";

		/// <summary>Moments of the character play no sound where the game's units of its kind have one (a note; values: what, the moments one a line, unit: the game unit's name when one gave them all, count).</summary>
		public const string SoundMissing = "sound_missing";

		/// <summary>One of the mod's own sounds nothing of the mod names (a note; values: name).</summary>
		public const string SoundUnused = "sound_unused";

		/// <summary>Fix: give each moment the game unit's sound (values: what and sound, one a line, unit).</summary>
		public const string FixUseSound = "use_sound";

		/// <summary>Fix: pick a sound for it (values: what).</summary>
		public const string FixPickSound = "pick_sound";

		/// <summary>Fix: take the file out of its sound (values: name, file).</summary>
		public const string FixRemoveFile = "remove_file";

		/// <summary>Fix: set the sound's volume slider and loudness again, writing a settings file the game reads (values: name).</summary>
		public const string FixSettings = "reset_settings";

		/// <summary>Fix: write it in that language (values: language).</summary>
		public const string FixWrite = "write_text";
	}

	/// <summary>A problem the sounds, icons and words checks find: its code (PanelProblems) with its values, whether it stops the game using it as meant (else a warning or note), and its fix as a code with values (null: none), never words (SoundWordsText words it).</summary>
	public sealed class PanelProblem
	{
		/// <summary>What it is.</summary>
		public string Code;

		/// <summary>Whether it stops the game using it as meant.</summary>
		public bool Error;

		/// <summary>Whether it is only something to know (a translation not done yet).</summary>
		public bool Note;

		/// <summary>Its values by name.</summary>
		public Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>Its fix, or null.</summary>
		public string Fix;

		/// <summary>Its fix's values by name.</summary>
		public Dictionary<string, string> FixValues = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>A value, or null.</summary>
		public string this[string name] => Values.TryGetValue(name, out string value) ? value : null;

		/// <summary>A fix's value, or null.</summary>
		public string FixValue(string name)
		{
			return FixValues.TryGetValue(name, out string value) ? value : null;
		}

		/// <summary>A problem of a code with values (name, value pairs) and a fix with its values.</summary>
		public static PanelProblem Of(string code, bool error, string fix, params (string name, string value)[] values)
		{
			PanelProblem problem = new PanelProblem { Code = code, Error = error, Fix = fix };
			foreach ((string name, string value) in values)
			{
				problem.Values[name] = value;
			}
			return problem;
		}

		/// <summary>The problem with a value given to its fix too; returns it.</summary>
		public PanelProblem Fixing(string name, string value)
		{
			FixValues[name] = value;
			return this;
		}

		/// <summary>"code: name=value, ..." for logs and tests.</summary>
		public override string ToString()
		{
			return Code + ": " + string.Join(", ", new List<string>(Values.Keys).ConvertAll(k => k + "=" + Values[k]));
		}
	}
}
