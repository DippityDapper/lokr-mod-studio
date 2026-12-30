using System;
using System.Collections.Generic;
using System.Linq;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The unit file page's sentences made from codes, in the language in use: where an inherited value comes from, what a state, tag or stat does (its own words, else how many of the game's units use it, else that it is the modder's own), and the help of the key under the pointer in a level's JSON.</summary>
	public static class UnitFieldWords
	{
		/// <summary>Where a value comes from: its own (the level shown), an earlier level, the game's unit or the mod's.</summary>
		public static string From(CharacterFieldSource from, int shown, ICharacterSource game)
		{
			if (from == null || from.Level == shown)
			{
				return StudioText.Get("unit_fields.from.own");
			}
			if (from.Level >= 0)
			{
				return StudioText.Get("unit_fields.from.level", ("level", from.Level + 1));
			}
			return game?.Unit(from.Unit) != null ? StudioText.Get("unit_fields.from.game", ("unit", from.Unit)) : StudioText.Get("unit_fields.from.mod", ("unit", from.Unit));
		}

		/// <summary>What a state does: its words, else a boss fight's marker, else how many of the game's units start with it, else the modder's own.</summary>
		public static string State(string state, CharacterFieldNames names)
		{
			string own = CharacterVocabulary.Described(state) ? UnitFieldNames.State(state) : null;
			if (own != null)
			{
				return own;
			}
			if (CharacterVocabulary.BossMarker(state))
			{
				return StudioText.Get("unit_fields.state.marker");
			}
			int count = CharacterVocabulary.Count(names?.Game.States ?? new Dictionary<string, int>(), state);
			return count > 0 ? StudioText.Plural("unit_fields.state.generic", count) : StudioText.Get("unit_fields.state.own");
		}

		/// <summary>What a tag does: its words, else how many of the game's units have it, else the modder's own.</summary>
		public static string Tag(string tag, CharacterFieldNames names)
		{
			string own = UnitFieldNames.Tag(tag);
			if (own != null)
			{
				return own;
			}
			int count = CharacterVocabulary.Count(names?.Game.Tags ?? new Dictionary<string, int>(), tag);
			return count > 0 ? StudioText.Plural("unit_fields.tag.generic", count) : StudioText.Get("unit_fields.tag.own");
		}

		/// <summary>What a stat is: its plain name and how many of the game's units set it.</summary>
		public static string Stat(string stat, CharacterFieldNames names)
		{
			int count = CharacterVocabulary.Count(names?.Game.Stats ?? new Dictionary<string, int>(), stat);
			string used = count > 0 ? StudioText.Plural("unit_fields.help.stat_count", count) : StudioText.Get("unit_fields.help.stat_none");
			string name = CharacterWords.Stat(stat);
			return name == stat ? StudioText.Get("unit_fields.help.stat_plain", ("stat", stat), ("count", used)) : StudioText.Get("unit_fields.help.stat", ("stat", stat), ("name", name), ("count", used));
		}

		/// <summary>The help of the part of a unit's JSON on the line at a place in its text (from 0): a key's meaning, a stat's, a state's, a config's, a level's picks, a sound part's; null over nothing.</summary>
		public static string HoverAt(string text, int place, CharacterFieldNames names)
		{
			List<object> path = PathAt(text, place);
			if (path == null || path.Count == 0 || !(path[0] is string key))
			{
				return null;
			}
			if (path.Count >= 2 && path[1] is string inner)
			{
				switch (key)
				{
					case "stats":
						return Stat(inner, names);
					case CharacterFields.States:
						return StudioText.Get("unit_fields.help.state", ("state", inner), ("help", State(inner, names)));
					case CharacterFields.Configs:
						return StudioText.Get("unit_fields.help.config", ("name", inner));
					case "skillProgression":
						return StudioText.Get("unit_fields.help.picks", ("level", inner));
					case "soundConfig":
						return inner == "assetId" ? StudioText.Get("unit_fields.help.asset_id") : inner == "sounds" ? StudioText.Get("unit_fields.help.sounds") : null;
				}
			}
			string help = UnitFieldNames.Key(key);
			return help != null ? StudioText.Get("unit_fields.help.key", ("key", key), ("help", help)) : StudioText.Get("unit_fields.help.unknown_key", ("key", key));
		}

		/// <summary>The deepest part of a JSON text starting on the line at a place (from 0), as its steps; null when none starts there.</summary>
		public static List<object> PathAt(string text, int place)
		{
			if (string.IsNullOrEmpty(text) || place < 0)
			{
				return null;
			}
			place = Math.Min(place, text.Length);
			int line = 1 + text.Take(place).Count(c => c == '\n');
			List<object> deepest = null;
			foreach (KeyValuePair<string, int> part in CodeJson.Lines(text))
			{
				if (part.Value != line || part.Key.Length == 0)
				{
					continue;
				}
				List<object> steps = part.Key.Split('\u001f').Select(s => s.StartsWith("#", StringComparison.Ordinal) && int.TryParse(s.Substring(1), out int index) ? (object)index : s.Substring(1)).ToList();
				if (deepest == null || steps.Count > deepest.Count)
				{
					deepest = steps;
				}
			}
			return deepest;
		}
	}
}
