using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ironhide.IronJSON;
using Lokr.Studio.Characters;

namespace Lokr.Studio
{
	/// <summary>The character as the workbench shows it before it is saved: one unit per level, each stating everything the draft holds for it (its body, basic attack, skills and every stat) over the unit it stands in for (the saved level, else the level before it, else the game hero it was started from, else its base), written as an unsaved unit file of the mod (never on disk) that the stage draws and the rules cast with, so every edit shows at once.</summary>
	public static class WorkbenchPreview
	{
		/// <summary>The unsaved unit file's name, in the mod's units folder.</summary>
		public const string FileName = "studio-workbench-preview.json";

		/// <summary>The start of the preview units' ids, which pickers leave out.</summary>
		public const string IdPrefix = "StudioWorkbenchPreview";

		/// <summary>The preview unit of a level (0 for the first).</summary>
		public static string UnitId(int level)
		{
			return IdPrefix + "L" + (level + 1).ToString(CultureInfo.InvariantCulture);
		}

		/// <summary>Whether a unit id is one of the preview's.</summary>
		public static bool IsPreview(string unitId)
		{
			return unitId != null && unitId.StartsWith(IdPrefix, StringComparison.Ordinal);
		}

		/// <summary>The unsaved unit file's full path in a mod.</summary>
		public static string FilePath(string modRoot)
		{
			return Path.Combine(Path.GetFullPath(modRoot), CharacterUnits.Folder, FileName);
		}

		/// <summary>The unit each level's preview stands in for: the level's own unit when the content has it (a saved level), else the level before's preview, else (the first level) the game hero it was started from, else its base, else the game's Base.</summary>
		public static List<string> Parents(CharacterDraft draft, Func<string, bool> contentHas, ICharacterSource source)
		{
			List<string> parents = new List<string>();
			List<string> startedFrom = draft.StartedFrom != null && source != null ? new CharacterChain(null, source).Levels(draft.StartedFrom) : new List<string>();
			for (int i = 0; i < draft.Levels.Count; i++)
			{
				string own = draft.Levels[i].UnitId;
				if (draft.Saved && contentHas != null && contentHas(own))
				{
					parents.Add(own);
				}
				else if (i < startedFrom.Count)
				{
					parents.Add(startedFrom[i]);
				}
				else if (i > 0)
				{
					parents.Add(UnitId(i - 1));
				}
				else
				{
					parents.Add(string.IsNullOrEmpty(draft.Base) ? "Base" : draft.Base);
				}
			}
			return parents;
		}

		/// <summary>The unsaved unit file's text: a preview unit per level over its parent (Parents), stating the draft's body (Model, MetaExo), basic attack, skills (the AI's moves and traits), each of the level's stats and what its fields give over the parent (states, tags, configs, shader: Fields; with the game's units from source); the previews have their own unique id (the first preview's), heroes' and enemies' alike, so they never share the saved character's (every saved character has one: the game's parser reported the clash as an error for an enemy's previews).</summary>
		public static string Text(CharacterDraft draft, IReadOnlyList<string> parents, Func<string, string> behaviorOf, ICharacterSource source = null)
		{
			JSONObject levels = new JSONObject();
			List<CharacterFieldSource> previous = null;
			List<string> skills = draft.Skills(behaviorOf);
			for (int i = 0; i < draft.Levels.Count; i++)
			{
				JSONObject unit = new JSONObject();
				unit["InheritsFrom"] = parents[i];
				unit["UniqueId"] = UnitId(0);
				if (!string.IsNullOrEmpty(draft.Body.Model))
				{
					unit["Model"] = BodyLooks.Model(draft);
				}
				if (!string.IsNullOrEmpty(draft.Body.MetaExo))
				{
					unit["MetaExo"] = draft.Body.MetaExo;
				}
				if (!string.IsNullOrEmpty(draft.BasicAttack))
				{
					unit["defaultSkill"] = draft.BasicAttack;
				}
				JSONArray list = new JSONArray();
				foreach (string skill in skills.Where(s => !string.IsNullOrEmpty(s)))
				{
					list.Add(skill);
				}
				unit["skills"] = list;
				JSONObject stats = new JSONObject();
				foreach (KeyValuePair<string, double> stat in draft.Levels[i].Stats.OrderBy(s => s.Key, StringComparer.Ordinal))
				{
					stats[stat.Key] = stat.Value;
				}
				stats[CharacterStats.Level] = i + 1;
				unit["stats"] = stats;
				List<CharacterFieldSource> chain = CharacterFields.Chain(draft, i, source);
				List<CharacterFieldSource> over = i > 0 && parents[i] == UnitId(i - 1) && previous != null ? previous : ChainOf(draft, parents[i], source);
				Fields(unit, chain, over);
				previous = chain;
				levels[UnitId(i)] = unit;
			}
			JSONObject root = new JSONObject();
			root["units"] = levels;
			return CharacterJson.Write(root);
		}

		/// <summary>The units a unit of the files or the game inherits from, itself first, as field sources.</summary>
		private static List<CharacterFieldSource> ChainOf(CharacterDraft draft, string unitId, ICharacterSource source)
		{
			CharacterChain chain = new CharacterChain(draft.files?.unitFiles, source, draft.files?.preferred);
			return chain.Ancestry(unitId).Select(u => new CharacterFieldSource { Unit = u.Id, Own = u.Own }).ToList();
		}

		/// <summary>States in the preview unit what the level's fields give over the unit it stands in for, so the stage plays them before they are saved: each state turned on or off (1, or minus what it inherits), the tags it has that the other hasn't, each config of another value, and its shader when another.</summary>
		private static void Fields(JSONObject unit, List<CharacterFieldSource> chain, List<CharacterFieldSource> over)
		{
			Dictionary<string, int> wanted = CharacterFields.StatesOf(chain);
			Dictionary<string, int> given = CharacterFields.StatesOf(over);
			JSONObject states = new JSONObject();
			foreach (string state in wanted.Keys.Concat(given.Keys).Distinct())
			{
				int had = given.TryGetValue(state, out int value) ? value : 0;
				bool on = wanted.TryGetValue(state, out int shown) && shown > 0;
				if (on != had > 0)
				{
					states[state] = on ? 1 : -Math.Max(1, had);
				}
			}
			if (states.Count > 0)
			{
				unit[CharacterFields.States] = states;
			}
			List<string> tags = CharacterFields.TagsOf(over).Select(t => t.tag).ToList();
			List<string> added = CharacterFields.TagsOf(chain).Select(t => t.tag).Where(t => !tags.Contains(t)).ToList();
			if (added.Count > 0)
			{
				unit[CharacterFields.Tags] = string.Join("|", added);
			}
			Dictionary<string, string> configs = Configs(over);
			JSONObject changed = new JSONObject();
			foreach (KeyValuePair<string, string> config in Configs(chain))
			{
				if (!configs.TryGetValue(config.Key, out string had) || had != config.Value)
				{
					changed[config.Key] = config.Value;
				}
			}
			if (changed.Count > 0)
			{
				unit[CharacterFields.Configs] = changed;
			}
			JSONNode shader = Nearest(chain, "shader");
			if (shader != null && !CharacterJson.Same(shader, Nearest(over, "shader")))
			{
				unit["shader"] = shader.Clone();
			}
		}

		private static Dictionary<string, string> Configs(List<CharacterFieldSource> chain)
		{
			Dictionary<string, string> configs = new Dictionary<string, string>(StringComparer.Ordinal);
			for (int i = chain.Count - 1; i >= 0; i--)
			{
				JSONNode own = chain[i].Own?[CharacterFields.Configs];
				if (!CharacterJson.Missing(own) && own.IsObject)
				{
					foreach (KeyValuePair<string, JSONNode> config in own.Linq)
					{
						configs[config.Key] = CharacterFields.TextOf(config.Value) ?? "";
					}
				}
			}
			return configs;
		}

		private static JSONNode Nearest(List<CharacterFieldSource> chain, string key)
		{
			foreach (CharacterFieldSource unit in chain)
			{
				if (!CharacterJson.Missing(unit.Own) && unit.Own.IsObject && unit.Own.HasKey(key))
				{
					return unit.Own[key];
				}
			}
			return null;
		}
	}
}
