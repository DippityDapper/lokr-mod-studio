namespace Lokr.Studio
{
	/// <summary>The words of each always-on state, tag and unit key the game knows (en.json's unit_fields.state.*, .tag.*, .key.*, .label.*), each asked by its literal key; null for a name without words of its own.</summary>
	public static class UnitFieldNames
	{
		/// <summary>What a state does, in a sentence, or null.</summary>
		public static string State(string state)
		{
			switch (state)
			{
				case "NON_TARGETABLE": return StudioText.Get("unit_fields.state.non_targetable");
				case "ROOTED": return StudioText.Get("unit_fields.state.rooted");
				case "FIXED_POSITION": return StudioText.Get("unit_fields.state.fixed_position");
				case "CANT_BE_KNOCKED_BACK": return StudioText.Get("unit_fields.state.cant_be_knocked_back");
				case "BOSS": return StudioText.Get("unit_fields.state.boss");
				case "CANT_BE_STUNNED": return StudioText.Get("unit_fields.state.cant_be_stunned");
				case "CANT_BE_FROZEN": return StudioText.Get("unit_fields.state.cant_be_frozen");
				case "CANT_BE_ROOTED": return StudioText.Get("unit_fields.state.cant_be_rooted");
				case "CANT_BE_ASLEEP": return StudioText.Get("unit_fields.state.cant_be_asleep");
				case "CANT_BE_POISONED": return StudioText.Get("unit_fields.state.cant_be_poisoned");
				case "CANT_BE_BLED": return StudioText.Get("unit_fields.state.cant_be_bled");
				case "CANT_BE_BURNT": return StudioText.Get("unit_fields.state.cant_be_burnt");
				case "CANT_BE_HEXED": return StudioText.Get("unit_fields.state.cant_be_hexed");
				case "CANT_BE_BACKSTABBED": return StudioText.Get("unit_fields.state.cant_be_backstabbed");
				case "NO_DEATH": return StudioText.Get("unit_fields.state.no_death");
				case "NO_SKULL": return StudioText.Get("unit_fields.state.no_skull");
				case "FORCE_KILL_COUNT": return StudioText.Get("unit_fields.state.force_kill_count");
				case "NO_LIFEBAR": return StudioText.Get("unit_fields.state.no_lifebar");
				case "FORCE_SHOW_LIFEBAR": return StudioText.Get("unit_fields.state.force_show_lifebar");
				case "HIDE_DAMAGE": return StudioText.Get("unit_fields.state.hide_damage");
				case "NO_COLLISION": return StudioText.Get("unit_fields.state.no_collision");
				case "NOT_IN_INITIATIVE_BAR": return StudioText.Get("unit_fields.state.not_in_initiative_bar");
				case "NOT_IN_INITIATIVE_BAR_VISUAL_ONLY": return StudioText.Get("unit_fields.state.not_in_initiative_bar_visual_only");
				case "CANT_SELECT_IN_INITIATIVE_BAR": return StudioText.Get("unit_fields.state.cant_select_in_initiative_bar");
				case "SKIP_TURN": return StudioText.Get("unit_fields.state.skip_turn");
				case "REPEAT_TURN": return StudioText.Get("unit_fields.state.repeat_turn");
				case "WALKING_ENDS_TURN": return StudioText.Get("unit_fields.state.walking_ends_turn");
				case "HAS_EXTRA_STEP": return StudioText.Get("unit_fields.state.has_extra_step");
				case "ACTION_DOESNT_CONSUME_MOVE": return StudioText.Get("unit_fields.state.action_doesnt_consume_move");
				case "FORCE_SIMPLE_ACTIONS": return StudioText.Get("unit_fields.state.force_simple_actions");
				case "INHERITS_INITIATIVE": return StudioText.Get("unit_fields.state.inherits_initiative");
				case "NO_CHECK_END_FIGHT": return StudioText.Get("unit_fields.state.no_check_end_fight");
				case "PREVENT_END_FIGHT": return StudioText.Get("unit_fields.state.prevent_end_fight");
				case "PROP": return StudioText.Get("unit_fields.state.prop");
				case "NO_PROP_TRANSPARENCY": return StudioText.Get("unit_fields.state.no_prop_transparency");
				case "LEGEND": return StudioText.Get("unit_fields.state.legend");
				case "LEAVE_CORPSE_VISIBLE": return StudioText.Get("unit_fields.state.leave_corpse_visible");
				case "NO_FLIP_ON_HIT": return StudioText.Get("unit_fields.state.no_flip_on_hit");
				case "NO_FLIP_ON_SKILL": return StudioText.Get("unit_fields.state.no_flip_on_skill");
				case "WONT_TRIGGER_ACID_FLOOR": return StudioText.Get("unit_fields.state.wont_trigger_acid_floor");
				case "IMMUNE_FOREST_FLOOR_EFFECTS": return StudioText.Get("unit_fields.state.immune_forest_floor_effects");
				case "TROLL": return StudioText.Get("unit_fields.state.troll");
				case "DISABLED": return StudioText.Get("unit_fields.state.disabled");
				case "CONTROLSCAMERA": return StudioText.Get("unit_fields.state.controlscamera");
				case "START_ENABLED": return StudioText.Get("unit_fields.state.start_enabled");
				case "FORCE_FANS_FAVOURITE": return StudioText.Get("unit_fields.state.force_fans_favourite");
				case "QUICK_PLAY_ARENA_ELITE": return StudioText.Get("unit_fields.state.quick_play_arena_elite");
				case "STUNNED": return StudioText.Get("unit_fields.state.stunned");
				case "FROZEN": return StudioText.Get("unit_fields.state.frozen");
				case "ASLEEP": return StudioText.Get("unit_fields.state.asleep");
				case "IMMOBILIZED": return StudioText.Get("unit_fields.state.immobilized");
				case "WEAKENED": return StudioText.Get("unit_fields.state.weakened");
				case "BURNING": return StudioText.Get("unit_fields.state.burning");
				case "POISONED": return StudioText.Get("unit_fields.state.poisoned");
				case "BLEEDING": return StudioText.Get("unit_fields.state.bleeding");
				case "DRAINED": return StudioText.Get("unit_fields.state.drained");
				case "DEAD": return StudioText.Get("unit_fields.state.dead");
				case "SUMMONED": return StudioText.Get("unit_fields.state.summoned");
				case "HERO": return StudioText.Get("unit_fields.state.hero");
				case "MANUAL_END_TURN": return StudioText.Get("unit_fields.state.manual_end_turn");
				case "IS_CINEMATIC": return StudioText.Get("unit_fields.state.is_cinematic");
				case "PASSES_TURN": return StudioText.Get("unit_fields.state.passes_turn");
				case "WOUNDED": return StudioText.Get("unit_fields.state.wounded");
				case "TURNMARKER": return StudioText.Get("unit_fields.state.turnmarker");
				default: return null;
			}
		}

		/// <summary>What a tag does, in a sentence, or null.</summary>
		public static string Tag(string tag)
		{
			switch (tag)
			{
				case "Legend": return StudioText.Get("unit_fields.tag.legend");
				case "Hero": return StudioText.Get("unit_fields.tag.hero");
				case "NPC": return StudioText.Get("unit_fields.tag.npc");
				case "Minion": return StudioText.Get("unit_fields.tag.minion");
				case "ct_minion": return StudioText.Get("unit_fields.tag.ct_minion");
				case "ct_legend": return StudioText.Get("unit_fields.tag.ct_legend");
				case "ct_might": return StudioText.Get("unit_fields.tag.ct_might");
				case "ct_magic": return StudioText.Get("unit_fields.tag.ct_magic");
				case "ct_athletics": return StudioText.Get("unit_fields.tag.ct_athletics");
				case "ct_craft": return StudioText.Get("unit_fields.tag.ct_craft");
				case "ct_ranged": return StudioText.Get("unit_fields.tag.ct_ranged");
				case "ct_perception": return StudioText.Get("unit_fields.tag.ct_perception");
				case "ct_wisdom": return StudioText.Get("unit_fields.tag.ct_wisdom");
				case "ct_social": return StudioText.Get("unit_fields.tag.ct_social");
				case "ct_knowledge": return StudioText.Get("unit_fields.tag.ct_knowledge");
				case "ct_survival": return StudioText.Get("unit_fields.tag.ct_survival");
				case "ct_stealth": return StudioText.Get("unit_fields.tag.ct_stealth");
				case "ct_holy": return StudioText.Get("unit_fields.tag.ct_holy");
				case "ct_unholy": return StudioText.Get("unit_fields.tag.ct_unholy");
				case "UPGRADES_mighty": return StudioText.Get("unit_fields.tag.upgrades_mighty");
				case "UPGRADES_magic": return StudioText.Get("unit_fields.tag.upgrades_magic");
				case "UPGRADES_athletic": return StudioText.Get("unit_fields.tag.upgrades_athletic");
				case "UPGRADES_crafty": return StudioText.Get("unit_fields.tag.upgrades_crafty");
				case "GoodLegend": return StudioText.Get("unit_fields.tag.goodlegend");
				case "NeutralLegend": return StudioText.Get("unit_fields.tag.neutrallegend");
				case "DarkLegend": return StudioText.Get("unit_fields.tag.darklegend");
				case "VeznanFaction": return StudioText.Get("unit_fields.tag.veznanfaction");
				case "Orc": return StudioText.Get("unit_fields.tag.orc");
				case "Troll": return StudioText.Get("unit_fields.tag.troll");
				case "Cultist": return StudioText.Get("unit_fields.tag.cultist");
				case "Demon": return StudioText.Get("unit_fields.tag.demon");
				case "TURNMARKER": return StudioText.Get("unit_fields.tag.turnmarker");
				case "LOCKED": return StudioText.Get("unit_fields.tag.locked");
				case "Placeholder": return StudioText.Get("unit_fields.tag.placeholder");
				default: return null;
			}
		}

		/// <summary>What a unit key does, in a sentence, or null for one the game doesn't read.</summary>
		public static string Key(string key)
		{
			switch (key)
			{
				case "InheritsFrom": return StudioText.Get("unit_fields.key.inherits_from");
				case "UniqueId": return StudioText.Get("unit_fields.key.unique_id");
				case "Name": return StudioText.Get("unit_fields.key.name");
				case "UnitClass": return StudioText.Get("unit_fields.key.unit_class");
				case "Icon": return StudioText.Get("unit_fields.key.icon");
				case "Background": return StudioText.Get("unit_fields.key.background");
				case "AttackType": return StudioText.Get("unit_fields.key.attack_type");
				case "MetaExo": return StudioText.Get("unit_fields.key.meta_exo");
				case "shader": return StudioText.Get("unit_fields.key.shader");
				case "Model": return StudioText.Get("unit_fields.key.model");
				case "stats": return StudioText.Get("unit_fields.key.stats");
				case "skills": return StudioText.Get("unit_fields.key.skills");
				case "skillPool": return StudioText.Get("unit_fields.key.skill_pool");
				case "states": return StudioText.Get("unit_fields.key.states");
				case "defaultSkill": return StudioText.Get("unit_fields.key.default_skill");
				case "nextLevelArchetype": return StudioText.Get("unit_fields.key.next_level_archetype");
				case "cinematicTags": return StudioText.Get("unit_fields.key.cinematic_tags");
				case "soundConfig": return StudioText.Get("unit_fields.key.sound_config");
				case "configs": return StudioText.Get("unit_fields.key.configs");
				case "UnitOnMap": return StudioText.Get("unit_fields.key.unit_on_map");
				case "PortraitBackgroundColor": return StudioText.Get("unit_fields.key.portrait_background_color");
				case "skillProgression": return StudioText.Get("unit_fields.key.skill_progression");
				default: return null;
			}
		}

		/// <summary>A field's plain name (the controls' label), or null.</summary>
		public static string Label(string key)
		{
			switch (key)
			{
				case "UnitClass": return StudioText.Get("unit_fields.label.unit_class");
				case "Icon": return StudioText.Get("unit_fields.label.icon");
				case "Background": return StudioText.Get("unit_fields.label.background");
				case "AttackType": return StudioText.Get("unit_fields.label.attack_type");
				case "skillPool": return StudioText.Get("unit_fields.label.skill_pool");
				case "states": return StudioText.Get("unit_fields.label.states");
				case "cinematicTags": return StudioText.Get("unit_fields.label.cinematic_tags");
				case "configs": return StudioText.Get("unit_fields.label.configs");
				case "UnitOnMap": return StudioText.Get("unit_fields.label.unit_on_map");
				default: return null;
			}
		}
	}
}
