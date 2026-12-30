using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Characters
{
	/// <summary>One unit a level's values come from: the draft's level (Level its place, Own its fields as edited) or a unit of the mod's files or the game's (Level -1, Own its own fields as its file writes them).</summary>
	public sealed class CharacterFieldSource
	{
		/// <summary>The unit's id.</summary>
		public string Unit;

		/// <summary>The draft's level it is (0 for the first), or -1 for a unit of the files or the game.</summary>
		public int Level = -1;

		/// <summary>Its own fields.</summary>
		public JSONNode Own;
	}

	/// <summary>A character's unit fields beyond what the workbench models elsewhere (CharacterLevel.Fields), read and changed as the game's parser builds them (UnityDefinitionsParser): states added up through the chain and kept between 0 and 1 (1 on, -1 turning an inherited one off), tags and the skill pool joined, configs merged key by key, a text field (attack type, icon, background, unit class, figure on the map) from the nearest unit that states it. Each value of the level shown, and where an inherited one comes from.</summary>
	public static class CharacterFields
	{
		/// <summary>The always-on states key.</summary>
		public const string States = "states";

		/// <summary>The tags key (one text, | between tags).</summary>
		public const string Tags = "cinematicTags";

		/// <summary>The configs key (text values by name).</summary>
		public const string Configs = "configs";

		/// <summary>The skill pool key (a list of abilities).</summary>
		public const string SkillPool = "skillPool";

		/// <summary>The attack type key (the damage icon on the hero screens).</summary>
		public const string AttackType = "AttackType";

		/// <summary>The unit icon key.</summary>
		public const string Icon = "Icon";

		/// <summary>The background key.</summary>
		public const string Background = "Background";

		/// <summary>The unit class key.</summary>
		public const string UnitClass = "UnitClass";

		/// <summary>The figure on the map key (the party token's part).</summary>
		public const string UnitOnMap = "UnitOnMap";

		/// <summary>The text fields the controls edit, in the order shown.</summary>
		public static readonly IReadOnlyList<string> TextKeys = new[] { AttackType, UnitOnMap, Icon, Background, UnitClass };

		/// <summary>Every key the game's parser reads in a unit definition, in the order the reference lists them.</summary>
		public static readonly IReadOnlyList<string> GameKeys = new[] { "InheritsFrom", "UniqueId", "Name", UnitClass, Icon, Background, AttackType, "MetaExo", "shader", "Model", "stats", "skills", SkillPool, States, "defaultSkill", "nextLevelArchetype", Tags, "soundConfig", Configs, UnitOnMap, "PortraitBackgroundColor", "skillProgression" };

		/// <summary>The keys the workbench models for a character's first level (its base, unique id, name key, body, basic attack, skills, level picks, portrait colour, stats); kept out of its Fields.</summary>
		public static readonly IReadOnlyList<string> FirstLevelModeled = new[] { "InheritsFrom", "UniqueId", "Name", "Model", "MetaExo", "defaultSkill", "PortraitBackgroundColor", "skills", "skillProgression", "stats" };

		private const int Deepest = 50;

		/// <summary>Whether the workbench models a key of a level elsewhere (its stats at every level; the first level's base, ids, body, abilities and colour), so it isn't one of the level's Fields.</summary>
		public static bool Modeled(string key, int level)
		{
			return key == "stats" || level == 0 && FirstLevelModeled.Contains(key);
		}

		/// <summary>Whether the game's parser reads a key of a unit definition.</summary>
		public static bool Known(string key)
		{
			return GameKeys.Contains(key);
		}

		/// <summary>A level's Fields from its unit's own object: every key the workbench doesn't model, cloned, in the file's order.</summary>
		public static JSONNode FieldsOf(JSONNode own, int level)
		{
			JSONObject fields = new JSONObject();
			if (CharacterJson.Missing(own) || !own.IsObject)
			{
				return fields;
			}
			foreach (KeyValuePair<string, JSONNode> field in own.Linq)
			{
				if (!Modeled(field.Key, level))
				{
					fields[field.Key] = field.Value.Clone();
				}
			}
			return fields;
		}

		/// <summary>The units a level's values come from, nearest first: the level itself (its Fields as edited), then the units it inherits from (the draft's earlier levels as edited, then the mod's files' and the game's), as far as they are known.</summary>
		public static List<CharacterFieldSource> Chain(CharacterDraft draft, int level, ICharacterSource source)
		{
			List<CharacterFieldSource> chain = new List<CharacterFieldSource>();
			if (draft == null || level < 0 || level >= draft.Levels.Count)
			{
				return chain;
			}
			CharacterChain files = new CharacterChain(draft.files?.unitFiles, source, draft.files?.preferred);
			HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
			int at = level;
			string id = draft.Levels[level].UnitId;
			while (id != null && chain.Count < Deepest && seen.Add(id))
			{
				int index = at >= 0 ? at : IndexOf(draft, id);
				if (index >= 0)
				{
					CharacterLevel shown = draft.Levels[index];
					chain.Add(new CharacterFieldSource { Unit = shown.UnitId, Level = index, Own = shown.fields });
					id = ParentOf(draft, index);
					at = -1;
					continue;
				}
				CharacterUnit unit = files.Unit(id);
				if (unit == null)
				{
					break;
				}
				chain.Add(new CharacterFieldSource { Unit = unit.Id, Own = unit.Own });
				id = unit.Parent;
			}
			return chain;
		}

		/// <summary>The unit a draft's level inherits from: the first level its base; a later one its own InheritsFrom, else the level before it.</summary>
		public static string ParentOf(CharacterDraft draft, int level)
		{
			if (level <= 0)
			{
				return string.IsNullOrEmpty(draft.Base) ? null : draft.Base;
			}
			string own = CharacterUnits.Text(draft.Levels[level].fields, "InheritsFrom");
			return own ?? draft.Levels[level - 1].UnitId;
		}

		/// <summary>The value a level would have for a stat without its own (its parent's: the draft's level before it as edited, else the files' or the game's unit), and where that comes from; nulls when nothing gives one.</summary>
		public static (double? value, CharacterFieldSource from) InheritedStat(CharacterDraft draft, int level, string stat, ICharacterSource source)
		{
			if (draft == null || level < 0 || level >= draft.Levels.Count)
			{
				return (null, null);
			}
			string parent = ParentOf(draft, level);
			int index = parent == null ? -1 : IndexOf(draft, parent);
			if (index >= 0 && index != level)
			{
				return (draft.Levels[index].Get(stat), new CharacterFieldSource { Unit = parent, Level = index, Own = draft.Levels[index].fields });
			}
			CharacterChain files = new CharacterChain(draft.files?.unitFiles, source, draft.files?.preferred);
			foreach (CharacterUnit unit in files.Ancestry(parent))
			{
				JSONNode stats = unit.Own["stats"];
				if (!CharacterJson.Missing(stats) && stats.IsObject && stats.HasKey(stat))
				{
					return (CharacterChain.Number(stats[stat]), new CharacterFieldSource { Unit = unit.Id, Own = unit.Own });
				}
			}
			return (null, null);
		}

		private static int IndexOf(CharacterDraft draft, string unitId)
		{
			for (int i = 0; i < draft.Levels.Count; i++)
			{
				if (draft.Levels[i].UnitId == unitId)
				{
					return i;
				}
			}
			return -1;
		}

		/// <summary>A state's value as the game reads it: a whole number (true 1, false 0), anything else 0.</summary>
		public static int StateValue(JSONNode value)
		{
			if (CharacterJson.Missing(value))
			{
				return 0;
			}
			if (value.IsBoolean)
			{
				return value.AsBool ? 1 : 0;
			}
			return (value.IsNumber || value.IsString) && int.TryParse(value.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : 0;
		}

		/// <summary>The states a chain (nearest first) gives, as the game builds them: the farthest unit's as written, each nearer unit's added and kept between 0 and 1.</summary>
		public static Dictionary<string, int> StatesOf(IReadOnlyList<CharacterFieldSource> chain)
		{
			Dictionary<string, int> states = new Dictionary<string, int>(StringComparer.Ordinal);
			for (int i = chain.Count - 1; i >= 0; i--)
			{
				JSONNode own = chain[i].Own?[States];
				if (CharacterJson.Missing(own) || !own.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, JSONNode> state in own.Linq)
				{
					int value = StateValue(state.Value);
					states[state.Key] = i == chain.Count - 1 ? value : Math.Min(Math.Max(0, (states.TryGetValue(state.Key, out int had) ? had : 0) + value), 1);
				}
			}
			return states;
		}

		/// <summary>The states a level has on (value above 0), in the order they were first stated.</summary>
		public static List<string> StatesOn(CharacterDraft draft, int level, ICharacterSource source)
		{
			return StatesOf(Chain(draft, level, source)).Where(s => s.Value > 0).Select(s => s.Key).ToList();
		}

		/// <summary>The states a level's own Fields state, by name (1 on, -1 off, as written).</summary>
		public static Dictionary<string, int> OwnStates(CharacterDraft draft, int level)
		{
			JSONNode own = draft.Levels[level].fields[States];
			return CharacterJson.Missing(own) || !own.IsObject ? new Dictionary<string, int>(StringComparer.Ordinal) : own.Linq.ToDictionary(s => s.Key, s => StateValue(s.Value), StringComparer.Ordinal);
		}

		/// <summary>Turns a state on or off at a level: its own value made what turns it so over what it inherits (1 on, -1 off), or taken out when it inherits that already; returns whether anything changed.</summary>
		public static bool SetState(CharacterDraft draft, int level, string state, bool on, ICharacterSource source)
		{
			if (string.IsNullOrWhiteSpace(state))
			{
				return false;
			}
			state = state.Trim();
			List<CharacterFieldSource> chain = Chain(draft, level, source);
			int inherited = StatesOf(chain.Skip(1).ToList()).TryGetValue(state, out int value) ? value : 0;
			bool now = StatesOf(chain).TryGetValue(state, out int shown) && shown > 0;
			if (now == on)
			{
				return false;
			}
			JSONNode fields = draft.Levels[level].fields;
			JSONNode own = fields[States];
			if (CharacterJson.Missing(own) || !own.IsObject)
			{
				own = new JSONObject();
				fields[States] = own;
			}
			if (inherited > 0 == on)
			{
				own.Remove(state);
				if (own.Count == 0 && !draft.Levels[level].loadedFields.HasKey(States))
				{
					fields.Remove(States);
				}
			}
			else
			{
				own[state] = on ? 1 : -Math.Max(1, inherited);
			}
			return true;
		}

		/// <summary>The tags a level's own text splits into (| between them, spaces trimmed, empty ones left out).</summary>
		public static List<string> Split(JSONNode tags)
		{
			if (CharacterJson.Missing(tags) || !(tags.IsString || tags.IsNumber))
			{
				return new List<string>();
			}
			return tags.Value.Split('|').Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
		}

		/// <summary>The tags a chain (nearest first) gives, as the game joins them: the farthest unit's first, each nearer unit's added when new; each with the unit it comes from.</summary>
		public static List<(string tag, CharacterFieldSource from)> TagsOf(IReadOnlyList<CharacterFieldSource> chain)
		{
			List<(string, CharacterFieldSource)> tags = new List<(string, CharacterFieldSource)>();
			for (int i = chain.Count - 1; i >= 0; i--)
			{
				foreach (string tag in Split(chain[i].Own?[Tags]))
				{
					if (!tags.Any(t => t.Item1 == tag))
					{
						tags.Add((tag, chain[i]));
					}
				}
			}
			return tags;
		}

		/// <summary>The tags a level has (its own and inherited), in the game's order.</summary>
		public static List<string> TagList(CharacterDraft draft, int level, ICharacterSource source)
		{
			return TagsOf(Chain(draft, level, source)).Select(t => t.tag).ToList();
		}

		/// <summary>The tags a level states itself.</summary>
		public static List<string> OwnTags(CharacterDraft draft, int level)
		{
			return Split(draft.Levels[level].fields[Tags]);
		}

		/// <summary>Gives a level a tag of its own (not when it has it already, its own or inherited); returns whether it was added.</summary>
		public static bool AddTag(CharacterDraft draft, int level, string tag, ICharacterSource source)
		{
			tag = (tag ?? "").Trim().Replace("|", "");
			if (tag.Length == 0 || TagList(draft, level, source).Contains(tag))
			{
				return false;
			}
			JSONNode fields = draft.Levels[level].fields;
			List<string> own = OwnTags(draft, level);
			own.Add(tag);
			fields[Tags] = string.Join("|", own);
			return true;
		}

		/// <summary>Takes a tag the level states itself away (an inherited one can't be: the game joins its parents' tags to its own); returns whether it was taken away.</summary>
		public static bool RemoveTag(CharacterDraft draft, int level, string tag)
		{
			JSONNode fields = draft.Levels[level].fields;
			List<string> own = OwnTags(draft, level);
			if (!own.Remove(tag))
			{
				return false;
			}
			if (own.Count == 0)
			{
				fields.Remove(Tags);
			}
			else
			{
				fields[Tags] = string.Join("|", own);
			}
			return true;
		}

		/// <summary>A field's text as the game reads it (a text, number or true/false; a list or object reads as none), or null.</summary>
		public static string TextOf(JSONNode value)
		{
			if (CharacterJson.Missing(value))
			{
				return null;
			}
			if (value.IsBoolean)
			{
				return value.AsBool ? "1" : "0";
			}
			return value.IsString || value.IsNumber ? value.Value : null;
		}

		/// <summary>A text field's value at a level (its own, else the nearest unit's it inherits from that states one) and where it comes from, or nulls.</summary>
		public static (string value, CharacterFieldSource from) Text(CharacterDraft draft, int level, string key, ICharacterSource source)
		{
			foreach (CharacterFieldSource unit in Chain(draft, level, source))
			{
				string value = CharacterJson.Missing(unit.Own) || !unit.Own.HasKey(key) ? null : TextOf(unit.Own[key]);
				if (value != null)
				{
					return (value, unit);
				}
			}
			return (null, null);
		}

		/// <summary>A text field the level states itself, or null.</summary>
		public static string OwnText(CharacterDraft draft, int level, string key)
		{
			JSONNode fields = draft.Levels[level].fields;
			return fields.HasKey(key) ? TextOf(fields[key]) : null;
		}

		/// <summary>Sets a text field at a level (blank: its own taken away, so it inherits again); returns whether anything changed.</summary>
		public static bool SetText(CharacterDraft draft, int level, string key, string value)
		{
			JSONNode fields = draft.Levels[level].fields;
			value = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
			if (value == null)
			{
				if (!fields.HasKey(key))
				{
					return false;
				}
				fields.Remove(key);
				return true;
			}
			if (fields.HasKey(key) && fields[key].IsString && fields[key].Value == value)
			{
				return false;
			}
			fields[key] = value;
			return true;
		}

		/// <summary>The configs a level has (merged key by key from the farthest unit to itself), each with where it comes from.</summary>
		public static List<(string key, string value, CharacterFieldSource from)> ConfigList(CharacterDraft draft, int level, ICharacterSource source)
		{
			List<CharacterFieldSource> chain = Chain(draft, level, source);
			List<(string key, string value, CharacterFieldSource from)> configs = new List<(string, string, CharacterFieldSource)>();
			for (int i = chain.Count - 1; i >= 0; i--)
			{
				JSONNode own = chain[i].Own?[Configs];
				if (CharacterJson.Missing(own) || !own.IsObject)
				{
					continue;
				}
				foreach (KeyValuePair<string, JSONNode> config in own.Linq)
				{
					int at = configs.FindIndex(c => c.key == config.Key);
					(string, string, CharacterFieldSource) value = (config.Key, TextOf(config.Value) ?? "", chain[i]);
					if (at >= 0)
					{
						configs[at] = value;
					}
					else
					{
						configs.Add(value);
					}
				}
			}
			return configs;
		}

		/// <summary>Sets a config at a level (its own value of that key); returns whether anything changed.</summary>
		public static bool SetConfig(CharacterDraft draft, int level, string key, string value)
		{
			key = (key ?? "").Trim();
			if (key.Length == 0)
			{
				return false;
			}
			JSONNode fields = draft.Levels[level].fields;
			JSONNode own = fields[Configs];
			if (CharacterJson.Missing(own) || !own.IsObject)
			{
				own = new JSONObject();
				fields[Configs] = own;
			}
			value = value ?? "";
			if (own.HasKey(key) && TextOf(own[key]) == value)
			{
				return false;
			}
			own[key] = value;
			return true;
		}

		/// <summary>Takes a config the level states itself away (an inherited one then shows its parent's value); returns whether it was taken away.</summary>
		public static bool RemoveConfig(CharacterDraft draft, int level, string key)
		{
			JSONNode fields = draft.Levels[level].fields;
			JSONNode own = fields[Configs];
			if (CharacterJson.Missing(own) || !own.IsObject || !own.HasKey(key))
			{
				return false;
			}
			own.Remove(key);
			if (own.Count == 0 && !draft.Levels[level].loadedFields.HasKey(Configs))
			{
				fields.Remove(Configs);
			}
			return true;
		}

		/// <summary>The skill pool a level has (joined from the farthest unit to itself), each with where it comes from.</summary>
		public static List<(string ability, CharacterFieldSource from)> PoolList(CharacterDraft draft, int level, ICharacterSource source)
		{
			List<CharacterFieldSource> chain = Chain(draft, level, source);
			List<(string, CharacterFieldSource)> pool = new List<(string, CharacterFieldSource)>();
			for (int i = chain.Count - 1; i >= 0; i--)
			{
				foreach (string ability in CharacterChain.Names(chain[i].Own?[SkillPool]) ?? new List<string>())
				{
					if (!pool.Any(p => p.Item1 == ability))
					{
						pool.Add((ability, chain[i]));
					}
				}
			}
			return pool;
		}

		/// <summary>The skill pool the level states itself.</summary>
		public static List<string> OwnPool(CharacterDraft draft, int level)
		{
			return CharacterChain.Names(draft.Levels[level].fields[SkillPool]) ?? new List<string>();
		}

		/// <summary>Adds an ability to the level's own skill pool (not one it has already); returns whether it was added.</summary>
		public static bool AddToPool(CharacterDraft draft, int level, string ability, ICharacterSource source)
		{
			ability = (ability ?? "").Trim();
			if (ability.Length == 0 || PoolList(draft, level, source).Any(p => p.ability == ability))
			{
				return false;
			}
			List<string> own = OwnPool(draft, level);
			own.Add(ability);
			draft.Levels[level].fields[SkillPool] = Names(own);
			return true;
		}

		/// <summary>Takes an ability out of the level's own skill pool; returns whether it was taken out.</summary>
		public static bool RemoveFromPool(CharacterDraft draft, int level, string ability)
		{
			List<string> own = OwnPool(draft, level);
			if (!own.Remove(ability))
			{
				return false;
			}
			JSONNode fields = draft.Levels[level].fields;
			if (own.Count == 0)
			{
				fields.Remove(SkillPool);
			}
			else
			{
				fields[SkillPool] = Names(own);
			}
			return true;
		}

		/// <summary>Sets a level's whole Fields at once (the Advanced view's apply): every key the workbench doesn't model, as given.</summary>
		public static void SetFields(CharacterDraft draft, int level, JSONNode own)
		{
			draft.Levels[level].fields = FieldsOf(own, level);
		}

		private static JSONArray Names(IEnumerable<string> names)
		{
			JSONArray array = new JSONArray();
			foreach (string name in names)
			{
				array.Add(name);
			}
			return array;
		}
	}
}
