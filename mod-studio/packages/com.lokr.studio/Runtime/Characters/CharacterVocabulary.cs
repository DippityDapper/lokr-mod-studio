using System;
using System.Collections.Generic;
using System.Linq;
using Ironhide.IronJSON;

namespace Lokr.Studio.Characters
{
	/// <summary>The names the game's units use in the fields the workbench offers (read from its unit files, never typed in, with how many units use each): stats, always-on states, tags, configs and each text field's values; with the states and tags the game's code and abilities read (a fixed list of names, CodeStates and CodeTags), so a name nothing of the game uses can be told apart from one it does.</summary>
	public sealed class CharacterVocabulary
	{
		/// <summary>The states the game's code or its abilities read or set, beside those its units start with: the ones a modder can give a unit first (in this order), then the effects' and the ones the game sets itself (GameSets), then its boss fights' markers.</summary>
		public static readonly IReadOnlyList<string> CodeStates = new[]
		{
			"NON_TARGETABLE", "ROOTED", "FIXED_POSITION", "CANT_BE_KNOCKED_BACK", "BOSS", "CANT_BE_STUNNED", "CANT_BE_FROZEN", "CANT_BE_ROOTED", "CANT_BE_ASLEEP", "CANT_BE_POISONED", "CANT_BE_BLED", "CANT_BE_BURNT", "CANT_BE_HEXED", "CANT_BE_BACKSTABBED",
			"NO_DEATH", "NO_SKULL", "FORCE_KILL_COUNT", "NO_LIFEBAR", "FORCE_SHOW_LIFEBAR", "HIDE_DAMAGE", "NO_COLLISION", "NOT_IN_INITIATIVE_BAR", "NOT_IN_INITIATIVE_BAR_VISUAL_ONLY", "CANT_SELECT_IN_INITIATIVE_BAR", "SKIP_TURN", "REPEAT_TURN", "WALKING_ENDS_TURN",
			"HAS_EXTRA_STEP", "ACTION_DOESNT_CONSUME_MOVE", "FORCE_SIMPLE_ACTIONS", "INHERITS_INITIATIVE", "NO_CHECK_END_FIGHT", "PREVENT_END_FIGHT", "PROP", "NO_PROP_TRANSPARENCY", "LEGEND", "LEAVE_CORPSE_VISIBLE", "NO_FLIP_ON_HIT", "NO_FLIP_ON_SKILL",
			"WONT_TRIGGER_ACID_FLOOR", "IMMUNE_FOREST_FLOOR_EFFECTS", "TROLL", "DISABLED", "CONTROLSCAMERA", "START_ENABLED", "FORCE_FANS_FAVOURITE", "QUICK_PLAY_ARENA_ELITE", "STUNNED", "FROZEN", "ASLEEP", "IMMOBILIZED", "WEAKENED", "BURNING", "POISONED", "BLEEDING", "DRAINED",
			"DEAD", "SUMMONED", "HERO", "MANUAL_END_TURN", "IS_CINEMATIC", "PASSES_TURN", "WOUNDED", "TURNMARKER",
			"SBF_ASPECT", "SBF_ASPECT_MAGIC", "SBF_ASPECT_PHYSICAL", "SBF_ASPECT_SUMMONER", "SBF_TELEPORT_TARGET", "DIES_WITH_IRIZA", "IRIZA_CLONE", "IRIZA_GONE", "BEAM_EYE", "BEAM_EYE_SPAWN_DISABLED", "MASSIVE_TENTACLE",
			"PHASE1", "PHASE2", "PHASE3", "PHASE4", "WITHTELEGRAPH", "CHARGING_BOLT", "CHARGING_PHASE2_ATTACK", "CHARGING_PHASE3_ATTACK", "ENCOURAGINGAUDIENCETRIBUTE", "DIVINEINTERVENTIONTARGET", "DIVINEINTERVENTIONCONTROL", "FIREWORKSRAINTARGET", "FIREWORKSRAINCONTROL",
			"krumTarget", "krumTeleport", "mbfCrystal", "IrizaTeleportTarget", "BeamEyeSpawnPos", "MassiveTentacleSpawnPos", "demonlordsacrificecandidate", "towerMinion", "towerPart", "ulgukhai"
		};

		/// <summary>The states the game sets and clears itself as a fight goes (a unit file stating one breaks what it marks).</summary>
		public static readonly IReadOnlyList<string> GameSets = new[] { "DEAD", "SUMMONED", "HERO", "MANUAL_END_TURN", "IS_CINEMATIC" };

		/// <summary>The states a modder is likely to give a unit (the picker's first group), CodeStates up to the effects'.</summary>
		public static readonly IReadOnlyList<string> UsefulStates = CodeStates.TakeWhile(s => s != "STUNNED").ToList();

		/// <summary>The states that have words of their own (unit_fields.state.NAME): every one of CodeStates written in capitals; the boss fights' markers in other letters share one sentence.</summary>
		public static bool Described(string state)
		{
			return state != null && CodeStates.Contains(state) && state.ToUpperInvariant() == state && !BossMarker(state);
		}

		/// <summary>Whether a state is one of the game's boss fights' or arena rules' markers (one sentence for them all).</summary>
		public static bool BossMarker(string state)
		{
			return state != null && Markers.Contains(state);
		}

		private static readonly HashSet<string> Markers = new HashSet<string>(CodeStates.SkipWhile(s => s != "SBF_ASPECT"), StringComparer.Ordinal);

		/// <summary>The tags the game's code, quests and dialogs read (beside those its units have), in the order the picker offers them.</summary>
		public static readonly IReadOnlyList<string> CodeTags = new[]
		{
			"Legend", "Hero", "NPC", "Minion", "ct_minion", "ct_legend", "ct_might", "ct_magic", "ct_athletics", "ct_craft", "ct_ranged", "ct_perception", "ct_wisdom", "ct_social", "ct_knowledge", "ct_survival", "ct_stealth", "ct_holy", "ct_unholy",
			"UPGRADES_mighty", "UPGRADES_magic", "UPGRADES_athletic", "UPGRADES_crafty", "GoodLegend", "NeutralLegend", "DarkLegend", "VeznanFaction", "Orc", "Troll", "Cultist", "Demon", "TURNMARKER", "LOCKED", "Placeholder"
		};

		private static ICharacterSource known;

		private static CharacterVocabulary kept;

		/// <summary>The stats the game's units state, with how many units state each.</summary>
		public Dictionary<string, int> Stats { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

		/// <summary>The states the game's units start with, with how many units state each.</summary>
		public Dictionary<string, int> States { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

		/// <summary>The tags the game's units have, with how many units state each.</summary>
		public Dictionary<string, int> Tags { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

		/// <summary>The config names the game's units state, with how many units state each.</summary>
		public Dictionary<string, int> Configs { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

		/// <summary>Each text field's values the game's units state (CharacterFields.TextKeys), with how many units state each.</summary>
		public Dictionary<string, Dictionary<string, int>> Texts { get; } = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);

		/// <summary>The words the game's units use (read once for a source; the last one kept).</summary>
		public static CharacterVocabulary Of(ICharacterSource source)
		{
			if (kept != null && ReferenceEquals(source, known))
			{
				return kept;
			}
			CharacterVocabulary made = new CharacterVocabulary();
			foreach (string id in source?.UnitIds ?? (IReadOnlyList<string>)Array.Empty<string>())
			{
				made.Note(source.Unit(id)?.Own);
			}
			known = source;
			kept = made;
			return made;
		}

		/// <summary>The words some units' own fields use (a mod's, to add to the game's).</summary>
		public static CharacterVocabulary OfUnits(IEnumerable<JSONNode> units)
		{
			CharacterVocabulary made = new CharacterVocabulary();
			foreach (JSONNode own in units ?? Enumerable.Empty<JSONNode>())
			{
				made.Note(own);
			}
			return made;
		}

		/// <summary>Whether the game knows a state: its code or abilities read it, or a unit of it starts with it.</summary>
		public bool KnowsState(string state)
		{
			return state != null && (States.ContainsKey(state) || CodeStates.Contains(state));
		}

		/// <summary>Whether the game knows a tag: its code reads it, or a unit of it has it.</summary>
		public bool KnowsTag(string tag)
		{
			return tag != null && (Tags.ContainsKey(tag) || CodeTags.Contains(tag));
		}

		/// <summary>The states offered: the useful ones first, then every other one the game knows, by name.</summary>
		public List<string> StatesOffered()
		{
			return UsefulStates.Concat(CodeStates.Concat(States.Keys).Where(s => !UsefulStates.Contains(s)).Distinct().OrderBy(s => s, StringComparer.OrdinalIgnoreCase)).ToList();
		}

		/// <summary>The tags offered: those the game's code reads first, then the units' by how many have them.</summary>
		public List<string> TagsOffered()
		{
			return CodeTags.Concat(Tags.OrderByDescending(t => t.Value).ThenBy(t => t.Key, StringComparer.OrdinalIgnoreCase).Select(t => t.Key)).Where(t => t.Length > 0).Distinct().ToList();
		}

		/// <summary>The stats offered, by how many of the game's units state each (most first).</summary>
		public List<string> StatsOffered()
		{
			return Stats.OrderByDescending(s => s.Value).ThenBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Key).ToList();
		}

		/// <summary>A text field's values offered, by how many units state each (most first).</summary>
		public List<string> TextsOffered(string key)
		{
			return Texts.TryGetValue(key, out Dictionary<string, int> values) ? values.OrderByDescending(v => v.Value).ThenBy(v => v.Key, StringComparer.Ordinal).Select(v => v.Key).ToList() : new List<string>();
		}

		/// <summary>How many of the game's units use a name in a list (0: none).</summary>
		public static int Count(Dictionary<string, int> counts, string name)
		{
			return name != null && counts.TryGetValue(name, out int count) ? count : 0;
		}

		private void Note(JSONNode own)
		{
			if (CharacterJson.Missing(own) || !own.IsObject)
			{
				return;
			}
			Add(Stats, own["stats"]);
			Add(States, own[CharacterFields.States]);
			Add(Configs, own[CharacterFields.Configs]);
			foreach (string tag in CharacterFields.Split(own[CharacterFields.Tags]))
			{
				Tags[tag] = Count(Tags, tag) + 1;
			}
			foreach (string key in CharacterFields.TextKeys)
			{
				string value = own.HasKey(key) ? CharacterFields.TextOf(own[key]) : null;
				if (string.IsNullOrEmpty(value))
				{
					continue;
				}
				if (!Texts.TryGetValue(key, out Dictionary<string, int> values))
				{
					Texts[key] = values = new Dictionary<string, int>(StringComparer.Ordinal);
				}
				values[value] = Count(values, value) + 1;
			}
		}

		private static void Add(Dictionary<string, int> counts, JSONNode block)
		{
			if (CharacterJson.Missing(block) || !block.IsObject)
			{
				return;
			}
			foreach (KeyValuePair<string, JSONNode> named in block.Linq)
			{
				counts[named.Key] = Count(counts, named.Key) + 1;
			}
		}
	}
}
