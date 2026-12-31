using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Characters
{
	/// <summary>A problem of a unit's fields as the game's parser reads them: its code, how much it matters, the part of the unit it is about (keys and item numbers, for its line in the unit's JSON) and its values.</summary>
	public sealed class CharacterFieldProblem
	{
		/// <summary>What it is (CharacterFieldChecks' codes).</summary>
		public string Code;

		/// <summary>How much it matters.</summary>
		public ProblemSeverity Severity;

		/// <summary>The part of the unit it is about: its steps, keys and item numbers.</summary>
		public List<object> Path = new List<object>();

		/// <summary>Its values by name.</summary>
		public Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.Ordinal);

		/// <summary>A value by name, or null.</summary>
		public string this[string name] => Values.TryGetValue(name, out string value) ? value : null;

		/// <summary>The problem in the log's words, for developers.</summary>
		public override string ToString()
		{
			return Severity.ToString().ToLowerInvariant() + " " + Code + " at " + string.Join("/", Path) + (Values.Count == 0 ? "" : " {" + string.Join(", ", Values.Select(v => v.Key + "=" + v.Value)) + "}");
		}
	}

	/// <summary>The names a unit's fields are checked against: the game's units' (CharacterVocabulary), the mod's other units', and the stat names a unit can have (the game's data and code, GameStats; null: the units' only).</summary>
	public sealed class CharacterFieldNames
	{
		/// <summary>The game's units' words.</summary>
		public CharacterVocabulary Game = new CharacterVocabulary();

		/// <summary>The mod's own units' words.</summary>
		public CharacterVocabulary Mod = new CharacterVocabulary();

		/// <summary>Every stat name a unit can have beside the units' own, or null.</summary>
		public IReadOnlyCollection<string> StatNames;

		/// <summary>Whether a state is known: the game's, or the mod's units'.</summary>
		public bool KnowsState(string state)
		{
			return Game.KnowsState(state) || Mod.States.ContainsKey(state);
		}

		/// <summary>Whether a tag is known: the game's, or the mod's units'.</summary>
		public bool KnowsTag(string tag)
		{
			return Game.KnowsTag(tag) || Mod.Tags.ContainsKey(tag);
		}

		/// <summary>Every stat name known.</summary>
		public IEnumerable<string> Stats => Game.Stats.Keys.Concat(Mod.Stats.Keys).Concat(StatNames ?? Array.Empty<string>()).Concat(CharacterStats.Main).Concat(CharacterStats.More).Append(CharacterStats.Level).Distinct();
	}

	/// <summary>The checks of a unit's fields as the game's parser reads them (UnityDefinitionsParser and KeyValuesJson): a key it doesn't read, a null or a list it can't hold (the file then doesn't load), tags that aren't one text and level picks not by level number (no unit loads), a skill pool the game turns into level picks (and one too short for it, which stops every unit loading), a stat or state value it reads as 0, a stat no unit has (with the names closest to it), a state or tag nothing of the game knows, a state the game sets itself, a shader it refuses, a next level it drops; each at its part of the unit's JSON, and the workbench's problems made of them.</summary>
	public static class CharacterFieldChecks
	{
		public const string UnknownField = "unknown_field";
		public const string NullValue = "null_value";
		public const string BadListItem = "bad_list_item";
		public const string NotObject = "not_object";
		public const string NotList = "not_list";
		public const string TagsNotText = "tags_not_text";
		public const string ProgressionLevel = "progression_level";
		public const string PoolBreaks = "pool_breaks";
		public const string PoolMoved = "pool_moved";
		public const string StatNotNumber = "stat_not_number";
		public const string UnknownStat = "unknown_stat";
		public const string StateNotWhole = "state_not_whole";
		public const string UnknownState = "unknown_state";
		public const string GameSetsState = "game_sets_state";
		public const string UnknownTag = "unknown_tag";
		public const string BadShader = "bad_shader";

		/// <summary>A block of a building-block shader the game leaves out (it doesn't go on a unit, isn't a block, has a value it can't read): the body is drawn without it.</summary>
		public const string BlockLeftOut = "block_left_out";
		public const string LevelFour = "level_four";

		/// <summary>The fix code of the workbench's problems made of these: open the unit file at the level named.</summary>
		public const string FixOpen = "open_unit_file";

		/// <summary>Every code these checks give.</summary>
		public static readonly IReadOnlyList<string> Codes = new[] { UnknownField, NullValue, BadListItem, NotObject, NotList, TagsNotText, ProgressionLevel, PoolBreaks, PoolMoved, StatNotNumber, UnknownStat, StateNotWhole, UnknownState, GameSetsState, UnknownTag, BadShader, BlockLeftOut, LevelFour };

		private static readonly string[] ObjectKeys = { "stats", CharacterFields.States, CharacterFields.Configs, "soundConfig", "skillProgression", "shader" };

		private static readonly string[] ListKeys = { "skills", CharacterFields.SkillPool };

		/// <summary>A unit's own fields' problems, worst first (names: what its stats, states and tags are checked against).</summary>
		public static List<CharacterFieldProblem> Check(JSONNode own, CharacterFieldNames names)
		{
			List<CharacterFieldProblem> found = new List<CharacterFieldProblem>();
			if (CharacterJson.Missing(own) || !own.IsObject)
			{
				return found;
			}
			names = names ?? new CharacterFieldNames();
			Nulls(own, new List<object>(), found);
			foreach (KeyValuePair<string, JSONNode> field in own.Linq)
			{
				if (!CharacterFields.Known(field.Key))
				{
					string closest = Closest(field.Key);
					found.Add(Made(UnknownField, ProblemSeverity.Warning, new List<object> { field.Key }, ("key", field.Key), ("closest", closest ?? "")));
				}
				else if (ObjectKeys.Contains(field.Key) && !field.Value.IsObject && !field.Value.IsNull)
				{
					found.Add(Made(NotObject, ProblemSeverity.Warning, new List<object> { field.Key }, ("key", field.Key)));
				}
				else if (ListKeys.Contains(field.Key) && !field.Value.IsArray && !field.Value.IsObject && !field.Value.IsNull)
				{
					found.Add(Made(NotList, ProblemSeverity.Warning, new List<object> { field.Key }, ("key", field.Key)));
				}
			}
			JSONNode tags = own[CharacterFields.Tags];
			if (!CharacterJson.Missing(tags) && !tags.IsNull && !(tags.IsString || tags.IsNumber))
			{
				found.Add(Made(TagsNotText, ProblemSeverity.Error, new List<object> { CharacterFields.Tags }));
			}
			else
			{
				foreach (string tag in CharacterFields.Split(tags).Where(t => !names.KnowsTag(t)))
				{
					found.Add(Made(UnknownTag, ProblemSeverity.Note, new List<object> { CharacterFields.Tags }, ("tag", tag)));
				}
			}
			JSONNode progression = own["skillProgression"];
			if (!CharacterJson.Missing(progression) && progression.IsObject)
			{
				foreach (string level in progression.Linq.Select(p => p.Key).Where(k => !int.TryParse(k, NumberStyles.Integer, CultureInfo.InvariantCulture, out int _)))
				{
					found.Add(Made(ProgressionLevel, ProblemSeverity.Error, new List<object> { "skillProgression", level }, ("level", level)));
				}
			}
			Pool(own, found);
			Stats(own, names, found);
			States(own, names, found);
			JSONNode shader = own["shader"];
			if (!CharacterJson.Missing(shader) && !shader.IsNull)
			{
				try
				{
					Ironhide.Legends.Model.Content.ShaderPresetSpec spec = Ironhide.Legends.Model.Content.ShaderPresetSpec.FromJson(shader).For(Ironhide.Legends.Model.Content.ShaderBlockTarget.Unit);
					foreach (string problem in spec.Problems)
					{
						found.Add(Made(BlockLeftOut, ProblemSeverity.Warning, new List<object> { "shader" }, ("why", problem)));
					}
				}
				catch (FormatException exception)
				{
					found.Add(Made(BadShader, ProblemSeverity.Error, new List<object> { "shader" }, ("why", exception.Message)));
				}
			}
			string next = CharacterUnits.Text(own, "nextLevelArchetype");
			if (next != null && next.EndsWith("4", StringComparison.Ordinal))
			{
				found.Add(Made(LevelFour, ProblemSeverity.Warning, new List<object> { "nextLevelArchetype" }, ("unit", next)));
			}
			return found.OrderBy(p => p.Severity).ToList();
		}

		/// <summary>The game key closest to one it doesn't read (another case, a letter or two off; assetId and sounds belong in soundConfig), or null.</summary>
		public static string Closest(string key)
		{
			if (key == "assetId" || key == "sounds")
			{
				return "soundConfig";
			}
			string same = CharacterFields.GameKeys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
			if (same != null)
			{
				return same;
			}
			return Lokr.Studio.Abilities.Advanced.ExpressionCheck.Closest(key, CharacterFields.GameKeys, 1).FirstOrDefault();
		}

		private static void Nulls(JSONNode node, List<object> path, List<CharacterFieldProblem> found)
		{
			if (node.IsNull)
			{
				found.Add(Made(NullValue, ProblemSeverity.Error, path.ToList()));
				return;
			}
			if (node.IsObject)
			{
				foreach (KeyValuePair<string, JSONNode> child in node.Linq)
				{
					path.Add(child.Key);
					Nulls(child.Value, path, found);
					path.RemoveAt(path.Count - 1);
				}
			}
			else if (node.IsArray)
			{
				int index = 0;
				bool blocks = path.Count >= 2 && Equals(path[path.Count - 1], Ironhide.Legends.Model.Content.ShaderPresetSpec.BlocksKey) && Equals(path[path.Count - 2], "shader");
				foreach (JSONNode item in node.Children)
				{
					path.Add(index);
					if (!(item.IsString || item.IsNumber || item.IsObject && (item.Count == 1 || blocks) || item.IsNull))
					{
						found.Add(Made(BadListItem, ProblemSeverity.Error, path.ToList()));
					}
					else
					{
						Nulls(item, path, found);
					}
					path.RemoveAt(path.Count - 1);
					index++;
				}
			}
		}

		private static void Pool(JSONNode own, List<CharacterFieldProblem> found)
		{
			List<string> pool = CharacterChain.Names(own[CharacterFields.SkillPool]) ?? new List<string>();
			if (pool.Count == 0 || own.HasKey("skillProgression"))
			{
				return;
			}
			bool skills = own.HasKey("skills");
			if (pool.Count < 3 || !skills)
			{
				found.Add(Made(PoolBreaks, ProblemSeverity.Error, new List<object> { CharacterFields.SkillPool }, ("count", pool.Count.ToString(CultureInfo.InvariantCulture)), ("skills", skills ? "1" : "0")));
				return;
			}
			found.Add(Made(PoolMoved, ProblemSeverity.Note, new List<object> { CharacterFields.SkillPool }, ("first", pool[0]), ("second", pool[1]), ("third", pool[2])));
		}

		private static void Stats(JSONNode own, CharacterFieldNames names, List<CharacterFieldProblem> found)
		{
			JSONNode stats = own["stats"];
			if (CharacterJson.Missing(stats) || !stats.IsObject)
			{
				return;
			}
			List<string> known = null;
			foreach (KeyValuePair<string, JSONNode> stat in stats.Linq)
			{
				List<object> path = new List<object> { "stats", stat.Key };
				if (!stat.Value.IsNull && CharacterChain.Number(stat.Value) == null)
				{
					found.Add(Made(StatNotNumber, ProblemSeverity.Warning, path, ("stat", stat.Key)));
				}
				known = known ?? names.Stats.ToList();
				if (!known.Contains(stat.Key))
				{
					(IReadOnlyList<string> closest, bool _) = Lokr.Studio.Abilities.Advanced.GameStats.Closest(stat.Key, known);
					found.Add(Made(UnknownStat, closest.Count > 0 ? ProblemSeverity.Warning : ProblemSeverity.Note, path, ("stat", stat.Key), ("closest", string.Join(", ", closest))));
				}
			}
		}

		private static void States(JSONNode own, CharacterFieldNames names, List<CharacterFieldProblem> found)
		{
			JSONNode states = own[CharacterFields.States];
			if (CharacterJson.Missing(states) || !states.IsObject)
			{
				return;
			}
			foreach (KeyValuePair<string, JSONNode> state in states.Linq)
			{
				List<object> path = new List<object> { CharacterFields.States, state.Key };
				JSONNode value = state.Value;
				bool whole = value.IsBoolean || (value.IsNumber || value.IsString) && int.TryParse(value.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int _);
				if (!whole && !value.IsNull)
				{
					found.Add(Made(StateNotWhole, ProblemSeverity.Warning, path, ("state", state.Key), ("value", value.IsString || value.IsNumber ? value.Value : value.ToString())));
				}
				if (CharacterVocabulary.GameSets.Contains(state.Key) && CharacterFields.StateValue(value) > 0)
				{
					found.Add(Made(GameSetsState, ProblemSeverity.Warning, path, ("state", state.Key)));
				}
				else if (!names.KnowsState(state.Key))
				{
					found.Add(Made(UnknownState, ProblemSeverity.Note, path, ("state", state.Key)));
				}
			}
		}

		/// <summary>The names a draft's fields are checked against: the game's units', the mod's other units' (from its files as read), the stat names given (null: the units' only).</summary>
		public static CharacterFieldNames NamesFor(CharacterDraft draft, ICharacterSource game, IReadOnlyCollection<string> statNames = null)
		{
			HashSet<string> own = new HashSet<string>(draft?.LevelIds ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
			IEnumerable<JSONNode> modUnits = (draft?.files?.unitFiles ?? new List<CharacterUnitFile>()).SelectMany(f => f.Units).Where(u => !own.Contains(u.Id)).Select(u => u.Own);
			return new CharacterFieldNames { Game = CharacterVocabulary.Of(game), Mod = CharacterVocabulary.OfUnits(modUnits), StatNames = statNames };
		}

		/// <summary>What a level's own fields hold as the checks read them: its Fields and its stats as the draft has them.</summary>
		public static JSONNode Checked(CharacterDraft draft, int level)
		{
			JSONNode own = draft.Levels[level].Fields.Clone();
			JSONObject stats = new JSONObject();
			foreach (KeyValuePair<string, double> stat in draft.Levels[level].Stats)
			{
				stats[stat.Key] = stat.Value;
			}
			own["stats"] = stats;
			return own;
		}

		/// <summary>The workbench's problems made of a draft's levels' field problems (each level's unit as saving would write it, through game; a draft not read from files its own fields and stats), the same problem said once, each at its level with the fix that opens the unit file there.</summary>
		public static IEnumerable<CharacterProblem> Of(CharacterDraft draft, CharacterFieldNames names, ICharacterSource game = null)
		{
			HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);
			List<JSONNode> units = CharacterFiles.UnitObjects(draft, game);
			for (int i = 0; i < draft.Levels.Count; i++)
			{
				foreach (CharacterFieldProblem found in Check(i < units.Count ? units[i] : Checked(draft, i), names))
				{
					string key = found.Code + "\n" + string.Join("\n", found.Values.OrderBy(v => v.Key).Select(v => v.Key + "=" + v.Value));
					if (!said.Add(key))
					{
						continue;
					}
					CharacterProblem problem = new CharacterProblem { Code = found.Code, Severity = found.Severity, Place = ProblemPlace.Stats, Fix = FixOpen };
					foreach (KeyValuePair<string, string> value in found.Values)
					{
						problem.Values[value.Key] = value.Value;
					}
					string level = (i + 1).ToString(CultureInfo.InvariantCulture);
					problem.Values["level"] = level;
					problem.FixValues["level"] = level;
					yield return problem;
				}
			}
		}

		/// <summary>Whether a problem is one of these checks'.</summary>
		public static bool Owns(CharacterProblem problem)
		{
			return problem != null && Codes.Contains(problem.Code);
		}

		/// <summary>A field problem in words (a sentence piece: lower case, no full stop), or null for another code.</summary>
		public static string Words(string code, Func<string, string> value)
		{
			string Get(string name) => value(name) ?? "";
			switch (code)
			{
				case UnknownField: return Get("closest").Length > 0 ? StudioText.Get("unit_fields.problem.unknown_field_closest", ("key", Get("key")), ("closest", Get("closest"))) : StudioText.Get("unit_fields.problem.unknown_field", ("key", Get("key")));
				case NullValue: return StudioText.Get("unit_fields.problem.null_value");
				case BadListItem: return StudioText.Get("unit_fields.problem.bad_list_item");
				case NotObject: return StudioText.Get("unit_fields.problem.not_object", ("key", Get("key")));
				case NotList: return StudioText.Get("unit_fields.problem.not_list", ("key", Get("key")));
				case TagsNotText: return StudioText.Get("unit_fields.problem.tags_not_text");
				case ProgressionLevel: return StudioText.Get("unit_fields.problem.progression_level", ("level", Get("level")));
				case PoolBreaks: return Get("skills") == "0" ? StudioText.Get("unit_fields.problem.pool_breaks_skills") : StudioText.Plural("unit_fields.problem.pool_breaks", Count(Get("count")));
				case PoolMoved: return StudioText.Get("unit_fields.problem.pool_moved", ("first", Get("first")), ("second", Get("second")), ("third", Get("third")));
				case StatNotNumber: return StudioText.Get("unit_fields.problem.stat_not_number", ("stat", Get("stat")));
				case UnknownStat: return Get("closest").Length > 0 ? StudioText.Get("unit_fields.problem.unknown_stat_closest", ("stat", Get("stat")), ("closest", Get("closest"))) : StudioText.Get("unit_fields.problem.unknown_stat", ("stat", Get("stat")));
				case StateNotWhole: return StudioText.Get("unit_fields.problem.state_not_whole", ("state", Get("state")), ("value", Get("value")));
				case UnknownState: return StudioText.Get("unit_fields.problem.unknown_state", ("state", Get("state")));
				case GameSetsState: return StudioText.Get("unit_fields.problem.game_sets_state", ("state", Get("state")));
				case UnknownTag: return StudioText.Get("unit_fields.problem.unknown_tag", ("tag", Get("tag")));
				case BadShader: return StudioText.Get("unit_fields.problem.bad_shader", ("why", Get("why")));
				case BlockLeftOut: return StudioText.Get("unit_fields.problem.block_left_out", ("why", Get("why")));
				case LevelFour: return StudioText.Get("unit_fields.problem.level_four", ("unit", Get("unit")));
				default: return null;
			}
		}

		/// <summary>A workbench problem of these checks in words, with the level it is at, or null for another.</summary>
		public static string Words(CharacterProblem problem)
		{
			if (!Owns(problem))
			{
				return null;
			}
			return StudioText.Get("unit_fields.problem.at_level", ("what", Words(problem.Code, n => problem[n])), ("level", problem["level"] ?? "1"));
		}

		/// <summary>A workbench problem's fix of these checks in words, or null for another.</summary>
		public static string FixWords(CharacterProblem problem)
		{
			return problem?.Fix == FixOpen ? StudioText.Get("unit_fields.fix.open", ("level", problem.FixValues.TryGetValue("level", out string level) ? level : "1")) : null;
		}

		private static int Count(string text)
		{
			return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) ? count : 0;
		}

		private static CharacterFieldProblem Made(string code, ProblemSeverity severity, List<object> path, params (string name, string value)[] values)
		{
			CharacterFieldProblem made = new CharacterFieldProblem { Code = code, Severity = severity, Path = path };
			foreach ((string name, string value) in values)
			{
				made.Values[name] = value;
			}
			return made;
		}
	}
}
