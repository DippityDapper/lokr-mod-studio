using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The workbench session's unit fields (UnitFilePage): every stat typed at a level (negatives and decimals, a floor only where the game needs one), a stat added or taken off, each always-on state, tag, config, text field and skill-pool entry changed at a level (CharacterFields), and a level's whole unit typed as JSON taken as one change (CharacterFiles.ApplyUnit); each change one step of Undo.</summary>
	public sealed partial class WorkbenchSession
	{
		/// <summary>The names the character's fields are checked against: the game's units', the mod's, and the stats a unit can have (the game's data and code, with the content's mods'), read once for the content held.</summary>
		public CharacterFieldNames FieldNames
		{
			get
			{
				StudioContent content = Content;
				if (fieldNames == null || fieldNamesFor != content)
				{
					IReadOnlyCollection<string> stats = null;
					try
					{
						stats = content != null ? Abilities.Advanced.GameStats.Of(content) : null;
					}
					catch (Exception exception)
					{
						UnityEngine.Debug.LogWarning("STUDIO_WORKBENCH the game's stat names couldn't be read: " + exception.Message);
					}
					fieldNames = CharacterFieldChecks.NamesFor(Draft, Source, stats);
					fieldNamesFor = content;
				}
				return fieldNames;
			}
		}

		private CharacterFieldNames fieldNames;

		private StudioContent fieldNamesFor;

		/// <summary>Sets a stat at a level (0 for the first; -1: the level shown) to a typed value (kept at its floor: CharacterStats.Floor); returns whether it changed.</summary>
		public bool SetStat(string stat, double value, int level = -1)
		{
			if (string.IsNullOrWhiteSpace(stat) || stat == CharacterStats.Level || double.IsNaN(value) || double.IsInfinity(value))
			{
				return false;
			}
			CharacterLevel at = LevelAt(level);
			double? floor = CharacterStats.Floor(stat);
			value = CharacterStats.Round(floor.HasValue ? Math.Max(floor.Value, value) : value);
			if (at.Get(stat) is double now && Math.Abs(now - value) < 1e-9)
			{
				return false;
			}
			at.Set(stat.Trim(), value);
			Touch(WorkbenchChange.Stats);
			StudioEvents.Raise("stat.changed", ("stat", stat));
			return true;
		}

		/// <summary>Takes a stat off at a level (-1: the level shown): one it states itself goes from its file, one it inherits shows its parent's value again; returns whether it had one.</summary>
		public bool RemoveStat(string stat, int level = -1)
		{
			CharacterLevel at = LevelAt(level);
			if (stat == CharacterStats.Level || at.Get(stat) == null)
			{
				return false;
			}
			at.Remove(stat);
			Touch(WorkbenchChange.Stats);
			return true;
		}

		/// <summary>The stats the level shown has beyond the main five and the ten under More stats, by name.</summary>
		public List<string> OtherStats(int level = -1)
		{
			return LevelAt(level).Stats.Keys.Where(s => s != CharacterStats.Level && !CharacterStats.Main.Contains(s) && !CharacterStats.More.Contains(s)).OrderBy(s => s, StringComparer.Ordinal).ToList();
		}

		/// <summary>Turns an always-on state on or off at a level (-1: the level shown); returns whether it changed.</summary>
		public bool SetState(string state, bool on, int level = -1)
		{
			return Noted(CharacterFields.SetState(Draft, LevelIndex(level), state, on, Source));
		}

		/// <summary>Gives a level a tag (-1: the level shown); returns whether it was added.</summary>
		public bool AddTag(string tag, int level = -1)
		{
			return Noted(CharacterFields.AddTag(Draft, LevelIndex(level), tag, Source));
		}

		/// <summary>Takes a tag the level states itself away (-1: the level shown); returns whether it was taken away.</summary>
		public bool RemoveTag(string tag, int level = -1)
		{
			return Noted(CharacterFields.RemoveTag(Draft, LevelIndex(level), tag));
		}

		/// <summary>Sets a text field (attack type, figure on the map, icon, background, unit class) at a level (-1: the level shown; blank: inherited again); returns whether it changed.</summary>
		public bool SetField(string key, string value, int level = -1)
		{
			return Noted(CharacterFields.SetText(Draft, LevelIndex(level), key, value));
		}

		/// <summary>Sets a config at a level (-1: the level shown); returns whether it changed.</summary>
		public bool SetConfig(string key, string value, int level = -1)
		{
			return Noted(CharacterFields.SetConfig(Draft, LevelIndex(level), key, value));
		}

		/// <summary>Takes a config the level states itself away (-1: the level shown); returns whether it was taken away.</summary>
		public bool RemoveConfig(string key, int level = -1)
		{
			return Noted(CharacterFields.RemoveConfig(Draft, LevelIndex(level), key));
		}

		/// <summary>Adds an ability to the level's skill pool (-1: the level shown); returns whether it was added.</summary>
		public bool AddToPool(string ability, int level = -1)
		{
			return Noted(CharacterFields.AddToPool(Draft, LevelIndex(level), ability, Source));
		}

		/// <summary>Takes an ability out of the level's own skill pool (-1: the level shown); returns whether it was taken out.</summary>
		public bool RemoveFromPool(string ability, int level = -1)
		{
			return Noted(CharacterFields.RemoveFromPool(Draft, LevelIndex(level), ability));
		}

		/// <summary>A level's unit as saving would write it, as JSON text (CharacterFiles.UnitText), or null.</summary>
		public string UnitText(int level)
		{
			return CharacterFiles.UnitText(Draft, Source, level);
		}

		/// <summary>Takes a level's unit typed as JSON as one change (CharacterFiles.ApplyUnit; the body read again when it changed); returns why not in words, or null when it was taken (or nothing changed).</summary>
		public string ApplyUnit(int level, string text)
		{
			JSONNode typed = CharacterJson.Read(text);
			if (CharacterJson.Missing(typed))
			{
				return StudioText.Get("unit_fields.apply.not_json");
			}
			string before = UnitText(level);
			if (before != null && CharacterJson.Same(CharacterJson.Read(before), typed))
			{
				return null;
			}
			CharacterBody body = Draft.Body;
			string why = CharacterFiles.ApplyUnit(Draft, Source, level, typed);
			if (why != null)
			{
				return Refusal(why);
			}
			bool bodyChanged = !ReferenceEquals(body, Draft.Body);
			Touch(WorkbenchChange.Fields);
			if (bodyChanged)
			{
				Refresh(WorkbenchChange.Body);
			}
			StudioEvents.Raise("character.unit_applied", ("level", (level + 1).ToString(CultureInfo.InvariantCulture)));
			return null;
		}

		/// <summary>Why a typed unit wasn't taken, in words (CharacterFiles.ApplyUnit's code).</summary>
		public static string Refusal(string code)
		{
			if (code != null && code.StartsWith("stat:", StringComparison.Ordinal))
			{
				return StudioText.Get("unit_fields.apply.stat", ("stat", code.Substring(5)));
			}
			switch (code)
			{
				case "object": return StudioText.Get("unit_fields.apply.object");
				case "stats": return StudioText.Get("unit_fields.apply.stats");
				case "unique_id": return StudioText.Get("unit_fields.apply.unique_id");
				default: return StudioText.Get("unit_fields.apply.not_json");
			}
		}

		/// <summary>A level's field problems as the game's parser would find them in its unit as saving would write it (for its JSON's marks).</summary>
		public List<CharacterFieldProblem> FieldProblems(int level)
		{
			JSONNode own = CharacterFiles.UnitObject(Draft, Source, level);
			return own == null ? new List<CharacterFieldProblem>() : CharacterFieldChecks.Check(own, FieldNames);
		}

		private int LevelIndex(int level)
		{
			int at = level < 0 ? Level : level;
			return Math.Max(0, Math.Min(Draft.Levels.Count - 1, at));
		}

		private CharacterLevel LevelAt(int level)
		{
			return Draft.Levels[LevelIndex(level)];
		}

		private bool Noted(bool changed)
		{
			if (changed)
			{
				Touch(WorkbenchChange.Fields);
			}
			return changed;
		}
	}
}
