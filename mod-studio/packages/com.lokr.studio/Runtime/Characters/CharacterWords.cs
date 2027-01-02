using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Lokr.Studio.Characters
{
	/// <summary>The characters module's codes in the language in use (StudioText, keys under characters.): problems and their fixes, meaning lines, stats, portrait slots, bodies, kinds and the AI's ways of moving. Problems are sentence pieces (lower case, no full stop: StudioText.Sentence shows one alone); fixes are short commands.</summary>
	public static class CharacterWords
	{
		/// <summary>A problem in words.</summary>
		public static string Problem(CharacterProblem problem)
		{
			switch (problem.Code)
			{
				case CharacterProblems.NoName: return StudioText.Get("characters.problem.no_name");
				case CharacterProblems.NoBody: return StudioText.Get("characters.problem.no_body");
				case CharacterProblems.NoStand: return StudioText.Get("characters.problem.no_stand");
				case CharacterProblems.ArtNotMade: return StudioText.Plural("characters.problem.art_not_made", Count(problem["files"]));
				case CharacterProblems.ArtUnusable: return StudioText.Get("characters.problem.art_unusable", ("what", problem["what"]));
				case CharacterProblems.BodyNotLoaded: return StudioText.Get("characters.problem.body_not_loaded", ("why", problem["why"]));
				case CharacterProblems.NoHealth: return StudioText.Get("characters.problem.no_health", ("level", problem["level"]));
				case CharacterProblems.HeroLevels: return StudioText.Get("characters.problem.hero_levels", ("count", problem["count"]));
				case CharacterProblems.NoBasicAttack: return StudioText.Get("characters.problem.no_basic_attack");
				case CharacterProblems.UnknownBasicAttack: return StudioText.Get("characters.problem.unknown_basic_attack", ("ability", problem["ability"]));
				case CharacterProblems.UnknownTrait: return StudioText.Get("characters.problem.unknown_trait", ("ability", problem["ability"]));
				case CharacterProblems.UnknownPick: return StudioText.Get("characters.problem.unknown_pick", ("ability", problem["ability"]), ("level", problem["level"]));
				case CharacterProblems.NoPicks: return StudioText.Get("characters.problem.no_picks", ("level", problem["level"]));
				case CharacterProblems.FreePickSlots: return StudioText.Get("characters.problem.free_pick_slots", ("level", problem["level"]), ("free", problem["free"]), ("slots", problem["slots"]));
				case CharacterProblems.AlwaysOnBasic: return StudioText.Get("characters.problem.always_on_basic", ("ability", problem["name"] ?? problem["ability"]));
				case CharacterProblems.AlwaysOnPick: return StudioText.Get("characters.problem.always_on_pick", ("ability", problem["name"] ?? problem["ability"]), ("level", problem["level"]));
				case CharacterProblems.TooManyPicks: return StudioText.Get("characters.problem.too_many_picks", ("level", problem["level"]), ("count", problem["count"]), ("most", problem["most"]));
				case CharacterProblems.StatUnusual: return StudioText.Get("characters.problem.stat_unusual", ("stat", Stat(problem["stat"])), ("level", problem["level"]), ("value", problem["value"]), ("min", problem["min"]), ("max", problem["max"]));
				case CharacterProblems.IdTakenByGame: return StudioText.Get("characters.problem.id_taken_by_game", ("id", problem["id"]));
				case CharacterProblems.IdTakenInMod: return StudioText.Get("characters.problem.id_taken_in_mod", ("id", problem["id"]), ("file", problem["file"]));
				case CharacterProblems.NoPortrait: return StudioText.Get("characters.problem.no_portrait", ("slot", Slot(problem["slot"])));
				case CharacterProblems.LockedForever: return StudioText.Get("characters.problem.locked_forever");
				case CharacterProblems.NoLore: return StudioText.Get("characters.problem.no_lore");
				case CharacterProblems.NotOnRoster: return StudioText.Get("characters.problem.not_on_roster");
				case CharacterProblems.NeverUsedByEnemies: return StudioText.Get("characters.problem.never_used_by_enemies", ("ability", problem["ability"]));
				case CharacterProblems.AbilityAnimationMissing:
					string[] lacking = (problem["animations"] ?? problem["animation"] ?? "").Split('\n');
					if (problem["instead"] == AnimationInstead.Keeps)
					{
						return StudioText.Plural("characters.problem.ability_animation_missing_keeps", lacking.Length, ("ability", problem["name"] ?? problem["ability"]), ("animations", Animations(lacking)));
					}
					return StudioText.Plural("characters.problem.ability_animation_missing_stands", lacking.Length, ("ability", problem["name"] ?? problem["ability"]), ("animations", Animations(lacking)));
				case CharacterProblems.AbilityAnimationsGrouped:
					return StudioText.Get("characters.problem.ability_animations_grouped", ("abilities", StudioText.List((problem["names"] ?? "").Split('\n'))), ("animations", Animations((problem["animations"] ?? "").Split('\n'))));
				case CharacterProblems.UntargetableForGood: return Untargetable(problem);
				case CharacterProblems.SkillsPastKeys: return StudioText.Get("characters.problem.skills_past_keys", ("count", problem["count"]), ("keys", problem["keys"]));
				case CharacterProblems.FeetOff: return StudioText.Plural("characters.problem.feet_off", Count(problem["count"]), ("first", problem["first"]));
				case CharacterProblems.AbilityModMissing: return ModMissing(problem);
				case CharacterProblems.NeedUpdated: return problem["outside"] == "1" ? StudioText.Get("characters.problem.need_outside", ("mod", problem["mod"]), ("now", problem["now"]), ("range", problem["range"])) : StudioText.Get("characters.problem.need_updated", ("mod", problem["mod"]), ("now", problem["now"]), ("checked", problem["checked"]));
				case CharacterPortraitChecks.NoHead: return StudioText.Get("characters.problem.portrait_no_head", ("pose", problem["pose"]), ("place", FightPortrait(problem["place"])));
				case CharacterPortraitChecks.HeadOutside: return HeadOutside(problem);
				case CharacterHeroChecks.RecruitNever: return StudioText.Get("characters.problem.recruit_never");
				case CharacterHeroChecks.RecruitNoLines: return StudioText.Get("characters.problem.recruit_no_lines");
				case CharacterHeroChecks.NoChallengeSkills: return StudioText.Get("characters.problem.no_challenge_skills");
				case CharacterHeroChecks.PlaceTagsMissing: return StudioText.Get("characters.problem.place_tags_missing", ("tags", problem["tags"]));
				default: return BodyNeedChecks.Words(problem) ?? CharacterPanelChecks.Words(problem) ?? CharacterFieldChecks.Words(problem) ?? Checks.GameCheckWords.Character(problem) ?? problem.Code;
			}
		}

		/// <summary>The fight portraits a problem is about in a line (the turn order, its turn, or both), from their codes one a line.</summary>
		public static string FightPortrait(string codes)
		{
			string[] places = (codes ?? "").Split('\n');
			if (places.Length > 1)
			{
				return StudioText.Get("characters.problem.portrait_place_both");
			}
			return places[0] == "turn" ? StudioText.Get("characters.problem.portrait_place_turn") : StudioText.Get("characters.problem.portrait_place_initiative");
		}

		/// <summary>A fight portrait whose pose's head is outside its frame, in words: where the head is.</summary>
		private static string HeadOutside(CharacterProblem problem)
		{
			string place = FightPortrait(problem["place"]);
			switch (problem["where"])
			{
				case "above": return StudioText.Get("characters.problem.portrait_head_above", ("pose", problem["pose"]), ("place", place));
				case "below": return StudioText.Get("characters.problem.portrait_head_below", ("pose", problem["pose"]), ("place", place));
				default: return StudioText.Get("characters.problem.portrait_head_beside", ("pose", problem["pose"]), ("place", place));
			}
		}

		/// <summary>What an ability that makes its holder impossible to aim at for good does in a fight, in words: when (always, once hit, later) and what comes of it (a hero: enemies leave it alone, so a fight the AI plays on both sides may never end; an enemy: the party can't finish it).</summary>
		public static string Untargetable(CharacterProblem problem)
		{
			string ability = problem["name"] ?? problem["ability"];
			bool enemy = problem["kind"] == "enemy";
			switch (problem["when"])
			{
				case UntargetableWhen.Always:
					return enemy ? StudioText.Get("characters.problem.untargetable_always_enemy", ("ability", ability)) : StudioText.Get("characters.problem.untargetable_always_hero", ("ability", ability));
				case UntargetableWhen.Hit:
					return enemy ? StudioText.Get("characters.problem.untargetable_hit_enemy", ("ability", ability)) : StudioText.Get("characters.problem.untargetable_hit_hero", ("ability", ability));
				default:
					return enemy ? StudioText.Get("characters.problem.untargetable_later_enemy", ("ability", ability)) : StudioText.Get("characters.problem.untargetable_later_hero", ("ability", ability));
			}
		}

		/// <summary>More a problem's row says under it, beside its fix (an ability's missing animations: the other way out, drawing them, when its unit view knows them; else that its view has none to draw; abilities' missing animations grouped as one note: how to show them), or null.</summary>
		public static string More(CharacterProblem problem)
		{
			if (problem?.Code == CharacterProblems.AbilityAnimationsGrouped)
			{
				return problem["drawable"] == "1" ? StudioText.Get("characters.fix.grouped_draw") : StudioText.Get("characters.fix.grouped_change");
			}
			if (BodyNeedChecks.Owns(problem))
			{
				return BodyNeedChecks.More(problem);
			}
			if (problem?.Code != CharacterProblems.AbilityAnimationMissing)
			{
				return null;
			}
			string[] wanted = (problem["animations"] ?? problem["animation"] ?? "").Split('\n');
			if (problem["drawable"] != "1")
			{
				return StudioText.Plural("characters.fix.view_lacks", wanted.Length);
			}
			return StudioText.Plural("characters.fix.add_animation", wanted.Length, ("animations", Animations(wanted)));
		}

		/// <summary>Animations by the body's names (Bloom, IdleActivated) listed in everyday words (WorkbenchAnimations.BodyLabel: "Idle activated"), each once.</summary>
		public static string Animations(IEnumerable<string> names)
		{
			return StudioText.List((names ?? Enumerable.Empty<string>()).Where(n => !string.IsNullOrEmpty(n)).Select(WorkbenchAnimations.BodyLabel).Distinct());
		}

		/// <summary>The fix a problem suggests, in words.</summary>
		public static string Fix(CharacterProblem problem)
		{
			return Fix(problem, problem.Fix);
		}

		/// <summary>One of the fixes a problem suggests (its Fix or one of its MoreFixes), in words.</summary>
		public static string Fix(CharacterProblem problem, string fix)
		{
			string Value(string name) => problem.FixValues.TryGetValue(name, out string value) ? value : "";
			string body = BodyNeedChecks.FixWords(problem, fix);
			if (body != null)
			{
				return body;
			}
			switch (fix)
			{
				case CharacterProblems.FixName: return StudioText.Get("characters.fix.type_name");
				case CharacterProblems.FixBody: return StudioText.Get("characters.fix.pick_body");
				case CharacterProblems.FixStand: return StudioText.Get("characters.fix.draw_stand");
				case CharacterProblems.FixArt: return StudioText.Get("characters.fix.save_art");
				case CharacterProblems.FixArtFile: return StudioText.Get("characters.fix.fix_art");
				case CharacterProblems.FixHealth: return StudioText.Get("characters.fix.set_health", ("level", Value("level")));
				case CharacterProblems.FixLevels: return StudioText.Get("characters.fix.add_levels");
				case CharacterProblems.FixBasicAttack: return StudioText.Get("characters.fix.pick_basic_attack");
				case CharacterProblems.FixAbility: return StudioText.Get("characters.fix.pick_ability", ("ability", Value("ability")));
				case CharacterProblems.FixPick: return StudioText.Get("characters.fix.add_pick", ("level", Value("level")));
				case CharacterProblems.FixMakeAlwaysOn: return StudioText.Get("characters.fix.make_always_on", ("ability", Value("name")));
				case CharacterProblems.FixTakeOutExtra: return StudioText.Plural("characters.fix.take_out_extra", Count(Value("count")), ("level", Value("level")));
				case CharacterProblems.FixStat: return StudioText.Get("characters.fix.set_stat", ("stat", Stat(Value("stat"))), ("level", Value("level")), ("value", Value("value")));
				case CharacterProblems.FixRename: return StudioText.Get("characters.fix.rename");
				case CharacterProblems.FixPortrait: return StudioText.Get("characters.fix.add_portrait", ("slot", Slot(Value("slot"))));
				case CharacterProblems.FixUnlock: return StudioText.Get("characters.fix.name_unlock");
				case CharacterProblems.FixLore: return StudioText.Get("characters.fix.write_lore");
				case CharacterProblems.FixRoster: return StudioText.Get("characters.fix.put_on_roster");
				case CharacterProblems.FixAi: return StudioText.Get("characters.fix.set_ai");
				case CharacterProblems.FixAnimation: return StudioText.Get("characters.fix.change_ability", ("ability", Value("name")));
				case CharacterProblems.FixFeet: return StudioText.Get("characters.fix.line_up_feet");
				case CharacterProblems.FixTiming: return StudioText.Get("characters.fix.open_timing");
				case CharacterProblems.FixDrawPoses: return StudioText.Get("characters.fix.draw_poses");
				case CharacterProblems.FixMarkChecked: return StudioText.Get("characters.fix.mark_checked", ("mod", Value("mod")), ("now", Value("now")));
				default: return CharacterPanelChecks.FixWords(problem) ?? CharacterFieldChecks.FixWords(problem) ?? Checks.GameCheckWords.CharacterFix(problem) ?? problem.Fix ?? "";
			}
		}

		/// <summary>An ability from another mod that doesn't load in words: where the character has it, the ability, the mod and why it doesn't load (switched off, the game's reason it won't load it, not in the mods folder).</summary>
		private static string ModMissing(CharacterProblem problem)
		{
			string where = problem["slot"] == "basic" ? StudioText.Get("characters.problem.where_basic") : problem["slot"] == "pick" ? StudioText.Get("characters.problem.where_pick", ("level", problem["level"])) : StudioText.Get("characters.problem.where_trait");
			switch (problem["state"])
			{
				case "off": return StudioText.Get("characters.problem.ability_mod_off", ("where", where), ("ability", problem["name"] ?? problem["ability"]), ("mod", problem["mod"]));
				case "wont_load": return StudioText.Get("characters.problem.ability_mod_wont_load", ("where", where), ("ability", problem["name"] ?? problem["ability"]), ("mod", problem["mod"]), ("why", problem["why"]));
				default: return StudioText.Get("characters.problem.ability_mod_missing", ("where", where), ("ability", problem["name"] ?? problem["ability"]), ("mod", problem["mod"]));
			}
		}

		/// <summary>A meaning line in words.</summary>
		public static string Meaning(MeaningLine line)
		{
			switch (line.Code)
			{
				case MeaningLines.Survives: return StudioText.Plural("characters.meaning.survives", Count(line["count"]), ("enemy", line["enemy"]));
				case MeaningLines.SurvivesRange: return StudioText.Get("characters.meaning.survives_range", ("fewest", line["fewest"]), ("most", line["most"]), ("enemy", line["enemy"]));
				case MeaningLines.Defeats: return StudioText.Plural("characters.meaning.defeats", Count(line["count"]), ("enemy", line["enemy"]));
				case MeaningLines.DefeatsRange: return StudioText.Get("characters.meaning.defeats_range", ("fewest", line["fewest"]), ("most", line["most"]), ("enemy", line["enemy"]));
				case MeaningLines.CantHurt: return StudioText.Get("characters.meaning.cant_hurt", ("enemy", line["enemy"]));
				case MeaningLines.Walks: return StudioText.Plural("characters.meaning.walks", Count(line["count"]));
				case MeaningLines.Reaches: return StudioText.Plural("characters.meaning.reaches", Count(line["count"]));
				default: return line.Code;
			}
		}

		/// <summary>A stat's name (by the files' name for it), or that name itself for one the program has no words for.</summary>
		public static string Stat(string stat)
		{
			switch (stat)
			{
				case CharacterStats.Health: return StudioText.Get("characters.stat.health");
				case CharacterStats.Armor: return StudioText.Get("characters.stat.armor");
				case CharacterStats.Damage: return StudioText.Get("characters.stat.damage");
				case CharacterStats.Move: return StudioText.Get("characters.stat.move");
				case CharacterStats.Range: return StudioText.Get("characters.stat.range");
				case "actionPointsMax": return StudioText.Get("characters.stat.action_points");
				case "attackCostAP": return StudioText.Get("characters.stat.attack_cost");
				case "armor_regen_per_turn": return StudioText.Get("characters.stat.armor_per_turn");
				case "armor_gain_passTurn": return StudioText.Get("characters.stat.armor_for_passing");
				case "evasion": return StudioText.Get("characters.stat.evasion");
				case "spellpower": return StudioText.Get("characters.stat.spell_power");
				case "initiativeModifier": return StudioText.Get("characters.stat.initiative");
				case "meleeRange": return StudioText.Get("characters.stat.melee_reach");
				case "bonusDamageMultiplier": return StudioText.Get("characters.stat.damage_multiplier");
				case "extraDamage": return StudioText.Get("characters.stat.extra_damage");
				default: return stat ?? "";
			}
		}

		/// <summary>A portrait slot's name (by its code, CharacterChecks.Slot).</summary>
		public static string Slot(string slot)
		{
			switch (slot)
			{
				case "mini": return StudioText.Get("characters.slot.mini");
				case "big": return StudioText.Get("characters.slot.big");
				case "banner": return StudioText.Get("characters.slot.banner");
				case "map": return StudioText.Get("characters.slot.map");
				case "challenge": return StudioText.Get("characters.slot.challenge");
				case "map_figure": return StudioText.Get("characters.slot.map_figure");
				default: return slot ?? "";
			}
		}

		/// <summary>A portrait slot's name.</summary>
		public static string Slot(PortraitSlot slot)
		{
			return Slot(CharacterChecks.Slot(slot));
		}

		/// <summary>Where a body comes from, in words.</summary>
		public static string Body(BodyKind kind)
		{
			switch (kind)
			{
				case BodyKind.Game: return StudioText.Get("characters.body.game");
				case BodyKind.Flipbook: return StudioText.Get("characters.body.flipbook");
				case BodyKind.Rig: return StudioText.Get("characters.body.rig");
				case BodyKind.Krita: return StudioText.Get("characters.body.krita");
				case BodyKind.Repaint: return StudioText.Get("characters.body.repaint");
				default: return StudioText.Get("characters.body.none");
			}
		}

		/// <summary>Hero or enemy, in words.</summary>
		public static string Kind(CharacterKind kind)
		{
			return kind == CharacterKind.Hero ? StudioText.Get("characters.kind.hero") : StudioText.Get("characters.kind.enemy");
		}

		/// <summary>How the AI moves it, in words.</summary>
		public static string Moves(MoveWay way)
		{
			switch (way)
			{
				case MoveWay.Plain: return StudioText.Get("characters.moves.plain");
				case MoveWay.Nearest: return StudioText.Get("characters.moves.nearest");
				case MoveWay.Distance: return StudioText.Get("characters.moves.distance");
				case MoveWay.Stays: return StudioText.Get("characters.moves.stays");
				default: return StudioText.Get("characters.moves.own");
			}
		}

		private static int Count(string value)
		{
			return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) ? count : 0;
		}
	}
}
